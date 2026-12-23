using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public static class AikarFlagsPreset
{
    public static string[] GetAikarFlags(int minMemoryMb, int maxMemoryMb)
    {
        bool largeHeap = maxMemoryMb >= 12288;
        var flags = new List<string>
        {
            "-XX:+UseG1GC",
            "-XX:+ParallelRefProcEnabled",
            "-XX:MaxGCPauseMillis=200",
            "-XX:+UnlockExperimentalVMOptions",
            "-XX:+DisableExplicitGC"
        };

        // Only lock memory up front when min == max to avoid unnecessary startup stalls
        if (minMemoryMb == maxMemoryMb)
            flags.Add("-XX:+AlwaysPreTouch");

        flags.AddRange([
            largeHeap ? "-XX:G1NewSizePercent=40" : "-XX:G1NewSizePercent=30",
            largeHeap ? "-XX:G1MaxNewSizePercent=50" : "-XX:G1MaxNewSizePercent=40",
            largeHeap ? "-XX:G1HeapRegionSize=16M" : "-XX:G1HeapRegionSize=8M",
            largeHeap ? "-XX:G1ReservePercent=15" : "-XX:G1ReservePercent=20",
            "-XX:G1HeapWastePercent=5",
            "-XX:G1MixedGCCountTarget=4",
            largeHeap ? "-XX:InitiatingHeapOccupancyPercent=20" : "-XX:InitiatingHeapOccupancyPercent=15",
            "-XX:G1MixedGCLiveThresholdPercent=90",
            "-XX:G1RSetUpdatingPauseTimePercent=5",
            "-XX:SurvivorRatio=32",
            "-XX:+PerfDisableSharedMem",
            "-XX:MaxTenuringThreshold=1",
            "-Dusing.aikars.flags=https://mcflags.emc.gs",
            "-Daikars.new.flags=true"
        ]);

        return flags.ToArray();
    }

    public static string[] GetZgcFlags(int javaMajor)
    {
        var flags = new List<string>
        {
            "-XX:+UseZGC",
            "-XX:+DisableExplicitGC"
        };

        // Generational ZGC is default in Java 24+, explicit flag needed on 21-23
        if (javaMajor is >= 21 and < 24)
            flags.Add("-XX:+ZGenerational");

        return flags.ToArray();
    }

    public static string BuildLaunchArguments(ServerProfile profile, int detectedJavaMajor = 25)
    {
        var min = Math.Max(512, profile.MinMemoryMb);
        var max = Math.Max(min, profile.MaxMemoryMb);

        var args = new List<string>
        {
            $"-Xms{min}M",
            $"-Xmx{max}M"
        };

        var preset = profile.GcPreset;
        if (preset == GcPreset.Aikar || (preset == GcPreset.None && profile.UseAikarFlags))
            args.AddRange(GetAikarFlags(min, max));
        else if (preset == GcPreset.Zgc)
            args.AddRange(GetZgcFlags(detectedJavaMajor));

        if (!string.IsNullOrWhiteSpace(profile.ExtraJvmArgs))
            args.Add(profile.ExtraJvmArgs.Trim());

        args.Add("-jar");
        args.Add($"\"{profile.JarFileName}\"");

        if (profile.NoGui)
            args.Add("nogui");

        return string.Join(" ", args);
    }
}
