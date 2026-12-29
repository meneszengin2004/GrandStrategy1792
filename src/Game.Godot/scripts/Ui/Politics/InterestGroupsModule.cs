using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 4: Çıkar Grupları (100% stacked bar güç dağılımı + Destekle/Bastır etkileşimi + İttifak eksenleri).</summary>
public sealed class InterestGroupsModule
{
    private sealed class GroupState
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Role { get; init; }
        public string RedLine { get; init; } = "";
        public string HistoricalStance { get; init; } = "";
        public required Color Color { get; init; }
        public int Clout { get; set; }
        public int Approval { get; set; }
        public bool InGovernment { get; set; }
        public string Stance { get; set; } = ""; // "", "Destekleniyor", "Bastırılıyor"
    }

    private readonly Dictionary<string, List<GroupState>> _byCountry = new();

    private List<GroupState> GetGroups(CountryState c)
    {
        if (_byCountry.TryGetValue(c.Tag, out var existing))
            return existing;

        bool isOtt = c.Tag == "OTT";
        var list = isOtt
            ? new List<GroupState>
            {
                new()
                {
                    Id = "palace",
                    Name = "Saray ve Hânedan",
                    Role = "Hanedan bekası, merkezi otoritenin ihyası, askerî ıslahat.",
                    RedLine = "Hanedan meşruiyeti ve atama yetkisinin sarsılması.",
                    HistoricalStance = "Destekçi",
                    Color = new("d6aa49"),
                    Clout = 20,
                    Approval = 80,
                    InGovernment = true
                },
                new()
                {
                    Id = "bureau",
                    Name = "Bâb-ı Âli (Kalemiye)",
                    Role = "İdari ve diplomatik rasyonelleşme, bürokratik üstünlük.",
                    RedLine = "Seyfiyenin (askerlerin) kalemiye üzerindeki vesayeti.",
                    HistoricalStance = "Destekçi",
                    Color = new("5a9478"),
                    Clout = 20,
                    Approval = 68,
                    InGovernment = true
                },
                new()
                {
                    Id = "ayan",
                    Name = "Âyânlar ve Taşra Eşrafı",
                    Role = "Malikâne/iltizam gelirleri, bölgesel özerklik ve sekban/levend.",
                    RedLine = "Merkezin taşrada doğrudan vergi ve askerî denetim kurması.",
                    HistoricalStance = "Kararsız / Pragmatik",
                    Color = new("9c6c9c"),
                    Clout = 20,
                    Approval = 48,
                    InGovernment = false
                },
                new()
                {
                    Id = "army",
                    Name = "Yeniçeri Ocağı ve Seyfiye",
                    Role = "Ulufe/esâme imtiyazları, vergi muafiyeti ve askerî tekel.",
                    RedLine = "Alternatif yeni ordu kurulması ve esâme denetimi.",
                    HistoricalStance = "Muhalif",
                    Color = new("b55248"),
                    Clout = 18,
                    Approval = 36,
                    InGovernment = false
                },
                new()
                {
                    Id = "ulema",
                    Name = "Ulema (İlmiye)",
                    Role = "Şer'i otorite, vakıf dokunulmazlığı, yargı ve eğitim tekeli.",
                    RedLine = "Reformların bid'at sayılması ve vakıflara müdahale.",
                    HistoricalStance = "Kararsız (Bölünmüş)",
                    Color = new("4e7aa8"),
                    Clout = 15,
                    Approval = 54,
                    InGovernment = true
                },
                new()
                {
                    Id = "trade",
                    Name = "Loncalar ve Şehir Esnafı",
                    Role = "Gedik tekeli, narh fiyat istikrarı, düşük vergi.",
                    RedLine = "Enflasyon, sikke tağşişi ve yeni tüketim vergileri.",
                    HistoricalStance = "Kararsız / Muhalif",
                    Color = new("6c9c56"),
                    Clout = 7,
                    Approval = 44,
                    InGovernment = false
                }
            }
            : new List<GroupState>
            {
                new() { Id = "crown", Name = "Hükümdar / Saray", Role = "Yürütme otoritesi ve hanedan çıkarları", Color = new("d6aa49"), Clout = 26, Approval = 72, InGovernment = true },
                new() { Id = "nobles", Name = "Soylular ve Toprak Sahipleri", Role = "Geleneksel imtiyaz ve taşra hakimiyeti", Color = new("9c6c9c"), Clout = 21, Approval = 58, InGovernment = true },
                new() { Id = "bureau", Name = "Bürokrasi ve İdareciler", Role = "Devlet çarkı ve hukuki düzen", Color = new("5a9478"), Clout = 17, Approval = 60, InGovernment = true },
                new() { Id = "clergy", Name = "Ruhban Sınıfı", Role = "Eğitim ve toplumsal meşruiyet", Color = new("4e7aa8"), Clout = 14, Approval = 50, InGovernment = false },
                new() { Id = "army", Name = "Ordu Komutanlığı", Role = "Savunma ve askerî nüfuz", Color = new("b55248"), Clout = 13, Approval = 55, InGovernment = false },
                new() { Id = "burgher", Name = "Burjuvazi ve Tüccarlar", Role = "Ticaret, loncalar ve reform talebi", Color = new("6c9c56"), Clout = 9, Approval = 48, InGovernment = false }
            };

        _byCountry[c.Tag] = list;
        return list;
    }

    public void Build(VBoxContainer host, CountryState c, Action onChanged)
    {
        var groups = GetGroups(c);

        // --- Üst 100% Etki Dağılımı Şeridi ---
        var topCard = PoliticsUi.Card("SİYASİ ETKİ DAĞILIMI (%100)", out var tb, PoliticsUi.BgCardAlt, 12f);
        var stack = new HBoxContainer { CustomMinimumSize = new Vector2(0f, 18f) };
        stack.AddThemeConstantOverride("separation", 2);
        int totalClout = System.Math.Max(1, groups.Sum(g => g.Clout));
        foreach (var g in groups)
        {
            var seg = new ColorRect
            {
                Color = g.Color,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsStretchRatio = g.Clout / (float)totalClout,
                TooltipText = $"{g.Name}: %{g.Clout}"
            };
            stack.AddChild(seg);
        }
        tb.AddChild(stack);

        var legend = new HBoxContainer();
        legend.AddThemeConstantOverride("separation", 10);
        int govClout = groups.Where(g => g.InGovernment).Sum(g => g.Clout);
        legend.AddChild(PoliticsUi.Text($"İktidar Kanadı: %{govClout}", 12, PoliticsUi.Green));
        legend.AddChild(PoliticsUi.Text($"Muhalefet / Denge: %{100 - govClout}", 12, PoliticsUi.Amber));
        tb.AddChild(legend);
        host.AddChild(topCard);

        // --- 2 Sütunlu Çıkar Grubu Kartları ---
        var cols = PoliticsUi.Columns(14);
        var left = PoliticsUi.Col(10);
        var right = PoliticsUi.Col(10);

        for (int i = 0; i < groups.Count; i++)
        {
            var g = groups[i];
            var card = PoliticsUi.Card("", out var cb);

            var hdr = new HBoxContainer();
            hdr.AddThemeConstantOverride("separation", 6);
            hdr.AddChild(new ColorRect { Color = g.Color, CustomMinimumSize = new Vector2(8f, 22f) });
            var nm = PoliticsUi.Text(g.Name, 14, PoliticsUi.Ink);
            nm.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            hdr.AddChild(nm);
            hdr.AddChild(PoliticsUi.Badge(g.InGovernment ? "İktidarda" : "Muhalefet", g.InGovernment ? PoliticsUi.Green : PoliticsUi.Amber));
            if (g.Stance.Length > 0)
                hdr.AddChild(PoliticsUi.Badge(g.Stance, g.Stance == "Destekleniyor" ? PoliticsUi.Gold : PoliticsUi.Bad));
            cb.AddChild(hdr);

            cb.AddChild(PoliticsUi.Text(g.Role, 11, PoliticsUi.Muted, wrap: true));
            if (!string.IsNullOrEmpty(g.RedLine))
            {
                var infoRow = new HBoxContainer();
                infoRow.AddThemeConstantOverride("separation", 6);
                if (!string.IsNullOrEmpty(g.HistoricalStance))
                    infoRow.AddChild(PoliticsUi.Badge(g.HistoricalStance, HistStanceColor(g.HistoricalStance)));
                infoRow.AddChild(PoliticsUi.Text($"Kırmızı çizgi: {g.RedLine}", 10, new Color(0.84f, 0.72f, 0.62f, 0.92f), wrap: true));
                cb.AddChild(infoRow);
            }

            PoliticsUi.AddMeter(cb, "Siyasi Etki", g.Clout, 10f, g.Color);
            PoliticsUi.AddMeter(cb, "Memnuniyet", g.Approval, 9f);

            var acts = new HBoxContainer();
            acts.AddThemeConstantOverride("separation", 6);
            acts.AddChild(PoliticsUi.Btn("Destekle", () =>
            {
                g.Stance = g.Stance == "Destekleniyor" ? "" : "Destekleniyor";
                if (g.Stance == "Destekleniyor")
                {
                    g.Clout = System.Math.Clamp(g.Clout + 3, 2, 55);
                    g.Approval = System.Math.Clamp(g.Approval + 8, 5, 100);
                }
                NormalizeClout(groups);
                onChanged();
            }, 11, active: g.Stance == "Destekleniyor"));

            acts.AddChild(PoliticsUi.Btn("Bastır", () =>
            {
                g.Stance = g.Stance == "Bastırılıyor" ? "" : "Bastırılıyor";
                if (g.Stance == "Bastırılıyor")
                {
                    g.Clout = System.Math.Clamp(g.Clout - 3, 2, 55);
                    g.Approval = System.Math.Clamp(g.Approval - 10, 5, 100);
                }
                NormalizeClout(groups);
                onChanged();
            }, 11, active: g.Stance == "Bastırılıyor"));

            acts.AddChild(PoliticsUi.Btn(g.InGovernment ? "Kabineden Çıkar" : "Kabineye Al", () =>
            {
                g.InGovernment = !g.InGovernment;
                onChanged();
            }, 11));
            cb.AddChild(acts);

            if (i % 2 == 0) left.AddChild(card);
            else right.AddChild(card);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        host.AddChild(cols);

        if (c.Tag == "OTT")
        {
            var blocCard = PoliticsUi.Card("İTTİFAK VE ÇATIŞMA EKSENLERİ (1792)", out var bb, PoliticsUi.BgCardAlt, 12f);
            var bg = PoliticsUi.Grid(14, 6);
            PoliticsUi.Row(bg, "Reform Koalisyonu", "Saray (III. Selim ve Mâbeyn) + Bâb-ı Âli modernleşmeci kalemiyesi + üst düzey devletçi ulema.");
            PoliticsUi.Row(bg, "Statüko / Muhalefet", "Yeniçeri Ocağı + alt düzey ulema/suhteler + yeniçerilerle kaynaşmış şehir esnafı.");
            PoliticsUi.Row(bg, "Dengeleyici (Âyânlar)", "Anadolu'da uzlaşmacı (Çapanoğulları, Karaosmanoğulları); Rumeli'de direnişçi (Pazvantoğlu).");
            bb.AddChild(bg);
            host.AddChild(blocCard);
        }
    }

    private static Color HistStanceColor(string s) => s switch
    {
        "Destekçi" => PoliticsUi.Green,
        "Muhalif" => PoliticsUi.Bad,
        _ => PoliticsUi.Amber
    };

    private static void NormalizeClout(List<GroupState> groups)
    {
        int sum = groups.Sum(g => g.Clout);
        if (sum == 100 || sum <= 0) return;
        int acc = 0;
        for (int i = 0; i < groups.Count - 1; i++)
        {
            groups[i].Clout = System.Math.Max(2, (int)System.Math.Round(groups[i].Clout * 100.0 / sum));
            acc += groups[i].Clout;
        }
        groups[^1].Clout = System.Math.Max(2, 100 - acc);
    }
}
