using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using MinecraftServerLauncher.Models;
using MinecraftServerLauncher.Services;

namespace MinecraftServerLauncher.ViewModels;

public class ServerProfileItemViewModel : ObservableObject
{
    private ServerState _state = ServerState.Offline;
    private int _onlinePlayerCount;
    private double _memoryMb;
    private double _cpuPercent;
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
