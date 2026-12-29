# Milestone 6B Stabilization & Pre-Descent Hardening Plan

- **Complexity:** Possibly Complex (cross-epic hardening across Core, Presentation, Client, and ArtBaker; zero save-format bumps; prepares `main` for `Epic 12: The Descent`)
- **Status:** DONE (2026-12-28) on branch `fix/milestone-6b-stabilization` (cut from `main` `3ee32da7`; local commits only, unpushed, no PR).
- **Scope constraint:** Commit cleanly in logical phases on `fix/milestone-6b-stabilization`. Do **not** push or open a PR until requested.

---

## Step 0 — Branch, Audit Artifact & Plan
**Complexity:** Basic

- **S0.1 Branch, audit artifact & stamped plan** `[Basic]`: create `fix/milestone-6b-stabilization`, write `milestone-6b-audit.md` artifact, and write this stamped plan.

## Phase 1 — Core Determinism, Leaks, `F15`/`F10`, Persistence & Multi-Floor Groundwork
**Complexity:** Possibly Complex (Core cognition/locomotion/persistence fixes; may re-record golden hashes)

- **S1.1 Ceilings & zero-behaviour-change leaks** `[Basic]`: raise `ThoughtTable.Capacity` `64 -> 128`; return all 9 missing pooled `PathResponse`s in `SimulationManager.CompleteIntent`; clear `_shots`/`_swings`/`_blows` in `CreatureService.Reset()`; decouple `OutpostSession.Populate` from static `Floor1Layout` constants; harden `SaveFile.TryReadPreview` & `SaveGameService` (`volatile _isSaving`, `DeleteSave` guard, `File.Move(overwrite: true)`, `ResolveManualSlug`, Windows reserved names); fix `UpkeepUnpaid` & `LoanTaken`/`LoanRepaid` formatter copy; conditionally mix loan fields in `WorldStateHash`.
- **S1.2 Authoritative Core bug fixes (`LIFE-2/3`, `F15`, `F10`)** `[Possibly Complex: behaviour fixes in cognition, aspirations, gifts, locomotion]`: deterministic `FindMissingTasteGoodForWarmPeer`; exclude satisfied `BuildAFortune`/`FindACompanion`; zero-alloc `ComputeProgress` + `MasterACraft` max; alive checks in `BestCompanionScore` & `TryGiftFriend`; petition expiry/gap/wage/`PostHunt`/`RestockPersonalGood` fixes; newcomer arrival tick; `GiveGiftAction` unreachable fallback; `GiveGiftIntentHandler` `EvaluatePair`-before-keepsake & `IsPartnerOrCourting`; nocturnal `1.5×` leash in `InDanger` (respecting `!Creatures.IsSafeHub`); `F15` investigated and kept as un-gated stress-test watch (`3/23`; preempting `SleepAtBunkIntent` with `EatCarriedFoodIntent` disrupts bunk claims/healing — deferred to an in-bunk mechanism if needed); `F10` 3rd-reversal `FlowTurns` guard (`RecentReversals >= 2`, `IdleSteps <= 5`) in `Locomotion`.
- **S1.3 Core regression tests, probes & commit** `[Possibly Complex: verify F15/F10 probes and golden hashes]`: targeted tests, KNI/MonoGame builds, `golden check`, `soak`, `Simpiens.Core.Tests`, `MeasureUnderArmedClearsOnTheGateSeeds`, commit Phase 1 (and dedicated golden commit if hashes shift).

## Phase 2 — Epic SHELL & LIFE-2/3 Client/Presentation Stabilization
**Complexity:** Possibly Complex (multi-screen input gating, Gum UI scale coordinates, async save safety)

- **S2.1 Epic SHELL fixes** `[Possibly Complex: cross-seed pre-validation, UI scale coordinates, async Save & Quit]`: validate full save before `Restart` in `LoadSaveFileNow`; pause & gate `PlayScreen` on `AnySharedModalOpen` / `Help.EditRequested`; fix `115–150%` UI scale in `MinimapView`, `DynamicSceneView`, `CutsceneScreen`, `PortraitAtlas.Fit`, `TitleScreen`; async `LastSaveSucceeded` + `MarkSaved` after disk success + unconditional `Saves.Poll()`; `TitleScreen.Open` overlay hiding + resume diorama; preserve window size/fullscreen on `Restart`; `Title.RefreshContinue()` on delete; `KeyBindings.BindSlot` in-place clear & `ResetToDefaults()` in `Compose`; `SettingsModal` modifier filter, Clear cancel, resize `_uiScaleNote`, debounced pan speed, `ClientSettings.Save` guards; `F9` cross-seed routing & `IRawKeySource` cast; `KeyHelpOverlay` `D0-D9` & `Close` wording; `AutosaveScheduler.Reset`; `SaveLoadModal` slug/date/pagination/copy; `WelcomeCardView` Hide Objectives persistence.
- **S2.2 LIFE-2/3 Presentation & UI fixes + baked-glyph guard** `[Possibly Complex: alert model, caravan UX, baked-glyph test]`: remove all U+2014 em-dashes from UI copy and assert baked glyphs in `UiTextTests`; `AlertModel` full-buffer crisis tracking + petition Mind-tab routing; `InspectorCard` wrap + `F` Caravan follow + `CaravanPick` context menu + epoch cache; `DossierModel` dead/departed peer names; `MorningCardModel` reset/00–05:59 init/`AspirationFulfilled` priority & `ChronicleCategories`.
- **S2.3 Build & commit Phase 2** `[Basic]`: KNI & MonoGame `0` warnings, commit Phase 2.

## Phase 3 — Epic ART Bugfixes & Epic 12 Floor-2 Scaling Ceiling Removal
**Complexity:** Possibly Complex (atlas split, ZLib determinism, emissive sync, z-order)

- **S3.1 Epic 12 scaling ceilings** `[Possibly Complex: PortraitAtlas CreatureTexture split & dynamic caps]`: split creature cards off `PortraitAtlas.Texture` onto dynamic `CreatureTexture`; dynamically size `WorldScene` `_hazards`/`_landmarks`/`_furniture`/`_decor`; monotonically widen `AtlasLayout.Pack` up to `2048`; register creatures from `CreatureCatalog.All` & derive `AddBossBar` height from sprite; read `def.Sheet` in `BakedArtOverlays`. (**Decision:** deferred `DrawSheet.TopDown` split — moving 567 TopDown-only sprites only frees `4.55%` of `SpriteSheets.World` while churning 15+ client tests; `World` is `52%` full and Floor 2 fits at `70.7%`.)
- **S3.2 ZLib determinism & ArtBaker validation** `[Possibly Complex: hashes canonical uncompressed payload]`: update `BakedArtPackCodec`, `ArtBakeEngine`, `Program.cs`, `StudioArtTests`, re-run `Simpiens.ArtBaker` and confirm `--check`.
- **S3.3 Emissives, fauna, z-order, batching & studio fixes** `[Possibly Complex: render order & pose sync]`: share creature pose in `AddCreature`/`AddEmissives`; flip glowing landmarks; Caravan emissive alpha; unconditional `!active` in `TryResolveEmissive`; firefly animated `height` & effective lighting tick; live `frame.DecorIn` for lamp moths; Gatekeeper `NameHeight` from sprite; `FloorMark < Shadow < Selection` z-order; group crawler normal/silhouette layers; `ModularCrawlerArt` harvest pickaxe & collapsed range; `CutsceneScreen` docked bust `Wait` & letterbox scissor; skip unused `Bodies` uploads in Iso; fix `studio_build.py` RD `--out`.
- **S3.4 Build & commit Phase 3** `[Basic]`: KNI & MonoGame `0` warnings, commit Phase 3.

## Phase 4 — Regression Tests, Full Verification, Visual Inspection & Doc Sync
**Complexity:** Possibly Complex (visual baseline inspection and doc reconciliation)

- **S4.1 Add `Milestone6BStabilizationTests.cs`** `[Possibly Complex: covers UI scale, modal gating, Title/restart hygiene, keybinds, PortraitAtlas, AtlasLayout]`.
- **S4.2 Run full suite & inspect visual diffs** `[Possibly Complex]`: KNI & MonoGame `0` warnings, `ArtBaker --check`, `golden check` `3/3`, `soak` `21/21`, `Simpiens.Core.Tests`, `scripts/test-client-in-container.sh` (`0` alloc bytes); visually inspect every changed Mesa baseline via `read_file` before updating pins/baselines in their own commit.
- **S4.3 Reconcile docs & commit Phase 4** `[Basic]`: `ROADMAP.md` (`F10`/`F15`/`F19`), `epic-11.md`, `epic-places.md`, `curentfocus.txt`, `architecture_history.md`, this plan (`DONE`), `AtlasExporterTests` `2/2`, commit locally (no push, no PR).
