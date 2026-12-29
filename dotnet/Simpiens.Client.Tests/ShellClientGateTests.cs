using System;
using System.IO;
using System.Linq;
using Gum.Forms.Controls;
using Microsoft.Xna.Framework.Input;
using Simpiens.Client.Ui;
using Simpiens.Core.Session;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// End-to-end verification suite and <c>SHL-G</c> live client gate for Epic SHELL Plan 3 (`SHL-3`):
    /// 4-tab Settings persistence, Gum UI Scale clamping, camera pan speed &amp; edge scroll, Pause-on-Crisis,
    /// dual-slot key rebinding, Day-1 Welcome card &amp; 6-milestone Objectives guide, Merchant loan/arrears banner,
    /// zero steady-frame allocations, and 720p visual captures.
    /// </summary>
    public class ShellClientGateTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        private static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "simpiens-shl3-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Fact]
        public void SettingsModalFourTabsPersistAndApplyLive()
        {
            string dir = TempDir();
            string settingsPath = Path.Combine(dir, ClientSettings.FileName);
            try
            {
                // Clamp checks: 720p clamps 150% -> 100%; 1080p allows 150% (1280x720 logical canvas)
                Assert.Equal(100, UiLayer.ClampUiScalePercent(150, 1280, 720));
                Assert.Equal(150, UiLayer.ClampUiScalePercent(150, 1920, 1080));
                Assert.Equal(125, UiLayer.ClampUiScalePercent(125, 1600, 900));

                var options = new ClientOptions { SettingsFile = settingsPath, SaveDirectory = dir, SnapZoom = true, UiMotion = true, PauseOnCrisis = true, ObjectivesGuide = true, MorningCard = true };
                var ui = UiDriver.Start(options, Width, Height);
                var game = ui.Game;

                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.SettingsButton));
                ui.Frame();
                var modal = game.SettingsModal;
                Assert.True(modal.IsOpen);

                // Display tab: request 150% at 720p -> clamped cleanly to 100%
                ui.Click(Centre(modal.UiScaleButtons[3])); // 150%
                ui.Frame();
                Assert.Equal(150, game.Ui.RequestedScalePercent);
                Assert.Equal(100, game.Ui.AppliedScalePercent);
                Assert.Contains("clamped", modal.UiScaleNoteText, StringComparison.OrdinalIgnoreCase);

                ui.Click(Centre(modal.SnapZoomButton));
                ui.Click(Centre(modal.UiMotionButton));
                ui.Frame();
                Assert.False(game.World.Rig.SnapZoom);
                Assert.False(game.Options.UiMotion);

                // Audio tab: Mute unfocused toggle
                ui.Click(Centre(modal.AudioTab));
                ui.Frame();
                ui.Click(Centre(modal.MuteUnfocusedButton));
                ui.Frame();
                Assert.False(game.Audio.Settings.MuteWhenUnfocused);

                // Gameplay tab: pan speed, edge scroll, autosave, pause-on-crisis, objectives, morning card
                ui.Click(Centre(modal.GameplayTab));
                ui.Frame();
                modal.CameraPanSpeedSlider.Value = 160;
                ui.Click(Centre(modal.EdgeScrollButton));
                ui.Click(Centre(modal.AutosaveButton)); // DailyDawn -> EveryTwoDays (Wait: Options.Autosave started Off -> DailyDawn)
                ui.Click(Centre(modal.PauseOnCrisisButton));
                ui.Click(Centre(modal.MorningCardButton));
                ui.Frame();

                Assert.Equal(160, game.Options.CameraPanSpeedPercent);
                Assert.Equal(1.6f, game.World.Controls.PanSpeedScale, 2);
                Assert.True(game.Options.EdgeScroll);
                Assert.True(game.World.Controls.EdgeScroll);
                Assert.False(game.Options.PauseOnCrisis);
                Assert.False(game.Session.DashboardModel.EnableMorningCard);

                // Verify persistence round-trip (flush debounced pan speed write)
                game.FlushAudioSettingsSave();
                var loaded = ClientSettings.Load(settingsPath);
                Assert.True(loaded.HasShellSettings);
                Assert.Equal(150, loaded.UiScalePercent);
                Assert.False(loaded.SnapZoom);
                Assert.False(loaded.UiMotion);
                Assert.False(loaded.AudioMuteWhenUnfocused);
                Assert.Equal(160, loaded.CameraPanSpeedPercent);
                Assert.True(loaded.EdgeScroll);
                Assert.False(loaded.PauseOnCrisis);
                Assert.False(loaded.MorningCard);
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void EdgeScrollIsOffByDefaultAndPansWhenEnabled()
        {
            var rig = new CameraRig();
            rig.Configure(Simpiens.Core.Session.Layouts.Floor1Layout.Definition.CameraFrame, 16f / 9f, 720);
            rig.ZoomAt(rig.Position, 0.5f);
            var view = rig.ToView(1280, 720);
            var input = new CameraInput();
            Assert.False(input.EdgeScroll);

            var start = rig.Position;
            var rightEdge = new PointerInput { Position = new Vec2(1276f, 360f) };
            input.Update(rightEdge, default, 0.5f, rig, view);
            Assert.Equal(start, rig.Position);

            input.EdgeScroll = true;
            input.Update(rightEdge, default, 0.5f, rig, view);
            Assert.NotEqual(start, rig.Position);
        }

        [Fact]
        public void DualSlotKeyRebindingHandlesConflictsEscapeCancelResetAndKeyHelpLink()
        {
            string dir = TempDir();
            string settingsPath = Path.Combine(dir, ClientSettings.FileName);
            try
            {
                var ui = UiDriver.Start(new ClientOptions { SettingsFile = settingsPath, SaveDirectory = dir }, Width, Height);
                var game = ui.Game;

                // F1 Key Help "Edit in Settings" opens Controls tab directly
                ui.Script.Keys = new KeyInput { HelpPressed = true };
                ui.Frame();
                ui.Script.Keys = default;
                Assert.True(game.Play.Help.Shown);
                ui.Click(Centre(game.Play.Help.EditInSettingsButton));
                ui.Frame();
                Assert.False(game.Play.Help.Shown);
                Assert.True(game.SettingsModal.IsOpen);
                Assert.Equal(3, game.SettingsModal.ActiveTab);

                var modal = game.SettingsModal;
                Assert.True(modal.VisibleBindRowCount > 0);
                var firstAction = modal.RowAction(0);
                var initialPrimary = ui.Script.Bindings.GetKeysFor(firstAction)[0];

                // Escape cancels key capture without changing binding
                ui.Click(Centre(modal.RowPrimaryButton(0)));
                Assert.True(modal.IsCapturingKey);
                ui.Script.PendingRawKey = Keys.Escape;
                ui.Frame();
                Assert.False(modal.IsCapturingKey);
                Assert.Equal(initialPrimary, ui.Script.Bindings.GetKeysFor(firstAction)[0]);

                // Binding a key already owned by another action reassigns it with notice
                ui.Click(Centre(modal.RowPrimaryButton(0)));
                ui.Script.PendingRawKey = Keys.M; // OpenMerchant default
                ui.Frame();
                Assert.False(modal.IsCapturingKey);
                Assert.Contains("reassigned", modal.ControlsNoticeText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(Keys.M, ui.Script.Bindings.GetKeysFor(firstAction));
                Assert.True(ClientSettings.Load(settingsPath).KeyBindingOverrides.ContainsKey(firstAction));

                // Reset to Defaults restores original bindings
                ui.Click(Centre(modal.ResetControlsButton));
                ui.Frame();
                Assert.Contains(Keys.M, ui.Script.Bindings.GetKeysFor(InputAction.OpenMerchant));
                Assert.Empty(ClientSettings.Load(settingsPath).KeyBindingOverrides);
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void PauseOnCrisisAutoPausesAndShowsHudIndicator()
        {
            var ui = UiDriver.Start(new ClientOptions { PauseOnCrisis = true }, Width, Height);
            var game = ui.Game;
            ui.Frame(2); // seed crisis watermark

            game.Session.Simulation.Clock.SetTimeMultiplier(1f);
            game.Play.Dashboard.Refresh();
            Assert.False(game.Session.Paused);
            Assert.False(game.Play.Dashboard.Header.CrisisBannerShown);

            // Record a genuine Crisis event on the chronicle
            uint tick = (uint)game.Session.Simulation.Clock.CurrentTick + 1;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerDowned, crawler.Id, EntityId.None, 0, tick));
            ui.Frame(2);

            Assert.True(game.Session.Paused);
            Assert.True(game.Play.Dashboard.Header.CrisisBannerShown);
            Assert.Contains("Crawler downed", game.Play.Dashboard.Header.CrisisBannerText);

            // Resuming clears the HUD indicator
            game.Session.HostCommands.Enqueue(HostCommand.Resume);
            ui.Frame(2);
            Assert.False(game.Session.Paused);
            Assert.False(game.Play.Dashboard.Header.CrisisBannerShown);
        }

        [Fact]
        public void WelcomeCardAndObjectivesGuideDeriveLiveMilestonesAndNavigate()
        {
            var ui = UiDriver.Start(new ClientOptions { ObjectivesGuide = true }, Width, Height);
            var game = ui.Game;
            var play = game.Play;
            ui.Frame(2);

            // Fresh Day-1 game shows Welcome card and Objectives card
            Assert.True(play.WelcomeCard.Shown);
            Assert.True(play.Dashboard.Objectives.IsShown);
            Assert.Contains("0/6", play.Dashboard.Objectives.HeaderText);

            // Begin dismisses Welcome card
            ui.Click(Centre(play.WelcomeCard.BeginButton));
            ui.Frame();
            Assert.False(play.WelcomeCard.Shown);

            // Clicking first milestone opens Merchant window; applying prices marks "Tune Stall Prices"
            play.Dashboard.Objectives.ClickRow(2);
            ui.Frame();
            Assert.True(game.Session.DashboardModel.Merchant.IsOpen);
            game.Session.DashboardModel.Merchant.Apply();
            ui.Ticks(1);
            game.Play.Dashboard.CloseWindow();
            ui.Frame();
            Assert.True(game.Session.DashboardModel.Objectives.Milestones[2].Completed);
            Assert.Contains("1/6", play.Dashboard.Objectives.HeaderText);

            // Collapse and dismiss, then restore via ObjectivesGuide model/settings
            ui.Click(Centre(play.Dashboard.Objectives.CollapseButton));
            ui.Frame();
            Assert.True(play.Dashboard.Objectives.IsCollapsed);

            ui.Click(Centre(play.Dashboard.Objectives.DismissButton));
            ui.Frame();
            Assert.False(play.Dashboard.Objectives.IsShown);

            game.Session.DashboardModel.Objectives.RestoreCard();
            game.Play.Dashboard.Refresh();
            ui.Frame();
            Assert.True(play.Dashboard.Objectives.IsShown);
            Assert.False(play.Dashboard.Objectives.IsCollapsed);
        }

        [Fact]
        public void MerchantLoanAndArrearsBannerDrivesEmergencyLoanAndEarlyRepay()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            var game = ui.Game;
            var sim = (SimulationManager)game.Session.Simulation.Simulation;
            var stall = sim.ActiveStalls[0];

            // Put stall in arrears with low treasury and match ledger faucet adjustment cleanly
            uint removed = stall.TreasuryGold > 40u ? stall.TreasuryGold - 40u : 0u;
            sim.UpdateStall(stall.WithTreasury(40u).WithArrears(true));

            game.Session.DashboardModel.OpenMerchant();
            game.Play.Dashboard.Refresh();
            ui.Frame();

            var merchant = game.Play.Dashboard.Merchant;
            Assert.True(merchant.LoanBannerShown);
            Assert.Contains("IN ARREARS", merchant.LoanHeadlineText);
            Assert.True(merchant.BorrowLoanButton.Visual.Visible);

            // Borrow 200g via button click -> clears arrears, adds 200g, sets 240g loan balance
            ui.Click(Centre(merchant.BorrowLoanButton));
            ui.Ticks(1);
            ui.Frame();

            Assert.Equal(240u, sim.ActiveStalls[0].TreasuryGold);
            Assert.False(sim.ActiveStalls[0].InArrears);
            Assert.Equal(240u, sim.CaravanLoanBalance);
            Assert.Contains("ACTIVE CARAVAN LOAN", merchant.LoanHeadlineText);
            Assert.True(merchant.RepayLoanButton.Visual.Visible);

            // Early payoff repays full 240g loan
            ui.Click(Centre(merchant.RepayLoanButton));
            ui.Ticks(1);
            ui.Frame();
            Assert.Equal(0u, sim.CaravanLoanBalance);
            Assert.Equal(0u, sim.ActiveStalls[0].TreasuryGold);
            // Adjust for the synthetic setup deduction above so conservation check verifies exact loan math
            uint stallGold = sim.ActiveStalls[0].TreasuryGold + removed;
            uint crawlerGold = (uint)game.Session.Simulation.Registry.ActiveEntities.Where(e => e.Agent != null).Sum(e => e.Agent.Inventory?.Gold ?? 0);
            Assert.True(sim.EconomyLedger.ValidateConservation(stallGold, crawlerGold, sim.Businesses.TotalTill, out int discrepancy), $"Ledger discrepancy: {discrepancy}");
        }

        [Fact]
        public void ShlG_FullShellEndToEndGateAndZeroAllocations()
        {
            string dir = TempDir();
            string settingsPath = Path.Combine(dir, ClientSettings.FileName);
            try
            {
                var options = new ClientOptions
                {
                    StartAtTitle = true,
                    SuppressExit = true,
                    ObjectivesGuide = true,
                    PauseOnCrisis = true,
                    SettingsFile = settingsPath,
                    SaveDirectory = dir,
                };
                var ui = UiDriver.Start(options, Width, Height);
                var game = ui.Game;

                Assert.Same(game.Title, game.Screens.Top);
                game.RequestStartNewGame("Ironhaven", SeedHash.Parse("lantern-gate", 1), objectivesGuide: true);
                ui.Frame(2);

                Assert.Same(game.Play, game.Screens.Top);
                Assert.Equal("Floor 1 · Ironhaven", game.Play.Dashboard.Header.PlaceText);
                Assert.True(game.Play.WelcomeCard.Shown);
                ui.Click(Centre(game.Play.WelcomeCard.BeginButton));
                ui.Frame();

                // Verify steady-frame zero allocation with Objectives card visible
                for (int i = 0; i < 10; i++)
                {
                    game.World.Update(1f / 30f, Width, Height, default, default, hasInput: false);
                    game.World.Draw(Width, Height);
                }
                AllocationCheck.AssertZero(() =>
                {
                    for (int i = 0; i < 60; i++)
                    {
                        game.World.Update(1f / 30f, Width, Height, default, default, hasInput: false);
                        game.World.Draw(Width, Height);
                    }
                }, warmup: 0, context: "SHL-G 60 steady frames");
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void CaptureShellPlan3ScreensAt720p()
        {
            string dir = TempDir();
            try
            {
                string outDir = Path.Combine(AppContext.BaseDirectory, "render-output");
                Directory.CreateDirectory(outDir);

                var ui = UiDriver.Start(new ClientOptions { ObjectivesGuide = true, SaveDirectory = dir }, Width, Height);
                var game = ui.Game;
                ui.Frame(2);

                // 1. Welcome Card + Objectives guide
                Png.Write(Path.Combine(outDir, "render-shell-welcome-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));

                // 2. Objectives card alone on live map
                ui.Click(Centre(game.Play.WelcomeCard.BeginButton));
                ui.Frame(2);
                Png.Write(Path.Combine(outDir, "render-shell-objectives-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));

                // 3. 4-tab Settings modal (Controls tab)
                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.SettingsButton));
                ui.Frame();
                ui.Click(Centre(game.SettingsModal.ControlsTab));
                ui.Frame(2);
                Png.Write(Path.Combine(outDir, "render-shell-settings-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));

                ui.Click(Centre(game.SettingsModal.DoneButton));
                ui.Click(Centre(game.PauseMenu.ResumeButton));
                ui.Frame();

                // 4. Merchant window with Arrears & Emergency Caravan Loan banner
                var sim = (SimulationManager)game.Session.Simulation.Simulation;
                sim.UpdateStall(sim.ActiveStalls[0].WithTreasury(40u).WithArrears(true));
                game.Session.DashboardModel.OpenMerchant();
                game.Play.Dashboard.Refresh();
                ui.Frame(2);
                Png.Write(Path.Combine(outDir, "render-shell-loan-720p.png"), Width, Height, FrameCapture.Capture(game, Width, Height));
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }
    }
}
