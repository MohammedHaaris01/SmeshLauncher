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
    string AccentBlue,
    string ConsoleBg);

public static class ThemeService
{
    public static IReadOnlyList<AppTheme> Themes { get; } =
    [
        new(
            "EmeraldDark", "Emerald Dark",
            BgBase: "#0E1116", BgTopBar: "#131720", BgCard: "#181D27", BgCardHover: "#202633",
            BgInput: "#0F131A", Border: "#283040",
            TextPrimary: "#F1F5F9", TextSecondary: "#94A3B8", TextMuted: "#64748B",
            AccentGreen: "#22C55E", AccentFg: "#062110", AccentAmber: "#F59E0B",
            AccentRed: "#EF4444", AccentBlue: "#3B82F6", ConsoleBg: "#0A0C10"),

        new(
            "Everforest", "Everforest",
            BgBase: "#272E33", BgTopBar: "#232A2E", BgCard: "#2E383C", BgCardHover: "#374145",
            BgInput: "#1E2326", Border: "#414B50",
            TextPrimary: "#D3C6AA", TextSecondary: "#9DA9A0", TextMuted: "#7A8478",
            AccentGreen: "#A7C080", AccentFg: "#1E2326", AccentAmber: "#DBBC7F",
            AccentRed: "#E67E80", AccentBlue: "#7FBBB3", ConsoleBg: "#1E2326"),

        new(
            "Nord", "Nord",
            BgBase: "#2E3440", BgTopBar: "#272C36", BgCard: "#3B4252", BgCardHover: "#434C5E",
            BgInput: "#242933", Border: "#4C566A",
            TextPrimary: "#ECEFF4", TextSecondary: "#D8DEE9", TextMuted: "#909EB5",
            AccentGreen: "#88C0D0", AccentFg: "#1D222B", AccentAmber: "#EBCB8B",
            AccentRed: "#BF616A", AccentBlue: "#81A1C1", ConsoleBg: "#242933"),

        new(
            "Dracula", "Dracula",
            BgBase: "#282A36", BgTopBar: "#21222C", BgCard: "#2E3141", BgCardHover: "#3A3D52",
            BgInput: "#1E1F29", Border: "#44475A",
            TextPrimary: "#F8F8F2", TextSecondary: "#C5C8DB", TextMuted: "#8690B8",
            AccentGreen: "#BD93F9", AccentFg: "#191A21", AccentAmber: "#F1FA8C",
            AccentRed: "#FF5555", AccentBlue: "#8BE9FD", ConsoleBg: "#1B1C25"),

        new(
            "Catppuccin", "Catppuccin",
            BgBase: "#1E1E2E", BgTopBar: "#181825", BgCard: "#252536", BgCardHover: "#313244",
            BgInput: "#161622", Border: "#3B3D54",
            TextPrimary: "#CDD6F4", TextSecondary: "#BAC2DE", TextMuted: "#7F849C",
            AccentGreen: "#CBA6F7", AccentFg: "#11111B", AccentAmber: "#F9E2AF",
            AccentRed: "#F38BA8", AccentBlue: "#89B4FA", ConsoleBg: "#11111B")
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
