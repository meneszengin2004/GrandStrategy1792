using System;
using GrandStrategy.GodotBridge.Governance;
using GrandStrategy.Sim.Core.Governance;

namespace GrandStrategy.GodotClient.Governance;

public static class GovernanceSampleData
{
    public static (GovernanceState State, GovernanceLocale Locale, GovernanceBridge Bridge) Create(string countryCode)
    {
        var locale = GovernanceLocaleLoader.Load(countryCode);
        var state = new GovernanceState
        {
            CountryCode = locale.CountryCode,
            Regime = locale.RegimeType,
            Stability = countryCode switch { "GBR" => 73, "USA" => 67, "FRA" => 52, _ => 61 },
            CrisisMeter = countryCode == "FRA" ? 62 : countryCode == "OTT" ? 34 : 18,
            Legitimacy = countryCode switch
            {
                "OTT" => new(Fixed64.FromInt(82), Fixed64.FromInt(52), Fixed64.FromInt(49)),
                "GBR" => new(Fixed64.FromInt(74), Fixed64.FromInt(78), Fixed64.FromInt(68)),
                "USA" => new(Fixed64.FromInt(66), Fixed64.FromInt(59), Fixed64.FromInt(76)),
                "FRA" => new(Fixed64.FromInt(48), Fixed64.FromInt(61), Fixed64.FromInt(55)),
                _ => new(Fixed64.FromInt(72), Fixed64.FromInt(64), Fixed64.FromInt(62))
            }
        };

        // Institutions 1..5
        foreach (InstitutionType t in Enum.GetValues<InstitutionType>())
            state.Institutions[t] = new InstitutionRecord { Type = t, CurrentLevel = countryCode == "GBR" ? 3 : 2, TargetLevel = countryCode == "GBR" ? 3 : 2 };

        // Factions
        if (countryCode == "OTT")
        {
            AddFaction(state, "palace", "Saray ve Hânedan", 20, 80, true);
            AddFaction(state, "bureau", "Kalemiye (Bürokrasi)", 20, 68, true);
            AddFaction(state, "ayan", "Âyânlar ve Eşraf", 20, -18, false);
            AddFaction(state, "army", "Yeniçeri Ocağı", 18, -28, false);
            AddFaction(state, "ulema", "İlmiye / Ulema", 15, 22, true);
            AddFaction(state, "trade", "Esnaf ve Tüccar", 7, 14, false);
        }
        else if (countryCode == "USA")
        {
            AddFaction(state, "federalists", "Federalists", 34, 42, true);
            AddFaction(state, "agrarians", "Agrarians / Republicans", 30, -12, true);
            AddFaction(state, "planters", "Güney Plantasyon", 20, 10, false);
            AddFaction(state, "merchants", "Kıyı Tüccarları", 16, 36, false);
        }
        else
        {
            AddFaction(state, "crown", "Merkez / İktidar Bloğu", 30, 52, true);
            AddFaction(state, "nobles", "Soylular / Toprak", 25, 18, true);
            AddFaction(state, "army", "Ordu / Donanma", 20, 26, false);
            AddFaction(state, "merchants", "Kentli / Tüccarlar", 15, 34, false);
            AddFaction(state, "radicals", "Radikal Muhalefet", 10, countryCode == "FRA" ? -64 : -15, false);
        }

        // Seed Head of State + Cabinet seats + reserve candidates
        int seed = 1001;
        foreach (var seat in locale.CabinetSeats)
        {
            state.CabinetSeats[seat.Id] = null;
            if (!string.IsNullOrWhiteSpace(seat.DefaultHolderKey))
            {
                var ch = new CharacterRecord
                {
                    Key = seat.DefaultHolderKey!,
                    Name = FormatName(seat.DefaultHolderKey!),
                    Title = seat.Title,
                    CulturePack = locale.CultureAttirePack,
                    PortraitSeed = seed++,
                    Role = CharacterRole.Minister,
                    AssignedSeatId = seat.Id,
                    FactionId = countryCode == "OTT" ? "bureau" : countryCode == "USA" ? "federalists" : "crown",
                    Age = 38 + (seed % 26),
                    Admin = 5 + (seed % 5),
                    Diplomacy = 4 + (seed % 5),
                    Military = 4 + (seed % 5),
                    Loyalty = 68 + (seed % 25),
                    Duty = seat.Duty ?? $"{seat.Title} makamı yürütme sorumluluğu.",
                    Bio = $"{locale.CapitalFocus} yönetim kadrosunda 1792 itibarıyla görev yapan kıdemli devlet adamı."
                };
                state.Characters[ch.Id] = ch;
                state.CabinetSeats[seat.Id] = ch.Id;
            }
            if (!string.IsNullOrWhiteSpace(seat.ReserveCandidateKey))
            {
                var res = new CharacterRecord
                {
                    Key = seat.ReserveCandidateKey!,
                    Name = FormatName(seat.ReserveCandidateKey!),
                    Title = $"Aday · {seat.Title}",
                    CulturePack = locale.CultureAttirePack,
                    PortraitSeed = seed++,
                    Role = CharacterRole.ReserveCandidate,
                    FactionId = countryCode == "OTT" ? "palace" : "crown",
                    Age = 36 + (seed % 20),
                    Admin = 6 + (seed % 4),
                    Diplomacy = 5 + (seed % 4),
                    Military = 5 + (seed % 4),
                    Loyalty = 80,
                    Duty = $"{seat.Title} için yedek aday.",
                    Bio = "Islahat ve denge siyasetinde öne çıkan yedek aday."
                };
                state.Characters[res.Id] = res;
            }
        }

        // Seed 1 active reform example
        state.ActiveReforms.Add(new ReformSlot
        {
            SlotIndex = 0,
            LawCategory = "Vergi Rejimi",
            TargetLawId = "dogrudan_arazi_tahriri",
            Stage = ReformStage.Debate,
            ProgressPercent = 48
        });

        var bridge = new GovernanceBridge(state, locale);
        return (state, locale, bridge);
    }

    private static void AddFaction(GovernanceState s, string id, string name, int clout, int sat, bool inGov)
    {
        s.Factions[id] = new FactionRecord
        {
            Id = id,
            DisplayName = name,
            CloutPercent = Fixed64.FromInt(clout),
            Satisfaction = sat,
            Radicalism = sat < 0 ? System.Math.Abs(sat) : 5,
            InGovernment = inGov
        };
    }

    private static string FormatName(string key) => key switch
    {
        "koca_yusuf" => "Koca Yusuf Paşa",
        "melek_mehmed" => "Damat Melek Mehmed Paşa",
        "mekki_mehmed" => "Mekkî Mehmed Efendi",
        "durrizade_arif" => "Dürrizâde Mehmed Arif Efendi",
        "abdullah_birri" => "Abdullah Birrî Efendi",
        "mehmed_rasid" => "Mehmed Râşid Efendi",
        "giritli_huseyin" => "Giritli Hüseyin Paşa",
        "kucuk_huseyin" => "Küçük Hüseyin Paşa",
        "arapzade_ahmed" => "Arapzâde Ahmed Ağa",
        "mehmed_said" => "Mehmed Said Ağa",
        "mehmed_serif" => "Mehmed Şerif Efendi",
        "haci_ibrahim" => "Hacı İbrahim Efendi",
        "mustafa_resid" => "Mustafa Reşid Efendi",
        "ebubekir_ratib" => "Ebûbekir Râtıb Efendi",
        "thomas_jefferson" => "Thomas Jefferson",
        "alexander_hamilton" => "Alexander Hamilton",
        "henry_knox" => "Henry Knox",
        "edmund_randolph" => "Edmund Randolph",
        "william_pitt" => "William Pitt (Genç)",
        "lord_grenville" => "Lord Grenville",
        "henry_dundas" => "Henry Dundas",
        "earl_of_chatham" => "Earl of Chatham",
        _ => key.Replace("_", " ")
    };
}
