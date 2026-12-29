using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Diplomacy;

/// <summary>
/// Soyut savaş çözümü: aylık güç oranı savaş skorunu kaydırır ve kayıp verdirir.
/// Cephe/ordu birimi ve toprak ilhakı henüz yoktur.
/// </summary>
public static class WarSystem
{
    private static readonly Fixed64 Limit = Fixed64.FromInt(100);

    public static long Strength(SimState s, IEnumerable<int> side)
    {
        long total = 0;
        foreach (int id in side)
        {
            if (!s.Countries.TryGetValue(id, out var c)) continue;
            var quality = Fixed64.FromBasisPoints(6000) + c.Literacy * Fixed64.FromBasisPoints(8000);
            var morale = Fixed64.FromBasisPoints(7000) + c.Stability * Fixed64.FromBasisPoints(3000);
            // Bağlı devletler savaşa gücünün yarısıyla katkı verir.
            long soldiers = c.IsSubject ? c.Soldiers / 2 : c.Soldiers;
            total += (Fixed64.FromInt(soldiers) * quality * morale).ToIntTruncated();
        }
        return total;
    }

    public static void MonthlyTick(SimState s)
    {
        foreach (var war in s.Diplomacy.Wars.ToList())
        {
            if (!s.Diplomacy.Wars.Contains(war)) continue;
            long a = Strength(s, war.Attackers);
            long d = Strength(s, war.Defenders);
            if (a + d == 0) continue;

            var edge = Fixed64.FromRatio(a - d, a + d);
            var luck = Fixed64.FromInt((long)s.Rng.Military.NextBounded(9) - 4);
            war.Score = Fixed64.Clamp(war.Score + edge * Fixed64.FromInt(14) + luck, -Limit, Limit);

            Casualties(s, war.Attackers, Fixed64.FromRatio(d, a + d));
            Casualties(s, war.Defenders, Fixed64.FromRatio(a, a + d));

            EndIfDecided(s, war);
        }
    }

    private static void Casualties(SimState s, IEnumerable<int> side, Fixed64 enemyShare)
    {
        foreach (int id in side)
            if (s.Countries.TryGetValue(id, out var c))
                c.Soldiers -= (Fixed64.FromInt(c.Soldiers) * enemyShare * Fixed64.FromBasisPoints(300)).ToIntTruncated();
    }

    private static void EndIfDecided(SimState s, War war)
    {
        bool decisive = war.Score >= Limit || war.Score <= -Limit;
        bool playerLeads = war.AttackerLeader == s.PlayerCountryId || war.DefenderLeader == s.PlayerCountryId;
        bool exhausted = s.CurrentDate.DayIndex - war.StartDay > 3 * 365 && !playerLeads;
        bool aiCanSettle = !playerLeads
                           && (war.Score >= Fixed64.FromInt(70) || war.Score <= Fixed64.FromInt(-70));
        if (!decisive && !exhausted && !aiCanSettle) return;

        int winner = war.Score >= Fixed64.Zero ? war.AttackerLeader : war.DefenderLeader;
        var term = war.ScoreFor(winner) >= Fixed64.FromInt(40) ? PeaceTerm.Reparations : PeaceTerm.WhitePeace;
        DiplomacyRules.MakePeace(s, winner, war, term);
    }
}
