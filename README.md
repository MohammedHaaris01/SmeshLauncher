<p align="center">
  <img src="src/MinecraftServerLauncher/Assets/readme-banner.png" alt="SmeshLauncher Banner" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/MohammedHaaris01/SmeshLauncher/releases/latest">
    <img src="https://img.shields.io/badge/version-v1.3.3-A855F7?style=for-the-badge" alt="Version" />
  </a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20(x64)-22C55E?style=for-the-badge&logo=windows&logoColor=white" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10 WPF" />
  <img src="https://img.shields.io/badge/themes-5%20Built--in-3B82F6?style=for-the-badge" alt="5 Themes" />
  <img src="https://img.shields.io/badge/installer-Self--Contained-F59E0B?style=for-the-badge" alt="Self-Contained Installer" />
</p>

<p align="center">
  <strong>SmeshLauncher</strong> is a lightweight, fast, native Windows desktop application for creating, configuring, launching, and managing multiple Minecraft servers — without browser bloat, terminal juggling, or manual JAR hunting.
</p>

<p align="center">
  <a href="#-download--install">Download</a> •
  <a href="#-features">Features</a> •
  <a href="#-themes">Themes</a> •
  <a href="#-technology-stack">Tech Stack</a> •
  <a href="#-building-from-source">Build</a> •
  <a href="#-roadmap">Roadmap</a>
</p>

---

## ✨ Features

- **🖥️ Native & Ultra-Lightweight** — Built with **.NET 10 WPF** (ReadyToRun pre-compiled native code) for instant startup and minimal RAM/CPU overhead while your Minecraft server runs.
- **🎨 Custom Pixel-Art Title Bar & Topbar Navigation** — Borderless themed chrome with taskbar-safe maximize, crisp `Silkscreen` pixel-art wordmark, server switcher dropdown, and horizontal tabs (`Overview · Console · Logs · Options · Players · Backups · Software & Java`).
- **🚀 3-Step First-Run Setup Wizard** — Guides new users through Java detection (with **1-click Eclipse Temurin Java 25** installation), choosing a single **Servers Workspace Folder** (each server gets its own clean subfolder), creating or importing a server, and setting EULA + quick options.
- **📊 Overview Dashboard with Live TPS** — Hero Start / Stop / Restart / Kill controls, Copy IP button, inline server rename, and live **TPS** (`1m · 5m · 15m` silent polling on Paper/Spigot), Uptime, Memory, CPU, and Players Online tiles.
- **⬛ Minimal Live Console** — Distraction-free color-coded console with 100 ms batched rendering, always-on auto-scroll, and `Up`/`Down` command history.
- **📄 Logs Viewer** — Line-numbered, color-coded viewer for `logs/latest.log` and archived `.log.gz` files with live search filter, Copy All, and Open Folder.
- **⚙️ Card-Based `server.properties` Editor** — Scannable tiles with bold green/red toggle switches, `+ / -` steppers, friendly labels (**Cracked**, **Fly**, **Slots**, **Force Gamemode**), raw text mode, **Server Icon (`server-icon.png`)** auto-resizer (64×64 PNG), and **1-click Low-Lag Defaults**.
- **👥 Players Manager & History** — Tracks **Total Players Joined** (`usercache.json`), live online status, last seen dates, disk-cached Minecraft head avatars, **auto-whitelist on join** (enabled by default, toggleable), plus dedicated `Whitelist`, `OPs`, `Banned Players`, and `Banned IPs` views.
- **💾 Safe Backups & Worlds** — Named manual backups, **automatic backup on stop** (when older than X hours, keeping last N), safe `save-off` / `save-all flush` / `save-on` handling while online, one-click restore, and async world-size scanning.
- **📦 Software & Java Manager** — Download & **1-click update** official **Paper** (Fill v3 API), **Vanilla**, and **Fabric** server JARs without touching your worlds or configs, manage Java runtimes, choose **GC Preset** (`Aikar's G1GC` / `Generational ZGC` / `None`), RAM presets, and auto-restart on crash.
- **🔔 System Tray Support** — Pressing `✕` cleanly hides SmeshLauncher to the Windows system tray (with low-power polling mode); click the tray icon to restore or right-click to stop servers and exit cleanly.

---

## 🌈 Themes

Switch instantaneously from the **palette icon** in the title bar — no restart required:

| Theme | Accent | Style |
|---|---|---|
| **Emerald Dark** *(default)* | `#22C55E` | Crisp dark slate with classic Minecraft emerald |
| **Everforest** | `#A7C080` | Warm, cozy low-contrast forest green |
| **Nord** | `#88C0D0` | Clean arctic blue-grey palette |
| **Dracula** | `#BD93F9` | Vibrant classic purple dark theme |
| **Catppuccin** *(Mocha)* | `#CBA6F7` | Soft modern pastel slate with mauve accents |

---

## ⚡ Performance Highlights

- **ReadyToRun Native Compilation** — Faster cold startup even as a self-contained installer.
- **Low-Power Tray Mode** — Slows metrics polling to 5 s and console flush to 500 ms when minimized or hidden in the system tray.
- **Batched Virtualized Console** — Lock-free `ConcurrentQueue` drained on a 100 ms timer and capped at 1,500 lines to keep memory flat across long sessions.
- **Async World Sizing & Cached Avatars** — World folder sizes scan in the background (`Task.Run`) and player heads cache locally for 7 days.
- **Smart JVM Defaults** — `AlwaysPreTouch` enabled only when `-Xms = -Xmx`, plus automatic Java 21–23 vs 24+ **Generational ZGC** flag selection.

---

## 📥 Download & Install

1. Head to the [Releases](https://github.com/MohammedHaaris01/SmeshLauncher/releases) page.
2. Download **`SmeshLauncher-Setup-v1.3.3.exe`**.
3. Run the installer — it is **fully self-contained** (no `.NET` installation required!), offers Start Menu & optional Desktop shortcuts, and registers cleanly in Windows Settings > Apps for easy uninstall.

> **Tip:** App configuration (`profiles.json`, `settings.json`, `crash.log`) is stored in `%AppData%\SmeshLauncher\`. Managed Java runtimes and cached player avatars live in `%LocalAppData%\SmeshLauncher\`.

---

## 🛠️ Technology Stack

| Layer | Technology |
|---|---|
| **Framework** | [.NET 10.0 WPF](https://dotnet.microsoft.com/) (C# 14) |
| **Typography** | [Silkscreen](https://fonts.google.com/specimen/Silkscreen) (pixel-art wordmark) & Segoe UI |
| **Server APIs** | [PaperMC Fill v3](https://fill.papermc.io/), Mojang Version Manifest, [Fabric Meta](https://meta.fabricmc.net/) |
| **Java Runtimes** | [Eclipse Adoptium Temurin](https://adoptium.net/) API |
| **Installer** | [Inno Setup 6](https://jrsoftware.org/isinfo.php) |
| **Zero NuGet Bloat** | Pure built-in .NET BCL (`System.Text.Json`, `HttpClient`, `IO.Compression`, WinForms `NotifyIcon`) |

---

## 🧑‍💻 Building from Source

### Prerequisites

- **Windows 10 / 11 (x64)**
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) *(only required to build the Setup `.exe`)*

### Clone & Run

```powershell
git clone https://github.com/MohammedHaaris01/SmeshLauncher.git
cd SmeshLauncher
dotnet run --project src\MinecraftServerLauncher
```

### Build the Windows Setup Installer

```powershell
# Self-contained ReadyToRun installer (recommended — zero prerequisites)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SelfContained

# Lightweight framework-dependent installer (requires .NET 10 Desktop Runtime)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

The compiled installer is placed in `installer\Output\SmeshLauncher-Setup-v1.3.3.exe`.

---

## 🗺️ Roadmap

- [x] Multi-server profiles & clean workspace folders
- [x] Live console, logs viewer & TPS monitor
- [x] Card-based `server.properties` & Server Icon picker
- [x] Players history, avatars & auto-whitelist
- [x] Named & automatic backups
- [x] Paper Fill v3 / Vanilla / Fabric downloader & updater
- [x] 5 live-switching themes & pixel-art title bar
- [x] Self-contained Windows Setup installer & system tray
- [ ] **Plugins Manager** (Modrinth & Hangar search, 1-click install, enable/disable toggle)
- [ ] **Integrated File Explorer** for configs & server files
- [ ] **In-app Update Checker** via GitHub Releases

---

<p align="center">
  <img src="src/MinecraftServerLauncher/Assets/app-icon.png" alt="SmeshLauncher Icon" width="44" />
  <br />
  <sub>Built with ❤️ by <a href="https://github.com/MohammedHaaris01">Mohammed Haaris</a></sub>
</p>
