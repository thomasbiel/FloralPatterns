namespace FloralPatterns;

internal sealed record PatternScene(IReadOnlyList<PatternLayer> Layers, IReadOnlyList<PixelRect> Dots)
{
    public static PatternScene Single(ImageMask mask, Pattern pattern) => new([new PatternLayer(mask, pattern)], []);
}
