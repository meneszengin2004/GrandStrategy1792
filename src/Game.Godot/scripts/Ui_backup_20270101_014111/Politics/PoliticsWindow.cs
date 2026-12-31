using System;
using System.Globalization;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Evrensel 6 sekmeli YÖNETİM ekranı:
/// Ortak Ferman &amp; Kartografi teması — parşömen döşemesi, pusula filigranı,
/// İznik çini mavisi başlık, pirinç süslemeler ve canlı 3B III. Selim vitrini.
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

    private static readonly CultureInfo Turkish = new("tr-TR");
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

    private static readonly (ModuleTab Tab, string Label, string? IconSlug)[] Tabs =
    {
        (ModuleTab.Government,   "HÜKÜMET",   "tab_cabinet"),
        (ModuleTab.Overview,     "ZÜMRELER",  "tab_groups"),
        (ModuleTab.Laws,         "KANUNLAR",  "tab_laws"),
        (ModuleTab.Institutions, "KURUMLAR",  "tab_overview"),
        (ModuleTab.Provinces,    "TAŞRA",     null),
        (ModuleTab.Decisions,    "KARARLAR",  null),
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
        _panel = new Panel
        {
            Visible = false,
            ZIndex = 50,
            Theme = FermanTheme.GetSharedTheme()
        };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.AddThemeStyleboxOverride("panel", FermanTheme.Box(FermanTheme.ParchmentBase, FermanTheme.IznikCobalt, 3, 0f, 0));

        // Parşömen döşeme + pusula filigranı arka plan katmanı
        _panel.AddChild(FermanTheme.BuildParchmentBackdrop(withCompass: true, compassAlpha: 0.16f, compassScale: 0.88f));

        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);

        // --- Üst İznik Mavisi Başlık Bandı ---
        root.AddChild(BuildHeader());

        // --- Başlık Süs Çizgisi ---
        root.AddChild(FermanTheme.Flourish(12f));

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
        pad.AddThemeConstantOverride("margin_top", 10);
        pad.AddThemeConstantOverride("margin_bottom", 8);

        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _body.AddThemeConstantOverride("separation", 8);
        pad.AddChild(_body);
        root.AddChild(pad);

        // --- Alt Durum Bildirimi ---
        _toast = FermanTheme.BodyLabel("", 14, FermanTheme.SealCrimson, bold: true, italic: true);
        _toast.HorizontalAlignment = HorizontalAlignment.Center;
        _toast.CustomMinimumSize = new Vector2(0f, 22f);
        root.AddChild(_toast);

        _panel.AddChild(root);
        return _panel;
    }

    private Control BuildHeader()
    {
        var bar = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var style = new StyleBoxFlat
        {
            BgColor = FermanTheme.IznikNavy,
            BorderColor = FermanTheme.GoldBright,
            BorderWidthBottom = 2,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        };
        bar.AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 14);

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

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 1);
        titleCol.AddChild(FermanTheme.DisplayLabel("DÎVÂN VE YÖNETİM", 24, FermanTheme.InkOnDark, shadow: true));
        _subtitle = FermanTheme.BodyLabel("Mutlak Monarşi", 14, FermanTheme.GoldLight);
        titleCol.AddChild(_subtitle);
        row.AddChild(titleCol);

        // 3 Parşömen & Pirinç KPI Mühür Kartı
        row.AddChild(MakeKpi("MEŞRUİYET", out _legVal));
        row.AddChild(MakeKpi("İSTİKRAR", out _stabVal));
        row.AddChild(MakeKpi("OTORİTE", out _authVal));

        var closeBtn = FermanTheme.StyledButton("✕", () => _panel.Visible = false, danger: true, size: 14);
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
        p.AddThemeStyleboxOverride("panel", FermanTheme.Box(FermanTheme.ParchmentBase, FermanTheme.GoldBright, 1, 6f, 2));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 0);
        var l = FermanTheme.DisplayLabel(label, 10, FermanTheme.InkMuted);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        valueLbl = FermanTheme.DisplayLabel("%50", 17, FermanTheme.IznikNavy);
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
            BgColor = new Color(0.922f, 0.878f, 0.780f, 0.88f),
            BorderColor = FermanTheme.BrassSoft,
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
            var (tab, label, iconSlug) = Tabs[i];
            var btn = new Button
            {
                Text = label,
                CustomMinimumSize = new Vector2(142f, 38f),
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            if (!string.IsNullOrEmpty(iconSlug))
            {
                var icon = FermanTheme.TabIcon(iconSlug);
                if (icon != null)
                {
                    btn.Icon = icon;
                    btn.ExpandIcon = false;
                }
            }
            btn.AddThemeFontOverride("font", FermanTheme.DisplayFont);
            btn.AddThemeFontSizeOverride("font_size", 12);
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
                BgColor = active ? FermanTheme.IznikNavy : new Color(0f, 0f, 0f, 0f),
                BorderColor = active ? FermanTheme.GoldBright : new Color(0f, 0f, 0f, 0f),
                BorderWidthBottom = active ? 3 : 0,
                ContentMarginLeft = 12f,
                ContentMarginRight = 12f,
                ContentMarginTop = 6f,
                ContentMarginBottom = 6f
            };
            _tabBtns[i].AddThemeStyleboxOverride("normal", style);
            _tabBtns[i].AddThemeStyleboxOverride("hover", style);
            _tabBtns[i].AddThemeStyleboxOverride("pressed", style);
            _tabBtns[i].AddThemeColorOverride("font_color", active ? FermanTheme.GoldLight : FermanTheme.InkBody);
            _tabBtns[i].AddThemeColorOverride("font_hover_color", active ? FermanTheme.InkOnDark : FermanTheme.IznikCobalt);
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
        string dateText = st.CurrentDate.ToCalendarDate().ToString("d MMMM yyyy", Turkish);
        _subtitle.Text = $"{dateText} · {regime} · {c.DisplayName}";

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
