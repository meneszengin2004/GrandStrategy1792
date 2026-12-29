using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Hükümet Unsurları: Sol çekmece için hiyerarşik Padişah ve Sadrazam portre kartları.
/// </summary>
public static class OverviewModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        host.AddChild(BuildFeatureCard(
            roleBadge: c.HeadOfState.Title.ToUpperInvariant(),
            name: hosName,
            officeLine: "Devlet Başkanı",
            subLine: isOtt ? "Hânedan-ı Âl-i Osmân" : PoliticsUi.RegimeNameTr(c.Regime),
            portraitSlug: isOtt ? "selim_iii" : "hos_default",
            portraitW: 156f,
            portraitH: 208f,
            accent: PoliticsUi.ImperialCrimson,
            imperial: true));

        host.AddChild(PoliticsUi.BrassDivider(18f));

        host.AddChild(BuildFeatureCard(
            roleBadge: c.HeadOfGovernment.Title.ToUpperInvariant(),
            name: hogName,
            officeLine: "Yürütme Başı",
            subLine: isOtt ? "Vezîr-i A'zam • Mutlak Vekil" : "",
            portraitSlug: isOtt ? "koca_yusuf_pasa" : "hog_default",
            portraitW: 144f,
            portraitH: 192f,
            accent: PoliticsUi.Brass,
            imperial: false));
    }

    private static PanelContainer BuildFeatureCard(
        string roleBadge,
        string name,
        string officeLine,
        string subLine,
        string portraitSlug,
        float portraitW,
        float portraitH,
        Color accent,
        bool imperial)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipChildren = CanvasItem.ClipChildrenMode.AndDraw
        };

        var cardBg = imperial
            ? new Color(0.088f, 0.136f, 0.125f, 0.96f)
            : new Color(0.074f, 0.118f, 0.109f, 0.95f);

        var style = new StyleBoxFlat
        {
            BgColor = cardBg,
            BorderColor = imperial ? PoliticsUi.Brass : PoliticsUi.BrassSoft,
            ContentMarginLeft = 0f,
            ContentMarginRight = 14f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 0f,
            ShadowColor = new Color(0f, 0f, 0f, 0.42f),
            ShadowSize = imperial ? 8 : 5,
            ShadowOffset = new Vector2(0f, 3f)
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(5);
        card.AddThemeStyleboxOverride("panel", style);

        var outerRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        outerRow.AddThemeConstantOverride("separation", 0);

        // Sol kenar ince vurgu şeridi (Padişah: Osmanlı kırmızısı, Sadrazam: antik pirinç)
        outerRow.AddChild(new ColorRect
        {
            Color = accent,
            CustomMinimumSize = new Vector2(4f, 0f),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        var pad = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        pad.AddThemeConstantOverride("margin_left", 14);
        pad.AddThemeConstantOverride("margin_right", 0);
        pad.AddThemeConstantOverride("margin_top", 14);
        pad.AddThemeConstantOverride("margin_bottom", 14);

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 16);

        row.AddChild(PoliticsUi.PortraitFrame(portraitSlug, name, portraitW, portraitH, imperial));

        var info = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        info.AddThemeConstantOverride("separation", 8);

        var badgeColor = imperial ? PoliticsUi.Gold : PoliticsUi.Brass;
        info.AddChild(PoliticsUi.Badge(roleBadge, badgeColor));

        var nameLbl = PoliticsUi.Text(name, imperial ? 22 : 19, PoliticsUi.Ink, wrap: true, shadow: true);
        info.AddChild(nameLbl);

        var rule = new ColorRect
        {
            Color = imperial ? PoliticsUi.Gold : PoliticsUi.BrassSoft,
            CustomMinimumSize = new Vector2(imperial ? 60f : 48f, 2f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        info.AddChild(rule);

        info.AddChild(PoliticsUi.Text(officeLine, 12, imperial ? PoliticsUi.Gold : PoliticsUi.Amber, wrap: true));

        if (!string.IsNullOrWhiteSpace(subLine))
            info.AddChild(PoliticsUi.Text(subLine, 11, PoliticsUi.Muted, wrap: true));

        row.AddChild(info);
        pad.AddChild(row);
        outerRow.AddChild(pad);
        card.AddChild(outerRow);
        return card;
    }
}
