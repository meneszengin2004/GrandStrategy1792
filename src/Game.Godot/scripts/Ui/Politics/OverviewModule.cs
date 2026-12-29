using System;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 1: Siyasi Genel Bakış (KPI şeridi, liderlik özeti, karar süreci, lâyiha akımları ve kriz mekanizmaları).</summary>
public static class OverviewModule
{
    public static void Build(
        VBoxContainer host,
        SimState st,
        CountryState c,
        string loreLeaders,
        string note,
        Action<PoliticsWindow.ModuleTab> navigateTo,
        string? activeAgenda)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        int stab = PoliticsUi.Pct(c.Stability);
        int legit = PoliticsUi.Pct(c.HeadOfState.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(stab + 12, 20, 95);
        bool isOtt = c.Tag == "OTT";

        // --- Üst KPI Şeridi ---
        var kpis = PoliticsUi.Columns(12);

        var k1 = PoliticsUi.Card("YÖNETİM BİÇİMİ", out var k1b, PoliticsUi.BgCardAlt, 12f);
        k1b.AddChild(PoliticsUi.Text(PoliticsUi.RegimeNameTr(c.Regime), 18, PoliticsUi.Ink, wrap: true));
        k1b.AddChild(PoliticsUi.Text(c.IsSubject ? $"Bağlı Devlet ({st.Countries[c.OverlordId].DisplayName})" : "Bağımsız Egemen Devlet", 11, PoliticsUi.Muted));
        kpis.AddChild(k1);

        var k2 = PoliticsUi.Card("SİYASİ İSTİKRAR", out var k2b, PoliticsUi.BgCardAlt, 12f);
        k2b.AddChild(PoliticsUi.Text($"%{stab}", 20, stab >= 60 ? PoliticsUi.Green : (stab >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad)));
        PoliticsUi.AddMeter(k2b, stab >= 60 ? "Düzen Sağlam" : (stab >= 35 ? "Kırılgan Denge" : "Huzursuzluk Yüksek"), stab, 9f);
        kpis.AddChild(k2);

        var k3 = PoliticsUi.Card("MEŞRUİYET", out var k3b, PoliticsUi.BgCardAlt, 12f);
        k3b.AddChild(PoliticsUi.Text($"%{legit}", 20, legit >= 60 ? PoliticsUi.Green : (legit >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad)));
        PoliticsUi.AddMeter(k3b, legit >= 60 ? "Hükümet Kabul Görüyor" : "Meşruiyet Baskısı", legit, 9f);
        kpis.AddChild(k3);

        host.AddChild(kpis);

        // --- Ana İki Sütun ---
        var cols = PoliticsUi.Columns(14);
        var left = PoliticsUi.Col(12);
        var right = PoliticsUi.Col(12);

        // Sol: Devlet Liderleri
        var leadCard = PoliticsUi.Card("DEVLET BAŞKANI VE YÜRÜTME", out var lb);
        var lg = PoliticsUi.Grid();
        PoliticsUi.Row(lg, c.HeadOfState.Title, hosName);
        PoliticsUi.Row(lg, c.HeadOfGovernment.Title, hogName);
        PoliticsUi.Row(lg, "Yürütme", c.Regime == RegimeType.AbsoluteMonarchy ? "Saray ve Divan / Kabine" : "Hükümet / Meclis");
        PoliticsUi.Row(lg, "Yasama", c.Regime is RegimeType.ParliamentaryRepublic or RegimeType.ConstitutionalMonarchy ? "Temsili Meclis" : "Ferman / Hükümdar İradesi");
        lb.AddChild(lg);
        if (!string.IsNullOrWhiteSpace(note))
        {
            lb.AddChild(PoliticsUi.Divider());
            lb.AddChild(PoliticsUi.Text(note, 12, PoliticsUi.Muted, wrap: true));
        }
        left.AddChild(leadCard);

        // Sol: Aktif Gündem & Hızlı Geçişler
        var navCard = PoliticsUi.Card("SİYASİ GÜNDEM VE HIZLI GEÇİŞ", out var nb);
        nb.AddChild(PoliticsUi.Text(
            string.IsNullOrEmpty(activeAgenda)
                ? "Şu anda gündemde aktif bir yasa tasarısı yok."
                : $"Aktif Gündem: {activeAgenda}",
            12,
            string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.Muted : PoliticsUi.Gold,
            wrap: true));
        var navRow = new HBoxContainer();
        navRow.AddThemeConstantOverride("separation", 6);
        navRow.AddChild(PoliticsUi.Btn("Kabineyi İncele", () => navigateTo(PoliticsWindow.ModuleTab.Cabinet), 11));
        navRow.AddChild(PoliticsUi.Btn("Yasalar & Reform", () => navigateTo(PoliticsWindow.ModuleTab.Laws), 11));
        navRow.AddChild(PoliticsUi.Btn("Çıkar Grupları", () => navigateTo(PoliticsWindow.ModuleTab.InterestGroups), 11));
        nb.AddChild(navRow);
        left.AddChild(navCard);

        // Sol (Osmanlı): Karar Süreci
        if (isOtt)
        {
            var flowCard = PoliticsUi.Card("KARAR SÜRECİ (1792)", out var fb, PoliticsUi.BgCardAlt, 12f);
            var flowRow = new HBoxContainer();
            flowRow.AddThemeConstantOverride("separation", 6);
            flowRow.AddChild(PoliticsUi.Badge("Telhis / Takrir (Bâb-ı Âli)", PoliticsUi.Gold));
            flowRow.AddChild(PoliticsUi.Text("→", 13, PoliticsUi.Muted));
            flowRow.AddChild(PoliticsUi.Badge("Hatt-ı Hümâyûn (III. Selim)", PoliticsUi.Green));
            flowRow.AddChild(PoliticsUi.Text("→", 13, PoliticsUi.Muted));
            flowRow.AddChild(PoliticsUi.Badge("Ferman / Berât (Dîvân)", PoliticsUi.Amber));
            fb.AddChild(flowRow);
            left.AddChild(flowCard);
        }

        // Sağ: Rejim Özeti
        var sysCard = PoliticsUi.Card("YÖNETİM SİSTEMİ ÖZETİ", out var sb);
        sb.AddChild(PoliticsUi.Text(PoliticsUi.RegimeNameTr(c.Regime), 16, PoliticsUi.Ink));
        sb.AddChild(PoliticsUi.Text(PoliticsUi.RegimeDescTr(c.Regime), 12, PoliticsUi.Muted, wrap: true));
        sb.AddChild(PoliticsUi.Divider());
        PoliticsUi.AddMeter(sb, "İktidar Koalisyonu (Saray / Bürokrasi)", System.Math.Clamp(legit - 4, 30, 88), 11f, PoliticsUi.FillGood);
        PoliticsUi.AddMeter(sb, "Gelenekçi / Muhalefet Baskısı", System.Math.Clamp(100 - stab + 6, 12, 75), 11f, PoliticsUi.FillBad);
        right.AddChild(sysCard);

        // Sağ (Osmanlı): 1792 Lâyiha Akımları & Kriz Mekanizmaları
        if (isOtt)
        {
            var layihaCard = PoliticsUi.Card("1792 LÂYİHA REFORM AKIMLARI", out var lcb, PoliticsUi.BgCardAlt, 12f);
            var lg2 = PoliticsUi.Grid(12, 5);
            PoliticsUi.Row(lg2, "Gelenekçi Islahatçılar", "Klasik Kanun-ı Kadîm düzenine dönüş (Koca Yusuf Paşa çevresi).");
            PoliticsUi.Row(lg2, "Kısmi / Sentezci", "Yeniçeri Ocağı'nı kaldırmadan Avrupa talim ve silahları (Abdullah Birrî, Mehmed Şerif).");
            PoliticsUi.Row(lg2, "Radikal Modernistler", "Ayrı finansmanlı Nizâm-ı Cedîd ordusu ve modern bürokrasi (Tatarcık Abdullah, Ebûbekir Râtıb, Mehmed Râşid).");
            lcb.AddChild(lg2);
            right.AddChild(layihaCard);

            var crisisCard = PoliticsUi.Card("KRİZ MEKANİZMALARI", out var crb, PoliticsUi.BgCardAlt, 12f);
            var crRow = new HBoxContainer();
            crRow.AddThemeConstantOverride("separation", 6);
            crRow.AddChild(PoliticsUi.Badge("Ulema Fetvası (Hal')", PoliticsUi.Bad));
            crRow.AddChild(PoliticsUi.Badge("Kazan Kaldırma", PoliticsUi.Bad));
            crRow.AddChild(PoliticsUi.Badge("Âyân İtaatsizliği", PoliticsUi.Amber));
            crb.AddChild(crRow);
            right.AddChild(crisisCard);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        host.AddChild(cols);
    }
}
