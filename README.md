# Minecraft Server Launcher

A lightweight, native Windows (.NET 10 WPF) desktop app for creating, configuring, launching, and managing multiple Minecraft servers with a proper Windows Setup installer.

## Features
- **Multi-Server Profiles** — manage multiple servers from one clean sidebar; auto-detects an existing server jar on first launch (e.g., `paper-26.3-277.jar`).
- **Live Console & Quick Controls** — Start, Stop (graceful), Restart, Force Kill, live color-coded console, command history (`Up`/`Down`), auto-scroll toggle, and one-click buttons (`Save All`, `List Players`, `Set Day`, `Clear Weather`, `Clear Items`, `Reload`).
- **Configuration & JVM Tuning** — Java runtime auto-detector with version-mismatch warnings (checks each server jar's `version.json`), Min/Max RAM presets, Aikar's GC Flags toggle, extra JVM flags, auto-restart on crash, live command preview, and visual `server.properties` editor (with raw text mode).
- **Player Management** — live online player tracking with quick Op/Kick/Ban buttons, plus `ops.json`, `whitelist.json`, `banned-players.json` management and `/say` broadcast.
- **Backups & Worlds** — detected world sizes, safe manual zip backups (runs `save-off` / `save-all flush` / `save-on` when online), automatic scheduled backups with retention, one-click restore, and delete.
- **Server JAR Downloader** — download official **Paper**, **Vanilla**, or **Fabric** server jars directly with progress bar.
- *Plugins Manager — planned for v1.1.*

## Prerequisites
- **Windows 10/11 (x64)**
- **.NET 10 Desktop Runtime** (used by the lightweight framework-dependent installer; or build with `-SelfContained` for zero prerequisites)
- **Java** matching your Minecraft server version (for example, `paper-26.3-277.jar` requires **Java 25**).

## Building the App & Windows Setup Installer
Requires **.NET 10 SDK** and **Inno Setup 6**.

```powershell
# Lightweight installer (uses installed .NET 10 Desktop Runtime)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1

# Self-contained installer (works on PCs without .NET 10 installed)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SelfContained
```

The installer is output to `installer\Output\MinecraftServerLauncher-Setup-v1.0.0.exe`.

## Running in Development
```powershell
dotnet run --project src\MinecraftServerLauncher
```

App data (`profiles.json` and `settings.json`) is stored in `%AppData%\MinecraftServerLauncher\`.
