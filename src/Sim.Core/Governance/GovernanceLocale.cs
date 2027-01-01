using System.Collections.Generic;

namespace GrandStrategy.Sim.Core.Governance;

public sealed class GovernanceLocale
{
    public required string CountryCode { get; init; }
    public RegimeType RegimeType { get; init; }
    public bool MergeExecutiveCards { get; init; } = false;
    public string VisualTheme { get; init; } = "obsidian_bronze";
    public string CultureAttirePack { get; init; } = "ottoman_1792";
    public string CapitalFocus { get; init; } = string.Empty;
    public string ProvinceLabelSingular { get; init; } = "Eyalet";
    public Dictionary<string, string> Tabs { get; init; } = new();
    public Dictionary<string, string> ExecutiveTitles { get; init; } = new();
    public List<CabinetSeatDef> CabinetSeats { get; init; } = new();
}

public sealed class CabinetSeatDef
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? Duty { get; init; }
    public string? DefaultHolderKey { get; init; }
    public string? ReserveCandidateKey { get; init; }
}
