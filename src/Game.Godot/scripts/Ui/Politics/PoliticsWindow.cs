using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Victoria 3 birebir Siyaset Penceresi:
/// Koyu çam yeşili dış çerçeve + bitişik dosya-sekme çubuğu + sıcak krem parşömen içerik sayfası.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Cabinet, Laws, InterestGroups }

    private static readonly (string Label, string IconFile)[] Tabs =
    {
        ("  Genel Bakış", "tab_overview.png"),
        ("  Kabine ve Kurumlar", "tab_cabinet.png"),
        ("  Yasalar ve Reformlar", "tab_laws.png"),
        ("  Çıkar Grupları", "tab_groups.png")
    };

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

    private readonly LawsModule _laws = new();
    private readonly InterestGroupsModule _interestGroups = new();

    private Panel _panel = null!;
    private TextureRect _flag = null!;
    private Label _title = null!, _subtitle = null!;
    private VBoxContainer _body = null!;
    private readonly Button[] _tabButtons = new Button[4];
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
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 58f,
            OffsetRight = -32f,
            OffsetTop = 58f,
            OffsetBottom = -38f,
            Visible = false,
            ClipChildren = CanvasItem.ClipChildrenMode.AndDraw
        };
        _panel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.ChromeDark, PoliticsUi.ChromeBorder, 2, 0f, 6, shadow: 10));

        var root = new VBoxContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        root.AddThemeConstantOverride("separation", 0);

        // --- Victoria 3 Koyu Çam Yeşili Üst Başlık ---
        var hdrPanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hdrBox = new StyleBoxFlat
        {
            BgColor = PoliticsUi.ChromeDark,
            BorderColor = new Color(0.66f, 0.55f, 0.33f, 0.35f),
            BorderWidthBottom = 1,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 12f,
            ContentMarginBottom = 10f
        };
        hdrPanel.AddThemeStyleboxOverride("panel", hdrBox);

        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddThemeConstantOverride("separation", 14);

        var flagFrame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        flagFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(new Color(0.06f, 0.10f, 0.09f, 1f), PoliticsUi.ChromeBorder, 1, 2f, 2, shadow: 3));
        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(68f, 46f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        flagFrame.AddChild(_flag);

        var titles = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        titles.AddThemeConstantOverride("separation", 1);
        _title = PoliticsUi.Text("", 24, PoliticsUi.ChromeText, wrap: true, shadow: true);
        _subtitle = PoliticsUi.Text("Hükümet ve Siyaset", 12, PoliticsUi.ChromeMuted);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);

        var closeBtn = PoliticsUi.ChromeBtn("✕  Kapat", () => _panel.Visible = false, 12);
        closeBtn.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        header.AddChild(flagFrame);
        header.AddChild(titles);
        header.AddChild(PoliticsUi.Badge("OCAK 1792", PoliticsUi.Gold));
        header.AddChild(closeBtn);
        hdrPanel.AddChild(header);
        root.AddChild(hdrPanel);

        // --- Victoria 3 Bitişik Dosya Sekme Şeridi (Aktif Sekme Parşömene Birleşir) ---
        var tabWrap = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var twBox = new StyleBoxFlat
        {
            BgColor = PoliticsUi.ChromeDark,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 8f,
            ContentMarginBottom = 0f
        };
        tabWrap.AddThemeStyleboxOverride("panel", twBox);
        var tabBar = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tabBar.AddThemeConstantOverride("separation", 4);
        for (int i = 0; i < Tabs.Length; i++)
        {
            var tab = (ModuleTab)i;
            var btn = new Button
            {
                Text = Tabs[i].Label,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 36f)
            };
            var icon = PoliticsUi.LoadTex(Tabs[i].IconFile);
            if (icon != null) btn.Icon = icon;
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.Pressed += () =>
            {
                _activeTab = tab;
                Refresh();
            };
            _tabButtons[i] = btn;
            tabBar.AddChild(btn);
        }
        tabWrap.AddChild(tabBar);
        root.AddChild(tabWrap);

        // --- Sıcak Krem Parşömen İçerik Sayfası ---
        var sheet = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        var sheetBox = new StyleBoxFlat
        {
            BgColor = PoliticsUi.Parchment,
            BorderColor = PoliticsUi.ChromeBorder,
            BorderWidthTop = 2,
            ContentMarginLeft = 18f,
            ContentMarginRight = 18f,
            ContentMarginTop = 14f,
            ContentMarginBottom = 14f
        };
        sheet.AddThemeStyleboxOverride("panel", sheetBox);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_body);
        sheet.AddChild(scroll);
        root.AddChild(sheet);

        _panel.AddChild(root);
        return _panel;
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
        int playerId = st.PlayerCountryId;
        var c = st.Countries[playerId];
        var homePid = st.ProvincesOf(playerId).FirstOrDefault()?.Pid ?? -1;
        var fallback = homePid >= 0 ? _provinceColor(homePid) : new Color("9e3430");

        _flag.Texture = _getFlag(c.Tag, fallback);
        _title.Text = c.DisplayName;
        _subtitle.Text = $"Hükümet ve Siyaset  •  {PoliticsUi.RegimeNameTr(c.Regime)}  •  {(c.IsSubject ? $"Bağlı Devlet ({st.Countries[c.OverlordId].DisplayName})" : "Bağımsız Egemen Devlet")}";

        // Dosya-sekme stili: aktif sekme parşömen rengiyle içeriğe birleşir
        for (int i = 0; i < _tabButtons.Length; i++)
        {
            bool active = i == (int)_activeTab;
            var s = new StyleBoxFlat
            {
                BgColor = active ? PoliticsUi.Parchment : PoliticsUi.ChromeMid,
                BorderColor = active ? PoliticsUi.ChromeBorder : new Color(0.66f, 0.55f, 0.33f, 0.35f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = active ? 2 : 1,
                BorderWidthBottom = 0,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                ContentMarginLeft = 12f,
                ContentMarginRight = 12f,
                ContentMarginTop = 7f,
                ContentMarginBottom = 7f
            };
            var hov = (StyleBoxFlat)s.Duplicate();
            if (!active) hov.BgColor = new Color(0.20f, 0.30f, 0.28f, 1f);
            _tabButtons[i].AddThemeStyleboxOverride("normal", s);
            _tabButtons[i].AddThemeStyleboxOverride("hover", hov);
            _tabButtons[i].AddThemeStyleboxOverride("pressed", s);
            _tabButtons[i].AddThemeColorOverride("font_color", active ? PoliticsUi.Ink : PoliticsUi.ChromeText);
            _tabButtons[i].AddThemeColorOverride("font_hover_color", active ? PoliticsUi.Ink : PoliticsUi.Gold);
        }

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        var (loreLeaders, note) = _countryLore(c.DisplayName);
        switch (_activeTab)
        {
            case ModuleTab.Overview:
                OverviewModule.Build(_body, st, c, loreLeaders, note, NavigateTo, _laws.ActiveAgenda);
                break;
            case ModuleTab.Cabinet:
                InstitutionsModule.Build(_body, c, loreLeaders);
                break;
            case ModuleTab.Laws:
                _laws.Build(_body, c, Refresh);
                break;
            case ModuleTab.InterestGroups:
                _interestGroups.Build(_body, c, Refresh);
                break;
        }
    }
}
