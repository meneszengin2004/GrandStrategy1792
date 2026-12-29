using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 3: Yasalar ve Reformlar (etkileşimli 1792 yasa yuvaları ve gündem seçimi).</summary>
public sealed class LawsModule
{
    private readonly Dictionary<string, string> _selectedLaws = new();
    public string? ActiveAgenda { get; private set; }

    private sealed record LawSlot(string Category, string Title, string[] Options, string DefaultOpt, string Impact);

    private static LawSlot[] SlotsFor(CountryState c)
    {
        bool isOtt = c.Tag == "OTT";
        return new[]
        {
            new LawSlot("ANAYASA VE İKTİDAR", "Yönetim İlkeleri",
                new[] { "Mutlak Monarşi", "Meşruti Monarşi", "Cumhuriyet" },
                PoliticsUi.RegimeNameTr(c.Regime),
                "Meşruiyet ve yürütme yetkisi dengesini belirler."),
            new LawSlot("ANAYASA VE İKTİDAR", "İktidar Dağılımı",
                new[] { "Otokrasi", "Sınırlı Temsil", "Meclis Egemenliği" },
                c.Regime == RegimeType.AbsoluteMonarchy ? "Otokrasi" : "Sınırlı Temsil",
                "Çıkar gruplarının siyasi ağırlığını değiştirir."),
            new LawSlot("ANAYASA VE İKTİDAR", "Bürokrasi Düzeni",
                new[] { "Kalıtsal Memuriyet", "Atamalı Bürokrasi", "Seçkin İmtihan Sistemi" },
                "Atamalı Bürokrasi",
                "Merkezi karar alma hızını ve reform uyumunu etkiler."),
            new LawSlot("TOPLUM VE HUKUK", "Din ve Devlet",
                isOtt ? new[] { "Şer'i ve Örfi Hukuk", "İslami Devlet", "Seküler Reform" }
                      : new[] { "Devlet Kilisesi", "Dini Hoşgörü", "Devlet-Din Ayrılığı" },
                isOtt ? "Şer'i ve Örfi Hukuk" : "Devlet Kilisesi",
                "Ruhban / Ulema desteğini ve istikrarı şekillendirir."),
            new LawSlot("TOPLUM VE HUKUK", "Tevaa ve Vatandaşlık",
                isOtt ? new[] { "Millet Sistemi", "Osmanlılık Reformu", "Eşit Yurttaşlık" }
                      : new[] { "Sınıflı Toplum", "Kültürel Uyum", "Eşit Yurttaşlık" },
                isOtt ? "Millet Sistemi" : "Sınıflı Toplum",
                "Taşradaki farklı toplulukların devlete bağlılığını belirler."),
            new LawSlot("TOPLUM VE HUKUK", "Basın ve İfade",
                new[] { "Saray Denetimi", "Sınırlı Yayın", "Özgür Basın" },
                c.Regime == RegimeType.ParliamentaryRepublic ? "Sınırlı Yayın" : "Saray Denetimi",
                "Reform fikirlerinin yayılma hızını ve huzursuzluğu etkiler."),
            new LawSlot("İDARE VE REFORM", "Taşra Yönetimi",
                isOtt ? new[] { "Eyalet ve Sancak", "Vilayet Reformu", "Merkezi Valilik" }
                      : new[] { "Bölgesel İmtiyaz", "Eyalet İdaresi", "Merkezi Yönetim" },
                isOtt ? "Eyalet ve Sancak" : "Eyalet İdaresi",
                "Âyân ve yerel beylerin özerkliğini sınırlar."),
            new LawSlot("İDARE VE REFORM", "Reform Çizgisi",
                isOtt ? new[] { "Klasik Düzen", "Nizam-ı Cedid", "Kapsamlı Modernleşme" }
                      : new[] { "Muhafazakâr Statüko", "Aydınlanmacı Reform", "Radikal Dönüşüm" },
                isOtt ? "Nizam-ı Cedid" : "Muhafazakâr Statüko",
                "1792 dönem olaylarını ve çıkar grubu tepkilerini tetikler.")
        };
    }

    public void Build(VBoxContainer host, CountryState c, Action onChanged)
    {
        var slots = SlotsFor(c);

        // Aktif gündem banner'ı
        var banner = PoliticsUi.Card("AKTİF YASA GÜNDEMİ", out var bb, PoliticsUi.BgCardAlt, 12f);
        if (string.IsNullOrEmpty(ActiveAgenda))
        {
            bb.AddChild(PoliticsUi.Text("Herhangi bir yasa kartındaki seçeneklerden birine tıklayarak onu reform gündemine alabilirsin.", 12, PoliticsUi.Muted, wrap: true));
        }
        else
        {
            var row = new HBoxContainer();
            var lbl = PoliticsUi.Text($"Gündemdeki Reform:  {ActiveAgenda}", 13, PoliticsUi.Gold, wrap: true);
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(lbl);
            row.AddChild(PoliticsUi.Btn("Gündemden Kaldır", () =>
            {
                ActiveAgenda = null;
                onChanged();
            }, 11));
            bb.AddChild(row);
        }
        host.AddChild(banner);

        var cols = PoliticsUi.Columns(14);
        var left = PoliticsUi.Col(10);
        var right = PoliticsUi.Col(10);

        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            string current = _selectedLaws.TryGetValue(s.Title, out var saved) ? saved : s.DefaultOpt;

            var card = PoliticsUi.Card(s.Category, out var cb);
            var hRow = new HBoxContainer();
            var title = PoliticsUi.Text(s.Title, 15, PoliticsUi.Ink);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            hRow.AddChild(title);
            hRow.AddChild(PoliticsUi.Badge(current, PoliticsUi.Gold));
            cb.AddChild(hRow);
            cb.AddChild(PoliticsUi.Text(s.Impact, 11, PoliticsUi.Muted, wrap: true));

            var optRow = new HBoxContainer();
            optRow.AddThemeConstantOverride("separation", 5);
            foreach (var opt in s.Options)
            {
                var capturedOpt = opt;
                bool isSel = capturedOpt == current;
                var btn = PoliticsUi.Btn(capturedOpt, () =>
                {
                    _selectedLaws[s.Title] = capturedOpt;
                    ActiveAgenda = $"{s.Title} → {capturedOpt}";
                    onChanged();
                }, 11, active: isSel);
                btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                optRow.AddChild(btn);
            }
            cb.AddChild(optRow);

            if (i % 2 == 0) left.AddChild(card);
            else right.AddChild(card);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        host.AddChild(cols);
    }
}
