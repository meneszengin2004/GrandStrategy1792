using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Ferman ve Tezhip — Hükümet Unsurları:
/// Solda İznik çinisi kemerli Padişah ve Sadrazam portreleri,
/// sağda ileride eklenecek modüller için pusula gülü filigranlı ferah alan.
/// </summary>
public static class OverviewModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        var layout = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        layout.AddThemeConstantOverride("separation", 28);

        // --- Sol Bölüm: Padişah ve Sadrazam Yan Yana ---
        var cardsRow = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        cardsRow.AddThemeConstantOverride("separation", 22);

        cardsRow.AddChild(BuildArchCard(
            name: hosName,
            roleTitle: c.HeadOfState.Title,
            portraitSlug: isOtt ? "selim_iii" : "hos_default"));

        cardsRow.AddChild(BuildArchCard(
            name: hogName,
            roleTitle: c.HeadOfGovernment.Title,
            portraitSlug: isOtt ? "koca_yusuf_pasa" : "hog_default"));

        layout.AddChild(cardsRow);

        // --- Sağ Bölüm: İnce Altın Çerçeveli & Pusula Gülü Filigranlı Boş Alan ---
        var rightPane = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var rightStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.957f, 0.925f, 0.855f, 0.25f),
            BorderColor = PoliticsUi.GoldLeafSoft,
            ContentMarginLeft = 20f,
            ContentMarginRight = 20f,
            ContentMarginTop = 20f,
            ContentMarginBottom = 20f
        };
        rightStyle.SetBorderWidthAll(1);
        rightStyle.SetCornerRadiusAll(2);
        rightPane.AddThemeStyleboxOverride("panel", rightStyle);

        var wmTex = PoliticsUi.LoadFermanTex("compass_watermark.png");
        if (wmTex != null)
        {
            var center = new CenterContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            center.AddChild(new TextureRect
            {
                Texture = wmTex,
                CustomMinimumSize = new Vector2(360f, 360f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
            rightPane.AddChild(center);
        }

        layout.AddChild(rightPane);
        host.AddChild(layout);
    }

    private static PanelContainer BuildArchCard(string name, string roleTitle, string portraitSlug)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(284f, 0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            TooltipText = $"{name} (portre: assets/portraits/{portraitSlug}.png)"
        };

        var outerStyle = new StyleBoxFlat
        {
            BgColor = PoliticsUi.FermanBg,
            BorderColor = PoliticsUi.GoldLeaf,
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 0f,
            ShadowColor = new Color(0.24f, 0.18f, 0.10f, 0.22f),
            ShadowSize = 8,
            ShadowOffset = new Vector2(0f, 3f)
        };
        outerStyle.SetBorderWidthAll(1);
        outerStyle.SetCornerRadiusAll(2);
        card.AddThemeStyleboxOverride("panel", outerStyle);

        var col = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 0);

        // --- Kemerli Portre Sahnesi (altta gerçek yağlıboya, üstte şeffaf İznik çini çerçevesi) ---
        var stage = new Control
        {
            CustomMinimumSize = new Vector2(282f, 357f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        var portrait = new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(portraitSlug),
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 12f,
            OffsetTop = 12f,
            OffsetRight = -12f,
            OffsetBottom = -12f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        stage.AddChild(portrait);

        var frameTex = PoliticsUi.LoadFermanTex("arch_frame_iznik.png");
        if (frameTex != null)
        {
            stage.AddChild(new TextureRect
            {
                Texture = frameTex,
                AnchorLeft = 0f,
                AnchorTop = 0f,
                AnchorRight = 1f,
                AnchorBottom = 1f,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }

        col.AddChild(stage);

        // --- Alt İsimlik Kartuşu (koyu sepya mürekkep, tertemiz parşömen) ---
        var plate = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var plateStyle = new StyleBoxFlat
        {
            BgColor = PoliticsUi.FermanPaperSoft,
            BorderColor = PoliticsUi.IznikBlue,
            BorderWidthLeft = 4,
            BorderWidthRight = 4,
            BorderWidthBottom = 4,
            BorderWidthTop = 1,
            ContentMarginLeft = 12f,
            ContentMarginRight = 12f,
            ContentMarginTop = 12f,
            ContentMarginBottom = 14f
        };
        plate.AddThemeStyleboxOverride("panel", plateStyle);

        var txtCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        txtCol.AddThemeConstantOverride("separation", 4);

        var nameLbl = PoliticsUi.Text(name, 20, PoliticsUi.FermanInk);
        nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
        txtCol.AddChild(nameLbl);

        var rule = new ColorRect
        {
            Color = PoliticsUi.GoldLeaf,
            CustomMinimumSize = new Vector2(96f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        txtCol.AddChild(rule);

        var roleLbl = PoliticsUi.Text(roleTitle.ToUpperInvariant(), 11, PoliticsUi.FermanMuted);
        roleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        txtCol.AddChild(roleLbl);

        plate.AddChild(txtCol);
        col.AddChild(plate);

        card.AddChild(col);
        return card;
    }
}
