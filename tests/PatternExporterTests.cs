using System.Xml.Linq;
using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class PatternExporterTests
{
    [Test]
    public void PngExportFitsEveryPresetInsideTheMaskIncludingItsHoleAndIsland([Values] MotifStyle style)
    {
        using var directory = new TestDirectory();
        var maskPath = directory.PathFor("mask.png");
        var outputPath = directory.PathFor("pattern.png");
        TestImages.WritePatternMask(maskPath);
        var mask = ImageMask.Load(maskPath, 127, false);
        var random = new Random(24301);
        var pattern = PatternLayout.Create(mask, 48, random);

        PatternExporter.Save(outputPath, PatternFileFormat.Png, mask, PatternScene.Single(mask, pattern), style, random);

        using var image = SKBitmap.Decode(outputPath) ?? throw new InvalidDataException("Could not decode the exported PNG.");
        Assert.That((image.Width, image.Height), Is.EqualTo((mask.Width, mask.Height)));

        var escapedPixels = 0;
        var coloredPixels = 0;
        var islandPixels = 0;
        var transparentPixels = 0;
        var greenPixels = 0;
        var redPixels = 0;
        var yellowPixels = 0;
        var bluePixels = 0;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var pixel = image.GetPixel(x, y);
                if (pixel.Alpha != 255)
                {
                    transparentPixels++;
                }

                if (pixel == SKColors.White)
                {
                    continue;
                }

                coloredPixels++;
                if (!TestImages.IsInPatternRegion(x, y))
                {
                    escapedPixels++;
                }
                if (x >= 142)
                {
                    islandPixels++;
                }

                if (pixel.Green > pixel.Red + 12 && pixel.Green > pixel.Blue + 12)
                {
                    greenPixels++;
                }
                if (pixel.Red > pixel.Green + 24 && Math.Abs(pixel.Green - pixel.Blue) < 24)
                {
                    redPixels++;
                }
                if (pixel.Green > pixel.Blue + 35 && pixel.Red >= pixel.Green && pixel.Red < pixel.Green + 60)
                {
                    yellowPixels++;
                }
                if (pixel.Blue > pixel.Red + 20 && pixel.Blue > pixel.Green + 18)
                {
                    bluePixels++;
                }
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(escapedPixels, Is.Zero, "Marks outside the original pixel mask");
            Assert.That(transparentPixels, Is.Zero, "The output should be opaque");
            Assert.That(coloredPixels, Is.GreaterThan(500));
            Assert.That(islandPixels, Is.GreaterThan(50));
            Assert.That(greenPixels, Is.GreaterThan(50), "Green foliage");
            Assert.That(redPixels, Is.Positive, "Red petals");
            Assert.That(yellowPixels, Is.Positive, "Yellow petals");
            Assert.That(bluePixels, Is.Positive, "Blue petals");
        }
    }

    [Test]
    public void BlossomsFitTheLocalWidthOfANarrowStrip([Values] MotifStyle style)
    {
        using var directory = new TestDirectory();
        var maskPath = directory.PathFor("narrow-stroke.png");
        var outputPath = directory.PathFor("pattern.png");
        TestImages.Write(maskPath, 160, 38, (x, y) => y is >= 14 and < 24 || x is < 8 or > 151
            ? SKColors.Black
            : SKColors.White);
        var mask = ImageMask.Load(maskPath, 127, false);
        var cell = Geometry.Rectangle(0, 0, mask.Width, mask.Height);
        var pattern = new Pattern([], [new Motif.Flower(cell, new Point(80, 19), new Point(62, 19))]);

        PatternExporter.Save(
            outputPath, PatternFileFormat.Png, mask, PatternScene.Single(mask, pattern), style, new Random(23));

        using var image = SKBitmap.Decode(outputPath) ?? throw new InvalidDataException("Could not decode the exported PNG.");
        var left = image.Width;
        var right = -1;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                if (image.GetPixel(x, y) != SKColors.White)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }
        }

        Assert.That(right - left + 1, Is.InRange(2, 10));
    }

    [Test]
    public void SvgContainsFittedVectorPathsWithoutUsingClippingPaths()
    {
        using var directory = new TestDirectory();
        var maskPath = directory.PathFor("mask.png");
        var outputPath = directory.PathFor("pattern.svg");
        TestImages.WritePatternMask(maskPath);
        var mask = ImageMask.Load(maskPath, 127, false);
        var random = new Random(24301);
        var pattern = PatternLayout.Create(mask, 24, random);

        PatternExporter.Save(
            outputPath, PatternFileFormat.Svg, mask, PatternScene.Single(mask, pattern), MotifStyle.Rosette, random);

        var svg = XDocument.Load(outputPath).Root ?? throw new InvalidDataException("The SVG has no root element.");
        XNamespace ns = "http://www.w3.org/2000/svg";
        var gradientColors = svg.Descendants(ns + "stop").Select(stop => stop.Attribute("stop-color")?.Value)
            .Where(color => color is not null).Distinct();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(svg.Name, Is.EqualTo(ns + "svg"));
            Assert.That((int?)svg.Attribute("width"), Is.EqualTo(mask.Width));
            Assert.That((int?)svg.Attribute("height"), Is.EqualTo(mask.Height));
            Assert.That(svg.Descendants(ns + "clipPath"), Is.Empty);
            Assert.That(svg.Descendants(ns + "path").Any(path => (path.Attribute("d")?.Value ?? "").Contains('C')), Is.True);
            Assert.That(svg.Descendants(ns + "image"), Is.Empty);
            Assert.That(svg.Descendants(ns + "linearGradient"), Is.Not.Empty);
            Assert.That(gradientColors.Count(), Is.GreaterThan(6));
        }
    }

    [Test]
    public void IsolatedRegionsWithoutVinesGetAnUnattachedFlowerAndAFallenPetal()
    {
        using var directory = new TestDirectory();
        var maskPath = directory.PathFor("isolated.png");
        var outputPath = directory.PathFor("pattern.png");
        TestImages.Write(maskPath, 80, 60, (x, y) =>
            (x is >= 9 and < 21 && y is >= 8 and < 20) || (x is >= 59 and < 73 && y is >= 33 and < 45)
                ? SKColors.Black : SKColors.White);
        var mask = ImageMask.Load(maskPath, 127, false);
        var random = new Random(23);
        var pattern = PatternLayout.Create(mask, 2, random);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pattern.Vines, Is.Empty);
            Assert.That(pattern.Motifs, Has.Count.EqualTo(2));
            Assert.That(pattern.Motifs.OfType<Motif.Flower>().Single().Anchor, Is.Null);
            Assert.That(pattern.Motifs.OfType<Motif.FallenPetal>().Count(), Is.EqualTo(1));
        }

        PatternExporter.Save(outputPath, PatternFileFormat.Png, mask, PatternScene.Single(mask, pattern), MotifStyle.Fan, random);

        using var image = SKBitmap.Decode(outputPath) ?? throw new InvalidDataException("Could not decode the exported PNG.");
        using (Assert.EnterMultipleScope())
        {
            foreach (var region in mask.Rectangles)
            {
                var colored = Enumerable.Range(region.Top, region.Bottom - region.Top).Any(y =>
                    Enumerable.Range(region.Left, region.Right - region.Left).Any(x => image.GetPixel(x, y) != SKColors.White));
                Assert.That(colored, Is.True, $"Region at {region.Left}, {region.Top}");
            }
        }
    }

    [Test]
    public void SuccessfulExportReplacesThePreviousFileAndRemovesItsTemporaryFile()
    {
        using var directory = new TestDirectory();
        var maskPath = directory.PathFor("mask.png");
        var outputPath = directory.PathFor("pattern.png");
        TestImages.WriteMask(maskPath, "####", "####", "####");
        File.WriteAllText(outputPath, "Previous output");
        var mask = ImageMask.Load(maskPath, 127, false);
        var random = new Random(16);
        var pattern = PatternLayout.Create(mask, 1, random);

        PatternExporter.Save(outputPath, PatternFileFormat.Png, mask, PatternScene.Single(mask, pattern), MotifStyle.Fan, random);

        using var image = SKBitmap.Decode(outputPath);
        Assert.That(image, Is.Not.Null);
        Assert.That(Directory.EnumerateFiles(directory.PathFor(""), ".floral-*.tmp"), Is.Empty);
    }

    [Test]
    public void FailedExportLeavesNoTemporaryFile()
    {
        using var directory = new TestDirectory();
        var outputPath = directory.PathFor("directory.png");
        Directory.CreateDirectory(outputPath);
        var maskPath = directory.PathFor("mask.png");
        TestImages.WriteMask(maskPath, "#");
        var mask = ImageMask.Load(maskPath, 127, false);
        var random = new Random(16);
        var pattern = PatternLayout.Create(mask, 1, random);

        var scene = PatternScene.Single(mask, pattern);
        Assert.That(() => PatternExporter.Save(outputPath, PatternFileFormat.Png, mask, scene, MotifStyle.Fan, random),
            Throws.Exception.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
        Assert.That(Directory.Exists(outputPath), Is.True);
        Assert.That(Directory.EnumerateFiles(directory.PathFor(""), ".floral-*.tmp"), Is.Empty);
    }
}
