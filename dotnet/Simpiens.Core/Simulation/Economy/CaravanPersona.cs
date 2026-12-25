using System;
using System.Collections.Generic;
using System.Text;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.People;

namespace Simpiens.Simulation.Economy
{
    /// <summary>
    /// Pure deterministic merchant identity for the trade caravan (Epic LIFE-3, L8.0 &amp; L8.3, Q7, A2).
    /// Derived solely from session seed on <see cref="SimRandomSalt.Caravan"/> — zero saved bytes, zero collisions.
    /// </summary>
    public readonly struct CaravanPersona
    {
        public static readonly EntityId SyntheticId = new EntityId(0x43415241u, 0x56414E00u, 0x4D455243u, 0x00000001u);

        private static readonly string[] FirstNames =
        {
            "Maren", "Torin", "Sera", "Doran", "Vesper", "Bramwell", "Nadia", "Corvin", "Liora", "Kestrel", "Oswin", "Tamsin"
        };

        private static readonly string[] Surnames =
        {
            "Quickstep", "Brasscoin", "Longroad", "Packhand", "Lantern", "Wayfarer", "Saltwind", "Copperkettle", "Milepost", "Ironcart"
        };

        private static readonly string[] ArrivingLines =
        {
            "Wheels creaking, packs full - let's see what the deep yielded.",
            "Quiet road down from the ridge today. Ready to trade.",
            "Fresh rations and dry salt on the cart; clear the counter.",
            "Heard good things about this outpost along the road."
        };

        private static readonly string[] TradingLines =
        {
            "Fair coin for clean salvage, and dry rations for the road ahead.",
            "Glowstone and iron move fast up top - pile it on the counter.",
            "Brought a few trinkets too, if anyone's got spare silver.",
            "Keep the stall solvent and I'll keep the axles turning."
        };

        private static readonly string[] LeavingLines =
        {
            "Load's strapped tight. Back before the lamps burn low twice.",
            "Safe delving till next round - watch the dark corridors.",
            "Good business today. See you on the next bell.",
            "Time to beat the mist back up the road."
        };

        public CaravanPersona(string name, string shortName, CrawlerLook look, uint banterSeed)
        {
            Name = name;
            ShortName = shortName;
            Look = look;
            _banterSeed = banterSeed;
        }

        private readonly uint _banterSeed;

        /// <summary>Full merchant name: "Maren Quickstep".</summary>
        public string Name { get; }

        /// <summary>Given name for compact chronicle lines: "Maren".</summary>
        public string ShortName { get; }

        /// <summary>Seeded procedural portrait look.</summary>
        public CrawlerLook Look { get; }

        public string Title => "Caravan Merchant";

        /// <summary>Deterministically constructs the session's caravan merchant persona.</summary>
        public static CaravanPersona For(ulong seed)
        {
            var rng = SimRandom.For(seed, SyntheticId, 0, SimRandomSalt.Caravan);
            int first = (int)(rng.NextULong() % (ulong)FirstNames.Length);
            int last = (int)(rng.NextULong() % (ulong)Surnames.Length);
            uint banterSeed = (uint)rng.NextULong();
            string shortName = FirstNames[first];
            string fullName = shortName + " " + Surnames[last];
            var look = CrawlerLook.Generate(seed ^ 0x4341524156414E21UL, SyntheticId);
            return new CaravanPersona(fullName, shortName, look, banterSeed);
        }

        /// <summary>Deterministic Latin-1 banter line for <paramref name="stage"/> and <paramref name="visitIndex"/>.</summary>
        public string Banter(CaravanStage stage, uint visitIndex)
        {
            var pool = stage switch
            {
                CaravanStage.Arriving => ArrivingLines,
                CaravanStage.Leaving => LeavingLines,
                _ => TradingLines,
            };
            int idx = (int)((_banterSeed ^ (visitIndex * 2654435761u)) % (uint)pool.Length);
            return pool[idx];
        }

        /// <summary>Formats brought goods and desired exports cleanly from <paramref name="tuning"/>.</summary>
        public static void SummarizeTrade(in SupplyTuning tuning, out string brings, out string buys)
        {
            var bringsSb = new StringBuilder(96);
            var buysSb = new StringBuilder(96);
            int bringsShown = 0, bringsTotal = 0;
            int buysShown = 0, buysTotal = 0;
            const int MaxShown = 5;
            var all = ItemCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var item = all[i];
                var terms = tuning.Terms(item.Id);
                if (terms.Role == CaravanRole.Supplies && terms.Limit > 0)
                {
                    bringsTotal++;
                    if (bringsShown < MaxShown)
                    {
                        if (bringsSb.Length > 0) bringsSb.Append(", ");
                        bringsSb.Append(item.DisplayName);
                        bringsShown++;
                    }
                }
                else if (terms.Role == CaravanRole.Exports && terms.Limit > 0)
                {
                    buysTotal++;
                    if (buysShown < MaxShown)
                    {
                        if (buysSb.Length > 0) buysSb.Append(", ");
                        buysSb.Append(item.DisplayName);
                        buysShown++;
                    }
                }
            }
            if (bringsTotal > bringsShown) bringsSb.Append($" (+{bringsTotal - bringsShown} more)");
            if (buysTotal > buysShown) buysSb.Append($" (+{buysTotal - buysShown} more)");
            brings = bringsSb.Length > 0 ? bringsSb.ToString() : "Rations, supplies";
            buys = buysSb.Length > 0 ? buysSb.ToString() : "Salvage";
        }
    }
}
