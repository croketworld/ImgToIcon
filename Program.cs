using System.Reflection;
using System.Text;

namespace CroketWorld.ImgToIcon;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        if (args.Length == 0)
        {
            if (Console.IsInputRedirected)
            {
                Console.WriteLine("No se recibieron rutas. Usa --help para ver la ayuda.");
                return 0;
            }
            return InteractiveMenu.Run(new ConversionOptions());
        }

        var parsed = CommandLine.Parse(args);
        if (parsed.Error is not null)
        {
            Console.Error.WriteLine($"Error: {parsed.Error}\n");
            Console.Error.WriteLine(ImageConverter.GetHelpText());
            return 2;
        }

        switch (parsed.Action)
        {
            case RequestedAction.Help:
                Console.WriteLine(ImageConverter.GetHelpText());
                return 0;
            case RequestedAction.Formats:
                Console.WriteLine(ImageConverter.GetFormatsText());
                return 0;
            case RequestedAction.Version:
                Console.WriteLine($"ImgToIcon {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}");
                return 0;
            case RequestedAction.Menu:
                if (Console.IsInputRedirected)
                {
                    Console.Error.WriteLine("El menú necesita una consola interactiva.");
                    return 2;
                }
                return InteractiveMenu.Run(parsed.Options);
            case RequestedAction.Convert:
                if (parsed.Options.Inputs.Count == 0)
                {
                    Console.Error.WriteLine("Indica al menos una imagen o carpeta, o usa --help.\n");
                    Console.Error.WriteLine(ImageConverter.GetHelpText());
                    return 2;
                }
                return ImageConverter.Convert(parsed.Options).ExitCode;
            default:
                return 2;
        }
    }
}
