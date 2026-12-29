using System;
using System.Collections.Generic;
using System.IO;
using Gum.Forms.Controls;
using Microsoft.Xna.Framework.Input;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.Creatures;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Regression tests for Milestone 6B Stabilization (SHELL, LIFE-2/3, ART &amp; Epic 12 scaling ceilings).
    /// </summary>
    public class Milestone6BStabilizationTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        private static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "simpiens-m6b-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Fact]
        public void KeyBindingsBindSlotPreservesSecondaryAndApplyOverridesDeduplicates()
        {
            var bindings = KeyBindings.Default();
            var before = bindings.GetKeysFor(InputAction.PanLeft);
            Assert.Equal(2, before.Length);
            Assert.Equal(Keys.A, before[0]);
            Assert.Equal(Keys.Left, before[1]);

            // Clearing primary in-place must NOT wipe secondary
            bindings.BindSlot(InputAction.PanLeft, 0, Keys.None, out _);
            var afterClearPrimary = bindings.GetKeysFor(InputAction.PanLeft);
            Assert.Single(afterClearPrimary);
            Assert.Equal(Keys.Left, afterClearPrimary[0]);

            // Rebinding primary to secondary's key keeps exactly one binding (no duplicate)
            bindings.BindSlot(InputAction.PanLeft, 0, Keys.Left, out _);
            Assert.Single(bindings.GetKeysFor(InputAction.PanLeft));
            Assert.Equal(Keys.Left, bindings.GetKeysFor(InputAction.PanLeft)[0]);

            // ApplyOverrides deduplicates identical primary/secondary entries
            var overrides = new Dictionary<InputAction, Keys[]>
            {
                [InputAction.PanRight] = new[] { Keys.Right, Keys.Right },
            };
            bindings.ApplyOverrides(overrides);
            var right = bindings.GetKeysFor(InputAction.PanRight);
            Assert.Single(right);
            Assert.Equal(Keys.Right, right[0]);
        }

        [Fact]
        public void AtlasLayoutWidensMonotonicallyBeforeOverflowingHeight()
        {
            // Construct tall sprites whose sqrt(area)-rounded initial width packs past 2048px height,
            // requiring AtlasLayout.Pack to widen up to MaxTextureSize (2048) instead of throwing.
            var sprites = new List<PixelSprite>(64);
            for (int i = 0; i < 6; i++)
                sprites.Add(new PixelSprite($"Tall_{i}", 300, 1000, new Rgba32[300 * 1000]));
            // Fill the remainder with short wide strips so initial sqrt(area) ~ 1536 leaves 2 rows of 1000px = 2004px
            for (int i = 0; i < 12; i++)
                sprites.Add(new PixelSprite($"Strip_{i}", 400, 200, new Rgba32[400 * 200]));

            var layout = AtlasLayout.Pack(sprites, gutter: 2, AtlasOrder.TallestFirst);
            Assert.InRange(layout.Width, 1, AtlasLayout.MaxTextureSize);
            Assert.InRange(layout.Height, 1, AtlasLayout.MaxTextureSize);
            Assert.True(layout.Width > 1536, $"Expected Pack to widen beyond initial square estimate, got {layout.Width}x{layout.Height}");
        }

        [Fact]
        public void PortraitAtlasSplitsCreatureCardsOntoDedicatedTexture()
        {
            var game = Offscreen.Start(new ClientOptions { Width = Width, Height = Height }, width: Width, height: Height);
            var portraits = game.Graphics.Portraits;
            Assert.NotNull(portraits.CreatureTexture);
            Assert.NotSame(portraits.Texture, portraits.CreatureTexture);
            Assert.True(portraits.Texture.Height <= 1744, $"PortraitAtlas.Texture height should stay <= 1744px, got {portraits.Texture.Height}.");
            Assert.True(portraits.CreatureCardCount >= CreatureCatalog.All.Count);

            foreach (var def in CreatureCatalog.All)
            {
                var rect = portraits.ShowCreature(def.Id);
                Assert.False(rect.IsEmpty, $"Expected non-empty creature card rect for {def.Id}.");
            }
        }

        [Fact]
        public void HelpEditInSettingsOpensPauseMenuAndGatesPlayHotkeys()
        {
            var ui = UiDriver.Start(new ClientOptions { TicksPerUpdate = 1 }, Width, Height);
            var game = ui.Game;

            ui.Script.Keys = new KeyInput { HelpPressed = true };
            ui.Frame();
            ui.Script.Keys = default;
            Assert.True(game.Play.Help.Shown);

            ui.Click(Centre(game.Play.Help.EditInSettingsButton));
            ui.Frame();
            Assert.False(game.Play.Help.Shown);
            Assert.Same(game.PauseMenu, game.Screens.Top);
            Assert.True(game.SettingsModal.IsOpen);
            Assert.Equal(3, game.SettingsModal.ActiveTab);

            // Pressing Esc closes SettingsModal first while keeping PauseMenu open
            ui.Script.Keys = new KeyInput { EscapePressed = true };
            ui.Frame();
            ui.Script.Keys = default;
            Assert.False(game.SettingsModal.IsOpen);
            Assert.Same(game.PauseMenu, game.Screens.Top);

            // PlayScreen itself must suppress gameplay hotkeys when a shared modal is open
            game.ClosePauseMenu();
            ui.Frame();
            Assert.Same(game.Play, game.Screens.Top);
            game.OpenSettingsModal(tab: 0);
            bool merchantBefore = game.Session.DashboardModel.Merchant.IsOpen;
            ui.Script.Keys = new KeyInput { OpenMerchantPressed = true };
            ui.Frame();
            ui.Script.Keys = default;
            Assert.Equal(merchantBefore, game.Session.DashboardModel.Merchant.IsOpen);
            game.CloseTopModal();
        }

        [Fact]
        public void QuitToTitleHidesWelcomeCardTooltipsAndResumesPausedSession()
        {
            var ui = UiDriver.Start(new ClientOptions { ObjectivesGuide = true, TicksPerUpdate = 1 }, Width, Height);
            var game = ui.Game;
            game.Session.DashboardModel.Objectives.RestoreCard();
            game.Play.WelcomeCard.Bind();
            Assert.True(game.Play.WelcomeCard.Shown);

            game.Session.HostCommands.Enqueue(HostCommand.Pause);
            ui.Frame();
            Assert.True(game.Session.Paused);

            game.RequestReturnToTitle();
            ui.Frame();
            ui.Frame(); // allow queued Resume host command to apply
            Assert.Same(game.Title, game.Screens.Top);
            Assert.False(game.Play.WelcomeCard.Root.Visible);
            Assert.False(game.Play.Tooltips.Shown);
            Assert.False(game.Session.Paused);
        }

        [Fact]
        public void CorruptCrossSeedSaveRefusalPreservesActiveSession()
        {
            string dir = TempDir();
            try
            {
                var ui = UiDriver.Start(new ClientOptions { SaveDirectory = dir, Seed = 123UL, TicksPerUpdate = 1 }, Width, Height);
                var game = ui.Game;
                var originalSession = game.Session;
                long tickBefore = originalSession.Simulation.Clock.CurrentTick;

                // Write a valid-looking header referencing a different seed but truncated/corrupt payload
                string corruptPath = Path.Combine(dir, "corrupt.simsave");
                var save = originalSession.Simulation.Host.Capture();
                save.Header.Seed = 999UL;
                byte[] encoded = Simpiens.Simulation.Persistence.SaveFile.Encode(save);
                Array.Resize(ref encoded, encoded.Length / 2); // truncate payload
                File.WriteAllBytes(corruptPath, encoded);

                game.OpenSaveLoadModal(Ui.SaveLoadMode.Load);
                game.RequestLoadSaveFile(corruptPath);
                ui.Frame();

                Assert.Same(originalSession, game.Session);
                Assert.True(game.Session.Simulation.Clock.CurrentTick >= tickBefore);
                Assert.False(string.IsNullOrEmpty(game.SaveLoadModal.StatusText));
                game.SaveLoadModal.Close();
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void UiScale150At1080pUsesLogicalPortraitFitAndReframesTitle()
        {
            var ui = UiDriver.Start(new ClientOptions { StartAtTitle = true, UiScalePercent = 150, Width = 1920, Height = 1080 }, 1920, 1080);
            var game = ui.Game;
            Assert.Equal(150, game.Ui.AppliedScalePercent);
            // At 1080p with 150% UI scale, logical height is 720 -> portrait base scale 2x (not 3x!)
            ui.Frame();
            game.RequestStartNewGame("ScaleTest", 1UL, objectivesGuide: false);
            ui.Frame();
            ui.Frame();
            Assert.Same(game.Play, game.Screens.Top);
            Assert.Equal(PortraitAtlas.BaseScale, game.Graphics.Portraits.Scale);
        }
    }
}
