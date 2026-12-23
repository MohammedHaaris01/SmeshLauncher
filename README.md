<p align="center">
  <img src="src/MinecraftServerLauncher/Assets/logo.png" alt="SmeshLauncher" width="440" />
</p>

<p align="center">
  A lightweight, native Windows (.NET 10 WPF) desktop app for creating, configuring, launching, and managing multiple Minecraft servers — packaged as a standalone Windows Setup installer with zero prerequisites.
</p>

## Highlights (v1.3.1)
- **Custom Themed Title Bar & Topbar Navigation** — transparent wordmark logo in the title bar, taskbar-safe maximized borderless chrome, server switcher dropdown, palette theme button, and clean horizontal tabs: `Overview · Console · Logs · Options · Players · Backups · Software & Java`.
- **Live TPS Tile on Overview** — silent background TPS polling (`1m · 5m · 15m`) color-coded green/amber/red without spamming your console.
- **5 Live-Switching Themes** — switch instantaneously from the title bar between **Emerald Dark**, **Everforest**, **Nord**, **Dracula**, and **Catppuccin Mocha**.
- **3-Step First-Run Setup Wizard** — checks Java (with 1-click **Install Java 25** via Eclipse Adoptium), lets you choose one **Servers Workspace Folder**, downloads/imports your first server, and configures EULA + quick options.
- **Minimal Live Console** — distraction-free color-coded console, batched 100 ms updates, always-on auto-scroll, and `Up`/`Down` command history.
- **Logs Viewer** — line-numbered viewer for `logs/latest.log` and archived `.log.gz` files with search filter and copy button.
- **Options (`server.properties`)** — clean card tiles with bold toggle switches, `+ / -` steppers, **Cracked** label, **Server Icon (`server-icon.png`)** auto-resizer (64×64 PNG), **1-click Low-Lag Defaults**, and raw editor mode.
- **Players Manager** — total joined history (`usercache.json`), online/offline player cards with disk-cached Minecraft head avatars, **auto-whitelist on join** (enabled by default), plus Whitelist / OPs / Banned Players / Banned IPs views.
- **Backups & Worlds** — named manual backups, automatic backup on stop (if older than X hours, keeping last N), restore/delete, and async world-size scanning.
- **Software & Java Manager** — **1-click Update / Upgrade Server JAR** (Paper Fill v3 / Vanilla / Fabric), **GC Preset** (`Aikar` / `ZGC` / `None`), **Install Java 25**, RAM presets, **Minimize to System Tray**, and live command preview.

## Download & Install
Download `SmeshLauncher-Setup-v1.3.0.exe` from the [GitHub Releases](https://github.com/MohammedHaaris01/SmeshLauncher/releases) page — the installer is **self-contained** (no `.NET` installation required) with Start Menu & optional Desktop shortcuts and a clean uninstaller.

## Building from Source
Requires **.NET 10 SDK** and **Inno Setup 6**.

```powershell
# Self-contained ReadyToRun installer (recommended for distribution)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SelfContained

# Tiny framework-dependent installer (requires .NET 10 Desktop Runtime)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

App data is stored in `%AppData%\SmeshLauncher\`. Managed Java runtimes and avatar cache are stored in `%LocalAppData%\SmeshLauncher\`.
