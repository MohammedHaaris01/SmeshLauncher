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
        AppDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MinecraftServerLauncher");
        Directory.CreateDirectory(AppDataDirectory);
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

    private static string GetDefaultServersRoot()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "MinecraftServers");
    }
}
