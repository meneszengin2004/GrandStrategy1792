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
            Mix(ref hash, (ulong)c.Mobilization);
            Mix(ref hash, unchecked((ulong)c.Soldiers));
            Mix(ref hash, (ulong)c.OverlordId);
        }

        foreach (var (pid, p) in state.Provinces)
        {
            Mix(ref hash, (ulong)pid);
            Mix(ref hash, (ulong)p.OwnerId);
            Mix(ref hash, unchecked((ulong)p.Population));
            Mix(ref hash, (ulong)p.Development);
        }

        Mix(ref hash, (ulong)state.PlayerCountryId);
        foreach (var (key, value) in state.Diplomacy.Relations)
        {
            Mix(ref hash, (ulong)key);
            Mix(ref hash, unchecked((ulong)value));
        }
        foreach (var key in state.Diplomacy.Alliances) Mix(ref hash, (ulong)key);
        foreach (var key in state.Diplomacy.TradeAgreements) Mix(ref hash, (ulong)key);
        foreach (var (key, until) in state.Diplomacy.Truces)
        {
            Mix(ref hash, (ulong)key);
            Mix(ref hash, (ulong)until);
        }
        foreach (var war in state.Diplomacy.Wars)
        {
            Mix(ref hash, (ulong)war.Id);
            Mix(ref hash, unchecked((ulong)war.Score.Raw));
            foreach (int id in war.Attackers) Mix(ref hash, (ulong)id);
            foreach (int id in war.Defenders) Mix(ref hash, (ulong)id);
        }
        foreach (var price in state.Market.Prices) Mix(ref hash, unchecked((ulong)price.Raw));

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
