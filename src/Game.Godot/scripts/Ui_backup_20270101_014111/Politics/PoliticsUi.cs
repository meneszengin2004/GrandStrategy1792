using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// GrandStrategy1792 — Ortak FermanTheme üzerine kurulu Yönetim arayüz bileşenleri.
/// Parşömen, İznik çini mavisi, mühür kırmızısı ve eskitilmiş pirinç dilini tüm sekmelerde kullanır.
/// </summary>
public static class PoliticsUi
{
    private const string FlagRoot = "res://assets/flags/";
    private const string PortraitRoot = "res://assets/portraits/";
    private const string AssetRoot = "res://assets/ui/politics/";
    private static readonly Dictionary<string, Texture2D?> TexCache = new();

    // --- Ferman & Kartografi Paleti (FermanTheme ile birebir senkron) ---
    public static readonly Color ObsidianCanvas = FermanTheme.ParchmentBase;
    public static readonly Color EspressoPanel = FermanTheme.ParchmentCard;
    public static readonly Color EspressoCard = FermanTheme.ParchmentBase;
    public static readonly Color EspressoWell = FermanTheme.ParchmentWell;
    public static readonly Color OxbloodHeader = FermanTheme.IznikNavy;
    public static readonly Color OxbloodDark = FermanTheme.SealDark;
    public static readonly Color Bronze = FermanTheme.Brass;
    public static readonly Color BronzeSoft = FermanTheme.BrassSoft;
    public static readonly Color BronzeFaint = FermanTheme.BrassFaint;
    public static readonly Color GoldBright = FermanTheme.BronzeDark;
    public static readonly Color GoldOnDark = FermanTheme.GoldLight;
    public static readonly Color Ivory = FermanTheme.InkDeep;
    public static readonly Color InkOnDark = FermanTheme.InkOnDark;
    public static readonly Color ParchmentMuted = FermanTheme.InkMuted;
    public static readonly Color ParchmentDim = FermanTheme.InkDim;

    // --- Semantik Renkler ---
    public static readonly Color GreenGood = FermanTheme.GoodFill;
    public static readonly Color GreenText = FermanTheme.GoodText;
    public static readonly Color AmberMid = FermanTheme.WarnFill;
    public static readonly Color AmberText = FermanTheme.WarnText;
    public static readonly Color CrimsonBad = FermanTheme.BadFill;
    public static readonly Color CrimsonText = FermanTheme.BadText;
    public static readonly Color TealTag = FermanTheme.IznikTurquoise;
    public static readonly Color TealText = FermanTheme.InfoText;

    // --- Geriye dönük uyumluluk ---
    public static readonly Color Brass = FermanTheme.Brass;
    public static readonly Color BrassSoft = FermanTheme.BrassSoft;
    public static readonly Color Ink = FermanTheme.InkDeep;
    public static readonly Color Gold = FermanTheme.BronzeDark;
    public static readonly Color Muted = FermanTheme.InkMuted;
    public static readonly Color Green = FermanTheme.GoodText;
    public static readonly Color Amber = FermanTheme.WarnText;
    public static readonly Color Bad = FermanTheme.BadText;

    public static Font DisplayFont => FermanTheme.DisplayFont;
    public static Font DisplayRegular => FermanTheme.DisplayRegular;
    public static Font BodyFont => FermanTheme.BodyFont;
    public static Font BodyBold => FermanTheme.BodyBold;
    public static Font BodyItalic => FermanTheme.BodyItalic;

    public static Texture2D? LoadFlag(string filename) => LoadPath(FlagRoot + filename);
    public static Texture2D? LoadPortrait(string slug) =>
        LoadPath($"{PortraitRoot}{slug}.png") ?? LoadPath(AssetRoot + "portrait_placeholder.png");
    public static Texture2D? LoadTex(string filename) => LoadPath(AssetRoot + filename);
    public static Texture2D? FactionIcon(string factionId) => FermanTheme.FactionIcon(factionId);

    private static Texture2D? LoadPath(string path)
    {
        if (TexCache.TryGetValue(path, out var cached))
            return cached;
        Texture2D? tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        TexCache[path] = tex;
        return tex;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 10f, int radius = 2, int shadow = 0) =>
        FermanTheme.Box(bg, border, borderW, margin, radius, shadow);

    public static Label DisplayLabel(string text, int size, Color color, bool shadow = false) =>
        FermanTheme.DisplayLabel(text, size, color, shadow);

    public static Label BodyLabel(string text, int size, Color color, bool bold = false, bool wrap = false, bool italic = false) =>
        FermanTheme.BodyLabel(text, size, color, bold, wrap, italic);

    public static Label Text(string text, int size, Color color, bool wrap = false, bool shadow = false) =>
        FermanTheme.BodyLabel(text, size, color, bold: false, wrap: wrap);

    /// <summary>Parşömen gövdeli, İznik çini mavisi başlıklı ve header_flourish süslü bölüm kartı.</summary>
    public static PanelContainer SectionCard(string title, out VBoxContainer body, string? rightBadge = null)
    {
        var outer = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var oBox = new StyleBoxFlat
        {
            BgColor = new Color(0.953f, 0.922f, 0.851f, 0.90f),
            BorderColor = FermanTheme.Brass,
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 8f,
            ShadowColor = new Color(0.11f, 0.08f, 0.04f, 0.22f),
            ShadowSize = 4,
            ShadowOffset = new Vector2(0f, 2f)
        };
        oBox.SetBorderWidthAll(1);
        oBox.SetCornerRadiusAll(2);
        outer.AddThemeStyleboxOverride("panel", oBox);

        var wrap = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        wrap.AddThemeConstantOverride("separation", 0);

        var hdr = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hBox = new StyleBoxFlat
        {
            BgColor = FermanTheme.IznikNavy,
            BorderColor = FermanTheme.GoldBright,
            BorderWidthBottom = 2,
            ContentMarginLeft = 12f,
            ContentMarginRight = 12f,
            ContentMarginTop = 6f,
            ContentMarginBottom = 6f
        };
        hdr.AddThemeStyleboxOverride("panel", hBox);

        var hRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var titleLbl = FermanTheme.DisplayLabel(title, 13, FermanTheme.GoldLight, shadow: true);
        titleLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (string.IsNullOrEmpty(rightBadge))
            titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        hRow.AddChild(titleLbl);
        if (!string.IsNullOrEmpty(rightBadge))
            hRow.AddChild(FermanTheme.BodyLabel(rightBadge, 12, FermanTheme.InkOnDark, bold: true));
        hdr.AddChild(hRow);
        wrap.AddChild(hdr);

        wrap.AddChild(FermanTheme.Flourish(10f));

        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 10);
        pad.AddThemeConstantOverride("margin_right", 10);
        pad.AddThemeConstantOverride("margin_top", 4);
        pad.AddThemeConstantOverride("margin_bottom", 4);

        body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 6);
        pad.AddChild(body);
        wrap.AddChild(pad);

        outer.AddChild(wrap);
        return outer;
    }

    public static PanelContainer Badge(string text, Color accent)
    {
        var p = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        var b = new StyleBoxFlat
        {
            BgColor = new Color(accent.R, accent.G, accent.B, 0.14f),
            BorderColor = new Color(accent.R, accent.G, accent.B, 0.68f),
            ContentMarginLeft = 7f,
            ContentMarginRight = 7f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        b.SetBorderWidthAll(1);
        b.SetCornerRadiusAll(2);
        p.AddThemeStyleboxOverride("panel", b);
        p.AddChild(FermanTheme.BodyLabel(text, 12, accent, bold: true));
        return p;
    }

    public static Button ActionBtn(string text, Action onPressed, bool primary = false, bool danger = false, int size = 13) =>
        FermanTheme.StyledButton(text, onPressed, primary, danger, size);

    public static ProgressBar ThinBar(int value, Color fill, float height = 7f) =>
        FermanTheme.ThinBar(value, fill, height);

    public static Control Divider() => FermanTheme.Divider(10f);

    public static int Pct(Fixed64 value) =>
        (int)System.Math.Clamp(System.Math.Round(value.Raw * 100.0 / Fixed64.OneRaw), 0, 100);

    public static string RegimeNameTr(RegimeType r) => r switch
    {
        RegimeType.AbsoluteMonarchy => "Mutlak Monarşi",
        RegimeType.ConstitutionalMonarchy => "Meşruti Monarşi",
        RegimeType.Shogunate => "Şogunluk",
        RegimeType.ParliamentaryRepublic => "Parlamenter Cumhuriyet",
        RegimeType.PresidentialRepublic => "Başkanlık Cumhuriyeti",
        RegimeType.CouncilRepublic => "Konsey Cumhuriyeti",
        _ => r.ToString()
    };

    public static Color RatingColor(int val) => FermanTheme.RatingColor(val);
    public static Color RatingTextColor(int val) => FermanTheme.RatingTextColor(val);
}
