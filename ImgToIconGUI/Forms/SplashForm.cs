using CroketWorld.ImgToIconGUI.Localization;
using System.Diagnostics.CodeAnalysis;

namespace CroketWorld.ImgToIconGUI.Forms;

[SuppressMessage("Reliability", "CA2213", Justification = "The picture and label are owned by the splash form's Control collection.")]
internal sealed class SplashForm : Form
{
    private readonly Bitmap _banner;
    private readonly PictureBox _picture = new() { Name = "picBanner", Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _loading = new() { Name = "lblLoading", Dock = DockStyle.Bottom, Height = 38, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(230, 7, 27, 46), ForeColor = Color.White };

    public SplashForm(System.Reflection.Assembly assembly)
    {
        Name = "SplashForm";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        ThemeApplier.BeginLayout(this);
        ClientSize = new Size(800, 438);
        _banner = ResourceImages.LoadBitmap(assembly, "ImgToIconGUI.Assets.ImgToIconBanner.png");
        _picture.Image = _banner;
        Controls.Add(_picture);
        Controls.Add(_loading);
        ThemeApplier.EndLayout(this);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _banner.Dispose();
    }

    public void ApplyLanguage(CrkwAppTranslation translation)
    {
        WinFormsTranslationBinder.Apply(this, translation);
        _loading.Text = WinFormsTranslationBinder.GetText(translation, "SplashForm.lblLoading.Text", "Loading settings and languages…");
    }
}
