# SoundLink Helper

**Bluetooth speakers and headsets on Windows that keep their microphone.** A small tray app for the everyday
Bluetooth audio troubles of Windows:

- **brings back a microphone Windows did not connect**: a speaker or headset often connects with sound only
  (“Connected audio” instead of “Connected mic, audio”). The app notices it and restarts just that device's Hands-Free
  profile — the microphone appears in a couple of seconds, music keeps playing;
- **repairs a microphone that is stuck** in one click, or automatically — but never during a call;
- **Restart Windows audio**: when sound or the microphone stops working everywhere and otherwise only a reboot would help;
- **reconnects any paired Bluetooth device in one click** from the tray menu — speakers, headphones, multi-host
  keyboards and mice — and shows its **battery level**, with a warning when it runs low;
- **updates itself** from GitHub releases (only when you click).

SoundLink Helper is not affiliated with or endorsed by Bose; SoundLink is a trademark of Bose Corporation. The app
works with Bluetooth audio devices of any brand.

It grew out of [MagicSwitcher](https://github.com/sashko2000/magic-switcher), an app for the Apple Magic Keyboard on
Windows; the Bluetooth audio part moved here.

## Download

From the [Releases](../../releases) page get either:

- **`SoundLinkHelper-<version>-win-x64.msi`** — the installer. It installs the app to `Program Files\SoundLinkHelper`,
  adds a Start menu shortcut, installs the background service, starts the app and makes it start with Windows. Later
  versions are offered by the app itself (see [Updates](#updates)), or just run the newer `.msi`: it replaces the
  installed version, and your settings are kept. Uninstall it in Windows Settings → Apps;
- **`SoundLinkHelper-<version>-win-x64.zip`** — the portable version: unzip the `SoundLinkHelper` folder anywhere and
  run `SoundLinkHelper.exe` in it; the background service is installed from the settings.

No .NET runtime is needed for either.

### Windows or your antivirus may warn about it

The app is **not code-signed** yet, so Windows SmartScreen may warn on the first start (**More info → Run anyway**),
and an antivirus may flag the download: a new, unsigned program that does what this one does looks suspicious to
heuristics. What it does, and why:

- a **Windows service running as LocalSystem** — to reconnect a device's Bluetooth profiles and restart Windows audio
  without asking for administrator rights each time;
- **asks GitHub once a day for the latest release** (can be turned off in the settings) and, only when you click to
  install it, downloads its installer from GitHub.

The app makes no other network connections and collects no data. All the source code is here, and the release files
are built from it by GitHub Actions (`.github/workflows/release.yml`). If your antivirus flags a release, please open
an issue with the detection name.

## The microphone of a speaker or headset

Windows gives a Bluetooth speaker or headset two ways to play sound: music (A2DP, stereo, no microphone) and Hands-Free
(the microphone, telephone quality). The microphone exists only while the Hands-Free connection is up, and that is
where things go wrong.

**Missing right after connecting.** Windows loads the device's Hands-Free driver but does not finish the Hands-Free
connection with it, and never tries again: Windows shows “Connected audio”, and apps see no microphone. Seen with
different speakers and headphones, with Intel's and Microsoft's Bluetooth audio drivers alike. When a device connects
without a microphone, SoundLink Helper waits 15 seconds and, if the microphone is still not there, restarts only that
device's Hands-Free profile: the microphone appears in a couple of seconds, music keeps playing, and Windows audio is not
restarted. Once per connection, through the background service, and not while an app records from a microphone.

**Lost while connected.** Sometimes the microphone does not come back even after reconnecting the device: the audio
path in Windows is stuck. The app checks every connected Bluetooth audio device twice a minute; a device without its
microphone for a minute gets a notification — click it, or choose **Restore the microphone of “Name”** in the tray menu.
That restarts Windows audio (see below) and reconnects the device.

**Settings → General**: *Notify when a Bluetooth speaker or headset loses its microphone* (on by default) and *Restore
the microphone automatically* (off by default: restarting audio interrupts sound in all apps for a few seconds; it needs
the background service). A device is repaired automatically at most once in 15 minutes (or again after you turn it off
and on); when the repair does not help, the tray menu item stays for another try.

**Never during a call.** While any app records from a microphone (Teams, Zoom, a browser — Windows keeps this for its
microphone privacy indicator), automatic repairs wait, and after the app lets the microphone go they wait 30 seconds
more: the device then switches back from Hands-Free and often gets its microphone back by itself. Choosing **Restore the
microphone** or **Restart Windows audio** yourself during a call asks first.

A tip for calls: Teams or Zoom with the speaker's microphone switch the speaker to Hands-Free, which sounds like a
phone. With the laptop's microphone selected in the call app and the speaker as the speaker, it stays in music quality.

## Sound stopped working everywhere: Restart Windows audio

On some laptops the audio driver occasionally gets stuck: the speakers, the microphone and Bluetooth audio stop working
at once (on Intel Smart Sound laptops Bluetooth audio goes through the same audio DSP), turning the speaker off and on
does not help, and a reboot does. **Restart Windows audio** (tray menu → **Troubleshooting**) restarts the Windows audio
services (`AudioEndpointBuilder`, `Audiosrv` and the services that depend on them) and, while they are stopped, the audio
DSP's Bluetooth devices (“Intel Smart Sound Technology for Bluetooth Audio / LE Audio”). Then it reconnects the selected
speakers and headsets that are connected. It goes through the background service (no prompt) or asks for a UAC
confirmation. If even this does not bring the sound back, the driver itself is stuck and only a reboot helps.

## Devices in the tray menu and how connecting works

1. On the **Devices** tab of the settings, check any paired devices (the list comes from Windows: Classic and BLE):
   speakers, headphones, headsets, multi-host keyboards, mice.
2. Each of them gets an item in the tray icon menu:
   - **Connect “Name”** if the device is not connected to this PC;
   - **Reconnect “Name”** with a check mark (and the battery level) if it is connected.
3. When you click the item:
   - **Classic (BR/EDR), not connected**: an uncached SDP query makes the adapter page the device; if that is not
     enough, the device's standard profiles are reinstalled (`BluetoothSetServiceState` disable → enable), and Windows
     initiates the connection again.
   - **Classic, already connected**: the services selected for the device are reinstalled (by default all audio
     profiles — A2DP, Hands-Free, Headset, AVRCP — for speakers and headsets, HID for keyboards and mice). This is the
     same as “Disconnect → Connect” in Windows Settings. Each service takes about 3 seconds.
   - **BLE**: `GattSession.MaintainConnection = true` plus an uncached GATT query. The public Windows API offers no way
     to force-disconnect an active BLE connection.
4. The app waits until the connection has held steadily for a few seconds and shows a notification. For a speaker or
   headset it also checks that the microphone is back; if the device came back with audio only, all audio profiles are
   reconnected once more, and if the microphone is still missing, the notification says so.

> ⚠️ The result depends on the device firmware. Speakers that support only one connection at a time may refuse until
> they are disconnected from the other computer or phone. Multi-channel keyboards (Logitech, Keychron, Microsoft…) often
> accept an incoming connection from a host paired on another channel; some only listen on the active channel and
> cannot be switched from software at all.

The app does not pair devices: it works with devices that are already paired with Windows.

## Battery level

If a connected device reports its battery level, it is shown in the menu item and in the tray icon tooltip. Sources, in
order: the value Windows shows in Settings → Bluetooth & devices (Hands-Free speakers and headsets, many BLE devices); the
standard GATT Battery Service for BLE devices; the device's HID reports (Battery Strength / State Of Charge, and Apple's
report `0x90`). When the level drops to the configured threshold (15% by default, 0 turns it off), a notification is
shown.

## The tray menu

- **Your devices**: connect or reconnect, with the battery level.
- **Restore the microphone of “Name”**: appears only while a speaker or headset is connected without its microphone.
- **Install version X**: appears only while a newer version is available.
- **Troubleshooting**: **Restart Windows audio**, **Check for updates**, the logs.
- **Settings**, **Exit**. Double-clicking the icon opens the settings.

## Settings

- **Devices** tab: devices to show in the tray menu, the **services to reconnect** for each Classic device (Automatic,
  or a manual selection) and the connection timeout.
- **General** tab: language, low battery warning threshold, notifications, start with Windows, the microphone options,
  checking for updates, and the **background service** (install, update or remove).

## Updates

A minute after start and then once a day the app asks GitHub for the latest release. When there is a newer one, you get
one notification and a bold **Install version X** item at the top of the tray menu; nothing is installed until you click
one of them. Then the app downloads the release's `.msi`, checks it against the SHA-256 that GitHub publishes for every
release file (a file that does not match is deleted, and nothing is installed) and starts it: Windows asks for
administrator rights, and the installer upgrades in place — settings and the service stay, and the new version starts by
itself. The installer's log is `%TEMP%\SoundLinkHelper-update.log`. A copy started from the `.zip` cannot update itself:
the item opens the release page instead.

Updates are not installed silently by the background service on purpose: the app is not code-signed yet, so only the
download over HTTPS and GitHub's checksum vouch for the file, and a program running as LocalSystem should not install
something on that alone.

## Administrator rights

The app runs without administrator rights. The actions that need them — reinstalling device services
(`BluetoothSetServiceState` may return `ERROR_ACCESS_DENIED`) and restarting Windows audio — go through the background
service when it is installed. Without the service, the app asks for a UAC confirmation when Windows denies an action,
and does not restart the Hands-Free profile automatically.

## Languages

English, Russian and Ukrainian. By default the Windows display language is used (English if it is not supported); it
can be changed in **Settings**. Strings live in `src/SoundLinkHelper/Localization/Strings*.resx`.

## Requirements

- Windows 10 2004 (19041) or Windows 11
- To build: .NET 10 SDK; the installer needs the WiX 7 SDK (restored by `dotnet build`)

## Build and release

```powershell
dotnet publish src/SoundLinkHelper -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish\SoundLinkHelper
dotnet build installer -c Release -p:Version=1.0.0 -p:AppDir="$PWD\publish\SoundLinkHelper"
```

Pushing a version tag builds the app on GitHub Actions and publishes a release with the installer and the archive; the
version is taken from the tag:

```powershell
git tag v1.0.0
git push origin v1.0.0
```

The service is not described in the MSI tables: the installer calls `SoundLinkHelper.exe --install-service` and
`--uninstall-service`, the same code the portable version uses.

## Files

| Path | Purpose |
|---|---|
| `%AppData%\SoundLinkHelper\settings.json` | settings (devices and services, timeout, language, battery threshold, microphone options) |
| `%AppData%\SoundLinkHelper\log.txt` | log (tray menu → **Troubleshooting** → **Open log**) |
| `%ProgramFiles%\SoundLinkHelper\` | the installed app / the service's copy of the app |
| `%ProgramData%\SoundLinkHelper\service-log.txt` | service log (tray menu → **Troubleshooting** → **Open service log**) |

## Project structure

```
src/SoundLinkHelper/
├─ Program.cs                     — entry point: tray app, service (--service), elevated helpers
├─ Bluetooth/
│  ├─ BluetoothManager.cs         — device enumeration and reconnect logic
│  ├─ DeviceStatusMonitor.cs      — tracks ConnectionStatus for the menu
│  ├─ AudioEndpoints.cs           — does a speaker or headset have its microphone
│  ├─ MicrophoneWatcher.cs        — notices audio devices without their microphone
│  ├─ MicrophoneUse.cs            — which apps record from a microphone now (no repair during a call)
│  ├─ NativeBluetooth*.cs         — P/Invoke to bthprops.cpl (service reinstall)
│  ├─ BatteryReader.cs            — battery level: Windows property, BLE GATT
│  ├─ HidBatteryReader.cs         — battery level from HID reports
│  └─ Models.cs
├─ Infrastructure/                — settings, log, autostart, UAC, updates from GitHub (Updater.cs)
├─ Service/
│  ├─ ServiceHost.cs              — Windows service plumbing
│  ├─ BluetoothService.cs         — the service: commands from the tray app
│  ├─ ServicePipe.cs              — named pipe protocol between the tray app and the service
│  ├─ ServiceInstaller.cs         — installs to Program Files, registers / removes the service
│  ├─ PrivilegedActions.cs        — admin actions: through the service, or with UAC
│  └─ WindowsAudio.cs             — restarts the audio services and Intel Smart Sound Bluetooth audio
├─ Localization/                  — Strings*.resx (en/ru/uk), language selection
└─ UI/
   ├─ TrayApplicationContext.cs   — tray icon and menu (…Updates.cs: updates)
   ├─ SettingsForm.cs             — settings window
   └─ TrayIconFactory.cs          — icon drawn at runtime
installer/                        — the MSI installer (WiX)
```

## License

[MIT](LICENSE).

## Support the project

If you find the app useful, you can [buy the author a coffee ☕](https://buymeacoffee.com/sashko2000).
