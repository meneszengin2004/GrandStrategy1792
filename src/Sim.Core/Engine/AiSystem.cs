using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Engine;

/// <summary>Basit aylık yapay zekâ (bütçe ve seferberlik) ile tarihli 1792 olayları.</summary>
public static class AiSystem
{
    private static readonly Fixed64 TaxStep = Fixed64.FromBasisPoints(100);

    public static void MonthlyTick(SimState s)
    {
        foreach (var (id, c) in s.Countries)
        {
            if (id == s.PlayerCountryId) continue;

            // Bağlı devletler tam seferberliğe gitmez.
            c.Mobilization = !s.Diplomacy.IsAtWar(id) ? MobilizationLevel.Peace
                : c.IsSubject ? MobilizationLevel.Reinforced
                : MobilizationLevel.War;

            if (c.Budget.Balance < Fixed64.Zero && c.TaxRate < Fixed64.FromBasisPoints(3500))
                c.TaxRate += TaxStep;
            else if (c.Budget.Balance > c.Budget.Income * Fixed64.FromBasisPoints(2500)
                     && c.TaxRate > Fixed64.FromBasisPoints(1800))
                c.TaxRate -= TaxStep;

            Invest(s, c);
        }
    }

    /// <summary>Biriken hazineyi en az gelişmiş (eşitlikte en küçük PID) eyalete yatırır.</summary>
    private static void Invest(SimState s, CountryState c)
    {
        if (c.Treasury < c.Budget.Income * Fixed64.FromInt(24)) return;
        ProvinceState? best = null;
        foreach (var p in s.ProvincesOf(c.Id.Value))
            if (p.Development < ProvinceState.MaxDevelopment && (best == null || p.Development < best.Development))
                best = p;
        if (best == null || c.Treasury < InvestProvinceCommand.Cost(best)) return;
        c.Treasury -= InvestProvinceCommand.Cost(best);
        best.Development++;
    }

    /// <summary>Tarihsel savaş ilanları. Oyuncunun devleti adına hiçbir zaman karar vermez.</summary>
    public static void RunHistoricalEvents(SimState s)
    {
        var date = s.CurrentDate.ToCalendarDate();
        if (date == new DateOnly(1792, 2, 7)) Ally(s, "HAB", "PRU");
        if (date == new DateOnly(1792, 4, 20)) Declare(s, "FRA", "HAB");
        if (date == new DateOnly(1792, 5, 18)) Declare(s, "RUS", "PLC");
    }

    private static void Ally(SimState s, string tagA, string tagB)
    {
        int a = 0, b = 0;
        foreach (var (id, c) in s.Countries)
        {
            if (c.Tag == tagA) a = id;
            if (c.Tag == tagB) b = id;
        }
        if (a == 0 || b == 0 || a == s.PlayerCountryId || b == s.PlayerCountryId) return;
        if (s.Diplomacy.WarBetween(a, b) != null) return;
        if (s.Diplomacy.Alliances.Add(DiplomacyState.Key(a, b)))
            s.AddNews($"ANTLAŞMA: {s.Countries[a].DisplayName} – {s.Countries[b].DisplayName} ittifak kurdu.");
    }

    private static void Declare(SimState s, string attackerTag, string targetTag)
    {
        int a = 0, t = 0;
        foreach (var (id, c) in s.Countries)
        {
            if (c.Tag == attackerTag) a = id;
            if (c.Tag == targetTag) t = id;
        }
        if (a == 0 || t == 0 || a == s.PlayerCountryId) return;
        if (DiplomacyRules.CanDeclareWar(s, a, t, out _))
            DiplomacyRules.DeclareWar(s, a, t);
    }
}
