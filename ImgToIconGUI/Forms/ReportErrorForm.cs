using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using CroketWorld.ImgToIcon;

namespace CroketWorld.ImgToIconGUI.Forms;

[SuppressMessage("Reliability", "CA2213", Justification = "The form's Control collection owns and disposes its child controls.")]
internal sealed class ReportErrorForm : Form
{
    private readonly string _reportUrl;
    private readonly Func<string, string, string> _localize;
    private readonly Label _message = new() { Name = "lblMessage", Dock = DockStyle.Fill, AutoSize = false, Padding = new Padding(8), TextAlign = ContentAlignment.MiddleLeft };
    private readonly TextBox _template = new() { Name = "txtReportTemplate", Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsReturn = true, AcceptsTab = true };
    private readonly LinkLabel _reportLink = new() { Name = "linkReport", AutoSize = true, Padding = new Padding(8, 10, 8, 8) };
    private readonly Button _copyButton = new() { Name = "btnCopy", AutoSize = true };
    private readonly Button _closeButton = new() { Name = "btnClose", AutoSize = true, DialogResult = DialogResult.OK };
    private Font? _themeFont;

    /// <summary>Initializes an editable report form for an unexpected application exception.</summary>
    /// <param name="userMessage">The localized user-facing explanation.</param>
    /// <param name="exceptionMessage">The exception message copied into the report template.</param>
    /// <param name="exceptionDetails">The full exception text, including its stack trace.</param>
    /// <param name="reportUrl">The public GitHub issue form URL.</param>
    /// <param name="applicationVersion">The running application version.</param>
    /// <param name="localize">A callback that resolves a translation key and fallback text.</param>
    /// <param name="visualSettings">The active visual settings, if the application has loaded them.</param>
    internal ReportErrorForm(
        string userMessage,
        string exceptionMessage,
        string exceptionDetails,
        string reportUrl,
        string applicationVersion,
        Func<string, string, string> localize,
        VisualSettings? visualSettings = null)
    {
        ArgumentNullException.ThrowIfNull(userMessage);
        ArgumentNullException.ThrowIfNull(exceptionMessage);
        ArgumentNullException.ThrowIfNull(exceptionDetails);
        ArgumentException.ThrowIfNullOrWhiteSpace(reportUrl);
        ArgumentNullException.ThrowIfNull(localize);

        _reportUrl = reportUrl;
        _localize = localize;
        Name = "ReportErrorForm";
        Text = Localize("ReportErrorForm.$form.Text", "Error report");
        StartPosition = FormStartPosition.CenterParent;
        ThemeApplier.BeginLayout(this);
        MinimumSize = new Size(720, 520);
        Size = new Size(900, 700);
        ShowInTaskbar = false;

        _message.Text = userMessage;
        _template.Text = CrkwExceptionsHandler.CreateIssueTemplate(exceptionMessage, exceptionDetails, applicationVersion);
        _reportLink.Text = Localize("ReportErrorForm.linkReport.Text", "Open GitHub issue form");
        _reportLink.Links.Add(0, _reportLink.Text.Length, _reportUrl);
        _copyButton.Text = Localize("ReportErrorForm.btnCopy.Text", "Copy template");
        _closeButton.Text = Localize("ReportErrorForm.btnClose.Text", "Close");
        BuildLayout();
        _copyButton.Click += (_, _) => CopyTemplate();
        _closeButton.Click += (_, _) => Close();
        _reportLink.LinkClicked += (_, _) => OpenReportPage();
        AcceptButton = _closeButton;
        CancelButton = _closeButton;
        if (visualSettings is not null)
        {
            _themeFont = ThemeApplier.Apply(this, visualSettings);
            Icon = ResourceImages.LoadIcon(GetType().Assembly, "ImgToIconGUI.Assets.imgtoicon-logo.ico");
        }

        ThemeApplier.EndLayout(this);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _themeFont?.Dispose();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(_reportLink, 0, 0);
        footer.Controls.Add(_copyButton, 1, 0);
        footer.Controls.Add(_closeButton, 2, 0);
        root.Controls.Add(_message, 0, 0);
        root.Controls.Add(_template, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);
    }

    private void CopyTemplate()
    {
        try
        {
            Clipboard.SetText(_template.Text);
            MessageBox.Show(this, Localize("ReportErrorForm.$messages.copied", "The template has been copied to the clipboard."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception exception) when (exception is ExternalException or InvalidOperationException or ThreadStateException)
        {
            MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenReportPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(_reportUrl) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, Localize("ReportErrorForm.$messages.openLinkFailed", exception.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private string Localize(string key, string fallback) => _localize(key, fallback);
}
