using System.Globalization;
using NUnit.Framework;

namespace FloralPatterns.Tests;

[TestFixture]
internal sealed class CommandLineOptionsTests
{
    [Test]
    public void ParsesPathsAndDefaultOptions()
    {
        var options = CommandLineOptions.Parse(["input.png", "output.PNG"]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(options.InputPath, Is.EqualTo(Path.GetFullPath("input.png")));
            Assert.That(options.OutputPath, Is.EqualTo(Path.GetFullPath("output.PNG")));
            Assert.That(options.Format, Is.EqualTo(PatternFileFormat.Png));
            Assert.That(options.WhiteForeground, Is.False);
            Assert.That(options.Threshold, Is.EqualTo(127));
            Assert.That(options.SiteCount, Is.Null);
            Assert.That(options.Style, Is.EqualTo(MotifStyle.Fan));
            Assert.That(options.Seed, Is.EqualTo(24301));
        }
    }

    [TestCase(0, 1, 1, int.MinValue, MotifStyle.Fan)]
    [TestCase(255, 1000, 2, int.MaxValue, MotifStyle.Rosette)]
    [TestCase(73, 100, 3, -42, MotifStyle.Layered)]
    public void ParsesExplicitOptionsAndAcceptsDashPrefixedPathsAfterSeparator(
        int threshold, int count, int preset, int seed, MotifStyle style)
    {
        var options = CommandLineOptions.Parse(
            ["--foreground", "white",
                "--threshold", threshold.ToString(CultureInfo.InvariantCulture),
                "--count", count.ToString(CultureInfo.InvariantCulture),
                "--preset", preset.ToString(CultureInfo.InvariantCulture),
                "--seed", seed.ToString(CultureInfo.InvariantCulture),
                "--", "-input image.png", "-output.SVG"]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(options.InputPath, Is.EqualTo(Path.GetFullPath("-input image.png")));
            Assert.That(options.OutputPath, Is.EqualTo(Path.GetFullPath("-output.SVG")));
            Assert.That(options.Format, Is.EqualTo(PatternFileFormat.Svg));
            Assert.That(options.WhiteForeground, Is.True);
            Assert.That(options.Threshold, Is.EqualTo(threshold));
            Assert.That(options.SiteCount, Is.EqualTo(count));
            Assert.That(options.Style, Is.EqualTo(style));
            Assert.That(options.Seed, Is.EqualTo(seed));
        }
    }

    [TestCase("--something", "1", "Unknown option")]
    [TestCase("--foreground", "gray", "requires `black` or `white`")]
    [TestCase("--threshold", "-1", "requires an integer from 0 to 255")]
    [TestCase("--threshold", "256", "requires an integer from 0 to 255")]
    [TestCase("--count", "0", "requires an integer from 1 to 1000")]
    [TestCase("--count", "1001", "requires an integer from 1 to 1000")]
    [TestCase("--preset", "4", "requires an integer from 1 to 3")]
    [TestCase("--seed", "2147483648", "requires an integer")]
    [TestCase("--seed", "1.5", "requires an integer")]
    public void RejectsInvalidOptionValues(string option, string value, string message)
    {
        Assert.That(() => CommandLineOptions.Parse(["in.png", "out.png", option, value]),
            Throws.ArgumentException.With.Message.Contains(message));
    }

    [Test]
    public void RejectsMissingOptionValue()
    {
        Assert.That(() => CommandLineOptions.Parse(["in.png", "out.png", "--seed"]),
            Throws.ArgumentException.With.Message.Contains("requires a value"));
    }

    [Test]
    public void RejectsDuplicateOptions()
    {
        Assert.That(() => CommandLineOptions.Parse(["in.png", "--seed", "1", "out.png", "--seed", "2"]),
            Throws.ArgumentException.With.Message.Contains("specified more than once"));
    }

    [Test]
    public void AcceptsAnExplicitBlackForeground()
    {
        var options = CommandLineOptions.Parse(["in.png", "out.png", "--foreground", "black"]);

        Assert.That(options.WhiteForeground, Is.False);
    }

    [TestCase("out.jpeg", "must have a .png or .svg extension")]
    [TestCase("out", "must have a .png or .svg extension")]
    [TestCase("in.png", "must be different files")]
    public void RejectsInvalidOutputPaths(string output, string message)
    {
        Assert.That(() => CommandLineOptions.Parse(["in.png", output]),
            Throws.ArgumentException.With.Message.Contains(message));
    }

    [Test]
    public void RequiresExactlyTwoPaths()
    {
        Assert.That(() => CommandLineOptions.Parse(["in.png"]),
            Throws.ArgumentException.With.Message.Contains("An input image and an output path are required."));
        Assert.That(() => CommandLineOptions.Parse(["in.png", "out.png", "extra.png"]),
            Throws.ArgumentException.With.Message.Contains("An input image and an output path are required."));
    }
}
