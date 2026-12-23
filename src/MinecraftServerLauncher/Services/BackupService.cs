using System.IO;
using System.IO.Compression;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public class BackupService
{
    private static readonly string[] ConfigFilesToInclude =
    [
        "server.properties",
        "ops.json",
        "whitelist.json",
        "banned-players.json",
        "banned-ips.json",
        "bukkit.yml",
        "spigot.yml",
        "paper-global.yml"
    ];

    public static List<WorldFolderInfo> GetWorldFolders(string serverDir)
    {
        var worlds = new List<WorldFolderInfo>();
        if (!Directory.Exists(serverDir))
            return worlds;

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(serverDir))
            {
                if (File.Exists(Path.Combine(dir, "level.dat")) ||
                    Directory.Exists(Path.Combine(dir, "region")) ||
                    Directory.Exists(Path.Combine(dir, "DIM-1")) ||
                    Directory.Exists(Path.Combine(dir, "DIM1")))
                {
                    worlds.Add(new WorldFolderInfo
                    {
                        Name = Path.GetFileName(dir),
                        FullPath = dir,
                        SizeBytes = GetDirectorySize(dir)
                    });
                }
            }
        }
        catch
        {
            // ignore inaccessible folders
        }

        return worlds.OrderBy(w => w.Name).ToList();
    }

    public static List<BackupInfo> ListBackups(ServerProfile profile)
    {
        var backupDir = profile.BackupDirectory;
        if (!Directory.Exists(backupDir))
            return [];

        try
        {
            return Directory.EnumerateFiles(backupDir, "*.zip")
                .Select(f => new FileInfo(f))
                .OrderByDescending(fi => fi.CreationTimeUtc)
                .Select(fi => new BackupInfo
                {
                    FilePath = fi.FullName,
                    FileName = fi.Name,
                    SizeBytes = fi.Length,
                    CreatedAt = fi.CreationTime
                })
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public static async Task<BackupInfo> CreateBackupAsync(
        ServerProfile profile,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var serverDir = profile.ServerDirectory;
            if (!Directory.Exists(serverDir))
                throw new DirectoryNotFoundException($"Server directory not found: {serverDir}");

            var backupDir = profile.BackupDirectory;
            Directory.CreateDirectory(backupDir);

            var safeName = string.Join("_", profile.Name.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "server";
            var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            var zipName = $"{safeName}_{timestamp}.zip";
            var zipPath = Path.Combine(backupDir, zipName);

            progress?.Report($"Creating backup {zipName}...");

            var worlds = GetWorldFolders(serverDir);
            using (var zipStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                foreach (var world in worlds)
                {
                    ct.ThrowIfCancellationRequested();
                    progress?.Report($"Backing up world '{world.Name}'...");
                    AddDirectoryToArchive(archive, world.FullPath, world.Name, ct);
                }

                foreach (var cfg in ConfigFilesToInclude)
                {
                    var full = Path.Combine(serverDir, cfg);
                    if (File.Exists(full))
                    {
                        AddFileSafe(archive, full, cfg);
                    }
                }
            }

            // Prune old backups if configured
            if (profile.MaxBackupsToKeep > 0)
            {
                var all = ListBackups(profile);
                foreach (var old in all.Skip(profile.MaxBackupsToKeep))
                {
                    try { File.Delete(old.FilePath); } catch { }
                }
            }

            var fi = new FileInfo(zipPath);
            progress?.Report($"Backup complete: {zipName}");
            return new BackupInfo
            {
                FilePath = fi.FullName,
                FileName = fi.Name,
                SizeBytes = fi.Length,
                CreatedAt = fi.CreationTime
            };
        }, ct);
    }

    public static async Task RestoreBackupAsync(ServerProfile profile, BackupInfo backup)
    {
        await Task.Run(() =>
        {
            if (!File.Exists(backup.FilePath))
                throw new FileNotFoundException("Backup file not found.", backup.FilePath);

            var serverDir = profile.ServerDirectory;
            Directory.CreateDirectory(serverDir);

            using var archive = ZipFile.OpenRead(backup.FilePath);

            // Identify top-level world folders inside the backup and clear them cleanly first
            var topFolders = archive.Entries
                .Select(e => e.FullName.Replace('\\', '/').Split('/')[0])
                .Where(s => !string.IsNullOrEmpty(s) && !s.Contains('.'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var folder in topFolders)
            {
                var target = Path.Combine(serverDir, folder);
                if (Directory.Exists(target))
                {
                    Directory.Delete(target, recursive: true);
                }
            }

            ZipFile.ExtractToDirectory(backup.FilePath, serverDir, overwriteFiles: true);
        });
    }

    public static void DeleteBackup(BackupInfo backup)
    {
        if (File.Exists(backup.FilePath))
            File.Delete(backup.FilePath);
    }

    private static void AddDirectoryToArchive(ZipArchive archive, string sourceDir, string entryPrefix, CancellationToken ct)
    {
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();
            if (file.EndsWith("session.lock", StringComparison.OrdinalIgnoreCase))
                continue;

            var rel = Path.GetRelativePath(sourceDir, file).Replace('\\', '/');
            AddFileSafe(archive, file, $"{entryPrefix}/{rel}");
        }
    }

    private static void AddFileSafe(ZipArchive archive, string filePath, string entryName)
    {
        try
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Fastest);
            using var entryStream = entry.Open();
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            fs.CopyTo(entryStream);
        }
        catch
        {
            // Skip locked transient files (e.g., active region locks)
        }
    }

    public static long GetDirectorySize(string path)
    {
        long total = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(file).Length; } catch { }
            }
        }
        catch { }
        return total;
    }
}
