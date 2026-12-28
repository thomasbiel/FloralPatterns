using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class MaskComponentsTests
{
    [Test]
    public void SplitsDisconnectedRunsAndJoinsBridgesAndDiagonalNeighbors()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("components.png");
        TestImages.WriteMask(path, "##....##", ".######.", "........", "..#.....", "...#....");
        var mask = ImageMask.Load(path, 127, false);

        var components = MaskComponents.Find(mask.Rectangles);

        Assert.That(components, Has.Count.EqualTo(2));
        Assert.That(components.Select(component => component.Sum(rect => (rect.Right - rect.Left) * (rect.Bottom - rect.Top))),
            Is.EquivalentTo(new[] { 10, 2 }));
    }

    [Test]
    public void AutomaticLayoutClipsANestedIslandSeparatelyFromTheSurroundingRing()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("nested.png");
        TestImages.Write(path, 48, 48, (x, y) =>
        {
            var inRingBounds = x is >= 4 and < 44 && y is >= 4 and < 44;
            var inHole = x is >= 10 and < 38 && y is >= 10 and < 38;
            var inIsland = x is >= 20 and < 28 && y is >= 20 and < 28;
            return (inRingBounds && !inHole) || inIsland ? SKColors.Black : SKColors.White;
        });
        var mask = ImageMask.Load(path, 127, false);

        var scene = PatternLayout.CreateScene(mask, 6, automatic: true, new Random(23));

        Assert.That(scene.Layers, Has.Count.EqualTo(2));
        var ring = scene.Layers.Single(layer => layer.Mask.Width == 40);
        var island = scene.Layers.Single(layer => layer.Mask.Width == 8);
        using (Assert.EnterMultipleScope())
        {
            Assert.That((ring.X, ring.Y), Is.EqualTo((4, 4)));
            Assert.That((island.X, island.Y), Is.EqualTo((20, 20)));
            Assert.That(ring.Mask.Contains(new Point(20, 20)), Is.False);
            Assert.That(ring.Pattern.Motifs, Is.Not.Empty);
            Assert.That(island.Pattern.Motifs, Is.Not.Empty);
            Assert.That(scene.Layers.Sum(layer => layer.Pattern.Motifs.Count), Is.EqualTo(6));
        }
    }

    [Test]
    public void AutomaticLayoutRendersAnIsolatedPixelAsADot()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("isolated-pixel.png");
        var output = directory.PathFor("pattern.png");
        TestImages.WriteMask(path, "###..", "###..", ".....", "....#");
        var mask = ImageMask.Load(path, 127, false);
        var random = new Random(23);
        var scene = PatternLayout.CreateScene(mask, 1, automatic: true, random);

        Assert.That(scene.Dots, Is.EqualTo(new[] { new PixelRect(4, 3, 5, 4) }));

        PatternExporter.Save(output, PatternFileFormat.Png, mask, scene, MotifStyle.Fan, random);

        using var image = SKBitmap.Decode(output) ?? throw new InvalidDataException("Could not decode the exported PNG.");
        Assert.That(image.GetPixel(4, 3), Is.Not.EqualTo(SKColors.White));
        Assert.That(image.GetPixel(4, 2), Is.EqualTo(SKColors.White));
    }
}
