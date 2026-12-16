# Epic UI-Beta: Crawler Identity and the Interface Pass

- **Status**: COMPLETED (2026-12-15). B0 and B1 merged as PR #17 (2026-10-30). B2 to B5 and the UI polish (Lantern & Stone) merged into `main` as PR #22 (2026-11-04); every look passed. **B6 (the gate) closed on 2026-12-15 inside [Epic UI-6](epic-ui-6.md) (`LiveClientGateTests`, `feat/ui-6`)**; producer play session invited on PR review. Status is owned by [ROADMAP.md](../ROADMAP.md). Decisions and deviations: `.agents/architecture_history.md`. Working plans were deleted at close-out.
- **Track**: Track B: UI / UX & Player Interface. An interstitial, as UI-Alpha was: Epic UI-4 and UI-5 keep their places with Epic 10's Parts 2 and 3.
- **Source**: the Claude Doc "Epic UI-Beta: Crawler Identity and the Interface Pass (draft)" (2026-10-29, Hearthlight added 2026-10-30), with the producer's answers below.
- **Builds on**: Epic CLIENT (the KNI client; the graphics work's sprite kit, art catalogues and icon atlas), Epic 10 Part 1 (drifters, health, gear).
- **Milestones**: B0 to B6 (Part 3's draft uses L0 to L6).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Very Complex** for what remains (B2–B6), as an epic. Each milestone is Possibly Complex (§4). B2's plan stamps each of its steps.

---

## 0. Producer intent and decisions

On 2026-10-29 the producer asked for a UI epic to follow Epic 10 Part 1. The core story: select a crawler in the menus and see its portrait in a window. It should also lay the foundation for randomly generated bodies: skin tone, female and male, hair colour, "racial body types". On 2026-10-30 the producer chose the Hearthlight look for portraits, from four styles drawn on the draft's eight crawlers, and then said: "start B0 and B1 on one branch one PR".

| # | Decision | Answer |
| :--- | :--- | :--- |
| Q1 | Name, place, timing | "Epic UI-Beta: Crawler Identity and the Interface Pass", Track B. **B0 and B1 started 2026-10-30, before Epic 10's G4** (producer: "start B0 and B1"), not after Part 1 and R1–R6 as the draft proposed. G4 and R1 rebase onto B1's save format and hash. |
| Q2 | Where a look lives | In the core: plain data on the crawler, saved with it, drawn at spawn from the seed on its own random stream. The golden hashes are re-recorded once, for the new data. |
| Q3 | What a look holds | Lineage, body frame (female or male), build, skin tone, hair style, hair colour, facial hair, eye colour, face shape, two clothing colours, an outfit and an accessory. Age, scars from hazards and tattoos come later. |
| Q4 | Lineages | A table of any length; this epic ships two: humans and one short, broad people, working name "delvers". The world's peoples, names and lore are the producer's to write. |
| Q5 | Do looks matter to play? | **Lineage traits, as a design of their own, later** (the draft's default and alternative were swapped in the draft). This epic changes no stat, price, need or decision: the save holds a lineage id, so a later traits design adds catalogue fields, not save fields. |
| Q6 | How looks are drawn | Skin tones span the full human range with even odds; hair texture, colour and style vary independently of skin; female and male about half each; lineages are fantasy peoples, never real-world ones. |
| Q7 | Names | A name fits the body frame (feminine, masculine and neutral lists), is unique among the living, and is saved. Titles stay. Each seed's names change once. |
| Q8 | What clothes say | Clothes become the crawler's own colours and cut. State shows by pose, by the marks over the head and by the badge in the menus. Hazard gear is a miner's helm with a glowstone lamp, over the hair; guild members wear the guild's tabard. |
| Q9 | Portraits | 48×48 pixel-art busts in the Hearthlight look, at 2× in the dossier and the inspector and 1× on cards; the expression follows the state. Three-quarter, lit from the top left with a warm rim, the hub's stonework behind, a frame whose metal says standing. |
| Q10 | The map inspector | A card at the bottom left while a crawler is selected on the map: portrait, name, state, health and needs, action, Open dossier, Follow. |
| Q11 | The interface pass (B5) | Tooltips; the time of day in the header; a grouped chronicle; alerts that find their crawler; the stall opens the merchant terminal; icons in the bounty board's dropdown; debug ids in Debug builds only; a key help overlay; state marks that don't rely on colour. |
| Q12 | Done, and pull requests | B1's live scenario on the real outpost; a client test that the selected crawler's portrait is its own look; the producer's looks at B0, B2 and B3; a play session at B6. **B0 and B1 share one branch and one pull request** (producer, 2026-10-30); later milestones one pull request each. |

The working plan's decisions D1–D8 (2026-10-30) were accepted by the producer's go; where one branch changed them, the plan says so.

---

## 1. What the player sees today

Every crawler is the same 16×16 figure: one skin tone, one brown haircut, and an outfit whose colour shows its state. The dashboard knows each crawler but never shows one:
- The dossier has no picture: a name, a state badge, five bars, the goal and the action, and the affinities as text.
- Names carry debug ids ("Rosa the Guardian [SwarmAgent_0]"). A name is a hash of the entity id into 48 fixed names, so two residents can share one, and a name never follows the body.
- Lists show words only; the map has no inspector; cutscenes have no faces.

## 2. User stories

| # | As a player, I want… | So that… | Milestone |
| :-: | :--- | :--- | :-: |
| 1 | a portrait of the crawler I select, in the dossier | I know who I am looking at (the core story) | B3 |
| 2 | every crawler to look different on the map | I can follow one without selecting it | B2 |
| 3 | crawlers born with varied bodies: female and male, builds, skin tones, hair, lineages | the outpost feels like people, not copies | B1, B2 |
| 4 | the portrait to show how the crawler feels | I read its state at a glance | B3 |
| 5 | a card with the portrait when I click a crawler on the map | I learn who it is without leaving the map | B4 |
| 6 | faces beside names in every list | I recognise crawlers everywhere | B4 |
| 7 | the speaker's face in cutscenes and scene bubbles | I know who is talking | B4 |
| 8 | to click a face anywhere and have the camera find that crawler | a list leads me to the map | B4 |
| 9 | names that fit the crawler and are never shared | I can tell crawlers apart in the chronicle | B1 |
| 10 | tooltips, the time of day, a calmer chronicle and alerts | the interface explains itself | B5 |

The developers' story: a new hair style, skin palette or lineage is a row in a table, checked on a review sheet and pinned by tests (B1 to B3).

---

## 3. Design

### 3.1 The look as data (B1)
A crawler's look is a 16-byte record, `CrawlerLook`, drawn once at spawn and saved with the crawler. Each byte is an option's id in a catalogue; the core holds ids and odds, never colours or pixels (the item system's split: `ItemCatalog` holds an art key, the client's `ItemArt` the picture).

| Gene | Options | On the map (16×16) | In the portrait (48×48) |
| :--- | :--- | :--- | :--- |
| Lineage | human, delver | height and proportions | head and shoulders |
| Body frame | female, male | hair-style odds | face shape, brows, facial-hair odds |
| Build | slight, average, broad, heavy (a lineage offers some) | torso width | neck and shoulders |
| Skin tone | 10 human tones, light to deep; delvers add ruddy and ash | skin | skin ramp |
| Hair style | shaved, crop, side part, long, ponytail, bun, braids, curls, coils, mohawk | the head's outline | back and front hair |
| Hair colour | 9 natural (black to white), 3 rare dyes | hair | hair ramp, brows |
| Facial hair | none, stubble, moustache, beard | beard only | jaw |
| Eye colour | brown, hazel, green, blue, grey, amber | too small | eyes |
| Face shape | round, oval, square, long | too small | head |
| Clothes | two of 12 colours | shirt and trousers | collar and shoulders |
| Outfit | tunic, jerkin, cloak, hood, robe, furs, pauldron, scarf | not drawn | the cut of the collar and shoulders |
| Accessory | none, earring, circlet, feather, scar, warpaint | too small | ears, brow or face |

- `LookCatalog`, static and immutable like `ItemCatalog`, lists each lineage with the options it offers and their odds. Option ids are never reused. 0 means unset in every gene.
- `CrawlerLook.Generate(seed, id)` draws on its own salt of `SimRandom`, as `AgentPersonality.Generate` does, so no decision, path or price can change. Genes draw in a fixed order; a gene added later draws last.
- Every crawler gets one: residents, drifters, the Dev Map's pens.
- Names come from feminine, masculine and neutral lists. At spawn the host draws from the frame's list and the neutral one, skipping names already used. The name is saved; the identity service reads it.
- Saved and hashed: the look joins the crawler's save record (the save format rises once) and each crawler's line in `WorldStateHash`.

### 3.2 Bodies on the map (B2)
A body is baked once per look, on the CPU: today's 24 pose frames are drawn in key colours (skin, hair, shirt), so a look is a palette plus overlays (hair styles and facial hair at each frame's head anchor; builds and lineages as transforms of the torso and legs, with a hand-drawn override where a transform spoils a pose; worn gear and the guild's tabard on top). The bakes go into a region of the world texture kept for crawlers; drawing stays one quad per crawler. State shows by pose, marks over the head and the menus' badges (Q8). Tinted layers and a palette shader were rejected (no hue-shifted shadows; triple the draw items); a shader waits for a measured need on a phone.

### 3.3 Portraits (B3)
A 48×48 bust baked in layers from the same look, back to front: the plate; hair behind the head; shoulders and collar in the outfit's cut; neck; ears and head; eyes, brows, nose and mouth; facial hair; hair in front; the accessory, the helmet and the tabard; the outline. Expressions follow the state through one small table in the presentation (content, tired, hungry, frustrated, scared, hurt, asleep). Portraits are baked into a portrait atlas, like the icon atlas, at 1× and 2×, drawn 1:1.

**The look: Hearthlight.** The key light comes from the top left, banded into the four tones of `SpriteKit.RampOf`'s ramps; edges take the map's outline colour in shadow. Busts are three-quarter, with a one-pixel warm rim on the far edge. The hub's stonework sits behind the bust and a frame by standing (iron for residents, bronze for drifters, blued steel for guild members) around it, both outside the bake. Each layer writes tones, not colours, in integer maths, and the look's ramps colour them, as `ItemShapes` does, so the pins stay exact.

### 3.4 The interface pass (B4, B5)
B4 puts faces everywhere and adds the map inspector (Q10), affinities as rows, and click-to-find. B5 is Q11's list, each item strikeable.

---

## 4. Milestones

| Milestone | Delivers | Estimate (agent days) | Gate | Complexity |
| :--- | :--- | :-: | :--- | :--- |
| B0 | Spike: rough body and Hearthlight portrait kits (test-only), the people sheet, the design note (§9) | 1–1.5 | The producer's look at the sheet | Done |
| B1 | The look as data: `CrawlerLook`, `LookCatalog`, its own salt; names saved and unique; a register of everyone seen; save format raised; golden re-recorded once; a live scenario | 2–3 | The soak and the behaviour hashes hold | Done |
| B2 | Bodies on the map: body kit, crawler region, art pins, map renders | 3–4 | The producer's look: the sheet and the map | Done (2026-11-03, §10) |
| B3 | Portraits and the dossier: portrait kit and moods, atlas, header, cutscene speakers | 2–3 | The producer's look: portraits and the dossier | Done (2026-11-03, §10); the look passed |
| B4 | Faces everywhere: inspector, faces in lists, click to find | 2 | The frame-time gate | Done (2026-11-03, §10) |
| B5 | The interface pass | 2–3 | Tests and renders | Done (2026-11-03, §10); two items deferred or struck |
| UI polish | Lantern & Stone: the UI kit, the header, one window chrome, motion, the window's size, portraits that grow | (not estimated) | The producer's look | Done (2026-11-03, §10) |
| B6 | The gate: a client live test on the real outpost; docs | 1 | The producer's play session | Possibly Complex |

Every milestone passes the standing gate: a build with no warnings, `dotnet test`, the client's tests exact in the pinned image, and golden and the soak wherever the core changed.

## 5. Definition of Done

Done means looks and faces emerge in the live outpost with nothing injected, survive a save, and agree between the map and the menus.
- **Mechanism:** the look's validators (same seed, same look; each option at its odds; the catalogue; the save's round trip), the kits' art and portrait pins, the dashboard models' tests.
- **Live, headless (B1):** the real outpost on the 23 gate seeds, nothing injected: every crawler that spawns or arrives has a look; no two living crawlers share a name; across the seeds every lineage, frame, build, skin tone and hair style turns up; a save and load keeps every look and name; the golden hashes' behaviour and the soak match the run before the change.
- **Live, in the client (B6):** the day's first drifter arrives with a look of its own; selecting a crawler shows its portrait, baked from its own look and showing its mood; its body and portrait come from the same look; a click on the map opens the inspector.
- **The producer's looks and play:** the people sheet at B0, the sheet and the map at B2, portraits and the dossier at B3, a play session at B6.
- **Docs:** the roadmap first, then this file's status, then the focus file; `architecture_history`; "Adding a look" in `AGENTS.md`.

## 6. Architecture and rules

Only the core writes a look; everything after it reads. The roadmap's invariants (§1A) bind this epic.
- **Where code lives:** the core's `Simulation/People/` (the look, its catalogue, its generator, the name lists); the presentation's `Art/People/` (palettes and shapes, the body and portrait kits, the mood rule); the client's crawler region and portrait atlas.
- **Determinism and multiplayer:** a look is authoritative plain data drawn from the seed on its own salt, never from the shared stream or the clock. Changing one later is a typed player command.
- **Golden hashes and saves:** re-recorded once at B1, in their own commit; the save format rises once, at B1.
- **Nothing allocates per frame:** bakes happen at spawn, arrival, a gear change and a portrait's first showing.
- **Platforms:** texture writes use the API KNI and MonoGame share, or go through `XnaPlatform`; Android compiles at every milestone.
- **Generators never read a table or a sheet** (`ArtInitialisationTests`).

## 7. Risks

| Risk | What we do about it |
| :--- | :--- |
| Generated portraits look like programmer art | B0's spike draws Hearthlight heads for the producer's look; B3 is re-estimated from it; every layer stays replaceable by imported art in the key palette (M7) |
| The art grows combinatorially | Poses drawn once; builds and lineages are transforms; hair is an overlay at a head anchor; pins catch regressions |
| The core change disturbs the simulation | The look draws only from its own salt; the golden hashes' behaviour and the soak must match before the re-record, which is its own commit |
| Looks read as stereotypes | Q6's principles; options drawn independently; the people sheet shows the spread; lineages are fantasy peoples |
| Runtime texture writes differ on Android or MonoGame | Divergent calls go through `XnaPlatform`; both builds compile in CI |
| Faces in every list raise the UI's draw cost (F21) | The UI draw probe at B4; the frame-time gate holds |
| A mood flickers at a threshold | Hysteresis, and a mood holds a few seconds |
| Two residents look alike on the map | Measured on the gate seeds; the catalogue grows if they do |
| Every seed's names change at B1 | Render references and tests that name crawlers are updated once; older saves are already refused |

## 8. Deferred and out of scope

| Left out | Owner |
| :--- | :--- |
| Changing a look in play: an editor, renaming, dyes | Later, as a typed player command |
| Clothes and accessories as items | Epic 10 Part 2 (crafting) |
| Ageing, scars from hazards, tattoos | When the game has a calendar |
| Lineage traits that change play | A design of its own, later (Q5) |
| Pronouns in prose (the chronicle keeps names and "their") | Epic N |
| Real art: imported layers, 64×64, an art direction | Epic CLIENT M7 |
| UI scaling by display density; phones' portrait layout | Epic CLIENT M4 and M6 |
| Animation beyond two-frame loops | M7 |
| Shared render states for the UI (F21) | Only on B4's measurement |
| Sound in the interface | Unscheduled |
| The UI polish's flat leftovers: combo boxes, scroll bars and list cards in Gum's look; a window closing at once (no exit motion); the lintel's coursed mortar (an atlas region can't tile in Gum) | A later UI pass |
| Tooltips on the header's counters and the dossier's drive bars (they take no events) | A later UI pass |

## 9. B0 design note (2026-10-30)

The spike is test-only (`Simpiens.Client.Tests/People/`). It draws every look in the catalogue on today's poses and as a Hearthlight bust. It writes the people sheet, `render-output/people-sheet.png`, for the producer's look, and its counts to `people-sheet.txt`.

**Genes and odds.** These are as `LookCatalog` holds them (§3.1's table, ids by place from 1). Humans are 80 in 100 and delvers 20. Over 10,000 draws every option turns up at its odds (`LookValidator`).

| Gene | Odds |
| :--- | :--- |
| Frame | half each |
| Skin tone | even: humans across their 10; delvers across all 12, two of them their own |
| Build | humans: slight 20, average 45, broad 20, heavy 15. Delvers: average 30, broad 50, heavy 20 |
| Hair style | by frame. Women are more often long, ponytail, bun or braids; men more often shaved, crop or side part. Delvers are more often braided |
| Facial hair | women none. Human men: none 40, stubble 20, moustache 15, beard 25. Delver men: beard 70 |
| Hair colour | 9 natural colours by weight, 3 dyes at 1 in 100 each |
| Eyes | brown 30, blue 18, hazel 15, grey 15, green 12, amber 10 |
| Face shape | even |
| Clothes | even; the second colour never equals the first |
| Outfit | even |
| Accessory | none 50 |

**Bodies on the map (for B2):**
- **Colours are free.** Skin, hair and clothes are key colours in today's poses, so a palette option costs no art.
- **The head is found from the hair's pixels in 42 of 48 frames.** It fails on Idle 1 and both Panicking frames, whose eyes are drawn differently. B2 should hold a head anchor per frame as data (24 rows) rather than infer it.
- **Hair styles:**
  - five are drawn by rule as overlays at the anchor: shaved, crop, long, bun and mohawk;
  - the other five need their own small overlays: side part, ponytail, braids, curls and coils;
  - the lying pose needs its own head row.
- **Facial hair:** a face on the map is three rows. Hair across a whole row reads as a mask, so a beard hangs below the chin and a moustache is two pixels.
- **Builds:** broad and heavy work as a column shift of the torso. Slight needs a narrowing transform. The sleeping pose takes no build.
- **Delvers:** a trouser row removed reads as short and broad, with the head kept full size.
- **State:** once clothes stop showing state, the marks over the head (!, ?, the bubble, Zzz), the tool and the arms still tell most poses apart. Idle and Walking differ only by the legs. That is for the producer's look; B2 adds the marks Q8 lists if they're needed.
- **Budget:** a look's 24 frames are 6,144 pixels, or 12,288 with the helmet (48 KB). A 512×512 region of the world texture holds 21 looks with helmets: 12 residents, 3 drifters and room to spare.

**Portraits (for B3):**
- **The layers work in integer maths.** Each shape is a dome lit from the top left and banded into four tones; skin is softer. The look's `SpriteKit` ramps colour the tones. A warm rim lights the far edge, and the outline is the map's colour in shadow and the material's deepest tone where lit.
- **What drives the cost:**
  - the hair's silhouettes: 10 styles, each front and back;
  - the features per mood, of which the spike draws content and tired;
  - the outfits' cuts, of which the spike draws the tunic for all eight.
- **The study's look isn't reached yet:** its faces are more modelled and its hair more textured. B3's 2–3 days stand, with the hair as the main risk.
- **Budget:** a portrait at 1× and 2× is 11,520 pixels (46 KB). A 1024×1024 atlas holds 90.

**The dossier's header and the inspector** (B3, B4; at 1:1):

```
+-------------------------------------------+   +--------------------------------+
| AGENT DOSSIER                             |   | [48x48] Maya       [HARVESTING] |
| +--------+  Maya the Forager              |   |         health ####------      |
| | 96x96  |  Human, average build. Resident|   |         needs  ## ## ## ##     |
| | portrait| [HARVESTING]                  |   |         Mining ore in the Seam |
| | iron   |  Content. Health 100%.         |   | [Open dossier]  [Follow]       |
| +--------+                                |   +--------------------------------+
| drives, gear, intent below                |      the map inspector, bottom left
+-------------------------------------------+
```

**Names (B1; plan D4–D7):**
- Three lists (feminine, masculine and neutral) of at least 48 names each, Latin-1 only and at most 10 characters.
- A crawler draws from its frame's list and the neutral one, on its own salt.
- A name is never shared with anyone the session has seen while the lists last, then only with the living.
- The register of everyone seen outlives a drifter's departure, so the chronicle still names it, and is saved.

**Re-estimates:** B2 stays 3–4 days (the anchor table and five hair overlays are new work); B3 stays 2–3 days.

## 10. Progress

### B0 and B1 (done 2026-10-30, `feat/ui-beta`, merged as PR #17)
- **Delivered:**
  - B0: the test-only spike (bodies on today's poses, Hearthlight busts), the people sheet, the design note (§9).
  - B1, the core: `Simulation/People/` holds `CrawlerLook` (16 bytes, 0 = unset), `LookCatalog` (two lineages and their odds), `GivenNames` (three lists, Latin-1, at most 10 characters) and `DepartedCrawler`. Draws go on `SimRandomSalt.Look` and `SimRandomSalt.Name`.
  - B1, the crawler and the host: `AgentState.Look` and `GivenName`, drawn at every spawn and arrival. The register of departed crawlers is `SessionHost.Departed`. The identity service shows given names, and a respawn clears them.
  - B1, the save: format 7 (`CrawlerRecord.Look`, `CrawlerSave.GivenName`, `PopulationSave.Departed`).
- **Checks:**
  - `LookValidator`, `GivenNamesValidator`, the capture and restore validators, and `CognitionReadsNoLookTests` (no decision reads a look).
  - `OutpostWatch` judges who's who every tick of the 23 gate seeds' days. `CrawlerIdentityTests` checks options across the seeds, no name given twice in a day, departed drifters still named, and a save and load keeping every look and name.
  - The client: every name draws from the baked fonts.
- **The proof that behaviour didn't change (plan D8):**
  - Golden 3/3 and the soak were unchanged with looks and names live and the hash blind to them.
  - The re-record then changed only hex fields (1,262 of 1,271 lines). The economy, bounty and map parts are identical.
  - Four renders changed, and only where names are drawn: the dossier, the gossip bubble and two selected labels.
- **Gate:**
  - `dotnet test` 459/459 (core 118, client 341); the client's 341/341 exactly in the pinned image; golden 3/3.
  - MonoGame and Android compile with 0 warnings.
  - Seeds 1–120: 112/120, the same 8 seeds as `main` at `01a1321` (Epic 10 F3, F5).
- **Findings:**
  - `SessionHost.CrawlerSpawned` fires before the host gives a new crawler its personality, look and name, as it always has for restored state. Views read frames after the tick, so B2 bakes from frames, not from the event.
  - The head is found from the hair's pixels in 42 of 48 frames; B2 holds an anchor table (§9).
- **B0's gate:** the producer's look at the people sheet passed ("People sheet looks good", 2026-10-30).
- **Open for the producer:** the delvers' name and lore (Q4); names by lineage.

### B2 (done 2026-11-03, `feat/ui-beta-b2`, merged as PR #22)
- **Delivered:**
  - **The body kit** (`Simpiens.Presentation/Art/People/`): `ProceduralSprites.CrawlerKeys` keeps today's 24 pose frames in their key letters, and `HeadAnchors` holds each frame's head as data. `BodyKit` bakes a look's 24 frames from the keys, in this order: the hair style (all ten), facial hair, the miner's helm, the build, the delvers' height, the guild's tabard, then the look's colours (`LookPalettes`, B0's spike colours). The bake is pure, on the stack, and allocates nothing into a buffer.
  - **The body region:** `BodySlots` appends 64 slots of 24 blank cells to the world sheet. `CrawlerBodies`, one per world texture, seats a body (look, helm, tabard) in a slot, so crawlers that look alike share one, and frees it when no crawler shows it. The client bakes each new slot into the texture after the scene's update (`ClientGraphics.WriteBodies`, `SpriteAtlas.Write`). A crawler stays one quad in the world's one batch. A crawler with no look, or past 64 bodies, is drawn as today's figure.
  - **Frames:** `EntityView` carries the crawler's look and standing (`CrawlerStanding`: resident, drifter, guild member), which B3's portrait frames reuse.
- **Decisions** (the plan's D1–D10, accepted with the look):
  - state shows by pose and the marks over the head, with no new marks;
  - the helm is the hazard gear's colours, with a pale lamp;
  - the tabard is deep blue with a gold device;
  - a sleeper keeps the bunk's blanket and takes no build or height.
- **Checks:**
  - `HeadAnchorTests`;
  - `BodyKitTests`: same look, same pixels; every option the map shows changes the body, the rest change nothing; no overlay covers a mark or the tool; the helm, the tabard and the blanket; 0 bytes a bake;
  - `CrawlerBodiesTests` and `BodyMapReviewTests`;
  - the art pins of 146 bodies;
  - **live** (`LiveBodiesTests`, nothing injected, the guild player acting through commands): every crawler of the day is drawn as its own body; the first drifter (t1306) arrives with one; the first guild member (t4096) wears the tabard; no two residents of the 23 gate seeds look alike.
- **The producer's look:** the people sheet and the body maps passed ("Looks good, passed inspection", 2026-11-02).
- **Measurements:**
  - the world atlas grows from 192x178 to 768x726;
  - the default seed's day takes 15 bakes, with at most 14 bodies at once;
  - all 64 crowd looks bake to distinct bodies.
- **Findings:**
  - Epic CLIENT F12's near-ties at in-between zooms grow with the atlas: 10 pixels of 480,000 when it is packed in reverse, against 1 before. `AtlasIndependenceTests` allows 16. Every render stayed byte-identical in the pinned image.
  - A delver's shortening once removed the harvester's tool row; it now skips rows holding a tool or a mark.
  - A beard over a delver's short torso can hide all of the tabard but its device; the tests count the device as the tabard.
- **Gate:** every commit built with 0 warnings and passed `dotnet test` (at the end, core 143 and client 377). The pinned image was exact, except at the commit that switched bodies on, where the 16 render and picture-pin tests failed until the next commit re-recorded them. MonoGame and Android compile. The core is unchanged, so golden is unaffected.

### B3 (done 2026-11-03, `feat/ui-beta-b3`, merged as PR #22)
- **Delivered** (`Simpiens.Presentation/Art/People/`, the client):
  - **`PortraitKit`:** B0's spike grown into the presentation. A 48×48 Hearthlight bust from the look, on the stack, in tones; it allocates nothing into a buffer. It has:
    - seven moods;
    - the eight outfit cuts and five accessories;
    - the helm with its lamp lit, and the guild's tabard;
    - frames by standing (iron, bronze, blued steel) over the hub's stonework.
  - **`MoodRule` and `MoodTracker`:** the face from the shown state, health and needs, by priority. Each threshold has a way back past it, and a mood holds 30 ticks unless the next is asleep or hurt.
  - **`CrawlerPortraits` and the client's `PortraitAtlas`:** 48 slots, 1× and 2×, the least recently shown reused. A portrait is baked the first time it is shown.
  - **The dossier's header:** the portrait at 2×, then the name, "Human, slight build. Resident.", the badge, and "Hungry. Health 100%.". The affinities list is 52 px (three lines, scrolling), so the buttons fit.
  - **Speakers:** a dynamic scene's bubble and box show the speaker's portrait at 1×.
- **Decisions, defaults awaiting the producer's look** (the plan's D1–D10):
  - **D1, the mood rule:** asleep > hurt (downed, or health under 40; back at 50) > frustrated by a tantrum or defiance > scared (panicking) > frustrated (60; back under 50) > hungry (70; back under 60) > tired (energy 25; back over 35) > content. A mood holds 30 ticks.
    - *Deviation:* a tantrum shows as panicking on the map, so it is checked before scared.
  - **D2, faces:** a smile; heavy lids; brows up and a small open mouth; knit brows and a frown; wide eyes and an open mouth; a squeezed eye, a frown and a bandage; closed eyes.
  - **D3, outfits:** primary cloth with secondary trim.
  - **D4, accessories:** as listed in the plan's D4.
  - **D5–D6, the helm, the tabard and the frames:** as above.
  - **D7, the atlas:** 48 slots, least recently shown reused.
  - **D8, the header:** as above.
  - **D9, speakers:** dynamic scenes only; hard cutscenes' characters have no look.
  - **D10, the pins:** 169 portraits pinned by name.
- **Checks:**
  - `PortraitKitTests`: every option of every gene and every mood changes the portrait; the frames, helm and tabard show; 0 bytes a bake.
  - `MoodRuleTests`: no flicker at any threshold; the hold.
  - `DossierPortraitTests` (Q12): the selected crawler's portrait is its own look, mood and standing, read back from the atlas texture pixel for pixel, and a change of mood re-bakes.
  - `DynamicSceneTests`: the speaker's face is its own.
  - The art pins of 169 portraits.
- **Renders re-recorded in the pinned image:** the dashboard, the guild roster and the gossip scene.
- **Gate:** every commit built with 0 warnings and passed `dotnet test` (at the end, core 143 and client 403). The pinned image was exact, except at the two commits that changed the picture, which were followed by their re-records. MonoGame and Android compile. The core is unchanged.
- **The producer's look passed** (2026-11-03, with B4 and B5: "with epic ui beta completed I have confirmed that it passes inspection"), and with it D1–D10.

### B4 (done 2026-11-03, `feat/ui-beta-b4`, merged as PR #22)
- **Delivered:**
  - **Faces:** a 32×32 crop of each portrait's head in a one-pixel frame by standing (`PortraitKit.Face`). It is a third cell of the portrait atlas's slot, so it costs no extra bake. `PortraitKey.Of` is the one way to key a crawler's portrait, so every face agrees.
  - **The map inspector (Q10):** `InspectorModel` and `InspectorCard`, at the bottom left of the map while a crawler is selected. It shows:
    - the portrait at 2×;
    - the name, the badge and the mood line;
    - health and the four needs, and the action;
    - Open dossier, and Follow / Stop following.
  - **Faces in the lists:**
    - the residents in a sector;
    - the guild roster's members;
    - the dossier's affinities, now rows, two face-rows tall and scrolling. The dossier's gaps were tightened so the buttons fit.
  - **Click to find:** `DashboardModel.FindOnMap`. A click on a face closes the windows and panels and selects the crawler on the map with the camera following.
- **Decisions** (the plan's D1–D6, defaults for the producer's look): as above; the chronicle stays text.
- **Checks:**
  - a face is its portrait's head from the same bake;
  - `InspectorTests`: the card, Follow, Open dossier, and click to find from a resident's and an affinity's face;
  - renders re-recorded in the pinned image: the dashboard, the guild roster, the expedition (now with the inspector), and a new `render-iso-inspector-t300`.
- **The gate:** `FrameTimeGateTests`, Debug, on this machine, at the existing budgets (mean 10 ms, p99 33 ms):

  | View | Mean | p99 |
  | :--- | :-: | :-: |
  | The map alone | 2.31 ms | 3.01 ms |
  | The map with the inspector | 2.57 ms | 2.87 ms |
  | The dashboard with faces, 1280×720 | 5.29 ms | 8.78 ms |

- **F21:** `UiDrawProbe`, Release, three alternating rounds against B3's tip, shows the UI's draw unchanged:
  - median 3.08 ms (B3) against 3.12 ms (B4);
  - texture switches 367 → 380, sprite-batch begins 234 → 234.
  - Shared render states stay unneeded.
- **Gate:** every commit built with 0 warnings and passed `dotnet test` (at the end, core 143 and client 409). The pinned image was exact after each re-record. MonoGame and Android compile. The core is unchanged.
- **The producer's look passed** (2026-11-03), and with it D1–D6.

### B5 (done 2026-11-03, `feat/ui-beta-b5`, merged as PR #22)
- **Delivered** (Q11's items, each a commit):
  1. **Debug ids only in development builds:** `ClientOptions.ShowDebugIds` → `DashboardContext.ShowDebugIds`. The desktop exe sets it in Debug builds; tests and the pinned image run without it.
  2. **The time of day:** `OutpostClock`, a 9,000-tick day (the live scenarios' 15 minutes) from 06:00, with midnight starting the next day. The header shows "DAY 1 · 07:04" where it showed the tick; development builds keep the tick.
  3. **Key help:** F1 (`InputAction.Help`, last in the enum) shows `KeyHelpOverlay`, every binding read from `KeyBindings`.
  4. **The stall opens the merchant terminal:** the stall's counter is pickable under its own entity id.
  5. **A grouped chronicle:** consecutive events with the same words are one row, "×N" after it.
  6. **Events find their crawler** (Q11's "alerts that find their crawler"): a click on an event's row finds its first actor on the map (B4's `FindOnMap`).
  7. **Tooltips:** `Tooltips`, a tip after half a second over a registered control, on real time. Registered on the header's eight buttons and the inspector's two.
- **Deferred or struck** (for the producer):
  - **Item 8, icons inside the bounty board's open item list:** deferred. The chosen item's icon already shows beside the dropdown (graphics V4). Icons in the open list need Gum's ComboBox item templates.
  - **Item 9, state marks that don't rely on colour:** struck. Every state badge says its state as a word, and the map shows state by pose and marks (B2's D7). New glyphs would need new font glyphs.
  - **Tooltips on the header's counters and the dossier's drive bars:** not done. They take no events, and giving them events changes how clicks fall through.
- **Checks:**
  - `OutpostClockTests`, `KeyHelpTests`, `TooltipTests`;
  - `InterfacePassTests`: the stall's click in both modes, the grouped chronicle, and an event's row finding its crawler;
  - name tests updated to no ids (with the option bringing them back);
  - renders re-recorded in the pinned image: the 11 with the header or names, and the dashboard with the grouped chronicle.
- **Gate:** every commit built with 0 warnings and passed `dotnet test`, the batched re-records aside, which each commit says (at the end, core 143 and client 421). The pinned image was 421/421 exact at the end. MonoGame and Android compile. The core is unchanged.
- **The producer's look passed** (2026-11-03); items 8 and 9 stand as deferred and struck.

### UI polish, Lantern & Stone (done 2026-11-03, `feat/ui-polish`, merged as PR #22)
- **Why:** at the look at B5 the producer asked for a UX pass on the menus and the header: a proposal with at least three flavors, then the preferred one built on a branch cut from `feat/ui-beta-b5`. The proposal is the Claude Doc "Simpiens UI Polish Proposal" (2026-11-03): https://claude.ai/artifact/1j4DQU1gwKmEWPMAr6XXvk. It audits the header and the menus and compares four flavors, with mockups and sources. It recommends B, Lantern & Stone: the UI cut from the outpost's stone and lit by the portraits' lantern. No epic was named for it; it sits here by default, between B5 and B6, as more of B5's interface pass.
- **Delivered** (U0–U12, `Simpiens.Presentation` and `Simpiens.Client` only; the core, the saves and the golden hashes unchanged):
  - **The palette** (U1): `UiStyle`'s tokens, muted state badges, a lighter veil.
  - **The UI kit** (U2, `Art/UiKit`): plaques, stone buttons in their states, window frames in the standing metals, the slider's groove and glyphs, generated on the CPU into the icon sheet and pinned.
  - **Stone buttons** (U3, `StoneSkin`, which runs after Gum's own state code): one amber primary action per window, and a button lit while its window is open.
  - **The header in five clusters** (U4, `HeaderBar`): the outpost's figures, the windows, time, the view, and a menu with Save, Load (which asks first), key help and the window's size.
  - **One window chrome** (U5), **copy in the world's voice** (U6), and **frames** on the dashboard's panels, the inspector, key help and the cutscene box (U8).
  - **Motion** (U7, `Motion`): windows arrive and the gold rolls, behind `ClientOptions.UiMotion`, on in the desktop game and off in tests.
  - **The window's size** (U10–U12, `WindowSizes`, `ClientSettings`): 1920 × 1080 by default; the menu picks 1280 × 720, 1920 × 1080, 2240 × 1260 or Full screen (borderless, at the screen's own size); the desktop exe keeps the choice. Gum's canvas follows the window at 1:1, so a larger window is more room, never larger UI.
  - **Portraits that grow** (U11–U12, `PortraitAtlas.ScalesFor`): whole steps from the window's height. The dossier's and the inspector's are 2× at 720 rows, 3× at 1080 and 4× from 1260; the speakers' and who-is-here faces are 1×, then 2× from 1080. The panels around them grow by as much. The guild roster's and the feelings list's faces stay 1×.
- **The producer's look passed** (2026-11-03: "This is looking really good"); U10–U12 came from it.
- **Measurement:** `UiDrawProbe`, B4 → U8, one run right after a build, so the time is indicative only: the UI's draw 3.12 → 2.84 ms, texture switches 380 → 337, sprite-batch begins 234 → 204. The frames replaced fill-and-outline pairs.
- **Findings:**
  - Gum's canvas never followed the window before U10: a dragged window kept the UI at its first size. `EnableExpandToWindow` fixes it.
  - The menu's load question hid its second line under its buttons from U4 until U10. Its rows now stack from the top.
  - On the producer's screen (3440 × 1440 at a 1.05 Wayland scale: 1372 logical rows), a 2560 × 1440 window can't fit, and SDL reports the whole screen as usable, so the game can't tell beforehand.
- **Left for later:** §8.
- **Gate:** every commit built with 0 warnings and passed `dotnet test` (at the end, core 143 and client 438). The pinned image was 438/438 exact at the end, with renders and art pins re-recorded in their own commits. Golden 3/3. MonoGame compiles.

### B6 (closed 2026-12-15 in [Epic UI-6](epic-ui-6.md), `feat/ui-6`)
- **Folded into Epic UI-6 (`UI6-3` / `UI6-G`):** closed on `feat/ui-6` (`1d5e8508`, `e200c181`) by `LiveClientGateTests` running live on the uninjected `OutpostSession`.
- **Proves:** game opens on isometric Map view with HeaderBar fitting `1280×720`, `1920×1080`, and `2240×1260`; crawlers and newly arriving drifters render bodies and Hearthlight portraits keyed identically (`PortraitKey.Of`) from their saved `CrawlerLook` and live mood; clicking, hovering, and right-clicking entities and building signs open Inspector / context actions / Dossier; Alert Rail, P&L diagnostics, Minimap pan, and quick-save/load all work end-to-end.
- **Producer play session:** invited as part of reviewing PR from `feat/ui-6` into `main`.

