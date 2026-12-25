using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace CroketWorld.ImgToIcon;

/// <summary>Defines how an image is fitted into a requested output size.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
[SuppressMessage("Design", "CA1515", Justification = "The converter settings API is shared with the ImgToIconGUI project.")]
public enum FitMode
{
    /// <summary>Scales the image to fit while preserving its aspect ratio.</summary>
    Contain,

    /// <summary>Scales and crops the image to fill the requested size.</summary>
    Cover,

    /// <summary>Scales the image independently on each axis.</summary>
    Stretch
}

/// <summary>Defines how pixels are written in an SVG file.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
[SuppressMessage("Design", "CA1515", Justification = "The converter settings API is shared with the ImgToIconGUI project.")]
public enum SvgMode
{
    /// <summary>Draws the image again with shapes that can be enlarged without losing quality.</summary>
    Trace,

    /// <summary>Stores the pixels inside the file, without changes.</summary>
    Embed
}

/// <summary>Stores input paths and conversion settings for one command invocation.</summary>
[SuppressMessage("Design", "CA1515", Justification = "The converter settings API is shared with the ImgToIconGUI project.")]
[SuppressMessage("Design", "CA1002", Justification = "Mutable lists are the command-line and GUI batch-options contract.")]
[SuppressMessage("Design", "CA2227", Justification = "Mutable settings properties are required by the command-line parser and GUI editor.")]
public sealed class ConversionOptions
{
    /// <summary>Gets the input image paths and directories.</summary>
    public List<string> Inputs { get; } = [];

    /// <summary>Gets or sets the normalized output format name.</summary>
    public string Format { get; set; } = "ico";

    /// <summary>Gets or sets an explicit output directory, or <see langword="null"/> for automatic selection.</summary>
    public string? OutputDirectory { get; set; }

    /// <summary>Gets or sets the resolutions to include in a generated ICO file.</summary>
    public List<int> IconSizes { get; set; } = [16, 24, 32, 48, 64, 128, 256];

    /// <summary>Gets or sets the requested raster output width, when resizing is enabled.</summary>
    public int? Width { get; set; }

    /// <summary>Gets or sets the requested raster output height, when resizing is enabled.</summary>
    public int? Height { get; set; }

    /// <summary>Gets or sets the lossy encoder quality from 1 to 100.</summary>
    public int Quality { get; set; } = 90;

    /// <summary>Gets or sets a hexadecimal padding and JPEG background colour.</summary>
    public string? Background { get; set; }

    /// <summary>Gets or sets the image fitting mode for resized raster outputs.</summary>
    public FitMode FitMode { get; set; } = FitMode.Contain;

    /// <summary>Gets or sets how pixels are written in an SVG file.</summary>
    public SvgMode SvgMode { get; set; } = SvgMode.Trace;

    /// <summary>Gets or sets the maximum number of colours, from 2 to 256, of a traced SVG.</summary>
    public int SvgColours { get; set; } = 24;

    /// <summary>Gets or sets text appended to each output base name.</summary>
    public string Suffix { get; set; } = "";

    /// <summary>Gets or sets whether existing output files may be replaced.</summary>
    public bool Overwrite { get; set; }

    /// <summary>Gets or sets whether input directories are searched recursively.</summary>
    public bool Recursive { get; set; }

    /// <summary>Gets or sets whether successful conversion messages are hidden.</summary>
    public bool Quiet { get; set; }

    /// <summary>Gets or sets the file where the results and the errors are added, or null.</summary>
    public string? LogPath { get; set; }

    /// <summary>Copies the settings and the inputs.</summary>
    /// <returns>Settings that can change without affecting these.</returns>
    public ConversionOptions Clone()
    {
        var clone = new ConversionOptions
        {
            Format = Format,
            OutputDirectory = OutputDirectory,
            IconSizes = [.. IconSizes],
            Width = Width,
            Height = Height,
            Quality = Quality,
            Background = Background,
            FitMode = FitMode,
            SvgMode = SvgMode,
            SvgColours = SvgColours,
            Suffix = Suffix,
            Overwrite = Overwrite,
            Recursive = Recursive,
            Quiet = Quiet,
            LogPath = LogPath
        };
        clone.Inputs.AddRange(Inputs);
        return clone;
    }
}

/// <summary>Identifies the command-line action requested by the user.</summary>
[SuppressMessage("Design", "CA1515", Justification = "The parser API is shared with the ImgToIconGUI project.")]
public enum RequestedAction
{
    /// <summary>Convert the supplied input paths.</summary>
    Convert,

    /// <summary>Display command-line help.</summary>
    Help,

    /// <summary>Display the supported output formats.</summary>
    Formats,

    /// <summary>Display the application version.</summary>
    Version,

    /// <summary>Open the interactive console menu.</summary>
    Menu,

    /// <summary>Open the page to report problems.</summary>
    Support
}

/// <summary>Contains parsed command-line settings and any parsing error.</summary>
[SuppressMessage("Design", "CA1515", Justification = "The parser API is shared with the ImgToIconGUI project.")]
public sealed record ParseResult
{
    /// <summary>Initializes a parsed command-line result.</summary>
    /// <param name="options">The parsed conversion settings.</param>
    /// <param name="action">The requested application action.</param>
    /// <param name="error">An error message, if parsing failed.</param>
    public ParseResult(ConversionOptions options, RequestedAction action, string? error = null)
    {
        Options = options;
        Action = action;
        Error = error;
    }

    /// <summary>Gets the parsed conversion settings.</summary>
    public ConversionOptions Options { get; }

    /// <summary>Gets the requested application action.</summary>
    public RequestedAction Action { get; }

    /// <summary>Gets the parsing error, if any.</summary>
    public string? Error { get; }
}

/// <summary>Parses command-line arguments and validates conversion options.</summary>
[SuppressMessage("Design", "CA1515", Justification = "The public parser is the GUI project's command-line API.")]
public static class CommandLine
{
    /// <summary>Parses command-line arguments into settings and an application action.</summary>
    /// <param name="args">The process arguments.</param>
    /// <returns>The parsed settings, action, and optional error.</returns>
    public static ParseResult Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var options = new ConversionOptions();
        var action = RequestedAction.Convert;
        var optionsEnded = false;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (optionsEnded || argument == "-" || !argument.StartsWith('-', StringComparison.Ordinal))
            {
                options.Inputs.Add(argument);
                continue;
            }

            if (argument == "--")
            {
                optionsEnded = true;
                continue;
            }

            var separator = argument.IndexOf('=', StringComparison.Ordinal);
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

            switch (name.ToUpperInvariant())
            {
                case "-H":
                case "--HELP":
                    action = RequestedAction.Help;
                    break;
                case "--FORMATS":
                    action = RequestedAction.Formats;
                    break;
                case "--VERSION":
                    action = RequestedAction.Version;
                    break;
                case "--MENU":
                    action = RequestedAction.Menu;
                    break;
                case "--LANG":
                    if (!Local.TryUse(TakeValue()))
                        return Error(options, Local.T("Indica es o en después de --lang.", "--lang needs es or en."));
                    break;
                case "-F":
                case "--FORMAT":
                    if (TakeValue() is not { Length: > 0 } format)
                        return Error(options, Local.T("Falta el formato después de --format.", "--format needs a format."));
                    if (!ImageConverter.TryNormalizeFormat(format, out var normalized))
                        return Error(options, Local.T($"Formato no reconocido: {format}. Usa --formats para ver la lista.", $"Unknown format: {format}. Use --formats to see the list."));
                    options.Format = normalized;
                    break;
                case "-O":
                case "--OUT":
                case "--OUTPUT-DIR":
                    if (TakeValue() is not { Length: > 0 } outputDirectory)
                        return Error(options, Local.T("Falta una carpeta después de --output-dir.", "--output-dir needs a folder."));
                    options.OutputDirectory = outputDirectory;
                    break;
                case "--SIZE":
                    if (TakeValue() is not { Length: > 0 } sizeText)
                        return Error(options, Local.T("Indica un tamaño como 256 o 512x256 después de --size.", "--size needs a size such as 256 or 512x256."));
                    if (!TryParseSize(sizeText, out var width, out var height))
                        return Error(options, Local.T($"Tamaño no válido: {sizeText}. Usa 256 o ancho x alto.", $"Invalid size: {sizeText}. Use 256 or width x height."));
                    options.Width = width;
                    options.Height = height;
                    break;
                case "--SIZES":
                    if (TakeValue() is not { Length: > 0 } sizesText)
                        return Error(options, Local.T("Indica tamaños separados por comas después de --sizes.", "--sizes needs sizes separated by commas."));
                    if (!TryParseIconSizes(sizesText, out var sizes))
                        return Error(options, Local.T($"Lista de tamaños ICO no válida: {sizesText}. Valores admitidos: 1–256.", $"Invalid list of ICO sizes: {sizesText}. Values from 1 to 256."));
                    options.IconSizes = sizes;
                    break;
                case "-Q":
                case "--QUALITY":
                    if (TakeValue() is not { Length: > 0 } qualityText ||
                        !int.TryParse(qualityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quality) ||
                        quality is < 1 or > 100)
                        return Error(options, Local.T("La calidad debe ser un número entre 1 y 100.", "The quality must be a number from 1 to 100."));
                    options.Quality = quality;
                    break;
                case "--BACKGROUND":
                    if (TakeValue() is not { Length: > 0 } background)
                        return Error(options, Local.T("Indica un color hexadecimal como #ffffff después de --background.", "--background needs a hexadecimal colour such as #ffffff."));
                    if (!ImageConverter.IsBackground(background))
                        return Error(options, Local.T($"Color hexadecimal no válido: {background}. Usa #RGB o #RRGGBB.", $"Invalid hexadecimal colour: {background}. Use #RGB or #RRGGBB."));
                    options.Background = background;
                    break;
                case "--FIT":
                    if (TakeValue() is not { Length: > 0 } fitText)
                        return Error(options, Local.T("Indica contain, cover o stretch después de --fit.", "--fit needs contain, cover or stretch."));
                    if (!Enum.TryParse<FitMode>(fitText, true, out var fitMode) || !Enum.IsDefined(fitMode))
                        return Error(options, Local.T($"Modo de ajuste no válido: {fitText}. Usa contain, cover o stretch.", $"Invalid fit: {fitText}. Use contain, cover or stretch."));
                    options.FitMode = fitMode;
                    break;
                case "--SVG":
                    if (TakeValue() is not { Length: > 0 } svgText || !Enum.TryParse<SvgMode>(svgText, true, out var svgMode) || !Enum.IsDefined(svgMode))
                        return Error(options, Local.T("Indica trace (formas) o embed (píxeles dentro del SVG) después de --svg.", "--svg needs trace (shapes) or embed (pixels inside the SVG)."));
                    options.SvgMode = svgMode;
                    break;
                case "--COLORS":
                case "--COLOURS":
                    if (TakeValue() is not { Length: > 0 } coloursText ||
                        !int.TryParse(coloursText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var colours) ||
                        colours is < 2 or > 256)
                        return Error(options, Local.T("El número de colores debe estar entre 2 y 256.", "The number of colours must be from 2 to 256."));
                    options.SvgColours = colours;
                    break;
                case "--SUFFIX":
                    options.Suffix = TakeValue() ?? "";
                    break;
                case "--OVERWRITE":
                    options.Overwrite = true;
                    break;
                case "--NO-OVERWRITE":
                    options.Overwrite = false;
                    break;
                case "-R":
                case "--RECURSIVE":
                    options.Recursive = true;
                    break;
                case "--LOG":
                    options.LogPath = TakeValue();
                    if (string.IsNullOrWhiteSpace(options.LogPath))
                        return Error(options, Local.T("Falta un archivo después de --log.", "--log needs a file."));
                    break;
                case "--SUPPORT":
                    action = RequestedAction.Support;
                    break;
                case "--SILENT":
                case "--QUIET":
                    options.Quiet = true;
                    break;
                default:
                    return Error(options, Local.T($"Opción no reconocida: {name}. Usa --help para ver la ayuda.", $"Unknown option: {name}. Use --help to see the help."));
            }
        }

        return new ParseResult(options, action);
    }

    /// <summary>Parses a square or width-by-height raster size.</summary>
    /// <param name="text">A size such as <c>256</c> or <c>512x256</c>.</param>
    /// <param name="width">Receives the parsed width.</param>
    /// <param name="height">Receives the parsed height.</param>
    /// <returns><see langword="true"/> when the size is valid.</returns>
    public static bool TryParseSize(string text, out int width, out int height)
    {
        ArgumentNullException.ThrowIfNull(text);
        width = 0;
        height = 0;
        var parts = text.Trim().Split(['x', 'X', '×'], StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 2 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out width))
            return false;

        if (parts.Length == 1)
            height = width;
        else if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height))
            return false;

        return width is >= 1 and <= 16384 && height is >= 1 and <= 16384;
    }

    /// <summary>Parses a comma-separated list of ICO image dimensions.</summary>
    /// <param name="text">The size list, such as <c>16,32,48,256</c>.</param>
    /// <param name="sizes">Receives the distinct sizes in ascending order.</param>
    /// <returns><see langword="true"/> when all sizes are between 1 and 256 pixels.</returns>
    [SuppressMessage("Design", "CA1002", Justification = "This parser returns the mutable list assigned to the shared conversion options.")]
    public static bool TryParseIconSizes(string text, out List<int> sizes)
    {
        ArgumentNullException.ThrowIfNull(text);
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
