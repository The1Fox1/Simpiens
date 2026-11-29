namespace Simpiens.Simulation.Economy
{
    /// <summary>
    /// A business's numbers (Epic PLACES plan 3, B.3, D4), in the session's economy: the seed its till starts with, a faucet the ledger
    /// names (<see cref="Simpiens.Simulation.Places.BusinessService.SeedFaucetName"/>): its reserve and its fit-out, the kitchen's and the
    /// barrel's prices (S.3, D6); and the reserve its owner leaves in the till when it takes the day's takings at the end of its hours: a
    /// few days' wages and a restock.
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

        public BusinessTuning(ushort tillSeed, ushort reserve, byte inputMarginPercent = 0)
        {
            TillSeed = tillSeed;
            Reserve = reserve;
            InputMarginPercent = inputMarginPercent;
        }

        public static BusinessTuning Default => new BusinessTuning(tillSeed: 400, reserve: 120, inputMarginPercent: 0);
    }
}
