using NUnit.Framework;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class HobbySplineTests
{
    [Test]
    public void ZeroAndOnePointHaveNoSegments()
    {
        Assert.That(HobbySpline.Create([]), Is.Empty);
        Assert.That(HobbySpline.Create([new Point(1, 2)]), Is.Empty);
    }

    [Test]
    public void TwoPointsProduceOneStraightSegment()
    {
        var start = new Point(1, 1);
        var end = new Point(7, 4);

        Assert.That(HobbySpline.Create([start, end]), Is.EqualTo(new[] { Cubic.Line(start, end) }));
    }

    [Test]
    public void ALongerSplinePassesThroughEveryKnotWithContinuousTangents()
    {
        Point[] knots = [new(0, 0), new(6, 0), new(10, 2), new(13, 9), new(12, 14)];
        var curves = HobbySpline.Create(knots);

        Assert.That(curves, Has.Length.EqualTo(knots.Length - 1));
        using (Assert.EnterMultipleScope())
        {
            for (var i = 0; i < curves.Length; i++)
            {
                Assert.That(curves[i].Start, Is.EqualTo(knots[i]));
                Assert.That(curves[i].End, Is.EqualTo(knots[i + 1]));
                Assert.That(double.IsFinite(curves[i].At(0.5).Length), Is.True);
            }

            for (var i = 1; i < curves.Length; i++)
            {
                var incoming = (curves[i - 1].End - curves[i - 1].Control2).Unit;
                var outgoing = (curves[i].Control1 - curves[i].Start).Unit;
                Assert.That(incoming.Cross(outgoing), Is.EqualTo(0).Within(1e-10));
                Assert.That(incoming.Dot(outgoing), Is.EqualTo(1).Within(1e-10));
            }
        }
    }
}
