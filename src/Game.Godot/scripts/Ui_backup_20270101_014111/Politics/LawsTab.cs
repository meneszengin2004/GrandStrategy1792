using System;
using System.Linq;
using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Sekme 3: KANUNLAR — 3 kategori sütunu ve aktif reform tasarısı çubuğu.</summary>
public static class LawsTab
{
    public static void Build(VBoxContainer host, YonetimState st, Action onRefresh)
    {
        var cols = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        cols.AddThemeConstantOverride("separation", 12);

        foreach (var cat in new[] { "İDARE & HUKUK", "MALİYE & TOPRAK", "ORDU & TOPLUM" })
        {
            var card = PoliticsUi.SectionCard(cat, out var body);
            foreach (var law in st.Laws.Where(l => l.Category == cat))
            {
                var lp = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                lp.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoCard, PoliticsUi.BronzeSoft, 1, 8f, 2));
                var v = new VBoxContainer();
                v.AddThemeConstantOverride("separation", 2);
                v.AddChild(PoliticsUi.BodyLabel(law.Slot, 12, PoliticsUi.ParchmentMuted));
                v.AddChild(PoliticsUi.DisplayLabel(law.ActiveLaw, 14, PoliticsUi.GoldBright));
                v.AddChild(PoliticsUi.BodyLabel(law.Effects, 12, PoliticsUi.GreenText));
                lp.AddChild(v);
                body.AddChild(lp);
            }
            cols.AddChild(card);
        }
        host.AddChild(cols);

        // Alt Aktif Tasarı Çubuğu
        var bill = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        bill.AddThemeStyleboxOverride("panel", PoliticsUi.Box(FermanTheme.ParchmentCard, FermanTheme.IznikCobalt, 2, 10f, 2));
        var bRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        bRow.AddThemeConstantOverride("separation", 12);

        bRow.AddChild(PoliticsUi.DisplayLabel("YÜRÜRLÜKTEKİ TASARI: Nizâm-ı Cedid Ordusu", 14, PoliticsUi.GoldBright));
        var barWrap = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        barWrap.AddChild(PoliticsUi.BodyLabel($"%{st.ActiveBillProgress} · {(st.ActiveBillRunning ? "Devam Ediyor" : "Durduruldu")}", 12, PoliticsUi.Ivory));
        barWrap.AddChild(PoliticsUi.ThinBar(st.ActiveBillProgress, PoliticsUi.GoldBright, 9f));
        bRow.AddChild(barWrap);

        bRow.AddChild(PoliticsUi.ActionBtn("Hızlandır (+%10)", () =>
        {
            st.ActiveBillProgress = Math.Min(100, st.ActiveBillProgress + 10);
            st.LastToast = "Nizâm-ı Cedid tasarısı hızlandırıldı.";
            onRefresh();
        }, primary: true));

        bRow.AddChild(PoliticsUi.ActionBtn(st.ActiveBillRunning ? "Durdur" : "Devam Et", () =>
        {
            st.ActiveBillRunning = !st.ActiveBillRunning;
            st.LastToast = st.ActiveBillRunning ? "Tasarı yeniden başlatıldı." : "Tasarı görüşmesi durduruldu.";
            onRefresh();
        }, danger: st.ActiveBillRunning));

        bill.AddChild(bRow);
        host.AddChild(bill);
    }
}
