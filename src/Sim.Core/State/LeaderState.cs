using GrandStrategy.Sim.Core.Math;

namespace GrandStrategy.Sim.Core.State;

public sealed class LeaderState
{
    public required string Id { get; init; }
    public required string DisplayName { get; set; }
    public required string Title { get; set; }
    public int BirthYear { get; init; }
    public Fixed64 AdministrativeSkill { get; set; }
    public Fixed64 ReformInclination { get; set; }
    public Fixed64 Legitimacy { get; set; }
}
