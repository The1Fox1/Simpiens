# Plan 1: UI6-1 — Hygiene, Controls, Copy & Window Polish

**Epic:** `Epic UI-6` (`docs/epics/epic-ui-6.md`)
**Branch:** `feat/ui-6`
**Complexity:** Possibly Complex (spans `Simpiens.Presentation`, `Simpiens.Client`, minor prose in `Simpiens.Core`, `HeaderBar` layout fit at 1280px, Dossier tabs, and container render re-records; zero core behaviour or save-format changes)

---

## Steps

### Step 1.1: Default startup view to Map (`PanelsVisible = false`) `[Possibly Complex]`
- Set `DashboardModel.PanelsVisible` default to `false` so launching the game lands on the isometric outpost map instead of the 3-column Ledger.
- Audit and update `Simpiens.Client.Tests` (`DashboardPanelsTests`, `HudTests`, `BountyBoardTests`, `MerchantWindowTests`, `StationWindowTests`, `BuildingWindowTests`, `GuildWindowTests`, `DossierFitTests`, `DossierPortraitTests`, `FloorListTests`, `InspectorTests`, `InterfacePassTests`, `IsometricRenderTests`, etc.) so Map tests assert Map default and Ledger/Dossier tests explicitly open `PanelsVisible = true`.

### Step 1.2: Controls, Hotkeys & `Buildings` Button in HeaderBar `[Possibly Complex]`
- `UiKit.Building` glyph in `Simpiens.Presentation/Art/UiKit.cs`.
- Append `OpenMerchant`, `OpenBounties`, `OpenGuild`, `OpenWorkshop`, `OpenBuildings`, `FollowSelected` to `InputAction` and map in `KeyInput`.
- Rebind `Keys.Space` to `InputAction.Pause` (keeping `P` for pause, `Enter` for advance, and allowing `PausePressed` or `AdvancePressed` in `CutsceneScreen` to advance cutscenes).
- Add `L` (`TogglePanels`), `M` (`OpenMerchant`), `B` (`OpenBounties`), `G` (`OpenGuild`), `R` (`OpenWorkshop`), `H` (`OpenBuildings`), `F` (`FollowSelected`).
- Add `DashboardModel.ToggleBuildings()`, `HeaderBar.BuildingsButton`, wire in `DashboardView` & `PlayScreen`, tighten `HeaderBar` spacing so all 5 window buttons clear at `1280×720`, `1920×1080`, `2240×1260`.
- Update `KeyHelpOverlay` and `PlayScreen` tooltips (including Esc closing `KeyHelpOverlay` first).

### Step 1.3: Copy, Raw Enums, Dev Jargon & Pronouns Cleanup `[Basic]`
- `BountyBoardWindow`: human display labels for `BountyType` and `ItemTexts.Of(item).MerchantName` for gather items; `BountyBoardModel`: `ItemTexts` in `ToRow`.
- `PlanText` & `DossierModel`: remove `(None)`, `(Idle)`, `Going to a directive's site`, `psychological & biological telemetry`, and `"it/its"` pronouns for crawlers.
- `TemplateNarrativeFormatter`, `GuildRules`, `WorkshopRules`, `TechniqueTable`, `DashboardPanels`: replace `"it/its"` with `"they/their"` and avoid logging `0g a visit` for self-employed shopkeepers (`ArtisanHired` with `ExtraData == 0`).

### Step 1.4: Layout & Window Ergonomics Fixes `[Possibly Complex]`
- `CutsceneTextBox` & `DynamicSceneView`: auto-fit bubble height to measured wrapped dialogue text so multi-line lines never clip.
- `GuildWindow`: widen slightly (`1000f`), expand `StandingX` (`316f`), add clean `"..."` truncation for `Doing` so text never slices mid-word against `Health`.
- `DashboardPanels`: move `FEELINGS` into a 4th Dossier tab (`Bonds`), freeing space on `Crawler` and giving relationships full list height (`310f`).
- `StationModel` & `StationWindow`: group station tabs by `StationGroup` (`Workshops`, `Training Yard`, `Tavern` / `Businesses`) in a 2-row selector (`Group` row + `Stations in Group` row) and auto-select the active group on `Open(index)` / `Show(index)`.

### Step 1.5: Verification & Re-records `[Possibly Complex]`
- `dotnet test dotnet/Simpiens.slnx`
- Record art pins (`SIMPIENS_RECORD_ART=1 dotnet test dotnet/Simpiens.Client.Tests --filter ArtPinTests`) in its own commit.
- `dotnet run --project dotnet/Simpiens.Host -- golden check` (3/3 unchanged).
- `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` (0 warnings).
- `scripts/test-client-in-container.sh --record`, inspect changed renders, commit baselines in their own commit, and confirm `scripts/test-client-in-container.sh` passes exact.
- Hand back via `enter_plan_mode` for Plan 2 (`UI6-2`).
