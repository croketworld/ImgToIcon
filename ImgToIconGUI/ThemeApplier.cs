using System.Drawing;

namespace CroketWorld.ImgToIconGUI;

internal static class ThemeApplier
{
    public static Font Apply(Control root, VisualSettings settings)
    {
        var (background, foreground) = ResolveBaseColors(settings);
        var fontFamily = string.IsNullOrWhiteSpace(settings.FontFamily) ? "Segoe UI" : settings.FontFamily;
        var fontSize = float.IsFinite(settings.FontSize) ? Math.Clamp(settings.FontSize, 6f, 36f) : 9f;
        var font = new Font(fontFamily, fontSize, root.Font.Style, GraphicsUnit.Point);
        root.Font = font;
        ApplyRecursive(root, settings, background, foreground);
        return font;
    }

    private static (Color Background, Color Foreground) ResolveBaseColors(VisualSettings settings)
    {
        if (string.Equals(settings.Theme, "system", StringComparison.OrdinalIgnoreCase))
            return (SystemColors.Control, SystemColors.ControlText);

        var light = string.Equals(settings.Theme, "light", StringComparison.OrdinalIgnoreCase);
        var defaultBackground = light ? "#F1F5F9" : "#071B2E";
        var defaultForeground = light ? "#142536" : "#F5F9FC";
        var backgroundValue = string.Equals(settings.BackgroundColor, "#071B2E", StringComparison.OrdinalIgnoreCase) && light
            ? defaultBackground
            : settings.BackgroundColor;
        var foregroundValue = string.Equals(settings.ForegroundColor, "#F5F9FC", StringComparison.OrdinalIgnoreCase) && light
            ? defaultForeground
            : settings.ForegroundColor;
        return (ParseColor(backgroundValue, Color.FromArgb(7, 27, 46)), ParseColor(foregroundValue, Color.White));
    }

    private static void ApplyRecursive(Control control, VisualSettings settings, Color background, Color foreground)
    {
        var primary = ParseColor(settings.PrimaryColor, Color.FromArgb(8, 38, 60));
        var secondary = ParseColor(settings.SecondaryColor, Color.DeepSkyBlue);
        control.ForeColor = foreground;

        if (control is Form or TabPage or Panel or TableLayoutPanel or FlowLayoutPanel or GroupBox)
        {
            if (control is not TabPage { BackgroundImage: not null })
            {
                var opacity = control.BackColor.A;
                control.BackColor = opacity switch
                {
                    0 => Color.Transparent,
                    255 => background,
                    _ => Color.FromArgb(opacity, background)
                };
            }
        }

        if (control is ToolStrip toolStrip)
        {
            toolStrip.BackColor = primary;
            toolStrip.ForeColor = foreground;
        }
        else if (control is Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = secondary;
            button.BackColor = primary;
            button.ForeColor = foreground;
        }
        else if (control is ListView or DataGridView or TextBox or ComboBox or NumericUpDown)
        {
            control.BackColor = background;
        }

        foreach (Control child in control.Controls)
            ApplyRecursive(child, settings, background, foreground);
    }

    private static Color ParseColor(string value, Color fallback)
    {
        try
        {
            return ColorTranslator.FromHtml(value);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            return fallback;
        }
    }
}
