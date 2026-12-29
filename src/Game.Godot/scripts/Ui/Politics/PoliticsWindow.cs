using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Victoria 3 tarzı büyük, tamamen modüler Hükümet ve Siyaset penceresi.
/// Her sekme kendi bağımsız modül sınıfına ayrılmıştır.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Cabinet, Laws, InterestGroups }

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

    private readonly LawsModule _laws = new();
    private readonly InterestGroupsModule _interestGroups = new();

    private PanelContainer _panel = null!;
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
        _panel = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 60f,
            OffsetRight = -32f,
            OffsetTop = 64f,
            OffsetBottom = -42f,
            Visible = false
        };
        _panel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.BgWindow, PoliticsUi.BorderGold, 2, 18f, 6));

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 10);

        // --- Üst Başlık ---
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 14);
        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(66f, 44f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var titles = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        _title = PoliticsUi.Text("", 22, PoliticsUi.Gold, wrap: true);
        _subtitle = PoliticsUi.Text("Hükümet ve Siyaset", 13, PoliticsUi.Muted);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);
        header.AddChild(_flag);
        header.AddChild(titles);
        header.AddChild(PoliticsUi.Btn(" ✕  Kapat ", () => _panel.Visible = false, 13));
        root.AddChild(header);

        // --- Modül Sekme Şeridi ---
        var tabBar = new HBoxContainer();
        tabBar.AddThemeConstantOverride("separation", 6);
        string[] labels = { "Genel Bakış", "Kabine ve Kurumlar", "Yasalar ve Reformlar", "Çıkar Grupları" };
        for (int i = 0; i < labels.Length; i++)
        {
            var tab = (ModuleTab)i;
            var btn = PoliticsUi.Btn(labels[i], () =>
            {
                _activeTab = tab;
                Refresh();
            }, 13);
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _tabButtons[i] = btn;
            tabBar.AddChild(btn);
        }
        root.AddChild(tabBar);
        root.AddChild(PoliticsUi.Divider());

        // --- Kaydırılabilir Modül Alanı ---
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_body);
        root.AddChild(scroll);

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
        _subtitle.Text = $"Hükümet ve Siyaset  •  {PoliticsUi.RegimeNameTr(c.Regime)}";

        string[] labels = { "Genel Bakış", "Kabine ve Kurumlar", "Yasalar ve Reformlar", "Çıkar Grupları" };
        for (int i = 0; i < _tabButtons.Length; i++)
        {
            bool active = i == (int)_activeTab;
            var normBg = active ? new Color(0.28f, 0.24f, 0.12f, 0.98f) : new Color(0.10f, 0.17f, 0.148f, 0.96f);
            var normBd = active ? PoliticsUi.Gold : PoliticsUi.BorderSoft;
            _tabButtons[i].Text = labels[i];
            _tabButtons[i].AddThemeStyleboxOverride("normal", PoliticsUi.Box(normBg, normBd, 1, 6f));
            _tabButtons[i].AddThemeColorOverride("font_color", active ? PoliticsUi.Gold : PoliticsUi.Ink);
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
