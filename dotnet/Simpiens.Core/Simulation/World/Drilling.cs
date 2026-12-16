using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;

namespace Simpiens.Simulation.World
{
    /// <summary>
    /// Who drills at which training dummy (Epic PLACES plan 4, Y.2, D8): one guild member a dummy at a time, as a seat holds
    /// one sitter (<see cref="Seating"/>) and a bunk one sleeper (<see cref="Lodging"/>). Main thread; not saved (crawlers decide
    /// afresh after a load).
    /// </summary>
    internal sealed class Drilling
    {
        private readonly Dictionary<int, EntityId> _claims = new Dictionary<int, EntityId>(8);
        private readonly List<int> _scratch = new List<int>(4);

        /// <summary>Claims station <paramref name="stationIndex"/> for <paramref name="agentId"/>: false when another holds it.</summary>
        public bool TryClaim(int stationIndex, EntityId agentId)
        {
            if (_claims.TryGetValue(stationIndex, out var holder) && holder != agentId) return false;
            _claims[stationIndex] = agentId;
            return true;
        }

        /// <summary>Releases station <paramref name="stationIndex"/> if <paramref name="agentId"/> holds it.</summary>
        public void Release(int stationIndex, EntityId agentId)
        {
            if (_claims.TryGetValue(stationIndex, out var holder) && holder == agentId) _claims.Remove(stationIndex);
        }

        /// <summary>Who holds station <paramref name="stationIndex"/>, if anyone.</summary>
        public bool TryGetHolder(int stationIndex, out EntityId holder) => _claims.TryGetValue(stationIndex, out holder);

        /// <summary>Bit mask of claimed stations (bit i = station i).</summary>
        public ulong OccupiedMask
        {
            get
            {
                ulong mask = 0;
                foreach (var kvp in _claims) if ((uint)kvp.Key < 64u) mask |= 1UL << kvp.Key;
                return mask;
            }
        }

        /// <summary>Releases every claim <paramref name="agentId"/> holds (a crawler leaving the outpost).</summary>
        public void ReleaseAllForAgent(EntityId agentId)
        {
            _scratch.Clear();
            foreach (var kvp in _claims) if (kvp.Value == agentId) _scratch.Add(kvp.Key);
            for (int i = 0; i < _scratch.Count; i++) _claims.Remove(_scratch[i]);
        }

        /// <summary>
        /// Drops every claim whose holder is no longer running a drill at that station, so a dummy never stays taken by someone
        /// whose drill ended, was cut short, or departed. Runs every tick before the snapshot.
        /// </summary>
        public void Validate(IReadOnlyDictionary<EntityId, ActiveIntentState> activeIntents)
        {
            if (_claims.Count == 0) return;
            _scratch.Clear();
            foreach (var kvp in _claims)
            {
                bool drilling = activeIntents != null && activeIntents.TryGetValue(kvp.Value, out var state)
                    && state.Intent is DrillIntent drill && drill.StationIndex == kvp.Key;
                if (!drilling) _scratch.Add(kvp.Key);
            }
            for (int i = 0; i < _scratch.Count; i++) _claims.Remove(_scratch[i]);
        }

        public void Reset() => _claims.Clear();
    }
}
