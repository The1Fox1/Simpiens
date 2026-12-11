using System;
using System.Collections.Generic;
using System.Threading;
using Simpiens.Cognition.Groups;
using Simpiens.Simulation.Economy;
namespace Simpiens.Simulation.Spatial
{
    /// <summary>
    /// A pooled, thread-safe snapshot of the entire world's spatial state.
    /// Shared by all cognitive agents during a tick to avoid per-agent allocations.
    /// Uses reference counting to return to the pool when all background tasks are done.
    /// </summary>
    public class SharedWorldSnapshot
    {
        private int _refCount;
        private Action<SharedWorldSnapshot> _returnToPoolAction;

        public readonly float CellSize;
        public readonly int Width;
        public readonly int Height;

        // Using a 1D array for the grid: index = y * Width + x
        // Each cell has a pre-allocated array of EntitySnapshots.
        public readonly EntitySnapshot[][] Grid;
        public readonly int[] CellCounts;

        // Sociopolitical Group Snapshot (Epic 8)
        public const int MaxGroups = 64;
        public readonly GroupData[] GroupBuffer = new GroupData[MaxGroups];
        public int ActiveGroupCount;

        // Outpost Economy & Trade Stalls (Epic 9 Slice 2)
        public const int MaxStalls = 8;
        public readonly TradeStallData[] StallBuffer = new TradeStallData[MaxStalls];
        public int ActiveStallCount;

        /// <summary>The businesses' accounts, by business index (Epic PLACES plan 3, B.4): a business's venue serves from its shelf.</summary>
        public const int MaxBusinesses = 8;
        public readonly TradeStallData[] BusinessShelves = new TradeStallData[MaxBusinesses];
        public int BusinessCount;

        // Outpost Economy & Public Bounties (Epic 9 Slice 3)
        public const int MaxBounties = 16;
        public readonly BountyContract[] BountyBuffer = new BountyContract[MaxBounties];
        public int ActiveBountyCount;
        public ReadOnlySpan<BountyContract> Bounties => new ReadOnlySpan<BountyContract>(BountyBuffer, 0, ActiveBountyCount);

        // The items on the ground (Epic 10 Part 3, K4.3b): copies, in id order, the oldest first past the cap
        public const int MaxPiles = 64;
        public readonly Simpiens.Simulation.Loot.PileView[] PileBuffer = new Simpiens.Simulation.Loot.PileView[MaxPiles];
        public int ActivePileCount;
        public ReadOnlySpan<Simpiens.Simulation.Loot.PileView> Piles => new ReadOnlySpan<Simpiens.Simulation.Loot.PileView>(PileBuffer, 0, ActivePileCount);

        // The hunts' parties (Epic 10 Part 3, K6.2), by bounty id
        public const int MaxHunts = 8;
        public readonly Simpiens.Simulation.Economy.HuntRecord[] HuntBuffer = new Simpiens.Simulation.Economy.HuntRecord[MaxHunts];
        public int ActiveHuntCount;
        public ReadOnlySpan<Simpiens.Simulation.Economy.HuntRecord> Hunts => new ReadOnlySpan<Simpiens.Simulation.Economy.HuntRecord>(HuntBuffer, 0, ActiveHuntCount);

        /// <summary>Copies the hunts' parties (main thread; no allocation).</summary>
        public void SetHunts(IReadOnlyList<Simpiens.Simulation.Economy.HuntRecord> source)
        {
            int toCopy = source == null ? 0 : SimMath.Min(source.Count, MaxHunts);
            for (int i = 0; i < toCopy; i++) HuntBuffer[i] = source[i];
            ActiveHuntCount = toCopy;
        }

        // The fallen (Epic 10 Part 3, K5.3): crawlers collapsed in danger, in registration order
        public const int MaxFallen = 16;
        public readonly FallenView[] FallenBuffer = new FallenView[MaxFallen];
        public int ActiveFallenCount;
        public ReadOnlySpan<FallenView> Fallen => new ReadOnlySpan<FallenView>(FallenBuffer, 0, ActiveFallenCount);

        /// <summary>Adds a fallen crawler (main thread, while the snapshot is filled); past the cap, the later are left out.</summary>
        public void AddFallen(in FallenView fallen)
        {
            if (ActiveFallenCount < MaxFallen) FallenBuffer[ActiveFallenCount++] = fallen;
        }

        /// <summary>Copies the piles into the pre-allocated buffer (main thread; no allocation).</summary>
        public void SetPiles(IReadOnlyList<Simpiens.Simulation.Loot.LootPile> source)
        {
            int toCopy = source == null ? 0 : SimMath.Min(source.Count, MaxPiles);
            for (int i = 0; i < toCopy; i++) PileBuffer[i] = new Simpiens.Simulation.Loot.PileView(source[i]);
            ActivePileCount = toCopy;
        }

        // Static Navigation Grid (Section 2.6)
        public StaticNavGrid StaticGrid { get; private set; }
        public void SetStaticGrid(StaticNavGrid staticGrid) => StaticGrid = staticGrid;

        /// <summary>The loaded map (immutable; null in headless tests that build no map). Sectors, POIs, layout.</summary>
        public Simpiens.Simulation.World.MapDefinition Map { get; private set; }
        public void SetMap(Simpiens.Simulation.World.MapDefinition map) => Map = map;

        /// <summary>The session's economy tuning (immutable; null before a session applies one: read through Considerations.Economy).</summary>
        public Simpiens.Simulation.Economy.EconomyTuning Economy { get; private set; }
        public void SetEconomy(Simpiens.Simulation.Economy.EconomyTuning economy) => Economy = economy;

        /// <summary>
        /// Fog of war (Epic MAP Phase 3): bit i set when sector i is charted, meaning a scout has reported on it or it
        /// started explored. Nobody perceives what is inside an uncharted sector. Defaults to everything charted.
        /// </summary>
        public ulong ExploredSectorMask { get; private set; } = ulong.MaxValue;

        // Rest anchor (Epic MAP Phase 3): bunks with a sleeper this tick
        public const int MaxBunks = 32;
        private readonly EntityId[] _occupiedBunks = new EntityId[MaxBunks];
        public int OccupiedBunkCount { get; private set; }

        public void SetOccupiedBunks(IReadOnlyList<EntityId> occupied)
        {
            int count = occupied != null ? SimMath.Min(occupied.Count, MaxBunks) : 0;
            for (int i = 0; i < count; i++) _occupiedBunks[i] = occupied[i];
            OccupiedBunkCount = count;
        }

        public bool IsBunkOccupied(EntityId bunkId)
        {
            for (int i = 0; i < OccupiedBunkCount; i++)
            {
                if (_occupiedBunks[i] == bunkId) return true;
            }
            return false;
        }
        public void SetExploredSectors(ulong mask) => ExploredSectorMask = mask;

        /// <summary>
        /// Which of the map's lairs are charted (Epic 10 Part 3, K2.3, D17): bit i set when lair i (in the map's order) is
        /// known to everyone, since a crawler saw one of its creatures or was struck by one. A lone crawler keeps out of a
        /// charted lair's reach (<c>Vitality.WouldEnterAt</c>). Defaults to none.
        /// </summary>
        public ulong ChartedLairMask { get; private set; }
        public void SetChartedLairs(ulong mask) => ChartedLairMask = mask;

        /// <summary>True when lair <paramref name="lairIndex"/> (in the map's order) is charted.</summary>
        public bool IsLairCharted(int lairIndex) => lairIndex >= 0 && lairIndex < 64 && (ChartedLairMask & (1UL << lairIndex)) != 0;

        /// <summary>
        /// Which of the map's lairs have their boss alive (Epic 10 Part 3, K10.2a, D63): bit i set while lair i's boss holds its
        /// place, so a lair is judged with its boss only while she lives (a slain Matriarch is gone for a week). Defaults to none.
        /// </summary>
        public ulong BossLairMask { get; private set; }
        public void SetBossLairs(ulong mask) => BossLairMask = mask;

        /// <summary>True when lair <paramref name="lairIndex"/>'s boss is alive.</summary>
        public bool IsBossAlive(int lairIndex) => lairIndex >= 0 && lairIndex < 64 && (BossLairMask & (1UL << lairIndex)) != 0;

        /// <summary>
        /// The highest rank of a named creature living in each lair (Epic 11, S7.2, D32), two bits a lair in two masks
        /// (<see cref="Simpiens.Simulation.Creatures.LairReach.LeaderRank"/>), so a lair a named creature leads is judged more
        /// dangerous. Defaults to none.
        /// </summary>
        public ulong NamedLairLow { get; private set; }
        public ulong NamedLairHigh { get; private set; }
        public void SetNamedLairs(ulong low, ulong high)
        {
            NamedLairLow = low;
            NamedLairHigh = high;
        }

        /// <summary>The rank of the named creature leading lair <paramref name="lairIndex"/>; 0 for none.</summary>
        public int LeaderRank(int lairIndex) => Simpiens.Simulation.Creatures.LairReach.LeaderRank(NamedLairLow, NamedLairHigh, lairIndex);

        /// <summary>Which of the map's stations stand built (bit i = station i, Epic 11, S3.4): a drill yard to drill at.</summary>
        public ulong BuiltStationMask { get; private set; }
        public void SetBuiltStations(ulong mask) => BuiltStationMask = mask;

        /// <summary>Whether the map's station <paramref name="stationIndex"/> stands built.</summary>
        public bool IsStationBuilt(int stationIndex) => stationIndex >= 0 && stationIndex < 64 && (BuiltStationMask & (1UL << stationIndex)) != 0;

        /// <summary>Which of the map's training dummies currently hold a crawler (bit i = station i, Epic PLACES plan 4, Y.2).</summary>
        public ulong OccupiedStationMask { get; private set; }
        public void SetOccupiedStations(ulong mask) => OccupiedStationMask = mask;

        /// <summary>Whether the map's station <paramref name="stationIndex"/> is currently held for drill.</summary>
        public bool IsStationOccupied(int stationIndex) => stationIndex >= 0 && stationIndex < 64 && (OccupiedStationMask & (1UL << stationIndex)) != 0;

        private readonly sbyte[] _beauty = new sbyte[Simpiens.Simulation.World.MapDefinition.MaxBuildings];

        /// <summary>Copies each building's beauty (Epic PLACES plan 4, E.3), a place per building, with zero heap allocations.</summary>
        public void SetBeauty(ReadOnlySpan<sbyte> beauty)
        {
            Array.Clear(_beauty);
            beauty.Slice(0, SimMath.Min(beauty.Length, _beauty.Length)).CopyTo(_beauty);
        }

        /// <summary>The beauty of the map's building <paramref name="building"/> (Epic PLACES plan 4, E.3, D4); 0 for one the map hasn't.</summary>
        public int BeautyOf(int building) => (uint)building < (uint)_beauty.Length ? _beauty[building] : 0;

        /// <summary>The beauty of the map's venue <paramref name="venue"/>'s place: its building's, or 0 in a zone (D4).</summary>
        public int VenueBeauty(int venue) => Simpiens.Simulation.Places.PlaceRules.VenueBeauty(Map, venue, _beauty);

        /// <summary>Which of the map's venues are open (bit i = venue i, Epic LIFE-1 plan 2, L2.3, D13): in their hours, their station standing.</summary>
        public uint OpenVenueMask { get; private set; }
        public void SetOpenVenues(uint mask) => OpenVenueMask = mask;

        /// <summary>Whether the map's venue <paramref name="venueIndex"/> is open.</summary>
        public bool IsVenueOpen(int venueIndex) => venueIndex >= 0 && venueIndex < 32 && (OpenVenueMask & (1u << venueIndex)) != 0;

        public bool IsSectorCharted(int sectorId)
        {
            if (sectorId < 0 || sectorId >= 64) return true;
            return (ExploredSectorMask & (1UL << sectorId)) != 0;
        }

        /// <summary>True when the point lies in a charted sector, or when no map is loaded.</summary>
        public bool IsCharted(Vec2 position)
        {
            return Map == null || IsSectorCharted(Map.FindSector(position).Id);
        }

        public SharedWorldSnapshot(int width, int height, float cellSize, int maxEntitiesPerCell, Action<SharedWorldSnapshot> returnAction)
        {
            Width = width;
            Height = height;
            CellSize = cellSize;
            _returnToPoolAction = returnAction;

            int totalCells = width * height;
            Grid = new EntitySnapshot[totalCells][];
            CellCounts = new int[totalCells];

            for (int i = 0; i < totalCells; i++)
            {
                Grid[i] = new EntitySnapshot[maxEntitiesPerCell];
            }
        }

        public void Retain()
        {
            Interlocked.Increment(ref _refCount);
        }

        public void Release()
        {
            if (Interlocked.Decrement(ref _refCount) == 0)
            {
                _returnToPoolAction(this);
            }
        }

        public void Clear()
        {
            Array.Clear(CellCounts, 0, CellCounts.Length);
            Array.Clear(GroupBuffer, 0, ActiveGroupCount);
            ActiveGroupCount = 0;
            Array.Clear(StallBuffer, 0, ActiveStallCount);
            ActiveStallCount = 0;
            Array.Clear(BusinessShelves, 0, BusinessCount);
            BusinessCount = 0;
            Array.Clear(BountyBuffer, 0, ActiveBountyCount);
            ActiveBountyCount = 0;
            Array.Clear(PileBuffer, 0, ActivePileCount);
            ActivePileCount = 0;
            Array.Clear(FallenBuffer, 0, ActiveFallenCount);
            ActiveFallenCount = 0;
            Array.Clear(HuntBuffer, 0, ActiveHuntCount);
            ActiveHuntCount = 0;
        }

        /// <summary>
        /// Lock-free, zero-allocation lookup of a group's snapshot state by group ID (1..64).
        /// </summary>
        public bool TryGetGroup(byte groupId, out GroupData groupData)
        {
            if (groupId == 0 || groupId > MaxGroups)
            {
                groupData = GroupData.Empty;
                return false;
            }

            int count = ActiveGroupCount;
            for (int i = 0; i < count; i++)
            {
                if (GroupBuffer[i].GroupId == groupId)
                {
                    groupData = GroupBuffer[i];
                    return true;
                }
            }

            groupData = GroupData.Empty;
            return false;
        }

        /// <summary>
        /// Synchronizes group snapshot data into the pre-allocated buffer with zero heap allocations.
        /// </summary>
        public void SetGroups(GroupData[] source, int count)
        {
            if (source == null)
            {
                ActiveGroupCount = 0;
                return;
            }

            int toCopy = SimMath.Min(count, MaxGroups);
            Array.Copy(source, GroupBuffer, toCopy);
            ActiveGroupCount = toCopy;
        }

        /// <summary>
        /// Lock-free, zero-allocation lookup of a trade stall's snapshot state by entity ID.
        /// </summary>
        public bool TryGetStall(EntityId stallId, out TradeStallData stallData)
        {
            if (stallId == default)
            {
                stallData = TradeStallData.Empty;
                return false;
            }

            int count = ActiveStallCount;
            for (int i = 0; i < count; i++)
            {
                if (StallBuffer[i].StallEntityId == stallId)
                {
                    stallData = StallBuffer[i];
                    return true;
                }
            }

            stallData = TradeStallData.Empty;
            return false;
        }

        /// <summary>Copies every business's account (Epic PLACES plan 3, B.4), in business order, with zero heap allocations.</summary>
        public void SetBusinesses(Simpiens.Simulation.Places.BusinessService businesses)
        {
            int count = businesses == null ? 0 : SimMath.Min(businesses.Count, MaxBusinesses);
            for (int i = 0; i < count; i++) BusinessShelves[i] = businesses[i].Account;
            BusinessCount = count;
        }

        /// <summary>The shelf of business <paramref name="business"/>, if the snapshot holds it.</summary>
        public bool TryGetShelf(int business, out TradeStallData shelf)
        {
            shelf = (uint)business < (uint)BusinessCount ? BusinessShelves[business] : default;
            return (uint)business < (uint)BusinessCount;
        }

        /// <summary>
        /// Synchronizes trade stall snapshot data into the pre-allocated buffer with zero heap allocations.
        /// </summary>
        public void SetStalls(TradeStallData[] source, int count)
        {
            if (source == null)
            {
                ActiveStallCount = 0;
                return;
            }

            int toCopy = SimMath.Min(count, MaxStalls);
            Array.Copy(source, StallBuffer, toCopy);
            ActiveStallCount = toCopy;
        }

        /// <summary>
        /// Synchronizes trade stall snapshot data from a list with zero heap allocations.
        /// </summary>
        public void SetStalls(IReadOnlyList<TradeStallData> source)
        {
            if (source == null)
            {
                ActiveStallCount = 0;
                return;
            }

            int toCopy = SimMath.Min(source.Count, MaxStalls);
            for (int i = 0; i < toCopy; i++)
            {
                StallBuffer[i] = source[i];
            }
            ActiveStallCount = toCopy;
        }

        /// <summary>
        /// Lock-free, zero-allocation lookup of a public bounty contract by bounty ID.
        /// </summary>
        public bool TryGetBounty(ushort bountyId, out BountyContract bounty)
        {
            if (bountyId == 0)
            {
                bounty = BountyContract.Empty;
                return false;
            }

            int count = ActiveBountyCount;
            for (int i = 0; i < count; i++)
            {
                if (BountyBuffer[i].BountyId == bountyId)
                {
                    bounty = BountyBuffer[i];
                    return true;
                }
            }

            bounty = BountyContract.Empty;
            return false;
        }

        /// <summary>
        /// Synchronizes public bounty contracts into the pre-allocated buffer with zero heap allocations.
        /// </summary>
        public void SetBounties(BountyContract[] source, int count)
        {
            if (source == null)
            {
                ActiveBountyCount = 0;
                return;
            }

            int toCopy = SimMath.Min(count, MaxBounties);
            Array.Copy(source, BountyBuffer, toCopy);
            ActiveBountyCount = toCopy;
        }

        /// <summary>
        /// Synchronizes public bounty contracts from a list with zero heap allocations.
        /// </summary>
        public void SetBounties(IReadOnlyList<BountyContract> source)
        {
            if (source == null)
            {
                ActiveBountyCount = 0;
                return;
            }

            int toCopy = SimMath.Min(source.Count, MaxBounties);
            for (int i = 0; i < toCopy; i++)
            {
                BountyBuffer[i] = source[i];
            }
            ActiveBountyCount = toCopy;
        }

        public void AddEntity(int cellX, int cellY, in EntitySnapshot snapshot)
        {
            if (cellX < 0 || cellX >= Width || cellY < 0 || cellY >= Height) return;

            int index = cellY * Width + cellX;
            int count = CellCounts[index];

            if (count < Grid[index].Length)
            {
                Grid[index][count] = snapshot;
                CellCounts[index]++;
            }
            // If the cell is full, we drop it for now, or we could have dynamic resizing 
            // but dynamic resizing allocates. In a strict zero-alloc setup, we size appropriately.
        }

        /// <summary>
        /// Checks if a given cell is walkable: no static or dynamic wall, and no anchor (hearth) or stall centred in it.
        /// Anchors and stalls are small props listed in every cell their radius overlaps; they block only the cell
        /// holding their centre, so a hearth on a cell corner cannot seal off a narrow room. Movement keeps pawns off
        /// the prop itself (SimulationManager.IsPositionBlocked). Returns false if out of bounds.
        /// </summary>
        public bool IsWalkable(int cellX, int cellY)
        {
            if (cellX < 0 || cellX >= Width || cellY < 0 || cellY >= Height) return false;

            if (StaticGrid != null && !StaticGrid.IsCellWalkable(cellX, cellY))
            {
                return false;
            }

            int index = cellY * Width + cellX;
            int count = CellCounts[index];
            var cellArray = Grid[index];

            for (int i = 0; i < count; i++)
            {
                var type = cellArray[i].Type;
                if (type == EntityType.Wall)
                {
                    return false;
                }
                if ((type == EntityType.Anchor || type == EntityType.Stall) && IsCentredInCell(cellArray[i].Position, cellX, cellY))
                {
                    return false;
                }
            }
            return true;
        }

        private bool IsCentredInCell(Vec2 position, int cellX, int cellY)
        {
            float offsetX = Width * CellSize * 0.5f;
            float offsetY = Height * CellSize * 0.5f;
            return SimMath.FloorToInt((position.X + offsetX) / CellSize) == cellX &&
                   SimMath.FloorToInt((position.Y + offsetY) / CellSize) == cellY;
        }

        /// <summary>
        /// Checks whether a straight line between two world positions is unobstructed by walls and corner intersections.
        /// Zero allocations, thread-safe off-thread evaluation.
        /// </summary>
        public bool HasLineOfSight(Vec2 start, Vec2 end)
        {
            float distance = Vec2.Distance(start, end);
            if (distance < 0.1f) return true;

            float stepSize = 0.25f;
            // Every float step cast: Mono keeps a scalar chain at double precision, CoreCLR rounds each step (Epic CORE F1)
            int steps = SimMath.CeilToInt((float)(distance / stepSize));
            Vec2 dir = (end - start) / distance;

            float offsetX = (Width * CellSize) * 0.5f;
            float offsetY = (Height * CellSize) * 0.5f;

            int prevCellX = CellOf(start.X, offsetX);
            int prevCellY = CellOf(start.Y, offsetY);

            // Check intermediate steps along the ray
            for (int i = 1; i <= steps; i++)
            {
                Vec2 sample = (i == steps) ? end : start + dir * (float)(i * stepSize);
                int cellX = CellOf(sample.X, offsetX);
                int cellY = CellOf(sample.Y, offsetY);

                if (cellX < 0 || cellX >= Width || cellY < 0 || cellY >= Height)
                {
                    return false;
                }

                // Check diagonal transition: if moving diagonally across cells, both orthogonal cells must be clear
                if (cellX != prevCellX && cellY != prevCellY)
                {
                    if (!IsWalkable(cellX, prevCellY) || !IsWalkable(prevCellX, cellY))
                    {
                        return false;
                    }
                }

                // Check target cell walkability (excluding final destination point if it's an interactable object)
                if (i < steps)
                {
                    if (StaticGrid != null && !StaticGrid.IsCellWalkable(cellX, cellY))
                    {
                        return false;
                    }

                    int index = cellY * Width + cellX;
                    int count = CellCounts[index];
                    var cellArray = Grid[index];
                    for (int c = 0; c < count; c++)
                    {
                        if (cellArray[c].Type == EntityType.Wall)
                        {
                            return false;
                        }
                    }
                }

                prevCellX = cellX;
                prevCellY = cellY;
            }

            return true;
        }

        /// <summary>
        /// True when the world point lies in a statically walkable cell (static walls only). Out of bounds is not walkable.
        /// With no static grid every in-bounds point is walkable. Zero allocations, thread-safe.
        /// </summary>
        public bool IsStaticWalkable(Vec2 worldPos)
        {
            float offsetX = (Width * CellSize) * 0.5f;
            float offsetY = (Height * CellSize) * 0.5f;
            int cellX = CellOf(worldPos.X, offsetX);
            int cellY = CellOf(worldPos.Y, offsetY);
            if (cellX < 0 || cellX >= Width || cellY < 0 || cellY >= Height) return false;
            return StaticGrid == null || StaticGrid.IsCellWalkable(cellX, cellY);
        }

        /// <summary>
        /// Exact static clearance of a segment: visits every cell the segment touches (grid traversal, not sampling)
        /// and fails on any statically blocked cell. Passing exactly through a cell corner requires both orthogonal
        /// cells to be walkable, matching A*'s no-corner-cutting rule. Zero allocations, thread-safe.
        /// </summary>
        public bool IsSegmentStaticClear(Vec2 start, Vec2 end)
        {
            float offsetX = (Width * CellSize) * 0.5f;
            float offsetY = (Height * CellSize) * 0.5f;
            // Every float step cast: Mono keeps a scalar chain at double precision, CoreCLR rounds each step (Epic CORE F1)
            float sx = GridCoord(start.X, offsetX), sy = GridCoord(start.Y, offsetY);
            float ex = GridCoord(end.X, offsetX), ey = GridCoord(end.Y, offsetY);

            int x = SimMath.FloorToInt(sx), y = SimMath.FloorToInt(sy);
            int endX = SimMath.FloorToInt(ex), endY = SimMath.FloorToInt(ey);
            if (!IsStaticCellWalkable(x, y) || !IsStaticCellWalkable(endX, endY)) return false;

            float dx = (float)(ex - sx), dy = (float)(ey - sy);
            int stepX = dx > 0f ? 1 : (dx < 0f ? -1 : 0);
            int stepY = dy > 0f ? 1 : (dy < 0f ? -1 : 0);
            float tDeltaX = stepX != 0 ? SimMath.Abs((float)(1f / dx)) : float.PositiveInfinity;
            float tDeltaY = stepY != 0 ? SimMath.Abs((float)(1f / dy)) : float.PositiveInfinity;
            float tMaxX = stepX > 0 ? (float)((float)(x + 1 - sx) * tDeltaX) : (stepX < 0 ? (float)((float)(sx - x) * tDeltaX) : float.PositiveInfinity);
            float tMaxY = stepY > 0 ? (float)((float)(y + 1 - sy) * tDeltaY) : (stepY < 0 ? (float)((float)(sy - y) * tDeltaY) : float.PositiveInfinity);

            int guard = Width + Height + 2;
            while ((x != endX || y != endY) && guard-- > 0)
            {
                if (SimMath.Abs((float)(tMaxX - tMaxY)) < 1e-5f)
                {
                    // Exact corner crossing: both orthogonal neighbours must be open
                    if (!IsStaticCellWalkable(x + stepX, y) || !IsStaticCellWalkable(x, y + stepY)) return false;
                    x += stepX; y += stepY;
                    tMaxX = (float)(tMaxX + tDeltaX); tMaxY = (float)(tMaxY + tDeltaY);
                }
                else if (tMaxX < tMaxY)
                {
                    x += stepX; tMaxX = (float)(tMaxX + tDeltaX);
                }
                else
                {
                    y += stepY; tMaxY = (float)(tMaxY + tDeltaY);
                }

                if (!IsStaticCellWalkable(x, y)) return false;
            }
            return true;
        }

        /// <summary>
        /// True when a straight segment keeps at least <paramref name="clearance"/> from every hearth (anchor) and stall
        /// centre. Line of sight ignores these props (agents see over a campfire), so path smoothing checks this as
        /// well, or a smoothed segment could run straight through a fire. A prop within clearance of either endpoint
        /// is ignored: the path is leaving or approaching it. Clearance must not exceed one cell. Zero allocations.
        /// </summary>
        public bool IsSegmentPropClear(Vec2 start, Vec2 end, float clearance)
        {
            float distance = Vec2.Distance(start, end);
            float offsetX = (Width * CellSize) * 0.5f;
            float offsetY = (Height * CellSize) * 0.5f;
            float sqrClearance = (float)(clearance * clearance);

            // Samples at most half a cell apart; props within clearance of the segment lie within one cell of a sample
            int steps = SimMath.Max(1, SimMath.CeilToInt((float)(distance / (float)(CellSize * 0.5f))));
            for (int i = 0; i <= steps; i++)
            {
                Vec2 sample = Vec2.Lerp(start, end, (float)((float)i / steps));
                int sampleX = CellOf(sample.X, offsetX);
                int sampleY = CellOf(sample.Y, offsetY);

                for (int cy = sampleY - 1; cy <= sampleY + 1; cy++)
                {
                    if (cy < 0 || cy >= Height) continue;
                    for (int cx = sampleX - 1; cx <= sampleX + 1; cx++)
                    {
                        if (cx < 0 || cx >= Width) continue;
                        int index = cy * Width + cx;
                        int count = CellCounts[index];
                        var cellArray = Grid[index];
                        for (int c = 0; c < count; c++)
                        {
                            var type = cellArray[c].Type;
                            if (type != EntityType.Anchor && type != EntityType.Stall) continue;

                            Vec2 prop = cellArray[c].Position;
                            if ((prop - start).SqrMagnitude < sqrClearance || (prop - end).SqrMagnitude < sqrClearance) continue;
                            if (SqrDistanceToSegment(prop, start, end) < sqrClearance) return false;
                        }
                    }
                }
            }
            return true;
        }

        private static float SqrDistanceToSegment(Vec2 point, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float lengthSqr = ab.SqrMagnitude;
            float t = lengthSqr > 0f ? SimMath.Clamp01((float)(Vec2.Dot(point - a, ab) / lengthSqr)) : 0f;
            return (point - (a + ab * t)).SqrMagnitude;
        }

        /// <summary>A world coordinate in cells, rounded to float at each step (Mono keeps a chain at double precision, F1).</summary>
        private float GridCoord(float world, float offset) => (float)((float)(world + offset) / CellSize);

        /// <summary>The cell holding a world coordinate, computed as <see cref="GridCoord"/>.</summary>
        private int CellOf(float world, float offset) => SimMath.FloorToInt(GridCoord(world, offset));

        private bool IsStaticCellWalkable(int cellX, int cellY)
        {
            if (cellX < 0 || cellX >= Width || cellY < 0 || cellY >= Height) return false;
            return StaticGrid == null || StaticGrid.IsCellWalkable(cellX, cellY);
        }

        /// <summary>
        /// Thread-safe query method for cognitive agents to find entities in a radius.
        /// </summary>
        public void GetEntitiesInRange(Vec2 position, float radius, List<EntitySnapshot> results)
        {
            float offsetX = (Width * CellSize) * 0.5f;
            float offsetY = (Height * CellSize) * 0.5f;

            int minX = SimMath.FloorToInt((position.X - radius + offsetX) / CellSize);
            int maxX = SimMath.FloorToInt((position.X + radius + offsetX) / CellSize);
            int minY = SimMath.FloorToInt((position.Y - radius + offsetY) / CellSize);
            int maxY = SimMath.FloorToInt((position.Y + radius + offsetY) / CellSize);

            float sqrRadius = radius * radius;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (x < 0 || x >= Width || y < 0 || y >= Height) continue;
                    
                    int cellIndex = y * Width + x;
                    
                    int count = CellCounts[cellIndex];
                    var cellArray = Grid[cellIndex];

                    for (int i = 0; i < count; i++)
                    {
                        var entity = cellArray[i];
                        
                        // Prevent duplicates if an entity spans multiple cells
                        // A quick check is to ensure we haven't already added it, 
                        // but List.Contains is O(N).
                        // Since this runs on background threads, small O(N) is okay, 
                        // or we could use a HashSet, but that allocates if not pooled.
                        
                        // For now, check distance:
                        float sqrDist = (entity.Position - position).SqrMagnitude;
                        
                        // We account for the entity's radius in the overlap
                        float totalRadius = radius + entity.Radius;

                        if (sqrDist <= totalRadius * totalRadius)
                        {
                            // Avoid duplicates (since entity could be in multiple cells)
                            bool exists = false;
                            for (int r = 0; r < results.Count; r++)
                            {
                                if (results[r].Id == entity.Id)
                                {
                                    exists = true;
                                    break;
                                }
                            }

                            if (!exists)
                            {
                                results.Add(entity);
                            }
                        }
                    }
                }
            }
        }
    }
}
