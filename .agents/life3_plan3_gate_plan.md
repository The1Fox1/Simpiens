# Epic LIFE-3 — Plan 3: The Life Core Gate (`L9`)

- **Epic:** [`docs/epics/epic-life-3.md`](../docs/epics/epic-life-3.md) (`ACTIVE`, Plan 3 of 3)
- **Branch:** `feat/life3-gate` (cut from `main` after PR #40 merged Plan 2 `L8`)
- **Complexity:** **Possibly Complex** (series-wide live integration scenario, 23-seed incidence measurement across all 4 life-core epics, live KNI client gate, and Milestone 6 close-out; zero save-format changes, zero core mechanics changes unless a real integration defect surfaces)
- **Status:** Drafted, awaiting producer go.

---

## 0. Scope & Hard Invariants

Plan 3 (`L9`) is the **series gate** for the entire life core (`Epic LIFE-1` + `Epic PLACES` + `Epic LIFE-2` + `Epic LIFE-3`), completing **Milestone 6: A Living Outpost** before Milestone 6B (`Epic SHELL`, `Epic ART`) and `Epic 12` (The Descent).

### Invariants Held Throughout Plan 3
- **Zero simulation / save-format drift:** `SessionSaveHeader.CurrentFormatVersion == 18`, `CrawlerLife.Size == 512` (`SpareBytes == 111`), `sizeof(AffinityRecord) == 12`, `StateFact == 52/64`, `ThoughtTable == 62/64`.
- **Golden hashes untouched:** `golden check` stays **3/3 exact** (`Baselines/golden-world-hash.txt` unchanged unless a real integration bug requires a core fix).
- **Mesa render baselines untouched:** Plan 3 adds headless & offscreen verification tests only; no visual changes or PNG baseline churn.
- **Engine & allocation parity:** `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` build with **0 warnings / 0 errors**; `FrameAllocationTests` and new live client gate checks stay at **0 steady-frame bytes**; `ViewsWriteNothingTests` passes.

---

## 1. Phases & Complexity Stamps

### Phase 0 (`L9.0`): Pre-Flight Audit & Main CI Check
**Complexity:** `Basic`

1. **Verify PR #40 `main` CI & hard invariants** `[Basic]`
   - Confirm GitHub Actions `dotnet` workflow passed on `main` after PR #40 (verifying our `FrameTimeGateTests.MeanBudget = 14.0` and `AtmosphereJuiceTests` warmup fixes held on GitHub's `ubuntu-latest` runner).
   - Confirm `golden check` (`3/3`) and `AtlasExporterTests` (`2/2`) pass on clean `feat/life3-gate`.

---

### Phase 1 (`L9.1`): `LifeThreeTogether` End-to-End Live Scenario & 23-Seed Series Incidence Report
**Complexity:** `Possibly Complex: cross-epic live scenario & 23-seed measurement`

1. **Author `dotnet/Simpiens.Core.Tests/LifeThreeTogetherTests.cs`** `[Possibly Complex: multi-epic live DoD + mid-run save/load]`
   - **`LifeThreeTogether` (`[Fact]`):** On one real Floor 1 gate seed with nothing injected (`WorkshopPlayer` + `PetitionPlayer`, acting strictly through typed commands), over an 8-day horizon (plus 1 full game day after mid-session save/load), assert every life-core pillar emerges together:
     - **LIFE-1:** at least one resident takes a day off (`DayIntention.Rest`), and residents earn `Thought.AGoodMeal` / `Thought.SleptInABunk`.
     - **PLACES:** the resident innkeeper's Tavern Hall opens and serves guests (`Thought.APleasantRoom` / evening tavern takings).
     - **LIFE-2:** topical conversations teach peer `KnownFact`s, a personal good is gifted and kept as a keepsake (`KeepsakeCount > 0`), and two residents become `Partner`s and earn `Thought.WithPartner`.
     - **LIFE-3 (`L7`):** residents hold non-`None` aspirations at spawn, at least one raises an open petition answered via typed `AnswerPetition` (`Thought.PetitionGranted` + `ChronicleEventType.PetitionAnswered`), and at least one fulfils an aspiration (`Thought.AspirationFulfilled` + `ChronicleEventType.AspirationFulfilled`).
     - **LIFE-3 (`L8`):** nocturnal creatures are more active at night than day with `0` safe-hub intrusions, at least 3 drifter archetypes visit, and a `WanderingBard` lifts awake listeners with `Thought.HeardABard`.
     - **Mid-session persistence & continuation:** once all beats are on record, capture a format-`18` save, restore into a fresh `LocalSimulation`, assert byte-identical re-serialization and identical `WorldStateHash`, re-attach scripted players (`WorkshopPlayer` + `PetitionPlayer`), run 1 additional game day, and assert `0` conservation violations, `0` fog leaks, `0` intent faults, and `0` day failures.
   - **`MeasureLifeThreeTogetherOnTheGateSeeds` (`[Fact(Explicit = true)]`):** Run all 23 gate seeds × 8 days in parallel (`MaxDegreeOfParallelism = 6`), reporting per-pillar incidence (`LIFE-1`, `PLACES`, `LIFE-2`, `L7`, `L8`, `allBeats`, `daysHold`) to pick the cleanest gate seed via `ScenarioSeed.Or(...)` and capture the final series table for `docs/life-model.md` §12.
2. **Diagnose & fix any cross-epic integration friction (only if revealed by the 23-seed sweep)** `[Possibly Complex: if a real bug surfaces]`
   - If any beat has unexpectedly low incidence when all 4 life-core epics run together, diagnose root cause and report before altering tuning (re-recording golden hashes in a dedicated commit only if core code changes).

---

### Phase 2 (`L9.2`): Live Client Series Gate (`LifeThreeClientGateTests`)
**Complexity:** `Possibly Complex: offscreen KNI client flow + 0-alloc check`

1. **Author `dotnet/Simpiens.Client.Tests/LifeThreeClientGateTests.cs`** `[Possibly Complex: offscreen client gate]`
   - **`PetitionAlertAndDossierGrantDeclineSyncAt720p`:** Boot offscreen KNI client at `1280×720`, advance until a resident holds an open petition, verify `AlertModel` surfaces `"Petition"`, Dossier Mind tab exposes `CanAnswerPetition`, answering via typed command clears the alert immediately and updates `MindModel` cleanly within 720p layout bounds.
   - **`CaravanLifecycleAndNightLivingWorldAllocateZeroBytes`:** Exercise clicking the on-map trade caravan (`CaravanPick` -> `InspectorModel` trading card visible -> auto-drop on departure) and stepping through dusk/night (`18:00–22:00`: `AmbientFauna` fireflies + additive emissives + lamp moths + dormant diurnal / prowling nocturnal creatures), verifying `0` steady-frame allocation bytes (after 10-frame warmup) and read-only view compliance.

---

### Phase 3 (`L9.3`): Full Series Verification Gate
**Complexity:** `Basic`

1. **Run the complete verification gate on the final code** `[Basic]`
   - `dotnet build dotnet/Simpiens.slnx --no-restore` (**0 warnings, 0 errors**)
   - `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame --no-restore` (**0 warnings, 0 errors**)
   - `dotnet run --project dotnet/Simpiens.Host --no-build -- golden check --baseline Baselines/golden-world-hash.txt` (**3/3 exact**)
   - `dotnet run --project dotnet/Simpiens.Host --no-build -- soak` (**21/21 pass**, `0` violations/starving/collapses)
   - `dotnet test dotnet/Simpiens.Core.Tests --no-build` (**100% pass**, including `LifeThreeTogether` & `AtlasExporterTests`)
   - `dotnet test dotnet/Simpiens.Core.Tests -c Release --filter "FullyQualifiedName~PopulationScalingProbe" --logger "console;verbosity=detailed" -- xUnit.Explicit=only` (record 12/16/24/48 ticks/s and expedition cost)
   - `scripts/test-client-in-container.sh` (clean WITHOUT `--record` -> **100% pass**, `FrameAllocationTests == 0` bytes, `ViewsWriteNothingTests` pass, `0` changed Mesa baselines)

---

### Phase 4 (`L9.4`): Epic LIFE-3 & Milestone 6 Series Close-Out
**Complexity:** `Basic`

1. **Delete working plan and reconcile documentation in strict source-of-truth order** `[Basic]`
   - Delete `.agents/life3_plan3_gate_plan.md` (git keeps it).
   - Update:
     1. [`docs/ROADMAP.md`](../docs/ROADMAP.md): mark **Epic LIFE-3 `COMPLETED`** and **Milestone 6: A Living Outpost `COMPLETED`** (mermaid diagram, header *Last reconciled*, Milestone 6 Status, §3A fact count `52/64`), noting **Milestone 6B (`Epic SHELL`, `Epic ART`)** next before `Epic 12`.
     2. [`docs/epics/epic-life-3.md`](../docs/epics/epic-life-3.md): mark `Status: COMPLETED`, Plan 3 `L9` DONE, and §3 DoD evidence verified.
     3. [`docs/life-model.md`](../docs/life-model.md): append `§12. The Life Core Gate (Epic LIFE-3, Plan 3 — L9)` with the 23-seed series incidence table and final scaling numbers.
     4. [`AGENTS.md`](../AGENTS.md): add `LifeThreeTogetherTests` & `LifeThreeClientGateTests`.
     5. [`.agents/curentfocus.txt`](curentfocus.txt): mark `Epic LIFE-3` & Milestone 6 `COMPLETED`, next Milestone 6B (`Epic SHELL`, `Epic ART`).
     6. [`.agents/architecture_history.md`](architecture_history.md): append `L9` series gate entry.
2. **Hold for producer play session & PR go** `[Basic]`
   - Summarize final series metrics and await producer go to push/open/merge the Plan 3 (`L9`) PR and start Milestone 6B (`Epic SHELL`).
