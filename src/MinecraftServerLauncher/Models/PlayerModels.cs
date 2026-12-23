using System.Text.Json.Serialization;
using System.Windows.Media;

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
    public string Source { get; set; } = "SmeshLauncher";

    [JsonPropertyName("expires")]
    public string Expires { get; set; } = "forever";

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = "Banned by an operator.";
}

public class BannedIpEntry
{
    [JsonPropertyName("ip")]
    public string Ip { get; set; } = string.Empty;

    [JsonPropertyName("created")]
    public string Created { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss +0000");

    [JsonPropertyName("source")]
    public string Source { get; set; } = "SmeshLauncher";

    [JsonPropertyName("expires")]
    public string Expires { get; set; } = "forever";

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = "Banned by an operator.";
}

public class UserCacheEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("uuid")]
    public string Uuid { get; set; } = string.Empty;

    [JsonPropertyName("expiresOn")]
    public string ExpiresOn { get; set; } = string.Empty;
}

public class PlayerCardItem : ViewModels.ObservableObject
{
    private ImageSource? _avatar;
    private bool _isOnline;
    private bool _isOp;
    private bool _isWhitelisted;
    private bool _isBanned;

    public string Name { get; set; } = string.Empty;
    public string Uuid { get; set; } = string.Empty;
    public string LastSeen { get; set; } = string.Empty;
    public string Initial => string.IsNullOrWhiteSpace(Name) ? "?" : Name[..1].ToUpperInvariant();
    public string ShortUuid => Uuid.Length >= 8 ? Uuid[..8] : Uuid;

    public bool IsOnline { get => _isOnline; set { if (SetProperty(ref _isOnline, value)) { OnPropertyChanged(nameof(StatusLabel)); OnPropertyChanged(nameof(StatusBrush)); OnPropertyChanged(nameof(DetailsText)); } } }
    public bool IsOp { get => _isOp; set { if (SetProperty(ref _isOp, value)) OnPropertyChanged(nameof(BadgeText)); } }
    public bool IsWhitelisted { get => _isWhitelisted; set { if (SetProperty(ref _isWhitelisted, value)) OnPropertyChanged(nameof(BadgeText)); } }
    public bool IsBanned { get => _isBanned; set { if (SetProperty(ref _isBanned, value)) OnPropertyChanged(nameof(BadgeText)); } }

    public ImageSource? Avatar { get => _avatar; set => SetProperty(ref _avatar, value); }

    private static readonly SolidColorBrush OnlineBrush = CreateFrozen(34, 197, 94);
    private static readonly SolidColorBrush OfflineBrush = CreateFrozen(100, 116, 139);

    private static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public string StatusLabel => IsOnline ? "Online" : "Offline";
    public Brush StatusBrush => IsOnline ? OnlineBrush : OfflineBrush;

    public string DetailsText
    {
        get
        {
            var parts = new List<string> { StatusLabel };
            if (!string.IsNullOrWhiteSpace(LastSeen)) parts.Add($"Seen {LastSeen}");
            else if (!string.IsNullOrWhiteSpace(ShortUuid)) parts.Add(ShortUuid);
            return string.Join(" · ", parts);
        }
    }

    public string BadgeText
    {
        get
        {
            var tags = new List<string>();
            if (IsOp) tags.Add("OP");
            if (IsWhitelisted) tags.Add("WL");
            if (IsBanned) tags.Add("BANNED");
            return string.Join(" · ", tags);
        }
    }
}
