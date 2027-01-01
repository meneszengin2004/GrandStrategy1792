namespace GrandStrategy.Sim.Core.Governance;

/// <summary>
/// Grand Strategy 1792 özgün Üçlü Meşruiyet Dengesi (Denklem 5.1).
/// </summary>
public readonly record struct LegitimacyTriad(
    Fixed64 DynastyOrConstitution, // H: 0..100
    Fixed64 InstitutionalCapacity, // K: 0..100 (eski "Devlet Otoritesi")
    Fixed64 ProvincialConsent      // R: 0..100
)
{
    public Fixed64 ComputeComposite(
        Fixed64 weightDynasty,
        Fixed64 weightCapacity,
        Fixed64 weightConsent,
        Fixed64 crisisPenalty)
    {
        var weighted = (weightDynasty * DynastyOrConstitution)
                     + (weightCapacity * InstitutionalCapacity)
                     + (weightConsent * ProvincialConsent);
        return Fixed64.Clamp(weighted - crisisPenalty, Fixed64.Zero, Fixed64.Hundred);
    }

    public bool IsBelowStabilityThreshold(Fixed64 threshold) =>
        DynastyOrConstitution < threshold ||
        InstitutionalCapacity < threshold ||
        ProvincialConsent < threshold;
}
