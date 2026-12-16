using System;
using System.Collections.Generic;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation
{
    /// <summary>
    /// Fog of war on the map (Epic CLIENT M1.3): a port of Unity's <c>ShroudView</c>, rule for rule.
    /// <list type="bullet">
    /// <item><description>Each uncharted sector's interior is covered by an opaque cloud. "UNCHARTED" sits under the room's name. The walls and the name stay visible.</description></item>
    /// <item><description>The cloud hides everything in the sector, crawlers included: a scout vanishes into the fog until the room is charted (producer decision D1 = C, 2026-10-21, replacing A's "over the props, under the crawlers"). The scene asks <see cref="Visibility"/> and doesn't draw what is hidden, so the rule holds in any projection, whatever the draw order.</description></item>
    /// <item><description>When a scout's report charts the sector, its fog fades out over <see cref="FadeSeconds"/> of view time and is removed.</description></item>
    /// </list>
    /// A view: it reads which sectors a frame captured as charted (<see cref="WorldViewFrame.IsCharted(int)"/>), the same
    /// state cognition sees, and owns none.
    /// </summary>
    public sealed class FogOfWar
    {
        private static readonly int FogSprite = Art.SpriteSheets.Fog.IndexOf(FogCloud.Sprite);

        public const float FadeSeconds = 1.5f;
        public const float FogAlpha = 0.97f;
        public const string UnchartedText = "UNCHARTED";

        private static readonly Rgba FogColor = new Rgba(0.07f, 0.08f, 0.11f, FogAlpha);
        private static readonly Rgba UnchartedColor = new Rgba(0.75f, 0.77f, 0.82f, 1f);

        /// <summary>One sector's fog: covering (<see cref="FadeStart"/> unset) or fading since <see cref="FadeStart"/>.</summary>
        public sealed class Overlay
        {
            public int SectorId { get; internal set; }
            /// <summary>The cloud's main rectangle (first part, inset by the walls' half-thickness).</summary>
            public RectF Area { get; internal set; }
            /// <summary>Every rectangle making up this sector's cloud (inset parts plus seam bridges between touching parts).</summary>
            public IReadOnlyList<RectF> Areas { get; internal set; }
            /// <summary>Where "UNCHARTED" hangs: on the room's name (the layout puts it on the next line), or the sector's main centre.</summary>
            public Vec2 LabelAt { get; internal set; }
            /// <summary>The view time the fade began, or null while the sector is uncharted.</summary>
            public float? FadeStart { get; internal set; }
        }

        private readonly List<Overlay> _overlays = new List<Overlay>(8);
        private ulong _lastMask;

        /// <summary>Overlays still on the map (covering or fading).</summary>
        public IReadOnlyList<Overlay> Overlays => _overlays;

        /// <summary>True while the sector's fog is fully in place (not fading).</summary>
        public bool IsCovered(int sectorId)
        {
            var overlay = Find(sectorId);
            return overlay != null && overlay.FadeStart == null;
        }

        /// <summary>True while any of the sector's fog is on the map, fading included (Unity's <c>ShroudView.HasOverlay</c>).</summary>
        public bool HasOverlay(int sectorId) => Find(sectorId) != null;

        /// <summary>Rebuilds the overlays for a newly loaded map: every sector the frame doesn't show charted is covered.</summary>
        public void Load(MapDefinition map, WorldViewFrame frame)
        {
            _overlays.Clear();
            _lastMask = frame != null ? frame.ChartedMask : 0UL;
            if (map == null) return;
            for (int i = 0; i < map.Sectors.Count; i++)
            {
                var sector = map.Sectors[i];
                bool charted = frame != null ? frame.IsCharted(sector) : sector.StartsExplored;
                if (!charted) _overlays.Add(CreateOverlay(map, sector));
            }
        }

        /// <summary>
        /// Brings the fog up to date: a newly charted sector starts to fade, a finished fade is removed. A new world is
        /// loaded first (<see cref="Load"/>); the scene does that on a new epoch.
        /// </summary>
        public void Update(WorldViewFrame frame, float viewSeconds)
        {
            if (frame == null || _overlays.Count == 0) return;

            ulong mask = frame.ChartedMask;
            if (mask != _lastMask)
            {
                // A sector can only be un-charted by a respawn or a load, which reload the map; this is a scout's report
                _lastMask = mask;
                for (int i = 0; i < _overlays.Count; i++)
                {
                    if (_overlays[i].FadeStart == null && frame.IsCharted(_overlays[i].SectorId)) _overlays[i].FadeStart = viewSeconds;
                }
            }

            for (int i = _overlays.Count - 1; i >= 0; i--)
            {
                var start = _overlays[i].FadeStart;
                if (start != null && viewSeconds - start.Value >= FadeSeconds) _overlays.RemoveAt(i);
            }
        }

        /// <summary>
        /// How much of what stands at <paramref name="at"/> shows (D1 = C): 0 under a covering cloud, rising to 1 as the
        /// cloud fades, 1 outside the fog.
        /// </summary>
        public float Visibility(Vec2 at, float viewSeconds)
        {
            float shown = 1f;
            for (int i = 0; i < _overlays.Count; i++)
            {
                var overlay = _overlays[i];
                var areas = overlay.Areas;
                bool inside = false;
                for (int a = 0; a < areas.Count; a++)
                {
                    if (areas[a].Contains(at)) { inside = true; break; }
                }
                if (!inside) continue;
                float t = overlay.FadeStart == null ? 0f : SimMath.Clamp01((viewSeconds - overlay.FadeStart.Value) / FadeSeconds);
                shown = SimMath.Min(shown, t);
            }
            return shown;
        }

        /// <summary>
        /// Adds the clouds to <paramref name="list"/> in <paramref name="projection"/>'s fog layer: each lies on the floor
        /// over its sector (M3 design D6), so it takes the projection's shape, a parallelogram in isometric.
        /// </summary>
        public void Draw(DrawList list, float viewSeconds, IViewProjection projection)
        {
            int layer = projection.LayerOf(DrawRole.Fog);
            for (int i = 0; i < _overlays.Count; i++)
            {
                var overlay = _overlays[i];
                float t = overlay.FadeStart == null ? 0f : SimMath.Clamp01((viewSeconds - overlay.FadeStart.Value) / FadeSeconds);
                var fog = new Rgba(FogColor.R, FogColor.G, FogColor.B, FogAlpha * (1f - t));
                var color = Rgba32.From(fog);
                var areas = overlay.Areas;
                for (int a = 0; a < areas.Count; a++)
                {
                    var area = areas[a];
                    list.Add(layer, DrawRole.Fog, 0f, FogSprite, area.Center.X, area.Center.Y, area.Width, area.Height, color, 0f, DrawSheet.Fog).OnFloor = true;
                }
            }
        }

        /// <summary>Adds each overlay's "UNCHARTED", fading with its cloud, under the room's name.</summary>
        public void AddLabels(List<WorldLabel> labels, float viewSeconds)
        {
            for (int i = 0; i < _overlays.Count; i++)
            {
                var overlay = _overlays[i];
                float t = overlay.FadeStart == null ? 0f : SimMath.Clamp01((viewSeconds - overlay.FadeStart.Value) / FadeSeconds);
                labels.Add(new WorldLabel(UnchartedText, overlay.LabelAt, LabelKind.Uncharted, Rgba32.From(new Rgba(UnchartedColor.R, UnchartedColor.G, UnchartedColor.B, 1f - t)), sectorId: overlay.SectorId));
            }
        }

        /// <summary>True while a cloud (or its fading) covers the sector.</summary>
        public bool Covers(int sectorId) => Find(sectorId) != null;

        private Overlay Find(int sectorId)
        {
            for (int i = 0; i < _overlays.Count; i++)
            {
                if (_overlays[i].SectorId == sectorId) return _overlays[i];
            }
            return null;
        }

        private static Overlay CreateOverlay(MapDefinition map, in SectorDefinition sector)
        {
            // Sector parts meet on wall centre lines: inset each part by the wall's half-thickness so the room's walls show,
            // and bridge open interior seams where two parts touch edge-to-edge.
            float inset = MapDefinitionBuilder.WallHalfExtent;
            int parts = sector.PartCount;
            var areas = new List<RectF>(parts * 2);
            for (int p = 0; p < parts; p++)
            {
                var b = sector.Part(p);
                float w = SimMath.Max(0.1f, b.Width - 2f * inset);
                float h = SimMath.Max(0.1f, b.Height - 2f * inset);
                areas.Add(new RectF(b.Center.X - w * 0.5f, b.Center.Y - h * 0.5f, w, h));
            }
            for (int a = 0; a < parts; a++)
            {
                var ra = sector.Part(a);
                for (int b = a + 1; b < parts; b++)
                {
                    var rb = sector.Part(b);
                    if (SimMath.Approximately(ra.XMax, rb.XMin) || SimMath.Approximately(rb.XMax, ra.XMin))
                    {
                        float edge = SimMath.Approximately(ra.XMax, rb.XMin) ? ra.XMax : ra.XMin;
                        float y0 = SimMath.Max(ra.YMin, rb.YMin) + inset;
                        float y1 = SimMath.Min(ra.YMax, rb.YMax) - inset;
                        if (y1 > y0) areas.Add(new RectF(edge - inset, y0, 2f * inset, y1 - y0));
                    }
                    else if (SimMath.Approximately(ra.YMax, rb.YMin) || SimMath.Approximately(rb.YMax, ra.YMin))
                    {
                        float edge = SimMath.Approximately(ra.YMax, rb.YMin) ? ra.YMax : ra.YMin;
                        float x0 = SimMath.Max(ra.XMin, rb.XMin) + inset;
                        float x1 = SimMath.Min(ra.XMax, rb.XMax) - inset;
                        if (x1 > x0) areas.Add(new RectF(x0, edge - inset, x1 - x0, 2f * inset));
                    }
                }
            }

            // "UNCHARTED" under the room's name (the map label inside the sector), or at its main part's centre
            var at = sector.Part(0).Center;
            for (int i = 0; i < map.Labels.Count; i++)
            {
                if (sector.Contains(map.Labels[i].Position)) { at = map.Labels[i].Position; break; }
            }
            return new Overlay { SectorId = sector.Id, Area = areas[0], Areas = areas, LabelAt = at };
        }
    }

    /// <summary>
    /// The fog's textured mist cloud (Epic ATMOSPHERE, ATM-3): 64x64 multi-octave value noise with a soft feathered edge,
    /// stretched over each uncharted sector on its own sheet. Tinted dark when drawn.
    /// </summary>
    public static class FogCloud
    {
        public const int Size = 64;

        public static PixelSprite Sprite { get; } = Build();

        private static PixelSprite Build()
        {
            var pixels = new Rgba32[Size * Size];
            float half = (Size - 1) * 0.5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float n = 0.55f * Noise(x / 14f, y / 14f)
                            + 0.30f * Noise(x / 6f + 17f, y / 6f + 5f)
                            + 0.15f * Noise(x / 2.5f + 31f, y / 2.5f + 11f);
                    byte v = (byte)(165 + 90 * n);
                    float edgeX = MathF.Abs(x - half) / half;
                    float edgeY = MathF.Abs(y - half) / half;
                    float edge = SimMath.Max(edgeX, edgeY);
                    float feather = edge <= 0.86f ? 1f : 1f - 0.22f * ((edge - 0.86f) / 0.14f);
                    byte a = (byte)SimMath.Clamp(SimMath.RoundToInt(feather * 255f), 195, 255);
                    pixels[(Size - 1 - y) * Size + x] = new Rgba32(v, v, v, a);
                }
            }
            return new PixelSprite("Map_Fog", Size, Size, pixels);
        }

        // Smooth value noise from a fixed integer hash (view only; no simulation randomness)
        private static float Noise(float x, float y)
        {
            int xi = SimMath.FloorToInt(x), yi = SimMath.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            return Lerp(Lerp(a, b, fx), Lerp(c, d, fx), fy);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }
    }
}
