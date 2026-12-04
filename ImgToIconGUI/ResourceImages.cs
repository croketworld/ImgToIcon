using System.Reflection;

namespace CroketWorld.ImgToIconGUI;

internal static class ResourceImages
{
    public static Bitmap LoadBitmap(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Embedded image resource '{resourceName}' was not found.");
        using var source = new Bitmap(stream);
        return new Bitmap(source);
    }

    public static Icon LoadIcon(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Embedded icon resource '{resourceName}' was not found.");
        return new Icon(stream);
    }
}
