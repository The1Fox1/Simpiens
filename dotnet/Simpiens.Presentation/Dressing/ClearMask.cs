using System;
using System.Collections.Generic;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>
    /// Where nothing is scattered, and where the ground is worn (Epic PLACES plan 4, L.3; the living floor's LF6), from the map alone.
    /// <list type="bullet">
    /// <item>A <b>doorway</b> is a zone's floor cell beside another zone's floor, or just outside a building's door.</item>
    /// <item>The <b>walk lines</b> join each zone's doorways, its travel target, its stall, hearth or gate, and its stations. They are a least-cost
    /// tree over the zone's own floor, each cell costing a little more by a hash, so a line wanders as a trodden path does.</item>
    /// <item>The <b>clear cells</b> are the doorways and a cell round them, the walk lines widened by a cell, a ring round everything that
    /// matters (nodes, points of interest, stations, beds, seats, furniture, decor, lairs' hearts), the buildings, and the caravan's road.</item>
    /// <item>The <b>wear</b> is 2 on a walk line and 1 beside it; the dressing draws it a shade darker, as trodden ground.</item>
    /// </list>
    /// The same map makes the same mask on every build: everything is in cell order, ties broken by it.
    /// </summary>
    public sealed class ClearMask
    {
        /// <summary>How far round a point that matters the cells are kept clear, in world units.</summary>
        public const float PointClearance = 1.2f;

        /// <summary>How far round the caravan's road the cells are kept clear, in world units.</summary>
        public const float RoadClearance = 1.0f;

        /// <summary>A step's cost: along an axis, across a diagonal, and the most a cell's hash adds, so lines wander.</summary>
        public const int StepCost = 10, DiagonalCost = 14, Wander = 5;

        private readonly int _minX, _minY, _width, _height;
        private readonly byte[] _sector; // per cell: its zone's id, 0 for none or not floor
        private readonly bool[] _ground; // per cell: a zone's own floor, outside every building
        private readonly bool[] _clear;
        private readonly byte[] _wear;
        private readonly List<(int X, int Y)> _doorways = new List<(int X, int Y)>();
        private readonly List<(int X, int Y)> _lines = new List<(int X, int Y)>();

        private ClearMask(MapTileLayer tiles)
        {
            var map = tiles.Map;
            MapTileLayer.CellRange(map.PlayableBounds, tiles.Origin, out _minX, out int maxX, out _minY, out int maxY);
            _width = maxX - _minX + 1;
            _height = maxY - _minY + 1;
            _sector = new byte[_width * _height];
            _ground = new bool[_width * _height];
            _clear = new bool[_width * _height];
            _wear = new byte[_width * _height];
            var floor = new bool[_width * _height];

            foreach (var tile in tiles.Tiles)
            {
                if (tile.Kind != TileKind.Floor || !Inside(tile.X, tile.Y)) continue;
                int i = Index(tile.X, tile.Y);
                floor[i] = true;
                var centre = tiles.CellCentre(tile.X, tile.Y);
                if (MapTileLayer.TryGetSectorIndex(map, centre, out int s)) _sector[i] = map.Sectors[s].Id;
                bool built = tile.Material != (byte)Simpiens.Simulation.Places.FloorMaterial.Flagstone || map.BuildingAt(centre) >= 0;
                _ground[i] = _sector[i] != 0 && !built;
                if (built) _clear[i] = true; // a building's floor and its thresholds: kept, never scattered
            }

            var isDoorway = new bool[_width * _height];
            FindDoorways(tiles, isDoorway);
            for (int y = 0; y < _height; y++)
                for (int x = 0; x < _width; x++)
                    if (isDoorway[y * _width + x]) ClearRound(x + _minX, y + _minY, 1);
            WalkLines(tiles, isDoorway);
            ClearWhatMatters(tiles);
        }

        /// <summary>The mask of <paramref name="tiles"/>' map.</summary>
        public static ClearMask Build(MapTileLayer tiles) => new ClearMask(tiles ?? throw new ArgumentNullException(nameof(tiles)));

        /// <summary>Whether nothing may be scattered on cell (<paramref name="x"/>, <paramref name="y"/>): true off the map too.</summary>
        public bool IsClear(int x, int y) => !Inside(x, y) || _clear[Index(x, y)];

        /// <summary>How worn cell (<paramref name="x"/>, <paramref name="y"/>) is: 2 on a walk line, 1 beside one, else 0.</summary>
        public int Wear(int x, int y) => Inside(x, y) ? _wear[Index(x, y)] : 0;

        /// <summary>Whether cell (<paramref name="x"/>, <paramref name="y"/>) is a zone's own floor, outside every building: where scatter may lie.</summary>
        public bool IsGround(int x, int y) => Inside(x, y) && _ground[Index(x, y)];

        /// <summary>The zone cell (<paramref name="x"/>, <paramref name="y"/>) belongs to, 0 for none.</summary>
        public byte SectorOf(int x, int y) => Inside(x, y) ? _sector[Index(x, y)] : (byte)0;

        /// <summary>Every doorway cell, in cell order.</summary>
        public IReadOnlyList<(int X, int Y)> Doorways => _doorways;

        /// <summary>Every walk line's cells, in the order they were laid.</summary>
        public IReadOnlyList<(int X, int Y)> Lines => _lines;

        private bool Inside(int x, int y) => x >= _minX && y >= _minY && x < _minX + _width && y < _minY + _height;

        private int Index(int x, int y) => (y - _minY) * _width + (x - _minX);

        private static readonly (int Dx, int Dy)[] Sides = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        /// <summary>A zone's floor beside another zone's floor; and the zone's floor just outside each building's doors.</summary>
        private void FindDoorways(MapTileLayer tiles, bool[] isDoorway)
        {
            for (int y = 0; y < _height; y++)
                for (int x = 0; x < _width; x++)
                {
                    int i = y * _width + x;
                    if (!_ground[i]) continue;
                    foreach (var (dx, dy) in Sides)
                    {
                        int nx = x + _minX + dx, ny = y + _minY + dy;
                        if (!Inside(nx, ny)) continue;
                        byte other = _sector[Index(nx, ny)];
                        if (other != 0 && other != _sector[i] && _ground[Index(nx, ny)]) isDoorway[i] = true;
                    }
                }
            var map = tiles.Map;
            foreach (var building in map.Buildings)
                foreach (var door in building.Doors)
                {
                    int cx = SimMath.RoundToInt(door.X - tiles.Origin.X), cy = SimMath.RoundToInt(door.Y - tiles.Origin.Y);
                    for (int r = 1; r <= 2; r++) // the threshold's neighbours out to two cells, the first of them the zone's
                        foreach (var (dx, dy) in Sides)
                        {
                            int nx = cx + dx * r, ny = cy + dy * r;
                            if (Inside(nx, ny) && _ground[Index(nx, ny)] && !building.Contains(tiles.CellCentre(nx, ny))) isDoorway[Index(nx, ny)] = true;
                        }
                }
            for (int i = 0; i < isDoorway.Length; i++)
                if (isDoorway[i]) _doorways.Add((i % _width + _minX, i / _width + _minY));
        }

        /// <summary>
        /// Each zone's walk lines: a least-cost tree (Prim's, on paths' costs) over its doorways (one cell a doorway), its travel target, its
        /// points of interest and its stations, each path a least-cost walk over the zone's own floor.
        /// </summary>
        private void WalkLines(MapTileLayer tiles, bool[] isDoorway)
        {
            var map = tiles.Map;
            foreach (var sector in map.Sectors)
            {
                var ends = new List<int>();
                foreach (int door in DoorwaysOf(sector.Id, isDoorway)) ends.Add(door);
                AddEnd(ends, tiles, sector.Id, sector.TargetPoint);
                foreach (var poi in map.Pois) if (poi.Kind is PoiKind.Stall or PoiKind.Hearth or PoiKind.DescentGate) AddEnd(ends, tiles, sector.Id, poi.Position); // a spawn point has its ring, never a path of its own
                foreach (var station in map.Stations) AddEnd(ends, tiles, sector.Id, station.Position);
                if (ends.Count < 2) continue;

                var runs = new (int[] Cost, int[] From)[ends.Count];
                for (int e = 0; e < ends.Count; e++) runs[e] = Walk(ends[e], sector.Id);
                var joined = new bool[ends.Count];
                joined[0] = true;
                for (int added = 1; added < ends.Count; added++)
                {
                    int bestFrom = -1, bestTo = -1, best = int.MaxValue;
                    for (int a = 0; a < ends.Count; a++)
                    {
                        if (!joined[a]) continue;
                        for (int b = 0; b < ends.Count; b++)
                        {
                            if (joined[b]) continue;
                            int cost = runs[a].Cost[ends[b]];
                            if (cost < best) { best = cost; bestFrom = a; bestTo = b; }
                        }
                    }
                    if (bestTo < 0) break; // what is left can't be walked to
                    joined[bestTo] = true;
                    for (int at = ends[bestTo]; at >= 0; at = runs[bestFrom].From[at]) Lay(at % _width + _minX, at / _width + _minY);
                }
            }
        }

        /// <summary>One cell of each of the zone's doorways (8-connected runs of doorway cells): the one nearest the run's middle.</summary>
        private List<int> DoorwaysOf(byte sector, bool[] isDoorway)
        {
            var result = new List<int>();
            var seen = new bool[isDoorway.Length];
            var run = new List<int>();
            var stack = new Stack<int>();
            for (int i = 0; i < isDoorway.Length; i++)
            {
                if (!isDoorway[i] || seen[i] || _sector[i] != sector) continue;
                run.Clear();
                stack.Push(i);
                seen[i] = true;
                while (stack.Count > 0)
                {
                    int c = stack.Pop();
                    run.Add(c);
                    int cx = c % _width, cy = c / _width;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= _width || ny >= _height) continue;
                            int n = ny * _width + nx;
                            if (isDoorway[n] && !seen[n] && _sector[n] == sector) { seen[n] = true; stack.Push(n); }
                        }
                }
                long sumX = 0, sumY = 0;
                foreach (int c in run) { sumX += c % _width; sumY += c / _width; }
                int best = run[0];
                long bestD = long.MaxValue;
                foreach (int c in run)
                {
                    long dx = (c % _width) * run.Count - sumX, dy = (c / _width) * run.Count - sumY;
                    long d = dx * dx + dy * dy;
                    if (d < bestD || (d == bestD && c < best)) { bestD = d; best = c; }
                }
                result.Add(best);
            }
            return result;
        }

        /// <summary>The zone's floor cell at <paramref name="point"/>, or the nearest within two cells, as an end of its walk lines.</summary>
        private void AddEnd(List<int> ends, MapTileLayer tiles, byte sector, Vec2 point)
        {
            int cx = SimMath.RoundToInt(point.X - tiles.Origin.X), cy = SimMath.RoundToInt(point.Y - tiles.Origin.Y);
            for (int r = 0; r <= 2; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = cx + dx, y = cy + dy;
                        if (!Inside(x, y) || !_ground[Index(x, y)] || _sector[Index(x, y)] != sector) continue;
                        int i = Index(x, y);
                        if (!ends.Contains(i)) ends.Add(i);
                        return;
                    }
        }

        /// <summary>Least costs from cell <paramref name="start"/> over zone <paramref name="sector"/>'s floor (Dijkstra), and each cell's step back.</summary>
        private (int[] Cost, int[] From) Walk(int start, byte sector)
        {
            var cost = new int[_ground.Length];
            var from = new int[_ground.Length];
            Array.Fill(cost, int.MaxValue);
            Array.Fill(from, -1);
            var queue = new PriorityQueue<int, long>();
            cost[start] = 0;
            queue.Enqueue(start, start);
            while (queue.TryDequeue(out int at, out long key))
            {
                if ((int)(key >> 32) != cost[at]) continue; // a stale entry
                int ax = at % _width, ay = at / _width;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = ax + dx, ny = ay + dy;
                        if (!Walkable(nx, ny, sector)) continue;
                        if (dx != 0 && dy != 0 && (!Walkable(ax + dx, ay, sector) || !Walkable(ax, ay + dy, sector))) continue; // no cutting a corner
                        int n = ny * _width + nx;
                        int step = (dx != 0 && dy != 0 ? DiagonalCost : StepCost) + (int)(DressingKit.Hash(nx + _minX, ny + _minY, 0x7A1Bu) % (Wander + 1));
                        if (cost[at] + step >= cost[n]) continue;
                        cost[n] = cost[at] + step;
                        from[n] = at;
                        queue.Enqueue(n, ((long)cost[n] << 32) | (uint)n); // ties to the earlier cell
                    }
            }
            return (cost, from);
        }

        private bool Walkable(int gx, int gy, byte sector) => gx >= 0 && gy >= 0 && gx < _width && gy < _height && _ground[gy * _width + gx] && _sector[gy * _width + gx] == sector;

        /// <summary>A walk line's cell: worn and clear, and the cells round it worn a little and clear.</summary>
        private void Lay(int x, int y)
        {
            int i = Index(x, y);
            if (_wear[i] < 2) _lines.Add((x, y));
            _wear[i] = 2;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!Inside(x + dx, y + dy)) continue;
                    int n = Index(x + dx, y + dy);
                    _clear[n] = true;
                    if (_wear[n] == 0 && _ground[n]) _wear[n] = 1;
                }
        }

        private void ClearRound(int x, int y, int ring)
        {
            for (int dy = -ring; dy <= ring; dy++)
                for (int dx = -ring; dx <= ring; dx++)
                    if (Inside(x + dx, y + dy)) _clear[Index(x + dx, y + dy)] = true;
        }

        /// <summary>A ring round everything that matters, and the caravan's road.</summary>
        private void ClearWhatMatters(MapTileLayer tiles)
        {
            var map = tiles.Map;
            foreach (var node in map.ResourceNodes) ClearNear(tiles, node.Position, PointClearance);
            foreach (var poi in map.Pois) ClearNear(tiles, poi.Position, poi.Kind == PoiKind.SpawnPoint ? 0f : PointClearance); // a spawn point draws nothing: only its cell
            foreach (var station in map.Stations) ClearNear(tiles, station.Position, PointClearance);
            foreach (var bed in map.Beds) ClearNear(tiles, bed.Position, PointClearance);
            foreach (var piece in map.Furniture) ClearNear(tiles, piece.Position, PointClearance);
            foreach (var slot in map.DecorSlots) ClearNear(tiles, slot.Position, PointClearance);
            foreach (var lair in map.Lairs) ClearNear(tiles, lair.Position, PointClearance);
            foreach (var venue in map.Venues)
                foreach (var seat in venue.Seats) ClearNear(tiles, seat, PointClearance);
            foreach (var building in map.Buildings) ClearNear(tiles, building.Sign, PointClearance);
            var road = map.CaravanRoute;
            for (int i = 1; i < road.Count; i++)
            {
                var a = road[i - 1];
                var b = road[i];
                int steps = Math.Max(1, (int)(Vec2.Distance(a, b) / 0.5f));
                for (int s = 0; s <= steps; s++) ClearNear(tiles, a + (b - a) * (s / (float)steps), RoadClearance);
            }
        }

        /// <summary>Every cell whose centre lies within <paramref name="radius"/> of <paramref name="point"/>, and the cell under it.</summary>
        private void ClearNear(MapTileLayer tiles, Vec2 point, float radius)
        {
            int cx = SimMath.RoundToInt(point.X - tiles.Origin.X), cy = SimMath.RoundToInt(point.Y - tiles.Origin.Y);
            int reach = SimMath.CeilToInt(radius) + 1;
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (!Inside(x, y)) continue;
                    if ((dx == 0 && dy == 0) || Vec2.Distance(tiles.CellCentre(x, y), point) <= radius) _clear[Index(x, y)] = true;
                }
        }
    }
}
