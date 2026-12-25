namespace CroketWorld.ImgToIcon;

/// <summary>Provides the interactive console menu for configuring image conversions.</summary>
internal static class InteractiveMenu
{
    /// <summary>Runs the interactive menu with the supplied initial settings.</summary>
    /// <param name="options">The settings to display and modify.</param>
    /// <returns>The process exit code.</returns>
    public static int Run(ConversionOptions options)
    {
        while (true)
        {
            DrawHeader(options);
            ConsoleOutput.WriteLine(Local.T("  1  Convertir imágenes", "  1  Convert images"));
            ConsoleOutput.WriteLine(Local.T("  2  Formato de salida", "  2  Output format"));
            ConsoleOutput.WriteLine(Local.T("  3  Carpeta de salida", "  3  Output folder"));
            ConsoleOutput.WriteLine(Local.T("  4  Ajustes de conversión", "  4  Conversion settings"));
            ConsoleOutput.WriteLine(Local.T("  5  Ayuda completa", "  5  Full help"));
            ConsoleOutput.WriteLine(Local.T("  6  Idioma: español", "  6  Language: English"));
            ConsoleOutput.WriteLine(Local.T("  7  Informar de un problema", "  7  Report a problem"));
            ConsoleOutput.WriteLine(Local.T("  0  Salir", "  0  Exit"));
            ConsoleOutput.Write(Local.T("\n  Elige una opción: ", "\n  Choose an option: "));

            var choice = Console.ReadLine()?.Trim();
            switch (choice)
            {
                case "1":
                    ConvertFromMenu(options);
                    break;
                case "2":
                    ChooseFormat(options);
                    break;
                case "3":
                    ChooseOutputDirectory(options);
                    break;
                case "4":
                    Configure(options);
                    break;
                case "5":
                    ConsoleOutput.WriteLine();
                    ConsoleOutput.WriteLine(ImageConverter.GetHelpText());
                    Pause();
                    break;
                case "6":
                    Local.TryUse(Local.IsSpanish ? "en" : "es");
                    break;
                case "7":
                    Program.OpenSupport();
                    Pause();
                    break;
                case "0":
                    ConsoleOutput.WriteLine(Local.T("Hasta pronto.", "Goodbye."));
                    return 0;
                case null:
                    return 0;
                default:
                    Message(Local.T("Esa opción no está en el menú.", "That option is not in the menu."));
                    break;
            }
        }
    }

    private static void ConvertFromMenu(ConversionOptions settings)
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine(Local.T("Introduce una ruta por línea. Puedes arrastrar archivos a la consola.", "Type one path per line. You can drag files to the console."));
        ConsoleOutput.WriteLine(Local.T("Escribe varias rutas en una línea separadas por |, o pulsa Enter para terminar.", "Type several paths in a line separated by |, or press Enter to finish."));
        ConsoleOutput.WriteLine(Local.T("Una carpeta se procesa en el nivel actual; activa Recorrer subcarpetas en Ajustes si hace falta.", "Subfolders are only included if you turn that on in the settings."));

        var inputs = new List<string>();
        while (true)
        {
            ConsoleOutput.Write(Local.T("  Ruta: ", "  Path: "));
            var line = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
                break;

            foreach (var item in line.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var path = item.Trim().Trim('"');
                if (path.Length > 0)
                    inputs.Add(path);
            }
        }

        if (inputs.Count == 0)
            return;

        var job = settings.Clone();
        job.Quiet = false;
        job.Inputs.Clear();
        job.Inputs.AddRange(inputs);
        ConsoleOutput.WriteLine();
        Program.RunConversion(job);
        Pause();
    }

    private static void ChooseFormat(ConversionOptions options)
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine(ImageConverter.GetFormatsText());
        ConsoleOutput.Write(Local.T("Formato (actual: " + options.Format + ", Enter para cancelar): ", "Format (current: " + options.Format + ", Enter to cancel): "));
        var input = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(input))
            return;
        if (ImageConverter.TryNormalizeFormat(input, out var format))
            options.Format = format;
        else
            Message(Local.T("Formato no reconocido.", "Unknown format."));
    }

    private static void ChooseOutputDirectory(ConversionOptions options)
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine(Local.T("Deja la ruta vacía para guardar junto a cada imagen con las carpetas alternativas automáticas.", "Leave it empty to save next to each image."));
        ConsoleOutput.Write(Local.T("Carpeta de salida: ", "Output folder: "));
        var input = Console.ReadLine()?.Trim().Trim('"');
        options.OutputDirectory = string.IsNullOrWhiteSpace(input) ? null : input;
    }

    private static void Configure(ConversionOptions options)
    {
        while (true)
        {
            ConsoleOutput.WriteLine();
            ConsoleOutput.WriteLine(Local.T("AJUSTES", "SETTINGS"));
            ConsoleOutput.WriteLine(Local.T($"  1  Tamaño raster        {FormatSize(options.Width, options.Height)}", $"  1  Image size           {FormatSize(options.Width, options.Height)}"));
            ConsoleOutput.WriteLine(Local.T($"  2  Tamaños ICO          {string.Join(",", options.IconSizes)}", $"  2  ICO sizes            {string.Join(",", options.IconSizes)}"));
            ConsoleOutput.WriteLine(Local.T($"  3  Calidad JPG/WebP     {options.Quality}", $"  3  JPG/WebP quality     {options.Quality}"));
            ConsoleOutput.WriteLine(Local.T($"  4  Ajuste de imagen     {options.FitMode.ToString().ToUpperInvariant()}", $"  4  Fit                  {options.FitMode.ToString().ToUpperInvariant()}"));
            ConsoleOutput.WriteLine(Local.T($"  5  Fondo                 {options.Background ?? "automático/transparente"}", $"  5  Background           {options.Background ?? "automatic/transparent"}"));
            ConsoleOutput.WriteLine(Local.T($"  6  Sufijo                {(options.Suffix.Length == 0 ? "(ninguno)" : options.Suffix)}", $"  6  Suffix               {(options.Suffix.Length == 0 ? "(none)" : options.Suffix)}"));
            ConsoleOutput.WriteLine(Local.T($"  7  Sobrescribir          {(options.Overwrite ? "sí" : "no")}", $"  7  Overwrite            {(options.Overwrite ? "yes" : "no")}"));
            ConsoleOutput.WriteLine(Local.T($"  8  Recorrer subcarpetas  {(options.Recursive ? "sí" : "no")}", $"  8  Include subfolders   {(options.Recursive ? "yes" : "no")}"));
            ConsoleOutput.WriteLine($"  9  SVG                   {(options.SvgMode == SvgMode.Trace ? "TRACE" : "EMBED")}, {options.SvgColours} {Local.T("colores", "colours")}");
            ConsoleOutput.WriteLine(Local.T("  0  Volver", "  0  Back"));
            ConsoleOutput.Write(Local.T("Opción: ", "Option: "));

            switch (Console.ReadLine()?.Trim())
            {
                case "1":
                    ConsoleOutput.Write(Local.T("Tamaño N o ANxAL, vacío para conservar dimensiones: ", "Size N or WxH, empty to keep the dimensions: "));
                    var size = Console.ReadLine()?.Trim();
                    if (string.IsNullOrWhiteSpace(size))
                    {
                        options.Width = null;
                        options.Height = null;
                    }
                    else if (CommandLine.TryParseSize(size, out var width, out var height))
                    {
                        options.Width = width;
                        options.Height = height;
                    }
                    else
                    {
                        Message(Local.T("Tamaño no válido.", "Invalid size."));
                    }
                    break;
                case "2":
                    ConsoleOutput.Write(Local.T("Tamaños ICO separados por comas: ", "ICO sizes separated by commas: "));
                    var sizes = Console.ReadLine();
                    if (!string.IsNullOrWhiteSpace(sizes) && CommandLine.TryParseIconSizes(sizes, out var parsedSizes))
                        options.IconSizes = parsedSizes;
                    else if (!string.IsNullOrWhiteSpace(sizes))
                        Message(Local.T("Lista no válida. Cada tamaño debe estar entre 1 y 256.", "Invalid list. Each size must be from 1 to 256."));
                    break;
                case "3":
                    ConsoleOutput.Write(Local.T("Calidad 1–100: ", "Quality 1–100: "));
                    if (int.TryParse(Console.ReadLine(), out var quality) && quality is >= 1 and <= 100)
                        options.Quality = quality;
                    else
                        Message(Local.T("La calidad debe estar entre 1 y 100.", "The quality must be from 1 to 100."));
                    break;
                case "4":
                    ConsoleOutput.Write(Local.T("Modo contain, cover o stretch: ", "Fit contain, cover or stretch: "));
                    if (Enum.TryParse<FitMode>(Console.ReadLine(), true, out var fitMode) && Enum.IsDefined(fitMode))
                        options.FitMode = fitMode;
                    else
                        Message(Local.T("Modo no reconocido.", "Unknown option."));
                    break;
                case "5":
                    ConsoleOutput.Write(Local.T("Color #RGB/#RRGGBB; vacío para automático/transparente: ", "Colour #RGB/#RRGGBB; empty for automatic/transparent: "));
                    var background = Console.ReadLine()?.Trim();
                    if (ImageConverter.IsBackground(background))
                        options.Background = string.IsNullOrEmpty(background) ? null : background;
                    else
                        Message(Local.T("Color no válido.", "Invalid colour."));
                    break;
                case "6":
                    ConsoleOutput.Write(Local.T("Texto para añadir al nombre, vacío para quitarlo: ", "Text to add to the name, empty to remove it: "));
                    options.Suffix = Console.ReadLine() ?? "";
                    break;
                case "7":
                    options.Overwrite = !options.Overwrite;
                    break;
                case "8":
                    options.Recursive = !options.Recursive;
                    break;
                case "9":
                    ConsoleOutput.Write(Local.T("SVG con formas (trace) o con los píxeles (embed): ", "SVG with shapes (trace) or with the pixels (embed): "));
                    if (Enum.TryParse<SvgMode>(Console.ReadLine(), true, out var svgMode) && Enum.IsDefined(svgMode))
                        options.SvgMode = svgMode;
                    else
                        Message(Local.T("Modo no reconocido.", "Unknown option."));
                    if (options.SvgMode != SvgMode.Trace)
                        break;
                    ConsoleOutput.Write(Local.T("Máximo de colores, 2–256: ", "Most colours, 2–256: "));
                    if (int.TryParse(Console.ReadLine(), out var colours) && colours is >= 2 and <= 256)
                        options.SvgColours = colours;
                    else
                        Message(Local.T("El número de colores debe estar entre 2 y 256.", "The number of colours must be from 2 to 256."));
                    break;
                case "0":
                case null:
                    return;
                default:
                    Message(Local.T("Esa opción no está en el menú.", "That option is not in the menu."));
                    break;
            }
        }
    }

    private static void DrawHeader(ConversionOptions options)
    {
        if (!Console.IsOutputRedirected)
            Console.Clear();
        Console.ForegroundColor = ConsoleColor.Cyan;
        ConsoleOutput.WriteLine("╭──────────────────────────────────────────────────────────╮");
        ConsoleOutput.WriteLine("│  ◉  IMG TO ICON                                          │");
        ConsoleOutput.WriteLine(Local.T("│     Conversor de imágenes · CroketWorld                  │", "│     Image converter · CroketWorld                        │"));
        ConsoleOutput.WriteLine("╰──────────────────────────────────────────────────────────╯");
        Console.ResetColor();
        ConsoleOutput.WriteLine(Local.T($"  Salida: {options.Format.ToUpperInvariant()}   ·   Carpeta: {options.OutputDirectory ?? "automática"}", $"  Output: {options.Format.ToUpperInvariant()}   ·   Folder: {options.OutputDirectory ?? "automatic"}"));
        ConsoleOutput.WriteLine();
    }

    private static string FormatSize(int? width, int? height) =>
        width is null || height is null ? "original" : $"{width}x{height}";

    private static void Message(string message)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        ConsoleOutput.WriteLine(message);
        Console.ResetColor();
        Pause();
    }

    private static void Pause()
    {
        ConsoleOutput.WriteLine(Local.T("\nPulsa Enter para continuar...", "\nPress Enter to continue..."));
        Console.ReadLine();
    }
}
