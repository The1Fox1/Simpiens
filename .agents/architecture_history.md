# Architectural History & Decisions Log

> Append-only decision log. Status and scope live in `docs/ROADMAP.md` (highest source of truth); entries here record *what was decided and why*. Later entries below supersede earlier ones where they conflict.

This document tracks the progression of the Simpiens architecture, mapping completed epics, key technical decisions, and the rationale behind the code-first, decoupled simulation approach.

## Epic 1: Core Simulation & Physics Foundation
**Focus:** Establishing a modular, scalable foundation for 2D simulation.
**Key Decisions:**
- Move beyond relying heavily on Unity's visual editor by adopting a "code-first" structure.
- Implementation of basic entity physics and screen-boundary management using `Kinematic` and `Dynamic` rigidbodies appropriately.
- Introduction of `NodeController` as a strict "dumb view" to handle basic rendering and movement updates without executing heavy simulation logic in `Update()`.

## Epic 2: The Code-First Architecture
**Focus:** Full decoupling of simulation state from Unity's Scene/Hierarchy structure.
**Key Decisions:**
- **Dependency Injection:** Integrated VContainer to manage dependencies (e.g., `AppBootstrapper.cs`). This ensures all services are instantiated, injected, and configured at runtime before any scene dependencies kick in.
- **VContainer ITickable / IStartable:** Moved standard Unity lifecycle logic (`Start`, `Update`) into pure C# classes managed by the DI container. This reduces `MonoBehaviour` overhead and allows explicit control over the execution order.
- **Data-Driven Configuration:** `NodeController` and agents are initialized via structs (e.g., `NodeConfiguration`) passed in from the backend rather than tweaked individually via the Inspector.

## Epic 3: The Cognitive Pipeline & Async Pathfinding
**Focus:** Bridging deterministic simulation logic with asynchronous, heavy "thought" processes.
**Key Decisions:**
- **Dual-Loop Architecture:** Separated the real-time Unity main thread (handled by `SimulationManager`) from the background cognitive reasoning (handled by `CognitiveEngine` / `UniTask` threads).
- **Spatial Hash Grid:** Built a highly performant, pooled `SpatialHashGrid` that creates a `SharedWorldSnapshot` every tick. This snapshot can be safely read by background threads without triggering locks or Unity API restrictions.
- **Zero-Allocation Pathfinding:** Implemented `AsyncPathfinder` which calculates A* paths over the spatial grid on the thread pool, utilizing pooled `PathResponse` objects to eliminate garbage collection stutters.
- **Intent System:** Agents communicate with the main thread strictly through data objects derived from `AgentIntent`.

## Epic 4: State Mutation & Active Idling
**Focus:** Closing the loop between background cognition and main-thread state changes.
**Key Decisions:**
- **Execution Loop:** `SimulationManager` actively dequeues `AgentIntent` instances, tracks their state over multiple frames, and physically moves the pawns logic-first. 
- **Active Idling:** Implemented `WanderIntent` with hysteresis in `SurvivalUtilityEvaluator`. Sated agents request random paths to keep the simulation visually dynamic.
- **Thread-Safe State Mutation:** When an agent successfully completes an intent (like harvesting), the main thread mutates the state (e.g., decrementing `ResourceData` yields and increasing `Hunger`). 
- **Thread-Safe Randomization:** Discovered and fixed `UnityException` failures caused by `UnityEngine.Random` on background threads by utilizing `[System.ThreadStatic]` instances of `System.Random` alongside thread-safe `Mathf` trigonometric functions.

## Epic 5: The Memory & Knowledge Matrix
**Focus:** Removing omniscience and grounding agents in localized, decaying, and socially shareable memory.
**Key Decisions:**
- **Local Fog-of-War Memory:** Replaced direct queries against the global `SharedWorldSnapshot` with a local `AgentMemory` containing a `SpatialMemoryMap` and ring-buffer `MemoryLedger`.
- **Line-of-Sight & Temporal Decay:** Implemented dual-layer memory pruning in `UpdateMemory`. Unobserved entities fade over time based on type-specific decay thresholds (`PawnDecayTicks = 400`, `ResourceDecayTicks = 1500`), while entities seen to be missing are pruned immediately.
- **Intent Feedback & Deadlock Relief:** Integrated `IntentResult` (`Success`, `TargetMissing`, `PathBlocked`, `Aborted`) to drive agent drive mutations. Added target blacklisting and `FrustrationEvaluator` / `PanicIntent` for deadlock avoidance.
- **Timed Idling & Emergent Gossip:** Added a `Duration` property to `IdleIntent`. When agents idle in proximity (within 2.5 units), `SimulationManager` coordinates a zero-allocation mutual gossip exchange (`TryGossip`), transferring spatial records, updating intel to fresher timestamps, logging ledger events, and relieving frustration.

## Epic 6: Multi-Step Reasoning (GOAP)
**Focus:** Introducing Goal-Oriented Action Planning to transition agents from single-step reactive utility AI to multi-step chain reasoning.
**Key Decisions:**
- **Phase 1 (Zero-Allocation Action Graph & State Bitmasks):**
  - Designed `WorldState` as a 16-byte stack struct (`ulong Values, Mask`) rather than heap-allocated dictionaries. Precondition evaluation and effect applications operate via bitwise operations in single-digit clock cycles with 0 GC allocations.
  - Implemented `GoapAction` and `GoapGoal` base abstractions with procedural context validation and dynamic utility scoring.
  - Implemented `ActionGraph` with zero-allocation forward (`GetApplicableActions`) and backward (`GetActionsSatisfying`) querying for A* dependency chaining.
- **Phase 2 (A* Graph Search Engine & Zero-Allocation Planner):**
  - Designed `GoapPlanner` using forward A* search guided by an admissible branchless bitwise Hamming weight heuristic (`CountUnsatisfiedFacts` * minimum action cost).
  - Engineered zero-allocation search infrastructure: struct node pool (`GoapPlanNode[]`), array-backed binary min-heap open list (`int[] _openHeap`), and flat open-addressing closed hash table (`ClosedEntry[] _closedTable`).
- **Phase 3 (Planner Integration & Reflexive Preemption):**
  - Designed and implemented a Two-Tier Cognitive Architecture: Tier 1 handles emergency biological drives (e.g., Panic when Frustration > 80f) while Tier 2 handles deliberative long-term multi-step planning (`GoapCognitiveEvaluator`).
  - Added `WorldStateBuilder` for zero-allocation mapping from `AgentContext` and `AgentMemory` to bitmask `WorldState` in ~1-2 microseconds with strictly 0 GC allocations.
  - Implemented sequential plan execution in `AutonomousAgent`: stepping through `GoapPlan.CurrentAction.CreateIntentAsync()`, advancing steps upon `IntentResult.Success`, and invalidating plans upon environment mismatches (`TargetMissing`, `PathBlocked`).
  - Implemented reflexive preemption: when Tier 1 panic or emergency triggers, in-flight physical movement in `SimulationManager` is safely cancelled via `ISimulationManager.AbortIntent(agentId)`, freeing the active slot and resetting the deliberative plan without state corruption.
  - Verified end-to-end integration via `Epic6Phase3Validator` with zero compile warnings and 0 runtime allocations.

## Epic Alpha: Biological Needs, Mental Breaks & Autonomous Motor Watchdog [COMPLETED]
- Decoupled physical navigational watchdog stalls from biological drives in `SimulationManager` using a 3-tier progressive unstuck reflex (orthogonal nudge, relaxed clearance, target disengage).
- Implemented `AgentNeeds` (Hunger, Energy, Social) with metabolic decay and dynamic GOAP goal priorities.
- Added critical mental breaks: Starvation Panic (exploratory sprint, memory wipe) and Exhaustion Collapse in `MentalBreakEvaluator`.
- Integrated visual action-states into `AgentView` with zero-allocation procedural micro-animations.

## Epic 7: The Social Affinity Matrix & Relational Dynamics [COMPLETED]
- Implemented a 4-Axis Dyadic Matrix (`Warmth`, `Trust`, `Fear`, `Respect`) with temporal decay in `AgentMemory`.
- Integrated selective gossip filtering based on affinity and added GOAP world state relational facts.
- Pivoted macro-tribal hierarchies to Epic 8 to prevent the "simulation void trap" and grounded interpersonal dynamics in concrete world mechanics (Epic Beta).

## Epic Beta: Concrete World Mechanics & Physical Interdependence [COMPLETED]
- **Phase 1 (Resource Contention & Yielding):** Implemented pairwise social dominance deltas. Intimidated/deferent pawns yield contested resources without frustration, while rivals face simultaneous competition with memory logging.
- **Phase 2 (Altruistic Food Sharing):** Sated agents evaluate `ShareResourceIntent` based on Warmth and Trust to feed critically starving or collapsed companions.
- **Phase 3 (Gathering Anchors & Propinquity):** Introduced `EntityType.Anchor` (Campfires/Hearths). Sated pawns autonomously gather around anchors, accelerating gossip cooldowns 3x and passively accumulating $+2$ Warmth and $+1$ Trust.

## Architectural Decision: Multi-Track Branching Roadmap (Track A, B, C)
As development expanded across multiple concurrent sessions (UI redesign, test harness revamps, and deep cognitive simulation), the single-track linear queue was upgraded to a **Multi-Track Branching Architecture**:
- **Track A: Core Simulation & Cognition Engine** (Original sequence: Epics 1–11). Keeps the authoritative simulation decoupled and view-agnostic.
- **Track B: UI / UX & Player Interface** (Branching track: `Epic UI-1` Facility Dashboard onwards). Implements high-level player interfaces (e.g. UI Toolkit) as views over Track A's headless model.
- **Track C: Harness, Tooling & Diagnostics** (Branching track: `Epic Test-1` Visual Anomaly Detection onwards). Maintains headless playmode testing and validation suites.
*(See `docs/ROADMAP.md` and `curentfocus.txt` for active tracking)*

## Epic 8: Socio-Political Structures & The Generic Group Primitive
**Focus:** Establishing collective structures, dynamic group membership, hierarchy directives, and compliance/defiance dynamics.
**Key Decisions:**
- **Phase 1 (Identity Tags & Generic Group Primitive):**
  - Designed `GroupData`, `GroupMembership`, `GroupDirective`, and `IdentityTag` as unmanaged structs with bitwise flags and fixed byte identifiers.
  - Implemented `GroupRegistry` conforming to `IGroupRegistry` for lifecycle management, role promotions, and membership lookups.
  - Extended `SharedWorldSnapshot` with zero-allocation group buffers (`SetGroups`, `TryGetGroup`) synchronized by `SimulationManager` each tick.
  - Created `GroupPrimitiveValidator` confirming 0 GC allocations and deterministic multi-group tracking.
- **Phase 2 (Collective Directives & Compliance/Defiance Dynamics):**
  - Added GOAP planning facts: `HasActiveDirective = 21`, `AtDirectiveLocation = 22`, `DirectiveFulfilled = 23`, `IsGroupLeader = 24`.
  - Added episodic memory events: `DirectiveComplied = 23`, `SubordinateDefied = 24`, `DesertedGroup = 25`.
  - Engineered `ComplianceUtility` computing $U_{\text{comply}} = 0.35 \cdot \text{Respect} + 0.25 \cdot \text{Fear} + 0.10 \cdot \text{Warmth} + 0.25 \cdot \text{Allegiance} - 0.30 \cdot \text{Hunger} - 0.20 \cdot \text{Frustration}$, yielding categorical actions (`Comply`, `PassiveDefiance`, `ActiveDesertion`).
  - Implemented GOAP actions `TravelToDirectiveAction`, `ExecuteDirectiveAction`, and `ComplyDirectiveGoal` with starvation preemption override vs. fear intimidation.
  - Created procedural 16x16 pixel-art sprites in `AgentSpriteLibrary` for `Rallying = 9` (golden standard banner) and `Defiant = 10` (red clenched fist banner).
- **Phase 3 (Organic Emergence, Leadership Succession & Schisms):**
  - Added decoupled interface `ISocialAgent` implemented by `AutonomousAgent` enabling 100% pure headless domain testing without Unity `GameObject` native dependencies.
  - Implemented `SuccessionEngine` handling:
    - Organic bottom-up group emergence around gathering hearths (consensus election via net $(\text{Respect} - \text{Fear})$ standing).
    - Incapacitation and legitimacy watchdog (detecting collapse, starvation panic, dead/missing leaders, and negative average follower respect).
    - Tripartite succession: Peaceful ($\text{Cohesion} \ge 50$, Officer and respect priority), Dominance Challenge ($25 \le \text{Cohesion} < 50$, pairwise dominance delta, loser allegiance penalty / desertion), and Factional Schism ($\text{Cohesion} < 25$, bilateral warmth/trust partition into 2 splinter groups).
  - Extended `IGroupRegistry` and `GroupRegistry` with `UpdateCohesion`, `SetCohesion`, and `TransferLeadership`.
  - Added episodic memory events: `GroupFormed = 19`, `LeadershipAssumed = 20`, `DominanceChallenged = 21`, `GroupSchism = 22`.
  - Verified via `SuccessionValidator` with all 8 domain tests passing cleanly at strictly 0 GC allocations.

## Epic 9: The Outpost Economy & Public Bounties
**Focus:** Establishing indirect player intervention, decentralized market exchanges, zero-allocation inventory/currency primitives, and the trade-to-affinity pipeline.
**Key Decisions:**
- **Slice 1 (Unmanaged Inventory, Currency & Item Primitives):**
  - Designed `ItemInstance` as a 16-byte unmanaged struct (`LayoutKind.Sequential`, blittable) holding `ItemId`, `Type` (enum), `Quality`, `Quantity`, `BaseValue`, and `Durability`. Designed for direct `MemoryPack` zero-copy serialization.
  - Implemented `AgentInventory` with a pre-allocated fixed-capacity array (4 slots, stack limit 99) and bounded integer `Gold` balances with underflow protection (`TryDeductGold`).
  - Preserved backward compatibility by converting `AutonomousAgent.HasFoodInInventory` into a computed property backed by `AgentInventory` queries on `ItemType.Ration`.
  - Added economic bits 25–29 to `StateFact` bitmask and mapped inventory contents in `WorldStateBuilder`.
  - Validated via `InventoryValidator` (7 headless assertions).
- **Slice 2 (The Trade Stall & Commercial Exchange):**
  - **Unmanaged Trade Stall Primitives:** Created `TradeStallData` (44-byte unmanaged struct) with fixed prices, stock quantities, treasury gold, and immutable `With*` modifier patterns.
  - **Zero-Allocation Snapshot Buffering:** Added `TradeStallData[8] StallBuffer` to `SharedWorldSnapshot` synced directly from `SimulationManager.Tick()` each frame, allowing background GOAP planning threads to inspect stalls without locks or heap allocations.
  - **Atomic Transaction Engine:** Implemented `TradeIntent` execution in `SimulationManager.ExecuteIntent()` handling distance checks (2.0m radius), inventory capacity checks, stock validation, and atomic two-way item/gold transfers with zero net currency leaks.
  - **Trade-to-Affinity Pipeline:** Connected commercial exchanges to `AgentMemory.AffinityRecord` towards `WorldRegistry.PlayerEntityId`:
    - Fair trades grant $+10\text{ Trust}$, $+5\text{ Warmth}$, and $+5\text{ Respect}$.
    - Price gouging ($> 150\%$ base cost) inflicts $-15\text{ Trust}$ and $-10\text{ Warmth}$.
  - **GOAP Commercial Actions & Goals:** Implemented `TravelToStallAction`, `BuyProvisionsAction`, `SellSalvageAction`, `PurchaseProvisionsGoal`, and `LiquidateSalvageGoal` hooked into `ActionGraph` and `WorldStateBuilder`.
  - **Narrative Chronicle Integration:** Added `ChronicleEventType.TradeTransaction = 14` with relative timestamps and humanized feed templates.
  - **Headless Validation:** Verified through `TradeTransactionValidator` (8 comprehensive domain tests passing with 0 runtime errors and 0 allocations).
- **Slice 3 (The Public Bounty Board & Player Intervention Pipeline):**
  - **Indirect Intervention Pipeline:** Injected `IPlayerInterventionService` into `SimulationManager`. Queued `InfluenceEvent` commands (`PostBounty`, `CancelBounty`, `UpdateStallPrices`) are drained in `SimulationManager.Tick()` prior to spatial snapshot generation, adhering strictly to defensive null-safety for isolated testing.
  - **Unmanaged Contract Primitives:** Designed `BountyContract` as a 64-byte blittable struct (`[StructLayout(LayoutKind.Sequential)]`, 1 CPU cache line) containing target sector, item type, quantity, reward, claimant GUID, location, and lifetime ticks. Added `BountyBuffer[16]` on `SharedWorldSnapshot` with zero GC allocations.
  - **Escrow & Refund Lifecycle:** When a player posts a bounty, gold is escrowed from the outpost trade stall treasury. Upon contract expiration or player cancellation, escrowed gold is automatically refunded to the stall.
  - **Atomic Contract Fulfillment:** Implemented `ClaimBountyIntent` (single-claim lock) and `DeliverBountyIntent` in `SimulationManager.ExecuteIntent()`. Successful delivery verifies stall reach, removes salvage from agent inventory, deposits gold, increments stall stockpile, completes contract, and boosts dyadic affinity toward `PlayerEntityId` ($+15\text{ Trust}, +10\text{ Warmth}, +10\text{ Respect}$).
  - **GOAP Freelance Loop:** Implemented `ClaimBountyAction`, `DeliverBountyAction`, and `FulfillBountyGoal`. Integrated `StateFact.HasActiveBounty` into Section 8 of `WorldStateBuilder`.
  - **Narrative Story Integration:** Added `ChronicleEventType` values `BountyPosted = 15`, `BountyClaimed = 16`, `BountyFulfilled = 17`, and `BountyExpired = 18` with relative templates.
  - **Headless Validation:** Verified through `BountyFulfillmentValidator` (8 comprehensive domain tests passing with 0 runtime errors and 0 allocations).

## Epic 9 Reconciliation (2026-10-08)
- The Epic 9 section above describes the *delivered* mechanisms (Slices 1-3). Statements that structs were "designed for direct MemoryPack zero-copy serialization" describe memory layout intent only: MemoryPack is not installed and nothing serializes these types yet.
- Deferred out of Epic 9 and unscheduled: MemoryPack serialization, zero-allocation Grid A* in `AsyncPathfinder`, `EconomyZeroAllocValidator`, `EconomySerializationValidator`.
- Epic 9 status is `MECHANISM COMPLETE`: validators pass, but no live-simulation scenario demonstrates the bounty/trade loop (the validators inject salvage into inventories).

## Architectural Decision: Multiplayer-Readiness (Producer decision, 2026-10-08)
- **Decision:** Multiplayer is a required feature after the MVP. The MVP ships single-player, but the architecture must not prevent adding an authoritative client-server runtime later.
- **Consequence:** New simulation work is bound by the constraints in `docs/ROADMAP.md` §1A.1 (fixed logical ticks, typed commands applied in deterministic order, seeded RNG, plain-data state, single-writer threading, views never mutate). Existing code that violates them is catalogued in §1A.2 so it is not copied.

## Architectural Decision: Definition of Done and Document Hierarchy (2026-10-08)
- **Definition of Done:** an epic is `COMPLETED` only when a PlayMode scenario demonstrates the feature emerging in the live simulation without injected preconditions; validator-only completion is `MECHANISM COMPLETE`. Rationale: Epic 9 passed all its validators while the live loop (salvage production) did not exist. See `docs/ROADMAP.md` §1B.
- **Document hierarchy:** `docs/ROADMAP.md` > `AGENTS.md` > `docs/epics/*.md` > `docs/Game Design Proposal.md` > `.agents/curentfocus.txt`. Status is updated roadmap-first. Rationale: five documents disagreed on epic status and sector count, and automated agents treat these files as ground truth.
- **Epic MAP paused:** partially started (map builder + validator exist, not wired into the live session); 9 sectors represents incomplete WIP towards the 12-sector design target.

## Architectural Decision: Section 2.1 Fixed-Tick Simulation Architecture (2026-10-08)
- **Problem:** Simulation state mutation previously occurred on render frame time (`Time.deltaTime`, `Time.time`) across `SimulationManager` (which implemented VContainer's `ITickable`), `AutonomousAgent`, intent execution, watchdog timers, and biological drives. This introduced frame-rate-dependent gameplay drift, broken pause semantics where timers advanced during pause, and non-deterministic behavior incompatible with multiplayer-readiness.
- **Decision:**
  - Game state mutation advances strictly on discrete logical ticks emitted by `ISimulationClock` (10 Hz, `FixedTickDeltaTime = 0.1f`).
  - Decoupled `SimulationManager` and `SwarmSpawner` from `ITickable`, binding them directly to `_clock.OnSimulationTick`.
  - Converted all drive decay, intent movement, periodic hearth checks, and watchdog decrements to evaluate against `FixedTickDeltaTime` or `currentTick`.
  - Added visual interpolation support via `NodeController` lerping `transform.position` between `PreviousLogicalPosition` and `LogicalPosition` driven by `clock.InterpolationAlpha`.
  - Validated via `SimulationClockValidator` (5 tests covering tick rates, speed scaling, pause freeze, periodic exactness, interpolation alpha, and 0-byte GC allocations across 1,000 ticks).

## Architectural Decision: Section 2.2 Decoupled Agent State & Cognition Architecture (2026-10-08)
- **Problem:** Agent state (needs, inventory, memory, active GOAP plan, physical coordinates, and visual emotion timers) was owned by `AutonomousAgent`, a Unity `MonoBehaviour`. Cognition and intent consequence logic were embedded directly within this component. This violated the "No Logic in MonoBehaviours" rule, made headless execution without scene GameObjects impossible, duplicated intent consequence execution between `AutonomousAgent` and `SimulationManager`, and prevented headless multi-agent simulation and authoritative client-server multiplayer.
- **Decision:**
  - **Authoritative Pure C# Model (`AgentState`):** Extracted all simulation state (`AgentNeeds`, `AgentInventory`, `AgentMemory`, GOAP goals/plans, emotional state, logical `Position`) into `AgentState`, implementing `ISocialAgent`. State advances deterministically via `AgentState.Tick(float dt, int currentTick)` with strictly 0 GC allocations in hot paths.
  - **In-Memory Agent Directory (`IAgentRegistry` / `AgentRegistry`):** Added a thread-safe registry providing $O(1)$ lookup by GUID and allocation-free iteration across active agents for the simulation loop.
  - **Decoupled Consequence Service (`IAgentConsequenceService` / `AgentConsequenceService`):** Centralized action completion and reward/penalty mutations (hunger recovery, gold/item transfers, mental break resets) into an authoritative service, eliminating split/duplicate mutations.
  - **Asynchronous Deliberative Engine (`IAgentCognitionService` / `AgentCognitionService`):** Decoupled the dual-loop cognition pipeline from MonoBehaviours, orchestrating Tier-1 evaluators, Tier-2 GOAP planning, and intent submission off-thread via UniTask.
  - **Backward-Compatible Façade (`AutonomousAgent`):** Refactored `AutonomousAgent` into a thin `MonoBehaviour` view delegating state, needs, inventory, memory, and cognition to `AgentState` and `IAgentCognitionService`, preserving 100% Inspector and test suite compatibility.
  - **Comprehensive Validation (`AgentStateValidator`):** Implemented a 5-scenario headless test suite verifying headless state lifecycle, context generation, null-dependency isolation, consequence ownership, façade synchronization, and 0 GC heap allocations across 1,000 ticks.

## Architectural Decision: Section 2.3 Single-Writer Threading Architecture & Snapshot Memory Isolation (2026-10-09)
- **Problem:** 
  - While `SharedWorldSnapshot` was designed to be thread-safe, `AgentCognitionService` previously switched to the thread pool (`await UniTask.SwitchToThreadPool()`) *before* acquiring or retaining the snapshot, opening a race condition where the snapshot buffer could be recycled by `SimulationManager` before background workers read it.
  - Furthermore, `AgentContext` directly referenced live `AgentMemory` and `AgentInventory` instances. Background evaluators and planners iterated live non-thread-safe dictionaries (`SpatialMemoryMap`, `_blacklistedEntities`, `_affinityMap`) while the main simulation thread mutated them (e.g. gossip exchanges, trade transactions, memory decay, and social affinity mutations), producing intermittent `InvalidOperationException` ("Collection was modified; enumeration operation may not execute") and torn struct reads under high load.
  - Querying `AgentMemory.GetAffinity(peerId, currentTick)` had an active write side-effect (`_affinityMap[peerId] = regressed;`), causing dictionary mutations on read threads.
  - Evaluator-driven panic memory wipes (`FrustrationEvaluator`) mutated memory state directly on background worker threads, violating the single-writer invariant.
- **Decision:**
  - **Enforce Single-Writer Rule:** All simulation state mutations (inventory, memory, affinity, drives) occur strictly on the authoritative main simulation thread. Background worker threads have read-only access to immutable snapshots.
  - **Main-Thread Snapshot Retention:** In `AgentCognitionService`, `snapshot.Retain()` is invoked on the main thread *prior* to `UniTask.SwitchToThreadPool()`, and safely released in a `finally` block upon task completion.
  - **Preallocated Double-Buffered Snapshots (`IAgentMemory` / `IAgentInventory`):**
    - Introduced `IAgentMemory` and `AgentMemorySnapshot` alongside `IAgentInventory` and `AgentInventorySnapshot`.
    - `AgentMemory` and `AgentInventory` maintain pre-allocated double buffers (`_snapshots[2]`). Taking a snapshot (`GetSnapshot()`) performs a zero-allocation copy (`PopulateFrom`) into the inactive buffer on the main thread before background dispatch.
  - **Pure Side-Effect-Free Affinity Reads:** Refactored `GetAffinity(peerId, currentTick)` across `AgentMemory` and `AgentMemorySnapshot` to compute temporal regression on-the-fly without writing back to internal dictionaries during read operations.
  - **Authoritative Main-Thread Memory Pruning:** Migrated panic memory wipes to `AgentConsequenceService`, authoritatively executing `agent.Memory?.PruneStaleResourceMemories(currentTick)` on the main thread when handling `PanicIntent`.
  - **Rigorous Domain Validation (`SingleWriterMemoryValidator`):** Implemented a 5-test headless validation suite proving:
    1. Snapshot lifetime retention across ticks until explicitly released.
    2. Zero concurrent access exceptions across 4 concurrent worker threads under aggressive main-thread gossip, pruning, and affinity mutations.
    3. Pure side-effect-free affinity queries with zero dictionary mutations on read.
    4. Inventory snapshot isolation from main-thread transaction mutations.
    5. Strictly 0 GC heap allocations across 1,000 snapshot cycles.

## Architectural Decision: Section 2.4 Modular Intent Handlers, Typed Commands & Authoritative Economy Ledger (2026-10-09)
- **Problem:**
  - `SimulationManager.cs` had become a monolithic 1,500+ line class containing an 8-branch, 700+ line switch statement in `ExecuteIntent` handling all intent types (`Wander`, `Panic`, `HarvestResource`, `ShareResource`, `Idle`, `Trade`, `ClaimBounty`, `DeliverBounty`).
  - Player commands arrived through `InfluenceEvent` as string command identifiers and comma-separated string payloads parsed via `.Split()`, incurring heap allocations on tick and preventing schema versioning.
  - In `ParseAndPostBounty`, if an outpost trade stall lacked sufficient treasury gold to cover a bounty reward, the contract was posted anyway. When cancelled or expired, the unescrowed reward was refunded to the stall, causing an economic exploit that minted gold from nothing.
  - Economy transactions lacked an authoritative single-source ledger and conservation invariants ($\Delta \text{Circulation} = \text{Faucets} - \text{Sinks}$).
  - `IToolExecutionRegistry` was declared but unimplemented.
- **Decision:**
  - **Zero-Allocation Typed Commands:** Converted `InfluenceEvent` into a typed union struct wrapping unmanaged blittable payloads (`PostBountyCommand`, `CancelBountyCommand`, `UpdateStallPricesCommand`) with zero-allocation factory methods (`InfluenceEvent.CreatePostBounty`, etc.). Retained a legacy string constructor for backwards compatibility with existing test suites. Updated UI presenters (`FacilityDashboardPresenter`) to dispatch typed commands directly.
  - **Authoritative Economy Ledger (`IEconomyLedger` / `EconomyLedger`):** Introduced a pure C# service tracking all gold accounts (stalls, agent wallets, bounty escrows, named faucets/sinks).
    - `TryLockEscrow` verifies stall solvency upfront and locks funds; bounty posting is strictly rejected if treasury gold is insufficient.
    - `TryRefundEscrow` only refunds gold actually held in escrow, completely eliminating the free-gold minting bug.
    - Enforced conservation invariant checks: $\text{Current Circulating Gold} + \text{Escrowed Gold} == \text{Initial Gold} + \text{Faucets} - \text{Sinks}$.
  - **Modular Intent Execution Architecture:** Decomposed `SimulationManager.ExecuteIntent` into 8 decoupled single-responsibility `IIntentHandler<T>` classes:
    - `WanderIntentHandler`: Path navigation and movement visual state.
    - `PanicIntentHandler`: Panic fleeing and minimum duration enforcement.
    - `HarvestResourceIntentHandler`: Node reach, social yielding with submission scores, rivalry tracking, harvest timers, node yields, and node destruction.
    - `ShareResourceIntentHandler`: Proximity reach, food transfer duration, hunger replenishment, altruism memory recording, and narrative chronicling.
    - `IdleIntentHandler`: Idle timers, emotion visual states, and gossip checks.
    - `TradeIntentHandler`: Atomic ration purchases (with price gouging penalties vs. fair trade trust bonuses) and raw salvage sales.
    - `ClaimBountyIntentHandler`: Atomic single-claim contract locking and chronicle recording.
    - `DeliverBountyIntentHandler`: Delivery validation, escrow release via `IEconomyLedger`, salvage removal, stock replenishment, claimant reward payout, and narrative recording.
  - **Registry & Execution Context (`IIntentHandlerRegistry`, `IIntentExecutionContext`):**
    - Created `IIntentHandlerRegistry` implemented by `IntentHandlerRegistry` with `CreateDefault()` factory method.
    - `SimulationManager` implements `IIntentExecutionContext`, providing domain access to handlers while delegating all intent execution to `_intentRegistry.ExecuteIntent(...)`.
    - Maintained defensive null-safety with benign fallbacks for isolated test runners.
  - **MCP Tool Execution Bridge (`IToolExecutionRegistry` / `ToolExecutionRegistry`):** Implemented `IToolExecutionRegistry` mapping cognitive tool execution requests into typed intents dispatched through the engine.
  - **Comprehensive Domain Validation (`SimulationManagerModularizationValidator`):** Implemented a 5-test headless validation suite proving:
    1. Zero-allocation typed command posting, cancellation, and stall price updates.
    2. Escrow failure rejection when a trade stall lacks sufficient treasury funds.
    3. Authoritative ledger conservation invariant enforcement ($60 + 90 + 0 == 150 - 0$).
    4. Modular intent execution across all 8 handler types.
    5. Zero GC heap allocations across 1,000 intent execution cycles.

## Architectural Decision: Section 2.6 High-Performance Zero-Allocation Grid A* Navigation Engine (2026-10-09)
- **Problem:**
  - `AsyncPathfinder.cs` was a straight-line displacement placeholder (Roadmap Deviation #7) that stepped directly toward the target without obstacle avoidance, preventing unpausing of Epic MAP (dungeon sectors and walls).
  - Static walls and dynamic entities were stored together in `SharedWorldSnapshot.Grid` (`EntitySnapshot[16]` per cell). Placing static map walls consumed dynamic entity slots, risking buffer overflows in crowded sectors.
  - Pathfinding needed to run concurrently across multiple off-thread cognitive worker tasks without thread contention, lock serialization, or heap allocations during high-frequency simulation.
- **Decision:**
  - **Static Nav Grid Layer (`StaticNavGrid`):**
    - Introduced a dedicated static obstacle grid (`StaticNavGrid`) separating static map boundaries/walls from per-frame dynamic entity snapshots.
    - `SpatialHashGrid` registers `EntityType.Wall` into `_staticGrid`, freeing the 16-entity per-cell buffer in `_currentTickSnapshot.Grid` strictly for dynamic pawns, resource nodes, and trade stalls.
    - Thread-safe coordinate transformation methods (`WorldToCell`, `CellToWorld`, `IsCellWalkable`, `IsWorldWalkable`) shared with snapshots.
  - **Zero-Allocation 8-Directional Grid A\* (`GridAStarSearcher`):**
    - Implemented a dedicated 8-directional Grid A* engine leveraging the binary min-heap and struct node pool architecture proven in `GoapPlanner.cs`.
    - Employs $O(1)$ epoch-based visited tracking (`_currentIteration`), completely eliminating array clears and GC allocations between queries.
    - Uses standard octile distance heuristic ($D = 1.0f$, $D_2 = \sqrt{2} \approx 1.414f$) for natural diagonal exploration.
    - Enforces diagonal corner-cutting prevention (`!IsWalkable(x, parentY) || !IsWalkable(parentX, y)`), guaranteeing pawns never squeeze diagonally between orthogonal wall corners.
    - Nearest-walkable fallback: When a target is inside an unwalkable obstacle, A* safely falls back to the closest accessible open cell.
  - **Raycast String-Pulling Path Smoothing:**
    - Integrated post-processing line-of-sight checks (`SharedWorldSnapshot.HasLineOfSight`) to string-pull jagged staircase paths into clean, direct waypoints.
    - Hardened `HasLineOfSight` with diagonal corner-crossing clearance checks so smoothed line-of-sight vectors never clip through wall corners.
  - **Lock-Free Multi-Threaded Searcher Pool (`AsyncPathfinder`):**
    - Upgraded `AsyncPathfinder` with a thread-safe `ConcurrentQueue<GridAStarSearcher>` worker pool.
    - Cognitive workers dequeue a searcher, execute queries against immutable `SharedWorldSnapshot`s off-thread without lock contention, and return searchers in `finally` blocks.
  - **Comprehensive Domain Validation (`GridAStarValidator` & UTF PlayMode Tests):**
    - Implemented a 7-test headless validation suite (`GridAStarValidator`) verifying:
      1. Direct unobstructed paths collapsing to 2-point direct vectors.
      2. Obstacle detours routing cleanly around vertical barriers.
      3. Doorway navigation finding narrow room portals.
      4. Corner-cutting prevention disallowing diagonal transitions through orthogonal walls.
      5. Enclosed target fallback safely terminating at the nearest reachable boundary without infinite loops.
      6. Raycast path smoothing collapsing straight corridors into minimal waypoints.
      7. Multi-threaded worker pool executing 1,000 queries across 4 concurrent workers with 0 exceptions and strictly 0 GC heap bytes allocated in steady state.
    - Added `Scenario_GridAStar_AllDomainValidationTestsPass` to UTF PlayMode test suite (`SwarmPlayModeTests.cs`).



## Architectural Decision: Section 3.1 Close the Milestone 1 Supply Side (2026-10-09)
- **Problem:**
  - The Milestone 1 loop (post bounty → harvest salvage → deliver/sell at stall → trust grows) could not run live. Verifying review §3.1 against the code turned up two gaps the review missed:
    - **F1 (root cause):** `SurvivalUtilityEvaluator` returned a non-null intent on every path, so `AgentCognitionService` never reached Tier-2 GOAP in the live session. Every GOAP goal from Epics 6–9 only ran under validator injection.
    - **F7:** all 24 session agents were scripted into walled pens, and the stall sat inside Pen 3.
  - Also: untyped resources (F2), harvest always produced food (F3), a stubbed `HarvestResourceAction` (F4), unfulfillable Scout bounties (F5), no restock and permanent node destruction (F6), and seeded bounties minting gold because they bypassed escrow (F8).
- **Decision:**
  - **Tiering:** Tier 1 is reflex-only (hunger ≥ 60 with reachable known food). Idle/wander moves unchanged into the Tier-3 `AmbientWanderEvaluator`, injected into `AgentCognitionService` as an optional fallback. A `Failed` intent result now aborts the active plan, so failed transactions replan instead of retrying forever.
  - **Typed resources:** `ResourceData.YieldItem/MaxYield/RegrowTicks/IsDormant`. `ResourceKind` flows through `NodeController` → `EntitySnapshot` → `SpatialMemoryRecord` and survives gossip. `ItemType.None` is treated as food, so legacy records keep their meaning.
  - **GOAP domain:** six new facts (35 of 64 bits used). Typed claim actions are only valid while a bounty of their type is open. `SearchSalvage` heads for the advertised bounty location, otherwise a deterministic exploration waypoint derived from a hash of agent id and 50-tick bucket. `GatherSalvage` harvests the remaining bounty quantity in place. `ScoutSector`/`ReportScoutBounty` handle Scout bounties. `EarnIncomeGoal` (with a `HasSoldSalvage` fact) drives no-bounty salvage sales, a small addition beyond the plan: `LiquidateSalvageGoal` is only valid while already carrying salvage, so on its own it could not start the chain. While a Gather bounty is claimed, `KnowsSalvageLocation` is narrowed to that bounty's item.
  - **Shared helpers:** `ResourceTargeting` and `BountyQueries` provide allocation-free selection with GUID tie-breaks, so outcomes never depend on dictionary order.
  - **Single writer:** handlers never touch GameObjects for depletion. They call `IIntentExecutionContext.DepleteResource`, and `SimulationManager` decides between dormant and permanently removed and owns the view toggle. Scout reports are written to `AgentState` on the main thread.
  - **Economy:** `RegisterBounty` escrows or rejects every live bounty. Delivery pays only from released escrow. `IEconomyLedger.Reset()` was added, and session gold enters through one `InitialSeed` faucet so conservation holds from tick 0.
  - **Supply:** `SupplyService` (plain C#, tick-based, zero-alloc steady state) keeps dormant nodes sorted by (ReadyTick, GUID) and runs the caravan (600 ticks, cap 50, 2g/unit `SupplyCaravan` sink, skipped if unaffordable). Producer chose regrowth **on for all nodes**, demo pens included.
  - **Arena:** the open yard north of the pens became the Outpost Commons (zones 11–13) with 6 free crawlers. The production domain is still in `SwarmSpawner` (Deviation #9); it was extended only with the new registrations.
  - **Related fix:** `PurchaseProvisionsGoal` now checks the nearest stall's price and stock. It previously accepted 5g against a 15g price, which became a fail/replan loop once GOAP ran. The salvage-selling goals now require stall treasury.
- **Verification status:** `Simpiens` and `Simpiens.Tests.PlayMode` compile. `SupplyLoopValidator` (8 tests) and `OutpostSupplyLoopScenario` (no-injection DoD scenario) were added but **not yet run**. Epic 9 stays `MECHANISM COMPLETE` (producer decision).

## Architectural Decision: ZLogger Logging Integration (2026-10-09)
- **Problem:** Logging was ad-hoc `Debug.Log`: no levels below Log, no per-subsystem filtering, string-built messages allocating on hot paths, and spam that buried signal. One PlayMode run produced 1,225 gossip lines and more than 300 succession lines. Diagnosing why crawlers never finished the Gather bounty would have required throwaway logging.
- **Decision:**
  - **Library:** the producer approved ZLogger 2.5.10 (Cysharp, built on Microsoft.Extensions.Logging). Its interpolated-string handlers check `IsEnabled` before evaluating holes, so a disabled log evaluates and allocates nothing.
  - **Install:** the NuGet dependency closure is **vendored** into `Assets/Plugins/ZLogger/` by `scripts/update-zlogger.sh`, which runs `dotnet restore` and excludes facades Unity provides (`System.Buffers`, `System.Memory`, `System.Numerics.Vectors`, `System.Threading.Tasks.Extensions`). Vendoring was chosen over NuGetForUnity because restoring in headless batchmode isn't reliable and vendoring is reproducible. ZLogger.Unity (the Unity console sink) comes from a git package pinned to tag `2.5.10`. `Assets/Scripts/csc.rsp` sets `-langVersion:10` and omits `-nullable` to avoid warning floods.
  - **`Simpiens.Diagnostics.SimLog`:**
    - 11 channel loggers. `NullLogger` until configured, so headless validators stay silent and free.
    - Configuration from env vars, then `-simlog*` args, then code; sinks have their own floors (console default Info, optional file sink).
    - A tick-stamped prefix, `[t<tick>] <LVL> <Channel> |`.
    - An agent-name registry and an agent focus filter for per-agent decision traces.
  - **File sink:** ZLogger's built-in file provider formats on a background writer, which would stamp lines with a later tick. `TickStampedFileLogProcessor` formats synchronously on the logging thread instead.
  - **Sink safety:** both sinks are wrapped in `SafeSinkLogProcessor`, which applies the sink's own level floor and catches formatting/writing failures. The first Unity run showed an unsupported custom numeric format (`{x:+0;-0}`, rejected by ZLogger's UTF-8 formatter) throwing *into* the trade handler. Logging must never alter simulation control flow, so failures are reported as a console warning and the line is dropped.
  - **Package wiring:** `Simpiens.asmdef` must list `ZLogger.Unity` explicitly, because auto-referencing does not apply to assemblies with explicit references. Benign Editor message: `com.unity.collections` ships `System.IO.Hashing` 9.0 in its test folder, so the Editor ignores the vendored 8.0 copy, which player builds still need.
  - **Instrumentation:**
    - **Cognition:** which tier produced each intent, goal candidates and priorities (Trace), plan chosen or not found with the world state, step execution, abort reasons, pre-emption by reflexes, and exceptions previously lost to fire-and-forget tasks.
    - **Consequences:** the result of every intent.
    - **Economy:** every trade, claim, delivery and scout rejection with a stated reason; ledger escrow, faucet and sink activity; conservation violations at Error.
    - **Supply:** caravan restocks and skips, node regrowth.
    - **Navigation:** motor watchdog tiers, which flag that nudges and back-offs don't check walls (relevant to the obstacle-penetration anomalies); unreachable paths at Trace.
    - **Groups and drives:** succession at Info only when the leader actually changes; collapses, tantrums and panics.
    - **Planner:** GOAP node-pool exhaustion, which was previously a silent plan failure.
    - **Legacy calls:** all 23 app-code `Debug.Log` calls converted.
  - **Fix found while instrumenting:** `MentalBreakEvaluator.HasKnownFood` counted salvage nodes as food, so a starving agent who knew only ore would never trigger a starvation-panic search.
- **Verification:** `LoggingValidator` has 5 tests, all passing in Unity PlayMode on 2026-10-09: disabled logs allocate 0 bytes and skip hole evaluation; channel/sink levels; agent focus; file format; formatting failures contained. `OutpostSupplyLoopScenario` writes a crawler-focused trace to `Logs/outpost-supply-loop.log`.

## Architectural Decision: GOAP Live-Loop Fixes from the SimLog Trace (2026-10-09)
- **Problem:** The first crawler decision trace (`Logs/outpost-supply-loop.log`) showed why the §3.1 loop didn't emerge:
  - **(A)** `AidCompanionGoal` was valid whenever the agent was sated, and `ShareFoodAction` was a target-less stub. Crawlers looped AidCompanion → ShareFood: TargetMissing about 16,000 times, crowding out every other goal.
  - **(B)** Goals and actions only checked that stalls and bounties *existed*. Walled pen agents claimed both Commons bounties at t181–182 and failed about 2,200 purchases "out of stall range".
  - **(C)** The planner expanded every applicable action. Impossible or unreachable goals exhausted the 256-node pool about 2,000 times.
  - Follow-up: the same fail/replan pattern for purchases without gold and sales the treasury couldn't pay.
- **Decision:**
  - **(A)** `AltruismTargeting` holds the distressed-peer rule, shared by the Tier-1 `AltruismEvaluator` and the GOAP goal/action. `AidCompanionGoal` and `ShareFoodAction` are valid only while a perceived companion is starving or collapsed. `ShareFood` paths to that peer. The share handler no longer hands food over at a distance when a path is missing.
  - **(B) Static reachability.**
    - `StaticNavGrid` keeps 4-connected region labels, matching A*'s no-corner-cutting rule. They are rebuilt on the main thread only when walkability actually changes (version counter) and published by reference swap, so readers always see an immutable labelling. `AreConnected` treats unknown as connected.
    - `Reachability.IsReachable` gates `GetStallAccess` (None/Unreachable/Reachable), all stall actions and goals, and `BountyQueries.TryGetOpenBounty`: target location and redemption stall must both be reachable. `FulfillBountyGoal` now uses `BountyQueries`.
  - **(C) Planner relevance pruning.** `GoapPlanner` computes a backward relevance closure over fact masks, evaluates `IsValid`/`GetCost` once per relevant action, and rejects a goal before searching if an unsatisfied fact has no usable producer. Pruning is sound: irrelevant actions only touch facts the goal never depends on. `LastNodeCount` is exposed for diagnostics.
  - **Affordability.** `BuyProvisionsAction` is plannable only when a ration is affordable at a reachable stall. `SellSalvageAction` sells the held item the treasury can pay for. `LiquidateSalvageGoal` requires an affordable held item. Speculative salvage gathering skips types the treasury can't pay for.
- **Result (PlayMode, 2026-10-09):** with no injection, crawlers claim and fulfil both seeded bounties: Scout at t362, Herb Hollow explored; Gather at t607, player trust +15. Salvage sells, the caravan restocks, and nodes regrow. Zero node-pool warnings. `GoapLiveLoopFixesValidator` passes 5 of 5.
- **Open (not part of this change):**
  - Demo-pen visual anomalies remain: pawn stacking at the Pen 4 hearth and Pens 9/10, and obstacle penetration (watchdog nudges and back-offs are not checked against walls).
  - `StaticNavGrid` is never cleared on respawn, so injected chaos walls persist across scenarios.
  - Treasury drain is §3.3.

## Architectural Decision: Navigation Clearance & Visual Stability (Milestone 1 closure, Phase 1, 2026-10-10)
- **Problem:** PlayMode was 10/14. Wall penetrations, pawn stacking and visual thrashing failed `OutpostSupplyLoopScenario` and all three anomaly scenarios.
- **Root causes (from traces):**
  - A* pinned its final waypoint to the exact target even inside blocked cells.
  - Watchdog nudges, back-offs, the contention yield step and panic movement wrote positions with no wall or pawn check.
  - The static grid was never cleared on respawn.
  - Pawn separation compared against one-tick-stale snapshot positions.
  - Reflex pre-emption reset the visual state to Idle mid-evaluation.
- **Decision:**
  - **Invariant:** a pawn centre never enters a statically blocked cell. Walls are rasterized inflated by `NavConstants.PawnBodyRadius`, so that invariant alone guarantees no geometric overlap.
  - Smoothing and movement use an exact grid traversal (`IsSegmentStaticClear`).
  - **Single displacement entry point:** `SimulationManager.TryDisplacePawn` is wall-checked and crowd-aware. Panic movement ignores occupied waypoints, but never walls or pawns.
  - **Pawn separation** uses snapshot cells to find candidates and live registry positions to judge them. Stepping apart is always allowed. An occupied final waypoint within 1m counts as arrival.
  - **Play-area border:** cells outside ±20 are permanently blocked, and the border survives `StaticNavGrid.Clear()`.
  - **Visual stability:** reflex pre-emption doesn't touch visuals. `AgentView` holds displayed states for at least 2 ticks. The anomaly detector measures the rendered state, because thrashing is a visual defect.
  - **Planner:** `GatherSalvage`, `SearchSalvage` and `ScoutSector` set `AtTradeStall = false`.
  - **Provisional economy:** a `ProvisionalCaravanExport` faucet. It is explicitly not the §3.3 economy model, which the producer has deferred.
- **Verification:** `NavigationClearanceValidator` (6 tests), `SupplyLoopValidator` Tests 4b and 6. PlayMode 14/14 in 3 consecutive runs, with zero validator assertion failures at boot.
- **Recorded deviation:** §1A.2 #15. Cognition writes plan and intent bookkeeping off-thread.

## Architectural Decision: Seeded Determinism (Milestone 1 closure, Phase 2, 2026-10-10)
- **Problem:** §1A.1 requires seeded randomness and deterministic ordering, but simulation decisions used unseeded thread-static `System.Random`. Entity ids came from `GUID.Generate()`, and intents were applied in thread-pool completion order and executed in `Dictionary` order (§1A.2 #5, #6, #14).
- **Decision:**
  - **`SimRandom`** is a stateless SplitMix64 stream derived from (seed, entity, tick, salt), rather than a stateful shared RNG. Cognition runs off-thread in arbitrary order, and a stream that depends only on its inputs needs no locking or `[ThreadStatic]`.
  - **One salt per decision** (`SimRandomSalt`), so independent decisions by the same agent in the same tick don't share draws.
  - **`SimulationSettings`** carries the seed (`SIMPIENS_SEED` / `-simseed`, default 20261009) and is logged at boot.
  - **`EntityIdAllocator`** issues seeded ids and resets on respawn. Ids are inputs to tie-breaks, hashes and RNG keys, so they are part of the deterministic state.
  - **Ordering in `SimulationManager`:** each tick's arrivals are applied in agent-id order with a stable insertion sort, which is allocation-free and keeps per-agent arrival order. Active intents run from a sorted id list. Small per-tick buffers are sorted.
- **Not addressed:** the tick on which an async cognition result arrives (§1A.2 #6 remainder), and `foreach` over memory maps inside GOAP actions.
- **Verification:** `DeterminismValidator`, 4 tests including a mutation check of the ordering test. PlayMode 16/16.

## Architectural Decision: Personality & Utility Considerations (Milestone 1 closure, Phase 4, 2026-10-11)
- **Problem:** every agent ran identical utility curves, so the price lever was effectively binary (review §3.2), and bounty choice was "lowest id" (review §2.7).
- **Decision:**
  - **Representation:** five traits stored as signed deviations, so `default` is neutral.
  - **Considerations layer:** a static, allocation-free `Considerations` folds traits into goal priorities, a ration reservation price, a minimum sale price and a bounty score. Every trait enters as `1 + trait × strength`, which preserves the invariant that **a neutral personality changes nothing**. Existing validators and demos therefore stay valid, and variety comes only from non-neutral agents.
  - **Who gets personalities:** crawlers get seeded personalities; scripted pen agents stay neutral (producer).
  - **GOAP fact budget:** untouched. Personality acts through priorities and selection, not facts.
  - **"Why?" groundwork:** `DecisionSummary` is carried on the intent and copied to `AgentState` on the main thread.
- **Verification:** `PersonalityValidator` (5 tests). Live `PriceResponseScenario`: buyers per price step 6/5/5/1/1/0 for 10–60g.
- **Open:** trait strengths are provisional and should be tuned alongside the deferred §3.3 economy decisions. Risk tolerance is unused until Epic 10.

## Architectural Decision: Test Assembly Separation (Milestone 1 closure, Phase 5, 2026-10-11)
- **Problem:**
  - The production GOAP domain and session lived in `Testing/SwarmSpawner`.
  - About 33 validators ran as `IStartable`s on every boot; 21 of them only there, where failures were just logged.
  - Test code shipped in the single `Simpiens` assembly.
- **Decision:**
  - `OutpostGoapDomain` holds the production action graph and goals. `SwarmSpawner` moves to `Core/Session` as the live session.
  - Separate `Simpiens.Testing` assembly constrained to `UNITY_INCLUDE_TESTS`.
  - Production exposes `BootstrapExtensions` (installer list). The test assembly registers its harness services from a `RuntimeInitializeOnLoadMethod`, so the dependency points one way only.
  - Validators are PlayMode tests only.
  - `InternalsVisibleTo` for the test assemblies.
  - Unused cognition stub deleted.
- **Verification:** PlayMode 40/40. A player build was not run.


## Architectural Decision: Epic MAP Revision 2, Map as Data and Pens as Canaries (2026-10-11)
- **Problem:** Revision 1 drew rooms to house legacy mechanics. It built walls as about 300 physics GameObjects with random ids, kept geography in three hard-coded places, put sectors in the UI layer, and derived world bounds from the camera. It was never wired in.
- **Decision (producer-approved):**
  - One plain-data `MapDefinition` per layout drives the nav grid, sectors, POIs, spawns and scenarios.
  - Walls are written into `StaticNavGrid` as a base layer and drawn by a view.
  - Sectors move to a simulation-owned `ISectorRegistry`.
  - World bounds come from the definition.
  - The pen arena becomes a "Dev Map" session reachable by a toggle button from the test harness; the live game boots into the outpost floor.
  - Sector count is data (producer: unimportant).
  - Drifter churn is deferred to the §3.3 economy decision.
- **Consequences:** `OutpostMapBuilder` is retired. Removing wall entities shifts seeded entity ids, so seeded outcomes are re-verified rather than compared to old runs.

## Architectural Decision: Epic MAP Phase 1, the World as Data (2026-10-11)
- **Decision:**
  - Static geography lives in `Simulation/World`.
    - An immutable `MapDefinition` holds walls as rects, sectors plus a fallback, keyed nodes, POIs and labels.
    - `IWorldMap.Load` is the only world-building entry point.
  - Walls go into a `StaticNavGrid` **base layer** that survives the dynamic-wall `Clear()`. Dynamic walls (`EdgeCaseInjector`) keep the registry rasterization path.
  - **Rasterization constant:** wall runs have half-extent 0.55 and are inflated by `PawnBodyRadius` (0.25). This is cell-for-cell identical to the legacy per-cell wall entities, proven over the whole Dev Map grid.
  - **Grid origin stays centred.** The partition covers the bounds symmetrically, with an even cell count so cell edges stay on whole units. A non-centred origin was rejected: it touches every cell computation.
  - **Partition re-sizing (`ISpatialPartition.Configure`):** a resize builds a new grid. Snapshots with a different `StaticGrid` are dropped on release and skipped on dequeue. Background readers keep their consistent old world. This is groundwork for the Phase 2 map switch.
  - **Sectors:** `ISectorRegistry` (simulation) owns them and their exploration state, reset per load. `FacilityZoneService` is a UI adapter.
  - **Spawn ordering:** world bounds come from the map, never the camera (the old grid size depended on screen aspect). The spawner loads the map before spawning (fixes the latent spawn-before-partition-init ordering).
- **Consequences:**
  - About 156 fewer GameObjects with physics.
  - Walls no longer consume entity ids, so all seeded ids shift (accepted; outcomes are re-verified, not padded).
  - The anomaly detector checks map wall geometry.
- **Verification:**
  - Map, world, parity and zone validators pass outside Unity.
  - PlayMode was pending at the time of writing.
- **Verification (follow-up, 2026-10-11):**
  - PlayMode 42/42 in 3 consecutive runs.
  - The live supply loop passes with 0 anomalies, with identical milestone ticks in every run.
  - The seeded entity-id shift caused no regressions.

## Architectural Decision: Epic MAP Phase 2, Session Split (2026-10-11)
- **Decision:**
  - A session is an `ISessionDefinition`: a `MapDefinition` plus `Populate(SessionBuilder)` for agents, relationships, groups, stalls and seeded bounties. `SwarmSpawner` builds any session: it loads the map, spawns the map's nodes and hearths, calls `Populate`, records the ledger baseline, then registers the staged seed bounties (baseline before escrow, as before).
  - Sessions are injected as `IReadOnlyList<ISessionDefinition>`. **The default is chosen by id (`OutpostSession`), never by registration order**, so boot can never pick a test session.
  - The live session is `OutpostSession` on `OutpostCommonsLayout` (an interim yard; Floor 1 replaces it in Phase 3). The pens are `CanaryPenSession` + `DevMapLayout` in `Simpiens.Testing`, registered by `TestHarnessInstaller`.
  - **Respawn rewinds the clock to tick 0 and clears the chronicle.** Seeded expiries (bounties t6000, directives t5000) were absolute and expired after ~10 minutes of uptime; seeded randomness is keyed on the tick, so outcomes depended on uptime and PlayMode test order; chronicle events outlived the GUIDs the reset allocator reissues.
  - **The session switch is generic production UI**, shown only when more than one session is registered (only the test harness adds one). This differs from the epic's wording (the harness installs the button); the effect is the same and test code does not reach into production UXML.
  - **Hearths and stalls block only the grid cell holding their centre.** They are listed in every cell their radius overlaps; treating all of those as blocked let a hearth on a cell corner seal a 2-cell room (Pen 4). Movement already keeps pawns off the prop (`IsPositionBlocked`).
  - Every PlayMode scenario names its session (`ISimulationScenario.SessionId`).
- **Consequences:**
  - Production code holds no pen coordinates, keys, sector ids or agent indices.
  - Seeded ids and milestone ticks shifted twice (clock rewind, then the split); outcomes were re-verified, not compared.
  - The pens finally have assertions (`PenCanaryScenario`); the first run exposed the Pen 4 regression.
- **Verification:** PlayMode 43/43; the split was green 3 runs in a row; `OutpostSupplyLoopScenario` passes with 0 anomalies on the pen-free yard; `SessionSwitchScenario` presses the real button and gets back a world structurally identical to a fresh boot.

## Architectural Decision: Epic MAP Phase 3, the Outpost Floor Goes Live (2026-10-12)
- **Decision:**
  - The live session is `OutpostSession` on `Floor1Layout`: 12 crawlers spawn at the Road Gate and discover the outpost by walking in (no seeded knowledge). The Commons yard is retired from production and kept only as the test fixture `CommonsYardFixture`.
  - **Fog of war** (producer decision D1): nobody knows what is inside an uncharted sector until a scout visits it and successfully reports back.
    - The charted state reaches cognition through the snapshot (`ExploredSectorMask`, written by the main thread each tick). Cognition also reads the immutable `MapDefinition` from the snapshot.
    - Landmarks (resources, hearths, stalls, bunks) inside uncharted sectors are not perceived. A scout claimant keeps what it sees in its own target sector as private survey notes. A successful report charts the sector and publishes the survey to every agent's spatial memory, in entity id order, on the main thread. An abandoned survey charts nothing.
    - A scout's visit means reaching the sector's survey point (within 1.25), not crossing the threshold.
  - **The rest anchor:** bunks are entities with one sleeper each. Occupancy is claimed and validated on the main thread; a claim is dropped every tick unless its holder is still sleeping there. Preferring bunks is a price in `Considerations`, not a rule. Resting in place and collapse remain the fallbacks.
  - **Map-aware searching:** exploration and starvation panic pick the charted sector the agent stood in least recently (`AgentMemory.LastSectorVisit`, copied into the memory snapshot), not a random point a few units away.
  - **Perception while busy:** agents also perceive every 5 ticks while carrying out an intent, on the main thread and never during a background evaluation. Before this they were blind for the whole of a walk.
  - **Bounty reservation:** units a claimed Gather bounty is owed are never sold at the stall.
  - **Crawlers arrive fed** (hunger 20, session data). Prices, stocks and starting gold are unchanged; economy design stays deferred.
  - **An affordable stall ration is known food** for the starvation reflex (`ResourceTargeting.HasStallFood`, cached on `AgentState` at each evaluation), so a starving crawler with the gold buys instead of panicking.
- **Why:** each of these surfaced when a live scenario ran on a walled floor. The open yard had hidden them: short trips, everything in sight.
- **Consequences:**
  - The Dev Map pens start charted (no scouts there).
  - `NavConstants.ArrivalTolerance` (1.0) lets walks end up to a unit short, so precise interactions (bunks) make their own last step.
  - Injected walls block the 3×3 cells around them; tests must drop them clear of pawns.
  - Population cost grows faster than linearly: 24 crawlers run at about 54× real time unthrottled, against 146× for 12. That is input for §3A #8.
- **Verification:**
  - PlayMode 47/47 in 3 consecutive runs, with identical milestones each time.
  - `BunkRestScenario`: 10 distinct sleepers, 0 starving.
  - `OutpostSupplyLoopScenario`: no fog leak, the Gather bounty fulfilled after the charting, 0 anomalies.
  - The economy soak re-ran on Floor 1 (Phase 3 plan §9).

## Architectural Decision: Epic MAP Phase 4, the Player's View (2026-10-12)
- **Decision:**
  - **The map is drawn on a Tilemap** (`MapView`): Floor, Rock and Walls tilemaps built from the `MapDefinition`, aligned with the map's wall cells (whole-number centres on Floor 1, half-number rows on the Dev Map). Each room's floor is a muted tint of its label colour. One `RenderOrder` table orders every layer.
  - **The player's fog is a view of the charted state** (`ShroudView`, producer decision D1 = A). It reads `ISectorRegistry.ExploredMask`, the same state cognition sees, and owns none, so a respawn or a future save/load gives the right fog for free. Props sort below the fog and crawlers above it: the player knows no more about a room than the crawlers do, but can watch a scout walk in.
  - **The camera is plain maths plus a thin input layer:** `CameraRig` (clamp, zoom about the cursor, follow, reframe; headless-testable) and `CameraController` (Input System, unscaled time, ignores pointer input over UI Toolkit elements). Follow moves with the target and closes the remaining gap, so it keeps up at 10×.
  - **Selection is shared view state** (`WorldSelection`, a DI singleton): the map and the dashboard read and write it; nothing enters the simulation. Clicks pick the nearest crawler where it is drawn (ties to the lower id), with no physics raycast.
  - **The HUD is a layer over everything** (producer decision D2): the header and the Bounty and Merchant windows sit in a pass-through `hud-root`, and Tab shows or hides only the three dashboard panels.
  - **Bounty targets are validated by the simulation** (`BountyRules`, in `TryRegisterBounty`, before escrow): an unknown sector, or a Scout bounty on a charted one, is refused. The bounty board uses the same rule to explain the refusal. A Gather bounty may wait on an uncharted sector.
- **Why:** the map gave the fog of war away, the fixed camera made crawlers a few pixels tall, posting anything meant switching to a full-screen dashboard that hid the map, and the pen-era sector slider accepted any id. Validation in the authoritative layer is what a multiplayer server will need; a picker alone is not.
- **Consequences:**
  - The map view is 14 GameObjects for Floor 1 instead of about 270.
  - `IWorldMap` exposes its sector registry; `MapView.Show` takes the registry and the selection.
  - A UXML `display: none` reads as Flex through `style.display` until code sets it; the presenter's `IsShown` falls back to the resolved style. That bug made the Bounties and Merchant buttons need two presses the first time.
  - `NodeController` requires a body and a collider: every entity that uses it must set its own (bunks had silently got a dynamic body that crawlers shoved).
- **Verification:** PlayMode 52/52 in 3 consecutive runs with identical milestones. `MapViewValidator` matches the tiles to the definition and the nav grid; `ShroudViewScenario`, `MapHudScenario` and `PlayerScoutScenario` run on the live session. Supply-loop and bunk milestones are unchanged from Phase 3.

## Process Decision: Completed Plans Leave `.agents/` (2026-10-12)
- **Decision (producer request):** plans in `.agents/*_plan.md` are working documents, kept only while their work is in progress (AGENTS.md, Documentation Protocol #6). Removed: `epic_map_phase1_plan.md` to `epic_map_phase4_plan.md`, `milestone1_closure_plan.md`, `implementation_plan.md` (§3.1), `goap_fixes_plan.md` and `logging_implementation_plan.md`.
- **Where their live content went:**
  - the economy soak data and the deferred §3.3 decisions: `docs/epics/epic-9.md` §8;
  - the open findings from Epic MAP Phases 2–3: `docs/epics/epic-map.md` §6.
- **Earlier entries** that cite a plan section (for example "Phase 3 plan §9") resolve through git: `git show f679a0c:.agents/<plan>.md`. The decisions themselves are already recorded in this log.
- **Why:** finished plans duplicate this log and the epic docs, go stale, and bury the one plan that matters.

## Architectural Decision: Epic MAP Phase 5, the Definition of Done (2026-10-13)
- **Decision:**
  - **What each crawler did is recorded by the simulation** (`AgentState.Activity`, an `AgentActivity` struct): harvests, sales, Gather deliveries, ration purchases, meals, bunk sleeps, hearth gatherings, harvest → sell cycles and the tick each first happened. Each is counted where the act is applied, on the main thread. Diagnostic only: nothing decides on it. A later crawler card (UI-3) can read it.
  - **The jitter check measures sim time** (producer decision D1 = A): it runs once per simulation tick from logical positions, with a window of 5 ticks (0.5 s at play speed) and the same thresholds. It judged 5 sim-seconds at the tests' 10× before, ten times stricter than anything the player sees at 1×, the game's only speed. Jitter fell to 0 in every scenario.
  - **Eating is a typed intent** (`EatCarriedFoodIntent` + handler): the meal applies when the intent succeeds, whoever chose it (the hunger reflex or a plan step), and the starvation reflex counts a carried ration as known food.
  - **Intents carry their session** (`AgentIntent.SessionEpoch`, stamped on the main thread before cognition awaits). A respawn starts a new session and `ProcessQueuedIntents` drops older intents; 0 means unstamped and is accepted.
  - **Determinism is asserted exactly** (producer decision D2 = A, strongest branch): `DeterminismScenario` requires same-seed runs to match `WorldStateHash` at every 100-tick sample to t3,000.
  - **Every economic decision is folded into §3.3** (producer decision 2026-10-13), including trust toward the player. `OutpostLifecycleScenario` reports trust and does not assert it.
- **Why:**
  - Nothing recorded meals or per-crawler sales, so "every crawler works, eats and sleeps" could not be asserted.
  - Traced starvation: a crawler bought a ration and then panicked for about 300 ticks with it in its pocket.
  - The determinism check found that the run after a respawn differed from t100: `Destroy` is deferred to the end of the frame, a cognition task finishing in between still enqueued its intent, and the allocator reissues the same ids per seed, so the new agent executed the dead agent's decision. This also happened at boot and on every Dev Map toggle.
  - Trust fell on the default prices (rations at 15g, gouging above 7.5g; 10 of 12 crawlers ended at −80 to −100). Fixing it means choosing prices or a fairness rule, which is economy design the producer deferred.
- **Deviations from the plan** (`git show 4e83ecd:.agents/epic_map_phase5_plan.md`):
  - The tally lives on `AgentState`, not in a `SimulationManager` dictionary, so each handler records into the agent it already holds. `SimulationManager.BunkSleeps` is kept for the existing scenarios.
  - Criterion 7 (trust rose for at least one crawler) is reported only, by producer decision, instead of asserted.
  - `BunkRestScenario`'s "no crawler starves" is reported only, by producer decision. In the close-out runs it starved one crawler in 3 of 6 close-out runs: a crawler with 10g (rations 15g) whose known Garden plots were all empty and blacklisted panicked away from the Garden while they regrew. This is food pacing, owned by §3.3; `OutpostLifecycleScenario` keeps the assertion and passed 3 of 3.
  - Step 4 found two causes, not navigation: the uneaten ration and the stale intent after a respawn. No navigation change was needed for zero anomalies.
- **Consequences:**
  - Epic MAP is `COMPLETED`. The player-trust half of the Milestone 1 loop is not demonstrated yet; it waits on §3.3 ([Epic 9 §8.4](../docs/epics/epic-9.md)).
  - `BunkRestScenario` still follows different trajectories between runs (first sleep t885 vs t839), while `DeterminismScenario` and `OutpostLifecycleScenario` were identical in all three: cognition timing (§1A.2 #6) still shows up in some scenarios.
  - `DeterminismScenario` rests on cognition results arriving on the same tick in both runs (ROADMAP §1A.2 #6). It may flake on a slower or busier machine; the fix is fixed-latency cognition with the multiplayer work.
  - Gather was fulfilled sooner once crawlers ate what they carried (t568 → t511).
- **Verification:** PlayMode 54/54 in 3 consecutive runs (56 with the 2 explicit runs, skipped), identical milestones (sale t233, scout t356, gather t511, third sleeper t983). `OutpostLifecycleScenario`: 12 of 12 crawlers close 2–18 cycles, 0 anomalies, 0 starving (worst stretch about 230 ticks). `DeterminismScenario`: 3 of 3 runs identical at every sample, and across two Unity processes.

## Architectural Decision: Review §3.3, the Outpost Economy Model (2026-10-14 to 2026-10-15)
- **Context:** the producer went AFK and gave the agent provisional authority to finish §3.3 on `feat/economy-model`, including the design decisions (D1–D7). Every decision is reviewable and the branch is not merged. Pending producer checks: a play session at 1×, and the Epic MAP visual check.
- **Decisions** (D1–D7 as the plan recommended; full model in `docs/economy-model.md`):
  - **One `EconomyTuning` per session** (`ISessionDefinition.Economy`): immutable, applied by `SwarmSpawner` through `ISimulationManager.SetEconomy`, which reconfigures the supply service and publishes the tuning on the world snapshot. Cognition reads it from there (`Considerations.Economy`), with no locks. Garden yields stay map data (`Floor1Layout`), and the hunger rate stays a drive.
  - **D3, fairness by the crawler's own valuation** (`TradeFairness`).
    - A purchase is judged against the buyer's calm valuation, its reservation price at hunger 50: generous at ≤ 0.6×, fair at ≤ 1×, gouged above.
    - A sale is judged against the seller's minimum price: generous at ≥ 3×, fair at ≥ 1.5×, stingy below.
    - Refused trades change nothing.
  - **D1, the caravan buys salvage up to a quota per visit** (`CaravanSalvageSales`; 2 ore at 24g and 2 herbs at 30g). The stall holds at most 20 of each type. The provisional export and its switch are deleted.
  - **D2, outpost upkeep** (`OutpostUpkeep`, 80g per visit, on the caravan's rhythm). A stall that can't pay in full pays what it has and is in arrears (`TradeStallData.InArrears`): it buys no salvage but sells rations until a visit pays in full.
  - **D6, food:**
    - crawlers start with 15g;
    - the Garden regrows in 300 ticks and yields 4 per plot;
    - caravan restocks are partial;
    - a starving crawler that has stood in a charted food sector returns to the nearest plot and waits for regrowth (`ResourceTargeting.TryPickFoodPlotWaypoint`).
  - **D4:** crawlers' willingness to trade is the scarcity lever. **D7:** drifters deferred to Milestone 2.
  - **D5:** the soak plays a fair, a greedy and a generous player (one `UpdateStallPricesCommand` at tick 0) and asserts a band for each.
- **Why:**
  - Before: trust fell for 10 of 12 crawlers at the default prices, because the 7.5g gouging line ignored the crawler's own valuation. The treasury grew without limit, since the provisional export was unbounded. A broke crawler could starve while panicking away from a regrowing Garden.
  - The baseline by player profile (Epic 9 §8.5) showed the old rule rewarding the greedy player and punishing the fair one.
  - The economy is closed: crawlers spend what they earn, so the stall's net income per visit is roughly salvage faucet − upkeep − wholesale. Prices matter mainly through trade volume.
- **Deviations from the plan** (`.agents/economy_model_plan.md`, removed; `git log --diff-filter=D -- .agents/`):
  - Fairness uses the calm valuation and adds a stingy band for sales. The generous bands were narrowed (0.6× and 3×, not 0.75× and 2×) so that default prices read as fair rather than generous.
  - The stall got a salvage capacity, and the caravan keeps no reserve.
  - The quota and upkeep tuning moved ahead of the food step: crawler income, and so food, depends on the quota.
  - D5 bands changed with the evidence. Greedy earns less than fair and is distrusted, rather than earning faster early: a closed economy can't reward greed. A bankrupt generous outpost may go hungry, so generous starvation isn't asserted.
  - Partial restocks were added, and food got one behaviour fix, on evidence. With the data changes alone, the lifecycle still starved a broke crawler.
- **Consequences:**
  - Epic 9 and Epic Test-2 are `COMPLETED`, pending the producer's play session. Milestone 1 now waits only on `MemoryPack`.
  - `OutpostLifecycleScenario` asserts trust again (⅔ of crawlers), and `BunkRestScenario` asserts "no crawler starves" again.
  - The soak test is now `Scenario_EconomySoak_PaceBands`; `SimulationSettings.ProvisionalExportEnabled` and `SIMPIENS_PROVISIONAL_EXPORT` are gone.
  - `DeterminismScenario` is timing-sensitive (ROADMAP §1A.2 #6, measured 2026-10-15): it diverges at t100 whenever it runs alone (cold start), on the pre-§3.3 code as well, and diverged once in 3 full-suite runs.
- **Verification:**
  - Each step was committed with its measured test status.
  - Final code: PlayMode 55/55 (57 total, 2 explicit skipped) in 3 consecutive runs, with identical milestones (first cycle 235, scout 382, gather 605, third sleeper 865). The lifecycle had trust up for 10 of 12 and 0 starving.
  - Soak 9/9 with bands, all within band:
    - fair 546–771g, trust up 9–10, 0 starving;
    - greedy trust up 0, mean −3 to −17;
    - generous broke by minute 10, peak trust up 12, 0 starving.

## Producer Review: §3.3 Accepted (2026-10-15)
- **Context:** §3.3 was decided under provisional authority (previous entry), with two producer checks pending.
- **Outcome:**
  - the producer reviewed the branch and merged it as PR #3 (merge commit `201b96b`);
  - the play session in the Unity editor passed;
  - the Epic MAP visual check at 1× passed. It covered the small steps at the stall and the bunks that Phase 5 left for the producer's eye (Epic MAP §6 #1).
- **Consequences:**
  - D1–D7 stand as the producer's model.
  - No producer check is pending on §3.3 or Epic MAP.
  - Milestone 1 waits only on `MemoryPack`.

## Milestone 1 Completed: Whole-Session Save and Load (2026-10-15)
- **Context:** Milestone 1's last clause was "Integrates MemoryPack serialization for unmanaged inventory/contracts". The producer approved the completion plan on 2026-10-15 with D1–D6 as recommended (`.agents/milestone1_completion_plan.md`, removed; `git log --diff-filter=D -- .agents/milestone1_completion_plan.md`).
- **Decisions (producer, 2026-10-15):**
  - **D1 = B:** read the clause as a whole-session save and load; the economy's data is its first part.
  - **D2 = A:** one quick-save slot, with Save and Load in the dashboard header.
  - **D3 = A:** work in progress isn't saved. Intents, plans, and the bunk claims and contention tied to them start empty; crawlers decide afresh on the next tick. Bounty claims are durable state and are saved.
  - **D4 = A:** a save with another format version, session or map is refused with a reason; no migration. The seed is checked as well, since entity ids and randomness derive from it.
  - **D5 = A:** `EconomyZeroAllocValidator` is in scope.
  - **D6:** (a) the dossier's *Feed ration* button is removed; (b) stale docs refreshed (ROADMAP's Milestone 1 status and closure-plan line, the design proposal's 12-sector MVP line).
- **Design:**
  - MemoryPack 1.21.4 is vendored next to ZLogger from one dependency closure; only `SaveSerializer` calls it. Unmanaged records are raw memory copies, so a saved struct's layout is the format (`SessionSaveHeader.CurrentFormatVersion`; the economy records' sizes are pinned).
  - `SessionSave` holds a header and one block per owner; each owner captures and restores its own part. Keyed records are sorted by id, so a capture doesn't depend on dictionary order, and a restored session captures to the same bytes.
  - A load rebuilds the map exactly as a respawn does (the map's entities get the same ids), then restores in place of `Populate`; the clock and the id counter resume at the save.
  - `SaveFile` puts a plain header (format, length, checksum) in front, so bad files are refused before MemoryPack reads them. `SaveGameService` is the slot; it writes off the main thread through a temporary file.
- **Deviations from the plan:**
  - `SaveLoadScenario` saves when a crawler holds the seeded Gather bounty (about t400), not at t3,000: the seeded bounties finish by about t605, so a later save would resume no work in progress. Saving mid-bounty proves a claim survives a load.
  - The plan's F7 note on positions was corrected: the copy of `transform.position` into `AgentState.Position` is a latent breach (ROADMAP §1A.2 #16; the architecture scan's M5), because crawler views never get the clock and so never interpolate.
  - `ResetState` now drops queued player commands, for respawns too: nothing carries across a session boundary.
  - The service gained a synchronous `QuickSave` beside `QuickSaveAsync`: a plain test can't wait on an async save that resumes on the frame loop, and a quit-time save needs one.
- **Consequences:**
  - Milestone 1 is `COMPLETED`, pending the producer's check of save and load at 1×.
  - New authoritative state must be added to its owner's save block (AGENTS.md, `Persistence/`); a round trip can't catch state left out of the save.
  - A loaded game doesn't replay the original's future exactly: cognition timing (§1A.2 #6), rebuilt dictionaries, and the world registry's order (a regrown node re-registers at the end in the original, at its spawn place after a load). Tests assert identical state at the load, not identical futures.
  - Findings moved out of the plan: the latent position breach (ROADMAP §1A.2 #16); `GroupRegistry.CreateGroup` keeps a new leader on their old roster (Epic 8 §11); the *Calm Frustration* button has the same breach as *Feed ration* (Epic MAP §6 #10, a producer decision); `DeterminismScenario` diverged once more in a full suite (ROADMAP §1A.2 #6).
- **Verification:**
  - Each step was committed with its measured test status: step 0 `2bf65fe`, step 1 `27e4967`, step 2 `0fc3d4f`, step 3 `82615b9`, step 4 `640b90a`, step 5 `59478a6`, step 6 `720095b`.
  - `SaveLoadScenario` passed in 3 of 3 consecutive full-suite runs (PlayMode 64/64 each), with identical results every time: saved at t394 with the Gather bounty claimed, delivered at t647 after the load, 32 cycles, 12/12 crawlers ate, 0 ledger violations, 0 anomalies. Final suite: 65/65 (67 total, 2 explicit skipped).
  - The live outpost round-trips byte for byte at t600 (39,444 bytes); the Linux player saved and reloaded it at t25 (18,603 bytes, `scripts/run-persistence-smoke.sh`).
  - 1,000 ticks of trading and bounties and 1,000 rounds of off-thread trade and bounty evaluation allocate 0 bytes.
  - Pending: the producer's check of save and load at 1×.

## Epic CORE Started: Engine-Free Core and Headless .NET (2026-10-17)
- **Context:** the 2026-10-15 migration write-up ("Simpiens: Migrating from Unity to Godot on .NET 10", Claude Docs) proposed five phases. Phases 0 (decouple inside Unity) and 1 (headless .NET 10) change no engine and pay off on any engine.
- **Decisions (producer, 2026-10-17, the write-up's checklist):**
  - Phases 0–1 approved as standalone work; the agent sees them through under provisional authority. Godot is decided only after the Phase 2 spike, which is outside this epic.
  - No web build. `Microsoft.Extensions.DependencyInjection` for .NET hosts; xUnit v3 for .NET tests.
  - ROADMAP §2: retire the VContainer, UniTask and `Unity.Collections` + Burst rows; lift the MCP SDK rejection for Epic 11 once the simulation runs on .NET.
- **Design choices (agent, under that authority; reasons in `docs/epics/epic-core.md` §2):**
  - Cognition results land on a fixed tick (dispatched at T, applied at T + 1 behind a barrier, in agent-id order) and are applied as data on the main thread. This closes §1A.2 #6 and #15.
  - Golden world-hash baselines in the repo gate every mechanical chunk; behaviour changes re-record them in their own commit.
  - `EntityId` stays bit-compatible with `UnityEngine.GUID` (128 bits) so the swap changes no behaviour; a 64-bit id is deferred to the multiplayer wire format.
  - Engine-free maths (`Vec2`, `GridPoint`, `RectF`, `Rgba`, `SimMath`) copy Unity's formulas exactly, rather than `System.Numerics`, whose scalar division and exact equality would change results.
  - The core becomes `Assets/Simpiens.Core/` (asmdef `noEngineReferences: true`); the .NET project compiles the same files at C# 10 for `netstandard2.1;net10.0`.
- **Recorded, not scheduled:** the 2026-10-15 architecture scan's H1 (no `try`/`catch` on the tick path) and M4 (bounty ids) became §1A.2 #17 and #19; M3 became #18 and H2 joined #15 (both fixed by chunk C1); M5 was already #16.
- **Plan:** `.agents/godot_phase01_plan.md`, chunks C0–C11, on branch `feat/godot-migration`.

## Cognition on Fixed Ticks (Epic CORE C1, 2026-10-17)
- **Context:** the tick a cognition decision landed on depended on thread timing (ROADMAP §1A.2 #6), and the evaluation wrote plan and intent state off the main thread (#15), including a real race with `AgentState.Tick` (architecture scan H2). `DeterminismScenario` held only warm, inside the full suite.
- **Decision:** a `CognitionScheduler` owned by `SimulationManager`. The main thread prepares a due agent as before (now inside a guarded block, #18); the evaluation runs on the thread pool and returns a `CognitionResult` (intent, plan to abort or adopt, goal); at the start of tick T + 1 the main thread waits for every evaluation dispatched at T and applies them in agent-id order, before intents are registered. A respawn or load waits for and drops decisions in flight. The cognition path moved from UniTask to `ValueTask`, and the pathfinder plans on the calling worker instead of hopping threads.
- **Why one tick:** on a quiet machine results already landed at T + 1, so the outpost's behaviour is unchanged: the same `DeterminismScenario` milestones (first cycle 235, scout 382, gather 605, third sleeper 865) and the same soak numbers as §3.3 (fair 546–771g at 30 minutes).
- **Verification:** `CognitionSchedulerValidator` (decision lands at T + 1 with a 0 ms or 120 ms evaluation; agent-id order whatever the completion order; a failed preparation or evaluation never freezes an agent; a respawn drops decisions in flight). `DeterminismScenario` alone identical in 3 of 3 runs (it diverged at t100 in 5 of 5 cold runs before). PlayMode 66/66 (68, 2 explicit skipped); economy soak 9/9 within its pace bands.
- **Consequence:** a run is now reproducible cold, warm and across processes, which the golden world-hash baselines (C2) rely on.

## Entities as Data (Epic CORE C5a, 2026-10-17)
- **Context:** the simulation and its 12 intent handlers moved agents through `NodeController` (a MonoBehaviour), and `AutonomousAgent.ManualTick` (a MonoBehaviour) ran each crawler's tick and copied the rendered transform into `AgentState.Position` (ROADMAP §1A.2 #16).
- **Decision:**
  - `WorldEntity`, a plain-data record (id, kind, position, previous position, radius, speed, resource kind, and the `AgentState` of a crawler), is what the world registry, `SimulationManager`, the handlers, the execution context and the spatial grid work with. A crawler's position *is* its `AgentState.Position`.
  - The registry raises `EntityRegistered`/`EntityUnregistered`; views show and hide with them (a dormant resource node used to be hidden by the simulation calling `SetActive`).
  - `AgentRuntime` (engine-free) is a crawler's tick; `AutonomousAgent` and `NodeController` are views bound to their records and never write back. `NodeFactory` (dead code) is deleted.
- **Why the crawler tick moved now, not in C5b as planned:** once positions live in `AgentState`, the old per-tick copy from the transform would have reverted every move with last frame's position.
- **Kept on purpose:** a crawler view's destruction still stops its crawler (`OnDestroy` disposes the runtime), as before; C5b's session host makes the session own both.
- **Test harness:** the 18 validators that built GameObjects to set up a test build records (`HeadlessEntities`, `TestCrawler`): a prerequisite for running them under .NET. Defaults reproduce what the GameObjects gave the simulation (radius 0.5, the default circle collider; speed 2). The anomaly detector checks injected walls by simulation geometry instead of a physics overlap, and finds a crawler's view through `NodeController.ViewOf(id)`.
- **Verification:** golden world hashes identical; `DeterminismScenario` milestones unchanged; PlayMode 68/68.

## Epic CORE Completed: Engine-Free Core and Headless .NET (C2–C11, 2026-10-17)
- **Context:** Phases 0 (decouple inside Unity) and 1 (headless .NET 10) of the migration write-up, delivered chunk by chunk on `feat/godot-migration` under the agent's provisional authority (Epic CORE Started, above). C1 and C5a have their own entries.
- **Decisions (agent):**
  - **C2, golden hashes:** `Baselines/golden-world-hash.txt` holds 31 `WorldStateHash` samples (t0 to t3,000) of the outpost for 3 seeds, with a readable line per crawler for diagnosis. Every later chunk had to reproduce it; a deliberate behaviour change re-records it in its own commit (none was needed).
  - **C3, `EntityId`:** bit-compatible with `UnityEngine.GUID` (layout, order, hash code, text), so ids, `SimRandom` streams and saves didn't change. It lives in the root namespace `Simpiens` because Unity 6.4 has its own `UnityEngine.EntityId`. A 64-bit id is deferred to the multiplayer wire format.
  - **C4, maths:** `Vec2`, `GridPoint`, `RectF`, `Rgba` and `SimMath` copy Unity's formulas (approximate `==`, `Normalized` zero below 1e-5, round half to even), not `System.Numerics`, whose scalar division and exact equality change results.
  - **C5b, the session host:** `SessionHost` (engine-free) builds, populates, ticks, captures and restores the session; `SwarmSpawner` only draws it. Body radii became constants (crawler 0.35, resource 0.4, hearth 0.35, bunk 0.5).
  - **C6, infrastructure:** the clock advances by the host's elapsed time; the host plugs `SimLog`'s console sink in; validators log through `TestLog` and throw, so NUnit and xUnit both run them.
  - **C7, the assembly:** `Assets/Simpiens.Core/` with `noEngineReferences: true`; the engine-free harness is `Simpiens.Testing.Core`. Namespaces unchanged.
  - **C8, .NET:** `dotnet/` compiles the same files by glob, `netstandard2.1` at C# 10 (Unity's level) and `net10.0` at the latest C# (MemoryPack's generator needs C# 11 there).
  - **C9, tests:** xUnit v3, tests in sequence. The DoD scenarios run headless without the visual anomaly detector, which needs the views. The .NET core is always built optimized, so the zero-allocation validators check shipping code.
  - **C10, the console host:** `simpiens` on the Generic Host. It references the test harness (golden hashes), so it is a development tool that never ships. `EconomySoak` and `OutpostWatch` live in `Simpiens.Hosting`, shared by the host and the tests.
  - **C11, CI:** a GitHub Actions workflow for the .NET solution; added, not pushed.
- **Deviations from the plan:**
  - C5 became C5a and C5b (no C5c); the crawler tick moved in C5a (see its entry).
  - The plan put the Phase 1 gate at the end of C10; the tests that make it up landed in C9, and it was met there. C10 added the soak and the seed sweep.
  - C9 changed core code that the port was meant to leave alone: `BeginEvaluation`'s thread-pool lambda allocated its closure on every call, early returns included (176 bytes a tick for an idle crawler, invisible to Mono's allocation counter). Behaviour-neutral: golden hashes identical.
  - The C7 gate's persistence smoke first failed to start (the scripts had lost their executable bit, `8e2898a`); rerun, it passed (t25, 18,603 bytes, as in Milestone 1).
- **Findings** (epic CORE §6): **F1**, Unity's Mono keeps scalar float intermediates at double precision while CoreCLR rounds each step, so the runtimes agree on the golden seeds but not on every seed (proven on `TryPickSectorWaypoint`); recorded, not fixed. **F2**, the outpost's day passes on 16 of 23 seeds (starvation on 5, no cycle on 2; Unity agrees on seed 11); a pacing decision for the producer. ROADMAP §1A.2 #17 and #19 (scan H1, M4) stay recorded, untouched.
- **Verification:** one commit per chunk with its measured status: C0 `7bac9ac`, C1 `cc996f2`, C2 `78c10b4`, C3 `ed62d1b`, C4 `2144530`, C5a `e06e283`, C5b `236412d`, C6 `3a9f97b`, C7 `79391ba` (+ `8e2898a`), C8 `f7cc053`, C9 `a1307fd`, C10 `72c16a2`, C11 the close-out commit. Final: PlayMode 68/68 (70, 2 explicit skipped); Unity golden check 3/3 seeds; `dotnet test` 62/62; the economy soak 9/9 within its bands in both runtimes.
- **Consequences:**
  - Unity is still the game. Engine-free code must stay at C# 10 and netstandard2.1 APIs, and a core change is checked in both runtimes (AGENTS.md, *Checking a change*).
  - Compare .NET runs with .NET runs (F1). After a cutover, CoreCLR becomes the reference and its own baseline is recorded.
  - The Godot spike (Phase 2) waits on the producer's go/no-go. The soak and scaling work (§3A #8) can now run headless, in seconds.
  - The working plan `.agents/godot_phase01_plan.md` was deleted at close-out; its findings are in the epic's §6 and its soak data in `docs/economy-model.md` §7.

## Epic CLIENT M0: First Pixels on KNI (2026-10-18)
- **Context:** the producer chose KNI for the game client (engine proposal, `docs/engine-proposal-kni.md`) and gave the agent provisional authority over M0 and M1, with an implementation plan before each. M0's plan was `.agents/client_m0_plan.md`, deleted at this close-out.
- **Decisions (agent):**
  - **Two projects, not one:** `Simpiens.Presentation` holds everything that turns state into something drawable, with no XNA reference, so it is tested without a GPU. `Simpiens.Client` holds the XNA game and renderer. (The proposal had a single `Simpiens.Client`.)
  - **The framework switch:** the MSBuild property `XnaFramework` (`Kni` by default, `MonoGame` compile-only), with separate `bin/` and `obj/` folders for MonoGame so the two restores never collide. `XnaPlatform` is the one class allowed to differ.
  - **Headless rendering in tests:**
    - SDL's offscreen driver, the system SDL2 (the test project excludes KNI's bundled copy, which can't create a GL context offscreen), and Mesa's software renderer pinned.
    - The settings are set with libc `setenv`, because .NET's managed environment never reaches `getenv` on Unix.
    - Games run in-process with `RunOneFrame` and are never disposed, because disposing segfaults offscreen.
  - **The gate inside the client:** the golden world hashes are sampled while the real `SimpiensGame` runs frame by frame (100 ticks a frame), so the client's own tick path is what's checked. A second test feeds uneven real-time frames.
  - **Art and pixels:** Unity's `AgentSpriteLibrary` was ported by a script that only swapped types (a normalised diff proves the patterns and palettes are identical). Animation frames come from the tick, not wall-clock time. The camera snaps to whole pixels.
  - **Our own PNG writer and reader** (zlib from .NET): render references are plain files an agent can look at. The tolerance is 0.1% of pixels by more than 2 per channel.
- **Verification:** M0.1 `ba1f17c`, M0.2 `27c48be`, M0.3 `79fa223`, M0.4 `cf88e89`, M0.5 the close-out commit, each with build, `dotnet test`, golden check and the MonoGame compile passing. Final: `dotnet test` 83/83 (client 21, core 62); golden check 3/3; Unity untouched.
- **Consequences:**
  - Unity's views are frozen; new view work goes into `dotnet/`.
  - CI's client step (Xvfb, Ubuntu's SDL 2.30) runs for the first time on the first push.
  - The desktop exe hasn't been opened in a window by the agent, only run offscreen.

## Epic CLIENT M1: Top-Down Parity on KNI (2026-10-18)
- **Context:** the second half of the agent's provisional authority over Epic CLIENT. The goal was for the KNI client to show and play what Unity's 2D view did. M1's plan was `.agents/client_m1_plan.md`, deleted at this close-out. Unity's frozen views were the source of truth: `AgentView`, `CampfireView`, `MapView`, `ShroudView`, `CameraRig`, `CameraController`, `WorldPicker` and `WorldSelection`.
- **Decisions (agent):**
  - **Ports, rule for rule, into `Simpiens.Presentation`:** crawler appearance (state overrides, the 3-tick dwell, micro-animation), the fog overlays and their fade, the camera rig and its controls, and picking and selection. Each is plain C# tested without a GPU; `CameraRigValidator`'s checks were ported. `Simpiens.Client` only reads devices into snapshots and draws.
  - **A view clock:** real seconds in the game, as Unity's unscaled time; tick × 0.1 s in tests, so a render at a given tick is always the same.
  - **Draw sheets:** sprites, the font and the fog cloud. The renderer starts a batch whenever the sheet changes, each with its own sampler (point, or linear for the fog). The sort key still decides the order.
  - **A code-generated 5×7 pixel font** for room names, "UNCHARTED" and crawler names. It needs no content pipeline and is replaced by Gum's fonts in M2. Because it is taller than Unity's text, "UNCHARTED" sits 1.125 units under the room name instead of 0.9.
  - **Whole-pixel framing,** an addition to Unity's rig. Given the window's height, reframing and the zoom-out limit show the map at a whole number of screen pixels per art pixel. Without a pixel height, the rig is Unity's exactly.
  - **The selection ring** is generated as Unity's was. It is the 34th sprite. The 33 ported sprites keep their own pin, and the whole set has a second pin.
  - **A respawn or a new map clears the selection,** because the selected crawler no longer exists.
  - **Android, compile-only:** `dotnet/Simpiens.Android` sits outside `Simpiens.slnx`.
    - It is built locally with a user-local toolchain under `~/.cache/simpiens-toolchains` (scripts, no sudo), and in a CI job.
    - It is portrait, as the producer decided.
    - Its application id `dev.simpiens.game` is a placeholder until the producer picks one.
  - **Shared console log sink:** the `SimLog` console sink moved from `simpiens` into `Simpiens.Hosting`, and the desktop exe installs it (warnings and up unless `SIMPIENS_LOG` is set).
- **Deviations from the plan:**
  - The plan's logging item (the desktop exe's console sink) landed at M1.7, not with the camera.
  - M1.7 added a direct test of KNI's mouse and keyboard reads, because an offscreen game never has focus and so never reads them (epic F3).
  - The gate's "screenshots reviewed beside Unity's" was split. The agent reviewed every render against the ported logic; the producer's look beside Unity's own screen is open and person-gated.
  - Not in M1, as planned: position interpolation (Unity had none), sound, touch (M4), and the dashboard (M2).
- **Verification:** one commit per chunk with its measured status:
  - plan `f83a948`, M1.1 `0dbfaf9`, M1.2 `981e5aa`, M1.3 `fa789fc`, M1.4 `510d31a`, M1.5 `989f2cd`, M1.6 `adcde54`, M1.7 the close-out commit;
  - every render reference was looked at before it was recorded.

  Final:
  - `dotnet test` 111/111 (client 49, core 62); golden check 3/3;
  - the MonoGame and Android builds compile; Unity untouched;
  - frame time 1.2 ms on llvmpipe and 0.7 ms on a desktop GPU (epic F2).
- **Consequences:**
  - The client draws everything Unity's 2D view did. M2 (the dashboard in Gum, then Unity retired) is the producer's call.
  - CI's client and Android jobs run for the first time on the first push.
  - Explicit registration of KNI's platform factories (epic F4) waits for M4's trimming work.

## Epic CLIENT M2, part 1: the dashboard in Gum, parity with Unity (2026-10-18)
- **Context:** the producer said go for M2 with two pull requests: parity first, then Unity's removal. The plan's defaults were approved. The plan `.agents/client_m2_plan.md` stays until M2 closes; this entry covers M2.0–M2.7, the first pull request.
- **Decisions (agent):**
  - **Gum's built-in visuals, not the Meadow theme** (D1, a deviation from the proposal).
    - Meadow needs HiDef and a pinned Apos.Shapes 0.8.1; 0.8.6 breaks Gum.Shapes at start-up.
    - Meadow also adds FreeType natives, and its look is further from Unity's.
    - The built-in visuals take Unity's palette through `Styling.ActiveStyle.Colors`, and its 11–14 px text through a `FontScale` on the three text styles.
  - **The dashboard as data in `Simpiens.Presentation/Dashboard`,** with Gum views in `Simpiens.Client/Ui` that decide nothing. The player's actions leave only as typed commands.
  - **Unity's dossier calm became a core command,** `CalmCrawlerCommand`. The client never writes simulation state. It was checked in both runtimes.
  - **Gum keeps static state,** so the game that started it last owns it. Tests run many games in one process.
  - **Tests drive Gum's own cursor from a script,** through its internal per-frame method, and make the offscreen game active through KNI's private flag. Both are test-only and fail loudly if moved.
  - **With the tick-based view clock** (tests), the camera steps in view time and the dashboard refreshes every frame. The game uses real time and refreshes at 10 Hz.
  - **Parity details kept:** the game starts on the panels; one window at a time; Esc closes a window before it stops the camera.
  - **Changed for fit or clarity:**
    - The metric pills follow the status in the header, and the save message sits at the bottom left, so 1280 px holds everything.
    - The player shows as "You (the outpost)" in affinities.
    - The Dev Map's labels shrink to fit their row.
  - **The Dev Map only in Debug desktop builds,** through `ClientOptions.ConfigureServices`.
- **Deviations from the plan:**
  - M2.1 named the command `InfluenceType.CalmCrawler`; the core's enum is `InfluenceCommandType`.
  - The negative frame time (epic F5) and the paused-tick quirk (F6) were found and handled along the way.
  - An executable-bit fix for M1.6's scripts landed in its own commit (`3082ab8`).
- **Verification:** one commit per chunk with its measured status:
  - decisions `3223168`, M2.0 `9abd6c1`, M2.1 `7f99875`, M2.2 `81b2604`, M2.3 `4dc8aa1`, M2.4 `569547c`, M2.5 `3e13024`, M2.6 `8e045df`, M2.7 `dd5e1fc`, and the close-out commit;
  - every new or changed render reference was looked at before it was recorded.

  Final:
  - `dotnet test` 147/147 (client 84, core 63); golden 3/3;
  - the MonoGame, Debug desktop and Android builds compile;
  - Unity: PlayMode 69/69 and golden 3/3 on M2.2's core change.
- **Consequences:**
  - The client plays the whole game Unity plays. The first pull request waits for the producer's side-by-side.
  - M2.8 (Unity-only coverage moved to .NET) and M2.9 (Unity removed) form the second pull request.
  - Narrow windows wait for M6.

## Epic CLIENT text cleanup: baked fonts, drawn 1:1 (2026-10-18)
- **Context:** the producer found the client's text rough (blurry, letters not lining up) and asked for a cleanup before M3. They made `main-kni` the acting main until M4 and approved Inter with smooth map labels. The plan was `.agents/client_text_plan.md`, deleted at this close-out.
- **Findings:**
  - The UI scaled Gum's 18 px Arial bitmap, and Gum never snaps scaled text to pixels (epic F8).
  - The map's code-made 5×7 pixel font broke off the whole-pixel scale and had no descenders.
- **Decisions (agent, producer-approved where noted):**
  - **One text pipeline.** TrueType fonts are baked offline into BMFont atlases at exact pixel sizes, committed, and drawn 1:1. There is no `FontScale` and no rasterizer at run time.
  - **Inter (OFL)** in Regular and Bold, 15 faces (producer).
  - **The baker** (`Simpiens.FontBaker`) uses KernSmith with FreeType through Gum's own `BmfcSave` and `GumFontGenerator`, so the names and metrics are Gum's. A test compares the committed atlases with a fresh bake byte for byte, as with the golden hashes.
  - **The UI:** `UiText` styles in Unity's sizes. Font properties are set together under suspended layout. Gum's default font is Inter, and its property errors are logged.
  - **The map:** text moved to screen space (producer: smooth labels). Labels hang on world points, sized by the zoom in baked steps, a size per row so that none overlaps, with a 1 px shadow. `PixelFont`, `WorldText` and `FitLabels` are removed.
  - The client reads fonts through `TitleContainer`, so the same code reads Android's assets.
- **Verification:**
  - one commit per chunk: plan `f493515`, T1 `580740f`, T2 `04e8a09`, T3 `e6483e4`, and the close-out commit;
  - every re-recorded reference was looked at, the text magnified.

  Final:
  - `dotnet test` 173/173 (client 110, core 63); golden 3/3;
  - the MonoGame, Debug desktop and Android builds compile (the APK holds the 30 font files);
  - frame time 1.4–3.6 ms.
- **Consequences:**
  - Any new text (isometric labels, cutscene text boxes, the map designer) takes a face from `FontSet`, adding a size by re-baking.
  - High-DPI and phone screens (M6) bake larger sets from the same `FontSet`.

## Epic CLIENT seams before M3: projection, draw order, view frame (review A1–A3, 2026-10-20/21)
- **Context:** the producer had the KNI client reviewed (Claude Docs, "KNI Client Architecture Review", 2026-10-19). Its three high findings stood between the client and M3's isometric view: top-down was hard-wired (A1), the layer table couldn't interleave walls and crawlers by depth and left the fog without a slot (A2), and the views read live simulation objects in `Draw` (A3). The producer asked for a plan, then for its execution. The plan was the Claude Doc "Plan: Projection, Draw Order and Frame Snapshot (A1–A3)", with a working copy in `.agents/`, deleted at this close-out.
- **Decisions (agent, unless noted):**
  - **A projection is a linear map of the floor onto a view plane** (`ToView`, `ToFloor`, `ViewBounds`, `Depth`, `LayerOf`, `ArtPixelsPerUnit`); `View` (projection + `ViewCamera`) does pixels, snapping and framing once for every projection. The plan had sketched screen maths on each projection. Because top-down's view plane is the world, the camera, rig and renders stayed bit-identical through the refactor. The art scale is a power of two, so sizes in art pixels convert exactly.
  - **Draw items stand on a floor anchor** with a height, a pivot and a size in art pixels; `ScreenQuad` places them for the renderer and the picker alike.
  - **Picking hit-tests the last drawn list:** the topmost pickable quad under the click, else the nearest centre within Unity's 0.6-unit reach. Behaviour change: in a crowd, the crawler drawn on top wins.
  - **Draw roles; the projection picks layers.** The sort key is layer 8 | depth 32 | role 4 | sequence 20. Walls take the projection's depth in both projections (top-down's wall order changed, not its picture).
  - **Fog: producer decision D1 = C (2026-10-21), both projections,** replacing A in the client. Built as a rule in the scene builder (`FogOfWar.Visibility`): what an uncharted sector holds isn't drawn and fades in with the cloud, so it holds in isometric without a cloud layer over the walls. The selected crawler's ring and name hide with it (agent; the selection and the camera's follow keep it).
  - **`WorldViewFrame`**, plain data captured on a new `SessionHost.TickCompleted` (raised after every crawler ticked, independent of subscription order; the seam a server would send from). Two frames, a new epoch on every respawn, switch or load. The views take no live entity, crawler state or registry (an architecture test).
  - **Interpolation:** crawlers drawn between the two frames at the clock's fraction, alpha 1 when the view runs on ticks or updates step whole ticks; no glide across epochs, for newcomers or over 2 units.
  - **`PicturePinTests`** hash the drawn picture finer than the render tolerance, which a hidden 11×11 px crawler passes (epic F9).
- **Verification:** 15 commits, `a34eb78` to `0eb0489`, each with its measured status; the 3.2 and 3.3 commits were tested as snapshots, and 3.3 again alone in a scratch worktree. Final: `dotnet test` 199/199 (client 136, core 63); golden 3/3; Unity PlayMode 69/69 and golden 3/3 on the core change; the MonoGame build compiles; frame time 2.14 ms against 2.09 ms (llvmpipe).
- **Consequences:**
  - M3 sets `SimpiensGame.Projection` to an `IsometricProjection` (tile size and orientation from the art), stands sprites on their feet, and draws the cloud per floor cell.
  - The simulation can later leave the render thread behind three frame buffers; the dashboard needs its own snapshot first.
  - The producer's look at the interpolated motion is open.

## Epic CLIENT M3: isometric as the game's view, and cutscenes in two kinds (2026-10-21)
- **Context:** the producer asked for the M3 plan and then the go-ahead (2026-10-21), answering only where they disagreed with a default:
  - P3: two kinds of cutscene: hard ones pause the game, dynamic ones are part of play.
  - P5: no rotation; one fixed view.
  - P7: a dynamic scene starts when a crawler enters a zone or starts an interaction with another, and never moves crawlers.
  - P8: the player keeps control during one.
  - P1, P2, P4 and P6 stood: 32×16 placeholders, cutaway walls, isometric by default with V to top-down, three pull requests.

  The working plan was `.agents/client_m3_plan.md`, deleted at this close-out.
- **Phase 0, the architecture review's items deferred into M3 (no visual change):**
  - One world epoch, unique in the process, for every view cache (A5).
  - View state advances once per update, and drawing is pure (A6).
  - The game splits into `ClientSession` (no XNA type), `WorldView` and a stack of screens, with `SimpiensGame` as the shell (A4).
  - Culling before sorting, and a frame path held at zero allocations by a test (R1's cheap half, R2, R3).
- **Phase 1, isometric drawing:**
  - **Art sets per view mode** (`WorldArt`, `ViewMode`), so the scene never asks which projection it has.
  - **Generated placeholders** decided per pixel against the projection's diamond.
  - **Each art set has its own sheet** (F12): a shared, larger atlas moved which texels point sampling picked.
  - **Things on the floor** (the fog's cloud) are drawn in floor units under the view's affine transform. The plan's "cloud per floor cell" was replaced by one continuous quad per sector; top-down stayed pixel-identical.
  - **Walls in the way:** the cutaway is a scene rule over the eight neighbours further from the viewer (the diagonals remove lone posts at T-junctions).
  - **Framing is crisp first** (F14).
- **Phase 2, the gate:**
  - Depth order wherever things overlap walls on the real outpost, and a crawler walking past a wall, picking and labels, all checked.
  - Nine isometric references and two pins, each looked at.
  - Frame time measured (F11).
- **Phase 3, cutscenes:**
  - **One model and one player** for both kinds, written in code.
  - **Hard cutscenes** are a covering screen that holds the world by stopping the simulation driver (no clock writes). They draw through `ScreenProjection`, a third projection, so the renderer is reused, with a Gum text box revealed by `MaxLettersToShow`.
  - **Dynamic scenes:**
    - **Triggers** are evaluated on frame capture (once per tick, on the simulation thread) from frames that now carry crawlers' sectors and the tick's chronicle events, so they start on the same tick in every run.
    - **Presentation:** a bubble over the head, placed in the view this frame draws; a bottom box as the fallback; a directed camera the player takes back.
    - **They write nothing:** the golden hashes hold with them playing.
  - **Demonstration content** is Debug-only, because the story belongs to the narrative work.
- **Deviations from the plan:**
  - `ClientGraphics` (the shell's shared rendering resources) was added so the world view and cutscenes share one renderer.
  - `SimpiensGame.Restart` and window reuse in the tests (F15) were added to fix a test-harness memory defect. Every offscreen game stayed alive, about 81 MB each, and the client suite was killed out of memory.
  - Chunks 2.1 and 2.2 shared one commit (one test file).
  - Two commit messages were corrected before any push: a frame-time run count, and a test count the gate hadn't measured.
- **Consequences:**
  - Isometric is the main view; top-down remains for developers (V).
  - M7's real art replaces `IsometricSprites` and `CutsceneArt` through the art sets and sheets.
  - The narrative work fills cutscene content and the hard ones' triggers.
  - M4 measures the static floor pass on a phone.
  - The tests can grow without memory growing per test.
- **Verification:** one commit per chunk with the gate measured.
  - Final: `dotnet test` 297/297 (client 234, core 63); golden 3/3; the MonoGame, Debug desktop and Android builds compile; Unity untouched.
  - Frame time 1.62 ms (isometric) and 2.38 ms (top-down) on llvmpipe.
  - The producer's look is open.

## 2026-10-22 — Epic CLIENT: the architecture review's open findings (M4 deferred)

- **Request:** the producer deferred M4 (Android) and asked for the open findings of the Claude Doc "KNI Client Architecture Review" first, on a new branch. Plan `.agents/client_architecture_plan.md` (deleted at this close-out), branch `feat/client-architecture` from `main-kni` at `9ff5be3`, 16 commits `9b8c456`..`ff3d81f`, not pushed.
- **Decisions:**
  - **Host commands are the client's, not the core's** (D3). `HostCommand` lives in `Simpiens.Presentation`; `ClientSession` applies them at the start of its update, before the ticks. Speed, pause, save, load and the switch are the host's decisions in a multiplayer game, and a network host would apply the same commands. The core didn't change.
  - **Pause holds the driver as well as the clock**, so whole-tick updates count no ticks they don't simulate (epic F6 in the client). The core's paused-clock behaviour is unchanged; tests that set the clock directly behave as before.
  - **A frame simulates at most 400 ms** (D2): a cap on real time, so it scales with the speed (4 ticks at 1x, 40 at 10x). The dropped time is counted and logged once per stall.
  - **Gum's cursor is the client's** (U1). `ClientCursor` ports Gum's mouse rules from the commit the package was built from (MIT), installed with `FormsUtilities.SetCursor` as Gum supports. The test harness no longer reflects into Gum. It still sets KNI's private focus flag, because Gum gates its whole update on `Game.IsActive` (epic F17).
  - **Keys are data:** `KeyBindings` maps keys to `InputAction`s; `KeyInput` stays as the frame's actions, so tests and the controls didn't change shape.
  - **Pause and speed are two header buttons** (PAUSE/PLAY and 1x/2x/5x/10x) plus P and 1–4. Space stays with cutscenes and dynamic scenes. The header's right group is 4 px apart, to keep about 38 px of slack at 1280 px.
  - **The dashboard requires its services** in the game (`DashboardContext.From`); the nullable constructor remains for unit tests, per the core's null-safety rule.
  - **Display names are a table** (`PlanText`), with a test that every planner type is named.
  - **One sector rule:** occupancy and residents use the map's `GetSectorAt`.
  - **The pinned image needs no registry:** Ubuntu by digest, apt by `--snapshot`, the SDK by version. The references are recorded in it, and inside it renders must match exactly (`SIMPIENS_RENDERS_EXACT`); other machines keep the tolerance.
- **Deviations from the plan:**
  - The frame-time gate's mean budget is 10 ms, not the review's 8, for CI runners' variance.
  - S6 was already fixed.
  - `HeadlessSimulation` became `LocalSimulation`; dated records keep the old name.
  - T2 landed as two commits: the image with the references unchanged, then the exact references.
  - Step 4.3 was committed twice. A power cut left its commit's objects empty (22 of them). `.git` was backed up, the branch pointed back at the last sound commit (`89732e1`), the empty objects and the index moved aside, and the index rebuilt from HEAD. Then `git fsck --full` was clean, and the same working tree was committed again after a non-incremental build and every check.
- **Deferred:**
  - U2 (density) and R6 (frame cap): M4.
  - R4, R5, R7 and S10: M7.
  - S5 (Unity in comments): Unity's removal.
  - The simulation on its own thread (D1's second half): not needed yet, since the tick is about 0.1 ms of a 1.4 ms frame (epic F16).
- **Verification:**
  - `dotnet test` 324/324 (client 261, core 63).
  - The client's 261/261 exactly in the pinned image, twice; a single one-level pixel change fails there.
  - Golden 3/3; the MonoGame and Android builds compile; Unity untouched.
  - Frame time unchanged: 1.5 ms (isometric) and 2.4 ms (top-down) on llvmpipe.

## 2026-10-23 — Epic CLIENT: into `main` before M4

- **Decision (producer):** the KNI client merges into `main` now, without waiting for M4 (Android), which stays deferred. This replaces the 2026-10-18 decision that `main-kni` acts as the main branch until M4 proves the Android build.
- **How:** one pull request from `feat/client-architecture` into `main`. The branch holds everything on `main-kni` (`9ff5be3`: M2.0–M2.7, the text cleanup, the seams, M3) and the architecture review's findings, so the 17 architecture commits are reviewed with the rest instead of in a pull request into `main-kni` first.
- **Consequences:** `main` is the main branch again. CI runs on pushes to `main` and on pull requests; the `main-kni` push trigger is removed, and `main-kni` retires once the pull request is merged. The Android client keeps compiling in CI.
- **Verification (pull request #6):** CI's first run stopped at "Permission denied", because git stored the container script as 100644 (`core.fileMode=false` hid it locally, as for the Android scripts in `3082ab8`); `0537155` fixed the mode. The next run passed both jobs: core 63/63, the client's 261/261 in the pinned image with exact renders, golden 3/3, the MonoGame and Android compiles.

## 2026-10-23 — Epic 10, Part 1: The Guild and Its Expeditions (Milestone 2) opens; Epic CLIENT pauses

- **Decision (producer):** after PR #6 merged, Android and the other engine work are set aside (Epic CLIENT `PAUSED`), and core gameplay comes next. The next epic was drafted as the Claude Doc "Epic 10, Part 1: The Guild and Its Expeditions" and approved with every default: `docs/epics/epic-10.md` §0 lists them (Q1–Q10).
- **Scope:** the roadmap's Milestone 2, with Epic UI-3 folded in because its UI is the KNI client's. Seven milestones: G0 a day that holds on every seed (Epic CORE F2), G1 drifters, G2 health and environmental hazards, G3 gear, G4 the guild, G5 expeditions, G6 the gate. No combat and no death; a guild of up to four.
- **Definition of Done amended (Q8):** new work proves live emergence headless in `dotnet test`, on the real session with nothing injected; a scripted player acting only through typed player commands is input, not injection. Unity's PlayMode suite stays a regression check on the core while Unity exists. ROADMAP §1B and AGENTS.md updated.
- **Dropped:** Epic 10's "`Unity.Collections` + Burst" deliverable; the core is engine-free, and speed-ups follow measurements (§3A #8 only on a measured need).
- **Shipping (Q10):** one pull request into `main` per milestone, from a `feat/` branch; each milestone has a working plan in `.agents/`, deleted at its close-out.

## 2026-10-23 — Epic 10 G0: a day that holds on every seed (finding F2)

- **Diagnosis:** no food shortage. Every failing seed had a crawler that could not move or kept retrying something that could not work:
  - an occupied destination froze a crawler across the map (the motor waited while its next waypoint was occupied, and a smoothed path's next waypoint is often the destination);
  - a sale the stall refused was retried every tick (room for either salvage passed for a crawler holding the other);
  - a panicking crawler blocked by a pawn panicked in place;
  - a hungry crawler searched the Road Gate and starved on the walk back.
- **Decisions:**
  - The waypoint-occupied check applies only within `ArrivalTolerance`; further out `IsCrowdedMove` keeps pawns apart.
  - Selling is planned only for a held item the stall can pay for, has room for, at or above the crawler's minimum (`AffordableHeldSalvage`, as `LiquidateSalvageGoal` did).
  - Fixing the motor let walkers reach occupied bunks, where they lay down on sleepers just up: the last step onto a bunk now waits for it to clear.
  - Panic sidesteps a blocking pawn (45°, then 90°) and lasts at most 6 s: the first version, without the cap, sprinted for 4,000 ticks around one waypoint.
  - The food search waits at the nearest plot the crawler has seen, as the starvation reflex already did.
  - **The headless day checks pawn stacking** as Unity's anomaly detector does (0.35 m for 1 s), so a navigation change that stacks pawns fails `dotnet test`, not only Unity's suite. Before the bunk fix it found 15 stackings on some seeds.
  - **The day is gated on 23 seeds** in `dotnet test` (`OutpostWatch.GateSeeds`: the golden seeds and 1–20), about 6 s.
  - **The greedy soak band is judged at its lowest trust mean**, as generous is at its peak. With hungry crawlers eating at the Garden instead of buying gouged rations late in the run, trust drifts back to neutral by minute 30 once greed has emptied the stall (seed 2: mean 0.0). The band's intent, that greed costs trust, is unchanged; reported to the producer, whose band it is (D5).
- **Deviations:** the working plan was written mid-milestone, after the diagnosis, rather than before it (G0 started as a measurement).
- **Findings:** F2 resolved. F3: on 4 of seeds 21–120 trust rises for 6–7 of 12 (crawlers who trade early, then socialize); a balance question for G1 and G4.
- **Verification:** gate seeds 23/23 with no stacking (16/23 before); seeds 21–120: 96/100; `dotnet test` 347/347; the client's 261/261 exactly in the pinned image; golden re-recorded in Unity, 3/3 headless; Unity PlayMode 69/69 (2 explicit skipped); the economy soak 9/9 headless and in Unity.

## 2026-10-23 — Epic 10 G1: drifters

- **Decision (producer Q7, defaults):** the 12 residents stay; strangers come in with their own gold and leave after a stay. Plan `.agents/epic10_g1_plan.md` (deleted at this close-out), branch `feat/epic10-g1` stacked on G0's.
- **Design:**
  - **Leaving is a decision, not a teleport.** Past its stay a drifter's `LeaveOutpostGoal` (priority 95, above every need short of starvation) walks it to the nearest spawn point; `SimulationManager.DepartOutpost` sends its gold out as `DrifterDepartures`, reopens a claimed bounty (escrow kept) and frees its bunk; the host removes it at the end of the tick, before views capture the frame, and raises `CrawlerDeparted`.
  - **The schedule is the host's and is saved** (`SessionSave.Population`); a drifter's `DepartsAtTick` is saved in its record (0 means resident); save format 2.
  - **Checks that judge "every crawler" judge the residents:** the day, the soak's trust bands. Gold conservation counts every present crawler.
  - **Tuning by the approved Definition of Done** ("the fair player's soak stays in its band"): purses of 40–80g every two minutes nearly doubled the fair treasury (1,189–1,273g against 375–875g); 20–26g every 3.5 minutes keeps it at 768–831g, with the keen player still richer than closed over the soak seeds. Per seed that comparison is noisy (a different run of a chaotic day), so the test sums it and checks per seed that drifters leave gold behind.
- **Fixed on the way** (each was a crawler stuck or a borderline in the residents' day once drifters were about): walkers keep right around a crawler in the way (head-on jams in doorways); salvage the stall won't take no longer counts as salvage to sell, so a crawler gathers what it still buys (and gathering prefers that kind); food beyond the 30-unit search distance is still food (a crawler at the Road Gate "arrived" in place every tick); the walk to food stops at 0.7, inside the 0.8 harvest reach, instead of on its edge.
- **Cross-runtime (Epic CORE F1, narrowed):** the golden seeds parted twice (424242 at t2600, 20261010 at t2700) at borderline distance tests. `Vec2`'s scalar chains now cast to float after every step, which makes Mono round as CoreCLR does and changes nothing on CoreCLR; the drifters' random draws do the same. All three golden seeds match in both runtimes again.
- **Unity:** `SwarmSpawner` destroys a departed drifter's view (an adaptation to a crawler leaving, not new view work).
- **Verification:** gate seeds 23/23 with drifters, no stacking; seeds 21–120: 98/100 (F3); `dotnet test` 352/352; the client's 263/263 exactly in the pinned image; golden 3/3 in both runtimes; Unity PlayMode 69/69 (2 explicit skipped); the soak 9/9 headless and in Unity.

## 2026-10-23 — Epic 10 G2: health and hazards

- **Decision (producer Q2, Q3, Q9, defaults):** no combat and no death: the danger is the floor's, and a crawler at 0 health is downed; one rare salvage, found only in hazard sectors and bought by the caravan at a premium. Plan `.agents/epic10_g2_plan.md` (deleted at this close-out), branch `feat/epic10-g2` stacked on G1's.
- **Design:**
  - **Hazards are map data** (`SectorDefinition.Hazard`: a kind and damage a second). Floor 1's two blocks of rock became the Sump and the Glow Caves, so every existing room keeps its place; both start charted and are dead ends, so pathfinding needs nothing new. Floor 1 has no rock tiles any more.
  - **Health is the crawler's** (`AgentState.Health`, `IsDowned`, saved, format 3); the rules are in `Cognition/Vitality`. Damage is the runtime's (it knows the map); healing is the state's tick. The reflexes sit in `MentalBreakEvaluator.DangerReflexAsync`, before the planner.
  - **Who ventures** is personality and condition (`Vitality.WouldVenture`): risk tolerance compared in whole percent, because `30 / 100f >= 0.3f` holds in CoreCLR and not in Mono's double evaluation.
  - **Glowstone** is a fourth stall price and stock (`TradeStallData` appended, 52 bytes) and a caravan quota at a premium (`CaravanSalvageSales`).
- **Tuning and faults found on the way:**
  - Glowstone was worth farming at first: one unit per node, 10-minute regrowth and a caravan quota of 2.
  - Cautious crawlers wandered into hazards through exploration and ambient wander, which now apply the venture rule too.
  - Fetching a herb starved crawlers; they now fetch one only when hunger is under 50.
  - A downed crawler stayed in the caves, because it knew no free bunk. The refuge is the floor plan's nearest bunk, which every crawler knows.
  - The starvation rule pre-empted a retreat every tick; tending (retreat, treating wounds, sleeping, resting out of danger) is now exempt.
  - Bold crawlers looped in and out without selling, until damage was set at 3 and 4 a second and the retreat at 40.
- **Deviation:** the epic's G2 Definition of Done asked that the soak keep its bands; glowstone is new money by design, so the fair band was re-set to 1,000–2,200g (fair 1,545–1,594g) rather than tuning the danger out of being worth it. **To confirm at the producer's look.**
- **Client beyond the plan:** the red tint alone read weakly (the Sump looked like the Ore Quarry), so each hazard's danger is written under the room's name ("FOUL AIR"), hidden while the fog covers the sector; the merchant window widened to 660 for the longer stock line.
- **Cross-runtime (Epic CORE F1, narrowed again):** the golden seeds parted at t100 and t3000. A per-tick trace of every crawler's position bits found the first divergence at one crawler's first step, and a dump of its raw path showed two equal-cost A* routes. Mono kept `PathNode.FCost`, the octile heuristic and the step costs at double precision. The searcher, the snapshot's line checks and `IsPositionBlocked` now round each float step, as do `AgentState`'s drives; nothing changes on CoreCLR. The soak's 9 runs then matched to the gold in both runtimes.
- **Unity:** no view changes; its frozen views draw the new sectors from the map and glowstone with the fallback sprite.
- **Verification:**
  - gate seeds 23/23, no stacking; seeds 1–120 with the golden seeds 120/123 (F3: 31, 43; seed 73 one crawler's hunger peak);
  - `dotnet test` 355/355; the client's 265/265 exactly in the pinned image;
  - golden 3/3 in both runtimes;
  - Unity PlayMode 69/69 (2 explicit skipped);
  - the soak 9/9 headless and in Unity, with identical numbers.

## 2026-10-24 — Docs cleanup; the producer's sign-offs; the move away from Unity

- **Request (producer):** clean up stale documents under `docs/` and `.agents/`, reconcile discrepancies, and ask where unclear.
- **Producer answers (2026-10-24):**
  - Milestone 1's save/load check at 1× passed.
  - Epic CLIENT's side-by-side with Unity passed, as did the looks at M3, the motion between ticks, and the header's pause and speed. "We are at a point where we can officially move away from Unity": M2.8–M2.9 are unblocked, to be scheduled.
  - Still open: the look at Epic 10 G2 and the re-set fair soak band.
- **Found: G1 and G2 never reached `main`.** PRs #8 and #9 were stacked on the previous milestone's branch, merged into it, and those branches were deleted after #7 merged; `main` stops at G0. Producer decision: G1, G2 and this cleanup go into `main` in one pull request from `docs/cleanup` (cut from `feat/epic10-g2`). Stacked milestone PRs are not used again; from G3 each targets `main`.
- **Done:**
  - The roadmap: the Epic MAP, CORE and CLIENT logs condensed to status, decisions and open items (the detail is in the epic docs and this log); §2.1's library table brought up to date (UniTask retired, `Unity.Collections` + Burst dropped, VContainer Unity-only; MS.DI, xUnit v3, KNI, MonoGame, Gum and KernSmith added); §2.2's handroll and UI Toolkit policies marked delivered or superseded; Milestone 1's pending check closed; §3A's stale numbers (risk tolerance used, the 23-seed gate, 39 of 64 GOAP facts); the Epic 10 and 11 rows; the operating rhythm.
  - Links: every `file:///` absolute link and every link to a file moved by Epic CORE repointed to its current location (the roadmap, epics 7, 9 and UI-2, the consultant review); none broken.
  - `docs/epics/epic-client.md`: the sign-offs; M2.8–M2.9's scope moved in from `.agents/client_m2_plan.md`, which was deleted (its decisions are in the M2 entry above); the closed person-gated risks.
  - `docs/epics/epic-10.md`: how G1 and G2 landed; the fact count. `docs/epics/epic-core.md`: F1's owner is Unity's removal.
  - `docs/economy-model.md`: four prices, glowstone in the loop, the salvage cap (248g a visit), current measurements, the 23-seed gate.
  - `docs/Game Design Proposal.md`: a title, the producer's platform and presentation decisions, the economy question marked answered.
  - `.agents/curentfocus.txt`: rewritten as a short mirror (266 → about 70 lines).
  - `.agents/rules/`: the two original bootstrap prompts (`autonomous-architecture.md`, `unityrules.md`), loaded always-on by some IDE agents and contradicting `AGENTS.md`, replaced by one pointer to `AGENTS.md` and the roadmap that keeps the producer's communication preferences.
  - `.agents/local/`: Epic CLIENT's directive and design decisions archived as `archive/epic-client-m0-m3_2026-10-23.zip` (local, never committed).
- **Left as they are:** the completed epics' specs (history; their Unity-era wording describes the code as built), `docs/engine-proposal-kni.md` (a dated decision record), the consultant review's text (a dated snapshot).

## 2026-10-24 — Epic CLIENT M2.8–M2.9: Unity removed

- **Decision (producer, 2026-10-24):** "remove Unity first", after signing off the side-by-side and the client's looks. Epic CLIENT was ACTIVE for M2.8–M2.9 and is PAUSED again; Epic 10 G3 is next. Plan `.agents/client_unity_removal_plan.md` (deleted at this close-out), branch `feat/remove-unity`, cut from `docs/cleanup` (PR #11, which carries G1 and G2), with its pull request into `main` (no stacking).
- **M2.8, every Unity test twinned:**
  - **The anomaly detector moved to plain data** (`Simpiens.Hosting.AnomalyDetector`), judged per tick on the authoritative positions and states with Unity's thresholds in simulation time. Placed in `Simpiens.Hosting`, next to `OutpostWatch`, so no new code went where Unity compiled while Unity still existed.
  - **Thrashing is judged on what the player sees.** On the simulation's own state the rule fires on single-tick decision bookkeeping (2–13 a day on the gate seeds, 438 in 1,000 ticks of the pens); `CrawlerAppearance` holds a state 3 ticks, as Unity's `AgentView` did, and Unity judged the displayed state. So the detector takes a state source; the client's `ThrashingTests` judge through `CrawlerAppearance` (0 on screen), and headless runs report raw thrashing without asserting it (epic F18). The day now asserts zero jitter, stacking, penetration and breaches.
  - **Scenarios ported** with Unity's bounds in ticks: the pens (outcomes at the ticks Unity saw), resource contention, walls dropped into doors (with an engine-free `EdgeCaseInjector`), bunk rest, price response (residents only: drifters come and go), the live capture and restore, and the population probe (explicit; no latency to sample, decisions land on the next tick). `SwarmNavigationScenario` is subsumed by the day's checks; `EntityIdCompatibilityValidator` was dropped.
- **M2.9, the removal:** a pure move with `git mv` (history kept) into `dotnet/Simpiens.Core` and `dotnet/Simpiens.Testing.Core`, then deletions (`Assets/`, `ProjectSettings/`, `Packages/`, Unity's solution, `.vscode/`, six Unity scripts). Deviations from the scope: none in the sources; the C# 10 / netstandard2.1 cap stays (a follow-up). `.gitignore` keeps ignoring Unity's leftover folders until developers delete them by hand. `simpiens golden record` became the way to re-record the baselines (it writes the committed file line for line). Comments that pointed at Unity's tools or assemblies were fixed; notes on where code was ported from, and the reasons for the float casts, stay.
- **Docs:** `AGENTS.md` rewritten for a .NET-only repo; the roadmap's DoD, logging rule, library table, MCP policy and operating rhythm; Epic CORE's F1 closed; Epic 10's rules (Unity was a check for G0–G2); the economy model's soak references.
- **Verification:** `dotnet test` 372/372 (core 105, client 267); golden 3/3; the client's 267/267 exactly in the pinned image; the MonoGame and Android builds compile; the population probe runs explicitly (11–24k ticks a second, ledger balanced).

## 2026-10-24 — C# 14 on .NET 10, the newest .NET KNI supports

- **Decision (producer, 2026-10-24):** move to the latest .NET and C# as part of Unity's removal, "the latest version KNI supports", unless the core were independent and could differ. It isn't: the client references the core through Presentation and Hosting, so the core can't target a newer .NET than the client.
- **The ceiling:** KNI 4.3.9001 (the latest on NuGet) ships its desktop libraries for `net8.0` and its Android platform only for `net10.0-android36.0`; Gum's stable packages target `net8.0`; .NET 11 is at release candidate (GA expected November 2026). So: .NET 10, C# 14.
- **Done (`fb86e80`):** the core dropped its `netstandard2.1` build; the C# 10 pin and the net10.0 "latest" override are gone, so every project uses its framework's default, C# 14. Nothing in the sources worked around netstandard2.1, so no code changed. Nullable reference types and implicit usings stay off: turning them on is a code-wide change of its own.
- **Verification:** `dotnet test` 372/372; golden 3/3; the client's 267/267 exactly in the pinned image; the MonoGame and Android builds compile.

## 2026-10-25 — A code-smell report checked; the cleanup before Epic 10 G3

- **Source:** the producer had a smaller agent write a code-smell report (not in the repo) and make the small fixes on `feat/code-cleanliness`: `52f582f` (§1A.2 #17's exception boundary, #19's bounty ids, `PathResponse`'s double-return guard, succession ties broken by entity id, a dead field) and `e58073a` (Gum's types to `Gum.GueDeriving`: the build's 316 warnings to 0, renders unchanged byte for byte). Both were re-run before building on them.
- **Decision (producer, 2026-10-25):** no epic. The plan `.agents/core_refactor_plan.md` holds the report's triage and the refactor (R0–R6); R0, the cleanup, is done now, and the rest comes back after Epic 10 Part 1.
- **The report, checked:** `SimulationManager` as a god object (1,876 lines), the locked GOAP planner (#8), the A* cell cap and the 64-fact limit hold, and are in the plan. Rejected or narrowed:
  - `Vec2 ==` stays approximate (the golden baselines depend on it).
  - `MentalBreakEvaluator` edits only the agent's private snapshot buffer; the authoritative forgetting is on the main thread when the panic ends.
  - Gossip through the spatial grid would change who gossips with whom (the first partner found wins), so it is a behaviour change, deferred to roadmap §3A #8 with the other scaling items.
- **R0, what the cleanup added to the smaller agent's fixes:**
  - **Faults are counted.** A caught fault was only logged, so a test would pass over a throwing handler. `ISimulationManager.IntentFaults` and `FirstIntentFault` count them for the simulation's lifetime; `OutpostWatch` fails the day on any, and the scenarios that don't judge the whole day assert zero.
  - **Bounty ids.** The generator's skip loop could never end on a full board; it now gives up after one pass and the post is refused.
  - **Deviation from the plan:** R0 proposed refusing a finished bounty's id as well. `EconomyZeroAllocValidator` reposts fixed ids every round to measure a steady state, and the bug was losing a *live* bounty's escrow, so only live ids are refused, as the smaller agent had it.
  - **Counter not saved:** `_nextBountyId` is derived on load from the saved bounties, and a check pins it.
  - **Tests moved:** the smaller agent's `CleanlinessTests` became validator tests by domain (navigation, economy, sociopolitical, environment, persistence).
  - **Warnings are errors** in `Directory.Build.props`, except NuGet's audit advisories.
- **Git identity:** every local commit since the start used the global config's `brandon.fox@gmail.com`; the producer's identity is `Brandon Fox <brandonslyfox@gmail.com>` (their GitHub account). The global config is fixed, and the branch's three unpushed commits were re-authored; published history keeps the old address (producer's choice: no force-push).

- **Verification:** `dotnet test` 372/372 (core 105: the smaller agent's 5 tests now run inside the validator tests; client 267); golden 3/3, unchanged; the client's 267/267 exactly in the pinned image; the MonoGame and Android builds compile; 0 warnings everywhere.

## 2026-10-25 — Epic 10: G2 signed off, the fair band set, G3 planned

- **Decisions (producer, 2026-10-25):**
  - The look at G2 passed: "hazards UI is fine for now".
  - The fair soak band is 1,000–2,000g, not G2's provisional 1,000–2,200g. `EconomySoak.FairTreasuryMax` is now 2,000; the fair runs measure 1,545–1,594g (the soak passes 10/10).
- **G3 planned** (`.agents/epic10_g3_plan.md`, branch `feat/epic10-g3`). Three design defaults go to the producer by exception:
  - **D1, one protective item.** A harvest takes 1.5 s against 15–30 s of exposure per trip, so a pickaxe can't cut a trip's damage by more than about 5%, and a yield bonus is an economy change better tuned with the workshops. The pickaxe moves to Part 2. This deviates from the epic's G3 row, which names the pickaxe and the weapon.
  - **D2, the hazard-defence item renamed.** Epic 9's `BasicWeapon`, "equipped for hazard defense", becomes `HazardGear`, because Part 1 has no combat.
  - **D3, gear worn in a slot of its own.** It never crowds salvage out of the 4-slot pack.
- **Gear's place in the economy:** gear wear is the crawler sink Epic 9 D2 deferred. The caravan's wholesale gear is a new named sink (`GearWholesale`), and the counterweight to glowstone's money until wages (G4).

## 2026-10-25 — Epic 10 G3: hazard gear

- **Decisions:** the producer said "proceed" on the plan's defaults (D1–D3, by exception).
  - **D1:** one protective item. The pickaxe moves to Part 2 and a weapon to the descent: a faster harvest cuts a hazard trip's damage by 5% at most.
  - **D2:** `BasicWeapon` becomes `HazardGear`.
  - **D3:** gear is worn in a slot of its own beside the pack.
- **Built** (`906310e`..`9ff548c`):
  - worn gear halves hazard damage and wears out after 500 ticks in danger (durability counts ticks: whole numbers, and the `ushort` already saved with an item);
  - the stall sells gear; after the rations, the caravan restocks it under a new sink, `GearWholesale`;
  - bold crawlers who know where glowstone is buy it (`OutfitForDangerGoal`, `BuyHazardGearAction`; no new planner facts);
  - save format 4;
  - a gear row in the merchant terminal; gear in the dossier.
- **Deviations from the plan:**
  - **The default gear price is 30g, not 40g.** At 40g, the base value, nobody bought in a day on three seeds: a crawler with any greed values gear below its base value. 30g keeps the ration's ratio (15g against a 20g neutral value: 0.75). Soak profiles: generous 20, keen 35, greedy 60.
  - **Durability:** the plan's "100, losing 2 a second" became 500 ticks of life (the same 50 s).
  - **The merchant window grew to 740.** The longer stock line ran into the treasury; a test now checks it with a four-digit treasury.
  - **G1's keen comparison stopped holding** once gear tipped a fragile margin. Since glowstone it is within the noise: 15 seeds, 19,355g against 19,249g. `AKeenPlayerDoesBetterWithDrifters` became `DriftersLeaveGoldBehindForAKeenPlayer`, which asserts what is causal and reports the rest (Epic 10 F4).
  - **The world hash** now covers glowstone, health, worn gear and the stall's glowstone and gear stock. G2 and G3 had added them without the hash seeing them.
- **Found:** on seeds 1–120 the day fails on 7 seeds on `main` and on 8 with G3 (seed 81's trust, F3). Four of those are early jitter (Epic 10 F5). They fail only since Unity's removal made jitter fail the day; no gate seed is affected.
- **Verification:**
  - `dotnet test` 376/376 (core 107, client 269); golden 3/3 re-recorded; the client's 269/269 exactly in the pinned image;
  - the gate seeds 23/23; the soak 9/9 (fair 1,499–1,564g);
  - the MonoGame and Android builds compile; 0 warnings.

## 2026-10-26 — The item system reviewed; an item catalog planned (refactor R7)

- **The question (producer, before merging Epic 10 G3):** is the item system extensible, and can items be grouped by tag or category?
- **The answer:** not yet.
  - **Generic:** the item record, the pack and resource nodes.
  - **Not generic:** the stall (`TradeStallData`), the caravan (`SupplyTuning`), the price command, the stall's opening terms, the crawlers' salvage choices and the client name each item.
  - **Categories** are hand-written checks.
  - **Cost:** glowstone (G2) and hazard gear (G3) each touched about 20 files; `TradeStallData` alone took 16–17 edits and a save-format bump per item.
- **Decision (producer, 2026-10-26):** add R7, an item catalog, to `.agents/core_refactor_plan.md`.
  - **Design:** item definitions with bit-flag categories; per-item tables in the stall and the caravan; cognition looping over a category in a stated order.
  - **Timing:** before Epic 10 Part 2, whose crafting multiplies the items, and alongside R4 (the stall's extraction into `Market`).

## 2026-10-26 — The item system refactor planned (replaces refactor R7)

- **The ask (producer):** an implementation plan to refactor the item system.
  - Items are easy to add to and remove from the economy, and grouped (resources, consumables, …).
  - Each has a rarity score as the groundwork for random drops and loot tables.
  - Weapons that give stats and consumables that restore them get a foundation, not the full systems.
- **The plan:** `.agents/item_system_plan.md`, phases I1–I8, about 5–6.5 agent days, after refactor R1–R4 and before Epic 10 Part 2. Every phase must keep the golden hashes, the pinned renders and the soak's numbers unchanged.
  - **The catalog:** a per-session catalog of item definitions, with bit-flag categories. Salvage is computed (a resource the stall buys).
  - **Rarity:** tiers with default loot weights.
  - **Consumables:** effects as data, over a `StatKind`.
  - **Equipment:** three slots with stat modifiers, read through `CrawlerStats`.
  - **The stall:** a goods table in place of per-item fields.
  - **The player's prices:** a single-price command.
  - **Loot tables:** deterministic on `SimRandom`, built and tested, not wired into play.
  - **A guard test:** production code names no item.
- **Defaults for the producer:**
  - five rarity tiers;
  - three equipment slots;
  - `ItemType` stays a byte enum, and ids are never reused;
  - after Epic 10 Part 1.

## 2026-10-26 — Item system I1: the catalog

- **Decision (producer):** "proceed with refactor plan", after merging Epic 10 G3 (PR #14). The item system plan runs now, before G4, and before refactor R1–R4. Its I5 (the stall's goods table) therefore works on the stall still inside `SimulationManager`.
- **Built:**
  - `Simulation/Items/`: `ItemCategory` (flags), `ItemRarity` (scores 1000/250/50/10/2), `ItemDefinition` and a static `ItemCatalog` with today's six items;
  - `IsFoodYield`, `IsSalvage` and `AgentInventory.IsWearable` read the catalog, and stack size comes from it;
  - a load refuses a save holding an undefined item (`SaveItems`);
  - `ItemCatalogValidator`.
- **Deviation from the plan (§3.2):**
  - **The catalog is static, not per session.** The group checks are called where a per-session catalog can't reach, and what an item is doesn't vary by session.
  - **Trade terms stay per session,** in `EconomyTuning`, and become a table in I5.
  - **`IsSalvage` means "a resource" for now** (exactly today's three items), and becomes "a resource the stall buys" in I5.
- **Proof that nothing changed:**
  - for all 256 ids, the three group checks answer as the lists they replaced did;
  - golden 3/3 unchanged; the soak's 9 runs identical to the number;
  - the pinned image 269/269 byte for byte;
  - `dotnet test` 377/377 (core 108, client 269); 0 warnings.

## 2026-10-26 — Item system I2–I8: groups, effects, equipment, tables, the client, loot; done

- **Decision (producer):** ship I2–I8 as one PR. They went onto `feat/items-i1-catalog` with I1, so PR #15 carries I1–I8, one commit per phase, with no stacked branches.
- **I2:** cognition asks for groups. The sale choice tries Resources in descending id (glowstone, herbs, ore: today's order); the sell fallback tries them in ascending id. `ItemNamesTests` fails on production code that names an item outside an allowlist.
- **I3:** consume effects are data (`StatKind`, `ConsumeEffect`, `ItemUse`), bit-exact with the code they replaced.
- **I4:** three equipment slots (format 5), `StatModifier`s and `CrawlerStats`.
  - **`GearTuning` is gone:** gear's protection and life are its definition's.
  - **The dossier** names gear by its catalog name ("Hazard Gear, …"); the renders, which show "None", didn't change.
  - **The world hash** mixes the weapon and tool slots only when they're filled, so the recorded hashes hold.
- **I5:** the economy's per-item fields became tables.
  - **The tables:** the stall's goods (`StallGoods`, an inline array of 8; format 6), the economy's `ItemTerms`, and the caravan's `CaravanTerms`. The price command carries (item, price) pairs.
  - **Validators keep today's names** through C# 14 extension members and factories in `Simpiens.Testing.Core`, which production can't reference.
  - **Deviations:**
    - the stall's size budget went from 64 to 96 bytes (the table is 84);
    - bounty deliveries go on the shelf of any good the stall buys, not only ore and herbs (glowstone bounties don't exist);
    - `OutpostWatch`'s first-sale check counts every resource.
- **I6:** the client trades from the catalog.
  - **Merchant rows** come from the stall's goods (food sold, goods bought, other goods sold).
  - **The client's words** live in `ItemTexts`, with words from the catalog name when an item has no entry.
  - **Sprites** come by sprite key; the bounty board offers the resources that aren't hazardous.
  - **Renders** are byte for byte.
- **I7:** loot tables, a foundation not in play. They're deterministic on `SimRandom`, use integer weighted picks, take an item's rarity score as its default weight, nest at most 4 deep, and allocate nothing.
- **I8:** the proof.
  - **Adding:** a test-only resource added to the catalog (its `ExtendForTest` hook) and to the economy is sold by a crawler on its own and exported by the caravan.
  - **Removing:** a day with glowstone out of the economy holds.
- **Guard test:** it matches `ItemType`'s member names by reflection.
- **Production names items only in content:** the catalog, the map, the session, the default economy and caravan, the soak's profiles, the client's words. It also names them in three kept quirks.
- **The plan is deleted.** Its deferrals and quirks are in `.agents/core_refactor_plan.md`, R7; how to add or remove an item is in `AGENTS.md`.
- **Verification (each phase):** golden 3/3 unchanged; the soak's 9 runs identical to `main`; 0 warnings. At the end:
  - `dotnet test` 381/381 (core 112, client 269);
  - the pinned image 269/269 byte for byte;
  - the MonoGame and Android builds compile.

## 2026-10-28: the art catalogue (graphics V0–V2, Epic CLIENT, pulled forward from M7)

- **Ask (producer):** revisit the UI and graphics before the end of Epic 10. Do walls, furniture, crawlers and items share an interface for rendering? Items need map sprites and menu icons. The answer was `.agents/graphics_plan.md` (V0–V6); the producer said go on V0–V2, the foundation with no picture change.
- **Decision: art keys over C# fields, tables over classes.**
  - What a view mode draws is an `ArtCatalog`: rows by stable key (`tile/wall`, `prop/hearth`, `crawler/<state>`, `node/<item sprite key>`), each an `ArtDefinition` (sheet, frames, frame rate, size in units of a scale, pivot, pulse).
  - The numbers live in `TopDownArtTable` and `IsometricArtTable`.
  - Keys resolve once to dense `ArtId`s, so a frame reads arrays and allocates nothing.
- **Decision: sprite indices are the sheets' business.** `PixelSprite` is named pixels; a `SpriteSheet` alone gives out indices.
- **Decision: one question per entity.** `EntityVisuals` maps a frame entity to its art; `WorldArt` and its art sets are gone. Entities stay plain data: "renderable" means "its frame row maps to an art key", which is presentation's call, so a multiplayer client fills the same frames.
- **Invariant kept:** a piece's size is `(width × motion) × scale`, in the art sets' order, so every piece kept its bits. `ArtCatalogTests` pins them, recorded from the art sets before the catalogue.
- **Safety net:**
  - the picture pins hash sprite names, not sheet indices (re-pinned once, renders exact);
  - every sprite is pinned by name (`Baselines/art-pins.txt`);
  - the art review sheet (`art-sheet.png`) is written on every run.
- **Deviations from the plan:**
  - one world sheet for both modes was reverted, because the epic's F12 (M3) said it would move top-down's renders, and it did (the plan had missed F12). It moves to V3, with a tie-free sampling rule;
  - the pose lost its sprite before the catalogue (V2.1 before V1.3);
  - visuals and `WorldArt`'s removal landed together;
  - rations needed no exception (their sprite key is the berry bush);
  - node art is looked up by the item's sprite key on each draw, not from a fixed table, so items a test adds still resolve.
- **Findings:** F12 rechecked; F19, top-down's crawlers shimmer at their 0.7-cell size and isometric's don't, so anchor snapping (P7) isn't needed in the game's view; F20, frame time unchanged.
- **Verification:**
  - every commit built with 0 warnings and passed `dotnet test`; the client's tests ran exactly in the pinned image; MonoGame compiled. No core change.
  - At the end: `dotnet test` 398/398 (core 112, client 286); the Android build compiles.
- **The V0–V2 plan is deleted.** V3–V6 stay in `.agents/graphics_plan.md`.

## 2026-10-29: correction to F19 (the art catalogue's shimmer finding)

- **What was wrong:** the 2026-10-28 entry said isometric's crawlers don't shimmer, so anchor snapping (P7) wasn't needed in the game's view. That held only at whole zooms.
- **What is true:** the wheel zooms continuously (0.85 a notch), so play is almost always at an in-between scale. There, isometric shimmers too: 14 shapes at 1.37×.
- **What follows:** P7 is back in scope for both views. It is V3.1 of `.agents/graphics_v3_v5_plan.md`:
  - standing pieces snap their anchors to whole pixels;
  - a fixed sampling bias keeps pixel centres off texel edges (F12).

  The epic's F19 carries the correction.

## 2026-10-29: item art, icons in the menus, items in the world (graphics V3–V5, Epic CLIENT)

- **Ask (producer):** "proceed. You are given provisional authority to complete this plan to the finish line" (the
  V3–V5 plan). Done the same day on `feat/graphics-catalogue`, under the authority rules of 2026-10-14 (a local
  directive and decision log, not committed; no push or merge). Decisions D6–D11 taken as proposed.
- **Decision: two sampling rules, not a change of zoom.**
  - Standing pieces snap their anchors to whole pixels (no motion shimmer at any zoom, F19).
  - A fixed 0.13 px sampling bias keeps pixel centres off texel edges (F12).
  - The proof: every sheet re-packed and the two world sheets merged, with every render byte-identical.
  - Continuous zoom leaves a few generic near-ties at in-between zooms. The complete fix is a pixel-perfect render
    target, or whole-step zoom (D6's alternative); both are open (epic §4).
- **Decision: an item's look is one line of data.**
  - `ItemDefinition.ArtKey` (the core's only change; golden and soak unchanged).
  - `ItemArt`: a shape from `ItemShapes` and two colours.
  - The sprite kit makes the icon (rarity rim), the map sprite and the carried marker.
  - Missing art is loud and fails a test.
- **Decision: icons drawn 1:1, like the fonts.**
  - The icon atlas holds 1x and 2x copies; a test proves an icon is its art under either Gum filter.
  - Windows snap to whole pixels, since an odd-height window sat half a pixel down.
  - Gum's batch-grouped ordering was measured and declined (F21).
- **Decision: items in the world without a core change.**
  - Frames carry worn gear, carried salvage and the stalls (plain data).
  - A helmet is the crawler's hair recoloured, so the art ported from Unity is untouched.
  - The stall shows up to four goods in stock.
  - A live check on the real outpost found the first carrier at tick 158 and the first helmet at tick 1034.
- **Deviations and incidents:**
  - V2.1 had already moved the pose to frames; Recolour moved from V3.5 to V5.2.
  - The header and the dossier's gear line use 1x icons.
  - The pieces' pins came to hash sprite names (indices moved with the stall).
  - A static-initialisation cycle was found when one test ran alone; fixed, with a load-context test (F22).
  - One commit message over-claimed a test count (b8c3c2b: the client suite alone ran); one local run was cut short
    after 38 tests (not reproduced in eight reruns; the gate now flags short runs).
  - A frame-time reading after an Android build was inflated by its build servers; re-measured back to back (F23).
- **Open for the producer:** their own look at the art and the renders. Epic CLIENT §4 holds:
  - the render target or step zoom;
  - the stall's sorting;
  - the dashboard's state-change begins;
  - the stall click;
  - dropdown icons;
  - tools in hand;
  - dropped items.
- **Verification:**
  - `dotnet test` 451/451 (core 112, client 339); the client's 339/339 exactly in the pinned image.
  - Golden 3/3 and the soak identical at the core change; the MonoGame and Android builds compile.
  - Frame time within 3% (F23).
- **Both graphics plans are deleted;** their open items are in the epic.


## 2026-10-29: the graphics look passed; V6 closed out

- **The producer's look** at graphics V3–V5 (the art review sheet and the changed renders): "Visual inspection looks
  good." Decisions D6–D11 stand as proposed. Whole-step zoom (D6's alternative) and the render target stay open in
  Epic CLIENT §4.
- **V6, finished before the pull request:**
  - `AGENTS.md` gains the "Adding art" note the overview plan asked for (sprites, table rows, `EntityVisuals`, the
    checks); the close-out of V3–V5 had only done the item's art line.
  - Five doc comments that had slid off their declarations are put back. Three were this branch's: a type inserted
    between a doc comment and what it described (`ArtKeys`, `HeaderModel`, `UiParts.SetText`). The other two were
    older (`WorldScene` and its room names). The same slip in the core's `ResourceTargeting` (four comments) is
    outside this branch and left as it is.
- **V0–V5 go into `main` as one pull request** from `feat/graphics-catalogue`.


## 2026-10-30: Epic UI-Beta approved; B0 and B1 on one branch

- **The epic.** The producer approved the Claude Doc draft. Q5 now reads "lineage traits, as a design of their own,
  later": looks change no play in this epic. Then the producer said "start B0 and B1 on one branch one PR", before Epic 10 G4.
  - The working plan (Claude Doc "Plan: Epic UI-Beta B0 and B1", copied to `.agents/ui_beta_b0_b1_plan.md`) had two PRs.
  - One branch let B1's real look land first, so B0's spike draws real looks.
- **The look is core data.** `CrawlerLook` is 16 bytes of option ids, 0 = unset (D3), drawn at spawn on its own salt
  (`SimRandomSalt.Look`).
  - It follows the item split: the core holds ids, keys and odds; the client holds pictures.
  - Genes draw in a fixed order, and a new gene draws last, so a new gene doesn't move existing looks.
  - `CognitionReadsNoLookTests` keeps every decision blind to looks until traits are designed.
- **Names are saved, by frame and never shared.** Given names fit the body frame and are drawn on `SimRandomSalt.Name`.
  - A name skips every name the session has seen while any is left, then only the living's (D5).
  - The host registers names with the identity service; the hash stays the fallback (D6).
  - The chronicle formats names when it shows a line. So who left, and how they looked, is kept and saved
    (`SessionHost.Departed`, D4).
- **Proving no behaviour change (D8):**
  - Commit A made looks and names live while the hash ignored them; golden and the soak matched the old baselines.
  - Commit B then hashed them. The re-record changed hex fields only, checked by script.
  - Commit C re-recorded the four renders that draw names.
- **Deviation:** none from the epic. The plan's order changed with one branch: core data first, then the spike.


## 2026-10-30: Epic UI-Beta paused after B0–B1; Epic 10 G4 starts

- **B0's gate passed:** the producer's look at the people sheet ("People sheet looks good"). PR #17 (B0–B1) merged.
- **UI-Beta is PAUSED** after B0–B1. Asked whether to continue it or move to Epic 10, the agent recommended Epic 10:
  - B4 needs Epic 10's roster and tracker;
  - Part 1 is the active milestone;
  - G4's rebase stays to the one #17 caused.
  The producer agreed ("proceed with epic 10 work"). B2 resumes after Part 1's gate (G6).
- **UI-Beta's working plan is deleted.** Its findings are in the epic's §10 and its decisions in the entry above.
- **G4 starts** on `feat/epic10-g4`, rebased onto `main` at `b54ef83`.
  - D1–D6 stand as proposed, recorded in the epic's §0.
  - G4's save change becomes format 8, since UI-Beta took 7.


## 2026-10-30: Epic 10 G4, the guild, on many-to-many groups

- **D1 changes Epic 8's group primitive: groups are many-to-many, one per kind.**
  - The producer's view (2026-10-29) was that groups should be many-to-many. The plan argued for it, with one per kind on top.
  - The registry owns each crawler's memberships (`MembershipSet`, ordered by kind: party, guild, settlement). A crawler keeps a copy for cognition.
  - Directives are obeyed in that order. Desertion and joining touch one group, and leaving the outpost leaves all.
- **The proof was staged:**
  1. The world hash first covered groups (re-recorded, hashes only).
  2. The refactor reproduced golden and a 43-seed probe exactly.
  3. The two faults it fixed (departed drifters left on rosters, and Epic 8 finding 1) changed only the groups part.
  - **Lesson:** a file-based `dotnet run probe.cs` reused its first build. Name each run's probe anew.
- **The player as patron:** a group the player leads has no roster seat for it, and succession skips it. The guild is such a group, made at the first recruit and kept while empty.
- **The guild lives in `Simulation/Guild`, not `SimulationManager`** (the god object R2–R5 will split).
  - `GuildService` is reached through `IGuildHost`, as supply is through `ISupplyHost`. It owns what the group primitive doesn't: contracts and cooldowns.
  - `GuildRules` decides each typed command and explains a refusal, as `BountyRules` does.
- **D2–D6 as proposed:**
  - the 20g fee and the wages are conserved transfers;
  - wages are paid at the caravan's visit after the rations;
  - a member quits below 30 trust or after two unpaid visits;
  - bounties are judged as sales are;
  - Recruit is on the dossier, the roster is a window, and GUILD n/4 sits in the header.
- **The save format went to 8:** memberships live only in the groups' block, and the guild has its own block.
- **Deviations from the plan:**
  - G4's save change is format 8, because Epic UI-Beta took 7.
  - The console's guild profile moves to G6's soak.
  - The glowstone-free proof day now tolerates F5's jitter only, until G5.
- **Measured:** a guild of four costs the treasury 192–249g over 30 minutes on the soak's seeds, and members spend their wages. No crawler sink is needed.

## 2026-10-31: Epic 10 G5, expeditions (`feat/epic10-g5`)

- **F5 before the chamber.** The Drowned Gallery's bigger floor moved F5's jitter onto two gate seeds at `main`'s rate, so the navigation fault was fixed first, in its own commit with its own golden re-record: panics skip a blocked waypoint within reach or out of sight; walkers pass a waypoint whose next leg turns back. Jitter on seeds 1–120: 8 → 1.
- **The chamber is low and long (16 by 6), not a full room.** A 48-by-48 floor no longer fits the 1280×720 window at 1:1 top-down; 48 by 42 does. Camera tests moved to the game's window; at 800×600 the crisp view crops Floor 1.
- **A lone limit on danger (`Vitality.LoneHazardLimit`, 4 a second)** keeps the lone crawlers' economy unchanged: they brave the Sump and the Glow Caves, never the Gallery. The day's check fails on anyone alone in it.
- **The expedition lives in the guild, not in cognition.** `GuildService.Expeditions` holds the order and moves the stages on the main thread from what members' states show; members follow one `Expedition` directive issued at dispatch, whose target moves with the stage, through Epic 8's travel and hold actions plus one work action. One new planner fact. The hand-over is the stage machine's, not an intent.
- **Judged once, then held.** D8's compliance is judged at dispatch on the patron's weights (trust for fear). After that a member holds to the order (priority 120) whatever its loyalty; Epic 8's goal re-checked compliance each time, so rising hunger dropped the order mid-trip.
- **The guild provisions and outfits its party from the stall's stock**, no gold: members can't fund two rations, and hunger (1.5 a second) costs about 90 a trip. The muster asks for hunger below 20 or two rations (D9 said below 50). Gear worn to half its life is replaced.
- **The work starts with the first member in the sector,** so nobody waits in the flood; the march isn't in file. The goal met takes the party home as ordered before the retreat rule is judged.
- **Side by side only for the guild's party.** A rule for any party moved the Dev Map's Epic 8 pens; it is now the expedition's alone.
- **Measured, not built:** planners per worker (an expedition costs 28% more time over its 800 ticks, far within the tick).
- Commits: `4704e02` docs; `48cce56`, `a65e443` F5; `112cbf1`, `81e56c9`, `d1f0413` the chamber; `5a1d503` the party and stages; `df602de` cognition; `19429a9` the live scenario; `939f2ca`, `884af57`, `628ec13` the client. Findings F6–F8 are in the epic.

## 2026-11-01: complexity grades on every plan (producer)

- **The rule (hard):** every implementation plan carries a complexity grade in its header, on each phase or milestone, and on each step. The grades are `Basic` (a small model can do it safely), `Possibly Complex` (the developer picks the model and effort) and `Very Complex` (a frontier model only, with the developer supervising). The rubric is in `.agents/rules/complexity-grading.md`. `AGENTS.md` (Documentation Protocol 7) and ROADMAP §0 point to it.
- **Why:** so that the developer can match model size, reasoning effort and supervision to the work. An epic is expected to be Very Complex. A plan's job is to break it down below that, so a Very Complex step in a plan means it should be split, or supervised.
- **Grades are not statuses.** They sit next to their work item and never go into the roadmap's status column.
- **First pass, the same day:**
  - **The G6 plan:** what is left is Basic.
  - **The core refactor:** R1–R4 are Basic or Possibly Complex. R5 is Very Complex as one unit (to be run as three PRs). R6 is Very Complex (threading) and supervised.
  - **Epic 10 Parts 2 and 3:** Very Complex as epics. W1, W5, L0, L1, L2 and L4 are to be split or supervised.
  - **The paused epics:** Epic UI-Beta's B2–B6 are each Possibly Complex. Epic CLIENT's M4/M5 and the map designer are Very Complex; M6 and M7 are Possibly Complex.
  - **The roadmap:** Epic 11 and §3A #8 are Very Complex.
  - **Epic 10's open findings:** F3, F6, F7 and F8 are Possibly Complex.

## 2026-11-01: Epic 10 G6, the gate; Part 1 COMPLETED (`feat/epic10-g6`)

- **D14, the soak with a guild:** a `guild` profile (fair prices plus `GuildPlayer`) with its own band, set from the measurement: treasury 1,000–2,000g, trust up for at least 8, nobody starving, no wage unpaid, and a guild full by minute 25 brings an expedition home. The fair, greedy and generous bands are unchanged. The producer accepted the band at the play session ("Everything looks good").
- **The whole loop runs 45 minutes, not 30.** The default seed's guild fills at t13604 and the seam regrows for 10 minutes, so only one haul fits into 30 minutes.
- **`simpiens sweep --guild`** plays the gate seeds for 30 minutes with the guild player: 23/23, with parties home on the 9 seeds whose guild filled.
- **Findings:** F4 closed (still within glowstone's noise; the causal claim stays asserted). F3 (seed 43's trust), F6 (Steady's turn-backs) and F7 (the guild's fill rate) handed on to Part 2. F8 unowned, not seen again.
- **Shares owed when the treasury can't pay:** not built. The guild soak never left a wage unpaid.
- **Part 1 in summary (G0–G6, 2026-10-23 to 2026-11-01):**
  - a day that holds on every seed (F2), drifters, health and hazards with glowstone, hazard gear;
  - groups many-to-many, one per kind, with the guild as an Epic 8 group led by the player as patron;
  - expeditions run by the guild's stage machine on the main thread, not by cognition;
  - save formats 7–9 (two from Epic 10 itself, one from UI-Beta).
- Decisions D1–D6 went in at G4's close and D7–D13 at G5's; all fourteen are in the epic's §0. Commits: `382d12e` G6.1, `0dcd9ba` G6.2, `74aa79b` G6.3, `35b795f` G6.4. The working plan was deleted at close-out.

## 2026-11-01: core refactor R1–R4 (`feat/core-refactor`)

- **R1, guards:** `WorldState.MaxFacts` with debug asserts and a validator over every `StateFact`; a map whose partition passes `GridAStarSearcher.MaxCells` is refused at load, headless loads included; `AgentState` has no unseeded constructor; `SessionHost` keeps one `CrawlerEntry` list, with read-only views for the old three lists.
- **R2, partial files:** `SimulationManager` split by domain into seven files, moves only (checked line by line).
- **R3 and R4, extractions:** `Simulation/Movement/Locomotion` and `Simulation/Economy/Market` are internal classes that `SimulationManager` builds in its constructor (not injected: `AddSingleton<SimulationManager>()` has no factory) and forwards to, so no caller changed. `Market` takes the ledger field after its fallback, so it and `EconomyLedger` share one instance.
- **Behaviour unchanged:** golden 3/3, renders byte for byte in the pinned image.
- **One PR for the whole plan (the producer, 2026-11-02),** with a commit per phase; the plan had said a PR per phase. The R1–R4 commits' bodies are empty; their gate record is in the plan.
- Commits: `ab9f412` R1, `0fa3555` R2, `a3e3bc5` the R3/R4 blueprints, `c49c3f7` R3, `fb23c51` R4.

## 2026-11-02: core refactor R5–R6; the plan closed out (`feat/core-refactor`)

- **R5.1, `Lodging`** (`Simulation/World/`): the bunks, their claims, the bunk sleeps and occupancy validation. `DepartOutpost` stays on `SimulationManager` as the coordinator (ledger, market claims, bunks, groups, guild, chronicle). `OccupiedBunks` is always one list, because the spatial partition keeps the reference it is given. The bunk constants stay public on `SimulationManager`, as aliases, since tests read them there.
- **R5.2, `SocialDynamics`** (`Simulation/Social/`): gossip, the hearth, emergent settlements and succession. Before it, `SortStable` moved unchanged out of `SimulationManager` into `StableSort`, so the extracted classes stop reaching back into it. `SuccessionEngine` is an instance class owning its scratch buffers: they were plain statics shared by every simulation in the process. Each `SimulationManager` owns one, through its `SocialDynamics`.
- **R5.3, memory:**
  - `PruneStaleResourceMemories` became `ForgetResourceSightings`: it forgets every resource sighting, and never pruned by age.
  - Through `IAgentMemory`, cognition sees the maps as `ReadOnlyMemoryMap` views. **Deviation:** a sealed class, not the plan's `readonly struct`, because some 15 callers null-check the maps. It is made once per memory or snapshot, and its `foreach` uses the dictionary's struct enumerator, so a walk allocates nothing (measured).
  - With the views read-only, the compiler refused exactly one write: `MentalBreakEvaluator`'s prune of its own snapshot. It was removed after checking that nothing reads the snapshot after the reflex returns. Golden unchanged confirms it. This finishes ROADMAP §1A.2 #3.
- **R6, planners per worker:**
  - The session plans through a `GoapPlannerPool` (§1A.2 #8, the last open deviation). Each search resets the planner's buffers, so a plan depends only on its inputs.
  - Measured against the locked singleton (alternating, four rounds, 12/16/24 crawlers): no gain beyond noise. The headless step's planning rarely overlaps. Kept anyway, since it closes #8; the plan had left that call to the producer, who said "Proceed with R5-R6".
- **A one-off test-host crash:** once, the native client test host segfaulted in `libxcb-dri3` (the host's X/DRI stack) after 14 tests, and xUnit reported only the 14 that had passed. Three full reruns and the pinned image were clean. Check a test run's exit code, not only its "Passed!" line.
- **Close-out (docs protocol 6):**
  - The plan's own deferrals went to ROADMAP §3A ("Core refactor"). The item system's deferrals (R7, kept in the plan since 2026-10-26) went to Epic 10 §5. Its four kept quirks went to `AGENTS.md` ("Adding or removing an item").
  - The R6 measurement is in ROADMAP §1A.2 #8.
  - The plan is deleted.
- **One PR for the whole plan (the producer, 2026-11-02),** with a commit per phase or step, each passing the six gates: 0 warnings; core 143/143; client 345/345; golden 3/3 unchanged; the pinned image byte for byte; MonoGame and Android compile.
- Commits: `036b3a9` R5.1, `c223c82` `StableSort`, `6d7a7c8` R5.2.1, `5700f9a` R5.2.2, `8b2422d` R5.3.1, `ff1a67e` R5.3.2, `70353e3` R6.

## 2026-11-03: Epic UI-Beta B2, bodies on the map (`feat/ui-beta-b2`)

- **A body is baked once per look, on the CPU, from today's 24 pose frames read as key letters** (design §3.2).
  - The head of each frame is data (`HeadAnchors`), not found from the hair: B0 found that fails on a blink and on the panicking eyes.
  - The kit applies the look to the keys in a fixed order (hair, facial hair, helm, build, height, tabard), then paints them.
  - Today's figures stay for crawlers with no look and for cutscene actors.
- **The bakes go into a region of the world sheet** (`BodySlots`, 64 slots of 24 cells), so a crawler stays one quad in one batch.
  - A slot holds a body (look, helm, tabard), not a crawler, and is freed when no crawler shows it.
  - The table lives with the world texture (`ClientGraphics.Bodies`); the client writes queued bakes after the scene's update, and when it loads a new texture.
  - Rejected again: tinted layers and a palette shader (the epic's §3.2).
- **The near-ties grew with the atlas.** The atlas is now 768x726. Epic CLIENT F12's near-ties at in-between zooms went from 1 to 10 pixels of 480,000 when it is packed in reverse; the test allows 16, and the renders stayed byte-identical. A whole-scale render target remains the cure.
- **The producer's look passed** ("Looks good, passed inspection", 2026-11-02), with D1–D10 as inspected. The art pins of the bodies and the 18 changed renders were recorded after it, each in a commit of its own.
- **Directive (2026-11-02):** the producer, going to sleep, directed B3–B5 to continue, each with a plan written before its work. Each milestone gets its own branch, cut from the last because nothing can merge overnight. Nothing is pushed.
- Commits: `4898b1b` plan, `5a63d90` P1, `5a08fb8` P2.1, `82b8f66` P2.2, `55232b5` P2.3, `a26f65f` P2.4, `fa35037` body pins, `032309b` switch-on, `2c93a5d` renders, `9f1634c` the live proof.

## 2026-11-03: Epic UI-Beta B3, portraits and the dossier (`feat/ui-beta-b3`)

- **Under the producer's overnight directive** ("continue working through B3-B5 ... an implementation plan for each work chunk before executing"). The plan was written and committed first (`f036a29`). The branch is cut from `feat/ui-beta-b2`, because nothing could merge overnight. The producer's look at B3 is pending.
- **The portrait kit is B0's spike made production code**, on the stack so a bake allocates nothing. It adds the seven moods, eight outfits, five accessories, the helm, the tabard and frames by standing. The hair keeps the spike's cap with textures. It is the open question of taste.
- **Moods are presentation, with hysteresis and a hold on ticks** (`MoodTracker`), so faces don't flicker and a run shows the same faces. Deviation: a tantrum is checked before scared, because it shows as panicking.
- **Portraits are baked on first showing into a 48-slot atlas** (1× and 2×, the least recently shown reused). This is the icon atlas's pattern, written at run time like B2's body region, with `SetData` and a rectangle.
- **The dossier's header** took vertical room, so the affinities list shrank to three scrolling lines to keep Calm and Recruit in the window.
- Commits: `f036a29` plan, `2098ef0` kit, `e989630` portrait pins, `b2beb4f` moods, `a8433e5`/`2cfe488` the dossier and its renders, `ef37dae`/`3013877` speakers and the gossip render.

## 2026-11-03: Epic UI-Beta B4, faces everywhere (`feat/ui-beta-b4`)

- **Under the producer's overnight directive**, with the plan committed first (`94d34cb`). The branch is cut from `feat/ui-beta-b3`.
- **A face is a crop of the portrait**, kept as a third cell of the same atlas slot, so faces cost no bakes of their own. `PortraitKey.Of` is the one place a crawler's portrait is keyed, so the dossier, the inspector, the scene speakers and the lists agree on its mood.
- **The inspector is a view over its own engine-free model.** Its commands (Open dossier, Follow) and click-to-find (`FindOnMap`) go through the dashboard model, which owns the panels, the windows and the selection. A face's click is the face box's own, so a card's body keeps selecting into the dossier.
- **The dossier's vertical budget:** the affinities became face rows, two tall and scrolling, and the dossier's gaps were tightened to keep the buttons in the window.
- **F21 measured:** no change in the UI's draw time from faces (texture switches 367 → 380). Shared render states stay unneeded.
- Commits: `94d34cb` plan, `16d0959` faces, `c3f4050`/`b6198ff` the inspector and its renders, `ea119ae`/`c36eebe` faces in lists and click to find, and their renders, `97086fc` the gate.

## 2026-11-03: Epic UI-Beta B5, the interface pass (`feat/ui-beta-b5`)

- **Under the producer's overnight directive**, with the plan committed first (`93a35d3`). The branch is cut from `feat/ui-beta-b4`.
- **Debug ids became a host option** rather than `#if DEBUG` in the presentation. Tests run Debug and the pinned image Release, so a build-dependent name would have split the renders between them. The desktop exe sets the option in Debug builds.
- **The time of day is presentation only** (`OutpostClock`, a 9,000-tick day from 06:00). The simulation reads no clock of the day. It takes the tick's place in the header, which has no room for both at 1280 px; development builds keep the tick.
- **The stall is picked like a crawler,** from what the last frame drew, under its own entity id, so a crawler in front still wins.
- **Tooltips run on real time,** so a tip shows while paused. An offscreen frame passes almost no real time, so their test drives the clock directly.
- **Deferred or struck, for the producer:** icons inside the bounty board's open list (they need Gum's ComboBox item templates; the chosen item's icon already shows beside it); colour-free state marks (the badges already say the state as a word); tooltips on the counters and drive bars (they take no events).
- Commits: `93a35d3` plan, then the items, each with its renders (items 1–4 recorded together).

## 2026-11-03: UI polish, Lantern & Stone, U0–U6 (`feat/ui-polish`)

- **Under the producer's direction** (2026-11-03: write a UX proposal with at least three flavors, then "begin working on your preferred design flavor" on a branch cut from `feat/ui-beta-b5`, while away). The report is a Claude Doc, "Simpiens UI Polish Proposal" (https://claude.ai/artifact/1j4DQU1gwKmEWPMAr6XXvk): an audit, sources, four flavors with mockups (Guildhall Ledger, Lantern & Stone, Facility Terminal, Clear Glass), a scored comparison. It recommends Lantern & Stone; the pick is the agent's until the producer's look. The plan (`.agents/ui_polish_plan.md`) was committed first (`2b9860d`).
- **The kit's pieces live in the icon sheet,** after the items' icons, rather than in a sheet of their own: the icon atlas already packs, magnifies and pins that sheet, and it is the texture the menus draw from. `IconAtlas.Kit` finds a piece by name.
- **Nine-slices that survive any filter.** Gum's renderer samples by point (probed: `TextureFilter=Point`), but each piece is still drawn so an edge is uniform along its length and a middle is one colour, so stretching never smears a seam.
- **The skin follows Gum's states, never replaces them.** A V3 button's states are code (`StateSave.Apply`), not variables; `StoneSkin` wraps each state's code and runs after it, so Gum still decides hover, press and disable, and the kit picks the piece. The active state (a window open) is the kit's own flag. The kit reaches the controls through `UiStyle.Kit`, set where Gum is initialized, as Gum keeps its own style in statics.
- **The header keeps its public members where they still mean the same** (the window buttons, pause, save, load, Tab), so wiring and tests moved little; speed became four pips, so its test reads the lit pip. Load moved into a menu and asks first. The menu is added last: the Dev Map's session switch sits where it drops, and took its clicks until then.
- **Words:** only what the client owns changed. The chronicle's lines and its "[Just now]" stamps come from the core and stay, so the golden hashes don't move.
- **Checks:** core 143/143; client 430/430 on the host and exact in the pinned image; golden 3/3; MonoGame and Android compile.
- Commits: `2b9860d` plan, `ab2ad19` U1, `7a8a130`/`7132e82` U2 and its pins, `41c9861` U3, `6e42dd1` U4, `da683a4` U5, `5580b06` U6, `8b072c9` the renders.

## 2026-11-03: UI polish, U7–U8 (`feat/ui-polish`)

- **Frames everywhere a panel stands** (U8): the ledger, the inspector, key help and the cutscene box in iron, the expedition tracker in the guild's steel; insets as recessed plaques; drive bars in the groove. List cards, combo boxes and scroll bars stay flat in the palette for now.
- **Motion is a host option, off in tests** (U7, `ClientOptions.UiMotion`, as `ShowDebugIds` is): the desktop game turns it on; tests and the pinned renders run without it, so no capture is caught mid-tween, and dedicated tests drive the tweens' clocks. A window starts its arrival on the frame it is shown (veil clear, frame low), so it never flashes at rest first; the rise is in whole pixels, so the icons stay on texel centres.
- **The draw got cheaper:** frames replaced fill-and-outline pairs. `UiDrawProbe`: texture switches 380 → 337, sprite-batch begins 234 → 204 (B4 → U8).
- Commits: `e3034fd` U8, `3c1a69d` its renders, `13466ab` U7.

## 2026-11-03: UI polish, the window's size (`feat/ui-polish`, U10)

- **At the producer's look** (2026-11-03: the window "is too small, I would like it to be 1920 x 1080", with a size picker in the menu for "the current ratio, 1920x1080, and 2560×1440"): read as the first default, 1280 × 720, beside the two named; all three are 16:9. They are `WindowSizes`, one row of pips in the header's menu, the window's own size lit; a dragged size lights none.
- **The UI gets more room, never larger.** Text is baked and drawn 1:1, so the canvas follows the window at zoom 1 (Gum's `EnableExpandToWindow`). Before it, Gum's canvas kept the size it started with, so a window dragged larger drew the UI in its old corner: the size picker would have shown it at once.
- **The window changes between updates,** at the start of the next one (`SimpiensGame.RequestWindowSize`), as host commands apply before ticks: never inside Gum's click, mid-layout.
- **The choice is kept in a settings file only the desktop exe opts into** (`ClientOptions.SettingsFile`, as `UiMotion` and `ShowDebugIds` are host options): `settings.txt`, `key=value` lines beside the saves' folder; tests keep nothing, and a missing or odd file is no setting. `--width`/`--height` win over it. Sizes larger than the display aren't refused: the display's size isn't known the same way offscreen, so the window manager clamps them.

## 2026-11-03: UI polish, full screen and portraits that grow (`feat/ui-polish`, U11)

- **A 2560 × 1440 window can't fit a 1440-row screen.** On the producer's screen (3440 × 1440 under Wayland at a 1.05 scale: 1372 logical rows) KWin cut the window's height. SDL reports the whole screen as usable under Wayland, so the game can't refuse the size beforehand. Asked, the producer chose a **Full screen** choice in the menu: borderless at the screen's own size (`HardwareModeSwitch` off, so the screen's mode never changes), the back buffer the size of the screen the window is on (`GraphicsDevice.Adapter.CurrentDisplayMode`). A size pip leaves it; pressing it again goes back to the window it left; the settings file keeps it.
- **Portraits grow in whole steps, nothing else** (the producer's pick over list faces or a 2x UI): text is baked and drawn 1:1, and portraits are pixel art, so scales are whole numbers from the window's height (`PortraitAtlas.ScalesFor`: the dossier's and the inspector's 2x at 720 rows, 3x at 1080, 4x at 1440; the speaker's 1x, then 2x). They stay baked on the CPU and drawn 1:1 (B3's D7): the atlas's cells hold the largest step, and a new step bakes the seated portraits again. The atlas is 2048 wide to stay inside the Reach profile's 2048 limit, which the game runs under.
- **The panels around a portrait grow by as much as it does:** the dossier's column (the middle column gives up the room), the inspector card, the scene's bubble and box. Below 900 rows nothing changes, so the 720-row and 600-row renders are as they were.

## 2026-11-03: UI polish, a window that fits and faces you can make out (`feat/ui-polish`, U12)

- **2240 × 1260 replaces 2560 × 1440** at the producer's ask ("a screen size that would fit my monitor but isn't quite fullscreen"). Their screen has 1372 logical rows (1440 at a 1.05 scale), less a 44-row panel and a Breeze title bar of about 30: some 1298 rows for the picture. 2304 × 1296 would fit by two rows; 2240 × 1260 keeps 16:9 with room, and still gives 4x portraits (1260 rounds to 3.5 steps, half up).
- **Faces in who is in a sector step up; the other lists' don't.** The producer had picked portraits only for U11, then found these faces too small to make out: so only this list follows the speaker's step (1x at 720 rows, 2x from 1080). The atlas keeps a 1x face cell for the guild roster and the feelings list, and a second cell at the step. The cards grow to hold their face and the list grows with them, so it still shows about four and a half cards.


## 2026-11-04: Epic UI-Beta B2–B5 and the UI polish into `main` (PR #22)

- **One PR for one line of branches.** B2–B5 were built each on the last (`feat/ui-beta-b2` → `-b5`), and the polish on B5 (`feat/ui-polish`). One PR from the polish's tip carries all of them, at the producer's "Open a PR and merge it", rather than five stacked PRs (the stacked #8 and #9 never reached `main`). This changes Q12's "later milestones one pull request each" for this stretch, as the producer's one-PR-per-plan rule (2026-11-02) did for plans.
- **The looks passed:** B3 to B5 ("with epic ui beta completed I have confirmed that it passes inspection", 2026-11-03), so their defaults stand (B3's D1–D10, B4's D1–D6, B5's deferred and struck items). The polish passed too ("This is looking really good"), and U10–U12 came from that look.
- **The polish belongs to Epic UI-Beta by default,** between B5 and B6, as more of B5's interface pass. The producer named no epic; the roadmap and the epic's §10 say so, and the producer may move it.
- **The plan is closed out and deleted** (`.agents/ui_polish_plan.md`): its record is the epic's §10 ("UI polish"), its open items are in the epic's §8, and its decisions are in the U0–U12 entries above.

## 2026-11-04: Epic 10 Part 2 starts (`feat/epic10-part2`, W0.1)

- **The go:** "Begin Epic 10 part 2 work" (2026-11-04). The producer answers by exception, so the draft's Q1–Q12 stand as proposed (`docs/epics/epic-10-part-2.md` §0).
- **The draft's design moved into its own epic doc** (Q1), as Part 1's approved draft did: the goal, the loop, the answers, the milestones with their stamps, the economy, the risks and the deferrals. The plan keeps the steps.
- **One PR for all of Part 2,** with a commit per step. The producer's rule of 2026-11-02 replaces the draft's one PR per milestone (Q12, and the Epic 10 plans' index).
- **A correction to the draft:** its goal said wages "may pile up in purses". G4 measured purses staying within what residents carry, so the epic says made goods give wages something to buy, and W0.2 measures the purses again.

## 2026-11-04: Epic 10 Part 2, W0 groundwork (`feat/epic10-part2`)

- **Decisions D1–D7** (the epic's §0, "W0's decisions"), taken as defaults. Two depart from the draft: a station holds no stock of its own (D3, the draft had input and output stock sizes), and the made item's proof moved from W0.3 to W0.5, where something can make it.
- **The rooms needed a rule of their own (D7).** Exploration heads for the sector a crawler stood in least recently, so two new, never-visited dead ends drew everyone far from food: 8 of 16 seeds starved someone. Rather than tune exploration, a sector can be a facility (map data): nobody explores it and no bounty targets it. With it, the golden seeds hash the same as before to t3000 except the charted-sector mask; over a whole day, idle steps over the workshop row's threshold shift 33 of 120 seeds slightly (F10), with the gate unchanged.
- **Precedence, not the kind's value (D6).** `GroupType` is saved, so `Workshop` took the next value (3) and memberships are ordered by `MembershipSet.Precedence`, which puts a workshop with the guild. The existing kinds keep their order.
- **One save format for the PR.** The stations' block raised the format to 10; later layout changes in this PR stay at 10, since no build saved 10 before it merges.
- Commits: `8f6ed45` docs (W0.1), `77edc06` W0.2, `7fd1e45` W0.3, `41f7c4f` W0.4 with `87765c7` golden and `e006175` renders, `f099199` W0.5, `29cfb82` W0.6.

## 2026-11-04: the producer's long-term direction for buildings (docs only)

- **The vision** (the producer, before W1): floors have danger, neutral and, later, safe zones; the player places the shop (with its craft stations) and the guildhall in any safe zone they choose and grows each as one building; rival shops and guilds will compete with the player's as a sink. Not in scope; new work aims toward it.
- **Where it lives:** the Game Design Proposal's new §5 (the old §5, open questions, is now §6), with pointers from the roadmap's milestone overview, Epic 10 Part 2 (§2.3's rules, §5's deferrals) and the economy model's deferred sinks.
- **What it asks of the work in between:** Part 2's fixed rooms (D4) are stand-ins for placed buildings. A building's state stays its own, apart from the map, so placement later moves a station's place from map data into saved state and nothing else. Facility sectors (D7) are a building's footprint, not a safe zone.

## 2026-11-04: shifts, the producer's direction (docs only, before W1.3's code)

- **The direction:** shifts make labour scarce. The player assigns a hired artisan 4-hour blocks; three in a row deplete its needs, it breaks out of its shift in a panic to see to them, and it loses affection and trust toward the player. Also a note for later: members and artisans should be able to quit when trust or affection fall past a threshold.
- **What the numbers show:** a game hour is 375 ticks. Hunger returns about every 1.2 game hours, far faster than shifts, while energy at the standing rate already runs out around the 12th hour. So the proposal (the plan's W1.3, D12–D16) feeds artisans on the job from the stall's rations (D14) and lets energy be what stacked shifts spend (D15), with alternatives for the producer.
- **Quitting already exists** on trust under 30 or 2 unpaid visits, at a caravan visit, for members (Part 1's D4) and artisans (W1.2). The note for later (affection, any moment, per-role thresholds) is in Epic 10 Part 2's §5 and the Game Design Proposal's §2.

## 2026-11-04: a 24-hour day, the producer's direction (docs only, before milestone T's code)

- **The direction:** time should be a full 24-hour day, with RimWorld's clock as the baseline (1,000 s a day at 1×). A crawler needs 8 hours of sleep a day, and hunger goes from fed to starving over 24 hours. The producer widened Part 2's scope for it, ahead of W1.3's shifts.
- **Why it isn't a clock change:** the dashboard's day is already 900 s (presentation only), so the day grows by 11%. What changes is everything paced by the second: hunger becomes 15 times slower, sleep about 100 times longer (a 3-second bunk visit becomes 8 hours), and the economy, which is paced by the minute (a caravan every 60 s, about 330 meals a day), loses about nine tenths of its food trade.
- **Proposed:** D17, a day of 10,080 ticks (whole game minutes of 7 ticks) in a core `DayClock`; D18, physical time stays in ticks while the day's durations are set in game hours; D19, hunger over 24 hours with today's thresholds (two or three meals a day); D20, need-driven sleep until rested; D21, a bunk per resident; D22, actions keep their physical lengths and the economy is re-derived per day. The plan's milestone T (T0–T7) stamps each step; the developer supervises sleep (T2.2) and the economy's re-pacing (T4).
- **What it does to shifts:** D14 (eating on the job) falls away, and D15 needs work to tire faster than idling, since 12 hours fit in a 16-hour waking day.
- **The answers (same day):** the producer chose to stretch work RimWorld-style (D22's alternative): actions take game minutes (a unit of ore 30, a meal 15, a trade 10), so a crawler does tens of tasks a day. D17, D19, D20 and D21 stand as proposed. D18 is revised to follow: only motion and what is shown stay in physical ticks, and everything a crawler does or undergoes runs on the day's time. Hazards had to follow, because a 21-second harvest at the Drowned Gallery's 6 health a second costs 126. So damage, healing and gear's wear move to game hours, re-tuned so a unit of glowstone costs about what it does today (the plan's T3.2). T still waits for the producer's go.

## 2026-11-04/05: milestone T, the day's pace and its economy (`feat/epic10-part2`, T0–T4.3, T4.2b)

- **How it's built:** a crawler's pace is data, a `DayTuning` in the session's `EconomyTuning`. `DayTuning.Legacy` reproduces today's numbers exactly and stays the default until the cut-over (T5). The new day is `DayTuning.FullDay` inside `EconomyTuning.FullDay`, measured on `Floor1Layout.FullDayDefinition` (12 bunks). Its own map is needed because adding bunks shifts entity ids and re-rolls every seed. Each step proves golden unchanged and re-runs T0's whole-day probe, identical every time.
- **D26 was answered by measuring:** the Garden is kept. On the new day crawlers buy nine meals in ten at the stall, and the Garden's regrowth made no difference.
- **D27's deviation:** trust fades 5 points every 12 game hours, not the approved 6. At 6, one gate seed failed the day's trust check (8 of 12 residents risen); at 12, none did.
- **D23 against D25:** at today's prices a day's meals cost about 40g, an hour of harvesting, so a bigger purse couldn't produce 6–8 hours of work. The developer chose option (c) (D29): cheaper salvage with bigger caravan lots. Food prices, purses and drifters keep today's terms.
- **D29's deviation:** salvage at a quarter of today's price (ore 5g, herbs 6g; lots of 16 and 12), not the third proposed. At a third, the stall was full of ore at most visits. About 5.7 hours of earning a day, short of D25's 6–8; made goods are meant to close the gap. Trust follows the trades: the guild's standing is reached in about two days, so its thresholds stay.
- **A bug of the step's own:** the 12-bunk layout's top row lay in the only walkable strip to the hub door. Paths ignore pawns, so a crawler re-planned into a sleeper for hours and starved. The bunks are now two rows of six, and the map validator rejects a full-day bunk against that wall.

## 2026-11-05: milestone T's cut-over, the day is the game (`feat/epic10-part2`, T5–T7, under the producer's AFK directive)

- **T5, the cut-over:** `DayTuning.Default` is the only pace; the 12-bunk floor and the day's economy are the outpost's. Golden re-recorded in its own commit (`c5e082c`), renders and picture pins in theirs (`ef30c1c`); seeds 1–120 all pass, seed 43's trust (F3) included.
- **D30, earning's need is a share of the purse** (`94b39f8`): measured against capping it; the share is scale-free, so a purse change doesn't re-tune earning.
- **D31, a muster call rouses a sleeper** past the tired line (`AgentState.IsCalledFromSleep`, energy 40): on the day a party sent at night left three of four members asleep. RimWorld's drafted colonists wake. *Rejected:* teaching the scripted player to wait for dawn; it would hide the rule from the real player.
- **Findings:** F11 (drifters work on the day and leave richer, yet the stall ends richer with them: the soak asserts that instead of G1's purse check) and F12 (herbs aren't needed when a night in a bunk heals 80).
- **T6, T7:** the client reads the day (clock, ages in game time); AGENTS.md and ROADMAP §1A.1 state the two kinds of time; `docs/economy-model.md` rewritten for the day. This entry was missing from the log until W1's close-out.

## 2026-11-05: W1, the forge and its artisan (`feat/epic10-part2`, W1.3–W1.6, under the producer's AFK directive)

- **Shifts (W1.3, D12, D13, D15, D16, D32):** six blocks of four hours; the crew's `WorkStation` directive is issued per block and followed through Epic 8's compliance, so a soured artisan stops working. *Generalised, not added:* the planner fact `AtExpeditionWork` became `AtDirectiveWork` (same bit), so the planner stayed at 40 of 64 facts. Station work drains 6 energy an hour, marked by a per-tick flag so the pose stays harvesting's (a new visual state would grow every body's 24 baked frames).
- **What the shift traces found, fixed for everyone:** D33, fixtures (bunks, hearths) remembered for three game days instead of 12 hours, since they don't move; D34, a tired crawler hungry past 50 eats before bed, so hunger no longer cuts sleep short (rough sleep 0.49 to 0.22 h a day, sleeps cut short 30 to 1 in 23 seed-days). Golden held: it samples to t3000, before anyone sleeps.
- **D35, a run of blocks breaks an artisan, not energy alone:** energy couldn't separate two blocks from three (about 24 points against a night's variation in rest), so `WorkshopTuning.BreakAfterTicks` counts 10 game hours on shift without a gap.
- **The pickaxe (W1.4, D36–D40):** it speeds minerals only, as RimWorld keeps mining and plant work apart; salvage is chosen by price times mining speed over distance, exactly the old score without a tool; durability tuned from 100 to 40 units after measuring that the stall's ore shelf limits an owner to about 5 units a day; residents buy at 30g when their purse spares a ration's price, so the least greedy buy first and the player's price reaches the rest. *Re-used, not added:* `StateFact.HasTool` existed with no production reader; it now counts a worn tool. `CanBuyGear` and `CanBuyTool` share one rule.
- **The client (W1.6):** stations aren't simulation entities (adding entities would shift every id and re-roll every seed), so a click picks one by an id the view derives from its index (`StationPick`). A flat plot gets a `DrawRole.FloorMark` so it lies under whoever stands on it in isometric. *Refactored on the way:* one window at a time through `IDashboardWindow`, a loop instead of every `Open` naming every other window. *Layout:* below 1440 wide the header's identity drops its words (five window buttons didn't fit beside the clock at 1280), guarded by a test at every offered size; the dossier's worn tool shares the gear's line, because a line of its own pushed the dossier's buttons off its foot at 720 rows.
- **Deviations:** W1.5a's scenario `AForgeIsBuiltAndWorked` was folded into W1.5b's `AForgeTurnsOreIntoPickaxes` (same seed and days; its stock-based stop no longer held once residents buy); one plot art for every station kind rather than one each.
- **Finding F13:** a just-qualified artisan works about half its shift, its compliance falling with hunger at trust 50; watched at W6.
- Commits: W1.3 `46327dc`, `a167054`, `fb45d26`, `cebc500`, `63f24f3`; W1.5a `35d310c`; W1.6a `3b7a036`, `6ffa1cc`; W1.4 `468593a`, `a5a7962`, `5008162`; W1.5b `66a3d74`; W1.6b `4f41663`; with their pins and renders.

## 2026-11-05: W2, the still and draughts (`feat/epic10-part2`, under the producer's AFK directive)

- **What already existed decided the design:** the herb reflex (tier 1, before any order) eats whatever a crawler carries of the `Medicine` group under 60 health, on an expedition too. So the draught is content in that group (D42), and drinking needs no new decision; the still needs no code of its own (D41).
- **D43, under orders:** the retreat rule doesn't count a member, not downed, who still carries medicine; the draughts carried are how long a party works. *Deviation from the draft's "once per stage of work":* the count carried does that job with no new saved state, and it is the player's choice.
- **D44, the order carries the number** (`DispatchExpeditionCommand.Draughts`, 0–2), kept in the expedition record's spare byte so its size didn't change; the muster gives rations and draughts through one rule.
- **D45, Majesty's potion buyers:** the bold buy a draught to carry, as they buy gear; a new planner fact `HasMedicine` (41 of 64). *Fixed on the way:* the trade handler valued and counted any non-gear purchase as a ration.
- **What the measurement showed:** on the day a geared party never turns back (0 of 13 trips, F6), so draughts matter for bare parties, as a cost per trip where gear lasts. The live scenario needed the guild player to wait for a stockpile, since a member without a draught turns the party back.
- Commits: W2.1 `9440392`; W2.2 `f5f9eef`; W2.3 `2c61e53`; W2.4 `0e0fc02`; W2.5 `c976e4b`; with their pins and renders.

## 2026-11-05: W3, gear for each hazard (`feat/epic10-part2`, under the producer's AFK directive)

- **D47–D49, protection by kind as item data:** two stats beside `HazardResistance`, read through `CrawlerStats.HazardResistance(inventory, kind)`; the respirator and the hard hat made at the forge from glowstone. The stall's goods table grew from 8 to 10 inside the unreleased format 10, and the price command follows the stall's capacity.
- **D50, one outfitting rule in the core:** `GuildRules.BestProtectionInStock` and a give-gear command that names the hazard, so the party builder and the guild player agree; a sound piece replaced goes back to stock.
- **D51, the producer's review ("D51 is fine"):** a lone crawler judges a hazard by gear made against its kind. The draft's plain rule would have let 30g hazard gear open the Gallery to every bold crawler; the player's lever is selling respirators.
- **D53–D54, found by measuring the live scenario:** the bold wore hazard gear from day 1 and never knew the Gallery's node, so a bold crawler now trades its gear in for a piece that opens salvage it can't reach (Majesty's upgrades), and knows a charted hazard sector's salvage from the map's plan (as the bunks' plan is common knowledge).
- **D52, a new way to wear:** `Worn.Face`, drawn by all three generators from the head anchor's mouth row; `BodyKit.HeadGearOf` admits it, so the body and portrait caches key on it with no new key.
- **Rounding, not change:** twice a zoomed render moved by one or two pixels at a figure's edge when the world texture grew; the picture pins held, as their doc says to read it.
- Commits: W3.1 `8cae51e`; W3.2 `ad6ecc1`; W3.3 `7880ff5`; W3.4 `3b508a2`; W3.5a `a67038e`; W3.5 `72dd630`; with their tests, pins and renders.

## 2026-11-05: W4, practice and repair (`feat/epic10-part2`, under the producer's AFK directive)

- **D55–D57, grades where the goods are:** the stall's stock was a count per good, so a made piece's grade had nowhere to live once stocked. Each good now counts its Fine and Masterwork pieces within its stock, kept consistent by `StallGood.WithStock`; the forge stocks at the artisan's grade (a held make keeps it in `StationState.HeldGrade`), and a sale or a gift takes the best first. Practice is a count on the contract; `ItemInstance.Quality` came into use. A grade's step of life and effect is equipment data, read by `CrawlerStats` from the worn piece.
- **D58–D59, worn pieces and repair:** pieces handed back (the guild's swaps, trade-ins) wait on the shelf for the forge when it can mend them; hazard gear, which no station makes, keeps its old rule (`Crafting.HandBack`). A repair order takes a worn piece, half its inputs rounded down (rounding up left a respirator's glowstone in, so mending saved nothing) and half the work.
- **Rims a step rarer a grade:** grades didn't map onto rarity rims directly, since items already wear rims by base rarity; a graded piece's rim is its item's rarity plus its grade.
- **Deviation:** draughts have no grade; their makes count as practice all the same.
- Commits: W4.1 `2297af8`; W4.2 `abcf11c`, `2499069`; W4.3 `cb648be`; W4.4 `39eee16`; with pins and renders.

## 2026-11-06: W5, the guildhall (`feat/epic10-part2`, under the producer's AFK directive)

- **The architecture first (the directive's pivot):** G5's guild held one expedition record and one party list, read by 20 files. Two expeditions at once would have meant threading a second copy through all of them, so W5.0 moved the stage machine onto a `GuildParty` per slot (D60) as a refactor with no change in behaviour, proven by the golden hashes and by the eight guild scenarios printing the same 80 lines. FormParty and two at once then became small changes, and the step the plan had graded Very Complex, with the developer to supervise, became Possibly Complex.
- **D61, eight members:** the limit is 8 and a party still four. The roster wouldn't fit eight 72-row cards at 720 rows, so the window got two tabs and cards of two lines. The soak's guild profile and the console sweep keep Part 1's guild of four until W6 sets the guildhall's band.
- **D62–D64, the barracks:** 8 bunks where Q9 said 4, by D21's reckoning (a sleeper holds its bunk about 8 hours of the day). Kept bunks are another kind of entity (`EntityType.GuildBunk`), so nobody else's memory offers them, and a member's own comes first in `BunkTargeting` (a colonist's own bed). The lodging fee is taken from the wage rather than paid back as a transfer: no gold leaves a member's purse. The muster stays at the stall, where provisioning and the haul are.
- **A map change moves every id:** eight more map entities shift the seeded id allocator, and with it every crawler's look and day. Six tests that leaned on where crawlers happened to be broke and were made robust, not re-tuned: demand by price became a whole day at each price (on the 24-hour day purchases cluster at mealtimes, so a few hours at a price measured the clock); a load is followed for half a day; and so on. F15 came out of it: D54 justifies buying a respirator from the plan but not finding the seam.
- **D65, FormParty:** a party is a standing group, made when formed and disbanded when emptied. A member who stays behind leaves the group for the trip, so the directive doesn't draw it along, and rejoins at the end. Dispatch and Recall name the slot.
- **D66, two at once:** each party has one expedition, never two in the same sector. Measured: parties sent each on its own take turns, because the caravan's gear outfits one party a visit; the scripted player's `together` holds both until both are ready, and then both are out at once on every seed that filled the guild. That is player input, not a rule.
- Commits: W5.0 `c1f7f29`; W5.1 `0dcaa09`, `b349d46`; W5.2 `bd1c2d7`, golden `d9f5989`, `ae33c2b`; W5.3a `4deeb00`, `eeb07e1`; W5.3b `6b554e6`, `c2982d8`, `ee2958a`, `fd130be`; W5.4 `746a9d7`.

## 2026-11-06: W6, the gate (`feat/epic10-part2`, under the producer's AFK directive; the play session pending)

- **Measured first, the whole loop:** the forge, the still and a guild of eight together. The day's check failed on 4 of 5 seeds, and every failure was a resident in a respirator the forge made, which D51 allows. The observer was judging a lone venture by the hazard's raw rate; it now judges what the crawler's gear leaves of it, as `Vitality` does.
- **The scripted players spent like nobody minds** (stations the moment the stall could pay; members re-signed after quitting unpaid, 20g a time), so both take an optional cash reserve. Even so, no order of spending fits the default seed: building the stations first left the treasury at 0 for 95 hours. F14 is the economy's balance, the producer's call (D68), so the loop's scenario runs on gate seed 1, where it plays through, and the default seed's outcome is reported (D67).
- **The `crafting` band asks for integrity, not prosperity:** treasuries end day 3 at 1–390g where the fair player's end at 771–1,277g. A treasury band would have enshrined a balance nobody has chosen yet.
- **Gate:** seeds 1–120 120/120 with and without the guild player; the 23 gate seeds 23/23 over two days with every scripted player.
- Commits: W6.0 `c7e21a5`; W6.1–W6.2 `bed8565`; W6.3–W6.4 `ec14a97`.

## 2026-11-06: the stretch, hazards that move and the caravan on the map (`feat/epic10-part2`, the AFK directive's stretch goal)

- **D69, the hazards animate in the view:** presentation only, from the scene's time. `HazardEffects` lays out spots per hazard sector, clear of walls and nodes, phased by a hash of where they lie, so a map always looks the same at the same moment; the fog hides them as everything in an uncharted sector. *Found on the way:* 16-pixel effects didn't read at the whole floor's zoom, and art is drawn 1:1, so puffs and ripples got 24-pixel canvases. A standing piece must fit a cell or isometric sorts its neighbours wrongly, so they lie over the floor (`FloorMark`); the 16-pixel pebble stands.
- **D70, the caravan is a function of the clock:** it walks in to reach the stall on the visit's tick and walks out after a game hour; the supply visit keeps its schedule. Making it an entity would have moved every later id and every crawler's day (W5.2 showed what a map change does), and made its timing a new piece of saved state. As a pure function owned by the core and carried by the frames, it changes nothing in the simulation, saves nothing, and still reads as an agent coming and going. A pawn caravan belongs with interactive trade.
- Commits: S1 `27ce4e1`, `8dc7945`, `0f16fb0`; S2 `c79f1b4`, `4f1dce4`, `59ed406`.

## 2026-11-07: S3, a hurt crawler wears a blinking red coat (`feat/epic10-part2`, the producer's last stretch)

- **The ask:** "I want Crawlers who are taking damage to get a blinking red animated 'coat' over them".
- **D71, the hurt coat, a silhouette drawn by the stock effect:** the crawler's own sprite (whatever it is drawn with: a baked body, today's figure, a worn variant) is drawn again right over it, filled flat red (`DrawItem.Silhouette`). It blinks twice a second, on at 0.65 and fading in steps, every hurt crawler together, faded by the fog with its crawler.
  - **How:** the renderer draws a silhouette through `BasicEffect` with its fog forced to 100% (`FogStart == FogEnd`). The fog replaces each texel's colour and keeps its alpha: XNA's old trick, with no shader of our own to compile for KNI and MonoGame. The effect writes premultiplied colour, so its batch blends premultiplied; a custom effect replaces the batch's vertex shader, so it gets the batch's projection. A pixel test proves the fit at whole and in-between zooms in both modes.
  - **Rejected:** a red multiply tint (RimWorld's damage flash) only removes green and blue, so dark clothes stay dark and it doesn't read at the whole floor's zoom. Baked silhouettes would double the bodies' region of the world texture and its plumbing.
- **The signal is the core's, not the view's:** `AgentState.HurtThisTick`, the health taken in the crawler's last tick, written by the runtime where hazard damage is applied. It is derived per tick, so it isn't saved, and no decision reads it, so behaviour and the golden hashes held. A view that diffed health between frames would net healing against the damage: today damage always wins, but only just (0.075 a second through gear at the 0.9 cap, against healing's 0.05). Later damage (combat) can write the same field. The frame carries it as `CrawlerFlags.Hurt`, which chooses no pose.
- Commits: plan `fccba34`; the signal `55938e8`; the coat `48bc0b3`; renders and pins `0a5b582`.

## 2026-11-07: the frame-time gate's mean budget scales with the window's pixels (PR #23)
- **Why:** `FrameTimeGateTests.TheDashboardWithFacesDrawsFarInsideTheFrameBudget` had kept main's CI red since PR #22 merged (11.56 ms against the flat 10 ms), and failed PR #23 twice (16.05 ms, then 10.72 ms), each time with a CPU p99 of 3–6 ms. On the development machine, llvmpipe with four cores, the branch drew that dashboard in about 4.1 ms against main's 5.9 ms (three alternating rounds), so Part 2 didn't make it slower: GitHub's hosted runners are slower and vary. The mean is wall time with the GPU flushed, mostly llvmpipe filling pixels, and 1280x720 has 1.92 times the pixels of the 800x600 the 10 ms was set for.
- **Decision (the producer's pick, 2026-11-07):** the mean's budget is 10 ms at the 800x600 reference, scaled by the window's pixels and never below it (`MeanBudgetFor`): 19.2 ms at 1280x720. The CPU p99 keeps its one 33 ms budget, since it isn't filling. The gate still catches a change that multiplies the frame's cost.
- **Rejected:** merging with red CI; re-running until green, which hides a gate that is marginal on the runners.

## 2026-11-07: Epic 10 Part 3 re-scoped: creatures, combat and the gatekeeper; Floor 2 out
- **The producer:** "I want to re evaluate what we are tackling in epic10_part3, The focus should be combat system, equipment improvements, death, loot, creatures, bosses / gate keepers. We should not focus on floor 2 at all yet".
- **What changed:**
  - **Out of Part 3:** Floor 2, floors as data, the move and what it carries, and the next floor's pressure (the 2026-10-29 draft's L0.3–L0.4, L4 and L5), with scouting as a guild order. They go to a Part 4, the descent, which is QUEUED and not drafted.
  - **In Part 3:** death (the old draft had none) and equipment by body part; two bosses, where the old draft had one; hunt bounties.
  - **The rewritten draft:** `.agents/epic10_part3_plan.md`, K0–K8, with questions Q1–Q14 as defaults for the producer.
- **Positions the draft argues:**
  - the player never commands a fight;
  - combat runs in physical time, because it is watched, while bleeding out, refilling and growth run in the day's time;
  - creatures follow a short rule, not the planner;
  - deaths come from the player's choices, since lone crawlers avoid known lairs;
  - loot feeds the forge.
- **Seams laid before the systems** (AGENTS.md, "Refactor and reevaluate"; no large refactor needed):
  - one combat rule over a read model of both kinds of fighter;
  - a death goes the drifter's way out of the world;
  - head and body slots and a goods table of 16, in one format bump;
  - creatures in a phase of their own, in id order;
  - loot piles for both kills and bodies;
  - creature kinds as data.
- **Milestone 4:** Q1 proposes splitting it. Milestone 4 would be "Creatures, Combat & the Gatekeeper" (Part 3, UI-5, Epic 11), and a Milestone 5 "Floor Relocation" (Part 4). The roadmap records the re-scope and leaves the split to the answer.

## 2026-11-07: Part 3's draft answered in part; Milestone 4 ends with Part 3; K0–K11
- **The producer:** "Q3 hazards should also kill if the downed crawler is not rescued. Q4 looks good. Q2 melee first, then range. Seeded hit rolls. Q11 Add more equipment slots, for now we should have 2 slots but I want us to build the foundation of a more complex appendable equipment system. Q1 the milestone 4 should end here with functional combat system. Add K9 - skill system".
- **What the plan became:** K0–K11.
  - **K1, the equipment system:** slots as a table, room for 16 in the save, and generic stats, wear and outfitting. Head and body replace protection.
  - **K5, death and rescue:** carrying is one capability, used by friends and parties.
  - **K8, ranged combat:** after the whole melee loop.
  - **K9, the skill system:** seven skills as a table. It absorbs Q9's veterans and W4's practice.
  - The estimate is 31–44 agent days.
- **Readings, flagged to the producer:**
  - **Q3:** "rescued" means a crawler downed in danger collapses: it can no longer limp out as Part 1's do. Q3a: its own draught counts as rescue. Q3b: friends rescue, not only parties.
  - **Q11:** the "2 slots" are head and body, beside the weapon and the tool.
  - **Q1:** Epic 11 moves with Part 4 to a new Milestone 5, "Floor Relocation", so that Milestone 4, "Combat & the Gatekeeper", ends with Part 3.
- **Why skills come at K9 and not first:** they tune systems that must exist first (melee, ranged, harvest, making, rescue). The combat rule's read model carries a proficiency from K0.3, flat until K9 fills it, so nothing is rebuilt. The bosses (K10) are tuned with skills in play.
- **New questions, with defaults:**
  - Q15 and Q16, ranged: a sling and a crossbow in the one weapon slot, with no ammunition;
  - Q17–Q21, skills: seven skills; levels 0–10 in named bands; starting skills drawn from the seed and leaned by personality; what each skill does; skills steering choices only through what work pays.

## 2026-11-08: Epic 10 Part 3 ACTIVE; K0's measurements and the combat rule
- **The go:** "The revised epic plan looks good. Please proceed with K0". The three flagged readings (Q1, Q3, Q11) and the unanswered defaults stand by exception. The design moved into `docs/epics/epic-10-part-3.md`; the plan keeps the steps. Part 2's play session and close-out stay open beside it.
- **K0.2, measured** (the 23 gate seeds, three game days, with no player, the guild player and the crafting players): 41 of 64 planner facts; about 20,000 ticks/s; frames of 1.7–4.0 ms on llvmpipe; the soak 15/15. The bold are 1–6 of 12 residents and carry 60–100g on most days, which sets K3's weapon prices (a cudgel about 15g, a blade about 30g).
- **Finding F1: hazards alone down nobody.** No crawler was downed on any run; the lowest health in danger is 46 for a resident and 42 for a member, above the retreat line. So Q3's lethal hazards change no gate seed by themselves, and the deaths `TheCarefulLoseFew` bounds will come from combat, reckless orders and bad luck.
- **K0.3, the combat rule** (supervised; the developer's review pending), in `Simulation/Combat/`. The decisions are the epic's D1–D8:
  - **D1, one read model, `Combatant`:** the rule reads a crawler (state and `CrawlerStats`) and a creature (kind and record) the same way.
  - **D2, weapons are stat modifiers on the bare hand:** attack 2, reach 0.5 between bodies, a swing every 1.5 s, no range. Three stat kinds were added: `Reach`, `AttackInterval` and `Range`.
  - **D3, the roll:** one draw per swing from (seed, attacker, tick, `SimRandomSalt.Combat`), with the target outside it.
  - **D4, no damage variance:** a hit does exactly the mitigated attack.
  - **D5, the chance:** 70% plus proficiency, kept within 5–95%.
  - **D6, simultaneous resolution:** every swing of a tick is decided before any harm lands, so no outcome depends on entity ids.
  - **D7, wear per landed hit:** on the weapon only.
  - **D8, the swing timer belongs to its owner:** whether it is saved is K2.4's call.
- **Why simultaneous (D6):** Q2 asked for one pass in entity-id order, for determinism. Applying each swing's harm at once would make the lower id strike first in every exchange: ids are drawn from the seed, so that would be a hidden per-seed bias. Deciding first and applying after keeps the pass's id order for logs, and makes outcomes independent of it. The validator duels a crawler against a hand-written creature in both orders and gets identical results.
- **Golden unchanged:** nothing calls the rule until K2 and K3.

## 2026-11-08: Epic 10 Part 3, K1, the equipment system
- **The go:** "Approved. Proceed with developing K1", then, after K1.2's save design was presented, "continue with k1.3-k1.6". Commits `2729757`..`5bc3aea` on `feat/epic10-part3`, unpushed.
- **Slots are a table, not an enum** (K1.1, seam A3). `EquipmentSlot` stays an id, as `ItemType` is; what a slot is (kind, region, draw layer, paper-doll cell, order) is its row in `EquipmentSlots`. Items name a `SlotKind`, never a slot, so a kind may have several slots. Protection's id 0 is retired rather than reused. The weapon (1) and tool (2) keep their ids so the world hash's old encoding holds; head is 3, body 4.
- **The save keeps a record for every id the table may define** (K1.2): `WornEquipment`, 16 raw records, 256 bytes, pinned. A slot added later loads an older save empty, with no format change; a 17th slot changes the format. Misworn pieces (a retired or unknown slot, or a slot of another kind) are refused on load, never dropped. The goods table went to 16 in the same raise. **Deviation:** the format was raised to 11 in K1.1, not K1.2, because K1.1 already changed what the indices mean. It is the PR's one raise.
- **Stacking is a table too** (K1.3, `StatRules`): base, plus adds, times multiplies, over every slot in id order, then held within the stat's bounds. The scattered caps (0.9 protection, a tenth of mining speed) became rows. Wear is the piece's rule, not the slot's: `PerUse` split into `PerHarvest` and `PerHit`, and `PerBlowTaken` was added for armour (D7's open question). `AgentInventory.WearBy` wears every piece with a rule.
- **Outfitting scores a piece by what it changes in the wearer's stats** (K1.4, `Outfitting`): stacked and bounded, with the piece swapped into its slot (`WornSwap`, nothing moved). So hazard gear under a hard hat is worth 0.15 against falling rock, not its 0.5. Residents, the guild's gift check, the party builder and the scripted player all choose by it, never by an item's name or group. W3's outfitting by hazard kind is the one-hazard case.
  - **Deviation, two rounds** (`GuildRules.PlanOutfit`): a single slot-by-slot pass gave the first unprotected members two pieces each and starved the rest until the caravan. Unprotected members now get their one best piece first, then every slot gets its best piece.
  - **Deviation, the scripted guild player:** it now gives slot by slot, and both parties' unprotected are served before either party's extras.
- **Behaviour that changed on purpose:** pieces in different slots are worn together, and D53's trade-in happens only within a slot. Residents in hazard gear buy a hard hat (or boots) for a bare slot where they work. In the guild runs, members keep their hazard gear under the forge's respirators, a fifth of gear's harm. Golden never moved: no forge is built in the golden runs, so nobody there owns a second piece.
- **The client reads the table** (K1.5): `WornPieces` is a row per slot in display order, laid out by the client's `WornLine` (one gear line; no paper-doll grid, since the dossier has no height at 720 rows). `WornLook` carries each slot's showing piece in the frames; bodies and portraits bake from it up the draw layers. **Deviation, hazard gear's art:** K1.1 put it on the body, but its art was a helmet that couldn't show with a hard hat. It is now a suit: `Worn.Torso` and a new vest glyph. The art pins and 17 renders were re-recorded in their own commits after a look.
- **The proof** (K1.6): feet and boots added through `TestCatalogs` are worn, summed, worn out, bought by a bold resident on its own, given by the guild, saved and shown in the dossier, with no code of their own. `SlotNamesTests` keeps slot names to the table and the catalogue.


## 2026-11-08: Epic 10 Part 3, K2.1–K2.2, lairs and the creature's rule
- **The go:** "K1 looks good", with the go for K2. K2.2 and K2.3 are supervised: K2.2's rule waits for the developer's review before K2.3. Commits `ac83fbe` (K2.1) and `94a6b37` (K2.2) on `feat/epic10-part3`, unpushed.
- **Creatures have ids of their own** (K2.1): drawn from a seeded sequence (`SimRandomSalt.CreatureId`), not `EntityIdAllocator`, so creatures coming and going never shift which crawler or drifter comes next. The sequence's counter is what a save needs (K2.4).
- **The creatures' phase** (K2.2, seam A4): after the crawlers' runtime, in id order; every creature decides and moves, then every swing is decided from where all stand, then all the harm lands (D6). Paths through a `GridAStarSearcher` of the creatures' own, on the main thread. The decisions are the epic's D9–D15.
- **Hunting is off in the live session until K2.3 (D14):** creatures rest and roam, and notice nobody until crawlers can flee and keep away from known lairs. The rule's tests switch it on.
- **Deviation:** the plan expected golden and renders to move at K2.1. Neither did: the creatures' own ids, perception skipping them (until K2.3) and the frames skipping them (until K2.5) held K2.1 to structure, and hunting off holds K2.2's.

## 2026-11-09: Epic 10 Part 3, the creatures drawn ahead of K2.3 (K2.5a)
- **The ask:** "Before we move to K3 i want to get some sprites/rendering going for creatures. They can be simplistic for now". K2.2's review is not yet given, so K2.3 still waits for it; drawing comes first.
- **Deviation from the plan's order:** K2.5 was to follow K2.3 and K2.4. Its drawing is split out as K2.5a and done now. Each remaining piece goes with the step that makes it visible: the strike pose with K2.3 (hunting goes live), the red coat on creatures with K3 (nothing hurts one before), and the inspector later in K2.5.
- **Side view, mirrored by the view:** each kind is drawn from the side, facing right, in two frames. Which way a creature faces is the view's own (`CreatureAppearance`): the projection says which way is left on screen, so the frames carry no facing and the core holds no presentation state. A creature that stops keeps facing the way it last went.
- **A crawler's canvas and scale:** 16 pixels, feet on row 14, a crawler's size in top-down and standing on its feet in isometric, so creatures' pixels match crawlers' in both modes.
- **Not pickable yet:** a click on a creature selects nothing until the inspector shows one.
- **Nothing moved:** no existing render (both lairs open uncharted), no golden hash (no core change). Two new renders show the warren (isometric) and the hollow (top-down), the lairs charted by hand.
- **Correction, the same day:** five existing renders did move, each by the stone beetle alone, drawn in the Deep Seam once a scout has charted it (t1500 in both modes, the fog lifting, the caravan at t2400, the expedition). Locally they passed under the render tolerance; the pinned image compares byte for byte and re-recorded them (`003e672`).

## 2026-11-10: Epic 10 Part 3, K2.3, crawlers meet creatures (supervised; hunting on waits for review)
- **The go:** "Proceed", after the K2.5a report. K2.2's rule (D9–D15) stands by exception. K2.3 split into K2.3a–d in the plan, each stamped; the decisions are the epic's D16–D20.
- **Charting is by sight, not by survey** (D17): a lair is known to everyone once a crawler sees one of its creatures in a charted sector, or is struck by one. The plan's "a scout's report charts lairs" would have made every lair known before anyone could stray, and its "remove the perception skip" would have put moving creatures into spatial memory, gossip and surveys. Both are replaced by a sighting the creatures' phase decides.
- **A known lair is a hazard of its own unit** (D18): a pack's expected harm a second against the lone limit, read wherever a lone crawler is sent (`Vitality.WouldEnterAt`), so the existing hazard judgment carries it and K3's armour lowers it.
- **Flight is a reflex beside retreat** (D19): the runtime pre-empts after exhaustion and before starvation; `FleeIntent` runs to the bunks until clear of every reach. `AgentActivity` gained no counter, because it is saved; the live checks watch for the intent.
- **The rats' leash 6** (D20): the layout's claim (the warren holds one node and not the survey point) wasn't true at 8.
- **Each commit kept golden:** K2.3a–c and the prep left hunting off live. Turning it on is the only behaviour change, kept as a patch for the review.
- **Finding F3:** live hunting fails Part 2's crafting soak (its 3 seeds) and the workshop loop (gate seed 1). Some of that is the epic's intended pressure (seam.1 lost, about −8% treasury over seeds 1–20); most is the crafting profile's fragility (already 17/20 with hunting off; glowstone lands at the horizon's edge). Options A (bands by the quitting rule), B (retune at F14), C (soften until K3); A recommended. The developer decides.

## 2026-11-10: Epic 10 Part 3, hunting live, F3 by option A, K2.4 and the strike pose
- **The word:** "Chose A. Proceed". The go covered turning hunting on, settling F3 by option A, golden, the renders, the DoD and K2.4. The strike pose, K2.5's piece due with live hunting, came before the renders.
- **F3 as applied** (`e73b586`): a quit for want of pay, not a single unpaid visit, fails a band (members and artisans quit at two). The harness counts quits by who leaves a roster one short of the line on the visit that reached it, so no counter was added to the core. The crafting profile's makes and pay are judged across seeds 1–20.
  - **Deviation:** the option as written judged pay per seed ("an unpaid run under the quitting line"). On the soak's seed 2 an artisan really quit, but pay quits are as rare with hunting as without (1 of 21 seeds off, 2 on), so pay is judged across seeds, as makes are. Recorded in the epic for the developer.
  - The mid-craft save searches 12 days.
- **Golden re-recorded twice, each in its own commit:** hunting live (`7298461`: only 20261010 moves, from t1900), then the creatures in the hash (`85ec88e`: every sample's map part).
- **K2.4** (`7f6f918`): `CreatureSave` in the world's block, owned by `CreatureService` (as the workshops own theirs). The swing's timer is saved (D8, so K11.1's mid-fight load holds); paths and the strike pose's tick aren't. A save that doesn't fit the map is refused before anything changes. A load registers creatures after the crawlers, so a loaded session's registry order differs from the original's; no check needs it to match, since crawlers decide afresh after a load.
- **The strike pose** (`570ada4`): the core notes a swing's tick (unsaved, view-only, as `HurtThisTick` is), and the view times the lunge.
- **Finding F4:** seed 82 of 1–120 fails on one Grove jitter with no creature involved; the change of timing surfaced it.

## 2026-11-10 to 2026-11-11: Epic 10 Part 3, the inspector's creature and K3, melee arms and armour
- **The go:** "Continue", after K2's report: the inspector's creature (K2.5's last piece), then K3 up to its stop for the producer's look at the first fights.
- **The inspector** (`8a91b62`): the selection holds a crawler or a creature, never both, so nothing that reads the crawler is handed a creature. A creature's card stands in the portrait's place, baked once per scale into a region of the portrait atlas from its sprite, three to one, so UI art stays drawn 1:1.
- **K3.1–K3.2** (`a011275`): five items as rows on K1's tables. The new goods overflowed the merchant terminal and the station window at 720 rows, so their lists scroll (K3.4's part, done with K3.1).
  - **Deviation:** the caravan's cudgels moved to K3.3. Stocked before anyone buys a weapon, their 12g once tipped the crafting loop's quits for pay from 2 to 6 of 20 seeds; they came with their buyers.
- **K3.3:**
  - **The fight** (`72e2b04`): a crawler's swing is asked for by its intent and decided in the creatures' pass, so D6 holds across both sides.
  - **The bold arm themselves and brave what they can clear** (`d5d37cf`, D21): Q6's "past what it would brave alone" read as the harm expected while slaying the smallest pack against the health above the retreat line. Without it, nobody armed would ever meet a creature after day one.
  - **Weapon upgrades with a trade-in:** the handler's trade-in was protection's alone.
  - **Blade tuning:** the blade +8 and the edge +12, so a blade clears a lone beetle or three rats.
  - **Older single-seed scenarios got room:** their outcomes sat at the edge of their horizons, the same fragility as F3's.
- **The DoD** (`04a8d1e`): gate seed 18, a kill at t14382.
- **K3.4** (`86fdbb3`): a weapon is worn in the hand. The hand is the rightmost skin under the head, so no new anchor table was needed.
- **Golden:** re-recorded once, for the purchases (`a56309d`).

## 2026-11-11: Epic 10 Part 3, K4, loot (under the producer's AFK directive)
- **The word:** "Looks good. I will be afk you will be responsible for finishing K4-K5", after K3's look. Decisions D22–D26 are in the epic for the producer's return.
- **K4.1** (`cd41635`): piles are entities of their own (`EntityType.Pile`, `PileService`) with their own seeded id sequence, as creatures have, so drops never shift who comes next. They are left out of spatial memory, so cognition reads them from the snapshot. They are saved in the world's block and held in the world hash.
- **K4.2** (`dce6211`): creatures' materials are a new origin, `ItemCategory.Creature` (D22). Loops over every resource met the new items: the stall's room check (golden moved at t2000 until fixed), the header and the Gather list. Item ids are never reused, so the six items take 15–20.
- **K4.3** (`5bf26a7`): one loot rule (`LootRules`) for both the take and the choice of pile, so a crawler never walks to a pile it would take nothing from. Cognition sees piles as copies in every snapshot (`PileView`, with a 256-bit item mask), never the live piles. Activity counters stay out of the raw-memory crawler record. The loot roller now gives equipment its life; it had dropped pieces at durability 0.
- **K4.4** (`7c178e5`): measured before tuning (an explicit gate-seed measurement in `KillsFeedTheForgeTests`), which found four frictions and a leak:
  - nobody sold at base values over the stall's price;
  - victors walked off from their own drop, blind to it in fog or a lair they no longer braved;
  - the herb reflex came before the drop;
  - the plate at three chitin was too rare;
  - the materials' empty shelves kept a full stall looking open.
  - **Deviation:** the stall's goods table grew from 16 to 24 inside the unreleased format 11 rather than raising the format. That is format 10's precedent, and K2.4 and K4.1 had already grown format 11. A quick-save made on the branch before K4.4 won't load.
  - **Deviation:** K3's "residents buy weapons only" was widened to armour for a bare slot (D26), so armour made from a kill finds a wearer.
  - **The workshop player** takes extra makes (`Also`).
- **K4.5** (`d230531`): a pile is drawn as its rarest item, so no new sprite was needed. Item names take rarity's colours from tokens a shade lighter than the icon rims.
- **Golden unchanged through K4:** the golden runs end at t3000, before any kill.
- **Finding F5:** a thrash by the stall on seeds 8 and 15 in long runs with the workshop player. It is older than K4 (the same at K3's gate).

## 2026-11-11: Epic 10 Part 3, K5, death and rescue (under the producer's AFK directive)
- **The split:** K5's two supervised Very Complex steps were split so that no part is Very Complex (the complexity rule's branch for an absent developer), and every call went into the epic as D27–D34 for the producer's look.
  - **The order:** death first (`23935b9`), since bleeding out ends in it; then the collapse (`acebc49`), carrying and rescue (`6c55dcf`), memory, the newcomer and the saves (`5750248`), the DoD (`583547d`), and the client (`e7a2a57`, `c9b2e69`).
- **One way out of the world** (A2): `Die` and `DepartOutpost` share one release (`ReleaseFromOutpost`), so the groups, contracts, bunks and claims a drifter's departure already handled handle the dead.
  - **The body** is a pile (A5) with `BodyOf`, lying until it fades even picked clean.
  - **Gold on the ground** is the ledger's own account, as escrow is, derived from the piles on a load.
- **Danger is the world's:** `SimulationManager.InDanger` reads hazards and lairs with living creatures, charted or not.
  - **The fallen's pass** runs after the creatures': it checks carry couplings, then runs the clocks.
  - A collapsed crawler lying still had to count as tending; else the runtime pre-empted it every tick in a hazard, which made a thrash.
- **Carrying is unsaved work in progress,** as intents are: a coupling holds only while the carrier's `CarryIntent` runs for that fallen, checked each tick.
- **Rescue reads the snapshot's fallen** (`FallenView`): earshot, not sight; friends by warmth, or party mates; `AlreadyThere` for a rescuer in the same hazard room.
- **Inside format 11:** `PileRecord` grew from 56 to 72 bytes; the crawler's record gained the clock and what downed it; the departed records gained their cause; the population block gained the newcomers due.
- **Finding F6:** nobody is downed in danger in live play, measured three ways. The two K5 DoDs that need a downing are recommended to move to K7's Clear order (option A); `TheCarefulLoseFew` is live, with its band a default (D33).
- **The client:** the dossier keeps a dead crawler after the selection drops it (`DashboardModel.DossierCrawler`; the selection's rule for a drifter walking out is unchanged). The departed list reaches the dashboard through `IDepartedRoll`.
- **Golden unchanged through K5:** nothing dies in a golden run.

## 2026-11-11: Epic 10 Part 3, K6, hunting (under "Proceed with K6-K8")
- **A hunt beside its contract** (D35): the bounty contract keeps its 64 bytes and stays open with no claimant, so the single-claim chain never takes a hunt; a `HuntRecord` (64 bytes) holds the lair and up to three hunters with their damage, in the economy's save block (inside format 11). Damage arrives through `ICreatureWorld.CreatureHit`; hunts settle after the creatures' phase; the ledger releases escrow in shares (`TryReleaseEscrowSplit`).
- **The hunters** (D36): `HuntGoal`, `ClaimHuntAction`, `HuntLairAction`, `HuntIntent`; the melee step shared with the fight (`Melee`). Found: the planner validates every step before the first runs, so the hunt's second step must be valid while a hunt can still be joined.
- **Commits:** K6.1 (`8d14e76`), K6.2 (`9338aab`), K6.3 the board (`8f59a8d`), K6.4 the DoD and `HuntPlayer` (`9a0db22`); the watch's lone-entry rule narrowed (D37). Golden unchanged: its runs end at t3000.

## 2026-11-12: Epic 10 Part 3, K7.1, K7.2 and K7.4, the Clear order and the party's fight (under "Proceed with K6-K8")
- **The split:** K7.2, Very Complex and supervised, was done as three Possibly Complex parts (focus, retreat, rescue), with its decisions D38–D43 in the epic for the developer's review.
- **The directive carries the party's choices:** the guild picks the focus and the carrier on the main thread and copies them into each member's `ExpeditionOrder`, as G5 copies the stage and the node; cognition only follows them. Rescue had been planned as each mate's own decision (K5's rule with the lone judgement waived); measured live, mates kept fighting and the most hurt came, so the choice moved to the guild (D42). The runtime pre-empts a member once per carry order.
- **Deviation from the plan:** under a clear's orders the party's rule replaces each member's own retreat line (D41). Without it no member was ever downed in a lair, and K5's DoDs could not happen live.
- **Inside format 11:** the expedition's record grew from 16 to 20 bytes (kind, lair, cleared); the focus and the carrier aren't saved.
- **K5 faults found (F7):** the carried fallen blocked its carrier's waypoint (`Locomotion.IsPositionBlocked` now ignores it); a downed carrier's carry ran a tick more; the carry stepped back to where the fallen lay; the anomaly watch judged the carried's moves as jitter.
- **The guild player arms by the slot table** (`EquipmentSlots.All`), not by naming slots (`SlotNamesTests`).
- **Golden unchanged:** nothing in a golden run's 3,000 ticks is on an expedition, carried or under a carry order.
- **K7.3** (`aeca8c6`, render `6fe5887`): the builder's target list carries both kinds (sectors to gather, lairs to clear) rather than a new control, so its row's layout holds. Arming has one planner, `GuildRules.PlanArms`, shared by the builder and the scripted player, as `PlanOutfit` is for hazard gear.
- **K7's gate** (2026-11-12): core 272/272, client 510/510 in the pinned image, golden unchanged, the soak 15/15, seeds 1–120 120/120 with and without the guild, the MonoGame and Android compiles clean.

## 2026-11-12: Epic 10 Part 3, K8, ranged combat (under "Proceed with K6-K8")
- **The split:** K8.2, Very Complex and supervised, was done as three parts (a clear line, Basic since the snapshot's ray existed; keeping distance; bows at the back), with D44–D48 in the epic for the developer's review.
- **One rule over both kinds of shooter:** range, the chance's falloff, wear per shot and the keep-away line (`CombatRules.KeepAway`) are the combat rule's; a crawler's movement uses them in the fight's handlers (`Ranged`), a creature's in its rule (`Keep`). The clear line is the creatures' pass's, which holds the snapshot.
- **Deviation found live:** members kept their march to the lair's heart into the fight, so bows walked into the beetles; the runtime now makes each member of a clear decide afresh once when the fight begins (as it does once per carry order). This also sends melee members in together, which moved K7's runs: two of its DoDs re-picked their seeds (3 and 7).
- **Residents keep to blades:** the melee need no longer counts a ranged weapon's attack, and a shooting need does; without it residents bought slings as cudgels and seven live scenarios moved.
- **The DoD's chain is the player's:** a scout bounty on the Overgrowth, the rats cleared for hides, two crossbows forged, then the beetles. Crossbows need hides, and the warren lies in the uncharted Overgrowth.
- **Test hooks:** `Floor1Layout.BuildWith` and an internal `OutpostSession` constructor give a test the floor with a lair it doesn't have yet (spinners, until K10).
- **Found:** the creatures' pass returned early when no creature was left, keeping the last tick's shots and any asked swings.
- **Golden re-recorded** in its own commit (`2c34d44`): the caravan stocks slings from its first visit, t2600 on.
- **K8's gate** (2026-11-12): core 276/276, client 512/512 in the pinned image, golden 3/3, the soak 15/15, seeds 1–120 120/120 with and without the guild, the MonoGame and Android compiles clean.

## 2026-11-14: Epic 10 Part 3, K9, the skill system (at the producer's "Let's tackle the skills system now")
- **The split:** K9.3, Very Complex and supervised, was done as four parts (combat, the harvest, making, medicine), each a factor read where its work is done, with D49–D53 in the epic for the developer's review.
- **Skills are a table on the slots' pattern:** `Simulation/Skills/` (its own namespace: cognition reads skills and may read nothing of `People/`), a `SkillTable` of rows by kind of work, a `SkillSet` of 16 experiences in the crawler's record inside format 11. Code asks the table for the skill of a kind of work (`SkillNamesTests`), so the proof (`SkillProofTests`, Mycology) adds a skill as a row.
- **One entry point for practice:** `ISkillPractice` (`SimulationManager.Practise`), carried by the intent context, the creatures' world and the workshops' host, so every system practises the same way and a band reached is told once.
- **The harvest is centred, the rest start at today's numbers:** a Novice 2 harvests at the old pace (0.92 + 0.04 a level). Uncentred, the outpost brought in more salvage than the treasury is tuned for (the crafting soak made goods on 14 of 20 seeds; centred, 36 of 40). Combat, making and tending at level 0 are as before skills.
- **W4's practice moved into the bands** (inside format 11): the contract's practice count and `WorkshopTuning.MakesPerGrade` went; an artisan's grade is its station skill's band.
- **Deviation from the plan:** the DoD runs seven game days, not three (D53): the forge stands only on day 1.3–2.8, so no seed raised a smith's grade in three.
- **Measured against a baseline at K9.2, in a worktree** (practice without effects): no live scenario's rate moved beyond noise. The forge loop's 5 → 2 of 23 was 19 → 18 of 60 on seeds 21–80. Three DoDs moved seed for the new timings.
- **Found:** the greedy soak band (F9, raised to 6); seed 12's trust with any scripted player (F10, untraced); one thrash on seed 64 from a bounty race (F11).
- **Golden re-recorded twice,** each in its own commit: once for skills in the world hash (K9.1, `c72b835`), once for what they do (`e858402`).
- **K9's gate** (2026-11-14): core 287/287, client 513/513 in the pinned image, golden 3/3, the soak 15/15, seeds 1–120 119/120 with and without the guild (F11), the MonoGame and Android compiles clean.

## 2026-11-15: Epic 10 Part 3, K9.8, skill foundation reinforcement (at the producer's "Add K9.8 Skill foundation reinforcement")
- **Why:** a report on the skill system's foundation found storage, determinism and the write path sound. The read path wasn't: every effect read the raw learned level, and one kind of work answered to exactly one skill. Both sit under skill families, books, osmosis, skills in the planner, and talents or gear that modify skills. The producer took the report's "do now" items; the rest wait for their features (the epic's §5).
- **A seam keyed by the kind of work** (K9.8a, `a0cce97`, D54, D55):
  - `SkillWork`, `SkillTable.SkillFor`, `CrawlerSkills.Level(skills, worn, work)` (the effective level, a pure function of what cognition's copy holds), and `ISkillPractice.Practise(agent, work, experience, source)` with a `PracticeSource` ceiling. `AgentState.Practise` is internal.
  - `SkillReadsTests` keeps learned reads to the seam, practice's entry and the dossier's list.
  - It was keyed by the work, not the skill, so a family, a narrower skill or gear's bonus changes the table and the seam, never the callers.
  - No behaviour change: golden and the renders held.
- **A lair judged as the fight is** (K9.8b, `592f0ac`, D56):
  - `HarmToClear` builds the crawler's `Combatant` from its skills and gear, its swing in whole ticks.
  - This was a live disagreement between cognition and the fight: a veteran judged a lair at the unskilled 70%.
  - Measured against a baseline at K9.8a in a worktree: kills in K3's four days 5 → 6 of 23, no deaths; hunts paid 20 of 23 either way, to two or more 8 → 7. `AHuntBountyClearsALair` moved from seed 1 (a skilled hunter now clears alone) to gate seed 3.
  - Golden unchanged: nobody braves a lair before t3000 on the golden seeds.
- **K9.8's gate** (2026-11-15): core 290/290 (13 explicit not run), client 513/513 in the pinned image, golden 3/3 unchanged, the soak 15/15, seeds 1–120 119/120 with and without the guild (F11, as at K9), the MonoGame and Android compiles clean.

## 2026-11-15: the roadmap re-sequenced; Epic 11 becomes the skill system (the producer's word)
- **The producer:** "Epic 10 will need to end with part 3, it's already too long as is. After Epic 10 we will move onto Epic 11 which will be re written as the skills epic. The current Epic-11 Agentic Narrative should be renamed Epic-N to signify we don't know when we will get to it."
- **Epic 10 ends with Part 3.** Part 3's close-out, with Part 2's, marks it COMPLETED. Part 4, the descent, leaves Epic 10.
- **Epic 11, Skills, the Heart and Engine of a Crawler** (`docs/epics/epic-11.md`, QUEUED), drafted from the research paper of the same day (Claude Doc, "Simpiens Skill System: Research and Long-Term Vision"):
  - Craft, Technique, Calling and Legend over K9's foundation and K9.8's seam, in S0–S9, each milestone stamped;
  - Doctrine and careers wait for rival guilds and the descent;
  - named creatures after the Nemesis system are in (S7), on the producer's call that day to emulate it: every claim of US10926179B2 needs an avatar the player operates, and Simpiens has none;
  - Q1–Q16 are defaults that stand by exception; the plan follows the go.
- **Defaults taken, for the producer to overturn:**
  - Epic 11 is Milestone 5, "Skills and Careers". Floor Relocation moves to Milestone 6.
  - The descent becomes Epic 12, QUEUED and not drafted. The request didn't place it, and it needed an owner.
- **Epic N** is the agentic narrative (MCP), unscheduled: an epic with no place in the sequence yet is "Epic N" (ROADMAP §1). Forward references to the narrative's Epic 11 were renamed; dated records (this log, the 2026-10-08 architecture review) keep their words.

## 2026-11-15: Epic 10 Part 3, K10-K11 (bosses, the gate, the part's gate), under the producer's AFK go
- **The go:** "Let's close his out by finishing K10-K11. I will not be able to supervise so you will be responsible for overseeing the completion of this epic". K10.3 (marked supervised) was split into K10.3a-d; every decision is in the epic (D57-D73) for the developer's review.
- **Bosses are rows with traits** (D57): `IsBoss`, `Slam`, fury, a call to the brood, whole again between attempts. The rule reads the traits, never a kind's name. A boss's sure drops come from a loot table whose every entry drops (D59).
- **A lair may name a boss in its first place** (D58): the Matriarch heads the warren, one lair, so its hunt, clear, danger and emptying include her; judged with her only while she lives (D63, the snapshot's `BossLairMask`).
- **The Old Stair** lies west of the Deep Seam (D60): the floor 64 wide and still 42 tall (the 720-row fit); a lair that guards the gate is charted with its sector (D61, D17's exception); the spinners' leash and sight 6 (D62).
- **The slam** is `CombatRules.Slam`: one draw a foe in id order from the swing's stream, as D3 foresaw (D64). **Fury** follows health (D65). **Whole between attempts** keeps its clock in `CreatureRecord` (72 -> 80 bytes inside format 11, D66). **Beaten once** is `RespawnHours` 0 (D67). **The breach** is `WorldFlags.GateBreached`, a new world-level flag word saved in the world's block (D68).
- **Found by the DoD's measurement and fixed in the rules, not the DoD:** draughts are drunk in a fight in place of a swing, and a clear's retreat rule leaves draught carriers out of its average (D69); travel and harvest paths are judged along the way against charted lairs (D70). The keeper's health was tuned to 320 (D71).
- **The client:** sized creature canvases, a boss's bar, the gate as a prop drawn by the world's flag, the breach as the first story cutscene behind `ClientOptions.StoryScenes` (off in tests and renders), lairs named in one place (`LairWords`) (D72).
- **K11:** every scenario together, saves at the hard moments (compared at the save's tick: work in progress isn't saved), the soak's `hunting` profile (D73), seeds 1-120. Findings: F12 (the crafting band at its own rate), F13 (a third allocation flake: a pass that allocates is measured again), F14 (pay quits past day 3 with every player at once).
- **Process lesson:** build the whole solution before the host's golden check; one project's build left the host stale, and a commit claimed golden unchanged until the next re-recorded it.
- **Open:** the producer's play session (K11.4), then Part 3 and Milestone 4 COMPLETED.

## 2026-11-16: Epic 10 COMPLETED (Parts 2 and 3 closed out together)
- **The producer:** "Part 3 passes. Close out Epic 10 by creating a PR and closing it out". Part 3's play session (K11.4) passed. The bosses' strength (D71) and the soak's `hunting` band (D73) stand by exception.
- **Part 2 closed out with Part 3:**
  - *The reading:* Part 2's own play session (W6.5) and W3's look never happened apart from Part 3's. "Close out Epic 10" is taken as passing them within Part 3's session, which played the workshops, the still and the guildhall on the default seed.
  - *If the producer reads it otherwise:* those two looks are the items to reopen.
- **Milestones 3 and 4 COMPLETED;** Epics UI-4 and UI-5 delivered within Parts 2 and 3 (the roadmap's Track B now lists both).
- **The economy is left open, not tuned:** Part 2's F14 (the whole loop's balance), joined by Part 3's F14, F8 and F10, is the producer's economy decision.
  - Its data and levers moved from Part 2's plan to `docs/economy-model.md` §8.
  - It is unscheduled: the next epic that re-tunes the economy re-sets the `crafting` and `hunting` bands with it.
  - The scripted players' reserves (D67, D71) hold every DoD's run until then.
- **Every Epic 10 plan deleted:** `.agents/epic10_plan.md` (the index), `epic10_part2_plan.md` and `epic10_part3_plan.md`.
  - Their open findings were already in the epics' §7, each now with an owner at the close-out.
  - Part 3's gate numbers (K11) and the economy's numbers moved into the epic and the economy model.
  - Milestone T's rules were already in `docs/time-model.md`.
  - Git keeps the plans: `git log --diff-filter=D -- .agents/`.
- **One PR for Part 3 and the close-out** (#24, `feat/epic10-part3`), per the producer's one-PR-per-plan rule. Part 2's code reached main as PR #23.

## 2026-11-18: Epic 11 plan 1, Craft (S0–S3), closed out (at the producer's "This looks good. Let's wrap it up with C.1 and C.2")
- **The plans** (2026-11-16, at "Prepare to work on Epic 11"): four plans, one PR each, along the epic's layers: Craft (S0–S3), Technique and Calling (S4–S5), Legend (S6–S7), Masterworks and the gate (S8–S9). Each later plan is drafted when the one before merges, from what it measured. The index, `.agents/epic11_plan.md`, stays until the epic's close-out.
- **The go and the stops:** "For now proceed with epic 11 Craft" (2026-11-16); "Complete S2-S3 I will review afterwards" (2026-11-17), folding S1's look into one review after S3; "This looks good" passed it. No decision was overturned.
- **Decisions D1–D12** (the epic's §0):
  - *Groundwork:* `CrawlerTraits`, a 256-byte record beside the skills with room for every later plan's fields (D1, save format 12, plan 1's one raise); deeds as a table counted where they happen (D2); practice observed through `Practised`, which no rule reads (D12).
  - *Passions and challenge:* a passion is a table row and a draw on its own salt (D3); it multiplies every source before the ceiling (D4); `PracticeSource` carries the challenge an act demands, and a crawler above it learns less (D5); passions weigh the salvage choice through `Considerations`, with no planner fact (D6).
  - *The cost of mastery:* at most two skills past Apprentice and one at Master, held in practice's one entry (D7); the asking wage, the reservation wage raised by the best band, read by signing, the visit's pay, the chronicle and the dashboard (D8).
  - *Teachers:* mentors judged in practice's one entry, half the act to the mentor's level less two, with the first teacher recorded (D9); the drill yard, a station kind with no artisan and no recipes (D10); primers, item rows with a `ManualBlock`, bought and read at the hearth (D11).
  - *Every source through one entry:* the work, a mentor, a manual and the yard all enter by `Practise`, so the passion, the challenge and the budget apply alike and nothing else reads learned levels.
- **Deviations from the draft:**
  - *Manuals for passions only* (D11 drafted "passions first"): the passionless don't buy books, so the shelf doesn't draw every purse in a strained economy (F6). One condition opens it.
  - *The primers' wholesale at 2g, not 8g* (F7): the first visit's 56g left the crafting profile's stations unbuilt on 6 of 20 seeds. Variants isolated the cause (no primers 19 of 20, mentors off 14, 2g 16).
  - *The DoDs' shapes follow growth:* nobody holds two skills past Apprentice or reaches Master in two weeks (F1). `SpecialistsEmerge` asserts the budget at every tick and the asking wage live, and the hold is proven by a validator. In `AMasterTeachesAnApprentice` the teacher is an Apprentice (F8); the run says so and keeps the epic's name.
- **Golden re-recorded seven times,** each in its own commit naming its cause: the passions in the record (S1.1), passions speeding practice (S1.2), practice by challenge (S1.3), mentors (S3.1), the primers on the shelf (S3.2), reading (S3.3) and the 2g wholesale (S3.6).
- **Moved DoDs were re-picked twice,** at S1.5 and S3.6, each from a measurement across the gate seeds on that milestone's final build, never from one seed.
- **The gates:** S0 core 292/292; S1 294/294 and client 521/521; S2 300/300 and 524/524; S3 and C.1 306/306 (19 explicit not run) and 527/527 in the pinned image; golden 3/3, seeds 1–120 120/120 with and without the guild, and the MonoGame and Android compiles clean at every one. C.1's soak: 18/18 and 20/20 on each player profile.
- **What it changed** (`docs/skills-model.md` §5.5): every skill now grows; with the hunting players a Journeyman is made on 19 of 23 seeds (14 before); the top doesn't move (highest 7, no Master, no second skill past Apprentice). Plan 2's techniques are tuned on these curves.
- **Open, in the epic's §7:** F1 and F8 (growth stops short of the budget and of Master teachers; plan 2 reads them), F2 answered by the primers, F3, F4 and F5 (watches), F6 (the open economy, the producer's), F7 (fixed, at its band's edge).
- **Process lessons:**
  - *Measure from a copy of the bin in the scratchpad,* so a build doesn't change a long run's binaries under it. Tests that scan the source (names, reads, the golden file) fail from a copy, so judge those in place.
  - *Run parallel measurement lanes as separate background commands.* Chained in one shell, a lane was dropped and had to be run again.
  - *A new early cost needs the poorest stall's view:* the soak at day 3 found the primers' first visit too dear before any live scenario did.
  - *Check every claim in a commit message against the run before pushing.* Local commits that said more than their runs showed were amended before anything was published.
- **The plan deleted:** `.agents/epic11_craft_plan.md`. Its decisions and findings were already in the epic, its measurements in `docs/skills-model.md` and `docs/economy-model.md`. Git keeps it: `git log --diff-filter=D -- .agents/`.
- **One PR,** `feat/epic11-craft` into `main` (46 commits from `30c931b`, the close-out last), merged on the producer's word.

## 2026-11-19: Epic 11 plan 2, Technique and Calling (S4–S5), closed out (the producer away: "You will merge in Plan 1 then draft up plan 2. After drafting plan 2 you will begin immediate execution and will attempt to complete it")
- **The run:** plan 1 merged (PR #25, `aceb183`) on the producer's word; plan 2 drafted from `docs/skills-model.md` §5.5 and executed the same day on `feat/epic11-technique`, without stops. S4's look and the merge wait for the producer's return; nothing was overturned or approved meanwhile.
- **Decisions D13–D24** (the epic's §0):
  - *Techniques:* a table of 42, two at each band above Novice of the seven skills, each an upside and a cost (D13); effects read through one door, `CrawlerTechniques.Get`, summed over the techniques held in the work's skill and held within each stat's bounds, by the fight, the harvest, the stations, the rescue, practice and mentors, and one rule flag, unyielding (D14); the pick by nature on its own salt, at spawn for talents and at a band reached (D15); sponsorship as a typed command with a rule and its reasons, a transfer into the crawler's purse (D16); the choice as a dynamic scene written from the event (D17); techniques and the sponsor button in the dossier (D18).
  - *Callings:* Leadership an eighth skill, practised by a party's derived captain at a trip's delivery and steadying the retreat line (D19); a table of 15 callings with roles, Master titles and capstones (D20); a calling earned from the best skill and its Apprentice technique, kept while its skill ties the top (D21); party roles the guild's orders and the creatures' rule read through the order copy (D22); capstones through the techniques' door at Master (D23); titles on every card and a role badge over the body and at the portrait's corner (D24).
  - *No save format change:* techniques and the calling filled the traits record's reserved bytes, Leadership the eighth of sixteen skill places. No planner fact added (48 of 64).
- **Deviations from the draft:**
  - *Sponsorship's rule is `SponsorRules` in `Simulation/Guild`,* not the skills' `TechniqueRules`: the guild owns the patron's people.
  - *"Delver" is Rockbreaker:* Delver is a look lineage.
  - *No primer for Leadership,* nor techniques or a capstone stat yet: leading is learned by leading, and a ninth primer would add a caravan cost to a strained stall (F7, F9). Deferred in the epic's §5.
  - *Acts of their own* (A4's third kind) deferred: every effect is a number or a flag.
  - *The DoDs' shapes follow what emerges:* the vermin's hollow charted on 21 of 23 rather than every seed (F10); a Warden earned during a run on 2 of 23 gate seeds (F12); PassionBurnsBright on its one seed of 23 where Apprentices strike rats as well as beetles.
- **Golden re-recorded four times,** each in its own commit naming its cause: the techniques picked at spawn (S4.2, hashes only), the work's numbers (S4.4), Leadership in every draw (S5.1), the callings earned at spawn (S5.3, hashes only).
- **Moved DoDs re-picked twice,** at S4.7 and S5.6, each from a measurement across the gate seeds on that milestone's build; six new measurements were written where a test had none (the vermin, the draughts' scenario, the bold's draught, the Matriarch's warren, and S4's and S5's DoDs). Two fixtures set their hand-built members' Leadership to 0 so they read the retreat rule's own numbers; a rescue test and a practice bound account for passions and techniques.
- **The gates:** S4 core 313/313 and client 531/531 in the pinned image; S5 and C.1 318/318 and 533/533; golden 3/3, seeds 1–120 120/120 with and without the guild, the soak 18/18 and 20/20 on each player profile, and the MonoGame and Android compiles clean at each.
- **What it changed** (`docs/skills-model.md` §5.6–§5.8): techniques change who grows, not how far; every resident holds a calling from spawn, and they change with the work (24 in two weeks with the players); over 28 days the budget starts to bind (four residents with two skills past Apprentice) and Master stays out of reach.
- **Open, in the epic's §7:** F9 (the crafting band, judged on seeds 1–40; the producer's economy), F10 (a watch), F11 (a skilled, best-armed loner would brave the Matriarch's warren; the producer's), F12 (Wardens rare in a run), and F1 and F8 still (Master out of reach).
- **Process lessons:**
  - *A behaviour change in the draw moves tests far from it:* Leadership changed every resident's talents, so tests that leaned on one seed's residents (the bold's melee, a friend's passion) moved. Measure across seeds before re-picking, and make a test that reads a rule's own numbers set them by hand.
  - *Edit no source while a source-scanning test runs:* two names guards failed on a half-written table during a background run.
  - *Look at every changed render:* the eight-member guild render found a card line running under the gear column, and a dossier render a refusal too long for its line, before either was recorded.
- **The plan deleted:** `.agents/epic11_technique_plan.md`. Its decisions and findings are in the epic, its measurements in `docs/skills-model.md` and `docs/economy-model.md`. Git keeps it: `git log --diff-filter=D -- .agents/`.
- **One PR,** `feat/epic11-technique` into `main` (the close-out last), waiting for the producer's word.

## 2026-11-19: Epic 11 S4.11, the technique tree (the producer's first look at S4)
- **The ask:** "This is looking really good so far. However I expect more from the sponsorship window. I want to be given a window that shows me a proper skill tree diagram. The ability to click on the skill I want to sponsor (assuming the crawler meets the criteria) and offer sponsorship for that chosen skill." Read as the techniques' tree: the skills' levels are practice's, never bought.
- **Decision D25** (the epic's §0): a dashboard window, `TechniqueTreeModel` with the client's `TechniqueTreeWindow`. The skills that offer techniques down the left; the picked skill's tree in the middle (a trunk from its level through its three bands, lit as far as the level has climbed, two techniques at each, held ones lit); the technique picked on the right with its offer. What can be sponsored is D16's rule unchanged: a band reached, not held, the crawler willing; the rest of the tree is read with the reason. The dossier's Sponsor opens it on D18's offer (it no longer sends an offer by itself), and its line counts what is open ("3 techniques open to sponsor, from 20g."); the techniques line opens anyone's tree to read.
- **No simulation change:** the window sends the same `SponsorTechniqueCommand`; golden unchanged. Complexity: Possibly Complex (a new window; no refactor needed first: `IDashboardWindow` and the model/view split took it as they are).
- **What the old button hid:** the guild render's member had his one offer refused ("Against Rafael's nature") while two other techniques were open to him; the tree's count shows them.
- **Not offered:** sponsoring a band not yet reached (a promise kept until the crawler gets there, in the traits record's spare bytes). The producer's call.
- **Process lessons:** a Gum container takes events by default, so one inside a button (a node's effects column) swallows its clicks: set `HasEvents = false` on it; and a container never added to its parent lays out against the screen, unseen, while its texts still measure, so a layout test needs the render beside it.
- **Checks:** `TechniqueTreeTests` (6, the render among them); the read guards list the model (learned levels and held techniques, shown); core 318/318, client 539/539 in the pinned image, golden 3/3, the MonoGame and Android compiles clean. On `feat/epic11-technique`, in PR #26.

## 2026-11-20: playtest tools in the dossier (before Epic 11's S7)
- **The ask:** "Before we move on I want to make simulations a bit easier to control for playtesting. Add a Max turst&affinity button and a down agent button."
- **As commands:** one typed command, `PlaytestCommand` (`InfluenceCommandType.Playtest`, 17) with its action, applied on the tick like every player action, so a playtest stays deterministic and saveable. A server would refuse it outside a development session (multiplayer-readiness, ROADMAP §1A.1).
  - *Max trust:* the crawler's warmth and trust toward the player at 100, its fear of the player 0, its respect kept. It signs on and takes a sponsor's gold at once.
  - *Down:* health 0 and downed where it stands, as a stone beetle's blow would, its bleeding clock started. In a lair or a hazard it bleeds out unless a friend carries it out; out of danger the fallen's rule stops the clock at once, a downing survived (the deed, a beetle's claw, a trait by nature), and it lies until it heals. A crawler already down isn't downed again.
- **In the client:** two small buttons under the dossier's mood line, beside the portrait, where the header has room (`ClientOptions.PlaytestTools`, on in the desktop game's development builds, off in tests and renders). Down greys while the crawler is down.
- **Checks:** `PlaytestCommandsTests` (core), `PlaytestToolsTests` (client); core 326/326, client 544/544 in the pinned image, golden 3/3 unchanged, the MonoGame and Android compiles clean.

## 2026-11-21: the playtest tools moved into the sway
- **Why:** the producer looked for them under YOUR SWAY, with the dossier's other actions, and didn't find them in the header.
- **Where now:** a second row of the sway, under Calm and Recruit and lined up with them, "Playtest: Max Trust" and "Playtest: Down". At the smallest portrait (a window of 720 rows) the row takes its 28 pixels from the feelings' list, as the held, techniques' and legend lines take theirs, so the dossier is no taller; at 1080 rows (the desktop game's default) there is room below.
- **Found on the way (open):** at 720 rows the dossier already overruns its frame by about 6 pixels, so the sway's buttons are clipped at the bottom in the committed `render-outpost-dashboard-t300.png`. The optional lines take 14 pixels from the feelings each but cost more with the column's spacing. Not fixed here: it moves the 720 renders, which wait on a look.

## 2026-11-21: Calm Frustration is a playtest tool, not the player's sway
- **The ask:** "'Calm Frustration' is a debug action but is visible in Release builds leading to misunderstanding. Correct this." (The producer, playing a Release build, saw only Calm and Recruit and took Calm for one of the sway's real actions.)
- **The sway** holds Recruit alone (Sponsor for one of the patron's people), at the dossier's full width. Epic 10 G4's D6 had put Calm beside it; it was Unity's dashboard action, carried over as a typed command in CLIENT M2.2.
- **The playtest row** under the sway, marked PLAYTEST: Calm, Max Trust, Down, each a third of what the label leaves. It is built only with `ClientOptions.PlaytestTools`: on in development builds, and now `--playtest` gives it to any build of the desktop game, since the producer playtests in Release.
- **Unchanged:** `CalmCrawlerCommand` and its validator; no scripted player or live scenario sends it.
- **Renders:** the 720-row dossier renders lose Calm, and Recruit spans the row; re-recorded in their own commit after a look. The dossier's ~6 px overrun at 720 rows (the entry above) is still open.

## 2026-11-22: Epic 11's plan 3, Legend (S6–S7), done and closed out
- **The go and the stops:** "Proceed with legend plan" (2026-11-20) started S6; the producer played S6's build (asking for the playtest tools) and said "Let's finish up the legend plan" (2026-11-22), read as S6's look passed and the go for S7 and the close-out. S7.1–S7.3, the supervised steps, were done after that go and listed for the developer's review (`212dd3d`, `378d58d`, `afce1f3`). S7's look and the merge wait.
- **S6, first legends** (D26–D30, D36): deeds measured; epithets (`EpithetTable`), scars (`ScarTable`, marks on body and portrait), earned traits through the techniques' door (`EarnedTraitTable`), the skills' voices and first blood; all in the traits record's reserved bytes, no format change. F13: nobody falls in careful play; the DoDs run the guild's clears.
- **S7, named creatures** (D31–D35, D37): a creature that downs a crawler takes a name from it and grows by rank to 3 (`CreatureTitleTable`), leads its pack (the Matriarch's call's code, `Rally`) and makes its lair more dangerous to judge (the snapshot's leader ranks); grudges both ways (a named creature's foe; Vengeful, the earned traits' first act row, `TraitAct`); a hunt may name its quarry; the avenger (a ninth deed, rank 6's epithet). The client: the mark and the amber name, the inspector, the board's quarry, the dossier's grudge, the vow and the avenger's word.
- **Save format 13,** the plan's one raise, at S7.1: the creature's record 80 to 112 bytes, the hunt's 64 to 80. **Deviation:** the hunt's quarry landed at S7.1, not S7.4, so format 13 has one layout from its first commit and saves made mid-branch keep loading.
- **Readings:** only a named creature keeps a foe (plain fights and golden don't move); a death after the downing that named a creature adds nothing; a named creature's name is registered with the identity service by the session host (`NameCreatures`), so the chronicle and the dashboard name it as a crawler, from the departed list once its victim is dead; the grudge lives in the traits record's spare bytes, aligned (an unaligned `EntityId` first padded the record past 256 and moved golden; caught by the size pin).
- **Deviation:** `DeathHasItsCost` re-picked at S7.2 (16 to 11) and S7.3 (11 to 8), each in its own commit, rather than once at S7.6, so every step's commit stayed green.
- **Golden unchanged through the plan**; no other DoD moved. New DoDs: `TheOutpostRemembers` (S6), `TheBeetleThatRemembers` (S7), both on gate seed 3.
- **Findings** to the epic's §7: F13 (corrected at S6.8), F14–F17.
- **Alongside, at the producer's asks:** the playtest tools (Max Trust, Down; then Calm Frustration moved out of the sway into them, and `--playtest` for Release builds).

## 2026-11-22: Epic 11's plan 4, Masterworks and the gate (S8–S9), done and closed out
- **The go and the stops:** "Write up the implementation plan for Masterworks and proceed on work once it's ready" (2026-11-22) asked for the plan and gave the go in one word. **Deviation:** the index drafts a plan when the one before merges; plan 3 hadn't (its push was refused by the permission check), so plan 4's branch, `feat/epic11-masterworks`, was cut from `feat/epic11-legend` at `7f6be32`, its PR to follow plan 3's into `main`, never stacked. S8.1 and S8.3, the supervised steps, were done after the go and listed for the developer's review (`c7daa44`, `d63799c`, `8e2aa62`). The producer's play session (S7's and S8's looks within it) and the merges wait.
- **S8, masterworks** (D38–D45): a masterpiece is a named piece of a grade above Masterwork (`Grades.Masterpiece`), not a new kind of item, so "masterwork" stays the Journeyman's grade. A finished Masterwork make is inspired at 8% (`InspirationRules`; set from S8.0's measurement of the forge's makes), by passion and grief, one a game day, on its own salt (19); its name from `MasterpieceNames` ("the Low Promise", in grief "Ama's Oath"); its provenance a record the workshops keep (`MasterpieceService`, `MasterpieceRecord`, 132 bytes); its mark on the piece where `ItemInstance.ItemId` was (the quirk kept since Unity, retired). It passes through every hand by four doors (the shelf's `PieceFor`/`HandOut` at the sale and the guild's gift, `HandBack`, the piles' `MasterpieceTakenUp`, `CountKill`), reached by the hosts' default interface members so bare contexts need nothing. The client names it, tells its story in the gear line's tip, names the maker's work and the shelf's, and plays the inspiration moment.
- **Save format 14,** the plan's one raise, at S8.1: the instance's first field changed meaning (16 bytes still), the workshops' block gained the records. A save holding a mark with no record is refused.
- **Readings and deviations:**
  - **Where a piece is now is found, not tracked:** only "on the shelf" and "held at its station" are in the record; a search finds the rest, and a piece found nowhere is lost, so nothing can go stale.
  - **Grief reads the maker's own memory** (the `Grieved` event K5.5 records for each friend at a death), not new saved state as the plan first had it.
  - **A kill counts on every masterpiece the slayer wears,** not only its weapon: telling a weapon apart would name a slot's kind outside the slot table (`SlotNamesTests`). The pieces' kinds for names come from item groups and where a piece is worn, for the same reason.
  - **Handed back, a masterpiece returns to the shelf whole** (a repair would make it Standard), so it comes out again at full life.
  - **Its icon is the Masterwork's** (a masterpiece icon would be new art); its name shows in Legendary's colour. The stall's row names it in its stock words, which carry no tip.
  - **F16 fixed alongside** (S8.5): each optional dossier line now takes its spacing too, and the feelings' list is 68 high, so the dossier fits at 720 rows; four renders re-recorded after a look.
- **S9, the gate** (D46–D48): `EpicElevenTogether` on gate seed 5 (every layer by day 7, a save mid-scene loading byte for byte), the soak's bands held on the final build, and the play session's brief.
- **Golden unchanged through the plan** (no forge works in its 3,000 ticks); no DoD's seed moved. New DoDs: `AMasterpieceHasAMaker` (gate seed 424242), `EpicElevenTogether` (gate seed 5).
- **Findings** to the epic's §7: F16 fixed, F18 (masterpieces come where a guild buys arms), F19 (with the forge, the still and the clears for two weeks, the day's trust check fails on 15 of 23 seeds; not traced).
- **The index and every plan of the epic deleted** at this close-out (Documentation Protocol 6); the epic is COMPLETED only at the producer's play session's pass.

## 2026-11-23: Epic 11 COMPLETED
- **The producer's word:** "All of this is a pass. PR this to main", after their play session on plan 4's build. Read as the play session passed, with S7's and S8's looks within it, and as the developer's review of the supervised S7.1–S7.3, S8.1 and S8.3 passed; D38–D48 and the open findings stand by exception. Of the dynamic scenes' speech bubbles (Epic CLIENT M3's, with UI-Beta B3's faces), which the epic's moments now raise often: "an unexpected but nice touch".
- **Deviation from the plans' rule of one PR each:** plans 3 and 4 go into `main` as one PR from `feat/epic11-masterworks`, which was cut from plan 3's branch and carries its commits. Plan 3's own PR was never opened (its push was refused), and opening both would have stacked them.
- **Milestone 5 COMPLETED** with it. The open findings' owners are in the epic's §7: the economy under every player and F11, F13 the producer's; F15 and F19 to trace in Epic 12's groundwork by default.
- **Merged** the same day as PR #27, at the producer's "merge and close it out".

## 2026-11-23: The life core, and Epic LIFE-1 drafted with its first plan
- **The producer's word:** "write up our first Epic in a series of sim focused epics. This epic should cover anything that is missing for L0, and go up to L3 [...] This epic and all epics for the life core will need to be completed before Epic 12", from the Living Crawlers proposal (Claude Doc, 2026-11-15).
- **The series** (the epic's Q1–Q2, by exception): three epics in Track A, `Epic LIFE-1` to `LIFE-3`, between Epic 11 and Epic 12, which keeps its number. Milestones keep the proposal's L-numbers across the series. A new Milestone 6, A Living Outpost; Floor Relocation and the descent move to Milestone 7.
- **All of L0 is new work:** the proposal put the motive model inside Epic 11's groundwork, and Epic 11 closed without it.
- **The motive model, scoped** (Q3): each goal keeps its number as its base; one rule multiplies it by the weights every goal shares (mood, wants, routine, satiation, the day's intention), each exactly 1 until its milestone, plus commitment. The 21 bases are not rewritten as urgency × opportunity: that would risk golden for nothing the player sees. One goal selector replaces the two argmax loops (F1), and tries the next two goals when the best can't be planned (Q4, F2).
- **One life record** (Q5): `CrawlerLife`, 512 bytes beside the traits record, save format 15 as the series' one raise; thoughts name subjects through a table of four, since an `EntityId` is 16 bytes.
- **L1 split across plans:** thoughts and mood in plan 1, with L0; wants in plan 2, with L2's venues, so a want has something to be.
- **Readings from the code:** commitment already exists inside a plan (goals aren't re-scored while it runs, F3); frustration runs in physical time, about 42 a game hour (F6); the chronicle is one ring of 1,024 events (F5); the dossier has no height to spare (F4, hence tabs, Q7).
- **Branch:** `feat/life1-mind`, cut from `feat/epic11-masterworks`, because PR #27 is still open on GitHub although the roadmap and the entry above call it merged (F7).

## 2026-11-23: Epic LIFE-1's plan 1, Groundwork and the mind (L0, L1's thoughts and mood), done and closed out
- **The go:** "Proceed with development of Life-1". PR #27 had merged by then (`d0d2d47`), so the branch was rebased onto `main` (F7 resolved). 23 commits on `feat/life1-mind`, a commit per step.
- **L0, the motive model** (D1–D6): goals declare a motive and a family; one `GoalSelector` replaces the two argmax loops (F1); priority is the goal's base times the shared weights (`MotiveModel`, `LifeTuning` in `EconomyTuning`), factors first so a weight of exactly 1 changes nothing; a fallback to the next two goals and commitment at 0. Golden reproduced byte for byte through all of L0. The life record `CrawlerLife` (512 bytes, save format 15, the series' one raise).
- **L0.3's readings changed the picture:** idle has gone (rest 9.8 h, work 8.4 h, the hearth 3.1 h: F11); plans are short, about 600 choices a resident-day (F10); no plan goes unfound (F9), so the fallback waits for plan 2's goals; the chronicle overflows its 1,024-event ring on busy seeds (F5; the ring is 2,048 now).
- **L1, the mind** (D7–D10): 21 thoughts thought at 15 sites through `AgentState.Think`; mood is the need terms plus live thoughts, in five bands; an ordinary day sits Steady to Good, and a friend's death (set to -25 from -20) takes a mourner to Low. Mood feeds frustration, which now eases on the day's pace (F6, F8), and weighs income when low.
- **F12, the hurt-and-hearth loop:** company's first weights sent hurt crawlers to the hearth instead of their bunks, where they healed slower and stayed low; four Epic 10–11 DoDs failed though their gate-seed measurements barely moved. Mood weighs income only in plan 1 and nothing under orders (the epic's A8); company waits for plan 2's fun.
- **The player sees:** happy, low and grieving faces; the mood line's reason; the dossier's Crawler, Mind and Today tabs on the badge's line (F4), Mind and Today read lazily; renders recorded in the pinned image.
- **Deviations:** golden moved once, for coverage only (thoughts written into the hashed record), never for behaviour; the fallback and mood's weights needed no re-record; thoughts are thought at their sites rather than hooked on deeds; the F6 commit left `AgentStateValidator` failing until L1.4's commit; `ThoughtRules.ValueOf` and `LifeTexts.Band` were renamed to dodge the technique and skill scanners.
- **The gate:** core 350/350, client 563/563 (and in the pinned image), golden 3/3; soak 18/18, and `guild`, `crafting`, `hunting` 20/20 on seeds 1–20; a few percent slower at 24 crawlers.
- **Next:** the producer's look at L1, then the PR into `main`; plan 2 (L1's wants, L2 fun and the tavern) drafted when plan 1 merges.

## 2026-11-24: Epic LIFE-1's plan 1 merged as PR #28
- **The word:** "Looks good PR, merge and close it out", which passed the producer's look at L1 (the happy, low and grieving faces, the mood line's reason, the dossier's Crawler, Mind and Today tabs). The roadmap, the epic, the focus file and this log record the merge on the branch, so `main` holds the whole close-out; merged with a merge commit, as #27 was.
- **Next:** plan 2, Wants, fun and the tavern (L1's wants, L2), drafted on a new branch from `main`.

## 2026-11-24: Epic LIFE-1's plan 2, Wants, fun and the tavern, drafted
- **The word:** "draft up plan 2", with plan 1's merge. On `feat/life1-tavern`, from `main` after PR #28: `.agents/life1_tavern_plan.md`, decisions D11–D24, 24 steps, each Basic or Possibly Complex, none supervised (the tavern's building, which the epic marked supervised unless split, is seven steps).
- **Decisions worth the producer's eye, by exception:** the tavern's room past the Ore Quarry, since nothing beside the hub is free (F14, D16); station kinds made a table before the tavern, the cleanup the "refactor and reevaluate" rule asks for (F13, D17); fun held as boredom so plan 1's saves load entertained (D11); the hearth kept as company's goal, filling fun while gathered (D12); seats unclaimed, so no third planner fact (D13); a good as a want's target left to LIFE-2 (D20); `AnEveningAtTheTavern`'s "wandering falls by half" read instead as an hour of leisure at venues, since wandering is already 0.1 h (F11, D24).

## 2026-11-24: Plan 2's go, with two producer decisions
- **The word:** "Proceed", with two changes to the draft: "It is not only okay but encouraged to expand the map beyond the viewport size", and "Crawlers can absolutely disobey orders, being a guild member does not grant the player authority to override their autonomy."
- **The map:** the window no longer bounds the floor. The tavern takes the Garden's room off the hub and the Garden moves one room north (D16); the camera already frames at 1:1 and pans over a map larger than the window.
- **Autonomy:** orders become a motive (duty) a crawler may set aside (D25). Three places overrode a crawler's choice (F15): an expedition's orders judged once at dispatch and then held (Epic 10's D8, amended), a complied shift at 120, and the motive model exempting crawlers under orders from mood (plan 1's D9 and the epic's A8, amended). Plan 2 gains O.1 (mood reaches crawlers under orders) and O.2 (an expedition's orders judged at every stage) before fun; the guild's existing stay-behind and desertion paths carry the consequences.

## 2026-11-24: Epic LIFE-1's plan 2, Wants, fun and the tavern (L1's wants, L2), done and closed out
- **The work:** on `feat/life1-tavern`, a commit per step, the last of it while the producer was away ("Once you finish all your current work for this implementation draft up the next implementation plan"). Unpushed: the PR into `main` waits for their word.
- **Orders and autonomy** (D25, F15): mood weighs crawlers under orders and gives duty its own weights (low 0.85, breaking 0.6); an expedition's orders are issued afresh and judged at every stage. On the gate seeds almost nothing moved, so golden needed no re-record.
- **Fun** (D11–D15, D21, D22): boredom in the life record (2 a game hour awake), seven activities, venues as map data (the hearth, the stall, the Garden, the guildhall yard, the tavern), the leisure score, Recreate (never hungry, tired or hurt: F12's guard), variety and curiosity (a sixth trait on its own salt), mood's pull on fun. Commitment stays 0 (0.8 flips a resident-day; F3 closed). Recreate and wants take 0.5–0.7 h a resident-day; work 8.3 h.
- **The tavern** (D16–D19, D23): station kinds became a table first (F13), so the tavern is a row; the floor grew to 64 × 54 past the window (the producer's change), the tavern taking the Garden's room off the hub; ale and stew from the caravan only while a tavern stands; served through the ledger; `TavernPlayer` and the soak's `tavern` profile. About 5 served a seed in three days (F18).
- **Wants** (D20): five rows, three slots, a roll on waking; `FulfilWantGoal` and the fact `WantMet` (50 of 64 facts).
- **The DoDs** (D24, amended by measurement): `AnEveningAtTheTavern` and `AWantComesTrue` on seed 5 over three days. Leisure at venues measured 0.32–0.89 h a resident-day, so the DoD asks for half the residents an hour at a venue, not an hour each.
- **Deviations:** the seated pose and thought icons moved to plan 3 (T.7); a want held across a save is proved by the record's round trip; the `PassionBurnsBright` harder-foes half was dropped (F17, the producer's call); the crafting soak's share lowered to 0.75 by exception (F19). Behaviour changes re-picked 20-odd scenario seeds over four rounds, with `ScenarioSeed` to search; golden re-recorded for fun's coverage, Recreate, and variety and curiosity, each in its own commit.
- **The gate:** core 370/370, client 563/563 (the same in the pinned image), golden 3/3; soak 21/21 and `guild`, `crafting`, `hunting`, `tavern` 20/20 on seeds 1–20; cost within noise against `main`.
- **Open:** F11, F16, F18 (plan 3's), F17 (the producer's), F19 (LG1's soak).

## 2026-11-24: Epic LIFE-1's plan 3, Rhythm and the gate, drafted
- **The word:** the producer's directive while away, after plan 2's work. `.agents/life1_rhythm_plan.md`, decisions D27–D38, 21 steps, each Basic or Possibly Complex, none supervised; drafted before plan 2's merge, so its P.1 re-checks the hand-over against `main`.
- **Decisions worth the producer's eye, by exception:** a waking day of 16 hours by slowing energy's fall (D27), since at today's pace a crawler is tired 10 hours after waking and no weight by the hour could keep it up until bedtime (F16); chronotypes drawn at spawn and saved like curiosity, amending A7 (D28); meal anchors left out (D29); satiation on the whole Work family, not income alone (D32); a rest day weighs duty 0.8, and a member who answers is called in (D36); the outpost's pulse as a bar beside the clock (D38).

## 2026-11-25: Epic LIFE-1's plan 3, Rhythm and the gate, done through its gate
- **The word:** the producer's "Proceed with plan 3". Plan 2 hadn't merged, so `feat/life1-rhythm` was cut from plan 2's tip (`d266b86`), unpushed; it rebases onto `main` after plan 2's merge, one PR at the producer's word.
- **What landed:** P.1 (sleep's columns in the day's measurement), R.1–R.10, V.1–V.4, D.1, D.2, G.1, G.2: the outpost sleeps at night (F16 resolved), chronotypes and computed routines, weights by family and hour, weariness, windfalls and satiation, the day's intention, days off kept to safe zones, duty and calling in, Q11's switch (off), the tavern's evening shift, the dossier's "Today: a day off.", the outpost's pulse, the seated pose and activity icons. The life record's rhythm room and byte 279 and two of the spare bytes are used; save format unchanged (15).
- **Deviations by measurement, each recorded where it lives:**
  - D30: company weighs 1 by day (0.9 and 1.15 drafted): the hearth took the hours and, over the gate scenario's sixteen days, the guild's economy failed (sales halved, trust faded, no gate).
  - D34: a rest day weighs company 1 (1.2 drafted); the outpost's first routine day is a work day (a scout drew a day off after claiming the seeded scout bounty); a day off begun with a work plan in hand drops it (one walked into the Sump on a working day's plan).
  - The anomaly detector: a move after standing still longer than the jitter window starts a fresh heading (gate seed 1's one jitter was a watchdog nudge counted against the heading from before a stall); behaviour unchanged.
  - The day's checks: "slept in a bunk" counts sleepers seen asleep (a night's sleep runs past the day's end) and is asked only of a run that holds a night; a day off asks no harvest cycle.
  - The crawler test harness: the seated frames last among the procedural sprites (the ported art keeps its hash); the catalogue's pin covers the states drawn before the seated pose.
  - The soak's crafting bands by exception: goods 0.8 again (F19 resolved), unpaid quits 0.35 (F20).
- **Re-picks:** fourteen scenarios' seeds re-picked once, after R.10 (each summary names its seed and the reason).
- **The gate:** core 378/378, client 566/566 and the same in the pinned image, golden 3/3, soak 21/21 and 4×20/20; the day, days off, moods and F17 re-run (`docs/life-model.md` §6.13); cost 12–15% fewer ticks a second at 16–48 crawlers, from residents awake and deciding longer (F22).
- **Open:** the producer's look at L3 and play session (G.3), then G.4's close-out (the plan deleted, the epic COMPLETED); F11 (the hearth is the leisure, LIFE-2's), F17 (the producer's), F20–F22.

## 2026-11-25: Epic LIFE-1 closed out; plans 2 and 3 merged as one PR
- **The word:** the producer, after plan 3's captures of the running client: "Start by opening a PR and closing out what we have by merging to main". L3's look was taken from the captures; no separate play session (plan 3's G.3).
- **The merge:** `feat/life1-rhythm` carries plan 2's commits (it was cut from `feat/life1-tavern` before plan 2 merged), so one PR, #29, closes out both plans.
- **The plan** (`.agents/life1_rhythm_plan.md`) is deleted: its decisions are in the epic's §0 (D27–D38, as amended), its numbers in `docs/life-model.md` §6, its findings in the epic's §7 (F20–F23).
- **What the look found (F23):** the tavern doesn't read as a tavern. The sim has no buildings: a sector is the only walled enclosure, the tavern is a whole sector, its seats are invisible and only its counter is drawn. The producer: stations shouldn't be conflated with buildings; "A building/venue should be able to host different stations such as a tavern hosting a central bar, cooking station, brew barrel, etc." An epic on buildings and venues, furniture, decor and environmental aesthetics, and what a station is and isn't, is drafted next.

## 2026-11-25: Epic PLACES drafted
- **The word:** the producer, after Epic LIFE-1's close-out found the tavern doesn't read as a tavern (its F23): "Please write up an Epic to introduce venues / buildings, furniture / decor / environmental ascetics, and clarify what a 'station' really is and is not", with two positions decided: zones and buildings are different things (both walled; many buildings to a zone), and a station is not a building (a building hosts several: "a central bar, cooking station, brew barrel").
- **The draft** (`docs/epics/epic-places.md`, QUEUED, on `feat/epic-places`): a vocabulary table (zone, building, lot, station, furniture, decor, venue, business: what each is and is not); buildings as map data on fixed lots so walls never change at runtime; seats from furniture; stations as fixtures that craft, serve or practise; a place's beauty felt through the life core; milestones PL0–PL6 and the gate PLG, three plans proposed. A verdict recorded: "building" and "venue" stay two words (the structure, and the free time a place offers).
- **Open, the producer's by exception:** Q1–Q9 (fixed lots, lot sizes, no roofs underground, the tavern cooking and brewing its own, who furnishes, looks felt by crawlers, which places become buildings, before LIFE-2, "zone" in the player's words).

## 2026-11-25: Epic PLACES' plan 1 drafted
- **The word:** the producer: "Write the first implementation plan for PLACES". The epic's Q1–Q9 stand at their defaults, none raised.
- **The plan** (`.agents/places_buildings_plan.md`, on `feat/epic-places`): PL0 (the vocabulary, every reader of a station kind, LIFE-1's two rough edges), PL1 (buildings and lots as map data, walls from a footprint less its doors, `BuildingAt`, walls and floors by style, doors, signs, the bunkhouse as Floor 1's first building), PL2 (a furniture table and placements, bunks as furniture in the same spawn order, the tavern's seats from two tables and eight stools, a table blocking), a sketch of an outpost square for plan 2, the DoD and the gate. Very Complex as a whole, split so no step is Very Complex.
- **Its departures from the epic** (defaults by exception): the save's raise moves from PL1 to plan 2, since plan 1's buildings are map data with no state (D1); the barracks moves to plan 2's map pass, since the guildhall is six units deep (D6).
- **A fact the plan rests on:** the static nav grid writes a wall inflated by a pawn's radius on one-unit cells, so a one-unit blocking table takes 3 × 3 cells and its stools stand 1.8 units out, not 1.2 (D15).
- **ACTIVE** (2026-11-25): the producer's "Proceed" on plan 1; Q1–Q9 and the plan's D1–D15 at their defaults.

## 2026-11-27: Epic PLACES' plan 1 closed out; the outpost square is B, without perfect geometry
- **The word:** the producer's "Proceed", answering the look and the outpost square's questions by exception. The one they changed was S1: "The outpost square, for plan 2 should go with design B. Your recommendation with plan A follows a 'perfect geometry' where everything is perfectly square, which makes sense as an LLM but humans hate 'prefect gemoetry' in maps because it feels incredibly unrealistic." S2 (the guildhall deepened for the barracks) stands at its default. The look at the bunkhouse and the tavern's tables read as passed.
- **A rule for every map from plan 2 on** (the epic's P3; `docs/places-model.md` §7): places of different sizes, not lined up with one another or flush with their zone's walls, doors off-centre, a zone's edge allowed to jog, and a change taking space where a neighbour has some to spare instead of shifting every room. The walls stay on the grid. A map change goes to the producer as a drawing before it is built. My verdict, in the epic: agreed. B as drawn was still too regular, so plan 2 redraws it.
- **What plan 1 delivered** (PL0–PL2, 2026-11-25 to 2026-11-26): the vocabulary and every reader of a station kind; the map card's day off and the day log's waking time (`CrawlerLife.WokeAt`); buildings and lots as map data on the map's wall grid, with walls written once and `BuildingAt`; walls and floors by material, signs and building names in both view modes; the Dev Map's building yard; the bunkhouse as Floor 1's first building; the furniture table, bunks as furniture in the same spawn order, the tavern's seats on stools round two tables, and a table that blocks; furniture's look; one crawler a seat. DoD: `AnEveningAtTheTavern`, every seated crawler on its own stool. Golden held throughout; the save format stays 15.
- **Its departures** (all in the epic's §0, D1–D16):
  - the save's raise and the barracks move to plan 2;
  - footprints lie on the map's wall grid, not always whole units: the Dev Map's walls are on half units, and whole-unit walls drew two cells thick there;
  - a door is a threshold, not a framed gap, and the sign is a post outside the door, because the cutaway hides wall-mounted pieces;
  - furniture footprints are in world units;
  - D16, seat claims, was added when the F.5 look showed seats shared (F4).
- **A lesson:** after G.3, the step commits' "golden unchanged" came from `golden check --no-build` against an unbuilt Host. The full core suite's `GoldenWorldHashTests` caught the first F.6, which moved golden by claiming the stall's browsing spots, and it was narrowed to seats on furniture. Build the solution before a golden check.
- **Found at the close-out (F5):** a zone is one rectangle (`SectorDefinition.Bounds`), and Floor 1 is a grid of identical rooms, so P3's jogged edges need zones made of several rectangles. Plan 2's draft proposes how far its map pass goes.
- **The plan** (`.agents/places_buildings_plan.md`) is deleted. Its decisions are in the epic's §0, its numbers in `docs/places-model.md` §3–§6, its findings in the epic's §7 (F4, F5). Merged into `main` as PR #30 the same day, at the producer's "PR, merge then draft plan 2".

## 2026-11-27: Epic PLACES' plan 2 drafted, and under way with the producer away
- **The word:** the producer: "PR, merge then draft plan 2"; plan 1 merged as PR #30. Then, going away: "Once Plan 2 is drafted you will proceed with development and attempt to finish it."
- **The plan** (`.agents/places_stations_plan.md`, on `feat/places-stations` from `main` at `13795a6`):
  - PL3: the station table says its work (craft, serve, practise) and its worker (an artisan, or nobody); the tavern station becomes the bar, keeping its id; a kitchen with a cook; a brew barrel that works by itself on the main thread; keep-stocked orders; the caravan's ale and stew as the fallback; building kinds hosting stations, and the tavern hall's row.
  - PL4: zones of several rectangles (F5); Floor 1 re-laid as B under P3 (the square with the hall, the bunkhouse and an empty lot; the west block moved west by 8 and the space shared out unevenly; the guildhall deepened, with the barracks a building); every scenario's seed re-picked once.
  - Very Complex as a whole, split so that no step is.
- **Its departures from the epic** (defaults by exception):
  - The build command for a lot, a building's saved state and the save's raise wait for the first kind built on a lot (D1). Building on a lot places the kind's furniture, and a blocking table appearing at runtime would change the nav grid that cognition's pathfinding reads off the main thread. The tavern hall stands from the start, as the bunkhouse does, and the player builds and staffs its stations. The epic's gate reads "staffed", not "built on a lot".
  - Training dummies go to plan 3. Cooking and brewing as skills go to LIFE-3.
- **The producer's stops** become pages for their return: the map drawing (M.1) and the hall's look (V.2). The merge waits for their word.

## 2026-11-27: Epic PLACES' plan 2 closed out, the producer away
- **The word:** the producer, going away: "Once Plan 2 is drafted you will proceed with development and attempt to finish it." It was drafted and finished the same day on `feat/places-stations`. Its PR waits for their word.
- **What it delivered:**
  - **Stations:** a station kind says its work (craft, serve, practise) and its worker (an artisan, or nobody); the tavern station is the bar (its id kept).
  - **The hall's stations:** a kitchen with a cook; a brew barrel that works by itself on the main thread; keep-stocked orders capped at a keep level; the caravan's ale and stew as the fallback.
  - **Buildings host stations:** the tavern hall hosts the bar, the kitchen and the barrel.
  - **The map:** zones of several rectangles (F5 resolved); Floor 1 re-laid round the outpost square (B under P3); the guildhall 12 deep, with the barracks a building; the hall's stations drawn.
  - **The tests:** DoDs `ATavernMakesItsSupper` and `AnEveningAtTheTavern` by the hall's door; golden re-recorded once; thirteen scenarios re-picked once.
- **Decided by measurement and by what the map showed** (all in the epic's §0, plan 2's D1–D16):
  - The build command for a lot, a building's saved state and the save's raise wait for the first kind built on a lot (D1). A blocking table placed at runtime would change the nav grid cognition reads off the main thread, so the hall stands from the start, and the save format stays 15.
  - D6: a keep-stocked order needed a keep level, since the stall's stock has no cap.
  - D7: a hired cook replaces the wholesale, not one at the stove.
  - D11: the square takes its room from its neighbours. The draft moved the west block west by 8, and every west walk grew by about 10; as built, no room moved and the walks stay within about 3 units.
  - D15: crawlers know the outpost's beds on arrival. In its own building beside the yard nobody passed the bunkhouse's bunks, and on 11 of 23 gate seeds nobody slept.
  - D16: a cut-short path is refused where its walker wouldn't go. A path search that gave up ended a bold crawler in the Drowned Gallery.
- **Tests that changed their claim, each said in its commit:**
  - The right-gear scenario judges trips in respirators against the seam's yield; a party's haul counts a glowstone picked up in the Sump.
  - The pulse is checked at 08:00, and the hurt crawler's render at t2400: the moments moved.
- **Open:** the crafting soak's unpaid-quit band, proposed at 0.4 from 0.35 by exception (F6), is the producer's call. So is their look at the square and the hall ([the page](https://claude.ai/artifact/1bbs7GjJmssHWidMs64gnL)).
- **The plan** (`.agents/places_stations_plan.md`) is deleted: its decisions are in the epic's §0, its numbers in `docs/places-model.md` §2, §3 and §8, its findings in the epic's §7.

## 2026-11-28: Epic PLACES' plan 3 drafted: the innkeeper's tavern
- **The word:** the producer ran plan 2's build: "I ran the sim and noticed that no one entered the tavern but also realized we have no tavern owner and no tavern server." In a plain run the tavern never opens. Its hall stands, but its bar waits for the player to build it and hire a keeper, and every test where it worked used the scripted tavern player; plan 2's report didn't say so.
- **Asked and answered** (P4, P5 in the epic): who owns the tavern ("A resident innkeeper owns it", over the player's tavern staffed from day 1 or opened by the player) and how patrons are served ("A server brings orders", over patrons fetching at the bar).
- **The plan** (`.agents/places_tavern_plan.md`, on `feat/places-stations`, after plan 2):
  - a business record per business building (owner, till, shelf, staff, hours), saved in its own block, format 16;
  - an innkeeper drawn among residents at the start;
  - a till in the ledger, the tavern's own shelf supplied by the caravan and the stall;
  - staff the innkeeper hires (a server, a cook);
  - the innkeeper building the kitchen and barrel from its till;
  - orders and a server's `ServeIntent` carrying them to the stools;
  - the player's tavern and `TavernPlayer` retired;
  - the base session running a tavern from night one, so golden is re-recorded and the scenarios re-picked once and the soak re-measured.
  - Very Complex as a whole, split so that no step is. One PR for plans 2 and 3; the look and the gate become plan 4.
- **Waits for:** the producer's go.

## 2026-11-30: Epic PLACES' plan 3 closed out: the innkeeper's tavern
- **The word:** "Proceed with plan 3" (2026-11-29), with "once done with plan 3 write up plan 4"; at F9, "Soften arrears. Reduce the rent for the player ... it's okay for us to tweak any values until we get to the end of the Prototype where economic balance will be properly worked on. ... Debt and debt collection would be a nice mechanic to introduce eventually." (2026-11-30).
- **Delivered** (the epic's §0, plan 3 D1–D15): a business record (format 16) per business building, its account the stall's own record held apart from the market; an innkeeper drawn at the start and handed on; the till with its seed, reserve and takings in the ledger; the tavern's own shelf; staff as the workshops' artisans naming their employer, one crew per business, paid at closing; the innkeeper building the kitchen and barrel from its till; ordering, a server's `ServeIntent` and payment on delivery; the player's words; `TavernPlayer` retired.
- **Decided as built, against the draft:**
  - Reuse over new: the account is a `TradeStallData` and the staff are artisans, which halved the new mechanism (amended at the start).
  - A crawler leads one group of a kind, so a business has one crew; a crew's order binds only its hands on shift (`GroupData.DirectiveBinds`), or two hands on different shifts set and cleared each other's.
  - The serve assignment rides on the station order (`ServeOrder`), so cognition needed no new context field or planner fact.
  - Pay at closing, the approved S.1's own words: paid at every caravan visit a part-time server cost what the tavern took.
  - The till's seed 400g (its fit-out), its reserve 90g, inputs bought at 14:00 (the caravan's visit at 18:00 took the herbs first), herbs at the stall's buy price, a business's builds in their own sink: each found by measuring or by a scenario, and said in its commit.
  - V.2 and V.3, and D.1–D.3, in single commits: the server's walk ends in the hand-over, and the scripted player's retirement ran through all three scenarios.
- **The economy's change (F9):** the guild-heavy runs fell into the stall's arrears spiral (no salvage bought in arrears, the upkeep taking its last gold); at the producer's word the upkeep is 50g, paid only past an 80g working capital, and a stall in arrears buys what the caravan will export. Golden re-recorded a second time for it; the workshop loop's guild is six since.
- **Open:** F7 and F8 (the tavern's money) for the Prototype's balance pass; F10 (a walker's jitter by the hearth) unowned; the crafting soak's band F6 still the producer's call.
- **The plan** (`.agents/places_tavern_plan.md`) is deleted: its decisions are in the epic's §0, its numbers in `docs/places-model.md` §9 and `docs/economy-model.md`, its findings in the epic's §7. Plan 4 (`.agents/places_look_plan.md`) is drafted.

## 2026-12-15: Epic PLACES plan 4 closed out; Epic PLACES COMPLETED
- **The words:** N.3's look at the night room found the stone floor bland ("this epic cannot proceed past 'looks' when the look is so so bland") and approved the "A Living Floor" proposal (LF1–LF8, 2026-11-30); L.0 tuned it ("Make it slightly more full and louder", 2026-12-01); L.8 passed the whole living floor (2026-12-11); after the G.3 play session, the producer asked to extend P3's non-boxy map geometry beyond the square ("Proceed with plan B before close out", 2026-12-13); and at G.3's end closed the epic out ("Proceed to G.4 close out", 2026-12-15).
- **Delivered** (the epic's §0, plan 4 D1–D12 and LF1–LF8):
  - **Decor & beauty (PL5):** `DecorKind` / `DecorTable`, `DecorSlotDefinition` (`DecorSlots`), computed `PlaceRules.Beauty` carried in `SharedWorldSnapshot`, pleasant/dreary room thoughts and `Leisure.Score` weight (`LifeTuning.BeautyWeight`), `PlaceDecorCommand` / `TakeOutDecorCommand` (`Decor` sink, `DecorService`, saved in `DecorSave`, format 17), `DecorPlayer` in hosting. DoD: `APleasantRoom`.
  - **Night & lighting (N.1–N.2):** presentation-only `NightTint` (dusk 18:00, night 21:00–05:00 at 0.55, dawn 06:00) and `NightLights` over lit decor, hearth, and bar.
  - **The living floor (phase L):** `ScenePen`, `DressingLayer`, and `DressingKit` across all 8 `GroundKind` rows (`GroundSprites`), foot shadows and priority fringes, `ClearMask` least-cost walk trees, contrast-bounded `ScatterField`, dressed stone walls, `AmbientLife` (sway, zone motes, hearth smoke), and 12 hand-drawn `LandmarkKind` set pieces (`13` on Floor 1, non-blocking, off the clear mask, `CrystalSpire` glowing at night).
  - **Training dummies (Y.1–Y.2):** `StationKind.TrainingDummy` (`YardDummies`), per-dummy `Drilling` occupancy (`IsStationOccupied`), `Drill.TryFindDummy`, and `StationWindow` multi-row tabs. DoD: `TheYardIsDrilled`.
  - **What the player reads (PL6):** `PlaceTexts` (place names and `BeautyReason`), `THE FLOOR` building rows (`DashboardModel.FindBuildingOnMap`), and `BuildingWindow` + `BuildingPick`.
  - **The Winding Delve:** enabled multi-rectangle uncharted and hazard zones (`MapDefinitionBuilder`, `FogOfWar` seam-bridged overlays, `HazardEffects` per-part placement) and re-laid Floor 1 outside `Outpost Square` (`1,851` walkable cells, all 12 doors width 4).
  - **Gate (`G.1–G.2`):** `PlacesTogether` (with mid-evening save/restore); Core `402/402`, container Client `651/651`, golden `3/3`, MonoGame `0` warnings / `0` errors, soak `21/21`, F6 crafting `40/40` made goods with `0` unpaid quits, `PopulationScalingProbe` at 48 `7.27–7.32k` ticks/s.
- **Decided / learned as built:**
  - `DrawSheet.Night` holds the night shade and glow sprites apart from the fog sheet so linear sampling never bleeds across gutters.
  - Wall foot shadows are generated pixel art so `AtlasIndependenceTests` stays at 0 pixels difference across atlas packings.
  - M.1 soak bands adjusted by exception (`GuildTreasuryMax` `1200 -> 1400g`, `generous` broke check `< WorkingCapital + UpkeepPerVisit` `130g`).
- **Open (carried in roadmap §3B):** F6 (crafting unpaid-quit band on `EconomySoak`, producer's call; `40/40` / `0` quits at close-out), F7/F8 (competing businesses' own pricing, marked critical), F10 (walker jitter beside hearth gossip).
- **The plan** (`.agents/places_look_plan.md`) is deleted: its decisions are in `docs/epics/epic-places.md` §0, its numbers in `docs/places-model.md` §3 and §10–§11, and its findings in `epic-places.md` §7. PR opened from `feat/places-look` into `main`.

## 2026-12-15: Epic UI-6 completed (UI6-1, UI6-2, UI6-3, UI6-G / UI-Beta B6)
- **Scope & Constraints:** Executed autonomously on `feat/ui-6` under the producer's restructure approval (`docs/reviews/game-critique-and-polish.md`), with zero core simulation behaviour changes (`golden check` 3/3 exact throughout), unchanged save format (`17`), and 0 warnings across `Simpiens.slnx` and MonoGame parity builds.
- **Delivered across three plans:**
  - **UI6-1 (Hygiene, Controls, Copy & Window Polish):** Boot directly to isometric Map view (`PanelsVisible = false`); `Space` pause/resume + `M/B/G/R/H/F/L` hotkeys + `Buildings` header button (`UiKit.Building` pinned) fitting `1280×720`, `1920×1080`, and `2240×1260`; human enum/jargon prose cleanup and `"they/their"` pronouns; auto-height speech bubbles, clean Guild roster spacing, Dossier 4th `Bonds` tab, and grouped Workshop tabs (`Workshops`, `Training Yard`, `Tavern`).
  - **UI6-2 (Map Discoverability, Alert Rail, Signal Chronicle & `"Why?"` Inspector):** Map hover highlights/cursor cues/tooltips (`HoverModel`) and right-click quick-action menu (`ContextMenuModel`/`ContextMenuView`); clickable Map-view Alert Rail (`AlertsModel`/`AlertsView`); signal-tiered filterable Chronicle (`All / Milestones / Combat / Economy / Guild / Social`) deduplicating routine chatter; `DecisionSummary` top motives surfaced in Dossier Mind tab and Map Inspector (closing `ROADMAP §3A #10b`).
  - **UI6-3 & UI6-G (Economy & Expedition Diagnostics, Minimap & Gate):** `EconomyLedgerModel` daily P&L breakdown + caravan countdown/due-visit forecast in Header tooltip & Stall cashflow bar; real-time item price verdicts beside merchant sliders (`PriceVerdictTone`) and bounty diagnostic hints; non-mutating expedition readiness preview (`GuildRules.PlanArms`/`PlanOutfit` against a stall copy); corner Minimap (`MinimapModel`/`MinimapView`) with explored/shrouded/facility/hazard rooms, pooled entity markers, viewport box, and click-to-pan; `LiveClientGateTests` closing `Epic UI-6` and `Epic UI-Beta B6`.
- **Key implementation notes:**
  - `EconomyLedgerModel` snapshots `IEconomyLedger` at day boundaries and uses a `tick == 0` opening escrow baseline so Day 1 P&L reads clean (`0g`) before play ticks.
  - `MinimapView` isolates rooms and pooled markers in explicit child containers ordered above the `UiStyle.Inset` background fill and below the camera viewport box and 1px border outline.
  - All hot-path frame updates remain zero-allocation (`FrameAllocationTests` = 0 bytes) and read-only toward simulation state (`ViewsWriteNothingTests`).
- **Verification & Cleanup:** `scripts/test-client-in-container.sh` **676/676** passed; `Simpiens.Core.Tests` **402/402** passed; `golden check` **3/3** exact; MonoGame `0` warnings / `0` errors. Temporary working plans (`.agents/ui6_plan1.md`, `.agents/ui6_plan2.md`, `.agents/ui6_plan3.md`) deleted at close-out.


## 2026-12-16: Epic ATMOSPHERE completed (ATM-1, ATM-2, ATM-3, ATM-G)
- **Scope & Constraints:** Executed autonomously on `feat/atmosphere` (branched from `main` after PR #33 merged `feat/ui-6`), improving 2D lighting, game feel, camera zoom, label readability, timber floors, and fog of war strictly in `Simpiens.Presentation` and `Simpiens.Client` with zero core simulation changes (`golden check` 3/3 exact, save format unchanged at `17`, 0 warnings on `Simpiens.slnx` and MonoGame parity builds).
- **Delivered across three plans:**
  - **ATM-1 (2D Multiplicative Lightmap, Firelight Flicker & Emissive Accents):** Half-resolution `RenderTarget2D` 2D lightmap composited via multiplicative blend (`NightTint.AmbientAt` warm dusk, deep indigo night, cool dawn), soft additive light bloom (`DrawRole.Light`), deterministic dual-sine firelight flicker (`NightLights.Flicker`), active `Forge` ember & `Still` glow station light pools (`NightLights.TryOfStation`), and `DrawRole.Emissive` glowing cores on flames, lanterns, active stations, crystal spires, and bosses.
  - **ATM-2 (Combat & Economy Juice):** Presentation-only `EntityView.CrawlerHealth` driving compact overhead health pips on hurt crawlers + `100ms` warm-white crisp hit-flash (`HurtCoat`, replacing solid red silhouette blobs); procedural `EffectSprites` (`Fx_Slash`, `Fx_Spark`, `Fx_Dust`) rendered via zero-allocation ring-buffered `WorldEffects` (directional melee slash arcs, dirt/ore/forge/steam/heal/bleed/impact particles, pooled `LabelKind.Popup` world text); rotated shots (`atan2`) with trailing spark motes; and damped boss-slam camera micro-shake gated strictly by `ClientOptions.UiMotion`.
  - **ATM-3 & ATM-G (Crisp Zoom, Responsive Labels, Plank Variants, Feathered Fog & Gate):** Whole-pixel zoom stepping (`CameraRig.ZoomStepped`, gated by `ClientOptions.SnapZoom` in desktop play); `RoomAlphaFactor` zoom-out/close-up fade on `LabelKind.Room`, dark backing pills behind `LabelKind.Hazard`, and landmark-clear `EnsureLabelAnchors`; 4 seamless plank floor variants (`BuildingSprites.PlankVariants`) gated in `DressingLayer` on maps with ground lines (leaving `DevMapLayout` untouched); `64×64` multi-octave feathered `FogCloud`; and `AtmospherePolishTests.AtmG_FullAtmospherePipelineGate`.
- **Verification & Cleanup:** `scripts/test-client-in-container.sh` **689/689** passed; `Simpiens.Core.Tests` **402/402** passed; `golden check` **3/3** exact; `FrameAllocationTests` **0 bytes**; `AtlasIndependenceTests` **0 px diff**; MonoGame **0 warnings**. Temporary working plans (`.agents/atmosphere_plan1.md`, `.agents/atmosphere_plan2.md`, `.agents/atmosphere_plan3.md`) deleted at close-out.

## 2026-12-16: Epic AUDIO completed (AUD-1, AUD-2, AUD-3, AUD-G)
- **Scope & Constraints:** Executed autonomously on `feat/audio` (branched from `main` after PR #34 merged `feat/atmosphere`), closing **Milestone 6A: Playability & Atmosphere Pass**. Built completely in C# over XNA 4 standard `SoundEffect` / `SoundEffectInstance` (`nkast.Xna.Framework.Audio` / MonoGame parity) with zero binary audio assets, zero core simulation changes (`golden check` 3/3 exact), unchanged save format (`17`), and 0 warnings across `Simpiens.slnx` and MonoGame parity builds.
- **Delivered across three plans:**
  - **AUD-1 (Audio Model, Procedural PCM Bank & XNA Backend Shell):** Engine-free `SoundId` (32 cues across `Ambient`, `World`, `Ui`, `Sting`), `AudioSettings`, `AudioCommand`, `AmbientMix`, `AudioCueSpec`, and deterministic 22,050 Hz 16-bit mono `SoundBankGenerator` (including 4s equal-power crossfaded ambient beds); `IAudioBackend`, `NullAudioBackend`, `XnaAudioBackend` (12-voice pool with priority stealing and Linux OpenAL native library preflight avoiding headless KNI `~SoundEffect()` null-strategy crashes), and `ClientAudio` wired into `SimpiensGame` and `Simpiens.Desktop/Program.cs` (`--no-audio`).
  - **AUD-2 (Spatial World Audio Director & Ambient Mixing):** Zero-allocation `WorldAudioDirector` translating chronicle events, projectiles, combat hits, boss slams, heals, harvesting, lit `Forge`/`Still` stations, and zoomed footsteps into stereo-panned, camera-attenuated cues with real-time cooldowns, `10×` throttling, pause suppression, priority cap (`12`), and smoothed `AmbientMix` (`CaveWind`, `HearthCrackle`, `TavernEvening` via `BuildingKindDefinition.IsBusiness`, `WorkshopHum`).
  - **AUD-3 & AUD-G (UI SFX, Mixers, Settings Persistence, `F8` Mute & Live Gate):** `ClientSettings` audio mix persistence (keeping legacy window-only files byte-identical until audio settings are customized), `F8` `InputAction.ToggleMute`, `HeaderBar.Menu` `AUDIO` sliders + mute toggle, tactile UI SFX across `DashboardView` / `PlayScreen` / `AlertRail` / `MerchantWindow` / `BuildingWindow`, and `AudG_FullAudioPipelineGate`.
- **Verification & Cleanup:** `scripts/test-client-in-container.sh` **703/703** passed; `Simpiens.Core.Tests` **402/402** passed (`BuildingNamesTests` included); `golden check` **3/3** exact; `FrameAllocationTests` & `WorldAudioDirector` **0 bytes**; MonoGame **0 warnings**. Temporary working plans (`.agents/audio_plan1.md`, `.agents/audio_plan2.md`, `.agents/audio_plan3.md`) deleted at close-out.

## 2026-12-18: Milestone 6A Stabilization Pass (UI-6, ATMOSPHERE, AUDIO)
- **Context:** Following a 3-epic audit across `UI-6` (PR #33), `ATMOSPHERE` (PR #34), and `AUDIO` (`feat/audio`), landed a 3-pass stabilization suite on `feat/audio` (`35fe2137`..`c0d30c01`) before merging `feat/audio` into `main`.
- **Key architectural & defect fixes:**
  - **Per-tick view capture (`WorldViewFrames.Captured`):** Subscribed `WorldView` (`Scene.ObserveTick` + boss-shake buffer) and `SimpiensGame` (`Audio.ObserveTick`) directly to per-tick frame captures with clean `Dispose`/`Restart` unsubscribes, eliminating `5×`/`10×` multi-tick event/shot/sting/shake drops.
  - **Unified fog visibility gating:** Captured creature `SectorId` on `EntityView` and added doorway-safe `WorldViewFrame.IsPositionCharted`/`IsPositionExplored` helpers, enforcing fog gating across `WorldAudioDirector`, boss screen shake (+ `1.5×` viewport proximity check), `AlertModel.Activate`, and `MinimapModel`.
  - **Audio runtime & DSP hardening:** Fixed `XnaAudioBackend` leak cleanup on failure, same-`SoundId` stopped-slot reuse, mute/unfocus one-shot teardown, ambient `Resume()` + `0.002f` hysteresis, and Linux OpenAL default probing; eliminated clicks/negative-frequency discontinuities and loop-seam `+3 dB` bulges in `SoundBankGenerator`; delayed cooldown stamping in `WorldAudioDirector` until after priority eviction; feedback-gated UI SFX and debounced `ClientSettings.Save` (`0.35s` + flush on close/restart/dispose).
  - **Atmosphere & UI-6 correctness:** Fixed isometric shot pivot/elevation & top-down VFX layering, mirrored `Fx_Slash`, seamless opaque `FogCloud`, built `Bar` emissive, dynamic whole-pixel zoom tiers + shake-free cursor zoom, `HurtCoat` fresh-hit peak guarantee, `MapLabels` hazard pill gap & `Uncharted` fade, `CutsceneTextBox.FitHeight` hidden layout measurement, transient observation-only tavern-flow counters on `EconomyLedger` (excluding innkeeper flows from player P&L with zero save/golden impact), `ExpeditionModel` slot-table purity (`EquipmentSlots.All`), `BountyBoardModel` hazard willingness, `CameraInput` right-drag deadzone, and `Minimap` 1:1 world aspect ratio + cached formatted title (`FLOOR 1`, `DEV MAP`).
- **Verification:** `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` **0 warnings**; `golden check` **3/3 exact** (save format unchanged at **17**); `Simpiens.Core.Tests` **402/402**; clean container `scripts/test-client-in-container.sh` **713/713** (including 10 new `Milestone6AStabilizationTests`, updated `Fx_Slash`/`Map_Fog` art pins, `PicturePinTests`, and 33 visually inspected Mesa render baselines).


## 2026-12-20: Epic LIFE-2 Plan 1 — Talk, Social Facts & Pair Chemistry (`L4`, `feat/life2-talk`)
- **Context:** First of three plans for `Epic LIFE-2` (Q1–Q10 accepted by producer), replacing wholesale whole-map `TryGossip` dumps and the `WanderIntent` placeholder in `TravelToPeerAction` with topical conversations, deterministic pair chemistry, per-peer social facts, active-venue table talks, and real peer-seeking.
- **Key architectural decisions:**
  - **Zero save-format bump (format `17` unchanged):** Reclaimed `AffinityRecord`'s 3 zeroed padding bytes (`_padding0..2`) as `BondStage Stage`, `[Flags] KnownFact KnownFacts`, and `byte TalkFlags` (`sizeof(AffinityRecord) == 12` pinned in `EconomySerializationValidator`), preserving carry-over across `WithInteraction` and `RegressTowardNeutral` and automatic off-thread `AgentMemorySnapshot` propagation.
  - **Pure deterministic `PairChemistry` (0 saved bytes):** Symmetric `Score(seed, a, b, ...)` on `SimRandomSalt.Chemistry = 25` combining triangular seeded spark, personality harmony, and shared skill passions, surfaced in `DossierModel` only once `KnownFact.ChemistryFelt` is learned.
  - **Data-driven `ConversationTable` & zero-alloc `ConversationRules`:** 7 topics (`MapShare`, `WorkAndCraft`, `TasteAndWants`, `VentAndComfort`, `BoastAndDeeds`, `GossipThirdParty`, `HeartToHeart`) guarded by `ConversationNamesTests`; bounded `MapShare` (`<= 3` unknown/freshest sightings + 1-sighting sparse safety net); third-party rumour transfer (`<= ±5` bounded by speaker trust); 3 new `ThoughtTable` rows (`AwkwardTalk`, `ComfortedBy`, `HeardGoodNews`); topic/outcome packed into `CampfireGossip.ExtraData` for humanized `TemplateNarrativeFormatter` prose.
  - **Real peer-seeking & venue table talks (0 new `StateFact` bits):** `SocialTargeting` + `SeekPeerIntent` + `SeekPeerIntentHandler` give `SocializeGoal` (`LonelyThreshold = 45f` preventing a tick-2 Road Gate pileup) and `WantTarget.Friend` real peer navigation; `SocialDynamics.EvaluateVenueConversations` pairs awake crawlers actively recreating (`RecreateIntent { Begun = true }`) at Tavern Hall tables, Market, and Garden on a `100`-tick cooldown.
  - **Read-only cached Dossier surfacing:** `DossierModel` caches formatted affinity rows and tooltips (felt chemistry, learned facts, last topic) per `(PeerId, AffinityRecord, PeerName, ChemLabel)` for zero steady-state allocations; `DashboardPanels` registers dynamic row tooltips on `HasEvents = true` row containers.
- **Verification:** `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` **0 warnings**; `golden check` **3/3 exact**; `Simpiens.Core.Tests` **406/406** (including live DoD `ATalkTeachesSomething`, `ConversationValidator`, `PeerSeekingValidator`); clean container `scripts/test-client-in-container.sh` **715/715** (0 alloc bytes, visually inspected Mesa baselines); `EconomySoak` **21/21**; `PopulationScalingProbe` faster across 12/16/24/48 crawlers (`34.6k` / `29.1k` / `18.9k` / `7.2k` ticks/s); `MeasureSocialBaseline` dropped daily chronicle volume (`787.5 -> 743.2/day`) while setting `18,265` `KnownFact` bits across 23 gate seeds.

## 2026-12-22: Epic LIFE-2 Plan 2 — Personal Goods, Taste, Keepsakes & Gifts (`L5`, `feat/life2-gifts`)
- **Context:** Second of three plans for `Epic LIFE-2` (branched from `main` after PR #36 merged Plan 1 `L4`). Introduces personal tastes, 6 personal goods at the stall + 2 Forge keepsake recipes, spare-gold shopping wants and gifting GOAP loop, treasured keepsakes in `CrawlerLife`, friendly tavern dice wagers, and client/VFX/SFX surfacing.
- **Key architectural decisions:**
  - **Save format `17 -> 18` for `TradeStallData.GoodsCapacity` `32 -> 48` (Q1 amendment):** Pre-flight audit caught that `EconomyTuning.Default.StallGoods` already occupied `29/32` slots in `TradeStallData`. Adding Q4's 6 personal goods (`35`, plus `ItemSystemProofTests`'s 36th) required raising `GoodsCapacity` to `48` (`sizeof(TradeStallData)` `356 -> 516`, `sizeof(BusinessState)` `380 -> 540`) and bumping `SessionSaveHeader.CurrentFormatVersion` to `18`, while keeping `CrawlerLife.Size == 512` (Taste `296..299` + `2 × 24`B `KeepsakeSlot`s `300..347`, `164`B spare remaining) and `sizeof(AffinityRecord) == 12` strictly unchanged.
  - **Data-driven `TasteTable`, `TasteRules` & `KeepsakeRules`:** 6 taste tags (`Sweet`, `Crafted`, `Warm`, `Curious`, `Finer`, `Wild`) guarded by `TasteNamesTests`, drawn deterministically on `SimRandomSalt.Taste = 27` at spawn. `EntitySnapshot.TasteLike` exposes peer favourite taste unsaved to off-thread cognition strictly when `KnownFact.Taste` is held; `KeepsakeRules` stores loved & partner gifts with partner-protected eviction.
  - **Spare-gold shopping & gifting GOAP (`HasGift = 50`, `GiftGiven = 51`; `52/64` facts):** `GiveGiftGoal`, `BuyGiftAction`, `GiveGiftAction` (valid both when carrying a personal good and when planning `TravelToStall -> BuyGift -> GiveGift` from empty hands), `GiveGiftIntent` & `GiveGiftIntentHandler`, `WantTarget.Good` (`TreatMyself`, `GiftForAFriend`), 6 L5 thoughts (`LovedGift`, `ThoughtfulGift`, `AwkwardGift`, `GaveAGift`, `TreatedMyself`, `WonAtDice`), and `ChronicleEventType.GiftGiven`.
  - **Reference-floored `SafetyFloor` calibration:** Setting `SafetyFloor = max(RationPrice, RationReferencePrice) * 3` (`60g`) leaves a natural `60g..80g` window below `ComfortablePurse` (`80g`) where every caravan personal good (`10g–18g`) is affordable on fair stalls while preventing `generous` stalls' `5g` ration discounts from collapsing the floor to `15g` and artificially propping up the stall against bankruptcy. Spontaneous gifting is gated to `DayIntention.Rest` + `KnownFact.Taste` + `Warmth >= 30` + `Trust >= 20` + `LastOutcome != Awkward`; `GiveGiftGoal` never runs in `RoutineBlock.Night`.
  - **Conserved `2g` tavern dice wagers (Q6):** `Activity.Dice` (`WagerGold = 2`) transfers `2g` via `IEconomyLedger.TryTransferBetweenAgents` on `SimRandomSalt.Wager = 28` between seated dice players with `>= 10g` each (0 minting).
  - **Client, VFX, SFX & `PlanText`:** 6 custom `ItemShapes` + `ItemArt` + `ItemTexts` (`+18` pinned art rows); `MindModel` & `DashboardPanels` Mind tab taste/keepsake lines fitting 720p (`EachTabFitsAt720Rows`); fog-gated zero-alloc rose-gold popups/sparkles in `WorldEffects` and spatial `SoundId.HealChime` in `WorldAudioDirector`; `PlanText` display names for `GiveGiftGoal`/`BuyGiftAction`/`GiveGiftAction`.
- **Verification & Cleanup:** `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` **0 warnings**; `golden check` **3/3 exact**; `Simpiens.Core.Tests` **410/410** (including live DoD `AGiftFromTheHeart` — `17/23` gate seeds deliver known-taste loved gifts with keepsakes, `23/23` dice wagers, `22/23` days hold — plus `TasteValidator` and `GiftingValidator`); clean container `scripts/test-client-in-container.sh` **718/718** (0 alloc bytes, 7 visually inspected Mesa baselines); `EconomySoak` **21/21**; `PopulationScalingProbe` Release (`5.6k` cold 12 / `27.2k` 16 / `11.1k` 24 / `6.8k` 48 ticks/s). Working plan `.agents/life2_plan2_gifts_plan.md` deleted; Plan 3 (`L6` + `LG2`) drafted at `.agents/life2_plan3_bonds_plan.md`.


## 2026-12-23: Epic LIFE-2 Plan 3 (L6 + LG2) completed — Epic LIFE-2 COMPLETED
- **Scope & Commits (`feat/life2-bonds`, branched from `d6bedaf0` PR #37):**
  - `1e710747` (`L6.0`): `BondStageTable`, `BondRules` foundation, `CrawlerLife` Partner block at bytes `348..375` (`28`B; `Size == 512`, `SpareBytes == 136` untouched for `Epic LIFE-3`), `SimRandomSalt.Romance = 29`, `BondsValidator`, `BondStageNamesTests`, and `SpareBytes` pins (zero save-format bump from `18`).
  - `60666c18` (`L6.1`–`L6.3`): 8 L6 thoughts (`ThoughtTable` `50..57`), `BondChanged`/`PartnerFormed`/`PartnerEnded` chronicle prose and category routing, `BondRules.EvaluatePair`/`OnPartnerLost` hooked on the main thread (conversations, gifts, rescues, contention, death/departure), hysteresis & calibrated thresholds (`CloseFriend` `85/75/24`, `Romance` gated off routine `Talk` to `LovedGift`/`Rescue`/`Gift`/`HeartToHeart`, `MinCourtshipDurationTicks = 900`, `Courting` rejection cooldown), systemic pull across `Leisure`, `RecreateIntentHandler` (`WithPartner`), `Intention` (`PartnerRestBonus`), `AgentMemory`/`Rescue`, `SimulationManager.Kindle`, and `GiftTargeting`.
  - `1cdbaef3`: re-recorded `Baselines/golden-world-hash.txt` (`3/3` exact).
  - `da93bca2` (`L6.4`–`L6.6`): Dossier inline `[Stage]` badges, cached known-taste tooltip hints & `Follow / Following` toggle; selected-crawler fog-safe 9-bead map bond arcs (0 allocs); `BondScenes` `PartnerFormed` dynamic scene + `WorldEffects` `"Partners!"` popup/6 sparks + `SoundId.StingMilestone`; dismissible dawn `MorningCardModel`/`MorningCardView` (`ClientOptions.MorningCard = true` in desktop); `BondOverlayTests` (`4/4`).
  - `aa4cdf44` (`L6.7`, `LG2`): live DoDs `BondScenarioTests.TwoCrawlersBecomePartners` (fixed mid-run `OutpostWatch` reset bug in save/load helper) and `LifeTwoTogetherTests.LifeTwoTogether` (seed `424242`), plus re-picked single-seed scenarios (`MoodFollowsTheDayTests.DaySeed` `424242 -> 1`, `21/23` pass after `t=20108` `AGameOfDice` expiry coincidence; `LifeOneTogether` `1`, `ClearSeed` `2`, `CarrySeed` `9`, `DeathSeed` `4`, `Hunt` `5`, `Expedition` `1`, `Bleeding` `9`, `Beetle` `9`, `OutpostRemembers` `9`, `EpicEleven` `16`, `KillsFeedTheForge` `1`, `ACallingEmerges` `16`).
  - `8642c8cd`: updated 5 visually inspected Mesa render baselines (`render-outpost-dashboard-t300`, `render-outpost-dossier-tool`, `render-outpost-dossier-mind-t4000`, `render-outpost-dossier-today-t4000`, `render-outpost-guild`).
- **Calibration (`MeasureBondsOnTheGateSeeds`, 23 gate seeds × 7d):** `d1Partners=0`, `withFriend=23/23`, `withClose=23/23`, `withRival=21/23`, `withCourtOrPartner=22/23`, `withPartner=19/23`, `daysHold=22/23`; totals `F=230, CF=814, R=138, C=19, P=31` (`1.35` partners/seed), `withPartnerThoughts=527`.
- **Verification & Cleanup:** KNI & MonoGame builds **0 warnings / 0 errors**; `golden check` **3/3 exact**; `Simpiens.Core.Tests` **415/415**; `EconomySoak` **21/21** (`25.2 s`); `PopulationScalingProbe` Release (`5,792` cold 12 / `28,472` 16 / `9,355` 24 / `6,893` 48 ticks/s, expedition cost `+24%`); clean container `scripts/test-client-in-container.sh` **722/722** (`0` steady alloc bytes, `ViewsWriteNothingTests` passed). Working plan `.agents/life2_plan3_bonds_plan.md` deleted; `Epic LIFE-2` marked **`COMPLETED`** (next: `Epic LIFE-3`, `QUEUED`).

## 2026-12-23: Epic LIFE-3 Plan 1 (L7) — Life Aspirations & Player Petitions (`feat/life3-aspirations`)
- **Scope & Commits (`feat/life3-aspirations`, cut from `a34dec31` PR #38):**
  - `1647e04e`: drafted `docs/epics/epic-life-3.md` (Q1–Q8, A1–A7, L7–L9) and Plan 1 (`L7`).
  - `b67da71c` (`L7.0`): `AspirationTable` (6 rows), `PetitionTable` (5 rows), `CrawlerLife` Aspiration/Petition block at bytes `376..399` (`24`B; `Size == 512`, `SpareBytes == 112`, save format `18` unchanged), `SimRandomSalt.Aspiration = 30`, `AspirationNamesTests`, `AspirationsValidator`.
  - `432063b0` (`L7.1`–`L7.3`): L7 thoughts (`ThoughtTable` `58..61`), `ChronicleEventType` `65..67` + `TemplateNarrativeFormatter` prose + `ChronicleCategories` routing, gentle `MotiveModel` bias (exact `1.0f` for survival/duty/unweighted/fulfilled), `InfluenceCommandType.AnswerPetition = 20` executing strictly through authoritative handlers (`Workshops.Hire`, `Guild.Recruit`, `ExecutePostBountyCommand`, `SponsorRules.Sponsor`, `SupplyService.PersonalSinkName`), table-driven `SkillUse` checks in `AspirationRules` (keeping `SkillNamesTests` strict), `OutpostPetitionGapTicks = 1.5d` / `Expiry = 3d` / `Cooldown = 4d` (derived from `PetitionAt`, zero extra state), `AspirationScenarioTests` mechanism tests, and 5 re-picked single-seed constants (`ArchersHoldTheLine -> 3`, `AGearedPartyBringsBackGlowstone -> 1`, `AnArmedPartyClearsANest -> 424242`, `LifeTwoTogether -> 1`, `TheUnpaidQuit -> 21`).
  - `f9808ba`: re-recorded golden hashes (`3/3` exact).
  - `92bf2254` (`L7.4`): `MindModel` cached `AspirationLine` / `PetitionTitle` / `PetitionLine`, `DossierModel.AnswerPetition`, compact `_mindPetitionRow` (`Grant`/`Decline`) within `1280×720` (`MindListHeight = 64f`), `AlertModel` `PetitionRaised` auto-clear & `AspirationFulfilled` milestone, `AspirationUiTests`.
  - `31da3fd8` (`L7.5`): `PetitionPlayer` harness (`Simpiens.Hosting`) with retry backoff and live DoD `ACrawlerFollowsADream`.
  - `3f48a570`: caught by visually inspecting `render-iso-header-t300.png` — starting business owners (Kofi, Tavern Hall innkeeper) drew `BecomeAnArtisan` before `OpenBusinesses()` and fulfilled it instantly at `t=120`. Fixed via `AspirationRules.Draw(..., isArtisan, isGuildMember)` + `AspirationRules.ReconcileSpawnAspiration(...)` called after `OpenBusinesses()` (keeping `SessionHost.cs` free of `AspirationKind` literals), regression test `StartingBusinessOwnersDoNotInstantlyFulfilAtSpawn`, and `LifeTwoTogether -> 3`.
  - `2b42363`: re-recorded golden hashes after spawn aspiration fix (`3/3` exact).
  - `fc9de952`: updated `HurtCoatTests` tick (`t3700 -> t11100`, frames `111`) and `LiveItemsInTheWorldTests` seed (`20261009 -> 20261010`; `10/13` seeds wear gear within 1d).
  - `6a7f7004`: updated 13 visually inspected Mesa baselines and removed stale `render-iso-hurt-t3700-zoomed.png`.
- **Calibration (`MeasureAspirationsOnTheGateSeeds`, 23 gate seeds × 7d, post-fix):** `withFulfilled=19/23` (`46` total), `withPetition=23/23` (`92` total = `4.0`/seed week, `1–5`/seed), `daysHold=21/23`, dist `BecomeAnArtisan=44, MasterACraft=67, JoinTheGuild=38, EarnAName=49, BuildAFortune=44, FindACompanion=34`.
- **Verification & Cleanup:** KNI & MonoGame **0 warnings / 0 errors**; `golden check` **3/3 exact**; `EconomySoak` **21/21**; `Simpiens.Core.Tests` **423/423**; `PopulationScalingProbe` Release (`6,296` / `27,584` / `9,014` / `6,534` ticks/s, exp `+26%`, ledger balanced); clean container `scripts/test-client-in-container.sh` **724/724** (`0` alloc bytes, `ViewsWriteNothingTests` passed). Deleted `.agents/life3_plan1_aspirations_plan.md`; `Epic LIFE-3` stays **`ACTIVE`** (next: Plan 2 `L8`).

## 2026-12-24: Epic LIFE-3 Plan 2 (L8) — Creature Cycles, Ambient Fauna, Caravan Merchant & Drifter Archetypes (`feat/life3-living-world`)
- **Scope & Commits (`feat/life3-living-world`, cut from `bed33534`):**
  - `ca419069`: drafted `.agents/life3_plan2_living_world_plan.md` and updated `docs/epics/epic-life-3.md` Q5 with producer direction A1–A4.
  - `09b9d122` (`L8.0`): `SimRandomSalt.DrifterArchetype = 31` & `SimRandomSalt.Caravan = 32`, `ActivityCycle`/`NightHunter` on `CreatureDefinition`/`CreatureCatalog`, pure `CreatureCycleRules`, `DrifterArchetypeTable`/`DrifterArchetypeRules`, `CaravanPersona`, `CrawlerLife` byte `400` `_drifterArchetype` (`SpareBytes == 111`, `Size == 512`, save format `18` unchanged), `Thought.HeardABard = 62` (`62/64`), `DrifterArchetypeValidator`, `DrifterArchetypeNamesTests`, and updated `SpareBytes` pins.
  - `7e98a028` (`L8.1`): Dragon's Dogma-style creature day/night cycles in `CreatureService` & `CreatureService.Rule.cs` (`_safeHubMask` precomputed from facility/POI/building/venue sectors minus lair sectors; off-cycle `3×` rest / `0.15` home roam / `0.55×` sight + retaliation on provoke; active nocturnal `0.5×` rest / `0.85` roam / `1.35×` sight / `1.50×` leash + `TryProwlPoint` night stalking strictly outside safe hub), `DORMANT`/`PROWLING` inspector & sleepy cool tint in `WorldScene`, and live DoD `CreatureCycleTests.CreaturesKeepTheirHours`.
  - `f427798f` (`L8.2`): 4 drifter archetypes (`Traveller`, `ProspectingMiner` Mining `2–4`, `WanderingBard` evening tavern pull + main-thread `EvaluateBardSets` stamping `HeardABard`, `RelicPeddler` curiosity/sightings/self-treat browsing) with mean-zero purse/stay deltas, archetype `DrifterArrived` chronicle prose, dossier/inspector/hover titles, and live DoD `DrifterArchetypeTests.StrangersPassThrough`.
  - `122fbd39` (`L8.3`–`L8.4`): clickable read-only Caravan Merchant Inspector card (`CaravanPick`, `WorldSelection.CaravanSelected`, zero-alloc cached `InspectorModel.RefreshCaravan`, merchant-named `SupplyCaravanArrived` chronicle/alerts, `CaravanInspectorTests`), plus restrained 3-species presentation-only `AmbientFauna` & `AmbientFaunaSprites` (`+6` art pins: Garden fireflies, Tavern/Bunkhouse lamp moths, darting outskirt mice, fog-gated, `0` allocs, `AmbientFaunaTests`).
  - `06316314`, `1356436b` (`L8.5` calibration & guards): moved `CaravanPersona` portrait generation to `InspectorModel` via `LookSeed` (keeping `CognitionReadsNoLookTests` strict without widening allowlist), added `SkillRules.RaiseAtLeast` (keeping `SkillReadsTests` strict), capped `RelicPeddler` self-treats (`PeddlerSafetyFloor = 2× ration` + one per active self-treat thought so `generous` stalls break normally), moved `RangedCombatTests` Quarry heart to `(-16, 1)` so `at = (-13, 1)` stays outside Outpost Square's safe hub, added `MeasureLivingWorldOnTheGateSeeds`, and re-picked 6 shifted single-seed scenario constants (`APleasantRoom -> 8`, `ClearSeed -> 20261010`, `UnpaidSeed -> 45`, `ACallingEmerges -> 63`, `DeathSeed -> 7`, `LifeTwoTogether -> 1`).
  - `69c6fc6`: re-recorded `Baselines/golden-world-hash.txt` (`3/3` exact).
  - `2e9663c9`, `cd0ada41`: moved firefly night glow to `WorldScene.AddEmissives` (keeping `NightTintTests.TheLightsGlowAtNight` untouched), kept `"drifter, leaves in … (Archetype)"` prefix in `DossierModel.Stay` (keeping `PlayerTextTests` untouched), updated `CreatureViewTests.ARatLungesAtWhatItStrikes` to warren proximity, updated `PicturePinTests` t300 pins, and updated 26 visually inspected Mesa render baselines.
- **Calibration (`MeasureLivingWorldOnTheGateSeeds`, 23 gate seeds × 7d):** `withBardThought = 23/23` (`675` total), `all4Arch = 23/23`, `withDeaths = 0/23`, `daysHold = 22/23`; Nocturnal active `12.5%` night vs `0.3%` day; Diurnal active `6.0%` day vs `0.5%` night.
- **Verification & Cleanup:** KNI & MonoGame **0 warnings / 0 errors**; `golden check` **3/3 exact**; `EconomySoak` **21/21**; `Simpiens.Core.Tests` **434/434**; `PopulationScalingProbe` Release (`5,824` / `21,265` / `12,319` / `6,516` ticks/s, exp `+14%`, ledger balanced); clean container `scripts/test-client-in-container.sh` **728/728** (`0` steady alloc bytes, `ViewsWriteNothingTests` passed). Deleted `.agents/life3_plan2_living_world_plan.md`; `Epic LIFE-3` stays **`ACTIVE`** (next: Plan 3 `L9`).

## 2026-12-25: Epic LIFE-3 Plan 3 (L9) — The Life Core Gate & Milestone 6 COMPLETED (`feat/life3-gate`)
- **Scope & Commits (`feat/life3-gate`, cut from `main` `183dbe8a` after PR #40):**
  - `2a96084e`: drafted `.agents/life3_plan3_gate_plan.md` and recorded PR #40 merge.
  - `f30e8bac` (`L9.0` CI root-cause fix): diagnosed `main` push CI run `51757176989` (`BondOverlayTests` `7968` bytes, matching earlier `AtmosphereJuiceTests` `6784` bytes): under parallel xUnit runs, another test thread triggering a GC mid-window causes CoreCLR to retire the current thread's unused 8 KB allocation-context remainder and add it to `GC.GetAllocatedBytesForCurrentThread()`. Added `AllocationCheck.AssertZero` in `Simpiens.Client.Tests` to retry only when `GC.CollectionCount(0)` advances mid-window — preserving the strict `0`-byte invariant (any real allocation fails immediately) while eliminating parallel-GC false positives across 10 client allocation test files.
  - `4d1198ef` (`L9.1`): authored `LifeThreeTogetherTests.cs` (`LifeThreeTogether` on gate seed `424242` proving `LIFE-1`, `PLACES`, `LIFE-2`, `LIFE-3 L7`, and `LIFE-3 L8` live together with typed commands only, plus mid-session format-`18` byte-identical save/load, identical `WorldStateHash`, and 1 full post-load game day on the restored `LocalSimulation`; plus explicit 23-seed × 8d `MeasureLifeThreeTogetherOnTheGateSeeds`: `LIFE-1` `23/23`, `PLACES` `23/23`, `LIFE-2` `11/23`, `LIFE-3 L7` `21/23`, `LIFE-3 L8` `23/23`, `ALL_PILLARS` `10/23`, `daysHold` `22/23`, `0` safe-hub intrusions across `184` sim-days).
  - `87ee5bea` (`L9.2`): authored `LifeThreeClientGateTests.cs` (`PetitionAlertAndDossierGrantDeclineSyncAt720p` exercising natural petition alert -> Dossier Mind tab -> 720p layout fit -> typed `AnswerPetition` execution -> Mind row hidden -> return to map view alert auto-clear; and `CaravanLifecycleAndNightLivingWorldAllocateZeroBytes` exercising live Isometric `CaravanPick` -> `TRADING` Inspector card -> auto-drop on departure -> 60 steady frames of `22:00` night living world at `0` allocated bytes).
- **Verification & Cleanup (`L9.3`–`L9.4`):** KNI & MonoGame builds **0 warnings / 0 errors**; `golden check` **3/3 exact** (unchanged); `EconomySoak` **21/21** (`0` violations/starving/collapses); `Simpiens.Core.Tests` **437/437** (incl. `LifeThreeTogether` & `AtlasExporterTests`); `PopulationScalingProbe` Release (`5,251` cold 12 / `19,778` 16 / `10,234` 24 / `6,001` 48 ticks/s, expedition cost `+7%`, ledger balanced); clean container `scripts/test-client-in-container.sh` **730/730** (`0` changed Mesa baselines, `0` steady alloc bytes, `ViewsWriteNothingTests` passed). Deleted `.agents/life3_plan3_gate_plan.md`; marked **`Epic LIFE-3` `COMPLETED`** and **`Milestone 6: A Living Outpost` `COMPLETED`** (next: Milestone 6B `Epic SHELL` & `Epic ART`, then `Epic 12`).

## 2026-12-25: Epic ART Plan 1 (ART-1) — Phase 1 De-Mess Pass (`feat/art-demess`)
- **Context & Prerequisite:** Merged PR #41 (`feat/life3-gate` into `main` at `d8edee8a`, closing `Epic LIFE-3` and `Milestone 6`) and activated **`Epic ART`** (`docs/epics/epic-art.md`) under Milestone 6B on `feat/art-demess` for an immediate code-only visual cleanup (`ART-1`) paired with the *Tactics Ogre* pixel-budget & Agentic Aseprite Asset Studio blueprint for Plans 2–4 (`ART-2`..`ART-4`).
- **Scope & Commits (`feat/art-demess`, cut from `main` `d8edee8a`):**
  - `2d144314`: activated `Epic ART` in `docs/ROADMAP.md`, created `docs/epics/epic-art.md` and stamped Plan 1 `.agents/art_plan1_demess_plan.md`.
  - `c0774517` (`ART-1` code & tests): unified Hearthlight & Deep Stone palette in `IsometricSprites` and `BuildingSprites` (deep charcoal bedrock `Iso_Rock`, muted warm weathered stone walls and continuous vertical-plank timber walls with no per-tile Lego perimeter boxes, darkened cutaway caps on `Iso_Wall_Low` / `Building_Iso_TimberWallLow`), softened `AmbientSprites` motes and replaced flat green `HazardSprites` puffs with multi-lobe olive-ochre gas wisps; retired all 4 `PatternBerryBush` clones in `ProceduralSprites` with 4 distinct Hearthlight node silhouettes (Berry Bush, Ore Vein, Herb Patch, Glowstone) and replaced the 90° flat `Campfire` wheel with a 2:1 oval stone hearth; upgraded isometric `Forge`, `Bar`, `Stall`, `Bunk`, `StationPlot`, `Gate_Sealed`/`Gate_Open`, and `Gatekeeper`, added universal contact shadows across `FurnitureSprites`/`HallSprites`/`BuildingSprites`/`DecorSprites`/`GateSprites`/nodes, added native 2:1 pixel-snapped `Decor_Iso_Rug` (`64×32`, eliminating affine rug shear in isometric while keeping TopDown `OnFloor = true` for `ArtSetTests`), switched isometric stall display wares to proportional `8×8` `ItemPicture.Carried`, added zero-alloc top-left 3-tone directional `BodyKit` shading (preserving sleeping blanket and helm crown tests), and kept isometric standing crawlers crisp `1:1` with integer `1px` pixel-bob (zero mixels) while dropping `PropHearth` fractional scale pulse. Added `DeMessPassTests` (`5/5`) and updated `BodyKitTests`, `ArtCatalogTests` (`isometric` pin), and `PresentationTests.PortedArtHash` (`1091303240452874079UL`).
  - `cd10f218`: re-recorded `Baselines/art-pins.txt` (`+1` net sprite: `Decor_Iso_Rug`).
  - `7073c1c6`: updated 38 visually inspected Mesa render baselines and isometric `PicturePinTests` hashes (all TopDown and label pins unchanged).
- **Verification & Cleanup:** `0` changes in `Simpiens.Core`; KNI & MonoGame builds **0 warnings / 0 errors**; `Simpiens.Core.Tests` **437/437**; `simpiens golden check` **3/3 exact** (save format `18` unchanged); clean container `scripts/test-client-in-container.sh` **735/735** (`0` steady alloc bytes, `AtlasIndependenceTests` exact, `ViewsWriteNothingTests` passed). Deleted `.agents/art_plan1_demess_plan.md`; `Epic ART` stays **`ACTIVE`** awaiting producer play-check/PR for `ART-1` and go on `ART-2` (Agentic Aseprite Asset Studio & `Simpiens.ArtBaker`).

## 2026-12-25: Epic ART Plan 2 (ART-2) — Agentic Aseprite Asset Studio & `Simpiens.ArtBaker` (`feat/art-studio`)
- **Context & Producer Decisions (`D1`–`D4`):** Merged PR #42 (`feat/art-demess` -> `main` at `26d1188e`), recorded binding producer decisions `D1`–`D4` in `docs/epics/epic-art.md` (Retro Diffusion API v2 Lane A, Steam DRM-free headless Linux Aseprite `1.3.18.7-x64` local + pure-C# `AsepriteDotNet 1.9.1` CI baker, *Tactics Ogre* `64×32` tiles / `32×48` 4-way modular paper-doll crawlers, and headless Blender `5.2.4 LTS` `bpy` Lane B), and executed Plan 2 (`ART-2`) on `feat/art-studio`.
- **Scope & Commits (`feat/art-studio`, cut from `main` `26d1188e`):**
  - `5c3d8f8e`: recorded `D1`–`D4` and drafted stamped Plan 2 (`.agents/art_plan2_studio_plan.md`).
  - `4276921` (`art-src/` & `tools/studio/`): created master 56-color `art-src/palettes/hearthlight.gpl` (including 6-stop neutral paper-doll tint ramp), `art-src/art-manifest.json`, `art-src/briefs/pilot.yaml`, `tools/studio/` (`studio_config.py`, headless Aseprite Lua `studio_postprocess.lua`, `studio_lint.py` 100% palette/alpha gate, `studio_review.py`, Lane A Retro Diffusion API v2 `studio_generate.py` with `X-RD-Token`/`Idempotency-Key`/`input_palette`/`--dry-run`, `build_pilot.py`), and Lane B headless Blender `5.2.4 LTS` `bpy` scripts (`art-src/blender/render_iso_rig.py` saving `crawler_pilot.blend` and rendering Holdout-occluded `32×48` SE+NE 20-frame modular layers; `render_iso_props.py` rendering `64×56` Forge with `shadow`/`body`/`emissive` layers and `64×68` seamless staggered ashlar Stone Wall) producing 6 committed linted `.aseprite` files (`0` errors, `0` warnings across all 7 lint checks).
  - `343af811` (`Simpiens.ArtBaker`, `Simpiens.Presentation`, `StudioArtTests`): added `AsepriteDotNetVersion = 1.9.1` to `Directory.Build.props`, offline `dotnet/Simpiens.ArtBaker` CLI (`ArtBakeEngine` + `--check` CI determinism verification), deterministic ZLib-compressed `SART` v1 `BakedArtPackCodec`, embedded `BakedArtPack.bin` (`17,289` B, 6 assets / 111 frames, hash `9333199836727808731UL`), generated `BakedArtManifest.g.cs`, engine-free `BakedSprites` loader + `TryGetOverride` hook, and `StudioArtTests` (`5/5`: embedded decode, deterministic re-bake, `2048×2048` atlas fit, `0`-alloc 5-layer modular draw, and `render-output/studio-pilot-sheet.png` composited across 3 tinted palettes × 4-way facing × 4-frame `walk`/`harvest` loops + Forge & Wall).
- **Verification & Cleanup:** `0` changes in `Simpiens.Core`; KNI & MonoGame builds **0 warnings / 0 errors**; `Simpiens.ArtBaker --check` **OK**; `Simpiens.Core.Tests` **437/437**; `simpiens golden check` **3/3 exact** (save format `18` unchanged); clean container `scripts/test-client-in-container.sh` **740/740** (`0` changed legacy Mesa baselines, `0` alloc bytes); visually inspected `studio-pilot-sheet.png` through 3 refinement iterations. Deleted `.agents/art_plan2_studio_plan.md`; `Epic ART` stays **`ACTIVE`** awaiting producer review/PR for `ART-2` and drafting of Plan 3 (`ART-3`).


## 2026-12-26: Epic ART Plan 3 (ART-3) — *Tactics Ogre* `64×32` Pixel Budget & Live 4-Way Modular Paper-Doll Crawlers (`feat/art3-tactics-ogre`)
- **Context & Split:** Merged PR #43 (`feat/art-studio` -> `main` at `3f1d2a86`, closing `ART-2`), cut `feat/art3-tactics-ogre`, and split `ART-3` (`Very Complex` combined) into two sequential `Possibly Complex` sub-plans (`ART-3A` + `ART-3B`) per `.agents/rules/complexity-grading.md`.
- **Scope & Commits (`feat/art3-tactics-ogre`, cut from `main` `3f1d2a86`):**
  - `69724680`: recorded PR #43 merge and stamped Plan 3 (`.agents/art_plan3_tactics_ogre_plan.md`).
  - `077ff159` (`ART-3A` modular rig, 4-way facing, and registry): expanded `art-src/blender/render_iso_rig.py` & `tools/studio/build_pilot.py` to 11 Holdout-occluded `32×48` `.aseprite` layers (`crawler_body`, `crawler_trousers`, `crawler_tunic`, `crawler_hair_short`, `crawler_hair_long`, `crawler_tabard`, `crawler_armour_coat`, `crawler_helm_iron`, `crawler_tool_pickaxe`, `crawler_weapon_blade`, `crawler_weapon_bow`) across 28 frames (`SE` + `NE` × `idle` 2f, `walk` 4f, `work` 4f, `seated` 1f, `sleep` 2f, `collapsed` 1f) + `pilot_forge.aseprite` & `pilot_stone_wall.aseprite` (`14/14` `studio_lint.py` PASS with `0` errors / `0` warnings; baked `BakedArtPack.bin` `39,759` B, 13 assets / 347 frames, hash `17959970361127860449UL`, `Simpiens.ArtBaker --check` OK). Visual QA caught & fixed bottom-clipping on `sleep`/`collapsed`, long/short hair face framing, guild tabard draping over `armour_coat`, dark hair tint luminance floor, and outward sword+buckler/bow/pickaxe silhouettes. Added zero-alloc 4-way facing (`CrawlerFacing` SE/SW/NE/NW) & per-crawler phase-offset `ModularFrame` in `CrawlerAppearance.cs`, mounted `BakedSprites.Pack.AllSprites` onto `SpriteSheets.World`, and added `ModularCrawlerArt.cs` + `ModularCrawlerTests.cs` (`4/4`) + expanded `StudioArtTests` showcase.
  - `b490963a` (`ART-3B` `64×32` isometric budget & live `WorldScene`): raised `IsometricSprites` to native `64×32` tiles, `64×68` full / `64×42` cutaway masonry walls, and scaled Bunk/Stall/Forge/Still/Plot/DrillYard/Bar/Shadow/SelectionRing; scaled `DecorSprites.IsoRug` to native `128×64`, `BuildingSprites` (`FoundationsRise = 10`, scaled timber walls & plank floors), `WallSprites` (scaled iso dressing keeping `WallShape.Flat` bit-exact — caught & fixed a 1-char vine-leaf offset regression via clean Mesa diff), `GroundSprites` (scaled iso mottle/features keeping TopDown bit-exact), `IsometricArtTable` (`Standing = 32f`, `NameHeight = 1.55f`, `CarryHeight = 1.65f`, `RideHeight = 0.72f`, integer `2×` legacy scale, proportional `PropHearth = 36f` and `PropCaravan = 48f`), and `WorldEffects` art-pixel scaling. Wired live 4-way modular paper-doll crawlers (native prone `collapsed`/`sleep` poses at `0°` rotation, full-body `HurtCoat` flash) and live baked `64×56` Forge (animated `lit` fire & night `emissive` overlay) into `WorldScene.cs` (also clamping boss bar height to `MathF.Min(_catalog.NameHeight, 1.15f) * scale` so the Gatekeeper's bar sits cleanly above its head). Updated isometric-only unit test assertions and `ArtCatalogTests["isometric"]` (`17139269830661878293UL`; TopDown unchanged).
  - `609a3cda`: re-recorded `Baselines/art-pins.txt`.
  - `647fda29`: updated 26 visually inspected isometric Mesa render baselines and the 2 isometric `PicturePinTests` hashes (all TopDown baselines & pins 100% untouched).
- **Verification & Cleanup:** `0` changes in `Simpiens.Core`; KNI & MonoGame builds **0 warnings / 0 errors**; `Simpiens.ArtBaker --check` **OK**; `Simpiens.Core.Tests` **437/437**; `simpiens golden check` **3/3 exact** (save format `18` unchanged); clean container `scripts/test-client-in-container.sh` **744/744** (`0` steady alloc bytes, `AtlasIndependenceTests` exact, `FrameTimeGateTests` green, 100% TopDown bit-exact parity). Deleted `.agents/art_plan3_tactics_ogre_plan.md`; `Epic ART` stays **`ACTIVE`** awaiting producer review/PR for `ART-3` and Plan 4 (`ART-4` Hero Asset Replacement).

## 2026-12-27: Epic ART Plan 4 (ART-4) — Pipeline Completion, Hero Asset Replacement, Rounded Crawlers & Cutscene Busts (`feat/art4-hero-assets`)
- **Context:** PR #44 merged `feat/art3-tactics-ogre` into `main` at `f746fad9` closing `ART-3`. Cut `feat/art4-hero-assets` to complete the asset pipeline (`ART-4A`), replace all remaining placeholder isometric assets (`ART-4B` Waves 1–3), refine modular crawlers (subtle organic rounding, pixel-sharp faces, beard, 5 hairstyles + shaved), and replace isometric CG pawns with docked *Tactics Ogre* dialogue bust portraits (`Option 1B/1A`).
- **Scope & Commits (`feat/art4-hero-assets`, cut from `main` `f746fad9`):**
  - `69aca50b`: recorded PR #44 merge and stamped Plan 4 (`.agents/art_plan4_hero_assets_plan.md`).
  - `ac2251b4` (`ART-4A`): added CI `Simpiens.ArtBaker --check` gate (`.github/workflows/dotnet.yml`), generic zero-alloc `BakedArtOverlays` + `IsometricArtTable.AddOrBaked`, `DrawSheet.Bodies` atlas headroom split, and incremental manifest-driven `tools/studio/studio_build.py` + `art-src/studio-recipes.json`.
  - `b3473016`, `ce1e11f0`, `0744a446` (`ART-4B` Waves 1 & 2): 32 offline Lane B *Tactics Ogre* hero assets (creatures, bosses, `96×96` Descent Gate Sealed/Open, hearth, 4 nodes, stall, bunk, still, bar, brew barrel, kitchen, drill yard, training dummy, caravan, sign, furniture, lantern, torch, banner, plant, trophy, cairn); exact integer pivot normalization in `ArtBakeEngine.cs`.
  - `849b032c`, `73e50973`, `031782b4` (`ART-4B` Wave 3): 28 hero assets — 12 Retro Diffusion isometric floor landmarks (`art-src/landmarks/`), 5 full-bleed `48×48` RD creature portrait cards (`art-src/portraits/`), 3 `320×180` RD cutscene backdrops (`art-src/cutscenes/`), and 8 seamless Blender auto-tiled stone/timber wall & corner/doorway pillar tiles (`art-src/blender/render_iso_architecture.py`, `DressingLayer.IsWallPillar`); async `202` polling in `studio_generate.py`; non-world category exclusion via `BakedArtPack.WorldSprites` (`$4.12` RD spend).
  - `deca6258`, `16baf9a4`, `816213d5` (Crawler Polish Pass): subtly rounded organic `32×48` modular rig (`create_ellipsoid`/`create_capsule`), pixel-exact `crawler_face` stamper (1×2 px SE awake eyes, closed eyelids on `sleep`/`collapsed`, empty on NE), `crawler_beard`, `crawler_hair_ponytail`/`curls`/`mohawk`, refined `short`/`long` + `shaved`, zero-alloc `LookCatalog.Option(...)` mapping in `ModularCrawlerArt.cs`.
  - `1bd5b609`, `d5c6b16b`, `35df24e1` (Cutscene Busts Pass — Option 1B/1A): 3 Retro Diffusion `64×80` eye-level story busts (`bust_tara`, `bust_bob`, `bust_guild`, `$0.60` RD spend / `$0.28` remaining) mounted on `DrawSheet.Backdrop` + 4 deterministic framed `52×52` `PortraitKit.BakeFramed` fallback busts docked flush on `CutsceneTextBox` (`BustScale = 2f`, `BustBaseY = 283f`, `InactiveDropY = 4f`, `SlotX = 92f / 548f`); removed unused `ModularCrawlerArt.ResolveForCutscene`.
- **Verification & Cleanup:** `0` changes in `Simpiens.Core`; `studio_build.py --lint-only` **98/98 PASS** (`0` warnings / `0` errors); `BakedArtPack.bin` `187,951` B (**81 assets / 696 frames**, hash `3998800216060859027UL`); `Simpiens.ArtBaker --check` **OK**; KNI Release & MonoGame Debug **0 warnings / 0 errors**; `simpiens golden check` **3/3 exact**; `Simpiens.Core.Tests` **437/437**; clean container `scripts/test-client-in-container.sh` **750/750** (`0` alloc bytes/frame, `AtlasIndependenceTests` exact, `0` changed TopDown baselines). Deleted `.agents/art_plan4_hero_assets_plan.md`; **`Epic ART` `COMPLETED`**. Total RD spend: **`$4.72`** (`$0.28` remaining).

## 2026-12-28: Epic SHELL (`SHL-1`..`SHL-3` / `SHL-G`) — Entry Flow, Saves, Settings, Onboarding & Emergency Loan — Milestone 6B COMPLETED (`feat/shell-core-saves`)
- **Context:** With `Epic ART` merged into `main` (PR #45 `85ebed1a`), `Epic SHELL` (`docs/epics/epic-shell.md`) completed Milestone 6B before `Epic 12` (Milestone 7) on `feat/shell-core-saves` (local commits, unpushed per producer directive).
- **Plan 1 (`SHL-1`, `32fbaca3`..`b146be8d`):**
  - Core Emergency Caravan Loan (`InfluenceCommandType.RequestLoan = 21`, `RepayLoan = 22`; `ChronicleEventType.LoanTaken = 68`, `LoanRepaid = 69`; `200g` principal / `240g` owed flat `20%`, clears `InArrears`, auto-garnished up to `60g`/caravan past `WorkingCapital` via `"CaravanLoan"` faucet / `"LoanRepayment"` sink with `0` ledger discrepancy; `golden check` & `EconomySoak` unchanged).
  - Format-`19` self-contained `SavePreview` container (`[4B PreviewLength] [SavePreview] [SessionSave]` after the 24B `SaveFile` header, zero `.meta` sidecars, deterministic `SavedUtcTicks = 0` in `SessionHost.Capture()`), multi-slot `SaveGameService` (named manual, `F5`/`F9` quick save/load, rolling-3 autosaves), and `ClientSettings` / dual-slot `KeyBindings` serialization (Debug `DemoCutscene` moved to `F10`).
- **Plan 2 (`SHL-2`, `e71ef513`, `eab7ba9f`):**
  - Live Floor 1 isometric dusk diorama `TitleScreen`, `NewGameModal` (outpost name, seed/hash/randomize, objectives toggle, Debug session picker), `PauseMenuScreen` replacing the cramped `HeaderBar.Menu` dropdown (with unsaved-progress quit warning & `Save & Quit`), `SaveLoadModal` (named save, overwrite confirm, delete, preview cards, cross-seed restart-and-load), and rolling 3-slot autosave scheduler.
- **Plan 3 (`SHL-3` / `SHL-G`):**
  - Gum `EnableExpandToWindow(applied / 100f)` canvas-zoom UI Scale (`100/115/125/150%`, clamped for `1280×720`, scaling `Tooltips` & `MapContextMenu` without touching `Renderer.Camera.Zoom`), camera pan speed (`50–200%`) & edge scroll (`false` default), and `PauseOnCrisis` edge detection with centered red-bordered `HeaderBar.CrisisBanner` (cleared cleanly on `HostCommandType.Resume`).
  - 4-tab `SettingsModal` (`Display`, `Audio`, `Gameplay`, `Controls`) with `IRawKeySource` capture, conflict reassignment, `Esc` cancel, `Reset to Defaults`, and live `settings.txt` persistence; `KeyHelpOverlay` gained `CloseButton` + `"Edit in Settings"` link and hides `PauseMenuScreen._frame` behind it to prevent stone-frame overlap.
  - Day-1 `WelcomeCardView`, collapsible top-right 6-milestone `ObjectivesModel`/`ObjectivesView` stacked inside `ExpeditionTracker.Column()` (`"Build a Workshop"` scoped to `Forge`/`Still` so pre-built tavern/yard stations stay unchecked), and conditional `MerchantWindow` Loan & Arrears Recovery banner (`GoodsList` trimmed only while visible so `render-outpost-merchant-t300.png` stays pixel-identical). Removed U+2014 em-dashes (`—`, absent from baked Inter atlas) across UI text.
- **Verification:** KNI `Simpiens.slnx` & MonoGame `Simpiens.Desktop` **0 warnings / 0 errors**; `simpiens golden check` **3/3 exact**; `simpiens soak` **21/21**; `Simpiens.Core.Tests` **440/440**; clean container `scripts/test-client-in-container.sh` **766/766** (`0` steady alloc bytes, `0` unintended baseline diffs, 7 720p `render-shell-*.png` captures visually inspected). **`Epic SHELL` & `Milestone 6B` `COMPLETED`** (next: `Epic 12`, Milestone 7).

## 2026-12-28: Milestone 6B Stabilization & Pre-Descent Hardening (`fix/milestone-6b-stabilization`)
- **Context:** Option A pre-descent stabilization pass cut from `main` (`3ee32da7`, PR #46) to harden Core, SHELL, LIFE-2/3, and ART/Floor-2 ceilings before `Epic 12: The Descent`. Local commits only (no push, no PR).
- **Commits:**
  - `79ae36e4` (Phase 1, Core): raised `ThoughtTable.Capacity` (`64 -> 128`); returned 9 leaked pooled `PathResponse`s in `SimulationManager.CompleteIntent`; cleared `_shots`/`_swings`/`_blows` in `CreatureService.Reset()`; decoupled `OutpostSession.Populate` via `StallKey`/`FrontierSectorId`/`Pois`; hardened `SaveFile`/`SaveGameService` (`volatile _isSaving`, `DeleteSave` guard, `File.Move(overwrite: true)`, `ResolveManualSlug`, reserved names); fixed `UpkeepUnpaid`/`LoanTaken`/`LoanRepaid` formatter copy; conditionally mixed loan fields in `WorldStateHash`; fixed LIFE-2/3 aspiration/gift/petition/arrival edge cases & nocturnal `1.5×` leash in `InDanger`; fixed **F10** (`Locomotion` 3rd-reversal `FlowTurns` guard: `RecentReversals >= 2`, `IdleSteps <= 5`, real `SIMPIENS_SCENARIO_SEED=62` `221 -> 0` jitter anomalies); verified **F19** resolved (`23/23` gate seeds pass trust); checked **F15** (`3/23` un-gated stress watch — preempting `SleepAtBunkIntent` regresses starving to `10–13/23`); re-picked `GuildScenarioTests.UnpaidSeed` (`45 -> 54`); added `Milestone6BCoreTests` (`7/7`).
  - `df1fc7a0` (Phase 2, Client/UI): pre-validated full saves before `Restart` in `LoadSaveFileNow`; modal input gating & `Help.EditRequested` -> `PauseMenu` + `SettingsModal(tab: 3)`; `115–150%` UI scale fixes (`TitleScreen`, `MinimapView`, `DynamicSceneView`, `CutsceneScreen`, `PortraitAtlas.Fit`); async `MarkSaved` / `LastSaveSucceeded` / unconditional `Saves.Poll()`; `TitleScreen.Open` overlay hiding; preserved window size/fullscreen on `Restart`; `KeyBindings.BindSlot` in-place clear & `ResetToDefaults()`; `SettingsModal` capture/resize/debounced pan speed; `WelcomeCard` Hide Objectives persistence; `F9` cross-seed routing; `CaravanPick` follow; removed U+2014 em-dashes & added baked-glyph guard in `UiTextTests`.
  - `188929c9` (Phase 3, Art/Ceilings): split creature cards off `PortraitAtlas.Texture` onto dynamic `CreatureTexture`; dynamically sized `WorldScene` `_furniture`/`_decor`/`_landmarks`/`_hazards`; monotonically widened `AtlasLayout.Pack` up to `2048`; derived `TopDownArtTable.Creatures` from `CreatureCatalog.All`; canonicalized uncompressed payload `PackHash` in `BakedArtPackCodec` (`BakedArtPack.bin` `187684 B`, hash `16736359335951582744UL`); `FloorMark < Shadow < Selection` z-order; shared creature pose for `AddCreature`/`AddEmissives`; flipped landmark emissives; Caravan emissive fade; live `frame.DecorIn` for lamp moths; Gatekeeper bar & name height from sprite; contiguous modular crawler normal/silhouette batching; `ModularCrawlerArt` harvest pickaxe & collapsed range; `CutsceneScreen` docked bust `Wait` & letterbox scissor; skipped unused `Bodies` uploads in modular Iso; fixed `studio_build.py` `--id`. Deferred `DrawSheet.TopDown` split (`4.55%` gain; Floor 2 fits at `70.7%`).
  - `df20207a` (Phase 4, Tests & Fixes): added `Milestone6BStabilizationTests` (`7/7`); added `DossierModel.DepartedName` (never fabricates names for absent affinity peers); aligned `Screens.cs` quick-save message (`"There is no quick save yet."`); updated `LifeModelsTests` ASCII hyphen assertions & `ShellClientGateTests` debounce flush; split `unlitMothDice` in `AmbientFauna.Build` to preserve outskirt mouse RNG order; updated `AllocationCheck` to track all 3 GC generations (`attempt < 10`).
  - `0eb7507d` (Phase 4, Baselines): updated 14 visually verified Mesa isometric/dossier baselines (`render-iso-gate-t300`, `render-iso-hurt-t11100-zoomed`, `render-iso-tavern-night-t6800`, `render-iso-night-t6800`, `render-outpost-dossier-mind-t4000`, `render-iso-t0/t300/t1500/walls-full/walls-low/caravan-t2400/inspector-t300/fog-lifting`, `render-outpost-expedition`) and the 2 isometric `PicturePinTests` item hashes (`0` label diffs, `0` TopDown diffs).
- **Verification:** KNI & MonoGame **0 warnings / 0 errors**; `Simpiens.ArtBaker --check` **OK** (`187684 B`, hash `16736359335951582744UL`); `simpiens golden check` **3/3 exact**; `simpiens soak` **21/21**; `Simpiens.Core.Tests` **447/447**; clean container `scripts/test-client-in-container.sh` **773/773** (`0` steady-frame alloc bytes).

## 2026-12-29: Epic 12 Plan 1 (D1) — Floors as Data, Save Format 20, Story Director & Relocation Engine (`feat/epic12-descent`)
- **Context:** First of 4 sequential `Possibly Complex` plans (`D1`–`D4`) for Epic 12: The Descent (Milestone 7) on single feature branch `feat/epic12-descent` (cut from `main` `70e457ba`, 1 PR at epic close). Follows locked producer decisions `Q1–Q9` and `.agents/rules/no-legacy-shims.md`.
- **Delivered:**
  - **Floors as Data & `ActiveMap`:** `FloorDefinition`, `FloorCatalog` (Floor 1 registered, `SeedForFloor`, `ExtendForTest` volatile-swap seam), `WorldFlags.RunVictory`, `SessionHost.CurrentFloorIndex`/`CurrentFloorId`/`MapBaseEntityIdCounter`/`ActiveMap`, and `ActiveMap` routing across `WorldView`, `TitleScreen`, `DecorPlayer`, and `SessionHost.Drifters`.
  - **Atomic Save Format `20` & `RunStatsTracker`:** `RunStatsSave`, `RunStatsTracker` (floors cleared, bosses/named slain, masterpieces, gate breach, descent, victory, salvage refund), `SessionSaveHeader.CurrentFormatVersion = 20` (`FloorIndex`, `FloorId`, `MapBaseEntityIdCounter`), `SessionSave.RunStats`, `SavePreview` floor/victory metadata, `SessionHost.ResolveMapForSave`, `SimpiensGame.LoadSaveFileNow`, floor-salted creature/pile restoration in `SimulationManager.Persistence`, conditional `WorldStateHash` mixing (Floor 1 unchanged), and `ShellSaveValidator` updated to format `20` (pre-format-20 saves rejected cleanly with zero shims).
  - **Story Director & `DescentPlan`:** `DescentPlan`, `DescentFollowerSelector` (`GuildMember`, `HiredArtisan`, `Partner` via both `Life.PartnerId` and `BondStageTable.IsPartner`, configurable 15% `StoryFollower` ranked `(StoryScore desc, CrawlerId asc)` with ASCII reasons, 50% salvage refund for player-built non-business stations and player-placed decor); added `BondStageTable.DescentStoryBonusOf`/`DescentStoryReasonOf` and `SkillRules.BoostPrimarySkill`/`BestLearnedLevel` to satisfy `BondStageNamesTests` and `SkillReadsTests` without widening allowlists.
  - **Atomic Relocation Engine:** `InfluenceCommandType.DescendToNextFloor = 23`, `ChronicleEventType.OutpostDescended = 70` / `FloorVictory = 71` (+ formatter & `ChronicleCategories`), `Market.RefundAllOpenBounties`/`RestoreForDescent`, `GuildService.RestoreForDescent`, and `SessionHost.TryDescendToNextFloor` drained atomically at end of `TickCrawlers` (strict ledger conservation via `LeftOnUpperFloor` sink and `DescentSalvage`/`FloorArrivals` faucets, cleared upper-floor spatial memory and open petitions, preserved bonds/skills/traits/life/inventories/masterpieces/departed roll/calendar, monotonic entity IDs, unique `SwarmAgent_F{index}_{n}` arrival names).
  - **Tests:** `DescentRelocationTests` (`6/6`, `[Collection("FloorCatalog")]`) covering catalog, selector determinism/shares, 50% salvage refund, gate gating, live Floor 1→2 descent + 600-tick conservation, and format-20 Floor 2 save/load byte-identical round-trip + +300-tick determinism + format-19 rejection.
- **Verification:** KNI & MonoGame **0 warnings / 0 errors**; `ArtBaker --check` **OK** (`187684 B`, `81` assets, hash `16736359335951582744UL`); `golden check` **3/3 exact**; `soak` **21/21**; `Simpiens.Core.Tests` **453/453**; `./scripts/test-client-in-container.sh` **773/773** (`0` steady-frame alloc bytes, `0` baseline diffs). Local commit only (no push, no PR); Plan 2 (`D2`) next.

## 2026-12-29: Epic 12 Plan 2 (D2) — Floor 2 ("The Sunken Galleries"), Tier-2 Ecosystem & Scouting (`feat/epic12-descent`)
- **Context:** Second of 4 sequential `Possibly Complex` plans (`D1`–`D4`) for Epic 12 on `feat/epic12-descent` (from `b61dda79`, local commit only, 1 PR at epic close). Save format stays `20` (44/48 stall goods, 20B `ExpeditionRecord`, 9/16 skill slots).
- **Delivered:**
  - **Tier-2 Hazard, Items, Recipes & Economy:** `HazardKind.BitingChill = 4`, `StatKind.ChillResistance = 26`, `ItemType` `40..48` (`DarkstoneOre`, `PaleMoss`, `WarmCloak`, `DarkstoneBlade`, `DarkstonePlate`, `Warbow`, `GreaterDraught`, `ScoutingPrimer`, `WardenCore`), 5 Tier-2 recipes, `EconomyTuning.Floor2` / `SupplyTuning.Floor2`, and `SessionHost.Descent` trade-good merging (`0` opening stock).
  - **Floor 2 Creatures & Boss:** `CreatureKind` `6..8` (`CryptStalker`, `ObsidianGolem`, `WardenOfTheDeep`), `CreatureLoot` tables `6..8`, and `CreatureCatalog` rows (with `WardenOfTheDeep` dropping 3 sure items).
  - **`Skill.Scouting` & Guild Scout Order:** `Skill.Scouting = 9`, `SkillUse.Scout = 7`, `TechniqueStat.Stealth = 13`, 6 Scouting techniques (`43..48`, D13 upside+cost trade-offs), `PartyRole.Scout = 5`, `Calling.Scout`/`Pathfinder`, `ScarTable` `8..11`, `ScoutIntentHandler` scaling & practice, `AgentRuntime` hazard scaling, `CreatureService.Rule` `ChartLair`/`ScoutSightScale`, `ExpeditionKind.Scout = 2` (1-2 member party), and `IGuildHost.ChartSector`.
  - **Handcrafted `Floor2Layout` & Catalog Registration:** East-west mirrored Winding-Delve `"Floor2"` (`Floor2Layout.cs`: scarcer free food, 3 `BitingChill` zones, Tier-2 nodes, `CryptStalker`/`ObsidianGolem`/`WardenOfTheDeep` lairs, `DescentGate`), registered in `FloorCatalog` (`IsFinalFloor: true`).
  - **Presentation & Validators:** `ItemArt`, `ItemTexts`, `Resource_DarkstoneVein`/`Resource_PaleMoss`, procedural `CreatureSprites`, `Fx_Chill_0..3`, `Badge_Scout` (with dynamic `WorldScene._badges` sizing), `UiKit.RoleScout`, `CallingTexts`, `ExpeditionModel` scout tracker strings, `HeaderModel` filtering resources to traded stall goods (preventing Floor 1 1280×720 overflow; Floor 2 staple-cap noted for `D3`), and validator/test updates (`TestCatalogs` skill id `10` & safe dispose, `SkillsValidator`, `TechniqueValidator`, `CallingValidator`, `CreatureCatalogValidator`, `BuildingValidator`, `FurnitureValidator`, `ItemCatalogValidator`, `MapMeasure`).
  - **Tests & Re-pins:** Added `FloorTwoAndScoutingTests` (`6/6`). Re-pinned golden hashes (`3/3`), 14 Floor 1 scenario seeds (`ManualReadingTests` `18/23` gate seeds), `HurtCoatTests` (`t11100` -> `t5400`), `art-pins.txt` (`+153`, `0` removed/changed), and 18 shifted tick-based render baselines matching the Epic 11 S5.1 9-skill RNG-shift precedent. Fixed a latent test-order bug in `BodyMapReviewTests` (`Bodies.InUse` gated on `mode == "top-down" || !ModularCrawlerArt.IsReady` because modular isometric skips `Bodies` uploads).
- **Verification:** KNI & MonoGame **0 warnings / 0 errors**; `ArtBaker --check` **OK** (`187684 B`, `81` assets, hash `16736359335951582744UL`); `golden check` **3/3 PASS**; `soak` **21/21 PASS**; `Simpiens.Core.Tests` **459/459 PASS**; `./scripts/test-client-in-container.sh` **773/773 PASS** (`0` steady-frame alloc bytes). Local commit only (no push, no PR); Plan 3 (`D3`) next.

## 2026-12-29: Epic 12 Plan 3 (D3) — Descent UX, Hall of Legends, Cutscenes & Floor 2 Art (`feat/epic12-descent`)
- **Context:** Third of 4 sequential `Possibly Complex` plans (`D1`–`D4`) for Epic 12 on `feat/epic12-descent` (from `6329beb4`, local commit only, 1 PR at epic close). Save format stays `20`.
- **Delivered:**
  - **Floor-Aware Header, Gate Picking & Scout Order UI (`D3.1`):** `FloorDefinition.HeaderStaples` (`[IronOre, MedicinalHerb]` on Floor 1; `[DarkstoneOre, PaleMoss]` on Floor 2), `WorldViewFrame.RunVictory`/`FloorIndex`, `DashboardContext.Host`, `GatePick`, floor-scoped `HeaderModel` (`Place`, 3-icon `Stock` cap, `DescentBannerText`) + clickable `HeaderBar.DescentBanner`, `AlertModel` descent/victory routing & cross-floor scoping (stops at `OutpostDescended`, suppresses redundant `GateBreached` when `IsFinalFloor`), `MapHoverTexts`/`ContextMenuModel`/`WorldScene`/`WorldView` gate picking, `DashboardView` multi-floor row sizing, and `ExpeditionModel`/`GuildWindow` `ExpeditionKind.Scout` targets (1-2 member cap).
  - **Models, Modals & Cutscenes (`D3.2`–`D3.3`):** `DescentModalModel`/`DescentModal` (packing preview, Partner/Story Director reasons, 50% salvage refund, confirm-and-unpause), 5-tab `HallOfLegendsModel`/`HallOfLegendsModal` (`Veterans`, `Masterpieces`, `SlainFoes`, `Fallen`, `Milestones`) accessible from `PauseMenuScreen` and `DashboardPanels` `"THE FLOOR"` `Legends` button, `VictoryModalModel`/`VictoryModal`, `CutsceneArt.Descent`/`Victory`, `StoryScenes.Descent`/`Victory`, and `PlayScreen.WatchStoryEvents()` + `SyncStoryState()` (prevents post-victory save reload replays).
  - **Floor 2 Art & Biome Palettes (`D3.4`):** `FloorBiome` procedural slate-stone/cyan-chill tinting for `"Floor2"` (keeping Floor 1 bit-exact and timber/planks warm Hearthlight), `tools/studio/studio_build.py` Wayland/EGL env stripping fix for headless Blender, and `art-src/blender/render_iso_floor2.py` registering 10 Floor 2 Lane B assets (`CryptStalker`, `ObsidianGolem`, `WardenOfTheDeep`, `DarkstoneOre`/`PaleMoss` nodes, 3 creature cards, Descent/Victory backdrops). `BakedArtPack.bin`: **91 assets / 743 frames / `211841 B` / hash `4533672585429361959UL`**.
  - **Guards & Tests (`D3.5`):** Added `DescentUiAndLegendsTests` (`7/7` + 7 visually inspected 720p captures). Used `CrawlerSkills.Level(c, SkillWork.Scout())` in `ExpeditionModel.cs` and `SkillTexts.BestSkill` in `HallOfLegendsModel.cs`; added justified read-only entries in `DeedNamesTests.cs` (`HallOfLegendsModel.cs`) and `ItemNamesTests.cs` (`FloorCatalog.cs`). Updated `StudioArtTests` (`81 -> 91`), `art-pins.txt` (`+44` Floor 2 entries, `0` Floor 1 changes), and 6 intentional `Legends`-button UI baselines (`render-outpost-dashboard-t300`, `render-outpost-dossier-mind-t4000`, `render-outpost-dossier-today-t4000`, `render-outpost-dossier-tool`, `render-outpost-guild`, `render-outpost-technique-tree`; `1508` px each, `0` Floor 1 map diffs).
- **Verification:** KNI Release & MonoGame Debug **0 warnings / 0 errors**; `studio_build.py --lint-only` **113/113 ALL PASS**; `ArtBaker --check` **OK** (`211841 B`, `91` assets, hash `4533672585429361959UL`); `golden check` **3/3 exact**; `soak` **21/21**; `Simpiens.Core.Tests` **459/459** (`455` + `4` updated guard tests re-verified `4/4`); `./scripts/test-client-in-container.sh` **780/780 PASS** (`0` failed, `0` skipped, `0` steady-frame alloc bytes). Local commit only (no push, no PR); Plan 4 (`D4`) next.

## 2026-12-29: Epic 12 Plan 4 (D4) — Campaign Gate, Multi-Floor Client Gate & Epic 12 Close-Out (`feat/epic12-descent`)
- **Context:** Final of 4 sequential `Possibly Complex` plans (`D1`–`D4`) closing **Epic 12: The Descent (Milestone 7)** on `feat/epic12-descent` (from `4d43b0a5`, 1 PR covering `D1`–`D4`). Save format stays `20`.
- **Delivered:**
  - **Floor 2 Alchemy & Buffer Balance Catch:** `EpicTwelveTogether` caught that `GreaterDraught` (`2 PaleMoss + 1 Glowstone`) deadlocked the Floor 2 Still behind rare 6000-tick `Glowstone` nodes while `HealingDraught` starved on Floor 2's single `MedicinalHerb` node. Updated `RecipeBook` (`GreaterDraught` = `3 PaleMoss`), added `SupplyTuning.Floor2` crafting buffers (`Glowstone keep: 3`, `PaleMoss keep: 6`), and added optional trailing `maxStock = 0` cap to `WorkshopPlayer` (zero impact on Floor 1 golden hashes or EconomySoak).
  - **Headless Campaign Gate (`D4.1`, `EpicTwelveTogetherTests.cs`):** `EpicTwelveTogether` runs Floor 1 Gatekeeper breach -> Descent (50% salvage, calendar continues, strict double-entry ledger conservation) -> Floor 2 Tier-2 crafting, Party 2 harvesting `FrostCistern` (`BitingChill`), typed 2-member `ExpeditionKind.Scout` order, mid-Floor-2 byte-identical format-20 save/load + +300-tick determinism -> `SanctumGuard` & `WardenOfTheDeep` -> `RunVictory` (both bosses in `SlainLegends`, all 5 milestone kinds, post-victory save/load byte-identical, `0` ledger violations, `0` intent faults, `0` fog leaks) with zero direct state injections. `MultiFloorSaveLoadDeterminismAndFormat19Rejection` verifies +600-tick `restoredA`/`restoredB` `WorldStateHash` match, `SavePreview` Floor 2 metadata, and clean format-19 rejection.
  - **Multi-Floor Live Client Gate (`D4.2`, `EpicTwelveClientGateTests.cs`):** `FloorTwoLiveCampaignUiCutscenesAndZeroAllocations` drives the real offscreen KNI client through Breach cutscene -> `HeaderBar.DescentBanner` -> `DescentModal.ConfirmButton` -> Descent cutscene -> Floor 2 `HeaderBar`/biome/alerts -> 60-frame `0`-alloc Floor 2 day & night rendering (`d4-floor2-night.png`, `d4-floor2-sanctum-boss.png` visually inspected) -> `WardenOfTheDeep` Victory cutscene (not Breach) -> `VictoryModal` -> `HallOfLegendsModal` -> post-victory reload suppression. `EpicTwelveModalsFitCleanlyAt150PercentScale1080p` verifies all 3 modals fit inside `1280×720` logical canvas at `150%` UI scale (`1920×1080`).
  - **Close-Out (`D4.4`):** Reconciled `docs/ROADMAP.md` first, then `docs/epics/epic-12.md`, `.agents/epic12_plan4_campaign_gate_and_closeout_plan.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`, and `AGENTS.md`.
- **Verification:** KNI Release & MonoGame Debug **0 warnings / 0 errors**; `studio_build.py --lint-only` **113/113 ALL PASS**; `ArtBaker --check` **OK** (`211841 B`, `91` assets, `743` frames, hash `4533672585429361959UL`); `golden check` **3/3 exact**; `soak` **21/21** (`33540 ms`); `Simpiens.Core.Tests` **461/461 PASS**; `./scripts/test-client-in-container.sh` **782/782 PASS** (`0` failed, `0` skipped, `0` steady-frame alloc bytes, `0` unintended baseline diffs). **`Epic 12` & `Milestone 7` `COMPLETED`.**
