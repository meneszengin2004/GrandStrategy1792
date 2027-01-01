namespace GrandStrategy.Sim.Core.Governance;

public sealed class InstitutionRecord
{
    public InstitutionType Type { get; init; }
    public int CurrentLevel { get; set; } = 1;       // 1..5
    public int TargetLevel { get; set; } = 1;        // 1..5
    public int TransitionMonthsLeft { get; set; } = 0;
    public Fixed64 MonthlyUpkeep { get; set; } = Fixed64.FromInt(10);
    public Fixed64 CapacityCost { get; set; } = Fixed64.FromInt(5);
}
