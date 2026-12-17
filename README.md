# PC Monitor USB 2.5

[Português (Brasil)](README.pt-BR.md)

PC Monitor USB turns a compatible Android phone into a lightweight USB hardware display, **now-playing screen and home-made Stream Deck** for Windows. Normal operation requires no Wi-Fi, internet connection, cloud service, account, telemetry, or subscription.

## What's new in 2.5

- **MEDIA tab:** see what is playing on the PC (Spotify, browsers, VLC… any app that uses the Windows media controls) with album art, title, artist, progress, previous / play-pause / next, mute and a Windows volume slider.
- **DECK tab:** a configurable button grid with icons and colors, up to 8 swipeable pages and 3×2 to 6×3 layouts. Tap **EDIT** to choose each button's action, label, icon, color and position directly on the phone.
- **Buttons editor on Windows:** create up to 12 custom buttons that open a program, open a website, or send a keyboard shortcut you **record by pressing it**. Free keys F13–F24 for OBS/Discord/games, 32 icons shared with the phone, **Test on this PC**, live validation and undo.
- **Dedicated panel mode (PCMonitorOS):** the phone can boot straight into the panel as its home screen, with a PIN-protected admin menu and a staged, reversible debloat. See [docs/PCMONITOROS.md](docs/PCMONITOROS.md).
- Cleaner typography (tabular digits that do not jump), dark tab bar, server/phone status in the Windows header and grouped settings.

The full list is in the [CHANGELOG](CHANGELOG.md).

## Main features

- CPU temperature, usage, current clock, and package power when exposed by the hardware.
- GPU temperature, hotspot, usage, core/VRAM clocks, VRAM, power, and fan readings when available.
- RAM, optional network throughput, and disk activity.
- Real foreground-game FPS measured through the embedded official PresentMon console component; no estimated or invented FPS.
- Three modes on the phone — **Monitor**, **Media** and **Deck** — in portrait and landscape.
- Media, volume, desktop, screenshot, task view, lock, Explorer, Calculator, Settings, Task Manager, Steam, AMD Software, and up to 12 custom allowlisted actions.
- The panel follows the Windows accent color automatically.
- Automatic USB detection, `adb reverse`, APK installation/update, and app launch after initial authorization.
- Local-only server bound to `127.0.0.1`.
- English and Brazilian Portuguese on Windows and Android.
- Optional local Wake-on-LAN screen for turning the PC on from the phone while the USB panel is disconnected.

## Android interface

The images below were captured in landscape orientation from the release APK running on a real Samsung Galaxy J4 Core. Sensor readings are live examples and vary by computer and workload.

| Monitor | Deck |
| --- | --- |
| <img src="docs/screenshots/monitor-landscape.png" alt="Monitor mode in landscape orientation" width="680"> | <img src="docs/screenshots/deck-landscape.png" alt="Deck mode with icon buttons" width="680"> |

| Deck — edit mode | Disconnected / Wake-on-LAN |
| --- | --- |
| <img src="docs/screenshots/deck-edit-landscape.png" alt="Deck edit mode with grid, page and reset tools" width="680"> | <img src="docs/screenshots/wake-on-lan-landscape.png" alt="Disconnected Wake-on-LAN screen in landscape orientation" width="680"> |

See the [complete Android interface gallery](docs/ANDROID-GALLERY.md) for descriptions of every screen.

## Language

On first run, the Windows app follows the Windows display language: Portuguese systems use Portuguese, and other systems use English. You can override this under **Settings > Language** with **Automatic (Windows)**, **Português**, or **English**. Reopen the Windows app after changing this option.

The selected Windows language is sent through the local USB API, so the Android panel automatically uses the same language. No online translation service is used.

## Initial setup

1. On the phone, enable **Developer options** by tapping **Build number** seven times.
2. Enable **USB debugging**.
3. Run `PCMonitorServer.exe` and accept the administrator prompt. Elevated access improves hardware sensor coverage.
4. Select **Set up phone**. On first use, approve the official Android Platform-Tools download.
5. Connect the phone with a data-capable USB cable.
6. Unlock the phone, accept the RSA authorization, and select **Always allow from this computer**.
7. Wait for the APK to install and open automatically.

After setup, daily use is simply: start the PC and connect the USB cable. The cable carries data and powers the phone.

## Windows application

The **Overview** page shows the real configuration detected on the current PC: Windows version, motherboard, CPU, primary/additional GPUs, and installed RAM. It also provides **Turn server on/off** and **Set up phone**. Minimizing or closing the window sends it to the notification area instead of leaving it on the taskbar.

The **Sensors** page lists hardware, sensor type, value, and stable identifiers. It can export `sensors.txt` for troubleshooting. LibreHardwareMonitor is the primary source; missing values are displayed as `--` and are never invented.

On systems where CPU temperature, clock, or power needs lower-level access, **Extend sensor support** can download the official PawnIO installer after explicit confirmation and SHA-256 verification. PC Monitor USB never restarts the computer automatically.

The **Buttons** page is the Stream Deck editor. The list on the left shows every button with its icon and state (**on phone**, **off** or **check**); the editor on the right shows a phone preview and lets you:

1. Click **+ New custom button**.
2. Choose **Open program** (Browse… an `.exe` or Start-menu `.lnk`), **Open website** (`https://` or `steam://`; the label becomes the site name) or **Keyboard shortcut** (click the box and press the keys; **Free key ▾** offers F13–F24).
3. Pick one of the 32 icons, press **Test on this PC**, then **Save buttons** (or Ctrl+S). The phone receives the new buttons within a few seconds.

<img src="docs/screenshots/windows-buttons.png" alt="Windows Buttons tab: button list and editor" width="760">

Position, color and pages are arranged on the phone (**DECK › EDIT**). Paths, URLs and shortcuts stay on the PC; the phone only sends the button ID.

## Android panel

- **Monitor** prioritizes detailed CPU/GPU/RAM/VRAM data.
- **Media** shows what is playing on the PC with art, progress, transport controls, mute and volume. Without a media session it shows `--` and a hint.
- **Deck** shows the configurable button grid; the line above it shows the current song or a CPU/GPU/RAM summary. Long-press or use **EDIT** to change a button; swipe sideways to change pages.
- Portrait and landscape have independent layouts.
- The `⋮` menu controls activity-only brightness and optional screen protection.
- If communication is lost, stale values are replaced with `--` and visually dimmed.
- When FPS is enabled, `FPS --` stays visible until a foreground game produces real frame events; it then updates with the measured value.
- When Wake-on-LAN is enabled, a disconnected panel switches to a dedicated **Power on PC** screen. The phone stores only the validated PC name, Ethernet MAC address, and subnet broadcast received through the authenticated USB API.
- The Wake-on-LAN screen keeps the Android display on continuously so the power button remains immediately available.
- The header shows a real-time clock synchronized with the Android system time and its selected 12/24-hour format. It keeps working without the PC, USB, Wi-Fi, or internet.

## Real game FPS

Enable **Settings > Real game FPS (PresentMon)** and reopen the Windows application. PC Monitor USB extracts the official embedded PresentMon 2.5.1 console binary to `%LOCALAPPDATA%\PCMonitorUSB\presentmon`, verifies its fixed SHA-256 before execution, and starts a hidden, below-normal-priority ETW capture. The server selects only recent frame events belonging to the process that owns the foreground window and publishes the measured FPS through the existing authenticated USB API.

The FPS row remains visible as `--` while no compatible game is in the foreground. PresentMon supports common DirectX, OpenGL, and Vulkan presentation paths, but individual anti-cheat systems, protected games, remote desktops, headless displays, or unusual rendering modes can limit measurement. FPS capture does not inject code into the game and does not create a network listener.

## Turn the PC on from the phone

Wake-on-LAN is optional and is used only while the PC is off; normal monitoring and controls still use USB only.

1. Connect the PC to the router with an Ethernet cable. The phone can use the same router over Wi-Fi.
2. Enable Wake-on-LAN or **Resume by PCI-E/Networking Device** in the PC firmware, and enable **Wake on Magic Packet** for the Ethernet adapter in Windows.
3. Under **Settings**, leave **Show 'Turn computer on' on the phone while disconnected** enabled.
4. Enable **Start with Windows** so the server, ADB reverse, and Android panel reconnect automatically after the PC boots.
5. Connect the phone once while the server is running. The authenticated configuration is stored privately by the APK.

When the USB connection disappears, open or keep the Android app on screen and tap **Power on PC**. The app binds its socket to the Wi-Fi network and sends a reinforced sequence of magic packets to the configured subnet broadcast, the broadcast calculated from the current Wi-Fi network, and `255.255.255.255`, using only fixed UDP ports 9 and 7. It does not contact the internet, a cloud server, or a public relay.

On the MSI B550M PRO-VDH WIFI, confirm under **Settings > Advanced > Wake Up Event Setup** that **Resume By PCI-E Device** is enabled. Under **Power Management Setup**, keep **ErP Ready** disabled so the Ethernet controller remains powered after shutdown. This PC's Windows configuration was validated with Fast Startup disabled, the Realtek adapter armed by `powercfg`, **Wake on Magic Packet**, and **Shutdown Wake-on-LAN** enabled. The app cannot safely modify firmware; confirm these BIOS settings during the next convenient restart.

## Security

The phone sends only allowlisted command IDs. It cannot submit arbitrary executable paths, PowerShell, CMD, or shell commands. Custom action targets are stored and validated on Windows. Media control accepts only `play_pause`, `next` and `previous`; volume accepts only 0–100 or mute, with rate limits. **Test on this PC** exists only in the local Windows window.

The HTTP server listens only on `127.0.0.1`; USB transport uses authenticated ADB reverse. Every `/api/*` endpoint requires a temporary 192-bit token that is regenerated whenever the Windows server starts. Requests have strict body-size limits, commands are rate-limited, and duplicate or invalid tokens are rejected. There is no public binding, router port forwarding, UPnP, analytics, or telemetry.

Wake-on-LAN adds no listening socket. The Android app validates the server-provided MAC address and IPv4 destination before sending only local broadcasts through internal fixed UDP ports 9 and 7. It cannot choose a target through the command API.

The embedded PresentMon executable is pinned to version 2.5.1 and verified against the official SHA-256 `9BEC3083069F58F911E6A512F4806DB51A27BD096103087BC1D05EF54C80A191` every time extraction is required. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

When automatic startup is enabled, the elevated scheduled task points to a protected copy under Program Files instead of a user-writable portable EXE. See [SECURITY.md](SECURITY.md) and the [security test report](docs/SECURITY-REPORT.md).

## Compatibility

- Windows 10 version 1809 or later / Windows 11, x64 (the Media tab uses the Windows media session API).
- AMD, Intel, or NVIDIA hardware supported by LibreHardwareMonitor.
- Android 5.0/API 21 or later; Android 8.1 Go is a primary target.
- No Android Studio or separate ADB installation is required for normal use.

Exact sensor availability depends on the motherboard, GPU, firmware, and driver. The application does not change BIOS, PBO, overclock, undervolt, drivers, power plans, or GPU tuning.

## Local data

- Configuration: `%LOCALAPPDATA%\PCMonitorUSB\config.json`
- Rotating log: `%LOCALAPPDATA%\PCMonitorUSB\logs\app.log`
- Platform-Tools: `%LOCALAPPDATA%\PCMonitorUSB\platform-tools`

## Build

Windows requires the .NET 8 SDK:

```powershell
dotnet publish Windows\PCMonitorServer\PCMonitorServer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o Release-v2.5.1
```

Tests (unit, local API and a Windows UI test that saves a recorded shortcut): `dotnet run --project Windows\PCMonitorServer.Tests -c Release`.

Android requires JDK 17, Gradle 8.x, and Android SDK 34. Run `assembleRelease`; signing reads a local `signing.properties` that is never committed. The APK and the Windows server must share the same major.minor version (for example 2.5.x).

## Project structure

```text
PCMonitorUSB/
|-- Windows/PCMonitorServer/
|-- Windows/PCMonitorServer.Tests/
|-- Android/app/src/main/java/com/pcmonitorusb/
|-- Android/app/src/main/res/layout/
|-- Android/app/src/main/res/layout-land/
|-- docs/
`-- README.pt-BR.md
```

References: [ADB reverse](https://developer.android.com/develop/ui/views/layout/webapps/access-local-server), [Android Debug Bridge](https://developer.android.com/tools/adb), [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), [PresentMon console documentation](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md), [Microsoft Wake-on-LAN behavior](https://learn.microsoft.com/en-us/troubleshoot/windows-client/setup-upgrade-and-drivers/wake-on-lan-feature), and the [MSI B550M PRO-VDH WIFI manual](https://download.msi.com/archive/mnu_exe/mb/B550MPRO-VDHWIFI_B550MPRO-VDHWIFI6.pdf).
