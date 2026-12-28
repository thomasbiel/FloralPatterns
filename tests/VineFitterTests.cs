using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class VineFitterTests
{
    [Test]
    public void InsetsAStemThatOriginallyRunsAlongTheMaskEdge()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("strip.png");
        TestImages.Write(path, 96, 32, (x, y) => x is >= 6 and < 90 && y is >= 5 and < 24
            ? SKColors.Black
            : SKColors.White);
        var mask = ImageMask.Load(path, 127, false);
        var vine = Cubic.Line(new Point(8, 5), new Point(87, 5));

        var fitted = new VineFitter(mask, 4).Fit([[vine]]);

        var stem = fitted.Single();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(stem[0].Start.X, Is.LessThan(12));
            Assert.That(stem[^1].End.X, Is.GreaterThan(83));
            Assert.That(stem[0].Start.Y, Is.GreaterThan(7));
            Assert.That(ContainsStroke(mask, stem, 2), Is.True);
        }
    }

    [Test]
    public void AStemCrossingBackgroundProducesSeparateSafeRuns()
    {
        using var directory = new TestDirectory();
        var path = directory.PathFor("gap.png");
        TestImages.Write(path, 96, 32, (x, y) => y is >= 5 and < 25 && (x is >= 5 and < 34 || x is >= 58 and < 90)
            ? SKColors.Black
            : SKColors.White);
        var mask = ImageMask.Load(path, 127, false);
        var vine = Cubic.Line(new Point(12, 15), new Point(83, 15));

        var fitted = new VineFitter(mask, 4).Fit([[vine]]);

        Assert.That(fitted, Has.Count.EqualTo(2));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(fitted[0][^1].End.X, Is.LessThan(34));
            Assert.That(fitted[1][0].Start.X, Is.GreaterThan(58));
            Assert.That(fitted.All(run => ContainsStroke(mask, run, 2)), Is.True);
        }
    }

    private static bool ContainsStroke(ImageMask mask, Cubic[] curves, double radius)
    {
        return curves.All(curve => Enumerable.Range(0, 101).All(sample =>
            mask.ForegroundClearance(curve.At(sample / 100d), radius) >= radius - 1e-8));
    }
}
