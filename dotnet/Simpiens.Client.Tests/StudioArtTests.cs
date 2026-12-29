using System;
using System.Collections.Generic;
using System.IO;
using Simpiens.ArtBaker;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Art.Baked;
using Simpiens.Presentation.Art.People;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Verification suite for Epic ART Plans 2–3 (ART-2/ART-3A): pure-C# embedded <c>BakedArtPack.bin</c> decoding
    /// (zero Aseprite binary needed), deterministic re-baking, 2048x2048 atlas headroom, 0-byte modular paper-doll
    /// draw emission, and <c>render-output/studio-pilot-sheet.png</c> visual review sheet.
    /// </summary>
    public class StudioArtTests
    {
        [Fact]
        public void BakedSpritesLoadsAllArt3AssetsWithExactTagsAndPivots()
        {
            Assert.True(BakedSprites.HasBakedArt, "Embedded BakedArtPack.bin should contain baked Tactics Ogre assets.");
            var pack = BakedSprites.Pack;
            Assert.Equal(BakedArtPackCodec.CurrentVersion, pack.FormatVersion);
            Assert.Equal(BakedArtManifest.AssetCount, pack.Assets.Length);
            Assert.Equal(BakedArtManifest.PackHash, pack.PackHash);
            Assert.Equal(91, pack.Assets.Length);

            string[] crawlerIds =
            {
                BakedArtManifest.CrawlerBody,
                BakedArtManifest.CrawlerFace,
                BakedArtManifest.CrawlerBeard,
                BakedArtManifest.CrawlerTrousers,
                BakedArtManifest.CrawlerTunic,
                BakedArtManifest.CrawlerHairShort,
                BakedArtManifest.CrawlerHairLong,
                BakedArtManifest.CrawlerHairPonytail,
                BakedArtManifest.CrawlerHairCurls,
                BakedArtManifest.CrawlerHairMohawk,
                BakedArtManifest.CrawlerTabard,
                BakedArtManifest.CrawlerArmourCoat,
                BakedArtManifest.CrawlerHelmIron,
                BakedArtManifest.CrawlerToolPickaxe,
                BakedArtManifest.CrawlerWeaponBlade,
                BakedArtManifest.CrawlerWeaponBow,
            };
            string[] expectedTags =
            {
                "idle_se", "walk_se", "work_se", "seated_se", "sleep_se", "collapsed_se",
                "idle_ne", "walk_ne", "work_ne", "seated_ne", "sleep_ne", "collapsed_ne",
            };
            foreach (string id in crawlerIds)
            {
                Assert.True(BakedSprites.TryGet(id, out var asset), $"Missing baked asset '{id}'.");
                Assert.Equal(32, asset.Width);
                Assert.Equal(48, asset.Height);
                Assert.InRange(asset.PivotX, 0.45f, 0.55f);
                Assert.InRange(asset.PivotY, 0.88f, 0.96f);
                Assert.True(asset.TryGetLayer("body", out var body));
                Assert.Equal(28, body.FrameCount);
                Assert.True(body.HasVisiblePixels);
                foreach (string tagName in expectedTags)
                {
                    Assert.True(asset.TryGetTag(tagName, out var tag), $"{id}: missing tag {tagName}");
                    Assert.True(tag.FrameCount >= 1);
                }
            }
            Assert.True(pack.Get(BakedArtManifest.CrawlerBody).TryGetLayer("shadow", out var shadowLayer));
            Assert.True(shadowLayer.HasVisiblePixels);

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

            // ART-4B Wave 1: creatures, bosses & Descent Gate
            string[] emissiveProps =
            {
                "creature_burrow_rat", "creature_stone_beetle", "creature_cave_spinner",
                "boss_matriarch", "boss_gatekeeper", "prop_gate_sealed", "prop_gate_open",
                "prop_hearth", "node_glowstone", "prop_still", "prop_bar", "prop_kitchen",
                "prop_caravan", "decor_lantern", "decor_torch",
                "creature_crypt_stalker", "creature_obsidian_golem", "boss_warden_of_the_deep",
                "node_darkstone", "node_pale_moss",
            };
            foreach (string id in emissiveProps)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked ART-4B emissive asset '{id}'.");
                Assert.True(a.TryGetLayer("shadow", out _), $"{id}: missing shadow layer");
                Assert.True(a.TryGetLayer("body", out var bodyLayer) && bodyLayer.HasVisiblePixels, $"{id}: missing visible body layer");
                Assert.True(a.TryGetLayer("emissive", out var emLayer) && emLayer.HasVisiblePixels, $"{id}: missing visible emissive layer");
            }

            foreach (string id in new[] { "prop_still", "prop_kitchen" })
            {
                var a = pack.Get(id);
                Assert.True(a.TryGetTag("unlit", out _), $"{id}: missing unlit tag");
                Assert.True(a.TryGetTag("lit", out _), $"{id}: missing lit tag");
            }

            string[] solidProps =
            {
                "node_berry_bush", "node_ore_vein", "node_herb_patch",
                "prop_stall", "prop_bunk", "prop_brew_barrel", "prop_drill_yard", "prop_training_dummy",
                "decor_sign", "furniture_table", "furniture_stool", "furniture_chair", "furniture_bench",
                "decor_banner", "decor_plant", "decor_trophy", "prop_cairn",
            };
            foreach (string id in solidProps)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked ART-4B asset '{id}'.");
                Assert.True(a.TryGetLayer("shadow", out _), $"{id}: missing shadow layer");
                Assert.True(a.TryGetLayer("body", out var bodyLayer) && bodyLayer.HasVisiblePixels, $"{id}: missing visible body layer");
            }

            // ART-4B Wave 3: 12 landmarks, 5 creature cards, 3 cutscene backdrops, 8 walls & pillars
            string[] wave3Landmarks =
            {
                "landmark_well", "landmark_wheelbarrow", "landmark_mine_cart", "landmark_collapsed_timber",
                "landmark_mossy_stump", "landmark_ruin_pillar", "landmark_waystone", "landmark_drain_grate",
                "landmark_crystal_spire", "landmark_timber_stack", "landmark_weapon_rack", "landmark_fallen_statue",
            };
            foreach (string id in wave3Landmarks)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked Wave 3 landmark '{id}'.");
                Assert.True(a.TryGetLayer("body", out var bd) && bd.HasVisiblePixels, $"{id}: missing visible body layer");
                if (id != "landmark_drain_grate") Assert.True(a.TryGetLayer("shadow", out _), $"{id}: missing shadow layer");
                if (id == "landmark_crystal_spire") Assert.True(a.TryGetLayer("emissive", out var em) && em.HasVisiblePixels, $"{id}: missing emissive layer");
            }

            string[] wave3Cards =
            {
                "card_burrow_rat", "card_stone_beetle", "card_cave_spinner", "card_matriarch", "card_gatekeeper",
                "card_crypt_stalker", "card_obsidian_golem", "card_warden_of_the_deep",
            };
            foreach (string id in wave3Cards)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked Wave 3 card '{id}'.");
                Assert.Equal(48, a.Width);
                Assert.Equal(48, a.Height);
                Assert.Equal("card", a.Category);
            }

            string[] wave3Backdrops = { "backdrop_outpost", "backdrop_deep_seam", "backdrop_old_stair", "backdrop_descent", "backdrop_victory" };
            foreach (string id in wave3Backdrops)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked Wave 3 backdrop '{id}'.");
                Assert.Equal(320, a.Width);
                Assert.Equal(180, a.Height);
                Assert.Equal("backdrop", a.Category);
            }

            string[] storyBusts = { "bust_tara", "bust_bob", "bust_guild" };
            foreach (string id in storyBusts)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked story bust '{id}'.");
                Assert.Equal(64, a.Width);
                Assert.Equal(80, a.Height);
                Assert.Equal("bust", a.Category);
            }
            var backdropLayout = AtlasLayout.Pack(SpriteSheets.Backdrop, gutter: SpriteSheets.Gutter(DrawSheet.Backdrop));
            Assert.True(backdropLayout.Width <= AtlasLayout.MaxTextureSize && backdropLayout.Height <= AtlasLayout.MaxTextureSize,
                $"Backdrop atlas packed to {backdropLayout.Width}x{backdropLayout.Height}.");

            string[] wave3Walls =
            {
                "wall_stone", "wall_stone_low", "wall_stone_pillar", "wall_stone_pillar_low",
                "wall_timber", "wall_timber_low", "wall_timber_pillar", "wall_timber_pillar_low",
            };
            foreach (string id in wave3Walls)
            {
                Assert.True(BakedSprites.TryGet(id, out var a), $"Missing baked Wave 3 wall '{id}'.");
                Assert.Equal(64, a.Width);
                Assert.True(a.TryGetLayer("body", out var bd) && bd.HasVisiblePixels, $"{id}: missing visible body layer");
            }

            // Ensure non-world backdrops, cards & busts are excluded from SpriteSheets.World
            for (int i = 0; i < SpriteSheets.World.Count; i++)
            {
                string name = SpriteSheets.World[i].Name;
                Assert.DoesNotContain("Baked_backdrop_", name);
                Assert.DoesNotContain("Baked_card_", name);
                Assert.DoesNotContain("Baked_bust_", name);
            }
        }

        [Fact]
        public void ArtBakerReBakesByteIdenticalToCommittedPack()
        {
            string manifestPath = ArtBakeEngine.ManifestPath(Repo.Root);
            if (!File.Exists(manifestPath)) return;

            var first = ArtBakeEngine.Bake(Repo.Root);
            var second = ArtBakeEngine.Bake(Repo.Root);
            Assert.Equal(first.Pack.PackHash, second.Pack.PackHash);
            Assert.Equal(first.ManifestCode, second.ManifestCode);

            string committedPackPath = ArtBakeEngine.OutputPackPath(Repo.Root);
            Assert.True(File.Exists(committedPackPath), $"Committed pack missing at {committedPackPath}");
            var committed = BakedArtPackCodec.Decode(File.ReadAllBytes(committedPackPath));
            Assert.Equal(first.Pack.PackHash, committed.PackHash);
            Assert.Equal(first.Pack.Assets.Length, committed.Assets.Length);
            Assert.Equal(BakedArtManifest.PackHash, first.Pack.PackHash);
        }

        [Fact]
        public void AtlasLayoutFitsWorldSheetWithAllBakedTacticsOgreAssets()
        {
            var layout = AtlasLayout.Pack(SpriteSheets.World, gutter: SpriteSheets.Gutter(DrawSheet.World));
            Assert.True(layout.Width <= AtlasLayout.MaxTextureSize, $"World atlas width {layout.Width} exceeds {AtlasLayout.MaxTextureSize}.");
            Assert.True(layout.Height <= AtlasLayout.MaxTextureSize, $"World atlas height {layout.Height} exceeds {AtlasLayout.MaxTextureSize}.");
        }

        [Fact]
        public void ModularFourLayerCrawlerDrawAllocatesZeroBytes()
        {
            var body = BakedSprites.Pack.Get(BakedArtManifest.CrawlerBody);
            var tunic = BakedSprites.Pack.Get(BakedArtManifest.CrawlerTunic);
            var helm = BakedSprites.Pack.Get(BakedArtManifest.CrawlerHelmIron);
            var pick = BakedSprites.Pack.Get(BakedArtManifest.CrawlerToolPickaxe);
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

            var body = pack.Get(BakedArtManifest.CrawlerBody);
            var face = pack.Get(BakedArtManifest.CrawlerFace);
            var beard = pack.Get(BakedArtManifest.CrawlerBeard);
            var trousers = pack.Get(BakedArtManifest.CrawlerTrousers);
            var tunic = pack.Get(BakedArtManifest.CrawlerTunic);
            var hairShort = pack.Get(BakedArtManifest.CrawlerHairShort);
            var hairLong = pack.Get(BakedArtManifest.CrawlerHairLong);
            var hairPonytail = pack.Get(BakedArtManifest.CrawlerHairPonytail);
            var hairCurls = pack.Get(BakedArtManifest.CrawlerHairCurls);
            var hairMohawk = pack.Get(BakedArtManifest.CrawlerHairMohawk);
            var tabard = pack.Get(BakedArtManifest.CrawlerTabard);
            var armour = pack.Get(BakedArtManifest.CrawlerArmourCoat);
            var helm = pack.Get(BakedArtManifest.CrawlerHelmIron);
            var pick = pack.Get(BakedArtManifest.CrawlerToolPickaxe);
            var blade = pack.Get(BakedArtManifest.CrawlerWeaponBlade);
            var bow = pack.Get(BakedArtManifest.CrawlerWeaponBow);
            var forge = pack.Get(BakedArtManifest.PilotForge);
            var wall = pack.Get(BakedArtManifest.PilotStoneWall);

            var bg = new Rgba32(22, 24, 31);
            var cardFloor = new Rgba32(96, 90, 80);
            var nightBg = new Rgba32(16, 17, 24);
            var gold = new Rgba32(248, 184, 62);
            var textCol = new Rgba32(226, 224, 214);
            var white = new Rgba32(255, 255, 255);

            var canvas = new ReviewCanvas(1120, 960, bg);
            canvas.Write(titleFont, "Simpiens Rounded Crawler Polish - Organic Bodies, Pixel-Sharp Faces, Beard & 5 Hairstyles", 18, 14, gold);

            // Section 1: 3 archetypes (Guild Knight w/ Armour+Tabard+Blade, Archer w/ Long Hair+Bow, Miner w/ Short Hair+Pickaxe) x 4 facings
            canvas.Write(titleFont, "1. Modular Archetypes (32x48 @ 2x) - Knight (Armour+Tabard+Helm+Face), Archer (LongHair+Bow), Miner (ShortHair+Beard+Pick)", 18, 44, textCol);
            var facings = new (string Label, int Frame, bool Flip)[]
            {
                ("SE", body.Tag("idle_se").FromFrame, false),
                ("SW", body.Tag("idle_se").FromFrame, true),
                ("NE", body.Tag("idle_ne").FromFrame, false),
                ("NW", body.Tag("idle_ne").FromFrame, true),
            };

            string[] archNames = { "Guild Knight", "Moss Archer", "Delver Miner" };
            for (int a = 0; a < 3; a++)
            {
                int bx = 18 + a * 362;
                int by = 70;
                FillRect(canvas, bx, by, 344, 134, cardFloor);
                canvas.Write(labelFont, archNames[a], bx + 8, by + 6, bg);
                for (int d = 0; d < facings.Length; d++)
                {
                    var f = facings[d];
                    int cx = bx + 10 + d * 82;
                    int cy = by + 22;
                    BlitSprite(canvas, body.Layer("shadow").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                    if (a == 0)
                    {
                        BlitSprite(canvas, body.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(236, 198, 168));
                        BlitSprite(canvas, face.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                        BlitSprite(canvas, trousers.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(74, 82, 96));
                        BlitSprite(canvas, tunic.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(178, 62, 56));
                        BlitSprite(canvas, armour.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(168, 178, 192));
                        BlitSprite(canvas, tabard.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                        BlitSprite(canvas, helm.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(178, 188, 200));
                        BlitSprite(canvas, blade.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(224, 232, 240));
                    }
                    else if (a == 1)
                    {
                        BlitSprite(canvas, body.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(204, 152, 118));
                        BlitSprite(canvas, face.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                        BlitSprite(canvas, trousers.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(112, 82, 56));
                        BlitSprite(canvas, tunic.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(94, 128, 68));
                        BlitSprite(canvas, hairLong.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(188, 92, 46));
                        BlitSprite(canvas, bow.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                    }
                    else
                    {
                        BlitSprite(canvas, body.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(182, 130, 96));
                        BlitSprite(canvas, face.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                        BlitSprite(canvas, trousers.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(84, 90, 102));
                        BlitSprite(canvas, tunic.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(218, 166, 68));
                        BlitSprite(canvas, beard.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(84, 62, 52));
                        BlitSprite(canvas, hairShort.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, new Rgba32(84, 62, 52));
                        BlitSprite(canvas, pick.Layer("body").Frames[f.Frame], cx, cy, 2, f.Flip, white);
                    }
                    canvas.Write(labelFont, f.Label, cx + 24, cy + 94, bg);
                }
            }

            // Section 2: Walk, Work, Seated, Sleep & Collapsed poses
            canvas.Write(titleFont, "2. Walk (4f), Work (4f), Seated, Sleep & Collapsed Poses (@ 2x)", 18, 220, textCol);
            FillRect(canvas, 18, 246, 354, 122, cardFloor);
            canvas.Write(labelFont, "walk_se (4f)", 26, 252, bg);
            var walkTag = body.Tag("walk_se");
            for (int k = 0; k < walkTag.FrameCount; k++)
                DrawMiner(canvas, body, face, trousers, tunic, hairShort, null, pick, walkTag.FromFrame + k, 30 + k * 84, 266, 2, false);

            FillRect(canvas, 390, 246, 354, 122, cardFloor);
            canvas.Write(labelFont, "work_se (4f)", 398, 252, bg);
            var workTag = body.Tag("work_se");
            for (int k = 0; k < workTag.FrameCount; k++)
                DrawMiner(canvas, body, face, trousers, tunic, hairShort, null, pick, workTag.FromFrame + k, 402 + k * 84, 266, 2, false);

            FillRect(canvas, 18, 380, 726, 122, cardFloor);
            canvas.Write(labelFont, "seated_se / seated_ne / sleep_se / collapsed_se", 26, 386, bg);
            int[] poseFrames =
            {
                body.Tag("seated_se").FromFrame,
                body.Tag("seated_ne").FromFrame,
                body.Tag("sleep_se").FromFrame,
                body.Tag("collapsed_se").FromFrame,
            };
            for (int k = 0; k < poseFrames.Length; k++)
                DrawMiner(canvas, body, face, trousers, tunic, hairShort, null, null, poseFrames[k], 40 + k * 170, 400, 2, false);

            // Native 1x scene preview
            FillRect(canvas, 766, 246, 336, 256, cardFloor);
            canvas.Write(labelFont, "Native 1x Scale (64x32 Tiles, 32x48 Crawlers)", 774, 254, bg);
            var wallFull = wall.Layer("body").Frames[wall.Tag("full").FromFrame];
            var wallCut = wall.Layer("body").Frames[wall.Tag("cutaway").FromFrame];
            BlitSprite(canvas, wallFull, 830, 286, 1, false, white);
            BlitSprite(canvas, wallFull, 862, 302, 1, false, white);
            BlitSprite(canvas, wallFull, 894, 318, 1, false, white);
            BlitSprite(canvas, forge.Layer("shadow").Frames[1], 784, 360, 1, false, white);
            BlitSprite(canvas, forge.Layer("body").Frames[1], 784, 360, 1, false, white);
            DrawMiner(canvas, body, face, trousers, tunic, hairShort, beard, pick, 0, 860, 394, 1, false);
            DrawMiner(canvas, body, face, trousers, tunic, hairLong, null, bow, 2, 910, 412, 1, true);
            DrawMiner(canvas, body, face, trousers, tunic, hairPonytail, null, blade, 14, 956, 396, 1, false);
            BlitSprite(canvas, wallCut, 996, 378, 1, false, white);

            // Section 3: Forge & Wall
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
            FillRect(canvas, 440, 558, 130, 170, nightBg);
            BlitSprite(canvas, forge.Layer("body").Frames[1], 442, 574, 2, false, new Rgba32(95, 102, 130));
            BlitSprite(canvas, forge.Layer("emissive").Frames[1], 442, 574, 2, false, white);
            canvas.Write(labelFont, "night + emissive", 456, 696, gold);

            FillRect(canvas, 594, 546, 508, 194, nightBg);
            BlitSprite(canvas, wallFull, 610, 560, 2, false, white);
            BlitSprite(canvas, wallFull, 674, 592, 2, false, white);
            BlitSprite(canvas, wallCut, 830, 568, 2, false, white);
            BlitSprite(canvas, wallCut, 894, 600, 2, false, white);
            canvas.Write(labelFont, "full wall (seamless 2x)", 616, 720, textCol);
            canvas.Write(labelFont, "cutaway wall (seamless 2x)", 840, 720, textCol);

            // Section 4: Close-up 4x lineup of ALL 5 hairstyles + shaved + beard + helm (SE + NE)
            canvas.Write(titleFont, "4. Face & Hairstyle Lineup @ 3x Zoom (Shaved, Short, Long, Ponytail, Curls, Mohawk, Beard, Helm+Face)", 18, 756, gold);
            FillRect(canvas, 18, 782, 1084, 166, cardFloor);
            var lineup = new (string Label, BakedAsset Hair, BakedAsset BeardAsset, BakedAsset HelmAsset, Rgba32 HairTint, Rgba32 TunicTint, int Frame)[]
            {
                ("shaved", null, null, null, white, new Rgba32(168, 92, 62), 0),
                ("short", hairShort, null, null, new Rgba32(96, 62, 38), new Rgba32(76, 128, 168), 0),
                ("long", hairLong, null, null, new Rgba32(188, 92, 46), new Rgba32(94, 128, 68), 0),
                ("ponytail SE", hairPonytail, null, null, new Rgba32(62, 52, 68), new Rgba32(178, 62, 56), 0),
                ("ponytail NE", hairPonytail, null, null, new Rgba32(62, 52, 68), new Rgba32(178, 62, 56), 14),
                ("curls", hairCurls, null, null, new Rgba32(128, 64, 168), new Rgba32(218, 166, 68), 0),
                ("mohawk", hairMohawk, null, null, new Rgba32(198, 74, 48), new Rgba32(84, 96, 124), 0),
                ("beard+short", hairShort, beard, null, new Rgba32(84, 58, 36), new Rgba32(158, 86, 52), 0),
                ("helm+beard", null, beard, helm, new Rgba32(114, 78, 44), new Rgba32(178, 62, 56), 0),
            };
            for (int i = 0; i < lineup.Length; i++)
            {
                var item = lineup[i];
                int lx = 26 + i * 119;
                int ly = 788;
                BlitSprite(canvas, body.Layer("shadow").Frames[item.Frame], lx, ly, 3, false, white);
                BlitSprite(canvas, body.Layer("body").Frames[item.Frame], lx, ly, 3, false, new Rgba32(236, 198, 168));
                if (item.Frame < 14) BlitSprite(canvas, face.Layer("body").Frames[item.Frame], lx, ly, 3, false, white);
                BlitSprite(canvas, trousers.Layer("body").Frames[item.Frame], lx, ly, 3, false, new Rgba32(74, 82, 96));
                BlitSprite(canvas, tunic.Layer("body").Frames[item.Frame], lx, ly, 3, false, item.TunicTint);
                if (item.BeardAsset != null) BlitSprite(canvas, item.BeardAsset.Layer("body").Frames[item.Frame], lx, ly, 3, false, item.HairTint);
                if (item.Hair != null) BlitSprite(canvas, item.Hair.Layer("body").Frames[item.Frame], lx, ly, 3, false, item.HairTint);
                if (item.HelmAsset != null) BlitSprite(canvas, item.HelmAsset.Layer("body").Frames[item.Frame], lx, ly, 3, false, new Rgba32(178, 188, 200));
                canvas.Write(labelFont, item.Label, lx + 12, ly + 144, bg);
            }

            canvas.Save("studio-pilot-sheet.png");
            string outPath = Path.Combine(AppContext.BaseDirectory, "render-output", "studio-pilot-sheet.png");
            Assert.True(File.Exists(outPath) && new FileInfo(outPath).Length > 1024);
        }

        private static void DrawMiner(ReviewCanvas canvas, BakedAsset body, BakedAsset face, BakedAsset trousers, BakedAsset tunic, BakedAsset hair, BakedAsset beard, BakedAsset hand, int frame, int x, int y, int scale, bool flipX)
        {
            var white = new Rgba32(255, 255, 255);
            BlitSprite(canvas, body.Layer("shadow").Frames[frame], x, y, scale, flipX, white);
            BlitSprite(canvas, body.Layer("body").Frames[frame], x, y, scale, flipX, new Rgba32(236, 198, 168));
            if (frame < 14) BlitSprite(canvas, face.Layer("body").Frames[frame], x, y, scale, flipX, white);
            BlitSprite(canvas, trousers.Layer("body").Frames[frame], x, y, scale, flipX, new Rgba32(84, 78, 70));
            BlitSprite(canvas, tunic.Layer("body").Frames[frame], x, y, scale, flipX, new Rgba32(178, 62, 56));
            if (beard != null && frame < 14) BlitSprite(canvas, beard.Layer("body").Frames[frame], x, y, scale, flipX, new Rgba32(94, 58, 36));
            BlitSprite(canvas, hair.Layer("body").Frames[frame], x, y, scale, flipX, new Rgba32(94, 58, 36));
            if (hand != null) BlitSprite(canvas, hand.Layer("body").Frames[frame], x, y, scale, flipX, white);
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

        [Fact]
        public void WorldAtlasHasSignificantHeadroomForArt4B()
        {
            const long maxArea = (long)AtlasLayout.MaxTextureSize * AtlasLayout.MaxTextureSize;
            foreach (var order in new[] { AtlasOrder.TallestFirst, AtlasOrder.Reversed })
            {
                var world = AtlasLayout.Pack(SpriteSheets.World, gutter: SpriteSheets.Gutter(DrawSheet.World), order);
                var bodies = AtlasLayout.Pack(SpriteSheets.Bodies, gutter: SpriteSheets.Gutter(DrawSheet.Bodies), order);
                long worldArea = (long)world.Width * world.Height;
                double pct = 100.0 * worldArea / maxArea;
                Assert.True(world.Width <= AtlasLayout.MaxTextureSize && world.Height <= AtlasLayout.MaxTextureSize,
                    $"World ({order}) packed to {world.Width}x{world.Height}.");
                Assert.True(bodies.Width <= AtlasLayout.MaxTextureSize && bodies.Height <= AtlasLayout.MaxTextureSize,
                    $"Bodies ({order}) packed to {bodies.Width}x{bodies.Height}.");
                Assert.True(pct < 85.0,
                    $"World ({order}) packed to {world.Width}x{world.Height} ({pct:F1}% of 2048x2048); expected < 85% after ART-4B Wave 3.");
            }
        }

        [Fact]
        public void WriteArt4HeroShowcaseSheet()
        {
            var fonts = FontLibrary.LoadFrom(AppContext.BaseDirectory);
            var titleFont = fonts[FontSet.Bold(14)];
            var labelFont = fonts[FontSet.Regular(10)];
            var pack = BakedSprites.Pack;

            string[] wave1 =
            {
                "creature_burrow_rat", "creature_stone_beetle", "creature_cave_spinner",
                "boss_matriarch", "boss_gatekeeper", "prop_gate_sealed", "prop_gate_open",
            };
            string[] wave2a =
            {
                "prop_hearth", "node_berry_bush", "node_ore_vein", "node_herb_patch", "node_glowstone",
                "prop_stall", "prop_bunk", "prop_still", "prop_bar", "prop_brew_barrel",
                "prop_kitchen", "prop_drill_yard", "prop_training_dummy", "prop_caravan",
            };
            string[] wave2b =
            {
                "decor_sign", "furniture_table", "furniture_stool", "furniture_chair", "furniture_bench",
                "decor_lantern", "decor_torch", "decor_banner", "decor_plant", "decor_trophy", "prop_cairn",
            };

            const int cw = 1380, ch = 980;
            var canvas = new ReviewCanvas(cw, ch, new Rgba32(22, 24, 31));
            var dayFloor = new Rgba32(96, 90, 80);
            var nightFloor = new Rgba32(24, 24, 36);
            var gold = new Rgba32(248, 184, 62);
            var textCol = new Rgba32(226, 224, 214);
            var white = new Rgba32(255, 255, 255);

            canvas.Write(titleFont, "Simpiens ART-4B Hero Assets Showcase (32 Studio Assets: Wave 1 + Wave 2, 1x / 2x / Night Emissive)", 18, 12, gold);

            void DrawBand(string title, string[] ids, int topY, int cellH, bool nightTint)
            {
                canvas.Write(titleFont, title, 18, topY, textCol);
                int y = topY + 22;
                int x = 18;
                foreach (string id in ids)
                {
                    if (!pack.TryGet(id, out var asset)) continue;
                    int scale = Math.Max(1, Math.Min(2, Math.Min(116 / asset.Width, (cellH - 30) / asset.Height)));
                    int drawW = asset.Width * scale;
                    int drawH = asset.Height * scale;
                    int cellW = Math.Max(108, drawW + 20);
                    if (x + cellW > cw - 18)
                    {
                        x = 18;
                        y += cellH + 10;
                    }
                    FillRect(canvas, x, y, cellW, cellH, nightTint ? nightFloor : dayFloor);
                    int frame = asset.TryGetTag("lit", out var lit) ? lit.FromFrame : 0;
                    int bx = x + (cellW - drawW) / 2;
                    int by = y + cellH - 20 - drawH;
                    if (asset.TryGetLayer("shadow", out var sh) && frame < sh.FrameCount)
                        BlitSprite(canvas, sh.Frames[frame], bx, by, scale, false, white);
                    if (asset.TryGetLayer("body", out var bd) && frame < bd.FrameCount)
                        BlitSprite(canvas, bd.Frames[frame], bx, by, scale, false, nightTint ? new Rgba32(150, 155, 190) : white);
                    if (asset.TryGetLayer("emissive", out var em) && frame < em.FrameCount)
                        BlitSprite(canvas, em.Frames[frame], bx, by, scale, false, white);
                    string shortName = id.Replace("creature_", "").Replace("boss_", "").Replace("prop_", "").Replace("furniture_", "").Replace("decor_", "").Replace("node_", "");
                    canvas.Write(labelFont, $"{shortName} ({asset.Width}x{asset.Height})", x + 4, y + cellH - 15, textCol);
                    x += cellW + 8;
                }
            }

            DrawBand("1. Wave 1: Creatures, Bosses & Monumental Descent Gate (day)", wave1, 42, 165, nightTint: false);
            DrawBand("2. Wave 2A: Outpost Hearth, Resource Nodes, Stations, Stall, Bunk & Caravan (day)", wave2a, 240, 138, nightTint: false);
            DrawBand("3. Wave 2B: Furnishings, Decor, Sign & Memorial Cairn (day)", wave2b, 558, 114, nightTint: false);
            DrawBand("4. Night Emissive Check (Hearth, Glowstone, Gate, Gatekeeper, Still, Kitchen, Bar, Caravan, Lantern, Torch)",
                new[] { "prop_hearth", "node_glowstone", "prop_gate_sealed", "boss_gatekeeper", "prop_still", "prop_kitchen", "prop_bar", "prop_caravan", "decor_lantern", "decor_torch" },
                708, 160, nightTint: true);

            string outDir = Path.Combine(AppContext.BaseDirectory, "render-output");
            Directory.CreateDirectory(outDir);
            Png.Write(Path.Combine(outDir, "art4-hero-sheet.png"), cw, ch, canvas.Rgba);
        }

        [Fact]
        public void WriteArt4Wave3ShowcaseSheet()
        {
            var fonts = FontLibrary.LoadFrom(AppContext.BaseDirectory);
            var titleFont = fonts[FontSet.Bold(14)];
            var labelFont = fonts[FontSet.Regular(10)];
            var pack = BakedSprites.Pack;

            const int cw = 1380, ch = 980;
            var canvas = new ReviewCanvas(cw, ch, new Rgba32(22, 24, 31));
            var dayFloor = new Rgba32(96, 90, 80);
            var nightFloor = new Rgba32(24, 24, 36);
            var gold = new Rgba32(248, 184, 62);
            var textCol = new Rgba32(226, 224, 214);
            var white = new Rgba32(255, 255, 255);

            canvas.Write(titleFont, "Simpiens ART-4B Wave 3 Showcase (28 Assets: 12 RD Landmarks, 5 RD Creature Cards, 3 320x180 Backdrops, 8 Auto-Tiled Walls)", 18, 12, gold);

            string[] landmarks =
            {
                "landmark_well", "landmark_wheelbarrow", "landmark_mine_cart", "landmark_collapsed_timber",
                "landmark_mossy_stump", "landmark_ruin_pillar", "landmark_waystone", "landmark_drain_grate",
                "landmark_crystal_spire", "landmark_timber_stack", "landmark_weapon_rack", "landmark_fallen_statue",
            };
            canvas.Write(titleFont, "1. 12 Retro Diffusion Isometric Landmarks (+ Crystal Spire Night Emissive)", 18, 42, textCol);
            int x = 18, y = 66;
            foreach (string id in landmarks)
            {
                if (!pack.TryGet(id, out var a)) continue;
                int scale = Math.Max(1, Math.Min(2, Math.Min(86 / a.Width, 94 / a.Height)));
                int dw = a.Width * scale, dh = a.Height * scale;
                int cellW = 100, cellH = 122;
                FillRect(canvas, x, y, cellW, cellH, dayFloor);
                int bx = x + (cellW - dw) / 2, by = y + cellH - 22 - dh;
                if (a.TryGetLayer("shadow", out var sh)) BlitSprite(canvas, sh.Frames[0], bx, by, scale, false, white);
                if (a.TryGetLayer("body", out var bd)) BlitSprite(canvas, bd.Frames[0], bx, by, scale, false, white);
                canvas.Write(labelFont, id.Replace("landmark_", ""), x + 4, y + cellH - 16, textCol);
                x += cellW + 6;
            }
            if (pack.TryGet("landmark_crystal_spire", out var cs))
            {
                FillRect(canvas, x, y, 88, 122, nightFloor);
                int bx = x + (88 - cs.Width) / 2, by = y + 100 - cs.Height;
                if (cs.TryGetLayer("body", out var bd)) BlitSprite(canvas, bd.Frames[0], bx, by, 1, false, new Rgba32(150, 155, 190));
                if (cs.TryGetLayer("emissive", out var em)) BlitSprite(canvas, em.Frames[0], bx, by, 1, false, white);
                canvas.Write(labelFont, "crystal (night)", x + 4, y + 106, textCol);
            }

            canvas.Write(titleFont, "2. 5 Retro Diffusion 48x48 Creature Portrait Cards (framed @ 2x)", 18, 210, textCol);
            Simpiens.Simulation.Creatures.CreatureKind[] kinds =
            {
                Simpiens.Simulation.Creatures.CreatureKind.BurrowRat,
                Simpiens.Simulation.Creatures.CreatureKind.StoneBeetle,
                Simpiens.Simulation.Creatures.CreatureKind.CaveSpinner,
                Simpiens.Simulation.Creatures.CreatureKind.Matriarch,
                Simpiens.Simulation.Creatures.CreatureKind.Gatekeeper,
            };
            string[] cardLabels = { "Burrow Rat", "Stone Beetle", "Cave Spinner", "Matriarch", "Gatekeeper" };
            var framedBuf = new Rgba32[CreatureCards.FramedSize * CreatureCards.FramedSize];
            x = 18; y = 234;
            for (int i = 0; i < kinds.Length; i++)
            {
                CreatureCards.BakeFramed(kinds[i], framedBuf);
                var cardSprite = new PixelSprite("card_preview", CreatureCards.FramedSize, CreatureCards.FramedSize, framedBuf);
                BlitSprite(canvas, cardSprite, x, y, 2, false, white);
                canvas.Write(labelFont, cardLabels[i], x, y + CreatureCards.FramedSize * 2 + 4, textCol);
                x += CreatureCards.FramedSize * 2 + 24;
            }

            canvas.Write(titleFont, "3. 8 Auto-Tiled Isometric Walls & Corner/Doorway Pillars (Blender 64x68 / 64x42)", 18, 376, textCol);
            string[] walls =
            {
                "wall_stone", "wall_stone_low", "wall_stone_pillar", "wall_stone_pillar_low",
                "wall_timber", "wall_timber_low", "wall_timber_pillar", "wall_timber_pillar_low",
            };
            x = 18; y = 400;
            foreach (string id in walls)
            {
                if (!pack.TryGet(id, out var a)) continue;
                int scale = 2;
                int cellW = 148, cellH = 160;
                FillRect(canvas, x, y, cellW, cellH, dayFloor);
                int dw = a.Width * scale, dh = a.Height * scale;
                BlitSprite(canvas, a.Layer("body").Frames[0], x + (cellW - dw) / 2, y + cellH - 22 - dh, scale, false, white);
                canvas.Write(labelFont, id.Replace("wall_", ""), x + 6, y + cellH - 16, textCol);
                x += cellW + 10;
            }

            canvas.Write(titleFont, "4. 3 Retro Diffusion 320x180 Cutscene Backdrops (Outpost, Deep Seam, Old Stair @ 1x)", 18, 586, textCol);
            string[] backdrops = { "backdrop_outpost", "backdrop_deep_seam", "backdrop_old_stair" };
            x = 18; y = 612;
            foreach (string id in backdrops)
            {
                if (!pack.TryGet(id, out var a)) continue;
                BlitSprite(canvas, a.Layer("body").Frames[0], x, y, 1, false, white);
                canvas.Write(labelFont, id.Replace("backdrop_", ""), x, y + 186, textCol);
                x += 348;
            }

            string outDir = Path.Combine(AppContext.BaseDirectory, "render-output");
            Directory.CreateDirectory(outDir);
            Png.Write(Path.Combine(outDir, "art4-wave3-sheet.png"), cw, ch, canvas.Rgba);
        }

        [Fact]
        public void BakedArtOverlaysResolvesForgeAndAllocatesZeroBytes()
        {
            var isoCatalog = IsometricArtTable.Catalog;
            var isoOverlays = BakedArtOverlays.Build(isoCatalog);
            var tdOverlays = BakedArtOverlays.Build(TopDownArtTable.Catalog);

            var forgeId = isoCatalog.Id(ArtKeys.PropForge);
            Assert.True(isoOverlays.HasOverlay(forgeId));
            Assert.False(tdOverlays.HasOverlay(TopDownArtTable.Catalog.Id(ArtKeys.PropForge)));

            Assert.True(isoOverlays.TryResolveState(forgeId, active: false, 0f, out var unlit));
            Assert.True(unlit.ShadowSprite >= 0);
            Assert.True(unlit.BodySprite >= 0);
            Assert.Equal(-1, unlit.EmissiveSprite);
            Assert.Equal(64f, unlit.Width);
            Assert.Equal(56f, unlit.Height);
            Assert.False(isoOverlays.TryResolveEmissive(forgeId, active: false, 0f, out _));

            Assert.True(isoOverlays.TryResolveState(forgeId, active: true, 0.25f, out var lit));
            Assert.NotEqual(unlit.BodySprite, lit.BodySprite);
            Assert.True(lit.EmissiveSprite >= 0);
            Assert.True(isoOverlays.TryResolveEmissive(forgeId, active: true, 0.25f, out var em));
            Assert.Equal(lit.EmissiveSprite, em.EmissiveSprite);

            AllocationCheck.AssertZero(() =>
            {
                for (int i = 0; i < 200; i++)
                {
                    float t = i * 0.05f;
                    isoOverlays.TryResolveState(forgeId, (i & 1) == 0, t, out _);
                    isoOverlays.TryResolveEmissive(forgeId, (i & 1) == 0, t, out _);
                }
            }, warmup: 2, context: "BakedArtOverlays TryResolveState + TryResolveEmissive");
        }

        [Fact]
        public void GenericBakedOverrideRendersWithoutSpecialCases()
        {
            using var sim = Simpiens.Hosting.LocalSimulation.Create(Simpiens.Simulation.SimulationSettings.DefaultSeed, services =>
            {
                Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.RemoveAll<Simpiens.Core.Session.ISessionDefinition>(services);
                Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Simpiens.Core.Session.ISessionDefinition>(
                    services, new Simpiens.Core.Session.OutpostSession(Simpiens.Core.Session.OutpostSession.DefaultCrawlerCount, Simpiens.Simulation.Economy.EconomyTuning.Default.WithStallTreasury(1000)));
            });
            sim.Respawn(Simpiens.Core.Session.OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var workshops = sim.Simulation.Workshops;
            int forgeIdx = workshops.IndexOf(Simpiens.Simulation.Items.StationKind.Forge);
            Assert.True(forgeIdx >= 0, "Floor 1 should include a Forge station slot.");

            var commands = (Simpiens.Intervention.IPlayerInterventionService)sim.Services.GetService(typeof(Simpiens.Intervention.IPlayerInterventionService));
            commands.QueueInfluence(Simpiens.Intervention.InfluenceEvent.CreateBuildStation("test", (byte)forgeIdx));
            sim.Step(1);
            Assert.True(workshops[forgeIdx].Built);

            var forgeArtId = IsometricArtTable.Catalog.Id(ArtKeys.PropForge);
            Assert.Equal(64f, IsometricArtTable.Catalog[forgeArtId].Width);
            Assert.Equal(56f, IsometricArtTable.Catalog[forgeArtId].Height);
            Assert.Equal(3, IsometricArtTable.Catalog[forgeArtId].FrameCount);
            Assert.StartsWith("Baked_pilot_forge_", SpriteSheets.World[IsometricArtTable.Catalog.Sprite(forgeArtId, 0)].Name);

            var forgeAsset = BakedSprites.Pack.Get(BakedArtManifest.PilotForge);
            int expectedShadow = SpriteSheets.World.IndexOf(forgeAsset.Layer("shadow").Frames[0]);
            int expectedBody = SpriteSheets.World.IndexOf(forgeAsset.Layer("body").Frames[0]);

            var scene = new WorldScene { Mode = ViewMode.Isometric };
            var frames = TestFrames.Of(sim);
            scene.Build(map, frames, 0f);
            bool sawShadow = false, sawBody = false;
            for (int i = 0; i < scene.Items.Count; i++)
            {
                ref readonly var item = ref scene.Items[i];
                if (item.Sheet != DrawSheet.World) continue;
                var role = DrawSortKey.Role(item.SortKey);
                if (role == DrawRole.Shadow && item.SpriteIndex == expectedShadow && item.SnapToPixel) sawShadow = true;
                if (role == DrawRole.Prop && item.SpriteIndex == expectedBody && item.Width == 64f && item.Height == 56f && item.SnapToPixel) sawBody = true;
            }
            Assert.True(sawShadow, "Generic BakedArtOverlays should emit the baked Forge contact shadow.");
            Assert.True(sawBody, "Generic BakedArtOverlays should emit the baked 64x56 Forge prop with SnapToPixel=true.");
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
