using System.Windows;
using System.Windows.Media;

namespace MinecraftServerLauncher.Services;

public record AppTheme(
    string Id,
    string DisplayName,
    string BgBase,
    string BgTopBar,
    string BgCard,
    string BgCardHover,
    string BgInput,
    string Border,
    string TextPrimary,
    string TextSecondary,
    string TextMuted,
    string AccentGreen,
    string AccentFg,
    string AccentAmber,
    string AccentRed,
    string DangerFg,
    string AccentBlue,
    string ConsoleBg)
{
    public Brush SwatchBrush
    {
        get
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(AccentGreen));
            b.Freeze();
            return b;
        }
    }

    public override string ToString() => DisplayName;
}

public static class ThemeService
{
    public static IReadOnlyList<AppTheme> Themes { get; } =
    [
        new(
            "EmeraldDark", "Emerald Dark",
            BgBase: "#0E1116", BgTopBar: "#131720", BgCard: "#181D27", BgCardHover: "#222938",
            BgInput: "#0F131A", Border: "#2D3648",
            TextPrimary: "#F1F5F9", TextSecondary: "#CBD5E1", TextMuted: "#94A3B8",
            AccentGreen: "#22C55E", AccentFg: "#062110", AccentAmber: "#F59E0B",
            AccentRed: "#EF4444", DangerFg: "#FFFFFF", AccentBlue: "#3B82F6", ConsoleBg: "#0A0C10"),

        new(
            "Everforest", "Everforest",
            BgBase: "#272E33", BgTopBar: "#21272B", BgCard: "#2E383C", BgCardHover: "#394448",
            BgInput: "#1E2326", Border: "#4A555B",
            TextPrimary: "#E6DEC8", TextSecondary: "#C5CCBE", TextMuted: "#9DA9A0",
            AccentGreen: "#A7C080", AccentFg: "#1B2118", AccentAmber: "#DBBC7F",
            AccentRed: "#E67E80", DangerFg: "#1E1415", AccentBlue: "#7FBBB3", ConsoleBg: "#1E2326"),

        new(
            "Nord", "Nord",
            BgBase: "#2E3440", BgTopBar: "#262B35", BgCard: "#3B4252", BgCardHover: "#464F62",
            BgInput: "#242933", Border: "#535E73",
            TextPrimary: "#F2F5F9", TextSecondary: "#D8DEE9", TextMuted: "#A8B5C8",
            AccentGreen: "#88C0D0", AccentFg: "#172026", AccentAmber: "#EBCB8B",
            AccentRed: "#D06F79", DangerFg: "#FFFFFF", AccentBlue: "#81A1C1", ConsoleBg: "#242933"),

        new(
            "Dracula", "Dracula",
            BgBase: "#282A36", BgTopBar: "#21222C", BgCard: "#303344", BgCardHover: "#3D4157",
            BgInput: "#1E1F29", Border: "#4E526A",
            TextPrimary: "#F8F8F2", TextSecondary: "#D6D9EC", TextMuted: "#A6B0D6",
            AccentGreen: "#BD93F9", AccentFg: "#191A21", AccentAmber: "#F1FA8C",
            AccentRed: "#FF5555", DangerFg: "#FFFFFF", AccentBlue: "#8BE9FD", ConsoleBg: "#1B1C25"),

        new(
            "Catppuccin", "Catppuccin",
            BgBase: "#1E1E2E", BgTopBar: "#181825", BgCard: "#262639", BgCardHover: "#32334A",
            BgInput: "#161622", Border: "#45475A",
            TextPrimary: "#E2E8FC", TextSecondary: "#C6CEEB", TextMuted: "#9BA3BE",
            AccentGreen: "#CBA6F7", AccentFg: "#11111B", AccentAmber: "#F9E2AF",
            AccentRed: "#F38BA8", DangerFg: "#1B1115", AccentBlue: "#89B4FA", ConsoleBg: "#11111B")
    ];

    public static AppTheme GetById(string? id) =>
        Themes.FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? Themes[0];

    public static void ApplyTheme(string? themeId)
    {
        var theme = GetById(themeId);
        var res = Application.Current?.Resources;
        if (res == null) return;

        SetBrush(res, "BgBase", theme.BgBase);
        SetBrush(res, "BgTopBar", theme.BgTopBar);
        SetBrush(res, "BgSidebar", theme.BgTopBar);
        SetBrush(res, "BgCard", theme.BgCard);
        SetBrush(res, "BgCardHover", theme.BgCardHover);
        SetBrush(res, "BgInput", theme.BgInput);
        SetBrush(res, "BorderBrushSubtle", theme.Border);
        SetBrush(res, "TextPrimary", theme.TextPrimary);
        SetBrush(res, "TextSecondary", theme.TextSecondary);
        SetBrush(res, "TextMuted", theme.TextMuted);
        SetBrush(res, "AccentGreen", theme.AccentGreen);
        SetBrush(res, "AccentFg", theme.AccentFg);
        SetBrush(res, "AccentAmber", theme.AccentAmber);
        SetBrush(res, "AccentRed", theme.AccentRed);
        SetBrush(res, "DangerFg", theme.DangerFg);
        SetBrush(res, "AccentBlue", theme.AccentBlue);
        SetBrush(res, "ConsoleBg", theme.ConsoleBg);
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
