# Epic SHELL: Entry Flow, Onboarding, Saves, Settings & Emergency Loan

- **Status**: COMPLETED (2026-12-28) — **Plan 1 (`SHL-1`)**, **Plan 2 (`SHL-2`)**, and **Plan 3 (`SHL-3` / `SHL-G`)** closed out on `feat/shell-core-saves` (unpushed local commits ready for review/PR; **440/440** Core, **766/766** clean container Client, **3/3** golden unchanged, **21/21** EconomySoak, save format `19`, **0** alloc bytes, **0** unintended baseline diffs, 7 720p captures visually inspected, KNI & MonoGame `0` warnings). Status is owned by [ROADMAP.md](../ROADMAP.md).
- **Track**: Track B + Session (`Milestone 6B: Pre-Alpha Productization & Visual Craft`, completing Milestone 6B before `Epic 12`).
- **Source**: [Critical Product, UX & Visual Polish Review](../reviews/game-critique-and-polish.md) (2026-12-15) and producer `/grill-me` design interview (2026-12-28).
- **Builds on**: `Epic UI-6` (Map view default, HeaderBar, Alert Rail, Economy/Expedition diagnostics, Minimap), `Epic ATMOSPHERE` (`SnapZoom`, `UiMotion`, 2D lightmap), `Epic AUDIO` (`ClientAudio`, `AudioSettings`, `F8` mute), `Epic LIFE-2` (`MorningCard`), `Epic ART` (completed Milestone 6B visual foundation), and `Epic PLACES` (F9 softened arrears).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Possibly Complex** as an epic (split into three `Possibly Complex` plans: `SHL-1`, `SHL-2`, `SHL-3`).

---

## 0. Producer Decisions (`D1`–`D13`, 2026-12-28)

All design choices were settled with the producer in the `/grill-me` interview:

| ID | Decision |
| :-: | :--- |
| **D1** | **Core boundary:** Include a Core Emergency Caravan Loan mechanic (save format `19`, ledger-conserved) alongside the client/session shell. Because loan commands are strictly player-invoked, `golden check` (3/3) and `EconomySoak` (21/21) remain unchanged. |
| **D2** | **Emergency Caravan Loan rules:** Accessible rescue line — eligible when `stall.InArrears` or `stall.TreasuryGold < 100g` with no active loan (max `1` active loan); borrows `200g` principal (`"CaravanLoan"` faucet) for `240g` total owed (`20%` flat interest, no compounding); immediately clears `InArrears` so the stall resumes normal buying; auto-garnished up to `60g` per caravan visit from treasury above `WorkingCapital` (`80g`) after food restock (`"LoanRepayment"` sink); optional `RepayLoan` early payoff command/button in the Merchant window. Adds `InfluenceCommandType.RequestLoan = 21`, `RepayLoan = 22` and `ChronicleEventType.LoanTaken = 68`, `LoanRepaid = 69`. |
| **D3** | **Title Screen backdrop:** Live isometric Floor 1 outpost diorama running gently behind the menu (Outpost Square framed in warm dusk hearthlight, HUD hidden, subtle dark stone vignette + Lantern & Stone title/menu column + quiet ambient hearth audio). |
| **D4** | **New Game setup & boot:** Lightweight New Game modal with optional Outpost Name (default `"Outpost"`, saved in `SessionSaveHeader.OutpostName`), World Seed (numeric or text hashed to `ulong` + Randomize button), Objectives Guide toggle, plus Debug-only Session selector. Desktop boots to Title Screen (`ClientOptions.StartAtTitle = true` in `Program.cs`, `false` default for tests) unless `--play`, `--seed`, `--session`, or `--ticks-per-frame` is passed. |
| **D5** | **Multi-slot saves & format `19` container:** Unlimited named manual saves + dedicated Quick Save (`F5`/`F9`) + rolling Autosaves; lightweight `SavePreview` block embedded right inside the format-`19` `.simsave` immediately after the 24-byte `SaveFile` header (single atomic file, fast header-only directory scan, zero `.meta` sidecars); `Continue` loads the most recent compatible save across all slot kinds; cross-seed loads inspect `Header.Seed`/`SessionId` first, restart `SimpiensGame` with the matching seed/session, and restore cleanly (keeping `SessionHost.CheckRestorable` mismatch refusal intact). |
| **D6** | **Autosaves & quit safety:** Rolling `3` autosaves (`autosave-1..3.simsave`), defaulting to Daily at Dawn (`06:00`, Day 2+), configurable in Settings (`Off` / `Daily Dawn` / `Every 2 Days` / `Caravan Visits`); Quit to Title / Quit to Desktop warns when unsaved progress exists, offering one-click `Save & Quit`. |
| **D7** | **Pause Menu & HeaderBar unification:** Full Pause Menu modal (`PauseMenuScreen` on `ScreenStack`, `AdvancesWorld = false`, `Covers = false`) opened by `Esc` when idle or clicking `HeaderBar.MenuButton`: `Resume`, `Save Game`, `Load Game`, `Settings`, `Key Help`, `Quit to Title`, `Quit to Desktop`. Retire the cramped `HeaderBar.Menu` dropdown; Window Size + Audio move to Settings; retain `F5`/`F9` quick save/load and `F8` mute hotkeys. |
| **D8** | **Onboarding & Patron's Objectives:** Collapsible top-right Map-HUD Objectives card (`6` milestones derived purely from live world state — Watch a Trade, Chart the Frontier, Tune Stall Prices, Build a Workshop, Form Your Guild, Clear a Lair & Face the Gatekeeper — clickable to open the relevant window/focus, dismissible & re-openable in Settings) PLUS a brief dismissible Day-1 `"Welcome, Patron"` card on fresh New Games explaining indirect control (`ClientOptions.ObjectivesGuide = false` default, `true` in `Program.cs`). |
| **D9** | **UI Scale:** Gum canvas-zoom presets (`100%`, `115%`, `125%`, `150%`) via Gum `Renderer.Camera.Zoom` + adjusted canvas dimensions (leveraging `ClientCursor.XRespectingGumZoomAndBounds`), clamped safely at small windows so nothing clips at `1280×720`. |
| **D10** | **4-Tab Settings modal (`Display` / `Audio` / `Gameplay` / `Controls`):** Accessible from both Title Screen and Pause Menu:<br>• `Display`: Window sizes (`1280×720`, `1600×900`, `1920×1080`, `2560×1440`), Borderless Fullscreen, UI Scale (`100%/115%/125%/150%`), Crisp Pixel Zoom (`SnapZoom`), UI Motion (`UiMotion`).<br>• `Audio`: Master / Ambient / SFX / UI sliders, Mute (`F8`), Mute When Unfocused.<br>• `Gameplay`: Camera Pan Speed (`50%`–`200%`), Edge Scroll (default **Off**), Autosave Cadence (`Off / Daily Dawn / Every 2 Days / Caravan Visits`), Pause on Crisis (default **On** for `AlertSeverity.Crisis` with visible HUD indicator), Objectives Guide toggle, Dawn Morning Card toggle.<br>• `Controls`: Key rebinding. |
| **D11** | **Key rebinding & F1 Key Help:** Primary + Secondary key slots per player action (preserving WASD+Arrows, Space+P, Tab+L), `Escape` cancels capture, binding a used key reassigns it with an inline notice, `Reset to Defaults`, persisted in `settings.txt`. `F5`/`F9` become Quick Save / Quick Load (Debug `DemoCutscene` moves to `F10`). `F1` `KeyHelpOverlay` stays a quick read-only reference synced to live bindings with an `"Edit in Settings"` button. |
| **D12** | **Arrears UI & copy fix:** Fix stale `MerchantModel` arrears copy (`"in arrears: not buying salvage"` → accurate export-only buying copy), add urgent Merchant Loan & Arrears Recovery banner with loan eligibility/balance/installment info, `Borrow 200g` / `Repay Early` buttons, and recovery tips. |
| **D13** | **Plan breakdown:** `3` focused `Possibly Complex` plans (`SHL-1`, `SHL-2`, `SHL-3`). |

---

## 1. User Stories

| # | As a player, I want… | So that… | Milestone |
| :-: | :--- | :--- | :-: |
| 1 | to take an emergency caravan loan when my stall falls into arrears or runs dangerously low on gold (and repay it automatically or early) | a cash crunch is a tense strategic decision rather than a silent dead end | `SHL-1`, `SHL-3` |
| 2 | named manual saves, quick saves (`F5`/`F9`), and rolling autosaves with rich previews (day, time, gold, crawlers, guild, breach status) | I can manage multiple runs and safely recover from bad turns | `SHL-1`, `SHL-2` |
| 3 | a Title Screen framed by the live isometric outpost with `Continue`, `New Game`, `Load Game`, `Settings`, and `Quit` | launching Simpiens feels like opening a real game | `SHL-2` |
| 4 | a New Game modal where I can name my outpost and enter or randomize a world seed | I can start fresh worlds deliberately instead of landing straight on the default seed | `SHL-2` |
| 5 | a clean Pause Menu on `Esc` with unsaved-progress quit protection | I never accidentally drop progress and have one clear home for session controls | `SHL-2` |
| 6 | a 4-tab Settings modal (`Display`, `Audio`, `Gameplay`, `Controls`) with UI Scale, camera speed, edge scroll, autosave cadence, pause-on-crisis, audio mix, and dual-slot key rebinding | I can tune comfort, readability, and controls and have them persist across launches | `SHL-3` |
| 7 | a Day-1 Welcome card and a collapsible, clickable 6-milestone Patron's Objectives guide | I immediately grasp indirect control and what to try first without a blocking tutorial | `SHL-3` |
| 8 | end-to-end automated verification across both Core loan/persistence invariants and the full client shell flow | Milestone 6B finishes clean and ready for `Epic 12` | `SHL-1`, `SHL-3` |

---

## 2. Milestones & Complexity Stamps

| Milestone | Scope | Gate | Complexity |
| :--- | :--- | :--- | :--- |
| **SHL-1** (Plan 1) | **Core Emergency Loan, Format `19` & Multi-Slot Persistence:** `LoanTuning`, `Market` loan state, `RequestLoan`/`RepayLoan` commands (`21`/`22`), caravan garnishment past `WorkingCapital`, `CaravanLoan`/`LoanRepayment` ledger flows, `LoanTaken`/`LoanRepaid` chronicle events (`68`/`69`), Merchant arrears copy fix; `SessionSaveHeader` format `19` + `SavePreview` container + fast `SaveFile.TryReadPreview`; multi-slot `SaveGameService` (named manual, quick, rolling-3 autosave, list/delete/latest); `ClientSettings` & `KeyBindings` serialization; `InputAction.QuickSave`/`QuickLoad` (`F5`/`F9`, Debug `DemoCutscene` → `F10`). | `CaravanLoanValidator`, `ShellSaveValidator`, `CaravanLoanScenarioTests`, `ClientSettingsTests`, `golden check` 3/3 unchanged, `soak` 21/21, KNI & MonoGame 0 warnings, container Client clean | **Possibly Complex** (save format bump to `19`, new Core commands, settings schema) |
| **SHL-2** (Plan 2) | **Title Screen, New Game, Pause Menu, Save/Load Browser & Autosaves:** Live Floor 1 isometric diorama `TitleScreen` on `ScreenStack` (`StartAtTitle`, CLI bypass flags); `NewGameModal` (outpost name, seed/hash/randomize, objectives toggle, Debug session picker); `PauseMenuScreen` replacing the cramped `HeaderBar.Menu` dropdown; `SaveLoadModal` (save naming, overwrite confirm, delete, preview cards, cross-seed restart-and-load); rolling 3-slot autosave scheduler wired to `ClientSettings`; unsaved-progress dirty tracking & `Save & Quit` prompt. | Unit + `UiDriver` / offscreen screen-stack tests, cross-seed load test, `FrameAllocationTests` 0 alloc bytes, KNI & MonoGame 0 warnings, container renders inspected | **Possibly Complex** (multi-screen flow, session restart/load coordination, UI layout) |
| **SHL-3** (Plan 3) | **4-Tab Settings, UI Scale, Key Rebinding, Objectives Guide, Arrears UI & `SHL-G` Gate:** `SettingsModal` (`Display` / `Audio` / `Gameplay` / `Controls`); Gum canvas-zoom UI Scale (`100%/115%/125%/150%` clamped for 720p); camera pan speed & edge scroll; `PauseOnCrisis` alert hook with HUD indicator; dual-slot key rebinding with conflict reassignment, `Escape` cancel, `Reset to Defaults`, and `F1` `KeyHelpOverlay` `"Edit in Settings"` link; Day-1 `"Welcome, Patron"` card + collapsible 6-milestone `ObjectivesModel`/`ObjectivesView`; Merchant Loan & Arrears Recovery banner (`Borrow 200g` / `Repay Early`); **`SHL-G` live client gate**. | Full `ShellClientGateTests`, `golden check` 3/3 unchanged, `soak` 21/21, Core + clean container Client suites green, KNI & MonoGame 0 warnings, doc close-out | **Possibly Complex** (Gum canvas scaling, key capture UX, cross-view integration) |

---

## 3. Core & Persistence Architecture Summary

- **Emergency Caravan Loan (`SHL-1`):**
  - Strictly player-invoked through typed commands (`InfluenceCommandType.RequestLoan = 21`, `RepayLoan = 22`) drained on tick boundaries (`ROADMAP §1A.1`).
  - Ledger conservation invariant preserved: `CaravanLoan` (`+200g` faucet) and `LoanRepayment` (sink) track every borrowed and repaid gold piece so `actualTotal == faucets - sinks` holds at all times (`discrepancy == 0`).
  - The `40g` flat interest (`240g` owed on `200g` principal) leaves the economy via `LoanRepayment` as the caravan collects it, keeping the monetary invariant exact.
  - Because no autonomous crawler or scripted player in existing scenarios invokes `RequestLoan`, all `golden check` hashes and `EconomySoak` bands remain unchanged.
- **Format `19` Self-Contained Save Container (`SHL-1`):**
  - Keeps the existing `24`-byte fixed header (`"SIMPSAVE"`, `FormatVersion`, `PayloadLength`, FNV-1a `Checksum`).
  - Payload becomes `[4B PreviewLength] [SavePreview MemoryPack bytes] [SessionSave MemoryPack bytes]`.
  - Directory scans (`ListSaves`, `Continue`) read only `28 + PreviewLength` bytes per file without deserializing full crawler/chronicle graphs.
  - `SessionHost.Capture()` stamps `SavedUtcTicks = 0` for determinism (capturing the same tick twice stays byte-identical); `SaveGameService` populates wall-clock `SavedUtcTicks` only when writing a file to disk.
- **Multiplayer Readiness (`§1A.1`):**
  - `TitleScreen`, `PauseMenuScreen`, `SettingsModal`, `SaveLoadModal`, and `ObjectivesModel` live strictly in `Simpiens.Presentation` and `Simpiens.Client`.
  - Loan actions, save/load requests, and host restarts travel exclusively via typed `InfluenceEvent`s and `HostCommand`s.

---

## 4. Definition of Done

1. **Core Loan & Format `19` Persistence (`SHL-1`):** `CaravanLoanValidator`, `ShellSaveValidator`, `CaravanLoanScenarioTests`, and `ClientSettingsTests` pass with `0` ledger discrepancy, byte-identical mid-loan save/load, and fast preview scanning.
2. **Entry Flow & Session Management (`SHL-2`):** Live isometric Title Screen, New Game modal, Pause Menu, multi-slot Save/Load browser (incl. cross-seed load), rolling-3 autosaves, and unsaved-progress quit warning all work end-to-end under automated offscreen client tests.
3. **Settings, Onboarding & Arrears UI (`SHL-3` / `SHL-G`):** 4-tab Settings modal persists across restarts; UI Scale clamps safely at `1280×720`; dual-slot key rebinding handles conflicts and `Escape` cancel; Day-1 Welcome card and 6-milestone Objectives guide derive live state; Merchant loan/arrears banner drives `RequestLoan`/`RepayLoan` commands cleanly.
4. **Invariants & Parity:**
   - `dotnet run --project dotnet/Simpiens.Host -- golden check --baseline Baselines/golden-world-hash.txt` passes **3/3 exact unchanged**.
   - `dotnet run --project dotnet/Simpiens.Host -- soak` passes **21/21**.
   - `dotnet build dotnet/Simpiens.slnx` and `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` compile with **0 warnings, 0 errors**.
   - `scripts/test-client-in-container.sh` passes cleanly with visually inspected render baselines and **0** steady-frame allocation bytes (`AllocationCheck`).
   - `SessionSaveHeader.CurrentFormatVersion == 19`.
5. **Docs Reconciled:** `docs/ROADMAP.md` updated first, then this spec (`COMPLETED`), `AGENTS.md`, `.agents/curentfocus.txt`, and `.agents/architecture_history.md`, followed by `AtlasExporterTests` 2/2.

---

## 5. Out of Scope / Deferred

- **Competing AI-priced businesses & deeper debt collection** → `ROADMAP §3B` (later economy epic / Prototype balance pass).
- **Floor 2+ descent, campaign victory summary & Hall of Legends** → `Epic 12` (Milestone 7).
- **Dedicated Title Screen key illustration** → deferred (producer chose live isometric outpost diorama, `D3`).
- **Native multi-resolution re-baked font families for UI Scale** → deferred (producer chose Gum canvas-zoom presets, `D9`).
- **Android / iOS touch shell & mobile screen sizes** → `Epic CLIENT` M4–M6 (Post-MVP Mobile).
