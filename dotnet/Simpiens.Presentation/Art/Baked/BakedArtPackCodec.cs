using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Simpiens.Presentation.Art.Baked
{
    /// <summary>
    /// Deterministic binary codec for <c>BakedArtPack.bin</c> (Epic ART Plan 2, ART-2).
    /// Format: 4-byte ASCII magic <c>SART</c>, uint16 version (1), uint16 flags (0), followed by a ZLib-compressed
    /// little-endian payload of assets, layers, frame durations, RGBA32 pixel buffers, and animation tags.
    /// Zero external dependencies: uses <see cref="ZLibStream"/> so <c>Simpiens.Presentation</c> stays engine-free.
    /// </summary>
    public static class BakedArtPackCodec
    {
        public const ushort CurrentVersion = 1;
        private static readonly byte[] Magic = { (byte)'S', (byte)'A', (byte)'R', (byte)'T' };

        public const int MaxAssetDimension = 4096;

        /// <summary>Serializes the canonical uncompressed little-endian payload whose FNV-1a hash defines <see cref="BakedArtPack.PackHash"/>.</summary>
        public static byte[] SerializePayload(BakedAsset[] assets)
        {
            if (assets == null) throw new ArgumentNullException(nameof(assets));
            using var payload = new MemoryStream();
            using (var w = new BinaryWriter(payload, Encoding.UTF8, leaveOpen: true))
            {
                w.Write(assets.Length);
                for (int i = 0; i < assets.Length; i++)
                {
                    var a = assets[i];
                    w.Write(a.Id);
                    w.Write(a.ArtKey);
                    w.Write(a.Category);
                    w.Write(a.Width);
                    w.Write(a.Height);
                    w.Write(a.PivotX);
                    w.Write(a.PivotY);
                    w.Write(a.Layers.Length);
                    for (int l = 0; l < a.Layers.Length; l++)
                    {
                        var layer = a.Layers[l];
                        w.Write(layer.Name);
                        w.Write(layer.Frames.Length);
                        var raw = new byte[a.Width * a.Height * 4];
                        for (int f = 0; f < layer.Frames.Length; f++)
                        {
                            w.Write(layer.DurationsMs[f]);
                            var px = layer.Frames[f].Pixels;
                            for (int p = 0; p < px.Length; p++)
                            {
                                int o = p * 4;
                                raw[o] = px[p].R;
                                raw[o + 1] = px[p].G;
                                raw[o + 2] = px[p].B;
                                raw[o + 3] = px[p].A;
                            }
                            w.Write(raw, 0, raw.Length);
                        }
                    }
                    w.Write(a.Tags.Length);
                    for (int t = 0; t < a.Tags.Length; t++)
                    {
                        var tag = a.Tags[t];
                        w.Write(tag.Name);
                        w.Write(tag.FromFrame);
                        w.Write(tag.ToFrame);
                        w.Write((byte)tag.Direction);
                    }
                }
            }
            return payload.ToArray();
        }

        public static byte[] Encode(BakedAsset[] assets)
        {
            byte[] payload = SerializePayload(assets);
            using var output = new MemoryStream();
            output.Write(Magic, 0, Magic.Length);
            using (var header = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true))
            {
                header.Write(CurrentVersion);
                header.Write((ushort)0);
            }
            using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(payload, 0, payload.Length);
            }
            return output.ToArray();
        }

        public static BakedArtPack Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 8) throw new InvalidDataException("BakedArtPack buffer too short.");
            for (int i = 0; i < 4; i++)
                if (bytes[i] != Magic[i]) throw new InvalidDataException("Invalid BakedArtPack magic.");

            using var input = new MemoryStream(bytes, writable: false);
            input.Position = 4;
            ushort version;
            using (var header = new BinaryReader(input, Encoding.UTF8, leaveOpen: true))
            {
                version = header.ReadUInt16();
                _ = header.ReadUInt16(); // reserved flags
            }
            if (version != CurrentVersion)
                throw new InvalidDataException($"Unsupported BakedArtPack version {version} (expected {CurrentVersion}).");

            byte[] payloadBytes;
            using (var zlib = new ZLibStream(input, CompressionMode.Decompress, leaveOpen: true))
            using (var ms = new MemoryStream())
            {
                zlib.CopyTo(ms);
                payloadBytes = ms.ToArray();
            }

            using var payloadStream = new MemoryStream(payloadBytes, writable: false);
            using var r = new BinaryReader(payloadStream, Encoding.UTF8, leaveOpen: true);

            int assetCount = r.ReadInt32();
            if (assetCount < 0) throw new InvalidDataException($"Invalid BakedArtPack assetCount {assetCount}.");
            var assets = new BakedAsset[assetCount];
            for (int i = 0; i < assetCount; i++)
            {
                string id = r.ReadString();
                string artKey = r.ReadString();
                string category = r.ReadString();
                int width = r.ReadInt32();
                int height = r.ReadInt32();
                if (width <= 0 || height <= 0 || width > MaxAssetDimension || height > MaxAssetDimension)
                    throw new InvalidDataException($"Invalid BakedArtPack dimensions {width}x{height} for asset '{id}'.");
                float pivotX = r.ReadSingle();
                float pivotY = r.ReadSingle();

                int layerCount = r.ReadInt32();
                if (layerCount < 0) throw new InvalidDataException($"Invalid BakedArtPack layerCount {layerCount} for asset '{id}'.");
                var layers = new BakedLayer[layerCount];
                int byteLen = width * height * 4;
                var raw = new byte[byteLen];
                for (int l = 0; l < layerCount; l++)
                {
                    string layerName = r.ReadString();
                    int frameCount = r.ReadInt32();
                    if (frameCount < 0) throw new InvalidDataException($"Invalid BakedArtPack frameCount {frameCount} for asset '{id}/{layerName}'.");
                    var frames = new PixelSprite[frameCount];
                    var durations = new int[frameCount];
                    for (int f = 0; f < frameCount; f++)
                    {
                        durations[f] = r.ReadInt32();
                        r.BaseStream.ReadExactly(raw, 0, byteLen);
                        var pixels = new Rgba32[width * height];
                        for (int p = 0; p < pixels.Length; p++)
                        {
                            int o = p * 4;
                            pixels[p] = new Rgba32(raw[o], raw[o + 1], raw[o + 2], raw[o + 3]);
                        }
                        frames[f] = new PixelSprite(BakedAsset.SpriteName(id, layerName, f), width, height, pixels);
                    }
                    layers[l] = new BakedLayer(layerName, frames, durations);
                }

                int tagCount = r.ReadInt32();
                if (tagCount < 0) throw new InvalidDataException($"Invalid BakedArtPack tagCount {tagCount} for asset '{id}'.");
                var tags = new BakedTag[tagCount];
                for (int t = 0; t < tagCount; t++)
                {
                    string tagName = r.ReadString();
                    int from = r.ReadInt32();
                    int to = r.ReadInt32();
                    var dir = (BakedLoopDirection)r.ReadByte();
                    tags[t] = new BakedTag(tagName, from, to, dir);
                }

                assets[i] = new BakedAsset(id, artKey, category, width, height, pivotX, pivotY, layers, tags);
            }

            return new BakedArtPack(version, ComputeHash(payloadBytes), assets);
        }

        /// <summary>FNV-1a 64-bit hash of the canonical uncompressed payload bytes for platform-independent CI checks.</summary>
        public static ulong ComputeHash(byte[] bytes)
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < bytes.Length; i++)
                hash = (hash ^ bytes[i]) * 1099511628211UL;
            return hash;
        }
    }
}
