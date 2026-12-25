using CroketWorld.ImgToIconGUI;
using System.Diagnostics.CodeAnalysis;

namespace CroketWorld.ImgToIconGUIApp;

internal static class Program
{
    private const string MutexName = "Local\\CroketWorld.ImgToIconGUI";

    [STAThread]
    [SuppressMessage("Reliability", "CA1031", Justification = "Startup failures must be routed through the global error-reporting UI rather than escaping Main.")]
    private static void Main(string[] args)
    {
        try
        {
            GuiUnhandledExceptionHandler.Register();
            RunApplication(args);
        }
        catch (Exception exception)
        {
            GuiUnhandledExceptionHandler.ReportStartupException(exception);
        }
    }

    private static void RunApplication(string[] args)
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            var request = new InstanceLaunchRequest
            {
                Arguments = args,
                ActivateOnly = args.Length == 0,
                WorkingDirectory = Environment.CurrentDirectory
            };
            if (!SingleInstancePipeServer.TryForward(request))
            {
                ApplicationConfiguration.Initialize();
                MessageBox.Show(
                    System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es"
                        ? "ImgToIcon ya está abierto, pero no responde. Inténtalo otra vez."
                        : "ImgToIcon is already open but does not respond. Please try again.",
                    "ImgToIcon",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        using var context = new ImgToIconApplicationContext(args);
        try
        {
            Application.Run(context);
        }
        finally
        {
            context.DisposeAsync().AsTask().GetAwaiter().GetResult();
            mutex.ReleaseMutex();
        }
    }
}
