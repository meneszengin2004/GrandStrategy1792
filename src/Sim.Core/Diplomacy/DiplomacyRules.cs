using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Diplomacy;

public enum PeaceTerm
{
    WhitePeace,
    Reparations,
    Vassalize
}

/// <summary>Teklif kabul puanları, savaş ilanı koşulları ve savaş/barış uygulaması.</summary>
public static class DiplomacyRules
{
    public const int TruceDays = 5 * 365;
    public const int VassalizeMaxProvinces = 2;

    /// <summary>Kabul puanı: 0 ve üstü ise karşı taraf kabul eder.</summary>
    public static int AllianceAcceptance(SimState s, int from, int to)
    {
        int score = s.Diplomacy.Relation(from, to) - 60;
        foreach (var w in s.Diplomacy.Wars)
        {
            foreach (var (id, _) in s.Countries)
            {
                if (w.AreEnemies(from, id) && w.AreEnemies(to, id)) return score + 40; // ortak düşman
            }
        }
        if (s.Diplomacy.IsAtWar(from)) score -= 40; // savaşa sürüklenmek istemez
        return score;
    }

    public static int TradeAcceptance(SimState s, int from, int to) => s.Diplomacy.Relation(from, to) - 10;

    public static bool SharesBorder(SimState s, int a, int b)
    {
        foreach (var p in s.ProvincesOf(a))
            foreach (int n in p.Neighbors)
                if (s.Provinces.TryGetValue(n, out var q) && q.OwnerId == b)
                    return true;
        return false;
    }

    private static bool HasCoast(SimState s, int id)
    {
        foreach (var p in s.ProvincesOf(id))
            if (p.IsCoastal) return true;
        return false;
    }

    /// <summary>Ülkenin kendisi ve (varsa) tüm bağlıları.</summary>
    private static IEnumerable<int> Realm(SimState s, int id)
    {
        yield return id;
        foreach (var (other, c) in s.Countries)
            if (c.OverlordId == id)
                yield return other;
    }

    /// <summary>Bağlı devlete saldırmak efendisine savaş açmaktır.</summary>
    public static int ResolveTarget(SimState s, int target) =>
        s.Countries.TryGetValue(target, out var c) && c.IsSubject ? c.OverlordId : target;

    public static bool CanDeclareWar(SimState s, int attacker, int target, out string? reason)
    {
        reason = null;
        if (!s.Countries.TryGetValue(attacker, out var a) || !s.Countries.ContainsKey(target))
            reason = "Ülke bulunamadı.";
        else if (a.IsSubject)
            reason = "Bağlı devletler savaş ilan edemez.";
        else
        {
            int defender = ResolveTarget(s, target);
            var d = s.Diplomacy;
            if (defender == attacker) reason = "Kendi devletinize savaş açamazsınız.";
            else if (d.Allied(attacker, defender)) reason = "Önce ittifakı bozmalısınız.";
            else if (d.HasTruce(attacker, defender, s.CurrentDate.DayIndex)) reason = "Ateşkes sürüyor.";
            else if (d.WarBetween(attacker, defender) != null) reason = "Zaten savaştasınız.";
            else if (!SharesBorder(s, attacker, target) && !(HasCoast(s, attacker) && HasCoast(s, target)))
                reason = "Kara sınırı yok ve denizden ulaşılamıyor.";
        }
        return reason == null;
    }

    public static War DeclareWar(SimState s, int attacker, int target)
    {
        int defender = ResolveTarget(s, target);
        var d = s.Diplomacy;
        var war = new War
        {
            Id = d.NextWarId++,
            AttackerLeader = attacker,
            DefenderLeader = defender,
            StartDay = s.CurrentDate.DayIndex
        };
        foreach (int id in Realm(s, attacker)) war.Attackers.Add(id);
        foreach (int id in Realm(s, defender)) war.Defenders.Add(id);

        // Savunanın müttefikleri savaşa katılır (saldıranla da müttefik olanlar hariç).
        foreach (var (id, c) in s.Countries)
        {
            if (c.IsSubject || id == attacker || id == defender) continue;
            if (!d.Allied(id, defender) || d.Allied(id, attacker) || d.HasTruce(id, attacker, s.CurrentDate.DayIndex))
                continue;
            foreach (int member in Realm(s, id))
                if (!war.Attackers.Contains(member))
                    war.Defenders.Add(member);
        }

        foreach (int x in war.Attackers)
        {
            foreach (int y in war.Defenders)
            {
                long key = DiplomacyState.Key(x, y);
                d.Alliances.Remove(key);
                d.TradeAgreements.Remove(key);
            }
        }
        d.AddRelation(attacker, defender, -100);
        d.Wars.Add(war);
        s.Countries[attacker].Mobilization = MobilizationLevel.War;
        s.AddNews($"SAVAŞ: {s.Countries[attacker].DisplayName}, {s.Countries[defender].DisplayName} devletine savaş ilan etti.");
        return war;
    }

    /// <summary>Barış teklifini yapan taraf yalnızca savaş liderlerinden biri olabilir.</summary>
    public static bool CanMakePeace(SimState s, int proposer, War war, PeaceTerm term, out string? reason)
    {
        reason = null;
        if (proposer != war.AttackerLeader && proposer != war.DefenderLeader)
        {
            reason = "Barışı yalnızca savaş liderleri görüşebilir.";
            return false;
        }

        int other = proposer == war.AttackerLeader ? war.DefenderLeader : war.AttackerLeader;
        var mine = war.ScoreFor(proposer);
        switch (term)
        {
            case PeaceTerm.WhitePeace:
                // Karşı taraf belirgin üstünse beyaz barışa yanaşmaz.
                if (mine < Fixed64.FromInt(-15) || (mine > Fixed64.FromInt(20) && s.CurrentDate.DayIndex - war.StartDay < 180))
                    reason = "Karşı taraf beyaz barışı kabul etmiyor.";
                break;
            case PeaceTerm.Reparations:
                if (mine < Fixed64.FromInt(40)) reason = "Savaş skoru en az +40 olmalı.";
                break;
            case PeaceTerm.Vassalize:
                if (mine < Fixed64.FromInt(80)) reason = "Savaş skoru en az +80 olmalı.";
                else if (s.ProvincesOf(other).Count() > VassalizeMaxProvinces)
                    reason = "Yalnızca en fazla 2 eyaletli devletler vasal yapılabilir.";
                else if (s.Countries[proposer].IsSubject) reason = "Bağlı devlet vasal edinemez.";
                break;
        }
        return reason == null;
    }

    public static void MakePeace(SimState s, int proposer, War war, PeaceTerm term)
    {
        int other = proposer == war.AttackerLeader ? war.DefenderLeader : war.AttackerLeader;
        var winner = s.Countries[proposer];
        var loser = s.Countries[other];
        string outcome = "beyaz barış";

        if (term == PeaceTerm.Reparations)
        {
            var due = loser.Budget.Income * Fixed64.FromInt(6);
            loser.Treasury -= due;
            winner.Treasury += due;
            outcome = $"{loser.DisplayName} {due.ToIntTruncated():N0} altın tazminat ödedi";
        }
        else if (term == PeaceTerm.Vassalize)
        {
            loser.OverlordId = proposer;
            loser.SubjectKind = SubjectKind.Vassal;
            foreach (var (_, c) in s.Countries)
                if (c.OverlordId == other)
                    c.OverlordId = proposer;
            foreach (long key in s.Diplomacy.Alliances.ToList())
            {
                var (x, y) = DiplomacyState.Split(key);
                if (x == other || y == other) s.Diplomacy.Alliances.Remove(key);
            }
            outcome = $"{loser.DisplayName} {winner.DisplayName} vasalı oldu";
        }

        int until = s.CurrentDate.DayIndex + TruceDays;
        foreach (int x in war.Attackers)
            foreach (int y in war.Defenders)
                s.Diplomacy.Truces[DiplomacyState.Key(x, y)] = until;

        s.Diplomacy.Wars.Remove(war);
        foreach (int id in war.Attackers.Concat(war.Defenders))
            if (s.Countries.TryGetValue(id, out var c) && !s.Diplomacy.IsAtWar(id))
                c.Mobilization = MobilizationLevel.Peace;
        s.AddNews($"BARIŞ: {winner.DisplayName} – {loser.DisplayName}: {outcome}.");
    }
}
