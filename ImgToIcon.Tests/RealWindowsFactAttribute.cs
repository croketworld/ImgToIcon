namespace ImgToIcon.Tests;

/// <summary>A test that moves the real mouse or opens the browser. It only runs where IMGTOICON_REAL is 1, such as Windows Sandbox or a machine of GitHub.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RealWindowsFactAttribute : FactAttribute
{
    public RealWindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("IMGTOICON_REAL") != "1")
            Skip = "It moves the real mouse or opens the browser: only in a Windows that is thrown away.";
    }
}
