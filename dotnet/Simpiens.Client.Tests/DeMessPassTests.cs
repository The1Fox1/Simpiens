using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Art.People;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.People;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Verification suite for Epic ART Plan 1 (ART-1 — Phase 1 De-Mess Pass):
    /// distinct resource node silhouettes, quiet dark bedrock rock, seamless Hearthlight wall caps,
    /// proportional 8×8 stall display wares, native pixel-snapped 2:1 isometric rug, 3-tone BodyKit shading,
    /// and crisp mixel-free isometric standing crawler motion at zero frame allocations.
    /// </summary>
    public class DeMessPassTests
    {
        [Fact]
        public void ResourceNodesHaveFourDistinctSilhouettes()
        {
            var nodes = new[]
            {
                ProceduralSprites.ResourceSprite,
                ProceduralSprites.OreVeinSprite,
                ProceduralSprites.HerbPatchSprite,
                SpriteSheets.World.First(s => s.Name == "Resource_Glowstone"),
            };

            // Each resource node must have a distinct alpha silhouette (no recoloured PatternBerryBush clones)
            var masks = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sprite in nodes)
            {
                var chars = new char[sprite.Pixels.Length];
                for (int i = 0; i < sprite.Pixels.Length; i++) chars[i] = sprite.Pixels[i].A > 128 ? '#' : '.';
                string mask = new string(chars);
                Assert.True(masks.Add(mask), $"{sprite.Name} shares an identical silhouette with another resource node.");
            }
            Assert.Equal(4, masks.Count);
        }

        [Fact]
        public void VoidRockIsDarkBedrockAndCutawayWallCapsAreQuieterThanFullWalls()
        {
            static float MeanLuma(PixelSprite sprite, int maxY)
            {
                double sum = 0;
                int count = 0;
                for (int y = 0; y < Math.Min(maxY, sprite.Height); y++)
                {
                    for (int x = 0; x < sprite.Width; x++)
                    {
                        var p = sprite.Pixels[y * sprite.Width + x];
                        if (p.A < 200) continue;
                        sum += 0.299 * p.R + 0.587 * p.G + 0.114 * p.B;
                        count++;
                    }
                }
                return count > 0 ? (float)(sum / count) : 0f;
            }

            float rockLuma = MeanLuma(IsometricSprites.Rock, IsometricSprites.TileHeight);
            float fullWallCap = MeanLuma(IsometricSprites.Wall, IsometricSprites.TileHeight / 2);
            float lowWallCap = MeanLuma(IsometricSprites.LowWall, IsometricSprites.TileHeight / 2);

            Assert.True(rockLuma < 35f, $"Void rock should be dark subterranean bedrock (< 35 luma), measured {rockLuma:F1}.");
            Assert.True(fullWallCap < 115f, $"Stone wall top cap should stay muted Hearthlight stone (< 115 luma), measured {fullWallCap:F1}.");
            Assert.True(lowWallCap < fullWallCap - 15f, $"Cutaway low wall cap ({lowWallCap:F1}) should recede clearly below full wall cap ({fullWallCap:F1}).");
        }

        [Fact]
        public void IsometricCrawlersStayCrispWithoutFractionalTiltOrScaleMixels()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(60);
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            var frames = TestFrames.Of(sim);
            // Sample across multiple viewSeconds phases where Unity micro-animations would tilt & squash
            foreach (float t in new[] { 0.1f, 0.157f, 0.27f, 0.5f, 1.23f })
            {
                scene.Build(sim.Host.Current.Map, frames, t);
                for (int i = 0; i < scene.Items.Count; i++)
                {
                    ref readonly var item = ref scene.Items[i];
                    if (DrawSortKey.Role(item.SortKey) != DrawRole.Crawler || item.Pick < 0) continue;
                    // Standing modular Tactics Ogre crawler layers (32x48), excluding carried bundles/badges/pips
                    var sprite = SpriteSheets.World[item.SpriteIndex];
                    if (sprite.Width != 32 || sprite.Height != 48) continue;
                    Assert.Equal(0f, item.Rotation);
                    Assert.Equal(32f, item.Width);
                    Assert.Equal(48f, item.Height);
                    Assert.True(item.SnapToPixel);
                }
            }
        }

        [Fact]
        public void IsometricStallUsesCompactWaresAndNativePixelSnappedRug()
        {
            Assert.Equal(ItemPicture.Carried, IsometricArtTable.Catalog.DisplayPicture);
            var rugPiece = IsometricArtTable.Catalog.Piece(IsometricArtTable.Catalog.Id(ArtKeys.Decor("rug")), 0f);
            Assert.Equal(DecorSprites.IsoRug, SpriteSheets.World[rugPiece.Sprite].Name);
            Assert.Equal(DecorSprites.IsoRugWidth, rugPiece.Width);
            Assert.Equal(DecorSprites.IsoRugHeight, rugPiece.Height);

            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Build(sim.Host.Current.Map, TestFrames.Of(sim), 0f);
            var rugs = Enumerable.Range(0, scene.Items.Count)
                .Select(i => scene.Items[i])
                .Where(i => i.Sheet == DrawSheet.World && SpriteSheets.World[i.SpriteIndex].Name == DecorSprites.IsoRug)
                .ToList();
            Assert.NotEmpty(rugs);
            Assert.All(rugs, r =>
            {
                Assert.False(r.OnFloor);
                Assert.True(r.SnapToPixel);
            });
        }

        [Fact]
        public void BodyKitAppliesDirectionalThreeToneShadingWithZeroAllocations()
        {
            var look = CrawlerLook.Generate(424242, new EntityId(1u, 0u, 0u, 7u))
                .With(LookGene.ClothesPrimary, LookCatalog.IdOf(LookGene.ClothesPrimary, "navy"));
            var ramp = SpriteKit.RampOf(LookPalettes.PrimaryOf(look));
            var pixels = new Rgba32[BodyKit.PixelsPerBody];
            BodyKit.Bake(look, default, tabard: false, pixels);
            var idle = pixels.AsSpan(BodyKit.FrameIndex(AgentVisualState.Idle, 0) * BodyKit.PixelsPerFrame, BodyKit.PixelsPerFrame).ToArray();
            Assert.Contains(ramp.Highlight, idle);
            Assert.Contains(ramp.Base, idle);
            Assert.Contains(ramp.Shade, idle);

            AllocationCheck.AssertZero(() =>
            {
                for (int i = 0; i < 20; i++) BodyKit.Bake(look, default, tabard: false, pixels);
            }, warmup: 1, context: "BodyKit 3-Tone Bake");
        }
    }
}
