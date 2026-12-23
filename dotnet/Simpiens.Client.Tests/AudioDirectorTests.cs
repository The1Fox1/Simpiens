using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Core.Session;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Audio;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class AudioDirectorTests
    {
        private static View MakeView(Vec2 centre, float zoom = 1f)
        {
            var proj = TopDownProjection.Instance;
            var cam = new ViewCamera(centre, proj.ArtPixelsPerUnit * zoom, 1280, 720);
            return new View(proj, cam);
        }

        [Fact]
        public void ChronicleCombatHealAndShotEventsEmitExpectedSounds()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(15);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);

            // Initial advance seeds baseline without emitting spurious startup hits
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.05f, 1f, paused: false);

            var crawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            crawler.Position = new Vec2(0f, 0f);
            var archer = sim.Host.CrawlerStates.Skip(1).First(c => !c.IsDrifter);
            Assert.True(archer.Inventory.TryEquip(Outfitting.NewPiece(ItemType.Crossbow, Grades.Standard)));
            var archerEntity = sim.Registry.GetEntity(archer.AgentId);
            var creature = sim.Simulation.Creatures.Creatures.First(c => c.IsAlive && !c.Definition.IsBoss);
            var boss = sim.Simulation.Creatures.Creatures.First(c => c.IsAlive && c.Definition.IsBoss);
            archer.Position = new Vec2(0f, 0f);
            archer.NextSwingAt = 0;
            creature.Position = new Vec2(3f, 0f);

            // Trigger ranged shot + crawler damage + chronicle events
            sim.Simulation.Creatures.AskSwing(archerEntity, creature.Id);
            crawler.Health = MathF.Max(1f, crawler.Health - 20f);
            uint nextTick = (uint)sim.Clock.CurrentTick + 1;
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawler.AgentId, EntityId.None, 0, nextTick, ChronicleIntensity.Notable, 10f));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SupplyCaravanArrived, EntityId.None, EntityId.None, 0, nextTick, ChronicleIntensity.Notable));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.MasterpieceMade, crawler.AgentId, EntityId.None, 0, nextTick, ChronicleIntensity.Dramatic));
            sim.Step(1);

            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            var emitted = director.Commands.ToArray().Select(c => c.Id).ToHashSet();

            Assert.Contains(SoundId.TradeCoins, emitted);
            Assert.Contains(SoundId.CaravanBell, emitted);
            Assert.Contains(SoundId.StingMasterpiece, emitted);
            Assert.Contains(SoundId.BowLoose, emitted);
            Assert.Contains(SoundId.MeleeHit, emitted);

            // Uncharted boss swing inside its hidden lair must NOT leak audio through fog (Producer Decision D1 = C)
            var victim = sim.Host.CrawlerStates.Last(c => !c.IsDrifter);
            boss.Position = boss.Home;
            victim.Position = boss.Home + new Vec2(0.4f, 0f);
            boss.Mode = CreatureMode.Chase;
            boss.Target = victim.AgentId;
            boss.NextSwingAt = 0;
            sim.Step(1);

            director.Advance(frames.Current, frames, map, MakeView(boss.Home), 0.50f, 1f, paused: false);
            Assert.DoesNotContain(director.Commands.ToArray(), c => c.Id == SoundId.BossSlam);

            // Once the boss's sector is charted, its slam emits BossSlam cleanly
            int bossSector = sim.Sectors.GetSectorAt(boss.Home).Id;
            sim.Sectors.SetExplored(bossSector, true);
            boss.Position = boss.Home;
            victim.Position = boss.Home + new Vec2(0.4f, 0f);
            boss.Mode = CreatureMode.Chase;
            boss.Target = victim.AgentId;
            boss.NextSwingAt = 0;
            sim.Step(1);

            director.Advance(frames.Current, frames, map, MakeView(boss.Home), 0.50f, 1f, paused: false);
            Assert.Contains(director.Commands.ToArray(), c => c.Id == SoundId.BossSlam);
        }

        [Fact]
        public void SpatialPanAndAttenuationFollowCameraCoordinates()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(10);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);

            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.05f, 1f, paused: false);

            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            crawlers[0].Position = new Vec2(-25f, 0f); // left of camera
            crawlers[1].Position = new Vec2(25f, 0f);  // right of camera
            crawlers[0].Health = MathF.Max(1f, crawlers[0].Health - 20f);
            sim.Step(1);

            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            var leftHit = director.Commands.ToArray().First(c => c.Id == SoundId.MeleeHit);
            Assert.True(leftHit.Pan < -0.3f, $"Expected negative left pan, got {leftHit.Pan}");

            // Cooldown expiry + hit on the right
            crawlers[1].Health = MathF.Max(1f, crawlers[1].Health - 20f);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            var rightHit = director.Commands.ToArray().First(c => c.Id == SoundId.MeleeHit);
            Assert.True(rightHit.Pan > 0.3f, $"Expected positive right pan, got {rightHit.Pan}");

            // Far distant source falls below near source volume or gets culled beyond 2.2x radius
            crawlers[0].Position = new Vec2(-3f, 0f);
            crawlers[0].Health = MathF.Max(1f, crawlers[0].Health - 15f);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            var nearHit = director.Commands.ToArray().First(c => c.Id == SoundId.MeleeHit);

            crawlers[1].Position = new Vec2(55f, 0f);
            crawlers[1].Health = MathF.Max(1f, crawlers[1].Health - 15f);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            var farHits = director.Commands.ToArray().Where(c => c.Id == SoundId.MeleeHit).ToArray();
            Assert.True(farHits.Length == 0 || farHits[0].Volume < nearHit.Volume);
        }

        [Fact]
        public void HighSpeedThrottlingPauseSuppressionAndPriorityCapHold()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(10);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);

            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.05f, 1f, paused: false);

            var crawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            crawler.Position = new Vec2(0f, 0f);

            // Pause suppresses all one-shot emissions
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawler.AgentId, EntityId.None, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Notable, 10f));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 1.0f, 1f, paused: true);
            Assert.Equal(0, director.Commands.Length);

            // At 10x speed, TradeCoins base cooldown (0.35s) doubles to 0.70s
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawler.AgentId, EntityId.None, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Notable, 10f));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 1.0f, 10f, paused: false);
            var first = director.Commands.ToArray().Single(c => c.Id == SoundId.TradeCoins);

            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawler.AgentId, EntityId.None, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Notable, 10f));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.45f, 10f, paused: false); // < 0.70s at 10x
            Assert.DoesNotContain(director.Commands.ToArray(), c => c.Id == SoundId.TradeCoins);

            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawler.AgentId, EntityId.None, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Notable, 10f));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.40f, 10f, paused: false); // now 0.85s >= 0.70s
            var second = director.Commands.ToArray().Single(c => c.Id == SoundId.TradeCoins);
            Assert.True(second.Volume < AudioSpecs.Get(SoundId.TradeCoins).BaseVolume, "Routine cues scale down cleanly at 10x speed.");
            Assert.True(first.Volume < AudioSpecs.Get(SoundId.TradeCoins).BaseVolume);

            // More than MaxCommandsPerFrame distinct sounds in one tick cap cleanly at 12 and keep high-priority stings
            var directorCap = new WorldAudioDirector();
            sim.Step(1);
            directorCap.Advance(frames.Current, frames, map, view, 0.05f, 1f, paused: false);
            var tick2 = (uint)sim.Clock.CurrentTick + 1;
            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            var c1 = crawlers[0];
            c1.Position = new Vec2(0f, 0f);
            c1.Health = MathF.Max(1f, c1.Health - 20f);
            var boss = sim.Simulation.Creatures.Creatures.First(c => c.IsAlive && c.Definition.IsBoss);
            boss.Position = new Vec2(0.8f, 0f);
            boss.Mode = CreatureMode.Chase;
            boss.Target = c1.AgentId;
            boss.NextSwingAt = 0;
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, c1.AgentId, EntityId.None, 0, tick2, ChronicleIntensity.Notable));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.StationBuilt, EntityId.None, EntityId.None, 0, tick2, ChronicleIntensity.Notable));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.BountyPosted, EntityId.None, EntityId.None, 0, tick2, ChronicleIntensity.Notable));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SupplyCaravanArrived, EntityId.None, EntityId.None, 0, tick2, ChronicleIntensity.Notable));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SkillBandReached, c1.AgentId, EntityId.None, 0, tick2, ChronicleIntensity.Notable));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerDowned, c1.AgentId, EntityId.None, 0, tick2, ChronicleIntensity.Crisis));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CreatureNamed, boss.Id, c1.AgentId, 0, tick2, ChronicleIntensity.Dramatic));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.MasterpieceMade, c1.AgentId, EntityId.None, 0, tick2, ChronicleIntensity.Dramatic));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CreatureSlain, c1.AgentId, EntityId.None, 0, tick2, ChronicleIntensity.Notable));
            sim.Step(1);
            directorCap.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            Assert.True(directorCap.Commands.Length <= WorldAudioDirector.MaxCommandsPerFrame);
            Assert.Contains(directorCap.Commands.ToArray(), c => c.Id == SoundId.StingMasterpiece);
        }

        [Fact]
        public void AmbientMixRespondsToEveningTavernLitWorkshopAndPause()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(10);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);

            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 5f, 1f, paused: false);
            var morning = director.Ambient;
            Assert.True(morning.CaveWind > 0.3f);
            Assert.True(morning.HearthCrackle > 0.1f);
            Assert.True(morning.TavernEvening < 0.05f);

            // Step to evening (~20:00 -> tick ~5880)
            sim.Step(5880 - sim.Clock.CurrentTick);
            for (int i = 0; i < 10; i++)
                director.Advance(frames.Current, frames, map, view, 0.5f, 1f, paused: false);
            var evening = director.Ambient;
            Assert.True(evening.TavernEvening > 0.15f, $"Expected warm tavern bed in evening, got {evening.TavernEvening}");

            // Pause attenuates ambient
            for (int i = 0; i < 15; i++)
                director.Advance(frames.Current, frames, map, view, 0.5f, 1f, paused: true);
            Assert.True(director.Ambient.CaveWind < evening.CaveWind * 0.7f);
        }

        [Fact]
        public void SteadyWorldAudioDirectorUpdatesAllocateZeroBytes()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(5);
            var map = sim.Host.Current.Map;
            var frameA = new WorldViewFrame();
            var frameB = new WorldViewFrame();
            frameA.Capture(sim.Registry.ActiveEntities, sim.Sectors, sim.Clock.CurrentTick, 1);
            sim.Step(1);
            frameB.Capture(sim.Registry.ActiveEntities, sim.Sectors, sim.Clock.CurrentTick, 1);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);

            // Warmup to populate dictionaries & epoch
            director.Advance(frameA, null, map, view, 0.033f, 1f, paused: false);
            director.Advance(frameB, null, map, view, 0.033f, 1f, paused: false);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 60; i++)
            {
                director.Advance((i & 1) == 0 ? frameA : frameB, null, map, view, 0.033f, 1f, paused: false);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(0, allocated);
        }

        [Fact]
        public void PeerGiftEmitsSpatialFogGatedChimeWhileSelfTreatStaysQuiet()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(5);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.05f, 1f, paused: false);

            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            crawlers[0].Position = new Vec2(0f, 0f);
            crawlers[1].Position = new Vec2(0.8f, 0f);
            float extra = Simpiens.Cognition.Planning.GiftTargeting.PackGiftExtra(ItemType.CarvedCharm, Simpiens.Simulation.Life.GiftReaction.Loved);

            // Self-treat (ActorBId == None) does not trigger peer chime
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.GiftGiven, crawlers[0].AgentId, EntityId.None, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Notable, extra));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            Assert.DoesNotContain(director.Commands.ToArray(), c => c.Id == SoundId.HealChime);

            // Peer gift in charted square emits HealChime
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.GiftGiven, crawlers[0].AgentId, crawlers[1].AgentId, 0, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic, extra));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, view, 0.50f, 1f, paused: false);
            Assert.Contains(director.Commands.ToArray(), c => c.Id == SoundId.HealChime);

            // Peer gift in uncharted sector must NOT leak audio through fog
            var uncharted = map.Sectors.First(s => !sim.Sectors.IsExplored(s.Id));
            var hiddenPos = new Vec2((uncharted.Bounds.XMin + uncharted.Bounds.XMax) * 0.5f, (uncharted.Bounds.YMin + uncharted.Bounds.YMax) * 0.5f);
            crawlers[0].Position = hiddenPos;
            crawlers[1].Position = hiddenPos + new Vec2(0.5f, 0f);
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.GiftGiven, crawlers[0].AgentId, crawlers[1].AgentId, uncharted.Id, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic, extra));
            sim.Step(1);
            director.Advance(frames.Current, frames, map, MakeView(hiddenPos), 0.50f, 1f, paused: false);
            Assert.DoesNotContain(director.Commands.ToArray(), c => c.Id == SoundId.HealChime);
        }
    }
}
