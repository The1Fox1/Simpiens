using System;
using System.Linq;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Workshops;
using Simpiens.Testing.Environment;

namespace Simpiens.Testing.Economy
{
    /// <summary>
    /// The station kinds' table (Epic LIFE-1 plan 2, T.1, D17; finding F13): a row for every kind, words in Latin-1, the art
    /// key the kind's name in kebab case, recipes exactly where the recipe book has them, an artisan where there are recipes,
    /// and the rules' words and costs read from the rows. Runs as a test (ValidatorTests).
    /// </summary>
    public class StationsValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[StationsValidator] Beginning station table validation...");
            ValidateTheRows();
            ValidateWhatReadsThem();
            TestLog.Log("<color=green>[StationsValidator] ALL 2 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private void ValidateTheRows()
        {
            foreach (StationKind kind in Enum.GetValues(typeof(StationKind)))
            {
                if (kind == StationKind.None) continue;
                var row = StationTable.Get(kind);
                Assert(row.Kind == kind, $"{kind}: a row of its own.");
                Assert(!string.IsNullOrEmpty(row.Word) && !string.IsNullOrEmpty(row.Title) && !string.IsNullOrEmpty(row.Description)
                    && (row.Word + row.Title + row.Description).All(c => c < 256), $"{kind}: words, in Latin-1.");
                Assert(row.ArtKey == Kebab(kind.ToString()), $"{kind}: its art key is its name in kebab case ({row.ArtKey}).");
                bool recipes = RecipeBook.All.Any(r => r.Station == kind);
                Assert(Enum.IsDefined(typeof(StationWork), row.Work) && Enum.IsDefined(typeof(StationWorker), row.Worker), $"{kind}: a work and a worker.");
                Assert((row.Work == StationWork.Craft) == recipes, $"{kind}: it crafts exactly when the book has recipes for it ({row.Work}, {recipes}).");
                Assert(row.Work != StationWork.Serve || row.Worker == StationWorker.Artisan, $"{kind}: what serves has someone to serve.");
                Assert(row.Work != StationWork.Practise || row.Worker == StationWorker.None, $"{kind}: where members practise, nobody is hired.");
            }
            Assert(StationTable.All.Count == Enum.GetValues(typeof(StationKind)).Length - 1, "No row without a kind.");
            Assert(StationTable.Get(StationKind.DrillYard).Work == StationWork.Practise && StationTable.Get(StationKind.DrillYard).Worker == StationWorker.None
                && StationTable.Get(StationKind.DrillYard).Cost == StationCost.Yard, "The drill yard: practice, nobody hired, its own price.");
            Assert(StationTable.Get(StationKind.TrainingDummy).Work == StationWork.Practise && StationTable.Get(StationKind.TrainingDummy).Worker == StationWorker.None
                && StationTable.Get(StationKind.TrainingDummy).Cost == StationCost.Dummy, "A training dummy: practice, nobody hired, its own price.");
            // The tavern hall's stations (Epic PLACES plan 2, T.2, T.4, T.5): the bar serves with a keeper; the kitchen crafts with a cook; the barrel crafts with nobody
            Assert(StationTable.Get(StationKind.Bar).Work == StationWork.Serve && StationTable.Get(StationKind.Kitchen).Worker == StationWorker.Artisan
                && StationTable.Get(StationKind.BrewBarrel).Worker == StationWorker.None, "The bar serves; the kitchen has its cook; the barrel nobody.");
            var stew = RecipeBook.For(ItemType.Stew);
            Assert(stew != null && stew.Station == StationKind.Kitchen && stew.OutputCount == 2 && stew.InputCount == 2
                && stew.GetInput(0).Item == ItemType.Ration && stew.GetInput(1).Item == ItemType.MedicinalHerb, "The kitchen's stew: two from a ration and a herb.");
            Assert(Simpiens.Simulation.Places.BuildingTable.Get(Simpiens.Simulation.Places.BuildingKind.TavernHall).CanHost(StationKind.Kitchen)
                && Simpiens.Simulation.Places.BuildingTable.Get(Simpiens.Simulation.Places.BuildingKind.TavernHall).CanHost(StationKind.BrewBarrel), "The tavern hall hosts the kitchen and the barrel.");
        }

        private void ValidateWhatReadsThem()
        {
            var tuning = EconomyTuning.Default.Workshops;
            foreach (var row in StationTable.All)
            {
                Assert(WorkshopRules.StationName(row.Kind) == row.Word, $"{row.Kind}: the rules' word is its row's.");
                ushort expected = row.Cost switch
                {
                    StationCost.Yard => tuning.DrillYardCost,
                    StationCost.Bar => tuning.BarCost,
                    StationCost.Barrel => tuning.BarrelCost,
                    StationCost.Kitchen => tuning.KitchenCost,
                    StationCost.Dummy => tuning.DummyCost,
                    _ => tuning.ConstructionCost,
                };
                Assert(tuning.CostOf(row.Kind) == expected, $"{row.Kind}: costs its line ({tuning.CostOf(row.Kind)}g).");
            }
        }

        private static string Kebab(string name)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsUpper(name[i]) && i > 0) text.Append('-');
                text.Append(char.ToLowerInvariant(name[i]));
            }
            return text.ToString();
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[StationsValidator] FAILED: " + message);
        }
    }
}
