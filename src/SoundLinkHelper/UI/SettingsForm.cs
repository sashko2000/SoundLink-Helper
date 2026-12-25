using SoundLinkHelper.Bluetooth;
using SoundLinkHelper.Infrastructure;
using SoundLinkHelper.Localization;
using SoundLinkHelper.Service;

namespace SoundLinkHelper.UI;

[System.ComponentModel.DesignerCategory("Code")] // built in code: keeps Visual Studio from opening the designer and creating a .resx
internal sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;

    private readonly ListView _list;
    private readonly Button _refresh;
    private readonly Button _ok;
    private readonly Button _cancel;
    private readonly NumericUpDown _timeout;
    private readonly NumericUpDown _lowBattery;
    private readonly CheckBox _notifications;
    private readonly CheckBox _watchMicrophone;
    private readonly CheckBox _restoreMicrophone;
    private readonly CheckBox _checkUpdates;
    private readonly string _updateNotifiedVersion;
    private readonly CheckBox _autoStart;
    private readonly ComboBox _language;
    private readonly Label _status;

    private readonly GroupBox _servicesGroup;
    private readonly CheckBox _autoServices;
    private readonly CheckedListBox _services;
    private readonly Label _servicesNote;


    private readonly Label _serviceInfo;
    private readonly Label _serviceStatus;
    private readonly Button _serviceInstall;
    private readonly Button _serviceRemove;

    private bool _loaded;
    private bool _updatingServices;
    private ListViewItem? _servicesItem;
    private int _servicesVersion;

    /// <summary>New settings if the user clicked "Save"; otherwise null.</summary>
    public AppSettings? Result { get; private set; }

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;

        Text = Strings.SettingsTitle;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = SystemFonts.MessageBoxFont ?? Font;
        MinimumSize = new Size(640, 600);
        Size = new Size(800, 760);
        ShowInTaskbar = true;
        Icon = TrayIconFactory.Create();

        var hint = new Label
        {
            Text = Strings.SettingsHint,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            Padding = new Padding(0, 0, 0, 6),
        };

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            CheckBoxes = true,
            FullRowSelect = true,
            GridLines = false,
            HideSelection = false,
            MultiSelect = false,
        };
        _list.Columns.Add(Strings.ColumnDevice, 220);
        _list.Columns.Add(Strings.ColumnAddress, 130);
        _list.Columns.Add(Strings.ColumnType, 200);
        _list.Columns.Add(Strings.ColumnStatus, 120);
        _list.SelectedIndexChanged += async (_, _) => await ShowServicesForSelectionAsync();

        _refresh = new Button { Text = Strings.SettingsRefresh, AutoSize = true };
        _refresh.Click += async (_, _) => await LoadDevicesAsync();

        _status = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };

        var listButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        listButtons.Controls.Add(_refresh);
        listButtons.Controls.Add(_status);

        // --- Devices tab: services to reconnect for the selected device ---
        _autoServices = new CheckBox
        {
            Text = Strings.ServicesAuto,
            AutoSize = true,
            Dock = DockStyle.Top,
        };
        _autoServices.CheckedChanged += (_, _) => OnServicesEdited();

        _services = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
        };
        // ItemCheck fires before the state changes, so apply the edit afterwards.
        _services.ItemCheck += (_, _) => BeginInvoke(OnServicesEdited);

        _servicesNote = new Label
        {
            Text = Strings.ServicesNote,
            AutoSize = true,
            Dock = DockStyle.Bottom,
            ForeColor = SystemColors.GrayText,
            Padding = new Padding(0, 4, 0, 0),
        };

        _servicesGroup = new GroupBox
        {
            Text = Strings.ServicesGroup,
            Dock = DockStyle.Fill,
            Height = 190,
            Padding = new Padding(8),
            Enabled = false,
        };
        _servicesGroup.Controls.Add(_services);
        _servicesGroup.Controls.Add(_servicesNote);
        _servicesGroup.Controls.Add(_autoServices);

        // --- General options ---
        _timeout = new NumericUpDown
        {
            Minimum = 5,
            Maximum = 120,
            Value = Math.Clamp(settings.ConnectTimeoutSeconds, 5, 120),
            Width = 70,
        };
        _lowBattery = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 50,
            Value = Math.Clamp(settings.LowBatteryThreshold, 0, 50),
            Width = 70,
        };
        _notifications = new CheckBox { Text = Strings.SettingsNotifications, AutoSize = true, Checked = settings.ShowNotifications };
        _autoStart = new CheckBox { Text = Strings.SettingsAutoStart, AutoSize = true, Checked = AutoStart.IsEnabled };
        _watchMicrophone = new CheckBox { Text = Strings.SettingsWatchMicrophone, AutoSize = true, Checked = settings.WatchMicrophone };
        _restoreMicrophone = new CheckBox
        {
            Text = Strings.SettingsRestoreMicrophone,
            AutoSize = true,
            Checked = settings.RestoreMicrophoneAutomatically,
            Enabled = settings.WatchMicrophone,
            Margin = new Padding(22, 3, 3, 0),
        };
        _watchMicrophone.CheckedChanged += (_, _) => _restoreMicrophone.Enabled = _watchMicrophone.Checked;
        _checkUpdates = new CheckBox { Text = Strings.SettingsCheckUpdates, AutoSize = true, Checked = settings.CheckForUpdates };
        _updateNotifiedVersion = settings.UpdateNotifiedVersion;
        var restoreMicrophoneNote = new Label
        {
            Text = Strings.SettingsRestoreMicrophoneNote,
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            MaximumSize = new Size(560, 0),
            Margin = new Padding(40, 0, 3, 6),
        };

        var options = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(8) };
        options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        _language.Items.Add(new LanguageItem("", Strings.SettingsLanguageSystem));
        foreach (var (code, nativeName) in AppLanguage.Supported)
        {
            _language.Items.Add(new LanguageItem(code, nativeName));
        }
        _language.SelectedItem = _language.Items.Cast<LanguageItem>()
            .FirstOrDefault(l => string.Equals(l.Code, settings.Language, StringComparison.OrdinalIgnoreCase))
            ?? _language.Items[0];

        options.Controls.Add(new Label { Text = Strings.SettingsLanguage, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        options.Controls.Add(_language, 1, 0);
        options.Controls.Add(new Label { Text = Strings.SettingsLowBattery, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        options.Controls.Add(_lowBattery, 1, 1);
        options.Controls.Add(_notifications, 0, 2);
        options.SetColumnSpan(_notifications, 2);
        options.Controls.Add(_autoStart, 0, 3);
        options.SetColumnSpan(_autoStart, 2);
        options.Controls.Add(_watchMicrophone, 0, 4);
        options.SetColumnSpan(_watchMicrophone, 2);
        options.Controls.Add(_restoreMicrophone, 0, 5);
        options.SetColumnSpan(_restoreMicrophone, 2);
        options.Controls.Add(restoreMicrophoneNote, 0, 6);
        options.SetColumnSpan(restoreMicrophoneNote, 2);
        options.Controls.Add(_checkUpdates, 0, 7);
        options.SetColumnSpan(_checkUpdates, 2);

        // The form is shown modelessly (Show, not ShowDialog), so a button's DialogResult does not close it:
        // both buttons close the form explicitly.
        _ok = new Button { Text = Strings.SettingsSave, AutoSize = true };
        _ok.Click += (_, _) => Save();
        _cancel = new Button { Text = Strings.SettingsCancel, AutoSize = true };
        _cancel.Click += (_, _) => Close();
        AcceptButton = _ok;
        CancelButton = _cancel;

        // Dialog buttons live in a separate panel docked to the bottom, so they stay visible at any size.
        var dialogButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(12, 6, 12, 12),
        };
        dialogButtons.Controls.Add(_cancel);
        dialogButtons.Controls.Add(_ok);

        // --- Background service ---
        _serviceInfo = new Label { Text = Strings.ServiceInfo, AutoSize = true, Margin = new Padding(3, 3, 3, 6) };
        _serviceInstall = new Button { Text = Strings.ServiceInstall, AutoSize = true };
        _serviceInstall.Click += async (_, _) => await InstallServiceAsync();
        _serviceRemove = new Button { Text = Strings.ServiceRemove, AutoSize = true };
        _serviceRemove.Click += async (_, _) => await RemoveServiceAsync();
        _serviceStatus = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };

        var serviceButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        serviceButtons.Controls.Add(_serviceInstall);
        serviceButtons.Controls.Add(_serviceRemove);

        var serviceLayout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        serviceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        serviceLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        serviceLayout.Controls.Add(_serviceInfo, 0, 0);
        serviceLayout.SetColumnSpan(_serviceInfo, 2);
        serviceLayout.Controls.Add(serviceButtons, 0, 1);
        serviceLayout.Controls.Add(_serviceStatus, 1, 1);

        var serviceGroup = new GroupBox
        {
            Text = Strings.ServiceGroup,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8),
        };
        serviceGroup.Controls.Add(serviceLayout);

        // --- Tabs: the devices first, then the general options with the background service ---
        var generalLayout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(0) };
        generalLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        generalLayout.Controls.Add(options, 0, 0);
        serviceGroup.Margin = new Padding(11, 3, 11, 3);
        generalLayout.Controls.Add(serviceGroup, 0, 1);
        var generalPage = new TabPage(Strings.TabGeneral) { AutoScroll = true, UseVisualStyleBackColor = true };
        generalPage.Controls.Add(generalLayout);

        var timeoutRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
        timeoutRow.Controls.Add(new Label { Text = Strings.SettingsTimeout, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 6, 3) });
        timeoutRow.Controls.Add(_timeout);

        var devicesLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(8) };
        // The column is pinned to the page width, otherwise long text stretches the layout past the edge.
        devicesLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        devicesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        devicesLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        devicesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        devicesLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
        devicesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        devicesLayout.Controls.Add(hint, 0, 0);
        devicesLayout.Controls.Add(_list, 0, 1);
        devicesLayout.Controls.Add(listButtons, 0, 2);
        devicesLayout.Controls.Add(_servicesGroup, 0, 3);
        devicesLayout.Controls.Add(timeoutRow, 0, 4);
        var devicesPage = new TabPage(Strings.TabDevices) { UseVisualStyleBackColor = true };
        devicesPage.Controls.Add(devicesLayout);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(devicesPage);
        tabs.TabPages.Add(generalPage);
        var root = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 12, 12, 0) };
        root.Controls.Add(tabs);

        // Wrap long labels to the page width.
        void Wrap()
        {
            int width = Math.Max(100, tabs.DisplayRectangle.Width - 40);
            hint.MaximumSize = new Size(width, 0);
            _servicesNote.MaximumSize = new Size(Math.Max(100, width - 20), 0);
            _serviceInfo.MaximumSize = new Size(Math.Max(100, width - 30), 0);
            _serviceStatus.MaximumSize = new Size(Math.Max(100, width - 330), 0);
        }
        tabs.SizeChanged += (_, _) => Wrap();

        Controls.Add(root);
        Controls.Add(dialogButtons); // added after root so that Dock.Bottom is laid out first
        Wrap();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await RefreshServiceStateAsync();
        await LoadDevicesAsync();
    }

    private async Task LoadDevicesAsync()
    {
        // Keep the user's checks and settings across list refreshes.
        var checkedKeys = _loaded
            ? _list.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => ((SavedDevice)i.Tag!).Key).ToHashSet()
            : _settings.Devices.Select(d => d.Key).ToHashSet();
        var knownSaved = (_loaded
            ? _list.Items.Cast<ListViewItem>().Select(i => (SavedDevice)i.Tag!)
            : _settings.Devices).ToDictionary(d => d.Key);

        _refresh.Enabled = false;
        _status.Text = Strings.SettingsSearching;
        try
        {
            var paired = await BluetoothManager.GetPairedDevicesAsync();

            _list.BeginUpdate();
            _servicesItem = null;
            _list.Items.Clear();

            foreach (var device in paired)
            {
                var saved = knownSaved.TryGetValue(device.Key, out var existing)
                    ? existing with { Name = device.Name }
                    : device.ToSaved();

                var item = new ListViewItem(device.Name)
                {
                    Tag = saved,
                    Checked = checkedKeys.Contains(device.Key),
                };
                item.SubItems.Add(BluetoothAddress.Format(device.Address));
                item.SubItems.Add(device.Kind + (device.IsLowEnergy ? "" : " (Classic)"));
                item.SubItems.Add(device.IsConnected ? Strings.StatusConnected : Strings.StatusNotConnected);
                _list.Items.Add(item);
            }

            // Previously selected devices that are no longer paired.
            var pairedKeys = paired.Select(p => p.Key).ToHashSet();
            foreach (var saved in knownSaved.Values.Where(s => !pairedKeys.Contains(s.Key) && checkedKeys.Contains(s.Key)))
            {
                var item = new ListViewItem(saved.DisplayName) { Tag = saved, Checked = true, ForeColor = SystemColors.GrayText };
                item.SubItems.Add(BluetoothAddress.Format(saved.Address));
                item.SubItems.Add(saved.IsLowEnergy ? "BLE" : "Classic");
                item.SubItems.Add(Strings.StatusNotFound);
                _list.Items.Add(item);
            }

            _list.EndUpdate();
            _loaded = true;
            _status.Text = paired.Count == 0
                ? Strings.SettingsNoneFound
                : Strings.SettingsFoundCount(paired.Count);

            // Select the first checked device right away to show its services.
            var first = _list.Items.Cast<ListViewItem>().FirstOrDefault(i => i.Checked) ?? (_list.Items.Count > 0 ? _list.Items[0] : null);
            if (first is not null)
            {
                first.Selected = true;
            }
            else
            {
                await ShowServicesForSelectionAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Failed to list devices", ex);
            _status.Text = Strings.SettingsError(ex.Message);
        }
        finally
        {
            _refresh.Enabled = true;
        }
    }

    private sealed record LanguageItem(string Code, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record ServiceItem(Guid Id)
    {
        public override string ToString()
        {
            if (NativeBluetooth.IsInformational(Id))
            {
                return $"{NativeBluetooth.Describe(Id)} ({Strings.ServiceHintDeviceInfo})";
            }

            if (!NativeBluetooth.IsKnown(Id))
            {
                return Strings.ServiceVendor(Id);
            }

            string name = NativeBluetooth.Describe(Id);
            string? hint = Id == NativeBluetooth.HidServiceClass ? Strings.ServiceHintHid
                : Id == NativeBluetooth.A2dpSinkServiceClass ? Strings.ServiceHintAudio
                : Id == NativeBluetooth.HandsFreeServiceClass || Id == NativeBluetooth.HeadsetServiceClass ? Strings.ServiceHintMicrophone
                : Id == NativeBluetooth.AvrcpServiceClass ? Strings.ServiceHintControls
                : null;
            return hint is null ? name : $"{name} ({hint})";
        }
    }

    private async Task ShowServicesForSelectionAsync()
    {
        var item = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0] : null;
        if (item is null)
        {
            // Selection cleared (e.g. while moving to another row): keep the current panel.
            if (_list.Items.Count == 0)
            {
                ResetServicesPanel(Strings.ServicesGroup, enabled: false);
            }

            return;
        }

        var saved = (SavedDevice)item.Tag!;
        int version = ++_servicesVersion;
        _servicesItem = null;

        if (saved.IsLowEnergy)
        {
            ResetServicesPanel(Strings.ServicesGroupBle(saved.DisplayName), enabled: false);
            return;
        }

        ResetServicesPanel(Strings.ServicesGroupLoading(saved.DisplayName), enabled: false);

        Guid[]? installed;
        try
        {
            installed = await Task.Run(() => NativeBluetooth.TryGetInstalledServices(saved.Address));
        }
        catch (Exception ex)
        {
            Log.Error("Failed to list services", ex);
            installed = null;
        }

        if (version != _servicesVersion)
        {
            return; // the user has already selected another device
        }

        if (installed is null)
        {
            ResetServicesPanel(Strings.ServicesGroupNotFound(saved.DisplayName), enabled: false);
            return;
        }

        // A manually saved service may have been left disabled (e.g. after a failure), so show it too.
        var all = installed.Concat(saved.Services ?? []).Distinct()
            .OrderByDescending(NativeBluetooth.IsKnown)
            .ToList();
        var defaults = NativeBluetooth.DefaultServices(installed).ToHashSet();
        bool auto = saved.Services is null;

        _updatingServices = true;
        try
        {
            _servicesGroup.Text = Strings.ServicesGroupFor(saved.DisplayName);
            _services.Items.Clear();
            foreach (var id in all)
            {
                bool isChecked = auto ? defaults.Contains(id) : saved.Services!.Contains(id);
                _services.Items.Add(new ServiceItem(id), isChecked);
            }

            _autoServices.Checked = auto;
            _services.Enabled = !auto;
            _servicesGroup.Enabled = true;
            _servicesItem = item;
        }
        finally
        {
            _updatingServices = false;
        }
    }

    private void ResetServicesPanel(string title, bool enabled)
    {
        _updatingServices = true;
        try
        {
            _servicesGroup.Text = title;
            _services.Items.Clear();
            _autoServices.Checked = true;
            _servicesGroup.Enabled = enabled;
        }
        finally
        {
            _updatingServices = false;
        }
    }

    private void OnServicesEdited()
    {
        if (_updatingServices || _servicesItem is null || _servicesItem.ListView is null)
        {
            return;
        }

        var saved = (SavedDevice)_servicesItem.Tag!;

        if (_autoServices.Checked)
        {
            // Show what will be selected automatically.
            _updatingServices = true;
            try
            {
                var installed = _services.Items.Cast<ServiceItem>().Select(s => s.Id).ToList();
                var defaults = NativeBluetooth.DefaultServices(installed).ToHashSet();
                for (int i = 0; i < _services.Items.Count; i++)
                {
                    _services.SetItemChecked(i, defaults.Contains(((ServiceItem)_services.Items[i]).Id));
                }
            }
            finally
            {
                _updatingServices = false;
            }

            _services.Enabled = false;
            _servicesItem.Tag = saved with { Services = null };
        }
        else
        {
            _services.Enabled = true;
            var selected = _services.CheckedItems.Cast<ServiceItem>().Select(s => s.Id).ToList();
            // An empty selection means "automatic", otherwise there would be nothing to reconnect.
            _servicesItem.Tag = saved with { Services = selected.Count > 0 ? selected : null };
        }
    }

    private async Task RefreshServiceStateAsync(string? status = null)
    {
        var state = await Task.Run(ServiceInstaller.GetState);
        string? version = state == ServiceState.Running ? await PrivilegedActions.GetServiceVersionAsync() : null;
        if (IsDisposed)
        {
            return;
        }

        bool outdated = version is not null && version != AppInfo.Version;
        _serviceInstall.Text = state == ServiceState.NotInstalled ? Strings.ServiceInstall
            : outdated ? Strings.ServiceUpdate
            : Strings.ServiceReinstall;
        _serviceRemove.Enabled = state != ServiceState.NotInstalled;
        _serviceInstall.Enabled = true;
        _serviceStatus.Text = status ?? state switch
        {
            ServiceState.NotInstalled => Strings.ServiceNotInstalled,
            ServiceState.Running when outdated => Strings.ServiceRunningOutdated(version),
            ServiceState.Running => Strings.ServiceRunning(version ?? "?"),
            ServiceState.Starting => Strings.ServiceStarting,
            _ => Strings.ServiceStopped,
        };
    }

    private async Task InstallServiceAsync()
    {
        _serviceInstall.Enabled = false;
        _serviceRemove.Enabled = false;
        _serviceStatus.Text = Strings.ServiceInstalling;
        string? status = null;
        try
        {
            await ServiceInstaller.InstallAsync();
            // Give the service a moment to open its pipe before showing its state.
            for (int i = 0; i < 20 && await PrivilegedActions.GetServiceVersionAsync() is null; i++)
            {
                await Task.Delay(500);
            }
        }
        catch (OperationCanceledException)
        {
            status = Strings.OperationCancelled;
        }
        catch (Exception ex)
        {
            Log.Error("Service installation failed", ex);
            status = Strings.ServiceFailed(ex.Message);
        }

        if (!IsDisposed)
        {
            await RefreshServiceStateAsync(status);
        }
    }

    private async Task RemoveServiceAsync()
    {
        _serviceInstall.Enabled = false;
        _serviceRemove.Enabled = false;
        string? status = null;
        try
        {
            await ServiceInstaller.UninstallAsync();
        }
        catch (OperationCanceledException)
        {
            status = Strings.OperationCancelled;
        }
        catch (Exception ex)
        {
            Log.Error("Service removal failed", ex);
            status = Strings.ServiceFailed(ex.Message);
        }

        if (!IsDisposed)
        {
            await RefreshServiceStateAsync(status);
        }
    }

    /// <summary>Devices for the tray menu: the checked ones.</summary>
    private List<SavedDevice> CurrentDevices() => _loaded
        ? _list.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => (SavedDevice)i.Tag!).ToList()
        : _settings.Devices;

    private void Save()
    {
        try
        {
            if (AutoStart.IsEnabled != _autoStart.Checked)
            {
                AutoStart.Set(_autoStart.Checked);
            }
        }
        catch (Exception ex)
        {
            // Keep the window open so the user can change the choice or try again.
            Log.Error("Failed to change autostart", ex);
            MessageBox.Show(this, Strings.SettingsAutoStartFailed(ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Result = new AppSettings
        {
            Devices = CurrentDevices(),
            ConnectTimeoutSeconds = (int)_timeout.Value,
            ShowNotifications = _notifications.Checked,
            LowBatteryThreshold = (int)_lowBattery.Value,
            WatchMicrophone = _watchMicrophone.Checked,
            RestoreMicrophoneAutomatically = _watchMicrophone.Checked && _restoreMicrophone.Checked,
            CheckForUpdates = _checkUpdates.Checked,
            UpdateNotifiedVersion = _updateNotifiedVersion,
            Language = (_language.SelectedItem as LanguageItem)?.Code ?? "",
        };

        Close();
    }
}
