using System.Runtime.InteropServices;

namespace ImgToIconGUI.Tests;

/// <summary>Changes the scale of the first screen, as the settings of Windows do, and puts it back at the end.</summary>
internal sealed class ScreenScale : IDisposable
{
    private const int ReadScale = -3, WriteScale = -4;
    private const uint OnlyActive = 2;
    private const int PathSize = 72, ModeSize = 64;
    private static readonly int[] Steps = [100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500];

    private readonly byte[] _path;
    private readonly int _before;

    public ScreenScale(int percent)
    {
        if (!RealMouse.IsAllowed)
            throw new InvalidOperationException("The scale is only changed in a Windows that is thrown away.");
        Check(NativeMethods.GetDisplayConfigBufferSizes(OnlyActive, out var paths, out var modes), "the number of screens");
        _path = new byte[PathSize * paths];
        Check(NativeMethods.QueryDisplayConfig(OnlyActive, ref paths, _path, ref modes, new byte[ModeSize * modes], 0), "the screens");

        // Windows counts the steps from the one that it recommends for the screen.
        var request = Request(ReadScale, 32);
        Check(NativeMethods.DisplayConfigGetDeviceInfo(request), "the scale");
        var (smallest, largest) = (BitConverter.ToInt32(request, 20), BitConverter.ToInt32(request, 28));
        _before = BitConverter.ToInt32(request, 24);
        var wanted = Array.IndexOf(Steps, percent) + smallest;
        Assert.True(wanted <= largest, $"This screen does not admit {percent} %. Its steps go from {smallest} to {largest}, and it is at {_before}.");
        Write(wanted);
    }

    public void Dispose() => Write(_before);

    private static void Check(int result, string what) => Assert.True(result == 0, $"Windows does not allow {what}: error {result}.");

    private void Write(int step)
    {
        var request = Request(WriteScale, 24);
        BitConverter.TryWriteBytes(request.AsSpan(20), step);
        Check(NativeMethods.DisplayConfigSetDeviceInfo(request), "to change the scale");
        Thread.Sleep(2000);
    }

    /// <summary>The header has the kind, the size, the adapter and the number of the screen.</summary>
    private byte[] Request(int kind, int size)
    {
        var request = new byte[size];
        BitConverter.TryWriteBytes(request, kind);
        BitConverter.TryWriteBytes(request.AsSpan(4), size);
        _path.AsSpan(0, 12).CopyTo(request.AsSpan(8));
        return request;
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll")] internal static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] internal static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] byte[] pathList, ref uint modes, [Out] byte[] modeList, nint topology);
        [DllImport("user32.dll")] internal static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] request);
        [DllImport("user32.dll")] internal static extern int DisplayConfigSetDeviceInfo(byte[] request);
    }
}