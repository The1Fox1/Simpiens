# Epic 11: Skills, the Heart and Engine of a Crawler

- **Status**: COMPLETED (2026-11-23). The producer's play session passed: "All of this is a pass", with S7's and S8's looks within it and the developer's review of the supervised S7.1–S7.3, S8.1 and S8.3; of the dynamic scenes' speech bubbles, which the epic's moments now raise often: "an unexpected but nice touch". Plans 3 and 4 merged into `main` the same day as one PR, #27, from `feat/epic11-masterworks`, which carries plan 3's commits ("merge and close it out"). ACTIVE from 2026-11-16: the producer gave the go for plan 1: "Economy flukes are tolerable until they completely ruin our testing scenarios. For now proceed with epic 11 Craft". Plan 1, Craft (S0–S3), is done on `feat/epic11-craft`: S0–S3 by 2026-11-17, at the producer's "Complete S2-S3 I will review afterwards"; the review, with S1's look, passed the same day ("This looks good. Let's wrap it up with C.1 and C.2"); closed out on 2026-11-18 and merged as PR #25 on 2026-11-19, on the producer's word. Plan 2, Technique and Calling (S4–S5), was drafted the same day and executed at once while the producer was away ("After drafting plan 2 you will begin immediate execution and will attempt to complete it"), on `feat/epic11-technique`: S4 and S5 done and closed out on 2026-11-19. At the producer's first look at S4 they asked for a skill tree to sponsor from, and the technique tree was built (D25); the look passed and plan 2 merged as PR #26 on 2026-11-20 ("This is great. PR plan 2 into main and then draft up plan3"). Plan 3, Legend (S6–S7), was drafted the same day on `feat/epic11-legend`; at the producer's go ("Proceed with legend plan") S6, first legends, was done the same day. At "Let's finish up the legend plan" (2026-11-22), which read S6's look as passed, S7, named creatures, was done and the plan closed out; S7's look and the review of S7.1–S7.3 passed within the play session. Plan 4, Masterworks and the gate (S8–S9), was drafted the same day, before plan 3 merged, at the producer's "Write up the implementation plan for Masterworks and proceed on work once it's ready", on `feat/epic11-masterworks` (cut from `feat/epic11-legend`): S8, masterworks, and S9, the gate, were done that day and the plan closed out; the play session passed on 2026-11-23. QUEUED from 2026-11-15, when the producer asked for it: "create a new Epic focused on the Skill system heart and engine". It follows Epic 10, which ends with Part 3. Its questions (§0) are defaults that stand by exception.
- **Plans** (2026-11-16, at the producer's "Prepare to work on Epic 11. Decide how many implementation plans you will need ... and have the first one drafted and ready to start"):
  - **Four,** one PR each, along the epic's layers: Craft (S0–S3), Technique and Calling (S4–S5), Legend (S6–S7), Masterworks and the gate (S8–S9). Why four, the order and the shared rules were in the plans' index, deleted at the epic's close-out with the plans (git keeps them: `git log --diff-filter=D -- .agents/`).
  - **The first, Craft,** ran from the producer's go (2026-11-16) to its close-out (2026-11-18). Its decisions are D1–D12 below, its findings F1–F8 in §7, its numbers in `docs/skills-model.md` §5, and its summary in `.agents/architecture_history.md`. The plan itself is deleted (git keeps it).
  - **The second, Technique and Calling,** ran on 2026-11-19 while the producer was away, and merged as PR #26 on 2026-11-20 after the S4 look and its technique tree. Its decisions are D13–D25 below, its findings F9–F12 in §7, its numbers in `docs/skills-model.md` §3.6–§3.8 and §5.6–§5.8, and its summary in `.agents/architecture_history.md`. The plan itself is deleted (git keeps it).
  - **The third, Legend,** ran from the producer's go (2026-11-20) to its close-out (2026-11-22). Its decisions are D26–D37 below, its findings F13–F17 in §7, its numbers in `docs/skills-model.md` §3.9 and §5.9–§5.13, and its summary in `.agents/architecture_history.md`. The plan itself is deleted (git keeps it).
  - **The fourth, Masterworks and the gate,** was drafted and run on 2026-11-22, before plan 3 merged, on the producer's word, on a branch cut from plan 3's; the two merged into `main` as one PR, #27, after the play session passed (2026-11-23). Its decisions are D38–D48 below, its findings F18–F19 in §7 (F16 fixed), its numbers in `docs/skills-model.md` §5.14–§5.16, and its summary in `.agents/architecture_history.md`. The plan itself is deleted (git keeps it), and the index with it.
- **Track**: Track A: Core Simulation & Cognition Engine. Its UI is the KNI client's and is built here, as Epic 10 folded in UI-3 to UI-5.
- **Milestone**: Production Milestone 5, Skills and Careers (ROADMAP §3; Q2).
- **Source**: the research paper [Simpiens Skill System: Research and Long-Term Vision](https://claude.ai/artifact/5mqWWaE3F87kz45EQXuYbR) (Claude Doc, 2026-11-15). This draft starts from its five layers and its questions SQ1–SQ12, and replaces its staging (S1–S4) with the milestones in §2.4.
- **The numbers:** [docs/skills-model.md](../skills-model.md), the skills' rules and measurements, kept up to date as each milestone lands.
- **Preceding**: [Epic 10 Part 3](epic-10-part-3.md), whose K9 laid the skill foundation and K9.8 its seam. **Builds on**:
  - K9: seven skills as a table, practice, levels 0–10 in four bands, what a level does;
  - K9.8: `SkillWork`, the effective level (`CrawlerSkills.Level`) and `PracticeSource`;
  - the equipment table (K1), creatures and lairs (K2), death and rescue (K5), hunts (K6), the guild's Clear order (K7);
  - Epic UI-Beta's portraits and dossier, and the chronicle.
- **Following**: the life core, [Epic LIFE-1](epic-life-1.md) to LIFE-3 (Milestone 6, A Living Outpost, since 2026-11-23), then Epic 12, the descent (Floor 2 and moving the outpost; Milestone 7), not drafted.
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Very Complex** as an epic: its size, systems with no precedent (techniques, callings, named creatures, unique items) and saved state across core and client. Each milestone is stamped in §2.4. The plan splits the Very Complex ones and names the steps the developer supervises.

---

## 0. Producer intent and decisions

**The request (2026-11-15):**
> I want you to create a new Epic focused on the Skill system heart and engine. [...] After Epic 10 we will move onto Epic 11 which will be re written as the skills epic.

**The research brief behind it (2026-11-15):**
> As an RPG systems skills are often the cornerstone of gameplay [...] most importantly when done right they are just plain fun. [...] Assume that the game will lean towards deep rather than simple. You should be thinking beyond raw mechanics and truly think about what would be exciting for a player to see and experience.

**The Nemesis system (2026-11-15):** the producer moved it from "avoid" to "emulate": "its a great system we can emulate while still adhering to the patent." Every claim of US10926179B2 needs an avatar the player operates; Simpiens has none (Q13).

**What "heart and engine" means here.** K9 gave every crawler numbers. This epic gives it:
- a nature: passions beside its talents;
- choices: a technique at each band;
- an identity: a calling;
- a history: its legend, and the creatures that remember it.

The engine is what carries them: tables, one saved record of who a crawler has become, practice sources and K9.8's seam.

**The research paper's layers, and where each lands:**

| Layer | Whose hand | In this epic | Later |
| :--- | :--- | :--- | :--- |
| **Craft** | The crawler's, by doing | Passions, practice by challenge, the mastery budget, upkeep, teachers | Rust, only if specialists fail to emerge (Q5) |
| **Technique** | The crawler's, by nature; the patron sponsors | All of it: a choice at each band, sponsorship | — |
| **Calling** | Emerges from bands and techniques | Titles, party roles, capstones, Leadership | Ambitions; retirement into staff |
| **Doctrine** | The patron's | — | The guild's web, after rival guilds and the descent |
| **Legend** | The world's | Deeds, epithets, scars, earned traits, named creatures, masterworks | The hall's wall of the dead and the retired |

### The questions
Every row is a default that stands by exception.

| # | Question | Default | Alternative |
| :-: | :--- | :--- | :--- |
| Q1 | **Scope** | Craft, Technique, Calling and Legend, as the table above. Doctrine and careers wait for rival guilds and the descent. | Doctrine now too: it needs renown and rivals, which don't exist yet |
| Q2 | **Home and milestone** | Milestone 5, "Skills and Careers", after Part 3 closes Milestone 4. The descent (Epic 10 Part 4 until 2026-11-15) becomes Epic 12, in Milestone 6. | Epic 11 between milestones, as UI-Beta was, with the descent staying Milestone 5 |
| Q3 | **Who picks a technique** | The crawler, by its nature, on its own seed. The patron may sponsor another for gold, and trust and nature decide whether it takes it. | The patron picks for guild members; residents pick for themselves |
| Q4 | **Levels** | Keep 0–10 and the four bands. A technique choice at each band above Novice: three per skill. | 0–20, RimWorld's range |
| Q5 | **Rust** | None. A band once reached is never lost. | Decay above Journeyman, RimWorld's way |
| Q6 | **Mastery budget** | At most two skills past Apprentice and one at Master. A skill outside the budget stops at the top of its band (5, or 8) until the crawler gives one up (never, today). | No cap |
| Q7 | **Passions** | None, keen or burning per skill: practice ×1, ×1.5, ×2. Drawn at spawn on their own salt, leaned by personality: at most two keen and one burning. Work at a passion relieves frustration. | Talents only, as today |
| Q8 | **Practice and challenge** | Practice scales with the foe's or the work's difficulty against the crawler's level. A rat teaches a Novice fully and a Journeyman a quarter; a beetle or a boss teaches everyone. | Flat practice, as today |
| Q9 | **Upkeep** | An expected wage that rises with a crawler's best band: a quarter more for a Journeyman, half more for a Master (`EconomyTuning`). A raise unpaid costs trust, as an unpaid wage does. | No upkeep |
| Q10 | **Teachers** | Three practice sources with ceilings: a mentor (a better hand at the same work nearby, to its level less two), the drill yard (a guildhall station, to 5) and manuals (items from the caravan, to 3 or 5). Lineage is recorded. | Mentors only |
| Q11 | **Callings** | Titles, party roles and capstones at Master. Leadership is an eighth skill, practised by leading a party. Ambitions and retirement come later. | Titles only |
| Q12 | **Legend** | A deeds ledger, epithets by rule, scars after a downing, three earned-trait slots. The chronicle speaks in a crawler's strongest skill. | Epithets only |
| Q13 | **Named creatures** | In, after the Nemesis system: a creature that kills or downs a crawler earns a name, grows and may lead its lair's pack. Grudges run both ways, and a hunt can name it. No player avatar. | Mark the killer, nothing more |
| Q14 | **Masterworks** | In, last before the gate, supervised: unique item instances (retiring the kept `ItemId` quirk), inspiration, provenance. It can split into its own plan without touching the rest. | Out, to a later epic |
| Q15 | **New skills** | Leadership here (S5). Scouting with the descent (Epic 12). Trade when rival shops exist. | Keep the seven |
| Q16 | **Order** | Craft, then techniques, callings, legend, named creatures, masterworks (§2.4) | Legend first, for the earliest fun |

---

### Plan 1's decisions (Craft, from 2026-11-16)
Proposed in plan 1 as defaults; each lands here with its step. The producer answers by exception.
- **D1, the traits record** (S0.4; A3):
  - **The record:** `CrawlerTraits`, a fixed record of 256 bytes in the crawler's record after its skills, saved whole (format 12, plan 1's one raise) and copied to cognition. It lives in `Simulation/Skills/`, because cognition reads it and may read nothing of `People/`.
  - **Its sections:** a passion for each skill id; 48 technique slots (three bands for each of 16 skills); the first teachers of four skills, 20 bytes each; 16 deed counters; a calling, an epithet, four earned traits and four scars; 68 spare bytes.
  - **Why four teachers:** an `EntityId` is 16 bytes, so a teacher for every skill would take 320 bytes, and a crawler is taught in a few skills at most.
  - **The world hash** mixes the record only once something is written, so a record nothing has touched moves no hash.
- **D2, deeds are a table** (S0.5; A2, A7):
  - **The table:** seven rows. A creature slain, a boss slain, a rescue, a make, a downing survived, a hunt paid, a clear won.
  - **Counting:** on the main thread where each happens, never rebuilt from the chronicle. First blood is a count of one, derived.
  - **Why now:** counted from the start, the deeds give the measurements their data, and S6's epithets read a real history.
- **D3, passions are a table and a draw** (S1.1; A2, Q7):
  - **The table:** `PassionTable` has three steps (none, keen, burning). Each row gives the practice multiplier (×1, ×1.5, ×2), the frustration each act eases (0, 2, 4), its weight in the work's choice (D6) and its flame in the UI kit.
  - **The draw:** at spawn, after the skills' draw, on its own salt (`SimRandomSalt.Passions`, 17), so no earlier draw moves.
  - **The odds:** a burning passion with a quarter's chance, then none (40%), one (40%) or two (20%) keen ones. Each is picked at odds of the skill's lean, as talents are, and a starting talent counts double. One passion a skill at most.
- **D4, a passion speeds every source** (S1.2): practice's one entry multiplies by the passion before the source's ceiling, for the work and every teacher alike. The passionless keep K9's rate.
- **D5, practice by challenge** (S1.3; Q8):
  - **The rule:** `PracticeSource` carries the level an act demands. A crawler above it takes 75, 55, 40, 25, 20, 15 hundredths a level above, and a tenth from seven above (`SkillRules.ChallengePercent`).
  - **The numbers:**
    - creatures: rats 2, spinners 5, beetles 7, the Matriarch 9, the Gatekeeper 10;
    - harvested items: herbs 3, ore 4, glowstone 7;
    - recipes: from 3 (a pickaxe) to 7 (a glowstone edge, a chitin plate). The draught is 5 as the still's only recipe, so alchemy doesn't stall at Apprentice.
    - A rescue is always full.
  - **What the player sees:** veterans learn from beetles, the Gallery's glowstone and the forge's harder recipes, not from rats and pickaxes.
- **D6, passions weigh the work** (S1.4; A10): the salvage choice multiplies a node's score by the passion's weight (keen ×1.15, burning ×1.3), through `Considerations.PassionWeight`. No planner fact. The fight's choices and the guild's orders don't read passions yet.
- **D7, the mastery budget** (S2.1; Q6): at most two skills past Apprentice and one at Master. A third skill stops at 5 while two others stand at 6 or more; a second stops at 8 while another stands at 9 or more (`SkillRules.BudgetCeiling`, in practice's one entry beside the source's ceiling). First come, first served; nobody gives a skill up, and a skill past its budget keeps what it has. A starting talent is at most 5, so no draw breaks it.
- **D8, the asking wage** (S2.2; Q9):
  - **How much:** a member's or artisan's reservation wage times its best band's raise, ×1.25 for a Journeyman and ×1.5 for a Master (`GuildTuning`'s two raise rows, which the artisans read too). The best band is read through the seam.
  - **Signing:** a recruit or a hire signs for no less, and the refusal names the ask.
  - **A raise unpaid:** at a visit, a hand paid in full but below its asking wage takes the unpaid wage's trust and warmth. No allegiance moves and no unpaid visit is counted, so it quits only when its trust falls under the line.
  - **Told once:** the chronicle tells the ask when a band reached lifts the asking wage above the contract's (`RaiseAsked`).
  - **The ledger:** raises are part of wages, transfers, so it balances. The scripted players pay each raise when it is asked, within their reserves (S2.3).
- **D9, mentors** (S3.1; Q10):
  - **Who teaches:** when a crawler practises its work, a hand at least three levels better at the same work (its effective level), who did it within the game hour, within 6 units and on its feet, teaches it at source Mentor; the best of them, the lowest id on a tie.
  - **How much:** half the act, to the mentor's level less two, times the learner's passion; the budget holds it as any practice.
  - **Lineage:** the first lesson in a skill records the mentor in the learner's traits record and counts the mentor's "taught" deed (the eighth deed); the chronicle tells it.
  - **Not saved:** each crawler's last practice is work in progress; after a load nobody teaches until it works again.
- **D10, the drill yard** (S3.4; Q10):
  - **The station:** a station of its own kind in the guildhall, built through the BuildStation command for 200g into the Construction sink. No recipes, no artisan.
  - **Who drills:** a guild member with no orders (no expedition, no shift), fed (hunger under 50) and rested (energy over 50), its drill skill below 5, at priority 28: a game hour at the fight work of what it wields, 30 experience at source Yard in six lots, to 5.
  - **Paid for by the building:** nothing is charged by the hour. The station window says who drilled today.
- **D11, manuals** (S3.2, S3.3; Q10):
  - **The items:** a primer for each skill, an item row with a manual block (the work it teaches, 300 experience, to 3), at 25g. A treatise to 5 is the same block with another ceiling.
  - **Bought and read:** the caravan brings one of each (2g, the `ManualWholesale` sink; 8g until S3.6 found the first visit's 56g too dear for a stall at its poorest), and the stall's goods table grew from 24 to 32 inside format 12. A resident buys a primer for a skill it loves, from a spare purse, and reads it at the hearth for two game hours; the primer is used up and its experience practised at the end. Interrupted, the reader keeps the book and gains nothing.
  - **Narrowed, for the producer:** D11 said "its passions first"; delivered as **passions only** (keen or burning, the burning first). The passionless don't buy books, so the shelf doesn't draw every purse in an economy already strained (F6). Opening it to everyone is one condition in `ResourceTargeting.TryChooseManual`.
  - **Two planner facts,** `HasManual` (the book in the pack) and `Drilled` (a spell at the yard done, never true in a built state): 48 of 64.
- **D12, practice is observed** (S0.2): `ISimulationManager.Practised` (the crawler, the skill, the experience granted after every ceiling, the source's kind) is raised from practice's one entry for observers (measurements, live scenarios, `OutpostWatch`). No rule reads it.

### Plan 2's decisions (Technique and Calling, from 2026-11-19)
Proposed in plan 2 as defaults while the producer was away ("After drafting plan 2 you will begin immediate execution and will attempt to complete it"); each lands here with its step. The producer answers by exception, on return.
- **D13, the technique table** (S4.1; A2, A4, Q4):
  - **The table:** `TechniqueTable`, a row per `Technique` id (a byte, never reused): its skill and band, the personality that leans its pick, two or three effects and the crawler's vow for its scene. Two at each band above Novice of the seven skills: 42 rows, each an upside and a cost.
  - **The pattern:** in a fight a stance (Shield Wall against Reckless Fury), a rhythm, then a last resort; at work, producing against learning (pace against practice) at Apprentice and Journeyman, teaching against producing at Master; smithing's grades; medicine's healing against carrying. Alchemy's are pace and practice, since grades change only equipment.
  - **The numbers are first guesses,** to tune. The table is in `docs/skills-model.md` §3.6.
- **D14, effects through one door** (S4.3–S4.5; A1, A4, A5):
  - **The stats:** attack, defense, hit, pace, range, last stand, practice, grade, heal, teach, and one rule flag, unyielding. Each has its bounds (`TechniqueRules`), its words (Latin-1, as the fonts are) and the work it applies to.
  - **The door:** `CrawlerTechniques.Get(traits, skills, work, stat)`, the sum over the techniques held in the work's skill, within bounds. A technique changes only its own skill's work. Cognition reads the same numbers through its copy (the lair judgement, the salvage choice). `TechniqueReadsTests` guards the door.
  - **Where they're read:** the fight's fighter (`Combatant.ForCrawler`); the harvest's pace; a make's pace and grade; the carry's pace and a medicine's healing; practice beside the passion; a mentor's lesson share; unyielding in `Vitality.FightsBack`.
  - **No acts of their own** (A4's third kind) in plan 2: deferred until a technique needs one.
- **D15, the pick by nature** (S4.2; A6, Q3): at a band reached, in practice's one entry, and at spawn for the starting talents, the crawler fills an empty slot with one of the band's two, weighted 1 + 2 × the row's lean in its personality, on its own salt (`SimRandomSalt.Techniques`, 18) keyed by the skill and the band, so the same crawler picks the same whenever it gets there. A slot held is never picked over. The chronicle tells a pick (`TechniqueChosen`), not at spawn. The simulation keeps the session's seed (`SimulationManager.Seed`).
- **D16, sponsorship** (S4.6; A6, Q3):
  - **The command:** `SponsorTechniqueCommand` offers one of the patron's people (a guild member or an artisan) gold to take up a band's other technique.
  - **The rule:** `SponsorRules` (beside `GuildRules`, since the guild owns the patron's people; the plan said `TechniqueRules`), with a reason for each refusal: not ours, the band not reached, held already, the stall short, trust under 50 or warmth under 0, or against its nature (a lean of −0.5 or less).
  - **The price:** 20g, 40g, 80g by band (`GuildTuning`), from the stall's treasury into the crawler's purse, counted with the wages: a transfer, no new sink, and the ledger's save unchanged. A band may be sponsored again; each costs.
- **D17, the choice scene** (S4.8): a moment, a dynamic scene with one actor written from the chronicle's event (a new trigger kind, `SceneTrigger.OnMoment`): the vow, then the road not taken. For the patron's people only, a game hour apart at the most often (`SkillScenes`), armed by `ClientOptions.SkillScenes`, which the desktop game turns on.
- **D18, the dossier and the sponsor button** (S4.9): a line of the techniques held, what each does in its tooltip; for one of the patron's people, the sway's second button sponsors the other technique at its best skill's top band (`SponsorRules.Offer`), its words the price or the rule's reason. A resident's button still recruits.

- **D19, Leadership, an eighth skill** (S5.1; Q11, Q15):
  - **The row:** `Skill.Leadership` (8), practised by leading a party (`SkillUse.Lead`, `SkillWork.Lead()`), leaned by loyalty; its practitioner a captain.
  - **The captain:** the member of a party out, on its feet, with the best effective Leadership, the lowest id on a tie (`GuildRules.Captain`), derived each time, so nothing new is saved.
  - **Practice:** at a trip's delivery, 40 for each mate brought home, at the trip's challenge (a gathering 3; a clear, its lair's kind's).
  - **What a level does:** the captain steadies its party: both retreat rules' health line falls 3% a level (`GuildService.RetreatLine`).
  - **No techniques and no primer yet:** leading is learned by leading, and a ninth primer would add a caravan cost to a stall already strained (F7, F9).
  - **Every seed's draw moved** (talents and passions are drawn among all skills); the moved DoDs were re-picked once, at S5.6, with the roles'.
- **D20, the calling table** (S5.2; A2, Q11): `CallingTable`, fifteen rows, a calling for each Apprentice technique and the Captain for Leadership, each with its party role, its Master title and its capstone (`docs/skills-model.md` §3.8). The plan's "Delver" is Rockbreaker: Delver is a look lineage.
- **D21, a calling earned** (S5.3; Q11): the best skill (the highest learned level, then the most experience, then the display order), at Apprentice or above, by its Apprentice technique (`CallingRules.Earned`). Kept in the traits record: a calling keeps its skill while that skill ties the top, so it never flickers. Judged at spawn, at a band reached and at a sponsorship; a change told in the chronicle (`CallingEarned`), not at spawn.
- **D22, party roles the guild's orders read** (S5.4; Q11): the order copy carries the role (`ExpeditionOrder.Role`). Front: at a clear's fight a creature sees a Front member 3 units nearer and turns on one within 3 units of a mate it chases. Back: armed to shoot first (`GuildRules.Shooters`). Carrier: sent to the fallen first (`GuildRules.CarriesBefore`). Leader: the focus is chosen nearest the captain. With no role, every order is as before.
- **D23, capstones** (S5.5; Q11): at Master in its skill a calling's capstone counts through the techniques' door (a Master Warden +3 defense, a Warlord +20% attack, a Master Marksman +5 hit, a Master Surgeon +20% healing, the crafts' Masters +15% pace, a Master Bearer +20% carrying; the Captain none yet), and the crawler goes by its Master title. Proven by validators: nobody reaches Master in two weeks.
- **D25, the technique tree** (S4.11; the producer's first look at S4, 2026-11-19: "I expect more from the sponsorship window. I want to be given a window that shows me a proper skill tree diagram. The ability to click on the skill I want to sponsor (assuming the crawler meets the criteria) and offer sponsorship for that chosen skill"):
  - **The window:** `TechniqueTreeModel` (a dashboard window, one open at a time) and the client's `TechniqueTreeWindow`. Down the left, every skill that offers techniques with its level and band (Leadership, with none, isn't listed). In the middle, the picked skill's tree: the skill and its level at the root, a trunk down through Apprentice (level 3), Journeyman (6) and Master (9), lit as far as the level has climbed, and at each band a branch to either side to its two techniques, each node with its name, what it does (upsides green, costs red) and a corner word: HELD (lit stone), its price where the band is reached, the band's level where not. On the right, the technique picked: its band, the vow, what it does, and the offer.
  - **What can be sponsored:** a technique at a band the crawler has reached and doesn't hold, as D16 already ruled; the rest of the tree is read, with the reason it can't be offered ("Bram isn't Journeyman yet: Melee 4 of 6."; trust, nature or the treasury as D16's lines say). Pre-sponsoring a band not yet reached is not offered; it would be a promise kept in the traits record's spare bytes, the producer's call.
  - **The offer:** Offer sends `SponsorTechniqueCommand` for the technique picked, one at a time; the window says it was sent, then that it was taken up, or the rule's reason if it was refused when its tick came.
  - **Opening it:** the dossier's Sponsor, for one of the patron's people (its line now "3 techniques open to sponsor, from 20g.", or why none is), opens the tree on D18's offer; a click on the techniques line opens anyone's tree to read (its tip says so). Opening it is always allowed; Sponsor no longer sends an offer by itself.
- **D24, titles, roles and the badge** (S5.7, S5.8): the calling's title in the dossier's header ("Bram the Warden", in place of the identity's placeholder title), before what a resident does on its card, and with its role on the guild's card ("Warden (front)"); the role in the expedition tracker. A guild member's role badge over its body on the map (four world-sheet badges, hung by the catalogue) and at its portrait's corner (four UI kit glyphs).

### Plan 3's decisions (Legend, from 2026-11-20)
Proposed in plan 3 (its plan since deleted; git keeps it) as defaults, at the producer's go ("Proceed with legend plan"); each lands here with its step. The producer answers by exception.
- **D26, the deeds measured** (S6.0; A7): each deed per resident over 14 and 28 days on the gate seeds (`docs/skills-model.md` §5.9). The epithets' and traits' lines are set from it. A ninth deed, the slaying of a named creature, comes with S7.
- **D27, epithets by rule** (S6.1; A2, Q12):
  - **The table:** `EpithetTable`, a row per `Epithet` id (a `ushort`, never reused): its words, the deed and the count that earn it, its rank and its form: plain ("the Steadfast"), a creature kind's word from a column on each kind (`CreatureDefinition.SlayerEpithet`: Ratcatcher, Beetlebane, Spinnerbane, Broodbane, Gatebreaker), or a crawler's name (the Avenger, S7).
  - **The rows:** a kind's word at the 3rd kill (the kind of that kill), a boss's at a boss slain, the Steadfast at 2 rescues, the Unbroken at 2 downings survived, Lairbreaker at 5 clears won, the Huntsman at 3 hunts paid, the Teacher at 10 crawlers taught, the Maker at 40 makes.
  - **One held:** the highest rank earned; the same rank never replaces it. Judged where a deed is counted (`EpithetRules.Judge`, in `AgentState.AddDeed`); the traits record holds the epithet and the kind or crawler it names in its spare bytes (format 12 holds). The crawler's runtime tells the chronicle (`EpithetEarned`).
- **D28, scars** (S6.2; Q12): at a downing survived, the scar of what downed it (`ScarTable`: a row for each creature kind and each hazard but the flood, each with a shape), in the next of four places on the face (left cheek, brow, right cheek, chin). No effect on any number. Told (`ScarTaken`).
- **D29, earned traits** (S6.3; A1, Q12): `EarnedTraitTable`: Battle-Hardened (two downings survived, if bold: +1 defense in a fight), Shaken (one, if cautious: 10% weaker blows, a lair judged 25% more dangerous), Monster Hunter (10 kills: 10% harder blows), Lifesaver (3 rescues: carries 15% faster, heals 10% more), Patient Teacher (10 taught: +10 points on a lesson). Three held, never lost; read through the techniques' door (`CrawlerTechniques.Get`), with one new stat, Dread, read in the lair judgement through cognition's copy. Told (`TraitEarned`).
- **D30, first blood and the skills' voices** (S6.4; Q12): every skill row has a voice (`SkillVoice`): a band reached is told in its skill's ("Bram's pick rings truer: a journeyman miner now."), an epithet and first blood in the crawler's best skill's; plain where an event names none. A crawler's first kill is its own event (`FirstBlood`) and a moment for the patron's people.
- **D31, a creature earns a name** (S7.1; A8, Q13): a creature whose blow downs a crawler, or that struck last a crawler who bleeds out, takes a name from it: "{the crawler}'s Bane" (`CreatureTitleTable`: Bane, Scourge, Terror). Each further downing raises its rank, to 3; a death after the downing that named it adds nothing. A boss never takes a name. The creature's record keeps the crawler it was named for, its rank, the crawlers it downed and its foe (D33); `HuntRecord` keeps a hunt's quarry (D34): format 13, the plan's one raise, both at S7.1 so the format has one layout. Slain, it doesn't return: its place refills with a plain creature. The session host registers its name with the identity service, as it does a crawler's, so the chronicle and the dashboard name it, from the departed list after its victim's death. Told: `CreatureNamed`, `CreatureRankRose`.
- **D32, it grows and leads** (S7.2; A8, Q13): each rank grows a named creature's health and attack (`CreatureTitleTable`: +20% and +10% a rank, to +60% and +30% at 3; bounded at +100% and +50%), at once when it rises. Its fighter (`Combatant.ForCreature`) and its health when whole (`CreatureState.MaxHealth`: healing and the flight line) read the rank. Its lair is judged more dangerous by the leader's rank (`LairReach.Danger`, `Vitality.HarmToClear`, through the snapshot's `LeaderRank`), so a lone crawler that would brave the hollow keeps away from it under a Terror. While it chases, the mates standing in its lair's reach take its quarry (the lead, the Matriarch's call's code). The rule reads the rank, never a name.
- **D33, grudges both ways** (S7.3; Q13): **the creature's:** a named creature remembers the last crawler whose blow landed on it and left it standing (its foe, saved; an unnamed creature keeps none, so plain fights don't change) and, choosing quarry, sees its foe 3 units nearer, as it sees a front (`CreatureService.FoeDraw`). **The crawlers':** when a named creature downs or kills a crawler, each friend of the fallen (warmth 40 or more, `Vitality.GrudgeWarmth`) with no grudge takes one, earning Vengeful (`EarnedTraitTable`'s first act row, `TraitAct.FriendFelled`: no deed counts toward it, its effect the lair judgement's), told with its foe; a crawler with three traits has no room to hate. The traits record keeps the grudge (the creature and its lair, in its spare bytes: size and save unchanged). A Vengeful crawler, bold and armed, braves its grudge's lair with a quarter less to spare (`Vitality.BravesLair`'s harm at `GrudgeEase` 0.75), only while a named creature leads it (`IsGrudgeLair`, the snapshot's leader ranks). Slain, the creature settles every grudge against it; the trait stays.
- **D34, a hunt names its quarry** (S7.4; Q13: "a hunt can name it"): a hunt bounty may name a named creature living in its charted lair (`PostBountyCommand.Quarry`; refused otherwise). Its record keeps the quarry (`HuntRecord.Quarry`, in S7.1's raise); only blows on the quarry count toward the hunters' shares, and it is paid when the quarry dies, by that damage, though the lair holds others. Its hunters go for the quarry first, nearer creatures notwithstanding, and are done once it is dead (`HuntIntentHandler`). The hunt player names a charted quarry first, the highest rank; the guild's clear focuses the named first (`ChooseFocus`).
- **D35, the avenger** (S7.5; Q13: "whoever slays it carries the deed"): the blow that slays a named creature counts `Deed.NamedCreatureSlain` (9, beside the kill) and earns "{its first victim}'s Avenger" (`Epithet.Avenger`, the crawler's-name form, rank 6, the highest). Told: `NamedCreatureSlain` ("Corrin slew Ama's Bane in the Beetle Hollow."), with the epithet's own line.
- **D36, the client for S6** (S6.6, S6.7):
  - **Names:** the epithet after the name in the dossier ("Corrin Beetlebane the Warden"; after an epithet with "the", "Mara the Steadfast, Warden"), the residents' cards, the inspector, the station window and the technique tree. The guild's card shows it before the title on its second line, its name line holding two skills. The expedition tracker and the chronicle's actor names stay plain; the epithet's own line tells it.
  - **The legend line** in the dossier: the epithet and why, the earned traits, the scars, each in its tip.
  - **Scars drawn:** each shape at its place on the portrait, in scar red over skin; a fleck at each place on the body. The frames carry them (`ScarMarks`), and both keys hold them.

- **D37, the client for S7** (S7.7):
  - **On the map:** a named creature's mark (`badge/named`, a blood-red skull, in both view modes, hung where a role badge hangs) and its name over it in amber; selected, the selection names it. The frames carry its rank (`EntityView.CreatureRank`) and its health against its own whole.
  - **The inspector:** its name, its kind and title, whom it downed first and how many since, its foe ("A burrow rat, a bane of Overgrowth. It downed Ama and one more. Its foe: Bram.").
  - **The bounty board:** each named creature of a charted lair offered as a hunt's quarry beside its lair ("Ama's Bane, of Overgrowth"); a quarry hunt's card names it.
  - **The dossier:** Vengeful's tip says whom it hates ("Vengeful: against Ama's Bane, it braves its foe's lair with a quarter less to spare"), or that its foe is slain.
  - **Moments** for the patron's people: the vow when one of them takes a grudge, and the avenger's word at the killing blow (`SkillScenes.Vows`, `Avenged`). The vow is the naming scene: it plays as the creature takes its name.

### Plan 4's decisions (Masterworks and the gate, from 2026-11-22)
Proposed in plan 4 (its plan since deleted; git keeps it) as defaults, at the producer's "Write up the implementation plan for Masterworks and proceed on work once it's ready", which was also the go; each lands here with its step. The producer answers by exception.
- **D38, masterpieces: a named piece, a grade above Masterwork** (S8.1; Q14): "masterwork" stays the grade a Journeyman makes; the unique piece with a name and a maker is a masterpiece. Its grade (`Grades.Masterpiece`, 3) is a tenth more effect and a quarter more life again, by the equipment's own rule; its rim always Legendary's.
- **D39, the instance's mark; the quirk retired** (S8.1; Q14): `ItemInstance.ItemId`, stamped 1 everywhere since Unity, is `Masterpiece`: 0 on an ordinary piece, a masterpiece's record id on one. The instance stays 16 bytes; a masterpiece stacks only with itself. Format 14, the plan's one raise; a save holding a mark with no record, or records out of order, is refused.
- **D40, its record: provenance** (S8.1; Q14): `MasterpieceRecord` (132 bytes): its item, its name's parts and whom it is named for, its maker, station and tick, its kills and the last named creature slain with it, its owners (the first and the last three); kept by the workshops (`MasterpieceService`) in their save block. Where a piece is now is found, not tracked: on the shelf or held at its station by its record, else on a crawler or in a pile by a search, else lost.
- **D41, inspiration** (S8.2): a finished make of a worn piece at Masterwork is a masterpiece at 8% (set at S8.0 from the forge's Masterwork makes, `docs/skills-model.md` §5.14), times the maker's passion for the work (keen ×1.5, burning ×2) and grief (×2: a friend's death within two game days in its own memory, the `Grieved` event K5.5 records); one a game day per maker at most; rolled on its own salt (`SimRandomSalt.Inspiration`, 19). The maker counts a deed (`Deed.MasterpieceMade`, 10); told (`MasterpieceMade`, 60): "Maya, inspired, made a masterpiece at the forge: the Low Promise."
- **D42, its name** (S8.2): "the {adjective} {noun}", the noun by what the piece is (a blade, a bow, a tool, a coat, a helm: from its groups and where it is worn, never its name or a slot's), drawn on the inspiration's stream; made in grief, the dead friend's name ("Ama's Oath"). `MasterpieceNames`: words are rows, Latin-1, at most nine letters.
- **D43, it passes through hands** (S8.3): a stocked masterpiece counts among its good's Masterwork pieces; a sale or the guild's gift that takes a Masterwork piece hands out the shelf's masterpiece first, at its grade, marked, its owner recorded. Handed back (a trade-in, the guild's swap), it goes back onto the shelf whole, never onto the worn shelf (a repair would make it Standard): it comes out again at full life. Taken up from a body and worn, it has a new owner. Cognition appraises a stall piece at the shelf's best grade, so a masterpiece is valued as a masterwork until worn; no new planner fact.
- **D44, its deeds** (S8.3): a kill counts on every masterpiece the slayer wears (a slot's kind is named only in the slot table), a named creature's by whom it was named for and its rank. No epithet: the Maker (40 makes) stays.
- **D45, the client** (S8.5): worn, a masterpiece shows by its name in Legendary's colour (its icon the Masterwork's: a masterpiece icon would be new art) in the dossier's gear line and on the guild's cards, its story in the gear line's tip ("The Low Promise, a masterpiece. Made by Maya at the forge on day 5. Worn by Idris, its first owner. A kill."); its maker's legend line says what it made; the stall's row names a masterpiece waiting on the shelf in its stock words; the inspiration moment for the patron's people (in grief, the friend it remembers). F16 fixed with it.
- **D46, every scenario together** (S9.1): `EpicElevenTogether` plays the forge's and the still's players with the guild's armed clears on gate seed 5, where every layer shows by day 7, and a save then loads byte for byte and to the same world hash and plays on.
- **D47, the soak's bands** (S9.2): re-measured on the final build with every layer; every profile holds its band, which stays as it is (a band moves only by the producer's word).
- **D48, the play session** (S9.3): a brief in §4 that walks through every layer on seed 5.

## 1. Goal
**The player promise:** watch a crawler become someone. The miner who burns for the deep seam. The Warden who holds the line. The smith whose blade carries a dead friend's name. The patron can't make a hero, but can pay for the training, sponsor the technique and post the hunt that makes one.

What K9 leaves undone:
- **Skills are numbers without a nature.** Every crawler learns every skill at the same rate.
- **A band changes a percentage, never what a crawler can do.**
- **Seven bars tell no story:** no titles, no roles, no deeds.
- **Growth costs nothing.** A Master asks no more than a Novice, and nothing keeps a crawler to a few crafts.
- **Practice is flat:** a rat teaches a veteran as much as a beetle, so farming the weak is the best way to grow.
- **Creatures forget.** The beetle that killed a crawler is one beetle among many.

## 2. Design

### 2.1 The loop
1. **A crawler is born with a nature:** its talents (K9) and its passions, leaned by personality.
2. **It practises what it does,** faster at what it loves and more against what is hard.
3. **A band reached is a moment.** The crawler picks one of two or three techniques, in a dynamic scene. The patron may sponsor another, at a price, and trust decides.
4. **Bands and techniques make a calling:** Warden, Marksman, Prospector, Master Smith, Field Surgeon. A title on its card, a badge on its body and a role in a party.
5. **Growth costs.** A Journeyman expects a higher wage. A crawler masters two crafts, not seven. Teachers speed the young: a Master beside them, the drill yard, a manual from the stall.
6. **Deeds become legend:** first blood, epithets, scars, earned traits. The chronicle speaks in the crawler's strongest skill.
7. **The world remembers back.** A creature that kills or downs a crawler earns a name, grows and comes to lead its pack. The friends of the fallen want it dead, and a hunt names it. Whoever slays it carries the deed.
8. **Inspiration:** now and then a Journeyman makes a masterwork with a name and a maker, and it outlives them.

**The new verbs:** sponsor a technique, pay for teaching (the drill yard; manuals at the stall), name a hunt's quarry. Crawlers do the rest.

### 2.2 Positions (argued in the research paper; the producer may overturn any)
- **The patron proposes, the crawler disposes.** The player never spends a crawler's points. Point-spending for every pawn is a chore at outpost scale, and it would make the crawlers puppets in a game about indirect agency.
- **Keep 0–10 and four bands.** The three bands above Novice are the three choice points per skill; 0–20 adds granularity nobody reads.
- **A band once reached is never lost,** so a technique never vanishes and the moments stay earned.
- **Passions speed practice; they never replace it.** Today's rate is "no passion", so K9's measured DoDs hold.
- **Few choices that change rules, each with a cost.** A technique has an upside and a downside, never a +3% node.
- **Legend is earned, never rolled.** Traits and epithets are authored rows with names, not random affixes.
- **Read at a glance, deep on demand.** A roster card shows the calling and the best band; the dossier holds the rest.
- **No crawler-wide level.** Growth stays per skill (Oblivion's trap).

### 2.3 Architecture and rules
- **A1. K9.8's seam is the only door.**
  - How good a crawler is enters through `CrawlerSkills.Level`: gear, techniques and callings that raise a level.
  - What teaches enters through `Practise` and a `PracticeSource`: the work itself, a mentor, the drill yard, a manual, each with a ceiling.
  - Which skill a work trains is `SkillTable.SkillFor`, including Leadership's work.
  - No effect reads a learned level outside the seam (`SkillReadsTests`).
- **A2. Every new system is a table:** passions, techniques, callings, epithets, earned traits and creature titles.
  - Ids are never reused.
  - A names test guards each, as `SkillNamesTests` does.
  - `AGENTS.md` gains a recipe for each kind of row ("Adding a technique", "Adding a calling").
- **A3. One record of who a crawler has become.**
  - A fixed-capacity traits record beside its `SkillSet`: passions per skill, techniques per skill and band, a calling, an epithet, earned traits, scars and deed counters.
  - Saved in the crawler's record, with room to grow, and copied for cognition as its skills are.
  - The save format rises once in the PR, at S0, as K1 reserved 16 slots; later fields stay inside it while it is unreleased.
- **A4. Three kinds of technique effect, in rising cost:**
  1. a number, through the seam or a `StatModifier`;
  2. a rule flag that the fight, the harvest or the make reads;
  3. a new act, an intent of its own (a field splint, a rallying shout).

  Most are the first two.
- **A5. Bounded stacking.** Every modifier passes through `StatRules`' bounds, so no combination runs away.
- **A6. Choices are rules with reasons.**
  - Sponsorship is a typed command decided by a rule that explains a refusal, as `GuildRules` decides a recruit.
  - A crawler's own pick is a pure function of its nature and its seed, drawn on its own salt.
- **A7. Deeds are counted where they happen,** on the main thread: a kill, a rescue, a make, a downing survived. They are never rebuilt from the chronicle's text. The chronicle tells; it decides nothing.
- **A8. Named creatures extend the creature's record and its save block** (`CreatureSave`), and never get a planner (Part 3's position).
  - They grow from crawlers' encounters.
  - The patent line: no character the player pilots.
- **A9. Numbers live where they belong:** practice, passions and the budget in `SkillRules`; wages and prices in `EconomyTuning`.
- **A10. Cognition reads copies, and facts are scarce.**
  - Passions and techniques may weigh choices through `Considerations`.
  - The planner holds 48 of 64 facts (46 when this was drafted; plan 1 added `HasManual` and `Drilled`; plan 2 added none), so a new fact needs a reason, under R1's guard.

### 2.4 Milestones

| Milestone | What the player sees | Core (engine-free simulation) | Client (KNI) | Complexity |
| :--- | :--- | :--- | :--- | :--- |
| **S0. Groundwork** | Nothing new | Measurements: skill growth on the gate seeds over 14 days, who specialises, practice by source; the traits record and its save (format 12); deed counters | — | Possibly Complex: saved state |
| **S1. Passions and challenge** | Some crawlers burn for their work and learn it fast; veterans want harder foes | Passions drawn at spawn; practice ×1.5 and ×2; passion work relieves frustration; practice scaled by challenge; passions weigh the work choices | Flames on the roster and in the dossier | Very Complex (bundling; split) |
| **S2. The cost of mastery** | Specialists: a crawler masters two crafts; a Journeyman wants a raise | The mastery budget; the expected wage by band, for members and artisans; a raise unpaid costs trust | The budget and the asking wage in the dossier and on the roster | Possibly Complex: behaviour and the soak's bands |
| **S3. Teachers** | A Master's apprentice learns fast; the guild's drill yard; manuals on the shelf | Mentors, the drill yard and manuals as practice sources with ceilings; lineage recorded | The yard; the manuals; "taught by" in the dossier | Possibly Complex |
| **S4. Techniques** | A band reached is a scene: Bram picks Shield Wall over Reckless Fury, and the patron can sponsor the other | The technique table (seven skills × three bands × two or three); the pick by nature; effects as numbers, flags and a few acts; the sponsorship command | The choice scene; techniques in the dossier; the technique tree and its sponsorship | Very Complex (split; the effects step supervised) |
| **S5. Callings** | One word on every card: Warden, Marksman, Prospector, Master Smith, Field Surgeon | The calling table; a calling earned from bands and techniques; party roles the guild's orders read; capstones; Leadership, an eighth skill | Titles, a badge on the body and the portrait, roles in the party builder | Very Complex (bundling: a skill, a table and orders; split) |
| **S6. First legends** | Corrin Beetlebane; a scar across a face; the chronicle in a skill's voice | The deeds ledger; epithets by rule; earned traits (help, hurt, act on their own); scars after a downing | Epithets in names; scars on the body and the portrait; the first-blood scene; skills speak | Very Complex (bundling; split) |
| **S7. Named creatures** | The beetle that killed Ama is Ama's Bane; it leads its lair; whoever slays it is Ama's Avenger | A creature's name, rank and growth; the pack's leader; grudges both ways; a hunt naming its quarry; saved | The named creature in the inspector and over the map; the hunt board | Very Complex (a new mechanism in the creatures' rule and save; supervised) |
| **S8. Masterworks** | Tamsin's inspiration: a named blade with a maker, owners and kills | Unique item instances (the `ItemId` quirk retired); inspiration; provenance | A masterwork's name and story in its tooltip and the dossier | Very Complex (the item system and the save; supervised) |
| **S9. The gate** | Epic 11 played through | Every scenario; seeds; soak bands with passions and upkeep | The producer's play session | Possibly Complex |

**Order:** S0 to S9, in order.
- **Craft first (S1–S3):** it changes the numbers everything after is tuned on, so the DoDs are re-measured once, early.
- **Techniques before callings:** a calling is built from them.
- **Legend after callings:** epithets and traits read the deeds and the callings.
- **Named creatures after the deeds ledger:** a creature's name comes from a deed.
- **Masterworks last:** the riskiest change, and the one that can split out.

## 3. Definition of Done

Done means crawlers grow into someone in the live outpost with nothing injected (ROADMAP §1B). A scripted player acts only through typed commands.
- **Mechanism:** validators for each table (passions, techniques, callings, epithets, traits, creature titles), the traits record's round trip, practice by challenge and by source, the budget, sponsorship's rule, deeds, named creatures and item instances.
- **Live, headless:** one scenario per milestone on the real outpost:
  - `PassionBurnsBright` (S1): a burning passion reaches a band before its passionless peers, and a Journeyman learns more from a beetle than from a rat;
  - `SpecialistsEmerge` (S2): by day 14 nobody holds more than two skills past Apprentice, and a member past Apprentice asks for a raise;
  - `AMasterTeachesAnApprentice` (S3): a new hand beside a Master is taught, and reaches Apprentice;
  - `ATechniqueDecidesAClear` (S4): a member picks a technique on its own, and the party's clear uses it;
  - `ACallingEmerges` (S5): a Warden emerges and holds a party's front;
  - `TheOutpostRemembers` (S6): an epithet is earned, and a downed crawler carries a scar;
  - `TheBeetleThatRemembers` (S7): a creature that downs or kills a crawler earns a name, is hunted and slain, and its slayer carries the deed;
  - `AMasterpieceHasAMaker` (S8): an inspired artisan makes a named piece, a resident wears it, and its provenance survives a save;
  - every scenario together, with a save mid-scene (S9).
- **The economy:** the ledger balances with upkeep, sponsorship and manuals. The soak's bands are re-measured with them (S2, S9).
- **The producer:** looks at S1, S4, S6 and S7, and a play session at S9.
- **Docs:** the roadmap first, then this file's status, then the focus file; `architecture_history.md`; the economy model (upkeep); `AGENTS.md` (each table's recipe).

## 4. Acceptance checklist (delivered work only)

### S0. Groundwork (done 2026-11-16, `feat/epic11-craft`)
- [x] **The hand-over checked, and the skills model:** plan 1's §0 matches the code. The skills' rules and numbers are in `docs/skills-model.md`.
- [x] **Practice observed** (D12): the `Practised` event, and `OutpostWatch`'s tallies by skill and source.
- [x] **The measurement** (`SkillGrowthMeasurementTests.MeasureGrowthOnTheGateSeeds`): 14 days on the 23 gate seeds, with no player and with the `hunting` players (`docs/skills-model.md` §5.1). Findings F1 (the budget wouldn't bind) and F2 (ranged and medicine never grow).
- [x] **The traits record** (D1): `CrawlerTraits`, saved in the crawler's record. Save format 12; golden unchanged.
- [x] **Deeds** (D2): seven deeds counted where they happen. `DeedsValidator`, `DeedNamesTests`, and each deed asserted in the live scenario that brings it about. Golden unchanged.

### S1. Passions and challenge (done 2026-11-16, `feat/epic11-craft`; the producer's look passed 2026-11-17)
- [x] **Passions drawn at spawn** (D3): `PassionTable`, drawn on their own salt. `PassionValidator` checks the odds over 10,000 crawlers, the caps, and the leans by personality and talent. Golden re-recorded for the hash alone.
- [x] **A passion speeds practice and eases frustration** (D4).
- [x] **Practice by challenge** (D5): a challenge on every creature, harvested item and recipe; `SkillsValidator` repeats Q8's examples.
- [x] **Passions weigh the work** (D6): the salvage choice, through `Considerations`. No planner fact.
- [x] **Re-measured** (`docs/skills-model.md` §5.2): F1 settled. Four DoDs re-picked across seeds: the hunt (8), the forge's kills (424242), the workshop loop (1; F3) and the death (62, off the gate seeds; F4).
- [x] **The client:** a flame in the dossier and on the guild's cards beside each skill a crawler loves, amber for keen, ember for burning. The dossier lists a loved skill even at 0. Two UI kit glyphs; renders recorded in the pinned image.
- [x] **DoD `PassionBurnsBright`** (gate seed 17): a resident burning for foraging reaches Apprentice ahead of every passionless peer who started where it did, and fighters above a rat's challenge draw 10 a blow from beetles against 4 from rats. Drafted as "a Journeyman learns more from a beetle than from a rat"; the scenario reads the rule over every fighter above a rat's challenge, since melee Journeymen are rare (S0.3). F5 found on the way.
- [x] **The producer's look,** folded into the review after S3 (the producer, 2026-11-17: "Complete S2-S3 I will review afterwards"), passed: "This looks good. Let's wrap it up with C.1 and C.2". D3–D6 and the flames stand as delivered. What was looked at:
  - **Start:** the desktop game on the default seed (`dotnet run --project dotnet/Simpiens.Desktop -- --seed 20261009`), at 5× or 10×.
  - **The flames:** click a resident and read its dossier's skills: an amber flame for a keen passion, two ember flames for a burning one. A skill it loves shows even at 0. Open the guild and read the cards' two best skills.
  - **A passion at work:** follow a crawler burning for mining or foraging. It goes for the salvage it loves, and its skill climbs faster than its neighbours'.
  - **Veterans and harder work:** an Apprentice miner learns less from ore, a forge's hand less from pickaxes than from ring coats, and a fighter more from a beetle than from a rat (not visible directly; the dossier's levels show it over days).
  - **Decided by exception:** the passions' odds and numbers (D3, D4), the challenge numbers (D5), and the flames' look. None overturned.

### S2. The cost of mastery (done 2026-11-17, `feat/epic11-craft`)
- [x] **The mastery budget** (D7): `SkillRules.BudgetCeiling` in practice's one entry. `SkillsValidator` test 7: the third skill past Apprentice stops at 5, the second Master at 8, first come, first served, and a skill past its budget keeps what it has. `OutpostWatch` fails the day of any live scenario on a breach at any tick. Golden unchanged.
- [x] **The asking wage** (D8): `GuildRules.AskingWage` and `WorkshopRules.AskingWage`, read by signing, the visit's pay, the chronicle and the dashboard. `UpkeepValidator` (5 tests): a raise paid keeps trust; a raise unpaid costs the unpaid wage's trust and warmth with no unpaid visit counted, the ledger balanced; the ask is told once; artisans ask by the same rows.
- [x] **The scripted players pay raises:** `GuildPlayer` and `WorkshopPlayer` send `SetWageCommand` up to the asking wage within their reserves; `LeaveRaisesUnpaid` keeps the signed wage (`ScriptedRaisesTests`).
- [x] **The soak with upkeep** (economy model §2, §7, §8): the `guild`, `crafting` and `hunting` profiles hold their bands on seeds 1–20 with raises paid, since no raise falls due by day 3. Bands unchanged, by exception. Over 14 days upkeep adds nothing measurable to the loop's strain (F6).
- [x] **The client:** "Foraging held at 5: two crafts past Apprentice" in the dossier; "asks 6g" in amber in the dossier, on the guild's card and on the station window's artisan line (`UpkeepOnScreenTests`). Looked at with an ask and a hold set by hand; no recorded render changes.
- [x] **DoD `SpecialistsEmerge`** (gate seed 5): the still's artisan reaches Alchemy 6, asks 6g and is paid it on the next tick; nobody breaks the budget at any tick; the days hold. Drafted with "a skill held by the budget" on the run as well; growth brings nobody to a third skill past Apprentice in two weeks on any gate seed (F1), so the validator proves the hold (`docs/skills-model.md` §5.3).

### S3. Teachers (done 2026-11-17, `feat/epic11-craft`)
- [x] **Mentors** (D9): a better hand at the same work nearby teaches at source Mentor, half the act, to its level less two; the first lesson records the teacher and counts the "taught" deed (the eighth deed). `MentorValidator` (5 tests). Golden re-recorded.
- [x] **Manuals as items** (D11): a primer for every skill (`ItemType` 25–31, a `ManualBlock`, `ItemCategory.Manual`), sold at 25g, the caravan bringing one of each at 2g into `ManualWholesale`; the goods table at 32 inside format 12. `ManualValidator` (4 tests). A book shape and seven covers; art pins re-recorded.
- [x] **Reading a manual** (D11): `StudyGoal` buys a primer for a skill the crawler loves, `ReadManualGoal` reads it at the hearth for two game hours, and it is used up. One planner fact, `HasManual`. `ReadingValidator` (3 tests); `ManualReadingTests` live on the default seed.
- [x] **The drill yard** (D10): a station kind in the guildhall, built for 200g; a guild member with no orders, fed and rested, drills there an hour at a time, to 5. One planner fact, `Drilled` (48 of 64). `DrillValidator` (3 tests). Its art in both view modes; art and picture pins re-recorded.
- [x] **The client:** the station window's yard tab (who drilled today), the primers in the merchant terminal, "Mining taught by Hugo" in the dossier (`TeachersOnScreenTests`). Looked at; renders recorded in the pinned image.
- [x] **DoD `AMasterTeachesAnApprentice`** (gate seed 13): Avery, taught at the herbs by Vesna, reaches Foraging 3 with Vesna recorded; Jory reads the ranged primer; Zara drills at the yard the player built; the days hold (`docs/skills-model.md` §5.4). Drafted with a Master teaching; every teacher found in two weeks is an Apprentice (nobody reaches Master yet, F1), so the run says so and keeps the epic's name.
- [x] **Moved DoDs re-picked across seeds** on the final build (the 2g wholesale, F7): PassionBurnsBright (18), SpecialistsEmerge (10), the nest's clear (20261009), the death's cost (16, back on the gate seeds), the workshop loop (18) and the archers (13); the gate, the carry, the armed crawler and the save mid-carry held their seeds, and the crafting soak's share holds (16 of 20).

### Plan 1's gate and close-out (2026-11-17 and 2026-11-18, `feat/epic11-craft`)
- [x] **The Craft gate** (C.1), on the final build: core 306/306 (19 explicit not run), every live scenario among them; client 527/527 in the pinned image; golden 3/3; seeds 1–120 120/120 with and without the guild; the MonoGame and Android compiles with 0 warnings. These ran at S3.7, and no code has changed since. The soak, run again at C.1: 18 of 18, and the `guild`, `crafting` and `hunting` profiles 20 of 20 each on seeds 1–20 (economy model §7).
- [x] **Growth, craft complete** (`docs/skills-model.md` §5.5): every skill now grows; with the hunting players a Journeyman is made on 19 of 23 seeds (14 before plan 1); still no Master and no second skill past Apprentice in two weeks. Plan 2's techniques are tuned on these curves.
- [x] **The close-out** (C.2): the roadmap, this file, the focus file, `architecture_history.md` and the skills and economy models reconciled; AGENTS.md checked, already current since S3.7; the plan's findings were already here (F1–F8); the plan deleted, the index (`.agents/epic11_plan.md`) kept for plans 2–4.
- [x] **The merge,** on the producer's word: PR #25, merged 2026-11-19 ("You will merge in Plan 1 then draft up plan 2").

### S4. Techniques (done 2026-11-19, `feat/epic11-technique`; the producer's look passed 2026-11-20, after the technique tree)
- [x] **The technique table** (D13): `TechniqueTable`, 42 rows; `TechniqueValidator` (4 tests), `TechniqueNamesTests`. Golden unchanged.
- [x] **The pick by nature** (D15): at spawn and at a band reached; `TechniquePickValidator` (4 tests: the bold take up Reckless Fury 72% of the time, the cautious Shield Wall 72%). Golden re-recorded for the hash alone.
- [x] **The door, and the fight's numbers** (D14): `CrawlerTechniques.Get`; `Combatant.ForCrawler` reads attack, defense, hit, pace, range and last stand; `TechniqueReadsTests`. Golden unchanged.
- [x] **The work's numbers** (D14): the harvest's, a make's and the carry's pace, grade, healing, practice and a mentor's lessons. Golden re-recorded.
- [x] **Unyielding** (D14): the one rule flag. `TechniqueEffectsValidator` holds a test for each kind of effect (10).
- [x] **Sponsorship** (D16): the command, `SponsorRules` and a transfer; `SponsorValidator` (3 tests). Economy model §2.
- [x] **Re-measured** (`docs/skills-model.md` §5.6): a Journeyman on 20 of 23 seeds with the hunting players, the first melee Journeymen, still no Master; about 12 techniques picked a seed in two weeks, the pairs split by nature. Two DoDs re-picked across the gate seeds: SpecialistsEmerge (7) and the forge's kills (20261010). Findings F9 (the crafting band) and F10 (the vermin's charting). The soak: 18 of 18, and 20 of 20 on each player profile.
- [x] **The client:** the choice scene (`SkillScenes`, `SkillSceneTests`); the techniques line and the sponsor button in the dossier (`TechniquesOnScreenTests`).
- [x] **The technique tree** (D25; Possibly Complex: a new window, no simulation change), at the producer's first look: Sponsor opens a skill tree, a technique is picked and offered for; `TechniqueTreeTests` (6 tests: the tree on the offer, picking and offering, a refusal, a resident's tree read-only, every technique's words fitting its node, the render). Golden unchanged.
- [x] **DoD `ATechniqueDecidesAClear`** (gate seed 3): Priya takes up Reckless Fury at t34587 on her own and lands 16 blows with it at the clear that empties its lair; on 17 of 23 gate seeds over ten days.
- [x] **The producer's look,** passed on 2026-11-20 ("This is great. PR plan 2 into main and then draft up plan3"), after the technique tree it asked for. The brief, as it stood (the producer away for the whole plan: "After drafting plan 2 you will begin immediate execution and will attempt to complete it"). D13–D18 stand as delivered unless overturned. A first look on 2026-11-19 ("This is looking really good so far. However I expect more from the sponsorship window") asked for the technique tree (D25); the rest stands. What to look at:
  - **Start:** the desktop game (`dotnet run --project dotnet/Simpiens.Desktop -- --seed 20261009`), at 5× or 10×. Recruit a few residents (their dossier's Recruit) and build the drill yard from the stations' window.
  - **The choice scene:** when one of your members or artisans reaches a band, a short scene: the crawler's vow ("Let them come. I'll stand."), then the road not taken. Drill at the yard brings members to Apprentice in melee within a day or two.
  - **The dossier:** the line under the skills names the techniques held; hover it for what each does, click it for the crawler's tree. For one of your people the sway's second button reads Sponsor, with how many techniques are open to it ("3 techniques open to sponsor, from 20g.") or why none is.
  - **The technique tree** (D25): Sponsor opens it. Pick a skill on the left; click a technique in its tree to read it; Offer sponsors it when its band is reached and the crawler is willing, and the window says when it took it up.
  - **In a fight:** a Shield Wall member takes less from each blow and deals less; a Reckless Fury member the other way (not visible directly; the clears' outcomes over days show it).
  - **Decided by exception:** the 42 techniques' numbers (first guesses), the pick's odds, sponsorship's prices and lines (trust 50, against nature at −0.5), the scene's cadence (members only, an hour apart), and the dossier's layout.

### S5. Callings (done 2026-11-19, `feat/epic11-technique`)
- [x] **Leadership, an eighth skill** (D19): the captain, practice at a trip's delivery, the steadied retreat line; `LeadershipValidator` (3 tests). Golden re-recorded (every draw moved).
- [x] **The calling table** (D20): fifteen rows; `CallingValidator`, `CallingNamesTests`.
- [x] **A calling earned** (D21): `CallingRules`, judged at spawn, a band reached and a sponsorship; `CallingValidator` tests 4–5. Golden re-recorded for the hash alone.
- [x] **Party roles** (D22): the front's draw and step-in in the creatures' rule, the back's arms, the carrier first, the captain's focus; `PartyRoleValidator` (3 tests). Golden unchanged.
- [x] **Capstones** (D23): through the techniques' door at Master; `TechniqueEffectsValidator` test 11.
- [x] **Re-measured** (`docs/skills-model.md` §5.7): a Journeyman on 18 of 23 seeds with the hunting players, 1.43 a seed held, still no Master; Leadership grows where parties go out; every resident holds a calling. Five DoDs re-picked across the gate seeds (PassionBurnsBright 8, the draught's scenario 20261010, ATechniqueDecidesAClear 18, the bold's draught 424242, the Matriarch's warren 1); two fixtures set their members' Leadership to 0 to read the retreat rule's own numbers. Findings F11 (the Matriarch's warren braved alone) and F12 (Wardens rare in a run).
- [x] **The client:** the calling's title on every card and the role in the party builder (`CallingsOnScreenTests`); the role badge over a member's body and at its portrait's corner (art pins re-recorded).
- [x] **DoD `ACallingEmerges`** (gate seed 3): Lane becomes a Warden at t60619 and, at the clear that ends at t81285, takes 26 of the creatures' blows, a mate 4 at the most; on 2 of 23 gate seeds over ten days (F12).

### Plan 2's gate and close-out (2026-11-19, `feat/epic11-technique`)
- [x] **The Technique and Calling gate** (C.1), on the final build: core 318/318 (explicit not run), every live scenario among them; client 533/533 in the pinned image; golden 3/3; seeds 1–120 120/120 with and without the guild; the soak 18 of 18 and 20 of 20 on each player profile; the MonoGame and Android compiles with 0 warnings. These ran at S5.10; only a client line's clip changed after it, and the pinned image ran with it.
- [x] **Growth, technique and calling complete** (`docs/skills-model.md` §5.8): over 28 days with the hunting players, a Journeyman on 22 of 23 seeds, four residents with two skills past Apprentice (the budget's first bite), still no Master.
- [x] **The close-out** (C.2): the roadmap, this file, the focus file, `architecture_history.md`, AGENTS.md and the skills and economy models reconciled; the plan's findings here (F9–F12); the plan deleted, the index kept for plans 3–4.
- [x] **The technique tree after the gate** (S4.11, D25, at the producer's first look): core 318/318, client 539/539 in the pinned image, golden 3/3, the MonoGame and Android compiles clean. No simulation change, so the seeds and the soak weren't rerun.
- [x] **The producer's look at S4,** passed on 2026-11-20 (the first look's ask, the tree, delivered).
- [x] **The merge,** on the producer's word: PR #26, merged 2026-11-20 (`d387b05`): "This is great. PR plan 2 into main and then draft up plan3".

### S6. First legends (done 2026-11-20, `feat/epic11-legend`; the look read as passed at the go for S7)
- [x] **The deeds measured** (D26): `docs/skills-model.md` §5.9; F13.
- [x] **Epithets** (D27): `EpithetTable`, the rule at each deed, the chronicle; `EpithetValidator` (5 tests), `EpithetNamesTests`. Golden unchanged.
- [x] **Scars** (D28): `ScarTable`, at a downing survived; `ScarValidator` (3 tests), `ScarNamesTests`. Golden unchanged.
- [x] **Earned traits** (D29): `EarnedTraitTable` through the techniques' door, Shaken's dread in the lair judgement; `EarnedTraitValidator` (5 tests), `EarnedTraitNamesTests`. Golden unchanged.
- [x] **First blood and the skills' voices** (D30): `SkillVoice` on every skill row, `FirstBlood`, the first-blood scene (`SkillSceneTests`).
- [x] **Re-measured** (`docs/skills-model.md` §5.10): growth as before; with the hunting players an epithet on 20 of 23 seeds by day 14; seeds 1–120 both ways; the soak 18 of 18 and 20 of 20 on each player profile. No DoD moved.
- [x] **The client** (D36): epithets in names, the dossier's legend line (`LegendOnScreenTests`); scars on the portrait and the body (the people sheet's two new rows; the art pins' seven new scars, no other pin changed).
- [x] **DoD `TheOutpostRemembers`** (gate seed 3): on the guild's clears, Kwame is carried out and stands bearing a beetle's claw at t19108, and Ellis, who carried the fallen out twice, is the Steadfast at t19116; an epithet on 19 of 23 gate seeds and a scar on 12 over ten days.
- [x] **S6's gate:** core 325/325, client 542/542 in the pinned image, golden 3/3, the MonoGame and Android compiles clean; the seeds and the soak at S6.5, with no simulation change after them.
- [x] **The producer's look,** read as passed: the producer played S6's build (asking for playtest tools in the dossier, 2026-11-20 to 21) and gave the go for S7, "Let's finish up the legend plan" (2026-11-22). D26–D30 and D36 stand as delivered unless overturned. What to look at:
  - **Start:** the desktop game (`dotnet run --project dotnet/Simpiens.Desktop -- --seed 3`), at 5× or 10×. Recruit four residents, arm them at the stall (or build the forge), form a party and send a clear against a charted lair from the guild's Expeditions tab. Falls come in the lairs (F13): a member carried out stands again with a scar.
  - **Names:** a crawler with an epithet carries it on the residents' cards, in the dossier's header with its title, in the inspector and the technique tree; on the guild's card before its title. The Teacher appears within a few days with no player; kill and clear epithets with the guild's clears.
  - **The dossier's legend line** (amber, under the techniques): hover it for why the epithet, what each trait does, and where each scar is.
  - **Scars:** on the portrait (the dossier at 2×, the inspector) in scar red by shape; on the map a fleck on the face. The people sheet (`render-output/people-sheet.png` from the client's tests) shows every shape and place.
  - **The chronicle in the skills' voices:** "Bram's pick rings truer: a journeyman miner now.", "Corrin's blade has won a name: Corrin Beetlebane, for three creatures slain.", and first blood; for one of your people, first blood is a short scene.
  - **Decided by exception:** the epithets' lines (a party wins Lairbreaker together), scars with no effect, Shaken and Battle-Hardened by nature, the voices' words, the guild card's placement, plain names in the chronicle and the tracker.

### S7. Named creatures (done 2026-11-22, `feat/epic11-legend`; the look and the review of S7.1–S7.3 passed 2026-11-23, within the play session)
- [x] **Downings measured** (S7.0): `docs/skills-model.md` §5.11. The guild's clears down a member on 12 of 23 seeds within ten days and would name a creature on 10, slain by the party in the same fight; nobody falls in careful play (F13).
- [x] **A creature earns a name; the save's one raise** (D31; supervised, for review): `CreatureTitleTable`, the rule at a downing and at a death, `CreatureNamed` and `CreatureRankRose`; format 13 (the creature's record 112 bytes, the hunt's 80); `NamedCreatureValidator` (6 tests), the round trip in `SessionRestoreValidator`, the name on the live outpost and across a load (`NamedCreatureTests`). Golden unchanged.

- [x] **It grows and leads** (D32; supervised, for review): the titles' growth, the fighter, healing, the flight line and the lair's danger by rank, the lead; `NamedCreatureValidator` 9 tests. Golden unchanged; `DeathHasItsCost`'s seed re-picked (16 to 11) in its own commit.

- [x] **Grudges both ways** (D33; supervised, for review): the foe and its draw, Vengeful by a friend's fall, the grudge in the traits record, the eased bar, settled at the slaying; `GrudgeValidator` (5 tests), `EarnedTraitValidator` for an act's row. Golden unchanged; `DeathHasItsCost` re-picked again (11 to 8) in its own commit.

- [x] **A hunt names its quarry** (D34): the command and the record's quarry, the market paying on its death by damage to it, the hunters going for it, the hunt player and the guild's focus; `HuntBountyTests` (a named hunt refused and posted, paid on the quarry's death, a hunter going for it, a load keeping it), `ClearOrderTests.TheNamedIsTheFocusFirst`. Golden unchanged; no DoD moved.

- [x] **The avenger** (D35): the deed and the epithet by their recipes, counted at the killing blow, told; `NamedCreatureValidator` 10 tests, `DeedsValidator`, `DeedNamesTests`. Golden unchanged.

- [x] **Re-measured** (`docs/skills-model.md` §5.12): growth and legends as §5.10 in careful play; on the bold pairs named beetles down more and are slain less; seeds 1–120 both ways; the soak 18 of 18 and 20 of 20 on each player profile. `DeathHasItsCost` re-picked twice (S7.2, S7.3), no other DoD moved.

- [x] **The client** (D37): the mark and the amber name, the inspector, the board's quarry, the dossier's grudge, the vow and the avenger's word; `NamedCreaturesOnScreenTests` (3 tests). The art sheet's one new sprite (`Badge_Named`) looked at; the art pins re-recorded in their own commit.

- [x] **DoD `TheBeetleThatRemembers`** (gate seed 3): on the guild's clears, the beetle that downs Kwame is Kwame's Bane at t19052, the party's focus at once, and Lane slays it at t19218, Kwame's Avenger; a creature named, focused and avenged on 10 of 23 gate seeds over ten days, the days holding on all 10.

- [x] **S7's gate:** core 335/335, client 549/549 in the pinned image (renders byte for byte; the art pins' one new sprite), golden 3/3, the MonoGame and Android compiles with 0 warnings; seeds 1–120 and the soak at S7.6, with no simulation change after them.
- [x] **The developer's review of S7.1–S7.3** (passed 2026-11-23, with the play session): the supervised steps (the creatures' rule and save, done while the producer was away after their go): `212dd3d` (a name and format 13), `378d58d` (growth and the lead), `afce1f3` (grudges), each flagged in its message.
- [x] **The producer's look** (passed 2026-11-23, within the play session). D31–D35 and D37 stand as delivered unless overturned. What to look at:
  - **Start:** the desktop game (`dotnet run --project dotnet/Simpiens.Desktop -c Release -- --seed 3 --playtest`), at 5× or 10×. Recruit four, arm them at the stall (or build the forge), form a party and send a clear against a charted lair. On seed 3 the beetle that downs Kwame takes his name. To force it anywhere: select a resident in a lair and press the dossier's PLAYTEST Down while a beetle strikes, or let a beetle down an unarmed resident.
  - **On the map:** the named creature's red skull and its name in amber over it ("Kwame's Bane"); selected, the selection names it.
  - **The inspector** (click the creature with the panels hidden): "A stone beetle, a bane of Deep Seam. It downed Kwame. Its foe: …".
  - **The chronicle:** "The stone beetle that downed Kwame in Deep Seam has a name now: Kwame's Bane.", its rank's rise ("… the second it has downed: its name grows to Scourge."), "Bram is Vengeful now: Kwame's Bane felled a friend.", and "Lane slew Kwame's Bane in Deep Seam." with Lane's epithet, Kwame's Avenger.
  - **The bounty board:** Hunt a Lair offers "Kwame's Bane, of Deep Seam" beside its lair; the card names the quarry.
  - **The dossier:** a Vengeful crawler's legend tip says whom it hates; the avenger's epithet in its name.
  - **Moments** for your people: the vow when one of them takes a grudge, and the avenger's word.
  - **Decided by exception:** the titles' growth (+20% health and +10% attack a rank, to 3), the grudge's warmth line (40) and eased bar (a quarter), only a named creature keeping a foe, a death after its downing adding nothing to a name, a boss never named, the placeholder words.

- [x] **The Legend gate** (C.1), on the final build: core 335/335 (every live scenario among them, the 23 gate seeds' day, `TheOutpostRemembers` and `TheBeetleThatRemembers`), client 549/549 in the pinned image, golden 3/3, the MonoGame and Android compiles with 0 warnings (all at S7.9, no code changed since); seeds 1–120 120/120 with and without the guild and the soak (18 of 18; `guild`, `crafting`, `hunting` 20 of 20 each) at S7.6, with no simulation change after. Legend complete over 28 days: `docs/skills-model.md` §5.13.

- [x] **The close-out** (C.2, 2026-11-22): the roadmap, this epic, the focus file, `architecture_history.md`, `AGENTS.md` (recipes: an epithet, a scar, an earned trait, a creature title) and the skills model (§3.9, the legend's rules; §5.11–§5.13) reconciled; findings F13–F17 here; the plan deleted.
- [x] **The merge:** with plan 4's, as PR #27 (2026-11-23; S9).

### S8. Masterworks (done 2026-11-22, `feat/epic11-masterworks`; the review of S8.1 and S8.3 and the look passed 2026-11-23, within the play session)
- [x] **The forge's makes measured** (S8.0): `docs/skills-model.md` §5.14. With the hunting players the forge makes Masterwork pieces on 14 of 23 gate seeds in two weeks (193, by 18 smiths) and on 21 in four; inspiration's chance set at 8% (D41).
- [x] **The mark and the record; the save's one raise** (D38–D40; supervised, for review): `ItemInstance.ItemId` retired for a masterpiece's mark at all 184 constructions (`c7daa44`); `MasterpieceRecord` (132 bytes), `MasterpieceService` in the workshops' block, `Grades.Masterpiece`, format 14 (`d63799c`); `MasterpieceValidator`, the round trips in `SessionRestoreValidator`. Golden unchanged.
- [x] **Inspiration and its name** (D41, D42): `InspirationRules`, `MasterpieceNames`, the hook at a finished make, the deed and the chronicle's line; `InspirationValidator` (5 tests). Golden unchanged.
- [x] **Through every hand** (D43, D44; supervised, for review): the shelf at the sale and the gift, handed back whole, the pickup's owner, the kills (`8e2aa62`); `MasterpieceFlowTests` on the live outpost, `MasterpieceValidator`'s sixth test. Golden unchanged.
- [x] **Re-measured** (S8.4, `docs/skills-model.md` §5.14): with the hunting players 16 masterpieces on 11 gate seeds in two weeks, 12 worn by the end, 11 kills on them; 37 on 16 in a month. Seeds 1–120 120/120 both ways; the soak 18 of 18, and the `guild`, `crafting` and `hunting` profiles 20 of 20 each; no DoD moved.
- [x] **The client** (D45): names, stories, the maker's line, the shelf's words, the moment; F16 fixed (the dossier fits at 720 rows with every optional line); `MasterpiecesOnScreenTests` (2), `DossierFitTests` (2); the four 720-row dossier renders looked at and re-recorded in their own commit (`5928aaf`).
- [x] **DoD `AMasterpieceHasAMaker`** (gate seed 424242, with the hunting players): Maya, the forge's Journeyman smith, makes the Low Promise on day 5 (t43268), and Idris wears it at t46013; a save and a load keep its record, its mark on Idris, its owners and its maker's name. Over two weeks a masterpiece is made on 11 of the 23 gate seeds and worn on 8, the days holding on all 23.
- [x] **S8's gate:** core 339/339, client 553/553 in the pinned image (renders byte for byte, the four re-recorded for F16), golden 3/3 unchanged throughout S8, the MonoGame and Android compiles with 0 warnings; seeds 1–120 and the soak at S8.4, with no simulation change after them.
- [x] **The developer's review of S8.1 and S8.3** (passed 2026-11-23, with the play session): the supervised steps (the item system and the save): `c7daa44`, `d63799c` (the mark, the record, format 14), `8e2aa62` (through every hand), each flagged in its message.

### S9. The gate (done 2026-11-22, `feat/epic11-masterworks`; the producer's play session passed 2026-11-23)
- [x] **DoD `EpicElevenTogether`** (D46, gate seed 5): with the forge's and the still's players and the guild's armed clears, a passion's band, a technique, an epithet, a scar and a named creature on day 3, a calling and a masterpiece on day 7, the days holding; saved then, the session loads into a fresh one byte for byte and to the same world hash and plays on a game day. All seven on seed 5 alone of the 23 in two weeks (F19).
- [x] **The soak's bands** (D47, S9.2): on the final simulation code every profile holds its band (the regular soak 18 of 18; `guild`, `crafting`, `hunting` 20 of 20 each); the bands unchanged (`docs/economy-model.md` §7, `docs/skills-model.md` §5.15).
- [x] **The epic's gate** (S9.3), on the final build: core 340/340 (every live scenario among them: the 23 gate seeds' day and all nine of the epic's DoDs), client 553/553 in the pinned image (renders byte for byte), golden 3/3, unchanged through plan 4; the MonoGame and Android compiles with 0 warnings; seeds 1–120 120/120 with and without the guild.
- [x] **The producer's play session** (D48): Epic 11 played through. **Passed 2026-11-23:** "All of this is a pass"; of the dynamic scenes' speech bubbles, "an unexpected but nice touch". D38–D48 stand as delivered; S7's look and S8's folded into it. What to play:
  - **Start:** `dotnet run --project dotnet/Simpiens.Desktop -c Release -- --seed 5 --playtest`, at 5× or 10×. Build the forge (a smith hired, blades ordered) and the still (draughts), recruit four, arm them from the stall and send a clear against a charted lair. On seed 5 every layer shows by day 7.
  - **Craft:** flames on the skills a crawler loves (dossier, roster); "asks 7g" when a hand passes Apprentice; primers on the shelf and the drill yard (200g); "taught by" in the dossier.
  - **Technique and calling:** the choice scene at a band reached; the dossier's Sponsor opens the technique tree, where a click offers the other technique; a calling's word on every card and its badge, its role in the party.
  - **Legend:** epithets in names ("Corrin Beetlebane"), the legend line and its tip; a scar on a face after a downing; the chronicle in a skill's voice; first blood.
  - **Named creatures:** a beetle that downs a member takes its name (a red skull, the name in amber), grows and leads; Vengeful friends; a hunt naming its quarry on the board; the avenger's epithet.
  - **Masterworks:** the chronicle's "…, inspired, made a masterpiece at the forge: the …"; the inspiration moment; the stall's row naming it ("masterpiece the … by …"); sold or given (the guild's Give), its name in amber on the wearer's gear line, its story in the line's tip (maker, day, owners, kills).
  - **At 720 rows:** the dossier fits its frame (F16).
  - **Decided by exception:** inspiration's 8% and its multipliers, one a day; a masterpiece a grade above Masterwork; handed back, mended for nothing; kills counted on every masterpiece worn; the placeholder words; F14–F19.
- [x] **Epic 11's numbers at the close** (C.1): `docs/skills-model.md` §5.16, 28 days on the gate seeds with every layer: growth without a player as at plan 3's close to the digit; with the hunting players 3.65 residents a seed hold a Journeyman's skill (3.48 before masterpieces), epithets on every seed, masterpieces on 16; nobody reaches Master in a month.
- [x] **The close-out** (C.2, 2026-11-22): the roadmap, this file, the focus file, `architecture_history.md`, AGENTS.md (masterpieces in the workshops' and items' notes, the new DoDs, a recipe: a masterpiece word; the item id's quirk struck off at S8.1) and the skills and economy models reconciled; findings F18–F19 here; plan 4 and the plans' index deleted.
- [x] **The merge** (2026-11-23, "merge and close it out"): plans 3 and 4 as one PR, #27, from `feat/epic11-masterworks`, which carries plan 3's commits (two PRs would have been stacked).

## 5. Deferred and out of scope

| Left out | Owner |
| :--- | :--- |
| Doctrine: the guild's web, bought with renown and kept through the descent | After Epic 12 and rival guilds |
| Ambitions, and retirement into staff (mentor, quartermaster) | Later, with the guildhall's growth (Game Design Proposal §5) |
| Rust | Only if a measurement shows specialists fail to emerge (Q5) |
| Skill families, and a curve per skill | When a design needs them; K9.8's seam is where they enter |
| Scouting as a skill | Epic 12, the descent |
| Trade as a skill | When rival shops exist |
| Fights between crawlers (the design's "lethal rivalries") | Later, deeper floors |
| The hall's wall of the dead and the retired | Later, with ambitions |
| Tavern rumours written by a language model | Epic N, the agentic narrative engine |
| Techniques' acts of their own (A4's third kind: a rallying shout, a field splint) | A later plan, when a technique needs one (D14) |
| Leadership's techniques and primer; the Captain's capstone stat | A later plan, when leading needs a choice or a book (D19, D23) |

## 6. Risks

| Risk | What we do |
| :--- | :--- |
| Passions and challenge change every seed's growth, and K9's DoDs were tuned on flat practice. | "No passion" is today's rate. Re-measure as K9.7 did, move a DoD's seed in its own commit, re-record golden in its own commit. |
| Upkeep moves the soak's bands and what the stall can afford (Part 2's F14). | Its numbers live in `EconomyTuning`. The soak's profiles are re-measured at S2, and the producer sets the bands. |
| Techniques multiply: 42 to 63 rows, each a balance risk. | Bounded stacking (A5); about six per specialist; a validator per kind of effect; the effects step supervised. |
| Ten milestones, three of them new systems. | S8 can split into its own plan with no loss to the rest; Doctrine stays out (Q1). |
| Named creatures need downings and deaths, which careful play rarely gives (Part 3's F6). | A downing counts, not only a kill. The scenario uses the hunt or the Clear order. |
| The Nemesis patent. | Every claim needs an avatar the player operates. Crawlers stay autonomous; any character the player pilots goes to counsel first (Q13). |
| Cards get crowded. | The roster shows a calling and a best band; the dossier holds the rest and still fits 720 rows. |
| Planner facts run out (48 of 64 after plan 1). | Choices weigh through `Considerations` first; a new fact needs a reason (A10). |
| The traits record grows past its room. | Fixed capacity, its size pinned as the economy records' are; a bump only by plan. |

## 7. Findings
**At the close (2026-11-23), the open findings' owners:** the economy under every player, F3, F6 and F9, the producer's and unscheduled with Epic 10's F14 ([docs/economy-model.md](../economy-model.md) §8); F11 and F13, design questions, the producer's; F15 and F19, to trace in Epic 12's groundwork unless the producer schedules them sooner; F4, F5, F8, F10, F12, F14, F17 and F18, watches.

- **F1 (2026-11-16, S0.3): the mastery budget wouldn't bind in 14 days.** On the 23 gate seeds over 14 game days, no resident holds two skills past Apprentice, with no player or with the `hunting` players (`docs/skills-model.md` §5.1). Nobody reaches Master, and the highest level is 8. As drafted, `SpecialistsEmerge` (S2) asks for a skill held by the budget by day 14. Passions and teachers speed growth, so S1.5 and S3 measure again. If the budget still never binds, S2's DoD asserts the rule at every tick and the asking wage live, and the budget's own outcome is proven where growth allows (a longer run, or a validator). [Possibly Complex: a DoD's shape; decided at S1.5]
  - **Settled at S1.5 (2026-11-16):** with passions and practice by challenge, still nobody holds two skills past Apprentice in 14 days (`docs/skills-model.md` §5.2). `SpecialistsEmerge` asserts the rule at every tick and the asking wage live, and the budget's own outcome is proven by a validator.
- **F2 (2026-11-16, S0.3): ranged and medicine never grow.** No resident practises either in 14 days on any gate seed. The hunting players arm blades, and no rescue happened. Teachers (manuals and the yard, S3) are these skills' only road until the guild arms bows or someone falls in danger. [Basic: a measurement that S3 reads]
  - **Answered by the primers (C.1, 2026-11-17):** with the teachers, ranged grows 2.7 to 2.9 levels a seed and medicine 1.6, with or without a player, mostly from the primers (`docs/skills-model.md` §5.5). Neither yet goes past Apprentice: that waits for bows in the guild's hands and for rescues.
- **F3 (2026-11-16, S1.5): the whole workshop loop plays through on 1 of the 23 gate seeds.** `MeasureTheWorkshopLoopOnTheGateSeeds` (both stations, the guildhall's guild of eight in two parties, seven days) plays through only on seed 1 (3 of 23 with skills at K9). The rest fall short on members quitting for want of pay, the forge's respirators or a party's trips. That is Epic 10's open F14, the economy under every player, made a little worse by faster growth. `TheWorkshopLoopPlaysThrough` moves to seed 1. The producer tolerates such flukes until they ruin a scenario; this one still has a seed. **Since the teachers (S3.6):** it plays through on 3 of the 23 (7, 18 and 20), and the DoD is on seed 18. [Possibly Complex: the producer's economy decision, unscheduled]
- **F4 (2026-11-16, S1.5): under-armed pairs rarely die now.** `DeathHasItsCost` sends two unarmed members against the beetles under the Bold rule. Over ten days a member dies on 1 of the 23 gate seeds (2 of 23 at Epic 10's K10.2a), and on 12 of seeds 21 to 100: rescuers carry most of the fallen out alive. Faster growth moves who stands where. Not traced: the medicine skill gets no practice in the growth measurement, so it isn't the rescuers' skill. The DoD moves to seed 62, off the gate seeds. **Since the teachers (S3.6):** a death on 7 of the 23 gate seeds over ten days, and the DoD is back on gate seed 16; deaths swing with timing, not a trend to trace. [Basic: watch; trace if deaths vanish on wider seeds too]
- **F5 (2026-11-16, S1.7): thrashing over fourteen days with the hunting players.** S1.7's measurement plays the `hunting` players for fourteen days on the gate seeds. Gate seeds 20261009 and 18 fail their days on visual-state thrashing (10 and 6 thrashes, with a jitter each). The days' checks hadn't run this long with every player before, so it isn't known whether Epic 11 brought it on. It is the crowding and planning kind of Epic 10 Part 3's F4, F5 and F11. [Basic: watch; trace one if a gate check shows it]
- **F6 (2026-11-17, S2.4): over two weeks the crafting and hunting guilds fall apart for want of pay.** Over 14 days on seeds 1–10, the `crafting` profile's guild loses members to unpaid wages on 8 seeds (up to 10 quits) and the `hunting` profile's on 7 (up to 18). Only one hand under contract stands past Apprentice at the end, for 1g a visit, so upkeep isn't the cause. It is Epic 10's open F14 seen over a longer run; the `guild` profile alone holds on all 10. The producer tolerates the economy until it ruins a scenario, and no scenario runs those profiles that long. [Possibly Complex: the producer's economy decision, unscheduled]
- **F7 (2026-11-17, S3.6): the primers' wholesale at 8g strained the crafting loop.** At 8g the caravan's first visit took 56g, when the stall is at its poorest, and the crafting profile's stations made nothing by day 3 on 6 of 20 seeds (the band asks 16); without primers 19, with the mentors off still 14, at 2g 16. The armed clears agreed (21 of 23 cleared without primers and at 2g, 18 at 8g). Set at 2g. It is the same strain as F6 and Epic 10's F14: the stall can't take a new cost early. [Basic: fixed; the band sits at its edge, 16 of 16]
- **F8 (2026-11-17, S3.6): teachers are Apprentices, so far.** Over two weeks every learner taught to Apprentice was taught by an Apprentice 3 to 5; nobody reaches Master (F1), so the epic's "a Master teaches an Apprentice" waits on growth past Journeyman. Mentors teach mostly at the seams (16 of 22 in mining). [Basic: watch; plan 2's measurements read it]
  - **At plan 1's close (C.1):** the same. The highest level in two weeks is 7, an artisan's (`docs/skills-model.md` §5.5). Plan 2 owns it: a technique at Master won't be seen in two weeks unless growth past Journeyman quickens.
- **F9 (2026-11-19, S4.7): with techniques, the crafting loop loses members to pay on more seeds.** In the `crafting` profile a quit for want of pay comes on 12 of seeds 1–60 against 5 on `main` before plan 2, while the treasury at day 3 is the same on average (186g against 183g) and goods are made on 50 of 60 against 52. Within the band's quarter across the 60 (20%), but 6 of seeds 1–20 alone (30%). By the producer's standing word ("judge a drifting band across seeds; retune only when no seed choice saves a scenario"), no retune: `TheCraftingLoopHoldsOnMostSeeds` judges seeds 1–40 (7 of 40). The paces techniques change move which seeds' treasuries run dry at a visit; it is Epic 10's F14 and plan 1's F6 again. [Possibly Complex: the producer's economy decision, unscheduled]
- **F10 (2026-11-19, S4.7): the vermin's hollow isn't charted on gate seed 3's day.** Its scout opens the Deep Seam at t659 as before, but nobody wanders near the beetle hollow all day (on `main` a crawler charted it at t3614). The hollow is charted on 22 of 23 gate seeds, and `VerminDriveTheLoneAway` asks 21; every other check holds on every seed. Charting was emergent, never a promise. [Basic: watch]
- **F11 (2026-11-19, S5.6): a skilled, best-armed loner would brave the Matriarch's warren.** A bold resident at Apprentice in melee or better, given the glowstone edge and the ring coat, expects to clear her warren alone with health to spare on 11 of 23 gate seeds (19 of 59 bold residents; `MeasureWhoBravesTheWarrenOnTheGateSeeds`). It held before plan 2: melee 3 expected 57 harm of 60 to spare without techniques. `NobodyHuntsTheMatriarchsWarrenAlone` passed on the default seed only because its bold held no melee talent; since Leadership moved every draw it is on gate seed 1 (the scenario holds on 12 of 23). Whether the Matriarch should stand against a skilled loner (Epic 10 Part 3's Q13: "a boss needs a party") is the producer's. [Possibly Complex: a boss's numbers, the producer's decision]
- **F12 (2026-11-19, S5.9): a Warden earned during a run is rare.** Over ten days of the DoD's scenario a guild member became a Warden on 2 of 23 gate seeds: the drill yard teaches melee to 5, and a member's melee seldom passes the talent it started with, so a member's calling is mostly its spawn's. Wardens at spawn are common (16 across the gate seeds at day 14 with the hunting players). [Basic: watch; plan 3's legend may give fighters more practice]
- **F13 (2026-11-20, S6.0): nobody falls without a party in a lair.** Over 14 and 28 days on the gate seeds, with no player or with the soak's hunting players, no crawler is downed by a creature or a hazard, so nobody is rescued and nobody dies (`docs/skills-model.md` §5.9): residents keep out of danger they can't clear, and the hunting players' parties carry draughts, which they drink before they fall. **Corrected at S6.8:** the guild's ordinary clears (armed from the stall, no draughts, the Steady rule) down a member on 12 of the 23 gate seeds in ten days, and each is carried out and lives (`TheOutpostRemembers`, seed 3). So scars and named creatures come where the player sends parties into lairs, which is the design's intent; whether a crawler alone should ever fall (a bolder resident, a lair braved alone) is the producer's. [Basic: watch; the DoDs run the guild's clears]
- **F14 (2026-11-22, S7.6): a named creature lives on only where its attackers break off.** On the guild's clears the party slays the creature named for its fallen in the same fight (32 of 32 over two weeks), so a hunt naming its quarry never comes up in live play; its mechanism is proven by `HuntBountyTests` and the board's test. On `DeathHasItsCost`'s bold pairs the named beetles grow and lead and the hollow becomes a wall: 198 downings against 137 before S7, 13 deaths against 7, 34 of 49 named slain (`docs/skills-model.md` §5.12). The scenario's seed moved twice (S7.2, S7.3). Whether a named creature should outlive more fights (and a hunt be posted on it) is the producer's. [Basic: watch]
- **F15 (2026-11-22, S7.2): two new day failures in the bold pairs' stress scenario.** Since named creatures grow and lead, `MeasureUnderArmedClearsOnTheGateSeeds` fails the outpost's day on gate seed 1 (six movement anomalies from t19302, a harvest's jitter and thrashing) and gate seed 20 (a resident starving for 1,571 ticks), besides seeds 9 and 12's trust, which failed before S7. The scenario doesn't assert the days and no gated scenario fails (the gate seeds' day, seeds 1–120 both ways, the soak). The starving resident may be a fallen member lying until healed. [Possibly Complex: investigate, a stress scenario] **Checked 2026-12-28 (Milestone 6B stabilization):** still 3/23 starving / 2/23 deaths in this un-gated bold-pairs stress scenario; preempting `SleepAtBunkIntent` with `EatCarriedFoodIntent` regresses starving to 10–13/23 by breaking bunk claims/healing, so kept as an un-gated stress-test watch (deferred to an in-bunk mechanism if needed).
- **F16 (2026-11-21, the playtest tools): the dossier overruns its frame at 720 rows.** By about 6 pixels, so the sway's button (and with the playtest tools, their row) is clipped at the bottom in the committed 720-row renders; the optional lines (techniques, legend) take 14 pixels from the feelings each but cost more with the column's spacing. Not seen at 1080 or larger. [Basic: a layout fix, with renders after a look]
  - **Fixed at S8.5 (2026-11-22):** each optional line took its 14-pixel line but not the column's 4 of spacing from the feelings' list, and the list sat 2 pixels too tall: now 18 a line and 68 high, and `DossierFitTests` holds the sway's button inside the frame at 720 rows with every optional line (with the playtest tools, with the usual two). The four 720-row dossier renders were looked at and re-recorded.
- **F17 (2026-11-22, S7.4): one allocation in the frames' capture, once.** `WorldViewFramesTests.ASteadyCaptureAllocatesNothing` saw 880 bytes over 100 captures in one pinned-image run, in code S7 didn't touch; it passed alone five times and in every run since. [Basic: watch]
- **F18 (2026-11-22, S8.4): masterpieces come where a guild buys arms.** With the hunting players a masterpiece is made on 11 of 23 gate seeds in two weeks; with the crafting player, whose stations make mostly draughts, on none (7 on 4 seeds in a month), and none was made in grief, since nobody dies near a Journeyman smith in careful play (F13). The forge works when someone buys from it. [Basic: watch]
- **F19 (2026-11-22, S9.1): with the forge, the still and the guild's clears for two weeks, trust toward the player stalls on most seeds.** `MeasureEpicElevenTogetherOnTheGateSeeds` plays the forge's and the still's players with the guild's armed clears for 14 days: the outpost's day fails its trust check on 15 of 23 gate seeds ("trust toward the player rose for only 0 of 12 (need 8)"), and once on a lone entry into a known lair (424242). `TheBeetleThatRemembers` plays the same clears without the still for ten days with the days holding. Not traced: the still's draughts priced into the stall, the clears' downings and grief, or the run's length. `EpicElevenTogether` runs on seed 5, where every layer shows and the days hold. [Possibly Complex: investigate] **Resolved (verified 2026-12-28):** passes trust on 23/23 gate seeds on `main`.

