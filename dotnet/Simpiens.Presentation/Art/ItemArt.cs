using System.Collections.Generic;
using System.Linq;

namespace Simpiens.Presentation.Art
{
    /// <summary>Where an item shows when a crawler wears it (graphics V5): nowhere, or over the hair band, as a helmet.</summary>
    public enum Worn : byte
    {
        None = 0,
        Head = 1,
        /// <summary>Over the lower face: a respirator's mask (Epic 10 Part 2, W3, D52).</summary>
        Face = 2,
        /// <summary>Over the shirt, as a coat: hazard gear's suit, worn on the body (Epic 10 Part 3, K1.5).</summary>
        Torso = 3,
        /// <summary>In the right hand, its blade rising up and out: a weapon (Epic 10 Part 3, K3.4).</summary>
        Hand = 4,
    }

    /// <summary>How an item looks: its shape, its primary and secondary colours, how it is worn, and how it is carried.</summary>
    public readonly struct ItemLook
    {
        public ItemLook(string shape, Rgba32 primary, Rgba32 secondary, Worn worn = Worn.None, string[] carried = null)
        {
            Shape = shape;
            Primary = primary;
            Secondary = secondary;
            Worn = worn;
            _carried = carried;
        }

        private readonly string[] _carried;

        public string Shape { get; }
        public Rgba32 Primary { get; }
        public Rgba32 Secondary { get; }
        public Worn Worn { get; }

        /// <summary>
        /// Its carried marker's 6x6 shape: a bundle by default (a load on the back), or the item itself in hand (Epic PLACES plan 3, L.1,
        /// D12: a tankard or a bowl on its way to a table).
        /// </summary>
        public string[] Carried => _carried ?? ItemShapes.Bundle;
    }

    /// <summary>
    /// Every item's look, by its art key (graphics V3.6): one line an item. The sprite kit makes its menu icon, its map
    /// sprite and its carried marker from it (<see cref="ItemSprites"/>). Keyed by art key, so no item is named in code.
    /// The colours follow the nodes they come from (ore's slate and rust, herbs' teal and lilac, glowstone's amber and cyan).
    /// </summary>
    public static class ItemArt
    {
        private static readonly Dictionary<string, ItemLook> _looks = new Dictionary<string, ItemLook>(System.StringComparer.Ordinal)
        {
            ["ration"] = new ItemLook(ItemShapes.Pack, new Rgba32(194, 140, 84), new Rgba32(220, 38, 28)),
            ["iron-ore"] = new ItemLook(ItemShapes.Chunk, new Rgba32(100, 116, 139), new Rgba32(234, 88, 12)),
            ["medicinal-herb"] = new ItemLook(ItemShapes.Sprig, new Rgba32(45, 212, 191), new Rgba32(216, 180, 254)),
            ["pickaxe"] = new ItemLook(ItemShapes.Pick, new Rgba32(148, 163, 184), new Rgba32(120, 72, 32)),
            // A suit in hazard yellow with silver bands, worn on the body (Epic 10 Part 3, K1.5: a helmet until the body slot took it)
            ["hazard-gear"] = new ItemLook(ItemShapes.Vest, new Rgba32(250, 204, 21), new Rgba32(203, 213, 225), Worn.Torso),
            ["glowstone"] = new ItemLook(ItemShapes.Chunk, new Rgba32(251, 191, 36), new Rgba32(103, 232, 249)),
            ["healing-draught"] = new ItemLook(ItemShapes.Flask, new Rgba32(225, 29, 72), new Rgba32(161, 112, 66)), // ruby in glass, a cork
            // Protection by kind (Epic 10 Part 2, W3, D52): the respirator a mask over the mouth, its filters teal; the hard hat
            // a steel helm on the head
            ["respirator"] = new ItemLook(ItemShapes.Mask, new Rgba32(71, 85, 105), new Rgba32(45, 212, 191), Worn.Face),
            ["hard-hat"] = new ItemLook(ItemShapes.Helmet, new Rgba32(148, 163, 184), new Rgba32(30, 41, 59), Worn.Head),
            // Melee arms and armour (Epic 10 Part 3, K3.1, K3.2): the cudgel's oak and iron studs; the blade's steel and its
            // leather grip, the edge's glowstone amber on a dark grip, each held in the hand (K3.4); the helm dark iron with a
            // black visor; the ring coat steel
            ["cudgel"] = new ItemLook(ItemShapes.Club, new Rgba32(146, 98, 56), new Rgba32(120, 128, 140), Worn.Hand),
            ["iron-blade"] = new ItemLook(ItemShapes.Blade, new Rgba32(203, 213, 225), new Rgba32(120, 72, 32), Worn.Hand),
            ["glowstone-edge"] = new ItemLook(ItemShapes.Blade, new Rgba32(251, 191, 36), new Rgba32(51, 65, 85), Worn.Hand),
            ["iron-helm"] = new ItemLook(ItemShapes.Helmet, new Rgba32(100, 110, 124), new Rgba32(15, 18, 24), Worn.Head),
            ["ring-coat"] = new ItemLook(ItemShapes.Mail, new Rgba32(160, 170, 182), new Rgba32(84, 92, 104), Worn.Torso),
            // Loot (Epic 10 Part 3, K4.2, K4.4): the rat's hide and the beetle's chitin; the jerkin in its leather, the plate in
            // the shell's slate; the rare pieces, the fang knife's ivory on a dark grip and the stoneheart coat's deep stone
            ["hide"] = new ItemLook(ItemShapes.Pelt, new Rgba32(150, 112, 84), new Rgba32(96, 70, 52)),
            ["chitin"] = new ItemLook(ItemShapes.Plates, new Rgba32(104, 116, 132), new Rgba32(118, 150, 96)),
            ["leather-jerkin"] = new ItemLook(ItemShapes.Vest, new Rgba32(138, 92, 56), new Rgba32(92, 60, 36), Worn.Torso),
            ["chitin-plate"] = new ItemLook(ItemShapes.Mail, new Rgba32(92, 104, 122), new Rgba32(118, 150, 96), Worn.Torso),
            ["fang-knife"] = new ItemLook(ItemShapes.Blade, new Rgba32(236, 226, 200), new Rgba32(60, 40, 44), Worn.Hand),
            // Ranged arms (Epic 10 Part 3, K8.1): a leather sling on its cords, a crossbow's steel prod on a wooden stock
            ["sling"] = new ItemLook(ItemShapes.Sling, new Rgba32(150, 104, 64), new Rgba32(196, 178, 140), Worn.Hand),
            ["crossbow"] = new ItemLook(ItemShapes.Crossbow, new Rgba32(176, 186, 198), new Rgba32(126, 84, 46), Worn.Hand),
            ["stoneheart-coat"] = new ItemLook(ItemShapes.Mail, new Rgba32(70, 64, 92), new Rgba32(196, 120, 220), Worn.Torso),
            // The bosses' trophies (Epic 10 Part 3, K10): the Matriarch's silvered grey pelt, the Gatekeeper's stone with its
            // ember core
            ["matriarch-pelt"] = new ItemLook(ItemShapes.Pelt, new Rgba32(118, 112, 128), new Rgba32(214, 210, 224)),
            ["keeper-stone"] = new ItemLook(ItemShapes.Chunk, new Rgba32(82, 78, 90), new Rgba32(255, 140, 60)),
            // Manuals (Epic 11, S3.2): a book each, its cover the colour of its craft, a brass band
            ["melee-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(150, 40, 44), new Rgba32(214, 178, 96)),
            ["ranged-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(70, 110, 60), new Rgba32(214, 178, 96)),
            ["mining-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(90, 100, 118), new Rgba32(214, 178, 96)),
            ["foraging-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(34, 140, 124), new Rgba32(214, 178, 96)),
            ["smithing-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(60, 60, 68), new Rgba32(234, 120, 40)),
            ["alchemy-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(110, 60, 140), new Rgba32(214, 178, 96)),
            ["medicine-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(226, 222, 210), new Rgba32(200, 40, 40)),
            // The tavern's menu (Epic LIFE-1 plan 2, T.3): a pewter tankard under its foam, a wooden bowl of stew
            ["ale"] = new ItemLook(ItemShapes.Mug, new Rgba32(150, 152, 160), new Rgba32(244, 232, 196), carried: ItemShapes.MugInHand),
            ["stew"] = new ItemLook(ItemShapes.Bowl, new Rgba32(150, 98, 58), new Rgba32(204, 120, 54), carried: ItemShapes.BowlInHand),
            // Personal goods & gifts (Epic LIFE-2, L5.1, Q4): one distinctive look per TasteTag
            ["spiced-cake"] = new ItemLook(ItemShapes.Cake, new Rgba32(178, 110, 56), new Rgba32(244, 230, 200)),
            ["carved-charm"] = new ItemLook(ItemShapes.Charm, new Rgba32(212, 192, 152), new Rgba32(158, 108, 62)),
            ["woven-scarf"] = new ItemLook(ItemShapes.Scarf, new Rgba32(188, 64, 68), new Rgba32(228, 184, 96)),
            ["glass-curio"] = new ItemLook(ItemShapes.Curio, new Rgba32(84, 208, 224), new Rgba32(198, 158, 76)),
            ["silver-band"] = new ItemLook(ItemShapes.Ring, new Rgba32(210, 218, 230), new Rgba32(251, 191, 36)),
            ["pressed-bloom"] = new ItemLook(ItemShapes.Bloom, new Rgba32(216, 124, 172), new Rgba32(94, 174, 114)),
            // Floor 2 Tier-2 items, boss trophy & Scouting primer (Epic 12, D2.5)
            ["darkstone-ore"] = new ItemLook(ItemShapes.Chunk, new Rgba32(52, 56, 74), new Rgba32(138, 120, 210)),
            ["pale-moss"] = new ItemLook(ItemShapes.Sprig, new Rgba32(162, 224, 218), new Rgba32(226, 238, 244)),
            ["warm-cloak"] = new ItemLook(ItemShapes.Vest, new Rgba32(134, 88, 62), new Rgba32(216, 226, 234), Worn.Torso),
            ["darkstone-blade"] = new ItemLook(ItemShapes.Blade, new Rgba32(92, 86, 128), new Rgba32(190, 174, 238), Worn.Hand),
            ["darkstone-plate"] = new ItemLook(ItemShapes.Mail, new Rgba32(58, 56, 82), new Rgba32(146, 134, 206), Worn.Torso),
            ["warbow"] = new ItemLook(ItemShapes.Crossbow, new Rgba32(98, 92, 132), new Rgba32(180, 196, 220), Worn.Hand),
            ["greater-draught"] = new ItemLook(ItemShapes.Flask, new Rgba32(110, 224, 242), new Rgba32(214, 178, 96)),
            ["scouting-primer"] = new ItemLook(ItemShapes.Book, new Rgba32(44, 118, 150), new Rgba32(214, 178, 96)),
            ["warden-core"] = new ItemLook(ItemShapes.Chunk, new Rgba32(44, 48, 72), new Rgba32(106, 222, 246)),
        };

        public static bool TryGet(string artKey, out ItemLook look) => _looks.TryGetValue(artKey ?? string.Empty, out look);

        /// <summary>Where <paramref name="item"/> shows when worn, by its art key; None for an item with no look, or one that doesn't show.</summary>
        public static Worn WornOf(Simpiens.Simulation.Economy.ItemType item)
            => item != Simpiens.Simulation.Economy.ItemType.None && TryGet(Simpiens.Simulation.Items.ItemCatalog.Get(item)?.ArtKey, out var look) ? look.Worn : Worn.None;

        /// <summary>Every look, by art key in ordinal order.</summary>
        public static IEnumerable<KeyValuePair<string, ItemLook>> All => _looks.OrderBy(p => p.Key, System.StringComparer.Ordinal);
    }
}
