using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ImgToIconGUI.Tests;

/// <summary>Moves the real pointer and presses its real button. It only works in a Windows that is thrown away.</summary>
internal static class RealMouse
{
    private const uint LeftDown = 0x2, LeftUp = 0x4;

    /// <summary>Gets a value indicating whether IMGTOICON_REAL is 1.</summary>
    public static bool IsAllowed => Environment.GetEnvironmentVariable("IMGTOICON_REAL") == "1";

    public static void Click(Point point, bool twice = false)
    {
        if (!IsAllowed)
            throw new InvalidOperationException("The real mouse is only for a Windows that is thrown away.");
        if (!NativeMethods.SetCursorPos(point.X, point.Y))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        Thread.Sleep(50);
        Assert.True(NativeMethods.GetCursorPos(out var place) && place == point, $"The pointer is at {place} and not at {point}.");

        NativeMethods.Input[] click = [Button(LeftDown), Button(LeftUp)];
        NativeMethods.Input[] all = twice ? [.. click, .. click] : click;
        if (NativeMethods.SendInput((uint)all.Length, all, Marshal.SizeOf<NativeMethods.Input>()) != all.Length)
            throw new Win32Exception(Marshal.GetLastPInvokeError());

        // Otherwise the next click in the same place would count as the second one of a double click.
        Thread.Sleep((int)NativeMethods.GetDoubleClickTime() + 50);
    }

    private static NativeMethods.Input Button(uint flags) => new() { Flags = flags };

    private static class NativeMethods
    {
        /// <summary>INPUT with a MOUSEINPUT inside, in 64 bits.</summary>
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        internal struct Input
        {
            [FieldOffset(0)] public uint Type;
            [FieldOffset(20)] public uint Flags;
        }

        [DllImport("user32.dll", SetLastError = true)] internal static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll", SetLastError = true)] internal static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("user32.dll")] internal static extern uint GetDoubleClickTime();
    }
}