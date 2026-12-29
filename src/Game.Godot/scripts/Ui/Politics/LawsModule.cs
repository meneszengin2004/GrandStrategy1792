using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Modül 3: Kanunlar — Ekran Görüntüsü (115) Victoria 3 3 sütunlu bordo başlıklı düzen:
/// Güç Yapısı | Toplum ve Hukuk | İdare ve Reform — her satırda ikon, aktif kanun ve ⇄ değiştirici.
/// </summary>
public sealed class LawsModule
{
    private readonly Dictionary<string, string> _selectedLaws = new();
    private string? _expandedLaw;
    public string? ActiveAgenda { get; private set; }

    private sealed record LawSlot(string Column, string Title, string IconFile, string[] Options, string DefaultOpt, string Impact);

    private static LawSlot[] SlotsFor(CountryState c)
    {
        bool isOtt = c.Tag == "OTT";
        return new[]
        {
            new LawSlot("Güç Yapısı", "Yönetim İlkeleri", "ig_palace.png",
                new[] { "Mutlak Monarşi", "Meşruti Monarşi", "Cumhuriyet" },
                PoliticsUi.RegimeNameTr(c.Regime),
                "Meşruiyet ve yürütme yetkisi dengesini belirler."),
            new LawSlot("Güç Yapısı", "İktidar Dağılımı", "tab_overview.png",
                new[] { "Otokrasi", "Sınırlı Temsil", "Meclis Egemenliği" },
                c.Regime == RegimeType.AbsoluteMonarchy ? "Otokrasi" : "Sınırlı Temsil",
                "Çıkar gruplarının siyasi ağırlığını değiştirir."),
            new LawSlot("Güç Yapısı", "Bürokrasi Düzeni", "ig_bureau.png",
                new[] { "Kalıtsal Memuriyet", "Atamalı Bürokrasi", "Seçkin İmtihan Sistemi" },
                "Atamalı Bürokrasi",
                "Merkezi karar alma hızını ve reform uyumunu etkiler."),

            new LawSlot("Toplum ve Hukuk", "Din ve Devlet", "ig_ulema.png",
                isOtt ? new[] { "Şer'i ve Örfi Hukuk", "İslami Devlet", "Seküler Reform" }
                      : new[] { "Devlet Kilisesi", "Dini Hoşgörü", "Devlet-Din Ayrılığı" },
                isOtt ? "Şer'i ve Örfi Hukuk" : "Devlet Kilisesi",
                "Ruhban / Ulema desteğini ve istikrarı şekillendirir."),
            new LawSlot("Toplum ve Hukuk", "Tevaa ve Vatandaşlık", "ig_ayan.png",
                isOtt ? new[] { "Millet Sistemi", "Osmanlılık Reformu", "Eşit Yurttaşlık" }
                      : new[] { "Sınıflı Toplum", "Kültürel Uyum", "Eşit Yurttaşlık" },
                isOtt ? "Millet Sistemi" : "Sınıflı Toplum",
                "Taşradaki farklı toplulukların devlete bağlılığını belirler."),
            new LawSlot("Toplum ve Hukuk", "Basın ve İfade", "tab_laws.png",
                new[] { "Saray Denetimi", "Sınırlı Yayın", "Özgür Basın" },
                c.Regime == RegimeType.ParliamentaryRepublic ? "Sınırlı Yayın" : "Saray Denetimi",
                "Reform fikirlerinin yayılma hızını ve huzursuzluğu etkiler."),

            new LawSlot("İdare ve Reform", "Taşra Yönetimi", "tab_cabinet.png",
                isOtt ? new[] { "Eyalet ve Sancak", "Vilayet Reformu", "Merkezi Valilik" }
                      : new[] { "Bölgesel İmtiyaz", "Eyalet İdaresi", "Merkezi Yönetim" },
                isOtt ? "Eyalet ve Sancak" : "Eyalet İdaresi",
                "Âyân ve yerel beylerin özerkliğini sınırlar."),
            new LawSlot("İdare ve Reform", "Reform Çizgisi", "ig_army.png",
                isOtt ? new[] { "Klasik Düzen", "Nizam-ı Cedid", "Kapsamlı Modernleşme" }
                      : new[] { "Muhafazakâr Statüko", "Aydınlanmacı Reform", "Radikal Dönüşüm" },
                isOtt ? "Nizam-ı Cedid" : "Muhafazakâr Statüko",
                "1792 dönem olaylarını ve çıkar grubu tepkilerini tetikler.")
        };
    }

    public void Build(VBoxContainer host, CountryState c, Action onChanged)
    {
        var slots = SlotsFor(c);

        if (!string.IsNullOrEmpty(ActiveAgenda))
        {
            var banner = PoliticsUi.RowCard(out var bb, PoliticsUi.Gold, PoliticsUi.BgRowAlt, 12f, 7f);
            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 10);
            var lbl = PoliticsUi.Text($"Gündemdeki Kanun Tasarısı:  {ActiveAgenda}", 12, PoliticsUi.Gold, wrap: true);
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(lbl);
            row.AddChild(PoliticsUi.Btn("Gündemden Kaldır", () =>
            {
                ActiveAgenda = null;
                onChanged();
            }, 10));
            bb.AddChild(row);
            host.AddChild(banner);
        }

        // 3 Bordo Başlıklı Simetrik Kanun Sütunu (Ekran Görüntüsü 115)
        string[] colsOrder = { "Güç Yapısı", "Toplum ve Hukuk", "İdare ve Reform" };
        var grid = PoliticsUi.Columns(12);

        foreach (var colName in colsOrder)
        {
            var sec = PoliticsUi.ColumnSection(colName, out var body);
            sec.SizeFlagsStretchRatio = 1f;

            foreach (var s in slots.Where(x => x.Column == colName))
                body.AddChild(BuildLawRow(s, onChanged));

            grid.AddChild(sec);
        }

        host.AddChild(grid);
    }

    private PanelContainer BuildLawRow(LawSlot s, Action onChanged)
    {
        string current = _selectedLaws.TryGetValue(s.Title, out var saved) ? saved : s.DefaultOpt;
        bool open = _expandedLaw == s.Title;

        var rowCard = PoliticsUi.RowCard(out var body, open ? PoliticsUi.Gold : PoliticsUi.LineSoft, open ? PoliticsUi.BgRowAlt : PoliticsUi.BgRow, 10f, 8f);

        var main = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 10);
        main.AddChild(PoliticsUi.Icon(s.IconFile, 36f));

        var mid = PoliticsUi.Col(1);
        mid.Alignment = BoxContainer.AlignmentMode.Center;
        mid.AddChild(PoliticsUi.Text(s.Title, 10, PoliticsUi.Muted));
        mid.AddChild(PoliticsUi.Text(current, 14, PoliticsUi.Ink, wrap: true));
        main.AddChild(mid);

        var swapBtn = PoliticsUi.Btn(open ? "▲" : "⇄", () =>
        {
            _expandedLaw = open ? null : s.Title;
            onChanged();
        }, 12, active: open);
        swapBtn.CustomMinimumSize = new Vector2(30f, 28f);
        swapBtn.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        swapBtn.TooltipText = "Kanun seçeneklerini aç / kapat";
        main.AddChild(swapBtn);

        body.AddChild(main);

        if (open)
        {
            body.AddChild(PoliticsUi.Divider());
            body.AddChild(PoliticsUi.Text(s.Impact, 10, PoliticsUi.Muted, wrap: true));
            var optCol = PoliticsUi.Col(4);
            foreach (var opt in s.Options)
            {
                var captured = opt;
                bool isSel = captured == current;
                var b = PoliticsUi.Btn(isSel ? $"✓  {captured}" : captured, () =>
                {
                    _selectedLaws[s.Title] = captured;
                    ActiveAgenda = $"{s.Title} → {captured}";
                    _expandedLaw = null;
                    onChanged();
                }, 11, active: isSel);
                b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                optCol.AddChild(b);
            }
            body.AddChild(optCol);
        }

        return rowCard;
    }
}
