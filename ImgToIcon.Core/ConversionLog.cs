using System.Globalization;

namespace CroketWorld.ImgToIcon;

/// <summary>Adds the results and the errors of a conversion to a text file.</summary>
internal static class ConversionLog
{
    /// <summary>Writes one line for each file and one with the totals.</summary>
    /// <returns>The reason why the file could not be written, or null.</returns>
    public static string? TryWrite(string path, ConversionSummary summary)
    {
        var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var lines = summary.Results
            .Select(result => result.Succeeded
                ? $"{time} OK {result.InputPath} -> {result.OutputPath}"
                : $"{time} ERROR {result.InputPath}: {result.Error}")
            .Append(Local.T($"{time} Total: {summary.Succeeded} correctas, {summary.Failed} con error", $"{time} Total: {summary.Succeeded} converted, {summary.Failed} failed"));
        try
        {
            var full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.AppendAllLines(full, lines);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Local.T($"No se puede escribir el registro '{path}': {exception.Message}", $"Cannot write the log '{path}': {exception.Message}");
        }
    }
}