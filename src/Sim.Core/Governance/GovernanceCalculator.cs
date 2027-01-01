using System;
using System.Linq;

namespace GrandStrategy.Sim.Core.Governance;

public static class GovernanceCalculator
{
    /// <summary>Denklem 5.3: AylÄ±k Reform Ä°lerleme OlasÄ±lÄ±ÄŸÄ± (0.10..0.92).</summary>
    public static Fixed64 ComputeReformChance(
        Fixed64 institutionalCapacity,
        Fixed64 supportClout,
        Fixed64 opposeClout,
        ReformStage stage,
        int concessionBonusPercent)
    {
        var baseChance = Fixed64.FromBasisPoints(3000); // 0.30
        var capTerm = Fixed64.FromBasisPoints(60) * institutionalCapacity;   // 0.006 * K
        var supTerm = Fixed64.FromBasisPoints(40) * supportClout;            // 0.004 * N_destek
        var oppTerm = Fixed64.FromBasisPoints(50) * opposeClout;             // 0.005 * N_karÅŸÄ±t
        var stagePen = stage == ReformStage.ProvincialResistance ? Fixed64.FromBasisPoints(1200) : Fixed64.Zero;
        var bonus = Fixed64.FromPercent(concessionBonusPercent);

        return Fixed64.Clamp(
            baseChance + capTerm + supTerm - oppTerm - stagePen + bonus,
            Fixed64.FromBasisPoints(1000),
            Fixed64.FromBasisPoints(9200));
    }

    /// <summary>Denklem 5.4: TaÅŸradan Merkeze UlaÅŸan GerÃ§ek Vergi.</summary>
    public static Fixed64 ComputeRealTax(
        Fixed64 grossTax,
        Fixed64 autonomyRatio,   // 0..1
        int governorAdmin,       // 0..10
        Fixed64 corruptionRatio) // 0..1
    {
        var autFactor = Fixed64.One - (Fixed64.FromBasisPoints(6500) * autonomyRatio);
        var govFactor = Fixed64.FromBasisPoints(7500) + (Fixed64.FromBasisPoints(500) * Fixed64.FromInt(governorAdmin));
        var corFactor = Fixed64.One - (Fixed64.FromBasisPoints(3000) * corruptionRatio);
        return Fixed64.Clamp(grossTax * autFactor * govFactor * corFactor, Fixed64.Zero, grossTax);
    }

    /// <summary>Deterministik aylÄ±k tick (50+ devletli senaryo iÃ§in &lt; 1.2 ms hedef).</summary>
    public static void RunMonthlyTick(GovernanceState state)
    {
        // A. Kurum geÃ§iÅŸleri
        foreach (var inst in state.Institutions.Values)
        {
            if (inst.TransitionMonthsLeft > 0)
            {
                inst.TransitionMonthsLeft--;
                if (inst.TransitionMonthsLeft == 0)
                    inst.CurrentLevel = inst.TargetLevel;
            }
        }

        // B. Kriz deÄŸerlendirmesi
        var hostileClout = state.Factions.Values
            .Where(f => f.Satisfaction <= -50)
            .Sum(f => f.CloutPercent.ToIntTruncated());

        if (hostileClout >= 18)
        {
            state.CrisisMeter = System.Math.Clamp(state.CrisisMeter + 4, 0, 100);
            if (state.CrisisMeter >= 75 && state.ActiveCrisis == CrisisType.None)
                state.ActiveCrisis = CrisisType.MilitaryRevolt;
        }
        else if (state.CrisisMeter > 0)
        {
            state.CrisisMeter = System.Math.Max(0, state.CrisisMeter - 2);
            if (state.CrisisMeter < 40)
                state.ActiveCrisis = CrisisType.None;
        }

        // C. Aktif reform ilerleyiÅŸi (deterministik basit LCG)
        for (int i = state.ActiveReforms.Count - 1; i >= 0; i--)
        {
            var r = state.ActiveReforms[i];
            r.MonthsElapsed++;

            state.RandomSeed = unchecked(state.RandomSeed * 1664525 + 1013904223);
            int roll = (int)((uint)state.RandomSeed % 100);

            var chance = ComputeReformChance(
                state.Legitimacy.InstitutionalCapacity,
                Fixed64.FromInt(20),
                Fixed64.FromInt(15),
                r.Stage,
                r.ConcessionBonusPercent);

            if (roll < (chance * Fixed64.Hundred).ToIntTruncated())
                r.ProgressPercent = System.Math.Min(100, r.ProgressPercent + 34);

            if (r.ProgressPercent >= 100)
            {
                if (r.Stage == ReformStage.Institutionalized)
                {
                    state.ActiveLaws[r.LawCategory] = r.TargetLawId;
                    state.ActiveReforms.RemoveAt(i);
                }
                else
                {
                    r.Stage++;
                    r.ProgressPercent = 0;
                }
            }
        }
    }
}
