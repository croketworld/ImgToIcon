namespace CroketWorld.ImgToIcon;

/// <summary>Formats conversion progress for the console front end.</summary>
internal sealed class ConsoleConversionReporter(bool quiet) : IProgress<ConversionProgress>
{
    /// <summary>Writes one input result to the console.</summary>
    /// <param name="value">The most recently completed input result.</param>
    public void Report(ConversionProgress value)
    {
        var result = value.Result;
        if (result.Succeeded)
        {
            if (!quiet)
                ConsoleOutput.WriteLine($"  ✓ {result.InputPath}  →  {result.OutputPath}");
            return;
        }

        if (string.IsNullOrEmpty(result.InputPath))
            ConsoleOutput.WriteError(result.Error ?? Local.T("No se encontraron archivos de imagen para convertir.", "No image files were found to convert."));
        else
            ConsoleOutput.WriteError($"  ✗ {result.InputPath}: {result.Error}");
    }

    /// <summary>Writes the batch summary to the console.</summary>
    /// <param name="summary">The completed batch summary.</param>
    public void WriteSummary(ConversionSummary summary)
    {
        if (!quiet || summary.Failed > 0)
            ConsoleOutput.WriteLine(Local.T($"\nResultado: {summary.Succeeded} correctas, {summary.Failed} con error.", $"\nResult: {summary.Succeeded} converted, {summary.Failed} failed."));
    }
}
