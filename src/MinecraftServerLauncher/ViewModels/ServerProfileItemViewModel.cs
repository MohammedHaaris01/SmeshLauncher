using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows.Media;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;

namespace MinecraftServerLauncher.ViewModels;

public class ServerProfileItemViewModel : ObservableObject
{
    private static readonly SolidColorBrush TpsGoodBrush = Freeze(34, 197, 94);
    private static readonly SolidColorBrush TpsWarnBrush = Freeze(245, 158, 11);
    private static readonly SolidColorBrush TpsBadBrush = Freeze(239, 68, 68);
    private static readonly SolidColorBrush TpsMutedBrush = Freeze(148, 163, 184);

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private ServerState _state = ServerState.Offline;
    private int _onlinePlayerCount;
    private double _memoryMb;
    private double _cpuPercent;
    private double? _tps1m;
    private string _tpsDetails = "Offline";
    private string _uptimeText = "00:00:00";

    public ServerProfile Profile { get; }
    public ServerProcessService ProcessService { get; }
    public ObservableCollection<ConsoleLine> ConsoleLines { get; } = [];
    public ConcurrentQueue<ConsoleLine> PendingConsoleLines { get; } = new();
    public List<string> CommandHistory { get; } = [];
    public DateTime? LastAutoBackupUtc { get; set; }

    public string Name
    {
        get => Profile.Name;
        set
        {
            if (Profile.Name == value) return;
            Profile.Name = value;
            OnPropertyChanged();
        }
    }

    public string VersionBadge =>
        Profile.Software == ServerSoftware.Custom
            ? Profile.MinecraftVersion
            : $"{Profile.Software} {Profile.MinecraftVersion}";

    public ServerState State
    {
        get => _state;
        set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(IsRunning));
                OnPropertyChanged(nameof(CanStart));
            }
        }
    }

    public string StateText => State switch
    {
        ServerState.Online => "Online",
        ServerState.Starting => "Starting",
        ServerState.Stopping => "Stopping",
        ServerState.Crashed => "Crashed",
        _ => "Offline"
    };

    public bool IsRunning => State is ServerState.Starting or ServerState.Online or ServerState.Stopping;
    public bool CanStart => State is ServerState.Offline or ServerState.Crashed;

    public int OnlinePlayerCount
    {
        get => _onlinePlayerCount;
        set => SetProperty(ref _onlinePlayerCount, value);
    }

    public double MemoryMb
    {
        get => _memoryMb;
        set
        {
            if (SetProperty(ref _memoryMb, value))
                OnPropertyChanged(nameof(MemoryText));
        }
    }

    public string MemoryText => IsRunning
        ? $"{MemoryMb:0} / {Profile.MaxMemoryMb} MB"
        : $"0 / {Profile.MaxMemoryMb} MB";

    public double CpuPercent
    {
        get => _cpuPercent;
        set
        {
            if (SetProperty(ref _cpuPercent, value))
                OnPropertyChanged(nameof(CpuText));
        }
    }

    public string CpuText => IsRunning ? $"{CpuPercent:0.0}%" : "0.0%";

    public string UptimeText
    {
        get => _uptimeText;
        set => SetProperty(ref _uptimeText, value);
    }

    public double? Tps1m
    {
        get => _tps1m;
        set
        {
            if (SetProperty(ref _tps1m, value))
            {
                OnPropertyChanged(nameof(TpsText));
                OnPropertyChanged(nameof(TpsBrush));
            }
        }
    }

    public string TpsDetails
    {
        get => _tpsDetails;
        set => SetProperty(ref _tpsDetails, value);
    }

    public string TpsText => Tps1m.HasValue ? $"{Tps1m.Value:0.0}" : "—";

    public Brush TpsBrush => !Tps1m.HasValue
        ? TpsMutedBrush
        : Tps1m.Value >= 19.0 ? TpsGoodBrush
        : Tps1m.Value >= 15.0 ? TpsWarnBrush
        : TpsBadBrush;

    public void SetTps(double t1, double t5, double t15)
    {
        Tps1m = Math.Clamp(t1, 0, 20.0);
        TpsDetails = $"1m: {t1:0.0}  ·  5m: {t5:0.0}  ·  15m: {t15:0.0}";
    }

    public void ClearTps()
    {
        Tps1m = null;
        TpsDetails = IsRunning ? "Waiting..." : "Offline";
    }

    public ServerProfileItemViewModel(ServerProfile profile)
    {
        Profile = profile;
        ProcessService = new ServerProcessService(profile.Id);
    }

    public void NotifyMetadataChanged()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(VersionBadge));
        OnPropertyChanged(nameof(MemoryText));
    }
}
