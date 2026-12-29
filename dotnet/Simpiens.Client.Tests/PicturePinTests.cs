using System.Linq;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Pins what the map draws as data, finer than the render references' tolerance (Epic CLIENT, plan step 1.1): every
    /// draw item in draw order, as the screen sees it (sprite by name, layer, centre, size, turn, tint), and every placed
    /// label. Refactors of the projection and the draw list must keep these hashes; when a render reference moves while
    /// they hold, the change is float rounding, not a different picture. A deliberate change of the picture re-records
    /// them in the same commit as the references.
    /// </summary>
    public class PicturePinTests
    {
        private const int Width = 800, Height = 600;

        [Fact]
        public void TheOutpostAtTickZeroDrawsAsPinned()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.TopDown }, frames: 0);
            game.Session.Simulation.Clock.SetTimeMultiplier(0f);
            game.RunOneFrame();
            AssertPinned(game, PinnedTick0);
        }

        [Fact]
        public void TheOutpostAtTick300DrawsAsPinned()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.TopDown, TicksPerUpdate = 100 }, frames: 3);
            AssertPinned(game, PinnedTick300);
        }

        [Fact]
        public void ASelectedCrawlerInAZoomedViewDrawsAsPinned()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.TopDown, TicksPerUpdate = 100 }, frames: 3);
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == Simpiens.Simulation.Spatial.EntityType.Pawn);
            game.Session.Selection.SelectCrawler(crawler.Id, follow: false);
            var hub = game.Session.Simulation.Host.Current.Map.Labels.First(l => l.Text == "Outpost Square").Position;
            game.World.Rig.ZoomAt(hub, 0.4f);
            game.World.Rig.Pan(new Vec2(2f, -3f));
            AssertPinned(game, PinnedSelectedZoomed);
        }

        [Fact]
        public void TheIsometricOutpostAtTick300DrawsAsPinned()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100 }, frames: 3);
            AssertPinned(game, PinnedIsometricTick300);
        }

        [Fact]
        public void ASelectedCrawlerInAZoomedIsometricViewDrawsAsPinned()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 100 }, frames: 3);
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == Simpiens.Simulation.Spatial.EntityType.Pawn);
            game.Session.Selection.SelectCrawler(crawler.Id, follow: false);
            var hub = game.Session.Simulation.Host.Current.Map.Labels.First(l => l.Text == "Outpost Square").Position;
            game.World.Rig.ZoomAt(hub, 0.4f);
            game.World.Rig.Pan(new Vec2(2f, -3f));
            AssertPinned(game, PinnedIsometricSelectedZoomed);
        }

        private static void AssertPinned(SimpiensGame game, (ulong items, ulong labels) pinned)
        {
            FrameCapture.CaptureMap(game, Width, Height); // draws the scene as the render references do
            var actual = (ItemsHash(game), LabelsHash(game));
            Assert.True(actual == pinned, $"The drawn picture changed: items {actual.Item1}UL, labels {actual.Item2}UL (pinned {pinned.items}UL, {pinned.labels}UL).");
        }

        /// <summary>
        /// Each item that lands on screen (<see cref="ScreenQuad.Touches"/>), in draw order, in screen terms, quantized to
        /// 1/64 pixel so equal pictures hash equal. What is culled isn't part of the picture.
        /// </summary>
        private static ulong ItemsHash(SimpiensGame game)
        {
            var camera = game.World.View;
            var items = game.World.Scene.Items;
            int shown = 0;
            for (int i = 0; i < items.Count; i++) if (ScreenQuad.Of(items[i], camera).Touches(Width, Height)) shown++;
            ulong hash = Fnv.Start;
            hash = Fnv.Add(hash, shown);
            for (int i = 0; i < items.Count; i++)
            {
                ref readonly var item = ref items[i];
                var quad = ScreenQuad.Of(item, camera);
                if (!quad.Touches(Width, Height)) continue;
                var centre = quad.Anchor; // every item is centred on its anchor today
                // The sprite by name, not by sheet and index (graphics V0): indices are the sheets' business
                hash = Fnv.Add(hash, SpriteSheets.Contents(item.Sheet)[item.SpriteIndex].Name);
                hash = Fnv.Add(hash, DrawSortKey.Layer(item.SortKey));
                hash = Fnv.Add(hash, Fnv.Quantize(centre.X));
                hash = Fnv.Add(hash, Fnv.Quantize(centre.Y));
                hash = Fnv.Add(hash, Fnv.Quantize(quad.Width));
                hash = Fnv.Add(hash, Fnv.Quantize(quad.Height));
                hash = Fnv.Add(hash, Fnv.Quantize(item.Rotation * 64f));
                hash = Fnv.Add(hash, (long)item.Tint.R << 24 | (long)item.Tint.G << 16 | (long)item.Tint.B << 8 | item.Tint.A);
                if (item.Silhouette) hash = Fnv.Add(hash, 1); // filled flat with its tint (S3): only when set, so the pins of pictures without one hold
            }
            return hash;
        }

        private static ulong LabelsHash(SimpiensGame game)
        {
            var placed = game.World.LabelLayout.Placed;
            ulong hash = Fnv.Start;
            hash = Fnv.Add(hash, placed.Count);
            foreach (var label in placed)
            {
                hash = Fnv.Add(hash, label.Index);
                hash = Fnv.Add(hash, label.Shown ? 1 : 0);
                hash = Fnv.Add(hash, label.Face.Size);
                hash = Fnv.Add(hash, label.Face.Bold ? 1 : 0);
                hash = Fnv.Add(hash, label.X);
                hash = Fnv.Add(hash, label.Y);
                hash = Fnv.Add(hash, label.Width);
                hash = Fnv.Add(hash, label.Height);
            }
            return hash;
        }

        private static class Fnv
        {
            public const ulong Start = 14695981039346656037UL;

            public static ulong Add(ulong hash, long value)
            {
                for (int b = 0; b < 8; b++) hash = (hash ^ (byte)(value >> (8 * b))) * 1099511628211UL;
                return hash;
            }

            public static ulong Add(ulong hash, string text)
            {
                hash = Add(hash, text.Length);
                foreach (char c in text) hash = Add(hash, c);
                return hash;
            }

            public static long Quantize(float value) => (long)System.Math.Round(value * 64.0);
        }

        // Recorded 2026-10-20 at main-kni 66c805f, before the projection seam (plan step 1.1). Items re-pinned at plan step
        // 2.2: walls take the projection's depth (isometric needs it), which reorders top-down's wall tiles among themselves;
        // they never overlap, so the picture is the same (render references unchanged, and with wall depth 0 the 1.1 pins
        // still matched). Items re-pinned again at plan step 2.3 (producer decision D1 = C, 2026-10-21): the fog hides what an
        // uncharted sector holds, so the props under the clouds are no longer drawn (the references were re-recorded with
        // them). The labels' pins are 1.1's. M3 step 0.4: the pins count only what lands on screen, so culling (which drops
        // the rest before sorting) can't move them; the full views have nothing off screen and kept their pins, and the
        // zoomed view's items were re-pinned for the items it no longer counts. Epic 10 G0 (2026-10-23): the crawlers move
        // differently (navigation fixes for finding F2), so every pin after tick 0 was re-pinned with the render references;
        // the selected crawler's name moves with it, hence the zoomed views' labels. Re-pinned again for Epic 10 G1 (walkers
        // keep right around a crawler in the way; gathering prefers what the stall still buys). Re-pinned with the labels for
        // Epic 10 G2: the Sump and the Glow Caves replace the rock, with their names, their dangers under them ("FOUL AIR")
        // and tinted floors. Graphics V0 (2026-10-28): items hash their sprite's name instead of its sheet and index, so
        // the sheets can renumber; every item pin was re-pinned with no picture change (the renders exact in the pinned image,
        // the labels' pins unchanged). Graphics V3.1 (2026-10-29): standing pieces snap their anchors to whole pixels, so every
        // pin with a crawler between pixels moved (tick 0's didn't: nothing is between pixels yet); labels unchanged.
        // Graphics V5.3: the stall stands in the hub with its goods, and carriers show their bundles; every item pin re-pinned.
        // Epic 10 G5.2 (2026-10-31): crawlers move differently (F5's navigation fix), and Floor 1 gains the Drowned Gallery
        // below the Sump, with its name and "FLOODED", which moves the frame's centre down 3 units; every pin re-pinned with
        // the labels, with the render references.
        // Epic UI-Beta B2 (2026-11-03): every crawler is drawn as its own body, a cell of the world sheet's body region, so
        // every item pin was re-pinned with the render references after the producer's look; labels unchanged.
        // Epic 10 Part 2 W0.4 (2026-11-04): the workshop row and the guildhall replace the rock beside the Drowned Gallery,
        // with their floors, walls and names; the whole-floor pins moved, items and labels, and the zoomed views' labels
        // (every placed label is hashed), while their items held: nothing a crawler does changed.
        // Epic 10 Part 2 T5 (2026-11-05), the 24-hour day: 12 bunks in two rows of six, and every crawler spawns and moves
        // on the day's pace, so every item pin was re-pinned with the render references; the whole floor's labels held, the
        // zoomed views' moved with the selected crawler.
        // Epic 10 Part 2 W1.6a.1 (2026-11-05): the stations' plots lie in the workshop row, at the floor's lower edge; the
        // whole-floor views' items re-pinned with the render references, labels unchanged, the zoomed views unchanged.
        // Epic 10 Part 2 W5.2 (2026-11-06): the guildhall's eight barracks bunks, and with eight more entities on the map every
        // later id moves, so every crawler's look and day moved too; every item pin re-pinned with the render references, the
        // whole floor's labels held, the zoomed views' moved with the selected crawler.
        // Epic 10 Part 2's stretch (2026-11-06, D69): the hazards' animations in the whole floor's views; items re-pinned,
        // labels and the zoomed views unchanged (no hazard sector in them).
        // Epic 10 Part 2's S3 (2026-11-07, D71): at t300 a crawler in the Glow Caves is hurt and wears its red coat, a
        // silhouette item, now part of the hash; both views at t300 re-pinned with the render references, labels unchanged,
        // t0 and the zoomed views unchanged (nobody hurt in them).
        // Epic 10 Part 3 K9 (2026-11-14): skills change how fast crawlers harvest and who works where, so every pin after
        // tick 0 was re-pinned with the render references after a look; labels unchanged.
        // Epic 10 Part 3 K10.1b (2026-11-15): the floor grows west for the Old Stair, so the view centres further west and every
        // pin moved with the render references, labels with them, after a look.
        // Epic 11 S3.4 (2026-11-17): the guildhall's drill yard lies as a plot in the hall's west half, so both whole-floor
        // top-down views gain its item; labels unchanged, isometric's and the zoomed views unchanged (the plot falls outside them).
        // Epic PLACES plan 1 B.5 (2026-11-25): the bunkhouse is Floor 1's first building, its walls timber, its floor planked and
        // its sign by the hub door, so every view showing it moved its items, with the render references after a look; labels
        // unchanged everywhere (the zone's name already reads "Bunkhouse", so the building isn't named twice).
        // Epic PLACES plan 1 F.5 (2026-11-26): the tavern's two tables and eight stools are drawn, so every view showing them moved
        // its items, with the render references after a look; labels unchanged.
        // Epic PLACES plan 2 M.3 (2026-11-27): Floor 1 re-laid round the outpost square (the tavern hall, the bunkhouse and a lot in it,
        // the guildhall deeper, the floor 6 units further south), so every view moved its items and its labels ("Outpost Square"),
        // with the render references after a look.
        // Epic PLACES plan 3 M.1 (2026-11-30): the tavern's bar stands from the start, kept by its innkeeper, and its staff and
        // patrons move with it, so the whole-floor views and the zoomed isometric one moved their items; labels unchanged.
        // Epic PLACES plan 4 E.2 (2026-11-30): Floor 1's first decor (lanterns, a rug on the tavern's floor, banners) is drawn, so every
        // view showing it moved its items, with the render references after a look; labels unchanged.
        // Epic PLACES plan 4 L.1 (2026-12-01): every zone of Floor 1 draws its ground's variants, flipped at random and tinted by a slow
        // noise, so every floor item's sprite, tint and flip moved; the labels' pins unchanged.
        // L.2 (2026-12-01): the walls' foot shadows and the fringes where two grounds meet are drawn with the floor; items moved, labels not.
        // L.3 (2026-12-01): the walk lines are worn into the ground, a shade darker; the floor's tints moved, labels not.
        // L.4 (2026-12-01): the quarry's scatter (and the Deep Seam's, the same ground, under its fog) is drawn; the views showing it moved
        // their items (the zoomed top-down view, elsewhere, kept its pin), labels not.
        // L.5 (2026-12-01): the quarry's stone walls (and the Deep Seam's) are dressed, half of them; the walls' sprites moved, labels not.
        // L.6 (2026-12-01): the hearth's smoke and the quarry's dust motes are drawn in the air; items moved, labels not.
        // L.0's tuning (2026-12-01): the floor slightly more full and louder, at the producer's word; items moved, labels not.
        // L.4b–L.6b (2026-12-10): every ground on Floor 1 is live with its scatter, dressed walls and ambient motes; items moved, labels not.
        // L.7 (2026-12-10): Floor 1's landmarks placed (with CrystalSpire glowing at night); items moved, labels not.
        // Y.1 (2026-12-11): Floor 1's guildhall yard holds three training dummy plots; whole-floor top-down items moved, labels not.
        // Plan 4 (The Winding Delve, 2026-12-14): Floor 1 outside the square re-laid with stepped two-part zones, staggered doors and spurs; every view's items and labels moved.
        // Epic ATMOSPHERE ATM-2/ATM-3 (2026-12-16): transient effects at t300 + 4 plank floor variants with wear across buildings move item pins; labels unchanged.
        // Milestone 6A stabilization (2026-12-18): per-tick WorldEffects capture via WorldViewFrames.Captured adds live particles at t300 (t0 items unchanged);
        // MapLabels adds +2px hazard pill gap and roomFade on Uncharted labels (all label pins moved).
        // Epic LIFE-2 Plan 1 (L4, 2026-12-20): topical conversations and peer-seeking move crawlers after tick 0; t0 and all label pins unchanged.
        // Epic LIFE-3 Plan 2 (L8, 2026-12-24): AmbientFauna outskirt mice & creature day/night cycles move whole-floor t300 items; t0, zoomed views, and all labels unchanged.
        private static readonly (ulong, ulong) PinnedTick0 = (13434126141110945033UL, 4988792304932117301UL);
        private static readonly (ulong, ulong) PinnedTick300 = (219702400994165872UL, 4988792304932117301UL);
        // Epic UI-Beta B1: the selected crawler's label shows its given name; labels re-pinned, items unchanged.
        private static readonly (ulong, ulong) PinnedSelectedZoomed = (15637502974415601899UL, 4951539275079158163UL);
        // Isometric's (M3 step 2.3), pinned with its render references after a look at them.
        // Epic ART Plan 3 (ART-3B, 2026-12-26): Tactics Ogre 64x32 tile budget, native 64x68/64x42 walls, live 4-way 32x48 modular paper-doll crawlers, and baked 64x56 Forge move isometric items & labels; all TopDown pins unchanged.
        // Epic ART Plan 4 (ART-4B Wave 1 & Wave 2, 2026-12-26): 32 baked Tactics Ogre hero assets — creatures, bosses, descent gate, outpost props, resource nodes, crafting stations, caravan & furnishings — move isometric item hashes; labels and all TopDown pins unchanged.
        // Epic ART Plan 4 (ART-4B Wave 3, 2026-12-27): 12 Retro Diffusion landmarks, 5 creature cards, 3 320x180 cutscene backdrops & 8 auto-tiled wall/pillar tiles move isometric item hashes; labels and all TopDown pins unchanged.
        // Epic ART Plan 4 Polish (2026-12-27): Rounded modular 32x48 crawler rig, pixel-sharp SE faces, beard & 5 sculpted hairstyles move isometric item hashes; labels and all TopDown pins unchanged.
        // Milestone 6B Stabilization (2026-12-28): Gatekeeper bar/name height from sprite, contiguous HurtCoat silhouettes,
        // bar lantern emissive + live moths/fireflies, harvesting pickaxe priority, and FloorMark < Shadow < Selection z-order
        // move isometric item hashes; all labels and TopDown pins unchanged.
        private static readonly (ulong, ulong) PinnedIsometricTick300 = (11899680653248235671UL, 2852460292728958305UL);
        private static readonly (ulong, ulong) PinnedIsometricSelectedZoomed = (1294679609761714298UL, 7858813879130063189UL);
    }
}
