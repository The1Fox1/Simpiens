# Implementation Plan: Epic LIFE-3 Plan 1 — Life Aspirations & Player Petitions (`L7`)

- **Epic:** [`docs/epics/epic-life-3.md`](../docs/epics/epic-life-3.md) (Plan 1 of 3; opens `Epic LIFE-3`).
- **Branch:** `feat/life3-aspirations` (cut from `main` at `a34dec31`, after PR #38 merged `Epic LIFE-2`).
- **Decisions:** Q1 (zero save-format bump; `CrawlerLife` bytes `376..399` = `24`B), Q2 (6-row `AspirationTable`), Q3 (`InfluenceCommandType.AnswerPetition = 20` Grant/Decline via existing authoritative commands), Q4 (4 L7 thoughts `58..61` within `ThoughtTable.Capacity == 64`) — awaiting producer confirmation before code starts.
- **Complexity:** **Possibly Complex** (new typed command + Alert Rail interaction + multi-day motive bias, all following existing `BondStageTable`/`AlertModel`/`InfluenceCommand` precedents; zero new `StateFact` bits and zero save-format bump).
- **Hard Invariants:**
  - `SessionSaveHeader.CurrentFormatVersion` stays **`18`**; `CrawlerLife.Size` stays **`512`** (`Aspiration` + `Petition` occupy `376..399` = `24`B, `SpareBytes` `136 -> 112`); `sizeof(AffinityRecord)` stays **`12`**.
  - `StateFact` stays **`52 / 64`** (zero new planner facts).
  - `ThoughtTable.Capacity` stays **`64`** (`58..61` used; `62` reserved for L8 `HeardABard`).
  - `SimRandomSalt.Aspiration = 30`; deterministic entity-sorted evaluation; `FrameAllocationTests` = **0 bytes**; `ViewsWriteNothingTests` passes; `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` build with **0 warnings**.

---

## Phase 0 (`L7.0`): `AspirationTable`, `PetitionTable`, `CrawlerLife` Layout & Pins
**Complexity:** Possibly Complex

1. **`AspirationTable` & `PetitionTable` foundation [Possibly Complex: new immutable tables + eligibility rules]**
   - Create `dotnet/Simpiens.Core/Simulation/Life/AspirationTable.cs` defining 6 aspirations (`BecomeAnArtisan`, `MasterACraft`, `JoinTheGuild`, `EarnAName`, `BuildAFortune`, `FindACompanion`) with alignment weights (passions, bravery, sociability, greed), progress targets, motive bias tags, and eligible petition kinds.
   - Create `dotnet/Simpiens.Core/Simulation/Life/PetitionTable.cs` defining 5 concrete petitions (`HireAtStation`, `RecruitToGuild`, `PostHunt`, `SponsorTechnique`, `RestockPersonalGood`), cooldown ticks, expiry ticks, and trust/warmth deltas for Grant vs Decline.
   - Create `AspirationNamesTests` & `AspirationsValidator` (`Simpiens.Testing.Core/Life/AspirationsValidator.cs`) wired into `ValidatorTests.cs`.

2. **`CrawlerLife` Aspiration/Petition bytes & `SimRandomSalt.Aspiration` [Basic]**
   - Lay out the `24`-byte Aspiration/Petition block at `CrawlerLife` bytes `376..399` (`byte _aspirationKind`, `byte _aspirationStage`, `byte _petitionKind`, `byte _petitionState`, `uint _aspirationSince`, `uint _petitionAt`, `uint _petitionTarget`, `uint _progress`, `ushort _aspirationFlags`, `ushort _pad`), updating `SpareBytes` `136 -> 112` while keeping `CrawlerLife.Size == 512` and save format `18` unchanged.
   - Add `SimRandomSalt.Aspiration = 30` in `SimRandom.cs`.
   - Update `SpareBytes` pins (`RoutineValidator`, `WearinessValidator`, `FunValidator`, `BondsValidator`) and add `CrawlerLife` Aspiration/Petition round-trip coverage in `EconomySerializationValidator`.
   - **Check:** `dotnet build dotnet/Simpiens.slnx`, `ValidatorTests` (`EconomySerialization`, `Aspirations`, `Bonds`, `Routine`, `Weariness`, `Fun`), `golden check` `3/3` exact (behaviour-neutral Phase 0).

---

## Phase 1 (`L7.1`–`L7.2`): Thoughts, Chronicle, Progression, Motive Bias & `AnswerPetition` Command
**Complexity:** Possibly Complex

3. **L7 thoughts, chronicle events & prose [Possibly Complex: table rows + chronicle formatting]**
   - Add 4 rows to `ThoughtTable.cs` (`AspirationProgress = 58`, `AspirationFulfilled = 59`, `PetitionGranted = 60`, `PetitionDeclined = 61`); update `ThoughtsValidator` and `ThoughtNamesTests`.
   - Add `ChronicleEventType.AspirationFulfilled`, `PetitionRaised`, `PetitionAnswered` with humanized Latin-1 prose in `TemplateNarrativeFormatter` and filter routing in `ChronicleCategories` (`Milestones` & `Social`).

4. **Main-thread `AspirationRules` & gentle motive bias [Possibly Complex: cognition weight bias]**
   - Draw spawn aspirations deterministically on `SimRandomSalt.Aspiration = 30` aligned with passions/personality; add `AspirationRules.Evaluate(agent, ...)` running on the main thread (progress checks, fulfilment thought, cooldown, follow-on roll).
   - Apply a gentle multiplier in `MotiveModel` / `GoalSelector` & `WantRules` (never overriding survival, danger, or active guild/shift orders).
   - Raise petitions only when stalled on a patron-controlled step, respecting per-crawler active limit (1), outpost active cap (3), and multi-day decline/expiry cooldown.

5. **`InfluenceCommandType.AnswerPetition = 20` [Possibly Complex: new typed command]**
   - Add `AnswerPetitionCommand(EntityId crawlerId, bool grant)` and `InfluenceCommandType.AnswerPetition = 20` in `InfluenceEvent.cs`.
   - Drain and validate on the main thread in `SimulationManager`: `grant == true` dispatches through the exact existing authoritative handler (`HireArtisan`, `Recruit`, `PostBounty`, `SponsorTechnique`, etc. — never bypassing gold/capacity checks), stamps `Thought.PetitionGranted` (`+8` / `48h`), boosts trust/warmth; `grant == false` (or expiry) stamps `Thought.PetitionDeclined` (`-4` / `24h`) and starts cooldown.
   - Expand `AspirationsValidator` to cover progression, fulfilment, petition caps, cooldowns, refusal when unaffordable, and byte-identical format-`18` save/load round-trips.

---

## Phase 2 (`L7.3`): Gate-Seed Calibration & Golden Re-Record
**Complexity:** Possibly Complex

6. **Measure & calibrate aspirations and petitions [Possibly Complex: multi-seed measurement & golden commit]**
   - Add `AspirationScenarioTests.MeasureAspirationsOnTheGateSeeds` (`[Fact(Explicit = true)]`, 23 gate seeds × 7–10 days): verify balanced aspiration distribution, natural progression/fulfilment, non-spammy petition cadence (~1–4 per seed week), `EconomySoak` **21/21**, and `PopulationScalingProbe` within budget at 12/16/24/48 crawlers.
   - Commit Phase 1–2 code, re-record `Baselines/golden-world-hash.txt` in its own dedicated commit (`golden check` `3/3` exact), and re-pick any shifted single-seed scenario constants via `ScenarioSeed.Or(...)`.

---

## Phase 3 (`L7.4`–`L7.5`): Client Surfacing, Live DoD & Verification Gate
**Complexity:** Possibly Complex

7. **Dossier Aspiration line, Grant/Decline buttons & Map Alert Rail petitions [Possibly Complex: Gum UI + read-only model + 0 allocs]**
   - Add Aspiration progress line and active Petition **Grant / Decline** controls in `DossierModel` / `DashboardPanels` (fitting cleanly at `1280×720` with zero clipping).
   - Surface active petitions in `AlertModel` / `AlertsView` (clicking focuses the petitioner on the map / opens Dossier) with zero steady-frame allocations.
   - Add `AspirationUiTests` verifying display, Grant/Decline command queueing, `ViewsWriteNothingTests`, and `0` steady-frame allocation bytes.

8. **Harness `PetitionPlayer`, live DoD `ACrawlerFollowsADream` & full verification gate [Possibly Complex: live emergence + container verification]**
   - Add `PetitionPlayer` in `Simpiens.Hosting` acting exclusively through typed commands.
   - Add `AspirationScenarioTests.ACrawlerFollowsADream`: on the real `OutpostSession` with nothing injected, a resident draws an aspiration, progresses, raises a petition, `PetitionPlayer` grants it, the resident fulfils the aspiration, and mid-petition & post-fulfilment save/loads match byte-for-byte at format `18` with `0` violations/faults/day failures.
   - **Full verification gate:** KNI build (`0` warnings), MonoGame build (`0` warnings), `golden check` `3/3`, `Simpiens.Core.Tests` `100%`, `EconomySoak` `21/21`, `PopulationScalingProbe` Release (12/16/24/48), clean `scripts/test-client-in-container.sh` (`100%`, `FrameAllocationTests == 0` bytes, visually inspect any shifted Mesa baselines via `read_file` before committing).
