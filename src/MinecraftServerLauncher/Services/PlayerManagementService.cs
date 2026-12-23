using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public class PlayerManagementService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static List<OpEntry> LoadOps(string serverDir) =>
        LoadList<OpEntry>(Path.Combine(serverDir, "ops.json"));

    public static void SaveOps(string serverDir, List<OpEntry> ops) =>
        SaveList(Path.Combine(serverDir, "ops.json"), ops);

    public static List<WhitelistEntry> LoadWhitelist(string serverDir) =>
        LoadList<WhitelistEntry>(Path.Combine(serverDir, "whitelist.json"));

    public static void SaveWhitelist(string serverDir, List<WhitelistEntry> entries) =>
        SaveList(Path.Combine(serverDir, "whitelist.json"), entries);

    public static List<BannedPlayerEntry> LoadBannedPlayers(string serverDir) =>
        LoadList<BannedPlayerEntry>(Path.Combine(serverDir, "banned-players.json"));

    public static void SaveBannedPlayers(string serverDir, List<BannedPlayerEntry> entries) =>
        SaveList(Path.Combine(serverDir, "banned-players.json"), entries);

    public static async Task<(string Uuid, string CanonicalName)> ResolvePlayerUuidAsync(string username, bool onlineMode = true)
    {
        if (onlineMode)
        {
            try
            {
                var url = $"https://api.mojang.com/users/profiles/minecraft/{Uri.EscapeDataString(username.Trim())}";
                using var resp = await Http.GetAsync(url);
                if (resp.IsSuccessStatusCode)
                {
                    var json = await resp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    var rawId = doc.RootElement.GetProperty("id").GetString() ?? "";
                    var name = doc.RootElement.GetProperty("name").GetString() ?? username.Trim();
                    if (rawId.Length == 32)
                    {
                        var formatted = $"{rawId[..8]}-{rawId[8..12]}-{rawId[12..16]}-{rawId[16..20]}-{rawId[20..32]}";
                        return (formatted, name);
                    }
                }
            }
            catch
            {
                // Fall back to offline UUID
            }
        }

        return (CreateOfflineUuid(username.Trim()), username.Trim());
    }

    public static string CreateOfflineUuid(string username)
    {
        var input = Encoding.UTF8.GetBytes("OfflinePlayer:" + username);
        var hash = MD5.HashData(input);
        hash[6] = (byte)((hash[6] & 0x0F) | 0x30); // version 3
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80); // IETF variant

        var hex = Convert.ToHexString(hash).ToLowerInvariant();
        return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..32]}";
    }

    private static List<T> LoadList<T>(string path)
    {
        try
        {
            if (!File.Exists(path)) return [];
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs);
            var json = reader.ReadToEnd();
            return JsonSerializer.Deserialize<List<T>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static void SaveList<T>(string path, List<T> items)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(items, JsonOptions));
    }
}
