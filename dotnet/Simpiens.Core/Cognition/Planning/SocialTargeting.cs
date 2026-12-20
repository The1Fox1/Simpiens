using System;
using System.Collections.Generic;
using Simpiens.Cognition.Contracts;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Spatial;

namespace Simpiens.Cognition.Planning
{
    /// <summary>
    /// Pure, allocation-free off-thread peer selection for <see cref="Goals.SocializeGoal"/> and
    /// <see cref="WantTarget.Friend"/> wants (Epic LIFE-2, L4.4, F1). Replaces the WanderIntent placeholder in
    /// <see cref="Actions.TravelToPeerAction"/>.
    /// </summary>
    public static class SocialTargeting
    {
        public const float SearchRadius = 40f;
        public const float ConversationReach = 2.2f;

        [ThreadStatic]
        private static List<EntitySnapshot> _nearby;

        /// <summary>
        /// True when the crawler holds an active <see cref="WantTarget.Friend"/> want whose named peer is alive,
        /// not collapsed, and standing in a safe, explored zone.
        /// </summary>
        public static bool TryChooseWantedFriend(AgentContext context, out EntityId peerId, out Vec2 peerPos, out float pull)
        {
            peerId = default;
            peerPos = default;
            pull = 0f;
            var snapshot = context.Snapshot;
            if (snapshot == null) return false;

            var life = context.Life;
            for (int w = 0; w < CrawlerLife.WantCapacity; w++)
            {
                var slot = life.WantAt(w);
                var row = WantTable.Get((Want)slot.Want);
                if (row == null || row.Target != WantTarget.Friend || slot.Friend.IsEmpty || context.CurrentTick >= slot.ExpiresAt)
                    continue;
                if (TryFindSafePeer(context, slot.Friend, out peerPos))
                {
                    peerId = slot.Friend;
                    pull = row.Strength + 10f;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Selects the best reachable, awake, safe peer to walk over and converse with.
        /// Prioritizes an active <see cref="WantTarget.Friend"/> target; otherwise scores nearby peers by affinity and distance.
        /// </summary>
        public static bool TryChoosePeer(AgentContext context, out EntityId peerId, out Vec2 peerPos, out float score)
        {
            if (TryChooseWantedFriend(context, out peerId, out peerPos, out score)) return true;

            peerId = default;
            peerPos = default;
            score = float.MinValue;
            var snapshot = context.Snapshot;
            if (snapshot == null) return false;

            var nearby = _nearby ??= new List<EntitySnapshot>(24);
            nearby.Clear();
            snapshot.GetEntitiesInRange(context.Position, SearchRadius, nearby);

            for (int i = 0; i < nearby.Count; i++)
            {
                var other = nearby[i];
                if (other.Id == context.AgentId || other.Type != EntityType.Pawn || other.IsCollapsed) continue;
                if (!IsSafeToVisit(context, other.Position)) continue;

                float warmth = 0f, trust = 0f;
                if (context.Memory != null)
                {
                    var aff = context.Memory.GetAffinity(other.Id, context.CurrentTick);
                    if (aff.Trust < -20 || aff.Fear > 60) continue;
                    // Respect recent conversation cooldown to prevent ping-ponging the same peer every few ticks
                    if (aff.LastInteractionTick != 0 && context.CurrentTick < aff.LastInteractionTick + 100) continue;
                    warmth = aff.Warmth;
                    trust = aff.Trust;
                }

                float dist = Vec2.Distance(context.Position, other.Position);
                float candidate = 12f + warmth * 0.4f + trust * 0.2f - dist * 0.5f;
                if (candidate > score || (candidate == score && other.Id.CompareTo(peerId) < 0))
                {
                    score = candidate;
                    peerId = other.Id;
                    peerPos = other.Position;
                }
            }

            return !peerId.IsEmpty;
        }

        private static bool TryFindSafePeer(AgentContext context, EntityId friendId, out Vec2 peerPos)
        {
            peerPos = default;
            var snapshot = context.Snapshot;
            if (snapshot == null) return false;
            var nearby = _nearby ??= new List<EntitySnapshot>(24);
            nearby.Clear();
            snapshot.GetEntitiesInRange(context.Position, 120f, nearby);
            for (int i = 0; i < nearby.Count; i++)
            {
                var e = nearby[i];
                if (e.Id != friendId || e.Type != EntityType.Pawn || e.IsCollapsed) continue;
                if (!IsSafeToVisit(context, e.Position)) return false;
                peerPos = e.Position;
                return true;
            }
            return false;
        }

        private static bool IsSafeToVisit(AgentContext context, Vec2 position)
        {
            var map = context.Snapshot?.Map;
            if (map == null) return true;
            var sector = map.FindSector(position);
            if (!context.Snapshot.IsSectorCharted(sector.Id)) return false;
            if (sector.Hazard.IsHazardous) return false;
            return Vitality.ClearOfLairs(map, position);
        }
    }
}
