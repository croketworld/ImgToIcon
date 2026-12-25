namespace CroketWorld.ImgToIcon;

/// <summary>A position in the image, in pixels.</summary>
internal readonly record struct PointD(double X, double Y)
{
    public double Length => Math.Sqrt((X * X) + (Y * Y));

    public static PointD operator +(PointD a, PointD b) => new(a.X + b.X, a.Y + b.Y);

    public static PointD operator -(PointD a, PointD b) => new(a.X - b.X, a.Y - b.Y);

    public static PointD operator *(PointD a, double scale) => new(a.X * scale, a.Y * scale);

    public double Dot(PointD other) => (X * other.X) + (Y * other.Y);

    public PointD Unit() => Length is var length && length > 1e-9 ? this * (1 / length) : new PointD(0, 0);

    /// <summary>The distance from this point to the line between two others.</summary>
    public double DistanceTo(PointD a, PointD b)
    {
        var line = b - a;
        if (line.Length < 1e-9)
            return (this - a).Length;
        var t = Math.Clamp((this - a).Dot(line) / line.Dot(line), 0, 1);
        return (this - (a + (line * t))).Length;
    }
}

/// <summary>A straight line or a Bézier curve that starts where the previous one ends.</summary>
internal readonly record struct Segment(PointD Control1, PointD Control2, PointD End, bool IsLine);

/// <summary>The steps between two groups of pixels, and where the real edge is in each one.</summary>
internal sealed record Border(List<(int X, int Y)> Steps, List<PointD> Middles, PointD Start, PointD End, int Left, int Right);

/// <summary>The border between two groups of pixels, with lines and curves.</summary>
internal sealed record Outline(PointD Start, IReadOnlyList<Segment> Segments, int Left, int Right)
{
    public PointD End => Segments[^1].End;

    public Outline Reversed()
    {
        var segments = new List<Segment>(Segments.Count);
        for (var i = Segments.Count - 1; i >= 0; i--)
        {
            var end = i == 0 ? Start : Segments[i - 1].End;
            segments.Add(new Segment(Segments[i].Control2, Segments[i].Control1, end, Segments[i].IsLine));
        }

        return new Outline(End, segments, Right, Left);
    }
}

/// <summary>Turns the steps of a border made of pixels into lines and curves.</summary>
/// <remarks>The curves follow the method of Philip J. Schneider, "An Algorithm for Automatically Fitting Digitized Curves" (1990).</remarks>
internal static class CurveFitter
{
    private const int Reach = 5;

    public static Outline Fit(Border border, bool isSmallImage)
    {
        var steps = border.Steps;
        var middles = border.Middles;
        var isClosed = steps.Count > 2 && steps[0] == steps[^1];
        var isExact = HasSoftEdges(border, isClosed);
        var tolerance = isExact ? 0.2 : 0.6;
        var corners = FindCorners(steps, middles, isClosed, isSmallImage ? 2 : 3, isExact ? 0.3 : 0.6);
        var segments = new List<Segment>();
        if (isClosed && corners.Count == 0)
        {
            var ring = Smooth(middles, isRing: true, isExact ? 1 : 4);
            ring.Add(ring[0]);
            var tangent = (ring[Math.Min(2, ring.Count - 1)] - ring[^Math.Min(3, ring.Count)]).Unit();
            FitCurve(ring, 0, ring.Count - 1, tangent, tangent * -1, tolerance, segments);
            return new Outline(ring[0], segments, border.Left, border.Right);
        }

        PointD start = border.Start, end = border.End;
        if (isClosed)
        {
            // The loop starts at a corner, so the join is not visible.
            var first = corners[0];
            middles = [.. middles.Skip(first), .. middles.Take(first)];
            corners = [.. corners.Select(c => c - first), middles.Count];
            start = end = Corner(middles, 0, steps[first]);
            steps = [.. steps.Skip(first).Take(steps.Count - 1 - first), .. steps.Take(first + 1)];
        }
        else
        {
            corners = [0, .. corners, middles.Count];
        }

        var from = start;
        for (var i = 0; i + 1 < corners.Count; i++)
        {
            var to = i + 2 == corners.Count ? end : Corner(middles, corners[i + 1], steps[corners[i + 1]]);
            FitBetween(middles, corners[i], corners[i + 1], from, to, tolerance, isExact, segments);
            from = to;
        }

        return new Outline(start, segments, border.Left, border.Right);
    }

    /// <summary>In an image with soft edges the pixels of the steps have mixed colours, which say where the edge is.</summary>
    private static bool HasSoftEdges(Border border, bool isClosed)
    {
        int turns = 0, soft = 0;
        for (var i = 1; i < border.Middles.Count; i++)
        {
            if (Direction(border.Steps, i) == Direction(border.Steps, i - 1))
                continue;
            turns++;
            if (IsShifted(i) || IsShifted(i - 1))
                soft++;
        }

        return turns <= (isClosed ? 4 : 1) || soft * 2 > turns;

        bool IsShifted(int i)
        {
            var middle = (ToPoint(border.Steps[i]) + ToPoint(border.Steps[i + 1])) * 0.5;
            return (middle - border.Middles[i]).Length > 0.04;
        }
    }

    /// <summary>The place where the sides of a corner would meet: the pixel itself is often blurred.</summary>
    private static PointD Corner(List<PointD> middles, int index, (int X, int Y) step)
    {
        var count = middles.Count;
        var corner = ToPoint(step);
        if (count < 6)
            return corner;
        PointD a1 = At(index - 4), a2 = At(index - 2), b1 = At(index + 1), b2 = At(index + 3);
        PointD a = a2 - a1, b = b2 - b1;
        var cross = (a.X * b.Y) - (a.Y * b.X);
        if (Math.Abs(cross) < 0.3 * a.Length * b.Length)
            return corner;
        var t = (((b1.X - a1.X) * b.Y) - ((b1.Y - a1.Y) * b.X)) / cross;
        var meeting = a1 + (a * t);
        return (meeting - corner).Length < 1.5 ? meeting : corner;

        PointD At(int i) => middles[((i % count) + count) % count];
    }

    private static void FitBetween(List<PointD> middles, int from, int to, PointD start, PointD end, double tolerance, bool isExact, List<Segment> segments)
    {
        // The steps next to a corner mix both sides of it.
        var inside = middles.GetRange(from, to - from);
        if (isExact && inside.Count > 4)
            inside = inside.GetRange(1, inside.Count - 2);
        List<PointD> points = [start, .. Smooth(inside, isRing: false, isExact ? 1 : 4), end];
        if (start != end && points.TrueForAll(p => p.DistanceTo(start, end) <= Math.Max(0.3, tolerance)))
        {
            segments.Add(new Segment(start, end, end, IsLine: true));
            return;
        }

        var ahead = Math.Min(3, points.Count - 1);
        FitCurve(points, 0, points.Count - 1, (points[ahead] - start).Unit(), (points[^(ahead + 1)] - end).Unit(), tolerance, segments);
    }

    private static PointD ToPoint((int X, int Y) step) => new(step.X, step.Y);

    private static List<PointD> Smooth(List<PointD> points, bool isRing, int passes)
    {
        for (var pass = 0; pass < passes && points.Count > 3; pass++)
        {
            var result = new List<PointD>(points.Count + 1);
            for (var i = 0; i < points.Count; i++)
            {
                if (!isRing && (i == 0 || i == points.Count - 1))
                {
                    result.Add(points[i]);
                    continue;
                }

                var previous = points[(i + points.Count - 1) % points.Count];
                var next = points[(i + 1) % points.Count];
                result.Add((previous + (points[i] * 2) + next) * 0.25);
            }

            points = result;
        }

        return [.. points];
    }

    /// <summary>Finds where the border really turns, and not only goes up a pixel.</summary>
    private static List<int> FindCorners(List<(int X, int Y)> steps, List<PointD> middles, bool isClosed, int minimumRun, double straightness)
    {
        var count = middles.Count;
        var corners = new List<int>();
        var angles = new double[count + 1];
        for (var i = isClosed ? 0 : 1; i < count; i++)
        {
            if (Direction(steps, i) != Direction(steps, (i + count - 1) % count) && Run(i - 1, -1) >= minimumRun && Run(i, 1) >= minimumRun)
                angles[i] = 10;
            else if (isClosed ? count > Reach * 3 : i > Reach && i < count - Reach)
                angles[i] = Turn(i);
        }

        for (var i = 0; i < count; i++)
        {
            if (angles[i] <= 0)
                continue;
            var isHighest = true;
            for (var near = 1; near < Reach && isHighest && angles[i] < 10; near++)
            {
                var before = isClosed ? angles[(i - near + count) % count] : i >= near ? angles[i - near] : 0;
                var after = isClosed ? angles[(i + near) % count] : i + near <= count ? angles[i + near] : 0;
                isHighest = before < angles[i] && after <= angles[i];
            }

            if (isHighest)
                corners.Add(i);
        }

        return corners;

        // The number of steps in the same direction from one, forwards or backwards.
        int Run(int index, int way)
        {
            var length = 0;
            var i = isClosed ? (index + count) % count : index;
            var direction = i >= 0 && i < count ? Direction(steps, i) : default;
            while (length < minimumRun && i >= 0 && i < count && Direction(steps, i) == direction)
            {
                length++;
                i += way;
                if (isClosed)
                    i = (i + count) % count;
            }

            return length;
        }

        // How much the border turns at a point, if it is straight at both sides. Zero when it is a curve.
        double Turn(int index)
        {
            PointD farBefore = At(index - Reach), before = At(index - 2), after = At(index + 1), farAfter = At(index + Reach - 1);
            var angle = Math.Acos(Math.Clamp((before - farBefore).Unit().Dot((farAfter - after).Unit()), -1, 1));
            if (angle < Math.PI / 4)
                return 0;
            for (var i = 3; i < Reach; i++)
            {
                if (At(index - i).DistanceTo(farBefore, before) > straightness || At(index + i - 1).DistanceTo(after, farAfter) > straightness)
                    return 0;
            }

            return angle;
        }

        PointD At(int index) => middles[isClosed ? (index + count) % count : Math.Clamp(index, 0, count - 1)];
    }
    private static (int X, int Y) Direction(List<(int X, int Y)> steps, int i) => (steps[i + 1].X - steps[i].X, steps[i + 1].Y - steps[i].Y);

    private static void FitCurve(List<PointD> points, int first, int last, PointD startTangent, PointD endTangent, double tolerance, List<Segment> segments)
    {
        PointD start = points[first], end = points[last];
        if (last - first < 2)
        {
            segments.Add(new Segment(start, end, end, IsLine: true));
            return;
        }

        var positions = Lengths(points, first, last);
        var worst = first + ((last - first) / 2);
        for (var pass = 0; pass < 5; pass++)
        {
            var curve = BestCurve(points, first, last, positions, startTangent, endTangent);
            var error = LargestError(points, first, last, positions, start, curve, out worst);
            if (error <= tolerance * tolerance)
            {
                segments.Add(curve);
                return;
            }

            if (error > 16)
                break;
            Improve(points, first, positions, start, curve);
        }

        int before = Math.Max(first, worst - 2), after = Math.Min(last, worst + 2);
        var tangent = (points[before] - points[after]).Unit();
        if (tangent.Length < 0.5)
            tangent = (points[worst - 1] - points[worst]).Unit();
        FitCurve(points, first, worst, startTangent, tangent, tolerance, segments);
        FitCurve(points, worst, last, tangent * -1, endTangent, tolerance, segments);
    }

    private static double[] Lengths(List<PointD> points, int first, int last)
    {
        var result = new double[last - first + 1];
        for (var i = 1; i < result.Length; i++)
            result[i] = result[i - 1] + (points[first + i] - points[first + i - 1]).Length;
        for (var i = 1; i < result.Length; i++)
            result[i] /= result[^1];
        return result;
    }

    private static Segment BestCurve(List<PointD> points, int first, int last, double[] positions, PointD startTangent, PointD endTangent)
    {
        PointD start = points[first], end = points[last];
        double c00 = 0, c01 = 0, c11 = 0, x0 = 0, x1 = 0;
        for (var i = 0; i < positions.Length; i++)
        {
            double u = positions[i], v = 1 - u;
            double b0 = v * v * v, b1 = 3 * u * v * v, b2 = 3 * u * u * v, b3 = u * u * u;
            PointD a0 = startTangent * b1, a1 = endTangent * b2;
            c00 += a0.Dot(a0);
            c01 += a0.Dot(a1);
            c11 += a1.Dot(a1);
            var rest = points[first + i] - ((start * (b0 + b1)) + (end * (b2 + b3)));
            x0 += a0.Dot(rest);
            x1 += a1.Dot(rest);
        }

        var determinant = (c00 * c11) - (c01 * c01);
        var length = (end - start).Length;
        double alpha = 0, beta = 0;
        if (Math.Abs(determinant) > 1e-12)
        {
            alpha = ((x0 * c11) - (x1 * c01)) / determinant;
            beta = ((c00 * x1) - (c01 * x0)) / determinant;
        }

        var arc = 0.0;
        for (var i = first + 1; i <= last; i++)
            arc += (points[i] - points[i - 1]).Length;
        if (alpha < 1e-3 * arc || beta < 1e-3 * arc || alpha > arc || beta > arc)
            alpha = beta = Math.Max(length, arc * 0.5) / 3;
        return new Segment(start + (startTangent * alpha), end + (endTangent * beta), end, IsLine: false);
    }

    private static double LargestError(List<PointD> points, int first, int last, double[] positions, PointD start, Segment curve, out int worst)
    {
        var largest = 0.0;
        worst = first + ((last - first) / 2);
        for (var i = first + 1; i < last; i++)
        {
            var difference = At(start, curve, positions[i - first]) - points[i];
            var error = difference.Dot(difference);
            if (error > largest)
            {
                largest = error;
                worst = i;
            }
        }

        return largest;
    }

    /// <summary>Moves each position to the closest part of the curve (one step of Newton's method).</summary>
    private static void Improve(List<PointD> points, int first, double[] positions, PointD start, Segment curve)
    {
        PointD d1 = (curve.Control1 - start) * 3, d2 = (curve.Control2 - curve.Control1) * 3, d3 = (curve.End - curve.Control2) * 3;
        PointD s1 = (d2 - d1) * 2, s2 = (d3 - d2) * 2;
        for (var i = 1; i < positions.Length - 1; i++)
        {
            double u = positions[i], v = 1 - u;
            var difference = At(start, curve, u) - points[first + i];
            var slope = (d1 * (v * v)) + (d2 * (2 * u * v)) + (d3 * (u * u));
            var bend = (s1 * v) + (s2 * u);
            var divisor = slope.Dot(slope) + difference.Dot(bend);
            if (Math.Abs(divisor) > 1e-12)
                positions[i] = Math.Clamp(u - (difference.Dot(slope) / divisor), 0, 1);
        }
    }

    private static PointD At(PointD start, Segment curve, double u)
    {
        var v = 1 - u;
        return (start * (v * v * v)) + (curve.Control1 * (3 * u * v * v)) + (curve.Control2 * (3 * u * u * v)) + (curve.End * (u * u * u));
    }
}
