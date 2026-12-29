using System;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 1: Siyasi Genel Bakış (KPI şeridi, liderlik özeti, iktidar dengesi ve hızlı geçişler).</summary>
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

        // Sağ: Rejim Özeti
        var sysCard = PoliticsUi.Card("YÖNETİM SİSTEMİ ÖZETİ", out var sb);
        sb.AddChild(PoliticsUi.Text(PoliticsUi.RegimeNameTr(c.Regime), 16, PoliticsUi.Ink));
        sb.AddChild(PoliticsUi.Text(PoliticsUi.RegimeDescTr(c.Regime), 12, PoliticsUi.Muted, wrap: true));
        sb.AddChild(PoliticsUi.Divider());
        PoliticsUi.AddMeter(sb, "İktidar Koalisyonu (Saray / Bürokrasi)", System.Math.Clamp(legit - 4, 30, 88), 11f, PoliticsUi.FillGood);
        PoliticsUi.AddMeter(sb, "Gelenekçi / Muhalefet Baskısı", System.Math.Clamp(100 - stab + 6, 12, 75), 11f, PoliticsUi.FillBad);
        right.AddChild(sysCard);

        cols.AddChild(left);
        cols.AddChild(right);
        host.AddChild(cols);
    }
}
