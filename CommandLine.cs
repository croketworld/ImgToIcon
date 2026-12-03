using System.Globalization;

namespace CroketWorld.ImgToIcon;

internal enum FitMode
{
    Contain,
    Cover,
    Stretch
}

internal sealed class ConversionOptions
{
    public List<string> Inputs { get; } = [];
    public string Format { get; set; } = "ico";
    public string? OutputDirectory { get; set; }
    public List<int> IconSizes { get; set; } = [16, 24, 32, 48, 64, 128, 256];
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int Quality { get; set; } = 90;
    public string? Background { get; set; }
    public FitMode FitMode { get; set; } = FitMode.Contain;
    public string Suffix { get; set; } = "";
    public bool Overwrite { get; set; }
    public bool Recursive { get; set; }
    public bool Quiet { get; set; }
}

internal enum RequestedAction
{
    Convert,
    Help,
    Formats,
    Version,
    Menu
}

internal sealed record ParseResult(ConversionOptions Options, RequestedAction Action, string? Error = null);

internal static class CommandLine
{
    public static ParseResult Parse(string[] args)
    {
        var options = new ConversionOptions();
        var action = RequestedAction.Convert;
        var optionsEnded = false;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (optionsEnded || argument == "-" || !argument.StartsWith("-", StringComparison.Ordinal))
            {
                options.Inputs.Add(argument);
                continue;
            }

            if (argument == "--")
            {
                optionsEnded = true;
                continue;
            }

            var separator = argument.IndexOf('=');
            var name = separator >= 0 ? argument[..separator] : argument;
            var inlineValue = separator >= 0 ? argument[(separator + 1)..] : null;

            string? TakeValue()
            {
                if (inlineValue is not null)
                    return inlineValue;

                if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
                    return null;

                return args[++index];
            }

            switch (name.ToLowerInvariant())
            {
                case "-h":
                case "--help":
                    action = RequestedAction.Help;
                    break;
                case "--formats":
                    action = RequestedAction.Formats;
                    break;
                case "--version":
                    action = RequestedAction.Version;
                    break;
                case "--menu":
                    action = RequestedAction.Menu;
                    break;
                case "-f":
                case "--format":
                    if (TakeValue() is not { Length: > 0 } format)
                        return Error(options, "Falta el formato después de --format.");
                    if (!ImageConverter.TryNormalizeFormat(format, out var normalized))
                        return Error(options, $"Formato no reconocido: {format}. Usa --formats para ver la lista.");
                    options.Format = normalized;
                    break;
                case "-o":
                case "--out":
                case "--output-dir":
                    if (TakeValue() is not { Length: > 0 } outputDirectory)
                        return Error(options, "Falta una carpeta después de --output-dir.");
                    options.OutputDirectory = outputDirectory;
                    break;
                case "--size":
                    if (TakeValue() is not { Length: > 0 } sizeText)
                        return Error(options, "Indica un tamaño como 256 o 512x256 después de --size.");
                    if (!TryParseSize(sizeText, out var width, out var height))
                        return Error(options, $"Tamaño no válido: {sizeText}. Usa 256 o ancho x alto.");
                    options.Width = width;
                    options.Height = height;
                    break;
                case "--sizes":
                    if (TakeValue() is not { Length: > 0 } sizesText)
                        return Error(options, "Indica tamaños separados por comas después de --sizes.");
                    if (!TryParseIconSizes(sizesText, out var sizes))
                        return Error(options, $"Lista de tamaños ICO no válida: {sizesText}. Valores admitidos: 1–256.");
                    options.IconSizes = sizes;
                    break;
                case "-q":
                case "--quality":
                    if (TakeValue() is not { Length: > 0 } qualityText ||
                        !int.TryParse(qualityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quality) ||
                        quality is < 1 or > 100)
                        return Error(options, "La calidad debe ser un número entre 1 y 100.");
                    options.Quality = quality;
                    break;
                case "--background":
                    if (TakeValue() is not { Length: > 0 } background)
                        return Error(options, "Indica un color hexadecimal como #ffffff después de --background.");
                    options.Background = background;
                    break;
                case "--fit":
                    if (TakeValue() is not { Length: > 0 } fitText)
                        return Error(options, "Indica contain, cover o stretch después de --fit.");
                    if (!Enum.TryParse<FitMode>(fitText, true, out var fitMode))
                        return Error(options, $"Modo de ajuste no válido: {fitText}. Usa contain, cover o stretch.");
                    options.FitMode = fitMode;
                    break;
                case "--suffix":
                    options.Suffix = TakeValue() ?? "";
                    break;
                case "--overwrite":
                    options.Overwrite = true;
                    break;
                case "--no-overwrite":
                    options.Overwrite = false;
                    break;
                case "-r":
                case "--recursive":
                    options.Recursive = true;
                    break;
                case "--quiet":
                    options.Quiet = true;
                    break;
                default:
                    return Error(options, $"Opción no reconocida: {name}. Usa --help para ver la ayuda.");
            }
        }

        return new ParseResult(options, action);
    }

    public static bool TryParseSize(string text, out int width, out int height)
    {
        width = 0;
        height = 0;
        var parts = text.Trim().ToLowerInvariant().Split(['x', '×'], StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 2 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out width))
            return false;

        if (parts.Length == 1)
            height = width;
        else if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height))
            return false;

        return width is >= 1 and <= 16384 && height is >= 1 and <= 16384;
    }

    public static bool TryParseIconSizes(string text, out List<int> sizes)
    {
        sizes = [];
        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) || size is < 1 or > 256)
                return false;
            sizes.Add(size);
        }

        sizes = sizes.Distinct().Order().ToList();
        return sizes.Count > 0;
    }

    private static ParseResult Error(ConversionOptions options, string message) => new(options, RequestedAction.Convert, message);
}
