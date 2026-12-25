using System.Globalization;
using SoundLinkHelper.Bluetooth;
using SoundLinkHelper.Infrastructure;

namespace SoundLinkHelper.Service;

/// <summary>
/// Actions that need administrator rights, as seen from the tray app (which runs without them):
/// through the service when it is running, otherwise with a UAC prompt.
/// </summary>
internal static class PrivilegedActions
{
    /// <summary>Elevated one-shot helper: <c>--reinstall-services &lt;address&gt; &lt;full 0|1&gt; [guid,guid…]</c>.</summary>
    public const string ReinstallArgument = "--reinstall-services";

    /// <summary>Version of the running service, or null if it is not running.</summary>
    public static async Task<string?> GetServiceVersionAsync()
    {
        if (ServiceInstaller.GetState() != ServiceState.Running)
        {
            return null;
        }

        try
        {
            var response = await ServicePipe.SendAsync(new ServiceRequest { Command = ServiceCommands.Ping }, TimeSpan.FromSeconds(5),
                connectTimeout: TimeSpan.FromSeconds(1));
            return response?.Version;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            return null;
        }
    }

    /// <summary>Reinstalls services of a Classic device. Returns a Win32 error code.</summary>
    public static async Task<int> ReinstallServicesAsync(ulong address, IReadOnlyCollection<Guid>? services, bool full, CancellationToken ct)
    {
        if (ServiceInstaller.GetState() == ServiceState.Running)
        {
            try
            {
                var request = new ServiceRequest
                {
                    Command = ServiceCommands.Reinstall,
                    Address = address,
                    Services = services?.ToList(),
                    Full = full,
                };
                var response = await ServicePipe.SendAsync(request, TimeSpan.FromMinutes(2), connectTimeout: TimeSpan.FromSeconds(2), ct: ct);
                if (response is not null)
                {
                    return response.Code;
                }
            }
            catch (Exception ex) when (ex is IOException or TimeoutException)
            {
                Log.Error("The service failed to reinstall services; trying here", ex);
            }
        }

        // No service: try without rights first (often allowed), then once with a UAC prompt.
        int error = await Task.Run(() => NativeBluetooth.ReinstallServices(address, TimeSpan.FromSeconds(1), services, full), ct);
        if (error != NativeBluetooth.ErrorAccessDenied || Elevation.IsElevated || Environment.ProcessPath is not { } exe)
        {
            return error;
        }

        string guids = services is { Count: > 0 } ? " " + string.Join(',', services) : "";
        try
        {
            return await Elevation.RunAsAdminAsync(exe, $"{ReinstallArgument} {address:X12} {(full ? 1 : 0)}{guids}", ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return NativeBluetooth.ErrorAccessDenied; // UAC prompt declined
        }
    }

    /// <summary>Runs in the elevated helper process started by <see cref="ReinstallServicesAsync"/>.</summary>
    public static int RunReinstallElevated(string[] args)
    {
        int i = Array.FindIndex(args, a => string.Equals(a, ReinstallArgument, StringComparison.OrdinalIgnoreCase));
        if (i < 0 || i + 2 >= args.Length
            || !ulong.TryParse(args[i + 1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong address))
        {
            return 87; // ERROR_INVALID_PARAMETER
        }

        bool full = args[i + 2] == "1";
        var services = i + 3 < args.Length
            ? args[i + 3].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToList()
            : null;
        return NativeBluetooth.ReinstallServices(address, TimeSpan.FromSeconds(1), services, full);
    }

    /// <summary>Windows audio can be restarted without a UAC prompt (through the service, or this process is elevated).</summary>
    public static bool CanRestartWindowsAudioSilently =>
        ServiceInstaller.GetState() == ServiceState.Running || Elevation.IsElevated;

    /// <summary>Restarts the Windows audio services: through the service, or with a UAC prompt. Returns a Win32 error code.</summary>
    public static async Task<int> RestartWindowsAudioAsync()
    {
        try
        {
            var response = await SendOrNullAsync(new ServiceRequest { Command = ServiceCommands.RestartAudio }, TimeSpan.FromMinutes(2));
            if (response is not null)
            {
                return response.Code;
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            Log.Error("The service failed to restart Windows audio; trying with UAC", ex);
        }

        if (Elevation.IsElevated)
        {
            return await Task.Run(WindowsAudio.Restart);
        }

        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Unknown executable path.");
        return await Elevation.RunAsAdminAsync(exe, WindowsAudio.RestartArgument); // throws OperationCanceledException if declined
    }

    private static async Task<ServiceResponse?> SendOrNullAsync(ServiceRequest request, TimeSpan timeout, IProgress<string>? progress = null) =>
        ServiceInstaller.GetState() == ServiceState.Running
            ? await ServicePipe.SendAsync(request, timeout, progress, TimeSpan.FromSeconds(2))
            : null;
}
