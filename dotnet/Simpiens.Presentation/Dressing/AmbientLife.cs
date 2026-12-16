using System;
using System.Collections.Generic;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>
    /// The floor's ambient life (Epic PLACES plan 4, L.6; the living floor's sixth layer): a pure function of the map and the scene's time,
    /// so a render at a time is the same on every run, and the simulation never sees it.
    /// <list type="bullet">
    /// <item><b>The wind:</b> a slow wave crossing the map from west to east. Each swaying plant plays its frames (straight, right, straight,
    /// left) at <see cref="SwayFramesPerSecond"/> from the wave's time where it stands, so the floor sways in ripples, not in step.</item>
    /// <item><b>Motes</b> over each live ground's free cells: specks of its colour drifting with the wind and fading in and out on a long
    /// loop. A drip falls instead, and a glint twinkles where it is.</item>
    /// <item><b>Smoke</b> from each hearth: puffs rising, growing and fading, one after another, leaning with the wind.</item>
    /// </list>
    /// Calm by rule: every loop is seconds long (Slynyrd: too fast and it feels like noise), and everything is hidden by the fog over an
    /// uncharted zone, as what stands there is.
    /// </summary>
    public sealed class AmbientLife
    {
        /// <summary>A swaying plant's frames a second: four frames, so a sway every few seconds.</summary>
        public const float SwayFramesPerSecond = 1.25f;

        /// <summary>The wind's wave: its seconds a unit of the map, west to east, and the sway's whole loop in seconds.</summary>
        public const float WindSecondsPerUnit = 0.22f, SwayLoopSeconds = 4f / SwayFramesPerSecond;

        /// <summary>Motes a hundred free cells, and a mote's loop in seconds (at least, and the most past it).</summary>
        public const int MotesPerHundred = 9;
        public const float MoteSeconds = 6f, MoteSecondsSpread = 4f;

        /// <summary>How far a mote drifts with the wind over its loop, and how high it floats, in world units.</summary>
        public const float MoteDrift = 0.8f, MoteLow = 0.35f, MoteHigh = 1.2f;

        /// <summary>A puff's rise in seconds, how many rise at once, how high they go and how far the wind leans them, in world units.</summary>
        public const float SmokeSeconds = 3.6f, SmokeFrom = 0.55f, SmokeRise = 1.9f, SmokeLean = 0.55f;
        public const int Puffs = 4;

        /// <summary>A mote's strongest alpha: specks in the air, never as loud as what stands on the floor.</summary>
        public const float MoteAlpha = 0.8f, SmokeAlpha = 0.85f;

        /// <summary>A mote: where its loop starts, its ground, where in its loop it begins, its loop's length, its height and its shape.</summary>
        public readonly struct Mote
        {
            public Mote(Vec2 anchor, GroundKind kind, float phase, float period, float height, byte variant)
            {
                Anchor = anchor;
                Kind = kind;
                Phase = phase;
                Period = period;
                Height = height;
                Variant = variant;
            }

            public Vec2 Anchor { get; }
            public GroundKind Kind { get; }
            public float Phase { get; }
            public float Period { get; }
            public float Height { get; }
            public byte Variant { get; }
        }

        private readonly List<Mote> _motes = new List<Mote>();
        private readonly List<(Vec2 At, float Phase)> _chimneys = new List<(Vec2 At, float Phase)>();
        private ArtCatalog _catalog;
        private ArtId[] _moteArt; // per mote
        private readonly ArtId[] _smokeArt = new ArtId[AmbientSprites.SmokeSizes];

        private AmbientLife()
        {
        }

        /// <summary>The motes, for tests and tools.</summary>
        public IReadOnlyList<Mote> Motes => _motes;

        /// <summary>Where smoke rises: each hearth.</summary>
        public IReadOnlyList<(Vec2 At, float Phase)> Chimneys => _chimneys;

        /// <summary>
        /// The ambient life of <paramref name="tiles"/>' map: motes over the free cells (<paramref name="mask"/>) of every live ground (every
        /// ground with <paramref name="everyKind"/>), on <paramref name="salt"/>; smoke over each hearth.
        /// </summary>
        public static AmbientLife Build(MapTileLayer tiles, ClearMask mask, uint salt, bool everyKind = false)
        {
            var life = new AmbientLife();
            var map = tiles.Map;
            foreach (var sector in map.Sectors)
            {
                var kind = map.GroundOf(sector.Id).Kind;
                var row = DressingTable.Get(kind);
                if (row == null || (!row.Live && !everyKind)) continue;
                var cells = new List<(int X, int Y)>();
                foreach (var tile in tiles.Tiles)
                    if (tile.Kind == TileKind.Floor && mask.SectorOf(tile.X, tile.Y) == sector.Id && mask.IsGround(tile.X, tile.Y)) cells.Add((tile.X, tile.Y));
                if (cells.Count == 0) continue;
                var dice = new DressingKit.Dice(salt ^ DressingKit.Hash(sector.Id, 0, 0xA1B1u));
                int count = (cells.Count * MotesPerHundred + 50) / 100;
                for (int m = 0; m < count; m++)
                {
                    var (cx, cy) = cells[dice.Below(cells.Count)];
                    var anchor = tiles.CellCentre(cx, cy) + new Vec2((dice.Below(901) - 450) / 1000f, (dice.Below(901) - 450) / 1000f);
                    float period = MoteSeconds + MoteSecondsSpread * dice.Below(1001) / 1000f;
                    float phase = period * dice.Below(1000) / 1000f;
                    float height = MoteLow + (MoteHigh - MoteLow) * dice.Below(1001) / 1000f;
                    life._motes.Add(new Mote(anchor, kind, phase, period, height, (byte)dice.Below(AmbientSprites.MoteVariants)));
                }
            }
            foreach (var poi in map.Pois)
                if (poi.Kind == PoiKind.Hearth) life._chimneys.Add((poi.Position, SmokeSeconds * (DressingKit.Hash((int)(poi.Position.X * 4f), (int)(poi.Position.Y * 4f), salt) % 1000) / 1000f));
            return life;
        }

        /// <summary>
        /// Where in its sway's loop a plant at <paramref name="at"/> is at the scene's time 0: the wind's wave reaches it later the further east
        /// it stands, so a field of plants ripples. Never negative, so a frame is always found forward.
        /// </summary>
        public static float SwayOffset(Vec2 at) => Positive(-at.X * WindSecondsPerUnit, SwayLoopSeconds);

        private static float Positive(float value, float period)
        {
            float r = value % period;
            return r < 0f ? r + period : r;
        }

        /// <summary>Resolves the art in <paramref name="catalog"/>, unless it is the one resolved.</summary>
        public void Resolve(ArtCatalog catalog)
        {
            if (ReferenceEquals(catalog, _catalog)) return;
            _catalog = catalog;
            _moteArt = new ArtId[_motes.Count];
            for (int i = 0; i < _motes.Count; i++) _moteArt[i] = catalog.Id(ArtKeys.Mote(_motes[i].Kind, _motes[i].Variant));
            for (int s = 0; s < _smokeArt.Length; s++) _smokeArt[s] = catalog.Id(ArtKeys.Smoke(s));
        }

        /// <summary>Adds the motes and the smoke at <paramref name="viewSeconds"/> through <paramref name="pen"/>, hidden by the fog where it covers them.</summary>
        public void Draw(ScenePen pen, FogOfWar fog, float viewSeconds)
        {
            int before = pen.Items.Count;
            DrawAll(pen, fog, viewSeconds);
            LastDrawn = pen.Items.Count - before;
        }

        /// <summary>How many items the last <see cref="Draw"/> added.</summary>
        public int LastDrawn { get; private set; }

        private void DrawAll(ScenePen pen, FogOfWar fog, float viewSeconds)
        {
            for (int i = 0; i < _motes.Count; i++)
            {
                var mote = _motes[i];
                float u = Positive(viewSeconds + mote.Phase, mote.Period) / mote.Period; // 0 .. 1 through its loop
                var at = mote.Anchor;
                float height = mote.Height, alpha = 4f * u * (1f - u) * MoteAlpha;
                switch (mote.Kind)
                {
                    case GroundKind.Damp: // a drip falls from its height to the floor, and is gone
                        height = mote.Height * (1f - u);
                        alpha = MoteAlpha * (u < 0.9f ? 1f : (1f - u) * 10f);
                        break;
                    case GroundKind.Crystal: // a glint twinkles where it is
                        alpha = MoteAlpha * (u < 0.15f ? 1f - MathF.Abs(u - 0.075f) / 0.075f : 0f);
                        break;
                    default: // dust, spores, pollen: drift with the wind, rising a little
                        at += new Vec2(MoteDrift * (u - 0.5f), 0.12f * MathF.Sin(6.2831855f * (u * 2f + mote.Phase)));
                        height += 0.3f * u;
                        break;
                }
                AddFloating(pen, fog, viewSeconds, _moteArt[i], at, height, alpha);
            }
            for (int c = 0; c < _chimneys.Count; c++)
            {
                var (at, phase) = _chimneys[c];
                for (int p = 0; p < Puffs; p++)
                {
                    float u = Positive(viewSeconds + phase + p * SmokeSeconds / Puffs, SmokeSeconds) / SmokeSeconds;
                    int size = Math.Min(AmbientSprites.SmokeSizes - 1, (int)(u * AmbientSprites.SmokeSizes));
                    float alpha = SmokeAlpha * (1f - u) * MathF.Min(1f, u * 8f);
                    AddFloating(pen, fog, viewSeconds, _smokeArt[size], at + new Vec2(SmokeLean * u, 0f), SmokeFrom + SmokeRise * u, alpha);
                }
            }
        }

        /// <summary>A piece in the air at <paramref name="height"/> over <paramref name="at"/>, at <paramref name="alpha"/>, among the props by depth.</summary>
        private void AddFloating(ScenePen pen, FogOfWar fog, float viewSeconds, ArtId art, Vec2 at, float height, float alpha)
        {
            float shown = fog.Visibility(at, viewSeconds) * alpha;
            if (shown <= 0.02f) return;
            ref var item = ref pen.Add(DrawRole.Prop, pen.Projection.Depth(at, height), _catalog.Piece(art, 0f), at, new Rgba32(255, 255, 255, (byte)SimMath.RoundToInt(SimMath.Clamp01(shown) * 255f)));
            item.Z = height;
        }
    }
}
