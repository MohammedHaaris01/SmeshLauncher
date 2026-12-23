using MinecraftServerLauncher.Models;

namespace MinecraftServerLauncher.Services;

public static class AikarFlagsPreset
{
    public static string[] GetFlags(int maxMemoryMb)
    {
        bool largeHeap = maxMemoryMb >= 12288;

        return
        [
            "-XX:+UseG1GC",
            "-XX:+ParallelRefProcEnabled",
            "-XX:MaxGCPauseMillis=200",
            "-XX:+UnlockExperimentalVMOptions",
            "-XX:+DisableExplicitGC",
            "-XX:+AlwaysPreTouch",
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
        ];
    }

    public static string BuildLaunchArguments(ServerProfile profile)
    {
        var args = new List<string>
        {
            $"-Xms{profile.MinMemoryMb}M",
            $"-Xmx{profile.MaxMemoryMb}M"
        };

        if (profile.UseAikarFlags)
        {
            args.AddRange(GetFlags(profile.MaxMemoryMb));
        }

        if (!string.IsNullOrWhiteSpace(profile.ExtraJvmArgs))
        {
            args.Add(profile.ExtraJvmArgs.Trim());
        }

        args.Add("-jar");
        args.Add($"\"{profile.JarFileName}\"");

        if (profile.NoGui)
        {
            args.Add("nogui");
        }

        return string.Join(" ", args);
    }
}
