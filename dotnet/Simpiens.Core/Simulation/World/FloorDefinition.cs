using System;
using System.Collections.Generic;
using Simpiens.Simulation.Economy;

namespace Simpiens.Simulation.World
{
    /// <summary>
    /// Immutable definition of one megadungeon floor (Epic 12, D1.1, Q1).
    /// Adding Floor 3+ requires only a new layout, economy tuning, and a row in <see cref="FloorCatalog"/>.
    /// </summary>
    public sealed class FloorDefinition
    {
        public FloorDefinition(
            int index,
            string id,
            string displayName,
            MapDefinition map,
            EconomyTuning economy,
            string stallKey,
            byte frontierSectorId,
            int targetResidentCount = 12,
            int minNewArrivals = 4,
            int residentSkillBonus = 0,
            string nextFloorId = null,
            bool isFinalFloor = false,
            float storyFollowerShare = FloorCatalog.DefaultStoryFollowerShare,
            IReadOnlyList<ItemType> headerStaples = null)
        {
            if (index < 1) throw new System.ArgumentOutOfRangeException(nameof(index), "Floor index must be >= 1.");
            if (string.IsNullOrWhiteSpace(id)) throw new System.ArgumentException("Floor id is required.", nameof(id));
            if (map == null) throw new System.ArgumentNullException(nameof(map));

            Index = index;
            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName;
            Map = map;
            Economy = economy ?? EconomyTuning.Default;
            StallKey = stallKey;
            FrontierSectorId = frontierSectorId;
            TargetResidentCount = targetResidentCount < 0 ? 0 : targetResidentCount;
            MinNewArrivals = minNewArrivals < 0 ? 0 : minNewArrivals;
            ResidentSkillBonus = residentSkillBonus < 0 ? 0 : residentSkillBonus;
            NextFloorId = nextFloorId;
            IsFinalFloor = isFinalFloor;
            StoryFollowerShare = storyFollowerShare < 0f ? 0f : storyFollowerShare > 1f ? 1f : storyFollowerShare;
            HeaderStaples = headerStaples ?? Array.Empty<ItemType>();
        }

        /// <summary>1-based dungeon depth (1 = Upper Outpost, 2 = The Sunken Galleries, ...).</summary>
        public int Index { get; }

        /// <summary>Stable string identifier persisted in saves (e.g. <c>"floor-1"</c>).</summary>
        public string Id { get; }

        /// <summary>Player-facing floor title.</summary>
        public string DisplayName { get; }

        public MapDefinition Map { get; }
        public EconomyTuning Economy { get; }
        public string StallKey { get; }
        public byte FrontierSectorId { get; }

        /// <summary>Desired resident population after relocating to this floor.</summary>
        public int TargetResidentCount { get; }

        /// <summary>Minimum fresh floor-native arrivals spawned on descent even if many veterans descended.</summary>
        public int MinNewArrivals { get; }

        /// <summary>Bonus skill levels granted to newly arriving residents on deeper floors.</summary>
        public int ResidentSkillBonus { get; }

        /// <summary>Id of the next floor unlocked by breaching this floor's descent gate, or null.</summary>
        public string NextFloorId { get; }

        /// <summary>True when breaching this floor's gate completes the campaign run (Victory + continue playing).</summary>
        public bool IsFinalFloor { get; }

        /// <summary>Share (0..1) of remaining unaffiliated residents selected by the Story Director on descent (default 15%).</summary>
        public float StoryFollowerShare { get; }

        /// <summary>Staple resource items displayed in the 1280x720 header bar beside rations on this floor (Epic 12, D3.1).</summary>
        public IReadOnlyList<ItemType> HeaderStaples { get; }
    }
}
