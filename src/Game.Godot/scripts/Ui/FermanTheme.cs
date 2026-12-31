using System;
using System.Collections.Generic;
using Godot;

namespace GrandStrategy.GodotClient;

/// <summary>
/// GrandStrategy1792 — Ortak 1792 Ferman &amp; Kartografi tasarım sistemi.
/// Tüm HUD ve Yönetim ekranları tek bir parşömen, İznik çini mavisi, mühür kırmızısı
/// ve eskitilmiş pirinç dilinde birleştirilir.
/// </summary>
public static class FermanTheme
{
    private const string FontRoot = "res://assets/fonts/";
    private const string FermanRoot = "res://assets/ui/ferman/";
    private const string PoliticsRoot = "res://assets/ui/politics/";

    private static readonly Dictionary<string, Texture2D?> TexCache = new();
    private static readonly Dictionary<string, Font?> FontCache = new();
    private static Theme? _cachedTheme;

    // --- 1792 Ferman & Kartografi Paleti ---
    public static readonly Color ParchmentBase = new("f3ebd9");
    public static readonly Color ParchmentCard = new("ebe0c7");
    public static readonly Color ParchmentWell = new("dfd1b4");
    public static readonly Color ParchmentHover = new("e5d5b3");

    public static readonly Color IznikNavy = new("143a52");
    public static readonly Color IznikCobalt = new("1b5679");
    public static readonly Color IznikTurquoise = new("2b8e9b");
    public static readonly Color IznikSoft = new(0.11f, 0.34f, 0.47f, 0.28f);

    public static readonly Color Brass = new("a88136");
    public static readonly Color GoldBright = new("c79e4c");
    public static readonly Color GoldLight = new("e8c87a");
    public static readonly Color BronzeDark = new("6b5120");
    public static readonly Color BrassSoft = new(0.66f, 0.51f, 0.21f, 0.55f);
    public static readonly Color BrassFaint = new(0.66f, 0.51f, 0.21f, 0.28f);

    public static readonly Color SealCrimson = new("7e2226");
    public static readonly Color SealDark = new("5c171a");
    public static readonly Color SealBright = new("9c2d32");

    // --- Mürekkep (parşömen üzerinde yüksek kontrast) ---
    public static readonly Color InkDeep = new("21170f");
    public static readonly Color InkBody = new("34261a");
    public static readonly Color InkMuted = new("665542");
    public static readonly Color InkDim = new("87755f");
    public static readonly Color InkOnDark = new("f5ecd8");

    // --- Semantik Renkler (açık parşömen zeminde okunabilir) ---
    public static readonly Color GoodFill = new("3b7a49");
    public static readonly Color GoodText = new("265c32");
    public static readonly Color WarnFill = new("b87b1e");
    public static readonly Color WarnText = new("85530c");
    public static readonly Color BadFill = new("992e2e");
    public static readonly Color BadText = new("7d1e1e");
    public static readonly Color InfoText = new("1b5679");

    // --- Yazı Tipleri ---
    public static Font DisplayFont => LoadFont("Cinzel-Bold.ttf", 700);
    public static Font DisplayRegular => LoadFont("Cinzel-Regular.ttf", 400);
    public static Font BodyFont => LoadFont("CormorantGaramond-Regular.ttf", 400);
    public static Font BodyBold => LoadFont("CormorantGaramond-Bold.ttf", 700);
    public static Font BodyItalic => LoadFont("CormorantGaramond-Italic.ttf", 400);

    // --- Hazır Ferman & Zümre Görselleri ---
    public static Texture2D? ParchmentTile => LoadPath(FermanRoot + "parchment_tile.png");
    public static Texture2D? ArchFrameIznik => LoadPath(FermanRoot + "arch_frame_iznik.png");
    public static Texture2D? CompassWatermark => LoadPath(FermanRoot + "compass_watermark.png");
    public static Texture2D? HeaderFlourish => LoadPath(FermanRoot + "header_flourish.png");
    public static Texture2D? DividerBrassTex => LoadPath(PoliticsRoot + "divider_brass.png");

    public static Texture2D? FactionIcon(string factionId) => factionId switch
    {
        "saray" => LoadPath(PoliticsRoot + "ig_palace.png"),
        "kalemiye" => LoadPath(PoliticsRoot + "ig_bureau.png"),
        "ulema" => LoadPath(PoliticsRoot + "ig_ulema.png"),
        "ayanlar" => LoadPath(PoliticsRoot + "ig_ayan.png"),
        "yeniceri" => LoadPath(PoliticsRoot + "ig_army.png"),
        "esnaf" => LoadPath(PoliticsRoot + "ig_trade.png"),
        _ => null
    };

    public static Texture2D? TabIcon(string tabSlug) => LoadPath($"{PoliticsRoot}{tabSlug}.png");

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

    public static Texture2D? LoadPath(string path)
    {
        if (TexCache.TryGetValue(path, out var cached))
            return cached;
        Texture2D? tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        TexCache[path] = tex;
        return tex;
    }

    /// <summary>Tüm HUD ve Yönetim panelleri için ortak Godot Theme nesnesi.</summary>
    public static Theme GetSharedTheme()
    {
        if (_cachedTheme != null) return _cachedTheme;

        var theme = new Theme
        {
            DefaultFont = BodyFont,
            DefaultFontSize = 14
        };

        theme.SetColor("font_color", "Label", InkBody);
        theme.SetFont("font", "Label", BodyFont);
        theme.SetFontSize("font_size", "Label", 14);

        theme.SetColor("font_color", "Button", InkDeep);
        theme.SetColor("font_hover_color", "Button", IznikNavy);
        theme.SetColor("font_pressed_color", "Button", InkOnDark);
        theme.SetColor("font_disabled_color", "Button", InkDim);
        theme.SetFont("font", "Button", BodyBold);
        theme.SetStylebox("normal", "Button", Box(ParchmentCard, BrassSoft, 1, 6f, 2));
        theme.SetStylebox("hover", "Button", Box(ParchmentHover, IznikCobalt, 1, 6f, 2));
        theme.SetStylebox("pressed", "Button", Box(IznikNavy, GoldBright, 1, 6f, 2));
        theme.SetStylebox("disabled", "Button", Box(ParchmentWell, BrassFaint, 1, 6f, 2));

        theme.SetStylebox("panel", "PanelContainer", ParchmentBox(Brass, 1, 10f, shadow: 4));

        var tipBox = Box(ParchmentBase, IznikCobalt, 1, 6f, 2, shadow: 4);
        theme.SetStylebox("panel", "TooltipPanel", tipBox);
        theme.SetColor("font_color", "TooltipLabel", InkDeep);
        theme.SetFont("font", "TooltipLabel", BodyFont);
        theme.SetFontSize("font_size", "TooltipLabel", 13);

        _cachedTheme = theme;
        return theme;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 10f, int radius = 2, int shadow = 0)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(borderW);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        if (shadow > 0)
        {
            box.ShadowColor = new Color(0.11f, 0.08f, 0.04f, 0.34f);
            box.ShadowSize = shadow;
            box.ShadowOffset = new Vector2(0f, 2f);
        }
        return box;
    }

    public static StyleBoxFlat ParchmentBox(Color? border = null, int borderW = 2, float margin = 10f, int shadow = 5) =>
        Box(ParchmentBase, border ?? Brass, borderW, margin, radius: 2, shadow: shadow);

    /// <summary>Parşömen döşemesi ve isteğe bağlı pusula filigranı arka plan katmanı.</summary>
    public static Control BuildParchmentBackdrop(bool withCompass = true, float compassAlpha = 0.14f, float compassScale = 0.85f)
    {
        var host = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ClipContents = true
        };
        host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var tile = ParchmentTile;
        if (tile != null)
        {
            var tex = new TextureRect
            {
                Texture = tile,
                StretchMode = TextureRect.StretchModeEnum.Tile,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            tex.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            host.AddChild(tex);
        }
        else
        {
            var bg = new ColorRect { Color = ParchmentBase, MouseFilter = Control.MouseFilterEnum.Ignore };
            bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            host.AddChild(bg);
        }

        if (withCompass && CompassWatermark != null)
        {
            var compass = new TextureRect
            {
                Texture = CompassWatermark,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Modulate = new Color(1f, 1f, 1f, compassAlpha),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            float half = compassScale * 0.5f;
            compass.AnchorLeft = 0.5f - half;
            compass.AnchorRight = 0.5f + half;
            compass.AnchorTop = 0.5f - half;
            compass.AnchorBottom = 0.5f + half;
            compass.OffsetLeft = 0f;
            compass.OffsetRight = 0f;
            compass.OffsetTop = 0f;
            compass.OffsetBottom = 0f;
            host.AddChild(compass);
        }

        return host;
    }

    /// <summary>header_flourish.png süs çizgisi (yoksa ince pirinç çizgi).</summary>
    public static Control Flourish(float height = 14f)
    {
        var tex = HeaderFlourish;
        if (tex != null)
        {
            return new TextureRect
            {
                Texture = tex,
                CustomMinimumSize = new Vector2(0f, height),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
        }
        return Divider(height: 1f);
    }

    /// <summary>divider_brass.png pirinç ayırıcı (yoksa ince çizgi).</summary>
    public static Control Divider(float height = 10f)
    {
        var tex = DividerBrassTex;
        if (tex != null)
        {
            return new TextureRect
            {
                Texture = tex,
                CustomMinimumSize = new Vector2(0f, height),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
        }
        return new ColorRect
        {
            Color = BrassSoft,
            CustomMinimumSize = new Vector2(0f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public static Label DisplayLabel(string text, int size, Color color, bool shadow = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", DisplayFont);
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (shadow)
        {
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.35f));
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

    public static Button StyledButton(string text, Action onPressed, bool primary = false, bool danger = false, int size = 13)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        btn.AddThemeFontOverride("font", primary ? DisplayFont : BodyBold);
        btn.AddThemeFontSizeOverride("font_size", size);

        Color bg = primary ? IznikCobalt : (danger ? SealCrimson : ParchmentCard);
        Color bgHover = primary ? IznikNavy : (danger ? SealBright : ParchmentHover);
        Color edge = primary ? GoldBright : (danger ? SealDark : Brass);
        Color fg = (primary || danger) ? InkOnDark : InkDeep;
        Color fgHover = (primary || danger) ? GoldLight : IznikNavy;

        var norm = Box(bg, edge, 1, 6f, 2);
        norm.ContentMarginLeft = 10f;
        norm.ContentMarginRight = 10f;
        var hov = Box(bgHover, primary ? GoldLight : IznikCobalt, 1, 6f, 2);
        hov.ContentMarginLeft = 10f;
        hov.ContentMarginRight = 10f;
        var dis = Box(ParchmentWell, BrassFaint, 1, 6f, 2);
        dis.ContentMarginLeft = 10f;
        dis.ContentMarginRight = 10f;

        btn.AddThemeStyleboxOverride("normal", norm);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", hov);
        btn.AddThemeStyleboxOverride("disabled", dis);
        btn.AddThemeColorOverride("font_color", fg);
        btn.AddThemeColorOverride("font_hover_color", fgHover);
        btn.AddThemeColorOverride("font_pressed_color", GoldLight);
        btn.AddThemeColorOverride("font_disabled_color", InkDim);
        btn.Pressed += onPressed;
        return btn;
    }

    public static ProgressBar ThinBar(int value, Color fill, float height = 7f)
    {
        int clamped = Math.Clamp(value, 0, 100);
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
        bar.AddThemeStyleboxOverride("background", Box(ParchmentWell, BrassSoft, 1, 0f, 1));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0f, 1));
        return bar;
    }

    public static Color RatingColor(int val) => val >= 65 ? GoodFill : (val >= 45 ? WarnFill : BadFill);
    public static Color RatingTextColor(int val) => val >= 65 ? GoodText : (val >= 45 ? WarnText : BadText);
}
