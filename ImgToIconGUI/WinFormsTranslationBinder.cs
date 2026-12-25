using System.Reflection;
using CroketWorld.ImgToIconGUI.Localization;

namespace CroketWorld.ImgToIconGUI;

/// <summary>Applies language-pack strings to named WinForms components.</summary>
internal static class WinFormsTranslationBinder
{
    public static void Apply(Form form, CrkwAppTranslation translation)
    {
        foreach (var item in translation.Texts)
        {
            foreach (var target in item.Elements)
            {
                var parts = target.Split('.', 3, StringSplitOptions.TrimEntries);
                if (parts.Length != 3 || !parts[0].Equals(form.Name, StringComparison.OrdinalIgnoreCase))
                    continue;

                var component = parts[1] switch
                {
                    "$form" => form,
                    _ => FindComponent(form, parts[1])
                };
                if (component is null)
                    continue;

                var property = component.GetType().GetProperty(parts[2], BindingFlags.Instance | BindingFlags.Public);
                if (property is null || property.PropertyType != typeof(string) || !property.CanWrite)
                    continue;

                property.SetValue(component, item.Text);
            }
        }
    }

    public static string GetText(CrkwAppTranslation translation, string target, string fallback) =>
        translation.GetText(target) ?? fallback;

    private static object? FindComponent(Form form, string name)
    {
        var control = FindControl(form, name);
        if (control is not null)
            return control;

        foreach (var toolStrip in FindControls<ToolStrip>(form))
        {
            var item = FindToolStripItem(toolStrip.Items, name);
            if (item is not null)
                return item;
        }

        foreach (var grid in FindControls<DataGridView>(form))
        {
            var column = grid.Columns.Cast<DataGridViewColumn>()
                .FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (column is not null)
                return column;
        }

        return null;
    }

    private static Control? FindControl(Control root, string name)
    {
        if (root.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            return root;

        foreach (Control child in root.Controls)
        {
            var match = FindControl(child, name);
            if (match is not null)
                return match;
        }

        if (root is TabControl tabControl)
        {
            foreach (TabPage page in tabControl.TabPages)
            {
                var match = FindControl(page, name);
                if (match is not null)
                    return match;
            }
        }

        return null;
    }

    private static IEnumerable<T> FindControls<T>(Control root) where T : Control
    {
        if (root is T match)
            yield return match;

        foreach (Control child in root.Controls)
        {
            foreach (var nested in FindControls<T>(child))
                yield return nested;
        }
    }

    private static ToolStripItem? FindToolStripItem(ToolStripItemCollection items, string name)
    {
        foreach (ToolStripItem item in items)
        {
            if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
                return item;
            if (item is ToolStripDropDownItem dropDown)
            {
                var nested = FindToolStripItem(dropDown.DropDownItems, name);
                if (nested is not null)
                    return nested;
            }
        }

        return null;
    }
}
