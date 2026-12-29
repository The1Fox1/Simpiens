using System.Collections.Generic;
using Simpiens.Simulation.Economy;

namespace Simpiens.Simulation.Items
{
    /// <summary>
    /// Every recipe the game knows, by what it makes (Epic 10 Part 2, W0.3, D1): static and immutable beside the item
    /// catalog, so any code reads it, on any thread. To make an item: a recipe below, naming its station, its inputs
    /// and its work time.
    /// </summary>
    public static class RecipeBook
    {
        private sealed class Tables
        {
            public readonly Recipe[] ByOutput = new Recipe[ItemCatalog.Capacity];
            public readonly List<Recipe> All = new List<Recipe>(8);
            public readonly Recipe[][] ByStation;

            public Tables(IEnumerable<Recipe> recipes)
            {
                int stations = 0;
                foreach (var recipe in recipes)
                {
                    if (ByOutput[(byte)recipe.Output] != null) throw new System.ArgumentException($"Two recipes make {ItemCatalog.NameOf(recipe.Output)}.");
                    ByOutput[(byte)recipe.Output] = recipe;
                    int index = All.Count;
                    while (index > 0 && All[index - 1].Output > recipe.Output) index--;
                    All.Insert(index, recipe);
                    if ((int)recipe.Station + 1 > stations) stations = (int)recipe.Station + 1;
                }
                // Each station's recipes in the order of what they make, built once: queries never allocate
                ByStation = new Recipe[System.Math.Max(stations, (int)StationKind.Still + 1)][];
                for (int station = 0; station < ByStation.Length; station++)
                {
                    var at = new List<Recipe>();
                    for (int i = 0; i < All.Count; i++)
                    {
                        if ((int)All[i].Station == station) at.Add(All[i]);
                    }
                    ByStation[station] = at.ToArray();
                }
            }
        }

        private static volatile Tables _tables = new Tables(Recipes());

        /// <summary>The game's recipes (Part 2 Q5). Work times are placeholders until W1 measures output.</summary>
        private static Recipe[] Recipes() => new[]
        {
            // D2: two game hours of work at the forge (T3.1; it was a minute, 600 ticks) for three ore, which the stall holds
            // plenty of (F8)
            new Recipe(ItemType.ToolPickaxe, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.IronOre, 3)) { Challenge = 3 },
            // D42: an hour's work at the still for two herbs
            new Recipe(ItemType.HealingDraught, StationKind.Still, workTicks: (ushort)DayClock.Hours(1), new RecipeInput(ItemType.MedicinalHerb, 2)) { Challenge = 5 },
            // D48: protection by kind, two hours at the forge from a glowstone, with herbs for the filters or ore for the shell
            new Recipe(ItemType.Respirator, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.Glowstone, 1), new RecipeInput(ItemType.MedicinalHerb, 2)) { Challenge = 6 },
            new Recipe(ItemType.HardHat, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.Glowstone, 1), new RecipeInput(ItemType.IronOre, 2)) { Challenge = 5 },
            // Melee arms and armour (Epic 10 Part 3, K3.1, K3.2): blades and armour from ore, the edge with glowstone
            new Recipe(ItemType.IronBlade, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.IronOre, 3)) { Challenge = 5 },
            new Recipe(ItemType.GlowstoneEdge, StationKind.Forge, workTicks: (ushort)DayClock.Hours(3), new RecipeInput(ItemType.IronOre, 2), new RecipeInput(ItemType.Glowstone, 1)) { Challenge = 7 },
            new Recipe(ItemType.IronHelm, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.IronOre, 2)) { Challenge = 4 },
            new Recipe(ItemType.RingCoat, StationKind.Forge, workTicks: (ushort)DayClock.Hours(3), new RecipeInput(ItemType.IronOre, 4)) { Challenge = 6 },
            // Ranged arms (Epic 10 Part 3, K8.1, Q15): the crossbow's prod from ore, its string from a hide
            new Recipe(ItemType.Crossbow, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.IronOre, 2), new RecipeInput(ItemType.Hide, 1)) { Challenge = 6 },
            // Armour from creatures' materials (Epic 10 Part 3, K4.4)
            new Recipe(ItemType.LeatherJerkin, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.Hide, 2)) { Challenge = 4 },
            new Recipe(ItemType.ChitinPlate, StationKind.Forge, workTicks: (ushort)DayClock.Hours(3), new RecipeInput(ItemType.Chitin, 2), new RecipeInput(ItemType.IronOre, 1)) { Challenge = 7 },
            // The tavern's stew (Epic PLACES plan 2, T.5, D4): two from a ration and a herb, an hour at the kitchen
            new Recipe(ItemType.Stew, 2, StationKind.Kitchen, workTicks: (ushort)DayClock.Hours(1), new RecipeInput(ItemType.Ration, 1), new RecipeInput(ItemType.MedicinalHerb, 1)) { Challenge = 3 },
            // The tavern's ale (Epic PLACES plan 2, T.4, D5): a batch of four from two herbs, eight game hours' ferment with nobody at the barrel
            new Recipe(ItemType.Ale, 4, StationKind.BrewBarrel, workTicks: (ushort)DayClock.Hours(8), new RecipeInput(ItemType.MedicinalHerb, 2)) { Challenge = 2 },
            // Personal keepsakes at the forge (Epic LIFE-2, L5.1, Q4): carved charm from ore and hide, silver band from ore and glowstone
            new Recipe(ItemType.CarvedCharm, StationKind.Forge, workTicks: (ushort)DayClock.Hours(1), new RecipeInput(ItemType.IronOre, 1), new RecipeInput(ItemType.Hide, 1)) { Challenge = 4 },
            new Recipe(ItemType.SilverBand, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.IronOre, 1), new RecipeInput(ItemType.Glowstone, 1)) { Challenge = 6 },
            // Floor 2 Tier-2 gear & draught recipes (Epic 12, D2.1, Q5)
            new Recipe(ItemType.WarmCloak, StationKind.Forge, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.Hide, 2), new RecipeInput(ItemType.PaleMoss, 2)) { Challenge = 6 },
            new Recipe(ItemType.DarkstoneBlade, StationKind.Forge, workTicks: (ushort)DayClock.Hours(3), new RecipeInput(ItemType.DarkstoneOre, 3), new RecipeInput(ItemType.Glowstone, 1)) { Challenge = 8 },
            new Recipe(ItemType.DarkstonePlate, StationKind.Forge, workTicks: (ushort)DayClock.Hours(4), new RecipeInput(ItemType.DarkstoneOre, 4), new RecipeInput(ItemType.Chitin, 2)) { Challenge = 8 },
            new Recipe(ItemType.Warbow, StationKind.Forge, workTicks: (ushort)DayClock.Hours(3), new RecipeInput(ItemType.DarkstoneOre, 2), new RecipeInput(ItemType.Hide, 2)) { Challenge = 7 },
            new Recipe(ItemType.GreaterDraught, StationKind.Still, workTicks: (ushort)DayClock.Hours(2), new RecipeInput(ItemType.PaleMoss, 2), new RecipeInput(ItemType.Glowstone, 1)) { Challenge = 7 }
        };

        /// <summary>
        /// Tests only: the book with <paramref name="extra"/> added, until the returned scope is disposed, as
        /// <see cref="ItemCatalog"/>'s hook (the proof that a made item needs no code beyond its data).
        /// </summary>
        internal static System.IDisposable ExtendForTest(params Recipe[] extra)
        {
            var previous = _tables;
            var recipes = new List<Recipe>(previous.All);
            recipes.AddRange(extra);
            _tables = new Tables(recipes);
            return new Restore(previous);
        }

        private sealed class Restore : System.IDisposable
        {
            private readonly Tables _previous;
            public Restore(Tables previous) => _previous = previous;
            public void Dispose() => _tables = _previous;
        }

        /// <summary>Every recipe, in the order of what it makes.</summary>
        public static IReadOnlyList<Recipe> All => _tables.All;

        /// <summary>The recipe that makes <paramref name="output"/>, or null when nothing does.</summary>
        public static Recipe For(ItemType output) => _tables.ByOutput[(byte)output];

        public static bool IsMade(ItemType item) => _tables.ByOutput[(byte)item] != null;

        /// <summary>The recipes worked at <paramref name="station"/>, in the order of what they make. Built once; never allocates.</summary>
        public static IReadOnlyList<Recipe> At(StationKind station)
        {
            var byStation = _tables.ByStation;
            return (int)station < byStation.Length ? byStation[(int)station] : System.Array.Empty<Recipe>();
        }
    }
}
