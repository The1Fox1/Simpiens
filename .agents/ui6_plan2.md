# Plan 2: UI6-2 — Map Discoverability, Alert Rail, Signal Chronicle & "Why?" Inspector

**Epic:** `Epic UI-6` (`docs/epics/epic-ui-6.md`)
**Branch:** `feat/ui-6`
**Complexity:** Possibly Complex (spans `Simpiens.Core` read-only cognition telemetry, `Simpiens.Presentation`, `Simpiens.Client`, zero-alloc hover picking, right-click menu, top-left alert rail, Chronicle filters, and container render verification)

---

## Steps

### Step 2.0: Persist Plan 2 & Update Focus `[Basic]`
- Save this stamped plan to `.agents/ui6_plan2.md` and update `.agents/curentfocus.txt` with `UI6-1` completed and `UI6-2` under way.

### Step 2.1: Map Hover Highlight, Cursor Cue & World Hover Tooltip `[Possibly Complex: zero-alloc WorldView/WorldScene + MonoGame parity]`
- Extend `WorldScene.Present` / `AddHover` to draw a soft hover ring (`HoverRingColor`) beneath hovered crawlers, creatures, stalls, stations, or building signs without allocating per frame.
- Track `WorldView.HoveredEntity` using `WorldPicker.TryPick` when not dragging or over UI.
- Add `MapHoverTexts.Describe` formatting plain-language tooltips for crawlers, creatures, stalls, stations, and buildings.
- Add `Tooltips.SetWorldTip(EntityId, string)` and wire hover tooltips + `MouseCursor.Hand` cursor cues into `PlayScreen.Update`.

### Step 2.2: Right-Click Contextual Quick-Action Menu `[Possibly Complex: CameraInput right-click vs drag + Gum popup + command dispatch]`
- Add clean right-click edge detection (`RightClicked`) to `CameraInput` without disturbing right-drag panning.
- Create `ContextMenuModel` (`Simpiens.Presentation/Dashboard/ContextMenuModel.cs`) offering context-sensitive quick actions for crawlers, creatures, stalls, stations, building signs, and charted/uncharted sectors, plus `DashboardModel.FocusSector`.
- Create `MapContextMenu` (`Simpiens.Client/Ui/MapContextMenu.cs`), wire in `DashboardView` & `PlayScreen`, and integrate Esc/outside-click dismissal.

### Step 2.3: Clickable Map-View Alert & Event Stack `[Possibly Complex: signal classification + top-left HUD rail]`
- Create `AlertModel` (`Simpiens.Presentation/Dashboard/AlertModel.cs`) classifying `Crisis`, `Warning`, and `Milestone` events from `Chronicle`, supporting click-to-pan or open-window routing, individual dismissal, and world-epoch resets.
- Create `AlertRail` (`Simpiens.Client/Ui/AlertRail.cs`) at top-left on the map view (`X = 16f, Y = HeaderBar.Height + 12f`), hidden on quiet startup ticks (`0` alerts) and Ledger view.

### Step 2.4: Signal-Tiered Filterable Chronicle & Gossip Deduplication `[Possibly Complex: SectorPanelModel + DashboardPanels UI]`
- Create `ChronicleCategories` (`Simpiens.Presentation/Dashboard/ChronicleCategories.cs`) defining `ChronicleFilter` (`All`, `Milestones`, `Combat`, `Economy`, `Guild`, `Social`) and `ChronicleTier`.
- Update `SectorPanelModel` to filter by category and collapse consecutive `CampfireGossip` / `CampfireCompanionship` runs on `All` into a single summary line.
- Add the 6 filter pills and tier-colored accent bars in `DashboardPanels` under `WHAT HAPPENED HERE`.

### Step 2.5: "Why?" Agent Inspector over `DecisionSummary` (`§3A #10b`) `[Possibly Complex: read-only telemetry + Mind tab + InspectorCard]`
- Store `AgentState.LastRankedDecision` in `Simpiens.Core` (read-only UI telemetry, zero sim/hash/save change).
- Add `PlanText.GoalName`, `PlanText.DecisionSource`, and `DecisionTexts.Build` formatting up to top-3 GOAP priorities and Tier-1 reflexes in player prose.
- Surface `WHY THIS GOAL` on `MindModel` / `DashboardPanels` (adjusting `MindListHeight` so 720p fits) and the compact one-line summary on `InspectorModel` / `InspectorCard`.

### Step 2.6: Tests, Verification & Commits `[Possibly Complex]`
- Add unit and `UiDriver` tests: `MapHoverAndContextMenuTests`, `AlertRailTests`, `ChronicleFilterTests`, `DecisionInspectorTests`.
- Verify `dotnet test dotnet/Simpiens.Core.Tests`, `golden check` (3/3), MonoGame build (0 warnings), `FrameAllocationTests` (0 bytes), and `scripts/test-client-in-container.sh` (100% pass after baseline inspect + commit).
- Commit Plan 2 code/tests/docs separately from `Baselines/*.png`, then hand back via `enter_plan_mode` for Plan 3 (`UI6-3`).
