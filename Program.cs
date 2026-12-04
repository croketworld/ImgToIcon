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

        if (args.Length == 0)
        {
            if (Console.IsInputRedirected)
            {
                ConsoleOutput.WriteLine("No se recibieron rutas. Usa --help para ver la ayuda.");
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
                ConsoleOutput.WriteLine($"ImgToIcon {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}");
                return 0;
            case RequestedAction.Menu:
                if (Console.IsInputRedirected)
                {
                    ConsoleOutput.WriteError("El menú necesita una consola interactiva.");
                    return 2;
                }
                return InteractiveMenu.Run(parsed.Options);
            case RequestedAction.Convert:
                if (parsed.Options.Inputs.Count == 0)
                {
                    ConsoleOutput.WriteError("Indica al menos una imagen o carpeta, o usa --help.\n");
                    ConsoleOutput.WriteError(ImageConverter.GetHelpText());
                    return 2;
                }
                return RunConversion(parsed.Options);
            default:
                return 2;
        }
    }

    private static int RunConversion(ConversionOptions options)
    {
        var reporter = new ConsoleConversionReporter(options.Quiet);
        var summary = ImageConverter.Convert(options, reporter);
        reporter.WriteSummary(summary);
        return summary.ExitCode;
    }
}
