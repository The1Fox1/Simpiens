using System;

namespace Simpiens.Presentation.Art.Baked
{
    /// <summary>Resolved zero-allocation baked sprite override payload for one frame (Epic ART Plan 4, ART-4A).</summary>
    public readonly struct ResolvedBakedOverlay
    {
        public ResolvedBakedOverlay(
            DrawSheet sheet,
            int shadowSprite,
            int bodySprite,
            int emissiveSprite,
            float width,
            float height,
            float pivotX,
            float pivotY)
        {
            Sheet = sheet;
            ShadowSprite = shadowSprite;
            BodySprite = bodySprite;
            EmissiveSprite = emissiveSprite;
            Width = width;
            Height = height;
            PivotX = pivotX;
            PivotY = pivotY;
        }

        public DrawSheet Sheet { get; }
        public int ShadowSprite { get; }
        public int BodySprite { get; }
        public int EmissiveSprite { get; }
        public float Width { get; }
        public float Height { get; }
        public float PivotX { get; }
        public float PivotY { get; }
    }

    /// <summary>
    /// Pre-resolved per-<see cref="ArtId"/> lookup table for baked Aseprite overrides and their sidecar layers
    /// (<c>shadow</c>, <c>emissive</c>, and optional <c>unlit</c>/<c>lit</c> state tags).
    /// Built once per <see cref="ArtCatalog"/>; all frame-time queries are O(1) array lookups with zero allocations.
    /// </summary>
    public sealed class BakedArtOverlays
    {
        private readonly struct Entry
        {
            public readonly bool Present;
            public readonly DrawSheet Sheet;
            public readonly int[] BodySprites;
            public readonly int[] ShadowSprites;
            public readonly int[] EmissiveSprites;
            public readonly bool HasStateTags;
            public readonly int UnlitFrom;
            public readonly int UnlitCount;
            public readonly int LitFrom;
            public readonly int LitCount;
            public readonly float UnlitFps;
            public readonly float LitFps;
            public readonly float DefaultFps;
            public readonly float Width;
            public readonly float Height;
            public readonly float PivotX;
            public readonly float PivotY;

            public Entry(
                DrawSheet sheet,
                int[] bodySprites,
                int[] shadowSprites,
                int[] emissiveSprites,
                bool hasStateTags,
                int unlitFrom,
                int unlitCount,
                float unlitFps,
                int litFrom,
                int litCount,
                float litFps,
                float defaultFps,
                float width,
                float height,
                float pivotX,
                float pivotY)
            {
                Present = true;
                Sheet = sheet;
                BodySprites = bodySprites;
                ShadowSprites = shadowSprites;
                EmissiveSprites = emissiveSprites;
                HasStateTags = hasStateTags;
                UnlitFrom = unlitFrom;
                UnlitCount = unlitCount;
                UnlitFps = unlitFps;
                LitFrom = litFrom;
                LitCount = litCount;
                LitFps = litFps;
                DefaultFps = defaultFps;
                Width = width;
                Height = height;
                PivotX = pivotX;
                PivotY = pivotY;
            }
        }

        private readonly Entry[] _entries;

        private BakedArtOverlays(Entry[] entries) => _entries = entries;

        /// <summary>Builds a baked overlay table for <paramref name="catalog"/>; only rows backed by a <c>Baked_</c> sprite activate.</summary>
        public static BakedArtOverlays Build(ArtCatalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var entries = new Entry[catalog.Count];
            for (int i = 0; i < catalog.Count; i++)
            {
                var id = new ArtId(i);
                ref readonly var def = ref catalog[id];
                if (def.Sheet != DrawSheet.World) continue;
                var sheet = SpriteSheets.World;
                int firstSprite = catalog.Sprite(id, 0);
                if (firstSprite < 0 || firstSprite >= sheet.Count) continue;
                if (!sheet[firstSprite].Name.StartsWith("Baked_", StringComparison.Ordinal)) continue;
                if (!BakedSprites.TryGetOverride(def.Key, out var asset)) continue;

                var bodyLayer = PrimaryLayerOf(asset);
                if (bodyLayer == null || bodyLayer.FrameCount == 0) continue;

                var bodySprites = IndicesOf(sheet, bodyLayer);
                int[] shadowSprites = asset.TryGetLayer("shadow", out var shadowLayer) && shadowLayer.HasVisiblePixels
                    ? IndicesOf(sheet, shadowLayer)
                    : null;
                int[] emissiveSprites = asset.TryGetLayer("emissive", out var emissiveLayer) && emissiveLayer.HasVisiblePixels
                    ? IndicesOf(sheet, emissiveLayer)
                    : null;

                BakedTag litTag = default;
                bool hasStateTags = asset.TryGetTag("unlit", out var unlitTag)
                    && unlitTag.FrameCount > 0
                    && asset.TryGetTag("lit", out litTag)
                    && litTag.FrameCount > 0;

                int unlitFrom = 0, unlitCount = bodySprites.Length, litFrom = 0, litCount = bodySprites.Length;
                float unlitFps = 0f, litFps = 0f;
                if (hasStateTags)
                {
                    unlitFrom = unlitTag.FromFrame;
                    unlitCount = unlitTag.FrameCount;
                    unlitFps = unlitCount > 1 ? unlitTag.AverageFps(bodyLayer.DurationsMs) : 0f;
                    litFrom = litTag.FromFrame;
                    litCount = litTag.FrameCount;
                    litFps = litCount > 1 ? litTag.AverageFps(bodyLayer.DurationsMs) : 0f;
                }

                float defaultFps = DefaultFpsOf(asset, bodyLayer);
                entries[i] = new Entry(
                    def.Sheet,
                    bodySprites,
                    shadowSprites,
                    emissiveSprites,
                    hasStateTags,
                    unlitFrom,
                    unlitCount,
                    unlitFps,
                    litFrom,
                    litCount,
                    litFps,
                    defaultFps,
                    asset.Width,
                    asset.Height,
                    asset.PivotX,
                    asset.PivotY);
            }
            return new BakedArtOverlays(entries);
        }

        /// <summary>True when <paramref name="id"/> resolves to a baked Aseprite override in this catalog.</summary>
        public bool HasOverlay(ArtId id)
            => !id.IsNone && id.Value < _entries.Length && _entries[id.Value].Present;

        /// <summary>Resolves the default animation frame for a baked override with zero allocations.</summary>
        public bool TryResolve(ArtId id, float viewSeconds, out ResolvedBakedOverlay resolved)
        {
            if (id.IsNone || id.Value >= _entries.Length || !_entries[id.Value].Present)
            {
                resolved = default;
                return false;
            }
            ref readonly var e = ref _entries[id.Value];
            int frame = PickFrame(0, e.BodySprites.Length, e.DefaultFps, viewSeconds);
            resolved = Make(in e, frame, includeEmissive: e.EmissiveSprites != null);
            return true;
        }

        /// <summary>
        /// Resolves a baked override, selecting the <c>lit</c> or <c>unlit</c> tag range when the asset defines both;
        /// otherwise delegates to <see cref="TryResolve"/>.
        /// </summary>
        public bool TryResolveState(ArtId id, bool active, float viewSeconds, out ResolvedBakedOverlay resolved)
        {
            if (id.IsNone || id.Value >= _entries.Length || !_entries[id.Value].Present)
            {
                resolved = default;
                return false;
            }
            ref readonly var e = ref _entries[id.Value];
            if (!e.HasStateTags) return TryResolve(id, viewSeconds, out resolved);
            int frame = active
                ? PickFrame(e.LitFrom, e.LitCount, e.LitFps, viewSeconds)
                : PickFrame(e.UnlitFrom, e.UnlitCount, e.UnlitFps, viewSeconds);
            resolved = Make(in e, frame, includeEmissive: active && e.EmissiveSprites != null);
            return true;
        }

        /// <summary>Resolves an emissive overlay frame when the baked override carries a visible <c>emissive</c> layer and is active.</summary>
        public bool TryResolveEmissive(ArtId id, bool active, float viewSeconds, out ResolvedBakedOverlay resolved)
        {
            if (id.IsNone || id.Value >= _entries.Length || !_entries[id.Value].Present)
            {
                resolved = default;
                return false;
            }
            ref readonly var e = ref _entries[id.Value];
            if (e.EmissiveSprites == null || (e.HasStateTags && !active))
            {
                resolved = default;
                return false;
            }
            bool ok = e.HasStateTags
                ? TryResolveState(id, active, viewSeconds, out resolved)
                : TryResolve(id, viewSeconds, out resolved);
            if (!ok || resolved.EmissiveSprite < 0)
            {
                resolved = default;
                return false;
            }
            return true;
        }

        /// <summary>Returns the primary visual layer (<c>body</c> preferred, else <c>composite</c>) of a baked asset.</summary>
        public static BakedLayer PrimaryLayerOf(BakedAsset asset)
        {
            if (asset == null) return null;
            if (asset.TryGetLayer("body", out var body) && body.FrameCount > 0) return body;
            if (asset.TryGetLayer("composite", out var comp) && comp.FrameCount > 0) return comp;
            return asset.Layers.Length > 0 ? asset.Layers[0] : null;
        }

        /// <summary>Returns the default animation FPS for a baked asset (checking <c>move</c>, <c>idle</c>, <c>lit</c>, or multi-frame durations).</summary>
        public static float DefaultFpsOf(BakedAsset asset, BakedLayer bodyLayer)
        {
            if (asset == null || bodyLayer == null || bodyLayer.FrameCount <= 1) return 0f;
            if (asset.TryGetTag("move", out var moveTag) && moveTag.FrameCount > 1)
                return moveTag.AverageFps(bodyLayer.DurationsMs);
            if (asset.TryGetTag("idle", out var idleTag) && idleTag.FrameCount > 1)
                return idleTag.AverageFps(bodyLayer.DurationsMs);
            if (asset.TryGetTag("lit", out var litTag) && litTag.FrameCount > 1)
                return litTag.AverageFps(bodyLayer.DurationsMs);
            long totalMs = 0;
            int count = 0;
            for (int i = 0; i < bodyLayer.DurationsMs.Length; i++)
            {
                if (bodyLayer.DurationsMs[i] > 0)
                {
                    totalMs += bodyLayer.DurationsMs[i];
                    count++;
                }
            }
            return count > 0 && totalMs > 0 ? count * 1000f / totalMs : 0f;
        }

        private static int PickFrame(int from, int count, float fps, float viewSeconds)
        {
            if (count <= 1 || fps <= 0f) return from;
            int local = (int)(viewSeconds * fps) % count;
            if (local < 0) local += count;
            return from + local;
        }

        private static ResolvedBakedOverlay Make(in Entry e, int frame, bool includeEmissive)
        {
            int body = e.BodySprites[frame < e.BodySprites.Length ? frame : 0];
            int shadow = e.ShadowSprites != null && frame < e.ShadowSprites.Length ? e.ShadowSprites[frame] : -1;
            int emissive = includeEmissive && e.EmissiveSprites != null && frame < e.EmissiveSprites.Length ? e.EmissiveSprites[frame] : -1;
            return new ResolvedBakedOverlay(e.Sheet, shadow, body, emissive, e.Width, e.Height, e.PivotX, e.PivotY);
        }

        private static int[] IndicesOf(SpriteSheet sheet, BakedLayer layer)
        {
            var indices = new int[layer.FrameCount];
            for (int i = 0; i < layer.FrameCount; i++)
                indices[i] = sheet.IndexOf(layer.Frames[i]);
            return indices;
        }
    }
}
