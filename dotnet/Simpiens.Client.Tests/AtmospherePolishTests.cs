using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation;
using Simpiens.Simulation.Places;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class AtmospherePolishTests
    {
        [Fact]
        public void SnapZoomStepsThroughWholePixelTiersAndPreservesAnchor()
        {
            var rig = new CameraRig { SnapZoom = true };
            rig.Configure(new RectF(-25f, -20f, 50f, 40f), 16f / 9f, 720);
            var anchor = new Vec2(3f, -2f);
            var beforeScreen = rig.ToView(1280, 720).WorldToScreen(anchor);

            rig.ZoomStepped(anchor, 1);
            float scale1 = rig.ToView(1280, 720).Zoom;
            rig.ZoomStepped(anchor, 1);
            float scale2 = rig.ToView(1280, 720).Zoom;

            Assert.True(scale2 > scale1, "Stepped zoom in increases zoom scale.");
            Assert.True(MathF.Abs(scale2 - MathF.Round(scale2)) < 0.01f, $"Snapped zoom tier {scale2} should sit on a whole art-pixel scale.");
            var afterScreen = rig.ToView(1280, 720).WorldToScreen(anchor);
            Assert.True(Vec2.Distance(beforeScreen, afterScreen) < 2f, "Zoomed anchor point remains stable under cursor.");

            // Continuous mode preserved when SnapZoom == false
            var smooth = new CameraRig { SnapZoom = false };
            smooth.Configure(new RectF(-25f, -20f, 50f, 40f), 16f / 9f, 720);
            float initial = smooth.Size;
            smooth.ZoomStepped(smooth.Frame.Center, 1);
            Assert.Equal(initial * CameraInput.ZoomStep, smooth.Size, 3);
        }

        [Fact]
        public void MapLabelLayoutFadesRoomsZoomedInAndTagsHazards()
        {
            Assert.Equal(1f, MapLabelLayout.RoomAlphaFactor(1.0f));
            Assert.Equal(0.38f, MapLabelLayout.RoomAlphaFactor(2.6f));
            Assert.InRange(MapLabelLayout.RoomAlphaFactor(1.875f), 0.65f, 0.72f);

            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric }, frames: 2);
            var labels = new[]
            {
                new WorldLabel("Outpost Square", Vec2.Zero, LabelKind.Room, new Rgba32(255, 255, 255, 255), sectorId: 0),
                new WorldLabel("FOUL AIR", Vec2.Zero, LabelKind.Hazard, new Rgba32(255, 110, 100, 255), sectorId: 0),
            };
            var layout = new MapLabelLayout();
            var glyphs = new List<ScreenGlyph>(64);

            float basePpu = ViewMode.Isometric.Projection.ArtPixelsPerUnit;
            var farView = new View(ViewMode.Isometric.Projection, new ViewCamera(Vec2.Zero, basePpu, 1280, 720));
            layout.Layout(labels, farView, game.Graphics.Fonts, glyphs);
            byte farRoomAlpha = glyphs.First(g => g.Color.R == 255 && g.Color.G == 255).Color.A;
            Assert.Equal(255, farRoomAlpha);

            var closeView = new View(ViewMode.Isometric.Projection, new ViewCamera(Vec2.Zero, basePpu * 3f, 1280, 720)); // 3x art zoom
            layout.Layout(labels, closeView, game.Graphics.Fonts, glyphs);
            byte closeRoomAlpha = glyphs.First(g => g.Color.R == 255 && g.Color.G == 255).Color.A;
            byte hazardAlpha = glyphs.First(g => g.Color.R == 255 && g.Color.G == 110).Color.A;
            Assert.True(closeRoomAlpha < 120, $"Close-zoom room label should fade ({closeRoomAlpha}).");
            Assert.Equal(255, hazardAlpha);
            Assert.Contains(layout.Placed, p => p.Shown && p.Kind == LabelKind.Hazard);
        }

        [Fact]
        public void PlankFloorHasFourVariantsBreakingMoireInBuildings()
        {
            Assert.Equal(4, BuildingSprites.PlankVariants);
            var dressing = DressingLayer.Build(MapTileLayer.Build(Floor1Layout.Definition));
            var variantsSeen = new HashSet<int>();
            var list = dressing.Tiles.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Kind == TileKind.Floor && list[i].Material == (byte)FloorMaterial.Planks)
                    variantsSeen.Add(dressing.VariantOf(i));
            }
            Assert.True(variantsSeen.Count >= 3, $"Expected >=3 distinct plank variants in outpost buildings, found {variantsSeen.Count}.");
        }

        [Fact]
        public void FogCloudProducesTextured64MistWithoutInteriorSeams()
        {
            var fog = FogCloud.Sprite;
            Assert.Equal(64, fog.Width);
            Assert.Equal(64, fog.Height);
            var interior = fog.Pixels[32 * 64 + 32];
            var corner = fog.Pixels[0];
            Assert.Equal(255, interior.A);
            Assert.Equal(255, corner.A);
            Assert.Contains(fog.Pixels, p => p.R != interior.R);
        }

        [Fact]
        public void AtmG_FullAtmospherePipelineGate()
        {
            const int w = 1280, h = 720;
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100, SnapZoom = true }, frames: 3, width: w, height: h);
            Assert.True(game.World.Rig.SnapZoom);

            // Daytime render + zero-allocation check
            byte[] dayPixels = FrameCapture.CaptureMap(game, w, h);
            Assert.Equal(w * h * 4, dayPixels.Length);
            Assert.False(game.World.Scene.HasNightLighting);

            // Advance into night (t6800, frame 68 -> +65 frames) and verify 2D lightmap + emissives + 0 alloc
            for (int f = 0; f < 65; f++) game.RunOneFrame();
            byte[] nightPixels = FrameCapture.CaptureMap(game, w, h);
            Assert.Equal(w * h * 4, nightPixels.Length);
            Assert.True(game.World.Scene.HasNightLighting);

            for (int f = 0; f < 5; f++) game.World.Draw(w, h);
            AllocationCheck.AssertZero(() =>
            {
                for (int f = 0; f < 60; f++) game.World.Draw(w, h);
            }, warmup: 1, context: "AtmospherePolish Night Draw");
        }
    }
}
