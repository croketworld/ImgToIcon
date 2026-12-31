using System.Globalization;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using CroketWorld.ImgToIconGUI;
using CroketWorld.ImgToIconGUI.Forms;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace ImgToIconGUI.Tests;

/// <summary>Opens the program and uses it as a person would: every click is a mouse message for its control, or the real mouse if <see cref="RealMouse.IsAllowed"/>.</summary>
internal sealed partial class WindowDriver : IDisposable
{
    private const uint MouseMove = 0x200, ButtonDown = 0x201, ButtonUp = 0x202, DoubleClick = 0x203, Close = 0x10, Command = 0x111, SetText = 0xC, SelectText = 0x14D;
    private const uint KeyDown = 0x100, KeyUp = 0x101, KeepPlaceAndFocus = 0x13;
    private const nint AlwaysOnTop = -1, NotAlwaysOnTop = -2;
    private const int MessageText = 0xFFFF, FileNameBox = 0x47C, FolderNameBox = 0x480, RedBox = 706, FontNameBox = 0x470, SelectionChanged = 1;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly Thread _thread;
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly int _processId = Environment.ProcessId;

    public WindowDriver(params string[] arguments)
    {
        _thread = new Thread(() =>
        {
#pragma warning disable CA1031 // Any failure of the program must reach the test.
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using var context = new ImgToIconApplicationContext(arguments);
                try { Application.Run(context); }
                finally { context.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
                _finished.SetResult();
            }
            catch (Exception exception)
            {
                _finished.SetException(exception);
            }
#pragma warning restore CA1031
        });
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        Main = Window<MainForm>();
        Until(() => Main.Visible, "the main window");
    }

    public MainForm Main { get; }

    public DataGridView Grid => Find<DataGridView>(Main, "gridQueue");

    public string[][] Rows => Read(() => Grid.Rows.Cast<DataGridViewRow>().Select(static row => row.Cells.Cast<DataGridViewCell>().Select(static cell => $"{cell.FormattedValue}").ToArray()).ToArray());

    public string[] States => [.. Rows.Select(static row => row[1])];

    public T Read<T>(Func<T> read) => (T)Main.Invoke(read);

    public static T Find<T>(Control root, string name) where T : Control => root.Controls.Find(name, searchAllChildren: true).OfType<T>().Single();

    public T Window<T>() where T : Form
    {
        T? found = null;
        Until(() => (found = Application.OpenForms.OfType<T>().FirstOrDefault(static form => form.IsHandleCreated)) is not null, typeof(T).Name);
        return found!;
    }

    public void Until(Func<bool> condition, string what, int seconds = 20)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            if (_finished.Task.IsFaulted)
                _finished.Task.GetAwaiter().GetResult();
            try
            {
                if (condition())
                    return;
            }
            catch (InvalidOperationException) { /* The windows changed while they were being read. */ }
            Thread.Sleep(50);
        }

        throw new TimeoutException($"Waited in vain for: {what}. Tasks: {string.Join(" / ", Rows.Select(static row => string.Join('|', row)))}. Windows: {Describe()}");
    }

    public void Press(string toolStripItem)
    {
        var (item, bounds) = Read(() =>
        {
            var found = Find<ToolStrip>(Main, "toolStripMenu").Items.Find(toolStripItem, searchAllChildren: true).Single();
            Assert.True(found.Enabled, toolStripItem);
            if (found.OwnerItem is ToolStripDropDownItem owner)
                owner.ShowDropDown();
            return (found, found.Bounds);
        });
        PostClick(Read(() => item.Owner!.Handle), Middle(bounds));
    }

    public void Press(Form form, string button)
    {
        var control = Find<Control>(form, button);
        Until(() => Read(() => control.Visible && control.Enabled), button);
        PostClick(Read(() => control.Handle), Read(() => Middle(control.ClientRectangle)));
    }

    public void PressRow(int row, bool twice = false)
    {
        var bounds = Read(() =>
        {
            Grid.FirstDisplayedScrollingRowIndex = row;
            return Grid.GetCellDisplayRectangle(0, row, cutOverflow: true);
        });
        PostClick(Read(() => Grid.Handle), Middle(bounds), twice);
    }

    public void Write(Form form, string box, string text) => Read(() =>
    {
        var control = Find<TextBox>(form, box);
        Assert.True(control.Enabled, box);
        control.Focus();
        control.Text = text;
        return true;
    });

    public void Choose(Form form, string combo, string option) => Read(() =>
    {
        var control = Find<ComboBox>(form, combo);
        control.SelectedIndex = control.FindStringExact(option);
        Assert.Equal(option, control.Text);
        return true;
    });

    /// <summary>Waits for a message of Windows, closes it and gives its text.</summary>
    public string CloseMessage()
    {
        var dialog = Dialog(MessageText);
        var texts = new StringBuilder();
        NativeMethods.EnumChildWindows(dialog, (child, _) => { texts.AppendLine(TextOf(child)); return true; }, 0);
        NativeMethods.PostMessage(dialog, Close, 0, 0);
        Until(() => !NativeMethods.IsWindow(dialog), "the message to close");
        return texts.ToString();
    }

    public void ChooseFiles(Form form, string button, params string[] paths)
    {
        Press(form, button);
        Accept(Dialog(FileNameBox), (FileNameBox, string.Join(' ', paths.Select(static path => $"\"{path}\""))));
    }

    public void ChooseFolder(Form form, string button, string path)
    {
        Press(form, button);
        Accept(Dialog(FolderNameBox), (FolderNameBox, path));
    }

    public void ChooseColour(Form form, string button, Color colour)
    {
        Press(form, button);
        Accept(Dialog(RedBox), (RedBox, $"{colour.R}"), (RedBox + 1, $"{colour.G}"), (RedBox + 2, $"{colour.B}"));
    }

    public void ChooseFont(Form form, string button, string font)
    {
        Press(form, button);
        var dialog = Dialog(FontNameBox);
        Thread.Sleep(500);
        var list = NativeMethods.GetDlgItem(dialog, FontNameBox);
        Assert.True(NativeMethods.SendMessage(list, SelectText, -1, font) >= 0, font);
        NativeMethods.PostMessage(dialog, Command, (SelectionChanged << 16) | FontNameBox, list);
        Accept(dialog);
    }

    /// <summary>Presses a key in a control.</summary>
    public void Type(Form form, string control, Keys key)
    {
        var handle = Read(() =>
        {
            var found = Find<Control>(form, control);
            found.Focus();
            return found.Handle;
        });
        NativeMethods.PostMessage(handle, KeyDown, (int)key, 1);
        NativeMethods.PostMessage(handle, KeyUp, (int)key, unchecked((int)0xC0000001));
        Thread.Sleep(200);
    }

    public void PressTab(Form form, string tabs, int index)
    {
        var control = Find<TabControl>(form, tabs);
        PostClick(Read(() => control.Handle), Read(() => Middle(control.GetTabRect(index))));
        Until(() => Read(() => control.SelectedIndex) == index, "the tab");
    }

    private void Accept(nint dialog, params (int Box, string Text)[] texts)
    {
        Thread.Sleep(500);
        foreach (var (box, text) in texts)
            _ = NativeMethods.SendMessage(NativeMethods.GetDlgItem(dialog, box), SetText, 0, text);
        Thread.Sleep(200);
        for (var attempt = 0; attempt < 3 && NativeMethods.IsWindow(dialog); attempt++)
        {
            NativeMethods.PostMessage(dialog, Command, 1, NativeMethods.GetDlgItem(dialog, 1));
            for (var wait = 0; wait < 20 && NativeMethods.IsWindow(dialog); wait++)
                Thread.Sleep(100);
        }

        Until(() => !NativeMethods.IsWindow(dialog), "the dialog to close");
    }

    public void Drop(params string[] paths) => Read(() =>
    {
        var data = new DragEventArgs(new DataObject(DataFormats.FileDrop, paths), 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None);
        Raise("OnDragEnter", data);
        Assert.Equal(DragDropEffects.Copy, data.Effect);
        Raise("OnDragDrop", data);
        return true;
    });

    /// <summary>Saves a picture of a window if the variable IMGTOICON_PICTURES names a folder.</summary>
    public void Picture(Form form, string name)
    {
        if (Environment.GetEnvironmentVariable("IMGTOICON_PICTURES") is not { Length: > 0 } folder)
            return;
        Thread.Sleep(300);
        Read(() =>
        {
            form.Refresh();
            using var picture = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(picture, new Rectangle(Point.Empty, form.Size));
            picture.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            return true;
        });
    }

    public void WaitForExit()
    {
        Assert.True(_finished.Task.Wait(Patience), "The program did not end.");
        Assert.True(_thread.Join(Patience));
    }

    public void Dispose()
    {
        if (!_thread.IsAlive || !Main.IsHandleCreated)
            return;
        Main.BeginInvoke(() =>
        {
            foreach (var form in Application.OpenForms.Cast<Form>().Where(form => form != Main).ToArray())
                form.Close();
            Main.Close();
        });
        _thread.Join(Patience);
    }

    private void Raise(string method, DragEventArgs data) =>
        typeof(Control).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(Grid, [data]);

    /// <summary>Waits for a dialog of Windows that has a control.</summary>
    private nint Dialog(int control)
    {
        nint found = 0;
        Until(() =>
        {
            NativeMethods.EnumWindows((window, _) =>
            {
                _ = NativeMethods.GetWindowThreadProcessId(window, out var owner);
                if (owner == _processId && NativeMethods.IsWindowVisible(window) && ClassOf(window) == "#32770" && NativeMethods.GetDlgItem(window, control) != 0)
                    found = window;
                return true;
            }, 0);
            return found != 0;
        }, "a dialog");
        return found;
    }

    private string Describe()
    {
        var texts = new StringBuilder();
        NativeMethods.EnumWindows((window, _) =>
        {
            _ = NativeMethods.GetWindowThreadProcessId(window, out var owner);
            if (owner != _processId || !NativeMethods.IsWindowVisible(window))
                return true;
            texts.Append(CultureInfo.InvariantCulture, $"[{ClassOf(window)} {TextOf(window)}: ");
            NativeMethods.EnumChildWindows(window, (child, _) => { texts.Append(CultureInfo.InvariantCulture, $"{ClassOf(child)} {NativeMethods.GetDlgCtrlID(child):X} {TextOf(child)} | "); return true; }, 0);
            texts.Append("] ");
            return true;
        }, 0);
        return texts.ToString();
    }

    private static string ClassOf(nint window)
    {
        var name = new char[64];
        return new string(name, 0, NativeMethods.GetClassName(window, name, name.Length));
    }

    private static string TextOf(nint window)
    {
        var text = new char[1024];
        return new string(text, 0, NativeMethods.GetWindowText(window, text, text.Length));
    }

    /// <summary>Windows Forms ignores a click where another window covers the control, so the form goes to the front first.</summary>
    private void Uncover(nint window, Point point)
    {
        var onScreen = Read(() => Control.FromHandle(window)!.PointToScreen(point));
        nint At() => NativeMethods.WindowFromPoint(onScreen);
        if (At() == window)
            return;

        // First above everything and then above the other normal windows, so that it does not cover its own dialogs.
        var form = Read(() => Control.FromHandle(window)!.FindForm()?.Handle ?? window);
        NativeMethods.SetWindowPos(form, AlwaysOnTop, 0, 0, 0, 0, KeepPlaceAndFocus);
        NativeMethods.SetWindowPos(form, NotAlwaysOnTop, 0, 0, 0, 0, KeepPlaceAndFocus);
        Until(() => At() == window, $"a control to be uncovered at {onScreen}. It is under: {ClassOf(At())} {TextOf(At())}", 5);
    }

    private static Point Middle(Rectangle bounds) => new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

    private void PostClick(nint window, Point point, bool twice = false)
    {
        Uncover(window, point);
        if (RealMouse.IsAllowed)
        {
            RealMouse.Click(Read(() => Control.FromHandle(window)!.PointToScreen(point)), twice);
            return;
        }

        nint position = (point.Y << 16) | (point.X & 0xFFFF);
        NativeMethods.PostMessage(window, MouseMove, 0, position);
        NativeMethods.PostMessage(window, ButtonDown, 1, position);
        NativeMethods.PostMessage(window, ButtonUp, 0, position);
        if (twice)
        {
            NativeMethods.PostMessage(window, DoubleClick, 1, position);
            NativeMethods.PostMessage(window, ButtonUp, 0, position);
        }

        Thread.Sleep(200);
    }

    private static partial class NativeMethods
    {
        internal delegate bool Each(nint window, nint data);

        [DllImport("user32.dll")] internal static extern bool EnumWindows(Each each, nint data);
        [DllImport("user32.dll")] internal static extern int GetDlgCtrlID(nint window);
        [DllImport("user32.dll")] internal static extern nint WindowFromPoint(Point point);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint options);
        [DllImport("user32.dll")] internal static extern bool EnumChildWindows(nint parent, Each each, nint data);
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(nint window, out int processId);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(nint window);
        [DllImport("user32.dll")] internal static extern bool IsWindow(nint window);
        [DllImport("user32.dll")] internal static extern nint GetDlgItem(nint dialog, int id);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] internal static extern bool PostMessage(nint window, uint message, nint first, nint second);
        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)] internal static extern nint SendMessage(nint window, uint message, nint first, string second);
        [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)] internal static extern int GetClassName(nint window, [Out] char[] name, int length);
        [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)] internal static extern int GetWindowText(nint window, [Out] char[] text, int length);
    }
}