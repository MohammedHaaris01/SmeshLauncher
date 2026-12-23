# Publishes Minecraft Server Launcher and builds the Windows Setup.exe installer via Inno Setup
param(
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProjPath = Join-Path $RepoRoot "src\MinecraftServerLauncher\MinecraftServerLauncher.csproj"
$PublishDir = Join-Path $RepoRoot "publish\win-x64"
$IssPath = Join-Path $PSScriptRoot "MinecraftServerLauncher.iss"

# 1. Generate icon if missing
$IconPath = Join-Path $RepoRoot "src\MinecraftServerLauncher\Assets\app.ico"
if (!(Test-Path $IconPath)) {
    & (Join-Path $RepoRoot "tools\generate-icon.ps1") -OutputPath $IconPath
}

# 2. Clean previous publish
if (Test-Path $PublishDir) {
    Remove-Item $PublishDir -Recurse -Force
}

# 3. Publish .NET 10 WPF app
$scFlag = if ($SelfContained) { "true" } else { "false" }
Write-Host "Publishing WPF app (self-contained=$scFlag)..." -ForegroundColor Cyan
dotnet publish $ProjPath `
    -c Release `
    -r win-x64 `
    --self-contained $scFlag `
    -p:PublishSingleFile=false `
    -o $PublishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

# 4. Locate Inno Setup Compiler (ISCC.exe)
$isccCandidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
    throw "Inno Setup (ISCC.exe) not found. Install via: winget install JRSoftware.InnoSetup"
}

# 5. Compile Setup.exe
Write-Host "Building installer with $iscc..." -ForegroundColor Cyan
& $iscc $IssPath
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed with exit code $LASTEXITCODE"
}

$OutputExe = Get-ChildItem (Join-Path $PSScriptRoot "Output\*.exe") | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Write-Host "`nSUCCESS! Installer created:" -ForegroundColor Green
Write-Host "$($OutputExe.FullName) ($([math]::Round($OutputExe.Length / 1MB, 2)) MB)" -ForegroundColor Green
