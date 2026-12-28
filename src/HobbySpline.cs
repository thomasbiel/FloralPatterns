namespace FloralPatterns;

internal static class HobbySpline
{
    public static Cubic[] Create(IReadOnlyList<Point> points)
    {
        var segmentCount = points.Count - 1;
        if (segmentCount < 1)
        {
            return [];
        }

        if (segmentCount == 1)
        {
            return [Cubic.Line(points[0], points[1])];
        }

        var chords = new Point[segmentCount];
        var lengths = new double[segmentCount];
        var turns = new double[segmentCount + 1];
        for (var i = 0; i < segmentCount; i++)
        {
            chords[i] = points[i + 1] - points[i];
            lengths[i] = Math.Max(Geometry.Epsilon, chords[i].Length);
            if (i > 0)
            {
                turns[i] = Math.Atan2(chords[i - 1].Cross(chords[i]), chords[i - 1].Dot(chords[i]));
            }
        }

        var tangents = SolveTangentAngles(lengths, turns);
        var curves = new Cubic[segmentCount];
        for (var i = 0; i < segmentCount; i++)
        {
            var startTurn = tangents[i];
            var endTurn = turns[i + 1] + tangents[i + 1];
            var chordAngle = chords[i].Angle;
            var startHandle = Point.AtAngle(chordAngle + startTurn) * (HandleSize(startTurn, endTurn) * lengths[i]);
            var endHandle = Point.AtAngle(chordAngle + endTurn) * (HandleSize(endTurn, startTurn) * lengths[i]);
            curves[i] = new Cubic(points[i], points[i] + startHandle, points[i + 1] - endHandle, points[i + 1]);
        }

        return curves;
    }

    private static double[] SolveTangentAngles(double[] lengths, double[] turns)
    {
        var last = lengths.Length;
        var upperDiagonal = new double[turns.Length];
        var tangents = new double[turns.Length];

        // Unit curl at both ends supplies the boundary conditions for the tridiagonal system.
        upperDiagonal[0] = 1;
        tangents[0] = -turns[1];
        for (var i = 1; i < last; i++)
        {
            var before = 1 / lengths[i - 1];
            var after = 1 / lengths[i];
            var diagonal = 2 * (before + after) - before * upperDiagonal[i - 1];
            upperDiagonal[i] = after / diagonal;
            tangents[i] = (-2 * turns[i] * before - turns[i + 1] * after - before * tangents[i - 1]) / diagonal;
        }

        tangents[last] = -tangents[last - 1] / (1 - upperDiagonal[last - 1]);
        for (var i = last - 1; i >= 0; i--)
        {
            tangents[i] -= upperDiagonal[i] * tangents[i + 1];
        }

        return tangents;
    }

    private static double HandleSize(double start, double end) => Math.Clamp(2 / (3 + Math.Cos(start) + 2 * Math.Cos(end)), 0.18, 0.55);
}
