using System.Xml.Linq;
using CroketWorld.ImgToIcon;
using ImageMagick;
using ImageMagick.Drawing;

namespace ImgToIcon.Tests;

public sealed class FormatTests : IDisposable
{
    private const string Drawing = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\"><rect x=\"6\" y=\"6\" width=\"12\" height=\"12\" fill=\"#0000ff\"/></svg>";
    private readonly string _folder = Directory.CreateTempSubdirectory("imgtoicon-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void AnImageBecomesRealShapes()
    {
        var output = Convert(Shapes("shapes.png"), "svg");

        var root = XDocument.Load(output).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.DoesNotContain(root.Descendants(), static e => e.Name.LocalName == "image");
        Assert.Contains(root.Descendants(), static e => e.Name.LocalName == "path");
        Assert.True(new FileInfo(output).Length < 4000, "Two flat shapes need few points.");
    }

    [Fact]
    public void TheShapesKeepColoursPlacesAndTransparency()
    {
        using var drawn = new MagickImage(Convert(Shapes("shapes.png"), "svg"), new MagickReadSettings { BackgroundColor = MagickColors.Transparent });

        Assert.Equal((100u, 80u), (drawn.Width, drawn.Height));
        AssertColour(drawn, 2, 2, 0, 0, 0, 0);
        AssertColour(drawn, 30, 40, 255, 0, 0, 255);
        AssertColour(drawn, 75, 40, 0, 0, 255, 255);
    }

    [Fact]
    public void AnImageGoesToSvgAndBackAlmostUnchanged()
    {
        var original = Shapes("shapes.png");
        using var before = new MagickImage(original);
        using var after = new MagickImage(Convert(original, "svg"), new MagickReadSettings { BackgroundColor = MagickColors.Transparent });

        Assert.True(before.Compare(after, ErrorMetric.RootMeanSquared) < 0.03);
    }

    [Fact]
    public void EmbedKeepsThePixels()
    {
        var output = Convert(Shapes("shapes.png"), "svg", static o => o.SvgMode = SvgMode.Embed);

        var image = Assert.Single(XDocument.Load(output).Root!.Elements());
        Assert.Equal("image", image.Name.LocalName);
        using var pixels = new MagickImage(System.Convert.FromBase64String(image.Attribute("href")!.Value.Split(',')[1]));
        AssertColour(pixels, 30, 40, 255, 0, 0, 255);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void TheNumberOfColoursIsRespected(int colours)
    {
        var path = Path.Combine(_folder, "gradient.png");
        using (var gradient = new MagickImage("gradient:red-blue", 64, 64))
            gradient.Write(path);

        var fills = XDocument.Load(Convert(path, "svg", o => o.SvgColours = colours)).Descendants()
            .Select(static e => e.Attribute("fill")?.Value).Where(static f => f is not null and not "none").Distinct().Count();

        Assert.InRange(fills, 2, colours);
    }

    [Fact]
    public void AnEmptyImageGivesAValidSvg()
    {
        var path = Path.Combine(_folder, "empty.png");
        using (var empty = new MagickImage(MagickColors.Transparent, 10, 10))
            empty.Write(path);

        Assert.Equal("svg", XDocument.Load(Convert(path, "svg")).Root!.Name.LocalName);
    }

    [Fact]
    public void AnSvgIsDrawnAtTheAskedSizeWithSharpEdges()
    {
        using var image = new MagickImage(Convert(Svg(), "png", static o => o.Width = o.Height = 480));

        Assert.Equal((480u, 480u), (image.Width, image.Height));
        AssertColour(image, 10, 10, 0, 0, 0, 0);
        AssertColour(image, 117, 240, 0, 0, 0, 0);
        AssertColour(image, 123, 240, 0, 0, 255, 255);
    }

    [Fact]
    public void AnSvgBecomesAnIconWithEverySizeAndTransparency()
    {
        using var icon = new MagickImageCollection(Convert(Svg(), "ico"));

        Assert.Equal([16u, 24u, 32u, 48u, 64u, 128u, 256u], icon.Select(static i => i.Width).Order());
        var largest = icon.MaxBy(static i => i.Width)!;
        AssertColour(largest, 5, 5, 0, 0, 0, 0);
        AssertColour(largest, 128, 128, 0, 0, 255, 255);
    }

    [Fact]
    public void AnSvgToSvgKeepsTheDrawing()
    {
        Assert.Equal(Drawing, File.ReadAllText(Convert(Svg(), "svg")));

        var root = XDocument.Load(Convert(Svg(), "svg", static o => (o.Width, o.Height, o.FitMode) = (200, 100, FitMode.Stretch))).Root!;
        Assert.Equal(("200", "100", "none"), (root.Attribute("width")!.Value, root.Attribute("height")!.Value, root.Attribute("preserveAspectRatio")!.Value));
        Assert.Single(root.Elements());
    }

    [Fact]
    public void AFileThatIsNotAnSvgFails()
    {
        var path = Path.Combine(_folder, "false.svg");
        File.WriteAllText(path, "<html/>");

        Assert.Equal(1, Run([path], "svg").Failed);
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("png", 1)]
    [InlineData("jpeg", 1)]
    [InlineData("bmp", 1)]
    [InlineData("ico", 7)]
    [InlineData("svg", 1)]
    [InlineData("gif", 3)]
    [InlineData("webp", 3)]
    [InlineData("tiff", 3)]
    public void AnAnimationUsesOneFrameWhereThereIsNoRoomForMore(string format, int frames)
    {
        var output = Convert(Frames("animation.gif"), format);

        using var result = new MagickImageCollection(output);
        Assert.Equal(frames, result.Count);
        Assert.Empty(Directory.GetFiles(_folder, ".imgtoicon*"));
    }

    [Theory]
    [InlineData("tiff", 3)]
    [InlineData("png", 1)]
    [InlineData("webp", 1)]
    public void ThePagesOfATiffOnlyStayInATiff(string format, int pages)
    {
        using var result = new MagickImageCollection(Convert(Frames("pages.tiff"), format));

        Assert.Equal(pages, result.Count);
    }

    [Fact]
    public void ACompressedTiffBecomesAReadablePsd()
    {
        using var result = new MagickImage(Convert(Frames("pages.tiff"), "psd"));

        AssertColour(result, 10, 10, 255, 0, 0, 255);
    }

    [Fact]
    public void ARotatedPhotoIsStraightened()
    {
        var path = Path.Combine(_folder, "rotated.jpg");
        using (var photo = new MagickImage(MagickColors.Red, 80, 40))
        {
            var profile = new ExifProfile();
            profile.SetValue(ExifTag.Orientation, (ushort)6);
            photo.SetProfile(profile);
            photo.Orientation = Orientation.RightTop;
            photo.Write(path);
        }

        using (var check = new MagickImage(path))
            Assert.Equal("RightTop", check.Orientation.ToString());

        using var result = new MagickImage(Convert(path, "png"));
        Assert.Equal((40u, 80u), (result.Width, result.Height));
    }

    [Fact]
    public void JpegHasWhiteOrTheChosenColourInsteadOfTransparency()
    {
        using var white = new MagickImage(Convert(Shapes("shapes.png"), "jpeg"));
        AssertColour(white, 2, 2, 255, 255, 255, 255, 6);

        using var green = new MagickImage(Convert(Shapes("shapes2.png"), "jpeg", static o => o.Background = "#00ff00"));
        AssertColour(green, 2, 2, 0, 255, 0, 255, 6);
    }

    [Fact]
    public void ImagesWithTheSameNameDoNotReplaceEachOther()
    {
        var output = Path.Combine(_folder, "out");
        var summary = Run([Shapes("logo.png"), Frames("logo.gif")], "webp", o => (o.OutputDirectory, o.Overwrite) = (output, true));

        Assert.Equal(2, summary.Succeeded);
        Assert.Equal(["logo.webp", "logo_1.webp"], Directory.GetFiles(output).Select(static f => Path.GetFileName(f)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnAnimationSurvivesInAnApngAndComesBack()
    {
        var apng = Convert(Frames("moving.gif"), "apng");
        using var original = new MagickImageCollection(Frames("again.gif"));
        original.Coalesce();
        var gif = Path.Combine(_folder, "back");
        Assert.Equal(1, Run([apng], "gif", o => o.OutputDirectory = gif).Succeeded);

        using var back = new MagickImageCollection(Directory.GetFiles(gif).Single());
        back.Coalesce();
        Assert.Equal(original.Count, back.Count);
        for (var index = 0; index < back.Count; index++)
        {
            Assert.Equal(original[index].AnimationDelay, back[index].AnimationDelay);
            Assert.True(original[index].Compare(back[index], ErrorMetric.RootMeanSquared) < 0.02);
        }
    }

    [Fact]
    public void TheFramesOfAnApngAreDrawnOverThePreviousOnes()
    {
        // Red; a blue corner that goes away; a green one over what was there before.
        var path = Path.Combine(_folder, "parts.png");
        File.WriteAllBytes(path, Apng((MagickColors.Red, 20, 0, 0), (MagickColors.Blue, 10, 10, 2), (MagickColors.Lime, 10, 0, 0)));

        using var result = new MagickImageCollection(Convert(path, "webp", static o => o.Quality = 100));
        result.Coalesce();
        Assert.Equal(3, result.Count);
        AssertColour(result[0], 15, 15, 255, 0, 0, 255, 12);
        AssertColour(result[1], 15, 15, 0, 0, 255, 255, 12);
        AssertColour(result[1], 5, 5, 255, 0, 0, 255, 12);
        AssertColour(result[2], 15, 15, 255, 0, 0, 255, 12);
        AssertColour(result[2], 5, 5, 0, 255, 0, 255, 12);

        using var still = new MagickImage(Convert(path, "bmp"));
        AssertColour(still, 5, 5, 255, 0, 0, 255, 0);
    }

    private static byte[] Apng(params (IMagickColor<byte> Colour, uint Size, int Offset, byte Dispose)[] frames)
    {
        using var file = new MemoryStream();
        var sequence = 0;
        foreach (var (colour, size, offset, dispose) in frames)
        {
            using var image = new MagickImage(colour, size, size);
            var png = image.ToByteArray(MagickFormat.Png32);
            var isFirst = file.Length == 0;
            if (isFirst)
            {
                file.Write(png.AsSpan(0, 33));
                Chunk("acTL", [.. Number(frames.Length), .. Number(0)]);
            }

            Chunk("fcTL", [.. Number(sequence++), .. Number((int)size), .. Number((int)size), .. Number(offset), .. Number(offset), 0, 1, 0, 10, dispose, 0]);
            for (var position = 33; position < png.Length;)
            {
                var length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(position));
                if (System.Text.Encoding.ASCII.GetString(png, position + 4, 4) == "IDAT")
                {
                    var data = png[(position + 8)..(position + 8 + length)];
                    if (isFirst)
                        Chunk("IDAT", data);
                    else
                        Chunk("fdAT", [.. Number(sequence++), .. data]);
                }

                position += length + 12;
            }
        }

        Chunk("IEND", []);
        return file.ToArray();

        static byte[] Number(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

        void Chunk(string type, byte[] data)
        {
            file.Write(Number(data.Length));
            file.Write(System.Text.Encoding.ASCII.GetBytes(type));
            file.Write(data);
            file.Write(Number(0));
        }
    }
    [Fact]
    public void EveryListedFormatCanBeWritten()
    {
        var source = Shapes("shapes.png");
        foreach (var (name, _, _) in ImageConverter.GetFormats())
            Assert.True(Run([source], name, o => o.OutputDirectory = Path.Combine(_folder, name)).Succeeded == 1, name);
    }

    private static void AssertColour(IMagickImage<byte> image, int x, int y, byte red, byte green, byte blue, byte alpha, int tolerance = 3)
    {
        using var pixels = image.GetPixels();
        var colour = pixels.GetPixel(x, y).ToColor()!;
        Assert.InRange(colour.A, alpha - tolerance, alpha + tolerance);
        if (alpha == 0)
            return;
        Assert.InRange(colour.R, red - tolerance, red + tolerance);
        Assert.InRange(colour.G, green - tolerance, green + tolerance);
        Assert.InRange(colour.B, blue - tolerance, blue + tolerance);
    }

    private string Svg()
    {
        var path = Path.Combine(_folder, "drawing.svg");
        File.WriteAllText(path, Drawing);
        return path;
    }

    /// <summary>A red circle and a blue square on a transparent background.</summary>
    private string Shapes(string name)
    {
        var path = Path.Combine(_folder, name);
        using var image = new MagickImage(MagickColors.Transparent, 100, 80);
        new Drawables().FillColor(MagickColors.Red).Circle(30, 40, 30, 20).FillColor(MagickColors.Blue).Rectangle(60, 25, 90, 55).Draw(image);
        image.Write(path);
        return path;
    }

    private string Frames(string name)
    {
        var path = Path.Combine(_folder, name);
        using var frames = new MagickImageCollection();
        foreach (var colour in (MagickColor[])[MagickColors.Red, MagickColors.Lime, MagickColors.Blue])
        {
            var frame = new MagickImage(colour, 40, 30);
            if (name.EndsWith("gif", StringComparison.Ordinal))
                frame.AnimationDelay = 20;
            else
                frame.Settings.Compression = CompressionMethod.LZW;
            frames.Add(frame);
        }

        frames.Write(path);
        return path;
    }

    private static string Convert(string input, string format, Action<ConversionOptions>? change = null)
    {
        var summary = Run([input], format, change);
        Assert.True(summary.Succeeded == 1, summary.Results[0].Error);
        return summary.Results[0].OutputPath!;
    }

    private static ConversionSummary Run(IEnumerable<string> inputs, string format, Action<ConversionOptions>? change = null)
    {
        var options = new ConversionOptions { Format = format, Suffix = "-new" };
        if (inputs.Count() > 1)
            options.Suffix = string.Empty;
        options.Inputs.AddRange(inputs);
        change?.Invoke(options);
        return ImageConverter.Convert(options);
    }
}
