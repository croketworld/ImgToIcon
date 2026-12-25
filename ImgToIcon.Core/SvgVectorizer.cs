using System.Globalization;
using System.Text;
using ImageMagick;

namespace CroketWorld.ImgToIcon;

/// <summary>Turns the pixels of an image into SVG shapes: areas of one colour with smooth outlines.</summary>
/// <remarks>
/// Colours are grouped, small specks join the area around them, and each border between two areas is drawn
/// only once and shared by both, so no gaps appear between them.
/// </remarks>
internal static class SvgVectorizer
{
    private const int Transparent = -1;
    private const int LongestSide = 3000;
    private const int Opaque = 255;

    /// <summary>Writes an SVG document with the shapes of the image.</summary>
    public static string Trace(IMagickImage<byte> image, int maximumColours)
    {
        var width = image.Width;
        var height = image.Height;
        using var pixels = image.Clone();
        if (pixels.ColorSpace != ColorSpace.sRGB)
            pixels.ColorSpace = ColorSpace.sRGB;
        if (Math.Max(width, height) > LongestSide)
            pixels.Resize(LongestSide, LongestSide);

        using var data = pixels.GetPixels();
        var bitmap = new Bitmap((int)pixels.Width, (int)pixels.Height, data.ToByteArray(PixelMapping.RGBA)!);
        var classes = new ColourMap(bitmap, maximumColours);
        classes.RemoveSpecks();
        return Write(classes, OutlineTracer.Trace(classes), width, height);
    }

    private static string Write(ColourMap map, List<Outline> outlines, uint width, uint height)
    {
        var format = Math.Max(map.Width, map.Height) > 1024 ? "0.#" : "0.##";
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {map.Width} {map.Height}\">\n");

        // Viewers blend the edges of two shapes that touch with what is behind them. A line under the border hides it.
        var seams = outlines.Where(o => ColourMap.IsOpaque(o.Left) && ColourMap.IsOpaque(o.Right)).GroupBy(static o => o.Right).ToList();
        if (seams.Count > 0)
        {
            svg.Append("<g fill=\"none\" stroke-linejoin=\"round\">\n");
            foreach (var seam in seams)
            {
                svg.Append(CultureInfo.InvariantCulture, $"<path stroke=\"{map.Hex(seam.Key)}\" d=\"");
                foreach (var outline in seam)
                {
                    AppendMove(svg, outline.Start, format);
                    AppendSegments(svg, outline.Segments, format);
                }

                svg.Append("\"/>\n");
            }

            svg.Append("</g>\n");
        }

        foreach (var (area, loops) in OutlineTracer.Join(outlines).OrderByDescending(a => map.Area(a.Key)))
        {
            svg.Append(CultureInfo.InvariantCulture, $"<path fill=\"{map.Hex(area)}\"");
            if (!ColourMap.IsOpaque(area))
                svg.Append(CultureInfo.InvariantCulture, $" fill-opacity=\"{ColourMap.Opacity(area):0.##}\"");
            svg.Append(" fill-rule=\"evenodd\" d=\"");
            foreach (var loop in loops)
            {
                AppendMove(svg, loop[0].Start, format);
                foreach (var outline in loop)
                    AppendSegments(svg, outline.Segments, format);
                svg.Append('Z');
            }

            svg.Append("\"/>\n");
        }

        return svg.Append("</svg>\n").ToString();
    }

    private static void AppendMove(StringBuilder svg, PointD point, string format) => AppendPoint(svg.Append('M'), point, format);

    private static void AppendSegments(StringBuilder svg, IReadOnlyList<Segment> segments, string format)
    {
        foreach (var segment in segments)
        {
            if (segment.IsLine)
            {
                AppendPoint(svg.Append('L'), segment.End, format);
                continue;
            }

            AppendPoint(svg.Append('C'), segment.Control1, format);
            AppendPoint(svg.Append(' '), segment.Control2, format);
            AppendPoint(svg.Append(' '), segment.End, format);
        }
    }

    private static void AppendPoint(StringBuilder svg, PointD point, string format) =>
        svg.Append(point.X.ToString(format, CultureInfo.InvariantCulture)).Append(' ').Append(point.Y.ToString(format, CultureInfo.InvariantCulture));

    /// <summary>The pixels as red, green, blue and alpha.</summary>
    internal sealed record Bitmap(int Width, int Height, byte[] Rgba);

    /// <summary>Gives each pixel the number of its group: a colour with an opacity, or transparent.</summary>
    internal sealed class ColourMap
    {
        private const int AlphaStep = 32;
        private readonly Bitmap _bitmap;
        private readonly int[] _groups;
        private readonly byte[] _alpha;
        private readonly bool[] _isSharp;
        private readonly List<(byte R, byte G, byte B)> _palette;
        private Dictionary<int, int> _areas = [];

        public ColourMap(Bitmap bitmap, int maximumColours)
        {
            _bitmap = bitmap;
            Width = bitmap.Width;
            Height = bitmap.Height;
            _isSharp = new bool[Width * Height];
            _alpha = SimplifyAlpha();
            var solid = FindSolidPixels();
            _palette = Palette.Create(bitmap.Rgba, _alpha, solid, maximumColours);
            _groups = Assign(solid);
            CountAreas();
        }

        public int Width { get; }

        public int Height { get; }

        public int this[int x, int y] => x < 0 || y < 0 || x >= Width || y >= Height ? Transparent : _groups[(y * Width) + x];

        public static bool IsOpaque(int group) => group >= 0 && AlphaOf(group) == Opaque;

        public static double Opacity(int group) => AlphaOf(group) / (double)Opaque;

        public int Area(int group) => _areas.GetValueOrDefault(group);

        public string Hex(int group)
        {
            var (r, g, b) = _palette[group / (Opaque + 1)];
            return $"#{r:x2}{g:x2}{b:x2}";
        }

        /// <summary>
        /// The colour of an edge pixel tells how much of it belongs to each side, so the border can be placed inside the pixel.
        /// Returns how far the border is from the line between two pixels, towards the right one.
        /// </summary>
        public double BorderShift((int X, int Y) leftPixel, (int X, int Y) rightPixel, int left, int right) =>
            Purity(leftPixel, left, right) - Purity(rightPixel, right, left);

        /// <summary>Joins areas that are too small to see with the neighbour that surrounds them the most.</summary>
        public void RemoveSpecks()
        {
            var minimum = Math.Clamp(Width * Height / 50_000, Math.Min(Width, Height) > 64 ? 3 : 1, 30);
            for (var pass = 0; pass < 3 && RemoveSpecks(minimum); pass++)
            {
                // Joining two areas can leave another one alone.
            }

            CountAreas();
        }

        private double Purity((int X, int Y) pixel, int own, int other)
        {
            if (pixel.X < 0 || pixel.Y < 0 || pixel.X >= Width || pixel.Y >= Height)
                return 1;
            var rgba = _bitmap.Rgba;
            var i = ((pixel.Y * Width) + pixel.X) * 4;
            if (other == Transparent)
                return Math.Min(1, rgba[i + 3] / (double)AlphaOf(own));
            if (own == Transparent)
                return 1 - Math.Min(1, rgba[i + 3] / (double)AlphaOf(other));
            if (AlphaOf(own) != AlphaOf(other))
                return Math.Clamp((rgba[i + 3] - AlphaOf(other)) / (double)(AlphaOf(own) - AlphaOf(other)), 0, 1);

            var (r, g, b) = _palette[own / (Opaque + 1)];
            var (otherR, otherG, otherB) = _palette[other / (Opaque + 1)];
            double lineR = r - otherR, lineG = g - otherG, lineB = b - otherB;
            double pixelR = rgba[i] - otherR, pixelG = rgba[i + 1] - otherG, pixelB = rgba[i + 2] - otherB;
            var length = (lineR * lineR) + (lineG * lineG) + (lineB * lineB);
            if (length < 1)
                return 1;
            var t = Math.Clamp(((pixelR * lineR) + (pixelG * lineG) + (pixelB * lineB)) / length, 0, 1);
            double restR = pixelR - (t * lineR), restG = pixelG - (t * lineG), restB = pixelB - (t * lineB);
            return (restR * restR) + (restG * restG) + (restB * restB) > 40 * 40 ? 1 : t;
        }

        private static int AlphaOf(int group) => group % (Opaque + 1);

        private void CountAreas() => _areas = _groups.Where(static g => g >= 0).CountBy(static g => g).ToDictionary();

        /// <summary>
        /// The soft edge of a shape is not transparency: it becomes a clean edge. Real transparency, such as a shadow
        /// or tinted glass, covers areas with a similar value, and is kept in steps.
        /// </summary>
        private byte[] SimplifyAlpha()
        {
            var alpha = new byte[Width * Height];
            var even = new bool[alpha.Length];
            int partial = 0, evenCount = 0;
            for (var i = 0; i < alpha.Length; i++)
            {
                var value = _bitmap.Rgba[(i * 4) + 3];
                alpha[i] = value;
                _isSharp[i] = value == Opaque;
                if (value is 0 or Opaque)
                    continue;
                partial++;
                int x = i % Width, y = i / Width;
                even[i] = Near(x - 1, y, value) && Near(x + 1, y, value) && Near(x, y - 1, value) && Near(x, y + 1, value);
                evenCount += even[i] ? 1 : 0;
                _isSharp[i] = even[i];
            }

            var hasRealTransparency = evenCount * 4 > partial;
            for (var i = 0; i < alpha.Length; i++)
            {
                var value = alpha[i];
                if (value is 0 or Opaque)
                    continue;
                alpha[i] = hasRealTransparency && even[i]
                    ? (byte)Math.Min(Opaque, (int)Math.Round(value / (double)AlphaStep) * AlphaStep)
                    : value >= 128 ? (byte)Opaque : (byte)0;
            }

            if (hasRealTransparency)
                SnapEdges(alpha, even);
            return alpha;

            bool Near(int x, int y, byte value) =>
                x < 0 || y < 0 || x >= Width || y >= Height || Math.Abs(_bitmap.Rgba[(((y * Width) + x) * 4) + 3] - value) <= 24;
        }

        /// <summary>The edge of a translucent shape takes the opacity of one of its sides.</summary>
        private void SnapEdges(byte[] alpha, bool[] even)
        {
            var original = (byte[])alpha.Clone();
            for (var i = 0; i < alpha.Length; i++)
            {
                var value = _bitmap.Rgba[(i * 4) + 3];
                if (even[i] || value is 0 or Opaque)
                    continue;
                int x = i % Width, y = i / Width, best = int.MaxValue;
                for (var ny = Math.Max(0, y - 2); ny <= Math.Min(Height - 1, y + 2); ny++)
                {
                    for (var nx = Math.Max(0, x - 2); nx <= Math.Min(Width - 1, x + 2); nx++)
                    {
                        var n = (ny * Width) + nx;
                        var source = _bitmap.Rgba[(n * 4) + 3];
                        if (!even[n] && source is not (0 or Opaque))
                            continue;
                        var distance = Math.Abs(original[n] - value);
                        if (distance < best)
                        {
                            best = distance;
                            alpha[i] = original[n];
                        }
                    }
                }
            }
        }

        /// <summary>A pixel that mixes the colours at both sides of it is an edge, and its colour is not part of the image.</summary>
        private bool[] FindSolidPixels()
        {
            var solid = new bool[Width * Height];
            Parallel.For(0, Height, y =>
            {
                for (var x = 0; x < Width; x++)
                {
                    solid[(y * Width) + x] = _alpha[(y * Width) + x] > 0 && _isSharp[(y * Width) + x] &&
                        !IsMixed(x, y, 1, 0) && !IsMixed(x, y, 0, 1) && !IsMixed(x, y, 1, 1) && !IsMixed(x, y, 1, -1);
                }
            });
            return solid;
        }

        private bool IsMixed(int x, int y, int dx, int dy)
        {
            if (x - dx < 0 || x + dx >= Width || y - Math.Abs(dy) < 0 || y + Math.Abs(dy) >= Height)
                return false;
            int p = (y * Width) + x, a = ((y - dy) * Width) + x - dx, b = ((y + dy) * Width) + x + dx;
            if (_alpha[a] == 0 || _alpha[b] == 0)
                return false;

            var rgba = _bitmap.Rgba;
            double dot = 0, length = 0;
            for (var c = 0; c < 3; c++)
            {
                double ab = rgba[(b * 4) + c] - rgba[(a * 4) + c];
                dot += (rgba[(p * 4) + c] - rgba[(a * 4) + c]) * ab;
                length += ab * ab;
            }

            if (length < 24 * 24)
                return false;
            var t = dot / length;
            if (t is < 0.04 or > 0.96)
                return false;
            double error = 0;
            for (var c = 0; c < 3; c++)
            {
                var expected = rgba[(a * 4) + c] + (t * (rgba[(b * 4) + c] - rgba[(a * 4) + c]));
                error += (rgba[(p * 4) + c] - expected) * (rgba[(p * 4) + c] - expected);
            }

            return error < 30 * 30;
        }

        private int[] Assign(bool[] solid)
        {
            var nearest = new int[Width * Height];
            Parallel.For(0, nearest.Length, i => nearest[i] = _alpha[i] == 0 ? Transparent : Palette.Nearest(_palette, _bitmap.Rgba, i * 4));
            var groups = new int[nearest.Length];
            Parallel.For(0, Height, y =>
            {
                for (var x = 0; x < Width; x++)
                {
                    var i = (y * Width) + x;
                    groups[i] = nearest[i] < 0 ? Transparent : ((solid[i] ? nearest[i] : NearestAround(x, y, nearest, solid)) * (Opaque + 1)) + _alpha[i];
                }
            });
            return groups;
        }

        /// <summary>Gives an edge pixel one of the colours that it separates, and not a third one.</summary>
        private int NearestAround(int x, int y, int[] nearest, bool[] solid)
        {
            var i = (y * Width) + x;
            var best = double.MaxValue;
            var result = nearest[i];
            for (var ny = Math.Max(0, y - 2); ny <= Math.Min(Height - 1, y + 2); ny++)
            {
                for (var nx = Math.Max(0, x - 2); nx <= Math.Min(Width - 1, x + 2); nx++)
                {
                    var n = (ny * Width) + nx;
                    if (!solid[n])
                        continue;
                    var distance = Palette.Distance(_palette[nearest[n]], _bitmap.Rgba, i * 4);
                    if (distance < best)
                    {
                        best = distance;
                        result = nearest[n];
                    }
                }
            }

            return result;
        }

        private bool RemoveSpecks(int minimum)
        {
            var seen = new bool[_groups.Length];
            var stack = new Stack<int>();
            var pixels = new List<int>();
            var around = new Dictionary<int, int>();
            var changed = false;
            for (var start = 0; start < _groups.Length; start++)
            {
                if (seen[start])
                    continue;
                var group = _groups[start];
                pixels.Clear();
                around.Clear();
                seen[start] = true;
                stack.Push(start);
                while (stack.TryPop(out var i))
                {
                    if (pixels.Count <= minimum)
                        pixels.Add(i);
                    int x = i % Width, y = i / Width;
                    Visit(x - 1, y);
                    Visit(x + 1, y);
                    Visit(x, y - 1);
                    Visit(x, y + 1);
                }

                if (pixels.Count > minimum || pixels.Count == 0 || around.Count == 0 || minimum <= 1)
                    continue;
                var target = around.MaxBy(static a => a.Value).Key;
                foreach (var i in pixels)
                    _groups[i] = target;
                changed = true;

                void Visit(int x, int y)
                {
                    if (x < 0 || y < 0 || x >= Width || y >= Height)
                        return;
                    var n = (y * Width) + x;
                    if (_groups[n] != group)
                    {
                        if (pixels.Count <= minimum)
                            around[_groups[n]] = around.GetValueOrDefault(_groups[n]) + 1;
                    }
                    else if (!seen[n])
                    {
                        seen[n] = true;
                        stack.Push(n);
                    }
                }
            }

            return changed;
        }
    }

    /// <summary>Chooses the colours that represent the image best.</summary>
    internal static class Palette
    {
        private const int MergeDistance = 12;

        public static List<(byte R, byte G, byte B)> Create(byte[] rgba, byte[] alpha, bool[] solid, int maximum)
        {
            var visible = alpha.Count(static a => a > 0);
            var useSolid = solid.Count(static s => s) * 10L > visible;
            var bins = new Dictionary<int, Bin>();
            for (var i = 0; i < alpha.Length; i++)
            {
                if (alpha[i] == 0 || (useSolid && !solid[i]))
                    continue;
                int r = rgba[i * 4], g = rgba[(i * 4) + 1], b = rgba[(i * 4) + 2];
                var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
                if (!bins.TryGetValue(key, out var bin))
                    bins[key] = bin = new Bin();
                bin.Add(r, g, b, 1);
            }

            if (bins.Count == 0)
                return [(0, 0, 0)];

            var centres = Split([.. bins.Values], maximum);
            for (var pass = 0; pass < 6; pass++)
                centres = Refine(bins.Values, centres);
            return Merge(centres);
        }

        public static int Nearest(List<(byte R, byte G, byte B)> palette, byte[] rgba, int offset)
        {
            var best = double.MaxValue;
            var result = 0;
            for (var i = 0; i < palette.Count; i++)
            {
                var distance = Distance(palette[i], rgba, offset);
                if (distance < best)
                {
                    best = distance;
                    result = i;
                }
            }

            return result;
        }

        public static double Distance((byte R, byte G, byte B) colour, byte[] rgba, int offset) =>
            Distance(colour.R - rgba[offset], colour.G - rgba[offset + 1], colour.B - rgba[offset + 2]);

        /// <summary>The eye notices changes of green more than changes of red, and those more than changes of blue.</summary>
        private static double Distance(double r, double g, double b) => (r * r * 0.9) + (g * g * 1.5) + (b * b * 0.6);

        private static List<Bin> Split(List<Bin> bins, int maximum)
        {
            var boxes = new List<List<Bin>> { bins };
            while (boxes.Count < maximum)
            {
                var (box, axis, spread) = boxes.Select(static b => (Box: b, Spread: Spread(b))).Select(static b => (b.Box, b.Spread.Axis, b.Spread.Error)).MaxBy(static b => b.Error);
                if (spread <= 0 || box.Count < 2)
                    break;
                var total = Sum(box);
                var mean = total[axis] / total.Count;
                var low = box.Where(b => b[axis] / b.Count <= mean).ToList();
                var high = box.Where(b => b[axis] / b.Count > mean).ToList();
                if (low.Count == 0 || high.Count == 0)
                    break;
                boxes.Remove(box);
                boxes.Add(low);
                boxes.Add(high);
            }

            return [.. boxes.Select(Sum)];
        }

        private static (int Axis, double Error) Spread(List<Bin> box)
        {
            var total = Sum(box);
            var best = (Axis: 0, Error: 0.0);
            for (var axis = 0; axis < 3; axis++)
            {
                var mean = total[axis] / total.Count;
                var error = box.Sum(b => b.Count * Math.Pow((b[axis] / b.Count) - mean, 2)) * (axis == 1 ? 1.5 : axis == 0 ? 0.9 : 0.6);
                if (error > best.Error)
                    best = (axis, error);
            }

            return best;
        }

        private static List<Bin> Refine(IEnumerable<Bin> bins, List<Bin> centres)
        {
            var next = centres.Select(static _ => new Bin()).ToArray();
            foreach (var bin in bins)
            {
                var closest = Enumerable.Range(0, centres.Count).MinBy(i => Distance(bin, centres[i]));
                next[closest].Add(bin);
            }

            return [.. next.Where(static b => b.Count > 0)];
        }

        private static List<(byte R, byte G, byte B)> Merge(List<Bin> centres)
        {
            var result = new List<Bin>();
            foreach (var centre in centres.OrderByDescending(static c => c.Count))
            {
                // A few pixels that almost have another colour are the rest of a soft edge. The colour with more pixels stays exact.
                if (!result.Exists(r => Distance(r, centre) < (centre.Count * 200 < r.Count ? MergeDistance * MergeDistance * 6 : MergeDistance * MergeDistance)))
                    result.Add(centre);
            }

            return [.. result.Select(static b => (Round(b[0] / b.Count), Round(b[1] / b.Count), Round(b[2] / b.Count)))];

            static byte Round(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);
        }

        private static double Distance(Bin a, Bin b) =>
            Distance((a[0] / a.Count) - (b[0] / b.Count), (a[1] / a.Count) - (b[1] / b.Count), (a[2] / a.Count) - (b[2] / b.Count));

        private static Bin Sum(List<Bin> bins)
        {
            var total = new Bin();
            foreach (var bin in bins)
                total.Add(bin);
            return total;
        }

        private sealed class Bin
        {
            private readonly double[] _sums = new double[3];

            public double Count { get; private set; }

            public double this[int axis] => _sums[axis];

            public void Add(double r, double g, double b, double count)
            {
                _sums[0] += r;
                _sums[1] += g;
                _sums[2] += b;
                Count += count;
            }

            public void Add(Bin other) => Add(other[0], other[1], other[2], other.Count);
        }
    }

    /// <summary>Follows the borders between groups along the corners of the pixels.</summary>
    internal static class OutlineTracer
    {
        private static readonly (int X, int Y)[] Steps = [(1, 0), (0, 1), (-1, 0), (0, -1)];

        public static List<Outline> Trace(ColourMap map)
        {
            var paths = new List<Border>();
            var seen = new HashSet<(int X, int Y, bool Horizontal)>();
            for (var pass = 0; pass < 2; pass++)
            {
                for (var y = 0; y <= map.Height; y++)
                {
                    for (var x = 0; x <= map.Width; x++)
                    {
                        var degree = Degree(map, x, y);
                        if (pass == 0 ? degree < 3 : degree != 2)
                            continue;
                        for (var direction = 0; direction < 4; direction++)
                        {
                            if (HasEdge(map, x, y, direction) && !seen.Contains(Key(x, y, direction)))
                                paths.Add(Follow(map, seen, x, y, direction));
                        }
                    }
                }
            }

            var outlines = new Outline[paths.Count];
            var small = Math.Min(map.Width, map.Height) <= 48;
            Parallel.For(0, paths.Count, i => outlines[i] = CurveFitter.Fit(paths[i], small));
            return [.. outlines];
        }

        /// <summary>Joins the borders of each group in closed loops, with the group always at the left.</summary>
        public static Dictionary<int, List<List<Outline>>> Join(List<Outline> outlines)
        {
            var result = new Dictionary<int, List<List<Outline>>>();
            var sides = outlines.Concat(outlines.Select(static o => o.Reversed())).Where(static o => o.Left != Transparent).GroupBy(static o => o.Left);
            foreach (var side in sides)
            {
                var loops = new List<List<Outline>>();
                var pending = side.GroupBy(static o => o.Start).ToDictionary(static g => g.Key, static g => new Stack<Outline>(g));
                foreach (var start in pending.Keys.ToList())
                {
                    while (pending[start].TryPop(out var outline))
                    {
                        var loop = new List<Outline> { outline };
                        while (outline.End != start)
                        {
                            outline = pending[outline.End].Pop();
                            loop.Add(outline);
                        }

                        loops.Add(loop);
                    }
                }

                result[side.Key] = loops;
            }

            return result;
        }

        private static Border Follow(ColourMap map, HashSet<(int X, int Y, bool Horizontal)> seen, int x, int y, int direction)
        {
            var (left, right) = Sides(map, x, y, direction);
            var points = new List<(int X, int Y)> { (x, y) };
            var middles = new List<PointD>();
            var firstNode = Node(map, x, y);
            var start = (x, y);
            while (true)
            {
                seen.Add(Key(x, y, direction));
                middles.Add(Middle(map, x, y, direction));
                x += Steps[direction].X;
                y += Steps[direction].Y;
                points.Add((x, y));
                if ((x, y) == start || Degree(map, x, y) != 2)
                    return new Border(points, middles, firstNode, Node(map, x, y), left, right);
                var back = (direction + 2) % 4;
                direction = Enumerable.Range(0, 4).First(d => d != back && HasEdge(map, x, y, d));
            }
        }

        /// <summary>Where the border crosses the middle of a step.</summary>
        private static PointD Middle(ColourMap map, int x, int y, int direction)
        {
            var (leftPixel, rightPixel) = Pixels(x, y, direction);
            var (left, right) = Sides(map, x, y, direction);
            var step = Steps[direction];
            var shift = Math.Clamp(map.BorderShift(leftPixel, rightPixel, left, right), -1, 1) * -1;
            return new PointD(x + (step.X / 2.0) + (step.Y * shift), y + (step.Y / 2.0) - (step.X * shift));
        }

        /// <summary>The point where several borders meet, the same for all of them.</summary>
        private static PointD Node(ColourMap map, int x, int y)
        {
            double sumX = 0, sumY = 0;
            var count = 0;
            for (var direction = 0; direction < 4; direction++)
            {
                if (!HasEdge(map, x, y, direction))
                    continue;
                var middle = Middle(map, x, y, direction);
                sumX += middle.X - x - (Steps[direction].X / 2.0);
                sumY += middle.Y - y - (Steps[direction].Y / 2.0);
                count++;
            }

            return new PointD(x + (sumX / count), y + (sumY / count));
        }

        private static (int X, int Y, bool Horizontal) Key(int x, int y, int direction) => direction switch
        {
            0 => (x, y, true),
            1 => (x, y, false),
            2 => (x - 1, y, true),
            _ => (x, y - 1, false)
        };

        private static int Degree(ColourMap map, int x, int y)
        {
            int a = map[x - 1, y - 1], b = map[x, y - 1], c = map[x, y], d = map[x - 1, y];
            return (a != b ? 1 : 0) + (b != c ? 1 : 0) + (c != d ? 1 : 0) + (d != a ? 1 : 0);
        }

        private static bool HasEdge(ColourMap map, int x, int y, int direction)
        {
            var (left, right) = Sides(map, x, y, direction);
            return left != right;
        }

        private static (int Left, int Right) Sides(ColourMap map, int x, int y, int direction)
        {
            var (left, right) = Pixels(x, y, direction);
            return (map[left.X, left.Y], map[right.X, right.Y]);
        }

        private static ((int X, int Y) Left, (int X, int Y) Right) Pixels(int x, int y, int direction) => direction switch
        {
            0 => ((x, y - 1), (x, y)),
            1 => ((x, y), (x - 1, y)),
            2 => ((x - 1, y), (x - 1, y - 1)),
            _ => ((x - 1, y - 1), (x, y - 1))
        };
    }
}