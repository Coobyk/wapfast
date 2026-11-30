using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WapFast.WinUI.Models;

namespace WapFast.WinUI.Services;

public static class ThemeService
{
    public static void Apply(Window window, FrameworkElement root, SettingsDto settings, IEnumerable<ThemePresetDto> presets)
    {
        var preset = !string.IsNullOrWhiteSpace(settings.CustomTheme)
            ? presets.FirstOrDefault(p => p.Id == settings.CustomTheme)
            : null;

        ElementTheme requested = settings.Theme?.ToLowerInvariant() switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => preset is not null ? (preset.Dark ? ElementTheme.Dark : ElementTheme.Light) : ElementTheme.Default,
        };

        root.RequestedTheme = requested;

        if (MicaController.IsSupported())
        {
            window.SystemBackdrop ??= new MicaBackdrop { Kind = MicaKind.BaseAlt };
        }
        else if (DesktopAcrylicController.IsSupported())
        {
            window.SystemBackdrop ??= new DesktopAcrylicBackdrop();
        }

        SyncTitleBarButtons(window, root);

        // Only apply custom preset bubble/accent overrides when the user explicitly selected a custom preset.
        // Default theme lets native Windows 11 Mica Alt + Fluent 2 layer brushes shine through.
        if (preset is not null && !string.IsNullOrWhiteSpace(settings.CustomTheme)
            && Application.Current?.Resources is ResourceDictionary res)
        {
            SetBrush(res, "ZapAccentBrush", preset.Accent);
            SetBrush(res, "ZapOutgoingBubbleBrush", preset.Outgoing);
            SetBrush(res, "ZapIncomingBubbleBrush", preset.Incoming);
        }
    }

    public static void SyncTitleBarButtons(Window window, FrameworkElement root)
    {
        try
        {
            if (!AppWindowTitleBar.IsCustomizationSupported()) return;
            var tb = window.AppWindow.TitleBar;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;

            bool isDark = root.ActualTheme == ElementTheme.Dark ||
                          (root.RequestedTheme == ElementTheme.Dark);
            tb.ButtonForegroundColor = isDark ? Colors.White : Color.FromArgb(255, 25, 25, 25);
            tb.ButtonHoverForegroundColor = isDark ? Colors.White : Colors.Black;
            tb.ButtonHoverBackgroundColor = isDark
                ? Color.FromArgb(20, 255, 255, 255)
                : Color.FromArgb(14, 0, 0, 0);
            tb.ButtonPressedBackgroundColor = isDark
                ? Color.FromArgb(36, 255, 255, 255)
                : Color.FromArgb(24, 0, 0, 0);
            tb.ButtonInactiveForegroundColor = isDark
                ? Color.FromArgb(120, 255, 255, 255)
                : Color.FromArgb(120, 0, 0, 0);
        }
        catch { }
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        if (TryParseHex(hex, out var color))
        {
            resources[key] = new SolidColorBrush(color);
        }
    }

    public static bool TryParseHex(string? hex, out Color color)
    {
        color = Colors.Transparent;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var s = hex.Trim().TrimStart('#');
        if (s.Length == 6 &&
            byte.TryParse(s[0..2], System.Globalization.NumberStyles.HexNumber, null, out byte r) &&
            byte.TryParse(s[2..4], System.Globalization.NumberStyles.HexNumber, null, out byte g) &&
            byte.TryParse(s[4..6], System.Globalization.NumberStyles.HexNumber, null, out byte b))
        {
            color = Color.FromArgb(255, r, g, b);
            return true;
        }
        if (s.Length == 8 &&
            byte.TryParse(s[0..2], System.Globalization.NumberStyles.HexNumber, null, out byte a) &&
            byte.TryParse(s[2..4], System.Globalization.NumberStyles.HexNumber, null, out byte r2) &&
            byte.TryParse(s[4..6], System.Globalization.NumberStyles.HexNumber, null, out byte g2) &&
            byte.TryParse(s[6..8], System.Globalization.NumberStyles.HexNumber, null, out byte b2))
        {
            color = Color.FromArgb(a, r2, g2, b2);
            return true;
        }
        return false;
    }
}
