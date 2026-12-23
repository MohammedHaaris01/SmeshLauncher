using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace MinecraftServerLauncher.Services;

public class JavaInstallerService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SmeshLauncher/1.1");
        return client;
    }

    public static string ManagedJavaRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SmeshLauncher", "java");

    public async Task<string> InstallTemurinAsync(
        int majorVersion,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(ManagedJavaRoot);
        var tempZip = Path.Combine(Path.GetTempPath(), $"temurin-{majorVersion}-{Guid.NewGuid():N}.zip");
        var targetDir = Path.Combine(ManagedJavaRoot, $"jdk-{majorVersion}");

        try
        {
            var url = $"https://api.adoptium.net/v3/binary/latest/{majorVersion}/ga/windows/x64/jdk/hotspot/normal/eclipse";
            progress?.Report(new DownloadProgress(5, $"Connecting to Eclipse Adoptium for Java {majorVersion}..."));

            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();

            var totalBytes = resp.Content.Headers.ContentLength ?? -1;
            await using (var contentStream = await resp.Content.ReadAsStreamAsync(ct))
            await using (var fs = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                long totalRead = 0;
                int read;
                while ((read = await contentStream.ReadAsync(buffer, ct)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, read), ct);
                    totalRead += read;
                    if (totalBytes > 0)
                    {
                        double pct = 5 + (totalRead / (double)totalBytes) * 70;
                        double mb = totalRead / (1024.0 * 1024.0);
                        double totalMb = totalBytes / (1024.0 * 1024.0);
                        progress?.Report(new DownloadProgress(pct, $"Downloading Java {majorVersion} ({mb:0.0} / {totalMb:0.0} MB)..."));
                    }
                }
            }

            progress?.Report(new DownloadProgress(80, $"Extracting Java {majorVersion}..."));
            if (Directory.Exists(targetDir))
                Directory.Delete(targetDir, recursive: true);
            Directory.CreateDirectory(targetDir);

            await Task.Run(() => ZipFile.ExtractToDirectory(tempZip, targetDir, overwriteFiles: true), ct);

            var javaExe = Directory.EnumerateFiles(targetDir, "java.exe", SearchOption.AllDirectories)
                .FirstOrDefault(p => p.EndsWith(Path.Combine("bin", "java.exe"), StringComparison.OrdinalIgnoreCase))
                ?? throw new FileNotFoundException($"Could not locate bin\\java.exe inside extracted Java {majorVersion}.");

            progress?.Report(new DownloadProgress(100, $"Java {majorVersion} installed!"));
            return javaExe;
        }
        finally
        {
            try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
        }
    }
}
