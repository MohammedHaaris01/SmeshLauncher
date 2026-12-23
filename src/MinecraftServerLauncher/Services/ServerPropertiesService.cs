using System.IO;

namespace MinecraftServerLauncher.Services;

public class ServerPropertiesService
{
    public static string GetPropertiesPath(string serverDir) =>
        Path.Combine(serverDir, "server.properties");

    public static string GetEulaPath(string serverDir) =>
        Path.Combine(serverDir, "eula.txt");

    public static bool IsEulaAccepted(string serverDir)
    {
        var path = GetEulaPath(serverDir);
        if (!File.Exists(path)) return false;

        try
        {
            foreach (var line in File.ReadAllLines(path))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("eula=", StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed["eula=".Length..].Trim()
                        .Equals("true", StringComparison.OrdinalIgnoreCase);
                }
            }
        }
        catch { }

        return false;
    }

    public static void AcceptEula(string serverDir)
    {
        Directory.CreateDirectory(serverDir);
        var path = GetEulaPath(serverDir);
        var content =
            "#By changing the setting below to TRUE you are indicating your agreement to our EULA (https://aka.ms/MinecraftEULA).\n" +
            $"#{DateTime.UtcNow:ddd MMM dd HH:mm:ss 'UTC' yyyy}\n" +
            "eula=true\n";
        File.WriteAllText(path, content);
    }

    public static Dictionary<string, string> Load(string serverDir)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var path = GetPropertiesPath(serverDir);
        if (!File.Exists(path))
            return dict;

        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith('!'))
                continue;

            int eq = line.IndexOf('=');
            if (eq <= 0) continue;

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            dict[key] = value;
        }

        return dict;
    }

    public static string LoadRaw(string serverDir)
    {
        var path = GetPropertiesPath(serverDir);
        return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
    }

    public static void SaveRaw(string serverDir, string content)
    {
        Directory.CreateDirectory(serverDir);
        File.WriteAllText(GetPropertiesPath(serverDir), content);
    }

    public static void Save(string serverDir, IDictionary<string, string> updates)
    {
        Directory.CreateDirectory(serverDir);
        var path = GetPropertiesPath(serverDir);

        var writtenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var outputLines = new List<string>();

        if (File.Exists(path))
        {
            foreach (var rawLine in File.ReadAllLines(path))
            {
                var trimmed = rawLine.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#') || trimmed.StartsWith('!'))
                {
                    outputLines.Add(rawLine);
                    continue;
                }

                int eq = trimmed.IndexOf('=');
                if (eq <= 0)
                {
                    outputLines.Add(rawLine);
                    continue;
                }

                var key = trimmed[..eq].Trim();
                if (updates.TryGetValue(key, out var newVal))
                {
                    outputLines.Add($"{key}={newVal}");
                    writtenKeys.Add(key);
                }
                else
                {
                    outputLines.Add(rawLine);
                }
            }
        }
        else
        {
            outputLines.Add("#Minecraft server properties");
            outputLines.Add($"#{DateTime.UtcNow:ddd MMM dd HH:mm:ss 'UTC' yyyy}");
        }

        foreach (var kv in updates)
        {
            if (!writtenKeys.Contains(kv.Key))
            {
                outputLines.Add($"{kv.Key}={kv.Value}");
            }
        }

        File.WriteAllLines(path, outputLines);
    }
}
