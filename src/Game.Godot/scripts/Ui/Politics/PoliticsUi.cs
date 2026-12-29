using System;
using System.Collections.Generic;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Gerçek Victoria 3 SİYASET ekranı tasarım sistemi (Ekran Görüntüsü 113–115 bazlı):
/// Bordo kadife başlık şeridi (#491d27) + koyu dumanlı arduvaz-yeşil gövde (#1d2b29)
/// + saten pirinç/altın ince çizgiler (#a58852) + zarif yatay satır kartları.
/// </summary>
public static class PoliticsUi
{
    private const string AssetRoot = "res://assets/ui/politics/";
    private const string PortraitRoot = "res://assets/portraits/";
    private static readonly Dictionary<string, Texture2D?> TexCache = new();

    // --- Bordo Başlık & Sütun Şeritleri (Victoria 3 Signature Burgundy) ---
    public static readonly Color Burgundy = new(0.286f, 0.114f, 0.153f, 0.98f);       // #491d27
    public static readonly Color BurgundyDark = new(0.220f, 0.086f, 0.118f, 0.98f);   // #38161e
    public static readonly Color BurgundyEdge = new(0.600f, 0.440f, 0.270f, 0.85f);

    // --- Ana Gövde & Satır Yüzeyleri (Smoky Dark Slate-Emerald) ---
    public static readonly Color BgWindow = new(0.114f, 0.169f, 0.161f, 0.98f);       // #1d2b29
    public static readonly Color BgPanel = new(0.094f, 0.145f, 0.137f, 0.94f);        // #182523
    public static readonly Color BgRow = new(0.125f, 0.192f, 0.180f, 0.95f);          // #20312e
    public static readonly Color BgRowAlt = new(0.145f, 0.216f, 0.204f, 0.95f);       // #253734
    public static readonly Color BgTabIdle = new(0.110f, 0.165f, 0.157f, 0.98f);
    public static readonly Color BgTabActive = new(0.153f, 0.224f, 0.212f, 0.99f);
    public static readonly Color BgTrack = new(0.067f, 0.102f, 0.098f, 0.98f);

    // --- Kenarlık ve Mürekkep ---
    public static readonly Color Brass = new(0.647f, 0.533f, 0.322f, 0.90f);          // #a58852
    public static readonly Color BrassSoft = new(0.560f, 0.460f, 0.285f, 0.45f);
    public static readonly Color LineSoft = new(0.280f, 0.350f, 0.335f, 0.55f);

    public static readonly Color Ink = new("f0e8d7");
    public static readonly Color Gold = new("ebd091");
    public static readonly Color Muted = new("aab4ae");
    public static readonly Color MutedDim = new("87938d");

    // --- Durum Renkleri (Yumuşak Tarihsel Tonlar) ---
    public static readonly Color Green = new("7ec47a");
    public static readonly Color Amber = new("deb45a");
    public static readonly Color Bad = new("d97668");
    public static readonly Color Slate = new("99a39f");

    public static readonly Color FillGood = new("4f9458");
    public static readonly Color FillMid = new("c2943a");
    public static readonly Color FillBad = new("a8433c");
    public static readonly Color FillBlue = new("4e7396");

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

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 10f, int radius = 2, int shadow = 0)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(borderW);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        if (shadow > 0)
        {
            box.ShadowColor = new Color(0f, 0f, 0f, 0.40f);
            box.ShadowSize = shadow;
            box.ShadowOffset = new Vector2(0f, 2f);
        }
        return box;
    }

    /// <summary>Victoria 3'ün imzası olan bordo üst başlıklı sütun çerçevesi.</summary>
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

        // Bordo başlık bandı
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

        // İçerik boşluğu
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

    /// <summary>Victoria 3 tarzı sade yatay satır kutusu (kanun / çıkar grubu / kurum satırı).</summary>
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
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.65f));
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

    /// <summary>Gelecekteki gerçek fotoğraflar için hazır Osmanlı kemerli portre çerçevesi.</summary>
    public static PanelContainer PortraitFrame(string slug, string displayName, float width, float height)
    {
        var frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(width, height),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = $"{displayName} (portre: assets/portraits/{slug}.png)"
        };
        frame.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.12f, 0.11f, 1f), Brass, 1, 2f, 3, shadow: 3));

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
            BgColor = active ? new Color(0.32f, 0.24f, 0.12f, 0.98f) : new Color(0.11f, 0.17f, 0.16f, 0.96f),
            BorderColor = active ? Gold : BrassSoft,
            ContentMarginLeft = 8f,
            ContentMarginRight = 8f,
            ContentMarginTop = 5f,
            ContentMarginBottom = 5f
        };
        norm.SetBorderWidthAll(1);
        norm.SetCornerRadiusAll(2);

        var hov = (StyleBoxFlat)norm.Duplicate();
        hov.BgColor = active ? new Color(0.38f, 0.29f, 0.14f, 1f) : new Color(0.17f, 0.25f, 0.23f, 1f);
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
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        var b = new StyleBoxFlat
        {
            BgColor = new Color(accent.R * 0.18f, accent.G * 0.18f, accent.B * 0.18f, 0.92f),
            BorderColor = new Color(accent.R, accent.G, accent.B, 0.65f),
            ContentMarginLeft = 7f,
            ContentMarginRight = 7f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        b.SetBorderWidthAll(1);
        b.SetCornerRadiusAll(2);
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
