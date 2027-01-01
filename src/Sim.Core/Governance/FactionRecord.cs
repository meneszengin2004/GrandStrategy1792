using System.Collections.Generic;

namespace GrandStrategy.Sim.Core.Governance;

public sealed class FactionRecord
{
    public required string Id { get; init; }
    public required string DisplayName { get; set; }
    public Guid? LeaderId { get; set; }

    public Fixed64 CloutPercent { get; set; }      // N_z: 0..100
    public int Satisfaction { get; set; }          // S_z: -100..+100
    public int Radicalism { get; set; }            // 0..100
    public bool InGovernment { get; set; }

    public List<string> SupportedLaws { get; init; } = new();
    public List<string> OpposedLaws { get; init; } = new();

    /// <summary>Denklem 5.2: Zümre Baskı Endeksi.</summary>
    public Fixed64 ComputePressure(Fixed64 leaderRadicalFactor)
    {
        var satTerm = Fixed64.One - Fixed64.FromInt(Satisfaction) / Fixed64.Hundred;
        var leadTerm = Fixed64.One + (Fixed64.FromBasisPoints(3500) * leaderRadicalFactor);
        return CloutPercent * satTerm * leadTerm;
    }
}
