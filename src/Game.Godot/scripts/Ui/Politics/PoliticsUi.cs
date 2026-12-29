using System;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>Victoria 3 koyu zümrüt + antik altın siyaset arayüzü ortak bileşenleri.</summary>
public static class PoliticsUi
{
    public static readonly Color BgWindow = new(0.052f, 0.098f, 0.090f, 0.97f);
    public static readonly Color BgCard = new(0.078f, 0.145f, 0.130f, 0.95f);
    public static readonly Color BgCardAlt = new(0.095f, 0.172f, 0.152f, 0.95f);
    public static readonly Color BgBarTrack = new(0.035f, 0.062f, 0.056f, 0.96f);
    public static readonly Color BorderGold = new(0.68f, 0.54f, 0.30f, 0.88f);
    public static readonly Color BorderSoft = new(0.46f, 0.38f, 0.22f, 0.55f);

    public static readonly Color Gold = new("f0d494");
    public static readonly Color Ink = new("f3ead6");
    public static readonly Color Muted = new("b8c4bd");
    public static readonly Color Green = new("8fd182");
    public static readonly Color Amber = new("e3b963");
    public static readonly Color Bad = new("e58e7e");

    public static readonly Color FillGood = new("4d9954");
    public static readonly Color FillMid = new("c99c3e");
    public static readonly Color FillBad = new("b3483e");

    public static StyleBoxFlat Box(Color bg, Color border, int borderW = 1, float margin = 12f, int radius = 4)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(borderW);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        return box;
    }

    public static Label Text(string text, int size, Color color, bool wrap = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (wrap)
        {
            lbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return lbl;
    }

    public static Button Btn(string text, Action onPressed, int size = 12, bool active = false)
    {
        var btn = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        btn.AddThemeFontSizeOverride("font_size", size);
        var normBg = active ? new Color(0.28f, 0.24f, 0.12f, 0.98f) : new Color(0.10f, 0.17f, 0.148f, 0.96f);
        var normBd = active ? Gold : BorderSoft;
        btn.AddThemeStyleboxOverride("normal", Box(normBg, normBd, 1, 6f));
        btn.AddThemeStyleboxOverride("hover", Box(new Color(0.18f, 0.28f, 0.22f, 0.98f), Gold, 1, 6f));
        btn.AddThemeStyleboxOverride("pressed", Box(new Color(0.36f, 0.28f, 0.12f, 0.98f), Gold, 1, 6f));
        btn.AddThemeColorOverride("font_color", active ? Gold : Ink);
        btn.Pressed += onPressed;
        return btn;
    }

    public static PanelContainer Card(string heading, out VBoxContainer body, Color? bg = null, float margin = 13f)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", Box(bg ?? BgCard, BorderSoft, 1, margin, 5));
        body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 6);
        if (!string.IsNullOrEmpty(heading))
            body.AddChild(Text(heading, 11, Gold));
        card.AddChild(body);
        return card;
    }

    public static PanelContainer Badge(string text, Color accent)
    {
        var p = new PanelContainer();
        var bg = new Color(accent.R * 0.22f, accent.G * 0.22f, accent.B * 0.22f, 0.92f);
        p.AddThemeStyleboxOverride("panel", Box(bg, accent, 1, 4f, 3));
        p.AddChild(Text(text, 10, accent));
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

    public static GridContainer Grid(int hSep = 16, int vSep = 5)
    {
        var g = new GridContainer { Columns = 2 };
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

    public static void AddMeter(VBoxContainer parent, string label, int value, float height = 12f, Color? customFill = null)
    {
        int clamped = System.Math.Clamp(value, 0, 100);
        Color fill = customFill ?? (clamped >= 60 ? FillGood : (clamped >= 35 ? FillMid : FillBad));
        Color txt = customFill ?? (clamped >= 60 ? Green : (clamped >= 35 ? Amber : Bad));

        var row = new HBoxContainer();
        var name = Text(label, 12, Muted);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var val = Text($"%{clamped}", 12, txt);
        row.AddChild(name);
        row.AddChild(val);
        parent.AddChild(row);

        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = clamped,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, height)
        };
        bar.AddThemeStyleboxOverride("background", Box(BgBarTrack, BorderSoft, 0, 0f, 3));
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 0, 0f, 3));
        parent.AddChild(bar);
    }

    public static Control Divider()
    {
        var r = new ColorRect
        {
            Color = new Color(0.68f, 0.54f, 0.30f, 0.25f),
            CustomMinimumSize = new Vector2(0f, 1f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        return r;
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
