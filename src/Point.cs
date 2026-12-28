namespace FloralPatterns;

internal readonly record struct Point(double X, double Y)
{
    public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
    
    public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
    
    public static Point operator *(Point a, double scale) => new(a.X * scale, a.Y * scale);
    
    public static Point operator /(Point a, double scale) => a * (1 / scale);

    public double LengthSquared => this.Dot(this);

    public double Length => Math.Sqrt(this.LengthSquared);

    public double Angle => Math.Atan2(this.Y, this.X);

    public Point Normal => new(-this.Y, this.X);

    public Point Unit
    {
        get
        {
            var length = this.Length;
            return length > Geometry.Epsilon ? this / length : default;
        }
    }

    public double Dot(Point other) => this.X * other.X + this.Y * other.Y;

    public double Cross(Point other) => this.X * other.Y - this.Y * other.X;

    public static Point AtAngle(double angle) => new(Math.Cos(angle), Math.Sin(angle));

    public static Point Lerp(Point a, Point b, double fraction) => a + (b - a) * fraction;
}
