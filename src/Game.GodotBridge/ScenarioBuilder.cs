using System.Text.Json;
using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Economy;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;
using GrandStrategy.Sim.Core.Time;

namespace GrandStrategy.GodotBridge;

/// <summary>Haritadaki bir eyaletin adı ve 1792'deki sahibi (ülke adı).</summary>
public readonly record struct ProvinceSeed(int Pid, string Country, string Name);

/// <summary>Harita eyaletleri + economy_1792.json verisinden 10 Ocak 1792 oyun durumunu kurar.</summary>
public static class ScenarioBuilder
{
    private sealed class CountryData
    {
        public string Tag { get; set; } = "";
        public string Name { get; set; } = "";
        public long Population { get; set; }
        public string Regime { get; set; } = "AbsoluteMonarchy";
        public int Tier { get; set; } = 3;
        public int Literacy { get; set; } = 1000; // baz puan
        public int Stability { get; set; } = 6000;
        public int TaxRate { get; set; } = 2000;
        public long Treasury { get; set; } // 0 = vergi gelirinden türetilir
    }

    private sealed class SubjectData
    {
        public string Subject { get; set; } = "";
        public string Overlord { get; set; } = "";
        public string Kind { get; set; } = "Vassal";
    }

    private sealed class PairData
    {
        public string A { get; set; } = "";
        public string B { get; set; } = "";
        public int Value { get; set; }
        public string Until { get; set; } = "";
    }

    private sealed class WarData
    {
        public List<string> Attackers { get; set; } = new();
        public List<string> Defenders { get; set; } = new();
        public int Score { get; set; }
    }

    private sealed class GoodOverride
    {
        public string Match { get; set; } = "";
        public string Good { get; set; } = "";
    }

    private sealed class ScenarioData
    {
        public List<CountryData> Countries { get; set; } = new();
        public List<SubjectData> Subjects { get; set; } = new();
        public List<PairData> Relations { get; set; } = new();
        public List<PairData> Alliances { get; set; } = new();
        public List<PairData> Trade { get; set; } = new();
        public List<PairData> Truces { get; set; } = new();
        public List<WarData> Wars { get; set; } = new();
        public List<GoodOverride> Goods { get; set; } = new();
    }

    public static SimState Build(
        IReadOnlyList<ProvinceSeed> seeds,
        IReadOnlyDictionary<int, ProvinceGeo> topology,
        Func<ProvinceGeo, TerrainType> terrainOf,
        string economyJson,
        ulong rngSeed,
        Action<string>? warn = null)
    {
        var data = JsonSerializer.Deserialize<ScenarioData>(economyJson,
                       new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip })
                   ?? throw new InvalidDataException("economy_1792.json boş.");

        var state = new SimState(rngSeed);
        var byName = data.Countries.ToDictionary(c => c.Name, StringComparer.Ordinal);
        var idByName = new Dictionary<string, int>(StringComparer.Ordinal);
        var idByTag = new Dictionary<string, int>(StringComparer.Ordinal);

        var ordered = seeds.Where(s => topology.ContainsKey(s.Pid)).OrderBy(s => s.Pid).ToList();

        // 1) Ülkeler (kimlik, ilk görülen PID sırasına göre — deterministik)
        foreach (var seed in ordered)
        {
            if (idByName.ContainsKey(seed.Country)) continue;
            int id = idByName.Count + 1;
            idByName[seed.Country] = id;
            var cd = byName.GetValueOrDefault(seed.Country) ?? new CountryData { Name = seed.Country };
            string tag = cd.Tag.Length > 0 ? cd.Tag : $"X{id:D3}";
            idByTag[tag] = id;
            state.Countries[id] = CreateCountry(id, tag, seed.Country, cd);
        }

        foreach (var cd in data.Countries)
            if (!idByName.ContainsKey(cd.Name))
                warn?.Invoke($"economy_1792.json: '{cd.Name}' haritada yok.");

        // 2) Eyaletler ve nüfus dağıtımı
        var weights = new Dictionary<int, long>();
        var totals = new Dictionary<int, long>();
        var terrains = new Dictionary<int, TerrainType>();
        foreach (var seed in ordered)
        {
            var geo = topology[seed.Pid];
            var terrain = System.Math.Abs(geo.Latitude) > 66f ? TerrainType.Polar : terrainOf(geo);
            terrains[seed.Pid] = terrain;
            long weight = System.Math.Max(1, (long)geo.AreaKm2 * HabitabilityPercent(terrain, geo.Latitude) / 100);
            weights[seed.Pid] = weight;
            int owner = idByName[seed.Country];
            totals[owner] = totals.GetValueOrDefault(owner) + weight;
        }

        foreach (var seed in ordered)
        {
            var geo = topology[seed.Pid];
            int owner = idByName[seed.Country];
            long national = byName.TryGetValue(seed.Country, out var cd) && cd.Population > 0
                ? cd.Population
                : DefaultPopulation(totals[owner], geo);
            long population = System.Math.Max(500, (long)((Int128)national * weights[seed.Pid] / totals[owner]));

            var terrain = terrains[seed.Pid];
            state.Provinces[seed.Pid] = new ProvinceState
            {
                Pid = seed.Pid,
                Name = seed.Name,
                OwnerId = owner,
                AreaKm2 = geo.AreaKm2,
                Neighbors = geo.Neighbors,
                IsCoastal = geo.Coastal,
                Terrain = terrain,
                Good = PickGood(seed, geo, terrain, data.Goods),
                Population = population,
                Development = InitialDevelopment(geo, byName.GetValueOrDefault(seed.Country))
            };
        }

        ApplyDiplomacy(state, data, idByTag, warn);
        EconomySystem.RecountPopulation(state);
        EconomySystem.Initialize(state);

        // Hazine verilmemişse 6 aylık vergi geliri
        foreach (var (_, c) in state.Countries)
            if (c.Treasury == Fixed64.Zero)
                c.Treasury = c.Budget.Taxes * Fixed64.FromInt(6) + Fixed64.FromInt(5000);

        return state;
    }

    private static CountryState CreateCountry(int id, string tag, string name, CountryData cd)
    {
        var regime = Enum.TryParse<RegimeType>(cd.Regime, out var r) ? r : RegimeType.AbsoluteMonarchy;
        var tier = cd.Tier is >= 1 and <= 3 ? (PlayabilityTier)cd.Tier : PlayabilityTier.Tier3Standard;

        LeaderState Leader(string suffix) => new()
        {
            Id = $"{tag}_{suffix}",
            DisplayName = "—",
            Title = "",
            Legitimacy = Fixed64.Half
        };

        var country = new CountryState
        {
            Id = new CountryId(id),
            Tag = tag,
            DisplayName = name,
            Tier = tier,
            Regime = regime,
            HeadOfState = Leader("hos"),
            HeadOfGovernment = Leader("hog"),
            Treasury = Fixed64.FromInt(cd.Treasury),
            TaxRate = Fixed64.FromBasisPoints(cd.TaxRate),
            Literacy = Fixed64.FromBasisPoints(cd.Literacy),
            Stability = Fixed64.FromBasisPoints(cd.Stability)
        };
        country.RefreshTitles();
        return country;
    }

    private static int HabitabilityPercent(TerrainType terrain, float latitude)
    {
        int percent = terrain switch
        {
            TerrainType.Plains => 100,
            TerrainType.Forest => 70,
            TerrainType.Mountain => 35,
            TerrainType.Arid => 15,
            _ => 3
        };
        float lat = System.Math.Abs(latitude);
        if (lat > 55f) percent = percent * 25 / 100;
        else if (lat > 48f) percent = percent * 70 / 100;
        return percent;
    }

    /// <summary>Listede olmayan devletler için kıtaya göre kaba yoğunluk (kişi/km²).</summary>
    private static long DefaultPopulation(long weightedArea, ProvinceGeo geo)
    {
        float lon = geo.Longitude, lat = geo.Latitude;
        long density =
            lon < -30f || lon > 140f ? 2 :
            lat > 36f && lon < 45f ? 45 :
            lat < 34f && lon < 52f ? 7 :
            lon > 68f ? 30 : 8;
        return System.Math.Max(2000, weightedArea * density);
    }

    private static int InitialDevelopment(ProvinceGeo geo, CountryData? cd)
    {
        bool europe = geo.Latitude > 36f && geo.Longitude is > -12f and < 40f;
        int dev = europe ? 3 : 1;
        if (cd is { Tier: 1 }) dev++;
        if (cd is { Literacy: >= 4000 }) dev++;
        return System.Math.Min(dev, ProvinceState.MaxDevelopment);
    }

    private static Good PickGood(ProvinceSeed seed, ProvinceGeo geo, TerrainType terrain, List<GoodOverride> overrides)
    {
        foreach (var o in overrides)
            if (seed.Name.Contains(o.Match, StringComparison.OrdinalIgnoreCase) && Enum.TryParse<Good>(o.Good, out var forced))
                return forced;

        float lat = geo.Latitude, lon = geo.Longitude;
        float absLat = System.Math.Abs(lat);
        int roll = (int)((uint)seed.Pid * 2654435761u >> 16) % 6;
        bool americas = lon < -30f;
        bool southAsia = lon > 68f && lat < 35f && lat > -12f;

        if (terrain == TerrainType.Polar || absLat > 58f)
            return roll < 4 ? Good.Furs : Good.Timber;
        if (terrain == TerrainType.Arid)
            return roll < 2 ? Good.Salt : roll < 4 ? Good.Wool : Good.Livestock;
        if (terrain == TerrainType.Mountain)
            return roll < 2 ? Good.Iron : roll == 2 && americas ? Good.Silver : roll < 4 ? Good.Wool : Good.Livestock;

        if (absLat < 23f)
        {
            if (southAsia)
                return roll switch { 0 => Good.Spices, 1 => Good.Cotton, 2 => Good.Sugar, _ => Good.Grain };
            if (americas)
                return roll switch { 0 => Good.Sugar, 1 => Good.Tobacco, 2 => Good.Coffee, 3 => Good.Cotton, 4 => Good.Timber, _ => Good.Grain };
            return roll switch { 0 => Good.Livestock, 1 => Good.Cotton, 2 => Good.Salt, _ => Good.Grain };
        }

        if (terrain == TerrainType.Forest)
            return roll < 3 ? Good.Timber : roll == 3 ? Good.Furs : Good.Grain;
        return roll switch { 0 => Good.Wool, 1 => Good.Livestock, 2 => Good.Timber, _ => Good.Grain };
    }

    private static void ApplyDiplomacy(SimState state, ScenarioData data, Dictionary<string, int> idByTag, Action<string>? warn)
    {
        bool Pair(string a, string b, out int ia, out int ib)
        {
            ib = 0;
            if (idByTag.TryGetValue(a, out ia) && idByTag.TryGetValue(b, out ib)) return true;
            warn?.Invoke($"economy_1792.json: bilinmeyen etiket çifti {a}/{b}.");
            return false;
        }

        var d = state.Diplomacy;
        foreach (var s in data.Subjects)
        {
            if (!Pair(s.Subject, s.Overlord, out int sub, out int lord)) continue;
            state.Countries[sub].OverlordId = lord;
            state.Countries[sub].SubjectKind = Enum.TryParse<SubjectKind>(s.Kind, out var k) ? k : SubjectKind.Vassal;
            d.AddRelation(sub, lord, 50);
        }
        foreach (var r in data.Relations)
            if (Pair(r.A, r.B, out int a, out int b)) d.AddRelation(a, b, r.Value);
        foreach (var r in data.Alliances)
            if (Pair(r.A, r.B, out int a, out int b)) d.Alliances.Add(DiplomacyState.Key(a, b));
        foreach (var r in data.Trade)
            if (Pair(r.A, r.B, out int a, out int b)) d.TradeAgreements.Add(DiplomacyState.Key(a, b));
        foreach (var r in data.Truces)
        {
            if (!Pair(r.A, r.B, out int a, out int b)) continue;
            var until = DateOnly.ParseExact(r.Until, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            d.Truces[DiplomacyState.Key(a, b)] = until.DayNumber - SimDate.StartDate.DayNumber;
        }
        foreach (var w in data.Wars)
        {
            var attackers = w.Attackers.Where(idByTag.ContainsKey).Select(t => idByTag[t]).ToList();
            var defenders = w.Defenders.Where(idByTag.ContainsKey).Select(t => idByTag[t]).ToList();
            if (attackers.Count == 0 || defenders.Count == 0)
            {
                warn?.Invoke("economy_1792.json: tarafı eksik savaş atlandı.");
                continue;
            }
            var war = new War
            {
                Id = d.NextWarId++,
                AttackerLeader = attackers[0],
                DefenderLeader = defenders[0],
                StartDay = 0,
                Score = Fixed64.FromInt(w.Score)
            };
            foreach (int id in attackers) war.Attackers.Add(id);
            foreach (int id in defenders) war.Defenders.Add(id);
            d.Wars.Add(war);
            foreach (int id in attackers.Concat(defenders))
                state.Countries[id].Mobilization = state.Countries[id].IsSubject ? MobilizationLevel.Reinforced : MobilizationLevel.War;
            foreach (int x in attackers)
                foreach (int y in defenders)
                    d.AddRelation(x, y, -100);
        }
    }
}
