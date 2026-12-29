using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 2: Kabine, Liderlik ve 1792 Dîvân-ı Hümâyûn — tüm karakterler için hazır portre çerçeveleri.</summary>
public static class InstitutionsModule
{
    private readonly record struct OfficeEntry(
        string Office,
        string Name1792,
        string PortraitSlug,
        string Duty,
        string Lean,
        string Successor);

    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        // --- Üst 2 Eşit Genişlikte (50% / 50%) Lider Portre Kartı ---
        var top = PoliticsUi.Columns(14);
        top.AddChild(BuildLeaderCard("DEVLET BAŞKANI", c.HeadOfState, hosName, isOtt ? "selim_iii" : "hos_default", c.Stability, true));
        top.AddChild(BuildLeaderCard("YÜRÜTME BAŞI", c.HeadOfGovernment, hogName, isOtt ? "koca_yusuf_pasa" : "hog_default", c.Stability, false));
        host.AddChild(top);

        // --- 1792 Dîvân-ı Hümâyûn Üyeleri ---
        host.AddChild(PoliticsUi.SectionTitle(
            isOtt ? "DÎVÂN-I HÜMÂYÛN — OCAK 1792" : "KRALİYET / DEVLET KABİNESİ (1792)",
            isOtt ? "8 Üst Makam" : "6 Kabine Makamı"));

        OfficeEntry[] roles = isOtt
            ? new[]
            {
                new OfficeEntry(
                    "Sadrazam (Vezîr-i A'zam)",
                    "Koca Yusuf Paşa",
                    "koca_yusuf_pasa",
                    "Padişahın mutlak vekili, yürütme ve Serdâr-ı Ekrem.",
                    "Temkinli / Gelenekçi",
                    "Mayıs 1792: Damat Melek Mehmed Paşa (İstanbul vekili: İznikli Ali Paşa)"),
                new OfficeEntry(
                    "Şeyhülislam",
                    "Mekkî Mehmed Efendi",
                    "mekki_mehmed_efendi",
                    "İlmiye başı, şer'i fetva ve kadı atama otoritesi.",
                    "Ilımlı Destekçi",
                    "Temmuz 1792: Dürrizâde Mehmed Arif Efendi"),
                new OfficeEntry(
                    "Reîsülküttâb",
                    "Seyyid Abdullah Birrî Efendi",
                    "abdullah_birri_efendi",
                    "Dîvân kalemleri şefi, diplomasi ve dış ilişkiler.",
                    "Kısmi / Sentezci Reformcu",
                    "Eylül 1792: Mehmed Râşid Efendi"),
                new OfficeEntry(
                    "Kaptân-ı Deryâ",
                    "Giritli Hüseyin Paşa",
                    "giritli_huseyin_pasa",
                    "Donanma komutanlığı, Tersane-i Âmire ve Ege adaları.",
                    "Ilımlı Destekçi",
                    "Mart 1792: Küçük Hüseyin Paşa"),
                new OfficeEntry(
                    "Yeniçeri Ağası",
                    "Arapzâde Ahmed Ağa",
                    "arapzade_ahmed_aga",
                    "Yeniçeri Ocağı komutanlığı ve başkent asayişi.",
                    "Muhalif / Muhafazakâr",
                    "Haziran 1792: Sekbanbaşı Mehmed Said Ağa"),
                new OfficeEntry(
                    "Başdefterdar",
                    "Mehmed Şerif Efendi",
                    "mehmed_serif_efendi",
                    "Hazine-i Âmire, gelir-gider ve mali bürokrasi (Ordu/Rikâb ikiliği).",
                    "Kısmi Destekçi",
                    "Öncesi: Hacı İbrahim / Seyyid Feyzullah Efendi"),
                new OfficeEntry(
                    "Sadaret Kethüdası",
                    "Mustafa Reşid Efendi",
                    "mustafa_resid_efendi",
                    "Sadrazam yardımcılığı, içişleri ve Bâb-ı Âli koordinasyonu.",
                    "Güçlü Reformcu",
                    "Eylül 1792: Ebûbekir Râtıb Efendi"),
                new OfficeEntry(
                    "Nişancı (Tevkîî)",
                    "Törensel pâye",
                    "nisanci",
                    "Tuğra çekimi (fiilî kanun yetkisi kalmamıştır; Ocak 1792 kaydı belirsiz).",
                    "Etkisiz / Nötr",
                    "")
            }
            : new[]
            {
                new OfficeEntry("Başvekil / Şansölye", "", "default_1", "Kabine eşgüdümü ve yürütme", "Merkeziyetçi", ""),
                new OfficeEntry("Dışişleri Bakanı", "", "default_2", "Antlaşmalar ve elçilikler", "Pragmatik", ""),
                new OfficeEntry("İçişleri Bakanı", "", "default_3", "Eyalet idaresi ve kamu düzeni", "Düzen Yanlısı", ""),
                new OfficeEntry("Adalet Bakanı", "", "default_4", "Yüksek yargı ve kanun düzeni", "Hukukçu", ""),
                new OfficeEntry("Savaş Bakanı", "", "default_5", "Askerî teşkilat ve lojistik", "Otoriter", ""),
                new OfficeEntry("Hazine Nazırı", "", "default_6", "Bütçe disiplini ve saray harcamaları", "Tedbirli", "")
            };

        for (int i = 0; i < roles.Length; i += 2)
        {
            var pair = PoliticsUi.Columns(12);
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
        var card = PoliticsUi.SoftCard(out var rb, PoliticsUi.ParchmentCardAlt, accent, 12f, 10f);

        var bodyRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        bodyRow.AddThemeConstantOverride("separation", 12);
        bodyRow.AddChild(PoliticsUi.PortraitFrame(r.PortraitSlug, r.Name1792.Length > 0 ? r.Name1792 : r.Office, 52f, 68f));

        var info = PoliticsUi.Col(4);
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 8);
        var title = PoliticsUi.Text(r.Office, 13, PoliticsUi.Ink, wrap: true);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(title);
        row.AddChild(PoliticsUi.Badge(r.Lean, accent));
        info.AddChild(row);

        if (!string.IsNullOrEmpty(r.Name1792))
            info.AddChild(PoliticsUi.Text(r.Name1792, 14, PoliticsUi.InkSoft, wrap: true));

        info.AddChild(PoliticsUi.Text(r.Duty, 11, PoliticsUi.Muted, wrap: true));

        if (!string.IsNullOrEmpty(r.Successor))
        {
            info.AddChild(PoliticsUi.Divider());
            info.AddChild(PoliticsUi.Text(r.Successor, 10, PoliticsUi.Muted, wrap: true));
        }

        bodyRow.AddChild(info);
        rb.AddChild(bodyRow);
        return card;
    }

    private static Color StanceColor(string lean) => lean switch
    {
        "Güçlü Reformcu" or "Ilımlı Destekçi" or "Kısmi / Sentezci Reformcu" or "Reformcu" or "Yenilikçi" => PoliticsUi.Green,
        "Muhalif / Muhafazakâr" => PoliticsUi.Bad,
        "Etkisiz / Nötr" => PoliticsUi.Slate,
        _ => PoliticsUi.Amber
    };

    private static PanelContainer BuildLeaderCard(string heading, LeaderState l, string resolvedName,
        string portraitSlug, Sim.Core.Math.Fixed64 stability, bool isHead)
    {
        var card = PoliticsUi.Card(heading, out var box, PoliticsUi.ParchmentCardAlt, 14f, isHead ? PoliticsUi.ChromeBorder : PoliticsUi.FillGood);

        var topRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        topRow.AddThemeConstantOverride("separation", 14);
        topRow.AddChild(PoliticsUi.PortraitFrame(portraitSlug, resolvedName, 74f, 96f));

        var rightCol = PoliticsUi.Col(6);
        rightCol.AddChild(PoliticsUi.Text(resolvedName, 20, PoliticsUi.Ink, wrap: true));
        rightCol.AddChild(PoliticsUi.Text(l.Title, 12, PoliticsUi.Muted));

        int admin = PoliticsUi.Pct(l.AdministrativeSkill);
        if (admin <= 0) admin = isHead ? 62 : 58;
        int reform = PoliticsUi.Pct(l.ReformInclination);
        if (reform <= 0) reform = isHead ? 54 : 46;
        int legit = PoliticsUi.Pct(l.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(PoliticsUi.Pct(stability) + (isHead ? 10 : 4), 25, 95);

        PoliticsUi.AddMeter(rightCol, "İdari Yetkinlik", admin, 8f);
        PoliticsUi.AddMeter(rightCol, "Reform Eğilimi", reform, 8f, PoliticsUi.FillMid);
        PoliticsUi.AddMeter(rightCol, "Meşruiyet", legit, 8f);
        topRow.AddChild(rightCol);

        box.AddChild(topRow);
        return card;
    }
}
