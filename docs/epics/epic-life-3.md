# Epic LIFE-3: Life Goals and a Living World

- **Status**: COMPLETED (2026-12-25, Q1–Q8 + A1–A4 accepted; **Plan 1 `L7` DONE** & merged PR #39 `bed33534`; **Plan 2 `L8` DONE** & merged PR #40 `183dbe8a`; **Plan 3 `L9` DONE** & closed out on `feat/life3-gate`, completing **Milestone 6: A Living Outpost**).
- **Series**: The life core, `Epic LIFE-1` to `Epic LIFE-3`, all complete before `Epic 12` (the producer, 2026-11-23; `docs/ROADMAP.md` Track Rules, rule 1). This epic is **3 of 3**: the Living Crawlers proposal's **L7–L8** and the series' gate **L9**. Milestones keep the proposal's L-numbers.
- **Plans**: Three, one PR each:
  1. **Plan 1 — Life Aspirations & Player Petitions (`L7`)**: **DONE** (2026-12-23, merged PR #39 `bed33534`; plan deleted at close-out, git keeps it). `AspirationTable` (6 rows), `PetitionTable` (5 rows), `CrawlerLife` bytes `376..399` (`24`B; `SpareBytes == 112`, zero format bump from `18`), `SimRandomSalt.Aspiration = 30`, 4 L7 thoughts (`58..61`), `ChronicleEventType` `65..67`, gentle `MotiveModel` bias, `InfluenceCommandType.AnswerPetition = 20`, `ReconcileSpawnAspiration` after `OpenBusinesses` (prevents starting business owners from instantly fulfilling `BecomeAnArtisan`), Dossier Mind tab aspiration & Grant/Decline controls, Alert Rail auto-clearing for open petitions, `PetitionPlayer` harness, and live DoD `ACrawlerFollowsADream` (`19/23` seeds fulfilled, `23/23` petitioned at `4.0`/seed week, `21/23` days hold).
  2. **Plan 2 — Creature Cycles, Ambient Fauna, Caravan Merchant & Drifter Archetypes (`L8`)**: **DONE** (2026-12-24, merged PR #40 `183dbe8a`; plan deleted at close-out, git keeps it). Dragon's Dogma-style `ActivityCycle`/`NightHunter` creature cycles (`CreatureCycleRules`, `_safeHubMask` protecting safe hub sectors, nocturnal `12.5%` night vs `0.3%` day / diurnal `6.0%` day vs `0.5%` night, `0` safe-hub intrusions, `DORMANT`/`PROWLING` inspector & sleepy cool tint); 4 drifter archetypes (`DrifterArchetypeTable`/`DrifterArchetypeRules`, `CrawlerLife` byte `400`, `SpareBytes == 111`, format `18` unchanged, `SimRandomSalt.DrifterArchetype = 31`, `Thought.HeardABard = 62`, evening Bard tavern sets `23/23` seeds / `675` total, `RelicPeddler` 1-per-visit curio cap + tips, `ProspectingMiner` Mining `2–4`, mean-zero purses); clickable read-only Caravan Merchant persona & Inspector card (`CaravanPersona`, `SimRandomSalt.Caravan = 32`, `CaravanPick`, `0` saved bytes, merchant-named `SupplyCaravanArrived` chronicle & alerts); restrained 3-species presentation-only `AmbientFauna` (Garden fireflies with additive emissive night glow, Tavern/Bunkhouse lamp moths, darting outskirt mice, fog-gated, `0` allocs, `+6` art pins); live DoDs `CreaturesKeepTheirHours` & `StrangersPassThrough` (`23/23` all 4 archetypes, `23/23` `HeardABard`, `0/23` deaths, `22/23` days hold).
  3. **Plan 3 — The Life Core Gate (`L9`)**: **DONE** (2026-12-25, closed out on `feat/life3-gate`; plan deleted at close-out, git keeps it). `LifeThreeTogetherTests` proving all four life-core epics (`LIFE-1` + `PLACES` + `LIFE-2` + `LIFE-3 L7/L8`) live together on gate seed `424242` with mid-session format-`18` byte-identical save/load and 1-day post-load continuation (`23`-seed × `8`d sweep: `LIFE-1` `23/23`, `PLACES` `23/23`, `LIFE-2` `11/23`, `LIFE-3 L7` `21/23`, `LIFE-3 L8` `23/23`, `ALL_PILLARS` `10/23`, `daysHold` `22/23`, `0` safe-hub intrusions); `LifeThreeClientGateTests` (720p natural petition alert -> Dossier Mind tab -> typed `AnswerPetition` -> alert auto-clear; Caravan pick -> Inspector card -> auto-drop on departure; 60-frame night living-world 0-alloc gate); `AllocationCheck` hardening client zero-alloc tests against CoreCLR parallel-GC quantum retirement; **437/437** Core, **730/730** clean container Client (`0` changed Mesa baselines, `0` alloc bytes), **3/3** golden, **21/21** EconomySoak, `PopulationScalingProbe` Release `5.3k`/`19.8k`/`10.2k`/`6.0k` ticks/s (exp `+7%`), KNI & MonoGame `0` warnings.
- **Track**: Track A: Core Simulation & Cognition Engine. Its KNI client UI (`Simpiens.Presentation` + `Simpiens.Client`) is built alongside each milestone.
- **Milestone**: Production Milestone 6, A Living Outpost (`docs/ROADMAP.md` §3).
- **Source**: The Living Crawlers proposal (2026-11-15): its L7–L9, the crawler who would rather be an artisan, and the deferred items handed forward in [`docs/epics/epic-life-1.md`](epic-life-1.md) §5 and [`docs/epics/epic-life-2.md`](epic-life-2.md) §4.
- **The numbers**: [`docs/life-model.md`](../life-model.md), extended with L7–L9 rules and gate-seed measurements as each plan lands.
- **Preceding**: [`Epic LIFE-1`](epic-life-1.md) (`COMPLETED`, PR #28–#29), [`Epic PLACES`](epic-places.md) (`COMPLETED`), Milestone 6A (`UI-6` PR #33, `ATMOSPHERE` PR #34, `AUDIO` + Stabilization PR #35), and [`Epic LIFE-2`](epic-life-2.md) (`COMPLETED`, Plan 1 PR #36, Plan 2 PR #37, Plan 3 PR #38 `a34dec31`).
- **Builds on**:
  - **Life record (`CrawlerLife`, 512 bytes, format 15):** **`136` spare bytes** untouched at offsets `376..511`, specifically reserved for `Epic LIFE-3`.
  - **Thought table (`ThoughtTable`, capacity `64`):** `57 / 63` non-zero IDs currently occupied (`1..57`), leaving `6` IDs (`58..63`) open without raising `Capacity`.
  - **Cognition & GOAP:** `MotiveModel`, `GoalSelector`, `WantTable` / `WantRules`, `StateFact` (`52 / 64` used), `InfluenceCommandType` (`0..19` used).
  - **World & Entities:** `CreatureDefinition` / `CreatureService.Rule.cs`, `Caravan.At(...)`, `SessionHost.Drifters.cs`, `AlertModel` / `AlertsView`, `AmbientLife`.
- **Following**: Milestone 6B (`Epic SHELL`, `Epic ART`), then `Epic 12` (The Descent, Milestone 7).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Very Complex** as an epic (bundling; petitions add a new player-response command flow; L8 spans creatures, caravan, ambient fauna, and drifters). Each milestone is stamped in §2.3, and each plan decomposes its milestone into `Basic` and `Possibly Complex` steps.

---

## 0. Producer Intent & Decisions (Q1–Q8 by Exception)

`Epic LIFE-1` gave crawlers mood, wants, leisure, and daily rhythm; `Epic PLACES` gave them buildings, decor, and an innkeeper's tavern; `Epic LIFE-2` gave them topical conversations, gifts, keepsakes, romance, and the dawn Morning Card. **Epic LIFE-3 completes the life core:**
- crawlers pursue long-term personal **aspirations** and occasionally **petition** the patron for concrete help (**L7**);
- the outpost's **world keeps its own pulse** — creatures follow daily cycles, harmless fauna drift through gardens and lamplight, the trade caravan arrives with a merchant persona, and drifters arrive as distinct archetypes (**L8**);
- **L9** proves all three life-core epics live together on real outpost seeds before Milestone 6B and `Epic 12`.

### Producer Questions (Defaults Stand by Exception)

| # | Question | Default (Recommended) | Alternative |
| :-: | :--- | :--- | :--- |
| **Q1** | **Save format & storage** | **Zero save-format bump (`CurrentFormatVersion` stays `18`).** Lay out `Aspiration` + active `Petition` in `CrawlerLife` bytes `376..399` (`24`B: `byte _aspirationKind`, `byte _aspirationStage`, `byte _petitionKind`, `byte _petitionState`, `uint _aspirationSince`, `uint _petitionAt`, `uint _petitionTarget`, `uint _progress`, `ushort _aspirationFlags`, `ushort _pad`) and `byte _drifterArchetype` at offset `400` (`1`B; `0` = standard traveller/resident), leaving **`111`B** (`401..511`) spare. Zero new `SessionSave` blocks; zero new `StateFact` bits (`52/64` unchanged). | Bump to format `19` with a dedicated `PetitionSave` / `CaravanSave` block. |
| **Q2** | **Aspiration catalogue (6 rows in `AspirationTable`)** | `BecomeAnArtisan` (craft passion -> study/practice -> petition to be hired at a station), `MasterACraft` (reach Journeyman/Master band in passionate skill), `JoinTheGuild` (brave/combat-leaning -> petition to join guild), `EarnAName` (slay creatures / clear lairs / earn an epithet), `BuildAFortune` (save gold above threshold & buy personal goods/decor comfort), `FindACompanion` (social/warm -> build a `CloseFriend` or `Partner` bond). Drawn deterministically at spawn (`SimRandomSalt.Aspiration = 30`) aligned with passions/personality; fulfilled aspirations grant `Thought.AspirationFulfilled` and may roll a follow-on aspiration after a cooldown. | Smaller 3-aspiration set (artisan, guild, fortune only) or player-assigned aspirations. |
| **Q3** | **Player Petitions (`InfluenceCommandType.AnswerPetition = 20`)** | Residents with an active aspiration or strong unmet personal goal occasionally submit a concrete, actionable petition (`HireAtStation`, `RecruitToGuild`, `PostHunt`, `SponsorTechnique`, `RestockPersonalGood`), surfaced on the existing Map Alert Rail (`AlertModel`) and Dossier with **Grant** / **Decline** buttons (and a `PetitionPlayer` harness helper for headless tests). Granting executes through existing authoritative command rules (never bypassing cost/capacity checks), boosts trust/warmth, and stamps `Thought.PetitionGranted` (`+8` / `48h`); declining or expiry stamps mild `Thought.PetitionDeclined` (`-4` / `24h`) with a multi-day cooldown so petitions never spam. | Notification-only requests with no `Grant` shortcut button. |
| **Q4** | **`ThoughtTable` capacity & L7/L8 thoughts** | Add 5 thoughts (`AspirationProgress = 58`, `AspirationFulfilled = 59`, `PetitionGranted = 60`, `PetitionDeclined = 61`, `HeardABard = 62`), fitting inside `ThoughtTable.Capacity == 64` (`62/64`). Note remaining headroom (`63`) for future epics. | Raise `ThoughtTable.Capacity` `64 -> 128` (format-neutral since `ThoughtSlot.Thought` is `ushort`). |
| **Q5** | **Creature daily cycles & feeding (L8)** | **Amended by producer (2026-12-24, A1 — Dragon's Dogma style):** `ActivityCycle` (`Any`, `Diurnal`, `Nocturnal`) + `NightHunter` on `CreatureDefinition`/`CreatureService.Rule.cs`. Off-cycle creatures tuck in (`3×` rest, `0.15` roam hugging home, `0.55×` sight — still retaliating if bumped/attacked); active nocturnal packs (`BurrowRat`, `CaveSpinner`) prowl at `0.5×` rest, `1.35×` sight, and `1.5×` hunting leash (strictly outside safe hub sectors), with smarter hunters (`CaveSpinner`, `Matriarch`, named nocturnal leaders) actively stalking crawlers caught out after dark. `CreatureSave` unchanged, zero format bump. | Uniform 24/7 creature activity unchanged from Epic 10. |
| **Q6** | **Harmless ambient fauna (L8)** | **Presentation-only deterministic `AmbientFauna`** in `Simpiens.Presentation/Dressing/` alongside `AmbientLife` (garden fireflies/beetles, lamp moths at night, burrow mice near outskirts) — fog-gated, zero simulation collisions/pathing cost, zero save bytes, `0` steady-frame allocations. | Simulated `WorldEntity` fauna with pathfinding and save state. |
| **Q7** | **Caravan merchant persona (L8)** | Keep `Caravan.At(...)` pure and non-colliding, but give the caravan a seeded persistent merchant identity (name, portrait look, trade banter, arrival/departure chronicle flavour) and a compact clickable Caravan Inspector card when `Stage == Trading` showing brought stock, desired exports, and banter. | Turn the caravan into a live `AgentState` entity. |
| **Q8** | **Drifter archetypes (L8)** | **4 table-driven archetypes in `DrifterArchetypeTable`** (`Traveller`, `ProspectingMiner`, `WanderingBard`, `RelicPeddler`) drawn on `SimRandomSalt.DrifterArchetype = 31` into `CrawlerLife` byte `400`, tuning appearance/title, stay/purse within `EconomySoak` bands, and visit behaviour (`WanderingBard` visits the Tavern Hall and lifts nearby crawlers with `HeardABard`; `ProspectingMiner` harvests ore to sell; `RelicPeddler` buys/trades personal goods & shares uncharted sector tips). | Cosmetic title/colour variation only with identical drifter behaviour. |

---

## 1. Goal

**The player promise:** residents stop feeling purely reactive to immediate hunger, shifts, and coin. Each resident carries a long-term dream you can watch unfold — and occasionally answer directly when they step forward with a petition. Meanwhile the world beyond the hearth feels alive on its own clock: rats stir under dark stone, moths circle tavern lamps, the caravan merchant greets the square by name, and travelling bards, miners, and peddlers give passing visits real texture.

What `Epic LIFE-1`, `Epic PLACES`, and `Epic LIFE-2` leave undone (verified against the live code, 2026-12-23):
1. **No long-term personal goals.** Wants expire within a day; crawlers have no multi-day aspiration linking passion, career, wealth, reputation, or bonds.
2. **No resident-to-player petition loop.** The patron can push bounties, wages, and hires downward, but residents never ask upward for a station slot, a guild oath, a hunt, or sponsorship.
3. **Creatures ignore the 24-hour clock.** `CreatureDefinition` and `CreatureService.Rule.cs` run identical rest/roam/sight timings at noon and midnight.
4. **No harmless ambient life.** `AmbientLife` animates swaying plants, motes, and hearth smoke, but there are no critters, fireflies, or lamp moths.
5. **The caravan is anonymous.** `Caravan.At(...)` draws a pure clock-driven figure with no merchant name, portrait, banter, or clickable trade card.
6. **Drifters are uniform.** `SessionHost.Drifters.cs` spawns every drifter from one template (`DrifterTuning.Default`), with no archetype roles or tavern performances.

---

## 2. Design

### 2.1 The Emergent Loop
1. **Aspirations & Petitions (`L7`):** At spawn, each resident receives an `Aspiration` aligned with passions and personality (`BecomeAnArtisan`, `MasterACraft`, `JoinTheGuild`, `EarnAName`, `BuildAFortune`, `FindACompanion`). Progress advances organically as they study, craft, hunt, earn, or bond, gently nudging motive weights without overriding survival or work orders. When stalled on a patron-controlled step, the resident raises a concrete `Petition` on the Alert Rail and Dossier for the player to **Grant** (executing the existing authoritative command) or **Decline**.
2. **A Living World (`L8`):** Creatures shift rest cadence and sight range according to their `ActivityCycle` (`Nocturnal` rats/spinners, `Diurnal` beetles, vigilant bosses); deterministic `AmbientFauna` drifts through charted gardens, outskirts, and night lamplight; the caravan arrives with a named merchant persona and inspectable trading card; and drifters arrive as `Traveller`, `ProspectingMiner`, `WanderingBard`, or `RelicPeddler`.
3. **The Series Gate (`L9`):** All three life-core epics run together across one real outpost seed (`LifeThreeTogether`) and across the 23 gate seeds, proving balance, performance, zero allocations, and clean saves before Milestone 6B (`SHELL`, `ART`) and `Epic 12`.

### 2.2 Architectural Invariants & Rules
- **A1. Zero save-format bump (Q1).** `SessionSaveHeader.CurrentFormatVersion` stays **`18`**. `CrawlerLife.Size` stays **`512`** (`Aspiration` + `Petition` in bytes `376..399` = `24`B; `_drifterArchetype` at byte `400` = `1`B; `111`B spare at `401..511`). `sizeof(AffinityRecord)` stays **`12`**. Older format-18 saves read `0` as "none".
- **A2. Table-driven systems.** `AspirationTable`, `PetitionTable`, `DrifterArchetypeTable`, and `ActivityCycle` rows on `CreatureDefinition`, each guarded by `*NamesTests` and validators with never-reused enum IDs.
- **A3. Planner fact budget.** Stays **`52 / 64`** (zero new `StateFact` bits required; aspirations bias existing `MotiveModel` weights and `WantRules` selection).
- **A4. Seeded determinism & single writer.** New `SimRandomSalt` values:
  - `Aspiration = 30` (spawn aspiration draw & follow-on roll)
  - `DrifterArchetype = 31` (drifter archetype draw; Caravan merchant persona derives deterministically from session seed + dedicated hash/salt)
  - All authoritative petition evaluations and answers execute strictly on the main thread inside `SimulationManager` command draining.
- **A5. Economy & soak integrity.** Granted petitions execute through existing authoritative command paths (never minting gold, bypassing wages, or ignoring stall stock/capacity). Drifter archetype purses stay inside `EconomySoak` bands (`21/21` passing).
- **A6. Fog safety & Chronicle hygiene.** Ambient fauna, caravan merchant inspection, and creature day/night activity are strictly fog-gated; petition alerts expire quietly without flooding the 2,048-event chronicle ring.
- **A7. Engine parity & zero steady-frame allocations.** Views read frames/models only (`ViewsWriteNothingTests`); `FrameAllocationTests` stays **`0` bytes**; `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` build with **`0` warnings**.

### 2.3 Milestones & Complexity Stamps

| Milestone | Plan | What the player sees | Core (engine-free simulation) | Client (KNI) | Complexity | Live DoD Scenario |
| :--- | :---: | :--- | :--- | :--- | :--- | :--- |
| **L7. Aspirations & Petitions** | Plan 1 | Residents pursue 6 personal aspirations, show progress in the Dossier, and send actionable Grant/Decline petitions to the Alert Rail | `AspirationTable`, `PetitionTable`, `CrawlerLife` `376..399` (format `18`), `SimRandomSalt.Aspiration = 30`, 4 thoughts (`58..61`), `InfluenceCommandType.AnswerPetition = 20`, motive bias, `PetitionPlayer` harness | Dossier aspiration line + Grant/Decline buttons; `AlertModel`/`AlertsView` petition cards; chronicle prose & filter routing | **Possibly Complex** (new command + Alert Rail interaction; split into 4 `Basic`/`Possibly Complex` phases) | `ACrawlerFollowsADream`: on the real outpost, a resident draws an aspiration, progresses naturally, raises a petition, the player grants it via command, the resident reaches fulfilment and survives byte-identical save/load |
| **L8. Creatures, Fauna, Caravan & Drifters** | Plan 2 | Nocturnal/diurnal creatures, garden fireflies & lamp moths, named caravan merchant + trading card, and 4 drifter archetypes (incl. tavern bards) | `ActivityCycle` on `CreatureDefinition`/`CreatureService.Rule.cs`, `DrifterArchetypeTable` (`CrawlerLife` byte `400`, `SimRandomSalt.DrifterArchetype = 31`), `Thought.HeardABard = 62`, archetype visit tweaks | `AmbientFauna` in `Presentation/Dressing/` (0 allocs, fog-gated); seeded Caravan merchant persona + Caravan Inspector card; drifter archetype badges | **Possibly Complex** (4 self-contained extensions, none requiring a new core state machine or format bump) | `CreaturesKeepTheirHours` & `StrangersPassThrough`: day/night creature shift on Floor 1; bard visits tavern and lifts mood with `HeardABard`; caravan card exposes stock & banter |
| **L9. The Life Core Gate** | Plan 3 | All three life-core epics (`LIFE-1`, `PLACES`, `LIFE-2`, `LIFE-3`) working together cleanly | `LifeThreeTogether` across one real seed + 23 gate-seed incidence report + full `EconomySoak` + `PopulationScalingProbe` (12/16/24/48) | Clean container Client gate (exact Mesa baselines, `0` alloc bytes, MonoGame `0` warnings) + producer play session | **Possibly Complex** | `LifeThreeTogether`: day off, topical talk, gift, partnership, aspiration & petition, bard visit, nocturnal creatures, mid-session save/load |

---

## 3. Definition of Done (Verified 2026-12-25)

1. **Mechanism verified:** ✅ `AspirationsValidator`, `AspirationNamesTests`, `DrifterArchetypeValidator`, `DrifterArchetypeNamesTests`, `CreatureCycleTests`, `CaravanInspectorTests`, `AmbientFaunaTests`, and byte-identical format-`18` save/load round-trips (`CrawlerLife.Size == 512`, `SpareBytes == 111`, `sizeof(AffinityRecord) == 12`).
2. **Live emergence demonstrated (headless in `Simpiens.Core.Tests`):** ✅ `ACrawlerFollowsADream`, `CreaturesKeepTheirHours`, `StrangersPassThrough`, and `LifeThreeTogether` pass on real Floor 1 outpost seeds using typed player commands only (`WorkshopPlayer`, `DecorPlayer`, `PetitionPlayer`), plus `LifeThreeClientGateTests` (`2/2`) exercising the live KNI client offscreen at `1280×720`.
3. **Invariants & Parity:** ✅ `CurrentFormatVersion == 18`, `CrawlerLife.Size == 512` (`SpareBytes == 111`), `sizeof(AffinityRecord) == 12`, `StateFact == 52/64`, `ThoughtTable == 62/64`, `golden check` **3/3 exact**, `EconomySoak` **21/21**, `Simpiens.Core.Tests` **437/437**, `PopulationScalingProbe` Release (`5.3k`/`19.8k`/`10.2k`/`6.0k` ticks/s, exp `+7%`, ledger balanced), KNI & MonoGame **0 warnings**, clean container `scripts/test-client-in-container.sh` **730/730** (`0` changed Mesa baselines, `FrameAllocationTests` = **0 bytes**, `ViewsWriteNothingTests` pass).
4. **Docs reconciled:** ✅ `docs/ROADMAP.md` first, then this spec, `docs/life-model.md` §12, `AGENTS.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`.

---

## 4. Deferred and Out of Scope

| Item | Owner |
| :--- | :--- |
| Title screen, multi-slot saves, onboarding checklist & Settings modal | `Epic SHELL` (Milestone 6B) |
| Aseprite/PNG asset pipeline, hero sprites, directional bodies & auto-tiled walls | `Epic ART` (Milestone 6B / CLIENT M7) |
| Floor 2, moving the outpost, scouting as a guild order | `Epic 12` (Milestone 7) |
| LLM-authored petition prose / bard songs / merchant rumours | `Epic N` (unscheduled) |
| Families, children, crawler-vs-crawler brawls, seasonal festivals | Out of scope (Living Crawlers proposal) |

---

## 5. Risks & Mitigations

| Risk | Mitigation |
| :--- | :--- |
| Petitions spam the Alert Rail or tank resident mood on busy outposts | Enforce 1 active petition per crawler, global active cap (e.g., 3), and multi-day cooldown after decline/expiry; keep `PetitionDeclined` mild (`-4` / `24h`). |
| Aspiration motive bias skews `EconomySoak` or starves work/survival | Bias applies strictly inside `MotiveModel` as a gentle multiplier on existing leisure/craft/social motives — never overriding hunger, energy, healing, danger, or active guild/shift orders. |
| `ThoughtTable.Capacity` (`64`) nears full (`62/64` after L7+L8) | Leave ID `63` open and note that bumping `Capacity` `64 -> 128` later is format-neutral (`ThoughtSlot.Thought` is `ushort`). |
| Nocturnal creature sight reduction breaks `ClearScenario` or `HuntScenario` seeds | Measure all 23 gate seeds immediately upon L8 cut-over; keep sight reduction moderate (e.g. `0.75x` off-cycle, never blind) and bosses always `Any`. |
| Drifter archetypes shift `EconomySoak` treasury bands | Keep archetype purse ranges strictly inside `DrifterTuning.Default` (`20–26g`) or mildly bounded around it; re-run `EconomySoak` `21/21` at L8's gate. |

---

## 6. Pre-Draft Findings (Codebase Audit, 2026-12-23)

- **F1. `ThoughtTable` has `57 / 63` non-zero IDs used.** `ThoughtTable.Capacity == 64`; L7 (4 thoughts: `58..61`) and L8 (1 thought: `62`) fit without raising `Capacity`, leaving ID `63` as the last slot before a format-neutral bump to `128`.
- **F2. `CrawlerLife` has `136` spare bytes at offsets `376..511`.** `Size == 512`, `SpareBytes == 136`; Plan 1 claims `24`B (`376..399`) and Plan 2 claims `1`B (`400`), leaving `111`B (`401..511`) spare with zero format bump from `18`.
- **F3. `StateFact` has `52 / 64` bits used.** Zero new planner facts are needed for L7 or L8, keeping 9 bits below R1's 61-fact guard.
- **F4. `CreatureDefinition` & `CreatureService.Rule.cs` have no time-of-day cycle.** `RestSeconds = 20f` and `Sight` are constant regardless of `DayClock`; adding `ActivityCycle` plugs cleanly into `Step(...)` without touching `CreatureSave`.
- **F5. `Caravan` is a pure clock-driven struct with no persona or inspector.** `Caravan.At(...)` returns `(Stage, Position, Progress)` only; persona metadata and a clickable trading card can live cleanly alongside it without turning the caravan into a colliding entity.
- **F6. `SessionHost.Drifters.cs` spawns uniform drifters.** Uses `SimRandomSalt.DrifterTraits` (`6`) and `DrifterTuning.Default`; adding `SimRandomSalt.DrifterArchetype = 31` + `CrawlerLife` byte `400` differentiates bards, miners, and peddlers cleanly with zero save-format bump.
