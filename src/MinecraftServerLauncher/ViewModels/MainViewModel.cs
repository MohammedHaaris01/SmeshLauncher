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
    private readonly JavaInstallerService _javaInstaller = new();
    private readonly ServerJarDownloadService _jarDownloader = new();
    private readonly DispatcherTimer _metricsTimer;
    private readonly DispatcherTimer _consoleFlushTimer;
    private readonly AppSettings _settings;
    private bool _isLowPowerMode;
    private int _metricsTickCount;

    public event Action? SelectedConsoleAppended;

    private ServerProfileItemViewModel? _selectedServer;
    private string _activeSection = "Overview";
    private string _commandInput = string.Empty;
    private int _historyIndex = -1;
    private string _statusMessage = "Ready";
    private bool _isEditingServerName;
    private string _renameInput = string.Empty;

    // Logs tab
    private string? _selectedLogFile;
    private string _logSearchText = string.Empty;

    // Config / Software tab backing fields
    private string _cfgName = "";
    private string _cfgServerDir = "";
    private string _cfgJarFileName = "";
    private string _cfgSelectedJavaPath = "";
    private string _cfgWorkspaceRoot = "";
    private int _cfgMinMemoryMb = 2048;
    private int _cfgMaxMemoryMb = 4096;
    private bool _cfgUseAikarFlags = true;
    private bool _cfgNoGui = true;
    private bool _cfgAutoRestart;
    private string _cfgExtraJvmArgs = "";
    private GcPreset _cfgGcPreset = GcPreset.Aikar;
    private bool _cfgAutoBackupOnStop = true;
    private int _cfgAutoBackupMinAgeHours = 24;
    private int _cfgMaxBackupsToKeep = 5;
    private bool _isInstallingJava;
    private double _javaInstallProgress;
    private string _javaInstallStatus = "";
    private string? _selectedUpdateVersion;
    private bool _isUpdatingJar;
    private double _updateJarProgress;
    private string _updateJarStatus = "";
    private System.Windows.Media.ImageSource? _serverIconPreview;

    // server.properties backing fields
    private string _propMotd = "A Minecraft Server";
    private string _propPort = "25565";
    private int _propMaxPlayers = 20;
    private string _propGamemode = "survival";
    private string _propDifficulty = "normal";
    private bool _propCracked;
    private bool _propForceGamemode;
    private bool _propWhitelist;
    private bool _propEnforceWhitelist;
    private bool _propPvp = true;
    private bool _propAllowFlight;
    private bool _propCommandBlocks;
    private bool _propSpawnMonsters = true;
    private bool _propSpawnAnimals = true;
    private bool _propHardcore;
    private int _propViewDistance = 10;
    private int _propSimDistance = 10;
    private string _propLevelName = "world";
    private string _propLevelSeed = "";
    private int _propSpawnProtection = 16;
    private bool _showRawProperties;
    private string _rawPropertiesText = "";
    private bool _isEulaAccepted;

    // Players tab backing fields
    private string _playerInputName = "";
    private string _banReason = "Banned by an operator.";
    private string _ipBanInput = "";
    private string _playerListView = "All"; // All | Whitelist | Ops | Banned | BannedIps
    private PlayerCardItem? _selectedPlayerCard;

    // Backup tab backing fields
    private string _newBackupName = "";
    private string _backupStatusText = "";
    private bool _isBackingUp;

    public ObservableCollection<ServerProfileItemViewModel> Servers { get; } = [];
    public ObservableCollection<JavaInstallation> JavaInstallations { get; } = [];
    public ObservableCollection<string> LogFiles { get; } = [];
    public ObservableCollection<LogDisplayLine> LogLines { get; } = [];
    public ObservableCollection<PlayerCardItem> OnlinePlayerCards { get; } = [];
    public ObservableCollection<PlayerCardItem> OfflinePlayerCards { get; } = [];
    public ObservableCollection<OpEntry> Ops { get; } = [];
    public ObservableCollection<WhitelistEntry> Whitelist { get; } = [];
    public ObservableCollection<BannedPlayerEntry> BannedPlayers { get; } = [];
    public ObservableCollection<BannedIpEntry> BannedIps { get; } = [];
    public ObservableCollection<BackupInfo> Backups { get; } = [];
    public ObservableCollection<WorldFolderInfo> Worlds { get; } = [];
    public ObservableCollection<string> AvailableUpdateVersions { get; } = [];

    public IReadOnlyList<AppTheme> AvailableThemes => ThemeService.Themes;
    public GcPreset[] GcPresetOptions { get; } = [GcPreset.Aikar, GcPreset.Zgc, GcPreset.None];
    public string[] GamemodeOptions { get; } = ["survival", "creative", "adventure", "spectator"];
    public string[] DifficultyOptions { get; } = ["peaceful", "easy", "normal", "hard"];

    public AppSettings Settings => _settings;
    public ProfileStore Store => _store;

    public string ActiveSection
    {
        get => _activeSection;
        set
        {
            if (SetProperty(ref _activeSection, value))
            {
                if (value == "Logs") RefreshLogsList();
                else if (value == "Players")
                {
                    if (SelectedServer?.IsRunning == true)
                        SelectedServer.ProcessService.SendCommand("list", echo: false);
                    RefreshPlayerLists();
                }
                else if (value == "Backups") RefreshBackupsAndWorlds();
            }
        }
    }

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
    public string CommandInput { get => _commandInput; set => SetProperty(ref _commandInput, value); }
    public bool AutoWhitelistJoinedPlayers
    {
        get => _settings.AutoWhitelistJoinedPlayers;
        set
        {
            if (_settings.AutoWhitelistJoinedPlayers == value) return;
            _settings.AutoWhitelistJoinedPlayers = value;
            _store.SaveSettings(_settings);
            OnPropertyChanged();
            if (value) RefreshPlayerLists();
        }
    }
    public bool MinimizeToTrayWhenRunning
    {
        get => _settings.MinimizeToTrayWhenRunning;
        set
        {
            if (_settings.MinimizeToTrayWhenRunning == value) return;
            _settings.MinimizeToTrayWhenRunning = value;
            _store.SaveSettings(_settings);
            OnPropertyChanged();
        }
    }
    public string SelectedThemeId
    {
        get => _settings.SelectedTheme;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || _settings.SelectedTheme == value) return;
            _settings.SelectedTheme = value;
            _store.SaveSettings(_settings);
            ThemeService.ApplyTheme(value);
            OnPropertyChanged();
        }
    }
    public bool IsEditingServerName { get => _isEditingServerName; set => SetProperty(ref _isEditingServerName, value); }
    public string RenameInput { get => _renameInput; set => SetProperty(ref _renameInput, value); }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }
    public bool IsEulaAccepted { get => _isEulaAccepted; set => SetProperty(ref _isEulaAccepted, value); }
    public string ServerAddressDisplay => $"localhost:{_propPort}";

    // Logs
    public string? SelectedLogFile
    {
        get => _selectedLogFile;
        set { if (SetProperty(ref _selectedLogFile, value)) LoadSelectedLog(); }
    }
    public string LogSearchText
    {
        get => _logSearchText;
        set { if (SetProperty(ref _logSearchText, value)) LoadSelectedLog(); }
    }

    // Config & Software
    public string CfgName { get => _cfgName; set => SetProperty(ref _cfgName, value); }
    public string CfgServerDir { get => _cfgServerDir; set => SetProperty(ref _cfgServerDir, value); }
    public string CfgJarFileName { get => _cfgJarFileName; set => SetProperty(ref _cfgJarFileName, value); }
    public string CfgWorkspaceRoot { get => _cfgWorkspaceRoot; set => SetProperty(ref _cfgWorkspaceRoot, value); }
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
    public GcPreset CfgGcPreset { get => _cfgGcPreset; set { if (SetProperty(ref _cfgGcPreset, value)) { _cfgUseAikarFlags = value == GcPreset.Aikar; OnPropertyChanged(nameof(LaunchCommandPreview)); } } }
    public bool CfgNoGui { get => _cfgNoGui; set { if (SetProperty(ref _cfgNoGui, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public bool CfgAutoRestart { get => _cfgAutoRestart; set => SetProperty(ref _cfgAutoRestart, value); }
    public string CfgExtraJvmArgs { get => _cfgExtraJvmArgs; set { if (SetProperty(ref _cfgExtraJvmArgs, value)) OnPropertyChanged(nameof(LaunchCommandPreview)); } }
    public bool CfgAutoBackupOnStop { get => _cfgAutoBackupOnStop; set => SetProperty(ref _cfgAutoBackupOnStop, value); }
    public int CfgAutoBackupMinAgeHours { get => _cfgAutoBackupMinAgeHours; set => SetProperty(ref _cfgAutoBackupMinAgeHours, value); }
    public int CfgMaxBackupsToKeep { get => _cfgMaxBackupsToKeep; set => SetProperty(ref _cfgMaxBackupsToKeep, value); }
    public bool IsInstallingJava { get => _isInstallingJava; set => SetProperty(ref _isInstallingJava, value); }
    public double JavaInstallProgress { get => _javaInstallProgress; set => SetProperty(ref _javaInstallProgress, value); }
    public string JavaInstallStatus { get => _javaInstallStatus; set => SetProperty(ref _javaInstallStatus, value); }
    public string? SelectedUpdateVersion { get => _selectedUpdateVersion; set => SetProperty(ref _selectedUpdateVersion, value); }
    public bool IsUpdatingJar { get => _isUpdatingJar; set => SetProperty(ref _isUpdatingJar, value); }
    public double UpdateJarProgress { get => _updateJarProgress; set => SetProperty(ref _updateJarProgress, value); }
    public string UpdateJarStatus { get => _updateJarStatus; set => SetProperty(ref _updateJarStatus, value); }
    public System.Windows.Media.ImageSource? ServerIconPreview { get => _serverIconPreview; set => SetProperty(ref _serverIconPreview, value); }

    public string JavaWarningText
    {
        get
        {
            if (SelectedServer == null) return "";
            var required = SelectedServer.Profile.RequiredJavaVersion;
            var chosen = ResolveJavaForProfile(SelectedServer.Profile, _cfgSelectedJavaPath);
            if (chosen == null)
                return "No Java runtime detected. Click 'Install Java 25' to download it automatically.";
            if (required.HasValue && chosen.MajorVersion > 0 && chosen.MajorVersion < required.Value)
                return $"This server requires Java {required.Value}, but Java {chosen.MajorVersion} is selected.";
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
                UseAikarFlags = CfgGcPreset == GcPreset.Aikar,
                GcPreset = CfgGcPreset,
                NoGui = CfgNoGui,
                ExtraJvmArgs = CfgExtraJvmArgs,
                JarFileName = string.IsNullOrWhiteSpace(CfgJarFileName) ? SelectedServer.Profile.JarFileName : CfgJarFileName
            };
            var javaInfo = ResolveJavaForProfile(SelectedServer.Profile, CfgSelectedJavaPath);
            var javaExe = javaInfo?.ExecutablePath ?? "java";
            return $"\"{javaExe}\" {AikarFlagsPreset.BuildLaunchArguments(temp, javaInfo?.MajorVersion ?? 25)}";
        }
    }

    // server.properties
    public string PropMotd { get => _propMotd; set => SetProperty(ref _propMotd, value); }
    public string PropPort { get => _propPort; set { if (SetProperty(ref _propPort, value)) OnPropertyChanged(nameof(ServerAddressDisplay)); } }
    public int PropMaxPlayers { get => _propMaxPlayers; set { if (SetProperty(ref _propMaxPlayers, Math.Clamp(value, 1, 500))) OnPropertyChanged(nameof(PropMaxPlayersKey)); } }
    public string PropMaxPlayersKey => $"max-players={PropMaxPlayers}";
    public string PropGamemode { get => _propGamemode; set { if (SetProperty(ref _propGamemode, value)) OnPropertyChanged(nameof(PropGamemodeKey)); } }
    public string PropGamemodeKey => $"gamemode={PropGamemode}";
    public string PropDifficulty { get => _propDifficulty; set { if (SetProperty(ref _propDifficulty, value)) OnPropertyChanged(nameof(PropDifficultyKey)); } }
    public string PropDifficultyKey => $"difficulty={PropDifficulty}";
    public bool PropCracked { get => _propCracked; set { if (SetProperty(ref _propCracked, value)) OnPropertyChanged(nameof(PropCrackedKey)); } }
    public string PropCrackedKey => $"online-mode={(PropCracked ? "false" : "true")}";
    public bool PropForceGamemode { get => _propForceGamemode; set { if (SetProperty(ref _propForceGamemode, value)) OnPropertyChanged(nameof(PropForceGamemodeKey)); } }
    public string PropForceGamemodeKey => $"force-gamemode={PropForceGamemode.ToString().ToLowerInvariant()}";
    public bool PropWhitelist { get => _propWhitelist; set { if (SetProperty(ref _propWhitelist, value)) OnPropertyChanged(nameof(PropWhitelistKey)); } }
    public string PropWhitelistKey => $"white-list={PropWhitelist.ToString().ToLowerInvariant()}";
    public bool PropEnforceWhitelist { get => _propEnforceWhitelist; set { if (SetProperty(ref _propEnforceWhitelist, value)) OnPropertyChanged(nameof(PropEnforceWhitelistKey)); } }
    public string PropEnforceWhitelistKey => $"enforce-whitelist={PropEnforceWhitelist.ToString().ToLowerInvariant()}";
    public bool PropPvp { get => _propPvp; set { if (SetProperty(ref _propPvp, value)) OnPropertyChanged(nameof(PropPvpKey)); } }
    public string PropPvpKey => $"pvp={PropPvp.ToString().ToLowerInvariant()}";
    public bool PropAllowFlight { get => _propAllowFlight; set { if (SetProperty(ref _propAllowFlight, value)) OnPropertyChanged(nameof(PropAllowFlightKey)); } }
    public string PropAllowFlightKey => $"allow-flight={PropAllowFlight.ToString().ToLowerInvariant()}";
    public bool PropCommandBlocks { get => _propCommandBlocks; set { if (SetProperty(ref _propCommandBlocks, value)) OnPropertyChanged(nameof(PropCommandBlocksKey)); } }
    public string PropCommandBlocksKey => $"enable-command-block={PropCommandBlocks.ToString().ToLowerInvariant()}";
    public bool PropSpawnMonsters { get => _propSpawnMonsters; set { if (SetProperty(ref _propSpawnMonsters, value)) OnPropertyChanged(nameof(PropSpawnMonstersKey)); } }
    public string PropSpawnMonstersKey => $"spawn-monsters={PropSpawnMonsters.ToString().ToLowerInvariant()}";
    public bool PropSpawnAnimals { get => _propSpawnAnimals; set { if (SetProperty(ref _propSpawnAnimals, value)) OnPropertyChanged(nameof(PropSpawnAnimalsKey)); } }
    public string PropSpawnAnimalsKey => $"spawn-animals={PropSpawnAnimals.ToString().ToLowerInvariant()}";
    public bool PropHardcore { get => _propHardcore; set { if (SetProperty(ref _propHardcore, value)) OnPropertyChanged(nameof(PropHardcoreKey)); } }
    public string PropHardcoreKey => $"hardcore={PropHardcore.ToString().ToLowerInvariant()}";
    public int PropViewDistance { get => _propViewDistance; set { if (SetProperty(ref _propViewDistance, Math.Clamp(value, 2, 32))) OnPropertyChanged(nameof(PropViewDistanceKey)); } }
    public string PropViewDistanceKey => $"view-distance={PropViewDistance}";
    public int PropSimDistance { get => _propSimDistance; set { if (SetProperty(ref _propSimDistance, Math.Clamp(value, 2, 32))) OnPropertyChanged(nameof(PropSimDistanceKey)); } }
    public string PropSimDistanceKey => $"simulation-distance={PropSimDistance}";
    public int PropSpawnProtection { get => _propSpawnProtection; set { if (SetProperty(ref _propSpawnProtection, Math.Clamp(value, 0, 128))) OnPropertyChanged(nameof(PropSpawnProtectionKey)); } }
    public string PropSpawnProtectionKey => $"spawn-protection={PropSpawnProtection}";
    public string PropLevelName { get => _propLevelName; set => SetProperty(ref _propLevelName, value); }
    public string PropLevelSeed { get => _propLevelSeed; set => SetProperty(ref _propLevelSeed, value); }
    public bool ShowRawProperties { get => _showRawProperties; set => SetProperty(ref _showRawProperties, value); }
    public string RawPropertiesText { get => _rawPropertiesText; set => SetProperty(ref _rawPropertiesText, value); }

    // Players
    public string PlayerInputName { get => _playerInputName; set => SetProperty(ref _playerInputName, value); }
    public string BanReason { get => _banReason; set => SetProperty(ref _banReason, value); }
    public string IpBanInput { get => _ipBanInput; set => SetProperty(ref _ipBanInput, value); }
    public string PlayerListView { get => _playerListView; set => SetProperty(ref _playerListView, value); }
    public PlayerCardItem? SelectedPlayerCard { get => _selectedPlayerCard; set => SetProperty(ref _selectedPlayerCard, value); }
    public int OnlinePlayersTotal => OnlinePlayerCards.Count;
    public int OfflinePlayersTotal => OfflinePlayerCards.Count;
    public int TotalJoinedPlayersCount => OnlinePlayerCards.Count + OfflinePlayerCards.Count;
    public bool HasOnlinePlayers => OnlinePlayerCards.Count > 0;
    public bool HasOfflinePlayers => OfflinePlayerCards.Count > 0;

    // Backups
    public string NewBackupName { get => _newBackupName; set => SetProperty(ref _newBackupName, value); }
    public string BackupStatusText { get => _backupStatusText; set => SetProperty(ref _backupStatusText, value); }
    public bool IsBackingUp { get => _isBackingUp; set => SetProperty(ref _isBackingUp, value); }

    // Commands
    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand RestartCommand { get; }
    public RelayCommand ForceKillCommand { get; }
    public RelayCommand SendConsoleCommand { get; }
    public RelayCommand ClearConsoleCommand { get; }
    public RelayCommand AcceptEulaCommand { get; }
    public RelayCommand CopyAddressCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand BeginRenameCommand { get; }
    public RelayCommand SaveRenameCommand { get; }
    public RelayCommand CancelRenameCommand { get; }
    public RelayCommand OpenLogsFolderCommand { get; }
    public RelayCommand OpenBackupsFolderCommand { get; }
    public RelayCommand DeleteProfileCommand { get; }
    public RelayCommand SaveConfigCommand { get; }
    public RelayCommand ReloadConfigCommand { get; }
    public RelayCommand BrowseJarCommand { get; }
    public RelayCommand BrowseJavaCommand { get; }
    public RelayCommand BrowseWorkspaceCommand { get; }
    public AsyncRelayCommand RefreshJavaCommand { get; }
    public AsyncRelayCommand InstallJavaCommand { get; }
    public AsyncRelayCommand LoadUpdateVersionsCommand { get; }
    public AsyncRelayCommand UpdateServerJarCommand { get; }
    public RelayCommand PickServerIconCommand { get; }
    public RelayCommand RemoveServerIconCommand { get; }
    public RelayCommand ApplyLowLagDefaultsCommand { get; }
    public RelayCommand SetRamPresetCommand { get; }
    public RelayCommand StepPropertyCommand { get; }

    // Logs
    public RelayCommand RefreshLogsCommand { get; }
    public RelayCommand CopyLogsCommand { get; }

    // Players
    public RelayCommand SetPlayerViewCommand { get; }
    public AsyncRelayCommand AddOpCommand { get; }
    public RelayCommand RemoveOpCommand { get; }
    public AsyncRelayCommand AddWhitelistCommand { get; }
    public RelayCommand RemoveWhitelistCommand { get; }
    public AsyncRelayCommand BanPlayerCommand { get; }
    public RelayCommand PardonPlayerCommand { get; }
    public RelayCommand BanIpCommand { get; }
    public RelayCommand PardonIpCommand { get; }
    public RelayCommand KickPlayerCommand { get; }
    public RelayCommand RefreshPlayersCommand { get; }

    // Backups
    public AsyncRelayCommand CreateBackupCommand { get; }
    public RelayCommand RestoreBackupCommand { get; }
    public RelayCommand DeleteBackupCommand { get; }

    public MainViewModel()
    {
        _settings = _store.LoadSettings();
        _cfgWorkspaceRoot = _settings.DefaultServersRoot;

        StartCommand = new RelayCommand(StartSelected, () => SelectedServer?.CanStart == true);
        StopCommand = new RelayCommand(StopSelected, () => SelectedServer?.IsRunning == true);
        RestartCommand = new RelayCommand(RestartSelected, () => SelectedServer?.IsRunning == true);
        ForceKillCommand = new RelayCommand(ForceKillSelected, () => SelectedServer?.IsRunning == true);
        SendConsoleCommand = new RelayCommand(SendCurrentCommand, () => SelectedServer?.IsRunning == true);
        ClearConsoleCommand = new RelayCommand(() =>
        {
            if (SelectedServer == null) return;
            while (SelectedServer.PendingConsoleLines.TryDequeue(out _)) { }
            SelectedServer.ConsoleLines.Clear();
        }, () => SelectedServer != null);
        AcceptEulaCommand = new RelayCommand(AcceptEulaForSelected, () => SelectedServer != null);
        CopyAddressCommand = new RelayCommand(() =>
        {
            Clipboard.SetText(ServerAddressDisplay);
            StatusMessage = $"Copied {ServerAddressDisplay} to clipboard.";
        });
        OpenFolderCommand = new RelayCommand(() => { if (SelectedServer != null) OpenDirectory(SelectedServer.Profile.ServerDirectory); }, () => SelectedServer != null);
        BeginRenameCommand = new RelayCommand(() =>
        {
            if (SelectedServer == null) return;
            RenameInput = SelectedServer.Name;
            IsEditingServerName = true;
        }, () => SelectedServer != null);
        SaveRenameCommand = new RelayCommand(() =>
        {
            if (SelectedServer == null || string.IsNullOrWhiteSpace(RenameInput)) return;
            var newName = RenameInput.Trim();
            SelectedServer.Name = newName;
            CfgName = newName;
            PersistProfiles();
            IsEditingServerName = false;
            RefreshBackupsAndWorlds();
            StatusMessage = $"Renamed server to '{newName}'.";
        });
        CancelRenameCommand = new RelayCommand(() => IsEditingServerName = false);
        OpenLogsFolderCommand = new RelayCommand(() => { if (SelectedServer != null) OpenDirectory(Path.Combine(SelectedServer.Profile.ServerDirectory, "logs")); }, () => SelectedServer != null);
        OpenBackupsFolderCommand = new RelayCommand(() => { if (SelectedServer != null) OpenDirectory(SelectedServer.Profile.BackupDirectory); }, () => SelectedServer != null);
        DeleteProfileCommand = new RelayCommand(DeleteSelectedProfile, () => SelectedServer != null);
        SaveConfigCommand = new RelayCommand(SaveConfigForSelected, () => SelectedServer != null);
        ReloadConfigCommand = new RelayCommand(LoadSelectedServerIntoUi, () => SelectedServer != null);
        BrowseJarCommand = new RelayCommand(BrowseJarForSelected, () => SelectedServer != null);
        BrowseJavaCommand = new RelayCommand(BrowseJavaExecutable);
        BrowseWorkspaceCommand = new RelayCommand(BrowseWorkspaceRoot);
        RefreshJavaCommand = new AsyncRelayCommand(RefreshJavaAsync);
        InstallJavaCommand = new AsyncRelayCommand(p => InstallJavaAsync(p is string s && int.TryParse(s, out var v) ? v : SelectedServer?.Profile.RequiredJavaVersion ?? 25), _ => !IsInstallingJava);
        LoadUpdateVersionsCommand = new AsyncRelayCommand(LoadUpdateVersionsAsync, () => SelectedServer != null && SelectedServer.Profile.Software != ServerSoftware.Custom);
        UpdateServerJarCommand = new AsyncRelayCommand(UpdateServerJarAsync, () => SelectedServer != null && SelectedServer.CanStart && !string.IsNullOrWhiteSpace(SelectedUpdateVersion) && !IsUpdatingJar);
        PickServerIconCommand = new RelayCommand(PickServerIcon, () => SelectedServer != null);
        RemoveServerIconCommand = new RelayCommand(RemoveServerIcon, () => SelectedServer != null);
        ApplyLowLagDefaultsCommand = new RelayCommand(ApplyLowLagDefaults, () => SelectedServer != null);
        SetRamPresetCommand = new RelayCommand(ApplyRamPreset);
        StepPropertyCommand = new RelayCommand(StepProperty);

        RefreshLogsCommand = new RelayCommand(RefreshLogsList, () => SelectedServer != null);
        CopyLogsCommand = new RelayCommand(CopyCurrentLog, () => LogLines.Count > 0);

        SetPlayerViewCommand = new RelayCommand(p => PlayerListView = p as string ?? "All");
        AddOpCommand = new AsyncRelayCommand(p => OpNameAsync(p as string ?? PlayerInputName), _ => SelectedServer != null);
        RemoveOpCommand = new RelayCommand(p => RemoveOp(p is OpEntry e ? e.Name : p as string), _ => SelectedServer != null);
        AddWhitelistCommand = new AsyncRelayCommand(p => AddWhitelistAsync(p as string ?? PlayerInputName), _ => SelectedServer != null);
        RemoveWhitelistCommand = new RelayCommand(p => RemoveWhitelist(p is WhitelistEntry e ? e.Name : p as string), _ => SelectedServer != null);
        BanPlayerCommand = new AsyncRelayCommand(p => BanNameAsync(p as string ?? PlayerInputName), _ => SelectedServer != null);
        PardonPlayerCommand = new RelayCommand(p => PardonPlayer(p is BannedPlayerEntry e ? e.Name : p as string), _ => SelectedServer != null);
        BanIpCommand = new RelayCommand(BanIpAddress, () => SelectedServer != null);
        PardonIpCommand = new RelayCommand(p => PardonIp(p as BannedIpEntry), _ => SelectedServer != null);
        KickPlayerCommand = new RelayCommand(p => KickPlayer(p as string ?? SelectedPlayerCard?.Name), _ => SelectedServer?.IsRunning == true);
        RefreshPlayersCommand = new RelayCommand(() =>
        {
            if (SelectedServer?.IsRunning == true)
                SelectedServer.ProcessService.SendCommand("list", echo: false);
            RefreshPlayerLists();
        }, () => SelectedServer != null);

        CreateBackupCommand = new AsyncRelayCommand(() => CreateManualBackupAsync(), () => SelectedServer != null && !IsBackingUp);
        RestoreBackupCommand = new RelayCommand(async p => await RestoreBackupAsync(p as BackupInfo), p => SelectedServer != null && SelectedServer.CanStart && p is BackupInfo);
        DeleteBackupCommand = new RelayCommand(p => DeleteBackup(p as BackupInfo), p => p is BackupInfo);

        LoadProfilesFromDisk();

        _metricsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _metricsTimer.Tick += MetricsTimer_Tick;
        _metricsTimer.Start();

        _consoleFlushTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        _consoleFlushTimer.Tick += ConsoleFlushTimer_Tick;
        _consoleFlushTimer.Start();

        _ = RefreshJavaAsync();
    }

    private void LoadProfilesFromDisk()
    {
        var profiles = _store.LoadProfiles();
        foreach (var profile in profiles)
            AttachProfile(profile);

        SelectedServer = Servers.FirstOrDefault(s => s.Profile.Id == _settings.LastSelectedProfileId)
                         ?? Servers.FirstOrDefault();
    }

    public bool NeedsOnboarding => !_settings.OnboardingCompleted && Servers.Count == 0;

    public void CompleteOnboarding(string workspaceRoot, ServerProfile? firstProfile)
    {
        _settings.DefaultServersRoot = workspaceRoot;
        _settings.OnboardingCompleted = true;
        CfgWorkspaceRoot = workspaceRoot;
        _store.SaveSettings(_settings);

        if (firstProfile != null)
            AddProfile(firstProfile, select: true);
    }

    public ServerProfileItemViewModel AddProfile(ServerProfile profile, bool select = true)
    {
        var vm = AttachProfile(profile);
        _settings.OnboardingCompleted = true;
        _store.SaveSettings(_settings);
        PersistProfiles();
        if (select) SelectedServer = vm;
        StatusMessage = $"Added '{profile.Name}'.";
        return vm;
    }

    private ServerProfileItemViewModel AttachProfile(ServerProfile profile)
    {
        var vm = new ServerProfileItemViewModel(profile);
        vm.ProcessService.OutputReceived += line => vm.PendingConsoleLines.Enqueue(line);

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
                        Text = "Auto-restart enabled. Restarting in 3 seconds...",
                        Level = ConsoleLineLevel.Warn
                    });
                    _ = Task.Delay(3000).ContinueWith(_ =>
                    {
                        Application.Current?.Dispatcher.BeginInvoke(() =>
                        {
                            if (vm.State == ServerState.Crashed) StartProfile(vm);
                        });
                    });
                }

                if (newState == ServerState.Online && prev == ServerState.Starting)
                {
                    StatusMessage = $"'{vm.Name}' is now Online!";
                    vm.ProcessService.SendCommand("list", echo: false);
                    if (vm.Profile.Software != ServerSoftware.Vanilla)
                    {
                        vm.TpsDetails = "Waiting...";
                        _ = Task.Delay(3000).ContinueWith(_ =>
                        {
                            if (vm.State == ServerState.Online && vm.Profile.Software != ServerSoftware.Vanilla)
                                vm.ProcessService.RequestSilentTps();
                        });
                    }
                    if (SelectedServer == vm) RefreshPlayerLists();
                }
                else if (newState == ServerState.Offline)
                {
                    vm.UptimeText = "00:00:00";
                    vm.MemoryMb = 0;
                    vm.CpuPercent = 0;
                    vm.ClearTps();
                    StatusMessage = $"'{vm.Name}' stopped.";

                    if (prev is ServerState.Stopping or ServerState.Online && BackupService.ShouldAutoBackupOnStop(vm.Profile))
                    {
                        _ = CreateBackupForProfileAsync(vm, customName: null, isAutomatic: true);
                    }
                    if (SelectedServer == vm) RefreshPlayerLists();
                }

                RelayCommand.RaiseCanExecuteChanged();
            });
        };

        vm.ProcessService.OnlinePlayersChanged += () =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                int count;
                lock (vm.ProcessService.OnlinePlayers) count = vm.ProcessService.OnlinePlayers.Count;
                vm.OnlinePlayerCount = count;
                if (SelectedServer == vm) RefreshPlayerLists();
            });
        };

        vm.ProcessService.TpsUpdated += (t1, t5, t15) =>
        {
            Application.Current?.Dispatcher.BeginInvoke(() => vm.SetTps(t1, t5, t15));
        };

        Servers.Add(vm);
        return vm;
    }

    public void PersistProfiles() => _store.SaveProfiles(Servers.Select(s => s.Profile));

    public async Task RefreshJavaAsync()
    {
        var found = await _javaDetector.DetectInstallationsAsync();
        JavaInstallations.Clear();
        foreach (var j in found) JavaInstallations.Add(j);
        OnPropertyChanged(nameof(JavaWarningText));
        OnPropertyChanged(nameof(HasJavaWarning));
        OnPropertyChanged(nameof(LaunchCommandPreview));
    }

    private async Task InstallJavaAsync(int majorVersion)
    {
        IsInstallingJava = true;
        JavaInstallProgress = 0;
        JavaInstallStatus = $"Preparing Java {majorVersion} download...";

        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                JavaInstallProgress = p.Percent;
                JavaInstallStatus = p.StatusText;
            });
            var exe = await _javaInstaller.InstallTemurinAsync(majorVersion, progress);
            await RefreshJavaAsync();
            CfgSelectedJavaPath = exe;
            StatusMessage = $"Installed Java {majorVersion} successfully!";
            JavaInstallStatus = $"Installed Java {majorVersion}!";
        }
        catch (Exception ex)
        {
            JavaInstallStatus = $"Failed: {ex.Message}";
            MessageBox.Show($"Could not install Java {majorVersion}:\n{ex.Message}", "Java Install Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsInstallingJava = false;
        }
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
            OnlinePlayerCards.Clear();
            OfflinePlayerCards.Clear();
            Ops.Clear();
            Whitelist.Clear();
            BannedPlayers.Clear();
            BannedIps.Clear();
            Backups.Clear();
            Worlds.Clear();
            LogFiles.Clear();
            LogLines.Clear();
            return;
        }

        var p = SelectedServer.Profile;
        IsEditingServerName = false;
        CfgName = p.Name;
        CfgServerDir = p.ServerDirectory;
        CfgJarFileName = p.JarFileName;
        CfgSelectedJavaPath = p.JavaPath;
        CfgWorkspaceRoot = _settings.DefaultServersRoot;
        CfgMinMemoryMb = p.MinMemoryMb;
        CfgMaxMemoryMb = p.MaxMemoryMb;
        CfgUseAikarFlags = p.UseAikarFlags;
        CfgGcPreset = p.GcPreset;
        CfgNoGui = p.NoGui;
        CfgAutoRestart = p.AutoRestartOnCrash;
        CfgExtraJvmArgs = p.ExtraJvmArgs;
        CfgAutoBackupOnStop = p.AutoBackupOnStop;
        CfgAutoBackupMinAgeHours = p.AutoBackupMinAgeHours;
        CfgMaxBackupsToKeep = p.MaxBackupsToKeep;
        ServerIconPreview = ServerIconService.LoadPreview(p.ServerDirectory);
        AvailableUpdateVersions.Clear();
        SelectedUpdateVersion = null;

        IsEulaAccepted = ServerPropertiesService.IsEulaAccepted(p.ServerDirectory);

        var props = ServerPropertiesService.Load(p.ServerDirectory);
        PropMotd = props.GetValueOrDefault("motd", "A Minecraft Server");
        PropPort = props.GetValueOrDefault("server-port", "25565");
        PropMaxPlayers = GetInt(props, "max-players", 20);
        PropGamemode = props.GetValueOrDefault("gamemode", "survival");
        PropDifficulty = props.GetValueOrDefault("difficulty", "normal");
        PropCracked = !GetBool(props, "online-mode", true);
        PropForceGamemode = GetBool(props, "force-gamemode", false);
        PropWhitelist = GetBool(props, "white-list", false);
        PropEnforceWhitelist = GetBool(props, "enforce-whitelist", false);
        PropPvp = GetBool(props, "pvp", true);
        PropAllowFlight = GetBool(props, "allow-flight", false);
        PropCommandBlocks = GetBool(props, "enable-command-block", false);
        PropSpawnMonsters = GetBool(props, "spawn-monsters", true);
        PropSpawnAnimals = GetBool(props, "spawn-animals", true);
        PropHardcore = GetBool(props, "hardcore", false);
        PropViewDistance = GetInt(props, "view-distance", 10);
        PropSimDistance = GetInt(props, "simulation-distance", 10);
        PropSpawnProtection = GetInt(props, "spawn-protection", 16);
        PropLevelName = props.GetValueOrDefault("level-name", "world");
        PropLevelSeed = props.GetValueOrDefault("level-seed", "");
        RawPropertiesText = ServerPropertiesService.LoadRaw(p.ServerDirectory);

        RefreshPlayerLists();
        RefreshBackupsAndWorlds();
        RefreshLogsList();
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
        p.GcPreset = CfgGcPreset;
        p.UseAikarFlags = CfgGcPreset == GcPreset.Aikar;
        p.NoGui = CfgNoGui;
        p.AutoRestartOnCrash = CfgAutoRestart;
        p.ExtraJvmArgs = CfgExtraJvmArgs;
        p.AutoBackupOnStop = CfgAutoBackupOnStop;
        p.AutoBackupMinAgeHours = Math.Max(1, CfgAutoBackupMinAgeHours);
        p.MaxBackupsToKeep = Math.Max(1, CfgMaxBackupsToKeep);

        if (!string.IsNullOrWhiteSpace(CfgWorkspaceRoot))
        {
            _settings.DefaultServersRoot = CfgWorkspaceRoot.Trim();
            _store.SaveSettings(_settings);
        }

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
                ["max-players"] = PropMaxPlayers.ToString(),
                ["gamemode"] = PropGamemode,
                ["difficulty"] = PropDifficulty,
                ["online-mode"] = PropCracked ? "false" : "true",
                ["force-gamemode"] = PropForceGamemode ? "true" : "false",
                ["white-list"] = PropWhitelist ? "true" : "false",
                ["enforce-whitelist"] = PropEnforceWhitelist ? "true" : "false",
                ["pvp"] = PropPvp ? "true" : "false",
                ["allow-flight"] = PropAllowFlight ? "true" : "false",
                ["enable-command-block"] = PropCommandBlocks ? "true" : "false",
                ["spawn-monsters"] = PropSpawnMonsters ? "true" : "false",
                ["spawn-animals"] = PropSpawnAnimals ? "true" : "false",
                ["hardcore"] = PropHardcore ? "true" : "false",
                ["view-distance"] = PropViewDistance.ToString(),
                ["simulation-distance"] = PropSimDistance.ToString(),
                ["level-name"] = PropLevelName,
                ["level-seed"] = PropLevelSeed,
                ["spawn-protection"] = PropSpawnProtection.ToString()
            };
            ServerPropertiesService.Save(p.ServerDirectory, updates);
            RawPropertiesText = ServerPropertiesService.LoadRaw(p.ServerDirectory);
        }

        SelectedServer.NotifyMetadataChanged();
        PersistProfiles();
        OnPropertyChanged(nameof(JavaWarningText));
        OnPropertyChanged(nameof(HasJavaWarning));
        OnPropertyChanged(nameof(LaunchCommandPreview));
        StatusMessage = $"Saved settings for '{p.Name}'.";
    }

    private void StepProperty(object? param)
    {
        if (param is not string s) return;
        var parts = s.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var delta)) return;

        switch (parts[0])
        {
            case "max-players": PropMaxPlayers += delta; break;
            case "view-distance": PropViewDistance += delta; break;
            case "simulation-distance": PropSimDistance += delta; break;
            case "spawn-protection": PropSpawnProtection += delta; break;
        }
    }

    private void StartSelected() { if (SelectedServer != null) StartProfile(SelectedServer); }

    private void StartProfile(ServerProfileItemViewModel vm)
    {
        if (!vm.CanStart) return;
        if (!ServerPropertiesService.IsEulaAccepted(vm.Profile.ServerDirectory))
        {
            var result = MessageBox.Show(
                "Accept the Minecraft EULA (https://aka.ms/MinecraftEULA) and start the server?",
                "Accept Minecraft EULA", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;
            ServerPropertiesService.AcceptEula(vm.Profile.ServerDirectory);
            if (SelectedServer == vm) IsEulaAccepted = true;
        }

        var java = ResolveJavaForProfile(vm.Profile);
        if (java == null || (vm.Profile.RequiredJavaVersion.HasValue && java.MajorVersion < vm.Profile.RequiredJavaVersion.Value))
        {
            var req = vm.Profile.RequiredJavaVersion ?? 25;
            var ask = MessageBox.Show(
                $"This server needs Java {req}. Download and install Eclipse Temurin Java {req} automatically now?",
                "Java Required", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ask == MessageBoxResult.Yes)
            {
                ActiveSection = "Software";
                _ = InstallJavaAsync(req);
            }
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
        vm.ProcessService.StopGracefully();
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 60 && vm.ProcessService.IsRunning; i++)
                await Task.Delay(500);
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (!vm.ProcessService.IsRunning) StartProfile(vm);
            });
        });
    }

    private void ForceKillSelected()
    {
        if (SelectedServer == null || !SelectedServer.IsRunning) return;
        if (_settings.PromptBeforeForceKill)
        {
            if (MessageBox.Show("Force killing can lose unsaved world data. Continue?", "Force Kill",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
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
            if (_historyIndex >= hist.Count) { _historyIndex = -1; CommandInput = string.Empty; return; }
            if (_historyIndex < 0) _historyIndex = 0;
        }
        CommandInput = hist[_historyIndex];
    }

    private void AcceptEulaForSelected()
    {
        if (SelectedServer == null) return;
        ServerPropertiesService.AcceptEula(SelectedServer.Profile.ServerDirectory);
        IsEulaAccepted = true;
        StatusMessage = "EULA accepted.";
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
        if (MessageBox.Show($"Remove '{SelectedServer.Name}' from SmeshLauncher?\n(Files on disk will NOT be deleted.)",
                "Remove Profile", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        Servers.Remove(SelectedServer);
        PersistProfiles();
        SelectedServer = Servers.FirstOrDefault();
    }

    private void BrowseJarForSelected()
    {
        if (SelectedServer == null) return;
        var dlg = new OpenFileDialog { Title = "Select Server JAR", Filter = "Java Archive (*.jar)|*.jar" };
        if (dlg.ShowDialog() == true)
        {
            CfgServerDir = Path.GetDirectoryName(dlg.FileName) ?? CfgServerDir;
            CfgJarFileName = Path.GetFileName(dlg.FileName);
            OnPropertyChanged(nameof(LaunchCommandPreview));
        }
    }

    private void BrowseJavaExecutable()
    {
        var dlg = new OpenFileDialog { Title = "Select java.exe", Filter = "java.exe|java.exe|Executables (*.exe)|*.exe" };
        if (dlg.ShowDialog() == true)
        {
            var info = _javaDetector.InspectJavaExecutable(dlg.FileName);
            if (info != null && !JavaInstallations.Any(j => j.ExecutablePath.Equals(info.ExecutablePath, StringComparison.OrdinalIgnoreCase)))
                JavaInstallations.Insert(0, info);
            CfgSelectedJavaPath = dlg.FileName;
        }
    }

    private void BrowseWorkspaceRoot()
    {
        var dlg = new OpenFolderDialog { Title = "Select Servers Workspace Folder" };
        if (dlg.ShowDialog() == true)
        {
            CfgWorkspaceRoot = dlg.FolderName;
            _settings.DefaultServersRoot = dlg.FolderName;
            _store.SaveSettings(_settings);
            StatusMessage = $"Workspace folder updated to {dlg.FolderName}";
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

    // ---- Logs ----
    public void RefreshLogsList()
    {
        if (SelectedServer == null) return;
        var prev = SelectedLogFile;
        var files = LogFileService.ListLogFiles(SelectedServer.Profile.ServerDirectory);
        LogFiles.Clear();
        foreach (var f in files) LogFiles.Add(f);
        SelectedLogFile = prev != null && files.Contains(prev) ? prev : files.FirstOrDefault();
    }

    private void LoadSelectedLog()
    {
        LogLines.Clear();
        if (SelectedServer == null || string.IsNullOrWhiteSpace(SelectedLogFile)) return;
        foreach (var line in LogFileService.ReadLogFile(SelectedServer.Profile.ServerDirectory, SelectedLogFile, LogSearchText))
            LogLines.Add(line);
    }

    private void CopyCurrentLog()
    {
        var text = string.Join(Environment.NewLine, LogLines.Select(l => l.Text));
        Clipboard.SetText(text);
        StatusMessage = $"Copied {LogLines.Count} log lines.";
    }

    // ---- Players (FIXED: usercache + online stdout + banned IPs + avatars!) ----
    public void RefreshPlayerLists()
    {
        if (SelectedServer == null) return;
        var dir = SelectedServer.Profile.ServerDirectory;

        var ops = PlayerManagementService.LoadOps(dir);
        var wl = PlayerManagementService.LoadWhitelist(dir);
        var bans = PlayerManagementService.LoadBannedPlayers(dir);
        var banIps = PlayerManagementService.LoadBannedIps(dir);
        var cache = PlayerManagementService.LoadUserCache(dir);

        Ops.Clear(); foreach (var o in ops) Ops.Add(o);
        Whitelist.Clear(); foreach (var w in wl) Whitelist.Add(w);
        BannedPlayers.Clear(); foreach (var b in bans) BannedPlayers.Add(b);
        BannedIps.Clear(); foreach (var bi in banIps) BannedIps.Add(bi);

        HashSet<string> onlineSet;
        lock (SelectedServer.ProcessService.OnlinePlayers)
            onlineSet = new HashSet<string>(SelectedServer.ProcessService.OnlinePlayers, StringComparer.OrdinalIgnoreCase);

        var opNames = new HashSet<string>(ops.Select(o => o.Name), StringComparer.OrdinalIgnoreCase);
        var wlNames = new HashSet<string>(wl.Select(w => w.Name), StringComparer.OrdinalIgnoreCase);
        var banNames = new HashSet<string>(bans.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);

        // Union of everyone known across online + usercache + ops + whitelist + bans
        var allKnown = new Dictionary<string, (string Uuid, string LastSeen)>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in onlineSet) allKnown[n] = ("", "");
        foreach (var c in cache)
        {
            if (string.IsNullOrWhiteSpace(c.Name)) continue;
            var seen = ParseLastSeenFromExpires(c.ExpiresOn);
            allKnown[c.Name] = (c.Uuid, seen);
        }
        foreach (var o in ops) if (!string.IsNullOrWhiteSpace(o.Name)) allKnown.TryAdd(o.Name, (o.Uuid, ""));
        foreach (var w in wl) if (!string.IsNullOrWhiteSpace(w.Name)) allKnown.TryAdd(w.Name, (w.Uuid, ""));
        foreach (var b in bans) if (!string.IsNullOrWhiteSpace(b.Name)) allKnown.TryAdd(b.Name, (b.Uuid, ""));

        // Auto-whitelist everyone who has joined if enabled (skipping banned players)
        if (_settings.AutoWhitelistJoinedPlayers)
        {
            bool whitelistChanged = false;
            foreach (var kv in allKnown)
            {
                if (banNames.Contains(kv.Key) || wlNames.Contains(kv.Key)) continue;
                var uuid = !string.IsNullOrWhiteSpace(kv.Value.Uuid)
                    ? kv.Value.Uuid
                    : PlayerManagementService.CreateOfflineUuid(kv.Key);
                wl.Add(new WhitelistEntry { Uuid = uuid, Name = kv.Key });
                wlNames.Add(kv.Key);
                whitelistChanged = true;
                if (SelectedServer.IsRunning)
                    SelectedServer.ProcessService.SendCommand($"whitelist add {kv.Key}", echo: false);
            }
            if (whitelistChanged)
            {
                PlayerManagementService.SaveWhitelist(dir, wl);
                Whitelist.Clear();
                foreach (var w in wl) Whitelist.Add(w);
            }
        }

        OnlinePlayerCards.Clear();
        OfflinePlayerCards.Clear();

        foreach (var kv in allKnown.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            var card = new PlayerCardItem
            {
                Name = kv.Key,
                Uuid = kv.Value.Uuid,
                LastSeen = kv.Value.LastSeen,
                IsOnline = onlineSet.Contains(kv.Key),
                IsOp = opNames.Contains(kv.Key),
                IsWhitelisted = wlNames.Contains(kv.Key),
                IsBanned = banNames.Contains(kv.Key)
            };

            if (card.IsOnline) OnlinePlayerCards.Add(card);
            else OfflinePlayerCards.Add(card);

            _ = LoadAvatarAsync(card);
        }

        OnPropertyChanged(nameof(OnlinePlayersTotal));
        OnPropertyChanged(nameof(OfflinePlayersTotal));
        OnPropertyChanged(nameof(TotalJoinedPlayersCount));
        OnPropertyChanged(nameof(HasOnlinePlayers));
        OnPropertyChanged(nameof(HasOfflinePlayers));
    }

    private static string ParseLastSeenFromExpires(string expiresOn)
    {
        if (string.IsNullOrWhiteSpace(expiresOn)) return "";
        if (DateTime.TryParseExact(expiresOn.Length >= 19 ? expiresOn[..19] : expiresOn,
                "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var exp))
        {
            return exp.AddMonths(-1).ToString("MMM dd, yyyy");
        }
        return "";
    }

    private static async Task LoadAvatarAsync(PlayerCardItem card)
    {
        var img = await PlayerManagementService.GetPlayerAvatarAsync(card.Name);
        if (img != null)
        {
            Application.Current?.Dispatcher.BeginInvoke(() => card.Avatar = img);
        }
    }

    private async Task OpNameAsync(string? rawName)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(rawName)) return;
        var name = rawName.Trim();
        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"op {name}");
            await Task.Delay(400);
        }
        else
        {
            var (uuid, canonical) = await PlayerManagementService.ResolvePlayerUuidAsync(name, !PropCracked);
            var list = PlayerManagementService.LoadOps(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(o => o.Name.Equals(canonical, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new OpEntry { Uuid = uuid, Name = canonical, Level = 4 });
                PlayerManagementService.SaveOps(SelectedServer.Profile.ServerDirectory, list);
            }
        }
        PlayerInputName = "";
        RefreshPlayerLists();
        StatusMessage = $"Granted Op to {name}.";
    }

    private void RemoveOp(string? name)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(name)) return;
        if (SelectedServer.IsRunning) SelectedServer.ProcessService.SendCommand($"deop {name}");
        var list = PlayerManagementService.LoadOps(SelectedServer.Profile.ServerDirectory)
            .Where(o => !o.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveOps(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Removed Op from {name}.";
    }

    private async Task AddWhitelistAsync(string? rawName)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(rawName)) return;
        var name = rawName.Trim();
        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"whitelist add {name}");
            await Task.Delay(400);
        }
        else
        {
            var (uuid, canonical) = await PlayerManagementService.ResolvePlayerUuidAsync(name, !PropCracked);
            var list = PlayerManagementService.LoadWhitelist(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(w => w.Name.Equals(canonical, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new WhitelistEntry { Uuid = uuid, Name = canonical });
                PlayerManagementService.SaveWhitelist(SelectedServer.Profile.ServerDirectory, list);
            }
        }
        PlayerInputName = "";
        RefreshPlayerLists();
        StatusMessage = $"Added {name} to whitelist.";
    }

    private void RemoveWhitelist(string? name)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(name)) return;
        if (SelectedServer.IsRunning) SelectedServer.ProcessService.SendCommand($"whitelist remove {name}");
        var list = PlayerManagementService.LoadWhitelist(SelectedServer.Profile.ServerDirectory)
            .Where(w => !w.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveWhitelist(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Removed {name} from whitelist.";
    }

    private async Task BanNameAsync(string? rawName)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(rawName)) return;
        var name = rawName.Trim();
        var reason = string.IsNullOrWhiteSpace(BanReason) ? "Banned by an operator." : BanReason.Trim();
        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"ban {name} {reason}");
            await Task.Delay(400);
        }
        else
        {
            var (uuid, canonical) = await PlayerManagementService.ResolvePlayerUuidAsync(name, !PropCracked);
            var list = PlayerManagementService.LoadBannedPlayers(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(b => b.Name.Equals(canonical, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new BannedPlayerEntry { Uuid = uuid, Name = canonical, Reason = reason });
                PlayerManagementService.SaveBannedPlayers(SelectedServer.Profile.ServerDirectory, list);
            }
        }
        PlayerInputName = "";
        RefreshPlayerLists();
        StatusMessage = $"Banned {name}.";
    }

    private void PardonPlayer(string? name)
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(name)) return;
        if (SelectedServer.IsRunning) SelectedServer.ProcessService.SendCommand($"pardon {name}");
        var list = PlayerManagementService.LoadBannedPlayers(SelectedServer.Profile.ServerDirectory)
            .Where(b => !b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveBannedPlayers(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Unbanned {name}.";
    }

    private void BanIpAddress()
    {
        if (SelectedServer == null || string.IsNullOrWhiteSpace(IpBanInput)) return;
        var ip = IpBanInput.Trim();
        var reason = string.IsNullOrWhiteSpace(BanReason) ? "Banned by an operator." : BanReason.Trim();
        if (SelectedServer.IsRunning)
        {
            SelectedServer.ProcessService.SendCommand($"ban-ip {ip} {reason}");
        }
        else
        {
            var list = PlayerManagementService.LoadBannedIps(SelectedServer.Profile.ServerDirectory);
            if (!list.Any(i => i.Ip.Equals(ip, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new BannedIpEntry { Ip = ip, Reason = reason });
                PlayerManagementService.SaveBannedIps(SelectedServer.Profile.ServerDirectory, list);
            }
        }
        IpBanInput = "";
        RefreshPlayerLists();
        StatusMessage = $"Banned IP {ip}.";
    }

    private void PardonIp(BannedIpEntry? entry)
    {
        if (SelectedServer == null || entry == null) return;
        if (SelectedServer.IsRunning) SelectedServer.ProcessService.SendCommand($"pardon-ip {entry.Ip}");
        var list = PlayerManagementService.LoadBannedIps(SelectedServer.Profile.ServerDirectory)
            .Where(i => !i.Ip.Equals(entry.Ip, StringComparison.OrdinalIgnoreCase)).ToList();
        PlayerManagementService.SaveBannedIps(SelectedServer.Profile.ServerDirectory, list);
        RefreshPlayerLists();
        StatusMessage = $"Unbanned IP {entry.Ip}.";
    }

    private void KickPlayer(string? name)
    {
        if (SelectedServer == null || !SelectedServer.IsRunning || string.IsNullOrWhiteSpace(name)) return;
        SelectedServer.ProcessService.SendCommand($"kick {name.Trim()}");
        StatusMessage = $"Kicked {name.Trim()}.";
    }

    // ---- Server Icon, Low-Lag Preset, Jar Updater ----
    private void PickServerIcon()
    {
        if (SelectedServer == null) return;
        var dlg = new OpenFileDialog
        {
            Title = "Choose Server Icon (auto-resized to 64×64 PNG)",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            ServerIconService.SaveResizedIcon(dlg.FileName, SelectedServer.Profile.ServerDirectory);
            ServerIconPreview = ServerIconService.LoadPreview(SelectedServer.Profile.ServerDirectory);
            StatusMessage = "Updated server-icon.png (64×64). Restart server to apply.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not set server icon:\n{ex.Message}", "Server Icon Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RemoveServerIcon()
    {
        if (SelectedServer == null) return;
        ServerIconService.RemoveIcon(SelectedServer.Profile.ServerDirectory);
        ServerIconPreview = null;
        StatusMessage = "Removed server-icon.png.";
    }

    private void ApplyLowLagDefaults()
    {
        if (SelectedServer == null) return;
        PropViewDistance = 10;
        PropSimDistance = 6;
        ServerPropertiesService.Save(SelectedServer.Profile.ServerDirectory, new Dictionary<string, string>
        {
            ["view-distance"] = "10",
            ["simulation-distance"] = "6",
            ["network-compression-threshold"] = "256",
            ["entity-broadcast-range-percentage"] = "85",
            ["sync-chunk-writes"] = "false"
        });
        RawPropertiesText = ServerPropertiesService.LoadRaw(SelectedServer.Profile.ServerDirectory);
        StatusMessage = "Applied low-lag defaults (view 10, sim 6, compression 256, entity range 85%).";
    }

    private async Task LoadUpdateVersionsAsync()
    {
        if (SelectedServer == null) return;
        var sw = SelectedServer.Profile.Software;
        if (sw == ServerSoftware.Custom) return;

        UpdateJarStatus = $"Checking {sw} versions...";
        try
        {
            var versions = await _jarDownloader.GetVersionsAsync(sw);
            AvailableUpdateVersions.Clear();
            foreach (var v in versions) AvailableUpdateVersions.Add(v);
            SelectedUpdateVersion = versions.FirstOrDefault();
            UpdateJarStatus = versions.Count > 0 ? $"Found {versions.Count} {sw} version(s)." : "No versions found.";
        }
        catch (Exception ex)
        {
            UpdateJarStatus = $"Failed: {ex.Message}";
        }
    }

    private async Task UpdateServerJarAsync()
    {
        var vm = SelectedServer;
        if (vm == null || string.IsNullOrWhiteSpace(SelectedUpdateVersion) || vm.IsRunning) return;
        var sw = vm.Profile.Software;
        var targetVer = SelectedUpdateVersion;

        if (MessageBox.Show($"Update '{vm.Name}' to {sw} {targetVer}?\n\nWorlds and configs will NOT be touched.",
                "Update Server JAR", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        IsUpdatingJar = true;
        UpdateJarProgress = 0;
        try
        {
            var progress = new Progress<DownloadProgress>(p =>
            {
                UpdateJarProgress = p.Percent;
                UpdateJarStatus = p.StatusText;
            });

            var oldJar = vm.Profile.JarFullPath;
            var newJarPath = await _jarDownloader.DownloadServerJarAsync(sw, targetVer, vm.Profile.ServerDirectory, progress);
            var meta = JavaDetectorService.InspectServerJar(newJarPath);

            vm.Profile.JarFileName = Path.GetFileName(newJarPath);
            vm.Profile.MinecraftVersion = meta.MinecraftVersion != "Unknown" ? meta.MinecraftVersion : targetVer;
            vm.Profile.RequiredJavaVersion = meta.RequiredJavaVersion;
            CfgJarFileName = vm.Profile.JarFileName;

            if (File.Exists(oldJar) && !oldJar.Equals(newJarPath, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(oldJar); } catch { }
            }

            vm.NotifyMetadataChanged();
            PersistProfiles();
            OnPropertyChanged(nameof(JavaWarningText));
            OnPropertyChanged(nameof(HasJavaWarning));
            OnPropertyChanged(nameof(LaunchCommandPreview));
            UpdateJarStatus = $"Updated to {sw} {vm.Profile.MinecraftVersion}!";
            StatusMessage = $"Updated '{vm.Name}' to {sw} {vm.Profile.MinecraftVersion}.";
        }
        catch (Exception ex)
        {
            UpdateJarStatus = $"Update failed: {ex.Message}";
            MessageBox.Show($"Failed to update server JAR:\n{ex.Message}", "Update Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsUpdatingJar = false;
        }
    }

    public void SetLowPowerMode(bool lowPower)
    {
        if (_isLowPowerMode == lowPower) return;
        _isLowPowerMode = lowPower;
        _metricsTimer.Interval = lowPower ? TimeSpan.FromSeconds(5) : TimeSpan.FromSeconds(1);
        _consoleFlushTimer.Interval = lowPower ? TimeSpan.FromMilliseconds(500) : TimeSpan.FromMilliseconds(100);
    }

    // ---- Backups ----
    public void RefreshBackupsAndWorlds()
    {
        if (SelectedServer == null) return;
        var profile = SelectedServer.Profile;
        var serverDir = profile.ServerDirectory;

        // Load backups quickly and calculate world sizes asynchronously (no UI freeze on huge worlds!)
        Backups.Clear();
        foreach (var b in BackupService.ListBackups(profile)) Backups.Add(b);

        _ = Task.Run(() =>
        {
            var worlds = BackupService.GetWorldFolders(serverDir);
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (SelectedServer?.Profile.Id != profile.Id) return;
                Worlds.Clear();
                foreach (var w in worlds) Worlds.Add(w);
            });
        });
    }

    private Task CreateManualBackupAsync() =>
        CreateBackupForProfileAsync(SelectedServer, NewBackupName, isAutomatic: false);

    private async Task CreateBackupForProfileAsync(ServerProfileItemViewModel? vm, string? customName, bool isAutomatic)
    {
        if (vm == null || IsBackingUp) return;
        IsBackingUp = true;
        bool wasRunning = vm.IsRunning;

        try
        {
            if (wasRunning)
            {
                BackupStatusText = "Saving world before backup...";
                vm.ProcessService.SendCommand("save-off", echo: false);
                vm.ProcessService.SendCommand("save-all flush", echo: false);
                await Task.Delay(1500);
            }

            var progress = new Progress<string>(msg => BackupStatusText = msg);
            var info = await BackupService.CreateBackupAsync(vm.Profile, customName, isAutomatic, progress);

            if (!isAutomatic) NewBackupName = "";
            if (SelectedServer == vm) RefreshBackupsAndWorlds();

            StatusMessage = $"Backup created: {info.DisplayName} ({info.SizeFormatted})";
            BackupStatusText = $"Saved '{info.DisplayName}' ({info.SizeFormatted})";
        }
        catch (Exception ex)
        {
            BackupStatusText = $"Backup failed: {ex.Message}";
            MessageBox.Show($"Failed to create backup:\n{ex.Message}", "Backup Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (wasRunning) vm.ProcessService.SendCommand("save-on", echo: false);
            IsBackingUp = false;
        }
    }

    private async Task RestoreBackupAsync(BackupInfo? backup)
    {
        if (SelectedServer == null || backup == null || SelectedServer.IsRunning) return;
        if (MessageBox.Show($"Restore backup '{backup.DisplayName}'?\nCurrent worlds in this backup will be replaced.",
                "Restore Backup", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            BackupStatusText = "Restoring backup...";
            await BackupService.RestoreBackupAsync(SelectedServer.Profile, backup);
            RefreshBackupsAndWorlds();
            LoadSelectedServerIntoUi();
            BackupStatusText = "Restore complete.";
            StatusMessage = $"Restored '{backup.DisplayName}'.";
        }
        catch (Exception ex)
        {
            BackupStatusText = $"Restore failed: {ex.Message}";
            MessageBox.Show($"Failed to restore backup:\n{ex.Message}", "Restore Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteBackup(BackupInfo? backup)
    {
        if (backup == null) return;
        if (MessageBox.Show($"Delete backup '{backup.DisplayName}'?", "Delete Backup",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        BackupService.DeleteBackup(backup);
        RefreshBackupsAndWorlds();
        StatusMessage = "Backup deleted.";
    }

    // ---- Timers & Shutdown ----
    private void ConsoleFlushTimer_Tick(object? sender, EventArgs e)
    {
        bool selectedUpdated = false;
        int maxLines = Math.Max(200, _settings.MaxConsoleLines);

        foreach (var vm in Servers)
        {
            if (vm.PendingConsoleLines.IsEmpty) continue;
            int drained = 0;
            while (drained < 250 && vm.PendingConsoleLines.TryDequeue(out var line))
            {
                vm.ConsoleLines.Add(line);
                drained++;
            }
            while (vm.ConsoleLines.Count > maxLines)
                vm.ConsoleLines.RemoveAt(0);
            if (drained > 0 && vm == SelectedServer)
                selectedUpdated = true;
        }

        if (selectedUpdated && ActiveSection == "Console" && !_isLowPowerMode)
            SelectedConsoleAppended?.Invoke();
    }

    private void MetricsTimer_Tick(object? sender, EventArgs e)
    {
        _metricsTickCount++;
        bool shouldPollTps = !_isLowPowerMode && (_metricsTickCount % 15 == 0);

        foreach (var vm in Servers)
        {
            if (!vm.ProcessService.IsRunning) continue;
            var (mem, cpu) = vm.ProcessService.SampleMetrics();
            vm.MemoryMb = mem;
            vm.CpuPercent = cpu;
            if (vm.ProcessService.StartedAt is DateTime started)
            {
                var span = DateTime.UtcNow - started;
                vm.UptimeText = $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
            }

            if (shouldPollTps && vm.State == ServerState.Online && vm.Profile.Software != ServerSoftware.Vanilla)
            {
                vm.ProcessService.RequestSilentTps();
            }
        }
    }

    public bool HasAnyRunningServer => Servers.Any(s => s.ProcessService.IsRunning);

    public void StopAllServersGracefully()
    {
        foreach (var s in Servers.Where(x => x.ProcessService.IsRunning))
            s.ProcessService.StopGracefully();
    }

    public void ShutdownAllCheck(System.ComponentModel.CancelEventArgs e)
    {
        var running = Servers.Where(s => s.ProcessService.IsRunning).ToList();
        if (running.Count == 0) return;

        var res = MessageBox.Show(
            $"{running.Count} server(s) still running. Send graceful 'stop' and exit?",
            "Servers Running", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);

        if (res == MessageBoxResult.Cancel) { e.Cancel = true; return; }
        if (res == MessageBoxResult.Yes)
            foreach (var s in running) s.ProcessService.StopGracefully();
    }

    private static void OpenDirectory(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    private static bool GetBool(Dictionary<string, string> dict, string key, bool fallback) =>
        dict.TryGetValue(key, out var val) ? val.Equals("true", StringComparison.OrdinalIgnoreCase) : fallback;

    private static int GetInt(Dictionary<string, string> dict, string key, int fallback) =>
        dict.TryGetValue(key, out var val) && int.TryParse(val, out var n) ? n : fallback;
}
