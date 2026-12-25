using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace CroketWorld.ImgToIcon;

/// <summary>Works with files that are already SVG, without turning them into pixels.</summary>
internal static class SvgFile
{
    /// <summary>Gets whether a path has the extension of an SVG file.</summary>
    public static bool IsSvg(string path) => Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fails when the file is not an SVG document.</summary>
    public static void Validate(string path) => Load(path);

    /// <summary>Copies the drawing, with another size if the user asked for one.</summary>
    public static void Copy(string source, string destination, ConversionOptions options)
    {
        if (options.Width is not { } width || options.Height is not { } height)
        {
            File.Copy(source, destination);
            return;
        }

        var document = Load(source);
        var root = document.Root!;
        if (root.Attribute("viewBox") is null)
        {
            if (Number(root, "width") is not { } oldWidth || Number(root, "height") is not { } oldHeight)
                throw new InvalidDataException(Local.T("El SVG no indica sus dimensiones, así que no se puede cambiar su tamaño.", "The SVG does not say its dimensions, so its size cannot change."));
            root.SetAttributeValue("viewBox", string.Create(CultureInfo.InvariantCulture, $"0 0 {oldWidth} {oldHeight}"));
        }

        root.SetAttributeValue("width", width);
        root.SetAttributeValue("height", height);
        root.SetAttributeValue("preserveAspectRatio", options.FitMode switch
        {
            FitMode.Stretch => "none",
            FitMode.Cover => "xMidYMid slice",
            _ => "xMidYMid meet"
        });
        document.Save(destination, SaveOptions.DisableFormatting);
    }

    private static XDocument Load(string path)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        return document.Root?.Name.LocalName == "svg" ? document : throw new InvalidDataException(Local.T("El archivo no contiene un dibujo SVG.", "The file does not contain an SVG drawing."));
    }

    private static double? Number(XElement root, string name)
    {
        var text = root.Attribute(name)?.Value.Trim();
        if (text?.EndsWith("px", StringComparison.OrdinalIgnoreCase) == true)
            text = text[..^2];
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;
    }
}
