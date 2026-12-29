using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Evaluators;
using Simpiens.Cognition.Inventory;
using Simpiens.Cognition.Pathfinding;
using Simpiens.Cognition.Planning;
using Simpiens.Diagnostics;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.People;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using ZLogger;

namespace Simpiens.Core.Session
{
    /// <summary>
    /// A running session, engine-free (Epic CORE C5): builds the world from the session's map (partition, walls, sectors,
    /// resource nodes, bunks, hearths), hands the rest (agents, relationships, groups, stalls, seeded bounties) to the
    /// session definition, ticks every crawler after each simulation tick, and captures and restores the whole session.
    /// Every respawn starts from tick 0 with a reset id allocator, so the same seed gives the same world. Views follow
    /// its events (the client captures its frames on <see cref="TickCompleted"/>); a headless host uses it as it is. Main thread.
    /// </summary>
    public sealed partial class SessionHost : ISessionSwitcher, ISessionPersistence, IDisposable, IDepartedRoll
    {
        // Body radii and speed the simulation gives each kind of entity (they were the views' collider radii)
        public const float CrawlerRadius = 0.35f;
        public const float CrawlerSpeed = 2f;
        public const float ResourceRadius = 0.4f;
        public const float HearthRadius = 0.35f;
        public const float BunkRadius = 0.5f;

        private readonly ISpatialPartition _spatialPartition;
        private readonly IWorldRegistry _registry;
        private readonly ISimulationManager _simulationManager;
        private readonly ISimulationClock _clock;
        private readonly IGoapPlanner _planner;
        private readonly IEntityIdAllocator _idAllocator;
        private readonly SimulationSettings _settings;
        private readonly IWorldMap _worldMap;
        private readonly IAgentIdentityService _identity;

        private readonly ActionGraph _actionGraph;
        private readonly List<GoapGoal> _goals;
        private readonly ICognitiveEvaluator _evaluator;
        private readonly IAgentCognitionService _cognitionService;
        private readonly ICognitiveEvaluator _mentalBreakEvaluator;
        private readonly ICognitiveEvaluator _altruismEvaluator;

        private readonly record struct CrawlerEntry(AgentRuntime Runtime, AgentState State, string Name, string Label);
        private readonly List<CrawlerEntry> _crawlers = new List<CrawlerEntry>(1000);

        /// <summary>
        /// The residents' beds of the loaded map, as every crawler knows them on arrival (Epic PLACES plan 2, M.3, D15): a crawler plans
        /// its sleep only to a bunk it remembers, and once the bunkhouse stood beside the square, not on the way from the gate, nobody
        /// passed its bunks to see them. Its kept bunk a member knows from its contract.
        /// </summary>
        private readonly List<(EntityId Id, Vec2 Position)> _residentsBeds = new List<(EntityId, Vec2)>(16);
        private readonly List<Simpiens.Cognition.Memory.SpatialMemoryRecord> _bedsKnown = new List<Simpiens.Cognition.Memory.SpatialMemoryRecord>(16);

        private readonly List<ISessionDefinition> _sessions = new List<ISessionDefinition>(2);
        private readonly ISessionDefinition _defaultSession;
        private ISessionDefinition _current;
        private LoadedWorld _world;

        public SessionHost(
            ISpatialPartition spatialPartition,
            IAsyncPathfinder pathfinder,
            IWorldRegistry registry,
            ISimulationManager simulationManager,
            ISimulationClock clock,
            IGoapPlanner planner,
            SimulationSettings settings,
            IEntityIdAllocator idAllocator,
            IWorldMap worldMap,
            IReadOnlyList<ISessionDefinition> sessions,
            IAgentIdentityService identity = null)
        {
            _identity = identity;
            _idAllocator = idAllocator;
            _worldMap = worldMap ?? new WorldMap(spatialPartition, null);
            _settings = settings;
            _spatialPartition = spatialPartition;
            _registry = registry;
            _simulationManager = simulationManager;
            _clock = clock;
            _planner = planner;

            if (sessions != null)
            {
                for (int i = 0; i < sessions.Count; i++)
                {
                    if (sessions[i] != null) _sessions.Add(sessions[i]);
                }
            }
            if (_sessions.Count == 0) _sessions.Add(new OutpostSession());

            // The live game always boots the outpost; test sessions are only ever selected explicitly
            _defaultSession = Find(OutpostSession.SessionId) ?? _sessions[0];

            // Crawlers tick after the simulation's own tick: SimulationManager subscribed first (this host depends on it)
            if (_clock != null)
            {
                _clock.OnSimulationTick += TickCrawlers;
            }

            _evaluator = new SurvivalUtilityEvaluator(pathfinder);
            _cognitionService = new AgentCognitionService(null, new AmbientWanderEvaluator(pathfinder, settings));
            _mentalBreakEvaluator = new MentalBreakEvaluator(pathfinder, settings);
            _altruismEvaluator = new AltruismEvaluator(pathfinder);

            // Production GOAP domain (Cognition/Planning/Domain)
            _actionGraph = Simpiens.Cognition.Planning.Domain.OutpostGoapDomain.BuildActionGraph(pathfinder);
            _goals = Simpiens.Cognition.Planning.Domain.OutpostGoapDomain.BuildGoals();

            Crawlers = new CrawlerRuntimeView(_crawlers);
            CrawlerStates = new CrawlerStateView(_crawlers);
            CrawlerNames = new CrawlerNameView(_crawlers);
        }

        /// <summary>The world is about to be torn down (a respawn or a load): views destroy what they drew.</summary>
        public event Action WorldTearingDown;

        /// <summary>A map was loaded (partition, walls and sectors are ready): views draw it.</summary>
        public event Action<MapDefinition> MapLoaded;

        /// <summary>A map entity was spawned (a resource node, a bunk, a hearth), before it is registered.</summary>
        public event Action<WorldEntity> PropSpawned;

        /// <summary>A crawler was spawned or loaded: its tick, its entity and its name.</summary>
        public event Action<AgentRuntime, WorldEntity, string> CrawlerSpawned;

        public event Action<ISessionDefinition> SessionChanged;

        /// <summary>
        /// A tick has finished: the simulation's own, then every crawler's. Nothing changes the world again until the
        /// next tick, so views capture what they draw here (Epic CLIENT, review A3); a server would send its state here.
        /// </summary>
        public event Action<long> TickCompleted;

        /// <summary>Written into saves (the Unity host sets the player build's version).</summary>
        public string BuildVersion { get; set; } = "headless";

        /// <summary>Player-facing outpost name kept in saves (Epic SHELL, SHL-1, D4/D5).</summary>
        public const string DefaultOutpostName = "Outpost";
        public string OutpostName { get; set; } = DefaultOutpostName;

        /// <summary>The map loaded by the last respawn, with its spawned entity ids.</summary>
        public LoadedWorld World => _world;

        public ISectorRegistry Sectors => _worldMap?.Sectors;

        /// <summary>Every crawler of the session, in spawn order.</summary>
        public IReadOnlyList<AgentRuntime> Crawlers { get; }

        /// <summary>Every crawler's state, in spawn order.</summary>
        public IReadOnlyList<AgentState> CrawlerStates { get; }

        /// <summary>Every crawler's name ("SwarmAgent_3"), in spawn order.</summary>
        public IReadOnlyList<string> CrawlerNames { get; }

        public IReadOnlyList<ISessionDefinition> Sessions => _sessions;
        public ISessionDefinition Default => _defaultSession;
        public ISessionDefinition Current => _current ?? _defaultSession;

        internal EntityId NextEntityId() => _idAllocator != null ? _idAllocator.Next() : EntityId.Generate();

        /// <summary>The registered session with <paramref name="sessionId"/>, or null.</summary>
        public ISessionDefinition Find(string sessionId)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (_sessions[i].Id == sessionId) return _sessions[i];
            }
            return null;
        }

        public void SwitchTo(ISessionDefinition session)
        {
            Respawn(session);
        }

        /// <summary>Respawns the current session (the default session before the first respawn).</summary>
        public void Respawn()
        {
            Respawn(Current);
        }

        public void Respawn(ISessionDefinition session)
        {
            session ??= _defaultSession;
            var map = BuildStaticWorld(session);

            // 3. Session content: the economy first (stall terms, starting gold), then agents, relationships, groups,
            // stalls, staged bounties
            if (_simulationManager != null)
            {
                _simulationManager.FloorIndex = 1;
                _simulationManager.IsFinalFloor = FloorCatalog.TryGetByIndex(1, out var f1) && f1.IsFinalFloor;
                _simulationManager.SetEconomy(session.Economy);
            }
            var builder = new SessionBuilder(this, map, _world, _simulationManager, _settings);
            session.Populate(builder);

            // 4. Ledger baseline: all gold present at session start enters through one named faucet, so the
            // conservation invariant (circulating == faucets - sinks) holds from tick 0. Seeded bounties escrow
            // afterwards, moving gold the baseline already counted.
            uint seededGold = 0;
            if (_simulationManager != null)
            {
                seededGold = builder.SeededStallGold;
                for (int i = 0; i < _crawlers.Count; i++)
                {
                    var inv = _crawlers[i].State.Inventory;
                    if (inv != null) seededGold += (uint)inv.Gold;
                }
                _simulationManager.EconomyLedger?.RecordFaucet(seededGold, "InitialSeed");

                var bounties = builder.SeedBounties;
                for (int b = 0; b < bounties.Count; b++)
                {
                    _simulationManager.RegisterBounty(bounties[b]);
                }
            }

            // 5. The lairs (Epic 10 Part 3, K2.1): their packs from the seed, with ids of their own sequence
            _simulationManager?.PopulateLairs(_settings != null ? _settings.Seed : SimulationSettings.DefaultSeed);

            // 6. The businesses (Epic PLACES plan 3, B.2): each draws its owner among the residents, who keeps its bar from tonight
            _simulationManager?.OpenBusinesses();

            // Re-draw spawn aspiration for any resident who starts as a business owner (artisan) so they never instantly fulfil BecomeAnArtisan
            if (_simulationManager is Simpiens.Simulation.SimulationManager simMgr)
            {
                ulong sessionSeed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed;
                for (int i = 0; i < _crawlers.Count; i++)
                {
                    Simpiens.Simulation.Life.AspirationRules.ReconcileSpawnAspiration(simMgr, _crawlers[i].State, sessionSeed);
                }
            }

            ScheduleFirstDrifter(map);
            SimLog.Bootstrap.ZLogInformation($"Session '{session.Id}' spawned: {_crawlers.Count} agents, map '{map.Name}', {builder.StallCount} stall(s), seeded gold {seededGold}g, {builder.SeedBounties.Count} seeded bounties");
            SessionChanged?.Invoke(session);
        }

        /// <summary>
        /// The first half of every respawn and load: tears the old world down, resets the registries, the id allocator,
        /// the simulation and the clock, loads the map and spawns its resource nodes, bunks and hearths in definition
        /// order, so they get the same ids every time (same seed + same spawn order).
        /// </summary>
        private MapDefinition BuildStaticWorld(ISessionDefinition session, MapDefinition mapOverride = null, long baseEntityIdCounter = 0, bool resetClock = true)
        {
            _current = session;
            _currentFloorIndex = 1;
            _currentFloorId = FloorCatalog.Floor1Id;
            _mapBaseEntityIdCounter = baseEntityIdCounter < 0 ? 0 : baseEntityIdCounter;

            WorldTearingDown?.Invoke();
            for (int i = 0; i < _crawlers.Count; i++) _crawlers[i].Runtime.Dispose();

            _crawlers.Clear();
            _departed.Clear();
            _newcomersDue.Clear(); // K5.6
            _newcomersArrived = 0;
            _identity?.ClearCustomNames(); // ids repeat per seed: a name belongs to this session's crawlers only
            _creatureNames.Clear();
            _registry?.Clear();
            if (_mapBaseEntityIdCounter == 0) _idAllocator?.Reset(); // same seed + same spawn order => same entity ids on every respawn
            else _idAllocator?.ResumeAt(_mapBaseEntityIdCounter); // monotonic entity ids across deeper floors (Epic 12, D1.2)
            SimLog.ClearAgentNames();
            _simulationManager?.ResetState();

            if (resetClock)
            {
                // A session starts at tick 0 with no history: seeded expiries (bounties, directives) are session-relative,
                // seeded randomness (keyed on the tick) does not depend on uptime, and chronicle events never point at
                // ids the reset allocator hands out again
                _clock?.Reset();
                SimLog.CurrentTick = 0;
                _simulationManager?.Chronicle?.Clear();
            }

            // 1. Static geography: partition, walls, sectors
            var map = mapOverride ?? session.Map;
            _residentsBeds.Clear();
            _world = _worldMap.Load(map);
            MapLoaded?.Invoke(map);

            // 2. Resource nodes and hearths from the map definition (keys resolve to ids for the session scripts)
            for (int n = 0; n < map.ResourceNodes.Count; n++)
            {
                var node = map.ResourceNodes[n];
                var nodeId = SpawnResourceNode(node.Position, node.Yield, node.Item, node.RegrowTicks);
                _world.RegisterEntity(node.Key, nodeId);
            }
            for (int p = 0; p < map.Pois.Count; p++)
            {
                var poi = map.Pois[p];
                if (poi.Kind == PoiKind.Bunk || poi.Kind == PoiKind.GuildBunk)
                {
                    var bunk = SpawnBunk(poi.Position, poi.Kind == PoiKind.GuildBunk);
                    _world.RegisterEntity(poi.Key, bunk);
                    if (poi.Kind == PoiKind.Bunk) _residentsBeds.Add((bunk, poi.Position));
                    continue;
                }
                if (poi.Kind != PoiKind.Hearth) continue;
                _world.RegisterEntity(poi.Key, SpawnHearth(poi.Position, poi.Radius));
            }
            // 3. The furniture's beds (Epic PLACES plan 1, F.2, D13): after the POIs, so a map whose bunks moved from POIs to furniture
            // spawns them in the same order and its entities keep their ids
            for (int b = map.FirstFurnitureBed; b < map.Beds.Count; b++)
            {
                var bed = map.Beds[b];
                var bunk = SpawnBunk(bed.Position, bed.Guild);
                _world.RegisterEntity(bed.Key, bunk);
                if (!bed.Guild) _residentsBeds.Add((bunk, bed.Position));
            }
            ulong merchantSeed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed;
            _identity?.RegisterCustomName(Simpiens.Simulation.Economy.CaravanPersona.SyntheticId,
                Simpiens.Simulation.Economy.CaravanPersona.For(merchantSeed).Name);
            return map;
        }

        /// <summary>
        /// Loads a captured session (Milestone 1 save/load). Rebuilds the map exactly as a respawn does, so its entities
        /// get the same ids; then, in place of the session's Populate, puts back every crawler and the simulation's state,
        /// and resumes the clock and the id sequence at the saved tick. Crawlers decide afresh on the next tick (D3).
        /// A save made with another format, for another session or seed, or on another map is refused with a reason,
        /// and nothing changes (D4). Main thread, between ticks.
        /// </summary>
        public bool TryRestore(SessionSave save, out string refusal)
        {
            refusal = CheckRestorable(save, out var session);
            if (refusal != null)
            {
                SimLog.Bootstrap.ZLogWarning($"Load refused: {refusal}");
                return false;
            }

            var header = save.Header;
            var targetMap = ResolveMapForSave(session, header, out var floor, out string mapRefusal);
            if (mapRefusal != null)
            {
                refusal = mapRefusal;
                SimLog.Bootstrap.ZLogWarning($"Load refused: {refusal}");
                return false;
            }

            BuildStaticWorld(session, mapOverride: targetMap, baseEntityIdCounter: header.MapBaseEntityIdCounter, resetClock: true);
            _currentFloorIndex = header.FloorIndex > 0 ? header.FloorIndex : 1;
            _currentFloorId = string.IsNullOrEmpty(header.FloorId) ? FloorCatalog.Floor1Id : header.FloorId;
            if (_simulationManager != null)
            {
                _simulationManager.FloorIndex = _currentFloorIndex;
                _simulationManager.IsFinalFloor = floor != null && floor.IsFinalFloor;
                _simulationManager.SetEconomy(floor != null && floor.Index > 1 ? floor.Economy : session.Economy);
            }

            for (int i = 0; i < save.Crawlers.Length; i++) SpawnRestoredCrawler(save.Crawlers[i]);
            _simulationManager?.RestoreFrom(save); // the creatures with it (Epic 10 Part 3, K2.4)
            RestoreDriftersFrom(save, targetMap);

            var world = save.World;
            if (world.EntityKeys != null && world.EntityIds != null)
            {
                for (int i = 0; i < world.EntityKeys.Length && i < world.EntityIds.Length; i++) _world.RegisterEntity(world.EntityKeys[i], world.EntityIds[i]);
            }

            OutpostName = string.IsNullOrWhiteSpace(header.OutpostName) ? DefaultOutpostName : header.OutpostName;
            _clock?.ResumeAt(header.Tick);
            SimLog.CurrentTick = header.Tick;
            _idAllocator?.ResumeAt(header.EntityIdCounter);

            NameCreatures(); // after the departed, whose names a named creature may carry
            SimLog.Bootstrap.ZLogInformation($"Session '{session.Id}' (floor {_currentFloorIndex}) loaded at t{header.Tick}: {_crawlers.Count} agents, map '{targetMap.Name}', saved by build {header.BuildVersion}");
            SessionChanged?.Invoke(session);
            return true;
        }

        // The rank each named creature's name was registered at (Epic 11, S7.1)
        private readonly Dictionary<EntityId, byte> _creatureNames = new Dictionary<EntityId, byte>();

        /// <summary>
        /// A named creature's name (Epic 11, S7.1, D31): "{its victim}'s {title}", registered with the identity service as a
        /// crawler's given name is, so the chronicle and the dashboard name it. Again when its rank rises, and after a load. The
        /// victim's name is the identity service's: the living crawler's, or the departed list's after its death. Allocates only
        /// when a name changes.
        /// </summary>
        private void NameCreatures()
        {
            if (_identity == null || _simulationManager == null) return;
            var creatures = _simulationManager.Creatures.Creatures;
            for (int i = 0; i < creatures.Count; i++)
            {
                var creature = creatures[i];
                if (!creature.IsNamed || (_creatureNames.TryGetValue(creature.Id, out byte rank) && rank == creature.Rank)) continue;
                _creatureNames[creature.Id] = creature.Rank;
                _identity.RegisterCustomName(creature.Id, Simpiens.Simulation.Creatures.CreatureTitleTable.NameOf(_identity.GetFriendlyName(creature.Victim), creature.Rank));
            }
        }

        /// <summary>Why a save can't be loaded into this game (player-facing text), or null when it can.</summary>
        public string CheckRestorable(SessionSave save, out ISessionDefinition session)
        {
            session = null;
            var header = save?.Header;
            if (header == null || save.Crawlers == null || Array.IndexOf(save.Crawlers, null) >= 0 || save.Economy == null || save.World == null || save.Groups == null || save.Chronicle == null)
            {
                return "The save is incomplete or damaged.";
            }
            if (header.FormatVersion != SessionSaveHeader.CurrentFormatVersion)
            {
                return $"The save was made by another version of the game (save format {header.FormatVersion}; this game reads format {SessionSaveHeader.CurrentFormatVersion}).";
            }
            session = Find(header.SessionId);
            if (session == null)
            {
                return $"The save is of a session this game doesn't have ('{header.SessionId}').";
            }
            ulong seed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed;
            if (header.Seed != seed)
            {
                session = null;
                return $"The save was made with world seed {header.Seed}; this game runs seed {seed}.";
            }
            var targetMap = ResolveMapForSave(session, header, out _, out string mapRefusal);
            if (mapRefusal != null)
            {
                session = null;
                return mapRefusal;
            }
            if (header.MapFingerprint != SaveFingerprint.Of(targetMap))
            {
                session = null;
                return $"The save was made on a different version of the map '{targetMap.Name}'.";
            }
            string unknownItem = SaveItems.FirstUnknown(save);
            if (unknownItem != null)
            {
                session = null;
                return $"The save holds an item this game doesn't have ({unknownItem}).";
            }
            string misworn = SaveItems.FirstMisworn(save);
            if (misworn != null)
            {
                session = null;
                return $"The save holds equipment this game can't wear ({misworn}).";
            }
            string masterpieces = SaveItems.FirstUnknownMasterpiece(save);
            if (masterpieces != null)
            {
                session = null;
                return $"The save's masterpieces don't fit this game ({masterpieces}).";
            }
            string piles = Simpiens.Simulation.Loot.PileService.Check(save.World.Piles);
            if (piles != null)
            {
                session = null;
                return $"The save's piles don't fit this game ({piles}).";
            }
            string decor = Simpiens.Simulation.Places.DecorService.Check(save.Decor, targetMap);
            if (decor != null)
            {
                session = null;
                return $"The save's decor doesn't fit this game ({decor}).";
            }
            string creatures = Simpiens.Simulation.Creatures.CreatureService.Check(save.World.Creatures, targetMap);
            if (creatures != null)
            {
                session = null;
                return $"The save's creatures don't fit this game ({creatures}).";
            }
            return null;
        }

        private void SpawnRestoredCrawler(CrawlerSave saved)
        {
            var record = saved.Record;
            string name = string.IsNullOrEmpty(saved.Name) ? $"SwarmAgent_{_crawlers.Count}" : saved.Name;
            var state = SpawnCrawler(record.Position, record.Id, name, saved.Label ?? name).State;
            state.RestoreRecord(record);
            state.GivenName = saved.GivenName;
            if (!string.IsNullOrEmpty(state.GivenName)) _identity?.RegisterCustomName(state.AgentId, state.GivenName);

            if (saved.Inventory?.Slots != null)
            {
                if (state.Inventory == null || state.Inventory.Capacity != saved.Inventory.Slots.Length)
                {
                    state.Inventory = new AgentInventory(saved.Inventory.Slots.Length, startingGold: 0);
                }
                state.Inventory.RestoreFrom(saved.Inventory);
            }
            if (saved.Memory != null) state.Memory?.RestoreFrom(saved.Memory);
        }

        /// <summary>Spawns one crawler (called by <see cref="SessionBuilder.SpawnAgent"/>).</summary>
        internal AgentState SpawnAgent(Vec2 position, string label, bool seededPersonality, string nameOverride = null)
        {
            string name = string.IsNullOrEmpty(nameOverride) ? $"SwarmAgent_{_crawlers.Count}" : nameOverride;
            var state = SpawnCrawler(position, NextEntityId(), name, label).State;

            if (state.Inventory != null && _simulationManager != null)
            {
                state.Inventory.Gold = _simulationManager.Economy.StartingGold; // before the ledger's InitialSeed baseline
            }

            if (seededPersonality)
            {
                ulong seed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed;
                state.Personality = Simpiens.Cognition.Contracts.AgentPersonality.Generate(seed, state.AgentId);
                SimLog.Cognition.ZLogInformation($"{SimLog.Agent(state.AgentId)} personality: {state.Personality.ToString()}");
            }
            GiveIdentity(state);
            return state;
        }

        /// <summary>
        /// A spawned or arriving crawler's look and given name (Epic UI-Beta B1), each on its own random salt, so no
        /// decision, path or price changes. The name fits the body frame and is not one anyone this session has seen holds
        /// (plan D5); the identity service shows it.
        /// </summary>
        private void GiveIdentity(AgentState state, bool isDrifter = false, uint tick = 0u)
        {
            ulong seed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed;
            state.Look = CrawlerLook.Generate(seed, state.AgentId);
            // Its starting skills (Epic 10 Part 3, K9.1, Q19), on their own salt too, leaned by its personality
            state.Skills = Simpiens.Simulation.Skills.SkillSet.Generate(seed, state.AgentId, state.Personality);
            // Its passions (Epic 11, S1.1, D3), on their own salt after the skills', so no earlier draw moves
            state.Traits = Simpiens.Simulation.Skills.PassionTable.Draw(seed, state.AgentId, state.Personality, state.Skills, state.Traits);
            // Its techniques at the bands its talents start in (Epic 11, S4.2, D15), by its nature, on their own salt
            state.Traits = Simpiens.Simulation.Skills.TechniqueRules.PickAtSpawn(seed, state.AgentId, state.Personality, state.Skills, state.Traits);
            // Its curiosity (Epic LIFE-1 plan 2, L2.7, Q8): a sixth trait in its life record, on its own salt after every earlier
            // draw, so none moves; most are moderate (the mean of two draws)
            var curious = SimRandom.For(seed, state.AgentId, 0, SimRandomSalt.Curiosity);
            var life = state.Life;
            life.SetCuriosity((curious.Range(-1f, 1f) + curious.Range(-1f, 1f)) * 0.5f);
            // Its chronotype (Epic LIFE-1 plan 3, R.1, D28): a lark, the average or an owl, on its own salt after every earlier draw
            life.SetChronotype(Simpiens.Simulation.Life.Routine.Draw(seed, state.AgentId));
            // Its personal tastes (Epic LIFE-2, L5.2, Q4): favourite and disliked tag, deterministic on SimRandomSalt.Taste
            Simpiens.Simulation.Life.TasteRules.Draw(seed, state.AgentId, state.Personality, life.Curiosity, out var tasteLike, out var tasteDislike);
            life.SetTastes(tasteLike, tasteDislike);
            // Its initial aspiration (Epic LIFE-3, L7.1, Q2): residents and newcomers only; drifters stay AspirationKind.None
            if (!isDrifter)
            {
                var aspiration = Simpiens.Simulation.Life.AspirationRules.Draw(seed, state.AgentId, state.Personality, state.Traits, state.Skills, tick);
                life.SetAspiration(aspiration, tick);
            }
            state.Life = life;
            // Its calling, from its best skill and the technique it took there (Epic 11, S5.3, D21); not told
            var traits = state.Traits;
            Simpiens.Simulation.Skills.CallingRules.Rejudge(state.Skills, ref traits, out _);
            state.Traits = traits;

            var living = new HashSet<string>(_crawlers.Count);
            for (int i = 0; i < _crawlers.Count; i++)
            {
                var st = _crawlers[i].State;
                if (st != state && st.GivenName != null) living.Add(st.GivenName);
            }
            var seen = new HashSet<string>(living);
            for (int i = 0; i < _departed.Count; i++)
            {
                if (_departed[i].GivenName != null) seen.Add(_departed[i].GivenName);
            }
            state.GivenName = GivenNames.Draw(seed, state.AgentId, state.Look.Frame, seen, living);
            _identity?.RegisterCustomName(state.AgentId, state.GivenName);
            SimLog.Cognition.ZLogInformation($"{SimLog.Agent(state.AgentId)} is {state.GivenName}: {state.Look.ToString()}; skills: {state.Skills.ToString()}");
        }

        /// <summary>A crawler with a given id and names: its state, its entity in the world and its tick.</summary>
        private AgentRuntime SpawnCrawler(Vec2 position, EntityId id, string name, string label)
        {
            var state = new AgentState(id);
            KnowTheBeds(state);
            var entity = new WorldEntity(id, EntityType.Pawn, position, CrawlerRadius, baseSpeed: CrawlerSpeed, agent: state, name: name);
            _registry?.Register(entity);
            SimLog.RegisterAgentName(id, label);
            var runtime = new AgentRuntime(state, _spatialPartition, new[] { _mentalBreakEvaluator, _altruismEvaluator, _evaluator }, _simulationManager, _clock, _planner, _actionGraph, _goals, _cognitionService);

            _crawlers.Add(new CrawlerEntry(runtime, state, name, label));
            CrawlerSpawned?.Invoke(runtime, entity, name);
            return runtime;
        }

        // A crawler arrives knowing where the residents' beds are, seen now (D15); a load then puts back what it remembered
        private void KnowTheBeds(AgentState state)
        {
            if (state.Memory == null || _residentsBeds.Count == 0) return;
            uint now = _clock != null ? (uint)_clock.CurrentTick : 0u;
            _bedsKnown.Clear();
            for (int i = 0; i < _residentsBeds.Count; i++)
                _bedsKnown.Add(new Simpiens.Cognition.Memory.SpatialMemoryRecord(_residentsBeds[i].Id, EntityType.Bunk, GridPoint.RoundToInt(_residentsBeds[i].Position), now));
            state.Memory.ReceiveSurvey(_bedsKnown);
        }

        /// <summary>
        /// The whole session at the current tick, as plain data (Milestone 1 save/load): the header, every crawler in
        /// spawn order, the keyed entities and the simulation's blocks. Main thread, between ticks. Nothing background
        /// cognition writes is read: plans and intents are not saved.
        /// </summary>
        public SessionSave Capture()
        {
            var session = Current;
            var save = new SessionSave
            {
                Header = new SessionSaveHeader
                {
                    BuildVersion = BuildVersion,
                    SessionId = session.Id,
                    MapFingerprint = SaveFingerprint.Of(ActiveMap ?? session.Map),
                    Seed = _settings != null ? _settings.Seed : SimulationSettings.DefaultSeed,
                    Tick = _clock != null ? _clock.CurrentTick : 0,
                    EntityIdCounter = _idAllocator != null ? _idAllocator.Counter : 0,
                    OutpostName = string.IsNullOrWhiteSpace(OutpostName) ? DefaultOutpostName : OutpostName,
                    SlotName = null,
                    SlotKind = SaveSlotKind.Manual,
                    SavedUtcTicks = 0, // Deterministic in-memory capture; SaveGameService stamps wall-clock time on write.
                    FloorIndex = _currentFloorIndex,
                    FloorId = _currentFloorId,
                    MapBaseEntityIdCounter = _mapBaseEntityIdCounter,
                }
            };

            var crawlers = new List<CrawlerSave>(_crawlers.Count);
            for (int i = 0; i < _crawlers.Count; i++)
            {
                var entry = _crawlers[i];
                var runtime = entry.Runtime;
                if (runtime.IsDisposed) continue; // stopped by a test

                var state = runtime.State;
                var crawler = new CrawlerSave
                {
                    Name = entry.Name,
                    Label = entry.Label,
                    GivenName = state.GivenName,
                    Record = state.CaptureRecord(),
                    Inventory = new InventorySave(),
                    Memory = new MemorySave()
                };
                state.Inventory?.CaptureTo(crawler.Inventory);
                state.Memory?.CaptureTo(crawler.Memory);
                crawlers.Add(crawler);
            }
            save.Crawlers = crawlers.ToArray();

            _simulationManager?.CaptureTo(save);
            CaptureDriftersTo(save);
            save.World ??= new WorldSave();
            if (_world != null)
            {
                _world.CaptureEntities(out var keys, out var ids);
                save.World.EntityKeys = keys;
                save.World.EntityIds = ids;
            }
            return save;
        }

        private EntityId SpawnResourceNode(Vec2 pos, int yield, ItemType yieldItem, uint regrowTicks)
        {
            var resId = NextEntityId();
            var entity = new WorldEntity(resId, EntityType.Resource, pos, ResourceRadius, name: $"{yieldItem}Node_{pos.X}_{pos.Y}") { ResourceKind = yieldItem };
            PropSpawned?.Invoke(entity);
            _registry?.Register(entity);
            SimLog.RegisterAgentName(resId, $"{yieldItem}@({pos.X:0.#},{pos.Y:0.#})");
            _simulationManager?.RegisterResource(new ResourceData
            {
                EntityId = resId,
                RemainingYield = yield,
                MaxYield = yield,
                YieldItem = yieldItem,
                RegrowTicks = regrowTicks
            });
            return resId;
        }

        private EntityId SpawnHearth(Vec2 pos, float radius)
        {
            var anchorId = NextEntityId();
            var entity = new WorldEntity(anchorId, EntityType.Anchor, pos, HearthRadius, name: $"DemoCampfire_{pos.X}_{pos.Y}");
            PropSpawned?.Invoke(entity);
            _registry?.Register(entity);
            _simulationManager?.RegisterAnchor(anchorId, pos, radius: radius);
            return anchorId;
        }

        /// <summary>
        /// A bunk: walkable, one sleeper at a time (Epic MAP Phase 3 rest anchor). One in the guild's barracks is kept for a
        /// member (Epic 10 Part 2, W5.2, D62): another kind of entity, so nobody else remembers it as a bunk.
        /// </summary>
        private EntityId SpawnBunk(Vec2 pos, bool barracks = false)
        {
            var bunkId = NextEntityId();
            var entity = new WorldEntity(bunkId, barracks ? EntityType.GuildBunk : EntityType.Bunk, pos, BunkRadius, name: $"Bunk_{pos.X}_{pos.Y}");
            PropSpawned?.Invoke(entity);
            _registry?.Register(entity);
            if (barracks) _simulationManager?.RegisterBarracksBunk(bunkId, pos);
            else _simulationManager?.RegisterBunk(bunkId, pos);
            return bunkId;
        }

        /// <summary>Every crawler's tick, in spawn order, after the simulation's own tick.</summary>
        private void TickCrawlers(long currentTick)
        {
            int count = _crawlers.Count;
            for (int i = 0; i < count; i++)
            {
                var crawler = _crawlers[i].Runtime;
                if (!crawler.IsDisposed) crawler.Tick(currentTick);
            }
            _simulationManager?.TickCreatures((uint)currentTick); // their own phase, after the crawlers' (seam A4)
            TickPopulation(currentTick);
            NameCreatures(); // a creature named this tick (Epic 11, S7.1)
            if (_simulationManager is Simpiens.Simulation.SimulationManager simMgr && simMgr.ConsumeDescentRequest(out float? descentShare))
            {
                if (!TryDescendToNextFloor(out string descentRefusal, descentShare))
                {
                    SimLog.Intervention.ZLogWarning($"DescendToNextFloor rejected: {descentRefusal}");
                }
            }
            TickCompleted?.Invoke(currentTick);
        }

        public void Dispose()
        {
            if (_clock != null)
            {
                _clock.OnSimulationTick -= TickCrawlers;
            }
        }

        private sealed class CrawlerRuntimeView : IReadOnlyList<AgentRuntime>
        {
            private readonly List<CrawlerEntry> _list;
            public CrawlerRuntimeView(List<CrawlerEntry> list) => _list = list;
            public int Count => _list.Count;
            public AgentRuntime this[int index] => _list[index].Runtime;
            public IEnumerator<AgentRuntime> GetEnumerator()
            {
                for (int i = 0; i < _list.Count; i++) yield return _list[i].Runtime;
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private sealed class CrawlerStateView : IReadOnlyList<AgentState>
        {
            private readonly List<CrawlerEntry> _list;
            public CrawlerStateView(List<CrawlerEntry> list) => _list = list;
            public int Count => _list.Count;
            public AgentState this[int index] => _list[index].State;
            public IEnumerator<AgentState> GetEnumerator()
            {
                for (int i = 0; i < _list.Count; i++) yield return _list[i].State;
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private sealed class CrawlerNameView : IReadOnlyList<string>
        {
            private readonly List<CrawlerEntry> _list;
            public CrawlerNameView(List<CrawlerEntry> list) => _list = list;
            public int Count => _list.Count;
            public string this[int index] => _list[index].Name;
            public IEnumerator<string> GetEnumerator()
            {
                for (int i = 0; i < _list.Count; i++) yield return _list[i].Name;
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
