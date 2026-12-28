using System.Xml.Linq;
using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
[NonParallelizable]
internal sealed class ProgramTests
{
    [TestCase(null)]
    [TestCase("--help")]
    [TestCase("-h")]
    public void PrintsEnglishHelpAndExitsSuccessfully(string? option)
    {
        var result = option is null ? CliInvocation.Run() : CliInvocation.Run(option);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.ExitCode, Is.Zero);
            Assert.That(result.Output, Does.Contain("Image region to fill"));
            Assert.That(result.Error, Is.Empty);
        }
    }

    [Test]
    public void InvalidArgumentsReturnUsageError()
    {
        var result = CliInvocation.Run("in.png", "out.svg", "--preset", "5");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.ExitCode, Is.EqualTo(2));
            Assert.That(result.Output, Is.Empty);
            Assert.That(result.Error, Does.Contain("requires an integer from 1 to 3"));
            Assert.That(result.Error, Does.Contain("Run with --help for usage."));
        }
    }

    [Test]
    public void MissingInputReturnsIoErrorWithoutCreatingOutput()
    {
        using var directory = new TestDirectory();
        var output = directory.PathFor("out.png");

        var result = CliInvocation.Run(directory.PathFor("missing.png"), output);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.ExitCode, Is.EqualTo(1));
            Assert.That(result.Error, Does.Contain("missing.png"));
            Assert.That(File.Exists(output), Is.False);
        }
    }

    [Test]
    public void EmptyForegroundReturnsAnErrorWithoutCreatingOutput()
    {
        using var directory = new TestDirectory();
        var input = directory.PathFor("white.png");
        var output = directory.PathFor("out.svg");
        TestImages.WriteMask(input, "..", "..");

        var result = CliInvocation.Run(input, output);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.ExitCode, Is.EqualTo(1));
            Assert.That(result.Error, Does.Contain("The selected mask is empty."));
            Assert.That(File.Exists(output), Is.False);
        }
    }

    [TestCase("png")]
    [TestCase("svg")]
    public void DefaultDensityAndASeedProduceRepeatableOutputs(string extension)
    {
        using var directory = new TestDirectory();
        var input = directory.PathFor("mask.png");
        var firstOutput = directory.PathFor($"first.{extension}");
        var secondOutput = directory.PathFor($"second.{extension}");
        TestImages.WritePatternMask(input);

        var first = CliInvocation.Run(input, firstOutput, "--seed", "-29");
        var second = CliInvocation.Run(input, secondOutput, "--seed", "-29");

        Assert.That(first.ExitCode, Is.Zero, first.Error);
        Assert.That(second.ExitCode, Is.Zero, second.Error);
        if (extension == "svg")
        {
            Assert.That(GetSvgPaths(firstOutput), Is.EqualTo(GetSvgPaths(secondOutput)));
        }
        else
        {
            Assert.That(File.ReadAllBytes(firstOutput), Is.EqualTo(File.ReadAllBytes(secondOutput)));
        }
    }

    [Test]
    public void ExplicitCountIsCappedForATinyInvertedMask()
    {
        using var directory = new TestDirectory();
        var input = directory.PathFor("tiny.png");
        var output = directory.PathFor("out.png");
        TestImages.WriteMask(input, ".");

        var result = CliInvocation.Run(input, output, "--foreground", "white", "--count", "1000");

        Assert.That(result.ExitCode, Is.Zero, result.Error);
        using var image = SKBitmap.Decode(output) ?? throw new InvalidDataException("Could not decode the exported PNG.");
        Assert.That((image.Width, image.Height), Is.EqualTo((1, 1)));
        Assert.That(image.GetPixel(0, 0), Is.Not.EqualTo(SKColors.White));
    }

    private static string?[] GetSvgPaths(string file)
    {
        XNamespace svg = "http://www.w3.org/2000/svg";
        return [.. XDocument.Load(file).Descendants(svg + "path").Select(path => (string?)path.Attribute("d"))];
    }
}
