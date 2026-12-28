namespace FloralPatterns;

internal abstract record Motif(Point[] Cell, Point Center)
{
    internal sealed record Flower(Point[] Cell, Point Center, Point? Anchor = null) : Motif(Cell, Center);

    internal sealed record Bud(Point[] Cell, Point Center, Point Anchor) : Motif(Cell, Center);

    internal sealed record Leaf(Point[] Cell, Point Center, Point Anchor, Point Tip) : Motif(Cell, Center);

    internal sealed record FallenPetal(Point[] Cell, Point Center, Point Tip) : Motif(Cell, Center);
}
