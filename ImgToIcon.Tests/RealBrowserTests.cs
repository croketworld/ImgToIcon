using System.Diagnostics;
using CroketWorld.ImgToIcon;

namespace ImgToIcon.Tests;

/// <summary>The real console program with the real browser.</summary>
public sealed class RealBrowserTests
{
    [RealWindowsFact]
    public void SupportOpensTheBrowser() => RealBrowser.AssertOpens(CrkwExceptionsHandler.ReportUrl, static () =>
    {
        using var process = Process.Start(new ProcessStartInfo("dotnet", $"\"{Path.Combine(AppContext.BaseDirectory, "ImgToIcon.dll")}\" --support") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        Assert.Contains(CrkwExceptionsHandler.ReportUrl, process.StandardOutput.ReadToEnd(), StringComparison.Ordinal);
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    });
}
