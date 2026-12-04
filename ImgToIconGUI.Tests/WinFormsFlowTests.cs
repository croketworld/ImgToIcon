using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI;
using CroketWorld.ImgToIconGUI.Forms;
using CroketWorld.ImgToIconGUI.Localization;
using System.Reflection;

namespace CroketWorld.ImgToIconGUI.Tests;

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
                Elements = new System.Collections.ObjectModel.Collection<string>(["ProbeForm.$form.Text"])
            });
            translation.Texts.Add(new CrkwAppTranslationText
            {
                Text = "Ready",
                Elements = new System.Collections.ObjectModel.Collection<string>(["ProbeForm.lblStatus.Text"])
            });
            translation.Texts.Add(new CrkwAppTranslationText
            {
                Text = "Ignored",
                Elements = new System.Collections.ObjectModel.Collection<string>(["OtherForm.lblStatus.Text", "ProbeForm.lblStatus.Width"])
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
    public async Task LaunchArgumentsAreResolvedAndAddedToThePrimaryQueue()
    {
        var session = await AppSession.LoadAsync();
        var sourceDirectory = Path.Combine(Path.GetTempPath(), $"ImgToIcon.Launch.{Guid.NewGuid():N}");
        await RunOnStaAsync(() =>
        {
            using var form = new MainForm(session);
            form.EnqueueLaunchRequest(["--format", "png", "--output-dir", "out", "relative.png"], activateOnly: false, workingDirectory: sourceDirectory);

            var tasksField = typeof(MainForm).GetField("_tasks", BindingFlags.Instance | BindingFlags.NonPublic);
            var tasks = Assert.IsAssignableFrom<System.Collections.ICollection>(tasksField?.GetValue(form));
            var task = Assert.Single(tasks.Cast<object>());
            var options = Assert.IsType<ConversionOptions>(task.GetType().GetProperty("Options")?.GetValue(task));
            Assert.Equal("png", options.Format);
            Assert.Equal(Path.GetFullPath(Path.Combine(sourceDirectory, "relative.png")), options.Inputs.Single());
            Assert.Equal(Path.GetFullPath(Path.Combine(sourceDirectory, "out")), options.OutputDirectory);
        });
    }

    private static T Find<T>(Control root, string name) where T : Control =>
        root.Controls.Find(name, searchAllChildren: true).OfType<T>().Single();

    private static Task RunOnStaAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
