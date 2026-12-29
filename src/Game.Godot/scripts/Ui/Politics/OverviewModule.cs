using System;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 1: Siyasi Genel Bakış — tam genişlikte dengeli 3'lü başlık, karar hattı ve lâyiha kartları.</summary>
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

        // --- Üst 3 Eşit Genişlikte İmparatorluk Özet Kartı ---
        var kpis = PoliticsUi.Columns(14);

        var k1 = PoliticsUi.Card("YÖNETİM BİÇİMİ", out var k1b, PoliticsUi.BgCardAlt, 14f, PoliticsUi.BorderGold);
        k1.SizeFlagsStretchRatio = 1f;
        var k1Row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        k1Row.AddThemeConstantOverride("separation", 12);
        k1Row.AddChild(PoliticsUi.Icon("ig_palace.png", 44f));
        var k1Txt = PoliticsUi.Col(2);
        k1Txt.AddChild(PoliticsUi.Text(PoliticsUi.RegimeNameTr(c.Regime), 20, PoliticsUi.Gold, wrap: true, shadow: true));
        k1Txt.AddChild(PoliticsUi.Text(
            c.IsSubject ? $"Bağlı Devlet ({st.Countries[c.OverlordId].DisplayName})" : "Bağımsız Egemen Devlet",
            11, PoliticsUi.Muted));
        k1Row.AddChild(k1Txt);
        k1b.AddChild(k1Row);
        kpis.AddChild(k1);

        var k2 = PoliticsUi.Card("SİYASİ İSTİKRAR", out var k2b, PoliticsUi.BgCardAlt, 14f, stab >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid);
        k2.SizeFlagsStretchRatio = 1f;
        var k2Top = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var k2Val = PoliticsUi.Text($"%{stab}", 26, stab >= 60 ? PoliticsUi.Green : (stab >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad), shadow: true);
        k2Val.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        k2Top.AddChild(k2Val);
        k2Top.AddChild(PoliticsUi.Badge(stab >= 60 ? "Düzen Sağlam" : (stab >= 35 ? "Kırılgan" : "Kritik"),
            stab >= 60 ? PoliticsUi.Green : (stab >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad)));
        k2b.AddChild(k2Top);
        PoliticsUi.AddMeter(k2b, "Devlet Düzeni", stab, 10f);
        kpis.AddChild(k2);

        var k3 = PoliticsUi.Card("HÜKÜMET MEŞRUİYETİ", out var k3b, PoliticsUi.BgCardAlt, 14f, legit >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid);
        k3.SizeFlagsStretchRatio = 1f;
        var k3Top = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var k3Val = PoliticsUi.Text($"%{legit}", 26, legit >= 60 ? PoliticsUi.Green : (legit >= 35 ? PoliticsUi.Amber : PoliticsUi.Bad), shadow: true);
        k3Val.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        k3Top.AddChild(k3Val);
        k3Top.AddChild(PoliticsUi.Badge(legit >= 60 ? "Kabul Görüyor" : "Baskı Altında",
            legit >= 60 ? PoliticsUi.Green : PoliticsUi.Amber));
        k3b.AddChild(k3Top);
        PoliticsUi.AddMeter(k3b, "Siyasi Meşruiyet", legit, 10f);
        kpis.AddChild(k3);

        host.AddChild(kpis);
        host.AddChild(PoliticsUi.OrnamentDivider());

        // --- Ana İki Simetrik Sütun ---
        var cols = PoliticsUi.Columns(14);
        var left = PoliticsUi.Col(12);
        var right = PoliticsUi.Col(12);

        // Sol 1: Devlet Liderleri (Mini Madalyonlu Kartlar)
        var leadCard = PoliticsUi.Card("SARAY VE YÜRÜTME", out var lb);
        var lPair = PoliticsUi.Columns(10);
        lPair.AddChild(MiniLeader(c.HeadOfState.Title, hosName, new Color(0.28f, 0.09f, 0.09f, 1f)));
        lPair.AddChild(MiniLeader(c.HeadOfGovernment.Title, hogName, new Color(0.09f, 0.22f, 0.18f, 1f)));
        lb.AddChild(lPair);

        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteBox = PoliticsUi.SoftCard(out var nb, PoliticsUi.BgRecessed, PoliticsUi.GoldDeep, 10f, 8f);
            nb.AddChild(PoliticsUi.Text(note, 11, PoliticsUi.Ink, wrap: true));
            lb.AddChild(noteBox);
        }
        left.AddChild(leadCard);

        // Sol 2 (Osmanlı): Görsel Karar Süreci Hattı
        if (isOtt)
        {
            var flowCard = PoliticsUi.Card("FERMAN VE KARAR SÜRECİ (1792)", out var fb);
            var flow = PoliticsUi.Columns(8);
            flow.AddChild(FlowStep("1", "Telhis / Takrir", "Bâb-ı Âli arzı", PoliticsUi.Gold));
            var a1 = PoliticsUi.Text("›", 22, PoliticsUi.GoldDeep);
            a1.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            flow.AddChild(a1);
            flow.AddChild(FlowStep("2", "Hatt-ı Hümâyûn", "III. Selim onayı", PoliticsUi.Green));
            var a2 = PoliticsUi.Text("›", 22, PoliticsUi.GoldDeep);
            a2.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            flow.AddChild(a2);
            flow.AddChild(FlowStep("3", "Ferman / Berât", "Dîvân Kalemleri", PoliticsUi.Amber));
            fb.AddChild(flow);
            left.AddChild(flowCard);
        }

        // Sol 3: Aktif Gündem & Hızlı Geçiş
        var agendaCard = PoliticsUi.Card("SİYASİ GÜNDEM VE HIZLI GEÇİŞ", out var ab);
        var agendaBanner = PoliticsUi.SoftCard(out var agb, PoliticsUi.BgRecessed,
            string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.BorderSoft : PoliticsUi.Gold, 10f, 8f);
        agb.AddChild(PoliticsUi.Text(
            string.IsNullOrEmpty(activeAgenda)
                ? "Şu anda gündemde aktif bir yasa tasarısı yok."
                : $"Gündemdeki Reform:  {activeAgenda}",
            12,
            string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.Muted : PoliticsUi.Gold,
            wrap: true));
        ab.AddChild(agendaBanner);

        var navRow = PoliticsUi.Columns(8);
        var b1 = PoliticsUi.Btn("Kabine", () => navigateTo(PoliticsWindow.ModuleTab.Cabinet), 11, iconFile: "tab_cabinet.png");
        b1.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var b2 = PoliticsUi.Btn("Yasalar", () => navigateTo(PoliticsWindow.ModuleTab.Laws), 11, iconFile: "tab_laws.png");
        b2.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var b3 = PoliticsUi.Btn("Çıkar Grupları", () => navigateTo(PoliticsWindow.ModuleTab.InterestGroups), 11, iconFile: "tab_groups.png");
        b3.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        navRow.AddChild(b1);
        navRow.AddChild(b2);
        navRow.AddChild(b3);
        ab.AddChild(navRow);
        left.AddChild(agendaCard);

        // Sağ 1: Yönetim Sistemi ve Güç Dengesi
        var sysCard = PoliticsUi.Card("YÖNETİM SİSTEMİ VE GÜÇ DENGESİ", out var sb);
        sb.AddChild(PoliticsUi.Text(PoliticsUi.RegimeDescTr(c.Regime), 12, PoliticsUi.Muted, wrap: true));
        PoliticsUi.AddMeter(sb, "İktidar Koalisyonu (Saray / Bürokrasi)", System.Math.Clamp(legit - 4, 30, 88), 11f, PoliticsUi.FillGood);
        PoliticsUi.AddMeter(sb, "Gelenekçi / Muhalefet Baskısı", System.Math.Clamp(100 - stab + 6, 12, 75), 11f, PoliticsUi.FillBad);
        right.AddChild(sysCard);

        // Sağ 2 (Osmanlı): 1792 Lâyiha Akımları (Renkli Şeritli 3 Kart)
        if (isOtt)
        {
            var layihaCard = PoliticsUi.Card("1792 LÂYİHA REFORM AKIMLARI", out var lcb);
            lcb.AddChild(AccentNote("Gelenekçi Islahatçılar",
                "Klasik Kanun-ı Kadîm düzenine dönüş (Koca Yusuf Paşa çevresi).",
                PoliticsUi.Amber));
            lcb.AddChild(AccentNote("Kısmi / Sentezci Reformcular",
                "Yeniçeri Ocağı'nı kaldırmadan Avrupa talim ve silahları (Abdullah Birrî, Mehmed Şerif).",
                PoliticsUi.FillGood));
            lcb.AddChild(AccentNote("Radikal / Kurumsal Modernistler",
                "Ayrı finansmanlı Nizâm-ı Cedîd ordusu ve modern bürokrasi (Tatarcık Abdullah, Ebûbekir Râtıb, Mehmed Râşid).",
                PoliticsUi.Gold));
            right.AddChild(layihaCard);

            // Sağ 3: Kriz Mekanizmaları (3 Mührü Anımsatan Kart)
            var crisisCard = PoliticsUi.Card("KRİZ MEKANİZMALARI", out var crb);
            var crRow = PoliticsUi.Columns(8);
            crRow.AddChild(CrisisPill("Ulema Fetvası", "Hal' mekanizması", PoliticsUi.Bad));
            crRow.AddChild(CrisisPill("Kazan Kaldırma", "Yeniçeri ayaklanması", PoliticsUi.Bad));
            crRow.AddChild(CrisisPill("Âyân İtaatsizliği", "Vergi / asker reddi", PoliticsUi.Amber));
            crb.AddChild(crRow);
            right.AddChild(crisisCard);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        host.AddChild(cols);
    }

    private static PanelContainer MiniLeader(string title, string name, Color coreTint)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.BgCardAlt, null, 10f, 8f);
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        string initial = name.Length > 0 ? name[0].ToString().ToUpperInvariant() : "?";
        row.AddChild(PoliticsUi.MedallionCircle(initial, 42f, coreTint));
        var col = PoliticsUi.Col(1);
        col.Alignment = BoxContainer.AlignmentMode.Center;
        col.AddChild(PoliticsUi.Text(title.ToUpperInvariant(), 9, PoliticsUi.MutedSoft));
        col.AddChild(PoliticsUi.Text(name, 14, PoliticsUi.Gold, wrap: true, shadow: true));
        row.AddChild(col);
        box.AddChild(row);
        return card;
    }

    private static PanelContainer FlowStep(string stepNo, string title, string sub, Color accent)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.BgRecessed, accent, 8f, 7f);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 5);
        top.AddChild(PoliticsUi.Text(stepNo + ".", 12, accent, shadow: true));
        top.AddChild(PoliticsUi.Text(title, 11, PoliticsUi.Ink, wrap: true));
        box.AddChild(top);
        box.AddChild(PoliticsUi.Text(sub, 10, PoliticsUi.MutedSoft, wrap: true));
        return card;
    }

    private static PanelContainer AccentNote(string title, string desc, Color accent)
    {
        var card = PoliticsUi.SoftCard(out var box, PoliticsUi.BgRecessed, accent, 10f, 7f);
        box.AddChild(PoliticsUi.Text(title, 12, PoliticsUi.Gold, wrap: true));
        box.AddChild(PoliticsUi.Text(desc, 11, PoliticsUi.Muted, wrap: true));
        return card;
    }

    private static PanelContainer CrisisPill(string title, string sub, Color accent)
    {
        var card = PoliticsUi.SoftCard(out var box, new Color(accent.R * 0.16f, accent.G * 0.10f, accent.B * 0.10f, 0.90f), accent, 8f, 7f);
        box.AddChild(PoliticsUi.Text(title, 11, accent, wrap: true));
        box.AddChild(PoliticsUi.Text(sub, 10, PoliticsUi.Muted, wrap: true));
        return card;
    }
}
