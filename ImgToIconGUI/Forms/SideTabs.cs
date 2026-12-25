namespace CroketWorld.ImgToIconGUI.Forms;

/// <summary>Tabs at the left side, drawn with the colours of the theme.</summary>
internal sealed class SideTabs : TabControl
{
    private Color _tab = SystemColors.Control;
    private Color _selectedTab = SystemColors.Highlight;

    public SideTabs()
    {
        Alignment = TabAlignment.Left;
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(42, 150);
        Multiline = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void SetColours(Color tab, Color selectedTab)
    {
        (_tab, _selectedTab) = (tab, selectedTab);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        for (var index = 0; index < TabCount; index++)
        {
            var bounds = GetTabRect(index);
            var colour = index == SelectedIndex ? _selectedTab : _tab;
            using var fill = new SolidBrush(colour);
            e.Graphics.FillRectangle(fill, bounds);
            TextRenderer.DrawText(e.Graphics, TabPages[index].Text, Font, bounds, ThemeApplier.GetContrastingText(colour), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (index == SelectedIndex && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -3, -3));
        }
    }
}