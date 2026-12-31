using System;
using System.Linq;
using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Sekme 2: ZÜMRELER — 2x3 zümre kartları ve sağda etkileşim/talep paneli.</summary>
public static class FactionsTab
{
    public static void Build(VBoxContainer host, YonetimState st, Action onRefresh)
    {
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 12);

        var grid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.68f
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);

        foreach (var f in st.Factions)
        {
            bool selected = f.Id == st.SelectedFactionId;
            var card = PoliticsUi.SectionCard(f.Name.ToUpperInvariant(), out var body, f.Status);
            if (selected)
                card.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoCard, PoliticsUi.GoldBright, 2, 0f, 2));

            var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            h.AddThemeConstantOverride("separation", 10);
            var iconCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            iconCol.AddThemeConstantOverride("separation", 4);
            var igTex = PoliticsUi.FactionIcon(f.Id);
            if (igTex != null)
            {
                iconCol.AddChild(new TextureRect
                {
                    Texture = igTex,
                    CustomMinimumSize = new Vector2(68f, 68f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
                });
            }
            else
            {
                iconCol.AddChild(new TextureRect
                {
                    Texture = PoliticsUi.LoadPortrait(f.LeaderSlug),
                    CustomMinimumSize = new Vector2(68f, 84f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
                });
            }
            h.AddChild(iconCol);

            var stats = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            stats.AddThemeConstantOverride("separation", 4);
            stats.AddChild(PoliticsUi.BodyLabel($"Nüfuz: %{f.Influence}", 13, PoliticsUi.Ivory, bold: true));
            stats.AddChild(PoliticsUi.ThinBar(f.Influence * 2, PoliticsUi.GoldBright, 6f));
            stats.AddChild(PoliticsUi.BodyLabel($"Rıza: %{f.Approval}", 13, PoliticsUi.RatingTextColor(f.Approval), bold: true));
            stats.AddChild(PoliticsUi.ThinBar(f.Approval, PoliticsUi.RatingColor(f.Approval), 6f));
            stats.AddChild(PoliticsUi.BodyLabel(f.Effect, 12, PoliticsUi.ParchmentMuted));
            h.AddChild(stats);
            body.AddChild(h);

            var pickBtn = PoliticsUi.ActionBtn(selected ? "Seçili" : "İncele", () =>
            {
                st.SelectedFactionId = f.Id;
                onRefresh();
            }, primary: selected, size: 12);
            body.AddChild(pickBtn);
            grid.AddChild(card);
        }
        row.AddChild(grid);

        // Sağ Detay Paneli
        var sel = st.Factions.FirstOrDefault(x => x.Id == st.SelectedFactionId) ?? st.Factions[0];
        var detail = PoliticsUi.SectionCard("ZÜMRE DENGESİ & ETKİLEŞİM", out var dBody);
        detail.SizeFlagsStretchRatio = 0.32f;

        var dHdr = new HBoxContainer();
        dHdr.AddThemeConstantOverride("separation", 10);
        var selIg = PoliticsUi.FactionIcon(sel.Id);
        if (selIg != null)
        {
            dHdr.AddChild(new TextureRect
            {
                Texture = selIg,
                CustomMinimumSize = new Vector2(44f, 44f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            });
        }
        dHdr.AddChild(PoliticsUi.DisplayLabel(sel.Name.ToUpperInvariant(), 18, PoliticsUi.GoldBright));
        dBody.AddChild(dHdr);
        dBody.AddChild(PoliticsUi.Badge($"{sel.Status} (%{sel.Approval})", PoliticsUi.RatingTextColor(sel.Approval)));
        dBody.AddChild(PoliticsUi.Divider());
        dBody.AddChild(PoliticsUi.BodyLabel($"Nüfuz: %{sel.Influence}  ·  Radikalleşme: %{sel.Radicalism}", 14, PoliticsUi.Ivory));
        dBody.AddChild(PoliticsUi.BodyLabel($"Aktif Talepler: {sel.Demands}", 14, PoliticsUi.AmberText, wrap: true));
        dBody.AddChild(PoliticsUi.BodyLabel($"İmtiyazlar: {sel.Privileges}", 14, PoliticsUi.ParchmentMuted, wrap: true));
        dBody.AddChild(PoliticsUi.Divider());

        dBody.AddChild(PoliticsUi.ActionBtn("İmtiyaz Ver (+8 Rıza, -2 Otorite)", () =>
        {
            sel.Approval = Math.Min(100, sel.Approval + 8);
            st.Authority = Math.Max(0, st.Authority - 2);
            st.LastToast = $"{sel.Name} zümresine yeni imtiyaz tanındı.";
            onRefresh();
        }, primary: true));

        dBody.AddChild(PoliticsUi.ActionBtn("Müzakere Et (+4 Rıza, -100 Akçe)", () =>
        {
            sel.Approval = Math.Min(100, sel.Approval + 4);
            st.Treasury = Math.Max(0, st.Treasury - 100);
            st.LastToast = $"{sel.Name} temsilcileriyle görüşme tamamlandı.";
            onRefresh();
        }));

        dBody.AddChild(PoliticsUi.ActionBtn("Baskı Uygula (-10 Rıza, +5 Otorite)", () =>
        {
            sel.Approval = Math.Max(0, sel.Approval - 10);
            sel.Radicalism = Math.Min(100, sel.Radicalism + 8);
            st.Authority = Math.Min(100, st.Authority + 5);
            st.LastToast = $"{sel.Name} üzerine baskı uygulandı.";
            onRefresh();
        }, danger: true));

        row.AddChild(detail);
        host.AddChild(row);
    }
}
