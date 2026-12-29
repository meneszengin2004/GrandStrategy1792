using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// 1792 İmparatorluk Sicili / Victoria 3 tarzı siyaset arayüzü tasarım sistemi.
/// Koyu zümrüt kadife, antik pirinç çerçeveler, gölgeli kartlar ve madalyon ikonlar.
/// </summary>
public static class PoliticsUi
{
    private const string AssetRoot = "res://assets/ui/politics/";
    private static readonly Dictionary<string, Texture2D?> TexCache = new();

    // --- Renk Paleti (Kadife Zümrüt + Antik Pirinç + Parşömen Mürekkebi) ---
    public static readonly Color BgWindow = new(0.043f, 0.086f, 0.078f, 0.985f);
    public static readonly Color BgCard = new(0.068f, 0.128f, 0.114f, 0.94f);
    public static readonly Color BgCardAlt = new(0.082f, 0.148f, 0.130f, 0.95f);
    public static readonly Color BgHeaderBand = new(0.048f, 0.094f, 0.084f, 0.96f);
    public static readonly Color BgRecessed = new(0.032f, 0.060f, 0.054f, 0.96f);
    public static readonly Color BgBarTrack = new(0.026f, 0.048f, 0.044f, 0.98f);

    public static readonly Color BorderGold = new(0.76f, 0.60f, 0.32f, 0.96f);
    public static readonly Color BorderBrass = new(0.62f, 0.49f, 0.26f, 0.80f);
    public static readonly Color BorderSoft = new(0.48f, 0.39f, 0.22f, 0.46f);
    public static readonly Color ShadowDark = new(0f, 0f, 0f, 0.48f);

    public static readonly Color Gold = new("f2d590");
    public static readonly Color GoldDeep = new("cfa654");
    public static readonly Color Ink = new("f5ecda");
    public static readonly Color Muted = new("c2cbc3");
    public static readonly Color MutedSoft = new("99a79d");
    public static readonly Color Green = new("8fd182");
    public static readonly Color Amber = new("e6b85c");
    public static readonly Color Bad = new("e58777");

    public static readonly Color FillGood = new("4b9b58");
    public static readonly Color FillMid = new("cc9b3a");
    public static readonly Color FillBad = new("b4483f");

    public static Texture2D? LoadTex(string filename)
    {
        if (TexCache.TryGetValue(filename, out var cached))
            return cached;
        string path = AssetRoot + filename;
        Texture2D? tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        TexCache[filename] = tex;
        return tex;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 12f, int radius = 4, int shadow = 0)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(borderW);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        if (shadow > 0)
        {
            box.ShadowColor = ShadowDark;
            box.ShadowSize = shadow;
            box.ShadowOffset = new Vector2(0f, 2f);
        }
        return box;
    }

    public static StyleBoxFlat CardBox(Color bg, Color? accentLeft = null, float padH = 14f, float padV = 12f)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = accentLeft ?? BorderSoft,
            BorderWidthLeft = accentLeft.HasValue ? 3 : 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            ShadowColor = new Color(0f, 0f, 0f, 0.34f),
            ShadowSize = 5,
            ShadowOffset = new Vector2(0f, 2f),
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV
        };
        box.SetCornerRadiusAll(5);
        return box;
    }

    public static Label Text(string text, int size, Color color, bool wrap = false, bool shadow = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (shadow)
        {
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.72f));
            lbl.AddThemeConstantOverride("shadow_offset_x", 0);
            lbl.AddThemeConstantOverride("shadow_offset_y", 2);
        }
        if (wrap)
        {
            lbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return lbl;
    }

    public static TextureRect Icon(string filename, float size, bool expand = false)
    {
        var tr = new TextureRect
        {
            Texture = LoadTex(filename),
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        return tr;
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
            if (t != null)
            {
                btn.Icon = t;
                btn.ExpandIcon = false;
            }
        }
        btn.AddThemeFontSizeOverride("font_size", size);
        var normBg = active ? new Color(0.30f, 0.24f, 0.11f, 0.98f) : new Color(0.085f, 0.148f, 0.130f, 0.96f);
        var normBd = active ? Gold : BorderSoft;
        var normBox = new StyleBoxFlat
        {
            BgColor = normBg,
            BorderColor = normBd,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = active ? 2 : 1,
            BorderWidthBottom = active ? 2 : 1,
            ContentMarginLeft = 10f,
            ContentMarginRight = 10f,
            ContentMarginTop = 7f,
            ContentMarginBottom = 7f
        };
        normBox.SetCornerRadiusAll(4);
        btn.AddThemeStyleboxOverride("normal", normBox);

        var hovBox = new StyleBoxFlat
        {
            BgColor = active ? new Color(0.36f, 0.28f, 0.13f, 0.98f) : new Color(0.145f, 0.235f, 0.195f, 0.98f),
            BorderColor = Gold,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = active ? 2 : 1,
            BorderWidthBottom = active ? 2 : 1,
            ContentMarginLeft = 10f,
            ContentMarginRight = 10f,
            ContentMarginTop = 7f,
            ContentMarginBottom = 7f
        };
        hovBox.SetCornerRadiusAll(4);
        btn.AddThemeStyleboxOverride("hover", hovBox);

        var prsBox = (StyleBoxFlat)hovBox.Duplicate();
        prsBox.BgColor = new Color(0.40f, 0.30f, 0.13f, 0.98f);
        btn.AddThemeStyleboxOverride("pressed", prsBox);

        btn.AddThemeColorOverride("font_color", active ? Gold : Ink);
        btn.AddThemeColorOverride("font_hover_color", Gold);
        btn.AddThemeColorOverride("font_pressed_color", Gold);
        btn.Pressed += onPressed;
        return btn;
    }

    /// <summary>Tam genişliğe yayılan (ExpandFill), gölgeli, başlık şeritli imparatorluk kartı.</summary>
    public static PanelContainer Card(string heading, out VBoxContainer body, Color? bg = null, float margin = 13f, Color? accentLeft = null)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        card.AddThemeStyleboxOverride("panel", CardBox(bg ?? BgCard, accentLeft, margin, margin - 1f));

        body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);

        if (!string.IsNullOrEmpty(heading))
        {
            var hdr = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var hb = new StyleBoxFlat
            {
                BgColor = new Color(0.036f, 0.072f, 0.065f, 0.72f),
                BorderColor = new Color(0.76f, 0.60f, 0.32f, 0.38f),
                BorderWidthBottom = 1,
                ContentMarginLeft = 8f,
                ContentMarginRight = 8f,
                ContentMarginTop = 4f,
                ContentMarginBottom = 4f
            };
            hb.SetCornerRadiusAll(3);
            hdr.AddThemeStyleboxOverride("panel", hb);
            hdr.AddChild(Text(heading, 11, Gold, shadow: true));
            body.AddChild(hdr);
        }

        card.AddChild(body);
        return card;
    }

    /// <summary>Başlık şeridi olmadan sade gölgeli kart (liste öğeleri ve ızgara kartları için).</summary>
    public static PanelContainer SoftCard(out VBoxContainer body, Color? bg = null, Color? accentLeft = null, float padH = 12f, float padV = 10f)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", CardBox(bg ?? BgCardAlt, accentLeft, padH, padV));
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
        var bg = new Color(accent.R * 0.20f, accent.G * 0.20f, accent.B * 0.20f, 0.94f);
        var b = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = new Color(accent.R, accent.G, accent.B, 0.78f),
            ContentMarginLeft = 8f,
            ContentMarginRight = 8f,
            ContentMarginTop = 3f,
            ContentMarginBottom = 3f
        };
        b.SetBorderWidthAll(1);
        b.SetCornerRadiusAll(3);
        p.AddThemeStyleboxOverride("panel", b);
        p.AddChild(Text(text, 10, accent));
        return p;
    }

    /// <summary>Asla dikey uzamayan, her zaman kusursuz daire kalan lider madalyonu.</summary>
    public static PanelContainer MedallionCircle(string initial, float size, Color coreTint)
    {
        int r = (int)System.Math.Round(size * 0.5f);
        var p = new PanelContainer
        {
            CustomMinimumSize = new Vector2(size, size),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        var b = Box(coreTint, Gold, 2, 0f, r, shadow: 4);
        p.AddThemeStyleboxOverride("panel", b);
        var lbl = Text(initial, size >= 56f ? 26 : 18, Gold, shadow: true);
        lbl.HorizontalAlignment = HorizontalAlignment.Center;
        lbl.VerticalAlignment = VerticalAlignment.Center;
        lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        lbl.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        p.AddChild(lbl);
        return p;
    }

    public static HBoxContainer Columns(int sep = 14)
    {
        var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", sep);
        return h;
    }

    public static VBoxContainer Col(int sep = 10)
    {
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", sep);
        return v;
    }

    public static GridContainer Grid(int hSep = 16, int vSep = 6)
    {
        var g = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", hSep);
        g.AddThemeConstantOverride("v_separation", vSep);
        return g;
    }

    public static void Row(GridContainer g, string key, string value)
    {
        g.AddChild(Text(key, 12, Muted));
        var v = Text(value, 12, Ink, wrap: true);
        v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        g.AddChild(v);
    }

    public static void AddMeter(VBoxContainer parent, string label, int value, float height = 11f, Color? customFill = null)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        Color fill = customFill ?? (clamped >= 60 ? FillGood : (clamped >= 35 ? FillMid : FillBad));
        Color txt = customFill ?? (clamped >= 60 ? Green : (clamped >= 35 ? Amber : Bad));

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var name = Text(label, 11, Muted);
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
        bar.AddThemeStyleboxOverride("background", Box(BgBarTrack, new Color(0.55f, 0.44f, 0.24f, 0.45f), 1, 0f, 3));
        var fillBox = Box(fill, new Color(1f, 0.92f, 0.72f, 0.35f), 1, 0f, 3);
        bar.AddThemeStyleboxOverride("fill", fillBox);
        parent.AddChild(bar);
    }

    public static Control Divider()
    {
        var r = new ColorRect
        {
            Color = new Color(0.76f, 0.60f, 0.32f, 0.24f),
            CustomMinimumSize = new Vector2(0f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        return r;
    }

    public static Control OrnamentDivider()
    {
        var tex = LoadTex("divider_brass.png");
        if (tex == null) return Divider();
        var tr = new TextureRect
        {
            Texture = tex,
            CustomMinimumSize = new Vector2(0f, 14f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        return tr;
    }

    public static Control SectionTitle(string title, string? subtitle = null)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(Text(title, 12, Gold, shadow: true));
        var line = Divider();
        line.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(line);
        if (!string.IsNullOrEmpty(subtitle))
            row.AddChild(Text(subtitle, 10, MutedSoft));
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
