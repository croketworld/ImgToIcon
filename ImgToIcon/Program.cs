using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace CroketWorld.ImgToIcon;

/// <summary>Provides the command-line entry point for ImgToIcon.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        CrkwExceptionsHandler.RegisterConsoleHandlers();
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        return Run(args);
    }

    /// <summary>Does what the arguments ask for.</summary>
    /// <returns>The process exit code.</returns>
    internal static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            if (Console.IsInputRedirected)
            {
                ConsoleOutput.WriteLine(Local.T("No se recibieron rutas. Usa --help para ver la ayuda.", "No paths were received. Use --help to see the help."));
                return 0;
            }
            return InteractiveMenu.Run(new ConversionOptions());
        }

        var parsed = CommandLine.Parse(args);
        if (parsed.Error is not null)
        {
            ConsoleOutput.WriteError($"Error: {parsed.Error}\n");
            ConsoleOutput.WriteError(ImageConverter.GetHelpText());
            return 2;
        }

        switch (parsed.Action)
        {
            case RequestedAction.Help:
                ConsoleOutput.WriteLine(ImageConverter.GetHelpText());
                return 0;
            case RequestedAction.Formats:
                ConsoleOutput.WriteLine(ImageConverter.GetFormatsText());
                return 0;
            case RequestedAction.Version:
                ConsoleOutput.WriteLine($"ImgToIcon {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.1"}");
                return 0;
            case RequestedAction.Support:
                return OpenSupport();
            case RequestedAction.Menu:
                if (Console.IsInputRedirected)
                {
                    ConsoleOutput.WriteError(Local.T("El menú necesita una consola interactiva.", "The menu needs an interactive console."));
                    return 2;
                }
                return InteractiveMenu.Run(parsed.Options);
            case RequestedAction.Convert:
                if (parsed.Options.Inputs.Count == 0)
                {
                    ConsoleOutput.WriteError(Local.T("Indica al menos una imagen o carpeta, o usa --help.\n", "Give at least one image or folder, or use --help.\n"));
                    ConsoleOutput.WriteError(ImageConverter.GetHelpText());
                    return 2;
                }
                return RunConversion(parsed.Options);
            default:
                return 2;
        }
    }

    /// <summary>Converts, and shows and records the result.</summary>
    internal static int RunConversion(ConversionOptions options)
    {
        var reporter = new ConsoleConversionReporter(options.Quiet);
        var summary = ImageConverter.Convert(options, reporter);
        reporter.WriteSummary(summary);
        if (options.LogPath is null || ConversionLog.TryWrite(options.LogPath, summary) is not { } error)
            return summary.ExitCode;
        ConsoleOutput.WriteError(error);
        return 1;
    }

    /// <summary>Shows the address to report problems and tries to open it.</summary>
    internal static int OpenSupport()
    {
        ConsoleOutput.WriteLine(CrkwExceptionsHandler.ReportUrl);
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(CrkwExceptionsHandler.ReportUrl) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            // There is no browser. The address is already on the screen.
        }

        return 0;
    }
}
