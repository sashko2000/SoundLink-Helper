using SoundLinkHelper.Bluetooth;
using SoundLinkHelper.Infrastructure;

namespace SoundLinkHelper.Service;

/// <summary>
/// The Windows service (runs as LocalSystem from %ProgramFiles%\SoundLinkHelper): performs, for the tray app that runs
/// without administrator rights, the actions that need them — reconnecting a device's Bluetooth profiles and restarting
/// Windows audio — so that neither asks for UAC.
/// </summary>
internal sealed class BluetoothService
{
    private readonly CancellationTokenSource _stopping = new();
    private Task? _pipe;

    public void Start()
    {
        Log.Info($"Service {AppInfo.Version} starting ({Environment.ProcessPath})");
        _pipe = Task.Run(() => ServicePipe.ServeAsync(HandleAsync, _stopping.Token));
    }

    /// <summary>Session and power events: nothing to do for them (they are logged by the host).</summary>
    public void OnTrigger(ServiceTrigger trigger)
    {
    }

    public void Stop()
    {
        _stopping.Cancel();
        try
        {
            _pipe?.Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException)
        {
        }
    }

    private async Task<ServiceResponse> HandleAsync(ServiceRequest request, Action<string> progress, CancellationToken ct)
    {
        switch (request.Command)
        {
            case ServiceCommands.Ping:
                return new ServiceResponse { Ok = true, Version = AppInfo.Version };

            case ServiceCommands.Shutdown:
                // Answer first, then stop: the caller waits for the service to reach "stopped".
                _ = Task.Run(async () =>
                {
                    await Task.Delay(200);
                    ServiceHost.RequestStop();
                });
                return ServiceResponse.Success();

            case ServiceCommands.Reinstall:
            {
                if (request.Address is 0 or > 0xFFFFFFFFFFFF)
                {
                    return ServiceResponse.Failure("Invalid address.");
                }

                Log.Info($"Request: reinstall services of {BluetoothAddress.Format(request.Address)} (full = {request.Full})");
                int error = await Task.Run(() => NativeBluetooth.ReinstallServices(request.Address, TimeSpan.FromSeconds(1), request.Services, request.Full), ct);
                return new ServiceResponse { Ok = error == 0, Code = error };
            }

            case ServiceCommands.RestartAudio:
            {
                Log.Info("Request: restart Windows audio");
                int error = await Task.Run(WindowsAudio.Restart, ct);
                return new ServiceResponse { Ok = error == 0, Code = error };
            }

            default:
                return ServiceResponse.Failure($"Unknown command '{request.Command}'.");
        }
    }
}
