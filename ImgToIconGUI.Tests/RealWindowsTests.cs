using System.Drawing.Imaging;
using CroketWorld.ImgToIcon;
using CroketWorld.ImgToIconGUI;
using CroketWorld.ImgToIconGUI.Forms;
using ImgToIcon.Tests;

namespace ImgToIconGUI.Tests;

/// <summary>The real program with the real mouse, scale and browser. Only in a Windows that is thrown away.</summary>
public sealed class RealWindowsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("imgtoicon-real-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [RealWindowsFact]
    public void AboutOpensTheBrowser()
    {
        using var window = new WindowDriver();
        RealBrowser.AssertOpens("https://github.com/croketworld/ImgToIcon/tree/master", () => window.Press("menuAbout"));
    }

    [RealWindowsFact]
    public void SupportOpensTheBrowser()
    {
        using var window = new WindowDriver();
        RealBrowser.AssertOpens(CrkwExceptionsHandler.ReportUrl, () => Assert.True(SingleInstancePipeServer.TryForward(new InstanceLaunchRequest { Arguments = ["--support"], WorkingDirectory = _folder })));
    }

    [RealWindowsFact]
    public void TheErrorReportOpensTheBrowser()
    {
        using var window = new WindowDriver();
        window.Main.BeginInvoke(() => new ReportErrorForm("Error", "message", "details", CrkwExceptionsHandler.ReportUrl, "0.0.1", static (_, fallback) => fallback, new VisualSettings()).Show());
        var form = window.Window<ReportErrorForm>();
        RealBrowser.AssertOpens(CrkwExceptionsHandler.ReportUrl, () => window.Press(form, "linkReport"), static () => RealProgram.Picture("real-navegador"));
    }

    [RealWindowsFact]
    public void TheProgramWorksAt100() => UseTheProgram("real-100", 96);

    [RealWindowsFact]
    public void TheProgramWorksAt150()
    {
        using var scale = new ScreenScale(150);
        UseTheProgram("real-150", 144);
    }

    private void UseTheProgram(string picture, int dpi)
    {
        var file = Path.Combine(_folder, "sun.png");
        using (var image = new Bitmap(64, 64))
            image.Save(file, ImageFormat.Png);
        using var program = new RealProgram(file, "-f", "png", "-o", _folder);
        Thread.Sleep(1000);
        RealProgram.Picture(picture);

        // The menu is the highest control, and its first item is the menu of the program.
        int Scaled(int length) => length * dpi / 96;
        var menu = program.Controls.MinBy(static control => control.Place.Top).Place;
        RealProgram.Click(new Rectangle(menu.Left, menu.Top, Scaled(60), menu.Height));
        RealProgram.Click(new Rectangle(menu.Left + Scaled(40), menu.Bottom + Scaled(4), Scaled(40), Scaled(18)));
        var options = program.Dialog();
        RealProgram.Picture(picture + "-opciones");

        // The control with the tabs is the largest one inside the margin of the dialog.
        var tabs = options.Controls.Where(control => control.Place.Left - options.Place.Left > Scaled(12) && control.Place.Left - options.Place.Left < Scaled(40)).MaxBy(static control => control.Place.Width * control.Place.Height).Place;
        var shown = options.Controls;
        foreach (var (index, name) in new[] { (1, "comportamiento"), (2, "aspecto") })
        {
            RealProgram.Click(new Rectangle(tabs.Left + Scaled(50), tabs.Top + Scaled((42 * index) + 14), Scaled(40), Scaled(14)));
            var page = program.Dialog();
            RealProgram.Picture($"{picture}-opciones-{name}");
            Assert.NotEqual(shown, page.Controls);
            Assert.All(page.Controls, control => Assert.True(control.Place.Left >= page.Place.Left && control.Place.Right <= page.Place.Right, $"In {name}, a control is cut: {control}"));
            shown = page.Controls;
        }

        CheckAndClose(options, "Guardar", "Save");

        // Two presses on the only task open it. The height of the headings is not known from outside.
        var middle = new Point(program.Place.Left + (program.Place.Width / 2), program.Place.Top + (program.Place.Height / 2));
        var grid = program.Controls.Where(control => control.Place.Contains(middle)).MinBy(static control => control.Place.Width * control.Place.Height).Place;
        foreach (var below in new[] { 32, 40, 50 })
        {
            if (!program.HasDialog)
                RealMouse.Click(new Point(grid.Left + Scaled(60), grid.Top + Scaled(below)), twice: true);
        }

        var editor = program.Dialog();
        RealProgram.Picture(picture + "-tarea");
        CheckAndClose(editor, "Guardar cambios", "Save changes");

        Assert.Equal(dpi, program.Dpi);
        // The borders of Windows do not grow exactly like the contents.
        var screen = RealProgram.Screen;
        Assert.All(new[] { (program.Place, 1240), (options.Place, 1040), (editor.Place, 980) }, window =>
            Assert.True(window.Item1.Width >= Math.Min(Scaled(window.Item2), screen.Width) * 0.98 && window.Item1.Height <= screen.Height, $"It should have {window.Item2} pixels, scaled: {window.Item1}"));
    }

    private static void CheckAndClose((Rectangle Place, IReadOnlyList<(string Text, Rectangle Place)> Controls) dialog, params string[] accept)
    {
        var buttons = dialog.Controls.Where(control => accept.Contains(control.Text) || control.Text is "Cancelar" or "Cancel").ToArray();
        Assert.Equal(2, buttons.Length);
        Assert.All(buttons, button => Assert.True(dialog.Place.Contains(button.Place), $"{button.Text} is outside: {button.Place} in {dialog.Place}"));
        RealProgram.Click(buttons.Single(static button => button.Text is "Cancelar" or "Cancel").Place);
    }
}
