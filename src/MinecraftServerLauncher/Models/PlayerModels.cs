using System.Text.Json.Serialization;

namespace MinecraftServerLauncher.Models;

public class OpEntry
{
    [JsonPropertyName("uuid")]
    public string Uuid { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("level")]
    public int Level { get; set; } = 4;

    [JsonPropertyName("bypassesPlayerLimit")]
    public bool BypassesPlayerLimit { get; set; } = false;
}

public class WhitelistEntry
{
    [JsonPropertyName("uuid")]
    public string Uuid { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public class BannedPlayerEntry
{
    [JsonPropertyName("uuid")]
    public string Uuid { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("created")]
    public string Created { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss +0000");

    [JsonPropertyName("source")]
    public string Source { get; set; } = "Server Launcher";

    [JsonPropertyName("expires")]
    public string Expires { get; set; } = "forever";

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = "Banned by an operator.";
}
