using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Bağımsız Zümrüt & Bordo — Hükümet Unsurları:
/// Solda serif başlıklı çift pirinç çerçeveli Padişah ve Sadrazam portre sütunları,
/// sağda üst çizgiye yapışık DÎVÂN-I HÜMÂYÛN şeridi ve sakin alan.
/// </summary>
public static class OverviewModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        int rawHosLeg = PoliticsUi.Pct(c.HeadOfState.Legitimacy);
        int hosLeg = rawHosLeg > 0 ? rawHosLeg : (isOtt ? 86 : PoliticsUi.Pct(c.Stability));

        int rawHogAdm = PoliticsUi.Pct(c.HeadOfGovernment.AdministrativeSkill);
        int hogAdm = rawHogAdm > 0 ? rawHogAdm : (isOtt ? 68 : 50);

        string hosAge = c.HeadOfState.BirthYear > 0
            ? $"Yaş: {1792 - c.HeadOfState.BirthYear}"
            : (isOtt ? "Yaş: 30" : "");
        string hogAge = c.HeadOfGovernment.BirthYear > 0
            ? $"Yaş: {1792 - c.HeadOfGovernment.BirthYear}"
            : (isOtt ? "Yaş: 62" : "");

        var layout = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        layout.AddThemeConstantOverride("separation", 30);

        // --- Sol Bölüm: Padişah ve Sadrazam Yan Yana (üstten ferah nefes boşluklu) ---
        var leftPad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        leftPad.AddThemeConstantOverride("margin_top", 44);

        var leftRow = new HBoxContainer();
        leftRow.AddThemeConstantOverride("separation", 26);

        leftRow.AddChild(BuildLeaderColumn(
            roleTitle: c.HeadOfState.Title,
            name: hosName,
            portraitSlug: isOtt ? "selim_iii" : "hos_default",
            metricLabel: "Meşruiyet",
            metricPct: hosLeg,
            metaLeft: hosAge,
            metaRight: isOtt ? "Cülus: 1789" : ""));

        leftRow.AddChild(BuildLeaderColumn(
            roleTitle: c.HeadOfGovernment.Title,
            name: hogName,
            portraitSlug: isOtt ? "koca_yusuf_pasa" : "hog_default",
            metricLabel: "İdari Yetkinlik",
            metricPct: hogAdm,
            metaLeft: hogAge,
            metaRight: isOtt ? "Sadaret: 1791" : ""));

        leftPad.AddChild(leftRow);
        layout.AddChild(leftPad);

        // --- İnce Dikey Pirinç Ayırıcı (üstten hafif aşağıda başlar) ---
        var divPad = new MarginContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        divPad.AddThemeConstantOverride("margin_top", 18);
        divPad.AddThemeConstantOverride("margin_bottom", 8);
        divPad.AddChild(new ColorRect
        {
            Color = PoliticsWindow.SatinBrass,
            Modulate = new Color(1f, 1f, 1f, 0.55f),
            CustomMinimumSize = new Vector2(1f, 0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        layout.AddChild(divPad);

        // --- Sağ Bölüm: Başlık Çizgisine Doğrudan Yapışık DÎVÂN-I HÜMÂYÛN Şeridi ---
        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rightCol.AddThemeConstantOverride("separation", 18);

        var divanHeader = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var divanStyle = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.EmeraldBand,
            BorderColor = PoliticsWindow.BrassHair,
            BorderWidthBottom = 1,
            ContentMarginLeft = 16f,
            ContentMarginRight = 16f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        };
        divanHeader.AddThemeStyleboxOverride("panel", divanStyle);

        var divanLbl = PoliticsUi.Text(isOtt ? "DÎVÂN-I HÜMÂYÛN" : "HÜKÜMET MECLİSİ", 12, PoliticsWindow.SatinBrass);
        divanLbl.HorizontalAlignment = HorizontalAlignment.Center;
        divanHeader.AddChild(divanLbl);
        rightCol.AddChild(divanHeader);

        layout.AddChild(rightCol);
        host.AddChild(layout);
    }

    private static VBoxContainer BuildLeaderColumn(
        string roleTitle,
        string name,
        string portraitSlug,
        string metricLabel,
        int metricPct,
        string metaLeft,
        string metaRight)
    {
        var col = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(296f, 0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        col.AddThemeConstantOverride("separation", 0);

        // --- Çerçeve Üstü Temiz Serif Başlık ---
        var titleWrap = new MarginContainer();
        titleWrap.AddThemeConstantOverride("margin_bottom", 12);

        var titleStack = new VBoxContainer();
        titleStack.AddThemeConstantOverride("separation", 2);
        titleStack.AddChild(PoliticsUi.Text(roleTitle.ToUpperInvariant(), 11, PoliticsWindow.MutedBrass));
        titleStack.AddChild(PoliticsWindow.SerifLabel(name, 24, PoliticsWindow.IvoryText));
        titleWrap.AddChild(titleStack);
        col.AddChild(titleWrap);

        // --- Çift İnce Saten Pirinç Portre Çerçevesi (3:4, biraz daha büyük ve heybetli) ---
        var outerFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(296f, 394f),
            TooltipText = $"{name} (portre: assets/portraits/{portraitSlug}.png)"
        };
        var outerStyle = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.EmeraldRecess,
            BorderColor = PoliticsWindow.SatinBrass,
            ContentMarginLeft = 3f,
            ContentMarginRight = 3f,
            ContentMarginTop = 3f,
            ContentMarginBottom = 3f
        };
        outerStyle.SetBorderWidthAll(1);
        outerFrame.AddThemeStyleboxOverride("panel", outerStyle);

        var innerFrame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var innerStyle = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.EmeraldRecess,
            BorderColor = PoliticsWindow.BrassHair,
            ContentMarginLeft = 1f,
            ContentMarginRight = 1f,
            ContentMarginTop = 1f,
            ContentMarginBottom = 1f
        };
        innerStyle.SetBorderWidthAll(1);
        innerFrame.AddThemeStyleboxOverride("panel", innerStyle);

        var portrait = new TextureRect
        {
            Texture = PoliticsUi.LoadPortrait(portraitSlug),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        innerFrame.AddChild(portrait);
        outerFrame.AddChild(innerFrame);
        col.AddChild(outerFrame);

        // --- Alt İnce Gösterge Kutusu ---
        var footer = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var footerStyle = new StyleBoxFlat
        {
            BgColor = PoliticsWindow.EmeraldRecess,
            BorderColor = PoliticsWindow.BrassHair,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderWidthTop = 0,
            ContentMarginLeft = 14f,
            ContentMarginRight = 14f,
            ContentMarginTop = 12f,
            ContentMarginBottom = 12f
        };
        footer.AddThemeStyleboxOverride("panel", footerStyle);

        var fCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        fCol.AddThemeConstantOverride("separation", 7);

        fCol.AddChild(PoliticsUi.Text($"{metricLabel}  •  %{metricPct}", 11, PoliticsWindow.IvoryText));
        fCol.AddChild(BuildSlimSegmentedBar(metricPct));

        if (!string.IsNullOrEmpty(metaLeft) || !string.IsNullOrEmpty(metaRight))
        {
            var metaRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var leftLbl = PoliticsUi.Text(metaLeft, 10, PoliticsWindow.MutedBrass);
            leftLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            metaRow.AddChild(leftLbl);
            if (!string.IsNullOrEmpty(metaRight))
                metaRow.AddChild(PoliticsUi.Text(metaRight, 10, PoliticsWindow.MutedBrass));
            fCol.AddChild(metaRow);
        }

        footer.AddChild(fCol);
        col.AddChild(footer);

        return col;
    }

    private static HBoxContainer BuildSlimSegmentedBar(int pct)
    {
        int clamped = System.Math.Clamp(pct, 0, 100);
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 3);

        for (int i = 0; i < 5; i++)
        {
            int segVal = System.Math.Clamp((clamped - i * 20) * 5, 0, 100);
            var seg = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 100,
                Value = segVal,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0f, 6f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            seg.AddThemeStyleboxOverride("background", PoliticsUi.Box(
                new Color(0.05f, 0.10f, 0.09f, 1f),
                PoliticsWindow.BrassFaint,
                borderW: 1, margin: 0f, radius: 0));
            seg.AddThemeStyleboxOverride("fill", PoliticsUi.Box(
                PoliticsWindow.SatinBrass,
                PoliticsWindow.SatinBrass,
                borderW: 0, margin: 0f, radius: 0));
            row.AddChild(seg);
        }

        return row;
    }
}
