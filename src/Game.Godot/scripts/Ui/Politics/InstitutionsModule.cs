using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Modül 4: Kurumlar (Dîvân-ı Hümâyûn — Ocak 1792) — 2 bordo başlıklı sütunda 8 makam satırı.</summary>
public static class InstitutionsModule
{
    private readonly record struct OfficeEntry(
        string Office,
        string Name1792,
        string PortraitSlug,
        string Duty,
        string Lean,
        string Successor);

    public static void Build(VBoxContainer host, CountryState c, string loreLeaders)
    {
        bool isOtt = c.Tag == "OTT";

        OfficeEntry[] roles = isOtt
            ? new[]
            {
                new OfficeEntry(
                    "Sadrazam (Vezîr-i A'zam)",
                    "Koca Yusuf Paşa",
                    "koca_yusuf_pasa",
                    "Padişahın mutlak vekili, yürütme ve Serdâr-ı Ekrem.",
                    "Temkinli / Gelenekçi",
                    "Mayıs 1792: Damat Melek Mehmed Paşa (İstanbul vekili: İznikli Ali Paşa)"),
                new OfficeEntry(
                    "Şeyhülislam",
                    "Mekkî Mehmed Efendi",
                    "mekki_mehmed_efendi",
                    "İlmiye başı, şer'i fetva ve kadı atama otoritesi.",
                    "Ilımlı Destekçi",
                    "Temmuz 1792: Dürrizâde Mehmed Arif Efendi"),
                new OfficeEntry(
                    "Reîsülküttâb",
                    "Seyyid Abdullah Birrî Efendi",
                    "abdullah_birri_efendi",
                    "Dîvân kalemleri şefi, diplomasi ve dış ilişkiler.",
                    "Kısmi / Sentezci Reformcu",
                    "Eylül 1792: Mehmed Râşid Efendi"),
                new OfficeEntry(
                    "Kaptân-ı Deryâ",
                    "Giritli Hüseyin Paşa",
                    "giritli_huseyin_pasa",
                    "Donanma komutanlığı, Tersane-i Âmire ve Ege adaları.",
                    "Ilımlı Destekçi",
                    "Mart 1792: Küçük Hüseyin Paşa"),
                new OfficeEntry(
                    "Yeniçeri Ağası",
                    "Arapzâde Ahmed Ağa",
                    "arapzade_ahmed_aga",
                    "Yeniçeri Ocağı komutanlığı ve başkent asayişi.",
                    "Muhalif / Muhafazakâr",
                    "Haziran 1792: Sekbanbaşı Mehmed Said Ağa"),
                new OfficeEntry(
                    "Başdefterdar",
                    "Mehmed Şerif Efendi",
                    "mehmed_serif_efendi",
                    "Hazine-i Âmire, gelir-gider ve mali bürokrasi (Ordu/Rikâb ikiliği).",
                    "Kısmi Destekçi",
                    "Öncesi: Hacı İbrahim / Seyyid Feyzullah Efendi"),
                new OfficeEntry(
                    "Sadaret Kethüdası",
                    "Mustafa Reşid Efendi",
                    "mustafa_resid_efendi",
                    "Sadrazam yardımcılığı, içişleri ve Bâb-ı Âli koordinasyonu.",
                    "Güçlü Reformcu",
                    "Eylül 1792: Ebûbekir Râtıb Efendi"),
                new OfficeEntry(
                    "Nişancı (Tevkîî)",
                    "Törensel pâye",
                    "nisanci",
                    "Tuğra çekimi (fiilî kanun yetkisi kalmamıştır; Ocak 1792 kaydı belirsiz).",
                    "Etkisiz / Nötr",
                    "")
            }
            : new[]
            {
                new OfficeEntry("Başvekil / Şansölye", "", "default_1", "Kabine eşgüdümü ve yürütme", "Merkeziyetçi", ""),
                new OfficeEntry("Dışişleri Bakanı", "", "default_2", "Antlaşmalar ve elçilikler", "Pragmatik", ""),
                new OfficeEntry("İçişleri Bakanı", "", "default_3", "Eyalet idaresi ve kamu düzeni", "Düzen Yanlısı", ""),
                new OfficeEntry("Adalet Bakanı", "", "default_4", "Yüksek yargı ve kanun düzeni", "Hukukçu", ""),
                new OfficeEntry("Savaş Bakanı", "", "default_5", "Askerî teşkilat ve lojistik", "Otoriter", ""),
                new OfficeEntry("Hazine Nazırı", "", "default_6", "Bütçe disiplini ve saray harcamaları", "Tedbirli", "")
            };

        int mid = (roles.Length + 1) / 2;
        var cols = PoliticsUi.Columns(12);

        var leftSec = PoliticsUi.ColumnSection(
            isOtt ? "Dîvân-ı Hümâyûn — Yüksek Makamlar" : "Devlet Kurumları I",
            out var leftBody,
            $"{mid} Makam");
        leftSec.SizeFlagsStretchRatio = 1f;
        for (int i = 0; i < mid; i++)
            leftBody.AddChild(BuildOfficeRow(roles[i]));

        var rightSec = PoliticsUi.ColumnSection(
            isOtt ? "Dîvân-ı Hümâyûn — İcra ve Kalemler" : "Devlet Kurumları II",
            out var rightBody,
            $"{roles.Length - mid} Makam");
        rightSec.SizeFlagsStretchRatio = 1f;
        for (int i = mid; i < roles.Length; i++)
            rightBody.AddChild(BuildOfficeRow(roles[i]));

        cols.AddChild(leftSec);
        cols.AddChild(rightSec);
        host.AddChild(cols);
    }

    private static PanelContainer BuildOfficeRow(OfficeEntry r)
    {
        Color accent = StanceColor(r.Lean);
        var card = PoliticsUi.RowCard(out var body, accent, PoliticsUi.BgRow, 10f, 8f);

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 12);
        row.AddChild(PoliticsUi.PortraitFrame(r.PortraitSlug, r.Name1792.Length > 0 ? r.Name1792 : r.Office, 48f, 64f));

        var info = PoliticsUi.Col(3);
        var topLine = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        topLine.AddThemeConstantOverride("separation", 8);
        var title = PoliticsUi.Text(r.Office, 13, PoliticsUi.Ink, wrap: true);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        topLine.AddChild(title);
        topLine.AddChild(PoliticsUi.Badge(r.Lean, accent));
        info.AddChild(topLine);

        if (!string.IsNullOrEmpty(r.Name1792))
            info.AddChild(PoliticsUi.Text(r.Name1792, 14, PoliticsUi.Gold, wrap: true));

        info.AddChild(PoliticsUi.Text(r.Duty, 11, PoliticsUi.Muted, wrap: true));

        if (!string.IsNullOrEmpty(r.Successor))
            info.AddChild(PoliticsUi.Text(r.Successor, 10, PoliticsUi.MutedDim, wrap: true));

        row.AddChild(info);
        body.AddChild(row);
        return card;
    }

    private static Color StanceColor(string lean) => lean switch
    {
        "Güçlü Reformcu" or "Ilımlı Destekçi" or "Kısmi / Sentezci Reformcu" or "Reformcu" or "Yenilikçi" => PoliticsUi.Green,
        "Muhalif / Muhafazakâr" => PoliticsUi.Bad,
        "Etkisiz / Nötr" => PoliticsUi.Slate,
        _ => PoliticsUi.Amber
    };
}
