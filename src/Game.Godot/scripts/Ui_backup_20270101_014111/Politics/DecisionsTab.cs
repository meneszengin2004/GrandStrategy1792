using System;
using System.Linq;
using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Sekme 6: KARARLAR — Ferman listesi, tuğralı detay paneli ve mühürleme kaydı.</summary>
public static class DecisionsTab
{
    public static void Build(VBoxContainer host, YonetimState st, Action onRefresh)
    {
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 12);

        var listCard = PoliticsUi.SectionCard("FERMAN & KARARLAR", out var lBody);
        listCard.SizeFlagsStretchRatio = 0.55f;

        foreach (var d in st.Decisions)
        {
            bool sel = d.Id == st.SelectedDecisionId;
            var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            p.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
                sel ? FermanTheme.ParchmentHover : PoliticsUi.EspressoCard,
                sel ? PoliticsUi.GoldBright : PoliticsUi.BronzeSoft, sel ? 2 : 1, 8f, 2));

            var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            h.AddThemeConstantOverride("separation", 10);

            var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            v.AddThemeConstantOverride("separation", 2);
            var tRow = new HBoxContainer();
            tRow.AddThemeConstantOverride("separation", 8);
            tRow.AddChild(PoliticsUi.DisplayLabel(d.Title, 14, PoliticsUi.Ivory));
            if (d.Enacted)
                tRow.AddChild(PoliticsUi.Badge("MÜHÜRLENDİ", PoliticsUi.GoldBright));
            else if (d.Ready)
                tRow.AddChild(PoliticsUi.Badge("HAZIR", PoliticsUi.GreenText));
            else
                tRow.AddChild(PoliticsUi.Badge("KİLİTLİ", PoliticsUi.AmberText));
            v.AddChild(tRow);
            v.AddChild(PoliticsUi.BodyLabel(d.Ready ? d.ShortEffect : d.Requirement, 13, PoliticsUi.ParchmentMuted));
            h.AddChild(v);

            h.AddChild(PoliticsUi.ActionBtn("Seç", () =>
            {
                st.SelectedDecisionId = d.Id;
                onRefresh();
            }, primary: sel, size: 12));
            p.AddChild(h);
            lBody.AddChild(p);
        }
        row.AddChild(listCard);

        // Sağ Detay Paneli
        var sd = st.Decisions.FirstOrDefault(x => x.Id == st.SelectedDecisionId) ?? st.Decisions[0];
        var dCard = PoliticsUi.SectionCard($"SEÇİLİ KARAR: {sd.Title.ToUpperInvariant()}", out var dBody);
        dCard.SizeFlagsStretchRatio = 0.45f;

        dBody.AddChild(PoliticsUi.BodyLabel(sd.Description, 14, PoliticsUi.Ivory, wrap: true));
        dBody.AddChild(PoliticsUi.Divider());

        var effRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        effRow.AddThemeConstantOverride("separation", 10);
        var gains = PoliticsUi.SectionCard("KAZANIMLAR", out var gBody);
        gBody.AddChild(PoliticsUi.BodyLabel(sd.Gains, 13, PoliticsUi.GreenText, wrap: true));
        var risks = PoliticsUi.SectionCard("RİSKLER", out var rBody);
        rBody.AddChild(PoliticsUi.BodyLabel(sd.Risks, 13, PoliticsUi.CrimsonText, wrap: true));
        effRow.AddChild(gains);
        effRow.AddChild(risks);
        dBody.AddChild(effRow);

        dBody.AddChild(PoliticsUi.BodyLabel($"Maliyet: {sd.AuthorityCost} Otorite · {sd.TreasuryCost:N0} Akçe", 13, PoliticsUi.GoldBright, bold: true));

        var enactBtn = PoliticsUi.ActionBtn(
            sd.Enacted ? "MÜHÜRLENDİ" : (sd.Ready ? "FERMANI MÜHÜRLE" : "ŞARTLAR EKSİK"),
            () =>
            {
                if (!sd.Ready || sd.Enacted) return;
                sd.Enacted = true;
                st.Authority = Math.Max(0, st.Authority - sd.AuthorityCost);
                st.Treasury = Math.Max(0, st.Treasury - sd.TreasuryCost);
                st.DecisionLog.Insert(0, $"{sd.Title} · 1792");
                st.LastToast = $"Ferman mühürlendi: {sd.Title}";
                onRefresh();
            },
            primary: sd.Ready && !sd.Enacted,
            size: 14);
        enactBtn.Disabled = !sd.Ready || sd.Enacted;
        dBody.AddChild(enactBtn);

        dBody.AddChild(PoliticsUi.Divider());
        dBody.AddChild(PoliticsUi.DisplayLabel("SON ALINAN KARARLAR", 11, PoliticsUi.ParchmentMuted));
        foreach (var entry in st.DecisionLog.Take(4))
            dBody.AddChild(PoliticsUi.BodyLabel($"• {entry}", 13, PoliticsUi.ParchmentMuted));

        row.AddChild(dCard);
        host.AddChild(row);
    }
}
