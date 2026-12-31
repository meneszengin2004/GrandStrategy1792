using System;
using System.Linq;
using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Sekme 4: KURUMLAR — 6 devlet kurumu, I-V seviyeleri ve yatırım kontrolleri.</summary>
public static class InstitutionsTab
{
    public static void Build(VBoxContainer host, YonetimState st, Action onRefresh)
    {
        int totalUpkeep = st.Institutions.Sum(i => i.Upkeep);
        var summary = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        summary.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoPanel, PoliticsUi.BronzeSoft, 1, 8f, 2));
        var sRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        sRow.AddThemeConstantOverride("separation", 36);
        sRow.AddChild(PoliticsUi.DisplayLabel($"TOPLAM BÜROKRASİ: {st.AdminUsed} / {st.AdminCap}", 13, PoliticsUi.GoldBright));
        sRow.AddChild(PoliticsUi.DisplayLabel($"AYLIK MALİYET: -{totalUpkeep:N0} Akçe", 13, PoliticsUi.CrimsonText));
        sRow.AddChild(PoliticsUi.DisplayLabel($"KURUMSAL VERİM: %{st.Bureaucracy}", 13, PoliticsUi.GreenText));
        summary.AddChild(sRow);
        host.AddChild(summary);

        var grid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);

        foreach (var inst in st.Institutions)
        {
            var card = PoliticsUi.SectionCard(inst.Name, out var body, $"Sev. {inst.Level}/{inst.MaxLevel}");
            body.AddChild(PoliticsUi.BodyLabel(inst.Subtitle, 13, PoliticsUi.ParchmentMuted, italic: true));

            var pips = new HBoxContainer();
            pips.AddThemeConstantOverride("separation", 6);
            string[] roman = { "I", "II", "III", "IV", "V" };
            for (int lv = 1; lv <= inst.MaxLevel; lv++)
            {
                bool on = lv <= inst.Level;
                var pp = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                pp.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
                    on ? FermanTheme.IznikCobalt : PoliticsUi.EspressoWell,
                    on ? PoliticsUi.GoldBright : PoliticsUi.BronzeFaint, 1, 4f, 2));
                var rl = PoliticsUi.DisplayLabel(roman[lv - 1], 12, on ? FermanTheme.GoldLight : PoliticsUi.ParchmentDim);
                rl.HorizontalAlignment = HorizontalAlignment.Center;
                pp.AddChild(rl);
                pips.AddChild(pp);
            }
            body.AddChild(pips);

            int pct = inst.NextCost > 0 ? inst.Investment * 100 / inst.NextCost : 100;
            body.AddChild(PoliticsUi.BodyLabel($"Yatırım: {inst.Investment} / {inst.NextCost}", 12, PoliticsUi.Ivory));
            body.AddChild(PoliticsUi.ThinBar(pct, PoliticsUi.GoldBright, 7f));
            body.AddChild(PoliticsUi.BodyLabel(inst.Effect, 13, PoliticsUi.GreenText, bold: true));
            body.AddChild(PoliticsUi.BodyLabel($"Aylık Bakım: -{inst.Upkeep:N0} Akçe", 12, PoliticsUi.ParchmentMuted));

            var btns = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            btns.AddThemeConstantOverride("separation", 6);
            btns.AddChild(PoliticsUi.ActionBtn("-", () =>
            {
                if (inst.Level > 1)
                {
                    inst.Level--;
                    inst.Upkeep = Math.Max(400, inst.Upkeep - 600);
                    st.LastToast = $"{inst.Name} seviyesi düşürüldü.";
                    onRefresh();
                }
            }, danger: true));
            var upBtn = PoliticsUi.ActionBtn("SEVİYE YÜKSELT", () =>
            {
                if (inst.Level < inst.MaxLevel)
                {
                    inst.Level++;
                    inst.Investment = 0;
                    inst.Upkeep += 600;
                    st.Bureaucracy = Math.Min(100, st.Bureaucracy + 3);
                    st.LastToast = $"{inst.Name} Seviye {inst.Level} oldu.";
                    onRefresh();
                }
            }, primary: true, size: 12);
            upBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            btns.AddChild(upBtn);
            body.AddChild(btns);

            grid.AddChild(card);
        }

        host.AddChild(grid);
    }
}
