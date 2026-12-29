using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Economy;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.Rng;
using GrandStrategy.Sim.Core.Time;

namespace GrandStrategy.Sim.Core.State;

public sealed class SimState
{
    public ulong MasterSeed { get; }
    public SimDate CurrentDate { get; set; }
    public SimRngBank Rng { get; }
    public bool CampaignFinished { get; set; }

    /// <summary>Determinizm için ülke kimliğine göre sıralı saklanır.</summary>
    public SortedDictionary<int, CountryState> Countries { get; } = new();

    public SortedDictionary<int, ProvinceState> Provinces { get; } = new();
    public DiplomacyState Diplomacy { get; } = new();
    public MarketState Market { get; } = new();

    /// <summary>Oyuncunun yönettiği ülke (0 = yok); yapay zekâ bu ülke adına karar vermez.</summary>
    public int PlayerCountryId { get; set; }

    /// <summary>Arayüz haber akışı. Determinizm özetine dahil değildir.</summary>
    public List<string> News { get; } = new();

    public void AddNews(string text)
    {
        News.Add($"{CurrentDate}  {text}");
        if (News.Count > 200)
            News.RemoveAt(0);
    }

    public IEnumerable<ProvinceState> ProvincesOf(int countryId)
    {
        foreach (var (_, p) in Provinces)
            if (p.OwnerId == countryId)
                yield return p;
    }

    public SimState(ulong masterSeed)
    {
        MasterSeed = masterSeed;
        CurrentDate = SimDate.Start;
        Rng = new SimRngBank(masterSeed);
    }

    public static SimState CreateDefault1792(ulong seed)
    {
        var state = new SimState(seed);

        var ottoman = new CountryState
        {
            Id = new CountryId(1),
            Tag = "OTT",
            DisplayName = "Osmanlı İmparatorluğu",
            Tier = PlayabilityTier.Tier1Major,
            Regime = RegimeType.AbsoluteMonarchy,
            HeadOfState = new LeaderState
            {
                Id = "ott_selim_iii",
                DisplayName = "III. Selim",
                Title = "Padişah",
                BirthYear = 1761,
                AdministrativeSkill = Fixed64.FromBasisPoints(7200),
                ReformInclination = Fixed64.FromBasisPoints(8500),
                Legitimacy = Fixed64.FromBasisPoints(7800)
            },
            HeadOfGovernment = new LeaderState
            {
                Id = "ott_koca_yusuf",
                DisplayName = "Koca Yusuf Paşa",
                Title = "Sadrazam",
                BirthYear = 1730,
                AdministrativeSkill = Fixed64.FromBasisPoints(6800),
                ReformInclination = Fixed64.FromBasisPoints(5200),
                Legitimacy = Fixed64.FromBasisPoints(7000)
            },
            Treasury = Fixed64.FromInt(500_000),
            TaxRate = Fixed64.FromBasisPoints(2200),
            DailyIncome = Fixed64.FromInt(1250),
            DailyExpense = Fixed64.FromInt(1180),
            Literacy = Fixed64.FromBasisPoints(1400),
            Stability = Fixed64.FromBasisPoints(6400),
            Population = 24_000_000
        };
        ottoman.RefreshTitles();
        state.Countries[ottoman.Id.Value] = ottoman;

        var france = new CountryState
        {
            Id = new CountryId(2),
            Tag = "FRA",
            DisplayName = "Fransa Krallığı",
            Tier = PlayabilityTier.Tier1Major,
            Regime = RegimeType.ConstitutionalMonarchy,
            HeadOfState = new LeaderState
            {
                Id = "fra_louis_xvi",
                DisplayName = "XVI. Louis",
                Title = "Kral",
                BirthYear = 1754,
                AdministrativeSkill = Fixed64.FromBasisPoints(4500),
                ReformInclination = Fixed64.FromBasisPoints(3000),
                Legitimacy = Fixed64.FromBasisPoints(3800)
            },
            HeadOfGovernment = new LeaderState
            {
                Id = "fra_legislative_cabinet",
                DisplayName = "Yasama Meclisi Kabinesi",
                Title = "Başbakan",
                BirthYear = 1755,
                AdministrativeSkill = Fixed64.FromBasisPoints(6100),
                ReformInclination = Fixed64.FromBasisPoints(7900),
                Legitimacy = Fixed64.FromBasisPoints(6200)
            },
            Treasury = Fixed64.FromInt(210_000),
            TaxRate = Fixed64.FromBasisPoints(2800),
            DailyIncome = Fixed64.FromInt(1950),
            DailyExpense = Fixed64.FromInt(2080),
            Literacy = Fixed64.FromBasisPoints(4700),
            Stability = Fixed64.FromBasisPoints(4100),
            Population = 28_000_000
        };
        france.RefreshTitles();
        state.Countries[france.Id.Value] = france;

        return state;
    }
}
