using System.Text.Json;
using System.Diagnostics.CodeAnalysis;
using ImgToIconConverter = CroketWorld.ImgToIcon.ImageConverter;
using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI.Localization;

namespace CroketWorld.ImgToIconGUI.Forms;

[SuppressMessage("Reliability", "CA2007", Justification = "Saving options must resume on the UI thread to close the form and show localized errors.")]
[SuppressMessage("Reliability", "CA2213", Justification = "Child controls are owned and disposed by the form's nested Control collections.")]
internal sealed class OptionsForm : Form
{
    private readonly AppSession _session;
    private readonly Bitmap _lateralImage;
    private Font? _themeFont;
    private readonly SideTabs _tabs = new() { Name = "tabsOptions" };
    private readonly ComboBox _language = new() { Name = "comboLanguage", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _format = new() { Name = "comboDefaultFormat", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox _outputDirectory = new() { Name = "txtDefaultOutput", Dock = DockStyle.Fill };
    private readonly TextBox _iconSizes = new() { Name = "txtDefaultIconSizes", Dock = DockStyle.Fill };
    private readonly TextBox _width = new() { Name = "txtDefaultWidth", Dock = DockStyle.Fill };
    private readonly TextBox _height = new() { Name = "txtDefaultHeight", Dock = DockStyle.Fill };
    private readonly ComboBox _fit = new() { Name = "comboDefaultFit", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly NumericUpDown _quality = new() { Name = "numDefaultQuality", Minimum = 1, Maximum = 100, Dock = DockStyle.Left, Width = 110 };
    private readonly ComboBox _svgMode = new() { Name = "comboDefaultSvgMode", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly NumericUpDown _svgColours = new() { Name = "numDefaultSvgColours", Minimum = 2, Maximum = 256, Dock = DockStyle.Left, Width = 110 };
    private readonly TextBox _background = new() { Name = "txtDefaultBackground", Dock = DockStyle.Fill };
    private readonly TextBox _suffix = new() { Name = "txtDefaultSuffix", Dock = DockStyle.Fill };
    private readonly CheckBox _overwrite = new() { Name = "chkDefaultOverwrite", AutoSize = true };
    private readonly CheckBox _recursive = new() { Name = "chkDefaultRecursive", AutoSize = true };
    private readonly NumericUpDown _maximumParallel = new() { Name = "numMaximumParallel", Minimum = 1, Maximum = 16, Dock = DockStyle.Left, Width = 110 };
    private readonly ComboBox _theme = new() { Name = "comboTheme", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox _fontFamily = new() { Name = "txtFontFamily", Dock = DockStyle.Fill, ReadOnly = true };
    private readonly Button _fontButton = new() { Name = "btnFont", AutoSize = true };
    private readonly Button _primaryColor = new() { Name = "btnPrimaryColor", AutoSize = true, Tag = "color-swatch" };
    private readonly Button _secondaryColor = new() { Name = "btnSecondaryColor", AutoSize = true, Tag = "color-swatch" };
    private readonly Button _backgroundColor = new() { Name = "btnBackgroundColor", AutoSize = true, Tag = "color-swatch" };
    private readonly Button _foregroundColor = new() { Name = "btnForegroundColor", AutoSize = true, Tag = "color-swatch" };
    private readonly Button _browseOutput = new() { Name = "btnBrowseDefaultOutput", AutoSize = true };
    private readonly Button _save = new() { Name = "btnSave", AutoSize = true };
    private readonly Button _cancel = new() { Name = "btnCancel", AutoSize = true };
    private CrkwAppTranslation _draftTranslation;

    public OptionsForm(AppSession session)
    {
        _session = session;
        _draftTranslation = session.CurrentTranslation;
        _lateralImage = ResourceImages.LoadBitmap(session.ApplicationAssembly, "ImgToIconGUI.Assets.ImgToIconLateral.png");
        Name = "OptionsForm";
        StartPosition = FormStartPosition.CenterParent;
        ThemeApplier.BeginLayout(this);
        MinimumSize = new Size(850, 620);
        Size = new Size(1040, 760);
        BuildLayout();
        LoadCurrentSettings();
        ApplyLanguage(_draftTranslation);
        ApplyTheme(session.Visual);
        Icon = ResourceImages.LoadIcon(session.ApplicationAssembly, "ImgToIconGUI.Assets.imgtoicon-logo.ico");
        ThemeApplier.EndLayout(this);
    }

    protected override void Dispose(bool disposing)
    {
        // The controls still use the image and the font while they are released.
        base.Dispose(disposing);
        if (!disposing)
            return;
        _lateralImage.Dispose();
        _themeFont?.Dispose();
    }

    [SuppressMessage("Reliability", "CA2000", Justification = "The TabControl owns all inserted pages and disposes them with the form.")]
    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        _tabs.Dock = DockStyle.Fill;

        var general = CreatePage("tabGeneral");
        general.Controls.Add(CreateSettingsPanel(BuildGeneralSettings()));
        var behavior = CreatePage("tabBehavior");
        behavior.Controls.Add(CreateSettingsPanel(BuildBehaviorSettings()));
        var visual = CreatePage("tabVisual");
        visual.Controls.Add(CreateSettingsPanel(BuildVisualSettings()));
        _tabs.TabPages.AddRange([general, behavior, visual]);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        footer.Controls.AddRange([_cancel, _save]);
        root.Controls.Add(_tabs, 0, 0);
        root.Controls.Add(footer, 0, 1);
        Controls.Add(root);
        AcceptButton = _save;
        CancelButton = _cancel;
        MinimizeBox = false;
        ShowInTaskbar = false;

        _language.SelectedIndexChanged += LanguageChanged;
        _browseOutput.Click += (_, _) => BrowseOutputDirectory();
        _fontButton.Click += (_, _) => ChooseFont();
        _primaryColor.Click += (_, _) => ChooseColor(_primaryColor);
        _secondaryColor.Click += (_, _) => ChooseColor(_secondaryColor);
        _backgroundColor.Click += (_, _) => ChooseColor(_backgroundColor);
        _foregroundColor.Click += (_, _) => ChooseColor(_foregroundColor);
        _save.Click += async (_, _) => await SaveSettingsAsync();
        _cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        _theme.SelectedIndexChanged += (_, _) => ApplyDraftTheme();
    }

    private TabPage CreatePage(string name) => new()
    {
        Name = name,
        Text = string.Empty,
        UseVisualStyleBackColor = false,
        BackgroundImage = _lateralImage,
        BackgroundImageLayout = ImageLayout.Zoom,
        Padding = new Padding(18)
    };

    private static Panel CreateSettingsPanel(Control content) => new()
    {
        Dock = DockStyle.Fill,
        AutoScroll = true,
        Padding = new Padding(20),
        BackColor = Color.FromArgb(224, 7, 27, 46),
        Controls = { content }
    };

    private TableLayoutPanel BuildGeneralSettings()
    {
        var table = CreateSettingsTable(4);
        AddRow(table, 0, "lblLanguage", _language);
        AddRow(table, 1, "lblDefaultFormat", _format);
        AddRow(table, 2, "lblDefaultOutput", CreateOutputPicker());
        return table;
    }

    private TableLayoutPanel BuildBehaviorSettings()
    {
        var table = CreateSettingsTable(11);
        AddRow(table, 0, "lblDefaultIconSizes", _iconSizes);
        AddRow(table, 1, "lblDefaultSize", CreateSizeInputs());
        AddRow(table, 2, "lblDefaultFit", _fit);
        AddRow(table, 3, "lblDefaultQuality", _quality);
        AddRow(table, 4, "lblDefaultBackground", _background);
        AddRow(table, 5, "lblDefaultSuffix", _suffix);
        AddRow(table, 6, "lblMaximumParallel", _maximumParallel);
        AddRow(table, 7, "lblDefaultSvgMode", _svgMode);
        AddRow(table, 8, "lblDefaultSvgColours", _svgColours);
        table.Controls.Add(_overwrite, 0, 9);
        table.Controls.Add(_recursive, 0, 10);
        return table;
    }

    private TableLayoutPanel BuildVisualSettings()
    {
        var table = CreateSettingsTable(7);
        AddRow(table, 0, "lblTheme", _theme);
        var fontPicker = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        fontPicker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fontPicker.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fontPicker.Controls.Add(_fontFamily, 0, 0);
        fontPicker.Controls.Add(_fontButton, 1, 0);
        AddRow(table, 1, "lblFont", fontPicker);
        AddRow(table, 2, "lblPrimaryColor", _primaryColor);
        AddRow(table, 3, "lblSecondaryColor", _secondaryColor);
        AddRow(table, 4, "lblBackgroundColor", _backgroundColor);
        AddRow(table, 5, "lblForegroundColor", _foregroundColor);
        return table;
    }

    private static TableLayoutPanel CreateSettingsTable(int rows)
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = rows, Padding = new Padding(4), BackColor = Color.Transparent };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        for (var index = 0; index < rows; index++)
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return table;
    }

    private static void AddRow(TableLayoutPanel table, int row, string labelName, Control editor)
    {
        table.Controls.Add(new Label
        {
            Name = labelName,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(4, 8, 8, 4),
            BackColor = Color.Transparent
        }, 0, row);
        table.Controls.Add(editor, 1, row);
        editor.Margin = new Padding(4, 6, 4, 6);
    }

    private TableLayoutPanel CreateOutputPicker()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.Controls.Add(_outputDirectory, 0, 0);
        panel.Controls.Add(_browseOutput, 1, 0);
        return panel;
    }

    private TableLayoutPanel CreateSizeInputs()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        panel.Controls.Add(_width, 0, 0);
        panel.Controls.Add(new Label { Name = "lblSizeSeparator", AutoSize = true, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent }, 1, 0);
        panel.Controls.Add(_height, 2, 0);
        return panel;
    }

    private void LoadCurrentSettings()
    {
        foreach (var translation in _session.Translations)
            _language.Items.Add(new LanguageChoice(translation.LanguageCode, translation.Language));
        foreach (var format in ImgToIconConverter.GetFormats())
            _format.Items.Add(format.Name);
        _language.SelectedItem = _language.Items.Cast<LanguageChoice>().FirstOrDefault(item => item.Code == _session.General.Language);
        _format.SelectedItem = _format.Items.Cast<string>().FirstOrDefault(item => item.Equals(_session.General.DefaultFormat, StringComparison.OrdinalIgnoreCase));
        _outputDirectory.Text = _session.General.DefaultOutputDirectory;

        _iconSizes.Text = string.Join(',', _session.Behavior.DefaultIconSizes);
        _width.Text = _session.Behavior.DefaultWidth?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        _height.Text = _session.Behavior.DefaultHeight?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        _quality.Value = Math.Clamp(_session.Behavior.DefaultQuality, 1, 100);
        _svgColours.Value = _session.Behavior.DefaultSvgColours;
        _background.Text = _session.Behavior.DefaultBackground;
        _suffix.Text = _session.Behavior.DefaultSuffix;
        _overwrite.Checked = _session.Behavior.Overwrite;
        _recursive.Checked = _session.Behavior.Recursive;
        _maximumParallel.Value = Math.Clamp(_session.Behavior.MaximumParallelTasks, 1, 16);

        _fontFamily.Text = _session.Visual.FontFamily;
        _primaryColor.BackColor = ParseColor(_session.Visual.PrimaryColor, Color.FromArgb(41, 42, 46));
        _secondaryColor.BackColor = ParseColor(_session.Visual.SecondaryColor, Color.FromArgb(16, 163, 127));
        _backgroundColor.BackColor = ParseColor(_session.Visual.BackgroundColor, Color.FromArgb(28, 28, 30));
        _foregroundColor.BackColor = ParseColor(_session.Visual.ForegroundColor, Color.FromArgb(236, 237, 239));
    }

    private void ApplyLanguage(CrkwAppTranslation translation)
    {
        _draftTranslation = translation;
        WinFormsTranslationBinder.Apply(this, translation);
        // What the user has chosen and not saved yet stays when the language changes.
        var theme = (_theme.SelectedItem as ThemeChoice)?.Code ?? _session.Visual.Theme;
        var fit = (_fit.SelectedItem as FitChoice)?.Mode ?? _session.Behavior.DefaultFitMode;
        _theme.Items.Clear();
        _theme.Items.AddRange(
        [
            new ThemeChoice("system", Localize("OptionsForm.$values.theme.system", "Use device theme")),
            new ThemeChoice("light", Localize("OptionsForm.$values.theme.light", "Light")),
            new ThemeChoice("dark", Localize("OptionsForm.$values.theme.dark", "Dark"))
        ]);
        var themeChoice = _theme.Items.Cast<ThemeChoice>().FirstOrDefault(item => item.Code.Equals(theme, StringComparison.OrdinalIgnoreCase));
        if (themeChoice is not null)
            _theme.SelectedItem = themeChoice;

        _fit.Items.Clear();
        _fit.Items.AddRange(
        [
            new FitChoice(FitMode.Contain, Localize("TaskEditorForm.$values.fit.contain", "Contain")),
            new FitChoice(FitMode.Cover, Localize("TaskEditorForm.$values.fit.cover", "Cover")),
            new FitChoice(FitMode.Stretch, Localize("TaskEditorForm.$values.fit.stretch", "Stretch"))
        ]);
        var fitChoice = _fit.Items.Cast<FitChoice>().FirstOrDefault(item => item.Mode == fit);
        if (fitChoice is not null)
            _fit.SelectedItem = fitChoice;

        SvgChoice.Fill(_svgMode, _svgMode.SelectedItem is null ? _session.Behavior.DefaultSvgMode : SvgChoice.Selected(_svgMode), Localize);

        _language.SelectedItem = _language.Items.Cast<LanguageChoice>().FirstOrDefault(item => item.Code == translation.LanguageCode);
        ApplyTheme(CreateVisualDraft());
        _tabs.Invalidate();
    }

    private void LanguageChanged(object? sender, EventArgs e)
    {
        if (_language.SelectedItem is LanguageChoice choice &&
            _session.Translations.FindByCode(choice.Code) is { } translation &&
            translation.LanguageCode != _draftTranslation.LanguageCode)
            ApplyLanguage(translation);
    }

    private void BrowseOutputDirectory()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = Localize("OptionsForm.$values.selectOutputFolder", "Select a default output folder"),
            InitialDirectory = Directory.Exists(_outputDirectory.Text) ? _outputDirectory.Text : string.Empty
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _outputDirectory.Text = dialog.SelectedPath;
    }

    private void ChooseFont()
    {
        var currentSize = _chosenFontSize > 0 ? _chosenFontSize : _session.Visual.FontSize;
        using var initialFont = new Font(_fontFamily.Text, Math.Clamp(currentSize, 6f, 36f));
        using var dialog = new FontDialog { Font = initialFont, ShowEffects = false };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            using var selectedFont = dialog.Font;
            _fontFamily.Text = selectedFont.FontFamily.Name;
            _chosenFontSize = selectedFont.Size;
            ApplyDraftTheme();
        }
    }

    private float _chosenFontSize;

    private void ChooseColor(Button button)
    {
        using var dialog = new ColorDialog { Color = button.BackColor, FullOpen = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            button.BackColor = dialog.Color;
            ApplyDraftTheme();
        }
    }

    private async Task SaveSettingsAsync()
    {
        if (_language.SelectedItem is not LanguageChoice language || _format.SelectedItem is not string format)
            return;

        int? width = null;
        int? height = null;
        if (_width.Text.Length > 0 || _height.Text.Length > 0)
        {
            if (_width.Text.Length == 0 || _height.Text.Length == 0 ||
                !CommandLine.TryParseSize($"{_width.Text}x{_height.Text}", out var parsedWidth, out var parsedHeight))
            {
                ShowMessage("OptionsForm.$messages.invalidSize", _width);
                return;
            }
            width = parsedWidth;
            height = parsedHeight;
        }

        if (!CommandLine.TryParseIconSizes(_iconSizes.Text, out var iconSizes))
        {
            ShowMessage("OptionsForm.$messages.invalidSize", _iconSizes);
            return;
        }

        if (!ImgToIconConverter.IsBackground(_background.Text))
        {
            ShowMessage("OptionsForm.$messages.invalidBackground", _background);
            return;
        }

        var general = _session.General;
        general.Language = language.Code;
        general.DefaultFormat = format;
        general.DefaultOutputDirectory = _outputDirectory.Text.Trim();

        var behavior = _session.Behavior;
        behavior.DefaultIconSizes = iconSizes;
        behavior.DefaultWidth = width;
        behavior.DefaultHeight = height;
        behavior.DefaultFitMode = (_fit.SelectedItem as FitChoice)?.Mode ?? FitMode.Contain;
        behavior.DefaultQuality = (int)_quality.Value;
        behavior.DefaultSvgMode = SvgChoice.Selected(_svgMode);
        behavior.DefaultSvgColours = (int)_svgColours.Value;
        behavior.DefaultBackground = _background.Text.Trim();
        behavior.DefaultSuffix = _suffix.Text;
        behavior.Overwrite = _overwrite.Checked;
        behavior.Recursive = _recursive.Checked;
        behavior.MaximumParallelTasks = (int)_maximumParallel.Value;

        var visual = _session.Visual;
        visual.Theme = (_theme.SelectedItem as ThemeChoice)?.Code ?? "system";
        visual.FontFamily = _fontFamily.Text;
        if (_chosenFontSize > 0)
            visual.FontSize = _chosenFontSize;
        visual.PrimaryColor = ColorTranslator.ToHtml(_primaryColor.BackColor);
        visual.SecondaryColor = ColorTranslator.ToHtml(_secondaryColor.BackColor);
        visual.BackgroundColor = ColorTranslator.ToHtml(_backgroundColor.BackColor);
        visual.ForegroundColor = ColorTranslator.ToHtml(_foregroundColor.BackColor);
        _session.SetLanguage(language.Code);

        try
        {
            await _session.SaveAsync();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            ShowMessage("OptionsForm.$messages.saveFailed");
        }
    }

    private void ApplyDraftTheme()
    {
        ApplyTheme(CreateVisualDraft());
    }

    private VisualSettings CreateVisualDraft() => new()
    {
        Theme = (_theme.SelectedItem as ThemeChoice)?.Code ?? _session.Visual.Theme,
        FontFamily = _fontFamily.Text,
        FontSize = _chosenFontSize > 0 ? _chosenFontSize : _session.Visual.FontSize,
        PrimaryColor = ColorTranslator.ToHtml(_primaryColor.BackColor),
        SecondaryColor = ColorTranslator.ToHtml(_secondaryColor.BackColor),
        BackgroundColor = ColorTranslator.ToHtml(_backgroundColor.BackColor),
        ForegroundColor = ColorTranslator.ToHtml(_foregroundColor.BackColor)
    };

    private void ApplyTheme(VisualSettings settings)
    {
        _themeFont = ThemeApplier.Apply(this, settings, _themeFont);
        var (tab, selectedTab) = ThemeApplier.TabColours(settings);
        _tabs.SetColours(tab, selectedTab);
    }

    private void ShowMessage(string target, Control? wrong = null)
    {
        var message = Localize(target, string.Empty);
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        if (wrong is null)
            return;
        _tabs.SelectedTab = _tabs.TabPages.Cast<TabPage>().First(page => page.Contains(wrong));
        wrong.Focus();
    }

    private string Localize(string target, string fallback) =>
        WinFormsTranslationBinder.GetText(_draftTranslation, target, fallback);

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

    private sealed record LanguageChoice(string Code, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record ThemeChoice(string Code, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record FitChoice(FitMode Mode, string Name)
    {
        public override string ToString() => Name;
    }
}
