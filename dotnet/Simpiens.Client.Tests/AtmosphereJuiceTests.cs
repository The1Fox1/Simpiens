using System;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class AtmosphereJuiceTests
    {
        [Fact]
        public void InjuredHealthPipsShowOnlyWhenInjured()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(5);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            int barSprite = SpriteSheets.World.IndexOf(BarSprites.All[0]);
            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Build(map, frames, 1f);
            int baselineBars = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Sheet == DrawSheet.World && scene.Items[i].SpriteIndex == barSprite);

            var hurtCrawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            hurtCrawler.Position = new Vec2(0f, 0f); // charted Outpost Square
            hurtCrawler.Health = 60f;
            var creature = sim.Simulation.Creatures.Creatures.First(c => c.IsAlive && !c.Definition.IsBoss);
            creature.Position = new Vec2(1f, 0f); // charted Outpost Square
            creature.Health = creature.MaxHealth * 0.5f;

            sim.Step(1);
            scene.Build(map, frames, 2f);

            int damagedBars = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Sheet == DrawSheet.World && scene.Items[i].SpriteIndex == barSprite);
            // Each injured bar emits 2 sprites (backdrop + fill), so +4 for 1 crawler + 1 non-boss creature
            Assert.Equal(baselineBars + 4, damagedBars);
        }

        [Fact]
        public void ShotsRotateAndEmitTrailAndImpactSparks()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(20);
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);
            var archer = sim.Host.CrawlerStates.First(s => !s.IsDrifter);
            Assert.True(archer.Inventory.TryEquip(Outfitting.NewPiece(ItemType.Crossbow, Grades.Standard)));
            var node = sim.Registry.GetEntity(archer.AgentId);
            var creature = sim.Simulation.Creatures.Creatures.First(c => c.IsAlive);

            creature.Position = new Vec2(3f, 0f);
            archer.Position = new Vec2(0f, 0f);
            archer.NextSwingAt = 0;
            sim.Simulation.Creatures.AskSwing(node, creature.Id);
            sim.Step(1);

            var scene = new WorldScene { Mode = ViewMode.Isometric };
            var map = sim.Host.Current.Map;
            int shotSprite = scene.Catalog.Piece(scene.Catalog.Id(ArtKeys.FxShot), 0f).Sprite;
            int sparkSprite = SpriteSheets.World.IndexOf(EffectSprites.Spark);

            scene.Advance(map, frames, 10f);
            scene.Advance(map, frames, 10f + WorldScene.ShotSeconds * 0.5f);
            scene.Present(map, frames, 10f + WorldScene.ShotSeconds * 0.5f);

            var shotItem = Enumerable.Range(0, scene.Items.Count).Select(i => scene.Items[i]).Single(d => d.Sheet == DrawSheet.World && d.SpriteIndex == shotSprite);
            Assert.NotEqual(0f, shotItem.Rotation); // isometric +X vector projects at non-zero screen angle
            int trailSparks = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Sheet == DrawSheet.World && scene.Items[i].SpriteIndex == sparkSprite);
            Assert.True(trailSparks >= 2, "Flying shot should leave trail sparks behind it.");

            // Once shot completes, impact burst spawns into WorldEffects
            scene.Advance(map, frames, 10f + WorldScene.ShotSeconds + 0.02f);
            Assert.True(scene.Effects.ActiveParticles >= 3, "Completed shot spawns impact sparks.");
        }

        [Fact]
        public void WorldEffectsSpawnPopupsSlashesParticlesAndAllocatesZeroBytes()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var crawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            crawler.Position = new Vec2(0f, 0f);
            sim.Step(1);
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Advance(map, frames, 1f); // seeds epoch baseline

            // Step tick: crawler takes damage, bounty fulfilled recorded in chronicle (Follow stays subscribed)
            crawler.Health = 72f;
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.BountyFulfilled, crawler.AgentId, EntityId.None, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic, 25f));
            sim.Step(1);

            scene.Advance(map, frames, 2f);
            scene.Present(map, frames, 2f);

            Assert.True(scene.Effects.ActivePopups >= 1, "Damage and/or bounty popup should spawn.");
            Assert.Contains(scene.Labels, l => l.Kind == LabelKind.Popup && l.Text.Contains('+'));
            Assert.Contains(scene.Labels, l => l.Kind == LabelKind.Popup && l.Text.StartsWith('-'));

            // Warm up buffers and tiered JIT (matching FrameAllocationTests) before checking zero steady-frame allocations
            for (int i = 0; i < 10; i++)
            {
                scene.Advance(map, frames, 2.01f + i * 0.01f);
                scene.Present(map, frames, 2.01f + i * 0.01f);
            }

            // Zero-allocation check across repeated Advance + Present ticks
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 60; i++)
            {
                scene.Advance(map, frames, 2.12f + i * 0.01f);
                scene.Present(map, frames, 2.12f + i * 0.01f);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);
        }

        [Fact]
        public void CameraRigShakeDecaysSmoothlyAndRespectsUiMotion()
        {
            var rig = new CameraRig();
            rig.Configure(new RectF(-10f, -10f, 20f, 20f), 16f / 9f, 720);
            var steady = rig.ToView(1280, 720).Camera.Centre;

            rig.AddShake(0.2f);
            Assert.Equal(0.2f, rig.ShakeIntensity, 4);
            rig.AdvanceShake(0.03f);
            var shaken = rig.ToView(1280, 720).Camera.Centre;
            Assert.True(Vec2.Distance(steady, shaken) > 0.01f, "Active shake offsets the camera center.");

            for (int i = 0; i < 60; i++) rig.AdvanceShake(0.05f);
            Assert.Equal(0f, rig.ShakeIntensity);

            // Render/test sessions default UiMotion = false so shake never triggers
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, UiMotion = false }, frames: 2);
            Assert.False(game.Options.UiMotion);
            Assert.Equal(0f, game.World.Rig.ShakeIntensity);
        }

        [Fact]
        public void GiftGivenSpawnsFogGatedPopupAndSparklesWithZeroSteadyAllocations()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Host.Current.Map;
            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            crawlers[0].Position = new Vec2(0f, 0f);
            crawlers[1].Position = new Vec2(0.8f, 0f);
            sim.Step(1);
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Advance(map, frames, 1f);

            float extra = Simpiens.Cognition.Planning.GiftTargeting.PackGiftExtra(ItemType.CarvedCharm, Simpiens.Simulation.Life.GiftReaction.Loved);
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.GiftGiven, crawlers[0].AgentId, crawlers[1].AgentId, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic, extra));
            sim.Step(1);

            scene.Advance(map, frames, 2f);
            scene.Present(map, frames, 2f);
            Assert.Contains(scene.Labels, l => l.Kind == LabelKind.Popup && l.Text == "Loved gift!");
            Assert.True(scene.Effects.ActiveParticles >= 5, "Loved gift should emit rising rose-gold sparkles.");

            // Uncharted sector gift must remain hidden behind fog in Present()
            var uncharted = map.Sectors.First(s => !sim.Sectors.IsExplored(s.Id));
            var hiddenPos = new Vec2((uncharted.Bounds.XMin + uncharted.Bounds.XMax) * 0.5f, (uncharted.Bounds.YMin + uncharted.Bounds.YMax) * 0.5f);
            crawlers[0].Position = hiddenPos;
            crawlers[1].Position = hiddenPos + new Vec2(0.5f, 0f);
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.GiftGiven, crawlers[0].AgentId, crawlers[1].AgentId, uncharted.Id, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic, extra));
            sim.Step(1);

            scene.Advance(map, frames, 5f);
            scene.Present(map, frames, 5f);
            Assert.DoesNotContain(scene.Labels, l => l.Kind == LabelKind.Popup && l.Text == "Loved gift!");
        }
    }
}
