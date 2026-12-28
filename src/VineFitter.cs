namespace FloralPatterns;

internal sealed class VineFitter(ImageMask mask, double strokeWidth)
{
    private const int MaximumSubdivisions = 7;
    internal const double EdgeMargin = 0.5;
    private const int SearchRings = 5;

    private static readonly Point[] SearchDirections =
        [.. Enumerable.Range(0, 16).Select(index => Point.AtAngle(index * Math.Tau / 16))];

    private readonly double padding = strokeWidth / 2 + EdgeMargin;
    private readonly Dictionary<Point, Point?> adjustedKnots = [];

    public List<Cubic[]> Fit(IReadOnlyList<Cubic[]> vines)
    {
        var result = new List<Cubic[]>();
        var run = new List<Cubic>();
        foreach (var vine in vines)
        {
            foreach (var curve in vine)
            {
                this.Append(curve, this.FindKnot(curve.Start), this.FindKnot(curve.End), 0, run, result);
            }

            this.FinishRun(run, result);
        }

        return result;
    }

    private Point? FindKnot(Point original)
    {
        if (!this.adjustedKnots.TryGetValue(original, out var knot))
        {
            knot = this.FindInteriorPoint(original);
            this.adjustedKnots.Add(original, knot);
        }

        return knot;
    }

    private Point? FindInteriorPoint(Point original)
    {
        var requiredClearance = this.padding + 0.07;
        if (mask.ForegroundClearance(original, requiredClearance) >= requiredClearance)
        {
            return original;
        }

        var step = Math.Clamp(this.padding * 0.65, 0.35, 1.8);
        for (var ring = 1; ring <= SearchRings; ring++)
        {
            var bestClearance = requiredClearance;
            Point? best = null;
            foreach (var direction in SearchDirections)
            {
                var candidate = original + direction * (ring * step);
                var clearance = mask.ForegroundClearance(candidate, requiredClearance + step);
                if (clearance >= requiredClearance && (best is null || clearance > bestClearance))
                {
                    best = candidate;
                    bestClearance = clearance;
                }
            }

            if (best is not null)
            {
                return best;
            }
        }

        return null;
    }

    private void Append(
        Cubic original, Point? start, Point? end, int depth, List<Cubic> run, List<Cubic[]> result)
    {
        if (start is { } a && end is { } b)
        {
            var inset = new Cubic(a, original.Control1 + (a - original.Start), original.Control2 + (b - original.End), b);
            if (this.Fits(inset))
            {
                if (run.Count != 0 && run[^1].End != a)
                {
                    this.FinishRun(run, result);
                }

                run.Add(inset);
                return;
            }
        }

        if (depth < MaximumSubdivisions && ControlLength(original) > 0.35)
        {
            var (left, right) = original.Split();
            var join = this.FindKnot(left.End);
            this.Append(left, start, join, depth + 1, run, result);
            this.Append(right, join, end, depth + 1, run, result);
            return;
        }

        this.FinishRun(run, result);
    }

    private bool Fits(Cubic curve)
    {
        var hull = Geometry.ConvexHull([curve.Start, curve.Control1, curve.Control2, curve.End]);
        if (hull.Length == 0)
        {
            var bounds = new[] { curve.Start, curve.Control1, curve.Control2, curve.End };
            hull = Geometry.Rectangle(
                bounds.Min(point => point.X), bounds.Min(point => point.Y),
                bounds.Max(point => point.X), bounds.Max(point => point.Y));
        }

        return mask.ContainsFootprint(hull, this.padding);
    }

    private static double ControlLength(Cubic curve) =>
        (curve.Control1 - curve.Start).Length + (curve.Control2 - curve.Control1).Length +
        (curve.End - curve.Control2).Length;

    private void FinishRun(List<Cubic> run, List<Cubic[]> result)
    {
        if (run.Count == 0)
        {
            return;
        }

        if (run.Sum(ControlLength) >= this.padding - EdgeMargin)
        {
            result.Add([.. run]);
        }

        run.Clear();
    }
}
