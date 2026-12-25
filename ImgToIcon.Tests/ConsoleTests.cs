using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CroketWorld.ImgToIcon;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ImgToIcon.Tests;

/// <summary>Uses the console and its menu as a person would, with the keyboard and the screen in memory.</summary>
[SuppressMessage("Usage", "CA2213", Justification = "The console owns its streams.")]
public sealed class ConsoleTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("imgtoicon-console-").FullName;
    private readonly CultureInfo _culture = CultureInfo.CurrentUICulture;
    private readonly TextReader _in = Console.In;
    private readonly TextWriter _out = Console.Out;
    private readonly TextWriter _error = Console.Error;

    public ConsoleTests() => CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-GB");

    public void Dispose()
    {
        Console.SetIn(_in);
        Console.SetOut(_out);
        Console.SetError(_error);
        CultureInfo.CurrentUICulture = _culture;
        CultureInfo.DefaultThreadCurrentUICulture = null;
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("--help", "--output-dir")]
    [InlineData("--formats", "webp")]
    [InlineData("--version", "ImgToIcon 0.0.1")]
    public void InformationGoesToTheOutputWithoutErrors(string argument, string expected)
    {
        var (code, output, error) = Run([argument]);

        Assert.Equal((0, ""), (code, error));
        Assert.Contains(expected, output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Unknown option", "--nothing")]
    [InlineData("Unknown format", "--format", "nothing")]
    [InlineData("at least one image", "--format", "png")]
    public void WrongArgumentsGiveCodeTwoAndTheHelpInTheErrors(string expected, params string[] arguments)
    {
        var (code, output, error) = Run(arguments);

        Assert.Equal((2, ""), (code, output));
        Assert.Contains(expected, error, StringComparison.Ordinal);
        Assert.Contains("--output-dir", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ConvertingShowsEachFileAndTheTotal()
    {
        var (code, output, error) = Run([Image("a.png"), "--format", "webp"]);

        Assert.Equal((0, ""), (code, error));
        Assert.Contains("a.webp", output, StringComparison.Ordinal);
        Assert.Contains("1 converted, 0 failed", output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_folder, "a.webp")));
    }

    [Fact]
    public void SilentShowsNothingUnlessThereIsAnError()
    {
        Assert.Equal((0, "", ""), Run([Image("a.png"), "--format", "webp", "--silent"]));

        var (code, _, error) = Run([Path.Combine(_folder, "missing.png"), "--silent"]);
        Assert.Equal(1, code);
        Assert.Contains("missing.png", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogIsWrittenAndItsErrorsAreNotHidden()
    {
        var log = Path.Combine(_folder, "logs", "a.log");
        Assert.Equal(0, Run([Image("a.png"), "--log", log]).Code);
        Assert.Contains("OK ", File.ReadAllText(log), StringComparison.Ordinal);

        var (code, _, error) = Run([Image("b.png"), "--log", _folder]);
        Assert.Equal(1, code);
        Assert.Contains("Cannot write the log", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMenuChangesTheSettingsAndConverts()
    {
        var image = Image("a.png");
        var output = Path.Combine(_folder, "out");
        var options = new ConversionOptions();

        var (code, screen) = Menu(options,
            "2", "jpg",
            "3", $"\"{output}\"",
            "4", "1", "20x10", "2", "16,32", "3", "75", "4", "stretch", "5", "#fff", "6", "-new", "7", "8", "9", "trace", "12", "0",
            "1", image, "", "",
            "0");

        Assert.Equal(0, code);
        Assert.Equal(("jpeg", output, 20, 10, 75), (options.Format, options.OutputDirectory, options.Width, options.Height, options.Quality));
        Assert.Equal((FitMode.Stretch, "#fff", "-new", true, true), (options.FitMode, options.Background, options.Suffix, options.Overwrite, options.Recursive));
        Assert.Equal((SvgMode.Trace, 12), (options.SvgMode, options.SvgColours));
        Assert.Equal([16, 32], options.IconSizes);
        Assert.Empty(options.Inputs);
        Assert.Contains("1 converted, 0 failed", screen, StringComparison.Ordinal);
        using var result = new ImageMagick.MagickImage(Path.Combine(output, "a-new.jpg"));
        Assert.Equal((20u, 10u), (result.Width, result.Height));
    }

    [Fact]
    public void TheMenuConvertsSeveralPathsInOneLine()
    {
        var (_, screen) = Menu(new ConversionOptions { Format = "webp" }, "1", $"{Image("a.png")} | \"{Image("b.png")}\"", "", "", "0");

        Assert.Contains("2 converted, 0 failed", screen, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("That option is not in the menu", "x", "")]
    [InlineData("Unknown format", "2", "nothing", "")]
    [InlineData("Invalid size", "4", "1", "0", "", "0")]
    [InlineData("Invalid list", "4", "2", "300", "", "0")]
    [InlineData("The quality must be", "4", "3", "101", "", "0")]
    [InlineData("Unknown option", "4", "4", "7", "", "0")]
    [InlineData("Invalid colour", "4", "5", "red", "", "0")]
    [InlineData("Unknown option", "4", "9", "7", "", "12", "0")]
    [InlineData("The number of colours", "4", "9", "trace", "1", "", "0")]
    public void TheMenuExplainsWrongAnswersAndKeepsTheSettings(string expected, params string[] keys)
    {
        var options = new ConversionOptions { SvgColours = 12 };
        var before = options.Clone();

        var (code, screen) = Menu(options, [.. keys, "0"]);

        Assert.Equal(0, code);
        Assert.Contains(expected, screen, StringComparison.Ordinal);
        Assert.Equivalent(before, options);
    }

    [Fact]
    public void TheMenuChangesTheLanguageShowsTheHelpAndLeaves()
    {
        var (code, screen) = Menu(new ConversionOptions(), "6", "5", "", "0");

        Assert.Equal(0, code);
        Assert.Contains("Image converter", screen, StringComparison.Ordinal);
        Assert.Contains("Conversor de imágenes", screen, StringComparison.Ordinal);
        Assert.Contains("--output-dir", screen, StringComparison.Ordinal);
        Assert.EndsWith("Hasta pronto.", screen.TrimEnd(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("4")]
    [InlineData("1")]
    public void TheMenuEndsWhenThereIsNothingElseToRead(params string[] keys) => Assert.Equal(0, Menu(new ConversionOptions(), keys).Code);

    private string Image(string name)
    {
        var path = Path.Combine(_folder, name);
        using var image = new ImageMagick.MagickImage(ImageMagick.MagickColors.Red, 8, 8);
        image.Write(path);
        return path;
    }

    private static (int Code, string Output, string Error) Run(string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Console.SetOut(output);
        Console.SetError(error);
        // Main changes the encoding, which replaces the writers, so the arguments are run without it.
        var code = Program.Run(arguments);
        return (code, output.ToString(), error.ToString());
    }

    private static (int Code, string Screen) Menu(ConversionOptions options, params string[] keys)
    {
        using var output = new StringWriter();
        using var input = new StringReader(string.Join(Environment.NewLine, keys));
        Console.SetOut(output);
        Console.SetError(output);
        Console.SetIn(input);
        return (InteractiveMenu.Run(options), output.ToString());
    }
}
