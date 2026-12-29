using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Modül 1: Genel Bakış — Ekran Görüntüsü (113) Victoria 3 düzeni:
/// Üstte tam genişlikte ikonlu güç şeridi; altta Sol = Sultanlık/Portre | Orta = İstikrar & Gruplar | Sağ = Akımlar & Kriz.
/// </summary>
public static class OverviewModule
{
    public static void Build(
        VBoxContainer host,
        SimState st,
        CountryState c,
        string loreLeaders,
        string note,
        Action<PoliticsWindow.ModuleTab> navigateTo,
        string? activeAgenda,
        IReadOnlyList<(string Name, string IconFile, Color Color, int Clout, bool InGov)> groups)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        int stab = PoliticsUi.Pct(c.Stability);
        int legit = PoliticsUi.Pct(c.HeadOfState.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(stab + 12, 20, 95);
        bool isOtt = c.Tag == "OTT";

        // --- Üst Tam Genişlik İkonlu Güç Dağılımı Şeridi (Victoria 3 Clout Strip) ---
        var cloutFrame = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cloutFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.BgPanel, PoliticsUi.Brass, 1, 3f, 2));
        var cloutBar = new HBoxContainer { CustomMinimumSize = new Vector2(0f, 34f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cloutBar.AddThemeConstantOverride("separation", 2);
        int totalClout = System.Math.Max(1, groups.Sum(g => g.Clout));
        foreach (var g in groups)
        {
            var seg = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsStretchRatio = g.Clout / (float)totalClout,
                TooltipText = $"{g.Name}: %{g.Clout} ({(g.InGov ? "İktidarda" : "Muhalefette")})"
            };
            var bg = new Color(g.Color.R, g.Color.G, g.Color.B, g.InGov ? 0.86f : 0.42f);
            seg.AddThemeStyleboxOverride("panel", PoliticsUi.Box(bg, PoliticsUi.BrassSoft, 1, 0f, 1));
            var center = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            center.AddThemeConstantOverride("separation", 4);
            center.AddChild(PoliticsUi.Icon(g.IconFile, 24f));
            if (g.Clout >= 12)
                center.AddChild(PoliticsUi.Text($"%{g.Clout}", 11, PoliticsUi.Ink, shadow: true));
            seg.AddChild(center);
            cloutBar.AddChild(seg);
        }
        cloutFrame.AddChild(cloutBar);
        host.AddChild(cloutFrame);

        // --- 3 Sütunlu Victoria 3 Genel Bakış (Ekran Görüntüsü 113) ---
        var cols = PoliticsUi.Columns(12);

        // SÜTUN 1: Sultanlık / Hükümdar Portre Sütunu
        var col1 = PoliticsUi.ColumnSection(
            isOtt ? "Sultanlık" : PoliticsUi.RegimeNameTr(c.Regime),
            out var b1);
        col1.SizeFlagsStretchRatio = 1.0f;

        var legitTop = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var lt = PoliticsUi.Text($"Meşruiyet  %{legit}", 12, PoliticsUi.Gold);
        lt.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        legitTop.AddChild(lt);
        legitTop.AddChild(PoliticsUi.Text(legit >= 60 ? "Güçlü" : "Tartışmalı", 11, legit >= 60 ? PoliticsUi.Green : PoliticsUi.Amber));
        b1.AddChild(legitTop);
        b1.AddChild(PoliticsUi.ThinBar(legit, legit >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid, 8f));

        // Büyük dikey portre + sağ alt köşede küçük Sadrazam bilgisi
        var portWrap = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        portWrap.AddThemeConstantOverride("separation", 8);
        var portRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        portRow.AddChild(PoliticsUi.PortraitFrame(isOtt ? "selim_iii" : "hos_default", hosName, 168f, 224f));
        portWrap.AddChild(portRow);

        var hosInfo = PoliticsUi.RowCard(out var hb, PoliticsUi.Brass, PoliticsUi.BgRow, 10f, 7f);
        hb.AddChild(PoliticsUi.Text(c.HeadOfState.Title, 10, PoliticsUi.Muted));
        hb.AddChild(PoliticsUi.Text(hosName, 16, PoliticsUi.Ink, wrap: true));
        hb.AddChild(PoliticsUi.Divider());
        var hogRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hogRow.AddThemeConstantOverride("separation", 8);
        hogRow.AddChild(PoliticsUi.PortraitFrame(isOtt ? "koca_yusuf_pasa" : "hog_default", hogName, 36f, 48f));
        var hogCol = PoliticsUi.Col(1);
        hogCol.AddChild(PoliticsUi.Text(c.HeadOfGovernment.Title, 10, PoliticsUi.Muted));
        hogCol.AddChild(PoliticsUi.Text(hogName, 13, PoliticsUi.Gold, wrap: true));
        hogRow.AddChild(hogCol);
        hb.AddChild(hogRow);
        portWrap.AddChild(hosInfo);
        b1.AddChild(portWrap);

        if (!string.IsNullOrWhiteSpace(note))
        {
            var noteRow = PoliticsUi.RowCard(out var nb, PoliticsUi.BrassSoft, PoliticsUi.BgPanel, 9f, 6f);
            nb.AddChild(PoliticsUi.Text(note, 10, PoliticsUi.Muted, wrap: true));
            b1.AddChild(noteRow);
        }
        cols.AddChild(col1);

        // SÜTUN 2: İstikrar ve Çıkar Grupları Özet Şeridi
        var col2 = PoliticsUi.ColumnSection("İstikrar ve Gruplar", out var b2);
        col2.SizeFlagsStretchRatio = 1.05f;

        var stabCard = PoliticsUi.RowCard(out var sb, stab >= 60 ? PoliticsUi.FillGood : PoliticsUi.FillMid);
        PoliticsUi.AddMeter(sb, "Siyasi İstikrar", stab, 9f);
        PoliticsUi.AddMeter(sb, "İktidar Koalisyonu (Saray / Bürokrasi)", System.Math.Clamp(legit - 4, 30, 88), 8f, PoliticsUi.FillGood);
        PoliticsUi.AddMeter(sb, "Gelenekçi / Muhalefet Baskısı", System.Math.Clamp(100 - stab + 6, 12, 75), 8f, PoliticsUi.FillBad);
        b2.AddChild(stabCard);

        foreach (var g in groups)
        {
            var gr = PoliticsUi.RowCard(out var gb, g.Color, PoliticsUi.BgRow, 8f, 6f);
            var gRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            gRow.AddThemeConstantOverride("separation", 8);
            gRow.AddChild(PoliticsUi.Icon(g.IconFile, 30f));
            var gc = PoliticsUi.Col(3);
            var topLine = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var gName = PoliticsUi.Text(g.Name, 11, PoliticsUi.Ink, wrap: true);
            gName.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            topLine.AddChild(gName);
            topLine.AddChild(PoliticsUi.Text($"%{g.Clout}", 11, g.InGov ? PoliticsUi.Gold : PoliticsUi.Muted));
            gc.AddChild(topLine);
            gc.AddChild(PoliticsUi.ThinBar(g.Clout, g.Color, 5f));
            gRow.AddChild(gc);
            gb.AddChild(gRow);
            b2.AddChild(gr);
        }
        cols.AddChild(col2);

        // SÜTUN 3: Siyasi Akımlar, Karar Süreci & Kriz Mekanizmaları
        var col3 = PoliticsUi.ColumnSection("Siyasi Akımlar ve Kararlar", out var b3);
        col3.SizeFlagsStretchRatio = 1.25f;

        if (isOtt)
        {
            // Karar Süreci
            var flowRow = PoliticsUi.RowCard(out var fb, PoliticsUi.Brass, PoliticsUi.BgRow, 10f, 8f);
            fb.AddChild(PoliticsUi.Text("KARAR SÜRECİ (1792)", 10, PoliticsUi.Gold));
            var steps = PoliticsUi.Columns(6);
            steps.AddChild(StepPill("1. Telhis / Takrir", "Bâb-ı Âli"));
            steps.AddChild(PoliticsUi.Text("→", 14, PoliticsUi.Gold));
            steps.AddChild(StepPill("2. Hatt-ı Hümâyûn", "III. Selim"));
            steps.AddChild(PoliticsUi.Text("→", 14, PoliticsUi.Gold));
            steps.AddChild(StepPill("3. Ferman / Berât", "Dîvân Kalemleri"));
            fb.AddChild(steps);
            b3.AddChild(flowRow);

            // 1792 Lâyiha Akımları
            b3.AddChild(StreamRow("Gelenekçi Islahatçılar",
                "Klasik Kanun-ı Kadîm düzenine dönüş (Koca Yusuf Paşa çevresi).", PoliticsUi.FillMid));
            b3.AddChild(StreamRow("Kısmi / Sentezci Reformcular",
                "Yeniçeri Ocağı'nı kaldırmadan Avrupa talim ve silahları (Abdullah Birrî, Mehmed Şerif).", PoliticsUi.FillGood));
            b3.AddChild(StreamRow("Radikal / Kurumsal Modernistler",
                "Ayrı finansmanlı Nizâm-ı Cedîd ordusu ve modern bürokrasi (Tatarcık Abdullah, Ebûbekir Râtıb, Mehmed Râşid).", PoliticsUi.Brass));

            // Kriz Mekanizmaları
            var crisisBox = PoliticsUi.RowCard(out var crb, PoliticsUi.FillBad, PoliticsUi.BgRow, 10f, 8f);
            crb.AddChild(PoliticsUi.Text("KRİZ MEKANİZMALARI", 10, PoliticsUi.Bad));
            var cRow = PoliticsUi.Columns(6);
            cRow.AddChild(PoliticsUi.Badge("Ulema Fetvası (Hal')", PoliticsUi.Bad));
            cRow.AddChild(PoliticsUi.Badge("Kazan Kaldırma", PoliticsUi.Bad));
            cRow.AddChild(PoliticsUi.Badge("Âyân İtaatsizliği", PoliticsUi.Amber));
            crb.AddChild(cRow);
            b3.AddChild(crisisBox);
        }

        // Aktif gündem ve hızlı geçiş
        var agendaBox = PoliticsUi.RowCard(out var ab, string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.LineSoft : PoliticsUi.Gold);
        ab.AddChild(PoliticsUi.Text(
            string.IsNullOrEmpty(activeAgenda) ? "Gündemde aktif bir kanun tasarısı yok." : $"Aktif Gündem: {activeAgenda}",
            11,
            string.IsNullOrEmpty(activeAgenda) ? PoliticsUi.Muted : PoliticsUi.Gold,
            wrap: true));
        var navRow = PoliticsUi.Columns(6);
        var btnGov = PoliticsUi.Btn("Hükümet", () => navigateTo(PoliticsWindow.ModuleTab.Government), 11);
        btnGov.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var btnLaw = PoliticsUi.Btn("Kanunlar", () => navigateTo(PoliticsWindow.ModuleTab.Laws), 11);
        btnLaw.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var btnInst = PoliticsUi.Btn("Kurumlar", () => navigateTo(PoliticsWindow.ModuleTab.Institutions), 11);
        btnInst.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        navRow.AddChild(btnGov);
        navRow.AddChild(btnLaw);
        navRow.AddChild(btnInst);
        ab.AddChild(navRow);
        b3.AddChild(agendaBox);

        cols.AddChild(col3);
        host.AddChild(cols);
    }

    private static PanelContainer StepPill(string title, string sub)
    {
        var c = PoliticsUi.RowCard(out var box, null, PoliticsUi.BgPanel, 6f, 5f);
        box.AddChild(PoliticsUi.Text(title, 10, PoliticsUi.Ink, wrap: true));
        box.AddChild(PoliticsUi.Text(sub, 9, PoliticsUi.MutedDim, wrap: true));
        return c;
    }

    private static PanelContainer StreamRow(string title, string desc, Color accent)
    {
        var c = PoliticsUi.RowCard(out var box, accent, PoliticsUi.BgRow, 10f, 7f);
        box.AddChild(PoliticsUi.Text(title, 12, PoliticsUi.Gold, wrap: true));
        box.AddChild(PoliticsUi.Text(desc, 11, PoliticsUi.Muted, wrap: true));
        return c;
    }
}
