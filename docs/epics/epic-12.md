# Epic 12: The Descent (Milestone 7)

- **Status:** `COMPLETED` (2026-12-29, on branch `feat/epic12-descent`, cut from `main` `70e457ba`, 1 PR covering `D1`–`D4`).
- **Complexity:** Very Complex (multi-floor relocation, Tier-2 ecosystem, `Skill.Scouting`, Hall of Legends, and Floor 2 art; split into 4 sequential `Possibly Complex` plans `D1`–`D4` per `.agents/rules/complexity-grading.md`).
- **Predecessor:** Milestone 6 (`LIFE-1`, `PLACES`, `LIFE-2`, `LIFE-3`), Milestone 6B (`ART`, `SHELL`), and Milestone 6B Stabilization (PR #47 `70e457ba`).
- **Following:** Epic N (Agentic Narrative Engine, unscheduled) / Post-MVP Mobile (`Epic CLIENT` M4–M6).
- **Source of truth:** [`docs/ROADMAP.md`](../ROADMAP.md) (rank 1). This epic spec follows the producer's locked `/grill-me` answers `Q1–Q9` (2026-12-29).

---

## 1. Goal

Turn breaching the Gatekeeper into the full megadungeon relocation loop promised by the [Game Design Proposal](../Game%20Design%20Proposal.md) §3:
- Floors become data (`FloorCatalog`), keeping Floor 3+ plug-and-play.
- After breaching Floor 1's Descent Gate, the patron packs up and leads an irreversible **one-way descent** down to **Floor 2: The Sunken Galleries** — carrying treasury gold (+ loan), stall stock, masterpieces, `DepartedRoll`, Guild members, hired Artisans, their non-guild `BondStage.Partner`s, and a configurable **15%** of remaining unaffiliated residents chosen deterministically by a **Story Director** scoring richest narrative potential.
- Floor 2 escalates survival, economy, hazard, combat, and scouting pressure with Tier-2 materials, recipes, creatures, a Floor 2 Boss (`WardenOfTheDeep`), `Skill.Scouting`, and a Guild Scout order.
- A live **Hall of Legends** window and **Run Victory / Summary** modal celebrate veterans, masterpieces, slain nemeses/bosses, fallen crawlers, and floor milestones.

---

## 2. Locked Producer Decisions (`Q1–Q9`, 2026-12-29)

| # | Decision | Locked Answer |
| :-: | :--- | :--- |
| **Q1** | **Floor architecture & arc** | Data-driven `FloorCatalog` supporting N floors; ships handcrafted **Floor 2 ("The Sunken Galleries")** (Winding Delve quality) whose boss breach triggers Run Victory (`+ Continue Playing`); Floor 3+ plug-and-play later. |
| **Q2** | **Infrastructure & economy transfer** | Carry treasury gold (+ active caravan loan), full stall stock & masterpieces, Guild + Artisans, `DepartedRoll`, and unlocked recipes; reset map/fog/bounties/creatures/buildings/stations/decor with a **50% gold salvage refund** for player-built stations and player-placed decor. |
| **Q3** | **People, bonds & Story Director** | Descend: Guild members + hired Artisans + non-guild **Partners** (`BondStage.Partner`) of descending crawlers + **15% (configurable)** of remaining unaffiliated Floor 1 residents picked deterministically by `DescentFollowerSelector` (scoring bonds/rivalries to descending crawlers, active aspirations & progress, epithets/scars/earned traits/skill bands, active business ownership, carried masterpieces). Remaining residents stay behind (logged in chronicle) and tougher Floor 2 arrivals fill the outpost. |
| **Q4** | **Trigger, stakes & calendar** | Player-initiated & one-way after Floor 1's Gatekeeper breach (via clicked open Descent Gate and header/alert banner) → **Descent Packing / Confirmation modal** (previewing roster, Partners, Story Director followers with reasons, stock, 50% refund & resets) → hard **Descent Cutscene** → Floor 2 with the calendar continuing. |
| **Q5** | **Floor 2 ecosystem & pressure** | Full Tier-2 step-up: new `BitingChill` hazard (+ forgeable `WarmCloak`), 2 Floor 2 salvage materials (`DarkstoneOre`, `PaleMoss`) + Tier-2 recipes (`DarkstoneBlade`, `DarkstonePlate`, `Warbow`, `GreaterDraught`), 2 new creatures (`CryptStalker`, `ObsidianGolem`) + Floor 2 Boss (`WardenOfTheDeep`), scarcer free food & scaled Floor 2 upkeep/caravan prices. |
| **Q6** | **Scouting** | Full Scouting package: 9th skill `Skill.Scouting` (`SkillUse.Scout`, `ScoutingPrimer`, techniques & Scout/Pathfinder calling integration) + **Guild Scout order** (1–2 member guild scouting party charting sectors & revealing lairs faster/safer). |
| **Q7** | **Run closure & Hall of Legends** | Dedicated **Hall of Legends** window (Veterans, Masterpieces, Slain Nemeses & Bosses, Fallen Memorial, Floor Milestones) accessible anytime via Pause Menu / Ledger tab, plus a **Victory / Run Summary** modal after Floor 2's boss (`Continue Playing` / `Return to Title`). |
| **Q8** | **Floor 2 art pipeline** | Offline Blender Lane B (`$0` spend) for `CryptStalker`, `ObsidianGolem`, `WardenOfTheDeep`, `DarkstoneOre`/`PaleMoss` nodes & Floor 2 props + procedural Floor 2 biome ground/wall/chill-hazard palettes + Blender-rendered/procedural creature cards & Descent/Victory cutscene backdrops. |
| **Q9** | **Save format, plans & branch** | Single atomic save format bump (`19 → 20`, cleanly rejecting pre-format-20 saves per `.agents/rules/no-legacy-shims.md`); **4 sequential `Possibly Complex` plans (`D1`–`D4`)** on **one feature branch** (`feat/epic12-descent`) with **1 PR** at epic close. |

---

## 3. Milestones & Plan Split

| Milestone | Scope | Complexity | Status |
| :--- | :--- | :--- | :--- |
| **D1 (Plan 1)** | Floors as Data (`FloorCatalog`, `FloorDefinition`), `WorldFlags.RunVictory`, atomic save format `20` + `RunStatsSave`/`RunStatsTracker`, Story Director (`DescentFollowerSelector`), `DescendToNextFloor` command & atomic relocation engine (`SessionHost`, `GuildService`, `Market`). | Possibly Complex | `DONE` |
| **D2 (Plan 2)** | Handcrafted Floor 2 (`Floor2Layout`: "The Sunken Galleries"), `BitingChill` + `WarmCloak`, `DarkstoneOre`/`PaleMoss` + Tier-2 recipes, `CryptStalker`/`ObsidianGolem`/`WardenOfTheDeep`, scaled Floor 2 economy, `Skill.Scouting` + `ScoutingPrimer` + techniques/calling + Guild Scout order. | Possibly Complex | `DONE` |
| **D3 (Plan 3)** | Descent Gate & banner UX, Descent Packing / Confirmation modal, Descent & Victory cutscenes, Floor 2 Blender Lane B art & procedural biome palettes, live **Hall of Legends** window, and **Victory / Run Summary** modal. | Possibly Complex | `DONE` |
| **D4 (Plan 4)** | Full headless Floor 1 → Floor 2 → Boss Victory campaign gate (`EpicTwelveTogether`), multi-floor save/load verification, containerized client gate tests, visual baseline inspection, and epic close-out PR. | Possibly Complex | `DONE` |

---

## 4. Non-Negotiable Invariants
- Zero legacy shims or pre-format-20 save loaders (`.agents/rules/no-legacy-shims.md`).
- Floor 1 golden hashes (`3/3`) and EconomySoak (`21/21`) remain unchanged through `D1`.
- Strict double-entry ledger conservation (`circulating == faucets - sinks`) across every descent relocation (`LeftOnUpperFloor` sink, `DescentSalvage` and `FloorArrivals` faucets).
- Zero steady-frame allocations (`AllocationCheck`) and `0` warnings on both KNI and MonoGame builds.
- Monotonic `EntityId` continuity across floors (`MapBaseEntityIdCounter` saved in `SessionSaveHeader`).

---

## 5. Findings
- **`D2` — 9-skill RNG shift:** Adding `Skill.Scouting` shifted `SkillSet.Generate` / `PassionTable.Draw` draws across Floor 1 (matching Epic 11 S5.1 `Skill.Leadership` precedent). Golden hashes (`3/3`), 14 Floor 1 scenario seeds (`ManualReadingTests` passes `18/23` gate seeds; default seed `20261009` drifted), `HurtCoatTests` (`t11100` -> `t5400`), and 18 tick-based render baselines were re-pinned. Zero `PicturePinTests`, zero existing `art-pins.txt` hashes, and zero steady-frame alloc checks changed.
- **`D2` — `HeaderModel` Floor 2 staple cap reminder (`D3`):** Resolved in `D3` via `FloorDefinition.HeaderStaples` (Floor 1: `[IronOre, MedicinalHerb]`, Floor 2: `[DarkstoneOre, PaleMoss]`; max 3 icons).
- **`D3` — Headless Blender Wayland hang fix:** `/usr/bin/blender -b` (EEVEE) hung in `poll_schedule_timeout` when inheriting `WAYLAND_DISPLAY` / `EGL_PLATFORM`. Unsetting `WAYLAND_DISPLAY`, `EGL_PLATFORM`, and `DISPLAY` in `tools/studio/studio_build.py` enables surfaceless EGL rendering (~10s for 10 assets). `BakedArtPack.bin`: **91 assets / 743 frames / `211841 B` / hash `4533672585429361959UL`**. `art-pins.txt`: `+44` new Floor 2 entries (`2` backdrops + `42` baked sprites), `0` Floor 1 changes.
- **`D3` — Cross-floor `AlertModel` scoping:** Floor 1 chronicle events carry numeric sector IDs that remap to Floor 2 names after descent, and Floor 2's final boss lair also sets `GuardsGate`. Scoped `AlertModel.Refresh()` to stop at `OutpostDescended` and suppressed `GateBreached` when `IsFinalFloor` (since `FloorVictory` fires on the same tick).
- **`D4` — Floor 2 alchemy & crafting buffers (`EpicTwelveTogether`):** Full-campaign testing revealed `GreaterDraught` (`2 PaleMoss + 1 Glowstone`) deadlocked the Floor 2 Still behind rare 6000-tick `Glowstone` nodes while `HealingDraught` competed for Floor 2's lone `MedicinalHerb` node. Made `GreaterDraught` Floor-2-native (`3 PaleMoss`), added `SupplyTuning.Floor2` crafting buffers (`Glowstone keep: 3`, `PaleMoss keep: 6`), and added optional `maxStock = 0` cap to `WorkshopPlayer` so the Still/Forge stop draining treasury on redundant potions/blades. Result: `EpicTwelveTogether` passes naturally in 28s with `0` injections, `0` ledger violations, `0` intent faults, and `0` fog leaks.
- **Final Verification (`D4.3`):** KNI Release & MonoGame Debug **0 warnings / 0 errors**; `studio_build.py --lint-only` **113/113 ALL PASS**; `ArtBaker --check` **OK** (`211841 B`, `91` assets, `743` frames, hash `4533672585429361959UL`); `golden check` **3/3 exact**; `soak` **21/21** (`33540 ms`); `Simpiens.Core.Tests` **461/461**; `./scripts/test-client-in-container.sh` **782/782** (`0` failed, `0` skipped, `0` steady-frame alloc bytes, `0` unintended baseline diffs).
