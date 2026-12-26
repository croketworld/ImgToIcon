using System.Drawing;

namespace CroketWorld.ImgToIconGUI;

internal static class ThemeApplier
{
    /// <summary>Applies the colours and the font, and releases the font of the previous theme.</summary>
    /// <returns>The font in use, which the caller must release after the control.</returns>
    public static Font Apply(Control root, VisualSettings settings, Font? current = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(settings);
        var palette = ResolvePalette(settings);
        var fontFamily = string.IsNullOrWhiteSpace(settings.FontFamily) ? "Segoe UI" : settings.FontFamily;
        var fontSize = float.IsFinite(settings.FontSize) ? Math.Clamp(settings.FontSize, 6f, 36f) : 9f;
        var font = new Font(fontFamily, fontSize, root.Font.Style, GraphicsUnit.Point);
        if (font.Equals(current))
        {
            // The control ignores an equal font and keeps the previous one.
            font.Dispose();
            font = current;
        }
        else
        {
            root.Font = font;
            current?.Dispose();
        }
        ApplyRecursive(root, palette);
        return font;
    }

    /// <summary>Starts to build a window whose sizes are for a screen at 100 %.</summary>
    public static void BeginLayout(Form form)
    {
        form.SuspendLayout();
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.AutoScaleDimensions = new SizeF(96, 96);
    }

    /// <summary>Makes a built window grow with the scale of the screen, and then fit in it.</summary>
    public static void EndLayout(Form form)
    {
        form.ResumeLayout(performLayout: false);
        form.PerformLayout();
        var area = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
        form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, area.Width), Math.Min(form.MinimumSize.Height, area.Height));
        form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
    }

    private static ThemePalette ResolvePalette(VisualSettings settings)
    {
        var isSystem = string.Equals(settings.Theme, "system", StringComparison.OrdinalIgnoreCase);
        var isLight = string.Equals(settings.Theme, "light", StringComparison.OrdinalIgnoreCase) ||
            isSystem && SystemColors.Control.GetBrightness() > 0.5f;
        var defaultBackground = isLight ? "#F7F7F8" : "#1C1C1E";
        var defaultForeground = isLight ? "#202124" : "#ECEDEF";
        var background = isSystem
            ? SystemColors.Control
            : ParseColor(UseLightOverride(settings.BackgroundColor, "#1C1C1E", defaultBackground, isLight), ParseColor(defaultBackground, Color.FromArgb(28, 28, 30)));
        var foreground = isSystem
            ? SystemColors.ControlText
            : ParseColor(UseLightOverride(settings.ForegroundColor, "#ECEDEF", defaultForeground, isLight), ParseColor(defaultForeground, Color.White));
        var defaultPrimary = "#292A2E";
        var primary = ParseColor(UseLightOverride(settings.PrimaryColor, defaultPrimary, "#ECEDEF", isLight), ParseColor(isLight ? "#ECEDEF" : defaultPrimary, Color.FromArgb(41, 42, 46)));
        var accent = ParseColor(settings.SecondaryColor, Color.FromArgb(16, 163, 127));
        var surface = isSystem ? SystemColors.ControlLight : ParseColor(isLight ? "#FFFFFF" : "#252629", Color.FromArgb(37, 38, 41));
        var editor = isSystem ? SystemColors.Window : ParseColor(isLight ? "#FFFFFF" : "#2E2F33", Color.FromArgb(46, 47, 51));
        var border = isLight ? Color.FromArgb(210, 211, 214) : Color.FromArgb(65, 67, 72);
        return new ThemePalette(background, foreground, surface, editor, primary, accent, border);
    }

    private static string UseLightOverride(string configuredValue, string defaultDarkValue, string lightValue, bool isLight) =>
        isLight && string.Equals(configuredValue, defaultDarkValue, StringComparison.OrdinalIgnoreCase)
            ? lightValue
            : configuredValue;

    private static void ApplyRecursive(Control control, ThemePalette palette)
    {
        control.ForeColor = palette.Foreground;

        if (control is Form)
        {
            control.BackColor = palette.Background;
        }
        else if (control is Panel or TableLayoutPanel or FlowLayoutPanel or GroupBox or TabControl or TabPage)
        {
            control.BackColor = (control.Tag as string) switch
            {
                "show-background-image" => Color.Transparent,
                _ when control is TabPage { BackgroundImage: not null } => palette.Background,
                _ => palette.Surface
            };
        }

        if (control is ToolStrip toolStrip)
        {
            toolStrip.RenderMode = ToolStripRenderMode.Professional;
            toolStrip.Renderer = new ToolStripProfessionalRenderer(new CodexColorTable(palette));
            toolStrip.BackColor = palette.Primary;
            toolStrip.ForeColor = palette.Foreground;
            ApplyToolStripItemColors(toolStrip.Items, palette);
        }
        else if (control is Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.Accent;
            if (string.Equals(button.Tag as string, "color-swatch", StringComparison.Ordinal))
            {
                button.ForeColor = GetContrastingText(button.BackColor);
            }
            else
            {
                button.BackColor = palette.Primary;
            }
        }
        else if (control is DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = false;
            grid.BackgroundColor = palette.Surface;
            grid.GridColor = palette.Border;
            grid.BorderStyle = BorderStyle.None;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.ColumnHeadersDefaultCellStyle.BackColor = palette.Primary;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = palette.Foreground;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = palette.Primary;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = palette.Foreground;
            grid.DefaultCellStyle.BackColor = palette.Surface;
            grid.DefaultCellStyle.ForeColor = palette.Foreground;
            grid.DefaultCellStyle.SelectionBackColor = palette.Accent;
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.AlternatingRowsDefaultCellStyle.BackColor = palette.Editor;
            grid.AlternatingRowsDefaultCellStyle.ForeColor = palette.Foreground;
        }
        else if (control is ListView or ListBox or TextBox or ComboBox or NumericUpDown)
        {
            control.BackColor = palette.Editor;
            switch (control)
            {
                case ListBox list: list.BorderStyle = BorderStyle.FixedSingle; break;
                case TextBox { Parent: not UpDownBase } text: text.BorderStyle = BorderStyle.FixedSingle; break;
                case ComboBox combo: combo.FlatStyle = FlatStyle.Flat; break;
                case NumericUpDown number: number.BorderStyle = BorderStyle.FixedSingle; break;
            }
        }

        foreach (Control child in control.Controls)
            ApplyRecursive(child, palette);
    }

    private static void ApplyToolStripItemColors(ToolStripItemCollection items, ThemePalette palette)
    {
        foreach (ToolStripItem item in items)
        {
            item.ForeColor = palette.Foreground;
            if (item is ToolStripDropDownItem dropDown)
            {
                dropDown.DropDown.BackColor = palette.Surface;
                dropDown.DropDown.ForeColor = palette.Foreground;
                dropDown.DropDown.RenderMode = ToolStripRenderMode.Professional;
                dropDown.DropDown.Renderer = new ToolStripProfessionalRenderer(new CodexColorTable(palette));
                ApplyToolStripItemColors(dropDown.DropDownItems, palette);
            }
        }
    }

    /// <summary>Gets the colours of a tab and of the selected one.</summary>
    public static (Color Tab, Color SelectedTab) TabColours(VisualSettings settings)
    {
        var palette = ResolvePalette(settings);
        return (palette.Primary, palette.Accent);
    }

    /// <summary>Gets a text colour that can be read on another.</summary>
    public static Color GetContrastingText(Color color) =>
        color.GetBrightness() > 0.55f ? Color.FromArgb(32, 33, 36) : Color.White;

    private readonly record struct ThemePalette(
        Color Background,
        Color Foreground,
        Color Surface,
        Color Editor,
        Color Primary,
        Color Accent,
        Color Border);

    private sealed class CodexColorTable(ThemePalette palette) : ProfessionalColorTable
    {
        public override Color ToolStripGradientBegin => palette.Primary;
        public override Color ToolStripGradientMiddle => palette.Primary;
        public override Color ToolStripGradientEnd => palette.Primary;
        public override Color ToolStripBorder => palette.Border;
        public override Color ToolStripDropDownBackground => palette.Surface;
        public override Color ImageMarginGradientBegin => palette.Surface;
        public override Color ImageMarginGradientMiddle => palette.Surface;
        public override Color ImageMarginGradientEnd => palette.Surface;
        public override Color MenuBorder => palette.Border;
        public override Color MenuItemBorder => palette.Accent;
        public override Color MenuItemSelected => palette.Editor;
        public override Color MenuItemSelectedGradientBegin => palette.Editor;
        public override Color MenuItemSelectedGradientEnd => palette.Editor;
        public override Color ButtonSelectedBorder => palette.Accent;
        public override Color ButtonSelectedGradientBegin => palette.Editor;
        public override Color ButtonSelectedGradientMiddle => palette.Editor;
        public override Color ButtonSelectedGradientEnd => palette.Editor;
        public override Color ButtonPressedBorder => palette.Accent;
        public override Color ButtonPressedGradientBegin => palette.Surface;
        public override Color ButtonPressedGradientMiddle => palette.Surface;
        public override Color ButtonPressedGradientEnd => palette.Surface;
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
