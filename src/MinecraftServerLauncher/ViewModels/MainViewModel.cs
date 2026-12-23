using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;

namespace MinecraftServerLauncher.ViewModels;

public class MainViewModel : ObservableObject
{
    private readonly ProfileStore _store = new();
    private readonly JavaDetectorService _javaDetector = new();
    private readonly DispatcherTimer _metricsTimer;
    private readonly DispatcherTimer _consoleFlushTimer;
    private readonly AppSettings _settings;

    public event Action? SelectedConsoleAppended;

    private ServerProfileItemViewModel? _selectedServer;
    private string _commandInput = string.Empty;
    private int _historyIndex = -1;
    private bool _autoScrollConsole = true;
    private string _statusMessage = "Ready";
    private bool _isBusy;

    // Config tab backing fields
    private string _cfgName = "";
    private string _cfgServerDir = "";
    private string _cfgJarFileName = "";
    private string _cfgSelectedJavaPath = "";
    private int _cfgMinMemoryMb = 2048;
    private int _cfgMaxMemoryMb = 4096;
    private bool _cfgUseAikarFlags = true;
    private bool _cfgNoGui = true;
    private bool _cfgAutoRestart;
    private string _cfgExtraJvmArgs = "";
    private bool _cfgAutoBackupEnabled;
    private int _cfgAutoBackupInterval = 60;
    private int _cfgMaxBackupsToKeep = 10;

    // server.properties backing fields
    private string _propMotd = "A Minecraft Server";
    private string _propPort = "25565";
    private string _propMaxPlayers = "20";
    private string _propGamemode = "survival";
    private string _propDifficulty = "normal";
    private bool _propOnlineMode = true;
    private bool _propWhitelist;
    private bool _propEnforceWhitelist;
    private bool _propPvp = true;
    private bool _propAllowFlight;
    private bool _propCommandBlocks;
    private bool _propSpawnMonsters = true;
    private bool _propSpawnAnimals = true;
    private bool _propHardcore;
    private string _propViewDistance = "10";
    private string _propSimDistance = "10";
    private string _propLevelName = "world";
    private string _propLevelSeed = "";
    private string _propSpawnProtection = "16";
    private bool _showRawProperties;
    private string _rawPropertiesText = "";
    private bool _isEulaAccepted;

    // Player tab backing fields
    private string _playerInputName = "";
    private string _banReason = "Banned by an operator.";
    private string _broadcastText = "";
    private string? _selectedOnlinePlayer;

    // Backup tab backing fields
    private BackupInfo? _selectedBackup;
    private string _backupStatusText = "";
    private bool _isBackingUp;

    public ObservableCollection<ServerProfileItemViewModel> Servers { get; } = [];
    public ObservableCollection<JavaInstallation> JavaInstallations { get; } = [];
    public ObservableCollection<string> OnlinePlayers { get; } = [];
    public ObservableCollection<OpEntry> Ops { get; } = [];
    public ObservableCollection<WhitelistEntry> Whitelist { get; } = [];
    public ObservableCollection<BannedPlayerEntry> BannedPlayers { get; } = [];
    public ObservableCollection<BackupInfo> Backups { get; } = [];
    public ObservableCollection<WorldFolderInfo> Worlds { get; } = [];

    public string[] GamemodeOptions { get; } = ["survival", "creative", "adventure", "spectator"];
    public string[] DifficultyOptions { get; } = ["peaceful", "easy", "normal", "hard"];
    public int[] RamPresetsMb { get; } = [1024, 2048, 4096, 6144, 8192, 12288, 16384];

    public AppSettings Settings => _settings;

    public ServerProfileItemViewModel? SelectedServer
    {
        get => _selectedServer;
        set
        {
            if (SetProperty(ref _selectedServer, value))
            {
                _settings.LastSelectedProfileId = value?.Profile.Id;
                _store.SaveSettings(_settings);
                LoadSelectedServerIntoUi();
                OnPropertyChanged(nameof(HasSelectedServer));
                OnPropertyChanged(nameof(JavaWarningText));
                OnPropertyChanged(nameof(HasJavaWarning));
                OnPropertyChanged(nameof(LaunchCommandPreview));
                OnPropertyChanged(nameof(ServerAddressDisplay));
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedServer => SelectedServer != null;

    public string CommandInput
    {
        get => _commandInput;
        set => SetProperty(ref _commandInput, value);
    }

    public bool AutoScrollConsole
    {
        get => _autoScrollConsole;
        set
        {
            if (SetProperty(ref _autoScrollConsole, value))
            {
                _settings.AutoScrollConsole = value;
                _store.SaveSettings(_settings);
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public bool IsEulaAccepted
    {
        get => _isEulaAccepted;
        set => SetProperty(ref _isEulaAccepted, value);
    }

    public string ServerAddressDisplay => $"localhost:{_propPort}";

    // Config properties
    public string CfgName { get => _cfgName; set => SetProperty(ref _cfgName, value); }
    public string CfgServerDir { get => _cfgServerDir; set => SetProperty(ref _cfgServerDir, value); }
    public string CfgJarFileName { get => _cfgJarFileName; set => SetProperty(ref _cfgJarFileName, value); }
    public string CfgSelectedJavaPath
    {
        get => _cfgSelectedJavaPath;
        set
        {
            if (SetProperty(ref _cfgSelectedJavaPath, value))
            {
                OnPropertyChanged(nameof(JavaWarningText));
                OnPropertyChanged(nameof(HasJavaWarning));
                OnPropertyChanged(nameof(LaunchCommandPreview));
            }
        }
    }
    public int CfgMinMemoryMb { get => _cfgMinMemoryMb; set { if (SetProperty(ref _cfgMinMemoryMb, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public int CfgMaxMemoryMb { get => _cfgMaxMemoryMb; set { if (SetProperty(ref _cfgMaxMemoryMb, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public bool CfgUseAikarFlags { get => _cfgUseAikarFlags; set { if (SetProperty(ref _cfgUseAikarFlags, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public bool CfgNoGui { get => _cfgNoGui; set { if (SetProperty(ref _cfgNoGui, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public bool CfgAutoRestart { get => _cfgAutoRestart; set => SetProperty(ref _cfgAutoRestart, value); }
    public string CfgExtraJvmArgs { get => _cfgExtraJvmArgs; set { if (SetProperty(ref _cfgExtraJvmArgs, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public bool CfgAutoBackupEnabled { get => _cfgAutoBackupEnabled; set => SetProperty(ref _cfgAutoBackupEnabled, value); }
    public int CfgAutoBackupInterval { get => _cfgAutoBackupInterval; set => SetProperty(ref _cfgAutoBackupInterval, value); }
    public int CfgMaxBackupsToKeep { get => _cfgMaxBackupsToKeep; set => SetProperty(ref _cfgMaxBackupsToKeep, value); }

    public string JavaWarningText
    {
        get
        {
            if (SelectedServer == null) return "";
            var required = SelectedServer.Profile.RequiredJavaVersion;
            var chosen = ResolveJavaForProfile(SelectedServer.Profile, _cfgSelectedJavaPath);
            if (chosen == null)
                return "No Java installation detected on this PC. Install Java and click Refresh.";
            if (required.HasValue && chosen.MajorVersion > 0 && chosen.MajorVersion < required.Value)
                return $"⚠ This server requires Java {required.Value}, but Java {chosen.MajorVersion} is selected. Install Java {required.Value} to start it.";
            return "";
        }
    }

    public bool HasJavaWarning => !string.IsNullOrEmpty(JavaWarningText);

    public string LaunchCommandPreview
    {
        get
        {
            if (SelectedServer == null) return "";
            var temp = new ServerProfile
            {
                MinMemoryMb = Math.Max(512, CfgMinMemoryMb),
                MaxMemoryMb = Math.Max(CfgMinMemoryMb, CfgMaxMemoryMb),
                UseAikarFlags = CfgUseAikarFlags,
                NoGui = CfgNoGui,
                ExtraJvmArgs = CfgExtraJvmArgs,
                JarFileName = string.IsNullOrWhiteSpace(CfgJarFileName) ? SelectedServer.Profile.JarFileName : CfgJarFileName
            };
            var javaExe = ResolveJavaForProfile(SelectedServer.Profile, CfgSelectedJavaPath)?.ExecutablePath ?? "java";
            return $"\"{javaExe}\" {AikarFlagsPreset.BuildLaunchArguments(temp)}";
        }
    }

    // server.properties
    public string PropMotd { get => _propMotd; set => SetProperty(ref _propMotd, value); }
    public string PropPort { get => _propPort; set { if (SetProperty(ref _propPort, value)) OnPropertyChanged(nameof(ServerAddressDisplay)); } }
    public string PropMaxPlayers { get => _propMaxPlayers; set => SetProperty(ref _propMaxPlayers, value); }
    public string PropGamemode { get => _propGamemode; set => SetProperty(ref _propGamemode, value); }
    public string PropDifficulty { get => _propDifficulty; set => SetProperty(ref _propDifficulty, value); }
    public bool PropOnlineMode { get => _propOnlineMode; set => SetProperty(ref _propOnlineMode, value); }
    public bool PropWhitelist { get => _propWhitelist; set => SetProperty(ref _propWhitelist, value); }
    public bool PropEnforceWhitelist { get => _propEnforceWhitelist; set => SetProperty(ref _propEnforceWhitelist, value); }
    public bool PropPvp { get => _propPvp; set => SetProperty(ref _propPvp, value); }
    public bool PropAllowFlight { get => _propAllowFlight; set => SetProperty(ref _propAllowFlight, value); }
    public bool PropCommandBlocks { get => _propCommandBlocks; set => SetProperty(ref _propCommandBlocks, value); }
    public bool PropSpawnMonsters { get => _propSpawnMonsters; set => SetProperty(ref _propSpawnMonsters, value); }
    public bool PropSpawnAnimals { get => _propSpawnAnimals; set => SetProperty(ref _propSpawnAnimals, value); }
    public bool PropHardcore { get => _propHardcore; set => SetProperty(ref _propHardcore, value); }
    public string PropViewDistance { get => _propViewDistance; set => SetProperty(ref _propViewDistance, value); }
    public string PropSimDistance { get => _propSimDistance; set => SetProperty(ref _propSimDistance, value); }
    public string PropLevelName { get => _propLevelName; set => SetProperty(ref _propLevelName, value); }
    public string PropLevelSeed { get => _propLevelSeed; set => SetProperty(ref _propLevelSeed, value); }
    public string PropSpawnProtection { get => _propSpawnProtection; set => SetProperty(ref _propSpawnProtection, value); }
    public bool ShowRawProperties { get => _showRawProperties; set => SetProperty(ref _showRawProperties, value); }
    public string RawPropertiesText { get => _rawPropertiesText; set => SetProperty(ref _rawPropertiesText, value); }

    // Player tab
    public string PlayerInputName { get => _playerInputName; set => SetProperty(ref _playerInputName, value); }
    public string BanReason { get => _banReason; set => SetProperty(ref _banReason, value); }
    public string BroadcastText { get => _broadcastText; set => SetProperty(ref _broadcastText, value); }
    public string? SelectedOnlinePlayer { get => _selectedOnlinePlayer; set => SetProperty(ref _selectedOnlinePlayer, value); }

    // Backup tab
    public BackupInfo? SelectedBackup { get => _selectedBackup; set => SetProperty(ref _selectedBackup, value); }
    public string BackupStatusText { get => _backupStatusText; set => SetProperty(ref _backupStatusText, value); }
    public bool IsBackingUp { get => _isBackingUp; set => SetProperty(ref _isBackingUp, value); }

    // Commands
    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand RestartCommand { get; }
    public RelayCommand ForceKillCommand { get; }
    public RelayCommand SendConsoleCommand { get; }
    public RelayCommand QuickCommand { get; }
    public RelayCommand ClearConsoleCommand { get; }
    public RelayCommand AcceptEulaCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand OpenBackupsFolderCommand { get; }
    public RelayCommand DeleteProfileCommand { get; }
    public RelayCommand SaveConfigCommand { get; }
    public RelayCommand ReloadConfigCommand { get; }
    public RelayCommand BrowseJarCommand { get; }
    public RelayCommand BrowseJavaCommand { get; }
    public AsyncRelayCommand RefreshJavaCommand { get; }
    public RelayCommand SetRamPresetCommand { get; }
    public RelayCommand DownloadJavaHelpCommand { get; }

    // Player commands
    public AsyncRelayCommand AddOpCommand { get; }
    public RelayCommand RemoveOpCommand { get; }
    public AsyncRelayCommand AddWhitelistCommand { get; }
    public RelayCommand RemoveWhitelistCommand { get; }
    public AsyncRelayCommand BanPlayerCommand { get; }
    public RelayCommand PardonPlayerCommand { get; }
    public RelayCommand KickOnlinePlayerCommand { get; }
    public RelayCommand OpOnlinePlayerCommand { get; }
    public RelayCommand BanOnlinePlayerCommand { get; }
    public RelayCommand BroadcastCommand { get; }
    public RelayCommand RefreshPlayersCommand { get; }

    // Backup commands
    public AsyncRelayCommand CreateBackupCommand { get; }
    public AsyncRelayCommand RestoreBackupCommand { get; }
    public RelayCommand DeleteBackupCommand { get; }
    public RelayCommand RefreshBackupsCommand { get; }

    public MainViewModel()
    {
        _settings = _store.LoadSettings();
        _autoScrollConsole = _settings.AutoScrollConsole;

        StartCommand = new RelayCommand(StartSelected, () => SelectedServer?.CanStart == true);
        StopCommand = new RelayCommand(StopSelected, () => SelectedServer?.IsRunning == true);
        RestartCommand = new RelayCommand(RestartSelected, () => SelectedServer?.IsRunning == true);
        ForceKillCommand = new RelayCommand(ForceKillSelected, () => SelectedServer?.IsRunning == true);
        SendConsoleCommand = new RelayCommand(SendCurrentCommand, () => SelectedServer?.IsRunning == true);
        QuickCommand = new RelayCommand(p => SendQuick(p as string), p => SelectedServer?.IsRunning == true);
        ClearConsoleCommand = new RelayCommand(() =>
        {
            if (SelectedServer == null) return;
            while (SelectedServer.PendingConsoleLines.TryDequeue(out _)) { }
            SelectedServer.ConsoleLines.Clear();
        }, () => SelectedServer != null);
        AcceptEulaCommand = new RelayCommand(AcceptEulaForSelected, () => SelectedServer != null);
        OpenFolderCommand = new RelayCommand(OpenSelectedFolder, () => SelectedServer != null);
        OpenBackupsFolderCommand = new RelayCommand(OpenBackupsFolder, () => SelectedServer != null);
        DeleteProfileCommand = new RelayCommand(DeleteSelectedProfile, () => SelectedServer != null);
        SaveConfigCommand = new RelayCommand(SaveConfigForSelected, () => SelectedServer != null);
        ReloadConfigCommand = new RelayCommand(LoadSelectedServerIntoUi, () => SelectedServer != null);
        BrowseJarCommand = new RelayCommand(BrowseJarForSelected, () => SelectedServer != null);
        BrowseJavaCommand = new RelayCommand(BrowseJavaExecutable);
        RefreshJavaCommand = new AsyncRelayCommand(RefreshJavaAsync);
        SetRamPresetCommand = new RelayCommand(ApplyRamPreset);
        DownloadJavaHelpCommand = new RelayCommand(OpenJavaDownloadPage);

        AddOpCommand = new AsyncRelayCommand(AddOpAsync, () => SelectedServer != null);
        RemoveOpCommand = new RelayCommand(p => RemoveOp(p as OpEntry), _ => SelectedServer != null);
        AddWhitelistCommand = new AsyncRelayCommand(AddWhitelistAsync, () => SelectedServer != null);
        RemoveWhitelistCommand = new RelayCommand(p => RemoveWhitelist(p as WhitelistEntry), _ => SelectedServer != null);
        BanPlayerCommand = new AsyncRelayCommand(BanPlayerAsync, () => SelectedServer != null);
        PardonPlayerCommand = new RelayCommand(p => PardonPlayer(p as BannedPlayerEntry), _ => SelectedServer != null);
        KickOnlinePlayerCommand = new RelayCommand(p => KickPlayer(p as string ?? SelectedOnlinePlayer), _ => SelectedServer?.IsRunning == true);
        OpOnlinePlayerCommand = new RelayCommand(async p => await OpNameAsync(p as string ?? SelectedOnlinePlayer), _ => SelectedServer != null);
        BanOnlinePlayerCommand = new RelayCommand(async p => await BanNameAsync(p as string ?? SelectedOnlinePlayer), _ => SelectedServer != null);
        BroadcastCommand = new RelayCommand(SendBroadcast, () => SelectedServer?.IsRunning == true);
        RefreshPlayersCommand = new RelayCommand(RefreshPlayerLists, () => SelectedServer != null);

        CreateBackupCommand = new AsyncRelayCommand(() => CreateBackupForProfileAsync(SelectedServer), () => SelectedServer != null && !IsBackingUp);
        RestoreBackupCommand = new AsyncRelayCommand(RestoreSelectedBackupAsync, () => SelectedServer != null && SelectedBackup != null && SelectedServer.CanStart);
        DeleteBackupCommand = new RelayCommand(DeleteSelectedBackup, () => SelectedBackup != null);
        RefreshBackupsCommand = new RelayCommand(RefreshBackupsAndWorlds, () => SelectedServer != null);

        LoadProfilesFromDisk();

        _metricsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _metricsTimer.Tick += MetricsTimer_Tick;
        _metricsTimer.Start();

        _consoleFlushTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        _consoleFlushTimer.Tick += ConsoleFlushTimer_Tick;
        _consoleFlushTimer.Start();

        _ = RefreshJavaAsync();
    }

    private void LoadProfilesFromDisk()
    {
        var profiles = _store.LoadProfiles();

        // First-run convenience: auto-detect any existing server jar in the working directory
        if (profiles.Count == 0)
        {
            var autoProfile = TryDetectExistingJarInFolder(Environment.CurrentDirectory);
            if (autoProfile != null)
            {
                profiles.Add(autoProfile);
                _store.SaveProfiles(profiles);
            }
        }

        foreach (var profile in profiles)
        {
            AttachProfile(profile);
        }

        SelectedServer = Servers.FirstOrDefault(s => s.Profile.Id == _settings.LastSelectedProfileId)
                         ?? Servers.FirstOrDefault();
    }

    private static ServerProfile? TryDetectExistingJarInFolder(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        try
        {
            var jar = Directory.EnumerateFiles(folder, "*.jar")
                .FirstOrDefault(f =>
                {
                    var name = Path.GetFileName(f).ToLowerInvariant();
                    return name.StartsWith("paper") || name.StartsWith("purpur") ||
                           name.StartsWith("fabric") || name.StartsWith("vanilla") ||
                           name == "server.jar";
                });

            if (jar == null) return null;
            var meta = JavaDetectorService.InspectServerJar(jar);
            return new ServerProfile
            {
                Name = meta.Software == ServerSoftware.Custom
                    ? Path.GetFileNameWithoutExtension(jar)
                    : $"{meta.Software} {meta.MinecraftVersion}",
                ServerDirectory = folder,
                JarFileName = Path.GetFileName(jar),
                Software = meta.Software,
                MinecraftVersion = meta.MinecraftVersion,
                RequiredJavaVersion = meta.RequiredJavaVersion
            };
        }
        catch
        {
            return null;
        }
    }

    public ServerProfileItemViewModel AddProfile(ServerProfile profile, bool select = true)
    {
        var vm = AttachProfile(profile);
        PersistProfiles();
        if (select)
            SelectedServer = vm;
        StatusMessage = $"Added server profile '{profile.Name}'.";
        return vm;
    }

    private ServerProfileItemViewModel AttachProfile(ServerProfile profile)
    {
        var vm = new ServerProfileItemViewModel(profile);

        vm.ProcessService.OutputReceived += line =>
        {
            vm.PendingConsoleLines.Enqueue(line);
        };

        vm.ProcessService.StateChanged += newState =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                var prev = vm.State;
                vm.State = newState;

                if (newState == ServerState.Crashed && vm.Profile.AutoRestartOnCrash)
                {
                    vm.PendingConsoleLines.Enqueue(new ConsoleLine
                    {
                        Text = "Auto-restart on crash is enabled. Restarting in 3 seconds...",
                        Level = ConsoleLineLevel.Warn
                    });
                    _ = Task.Delay(3000).ContinueWith(_ =>
                    {
                        Application.Current?.Dispatcher.BeginInvoke(() =>
                        {
                            if (vm.State == ServerState.Crashed)
                                StartProfile(vm);
                        });
                    });
                }

                if (newState == ServerState.Online && prev == ServerState.Starting)
                {
                    StatusMessage = $"'{vm.Name}' is now Online!";
                    RefreshPlayerLists();
                }
                else if (newState == ServerState.Offline)
                {
                    vm.UptimeText = "00:00:00";
                    vm.MemoryMb = 0;
                    vm.CpuPercent = 0;
                    StatusMessage = $"'{vm.Name}' stopped.";
                }

                RelayCommand.RaiseCanExecuteChanged();
            });
        };

        vm.ProcessService.OnlinePlayersChanged += () =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                List<string> snapshot;
                lock (vm.ProcessService.OnlinePlayers)
                    snapshot = vm.ProcessService.OnlinePlayers.OrderBy(p => p).ToList();

                vm.OnlinePlayerCount = snapshot.Count;
                if (SelectedServer == vm)
                {
                    OnlinePlayers.Clear();
                    foreach (var p in snapshot)
                        OnlinePlayers.Add(p);
                }
            });
        };

        Servers.Add(vm);
        return vm;
    }

    public void PersistProfiles()
    {
        _store.SaveProfiles(Servers.Select(s => s.Profile));
    }

    public async Task RefreshJavaAsync()
    {
        StatusMessage = "Scanning for installed Java runtimes...";
        var found = await _javaDetector.DetectInstallationsAsync();
        JavaInstallations.Clear();
        foreach (var j in found)
            JavaInstallations.Add(j);

        OnPropertyChanged(nameof(JavaWarningText));
        OnPropertyChanged(nameof(HasJavaWarning));
        OnPropertyChanged(nameof(LaunchCommandPreview));
        StatusMessage = found.Count > 0
            ? $"Detected {found.Count} Java installation(s)."
            : "No Java installations detected.";
    }

    private JavaInstallation? ResolveJavaForProfile(ServerProfile profile, string? overridePath = null)
    {
        var path = overridePath ?? profile.JavaPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            var match = JavaInstallations.FirstOrDefault(j => j.ExecutablePath.Equals(path, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
            return _javaDetector.InspectJavaExecutable(path);
        }

        return _javaDetector.SelectBestJava(JavaInstallations, profile.RequiredJavaVersion);
    }

    private void LoadSelectedServerIntoUi()
    {
        if (SelectedServer == null)
        {
            OnlinePlayers.Clear();
            Ops.Clear();
            Whitelist.Clear();
            BannedPlayers.Clear();
            Backups.Clear();
            Worlds.Clear();
            return;
        }

        var p = SelectedServer.Profile;
        CfgName = p.Name;
        CfgServerDir = p.ServerDirectory;
        CfgJarFileName = p.JarFileName;
        CfgSelectedJavaPath = p.JavaPath;
        CfgMinMemoryMb = p.MinMemoryMb;
        CfgMaxMemoryMb = p.MaxMemoryMb;
        CfgUseAikarFlags = p.UseAikarFlags;
        CfgNoGui = p.NoGui;
        CfgAutoRestart = p.AutoRestartOnCrash;
        CfgExtraJvmArgs = p.ExtraJvmArgs;
        CfgAutoBackupEnabled = p.AutoBackupEnabled;
        CfgAutoBackupInterval = p.AutoBackupIntervalMinutes;
        CfgMaxBackupsToKeep = p.MaxBackupsToKeep;

        IsEulaAccepted = ServerPropertiesService.IsEulaAccepted(p.ServerDirectory);

        var props = ServerPropertiesService.Load(p.ServerDirectory);
        PropMotd = props.GetValueOrDefault("motd", "A Minecraft Server");
        PropPort = props.GetValueOrDefault("server-port", "25565");
        PropMaxPlayers = props.GetValueOrDefault("max-players", "20");
        PropGamemode = props.GetValueOrDefault("gamemode", "survival");
        PropDifficulty = props.GetValueOrDefault("difficulty", "normal");
        PropOnlineMode = GetBool(props, "online-mode", true);
        PropWhitelist = GetBool(props, "white-list", false);
        PropEnforceWhitelist = GetBool(props, "enforce-whitelist", false);
        PropPvp = GetBool(props, "pvp", true);
        PropAllowFlight = GetBool(props, "allow-flight", false);
        PropCommandBlocks = GetBool(props, "enable-command-block", false);
        PropSpawnMonsters = GetBool(props, "spawn-monsters", true);
        PropSpawnAnimals = GetBool(props, "spawn-animals", true);
        PropHardcore = GetBool(props, "hardcore", false);
        PropViewDistance = props.GetValueOrDefault("view-distance", "10");
        PropSimDistance = props.GetValueOrDefault("simulation-distance", "10");
        PropLevelName = props.GetValueOrDefault("level-name", "world");
        PropLevelSeed = props.GetValueOrDefault("level-seed", "");
        PropSpawnProtection = props.GetValueOrDefault("spawn-protection", "16");
        RawPropertiesText = ServerPropertiesService.LoadRaw(p.ServerDirectory);

        OnlinePlayers.Clear();
        lock (SelectedServer.ProcessService.OnlinePlayers)
        {
            foreach (var pl in SelectedServer.ProcessService.OnlinePlayers.OrderBy(x => x))
                OnlinePlayers.Add(pl);
        }

        RefreshPlayerLists();
        RefreshBackupsAndWorlds();
    }

    private void SaveConfigForSelected()
    {
        if (SelectedServer == null) return;
        var p = SelectedServer.Profile;

        p.Name = string.IsNullOrWhiteSpace(CfgName) ? p.Name : CfgName.Trim();
        p.ServerDirectory = CfgServerDir.Trim();
        p.JarFileName = CfgJarFileName.Trim();
        p.JavaPath = CfgSelectedJavaPath;
        p.MinMemoryMb = Math.Max(512, CfgMinMemoryMb);
        p.MaxMemoryMb = Math.Max(p.MinMemoryMb, CfgMaxMemoryMb);
        p.UseAikarFlags = CfgUseAikarFlags;
        p.NoGui = CfgNoGui;
        p.AutoRestartOnCrash = CfgAutoRestart;
        p.ExtraJvmArgs = CfgExtraJvmArgs;
        p.AutoBackupEnabled = CfgAutoBackupEnabled;
        p.AutoBackupIntervalMinutes = Math.Max(5, CfgAutoBackupInterval);
        p.MaxBackupsToKeep = Math.Max(1, CfgMaxBackupsToKeep);

        if (File.Exists(p.JarFullPath))
        {
            var meta = JavaDetectorService.InspectServerJar(p.JarFullPath);
            if (meta.MinecraftVersion != "Unknown") p.MinecraftVersion = meta.MinecraftVersion;
            p.RequiredJavaVersion = meta.RequiredJavaVersion;
            if (p.Software == ServerSoftware.Custom && meta.Software != ServerSoftware.Custom)
                p.Software = meta.Software;
        }

        if (ShowRawProperties)
        {
            ServerPropertiesService.SaveRaw(p.ServerDirectory, RawPropertiesText);
        }
        else
        {
            var updates = new Dictionary<string, string>
            {
                ["motd"] = PropMotd,
                ["server-port"] = PropPort,
                ["max-players"] = PropMaxPlayers,
                ["gamemode"] = PropGamemode,
                ["difficulty"] = PropDifficulty,
                ["online-mode"] = PropOnlineMode ? "true" : "false",
                ["white-list"] = PropWhitelist ? "true" : "false",
                ["enforce-whitelist"] = PropEnforceWhitelist ? "true" : "false",
                ["pvp"] = PropPvp ? "true" : "false",
                ["allow-flight"] = PropAllowFlight ? "true" : "false",
                ["enable-command-block"] = PropCommandBlocks ? "true" : "false",
                ["spawn-monsters"] = PropSpawnMonsters ? "true" : "false",
                ["spawn-animals"] = PropSpawnAnimals ? "true" : "false",
                ["hardcore"] = PropHardcore ? "true" : "false",
                ["view-distance"] = PropViewDistance,
                ["simulation-distance"] = PropSimDistance,
                ["level-name"] = PropLevelName,
                ["level-seed"] = PropLevelSeed,
                ["spawn-protection"] = PropSpawnProtection
            };
            ServerPropertiesService.Save(p.ServerDirectory, updates);
            RawPropertiesText = ServerPropertiesService.LoadRaw(p.ServerDirectory);
        }

        SelectedServer.NotifyMetadataChanged();
        PersistProfiles();
        OnPropertyChanged(nameof(JavaWarningText));
        OnPropertyChanged(nameof(HasJavaWarning));
        OnPropertyChanged(nameof(LaunchCommandPreview));
        StatusMessage = $"Saved settings for '{p.Name}'. Restart server if running to apply changes.";
    }

    private void StartSelected()
    {
        if (SelectedServer != null)
            StartProfile(SelectedServer);
    }

    private void StartProfile(ServerProfileItemViewModel vm)
    {
        if (!vm.CanStart) return;

        // Check EULA
        if (!ServerPropertiesService.IsEulaAccepted(vm.Profile.ServerDirectory))
        {
            var result = MessageBox.Show(
                "You need to accept the Minecraft EULA (https://aka.ms/MinecraftEULA) before starting this server.\n\nAccept EULA now and start the server?",
                "Accept Minecraft EULA",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;
            ServerPropertiesService.AcceptEula(vm.Profile.ServerDirectory);
            if (SelectedServer == vm) IsEulaAccepted = true;
        }

        var java = ResolveJavaForProfile(vm.Profile);
        if (java == null)
        {
            var dl = MessageBox.Show(
                "No Java runtime was found on your PC.\n\nWould you like to open the Eclipse Temurin download page?",
                "Java Not Found",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (dl == MessageBoxResult.Yes) OpenJavaDownloadPage();
            return;
        }

        if (vm.Profile.RequiredJavaVersion.HasValue && java.MajorVersion < vm.Profile.RequiredJavaVersion.Value)
        {
            var cont = MessageBox.Show(
                $"This server ({vm.VersionBadge}) requires Java {vm.Profile.RequiredJavaVersion.Value}, but the selected Java is Java {java.MajorVersion} ({java.VersionString}).\n\n" +
                $"Click 'Yes' to open the Java {vm.Profile.RequiredJavaVersion.Value} download page (recommended), or 'No' to try launching anyway.",
                "Java Version Mismatch",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning);

            if (cont == MessageBoxResult.Yes)
            {
                OpenJavaDownloadPage();
                return;
            }
            if (cont == MessageBoxResult.Cancel)
                return;
        }

        vm.Profile.LastStartedAt = DateTime.UtcNow;
        PersistProfiles();
        StatusMessage = $"Starting '{vm.Name}'...";
        vm.ProcessService.Start(vm.Profile, java.ExecutablePath);
    }

    private void StopSelected() => SelectedServer?.ProcessService.StopGracefully();

    private void RestartSelected()
    {
        var vm = SelectedServer;
        if (vm == null || !vm.IsRunning) return;

        StatusMessage = $"Restarting '{vm.Name}'...";
        vm.ProcessService.StopGracefully();

        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 60 && vm.ProcessService.IsRunning; i++)
                await Task.Delay(500);

            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (!vm.ProcessService.IsRunning)
                    StartProfile(vm);
            });
        });
    }

    private void ForceKillSelected()
    {
        if (SelectedServer == null || !SelectedServer.IsRunning) return;
        if (_settings.PromptBeforeForceKill)
        {
            var result = MessageBox.Show(
                "Force killing can cause unsaved world data loss.\n\nAre you sure you want to kill the server process?",
                "Force Kill Server",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;
        }
        SelectedServer.ProcessService.ForceKill();
    }

    private void SendCurrentCommand()
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(CommandInput)) return;
        var cmd = CommandInput.Trim();
        SelectedServer.CommandHistory.Add(cmd);
        _historyIndex = -1;
        CommandInput = string.Empty;
        SelectedServer.ProcessService.SendCommand(cmd);
    }

    public void NavigateHistory(int direction)
    {
        if (SelectedServer == null || SelectedServer.CommandHistory.Count == 0) return;
        var hist = SelectedServer.CommandHistory;

        if (_historyIndex == -1)
        {
            if (direction < 0) _historyIndex = hist.Count - 1;
            else return;
        }
        else
        {
            _historyIndex += direction;
            if (_historyIndex >= hist.Count)
            {
                _historyIndex = -1;
                CommandInput = string.Empty;
                return;
            }
            if (_historyIndex < 0) _historyIndex = 0;
        }

        CommandInput = hist[_historyIndex];
    }

    private void SendQuick(string? command)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(command)) return;
        SelectedServer.ProcessService.SendCommand(command);
    }

    private void AcceptEulaForSelected()
    {
        if (SelectedServer == null) return;
        ServerPropertiesService.AcceptEula(SelectedServer.Profile.ServerDirectory);
        IsEulaAccepted = true;
        StatusMessage = "EULA accepted (eula=true).";
    }

    private void OpenSelectedFolder()
    {
        if (SelectedServer == null) return;
        OpenDirectory(SelectedServer.Profile.ServerDirectory);
    }

    private void OpenBackupsFolder()
    {
        if (SelectedServer == null) return;
        OpenDirectory(SelectedServer.Profile.BackupDirectory);
    }

    private static void OpenDirectory(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    private void OpenJavaDownloadPage()
    {
        var ver = SelectedServer?.Profile.RequiredJavaVersion ?? 21;
        Process.Start(new ProcessStartInfo
        {
            FileName = $"https://adoptium.net/temurin/releases/?version={ver}&os=windows&arch=x64",
            UseShellExecute = true
        });
    }

    private void DeleteSelectedProfile()
    {
        if (SelectedServer == null) return;
        if (SelectedServer.IsRunning)
        {
            MessageBox.Show("Stop the server before removing its profile.", "Server Running",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(
            $"Remove server profile '{SelectedServer.Name}' from the launcher?\n\n(Your server files on disk will NOT be deleted.)",
            "Remove Server Profile",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes) return;
        var toRemove = SelectedServer;
        Servers.Remove(toRemove);
        PersistProfiles();
        SelectedServer = Servers.FirstOrDefault();
    }

    private void BrowseJarForSelected()
    {
        if (SelectedServer == null) return;
        var dlg = new OpenFileDialog
        {
            Title = "Select Server JAR",
            Filter = "Java Archive (*.jar)|*.jar",
            InitialDirectory = Directory.Exists(CfgServerDir) ? CfgServerDir : Environment.CurrentDirectory
        };
        if (dlg.ShowDialog() == true)
        {
            CfgServerDir = Path.GetDirectoryName(dlg.FileName) ?? CfgServerDir;
            CfgJarFileName = Path.GetFileName(dlg.FileName);
            OnPropertyChanged(nameof(LaunchCommandPreview));
        }
    }

    private void BrowseJavaExecutable()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select java.exe",
            Filter = "Java Executable (java.exe)|java.exe|Executables (*.exe)|*.exe"
        };
        if (dlg.ShowDialog() == true)
        {
            var info = _javaDetector.InspectJavaExecutable(dlg.FileName);
            if (info != null && !JavaInstallations.Any(j => j.ExecutablePath.Equals(info.ExecutablePath, StringComparison.OrdinalIgnoreCase)))
                JavaInstallations.Insert(0, info);
            CfgSelectedJavaPath = dlg.FileName;
        }
    }

    private void ApplyRamPreset(object? param)
    {
        if (param is string s && int.TryParse(s, out var mb))
        {
            CfgMaxMemoryMb = mb;
            CfgMinMemoryMb = mb >= 4096 ? Math.Min(mb, 4096) : Math.Max(512, mb / 2);
        }
    }

    public void RefreshPlayerLists()
    {
        if (SelectedServer == null) return;
        var dir = SelectedServer.Profile.ServerDirectory;

        Ops.Clear();
        foreach (var op in PlayerManagementService.LoadOps(dir))
            Ops.Add(op);

        Whitelist.Clear();
        foreach (var wl in PlayerManagementService.LoadWhitelist(dir))
            Whitelist.Add(wl);

        BannedPlayers.Clear();
        foreach (var ban in PlayerManagementService.LoadBannedPlayers(dir))
            BannedPlayers.Add(ban);
    }

    private async Task AddOpAsync() => await OpNameAsync(PlayerInputName);

    private async Task OpNameAsync(string? rawName)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(rawName)) return;
        var name = rawName.Trim();

        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"op {name}");
            await Task.Delay(400);
            RefreshPlayerLists();
        }
        else
        {
            var (uuid, canonical) = await PlayerManagementService.ResolvePlayerUuidAsync(name, PropOnlineMode);
            var list = PlayerManagementService.LoadOps(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(o => o.Name.Equals(canonical, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new OpEntry { Uuid = uuid, Name = canonical, Level = 4 });
                PlayerManagementService.SaveOps(SelectedServer.Profile.ServerDirectory, list);
            }
            RefreshPlayerLists();
        }

        PlayerInputName = "";
        StatusMessage = $"Granted Op to {name}.";
    }

    private void RemoveOp(OpEntry? entry)
    {
        if (SelectedServer == null || entry == null) return;
        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"deop {entry.Name}");
        }
        var list = PlayerManagementService.LoadOps(SelectedServer.Profile.ServerDirectory)
            .Where(o => !o.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveOps(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Removed Op from {entry.Name}.";
    }

    private async Task AddWhitelistAsync()
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(PlayerInputName)) return;
        var name = PlayerInputName.Trim();

        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"whitelist add {name}");
            await Task.Delay(400);
            RefreshPlayerLists();
        }
        else
        {
            var (uuid, canonical) = await PlayerManagementService.ResolvePlayerUuidAsync(name, PropOnlineMode);
            var list = PlayerManagementService.LoadWhitelist(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(w => w.Name.Equals(canonical, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new WhitelistEntry { Uuid = uuid, Name = canonical });
                PlayerManagementService.SaveWhitelist(SelectedServer.Profile.ServerDirectory, list);
            }
            RefreshPlayerLists();
        }

        PlayerInputName = "";
        StatusMessage = $"Added {name} to whitelist.";
    }

    private void RemoveWhitelist(WhitelistEntry? entry)
    {
        if (SelectedServer == null || entry == null) return;
        if (SelectedServer.IsRunning)
            SelectedServer.ProcessService.SendCommand($"whitelist remove {entry.Name}");
        var list = PlayerManagementService.LoadWhitelist(SelectedServer.Profile.ServerDirectory)
            .Where(w => !w.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveWhitelist(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Removed {entry.Name} from whitelist.";
    }

    private async Task BanPlayerAsync() => await BanNameAsync(PlayerInputName);

    private async Task BanNameAsync(string? rawName)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(rawName)) return;
        var name = rawName.Trim();
        var reason = string.IsNullOrWhiteSpace(BanReason) ? "Banned by an operator." : BanReason.Trim();

        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"ban {name} {reason}");
            await Task.Delay(400);
            RefreshPlayerLists();
        }
        else
        {
            var (uuid, canonical) = await PlayerManagementService.ResolvePlayerUuidAsync(name, PropOnlineMode);
            var list = PlayerManagementService.LoadBannedPlayers(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(b => b.Name.Equals(canonical, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new BannedPlayerEntry { Uuid = uuid, Name = canonical, Reason = reason });
                PlayerManagementService.SaveBannedPlayers(SelectedServer.Profile.ServerDirectory, list);
            }
            RefreshPlayerLists();
        }

        PlayerInputName = "";
        StatusMessage = $"Banned {name}.";
    }

    private void PardonPlayer(BannedPlayerEntry? entry)
    {
        if (SelectedServer == null || entry == null) return;
        if (SelectedServer.IsRunning)
            SelectedServer.ProcessService.SendCommand($"pardon {entry.Name}");
        var list = PlayerManagementService.LoadBannedPlayers(SelectedServer.Profile.ServerDirectory)
            .Where(b => !b.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveBannedPlayers(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Unbanned {entry.Name}.";
    }

    private void KickPlayer(string? name)
    {
        if (SelectedServer == null || !SelectedServer.IsRunning || string.IsNullOrWhiteSpace(name)) return;
        SelectedServer.ProcessService.SendCommand($"kick {name.Trim()}");
        StatusMessage = $"Kicked {name.Trim()}.";
    }

    private void SendBroadcast()
    {
        if (SelectedServer == null || !SelectedServer.IsRunning || string.IsNullOrWhiteSpace(BroadcastText)) return;
        SelectedServer.ProcessService.SendCommand($"say {BroadcastText.Trim()}");
        BroadcastText = "";
    }

    public void RefreshBackupsAndWorlds()
    {
        if (SelectedServer == null) return;

        Worlds.Clear();
        foreach (var w in BackupService.GetWorldFolders(SelectedServer.Profile.ServerDirectory))
            Worlds.Add(w);

        Backups.Clear();
        foreach (var b in BackupService.ListBackups(SelectedServer.Profile))
            Backups.Add(b);
    }

    private async Task CreateBackupForProfileAsync(ServerProfileItemViewModel? vm)
    {
        if (vm == null || IsBackingUp) return;
        IsBackingUp = true;
        bool wasRunning = vm.IsRunning;

        try
        {
            if (wasRunning)
            {
                BackupStatusText = "Flushing world saves...";
                vm.ProcessService.SendCommand("save-off", echo: false);
                vm.ProcessService.SendCommand("save-all flush", echo: false);
                await Task.Delay(1500);
            }

            var progress = new Progress<string>(msg => BackupStatusText = msg);
            var info = await BackupService.CreateBackupAsync(vm.Profile, progress);
            vm.LastAutoBackupUtc = DateTime.UtcNow;

            if (SelectedServer == vm)
                RefreshBackupsAndWorlds();

            StatusMessage = $"Backup created: {info.FileName} ({info.SizeFormatted})";
            BackupStatusText = $"Saved {info.FileName} ({info.SizeFormatted})";
        }
        catch (Exception ex)
        {
            BackupStatusText = $"Backup failed: {ex.Message}";
            MessageBox.Show($"Failed to create backup:\n{ex.Message}", "Backup Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (wasRunning)
                vm.ProcessService.SendCommand("save-on", echo: false);
            IsBackingUp = false;
        }
    }

    private async Task RestoreSelectedBackupAsync()
    {
        if (SelectedServer == null || SelectedBackup == null || SelectedServer.IsRunning) return;
        var res = MessageBox.Show(
            $"Restore backup '{SelectedBackup.FileName}'?\n\nCurrent world folders contained in this backup will be replaced!",
            "Restore Backup",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (res != MessageBoxResult.Yes) return;

        try
        {
            BackupStatusText = "Restoring backup...";
            await BackupService.RestoreBackupAsync(SelectedServer.Profile, SelectedBackup);
            RefreshBackupsAndWorlds();
            LoadSelectedServerIntoUi();
            BackupStatusText = "Restore complete.";
            StatusMessage = $"Restored backup '{SelectedBackup.FileName}'.";
        }
        catch (Exception ex)
        {
            BackupStatusText = $"Restore failed: {ex.Message}";
            MessageBox.Show($"Failed to restore backup:\n{ex.Message}", "Restore Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteSelectedBackup()
    {
        if (SelectedBackup == null) return;
        var res = MessageBox.Show(
            $"Delete backup file '{SelectedBackup.FileName}'?",
            "Delete Backup",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (res != MessageBoxResult.Yes) return;
        BackupService.DeleteBackup(SelectedBackup);
        RefreshBackupsAndWorlds();
        StatusMessage = "Backup deleted.";
    }

    private void ConsoleFlushTimer_Tick(object? sender, EventArgs e)
    {
        bool selectedUpdated = false;
        int maxLines = Math.Max(200, _settings.MaxConsoleLines);

        foreach (var vm in Servers)
        {
            if (vm.PendingConsoleLines.IsEmpty)
                continue;

            int drained = 0;
            while (drained < 250 && vm.PendingConsoleLines.TryDequeue(out var line))
            {
                vm.ConsoleLines.Add(line);
                drained++;
            }

            while (vm.ConsoleLines.Count > maxLines)
            {
                vm.ConsoleLines.RemoveAt(0);
            }

            if (drained > 0 && vm == SelectedServer)
                selectedUpdated = true;
        }

        if (selectedUpdated)
            SelectedConsoleAppended?.Invoke();
    }

    private void MetricsTimer_Tick(object? sender, EventArgs e)
    {
        foreach (var vm in Servers)
        {
            if (vm.ProcessService.IsRunning)
            {
                var (mem, cpu) = vm.ProcessService.SampleMetrics();
                vm.MemoryMb = mem;
                vm.CpuPercent = cpu;
                if (vm.ProcessService.StartedAt is DateTime started)
                {
                    var span = DateTime.UtcNow - started;
                    vm.UptimeText = $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
                }

                // Auto-backup scheduler
                if (vm.Profile.AutoBackupEnabled && vm.State == ServerState.Online && !IsBackingUp)
                {
                    var last = vm.LastAutoBackupUtc ?? vm.ProcessService.StartedAt ?? DateTime.UtcNow;
                    if ((DateTime.UtcNow - last).TotalMinutes >= vm.Profile.AutoBackupIntervalMinutes)
                    {
                        vm.LastAutoBackupUtc = DateTime.UtcNow;
                        _ = CreateBackupForProfileAsync(vm);
                    }
                }
            }
        }
    }

    public void ShutdownAllCheck(System.ComponentModel.CancelEventArgs e)
    {
        var running = Servers.Where(s => s.ProcessService.IsRunning).ToList();
        if (running.Count == 0) return;

        var res = MessageBox.Show(
            $"{running.Count} server(s) are still running.\n\nSend graceful 'stop' to all running servers and close?",
            "Servers Running",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        if (res == MessageBoxResult.Cancel)
        {
            e.Cancel = true;
            return;
        }

        if (res == MessageBoxResult.Yes)
        {
            foreach (var s in running)
                s.ProcessService.StopGracefully();
        }
    }

    private static bool GetBool(Dictionary<string, string> dict, string key, bool fallback)
    {
        if (!dict.TryGetValue(key, out var val)) return fallback;
        return val.Equals("true", StringComparison.OrdinalIgnoreCase);
    }
}
