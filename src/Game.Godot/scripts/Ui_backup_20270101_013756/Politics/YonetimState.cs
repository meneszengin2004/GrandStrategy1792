using System;
using System.Collections.Generic;

namespace GrandStrategy.GodotClient.Politics;

public sealed record CouncilorData(
    string Role,
    string Name,
    string Slug,
    int Competence,
    string Attitude,
    string Effect,
    bool IsGrandVizier = false);

public sealed class FactionData
{
    public string Id = "";
    public string Name = "";
    public string LeaderSlug = "";
    public int Influence;
    public int Approval;
    public string Status => Approval >= 65 ? "Sadık" : (Approval >= 42 ? "Mutedil" : "Hoşnutsuz");
    public string Effect = "";
    public string Demands = "";
    public string Privileges = "";
    public int Radicalism;
}

public sealed record LawItem(string Category, string Slot, string ActiveLaw, string Effects);

public sealed class InstitutionData
{
    public string Id = "";
    public string Name = "";
    public string Subtitle = "";
    public int Level;
    public int MaxLevel = 5;
    public int Investment;
    public int NextCost;
    public int Upkeep;
    public string Effect = "";
}

public sealed class ProvinceData
{
    public string Name = "";
    public string Governor = "";
    public int Authority;
    public int TaxYield;
    public int Order;
    public int RevoltRisk;
    public int TaxLoss;
    public int Garrison;
    public string Note = "";
}

public sealed class DecisionData
{
    public string Id = "";
    public string Title = "";
    public bool Ready;
    public bool Enacted;
    public string Requirement = "";
    public string ShortEffect = "";
    public string Description = "";
    public string Gains = "";
    public string Risks = "";
    public int AuthorityCost;
    public int TreasuryCost;
}

/// <summary>
/// 6 sekmeli YÖNETİM ekranının oyun içi canlı verisi ve etkileşim durumu (1792 Osmanlı varsayılanları).
/// </summary>
public sealed class YonetimState
{
    public int Legitimacy = 50;
    public int Stability = 64;
    public int Authority = 58;
    public int AdminUsed = 184;
    public int AdminCap = 210;
    public int Bureaucracy = 72;
    public int Corruption = 18;
    public int Treasury = 6800;

    public string SelectedFactionId = "yeniceri";
    public string SelectedProvince = "Vidin";
    public string SelectedDecisionId = "irad_i_cedid";

    public bool ActiveBillRunning = true;
    public int ActiveBillProgress = 34;

    public readonly List<CouncilorData> Councilors = new()
    {
        new("SADRAZAM", "Koca Yusuf Paşa", "koca_yusuf_pasa", 68, "Mutedil", "Vergi +%8 · Disiplin +%4", true),
        new("ŞEYHÜLİSLAM", "Mekkî Mehmed Efendi", "seyhulislam", 71, "Taraftar", "Rıza +%4"),
        new("KAPTÂN-I DERYÂ", "Giritli Hüseyin Paşa", "kaptan_i_derya", 79, "Taraftar", "Donanma +%12"),
        new("YENİÇERİ AĞASI", "Arapzâde Ahmed Ağa", "yeniceri_agasi", 52, "Muhalif", "Huzur -%6"),
        new("SADARET KETHÜDASI", "Mustafa Reşid Efendi", "sadaret_kethudasi", 81, "Pek Taraftar", "Bürokrasi +%10"),
        new("BAŞDEFTERDAR", "Mehmed Şerif Efendi", "basdefterdar", 66, "Mutedil", "Vergi +%9"),
        new("REÎSÜLKÜTTÂB", "Abdullah Birrî Efendi", "reisulkuttab", 74, "Mutedil", "Diplomasi +%15"),
        new("NİŞANCI", "Törensel Pâye", "nisanci", 45, "Bîtaraf", "Meşruiyet +%3"),
    };

    public readonly List<FactionData> Factions = new()
    {
        new() { Id="saray", Name="Saray", LeaderSlug="selim_iii_3d", Influence=20, Approval=80, Effect="+%10 Meşruiyet", Demands="Merkeziyetin Güçlenmesi", Privileges="Has Ödenek · Saray Koruması", Radicalism=4 },
        new() { Id="kalemiye", Name="Kalemiye", LeaderSlug="sadaret_kethudasi", Influence=20, Approval=68, Effect="+%12 Bürokrasi", Demands="Kâtip Kadrolarının Islahı", Privileges="Tercüme İmtiyazı · Kalem Vergisi", Radicalism=8 },
        new() { Id="ulema", Name="Ulema", LeaderSlug="seyhulislam", Influence=15, Approval=54, Effect="+%5 İstikrar", Demands="Şer'î Çerçevenin Korunması", Privileges="Vakıf Muafiyeti · Kadılık Tekeli", Radicalism=18 },
        new() { Id="ayanlar", Name="Âyânlar", LeaderSlug="koca_yusuf_pasa", Influence=20, Approval=48, Effect="-%8 Vergi Verimi", Demands="Yerel İltizam Güvencesi", Privileges="Mâlikâne · Yerel Muhafız", Radicalism=28 },
        new() { Id="yeniceri", Name="Yeniçeri Ocağı", LeaderSlug="yeniceri_agasi", Influence=18, Approval=36, Effect="+%15 İsyan Riski", Demands="Ulûfe Artışı · Nizâm-ı Cedid'in İptali", Privileges="Ocak Serbestisi · Gümrük Muafiyeti", Radicalism=42 },
        new() { Id="esnaf", Name="Şehir Esnafı", LeaderSlug="basdefterdar", Influence=7, Approval=44, Effect="+%6 Ticaret", Demands="Narh İstikrarı · Dış Rekabet Kısıtı", Privileges="Lonca Gedikleri", Radicalism=14 },
    };

    public readonly List<LawItem> Laws = new()
    {
        new("İDARE & HUKUK", "Yönetim Biçimi", "Mutlak Monarşi", "+%10 Otorite · +%5 İstikrar"),
        new("İDARE & HUKUK", "Hukuk Düzeni", "Şer'î-Örfî", "+%12 İstikrar · -%8 Reform Hızı"),
        new("İDARE & HUKUK", "Bürokrasi", "Kapıkulu-Kalemiye", "+%15 İdari Kapasite"),
        new("İDARE & HUKUK", "Sansür & Matbaa", "Kısıtlı", "+%8 Otorite · -%12 Yenilik"),

        new("MALİYE & TOPRAK", "Toprak Rejimi", "Tımar / Mültezim", "+%15 Taşra Geliri · -%10 Kontrol"),
        new("MALİYE & TOPRAK", "Vergi Sistemi", "İltizam (%61 Verim)", "+%20 Gelir · +%12 Yolsuzluk"),
        new("MALİYE & TOPRAK", "Ticaret & Gümrük", "Kapitülasyonlu", "+%12 Ticaret · -%8 Yerli Üretim"),
        new("MALİYE & TOPRAK", "Para & Darphane", "Tağşişli Akçe", "+%15 Nakit · +%10 Enflasyon"),

        new("ORDU & TOPLUM", "Ordu Düzeni", "Ocak Sistemi", "+%10 Sayı · -%8 Disiplin"),
        new("ORDU & TOPLUM", "Asker Alma", "Devşirme / Gönüllü", "+%12 İnsan Gücü · -%5 İstikrar"),
        new("ORDU & TOPLUM", "Azınlık Hukuku", "Millet Sistemi", "+%15 Huzur · -%5 Merkezileşme"),
        new("ORDU & TOPLUM", "Eğitim & Medrese", "Geleneksel Medrese", "+%15 Ulema · -%8 Yenilik"),
    };

    public readonly List<InstitutionData> Institutions = new()
    {
        new() { Id="bab_i_ali", Name="BÂB-I ÂLÎ", Subtitle="Merkez İdare", Level=3, Investment=640, NextCost=1000, Upkeep=3800, Effect="+%12 İdari Kapasite" },
        new() { Id="hazine", Name="HAZİNE-İ ÂMİRE", Subtitle="Maliye", Level=2, Investment=280, NextCost=800, Upkeep=2400, Effect="+%9 Vergi Toplama" },
        new() { Id="adalet", Name="KAZASKERLİK & KADI", Subtitle="Adalet", Level=3, Investment=810, NextCost=1000, Upkeep=3100, Effect="+%8 İstikrar, -%4 Yolsuzluk" },
        new() { Id="tersane", Name="TERSÂNE-İ ÂMİRE", Subtitle="Donanma", Level=2, Investment=450, NextCost=800, Upkeep=2600, Effect="+%15 Gemi İnşası" },
        new() { Id="tophane", Name="TOPHÂNE & MÜHENDİSHÂNE", Subtitle="Topçu & Eğitim", Level=1, Investment=120, NextCost=500, Upkeep=1300, Effect="+%10 Topçu Teknolojisi" },
        new() { Id="tercume", Name="TERCÜME & DİPLOMASİ", Subtitle="Hariciye", Level=1, Investment=340, NextCost=500, Upkeep=1000, Effect="+%12 Elçilik Etkisi" },
    };

    public readonly List<ProvinceData> Provinces = new()
    {
        new() { Name="Rumeli", Governor="Tepedelenli / Paşa", Authority=58, TaxYield=64, Order=61, RevoltRisk=32, TaxLoss=620, Garrison=12000, Note="Balkan eyaletlerinde âyân dengesi kritik; merkezi garnizon takviyesi önerilir." },
        new() { Name="Vidin", Governor="Pazvantoğlu Osman", Authority=24, TaxYield=28, Order=31, RevoltRisk=68, TaxLoss=1840, Garrison=8500, Note="Tuna sınırında fiilî özerklik; yerel vergi ve gümrük gelirleri merkeze aktarılmıyor." },
        new() { Name="Anadolu", Governor="Merkez Atamalı", Authority=81, TaxYield=74, Order=79, RevoltRisk=12, TaxLoss=180, Garrison=14500, Note="İmparatorluğun en istikrarlı vergi ve insan gücü kaynağı." },
        new() { Name="Mısır", Governor="Kölemen Beyleri", Authority=32, TaxYield=38, Order=42, RevoltRisk=61, TaxLoss=1520, Garrison=9200, Note="Murad ve İbrahim Beylerin etkisi altında; yıllık irsâliye eksik ödeniyor." },
        new() { Name="Şam", Governor="Cezzar Ahmed Paşa", Authority=49, TaxYield=52, Order=55, RevoltRisk=36, TaxLoss=490, Garrison=7800, Note="Doğu Akdeniz'de güçlü yerel vali; Hac yolu güvenliği için kilit." },
        new() { Name="Bosna", Governor="Yerli Kapudanlar", Authority=54, TaxYield=57, Order=60, RevoltRisk=29, TaxLoss=340, Garrison=6400, Note="Avusturya sınırında tecrübeli yerel savunma hattı." },
        new() { Name="Bağdat", Governor="Süleyman Paşa", Authority=41, TaxYield=46, Order=50, RevoltRisk=52, TaxLoss=890, Garrison=7100, Note="İran ve Körfez ticaretinin doğu kapısı; özerklik eğilimi yüksek." },
    };

    public readonly List<DecisionData> Decisions = new()
    {
        new()
        {
            Id="layihalar", Title="Islahat Lâyihaları İste", Ready=true, ShortEffect="+%15 Reform Hızı, 200 Akçe",
            Description="Devlet ricâlinden ve yabancı uzmanlardan ordu, maliye ve yönetim reformlarına dair yazılı raporlar toplanır.",
            Gains="+%15 Reform Hızı\n+10 Bürokrasi", Risks="-%4 Ulema Rızası", AuthorityCost=20, TreasuryCost=200
        },
        new()
        {
            Id="irad_i_cedid", Title="İrâd-ı Cedîd Hazinesi Kur", Ready=true, ShortEffect="+%14 Gelir, Yeniçeri -12 Rıza",
            Description="Devlet hazinesinin darlığını aşmak, Nizâm-ı Cedid askerlerinin masraflarını karşılamak ve taşradaki düzensiz gelirleri merkezi denetime almak üzere ihdas olunacak yeni hazinedir.",
            Gains="+%14 Vergi Geliri\n+10 İdari Kapasite", Risks="Yeniçeri Rızası -12\nÂyân Rızası -6", AuthorityCost=45, TreasuryCost=1200
        },
        new()
        {
            Id="elcilikler", Title="Avrupa'da Daimî Elçilikler", Ready=true, ShortEffect="+%18 Diplomasi, Londra/Viyana/Paris",
            Description="Osmanlı tarihinde ilk kez büyük Avrupa başkentlerinde sürekli diplomatik temsilcilikler açılır.",
            Gains="+%18 Diplomasi Gücü\n+%6 Teknoloji Yayılımı", Risks="-1.000 Akçe Maliyet", AuthorityCost=30, TreasuryCost=1000
        },
        new()
        {
            Id="timar_yoklama", Title="Tımar Yoklaması Başlat", Ready=false, Requirement="Gereken: Bürokrasi %78",
            ShortEffect="+%12 Süvari Disiplini, -%6 Yolsuzluk",
            Description="Atıl tımar ve dirlikler tespit edilerek hazineye veya liyakatli subaylara devredilir.",
            Gains="+%12 Süvari Disiplini\n-%6 Yolsuzluk", Risks="Âyân Rızası -10", AuthorityCost=50, TreasuryCost=800
        },
        new()
        {
            Id="nizam_ilan", Title="Nizâm-ı Cedid'i İlan Et", Ready=false, Requirement="Gereken: Lâyihalar Tamam",
            ShortEffect="+%25 Ordu Disiplini, Yüksek Yeniçeri Tepkisi",
            Description="Avrupa usulü talimli yeni bir ordu birlikleri nizamı resmen yürürlüğe konur.",
            Gains="+%25 Ordu Disiplini\n+%10 Otorite", Risks="Yeniçeri İsyan Riski +%25", AuthorityCost=75, TreasuryCost=2500
        },
    };

    public readonly List<string> DecisionLog = new()
    {
        "Ziştovi Antlaşması Onayı · 1791",
        "Tersâne Islahat Emri · 1790"
    };

    public string LastToast = "";
}
