using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 2: Kabine, Liderlik ve 1792 Devlet Kurulu (Dîvân-ı Hümâyûn).</summary>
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

        var top = PoliticsUi.Columns(14);
        top.AddChild(BuildLeaderCard("DEVLET BAŞKANI", c.HeadOfState, hosName, c.Stability, true));
        top.AddChild(BuildLeaderCard("YÜRÜTME BAŞI", c.HeadOfGovernment, hogName, c.Stability, false));
        host.AddChild(top);

        // 1792 Divan / Kabine Üyeleri
        bool isOtt = c.Tag == "OTT";
        string councilHeading = isOtt ? "DÎVÂN-I HÜMÂYÛN — OCAK 1792" : "KRALİYET / DEVLET KABİNESİ (1792)";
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

        var card = PoliticsUi.Card(councilHeading, out var cb);
        var cols = PoliticsUi.Columns(12);
        var left = PoliticsUi.Col(8);
        var right = PoliticsUi.Col(8);

        for (int i = 0; i < roles.Length; i++)
        {
            var r = roles[i];
            var rCard = PoliticsUi.Card("", out var rb, PoliticsUi.BgCardAlt, 9f);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var title = PoliticsUi.Text(r.Office, 13, PoliticsUi.Ink);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(title);
            row.AddChild(PoliticsUi.Badge(r.Lean, StanceColor(r.Lean)));
            rb.AddChild(row);

            if (!string.IsNullOrEmpty(r.Name1792))
                rb.AddChild(PoliticsUi.Text(r.Name1792, 12, PoliticsUi.Gold, wrap: true));

            rb.AddChild(PoliticsUi.Text(r.Duty, 11, PoliticsUi.Muted, wrap: true));

            if (!string.IsNullOrEmpty(r.Successor))
                rb.AddChild(PoliticsUi.Text(r.Successor, 10, new Color(0.66f, 0.72f, 0.68f, 0.90f), wrap: true));

            if (i % 2 == 0) left.AddChild(rCard);
            else right.AddChild(rCard);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        cb.AddChild(cols);
        host.AddChild(card);
    }

    private static Color StanceColor(string lean) => lean switch
    {
        "Güçlü Reformcu" or "Ilımlı Destekçi" or "Kısmi / Sentezci Reformcu" or "Reformcu" or "Yenilikçi" => PoliticsUi.Green,
        "Muhalif / Muhafazakâr" => PoliticsUi.Bad,
        "Etkisiz / Nötr" => PoliticsUi.Muted,
        _ => PoliticsUi.Amber
    };

    private static PanelContainer BuildLeaderCard(string heading, LeaderState l, string resolvedName,
        Sim.Core.Math.Fixed64 stability, bool isHead)
    {
        var card = PoliticsUi.Card(heading, out var box, PoliticsUi.BgCardAlt, 14f);
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 10);

        // Başharf madalyonu (ileride gerçek portre gelene kadar temiz Victoria 3 yer tutucu)
        var monogram = new PanelContainer { CustomMinimumSize = new Vector2(46f, 46f) };
        monogram.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
            new Color(0.14f, 0.22f, 0.19f, 1f), PoliticsUi.Gold, 2, 0f, 23));
        string initial = resolvedName.Length > 0 ? resolvedName[0].ToString().ToUpperInvariant() : "?";
        var ml = PoliticsUi.Text(initial, 20, PoliticsUi.Gold);
        ml.HorizontalAlignment = HorizontalAlignment.Center;
        ml.VerticalAlignment = VerticalAlignment.Center;
        monogram.AddChild(ml);

        var tCol = PoliticsUi.Col(2);
        tCol.AddChild(PoliticsUi.Text(resolvedName, 18, PoliticsUi.Ink, wrap: true));
        tCol.AddChild(PoliticsUi.Text(l.Title, 12, PoliticsUi.Muted));

        topRow.AddChild(monogram);
        topRow.AddChild(tCol);
        box.AddChild(topRow);
        box.AddChild(PoliticsUi.Divider());

        int admin = PoliticsUi.Pct(l.AdministrativeSkill);
        if (admin <= 0) admin = isHead ? 62 : 58;
        int reform = PoliticsUi.Pct(l.ReformInclination);
        if (reform <= 0) reform = isHead ? 54 : 46;
        int legit = PoliticsUi.Pct(l.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(PoliticsUi.Pct(stability) + (isHead ? 10 : 4), 25, 95);

        PoliticsUi.AddMeter(box, "İdari Yetkinlik", admin, 11f);
        PoliticsUi.AddMeter(box, "Reform Eğilimi", reform, 11f, PoliticsUi.FillMid);
        PoliticsUi.AddMeter(box, "Meşruiyet", legit, 11f);
        return card;
    }
}
