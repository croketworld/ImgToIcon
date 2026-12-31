using CroketWorld.ImgToIconGUI;
using CroketWorld.ImgToIconGUI.Forms;
using ImageMagick;

namespace ImgToIconGUI.Tests;

/// <summary>The whole use of the window, from start to exit. The settings of the user who runs it come back at the end.</summary>
public sealed class WholeUseTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("imgtoicon-use-").FullName;
    private readonly string _output;
    private readonly byte[]? _settings = File.Exists(SettingsPath) ? File.ReadAllBytes(SettingsPath) : null;

    public WholeUseTests()
    {
        _output = Path.Combine(_folder, "output");
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.Delete(SettingsPath);
        UseLanguage("es");
    }

    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CroketWorld", "ImgToIconGUI", "ImgToIconGUI.config.json");

    public void Dispose()
    {
        if (_settings is null)
            File.Delete(SettingsPath);
        else
            File.WriteAllBytes(SettingsPath, _settings);
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void ATaskIsCreatedCheckedEditedRunAndRemoved()
    {
        string sun = Picture("sun.png", 400), sea = Picture("sea.png", 400);
        using var window = new WindowDriver();
        Assert.Equal("Nueva tarea…", window.Read(() => Item(window, "btnNewTask").Text));
        Assert.Empty(window.Rows);
        Assert.False(window.Read(() => Item(window, "btnRunSequence").Enabled));
        window.Picture(window.Main, "vacia-es");

        window.Press("btnNewTask");
        var editor = window.Window<TaskEditorForm>();
        window.Press(editor, "btnQueue");
        Assert.Contains("al menos una imagen", window.CloseMessage(), StringComparison.Ordinal);

        window.ChooseFiles(editor, "btnAddFiles", sun, sea);
        Assert.Equal(2, window.Read(() => WindowDriver.Find<ListBox>(editor, "lstInputs").Items.Count));
        window.Choose(editor, "comboFormat", "png");
        window.Write(editor, "txtOutputDirectory", _output);
        window.Write(editor, "txtWidth", "abc");
        window.Press(editor, "btnQueue");
        Assert.Contains("tamaño", window.CloseMessage(), StringComparison.Ordinal);
        window.Write(editor, "txtWidth", "120");
        window.Write(editor, "txtHeight", "80");
        window.Write(editor, "txtBackground", "nope");
        window.Press(editor, "btnQueue");
        Assert.Contains("color de fondo", window.CloseMessage(), StringComparison.Ordinal);
        window.Write(editor, "txtBackground", "#FFFFFF");
        window.Picture(editor, "tarea-es");
        window.Press(editor, "btnQueue");
        window.Until(() => window.States is ["Pendiente"], "the task in the queue");

        window.PressRow(0, twice: true);
        editor = window.Window<TaskEditorForm>();
        Assert.Equal("120", window.Read(() => WindowDriver.Find<TextBox>(editor, "txtWidth").Text));
        Assert.Equal("png", window.Read(() => WindowDriver.Find<ComboBox>(editor, "comboFormat").Text));
        window.Write(editor, "txtSuffix", "-small");
        window.Press(editor, "btnQueue");
        window.Until(() => Application.OpenForms.Count == 1, "the editor to close");
        Assert.Single(window.Rows);

        window.Press("btnRunSequence");
        window.Until(() => window.States is ["Completada"], "the task to finish");
        Assert.Equal(["sea-small.png", "sun-small.png"], Directory.GetFiles(_output).Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
        using (var result = new MagickImage(Path.Combine(_output, "sun-small.png")))
            Assert.Equal((120u, 80u), (result.Width, result.Height));

        window.PressRow(0);
        window.Press("btnRemoveTask");
        window.Until(() => window.Rows.Length == 0, "the task to go away");
        window.Press("menuExit");
        window.WaitForExit();
    }

    [Fact]
    public void AnotherLaunchDroppedFilesAndErrorsReachTheSameQueue()
    {
        Picture("forest.png", 300);
        var broken = Path.Combine(_folder, "broken.png");
        File.WriteAllText(broken, "this is not an image");
        using var window = new WindowDriver();

        Forward("forest.png", "-f", "svg", "-o", "output");
        window.Until(() => window.Rows.Length == 1, "the task of the other launch");
        window.Drop(Path.Combine(_folder, "forest.png"));
        window.Until(() => window.Rows.Length == 2, "the dropped file");

        window.Press("btnRunNow");
        var editor = window.Window<TaskEditorForm>();
        window.ChooseFiles(editor, "btnAddFiles", broken);
        window.Write(editor, "txtOutputDirectory", _output);
        window.Press(editor, "btnRunNow");
        window.Until(() => window.States is [_, _, "Fallida"], "the failed task");
        Assert.Equal(["Pendiente", "Pendiente"], window.States[..2]);

        window.Press("btnRunSequence");
        window.Until(() => window.States is ["Completada", "Completada", "Fallida"], "the other tasks");
        Assert.True(File.Exists(Path.Combine(_output, "forest.svg")));
        Assert.True(File.Exists(Path.Combine(_folder, "forest.ico")));
        window.Picture(window.Main, "ventana-es");

        Forward("--nope");
        Assert.Contains("--nope", window.CloseMessage(), StringComparison.Ordinal);
        Forward("--help");
        window.Until(() => Application.OpenForms.Count == 2, "the help");
        Assert.Contains("--format", window.Read(() => Application.OpenForms[1]!.Controls[0].Text), StringComparison.Ordinal);
    }

    [Fact]
    public void TasksRunTogetherAndOneCanBeCancelled()
    {
        Many();
        using var window = new WindowDriver();
        Forward("many", "-f", "bmp", "-o", "output\\a");
        Forward("many", "-f", "png", "-o", "output\\b");
        window.Until(() => window.Rows.Length == 2, "both tasks");
        window.Press("btnRunParallel");
        window.Until(() => window.States is ["En curso", "En curso"], "both tasks at the same time");
        window.PressRow(1);
        window.Press("btnCancelTask");
        window.Until(() => window.States[1] == "Cancelada", "the cancelled task");
        window.Until(() => window.States[0] == "Completada", "the other task", 60);
        Assert.Equal(40, Directory.GetFiles(Path.Combine(_output, "a")).Length);
        Assert.True(Directory.GetFiles(Path.Combine(_output, "b")).Length < 40);
    }

    [Fact]
    public void ClosingDuringAConversionLeavesNothingHalfDone()
    {
        Many();
        using var window = new WindowDriver("many", "-f", "png", "-o", Path.Combine(_output, "c"), Path.Combine(_folder, "many"));
        window.Until(() => window.Rows.Length == 1, "the task of the launch");
        window.Press("btnRunSequence");
        window.Until(() => window.States is ["En curso"], "the task to start");
        Thread.Sleep(300);
        window.Main.BeginInvoke(window.Main.Close);
        window.WaitForExit();
        if (Directory.Exists(_output))
            Assert.All(Directory.GetFiles(_output, "*", SearchOption.AllDirectories), static path => Assert.Equal("PNG", new MagickImageInfo(path).Format.ToString().ToUpperInvariant()));
    }

    [Fact]
    public void TheSettingsAreCheckedSavedAndRemembered()
    {
        Picture("sun.png", 400);
        Picture("forest.png", 300);
        using (var window = new WindowDriver())
        {
            window.Press("menuConfiguration");
            var options = window.Window<OptionsForm>();
            window.Picture(options, "opciones-es");
            window.Write(options, "txtDefaultBackground", "nope");
            window.Press(options, "btnSave");
            Assert.Contains("color de fondo", window.CloseMessage(), StringComparison.Ordinal);
            window.Write(options, "txtDefaultBackground", string.Empty);
            window.Choose(options, "comboLanguage", "English (United Kingdom)");
            Assert.Equal("Save", window.Read(() => WindowDriver.Find<Button>(options, "btnSave").Text));
            window.Picture(options, "options-en");
            window.Press(options, "btnSave");
            window.Until(() => window.Read(() => Item(window, "btnNewTask").Text) == "New task…", "the window in English");
        }

        using (var window = new WindowDriver(Path.Combine(_folder, "sun.png"), "-f", "png", "-o", _output))
        {
            Assert.Equal("New task…", window.Read(() => Item(window, "btnNewTask").Text));
            Forward("forest.png", "-f", "svg", "-o", "output");
            window.Until(() => window.Rows.Length == 2, "both tasks");
            window.Press("btnRunSequence");
            window.Until(() => window.States is ["Completed", "Completed"], "both tasks to finish");
            window.Picture(window.Main, "window-en");
            window.Press("btnNewTask");
            var editor = window.Window<TaskEditorForm>();
            window.Picture(editor, "task-en");
            window.Press(editor, "btnCancel");
            window.Until(() => Application.OpenForms.Count == 1, "the editor to close");
        }
    }

    [Fact]
    public void TheKeyboardAndTheButtonsOfATaskWork()
    {
        string sun = Picture("sun.png", 400), sea = Picture("sea.png", 400);
        Directory.CreateDirectory(_output);
        using var window = new WindowDriver();
        window.Press("btnNewTask");
        var editor = window.Window<TaskEditorForm>();
        Assert.Equal("Nueva tarea de conversión", window.Read(() => editor.Text));

        window.ChooseFiles(editor, "btnAddFiles", sun, sea);
        window.ChooseFiles(editor, "btnAddFiles", sun);
        window.ChooseFolder(editor, "btnAddFolder", _folder);
        var inputs = WindowDriver.Find<ListBox>(editor, "lstInputs");
        Assert.Equal(3, window.Read(() => inputs.Items.Count));
        window.Read(() => inputs.SelectedIndex = 2);
        window.Type(editor, "lstInputs", Keys.Delete);
        Assert.Equal(2, window.Read(() => inputs.Items.Count));
        window.Read(() => inputs.SelectedIndex = 0);
        window.Press(editor, "btnRemoveInput");
        Assert.Equal([sea], window.Read(() => inputs.Items.Cast<string>().ToArray()));

        // Only what changes the chosen format can be used.
        string[] depending = ["txtIconSizes", "txtWidth", "txtHeight", "comboFit", "numQuality", "comboSvgMode", "numSvgColours"];
        foreach (var (format, usable) in new (string, string[])[]
        {
            ("ico", ["txtIconSizes"]),
            ("png", ["txtWidth", "txtHeight", "comboFit"]),
            ("webp", ["txtWidth", "txtHeight", "comboFit", "numQuality"]),
            ("svg", ["txtWidth", "txtHeight", "comboFit", "comboSvgMode", "numSvgColours"])
        })
        {
            window.Choose(editor, "comboFormat", format);
            Assert.Equal(usable, window.Read(() => depending
                .Where(name => WindowDriver.Find<Control>(editor, name).Enabled).ToArray()));
        }

        window.Choose(editor, "comboSvgMode", "Píxeles originales");
        Assert.False(window.Read(() => WindowDriver.Find<Control>(editor, "numSvgColours").Enabled));
        window.Choose(editor, "comboFormat", "ico");
        window.Write(editor, "txtIconSizes", "16,9999");
        window.Press(editor, "btnQueue");
        Assert.Contains("tamaño", window.CloseMessage(), StringComparison.Ordinal);
        Assert.True(window.Read(() => WindowDriver.Find<TextBox>(editor, "txtIconSizes").Focused));
        window.Write(editor, "txtIconSizes", "16,32");
        window.ChooseFolder(editor, "btnBrowseOutput", _output);
        Assert.Equal(_output, window.Read(() => WindowDriver.Find<TextBox>(editor, "txtOutputDirectory").Text));
        window.Type(editor, "txtSuffix", Keys.Enter);
        window.Until(() => window.Rows.Length == 1, "the task added with Enter");
        Assert.Equal("sea.png → ICO", window.Rows[0][0]);

        window.Type(window.Main, "gridQueue", Keys.Enter);
        editor = window.Window<TaskEditorForm>();
        Assert.Equal(("Editar tarea de conversión", "Guardar cambios"), window.Read(() => (editor.Text, WindowDriver.Find<Button>(editor, "btnQueue").Text)));
        window.Type(editor, "txtSuffix", Keys.Escape);
        window.Until(() => Application.OpenForms.Count == 1, "Escape to close the editor");
        window.Press("btnRunSequence");
        window.Until(() => window.States is ["Completada"], "the icon");
        Assert.True(File.Exists(Path.Combine(_output, "sea.ico")));
        window.Type(window.Main, "gridQueue", Keys.Delete);
        window.Until(() => window.Rows.Length == 0, "Delete to remove the task");
    }

    [Fact]
    public void EverySettingIsKept()
    {
        Directory.CreateDirectory(_output);
        using (var window = new WindowDriver())
        {
            window.Press("menuConfiguration");
            var options = window.Window<OptionsForm>();
            window.Choose(options, "comboDefaultFormat", "webp");
            window.ChooseFolder(options, "btnBrowseDefaultOutput", _output);

            window.PressTab(options, "tabsOptions", 1);
            window.Picture(options, "opciones-comportamiento-es");
            window.Write(options, "txtDefaultIconSizes", "0");
            window.PressTab(options, "tabsOptions", 0);
            window.Press(options, "btnSave");
            Assert.Contains("tamaño", window.CloseMessage(), StringComparison.Ordinal);
            Assert.Equal(1, window.Read(() => WindowDriver.Find<TabControl>(options, "tabsOptions").SelectedIndex));
            window.Write(options, "txtDefaultIconSizes", "16,48");
            window.Write(options, "txtDefaultWidth", "64");
            window.Press(options, "btnSave");
            Assert.Contains("tamaño", window.CloseMessage(), StringComparison.Ordinal);
            window.Write(options, "txtDefaultHeight", "32");
            window.Choose(options, "comboDefaultFit", "Cubrir");
            window.Write(options, "txtDefaultBackground", "#123456");
            window.Write(options, "txtDefaultSuffix", "-new");
            window.Choose(options, "comboDefaultSvgMode", "Píxeles originales");
            window.Read(() => (WindowDriver.Find<NumericUpDown>(options, "numDefaultQuality").Value, WindowDriver.Find<NumericUpDown>(options, "numMaximumParallel").Value, WindowDriver.Find<NumericUpDown>(options, "numDefaultSvgColours").Value) = (70, 3, 8));
            window.Press(options, "chkDefaultOverwrite");
            window.Press(options, "chkDefaultRecursive");

            window.PressTab(options, "tabsOptions", 2);
            window.Picture(options, "opciones-visual-es");
            window.ChooseColour(options, "btnSecondaryColor", Color.FromArgb(200, 40, 90));
            Assert.Equal(Color.FromArgb(200, 40, 90).ToArgb(), window.Read(() => WindowDriver.Find<Button>(options, "btnSecondaryColor").BackColor.ToArgb()));
            window.ChooseFont(options, "btnFont", "Arial");
            Assert.Equal("Arial", window.Read(() => WindowDriver.Find<TextBox>(options, "txtFontFamily").Text));
            window.Choose(options, "comboTheme", "Claro");
            window.Picture(options, "opciones-claro-es");
            window.Press(options, "btnSave");
            window.Until(() => Application.OpenForms.Count == 1, "the settings to close");
            window.Picture(window.Main, "vacia-claro-es");
        }

        {
            using var window = new WindowDriver();
            window.Drop(Picture("sun.png", 400));
            window.Until(() => window.Rows.Length == 1, "the task");
            window.PressRow(0, twice: true);
            var editor = window.Window<TaskEditorForm>();
            string[] boxes = ["comboFormat", "txtOutputDirectory", "txtWidth", "txtHeight", "comboFit", "numQuality", "txtBackground", "txtSuffix", "comboSvgMode", "numSvgColours"];
            Assert.Equal(["webp", _output, "64", "32", "Cubrir", "70", "#123456", "-new", "Píxeles originales", "8"], window.Read(() =>
                boxes.Select(name => WindowDriver.Find<Control>(editor, name).Text).ToArray()));
            window.Picture(editor, "tarea-claro-es");
            window.Press(editor, "btnRunNow");
            window.Until(() => window.States is ["Completada"], "the picture");
            using var result = new MagickImage(Path.Combine(_output, "sun-new.webp"));
            Assert.Equal((64u, 32u), (result.Width, result.Height));

            window.Press("menuConfiguration");
            var options = window.Window<OptionsForm>();
            Assert.Equal(("Claro", "Arial", "3"), window.Read(() => (WindowDriver.Find<ComboBox>(options, "comboTheme").Text, WindowDriver.Find<TextBox>(options, "txtFontFamily").Text, WindowDriver.Find<NumericUpDown>(options, "numMaximumParallel").Text)));
            window.Write(options, "txtDefaultOutput", "lost");
            window.Type(options, "txtDefaultOutput", Keys.Escape);
            window.Until(() => Application.OpenForms.Count == 1, "Escape to close the settings");
            window.Press("menuConfiguration");
            options = window.Window<OptionsForm>();
            Assert.Equal(_output, window.Read(() => WindowDriver.Find<TextBox>(options, "txtDefaultOutput").Text));
        }
    }

    [Theory]
    [InlineData("--formats", "avif")]
    [InlineData("--version", "ImgToIcon")]
    [InlineData("--help", "--format")]
    public void TheOptionsThatOnlyShowTextOpenAWindow(string option, string text)
    {
        using var window = new WindowDriver();
        Forward(option);
        window.Until(() => Application.OpenForms.Count == 2, "the text");
        var form = window.Read(() => Application.OpenForms[1]!);
        Assert.Contains(text, window.Read(() => form.Controls[0].Text), StringComparison.OrdinalIgnoreCase);
        window.Picture(form, "texto" + option);
        window.Read(() => form.Controls[0].Name = "text");
        window.Type(form, "text", Keys.Escape);
        window.Until(() => Application.OpenForms.Count == 1, "Escape to close the text");
    }

    private static ToolStripItem Item(WindowDriver window, string name) =>
        WindowDriver.Find<ToolStrip>(window.Main, "toolStripMenu").Items.Find(name, searchAllChildren: true).Single();

    private static void UseLanguage(string code) => Task.Run(async () =>
    {
        var session = await AppSession.LoadAsync().ConfigureAwait(false);
        session.General.Language = code;
        session.SetLanguage(code);
        await session.SaveAsync().ConfigureAwait(false);
    }).GetAwaiter().GetResult();

    private void Forward(params string[] arguments) =>
        Assert.True(SingleInstancePipeServer.TryForward(new InstanceLaunchRequest { Arguments = arguments, WorkingDirectory = _folder }));

    private void Many()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "many"));
        // Large enough to be still working after two presses of the real mouse, which are slower than messages.
        var first = Picture(Path.Combine("many", "n00.png"), 3000);
        for (var index = 1; index < 40; index++)
            File.Copy(first, Path.Combine(_folder, "many", $"n{index:00}.png"));
    }

    private string Picture(string name, uint size)
    {
        var path = Path.Combine(_folder, name);
        using var image = new MagickImage(MagickColors.SteelBlue, size, size);
        using var spot = new MagickImage(MagickColors.Orange, size / 2, size / 2);
        image.Composite(spot, (int)size / 4, (int)size / 4);
        image.Write(path, MagickFormat.Png);
        return path;
    }
}