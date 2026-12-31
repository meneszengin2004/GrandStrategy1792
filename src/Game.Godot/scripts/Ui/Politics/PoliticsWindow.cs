using System;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Evrensel 6 sekmeli YÖNETİM ekranı:
/// Koyu obsidyen-espresso, bordo deri, eskitilmiş bronz çerçeve ve canlı 3B III. Selim vitrini.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab
    {
        Overview,
        Government,
        Laws,
        Institutions,
        Provinces,
        Decisions
    }

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;
    private readonly YonetimState _uiState = new();

    private Panel _panel = null!;
    private Label _subtitle = null!;
    private Label _legVal = null!;
    private Label _stabVal = null!;
    private Label _authVal = null!;
    private Label _toast = null!;
    private VBoxContainer _body = null!;
    private ModuleTab _activeTab = ModuleTab.Government;
    private readonly Button[] _tabBtns = new Button[6];

    private static readonly (ModuleTab Tab, string Label)[] Tabs =
    {
        (ModuleTab.Government,   "HÜKÜMET"),
        (ModuleTab.Overview,     "ZÜMRELER"),
        (ModuleTab.Laws,         "KANUNLAR"),
        (ModuleTab.Institutions, "KURUMLAR"),
        (ModuleTab.Provinces,    "TAŞRA"),
        (ModuleTab.Decisions,    "KARARLAR"),
    };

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
        _panel = new Panel { Visible = false, ZIndex = 50 };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.ObsidianCanvas, PoliticsUi.Bronze, 2, 0f, 0));

        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);

        // --- Üst Başlık Bandı ---
        root.AddChild(BuildHeader());

        // --- 6 Sekme Çubuğu ---
        root.AddChild(BuildTabBar());

        // --- Ana Gövde ---
        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 16);
        pad.AddThemeConstantOverride("margin_right", 16);
        pad.AddThemeConstantOverride("margin_top", 12);
        pad.AddThemeConstantOverride("margin_bottom", 12);

        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _body.AddThemeConstantOverride("separation", 8);
        pad.AddChild(_body);
        root.AddChild(pad);

        // --- Alt Durum Bildirimi ---
        _toast = PoliticsUi.BodyLabel("", 13, PoliticsUi.GoldBright, italic: true);
        _toast.HorizontalAlignment = HorizontalAlignment.Center;
        _toast.CustomMinimumSize = new Vector2(0f, 20f);
        root.AddChild(_toast);

        _panel.AddChild(root);
        return _panel;
    }

    private Control BuildHeader()
    {
        var bar = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var style = new StyleBoxFlat
        {
            BgColor = PoliticsUi.OxbloodHeader,
            BorderColor = PoliticsUi.Bronze,
            BorderWidthBottom = 2,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        };
        bar.AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 14);

        // 1783 Padişah Sancağı
        var flagTex = PoliticsUi.LoadFlag("ott_imperial_1783.png");
        if (flagTex != null)
        {
            row.AddChild(new TextureRect
            {
                Texture = flagTex,
                CustomMinimumSize = new Vector2(74f, 44f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            });
        }

        // Başlık + Alt Başlık
        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 1);
        titleCol.AddChild(PoliticsUi.DisplayLabel("YÖNETİM", 26, PoliticsUi.Ivory));
        _subtitle = PoliticsUi.BodyLabel("10 Ocak 1792 · Mutlak Monarşi · Dîvân-ı Hümâyûn", 14, PoliticsUi.GoldBright);
        titleCol.AddChild(_subtitle);
        row.AddChild(titleCol);

        // 3 Bronz KPI Kartı
        row.AddChild(MakeKpi("MEŞRUİYET", out _legVal));
        row.AddChild(MakeKpi("İSTİKRAR", out _stabVal));
        row.AddChild(MakeKpi("OTORİTE", out _authVal));

        // Kapat Butonu
        var closeBtn = PoliticsUi.ActionBtn("✕", () => _panel.Visible = false, danger: true, size: 14);
        closeBtn.CustomMinimumSize = new Vector2(38f, 38f);
        closeBtn.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(closeBtn);

        bar.AddChild(row);
        return bar;
    }

    private static Control MakeKpi(string label, out Label valueLbl)
    {
        var p = new PanelContainer
        {
            CustomMinimumSize = new Vector2(126f, 0f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        p.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.EspressoWell, PoliticsUi.BronzeSoft, 1, 6f, 2));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 0);
        var l = PoliticsUi.DisplayLabel(label, 10, PoliticsUi.ParchmentMuted);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        valueLbl = PoliticsUi.DisplayLabel("%50", 17, PoliticsUi.GoldBright);
        valueLbl.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(l);
        col.AddChild(valueLbl);
        p.AddChild(col);
        return p;
    }

    private Control BuildTabBar()
    {
        var bar = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var style = new StyleBoxFlat
        {
            BgColor = PoliticsUi.EspressoPanel,
            BorderColor = PoliticsUi.BronzeSoft,
            BorderWidthBottom = 1,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 0f
        };
        bar.AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 6);

        for (int i = 0; i < Tabs.Length; i++)
        {
            var (tab, label) = Tabs[i];
            var btn = new Button
            {
                Text = label,
                CustomMinimumSize = new Vector2(138f, 38f),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            btn.AddThemeFontOverride("font", PoliticsUi.DisplayFont);
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.Pressed += () =>
            {
                _activeTab = tab;
                Refresh();
            };
            _tabBtns[i] = btn;
            row.AddChild(btn);
        }

        bar.AddChild(row);
        return bar;
    }

    private void StyleTabs()
    {
        for (int i = 0; i < Tabs.Length; i++)
        {
            bool active = Tabs[i].Tab == _activeTab;
            var style = new StyleBoxFlat
            {
                BgColor = active ? new Color("2a2019") : new Color(0f, 0f, 0f, 0f),
                BorderColor = active ? PoliticsUi.GoldBright : new Color(0f, 0f, 0f, 0f),
                BorderWidthBottom = active ? 3 : 0,
                ContentMarginLeft = 14f,
                ContentMarginRight = 14f,
                ContentMarginTop = 6f,
                ContentMarginBottom = 6f
            };
            _tabBtns[i].AddThemeStyleboxOverride("normal", style);
            _tabBtns[i].AddThemeStyleboxOverride("hover", style);
            _tabBtns[i].AddThemeStyleboxOverride("pressed", style);
            _tabBtns[i].AddThemeColorOverride("font_color", active ? PoliticsUi.GoldBright : PoliticsUi.ParchmentMuted);
            _tabBtns[i].AddThemeColorOverride("font_hover_color", PoliticsUi.Ivory);
        }
    }

    public void Toggle()
    {
        _panel.Visible = !_panel.Visible;
        if (_panel.Visible)
            Refresh();
    }

    public void NavigateTo(ModuleTab tab)
    {
        _activeTab = tab;
        _panel.Visible = true;
        Refresh();
    }

    public void Refresh()
    {
        if (!_panel.Visible) return;

        var st = _state();
        var c = st.Countries[st.PlayerCountryId];
        _ = _countryLore(c.DisplayName);
        _ = _getFlag;
        _ = _provinceColor;

        string regime = PoliticsUi.RegimeNameTr(c.Regime);
        _subtitle.Text = $"10 Ocak 1792 · {regime} · {c.DisplayName}";

        _legVal.Text = $"%{_uiState.Legitimacy}";
        _stabVal.Text = $"%{_uiState.Stability}";
        _authVal.Text = $"%{_uiState.Authority}";
        _toast.Text = _uiState.LastToast;

        StyleTabs();

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        switch (_activeTab)
        {
            case ModuleTab.Government:
                GovernmentTab.Build(_body, _uiState, Refresh);
                break;
            case ModuleTab.Overview:
                FactionsTab.Build(_body, _uiState, Refresh);
                break;
            case ModuleTab.Laws:
                LawsTab.Build(_body, _uiState, Refresh);
                break;
            case ModuleTab.Institutions:
                InstitutionsTab.Build(_body, _uiState, Refresh);
                break;
            case ModuleTab.Provinces:
                ProvincesTab.Build(_body, _uiState, Refresh);
                break;
            case ModuleTab.Decisions:
                DecisionsTab.Build(_body, _uiState, Refresh);
                break;
        }
    }
}
