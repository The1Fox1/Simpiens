using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Simpiens.ArtBaker;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Art.Baked;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Verification suite for Epic ART Plan 2 (ART-2): Agentic Aseprite Asset Studio &amp; <c>Simpiens.ArtBaker</c>.
    /// Proves pure-C# embedded <c>BakedArtPack.bin</c> decoding (zero Aseprite binary needed), deterministic re-baking,
    /// 2048x2048 atlas headroom, 0-byte modular paper-doll draw emission, and renders <c>render-output/studio-pilot-sheet.png</c>
    /// for visual inspection of the Tactics Ogre 32x48 / 64x32 vertical pilot.
    /// </summary>
    public class StudioArtTests
    {
        [Fact]
        public void BakedSpritesLoadsAllPilotAssetsWithExactTagsAndPivots()
        {
            Assert.True(BakedSprites.HasBakedArt, "Embedded BakedArtPack.bin should contain baked ART-2 pilot assets.");
            var pack = BakedSprites.Pack;
            Assert.Equal(BakedArtPackCodec.CurrentVersion, pack.FormatVersion);
            Assert.Equal(BakedArtManifest.AssetCount, pack.Assets.Length);
            Assert.Equal(BakedArtManifest.PackHash, pack.PackHash);
            Assert.Equal(6, pack.Assets.Length);

            // Lane B 32x48 4-way modular crawler layers
            string[] crawlerIds =
            {
                BakedArtManifest.PilotCrawlerBody,
                BakedArtManifest.PilotCrawlerTunic,
                BakedArtManifest.PilotIronHelm,
                BakedArtManifest.PilotPickaxe,
            };
            string[] expectedTags = { "idle_se", "walk_se", "harvest_se", "idle_ne", "walk_ne", "harvest_ne" };
            foreach (string id in crawlerIds)
            {
                Assert.True(BakedSprites.TryGet(id, out var asset), $"Missing baked asset '{id}'.");
                Assert.Equal(32, asset.Width);
                Assert.Equal(48, asset.Height);
                Assert.InRange(asset.PivotX, 0.45f, 0.55f);
                Assert.InRange(asset.PivotY, 0.88f, 0.96f);
                Assert.True(asset.TryGetLayer("body", out var body));
                Assert.Equal(20, body.FrameCount);
                Assert.True(body.HasVisiblePixels);
                foreach (string tagName in expectedTags)
                {
                    Assert.True(asset.TryGetTag(tagName, out var tag), $"{id}: missing tag {tagName}");
                    Assert.True(tag.FrameCount >= 2);
                    Assert.True(tag.AverageFps(body.DurationsMs) > 0f);
                }
            }
            Assert.True(pack.Get(BakedArtManifest.PilotCrawlerBody).TryGetLayer("shadow", out var shadowLayer));
            Assert.True(shadowLayer.HasVisiblePixels);

            // Lane A / Pilot 64x56 Forge (shadow + body + emissive) & 64x68 Stone Wall (full + cutaway)
            var forge = pack.Get(BakedArtManifest.PilotForge);
            Assert.Equal(64, forge.Width);
            Assert.Equal(56, forge.Height);
            Assert.True(forge.TryGetLayer("shadow", out _));
            Assert.True(forge.TryGetLayer("body", out var forgeBody));
            Assert.True(forge.TryGetLayer("emissive", out var forgeEmissive));
            Assert.Equal(3, forgeBody.FrameCount);
            Assert.True(forgeEmissive.HasVisiblePixels);
            Assert.True(forge.TryGetTag("unlit", out var unlitTag) && unlitTag.FrameCount == 1);
            Assert.True(forge.TryGetTag("lit", out var litTag) && litTag.FrameCount == 2);

            var wall = pack.Get(BakedArtManifest.PilotStoneWall);
            Assert.Equal(64, wall.Width);
            Assert.Equal(68, wall.Height);
            Assert.True(wall.TryGetTag("full", out _));
            Assert.True(wall.TryGetTag("cutaway", out _));
        }

        [Fact]
        public void ArtBakerReBakesByteIdenticalToCommittedPack()
        {
            // Inside Podman CI only dotnet/ and Baselines/ are staged; art-src/ lives on the full checkout.
            string manifestPath = ArtBakeEngine.ManifestPath(Repo.Root);
            if (!File.Exists(manifestPath)) return;

            var first = ArtBakeEngine.Bake(Repo.Root);
            var second = ArtBakeEngine.Bake(Repo.Root);
            Assert.Equal(first.PackBytes, second.PackBytes);
            Assert.Equal(first.ManifestCode, second.ManifestCode);

            string committedPackPath = ArtBakeEngine.OutputPackPath(Repo.Root);
            Assert.True(File.Exists(committedPackPath), $"Committed pack missing at {committedPackPath}");
            Assert.Equal(File.ReadAllBytes(committedPackPath), first.PackBytes);
            Assert.Equal(BakedArtManifest.PackHash, first.Pack.PackHash);
        }

        [Fact]
        public void AtlasLayoutFitsExistingWorldSheetPlusTacticsOgrePilot()
        {
            var combined = new List<PixelSprite>(SpriteSheets.World.Count + BakedSprites.Pack.AllSprites.Count);
            for (int i = 0; i < SpriteSheets.World.Count; i++) combined.Add(SpriteSheets.World[i]);
            for (int i = 0; i < BakedSprites.Pack.AllSprites.Count; i++) combined.Add(BakedSprites.Pack.AllSprites[i]);

            var layout = AtlasLayout.Pack(combined, gutter: SpriteSheets.Gutter(DrawSheet.World));
            Assert.True(layout.Width <= AtlasLayout.MaxTextureSize, $"Combined atlas width {layout.Width} exceeds {AtlasLayout.MaxTextureSize}.");
            Assert.True(layout.Height <= AtlasLayout.MaxTextureSize, $"Combined atlas height {layout.Height} exceeds {AtlasLayout.MaxTextureSize}.");
        }

        [Fact]
        public void ModularFourLayerCrawlerDrawAllocatesZeroBytes()
        {
            // Pre-resolve baked layers once at startup, then emit 5 modular DrawItems per crawler across 120 frames with 0 allocs.
            var body = BakedSprites.Pack.Get(BakedArtManifest.PilotCrawlerBody);
            var tunic = BakedSprites.Pack.Get(BakedArtManifest.PilotCrawlerTunic);
            var helm = BakedSprites.Pack.Get(BakedArtManifest.PilotIronHelm);
            var pick = BakedSprites.Pack.Get(BakedArtManifest.PilotPickaxe);
            var walkSe = body.Tag("walk_se");
            var list = new DrawList();
            var skinTint = new Rgba32(236, 198, 168);
            var tunicTint = new Rgba32(186, 72, 64);
            var white = new Rgba32(255, 255, 255);

            void EmitOneFrame(int tick)
            {
                list.Clear();
                int frame = walkSe.FromFrame + (tick % walkSe.FrameCount);
                for (int c = 0; c < 8; c++)
                {
                    float x = c * 1.5f;
                    float y = 2f;
                    float depth = x + y;
                    // 5-layer paper-doll stack: shadow -> body -> tunic -> helm -> pickaxe
                    ref var sh = ref list.Add(1, DrawRole.Shadow, depth, frame, x, y, body.Width, body.Height, white);
                    sh.PivotX = body.PivotX; sh.PivotY = body.PivotY; sh.SnapToPixel = true;
                    ref var bd = ref list.Add(2, DrawRole.Crawler, depth, 100 + frame, x, y, body.Width, body.Height, skinTint);
                    bd.PivotX = body.PivotX; bd.PivotY = body.PivotY; bd.SnapToPixel = true;
                    ref var tn = ref list.Add(2, DrawRole.Crawler, depth, 200 + frame, x, y, tunic.Width, tunic.Height, tunicTint);
                    tn.PivotX = tunic.PivotX; tn.PivotY = tunic.PivotY; tn.SnapToPixel = true;
                    ref var hl = ref list.Add(2, DrawRole.Crawler, depth, 300 + frame, x, y, helm.Width, helm.Height, white);
                    hl.PivotX = helm.PivotX; hl.PivotY = helm.PivotY; hl.SnapToPixel = true;
                    ref var pk = ref list.Add(2, DrawRole.Crawler, depth, 400 + frame, x, y, pick.Width, pick.Height, white);
                    pk.PivotX = pick.PivotX; pk.PivotY = pick.PivotY; pk.SnapToPixel = true;
                }
                list.Sort();
            }

            AllocationCheck.AssertZero(() =>
            {
                for (int t = 1; t <= 120; t++) EmitOneFrame(t);
            }, warmup: 2, context: "5-layer modular Tactics Ogre crawler DrawList emission");
        }

        [Fact]
        public void WriteStudioPilotReviewSheet()
        {
            var fonts = FontLibrary.LoadFrom(AppContext.BaseDirectory);
            var titleFont = fonts[FontSet.Bold(14)];
            var labelFont = fonts[FontSet.Regular(10)];
            var pack = BakedSprites.Pack;

            var body = pack.Get(BakedArtManifest.PilotCrawlerBody);
            var tunic = pack.Get(BakedArtManifest.PilotCrawlerTunic);
            var helm = pack.Get(BakedArtManifest.PilotIronHelm);
            var pick = pack.Get(BakedArtManifest.PilotPickaxe);
            var forge = pack.Get(BakedArtManifest.PilotForge);
            var wall = pack.Get(BakedArtManifest.PilotStoneWall);

            var bodyShadow = body.Layer("shadow").Frames;
            var bodyMain = body.Layer("body").Frames;
            var tunicMain = tunic.Layer("body").Frames;
            var helmMain = helm.Layer("body").Frames;
            var pickMain = pick.Layer("body").Frames;

            var bg = new Rgba32(22, 24, 31);
            var cardFloor = new Rgba32(96, 90, 80);
            var nightBg = new Rgba32(16, 17, 24);
            var gold = new Rgba32(248, 184, 62);
            var textCol = new Rgba32(226, 224, 214);
            var white = new Rgba32(255, 255, 255);

            var canvas = new ReviewCanvas(1120, 760, bg);
            canvas.Write(titleFont, "Simpiens ART-2 Vertical Pilot - Tactics Ogre 64x32 / 32x48 Modular Studio Sheet", 18, 14, gold);

            // Section 1: 3 tinted crawler archetypes across all 4 facing directions (SE, SW flip, NE, NW flip) at 2x
            canvas.Write(titleFont, "1. Modular Paper-Doll Crawlers (32x48 @ 2x) - 3 Palettes x 4-Way Facing (SE / SW / NE / NW)", 18, 44, textCol);
            var archetypes = new (string Name, Rgba32 Skin, Rgba32 Tunic, bool WearHelm, bool HoldPick)[]
            {
                ("Crimson Warden", new Rgba32(236, 198, 168), new Rgba32(178, 62, 56), true, true),
                ("Cobalt Delver",  new Rgba32(198, 148, 114), new Rgba32(74, 118, 156), true, true),
                ("Moss Scout",     new Rgba32(142, 98, 72),   new Rgba32(88, 124, 68), false, true),
            };
            var facings = new (string Label, int Frame, bool Flip)[]
            {
                ("SE", body.Tag("idle_se").FromFrame, false),
                ("SW", body.Tag("idle_se").FromFrame, true),
                ("NE", body.Tag("idle_ne").FromFrame, false),
                ("NW", body.Tag("idle_ne").FromFrame, true),
            };

            for (int a = 0; a < archetypes.Length; a++)
            {
                var arch = archetypes[a];
                int bx = 18 + a * 362;
                int by = 70;
                FillRect(canvas, bx, by, 344, 134, cardFloor);
                canvas.Write(labelFont, arch.Name, bx + 8, by + 6, bg);
                for (int d = 0; d < facings.Length; d++)
                {
                    var f = facings[d];
                    int cx = bx + 10 + d * 82;
                    int cy = by + 22;
                    BlitCrawler(canvas, bodyShadow[f.Frame], bodyMain[f.Frame], tunicMain[f.Frame],
                        arch.WearHelm ? helmMain[f.Frame] : null, arch.HoldPick ? pickMain[f.Frame] : null,
                        cx, cy, scale: 2, flipX: f.Flip, arch.Skin, arch.Tunic);
                    canvas.Write(labelFont, f.Label, cx + 24, cy + 94, bg);
                }
            }

            // Section 2: Full 4-frame Walk & Harvest loops (SE & NE) at 2x
            canvas.Write(titleFont, "2. 4-Frame Walk & Harvest Loops (Crimson Warden, SE front-right & NE back-right @ 2x)", 18, 220, textCol);
            var strips = new (string Label, string Tag, int X, int Y)[]
            {
                ("walk_se (4f)",    "walk_se",    18,  246),
                ("harvest_se (4f)", "harvest_se", 390, 246),
                ("walk_ne (4f)",    "walk_ne",    18,  380),
                ("harvest_ne (4f)", "harvest_ne", 390, 380),
            };
            var warden = archetypes[0];
            foreach (var s in strips)
            {
                var tag = body.Tag(s.Tag);
                FillRect(canvas, s.X, s.Y, 354, 122, cardFloor);
                canvas.Write(labelFont, s.Label, s.X + 8, s.Y + 6, bg);
                for (int k = 0; k < tag.FrameCount; k++)
                {
                    int f = tag.FromFrame + k;
                    BlitCrawler(canvas, bodyShadow[f], bodyMain[f], tunicMain[f], helmMain[f], pickMain[f],
                        s.X + 12 + k * 84, s.Y + 20, scale: 2, flipX: false, warden.Skin, warden.Tunic);
                }
            }

            // 1x native scale preview strip on right of Section 2
            FillRect(canvas, 766, 246, 336, 256, cardFloor);
            canvas.Write(labelFont, "Native 1x Scale (32x48 Crawlers + 64x56 Forge + 64x68 Wall)", 774, 254, bg);
            // Tiled 3-wide seamless 64x68 wall backdrop at 1x
            var wallFull = wall.Layer("body").Frames[wall.Tag("full").FromFrame];
            var wallCut = wall.Layer("body").Frames[wall.Tag("cutaway").FromFrame];
            BlitSprite(canvas, wallFull, 830, 286, 1, false, white);
            BlitSprite(canvas, wallFull, 862, 302, 1, false, white);
            BlitSprite(canvas, wallFull, 894, 318, 1, false, white);
            // Lit forge & 3 crawlers standing at exact 1:1 Tactics Ogre scale!
            var forgeShadow = forge.Layer("shadow").Frames[1];
            var forgeLit = forge.Layer("body").Frames[1];
            BlitSprite(canvas, forgeShadow, 784, 360, 1, false, white);
            BlitSprite(canvas, forgeLit, 784, 360, 1, false, white);
            BlitCrawler(canvas, bodyShadow[0], bodyMain[0], tunicMain[0], helmMain[0], pickMain[0], 860, 394, 1, false, archetypes[0].Skin, archetypes[0].Tunic);
            BlitCrawler(canvas, bodyShadow[2], bodyMain[2], tunicMain[2], helmMain[2], pickMain[2], 910, 412, 1, true,  archetypes[1].Skin, archetypes[1].Tunic);
            BlitCrawler(canvas, bodyShadow[10], bodyMain[10], tunicMain[10], null, pickMain[10], 956, 396, 1, false, archetypes[2].Skin, archetypes[2].Tunic);
            BlitSprite(canvas, wallCut, 996, 378, 1, false, white);

            // Section 3: Forge (unlit, lit0, lit1, night emissive) & Stone Wall (full + cutaway) at 2x
            canvas.Write(titleFont, "3. Tactics Ogre 64x56 Forge (Unlit / Lit / Emissive) & Seamless 64x68 Stone Wall (@ 2x)", 18, 520, textCol);
            FillRect(canvas, 18, 546, 560, 194, cardFloor);
            string[] forgeLabels = { "forge unlit", "forge lit f0", "forge lit f1" };
            for (int f = 0; f < 3; f++)
            {
                int fx = 28 + f * 136;
                BlitSprite(canvas, forge.Layer("shadow").Frames[f], fx, 574, 2, false, white);
                BlitSprite(canvas, forge.Layer("body").Frames[f], fx, 574, 2, false, white);
                canvas.Write(labelFont, forgeLabels[f], fx + 22, 694, bg);
            }
            // Night emissive isolation card
            FillRect(canvas, 440, 558, 130, 170, nightBg);
            BlitSprite(canvas, forge.Layer("body").Frames[1], 442, 574, 2, false, new Rgba32(95, 102, 130));
            BlitSprite(canvas, forge.Layer("emissive").Frames[1], 442, 574, 2, false, white);
            canvas.Write(labelFont, "night + emissive", 456, 696, gold);

            // Seamless 2x wall run
            FillRect(canvas, 594, 546, 508, 194, nightBg);
            BlitSprite(canvas, wallFull, 610, 560, 2, false, white);
            BlitSprite(canvas, wallFull, 674, 592, 2, false, white);
            BlitSprite(canvas, wallCut,  830, 568, 2, false, white);
            BlitSprite(canvas, wallCut,  894, 600, 2, false, white);
            canvas.Write(labelFont, "full wall (seamless 2x)", 616, 720, textCol);
            canvas.Write(labelFont, "cutaway wall (seamless 2x)", 840, 720, textCol);

            canvas.Save("studio-pilot-sheet.png");
            string outPath = Path.Combine(AppContext.BaseDirectory, "render-output", "studio-pilot-sheet.png");
            Assert.True(File.Exists(outPath) && new FileInfo(outPath).Length > 1024);
        }

        private static void BlitCrawler(
            ReviewCanvas canvas,
            PixelSprite shadow,
            PixelSprite body,
            PixelSprite tunic,
            PixelSprite helm,
            PixelSprite pick,
            int x,
            int y,
            int scale,
            bool flipX,
            Rgba32 skinTint,
            Rgba32 tunicTint)
        {
            var white = new Rgba32(255, 255, 255);
            BlitSprite(canvas, shadow, x, y, scale, flipX, white);
            BlitSprite(canvas, body, x, y, scale, flipX, skinTint);
            BlitSprite(canvas, tunic, x, y, scale, flipX, tunicTint);
            if (helm != null) BlitSprite(canvas, helm, x, y, scale, flipX, white);
            if (pick != null) BlitSprite(canvas, pick, x, y, scale, flipX, white);
        }

        private static void BlitSprite(ReviewCanvas canvas, PixelSprite sprite, int x, int y, int scale, bool flipX, Rgba32 tint)
        {
            int w = sprite.Width, h = sprite.Height;
            var px = sprite.Pixels;
            var rgba = canvas.Rgba;
            int cw = canvas.Width, ch = canvas.Height;
            for (int sy = 0; sy < h; sy++)
            {
                for (int sx = 0; sx < w; sx++)
                {
                    int srcX = flipX ? (w - 1 - sx) : sx;
                    var c = px[sy * w + srcX];
                    if (c.A == 0) continue;
                    byte tr = (byte)(c.R * tint.R / 255);
                    byte tg = (byte)(c.G * tint.G / 255);
                    byte tb = (byte)(c.B * tint.B / 255);
                    float a = (c.A / 255f) * (tint.A / 255f);
                    for (int dy = 0; dy < scale; dy++)
                    {
                        int cy = y + sy * scale + dy;
                        if (cy < 0 || cy >= ch) continue;
                        for (int dx = 0; dx < scale; dx++)
                        {
                            int cx = x + sx * scale + dx;
                            if (cx < 0 || cx >= cw) continue;
                            int idx = (cy * cw + cx) * 4;
                            rgba[idx] = (byte)(tr * a + rgba[idx] * (1f - a) + 0.5f);
                            rgba[idx + 1] = (byte)(tg * a + rgba[idx + 1] * (1f - a) + 0.5f);
                            rgba[idx + 2] = (byte)(tb * a + rgba[idx + 2] * (1f - a) + 0.5f);
                            rgba[idx + 3] = 255;
                        }
                    }
                }
            }
        }

        private static void FillRect(ReviewCanvas canvas, int x, int y, int w, int h, Rgba32 c)
        {
            var rgba = canvas.Rgba;
            int cw = canvas.Width, ch = canvas.Height;
            for (int py = Math.Max(0, y); py < Math.Min(ch, y + h); py++)
            {
                for (int px = Math.Max(0, x); px < Math.Min(cw, x + w); px++)
                {
                    int idx = (py * cw + px) * 4;
                    rgba[idx] = c.R;
                    rgba[idx + 1] = c.G;
                    rgba[idx + 2] = c.B;
                    rgba[idx + 3] = 255;
                }
            }
        }
    }
}
