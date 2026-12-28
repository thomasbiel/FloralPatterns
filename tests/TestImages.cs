using SkiaSharp;

namespace FloralPatterns.Tests;

internal static class TestImages
{
    public static void Write(
        string path,
        int width,
        int height,
        Func<int, int, SKColor> colorAt,
        SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, colorAt(x, y));
            }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, 100)
            ?? throw new InvalidOperationException($"Could not encode the {format} test image.");
        using var output = File.Create(path);
        encoded.SaveTo(output);
    }

    public static void WriteMask(string path, params string[] rows)
    {
        Write(
            path,
            rows[0].Length,
            rows.Length,
            (x, y) => rows[y][x] == '#' ? SKColors.Black : SKColors.White);
    }

    public static bool IsInPatternRegion(int x, int y)
    {
        var inMainShape = x is >= 6 and < 126 && y is >= 8 and < 96;
        var inHole = x is >= 36 and < 88 && y is >= 30 and < 68;
        var inIsland = x is >= 142 and < 182 && y is >= 32 and < 82;
        return (inMainShape && !inHole) || inIsland;
    }

    public static void WritePatternMask(string path)
    {
        Write(
            path,
            192,
            106,
            (x, y) => IsInPatternRegion(x, y) ? SKColors.Black : SKColors.White);
    }
}
