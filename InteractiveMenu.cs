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
            ConsoleOutput.WriteLine("  1  Convertir imágenes");
            ConsoleOutput.WriteLine("  2  Formato de salida");
            ConsoleOutput.WriteLine("  3  Carpeta de salida");
            ConsoleOutput.WriteLine("  4  Ajustes de conversión");
            ConsoleOutput.WriteLine("  5  Ayuda completa");
            ConsoleOutput.WriteLine("  0  Salir");
            ConsoleOutput.Write("\n  Elige una opción: ");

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
                case "0":
                    ConsoleOutput.WriteLine("Hasta pronto.");
                    return 0;
                case null:
                    return 0;
                default:
                    Message("Esa opción no está en el menú.");
                    break;
            }
        }
    }

    private static void ConvertFromMenu(ConversionOptions settings)
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Introduce una ruta por línea. Puedes arrastrar archivos a la consola.");
        ConsoleOutput.WriteLine("Escribe varias rutas en una línea separadas por |, o pulsa Enter para terminar.");
        ConsoleOutput.WriteLine("Una carpeta se procesa en el nivel actual; activa Recorrer subcarpetas en Ajustes si hace falta.");

        var inputs = new List<string>();
        while (true)
        {
            ConsoleOutput.Write("  Ruta: ");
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

        var job = new ConversionOptions
        {
            Format = settings.Format,
            OutputDirectory = settings.OutputDirectory,
            IconSizes = [.. settings.IconSizes],
            Width = settings.Width,
            Height = settings.Height,
            Quality = settings.Quality,
            Background = settings.Background,
            FitMode = settings.FitMode,
            Suffix = settings.Suffix,
            Overwrite = settings.Overwrite,
            Recursive = settings.Recursive,
            Quiet = false
        };
        job.Inputs.AddRange(inputs);
        ConsoleOutput.WriteLine();
        var reporter = new ConsoleConversionReporter(quiet: false);
        var summary = ImageConverter.Convert(job, reporter);
        reporter.WriteSummary(summary);
        Pause();
    }

    private static void ChooseFormat(ConversionOptions options)
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine(ImageConverter.GetFormatsText());
        ConsoleOutput.Write("Formato (actual: " + options.Format + ", Enter para cancelar): ");
        var input = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(input))
            return;
        if (ImageConverter.TryNormalizeFormat(input, out var format))
            options.Format = format;
        else
            Message("Formato no reconocido.");
    }

    private static void ChooseOutputDirectory(ConversionOptions options)
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Deja la ruta vacía para guardar junto a cada imagen con las carpetas alternativas automáticas.");
        ConsoleOutput.Write("Carpeta de salida: ");
        var input = Console.ReadLine()?.Trim().Trim('"');
        options.OutputDirectory = string.IsNullOrWhiteSpace(input) ? null : input;
    }

    private static void Configure(ConversionOptions options)
    {
        while (true)
        {
            ConsoleOutput.WriteLine();
            ConsoleOutput.WriteLine("AJUSTES");
            ConsoleOutput.WriteLine($"  1  Tamaño raster        {FormatSize(options.Width, options.Height)}");
            ConsoleOutput.WriteLine($"  2  Tamaños ICO          {string.Join(",", options.IconSizes)}");
            ConsoleOutput.WriteLine($"  3  Calidad JPG/WebP     {options.Quality}");
            ConsoleOutput.WriteLine($"  4  Ajuste de imagen     {options.FitMode.ToString().ToUpperInvariant()}");
            ConsoleOutput.WriteLine($"  5  Fondo                 {options.Background ?? "automático/transparente"}");
            ConsoleOutput.WriteLine($"  6  Sufijo                {(options.Suffix.Length == 0 ? "(ninguno)" : options.Suffix)}");
            ConsoleOutput.WriteLine($"  7  Sobrescribir          {(options.Overwrite ? "sí" : "no")}");
            ConsoleOutput.WriteLine($"  8  Recorrer subcarpetas  {(options.Recursive ? "sí" : "no")}");
            ConsoleOutput.WriteLine("  0  Volver");
            ConsoleOutput.Write("Opción: ");

            switch (Console.ReadLine()?.Trim())
            {
                case "1":
                    ConsoleOutput.Write("Tamaño N o ANxAL, vacío para conservar dimensiones: ");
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
                        Message("Tamaño no válido.");
                    }
                    break;
                case "2":
                    ConsoleOutput.Write("Tamaños ICO separados por comas: ");
                    var sizes = Console.ReadLine();
                    if (!string.IsNullOrWhiteSpace(sizes) && CommandLine.TryParseIconSizes(sizes, out var parsedSizes))
                        options.IconSizes = parsedSizes;
                    else if (!string.IsNullOrWhiteSpace(sizes))
                        Message("Lista no válida. Cada tamaño debe estar entre 1 y 256.");
                    break;
                case "3":
                    ConsoleOutput.Write("Calidad 1–100: ");
                    if (int.TryParse(Console.ReadLine(), out var quality) && quality is >= 1 and <= 100)
                        options.Quality = quality;
                    else
                        Message("La calidad debe estar entre 1 y 100.");
                    break;
                case "4":
                    ConsoleOutput.Write("Modo contain, cover o stretch: ");
                    if (Enum.TryParse<FitMode>(Console.ReadLine(), true, out var fitMode))
                        options.FitMode = fitMode;
                    else
                        Message("Modo no reconocido.");
                    break;
                case "5":
                    ConsoleOutput.Write("Color #RGB/#RRGGBB; vacío para automático/transparente: ");
                    var background = Console.ReadLine()?.Trim();
                    options.Background = string.IsNullOrEmpty(background) ? null : background;
                    break;
                case "6":
                    ConsoleOutput.Write("Texto para añadir al nombre, vacío para quitarlo: ");
                    options.Suffix = Console.ReadLine() ?? "";
                    break;
                case "7":
                    options.Overwrite = !options.Overwrite;
                    break;
                case "8":
                    options.Recursive = !options.Recursive;
                    break;
                case "0":
                case null:
                    return;
                default:
                    Message("Esa opción no está en el menú.");
                    break;
            }
        }
    }

    private static void DrawHeader(ConversionOptions options)
    {
        Console.Clear();
        Console.ForegroundColor = ConsoleColor.Cyan;
        ConsoleOutput.WriteLine("╭──────────────────────────────────────────────────────────╮");
        ConsoleOutput.WriteLine("│  ◉  IMG TO ICON                                          │");
        ConsoleOutput.WriteLine("│     Conversor de imágenes · CroketWorld                  │");
        ConsoleOutput.WriteLine("╰──────────────────────────────────────────────────────────╯");
        Console.ResetColor();
        ConsoleOutput.WriteLine($"  Salida: {options.Format.ToUpperInvariant()}   ·   Carpeta: {options.OutputDirectory ?? "automática"}");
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
        ConsoleOutput.WriteLine("\nPulsa Enter para continuar...");
        Console.ReadLine();
    }
}
