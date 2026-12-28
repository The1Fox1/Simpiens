using System;
using System.Collections.Generic;

namespace Simpiens.Presentation.Art.Baked
{
    /// <summary>Animation playback direction read from an Aseprite tag (Epic ART Plan 2, ART-2).</summary>
    public enum BakedLoopDirection : byte
    {
        Forward = 0,
        Reverse = 1,
        PingPong = 2,
    }

    /// <summary>A named frame range from an Aseprite animation tag (inclusive indices).</summary>
    public readonly struct BakedTag
    {
        public BakedTag(string name, int fromFrame, int toFrame, BakedLoopDirection direction)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            FromFrame = fromFrame;
            ToFrame = toFrame;
            Direction = direction;
        }

        public string Name { get; }
        public int FromFrame { get; }
        public int ToFrame { get; }
        public BakedLoopDirection Direction { get; }
        public int FrameCount => ToFrame >= FromFrame ? ToFrame - FromFrame + 1 : 0;

        /// <summary>Average playback rate in frames per second from the tag's per-frame durations.</summary>
        public float AverageFps(IReadOnlyList<int> durationsMs)
        {
            if (durationsMs == null || FrameCount <= 0) return 0f;
            long totalMs = 0;
            int count = 0;
            for (int i = FromFrame; i <= ToFrame && i < durationsMs.Count; i++)
            {
                if (durationsMs[i] > 0)
                {
                    totalMs += durationsMs[i];
                    count++;
                }
            }
            return count > 0 && totalMs > 0 ? count * 1000f / totalMs : 0f;
        }
    }

    /// <summary>One extracted layer of a baked Aseprite asset (e.g., <c>composite</c>, <c>body</c>, <c>shadow</c>, <c>emissive</c>).</summary>
    public sealed class BakedLayer
    {
        public BakedLayer(string name, PixelSprite[] frames, int[] durationsMs)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Frames = frames ?? throw new ArgumentNullException(nameof(frames));
            DurationsMs = durationsMs ?? throw new ArgumentNullException(nameof(durationsMs));
            if (frames.Length != durationsMs.Length)
                throw new ArgumentException($"Layer '{name}': frames ({frames.Length}) and durations ({durationsMs.Length}) must match.");
            bool visible = false;
            for (int f = 0; f < frames.Length && !visible; f++)
            {
                var px = frames[f].Pixels;
                for (int i = 0; i < px.Length; i++)
                {
                    if (px[i].A != 0) { visible = true; break; }
                }
            }
            HasVisiblePixels = visible;
        }

        public string Name { get; }
        public PixelSprite[] Frames { get; }
        public int[] DurationsMs { get; }
        public int FrameCount => Frames.Length;
        public bool HasVisiblePixels { get; }
    }

    /// <summary>One baked Aseprite asset: dimensions, normalized pivot, extracted layers, and animation tags.</summary>
    public sealed class BakedAsset
    {
        private readonly Dictionary<string, BakedLayer> _layersByName;
        private readonly Dictionary<string, BakedTag> _tagsByName;

        public BakedAsset(string id, string artKey, string category, int width, int height, float pivotX, float pivotY, BakedLayer[] layers, BakedTag[] tags)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            ArtKey = artKey ?? string.Empty;
            Category = category ?? string.Empty;
            Width = width;
            Height = height;
            PivotX = pivotX;
            PivotY = pivotY;
            Layers = layers ?? Array.Empty<BakedLayer>();
            Tags = tags ?? Array.Empty<BakedTag>();
            _layersByName = new Dictionary<string, BakedLayer>(Layers.Length, StringComparer.Ordinal);
            for (int i = 0; i < Layers.Length; i++) _layersByName[Layers[i].Name] = Layers[i];
            _tagsByName = new Dictionary<string, BakedTag>(Tags.Length, StringComparer.Ordinal);
            for (int i = 0; i < Tags.Length; i++) _tagsByName[Tags[i].Name] = Tags[i];
        }

        public string Id { get; }
        public string ArtKey { get; }
        public string Category { get; }
        public int Width { get; }
        public int Height { get; }
        public float PivotX { get; }
        public float PivotY { get; }
        public BakedLayer[] Layers { get; }
        public BakedTag[] Tags { get; }

        public bool TryGetLayer(string name, out BakedLayer layer) => _layersByName.TryGetValue(name, out layer);
        public BakedLayer Layer(string name) => _layersByName[name];
        public bool TryGetTag(string name, out BakedTag tag) => _tagsByName.TryGetValue(name, out tag);
        public BakedTag Tag(string name) => _tagsByName[name];

        /// <summary>Standard sprite name for frame <paramref name="frameIndex"/> of layer <paramref name="layerName"/>.</summary>
        public static string SpriteName(string assetId, string layerName, int frameIndex)
            => string.Equals(layerName, "composite", StringComparison.Ordinal)
                ? $"Baked_{assetId}_{frameIndex}"
                : $"Baked_{assetId}_{layerName}_{frameIndex}";
    }

    /// <summary>
    /// All baked Aseprite assets loaded from <c>BakedArtPack.bin</c> (Epic ART Plan 2, ART-2).
    /// Engine-free, immutable after load, and zero-allocation on lookup.
    /// </summary>
    public sealed class BakedArtPack
    {
        public static readonly BakedArtPack Empty = new BakedArtPack(BakedArtPackCodec.CurrentVersion, 0UL, Array.Empty<BakedAsset>());

        private readonly Dictionary<string, BakedAsset> _byId;
        private readonly Dictionary<string, BakedAsset> _byArtKey;
        private readonly PixelSprite[] _allSprites;
        private readonly PixelSprite[] _worldSprites;

        public BakedArtPack(ushort formatVersion, ulong packHash, BakedAsset[] assets)
        {
            FormatVersion = formatVersion;
            PackHash = packHash;
            Assets = assets ?? Array.Empty<BakedAsset>();
            _byId = new Dictionary<string, BakedAsset>(Assets.Length, StringComparer.Ordinal);
            _byArtKey = new Dictionary<string, BakedAsset>(StringComparer.Ordinal);
            int spriteTotal = 0;
            int worldTotal = 0;
            for (int i = 0; i < Assets.Length; i++)
            {
                var a = Assets[i];
                _byId[a.Id] = a;
                if (a.ArtKey.Length > 0) _byArtKey[a.ArtKey] = a;
                bool isWorld = !IsNonWorldCategory(a.Category);
                for (int l = 0; l < a.Layers.Length; l++)
                {
                    int n = a.Layers[l].Frames.Length;
                    spriteTotal += n;
                    if (isWorld) worldTotal += n;
                }
            }
            _allSprites = new PixelSprite[spriteTotal];
            _worldSprites = new PixelSprite[worldTotal];
            int cursor = 0;
            int worldCursor = 0;
            for (int i = 0; i < Assets.Length; i++)
            {
                var a = Assets[i];
                bool isWorld = !IsNonWorldCategory(a.Category);
                for (int l = 0; l < a.Layers.Length; l++)
                {
                    var frames = a.Layers[l].Frames;
                    for (int f = 0; f < frames.Length; f++)
                    {
                        _allSprites[cursor++] = frames[f];
                        if (isWorld) _worldSprites[worldCursor++] = frames[f];
                    }
                }
            }
        }

        private static bool IsNonWorldCategory(string category)
            => string.Equals(category, "backdrop", StringComparison.Ordinal)
                || string.Equals(category, "card", StringComparison.Ordinal)
                || string.Equals(category, "bust", StringComparison.Ordinal);

        public ushort FormatVersion { get; }
        public ulong PackHash { get; }
        public BakedAsset[] Assets { get; }
        public IReadOnlyList<PixelSprite> AllSprites => _allSprites;
        /// <summary>Baked sprites mounted onto <c>SpriteSheets.World</c> (excludes cutscene backdrops, portrait cards, and story busts).</summary>
        public IReadOnlyList<PixelSprite> WorldSprites => _worldSprites;

        public bool TryGet(string id, out BakedAsset asset) => _byId.TryGetValue(id, out asset);
        public BakedAsset Get(string id) => _byId[id];
        public bool TryByArtKey(string artKey, out BakedAsset asset) => _byArtKey.TryGetValue(artKey, out asset);
    }
}
