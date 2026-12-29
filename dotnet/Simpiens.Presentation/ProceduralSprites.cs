using System;
using System.Collections.Generic;
using Simpiens.Entities;
using Simpiens.Simulation.Economy;

namespace Simpiens.Presentation
{
    /// <summary>
    /// The game's generated 16x16 pixel art (Epic CLIENT M0): every crawler state, the props and the map tiles, built
    /// once from the ASCII patterns and palettes below. A port of Unity's <c>AgentSpriteLibrary</c>, pixel for pixel,
    /// with pixels as plain data (<see cref="PixelSprite"/>) instead of Unity sprites.
    /// </summary>
    public static class ProceduralSprites
    {
        private static readonly List<PixelSprite> _all = new List<PixelSprite>(48);
        private static readonly PixelSprite[,] _agentSprites = new PixelSprite[13, 2];
        private static readonly IReadOnlyList<string>[,] _agentPatterns = new IReadOnlyList<string>[13, 2];
        private static readonly Dictionary<char, Rgba32> _crawlerKeys, _sleepKeys; // a standing crawler's palette (its fixed letters are every state's), and the sleeper's
        private static readonly PixelSprite _resourceSprite;
        private static readonly PixelSprite _oreVeinSprite;
        private static readonly PixelSprite _herbPatchSprite;
        private static readonly PixelSprite _glowstoneSprite;
        private static readonly PixelSprite _stallSprite;
        private static readonly PixelSprite _forgeSprite, _stillSprite, _stationPlotSprite, _cairnSprite, _drillYardSprite, _barSprite;

        /// <summary>A body's cairn (Epic 10 Part 3, K5.8b).</summary>
        public static PixelSprite CairnSprite => _cairnSprite;

        /// <summary>The crawlers' hair: one colour no other palette letter uses, so a helmet recolours it (graphics V5).</summary>
        public static readonly Rgba32 Hair = new Rgba32(90, 55, 35, 255);

        /// <summary>The trade stall from above (graphics V5): a striped awning over a counter, two cells by one.</summary>
        public static PixelSprite StallSprite => _stallSprite;

        /// <summary>The workshop row's stations (Epic 10 Part 2, W1.6a): the forge and the still built, and a station's empty plot.</summary>
        public static PixelSprite ForgeSprite => _forgeSprite;
        public static PixelSprite StillSprite => _stillSprite;
        public static PixelSprite StationPlotSprite => _stationPlotSprite;

        /// <summary>The guildhall's drill yard (Epic 11, S3.4).</summary>
        public static PixelSprite DrillYardSprite => _drillYardSprite;
        public static PixelSprite BarSprite => _barSprite;
        private static readonly PixelSprite _wallSprite;
        private static readonly PixelSprite[] _campfireSprites = new PixelSprite[2];

        /// <summary>Every generated sprite, in creation order: the start of the world sheet (<see cref="Art.SpriteSheets.World"/>), in this order.</summary>
        public static IReadOnlyList<PixelSprite> All => _all;

        public static PixelSprite ResourceSprite => _resourceSprite;
        public static PixelSprite OreVeinSprite => _oreVeinSprite;
        public static PixelSprite HerbPatchSprite => _herbPatchSprite;
        public static PixelSprite WallSprite => _wallSprite;
        public static PixelSprite GetCampfireSprite(int frame) => _campfireSprites[frame & 1];
        private static readonly PixelSprite _bunkSprite;
        public static PixelSprite BunkSprite => _bunkSprite;
        private static readonly PixelSprite _floorSprite;
        private static readonly PixelSprite _rockSprite;
        /// <summary>Light grey flagstone, tinted per sector by the map view's floor tiles.</summary>
        public static PixelSprite FloorSprite => _floorSprite;
        /// <summary>Solid rock outside the floor.</summary>
        public static PixelSprite RockSprite => _rockSprite;
        private static readonly PixelSprite _selectionRing;
        /// <summary>A thin gold circle under the selected crawler (Unity's <c>CameraController</c> ring), one unit across.</summary>
        public static PixelSprite SelectionRing => _selectionRing;

        static ProceduralSprites()
        {
            // Base colors
            var clear = Rgba32.Clear;
            var outline = new Rgba32(20, 24, 33, 255);
            var skin = new Rgba32(245, 205, 175, 255);
            var white = new Rgba32(255, 255, 255, 255);
            var black = new Rgba32(20, 24, 33, 255);
            var hair = Hair;
            var tool = new Rgba32(148, 163, 184, 255);
            var exclamation = new Rgba32(254, 240, 138, 255);
            var question = new Rgba32(192, 132, 252, 255);

            // 1. Idle Sprites (Cyan Outfit)
            var idlePalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(56, 189, 248, 255),
                shadow: new Rgba32(14, 116, 144, 255),
                tool: tool, ex: exclamation, q: question);

            _crawlerKeys = idlePalette;
            Agent(AgentVisualState.Idle, 0, PatternIdle0, idlePalette, "Agent_Idle_0");
            Agent(AgentVisualState.Idle, 1, PatternIdle1, idlePalette, "Agent_Idle_1");

            // 2. Walking Sprites (Emerald Outfit)
            var walkPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(34, 197, 94, 255),
                shadow: new Rgba32(21, 128, 61, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Walking, 0, PatternWalk0, walkPalette, "Agent_Walk_0");
            Agent(AgentVisualState.Walking, 1, PatternWalk1, walkPalette, "Agent_Walk_1");

            // 3. Harvesting Sprites (Amber Outfit + Tool)
            var harvestPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(245, 158, 11, 255),
                shadow: new Rgba32(180, 83, 9, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Harvesting, 0, PatternHarvest0, harvestPalette, "Agent_Harvest_0");
            Agent(AgentVisualState.Harvesting, 1, PatternHarvest1, harvestPalette, "Agent_Harvest_1");

            // 4. Gossiping Sprites (Magenta Outfit + Speech Bubble)
            var gossipPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(192, 38, 211, 255),
                shadow: new Rgba32(134, 25, 143, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Gossiping, 0, PatternGossip0, gossipPalette, "Agent_Gossip_0");
            Agent(AgentVisualState.Gossiping, 1, PatternGossip1, gossipPalette, "Agent_Gossip_1");

            // 5. Panicking Sprites (Crimson Outfit + Exclamation)
            var panicPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(239, 68, 68, 255),
                shadow: new Rgba32(153, 27, 27, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Panicking, 0, PatternPanic0, panicPalette, "Agent_Panic_0");
            Agent(AgentVisualState.Panicking, 1, PatternPanic1, panicPalette, "Agent_Panic_1");

            // 6. Thinking Sprites (Indigo Outfit + Thought Cloud)
            var thinkPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(99, 102, 241, 255),
                shadow: new Rgba32(67, 56, 202, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Thinking, 0, PatternThink0, thinkPalette, "Agent_Think_0");
            Agent(AgentVisualState.Thinking, 1, PatternThink1, thinkPalette, "Agent_Think_1");

            // 7. Resting Sprites (Soft Blue / Nightcap Outfit + Zzz)
            var restPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(59, 130, 246, 255),
                shadow: new Rgba32(29, 78, 216, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Resting, 0, PatternRest0, restPalette, "Agent_Rest_0");
            Agent(AgentVisualState.Resting, 1, PatternRest1, restPalette, "Agent_Rest_1");

            // 8. Yielding Sprites (Warm Amber / Submissive Cower)
            var yieldPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(251, 191, 36, 255),
                shadow: new Rgba32(217, 119, 6, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Yielding, 0, PatternYield0, yieldPalette, "Agent_Yield_0");
            Agent(AgentVisualState.Yielding, 1, PatternYield1, yieldPalette, "Agent_Yield_1");

            // 9. Sharing Sprites (Compassionate Emerald/Mint Outfit + Extended Hands)
            var sharePalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(52, 211, 153, 255),
                shadow: new Rgba32(16, 185, 129, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Sharing, 0, PatternShare0, sharePalette, "Agent_Share_0");
            Agent(AgentVisualState.Sharing, 1, PatternShare1, sharePalette, "Agent_Share_1");

            // 10. Rallying Sprites (Gold / Amber livery + raised banner)
            var rallyPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(234, 179, 8, 255),
                shadow: new Rgba32(161, 98, 7, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Rallying, 0, PatternRally0, rallyPalette, "Agent_Rally_0");
            Agent(AgentVisualState.Rallying, 1, PatternRally1, rallyPalette, "Agent_Rally_1");

            // 11. Defiant Sprites (Crimson / Dark Red Outfit + crossed arms)
            var defiantPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(185, 28, 28, 255),
                shadow: new Rgba32(127, 29, 29, 255),
                tool: tool, ex: exclamation, q: question);

            Agent(AgentVisualState.Defiant, 0, PatternDefiant0, defiantPalette, "Agent_Defiant_0");
            Agent(AgentVisualState.Defiant, 1, PatternDefiant1, defiantPalette, "Agent_Defiant_1");

            // 11b. Sleeping Sprites (head on the bunk's pillow, under a blanket in the bunk's colours). Drawn over the
            // bunk sprite (agent scale 0.7, bunk 0.9): the blanket covers the bunk's blanket and leaves its frame showing.
            var sleepPalette = CreatePalette(clear, outline, skin, white, black, hair,
                primary: new Rgba32(79, 110, 196, 255),
                shadow: new Rgba32(55, 79, 150, 255),
                tool: tool, ex: exclamation, q: question);

            _sleepKeys = sleepPalette;
            Agent(AgentVisualState.Sleeping, 0, PatternSleep0, sleepPalette, "Agent_Sleep_0");
            Agent(AgentVisualState.Sleeping, 1, PatternSleep1, sleepPalette, "Agent_Sleep_1");

            // 12. Resource Nodes (ART-1): four distinct Hearthlight silhouettes with grounded contact shadows (retiring cloned berry-bush blobs)
            var contact = new Rgba32(14, 12, 22, 88);
            var bushPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '~', contact },
                { '#', new Rgba32(28, 38, 24, 255) },
                { 'L', new Rgba32(94, 138, 64, 255) },   // sunlit upper foliage
                { 'G', new Rgba32(58, 98, 46, 255) },    // mid foliage
                { 'g', new Rgba32(38, 66, 34, 255) },    // shaded underside
                { 'W', new Rgba32(92, 62, 38, 255) },    // woody stem
                { 'R', new Rgba32(188, 52, 46, 255) },   // crimson berry
                { 'r', new Rgba32(226, 92, 74, 255) },   // berry glint
            };
            _resourceSprite = CreateSprite(PatternBerryBush, bushPalette, "Resource_BerryBush");

            var orePalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '~', contact },
                { '#', new Rgba32(30, 30, 38, 255) },
                { 'H', new Rgba32(128, 126, 134, 255) }, // lit rock facet
                { 'S', new Rgba32(88, 88, 98, 255) },    // mid stone
                { 's', new Rgba32(56, 56, 66, 255) },    // shaded rock
                { 'O', new Rgba32(196, 102, 44, 255) },  // iron/copper ore vein
                { 'o', new Rgba32(232, 152, 78, 255) },  // metallic glint
            };
            _oreVeinSprite = CreateSprite(PatternOreVein, orePalette, "Resource_OreVein");

            var herbPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '~', contact },
                { '#', new Rgba32(24, 42, 36, 255) },
                { 'L', new Rgba32(106, 168, 128, 255) }, // lit sage frond
                { 'G', new Rgba32(62, 122, 92, 255) },   // mid herb leaf
                { 'g', new Rgba32(38, 78, 62, 255) },    // deep leaf shade
                { 'P', new Rgba32(196, 162, 224, 255) }, // lavender blossom
                { 'p', new Rgba32(234, 218, 242, 255) }, // petal tip
            };
            _herbPatchSprite = CreateSprite(PatternHerbPatch, herbPalette, "Resource_HerbPatch");

            // 11. Stone Wall (impassable map wall)
            var wallPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '#', new Rgba32(30, 41, 59, 255) },   // Slate 800 mortar/border
                { 'S', new Rgba32(148, 163, 184, 255) }, // Slate 400 stone bevel
                { 'B', new Rgba32(71, 85, 105, 255) }   // Slate 600 stone brick body
            };
            _wallSprite = CreateSprite(PatternStoneWall, wallPalette, "Obstacle_StoneWall");

            // 12. Campfire (ART-1: perspective 2:1 stone hearth ring, crossed logs, ember bed, upright flames, contact shadow)
            var campfirePalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '~', contact },
                { '#', new Rgba32(36, 30, 34, 255) },    // warm dark stone outline
                { 'L', new Rgba32(148, 140, 132, 255) }, // lit ring stone
                { 'S', new Rgba32(104, 98, 94, 255) },   // mid ring stone
                { 's', new Rgba32(68, 64, 68, 255) },    // shaded ring stone
                { 'W', new Rgba32(118, 68, 34, 255) },   // charred wood logs
                { 'w', new Rgba32(68, 36, 18, 255) },    // dark wood bark
                { 'e', new Rgba32(156, 38, 26, 255) },   // deep embers
                { 'F', new Rgba32(226, 76, 32, 255) },   // flame outer red-orange
                { 'O', new Rgba32(246, 134, 34, 255) },  // flame mid orange
                { 'Y', new Rgba32(254, 218, 96, 255) },  // bright gold core
                { 'H', new Rgba32(255, 246, 204, 255) }, // white-hot heart
            };
            _campfireSprites[0] = CreateSprite(PatternCampfire0, campfirePalette, "Anchor_Campfire_0");
            _campfireSprites[1] = CreateSprite(PatternCampfire1, campfirePalette, "Anchor_Campfire_1");

            // 13. Bunk (rest anchor: wooden frame, pillow, blanket)
            var bunkPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { 'W', new Rgba32(120, 72, 32, 255) },   // Wooden frame
                { 'w', new Rgba32(78, 45, 18, 255) },    // Frame shadow
                { 'P', new Rgba32(241, 245, 249, 255) }, // Pillow
                { 'B', new Rgba32(79, 110, 196, 255) },  // Blanket
                { 'b', new Rgba32(55, 79, 150, 255) }    // Blanket fold
            };
            _bunkSprite = CreateSprite(PatternBunk, bunkPalette, "Anchor_Bunk");

            // 14. Map tiles (Epic MAP Phase 4): a neutral floor the map view tints per sector, and rough rock
            var floorPalette = new Dictionary<char, Rgba32>
            {
                { 'F', new Rgba32(232, 232, 232, 255) }, // Flagstone
                { 'f', new Rgba32(212, 212, 212, 255) }, // Speckle
                { 'g', new Rgba32(190, 190, 190, 255) }  // Joint
            };
            _floorSprite = CreateSprite(PatternFloor, floorPalette, "Map_Floor");
            var rockPalette = new Dictionary<char, Rgba32>
            {
                { 'R', new Rgba32(58, 56, 64, 255) },
                { 'r', new Rgba32(46, 44, 52, 255) },
                { 'k', new Rgba32(74, 72, 82, 255) }
            };
            _rockSprite = CreateSprite(PatternRock, rockPalette, "Map_Rock");

            // 15. Selection ring (Epic CLIENT M1.5): generated, not a pattern, as Unity's CameraController made it
            _selectionRing = CreateRing();

            // 15. Glowstone (ART-1): faceted amber crystal cluster emerging from dark cavern stone, made last so earlier indices hold
            var glowPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '~', contact },
                { '#', new Rgba32(34, 26, 42, 255) },    // dark outline
                { 'D', new Rgba32(58, 52, 66, 255) },    // basalt base
                { 'd', new Rgba32(82, 76, 92, 255) },    // basalt rim
                { 'C', new Rgba32(232, 168, 48, 255) },  // amber crystal mid
                { 'c', new Rgba32(178, 112, 32, 255) },  // amber crystal shade
                { 'K', new Rgba32(254, 226, 128, 255) }, // crystal highlight
                { 'W', new Rgba32(255, 248, 210, 255) }, // bright crystal glint
            };
            _glowstoneSprite = CreateSprite(PatternGlowstone, glowPalette, "Resource_Glowstone");

            // 16. The trade stall (graphics V5): made last so every earlier sprite keeps its place
            var stallPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '#', new Rgba32(20, 24, 33, 255) },   // Outline
                { 'R', new Rgba32(220, 38, 38, 255) },  // Awning red
                { 'r', new Rgba32(153, 27, 27, 255) },  // Awning red, shaded
                { 'c', new Rgba32(254, 243, 199, 255) }, // Awning cream
                { 'C', new Rgba32(214, 196, 150, 255) }, // Awning cream, shaded
                { 'L', new Rgba32(180, 120, 66, 255) },  // Counter top
                { 'l', new Rgba32(150, 96, 50, 255) },   // Counter top's ends
                { 'W', new Rgba32(120, 72, 32, 255) },   // Counter front
                { 'w', new Rgba32(78, 45, 18, 255) }     // Planks and legs
            };
            _stallSprite = CreateSprite(PatternStall, stallPalette, "Prop_Stall");

            // 17. The stations (Epic 10 Part 2, W1.6a), after the stall: a stone hearth of coals with its anvil, a copper still
            // over its fire, and the roped plot where one may be built
            var stationPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '#', new Rgba32(20, 24, 33, 255) },    // Outline
                { 'S', new Rgba32(71, 85, 105, 255) },   // Hearth stone
                { 's', new Rgba32(96, 110, 131, 255) },  // Hearth stone, lit
                { 'O', new Rgba32(234, 88, 12, 255) },   // Coals
                { 'o', new Rgba32(153, 27, 27, 255) },   // Coals, dark
                { 'Y', new Rgba32(250, 204, 21, 255) },  // Coals, white hot
                { 'a', new Rgba32(55, 65, 81, 255) },    // Anvil
                { 'c', new Rgba32(217, 119, 6, 255) },   // Copper, lit
                { 'C', new Rgba32(180, 83, 9, 255) },    // Copper
                { 'p', new Rgba32(148, 163, 184, 255) }, // Pipe
                { 'g', new Rgba32(103, 232, 249, 255) }, // The draught's jar
                { 'w', new Rgba32(78, 45, 18, 255) },    // Wood
                { 'T', new Rgba32(120, 72, 32, 255) },   // Stakes
                { 'r', new Rgba32(161, 98, 7, 255) },    // Rope
                { 'h', new Rgba32(214, 186, 112, 255) }, // Straw (the drill yard's post, Epic 11, S3.4)
                { 'H', new Rgba32(168, 138, 70, 255) }   // Straw, shaded
            };
            _forgeSprite = CreateSprite(PatternForge, stationPalette, "Prop_Forge");
            _stillSprite = CreateSprite(PatternStill, stationPalette, "Prop_Still");
            _stationPlotSprite = CreateSprite(PatternStationPlot, stationPalette, "Prop_StationPlot");
            _drillYardSprite = CreateSprite(PatternDrillYard, stationPalette, "Prop_DrillYard"); // Epic 11, S3.4
            _barSprite = CreateSprite(PatternBar, stationPalette, "Prop_Bar"); // the tavern's counter (Epic LIFE-1 plan 2, T.3), the bar since Epic PLACES plan 2's V.1

            // A body's cairn (Epic 10 Part 3, K5.8b): stones heaped where a crawler fell
            var cairnPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '#', new Rgba32(20, 24, 33, 255) },    // Outline
                { 'S', new Rgba32(87, 83, 78, 255) },    // Stone
                { 's', new Rgba32(130, 124, 116, 255) }, // Stone, lit
            };
            _cairnSprite = CreateSprite(PatternCairn, cairnPalette, "Prop_Cairn");

            // Floor 2 resource nodes (Epic 12, D2.5): added at the end so earlier sprite indices never move
            var darkstonePalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '#', new Rgba32(20, 20, 30, 255) },
                { 'S', new Rgba32(58, 60, 82, 255) },
                { 's', new Rgba32(94, 96, 128, 255) },
                { 'G', new Rgba32(158, 134, 234, 255) },
                { 'g', new Rgba32(114, 92, 186, 255) },
                { 'w', new Rgba32(40, 42, 58, 255) },
            };
            CreateSprite(PatternOreVein, darkstonePalette, "Resource_DarkstoneVein");
            var paleMossPalette = new Dictionary<char, Rgba32>
            {
                { '.', Rgba32.Clear },
                { '#', new Rgba32(26, 36, 44, 255) },
                { 'G', new Rgba32(156, 218, 212, 255) },
                { 'g', new Rgba32(98, 168, 164, 255) },
                { 'F', new Rgba32(226, 240, 248, 255) },
                { 'f', new Rgba32(174, 204, 224, 255) },
                { 'b', new Rgba32(72, 118, 124, 255) },
            };
            CreateSprite(PatternHerbPatch, paleMossPalette, "Resource_PaleMoss");

            // The seated frames (Epic LIFE-1 plan 3, V.3), last, so every earlier sprite keeps its place in the sheet: sitting at a
            // seat, knees forward; the idle outfit's colours
            Agent(AgentVisualState.Seated, 0, PatternSeat0, idlePalette, "Agent_Seat_0");
            Agent(AgentVisualState.Seated, 1, PatternSeat1, idlePalette, "Agent_Seat_1");
        }

        private static PixelSprite CreateRing()
        {
            const int size = 16;
            var gold = new Rgba32(250, 204, 21, 255);
            var pixels = new Rgba32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    pixels[y * size + x] = d >= 6.2f && d <= 7.6f ? gold : Rgba32.Clear;
                }
            }
            var sprite = new PixelSprite("Selection_Ring", size, size, pixels);
            _all.Add(sprite);
            return sprite;
        }

        /// <summary>
        /// A crawler frame's pattern in its key letters, rows from the top (Epic UI-Beta B2): '#' outline, 'K' skin,
        /// 'H' hair, 'B' eyes, 'W' white, 'C' shirt, 'S' trousers (asleep, the blanket's two colours), 'T' tool, and the
        /// marks '!', '?' and 'Z'. The body kit reads these keys, never the sprite's colours.
        /// </summary>
        public static IReadOnlyList<string> CrawlerKeys(AgentVisualState state, int frame)
        {
            int stateIdx = (int)state;
            if (stateIdx < 0 || stateIdx >= _agentPatterns.GetLength(0)) stateIdx = 0;
            return _agentPatterns[stateIdx, frame & 1];
        }

        /// <summary>
        /// The colour today's frames give <paramref name="key"/> (Epic UI-Beta B2): for the letters no look recolours
        /// (outline, eyes, white, tool, the marks), and asleep, for the blanket's 'C' and 'S'. Clear for an unknown key.
        /// </summary>
        public static Rgba32 CrawlerKeyColour(char key, bool asleep = false)
            => (asleep ? _sleepKeys : _crawlerKeys).TryGetValue(key, out var colour) ? colour : Rgba32.Clear;

        public static PixelSprite GetAgentSprite(AgentVisualState state, int frame)
        {
            int stateIdx = (int)state;
            if (stateIdx < 0 || stateIdx >= _agentSprites.GetLength(0)) stateIdx = 0;
            return _agentSprites[stateIdx, frame & 1];
        }

        private static Dictionary<char, Rgba32> CreatePalette(
            Rgba32 clear, Rgba32 outline, Rgba32 skin, Rgba32 white, Rgba32 black, Rgba32 hair,
            Rgba32 primary, Rgba32 shadow, Rgba32 tool, Rgba32 ex, Rgba32 q)
        {
            return new Dictionary<char, Rgba32>
            {
                { '.', clear },
                { '#', outline },
                { 'K', skin },
                { 'W', white },
                { 'B', black },
                { 'H', hair },
                { 'C', primary },
                { 'S', shadow },
                { 'T', tool },
                { '!', ex },
                { '?', q },
                { 'Z', new Rgba32(147, 197, 253, 255) }
            };
        }

        // A crawler frame: its sprite, and its pattern kept in key letters for the body kit (Epic UI-Beta B2)
        private static void Agent(AgentVisualState state, int frame, string[] pattern, Dictionary<char, Rgba32> palette, string name)
        {
            _agentPatterns[(int)state, frame] = System.Array.AsReadOnly(pattern);
            _agentSprites[(int)state, frame] = CreateSprite(pattern, palette, name);
        }

        private static PixelSprite CreateSprite(string[] lines, Dictionary<char, Rgba32> palette, string name)
        {
            int height = lines.Length, width = lines[0].Length; // 16x16, but for the stall
            // Rows from the top, as XNA textures store them (lines[0] is the sprite's top row); unknown characters are clear
            var pixels = new Rgba32[width * height];
            for (int y = 0; y < height; y++)
            {
                string line = lines[y];
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = palette.TryGetValue(line[x], out var color) ? color : Rgba32.Clear;
                }
            }
            var sprite = new PixelSprite(name, width, height, pixels);
            _all.Add(sprite);
            return sprite;
        }

        #region ASCII Pattern Definitions (16x16)

        private static readonly string[] PatternForge =
        {
            "................",
            ".##########.....",
            "#SsSsSsSsSs#....",
            "#sOoYoOoYoS#....",
            "#SoYOoYoOos#....",
            "#sOoOYoOoOS#....",
            "#SsSsSsSsSs#....",
            "#ssssssssss#####",
            "#SSSSSSSSSS#aaa#",
            "#SSSSSSSSSS##a##",
            "#SSSSSSSSSS#.a..",
            "############aaa.",
            "................",
            "................",
            "................",
            "................",
        };

        private static readonly string[] PatternStill =
        {
            "................",
            ".....####.......",
            "....#cccc#.##...",
            "...#cCCCCc#pp#..",
            "..#cCCCCCCc#.p#.",
            "..#cCCCCCCc#.p#.",
            "..#cCCCCCCc#pp#.",
            "..#ccCCCCcc#p#..",
            "...#cccccc#.p#..",
            "....######..p#..",
            "....#w..w#.###..",
            "....#wOOw#.#g#..",
            "....######.###..",
            "................",
            "................",
            "................",
        };

        // The drill yard (Epic 11, S3.4): a straw post with its arms bound with rope, on a stone foot; a weapon stand at its side
        private static readonly string[] PatternDrillYard =
        {
            "................",
            "......####......",
            ".....#hhhH#.....",
            ".....#hrrH#.....",
            "..####hhhH####..",
            ".#wwwwwwwwwwwww#",
            "..####hhhH####..",
            ".....#hhhH#.....",
            ".....#hrrH#.....",
            ".....#hhhH#.....",
            "......#ww#...#p#",
            "......#ww#...#p#",
            "......#ww#..#wTw",
            "....##wwww##.#w#",
            "....#SSssSS#.###",
            "....########....",
        };

        // The bar (Epic LIFE-1 plan 2, T.3's tavern counter; Epic PLACES plan 2, V.1): its counter, two tankards foaming on it; the barrel
        // behind it is a station of its own now (HallSprites.BrewBarrel)
        private static readonly string[] PatternBar =
        {
            "................",
            "................",
            "................",
            "....#hh#..#hh#..",
            "....#pp#..#pp#..",
            "....####..####..",
            "################",
            "#TTTTTTTTTTTTTT#",
            "#TTThhTTTTThhTT#",
            "#TTTppTTTTTppTT#",
            "################",
            "#wwwwwwwwwwwwww#",
            "#wwTwwwwwwwwTww#",
            "#wwwwwwwwwwwwww#",
            "################",
            "................",
        };

        private static readonly string[] PatternCairn =
        {
            "................",
            "................",
            "................",
            ".......##.......",
            "......#ss#......",
            "......#SS#......",
            ".....##SS##.....",
            "....#ss#sss#....",
            "....#SS#SSS#....",
            "...##SS##SS##...",
            "..#ss#sss#sss#..",
            "..#SS#SSS#SSS#..",
            ".##SS##SS##SS##.",
            ".##############.",
            "................",
            "................",
        };

        private static readonly string[] PatternStationPlot =
        {
            "................",
            ".TT..........TT.",
            ".TTr.rr.rr.r.TT.",
            "..r..........r..",
            "................",
            "..r..........r..",
            "..r..........r..",
            "................",
            "................",
            "..r..........r..",
            "..r..........r..",
            "................",
            "..r..........r..",
            ".TT.r.rr.rr.rTT.",
            ".TT..........TT.",
            "................",
        };

        private static readonly string[] PatternStall =
        {
            "................................",
            ".##############################.",
            ".#RRRRccccRRRRccccRRRRccccRRRR#.",
            ".#RRRRccccRRRRccccRRRRccccRRRR#.",
            ".#rrrrCCCCrrrrCCCCrrrrCCCCrrrr#.",
            ".###..##..##..##..##..##..##..#.",
            "................................",
            ".##############################.",
            ".#LLLLLLLLLLLLLLLLLLLLLLLLLLLL#.",
            ".#lLLLLLLLLLLLLLLLLLLLLLLLLLLl#.",
            ".#WWWWWWWWWWWWWWWWWWWWWWWWWWWW#.",
            ".#WwWWWWWWWWwWWWWWWWWwWWWWWWWW#.",
            ".#WWWWWWWWWWWWWWWWWWWWWWWWWWWW#.",
            ".##############################.",
            ".#ww#......................#ww#.",
            "................................",
        };

        // Seated (Epic LIFE-1 plan 3, V.3): the head two rows lower, hands on the knees, the thighs forward and the shins under
        // them; frame 1 blinks
        private static readonly string[] PatternSeat0 =
        {
            "................",
            "................",
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#KCCCCCCK#...",
            "..#SSSSSSSSSS#..",
            "..#SS######SS#..",
            "...##......##...",
            "................"
        };

        private static readonly string[] PatternSeat1 =
        {
            "................",
            "................",
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KKKKKK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#KCCCCCCK#...",
            "..#SSSSSSSSSS#..",
            "..#SS######SS#..",
            "...##......##...",
            "................"
        };

        private static readonly string[] PatternIdle0 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#CCCCCCCC#...",
            "...#KC####CK#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....#SS##SS#....",
            "....###..###....",
            "................"
        };

        private static readonly string[] PatternIdle1 =
        {
            "................",
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KKKKKK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#KC####CK#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....#SS##SS#....",
            "....###..###....",
            "................"
        };

        private static readonly string[] PatternWalk0 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "..#K#CCCCCC#....",
            "....#KC##CK#....",
            "....#SS##SS#....",
            "...#SS#...#S#...",
            "...#SS#...###...",
            "...###..........",
            "................"
        };

        private static readonly string[] PatternWalk1 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#CCCCCC#K#..",
            "....#KC##CK#....",
            "....#SS##SS#....",
            "...#S#...#SS#...",
            "...###...#SS#...",
            "..........###...",
            "................"
        };

        private static readonly string[] PatternHarvest0 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#CCCCCCCC#T#.",
            "...#KC####CK#TT#",
            "....#SSSSSS#.TT#",
            "....#SS##SS#..T.",
            "....#SS##SS#....",
            "....###..###....",
            "................"
        };

        private static readonly string[] PatternHarvest1 =
        {
            "..........TT#...",
            ".........TT#....",
            ".....#####T.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#KC####CK#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....#SS##SS#....",
            "....###..###....",
            "................"
        };

        private static readonly string[] PatternGossip0 =
        {
            "........####....",
            ".......#WWWW#...",
            ".......#WBBW#...",
            ".......#WWWW#...",
            "........#W#.....",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternGossip1 =
        {
            ".......######...",
            "......#WWWWWW#..",
            "......#WBBBBW#..",
            "......#WWWWWW#..",
            ".......##W##....",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternPanic0 =
        {
            ".......#!!#.....",
            ".......#!!#.....",
            ".......#..#.....",
            ".......#!!#.....",
            "..#K#...##...#K#",
            "..#CK########KC#",
            "...#CHHHHHHHC#..",
            "....#HKKKKH#....",
            "....#KWKKWK#....",
            "....#KKBBKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternPanic1 =
        {
            "........##......",
            ".......#!!#.....",
            ".......#!!#.....",
            ".......#..#.....",
            ".......#!!#.....",
            "..#K#.######.#K#",
            "...#K#HHHHHH#K#.",
            "....#HKKKKH#....",
            "....#KWKKWK#....",
            "....#KKBBKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#SSSSSS#....",
            "...#SS#..#SS#...",
            "...###....###..."
        };

        private static readonly string[] PatternThink0 =
        {
            ".........##.....",
            "........#WW#....",
            ".........##.....",
            ".......#W#......",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######K#...",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#KC####C#....",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternThink1 =
        {
            ".......####.....",
            "......#WWWW#....",
            "......#W??W#....",
            ".......#WW#.....",
            "........##......",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######K#...",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#KC####C#....",
            "....#SSSSSS#....",
            "....###..###...."
        };

        private static readonly string[] PatternRest0 =
        {
            "..........ZZ....",
            "...........Z....",
            "..........ZZ....",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#K##KK##K#..",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#CCCCCCCC#...",
            "...#KC####CK#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternRest1 =
        {
            "........ZZ......",
            ".........Z..ZZ..",
            "........ZZ...Z..",
            ".....######.ZZ..",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#K##KK##K#..",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#CCCCCCCC#...",
            "...#KC####CK#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternYield0 =
        {
            "................",
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#K##KK##K#..",
            "....#KKKKKK#....",
            ".....######.....",
            "...#KCCCCCCK#...",
            "...#KKCCCCKK#...",
            "....#CCCCCC#....",
            "....#CCCCCC#....",
            "....#KC##CK#....",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternYield1 =
        {
            "................",
            "................",
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#K##KK##K#..",
            "....#KKKKKK#....",
            "...#K######K#...",
            "...#KKCCCCKK#...",
            "....#CCCCCC#....",
            "....#CCCCCC#....",
            "....#KC##CK#....",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternShare0 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#CCCCCC#KK#..",
            "...#CCCCCC#KK#..",
            "....#CCCCCC#....",
            "....#KC##CK#....",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternShare1 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "...#CCCCCC##KK#.",
            "...#CCCCCC##KK#.",
            "....#CCCCCC#....",
            "....#KC##CK#....",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternBerryBush =
        {
            "................",
            "................",
            ".....######.....",
            "...##LLLLGG##...",
            "..#LLLrRLLGGG#..",
            ".#LLLGRRGGGgGG#.",
            ".#LLGGGGGGgRrG#.",
            "#LGGGgGGGGGgRGg#",
            "#GGGrRGGGGggGGg#",
            ".#gGRRggGGGGgg#.",
            ".#ggGgggggGggg#.",
            "..##gggWWgggg#..",
            "....###WW####...",
            "....~~#WW#~~~...",
            ".....~~~~~~~....",
            "................"
        };

        private static readonly string[] PatternOreVein =
        {
            "................",
            "................",
            ".......###......",
            "......#HHS#.....",
            "....##HHoOS#....",
            "...#HHSoOSSS##..",
            "..#HHSSOSsSSsS#.",
            ".#HSSsOOsSSoSSs#",
            ".#SSsSSsSSOoSSs#",
            ".#sSSoOSsssSSss#",
            "#sSSOoSsssssSss#",
            "#ssSSssssssSsss#",
            ".#ssssssssssss#.",
            ".##############.",
            "..~~~~~~~~~~~~..",
            "................"
        };

        private static readonly string[] PatternHerbPatch =
        {
            "................",
            "......#p#.......",
            ".....#pP#..#p#..",
            "..#p#.#L#.#pP#..",
            ".#pP#.#LG##L#...",
            "..#L#.#LGG#L#...",
            "...#L##LGG#L#...",
            "..##LLGLGGLL##..",
            ".#LLLGGgGGLGLL#.",
            ".#GGgGGgGGgGGG#.",
            "..#ggGGgGGggg#..",
            "...#gggGgggg#...",
            "....##gggg##....",
            "....~~####~~~...",
            ".....~~~~~~~....",
            "................"
        };

        private static readonly string[] PatternGlowstone =
        {
            "................",
            ".......##.......",
            "......#WK#......",
            "......#KC#..##..",
            "...##.#KC#.#WK#.",
            "..#WK##KCc##KC#.",
            "..#KC##KCCc#KCc#",
            "..#KCc#KCCc#CCc#",
            ".##CCc#CCCc#Cc##",
            "#dD#CccCCCccC#Dd",
            "#dDD#ccCCccC#DD#",
            "#DDDdd#cc##ddDD#",
            ".#DDDDDDDDDDDD#.",
            ".##############.",
            "..~~~~~~~~~~~~..",
            "................"
        };

        private static readonly string[] PatternStoneWall =
        {
            "################",
            "#SSSSSSSSSSSSSS#",
            "#SBBBBBB#SBBBBB#",
            "#SBBBBBB#SBBBBB#",
            "#SSSSSSSSSSSSSS#",
            "################",
            "#SBBBB#SBBBBBBB#",
            "#SBBBB#SBBBBBBB#",
            "#SSSSSSSSSSSSSS#",
            "################",
            "#SBBBBBBB#SBBBB#",
            "#SBBBBBBB#SBBBB#",
            "#SSSSSSSSSSSSSS#",
            "################",
            "#SBBBB#SBBBBBBB#",
            "################"
        };

        private static readonly string[] PatternSleep0 =
        {
            "................",
            ".....######.ZZ..",
            "....#HHHHHH#.Z..",
            "....#K#KK#K#ZZ..",
            "....#KKKKKK#....",
            "..############..",
            "..#CCCCCCCCCC#..",
            "..#CCSSSSSSCC#..",
            "..#CCCCCCCCCC#..",
            "..#CCCCCCCCCC#..",
            "..#CCCCCCCCCC#..",
            "..#CCSSSSSSCC#..",
            "..#CCCCCCCCCC#..",
            "..############..",
            "................",
            "................"
        };

        private static readonly string[] PatternSleep1 =
        {
            ".............ZZ.",
            ".....######...Z.",
            "....#HHHHHH#.ZZ.",
            "....#K#KK#K#....",
            "....#KKKKKK#....",
            "..############..",
            "..#CCCCCCCCCC#..",
            "..#CCCSSSSCCC#..",
            "..#CCCCCCCCCC#..",
            "..#CCCCCCCCCC#..",
            "..#CCCCCCCCCC#..",
            "..#CCCSSSSCCC#..",
            "..#CCCCCCCCCC#..",
            "..############..",
            "................",
            "................"
        };

        private static readonly string[] PatternFloor =
        {
            "fFFFFFFFFFFFFFFg",
            "FFFFFFFFfFFFFFFg",
            "FFFFFFFFFFFFFFFg",
            "FfFFFFFFFFFFFFFg",
            "FFFFFFFFFfFFFFFg",
            "FFFFFFFFFFFFFFFg",
            "FFfFFFFFFFFFFFFg",
            "FFFFFFFFFFfFFFFg",
            "FFFFFFFFFFFFFFFg",
            "FFFfFFFFFFFFFFFg",
            "FFFFFFFFFFFfFFFg",
            "FFFFFFFFFFFFFFFg",
            "FFFFfFFFFFFFFFFg",
            "FFFFFFFFFFFFfFFg",
            "FFFFFFFFFFFFFFFg",
            "gggggggggggggggg"
        };

        private static readonly string[] PatternRock =
        {
            "kRRRRrRkRRrRRRkr",
            "RrkRRRrRRkRrRRRR",
            "RRrRkRRrRRRkrRRR",
            "RRRrRRkRrRRRRkRR",
            "RkRRrRRRkrRRRRrk",
            "rRRkRrRRRRkRRRRr",
            "RrRRRkrRRRRrkRRR",
            "kRrRRRRkRRRRrRkR",
            "RRkrRRRRrkRRRrRR",
            "RRRRkRRRRrRkRRrR",
            "rRRRRrkRRRrRRkRr",
            "RkRRRRrRkRRrRRRk",
            "RRrkRRRrRRkRrRRR",
            "RRRrRkRRrRRRkrRR",
            "kRRRrRRkRrRRRRkR",
            "rRkRRrRRRkrRRRRr"
        };

        private static readonly string[] PatternBunk =
        {
            "................",
            "..WWWWWWWWWWWW..",
            "..WPPPPPPPPPPW..",
            "..WPPPPPPPPPPW..",
            "..WWWWWWWWWWWW..",
            "..WBBBBBBBBBBW..",
            "..WBBBBBBBBBBW..",
            "..WbbbbbbbbbbW..",
            "..WBBBBBBBBBBW..",
            "..WBBBBBBBBBBW..",
            "..WBBBBBBBBBBW..",
            "..WBBBBBBBBBBW..",
            "..WbbbbbbbbbbW..",
            "..WWWWWWWWWWWW..",
            "..ww........ww..",
            "................"
        };

        private static readonly string[] PatternCampfire0 =
        {
            "................",
            ".......F........",
            "......FO........",
            ".....FOYF.......",
            ".....FOYOF......",
            "....FOYHYOF.....",
            "....FOYHYOF.....",
            "...#FFOYOFF#....",
            "..#SS#OYO#ss#...",
            ".#LS#wWYWw#ss#..",
            "#LS#WWeYeWW#ss#.",
            "#LSw#eeFee#wsS#.",
            ".#LSS#####SSs#..",
            "..#LLSsssSSs#...",
            "..~~#######~~...",
            "....~~~~~~~....."
        };

        private static readonly string[] PatternCampfire1 =
        {
            "................",
            "........F.......",
            ".......OF.......",
            "......FYOF......",
            "....F.FOYOF.....",
            "....FOYYHYF.....",
            "....FOYHHYOF....",
            "...#FFOYOYF#....",
            "..#SS#OYO#ss#...",
            ".#LS#wWYWw#ss#..",
            "#LS#WWeYeWW#ss#.",
            "#LSw#eFYYe#wsS#.",
            ".#LSS#####SSs#..",
            "..#LLSsssSSs#...",
            "..~~#######~~...",
            "....~~~~~~~....."
        };

        private static readonly string[] PatternRally0 =
        {
            ".......#CC#.....",
            "......#CCCC#....",
            "......#CCCC#....",
            ".......#TT#.....",
            "..#T#...##......",
            "..#TT#.######...",
            "...#THHHHHHH#...",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....###..###...."
        };

        private static readonly string[] PatternRally1 =
        {
            "......#CCCC#....",
            ".....#CCCCCC#...",
            "......#CCCC#....",
            ".......#TT#.....",
            "..#T#...##......",
            "..#TT#.######...",
            "...#THHHHHHH#...",
            "....#HKKKKH#....",
            "....#KBKKBK#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#CCCCCCCC#...",
            "....#SSSSSS#....",
            "...#SS#..#SS#...",
            "...###....###..."
        };

        private static readonly string[] PatternDefiant0 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#BBKKBB#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#KKKKKKKK#...",
            "...#K######K#...",
            "....#CCCCCC#....",
            "....#SSSSSS#....",
            "....#SS##SS#....",
            "....#SS##SS#....",
            "....###..###....",
            "................"
        };

        private static readonly string[] PatternDefiant1 =
        {
            "................",
            ".....######.....",
            "....#HHHHHH#....",
            "....#HKKKKH#....",
            "....#BBKKBB#....",
            "....#KKKKKK#....",
            ".....######.....",
            "....#CCCCCC#....",
            "...#KKKKKKKK#...",
            "...#K######K#...",
            "....#SSSSSS#....",
            "....#SSSSSS#....",
            "...#SS#..#SS#...",
            "...#SS#..#SS#...",
            "...###....###...",
            "................"
        };

        #endregion
    }
}
