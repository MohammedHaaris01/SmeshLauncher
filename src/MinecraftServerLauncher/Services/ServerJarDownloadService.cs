using System.IO;
using System.Net.Http;
using System.Text.Json;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public record DownloadProgress(double Percent, string StatusText);

public class ServerJarDownloadService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SmeshLauncher/1.2.0 (https://github.com/MohammedHaaris01/SmeshLauncher)");
        return client;
    }

    public async Task<List<string>> GetVersionsAsync(ServerSoftware software, CancellationToken ct = default)
    {
        return software switch
        {
            ServerSoftware.Paper => await GetPaperVersionsAsync(ct),
            ServerSoftware.Vanilla => await GetVanillaVersionsAsync(ct),
            ServerSoftware.Fabric => await GetFabricVersionsAsync(ct),
            _ => []
        };
    }

    public async Task<string> DownloadServerJarAsync(
        ServerSoftware software,
        string mcVersion,
        string destinationDirectory,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(destinationDirectory);

        return software switch
        {
            ServerSoftware.Paper => await DownloadPaperAsync(mcVersion, destinationDirectory, progress, ct),
            ServerSoftware.Vanilla => await DownloadVanillaAsync(mcVersion, destinationDirectory, progress, ct),
            ServerSoftware.Fabric => await DownloadFabricAsync(mcVersion, destinationDirectory, progress, ct),
            _ => throw new NotSupportedException($"Unsupported software: {software}")
        };
    }

    private static async Task<List<string>> GetPaperVersionsAsync(CancellationToken ct)
    {
        // PaperMC Fill v3 API (v2 was sunset with HTTP 410 Gone)
        using var resp = await Http.GetAsync("https://fill.papermc.io/v3/projects/paper", ct);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));

        var versions = new List<string>();
        var versionsProp = doc.RootElement.GetProperty("versions");

        if (versionsProp.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in versionsProp.EnumerateObject())
            {
                if (group.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var v in group.Value.EnumerateArray())
                    {
                        var str = v.GetString();
                        if (!string.IsNullOrWhiteSpace(str) && !versions.Contains(str))
                            versions.Add(str);
                    }
                }
            }
        }
        else if (versionsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var v in versionsProp.EnumerateArray().Reverse())
            {
                var str = v.GetString();
                if (!string.IsNullOrWhiteSpace(str))
                    versions.Add(str);
            }
        }

        return versions;
    }

    private static async Task<string> DownloadPaperAsync(
        string mcVersion,
        string destDir,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct)
    {
        progress?.Report(new DownloadProgress(5, $"Finding latest Paper build for {mcVersion}..."));

        var urlBuilds = $"https://fill.papermc.io/v3/projects/paper/versions/{Uri.EscapeDataString(mcVersion)}/builds";
        using var buildsResp = await Http.GetAsync(urlBuilds, ct);
        buildsResp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await buildsResp.Content.ReadAsStringAsync(ct));

        var builds = doc.RootElement.EnumerateArray().ToList();
        if (builds.Count == 0)
            throw new InvalidOperationException($"No Paper builds found for Minecraft {mcVersion}.");

        // Prefer latest STABLE build, fallback to newest build
        var chosen = builds.FirstOrDefault(b =>
            b.TryGetProperty("channel", out var ch) &&
            string.Equals(ch.GetString(), "STABLE", StringComparison.OrdinalIgnoreCase));

        if (chosen.ValueKind == JsonValueKind.Undefined)
            chosen = builds[0];

        var downloadObj = chosen.GetProperty("downloads").GetProperty("server:default");
        var downloadUrl = downloadObj.GetProperty("url").GetString()
                          ?? throw new InvalidOperationException("Paper download URL missing.");
        var fileName = downloadObj.GetProperty("name").GetString()
                       ?? $"paper-{mcVersion}.jar";

        var destPath = Path.Combine(destDir, fileName);
        await DownloadFileAsync(downloadUrl, destPath, progress, $"Downloading {fileName}...", ct);
        return destPath;
    }

    private static async Task<List<string>> GetVanillaVersionsAsync(CancellationToken ct)
    {
        using var resp = await Http.GetAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json", ct);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));

        return doc.RootElement
            .GetProperty("versions")
            .EnumerateArray()
            .Where(v => v.TryGetProperty("type", out var t) && t.GetString() == "release")
            .Select(v => v.GetProperty("id").GetString() ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    private static async Task<string> DownloadVanillaAsync(
        string mcVersion,
        string destDir,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct)
    {
        progress?.Report(new DownloadProgress(5, $"Resolving Vanilla {mcVersion} metadata..."));

        using var manifestResp = await Http.GetAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json", ct);
        manifestResp.EnsureSuccessStatusCode();
        using var manifestDoc = JsonDocument.Parse(await manifestResp.Content.ReadAsStringAsync(ct));

        var versionEntry = manifestDoc.RootElement
            .GetProperty("versions")
            .EnumerateArray()
            .FirstOrDefault(v => v.GetProperty("id").GetString() == mcVersion);

        if (versionEntry.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"Vanilla version {mcVersion} not found.");

        var versionUrl = versionEntry.GetProperty("url").GetString()
                         ?? throw new InvalidOperationException("Version metadata URL missing.");

        using var verResp = await Http.GetAsync(versionUrl, ct);
        verResp.EnsureSuccessStatusCode();
        using var verDoc = JsonDocument.Parse(await verResp.Content.ReadAsStringAsync(ct));

        var serverUrl = verDoc.RootElement
            .GetProperty("downloads")
            .GetProperty("server")
            .GetProperty("url")
            .GetString()
            ?? throw new InvalidOperationException("Server jar download URL missing for this version.");

        var fileName = $"vanilla-{mcVersion}.jar";
        var destPath = Path.Combine(destDir, fileName);
        await DownloadFileAsync(serverUrl, destPath, progress, $"Downloading {fileName}...", ct);
        return destPath;
    }

    private static async Task<List<string>> GetFabricVersionsAsync(CancellationToken ct)
    {
        using var resp = await Http.GetAsync("https://meta.fabricmc.net/v2/versions/game", ct);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));

        return doc.RootElement
            .EnumerateArray()
            .Where(v => v.TryGetProperty("stable", out var s) && s.GetBoolean())
            .Select(v => v.GetProperty("version").GetString() ?? "")
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    private static async Task<string> DownloadFabricAsync(
        string mcVersion,
        string destDir,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct)
    {
        progress?.Report(new DownloadProgress(5, $"Finding latest Fabric loader for {mcVersion}..."));

        using var loaderResp = await Http.GetAsync($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(mcVersion)}", ct);
        loaderResp.EnsureSuccessStatusCode();
        using var loaderDoc = JsonDocument.Parse(await loaderResp.Content.ReadAsStringAsync(ct));
        var firstLoader = loaderDoc.RootElement.EnumerateArray().FirstOrDefault();
        if (firstLoader.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"No Fabric loader found for {mcVersion}.");
        var loaderVer = firstLoader.GetProperty("loader").GetProperty("version").GetString()
                        ?? throw new InvalidOperationException("Fabric loader version missing.");

        using var instResp = await Http.GetAsync("https://meta.fabricmc.net/v2/versions/installer", ct);
        instResp.EnsureSuccessStatusCode();
        using var instDoc = JsonDocument.Parse(await instResp.Content.ReadAsStringAsync(ct));
        var installerVer = instDoc.RootElement.EnumerateArray()
            .FirstOrDefault(e => e.TryGetProperty("stable", out var s) && s.GetBoolean())
            .GetProperty("version").GetString()
            ?? throw new InvalidOperationException("Fabric installer version missing.");

        var fileName = $"fabric-server-{mcVersion}-{loaderVer}.jar";
        var url = $"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(mcVersion)}/{Uri.EscapeDataString(loaderVer)}/{Uri.EscapeDataString(installerVer)}/server/jar";
        var destPath = Path.Combine(destDir, fileName);

        await DownloadFileAsync(url, destPath, progress, $"Downloading {fileName}...", ct);
        return destPath;
    }

    private static async Task DownloadFileAsync(
        string url,
        string destPath,
        IProgress<DownloadProgress>? progress,
        string label,
        CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        var totalBytes = resp.Content.Headers.ContentLength ?? -1;
        await using var contentStream = await resp.Content.ReadAsStreamAsync(ct);
        await using var fileStream = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

        var buffer = new byte[81920];
        long totalRead = 0;
        int read;
        while ((read = await contentStream.ReadAsync(buffer, ct)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, read), ct);
            totalRead += read;
            if (totalBytes > 0)
            {
                double pct = 10 + (totalRead / (double)totalBytes) * 88;
                double mbRead = totalRead / (1024.0 * 1024.0);
                double mbTotal = totalBytes / (1024.0 * 1024.0);
                progress?.Report(new DownloadProgress(pct, $"{label} ({mbRead:0.0} / {mbTotal:0.0} MB)"));
            }
            else
            {
                double mbRead = totalRead / (1024.0 * 1024.0);
                progress?.Report(new DownloadProgress(50, $"{label} ({mbRead:0.0} MB)"));
            }
        }

        progress?.Report(new DownloadProgress(100, "Download complete!"));
    }
}
