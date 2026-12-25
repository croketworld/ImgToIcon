using CroketWorld.ImgToIcon;

namespace CroketWorld.ImgToIconGUI.Forms;

/// <summary>A way to write an SVG, with its name in the language of the window.</summary>
internal sealed record SvgChoice(SvgMode Mode, string Display)
{
    /// <summary>Puts the choices in a list and selects one.</summary>
    public static void Fill(ComboBox list, SvgMode selected, Func<string, string, string> localize)
    {
        list.Items.Clear();
        list.Items.Add(new SvgChoice(SvgMode.Trace, localize("TaskEditorForm.$values.svg.trace", "Shapes")));
        list.Items.Add(new SvgChoice(SvgMode.Embed, localize("TaskEditorForm.$values.svg.embed", "Original pixels")));
        list.SelectedIndex = selected == SvgMode.Embed ? 1 : 0;
    }

    /// <summary>Gets the selected way.</summary>
    public static SvgMode Selected(ComboBox list) => (list.SelectedItem as SvgChoice)?.Mode ?? SvgMode.Trace;

    /// <inheritdoc />
    public override string ToString() => Display;
}