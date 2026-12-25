using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI;
using CroketWorld.ImgToIconGUI.Forms;
using CroketWorld.ImgToIconGUI.Localization;
using System.Reflection;

namespace ImgToIconGUI.Tests;

public sealed class WinFormsFlowTests
{
    [Fact]
    public async Task ReportFormShowsLocalizedMessageEditableTemplateAndIssueLink()
    {
        await RunOnStaAsync(() =>
        {
            const string issueUrl = "https://github.com/croketworld/ImgToIcon/issues/new";
            using var form = new ReportErrorForm("Localized user message", "exception message", "full exception details", issueUrl, "1.2.3", (_, fallback) => fallback);
            var message = Find<Label>(form, "lblMessage");
            var template = Find<TextBox>(form, "txtReportTemplate");
            var link = Find<LinkLabel>(form, "linkReport");

            Assert.Equal("Localized user message", message.Text);
            Assert.True(template.Multiline);
            Assert.Equal(ScrollBars.Both, template.ScrollBars);
            Assert.True(template.ReadOnly is false);
            Assert.Contains("## Exception details", template.Text, StringComparison.Ordinal);
            Assert.Contains("exception message", template.Text, StringComparison.Ordinal);
            Assert.Contains("full exception details", template.Text, StringComparison.Ordinal);
            Assert.Contains("1.2.3", template.Text, StringComparison.Ordinal);
            Assert.Equal(issueUrl, link.Links[0].LinkData);
        });
    }

    [Fact]
    public async Task TranslationBinderAppliesFormAndNestedControlText()
    {
        await RunOnStaAsync(() =>
        {
            using var form = new Form { Name = "ProbeForm", Text = "Old title" };
            var panel = new Panel();
            var label = new Label { Name = "lblStatus", Text = "Old status" };
            panel.Controls.Add(label);
            form.Controls.Add(panel);
            var translation = new CrkwAppTranslation();
            translation.Texts.Add(new CrkwAppTranslationText
            {
                Text = "New title",
                Elements = [with(["ProbeForm.$form.Text"])]
            });
            translation.Texts.Add(new CrkwAppTranslationText
            {
                Text = "Ready",
                Elements = [with(["ProbeForm.lblStatus.Text"])]
            });
            translation.Texts.Add(new CrkwAppTranslationText
            {
                Text = "Ignored",
                Elements = [with(["OtherForm.lblStatus.Text", "ProbeForm.lblStatus.Width"])]
            });

            WinFormsTranslationBinder.Apply(form, translation);

            Assert.Equal("New title", form.Text);
            Assert.Equal("Ready", label.Text);
            Assert.Equal("Ready", WinFormsTranslationBinder.GetText(translation, "ProbeForm.lblStatus.Text", "fallback"));
            Assert.Equal("fallback", WinFormsTranslationBinder.GetText(translation, "missing", "fallback"));
        });
    }

    [Fact]
    public async Task EmbeddedImagesAndTaskEditorCanBeLoaded()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            var assembly = typeof(MainForm).Assembly;
            using var bitmap = ResourceImages.LoadBitmap(assembly, "ImgToIconGUI.Assets.imgtoicon-logo.png");
            using var icon = ResourceImages.LoadIcon(assembly, "ImgToIconGUI.Assets.imgtoicon-logo.ico");
            Assert.Equal(512, bitmap.Width);
            Assert.True(icon.Handle != IntPtr.Zero);

            using var editor = new TaskEditorForm(session);
            Assert.Equal("TaskEditorForm", editor.Name);
            Assert.NotNull(Find<ComboBox>(editor, "comboFormat"));
            Assert.NotNull(Find<Button>(editor, "btnRunNow"));
            editor.ApplyLanguage(session.CurrentTranslation);
        });
    }

    [Fact]
    public async Task OptionsFormOpensWithAllSectionsAndHighContrastControls()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            using var form = new OptionsForm(session);
            var tabs = Find<TabControl>(form, "tabsOptions");
            Assert.Equal(3, tabs.TabPages.Count);
            Assert.Equal(TabAlignment.Left, tabs.Alignment);
            Assert.Equal("dark", session.Visual.Theme);
            Assert.Equal(Color.FromArgb(236, 237, 239), Find<Label>(form, "lblLanguage").ForeColor);
            Assert.Equal(Color.FromArgb(16, 163, 127), Find<Button>(form, "btnSecondaryColor").BackColor);
            Assert.NotNull(Find<ComboBox>(form, "comboDefaultFormat"));
            Assert.NotNull(Find<Button>(form, "btnSave"));
        });
    }

    [Fact]
    public async Task MainMenuDisplaysTheOptionsDialog()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            using var mainForm = new MainForm(session);
            mainForm.Show();
            Application.DoEvents();

            var settingsMenu = typeof(MainForm).GetField("_settingsMenu", BindingFlags.Instance | BindingFlags.NonPublic);
            var settingsItem = Assert.IsType<ToolStripMenuItem>(settingsMenu?.GetValue(mainForm));
            var dialogWasShown = false;
            using var appMenu = Assert.IsType<ToolStripDropDownButton>(typeof(MainForm).GetField("_appMenu", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(mainForm));
            using var timer = new System.Windows.Forms.Timer { Interval = 1000 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var optionsForm = Application.OpenForms.OfType<OptionsForm>().SingleOrDefault();
                dialogWasShown = optionsForm is { Visible: true };
                optionsForm?.Close();
            };
            timer.Start();

            appMenu.ShowDropDown();
            Application.DoEvents();
            settingsItem.PerformClick();

            Assert.True(dialogWasShown, "The Options command should display its tabbed settings dialog.");
        });
    }

    [Fact]
    public async Task LaunchArgumentsAreResolvedAndAddedToThePrimaryQueue()
    {
        var session = await AppSession.LoadAsync();
        var sourceDirectory = Path.Combine(Path.GetTempPath(), $"ImgToIcon.Launch.{Guid.NewGuid():N}");
        await RunOnStaAsync(() =>
        {
            using var form = new MainForm(session);
            form.EnqueueLaunchRequest(["--format", "png", "--output-dir", "out", "relative.png"], activateOnly: false, workingDirectory: sourceDirectory);

            var queue = Assert.IsType<ConversionQueue>(typeof(MainForm).GetField("_queue", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form));
            var options = Assert.Single(queue.Items).Options;
            Assert.Equal("png", options.Format);
            Assert.Equal(Path.GetFullPath(Path.Combine(sourceDirectory, "relative.png")), options.Inputs.Single());
            Assert.Equal(Path.GetFullPath(Path.Combine(sourceDirectory, "out")), options.OutputDirectory);
        });
    }

    [Fact]
    public async Task TheTaskEditorKeepsTheSvgSettings()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            var initial = new ConversionOptions { Format = "svg", SvgMode = SvgMode.Embed, SvgColours = 8 };
            initial.Inputs.Add("logo.png");
            using var editor = new TaskEditorForm(session, initial);
            editor.Show();
            Application.DoEvents();
            var mode = Find<ComboBox>(editor, "comboSvgMode");
            var colours = Find<NumericUpDown>(editor, "numSvgColours");
            Assert.True(mode.Enabled);
            Assert.False(colours.Enabled);

            mode.SelectedIndex = 0;
            Assert.True(colours.Enabled);
            colours.Value = 12;
            Find<Button>(editor, "btnQueue").PerformClick();

            Assert.Equal((SvgMode.Trace, 12), (editor.Options!.SvgMode, editor.Options.SvgColours));
        });
    }

    [Fact]
    public async Task EveryControlHasTextInBothLanguages()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            foreach (var translation in session.Translations)
            {
                using var editor = new TaskEditorForm(session);
                editor.ApplyLanguage(translation);
                AssertHasText(editor);
            }

            using var options = new OptionsForm(session);
            AssertHasText(options);
        });
    }

    [Fact]
    public async Task ApplyingTheSameThemeAgainKeepsTheFontUsable()
    {
        await RunOnStaAsync(() =>
        {
            using var form = new Form();
            using var label = new Label { Text = "Text", AutoSize = true };
            form.Controls.Add(label);
            var settings = new VisualSettings();
            var font = ThemeApplier.Apply(form, settings);
            Assert.Same(font, ThemeApplier.Apply(form, settings, font));
            form.Show();
            settings.FontSize = 14;
            using var larger = ThemeApplier.Apply(form, settings, font);
            Assert.Equal(14, label.Font.Size);
            Assert.True(label.PreferredHeight > 0);
            form.Close();
        });
    }

    [Fact]
    public async Task TheLaunchArgumentsChooseTheLanguageAndTheLog()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            session.SetLanguage("es");
            using var form = new MainForm(session);
            form.EnqueueLaunchRequest(["--lang", "en", "--log", "a.log", "a.png"], activateOnly: false, workingDirectory: Path.GetTempPath());

            var queue = Assert.IsType<ConversionQueue>(typeof(MainForm).GetField("_queue", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form));
            Assert.Equal(Path.Combine(Path.GetTempPath(), "a.log"), Assert.Single(queue.Items).Options.LogPath);
            Assert.Equal("en", session.CurrentTranslation.LanguageCode);
            Assert.Equal(session.Localize("MainForm.lblQueue.Text", ""), Find<Label>(form, "lblQueue").Text);
        });
    }

    [Fact]
    public async Task EditingATaskKeepsItsLog()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            var initial = new ConversionOptions { LogPath = "a.log" };
            initial.Inputs.Add("logo.png");
            using var editor = new TaskEditorForm(session, initial);
            editor.Show();
            Find<Button>(editor, "btnQueue").PerformClick();

            Assert.Equal("a.log", editor.Options!.LogPath);
        });
    }

    [Fact]
    public async Task ChangingTheLanguageKeepsTheOptionsNotSavedYet()
    {
        var session = await AppSession.LoadAsync();
        await RunOnStaAsync(() =>
        {
            using var form = new OptionsForm(session);
            form.Show();
            var theme = Find<ComboBox>(form, "comboTheme");
            var fit = Find<ComboBox>(form, "comboDefaultFit");
            var language = Find<ComboBox>(form, "comboLanguage");
            theme.SelectedIndex = 1;
            fit.SelectedIndex = 2;

            language.SelectedIndex = language.SelectedIndex == 0 ? 1 : 0;

            Assert.Equal((1, 2), (theme.SelectedIndex, fit.SelectedIndex));
        });
    }

    private static void AssertHasText(Control root)
    {
        foreach (Control control in root.Controls)
        {
            if (control is Label or Button or CheckBox && control.Tag as string != "color-swatch")
                Assert.False(string.IsNullOrWhiteSpace(control.Text), control.Name);
            if (control is not NumericUpDown)
                AssertHasText(control);
        }
    }

    private static T Find<T>(Control root, string name) where T : Control =>
        root.Controls.Find(name, searchAllChildren: true).OfType<T>().Single();

    private static Task RunOnStaAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
#pragma warning disable CA1031 // No capture tipos de excepción generales.
            try
            {
                // An error while drawing must fail the test, not open a dialog.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
#pragma warning restore CA1031 // No capture tipos de excepción generales.
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
