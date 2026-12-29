using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Hükümet Unsurları: şimdilik yalnızca Padişah ve Sadrazam portreleri.</summary>
public static class OverviewModule
{
    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        var (hosName, hogName) = PoliticsUi.ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);
        bool isOtt = c.Tag == "OTT";

        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        row.AddThemeConstantOverride("separation", 42);

        row.AddChild(BuildPortraitCard(
            c.HeadOfState.Title,
            hosName,
            isOtt ? "selim_iii" : "hos_default"));

        row.AddChild(BuildPortraitCard(
            c.HeadOfGovernment.Title,
            hogName,
            isOtt ? "koca_yusuf_pasa" : "hog_default"));

        host.AddChild(row);
    }

    private static PanelContainer BuildPortraitCard(string roleTitle, string name, string portraitSlug)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(280f, 0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        card.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
            new Color(0.090f, 0.145f, 0.135f, 0.96f),
            PoliticsUi.BrassSoft,
            1, 18f, 6, shadow: 6));

        var col = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 10);

        var roleLbl = PoliticsUi.Text(roleTitle.ToUpperInvariant(), 11, PoliticsUi.Gold);
        roleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(roleLbl);

        col.AddChild(PoliticsUi.PortraitFrame(portraitSlug, name, 210f, 280f));

        var nameLbl = PoliticsUi.Text(name, 20, PoliticsUi.Ink, shadow: true);
        nameLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(nameLbl);

        card.AddChild(col);
        return card;
    }
}
