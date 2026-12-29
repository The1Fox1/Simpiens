using System;
using System.Collections.Generic;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>
    /// Presentation-only 3-species ambient fauna layer alongside <see cref="AmbientLife"/> (Epic LIFE-3, L8.4, Q6, A4):
    /// <list type="bullet">
    /// <item><b>Garden fireflies:</b> warm golden-green specks drifting lazily over Garden cells during dusk/night (18:00-05:59).</item>
    /// <item><b>Lamp moths:</b> tiny pale moths fluttering around lit building wall lanterns at night (20:00-05:59).</item>
    /// <item><b>Outskirt mice:</b> restrained tiny wall-edge scuttles along rocky/dirt outskirt walls (non-pickable, 0 collisions).</item>
    /// </list>
    /// Pure deterministic function of map, <c>viewSeconds</c>, and simulation clock hour; strictly fog-gated, zero saved state,
    /// zero collisions, and zero steady-frame allocations.
    /// </summary>
    public sealed class AmbientFauna
    {
        public const int MaxFireflies = 7;
        public const int MothsPerLamp = 2;
        public const int MaxMice = 5;

        public const float FireflyPeriodMin = 7f, FireflyPeriodSpread = 4f;
        public const float MothPeriodMin = 2.4f, MothPeriodSpread = 1.6f;
        public const float MousePeriodMin = 11f, MousePeriodSpread = 5f;
        public const float MouseScuttleShare = 0.20f; // tucked away 80% of the time; brief dart along wall

        public readonly struct Firefly
        {
            public readonly Vec2 Anchor;
            public readonly float Phase;
            public readonly float Period;
            public readonly float Height;
            public readonly float DriftX;
            public readonly float DriftY;

            public Firefly(Vec2 anchor, float phase, float period, float height, float driftX, float driftY)
            {
                Anchor = anchor;
                Phase = phase;
                Period = period;
                Height = height;
                DriftX = driftX;
                DriftY = driftY;
            }
        }

        public readonly struct LampMoth
        {
            public readonly Vec2 Lamp;
            public readonly int SlotIndex;
            public readonly float Phase;
            public readonly float Period;
            public readonly float Radius;
            public readonly float Height;
            public readonly bool Clockwise;

            public LampMoth(Vec2 lamp, int slotIndex, float phase, float period, float radius, float height, bool clockwise)
            {
                Lamp = lamp;
                SlotIndex = slotIndex;
                Phase = phase;
                Period = period;
                Radius = radius;
                Height = height;
                Clockwise = clockwise;
            }
        }

        public readonly struct OutskirtMouse
        {
            public readonly Vec2 Start;
            public readonly Vec2 End;
            public readonly float Phase;
            public readonly float Period;

            public OutskirtMouse(Vec2 start, Vec2 end, float phase, float period)
            {
                Start = start;
                End = end;
                Phase = phase;
                Period = period;
            }
        }

        private readonly MapDefinition _map;
        private readonly Firefly[] _fireflies;
        private readonly LampMoth[] _moths;
        private readonly OutskirtMouse[] _mice;

        private ArtCatalog _catalog;
        private ArtId _fireflyArt;
        private ArtId _mothArt;
        private ArtId _mouseArt;

        private AmbientFauna(MapDefinition map, Firefly[] fireflies, LampMoth[] moths, OutskirtMouse[] mice)
        {
            _map = map;
            _fireflies = fireflies;
            _moths = moths;
            _mice = mice;
        }

        public IReadOnlyList<Firefly> Fireflies => _fireflies;
        public IReadOnlyList<LampMoth> Moths => _moths;
        public IReadOnlyList<OutskirtMouse> Mice => _mice;

        /// <summary>How many fauna items the last <see cref="Draw"/> emitted.</summary>
        public int LastDrawn { get; private set; }

        /// <summary>True when Garden fireflies are active (dusk &amp; night: 18:00-05:59).</summary>
        public static bool AreFirefliesActive(int hour) => hour >= 18 || hour < 6;

        /// <summary>True when lamp moths are active (night: 20:00-05:59).</summary>
        public static bool AreMothsActive(int hour) => hour >= 20 || hour < 6;

        /// <summary>Builds the deterministic fauna roster once per map from tile geometry, decor lamps, and wall edges.</summary>
        public static AmbientFauna Build(MapTileLayer tiles, ClearMask mask, uint salt)
        {
            var map = tiles.Map;
            var dice = new DressingKit.Dice(salt ^ 0xFA04A11u);

            // 1. Garden fireflies on free Garden floor cells
            var gardenCells = new List<(int X, int Y)>(32);
            var outskirtWallCells = new List<(int X, int Y, int Dx, int Dy)>(32);

            // Fast lookup for floor walkability when building short mouse runs along wall edges
            var floorSet = new HashSet<long>(tiles.Tiles.Count);
            for (int i = 0; i < tiles.Tiles.Count; i++)
                if (tiles.Tiles[i].Kind == TileKind.Floor) floorSet.Add(CellKey(tiles.Tiles[i].X, tiles.Tiles[i].Y));

            for (int i = 0; i < tiles.Tiles.Count; i++)
            {
                var tile = tiles.Tiles[i];
                if (tile.Kind != TileKind.Floor) continue;
                byte secId = mask.SectorOf(tile.X, tile.Y);
                var ground = map.GroundOf(secId).Kind;
                if (ground == GroundKind.Garden && mask.IsGround(tile.X, tile.Y))
                {
                    gardenCells.Add((tile.X, tile.Y));
                }
                else if (ground == GroundKind.Rubble || ground == GroundKind.Dirt)
                {
                    // Wall-adjacent floor cell with an open parallel run of 2 floor cells along the wall
                    bool northWall = !floorSet.Contains(CellKey(tile.X, tile.Y + 1));
                    bool southWall = !floorSet.Contains(CellKey(tile.X, tile.Y - 1));
                    bool eastWall = !floorSet.Contains(CellKey(tile.X + 1, tile.Y));
                    bool westWall = !floorSet.Contains(CellKey(tile.X - 1, tile.Y));
                    if ((northWall || southWall) && floorSet.Contains(CellKey(tile.X + 1, tile.Y)) && floorSet.Contains(CellKey(tile.X + 2, tile.Y)))
                        outskirtWallCells.Add((tile.X, tile.Y, 1, 0));
                    else if ((eastWall || westWall) && floorSet.Contains(CellKey(tile.X, tile.Y + 1)) && floorSet.Contains(CellKey(tile.X, tile.Y + 2)))
                        outskirtWallCells.Add((tile.X, tile.Y, 0, 1));
                }
            }

            var fireflies = new List<Firefly>(MaxFireflies);
            if (gardenCells.Count > 0)
            {
                int count = Math.Min(MaxFireflies, Math.Max(3, gardenCells.Count / 14));
                for (int i = 0; i < count; i++)
                {
                    var (cx, cy) = gardenCells[dice.Below(gardenCells.Count)];
                    var anchor = tiles.CellCentre(cx, cy) + new Vec2((dice.Below(601) - 300) / 1000f, (dice.Below(601) - 300) / 1000f);
                    float period = FireflyPeriodMin + FireflyPeriodSpread * dice.Below(1001) / 1000f;
                    float phase = period * dice.Below(1000) / 1000f;
                    float height = 0.42f + 0.55f * dice.Below(1001) / 1000f;
                    float dx = 0.45f + 0.45f * dice.Below(1001) / 1000f;
                    float dy = 0.25f + 0.35f * dice.Below(1001) / 1000f;
                    fireflies.Add(new Firefly(anchor, phase, period, height, dx, dy));
                }
            }

            // 2. Lamp moths track every decor slot so lamps placed or removed live update moths without rebuilding.
            // Initially-lit slots draw from `dice` and unlit slots from a separate stream so outskirt mice keep their RNG order.
            var moths = new List<LampMoth>(8);
            var unlitMothDice = new DressingKit.Dice(salt ^ 0xFA04B22u);
            var slots = map.DecorSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                var row = DecorTable.Get(slots[i].Piece);
                bool startsLit = row != null && row.Lights;
                for (int m = 0; m < MothsPerLamp; m++)
                {
                    float period, phase, radius, height;
                    if (startsLit)
                    {
                        period = MothPeriodMin + MothPeriodSpread * dice.Below(1001) / 1000f;
                        phase = period * dice.Below(1000) / 1000f;
                        radius = 0.32f + 0.28f * dice.Below(1001) / 1000f;
                        height = 0.90f + 0.45f * dice.Below(1001) / 1000f;
                    }
                    else
                    {
                        period = MothPeriodMin + MothPeriodSpread * unlitMothDice.Below(1001) / 1000f;
                        phase = period * unlitMothDice.Below(1000) / 1000f;
                        radius = 0.32f + 0.28f * unlitMothDice.Below(1001) / 1000f;
                        height = 0.90f + 0.45f * unlitMothDice.Below(1001) / 1000f;
                    }
                    moths.Add(new LampMoth(slots[i].Position, i, phase, period, radius, height, (m & 1) == 0));
                }
            }

            // 3. Darting outskirt mice along rocky/dirt wall edges (spread out, restrained)
            var mice = new List<OutskirtMouse>(MaxMice);
            if (outskirtWallCells.Count > 0)
            {
                int attempts = Math.Min(outskirtWallCells.Count * 2, 40);
                for (int a = 0; a < attempts && mice.Count < MaxMice; a++)
                {
                    var (cx, cy, dx, dy) = outskirtWallCells[dice.Below(outskirtWallCells.Count)];
                    var start = tiles.CellCentre(cx, cy);
                    bool tooClose = false;
                    for (int k = 0; k < mice.Count; k++)
                        if ((mice[k].Start - start).SqrMagnitude < 16f) { tooClose = true; break; }
                    if (tooClose) continue;
                    var end = tiles.CellCentre(cx + dx * 2, cy + dy * 2);
                    float period = MousePeriodMin + MousePeriodSpread * dice.Below(1001) / 1000f;
                    // Start phase inside tucked-away interval [0.35..0.75] so viewSeconds==0 renders stay calm
                    float phase = period * (0.35f + 0.40f * dice.Below(1000) / 1000f);
                    mice.Add(new OutskirtMouse(start, end, phase, period));
                }
            }

            return new AmbientFauna(map, fireflies.ToArray(), moths.ToArray(), mice.ToArray());
        }

        public void Resolve(ArtCatalog catalog)
        {
            if (ReferenceEquals(catalog, _catalog)) return;
            _catalog = catalog;
            _fireflyArt = catalog.Id(ArtKeys.FaunaFirefly);
            _mothArt = catalog.Id(ArtKeys.FaunaMoth);
            _mouseArt = catalog.Id(ArtKeys.FaunaMouse);
        }

        /// <summary>Computes a firefly's current position and pulse intensity (0..1) for night accent glow; false if off-cycle.</summary>
        public bool TryFireflyState(int index, float viewSeconds, int hour, out Vec2 at, out float height, out float pulse)
        {
            at = default;
            height = 0f;
            pulse = 0f;
            if (!AreFirefliesActive(hour) || (uint)index >= (uint)_fireflies.Length) return false;
            ref readonly var f = ref _fireflies[index];
            float u = Positive(viewSeconds + f.Phase, f.Period) / f.Period;
            float angle = u * 6.2831855f;
            at = new Vec2(
                f.Anchor.X + MathF.Sin(angle) * f.DriftX,
                f.Anchor.Y + MathF.Sin(angle * 2f) * f.DriftY);
            height = f.Height + 0.14f * MathF.Cos(angle);
            pulse = 0.25f + 0.65f * (0.5f + 0.5f * MathF.Sin(angle * 2f + f.Phase));
            return true;
        }

        /// <summary>Emits active, fog-visible fauna items through <paramref name="pen"/> with zero allocations.</summary>
        public void Draw(ScenePen pen, FogOfWar fog, float viewSeconds, long tick, MapDefinition map = null, WorldViewFrame frame = null)
        {
            int before = pen.Items.Count;
            if (_catalog != null)
            {
                int hour = DayClock.HourOfDay(tick);
                DrawFireflies(pen, fog, viewSeconds, hour);
                DrawMoths(pen, fog, viewSeconds, hour, map ?? _map, frame);
                DrawMice(pen, fog, viewSeconds);
            }
            LastDrawn = pen.Items.Count - before;
        }

        private void DrawFireflies(ScenePen pen, FogOfWar fog, float viewSeconds, int hour)
        {
            if (_fireflyArt.IsNone || !AreFirefliesActive(hour)) return;
            for (int i = 0; i < _fireflies.Length; i++)
            {
                if (!TryFireflyState(i, viewSeconds, hour, out var at, out float height, out float pulse)) continue;
                float shown = fog.Visibility(at, viewSeconds) * pulse;
                if (shown <= 0.02f) continue;
                ref var item = ref pen.Add(DrawRole.Prop, pen.Projection.Depth(at, height), _catalog.Piece(_fireflyArt, viewSeconds + _fireflies[i].Phase),
                    at, new Rgba32(255, 255, 255, (byte)SimMath.RoundToInt(SimMath.Clamp01(shown) * 255f)));
                item.Z = height;
            }
        }

        private void DrawMoths(ScenePen pen, FogOfWar fog, float viewSeconds, int hour, MapDefinition map, WorldViewFrame frame)
        {
            if (_mothArt.IsNone || !AreMothsActive(hour)) return;
            for (int i = 0; i < _moths.Length; i++)
            {
                ref readonly var m = ref _moths[i];
                var piece = frame != null && frame.KnowsDecor
                    ? frame.DecorIn(m.SlotIndex)
                    : (map != null && (uint)m.SlotIndex < (uint)map.DecorSlots.Count ? map.DecorSlots[m.SlotIndex].Piece : DecorKind.None);
                var row = DecorTable.Get(piece);
                if (row == null || !row.Lights) continue;
                float u = Positive(viewSeconds + m.Phase, m.Period) / m.Period;
                float angle = (m.Clockwise ? 1f : -1f) * u * 6.2831855f;
                float r = m.Radius * (0.78f + 0.22f * MathF.Sin(angle * 3f));
                var at = new Vec2(m.Lamp.X + MathF.Cos(angle) * r, m.Lamp.Y + MathF.Sin(angle) * r);
                float shown = fog.Visibility(at, viewSeconds) * 0.85f;
                if (shown <= 0.02f) continue;
                float height = m.Height + 0.12f * MathF.Sin(angle * 2f);
                ref var item = ref pen.Add(DrawRole.Prop, pen.Projection.Depth(at, height), _catalog.Piece(_mothArt, viewSeconds + m.Phase),
                    at, new Rgba32(255, 255, 255, (byte)SimMath.RoundToInt(SimMath.Clamp01(shown) * 255f)));
                item.Z = height;
            }
        }

        private void DrawMice(ScenePen pen, FogOfWar fog, float viewSeconds)
        {
            if (_mouseArt.IsNone) return;
            for (int i = 0; i < _mice.Length; i++)
            {
                ref readonly var m = ref _mice[i];
                float u = Positive(viewSeconds + m.Phase, m.Period) / m.Period;
                if (u >= MouseScuttleShare) continue; // tucked away in wall crack
                float t = u / MouseScuttleShare; // 0..1 across dart
                // Alternate direction every other cycle so the mouse scurries back and forth
                int cycle = (int)MathF.Floor((viewSeconds + m.Phase) / m.Period);
                bool reverse = (cycle & 1) != 0;
                var from = reverse ? m.End : m.Start;
                var to = reverse ? m.Start : m.End;
                var at = from + (to - from) * t;
                float edgeFade = MathF.Min(1f, MathF.Min(t, 1f - t) * 5f);
                float shown = fog.Visibility(at, viewSeconds) * edgeFade * 0.85f;
                if (shown <= 0.02f) continue;
                ref var item = ref pen.Add(DrawRole.Prop, pen.Projection.Depth(at), _catalog.Piece(_mouseArt, viewSeconds + m.Phase),
                    at, new Rgba32(255, 255, 255, (byte)SimMath.RoundToInt(SimMath.Clamp01(shown) * 255f)));
                item.FlipX = pen.Projection.ToView(to).X < pen.Projection.ToView(from).X;
            }
        }

        private static float Positive(float value, float period)
        {
            float r = value % period;
            return r < 0f ? r + period : r;
        }

        private static long CellKey(int x, int y) => ((long)x << 32) | (uint)y;
    }
}
