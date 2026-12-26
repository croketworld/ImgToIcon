using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ImgToIconGUI.Tests;

/// <summary>The program itself, ImgToIconGUI.exe, seen from outside. The places are in real pixels.</summary>
internal sealed class RealProgram : IDisposable
{
    private const uint GetText = 0xD;
    private const nint PerMonitor = -4;

    private readonly nint _awareness = NativeMethods.SetThreadDpiAwarenessContext(PerMonitor);
    private readonly Process _process;

    public RealProgram(params string[] arguments)
    {
        if (!RealMouse.IsAllowed)
            throw new InvalidOperationException("The program is only opened in a Windows that is thrown away.");
        _process = Process.Start(new ProcessStartInfo(FilePath, arguments) { UseShellExecute = false })!;
        Until(() =>
        {
            _process.Refresh();
            // The first window only shows that the program is starting.
            return _process.MainWindowHandle != 0 && ControlsOf(_process.MainWindowHandle).Any(static control => control.Text is "Cola de tareas" or "Task queue");
        }, "the window");
        Handle = _process.MainWindowHandle;
    }

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "ImgToIconGUI.exe");

    public static Rectangle Screen => new(0, 0, NativeMethods.GetSystemMetrics(0), NativeMethods.GetSystemMetrics(1));

    public nint Handle { get; }

    public int Dpi => NativeMethods.GetDpiForWindow(Handle);

    public Rectangle Place => PlaceOf(Handle);

    public IReadOnlyList<(string Text, Rectangle Place)> Controls => ControlsOf(Handle);

    public static void Click(Rectangle place) => RealMouse.Click(new Point(place.Left + (place.Width / 2), place.Top + (place.Height / 2)));

    /// <summary>Gets a value indicating whether another window of the program is in front.</summary>
    public bool HasDialog
    {
        get
        {
            var front = NativeMethods.GetForegroundWindow();
            _ = NativeMethods.GetWindowThreadProcessId(front, out var owner);
            return owner == _process.Id && front != Handle;
        }
    }

    /// <summary>Waits for a dialog in front of the window.</summary>
    public (Rectangle Place, IReadOnlyList<(string Text, Rectangle Place)> Controls) Dialog()
    {
        nint dialog = 0;
        Until(() =>
        {
            dialog = NativeMethods.GetForegroundWindow();
            _ = NativeMethods.GetWindowThreadProcessId(dialog, out var owner);
            return owner == _process.Id && dialog != Handle;
        }, "a dialog");
        Thread.Sleep(500);
        return (PlaceOf(dialog), ControlsOf(dialog));
    }

    public (string Text, Rectangle Place) Find(params string[] texts)
    {
        (string Text, Rectangle Place) found = default;
        Until(() =>
        {
            found = Controls.FirstOrDefault(control => texts.Any(text => control.Text.Contains(text, StringComparison.Ordinal)));
            return found.Text is not null;
        }, string.Join(" / ", texts));
        return found;
    }

    /// <summary>Saves the whole screen if the variable IMGTOICON_PICTURES names a folder.</summary>
    public static void Picture(string name)
    {
        if (Environment.GetEnvironmentVariable("IMGTOICON_PICTURES") is not { Length: > 0 } folder)
            return;
        var size = new Size(NativeMethods.GetSystemMetrics(0), NativeMethods.GetSystemMetrics(1));
        using var picture = new Bitmap(size.Width, size.Height);
        using (var graphics = Graphics.FromImage(picture))
            graphics.CopyFromScreen(Point.Empty, Point.Empty, size);
        picture.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
    }

    public void Dispose()
    {
        _process.CloseMainWindow();
        if (!_process.WaitForExit(10_000))
            _process.Kill();
        _process.Dispose();
        NativeMethods.SetThreadDpiAwarenessContext(_awareness);
    }

    private void Until(Func<bool> condition, string what)
    {
        for (var clock = Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 30; Thread.Sleep(100))
        {
            Assert.False(_process.HasExited, $"The program ended by itself while waiting for: {what}.");
            if (condition())
                return;
        }

        Picture("fallo");
        throw new TimeoutException($"Waited in vain for: {what}.");
    }

    private static List<(string Text, Rectangle Place)> ControlsOf(nint window)
    {
        List<(string, Rectangle)> controls = [];
        NativeMethods.EnumChildWindows(window, (child, _) =>
        {
            if (NativeMethods.IsWindowVisible(child))
                controls.Add((TextOf(child), PlaceOf(child)));
            return true;
        }, 0);
        return controls;
    }

    private static string TextOf(nint window)
    {
        var text = new char[1024];
        return new string(text, 0, (int)NativeMethods.SendMessage(window, GetText, text.Length, text));
    }

    private static Rectangle PlaceOf(nint window)
    {
        NativeMethods.GetWindowRect(window, out var sides);
        return Rectangle.FromLTRB(sides.Left, sides.Top, sides.Right, sides.Bottom);
    }

    private static class NativeMethods
    {
        internal delegate bool Each(nint window, nint data);

        [StructLayout(LayoutKind.Sequential)]
        internal struct Sides
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")] internal static extern nint SetThreadDpiAwarenessContext(nint context);
        [DllImport("user32.dll")] internal static extern int GetDpiForWindow(nint window);
        [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(nint window, out int processId);
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] internal static extern bool EnumChildWindows(nint parent, Each each, nint data);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(nint window);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(nint window, out Sides sides);
        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)] internal static extern nint SendMessage(nint window, uint message, nint size, [Out] char[] text);
    }
}