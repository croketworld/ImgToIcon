using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;
using ImgToIconConverter = CroketWorld.ImgToIcon.ImageConverter;
using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI.Localization;

namespace CroketWorld.ImgToIconGUI.Forms;

[SuppressMessage("Reliability", "CA2007", Justification = "WinForms event continuations must return to the UI thread to update controls safely.")]
[SuppressMessage("Reliability", "CA2213", Justification = "Controls and toolstrip items are owned and disposed by their parent form and container collections.")]
internal sealed class MainForm : Form
{
    private const string ProjectUrl = "https://github.com/croketworld/ImgToIcon/tree/master";
    private readonly AppSession _session;
    private readonly ConversionQueue _queue;
    private bool _isClosing;
    private readonly Bitmap _logo;
    private Font? _themeFont;
    private readonly ToolStrip _menu = new() { Name = "toolStripMenu", GripStyle = ToolStripGripStyle.Hidden, RenderMode = ToolStripRenderMode.System, Dock = DockStyle.Top };
    private readonly ToolStripDropDownButton _appMenu = new() { Name = "menuApp", DisplayStyle = ToolStripItemDisplayStyle.ImageAndText };
    private readonly ToolStripMenuItem _settingsMenu = new("Settings") { Name = "menuConfiguration" };
    private readonly ToolStripMenuItem _aboutMenu = new("About") { Name = "menuAbout" };
    private readonly ToolStripMenuItem _exitMenu = new("Exit") { Name = "menuExit" };
    private readonly ToolStripButton _newTask = new("New task…") { Name = "btnNewTask" };
    private readonly ToolStripButton _runSequence = new("Run in order") { Name = "btnRunSequence" };
    private readonly ToolStripButton _runParallel = new("Run in parallel") { Name = "btnRunParallel" };
    private readonly ToolStripButton _runNow = new("Run now…") { Name = "btnRunNow" };
    private readonly ToolStripButton _removeTask = new("Remove task") { Name = "btnRemoveTask" };
    private readonly ToolStripButton _cancelTask = new("Cancel") { Name = "btnCancelTask" };
    private readonly DataGridView _grid = new() { Name = "gridQueue", Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true, RowHeadersVisible = false, BackgroundColor = Color.FromArgb(37, 38, 41), BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false };
    private readonly Label _queueLabel = new() { Name = "lblQueue", AutoSize = true, ForeColor = Color.White, BackColor = Color.Transparent, Padding = new Padding(6) };
    private readonly Label _hint = new() { Name = "lblHint", AutoSize = true, ForeColor = Color.White, BackColor = Color.FromArgb(37, 38, 41), Padding = new Padding(8) };
    private readonly Label _secondaryHint = new() { Name = "lblSecondaryHint", AutoSize = true, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(37, 38, 41), Padding = new Padding(8) };
    private readonly StatusStrip _status = new() { Name = "statusStrip", Dock = DockStyle.Bottom, SizingGrip = false };
    private readonly ToolStripStatusLabel _statusText = new() { Name = "statusText", Spring = true, TextAlign = ContentAlignment.MiddleLeft };

    public MainForm(AppSession session)
    {
        _session = session;
        _queue = new ConversionQueue(session);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        ThemeApplier.BeginLayout(this);
        MinimumSize = new Size(900, 600);
        Size = new Size(1240, 820);
        AllowDrop = true;
        _logo = ResourceImages.LoadBitmap(session.ApplicationAssembly, "ImgToIconGUI.Assets.imgtoicon-logo.png");
        BackgroundImage = ResourceImages.LoadBitmap(session.ApplicationAssembly, "ImgToIconGUI.Assets.ImgToIconWelcome.png");
        BackgroundImageLayout = ImageLayout.Zoom;
        Icon = ResourceImages.LoadIcon(session.ApplicationAssembly, "ImgToIconGUI.Assets.imgtoicon-logo.ico");
        BuildLayout();
        ApplyLanguage(session.CurrentTranslation);
        ApplyTheme(session.Visual);
        ThemeApplier.EndLayout(this);
    }

    protected override void Dispose(bool disposing)
    {
        // The controls still use the images and the font while they are released.
        var background = disposing ? BackgroundImage : null;
        base.Dispose(disposing);
        if (!disposing)
            return;
        _logo.Dispose();
        background?.Dispose();
        _queue.Dispose();
        _themeFont?.Dispose();
    }

    [SuppressMessage("Reliability", "CA2000", Justification = "The form's ToolStrip collections own the inserted separators and dispose them with the form.")]
    private void BuildLayout()
    {
        _appMenu.Image = _logo;
        _appMenu.DropDownItems.AddRange([_settingsMenu, _aboutMenu, new ToolStripSeparator(), _exitMenu]);
        _menu.Items.AddRange([_appMenu, new ToolStripSeparator(), _newTask, _runSequence, _runParallel, _runNow, new ToolStripSeparator(), _removeTask, _cancelTask]);
        _status.Items.Add(_statusText);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTask", DataPropertyName = nameof(ConversionTaskItem.TaskText), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 48 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colState", DataPropertyName = nameof(ConversionTaskItem.StateText), Width = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colProgress", DataPropertyName = nameof(ConversionTaskItem.ProgressText), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 52 });
        _grid.DataSource = _queue.Items;

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent, Tag = "show-background-image" };
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var hints = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
        hints.Controls.Add(_hint);
        hints.Controls.Add(_secondaryHint);
        content.Controls.Add(_queueLabel, 0, 0);
        content.Controls.Add(hints, 0, 1);
        content.Controls.Add(_grid, 0, 2);
        Controls.Add(content);
        Controls.Add(_status);
        Controls.Add(_menu);

        _newTask.Click += (_, _) => OpenTaskEditor(null, runImmediately: false);
        _runNow.Click += (_, _) => OpenTaskEditor(null, runImmediately: true);
        _runSequence.Click += async (_, _) => await _queue.RunInOrderAsync();
        _runParallel.Click += async (_, _) => await _queue.RunInParallelAsync();
        _removeTask.Click += (_, _) => _queue.Remove(SelectedTasks());
        _cancelTask.Click += (_, _) => ConversionQueue.Cancel(SelectedTasks());
        _settingsMenu.Click += (_, _) => ShowOptions();
        _aboutMenu.Click += (_, _) => OpenPage(ProjectUrl);
        _exitMenu.Click += (_, _) => Close();
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OpenTaskEditor(_grid.Rows[e.RowIndex].DataBoundItem as ConversionTaskItem, runImmediately: false);
        };
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
                _queue.Remove(SelectedTasks());
            else if (e.KeyCode == Keys.Enter && _grid.CurrentRow?.DataBoundItem is ConversionTaskItem task)
                OpenTaskEditor(task, runImmediately: false);
            else
                return;
            e.Handled = true;
        };
        _grid.SelectionChanged += (_, _) => UpdateActionButtons();
        DragEnter += MainDragEnter;
        DragDrop += MainDragDrop;
        _grid.DragEnter += MainDragEnter;
        _grid.DragDrop += MainDragDrop;
        _queue.Changed += (_, _) => UpdateActionButtons();
        _queue.StatusChanged += (_, text) => SetStatus(text);
        FormClosing += StopBeforeClosing;
    }

    // The image in progress finishes or is undone before the window closes, so that no half-written file is left.
    private void StopBeforeClosing(object? sender, FormClosingEventArgs e)
    {
        _queue.Stop();
        if (!_queue.IsRunning || e.CloseReason is CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing)
            return;
        e.Cancel = true;
        if (_isClosing)
            return;
        _isClosing = true;
        _queue.Changed += (_, _) =>
        {
            if (!_queue.IsRunning && IsHandleCreated)
                BeginInvoke(Close);
        };
    }

    public void ApplyLanguage(CrkwAppTranslation translation)
    {
        WinFormsTranslationBinder.Apply(this, translation);
        ApplyTheme(_session.Visual);
        _queue.Items.ResetBindings();
        UpdateActionButtons();
    }

    public void HandleLaunchRequest(string[] arguments, bool activateOnly, string? workingDirectory = null)
    {
        ActivateWindow();
        EnqueueLaunchRequest(arguments, activateOnly, workingDirectory);
    }

    internal void EnqueueLaunchRequest(string[] arguments, bool activateOnly, string? workingDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (activateOnly || arguments.Length == 0)
            return;

        var culture = System.Globalization.CultureInfo.CurrentUICulture;
        var parsed = CommandLine.Parse(arguments);
        // --lang changes the language of the process, and the window follows it.
        if (!culture.Equals(System.Globalization.CultureInfo.CurrentUICulture))
        {
            _session.SetLanguage(Local.IsSpanish ? "es" : "en");
            ApplyLanguage(_session.CurrentTranslation);
        }

        if (parsed.Error is not null)
        {
            ShowMessage("MainForm.$messages.invalidLaunch", "The task is not valid.", parsed.Error);
            return;
        }

        var sourceDirectory = Path.GetFullPath(workingDirectory ?? Environment.CurrentDirectory);
        for (var index = 0; index < parsed.Options.Inputs.Count; index++)
        {
            if (!Path.IsPathRooted(parsed.Options.Inputs[index]))
                parsed.Options.Inputs[index] = Path.GetFullPath(parsed.Options.Inputs[index], sourceDirectory);
        }
        if (!string.IsNullOrWhiteSpace(parsed.Options.OutputDirectory) && !Path.IsPathRooted(parsed.Options.OutputDirectory))
            parsed.Options.OutputDirectory = Path.GetFullPath(parsed.Options.OutputDirectory, sourceDirectory);
        if (parsed.Options.LogPath is { } log)
            parsed.Options.LogPath = Path.GetFullPath(log, sourceDirectory);

        switch (parsed.Action)
        {
            case RequestedAction.Convert when parsed.Options.Inputs.Count > 0:
                _queue.Add(parsed.Options);
                SetStatus(_session.Localize("MainForm.$messages.addedToQueue", "Task added to the queue."));
                break;
            case RequestedAction.Convert:
                ShowMessage("MainForm.$messages.emptyLaunch", "No image paths were supplied.");
                break;
            case RequestedAction.Help:
                ShowLongText(ImgToIconConverter.GetHelpText());
                break;
            case RequestedAction.Formats:
                ShowLongText(ImgToIconConverter.GetFormatsText());
                break;
            case RequestedAction.Version:
                ShowLongText($"ImgToIcon {_session.ApplicationAssembly.GetName().Version?.ToString(3) ?? "0.0.1"}");
                break;
            case RequestedAction.Support:
                OpenPage(CrkwExceptionsHandler.ReportUrl);
                break;
            case RequestedAction.Menu:
                break;
        }
    }

    private void OpenTaskEditor(ConversionTaskItem? task, bool runImmediately)
    {
        if (task?.State == ConversionTaskState.Running)
            return;
        var options = task is null ? null : task.Options.Clone();
        using var editor = new TaskEditorForm(_session, options, isEditing: task?.State == ConversionTaskState.Pending, runByDefault: runImmediately);
        if (editor.ShowDialog(this) != DialogResult.OK || editor.Options is null)
            return;

        // A task that has not started is changed, not duplicated.
        var item = task is not null && _queue.TryUpdate(task, editor.Options) ? task : _queue.Add(editor.Options);
        if (runImmediately || editor.RunImmediately)
            _ = _queue.RunAsync(item);
    }

    private void ShowOptions()
    {
        using var options = new OptionsForm(_session);
        var resultDialog = options.ShowDialog(this);
        if (resultDialog == DialogResult.OK)
        {
            ApplyLanguage(_session.CurrentTranslation);
            ApplyTheme(_session.Visual);
            _statusText.Text = _session.Localize("MainForm.$messages.settingsSaved", "Settings saved.");
        }
    }

    private void OpenPage(string address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            ShowMessage("MainForm.$messages.openLinkFailed", "The link could not be opened.", exception.Message);
        }
    }

    private ConversionTaskItem[] SelectedTasks() =>
        _grid.SelectedRows.Cast<DataGridViewRow>().Select(static row => row.DataBoundItem).OfType<ConversionTaskItem>().ToArray();

    private void MainDragEnter(object? sender, DragEventArgs e) =>
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;

    private void MainDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;
        var options = _session.CreateDefaultConversionOptions();
        options.Inputs.AddRange(paths);
        _queue.Add(options);
        SetStatus(_session.Localize("MainForm.$messages.addedToQueue", "Task added to the queue."));
    }

    private void ActivateWindow()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Show();
        Activate();
        BringToFront();
    }

    private void UpdateActionButtons()
    {
        _runSequence.Enabled = _queue.CanRun;
        _runParallel.Enabled = _queue.CanRun;
        var selected = SelectedTasks();
        _removeTask.Enabled = selected.Any(static task => task.State != ConversionTaskState.Running);
        _cancelTask.Enabled = selected.Any(static task => task.State == ConversionTaskState.Running);
    }

    private void SetStatus(string message) => _statusText.Text = message;

    private void ApplyTheme(VisualSettings settings)
    {
        _themeFont = ThemeApplier.Apply(this, settings, _themeFont);
    }

    private void ShowMessage(string target, string fallback, string? detail = null)
    {
        var message = _session.Localize(target, fallback);
        MessageBox.Show(this, detail is null ? message : $"{message}\n\n{detail}", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowLongText(string text)
    {
        using var dialog = new Form
        {
            Text = Text,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = true,
            ShowInTaskbar = false,
            KeyPreview = true
        };
        ThemeApplier.BeginLayout(dialog);
        dialog.Size = new Size(780, 600);
        var body = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = text };
        dialog.Controls.Add(body);
        var dialogFont = ThemeApplier.Apply(dialog, _session.Visual);
        // The columns of the help need letters of the same width.
        var bodyFont = new Font(FontFamily.GenericMonospace, dialogFont.Size);
        body.Font = bodyFont;
        body.Select(0, 0);
        ThemeApplier.EndLayout(dialog);
        dialog.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                dialog.Close();
        };
        dialog.Disposed += (_, _) =>
        {
            bodyFont.Dispose();
            dialogFont.Dispose();
        };
        dialog.ShowDialog(this);
    }

}
