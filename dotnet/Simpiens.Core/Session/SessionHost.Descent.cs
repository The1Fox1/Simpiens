using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Core.Session.Layouts;
using Simpiens.Diagnostics;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Descent;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Core.Session
{
    public sealed partial class SessionHost
    {
        public const string LeftOnUpperFloorSinkName = "LeftOnUpperFloor";
        public const string DescentSalvageFaucetName = "DescentSalvage";
        public const string FloorArrivalsFaucetName = "FloorArrivals";

        private int _currentFloorIndex = 1;
        private string _currentFloorId = FloorCatalog.Floor1Id;
        private long _mapBaseEntityIdCounter;

        /// <summary>The simulation manager for internal core services (e.g., <see cref="DescentFollowerSelector"/>).</summary>
        internal ISimulationManager Simulation => _simulationManager;

        /// <summary>Active megadungeon floor index (1-based).</summary>
        public int CurrentFloorIndex => _currentFloorIndex;

        /// <summary>Active megadungeon floor id (<see cref="FloorCatalog"/>).</summary>
        public string CurrentFloorId => _currentFloorId;

        /// <summary>Monotonic id allocator counter recorded right before the active floor's static entities spawned.</summary>
        public long MapBaseEntityIdCounter => _mapBaseEntityIdCounter;

        /// <summary>The loaded floor's map (always prefers the live world map over the session's Floor 1 default).</summary>
        public MapDefinition ActiveMap => _world?.Map ?? _current?.Map;

        /// <summary>True when the active floor's gate is breached and a next floor exists in <see cref="FloorCatalog"/>.</summary>
        public bool CanDescend(out FloorDefinition nextFloor, out string refusal)
        {
            nextFloor = null;
            if (_simulationManager == null)
            {
                refusal = "No active simulation.";
                return false;
            }
            if ((_simulationManager.WorldFlags & WorldFlags.GateBreached) == 0)
            {
                refusal = "The descent gate is still sealed. Defeat its guardian first.";
                return false;
            }
            if (!FloorCatalog.TryGetNext(_currentFloorId, out nextFloor))
            {
                refusal = "There is no deeper floor beyond this gate.";
                return false;
            }
            if (_simulationManager.ActiveStalls == null || _simulationManager.ActiveStalls.Count == 0)
            {
                refusal = "There is no active trade stall to pack up.";
                return false;
            }
            refusal = null;
            return true;
        }

        /// <summary>Builds a deterministic preview of who descends, who stays, and what gold/stock transfers (Epic 12, D1.3).</summary>
        public bool TryBuildDescentPlan(out DescentPlan plan, out string refusal, float? storyShareOverride = null)
        {
            plan = null;
            if (!CanDescend(out var nextFloor, out refusal)) return false;
            plan = DescentFollowerSelector.BuildPlan(this, nextFloor, storyShareOverride);
            return true;
        }

        /// <summary>
        /// Resolves which map/floor a save belongs to (Epic 12, D1.2). Supports Floor 1 test map variants (when the
        /// session map fingerprint matches) as well as any floor registered in <see cref="FloorCatalog"/>.
        /// </summary>
        public static MapDefinition ResolveMapForSave(ISessionDefinition session, SessionSaveHeader header, out FloorDefinition floor, out string refusal)
        {
            floor = null;
            refusal = null;
            if (session == null || header == null)
            {
                refusal = "The save is incomplete or damaged.";
                return null;
            }

            if (string.Equals(session.Id, OutpostSession.SessionId, StringComparison.Ordinal) && header.FloorIndex > 0)
            {
                if (header.FloorIndex == 1 && header.MapFingerprint == SaveFingerprint.Of(session.Map))
                {
                    FloorCatalog.TryGetByIndex(1, out floor);
                    return session.Map;
                }
                if (!string.IsNullOrEmpty(header.FloorId) && FloorCatalog.TryGet(header.FloorId, out floor))
                {
                    if (floor.Index != header.FloorIndex)
                    {
                        refusal = $"The save's floor index ({header.FloorIndex}) does not match floor '{header.FloorId}' (index {floor.Index}).";
                        floor = null;
                        return null;
                    }
                    return floor.Map;
                }
                if (header.FloorIndex > 1)
                {
                    refusal = $"The save belongs to an unknown floor ('{header.FloorId}', index {header.FloorIndex}).";
                    return null;
                }
            }
            return session.Map;
        }

        /// <summary>
        /// Executes an atomic one-way relocation to the next floor in <see cref="FloorCatalog"/> (Epic 12, D1.4, Q2–Q4).
        /// Preserves calendar clock, treasury (+ bounty/salvage refunds), loan balance, stall stock, masterpieces,
        /// departed roll, chronicle, run stats, and all descending crawlers' skills/traits/life/bonds/inventories.
        /// Enforces strict double-entry ledger conservation via <see cref="LeftOnUpperFloorSinkName"/>,
        /// <see cref="DescentSalvageFaucetName"/>, and <see cref="FloorArrivalsFaucetName"/>.
        /// </summary>
        public bool TryDescendToNextFloor(out string refusal, float? storyShareOverride = null)
        {
            if (!CanDescend(out var nextFloor, out refusal)) return false;
            var sim = _simulationManager as SimulationManager;
            if (sim == null)
            {
                refusal = "Unsupported simulation host.";
                return false;
            }

            long currentTick = _clock != null ? _clock.CurrentTick : 0L;
            uint tick = (uint)currentTick;
            ulong seed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed;

            // 1. Refund open bounty escrows back into the stall treasury before computing the plan (circulation unchanged)
            sim.RefundAllOpenBounties();

            var plan = DescentFollowerSelector.BuildPlan(this, nextFloor, storyShareOverride);
            var descendingIds = new HashSet<EntityId>();
            for (int i = 0; i < plan.Descending.Count; i++) descendingIds.Add(plan.Descending[i].CrawlerId);

            // 2. Sink gold left behind on the upper floor (non-descending purses, ground piles, business tills)
            uint leftBehindGold = sim.EconomyLedger != null ? sim.EconomyLedger.TotalGroundGold : 0u;
            for (int i = 0; i < _crawlers.Count; i++)
            {
                var entry = _crawlers[i];
                if (entry.Runtime.IsDisposed || descendingIds.Contains(entry.State.AgentId)) continue;
                if (entry.State.Inventory != null && entry.State.Inventory.Gold > 0)
                    leftBehindGold += (uint)entry.State.Inventory.Gold;
            }
            if (sim.Businesses != null)
            {
                for (int b = 0; b < sim.Businesses.Count; b++)
                    leftBehindGold += sim.Businesses[b].Account.TreasuryGold;
            }
            if (leftBehindGold > 0) sim.EconomyLedger?.RecordSink(leftBehindGold, LeftOnUpperFloorSinkName);

            // 3. Faucet 50% salvage refund for player-built stations & player-placed decor
            uint salvageRefund = plan.SalvageRefundGold;
            if (salvageRefund > 0) sim.EconomyLedger?.RecordFaucet(salvageRefund, DescentSalvageFaucetName);

            // 4. Snapshot carried state before tearing down the upper floor
            var oldStall = sim.ActiveStalls[0];
            uint carriedTreasury = oldStall.TreasuryGold + salvageRefund;
            var ledgerSave = new LedgerSave();
            sim.EconomyLedger?.CaptureTo(ledgerSave);
            uint loanBalance = sim.CaravanLoanBalance;
            uint loanTakenCount = sim.CaravanLoanTakenCount;

            var guildSave = new GuildSave();
            sim.Guild.CaptureTo(guildSave);
            var masterpieces = sim.Workshops.Masterpieces.Capture();

            var departedSnapshot = _departed.ToArray();
            var chronicleSave = new ChronicleSave();
            sim.Chronicle?.CaptureTo(chronicleSave);
            var runStatsSave = sim.RunStats.Capture();

            var descendingSaves = new List<CrawlerSave>(descendingIds.Count);
            for (int i = 0; i < _crawlers.Count; i++)
            {
                var entry = _crawlers[i];
                if (entry.Runtime.IsDisposed || !descendingIds.Contains(entry.State.AgentId)) continue;
                var state = entry.State;
                var cs = new CrawlerSave
                {
                    Name = entry.Name,
                    Label = entry.Label,
                    GivenName = state.GivenName,
                    Record = state.CaptureRecord(),
                    Inventory = new InventorySave(),
                    Memory = new MemorySave()
                };
                state.Inventory?.CaptureTo(cs.Inventory);
                state.Memory?.CaptureTo(cs.Memory);
                // Clear upper-floor spatial memory; keep social affinities, gossip cooldowns, and personal event ledger
                cs.Memory.Sightings = Array.Empty<Simpiens.Cognition.Memory.SpatialMemoryRecord>();
                cs.Memory.SurveyNotes = Array.Empty<SurveyNoteRecord>();
                cs.Memory.Blacklist = Array.Empty<IdTickRecord>();
                cs.Memory.SectorVisits = new uint[64];
                descendingSaves.Add(cs);
            }

            long mapBaseCounter = _idAllocator != null ? _idAllocator.Counter : 0L;
            int fromFloorIndex = _currentFloorIndex;

            // 5. Tear down upper floor and build next floor (clock stays continuous, entity ids remain monotonic)
            var nextMap = BuildStaticWorld(Current, mapOverride: nextFloor.Map, baseEntityIdCounter: mapBaseCounter, resetClock: false);
            _currentFloorIndex = nextFloor.Index;
            _currentFloorId = nextFloor.Id;
            sim.FloorIndex = nextFloor.Index;
            sim.IsFinalFloor = nextFloor.IsFinalFloor;
            sim.SetEconomy(nextFloor.Economy);
            sim.ClearWorldFlagsForDescent();

            // 6. Restore carried simulation blocks & register Floor N's stall with carried goods/treasury
            var stallKey = !string.IsNullOrEmpty(nextFloor.StallKey) ? nextFloor.StallKey : Floor1Layout.Stall;
            if (!nextMap.TryGetPoi(stallKey, out var stallPoi))
                throw new KeyNotFoundException($"Map '{nextMap.Name}' has no stall POI '{stallKey}'.");

            var stallId = NextEntityId();
            _world.RegisterEntity(stallKey, stallId);
            var nextStall = new TradeStallData(stallId, stallPoi.Position, carriedTreasury, stallPoi.Radius, oldStall.InArrears);
            for (int g = 0; g < TradeStallData.GoodsCapacity; g++)
            {
                var good = oldStall.GoodAt(g);
                if (good.Item != ItemType.None) nextStall = nextStall.WithGood(good);
            }
            // Merge new floor's tradeable goods (0 opening stock — no items or gold fabricated)
            var floorGoods = new List<StallGood>(TradeStallData.GoodsCapacity);
            nextFloor.Economy.StallGoods(floorGoods);
            for (int g = 0; g < floorGoods.Count; g++)
            {
                var fg = floorGoods[g];
                if (fg.Item != ItemType.None && !nextStall.Trades(fg.Item))
                    nextStall = nextStall.WithGood(new StallGood(fg.Item, fg.Role, fg.Price, 0));
            }
            sim.RestoreMarketForDescent(nextStall, ledgerSave, loanBalance, loanTakenCount);
            sim.Workshops.Masterpieces.Restore(masterpieces);
            sim.RunStats.Restore(runStatsSave);
            sim.RunStats.RecordDescent(fromFloorIndex, nextFloor.Index, nextFloor.DisplayName, tick, salvageRefund);
            sim.RestoreChronicleForDescent(chronicleSave);

            for (int i = 0; i < departedSnapshot.Length; i++)
            {
                _departed.Add(departedSnapshot[i]);
                if (!string.IsNullOrEmpty(departedSnapshot[i].GivenName))
                    _identity?.RegisterCustomName(departedSnapshot[i].Id, departedSnapshot[i].GivenName);
            }

            // 7. Respawn descending crawlers at Floor N's spawn points, rested and knowing the new beds
            const float OverflowOffset = 1f;
            var spawns = CollectSpawnPoints(nextMap);
            for (int i = 0; i < descendingSaves.Count; i++)
            {
                var spawnPos = spawns[i % spawns.Count] + Vec2.Right * (OverflowOffset * (i / spawns.Count));
                var rec = descendingSaves[i].Record;
                rec.Position = spawnPos;
                rec.IsExhaustionCollapsed = false;
                rec.IsDowned = false;
                rec.DownedBy = default;
                rec.DownedDetail = 0;
                rec.BleedsOutAt = 0u;
                rec.DepartsAtTick = 0u;
                rec.ScoutReportBountyId = 0;
                rec.ScoutReportTick = 0u;
                rec.NavigationalStalls = 0;
                rec.Health = Vitality.MaxHealth;
                rec.Needs.Hunger = SimMath.Min(rec.Needs.Hunger, 35f);
                rec.Needs.Energy = SimMath.Max(rec.Needs.Energy, 70f);
                if (rec.Life.HasOpenPetition) rec.Life.ClearPetition();
                descendingSaves[i].Record = rec;
                SpawnRestoredCrawler(descendingSaves[i]);
                var restoredState = _crawlers[_crawlers.Count - 1].State;
                restoredState.HasLeft = false;
                KnowTheBeds(restoredState);
            }

            // 8. Re-establish guild group, contracts (fresh Floor N barracks bunks), and formed parties
            sim.Guild.RestoreForDescent(sim, guildSave, nextStall.Position);

            // 9. Spawn fresh tougher Floor N residents (unique names so they never collide with descending Floor-1 names)
            int descendingCount = descendingSaves.Count;
            int newArrivals = plan.NewArrivalsCount;
            uint arrivalsGold = 0u;
            for (int n = 0; n < newArrivals; n++)
            {
                int slot = descendingCount + n;
                var spawnPos = spawns[slot % spawns.Count] + Vec2.Right * (OverflowOffset * (slot / spawns.Count));
                var arrival = SpawnAgent(spawnPos, $"Floor{nextFloor.Index}_Resident{n}", seededPersonality: true, nameOverride: $"SwarmAgent_F{nextFloor.Index}_{n}");
                arrival.Hunger = OutpostSession.ArrivalHunger;
                ApplyResidentSkillBonus(arrival, nextFloor.ResidentSkillBonus);
                if (arrival.Inventory != null && arrival.Inventory.Gold > 0)
                    arrivalsGold += (uint)arrival.Inventory.Gold;
            }
            if (arrivalsGold > 0) sim.EconomyLedger?.RecordFaucet(arrivalsGold, FloorArrivalsFaucetName);

            // 10. Populate Floor N lairs on a floor-salted seed, open Floor N businesses, reconcile new arrivals' aspirations
            ulong floorSeed = FloorCatalog.SeedForFloor(seed, nextFloor.Index);
            sim.PopulateLairs(floorSeed);
            sim.Seed = seed; // restore session seed for techniques/masterpieces
            sim.OpenBusinesses();
            for (int i = descendingCount; i < _crawlers.Count; i++)
            {
                AspirationRules.ReconcileSpawnAspiration(sim, _crawlers[i].State, seed);
            }

            // 11. Schedule Floor N's drifter relative to the continuing calendar
            ScheduleNextDrifterFrom(nextMap, currentTick);
            sim.Chronicle?.RecordEvent(new ChronicleEvent(
                ChronicleEventType.OutpostDescended,
                WorldRegistry.PlayerEntityId,
                default,
                0,
                tick,
                ChronicleIntensity.Crisis,
                nextFloor.Index));

            SimLog.Bootstrap.ZLogInformation(
                $"Descended from Floor {fromFloorIndex} to '{nextFloor.Id}' at t{tick}: {descendingCount} veterans, {newArrivals} arrivals, treasury {carriedTreasury}g (salvage +{salvageRefund}g, leftBehind -{leftBehindGold}g)");
            SessionChanged?.Invoke(Current);
            refusal = null;
            return true;
        }

        private static List<Vec2> CollectSpawnPoints(MapDefinition map)
        {
            var spawns = new List<Vec2>(8);
            for (int i = 0; i < map.Pois.Count; i++)
            {
                if (map.Pois[i].Kind == PoiKind.SpawnPoint) spawns.Add(map.Pois[i].Position);
            }
            if (spawns.Count == 0) spawns.Add(Vec2.Zero);
            return spawns;
        }

        private static void ApplyResidentSkillBonus(AgentState state, int bonus)
        {
            if (state == null || bonus <= 0) return;
            var skills = state.Skills;
            SkillRules.BoostPrimarySkill(ref skills, bonus);
            state.Skills = skills;
            var traits = state.Traits;
            CallingRules.Rejudge(state.Skills, ref traits, out _);
            state.Traits = traits;
        }

        private void ScheduleNextDrifterFrom(MapDefinition map, long currentTick)
        {
            var tuning = Drifters;
            if (!tuning.IsEnabled || !HasSpawnPoint(map))
            {
                _nextDrifterTick = -1;
                return;
            }
            long delay = tuning.FirstArrivalTick + Jitter(tuning, _driftersArrived);
            _nextDrifterTick = currentTick + (delay < 1 ? 1 : delay);
        }
    }
}
