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

    private static readonly (string Name, string Extensions, string Description)[] CommonFormats =
    [
        ("ico", ".ico", "Icono de Windows con varias resoluciones (16–256 px)"),
        ("png", ".png", "Sin pérdida, admite transparencia"),
        ("jpeg", ".jpg / .jpeg", "Fotografía comprimida; se aplana la transparencia"),
        ("webp", ".webp", "Formato web moderno, transparencia y animación"),
        ("svg", ".svg", "SVG con el raster incrustado como PNG"),
        ("bmp", ".bmp", "Mapa de bits sin compresión avanzada"),
        ("gif", ".gif", "Paleta de 256 colores, admite animación"),
        ("tiff", ".tif / .tiff", "Intercambio, impresión y archivo"),
        ("tga", ".tga", "Raster usado en flujos gráficos y de videojuegos"),
        ("pbm", ".pbm", "Familia Netpbm portable"),
        ("qoi", ".qoi", "Formato lossless sencillo y rápido"),
        ("exr", ".exr", "OpenEXR de alto rango dinámico"),
        ("avif", ".avif", "Imagen moderna basada en AV1"),
        ("jxl", ".jxl", "JPEG XL"),
        ("jp2", ".jp2", "JPEG 2000"),
        ("dds", ".dds", "Texturas DirectDraw para gráficos y videojuegos"),
        ("psd", ".psd", "Documento de Photoshop; se exporta la imagen compuesta"),
        ("pcx", ".pcx", "Formato raster clásico")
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
            MagickFormatInfo.Create(magickFormat) is { SupportsWriting: true, MimeType: not null } info &&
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
                     .Where(item => item.SupportsWriting && item.MimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true)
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

    /// <summary>Gets the Spanish command-line help text.</summary>
    /// <returns>The help text displayed by the console application.</returns>
    [SuppressMessage("Design", "CA1024", Justification = "A method name makes this public string-producing action explicit for callers.")]
    public static string GetHelpText() => """
        ImgToIcon — CroketWorld
        Convierte imágenes a iconos ICO o a otros formatos raster.

        USO
          ImgToIcon [opciones] <imagen|carpeta> [<imagen|carpeta> ...]
          ImgToIcon --format webp --output-dir "./salida" "foto 1.png" foto2.jpg
          ImgToIcon --help

        Sin argumentos se abre el menú interactivo. En Windows puedes soltar varios
        archivos sobre el ejecutable; también puedes pasar tantas rutas como quieras.

        SALIDA PREDETERMINADA
          ICO con tamaños 16, 24, 32, 48, 64, 128 y 256 px.
          Intenta guardar junto a cada imagen; si no puede, usa Imágenes del usuario y,
          después, la carpeta de la aplicación. Los archivos existentes reciben un
          sufijo numérico para no sobrescribirse.

        OPCIONES
          -h, --help                 Muestra esta ayuda.
              --formats              Lista los formatos de salida disponibles.
              --version              Muestra la versión.
              --menu                 Abre el menú interactivo.
          -f, --format <formato>     Formato de salida; consulta --formats.
          -o, --out, --output-dir <carpeta> Carpeta de salida explícita.
              --size <N|ANxAL>      Cambia dimensiones raster; ej. 256 o 512x256.
              --sizes <lista>        Resoluciones del ICO separadas por coma;
                                    ej. 16,32,48,64,128,256 (cada una entre 1 y 256).
          -q, --quality <1-100>     Calidad para JPG, WebP y AVIF (predeterminado: 90).
              --background <hex>    Color de relleno para márgenes y JPG; ej. #ffffff.
              --fit <modo>           contain (predeterminado), cover o stretch.
              --suffix <texto>       Añade texto al nombre antes de la extensión.
              --overwrite            Reemplaza una salida existente.
              --no-overwrite         No reemplaza salidas existentes (predeterminado).
          -r, --recursive            Recorre subcarpetas cuando se pasa una carpeta.
              --quiet                Oculta los mensajes de conversiones correctas.
              --                    El resto de argumentos se interpretan como rutas.

        AJUSTE Y FORMATOS
          ICO conserva la proporción y añade márgenes transparentes si hacen falta.
          --size se aplica a los formatos raster, no a ICO.
          SVG de entrada se rasteriza para las salidas normales. La salida SVG contiene
          el raster como PNG incrustado: no convierte automáticamente los píxeles en
          trazados vectoriales.
          Si JPG recibe una imagen con transparencia, se mezcla con --background o blanco.
          GIF/WebP conservan la animación cuando el códec de entrada/salida lo permite;
          ICO y SVG usan el fotograma de mayor resolución o el primero si empatan.

        La lista de formatos depende de los códecs incluidos en el paquete Magick.NET.
        En algunas distribuciones Linux puede ser necesario instalar libgomp1.
        """;

    /// <summary>Gets a formatted list of available output image formats.</summary>
    /// <returns>The format list displayed by the console application.</returns>
    [SuppressMessage("Design", "CA1024", Justification = "A method name makes this public string-producing action explicit for callers.")]
    public static string GetFormatsText()
    {
        var builder = new StringBuilder("FORMATOS DE SALIDA\n\n");
        foreach (var format in GetFormats())
            builder.Append("  ").Append(format.Name.PadRight(9)).Append(format.Extensions.PadRight(22)).AppendLine(format.Description);
        builder.AppendLine().AppendLine("SVG se exporta como imagen raster PNG incrustada. Enviar --help muestra las opciones.");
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
            results.Add(new ConversionFileResult(string.Empty, null, false, "No se encontraron archivos de imagen para convertir."));

        var total = inputFiles.Count + results.Count;
        var completed = 0;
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
                source.Read(inputPath);
                if (source.Count == 0)
                    throw new InvalidDataException("El códec no devolvió ningún fotograma.");
                var outputPath = Path.Combine(
                    outputDirectory,
                    Path.GetFileNameWithoutExtension(inputPath) + options.Suffix + "." + GetExtension(options.Format));

                if (PathsEqual(inputPath, outputPath) && options.Overwrite)
                    throw new IOException("La ruta de salida coincide con la imagen original. Elige otra carpeta o usa --suffix.");

                if (!options.Overwrite)
                    outputPath = FindAvailablePath(outputPath);

                SaveAtomically(source, outputPath, options);
                var result = new ConversionFileResult(inputPath, outputPath, true);
                results.Add(result);
                progress?.Report(new ConversionProgress(++completed, total, result));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                var result = new ConversionFileResult(inputPath, null, false, exception.Message);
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

                failures.Add(new ConversionFileResult(input, null, false, $"No existe la ruta: {input}"));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                failures.Add(new ConversionFileResult(input, null, false, $"No se puede leer la ruta '{input}': {exception.Message}"));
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
                throw new UnauthorizedAccessException($"No se puede escribir en la carpeta de salida '{explicitPath}': {error}");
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
            $"No se puede escribir junto a la imagen, en '{picturesDirectory}' ni en la carpeta de la aplicación '{applicationDirectory}' ({appError}).");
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

    private static void SaveAtomically(MagickImageCollection source, string destination, ConversionOptions options)
    {
        var directory = Path.GetDirectoryName(destination)!;
        var temporary = Path.Combine(directory, $".imgtoicon-{Guid.NewGuid():N}.tmp");
        try
        {
            Save(source, temporary, options);
            File.Move(temporary, destination, options.Overwrite);
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (IOException) { /* Keep the original conversion result/error. */ }
            catch (UnauthorizedAccessException) { /* Keep the original conversion result/error. */ }
        }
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

            if (format == MagickFormat.Jpeg)
            {
                image.BackgroundColor = background ?? MagickColors.White;
                image.Alpha(AlphaAction.Remove);
            }

            if (format is MagickFormat.Jpeg or MagickFormat.WebP or MagickFormat.Avif)
                image.Quality = (uint)options.Quality;
        }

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

            using var png = new MemoryStream();
            frame.Write(png, MagickFormat.Png);
            var width = frame.Width.ToString(CultureInfo.InvariantCulture);
            var height = frame.Height.ToString(CultureInfo.InvariantCulture);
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

    private static MagickColor? ParseBackground(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var hex = value.Trim().TrimStart('#');
        if (hex.Length == 3)
            hex = string.Concat(hex.Select(character => new string(character, 2)));
        if (hex.Length != 6 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            throw new ArgumentException($"Color hexadecimal no válido: {value}. Usa #RGB o #RRGGBB.");
        return new MagickColor("#" + hex);
    }

    private static MagickFormat ParseMagickFormat(string format)
    {
        if (!Enum.TryParse<MagickFormat>(format, ignoreCase: true, out var magickFormat))
            throw new NotSupportedException($"No se reconoce el formato de salida '{format}'.");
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
        throw new IOException($"No hay un nombre libre para guardar '{desiredPath}'.");
    }

    private static bool PathsEqual(string first, string second)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
    }
}
