using SkiaSharp;

namespace FloralPatterns;

internal sealed class ImageMask
{
    private const int BytesPerPixel = 4;
    private const int LumaScale = 10000;

    private readonly Run[][] rows;
    private readonly SampleRun[] samples;

    private ImageMask(int width, Run[][] rows)
    {
        this.Width = width;
        this.Height = rows.Length;
        this.rows = rows;
        this.Rectangles = MergeRows(rows);

        var sampleRuns = new List<SampleRun>();
        var pixelCount = 0L;
        for (var y = 0; y < rows.Length; y++)
        {
            foreach (var run in rows[y])
            {
                pixelCount += run.Right - run.Left;
                sampleRuns.Add(new SampleRun(y, run.Right, pixelCount));
            }
        }

        this.samples = [.. sampleRuns];
        this.PixelCount = pixelCount;
    }

    public int Width { get; }

    public int Height { get; }

    public long PixelCount { get; }

    public IReadOnlyList<PixelRect> Rectangles { get; }

    public static ImageMask Load(string file, int threshold, bool whiteForeground)
    {
        using var stream = File.OpenRead(file);
        using var codec = SKCodec.Create(stream) ?? throw new InvalidDataException("Could not read the input image.");

        var info = codec.Info.WithColorType(SKColorType.Rgba8888).WithAlphaType(SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap();
        if ((long)info.Width * info.Height > int.MaxValue / BytesPerPixel || !bitmap.TryAllocPixels(info))
        {
            throw new InvalidDataException("The input image is too large.");
        }

        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            throw new InvalidDataException("Could not fully decode the input image.");
        }

        return BuildMask(bitmap, codec.EncodedOrigin, threshold, whiteForeground);
    }

    public static ImageMask FromComponent(IReadOnlyList<PixelRect> rectangles, PixelRect bounds)
    {
        var runsByRow = new List<Run>?[bounds.Bottom - bounds.Top];
        foreach (var rectangle in rectangles)
        {
            var run = new Run(rectangle.Left - bounds.Left, rectangle.Right - bounds.Left);
            for (var y = rectangle.Top - bounds.Top; y < rectangle.Bottom - bounds.Top; y++)
            {
                (runsByRow[y] ??= []).Add(run);
            }
        }

        var rows = new Run[runsByRow.Length][];
        for (var y = 0; y < rows.Length; y++)
        {
            var runs = runsByRow[y];
            runs?.Sort(static (a, b) => a.Left.CompareTo(b.Left));
            rows[y] = runs is null ? [] : [.. runs];
        }

        return new ImageMask(bounds.Right - bounds.Left, rows);
    }

    private static ImageMask BuildMask(
        SKBitmap bitmap, SKEncodedOrigin origin, int threshold, bool whiteForeground)
    {
        var pixels = bitmap.GetPixelSpan();
        var (width, height, firstPixel, rowStride, columnStride) = GetOrientedScan(
            bitmap.Width, bitmap.Height, bitmap.RowBytes, origin);
        var rows = new Run[height][];
        for (var y = 0; y < height; y++)
        {
            var rowStart = firstPixel + y * rowStride;
            rows[y] = FindForegroundRuns(pixels, width, rowStart, columnStride, threshold, whiteForeground);
        }

        return new ImageMask(width, rows);
    }

    private static (int Width, int Height, int FirstPixel, int RowStride, int ColumnStride) GetOrientedScan(
        int width, int height, int rowBytes, SKEncodedOrigin origin)
    {
        // Walk display rows directly in the decoded bitmap, including transposed EXIF orientations.
        var right = (width - 1) * BytesPerPixel;
        var bottom = (height - 1) * rowBytes;
        return origin switch
        {
            SKEncodedOrigin.TopRight => (width, height, right, rowBytes, -BytesPerPixel),
            SKEncodedOrigin.BottomRight => (width, height, bottom + right, -rowBytes, -BytesPerPixel),
            SKEncodedOrigin.BottomLeft => (width, height, bottom, -rowBytes, BytesPerPixel),
            SKEncodedOrigin.LeftTop => (height, width, 0, BytesPerPixel, rowBytes),
            SKEncodedOrigin.RightTop => (height, width, bottom, BytesPerPixel, -rowBytes),
            SKEncodedOrigin.RightBottom => (height, width, bottom + right, -BytesPerPixel, -rowBytes),
            SKEncodedOrigin.LeftBottom => (height, width, right, -BytesPerPixel, rowBytes),
            _ => (width, height, 0, rowBytes, BytesPerPixel)
        };
    }

    private static Run[] FindForegroundRuns(
        ReadOnlySpan<byte> pixels, int width, int firstPixel, int pixelStride, int threshold, bool whiteForeground)
    {
        var runs = new List<Run>();
        var start = -1;
        for (var x = 0; x < width; x++)
        {
            var pixel = pixels.Slice(firstPixel + x * pixelStride, BytesPerPixel);
            if (IsForeground(pixel, threshold, whiteForeground))
            {
                if (start < 0)
                {
                    start = x;
                }
            }
            else if (start >= 0)
            {
                runs.Add(new Run(start, x));
                start = -1;
            }
        }

        if (start >= 0)
        {
            runs.Add(new Run(start, width));
        }

        return [.. runs];
    }

    private static bool IsForeground(ReadOnlySpan<byte> rgba, int threshold, bool whiteForeground)
    {
        // Integer BT.709 luma coefficients, rounded to the nearest byte.
        var luma = (2126 * rgba[0] + 7152 * rgba[1] + 722 * rgba[2] + LumaScale / 2) / LumaScale;
        return rgba[3] != 0 && (whiteForeground ? luma > threshold : luma <= threshold);
    }

    private static List<PixelRect> MergeRows(Run[][] rows)
    {
        var rectangles = new List<PixelRect>();
        var active = new Dictionary<Run, int>();
        var next = new Dictionary<Run, int>();
        for (var y = 0; y <= rows.Length; y++)
        {
            next.Clear();
            if (y < rows.Length)
            {
                foreach (var run in rows[y])
                {
                    next.Add(run, active.Remove(run, out var start) ? start : y);
                }
            }

            // Runs left in the previous row end at this scanline.
            foreach (var (run, start) in active)
            {
                rectangles.Add(new PixelRect(run.Left, start, run.Right, y));
            }

            (active, next) = (next, active);
        }

        return rectangles;
    }

    public Point Sample(Random random)
    {
        // The cumulative run lengths make every foreground pixel equally likely.
        var offset = random.NextInt64(this.PixelCount);
        var first = 0;
        var last = this.samples.Length - 1;
        while (first < last)
        {
            var middle = first + (last - first) / 2;
            if (this.samples[middle].EndOffset <= offset)
            {
                first = middle + 1;
            }
            else
            {
                last = middle;
            }
        }

        var run = this.samples[first];
        var pixelX = run.Right - (run.EndOffset - offset);
        return new Point(pixelX + random.NextDouble(), run.Y + random.NextDouble());
    }

    public bool Contains(Point point) => this.FindRun(point) is not null;

    public double ForegroundClearance(Point point, double limit)
    {
        if (limit <= 0 || this.FindRun(point) is not { } centerRun)
        {
            return 0;
        }

        var horizontal = Math.Min(point.X - centerRun.Left, centerRun.Right - point.X);
        var radius = Math.Min(limit, Math.Min(horizontal, Math.Min(point.Y, this.Height - point.Y)));
        var nearestSquared = radius * radius;
        var firstRow = (int)Math.Floor(point.Y - radius);
        var lastRow = Math.Min(this.Height - 1, (int)Math.Floor(point.Y + radius));
        for (var y = firstRow; y <= lastRow; y++)
        {
            // In each row, the first background pixel is at the edge of the run under this x.
            var vertical = Math.Max(0, Math.Max(y - point.Y, point.Y - (y + 1)));
            var verticalSquared = vertical * vertical;
            if (verticalSquared >= nearestSquared)
            {
                continue;
            }

            var run = FindRun(this.rows[y], point.X);
            var distance = run is { } foreground ? Math.Min(point.X - foreground.Left, foreground.Right - point.X) : 0;
            nearestSquared = Math.Min(nearestSquared, verticalSquared + distance * distance);
        }

        return Math.Sqrt(nearestSquared);
    }

    public bool ContainsFootprint(IReadOnlyList<Point> hull, double padding)
    {
        if (hull.Count == 0)
        {
            return false;
        }

        var top = hull.Min(point => point.Y) - padding;
        var bottom = hull.Max(point => point.Y) + padding;
        if (top < 0 || bottom > this.Height)
        {
            return false;
        }

        // A padded convex footprint has one horizontal interval per mask row.
        // Widening both axes bounds round stroke joins and caps conservatively.
        for (var y = (int)Math.Floor(top); y < (int)Math.Ceiling(bottom); y++)
        {
            var bandTop = y - padding;
            var bandBottom = y + 1 + padding;
            var left = double.PositiveInfinity;
            var right = double.NegativeInfinity;
            for (var i = 0; i < hull.Count; i++)
            {
                var start = hull[i];
                var end = hull[(i + 1) % hull.Count];
                if (start.Y >= bandTop && start.Y <= bandBottom)
                {
                    left = Math.Min(left, start.X);
                    right = Math.Max(right, start.X);
                }

                IncludeIntersection(start, end, bandTop, ref left, ref right);
                IncludeIntersection(start, end, bandBottom, ref left, ref right);
            }

            if (left > right)
            {
                continue;
            }

            var run = FindRun(this.rows[y], (left + right) * 0.5);
            if (run is not { } foreground || left - padding < foreground.Left || right + padding > foreground.Right)
            {
                return false;
            }
        }

        return true;
    }

    private static void IncludeIntersection(Point start, Point end, double y, ref double left, ref double right)
    {
        if ((start.Y < y) == (end.Y < y))
        {
            return;
        }

        var x = Point.Lerp(start, end, (y - start.Y) / (end.Y - start.Y)).X;
        left = Math.Min(left, x);
        right = Math.Max(right, x);
    }

    private Run? FindRun(Point point)
    {
        return point.X >= 0 && point.X < this.Width && point.Y >= 0 && point.Y < this.Height
            ? FindRun(this.rows[(int)point.Y], point.X)
            : null;
    }

    private static Run? FindRun(Run[] runs, double x)
    {
        var first = 0;
        var last = runs.Length - 1;
        while (first <= last)
        {
            var middle = first + (last - first) / 2;
            var run = runs[middle];
            if (x < run.Left)
            {
                last = middle - 1;
            }
            else if (x >= run.Right)
            {
                first = middle + 1;
            }
            else
            {
                return run;
            }
        }

        return null;
    }

    public bool IsInterior(Point point)
    {
        const double offset = Geometry.JoinTolerance;
        return this.Contains(point + new Point(-offset, -offset)) && this.Contains(point + new Point(offset, -offset))
            && this.Contains(point + new Point(-offset, offset)) && this.Contains(point + new Point(offset, offset));
    }

    public bool CoversEdge(Point start, Point end)
    {
        var edge = end - start;
        var normal = edge.Unit.Normal * Geometry.JoinTolerance;
        var steps = (int)Math.Ceiling(edge.Length * 2);
        for (var i = 0; i < steps; i++)
        {
            var sample = Point.Lerp(start, end, (i + 0.5) / steps);
            if (!this.Contains(sample + normal) && !this.Contains(sample - normal))
            {
                return false;
            }
        }

        return true;
    }

    public Point[] ClipCell(Point[] polygon)
    {
        if (polygon.Length < 3)
        {
            return [];
        }

        var hits = new List<Point>();
        var vertices = new List<Point>();
        var buffer = new List<Point>();
        if (this.Rectangles.Count == 1)
        {
            Geometry.CollectIntersection(polygon, this.Rectangles[0], hits, vertices, buffer);
        }
        else
        {
            var left = polygon.Min(p => p.X);
            var right = polygon.Max(p => p.X);
            var top = Math.Max(0, (int)Math.Floor(polygon.Min(p => p.Y)));
            var bottom = Math.Min(this.Height, (int)Math.Ceiling(polygon.Max(p => p.Y)));
            for (var y = top; y < bottom; y++)
            {
                foreach (var run in this.rows[y])
                {
                    if (run.Left >= right)
                    {
                        break;
                    }

                    if (run.Right > left)
                    {
                        Geometry.CollectIntersection(
                            polygon,
                            new PixelRect(run.Left, y, run.Right, y + 1),
                            hits,
                            vertices,
                            buffer);
                    }
                }
            }
        }

        // The hull guides the layout. The renderer also fits each motif to the original mask.
        return Geometry.ConvexHull(hits);
    }

    private readonly record struct Run(int Left, int Right);

    private readonly record struct SampleRun(int Y, int Right, long EndOffset);
}
