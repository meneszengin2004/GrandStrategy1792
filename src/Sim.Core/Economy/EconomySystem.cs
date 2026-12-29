using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.Sim.Core.Economy;

/// <summary>
/// Aylık ekonomi: dünya pazarı fiyatları, ülke bütçeleri, nüfus, istikrar ve ordu.
/// Gelir eyaleti olan ülkeler için hesaplanır ve 30 güne bölünerek günlük akışa yazılır.
/// </summary>
public static class EconomySystem
{
    private static readonly Fixed64 Thirty = Fixed64.FromInt(30);
    private static readonly Fixed64 ArmyUpkeepPerSoldier = Fixed64.FromBasisPoints(1800);
    private static readonly Fixed64 AdminShare = Fixed64.FromBasisPoints(600);
    private static readonly Fixed64 TradeShare = Fixed64.FromBasisPoints(150);
    private static readonly Fixed64 VassalTribute = Fixed64.FromBasisPoints(1500);
    private static readonly Fixed64 ColonyTribute = Fixed64.FromBasisPoints(3000);

    /// <summary>Bir eyaletin aylık mal üretimi (birim). Savaş, sahibinin üretimini %15 düşürür.</summary>
    public static long OutputUnits(ProvinceState p, bool ownerAtWar)
    {
        long units = p.Population * (100 + (p.Development - 1) * 12) / 100_000;
        return ownerAtWar ? units * 85 / 100 : units;
    }

    public static Fixed64 OutputValue(SimState state, ProvinceState p) =>
        state.Market.Prices[(int)p.Good] * Fixed64.FromInt(OutputUnits(p, state.Diplomacy.IsAtWar(p.OwnerId)));

    public static Fixed64 ArmyUpkeep(CountryState c, long soldiers, MobilizationLevel level)
    {
        var cost = ArmyUpkeepPerSoldier * Fixed64.FromInt(soldiers);
        return level == MobilizationLevel.War ? cost * Fixed64.FromBasisPoints(16_000) : cost;
    }

    public static long TargetSoldiers(long population, MobilizationLevel level)
    {
        // Çok kalabalık devletlerde 40 milyonun üstündeki nüfus üçte bir oranında askere dönüşür.
        const long Full = 40_000_000;
        long effective = population <= Full ? population : Full + (population - Full) / 3;
        return level switch
        {
            MobilizationLevel.Peace => effective * 50 / 10_000,
            MobilizationLevel.Reinforced => effective * 90 / 10_000,
            _ => effective * 160 / 10_000
        };
    }

    /// <summary>Başlangıç durumu: talep kalibrasyonu, ordular ve ilk bütçe (para hareketi yok).</summary>
    public static void Initialize(SimState state)
    {
        RecountPopulation(state);
        foreach (var (_, c) in state.Countries)
            if (c.Soldiers == 0)
                c.Soldiers = TargetSoldiers(c.Population, c.Mobilization);
        UpdateMarket(state);
        UpdateBudgets(state);
    }

    public static void MonthlyTick(SimState state)
    {
        if (state.Provinces.Count == 0)
            return;

        GrowPopulation(state);
        RecountPopulation(state);
        UpdateArmiesAndStability(state);
        UpdateMarket(state);
        UpdateBudgets(state);
    }

    private static void GrowPopulation(SimState state)
    {
        foreach (var (_, p) in state.Provinces)
        {
            long perHundredThousand = state.Diplomacy.IsAtWar(p.OwnerId) ? 15 : 35; // aylık
            p.Population += p.Population * perHundredThousand / 100_000;
        }
    }

    public static void RecountPopulation(SimState state)
    {
        if (state.Provinces.Count == 0)
            return;
        var totals = new Dictionary<int, long>();
        foreach (var (_, p) in state.Provinces)
            totals[p.OwnerId] = totals.GetValueOrDefault(p.OwnerId) + p.Population;
        foreach (var (id, c) in state.Countries)
            c.Population = totals.GetValueOrDefault(id);
    }

    private static void UpdateArmiesAndStability(SimState state)
    {
        foreach (var (id, c) in state.Countries)
        {
            bool broke = c.Treasury < Fixed64.Zero;
            long target = TargetSoldiers(c.Population, broke ? MobilizationLevel.Peace : c.Mobilization);
            long gap = target - c.Soldiers;
            c.Soldiers += gap / 8 + System.Math.Sign(gap);

            var goal = Fixed64.FromBasisPoints(6500)
                       - (c.TaxRate - Fixed64.FromBasisPoints(2000)) * Fixed64.FromBasisPoints(12_000);
            if (state.Diplomacy.IsAtWar(id)) goal -= Fixed64.FromBasisPoints(1200);
            if (broke) goal -= Fixed64.FromBasisPoints(2000);
            goal = Fixed64.Clamp(goal, Fixed64.FromBasisPoints(500), Fixed64.FromBasisPoints(9500));
            c.Stability += (goal - c.Stability) * Fixed64.FromBasisPoints(500);
        }
    }

    private static void UpdateMarket(SimState state)
    {
        var supply = new long[Goods.Count];
        long worldPopulation = 0;
        foreach (var (_, p) in state.Provinces)
        {
            supply[(int)p.Good] += OutputUnits(p, state.Diplomacy.IsAtWar(p.OwnerId));
            worldPopulation += p.Population;
        }

        var market = state.Market;
        if (!market.Calibrated)
        {
            if (worldPopulation == 0)
                return;
            for (int g = 0; g < Goods.Count; g++)
                market.DemandPerBillion[g] = (long)((Int128)supply[g] * 1_000_000_000 / worldPopulation);
            market.Calibrated = true;
        }

        long soldiersAtWar = 0;
        foreach (var (id, c) in state.Countries)
            if (state.Diplomacy.IsAtWar(id))
                soldiersAtWar += c.Soldiers;

        for (int g = 0; g < Goods.Count; g++)
        {
            var good = (Good)g;
            long demand = (long)((Int128)market.DemandPerBillion[g] * worldPopulation / 1_000_000_000);
            if (Goods.IsWarGood(good) && worldPopulation > 0)
                demand += (long)((Int128)demand * soldiersAtWar * 20 / worldPopulation);

            var ratio = supply[g] > 0 ? Fixed64.FromRatio(demand, supply[g]) : Fixed64.One;
            ratio = Fixed64.Clamp(ratio, Fixed64.Half, Fixed64.FromInt(2));
            var target = Goods.BasePrice(good) * ratio;
            market.Prices[g] += (target - market.Prices[g]) * Fixed64.FromBasisPoints(2500);
        }
    }

    public static void UpdateBudgets(SimState state)
    {
        var gdp = new Dictionary<int, Fixed64>();
        foreach (var (_, p) in state.Provinces)
            gdp[p.OwnerId] = gdp.GetValueOrDefault(p.OwnerId) + OutputValue(state, p);

        var taxes = new Dictionary<int, Fixed64>();
        foreach (var (id, c) in state.Countries)
        {
            c.MonthlyGdp = gdp.GetValueOrDefault(id);
            var efficiency = Fixed64.Half + c.Stability * Fixed64.Half;
            taxes[id] = c.MonthlyGdp * c.TaxRate * efficiency;
        }

        var trade = new Dictionary<int, Fixed64>();
        foreach (long key in state.Diplomacy.TradeAgreements)
        {
            var (a, b) = DiplomacyState.Split(key);
            if (!state.Countries.TryGetValue(a, out var ca) || !state.Countries.TryGetValue(b, out var cb))
                continue;
            var smaller = ca.MonthlyGdp < cb.MonthlyGdp ? ca.MonthlyGdp : cb.MonthlyGdp;
            var bonus = smaller * TradeShare;
            trade[a] = trade.GetValueOrDefault(a) + bonus;
            trade[b] = trade.GetValueOrDefault(b) + bonus;
        }

        var tributeIn = new Dictionary<int, Fixed64>();
        var tributeOut = new Dictionary<int, Fixed64>();
        foreach (var (id, c) in state.Countries)
        {
            if (!c.IsSubject || c.SubjectKind == SubjectKind.PersonalUnion) continue;
            var due = taxes[id] * (c.SubjectKind == SubjectKind.Colony ? ColonyTribute : VassalTribute);
            tributeOut[id] = due;
            tributeIn[c.OverlordId] = tributeIn.GetValueOrDefault(c.OverlordId) + due;
        }

        foreach (var (id, c) in state.Countries)
        {
            if (state.Provinces.Count == 0)
                continue;
            c.Budget = new BudgetBreakdown(
                taxes[id],
                trade.GetValueOrDefault(id),
                tributeIn.GetValueOrDefault(id),
                c.MonthlyGdp * AdminShare,
                ArmyUpkeep(c, c.Soldiers, c.Mobilization),
                tributeOut.GetValueOrDefault(id));
            c.DailyIncome = c.Budget.Income / Thirty;
            c.DailyExpense = c.Budget.Expense / Thirty;
        }
    }
}
