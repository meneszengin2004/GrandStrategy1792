using System;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Yönetim ve Siyaset (Dîvân-ı Hümâyûn · 1792):
/// Üstte Padişah III. Selim ve çiftli kırmızı-yeşil üç hilalli sancak,
/// ortada Sadrazam (çiftli vezir sancağı) + 7 vezir (mavi paşa sancağı) + Meşruiyet/İstikrar,
/// altta Anadolu kilimi üzerinde açık Zümre Defteri.
/// </summary>
public static class OverviewModule
{
    private const string FlagImperial = "res://assets/flags/ott_imperial_1783.png";
    private const string FlagSadrazam = "res://assets/flags/ott_sadrazam_1783.png";
    private const string FlagBlueVizier = "res://assets/flags/ott_vezir_blue_1783.png";

    private sealed record CouncilEntry(string Rank, string Name, string Stance, Color StanceColor, bool IsGrandVizier = false);

    private static Texture2D? LoadResTex(string path) =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;

    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        int rawLeg = PoliticsUi.Pct(c.HeadOfState.Legitimacy);
        int legitimacy = rawLeg > 0 ? rawLeg : 50;
        int rawStab = PoliticsUi.Pct(c.Stability);
        int stability = rawStab > 0 ? rawStab : 64;

        // 1. Padişah Duvarı
        host.AddChild(BuildImperialHall(isOtt ? "PADİŞAH III. SELİM" : $"{c.HeadOfState.Title.ToUpperInvariant()} {hosName.ToUpperInvariant()}", isOtt ? "selim_iii" : "hos_default"));

        // 2. İznik Çini Şeridi + Dîvân-ı Hümâyûn Vezirleri + Göstergeler
        host.AddChild(BuildCouncilBand(isOtt, hogName, legitimacy, stability));

        // 3. Anadolu Kilimi + Açık Zümre Defteri
        host.AddChild(BuildLedgerSection());
    }

    private static Control BuildImperialHall(string monarchLabel, string portraitSlug)
    {
        var hall = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.08f
        };
        hall.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("ece2ce"),
            BorderColor = new Color("2b4e63"),
            BorderWidthTop = 6,
            BorderWidthBottom = 6,
            ContentMarginLeft = 24f,
            ContentMarginRight = 24f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        });

        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        row.AddThemeConstantOverride("separation", 24);

        // Sol Çiçekli Niş & Kafes Pencere
        row.AddChild(BuildDecorativeArch("2c5f8a", "c0392b"));
        row.AddChild(BuildLatticeWindow());

        // Sol Padişah Sancağı
        row.AddChild(BuildPoleFlag(FlagImperial, 118f, 66f, flipX: true));

        // Orta Padişah Çerçevesi
        var stage = new VBoxContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        stage.AddThemeConstantOverride("separation", 0);

        var frame = MakeBrassFrame(170f, 198f, borderW: 4);
        frame.AddChild(new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(portraitSlug),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        stage.AddChild(frame);

        var plaque = MakePlaque(padH: 20f, padV: 5f);
        plaque.CustomMinimumSize = new Vector2(210f, 0f);
        var pLbl = PoliticsWindow.DisplayLabel(monarchLabel, 16, PoliticsWindow.InkDark, bold: true);
        pLbl.HorizontalAlignment = HorizontalAlignment.Center;
        plaque.AddChild(pLbl);
        stage.AddChild(plaque);
        row.AddChild(stage);

        // Sağ Padişah Sancağı
        row.AddChild(BuildPoleFlag(FlagImperial, 118f, 66f, flipX: false));

        // Sağ Kafes Pencere & Çiçekli Niş
        row.AddChild(BuildLatticeWindow());
        row.AddChild(BuildDecorativeArch("2c5f8a", "d4a017"));

        hall.AddChild(row);
        return hall;
    }

    private static Control BuildCouncilBand(bool isOtt, string hogName, int legitimacy, int stability)
    {
        var band = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.25f
        };
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("e5dcc8"),
            BorderColor = PoliticsWindow.BrassDark,
            BorderWidthTop = 3,
            BorderWidthBottom = 4,
            ContentMarginLeft = 14f,
            ContentMarginRight = 14f,
            ContentMarginTop = 8f,
            ContentMarginBottom = 10f
        });

        var entries = new[]
        {
            new CouncilEntry("ŞEYHÜLİSLAM", "Mekkî Mehmed Efendi", "Islahata taraftar", PoliticsWindow.EmeraldInk),
            new CouncilEntry("KAPTÂN-I DERYÂ", "Giritli Hüseyin Paşa", "Islahata taraftar", PoliticsWindow.EmeraldInk),
            new CouncilEntry("YENİÇERİ AĞASI", "Arapzâde Ahmed Ağa", "Islahata muhalif", PoliticsWindow.CrimsonInk),
            new CouncilEntry("SADARET KETHÜDASI", "Mustafa Reşid Efendi", "Islahata pek taraftar", PoliticsWindow.EmeraldInk),
            new CouncilEntry("SADRAZAM", isOtt ? "Koca Yusuf Paşa" : hogName, "", PoliticsWindow.InkBrown, IsGrandVizier: true),
            new CouncilEntry("BAŞDEFTERDAR", "Mehmed Şerif Efendi", "Islahatta mutedil", new Color("6b5428")),
            new CouncilEntry("REÎSÜLKÜTTÂB", "Abdullah Birrî Efendi", "Islahatta mutedil", new Color("6b5428")),
            new CouncilEntry("NİŞANCI", "Törensel pâye", "Bîtaraf", new Color("554d42")),
        };

        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        row.AddThemeConstantOverride("separation", 8);

        foreach (var e in entries)
        {
            row.AddChild(e.IsGrandVizier ? BuildGrandVizierCard(e, isOtt) : BuildVizierCard(e));
        }

        row.AddChild(BuildMetricsCard(legitimacy, stability));
        band.AddChild(row);
        return band;
    }

    private static Control BuildVizierCard(CouncilEntry e)
    {
        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.End
        };
        col.AddThemeConstantOverride("separation", 3);

        // Üst Mavi Üç Hilalli Paşa Sancağı
        var flagWrap = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            CustomMinimumSize = new Vector2(0f, 34f)
        };
        flagWrap.AddChild(BuildPoleFlag(FlagBlueVizier, 56f, 31f, flipX: false, poleHeight: 36f));
        col.AddChild(flagWrap);

        // Koyu Petrol Silüet Çerçevesi
        var frame = MakeBrassFrame(0f, 0f, borderW: 3, expand: true);
        frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("102a30"),
            BorderColor = PoliticsWindow.SatinBrass,
            ContentMarginLeft = 4f,
            ContentMarginRight = 4f,
            ContentMarginTop = 4f,
            ContentMarginBottom = 4f,
            BorderWidthLeft = 3,
            BorderWidthRight = 3,
            BorderWidthTop = 3,
            BorderWidthBottom = 3,
            CornerRadiusTopLeft = 18,
            CornerRadiusTopRight = 18
        });
        var sil = PoliticsWindow.DisplayLabel("◆", 30, new Color(0.03f, 0.08f, 0.10f, 0.85f), bold: true);
        sil.HorizontalAlignment = HorizontalAlignment.Center;
        sil.VerticalAlignment = VerticalAlignment.Center;
        frame.AddChild(sil);
        col.AddChild(frame);

        // Alt İsim Plakası
        var plaque = MakePlaque(padH: 4f, padV: 4f);
        plaque.CustomMinimumSize = new Vector2(0f, 54f);
        var pCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        pCol.AddThemeConstantOverride("separation", 1);

        var rankLbl = PoliticsWindow.DisplayLabel(e.Rank, 9, PoliticsWindow.InkDark, bold: true);
        rankLbl.HorizontalAlignment = HorizontalAlignment.Center;
        rankLbl.ClipText = true;
        var nameLbl = PoliticsWindow.BodyLabel(e.Name, 12, PoliticsWindow.InkBrown, bold: true);
        nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
        nameLbl.ClipText = true;
        var stLbl = PoliticsWindow.BodyLabel(e.Stance, 11, e.StanceColor, italic: true);
        stLbl.HorizontalAlignment = HorizontalAlignment.Center;
        stLbl.ClipText = true;

        pCol.AddChild(rankLbl);
        pCol.AddChild(nameLbl);
        pCol.AddChild(stLbl);
        plaque.AddChild(pCol);
        col.AddChild(plaque);

        return col;
    }

    private static Control BuildGrandVizierCard(CouncilEntry e, bool isOtt)
    {
        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.38f,
            Alignment = BoxContainer.AlignmentMode.End
        };
        col.AddThemeConstantOverride("separation", 4);

        // Sadrazam Çerçevesi + İki Yanında Bowles (1783) Vezir Sancağı
        var frameHost = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        var frame = MakeBrassFrame(0f, 0f, borderW: 4, expand: true);
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        frame.AddChild(new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(isOtt ? "koca_yusuf_pasa" : "hog_default"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        frameHost.AddChild(frame);

        // Kavuğun iki yanına simetrik Sadrazam bayrakları
        var flagTex = LoadResTex(FlagSadrazam);
        if (flagTex != null)
        {
            var leftF = new TextureRect
            {
                Texture = flagTex,
                FlipH = true,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                AnchorLeft = 0.03f,
                AnchorRight = 0.36f,
                AnchorTop = 0.06f,
                AnchorBottom = 0.28f,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            var rightF = new TextureRect
            {
                Texture = flagTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                AnchorLeft = 0.64f,
                AnchorRight = 0.97f,
                AnchorTop = 0.06f,
                AnchorBottom = 0.28f,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            frameHost.AddChild(leftF);
            frameHost.AddChild(rightF);
        }

        col.AddChild(frameHost);

        var plaque = MakePlaque(padH: 6f, padV: 6f);
        plaque.CustomMinimumSize = new Vector2(0f, 54f);
        var pCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        pCol.AddThemeConstantOverride("separation", 1);
        var rankLbl = PoliticsWindow.DisplayLabel(e.Rank, 12, PoliticsWindow.InkDark, bold: true);
        rankLbl.HorizontalAlignment = HorizontalAlignment.Center;
        var nameLbl = PoliticsWindow.BodyLabel(e.Name, 16, PoliticsWindow.InkBrown, bold: true);
        nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
        pCol.AddChild(rankLbl);
        pCol.AddChild(nameLbl);
        plaque.AddChild(pCol);
        col.AddChild(plaque);

        return col;
    }

    private static Control BuildMetricsCard(int legitimacy, int stability)
    {
        var card = MakePlaque(padH: 10f, padV: 12f);
        card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        card.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        card.SizeFlagsStretchRatio = 0.95f;

        var col = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        col.AddThemeConstantOverride("separation", 14);

        AddMetricBlock(col, "MEŞRUİYET", legitimacy, new Color("b88732"));
        AddMetricBlock(col, "İSTİKRAR", stability, PoliticsWindow.TealInk);

        card.AddChild(col);
        return card;
    }

    private static void AddMetricBlock(VBoxContainer parent, string label, int value, Color fillColor)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        var l = PoliticsWindow.DisplayLabel(label, 11, PoliticsWindow.InkDark, bold: true);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        var v = PoliticsWindow.BodyLabel($"%{value}", 26, PoliticsWindow.InkDark, bold: true);
        v.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(l);
        box.AddChild(v);
        box.AddChild(MakeMeterBar(value, fillColor));
        parent.AddChild(box);
    }

    private static Control BuildLedgerSection()
    {
        var rug = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.62f
        };
        rug.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = PoliticsWindow.BurgundySpine,
            BorderColor = new Color("2b1810"),
            BorderWidthTop = 3,
            ContentMarginLeft = 64f,
            ContentMarginRight = 64f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        });

        var book = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var bStyle = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.ParchmentCard,
            BorderColor = PoliticsWindow.BrassDark,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 8f,
            ContentMarginBottom = 8f
        };
        bStyle.SetBorderWidthAll(2);
        bStyle.SetCornerRadiusAll(4);
        book.AddThemeStyleboxOverride("panel", bStyle);

        var pages = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pages.AddThemeConstantOverride("separation", 20);

        pages.AddChild(BuildFactionPage("TARAFTAR ZÜMRELER", PoliticsWindow.TealInk, new[]
        {
            ("SARAY", 20, 80),
            ("KALEMİYE", 20, 68),
            ("ULEMA", 15, 54),
        }));

        pages.AddChild(new ColorRect
        {
            Color = new Color(0.45f, 0.32f, 0.16f, 0.38f),
            CustomMinimumSize = new Vector2(3f, 0f),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        });

        pages.AddChild(BuildFactionPage("MUHALİF ZÜMRELER", PoliticsWindow.CrimsonInk, new[]
        {
            ("ÂYÂNLAR", 20, 48),
            ("YENİÇERİ OCAĞI", 18, 36),
            ("ŞEHİR ESNAFI", 7, 44),
        }));

        book.AddChild(pages);
        rug.AddChild(book);
        return rug;
    }

    private static Control BuildFactionPage(string title, Color color, (string Name, int Inf, int Consent)[] items)
    {
        var page = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        page.AddThemeConstantOverride("separation", 6);

        var hdr = PoliticsWindow.DisplayLabel(title, 13, color, bold: true);
        hdr.HorizontalAlignment = HorizontalAlignment.Center;
        page.AddChild(hdr);

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 14);
        foreach (var (name, inf, consent) in items)
        {
            var col = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            col.AddThemeConstantOverride("separation", 2);
            var n = PoliticsWindow.DisplayLabel(name, 11, PoliticsWindow.InkDark, bold: true);
            n.HorizontalAlignment = HorizontalAlignment.Center;
            var s = PoliticsWindow.BodyLabel($"Nüfuz %{inf} · Rıza %{consent}", 12, PoliticsWindow.InkBrown, bold: true);
            s.HorizontalAlignment = HorizontalAlignment.Center;
            col.AddChild(n);
            col.AddChild(s);
            col.AddChild(MakeMeterBar(consent, color));
            row.AddChild(col);
        }
        page.AddChild(row);
        return page;
    }

    public static void BuildSummaryTab(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 42);
        pad.AddThemeConstantOverride("margin_right", 42);
        pad.AddThemeConstantOverride("margin_top", 28);
        pad.AddThemeConstantOverride("margin_bottom", 28);

        var card = MakePlaque(padH: 26f, padV: 22f);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        col.AddChild(PoliticsWindow.DisplayLabel($"DEVLET ÖZETİ · {c.DisplayName.ToUpperInvariant()}", 20, PoliticsWindow.InkDark, bold: true));
        col.AddChild(PoliticsWindow.BodyLabel($"Rejim: {PoliticsUi.RegimeNameTr(c.Regime)}", 18, PoliticsWindow.InkBrown, bold: true));
        col.AddChild(PoliticsWindow.BodyLabel($"Yönetim: {loreLeaders}", 16, PoliticsWindow.InkBrown));
        col.AddChild(PoliticsWindow.BodyLabel(PoliticsUi.RegimeDescTr(c.Regime), 16, PoliticsWindow.InkBrown, italic: true));
        card.AddChild(col);
        pad.AddChild(card);
        host.AddChild(pad);
    }

    public static void BuildLawsTab(VBoxContainer host, CountryState _)
    {
        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 42);
        pad.AddThemeConstantOverride("margin_right", 42);
        pad.AddThemeConstantOverride("margin_top", 28);
        pad.AddThemeConstantOverride("margin_bottom", 28);

        var card = MakePlaque(padH: 26f, padV: 22f);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);
        col.AddChild(PoliticsWindow.DisplayLabel("NİZÂM-I CEDÎD VE TEMEL KANUNLAR", 20, PoliticsWindow.InkDark, bold: true));
        col.AddChild(PoliticsWindow.BodyLabel("• Nizâm-ı Cedîd Ordusu — Hazırlıkta (Âyân ve Yeniçeri muhalefeti yüksek)", 17, PoliticsWindow.InkBrown));
        col.AddChild(PoliticsWindow.BodyLabel("• İrâd-ı Cedîd Hazinesi — Görüşülüyor (Başdefterdar mali denge şartı koşuyor)", 17, PoliticsWindow.InkBrown));
        col.AddChild(PoliticsWindow.BodyLabel("• Daimî Elçilikler — Tasarı (Avrupa başkentlerine ikamet elçileri)", 17, PoliticsWindow.InkBrown));
        col.AddChild(PoliticsWindow.BodyLabel("• Tersâne Islahatı — Yürürlükte (Kaptân-ı Deryâ denetiminde sürüyor)", 17, PoliticsWindow.EmeraldInk, bold: true));
        card.AddChild(col);
        pad.AddChild(card);
        host.AddChild(pad);
    }

    private static Control BuildPoleFlag(string resPath, float w, float h, bool flipX, float poleHeight = 82f)
    {
        var box = new Control { CustomMinimumSize = new Vector2(w + 6f, Math.Max(h, poleHeight)) };
        var pole = new ColorRect
        {
            Color = PoliticsWindow.SatinBrass,
            CustomMinimumSize = new Vector2(3f, poleHeight),
            Position = new Vector2(flipX ? w + 1f : 2f, 0f),
            Size = new Vector2(3f, poleHeight),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        box.AddChild(pole);

        var tex = LoadResTex(resPath);
        if (tex != null)
        {
            var flag = new TextureRect
            {
                Texture = tex,
                FlipH = flipX,
                Position = new Vector2(flipX ? 0f : 5f, 2f),
                Size = new Vector2(w, h),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            box.AddChild(flag);
        }
        return box;
    }

    private static Control BuildDecorativeArch(string vaseHex, string flowerHex)
    {
        var arch = new PanelContainer
        {
            CustomMinimumSize = new Vector2(68f, 128f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        arch.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("d6cab0"),
            BorderColor = new Color("9d8254"),
            BorderWidthLeft = 3,
            BorderWidthRight = 3,
            BorderWidthTop = 3,
            BorderWidthBottom = 3,
            CornerRadiusTopLeft = 34,
            CornerRadiusTopRight = 34
        });
        var dot = PoliticsWindow.DisplayLabel("❀", 28, new Color(flowerHex), bold: true);
        dot.HorizontalAlignment = HorizontalAlignment.Center;
        dot.VerticalAlignment = VerticalAlignment.Center;
        arch.AddChild(dot);
        _ = vaseHex;
        return arch;
    }

    private static Control BuildLatticeWindow()
    {
        var win = new PanelContainer
        {
            CustomMinimumSize = new Vector2(62f, 124f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        win.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("47341f"),
            BorderColor = new Color("a37a37"),
            BorderWidthLeft = 3,
            BorderWidthRight = 3,
            BorderWidthTop = 3,
            BorderWidthBottom = 3,
            CornerRadiusTopLeft = 30,
            CornerRadiusTopRight = 30
        });
        return win;
    }

    private static PanelContainer MakeBrassFrame(float w, float h, int borderW = 3, bool expand = false)
    {
        var p = new PanelContainer
        {
            CustomMinimumSize = expand ? Vector2.Zero : new Vector2(w, h),
            SizeFlagsHorizontal = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkCenter
        };
        var s = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.EmeraldRecess,
            BorderColor = PoliticsWindow.SatinBrass,
            ContentMarginLeft = 2f,
            ContentMarginRight = 2f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        s.SetBorderWidthAll(borderW);
        p.AddThemeStyleboxOverride("panel", s);
        return p;
    }

    private static PanelContainer MakePlaque(float padH = 10f, float padV = 6f)
    {
        var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var s = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.ParchmentCard,
            BorderColor = PoliticsWindow.SatinBrass,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV
        };
        s.SetBorderWidthAll(2);
        p.AddThemeStyleboxOverride("panel", s);
        return p;
    }

    private static ProgressBar MakeMeterBar(int pct, Color fillColor)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = Math.Clamp(pct, 0, 100),
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, 8f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        var bg = new StyleBoxFlat { BgColor = new Color("d2c1a0"), BorderColor = PoliticsWindow.BrassDark };
        bg.SetBorderWidthAll(1);
        bg.SetCornerRadiusAll(4);
        var fg = new StyleBoxFlat { BgColor = fillColor };
        fg.SetCornerRadiusAll(4);
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        return bar;
    }
}
