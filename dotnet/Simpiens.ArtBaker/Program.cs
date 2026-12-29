using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Simpiens.ArtBaker
{
    /// <summary>
    /// CLI entry point for Simpiens' offline Aseprite baker (Epic ART Plan 2, ART-2).
    /// Usage:
    ///   dotnet run --project dotnet/Simpiens.ArtBaker [--repo &lt;path&gt;]
    ///   dotnet run --project dotnet/Simpiens.ArtBaker --check [--repo &lt;path&gt;]
    /// </summary>
    internal static class Program
    {
        public static int Main(string[] args)
        {
            bool checkOnly = false;
            string repoRoot = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--check") checkOnly = true;
                else if (args[i] == "--repo" && i + 1 < args.Length) repoRoot = args[++i];
                else
                {
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    Console.Error.WriteLine("Usage: Simpiens.ArtBaker [--check] [--repo <path>]");
                    return 2;
                }
            }

            repoRoot ??= FindRepoRoot();
            if (repoRoot == null)
            {
                Console.Error.WriteLine("Could not locate repository root containing art-src/art-manifest.json.");
                return 2;
            }

            var result = ArtBakeEngine.Bake(repoRoot);
            string packPath = ArtBakeEngine.OutputPackPath(repoRoot);
            string manifestPath = ArtBakeEngine.OutputManifestPath(repoRoot);

            if (checkOnly)
            {
                bool ok = true;
                if (!File.Exists(packPath))
                {
                    Console.Error.WriteLine($"STALE: {packPath} is missing.");
                    ok = false;
                }
                else
                {
                    var existing = Simpiens.Presentation.Art.Baked.BakedArtPackCodec.Decode(File.ReadAllBytes(packPath));
                    if (existing.PackHash != result.Pack.PackHash || existing.Assets.Length != result.Pack.Assets.Length)
                    {
                        Console.Error.WriteLine($"STALE: {packPath} does not match art-src/art-manifest.json (hash {existing.PackHash}UL != {result.Pack.PackHash}UL).");
                        ok = false;
                    }
                }
                if (!File.Exists(manifestPath) || !string.Equals(NormalizeNewlines(File.ReadAllText(manifestPath, Encoding.UTF8)), NormalizeNewlines(result.ManifestCode), StringComparison.Ordinal))
                {
                    Console.Error.WriteLine($"STALE: {manifestPath} does not match art-src/art-manifest.json.");
                    ok = false;
                }
                if (!ok)
                {
                    Console.Error.WriteLine("Run: dotnet run --project dotnet/Simpiens.ArtBaker");
                    return 1;
                }
                Console.WriteLine($"OK: BakedArtPack.bin ({result.PackBytes.Length} B, {result.Pack.Assets.Length} assets, hash {result.Pack.PackHash}UL) is up to date.");
                return 0;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(packPath)!);
            File.WriteAllBytes(packPath, result.PackBytes);
            File.WriteAllText(manifestPath, result.ManifestCode, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Console.WriteLine($"Baked {result.Pack.Assets.Length} asset(s), {result.Pack.AllSprites.Count} sprite frame(s) -> {packPath} ({result.PackBytes.Length} B, hash {result.Pack.PackHash}UL).");
            return 0;
        }

        private static string NormalizeNewlines(string s) => s.Replace("\r\n", "\n");

        private static string FindRepoRoot()
        {
            for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "art-src", "art-manifest.json"))) return dir.FullName;
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "art-src", "art-manifest.json"))) return dir.FullName;
            return null;
        }
    }
}
