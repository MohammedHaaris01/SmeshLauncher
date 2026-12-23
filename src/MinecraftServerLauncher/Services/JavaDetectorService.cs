using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public record JarMetadata(string MinecraftVersion, int? RequiredJavaVersion, ServerSoftware Software);

public class JavaDetectorService
{
    public async Task<List<JavaInstallation>> DetectInstallationsAsync()
    {
        return await Task.Run(() =>
        {
            var foundPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. JAVA_HOME
            var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrWhiteSpace(javaHome))
                TryAddJavaExe(Path.Combine(javaHome, "bin", "java.exe"), foundPaths);

            // 2. PATH
            var pathVar = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                TryAddJavaExe(Path.Combine(dir.Trim(), "java.exe"), foundPaths);
            }

            // 3. Common Windows JDK/JRE locations (including SmeshLauncher managed JDKs)
            string[] searchRoots =
            [
                JavaInstallerService.ManagedJavaRoot,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Eclipse Adoptium"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Zulu"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BellSoft"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Amazon Corretto"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Java"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop", "apps"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "runtime"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", "Microsoft.4297127D64EC6_8wekyb3d8bbwe", "LocalCache", "Local", "runtime")
            ];

            foreach (var root in searchRoots)
            {
                if (!Directory.Exists(root))
                    continue;

                try
                {
                    foreach (var exe in SafeEnumerateJavaExes(root, maxDepth: 4))
                    {
                        TryAddJavaExe(exe, foundPaths);
                    }
                }
                catch
                {
                    // ignore inaccessible directories
                }
            }

            var results = new List<JavaInstallation>();
            foreach (var exe in foundPaths)
            {
                var info = InspectJavaExecutable(exe);
                if (info != null)
                    results.Add(info);
            }

            // Deduplicate identical real paths & sort newest major version first
            return results
                .GroupBy(j => j.ExecutablePath, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderByDescending(j => j.MajorVersion)
                .ThenBy(j => j.ExecutablePath)
                .ToList();
        });
    }

    public JavaInstallation? InspectJavaExecutable(string exePath)
    {
        if (!File.Exists(exePath))
            return null;

        // Fast path: read the `release` file in parent JDK/JRE folder
        try
        {
            var binDir = Path.GetDirectoryName(exePath);
            var homeDir = binDir != null ? Path.GetDirectoryName(binDir) : null;
            var releaseFile = homeDir != null ? Path.Combine(homeDir, "release") : null;
            if (releaseFile != null && File.Exists(releaseFile))
            {
                var lines = File.ReadAllLines(releaseFile);
                string version = "";
                string vendor = "";
                string arch = "x64";

                foreach (var line in lines)
                {
                    if (line.StartsWith("JAVA_VERSION="))
                        version = line["JAVA_VERSION=".Length..].Trim().Trim('"');
                    else if (line.StartsWith("IMPLEMENTOR="))
                        vendor = line["IMPLEMENTOR=".Length..].Trim().Trim('"');
                    else if (line.StartsWith("OS_ARCH="))
                        arch = line["OS_ARCH=".Length..].Trim().Trim('"');
                }

                if (!string.IsNullOrWhiteSpace(version))
                {
                    return new JavaInstallation
                    {
                        ExecutablePath = Path.GetFullPath(exePath),
                        VersionString = version,
                        MajorVersion = ParseMajorVersion(version),
                        Vendor = string.IsNullOrWhiteSpace(vendor) ? InferVendor(exePath) : vendor,
                        Architecture = arch
                    };
                }
            }
        }
        catch
        {
            // fall through to process inspection
        }

        // Fallback: run `java -version`
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "-version",
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc == null)
                return null;

            var output = proc.StandardError.ReadToEnd() + "\n" + proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(4000))
            {
                try { proc.Kill(); } catch { }
                return null;
            }

            var match = Regex.Match(output, "version \"([^\"]+)\"");
            var version = match.Success ? match.Groups[1].Value : "Unknown";
            return new JavaInstallation
            {
                ExecutablePath = Path.GetFullPath(exePath),
                VersionString = version,
                MajorVersion = ParseMajorVersion(version),
                Vendor = InferVendor(exePath)
            };
        }
        catch
        {
            return null;
        }
    }

    public JavaInstallation? SelectBestJava(IReadOnlyList<JavaInstallation> available, int? requiredMajor)
    {
        if (available.Count == 0)
            return null;

        if (requiredMajor.HasValue)
        {
            var exact = available.FirstOrDefault(j => j.MajorVersion == requiredMajor.Value);
            if (exact != null) return exact;

            var compatible = available
                .Where(j => j.MajorVersion > requiredMajor.Value)
                .OrderBy(j => j.MajorVersion)
                .FirstOrDefault();
            if (compatible != null) return compatible;
        }

        return available.OrderByDescending(j => j.MajorVersion).First();
    }

    public static JarMetadata InspectServerJar(string jarPath)
    {
        var fileName = Path.GetFileName(jarPath);
        var software = InferSoftwareFromFileName(fileName);
        var mcVersion = "Unknown";
        int? javaVersion = null;

        if (!File.Exists(jarPath))
            return new JarMetadata(mcVersion, javaVersion, software);

        try
        {
            using var zip = ZipFile.OpenRead(jarPath);

            var versionEntry = zip.GetEntry("version.json");
            if (versionEntry != null)
            {
                using var reader = new StreamReader(versionEntry.Open());
                using var doc = JsonDocument.Parse(reader.ReadToEnd());
                var root = doc.RootElement;

                if (root.TryGetProperty("id", out var idProp))
                    mcVersion = idProp.GetString() ?? mcVersion;

                if (root.TryGetProperty("java_version", out var jvProp) && jvProp.TryGetInt32(out var jv))
                    javaVersion = jv;
            }

            if (software == ServerSoftware.Custom)
            {
                var manifest = zip.GetEntry("META-INF/MANIFEST.MF");
                if (manifest != null)
                {
                    using var mr = new StreamReader(manifest.Open());
                    var text = mr.ReadToEnd();
                    if (text.Contains("io.papermc", StringComparison.OrdinalIgnoreCase))
                        software = ServerSoftware.Paper;
                    else if (text.Contains("net.fabricmc", StringComparison.OrdinalIgnoreCase))
                        software = ServerSoftware.Fabric;
                    else if (text.Contains("net.minecraft.bundler", StringComparison.OrdinalIgnoreCase))
                        software = ServerSoftware.Vanilla;
                }
            }

            if (mcVersion == "Unknown")
            {
                var match = Regex.Match(fileName, @"(\d+\.\d+(?:\.\d+)?)");
                if (match.Success)
                    mcVersion = match.Groups[1].Value;
            }
        }
        catch
        {
            // ignore corrupt/unreadable zip
        }

        return new JarMetadata(mcVersion, javaVersion, software);
    }

    private static ServerSoftware InferSoftwareFromFileName(string fileName)
    {
        var lower = fileName.ToLowerInvariant();
        if (lower.Contains("paper") || lower.Contains("purpur")) return ServerSoftware.Paper;
        if (lower.Contains("fabric")) return ServerSoftware.Fabric;
        if (lower.Contains("vanilla") || lower.Contains("minecraft_server")) return ServerSoftware.Vanilla;
        return ServerSoftware.Custom;
    }

    private static string InferVendor(string path)
    {
        var lower = path.ToLowerInvariant();
        if (lower.Contains("adoptium") || lower.Contains("temurin")) return "Eclipse Temurin";
        if (lower.Contains("microsoft")) return "Microsoft";
        if (lower.Contains("zulu")) return "Azul Zulu";
        if (lower.Contains("corretto")) return "Amazon Corretto";
        if (lower.Contains("bellsoft")) return "BellSoft Liberica";
        if (lower.Contains("oracle") || lower.Contains("\\java\\jre") || lower.Contains("\\java\\jdk")) return "Oracle";
        return "Java";
    }

    public static int ParseMajorVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version)) return 0;
        var clean = version.Trim();
        if (clean.StartsWith("1."))
        {
            var parts = clean.Split('.');
            return parts.Length > 1 && int.TryParse(parts[1], out var oldMajor) ? oldMajor : 0;
        }
        var m = Regex.Match(clean, @"^(\d+)");
        return m.Success && int.TryParse(m.Groups[1].Value, out var major) ? major : 0;
    }

    private static void TryAddJavaExe(string path, HashSet<string> set)
    {
        try
        {
            if (File.Exists(path))
                set.Add(Path.GetFullPath(path));
        }
        catch
        {
            // ignore invalid path chars
        }
    }

    private static IEnumerable<string> SafeEnumerateJavaExes(string root, int maxDepth)
    {
        if (maxDepth < 0 || !Directory.Exists(root))
            yield break;

        string? direct = null;
        try
        {
            var candidate = Path.Combine(root, "bin", "java.exe");
            if (File.Exists(candidate))
                direct = candidate;
        }
        catch { }

        if (direct != null)
            yield return direct;

        IEnumerable<string> subDirs;
        try
        {
            subDirs = Directory.EnumerateDirectories(root);
        }
        catch
        {
            yield break;
        }

        foreach (var sub in subDirs)
        {
            foreach (var nested in SafeEnumerateJavaExes(sub, maxDepth - 1))
                yield return nested;
        }
    }
}
