# Simpiens: Critical Product, UX & Visual Polish Review

> **Scope:** Independent, roadmap-blind evaluation of the game **as it exists today**, grounded in direct inspection of the live client (`Simpiens.Client`, `Simpiens.Presentation`, `Simpiens.Desktop`, `Simpiens.Core`) and current rendered baselines (`dotnet/Simpiens.Client.Tests/Baselines/`, `container-output/render-output/`).

---

## 1. Executive Summary: The Simulation-to-Experience Chasm

Simpiens has an unusually deep, disciplined simulation core. Beneath the hood, crawlers run GOAP planners shaped by personality, moods, and thought stacks; autonomous innkeepers run taverns with servers and tills; artisans forge standard, fine, and grief-inspired masterpieces; monsters earn nemesis names when they fell crawlers; veterans unlock techniques, callings, scars, and epithets; multi-party expeditions coordinate melee fronts, ranged backs, draughts, and rescues; and the whole thing runs deterministically with clean save/load invariants.

**The blunt problem:** almost none of that depth translates into *player experience* today. Launching Simpiens feels like opening a developer observability harness over a headless simulation rather than stepping into a living dungeon-outpost game.

The game's five biggest deficits right now are:
1. **Total silence:** Zero audio — no ambience, no UI feedback, no coins, no forge, no combat cues, no music.
2. **Hostile cold start:** No title screen, no onboarding, no explicit objective, and the game literally boots with a 3-column text ledger covering the entire world map.
3. **Buried emergence:** The simulation generates extraordinary emergent drama (nemesis beasts, grief masterpieces, crawler deaths, wage demands, breakdowns), yet there is no map-view alert rail, notification toast, or event hierarchy to surface it.
4. **Placeholder-grade graphics & broken night lighting:** Alpha-blended night haze washes out contrast instead of illuminating lanternlit rooms; `16×16` front-facing 2-frame sprites lack directional facing, animation juice, and visual distinction for bosses and key stations; hard cutscenes blow up tiny pixel sprites to giant blocks.
5. **Opaque indirect-control feedback:** The core game is steering autonomous agents via prices, bounties, wages, and gear — yet there is no financial P&L ledger and no visibility into *why* crawlers reject prices or ignore bounties.

What follows is a concrete breakdown of where player value is being left on the table, what visual and graphical upgrades will transform perceived polish fastest, and a pragmatic priority order.

---

## 2. Overlooked Player Value & Core Experience Gaps

### 2.1 Zero Audio (The Largest Single Polish Gap)
`nkast.Xna.Framework.Audio` is linked in the build graph, yet there is **not a single sound effect, ambient bed, music stem, or audio control anywhere in `Simpiens.Client` or `Simpiens.Presentation`.**

In indirect-control management sims (*RimWorld*, *Majesty*, *Dungeon Keeper*, *Dwarf Fortress*), audio carries half the sense of life and situational awareness:
- **Spatial/ambient presence:** Low subterranean wind/drip bed, hearth crackle near Outpost Square, quiet tavern murmur in the evening, distant pickaxe clinks or forge bellows.
- **Tactile economic feedback:** Coin clink on stall trades, parchment rustle on bounty posting, hammer strike on craft completion, wooden thud/stone click on Lantern & Stone buttons.
- **Off-screen situational awareness:** Horns or steel clashes when an expedition engages a lair, urgent chime when a crawler is downed/bleeding, caravan bell on arrival, soft fanfare when a crawler earns an epithet, technique, or masterpiece.

Even a modest 25–30 SFX + 2 ambient loops pass will immediately double the perceived quality of the game.

### 2.2 Cold-Start Wall, Wrong Default View & Zero Onboarding
- **No entry flow:** `SimpiensGame.Compose` (`dotnet/Simpiens.Client/SimpiensGame.cs:32-48`) drops the player immediately into `PlayScreen` on Day 1 at 06:00. There is no title screen, no Continue / New Game / Load Game menu, no seed selector, and no framing of *who the player is*.
- **Boots into a spreadsheet instead of the world:** `DashboardModel.PanelsVisible` defaults to `true` (`dotnet/Simpiens.Presentation/Dashboard/DashboardModel.cs:123`). The very first frame a player sees (`render-outpost-dashboard-t300.png`) is a wall of three dark text panels completely hiding the isometric outpost. The map should be the default landing view; the Ledger should be an opt-in analytical overlay.
- **No guided first 10 minutes or goal signposting:** Indirect-control sims are notoriously opaque to new players ("Why can't I click a guy and move him?"). Nothing in the UI introduces the core loop (1. Watch crawlers trade → 2. Post a scout bounty → 3. Adjust stall prices → 4. Build the Forge → 5. Recruit trusted crawlers into the Guild → 6. Clear lairs and break the Gatekeeper). A lightweight, dismissible **Outpost Objectives / Patron's Ledger** checklist would turn aimless confusion into immediate momentum.

### 2.3 Your Best Emergent Stories Happen Invisibly
Look at `TemplateNarrativeFormatter.cs` (`dotnet/Simpiens.Core/Narrative/TemplateNarrativeFormatter.cs`): the simulation emits genuinely compelling narrative beats:
- `CreatureNamed` / `CreatureRankRose` ("The stone beetle that downed Hugo has a name now: Hugo's Bane")
- `MasterpieceMade` (including grief masterpieces named after a fallen friend)
- `CrawlerDied`, `CrawlerRescued`, `ScarTaken`, `EpithetEarned`, `CallingEarned`
- `RaiseAsked`, `ArtisanBrokeDown`, `GuildUnpaid`, `UpkeepUnpaid`, `LeadershipChallenged`, `GroupSchism`

**How does the player learn these happened while watching the Map?** They mostly don't:
- There is **no alert rail, toast feed, or clickable event ticker** on the Map HUD (`DashboardView.cs`).
- In the Ledger (`render-outpost-dashboard-t300.png`), `"WHAT HAPPENED HERE"` is per-sector only and completely flooded by low-signal ambient chatter (8 consecutive lines of `"X shared campfire rumors with Y in Outpost Square"`), drowning out deaths, masterpieces, and wage demands.
- `SceneDirector` only hooks `SkillScenes` in live play (`ClientSession.cs:38`); major milestones rarely trigger world-space callouts or persistent alerts.
- `ILlmNarrativeEnricher` (`ILlmNarrativeEnricher.cs`) is a passthrough stub, so the chronicle relies entirely on single-variant rigid templates. Even without an LLM, adding 3–5 hand-authored phrasing variants per major event type and grouping/deduplicating routine gossip would make the chronicle feel alive instead of mechanical.

**What's needed:**
- A **RimWorld-style right-hand Alert / Event Stack** on the Map view with severity colours (Info / Milestone / Warning / Crisis). Clicking an alert pans the camera to the actor/location (or opens the relevant window, e.g., Guild Wages when someone asks for a raise).
- **Signal-tiered Chronicle** with global history and category filters (`Milestones`, `Combat`, `Economy`, `Guild`, `Social`) plus a dedicated **Hall of Legends / Outpost History** view showcasing masterpieces, epithets, fallen crawlers, and slain named beasts.

### 2.4 Opaque Economy & Indirect-Control Feedback
The Merchant window tells the player: *"What the stall asks and pays. Every crawler judges each price."* (`render-outpost-merchant-t300.png`). Yet the game hides all diagnostic feedback needed to play that mechanic well:
- **No P&L / Cashflow visibility:** Gold ticks up and down in the top-left corner, but there is no breakdown of daily income vs. expenses (Rations sold, Gear sold, Lodging fees vs. Salvage bought, Guild wages, Artisan wages, Bounties escrowed, Upkeep, Caravan trade).
- **No price-response / rejection telemetry:** If you price Rations at 25g or Iron Ore at 2g, you get no indicator that crawlers are balking ("4 refused — too pricey" or "Below fair value — low supply"). Likewise, if a Bounty sits unclaimed for hours, the board never hints why ("No crawler has gear for this hazard" or "Reward too low for risk").
- **No caravan countdown or manifest:** The caravan is the economic heartbeat (wages, restocking, timing), yet there is no visible countdown indicator ("Caravan in 2h 15m · Wages due: 45g") in the header or stall window.

### 2.5 Dead-End Progression & Missing Run Closure
- **Only one static layout exists (`Floor1Layout.cs`).** Every new game plays on the exact same room layout.
- **No payoff after breaching the Gatekeeper:** Defeating the Gatekeeper triggers a 3-line placeholder cutscene (`StoryScenes.Breach`, `StoryScenes.cs:12-22`), swaps the gate sprite to open stairs, and... nothing else happens. There is no Floor 2 descent, no victory/milestone screen, no run summary, and no reason to keep playing.
- **No bankruptcy / crisis recovery loop:** Running out of money puts the stall `"in arrears: not buying salvage"` silently inside the Merchant window and Chronicle, with no urgent HUD warning or recovery path (e.g., emergency loan, selling stock to caravan, downsizing guidance).

### 2.6 Save Management, Settings & Session Ergonomics
- **Single quick-save slot only (`SaveGameService.cs:64`):** Only `quicksave.simsave` exists. No autosaves (e.g., daily at dawn or on caravan visits), no named save slots, no timestamps/day/gold preview on saves, and no "New Game" / "Quit to Menu" UI flow.
- **Minimal settings:** Only window size and borderless fullscreen exist inside the hamburger menu (`HeaderBar.cs`). Missing: key rebinding UI (even though `KeyBindings.cs` is already data-driven), UI scale factor, edge-scroll toggle, camera pan speed, pause-on-crisis toggles, and (once added) volume sliders.

---

## 3. Visual & Graphics Improvements (Making It Feel Polished)

### 3.1 Fix the Night & Lighting Render Pipeline (Highest-ROI Visual Upgrade)
**What's wrong right now (visible in `render-iso-night-t6800.png` and `render-iso-tavern-night-t6800.png`):**
- Night looks like a **muddy blue-grey milk veil** laid over the whole screen. Because `WorldRenderer.cs:75` renders `DrawRole.Night` and `DrawRole.Light` with `BlendState.NonPremultiplied`, alpha-blending `Rgba32(16, 20, 54, 140)` over dark rock *lifts* the dark values into flat grey, destroying contrast.
- Lights (`NightLights.cs`, `WorldScene.cs:540-548`) are alpha-blended warm circles painted *on top* of that veil, which washes out the sprites underneath into pale beige fog instead of illuminating them.

**How to make night look genuinely atmospheric (cleanly in KNI & MonoGame):**
1. Render a half-resolution **2D Lightmap `RenderTarget2D`**:
   - Clear the lightmap to the time-of-day ambient colour (e.g., warm golden-peach at dusk, deep indigo `(28, 34, 68)` at midnight, soft cool blue at dawn).
   - Draw all light sources (hearths, lanterns, torches, bar lamps, glowing crystals, active forge embers, crystal landmarks) into the lightmap using `BlendState.Additive` with soft radial falloff gradients and subtle per-light radius/intensity flicker (for firelights).
2. Composite the lightmap over the world using **Multiplicative blending** (`ColorSourceBlend = Blend.DestinationColor`, `ColorDestinationBlend = Blend.Zero`). Dark areas stay rich, saturated, and crisp; lit rooms reveal their true warm pixel-art colours naturally without washing out!
3. Follow with a light **Additive bloom/ember pass** (low alpha, `5–12%`) directly around flames, crystals, and glowing seams so lights feel warm and luminous.
4. Add **emissive accents** that stay bright at night (forge coals, hearth flame cores, Gatekeeper eyes/heart, Glow Caves crystals, lantern glass).

### 3.2 Elevate Sprite Craft, Scale, and Directional Facing
**What's wrong right now:**
- **Tiny `16×16` front-locked crawlers (`BodyKit.cs:19`, `CrawlerFrames.cs:30`):** Crawlers have only 2 animation frames per state and **never turn to face their direction of movement**. Walking northwest/southeast across an isometric floor while staring flatly forward makes characters feel like board-game pawns sliding across cardboard.
- **Placeholder geometric props (`render-iso-workshop-row.png`, `render-iso-t400-zoomed-selected.png`):**
  - The **Forge** is an unadorned grey isometric cube with a flat red-orange square on top — no anvil, chimney/hood, bellows, tongs, quenched barrel, or sparks.
  - The **Bar** in the Tavern is a bare brown block with two 1px white lines.
  - The **Trade Stall** is a tiny candy-striped box with oversized 16px items hovering along its front edge at awkward scale relative to crawlers.
  - Unbuilt plots are faint dashed orange diamonds on bare dirt instead of staked timber frames, blueprints, or construction crates.
- **Underwhelming Bosses & Creatures (`render-iso-gate-t300.png`, `render-iso-warren-t300.png`):**
  - The **Gatekeeper** (the climax boss of Floor 1!) reads like a stiff, symmetrical grey Lego figure with two orange eye pixels and an orange cross on its torso. It needs mass, weathered stone asymmetry, glowing fissure runes, shoulder pauldrons, idle breathing/ember pulse, and a heavy wind-up slam silhouette.
  - **Burrow Rats & Matriarch** are flat side-view ovals that stack right on top of one another (`render-iso-warren-t300.png`); **Cave Spinners** blend into dark stone.
- **Hard Cutscenes Hurt Perception (`render-cutscene-breach.png`):**
  - Scaling a `16×16` crawler sprite up by ~10× next to a procedural brick arch makes the climactic moment of the game look rougher than regular gameplay.
  - **Better approach:** Either stage story beats **in-engine** (cinematic camera zoom onto the actual breached gate with particles, screen shake, lighting shift, and portrait dialogue box — reusing your strong portrait system!) or invest in dedicated higher-resolution (`320×180` / `640×360`) pixel-art key illustrations for major story beats.

**Concrete upgrade path for sprites:**
- Move key hero assets (or all standing characters/creatures/stations) up from `16×16` to **`24×24` or `32×32` art-pixel canvases** (still well inside the `64×64` ceiling) — or, if keeping `16×16` for crawlers for now, immediately add **left/right horizontal facing + back-facing walk sprites + 4-frame walk cycles + weapon/tool swing frames**, and hand-craft richer `32×32`–`48×48` sprites for the **Stall, Forge, Still, Bar, Kitchen, Hearth, Gate, Caravan, Matriarch, and Gatekeeper**.
- Add **soft elliptical contact shadows** scaled to each prop/creature/crawler footprint (right now several props like tables, forge, and stall lack grounded shadows, making them float).

### 3.3 Architectural Cohesion, Floor Variety & Biome Colour Grading
- **Eliminate plank floor moiré (`render-iso-t400-zoomed-selected.png`):** `BuildingSprites.IsoPlankFloor` repeats a single identical tile across every cell of the Tavern Hall and Bunkhouse, creating a jarring zebra-stripe texture. Give plank floors 4–6 subtle variants (knot variation, staggered board ends, worn paths near doors/bars) and room-edge trim, matching the quality already started in `DressingLayer`.
- **Break up "Lego brick" stone walls (`render-iso-t300.png`):** Every isometric wall tile currently draws a hard dark pixel outline around its entire diamond top and vertical edges, visually slicing continuous walls into discrete blocks. Use **bitmask auto-tiling** (merging adjacent top caps and vertical courses across connected wall neighbors) plus distinct **doorway arches, corner pillars, timber framing beams, and wall-mounted sconces**.
- **Richer Figure-Ground & Biome Contrast:** Right now, Outpost Square, Ore Quarry, Workshop Row, Road Gate, and The Sump all live in a narrow band of desaturated grey-browns, and crawlers (often wearing muted outfits) get visually lost in crowds.
  - Slightly lower value contrast on floor tiles while giving crawlers crisper dark silhouettes, subtle rim highlights, and clearer faction/role colour coding (e.g., distinct guild cloaks/tabards, warm apron for artisans, ragged travel cloak for drifters).
  - Push each zone's **colour temperature** further apart: warm sandstone/ochre hearth-lit Outpost, cool slate-blue damp Drowned Gallery, sickly olive-ochre Sump, deep indigo + cyan-bioluminescent Glow Caves, rich moss-emerald Overgrowth.
- **Upgrade Fog of War (`render-iso-t300.png`, `render-iso-fog-lifting.png`):** Replace flat pitch-black room voids and flat mid-grey fade-ins with a **textured dark parchment/mist shroud** with feathered edges over adjacent walls, so uncharted space feels mysterious and subterranean rather than missing geometry.

### 3.4 Game Feel, Motion, Combat Readability & "Juice"
Right now, watching a fight or a busy market morning feels oddly stiff and quiet visually:
- **Fix non-integer zoom shimmer:** `CameraInput.ZoomStep = 0.85f` (`CameraInput.cs:111`) scales point-sampled `16×16` sprites to arbitrary fractional pixel sizes, producing uneven texels ("mixels") and crawling edges while panning. Either use **snapped/eased integer zoom tiers** (`1×, 2×, 3×, 4×`) or render the world to a pixel-grid target with a **sharp-bilinear pixel-art upscale shader** so smooth zoom stays razor-sharp at any scale.
- **World-space micro-feedback (huge polish multiplier):**
  - **Economy:** Floating `+15g` / `-5g` coin popups at the stall, tiny item transfer arcs when goods change hands, glowing highlight when a masterpiece is completed.
  - **Combat:** Replace the full-body flat-red hurt silhouette blob (`render-iso-hurt-t11700-zoomed.png`) with a crisp **100ms white/red hit flash + directional melee slash arc + floating damage numbers + subtle knockback impulse + compact health bar** shown only when an entity is injured (`< 100% HP`).
  - **Projectiles:** Give arrows/bolts directional rotation (`atan2`), a short fading trail, and an impact spark/splat (`WorldScene.cs:671-684` currently draws an unrotated static dot).
  - **Particles:** Footstep dust puffs in dirt/rubble, ore sparks when mining, forge embers/sparks when smithing, bubbling vapour on the Still, green/gold motes on healing draughts, blood drops on bleeding/collapsed crawlers, subtle camera micro-shake on boss slams.
- **Tame Map Labels (`render-iso-t300.png`, `render-iso-t400-zoomed-selected.png`):**
  - Permanent full-opacity bold zone names sit directly on top of props (`Outpost Square` covers the well; `Workshop Row` straddles the doorway wall).
  - Fade zone titles down smoothly as the player zooms in (full strategic presence zoomed out; 20–30% subtle watermark or hidden zoomed in), add subtle dark backing pills for hazard warnings, and compute label anchors against the clear mask so text never obscures a landmark or doorway.

---

## 4. UI, UX & Interaction Polish

### 4.1 Concrete UI Defects Present Today
Direct audit of current screenshots and client code revealed multiple rough edges that immediately signal "work in progress":
1. **Raw C# enum identifiers in player-facing dropdowns:** `BountyBoardWindow.cs:69` displays `GatherResource`, `ScoutSector`, and `IronOre` verbatim (`render-outpost-bounties-t300.png`). Use human display names (`Gather Salvage`, `Scout Sector`, `Hunt Lair`, `Iron Ore`).
2. **Engine/debug jargon leaking into UI prose:**
   - `"Going to a directive's site · In the Sump"` (`PlanText.cs:74`, `render-outpost-expedition.png`) → e.g. `"Marching to The Sump"`.
   - `"Select an agent from the sector roster to view live psychological telemetry."` (`DashboardPanels.cs`, visible behind modal in `render-iso-building-window.png`) → replace with warm in-world copy (`"Select a crawler to inspect their gear, skills, and mood."`).
   - `Goal: (None)` / `Action: (Idle)` (`render-outpost-dossier-tool.png`) → `"Goal: Free time"` / `"Action: Taking a breather"`.
   - `"[Just now] Kofi took up work in Outpost Square, at 0g a visit."` (`render-outpost-dossier-tool.png`) → self-employed innkeepers shouldn't log `0g a visit` wage contracts.
3. **Dehumanizing `"it" / "its"` pronouns for characters:** Across tooltips, dossiers, technique descriptions, and chronicles (`"Its dossier"`, `"its lessons teach 75% of an act"`, `"What weighs on it"`, `"back on its feet"`), referring to named people as `"it"` creates jarring emotional distance in a game designed to make you care about individuals. Use `"they/their"` (or gendered pronouns aligned with the character's look).
4. **Layout clipping & text collisions:**
   - **Dynamic speech bubble clipping:** In `render-iso-scene-gossip.png`, `"Only that nobody's come back from it yet."` clips straight into the bottom border (`DynamicSceneView.BaseBubbleHeight = 74f` is too short for multi-line wrapped text). Bubbles should auto-size height to measured text bounds.
   - **Guild roster column collision:** In `render-outpost-guild-eight.png`, `"Claiming a scout bou..."` cuts off mid-word right against `"Health 100%"`. Give activity text proper ellipsis truncation with padding or move it to a dedicated sub-line.
   - **Cramped Dossier Feelings box:** In `render-outpost-dashboard-t300.png`, the `FEELINGS` container only fits ~1.3 rows at the bottom of the panel with an awkward micro-scrollbar. Consider making `Relationships` a dedicated 4th tab alongside `Crawler | Mind | Today`, or allowing the dossier body to scroll cleanly.
5. **Cluttered Workshop tab bar (`render-iso-station-window-at-work.png`):** Clicking `Workshop` dumps 9 flat buttons across 2 rows: `Forge | Still | Drill yard | Bar | Kitchen | Brew barrel | Dummy 1 | Dummy 2 | Dummy 3` — mixing player craft stations, NPC tavern stations, and 3 identical training dummies. Group stations by **Building / Purpose** (e.g., `Workshops`, `Guildhall & Drill Yard`, `Tavern (NPC)`), and collapse identical training dummies into one Yard summary or building sub-panel.

### 4.2 Map Discoverability, Controls & Ergonomics
- **Zero map hover feedback:** Hovering over a crawler, creature, stall, station, or building sign provides **no highlight outline, no cursor change, and no hover tooltip**. Players have no visual clue that clicking a tiny wooden sign opens the `BuildingWindow` (`WorldView.cs:191-195`) — and `Buildings` isn't even listed as a button in the top `HeaderBar`!
  - **Fix:** Add subtle hover highlights + world hover tooltips (`"Forge — Nasir (Making Pickaxe 78%)"`, `"Tavern Hall — Click to inspect decor & staff"`, `"Stone Beetle — Lair: Deep Seam"`), change cursor to pointer over interactables, and add a `Buildings` button to the header bar (or unify `Workshop` + `Buildings` into an `Outpost` / `Places` window).
- **Control ergonomics:**
  - **Spacebar should pause/resume** when no cutscene is active (every PC management/strategy player hits Spacebar instinctively; currently only `P` pauses, `KeyBindings.cs:47-50`).
  - Add single-key window shortcuts (`M` Stall, `B` Bounties, `G` Guild, `W` Workshop, `L` Ledger, `F` Follow selected) and show them in button tooltips.
  - Add a compact **corner Minimap** (or quick-jump sector pills) showing explored rooms, active fights, party locations, and caravan position.
  - Add **expedition readiness comparisons**: when setting up a Clear or Gather expedition (`ExpeditionModel.cs`), display the target's hazard type / enemy count / estimated threat right next to the party's current gear coverage (e.g., `"Foul Air — 2/4 wearing respirators"` or `"Matriarch's Brood — 4/4 armed, 2 bows"`), instead of making the player memorize every member's kit.
  - Add **right-click contextual shortcuts** on the map (e.g., right-clicking an uncharted sector offers `"Post Scout Bounty"`, right-clicking a lair offers `"Post Hunt Bounty"` or `"Send Party to Clear"`, right-clicking a crawler offers `"Follow / Open Dossier / Recruit"`). That bridges indirect control and modern strategy-game ergonomics seamlessly without breaking the indirect-control philosophy!

---

## 5. Prioritized Action Plan (Maximum Player Value per Week)

| Priority | Initiative | Player Impact | Scope / Effort |
| :--- | :--- | :--- | :--- |
| **P0 — Immediate Wins** | **UI & First-Impression Hygiene:** Default to Map view (`PanelsVisible = false`); bind Spacebar to pause + window hotkeys; fix raw enum labels (`GatherResource`, `IronOre`), dev jargon (`directive's site`, `psychological telemetry`, `(None)`), `"it"` pronouns, speech-bubble height auto-fit, Guild row clipping, and Workshop tab grouping; expose `Buildings` in Header. | **Very High** — removes immediate "dev prototype" tells. | Small (2–4 days) |
| **P0 — Immediate Wins** | **Map Hover Affordances & Alert Rail:** Add hover highlight + hover tooltips over world interactables; add a clickable Map-view Alert/Event rail (Crisis / Warning / Milestone) so deaths, raises, masterpieces, and named creatures actually reach the player. | **Very High** — unlocks the simulation's hidden storytelling and discoverability. | Small–Medium (3–5 days) |
| **P1 — Transformative Polish** | **2D Multiplicative + Additive Lighting Pass:** Replace alpha-blended grey night veil with a 2D lightmap render target, flickering warm firelight cones, and subtle emissive accents (hearths, lanterns, forge, crystals, Gatekeeper). | **Massive** — single largest visual leap; transforms atmosphere overnight. | Small–Medium (3–5 days) |
| **P1 — Transformative Polish** | **Core Audio Engine & Soundscape:** Add ambient dungeon/outpost beds + 25–30 tactile SFX (UI stone clicks, coins, forge hammer, mining, combat hits/bows, caravan bell, crisis/milestone stings) + volume sliders. | **Massive** — turns a silent simulation into a living world. | Medium (1–2 weeks) |
| **P1 — Transformative Polish** | **Combat & World Juice + Zoom/Label Polish:** Floating gold/damage popups, crisp hit-flash + injured health pips (replacing red blob silhouette), slash arcs, projectile rotation/trails, footstep/mining/forge particles, crisp pixel-art zoom scaling, and zoom-responsive map labels. | **High** — makes watching the outpost actively fun and readable. | Medium (1–2 weeks) |
| **P2 — Core Product Gaps** | **Title Screen, Onboarding & Save Slots:** Main menu (Continue / New Game / Load / Settings), autosaves + multi-slot saves with previews, and a lightweight Patron's First-Day Objectives guide. | **High** — essential for anyone outside the dev team to play and stick with the game. | Medium (1–2 weeks) |
| **P2 — Core Product Gaps** | **Economy Transparency & Indirect-Control Diagnostics:** Daily P&L ledger, caravan countdown + wage forecast, stall price-rejection hints, unclaimed bounty diagnostics, and expedition readiness summary. | **High** — turns indirect economic steering from guesswork into a legible strategy game. | Medium (1–2 weeks) |
| **P2 — Core Product Gaps** | **Visual Craft Pass (Hero Art, Directional Sprites & Walls):** Directional facing + 4-frame walk/work cycles for crawlers; richer `32×32`+ hero sprites for Stall, Forge, Bar, Kitchen, Matriarch, and Gatekeeper; plank floor variants; connected auto-tiled stone/timber walls; textured fog shroud; replace giant-pixel hard cutscenes with in-engine or bespoke illustrated scenes. | **Very High** — brings art quality up to commercial indie bar. | Large (2–4+ weeks) |
| **P3 — Replayability & Closure** | **Endgame & Descent Loop + Outpost Legend Book:** Real Floor 2+ descent progression (or procedural floor generation + campaign victory summary) and a dedicated Chronicle/Hall of Legends celebrating heroes, masterpieces, and nemeses. | **High (Retention)** — completes the game's core promise after breaking the Gatekeeper. | Large (3–6+ weeks) |

---

## 6. Bottom Line

Simpiens does **not** have a depth problem — it already has more mechanical and systemic soul than most shipped indie colony/management sims. What it has right now is a **visibility, atmosphere, and presentation bottleneck**.

If you pause adding new simulation subsystems for one focused cycle and pour effort into **sound, real multiplicative night lighting, map-view alerts/discoverability, combat/economy visual feedback, UI polish, and a proper first-10-minutes experience**, the exact same simulation running today will immediately feel like a cohesive, atmospheric, deeply compelling commercial game.
