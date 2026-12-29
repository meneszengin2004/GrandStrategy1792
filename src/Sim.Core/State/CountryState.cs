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

    // --- Oynanış (ordu, bağlılık, aylık bütçe dökümü) ---
    public MobilizationLevel Mobilization { get; set; } = MobilizationLevel.Peace;
    public long Soldiers { get; set; }
    public int OverlordId { get; set; } // 0 = bağımsız
    public SubjectKind SubjectKind { get; set; } = SubjectKind.None;
    public Fixed64 MonthlyGdp { get; set; }
    public BudgetBreakdown Budget { get; set; }

    public bool IsSubject => OverlordId != 0;

    public void RefreshTitles()
    {
        var (hosTitle, hogTitle) = GovernmentTitles.Resolve(Tag, Regime);
        HeadOfState.Title = hosTitle;
        HeadOfGovernment.Title = hogTitle;
    }
}

public enum MobilizationLevel
{
    Peace,
    Reinforced,
    War
}

public enum SubjectKind
{
    None,
    Vassal,
    Colony,
    PersonalUnion
}

/// <summary>Son hesaplanan aylık gelir/gider kalemleri.</summary>
public readonly record struct BudgetBreakdown(
    Fixed64 Taxes,
    Fixed64 Trade,
    Fixed64 TributeReceived,
    Fixed64 Administration,
    Fixed64 Army,
    Fixed64 TributePaid)
{
    public Fixed64 Income => Taxes + Trade + TributeReceived;
    public Fixed64 Expense => Administration + Army + TributePaid;
    public Fixed64 Balance => Income - Expense;
}
