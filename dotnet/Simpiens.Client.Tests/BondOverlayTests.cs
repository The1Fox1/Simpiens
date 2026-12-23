using System;
using System.Linq;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Audio;
using Simpiens.Presentation.Cutscenes;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Social;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class BondOverlayTests
    {
        [Fact]
        public void DossierShowsBondStageBadgeTasteHintAndFollowToggle()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            var a = crawlers[0];
            var b = crawlers[1];
            uint tick = (uint)sim.Clock.CurrentTick;

            var lifeB = b.Life;
            lifeB.SetTastes(TasteTag.Crafted, TasteTag.Sweet);
            b.Life = lifeB;

            a.Memory.SetAffinity(b.AgentId, new AffinityRecord(75, 65, 0, 20, 12, tick,
                BondStage.Partner, KnownFact.Taste | KnownFact.ChemistryFelt, 0));

            var context = DashboardContext.From(sim.Services);
            var model = new DashboardModel(context).Dossier;
            model.Refresh(a.AgentId, following: false);
            Assert.Equal("Follow", model.FollowText);
            Assert.False(model.IsFollowing);
            Assert.True(model.CanFollow);

            var row = Assert.Single(model.AffinityRows, r => r.PeerId == b.AgentId);
            Assert.Contains("[Partner]", row.Line);
            Assert.Contains("Likes: Crafted", row.Tip);

            model.Refresh(a.AgentId, following: true);
            Assert.Equal("Following", model.FollowText);
            Assert.True(model.IsFollowing);
        }

        [Fact]
        public void BondArcsDrawOnlyForSelectedCrawlerRespectFogAndAllocateZeroBytes()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(2);
            var map = sim.Host.Current.Map;
            var residents = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            var a = residents[0];
            var b = residents[1];
            a.Position = new Vec2(0f, 0f);
            b.Position = new Vec2(2f, 0f);
            a.Memory.SetAffinity(b.AgentId, new AffinityRecord(75, 65, 0, 20, 12, 2u, BondStage.Partner, KnownFact.None, 0));
            b.Memory.SetAffinity(a.AgentId, new AffinityRecord(75, 65, 0, 20, 12, 2u, BondStage.Partner, KnownFact.None, 0));
            sim.Step(1);

            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);
            var selection = new WorldSelection(frames, sim.Sectors, sim.Identity);
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            int barSprite = SpriteSheets.World.IndexOf(BarSprites.All[0]);

            // Unselected: 0 bond arc beads
            scene.Build(map, frames, 1f, selection);
            int unselectedBars = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Sheet == DrawSheet.World && scene.Items[i].SpriteIndex == barSprite);

            // Selected with both charted: +9 arc beads
            selection.SelectCrawler(a.AgentId, follow: false);
            scene.Build(map, frames, 1f, selection);
            int selectedBars = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Sheet == DrawSheet.World && scene.Items[i].SpriteIndex == barSprite);
            Assert.Equal(unselectedBars + 9, selectedBars);

            // Zero allocations on steady frame
            scene.Present(map, frames, 1f, selection);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < 10; f++) scene.Present(map, frames, 1f, selection);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);

            // Peer behind uncharted fog: 0 bond arc beads
            b.Position = new Vec2(-40f, 12f); // deep uncharted west
            sim.Step(1);
            scene.Build(map, frames, 2f, selection);
            int foggedBars = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Sheet == DrawSheet.World && scene.Items[i].SpriteIndex == barSprite);
            Assert.Equal(unselectedBars, foggedBars);
        }

        [Fact]
        public void PartnerFormedTriggersFogSafeSceneStingAndPopup()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(2);
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);
            var director = new SceneDirector(frames);
            BondScenes.AddTo(director);

            var audio = new WorldAudioDirector();
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            var map = sim.Host.Current.Map;
            var residents = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            var a = residents[0];
            var b = residents[1];
            a.Position = new Vec2(0f, 0f);
            b.Position = new Vec2(1f, 0f);
            int chartedSector = sim.Sectors.GetSectorAt(a.Position).Id;

            var proj = TopDownProjection.Instance;
            var view = new View(proj, new ViewCamera(Vec2.Zero, proj.ArtPixelsPerUnit, 1280, 720));
            scene.Advance(map, frames, 1f);
            audio.Advance(frames.Current, frames, map, view, 0.05f, 1f, paused: false);

            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.PartnerFormed, a.AgentId, b.AgentId, chartedSector, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic, 1f));
            sim.Step(1);

            Assert.NotNull(director.Current);
            Assert.Equal(BondScenes.PartnerFormedScript.Id, director.Current.Script.Id);

            audio.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            Assert.Contains(audio.Commands.ToArray(), cue => cue.Id == SoundId.StingMilestone);

            scene.Advance(map, frames, 2f);
            scene.Present(map, frames, 2f);
            Assert.Contains(scene.Labels, l => l.Kind == LabelKind.Popup && l.Text == "Partners!");
            Assert.True(scene.Effects.ActiveParticles >= 6, "PartnerFormed should emit rising rose-gold sparks.");
        }

        [Fact]
        public void MorningCardTriggersAtDayTwoFiltersUnchartedAndDismisses()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var residents = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            int chartedSector = sim.Sectors.GetSectorAt(new Vec2(0f, 0f)).Id;
            int unchartedSector = sim.Sectors.All.First(s => !sim.Sectors.IsExplored(s.Id) && s.Id > 0).Id;

            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.PartnerFormed, residents[0].AgentId, residents[1].AgentId, chartedSector, 1200u, ChronicleIntensity.Dramatic, 1f));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerDied, residents[1].AgentId, default, unchartedSector, 1300u, ChronicleIntensity.Crisis, 0f));

            var context = DashboardContext.From(sim.Services);
            var model = new MorningCardModel(context);
            Assert.True(model.BuildForDay(1));
            Assert.True(model.IsOpen);
            var entry = Assert.Single(model.Entries);
            Assert.Equal(residents[0].AgentId, entry.ActorId);
            Assert.True(entry.CanLocate);

            model.Dismiss();
            Assert.False(model.IsOpen);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10; i++) model.Refresh();
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
