using CroketWorld.ImgToIcon;

namespace ImgToIcon.Tests;

public sealed class CommandLineTests
{
    private static readonly int[] expected = [16, 24, 32, 48, 64, 128, 256];
    private static readonly int[] expectedArray = [16, 32, 256];
    private static readonly string[] expectedArray0 = ["one.png", "two.webp"];
    private static readonly int[] expectedArray1 = [16, 48, 256];

    [Fact]
    public void ParseWithoutArgumentsUsesConversionDefaults()
    {
        var result = CommandLine.Parse([]);

        Assert.Equal(RequestedAction.Convert, result.Action);
        Assert.Null(result.Error);
        Assert.Equal("ico", result.Options.Format);
        Assert.Equal(expected, result.Options.IconSizes);
        Assert.Equal(90, result.Options.Quality);
        Assert.Equal(FitMode.Contain, result.Options.FitMode);
    }

    [Fact]
    public void ParseSupportsActionsAndEveryConversionSetting()
    {
        var result = CommandLine.Parse(
        [
            "--format", ".jpg", "--output-dir=out", "--size", "512x256", "--sizes", "32,16,32,256",
            "--quality", "77", "--background", "#abcdef", "--fit", "cover", "--suffix", "-small",
            "--overwrite", "--recursive", "--quiet", "one.png", "two.webp"
        ]);

        Assert.Null(result.Error);
        Assert.Equal("jpeg", result.Options.Format);
        Assert.Equal("out", result.Options.OutputDirectory);
        Assert.Equal(512, result.Options.Width);
        Assert.Equal(256, result.Options.Height);
        Assert.Equal(expectedArray, result.Options.IconSizes);
        Assert.Equal(77, result.Options.Quality);
        Assert.Equal("#abcdef", result.Options.Background);
        Assert.Equal(FitMode.Cover, result.Options.FitMode);
        Assert.Equal("-small", result.Options.Suffix);
        Assert.True(result.Options.Overwrite);
        Assert.True(result.Options.Recursive);
        Assert.True(result.Options.Quiet);
        Assert.Equal(expectedArray0, result.Options.Inputs);
    }

    [Theory]
    [InlineData("-h", RequestedAction.Help)]
    [InlineData("--help", RequestedAction.Help)]
    [InlineData("--formats", RequestedAction.Formats)]
    [InlineData("--version", RequestedAction.Version)]
    [InlineData("--menu", RequestedAction.Menu)]
    public void ParseRecognizesApplicationActions(string argument, RequestedAction expected)
    {
        var result = CommandLine.Parse([argument]);

        Assert.Equal(expected, result.Action);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData("--format", "")]
    [InlineData("--format", "unknown")]
    [InlineData("--quality", "101")]
    [InlineData("--size", "0")]
    [InlineData("--sizes", "16,257")]
    [InlineData("--fit", "unknown")]
    [InlineData("--bad", "")]
    public void ParseReturnsAnErrorForInvalidOptions(string option, string value)
    {
        var arguments =  value == null || value.Length == 0 ? [option] : new[] { option, value };

        Assert.NotNull(CommandLine.Parse(arguments).Error);
    }

    [Theory]
    [InlineData("256", 256, 256)]
    [InlineData("512x256", 512, 256)]
    [InlineData("512 × 256", 512, 256)]
    public void TryParseSizeAcceptsSquareAndRectangularSizes(string text, int expectedWidth, int expectedHeight)
    {
        Assert.True(CommandLine.TryParseSize(text, out var width, out var height));
        Assert.Equal(expectedWidth, width);
        Assert.Equal(expectedHeight, height);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("16385")]
    [InlineData("12x")]
    [InlineData("1x2x3")]
    public void TryParseSizeRejectsInvalidSizes(string text) =>
        Assert.False(CommandLine.TryParseSize(text, out _, out _));

    [Fact]
    public void TryParseIconSizesSortsAndRemovesDuplicates()
    {
        Assert.True(CommandLine.TryParseIconSizes("48, 16,48,256", out var sizes));
        Assert.Equal(expectedArray1, sizes);
        Assert.False(CommandLine.TryParseIconSizes("1,257", out _));
        Assert.False(CommandLine.TryParseIconSizes(" , ", out _));
    }

    [Fact]
    public void ParseReadsTheSvgLogAndLanguageOptions()
    {
        var result = CommandLine.Parse(["--svg", "embed", "--colors", "8", "--log", "a.log", "--silent", "logo.png"]);

        Assert.Null(result.Error);
        Assert.Equal((SvgMode.Embed, 8, "a.log", true), (result.Options.SvgMode, result.Options.SvgColours, result.Options.LogPath, result.Options.Quiet));
        Assert.Equal(RequestedAction.Support, CommandLine.Parse(["--support"]).Action);
        Assert.Equivalent(result.Options, result.Options.Clone());
    }

    [Theory]
    [InlineData("--svg", "other")]
    [InlineData("--svg", "7")]
    [InlineData("--background", "azul")]
    [InlineData("--fit", "7")]
    [InlineData("--colors", "1")]
    [InlineData("--colors", "257")]
    [InlineData("--lang", "xx")]
    [InlineData("--log")]
    public void ParseRejectsWrongValues(params string[] arguments) => Assert.NotNull(CommandLine.Parse(arguments).Error);

    [Theory]
    [InlineData("es", "Convierte imágenes", "Formato de salida")]
    [InlineData("en", "Converts images", "Output format")]
    public void TheHelpUsesTheChosenLanguage(string language, string first, string second)
    {
        var before = System.Globalization.CultureInfo.CurrentUICulture;
        var help = string.Empty;
        try
        {
            Assert.Null(CommandLine.Parse(["--lang", language]).Error);
            help = ImageConverter.GetHelpText();
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = before;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = null;
        }

        Assert.Contains(first, help, StringComparison.Ordinal);
        Assert.Contains(second, help, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogKeepsResultsAndErrors()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("imgtoicon-log-").FullName, "sub", "a.log");
        var summary = new ConversionSummary([new ConversionFileResult("a.png", "a.ico", succeeded: true), new ConversionFileResult("b.png", null, succeeded: false, "broken")]);

        Assert.Null(ConversionLog.TryWrite(path, summary));
        Assert.Null(ConversionLog.TryWrite(path, summary));

        var lines = File.ReadAllLines(path);
        Assert.Equal(6, lines.Length);
        Assert.EndsWith("OK a.png -> a.ico", lines[0], StringComparison.Ordinal);
        Assert.EndsWith("ERROR b.png: broken", lines[1], StringComparison.Ordinal);
        Assert.NotNull(ConversionLog.TryWrite(Path.GetDirectoryName(path)!, summary));
    }
}