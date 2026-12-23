# Epic LIFE-2: Talk, Gifts and Bonds

- **Status**: COMPLETED (2026-12-23). Q1–Q10 accepted 2026-12-20. **Plan 1 (`L4`) merged** into `main` as **PR #36**. **Plan 2 (`L5`) merged** into `main` as **PR #37** (`d6bedaf0`). **Plan 3 (`L6` + `LG2`) completed & closed out** on `feat/life2-bonds` (`1e710747`..`8642c8cd` — `415/415` Core, `722/722` clean container Client, `3/3` golden, `21/21` soak, save format `18` unchanged, `CrawlerLife` `512`B with `136`B spare for `LIFE-3`, `AffinityRecord` `12`B unchanged, `52/64` facts, `0` alloc bytes, MonoGame `0` warnings; PR ready for producer play session).
- **Series**: The life core, `Epic LIFE-1` to `Epic LIFE-3`, all complete before `Epic 12` (the producer, 2026-11-23; `docs/ROADMAP.md` Track Rules, rule 1). This epic is **2 of 3**: the Living Crawlers proposal's **L4–L6** and gate **LG2**. Milestones keep the proposal's L-numbers.
- **Plans**: Three, one PR each:
  1. **Plan 1 — Talk, Social Facts & Pair Chemistry (`L4`)**: **DONE & MERGED (PR #36, `feat/life2-talk`, plan deleted at close-out).** Replaced wholesale map-dump gossip with 7-topic `ConversationTable`/`ConversationRules`, deterministic `PairChemistry`, real peer-seeking (`SeekPeerIntent` + `WantTarget.Friend`), active-venue table talks (`EvaluateVenueConversations`), reclaimed `AffinityRecord` social bytes (`BondStage`, `KnownFact`, `TalkFlags`), L4 thoughts (`AwkwardTalk`, `ComfortedBy`, `HeardGoodNews`), topic chronicle prose, cached Dossier chemistry/known-fact tooltips, and live DoD `ATalkTeachesSomething`.
  2. **Plan 2 — Personal Goods, Taste, Keepsakes & Gifts (`L5`)**: **DONE (2026-12-22, `feat/life2-gifts`, plan deleted at close-out).** `TasteTable`/`TasteRules`/`KeepsakeRules` in `CrawlerLife` bytes `296..347` (`Size == 512`, `164`B spare), `ItemCategory.Personal` + 6 personal goods (`ItemType` `34..39`) with custom procedural `SpriteKit` art + 2 Forge recipes (`CarvedCharm`, `SilverBand`), `TradeStallData.GoodsCapacity` raised `32 -> 48` (save format `17 -> 18`, since `29/32` stall slots were already occupied), `WantTarget.Good` + `GiveGiftGoal`/`BuyGiftAction`/`GiveGiftAction` (`HasGift`/`GiftGiven`, `52/64` facts), conserved `2g` tavern dice wagers (`SimRandomSalt.Wager`), Mind tab tastes/keepsakes, fog-gated gift VFX/SFX, and live DoD `AGiftFromTheHeart`.
  3. **Plan 3 — Relationship Stages, Romance, Bonds & the Gate (`L6`, `LG2`)**: **DONE (2026-12-23, `feat/life2-bonds`, plan deleted at close-out).** `BondStageTable`/`BondRules` hysteresis & romance checks (`SimRandomSalt.Romance = 29`), `CrawlerLife` Partner block (`28`B at `348..375`, `136`B spare untouched for `LIFE-3`, zero format bump from `18`), 8 L6 thoughts (`50..57`), `BondChanged`/`PartnerFormed`/`PartnerEnded` chronicle prose, systemic bond effects (leisure, `WithPartner`, shared days off, altruism/rescue, Nemesis partner-grudge, gift targeting), dossier stage badges/known-taste hints/Follow toggle, fog-safe selected-crawler 9-bead map bond arcs, `BondScenes` `PartnerFormed` scene + `"Partners!"` popup + `StingMilestone`, dismissible dawn `MorningCard` (`ClientOptions.MorningCard`), and live DoDs `TwoCrawlersBecomePartners` + `LifeTwoTogether`.
- **Track**: Track A: Core Simulation & Cognition Engine. Its KNI client UI (`Simpiens.Presentation` + `Simpiens.Client`) is built alongside each milestone.
- **Milestone**: Production Milestone 6, A Living Outpost (`docs/ROADMAP.md` §3).
- **Source**: The Living Crawlers proposal (2026-11-15): its L4–L6, its scene of Crawler A's day off, and the deferred questions (`Q7`, `Q10`, `Q11`, `Q12`) and items handed forward in [`docs/epics/epic-life-1.md`](epic-life-1.md) §5.
- **The numbers**: [`docs/life-model.md`](../life-model.md), extended with L4–L6 rules and gate-seed measurements as each plan lands.
- **Preceding**: [`Epic LIFE-1`](epic-life-1.md) (`COMPLETED`), [`Epic PLACES`](epic-places.md) (`COMPLETED`), and **Milestone 6A** ([`Epic UI-6`](epic-ui-6.md), [`Epic ATMOSPHERE`](epic-atmosphere.md), [`Epic AUDIO`](epic-audio.md) + Stabilization Pass, merged PR #35).
- **Builds on**:
  - **Life record (`CrawlerLife`, 512 bytes, format 15):** bytes `296..511` (`216` spare bytes) already reserved specifically for LIFE-2 and LIFE-3.
  - **Affinity matrix (`AffinityRecord`, 12 bytes):** per-peer `(Warmth, Trust, Fear, Respect, InteractionCount, LastInteractionTick)` saved in `CrawlerSave.Affinities` and copied into `AgentMemorySnapshot`, with **3 unused zeroed padding bytes** (`_padding0..2`).
  - **Cognition & GOAP:** `MotiveModel`, `GoalSelector`, `WantTable` / `FulfilWantGoal`, `Leisure` scoring (`VenueDefinition`), `StateFact` (`50` of `64` bits used), `SimRandomSalt` (`1..24` used).
  - **Client & Audio (Milestone 6A):** `DossierModel` (Crawler / Mind / Today tabs), `WorldEffects` (particles & popups), `WorldAudioDirector` (stings & spatial SFX), `SceneDirector` (dynamic bubbles & portraits), `SelectionModel` + `Keys.F` follow camera, `AlertModel` & `ChronicleCategories`.
- **Following**: `Epic LIFE-3` (L7–L9: aspirations, petitions, living fauna/NPCs, series gate), Milestone 6B (`Epic SHELL`, `Epic ART`), then `Epic 12` (The Descent, Milestone 7).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Very Complex** as an epic. Replacing wholesale gossip changes how map knowledge spreads across every seed; gifting adds a new economic gold sink and two GOAP actions; romance and persistent bonds have no precedent in the codebase. Each milestone is stamped in §2.4, and each implementation plan breaks its milestone down into `Basic` and `Possibly Complex` steps.

---

## 0. Producer Intent & Decisions (Q1–Q10 by Exception)

**The scene from the producer's brief (2026-11-15):**
> Crawler A finishes a quest and takes the next day off. He shops at the market and chats with Crawler C. He spends the afternoon at the tavern. At dusk he gives Crawler B a gift, and they become lovers. *"Crawler A didn't do any fighting today, but this day was more meaningful than any other day for him."*

`Epic LIFE-1` and `Epic PLACES` delivered the windfall, the day off, the Tavern Hall, the market browse, and the dossier's Mind/Today tabs. **Epic LIFE-2 delivers the second half of the scene:**
- the chat with C that actually teaches A something about the outpost or about B (**L4**);
- shopping at the market for a personal good that matches taste and gifting it to B as a keepsake (**L5**);
- the bond that forms when B says yes — and visibly changes how A and B live, spend evenings, defend each other, and grieve (**L6**).

### Producer Questions (Defaults Stand by Exception)

| # | Question | Default (Recommended) | Alternative |
| :-: | :--- | :--- | :--- |
| **Q1** | **Save format & storage** | **Zero save-format bump (`CurrentFormatVersion` stays `17`).** Reclaim `AffinityRecord`'s 3 zeroed padding bytes (`_padding0..2`, keeping `sizeof == 12`) for per-peer `BondStage`, `KnownFactFlags`, and `TalkFlags`; lay out `Taste` (4B), `Keepsakes` (2×24B = 48B), and `Partner/Courtship` (28B) in `CrawlerLife` bytes `296..375` (80B of 216 spare, leaving **136B** free for `LIFE-3`). All zero-defaulted so older saves read cleanly. | Bump to format `18` with a new `SocialSave` block in `SessionSave`. |
| **Q2** | **Knowledge transfer replacing whole-map gossip** | `MapShare` transfers up to **3 freshest/highest-value unknown spatial sightings** per conversation (prioritizing resources, hazards, lairs, and venues the listener lacks), instead of dumping the entire `SpatialMemoryMap`. Cooldowns stay `300` ticks off-hearth / `100` ticks at hearths & tavern tables so supply loops and scout reports stay reliable across all 23 gate seeds. | Transfer only 1 sighting per talk (slower spread, higher risk to early-day supply loops). |
| **Q3** | **Pair chemistry** | **Pure deterministic symmetric score** in `[-1, +1]` from `(seed, min(idA, idB), max(idA, idB))`, personality complementarity/similarity, and shared passions on `SimRandomSalt.Chemistry` (25) — **0 saved bytes**. Bell-shaped around neutral (`-0.25..+0.45`); ~15% click strongly (`>= 0.55`), ~10% rub wrong (`<= -0.35`). | Personality distance only, with no seeded spark. |
| **Q4** | **Personal goods & workshop tie-in** | **6 personal goods** (`ItemCategory.Personal = 1u << 14`, `ItemType` `34..39`: `SpicedCake`, `CarvedCharm`, `WovenScarf`, `GlassCurio`, `SilverBand`, `PressedBloom`), one per `TasteTag` (`Sweet`, `Crafted`, `Warm`, `Curious`, `Finer`, `Wild`). Caravan brings modest stock to the stall (priced via existing `MerchantWindow`); `CarvedCharm` (ore + hide) and `SilverBand` (ore + glowstone) are also forgeable at the Forge so player workshops participate. | Caravan-only personal goods with no new Forge recipes. |
| **Q5** | **Keepsake slots** | **2 keepsake slots** per crawler in `CrawlerLife` (`48` bytes). Loved gifts and partner gifts are kept as keepsakes (giver `EntityId`, item, grade, tick) shown in the Dossier Mind tab; a 3rd keepsake replaces the oldest non-partner keepsake. | 1 keepsake slot per crawler. |
| **Q6** | **Dice wagers (deferred LIFE-1 D12)** | **Yes, in L5:** when 2+ crawlers finish a tavern `Dice` spell with >= `10g` each, a small `2g` friendly wager moves between their purses on `SimRandomSalt.Wager` (strictly conserved, zero minting). | Keep tavern dice free of gold transfers. |
| **Q7** | **Romance eligibility & pairing (proposal Q7)** | Any two non-drifter residents who are both unpartnered, meet mutual affinity (`Warmth >= 55`, `Trust >= 45`), positive chemistry (`>= 0.15`), and stable mood (not `Breaking`/`Grieving`) may court (`Courting`) and pair (`Partner`), regardless of look/lineage. Monogamous (1 partner slot; re-eligible after bereavement cooldown). | Allow drifter romances or add explicit orientation rolls. |
| **Q8** | **What a bond changes (proposal Q10)** | **Systemic gameplay impact:** (1) `CloseFriend`/`Partner` boost `Leisure` venue score when the other is present and prefer sharing days off; (2) stronger `AidCompanion` & `Rescue` priority; (3) deeper grief on partner death (`PartnerDied`, `-30` / 10 days) and stronger avenger grudge against a Nemesis creature that downed their partner; (4) `Rival`s avoid sharing tables and trigger extra contention frustration; (5) sharing a venue/hearth with a partner grants `"With {0}"` (`+3`). | Cosmetic badges and thoughts only. |
| **Q9** | **Breakups & drift (proposal Q11)** | **Hysteresis protects bonds:** ordinary affinity fade never dissolves a `Partner` or `CloseFriend` overnight. `Partner` transitions to `ExPartner` only if mutual warmth falls below `0` (repeated hostility/neglect) or to `Bereaved` on death/departure, leaving a 5-day thought. | Lifetime permanent bonds once partnered. |
| **Q10** | **Player visibility: Dossier, Bond Lines, Follow & Morning Card (proposal Q12)** | (1) Bond stage tags & known-taste hints on Dossier affinity rows, Taste & Keepsakes in Mind tab, and a one-click **Follow** toggle wired to existing `SelectionModel.Follow` (`Keys.F`); (2) subtle fog-safe **bond arcs** on the map for the *selected* crawler only (Partner rose-gold, CloseFriend teal, Rival muted crimson — 0 clutter unselected); (3) `Confession`/`Partners` dynamic scene on `SceneDirector` + `StingMilestone` chime + gift heart particles; (4) dismissible **Morning Card** ("Yesterday at the outpost") at 06:00 Day 2+, gated by `ClientOptions.MorningCard` (`true` in desktop, `false` in legacy render tests, with its own render test). | Digest inside Ledger/Chronicle only (no dawn Morning Card). |

---

## 1. Goal

**The player promise:** watch crawlers form real, readable relationships that shape their lives. Two crawlers click over a table at the Tavern Hall and learn what each other likes; one buys a carved charm at the stall on a day off and gifts it at dusk; they become partners who seek each other out after expeditions, carry each other out of beetle lairs, and remember each other in the dossier and morning summary.

What `Epic LIFE-1` and `Epic PLACES` leave undone (verified against the live code, 2026-12-20):
1. **Gossip is a silent whole-map memory dump.** `AgentMemory.TryGossip` copies every entry of `SpatialMemoryMap` in one instant and grants a flat `+5 W / +10 T / -5 F / +5 R` regardless of who is talking, what they feel, or what they know.
2. **Crawlers cannot actually walk to a friend.** `TravelToPeerAction.cs` still emits `new WanderIntent(...)` — both `SocializeGoal` and LIFE-1's `SeeAFriend` want wander aimlessly instead of seeking a specific peer.
3. **Tavern tables don't host conversations.** Gossip only triggers inside `IdleIntentHandler` and `SocialDynamics.EvaluateHearthProximity` — crawlers sharing a Tavern Hall table during `RecreateIntent` never talk unless within 2.5 units of the hearth.
4. **Spare gold has no personal sink.** Beyond rations, gear, and tavern drinks, crawlers cannot buy personal goods, express taste, or give gifts.
5. **Relationships are four raw numbers with no narrative arc.** `Warmth: 80` behaves like `Warmth: 25` outside altruism/rescue thresholds; there are no friends, rivals, courtship, partners, or keepsakes.

---

## 2. Design

### 2.1 The Emergent Loop
1. **Seeking & Talking (L4):** When a crawler chooses `Socialize` or holds a `SeeAFriend` want, it picks a real reachable peer (weighted by affinity, chemistry, and want target) and walks to them — or talks naturally while seated at a hearth or tavern table.
2. **Topical Exchange & Social Facts (L4):** The pair selects a `ConversationTopic` (`MapShare`, `WorkAndCraft`, `TasteAndWants`, `VentAndComfort`, `BoastAndDeeds`, `GossipThirdParty`, `HeartToHeart`). Knowledge transfers in bounded bites (<= 3 unknown sightings), social facts stamp onto `AffinityRecord.KnownFacts` (e.g., A learns B loves `Crafted` goods or is grieving), and pair chemistry + mood decide whether the talk was Warm, Neutral, or Awkward.
3. **Shopping & Gifting (L5):** With spare gold on a leisure block or day off, crawlers browse and buy `Personal` goods matching their own taste (fulfilling a personal want) or matching a warm friend/crush's *known* taste (`BuyGiftAction` -> `GiveGiftAction`). The recipient reacts by taste match and stores a loved or partner gift as a keepsake in `CrawlerLife`.
4. **Stages, Romance & Consequences (L6):** Repeated warm talks, shared evenings, rescues, and gifts promote `AffinityRecord.Stage` (`Acquaintance -> Friend -> CloseFriend`, or `Rival` under repeated conflict). Eligible pairs with chemistry enter `Courting` and, after a heartfelt talk or loved gift passing the romance check, become `Partner`s — triggering a dynamic scene, chronicle beat, morning digest highlight, and lasting systemic pull across leisure, rescue, grief, and avenging.

### 2.2 Architectural Invariants & Rules
- **A1. Save format & fixed record layouts (Q1, amended in Plan 2 for stall capacity).**
  - **Amendment (2026-12-22, Plan 2 `L5.1`):** `TradeStallData.GoodsCapacity = 32` already held `29/32` goods in `EconomyTuning.Default.StallGoods`, so adding Q4's 6 personal goods (`35`, plus `ItemSystemProofTests`'s 36th) required raising `TradeStallData.GoodsCapacity` `32 -> 48` (`sizeof(TradeStallData)` `356 -> 516`, `sizeof(BusinessState)` `380 -> 540`) and bumping `SessionSaveHeader.CurrentFormatVersion` **`17 -> 18`** (following the exact precedent of formats 11 & 12).
  - **Social & life records kept zero-growth (Plans 1–3):**
    - `AffinityRecord` keeps `sizeof == 12` bytes: byte 5 = `BondStage`, byte 6 = `KnownFacts` (`byte` bitflags), byte 7 = `TalkFlags` (`byte`, last topic + rapport flags). All zeroed in older saves.
    - `CrawlerLife` keeps `Size == 512` bytes:
      - `296..299` (4B): `Taste` (`_tasteLike`, `_tasteDislike`, `_tasteSecondary`, `_romanceFlags`) — **landed in Plan 2 (`L5.0`)**
      - `300..347` (48B): `Keepsakes` (`2 × KeepsakeSlot` of 24B: `EntityId From`, `uint GivenAt`, `byte Item`, `byte Grade`, `byte Flags`, `byte _pad`) — **landed in Plan 2 (`L5.0`)**
      - `348..375` (28B): `Partner` (`EntityId _partnerId`, `uint _bondSince`, `uint _lastBondActionAt`, `byte _partnerKind`, `byte _giftsGiven`, `ushort _pad`) — **Plan 3 (`L6.0`), zero format bump from `18`**
      - `376..511` (136B): `_spare` untouched for `Epic LIFE-3`.
- **A2. Table-driven systems.** Every new system is a static, immutable table with a `*NamesTests` / validator guard and never-reused enum IDs: `ConversationTable`, `TasteTable`, `BondStageTable`, plus rows in `ThoughtTable`, `WantTable`, and `ItemCatalog`.
- **A3. Planner fact budget.** Currently `50 / 64` (`WantMet = 49`). `LIFE-2` adds **at most 2 facts**:
  - `HasGift = 50` (carries a personal good bought to give to a peer)
  - `GiftGiven = 51` (gave a gift this plan; never true in a built state)
  - `SocializeGoal` reuses `IsNearPeer` (5) / `HasExchangedGossip` (6). Total after `LIFE-2`: `52 / 64`, safely below the R1 61-fact guard.
- **A4. Seeded determinism & single writer.** New `SimRandomSalt` values:
  - `Chemistry = 25` (pair chemistry spark)
  - `Conversation = 26` (topic tie-break / talk variance)
  - `Taste = 27` (spawn taste draw)
  - `Wager = 28` (dice wager winner)
  - `Romance = 29` (courtship / partner acceptance check)
  - All social pair iteration sorts deterministically by `EntityId`. Zero off-thread writes; `AgentMemorySnapshot` carries `AffinityRecord`'s 3 reclaimed bytes automatically with zero extra allocations.
- **A5. Economy & soak integrity.** Personal goods trade exclusively through `IEconomyLedger` (no gold minting; dice wagers strictly conserve gold across participants' purses). Re-measure `EconomySoak` (`fair`, `greedy`, `generous`, `guild`, `crafting`, `hunting`, `tavern`) and `PopulationScalingProbe` (12/16/24/48 crawlers) at each plan's gate.
- **A6. Fog safety & Chronicle hygiene.** All map bond lines, gift particles, dynamic scenes, audio stings, and Morning Card entries respect fog visibility (`IsPositionCharted`) and `ChronicleIntensity` tiers (`Trivial` routine talks, `Notable` meaningful/rumour talks, `Dramatic` gifts/courtship/partnership/breakups) so the 2,048-event chronicle ring never drowns in routine chatter.
- **A7. Engine parity & zero steady-frame allocations.** Views read frames/models only (`ViewsWriteNothingTests`); `FrameAllocationTests` stays **0 bytes**; `Simpiens.Desktop -p:XnaFramework=MonoGame` compiles with **0 warnings**.

### 2.3 Milestones & Complexity Stamps

| Milestone | Plan | What the player sees | Core (engine-free simulation) | Client (KNI) | Complexity | Live DoD Scenario |
| :--- | :---: | :--- | :--- | :--- | :--- | :--- |
| **L4. Talk & Social Facts** | Plan 1 | Crawlers walk over to friends, chat at Tavern tables, share specific tips/rumours, click or have awkward talks; chronicle names the topic | `AffinityRecord` padding reclaimed (format 17 unchanged); `PairChemistry`; `ConversationTable` & `ConversationRules` (7 topics, <= 3 unknown sightings on `MapShare`, `KnownFacts` & third-party rumours); `TravelToPeerAction` real peer-seeking + `SeeAFriend`; `EvaluateVenueConversations`; thoughts (`AwkwardTalk`, `ComfortedBy`, `HeardGoodNews`) | Topic prose in `TemplateNarrativeFormatter` & `DayLogModel`; known social facts & chemistry hints in `DossierModel`; talk topic icon cues | **Possibly Complex** (split from epic's `Very Complex` into 4 phases of `Basic`/`Possibly Complex` steps; behaviour cut-over replaces gossip) | `ATalkTeachesSomething`: crawlers seek friends, exchange bounded sightings & social facts (taste/rumour), affinity diverges by chemistry, save mid-talk loads exact |
| **L5. Personal Goods, Taste & Gifts** | Plan 2 | Personal goods on the stall & in the Forge; crawlers shop on days off, buy thoughtful gifts for friends, treasure keepsakes, and toss 2g wagers at tavern dice | `TasteTable` & `CrawlerLife` taste/keepsake fields (format 17 unchanged); `ItemCategory.Personal` + 6 personal goods (`ItemType` 34–39) + 2 Forge recipes; `WantTarget.Good` + personal shopping & gifting wants; `GiveGiftGoal` + `BuyGiftAction` + `GiveGiftAction` (`HasGift`/`GiftGiven`); gift reaction thoughts & keepsakes; conserved dice wagers | Procedural `SpriteKit` icons/sprites for 6 personal goods; stall shelf & Merchant/Forge UI rows; Taste & Keepsakes in Dossier Mind tab; gift heart particle & chime | **Possibly Complex** (new items/art, 2 GOAP actions/facts, new gold sink measured on soak) | `AGiftFromTheHeart`: a crawler learns a peer's taste via L4 talk, buys a matching personal good at the stall, gives it, recipient stores it as a keepsake and mood/warmth jump; ledger balanced |
| **L6. Stages, Romance & Bonds** | Plan 3 | `Friend`/`CloseFriend`/`Rival`/`Courting`/`Partner` badges; confession dynamic scene; selected-crawler bond lines; Follow toggle; dawn Morning Card ("Yesterday at the outpost") | `BondStage` state machine with hysteresis; `CrawlerLife` partner/courtship block (format 17 unchanged); deterministic romance check (`SimRandomSalt.Romance`); systemic bond effects on `Leisure`, `AidCompanion`/`Rescue`, grief (`PartnerDied`), Nemesis avenging, and rival table avoidance | Bond stage badges & Follow toggle in Dossier/Inspector; selected-crawler fog-safe map bond arcs; `Confession`/`Partners` dynamic scene + `StingMilestone`; dismissible `MorningCard` digest | **Very Complex** (romance has no precedent; Plan 3 splits stage rules, systemic effects, dynamic scene, bond lines, and Morning Card into `Basic`/`Possibly Complex` steps with developer supervision on the romance rule) | `TwoCrawlersBecomePartners`: on the real outpost with nothing injected, two compatible residents talk, exchange a matching gift, court, become Partners, share an evening, and survive a save/load mid-courtship |
| **LG2. The Gate** | Plan 3 | The producer's brief scene emerging end to end in live play | Every LIFE-2 + LIFE-1 + PLACES scenario together on one seed (`LifeTwoTogether`), saved mid-evening; 23 gate seeds; full `EconomySoak`; `PopulationScalingProbe` at 12/16/24/48 crawlers | Clean container Client suite (pixel-exact Mesa baselines, 0 alloc bytes, MonoGame 0 warnings) + producer play session | **Possibly Complex** | `LifeTwoTogether`: day off + market shopping + talk + tavern evening + thoughtful gift + partnership + save/load on one seed |

---

## 3. Definition of Done

Done means talk, gifts, and bonds emerge naturally in the live `OutpostSession` with nothing injected (`docs/ROADMAP.md` §1B):
1. **Mechanism verified:** headless validators for `PairChemistry`, `ConversationTable` & bounded `MapShare`, `TasteTable` & `Keepsake` round-trip, `GiveGift` ledger conservation & dice wagers, `BondStage` transitions & hysteresis, and `SessionSave` byte-identical round-trips across format `18`.
2. **Live emergence demonstrated (headless in `Simpiens.Core.Tests`):** `ATalkTeachesSomething`, `AGiftFromTheHeart`, `TwoCrawlersBecomePartners`, and `LifeTwoTogether` pass on real outpost seeds using only typed player commands (never injecting affinity, taste knowledge, items, or bonds).
3. **Invariants & Parity:**
   - `SessionSaveHeader.CurrentFormatVersion == 18` (bumped once in Plan 2 for `TradeStallData.GoodsCapacity = 48`; Plans 1 & 3 add zero format bumps); `CrawlerLife.Size == 512` and `AffinityRecord` 12-byte layout pinned.
   - `StateFact` count <= `52 / 64`; `SlotNamesTests`, `BuildingNamesTests`, `ThoughtNamesTests`, `ConversationNamesTests`, `TasteNamesTests`, `BondStageNamesTests` pass.
   - `EconomySoak` holds its bands across all profiles; `PopulationScalingProbe` stays within budget at 12/16/24/48 crawlers.
   - `Simpiens.slnx` and `Simpiens.Desktop -p:XnaFramework=MonoGame` build with **0 warnings**; `scripts/test-client-in-container.sh` passes **100%** with `FrameAllocationTests` = **0 bytes**.
4. **Docs reconciled:** `docs/ROADMAP.md` first, then this spec, `docs/life-model.md`, `docs/economy-model.md` (personal goods sink), `AGENTS.md` (new table recipes), `.agents/curentfocus.txt`, and `.agents/architecture_history.md`.

---

## 4. Deferred and Out of Scope

| Item | Owner |
| :--- | :--- |
| Aspirations, the crawler who wants to become an artisan, player petitions (L7) | `Epic LIFE-3` |
| Creature daily cycles, ambient fauna, caravan merchant persona, drifter archetypes (L8) & series gate (L9) | `Epic LIFE-3` |
| Competing businesses setting their own prices (ROADMAP §3B Critical) | Future Economy Epic / Balance Pass |
| Title screen, multi-slot saves, onboarding checklist & full Settings modal | `Epic SHELL` (Milestone 6B) |
| LLM-authored dialogue / dynamic tavern rumours | `Epic N` (unscheduled) |
| Marriage ceremonies, households/children, inter-crawler brawls | Post-MVP / Out of scope (Living Crawlers proposal "left out") |

---

## 5. Risks & Mitigations

| Risk | Mitigation |
| :--- | :--- |
| Bounded `MapShare` slows resource/hazard discovery and breaks early gate-seed supply loops | Measure current sightings-per-day baseline in Plan 1 Phase 0; prioritize unknown resources/lairs/hazards in `MapShare` (up to 3/talk); verify all 23 gate seeds + `OutpostSupplyLoopScenario` immediately upon cut-over. |
| Personal goods siphon gold away from rations or gear, causing starvation or breaking `EconomySoak` | Personal shopping and gifting require spare gold above a safety floor (`Purse >= RationPrice * 3 + GoodPrice`) and never outrank hunger, rest, healing, or gear-for-danger (`MotiveModel` precedence). Measure every soak profile at Plan 2's gate. |
| Romance happens too rarely to witness in a 5-day play session, or pairs the whole outpost on Day 1 | Measure natural courtship/partner incidence across all 23 gate seeds over 7–14 game days in Plan 3; tune chemistry + warmth thresholds so ~1–3 pairs form organically in an outpost week without flooding Day 1. |
| Chronicle ring (`2,048`) overflows with richer conversation lines | Routine talks emit `ChronicleIntensity.Trivial`; only topic discoveries, rumours, gifts, and bond transitions emit `Notable`/`Dramatic`. Measure daily chronicle lines in `MeasureSocialBaseline` before and after L4. |
| O(N²) social proximity checks hurt tick throughput at 48 crawlers | Keep conversation cooldown checks cheap (`CanConverseWith`), bound pair scans per venue/hearth with preallocated buffers (0 allocations), and verify with `PopulationScalingProbe` at 12/16/24/48 crawlers. |

---

## 6. Pre-Draft Findings (Codebase Audit, 2026-12-20)

- **F1. `TravelToPeerAction` is still a placeholder.** ~~`dotnet/Simpiens.Core/Cognition/Planning/Actions/TravelToPeerAction.cs:23` returns `new WanderIntent(...)`~~ **RESOLVED in Plan 1 (`L4.4`)**: `SocialTargeting` + `SeekPeerIntent` + `SeekPeerIntentHandler` walk to a real reachable peer (prioritizing `WantTarget.Friend`), with `SocializeGoal.LonelyThreshold = 45f` avoiding a tick-2 Road Gate pileup.
- **F2. Tavern tables never host conversations.** **RESOLVED in Plan 1 (`L4.3`)**: `SocialDynamics.EvaluateVenueConversations` pairs awake crawlers actively recreating (`RecreateIntent { Begun = true }`) at non-hearth venues within `3.0f` reach on a `100`-tick cooldown.
- **F3. Whole-map `TryGossip` dumps the entire `SpatialMemoryMap` with fixed affinity deltas.** **RESOLVED in Plan 1 (`L4.2`–`L4.3`)**: replaced in live paths by `ConversationRules.TryConverse` (`ConversationTable`: 7 topics, bounded `<= 3` sightings on `MapShare` + 1-sighting sparse safety net, `PairChemistry`-driven Warm/Neutral/Awkward outcomes, `KnownFact` stamping, bounded third-party rumours).
- **F4. `AffinityRecord` already has 3 unused padding bytes.** **RESOLVED in Plan 1 (`L4.0`)**: reclaimed as `BondStage`, `KnownFact`, and `TalkFlags` keeping `sizeof(AffinityRecord) == 12` and save format `17` unchanged.
- **F5. `CrawlerLife` has 216 spare bytes starting at offset 296.** **RESOLVED in Plans 2 & 3 (`L5.0`/`L6.0`)**: Taste (4B, `296..299`), Keepsakes (`2 × 24B`, `300..347`), and Partner block (`28`B, `348..375`) claimed 80B total, leaving `136`B untouched (`376..511`) for `Epic LIFE-3` with `CrawlerLife.Size == 512` unchanged.
- **F7. `TradeStallData.GoodsCapacity = 32` had `29/32` slots occupied prior to Plan 2 (2026-12-22).** **RESOLVED in Plan 2 (`L5.1`)**: raised `GoodsCapacity` `32 -> 48` (`TradeStallData` `516`B, `BusinessState` `540`B) and bumped `SessionSaveHeader.CurrentFormatVersion` `17 -> 18`, giving room for Q4's 6 personal goods (`35` total) plus future catalog growth without affecting `CrawlerLife` (`512`B) or `AffinityRecord` (`12`B).
- **F6. Camera follow (`Keys.F` / `SelectionModel.Follow`) already exists.** **RESOLVED in Plan 3 (`L6.4`/`L6.6`)**: added one-click `Follow / Following` toggle on the Dossier header alongside the Inspector's Follow button, plus clickable actor jump rows (`FindOnMap`) in `MorningCardView`.
