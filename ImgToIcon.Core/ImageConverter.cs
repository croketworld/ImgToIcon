using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using ImageMagick;

namespace CroketWorld.ImgToIcon;

/// <summary>Describes the outcome of converting one input image.</summary>
[SuppressMessage("Design", "CA1515", Justification = "Public conversion result models are consumed by the GUI project.")]
public sealed record ConversionFileResult
{
    /// <summary>Initializes an image conversion result.</summary>
    /// <param name="inputPath">The original input path or rejected input value.</param>
    /// <param name="outputPath">The generated output path, when conversion succeeded.</param>
    /// <param name="succeeded">Whether the image was converted successfully.</param>
    /// <param name="error">The failure description, when conversion failed.</param>
    public ConversionFileResult(string inputPath, string? outputPath, bool succeeded, string? error = null)
    {
        InputPath = inputPath;
        OutputPath = outputPath;
        Succeeded = succeeded;
        Error = error;
    }

    /// <summary>Gets the original input path or rejected input value.</summary>
    public string InputPath { get; }

    /// <summary>Gets the generated output path, when conversion succeeded.</summary>
    public string? OutputPath { get; }

    /// <summary>Gets whether the image was converted successfully.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the failure description, when conversion failed.</summary>
    public string? Error { get; }
}

/// <summary>Reports progress after one input has been processed.</summary>
[SuppressMessage("Design", "CA1515", Justification = "Public progress data is consumed by the GUI project.")]
public sealed record ConversionProgress
{
    /// <summary>Initializes a conversion progress update.</summary>
    /// <param name="completed">The number of inputs completed so far.</param>
    /// <param name="total">The total number of inputs in the batch.</param>
    /// <param name="result">The result for the most recently processed input.</param>
    public ConversionProgress(int completed, int total, ConversionFileResult result)
    {
        Completed = completed;
        Total = total;
        Result = result;
    }

    /// <summary>Gets the number of inputs completed so far.</summary>
    public int Completed { get; }

    /// <summary>Gets the total number of inputs in the batch.</summary>
    public int Total { get; }

    /// <summary>Gets the result for the most recently processed input.</summary>
    public ConversionFileResult Result { get; }
}

/// <summary>Summarizes the result of a batch conversion.</summary>
[SuppressMessage("Design", "CA1515", Justification = "Public conversion results are consumed by the GUI project.")]
public sealed record ConversionSummary
{
    /// <summary>Initializes a batch conversion summary.</summary>
    /// <param name="results">The result for each input path.</param>
    /// <param name="isCanceled">Whether cancellation interrupted the batch.</param>
    public ConversionSummary(IReadOnlyList<ConversionFileResult> results, bool isCanceled = false)
    {
        Results = results.ToArray();
        IsCanceled = isCanceled;
        Succeeded = Results.Count(result => result.Succeeded);
        Failed = Results.Count - Succeeded;
    }

    /// <summary>Gets the result for each input path.</summary>
    public IReadOnlyList<ConversionFileResult> Results { get; }

    /// <summary>Gets the number of images converted successfully.</summary>
    public int Succeeded { get; }

    /// <summary>Gets the number of images that failed to convert.</summary>
    public int Failed { get; }

    /// <summary>Gets whether cancellation interrupted the batch.</summary>
    public bool IsCanceled { get; }

    /// <summary>Gets the process exit code for the batch result.</summary>
    public int ExitCode => IsCanceled ? 130 : Failed == 0 && Succeeded > 0 ? 0 : 1;
}

/// <summary>Loads, transforms, and writes raster images and icon files.</summary>
[SuppressMessage("Design", "CA1515", Justification = "The converter API is shared with the ImgToIconGUI project.")]
public static class ImageConverter
{
    private static readonly Dictionary<string, string> FormatAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ico"] = "ico", ["icon"] = "ico",
        ["png"] = "png", ["apng"] = "apng",
        ["jpg"] = "jpeg", ["jpeg"] = "jpeg", ["jpe"] = "jpeg",
        ["webp"] = "webp",
        ["svg"] = "svg",
        ["bmp"] = "bmp", ["dib"] = "dib",
        ["gif"] = "gif",
        ["tif"] = "tiff", ["tiff"] = "tiff",
        ["tga"] = "tga", ["targa"] = "tga",
        ["pbm"] = "pbm", ["pgm"] = "pgm", ["ppm"] = "ppm", ["pnm"] = "pnm",
        ["qoi"] = "qoi",
        ["exr"] = "exr", ["hdr"] = "hdr",
        ["avif"] = "avif", ["jxl"] = "jxl", ["jp2"] = "jp2", ["j2k"] = "j2k",
        ["dds"] = "dds", ["psd"] = "psd", ["pcx"] = "pcx"
    };

    private static (string Name, string Extensions, string Description)[] CommonFormats =>
    [
        ("ico", ".ico", Local.T("Icono de Windows con varias resoluciones (16–256 px)", "Windows icon with several sizes (16–256 px)")),
        ("png", ".png", Local.T("Sin pérdida, admite transparencia", "Lossless, with transparency")),
        ("jpeg", ".jpg / .jpeg", Local.T("Fotografía comprimida; se aplana la transparencia", "Compressed photo; transparency is flattened")),
        ("webp", ".webp", Local.T("Formato web moderno, transparencia y animación", "Modern web format, transparency and animation")),
        ("svg", ".svg", Local.T("Formas que se pueden ampliar; --svg embed guarda los píxeles", "Shapes that can be enlarged; --svg embed keeps the pixels")),
        ("bmp", ".bmp", Local.T("Mapa de bits sin compresión avanzada", "Bitmap without advanced compression")),
        ("gif", ".gif", Local.T("Paleta de 256 colores, admite animación", "Palette of 256 colours, with animation")),
        ("tiff", ".tif / .tiff", Local.T("Intercambio, impresión y archivo", "Exchange, printing and archive")),
        ("tga", ".tga", Local.T("Raster usado en flujos gráficos y de videojuegos", "Raster used in graphics and video games")),
        ("pbm", ".pbm", Local.T("Familia Netpbm portable", "Portable Netpbm family")),
        ("qoi", ".qoi", Local.T("Formato lossless sencillo y rápido", "Simple and fast lossless format")),
        ("exr", ".exr", Local.T("OpenEXR de alto rango dinámico", "High dynamic range OpenEXR")),
        ("avif", ".avif", Local.T("Imagen moderna basada en AV1", "Modern image based on AV1")),
        ("jxl", ".jxl", "JPEG XL"),
        ("jp2", ".jp2", "JPEG 2000"),
        ("dds", ".dds", Local.T("Texturas DirectDraw para gráficos y videojuegos", "DirectDraw textures for graphics and video games")),
        ("psd", ".psd", Local.T("Documento de Photoshop; se exporta la imagen compuesta", "Photoshop document; the merged image is written")),
        ("pcx", ".pcx", Local.T("Formato raster clásico", "Classic raster format"))
    ];

    /// <summary>Validates an output format and returns its canonical name.</summary>
    /// <param name="value">A format name or extension.</param>
    /// <param name="format">Receives the canonical format name.</param>
    /// <returns><see langword="true"/> when the format is supported for writing.</returns>
    public static bool TryNormalizeFormat(string value, out string format)
    {
        ArgumentNullException.ThrowIfNull(value);
        var input = value.Trim().TrimStart('.');
        if (FormatAliases.TryGetValue(input, out var canonical))
        {
            if (canonical is "ico" or "svg" || IsWritable(canonical))
            {
                format = canonical;
                return true;
            }
            format = string.Empty;
            return false;
        }

        if (Enum.TryParse<MagickFormat>(input, ignoreCase: true, out var magickFormat) &&
            magickFormat != MagickFormat.Jpt && MagickFormatInfo.Create(magickFormat) is { SupportsWriting: true, MimeType: not null } info &&
            info.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            format = magickFormat.ToString();
            return true;
        }

        format = string.Empty;
        return false;
    }

    /// <summary>Gets image output formats supported by the installed Magick.NET codecs.</summary>
    /// <returns>A list of format names, extensions, and descriptions.</returns>
    public static IReadOnlyList<(string Name, string Extensions, string Description)> GetFormats()
    {
        var formats = new List<(string Name, string Extensions, string Description)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in CommonFormats)
        {
            if (item.Name is "ico" or "svg" || IsWritable(item.Name))
            {
                formats.Add(item);
                seen.Add(item.Name);
            }
        }

        foreach (var info in MagickNET.SupportedFormats
                     .Where(item => item.SupportsWriting && item.Format != MagickFormat.Jpt && item.MimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true)
                     .OrderBy(item => item.Format.ToString(), StringComparer.OrdinalIgnoreCase))
        {
            var name = info.Format.ToString();
            if (name.Equals("svg", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("ico", StringComparison.OrdinalIgnoreCase) ||
                !seen.Add(name))
                continue;
            formats.Add((name, "." + name, info.Description ?? name));
        }

        return formats;
    }

    /// <summary>Gets the command-line help text in the current language.</summary>
    /// <returns>The help text displayed by the console application.</returns>
    [SuppressMessage("Design", "CA1024", Justification = "A method name makes this public string-producing action explicit for callers.")]
    public static string GetHelpText() => Local.T("""
        ImgToIcon — CroketWorld
        Convierte imágenes a iconos ICO, a SVG con formas y a otros formatos.

        USO
          imgtoicon [opciones] <imagen|carpeta> [<imagen|carpeta> ...]
          imgtoicon --format webp --output-dir "./salida" "foto 1.png" foto2.jpg
          imgtoicon --format svg logo.png

        Sin argumentos se abre el menú. En Windows puedes soltar archivos sobre el ejecutable.

        SALIDA PREDETERMINADA
          ICO con tamaños 16, 24, 32, 48, 64, 128 y 256 px, junto a cada imagen.
          Si no se puede escribir ahí, usa la carpeta Imágenes y, después, la de la aplicación.
          Los archivos que ya existen no se reemplazan: el nuevo recibe un número.

        OPCIONES
          -h, --help                 Muestra esta ayuda.
              --formats              Lista los formatos de salida.
              --version              Muestra la versión.
              --menu                 Abre el menú.
              --lang <es|en>         Idioma de los textos.
          -f, --format <formato>     Formato de salida; consulta --formats.
          -o, --output-dir <carpeta> Carpeta de salida. También --out.
              --size <N|ANxAL>       Cambia las dimensiones; ej. 256 o 512x256. No afecta a ICO.
              --sizes <lista>        Tamaños del ICO, entre 1 y 256; ej. 16,32,48,256.
          -q, --quality <1-100>      Calidad para JPG, WebP y AVIF (predeterminado: 90).
              --background <hex>     Color de los márgenes y del fondo; ej. #ffffff.
              --fit <modo>           contain (predeterminado), cover o stretch.
              --svg <trace|embed>    trace dibuja la imagen con formas (predeterminado);
                                     embed guarda los píxeles dentro del SVG.
              --colors <2-256>       Máximo de colores de un SVG con formas (predeterminado: 24).
              --suffix <texto>       Añade texto al nombre.
              --overwrite            Reemplaza los archivos que ya existen.
              --no-overwrite         No los reemplaza (predeterminado).
          -r, --recursive            Incluye las subcarpetas.
              --quiet, --silent      Solo muestra los errores.
              --log <archivo>        Añade a un archivo los resultados y los errores.
              --support              Abre la página para informar de un problema.
              --                     El resto de argumentos son rutas.

        SVG
          Los logotipos, iconos y dibujos con colores planos quedan bien. Una foto queda como
          un cartel de pocos colores y puede ocupar más: para conservarla usa --svg embed.
          Un SVG de entrada se dibuja al tamaño que pides, sin perder nitidez.

        En algunas distribuciones de Linux hay que instalar libgomp1.
        """, """
        ImgToIcon — CroketWorld
        Converts images to ICO icons, to SVG with shapes and to other formats.

        USAGE
          imgtoicon [options] <image|folder> [<image|folder> ...]
          imgtoicon --format webp --output-dir "./output" "photo 1.png" photo2.jpg
          imgtoicon --format svg logo.png

        Without arguments the menu opens. On Windows you can drop files on the program.

        DEFAULT OUTPUT
          ICO with sizes 16, 24, 32, 48, 64, 128 and 256 px, next to each image.
          If that folder is read-only, it uses your Pictures folder and then the program folder.
          Existing files are not replaced: the new one gets a number.

        OPTIONS
          -h, --help                 Shows this help.
              --formats              Lists the output formats.
              --version              Shows the version.
              --menu                 Opens the menu.
              --lang <es|en>         Language of the texts.
          -f, --format <format>      Output format; see --formats.
          -o, --output-dir <folder>  Output folder. Also --out.
              --size <N|WxH>         Changes the dimensions; e.g. 256 or 512x256. Not for ICO.
              --sizes <list>         ICO sizes, from 1 to 256; e.g. 16,32,48,256.
          -q, --quality <1-100>      Quality for JPG, WebP and AVIF (default: 90).
              --background <hex>     Colour of the margins and the background; e.g. #ffffff.
              --fit <mode>           contain (default), cover or stretch.
              --svg <trace|embed>    trace draws the image with shapes (default);
                                     embed keeps the pixels inside the SVG.
              --colors <2-256>       Most colours in an SVG with shapes (default: 24).
              --suffix <text>        Adds text to the name.
              --overwrite            Replaces existing files.
              --no-overwrite         Does not replace them (default).
          -r, --recursive            Includes subfolders.
              --quiet, --silent      Only shows errors.
              --log <file>           Adds the results and the errors to a file.
              --support              Opens the page to report a problem.
              --                     The other arguments are paths.

        SVG
          Logos, icons and drawings with flat colours look good. A photo looks like a poster
          with few colours and can take more space: to keep it, use --svg embed.
          An SVG used as input is drawn at the size you ask for, so it stays sharp.

        Some Linux distributions need libgomp1 to be installed.
        """);
    /// <summary>Gets a formatted list of available output image formats.</summary>
    /// <returns>The format list displayed by the console application.</returns>
    [SuppressMessage("Design", "CA1024", Justification = "A method name makes this public string-producing action explicit for callers.")]
    public static string GetFormatsText()
    {
        var builder = new StringBuilder(Local.T("FORMATOS DE SALIDA\n\n", "OUTPUT FORMATS\n\n"));
        foreach (var format in GetFormats())
            builder.Append("  ").Append(format.Name.PadRight(9)).Append(format.Extensions.PadRight(22)).AppendLine(format.Description);
        return builder.ToString();
    }

    /// <summary>Converts all input paths in the supplied options.</summary>
    /// <param name="options">The paths and settings for the conversion batch.</param>
    /// <param name="progress">Receives progress updates for each processed input.</param>
    /// <param name="cancellationToken">Cancels the batch between images.</param>
    /// <returns>The number of successful conversions and failures.</returns>
    public static Task<ConversionSummary> ConvertAsync(
        ConversionOptions options,
        IProgress<ConversionProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Convert(options, progress, cancellationToken), cancellationToken);

    /// <summary>Converts every image in the supplied options without writing to standard output.</summary>
    /// <param name="options">The paths and settings for the conversion batch.</param>
    /// <param name="progress">Receives a result after each input is processed.</param>
    /// <param name="cancellationToken">Cancels the batch between images.</param>
    /// <returns>The detailed results for the conversion batch.</returns>
    public static ConversionSummary Convert(
        ConversionOptions options,
        IProgress<ConversionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        var results = new List<ConversionFileResult>();
        var inputFiles = ExpandInputs(options.Inputs, options.Recursive, results);
        if (inputFiles.Count == 0 && results.Count == 0)
            results.Add(new ConversionFileResult(string.Empty, null, false, Local.T("No se encontraron archivos de imagen para convertir.", "No image files were found to convert.")));

        var total = inputFiles.Count + results.Count;
        var completed = 0;
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var result in results)
        {
            progress?.Report(new ConversionProgress(++completed, total, result));
        }

        foreach (var inputPath in inputFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
#pragma warning disable CA2000 // Magick.NET's collection is disposed by this using declaration; the analyzer does not recognize its disposal pattern.
            using var source = new MagickImageCollection();
#pragma warning restore CA2000
            try
            {
                var outputDirectory = ResolveOutputDirectory(inputPath, options);
                if (options.Format.Equals("svg", StringComparison.OrdinalIgnoreCase) && SvgFile.IsSvg(inputPath))
                    SvgFile.Validate(inputPath);
                else
                    ReadImage(source, inputPath, options);
                if (source.Count == 0 && !SvgFile.IsSvg(inputPath))
                    throw new InvalidDataException(Local.T("El códec no devolvió ningún fotograma.", "The codec did not return any frame."));
                var outputPath = Path.Combine(
                    outputDirectory,
                    Path.GetFileNameWithoutExtension(inputPath) + options.Suffix + "." + GetExtension(options.Format));

                if (PathsEqual(inputPath, outputPath) && options.Overwrite)
                    throw new IOException(Local.T("La ruta de salida coincide con la imagen original. Elige otra carpeta o usa --suffix.", "The output path is the original image. Choose another folder or use --suffix."));

                // Two inputs with the same name and different formats must not replace each other.
                if (!options.Overwrite || !written.Add(outputPath))
                    outputPath = FindAvailablePath(outputPath);

                outputPath = SaveAtomically(source, inputPath, outputPath, options);
                var result = new ConversionFileResult(inputPath, outputPath, true);
                results.Add(result);
                progress?.Report(new ConversionProgress(++completed, total, result));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                var result = new ConversionFileResult(inputPath, null, false, exception is MagickException
                    ? Local.T($"No es una imagen que se pueda leer o convertir ({exception.Message})", $"It is not an image that can be read or converted ({exception.Message})")
                    : exception.Message);
                results.Add(result);
                progress?.Report(new ConversionProgress(++completed, total, result));
            }
        }

        return new ConversionSummary(results);
    }

    private static List<string> ExpandInputs(
        IEnumerable<string> inputs,
        bool recursive,
        List<ConversionFileResult> failures)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        void AddFile(string path)
        {
            var fullPath = Path.GetFullPath(path);
            if (seen.Add(fullPath))
                files.Add(fullPath);
        }

        foreach (var input in inputs)
        {
            try
            {
                if (File.Exists(input))
                {
                    AddFile(input);
                    continue;
                }

                if (Directory.Exists(input))
                {
                    var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                    foreach (var path in Directory.EnumerateFiles(input, "*", searchOption))
                    {
                        if (IsReadableImageExtension(Path.GetExtension(path)))
                            AddFile(path);
                    }
                    continue;
                }

                if (input.IndexOfAny(['*', '?']) >= 0)
                {
                    var fullPattern = Path.GetFullPath(input);
                    var directory = Path.GetDirectoryName(fullPattern) ?? Directory.GetCurrentDirectory();
                    var pattern = Path.GetFileName(fullPattern);
                    if (Directory.Exists(directory))
                    {
                        foreach (var path in Directory.EnumerateFiles(directory, pattern))
                            AddFile(path);
                        continue;
                    }
                }

                failures.Add(new ConversionFileResult(input, null, false, Local.T($"No existe la ruta: {input}", $"The path does not exist: {input}")));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                failures.Add(new ConversionFileResult(input, null, false, Local.T($"No se puede leer la ruta '{input}': {exception.Message}", $"Cannot read the path '{input}': {exception.Message}")));
            }
        }

        return files;
    }

    private static bool IsReadableImageExtension(string extension)
    {
        var name = extension.TrimStart('.');
        if (FormatAliases.TryGetValue(name, out var canonical))
            name = canonical;
        if (Enum.TryParse<MagickFormat>(name, ignoreCase: true, out var format))
            return MagickFormatInfo.Create(format)?.SupportsReading == true;
        return false;
    }

    private static string ResolveOutputDirectory(string inputPath, ConversionOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.OutputDirectory))
        {
            var explicitPath = Path.GetFullPath(options.OutputDirectory);
            if (!TryPrepareWritableDirectory(explicitPath, out var error))
                throw new UnauthorizedAccessException(Local.T($"No se puede escribir en la carpeta de salida '{explicitPath}': {error}", $"Cannot write to the output folder '{explicitPath}': {error}"));
            return explicitPath;
        }

        var inputDirectory = Path.GetDirectoryName(inputPath)!;
        if (TryPrepareWritableDirectory(inputDirectory, out _))
            return inputDirectory;

        var picturesDirectory = GetUserPicturesDirectory();
        if (TryPrepareWritableDirectory(picturesDirectory, out _))
            return picturesDirectory;

        var applicationDirectory = AppContext.BaseDirectory;
        if (TryPrepareWritableDirectory(applicationDirectory, out var appError))
            return applicationDirectory;

        throw new UnauthorizedAccessException(
            Local.T($"No se puede escribir junto a la imagen, en '{picturesDirectory}' ni en la carpeta de la aplicación '{applicationDirectory}' ({appError}).", $"Cannot write next to the image, in '{picturesDirectory}' or in the application folder '{applicationDirectory}' ({appError})."));
    }

    private static string GetUserPicturesDirectory()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (!string.IsNullOrWhiteSpace(pictures))
            return pictures;

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(profile))
            profile = Environment.GetEnvironmentVariable("HOME") ?? Directory.GetCurrentDirectory();
        return Path.Combine(profile, "Pictures");
    }

    private static bool TryPrepareWritableDirectory(string directory, out string? error)
    {
        string? probePath = null;
        try
        {
            Directory.CreateDirectory(directory);
            probePath = Path.Combine(directory, $".imgtoicon-{Guid.NewGuid():N}.tmp");
            using (new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            File.Delete(probePath);
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (probePath is not null)
            {
                try { File.Delete(probePath); }
                catch (IOException) { /* The original access error is more useful. */ }
                catch (UnauthorizedAccessException) { /* The original access error is more useful. */ }
            }
            error = exception.Message;
            return false;
        }
    }

    /// <summary>Writes a temporary file and then gives it its name, or the next free one.</summary>
    private static string SaveAtomically(MagickImageCollection source, string inputPath, string destination, ConversionOptions options)
    {
        var directory = Path.GetDirectoryName(destination)!;
        var temporary = Path.Combine(directory, $".imgtoicon-{Guid.NewGuid():N}.tmp");
        try
        {
            if (source.Count == 0)
                SvgFile.Copy(inputPath, temporary, options);
            else
                Save(source, temporary, options);
            while (true)
            {
                try
                {
                    File.Move(temporary, destination, options.Overwrite);
                    return destination;
                }
                catch (IOException) when (!options.Overwrite && File.Exists(destination))
                {
                    // Another task has just taken that name.
                    destination = FindAvailablePath(destination);
                }
            }
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (IOException) { /* Keep the original conversion result/error. */ }
            catch (UnauthorizedAccessException) { /* Keep the original conversion result/error. */ }
        }
    }

    /// <summary>Reads the frames complete and upright, and draws an SVG at the size that is needed.</summary>
    private static void ReadImage(MagickImageCollection source, string path, ConversionOptions options)
    {
        if (SvgFile.IsSvg(path))
        {
            var settings = new MagickReadSettings { BackgroundColor = MagickColors.Transparent, Format = MagickFormat.Svg };
            var info = new MagickImageInfo(path, settings);
            var wanted = options.Format.Equals("ico", StringComparison.OrdinalIgnoreCase)
                ? options.IconSizes.Max()
                : Math.Max(options.Width ?? 0, options.Height ?? 0);
            var shortest = Math.Max(1, Math.Min(info.Width, info.Height));
            if (wanted > shortest)
                settings.Density = new Density(Math.Min(96.0 * wanted / shortest, 96.0 * 16384 / Math.Max(info.Width, info.Height)));
            source.Read(path, settings);
            return;
        }

        if (!ApngFile.TryRead(source, path))
        {
            // An APNG without animation is a common PNG.
            if (Path.GetExtension(path).Equals(".apng", StringComparison.OrdinalIgnoreCase))
                source.Read(path, MagickFormat.Png);
            else
                source.Read(path);
        }

        KeepNeededFrames(source, options.Format);
        foreach (var frame in source)
            frame.AutoOrient();
    }

    /// <summary>
    /// Only an animation or the pages of a TIFF are several images. The other frames are layers, or sizes of the same icon,
    /// and most formats only have room for one.
    /// </summary>
    private static void KeepNeededFrames(MagickImageCollection source, string outputFormat)
    {
        if (source.Count < 2)
            return;
        var input = source[0].Format;
        var isAnimation = input is MagickFormat.Gif or MagickFormat.Gif87 || source.Any(static f => f.AnimationDelay > 0);
        if (isAnimation)
            source.Coalesce();

        var isTiff = outputFormat.Equals("tiff", StringComparison.OrdinalIgnoreCase);
        var hasRoom = outputFormat.ToUpperInvariant() is "GIF" or "WEBP" or "APNG" or "AVIF" or "JXL";
        if ((isAnimation && (hasRoom || isTiff)) || (isTiff && input is MagickFormat.Tiff or MagickFormat.Tif))
            return;

        var chosen = isAnimation ? source[0] : LargestFrame(source);
        foreach (var frame in source.Where(f => !ReferenceEquals(f, chosen)).ToList())
        {
            source.Remove(frame);
            frame.Dispose();
        }

        chosen.ResetPage();
    }

    private static void Save(MagickImageCollection source, string path, ConversionOptions options)
    {
        var background = ParseBackground(options.Background);
        if (options.Format.Equals("ico", StringComparison.OrdinalIgnoreCase))
        {
            SaveIcon(source, path, options.IconSizes, background);
            return;
        }

        if (options.Format.Equals("svg", StringComparison.OrdinalIgnoreCase))
        {
            SaveSvg(source, path, options, background);
            return;
        }

        var format = ParseMagickFormat(options.Format);
        foreach (var image in source)
        {
            if (options.Width is not null && options.Height is not null)
                Resize(image, options.Width.Value, options.Height.Value, options.FitMode, background);

            // The compression of the original can be impossible in the new format.
            image.Settings.Compression = CompressionMethod.Undefined;
            var isJpeg = format is MagickFormat.Jpeg or MagickFormat.Jpg or MagickFormat.Jpe or MagickFormat.Pjpeg;
            if (isJpeg)
            {
                image.BackgroundColor = background ?? MagickColors.White;
                image.Alpha(AlphaAction.Remove);
            }

            if (isJpeg || format is MagickFormat.WebP or MagickFormat.Avif)
                image.Quality = (uint)options.Quality;
        }

        if (format == MagickFormat.APng)
            ApngFile.Write(source, path);
        else
            source.Write(path, format);
    }

    private static void SaveIcon(MagickImageCollection source, string path, List<int> sizes, MagickColor? background)
    {
        var pngImages = new List<(int Size, byte[] Bytes)>(sizes.Count);
        foreach (var size in sizes)
        {
            var frame = LargestFrame(source).Clone();
            using (frame)
            {
                Resize(frame, size, size, FitMode.Contain, background);
                using var imageStream = new MemoryStream();
                frame.Write(imageStream, MagickFormat.Png);
                pngImages.Add((size, imageStream.ToArray()));
            }
        }

        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: false);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write(checked((ushort)pngImages.Count));
        var offset = checked((uint)(6 + (16 * pngImages.Count)));
        foreach (var (size, bytes) in pngImages)
        {
            writer.Write((byte)(size == 256 ? 0 : size));
            writer.Write((byte)(size == 256 ? 0 : size));
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(checked((uint)bytes.Length));
            writer.Write(offset);
            offset = checked(offset + (uint)bytes.Length);
        }
        foreach (var (_, bytes) in pngImages)
            writer.Write(bytes);
    }

    private static void SaveSvg(MagickImageCollection source, string path, ConversionOptions options, MagickColor? background)
    {
        var frame = LargestFrame(source).Clone();
        using (frame)
        {
            if (options.Width is not null && options.Height is not null)
                Resize(frame, options.Width.Value, options.Height.Value, options.FitMode, background);

            if (options.SvgMode == SvgMode.Trace)
            {
                if (background is not null)
                {
                    frame.BackgroundColor = background;
                    frame.Alpha(AlphaAction.Remove);
                }

                File.WriteAllText(path, SvgVectorizer.Trace(frame, options.SvgColours), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                return;
            }

            var width = frame.Width.ToString(CultureInfo.InvariantCulture);
            var height = frame.Height.ToString(CultureInfo.InvariantCulture);
            using var png = new MemoryStream();
            frame.Write(png, MagickFormat.Png);
            var base64 = System.Convert.ToBase64String(png.ToArray());
            var document = $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\"><image width=\"{width}\" height=\"{height}\" href=\"data:image/png;base64,{base64}\"/></svg>\n";
            File.WriteAllText(path, document, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }

    private static void Resize(IMagickImage<byte> image, int width, int height, FitMode fit, MagickColor? background)
    {
        var canvasWidth = checked((uint)width);
        var canvasHeight = checked((uint)height);
        image.FilterType = FilterType.Lanczos;

        var geometry = new MagickGeometry(canvasWidth, canvasHeight)
        {
            IgnoreAspectRatio = fit == FitMode.Stretch,
            FillArea = fit == FitMode.Cover
        };
        image.Resize(geometry);

        if (fit == FitMode.Contain)
            image.Extent(canvasWidth, canvasHeight, Gravity.Center, background ?? MagickColors.Transparent);
        else if (fit == FitMode.Cover)
        {
            image.Crop(canvasWidth, canvasHeight, Gravity.Center);
            image.ResetPage();
        }
    }

    private static IMagickImage<byte> LargestFrame(MagickImageCollection source) =>
        source.OrderByDescending(frame => (long)frame.Width * frame.Height).First();

    /// <summary>Gets whether a background colour can be used. An empty one means that there is none.</summary>
    internal static bool IsBackground(string? value) => string.IsNullOrWhiteSpace(value) || TryReadColour(value, out _);

    private static MagickColor? ParseBackground(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (!TryReadColour(value, out var hex))
            throw new ArgumentException(Local.T($"Color hexadecimal no válido: {value}. Usa #RGB o #RRGGBB.", $"Invalid hexadecimal colour: {value}. Use #RGB or #RRGGBB."));
        return new MagickColor("#" + hex);
    }

    private static bool TryReadColour(string value, out string hex)
    {
        hex = value.Trim().TrimStart('#');
        if (hex.Length == 3)
            hex = string.Concat(hex.Select(character => new string(character, 2)));
        return hex.Length == 6 && hex.All(char.IsAsciiHexDigit);
    }

    private static MagickFormat ParseMagickFormat(string format)
    {
        if (!Enum.TryParse<MagickFormat>(format, ignoreCase: true, out var magickFormat))
            throw new NotSupportedException(Local.T($"No se reconoce el formato de salida '{format}'.", $"Unknown output format '{format}'."));
        return magickFormat;
    }

    private static bool IsWritable(string format) =>
        Enum.TryParse<MagickFormat>(format, ignoreCase: true, out var magickFormat) &&
        MagickFormatInfo.Create(magickFormat)?.SupportsWriting == true;

    private static string GetExtension(string format) =>
        format.Equals("jpeg", StringComparison.OrdinalIgnoreCase) ? "jpg" : format;

    private static string FindAvailablePath(string desiredPath)
    {
        if (!File.Exists(desiredPath))
            return desiredPath;

        var directory = Path.GetDirectoryName(desiredPath)!;
        var name = Path.GetFileNameWithoutExtension(desiredPath);
        var extension = Path.GetExtension(desiredPath);
        for (var index = 1; index < int.MaxValue; index++)
        {
            var candidate = Path.Combine(directory, $"{name}_{index}{extension}");
            if (!File.Exists(candidate))
                return candidate;
        }
        throw new IOException(Local.T($"No hay un nombre libre para guardar '{desiredPath}'.", $"There is no free name to save '{desiredPath}'."));
    }

    private static bool PathsEqual(string first, string second)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
    }
}
