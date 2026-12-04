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
    private readonly BindingList<ConversionTaskItem> _tasks = [];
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
    private readonly DataGridView _grid = new() { Name = "gridQueue", Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoGenerateColumns = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true, RowHeadersVisible = false, BackgroundColor = Color.FromArgb(7, 27, 46), BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false };
    private readonly Label _queueLabel = new() { Name = "lblQueue", AutoSize = true, ForeColor = Color.White, BackColor = Color.Transparent, Padding = new Padding(6) };
    private readonly Label _hint = new() { Name = "lblHint", AutoSize = true, ForeColor = Color.White, BackColor = Color.FromArgb(210, 7, 27, 46), Padding = new Padding(8) };
    private readonly Label _secondaryHint = new() { Name = "lblSecondaryHint", AutoSize = true, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(210, 7, 27, 46), Padding = new Padding(8) };
    private readonly StatusStrip _status = new() { Name = "statusStrip", Dock = DockStyle.Bottom, SizingGrip = false };
    private readonly ToolStripStatusLabel _statusText = new() { Name = "statusText", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private bool _batchRunning;

    public MainForm(AppSession session)
    {
        _session = session;
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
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
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logo.Dispose();
            BackgroundImage?.Dispose();
            foreach (var task in _tasks)
                task.Cancellation?.Dispose();
            _themeFont?.Dispose();
        }
        base.Dispose(disposing);
    }

    [SuppressMessage("Reliability", "CA2000", Justification = "The form's ToolStrip collections own the inserted separators and dispose them with the form.")]
    private void BuildLayout()
    {
        _appMenu.Image = _logo;
        _appMenu.DropDownItems.AddRange([_settingsMenu, _aboutMenu, new ToolStripSeparator(), _exitMenu]);
        _menu.Items.AddRange([_appMenu, new ToolStripSeparator(), _newTask, _runSequence, _runParallel, _runNow, new ToolStripSeparator(), _removeTask, _cancelTask]);
        _status.Items.Add(_statusText);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTask", DataPropertyName = nameof(ConversionTaskItem.DisplayName), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 48 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colState", DataPropertyName = nameof(ConversionTaskItem.StateText), Width = 150 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colProgress", DataPropertyName = nameof(ConversionTaskItem.ProgressText), Width = 280 });
        _grid.DataSource = _tasks;

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), ColumnCount = 1, RowCount = 4, BackColor = Color.FromArgb(130, 7, 27, 46) };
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
        _runSequence.Click += async (_, _) => await RunSequentialAsync();
        _runParallel.Click += async (_, _) => await RunParallelAsync();
        _removeTask.Click += (_, _) => RemoveSelectedTasks();
        _cancelTask.Click += (_, _) => CancelSelectedTasks();
        _settingsMenu.Click += (_, _) => ShowOptions();
        _aboutMenu.Click += (_, _) => OpenProjectPage();
        _exitMenu.Click += (_, _) => Close();
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                OpenTaskEditor(_grid.Rows[e.RowIndex].DataBoundItem as ConversionTaskItem, runImmediately: false);
        };
        _grid.SelectionChanged += (_, _) => UpdateActionButtons();
        DragEnter += MainDragEnter;
        DragDrop += MainDragDrop;
        _grid.DragEnter += MainDragEnter;
        _grid.DragDrop += MainDragDrop;
        FormClosing += (_, _) =>
        {
            foreach (var task in _tasks)
                task.Cancellation?.Cancel();
        };
    }

    public void ApplyLanguage(CrkwAppTranslation translation)
    {
        WinFormsTranslationBinder.Apply(this, translation);
        ApplyTheme(_session.Visual);
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(8, 38, 60);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        _grid.DefaultCellStyle.BackColor = Color.FromArgb(220, 7, 27, 46);
        _grid.DefaultCellStyle.ForeColor = Color.White;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(20, 100, 145);
        _grid.DefaultCellStyle.SelectionForeColor = Color.White;
        _tasks.ResetBindings();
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

        var parsed = CommandLine.Parse(arguments);
        if (parsed.Error is not null)
        {
            ShowMessage("MainForm.$messages.invalidLaunch", parsed.Error);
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

        switch (parsed.Action)
        {
            case RequestedAction.Convert when parsed.Options.Inputs.Count > 0:
                AddTask(parsed.Options);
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
                ShowLongText($"ImgToIcon {_session.ApplicationAssembly.GetName().Version?.ToString(3) ?? "1.0.0"}");
                break;
            case RequestedAction.Menu:
                break;
        }
    }

    private void OpenTaskEditor(ConversionTaskItem? task, bool runImmediately)
    {
        if (task?.State == ConversionTaskState.Running)
            return;
        var options = task is null ? null : CloneOptions(task.Options);
        using var editor = new TaskEditorForm(_session, options);
        if (editor.ShowDialog(this) != DialogResult.OK || editor.Options is null)
            return;

        if (runImmediately || editor.RunImmediately)
            _ = RunImmediatelyAsync(editor.Options);
        else if (task is not null && task.State == ConversionTaskState.Pending)
        {
            task.Options = editor.Options;
            task.DisplayName = GetTaskName(editor.Options);
            _tasks.ResetBindings();
        }
        else
            AddTask(editor.Options);
    }

    private void ShowOptions()
    {
        using var options = new OptionsForm(_session);
        if (options.ShowDialog(this) == DialogResult.OK)
        {
            ApplyLanguage(_session.CurrentTranslation);
            _statusText.Text = _session.Localize("MainForm.$messages.settingsSaved", "Settings saved.");
        }
    }

    private void OpenProjectPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(ProjectUrl) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            ShowMessage("MainForm.$messages.openLinkFailed", exception.Message);
        }
    }

    private void AddTask(ConversionOptions options)
    {
        _tasks.Add(new ConversionTaskItem(options, _session));
        UpdateActionButtons();
    }

    private async Task RunSequentialAsync()
    {
        if (_batchRunning)
            return;
        _batchRunning = true;
        UpdateActionButtons();
        try
        {
            foreach (var task in _tasks.Where(item => item.State == ConversionTaskState.Pending).ToArray())
                await ExecuteTaskAsync(task);
        }
        finally
        {
            _batchRunning = false;
            UpdateActionButtons();
        }
    }

    private async Task RunParallelAsync()
    {
        if (_batchRunning)
            return;
        _batchRunning = true;
        UpdateActionButtons();
        using var semaphore = new SemaphoreSlim(Math.Clamp(_session.Behavior.MaximumParallelTasks, 1, 16));
        try
        {
            var tasks = _tasks.Where(item => item.State == ConversionTaskState.Pending).ToArray();
            await Task.WhenAll(tasks.Select(async task =>
            {
                await semaphore.WaitAsync();
                try
                {
                    await ExecuteTaskAsync(task);
                }
                finally
                {
                    semaphore.Release();
                }
            }));
        }
        finally
        {
            _batchRunning = false;
            UpdateActionButtons();
        }
    }

    private async Task RunImmediatelyAsync(ConversionOptions options)
    {
        var task = new ConversionTaskItem(options, _session);
        _tasks.Add(task);
        await ExecuteTaskAsync(task);
    }

    [SuppressMessage("Design", "CA1031", Justification = "Conversion failures are isolated to the row so the queue and UI remain usable.")]
    private async Task ExecuteTaskAsync(ConversionTaskItem task)
    {
        task.State = ConversionTaskState.Running;
        task.Completed = 0;
        task.Total = 0;
        task.Cancellation?.Dispose();
        task.Cancellation = new CancellationTokenSource();
        RefreshTask(task);
        SetStatus(string.Format(System.Globalization.CultureInfo.CurrentCulture,
            _session.Localize("MainForm.$values.runningTask", "Converting {0}…"), task.DisplayName));

        var progress = new Progress<ConversionProgress>(update =>
        {
            task.Completed = update.Completed;
            task.Total = update.Total;
            task.LastInput = Path.GetFileName(update.Result.InputPath);
            RefreshTask(task);
        });
        try
        {
            var summary = await ImgToIconConverter.ConvertAsync(task.Options, progress, task.Cancellation.Token);
            task.State = summary.Failed > 0 ? ConversionTaskState.Failed : ConversionTaskState.Completed;
            task.Completed = summary.Results.Count;
            task.Total = summary.Results.Count;
            task.Error = summary.Results.FirstOrDefault(result => !result.Succeeded)?.Error;
            SetStatus(string.Format(System.Globalization.CultureInfo.CurrentCulture,
                _session.Localize("MainForm.$values.completedSummary", "Completed: {0}; failed: {1}."), summary.Succeeded, summary.Failed));
        }
        catch (OperationCanceledException)
        {
            task.State = ConversionTaskState.Canceled;
            SetStatus(_session.Localize("MainForm.$values.canceled", "Conversion canceled."));
        }
        catch (Exception exception)
        {
            task.State = ConversionTaskState.Failed;
            task.Error = exception.Message;
            SetStatus(exception.Message);
        }
        finally
        {
            RefreshTask(task);
        }
    }

    private void RemoveSelectedTasks()
    {
        foreach (var task in _grid.SelectedRows.Cast<DataGridViewRow>()
                     .Select(row => row.DataBoundItem as ConversionTaskItem)
                     .Where(task => task is not null && task.State != ConversionTaskState.Running)
                     .Cast<ConversionTaskItem>().ToArray())
        {
            _tasks.Remove(task);
            task.Cancellation?.Dispose();
        }
        UpdateActionButtons();
    }

    private void CancelSelectedTasks()
    {
        foreach (var task in _grid.SelectedRows.Cast<DataGridViewRow>()
                     .Select(row => row.DataBoundItem as ConversionTaskItem)
                     .Where(task => task is { State: ConversionTaskState.Running })
                     .Cast<ConversionTaskItem>())
            task.Cancellation?.Cancel();
    }

    private void MainDragEnter(object? sender, DragEventArgs e) =>
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;

    private void MainDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;
        var options = _session.CreateDefaultConversionOptions();
        options.Inputs.AddRange(paths);
        AddTask(options);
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
        _runSequence.Enabled = !_batchRunning && _tasks.Any(task => task.State == ConversionTaskState.Pending);
        _runParallel.Enabled = _runSequence.Enabled;
        var selected = _grid.SelectedRows.Cast<DataGridViewRow>()
            .Select(row => row.DataBoundItem as ConversionTaskItem)
            .Where(task => task is not null).Cast<ConversionTaskItem>().ToArray();
        _removeTask.Enabled = selected.Any(task => task.State != ConversionTaskState.Running);
        _cancelTask.Enabled = selected.Any(task => task.State == ConversionTaskState.Running);
    }

    private void RefreshTask(ConversionTaskItem task)
    {
        var index = _tasks.IndexOf(task);
        if (index >= 0)
            _tasks.ResetItem(index);
        UpdateActionButtons();
    }

    private void SetStatus(string message) => _statusText.Text = message;

    private void ApplyTheme(VisualSettings settings)
    {
        var replacement = ThemeApplier.Apply(this, settings);
        _themeFont?.Dispose();
        _themeFont = replacement;
    }

    private void ShowMessage(string target, string fallback)
    {
        MessageBox.Show(this, _session.Localize(target, fallback), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowLongText(string text)
    {
        using var dialog = new Form
        {
            Text = Text,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(780, 600),
            MinimizeBox = false,
            MaximizeBox = true
        };
        var body = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = text };
        dialog.Controls.Add(body);
        using var dialogFont = ThemeApplier.Apply(dialog, _session.Visual);
        dialog.ShowDialog(this);
    }

    private static ConversionOptions CloneOptions(ConversionOptions source)
    {
        var clone = new ConversionOptions
        {
            Format = source.Format,
            OutputDirectory = source.OutputDirectory,
            IconSizes = [.. source.IconSizes],
            Width = source.Width,
            Height = source.Height,
            Quality = source.Quality,
            Background = source.Background,
            FitMode = source.FitMode,
            Suffix = source.Suffix,
            Overwrite = source.Overwrite,
            Recursive = source.Recursive,
            Quiet = source.Quiet
        };
        clone.Inputs.AddRange(source.Inputs);
        return clone;
    }

    private static string GetTaskName(ConversionOptions options)
    {
        if (options.Inputs.Count == 1)
            return Path.GetFileName(options.Inputs[0].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0} inputs", options.Inputs.Count);
    }

    private sealed class ConversionTaskItem
    {
        private readonly AppSession _session;

        public ConversionTaskItem(ConversionOptions options, AppSession session)
        {
            Options = options;
            _session = session;
            DisplayName = GetTaskName(options);
        }

        public ConversionOptions Options { get; set; }
        public string DisplayName { get; set; }
        public ConversionTaskState State { get; set; }
        public int Completed { get; set; }
        public int Total { get; set; }
        public string? LastInput { get; set; }
        public string? Error { get; set; }
        public CancellationTokenSource? Cancellation { get; set; }
        public string StateText => State switch
        {
            ConversionTaskState.Pending => _session.Localize("MainForm.$values.task.pending", "Pending"),
            ConversionTaskState.Running => _session.Localize("MainForm.$values.task.running", "Running"),
            ConversionTaskState.Completed => _session.Localize("MainForm.$values.task.completed", "Completed"),
            ConversionTaskState.Failed => _session.Localize("MainForm.$values.task.failed", "Failed"),
            ConversionTaskState.Canceled => _session.Localize("MainForm.$values.task.canceled", "Canceled"),
            _ => string.Empty
        };
        public string ProgressText => State switch
        {
            ConversionTaskState.Pending => string.Empty,
            _ when !string.IsNullOrEmpty(Error) => Error,
            _ when Total > 0 => string.IsNullOrEmpty(LastInput) ? $"{Completed}/{Total}" : $"{Completed}/{Total} · {LastInput}",
            _ => string.Empty
        };
    }

    private enum ConversionTaskState
    {
        Pending,
        Running,
        Completed,
        Failed,
        Canceled
    }
}
