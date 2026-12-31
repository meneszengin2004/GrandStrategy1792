using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Yönetim ve Siyaset (Dîvân-ı Hümâyûn · 1792):
/// İznik çinili sıcak parşömen gövde, koyu petrol-lacivert üst bar, saten pirinç çerçeveler,
/// Cinzel / Cormorant Garamond tipografi ve 1783 Bowles sancaklı hükümet ekranı.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Government, Laws, Institutions }

    // --- Ana Osmanlı Paleti (Dış modüllerle geriye dönük uyumlu) ---
    public static readonly Color EmeraldCanvas = new("142f36");
    public static readonly Color EmeraldRecess = new("0f252a");
    public static readonly Color EmeraldBand = new("1b4048");
    public static readonly Color BurgundySpine = new("4b1914");
    public static readonly Color SatinBrass = new("d5b26a");
    public static readonly Color BrassDark = new("8c662c");
    public static readonly Color BrassHair = new(0.835f, 0.698f, 0.416f, 0.58f);
    public static readonly Color BrassFaint = new(0.835f, 0.698f, 0.416f, 0.28f);
    public static readonly Color IvoryText = new("f0d696");
    public static readonly Color MutedBrass = new("c7b07c");

    // --- Parşömen / Defter Paleti ---
    public static readonly Color ParchmentBg = new("efe5cf");
    public static readonly Color ParchmentCard = new("f5ecd8");
    public static readonly Color ParchmentSoft = new("e3d3b1");
    public static readonly Color InkDark = new("2c1e12");
    public static readonly Color InkBrown = new("4e3924");
    public static readonly Color TealInk = new("16525c");
    public static readonly Color EmeraldInk = new("185a4e");
    public static readonly Color CrimsonInk = new("8c2822");

    private static Font? _displayBold;
    private static Font? _displayRegular;
    private static Font? _bodyBold;
    private static Font? _bodyRegular;
    private static Font? _bodyItalic;

    private static Font LoadFontOrFallback(string resPath, int weight, bool italic = false)
    {
        if (ResourceLoader.Exists(resPath))
        {
            var ff = ResourceLoader.Load<FontFile>(resPath);
            if (ff != null) return ff;
        }
        return new SystemFont
        {
            FontNames = new[] { "Cinzel", "Georgia", "Palatino Linotype", "Times New Roman", "Liberation Serif" },
            FontWeight = weight,
            FontItalic = italic,
            Antialiasing = TextServer.FontAntialiasing.Gray
        };
    }

    public static Font DisplayBoldFont => _displayBold ??= LoadFontOrFallback("res://assets/fonts/Cinzel-Bold.ttf", 700);
    public static Font DisplayRegularFont => _displayRegular ??= LoadFontOrFallback("res://assets/fonts/Cinzel-Regular.ttf", 400);
    public static Font BodyBoldFont => _bodyBold ??= LoadFontOrFallback("res://assets/fonts/CormorantGaramond-Bold.ttf", 700);
    public static Font BodyRegularFont => _bodyRegular ??= LoadFontOrFallback("res://assets/fonts/CormorantGaramond-Regular.ttf", 400);
    public static Font BodyItalicFont => _bodyItalic ??= LoadFontOrFallback("res://assets/fonts/CormorantGaramond-Italic.ttf", 400, true);

    /// <summary>Geriye dönük uyumluluk için SerifFont artık Cinzel Display fontunu döner.</summary>
    public static Font SerifFont => DisplayBoldFont;

    public static Label DisplayLabel(string text, int size, Color color, bool bold = true)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", bold ? DisplayBoldFont : DisplayRegularFont);
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        return lbl;
    }

    public static Label BodyLabel(string text, int size, Color color, bool bold = false, bool italic = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", italic ? BodyItalicFont : (bold ? BodyBoldFont : BodyRegularFont));
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        return lbl;
    }

    public static Label SerifLabel(string text, int size, Color color) => DisplayLabel(text, size, color, bold: true);

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

    private Panel _panel = null!;
    private Label _dateText = null!;
    private Label _regimeText = null!;
    private VBoxContainer _body = null!;
    private Button _tabDivan = null!;
    private Button _tabSummary = null!;
    private Button _tabLaws = null!;
    private ModuleTab _activeTab = ModuleTab.Overview;

    public bool IsVisible => _panel.Visible;

    public PoliticsWindow(
        Func<SimState> state,
        Func<string, (string Leaders, string Note)> countryLore,
        Func<string, Color, Texture2D> getFlag,
        Func<int, Color> provinceColor)
    {
        _state = state;
        _countryLore = countryLore;
        _getFlag = getFlag;
        _provinceColor = provinceColor;
    }

    public Control Build()
    {
        _panel = new Panel
        {
            Visible = false,
            ZIndex = 50
        };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = ParchmentBg,
            BorderColor = BrassDark,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            BorderWidthBottom = 2
        });

        var rootCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rootCol.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        rootCol.AddThemeConstantOverride("separation", 0);

        rootCol.AddChild(BuildTopBar());

        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _body.AddThemeConstantOverride("separation", 0);
        rootCol.AddChild(_body);

        _panel.AddChild(rootCol);
        UpdateTabVisuals();
        return _panel;
    }

    private Control BuildTopBar()
    {
        var bar = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 58f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        bar.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = EmeraldCanvas,
            BorderColor = SatinBrass,
            BorderWidthBottom = 3,
            ContentMarginLeft = 22f,
            ContentMarginRight = 14f,
            ContentMarginTop = 6f,
            ContentMarginBottom = 0f
        });

        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        row.AddThemeConstantOverride("separation", 18);

        var title = DisplayLabel("YÖNETİM VE SİYASET", 22, IvoryText, bold: true);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.7f));
        title.AddThemeConstantOverride("shadow_offset_y", 2);
        row.AddChild(title);

        var tabs = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkEnd };
        tabs.AddThemeConstantOverride("separation", 6);

        _tabDivan = MakeTabButton("DÎVÂN", ModuleTab.Overview);
        _tabSummary = MakeTabButton("DEVLET ÖZETİ", ModuleTab.Government);
        _tabLaws = MakeTabButton("KANUNLAR", ModuleTab.Laws);
        tabs.AddChild(_tabDivan);
        tabs.AddChild(_tabSummary);
        tabs.AddChild(_tabLaws);
        row.AddChild(tabs);

        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddChild(spacer);

        // Sağ Tarih & Rejim Kapsülü
        var pill = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var pillStyle = new StyleBoxFlat
        {
            BgColor = EmeraldRecess,
            BorderColor = SatinBrass,
            ContentMarginLeft = 14f,
            ContentMarginRight = 14f,
            ContentMarginTop = 5f,
            ContentMarginBottom = 5f
        };
        pillStyle.SetBorderWidthAll(1);
        pillStyle.SetCornerRadiusAll(16);
        pill.AddThemeStyleboxOverride("panel", pillStyle);

        var pillRow = new HBoxContainer();
        pillRow.AddThemeConstantOverride("separation", 8);
        _dateText = BodyLabel("10 Ocak 1792", 16, IvoryText, bold: true);
        var dot = BodyLabel("·", 16, SatinBrass, bold: true);
        _regimeText = BodyLabel("Mutlak Monarşi", 16, MutedBrass, italic: true);
        pillRow.AddChild(_dateText);
        pillRow.AddChild(dot);
        pillRow.AddChild(_regimeText);
        pill.AddChild(pillRow);
        row.AddChild(pill);

        // Kapatma Butonu
        var closeBtn = new Button
        {
            Text = "✕",
            CustomMinimumSize = new Vector2(38f, 38f),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = "Kapat"
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 16);
        closeBtn.AddThemeColorOverride("font_color", new Color("fff6e6"));
        var cbNorm = new StyleBoxFlat { BgColor = new Color("85231d"), BorderColor = SatinBrass };
        cbNorm.SetBorderWidthAll(2);
        cbNorm.SetCornerRadiusAll(4);
        var cbHov = (StyleBoxFlat)cbNorm.Duplicate();
        cbHov.BgColor = new Color("a32e27");
        closeBtn.AddThemeStyleboxOverride("normal", cbNorm);
        closeBtn.AddThemeStyleboxOverride("hover", cbHov);
        closeBtn.AddThemeStyleboxOverride("pressed", cbNorm);
        closeBtn.Pressed += () => _panel.Visible = false;
        row.AddChild(closeBtn);

        bar.AddChild(row);
        return bar;
    }

    private Button MakeTabButton(string text, ModuleTab tab)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(120f, 38f)
        };
        btn.AddThemeFontSizeOverride("font_size", 13);
        btn.Pressed += () =>
        {
            _activeTab = tab;
            UpdateTabVisuals();
            Refresh();
        };
        return btn;
    }

    private void UpdateTabVisuals()
    {
        StyleTab(_tabDivan, _activeTab == ModuleTab.Overview);
        StyleTab(_tabSummary, _activeTab == ModuleTab.Government);
        StyleTab(_tabLaws, _activeTab == ModuleTab.Laws);
    }

    private static void StyleTab(Button btn, bool active)
    {
        var box = new StyleBoxFlat
        {
            BgColor = active ? ParchmentCard : EmeraldBand,
            BorderColor = active ? SatinBrass : BrassDark,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 0,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = active ? 9f : 7f,
            ContentMarginBottom = active ? 9f : 7f
        };
        btn.AddThemeFontOverride("font", active ? DisplayBoldFont : DisplayRegularFont);
        btn.AddThemeStyleboxOverride("normal", box);
        btn.AddThemeStyleboxOverride("hover", box);
        btn.AddThemeStyleboxOverride("pressed", box);
        btn.AddThemeColorOverride("font_color", active ? InkDark : MutedBrass);
        btn.AddThemeColorOverride("font_hover_color", active ? InkDark : IvoryText);
    }

    public void Toggle()
    {
        _panel.Visible = !_panel.Visible;
        if (_panel.Visible) Refresh();
    }

    public void NavigateTo(ModuleTab tab)
    {
        _activeTab = tab;
        UpdateTabVisuals();
        _panel.Visible = true;
        Refresh();
    }

    public void Refresh()
    {
        if (!_panel.Visible) return;
        var st = _state();
        int playerId = st.PlayerCountryId;
        var c = st.Countries[playerId];
        _ = st.ProvincesOf(playerId).FirstOrDefault()?.Pid ?? -1;
        _ = _getFlag;
        _ = _provinceColor;

        _dateText.Text = "10 Ocak 1792";
        _regimeText.Text = PoliticsUi.RegimeNameTr(c.Regime);

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        var (loreLeaders, _) = _countryLore(c.DisplayName);

        switch (_activeTab)
        {
            case ModuleTab.Government:
                OverviewModule.BuildSummaryTab(_body, c, loreLeaders);
                break;
            case ModuleTab.Laws:
                OverviewModule.BuildLawsTab(_body, c);
                break;
            default:
                OverviewModule.Build(_body, c, loreLeaders);
                break;
        }
    }
}
