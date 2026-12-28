using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class ImageMaskTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void ThresholdIncludesTheBoundaryOnlyForDarkPixelsAndIgnoresTransparentPixels(bool whiteForeground)
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("tones.png");
        SKColor[] pixels =
        [
            new(127, 127, 127),
            new(128, 128, 128),
            new(0, 0, 0, 128),
            SKColors.White,
            SKColors.Transparent
        ];
        
        TestImages.Write(path, pixels.Length, 1, (x, _) => pixels[x]);

        var mask = ImageMask.Load(path, threshold: 127, whiteForeground);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mask.Width, Is.EqualTo(pixels.Length));
            Assert.That(mask.Height, Is.EqualTo(1));
            Assert.That(mask.PixelCount, Is.EqualTo(2));
            Assert.That(mask.Contains(new Point(0.5, 0.5)), Is.EqualTo(!whiteForeground));
            Assert.That(mask.Contains(new Point(1.5, 0.5)), Is.EqualTo(whiteForeground));
            Assert.That(mask.Contains(new Point(2.5, 0.5)), Is.EqualTo(!whiteForeground));
            Assert.That(mask.Contains(new Point(3.5, 0.5)), Is.EqualTo(whiteForeground));
            Assert.That(mask.Contains(new Point(4.5, 0.5)), Is.False);
        }
    }

    [Test]
    public void MatchingHorizontalRunsMergeAcrossRows()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("runs.png");
        TestImages.WriteMask(path, "##...#", "##...#", ".#....", ".#....");

        var mask = ImageMask.Load(path, 127, false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mask.PixelCount, Is.EqualTo(8));
            Assert.That(mask.Rectangles, Is.EquivalentTo(new PixelRect[]
            {
                new(0, 0, 2, 2),
                new(5, 0, 6, 2),
                new(1, 2, 2, 4)
            }));
            Assert.That(mask.Contains(new Point(5.5, 1.5)), Is.True);
            Assert.That(mask.Contains(new Point(5.5, 2)), Is.False);
            Assert.That(mask.Contains(new Point(3, 0.5)), Is.False);
            Assert.That(mask.Contains(new Point(-0.1, 0)), Is.False);
            Assert.That(mask.Contains(new Point(6, 0)), Is.False);
            Assert.That(mask.Contains(new Point(1.5, 4)), Is.False);
        }
    }

    [Test]
    public void SamplingIsRepeatableAndStaysInsideForegroundRuns()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("sampling.png");
        TestImages.WriteMask(path, "##..#", ".....", ".#...");
        var mask = ImageMask.Load(path, 127, false);

        var firstRandom = new Random(42);
        var secondRandom = new Random(42);
        var sampled = Enumerable.Range(0, 128).Select(_ => mask.Sample(firstRandom)).ToArray();
        var repeated = Enumerable.Range(0, 128).Select(_ => mask.Sample(secondRandom)).ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sampled, Is.EqualTo(repeated));
            Assert.That(sampled.All(mask.Contains), Is.True);
            Assert.That(sampled.Any(point => point.Y >= 2), Is.True);
            Assert.That(sampled.Any(point => point.X >= 4), Is.True);
        }
    }

    [Test]
    public void BoundaryEdgesAreAllowedAndGapsInterruptEdges()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("edges.png");
        TestImages.WriteMask(path, "##..##", "##..##");
        var mask = ImageMask.Load(path, 127, false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mask.IsInterior(new Point(1, 1)), Is.True);
            Assert.That(mask.IsInterior(new Point(2, 1)), Is.False);
            Assert.That(mask.CoversEdge(new Point(0, 0), new Point(2, 0)), Is.True);
            Assert.That(mask.CoversEdge(new Point(1, 1), new Point(5, 1)), Is.False);
        }
    }

    [Test]
    public void ClippingUsesExactIntersectionForRectangularMasks()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("rectangle.png");
        TestImages.WriteMask(path, ".....", ".###.", ".###.", ".###.", ".....");
        var mask = ImageMask.Load(path, 127, false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                mask.ClipCell(Geometry.Rectangle(0, 0, 3, 3)),
                Is.EquivalentTo(Geometry.Rectangle(1, 1, 3, 3)));
            
            Assert.That(mask.ClipCell(Geometry.Rectangle(5, 5, 9, 9)), Is.Empty);
            Assert.That(mask.ClipCell([new(1, 1), new(2, 2)]), Is.Empty);
        }
    }

    [Test]
    public void ClippingReturnsAConvexHullForConcaveMasks()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("concave.png");
        TestImages.WriteMask(path, "###", "#..", "#..");
        var mask = ImageMask.Load(path, 127, false);

        var hull = mask.ClipCell(Geometry.Rectangle(0, 0, 3, 3));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Geometry.IsConvex(hull), Is.True);
            Assert.That(Geometry.MeasurePolygon(hull, default).Area, Is.EqualTo(7));
            Assert.That(mask.Contains(new Point(1.5, 1.5)), Is.False);
        }
    }

    [TestCase(SKEncodedImageFormat.Jpeg)]
    [TestCase(SKEncodedImageFormat.Webp)]
    public void DecodesSupportedCompressedFormats(SKEncodedImageFormat format)
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("mask.img");
        TestImages.Write(path, 32, 24, (x, _) => x < 16 ? SKColors.Black : SKColors.White, format);

        var mask = ImageMask.Load(path, 127, false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mask.Width, Is.EqualTo(32));
            Assert.That(mask.Height, Is.EqualTo(24));
            Assert.That(mask.PixelCount, Is.EqualTo(16 * 24));
        }
    }

    [Test]
    public void DecodesA24BitBitmap()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("mask.bmp");
        // A 2-by-1 BMP with a 40-byte DIB header and one padded BGR scanline.
        File.WriteAllBytes(path,
        [
            0x42, 0x4D, 62, 0, 0, 0, 0, 0, 0, 0, 54, 0, 0, 0,
            40, 0, 0, 0, 2, 0, 0, 0, 1, 0, 0, 0, 1, 0, 24, 0, 0, 0, 0, 0,
            8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 255, 255, 255, 0, 0
        ]);

        var mask = ImageMask.Load(path, 127, false);

        Assert.That(mask.Rectangles, Is.EqualTo(new[] { new PixelRect(0, 0, 1, 1) }));
    }

    [Test]
    public void ForegroundClearanceUsesThePixelBoundaryOfHoles()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("hole.png");
        TestImages.WriteMask(path, "#####", "#####", "##.##", "#####", "#####");
        var mask = ImageMask.Load(path, 127, false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mask.ForegroundClearance(new Point(1.5, 1.5), 10), Is.EqualTo(Math.Sqrt(0.5)).Within(1e-10));
            Assert.That(mask.ForegroundClearance(new Point(1.5, 2.5), 10), Is.EqualTo(0.5));
            Assert.That(mask.ForegroundClearance(new Point(1.5, 1.5), 0.25), Is.EqualTo(0.25));
            Assert.That(mask.ForegroundClearance(new Point(2.5, 2.5), 10), Is.Zero);
            Assert.That(mask.ForegroundClearance(new Point(0.5, 0), 10), Is.Zero);
        }
    }

    [Test]
    public void RejectsUnreadableImageData()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("unreadable.png");
        File.WriteAllText(path, "not an image");

        Assert.That(() => ImageMask.Load(path, 127, false), Throws.TypeOf<InvalidDataException>());
    }

    [Test]
    public void RejectsAnImageWhosePixelDataEndsPartwayThrough()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("truncated.png");
        TestImages.Write(path, 64, 64, (x, y) => new SKColor((byte)(x * 4), (byte)(y * 4), (byte)(x ^ y)));
        var png = File.ReadAllBytes(path);
        File.WriteAllBytes(path, png[..(png.Length / 2)]);

        Assert.That(() => ImageMask.Load(path, 127, false), Throws.TypeOf<InvalidDataException>());
    }
}
