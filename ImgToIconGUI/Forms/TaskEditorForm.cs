using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI.Localization;
using System.Diagnostics.CodeAnalysis;
using ImgToIconConverter = CroketWorld.ImgToIcon.ImageConverter;

namespace CroketWorld.ImgToIconGUI.Forms;

[SuppressMessage("Reliability", "CA2213", Justification = "Child controls are owned and disposed by the form's nested Control collections.")]
internal sealed class TaskEditorForm : Form
{
    private readonly AppSession _session;
    private Font? _themeFont;
    private readonly ListBox _inputs = new() { Name = "lstInputs", Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended, HorizontalScrollbar = true };
    private readonly ComboBox _format = new() { Name = "comboFormat", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox _outputDirectory = new() { Name = "txtOutputDirectory", Dock = DockStyle.Fill };
    private readonly TextBox _width = new() { Name = "txtWidth", Dock = DockStyle.Fill };
    private readonly TextBox _height = new() { Name = "txtHeight", Dock = DockStyle.Fill };
    private readonly TextBox _iconSizes = new() { Name = "txtIconSizes", Dock = DockStyle.Fill };
    private readonly ComboBox _fit = new() { Name = "comboFit", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly NumericUpDown _quality = new() { Name = "numQuality", Minimum = 1, Maximum = 100, Dock = DockStyle.Left, Width = 100 };
    private readonly ComboBox _svgMode = new() { Name = "comboSvgMode", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly NumericUpDown _svgColours = new() { Name = "numSvgColours", Minimum = 2, Maximum = 256, Dock = DockStyle.Left, Width = 100 };
    private string? _logPath;
    private readonly TextBox _background = new() { Name = "txtBackground", Dock = DockStyle.Fill };
    private readonly TextBox _suffix = new() { Name = "txtSuffix", Dock = DockStyle.Fill };
    private readonly CheckBox _overwrite = new() { Name = "chkOverwrite", AutoSize = true };
    private readonly CheckBox _recursive = new() { Name = "chkRecursive", AutoSize = true };
    private readonly TableLayoutPanel _settings = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 7, Padding = new Padding(4), AutoScroll = true };
    private readonly Button _addFiles = new() { Name = "btnAddFiles", AutoSize = true };
    private readonly Button _addFolder = new() { Name = "btnAddFolder", AutoSize = true };
    private readonly Button _removeInput = new() { Name = "btnRemoveInput", AutoSize = true };
    private readonly Button _queue = new() { Name = "btnQueue", AutoSize = true };
    private readonly Button _runNow = new() { Name = "btnRunNow", AutoSize = true };
    private readonly Button _cancel = new() { Name = "btnCancel", AutoSize = true };
    private readonly Button _browseOutputButton = new() { Name = "btnBrowseOutput", AutoSize = true };

    public TaskEditorForm(AppSession session, ConversionOptions? initialOptions = null, bool isEditing = false, bool runByDefault = false)
    {
        _session = session;
        Name = "TaskEditorForm";
        StartPosition = FormStartPosition.CenterParent;
        ThemeApplier.BeginLayout(this);
        MinimumSize = new Size(820, 660);
        Size = new Size(980, 740);
        AllowDrop = true;
        BuildLayout();
        LoadOptions(initialOptions ?? session.CreateDefaultConversionOptions());
        ApplyLanguage(session.CurrentTranslation);
        if (isEditing)
        {
            Text = Localize("TaskEditorForm.$values.editTitle", "Edit conversion task");
            _queue.Text = Localize("TaskEditorForm.$values.saveChanges", "Save changes");
        }

        AcceptButton = runByDefault ? _runNow : _queue;
        CancelButton = _cancel;
        MinimizeBox = false;
        ShowInTaskbar = false;
        _themeFont = ThemeApplier.Apply(this, session.Visual);
        Icon = ResourceImages.LoadIcon(session.ApplicationAssembly, "ImgToIconGUI.Assets.imgtoicon-logo.ico");
        ThemeApplier.EndLayout(this);
        // Placed only at its final size: otherwise the scroll bar of a smaller size stays.
        _settings.ResumeLayout();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _themeFont?.Dispose();
    }

    public ConversionOptions? Options { get; private set; }
    public bool RunImmediately { get; private set; }

    public void ApplyLanguage(CrkwAppTranslation translation)
    {
        WinFormsTranslationBinder.Apply(this, translation);
        _fit.Items.Clear();
        _fit.Items.AddRange(
        [
            new FitChoice(FitMode.Contain, WinFormsTranslationBinder.GetText(translation, "TaskEditorForm.$values.fit.contain", "Contain")),
            new FitChoice(FitMode.Cover, WinFormsTranslationBinder.GetText(translation, "TaskEditorForm.$values.fit.cover", "Cover")),
            new FitChoice(FitMode.Stretch, WinFormsTranslationBinder.GetText(translation, "TaskEditorForm.$values.fit.stretch", "Stretch"))
        ]);
        SvgChoice.Fill(_svgMode, _selectedSvgMode, (target, fallback) => WinFormsTranslationBinder.GetText(translation, target, fallback));
        SelectFit(_fit.Items.Cast<FitChoice>().FirstOrDefault(choice => choice.Mode == _selectedFit));
    }

    private FitMode _selectedFit = FitMode.Contain;
    private SvgMode _selectedSvgMode = SvgMode.Trace;

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.FromArgb(238, 7, 27, 46)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        var inputPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(4) };
        inputPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        inputPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inputPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        inputPanel.Controls.Add(CreateLabel("lblInputs"), 0, 0);
        inputPanel.Controls.Add(_inputs, 0, 1);
        var inputButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        inputButtons.Controls.AddRange([_addFiles, _addFolder, _removeInput]);
        inputPanel.Controls.Add(inputButtons, 0, 2);

        var settings = _settings;
        settings.SuspendLayout();
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        for (var index = 0; index < settings.RowCount; index++)
            settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        AddPair(settings, 0, "lblFormat", _format, "lblOutputDirectory", CreateOutputPicker());
        AddPair(settings, 1, "lblSize", CreateSizeInputs(), "lblIconSizes", _iconSizes);
        AddPair(settings, 2, "lblFit", _fit, "lblQuality", _quality);
        AddPair(settings, 3, "lblBackground", _background, "lblSuffix", _suffix);
        AddPair(settings, 4, "lblSvgMode", _svgMode, "lblSvgColours", _svgColours);
        settings.Controls.Add(_overwrite, 0, 5);
        settings.SetColumnSpan(_overwrite, 2);
        settings.Controls.Add(_recursive, 2, 5);
        settings.SetColumnSpan(_recursive, 2);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        footer.Controls.AddRange([_cancel, _runNow, _queue]);

        root.Controls.Add(inputPanel, 0, 0);
        root.Controls.Add(settings, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);

        foreach (var format in ImgToIconConverter.GetFormats())
            _format.Items.Add(format.Name);
        if (_format.Items.Count > 0)
            _format.SelectedIndex = 0;

        _addFiles.Click += (_, _) => AddFiles();
        _addFolder.Click += (_, _) => AddFolder();
        _removeInput.Click += (_, _) => RemoveSelectedInputs();
        _inputs.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
                RemoveSelectedInputs();
        };
        _format.SelectedIndexChanged += (_, _) => UpdateFormatControls();
        _svgMode.SelectedIndexChanged += (_, _) => UpdateFormatControls();
        _browseOutputButton.Click += (_, _) => BrowseOutputDirectory();
        _queue.Click += (_, _) => CommitOptions(runImmediately: false);
        _runNow.Click += (_, _) => CommitOptions(runImmediately: true);
        _cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        _inputs.DragEnter += InputsDragEnter;
        _inputs.DragDrop += InputsDragDrop;
        DragEnter += InputsDragEnter;
        DragDrop += InputsDragDrop;
    }

    private TableLayoutPanel CreateOutputPicker()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.Controls.Add(_outputDirectory, 0, 0);
        panel.Controls.Add(_browseOutputButton, 1, 0);
        return panel;
    }

    private TableLayoutPanel CreateSizeInputs()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, ColumnCount = 3, RowCount = 1 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.Controls.Add(_width, 0, 0);
        panel.Controls.Add(new Label { Name = "lblSizeSeparator", AutoSize = true, TextAlign = ContentAlignment.MiddleCenter }, 1, 0);
        panel.Controls.Add(_height, 2, 0);
        return panel;
    }

    private static void AddPair(TableLayoutPanel layout, int row, string firstLabel, Control firstEditor, string secondLabel, Control secondEditor)
    {
        layout.Controls.Add(CreateLabel(firstLabel), 0, row);
        layout.Controls.Add(firstEditor, 1, row);
        layout.Controls.Add(CreateLabel(secondLabel), 2, row);
        layout.Controls.Add(secondEditor, 3, row);
    }

    private static Label CreateLabel(string name) => new()
    {
        Name = name,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Padding = new Padding(4, 8, 8, 4),
        BackColor = Color.Transparent
    };

    /// <summary>Only the settings that change the chosen format can be used.</summary>
    private void UpdateFormatControls()
    {
        var format = _format.SelectedItem?.ToString()?.ToUpperInvariant();
        _iconSizes.Enabled = format == "ICO";
        _width.Enabled = _height.Enabled = _fit.Enabled = !_iconSizes.Enabled;
        _quality.Enabled = format is "JPEG" or "JPG" or "JPE" or "PJPEG" or "WEBP" or "AVIF";
        _svgMode.Enabled = format == "SVG";
        _svgColours.Enabled = _svgMode.Enabled && SvgChoice.Selected(_svgMode) == SvgMode.Trace;
    }

    private void LoadOptions(ConversionOptions options)
    {
        _selectedSvgMode = options.SvgMode;
        _svgColours.Value = Math.Clamp(options.SvgColours, (int)_svgColours.Minimum, (int)_svgColours.Maximum);
        foreach (var input in options.Inputs)
            _inputs.Items.Add(input);
        var formatIndex = _format.Items.IndexOf(options.Format);
        if (formatIndex >= 0)
            _format.SelectedIndex = formatIndex;
        _outputDirectory.Text = options.OutputDirectory ?? string.Empty;
        _width.Text = options.Width?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        _height.Text = options.Height?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        _iconSizes.Text = string.Join(',', options.IconSizes);
        _selectedFit = options.FitMode;
        _quality.Value = Math.Clamp(options.Quality, (int)_quality.Minimum, (int)_quality.Maximum);
        _background.Text = options.Background ?? string.Empty;
        _logPath = options.LogPath;
        _suffix.Text = options.Suffix;
        _overwrite.Checked = options.Overwrite;
        _recursive.Checked = options.Recursive;
    }

    private void AddFiles()
    {
        using var dialog = new OpenFileDialog
        {
            Multiselect = true,
            Filter = $"{Localize("TaskEditorForm.$values.allFiles", "All files")} (*.*)|*.*",
            Title = Localize("TaskEditorForm.$values.selectImages", "Select images")
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            AddInputs(dialog.FileNames);
    }

    private void AddFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = Localize("TaskEditorForm.$values.selectFolder", "Select a folder")
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            AddInputs([dialog.SelectedPath]);
    }

    private void AddInputs(IEnumerable<string> paths)
    {
        var existing = _inputs.Items.Cast<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (existing.Add(path))
                _inputs.Items.Add(path);
        }
    }

    private void RemoveSelectedInputs()
    {
        foreach (var selected in _inputs.SelectedItems.Cast<object>().ToArray())
            _inputs.Items.Remove(selected);
    }

    private void BrowseOutputDirectory()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = Localize("TaskEditorForm.$values.selectOutputFolder", "Select an output folder"),
            InitialDirectory = Directory.Exists(_outputDirectory.Text) ? _outputDirectory.Text : string.Empty
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _outputDirectory.Text = dialog.SelectedPath;
    }

    private void CommitOptions(bool runImmediately)
    {
        if (_inputs.Items.Count == 0)
        {
            ShowMessage("TaskEditorForm.$messages.inputsRequired");
            return;
        }

        int? width = null;
        int? height = null;
        if (_width.Enabled && (_width.Text.Length > 0 || _height.Text.Length > 0))
        {
            if (_width.Text.Length == 0 || _height.Text.Length == 0 ||
                !CommandLine.TryParseSize($"{_width.Text}x{_height.Text}", out var parsedWidth, out var parsedHeight))
            {
                ShowMessage("TaskEditorForm.$messages.invalidSize", _width);
                return;
            }
            width = parsedWidth;
            height = parsedHeight;
        }

        if (!CommandLine.TryParseIconSizes(_iconSizes.Text, out var iconSizes))
        {
            if (_iconSizes.Enabled)
            {
                ShowMessage("TaskEditorForm.$messages.invalidSize", _iconSizes);
                return;
            }

            iconSizes = _session.CreateDefaultConversionOptions().IconSizes;
        }

        if (!CroketWorld.ImgToIcon.ImageConverter.IsBackground(_background.Text))
        {
            ShowMessage("TaskEditorForm.$messages.invalidBackground", _background);
            return;
        }

        var fit = (_fit.SelectedItem as FitChoice)?.Mode ?? FitMode.Contain;
        Options = new ConversionOptions
        {
            Format = _format.SelectedItem?.ToString() ?? "ico",
            OutputDirectory = string.IsNullOrWhiteSpace(_outputDirectory.Text) ? null : _outputDirectory.Text,
            IconSizes = iconSizes,
            Width = width,
            Height = height,
            Quality = (int)_quality.Value,
            Background = string.IsNullOrWhiteSpace(_background.Text) ? null : _background.Text,
            FitMode = fit,
            SvgMode = SvgChoice.Selected(_svgMode),
            SvgColours = (int)_svgColours.Value,
            Suffix = _suffix.Text,
            Overwrite = _overwrite.Checked,
            Recursive = _recursive.Checked,
            Quiet = false,
            LogPath = _logPath
        };
        Options.Inputs.AddRange(_inputs.Items.Cast<string>());
        RunImmediately = runImmediately;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowMessage(string target, Control? wrong = null)
    {
        var message = Localize(target, string.Empty);
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        wrong?.Focus();
    }

    private void InputsDragEnter(object? sender, DragEventArgs e) =>
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;

    private void InputsDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
            AddInputs(paths);
    }

    private void SelectFit(FitChoice? choice)
    {
        if (choice is not null)
        {
            _fit.SelectedItem = choice;
            _selectedFit = choice.Mode;
        }
    }

    private string Localize(string target, string fallback) =>
        WinFormsTranslationBinder.GetText(_session.CurrentTranslation, target, fallback);

    private sealed record FitChoice(FitMode Mode, string Display)
    {
        public override string ToString() => Display;
    }
}
