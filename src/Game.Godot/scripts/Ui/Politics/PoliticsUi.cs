using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Osmanlı 1792 "Ferman ve Tezhip" tasarım sistemi + diğer modüller için geriye dönük uyumlu yardımcılar.
/// </summary>
public static class PoliticsUi
{
    private const string AssetRoot = "res://assets/ui/politics/";
    private const string FermanRoot = "res://assets/ui/ferman/";
    private const string PortraitRoot = "res://assets/portraits/";
    private static readonly Dictionary<string, Texture2D?> TexCache = new();

    // --- Ferman ve Tezhip Paleti (Warm Ivory Parchment + Iznik Blue/Turquoise + Gold Leaf) ---
    public static readonly Color FermanBg = new("f4ecda");
    public static readonly Color FermanPaperSoft = new("efe5cf");
    public static readonly Color FermanInk = new("2b1e12");
    public static readonly Color FermanMuted = new("6b5740");
    public static readonly Color IznikBlue = new("1d4f7a");
    public static readonly Color IznikTurquoise = new("2b8491");
    public static readonly Color GoldLeaf = new("b89143");
    public static readonly Color GoldLeafSoft = new("cbb079");

    // --- Diğer modüllerle uyumluluk için korunan koyu palet ---
    public static readonly Color Burgundy = new(0.286f, 0.114f, 0.153f, 0.98f);
    public static readonly Color BurgundyDark = new(0.220f, 0.086f, 0.118f, 0.98f);
    public static readonly Color BurgundyEdge = new(0.600f, 0.440f, 0.270f, 0.85f);

    public static readonly Color BgWindow = new(0.055f, 0.098f, 0.090f, 0.97f);
    public static readonly Color BgPanel = new(0.072f, 0.122f, 0.112f, 0.94f);
    public static readonly Color BgRow = new(0.094f, 0.152f, 0.140f, 0.95f);
    public static readonly Color BgRowAlt = new(0.115f, 0.180f, 0.166f, 0.95f);
    public static readonly Color BgTabIdle = new(0.086f, 0.136f, 0.126f, 0.98f);
    public static readonly Color BgTabActive = new(0.128f, 0.194f, 0.180f, 0.99f);
    public static readonly Color BgTrack = new(0.048f, 0.080f, 0.075f, 0.98f);

    public static readonly Color Brass = new(0.745f, 0.605f, 0.345f, 0.92f);
    public static readonly Color BrassSoft = new(0.610f, 0.495f, 0.295f, 0.48f);
    public static readonly Color ImperialCrimson = new(0.620f, 0.204f, 0.188f, 0.95f);
    public static readonly Color LineSoft = new(0.280f, 0.350f, 0.335f, 0.50f);

    public static readonly Color Ink = new("f2e9d6");
    public static readonly Color Gold = new("f0d38e");
    public static readonly Color Muted = new("a8b5ae");
    public static readonly Color MutedDim = new("82918a");

    public static readonly Color Green = new("7ec47a");
    public static readonly Color Amber = new("deb45a");
    public static readonly Color Bad = new("d97668");
    public static readonly Color Slate = new("99a39f");

    public static readonly Color FillGood = new("4f9458");
    public static readonly Color FillMid = new("c2943a");
    public static readonly Color FillBad = new("a8433c");
    public static readonly Color FillBlue = new("4e7396");

    public static Texture2D? LoadTex(string filename) => LoadPath(AssetRoot + filename);

    public static Texture2D? LoadFermanTex(string filename) => LoadPath(FermanRoot + filename);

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

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 10f, int radius = 2, int shadow = 0)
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

    /// <summary>Sıcak antika parşömen arka plan dokusunu panel içine döşer.</summary>
    public static Control? ParchmentBackground()
    {
        var tex = LoadFermanTex("parchment_tile.png");
        if (tex == null) return null;
        return new TextureRect
        {
            Texture = tex,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            StretchMode = TextureRect.StretchModeEnum.Tile,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public static Control? VelvetBackground(float opacity = 0.50f)
    {
        var tex = LoadTex("panel_bg_velvet.png");
        if (tex == null) return null;
        return new TextureRect
        {
            Texture = tex,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            StretchMode = TextureRect.StretchModeEnum.Tile,
            TextureFilter = Control.TextureFilterEnum.Linear,
            Modulate = new Color(1f, 1f, 1f, opacity),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public static Control BrassDivider(float height = 16f)
    {
        var tex = LoadTex("divider_brass.png");
        if (tex == null)
            return Divider();
        return new TextureRect
        {
            Texture = tex,
            CustomMinimumSize = new Vector2(0f, height),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Modulate = new Color(1f, 1f, 1f, 0.90f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public static PanelContainer ColumnSection(string title, out VBoxContainer body, string? rightMeta = null)
    {
        var outer = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        var oBox = new StyleBoxFlat
        {
            BgColor = BgPanel,
            BorderColor = BrassSoft,
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 6f
        };
        oBox.SetBorderWidthAll(1);
        oBox.SetCornerRadiusAll(2);
        outer.AddThemeStyleboxOverride("panel", oBox);

        var wrap = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        wrap.AddThemeConstantOverride("separation", 0);

        var hdr = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hBox = new StyleBoxFlat
        {
            BgColor = Burgundy,
            BorderColor = BurgundyEdge,
            BorderWidthBottom = 1,
            ContentMarginLeft = 12f,
            ContentMarginRight = 12f,
            ContentMarginTop = 6f,
            ContentMarginBottom = 6f
        };
        hdr.AddThemeStyleboxOverride("panel", hBox);

        var hRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var titleLbl = Text(title, 13, Ink, shadow: true);
        titleLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (string.IsNullOrEmpty(rightMeta))
            titleLbl.HorizontalAlignment = HorizontalAlignment.Center;
        hRow.AddChild(titleLbl);
        if (!string.IsNullOrEmpty(rightMeta))
            hRow.AddChild(Text(rightMeta, 11, Gold));
        hdr.AddChild(hRow);
        wrap.AddChild(hdr);

        var pad = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        pad.AddThemeConstantOverride("margin_left", 8);
        pad.AddThemeConstantOverride("margin_right", 8);
        pad.AddThemeConstantOverride("margin_top", 8);
        pad.AddThemeConstantOverride("margin_bottom", 4);

        body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 6);
        pad.AddChild(body);
        wrap.AddChild(pad);

        outer.AddChild(wrap);
        return outer;
    }

    public static PanelContainer RowCard(out VBoxContainer body, Color? accentLeft = null, Color? bg = null, float padH = 10f, float padV = 8f)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var b = new StyleBoxFlat
        {
            BgColor = bg ?? BgRow,
            BorderColor = accentLeft ?? LineSoft,
            BorderWidthLeft = accentLeft.HasValue ? 3 : 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV
        };
        b.SetCornerRadiusAll(2);
        card.AddThemeStyleboxOverride("panel", b);

        body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 5);
        card.AddChild(body);
        return card;
    }

    public static Label Text(string text, int size, Color color, bool wrap = false, bool shadow = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (shadow)
        {
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.45f));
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

    public static PanelContainer PortraitFrame(string slug, string displayName, float width, float height, bool imperial = false)
    {
        var outer = new PanelContainer
        {
            CustomMinimumSize = new Vector2(width, height),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = $"{displayName} (portre: assets/portraits/{slug}.png)"
        };
        outer.AddThemeStyleboxOverride("panel", Box(
            new Color(0.050f, 0.075f, 0.070f, 1f),
            imperial ? Gold : Brass,
            borderW: imperial ? 2 : 1,
            margin: 3f,
            radius: 4,
            shadow: 4));

        var tex = new TextureRect
        {
            Texture = LoadPortrait(slug),
            CustomMinimumSize = new Vector2(width - 8f, height - 8f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        outer.AddChild(tex);
        return outer;
    }

    public static Button Btn(string text, Action onPressed, int size = 11, bool active = false)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        btn.AddThemeFontSizeOverride("font_size", size);

        var norm = new StyleBoxFlat
        {
            BgColor = active ? new Color(0.32f, 0.24f, 0.12f, 0.98f) : new Color(0.09f, 0.145f, 0.135f, 0.96f),
            BorderColor = active ? Gold : BrassSoft,
            ContentMarginLeft = 8f,
            ContentMarginRight = 8f,
            ContentMarginTop = 5f,
            ContentMarginBottom = 5f
        };
        norm.SetBorderWidthAll(1);
        norm.SetCornerRadiusAll(2);

        var hov = (StyleBoxFlat)norm.Duplicate();
        hov.BgColor = active ? new Color(0.38f, 0.29f, 0.14f, 1f) : new Color(0.15f, 0.23f, 0.21f, 1f);
        hov.BorderColor = Gold;

        btn.AddThemeStyleboxOverride("normal", norm);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", hov);
        btn.AddThemeColorOverride("font_color", active ? Gold : Ink);
        btn.AddThemeColorOverride("font_hover_color", Gold);
        btn.Pressed += onPressed;
        return btn;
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
            BgColor = new Color(accent.R * 0.20f, accent.G * 0.20f, accent.B * 0.20f, 0.92f),
            BorderColor = new Color(accent.R, accent.G, accent.B, 0.72f),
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

    public static HBoxContainer Columns(int sep = 10)
    {
        var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", sep);
        return h;
    }

    public static VBoxContainer Col(int sep = 6)
    {
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", sep);
        return v;
    }

    public static void AddMeter(VBoxContainer parent, string label, int value, float height = 8f, Color? customFill = null)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        Color fill = customFill ?? (clamped >= 60 ? FillGood : (clamped >= 35 ? FillMid : FillBad));
        Color txt = customFill ?? (clamped >= 60 ? Green : (clamped >= 35 ? Amber : Bad));

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var name = Text(label, 11, Muted);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(name);
        row.AddChild(Text($"%{clamped}", 11, txt));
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
        bar.AddThemeStyleboxOverride("background", Box(BgTrack, BrassSoft, 1, 0f, 1));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0f, 1));
        parent.AddChild(bar);
    }

    public static Control ThinBar(int value, Color fill, float height = 6f)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = clamped,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        bar.AddThemeStyleboxOverride("background", Box(BgTrack, LineSoft, 0, 0f, 1));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0f, 1));
        return bar;
    }

    public static Control Divider()
    {
        return new ColorRect
        {
            Color = LineSoft,
            CustomMinimumSize = new Vector2(0f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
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
