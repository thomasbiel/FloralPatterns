using SkiaSharp;
using SurfaceColors = FloralPatterns.PatternPalette.SurfaceColors;

namespace FloralPatterns;

internal sealed class PatternRenderer(
    SKCanvas canvas, ImageMask mask, MotifStyle style, double lineWidth, Random random, PatternPalette palette)
{
    private const double BlossomRadiusFraction = 0.74;

    public static void Draw(
        SKCanvas canvas, ImageMask mask, PatternScene scene, MotifStyle style, Random random, bool rasterize = false)
    {
        using var white = new SKPaint { Color = SKColors.White };
        canvas.DrawRect(SKRect.Create(mask.Width, mask.Height), white);

        var palette = new PatternPalette();
        foreach (var layer in scene.Layers)
        {
            var cellScale = Math.Sqrt((double)layer.Mask.PixelCount / Math.Max(1, layer.Pattern.Motifs.Count));
            var width = Math.Clamp(cellScale * 0.045, 0.35, 10);
            canvas.Save();
            try
            {
                canvas.Translate(layer.X, layer.Y);
                if (rasterize)
                {
                    // The fitted paths are inside the mask. Only raster antialias coverage can reach adjacent pixels.
                    using var pixelMask = RectanglePath(layer.Mask.Rectangles);
                    canvas.ClipPath(pixelMask, antialias: false);
                }

                new PatternRenderer(canvas, layer.Mask, style, width, random, palette).DrawPattern(layer.Pattern);
            }
            finally
            {
                canvas.Restore();
            }
        }

        if (scene.Dots.Count > 0)
        {
            using var dots = RectanglePath(scene.Dots);
            using var paint = new SKPaint { Color = PatternPalette.Stem };
            canvas.DrawPath(dots, paint);
        }
    }

    private void DrawPattern(Pattern pattern)
    {
        this.DrawStems(pattern.Vines, lineWidth * 2.45);

        foreach (var motif in pattern.Motifs)
        {
            this.DrawMotif(motif);
        }
    }

    private void DrawStems(IReadOnlyList<Cubic[]> vines, double width)
    {
        var fitted = new VineFitter(mask, width).Fit(vines);
        if (fitted.Count == 0 && vines.Count > 0 && width > 0.48)
        {
            width = 0.48;
            fitted = new VineFitter(mask, width).Fit(vines);
        }

        this.DrawVines(fitted, PatternPalette.FoliageOutline, width);
        this.DrawVines(fitted, PatternPalette.Stem, width * (1.12 / 2.45));
    }

    private static SKPath RectanglePath(IReadOnlyList<PixelRect> rectangles)
    {
        var path = new SKPath();
        foreach (var rectangle in rectangles)
        {
            path.AddRect(new SKRect(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom));
        }

        return path;
    }

    private void DrawVines(IReadOnlyList<Cubic[]> vines, SKColor color, double width)
    {
        foreach (var vine in vines)
        {
            this.DrawCurve(vine, fill: null, color, width);
        }
    }

    private void DrawMotif(Motif motif)
    {
        switch (motif)
        {
            case Motif.Leaf leaf:
                this.DrawLeaf(leaf);
                break;
            case Motif.Bud bud:
                this.DrawBud(bud);
                break;
            case Motif.Flower flower:
                this.DrawFlower(flower);
                break;
            case Motif.FallenPetal petal:
                this.DrawFallenPetal(petal.Cell, petal.Center, petal.Tip, palette.NextLoosePetal());
                break;
        }
    }

    private void DrawLeaf(Motif.Leaf leaf)
    {
        var colors = palette.NextLeaf();
        var start = leaf.Anchor;
        var end = Point.Lerp(leaf.Center, leaf.Tip, style == MotifStyle.Fan ? 0.58 : 0.73);
        var axis = end - start;
        var normal = axis.Unit.Normal;
        var middle = Point.Lerp(start, end, 0.56);
        if (!Geometry.ConvexPolygonContains(leaf.Cell, middle))
        {
            middle = leaf.Center;
        }

        var available = Math.Min(
            Geometry.RayLength(leaf.Cell, middle, normal),
            Geometry.RayLength(leaf.Cell, middle, normal * -1));

        var width = Math.Min(axis.Length * 0.26, available * 0.8);
        var outline = Math.Min(lineWidth, width * 0.34);
        if (outline < Geometry.Epsilon)
        {
            this.DrawFallenPetal(leaf.Cell, leaf.Center, end, colors);
            return;
        }

        var shoulder = Point.Lerp(start, end, 0.35);
        var nearTip = Point.Lerp(start, end, 0.78);
        var side = normal * width;
        var left = new Cubic(start, shoulder + side * 0.88, nearTip + side * 1.44, end);
        var right = new Cubic(start, shoulder - side * 1.34, nearTip - side * 0.92, end);
        IReadOnlyList<Cubic> shape = style == MotifStyle.Layered
            ? CreateLobedOutline(left, right, side)
            : [left, right.Reversed()];
        var veinEnd = Point.Lerp(start, end, 0.91);
        var vein = new Cubic(start, shoulder + side * 0.14, nearTip - side * 0.18, veinEnd);
        var veins = CreateLeafVeins(vein, left, right, axis, outline);
        var scale = this.FitLeaf(leaf, shape, veins, outline);
        if (scale <= Geometry.Epsilon)
        {
            this.DrawFallenPetal(leaf.Cell, leaf.Center, end, colors);
            return;
        }

        var insetStart = Point.Lerp(leaf.Center, start, scale);
        if ((insetStart - start).Length > 0.35)
        {
            this.DrawStems([[Cubic.Line(start, insetStart)]], Math.Min(lineWidth * 1.3, outline));
        }

        canvas.Save();
        try
        {
            canvas.Scale((float)scale, (float)scale, (float)leaf.Center.X, (float)leaf.Center.Y);
            this.DrawShadedCurve(shape, start, end, colors, outline);
            for (var i = 0; i < veins.Count; i++)
            {
                this.DrawCurve([veins[i]], null, PatternPalette.Vein, outline * (i == 0 ? 0.72 : 0.54));
            }
        }
        finally
        {
            canvas.Restore();
        }
    }

    private static IReadOnlyList<Cubic> CreateLobedOutline(Cubic left, Cubic right, Point side)
    {
        var outline = new List<Cubic>();
        AddLobes(outline, left, side);
        AddLobes(outline, right.Reversed(), side * -1);
        return outline;
    }

    private static IReadOnlyList<Cubic> CreateLeafVeins(Cubic vein, Cubic leftEdge, Cubic rightEdge, Point axis, double outline)
    {
        if (axis.Length < 4 * outline)
        {
            return [];
        }

        var veins = new List<Cubic> { vein };
        if (axis.Length < 10 * outline)
        {
            return veins;
        }

        for (var i = 0; i < 5; i++)
        {
            var t = 0.28 + i * 0.104;
            var edge = (i % 2 == 0 ? leftEdge : rightEdge).At(t + 0.17);
            var root = vein.At(t);
            var endOfVein = Point.Lerp(root, edge, 0.73);
            veins.Add(new Cubic(root, Point.Lerp(root, endOfVein, 0.32) + axis * 0.045, endOfVein, endOfVein));
        }

        return veins;
    }

    private double FitLeaf(Motif.Leaf leaf, IReadOnlyList<Cubic> outline, IReadOnlyList<Cubic> veins, double strokeWidth)
    {
        var controls = new List<Point> { leaf.Center };
        foreach (var curve in outline.Concat(veins))
        {
            // Subdivision tightens the hull while still enclosing the full filled outline and every vein.
            var (left, right) = curve.Split();
            controls.AddRange([left.Start, left.Control1, left.Control2, left.End, right.Control1, right.Control2, right.End]);
        }

        var hull = Geometry.ConvexHull(controls);
        if (this.LeafFits(hull, leaf.Cell, strokeWidth))
        {
            return 1;
        }

        var low = 0.0;
        var high = 1.0;
        var scaled = new Point[hull.Length];
        for (var i = 0; i < 9; i++)
        {
            var scale = (low + high) * 0.5;
            for (var j = 0; j < hull.Length; j++)
            {
                scaled[j] = Point.Lerp(leaf.Center, hull[j], scale);
            }

            if (this.LeafFits(scaled, leaf.Cell, strokeWidth * scale))
            {
                low = scale;
            }
            else
            {
                high = scale;
            }
        }

        return low;
    }

    private bool LeafFits(Point[] hull, Point[] cell, double strokeWidth)
    {
        var strokeRadius = strokeWidth / 2;
        return mask.ContainsFootprint(hull, strokeRadius + VineFitter.EdgeMargin)
            && hull.All(point => Geometry.ConvexPolygonClearance(cell, point) >= strokeRadius);
    }

    private static void AddLobes(List<Cubic> outline, Cubic curve, Point outward)
    {
        const int count = 4;
        for (var i = 0; i < count; i++)
        {
            var a = curve.At((double)i / count);
            var b = curve.At((double)(i + 1) / count);
            var bulge = outward * (0.32 * Math.Sin(Math.PI * (i + 0.5) / count));
            outline.Add(new Cubic(a, Point.Lerp(a, b, 0.25) + bulge, Point.Lerp(a, b, 0.75) + bulge, b));
        }
    }

    private void DrawFlower(Motif.Flower flower)
    {
        var fanAnchor = style == MotifStyle.Fan ? flower.Anchor : null;
        var fan = fanAnchor.HasValue;
        var axis = flower.Anchor is { } anchor ? flower.Center - anchor : Point.AtAngle(random.NextDouble() * Math.Tau);
        var center = flower.Center;
        var radius = this.BlossomRadius(flower.Cell, center);
        if (fanAnchor is { } attachment)
        {
            var fanCenter = Point.Lerp(attachment, center, 0.53);
            var fanRadius = this.BlossomRadius(flower.Cell, fanCenter);
            if (fanRadius > 0 && fanRadius >= radius * 0.9)
            {
                center = fanCenter;
                radius = fanRadius;
            }
        }

        var petalCount = fan ? 7 : style == MotifStyle.Rosette ? 10 : 9;
        var sweep = fan ? Math.PI * 0.88 : Math.Tau;
        var startAngle = axis.Angle - sweep / 2;
        var rays = FindPetalRays(flower.Cell, center, startAngle, sweep, petalCount);
        var meanLength = Math.Min(radius, rays.Average(ray => ray.Length));
        if (meanLength <= Geometry.Epsilon)
        {
            return;
        }

        random.Shuffle(rays);
        var colors = palette.NextFlower();
        var shade = colors.Shaded();
        var outline = Math.Min(lineWidth, meanLength * 0.18);
        for (var i = 0; i < rays.Length; i++)
        {
            var (direction, boundary) = rays[i];
            var length = Math.Min(radius, Math.Min(boundary * 0.89, boundary * 0.57 + meanLength * 0.33))
                * (0.91 + random.NextDouble() * 0.09);
            var width = length * (style == MotifStyle.Layered ? 0.29 : 0.22);
            if (length <= Geometry.Epsilon)
            {
                continue;
            }

            this.DrawPetal(
                center,
                center + direction * length,
                direction.Normal * width,
                i % 3 == 0 ? shade : colors,
                outline);
        }

        if (style == MotifStyle.Layered)
        {
            this.DrawInnerPetals(flower.Cell, center, startAngle, meanLength, shade, outline);
        }

        this.DrawFlowerCenter(center, meanLength * (fan ? 0.13 : 0.19), outline);
    }

    private static (Point Direction, double Length)[] FindPetalRays(
        Point[] cell, Point center, double startAngle, double sweep, int petalCount)
    {
        var rays = new (Point Direction, double Length)[petalCount];
        for (var i = 0; i < rays.Length; i++)
        {
            var angle = startAngle + (i + 0.5) * sweep / petalCount;
            var longest = -1.0;
            for (var probe = -1; probe <= 1; probe++)
            {
                var direction = Point.AtAngle(angle + sweep * 0.21 * probe / petalCount);
                var length = Geometry.RayLength(cell, center, direction);
                if (length > longest)
                {
                    longest = length;
                    rays[i] = (direction, length);
                }
            }
        }

        return rays;
    }

    private void DrawInnerPetals(
        Point[] cell, Point center, double startAngle, double meanLength, SurfaceColors colors, double outline)
    {
        const int innerPetalCount = 6;
        for (var i = 0; i < innerPetalCount; i++)
        {
            var direction = Point.AtAngle(startAngle + i * Math.Tau / innerPetalCount);
            var length = Math.Min(meanLength * 0.46, Geometry.RayLength(cell, center, direction) * 0.55);
            this.DrawPetal(center, center + direction * length, direction.Normal * length * 0.24, colors, outline);
        }
    }

    private void DrawFlowerCenter(Point center, double radius, double outline)
    {
        this.DrawPollenCircle(center, radius, PatternPalette.Pollen, outline * 0.78);
        if (radius <= 0.8)
        {
            return;
        }

        const int dotCount = 5;
        for (var i = 0; i < dotCount; i++)
        {
            var offset = Point.AtAngle(i * Math.Tau / dotCount) * radius * 0.53;
            this.DrawPollenCircle(center + offset, radius * 0.12, PatternPalette.PollenDot, 0);
        }
    }

    private void DrawBud(Motif.Bud bud)
    {
        var anchor = bud.Anchor;
        var center = bud.Center;
        var direction = (center - anchor).Unit;
        var size = Math.Min(this.BlossomRadius(bud.Cell, center), (center - anchor).Length * 0.56);
        if (size <= Geometry.Epsilon)
        {
            return;
        }

        var start = center - direction * size * 0.63;
        var outline = Math.Min(lineWidth, size * 0.28);
        var colors = palette.NextBud();
        if (style == MotifStyle.Rosette)
        {
            for (var i = -1; i <= 1; i++)
            {
                var ray = Point.AtAngle(direction.Angle + i * 0.45);
                this.DrawPetal(start, center + ray * size * 0.88, ray.Normal * size * 0.31, colors, outline);
            }
        }
        else
        {
            this.DrawPetal(start, center + direction * size, direction.Normal * size * 0.82, colors, outline);
        }

        var calyx = direction.Normal * size * 0.41;
        var basePoint = center - direction * (size * 0.95);
        var front = center + direction * size * (style == MotifStyle.Layered ? 0.52 : 0.1);
        this.DrawPetal(basePoint, front, calyx, palette.NextLeaf(), outline);
    }

    private void DrawFallenPetal(Point[] cell, Point center, Point tip, SurfaceColors colors)
    {
        var direction = (tip - center).Unit;
        if (direction == default)
        {
            direction = new Point(1, 0);
        }

        var radius = this.BlossomRadius(cell, center);
        var width = radius * 0.56;
        var outline = Math.Min(lineWidth, width * 0.48);
        if (outline <= Geometry.Epsilon)
        {
            return;
        }

        this.DrawPetal(
            center - direction * (radius * 0.68),
            center + direction * (radius * 0.86),
            direction.Normal * width,
            colors,
            outline);
    }

    private double BlossomRadius(Point[] cell, Point center)
    {
        var cellClearance = Geometry.ConvexPolygonClearance(cell, center);
        return mask.ForegroundClearance(center, cellClearance) * BlossomRadiusFraction;
    }

    private void DrawPetal(Point start, Point tip, Point side, SurfaceColors colors, double width)
    {
        var outer = Point.Lerp(start, tip, 0.9);
        var upper = outer + side * 0.32;
        var lower = outer - side * 0.32;
        this.DrawShadedCurve(
            [
                new Cubic(start, Point.Lerp(start, tip, 0.31) + side * 1.15, tip + side * 0.93, upper),
                new Cubic(upper, tip + side * 0.13, tip - side * 0.13, lower),
                new Cubic(lower, tip - side * 0.93, Point.Lerp(start, tip, 0.31) - side * 1.15, start)
            ],
            start, tip, colors, width);
    }

    private void DrawPollenCircle(Point center, double radius, SKColor fill, double width)
    {
        using var path = new SKPath();
        path.AddCircle((float)center.X, (float)center.Y, (float)radius);
        this.Paint(path, fill, PatternPalette.PollenOutline, width);
    }

    private void DrawShadedCurve(
        IReadOnlyList<Cubic> curves, Point start, Point tip, SurfaceColors colors, double width)
    {
        using var shader = SKShader.CreateLinearGradient(
            ToSkia(start), ToSkia(tip), [colors.Base, colors.Tip], null, SKShaderTileMode.Clamp);
        this.DrawCurve(curves, colors.Tip, colors.Outline, width, closed: true, shader);
    }

    private void DrawCurve(
        IReadOnlyList<Cubic> curves, SKColor? fill, SKColor stroke, double width, bool closed = false, SKShader? shader = null)
    {
        using var path = new SKPath();
        path.MoveTo(ToSkia(curves[0].Start));
        foreach (var curve in curves)
        {
            path.CubicTo(ToSkia(curve.Control1), ToSkia(curve.Control2), ToSkia(curve.End));
        }

        if (closed)
        {
            path.Close();
        }

        this.Paint(path, fill, stroke, width, shader);
    }

    private void Paint(SKPath path, SKColor? fill, SKColor stroke, double width, SKShader? shader = null)
    {
        using var paint = new SKPaint();
        paint.IsAntialias = true;

        if (fill is { } color)
        {
            paint.Color = color;
            paint.Shader = shader;
            canvas.DrawPath(path, paint);
        }

        if (width > Geometry.Epsilon)
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.Shader = null;
            paint.Color = stroke;
            paint.StrokeWidth = (float)width;
            paint.StrokeJoin = SKStrokeJoin.Round;
            paint.StrokeCap = SKStrokeCap.Round;
            canvas.DrawPath(path, paint);
        }
    }

    private static SKPoint ToSkia(Point point) => new((float)point.X, (float)point.Y);
}
