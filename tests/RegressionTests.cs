using System.Diagnostics;
using NUnit.Framework;
using SkiaSharp;

namespace FloralPatterns.Tests;

[TestFixture]
[NonParallelizable]
internal sealed class RegressionTests
{
    [Test]
    public void AnOutputThroughADirectoryAliasMustNotReplaceTheInput()
    {
        using var directory = new TestDirectory();
        var realDirectory = directory.PathFor("real");
        var aliasDirectory = directory.PathFor("alias");
        Directory.CreateDirectory(Path.Combine(realDirectory, "nested"));
        CreateDirectoryAlias(aliasDirectory, realDirectory);

        try
        {
            var input = Path.Combine(realDirectory, "nested", "mask.png");
            var output = Path.Combine(aliasDirectory, "nested", "mask.png");
            var distinctOutput = Path.Combine(aliasDirectory, "nested", "pattern.png");
            TestImages.Write(input, 40, 30, (_, _) => SKColors.Black);
            File.WriteAllText(distinctOutput, "Previous output");
            var original = File.ReadAllBytes(input);

            var result = CliInvocation.Run(input, output);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.ExitCode, Is.EqualTo(2));
                Assert.That(result.Error, Does.Contain("must be different files"));
                Assert.That(File.ReadAllBytes(input), Is.EqualTo(original));
            }

            var distinctResult = CliInvocation.Run(input, distinctOutput);
            Assert.That(distinctResult.ExitCode, Is.Zero, distinctResult.Error);
            Assert.That(File.ReadAllBytes(input), Is.EqualTo(original));
        }
        finally
        {
            Directory.Delete(aliasDirectory);
        }
    }

    [Test]
    public void AutomaticDensityShouldFillEveryClearlySeparatedRegion()
    {
        using var directory = new TestDirectory();
        var input = directory.PathFor("islands.png");
        var output = directory.PathFor("pattern.png");
        (int X, int Y)[] islands = [(50, 50), (920, 50), (50, 520), (920, 520)];
        const int islandSize = 20;
        TestImages.Write(input, 1000, 600, (x, y) => islands.Any(island =>
            x >= island.X && x < island.X + islandSize && y >= island.Y && y < island.Y + islandSize)
            ? SKColors.Black : SKColors.White);

        var result = CliInvocation.Run(input, output);

        Assert.That(result.ExitCode, Is.Zero, result.Error);
        using var image = SKBitmap.Decode(output) ?? throw new InvalidDataException("Could not decode the exported PNG.");
        using (Assert.EnterMultipleScope())
        {
            foreach (var (left, top) in islands)
            {
                var hasPattern = false;
                for (var y = top; y < top + islandSize; y++)
                {
                    for (var x = left; x < left + islandSize; x++)
                    {
                        hasPattern |= image.GetPixel(x, y) != SKColors.White;
                    }
                }

                Assert.That(hasPattern, Is.True, $"Foreground component at {left}, {top}");
            }
        }
    }

    [TestCase(1, 120, 60, 12, 14)]
    [TestCase(2, 120, 60, 107, 14)]
    [TestCase(3, 120, 60, 107, 45)]
    [TestCase(4, 120, 60, 12, 45)]
    [TestCase(5, 60, 120, 14, 12)]
    [TestCase(6, 60, 120, 45, 12)]
    [TestCase(7, 60, 120, 45, 107)]
    [TestCase(8, 60, 120, 14, 107)]
    public void JpegMaskCoordinatesFollowExifOrientation(
        int orientation, int width, int height, int expectedX, int expectedY)
    {
        using var directory = new TestDirectory();
        var input = directory.PathFor("oriented.jpg");
        TestImages.Write(input, 120, 60,
            (x, y) => x is >= 8 and < 32 && y is >= 10 and < 45 ? SKColors.Black : SKColors.White,
            SKEncodedImageFormat.Jpeg);

        var jpeg = File.ReadAllBytes(input);
        // EXIF APP1 with a little-endian TIFF header and one Orientation tag.
        byte[] exifOrientation =
        [
            0xff, 0xe1, 0, 0x22, 0x45, 0x78, 0x69, 0x66, 0, 0, 0x49, 0x49, 0x2a, 0, 8, 0, 0, 0,
            1, 0, 0x12, 1, 3, 0, 1, 0, 0, 0, (byte)orientation, 0, 0, 0, 0, 0, 0, 0
        ];
        File.WriteAllBytes(input, [.. jpeg[..2], .. exifOrientation, .. jpeg[2..]]);

        var mask = ImageMask.Load(input, 127, false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That((mask.Width, mask.Height), Is.EqualTo((width, height)));
            Assert.That(mask.PixelCount, Is.EqualTo(24 * 35));
            Assert.That(mask.Contains(new Point(expectedX + 0.5, expectedY + 0.5)), Is.True);
            Assert.That(mask.Contains(new Point(width / 2.0, height / 2.0)), Is.False);
        }
    }

    private static void CreateDirectoryAlias(string alias, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(alias, Path.GetFileName(target));
            return;
        }

        // A Windows junction does not require the privilege needed for symbolic links.
        var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var startInfo = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        startInfo.Environment["FloralPatterns_TestAlias"] = alias;
        startInfo.Environment["FloralPatterns_TestAliasTarget"] = target;
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(
            "$ErrorActionPreference = 'Stop'; New-Item -ItemType Junction -Path $env:FloralPatterns_TestAlias -Target $env:FloralPatterns_TestAliasTarget | Out-Null");
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start PowerShell.");
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.That(process.ExitCode, Is.Zero, error);
    }
}
