using System;
using System.Collections.Generic;
using Godot;

namespace GrandStrategy.GodotClient.Governance;

/// <summary>
/// Obsidyen-espresso, bordo deri ve eskitilmiş bronz tasarım belirteçleri.
/// </summary>
public static class GovernanceTheme
{
    public static readonly Color ObsidianBg    = new("120f0d");
    public static readonly Color EspressoPanel = new("1f1815");
    public static readonly Color EspressoAlt   = new("28201b");
    public static readonly Color Burgundy      = new("46181c");
    public static readonly Color BurgundyDeep  = new("341115");
    public static readonly Color Bronze        = new("b5904b");
    public static readonly Color BronzeDim     = new("6f5830");
    public static readonly Color GoldText      = new("e6c687");
    public static readonly Color ParchmentText = new("ece2cf");
    public static readonly Color MutedText     = new("b7a68c");
    public static readonly Color GoodGreen     = new("4f9c6e");
    public static readonly Color WarnAmber     = new("d49c3a");
    public static readonly Color DangerRed     = new("c44f4f");

    private static readonly Dictionary<string, Texture2D?> IconCache = new();
    private static Font? _displayFont;
    private static Font? _bodyFont;

    public static Font? DisplayFont => _displayFont ??= TryLoadFont("res://assets/fonts/Cinzel-Bold.ttf");
    public static Font? BodyFont => _bodyFont ??= TryLoadFont("res://assets/fonts/CormorantGaramond-Regular.ttf");

    private static Font? TryLoadFont(string path)
    {
        if (ResourceLoader.Exists(path))
            return ResourceLoader.Load<Font>(path);
        return null;
    }

    public static Texture2D? LoadIcon(string iconName)
    {
        if (IconCache.TryGetValue(iconName, out var cached))
            return cached;

        var path = $"res://assets/ui/icons_v3/{iconName}.svg";
        Texture2D? tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        IconCache[iconName] = tex;
        return tex;
    }

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth = 1, int pad = 10, int radius = 4)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = pad,
            ContentMarginTop = pad,
            ContentMarginRight = pad,
            ContentMarginBottom = pad
        };
    }

    public static Label MakeTitle(string text, int size = 18, Color? color = null)
    {
        var l = new Label { Text = text };
        if (DisplayFont != null) l.AddThemeFontOverride("font", DisplayFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? GoldText);
        return l;
    }

    public static Label MakeBody(string text, int size = 14, Color? color = null, bool wrap = true)
    {
        var l = new Label { Text = text };
        if (BodyFont != null) l.AddThemeFontOverride("font", BodyFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? ParchmentText);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    public static Button MakeButton(string text, Action onClick, bool accent = false, string? iconName = null, int fontSize = 13)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        if (iconName != null && LoadIcon(iconName) is Texture2D ico)
        {
            btn.Icon = ico;
            btn.ExpandIcon = false;
        }
        if (DisplayFont != null) btn.AddThemeFontOverride("font", DisplayFont);
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        btn.AddThemeColorOverride("font_color", accent ? GoldText : ParchmentText);
        btn.AddThemeStyleboxOverride("normal", MakeBox(accent ? Burgundy : EspressoAlt, accent ? Bronze : BronzeDim, 1, 8, 3));
        btn.AddThemeStyleboxOverride("hover", MakeBox(accent ? Burgundy.Lightened(0.12f) : EspressoAlt.Lightened(0.1f), Bronze, 1, 8, 3));
        btn.AddThemeStyleboxOverride("pressed", MakeBox(BurgundyDeep, GoldText, 1, 8, 3));
        btn.Pressed += onClick;
        return btn;
    }

    public static ProgressBar MakeBar(double value, Color fillColor, int height = 10)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = System.Math.Clamp(value, 0, 100),
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, height)
        };
        bar.AddThemeStyleboxOverride("background", MakeBox(ObsidianBg, BronzeDim, 1, 0, 2));
        bar.AddThemeStyleboxOverride("fill", MakeBox(fillColor, fillColor, 0, 0, 2));
        return bar;
    }
}
