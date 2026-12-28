using SkiaSharp;

namespace FloralPatterns;

internal sealed class PatternPalette
{
    public static readonly SKColor FoliageOutline = new(37, 68, 43);
    public static readonly SKColor Stem = new(119, 153, 85);
    public static readonly SKColor Vein = new(61, 104, 57);
    public static readonly SKColor Pollen = new(236, 174, 62);
    public static readonly SKColor PollenOutline = new(130, 79, 35);
    public static readonly SKColor PollenDot = new(164, 100, 39);

    private static readonly SurfaceColors[] Foliage =
    [
        new(new(83, 125, 64), new(159, 182, 104), FoliageOutline),
        new(new(61, 112, 73), new(138, 170, 114), FoliageOutline),
        new(new(105, 132, 66), new(183, 190, 115), FoliageOutline),
        new(new(74, 117, 70), new(146, 177, 115), FoliageOutline)
    ];

    private static readonly SurfaceColors[] Blossoms =
    [
        new(new(172, 49, 67), new(242, 120, 115), new(111, 40, 54)),
        new(new(202, 130, 33), new(255, 215, 106), new(140, 91, 39)),
        new(new(60, 94, 170), new(127, 163, 232), new(49, 69, 120)),
        new(new(190, 85, 49), new(248, 168, 104), new(135, 71, 41)),
        new(new(116, 67, 144), new(184, 137, 208), new(82, 50, 105)),
        new(new(181, 71, 112), new(247, 158, 187), new(119, 56, 83))
    ];

    private int leafIndex;
    private int flowerIndex;
    private int budIndex = 4;
    private int loosePetalIndex = 3;

    // Color cycles across the whole scene without consuming the random stream for geometry.
    public SurfaceColors NextLeaf() => Next(Foliage, ref this.leafIndex);

    public SurfaceColors NextFlower() => Next(Blossoms, ref this.flowerIndex);

    public SurfaceColors NextBud() => Next(Blossoms, ref this.budIndex);

    public SurfaceColors NextLoosePetal() => Next(Blossoms, ref this.loosePetalIndex);

    private static SurfaceColors Next(SurfaceColors[] colors, ref int index)
    {
        var color = colors[index];
        index = (index + 1) % colors.Length;
        return color;
    }

    internal readonly record struct SurfaceColors(SKColor Base, SKColor Tip, SKColor Outline)
    {
        public SurfaceColors Shaded()
        {
            const double shade = 0.38;
            return this with
            {
                Tip = new SKColor(
                    Blend(this.Tip.Red, this.Base.Red, shade),
                    Blend(this.Tip.Green, this.Base.Green, shade),
                    Blend(this.Tip.Blue, this.Base.Blue, shade))
            };
        }

        private static byte Blend(byte a, byte b, double fraction) => (byte)Math.Round(a + (b - a) * fraction);
    }
}
