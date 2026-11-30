using System;

namespace Simpiens.Simulation.Places
{
    /// <summary>
    /// A kind of decor (Epic PLACES plan 4, E.1, D2): what makes a place pleasant to be in and nothing more. Never reuse a value: a
    /// slot's piece is saved by its kind (E.5).
    /// </summary>
    public enum DecorKind : byte
    {
        None = 0,
        Lantern = 1,
        Torch = 2,
        Banner = 3,
        Rug = 4,
        Plant = 5,
        Trophy = 6,
    }

    /// <summary>
    /// Where a piece of decor may stand (D2): on the floor, on a wall, in a corner. A slot is one place (D3, E.2); a kind names
    /// every place it fits.
    /// </summary>
    [Flags]
    public enum DecorPlace : byte
    {
        None = 0,
        Floor = 1,
        Wall = 2,
        Corner = 4,
    }

    /// <summary>
    /// One decor kind's row (Epic PLACES plan 4, E.1, D2): its words; its footprint in world units (width along x, depth along y);
    /// its beauty; its light (a radius in world units and a warm colour, or none: radius 0), which the night's tint opens a disc
    /// round (N.2); where it may stand; and its art key (the kind's name in kebab case). Decor never blocks: nothing walkable
    /// changes when a piece stands or is taken out. Code asks the row.
    /// </summary>
    public sealed class DecorKindDefinition
    {
        public DecorKindDefinition(DecorKind kind, string word, string title, float width, float depth, sbyte beauty, float lightRadius, Rgba lightColour,
            DecorPlace fits, string artKey, bool liesFlat = false)
        {
            LiesFlat = liesFlat;
            Kind = kind;
            Word = word;
            Title = title;
            Width = width;
            Depth = depth;
            Beauty = beauty;
            LightRadius = lightRadius;
            LightColour = lightColour;
            Fits = fits;
            ArtKey = artKey;
        }

        public DecorKind Kind { get; }

        /// <summary>The player's word inside a line: "lantern", "rug".</summary>
        public string Word { get; }

        public string Title { get; }

        /// <summary>Its footprint along x, in world units.</summary>
        public float Width { get; }

        /// <summary>Its footprint along y, in world units.</summary>
        public float Depth { get; }

        /// <summary>How it pleases the eye, -10 to 10 (Epic PLACES, A6): its share of its place's beauty (E.3).</summary>
        public sbyte Beauty { get; }

        /// <summary>How far its light reaches at night, in world units; 0 for a piece that gives none.</summary>
        public float LightRadius { get; }

        /// <summary>Its light's colour (warm), meaningless when <see cref="LightRadius"/> is 0.</summary>
        public Rgba LightColour { get; }

        /// <summary>Whether it gives light at night.</summary>
        public bool Lights => LightRadius > 0f;

        /// <summary>Whether it lies flat on the floor (a rug): drawn under whoever walks over it (E.2), where a piece that stands is sorted by depth.</summary>
        public bool LiesFlat { get; }

        /// <summary>Every place it may stand.</summary>
        public DecorPlace Fits { get; }

        /// <summary>Whether it may stand in a slot at <paramref name="place"/> (one place).</summary>
        public bool FitsIn(DecorPlace place) => place != DecorPlace.None && (Fits & place) == place;

        /// <summary>Its art key's last part: a placed piece is drawn as "decor/" and this.</summary>
        public string ArtKey { get; }

        public override string ToString() => Kind.ToString();
    }

    /// <summary>
    /// The decor kinds, as a table (Epic PLACES plan 4, E.1, D2). Static and immutable, as the furniture table is. A new kind is a
    /// <see cref="DecorKind"/> value and a row here, and its art under its key in both view modes (AGENTS.md "Adding a decor kind").
    /// </summary>
    public static class DecorTable
    {
        /// <summary>A lantern's light: a candle's warm yellow.</summary>
        private static readonly Rgba LanternLight = new Rgba(1f, 0.82f, 0.52f);

        /// <summary>A torch's: redder, a fire's.</summary>
        private static readonly Rgba TorchLight = new Rgba(1f, 0.64f, 0.34f);

        private static readonly DecorKindDefinition[] ById = Build();

        private static DecorKindDefinition[] Build()
        {
            var none = default(Rgba);
            var rows = new[]
            {
                new DecorKindDefinition(DecorKind.Lantern, "lantern", "Lantern", 0.5f, 0.5f, beauty: 2, lightRadius: 3f, LanternLight, DecorPlace.Floor | DecorPlace.Wall | DecorPlace.Corner, "lantern"),
                new DecorKindDefinition(DecorKind.Torch, "torch", "Torch", 0.4f, 0.4f, beauty: 1, lightRadius: 4f, TorchLight, DecorPlace.Wall, "torch"),
                new DecorKindDefinition(DecorKind.Banner, "banner", "Banner", 1f, 0.2f, beauty: 3, lightRadius: 0f, none, DecorPlace.Wall, "banner"),
                new DecorKindDefinition(DecorKind.Rug, "rug", "Rug", 2f, 1.4f, beauty: 3, lightRadius: 0f, none, DecorPlace.Floor, "rug", liesFlat: true),
                new DecorKindDefinition(DecorKind.Plant, "potted plant", "Potted Plant", 0.7f, 0.7f, beauty: 2, lightRadius: 0f, none, DecorPlace.Floor | DecorPlace.Corner, "plant"),
                new DecorKindDefinition(DecorKind.Trophy, "trophy", "Trophy", 0.8f, 0.3f, beauty: 4, lightRadius: 0f, none, DecorPlace.Wall | DecorPlace.Corner, "trophy"),
            };
            int capacity = 0;
            foreach (var row in rows) capacity = Math.Max(capacity, (int)row.Kind + 1);
            var byId = new DecorKindDefinition[capacity];
            foreach (var row in rows)
            {
                if (row.Kind == DecorKind.None) throw new ArgumentException("A decor row needs a kind.");
                if (byId[(int)row.Kind] != null) throw new ArgumentException($"Two rows for {row.Kind}.");
                byId[(int)row.Kind] = row;
            }
            return byId;
        }

        /// <summary>The row of <paramref name="kind"/>, or null for a kind with no row.</summary>
        public static DecorKindDefinition Get(DecorKind kind) => (int)kind < ById.Length ? ById[(int)kind] : null;

        /// <summary>Every row, in kind order.</summary>
        public static System.Collections.Generic.IReadOnlyList<DecorKindDefinition> All { get; } = Array.FindAll(ById, r => r != null);
    }
}
