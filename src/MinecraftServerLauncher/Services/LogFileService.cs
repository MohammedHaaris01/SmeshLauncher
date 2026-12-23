using System.IO;
using System.IO.Compression;
using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public class LogFileService
{
    public static List<string> ListLogFiles(string serverDir)
    {
        var logsDir = Path.Combine(serverDir, "logs");
        if (!Directory.Exists(logsDir))
            return [];

        try
        {
            return Directory.EnumerateFiles(logsDir)
                .Where(f => f.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".log.gz", StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileName)
                .Where(n => !string.IsNullOrEmpty(n))
                .OrderByDescending(n => n!.Equals("latest.log", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(n => n)
                .Cast<string>()
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public static List<LogDisplayLine> ReadLogFile(string serverDir, string fileName, string? searchFilter = null)
    {
        var fullPath = Path.Combine(serverDir, "logs", fileName);
        if (!File.Exists(fullPath))
            return [];

        var result = new List<LogDisplayLine>();
        try
        {
            using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using Stream stream = fullPath.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
                ? new GZipStream(fs, CompressionMode.Decompress)
                : fs;
            using var reader = new StreamReader(stream);

            string? line;
            int lineNum = 0;
            bool hasFilter = !string.IsNullOrWhiteSpace(searchFilter);

            while ((line = reader.ReadLine()) != null)
            {
                lineNum++;
                if (hasFilter && !line.Contains(searchFilter!, StringComparison.OrdinalIgnoreCase))
                    continue;

                result.Add(new LogDisplayLine
                {
                    LineNumber = lineNum,
                    Text = line,
                    Level = DetectLevel(line)
                });
            }
        }
        catch (Exception ex)
        {
            result.Add(new LogDisplayLine
            {
                LineNumber = 1,
                Text = $"Could not read log file: {ex.Message}",
                Level = ConsoleLineLevel.Error
            });
        }

        return result;
    }

    private static ConsoleLineLevel DetectLevel(string line)
    {
        if (line.Contains("/ERROR]", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("FATAL", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Exception:", StringComparison.OrdinalIgnoreCase))
            return ConsoleLineLevel.Error;

        if (line.Contains("/WARN]", StringComparison.OrdinalIgnoreCase))
            return ConsoleLineLevel.Warn;

        if (line.Contains("Done (", StringComparison.OrdinalIgnoreCase))
            return ConsoleLineLevel.Success;

        return ConsoleLineLevel.Info;
    }
}
