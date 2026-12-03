using System.ComponentModel;

namespace CroketWorld.ImgToIcon;

/// <summary>Writes the application's fixed Spanish console interface.</summary>
internal static class ConsoleOutput
{
    /// <summary>Writes a blank line to the standard output stream.</summary>
    public static void WriteLine() => Console.WriteLine();

    /// <summary>Writes a message followed by a line break.</summary>
    /// <param name="value">The Spanish console message.</param>
    public static void WriteLine([Localizable(false)] string? value) => Console.WriteLine(value);

    /// <summary>Writes a message without appending a line break.</summary>
    /// <param name="value">The Spanish console message.</param>
    public static void Write([Localizable(false)] string? value) => Console.Write(value);

    /// <summary>Writes an error message to the standard error stream.</summary>
    /// <param name="value">The Spanish error message.</param>
    public static void WriteError([Localizable(false)] string? value) => Console.Error.WriteLine(value);
}
