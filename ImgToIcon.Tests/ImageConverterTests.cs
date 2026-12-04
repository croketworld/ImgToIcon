using CroketWorld.ImgToIcon;

namespace ImgToIcon.Tests;

public sealed class ImageConverterTests
{
    [Theory]
    [InlineData("ico", "ico")]
    [InlineData(".PNG", "png")]
    [InlineData("jpg", "jpeg")]
    [InlineData("webp", "webp")]
    [InlineData("svg", "svg")]
    public void TryNormalizeFormatResolvesAliases(string input, string expected)
    {
        Assert.True(ImageConverter.TryNormalizeFormat(input, out var format));
        Assert.Equal(expected, format);
    }

    [Fact]
    public void FormatsAndHelpContainCoreUserInformation()
    {
        var formats = ImageConverter.GetFormats();
        Assert.Contains(formats, format => format.Name == "ico");
        Assert.Contains(formats, format => format.Name == "png");
        Assert.Contains(formats, format => format.Name == "webp");
        Assert.Contains("--output-dir", ImageConverter.GetHelpText(), StringComparison.InvariantCultureIgnoreCase);
        Assert.Contains("FORMATO", ImageConverter.GetFormatsText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConvertWritesAValidOutputAndReportsProgress()
    {
        using var temp = new TemporaryDirectory();
        var input = CopyTestImage(temp.Path, "source.png");
        var progress = new List<ConversionProgress>();
        var reporter = new InlineProgress<ConversionProgress>(progress.Add);
        var options = new ConversionOptions { OutputDirectory = temp.Path, Format = "png", Suffix = "-converted" };
        options.Inputs.Add(input);

        var summary = ImageConverter.Convert(options, reporter);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal(0, summary.Failed);
        Assert.Equal(0, summary.ExitCode);
        Assert.True(File.Exists(Path.Combine(temp.Path, "source-converted.png")));
        Assert.Single(progress);
        Assert.Equal(1, progress[0].Completed);
        Assert.True(progress[0].Result.Succeeded);
    }

    [Fact]
    public async Task ConvertAsyncProcessesMultipleInputsAndAvoidsOverwritingByDefault()
    {
        using var temp = new TemporaryDirectory();
        var first = CopyTestImage(temp.Path, "first.png");
        var second = CopyTestImage(temp.Path, "second.png");
        var options = new ConversionOptions { OutputDirectory = temp.Path, Format = "png" };
        options.Inputs.AddRange([first, second, first]);

        var summary = await ImageConverter.ConvertAsync(options);

        Assert.Equal(2, summary.Succeeded);
        Assert.Equal(2, summary.Results.Count);
        Assert.True(File.Exists(Path.Combine(temp.Path, "first_1.png")));
        Assert.True(File.Exists(Path.Combine(temp.Path, "second.png")));
    }

    [Fact]
    public void ConvertReturnsFailureForMissingPathsAndEmptyBatches()
    {
        using var temp = new TemporaryDirectory();
        var missing = new ConversionOptions();
        missing.Inputs.Add(Path.Combine(temp.Path, "absent.png"));
        var missingResult = ImageConverter.Convert(missing);
        Assert.Equal(1, missingResult.Failed);
        Assert.Contains("No existe", missingResult.Results[0].Error, StringComparison.Ordinal);

        var emptyResult = ImageConverter.Convert(new ConversionOptions());
        Assert.Equal(1, emptyResult.Failed);
        Assert.Equal(1, emptyResult.ExitCode);
    }

    [Fact]
    public void ConvertExpandsDirectoriesAndHonorsRecursiveOption()
    {
        using var temp = new TemporaryDirectory();
        var inputDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "input")).FullName;
        var nestedDirectory = Directory.CreateDirectory(Path.Combine(inputDirectory, "nested")).FullName;
        CopyTestImage(inputDirectory, "top.png");
        CopyTestImage(nestedDirectory, "nested.png");
        var options = new ConversionOptions { OutputDirectory = Path.Combine(temp.Path, "out"), Format = "png", Recursive = true };
        options.Inputs.Add(inputDirectory);

        var summary = ImageConverter.Convert(options);

        Assert.Equal(2, summary.Succeeded);
        Assert.True(File.Exists(Path.Combine(temp.Path, "out", "top.png")));
        Assert.True(File.Exists(Path.Combine(temp.Path, "out", "nested.png")));
    }

    [Fact]
    public async Task ConvertReportsUnsupportedImageAsFailureAndCancellationIsPreserved()
    {
        using var temp = new TemporaryDirectory();
        var invalid = Path.Combine(temp.Path, "broken.png");
        await File.WriteAllTextAsync(invalid, "not an image");
        var options = new ConversionOptions();
        options.Inputs.Add(invalid);

        Assert.Equal(1, (await ImageConverter.ConvertAsync(options)).Failed);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => ImageConverter.Convert(options, cancellationToken: cancellation.Token));
        await Assert.ThrowsAsync<TaskCanceledException>(async () => await ImageConverter.ConvertAsync(options, cancellationToken: cancellation.Token).ConfigureAwait(false));
    }

    [Fact]
    public void ConversionSummaryCalculatesCountsAndCancellationExitCode()
    {
        var summary = new ConversionSummary(
        [
            new ConversionFileResult("a", "a.ico", succeeded: true),
            new ConversionFileResult("b", null, succeeded: false, "broken")
        ]);

        Assert.Equal(1, summary.Succeeded);
        Assert.Equal(1, summary.Failed);
        Assert.Equal(1, summary.ExitCode);
        Assert.Equal(130, new ConversionSummary([], isCanceled: true).ExitCode);
    }

    private static string CopyTestImage(string directory, string fileName)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "TestData", "imgtoicon-logo.png");
        var target = Path.Combine(directory, fileName);
        File.Copy(source, target);
        return target;
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"ImgToIcon.Tests.{Guid.NewGuid():N}");

        public TemporaryDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
