using System;
using System.IO;
using System.Linq;
using Gum.Forms.Controls;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Presentation;
using Simpiens.Presentation.Cutscenes;
using Simpiens.Presentation.Dashboard;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Epic 12 Plan 4 (<c>D4.2</c>) — Multi-Floor Live Client Gate: exercises the real offscreen KNI client
    /// across Floor 1 Breach cutscene -> DescentBanner -> DescentModal.ConfirmButton -> Descent cutscene ->
    /// Floor 2 live UI &amp; 0-alloc day/night rendering -> Warden of the Deep -> Victory cutscene -> VictoryModal ->
    /// Hall of Legends -> post-victory reload suppression, plus 150% UI scale fit checks at 1920x1080.
    /// </summary>
    public class EpicTwelveClientGateTests
    {
        private static string OutputDir
        {
            get
            {
                string dir = Path.Combine(AppContext.BaseDirectory, "render-output");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        private static void BreachFloor1Gate(LocalSimulation sim)
        {
            var service = sim.Simulation.Creatures;
            var web = service.Lairs.First(l => l.Definition.Key == Floor1Layout.SpinnerWeb);
            for (int slot = 0; slot < web.Pack; slot++)
                if (web.MemberIn(slot) != default) service.Slay((ICreatureWorld)sim.Simulation, web.MemberIn(slot), (uint)sim.Clock.CurrentTick);
            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var keeper) && keeper.Kind == CreatureKind.Gatekeeper);
            keeper.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.GateBreached) == 0; t++)
            {
                hero.Position = keeper.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, keeper.Id);
                sim.Step(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.GateBreached) != 0);
        }

        private static void DefeatFloor2Warden(LocalSimulation sim)
        {
            var service = sim.Simulation.Creatures;
            foreach (var lair in service.Lairs.Where(l => l.Definition.Key == Floor2Layout.SanctumGuard))
            {
                for (int slot = 0; slot < lair.Pack; slot++)
                    if (lair.MemberIn(slot) != default) service.Slay((ICreatureWorld)sim.Simulation, lair.MemberIn(slot), (uint)sim.Clock.CurrentTick);
            }
            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var warden) && warden.Kind == CreatureKind.WardenOfTheDeep);
            warden.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.RunVictory) == 0; t++)
            {
                hero.Position = warden.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, warden.Id);
                sim.Step(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.RunVictory) != 0);
        }

        private static void DismissCutscene(SimpiensGame game)
        {
            Assert.IsType<CutsceneScreen>(game.Screens.Top);
            game.Screens.Remove(game.Screens.Top);
            game.RunOneFrame();
        }

        [Fact]
        public void FloorTwoLiveCampaignUiCutscenesAndZeroAllocations()
        {
            const int w = 1280, h = 720;
            var ui = UiDriver.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 1, StoryScenes = true }, w, h);
            var game = ui.Game;
            var sim = game.Session.Simulation;

            // Seed PlayScreen story epoch on Floor 1 before breaching (UiDriver calls MakeActive after its initial frame)
            ui.Frame(1);

            // 1. Breach Floor 1 -> StoryScenes.Breach plays
            BreachFloor1Gate(sim);
            ui.Ticks(1);
            Assert.True(game.Screens.Top is CutsceneScreen breachCs && breachCs.Player.Script == StoryScenes.Breach,
                $"Expected Breach cutscene on top, got {game.Screens.Top?.GetType().Name}.");
            DismissCutscene(game);

            // 2. Click HeaderBar.DescentBanner -> DescentModal opens -> click ConfirmButton -> StoryScenes.Descent plays
            var header = game.Play.Dashboard.Header;
            Assert.True(header.DescentBannerShown, "DescentBanner should be visible after Floor 1 gate breach.");
            ui.Click(Centre(header.DescentBanner));
            Assert.True(game.DescentModal.IsOpen, "Clicking DescentBanner should open DescentModal.");

            ui.Click(Centre(game.DescentModal.ConfirmButton));
            Assert.False(game.DescentModal.IsOpen);
            ui.Ticks(2);
            Assert.Equal(2, sim.Simulation.FloorIndex);
            Assert.True(game.Screens.Top is CutsceneScreen descentCs && descentCs.Player.Script == StoryScenes.Descent,
                $"Expected Descent cutscene on top, got {game.Screens.Top?.GetType().Name}.");
            DismissCutscene(game);

            // 3. Floor 2 live UI & biome verification + 0-alloc daytime frames
            game.Play.Dashboard.Refresh();
            Assert.Equal("Floor 2 · The Sunken Galleries", header.PlaceText);
            Assert.Equal(FloorBiome.SunkenGalleries, FloorBiome.For(sim.Host.ActiveMap));
            var alerts = game.Session.DashboardModel.Alerts;
            Assert.Contains(alerts.Items, a => a.Title == "Descended");
            Assert.DoesNotContain(alerts.Items, a => a.Title.StartsWith("Gate breached", StringComparison.Ordinal));

            game.Play.Dashboard.Model.PanelsVisible = false;
            var plaza = Floor2Layout.Definition.Labels.First(l => l.Text == "Sunken Plaza").Position;
            game.World.ReleaseCamera();
            game.World.Rig.Pan(plaza - game.World.Rig.Position);
            game.World.Rig.ZoomAt(plaza, 0.25f);
            for (int f = 0; f < 5; f++)
            {
                game.World.Update(1f / 30f, w, h, default, default, hasInput: false);
                game.World.Draw(w, h);
            }
            AllocationCheck.AssertZero(() =>
            {
                for (int f = 0; f < 60; f++)
                {
                    game.World.Update(1f / 30f, w, h, default, default, hasInput: false);
                    game.World.Draw(w, h);
                }
            }, warmup: 1, context: "EpicTwelveClientGate Floor 2 Daytime (60 frames)");

            // 4. Advance to deep night (22:00) on Floor 2 -> capture & 0-alloc night frames
            while (DayClock.HourOfDay(sim.Clock.CurrentTick) != 22)
                sim.Step(60);
            for (int f = 0; f < 10; f++)
            {
                game.World.Update(1f / 30f, w, h, default, default, hasInput: false);
                game.World.Draw(w, h);
            }
            Assert.True(game.World.Scene.HasNightLighting, "Floor 2 at 22:00 must engage 2D night lighting.");
            Png.Write(Path.Combine(OutputDir, "d4-floor2-night.png"), w, h, FrameCapture.Capture(game, w, h));

            AllocationCheck.AssertZero(() =>
            {
                for (int f = 0; f < 60; f++)
                {
                    game.World.Update(1f / 30f, w, h, default, default, hasInput: false);
                    game.World.Draw(w, h);
                }
            }, warmup: 1, context: "EpicTwelveClientGate Floor 2 Night (60 frames)");

            // 5. Reveal Deep Sanctum & capture Warden of the Deep before killing it
            sim.Sectors.SetExplored(Floor2Layout.DeepSanctumSectorId, true);
            ui.Ticks(1);
            ui.Ticks(20); // complete 2-step fog fade
            var gateLair = sim.Simulation.Creatures.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(sim.Simulation.Creatures.TryGet(gateLair.MemberIn(0), out var warden));
            game.World.Rig.Pan(warden.Position - game.World.Rig.Position);
            ui.Frame(2);
            Png.Write(Path.Combine(OutputDir, "d4-floor2-sanctum-boss.png"), w, h, FrameCapture.Capture(game, w, h));

            // 6. Defeat Warden -> Victory cutscene (NOT Breach) -> VictoryModal -> Hall of Legends
            DefeatFloor2Warden(sim);
            ui.Ticks(1);
            Assert.True(game.Screens.Top is CutsceneScreen victoryCs && victoryCs.Player.Script == StoryScenes.Victory,
                $"Expected Victory cutscene on top, got {game.Screens.Top?.GetType().Name}.");
            DismissCutscene(game);
            ui.Frame(2);
            Assert.True(game.VictoryModal.IsOpen, "VictoryModal should open right after Victory cutscene closes.");

            ui.Click(Centre(game.VictoryModal.LegendsButton));
            Assert.False(game.VictoryModal.IsOpen);
            Assert.True(game.HallOfLegendsModal.IsOpen);
            Assert.Contains(game.HallOfLegendsModal.Model.SlainFoes, s => s.Name.Contains("Gatekeeper", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(game.HallOfLegendsModal.Model.SlainFoes, s => s.Name.Contains("Warden", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(2, game.HallOfLegendsModal.Model.FloorsCleared);

            // 7. Reload post-victory save -> NEITHER Victory cutscene NOR VictoryModal replays
            game.HallOfLegendsModal.Close();
            Assert.True(game.Session.SaveGame.QuickSave().Succeeded);
            game.RequestLoadSaveFile(game.Session.SaveGame.QuickSavePath);
            ui.Frame(2);
            ui.Ticks(2);
            Assert.False(game.Screens.Top is CutsceneScreen, "Post-victory reload must NOT replay Victory/Breach cutscene.");
            Assert.False(game.VictoryModal.IsOpen, "Post-victory reload must NOT reopen VictoryModal.");
        }

        [Fact]
        public void EpicTwelveModalsFitCleanlyAt150PercentScale1080p()
        {
            const int physW = 1920, physH = 1080;
            const float logicalW = 1280f, logicalH = 720f;
            var ui = UiDriver.Start(new ClientOptions { UiScalePercent = 150 }, physW, physH);
            var game = ui.Game;
            Assert.Equal(150, game.Ui.AppliedScalePercent);

            static void AssertFits(string name, Gum.Wireframe.GraphicalUiElement root, float maxW, float maxH)
            {
                Assert.True(root.AbsoluteLeft >= -1f && root.AbsoluteTop >= -1f,
                    $"{name} overflows top-left: ({root.AbsoluteLeft:F1}, {root.AbsoluteTop:F1})");
                Assert.True(root.AbsoluteRight <= maxW + 1f && root.AbsoluteBottom <= maxH + 1f,
                    $"{name} overflows bottom-right ({maxW}x{maxH}): ({root.AbsoluteRight:F1}, {root.AbsoluteBottom:F1})");
            }

            game.OpenDescentModal();
            ui.Frame(2);
            AssertFits("DescentModal", game.DescentModal.Window.Frame, logicalW, logicalH);
            Assert.True(game.DescentModal.CancelButton.Visual.AbsoluteRight < game.DescentModal.ConfirmButton.Visual.AbsoluteLeft,
                "DescentModal footer buttons overlap.");
            game.DescentModal.Close();

            game.OpenHallOfLegends();
            ui.Frame(2);
            AssertFits("HallOfLegendsModal", game.HallOfLegendsModal.Window.Frame, logicalW, logicalH);
            game.HallOfLegendsModal.Close();

            game.OpenVictoryModal();
            ui.Frame(2);
            AssertFits("VictoryModal", game.VictoryModal.Window.Frame, logicalW, logicalH);
            Assert.True(game.VictoryModal.LegendsButton.Visual.AbsoluteRight < game.VictoryModal.ReturnToTitleButton.Visual.AbsoluteLeft,
                "VictoryModal Legends/Return buttons overlap.");
            Assert.True(game.VictoryModal.ReturnToTitleButton.Visual.AbsoluteRight < game.VictoryModal.ContinueButton.Visual.AbsoluteLeft,
                "VictoryModal Return/Continue buttons overlap.");
            game.VictoryModal.Close();
        }
    }
}
