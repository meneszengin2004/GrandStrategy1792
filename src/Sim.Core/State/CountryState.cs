using GrandStrategy.Sim.Core.Math;

namespace GrandStrategy.Sim.Core.State;

public sealed class CountryState
{
    public required CountryId Id { get; init; }
    public required string Tag { get; init; }
    public required string DisplayName { get; set; }
    public required PlayabilityTier Tier { get; init; }
    public required RegimeType Regime { get; set; }

    /// <summary>Hükümet sekmesindeki Devlet Başkanı (örn. Padişah).</summary>
    public required LeaderState HeadOfState { get; set; }

    /// <summary>Hükümet sekmesindeki Yürütme Başı (örn. Sadrazam).</summary>
    public required LeaderState HeadOfGovernment { get; set; }

    public Fixed64 Treasury { get; set; }
    public Fixed64 TaxRate { get; set; } // 0.0000 - 1.0000
    public Fixed64 DailyIncome { get; set; }
    public Fixed64 DailyExpense { get; set; }
    public Fixed64 Literacy { get; set; } // 0.0000 - 1.0000
    public Fixed64 Stability { get; set; } // 0.0000 - 1.0000
    public long Population { get; set; }
    public bool IsTransitionEraActive { get; set; }

    public void RefreshTitles()
    {
        var (hosTitle, hogTitle) = GovernmentTitles.Resolve(Tag, Regime);
        HeadOfState.Title = hosTitle;
        HeadOfGovernment.Title = hogTitle;
    }
}
