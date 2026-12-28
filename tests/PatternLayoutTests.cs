using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class PatternLayoutTests
{
    [Test]
    public void RelaxedMeshRetainsItsSitesAndSharedCornerConnections()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("mesh.png");
        TestImages.Write(path, 96, 64, (_, _) => SKColors.Black);
        var mask = ImageMask.Load(path, 127, false);

        var mesh = VoronoiMesh.Create(mask, 24, new Random(23));

        Assert.That(mesh.Cells, Has.Count.EqualTo(24));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(mesh.Cells.Count(cell => cell.IsLarge), Is.EqualTo(2));
            Assert.That(mesh.Cells.Sum(cell => cell.Area), Is.EqualTo((double)mask.PixelCount).Within(1e-6));
            Assert.That(mesh.Corners.Any(corner => corner.IncidentCells.Count >= 3), Is.True);
            foreach (var cell in mesh.Cells)
            {
                Assert.That(cell.Area, Is.Positive);
                Assert.That(Geometry.IsConvex(cell.Polygon), Is.True);
                Assert.That(Geometry.ConvexPolygonContains(cell.Polygon, cell.Site), Is.True);
                Assert.That(mask.Contains(cell.Center), Is.True);
            }

            for (var cornerId = 0; cornerId < mesh.Corners.Count; cornerId++)
            {
                var corner = mesh.Corners[cornerId];
                foreach (var neighbor in corner.Neighbors)
                {
                    Assert.That(mesh.Corners[neighbor].Neighbors, Does.Contain(cornerId));
                }

                foreach (var (cell, vertex) in corner.IncidentCells)
                {
                    Assert.That((cell.Polygon[vertex] - corner.Position).Length, Is.LessThanOrEqualTo(Geometry.JoinTolerance));
                }
            }
        }
    }

    [Test]
    public void LayoutIsRepeatableAndPlacesMotifsAndConnectedVineSegments()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("layout.png");
        TestImages.WritePatternMask(path);
        var mask = ImageMask.Load(path, 127, false);

        var first = PatternLayout.Create(mask, 48, new Random(24301));
        var repeated = PatternLayout.Create(mask, 48, new Random(24301));
        var different = PatternLayout.Create(mask, 48, new Random(42));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.Motifs, Has.Count.EqualTo(48));
            Assert.That(first.Motifs.OfType<Motif.Flower>().Count(), Is.AtLeast(4));
            Assert.That(first.Motifs.OfType<Motif.Leaf>(), Is.Not.Empty);
            Assert.That(first.Vines, Is.Not.Empty);
            Assert.That(first.Motifs.All(motif => mask.Contains(motif.Center)), Is.True);
            Assert.That(first.Motifs.Select(motif => (motif.GetType(), motif.Center)),
                Is.EqualTo(repeated.Motifs.Select(motif => (motif.GetType(), motif.Center))));
            Assert.That(first.Motifs.Select(motif => motif.Center), Is.Not.EqualTo(different.Motifs.Select(motif => motif.Center)));
            Assert.That(first.Vines, Is.EqualTo(repeated.Vines));

            foreach (var vine in first.Vines)
            {
                Assert.That(vine, Is.Not.Empty);
                for (var segment = 1; segment < vine.Length; segment++)
                {
                    Assert.That(vine[segment - 1].End, Is.EqualTo(vine[segment].Start));
                }
            }
        }
    }

    [Test]
    public void OneSiteStillProducesAFlower()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("pixel.png");
        TestImages.WriteMask(path, "#");
        var mask = ImageMask.Load(path, 127, false);

        var pattern = PatternLayout.Create(mask, 1, new Random(1));

        Assert.That(pattern.Motifs.Single(), Is.TypeOf<Motif.Flower>());
    }
}
