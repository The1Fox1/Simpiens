namespace Simpiens.Simulation.Economy
{
    /// <summary>
    /// A business's numbers (Epic PLACES plan 3, B.3, D4), in the session's economy: the seed its till starts with, a faucet the ledger
    /// names (<see cref="Simpiens.Simulation.Places.BusinessService.SeedFaucetName"/>): its reserve and its fit-out, the kitchen's and the
    /// barrel's prices (S.3, D6); and the reserve its owner leaves in the till when it takes the day's takings at the end of its hours: a
    /// few days' wages and a restock (90g: three days of two hands' wages at a closing, about 36g, and a visit's restock of the menu,
    /// 56g; at 120g no takings were ever taken in four days on four seeds).
    /// </summary>
    public readonly struct BusinessTuning
    {
        public readonly ushort TillSeed;
        public readonly ushort Reserve;

        /// <summary>
        /// What the owner pays the stall over its buy price for an input the stall only buys (herbs; Epic PLACES plan 3, B.4, D5), in
        /// percent. 0 by default, the stall's own cost: with a margin the hall's makes cost more than they sell for (finding F7).
        /// </summary>
        public readonly byte InputMarginPercent;

        /// <summary>How long a patron waits, seated, for its order, in game minutes (Epic PLACES plan 3, V.1, D8), before it gives up.</summary>
        public readonly byte PatienceMinutes;

        public BusinessTuning(ushort tillSeed, ushort reserve, byte inputMarginPercent = 0, byte patienceMinutes = 20)
        {
            TillSeed = tillSeed;
            Reserve = reserve;
            InputMarginPercent = inputMarginPercent;
            PatienceMinutes = patienceMinutes;
        }

        public static BusinessTuning Default => new BusinessTuning(tillSeed: 400, reserve: 90, inputMarginPercent: 0);
    }
}
