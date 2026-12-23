# Implementation Plan: Epic LIFE-2 Plan 3 — Relationship Stages, Romance, Bonds & the Gate (`L6`, `LG2`)

- **Epic:** [`docs/epics/epic-life-2.md`](../docs/epics/epic-life-2.md) (Plan 3 of 3; closes `Epic LIFE-2`).
- **Branch:** `feat/life2-bonds` (cut from `main` after Plan 2 `feat/life2-gifts` merges).
- **Decisions:** Q7 (monogamous resident romance eligibility), Q8 (systemic bond gameplay impact), Q9 (bond hysteresis & breakup/bereavement rules), Q10 (Dossier badges + Follow toggle, selected-crawler fog-safe map bond arcs, `Confession`/`Partners` dynamic scene, dismissible dawn Morning Card) — all accepted by producer on 2026-12-20.
- **Complexity:** **Possibly Complex** (Epic LIFE-2's `L6` is `Very Complex` as a milestone because romance has no codebase precedent; this plan decomposes it into `Basic` and `Possibly Complex` steps, with **Step 4 — Romance Check & Bond Transitions** flagged **Supervised by developer** per `docs/epics/epic-life-2.md` §2.3 and `.agents/rules/complexity-grading.md` rule 2).
- **Hard Invariants:**
  - **Zero save-format bump:** `SessionSaveHeader.CurrentFormatVersion` stays **`18`**; `CrawlerLife.Size` stays **`512`** (`Partner` block occupies bytes `348..375` = `28`B, leaving `136`B `376..511` untouched for `Epic LIFE-3`); `sizeof(AffinityRecord)` stays **`12`** (`BondStage` byte already reclaimed in Plan 1).
  - **Zero new `StateFact` bits:** stays **`52 / 64`** (`HasGift = 50`, `GiftGiven = 51`), safely under R1's 61-fact guard.
  - **Determinism & zero allocations:** new `SimRandomSalt.Romance = 29`; all pair/bond iteration sorted by `EntityId`; `FrameAllocationTests` = **0 bytes**; `ViewsWriteNothingTests` passes; `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` build with **0 warnings**.
  - **Fog & Chronicle hygiene:** map bond arcs, dynamic scenes, audio cues, and Morning Card entries strictly respect charted/explored visibility and `ChronicleIntensity` tiers.

---

## Phase 0 (`L6.0`): `BondStageTable`, `CrawlerLife` Partner Block, and `SimRandomSalt.Romance`
**Complexity:** Possibly Complex

1. **`BondStageTable` & `BondRules` hysteresis foundation [Possibly Complex: new social stage table and hysteresis transitions]**
   - Create `dotnet/Simpiens.Core/Simulation/Social/BondStageTable.cs` mapping every `BondStage` (`None/Acquaintance`, `Friend`, `CloseFriend`, `Rival`, `Courting`, `Partner`, `ExPartner`, `Bereaved`) to display words, promotion/demotion thresholds with hysteresis buffers (Q9: ordinary affinity decay never drops a `Partner` or `CloseFriend` overnight), leisure pull weights, and rescue/grief multipliers.
   - Create `dotnet/Simpiens.Core/Simulation/Social/BondRules.cs` with pure, allocation-free eligibility (`CanCourt`, `CanBecomePartner` per Q7: non-drifter residents, both unpartnered, mutual `Warmth >= 55`, `Trust >= 45`, `PairChemistry >= 0.15`, stable mood != `Breaking`/`Grieving`), stage evaluation with hysteresis, and deterministic romance acceptance check on `SimRandomSalt.Romance = 29`.
   - Add `BondStageNamesTests` (enforcing table-driven stage lookups) and `BondsValidator` (`Simpiens.Testing.Core/Social/BondsValidator.cs`) wired into `ValidatorTests.cs`.

2. **`CrawlerLife` Partner/Courtship layout & `SimRandomSalt.Romance` [Basic]**
   - Lay out the `28`-byte Partner block at `CrawlerLife` bytes `348..375` (`EntityId _partnerId` 16B, `uint _bondSince` 4B, `uint _lastBondActionAt` 4B, `byte _partnerKind` 1B, `byte _giftsGiven` 1B, `ushort _pad` 2B), reducing `SpareBytes` `164 -> 136` while keeping `CrawlerLife.Size == 512` and save format `18` unchanged.
   - Add `SimRandomSalt.Romance = 29` in `SimRandom.cs`.
   - Update `SpareBytes` pins (`RoutineValidator`, `WearinessValidator`, `FunValidator`) and add `CrawlerLife` Partner round-trip coverage in `EconomySerializationValidator`.
   - **Check:** `dotnet build dotnet/Simpiens.slnx`, `ValidatorTests` (`EconomySerialization`, `Bonds`, `Routine`, `Weariness`, `Fun`), `golden check` `3/3` exact (behaviour-neutral Phase 0).

---

## Phase 1 (`L6.1`–`L6.2`): Bond Transitions, Romance Check, Breakups & Thoughts
**Complexity:** Possibly Complex *(Step 4 supervised by developer)*

3. **Bond thoughts, chronicle events & prose [Possibly Complex: table rows + chronicle formatting]**
   - Add L6 rows to `ThoughtTable.cs` (`BecameFriends`, `BecameRivals`, `Courting`, `BecamePartners`, `WithPartner`, `PartnerDied`, `Heartbroken`, `RejectedOffer`), update `ThoughtsValidator` and `ThoughtNamesTests`.
   - Add `ChronicleEventType.BondChanged`, `PartnerFormed`, `PartnerEnded` with `ChronicleIntensity.Dramatic` for partner/breakup/rival milestones and `Notable` for friendship/courtship; add humanized prose in `TemplateNarrativeFormatter` and social/milestone filter routing in `ChronicleCategories`.

4. **Main-thread bond evaluation, courtship & partner transitions [Possibly Complex — Supervised by developer: romance rule has no codebase precedent]**
   - Hook `BondRules.EvaluatePair` authoritatively on the main thread after:
     - topical conversations (`ConversationRules.TryConverse`, especially `HeartToHeart` and `Awkward` outcomes),
     - peer gift delivery (`GiveGiftIntentHandler.DeliverGift` — loved gift to a warm/courting peer triggers confession/partnership check and increments `_giftsGiven`),
     - rescue completion (`RescueAction` / `RescueIntentHandler` — rescuing a peer strengthens friendship/courtship),
     - death or departure (`DeathService` / `DrifterService` — transitions surviving partner cleanly to `Bereaved`, clears `_partnerId`, stamps `PartnerDied` `-30` / 10 days, starts bereavement cooldown before re-eligibility).
   - Enforce strict symmetry (`a` and `b` always agree on `Courting`/`Partner`/`ExPartner` stage and `CrawlerLife.PartnerId`) and Q9 hysteresis (breakup to `ExPartner` only when mutual warmth drops `< 0`, stamping 5-day `Heartbroken` thought).
   - Expand `BondsValidator` to test symmetry, hysteresis against ordinary decay, monogamy enforcement, bereavement re-eligibility, breakup, and byte-identical save/load round-trips.

---

## Phase 2 (`L6.3`): Systemic Bond Effects & Incidence Calibration
**Complexity:** Possibly Complex

5. **Systemic gameplay pull across leisure, days off, rescue, grief & rivals [Possibly Complex: cognition & multi-system hooks]**
   - **Leisure & venues (`Leisure.cs`, `RecreateIntentHandler.cs`):** boost venue score when a `CloseFriend` or `Partner` is present (Q8 #1); grant `"With {0}"` (`+3`) when sharing a venue or hearth with a partner (Q8 #5); penalize venue score when a `Rival` is seated there and add extra contention frustration on rival overlap (Q8 #4).
   - **Shared days off (`IntentionRules.cs`):** mild bias toward `DayIntention.Rest` when a crawler's partner already holds `DayIntention.Rest` for the day (never overriding work orders or muster).
   - **Aid, Rescue & Nemesis avenging (`Rescue.cs`, `AltruismTargeting.cs`, `CreatureRules.cs` / `Hunting.cs`):** stronger `AidCompanion` and `Rescue` urgency when the distressed/downed peer is `CloseFriend` or `Partner` (Q8 #2); stronger avenger grudge against any named creature that downed their partner (Q8 #3).
   - Carry `PartnerId` / `BondStage` read-only through existing `AgentContext.Life` and `AgentMemorySnapshot` (zero extra snapshot allocations).

6. **Gate-seed romance & bond incidence calibration + golden re-record [Possibly Complex: multi-seed measurement, tuning, golden commit]**
   - Add `BondScenarioTests.MeasureBondsOnTheGateSeeds` (`[Fact(Explicit = true)]`, 23 gate seeds × 7–10 days): verify ~1–3 organic `Partner` pairs form per week across the outpost without flooding Day 1, `Friend`/`CloseFriend`/`Rival` stages emerge naturally, `EconomySoak` holds **21/21**, and `PopulationScalingProbe` stays within budget at 12/16/24/48 crawlers.
   - Re-pick any shifted single-seed live scenarios against gate-seed measurements; commit Phase 1–2 code, then re-record `Baselines/golden-world-hash.txt` in its own dedicated commit.

---

## Phase 3 (`L6.4`–`L6.6`): Client Surfacing, Bond Arcs, Confession Scene & Morning Card
**Complexity:** Possibly Complex

7. **Dossier Bond badges, known-taste hints & Follow toggle [Basic]**
   - Surface `BondStage` labels (`Partner`, `Courting`, `Close friend`, `Friend`, `Rival`, `Ex-partner`) and learned taste hints cleanly on `DossierModel.AffinityRows` (cached per row, 0 steady allocs) and `DashboardPanels` `Bonds` tab.
   - Add a one-click **Follow / Following** toggle button in the Dossier header (and verify Map Inspector's existing Follow button) wired directly to existing `SelectionModel.Follow` (`Keys.F`, F6).

8. **Fog-safe selected-crawler Map Bond Arcs [Possibly Complex: world rendering + fog visibility + zero allocs]**
   - In `WorldScene` (presentation only), when a crawler is selected and visible, draw subtle curved/segmented bond lines to charted, visible peers with `Partner` (rose-gold), `CloseFriend` (teal), or `Rival` (muted crimson) stage (Q10 #2).
   - Zero lines drawn when no crawler is selected; strictly hidden when either endpoint is behind fog (`fog.Visibility <= 0`); 0 steady-frame allocations (`FrameAllocationTests`).

9. **`Confession` / `Partners` dynamic scene & milestone chime [Basic]**
   - Add a `SceneDirector` rule triggering a short warm dynamic portrait bubble scene when `ChronicleEventType.PartnerFormed` fires in a charted sector (gated cleanly like `SkillScenes`, respecting `ClientOptions`), paired with `SoundId.StingMilestone` in `WorldAudioDirector`.

10. **Dismissible Dawn Morning Card (`MorningCardModel` & `MorningCardView`) [Possibly Complex: new Gum overlay + actor click-through + render test]**
    - Create `MorningCardModel` (`Simpiens.Presentation/Dashboard/MorningCardModel.cs`): at 06:00 on Day 2+, summarizes yesterday's top 3–5 outpost highlights (`PartnerFormed`, `GiftGiven` loved, `MasterpieceMade`, `EpithetEarned`, `CrawlerDied`, tavern evening takings, caravan summary) with actor `EntityId`s for click-to-find (`DashboardModel.FindOnMap`), fog-gated to charted sectors.
    - Create `MorningCardView` (`Simpiens.Client/Ui/MorningCardView.cs`): compact Lantern & Stone dismissible card (`Esc`, dismiss button, or click an actor row to jump to them), gated by `ClientOptions.MorningCard` (`true` in `Simpiens.Desktop`, `false` in legacy offscreen/render tests so existing baselines stay undisturbed), plus its own dedicated render test (`MorningCardTests`) and 0 steady-frame allocation test.

---

## Phase 4 (`L6.7`, `LG2`): Live DoD Scenarios, Verification Gate & Epic Close-Out
**Complexity:** Possibly Complex

11. **Live DoD `TwoCrawlersBecomePartners` & Epic Gate `LifeTwoTogether` [Possibly Complex: full multi-system live emergence]**
    - `BondScenarioTests.TwoCrawlersBecomePartners`: on the real `OutpostSession` with nothing injected, two compatible residents talk, exchange a matching gift, court, become `Partner`s, share a tavern/hearth evening (`WithPartner`), and survive a mid-courtship & post-partner save/load byte-for-byte at format `18` with `0` conservation violations, `0` intent faults, and `0` day failures.
    - `LifeTwoTogetherTests.LifeTwoTogether` (`LG2`): the producer's brief end-to-end on one real seed (with Workshop/Guild/Hunt players via typed commands only, nothing injected) — day off after windfall/work + market personal shopping + topical conversation + tavern evening + thoughtful loved gift + partnership formed + mid-evening save/load + 1-day continuation.

12. **Full verification gate, visual inspection & Epic LIFE-2 close-out [Basic]**
    - `dotnet build dotnet/Simpiens.slnx --no-restore` (**0 warnings**)
    - `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame --no-restore` (**0 warnings**)
    - `dotnet run --project dotnet/Simpiens.Host --no-build -- golden check --baseline Baselines/golden-world-hash.txt` (**3/3 exact**)
    - `dotnet test dotnet/Simpiens.Core.Tests --no-build` (**100% pass**)
    - `dotnet run --project dotnet/Simpiens.Host --no-build -- soak` (**21/21 pass**)
    - `PopulationScalingProbe` Release (12/16/24/48 crawlers) recorded in `docs/life-model.md`
    - Re-record any shifted Mesa render baselines + Morning Card / Bond Arc baselines, visually inspect via `read_file` BEFORE committing, then confirm clean `scripts/test-client-in-container.sh` passes **100%** with `FrameAllocationTests` = **0 bytes**.
    - Reconcile docs in order (`docs/ROADMAP.md` marking `Epic LIFE-2` **`COMPLETED`** -> `docs/epics/epic-life-2.md` -> `docs/life-model.md` -> `AGENTS.md` -> `.agents/curentfocus.txt` -> `.agents/architecture_history.md`), delete `.agents/life2_plan3_bonds_plan.md`, and prepare PR for producer play session.
