using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 2: Kabine, Liderlik ve 1792 Devlet Kurulu.</summary>
public static class InstitutionsModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);

        var top = PoliticsUi.Columns(14);
        top.AddChild(BuildLeaderCard("DEVLET BAŞKANI", c.HeadOfState, hosName, c.Stability, true));
        top.AddChild(BuildLeaderCard("YÜRÜTME BAŞI", c.HeadOfGovernment, hogName, c.Stability, false));
        host.AddChild(top);

        // 1792 Divan / Kabine Üyeleri
        bool isOtt = c.Tag == "OTT";
        string councilHeading = isOtt ? "DÎVÂN-I HÜMÂYÛN (1792)" : "KRALİYET / DEVLET KABİNESİ (1792)";
        var roles = isOtt
            ? new (string Office, string Duty, string Lean)[]
            {
                ("Sadrazam", "Mutlak vekil ve genel idare", "Reformcu"),
                ("Şeyhülislam", "Şer'i fetva ve hukuki meşruiyet", "Muhafazakâr"),
                ("Reîsülküttâb", "Dışişleri ve diplomasi yazışmaları", "Pragmatik"),
                ("Defterdar", "Devlet kayıtları ve mali denge", "Düzen Yanlısı"),
                ("Kaptân-ı Deryâ", "Donanma ve deniz eyaletleri", "Yenilikçi"),
                ("Nişancı", "Ferman ve kanunnamelerin tasdiki", "Gelenekçi")
            }
            : new (string Office, string Duty, string Lean)[]
            {
                ("Başvekil / Şansölye", "Kabine eşgüdümü ve yürütme", "Merkeziyetçi"),
                ("Dışişleri Bakanı", "Antlaşmalar ve elçilikler", "Pragmatik"),
                ("İçişleri Bakanı", "Eyalet idaresi ve kamu düzeni", "Düzen Yanlısı"),
                ("Adalet Bakanı", "Yüksek yargı ve kanun düzeni", "Hukukçu"),
                ("Savaş Bakanı", "Askerî teşkilat ve lojistik", "Otoriter"),
                ("Hazine Nazırı", "Bütçe disiplini ve saray harcamaları", "Tedbirli")
            };

        var card = PoliticsUi.Card(councilHeading, out var cb);
        var cols = PoliticsUi.Columns(12);
        var left = PoliticsUi.Col(6);
        var right = PoliticsUi.Col(6);

        for (int i = 0; i < roles.Length; i++)
        {
            var r = roles[i];
            var rCard = PoliticsUi.Card("", out var rb, PoliticsUi.BgCardAlt, 9f);
            var row = new HBoxContainer();
            var title = PoliticsUi.Text(r.Office, 13, PoliticsUi.Ink);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(title);
            row.AddChild(PoliticsUi.Badge(r.Lean, r.Lean is "Reformcu" or "Yenilikçi" ? PoliticsUi.Green : PoliticsUi.Amber));
            rb.AddChild(row);
            rb.AddChild(PoliticsUi.Text(r.Duty, 11, PoliticsUi.Muted, wrap: true));
            if (i % 2 == 0) left.AddChild(rCard);
            else right.AddChild(rCard);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        cb.AddChild(cols);
        host.AddChild(card);
    }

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
