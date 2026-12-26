using System;
using System.IO;
using System.Reflection;

namespace Simpiens.Presentation.Art.Baked
{
    /// <summary>
    /// Embedded baked Aseprite asset registry loaded lazily once from <c>BakedArtPack.bin</c> (Epic ART Plan 2, ART-2).
    /// Requires zero runtime Aseprite binary or file I/O and allocates zero bytes on lookups during frames.
    /// </summary>
    public static class BakedSprites
    {
        public const string ResourceName = "Simpiens.Presentation.Art.Baked.BakedArtPack.bin";

        private static readonly Lazy<BakedArtPack> _pack = new Lazy<BakedArtPack>(LoadEmbedded);

        /// <summary>The baked asset pack embedded in <c>Simpiens.Presentation</c>, or <see cref="BakedArtPack.Empty"/> when none is baked.</summary>
        public static BakedArtPack Pack => _pack.Value;

        /// <summary>Whether an embedded baked pack with at least one asset is present.</summary>
        public static bool HasBakedArt => Pack.Assets.Length > 0;

        /// <summary>Looks up a baked asset by manifest ID.</summary>
        public static bool TryGet(string id, out BakedAsset asset) => Pack.TryGet(id, out asset);

        /// <summary>
        /// Looks up an optional baked override for a Simpiens <see cref="ArtKeys"/> key (ART-3/ART-4 migration hook).
        /// Returns false when no baked replacement exists so procedural fallbacks remain active.
        /// </summary>
        public static bool TryGetOverride(string artKey, out BakedAsset asset)
        {
            if (string.IsNullOrEmpty(artKey))
            {
                asset = null;
                return false;
            }
            return Pack.TryByArtKey(artKey, out asset);
        }

        private static BakedArtPack LoadEmbedded()
        {
            var asm = typeof(BakedSprites).Assembly;
            using var stream = asm.GetManifestResourceStream(ResourceName);
            if (stream == null) return BakedArtPack.Empty;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return BakedArtPackCodec.Decode(ms.ToArray());
        }
    }
}
