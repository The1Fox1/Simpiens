using System;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Epic LIFE-3 Plan 2 (L8.3, Q7, A2): clickable read-only Caravan Merchant Inspector card,
    /// seeded merchant portrait/banter/stock/exports, hover text, selection lifecycle, and chronicle naming.
    /// </summary>
    public class CaravanInspectorTests
    {
        [Fact]
        public void ClickingTheCaravanSelectsTheMerchantAndShowsTheCard()
        {
            const ulong seed = 424242UL;
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            uint restockInterval = sim.Simulation.Economy.Supply.RestockIntervalTicks;

            // Advance to the exact tick where the caravan is parked and Trading at the stall
            sim.Step((int)restockInterval);
            var state = Caravan.At(sim.Clock.CurrentTick, restockInterval, map.CaravanRoute);
            Assert.True(state.IsOnTheMap && state.Stage == CaravanStage.Trading, $"Expected Trading caravan at t{sim.Clock.CurrentTick}, got {state.Stage}.");

            var frames = TestFrames.Of(sim);
            var selection = new WorldSelection(frames, sim.Sectors, sim.Identity);
            var scene = new WorldScene();
            scene.Build(map, frames, 1f, selection);
            var view = new View(TopDownProjection.Instance, new ViewCamera(state.Position, 32f, 1280, 720));

            // Picking the caravan on screen returns CaravanPick.Id
            var caravanScreen = view.WorldToScreen(state.Position);
            Assert.True(WorldPicker.TryPick(scene.Items, view, caravanScreen, out var picked), "Caravan should be pickable on the map.");
            Assert.Equal(CaravanPick.Id, picked);

            // Clicking selects the caravan and populates the read-only Inspector card
            selection.ClickAt(state.Position, picked);
            Assert.True(selection.CaravanSelected);
            Assert.Equal(CaravanPick.Id, selection.Selected);
            Assert.True(selection.TryGetSelectedPosition(out var selPos));
            Assert.True(Vec2.Distance(selPos, state.Position) < 0.01f);

            var persona = CaravanPersona.For(seed);
            Assert.Equal(persona.Name, selection.SelectedName());

            var context = new DashboardContext(sim.Simulation, sim.Clock, sim.Registry, sim.Sectors, sim.Identity, sim.Chronicle, null, departed: sim.Host);
            var dashboard = new DashboardModel(context, selection);
            dashboard.PanelsVisible = false;
            dashboard.Refresh();

            var inspector = dashboard.Inspector;
            Assert.True(inspector.IsShown && inspector.IsCaravan && !inspector.IsCreature);
            Assert.Equal(persona.Name, inspector.Name);
            Assert.Equal("TRADING", inspector.Badge);
            Assert.True(inspector.HasPortrait && inspector.Portrait.Look.Equals(Simpiens.Simulation.People.CrawlerLook.Generate(persona.LookSeed, CaravanPersona.SyntheticId)));
            Assert.Contains(persona.Title, inspector.MoodLine);
            Assert.StartsWith("Brings: ", inspector.Action);
            Assert.StartsWith("Buys: ", inspector.WhyLine);

            // Hover text names the merchant
            string hover = MapHoverTexts.Describe(context, frames.Current, CaravanPick.Id);
            Assert.Contains(persona.Name, hover);
            Assert.Contains(persona.Title, hover);

            // Zero steady-frame allocations refreshing the Caravan Inspector card
            dashboard.Refresh(); // warm
            long before = GC.GetAllocatedBytesForCurrentThread();
            inspector.Refresh(default, following: true, default, caravan: true);
            long alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, alloc);

            // Once the caravan leaves the map, Update() drops the selection cleanly
            sim.Step((int)(Caravan.TradeTicks + DayClock.Hours(2)));
            var goneFrames = TestFrames.Of(sim);
            Assert.False(goneFrames.Current.Caravan.IsOnTheMap);
            var sel2 = new WorldSelection(goneFrames, sim.Sectors, sim.Identity);
            sel2.SelectCaravan(follow: true);
            sel2.Update();
            Assert.False(sel2.CaravanSelected);
        }

        [Fact]
        public void CaravanChronicleEventNamesTheSeededMerchant()
        {
            const ulong seed = 424242UL;
            using var sim = LocalSimulation.Create(seed);
            sim.Respawn(OutpostSession.SessionId);
            var persona = CaravanPersona.For(seed);

            var evt = new ChronicleEvent(ChronicleEventType.SupplyCaravanArrived, EntityId.None, CaravanPersona.SyntheticId, 0, 2520u, ChronicleIntensity.Trivial, 10f);
            var formatter = new TemplateNarrativeFormatter(sim.Identity, sim.Sectors);
            string prose = formatter.FormatEvent(in evt);
            Assert.Contains(persona.Name, prose);

            // Fallback when no merchant ActorBId is present keeps classic copy
            var legacyEvt = new ChronicleEvent(ChronicleEventType.SupplyCaravanArrived, EntityId.None, EntityId.None, 0, 2520u);
            Assert.Equal("A supply caravan restocked the outpost stall with rations.", formatter.FormatEvent(in legacyEvt));
        }
    }
}
