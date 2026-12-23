namespace MinecraftServerLauncher.Models;

public class JavaInstallation
{
    public string ExecutablePath { get; set; } = string.Empty;
    public string VersionString { get; set; } = "Unknown";
    public int MajorVersion { get; set; }
    public string Vendor { get; set; } = "Unknown";
    public string Architecture { get; set; } = "x64";

    public string DisplayName =>
        MajorVersion > 0
            ? $"Java {MajorVersion} ({VersionString}) — {Vendor}"
            : $"Java ({VersionString}) — {ExecutablePath}";

    public override string ToString() => DisplayName;
}

public class AppSettings
{
    public string DefaultServersRoot { get; set; } = string.Empty;
    public string? LastSelectedProfileId { get; set; }
    public string SelectedTheme { get; set; } = "EmeraldDark";
    public bool OnboardingCompleted { get; set; } = false;
    public bool AutoWhitelistJoinedPlayers { get; set; } = true;
    public bool MinimizeToTrayWhenRunning { get; set; } = true;
    public int MaxConsoleLines { get; set; } = 1500;
    public bool PromptBeforeForceKill { get; set; } = true;
}

public class ConsoleLine
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Text { get; set; } = string.Empty;
    public ConsoleLineLevel Level { get; set; } = ConsoleLineLevel.Info;
}

public enum ConsoleLineLevel
{
    Info,
    Warn,
    Error,
    Command,
    System,
    Success
}

public class LogDisplayLine
{
    public int LineNumber { get; set; }
    public string Text { get; set; } = string.Empty;
    public ConsoleLineLevel Level { get; set; } = ConsoleLineLevel.Info;
}

public class BackupInfo
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsAutomatic { get; set; }
    public string ServerLabel { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }

    public string SizeFormatted
    {
        get
        {
            string[] units = ["B", "KB", "MB", "GB", "TB"];
            double len = SizeBytes;
            int order = 0;
            while (len >= 1024 && order < units.Length - 1)
            {
                order++;
                len /= 1024;
            }
            return $"{len:0.##} {units[order]}";
        }
    }
}

public class WorldFolderInfo
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    public string SizeFormatted
    {
        get
        {
            string[] units = ["B", "KB", "MB", "GB"];
            double len = SizeBytes;
            int order = 0;
            while (len >= 1024 && order < units.Length - 1)
            {
                order++;
                len /= 1024;
            }
            return $"{len:0.##} {units[order]}";
        }
    }
}
