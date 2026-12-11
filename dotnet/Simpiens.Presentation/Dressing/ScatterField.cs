using System;
using System.Collections.Generic;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>A piece of scatter (L.4): where it lies, its cell, its ground, class and variant, whether it is mirrored, and its zone.</summary>
    public readonly struct ScatterPiece
    {
        public ScatterPiece(Vec2 at, int cellX, int cellY, GroundKind kind, ScatterClass scatter, byte variant, bool flip, byte sector)
        {
            At = at;
            CellX = cellX;
            CellY = cellY;
            Kind = kind;
            Class = scatter;
            Variant = variant;
            Flip = flip;
            Sector = sector;
        }

        public Vec2 At { get; }
        public int CellX { get; }
        public int CellY { get; }
        public GroundKind Kind { get; }
        public ScatterClass Class { get; }
        public byte Variant { get; }
        public bool Flip { get; }
        public byte Sector { get; }
    }

    /// <summary>
    /// Where the scatter lies (Epic PLACES plan 4, L.4), from the map alone: for each zone whose ground's row is live, its classes in the
    /// row's order, each by dart throwing over the zone's free cells (its ground less the clear mask) on a stream of the map's salt.
    /// <list type="bullet">
    /// <item>A dart is kept only if a slow noise allows its class's patches there.</item>
    /// <item>Away from a wall, a class pulled to walls keeps fewer darts.</item>
    /// <item>A dart is kept only beyond its class's spacing from its own kind and beyond its clearance from every piece placed before it.</item>
    /// </list>
    /// So small things lie dense and big things sparse, nothing lies on another, and no two screens repeat. The same map scatters the same.
    /// </summary>
    public static class ScatterField
    {
        /// <summary>Darts thrown for each piece a class wants, before it gives up on its patch.</summary>
        public const int Tries = 14;

        /// <summary>The patches' noise lattice, in half units.</summary>
        public const int PatchScale = 7;

        /// <summary>How far scatter keeps from any set piece in its zone, in world units (L.7).</summary>
        public const float LandmarkClearance = 1.0f;

        /// <summary>
        /// The scatter of <paramref name="tiles"/>' map, kept off <paramref name="mask"/>'s clear cells, on <paramref name="salt"/>. With
        /// <paramref name="everyKind"/>, every ground's scatter is placed, live or under review (the review sheet's swatches).
        /// </summary>
        public static List<ScatterPiece> Place(MapTileLayer tiles, ClearMask mask, uint salt, bool everyKind = false)
        {
            var map = tiles.Map;
            var pieces = new List<ScatterPiece>();
            var free = new Dictionary<byte, List<(int X, int Y)>>();
            foreach (var tile in tiles.Tiles) // in tile order: rows of floor
            {
                if (tile.Kind != TileKind.Floor || !mask.IsGround(tile.X, tile.Y) || mask.IsClear(tile.X, tile.Y)) continue;
                byte sector = mask.SectorOf(tile.X, tile.Y);
                if (!free.TryGetValue(sector, out var cells)) free[sector] = cells = new List<(int X, int Y)>();
                cells.Add((tile.X, tile.Y));
            }
            foreach (var sector in map.Sectors)
            {
                var ground = map.GroundOf(sector.Id);
                var row = DressingTable.Get(ground.Kind);
                if (row == null || (!row.Live && !everyKind) || !free.TryGetValue(sector.Id, out var cells)) continue;
                var near = new Dictionary<long, List<int>>(); // the pieces of this zone by the unit cell they lie in
                for (int r = 0; r < row.Scatter.Count; r++)
                {
                    var rule = row.Scatter[r];
                    var look = ScatterSprites.LookOf(ground.Kind, rule.Class);
                    if (look == null) continue;
                    int target = (cells.Count * rule.PerHundred * ground.Density + 5000) / 10000;
                    uint stream = salt ^ DressingKit.Hash(sector.Id, (int)rule.Class, 0x5CA7u);
                    var dice = new DressingKit.Dice(stream);
                    int first = pieces.Count, placed = 0;
                    for (int dart = 0; dart < target * Tries && placed < target; dart++)
                    {
                        var (cx, cy) = cells[dice.Below(cells.Count)];
                        float ox = (dice.Below(901) - 450) / 1000f, oy = (dice.Below(901) - 450) / 1000f;
                        var at = tiles.CellCentre(cx, cy) + new Vec2(ox, oy);
                        byte variant = (byte)dice.Below(look.Value.Variants);
                        bool flip = dice.Chance(50);
                        if (rule.Cluster > 0 && DressingKit.Noise(SimMath.FloorToInt(at.X * 2f), SimMath.FloorToInt(at.Y * 2f), PatchScale, stream ^ 0xC1u) < rule.Cluster * 2) continue;
                        if (rule.WallPull > 0 && !BesideAWall(tiles, cx, cy) && dice.Below(100) < rule.WallPull) continue;
                        if (NearLandmark(map.Landmarks, sector.Id, at)) continue;
                        if (TooClose(pieces, near, first, at, rule)) continue;
                        var key = Key(SimMath.FloorToInt(at.X), SimMath.FloorToInt(at.Y));
                        if (!near.TryGetValue(key, out var bucket)) near[key] = bucket = new List<int>();
                        bucket.Add(pieces.Count);
                        pieces.Add(new ScatterPiece(at, cx, cy, ground.Kind, rule.Class, variant, flip, sector.Id));
                        placed++;
                    }
                }
            }
            return pieces;
        }

        /// <summary>Whether a wall or rock stands beside cell (<paramref name="x"/>, <paramref name="y"/>), corners included.</summary>
        private static bool BesideAWall(MapTileLayer tiles, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && !tiles.IsFloor(x + dx, y + dy)) return true;
            return false;
        }

        /// <summary>Whether a piece already placed lies within the rule's spacing (its own class, from <paramref name="first"/> on) or clearance (one placed before).</summary>
        private static bool TooClose(List<ScatterPiece> pieces, Dictionary<long, List<int>> near, int first, Vec2 at, in ScatterRule rule)
        {
            int reach = SimMath.CeilToInt(SimMath.Max(rule.Spacing, rule.Clearance));
            int ux = SimMath.FloorToInt(at.X), uy = SimMath.FloorToInt(at.Y);
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (!near.TryGetValue(Key(ux + dx, uy + dy), out var bucket)) continue;
                    foreach (int i in bucket)
                    {
                        float limit = i >= first ? rule.Spacing : rule.Clearance;
                        if (Vec2.Distance(pieces[i].At, at) < limit) return true;
                    }
                }
            return false;
        }

        private static bool NearLandmark(IReadOnlyList<LandmarkDefinition> landmarks, byte sector, Vec2 at)
        {
            for (int i = 0; i < landmarks.Count; i++)
            {
                if (landmarks[i].SectorId == sector && Vec2.Distance(landmarks[i].Position, at) < LandmarkClearance) return true;
            }
            return false;
        }

        private static long Key(int x, int y) => ((long)x << 32) | (uint)y;
    }
}
