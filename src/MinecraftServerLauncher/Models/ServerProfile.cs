using System.Text.Json.Serialization;

namespace MinecraftServerLauncher.Models;

public enum ServerSoftware
{
    Custom,
    Paper,
    Vanilla,
    Fabric
}

public enum ServerState
{
    Offline,
    Starting,
    Online,
    Stopping,
    Crashed
}

public enum GcPreset
{
    Aikar,
    Zgc,
    None
}

public class ServerProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "My Minecraft Server";
    public string ServerDirectory { get; set; } = string.Empty;
    public string JarFileName { get; set; } = "server.jar";
    public ServerSoftware Software { get; set; } = ServerSoftware.Custom;
    public string MinecraftVersion { get; set; } = "Unknown";
    public int? RequiredJavaVersion { get; set; }

    // JVM & launch options
    public string JavaPath { get; set; } = string.Empty; // empty = auto-select best
    public int MinMemoryMb { get; set; } = 2048;
    public int MaxMemoryMb { get; set; } = 4096;
    public bool UseAikarFlags { get; set; } = true;
    public GcPreset GcPreset { get; set; } = GcPreset.Aikar;
    public bool NoGui { get; set; } = true;
    public bool AutoRestartOnCrash { get; set; } = false;
    public string ExtraJvmArgs { get; set; } = string.Empty;

    // Backup settings
    public bool AutoBackupEnabled { get; set; } = false;
    public bool AutoBackupOnStop { get; set; } = true;
    public int AutoBackupMinAgeHours { get; set; } = 24;
    public int AutoBackupIntervalMinutes { get; set; } = 60;
    public int MaxBackupsToKeep { get; set; } = 5;
    public string CustomBackupDirectory { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastStartedAt { get; set; }

    [JsonIgnore]
    public string JarFullPath => string.IsNullOrWhiteSpace(ServerDirectory)
        ? JarFileName
        : System.IO.Path.Combine(ServerDirectory, JarFileName);

    [JsonIgnore]
    public string BackupDirectory => string.IsNullOrWhiteSpace(CustomBackupDirectory)
        ? System.IO.Path.Combine(ServerDirectory, "backups")
        : CustomBackupDirectory;
}
