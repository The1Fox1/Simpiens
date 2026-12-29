using System;
using System.IO;
using System.Linq;
using Gum.Forms.Controls;
using Simpiens.Client.Ui;
using Simpiens.Core.Session;
using Simpiens.Presentation;
using Simpiens.Simulation;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Verification suite for Epic SHELL Plan 2 (`SHL-2`): live isometric Title Screen, New Game modal,
    /// Pause Menu with unsaved-progress quit protection, multi-slot Save/Load browser with cross-seed restart,
    /// rolling 3-slot autosaves, zero-allocation steady frames, and 720p visual captures.
    /// </summary>
    public class ShellScreensTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        private static string TempSaveDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "simpiens-shell-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Fact]
        public void TitleScreenShowsDuskDioramaAndStartsNewGameWithCustomNameAndHashedSeed()
        {
            string saveDir = TempSaveDir();
            try
            {
                var options = new ClientOptions
                {
                    StartAtTitle = true,
                    SuppressExit = true,
                    SaveDirectory = saveDir,
                };
                var ui = UiDriver.Start(options, Width, Height);
                var game = ui.Game;

                Assert.Same(game.Title, game.Screens.Top);
                Assert.True(game.Title.IsOpen);
                Assert.Equal(DayClock.Hours(14), game.World.Scene.LightingTickOverride);
                Assert.False(game.Play.Dashboard.Shown);
                Assert.False(game.Title.ContinueButton.IsEnabled);
                Assert.Contains("No saved outpost", game.Title.ContinueMetaText);

                // Quit sets ExitRequested without terminating test runner
                ui.Click(Centre(game.Title.QuitButton));
                ui.Frame();
                ui.Frame();
                Assert.True(game.ExitRequested);

                // Open New Game modal, customize outpost name + text-hashed seed
                ui.Click(Centre(game.Title.NewGameButton));
                ui.Frame();
                Assert.True(game.NewGameModal.IsOpen);
                game.NewGameModal.NameBox.Text = "Ironhold";
                game.NewGameModal.SeedBox.Text = "ember-crown";
                ui.Frame();
                ulong expectedSeed = SeedHash.Parse("ember-crown", 0);
                Assert.Contains(expectedSeed.ToString(), game.NewGameModal.SeedPreviewText);

                ui.Click(Centre(game.NewGameModal.StartButton));
                ui.Frame();

                Assert.Same(game.Play, game.Screens.Top);
                Assert.True(game.Play.Dashboard.Shown);
                Assert.Null(game.World.Scene.LightingTickOverride);
                Assert.Equal("Ironhold", game.Session.OutpostName);
                Assert.Equal(expectedSeed, game.Session.Options.Seed);
                Assert.Equal("Floor 1 · Ironhold", game.Play.Dashboard.Header.PlaceText);
            }
            finally
            {
                try { Directory.Delete(saveDir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void PauseMenuEscHierarchyAndUnsavedQuitProtection()
        {
            string saveDir = TempSaveDir();
            try
            {
                var ui = UiDriver.Start(new ClientOptions { SaveDirectory = saveDir, SuppressExit = true }, Width, Height);
                var game = ui.Game;

                // 1. Esc closes open dashboard window first
                game.Session.DashboardModel.OpenBounties();
                ui.Frame();
                ui.Script.Keys = new KeyInput { EscapePressed = true };
                ui.Frame();
                ui.Script.Keys = default;
                ui.Frame();
                Assert.False(game.Session.DashboardModel.Bounties.IsOpen);
                Assert.Same(game.Play, game.Screens.Top);

                // 2. Esc stops following before opening pause menu
                var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
                game.Session.Selection.SelectCrawler(crawler.Id, follow: true);
                ui.Frame();
                ui.Script.Keys = new KeyInput { EscapePressed = true };
                ui.Frame();
                ui.Script.Keys = default;
                ui.Frame();
                Assert.False(game.Session.Selection.Following);
                Assert.Same(game.Play, game.Screens.Top);

                // 3. Idle Esc opens Pause Menu
                ui.Ticks(120);
                Assert.True(game.Session.HasUnsavedProgress);
                ui.Script.Keys = new KeyInput { EscapePressed = true };
                ui.Frame();
                ui.Script.Keys = default;
                ui.Frame();
                Assert.Same(game.PauseMenu, game.Screens.Top);
                Assert.False(game.Screens.WorldAdvances);

                // 4. Quit to Title warns on unsaved progress
                ui.Click(Centre(game.PauseMenu.QuitToTitleButton));
                ui.Frame();
                Assert.True(game.PauseMenu.QuitConfirmPending);

                ui.Click(Centre(game.PauseMenu.CancelQuitButton));
                ui.Frame();
                Assert.False(game.PauseMenu.QuitConfirmPending);
                Assert.Same(game.PauseMenu, game.Screens.Top);

                // 5. Save & Quit writes save and returns to Title with Continue enabled
                ui.Click(Centre(game.PauseMenu.QuitToTitleButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.SaveAndQuitButton));
                for (int i = 0; i < 200 && game.Screens.Top != game.Title; i++) ui.Frame();

                Assert.Same(game.Title, game.Screens.Top);
                Assert.True(game.Title.ContinueButton.IsEnabled);
            }
            finally
            {
                try { Directory.Delete(saveDir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void SaveLoadBrowserOverwriteDeleteAndCrossSeedLoad()
        {
            string saveDir = TempSaveDir();
            try
            {
                var ui = UiDriver.Start(new ClientOptions { Seed = 111111UL, OutpostName = "Alpha", SaveDirectory = saveDir }, Width, Height);
                var game = ui.Game;
                ui.Ticks(120);

                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.SaveGameButton));
                ui.Frame();
                Assert.True(game.SaveLoadModal.IsOpen);

                game.SaveLoadModal.SlotNameBox.Text = "Alpha Run";
                ui.Click(Centre(game.SaveLoadModal.SaveButton));
                ui.Frame();
                for (int i = 0; i < 200 && (game.Session.HostCommands.Count > 0 || game.Session.DashboardModel.Saves.IsSaving); i++) ui.Frame();
                ui.Frame();

                Assert.Equal(1, game.SaveLoadModal.VisibleRowCount);
                Assert.Equal("Alpha Run", game.SaveLoadModal.RowTitle(0));
                Assert.Contains("Alpha", game.SaveLoadModal.RowMeta(0));

                // Saving same name prompts overwrite confirmation
                ui.Click(Centre(game.SaveLoadModal.SaveButton));
                ui.Frame();
                Assert.True(game.SaveLoadModal.ConfirmPending);
                ui.Click(Centre(game.SaveLoadModal.CancelConfirmButton));
                ui.Frame();
                Assert.False(game.SaveLoadModal.ConfirmPending);

                // Start a different seed & outpost, then cross-seed load "Alpha Run"
                game.RequestStartNewGame("Beta", 222222UL, objectivesGuide: false);
                ui.Frame();
                Assert.Equal(222222UL, game.Session.Options.Seed);
                Assert.Equal("Beta", game.Session.OutpostName);

                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.LoadGameButton));
                ui.Frame();
                Assert.Equal(1, game.SaveLoadModal.VisibleRowCount);
                ui.Click(Centre(game.SaveLoadModal.RowActionButton(0)));
                ui.Frame();
                Assert.True(game.SaveLoadModal.ConfirmPending);
                ui.Click(Centre(game.SaveLoadModal.ConfirmButton));
                ui.Frame();

                Assert.Same(game.Play, game.Screens.Top);
                Assert.Equal(111111UL, game.Session.Options.Seed);
                Assert.Equal("Alpha", game.Session.OutpostName);
                Assert.Equal(120L, game.Session.Simulation.Clock.CurrentTick);

                // Delete save via browser inline confirm
                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.LoadGameButton));
                ui.Frame();
                ui.Click(Centre(game.SaveLoadModal.RowDeleteButton(0)));
                ui.Frame();
                Assert.True(game.SaveLoadModal.ConfirmPending);
                ui.Click(Centre(game.SaveLoadModal.ConfirmButton));
                ui.Frame();
                Assert.Equal(0, game.SaveLoadModal.VisibleRowCount);
                Assert.Empty(game.Session.SaveGame.ListSaves());
            }
            finally
            {
                try { Directory.Delete(saveDir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void AutosaveSchedulerRotatesThreeSlotsAndSkipsTitleScreen()
        {
            var scheduler = new AutosaveScheduler();
            uint interval = DayClock.Hours(6);

            Assert.False(scheduler.ShouldAutosave(AutosaveCadence.DailyDawn, OutpostSession.SessionId, 0, interval, onTitleScreen: false));
            Assert.False(scheduler.ShouldAutosave(AutosaveCadence.DailyDawn, OutpostSession.SessionId, DayClock.TicksPerDay, interval, onTitleScreen: true));
            Assert.False(scheduler.ShouldAutosave(AutosaveCadence.DailyDawn, "dev-map", DayClock.TicksPerDay, interval, onTitleScreen: false));
            Assert.False(scheduler.ShouldAutosave(AutosaveCadence.Off, OutpostSession.SessionId, DayClock.TicksPerDay, interval, onTitleScreen: false));
            Assert.True(scheduler.ShouldAutosave(AutosaveCadence.DailyDawn, OutpostSession.SessionId, DayClock.TicksPerDay, interval, onTitleScreen: false));
            Assert.False(scheduler.ShouldAutosave(AutosaveCadence.DailyDawn, OutpostSession.SessionId, DayClock.TicksPerDay + 50, interval, onTitleScreen: false));

            scheduler.Reset(0, interval);
            Assert.False(scheduler.ShouldAutosave(AutosaveCadence.EveryTwoDays, OutpostSession.SessionId, DayClock.TicksPerDay, interval, onTitleScreen: false));
            Assert.True(scheduler.ShouldAutosave(AutosaveCadence.EveryTwoDays, OutpostSession.SessionId, DayClock.TicksPerDay * 2L, interval, onTitleScreen: false));

            scheduler.Reset(0, interval);
            Assert.True(scheduler.ShouldAutosave(AutosaveCadence.CaravanVisits, OutpostSession.SessionId, interval, interval, onTitleScreen: false));

            string saveDir = TempSaveDir();
            try
            {
                var ui = UiDriver.Start(new ClientOptions { SaveDirectory = saveDir }, Width, Height);
                for (int i = 0; i < 4; i++)
                {
                    ui.Ticks(10);
                    Assert.True(ui.Game.Session.SaveGame.AutoSave().Succeeded);
                }
                Assert.Equal(3, Directory.GetFiles(saveDir, "autosave-*.simsave").Length);
            }
            finally
            {
                try { Directory.Delete(saveDir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void TitleScreenSteadyFramesAllocateZero()
        {
            string saveDir = TempSaveDir();
            try
            {
                var ui = UiDriver.Start(new ClientOptions { StartAtTitle = true, SaveDirectory = saveDir }, Width, Height);
                var game = ui.Game;
                for (int i = 0; i < 10; i++)
                {
                    game.Title.Update(1f / 30f, 1f / 30f, active: false);
                    game.Title.Draw(Width, Height);
                }
                AllocationCheck.AssertZero(() =>
                {
                    for (int i = 0; i < 60; i++)
                    {
                        game.Title.Update(1f / 30f, 1f / 30f, active: false);
                        game.Title.Draw(Width, Height);
                    }
                }, warmup: 0, context: "60 steady TitleScreen frames");
            }
            finally
            {
                try { Directory.Delete(saveDir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void CaptureShellScreensAt720p()
        {
            string saveDir = TempSaveDir();
            try
            {
                var ui = UiDriver.Start(new ClientOptions { StartAtTitle = true, SaveDirectory = saveDir, SuppressExit = true }, Width, Height);
                var game = ui.Game;
                // Create one sample save so Continue & SaveLoadModal show rich previews
                Assert.True(game.Session.SaveGame.SaveSlot("Hearthlight Keep").Succeeded);
                game.Title.RefreshContinue();
                ui.Frame(2);

                string outDir = Path.Combine(AppContext.BaseDirectory, "render-output");
                Directory.CreateDirectory(outDir);
                Png.Write(Path.Combine(outDir, "render-shell-title-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));

                // Enter gameplay, open Pause Menu, capture
                game.RequestLoadSaveFile(game.Session.SaveGame.GetLatestCompatibleSave().Value.Path);
                ui.Frame(2);
                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame(2);
                Png.Write(Path.Combine(outDir, "render-shell-pause-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));

                // Open Save/Load modal, capture
                ui.Click(Centre(game.PauseMenu.LoadGameButton));
                ui.Frame(2);
                Png.Write(Path.Combine(outDir, "render-shell-saveload-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));
            }
            finally
            {
                try { Directory.Delete(saveDir, recursive: true); } catch { }
            }
        }
    }
}
