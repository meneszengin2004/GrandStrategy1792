namespace GrandStrategy.Sim.Core.Rng;

/// <summary>
/// Alt sistemlerin birbirinin rastgele dizisini bozmaması için ayrılmış RNG akışları.
/// </summary>
public sealed class SimRngBank
{
    public Pcg32 Economy;
    public Pcg32 Politics;
    public Pcg32 Military;
    public Pcg32 Events;

    public SimRngBank(ulong masterSeed)
    {
        Economy = new Pcg32(masterSeed, stream: 1);
        Politics = new Pcg32(masterSeed, stream: 2);
        Military = new Pcg32(masterSeed, stream: 3);
        Events = new Pcg32(masterSeed, stream: 4);
    }
}
