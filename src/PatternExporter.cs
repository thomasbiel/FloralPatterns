using SkiaSharp;

namespace FloralPatterns;

internal static class PatternExporter
{
    public static void Save(
        string outputPath,
        PatternFileFormat format,
        ImageMask mask,
        PatternScene scene,
        MotifStyle style,
        Random random)
    {
        var directory = Path.GetDirectoryName(outputPath) ?? ".";
        var temporaryPath = Path.Combine(directory, $".floral-{Guid.NewGuid():N}.tmp");
        var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (stream)
            {
                WritePattern(stream, format, mask, scene, style, random);
            }

            File.Move(temporaryPath, outputPath, overwrite: true);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    private static void WritePattern(
        Stream output,
        PatternFileFormat format,
        ImageMask mask,
        PatternScene scene,
        MotifStyle style,
        Random random)
    {
        if (format == PatternFileFormat.Svg)
        {
            using var canvas = SKSvgCanvas.Create(SKRect.Create(mask.Width, mask.Height), output);
            PatternRenderer.Draw(canvas, mask, scene, style, random);
            return;
        }

        using var surface = SKSurface.Create(new SKImageInfo(mask.Width, mask.Height))
            ?? throw new IOException("Could not create the PNG drawing surface.");
        PatternRenderer.Draw(surface.Canvas, mask, scene, style, random, rasterize: true);

        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new IOException("Could not encode the PNG output.");
        png.SaveTo(output);
    }
}
