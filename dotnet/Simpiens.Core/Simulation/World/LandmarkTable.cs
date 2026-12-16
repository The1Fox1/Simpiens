using System;
using System.Collections.Generic;

namespace Simpiens.Simulation.World
{
    /// <summary>
    /// A kind of set piece on the outpost floor (Epic PLACES plan 4, L.7; the living floor's fifth layer): a hand-drawn landmark placed
    /// on a zone's ground that blocks nothing and carries no simulation state. Never reuse a value.
    /// </summary>
    public enum LandmarkKind : byte
    {
        None = 0,
        Well = 1,
        Wheelbarrow = 2,
        MineCart = 3,
        CollapsedTimber = 4,
        MossyStump = 5,
        RuinPillar = 6,
        Waystone = 7,
        DrainGrate = 8,
        CrystalSpire = 9,
        TimberStack = 10,
        WeaponRack = 11,
        FallenStatue = 12,
    }

    /// <summary>
    /// One landmark kind's row (Epic PLACES plan 4, L.7): its words, footprint in world units, whether it stands among the props or lies
    /// flat on the floor, its optional night light, and its art key (kebab-case under <c>landmark/</c>).
    /// </summary>
    public sealed class LandmarkKindDefinition
    {
        public LandmarkKindDefinition(LandmarkKind kind, string word, string title, float width, float depth, bool stands,
            float lightRadius, Rgba lightColour, string artKey)
        {
            Kind = kind;
            Word = word;
            Title = title;
            Width = width;
            Depth = depth;
            Stands = stands;
            LightRadius = lightRadius;
            LightColour = lightColour;
            ArtKey = artKey;
        }

        public LandmarkKind Kind { get; }
        public string Word { get; }
        public string Title { get; }
        public float Width { get; }
        public float Depth { get; }
        public bool Stands { get; }
        public float LightRadius { get; }
        public Rgba LightColour { get; }
        public bool Lights => LightRadius > 0f;
        public string ArtKey { get; }

        public override string ToString() => Kind.ToString();
    }

    /// <summary>
    /// The set pieces as a table (Epic PLACES plan 4, L.7). Static and immutable. A new kind is a <see cref="LandmarkKind"/> value, a row
    /// here, and its hand-drawn sprite in <c>LandmarkSprites</c>.
    /// </summary>
    public static class LandmarkTable
    {
        private static readonly Rgba CrystalGlow = new Rgba(0.45f, 0.88f, 0.96f);

        private static readonly LandmarkKindDefinition[] ById = Build();

        private static LandmarkKindDefinition[] Build()
        {
            var none = default(Rgba);
            var rows = new[]
            {
                new LandmarkKindDefinition(LandmarkKind.Well, "stone well", "Stone Well", 1.5f, 1.5f, stands: true, 0f, none, "well"),
                new LandmarkKindDefinition(LandmarkKind.Wheelbarrow, "wheelbarrow", "Wheelbarrow", 1.4f, 1.0f, stands: true, 0f, none, "wheelbarrow"),
                new LandmarkKindDefinition(LandmarkKind.MineCart, "mine cart", "Mine Cart", 1.5f, 1.2f, stands: true, 0f, none, "mine-cart"),
                new LandmarkKindDefinition(LandmarkKind.CollapsedTimber, "collapsed timber", "Collapsed Timber", 1.6f, 1.2f, stands: true, 0f, none, "collapsed-timber"),
                new LandmarkKindDefinition(LandmarkKind.MossyStump, "mossy stump", "Mossy Stump", 1.2f, 1.2f, stands: true, 0f, none, "mossy-stump"),
                new LandmarkKindDefinition(LandmarkKind.RuinPillar, "ruin pillar", "Ruin Pillar", 1.2f, 1.2f, stands: true, 0f, none, "ruin-pillar"),
                new LandmarkKindDefinition(LandmarkKind.Waystone, "waystone", "Waystone", 1.1f, 1.1f, stands: true, 0f, none, "waystone"),
                new LandmarkKindDefinition(LandmarkKind.DrainGrate, "drain grate", "Drain Grate", 1.5f, 0.9f, stands: false, 0f, none, "drain-grate"),
                new LandmarkKindDefinition(LandmarkKind.CrystalSpire, "crystal spire", "Crystal Spire", 1.2f, 1.2f, stands: true, 2.5f, CrystalGlow, "crystal-spire"),
                new LandmarkKindDefinition(LandmarkKind.TimberStack, "timber stack", "Timber Stack", 1.5f, 1.1f, stands: true, 0f, none, "timber-stack"),
                new LandmarkKindDefinition(LandmarkKind.WeaponRack, "weapon rack", "Weapon Rack", 1.4f, 1.0f, stands: true, 0f, none, "weapon-rack"),
                new LandmarkKindDefinition(LandmarkKind.FallenStatue, "fallen statue", "Fallen Statue", 1.6f, 1.2f, stands: true, 0f, none, "fallen-statue"),
            };
            int capacity = 0;
            foreach (var row in rows) capacity = Math.Max(capacity, (int)row.Kind + 1);
            var byId = new LandmarkKindDefinition[capacity];
            foreach (var row in rows)
            {
                if (row.Kind == LandmarkKind.None) throw new ArgumentException("A landmark row needs a kind.");
                if (byId[(int)row.Kind] != null) throw new ArgumentException($"Two rows for {row.Kind}.");
                byId[(int)row.Kind] = row;
            }
            return byId;
        }

        /// <summary>The row of <paramref name="kind"/>, or null for None or an unknown kind.</summary>
        public static LandmarkKindDefinition Get(LandmarkKind kind) => (int)kind < ById.Length ? ById[(int)kind] : null;

        /// <summary>Every row, in kind order.</summary>
        public static IReadOnlyList<LandmarkKindDefinition> All { get; } = Array.FindAll(ById, r => r != null);
    }

    /// <summary>
    /// A set piece placed on the map (Epic PLACES plan 4, L.7): presentation-only map data that blocks nothing and isn't part of the save's
    /// fingerprint.
    /// </summary>
    public readonly struct LandmarkDefinition
    {
        public readonly string Key;
        public readonly LandmarkKind Kind;
        public readonly Vec2 Position;
        public readonly byte SectorId;
        public readonly bool Flip;

        public LandmarkDefinition(string key, LandmarkKind kind, Vec2 position, byte sectorId, bool flip = false)
        {
            Key = key;
            Kind = kind;
            Position = position;
            SectorId = sectorId;
            Flip = flip;
        }

        /// <summary>The kind's row from <see cref="LandmarkTable"/>.</summary>
        public LandmarkKindDefinition Row => LandmarkTable.Get(Kind);
    }
}
