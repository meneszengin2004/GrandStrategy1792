using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Victoria 3 birebir tasarım sistemi + Osmanlı 8 köşeli yıldız ikonları ve kemerli portre çerçeveleri.
/// Koyu çam yeşili dış gövde (#1d2f2c) + sıcak fildişi parşömen iç sayfa (#ece2cc).
/// </summary>
public static class PoliticsUi
{
    private const string AssetRoot = "res://assets/ui/politics/";
    private const string PortraitRoot = "res://assets/portraits/";
    private static readonly Dictionary<string, Texture2D?> TexCache = new();

    // --- Victoria 3 Dış Gövde (Dark Victorian Slate-Emerald Chrome) ---
    public static readonly Color ChromeDark = new(0.114f, 0.184f, 0.173f, 0.99f);     // #1d2f2c
    public static readonly Color ChromeMid = new(0.149f, 0.235f, 0.220f, 0.99f);      // #263c38
    public static readonly Color ChromeBorder = new(0.663f, 0.549f, 0.329f, 0.92f);   // #a98c54
    public static readonly Color ChromeText = new("f1e6cd");
    public static readonly Color ChromeMuted = new("bdc7c0");
    public static readonly Color Gold = new("e8c87a");

    // --- Victoria 3 İç Parşömen Sayfası (Warm Cream Parchment) ---
    public static readonly Color Parchment = new(0.925f, 0.886f, 0.800f, 1f);         // #ece2cc
    public static readonly Color ParchmentCard = new(0.894f, 0.843f, 0.737f, 1f);     // #e4d7bc
    public static readonly Color ParchmentCardAlt = new(0.953f, 0.925f, 0.859f, 1f);  // #f3ecdb
    public static readonly Color ParchmentDeep = new(0.835f, 0.776f, 0.659f, 1f);     // #d5c6a8
    public static readonly Color ParchmentBorder = new(0.710f, 0.624f, 0.467f, 0.90f);// #b59f77
    public static readonly Color ParchmentRule = new(0.710f, 0.624f, 0.467f, 0.55f);

    // --- Parşömen Üzeri Mürekkep Renkleri ---
    public static readonly Color Ink = new("241f1a");
    public static readonly Color InkSoft = new("4b4338");
    public static readonly Color Muted = new("665c4d");
    public static readonly Color Green = new("2d663b");
    public static readonly Color Amber = new("8f5f16");
    public static readonly Color Bad = new("8b2d26");
    public static readonly Color Slate = new("4d5652");

    // --- İlerleme Çubuğu Dolguları ---
    public static readonly Color FillGood = new("3b7a48");
    public static readonly Color FillMid = new("b8832a");
    public static readonly Color FillBad = new("9e3a32");
    public static readonly Color TrackBg = new(0.765f, 0.706f, 0.588f, 1f);

    public static Texture2D? LoadTex(string filename) => LoadPath(AssetRoot + filename);

    public static Texture2D? LoadPortrait(string slug) =>
        LoadPath($"{PortraitRoot}{slug}.png") ?? LoadPath(AssetRoot + "portrait_placeholder.png");

    private static Texture2D? LoadPath(string path)
    {
        if (TexCache.TryGetValue(path, out var cached))
            return cached;
        Texture2D? tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        TexCache[path] = tex;
        return tex;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 10f, int radius = 3, int shadow = 0)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(borderW);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        if (shadow > 0)
        {
            box.ShadowColor = new Color(0f, 0f, 0f, 0.28f);
            box.ShadowSize = shadow;
            box.ShadowOffset = new Vector2(0f, 2f);
        }
        return box;
    }

    public static StyleBoxFlat PaperBox(Color bg, Color? accentLeft = null, float padH = 13f, float padV = 10f)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = accentLeft ?? ParchmentBorder,
            BorderWidthLeft = accentLeft.HasValue ? 4 : 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
            ShadowColor = new Color(0.18f, 0.14f, 0.08f, 0.10f),
            ShadowSize = 2,
            ShadowOffset = new Vector2(0f, 1f)
        };
        box.SetCornerRadiusAll(3);
        return box;
    }

    public static Label Text(string text, int size, Color color, bool wrap = false, bool shadow = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (shadow)
        {
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
            lbl.AddThemeConstantOverride("shadow_offset_x", 0);
            lbl.AddThemeConstantOverride("shadow_offset_y", 1);
        }
        if (wrap)
        {
            lbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return lbl;
    }

    public static TextureRect Icon(string filename, float size)
    {
        return new TextureRect
        {
            Texture = LoadTex(filename),
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
    }

    /// <summary>
    /// Gelecekteki gerçek karakter fotoğrafları için hazır Osmanlı kemerli portre çerçevesi.
    /// Dosya: res://assets/portraits/&lt;slug&gt;.png — yoksa şık Osmanlı kemerli yer tutucuyu gösterir.
    /// </summary>
    public static PanelContainer PortraitFrame(string slug, string displayName, float width, float height)
    {
        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(width, height),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = $"{displayName} (portre: assets/portraits/{slug}.png)"
        };
        frame.AddThemeStyleboxOverride("panel", Box(ChromeDark, ChromeBorder, 1, 2f, 4, shadow: 3));

        var tex = new TextureRect
        {
            Texture = LoadPortrait(slug),
            CustomMinimumSize = new Vector2(width - 6f, height - 6f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        frame.AddChild(tex);
        return frame;
    }

    public static Button Btn(string text, Action onPressed, int size = 12, bool active = false, string? iconFile = null)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        if (iconFile != null)
        {
            var t = LoadTex(iconFile);
            if (t != null) btn.Icon = t;
        }
        btn.AddThemeFontSizeOverride("font_size", size);

        var norm = new StyleBoxFlat
        {
            BgColor = active ? ChromeMid : ParchmentCardAlt,
            BorderColor = active ? ChromeBorder : ParchmentBorder,
            ContentMarginLeft = 10f,
            ContentMarginRight = 10f,
            ContentMarginTop = 6f,
            ContentMarginBottom = 6f
        };
        norm.SetBorderWidthAll(1);
        norm.SetCornerRadiusAll(3);

        var hov = (StyleBoxFlat)norm.Duplicate();
        hov.BgColor = active ? ChromeDark : ParchmentDeep;
        hov.BorderColor = active ? Gold : InkSoft;

        btn.AddThemeStyleboxOverride("normal", norm);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", hov);
        btn.AddThemeColorOverride("font_color", active ? ChromeText : Ink);
        btn.AddThemeColorOverride("font_hover_color", active ? Gold : Ink);
        btn.AddThemeColorOverride("font_pressed_color", active ? Gold : Ink);
        btn.Pressed += onPressed;
        return btn;
    }

    public static Button ChromeBtn(string text, Action onPressed, int size = 12)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        btn.AddThemeFontSizeOverride("font_size", size);
        btn.AddThemeStyleboxOverride("normal", Box(ChromeMid, ChromeBorder, 1, 7f, 3));
        btn.AddThemeStyleboxOverride("hover", Box(new Color(0.20f, 0.30f, 0.28f, 1f), Gold, 1, 7f, 3));
        btn.AddThemeStyleboxOverride("pressed", Box(ChromeDark, Gold, 1, 7f, 3));
        btn.AddThemeColorOverride("font_color", ChromeText);
        btn.AddThemeColorOverride("font_hover_color", Gold);
        btn.Pressed += onPressed;
        return btn;
    }

    public static PanelContainer Card(string heading, out VBoxContainer body, Color? bg = null, float margin = 12f, Color? accentLeft = null)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", PaperBox(bg ?? ParchmentCardAlt, accentLeft, margin, margin - 1f));

        body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 7);

        if (!string.IsNullOrEmpty(heading))
        {
            var hdr = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var hb = new StyleBoxFlat
            {
                BgColor = ParchmentDeep,
                BorderColor = ParchmentBorder,
                BorderWidthBottom = 1,
                ContentMarginLeft = 9f,
                ContentMarginRight = 9f,
                ContentMarginTop = 4f,
                ContentMarginBottom = 4f
            };
            hb.SetCornerRadiusAll(2);
            hdr.AddThemeStyleboxOverride("panel", hb);
            hdr.AddChild(Text(heading, 11, InkSoft));
            body.AddChild(hdr);
        }

        card.AddChild(body);
        return card;
    }

    public static PanelContainer SoftCard(out VBoxContainer body, Color? bg = null, Color? accentLeft = null, float padH = 12f, float padV = 9f)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", PaperBox(bg ?? ParchmentCard, accentLeft, padH, padV));
        body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 5);
        card.AddChild(body);
        return card;
    }

    public static PanelContainer Badge(string text, Color accent)
    {
        var p = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        var bg = new Color(accent.R, accent.G, accent.B, 0.14f);
        var b = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = new Color(accent.R, accent.G, accent.B, 0.65f),
            ContentMarginLeft = 8f,
            ContentMarginRight = 8f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        b.SetBorderWidthAll(1);
        b.SetCornerRadiusAll(3);
        p.AddThemeStyleboxOverride("panel", b);
        p.AddChild(Text(text, 10, accent));
        return p;
    }

    public static HBoxContainer Columns(int sep = 12)
    {
        var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", sep);
        return h;
    }

    public static VBoxContainer Col(int sep = 9)
    {
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", sep);
        return v;
    }

    public static void AddMeter(VBoxContainer parent, string label, int value, float height = 10f, Color? customFill = null)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        Color fill = customFill ?? (clamped >= 60 ? FillGood : (clamped >= 35 ? FillMid : FillBad));
        Color txt = customFill ?? (clamped >= 60 ? Green : (clamped >= 35 ? Amber : Bad));

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var name = Text(label, 11, InkSoft);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var val = Text($"%{clamped}", 11, txt);
        row.AddChild(name);
        row.AddChild(val);
        parent.AddChild(row);

        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = clamped,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        bar.AddThemeStyleboxOverride("background", Box(TrackBg, ParchmentBorder, 1, 0f, 2));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0f, 2));
        parent.AddChild(bar);
    }

    public static Control Divider()
    {
        return new ColorRect
        {
            Color = ParchmentRule,
            CustomMinimumSize = new Vector2(0f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public static Control SectionTitle(string title, string? subtitle = null)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(Text(title, 12, Ink));
        var line = Divider();
        line.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(line);
        if (!string.IsNullOrEmpty(subtitle))
            row.AddChild(Text(subtitle, 10, Muted));
        return row;
    }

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

    public static string RegimeDescTr(RegimeType r) => r switch
    {
        RegimeType.AbsoluteMonarchy => "Egemenlik doğrudan hükümdarda toplanır; kararlar saray ve divan/kabine aracılığıyla fermanla yürütülür.",
        RegimeType.ConstitutionalMonarchy => "Hükümdarın yetkileri anayasa veya parlamento ile sınırlandırılır; yürütme kabine ve meclis arasında paylaşılır.",
        RegimeType.Shogunate => "Merkezi askerî otorite şogunlukta toplanır; bölgesel beyler (daimyolar) iç işlerinde özerktir.",
        RegimeType.ParliamentaryRepublic => "Devlet başkanı sınırlı yetkiye sahiptir; yürütme meclise karşı sorumlu hükümet tarafından yönetilir.",
        RegimeType.PresidentialRepublic => "Seçilmiş başkan yürütmenin başıdır; yasama organı denge ve denetim rolünü üstlenir.",
        RegimeType.CouncilRepublic => "Siyasi otorite kolektif konseyler ve meclisler eliyle kullanılır.",
        _ => ""
    };

    public static (string Hos, string Hog) ResolveLeaderNames(string loreLeaders, LeaderState hos, LeaderState hog)
    {
        string hosName = StripPrefix(hos.DisplayName is { Length: > 0 } h && h != "—" ? h : "", hos.Title);
        string hogName = StripPrefix(hog.DisplayName is { Length: > 0 } g && g != "—" ? g : "", hog.Title);
        if ((hosName.Length == 0 || hogName.Length == 0) && !string.IsNullOrWhiteSpace(loreLeaders))
        {
            var parts = loreLeaders.Split('•', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (hosName.Length == 0 && parts.Length >= 1) hosName = StripPrefix(parts[0], hos.Title);
            if (hogName.Length == 0 && parts.Length >= 2) hogName = StripPrefix(parts[1], hog.Title);
        }
        return (hosName.Length > 0 ? hosName : "Bilinmiyor", hogName.Length > 0 ? hogName : "—");
    }

    private static string StripPrefix(string raw, string title)
    {
        string s = raw.Trim();
        int colon = s.IndexOf(':');
        if (colon >= 0 && colon < s.Length - 1)
            return s[(colon + 1)..].Trim();
        if (!string.IsNullOrWhiteSpace(title) && s.StartsWith(title, StringComparison.OrdinalIgnoreCase))
            return s[title.Length..].TrimStart(':', ' ', '-');
        return s;
    }
}
