using System.Collections.Generic;
using GrandStrategy.Sim.Core.Governance;

namespace GrandStrategy.GodotBridge.Governance;

/// <summary>Godot 4 UI katmanının yalnızca okuyabildiği güvenli snapshot DTO.</summary>
public sealed record GovernanceSnapshot(
    string CountryCode,
    RegimeType Regime,
    bool MergeExecutiveCards,
    double LegitimacyDynasty,
    double LegitimacyCapacity,
    double LegitimacyConsent,
    double LegitimacyComposite,
    int Stability,
    int CrisisMeter,
    CrisisType ActiveCrisis,
    IReadOnlyList<CabinetSlotSnapshot> Cabinet,
    IReadOnlyList<FactionSnapshot> Factions,
    IReadOnlyList<ReformSnapshot> ActiveReforms
);

public sealed record CabinetSlotSnapshot(
    string SeatId,
    string SeatTitle,
    bool IsVacant,
    string? HolderName,
    int? HolderAdmin,
    int? HolderLoyalty,
    int? PortraitSeed
);

public sealed record FactionSnapshot(
    string Id,
    string Name,
    double CloutPercent,
    int Satisfaction,
    int Radicalism,
    bool InGovernment
);

public sealed record ReformSnapshot(
    int SlotIndex,
    string LawCategory,
    string TargetLawId,
    ReformStage Stage,
    int ProgressPercent
);
