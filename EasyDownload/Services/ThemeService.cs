using System.Windows;
using System.Windows.Media;

namespace EasyDownload.Services;

/// <summary>Applies the light or dark visual theme by swapping the application resource brushes.</summary>
public static class ThemeService
{
    public static bool IsDark { get; private set; }

    public static void Apply(bool dark)
    {
        if (SystemParameters.HighContrast)
        {
            ApplyHighContrast();
            return;
        }
        IsDark = dark;
        var r = Application.Current.Resources;

        void Set(string key, string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            r[key] = new SolidColorBrush(color);
        }

        void SetGradient(string key, string from, string to, double angle)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = angle >= 45 ? new Point(1, 1) : new Point(1, 0)
            };
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(from), 0));
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(to), 1));
            brush.Freeze();
            r[key] = brush;
        }

        if (dark)
        {
            Set("AccentBrush", "#3B8FD4");
            Set("AccentBrushDark", "#2F75AE");
            Set("BgBrush", "#151A21");
            Set("CardBrush", "#1E252E");
            Set("BorderBrushSoft", "#333E4A");
            Set("TextBrush", "#E8EDF2");
            Set("MutedBrush", "#A7B4C2");
            Set("SubtleCardBrush", "#252E39");
            Set("SubtleBorderBrush", "#36424F");
            Set("StatusBgBrush", "#1B2A36");
            Set("StatusBorderBrush", "#2D4354");
            Set("SecondaryBgBrush", "#2A3440");
            Set("SecondaryHoverBrush", "#354252");
            Set("SecondaryBorderBrush", "#3D4A58");
            Set("InputBgBrush", "#232C36");
            Set("ListHoverBrush", "#2A3644");
            Set("ListSelectedBrush", "#284B68");
            Set("DangerBrush", "#F97066");
            Set("SuccessBrush", "#4ADE80");
            Set("WarningBrush", "#FBBF24");
            SetGradient("HeaderBrush", "#16222E", "#1F3A54", 45);
            SetGradient("AppBackgroundBrush", "#121820", "#1A2633", 45);
        }
        else
        {
            Set("AccentBrush", "#1F6AA5");
            Set("AccentBrushDark", "#195A8C");
            Set("BgBrush", "#F4F6F9");
            Set("CardBrush", "#FFFFFF");
            Set("BorderBrushSoft", "#D7DEE5");
            Set("TextBrush", "#1F2933");
            Set("MutedBrush", "#5B6773");
            Set("SubtleCardBrush", "#F4F7FA");
            Set("SubtleBorderBrush", "#E1E8EF");
            Set("StatusBgBrush", "#EAF4FB");
            Set("StatusBorderBrush", "#C8DBEA");
            Set("SecondaryBgBrush", "#EEF3F7");
            Set("SecondaryHoverBrush", "#E2EAF1");
            Set("SecondaryBorderBrush", "#C8D3DD");
            Set("InputBgBrush", "#FFFFFF");
            Set("ListHoverBrush", "#F1F5F9");
            Set("ListSelectedBrush", "#DCEBF8");
            Set("DangerBrush", "#B42318");
            Set("SuccessBrush", "#22863A");
            Set("WarningBrush", "#C26A00");
            SetGradient("HeaderBrush", "#1F6AA5", "#0EA5E9", 45);
            SetGradient("AppBackgroundBrush", "#F4F6F9", "#E8F1FA", 45);
        }
    }

    public static void ApplyHighContrast()
    {
        var resources = Application.Current.Resources;
        var window = SystemColors.WindowBrush;
        var text = SystemColors.WindowTextBrush;
        var accent = SystemColors.HighlightBrush;
        foreach (var key in new[] { "BgBrush", "CardBrush", "InputBgBrush", "StatusBgBrush", "SubtleCardBrush",
                     "SecondaryBgBrush", "SecondaryHoverBrush", "ListHoverBrush", "ListSelectedBrush" })
            resources[key] = window;
        foreach (var key in new[] { "TextBrush", "MutedBrush", "DangerBrush", "SuccessBrush", "WarningBrush" })
            resources[key] = text;
        foreach (var key in new[] { "AccentBrush", "AccentBrushDark", "HeaderBrush", "AppBackgroundBrush" })
            resources[key] = accent;
        foreach (var key in new[] { "BorderBrushSoft", "SubtleBorderBrush", "StatusBorderBrush", "SecondaryBorderBrush" })
            resources[key] = SystemColors.ActiveBorderBrush;
    }
}
