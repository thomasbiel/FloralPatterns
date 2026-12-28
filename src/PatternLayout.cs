using Cell = FloralPatterns.VoronoiMesh.Cell;
using Edge = FloralPatterns.VoronoiMesh.Edge;

namespace FloralPatterns;

internal sealed class PatternLayout(VoronoiMesh mesh)
{
    private const double MinimumTurn = -Math.PI / 4;
    private const double MaximumTurn = Math.PI / 2;
    private const double PreferredTurn = Math.PI / 12;

    private readonly bool[] visited = new bool[mesh.Corners.Count];
    private readonly Dictionary<Cell, Motif> motifs = [];
    private readonly Dictionary<Edge, Cubic> vineEdges = [];

    public static PatternScene CreateScene(ImageMask mask, int siteCount, bool automatic, Random random)
    {
        if (!automatic || mask.Rectangles.Count <= 1)
        {
            return PatternScene.Single(mask, Create(mask, siteCount, random));
        }

        var components = MaskComponents.Find(mask.Rectangles);
        if (components.Count == 1)
        {
            return PatternScene.Single(mask, Create(mask, siteCount, random));
        }

        var layers = new List<PatternLayer>();
        var dots = new List<PixelRect>();
        var extraSites = Math.Max(0, siteCount - components.Count);
        var assignedExtras = 0L;
        var assignedPixels = 0L;
        foreach (var component in components)
        {
            var bounds = new PixelRect(
                component.Min(rect => rect.Left), component.Min(rect => rect.Top),
                component.Max(rect => rect.Right), component.Max(rect => rect.Bottom));
            if (bounds.Right - bounds.Left == 1 && bounds.Bottom - bounds.Top == 1)
            {
                dots.Add(bounds);
                assignedPixels++;
                assignedExtras = extraSites * assignedPixels / mask.PixelCount;
                continue;
            }

            var regionMask = ImageMask.FromComponent(component, bounds);
            assignedPixels += regionMask.PixelCount;
            var cumulativeExtras = extraSites * assignedPixels / mask.PixelCount;
            var regionSiteCount = (int)Math.Min(regionMask.PixelCount, 1 + cumulativeExtras - assignedExtras);
            assignedExtras = cumulativeExtras;
            layers.Add(new PatternLayer(regionMask, Create(regionMask, regionSiteCount, random), bounds.Left, bounds.Top));
        }

        return new PatternScene(layers, dots);
    }

    public static Pattern Create(ImageMask mask, int count, Random random)
    {
        var mesh = VoronoiMesh.Create(mask, count, random);
        var layout = new PatternLayout(mesh);
        var walks = layout.WalkMesh();
        var vines = layout.CurveVines(walks);
        layout.PlaceRemainingMotifs(random);
        return new Pattern(vines, [.. mesh.Cells.Select(cell => layout.motifs[cell])]);
    }

    private List<VineWalk> WalkMesh()
    {
        var walks = new List<VineWalk>();
        var branchPoints = new Queue<int>();
        foreach (var cell in mesh.Cells)
        {
            if (!cell.IsLarge || this.motifs.ContainsKey(cell))
            {
                continue;
            }

            var start = cell.CornerIds
                .Where(id => id >= 0 && !this.visited[id] && mesh.Corners[id].Neighbors.Count > 0)
                .OrderBy(id => (mesh.Corners[id].Position - cell.Center).LengthSquared)
                .FirstOrDefault(-1);
            if (start >= 0)
            {
                this.AddWalk(walks, branchPoints, start, flower: cell);
            }
        }

        for (var cornerId = 0; cornerId < mesh.Corners.Count; cornerId++)
        {
            while (branchPoints.TryDequeue(out var branch))
            {
                foreach (var neighbor in mesh.Corners[branch].Neighbors)
                {
                    if (!this.visited[neighbor])
                    {
                        this.AddWalk(walks, branchPoints, neighbor, parent: branch);
                    }
                }
            }

            if (!this.visited[cornerId])
            {
                this.AddWalk(walks, branchPoints, cornerId);
            }
        }

        return walks;
    }

    private void AddWalk(List<VineWalk> walks, Queue<int> branchPoints, int start, int? parent = null, Cell? flower = null)
    {
        var corners = new List<int>();
        var points = new List<Point>();
        if (parent is { } branch)
        {
            corners.Add(branch);
            points.Add(mesh.Corners[branch].Position);
        }

        if (flower is not null)
        {
            this.motifs.Add(flower, new Motif.Flower(flower.Polygon, flower.Center, mesh.Corners[start].Position));
            points.Add(flower.Center);
        }

        var endsAtFlower = false;
        var current = start;
        while (current >= 0)
        {
            var position = mesh.Corners[current].Position;
            var incoming = points.Count > 0 ? points[^1] : (Point?)null;
            this.visited[current] = true;
            branchPoints.Enqueue(current);
            corners.Add(current);
            points.Add(position);

            var isFirstBranchCorner = parent.HasValue && current == start;
            if (incoming is { } previous && !isFirstBranchCorner
                && this.FindTerminalCell(current, previous, largeCellsOnly: true) is { } terminal)
            {
                this.motifs.Add(terminal, new Motif.Flower(terminal.Polygon, terminal.Center, position));
                points.Add(terminal.Center);
                endsAtFlower = true;
                break;
            }

            current = this.ChooseNextCorner(current, incoming);
        }

        if (points.Count >= 2)
        {
            walks.Add(new VineWalk(points, corners, flower is not null, endsAtFlower));
        }
    }

    private int ChooseNextCorner(int current, Point? incoming)
    {
        var corner = mesh.Corners[current];
        var bestNeighbor = -1;
        var bestTurnCost = double.PositiveInfinity;
        foreach (var neighbor in corner.Neighbors)
        {
            if (this.visited[neighbor])
            {
                continue;
            }

            var turn = incoming is { } previous
                ? Geometry.TurnAngle(previous, corner.Position, mesh.Corners[neighbor].Position)
                : 0;
            var turnCost = Math.Abs(turn - PreferredTurn);
            if (turn > MinimumTurn && turn < MaximumTurn && turnCost < bestTurnCost)
            {
                bestNeighbor = neighbor;
                bestTurnCost = turnCost;
            }
        }

        return bestNeighbor;
    }

    private List<Cubic[]> CurveVines(IReadOnlyList<VineWalk> walks)
    {
        var degree = new int[mesh.Corners.Count];
        foreach (var walk in walks)
        {
            for (var i = 1; i < walk.Corners.Count; i++)
            {
                degree[walk.Corners[i - 1]]++;
                degree[walk.Corners[i]]++;
            }
        }

        var vines = new List<Cubic[]>(walks.Count);
        foreach (var walk in walks)
        {
            var endCorner = walk.Corners[^1];
            if (!walk.EndsAtFlower && degree[endCorner] == 1
                && this.FindTerminalCell(endCorner, walk.Points[^2], largeCellsOnly: false) is { } bud)
            {
                this.motifs.Add(bud, new Motif.Bud(bud.Polygon, bud.Center, walk.Points[^1]));
                walk.Points.Add(bud.Center);
            }

            var curves = HobbySpline.Create(walk.Points);
            vines.Add(curves);
            this.RecordVineEdges(walk, curves);
        }

        return vines;
    }

    private void RecordVineEdges(VineWalk walk, Cubic[] curves)
    {
        var firstCornerSegment = walk.StartsAtFlower ? 1 : 0;
        for (var i = 1; i < walk.Corners.Count; i++)
        {
            var from = walk.Corners[i - 1];
            var to = walk.Corners[i];
            var curve = curves[firstCornerSegment + i - 1];
            this.vineEdges.Add(Edge.Between(from, to), from < to ? curve : curve.Reversed());
        }
    }

    private Cell? FindTerminalCell(int cornerId, Point previous, bool largeCellsOnly)
    {
        var corner = mesh.Corners[cornerId];
        return corner.IncidentCells
            .Select(entry => entry.Cell)
            .Where(cell => !this.motifs.ContainsKey(cell) && (!largeCellsOnly || cell.IsLarge)
                && (cell.Center - corner.Position).LengthSquared > Geometry.Epsilon
                && Math.Abs(Geometry.TurnAngle(previous, corner.Position, cell.Center)) < MaximumTurn)
            .OrderByDescending(cell => cell.IsLarge)
            .ThenByDescending(cell => cell.Area)
            .FirstOrDefault();
    }

    private void PlaceRemainingMotifs(Random random)
    {
        foreach (var cell in mesh.Cells)
        {
            if (this.motifs.ContainsKey(cell))
            {
                continue;
            }

            Motif motif = cell.IsLarge
                ? new Motif.Flower(cell.Polygon, cell.Center)
                : (Motif?)this.FindLeaf(cell) ?? CreateFallenPetal(cell, random);
            this.motifs.Add(cell, motif);
        }
    }

    private Motif.Leaf? FindLeaf(Cell cell)
    {
        var bestHeight = 0.0;
        var bestVine = default(Cubic);
        var bestTip = default(Point);
        for (var i = 0; i < cell.CornerIds.Length; i++)
        {
            var from = cell.CornerIds[i];
            var to = cell.CornerIds[(i + 1) % cell.CornerIds.Length];
            if (!this.vineEdges.TryGetValue(Edge.Between(from, to), out var vine))
            {
                continue;
            }

            foreach (var tip in cell.Polygon)
            {
                var height = Geometry.DistanceToLine(vine.Start, vine.End, tip);
                if (height > bestHeight)
                {
                    bestHeight = height;
                    bestVine = vine;
                    bestTip = tip;
                }
            }
        }

        return bestHeight > 0 ? new Motif.Leaf(cell.Polygon, cell.Center, bestVine.At(0.5), bestTip) : null;
    }

    private static Motif.FallenPetal CreateFallenPetal(Cell cell, Random random)
    {
        var direction = Point.AtAngle(random.NextDouble() * Math.Tau);
        return new Motif.FallenPetal(cell.Polygon, cell.Center, cell.Center + direction);
    }

    private sealed record VineWalk(List<Point> Points, List<int> Corners, bool StartsAtFlower, bool EndsAtFlower);
}
