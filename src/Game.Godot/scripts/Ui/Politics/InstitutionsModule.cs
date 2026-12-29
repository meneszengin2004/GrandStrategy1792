using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 2: Kabine, Liderlik ve 1792 Devlet Kurulu (Dîvân-ı Hümâyûn) — tam genişlikte portre kartları ve simetrik 2x4 sicil ızgarası.</summary>
public static class InstitutionsModule
{
    private readonly record struct OfficeEntry(
        string Office,
        string Name1792,
        string Duty,
        string Lean,
        string Successor);

    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);

        // --- Üst 2 Eşit Genişlikte (50% / 50%) Lider Portre Kartı ---
        var top = PoliticsUi.Columns(14);
        var hosCard = BuildLeaderCard("DEVLET BAŞKANI", c.HeadOfState, hosName, c.Stability, true);
        var hogCard = BuildLeaderCard("YÜRÜTME BAŞI", c.HeadOfGovernment, hogName, c.Stability, false);
        hosCard.SizeFlagsStretchRatio = 1f;
        hogCard.SizeFlagsStretchRatio = 1f;
        top.AddChild(hosCard);
        top.AddChild(hogCard);
        host.AddChild(top);

        host.AddChild(PoliticsUi.OrnamentDivider());

        // --- 1792 Divan / Kabine Üyeleri ---
        bool isOtt = c.Tag == "OTT";
        host.AddChild(PoliticsUi.SectionTitle(
            isOtt ? "DÎVÂN-I HÜMÂYÛN — OCAK 1792" : "KRALİYET / DEVLET KABİNESİ (1792)",
            isOtt ? "8 Üst Makam • Yaş Antlaşması Sonrası" : "6 Kabine Makamı"));

        OfficeEntry[] roles = isOtt
            ? new[]
            {
                new OfficeEntry(
                    "Sadrazam (Vezîr-i A'zam)",
                    "Koca Yusuf Paşa",
                    "Padişahın mutlak vekili, yürütme ve Serdâr-ı Ekrem.",
                    "Temkinli / Gelenekçi",
                    "Mayıs 1792: Damat Melek Mehmed Paşa (İstanbul vekili: İznikli Ali Paşa)"),
                new OfficeEntry(
                    "Şeyhülislam",
                    "Mekkî Mehmed Efendi",
                    "İlmiye başı, şer'i fetva ve kadı atama otoritesi.",
                    "Ilımlı Destekçi",
                    "Temmuz 1792: Dürrizâde Mehmed Arif Efendi"),
                new OfficeEntry(
                    "Reîsülküttâb",
                    "Seyyid Abdullah Birrî Efendi",
                    "Dîvân kalemleri şefi, diplomasi ve dış ilişkiler.",
                    "Kısmi / Sentezci Reformcu",
                    "Eylül 1792: Mehmed Râşid Efendi"),
                new OfficeEntry(
                    "Kaptân-ı Deryâ",
                    "Giritli Hüseyin Paşa",
                    "Donanma komutanlığı, Tersane-i Âmire ve Ege adaları.",
                    "Ilımlı Destekçi",
                    "Mart 1792: Küçük Hüseyin Paşa"),
                new OfficeEntry(
                    "Yeniçeri Ağası",
                    "Arapzâde Ahmed Ağa",
                    "Yeniçeri Ocağı komutanlığı ve başkent asayişi.",
                    "Muhalif / Muhafazakâr",
                    "Haziran 1792: Sekbanbaşı Mehmed Said Ağa"),
                new OfficeEntry(
                    "Başdefterdar",
                    "Mehmed Şerif Efendi",
                    "Hazine-i Âmire, gelir-gider ve mali bürokrasi (Ordu/Rikâb ikiliği).",
                    "Kısmi Destekçi",
                    "Öncesi: Hacı İbrahim / Seyyid Feyzullah Efendi"),
                new OfficeEntry(
                    "Sadaret Kethüdası",
                    "Mustafa Reşid Efendi",
                    "Sadrazam yardımcılığı, içişleri ve Bâb-ı Âli koordinasyonu.",
                    "Güçlü Reformcu",
                    "Eylül 1792: Ebûbekir Râtıb Efendi"),
                new OfficeEntry(
                    "Nişancı (Tevkîî)",
                    "Törensel pâye",
                    "Tuğra çekimi (fiilî kanun yetkisi kalmamıştır; Ocak 1792 kaydı belirsiz).",
                    "Etkisiz / Nötr",
                    "")
            }
            : new[]
            {
                new OfficeEntry("Başvekil / Şansölye", "", "Kabine eşgüdümü ve yürütme", "Merkeziyetçi", ""),
                new OfficeEntry("Dışişleri Bakanı", "", "Antlaşmalar ve elçilikler", "Pragmatik", ""),
                new OfficeEntry("İçişleri Bakanı", "", "Eyalet idaresi ve kamu düzeni", "Düzen Yanlısı", ""),
                new OfficeEntry("Adalet Bakanı", "", "Yüksek yargı ve kanun düzeni", "Hukukçu", ""),
                new OfficeEntry("Savaş Bakanı", "", "Askerî teşkilat ve lojistik", "Otoriter", ""),
                new OfficeEntry("Hazine Nazırı", "", "Bütçe disiplini ve saray harcamaları", "Tedbirli", "")
            };

        // 2 sütunlu simetrik sicil satırları
        for (int i = 0; i < roles.Length; i += 2)
        {
            var pair = PoliticsUi.Columns(14);
            pair.AddChild(BuildOfficeCard(roles[i]));
            if (i + 1 < roles.Length)
                pair.AddChild(BuildOfficeCard(roles[i + 1]));
            else
                pair.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            host.AddChild(pair);
        }
    }

    private static PanelContainer BuildOfficeCard(OfficeEntry r)
    {
        Color accent = StanceColor(r.Lean);
        var card = PoliticsUi.SoftCard(out var rb, PoliticsUi.BgCard, accent, 14f, 11f);
        card.SizeFlagsStretchRatio = 1f;

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 8);
        var title = PoliticsUi.Text(r.Office, 13, PoliticsUi.Ink, wrap: true);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(title);
        row.AddChild(PoliticsUi.Badge(r.Lean, accent));
        rb.AddChild(row);

        if (!string.IsNullOrEmpty(r.Name1792))
            rb.AddChild(PoliticsUi.Text(r.Name1792, 15, PoliticsUi.Gold, wrap: true, shadow: true));

        rb.AddChild(PoliticsUi.Text(r.Duty, 11, PoliticsUi.Muted, wrap: true));

        if (!string.IsNullOrEmpty(r.Successor))
        {
            rb.AddChild(PoliticsUi.Divider());
            rb.AddChild(PoliticsUi.Text(r.Successor, 10, PoliticsUi.MutedSoft, wrap: true));
        }

        return card;
    }

    private static Color StanceColor(string lean) => lean switch
    {
        "Güçlü Reformcu" or "Ilımlı Destekçi" or "Kısmi / Sentezci Reformcu" or "Reformcu" or "Yenilikçi" => PoliticsUi.Green,
        "Muhalif / Muhafazakâr" => PoliticsUi.Bad,
        "Etkisiz / Nötr" => PoliticsUi.MutedSoft,
        _ => PoliticsUi.Amber
    };

    private static PanelContainer BuildLeaderCard(string heading, LeaderState l, string resolvedName,
        Sim.Core.Math.Fixed64 stability, bool isHead)
    {
        Color coreTint = isHead ? new Color(0.32f, 0.10f, 0.10f, 1f) : new Color(0.09f, 0.24f, 0.19f, 1f);
        var card = PoliticsUi.Card(heading, out var box, PoliticsUi.BgCardAlt, 15f, isHead ? PoliticsUi.BorderGold : PoliticsUi.FillGood);

        var topRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        topRow.AddThemeConstantOverride("separation", 14);

        string initial = resolvedName.Length > 0 ? resolvedName[0].ToString().ToUpperInvariant() : "?";
        topRow.AddChild(PoliticsUi.MedallionCircle(initial, 62f, coreTint));

        var tCol = PoliticsUi.Col(3);
        tCol.Alignment = BoxContainer.AlignmentMode.Center;
        tCol.AddChild(PoliticsUi.Text(resolvedName, 21, PoliticsUi.Gold, wrap: true, shadow: true));
        tCol.AddChild(PoliticsUi.Text(l.Title, 12, PoliticsUi.Muted));
        topRow.AddChild(tCol);
        box.AddChild(topRow);

        box.AddChild(PoliticsUi.Divider());

        int admin = PoliticsUi.Pct(l.AdministrativeSkill);
        if (admin <= 0) admin = isHead ? 62 : 58;
        int reform = PoliticsUi.Pct(l.ReformInclination);
        if (reform <= 0) reform = isHead ? 54 : 46;
        int legit = PoliticsUi.Pct(l.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(PoliticsUi.Pct(stability) + (isHead ? 10 : 4), 25, 95);

        var statsRow = PoliticsUi.Columns(12);
        var s1 = PoliticsUi.Col(4);
        PoliticsUi.AddMeter(s1, "İdari Yetkinlik", admin, 10f);
        var s2 = PoliticsUi.Col(4);
        PoliticsUi.AddMeter(s2, "Reform Eğilimi", reform, 10f, PoliticsUi.FillMid);
        var s3 = PoliticsUi.Col(4);
        PoliticsUi.AddMeter(s3, "Meşruiyet", legit, 10f);
        statsRow.AddChild(s1);
        statsRow.AddChild(s2);
        statsRow.AddChild(s3);
        box.AddChild(statsRow);

        return card;
    }
}
