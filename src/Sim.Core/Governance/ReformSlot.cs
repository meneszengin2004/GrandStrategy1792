namespace GrandStrategy.Sim.Core.Governance;

public sealed class ReformSlot
{
    public int SlotIndex { get; init; }
    public required string LawCategory { get; init; }
    public required string TargetLawId { get; init; }
    public ReformStage Stage { get; set; } = ReformStage.Draft;
    public int ProgressPercent { get; set; } = 0;   // 0..100
    public int MonthsElapsed { get; set; } = 0;
    public bool HasActiveEvent { get; set; } = false;
    public string? PendingEventId { get; set; }
    public int ConcessionBonusPercent { get; set; } = 0;
}
