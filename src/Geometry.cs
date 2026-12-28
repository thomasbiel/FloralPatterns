namespace FloralPatterns;

internal static class Geometry
{
    public const double Epsilon = 1e-8;
    public const double JoinTolerance = 1e-5;

    public static Point[] Rectangle(double left, double top, double right, double bottom)
    {
        return [new(left, top), new(right, top), new(right, bottom), new(left, bottom)];
    }

    public static Point[] VoronoiCell(IReadOnlyList<Point> sites, int siteIndex, Point[] bounds)
    {
        var site = sites[siteIndex];
        var cell = new List<Point>(bounds);
        var buffer = new List<Point>(8);
        for (var i = 0; i < sites.Count; i++)
        {
            if (i == siteIndex)
            {
                continue;
            }

            // The perpendicular bisector keeps the side closest to this site.
            var normal = sites[i] - site;
            var midpoint = Point.Lerp(site, sites[i], 0.5);
            if (ClipToHalfPlane(cell, buffer, normal, midpoint))
            {
                (cell, buffer) = (buffer, cell);
            }
        }

        return [.. cell];
    }

    public static void CollectIntersection(
        Point[] polygon,
        PixelRect bounds,
        List<Point> intersections,
        List<Point> vertices,
        List<Point> buffer)
    {
        ClipToHalfPlane(polygon, buffer, new Point(-1, 0), new Point(bounds.Left, 0));
        ClipToHalfPlane(buffer, vertices, new Point(1, 0), new Point(bounds.Right, 0));
        ClipToHalfPlane(vertices, buffer, new Point(0, -1), new Point(0, bounds.Top));
        ClipToHalfPlane(buffer, vertices, new Point(0, 1), new Point(0, bounds.Bottom));
        intersections.AddRange(vertices);
    }

    // Keep the side opposite the outward normal and report whether any vertex was removed.
    private static bool ClipToHalfPlane(
        IReadOnlyList<Point> polygon, List<Point> result, Point outwardNormal, Point boundaryPoint)
    {
        result.Clear();
        if (polygon.Count == 0)
        {
            return false;
        }

        var clipped = false;
        var previous = polygon[^1];
        var previousDistance = (previous - boundaryPoint).Dot(outwardNormal);
        for (var i = 0; i < polygon.Count; i++)
        {
            var vertex = polygon[i];
            var distance = (vertex - boundaryPoint).Dot(outwardNormal);
            var isOutside = distance > 0;
            if ((previousDistance > 0) != isOutside)
            {
                var untilBoundary = previousDistance / (previousDistance - distance);
                result.Add(Point.Lerp(previous, vertex, untilBoundary));
            }

            if (isOutside)
            {
                clipped = true;
            }
            else
            {
                result.Add(vertex);
            }

            previous = vertex;
            previousDistance = distance;
        }

        return clipped;
    }

    public static Point[] ConvexHull(List<Point> points)
    {
        if (points.Count < 3)
        {
            return [];
        }

        points.Sort(static (a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        var hull = new List<Point>();
        foreach (var point in points)
        {
            AppendHullPoint(hull, point, 0);
        }

        var lowerCount = hull.Count;
        for (var i = points.Count - 2; i >= 0; i--)
        {
            AppendHullPoint(hull, points[i], lowerCount - 1);
        }

        hull.RemoveAt(hull.Count - 1);
        return hull.Count >= 3 ? [.. hull] : [];
    }

    private static void AppendHullPoint(List<Point> hull, Point point, int chainStart)
    {
        while (hull.Count >= chainStart + 2 && SignedTurn(hull[^2], hull[^1], point) <= Epsilon)
        {
            hull.RemoveAt(hull.Count - 1);
        }

        hull.Add(point);
    }

    private static double SignedTurn(Point a, Point b, Point c) => (b - a).Cross(c - b);

    public static double TurnAngle(Point a, Point b, Point c) => Math.Atan2(SignedTurn(a, b, c), (b - a).Dot(c - b));

    public static bool IsConvex(Point[] polygon)
    {
        for (var i = 0; i < polygon.Length; i++)
        {
            if (SignedTurn(polygon[i], polygon[(i + 1) % polygon.Length], polygon[(i + 2) % polygon.Length]) < -Epsilon)
            {
                return false;
            }
        }

        return polygon.Length >= 3;
    }

    public static bool ConvexPolygonContains(Point[] polygon, Point point)
    {
        for (var i = 0; i < polygon.Length; i++)
        {
            if (SignedTurn(polygon[i], polygon[(i + 1) % polygon.Length], point) < -Epsilon)
            {
                return false;
            }
        }

        return polygon.Length >= 3;
    }

    public static double ConvexPolygonClearance(Point[] polygon, Point point)
    {
        if (polygon.Length < 3)
        {
            return 0;
        }

        var clearance = double.PositiveInfinity;
        for (var i = 0; i < polygon.Length; i++)
        {
            var start = polygon[i];
            var edge = polygon[(i + 1) % polygon.Length] - start;
            var length = edge.Length;
            if (length > Epsilon)
            {
                clearance = Math.Min(clearance, edge.Cross(point - start) / length);
            }
        }

        return double.IsFinite(clearance) ? Math.Max(0, clearance) : 0;
    }

    public static (double Area, Point Center) MeasurePolygon(Point[] polygon, Point fallback)
    {
        if (polygon.Length < 3)
        {
            return (0, fallback);
        }

        var origin = polygon[0];
        var centroidSum = new Point();
        var doubleArea = 0.0;
        for (var i = 1; i < polygon.Length - 1; i++)
        {
            var a = polygon[i] - origin;
            var b = polygon[i + 1] - origin;
            var cross = a.Cross(b);
            doubleArea += cross;
            centroidSum += (a + b) * cross;
        }

        return doubleArea > Epsilon ? (doubleArea / 2, origin + centroidSum / (3 * doubleArea)) : (0, fallback);
    }

    public static double DistanceToLine(Point a, Point b, Point point)
    {
        var edge = b - a;
        var length = edge.Length;
        return length > Epsilon ? Math.Abs(edge.Cross(point - a)) / length : (point - a).Length;
    }

    public static double RayLength(Point[] polygon, Point origin, Point direction)
    {
        var distance = double.PositiveInfinity;
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var edge = polygon[(i + 1) % polygon.Length] - a;
            var approach = edge.Cross(direction);
            if (approach < -Epsilon)
            {
                distance = Math.Min(distance, edge.Cross(a - origin) / approach);
            }
        }

        return double.IsFinite(distance) ? Math.Max(0, distance) : 0;
    }
}
