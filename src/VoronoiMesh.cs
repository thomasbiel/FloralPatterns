namespace FloralPatterns;

internal sealed class VoronoiMesh(ImageMask mask)
{
    private const int CandidatesPerSite = 16;
    private const int SitesPerLargeCell = 10;
    private const double LargeSiteWeightSquared = 4;
    private const int RelaxationPasses = 3;
    private const double CentroidAttraction = 0.5;
    private const double LargeSiteRepulsion = 0.1;

    private readonly Point[] bounds = Geometry.Rectangle(0, 0, mask.Width, mask.Height);
    private readonly List<Cell> cells = [];
    private readonly List<Corner> corners = [];
    private readonly Dictionary<(long X, long Y), List<int>> cornerBuckets = [];
    private readonly Dictionary<Edge, int> edgeUseCounts = [];

    public IReadOnlyList<Cell> Cells => this.cells;
    public IReadOnlyList<Corner> Corners => this.corners;

    public static VoronoiMesh Create(ImageMask mask, int siteCount, Random random)
    {
        var mesh = new VoronoiMesh(mask);
        var largeSiteCount = Math.Max(1, siteCount / SitesPerLargeCell);
        var sites = SampleSites(mask, siteCount, largeSiteCount, random);
        mesh.AddCells(sites, largeSiteCount);
        mesh.RelaxCorners();
        mesh.MeasureCells();
        return mesh;
    }

    private static Point[] SampleSites(ImageMask mask, int count, int largeSiteCount, Random random)
    {
        var sites = new Point[count];
        sites[0] = mask.Sample(random);
        for (var siteIndex = 1; siteIndex < sites.Length; siteIndex++)
        {
            var bestClearance = -1.0;
            for (var attempt = 0; attempt < CandidatesPerSite; attempt++)
            {
                var candidate = mask.Sample(random);
                var clearance = double.PositiveInfinity;
                for (var previous = 0; previous < siteIndex; previous++)
                {
                    var weightSquared = previous < largeSiteCount ? LargeSiteWeightSquared : 1;
                    var distanceSquared = (candidate - sites[previous]).LengthSquared;
                    clearance = Math.Min(clearance, distanceSquared / weightSquared);
                }

                if (clearance > bestClearance)
                {
                    bestClearance = clearance;
                    sites[siteIndex] = candidate;
                }
            }
        }

        return sites;
    }

    private void AddCells(Point[] sites, int largeSiteCount)
    {
        for (var siteIndex = 0; siteIndex < sites.Length; siteIndex++)
        {
            var original = Geometry.VoronoiCell(sites, siteIndex, this.bounds);
            var clipped = mask.ClipCell(original);
            if (clipped.Length == 0)
            {
                continue;
            }

            var cornerIds = new int[clipped.Length];
            for (var vertex = 0; vertex < clipped.Length; vertex++)
            {
                var point = clipped[vertex];
                // Vertices introduced by the mask alone do not belong to the vine graph.
                cornerIds[vertex] = LiesOnCellEdge(original, point) ? this.GetOrAddCorner(point) : -1;
            }

            var cell = new Cell(sites[siteIndex], siteIndex < largeSiteCount, clipped, cornerIds);
            this.cells.Add(cell);
            this.ConnectCorners(cell);
        }
    }

    private void ConnectCorners(Cell cell)
    {
        for (var vertex = 0; vertex < cell.CornerIds.Length; vertex++)
        {
            var from = cell.CornerIds[vertex];
            if (from < 0)
            {
                continue;
            }

            this.corners[from].IncidentCells.Add((cell, vertex));
            var nextVertex = (vertex + 1) % cell.CornerIds.Length;
            var to = cell.CornerIds[nextVertex];
            if (to < 0 || from == to)
            {
                continue;
            }

            var edge = Edge.Between(from, to);
            var useCount = this.edgeUseCounts.GetValueOrDefault(edge);
            this.edgeUseCounts[edge] = useCount + 1;
            if (useCount == 0 && mask.CoversEdge(cell.Polygon[vertex], cell.Polygon[nextVertex]))
            {
                this.corners[from].Neighbors.Add(to);
                this.corners[to].Neighbors.Add(from);
            }
        }
    }

    private static bool LiesOnCellEdge(Point[] polygon, Point point)
    {
        for (var vertex = 0; vertex < polygon.Length; vertex++)
        {
            var edgeStart = polygon[vertex];
            var edgeEnd = polygon[(vertex + 1) % polygon.Length];
            if (Geometry.DistanceToLine(edgeStart, edgeEnd, point) <= Geometry.JoinTolerance)
            {
                return true;
            }
        }

        return false;
    }

    private int GetOrAddCorner(Point position)
    {
        const double tolerance = Geometry.JoinTolerance;
        var bucketX = (long)Math.Floor(position.X / tolerance);
        var bucketY = (long)Math.Floor(position.Y / tolerance);
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (!this.cornerBuckets.TryGetValue((bucketX + dx, bucketY + dy), out var candidates))
                {
                    continue;
                }

                foreach (var cornerId in candidates)
                {
                    var offset = this.corners[cornerId].Position - position;
                    if (offset.LengthSquared <= tolerance * tolerance)
                    {
                        return cornerId;
                    }
                }
            }
        }

        if (!this.cornerBuckets.TryGetValue((bucketX, bucketY), out var bucket))
        {
            bucket = [];
            this.cornerBuckets.Add((bucketX, bucketY), bucket);
        }

        var newId = this.corners.Count;
        bucket.Add(newId);
        this.corners.Add(new Corner(position));
        return newId;
    }

    private void RelaxCorners()
    {
        var movableCorners = Enumerable.Range(0, this.corners.Count).Where(this.CanRelax).ToArray();
        if (movableCorners.Length == 0)
        {
            return;
        }

        for (var pass = 0; pass < RelaxationPasses; pass++)
        {
            var positions = this.corners.Select(corner => corner.Position).ToArray();
            foreach (var cornerId in movableCorners)
            {
                var region = Geometry.VoronoiCell(positions, cornerId, this.bounds);
                if (region.Length < 3 || !region.All(mask.IsInterior))
                {
                    continue;
                }

                var corner = this.corners[cornerId];
                var position = positions[cornerId];
                var target = RelaxationTarget(corner, position, Geometry.MeasurePolygon(region, position).Center);
                if (mask.IsInterior(target))
                {
                    TryMoveCorner(corner, target);
                }
            }
        }
    }

    private static Point RelaxationTarget(Corner corner, Point position, Point centroid)
    {
        var movement = (centroid - position) * CentroidAttraction;
        foreach (var (cell, _) in corner.IncidentCells)
        {
            if (cell.IsLarge)
            {
                movement += (position - cell.Site) * LargeSiteRepulsion;
            }
        }

        return position + movement;
    }

    private static void TryMoveCorner(Corner corner, Point target)
    {
        foreach (var (cell, vertex) in corner.IncidentCells)
        {
            cell.Polygon[vertex] = target;
        }

        if (corner.IncidentCells.All(ConvexPolygonContains))
        {
            corner.Position = target;
            return;
        }

        foreach (var (cell, vertex) in corner.IncidentCells)
        {
            cell.Polygon[vertex] = corner.Position;
        }

        static bool ConvexPolygonContains((Cell Cell, int Vertex) entry)
        {
            return Geometry.IsConvex(entry.Cell.Polygon) && Geometry.ConvexPolygonContains(entry.Cell.Polygon, entry.Cell.Site);
        }
    }

    private bool CanRelax(int cornerId)
    {
        var corner = this.corners[cornerId];
        if (corner.IncidentCells.Count < 3 || !mask.IsInterior(corner.Position))
        {
            return false;
        }

        // Moving a shared corner must move both sides of each adjoining edge.
        foreach (var (cell, vertex) in corner.IncidentCells)
        {
            var ids = cell.CornerIds;
            var before = ids[(vertex + ids.Length - 1) % ids.Length];
            var after = ids[(vertex + 1) % ids.Length];
            if (this.edgeUseCounts.GetValueOrDefault(Edge.Between(cornerId, before)) != 2 ||
                this.edgeUseCounts.GetValueOrDefault(Edge.Between(cornerId, after)) != 2)
            {
                return false;
            }
        }

        return true;
    }

    private void MeasureCells()
    {
        foreach (var cell in this.cells)
        {
            var (area, center) = Geometry.MeasurePolygon(cell.Polygon, cell.Site);
            cell.Area = area;
            cell.Center = mask.Contains(center) ? center : cell.Site;
        }
    }

    internal readonly record struct Edge(int First, int Second)
    {
        public static Edge Between(int from, int to) => from < to ? new Edge(from, to) : new Edge(to, from);
    }

    internal sealed class Corner(Point position)
    {
        public Point Position { get; set; } = position;
        
        public List<int> Neighbors { get; } = [];
        
        public List<(Cell Cell, int Vertex)> IncidentCells { get; } = [];
    }

    internal sealed class Cell(Point site, bool isLarge, Point[] polygon, int[] cornerIds)
    {
        public Point Site { get; } = site;
        
        public bool IsLarge { get; } = isLarge;
        
        public Point[] Polygon { get; } = polygon;
        
        public int[] CornerIds { get; } = cornerIds;
        
        public Point Center { get; set; } = site;
        
        public double Area { get; set; }
    }
}
