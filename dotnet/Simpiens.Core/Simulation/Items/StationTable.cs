using System;

namespace Simpiens.Simulation.Items
{
    /// <summary>What a station costs to build, as a line of the session's <c>WorkshopTuning</c>: the numbers live there.</summary>
    public enum StationCost : byte
    {
        /// <summary>The workshop row's price (<c>WorkshopTuning.ConstructionCost</c>).</summary>
        Workshop = 0,
        /// <summary>The drill yard's (<c>WorkshopTuning.DrillYardCost</c>).</summary>
        Yard = 1,
        /// <summary>The bar's (<c>WorkshopTuning.BarCost</c>; the tavern's, Epic LIFE-1 plan 2, T.3).</summary>
        Bar = 2,
        /// <summary>The brew barrel's (<c>WorkshopTuning.BarrelCost</c>, Epic PLACES plan 2, T.4).</summary>
        Barrel = 3,
        /// <summary>The kitchen's (<c>WorkshopTuning.KitchenCost</c>, Epic PLACES plan 2, T.5).</summary>
        Kitchen = 4,
        /// <summary>A training dummy's (<c>WorkshopTuning.DummyCost</c>, Epic PLACES plan 4, Y.1, D8).</summary>
        Dummy = 5,
    }

    /// <summary>
    /// What work a station is for (Epic PLACES plan 2, T.1, D2; the epic's A3 and F1): a station is a fixture where a crawler
    /// works, and its kind says which work.
    /// </summary>
    public enum StationWork : byte
    {
        /// <summary>It makes things to order from its recipes (<see cref="RecipeBook"/>): the forge, the still.</summary>
        Craft = 1,
        /// <summary>It keeps a venue open while it is kept (the bar): no recipes, no orders.</summary>
        Serve = 2,
        /// <summary>Guild members practise there in their free hours (the drill yard): no recipes, no worker.</summary>
        Practise = 3,
    }

    /// <summary>Who works a station (Epic PLACES plan 2, T.1, D2).</summary>
    public enum StationWorker : byte
    {
        /// <summary>Nobody is hired: the drill yard, or a craft station that works by itself (the brew barrel, D5).</summary>
        None = 0,
        /// <summary>An artisan the player hires, on the shifts the player sets.</summary>
        Artisan = 1,
    }

    /// <summary>
    /// One station kind's row (Epic LIFE-1 plan 2, T.1, D17; the epic's A4, "every new system is a table"): its words, what it
    /// is for, the work it does and who does it (Epic PLACES plan 2, D2), its build cost's line, and its art key (the kind's
    /// name in kebab case, as an item's). Code asks the row, never the kind.
    /// </summary>
    public sealed class StationKindDefinition
    {
        public StationKindDefinition(StationKind kind, string word, string title, string description, StationWork work, StationWorker worker, StationCost cost, string artKey,
            byte crew = 1, string handWord = null)
        {
            HandWord = handWord ?? string.Empty;
            Crew = worker == StationWorker.Artisan ? crew : (byte)0;
            Kind = kind;
            Word = word;
            Title = title;
            Description = description;
            Work = work;
            Worker = worker;
            Cost = cost;
            ArtKey = artKey;
        }

        public StationKind Kind { get; }

        /// <summary>The player's word inside a line: "forge", "drill yard".</summary>
        public string Word { get; }

        /// <summary>Its title: "Forge", "Alchemy Still".</summary>
        public string Title { get; }

        /// <summary>What it is for, in a line for the station window.</summary>
        public string Description { get; }

        /// <summary>What work it is for: craft (to order, from recipes), serve or practise.</summary>
        public StationWork Work { get; }

        /// <summary>Who works it: an artisan the player hires, or nobody.</summary>
        public StationWorker Worker { get; }

        public StationCost Cost { get; }

        /// <summary>
        /// How many hands it takes on their contracts (Epic PLACES plan 3, S.1, D7): one at a forge, two at the bar (its keeper and its
        /// server); none where nobody works.
        /// </summary>
        public byte Crew { get; }

        /// <summary>A hand at it in the player's words (Epic PLACES plan 3, L.1, D12): "server", "cook"; empty where nobody works.</summary>
        public string HandWord { get; }

        /// <summary>Its art key's last part: the built station is drawn as "prop/" and this.</summary>
        public string ArtKey { get; }

        public override string ToString() => Kind.ToString();
    }

    /// <summary>
    /// The station kinds, as a table (Epic LIFE-1 plan 2, T.1, D17; finding F13: six places switched on a station's kind).
    /// Static and immutable, as the item catalogue is. A new kind is a <see cref="StationKind"/> value and a row here (AGENTS.md,
    /// "Adding a station kind"), its sites on the map, and its art.
    /// </summary>
    public static class StationTable
    {
        private static readonly StationKindDefinition Unknown = new StationKindDefinition(StationKind.None, "station", "Station", "A station worked by an artisan you hire.",
            StationWork.Craft, StationWorker.Artisan, StationCost.Workshop, "station-plot");

        private static readonly StationKindDefinition[] ById = Build();

        private static StationKindDefinition[] Build()
        {
            var rows = new[]
            {
                new StationKindDefinition(StationKind.Forge, "forge", "Forge", "Iron ore into tools and gear, worked by an artisan you hire.",
                    StationWork.Craft, StationWorker.Artisan, StationCost.Workshop, "forge", handWord: "smith"),
                new StationKindDefinition(StationKind.Still, "still", "Alchemy Still", "Herbs into draughts, worked by an artisan you hire.",
                    StationWork.Craft, StationWorker.Artisan, StationCost.Workshop, "still", handWord: "distiller"),
                new StationKindDefinition(StationKind.DrillYard, "drill yard", "Drill Yard", "Where guild members drill in their free hours: no artisan, no orders.",
                    StationWork.Practise, StationWorker.None, StationCost.Yard, "drill-yard"),
                new StationKindDefinition(StationKind.Bar, "bar", "Bar", "Ale, stew and dice for the evening, served by a keeper you hire on the hours you set.",
                    StationWork.Serve, StationWorker.Artisan, StationCost.Bar, "bar", crew: 2, handWord: "server"),
                new StationKindDefinition(StationKind.Kitchen, "kitchen", "Kitchen", "Rations and herbs into stew, cooked by a cook you hire.",
                    StationWork.Craft, StationWorker.Artisan, StationCost.Kitchen, "kitchen", handWord: "cook"),
                new StationKindDefinition(StationKind.BrewBarrel, "brew barrel", "Brew Barrel", "Herbs into ale over a long ferment: nobody works it, you only order it.",
                    StationWork.Craft, StationWorker.None, StationCost.Barrel, "brew-barrel"),
                new StationKindDefinition(StationKind.TrainingDummy, "dummy", "Training Dummy", "A straw-bound post in the yard: one guild member drills at it at a time, no artisan, no orders.",
                    StationWork.Practise, StationWorker.None, StationCost.Dummy, "training-dummy"),
            };
            int capacity = 0;
            foreach (var row in rows) capacity = Math.Max(capacity, (int)row.Kind + 1);
            var byId = new StationKindDefinition[capacity];
            foreach (var row in rows)
            {
                if (row.Kind == StationKind.None) throw new ArgumentException("A station row needs a kind.");
                if (byId[(int)row.Kind] != null) throw new ArgumentException($"Two rows for {row.Kind}.");
                byId[(int)row.Kind] = row;
            }
            return byId;
        }

        /// <summary>The row of <paramref name="kind"/>; a plain station's words for a kind with no row.</summary>
        public static StationKindDefinition Get(StationKind kind) => (int)kind < ById.Length && ById[(int)kind] != null ? ById[(int)kind] : Unknown;

        /// <summary>Every row, in kind order.</summary>
        public static System.Collections.Generic.IReadOnlyList<StationKindDefinition> All { get; } = Array.FindAll(ById, r => r != null);
    }
}
