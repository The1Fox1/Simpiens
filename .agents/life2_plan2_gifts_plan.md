# Epic LIFE-2 Plan 2: Personal Goods, Taste, Keepsakes & Gifts (`L5`)

- **Epic:** [Epic LIFE-2: Talk, Gifts and Bonds](../docs/epics/epic-life-2.md) (`ACTIVE`; Plan 1 `L4` done on `feat/life2-talk`)
- **Branch:** `feat/life2-gifts` (to be cut from `main` once Plan 1 PR merges, or stacked cleanly if instructed)
- **Scope:** Milestone **L5** — crawler tastes (`TasteTable`), `CrawlerLife` taste & keepsake slots (format `17` unchanged), 6 personal goods (`ItemCategory.Personal`, `ItemType` `34..39`) + 2 Forge recipes, shopping wants (`WantTarget.Good`), thoughtful gifting (`GiveGiftGoal` + `BuyGiftAction` + `GiveGiftAction`, `HasGift`/`GiftGiven`), keepsake thoughts & Mind-tab surfacing, gift VFX/SFX, and conserved `2g` tavern dice wagers.
- **Complexity:** **Possibly Complex** (splits L5 into 4 focused phases of `Basic` and `Possibly Complex` steps; zero `Very Complex` steps; `CrawlerLife` stays 512B and `AffinityRecord` stays 12B, while `TradeStallData.GoodsCapacity` rises `32 -> 48` in Phase 1 Step 4 because 29/32 stall slots are already occupied and 6 personal goods need 35 slots, bumping save format `17 -> 18`; adds exactly 2 `StateFact` bits (`50 -> 52 / 64`); golden re-recorded once in its own commit when live personal-goods stock & shopping activate).
- **Invariants:**
  - `CrawlerLife.Size == 512` unchanged; `sizeof(AffinityRecord) == 12` unchanged; `sizeof(KeepsakeSlot) == 24` pinned; `TradeStallData.GoodsCapacity = 48` (`sizeof(TradeStallData) == 516`, `sizeof(BusinessState) == 540`) in Phase 1 Step 4 with `SessionSaveHeader.CurrentFormatVersion = 18` (pre-flight audit caught 29/32 stall slots already occupied before adding Q4's 6 personal goods).
  - `StateFact` count rises from `50` to `52 / 64` (`HasGift = 50`, `GiftGiven = 51`), safely under the R1 61-fact guard.
  - Strict gold conservation through `IEconomyLedger` (personal goods & dice wagers mint zero gold; `EconomySoak` holds all 21/21 bands).
  - Zero steady-frame allocations (`FrameAllocationTests` = 0 bytes) and `0 warnings` on both KNI (`Simpiens.slnx`) and MonoGame (`Simpiens.Desktop -p:XnaFramework=MonoGame`).

---

## Phase 0: Taste, Keepsakes Layout & New Salts (`L5.0`)

**Complexity:** **Basic** (pure table + reclaiming 52 bytes of `CrawlerLife._spare` + RNG salts; behaviour-neutral until spawn draw wires in Phase 1; golden 3/3 exact).

1. **Define `TasteTag` & immutable `TasteTable`** `[Basic]`
   - Create `Simpiens.Core/Simulation/Life/TasteTable.cs` with 6 tags (`Sweet = 1`, `Crafted = 2`, `Warm = 3`, `Curious = 4`, `Finer = 5`, `Wild = 6`), display words, and personality/passion affinities used when drawing a crawler's favorite & disliked taste.
   - Add `TasteNamesTests` (guarding table-driven usage) and `TasteValidator`.
2. **Lay out `Taste` (4B) and `Keepsakes` (2 × 24B = 48B) in `CrawlerLife` bytes `296..347`** `[Basic]`
   - Define `[StructLayout(LayoutKind.Sequential)] public struct KeepsakeSlot` (`EntityId From`, `uint GivenAt`, `byte Item`, `byte Grade`, `byte Flags`, `byte _pad` = 24 bytes) and `KeepsakeSlots` (`InlineArray(2)`).
   - Map `CrawlerLife` bytes `296..299` to `_tasteLike`, `_tasteDislike`, `_tasteSecondary`, `_romanceFlags` and `300..347` to `_keepsakes`, reducing `SpareBytes` from `216` to `164` (`Size == 512` unchanged; older saves read `0` as none).
   - Add `KeepsakeRules.Record(...)` (loved or partner gifts kept; 3rd keepsake replaces oldest non-partner keepsake) and pin `Marshal.SizeOf<KeepsakeSlot>() == 24` and `CrawlerLife.Size == 512` in `EconomySerializationValidator`.
3. **Reserve deterministic RNG salts for L5** `[Basic]`
   - Add `SimRandomSalt.Taste = 27` and `SimRandomSalt.Wager = 28` in `SimRandom.cs`.
   - Verify `golden check` **3/3 exact** and `EconomySerialization` / `SessionRestore` pass.

---

## Phase 1: Personal Goods, Forge Recipes, Thoughts & Procedural Art (`L5.1`–`L5.2`)

**Complexity:** **Possibly Complex** (6 new items across `ItemCatalog`, `Caravan`, `RecipeBook`, `SpriteKit` art pins, and `ThoughtTable`; unwired from live shopping goals until Phase 2).

4. **Add `ItemCategory.Personal` and 6 personal goods (`ItemType` `34..39`) + 2 Forge recipes** `[Possibly Complex: cross-cutting item, caravan, recipe, and art registration]`
   - Add `ItemCategory.Personal = 1u << 14` and `ItemType` `34..39`: `SpicedCake` (`Sweet`), `CarvedCharm` (`Crafted`), `WovenScarf` (`Warm`), `GlassCurio` (`Curious`), `SilverBand` (`Finer`), `PressedBloom` (`Wild`).
   - Associate each good's `TasteTag` on `ItemDefinition` (read-only data, no switch tables).
   - Add modest caravan supply terms (`CaravanTerms` with low stock caps, e.g. 2–3 per caravan) so personal goods appear on the stall without crowding out rations or gear, plus `RecipeBook` Forge recipes for `CarvedCharm` (1 `IronOre` + 1 `Hide`) and `SilverBand` (1 `IronOre` + 1 `Glowstone`).
   - Add procedural `SpriteKit` item shapes/palettes for all 6 goods (`ItemShapes` / `ItemCatalog`), verify `ArtCompletenessTests` & `ItemCatalogValidator`, inspect the art review sheet, and re-record art pins in their own check.
5. **Add L5 gift & keepsake thoughts to `ThoughtTable` and draw spawn tastes** `[Basic]`
   - Add rows in `ThoughtTable.cs` (`LovedGift = 44` `+7 / 24h / "Loved {0}'s gift"`, `ThoughtfulGift = 45` `+4 / 16h / "A gift from {0}"`, `AwkwardGift = 46` `-2 / 8h / "An odd gift from {0}"`, `GaveAGift = 47` `+4 / 12h / "Gave {0} a gift"`, `TreatedMyself = 48` `+3 / 10h / "Treated myself at the stall"`, `WonAtDice = 49` `+2 / 6h / "Won at dice"`).
   - Draw deterministic `(Like, Dislike)` tastes at resident/drifter spawn on `SimRandomSalt.Taste` (27) in `SessionBuilder` / `AgentState` initialization (drifting from zero so older saves fall back cleanly via `TasteRules.EffectiveLike`).
   - Update `ThoughtNamesTests` and `ThoughtsValidator`.

---

## Phase 2: Shopping Wants, Thoughtful Gifting & Tavern Dice Wagers (`L5.3`–`L5.5`)

**Complexity:** **Possibly Complex** (2 new `StateFact`s, new GOAP goal/actions/handlers, ledger-conserved gifting & dice wagers, and single golden re-record + economy soak verification).

6. **Add `WantTarget.Good` + personal shopping & gifting wants** `[Possibly Complex: want arising & FulfilWant integration]`
   - Add `WantTarget.Good = 4` and two rows in `WantTable`: `TreatMyself` (`SpareGold` on leisure/day off -> buy own-taste personal good at stall) and `GiftForAFriend` (warm friend >= 30 with spare gold -> buy & give a matching personal good; names friend in `WantSlot.Friend`).
   - Gate strictly behind a spare-gold safety floor (`Purse >= RationPrice * 3 + GoodPrice`) so personal shopping never starves a crawler or starves gear buying.
7. **Implement `GiveGiftGoal`, `BuyGiftAction`, `GiveGiftAction` & `GiveGiftIntentHandler`** `[Possibly Complex: new GOAP goal/actions, 2 StateFacts, ledger trade & keepsake storage]`
   - Add `StateFact.HasGift = 50` and `StateFact.GiftGiven = 51` (`52 / 64` total).
   - `BuyGiftAction`: chooses a personal good in stall stock matching the recipient's *known* taste (`KnownFact.Taste` learned via L4!) if known, else an affordable personal good; buys through `IEconomyLedger` (`TradeStall` transaction, strict conservation).
   - `GiveGiftAction` / `GiveGiftIntentHandler`: paths to the recipient peer (`SeekPeer` reach `2.4f`), transfers the personal good (or consumes/stores as keepsake), grades reaction (`Loved` if matches `Like`, `Awkward` if matches `Dislike`, else `Thoughtful`), updates affinity (`Warmth`/`Trust`), stamps `KnownFact.Gifted`, saves loved/partner gifts in `KeepsakeSlots`, applies thoughts (`LovedGift`/`ThoughtfulGift`/`AwkwardGift` + `GaveAGift`), and records a `ChronicleEvent` (`Dramatic` for loved gifts, `Notable` for regular gifts) formatted cleanly by `TemplateNarrativeFormatter`.
   - Add `GiftingValidator` proving taste matching, keepsake storage & replacement priority, ledger gold conservation, and 0-byte steady execution.
8. **Add conserved `2g` tavern dice wagers (Q6)** `[Basic]`
   - When a tavern `Dice` spell finishes in `RecreateIntentHandler` and 2+ crawlers seated at the tavern dice table hold `>= 10g`, pick winner deterministically on `SimRandomSalt.Wager` (28) and transfer `2g` between purses through `IEconomyLedger` (`DiceWager`, strictly conserved, 0 minting, `WonAtDice` thought).
   - Add unit test in `GiftingValidator` proving conservation and determinism.
9. **Measure `EconomySoak` (21/21), `PopulationScalingProbe` & re-record golden once** `[Possibly Complex: verifying new gold sink against soak bands]`
   - Verify all 21/21 `EconomySoak` profiles (`0` starving, `0` collapses, `0` ledger violations), `PopulationScalingProbe` (12/16/24/48 crawlers), and full `Simpiens.Core.Tests`.
   - Re-record `Baselines/golden-world-hash.txt` in its own dedicated commit (`chore(golden): re-record golden hashes for L5 personal goods and gifts`).

---

## Phase 3: Client Surfacing, Gift Juice, Live DoD & Plan 2 Gate (`L5.6`–`L5.8`)

**Complexity:** **Possibly Complex** (Merchant/Forge UI rows, Dossier Mind Taste & Keepsakes section, gift particle & audio cue, live `AGiftFromTheHeart` scenario, container verification).

10. **Surface Taste, Keepsakes, Personal Goods shelf & Gift VFX/SFX in Client** `[Possibly Complex: UI & zero-alloc verification]`
    - Dossier `Mind` tab: show crawler's favorite/disliked taste (`"Likes: Crafted · Dislikes: Sweet"`) and keepsake list (`"Carved Charm from Mara"`), keeping 720p fit (`WindowSizeTests` & `UiTextTests`).
    - Verify `MerchantWindow` & `StationWindow` (Forge) display personal goods and the 2 new Forge recipes cleanly with their `SpriteKit` icons.
    - Trigger warm heart/sparkle popup in `WorldEffects` and gentle gift chime in `WorldAudioDirector` (fog-gated!) on gift chronicle events.
    - Verify `FrameAllocationTests` = **0 bytes** and `ViewsWriteNothingTests` passes.
11. **Add live DoD scenario `AGiftFromTheHeart` (`GiftScenarioTests`)** `[Possibly Complex: live headless emergence proof]`
    - On the real `OutpostSession` (nothing injected, real caravan stock & L4 conversations):
      - A resident learns a peer's taste (`KnownFact.Taste`) via an L4 conversation;
      - Buys a matching personal good at the outpost stall with spare gold;
      - Walks to the peer and gives it;
      - Recipient receives `LovedGift`, stores the keepsake in `CrawlerLife.Keepsakes`, gains Warmth/Trust, and a mid-session save/load preserves both taste and keepsake slots byte-for-byte with `0` ledger violations and `0` day failures.
12. **Plan 2 Verification Gate & Close-out** `[Basic]`
    - Verify `Simpiens.slnx` (**0 warnings**), `Simpiens.Desktop -p:XnaFramework=MonoGame` (**0 warnings**), `golden check` (**3/3**), `Simpiens.Core.Tests` (**100%**), `EconomySoak` (**21/21**), clean `scripts/test-client-in-container.sh` (**100%** after visually inspecting any updated PNG baselines).
    - Reconcile `docs/ROADMAP.md`, `docs/epics/epic-life-2.md`, `docs/life-model.md`, `docs/economy-model.md`, `AGENTS.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`, and draft **Plan 3 (`L6` + `LG2`)**.
