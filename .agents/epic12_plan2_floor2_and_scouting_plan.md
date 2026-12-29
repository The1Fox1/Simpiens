# Epic 12 Plan 2 (D2) — Floor 2 ("The Sunken Galleries"), Tier-2 Ecosystem & Scouting

- **Complexity:** Possibly Complex (handcrafted Floor 2 Winding-Delve layout, `BitingChill` hazard + `WarmCloak`, 9 Tier-2 items + 5 recipes + `EconomyTuning.Floor2`, 3 Floor 2 creatures/boss, `Skill.Scouting` + 6 techniques + 2 callings + Guild Scout order; save format stays `20`)
- **Status:** DONE (2026-12-29) on branch `feat/epic12-descent` (from `b61dda79`, 1 PR at close of Epic 12).
- **Rules:** Follow `.agents/rules/no-legacy-shims.md` and `.agents/rules/complexity-grading.md`. Keep save format at `20` (`TradeStallData.GoodsCapacity = 48`, `ExpeditionRecord = 20B`, `SkillTable.Capacity = 16`).

---

## Steps

- **D2.0 Draft & stamp Plan 2 doc** `[Basic]`: create this plan doc and mark `D2` `IN PROGRESS` in `docs/epics/epic-12.md`.
- **D2.1 `BitingChill` hazard + 9 Tier-2 items + 5 recipes + `EconomyTuning.Floor2`** `[Possibly Complex: new hazard resistance, 9 items, 5 recipes, Floor 2 economy]`: add `HazardKind.BitingChill = 4`, `StatKind.ChillResistance = 26`, scars, `ItemType` `40..48` (`DarkstoneOre`, `PaleMoss`, `WarmCloak`, `DarkstoneBlade`, `DarkstonePlate`, `Warbow`, `GreaterDraught`, `ScoutingPrimer`, `WardenCore`), `RecipeBook` entries, `ItemTexts`, `EconomyTuning.Floor2`, `SupplyTuning.Floor2`, and merge Floor N trade goods (0 opening stock) in `SessionHost.Descent`.
- **D2.2 Floor 2 creatures (`CryptStalker`, `ObsidianGolem`, `WardenOfTheDeep`) + loot** `[Basic]`: add `CreatureKind` `6..8`, `CreatureLoot` tables `6..8`, and `CreatureCatalog` rows.
- **D2.3 `Skill.Scouting`, techniques, callings & Guild Scout order** `[Possibly Complex: 9th skill, techniques/callings, guild scout expedition]`: add `Skill.Scouting = 9`, `SkillUse.Scout = 7`, `TechniqueStat.Stealth = 13`, 6 techniques (`43..48`), `PartyRole.Scout = 5`, `Calling.Scout`/`Pathfinder`, `ScoutIntentHandler` scaling & practice, stealth/hazard scaling while scouting, `ExpeditionKind.Scout = 2` (1-2 member party), and `IGuildHost.ChartSector`.
- **D2.4 Handcrafted `Floor2Layout` ("The Sunken Galleries") & `FloorCatalog` registration** `[Possibly Complex: Winding-Delve multi-part layout]`: build `Floor2Layout.cs` (distinct stepped layout, scarcer free food, `BitingChill` zones, Tier-2 nodes, Floor 2 lairs & `WardenOfTheDeep` gate), register Floor 2 in `FloorCatalog`, update 5 layout allowlists, `SkillProofTests`, and `DescentRelocationTests`.
- **D2.5 Presentation hooks, `FloorTwoAndScoutingTests.cs`, verification & local commit** `[Possibly Complex: art completeness, golden/soak, Core & Client suites]`: add `ItemArt`, `Resource_DarkstoneVein`/`Resource_PaleMoss`, procedural `CreatureSprites`, `Fx_Chill_0..3`, `Badge_Scout`, extend `ArtCompletenessTests` to `Floor2Layout`, add `FloorTwoAndScoutingTests.cs` (6 scenarios), run builds/ArtBaker/art-pins/golden/soak/Core/Client checks, update docs, and commit locally (no push, no PR).

---

## Verification
- KNI build (`Simpiens.slnx`) & MonoGame build (`Simpiens.Desktop -p:UseMonoGame=true`): **0 warnings / 0 errors**.
- `Simpiens.ArtBaker --check`: **OK** (`187684 B`, `81` assets, hash `16736359335951582744UL`).
- `simpiens golden check`: **3/3 PASS** (re-recorded for 9-skill RNG shift).
- `simpiens soak`: **21/21 PASS**.
- `art-pins.txt`: **+153 insertions, 0 removed/changed lines**.
- `Simpiens.Core.Tests`: **459/459 PASS** (`0` failed, `0` skipped).
- Container `scripts/test-client-in-container.sh`: **773/773 PASS** (`0` failed, `0` alloc bytes; 18 shifted tick-based render baselines re-recorded, `render-iso-hurt-t11100-zoomed.png` replaced by `render-iso-hurt-t5400-zoomed.png`).
