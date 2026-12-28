namespace FloralPatterns;

internal static class MaskComponents
{
    public static IReadOnlyCollection<List<PixelRect>> Find(IReadOnlyList<PixelRect> rectangles)
    {
        var indices = Enumerable.Range(0, rectangles.Count);
        var starts = indices.OrderBy(index => rectangles[index].Top).ThenBy(index => rectangles[index].Left).ToArray();
        var ends = indices.OrderBy(index => rectangles[index].Bottom).ThenBy(index => rectangles[index].Left).ToArray();
        var parents = new int[rectangles.Count];
        Array.Fill(parents, -1);

        // Runs in one scanline are disjoint. Only rectangles at adjacent scanlines can connect.
        // Including equal horizontal boundaries joins foreground pixels that touch diagonally.
        var startIndex = 0;
        var endIndex = 0;
        while (startIndex < starts.Length && endIndex < ends.Length)
        {
            var upper = rectangles[ends[endIndex]];
            var lower = rectangles[starts[startIndex]];
            if (upper.Bottom < lower.Top || (upper.Bottom == lower.Top && upper.Right < lower.Left))
            {
                endIndex++;
                continue;
            }

            if (lower.Top < upper.Bottom || (upper.Bottom == lower.Top && lower.Right < upper.Left))
            {
                startIndex++;
                continue;
            }

            Join(parents, ends[endIndex], starts[startIndex]);
            if (upper.Right <= lower.Right)
            {
                endIndex++;
            }
            if (lower.Right <= upper.Right)
            {
                startIndex++;
            }
        }

        var components = new Dictionary<int, List<PixelRect>>();
        foreach (var index in starts)
        {
            var root = FindRoot(parents, index);
            if (!components.TryGetValue(root, out var component))
            {
                component = [];
                components.Add(root, component);
            }

            component.Add(rectangles[index]);
        }

        return components.Values;
    }

    private static int FindRoot(int[] parents, int index)
    {
        while (parents[index] >= 0)
        {
            var parent = parents[index];
            if (parents[parent] >= 0)
            {
                parents[index] = parents[parent];
            }

            index = parent;
        }

        return index;
    }

    private static void Join(int[] parents, int first, int second)
    {
        var a = FindRoot(parents, first);
        var b = FindRoot(parents, second);
        if (a == b)
        {
            return;
        }

        if (parents[a] > parents[b])
        {
            (a, b) = (b, a);
        }

        parents[a] += parents[b];
        parents[b] = a;
    }
}
