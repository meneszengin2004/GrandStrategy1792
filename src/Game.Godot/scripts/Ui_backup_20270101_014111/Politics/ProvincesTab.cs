using System;
using System.Linq;
using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Sekme 5: TAŞRA — Eyalet tablosu ve seçili eyalet dosyası.</summary>
public static class ProvincesTab
{
    public static void Build(VBoxContainer host, YonetimState st, Action onRefresh)
    {
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 12);

        var tableCard = PoliticsUi.SectionCard("EYALETLER & TAŞRA İDARESİ", out var tBody);
        tableCard.SizeFlagsStretchRatio = 0.65f;

        var hdr = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hdr.AddChild(FixedLbl("EYALET", 110f, PoliticsUi.GoldBright, true));
        hdr.AddChild(FixedLbl("VALİ / ÂYÂN", 150f, PoliticsUi.GoldBright, true));
        hdr.AddChild(FixedLbl("OTORİTE", 90f, PoliticsUi.GoldBright, true));
        hdr.AddChild(FixedLbl("VERGİ", 90f, PoliticsUi.GoldBright, true));
        hdr.AddChild(FixedLbl("ASAYİŞ", 68f, PoliticsUi.GoldBright, true));
        hdr.AddChild(FixedLbl("RİSK", 96f, PoliticsUi.GoldBright, true));
        tBody.AddChild(hdr);
        tBody.AddChild(PoliticsUi.Divider());

        foreach (var p in st.Provinces)
        {
            bool sel = p.Name == st.SelectedProvince;
            var btn = new Button
            {
                Text = "",
                CustomMinimumSize = new Vector2(0f, 44f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            btn.AddThemeStyleboxOverride("normal", PoliticsUi.Box(
                sel ? FermanTheme.ParchmentHover : (p.RevoltRisk >= 50 ? new Color("edd7d2") : PoliticsUi.EspressoCard),
                sel ? PoliticsUi.GoldBright : PoliticsUi.BronzeFaint, 1, 6f, 2));
            btn.Pressed += () =>
            {
                st.SelectedProvince = p.Name;
                onRefresh();
            };

            var r = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            r.AddThemeConstantOverride("separation", 6);
            r.AddChild(FixedLbl($"  {p.Name}", 110f, PoliticsUi.Ivory, true));
            r.AddChild(FixedLbl(p.Governor, 150f, PoliticsUi.ParchmentMuted));
            r.AddChild(FixedLbl($"%{p.Authority}", 90f, PoliticsUi.RatingTextColor(p.Authority), true));
            r.AddChild(FixedLbl($"%{p.TaxYield}", 90f, PoliticsUi.RatingTextColor(p.TaxYield), true));
            r.AddChild(FixedLbl($"%{p.Order}", 68f, PoliticsUi.Ivory));
            string riskStr = p.RevoltRisk >= 50 ? $"Yüksek %{p.RevoltRisk}" : (p.RevoltRisk >= 25 ? "Orta" : "Düşük");
            r.AddChild(FixedLbl(riskStr, 96f, p.RevoltRisk >= 50 ? PoliticsUi.CrimsonText : (p.RevoltRisk >= 25 ? PoliticsUi.AmberText : PoliticsUi.GreenText), true));
            btn.AddChild(r);
            tBody.AddChild(btn);
        }
        row.AddChild(tableCard);

        // Sağ Eyalet Dosyası
        var sp = st.Provinces.FirstOrDefault(x => x.Name == st.SelectedProvince) ?? st.Provinces[0];
        var dCard = PoliticsUi.SectionCard($"{sp.Name.ToUpperInvariant()} EYALETİ", out var dBody);
        dCard.SizeFlagsStretchRatio = 0.35f;

        dBody.AddChild(PoliticsUi.DisplayLabel(sp.Governor, 15, PoliticsUi.GoldBright));
        dBody.AddChild(PoliticsUi.BodyLabel(sp.Note, 13, PoliticsUi.ParchmentMuted, wrap: true));
        dBody.AddChild(PoliticsUi.Divider());
        dBody.AddChild(PoliticsUi.BodyLabel($"Vergi Kaybı: -{sp.TaxLoss:N0} Akçe/ay", 14, PoliticsUi.CrimsonText, bold: true));
        dBody.AddChild(PoliticsUi.BodyLabel($"Yerel Garnizon: {sp.Garrison:N0}", 14, PoliticsUi.Ivory));
        dBody.AddChild(PoliticsUi.BodyLabel($"Merkez Kontrolü: %{sp.Authority}", 14, PoliticsUi.RatingTextColor(sp.Authority)));
        dBody.AddChild(PoliticsUi.ThinBar(sp.Authority, PoliticsUi.RatingColor(sp.Authority), 8f));
        dBody.AddChild(PoliticsUi.BodyLabel($"İsyan Eğilimi: %{sp.RevoltRisk}", 14, sp.RevoltRisk >= 50 ? PoliticsUi.CrimsonText : PoliticsUi.AmberText));
        dBody.AddChild(PoliticsUi.ThinBar(sp.RevoltRisk, PoliticsUi.CrimsonBad, 8f));
        dBody.AddChild(PoliticsUi.Divider());

        dBody.AddChild(PoliticsUi.ActionBtn("Sefer Hazırla", () =>
        {
            sp.RevoltRisk = Math.Max(0, sp.RevoltRisk - 12);
            sp.Authority = Math.Min(100, sp.Authority + 10);
            st.LastToast = $"{sp.Name} üzerine sefer hazırlığı başlatıldı.";
            onRefresh();
        }, danger: true));
        dBody.AddChild(PoliticsUi.ActionBtn("Af ve Uzlaşı Teklif Et", () =>
        {
            sp.RevoltRisk = Math.Max(0, sp.RevoltRisk - 15);
            sp.TaxYield = Math.Min(100, sp.TaxYield + 5);
            st.LastToast = $"{sp.Name} yönetimine uzlaşı fermanı gönderildi.";
            onRefresh();
        }, primary: true));
        dBody.AddChild(PoliticsUi.ActionBtn("Valiyi Değiştir", () =>
        {
            sp.Governor = "Merkez Atamalı Paşa";
            sp.Authority = Math.Min(100, sp.Authority + 18);
            st.LastToast = $"{sp.Name} eyaletine merkezden yeni vali atandı.";
            onRefresh();
        }));

        row.AddChild(dCard);
        host.AddChild(row);
    }

    private static Label FixedLbl(string text, float width, Color color, bool display = false)
    {
        var l = display ? PoliticsUi.DisplayLabel(text, 11, color) : PoliticsUi.BodyLabel(text, 13, color);
        l.CustomMinimumSize = new Vector2(width, 0f);
        l.VerticalAlignment = VerticalAlignment.Center;
        return l;
    }
}
