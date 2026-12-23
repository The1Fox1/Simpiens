using System;

namespace Simpiens.Simulation.Items
{
    /// <summary>
    /// The groups an item belongs to, as flags: an item can be in several (a medicinal herb is a resource, a medicine and
    /// a consumable). Code asks for a group rather than naming items (the item system refactor, 2026-10-26). A flag test is
    /// free on the tick path, allocates nothing and is deterministic.
    /// </summary>
    [Flags]
    public enum ItemCategory : uint
    {
        None = 0,

        /// <summary>A raw material: harvested from a node, or taken from a slain creature (<see cref="Creature"/>).</summary>
        Resource = 1u << 0,

        /// <summary>Used up for an effect.</summary>
        Consumable = 1u << 1,

        /// <summary>A consumable that eases hunger.</summary>
        Food = 1u << 2,

        /// <summary>A consumable that heals.</summary>
        Medicine = 1u << 3,

        /// <summary>Worn or wielded; exactly one of <see cref="Weapon"/>, <see cref="Protection"/> or <see cref="Tool"/>.</summary>
        Equipment = 1u << 4,
        Weapon = 1u << 5,
        Protection = 1u << 6,
        Tool = 1u << 7,

        /// <summary>Origin, for future rules (a pickaxe for minerals).</summary>
        Mineral = 1u << 8,
        Botanical = 1u << 9,

        /// <summary>Found only in hazard sectors.</summary>
        Hazardous = 1u << 10,

        /// <summary>
        /// Origin: from a creature's body (Epic 10 Part 3, K4.2). No node yields a creature's material, so no Gather bounty
        /// asks for it and no pickaxe works it.
        /// </summary>
        Creature = 1u << 11,

        /// <summary>A manual (Epic 11, S3.2, D11): read at rest, practising the work its <see cref="ManualBlock"/> names, and used up.</summary>
        Manual = 1u << 12,

        /// <summary>
        /// Served at a venue (Epic LIFE-1 plan 2, T.3, D19): bought from the stall's stock as an activity begins at the tavern and
        /// taken there and then. No resident buys one to carry, and none is eaten from a pack: it is in no group anyone buys by.
        /// </summary>
        Served = 1u << 13,

        /// <summary>
        /// A personal good or keepsake gift (Epic LIFE-2, L5.1, Q4): bought at the stall with spare gold for oneself or to give a peer.
        /// Carries a <see cref="Simpiens.Simulation.Life.TasteTag"/> on its <see cref="ItemDefinition"/>.
        /// </summary>
        Personal = 1u << 14
    }
}
