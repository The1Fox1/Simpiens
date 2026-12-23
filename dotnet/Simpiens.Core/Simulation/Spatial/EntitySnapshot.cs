using System;
using Simpiens.Simulation.Economy;
namespace Simpiens.Simulation.Spatial
{
    /// <summary>
    /// A lightweight, stack-allocated data representation of an entity at a specific point in time.
    /// Used by the cognitive engine to read world state without triggering locks or GC on the main thread.
    /// </summary>
    public readonly struct EntitySnapshot
    {
        public readonly EntityId Id;
        public readonly Vec2 Position;
        public readonly Vec2 Velocity;
        public readonly float Radius;
        public readonly EntityType Type;
        public readonly bool IsCollapsed;
        public readonly float Hunger;
        public readonly ItemType ResourceKind;
        /// <summary>Favourite taste tag of a pawn (byte-backed <c>TasteTag</c>, 0 for non-pawns / unset; Epic LIFE-2, L5.4).</summary>
        public readonly byte TasteLike;

        public EntitySnapshot(EntityId id, Vec2 position, Vec2 velocity, float radius, EntityType type)
            : this(id, position, velocity, radius, type, false, 0f)
        {
        }

        public EntitySnapshot(EntityId id, Vec2 position, Vec2 velocity, float radius, EntityType type, bool isCollapsed, float hunger)
            : this(id, position, velocity, radius, type, isCollapsed, hunger, ItemType.None, 0)
        {
        }

        public EntitySnapshot(EntityId id, Vec2 position, Vec2 velocity, float radius, EntityType type, bool isCollapsed, float hunger, ItemType resourceKind, byte tasteLike = 0)
        {
            ResourceKind = resourceKind;
            TasteLike = tasteLike;
            Id = id;
            Position = position;
            Velocity = velocity;
            Radius = radius;
            Type = type;
            IsCollapsed = isCollapsed;
            Hunger = hunger;
        }
    }
}
