using System.IO;
using System.Text.Json;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public class ProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string AppDataDirectory { get; }
    public string ProfilesPath => Path.Combine(AppDataDirectory, "profiles.json");
    public string SettingsPath => Path.Combine(AppDataDirectory, "settings.json");

    public ProfileStore()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(roaming))
            roaming = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        AppDataDirectory = Path.Combine(roaming, "SmeshLauncher");
        Directory.CreateDirectory(AppDataDirectory);

        TryMigrateFromLegacy(roaming);
    }

    private void TryMigrateFromLegacy(string roaming)
    {
        try
        {
            var legacyDir = Path.Combine(roaming, "MinecraftServerLauncher");
            if (!Directory.Exists(legacyDir)) return;

            var legacyProfiles = Path.Combine(legacyDir, "profiles.json");
            if (!File.Exists(ProfilesPath) && File.Exists(legacyProfiles))
                File.Copy(legacyProfiles, ProfilesPath);

            var legacySettings = Path.Combine(legacyDir, "settings.json");
            if (!File.Exists(SettingsPath) && File.Exists(legacySettings))
                File.Copy(legacySettings, SettingsPath);
        }
        catch
        {
            // non-fatal migration attempt
        }
    }

    public List<ServerProfile> LoadProfiles()
    {
        try
        {
            if (!File.Exists(ProfilesPath))
                return [];

            var json = File.ReadAllText(ProfilesPath);
            return JsonSerializer.Deserialize<List<ServerProfile>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void SaveProfiles(IEnumerable<ServerProfile> profiles)
    {
        Directory.CreateDirectory(AppDataDirectory);
        var json = JsonSerializer.Serialize(profiles.ToList(), JsonOptions);
        File.WriteAllText(ProfilesPath, json);
    }

    public AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings != null)
                {
                    if (string.IsNullOrWhiteSpace(settings.DefaultServersRoot))
                        settings.DefaultServersRoot = GetDefaultServersRoot();
                    return settings;
                }
            }
        }
        catch
        {
            // fall through to default
        }

        return new AppSettings
        {
            DefaultServersRoot = GetDefaultServersRoot()
        };
    }

    public void SaveSettings(AppSettings settings)
    {
        Directory.CreateDirectory(AppDataDirectory);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsPath, json);
    }

    public static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        cleaned = cleaned.Replace(' ', '-');
        return string.IsNullOrWhiteSpace(cleaned) ? "MinecraftServer" : cleaned;
    }

    public static string GetUniqueServerFolder(string workspaceRoot, string serverName)
    {
        var safe = SanitizeFolderName(serverName);
        var candidate = Path.Combine(workspaceRoot, safe);
        int i = 2;
        while (Directory.Exists(candidate) && Directory.EnumerateFileSystemEntries(candidate).Any())
        {
            candidate = Path.Combine(workspaceRoot, $"{safe}-{i}");
            i++;
        }
        return candidate;
    }

    private static string GetDefaultServersRoot()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "SmeshServers");
    }
}
