using System;
using Simpiens.Intervention;
using Simpiens.Simulation.Places;

namespace Simpiens.Hosting
{
    /// <summary>
    /// A scripted decorating player (Epic PLACES plan 4, D.1, D6): acts only through the typed commands the building window
    /// sends (<see cref="InfluenceEvent.CreatePlaceDecor"/> and <see cref="InfluenceEvent.CreateTakeOutDecor"/>), reading only what
    /// the map and the decor service show. One command a tick at most, keeping <see cref="DefaultReserve"/> in the stall's treasury.
    /// </summary>
    public sealed class DecorPlayer
    {
        public const string SourceId = "DecorPlayer";

        /// <summary>The treasury reserve it keeps besides each piece's price by default.</summary>
        public const uint DefaultReserve = 80;

        private readonly LocalSimulation _sim;
        private readonly IPlayerInterventionService _commands;
        private readonly string _buildingKey;
        private readonly uint _reserve;
        private readonly bool _strip;

        /// <summary>Buys the highest-beauty piece each empty slot of <paramref name="buildingKey"/> takes, keeping <paramref name="reserve"/> in the stall.</summary>
        public DecorPlayer(LocalSimulation sim, string buildingKey, uint reserve = DefaultReserve)
            : this(sim, buildingKey, reserve, strip: false)
        {
        }

        private DecorPlayer(LocalSimulation sim, string buildingKey, uint reserve, bool strip)
        {
            _sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _buildingKey = buildingKey ?? throw new ArgumentNullException(nameof(buildingKey));
            _reserve = reserve;
            _strip = strip;
            _commands = (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));
            sim.Host.TickCompleted += Act;
        }

        /// <summary>Takes every piece out of <paramref name="buildingKey"/>'s slots (the bare hall comparison run).</summary>
        public static DecorPlayer Strip(LocalSimulation sim, string buildingKey) => new DecorPlayer(sim, buildingKey, 0u, strip: true);

        /// <summary>Pieces bought, pieces taken out, when the first buy was queued (-1 until it has), and when the room first reached pleasant (-1 until it did).</summary>
        public int Bought { get; private set; }
        public int TakenOut { get; private set; }
        public long FirstBuyTick { get; private set; } = -1;
        public long PleasantTick { get; private set; } = -1;

        public void Stop() => _sim.Host.TickCompleted -= Act;

        private void Act(long tick)
        {
            var map = _sim.Host.Current?.Map;
            if (map == null || _commands == null) return;
            int building = -1;
            for (int i = 0; i < map.Buildings.Count; i++)
            {
                if (map.Buildings[i].Key == _buildingKey) { building = i; break; }
            }
            if (building < 0) return;

            var decor = _sim.Simulation.Decor;
            if (PleasantTick < 0 && decor.BeautyOf(building) >= PlaceRules.Pleasant) PleasantTick = tick;

            var slots = map.DecorSlots;
            if (_strip)
            {
                for (int s = 0; s < slots.Count; s++)
                {
                    if (slots[s].Building != building || decor.PieceIn(s) == DecorKind.None) continue;
                    _commands.QueueInfluence(InfluenceEvent.CreateTakeOutDecor(SourceId, (byte)s));
                    TakenOut++;
                    return;
                }
                return;
            }

            if (_sim.Simulation.ActiveStalls.Count == 0) return;
            uint treasury = _sim.Simulation.ActiveStalls[0].TreasuryGold;
            var tuning = _sim.Simulation.Economy.Decor;
            var rows = DecorTable.All;

            for (int s = 0; s < slots.Count; s++)
            {
                if (slots[s].Building != building || decor.PieceIn(s) != DecorKind.None) continue;

                DecorKindDefinition best = null;
                ushort bestPrice = 0;
                for (int r = 0; r < rows.Count; r++)
                {
                    var row = rows[r];
                    if (!slots[s].Takes(row.Kind)) continue;
                    ushort price = tuning.PriceOf(row.Kind);
                    if (price == 0) continue;
                    if (best == null
                        || row.Beauty > best.Beauty
                        || (row.Beauty == best.Beauty && (price < bestPrice || (price == bestPrice && row.Kind < best.Kind))))
                    {
                        best = row;
                        bestPrice = price;
                    }
                }
                if (best == null) continue;
                if (treasury < bestPrice + _reserve) continue;
                if (DecorRules.CheckPlace(map, decor.Pieces, s, best.Kind, bestPrice, hasStall: true, treasury) != DecorRules.Check.Ok) continue;

                _commands.QueueInfluence(InfluenceEvent.CreatePlaceDecor(SourceId, (byte)s, best.Kind));
                Bought++;
                if (FirstBuyTick < 0) FirstBuyTick = tick;
                return;
            }
        }
    }
}
