# SmeshLauncher

A lightweight, native Windows (.NET 10 WPF) desktop app for creating, configuring, launching, and managing multiple Minecraft servers — packaged with a real Windows Setup installer.

## Features
- **Themed Title Bar & Topbar Navigation** — custom dark window chrome, compact server switcher dropdown, and clean horizontal tabs: `Overview · Console · Logs · Options · Players · Backups · Software & Java`.
- **3-Step First-Run Setup Wizard** — checks Java (with 1-click **Install Java 25** via Eclipse Adoptium), lets you pick one **Servers Workspace Folder** where every server gets its own unique subfolder, downloads/imports your first server, and configures EULA + quick options.
- **Overview** — big Start / Stop / Restart / Kill controls, Copy IP button, live Uptime / Memory / CPU / Players Online stats, and Java/EULA banners.
- **Minimal Live Console** — distraction-free color-coded console with `Up`/`Down` command history, batched 60 ms rendering, and safe auto-scroll.
- **Logs Viewer** — line-numbered viewer for `logs/latest.log` and archived `.log.gz` files with search filter and copy button.
- **Card-Based Options Editor** — Aternos-inspired `server.properties` tiles with green/red toggle switches, `+ / -` numeric steppers, friendly labels (like **Cracked** = `online-mode=false`), and a Raw editor mode.
- **Players Manager** — reads `usercache.json`, live stdout joins/logins/leaves, `ops.json`, `whitelist.json`, `banned-players.json`, and `banned-ips.json` — with Minecraft head avatars and quick Op / WL / Kick / Ban / Unban controls.
- **Backups & Worlds** — named manual backups, automatic backup on server stop (if older than X hours, keeping last N), restore, delete, and detected world sizes.
- **Software & Java Manager** — workspace folder setting, Java auto-detect + 1-click Eclipse Temurin Java 25 installer, RAM presets, Aikar's GC flags, auto-restart on crash, and live command preview.
- *Plugins Manager — planned for a future update.*

## Building the Installer
Requires **.NET 10 SDK** and **Inno Setup 6**.

```powershell
# Lightweight installer (uses installed .NET 10 Desktop Runtime)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1

# Self-contained installer (works on PCs without .NET 10 installed)
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SelfContained
```

Output: `installer\Output\SmeshLauncher-Setup-v1.1.0.exe`.

App data (`profiles.json`, `settings.json`, `crash.log`) is stored in `%AppData%\SmeshLauncher\` (automatically migrates existing data from `%AppData%\MinecraftServerLauncher\`).
Managed Java runtimes downloaded inside the app are stored in `%LocalAppData%\SmeshLauncher\java\`.
