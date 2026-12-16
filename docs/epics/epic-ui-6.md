# Epic UI-6: Clarity, Alerts & Interface Hygiene

- **Status**: COMPLETED (2026-12-15) on `feat/ui-6`. All three milestones (`UI6-1`, `UI6-2`, `UI6-3` + `UI6-G` / `Epic UI-Beta B6` gate) verified and committed; ready for producer review / play session. Status is owned by [ROADMAP.md](../ROADMAP.md).
- **Track**: Track B: UI / UX & Player Interface (Milestone 6A: Playability & Atmosphere Pass).
- **Source**: [Critical Product, UX & Visual Polish Review](../reviews/game-critique-and-polish.md) (2026-12-15), accepted by the producer ("I accept this restructure. Update roadmap, write up the first epic specs and then begin working autonomously for the whole first epic").
- **Absorbs**: [Epic UI-Beta](epic-ui-beta.md) **B6** (live client gate for crawler identity and the interface pass) and [ROADMAP §3A #10b](../ROADMAP.md) (`"Why?"` agent inspector over `DecisionSummary`).
- **Builds on**: `Epic UI-Beta` (bodies, portraits, dossier, inspector, Lantern & Stone), `Epic 10` (guild, workshops, combat), `Epic 11` (techniques, epithets, scars, named creatures, masterpieces), `Epic LIFE-1` (mind, mood, today log), `Epic PLACES` (buildings, beauty, businesses).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Possibly Complex** as an epic (client UI, presentation models, hover/alert/diagnostic surfacing; zero core simulation behaviour changes or save format bumps).

---

## 0. Producer Intent & Scope Boundaries

Simpiens already simulates deep emergent drama (nemesis beasts, grief masterpieces, crawler deaths, wage asks, breakdowns, mood stacks, GOAP priorities, innkeeper businesses) and rich economic interactions, yet the live client opens into a 3-column text ledger covering the map, omits audio/hover cues, buries major events under campfire-rumor chatter, leaks raw enum names and engine jargon, and hides economic P&L and price/bounty diagnostics.

This epic closes that gap in three milestones **without changing core simulation behaviour, golden world hashes, or the save file format**:
1. **Views read, never write:** All UI/presentation state stays in `Simpiens.Presentation` and `Simpiens.Client`. Any action dispatched to the simulation goes exclusively through `PlayerInterventionService` (`InfluenceEvent`) or `HostCommandQueue`.
2. **Core changes strictly read-only / copy-only:** Core simulation behaviour (`golden check` 3/3) and `SessionSaveHeader.CurrentFormatVersion` MUST NOT change. Minor prose fixes in `TemplateNarrativeFormatter` / `GuildRules` / `WorkshopRules` / `TechniqueTable` (pronoun/copy cleanup) and read-only telemetry counters if needed must preserve deterministic simulation ticks and hashes.
3. **Zero warnings & MonoGame parity:** Every build and `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` compiles with 0 warnings.

---

## 1. User Stories

| # | As a player, I want… | So that… | Milestone |
| :-: | :--- | :--- | :-: |
| 1 | the game to open on the isometric outpost map rather than a full-screen spreadsheet | I immediately see a living dungeon outpost instead of a developer dashboard | `UI6-1` |
| 2 | Spacebar to pause/resume and single-key shortcuts for every main window (`M/B/G/R/H/F/L`) plus a `Buildings` header button | I can play fluidly with muscle memory and discover buildings directly | `UI6-1` |
| 3 | clean in-world prose, human enum labels, `"they/their"` pronouns, unclipped speech bubbles, tidy Guild cards, a roomy Dossier `Bonds` tab, and grouped Workshop tabs | the interface reads like a finished game rather than a debug harness | `UI6-1` |
| 4 | hover highlights, pointer cursor cues, hover tooltips, and right-click context actions on map entities, stalls, stations, and signs | I know what on the map is interactive and can act without hunting menus | `UI6-2` |
| 5 | a clickable Map-view Alert Rail and a signal-tiered, filterable Chronicle | deaths, nemeses, masterpieces, and wage demands reach me immediately while routine gossip stays calm | `UI6-2` |
| 6 | to see *why* a crawler chose their current goal (`DecisionSummary` top priorities) | autonomous behaviour feels legible rather than arbitrary | `UI6-2` |
| 7 | a daily P&L breakdown, caravan countdown + wage forecast, price/bounty rejection hints, expedition readiness summary, and a compact Minimap | indirect control is a transparent strategy game rather than guesswork | `UI6-3` |
| 8 | live client verification of crawler identity, portraits, alerts, and diagnostics (`UI6-G` / `UI-Beta B6`) | the full UI layer is proven end-to-end on the real outpost | `UI6-3` |

---

## 2. Milestones & Complexity Stamps

| Milestone | Scope | Gate | Complexity |
| :--- | :--- | :--- | :--- |
| **UI6-1** (Plan 1) | **Hygiene, Controls, Copy & Window Polish:** Default `PanelsVisible = false`; Spacebar pause + `M/B/G/R/H/F/L` hotkeys; `Buildings` button + `UiKit.Building` glyph fitting at 1280px; fix raw enums (`GatherResource`, `ScoutSector`, `IronOre`), dev jargon (`directive's site`, `psychological telemetry`, `(None)`, `(Idle)`, `0g` innkeeper), `"it/its"` → `"they/their"`; auto-height dynamic speech bubbles; Guild roster column spacing & ellipsis; Dossier 4th `Bonds` tab; grouped Workshop tabs (`Workshops`, `Training Yard`, `Tavern`). | `dotnet test`, `golden check` 3/3 unchanged, MonoGame 0 warnings, art pins + container renders exact | **Possibly Complex** |
| **UI6-2** (Plan 2) | **Map Discoverability, Alert Rail, Signal Chronicle & `"Why?"` Inspector:** Map hover highlight ring/tint + cursor cue + world hover tooltip for crawlers, creatures, stalls, stations, and building signs; right-click contextual quick-action menu (scout sector, hunt lair, follow/dossier/recruit crawler, open stall/station/building); clickable Map-view Alert & Event Stack (Crisis / Warning / Milestone, click-to-pan or open window); signal-tiered filterable Chronicle (`All / Milestones / Combat / Economy / Guild / Social`) deduplicating routine gossip; `DecisionSummary` top motives in Mind tab & Inspector (`§3A #10b`). | Unit + UI driver tests, `FrameTimeGateTests` budget holds, `golden check` 3/3, container renders exact | **Possibly Complex** |
| **UI6-3** (Plan 3) | **Economy & Expedition Diagnostics, Minimap & Gate:** Daily P&L cashflow ledger & caravan countdown + wage forecast in Header/Stall; stall price-acceptance/rejection hints & unclaimed bounty diagnostic hints; expedition readiness summary (hazard protection & armed coverage vs target danger); compact corner Minimap (explored rooms, active fights, party & caravan markers, click-to-pan); **UI6-G / UI-Beta B6** live client test proving crawler looks, portraits, map inspector, alerts, and diagnostics on the real outpost; close out `UI-Beta B6` and `UI-6`. | Live client gate (`UI6-G` / `B6`), `FrameTimeGateTests`, `dotnet test`, `golden check` 3/3, MonoGame 0 warnings, container renders exact | **Possibly Complex** |

---

## 3. Definition of Done

1. **Mechanism & UI Tests:** Every new model, formatting helper, alert rule, diagnostic hint, context menu, minimap projection, and window control has automated unit and `UiDriver` tests in `Simpiens.Client.Tests`.
2. **Live Client Gate (`UI6-G` / `Epic UI-Beta B6`):** A live client test running on the real `OutpostSession` (nothing injected) proves:
   - The game starts in Map view with the HeaderBar (including `Buildings`) fitting cleanly across all offered window sizes (`1280×720`, `1920×1080`, `2240×1260`).
   - Crawlers and arriving drifters display bodies and Hearthlight portraits matching their saved `CrawlerLook` and live mood.
   - Hovering/clicking/right-clicking map entities and signs works; clicking an Alert pans to the event; `DecisionSummary` motives display on a crawler; P&L, caravan countdown, and expedition readiness update live.
3. **Invariants & Parity:**
   - `dotnet run --project dotnet/Simpiens.Host -- golden check` passes **3/3 unchanged**.
   - `SessionSaveHeader.CurrentFormatVersion` is **unchanged** (format 17).
   - `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` compiles with **0 warnings**.
   - `scripts/test-client-in-container.sh` passes **100% exact** after intentional render/art-pin re-records.
   - `FrameTimeGateTests` passes within budget.
4. **Docs Reconciled:** `docs/ROADMAP.md` updated first, then this spec (`COMPLETED`, folding `UI-Beta B6` and `§3A #10b` closed), then `.agents/curentfocus.txt` and `.agents/architecture_history.md`.

---

## 4. Out of Scope (Owned by Later Epics)

- Audio & sound effects → `Epic AUDIO`
- 2D multiplicative lightmap, hit-flash/particles, crisp zoom shader, plank/fog visuals → `Epic ATMOSPHERE`
- Title screen, multi-slot named saves, autosaves, onboarding checklist, settings panel → `Epic SHELL`
- PNG/Aseprite art pipeline, `32×32`+ hero sprites, directional crawler animations, auto-tiled walls → `Epic ART` (`Epic CLIENT M7`)
- Hand-authored multi-variant chronicle phrasing / MCP LLM narrator → `Epic N` (or `UI6-2` only deduplicates/tiers existing events)

---

## 5. Delivery & Verification Summary (2026-12-15, `feat/ui-6`)

- **Plan 1 (`UI6-1`)** — Commits `f6fcf51d`, `f117a0a2` (`Ui_Building` art pin), `14181f5e` (container baselines):
  - Default `PanelsVisible = false` (opens directly on the isometric Outpost Map view); `Space` pause/resume + `M/B/G/R/H/F/L` shortcuts + `Buildings` button (`UiKit.Building` glyph) fitting `1280×720`, `1920×1080`, `2240×1260`.
  - Eliminated raw enum/jargon leaks (`GatherResource`, `ScoutSector`, `IronOre`, `(None)`, `(Idle)`, `directive's site`, `psychological telemetry`, `0g` innkeeper copy, `"it/its"` → `"they/their"`).
  - Auto-height dynamic speech bubbles, tidy Guild roster cards, Dossier 4th `Bonds` tab, and grouped Workshop tabs (`Workshops`, `Training Yard`, `Tavern`).
- **Plan 2 (`UI6-2`)** — Commits `a95a8b7d`, `83619090` (container baselines):
  - Map hover highlight ring/tint, pointer cursor cue, and rich hover tooltips across crawlers, creatures, stalls, stations, and building signs.
  - Right-click contextual action menu on the map (scout sector, hunt lair, follow/dossier/recruit crawler, open stall/station/building).
  - Clickable Map-view Alert Rail (Crisis / Warning / Milestone) and signal-tiered filterable Chronicle (`All / Milestones / Combat / Economy / Guild / Social`) deduplicating routine gossip.
  - Surfaced `DecisionSummary` top motives in the Dossier Mind tab and Map Inspector (`Why:` line), closing [ROADMAP §3A #10b](../ROADMAP.md).
- **Plan 3 (`UI6-3` & `UI6-G` / `UI-Beta B6`)** — Commits `1d5e8508`, `e200c181` (container baselines):
  - `EconomyLedgerModel`: daily P&L breakdown, caravan countdown (`NextCaravanTicks`), and next-visit upkeep + wage forecast in Header tooltip and Stall window.
  - Real-time item price acceptance/rejection verdicts beside merchant slider rows (`Fair`, `sell`, `buy` signals) and bounty board rejection diagnostics (uncharted sector, low reward, unarmoured hazard, missing armed/bold hunters).
  - Non-mutating expedition readiness preview (`GuildRules.PlanArms` / `PlanOutfit` against a stall copy vs living foes and hazard kind).
  - Compact corner Minimap (`MinimapModel` / `MinimapView`) with explored/shrouded/facility/hazard rooms, pooled crawler/party/fight/caravan markers, camera viewport box, and click-to-pan.
  - `LiveClientGateTests` verifying the full UI-6 and [Epic UI-Beta B6](epic-ui-beta.md) live client gate end-to-end on the real `OutpostSession`.
- **Verified at close-out:** `scripts/test-client-in-container.sh` **676/676** passed; `dotnet test dotnet/Simpiens.Core.Tests` **402/402** passed; `dotnet run --project dotnet/Simpiens.Host -- golden check` **3/3** exact match; `SessionSaveHeader.CurrentFormatVersion` unchanged (**17**); `dotnet build dotnet/Simpiens.slnx` and `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` **0 warnings, 0 errors**.
