using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Modül 4: Çıkar Grupları — Victoria 3'ün imzası olan "İktidarda / Muhalefette" iki sütunlu düzen.
/// Tüm 1792 Osmanlı çıkar grubu verileri (20/20/20/18/15/7) birebir korunmuştur.
/// </summary>
public sealed class InterestGroupsModule
{
    private sealed class GroupState
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Role { get; init; }
        public required string IconFile { get; init; }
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
                    IconFile = "ig_palace.png",
                    Color = new("c79734"),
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
                    IconFile = "ig_bureau.png",
                    Color = new("457d62"),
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
                    IconFile = "ig_ayan.png",
                    Color = new("825582"),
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
                    IconFile = "ig_army.png",
                    Color = new("a13f37"),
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
                    IconFile = "ig_ulema.png",
                    Color = new("3e6791"),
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
                    IconFile = "ig_trade.png",
                    Color = new("5b8747"),
                    Clout = 7,
                    Approval = 44,
                    InGovernment = false
                }
            }
            : new List<GroupState>
            {
                new() { Id = "crown", Name = "Hükümdar / Saray", Role = "Yürütme otoritesi ve hanedan çıkarları", IconFile = "ig_palace.png", Color = new("c79734"), Clout = 26, Approval = 72, InGovernment = true },
                new() { Id = "nobles", Name = "Soylular ve Toprak Sahipleri", Role = "Geleneksel imtiyaz ve taşra hakimiyeti", IconFile = "ig_ayan.png", Color = new("825582"), Clout = 21, Approval = 58, InGovernment = true },
                new() { Id = "bureau", Name = "Bürokrasi ve İdareciler", Role = "Devlet çarkı ve hukuki düzen", IconFile = "ig_bureau.png", Color = new("457d62"), Clout = 17, Approval = 60, InGovernment = true },
                new() { Id = "clergy", Name = "Ruhban Sınıfı", Role = "Eğitim ve toplumsal meşruiyet", IconFile = "ig_ulema.png", Color = new("3e6791"), Clout = 14, Approval = 50, InGovernment = false },
                new() { Id = "army", Name = "Ordu Komutanlığı", Role = "Savunma ve askerî nüfuz", IconFile = "ig_army.png", Color = new("a13f37"), Clout = 13, Approval = 55, InGovernment = false },
                new() { Id = "burgher", Name = "Burjuvazi ve Tüccarlar", Role = "Ticaret, loncalar ve reform talebi", IconFile = "ig_trade.png", Color = new("5b8747"), Clout = 9, Approval = 48, InGovernment = false }
            };

        _byCountry[c.Tag] = list;
        return list;
    }

    public void Build(VBoxContainer host, CountryState c, Action onChanged)
    {
        var groups = GetGroups(c);

        // --- Üst %100 Siyasi Güç Şeridi (Victoria 3 Clout Bar) ---
        var topCard = PoliticsUi.Card("SİYASİ ETKİ DAĞILIMI (%100)", out var tb, PoliticsUi.ParchmentCardAlt, 12f, PoliticsUi.ChromeBorder);

        var barFrame = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        barFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.ParchmentDeep, PoliticsUi.ParchmentBorder, 1, 2f, 3));
        var stack = new HBoxContainer { CustomMinimumSize = new Vector2(0f, 22f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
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
        barFrame.AddChild(stack);
        tb.AddChild(barFrame);

        var legend = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        legend.AddThemeConstantOverride("separation", 10);
        int govClout = groups.Where(g => g.InGovernment).Sum(g => g.Clout);
        legend.AddChild(PoliticsUi.Badge($"İktidar Kanadı: %{govClout}", PoliticsUi.Green));
        legend.AddChild(PoliticsUi.Badge($"Muhalefet / Denge: %{100 - govClout}", PoliticsUi.Amber));
        legend.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        foreach (var g in groups)
        {
            var chip = new HBoxContainer();
            chip.AddThemeConstantOverride("separation", 4);
            chip.AddChild(new ColorRect { Color = g.Color, CustomMinimumSize = new Vector2(8f, 8f), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
            chip.AddChild(PoliticsUi.Text($"%{g.Clout}", 10, PoliticsUi.InkSoft));
            legend.AddChild(chip);
        }
        tb.AddChild(legend);
        host.AddChild(topCard);

        // --- Victoria 3 İmzası: Sol = İKTİDARDA | Sağ = MUHALEFETTE ---
        var inGov = groups.Where(g => g.InGovernment).ToList();
        var inOpp = groups.Where(g => !g.InGovernment).ToList();

        var split = PoliticsUi.Columns(14);
        var govCol = PoliticsUi.Col(10);
        var oppCol = PoliticsUi.Col(10);

        govCol.AddChild(PoliticsUi.SectionTitle("İKTİDARDA", $"%{govClout}"));
        if (inGov.Count == 0)
            govCol.AddChild(PoliticsUi.Text("İktidarda hiçbir çıkar grubu yok.", 11, PoliticsUi.Muted, wrap: true));
        foreach (var g in inGov)
            govCol.AddChild(BuildGroupCard(g, groups, onChanged));

        oppCol.AddChild(PoliticsUi.SectionTitle("MUHALEFETTE", $"%{100 - govClout}"));
        if (inOpp.Count == 0)
            oppCol.AddChild(PoliticsUi.Text("Muhalefette hiçbir çıkar grubu yok.", 11, PoliticsUi.Muted, wrap: true));
        foreach (var g in inOpp)
            oppCol.AddChild(BuildGroupCard(g, groups, onChanged));

        split.AddChild(govCol);
        split.AddChild(oppCol);
        host.AddChild(split);

        // --- İttifak ve Çatışma Eksenleri (1792) ---
        if (c.Tag == "OTT")
        {
            host.AddChild(PoliticsUi.SectionTitle("İTTİFAK VE ÇATIŞMA EKSENLERİ (1792)", "Blok Dengesi"));
            var blocs = PoliticsUi.Columns(12);
            blocs.AddChild(BlocCard("Reform Koalisyonu",
                "Saray (III. Selim ve Mâbeyn) + Bâb-ı Âli modernleşmeci kalemiyesi + üst düzey devletçi ulema.",
                PoliticsUi.FillGood));
            blocs.AddChild(BlocCard("Statüko / Muhalefet",
                "Yeniçeri Ocağı + alt düzey ulema/suhteler + yeniçerilerle kaynaşmış şehir esnafı.",
                PoliticsUi.FillBad));
            blocs.AddChild(BlocCard("Dengeleyici (Âyânlar)",
                "Anadolu'da uzlaşmacı (Çapanoğulları, Karaosmanoğulları); Rumeli'de direnişçi (Pazvantoğlu).",
                new Color("825582")));
            host.AddChild(blocs);
        }
    }

    private static PanelContainer BuildGroupCard(GroupState g, List<GroupState> groups, Action onChanged)
    {
        var card = PoliticsUi.SoftCard(out var cb, PoliticsUi.ParchmentCardAlt, g.Color, 13f, 10f);

        var hdr = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hdr.AddThemeConstantOverride("separation", 10);
        hdr.AddChild(PoliticsUi.Icon(g.IconFile, 44f));

        var nameCol = PoliticsUi.Col(2);
        nameCol.Alignment = BoxContainer.AlignmentMode.Center;
        nameCol.AddChild(PoliticsUi.Text(g.Name, 14, PoliticsUi.Ink, wrap: true));
        nameCol.AddChild(PoliticsUi.Text(g.Role, 11, PoliticsUi.Muted, wrap: true));
        hdr.AddChild(nameCol);

        var badges = PoliticsUi.Col(3);
        badges.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        badges.Alignment = BoxContainer.AlignmentMode.Center;
        if (!string.IsNullOrEmpty(g.HistoricalStance))
            badges.AddChild(PoliticsUi.Badge(g.HistoricalStance, HistStanceColor(g.HistoricalStance)));
        if (g.Stance.Length > 0)
            badges.AddChild(PoliticsUi.Badge(g.Stance, g.Stance == "Destekleniyor" ? PoliticsUi.Green : PoliticsUi.Bad));
        hdr.AddChild(badges);
        cb.AddChild(hdr);

        if (!string.IsNullOrEmpty(g.RedLine))
        {
            var rl = PoliticsUi.SoftCard(out var rlb, PoliticsUi.ParchmentCard, PoliticsUi.FillBad, 9f, 5f);
            rlb.AddChild(PoliticsUi.Text($"Kırmızı çizgi: {g.RedLine}", 10, PoliticsUi.InkSoft, wrap: true));
            cb.AddChild(rl);
        }

        var meters = PoliticsUi.Columns(12);
        var m1 = PoliticsUi.Col(3);
        PoliticsUi.AddMeter(m1, "Siyasi Etki", g.Clout, 9f, g.Color);
        var m2 = PoliticsUi.Col(3);
        PoliticsUi.AddMeter(m2, "Memnuniyet", g.Approval, 9f);
        meters.AddChild(m1);
        meters.AddChild(m2);
        cb.AddChild(meters);

        var acts = PoliticsUi.Columns(6);
        var bSup = PoliticsUi.Btn("Destekle", () =>
        {
            g.Stance = g.Stance == "Destekleniyor" ? "" : "Destekleniyor";
            if (g.Stance == "Destekleniyor")
            {
                g.Clout = System.Math.Clamp(g.Clout + 3, 2, 55);
                g.Approval = System.Math.Clamp(g.Approval + 8, 5, 100);
            }
            NormalizeClout(groups);
            onChanged();
        }, 11, active: g.Stance == "Destekleniyor");
        bSup.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var bOpp = PoliticsUi.Btn("Bastır", () =>
        {
            g.Stance = g.Stance == "Bastırılıyor" ? "" : "Bastırılıyor";
            if (g.Stance == "Bastırılıyor")
            {
                g.Clout = System.Math.Clamp(g.Clout - 3, 2, 55);
                g.Approval = System.Math.Clamp(g.Approval - 10, 5, 100);
            }
            NormalizeClout(groups);
            onChanged();
        }, 11, active: g.Stance == "Bastırılıyor");
        bOpp.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var bCab = PoliticsUi.Btn(g.InGovernment ? "Muhalefete Al" : "İktidara Al", () =>
        {
            g.InGovernment = !g.InGovernment;
            onChanged();
        }, 11);
        bCab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        acts.AddChild(bSup);
        acts.AddChild(bOpp);
        acts.AddChild(bCab);
        cb.AddChild(acts);
        return card;
    }

    private static PanelContainer BlocCard(string title, string desc, Color accent)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.ParchmentCardAlt, accent, 12f, 9f);
        box.AddChild(PoliticsUi.Text(title, 13, PoliticsUi.Ink, wrap: true));
        box.AddChild(PoliticsUi.Text(desc, 11, PoliticsUi.InkSoft, wrap: true));
        return card;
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
