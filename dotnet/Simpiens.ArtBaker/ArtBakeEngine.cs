using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AsepriteDotNet.Aseprite;
using AsepriteDotNet.Aseprite.Types;
using AsepriteDotNet.IO;
using Simpiens.Presentation;
using Simpiens.Presentation.Art.Baked;

namespace Simpiens.ArtBaker
{
    public sealed class ArtManifestFile
    {
        [JsonPropertyName("version")]
        public int Version { get; set; } = 1;

        [JsonPropertyName("palette")]
        public string Palette { get; set; } = "palettes/hearthlight.gpl";

        [JsonPropertyName("assets")]
        public List<ArtManifestEntry> Assets { get; set; } = new List<ArtManifestEntry>();
    }

    public sealed class ArtManifestEntry
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("source")]
        public string Source { get; set; } = string.Empty;

        [JsonPropertyName("artKey")]
        public string ArtKey { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;

        [JsonPropertyName("layers")]
        public List<string> Layers { get; set; }

        [JsonPropertyName("requiredTags")]
        public List<string> RequiredTags { get; set; }

        [JsonPropertyName("pivotSlice")]
        public string PivotSlice { get; set; } = "pivot";

        [JsonPropertyName("defaultPivotX")]
        public float DefaultPivotX { get; set; } = 0.5f;

        [JsonPropertyName("defaultPivotY")]
        public float DefaultPivotY { get; set; } = 1.0f;

        [JsonPropertyName("expectedWidth")]
        public int ExpectedWidth { get; set; }

        [JsonPropertyName("expectedHeight")]
        public int ExpectedHeight { get; set; }
    }

    public sealed class BakeResult
    {
        public BakeResult(byte[] packBytes, string manifestCode, BakedArtPack pack)
        {
            PackBytes = packBytes;
            ManifestCode = manifestCode;
            Pack = pack;
        }

        public byte[] PackBytes { get; }
        public string ManifestCode { get; }
        public BakedArtPack Pack { get; }
    }

    /// <summary>
    /// Deterministic offline Aseprite baker using pure-C# <c>AsepriteDotNet</c> (Epic ART Plan 2, ART-2).
    /// Parses committed <c>art-src/**/*.aseprite</c> files with zero external Aseprite binary dependency and emits
    /// byte-identical <c>BakedArtPack.bin</c> and <c>BakedArtManifest.g.cs</c>.
    /// </summary>
    public static class ArtBakeEngine
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        public static string ManifestPath(string repoRoot) => Path.Combine(repoRoot, "art-src", "art-manifest.json");
        public static string OutputPackPath(string repoRoot) => Path.Combine(repoRoot, "dotnet", "Simpiens.Presentation", "Art", "Baked", "BakedArtPack.bin");
        public static string OutputManifestPath(string repoRoot) => Path.Combine(repoRoot, "dotnet", "Simpiens.Presentation", "Art", "Baked", "BakedArtManifest.g.cs");

        public static BakeResult Bake(string repoRoot)
        {
            string manifestPath = ManifestPath(repoRoot);
            if (!File.Exists(manifestPath))
                throw new FileNotFoundException($"Art manifest not found: {manifestPath}", manifestPath);

            var manifest = JsonSerializer.Deserialize<ArtManifestFile>(File.ReadAllText(manifestPath, Encoding.UTF8), JsonOptions)
                ?? throw new InvalidDataException($"Failed to parse {manifestPath}.");

            string artRoot = Path.Combine(repoRoot, "art-src");
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var orderedEntries = manifest.Assets.OrderBy(a => a.Id, StringComparer.Ordinal).ToList();
            var bakedAssets = new BakedAsset[orderedEntries.Count];

            for (int i = 0; i < orderedEntries.Count; i++)
            {
                var entry = orderedEntries[i];
                if (string.IsNullOrWhiteSpace(entry.Id))
                    throw new InvalidDataException($"Manifest entry #{i} is missing 'id'.");
                if (!seenIds.Add(entry.Id))
                    throw new InvalidDataException($"Duplicate manifest asset id '{entry.Id}'.");
                if (!string.IsNullOrWhiteSpace(entry.ArtKey) && !seenKeys.Add(entry.ArtKey))
                    throw new InvalidDataException($"Duplicate manifest artKey '{entry.ArtKey}'.");

                string asePath = Path.Combine(artRoot, entry.Source.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(asePath))
                    throw new FileNotFoundException($"Asset '{entry.Id}' source not found: {asePath}", asePath);

                bakedAssets[i] = BakeSingle(entry, asePath);
            }

            byte[] packBytes = BakedArtPackCodec.Encode(bakedAssets);
            ulong packHash = BakedArtPackCodec.ComputeHash(packBytes);
            var decoded = BakedArtPackCodec.Decode(packBytes);
            string manifestCode = GenerateManifestSource(bakedAssets, packHash);
            return new BakeResult(packBytes, manifestCode, decoded);
        }

        private static BakedAsset BakeSingle(ArtManifestEntry entry, string asePath)
        {
            AsepriteFile ase = AsepriteFileLoader.FromFile(asePath, preMultiplyAlpha: false);
            int width = ase.CanvasWidth;
            int height = ase.CanvasHeight;
            if (width <= 0 || height <= 0)
                throw new InvalidDataException($"Asset '{entry.Id}': invalid canvas {width}x{height}.");
            if (entry.ExpectedWidth > 0 && width != entry.ExpectedWidth)
                throw new InvalidDataException($"Asset '{entry.Id}': width {width} != expected {entry.ExpectedWidth}.");
            if (entry.ExpectedHeight > 0 && height != entry.ExpectedHeight)
                throw new InvalidDataException($"Asset '{entry.Id}': height {height} != expected {entry.ExpectedHeight}.");
            if (ase.FrameCount <= 0)
                throw new InvalidDataException($"Asset '{entry.Id}': contains no frames.");

            // Normalized pivot from Aseprite slice if present, otherwise manifest defaults.
            float pivotX = entry.DefaultPivotX;
            float pivotY = entry.DefaultPivotY;
            if (!string.IsNullOrEmpty(entry.PivotSlice) && ase.TryGetSlice(entry.PivotSlice, out var slice) && slice.HasPivot && slice.Keys.Length > 0)
            {
                var key = slice.Keys[0];
                float px = key.Bounds.X + key.Pivot.X;
                float py = key.Bounds.Y + key.Pivot.Y;
                pivotX = (px + 0.5f) / width;
                pivotY = (py + 0.5f) / height;
            }

            // Validate required tags and copy all Aseprite tags in order.
            var tags = new BakedTag[ase.Tags.Length];
            var tagNames = new HashSet<string>(StringComparer.Ordinal);
            for (int t = 0; t < ase.Tags.Length; t++)
            {
                var tag = ase.Tags[t];
                tagNames.Add(tag.Name);
                var dir = tag.LoopDirection switch
                {
                    AsepriteLoopDirection.Reverse => BakedLoopDirection.Reverse,
                    AsepriteLoopDirection.PingPong => BakedLoopDirection.PingPong,
                    _ => BakedLoopDirection.Forward,
                };
                tags[t] = new BakedTag(tag.Name, tag.From, tag.To, dir);
            }
            if (entry.RequiredTags != null)
            {
                foreach (string req in entry.RequiredTags)
                {
                    if (!tagNames.Contains(req))
                        throw new InvalidDataException($"Asset '{entry.Id}': missing required tag '{req}' in {entry.Source}.");
                }
            }

            // Extract either explicitly requested named layers or the visible composite.
            var requestedLayers = entry.Layers != null && entry.Layers.Count > 0
                ? entry.Layers
                : new List<string> { "composite" };

            var bakedLayers = new BakedLayer[requestedLayers.Count];
            for (int l = 0; l < requestedLayers.Count; l++)
            {
                string layerName = requestedLayers[l];
                bool isComposite = string.Equals(layerName, "composite", StringComparison.Ordinal);
                if (!isComposite && !ase.TryGetLayer(layerName, out _))
                    throw new InvalidDataException($"Asset '{entry.Id}': missing layer '{layerName}' in {entry.Source}.");

                var frames = new PixelSprite[ase.FrameCount];
                var durations = new int[ase.FrameCount];
                for (int f = 0; f < ase.FrameCount; f++)
                {
                    var frame = ase.Frames[f];
                    durations[f] = Math.Max(1, (int)Math.Round(frame.Duration.TotalMilliseconds));
                    var flat = isComposite
                        ? frame.FlattenFrame(onlyVisibleLayers: true, includeBackgroundLayer: false, includeTilemapCels: false)
                        : frame.FlattenFrame(new[] { layerName });

                    var pixels = new Rgba32[width * height];
                    for (int p = 0; p < pixels.Length; p++)
                    {
                        var c = flat[p];
                        pixels[p] = new Rgba32(c.R, c.G, c.B, c.A);
                    }
                    frames[f] = new PixelSprite(BakedAsset.SpriteName(entry.Id, layerName, f), width, height, pixels);
                }
                bakedLayers[l] = new BakedLayer(layerName, frames, durations);
            }

            return new BakedAsset(entry.Id, entry.ArtKey ?? string.Empty, entry.Category ?? string.Empty, width, height, pivotX, pivotY, bakedLayers, tags);
        }

        private static string GenerateManifestSource(BakedAsset[] assets, ulong packHash)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated>");
            sb.AppendLine("// Generated by Simpiens.ArtBaker from art-src/art-manifest.json (Epic ART Plan 2, ART-2).");
            sb.AppendLine("// Do not edit manually; re-run: dotnet run --project dotnet/Simpiens.ArtBaker");
            sb.AppendLine("// </auto-generated>");
            sb.AppendLine();
            sb.AppendLine("namespace Simpiens.Presentation.Art.Baked");
            sb.AppendLine("{");
            sb.AppendLine("    public static class BakedArtManifest");
            sb.AppendLine("    {");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "        public const ulong PackHash = {0}UL;", packHash));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "        public const int AssetCount = {0};", assets.Length));
            if (assets.Length > 0)
            {
                sb.AppendLine();
                for (int i = 0; i < assets.Length; i++)
                {
                    string constName = ToPascalIdentifier(assets[i].Id);
                    sb.AppendLine($"        public const string {constName} = \"{assets[i].Id}\";");
                }
            }
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        internal static string ToPascalIdentifier(string id)
        {
            var sb = new StringBuilder(id.Length);
            bool upper = true;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(upper ? char.ToUpperInvariant(c) : c);
                    upper = false;
                }
                else
                {
                    upper = true;
                }
            }
            if (sb.Length == 0 || char.IsDigit(sb[0])) sb.Insert(0, '_');
            return sb.ToString();
        }
    }
}
