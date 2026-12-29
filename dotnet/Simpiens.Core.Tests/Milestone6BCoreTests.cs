using System;
using System.IO;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Pathfinding;
using Simpiens.Core.Session;
using Simpiens.Hosting;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Movement;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Core.Tests
{
    public class Milestone6BCoreTests
    {
        [Fact]
        public void ThoughtTableCapacityExpandedTo128()
        {
            Assert.True(ThoughtTable.Capacity >= 128, $"Expected ThoughtTable.Capacity >= 128, got {ThoughtTable.Capacity}.");
        }

        [Fact]
        public void CreatureServiceResetClearsTransientCombatBuffers()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var creatures = sim.Simulation.Creatures;
            Assert.NotNull(creatures);
            creatures.Reset();
            Assert.Empty(creatures.ShotsThisTick);
        }

        [Fact]
        public void SaveFileTryReadPreviewRejectsTruncatedHeaderAndShortPayload()
        {
            Assert.False(SaveFile.TryReadPreview(new byte[12], out _, out _));

            using var ms = new MemoryStream();
            Assert.False(SaveFile.TryReadPreview(ms, out _, out _));

            // Valid 24-byte SIMPSAVE header with payloadLength <= 4 (PreviewLengthSize)
            byte[] header = new byte[SaveFile.HeaderSize + 4];
            System.Text.Encoding.ASCII.GetBytes("SIMPSAVE").CopyTo(header, 0);
            BitConverter.GetBytes(SessionSaveHeader.CurrentFormatVersion).CopyTo(header, 8);
            BitConverter.GetBytes(4).CopyTo(header, 12); // payloadLength == PreviewLengthSize
            Assert.False(SaveFile.TryReadPreview(header, out _, out _));
        }

        [Fact]
        public void SaveGameServiceSanitizesReservedNamesAndDeletesValidSave()
        {
            Assert.Equal("save-con", SaveGameService.ResolveManualSlug("CON"));
            Assert.Equal("save-nul", SaveGameService.ResolveManualSlug("nul"));
            Assert.Equal("save-com1", SaveGameService.ResolveManualSlug("com1"));
            Assert.Equal("my-outpost-1", SaveGameService.ResolveManualSlug("My Outpost! #1"));

            string tempDir = Path.Combine(Path.GetTempPath(), "simpiens-m6b-core-" + Guid.NewGuid().ToString("N"));
            try
            {
                using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
                sim.Respawn(OutpostSession.SessionId);
                var service = new SaveGameService(sim.Host, tempDir);
                var saved = service.QuickSave();
                Assert.True(saved.Succeeded);
                Assert.True(File.Exists(service.QuickSavePath));

                Assert.True(service.DeleteSave(service.QuickSavePath, out string err), err);
                Assert.False(File.Exists(service.QuickSavePath));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }

        [Fact]
        public void AspirationRulesDrawExcludesAlreadySatisfiedFortuneAndCompanion()
        {
            var personality = AgentPersonality.Neutral;
            var traits = default(CrawlerTraits);
            var skills = default(SkillSet);
            uint fortuneTarget = AspirationTable.TargetOf(AspirationKind.BuildAFortune);

            for (ulong seed = 1; seed <= 40; seed++)
            {
                var drawn = AspirationRules.Draw(seed, new EntityId((uint)seed, 0, 0, 1), personality, traits, skills,
                    tick: 100, isArtisan: false, isGuildMember: false,
                    gold: fortuneTarget, hasKeepsake: true, bestBondStageScore: 3);
                Assert.NotEqual(AspirationKind.BuildAFortune, drawn);
                Assert.NotEqual(AspirationKind.FindACompanion, drawn);
            }
        }

        [Fact]
        public void LocomotionFlowTurnsBlocksThirdConsecutiveReversalAcrossShortPause()
        {
            var registry = new WorldRegistry();
            var partition = new SpatialHashGrid();
            partition.Initialize(64f, 64f, 1f);
            var loco = new Locomotion(partition, registry);

            var walker = new WorldEntity(new EntityId(1, 0, 0, 0), EntityType.Pawn, new Vec2(0f, 0f), 0.35f, baseSpeed: 2f);
            var blockerBack = new WorldEntity(new EntityId(2, 0, 0, 0), EntityType.Pawn, new Vec2(-0.55f, 0f), 0.35f);
            registry.Register(walker);
            registry.Register(blockerBack);
            partition.UpdateFromRegistry(registry);

            var state = new ActiveIntentState
            {
                LastSampledPosition = walker.Position,
                LastStepHeading = new Vec2(1f, 0f),
                HasLastStep = true,
                RecentReversals = 2,
                IdleSteps = 3, // short pause <= 5 ticks must keep anti-reversal state active
            };

            var path = new PathResponse
            {
                Waypoints = new[] { new Vec2(-1f, 0f) },
                Length = 1,
                IsValid = true,
            };

            Vec2 start = walker.Position;
            loco.ExecutePathMovement(walker, path, state);
            // Both FlowTurns (-1 heading +/- 45 deg) have dot < -0.5f with LastStepHeading (1,0), so walker must NOT reverse
            Assert.Equal(start.X, walker.Position.X);
            Assert.Equal(start.Y, walker.Position.Y);
        }

        [Fact]
        public void SimulationManagerInDangerRespectsSafeHubUnderNocturnalLeash()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            var map = sim.Sectors.Map;
            Assert.NotNull(map);
            Assert.True(map.Beds.Count > 0);
            Vec2 bunk = map.Beds[0].Position;
            Assert.True(sim.Simulation.Creatures.IsSafeHub(bunk));
            Assert.False(sim.Simulation.InDanger(bunk));
        }
    }
}
