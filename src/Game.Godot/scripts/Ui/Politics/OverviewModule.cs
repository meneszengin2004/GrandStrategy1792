using System;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 1: Siyasi Genel Bakış — Victoria 3 parşömen görünümünde tüm 1792 verileri korunarak.</summary>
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

        // --- Üst 3 Eşit Genişlikte Özet Satır Kartı ---
        var kpis = PoliticsUi.Columns(12);

        var k1 = PoliticsUi.Card("YÖNETİM BİÇİMİ", out var k1b, PoliticsUi.ParchmentCardAlt, 12f, PoliticsUi.ChromeBorder);
        var k1Row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        k1Row.AddThemeConstantOverride("separation", 10);
        k1Row.AddChild(PoliticsUi.Icon("ig_palace.png", 40f));
        var k1Txt = PoliticsUi.Col(2);
        k1Txt.AddChild(PoliticsUi.Text(PoliticsUi.RegimeNameTr(c.Regime), 18, PoliticsUi.Ink, wrap: true));
        k1Txt.AddChild(PoliticsUi.Text(
            c.IsSubject ? $"Bağlı Devlet ({st.Countries[c.OverlordId].DisplayName})" : "Bağımsız Egemen Devlet",
            11, PoliticsUi.Muted));
        k1Row.AddChild(k1Txt);
        k1b.AddChild(k1Row);
        kpis.AddChild(k1);

        var k2 = PoliticsUi.Card("SİYASİ İSTİKRAR", out var k2b, PoliticsUi.ParchmentCardAlt, 12f, stab >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid);
        var k2Top = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var k2Val = PoliticsUi.Text($"%{stab}", 24, stab >= 60 ? PoliticsUi.Green : (stab >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad));
        k2Val.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        k2Top.AddChild(k2Val);
        k2Top.AddChild(PoliticsUi.Badge(stab >= 60 ? "Düzen Sağlam" : (stab >= 35 ? "Kırılgan" : "Kritik"),
            stab >= 60 ? PoliticsUi.Green : (stab >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad)));
        k2b.AddChild(k2Top);
        PoliticsUi.AddMeter(k2b, "Devlet Düzeni", stab, 9f);
        kpis.AddChild(k2);

        var k3 = PoliticsUi.Card("HÜKÜMET MEŞRUİYETİ", out var k3b, PoliticsUi.ParchmentCardAlt, 12f, legit >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid);
        var k3Top = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var k3Val = PoliticsUi.Text($"%{legit}", 24, legit >= 60 ? PoliticsUi.Green : (legit >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad));
        k3Val.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        k3Top.AddChild(k3Val);
        k3Top.AddChild(PoliticsUi.Badge(legit >= 60 ? "Kabul Görüyor" : "Baskı Altında",
            legit >= 60 ? PoliticsUi.Green : PoliticsUi.Amber));
        k3b.AddChild(k3Top);
        PoliticsUi.AddMeter(k3b, "Siyasi Meşruiyet", legit, 9f);
        kpis.AddChild(k3);

        host.AddChild(kpis);

        // --- Ana İki Sütun ---
        var cols = PoliticsUi.Columns(14);
        var left = PoliticsUi.Col(11);
        var right = PoliticsUi.Col(11);

        // Sol: Saray ve Yürütme
        var leadCard = PoliticsUi.Card("SARAY VE YÜRÜTME", out var lb);
        var lPair = PoliticsUi.Columns(10);
        lPair.AddChild(MiniLeader(c.HeadOfState.Title, hosName, new Color(0.36f, 0.14f, 0.14f, 1f)));
        lPair.AddChild(MiniLeader(c.HeadOfGovernment.Title, hogName, new Color(0.14f, 0.28f, 0.23f, 1f)));
        lb.AddChild(lPair);

        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteBox = PoliticsUi.SoftCard(out var nb, PoliticsUi.ParchmentCard, PoliticsUi.ChromeBorder, 10f, 8f);
            nb.AddChild(PoliticsUi.Text(note, 11, PoliticsUi.InkSoft, wrap: true));
            lb.AddChild(noteBox);
        }
        left.AddChild(leadCard);

        // Sol: Karar Süreci (1792)
        if (isOtt)
        {
            var flowCard = PoliticsUi.Card("KARAR SÜRECİ (1792)", out var fb);
            var flow = PoliticsUi.Columns(6);
            flow.AddChild(FlowStep("1", "Telhis / Takrir", "Bâb-ı Âli", PoliticsUi.Amber));
            var a1 = PoliticsUi.Text("›", 20, PoliticsUi.Muted);
            a1.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            flow.AddChild(a1);
            flow.AddChild(FlowStep("2", "Hatt-ı Hümâyûn", "III. Selim", PoliticsUi.Green));
            var a2 = PoliticsUi.Text("›", 20, PoliticsUi.Muted);
            a2.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            flow.AddChild(a2);
            flow.AddChild(FlowStep("3", "Ferman / Berât", "Dîvân Kalemleri", PoliticsUi.InkSoft));
            fb.AddChild(flow);
            left.AddChild(flowCard);
        }

        // Sol: Aktif Gündem & Hızlı Geçiş
        var agendaCard = PoliticsUi.Card("SİYASİ GÜNDEM VE HIZLI GEÇİŞ", out var ab);
        var agendaBox = PoliticsUi.SoftCard(out var agb, PoliticsUi.ParchmentCard,
            string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.ParchmentBorder : PoliticsUi.FillMid, 10f, 8f);
        agb.AddChild(PoliticsUi.Text(
            string.IsNullOrEmpty(activeAgenda)
                ? "Şu anda gündemde aktif bir yasa tasarısı yok."
                : $"Gündemdeki Reform:  {activeAgenda}",
            12,
            string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.Muted : PoliticsUi.Ink,
            wrap: true));
        ab.AddChild(agendaBox);

        var navRow = PoliticsUi.Columns(8);
        var b1 = PoliticsUi.Btn("Kabine", () => navigateTo(PoliticsWindow.ModuleTab.Cabinet), 11);
        b1.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var b2 = PoliticsUi.Btn("Yasalar", () => navigateTo(PoliticsWindow.ModuleTab.Laws), 11);
        b2.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var b3 = PoliticsUi.Btn("Çıkar Grupları", () => navigateTo(PoliticsWindow.ModuleTab.InterestGroups), 11);
        b3.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        navRow.AddChild(b1);
        navRow.AddChild(b2);
        navRow.AddChild(b3);
        ab.AddChild(navRow);
        left.AddChild(agendaCard);

        // Sağ: Yönetim Sistemi ve Güç Dengesi
        var sysCard = PoliticsUi.Card("YÖNETİM SİSTEMİ VE GÜÇ DENGESİ", out var sb);
        sb.AddChild(PoliticsUi.Text(PoliticsUi.RegimeDescTr(c.Regime), 12, PoliticsUi.InkSoft, wrap: true));
        PoliticsUi.AddMeter(sb, "İktidar Koalisyonu (Saray / Bürokrasi)", System.Math.Clamp(legit - 4, 30, 88), 10f, PoliticsUi.FillGood);
        PoliticsUi.AddMeter(sb, "Gelenekçi / Muhalefet Baskısı", System.Math.Clamp(100 - stab + 6, 12, 75), 10f, PoliticsUi.FillBad);
        right.AddChild(sysCard);

        // Sağ: 1792 Lâyiha Akımları & Kriz Mekanizmaları
        if (isOtt)
        {
            var layihaCard = PoliticsUi.Card("1792 LÂYİHA REFORM AKIMLARI", out var lcb);
            lcb.AddChild(AccentNote("Gelenekçi Islahatçılar",
                "Klasik Kanun-ı Kadîm düzenine dönüş (Koca Yusuf Paşa çevresi).",
                PoliticsUi.FillMid));
            lcb.AddChild(AccentNote("Kısmi / Sentezci Reformcular",
                "Yeniçeri Ocağı'nı kaldırmadan Avrupa talim ve silahları (Abdullah Birrî, Mehmed Şerif).",
                PoliticsUi.FillGood));
            lcb.AddChild(AccentNote("Radikal / Kurumsal Modernistler",
                "Ayrı finansmanlı Nizâm-ı Cedîd ordusu ve modern bürokrasi (Tatarcık Abdullah, Ebûbekir Râtıb, Mehmed Râşid).",
                PoliticsUi.ChromeBorder));
            right.AddChild(layihaCard);

            var crisisCard = PoliticsUi.Card("KRİZ MEKANİZMALARI", out var crb);
            var crRow = PoliticsUi.Columns(8);
            crRow.AddChild(CrisisCard("Ulema Fetvası", "Hal' mekanizması", PoliticsUi.Bad));
            crRow.AddChild(CrisisCard("Kazan Kaldırma", "Yeniçeri ayaklanması", PoliticsUi.Bad));
            crRow.AddChild(CrisisCard("Âyân İtaatsizliği", "Vergi / asker reddi", PoliticsUi.Amber));
            crb.AddChild(crRow);
            right.AddChild(crisisCard);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        host.AddChild(cols);
    }

    private static PanelContainer MiniLeader(string title, string name, Color coreTint)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.ParchmentCard, null, 10f, 8f);
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        string initial = name.Length > 0 ? name[0].ToString().ToUpperInvariant() : "?";
        row.AddChild(PoliticsUi.MedallionCircle(initial, 40f, coreTint));
        var col = PoliticsUi.Col(1);
        col.Alignment = BoxContainer.AlignmentMode.Center;
        col.AddChild(PoliticsUi.Text(title.ToUpperInvariant(), 9, PoliticsUi.Muted));
        col.AddChild(PoliticsUi.Text(name, 14, PoliticsUi.Ink, wrap: true));
        row.AddChild(col);
        box.AddChild(row);
        return card;
    }

    private static PanelContainer FlowStep(string no, string title, string sub, Color accent)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.ParchmentCard, accent, 8f, 6f);
        box.AddChild(PoliticsUi.Text($"{no}. {title}", 11, PoliticsUi.Ink, wrap: true));
        box.AddChild(PoliticsUi.Text(sub, 10, PoliticsUi.Muted, wrap: true));
        return card;
    }

    private static PanelContainer AccentNote(string title, string desc, Color accent)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.ParchmentCard, accent, 10f, 7f);
        box.AddChild(PoliticsUi.Text(title, 12, PoliticsUi.Ink, wrap: true));
        box.AddChild(PoliticsUi.Text(desc, 11, PoliticsUi.InkSoft, wrap: true));
        return card;
    }

    private static PanelContainer CrisisCard(string title, string sub, Color accent)
    {
        var bg = new Color(accent.R * 0.14f + 0.86f * 0.90f, accent.G * 0.10f + 0.90f * 0.85f, accent.B * 0.10f + 0.90f * 0.76f, 1f);
        var card = PoliticsUi.SoftCard(out var box, bg, accent, 8f, 6f);
        box.AddChild(PoliticsUi.Text(title, 11, accent, wrap: true));
        box.AddChild(PoliticsUi.Text(sub, 10, PoliticsUi.InkSoft, wrap: true));
        return card;
    }
}
