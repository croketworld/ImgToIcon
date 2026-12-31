using CroketWorld.ImgToIcon;

namespace ImgToIcon.Tests;

public sealed class ImageConverterTests : IDisposable
{
    private readonly System.Globalization.CultureInfo _culture = System.Globalization.CultureInfo.CurrentUICulture;

    /// <summary>The texts are compared in Spanish, whatever the language of the system.</summary>
    public ImageConverterTests() => System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("es-ES");

    public void Dispose() => System.Globalization.CultureInfo.CurrentUICulture = _culture;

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

    [Fact]
    public void AWildcardOnlyTakesTheFilesThatMatch()
    {
        using var temp = new TemporaryDirectory();
        CopyTestImage(temp.Path, "icon-a.png");
        CopyTestImage(temp.Path, "icon-b.png");
        CopyTestImage(temp.Path, "other.png");
        var options = new ConversionOptions { OutputDirectory = Path.Combine(temp.Path, "out"), Format = "webp" };
        options.Inputs.Add(Path.Combine(temp.Path, "icon-*.png"));

        Assert.Equal(2, ImageConverter.Convert(options).Succeeded);
        Assert.Equal(["icon-a.webp", "icon-b.webp"], Directory.GetFiles(options.OutputDirectory).Select(static f => Path.GetFileName(f)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WithoutTheOptionTheSubfoldersAreNotIncluded()
    {
        using var temp = new TemporaryDirectory();
        CopyTestImage(temp.Path, "top.png");
        CopyTestImage(Directory.CreateDirectory(Path.Combine(temp.Path, "nested")).FullName, "nested.png");
        var options = new ConversionOptions { Format = "webp" };
        options.Inputs.Add(temp.Path);

        Assert.Equal(1, ImageConverter.Convert(options).Succeeded);
        Assert.True(File.Exists(Path.Combine(temp.Path, "top.webp")));
    }

    [Fact]
    public void AnOutputFolderThatCannotBeUsedIsAnError()
    {
        using var temp = new TemporaryDirectory();
        var image = CopyTestImage(temp.Path, "a.png");
        var options = new ConversionOptions { OutputDirectory = image, Format = "webp" };
        options.Inputs.Add(image);

        var summary = ImageConverter.Convert(options);

        Assert.Equal((0, 1), (summary.Succeeded, summary.Failed));
        Assert.Contains(image, summary.Results[0].Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOriginalIsNeverReplaced()
    {
        using var temp = new TemporaryDirectory();
        var image = CopyTestImage(temp.Path, "a.png");
        var before = File.ReadAllBytes(image);
        var options = new ConversionOptions { Format = "png", Overwrite = true };
        options.Inputs.Add(image);

        Assert.Equal(1, ImageConverter.Convert(options).Failed);
        Assert.Equal(before, File.ReadAllBytes(image));
        Assert.Equal([image], Directory.GetFiles(temp.Path));
    }

    [Fact]
    public void AFolderOnlyGivesItsImages()
    {
        using var temp = new TemporaryDirectory();
        CopyTestImage(temp.Path, "a.png");
        foreach (var name in (string[])["notas.txt", "guía.pdf", "vídeo.mp4", "letra.ttf", "plano.eps", "app.js.map"])
            File.WriteAllText(Path.Combine(temp.Path, name), "x");
        var options = new ConversionOptions();
        options.Inputs.Add(temp.Path);

        var summary = ImageConverter.Convert(options);

        Assert.Equal((1, 0), (summary.Succeeded, summary.Failed));
    }

    [Theory]
    [InlineData("%PDF-1.4\n", "PDF")]
    [InlineData("%!PS-Adobe-3.0\nshowpage", "PostScript")]
    [InlineData("nada", "(")]
    public void AFileThatIsNotAnImageIsExplainedWithoutInternalDetails(string content, string expected)
    {
        using var temp = new TemporaryDirectory();
        var file = Path.Combine(temp.Path, "a.png");
        File.WriteAllText(file, content);
        var options = new ConversionOptions();
        options.Inputs.Add(file);

        var error = ImageConverter.Convert(options).Results.Single().Error!;

        Assert.Contains(expected, error, StringComparison.Ordinal);
        Assert.DoesNotContain(temp.Path, error, StringComparison.Ordinal);
        Assert.DoesNotContain("error/", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConversionsAtTheSameTimeDoNotTakeTheSameName()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "out");
        var tasks = Enumerable.Range(0, 8).Select(i =>
        {
            var options = new ConversionOptions { OutputDirectory = output, Format = "webp" };
            options.Inputs.Add(CopyTestImage(Directory.CreateDirectory(Path.Combine(temp.Path, $"{i}")).FullName, "same.png"));
            return ImageConverter.ConvertAsync(options);
        }).ToArray();

        var summaries = await Task.WhenAll(tasks);

        Assert.All(summaries, static summary => Assert.Equal(1, summary.Succeeded));
        Assert.Equal(8, summaries.Select(static summary => summary.Results[0].OutputPath).Distinct().Count());
        Assert.Equal(8, Directory.GetFiles(output).Length);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(" ", true)]
    [InlineData("#fff", true)]
    [InlineData("10A37F", true)]
    [InlineData("red", false)]
    [InlineData("#12345", false)]
    public void OnlyHexadecimalBackgroundsAreValid(string? colour, bool expected) => Assert.Equal(expected, ImageConverter.IsBackground(colour));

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
