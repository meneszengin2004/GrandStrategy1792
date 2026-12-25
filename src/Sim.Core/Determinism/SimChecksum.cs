using System.Text;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Determinism;

/// <summary>
/// SimState için hızlı, platformdan bağımsız 64-bit determinizm özeti (FNV-1a 64-bit tabanlı).
/// İleride System.IO.Hashing.XxHash64 ile doğrudan değiştirilebilir.
/// </summary>
public static class SimChecksum
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    public static ulong Compute(SimState state)
    {
        ulong hash = OffsetBasis;
        Mix(ref hash, state.MasterSeed);
        Mix(ref hash, (ulong)state.CurrentDate.DayIndex);
        Mix(ref hash, state.CampaignFinished ? 1UL : 0UL);
        Mix(ref hash, state.Rng.Economy.State);
        Mix(ref hash, state.Rng.Politics.State);
        Mix(ref hash, state.Rng.Military.State);
        Mix(ref hash, state.Rng.Events.State);

        foreach (var (_, c) in state.Countries)
        {
            Mix(ref hash, (ulong)c.Id.Value);
            MixString(ref hash, c.Tag);
            Mix(ref hash, (ulong)c.Regime);
            Mix(ref hash, unchecked((ulong)c.Treasury.Raw));
            Mix(ref hash, unchecked((ulong)c.TaxRate.Raw));
            Mix(ref hash, unchecked((ulong)c.Stability.Raw));
            Mix(ref hash, unchecked((ulong)c.Population));
            Mix(ref hash, c.IsTransitionEraActive ? 1UL : 0UL);
        }

        return hash;
    }

    private static void Mix(ref ulong hash, ulong value)
    {
        for (int i = 0; i < 8; i++)
        {
            hash ^= (value >> (i * 8)) & 0xFFUL;
            hash *= Prime;
        }
    }

    private static void MixString(ref ulong hash, string value)
    {
        foreach (byte b in Encoding.UTF8.GetBytes(value))
        {
            hash ^= b;
            hash *= Prime;
        }
    }
}
