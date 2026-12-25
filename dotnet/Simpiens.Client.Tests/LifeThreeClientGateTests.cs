using System;
using System.Linq;
using Simpiens.Client.Ui;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Epic LIFE-3 Plan 3 (<c>L9.2</c>) — Live Client Series Gate: exercises the real offscreen KNI client
    /// end-to-end across natural petition alert -> Dossier Mind tab -> typed AnswerPetition execution ->
    /// alert auto-clear at 1280x720, plus on-map Caravan pick -> Inspector card -> auto-drop on departure
    /// and steady-frame 0-byte night rendering with living-world fauna, emissives, and nocturnal cycles.
    /// </summary>
    public class LifeThreeClientGateTests
    {
        [Fact]
        public void PetitionAlertAndDossierGrantDeclineSyncAt720p()
        {
            var ui = UiDriver.Start(new ClientOptions { TicksPerUpdate = 1, Seed = 424242UL }, 1280, 720);
            var session = ui.Game.Session;
            var sim = session.Simulation;

            // Advance naturally (with clock unpaused) until a resident opens a petition (nothing injected)
            Simpiens.Cognition.AgentState petitioner = null;
            long maxTicks = 5L * DayClock.TicksPerDay;
            sim.Clock.SetTimeMultiplier(1f);
            for (long t = 0; t < maxTicks && petitioner == null; t += 30)
            {
                sim.Step(30);
                petitioner = sim.Host.CrawlerStates.FirstOrDefault(c => !c.IsDrifter && c.Life.HasOpenPetition);
            }
            sim.Clock.SetTimeMultiplier(0f);
            Assert.NotNull(petitioner);

            ui.Frame(2);

            // Alert rail surfaces the live Petition alert targeting the petitioner
            var alerts = session.DashboardModel.Alerts;
            Assert.Contains(alerts.Items, a => a.Title == "Petition" && a.FocusEntity == petitioner.AgentId);

            // Open Dossier -> Mind tab at 1280x720 and confirm Grant/Decline controls fit cleanly
            session.DashboardModel.SelectCrawler(petitioner.AgentId);
            if (!session.DashboardModel.PanelsVisible) ui.Game.Play.Dashboard.TogglePanels();
            var panels = ui.Game.Play.Dashboard.Panels;
            panels.ShowTab(1);
            ui.Frame(3);

            Assert.True(session.DashboardModel.Dossier.CanAnswerPetition);
            Assert.NotEmpty(panels.MindPetitionShown);
            Assert.True(panels.GrantPetitionButton.Visual.Visible);
            Assert.True(panels.DeclinePetitionButton.Visual.Visible);

            float frameBottom = panels.Root.AbsoluteTop + panels.Root.AbsoluteHeight - DashboardPanels.Outer - DashboardPanels.Margin;
            float listBottom = panels.MindList.AbsoluteTop + panels.MindList.AbsoluteHeight;
            Assert.True(listBottom <= frameBottom, $"MindList ends at {listBottom}, frame ends at {frameBottom}.");

            // Answer via the Dossier's typed AnswerPetition command (grant first; if stall cannot afford it, decline so it resolves cleanly)
            session.DashboardModel.Dossier.AnswerPetition(grant: true);
            ui.Ticks(2);
            if (petitioner.Life.HasOpenPetition)
            {
                session.DashboardModel.Dossier.AnswerPetition(grant: false);
                ui.Ticks(2);
            }
            ui.Frame(2);

            Assert.False(petitioner.Life.HasOpenPetition, "Queued typed AnswerPetition command resolved the petition on the simulation.");
            Assert.False(session.DashboardModel.Dossier.CanAnswerPetition, "Dossier Mind tab reflects resolved petition immediately.");
            Assert.Equal(string.Empty, panels.MindPetitionShown);

            // Return to map view: the alert rail refreshes and auto-clears the resolved Petition alert
            ui.Game.Play.Dashboard.TogglePanels();
            ui.Frame(2);
            Assert.DoesNotContain(alerts.Items, a => a.Title == "Petition" && a.FocusEntity == petitioner.AgentId);
        }

        [Fact]
        public void CaravanLifecycleAndNightLivingWorldAllocateZeroBytes()
        {
            const int w = 1280, h = 720;
            const ulong seed = 424242UL;
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 1, Seed = seed }, frames: 2, width: w, height: h);
            var session = game.Session;
            var sim = session.Simulation;
            var map = sim.Host.Current.Map;
            uint restockInterval = sim.Simulation.Economy.Supply.RestockIntervalTicks;

            // Advance to the exact Trading tick where the trade caravan is parked at the stall
            int stepsToTrade = (int)Math.Max(0, restockInterval - sim.Clock.CurrentTick);
            if (stepsToTrade > 0) sim.Step(stepsToTrade);
            var caravanState = Caravan.At(sim.Clock.CurrentTick, restockInterval, map.CaravanRoute);
            Assert.True(caravanState.IsOnTheMap && caravanState.Stage == CaravanStage.Trading,
                $"Expected Trading caravan at t{sim.Clock.CurrentTick}, got {caravanState.Stage}.");

            // Frame camera on the caravan, update/draw, pick via WorldPicker, and verify read-only Inspector card
            game.World.Rig.Pan(caravanState.Position - game.World.View.Camera.Centre);
            game.RunOneFrame();
            game.RunOneFrame();
            var screenPoint = game.World.View.WorldToScreen(caravanState.Position);
            Assert.True(WorldPicker.TryPick(game.World.Scene.Items, game.World.View, screenPoint, out var picked),
                "Caravan should be pickable in the live Isometric world view.");
            Assert.Equal(CaravanPick.Id, picked);

            session.Selection.ClickAt(caravanState.Position, picked);
            session.DashboardModel.PanelsVisible = false;
            game.RunOneFrame();

            var inspector = session.DashboardModel.Inspector;
            Assert.True(session.Selection.CaravanSelected);
            Assert.True(inspector.IsShown && inspector.IsCaravan && !inspector.IsCreature);
            Assert.Equal("TRADING", inspector.Badge);
            Assert.Equal(CaravanPersona.For(seed).Name, inspector.Name);

            // Advance past caravan departure -> selection auto-drops cleanly
            sim.Step((int)(Caravan.TradeTicks + DayClock.Hours(2)));
            game.RunOneFrame();
            game.RunOneFrame();
            Assert.False(session.Frames.Current.Caravan.IsOnTheMap);
            Assert.False(session.Selection.CaravanSelected, "Selection auto-drops when the caravan departs the map.");

            // Advance to deep night (22:00) so night lightmap, ambient fauna (fireflies/moths), emissives, and nocturnal cycles are active
            while (DayClock.HourOfDay(sim.Clock.CurrentTick) != 22)
                sim.Step(60);
            game.World.Rig.Pan(Vec2.Zero - game.World.View.Camera.Centre);
            for (int f = 0; f < 10; f++)
            {
                game.World.Update(1f / 30f, w, h, default, default, hasInput: false);
                game.World.Draw(w, h);
            }
            Assert.True(game.World.Scene.HasNightLighting, "22:00 night scene should engage 2D multiplicative night lighting.");

            // Steady-frame zero-allocation gate across 60 night living-world frames
            AllocationCheck.AssertZero(() =>
            {
                for (int f = 0; f < 60; f++)
                {
                    game.World.Update(1f / 30f, w, h, default, default, hasInput: false);
                    game.World.Draw(w, h);
                }
            }, warmup: 1, context: "LifeThreeClientGate Night Living World (60 frames)");
        }
    }
}
