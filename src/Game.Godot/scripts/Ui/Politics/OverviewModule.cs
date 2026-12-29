using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Hükümet Unsurları: Tam ekran pencerenin sol sütununda hiyerarşik Padişah ve Sadrazam portre kartları.
/// </summary>
public static class OverviewModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        // Tam ekran gövde içinde sola yaslı ana düzen
        var layout = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        layout.AddThemeConstantOverride("separation", 24);

        var leftCol = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(430f, 0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        leftCol.AddThemeConstantOverride("separation", 14);

        leftCol.AddChild(BuildFeatureCard(
            roleBadge: c.HeadOfState.Title.ToUpperInvariant(),
            name: hosName,
            officeLine: "Devlet Başkanı",
            subLine: isOtt ? "Hânedan-ı Âl-i Osmân" : PoliticsUi.RegimeNameTr(c.Regime),
            portraitSlug: isOtt ? "selim_iii" : "hos_default",
            portraitW: 156f,
            portraitH: 208f,
            accent: PoliticsUi.ImperialCrimson,
            imperial: true));

        leftCol.AddChild(PoliticsUi.BrassDivider(18f));

        leftCol.AddChild(BuildFeatureCard(
            roleBadge: c.HeadOfGovernment.Title.ToUpperInvariant(),
            name: hogName,
            officeLine: "Yürütme Başı",
            subLine: isOtt ? "Vezîr-i A'zam • Mutlak Vekil" : "",
            portraitSlug: isOtt ? "koca_yusuf_pasa" : "hog_default",
            portraitW: 144f,
            portraitH: 192f,
            accent: PoliticsUi.Brass,
            imperial: false));

        layout.AddChild(leftCol);

        // Sağ alan şimdilik boş bırakılır (ileride diğer hükümet unsurları buraya eklenecek)
        layout.AddChild(new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        host.AddChild(layout);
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
        // Not: ClipChildren kesinlikle kapalı olmalı; aksi halde Godot 4 StyleBoxFlat arka planı altındaki portre ve metinleri karartır.
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        var cardBg = imperial
            ? new Color(0.090f, 0.140f, 0.128f, 0.96f)
            : new Color(0.076f, 0.120f, 0.110f, 0.95f);

        var style = new StyleBoxFlat
        {
            BgColor = cardBg,
            BorderColor = imperial ? PoliticsUi.Brass : PoliticsUi.BrassSoft,
            ContentMarginLeft = 0f,
            ContentMarginRight = 16f,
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
