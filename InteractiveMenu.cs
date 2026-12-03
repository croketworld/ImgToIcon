namespace CroketWorld.ImgToIcon;

internal static class InteractiveMenu
{
    public static int Run(ConversionOptions options)
    {
        while (true)
        {
            DrawHeader(options);
            Console.WriteLine("  1  Convertir imágenes");
            Console.WriteLine("  2  Formato de salida");
            Console.WriteLine("  3  Carpeta de salida");
            Console.WriteLine("  4  Ajustes de conversión");
            Console.WriteLine("  5  Ayuda completa");
            Console.WriteLine("  0  Salir");
            Console.Write("\n  Elige una opción: ");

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
                    Console.WriteLine();
                    Console.WriteLine(ImageConverter.GetHelpText());
                    Pause();
                    break;
                case "0":
                    Console.WriteLine("Hasta pronto.");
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
        Console.WriteLine();
        Console.WriteLine("Introduce una ruta por línea. Puedes arrastrar archivos a la consola.");
        Console.WriteLine("Escribe varias rutas en una línea separadas por |, o pulsa Enter para terminar.");
        Console.WriteLine("Una carpeta se procesa en el nivel actual; activa Recorrer subcarpetas en Ajustes si hace falta.");

        var inputs = new List<string>();
        while (true)
        {
            Console.Write("  Ruta: ");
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
        Console.WriteLine();
        ImageConverter.Convert(job);
        Pause();
    }

    private static void ChooseFormat(ConversionOptions options)
    {
        Console.WriteLine();
        Console.WriteLine(ImageConverter.GetFormatsText());
        Console.Write("Formato (actual: " + options.Format + ", Enter para cancelar): ");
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
        Console.WriteLine();
        Console.WriteLine("Deja la ruta vacía para guardar junto a cada imagen con las carpetas alternativas automáticas.");
        Console.Write("Carpeta de salida: ");
        var input = Console.ReadLine()?.Trim().Trim('"');
        options.OutputDirectory = string.IsNullOrWhiteSpace(input) ? null : input;
    }

    private static void Configure(ConversionOptions options)
    {
        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("AJUSTES");
            Console.WriteLine($"  1  Tamaño raster        {FormatSize(options.Width, options.Height)}");
            Console.WriteLine($"  2  Tamaños ICO          {string.Join(",", options.IconSizes)}");
            Console.WriteLine($"  3  Calidad JPG/WebP     {options.Quality}");
            Console.WriteLine($"  4  Ajuste de imagen     {options.FitMode.ToString().ToLowerInvariant()}");
            Console.WriteLine($"  5  Fondo                 {options.Background ?? "automático/transparente"}");
            Console.WriteLine($"  6  Sufijo                {(options.Suffix.Length == 0 ? "(ninguno)" : options.Suffix)}");
            Console.WriteLine($"  7  Sobrescribir          {(options.Overwrite ? "sí" : "no")}");
            Console.WriteLine($"  8  Recorrer subcarpetas  {(options.Recursive ? "sí" : "no")}");
            Console.WriteLine("  0  Volver");
            Console.Write("Opción: ");

            switch (Console.ReadLine()?.Trim())
            {
                case "1":
                    Console.Write("Tamaño N o ANxAL, vacío para conservar dimensiones: ");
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
                    Console.Write("Tamaños ICO separados por comas: ");
                    var sizes = Console.ReadLine();
                    if (!string.IsNullOrWhiteSpace(sizes) && CommandLine.TryParseIconSizes(sizes, out var parsedSizes))
                        options.IconSizes = parsedSizes;
                    else if (!string.IsNullOrWhiteSpace(sizes))
                        Message("Lista no válida. Cada tamaño debe estar entre 1 y 256.");
                    break;
                case "3":
                    Console.Write("Calidad 1–100: ");
                    if (int.TryParse(Console.ReadLine(), out var quality) && quality is >= 1 and <= 100)
                        options.Quality = quality;
                    else
                        Message("La calidad debe estar entre 1 y 100.");
                    break;
                case "4":
                    Console.Write("Modo contain, cover o stretch: ");
                    if (Enum.TryParse<FitMode>(Console.ReadLine(), true, out var fitMode))
                        options.FitMode = fitMode;
                    else
                        Message("Modo no reconocido.");
                    break;
                case "5":
                    Console.Write("Color #RGB/#RRGGBB; vacío para automático/transparente: ");
                    var background = Console.ReadLine()?.Trim();
                    options.Background = string.IsNullOrEmpty(background) ? null : background;
                    break;
                case "6":
                    Console.Write("Texto para añadir al nombre, vacío para quitarlo: ");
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
        Console.WriteLine("╭──────────────────────────────────────────────────────────╮");
        Console.WriteLine("│  ◉  IMG TO ICON                                          │");
        Console.WriteLine("│     Conversor de imágenes · CroketWorld                  │");
        Console.WriteLine("╰──────────────────────────────────────────────────────────╯");
        Console.ResetColor();
        Console.WriteLine($"  Salida: {options.Format.ToUpperInvariant()}   ·   Carpeta: {options.OutputDirectory ?? "automática"}");
        Console.WriteLine();
    }

    private static string FormatSize(int? width, int? height) =>
        width is null || height is null ? "original" : $"{width}x{height}";

    private static void Message(string message)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(message);
        Console.ResetColor();
        Pause();
    }

    private static void Pause()
    {
        Console.WriteLine("\nPulsa Enter para continuar...");
        Console.ReadLine();
    }
}
