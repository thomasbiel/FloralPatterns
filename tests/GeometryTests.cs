using NUnit.Framework;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class GeometryTests
{
    [Test]
    public void PointOperationsPreserveLengthsAndDirections()
    {
        var point = new Point(3, 4);
        var north = new Point(0, 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(point + north, Is.EqualTo(new Point(3, 5)));
            Assert.That(point - north, Is.EqualTo(new Point(3, 3)));
            Assert.That(point * 2 / 2, Is.EqualTo(point));
            Assert.That(point.LengthSquared, Is.EqualTo(25));
            Assert.That(point.Unit.Length, Is.EqualTo(1).Within(1e-12));
            Assert.That(default(Point).Unit, Is.EqualTo(default(Point)));
            Assert.That(point.Dot(point.Normal), Is.Zero);
            Assert.That(point.Cross(north), Is.EqualTo(3));
            Assert.That(Point.AtAngle(Math.PI / 2).Angle, Is.EqualTo(north.Angle).Within(1e-12));
            Assert.That(Point.Lerp(point, north, 0.5), Is.EqualTo(new Point(1.5, 2.5)));
        }
    }

    [Test]
    public void CubicEvaluatesAndReversesASequenceOfControlPoints()
    {
        var curve = new Cubic(new Point(0, 0), new Point(0, 4), new Point(4, 4), new Point(4, 0));
        var reversed = curve.Reversed();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(curve.At(0), Is.EqualTo(curve.Start));
            Assert.That(curve.At(0.5), Is.EqualTo(new Point(2, 3)));
            Assert.That(curve.At(1), Is.EqualTo(curve.End));
            Assert.That(reversed.At(0.75), Is.EqualTo(curve.At(0.25)));
            Assert.That(reversed.Reversed(), Is.EqualTo(curve));
            Assert.That(Cubic.Line(curve.Start, curve.End).At(0.5), Is.EqualTo(new Point(2, 0)));
        }
    }

    [Test]
    public void VoronoiCellsDivideTheBoundsAtTheBisector()
    {
        var bounds = Geometry.Rectangle(0, 0, 10, 10);
        var sites = new[] { new Point(2, 5), new Point(8, 5) };
        var left = Geometry.VoronoiCell(sites, 0, bounds);
        var right = Geometry.VoronoiCell(sites, 1, bounds);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(left, Is.EquivalentTo(Geometry.Rectangle(0, 0, 5, 10)));
            Assert.That(right, Is.EquivalentTo(Geometry.Rectangle(5, 0, 10, 10)));
            Assert.That(Geometry.MeasurePolygon(left, default), Is.EqualTo((50d, new Point(2.5, 5))));
            Assert.That(Geometry.MeasurePolygon(right, default), Is.EqualTo((50d, new Point(7.5, 5))));
            Assert.That(Geometry.VoronoiCell([sites[0]], 0, bounds), Is.EqualTo(bounds));
        }
    }

    [Test]
    public void RectangleIntersectionCanReuseItsBuffers()
    {
        var square = Geometry.Rectangle(0, 0, 5, 5);
        var intersections = new List<Point>();
        var vertices = new List<Point>();
        var buffer = new List<Point>();

        Geometry.CollectIntersection(square, new PixelRect(2, -1, 8, 3), intersections, vertices, buffer);
        Geometry.CollectIntersection(square, new PixelRect(7, 7, 8, 8), intersections, vertices, buffer);

        Assert.That(intersections, Is.EquivalentTo(Geometry.Rectangle(2, 0, 5, 3)));
    }

    [Test]
    public void HullDropsDuplicateInteriorAndCollinearPoints()
    {
        var hull = Geometry.ConvexHull(
            [new(4, 2), new(0, 0), new(3, 1), new(2, 0), new(4, 0), new(0, 2), new(0, 0)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hull, Is.EquivalentTo(Geometry.Rectangle(0, 0, 4, 2)));
            Assert.That(Geometry.IsConvex(hull), Is.True);
            Assert.That(Geometry.ConvexHull([new(0, 0), new(1, 1), new(2, 2)]), Is.Empty);
            Assert.That(Geometry.ConvexHull([new(0, 0)]), Is.Empty);
        }
    }

    [Test]
    public void PolygonOperationsHandleConcavityBoundariesAndDegenerateInputs()
    {
        Point[] concave = [new(0, 0), new(4, 0), new(2, 1), new(4, 4), new(0, 4)];
        Point[] triangle = [new(0, 0), new(6, 0), new(0, 3)];
        var fallback = new Point(7, 8);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Geometry.IsConvex(concave), Is.False);
            Assert.That(Geometry.IsConvex([]), Is.False);
            Assert.That(Geometry.ConvexPolygonContains(triangle, new Point(2, 2)), Is.True);
            Assert.That(Geometry.ConvexPolygonContains(triangle, new Point(4, 2)), Is.False);
            Assert.That(Geometry.ConvexPolygonContains([], fallback), Is.False);
            Assert.That(Geometry.MeasurePolygon(triangle, fallback), Is.EqualTo((9d, new Point(2, 1))));
            Assert.That(Geometry.MeasurePolygon([new(0, 0), new(1, 1), new(2, 2)], fallback), Is.EqualTo((0d, fallback)));
            Assert.That(Geometry.MeasurePolygon([], fallback), Is.EqualTo((0d, fallback)));
        }
    }

    [Test]
    public void RaysDistancesAndTurnsMatchAnAxisAlignedRectangle()
    {
        var bounds = Geometry.Rectangle(0, 0, 10, 6);
        var origin = new Point(3, 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Geometry.RayLength(bounds, origin, new Point(1, 0)), Is.EqualTo(7));
            Assert.That(Geometry.RayLength(bounds, origin, new Point(0, -1)), Is.EqualTo(2));
            Assert.That(Geometry.RayLength(bounds, origin, default), Is.Zero);
            Assert.That(Geometry.DistanceToLine(new Point(1, 1), new Point(3, 1), origin), Is.EqualTo(1));
            Assert.That(Geometry.DistanceToLine(default, default, new Point(3, 4)), Is.EqualTo(5));
            Assert.That(Geometry.TurnAngle(default, new Point(1, 0), new Point(1, 1)), Is.EqualTo(Math.PI / 2));
        }
    }
}
