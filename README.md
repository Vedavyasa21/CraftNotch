# CraftNotch — Dynamic Island & Desktop Notch for Windows

[![Release](https://img.shields.io/github/v/release/Vedavyasa21/CraftNotch?include_prereleases&label=Latest%20Release)](https://github.com/Vedavyasa21/CraftNotch/releases/latest)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-blue)](https://github.com/Vedavyasa21/CraftNotch)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

An open-source desktop dynamic island and hardware notch companion for Windows 10 and Windows 11. Built with modern C# and WPF on .NET 10.

---

## 📥 Direct Download & Run

You don't need to install `.NET` or extract any extra DLLs! A single, self-contained executable is available directly on GitHub Releases:

1. **[Download `CraftNotch.exe` (Latest Release)](https://github.com/Vedavyasa21/CraftNotch/releases/latest/download/CraftNotch.exe)** *(or download the zipped archive [`CraftNotch-win-x64.zip`](https://github.com/Vedavyasa21/CraftNotch/releases/latest/download/CraftNotch-win-x64.zip))*.
2. Double-click **`CraftNotch.exe`** to run immediately on any Windows 10/11 (x64) PC.

---

## Features

### Island
- **Dynamic Island & hardware notch modes**, with top or bottom edge placement and left / centre / right alignment.
- **Seven idle faces**: time, date, time + weather, battery, CPU + memory, pixel pet, or a completely clean dot.
- **Hover to open** — the card expands under the pointer and tucks itself away when you leave. Click-through hit testing every 40 ms means the desktop underneath is never blocked.
- **Game strip** — in fullscreen games the island collapses to a slim strip showing CPU, memory, ping and the clock (or hides entirely), and restores itself when you leave the game.
- **HUD toasts** for volume, brightness, microphone, Caps / Num / Scroll Lock, clipboard, focus timer, reminders and charging.

### Media
- **Windows media controls (GSMTC)** for Spotify, YouTube, browsers and desktop players, with album art, artist, source app and a scrubber.
- **Real peak meter** — the equalizer bars are driven by CoreAudio `IAudioMeterInformation`, not an animation.
- **Shuffle and repeat**, plus in-card volume and mute.

### Widgets
- **Clock + weather + countdown** — Open-Meteo forecast, city, and days remaining until any date you set.
- **System stats** — CPU and memory arc gauges, ping latency and uptime.
- **Focus timer** — configurable focus / break Pomodoro with a progress ring, chime and automatic break switch.
- **Sticky note** and a **to-do list**, both persisted between runs.

### Daily tools
- **Quick shelf** — drag files onto the island, open them, reveal them in Explorer, copy their path, or clear the lot.
- **Clipboard history** — text and links, filters for all / text / links / pinned, per-item pinning and removal.
- **App launcher** — searches your Start menu and launches apps with their real icons.
- **Notification centre** — everything the island announced, click to copy, clear when you are done.
- **Reminders** — one-off, daily, weekday or weekly, with quick 10 m / 30 m / 1 h scheduling and snooze.
- **Quick controls** — volume, brightness, night light, microphone mute, PC lock, snip, screenshot and capture folder.
- **Capture gallery** — opens your most recent screenshot and the folder it lives in.
- **Phone deck** — a local HTTP server for your phone: trackpad, media remote, volume, mute, night light, lock and snip, with a live status feed.
- **AI agent telemetry** — live activity from Antigravity, Claude Code, Codex or your own hooks through `POST /api/agent`.
- **Preferences window** with appearance, focus, behaviour, phone deck and agent sections.

> **Note on brightness & night light:** these are implemented as a display gamma ramp, so they dim and warm every monitor in software without needing hardware DDC support or administrator rights. They are restored when CraftNotch exits.

---

## Getting Started from Source

### Prerequisites
- Windows 10 (version 19041 or higher) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Building from Source

```powershell
# Clone the repository
git clone https://github.com/Vedavyasa21/CraftNotch.git
cd CraftNotch

# Build Release binary
dotnet build -c Release

# Run the application
dotnet run --project src/CraftNotch -c Release
```

---

## Architecture & Project Layout

```
CraftNotch/
├── src/CraftNotch/
│   ├── Themes/
│   │   └── DesignSystem.xaml        # Shared palette, typography and control styles
│   ├── Controls/
│   │   ├── NotchGeometryHelper.cs   # Bezier fillet curves
│   │   ├── RingGauge.cs             # Arc gauges for CPU / memory / focus
│   │   ├── VirtualPetControl.cs     # Animated pet companion
│   │   └── WaveformVisualizer.cs    # Live audio peak equalizer
│   ├── Models/
│   │   ├── AppSettings.cs           # User configuration model
│   │   ├── IslandEnums.cs           # Mode, shape, panel and filter enumerations
│   │   ├── MediaInfo.cs             # Observable playback status & metadata
│   │   ├── WidgetModels.cs          # Notices, reminders, to-dos, apps, captures
│   │   ├── ClipboardItem.cs         # Clipboard entry model
│   │   ├── ShelfItem.cs             # Drag-and-drop item model
│   │   ├── WeatherInfo.cs           # Weather data model
│   │   └── AgentStatus.cs           # AI Agent activity model
│   ├── Services/
│   │   ├── Win32Helper.cs           # Window styling, click-through, and input
│   │   ├── MediaService.cs          # Windows GSMTC playback manager
│   │   ├── AudioService.cs          # CoreAudio volume, mic mute and peak meter
│   │   ├── BrightnessService.cs     # Gamma-ramp dimming and night light
│   │   ├── SystemMonitorService.cs  # CPU, RAM, battery, ping, and lock keys
│   │   ├── ClipboardService.cs      # Clipboard update format listener
│   │   ├── WeatherService.cs        # Meteorological forecast fetcher
│   │   ├── OcclusionService.cs      # Foreground fullscreen & game detector
│   │   ├── DeckServerService.cs     # Mobile companion HTTP server
│   │   ├── ReminderService.cs       # Persisted reminder scheduler
│   │   ├── WidgetStoreService.cs    # To-do and sticky-note persistence
│   │   ├── LauncherService.cs       # Start-menu index and launcher
│   │   ├── NoticeCenterService.cs   # Notification history
│   │   ├── CaptureGalleryService.cs # Recent screenshot index
│   │   ├── SettingsService.cs       # JSON preferences & autostart registry
│   │   ├── ScreenshotService.cs     # Screen snipping tool caller
│   │   └── TrayService.cs           # Native system tray icon and menu
│   ├── ViewModels/
│   │   └── MainViewModel.cs         # Core MVVM orchestrator
│   ├── MainWindow.xaml / .cs        # Layered island window
│   ├── SettingsWindow.xaml / .cs    # Preferences dialog
│   └── App.xaml / .cs               # WPF application lifecycle
├── .gitignore
├── LICENSE
├── CraftNotch.slnx
└── README.md
```

---

## Keyboard Shortcuts & Quick Actions

- `Win + Alt + N`: Toggle expanded / collapsed island
- `Win + Alt + S`: Snip an area of the screen
- `Right-click on System Tray Icon`: shelf, clips, notices, shape, position, screenshot, phone deck, preferences and exit

Phone deck endpoints (default port `48823`): `GET /api/status`, `GET /api/events`, `POST /api/mouse`, `POST /api/mouse/click`, `POST /api/media`, `POST /api/volume`, `POST /api/action`, `POST /api/agent`.

---

## License

This project is licensed under the [MIT License](LICENSE).
