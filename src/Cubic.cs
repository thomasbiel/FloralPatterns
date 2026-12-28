namespace FloralPatterns;

internal readonly record struct Cubic(Point Start, Point Control1, Point Control2, Point End)
{
    public static Cubic Line(Point a, Point b)
    {
        return new Cubic(a, Point.Lerp(a, b, 1.0 / 3), Point.Lerp(a, b, 2.0 / 3), b);
    }

    public Point At(double t)
    {
        var remaining = 1 - t;
        return this.Start * (remaining * remaining * remaining)
            + this.Control1 * (3 * remaining * remaining * t)
            + this.Control2 * (3 * remaining * t * t)
            + this.End * (t * t * t);
    }

    public (Cubic Left, Cubic Right) Split()
    {
        var a = Point.Lerp(this.Start, this.Control1, 0.5);
        var b = Point.Lerp(this.Control1, this.Control2, 0.5);
        var c = Point.Lerp(this.Control2, this.End, 0.5);
        var left = Point.Lerp(a, b, 0.5);
        var right = Point.Lerp(b, c, 0.5);
        var middle = Point.Lerp(left, right, 0.5);
        return (new Cubic(this.Start, a, left, middle), new Cubic(middle, right, c, this.End));
    }

    public Cubic Reversed() => new(this.End, this.Control2, this.Control1, this.Start);
}
