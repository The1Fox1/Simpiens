using System;
using System.Collections.Generic;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>
    /// How a class of scatter is placed on its ground (Epic PLACES plan 4, L.4), after Factorio's decoratives and Vagabond's classes:
    /// <list type="bullet">
    /// <item><see cref="PerHundred"/>: how many pieces lie on a hundred free cells at the zone's density of 100.</item>
    /// <item><see cref="Spacing"/>: how close two of the class may lie, in world units.</item>
    /// <item><see cref="Clearance"/>: how close it may lie to a piece of a class placed before it (the earlier blocks the later).</item>
    /// <item><see cref="Cluster"/>: 0 to 100, how strongly it gathers in patches, where a slow noise allows.</item>
    /// <item><see cref="WallPull"/>: 0 to 100, how much more often it lies beside a wall than in the open.</item>
    /// </list>
    /// </summary>
    public readonly struct ScatterRule
    {
        public ScatterRule(ScatterClass scatter, int perHundred, float spacing, float clearance, int cluster = 0, int wallPull = 0)
        {
            Class = scatter;
            PerHundred = perHundred;
            Spacing = spacing;
            Clearance = clearance;
            Cluster = cluster;
            WallPull = wallPull;
        }

        public ScatterClass Class { get; }
        public int PerHundred { get; }
        public float Spacing { get; }
        public float Clearance { get; }
        public int Cluster { get; }
        public int WallPull { get; }
    }

    /// <summary>
    /// A ground kind's dressing (L.4): its scatter's rules, the largest class first, and whether it is placed on the shipped maps yet
    /// (<see cref="Live"/>). A kind under review is placed only on the review sheet's swatches, until the producer's look (L.0).
    /// </summary>
    public sealed class DressingRow
    {
        public DressingRow(GroundKind kind, bool live, params ScatterRule[] scatter)
        {
            Kind = kind;
            Live = live;
            Scatter = scatter ?? Array.Empty<ScatterRule>();
        }

        public GroundKind Kind { get; }
        public bool Live { get; }
        public IReadOnlyList<ScatterRule> Scatter { get; }
    }

    /// <summary>
    /// The dressing as a table (Epic PLACES plan 4, L.4): a row per ground kind, whose classes are its <see cref="ScatterSprites"/> looks.
    /// A new class on a ground is a look there and a rule here. Densities are counted on a zone's free cells, about half its floor once
    /// the clear mask is taken out; tuned at the producer's look (L.0: "slightly more full"): in all, about a piece per two cells of floor
    /// (LF4), from the road's few to the overgrowth's many.
    /// </summary>
    public static class DressingTable
    {
        private static readonly DressingRow[] _rows =
        {
            new DressingRow(GroundKind.Worked, live: false,
                new ScatterRule(ScatterClass.Straw, 11, 2.0f, 0.8f, cluster: 40, wallPull: 60),
                new ScatterRule(ScatterClass.Pebbles, 14, 1.4f, 0.6f)),
            new DressingRow(GroundKind.Garden, live: false,
                new ScatterRule(ScatterClass.Flowers, 19, 1.2f, 0.9f, cluster: 50),
                new ScatterRule(ScatterClass.Tufts, 49, 0.8f, 0.7f, cluster: 30, wallPull: 40),
                new ScatterRule(ScatterClass.Clover, 27, 1.0f, 0.5f, cluster: 40)),
            new DressingRow(GroundKind.Rubble, live: true,
                new ScatterRule(ScatterClass.Boulders, 8, 2.6f, 1.2f, cluster: 30, wallPull: 80),
                new ScatterRule(ScatterClass.Stones, 14, 2.2f, 1.0f, cluster: 35, wallPull: 70),
                new ScatterRule(ScatterClass.OreChips, 19, 1.2f, 0.7f, cluster: 45, wallPull: 50),
                new ScatterRule(ScatterClass.Pebbles, 68, 0.7f, 0.5f, cluster: 20)),
            new DressingRow(GroundKind.Damp, live: false,
                new ScatterRule(ScatterClass.Puddles, 16, 2.0f, 1.0f, cluster: 40),
                new ScatterRule(ScatterClass.Slime, 11, 1.6f, 0.7f, cluster: 50, wallPull: 50),
                new ScatterRule(ScatterClass.Bones, 5, 2.6f, 0.8f),
                new ScatterRule(ScatterClass.Scraps, 14, 1.2f, 0.6f, cluster: 30)),
            new DressingRow(GroundKind.Overgrown, live: false,
                new ScatterRule(ScatterClass.Ferns, 27, 1.1f, 0.9f, cluster: 40, wallPull: 50),
                new ScatterRule(ScatterClass.Toadstools, 11, 1.8f, 0.7f, cluster: 60),
                new ScatterRule(ScatterClass.Sprigs, 32, 0.9f, 0.6f, cluster: 25),
                new ScatterRule(ScatterClass.Leaves, 27, 0.9f, 0.5f, cluster: 30)),
            new DressingRow(GroundKind.Crystal, live: false,
                new ScatterRule(ScatterClass.Crystals, 22, 1.4f, 0.9f, cluster: 50, wallPull: 60),
                new ScatterRule(ScatterClass.Pebbles, 27, 0.9f, 0.6f, cluster: 20)),
            new DressingRow(GroundKind.Dirt, live: false,
                new ScatterRule(ScatterClass.Tufts, 11, 1.4f, 0.8f, cluster: 30, wallPull: 80),
                new ScatterRule(ScatterClass.Pebbles, 16, 1.1f, 0.6f)),
            new DressingRow(GroundKind.Ancient, live: false,
                new ScatterRule(ScatterClass.Masonry, 11, 2.2f, 1.0f, cluster: 40, wallPull: 60),
                new ScatterRule(ScatterClass.Webs, 8, 2.6f, 0.8f, wallPull: 90),
                new ScatterRule(ScatterClass.Bones, 8, 2.0f, 0.7f, cluster: 30),
                new ScatterRule(ScatterClass.Pebbles, 22, 1.0f, 0.6f, cluster: 20)),
        };

        /// <summary>Every row, in the kinds' order.</summary>
        public static IReadOnlyList<DressingRow> All => _rows;

        /// <summary>The row of <paramref name="kind"/>, or null for None (nothing is scattered on the old flagstone).</summary>
        public static DressingRow Get(GroundKind kind)
        {
            foreach (var row in _rows) if (row.Kind == kind) return row;
            return null;
        }
    }
}
