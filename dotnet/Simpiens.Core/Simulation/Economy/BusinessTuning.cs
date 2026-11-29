namespace Simpiens.Simulation.Economy
{
    /// <summary>
    /// A business's numbers (Epic PLACES plan 3, B.3, D4), in the session's economy: the seed its till starts with, a faucet the ledger
    /// names (<see cref="Simpiens.Simulation.Places.BusinessService.SeedFaucetName"/>), and the reserve its owner leaves in the till when it
    /// takes the day's takings at the end of its hours: a few caravan visits' wages and a restock.
    /// </summary>
    public readonly struct BusinessTuning
    {
        public readonly ushort TillSeed;
        public readonly ushort Reserve;

        public BusinessTuning(ushort tillSeed, ushort reserve)
        {
            TillSeed = tillSeed;
            Reserve = reserve;
        }

        public static BusinessTuning Default => new BusinessTuning(tillSeed: 150, reserve: 120);
    }
}
