using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Victoria 3 / 1792 İmparatorluk Sicili tarzı büyük, tamamen modüler Hükümet ve Siyaset penceresi.
/// Brokar kadife arka plan, antik pirinç çerçeve ve ikonlu sekme şeridi içerir.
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
            OffsetRight = -30f,
            OffsetTop = 58f,
            OffsetBottom = -38f,
            Visible = false,
            ClipChildren = CanvasItem.ClipChildrenMode.AndDraw
        };
        _panel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.BgWindow, PoliticsUi.BorderGold, 2, 0f, 8, shadow: 10));

        // Tiled zümrüt brokar arka plan dokusu (kenardan kenara)
        var bgTile = new TextureRect
        {
            Texture = PoliticsUi.LoadTex("panel_bg_velvet.png"),
            StretchMode = TextureRect.StretchModeEnum.Tile,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _panel.AddChild(bgTile);

        var pad = new MarginContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        pad.AddThemeConstantOverride("margin_left", 20);
        pad.AddThemeConstantOverride("margin_right", 20);
        pad.AddThemeConstantOverride("margin_top", 16);
        pad.AddThemeConstantOverride("margin_bottom", 14);

        var root = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 10);

        // --- Üst İmparatorluk Başlık Şeridi ---
        var headerBand = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        headerBand.AddThemeStyleboxOverride("panel", PoliticsUi.CardBox(PoliticsUi.BgHeaderBand, null, 14f, 10f));

        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddThemeConstantOverride("separation", 14);

        // Pirinç çerçeveli bayrak
        var flagFrame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        flagFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(new Color(0.02f, 0.04f, 0.03f, 0.9f), PoliticsUi.BorderGold, 2, 2f, 3, shadow: 4));
        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(78f, 52f),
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
        titles.AddThemeConstantOverride("separation", 2);
        _title = PoliticsUi.Text("", 25, PoliticsUi.Gold, wrap: true, shadow: true);
        _subtitle = PoliticsUi.Text("Hükümet ve Siyaset", 12, PoliticsUi.Muted);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);

        var yearBadge = PoliticsUi.Badge("OCAK 1792", PoliticsUi.Gold);

        header.AddChild(flagFrame);
        header.AddChild(titles);
        header.AddChild(yearBadge);
        var closeBtn = PoliticsUi.Btn("✕  Kapat", () => _panel.Visible = false, 12);
        closeBtn.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        header.AddChild(closeBtn);
        headerBand.AddChild(header);
        root.AddChild(headerBand);

        // --- Victoria 3 Tarzı Çökük İkonlu Sekme Çubuğu ---
        var tabTrough = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tabTrough.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.BgRecessed, PoliticsUi.BorderSoft, 1, 4f, 5));
        var tabBar = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tabBar.AddThemeConstantOverride("separation", 5);
        for (int i = 0; i < Tabs.Length; i++)
        {
            var tab = (ModuleTab)i;
            var btn = PoliticsUi.Btn(Tabs[i].Label, () =>
            {
                _activeTab = tab;
                Refresh();
            }, 13, iconFile: Tabs[i].IconFile);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            btn.CustomMinimumSize = new Vector2(0f, 38f);
            _tabButtons[i] = btn;
            tabBar.AddChild(btn);
        }
        tabTrough.AddChild(tabBar);
        root.AddChild(tabTrough);

        // --- Kaydırılabilir Modül Alanı ---
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_body);
        root.AddChild(scroll);

        pad.AddChild(root);
        _panel.AddChild(pad);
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

        for (int i = 0; i < _tabButtons.Length; i++)
        {
            bool active = i == (int)_activeTab;
            var style = new StyleBoxFlat
            {
                BgColor = active ? new Color(0.28f, 0.22f, 0.10f, 0.98f) : new Color(0.06f, 0.115f, 0.102f, 0.85f),
                BorderColor = active ? PoliticsUi.Gold : new Color(0.42f, 0.34f, 0.19f, 0.35f),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = active ? 2 : 1,
                BorderWidthBottom = active ? 3 : 1,
                ContentMarginLeft = 10f,
                ContentMarginRight = 10f,
                ContentMarginTop = 7f,
                ContentMarginBottom = 7f
            };
            style.SetCornerRadiusAll(4);
            _tabButtons[i].AddThemeStyleboxOverride("normal", style);
            _tabButtons[i].AddThemeColorOverride("font_color", active ? PoliticsUi.Gold : PoliticsUi.Muted);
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
