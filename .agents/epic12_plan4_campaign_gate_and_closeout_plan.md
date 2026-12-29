# Epic 12 Plan 4 (D4) - Campaign Gate, Multi-Floor Client Gate & Epic Close-Out

- **Complexity:** Possibly Complex (full headless Floor 1 to Floor 2 to Boss Victory campaign gate, multi-floor format-20 save/load determinism, live client multi-floor & 150% UI-scale gate, full verification sweep, docs & single PR)
- **Status:** DONE (2026-12-29) on branch `feat/epic12-descent` (from `4d43b0a5`, 1 PR for all of Epic 12).
- **Verification:** KNI Release & MonoGame Debug **0 warnings / 0 errors**; `studio_build.py --lint-only` **113/113 ALL PASS**; `ArtBaker --check` **OK** (`211841 B`, `91` assets, `743` frames, hash `4533672585429361959UL`); `golden check` **3/3 exact**; `soak` **21/21** (`33540 ms`); `Simpiens.Core.Tests` **461/461** (`EpicTwelveTogetherTests` `2/2`, 28s); `./scripts/test-client-in-container.sh` **782/782** (`EpicTwelveClientGateTests` `2/2`, `0` failed, `0` skipped, `0` steady-frame alloc bytes, `0` unintended baseline diffs).
- **Rules:** Follow `.agents/rules/no-legacy-shims.md` and `.agents/rules/complexity-grading.md`. Keep save format at `20`. Leave `.vscode/` and `art-src/blender/__pycache__/` untouched. No U+2014 em-dashes in UI text.

---

## Steps

- **D4.0 Draft & stamp Plan 4 doc** `[Basic]`: create this plan doc and mark `D4` `IN PROGRESS` in `docs/epics/epic-12.md`.
- **D4.1 Headless Full-Campaign Gate (`EpicTwelveTogetherTests.cs`)** `[Possibly Complex: natural multi-floor simulation using typed commands only, ledger conservation, Guild Scout dispatch, mid-Floor-2 & post-victory format-20 determinism]`: add `EpicTwelveTogether` (Floor 1 Gatekeeper breach -> Descent -> Floor 2 crafting/scouting/boss Victory with 0 direct state injections) and `MultiFloorSaveLoadDeterminismAndFormat19Rejection`.
- **D4.2 Multi-Floor Live Client Gate (`EpicTwelveClientGateTests.cs`)** `[Possibly Complex: real offscreen KNI client across Breach/Descent/Victory cutscenes, DescentModal & HallOfLegends flow, Floor 2 day/night 0-alloc checks, 150% UI scale @ 1080p, 720p captures]`: verify `FloorTwoLiveCampaignUiCutscenesAndZeroAllocations` and `EpicTwelveModalsFitCleanlyAt150PercentScale1080p`, and inspect `d4-floor2-night.png` and `d4-floor2-sanctum-boss.png`.
- **D4.3 Full Verification Suite** `[Possibly Complex: cross-project Release/MonoGame/lint/ArtBaker/golden/soak/Core/container Client sweep]`: verify KNI Release (`0` warnings), MonoGame (`0` warnings), `studio_build.py --lint-only`, `ArtBaker --check`, `golden check`, `soak`, `Simpiens.Core.Tests`, and `./scripts/test-client-in-container.sh` all green.
- **D4.4 Epic 12 Close-Out Docs, Commit, Push & Single PR** `[Basic]`: update `docs/ROADMAP.md` first, then `docs/epics/epic-12.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`, and `AGENTS.md`; commit `D4` on `feat/epic12-descent`, push, and open 1 PR via `gh pr create` (do not merge automatically).
