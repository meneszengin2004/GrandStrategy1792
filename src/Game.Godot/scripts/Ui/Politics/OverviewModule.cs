using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Hükümet Unsurları: Tam ekran pencerenin sol tarafında yan yana duran,
/// dikey tam portre ve sağ-alt bilgi bindirmeli Padişah (Sultanlık) ve Sadrazam (Sadaret) kartları.
/// </summary>
public static class OverviewModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        int hosLeg = PoliticsUi.Pct(c.HeadOfState.Legitimacy);
        int hosRef = PoliticsUi.Pct(c.HeadOfState.ReformInclination);
        int hogAdm = PoliticsUi.Pct(c.HeadOfGovernment.AdministrativeSkill);
        int hogRef = PoliticsUi.Pct(c.HeadOfGovernment.ReformInclination);

        string hosIdeology = isOtt ? IdeologyLabel(hosRef, isSultan: true) : IdeologyLabel(hosRef, isSultan: true);
        string hogIdeology = isOtt ? "Gelenekçi Islahatçı" : IdeologyLabel(hogRef, isSultan: false);

        var layout = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        layout.AddThemeConstantOverride("separation", 18);

        var cardsRow = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        cardsRow.AddThemeConstantOverride("separation", 16);

        cardsRow.AddChild(BuildShowcaseCard(
            headerTitle: isOtt ? "Sultanlık" : PoliticsUi.RegimeNameTr(c.Regime),
            barLabel: $"{LegitimacyStatus(hosLeg)}  {hosLeg}",
            barValue: hosLeg,
            barFill: hosLeg >= 65 ? new Color("4d88a8") : (hosLeg >= 40 ? new Color("4c7d96") : new Color("9e4b45")),
            portraitSlug: isOtt ? "selim_iii" : "hos_default",
            portraitAlt: hosName,
            roleTitle: c.HeadOfState.Title,
            leaderName: hosName,
            interestGroup: isOtt ? "Saray ve Hânedan" : "Yönetici Zümre",
            interestIcon: "ig_palace.png",
            ideology: hosIdeology,
            metricLabel: "Meşruiyet",
            metricValue: $"%{hosLeg}",
            accentIcon: "ig_palace.png",
            isSultan: true));

        cardsRow.AddChild(BuildShowcaseCard(
            headerTitle: isOtt ? "Sadaret" : "Yürütme",
            barLabel: $"İdari Yetkinlik  {hogAdm}",
            barValue: hogAdm,
            barFill: new Color("b08d47"),
            portraitSlug: isOtt ? "koca_yusuf_pasa" : "hog_default",
            portraitAlt: hogName,
            roleTitle: c.HeadOfGovernment.Title,
            leaderName: hogName,
            interestGroup: isOtt ? "Bâb-ı Âli" : "Bürokrasi",
            interestIcon: "ig_bureau.png",
            ideology: hogIdeology,
            metricLabel: "İdari Yetkinlik",
            metricValue: $"%{hogAdm}",
            accentIcon: "ig_bureau.png",
            isSultan: false));

        layout.AddChild(cardsRow);

        // Sağ alan şimdilik boş bırakılır (ileride diğer hükümet unsurları buraya eklenecek)
        layout.AddChild(new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        host.AddChild(layout);
    }

    private static PanelContainer BuildShowcaseCard(
        string headerTitle,
        string barLabel,
        int barValue,
        Color barFill,
        string portraitSlug,
        string portraitAlt,
        string roleTitle,
        string leaderName,
        string interestGroup,
        string interestIcon,
        string ideology,
        string metricLabel,
        string metricValue,
        string accentIcon,
        bool isSultan)
    {
        // Dış altın çerçeveli dikey vitrin kartı (ClipChildren kapalı: portre %100 parlak görünür)
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(300f, 496f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            TooltipText = $"{leaderName} (portre: assets/portraits/{portraitSlug}.png)"
        };

        var outerStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.09f, 1f),
            BorderColor = isSultan ? new Color("c9a45c") : new Color("a88a50"),
            ContentMarginLeft = 2f,
            ContentMarginRight = 2f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f,
            ShadowColor = new Color(0f, 0f, 0f, 0.55f),
            ShadowSize = 10,
            ShadowOffset = new Vector2(0f, 4f)
        };
        outerStyle.SetBorderWidthAll(2);
        outerStyle.SetCornerRadiusAll(3);
        card.AddThemeStyleboxOverride("panel", outerStyle);

        var vStack = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        vStack.AddThemeConstantOverride("separation", 0);

        // --- Üst Başlık Bandı (Sultanlık / Sadaret + segmentli gösterge) ---
        var hdrBand = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hdrBg = isSultan ? new Color("35171f") : new Color("162623");
        var hdrStyle = new StyleBoxFlat
        {
            BgColor = hdrBg,
            BorderColor = new Color("8f7344"),
            BorderWidthBottom = 1,
            ContentMarginLeft = 10f,
            ContentMarginRight = 10f,
            ContentMarginTop = 7f,
            ContentMarginBottom = 8f
        };
        hdrBand.AddThemeStyleboxOverride("panel", hdrStyle);

        var hdrCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hdrCol.AddThemeConstantOverride("separation", 4);

        var titleLbl = PoliticsUi.Text(headerTitle, 17, PoliticsUi.Ink, shadow: true);
        titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        hdrCol.AddChild(titleLbl);

        var subLine = new ColorRect
        {
            Color = new Color(0.82f, 0.72f, 0.48f, 0.38f),
            CustomMinimumSize = new Vector2(88f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        hdrCol.AddChild(subLine);

        var barLbl = PoliticsUi.Text(barLabel, 12, PoliticsUi.Ink, shadow: true);
        barLbl.HorizontalAlignment = HorizontalAlignment.Center;
        hdrCol.AddChild(barLbl);

        hdrCol.AddChild(BuildSegmentedBar(barValue, barFill));
        hdrBand.AddChild(hdrCol);
        vStack.AddChild(hdrBand);

        // --- Tam Boy Portre Alanı + Sağ-Alt Karanlık Geçişli Bilgi Bindirmesi ---
        var stage = new Control
        {
            CustomMinimumSize = new Vector2(292f, 404f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        var portrait = new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(portraitSlug),
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        stage.AddChild(portrait);

        // Alt yarıyı yumuşakça karartan gradient scrim (üstteki yüz ve kavuk tamamen aydınlık kalır)
        var scrim = new TextureRect
        {
            Texture = CreateVerticalScrim(),
            AnchorLeft = 0f,
            AnchorTop = 0.32f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        stage.AddChild(scrim);

        // Sağ-alt bilgi paneli
        var infoWrap = new MarginContainer
        {
            AnchorLeft = 0.14f,
            AnchorTop = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            GrowVertical = Control.GrowDirection.Begin
        };
        infoWrap.AddThemeConstantOverride("margin_left", 8);
        infoWrap.AddThemeConstantOverride("margin_right", 10);
        infoWrap.AddThemeConstantOverride("margin_top", 8);
        infoWrap.AddThemeConstantOverride("margin_bottom", 10);

        var infoPanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var infoBg = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.050f, 0.045f, 0.62f),
            BorderColor = new Color(0.75f, 0.62f, 0.36f, 0.28f),
            ContentMarginLeft = 10f,
            ContentMarginRight = 8f,
            ContentMarginTop = 7f,
            ContentMarginBottom = 7f
        };
        infoBg.SetBorderWidthAll(1);
        infoBg.SetCornerRadiusAll(3);
        infoPanel.AddThemeStyleboxOverride("panel", infoBg);

        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 5);

        rows.AddChild(BuildInfoRow(roleTitle, leaderName, accentIcon, emphasizeValue: true));
        rows.AddChild(ThinOverlayRule());
        rows.AddChild(BuildInfoRow("Çıkar Grubu", interestGroup, interestIcon, emphasizeValue: false));
        rows.AddChild(ThinOverlayRule());
        rows.AddChild(BuildInfoRow("İdeoloji", ideology, null, emphasizeValue: false));
        rows.AddChild(ThinOverlayRule());
        rows.AddChild(BuildInfoRow(metricLabel, metricValue, null, emphasizeValue: false, valueColor: PoliticsUi.Gold));

        infoPanel.AddChild(rows);
        infoWrap.AddChild(infoPanel);
        stage.AddChild(infoWrap);

        vStack.AddChild(stage);
        card.AddChild(vStack);
        return card;
    }

    private static Control BuildSegmentedBar(int value, Color fill)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 3);

        // 4 segment (0-25, 25-50, 50-75, 75-100)
        for (int i = 0; i < 4; i++)
        {
            int segVal = System.Math.Clamp((clamped - i * 25) * 4, 0, 100);
            var seg = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 100,
                Value = segVal,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0f, 8f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            seg.AddThemeStyleboxOverride("background", PoliticsUi.Box(
                new Color(0.05f, 0.06f, 0.06f, 0.92f),
                new Color(0.68f, 0.56f, 0.34f, 0.60f),
                borderW: 1, margin: 0f, radius: 1));
            seg.AddThemeStyleboxOverride("fill", PoliticsUi.Box(
                fill, fill, borderW: 0, margin: 0f, radius: 1));
            row.AddChild(seg);
        }

        return row;
    }

    private static HBoxContainer BuildInfoRow(
        string label,
        string value,
        string? iconFile,
        bool emphasizeValue,
        Color? valueColor = null)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 8);

        var txtCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        txtCol.AddThemeConstantOverride("separation", 0);

        var lbl = PoliticsUi.Text(label, 10, new Color("c9b997"), shadow: true);
        lbl.HorizontalAlignment = HorizontalAlignment.Right;
        txtCol.AddChild(lbl);

        var val = PoliticsUi.Text(
            value,
            emphasizeValue ? 15 : 13,
            valueColor ?? PoliticsUi.Ink,
            shadow: true);
        val.HorizontalAlignment = HorizontalAlignment.Right;
        txtCol.AddChild(val);

        row.AddChild(txtCol);

        if (!string.IsNullOrEmpty(iconFile))
        {
            var badge = new PanelContainer
            {
                CustomMinimumSize = new Vector2(28f, 28f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            badge.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
                new Color(0.08f, 0.12f, 0.11f, 0.92f),
                new Color(0.78f, 0.64f, 0.36f, 0.72f),
                borderW: 1, margin: 2f, radius: 14));
            badge.AddChild(PoliticsUi.Icon(iconFile, 22f));
            row.AddChild(badge);
        }

        return row;
    }

    private static ColorRect ThinOverlayRule()
    {
        return new ColorRect
        {
            Color = new Color(0.78f, 0.66f, 0.42f, 0.22f),
            CustomMinimumSize = new Vector2(0f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    private static GradientTexture2D CreateVerticalScrim()
    {
        var grad = new Gradient();
        grad.SetColor(0, new Color(0.04f, 0.04f, 0.035f, 0.0f));
        grad.AddPoint(0.45f, new Color(0.04f, 0.04f, 0.035f, 0.42f));
        grad.SetColor(grad.GetPointCount() - 1, new Color(0.03f, 0.03f, 0.025f, 0.88f));

        return new GradientTexture2D
        {
            Gradient = grad,
            FillFrom = new Vector2(0.5f, 0f),
            FillTo = new Vector2(0.5f, 1f),
            Width = 32,
            Height = 128
        };
    }

    private static string LegitimacyStatus(int leg) => leg switch
    {
        >= 75 => "Meşru Hükümet",
        >= 50 => "Tartışmalı Hükümet",
        >= 25 => "Zayıf Hükümet",
        _ => "Gayrimeşru Hükümet"
    };

    private static string IdeologyLabel(int reform, bool isSultan) => reform switch
    {
        >= 60 => "Reformcu",
        >= 45 => isSultan ? "Ilımlı Reformcu" : "Ilımlı",
        _ => "Gelenekçi"
    };
}
