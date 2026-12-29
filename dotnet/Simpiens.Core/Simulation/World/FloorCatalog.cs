using System;
using System.Collections.Generic;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Simulation.Economy;

namespace Simpiens.Simulation.World
{
    /// <summary>
    /// Static immutable registry of megadungeon floors (Epic 12, D1.1, Q1), matching <see cref="Creatures.CreatureCatalog"/>.
    /// Floor 1 is registered here; Plan 2 (`D2`) registers Floor 2 ("The Sunken Galleries").
    /// </summary>
    public static class FloorCatalog
    {
        public const string Floor1Id = "floor-1";
        public const string Floor2Id = "floor-2";
        public const float DefaultStoryFollowerShare = 0.15f;

        private sealed class Tables
        {
            public readonly List<FloorDefinition> All;
            public readonly Dictionary<string, FloorDefinition> ById;
            public readonly Dictionary<int, FloorDefinition> ByIndex;

            public Tables(IEnumerable<FloorDefinition> definitions)
            {
                All = new List<FloorDefinition>(4);
                ById = new Dictionary<string, FloorDefinition>(4, StringComparer.Ordinal);
                ByIndex = new Dictionary<int, FloorDefinition>(4);
                foreach (var def in definitions)
                {
                    if (def == null) continue;
                    if (ById.ContainsKey(def.Id)) throw new ArgumentException($"Duplicate floor id '{def.Id}'.");
                    if (ByIndex.ContainsKey(def.Index)) throw new ArgumentException($"Duplicate floor index {def.Index}.");
                    ById[def.Id] = def;
                    ByIndex[def.Index] = def;
                    All.Add(def);
                }
                All.Sort((a, b) => a.Index.CompareTo(b.Index));
            }
        }

        private static volatile Tables _tables = new Tables(Definitions());

        private static FloorDefinition[] Definitions() => new[]
        {
            new FloorDefinition(
                index: 1,
                id: Floor1Id,
                displayName: "Floor 1: The Upper Outpost",
                map: Floor1Layout.Definition,
                economy: EconomyTuning.Default,
                stallKey: Floor1Layout.Stall,
                frontierSectorId: Floor1Layout.DeepSeamSectorId,
                targetResidentCount: OutpostSession.DefaultCrawlerCount,
                minNewArrivals: 0,
                residentSkillBonus: 0,
                nextFloorId: Floor2Id,
                isFinalFloor: false,
                storyFollowerShare: DefaultStoryFollowerShare,
                headerStaples: new[] { ItemType.IronOre, ItemType.MedicinalHerb }),
            new FloorDefinition(
                index: 2,
                id: Floor2Id,
                displayName: "Floor 2: The Sunken Galleries",
                map: Floor2Layout.Definition,
                economy: EconomyTuning.Floor2,
                stallKey: Floor2Layout.Stall,
                frontierSectorId: Floor2Layout.ObsidianVeinSectorId,
                targetResidentCount: 16,
                minNewArrivals: 4,
                residentSkillBonus: 2,
                nextFloorId: null,
                isFinalFloor: true,
                storyFollowerShare: DefaultStoryFollowerShare,
                headerStaples: new[] { ItemType.DarkstoneOre, ItemType.PaleMoss })
        };

        public static IReadOnlyList<FloorDefinition> All => _tables.All;
        public static FloorDefinition First => _tables.All[0];

        public static bool TryGet(string id, out FloorDefinition floor)
        {
            floor = null;
            return !string.IsNullOrEmpty(id) && _tables.ById.TryGetValue(id, out floor);
        }

        public static bool TryGetByIndex(int index, out FloorDefinition floor) => _tables.ByIndex.TryGetValue(index, out floor);

        public static bool TryGetNext(string currentId, out FloorDefinition next)
        {
            next = null;
            if (!TryGet(currentId, out var current) || string.IsNullOrEmpty(current.NextFloorId)) return false;
            return TryGet(current.NextFloorId, out next);
        }

        /// <summary>Deterministic per-floor seed used for lair population, creatures, and piles (unsalted on Floor 1).</summary>
        public static ulong SeedForFloor(ulong baseSeed, int floorIndex)
            => floorIndex <= 1 ? baseSeed : baseSeed ^ ((ulong)floorIndex * 0x9E3779B97F4A7C15UL);

        /// <summary>Tests only: temporarily appends <paramref name="extra"/> floors until disposed (thread-safe volatile swap).</summary>
        internal static IDisposable ExtendForTest(params FloorDefinition[] extra)
        {
            var previous = _tables;
            var merged = new List<FloorDefinition>(previous.All);
            if (extra != null)
            {
                for (int i = 0; i < extra.Length; i++)
                {
                    if (extra[i] != null) merged.Add(extra[i]);
                }
            }
            _tables = new Tables(merged);
            return new Restore(previous);
        }

        private sealed class Restore : IDisposable
        {
            private readonly Tables _previous;
            public Restore(Tables previous) => _previous = previous;
            public void Dispose() => _tables = _previous;
        }
    }
}
