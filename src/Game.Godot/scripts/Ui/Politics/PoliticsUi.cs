using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// GrandStrategy1792 — Özgün Koyu Obsidyen, Bordo Deri & Eskitilmiş Bronz tasarım sistemi.
/// Cinzel ve Cormorant Garamond TTF yazı tiplerini yükler; bulunamazsa sistem serifine düşer.
/// </summary>
public static class PoliticsUi
{
    private const string FontRoot = "res://assets/fonts/";
    private const string FlagRoot = "res://assets/flags/";
    private const string PortraitRoot = "res://assets/portraits/";
    private const string AssetRoot = "res://assets/ui/politics/";
    private static readonly Dictionary<string, Texture2D?> TexCache = new();
    private static readonly Dictionary<string, Font?> FontCache = new();

    // --- Koyu Obsidyen / Bordo Deri / Eskitilmiş Bronz Paleti ---
    public static readonly Color ObsidianCanvas = new("120f0d");
    public static readonly Color EspressoPanel = new("1a1512");
    public static readonly Color EspressoCard = new("211b17");
    public static readonly Color EspressoWell = new("14100d");
    public static readonly Color OxbloodHeader = new("46181c");
    public static readonly Color OxbloodDark = new("321114");
    public static readonly Color Bronze = new("b5904b");
    public static readonly Color BronzeSoft = new(0.71f, 0.56f, 0.29f, 0.48f);
    public static readonly Color BronzeFaint = new(0.71f, 0.56f, 0.29f, 0.22f);
    public static readonly Color GoldBright = new("e2c179");
    public static readonly Color Ivory = new("f2e8d5");
    public static readonly Color ParchmentMuted = new("b5a68e");
    public static readonly Color ParchmentDim = new("877964");

    // --- Semantik Renkler ---
    public static readonly Color GreenGood = new("5fa365");
    public static readonly Color GreenText = new("88cc8d");
    public static readonly Color AmberMid = new("c7923c");
    public static readonly Color AmberText = new("e5b864");
    public static readonly Color CrimsonBad = new("a83e3b");
    public static readonly Color CrimsonText = new("de7a72");
    public static readonly Color TealTag = new("3f7b8a");
    public static readonly Color TealText = new("7ec4d4");

    // --- Eski modüllerle geriye dönük uyumluluk ---
    public static readonly Color Brass = Bronze;
    public static readonly Color BrassSoft = BronzeSoft;
    public static readonly Color Ink = Ivory;
    public static readonly Color Gold = GoldBright;
    public static readonly Color Muted = ParchmentMuted;
    public static readonly Color Green = GreenText;
    public static readonly Color Amber = AmberText;
    public static readonly Color Bad = CrimsonText;

    public static Font DisplayFont => LoadFont("Cinzel-Bold.ttf", 700);
    public static Font DisplayRegular => LoadFont("Cinzel-Regular.ttf", 400);
    public static Font BodyFont => LoadFont("CormorantGaramond-Regular.ttf", 400);
    public static Font BodyBold => LoadFont("CormorantGaramond-Bold.ttf", 700);
    public static Font BodyItalic => LoadFont("CormorantGaramond-Italic.ttf", 400);

    private static Font LoadFont(string filename, int fallbackWeight)
    {
        if (FontCache.TryGetValue(filename, out var cached) && cached != null)
            return cached;

        string path = FontRoot + filename;
        Font font;
        if (ResourceLoader.Exists(path))
        {
            font = ResourceLoader.Load<Font>(path);
        }
        else
        {
            font = new SystemFont
            {
                FontNames = new[] { "Cinzel", "Cormorant Garamond", "Georgia", "Palatino Linotype", "Times New Roman" },
                FontWeight = fallbackWeight,
                Antialiasing = TextServer.FontAntialiasing.Gray
            };
        }
        FontCache[filename] = font;
        return font;
    }

    public static Texture2D? LoadFlag(string filename) => LoadPath(FlagRoot + filename);
    public static Texture2D? LoadPortrait(string slug) =>
        LoadPath($"{PortraitRoot}{slug}.png") ?? LoadPath(AssetRoot + "portrait_placeholder.png");
    public static Texture2D? LoadTex(string filename) => LoadPath(AssetRoot + filename);

    private static Texture2D? LoadPath(string path)
    {
        if (TexCache.TryGetValue(path, out var cached))
            return cached;
        Texture2D? tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        TexCache[path] = tex;
        return tex;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 10f, int radius = 2, int shadow = 0)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(borderW);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        if (shadow > 0)
        {
            box.ShadowColor = new Color(0f, 0f, 0f, 0.42f);
            box.ShadowSize = shadow;
            box.ShadowOffset = new Vector2(0f, 2f);
        }
        return box;
    }

    public static Label DisplayLabel(string text, int size, Color color, bool shadow = true)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", DisplayFont);
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (shadow)
        {
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
            lbl.AddThemeConstantOverride("shadow_offset_x", 0);
            lbl.AddThemeConstantOverride("shadow_offset_y", 1);
        }
        return lbl;
    }

    public static Label BodyLabel(string text, int size, Color color, bool bold = false, bool wrap = false, bool italic = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", bold ? BodyBold : (italic ? BodyItalic : BodyFont));
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (wrap)
        {
            lbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return lbl;
    }

    public static Label Text(string text, int size, Color color, bool wrap = false, bool shadow = false) =>
        BodyLabel(text, size, color, bold: false, wrap: wrap);

    public static PanelContainer SectionCard(string title, out VBoxContainer body, string? rightBadge = null)
    {
        var outer = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var oBox = new StyleBoxFlat
        {
            BgColor = EspressoPanel,
            BorderColor = BronzeSoft,
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 8f,
            ShadowColor = new Color(0f, 0f, 0f, 0.35f),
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
            BgColor = OxbloodHeader,
            BorderColor = Bronze,
            BorderWidthBottom = 1,
            ContentMarginLeft = 12f,
            ContentMarginRight = 12f,
            ContentMarginTop = 6f,
            ContentMarginBottom = 6f
        };
        hdr.AddThemeStyleboxOverride("panel", hBox);

        var hRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var titleLbl = DisplayLabel(title, 13, GoldBright);
        titleLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (string.IsNullOrEmpty(rightBadge))
            titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        hRow.AddChild(titleLbl);
        if (!string.IsNullOrEmpty(rightBadge))
            hRow.AddChild(BodyLabel(rightBadge, 12, Ivory, bold: true));
        hdr.AddChild(hRow);
        wrap.AddChild(hdr);

        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 10);
        pad.AddThemeConstantOverride("margin_right", 10);
        pad.AddThemeConstantOverride("margin_top", 8);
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
            BgColor = new Color(accent.R * 0.22f, accent.G * 0.22f, accent.B * 0.22f, 0.94f),
            BorderColor = new Color(accent.R, accent.G, accent.B, 0.78f),
            ContentMarginLeft = 7f,
            ContentMarginRight = 7f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        b.SetBorderWidthAll(1);
        b.SetCornerRadiusAll(2);
        p.AddThemeStyleboxOverride("panel", b);
        p.AddChild(BodyLabel(text, 12, accent, bold: true));
        return p;
    }

    public static Button ActionBtn(string text, Action onPressed, bool primary = false, bool danger = false, int size = 13)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        btn.AddThemeFontOverride("font", primary ? DisplayFont : BodyBold);
        btn.AddThemeFontSizeOverride("font_size", size);

        Color bg = primary ? new Color("5a411a") : (danger ? OxbloodDark : EspressoCard);
        Color bgHover = primary ? new Color("745421") : (danger ? new Color("5e1d22") : new Color("2d241d"));
        Color edge = primary ? GoldBright : (danger ? CrimsonBad : BronzeSoft);

        var norm = Box(bg, edge, borderW: 1, margin: 6f, radius: 2);
        norm.ContentMarginLeft = 10f;
        norm.ContentMarginRight = 10f;
        var hov = Box(bgHover, GoldBright, borderW: 1, margin: 6f, radius: 2);
        hov.ContentMarginLeft = 10f;
        hov.ContentMarginRight = 10f;

        btn.AddThemeStyleboxOverride("normal", norm);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", hov);
        btn.AddThemeColorOverride("font_color", primary ? Ivory : (danger ? CrimsonText : Ivory));
        btn.AddThemeColorOverride("font_hover_color", GoldBright);
        btn.Pressed += onPressed;
        return btn;
    }

    public static ProgressBar ThinBar(int value, Color fill, float height = 7f)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = clamped,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        bar.AddThemeStyleboxOverride("background", Box(EspressoWell, BronzeFaint, 1, 0f, 1));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0f, 1));
        return bar;
    }

    public static Control Divider() => new ColorRect
    {
        Color = BronzeFaint,
        CustomMinimumSize = new Vector2(0f, 1f),
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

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

    public static Color RatingColor(int val) => val >= 65 ? GreenGood : (val >= 45 ? AmberMid : CrimsonBad);
    public static Color RatingTextColor(int val) => val >= 65 ? GreenText : (val >= 45 ? AmberText : CrimsonText);
}
