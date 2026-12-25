# Implementation Plan: Epic LIFE-3 Plan 2 — Creature Cycles, Ambient Fauna, Caravan Merchant & Drifter Archetypes (`L8`)

- **Epic:** [`docs/epics/epic-life-3.md`](../docs/epics/epic-life-3.md) (Plan 2 of 3; follows PR #39 `L7` merged at `bed33534`).
- **Branch:** `feat/life3-living-world` (cut from `main` at `bed33534`).
- **Producer Direction (2026-12-24, A1–A4):**
  - **A1 (Dragon's Dogma-style creature cycles):** Day/night strongly governs which creatures are tucked in vs out and prowling. Off-cycle creatures rest longer, hug home, and have reduced sight (`0.55×`, still retaliating if bumped/attacked); active nocturnal hunters (`CaveSpinner`, `Matriarch`, and named nocturnal leaders) expand sight (`1.35×`) and hunting leash (`1.5×`, strictly outside safe hub sectors) and actively prowl toward crawlers caught out after dark.
  - **A2 (Caravan Merchant Inspector card):** Clickable read-only Inspector card while the caravan is on the map/trading showing seeded merchant name, generated portrait, banter, brought goods, and desired exports (`0` saved bytes, `0` new commands).
  - **A3 (4 distinct drifter archetypes + badges):** `Traveller`, `ProspectingMiner`, `WanderingBard` (evening tavern sets granting `Thought.HeardABard = 62`, `+4 / 12h`), and `RelicPeddler` (personal-good shopping + free uncharted-sector tip), stored at `CrawlerLife` byte `400` (`SpareBytes` `112 -> 111`) with purses kept inside `EconomySoak` bands.
  - **A4 (Restrained 3-species `AmbientFauna`):** Presentation-only deterministic layer alongside `AmbientLife`: night garden fireflies, night moths orbiting lit Tavern/Bunkhouse lamps, and tiny darting mice along rocky outskirt walls (fog-gated, `0` collisions, `0` steady-frame allocations).
- **Complexity:** **Possibly Complex** (4 self-contained extensions following existing table/presentation/rule precedents; zero save-format bump, zero new `StateFact` bits, zero new typed commands).
- **Hard Invariants:**
  - `SessionSaveHeader.CurrentFormatVersion` stays **`18`**; `CrawlerLife.Size` stays **`512`** (`_drifterArchetype` at byte `400` = `1`B, `SpareBytes` `112 -> 111`); `sizeof(AffinityRecord)` stays **`12`**.
  - `StateFact` stays **`52 / 64`** (zero new planner facts).
  - `ThoughtTable.Capacity` stays **`64`** (`Thought.HeardABard = 62` used; `63` remains open).
  - `SimRandomSalt.DrifterArchetype = 31`, `SimRandomSalt.Caravan = 32`.
  - Safe hub protection: nocturnal hunters never prowl or chase into safe hub sectors (`Outpost Square`, `Road Gate`, `Garden`, `Workshop Row`, `Guildhall`).
  - `FrameAllocationTests` = **`0` bytes**; `ViewsWriteNothingTests` passes; `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` build with **`0` warnings**.

---

## Phase 0 (`L8.0`): Tables, `CrawlerLife` Byte `400`, Salts & Validators (Behaviour-Neutral)
**Complexity:** Basic

1. **`ActivityCycle` enum, `DrifterArchetypeTable` & `CaravanPersona` foundation [Basic]**
   - Add `ActivityCycle` (`Any = 0`, `Diurnal = 1`, `Nocturnal = 2`) and `bool NightHunter` init properties to `CreatureDefinition` (`CreatureCatalog.cs` rows: `BurrowRat` `Nocturnal`, `StoneBeetle` `Diurnal`, `CaveSpinner` `Nocturnal` + `NightHunter = true`, `Matriarch` `Any` + `NightHunter = true`, `Gatekeeper` `Any`). Add pure time-of-day multiplier helpers (`CreatureCycleRules.cs`: `IsOffCycle(cycle, hour)`, `SightFactor`, `RestFactor`, `RoamShare`, `LeashFactor`).
   - Create `dotnet/Simpiens.Core/Simulation/Life/DrifterArchetypeTable.cs` (`Traveller = 0`, `ProspectingMiner = 1`, `WanderingBard = 2`, `RelicPeddler = 3`), guarded by `DrifterArchetypeNamesTests` and `DrifterArchetypeValidator`.
   - Create `dotnet/Simpiens.Core/Simulation/Economy/CaravanPersona.cs`: pure deterministic seeded merchant identity (name, `CrawlerLook`, banter pool, brought goods & export summary from `SupplyTuning`) on `SimRandomSalt.Caravan = 32`.
   - Add `SimRandomSalt.DrifterArchetype = 31` and `SimRandomSalt.Caravan = 32` in `SimRandom.cs`.

2. **`CrawlerLife` byte `400` (`_drifterArchetype`) & `Thought.HeardABard = 62` [Basic]**
   - Claim byte `400` in `CrawlerLife.cs` as `byte _drifterArchetype` (`SpareBytes` `112 -> 111`, `Size == 512`, save format `18` unchanged), plus `AgentState` read/set wrappers.
   - Update `SpareBytes` pins in `EconomySerializationValidator`, `RoutineValidator`, `WearinessValidator`, `FunValidator`, `BondsValidator`, `AspirationsValidator` (add round-trip assertion for `_drifterArchetype`).
   - Add `Thought.HeardABard = 62` (`"Heard a bard"`, `+4` / `12h`, `ThoughtKind.Event`, 1 stack) in `ThoughtTable.cs`, updating `ThoughtsValidator` (`61 -> 62`) and `ThoughtNamesTests`.
   - **Check:** `dotnet build dotnet/Simpiens.slnx` (`0` warnings), `ValidatorTests` + `*NamesTests`, `golden check` `3/3` exact (behaviour-neutral Phase 0).

---

## Phase 1 (`L8.1`): Dragon's Dogma-Style Creature Day/Night Cycles & Night Hunting
**Complexity:** Possibly Complex

3. **Cycle-aware rest, roam, sight & active night hunting in `CreatureService.Rule.cs` [Possibly Complex: creature AI + gate-seed calibration]**
   - Compute `int hour = DayClock.HourOf(tick)` once per `Rule(...)` pass.
   - Apply `CreatureCycleRules` to `Notice(...)`, `Rest(...)`, `TryRoamPoint(...)`, and `IsQuarry(...)`:
     - **Off-cycle (tucked in):** `RestSeconds * 3f` (`60s`), `RoamShare = 0.15f` hugging `Home`, `Sight * 0.55f` (never blind; still provokes & retaliates when struck!).
     - **Active nocturnal (`20:00–05:59`):** `RestSeconds * 0.5f` (`10s`), `RoamShare = 0.85f`, `Sight * 1.35f`, `Leash * 1.5f` strictly outside safe hub sectors (never pursuing or prowling into `Outpost Square`, `Road Gate`, `Garden`, `Workshop Row`, `Guildhall`).
     - **Smarter night hunters (`kind.NightHunter || (c.IsNamed && kind.Cycle == ActivityCycle.Nocturnal)` during night):** when finishing rest at night, scan for the nearest living crawler inside `effectiveLeash` outside safe hub sectors and steer `Roam` toward a prowl intercept point near them (zero allocations; deterministic id tie-break).
   - Add `CreatureState` read-only helper / `EntityView` flag or pure clock-derived presentation state so `InspectorModel` displays `DORMANT` (`"Tucked in · resting"`) when off-cycle resting and `PROWLING` when night-hunting, and `WorldScene` calms idle bob on tucked-in creatures.
   - Add `CreatureCycleTests` (`Simpiens.Core.Tests`): unit tests for day/night sight/rest/leash math, safe-hub boundary guard, provocation while tucked in, and live DoD `CreaturesKeepTheirHours` on Floor 1 verifying nocturnal creatures rest/narrow sight by day and actively prowl/hunt at night while diurnal `StoneBeetle` does the reverse, with byte-identical format-`18` save/load.

---

## Phase 2 (`L8.2`): Drifter Archetypes & Bard Tavern Performances
**Complexity:** Possibly Complex

4. **Archetype draw & distinct visit behaviours in `SessionHost.Drifters.cs` & `SimulationManager` [Possibly Complex: drifter economy + social hooks]**
   - Draw `DrifterArchetype` deterministically in `AdmitDrifter(...)` on `SimRandomSalt.DrifterArchetype = 31`, storing into `CrawlerLife.DrifterArchetype` and keeping purses strictly inside `DrifterTuning.Default` (`20–26g`) so `EconomySoak` bands hold.
   - Wire distinct archetype behaviours without adding new `StateFact` bits:
     - **`WanderingBard`:** stronger leisure pull toward Tavern Hall in evening hours (`18:00–02:00`); periodic main-thread performance pulse while recreating at Tavern Hall stamps `Thought.HeardABard` (`+4 / 12h`) on nearby awake crawlers (rate-limited, zero allocs) and logs a lightweight performance chronicle beat.
     - **`ProspectingMiner`:** spawns with Mining level `2–4` and work bias so they harvest charted ore and sell at the stall.
     - **`RelicPeddler`:** spawns with curiosity + modest spare purse, favours browsing/buying stocked personal goods at the stall, and shares a free uncharted-sector tip on their first warm talk with a resident.
     - **`Traveller`:** classic drifter behaviour.
   - Surface archetype badge/title cleanly in `DossierModel` & `InspectorModel` (reusing `StandingText` / `Residency` line so 720p layout never grows).
   - Add `DrifterArchetypeTests` (`Simpiens.Core.Tests`): deterministic draw distribution, format-`18` save/load round-trip, and live DoD `StrangersPassThrough` verifying a `WanderingBard` visits the Tavern Hall and lifts listeners with `Thought.HeardABard`, plus miner/peddler activity with `0` conservation violations.

---

## Phase 3 (`L8.3`–`L8.4`): Clickable Caravan Merchant Card & Presentation-Only `AmbientFauna`
**Complexity:** Possibly Complex

5. **Caravan Merchant persona, chronicle flavour & clickable read-only Inspector card [Possibly Complex: picking + read-only Inspector mode]**
   - Add `CaravanPick` synthetic pick ID in `WorldScene` (following `StationPick` / `BuildingPick` precedent; fog-gated, pickable while `Caravan.IsOnTheMap`).
   - Add `SelectionModel.SelectCaravan()` (cleared when selecting a crawler/creature/empty ground) and read-only `InspectorModel.RefreshCaravan(...)` displaying the merchant's seeded name, generated `PortraitKey`, stage badge (`TRADING` / `ARRIVING` / `LEAVING`), banter line, brought goods, and desired exports.
   - Update `TemplateNarrativeFormatter` for `SupplyCaravanArrived` to name the seeded merchant when available.
   - Add `CaravanInspectorTests` (`Simpiens.Client.Tests`): verify picking, portrait & stock/export copy, fog safety, `ViewsWriteNothingTests`, and `0` steady-frame allocs.

6. **Restrained 3-species `AmbientFauna` in `Simpiens.Presentation/Dressing/` [Possibly Complex: procedural sprites + 0-alloc render pass]**
   - Create `AmbientFaunaSprites.cs` (tiny 2–4px procedural frames added cleanly via `SpriteSheets` / `ArtCatalog`) and `AmbientFauna.cs` alongside `AmbientLife.cs`:
     - **Garden fireflies:** warm golden-green specks drifting lazily over Garden cells during dusk/night (`18:00–05:59`), emitting a soft night accent glow.
     - **Lamp moths:** tiny pale 2px moths fluttering around lit Tavern Hall and Bunkhouse lamps during night (`20:00–05:59`).
     - **Outskirt mice:** tiny 3×2px silhouettes scuttling in brief bursts along rocky outskirt wall edges (`Ore Quarry` / `Road Gate` / `Workshop Row` borders), visually distinct from `BurrowRat`, non-pickable.
   - Pure deterministic function of `(map, viewSeconds, hourOfDay)`, strictly fog-gated, `0` collisions, `0` saved bytes, **`0` steady-frame allocations**.
   - Add `AmbientFaunaTests` (`Simpiens.Client.Tests`): determinism, day/night gating (fireflies/moths absent at noon, present at night), fog gating, and `FrameAllocationTests == 0` bytes.

---

## Phase 4 (`L8.5`): Gate-Seed Calibration, Golden Re-Record & Full Verification Gate
**Complexity:** Possibly Complex

7. **Multi-seed calibration, golden hashes & full verification gate [Possibly Complex: cross-suite verification + container Mesa baselines]**
   - Run 23-gate-seed measurement (`MeasureLivingWorldOnTheGateSeeds`, `[Fact(Explicit = true)]`) verifying creature day/night cycle separation, `TheCarefulLoseFew` (`0` deaths on gate seeds), `ClearScenario`/`HuntScenario` incidence, and `WanderingBard` `HeardABard` emergence.
   - Re-pick any shifted single-seed scenario constants via `ScenarioSeed.Or(...)` (keeping all assertions intact).
   - Commit code cleanly, re-record `Baselines/golden-world-hash.txt` in its own dedicated commit (`golden check` `3/3` exact).
   - **Full verification gate:**
     - `dotnet build dotnet/Simpiens.slnx --no-restore` (`0` warnings, `0` errors)
     - `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame --no-restore` (`0` warnings, `0` errors)
     - `golden check` (`3/3` exact)
     - `EconomySoak` (`21/21` pass)
     - `Simpiens.Core.Tests` (`100%` pass, incl. `CreaturesKeepTheirHours` and `StrangersPassThrough`)
     - `PopulationScalingProbe` Release (record 12/16/24/48 ticks/s)
     - `scripts/test-client-in-container.sh`: visually inspect EVERY changed `Baselines/*.png` via `read_file` before committing `chore(render)`, then re-run cleanly without `--record` (`100%` pass, `FrameAllocationTests == 0` bytes).
   - Reconcile docs (`ROADMAP.md`, `epic-life-3.md`, `life-model.md`, `AGENTS.md`, `curentfocus.txt`, `architecture_history.md`) and delete this plan at close-out.
