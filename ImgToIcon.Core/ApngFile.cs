using System.Buffers.Binary;
using System.Text;
using ImageMagick;

namespace CroketWorld.ImgToIcon;

/// <summary>Reads and writes animated PNG files, for which ImageMagick needs a separate copy of FFmpeg.</summary>
internal static class ApngFile
{
    private const int FrameControlLength = 26;
    private const byte DisposeToBackground = 1;
    private const byte DisposeToPrevious = 2;
    private const byte BlendOver = 1;
    private const int DefaultTicksPerSecond = 100;

    private static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = [.. Enumerable.Range(0, 256).Select(static value =>
    {
        var crc = (uint)value;
        for (var bit = 0; bit < 8; bit++)
            crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
        return crc;
    })];

    /// <summary>Adds the complete frames of an animated PNG.</summary>
    /// <returns><see langword="false"/> if the file is not a PNG with an animation.</returns>
    public static bool TryRead(MagickImageCollection target, string path)
    {
        if (!IsAnimated(path))
            return false;

        var chunks = ReadChunks(File.ReadAllBytes(path));
        var header = chunks[0].Data;
        // The palette, transparency and colour profile are the same for all the frames.
        var shared = chunks.Skip(1).TakeWhile(static c => c.Type != "IDAT").Where(static c => c.Type is not ("acTL" or "fcTL")).ToList();
        var plays = BinaryPrimitives.ReadUInt32BigEndian(chunks.First(static c => c.Type == "acTL").Data);

        using var canvas = new MagickImage(MagickColors.Transparent, BinaryPrimitives.ReadUInt32BigEndian(header), BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(4)));
        byte[]? control = null;
        var pixels = new List<byte[]>();
        foreach (var (type, data) in chunks)
        {
            if (type is "fcTL" or "IEND")
            {
                if (control is not null && pixels.Count > 0)
                    target.Add(Draw(canvas, control, Assemble(header, control, shared, pixels), plays));
                control = data;
                pixels.Clear();
            }
            else if (type == "IDAT")
            {
                pixels.Add(data);
            }
            else if (type == "fdAT")
            {
                pixels.Add(data[4..]);
            }
        }

        return target.Count > 0;
    }

    /// <summary>Writes the frames, which must be complete and of the same size.</summary>
    public static void Write(MagickImageCollection source, string path)
    {
        using var output = File.Create(path);
        output.Write(Signature);
        var sequence = 0u;
        for (var index = 0; index < source.Count; index++)
        {
            var frame = source[index];
            frame.ResetPage();
            var chunks = ReadChunks(frame.ToByteArray(MagickFormat.Png32));
            if (index == 0)
            {
                WriteChunk(output, "IHDR", chunks[0].Data);
                var animation = new byte[8];
                BinaryPrimitives.WriteUInt32BigEndian(animation, (uint)source.Count);
                BinaryPrimitives.WriteUInt32BigEndian(animation.AsSpan(4), frame.AnimationIterations);
                WriteChunk(output, "acTL", animation);
                foreach (var chunk in chunks.Skip(1).TakeWhile(static c => c.Type != "IDAT"))
                    WriteChunk(output, chunk.Type, chunk.Data);
            }

            WriteChunk(output, "fcTL", FrameControl(sequence++, frame));
            foreach (var (_, data) in chunks.Where(static c => c.Type == "IDAT"))
            {
                if (index == 0)
                {
                    WriteChunk(output, "IDAT", data);
                    continue;
                }

                var numbered = new byte[data.Length + 4];
                BinaryPrimitives.WriteUInt32BigEndian(numbered, sequence++);
                data.CopyTo(numbered, 4);
                WriteChunk(output, "fdAT", numbered);
            }
        }

        WriteChunk(output, "IEND", []);
    }

    // The animation is announced before the pixels, so the whole file is not needed to know.
    private static bool IsAnimated(string path)
    {
        using var input = File.OpenRead(path);
        var start = new byte[8];
        if (input.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) < start.Length || !start.AsSpan().SequenceEqual(Signature))
            return false;
        while (input.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length)
        {
            var type = Encoding.ASCII.GetString(start, 4, 4);
            if (type is "acTL")
                return true;
            if (type is "IDAT" or "IEND")
                return false;
            input.Seek(BinaryPrimitives.ReadUInt32BigEndian(start) + 4L, SeekOrigin.Current);
        }

        return false;
    }

    private static MagickImage Draw(MagickImage canvas, byte[] control, byte[] png, uint plays)
    {
        var x = (int)BinaryPrimitives.ReadUInt32BigEndian(control.AsSpan(12));
        var y = (int)BinaryPrimitives.ReadUInt32BigEndian(control.AsSpan(16));
        uint numerator = BinaryPrimitives.ReadUInt16BigEndian(control.AsSpan(20));
        uint denominator = BinaryPrimitives.ReadUInt16BigEndian(control.AsSpan(22));
        var (dispose, blend) = (control[24], control[25]);

        using var before = dispose == DisposeToPrevious ? (MagickImage)canvas.Clone() : null;
        using var part = new MagickImage(png, MagickFormat.Png);
        part.ResetPage();
        canvas.Composite(part, x, y, blend == BlendOver ? CompositeOperator.Over : CompositeOperator.Copy);

        var frame = (MagickImage)canvas.Clone();
        frame.AnimationTicksPerSecond = DefaultTicksPerSecond;
        frame.AnimationDelay = Math.Max(1, (uint)Math.Round((double)numerator * DefaultTicksPerSecond / (denominator == 0 ? DefaultTicksPerSecond : denominator)));
        frame.AnimationIterations = plays;
        // Each frame is complete, so nothing of the previous one may show through it.
        frame.GifDisposeMethod = GifDisposeMethod.Background;

        if (before is not null)
        {
            canvas.Composite(before, 0, 0, CompositeOperator.Copy);
        }
        else if (dispose == DisposeToBackground)
        {
            using var hole = new MagickImage(MagickColors.Transparent, part.Width, part.Height);
            canvas.Composite(hole, x, y, CompositeOperator.Copy);
        }

        return frame;
    }

    // A frame is a PNG of its own, with the size that its control says.
    private static byte[] Assemble(byte[] header, byte[] control, List<(string Type, byte[] Data)> shared, List<byte[]> pixels)
    {
        var ownHeader = (byte[])header.Clone();
        control.AsSpan(4, 8).CopyTo(ownHeader);
        using var png = new MemoryStream();
        png.Write(Signature);
        WriteChunk(png, "IHDR", ownHeader);
        foreach (var (type, data) in shared)
            WriteChunk(png, type, data);
        foreach (var data in pixels)
            WriteChunk(png, "IDAT", data);
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static byte[] FrameControl(uint sequence, IMagickImage<byte> frame)
    {
        var ticks = frame.AnimationTicksPerSecond > 0 ? frame.AnimationTicksPerSecond : DefaultTicksPerSecond;
        var control = new byte[FrameControlLength];
        BinaryPrimitives.WriteUInt32BigEndian(control, sequence);
        BinaryPrimitives.WriteUInt32BigEndian(control.AsSpan(4), frame.Width);
        BinaryPrimitives.WriteUInt32BigEndian(control.AsSpan(8), frame.Height);
        BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(20), (ushort)Math.Min(ushort.MaxValue, frame.AnimationDelay));
        BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(22), (ushort)Math.Min(ushort.MaxValue, ticks));
        return control;
    }

    private static List<(string Type, byte[] Data)> ReadChunks(byte[] png)
    {
        var chunks = new List<(string, byte[])>();
        for (var position = Signature.Length; position + 12 <= png.Length;)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(position));
            if (length > png.Length - position - 12)
                throw new InvalidDataException(Local.T("El archivo PNG está incompleto.", "The PNG file is incomplete."));
            var data = position + 8;
            chunks.Add((Encoding.ASCII.GetString(png, position + 4, 4), png[data..(data + (int)length)]));
            position = data + (int)length + 4;
        }

        if (chunks.Count == 0 || chunks[0].Item1 != "IHDR")
            throw new InvalidDataException(Local.T("El archivo PNG no es válido.", "The PNG file is not valid."));
        return chunks;
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)data.Length);
        output.Write(number);
        var name = Encoding.ASCII.GetBytes(type);
        output.Write(name);
        output.Write(data);
        var crc = uint.MaxValue;
        foreach (var value in name)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        foreach (var value in data)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
        output.Write(number);
    }
}