using System;
using System.Linq;
using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Sekme 1: HÜKÜMET — 3B III. Selim vitrini, Dîvân-ı Hümâyûn (1783 bayraklı) ve Güç Dengesi.</summary>
public static class GovernmentTab
{
    public static void Build(VBoxContainer host, YonetimState st, Action onRefresh)
    {
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 12);

        // --- SOL SÜTUN: HÜKÜMDAR & HANEDAN (3B III. SELİM) ---
        var leftCard = PoliticsUi.SectionCard("HÜKÜMDAR & HANEDAN", out var leftBody);
        leftCard.SizeFlagsStretchRatio = 0.24f;

        var portraitFrame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(216f, 258f)
        };
        portraitFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoWell, PoliticsUi.Bronze, 2, 4f, 2));
        var portLayers = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var vp = new Selim3DViewport(208f, 248f);
        vp.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        portLayers.AddChild(vp);
        var archTex = FermanTheme.ArchFrameIznik;
        if (archTex != null)
        {
            var arch = new TextureRect
            {
                Texture = archTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            arch.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            portLayers.AddChild(arch);
        }
        portraitFrame.AddChild(portLayers);
        leftBody.AddChild(portraitFrame);

        var nameLbl = PoliticsUi.DisplayLabel("III. Selim", 16, PoliticsUi.GoldBright);
        nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
        leftBody.AddChild(nameLbl);

        AddKv(leftBody, "Cülus / Yaş", "1789 · Yaş 30");
        AddKv(leftBody, "Eğilim", "Islahatçı", PoliticsUi.GreenText);
        AddKv(leftBody, "Meşruiyet Katkısı", "+18 / yıl", PoliticsUi.GoldBright);
        leftBody.AddChild(PoliticsUi.Divider());

        var heirPanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        heirPanel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoCard, PoliticsUi.BronzeSoft, 1, 6f, 2));
        var heirCol = new VBoxContainer();
        heirCol.AddThemeConstantOverride("separation", 1);
        heirCol.AddChild(PoliticsUi.DisplayLabel("VELİAHT", 10, PoliticsUi.ParchmentMuted));
        heirCol.AddChild(PoliticsUi.BodyLabel("IV. Mustafa (Yaş 12 · Gelenekçi)", 13, PoliticsUi.Ivory, bold: true));
        heirPanel.AddChild(heirCol);
        leftBody.AddChild(heirPanel);

        var traits = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        traits.AddThemeConstantOverride("separation", 4);
        traits.AddChild(PoliticsUi.Badge("Yenilikçi", PoliticsUi.GreenText));
        traits.AddChild(PoliticsUi.Badge("Âlim", PoliticsUi.GoldBright));
        traits.AddChild(PoliticsUi.Badge("Kuşkucu", PoliticsUi.CrimsonText));
        leftBody.AddChild(traits);

        leftBody.AddChild(PoliticsUi.Divider());
        leftBody.AddChild(PoliticsUi.DisplayLabel("DEVLET KAPASİTESİ", 11, PoliticsUi.ParchmentMuted));
        AddBarRow(leftBody, $"İdari {st.AdminUsed}/{st.AdminCap}", st.AdminUsed * 100 / Math.Max(1, st.AdminCap), PoliticsUi.GoldBright);
        AddBarRow(leftBody, $"Bürokrasi %{st.Bureaucracy}", st.Bureaucracy, PoliticsUi.GreenGood);
        AddBarRow(leftBody, $"Yolsuzluk %{st.Corruption}", st.Corruption, PoliticsUi.CrimsonBad);
        row.AddChild(leftCard);

        // --- ORTA ALAN: DÎVÂN-I HÜMÂYÛN ---
        var midCard = PoliticsUi.SectionCard("DÎVÂN-I HÜMÂYÛN", out var midBody);
        midCard.SizeFlagsStretchRatio = 0.52f;

        var gv = st.Councilors.First(c => c.IsGrandVizier);
        midBody.AddChild(BuildGrandVizierCard(gv));

        var others = st.Councilors.Where(c => !c.IsGrandVizier).ToList();
        var grid = new GridContainer
        {
            Columns = 4,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);

        foreach (var c in others)
            grid.AddChild(BuildCouncilorCard(c));

        midBody.AddChild(grid);
        row.AddChild(midCard);

        // --- SAĞ SÜTUN: GÜÇ DENGESİ & GÜNDEM ---
        var rightCard = PoliticsUi.SectionCard("GÜÇ DENGESİ & GÜNDEM", out var rightBody);
        rightCard.SizeFlagsStretchRatio = 0.24f;

        rightBody.AddChild(PoliticsUi.DisplayLabel("ZÜMRELER", 11, PoliticsUi.GoldBright));
        foreach (var f in st.Factions)
        {
            var fRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            fRow.AddThemeConstantOverride("separation", 6);
            var fIconTex = PoliticsUi.FactionIcon(f.Id);
            if (fIconTex != null)
            {
                fRow.AddChild(new TextureRect
                {
                    Texture = fIconTex,
                    CustomMinimumSize = new Vector2(22f, 22f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                });
            }
            var n = PoliticsUi.BodyLabel(f.Name, 13, PoliticsUi.Ivory, bold: true);
            n.CustomMinimumSize = new Vector2(76f, 0f);
            fRow.AddChild(n);
            fRow.AddChild(PoliticsUi.ThinBar(f.Approval, PoliticsUi.RatingColor(f.Approval), 6f));
            var pct = PoliticsUi.BodyLabel($"%{f.Influence}|%{f.Approval}", 12, PoliticsUi.RatingTextColor(f.Approval));
            pct.CustomMinimumSize = new Vector2(62f, 0f);
            pct.HorizontalAlignment = HorizontalAlignment.Right;
            fRow.AddChild(pct);
            rightBody.AddChild(fRow);
        }

        rightBody.AddChild(PoliticsUi.Divider());
        rightBody.AddChild(PoliticsUi.DisplayLabel("TEMEL KANUNLAR", 11, PoliticsUi.GoldBright));
        var lawGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        lawGrid.AddThemeConstantOverride("h_separation", 6);
        lawGrid.AddThemeConstantOverride("v_separation", 6);
        foreach (var l in new[] { "Mutlakiyet", "Mültezim", "Şer'î-Örfî", "Ocak Ordusu" })
        {
            var lp = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            lp.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoCard, PoliticsUi.BronzeSoft, 1, 5f, 2));
            var ll = PoliticsUi.BodyLabel(l, 12, PoliticsUi.Ivory, bold: true);
            ll.HorizontalAlignment = HorizontalAlignment.Center;
            lp.AddChild(ll);
            lawGrid.AddChild(lp);
        }
        rightBody.AddChild(lawGrid);

        rightBody.AddChild(PoliticsUi.Divider());
        rightBody.AddChild(PoliticsUi.DisplayLabel("ACİL KARARLAR", 11, PoliticsUi.GoldBright));
        foreach (var d in st.Decisions.Where(x => x.Ready).Take(3))
        {
            var tag = d.Enacted ? "[Mühürlendi]" : "[Hazır]";
            var btn = PoliticsUi.ActionBtn($"{d.Title} {tag}", () =>
            {
                if (d.Enacted) return;
                d.Enacted = true;
                st.Authority = Math.Max(0, st.Authority - d.AuthorityCost);
                st.DecisionLog.Insert(0, $"{d.Title} · 1792");
                st.LastToast = $"Ferman mühürlendi: {d.Title}";
                onRefresh();
            }, primary: !d.Enacted, size: 12);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            rightBody.AddChild(btn);
        }

        var vidin = st.Provinces.FirstOrDefault(p => p.Name == "Vidin");
        if (vidin != null)
        {
            rightBody.AddChild(PoliticsUi.Divider());
            AddBarRow(rightBody, $"Vidin İsyan Riski: %{vidin.RevoltRisk}", vidin.RevoltRisk, PoliticsUi.CrimsonBad);
        }

        row.AddChild(rightCard);
        host.AddChild(row);
    }

    private static Control BuildGrandVizierCard(CouncilorData gv)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        p.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoCard, PoliticsUi.Bronze, 2, 10f, 2));
        var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 12);

        // Sol: 1783 Vezir Sancağı (aynalı değil sade tek net rozet) + Portre
        var vizFlag = PoliticsUi.LoadFlag("ott_vizier_1783.png");
        if (vizFlag != null)
        {
            h.AddChild(new TextureRect
            {
                Texture = vizFlag,
                CustomMinimumSize = new Vector2(88f, 44f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            });
        }

        var portFrame = new PanelContainer { CustomMinimumSize = new Vector2(96f, 112f) };
        portFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoWell, PoliticsUi.GoldBright, 2, 2f, 2));
        portFrame.AddChild(new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(gv.Slug),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        });
        h.AddChild(portFrame);

        var info = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        info.AddThemeConstantOverride("separation", 4);
        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 8);
        titleRow.AddChild(PoliticsUi.DisplayLabel($"{gv.Role} · {gv.Name}", 16, PoliticsUi.GoldBright));
        titleRow.AddChild(PoliticsUi.Badge(gv.Attitude, PoliticsUi.TealText));
        info.AddChild(titleRow);
        info.AddChild(PoliticsUi.BodyLabel("Sadaret: 1791 · Yaş: 62", 14, PoliticsUi.ParchmentMuted));
        AddBarRow(info, $"Yetkinlik %{gv.Competence}", gv.Competence, PoliticsUi.GoldBright);
        info.AddChild(PoliticsUi.BodyLabel(gv.Effect, 14, PoliticsUi.GreenText, bold: true));

        h.AddChild(info);
        p.AddChild(h);
        return p;
    }

    private static Control BuildCouncilorCard(CouncilorData c)
    {
        var p = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        p.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoCard, PoliticsUi.BronzeSoft, 1, 6f, 2));
        var col = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 3);

        // Üst: Portre + 18. yy Mavi Paşa Sancağı rozeti
        var imgWrap = new Control
        {
            CustomMinimumSize = new Vector2(0f, 118f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        var port = new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(c.Slug),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
        };
        port.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        imgWrap.AddChild(port);

        var bashaw = PoliticsUi.LoadFlag("ott_bashaw_1783.png");
        if (bashaw != null)
        {
            var flagRect = new TextureRect
            {
                Texture = bashaw,
                CustomMinimumSize = new Vector2(36f, 20f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                AnchorLeft = 1f,
                AnchorRight = 1f,
                AnchorTop = 0f,
                AnchorBottom = 0f,
                OffsetLeft = -40f,
                OffsetRight = -4f,
                OffsetTop = 4f,
                OffsetBottom = 24f
            };
            imgWrap.AddChild(flagRect);
        }
        col.AddChild(imgWrap);

        var roleLbl = PoliticsUi.DisplayLabel(c.Role, 10, PoliticsUi.GoldBright);
        roleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(roleLbl);

        var nameLbl = PoliticsUi.BodyLabel(c.Name, 12, PoliticsUi.Ivory, bold: true);
        nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(nameLbl);

        AddBarRow(col, $"%{c.Competence}", c.Competence, PoliticsUi.RatingColor(c.Competence));

        Color tagColor = c.Attitude.Contains("Muhalif") ? PoliticsUi.CrimsonText
            : (c.Attitude.Contains("Taraftar") ? PoliticsUi.GreenText : PoliticsUi.ParchmentMuted);
        var bWrap = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        bWrap.AddChild(PoliticsUi.Badge(c.Attitude, tagColor));
        col.AddChild(bWrap);

        p.AddChild(col);
        return p;
    }

    private static void AddKv(VBoxContainer parent, string k, string v, Color? valColor = null)
    {
        var r = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var kl = PoliticsUi.BodyLabel(k, 13, PoliticsUi.ParchmentMuted);
        kl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        r.AddChild(kl);
        r.AddChild(PoliticsUi.BodyLabel(v, 13, valColor ?? PoliticsUi.Ivory, bold: true));
        parent.AddChild(r);
    }

    private static void AddBarRow(VBoxContainer parent, string label, int value, Color color)
    {
        var r = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        r.AddThemeConstantOverride("separation", 6);
        var l = PoliticsUi.BodyLabel(label, 12, PoliticsUi.ParchmentMuted);
        l.CustomMinimumSize = new Vector2(96f, 0f);
        r.AddChild(l);
        r.AddChild(PoliticsUi.ThinBar(value, color, 6f));
        parent.AddChild(r);
    }
}
