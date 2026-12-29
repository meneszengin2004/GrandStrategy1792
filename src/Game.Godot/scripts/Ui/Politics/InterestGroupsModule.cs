using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Modül 2: Hükümet — Ekran Görüntüsü (114) Victoria 3 düzeni:
/// Sol = Hükümet (Sultanlık lider kartı + İktidardaki Çıkar Grupları) | Sağ = Muhalefet + İttifak Eksenleri.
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
        public string Stance { get; set; } = "";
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

    public IReadOnlyList<(string Name, string IconFile, Color Color, int Clout, bool InGov)> GetGroupSummaries(CountryState c)
        => GetGroups(c).Select(g => (g.Name, g.IconFile, g.Color, g.Clout, g.InGovernment)).ToList();

    public void Build(VBoxContainer host, CountryState c, string loreLeaders, Action onChanged)
    {
        var groups = GetGroups(c);
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";
        int stab = PoliticsUi.Pct(c.Stability);
        int legit = PoliticsUi.Pct(c.HeadOfState.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(stab + 12, 20, 95);

        int govClout = groups.Where(g => g.InGovernment).Sum(g => g.Clout);
        var inGov = groups.Where(g => g.InGovernment).ToList();
        var inOpp = groups.Where(g => !g.InGovernment).ToList();

        var split = PoliticsUi.Columns(12);

        // === SOL SÜTUN: HÜKÜMET (Ekran Görüntüsü 114) ===
        var govSec = PoliticsUi.ColumnSection(isOtt ? "Sultanlık — Hükümet" : "Hükümet", out var govBody, $"%{govClout}");
        govSec.SizeFlagsStretchRatio = 1.15f;

        // Üst Lider + Meşruiyet Kartı
        var topCard = PoliticsUi.RowCard(out var tb, PoliticsUi.Brass, PoliticsUi.BgRowAlt, 10f, 8f);
        var topRow = PoliticsUi.Columns(12);

        var leaderMini = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        leaderMini.AddThemeConstantOverride("separation", 10);
        leaderMini.AddChild(PoliticsUi.PortraitFrame(isOtt ? "selim_iii" : "hos_default", hosName, 54f, 72f));
        var lInfo = PoliticsUi.Col(2);
        lInfo.Alignment = BoxContainer.AlignmentMode.Center;
        lInfo.AddChild(PoliticsUi.Text(c.HeadOfState.Title, 10, PoliticsUi.Muted));
        lInfo.AddChild(PoliticsUi.Text(hosName, 16, PoliticsUi.Ink, wrap: true));
        lInfo.AddChild(PoliticsUi.Text($"{c.HeadOfGovernment.Title}: {hogName}", 11, PoliticsUi.Gold, wrap: true));
        leaderMini.AddChild(lInfo);
        topRow.AddChild(leaderMini);

        var meterCol = PoliticsUi.Col(4);
        meterCol.Alignment = BoxContainer.AlignmentMode.Center;
        PoliticsUi.AddMeter(meterCol, legit >= 60 ? "Güçlü Hükümet" : "Tartışmalı Hükümet", legit, 8f, legit >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid);
        PoliticsUi.AddMeter(meterCol, "Siyasi İstikrar", stab, 7f);
        topRow.AddChild(meterCol);

        tb.AddChild(topRow);
        govBody.AddChild(topCard);

        if (inGov.Count == 0)
            govBody.AddChild(PoliticsUi.Text("İktidarda çıkar grubu yok.", 11, PoliticsUi.Muted));
        foreach (var g in inGov)
            govBody.AddChild(BuildGroupRow(g, groups, onChanged));

        // İttifak ve Çatışma Eksenleri (1792) — Hükümet sütununun altında temiz satırlar
        if (isOtt)
        {
            var blocBox = PoliticsUi.RowCard(out var bb, PoliticsUi.BrassSoft, PoliticsUi.BgPanel, 10f, 8f);
            bb.AddChild(PoliticsUi.Text("İTTİFAK VE ÇATIŞMA EKSENLERİ (1792)", 10, PoliticsUi.Gold));
            bb.AddChild(PoliticsUi.Text("• Reform Koalisyonu: Saray (III. Selim ve Mâbeyn) + Bâb-ı Âli modernleşmeci kalemiyesi + üst düzey devletçi ulema.", 10, PoliticsUi.Green, wrap: true));
            bb.AddChild(PoliticsUi.Text("• Statüko / Muhalefet: Yeniçeri Ocağı + alt düzey ulema/suhteler + yeniçerilerle kaynaşmış şehir esnafı.", 10, PoliticsUi.Bad, wrap: true));
            bb.AddChild(PoliticsUi.Text("• Dengeleyici (Âyânlar): Anadolu'da uzlaşmacı (Çapanoğulları, Karaosmanoğulları); Rumeli'de direnişçi (Pazvantoğlu).", 10, new Color("c297c2"), wrap: true));
            govBody.AddChild(blocBox);
        }

        // === SAĞ SÜTUN: MUHALEFET (Ekran Görüntüsü 114) ===
        var oppSec = PoliticsUi.ColumnSection("Muhalefet", out var oppBody, $"%{100 - govClout}");
        oppSec.SizeFlagsStretchRatio = 1.0f;

        if (inOpp.Count == 0)
            oppBody.AddChild(PoliticsUi.Text("Muhalefette çıkar grubu yok.", 11, PoliticsUi.Muted));
        foreach (var g in inOpp)
            oppBody.AddChild(BuildGroupRow(g, groups, onChanged));

        split.AddChild(govSec);
        split.AddChild(oppSec);
        host.AddChild(split);
    }

    private static PanelContainer BuildGroupRow(GroupState g, List<GroupState> groups, Action onChanged)
    {
        var card = PoliticsUi.RowCard(out var body, g.Color, PoliticsUi.BgRow, 10f, 8f);

        var top = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        top.AddThemeConstantOverride("separation", 10);
        top.AddChild(PoliticsUi.Icon(g.IconFile, 40f));

        var mid = PoliticsUi.Col(2);
        mid.Alignment = BoxContainer.AlignmentMode.Center;
        var titleLine = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleLine.AddThemeConstantOverride("separation", 6);
        var nm = PoliticsUi.Text(g.Name, 13, PoliticsUi.Ink, wrap: true);
        nm.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titleLine.AddChild(nm);
        titleLine.AddChild(PoliticsUi.Text($"%{g.Clout}", 13, PoliticsUi.Gold));
        mid.AddChild(titleLine);

        var moodLine = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        moodLine.AddThemeConstantOverride("separation", 6);
        Color appCol = g.Approval >= 60 ? PoliticsUi.Green : (g.Approval >= 45 ? PoliticsUi.Amber : PoliticsUi.Bad);
        string appLbl = g.Approval >= 60 ? $"Mutlu ({g.Approval})" : (g.Approval >= 45 ? $"Nötr ({g.Approval})" : $"Mutsuz ({g.Approval})");
        moodLine.AddChild(PoliticsUi.Text(appLbl, 10, appCol));
        if (!string.IsNullOrEmpty(g.HistoricalStance))
            moodLine.AddChild(PoliticsUi.Text($"• {g.HistoricalStance}", 10, PoliticsUi.MutedDim));
        if (g.Stance.Length > 0)
            moodLine.AddChild(PoliticsUi.Badge(g.Stance, g.Stance == "Destekleniyor" ? PoliticsUi.Green : PoliticsUi.Bad));
        mid.AddChild(moodLine);

        mid.AddChild(PoliticsUi.ThinBar(g.Clout, g.Color, 5f));
        top.AddChild(mid);
        body.AddChild(top);

        body.AddChild(PoliticsUi.Text(g.Role, 10, PoliticsUi.Muted, wrap: true));
        if (!string.IsNullOrEmpty(g.RedLine))
            body.AddChild(PoliticsUi.Text($"Kırmızı çizgi: {g.RedLine}", 10, new Color(0.84f, 0.72f, 0.62f, 0.90f), wrap: true));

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
        }, 10, active: g.Stance == "Destekleniyor");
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
        }, 10, active: g.Stance == "Bastırılıyor");
        bOpp.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var bMove = PoliticsUi.Btn(g.InGovernment ? "Muhalefete Al" : "İktidara Al", () =>
        {
            g.InGovernment = !g.InGovernment;
            onChanged();
        }, 10);
        bMove.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        acts.AddChild(bSup);
        acts.AddChild(bOpp);
        acts.AddChild(bMove);
        body.AddChild(acts);
        return card;
    }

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
