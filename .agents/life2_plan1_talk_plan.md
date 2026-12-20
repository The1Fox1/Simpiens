# Epic LIFE-2 Plan 1: Talk, Social Facts & Pair Chemistry (`L4`)

- **Epic:** [Epic LIFE-2: Talk, Gifts and Bonds](../docs/epics/epic-life-2.md) (`QUEUED`, awaiting producer go)
- **Branch:** `feat/life2-talk` (branched from `main` at `34dd60d3`)
- **Scope:** Milestone **L4** — replace wholesale whole-map gossip with topical conversations, pair chemistry, per-peer social facts, real peer-seeking (`TravelToPeerAction` + `SeeAFriend`), and tavern/venue table conversations.
- **Complexity:** **Possibly Complex** (splits Epic LIFE-2's `Very Complex` L4 scope into 4 focused phases of `Basic` and `Possibly Complex` steps; zero `Very Complex` steps; zero save-format version bump, stays format `17`; golden re-recorded once in its own commit at the live conversation cut-over).
- **Invariants:**
  - `SessionSaveHeader.CurrentFormatVersion == 17` unchanged; `sizeof(AffinityRecord) == 12` unchanged; `CrawlerLife.Size == 512` unchanged.
  - Zero new `StateFact` bits in Plan 1 (stays `50 / 64`; `SocializeGoal` reuses `IsNearPeer` + `HasExchangedGossip`).
  - Zero steady-frame allocations (`FrameAllocationTests` = 0 bytes) and zero hot-path tick allocations in `SocialDynamics` / `ConversationRules`.
  - `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` compile with **0 warnings**.

---

## Phase 0: Baseline Measurements & Social Data Layout (`L4.0`)

**Complexity:** **Basic** (behaviour-neutral measurement + reclaiming unused struct padding bytes + new `SimRandomSalt` constants; golden stays 3/3 exact throughout Phase 0).

1. **Measure the current social baseline on the 23 gate seeds (`MeasureSocialBaseline`)** `[Basic]`
   - Add an explicit measurement test in `Simpiens.Core.Tests` (alongside `ACrawlersDayTests`) measuring across the 23 gate seeds over 3 game days: gossip count/day, hearth companionship count/day, unique spatial sightings spread via gossip, affinity spread (mean/min/max `Warmth` & `Trust`), social hours/resident-day, `SeeAFriend` fulfilment count, and total chronicle lines/day.
   - Record baseline readings in `docs/life-model.md` §7 so L4's behavioural impact is measured objectively.
2. **Reclaim `AffinityRecord`'s 3 zeroed padding bytes (`BondStage`, `KnownFacts`, `TalkFlags`)** `[Basic]`
   - Define `BondStage : byte` (`None = 0`, `Acquaintance = 1`, `Friend = 2`, `CloseFriend = 3`, `Rival = 4`, `Courting = 5`, `Partner = 6`, `ExPartner = 7`), `[Flags] KnownFact : byte` (`None = 0`, `Taste = 1 << 0`, `Passion = 1 << 1`, `Want = 1 << 2`, `Mood = 1 << 3`, `PartnerStatus = 1 << 4`, `Deed = 1 << 5`, `Gifted = 1 << 6`, `ChemistryFelt = 1 << 7`), and `TalkFlags : byte` (last topic nibble + outcome/rapport flags) in `Simpiens.Cognition.Social`.
   - Map `AffinityRecord._padding0..2` to `Stage`, `KnownFacts`, and `TalkFlags` with backward-compatible constructors (existing 6-arg constructor sets all three to `0`), preserving `WithInteraction` / `RegressTowardNeutral` carry-over and adding `WithSocialState(...)` / `WithKnownFact(...)`.
   - Pin `Marshal.SizeOf<AffinityRecord>() == 12` and verify `SessionSave` byte-identical round-trip (format `17` unchanged) and `golden check` **3/3 exact**.
3. **Reserve deterministic RNG salts for L4** `[Basic]`
   - Add `SimRandomSalt.Chemistry = 25` and `SimRandomSalt.Conversation = 26` in `dotnet/Simpiens.Core/Simulation/SimRandom.cs`.
   - Verify `golden check` **3/3 exact**.

---

## Phase 1: Pair Chemistry, Conversation Table & Pure Exchange Rules (`L4.1`–`L4.2`)

**Complexity:** **Possibly Complex** (new domain table, deterministic chemistry model, bounded spatial transfer & third-party rumour rules, and new `ThoughtTable` rows — all still unwired from live ticks until Phase 2 so golden stays 3/3 exact through Phase 1).

4. **Implement pure deterministic `PairChemistry`** `[Basic]`
   - Create `Simpiens.Core/Simulation/Social/PairChemistry.cs`: pure symmetric function `PairChemistry.Score(ulong seed, EntityId a, EntityId b, in AgentPersonality pa, in AgentPersonality pb, in CrawlerTraits ta, in CrawlerTraits tb)` returning `[-1f, +1f]`.
   - Combines: (a) seeded symmetric spark using ordered `(min(a,b), max(a,b))` on `SimRandomSalt.Chemistry` (triangular around 0), (b) personality harmony (shared sociability/diligence/loyalty, mild penalty on clashing high-greed pairs), and (c) shared skill passion bonus (`+0.15f`).
   - Add `ChemistryLabel(float score)` helper (`"Click"`, `"Easy"`, `"Neutral"`, `"Prickly"`) for presentation.
   - Add headless `PairChemistryValidator` proving symmetry (`Score(a,b) == Score(b,a)`), determinism across runs, bell distribution on a 12-crawler cohort, and 0 allocations.
5. **Add L4 conversation thoughts to `ThoughtTable`** `[Basic]`
   - Add rows in `ThoughtTable.cs` (`Thought.AwkwardTalk = 41` `-2 / 4h`, `Thought.ComfortedBy = 42` `+4 / 12h / "{0}"`, `Thought.HeardGoodNews = 43` `+3 / 8h`) following `AGENTS.md`'s "Adding a thought" recipe.
   - Update `ThoughtNamesTests` and verify `ThoughtsValidator` passes.
6. **Create `ConversationTopic` & immutable `ConversationTable`** `[Basic]`
   - Create `Simpiens.Core/Simulation/Social/ConversationTable.cs` with 7 data-driven topics (`MapShare = 1`, `WorkAndCraft = 2`, `TasteAndWants = 3`, `VentAndComfort = 4`, `BoastAndDeeds = 5`, `GossipThirdParty = 6`, `HeartToHeart = 7`), each declaring: code name, player phrase, base weight, minimum warmth/trust gate, intensity (`Trivial` / `Notable`), affinity deltas per outcome (`Warm` / `Neutral` / `Awkward`), social fill, and `KnownFact` flags learned.
   - Add `ConversationNamesTests` (guarding that production code reads the table rather than hardcoding topic prose) and `ConversationTableValidator`.
7. **Implement `ConversationRules` (topic selection, bounded `MapShare`, social facts & third-party rumours)** `[Possibly Complex: core social mechanics and bounded spatial memory transfer]`
   - Create `Simpiens.Core/Simulation/Social/ConversationRules.cs` (allocation-free, main-thread execution):
     - **Topic picker:** scores eligible topics from what A & B actually know/feel (e.g., `MapShare` when either knows unknown sightings; `VentAndComfort` when one is Low/Breaking/Hurt; `BoastAndDeeds` when one has an epithet/scar/masterpiece/kill; `TasteAndWants` when either doesn't yet know the other's taste or want; `GossipThirdParty` when A knows a third peer C that B also knows; `HeartToHeart` when mutual warmth >= 35 & positive chemistry; `WorkAndCraft` always eligible fallback), choosing deterministically on `SimRandomSalt.Conversation`.
     - **Outcome roll (`Warm` / `Neutral` / `Awkward`):** derived from `PairChemistry`, current `MoodBand`, and seeded roll (positive chemistry + steady/good mood strongly favors `Warm`; negative chemistry or breaking mood can trigger `Awkward`).
     - **Bounded `MapShare`:** transfers up to `MaxSightingsPerTalk = 3` unknown or fresher spatial sightings in each direction (deterministic order: unknown resources/lairs/hazards first, then freshest `LastSeenTick`, tie-broken by `EntityId`), respecting blacklists.
     - **Social fact learning:** stamps `KnownFact` bits onto both peers' `AffinityRecord`s (`Passion`, `Taste`, `Want`, `Mood`, `Deed`, `ChemistryFelt`), and for `GossipThirdParty` transfers a small affinity nudge + `KnownFact` about third peer C (bounded by trust in speaker A, never exceeding `±5` per rumour).
     - **Thoughts & needs:** applies outcome-scaled affinity deltas, social refill, frustration relief, `AGoodTalk` / `AwkwardTalk` / `ComfortedBy` / `HeardGoodNews`, and `AgentState.Saw(other, tick)` (fulfilling `SeeAFriend`).
   - Add `ConversationValidator` proving every topic, bounded 3-sighting transfer, social fact persistence, third-party rumour transfer, chemistry outcome divergence, and 0-byte steady execution.

---

## Phase 2: Live Conversations, Real Peer-Seeking & Venue Talk (`L4.3`–`L4.5`)

**Complexity:** **Possibly Complex** (behaviour cut-over replacing whole-map gossip, fixing `TravelToPeerAction`, wiring tavern/venue conversations, re-recording golden once, and verifying all 23 gate seeds + economy soak).

8. **Replace whole-map gossip in `SocialDynamics` with `ConversationRules` + add `EvaluateVenueConversations`** `[Possibly Complex: behaviour change affecting map knowledge propagation]`
   - Update `SocialDynamics.CheckGossipOpportunity` and `EvaluateHearthProximity` to invoke `ConversationRules.TryConverse(...)` instead of raw `AgentMemory.TryGossip(...)` (keep `TryGossip` only if needed for legacy unit tests, or route it cleanly through bounded transfer where appropriate).
   - Add `SocialDynamics.EvaluateVenueConversations(uint currentTick)`: every `50` ticks, pair up non-sleeping crawlers sharing an active venue (Tavern Hall tables, Market browse, Garden) within `3.0f` units in deterministic `EntityId` order and run `ConversationRules.TryConverse` with the `100`-tick venue cooldown — so evenings at the Tavern Hall visibly spark conversations!
   - Encode `ConversationTopic` + `ConversationOutcome` in `ChronicleEvent.ExtraData` on `CampfireGossip` (keeping `Trivial` for routine `WorkAndCraft`/`MapShare` talks and `Notable` for `VentAndComfort`/`BoastAndDeeds`/`GossipThirdParty`/`HeartToHeart`) so chronicle ring volume stays healthy.
9. **Fix `TravelToPeerAction` & `SeeAFriend` to walk to a real peer** `[Possibly Complex: cognition target selection and pathing intent]`
   - Add `SocialTargeting.TryChoosePeer(AgentContext context, out EntityId peerId, out Vec2 peerPos)` (pure, zero-alloc off-thread utility): prioritizes a named `Want.SeeAFriend` target first if reachable & awake in a safe zone, else the highest-scored nearby awake peer outside danger/cooldown weighted by warmth, chemistry, and distance.
   - Update `TravelToPeerAction` (and `FulfilWantAction` for `WantTarget.Friend`) to path to `peerPos` using `IAsyncPathfinder` and emit a clean `SeekPeer` / arrival-talk step (reusing `IsNearPeer` + `HasExchangedGossip`, **0 new `StateFact`s**), triggering `ConversationRules.TryConverse` upon arrival.
   - Add `PeerSeekingValidator` proving a crawler with `SocializeGoal` or `SeeAFriend` actually paths to and converses with the target peer rather than wandering.
10. **Humanize topic prose in `TemplateNarrativeFormatter`** `[Basic]`
    - Decode `ConversationTopic` / `ConversationOutcome` from `CampfireGossip.ExtraData` in `TemplateNarrativeFormatter` (backward-compatible: `ExtraData == 0` renders the classic gossip line) so Chronicle and Dossier `Today` read naturally: e.g. *"Mara shared a quarry tip with Bram"*, *"Kofi comforted Perry in the Tavern Hall"*, *"Nils and Tamsin had an awkward exchange"*, *"Sera learned what Bram likes"*.
    - Update `ChronicleCategories` if needed so `Notable` talks show under Social filter cleanly.
11. **Gate-seed measurement, tuning & golden re-record** `[Possibly Complex: measuring supply-loop and economy-soak stability]`
    - Run `MeasureSocialBaseline` again and compare against Phase 0 in `docs/life-model.md` §7.
    - Run all 23 gate seeds (`OutpostLifecycle`, `SupplyLoop`, `Expedition`, `Workshop`, `PlacesTogether`, `LifeOneTogether`), full `Simpiens.Core.Tests`, full `EconomySoak` (all profiles), and `PopulationScalingProbe` (12/16/24/48 crawlers). Tune `MaxSightingsPerTalk` / topic weights if any early supply-loop seed slows down.
    - Re-record `Baselines/golden-world-hash.txt` in its own dedicated commit (`chore(golden): re-record golden hashes for L4 topical conversations`).

---

## Phase 3: Client Visibility, Live DoD & Plan 1 Gate (`L4.6`–`L4.8`)

**Complexity:** **Possibly Complex** (read-only Presentation/Client surfacing, live DoD scenario, container verification, and close-out).

12. **Surface chemistry & known social facts in Dossier (`DossierModel` / `MindModel` / `DayLogModel`)** `[Possibly Complex: client presentation & zero-alloc check]`
    - Extend `DossierModel` affinity rows (and tooltips) with subtle chemistry feel (`"clicks"`, `"prickly"`) and known-fact hints (`"knows their craft"`, `"knows their wants"`), keeping 720p layout height unchanged (`WindowSizeTests` & `UiTextTests` pass).
    - Verify `DayLogModel` displays the new topic-rich conversation lines cleanly without flooding.
    - Verify `FrameAllocationTests` stays **0 bytes** and `ViewsWriteNothingTests` passes.
13. **Add live DoD scenario `ATalkTeachesSomething` (`TalkScenarioTests`)** `[Possibly Complex: live headless emergence proof]`
    - In `dotnet/Simpiens.Core.Tests/TalkScenarioTests.cs` on the real `OutpostSession` (nothing injected):
      - Within 3 game days on a gate seed, residents seek peers and hold topical conversations across hearths and the Tavern Hall;
      - At least one crawler learns a real spatial sighting via `MapShare` and at least two pairs learn `KnownFact` flags about each other;
      - High-chemistry pairs end with measurably higher warmth than low-chemistry pairs;
      - A mid-session save/load preserves every `AffinityRecord.KnownFacts` and `TalkFlags` byte for byte and plays on cleanly.
14. **Plan 1 Verification Gate & Producer Look Prep** `[Basic]`
    - Verify `dotnet build dotnet/Simpiens.slnx --no-restore` (**0 warnings**), `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame --no-restore` (**0 warnings**), `golden check` (**3/3**), `dotnet test dotnet/Simpiens.Core.Tests` (**100%**), `EconomySoak`, and clean `scripts/test-client-in-container.sh` (**100%**, re-recording any intentional dossier/render diffs only after visual inspection).
    - Capture a quick look screenshot of the updated Dossier & Tavern conversation evening for producer review, update `docs/life-model.md` & `docs/epics/epic-life-2.md` Plan 1 delivery notes, and draft Plan 2 (`L5: Personal Goods, Taste, Keepsakes & Gifts`).
