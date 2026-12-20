using System;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Memory;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Planning.Actions;
using Simpiens.Cognition.Planning.Goals;
using Simpiens.Cognition.Social;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Testing.Social
{
    /// <summary>
    /// Epic LIFE-2 Plan 1 (L4.4): verifies that <see cref="SocialTargeting"/> selects reachable awake peers
    /// (prioritizing an active <see cref="Want.SeeAFriend"/>), <see cref="SocializeGoal"/> activates for
    /// <see cref="Want.SeeAFriend"/> even when social drive is full, and <see cref="TravelToPeerAction"/>
    /// emits <see cref="SeekPeerIntent"/> targeting that peer rather than wandering.
    /// </summary>
    public class PeerSeekingValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[PeerSeekingValidator] Beginning peer-seeking validation...");
            ValidateWantedFriendPriority();
            ValidateWarmestNearbySelection();
            TestLog.Log("<color=green>[PeerSeekingValidator] ALL 2 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateWantedFriendPriority()
        {
            var selfId = new EntityId(1, 0, 0, 1);
            var strangerId = new EntityId(2, 0, 0, 1);
            var friendId = new EntityId(3, 0, 0, 1);

            var snapshot = BuildSnapshot(
                new EntitySnapshot(selfId, new Vec2(0f, 0f), Vec2.Zero, 0.4f, EntityType.Pawn),
                new EntitySnapshot(strangerId, new Vec2(3f, 0f), Vec2.Zero, 0.4f, EntityType.Pawn),
                new EntitySnapshot(friendId, new Vec2(12f, 0f), Vec2.Zero, 0.4f, EntityType.Pawn));

            var mem = new AgentMemory();
            mem.SetAffinity(friendId, new AffinityRecord(40, 30, 0, 10, 2, 10));

            var life = default(CrawlerLife);
            WantRules.Add(ref life, new WantSlot { Want = (ushort)Want.SeeAFriend, ExpiresAt = 5000, Friend = friendId });

            var ctx = new AgentContext(
                selfId, new Vec2(0f, 0f), new AgentNeeds(10f, 90f, 80f), 0f,
                snapshot, mem, currentTick: 300, life: life);

            var goal = new SocializeGoal();
            Assert(goal.IsValid(ctx), "SocializeGoal must be valid when holding an active SeeAFriend want.");
            Assert(goal.BasePriority(ctx) >= 25f, $"SeeAFriend must lift SocializeGoal base priority ({goal.BasePriority(ctx)}).");

            var action = new TravelToPeerAction();
            var intent = action.CreateIntent(ctx);
            Assert(intent is SeekPeerIntent seek && seek.TargetPeerId == friendId,
                $"TravelToPeerAction must emit SeekPeerIntent targeting the wanted friend ({intent?.GetType().Name}).");
            TestLog.Log("[PASS] Test 1: Want.SeeAFriend activates SocializeGoal and targets the named friend via SeekPeerIntent.");
        }

        private static void ValidateWarmestNearbySelection()
        {
            var selfId = new EntityId(10, 0, 0, 1);
            var coldId = new EntityId(11, 0, 0, 1);
            var warmId = new EntityId(12, 0, 0, 1);

            var snapshot = BuildSnapshot(
                new EntitySnapshot(selfId, new Vec2(0f, 0f), Vec2.Zero, 0.4f, EntityType.Pawn),
                new EntitySnapshot(coldId, new Vec2(4f, 0f), Vec2.Zero, 0.4f, EntityType.Pawn),
                new EntitySnapshot(warmId, new Vec2(6f, 0f), Vec2.Zero, 0.4f, EntityType.Pawn));

            var mem = new AgentMemory();
            mem.SetAffinity(coldId, new AffinityRecord(-10, -25, 0, 0, 1, 10)); // distrusted -> skipped
            mem.SetAffinity(warmId, new AffinityRecord(45, 35, 0, 10, 3, 10));

            var ctx = new AgentContext(
                selfId, new Vec2(0f, 0f), new AgentNeeds(10f, 90f, 30f), 0f,
                snapshot, mem, currentTick: 400);

            Assert(SocialTargeting.TryChoosePeer(ctx, out var chosen, out _, out _) && chosen == warmId,
                $"SocialTargeting should pick the warm trusted peer and skip the distrusted one (got {chosen}).");
            TestLog.Log("[PASS] Test 2: SocialTargeting picks warmest trusted reachable peer and skips distrusted peers.");
        }

        private static SharedWorldSnapshot BuildSnapshot(params EntitySnapshot[] entities)
        {
            var snapshot = new SharedWorldSnapshot(32, 32, 4f, 16, _ => { });
            for (int i = 0; i < entities.Length; i++)
            {
                var e = entities[i];
                int cx = Math.Clamp((int)MathF.Floor(e.Position.X / 4f) + 16, 0, 31);
                int cy = Math.Clamp((int)MathF.Floor(e.Position.Y / 4f) + 16, 0, 31);
                snapshot.AddEntity(cx, cy, e);
            }
            return snapshot;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[PeerSeekingValidator] FAILED: " + message);
        }
    }
}
