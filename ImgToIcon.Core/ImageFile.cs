using System.Collections.Frozen;
using ImageMagick;

namespace CroketWorld.ImgToIcon;

/// <summary>Tells the images from the documents, videos and other files that the codecs also accept.</summary>
internal static class ImageFile
{
    // These need other programs, such as Ghostscript or FFmpeg, or are not pictures.
    private static readonly FrozenSet<MagickFormat> OtherModules = new[]
    {
        MagickFormat.Unknown, MagickFormat.Pdf, MagickFormat.Ps, MagickFormat.Ept, MagickFormat.Xps, MagickFormat.Pcl,
        MagickFormat.Txt, MagickFormat.Ftxt, MagickFormat.Ttf, MagickFormat.Msl, MagickFormat.Mvg, MagickFormat.Map,
        MagickFormat.Mat, MagickFormat.Cube, MagickFormat.Inline, MagickFormat.C2pa
    }.ToFrozenSet();

    /// <summary>Gets whether a format is an image and not a document, a video, a font or a text.</summary>
    public static bool IsImage(MagickFormat format) =>
        MagickFormatInfo.Create(format) is { SupportsReading: true } info && !OtherModules.Contains(info.ModuleFormat);

    /// <summary>Fails when a PDF or PostScript document has the name of an image, so no other program is started for it.</summary>
    public static void RejectDisguisedDocument(string path)
    {
        if (IsDocument(path) && Enum.TryParse<MagickFormat>(Path.GetExtension(path).TrimStart('.'), ignoreCase: true, out var format) && IsImage(format))
            throw new InvalidDataException(Local.T("Es un documento PDF o PostScript, no una imagen.", "It is a PDF or PostScript document, not an image."));
    }

    /// <summary>Explains why a file could not be read, without the internal details of the codec.</summary>
    public static string Explain(string path, MagickException exception)
    {
        if (IsDocument(path))
            return Local.T("Es un documento PDF o PostScript, no una imagen. Para leerlo hace falta tener instalado Ghostscript.", "It is a PDF or PostScript document, not an image. Reading it needs Ghostscript installed.");
        // The codec adds the path and its source line after the reason.
        var reason = exception.Message.Split(['`', '@'], 2)[0].Trim();
        return Local.T("No es una imagen que se pueda leer o convertir; puede estar dañada.", "It is not an image that can be read or converted; it may be damaged.") + (reason.Length == 0 ? null : $" ({reason})");
    }

    private static bool IsDocument(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> start = stackalloc byte[5];
            start = start[..stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false)];
            return start.StartsWith("%PDF-"u8) || start.StartsWith("%!PS"u8) || start.StartsWith((ReadOnlySpan<byte>)[0xC5, 0xD0, 0xD3, 0xC6]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
