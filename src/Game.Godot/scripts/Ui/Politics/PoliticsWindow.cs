using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Victoria 3 SİYASET penceresi (Ekran Görüntüsü 113–115 ile birebir düzen):
/// Bordo kadife başlık bandı + 4 sekme (Genel Bakış | Hükümet | Kanunlar | Kurumlar) + koyu arduvaz gövde.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Government, Laws, Institutions }

    private static readonly string[] TabLabels = { "Genel Bakış", "Hükümet", "Kanunlar", "Kurumlar" };

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

    private readonly LawsModule _laws = new();
    private readonly InterestGroupsModule _government = new();

    private Panel _panel = null!;
    private TextureRect _flag = null!;
    private Label _countryMeta = null!;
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
            OffsetLeft = 56f,
            OffsetRight = -26f,
            OffsetTop = 56f,
            OffsetBottom = -34f,
            Visible = false,
            ClipChildren = CanvasItem.ClipChildrenMode.AndDraw
        };
        _panel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(PoliticsUi.BgWindow, PoliticsUi.Brass, 2, 0f, 5, shadow: 12));

        var root = new VBoxContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        root.AddThemeConstantOverride("separation", 0);

        // --- Victoria 3 Bordo Kadife Üst Başlık Bandı ("SİYASET") ---
        var topBanner = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var tbStyle = new StyleBoxFlat
        {
            BgColor = PoliticsUi.Burgundy,
            BorderColor = PoliticsUi.Brass,
            BorderWidthBottom = 2,
            ContentMarginLeft = 18f,
            ContentMarginRight = 14f,
            ContentMarginTop = 9f,
            ContentMarginBottom = 9f
        };
        topBanner.AddThemeStyleboxOverride("panel", tbStyle);

        var hBar = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hBar.AddThemeConstantOverride("separation", 12);

        // Sol: Bayrak + Ülke/Tarih bilgisi
        var leftMeta = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        leftMeta.AddThemeConstantOverride("separation", 10);
        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(48f, 32f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _countryMeta = PoliticsUi.Text("", 12, PoliticsUi.Gold, shadow: true);
        _countryMeta.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        leftMeta.AddChild(_flag);
        leftMeta.AddChild(_countryMeta);

        // Orta: Büyük "SİYASET" başlığı (Victoria 3)
        var centerTitle = PoliticsUi.Text("SİYASET", 24, PoliticsUi.Ink, shadow: true);
        centerTitle.HorizontalAlignment = HorizontalAlignment.Center;
        centerTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        // Sağ: Yuvarlak "×" kapatma düğmesi
        var rightWrap = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End };
        var closeBtn = new Button
        {
            Text = "✕",
            CustomMinimumSize = new Vector2(32f, 32f),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 14);
        closeBtn.AddThemeStyleboxOverride("normal", PoliticsUi.Box(PoliticsUi.BgWindow, PoliticsUi.Brass, 1, 0f, 16));
        closeBtn.AddThemeStyleboxOverride("hover", PoliticsUi.Box(PoliticsUi.BurgundyDark, PoliticsUi.Gold, 1, 0f, 16));
        closeBtn.AddThemeColorOverride("font_color", PoliticsUi.Gold);
        closeBtn.Pressed += () => _panel.Visible = false;
        rightWrap.AddChild(closeBtn);

        hBar.AddChild(leftMeta);
        hBar.AddChild(centerTitle);
        hBar.AddChild(rightWrap);
        topBanner.AddChild(hBar);
        root.AddChild(topBanner);

        // --- Victoria 3 Düz 4 Sekme Şeridi (Genel Bakış | Hükümet | Kanunlar | Kurumlar) ---
        var tabWrap = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var twStyle = new StyleBoxFlat
        {
            BgColor = PoliticsUi.BgTabIdle,
            BorderColor = PoliticsUi.BrassSoft,
            BorderWidthBottom = 1,
            ContentMarginLeft = 10f,
            ContentMarginRight = 10f,
            ContentMarginTop = 5f,
            ContentMarginBottom = 0f
        };
        tabWrap.AddThemeStyleboxOverride("panel", twStyle);
        var tabRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tabRow.AddThemeConstantOverride("separation", 3);

        for (int i = 0; i < TabLabels.Length; i++)
        {
            var tab = (ModuleTab)i;
            var btn = new Button
            {
                Text = TabLabels[i],
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 32f)
            };
            btn.AddThemeFontSizeOverride("font_size", 12);
            btn.Pressed += () =>
            {
                _activeTab = tab;
                Refresh();
            };
            _tabButtons[i] = btn;
            tabRow.AddChild(btn);
        }
        tabWrap.AddChild(tabRow);
        root.AddChild(tabWrap);

        // --- Kaydırılabilir İçerik Alanı ---
        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 14);
        pad.AddThemeConstantOverride("margin_right", 14);
        pad.AddThemeConstantOverride("margin_top", 12);
        pad.AddThemeConstantOverride("margin_bottom", 12);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_body);
        pad.AddChild(scroll);
        root.AddChild(pad);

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
        _countryMeta.Text = $"{c.DisplayName}  •  Ocak 1792";

        for (int i = 0; i < _tabButtons.Length; i++)
        {
            bool active = i == (int)_activeTab;
            var s = new StyleBoxFlat
            {
                BgColor = active ? PoliticsUi.BgTabActive : PoliticsUi.BgTabIdle,
                BorderColor = active ? PoliticsUi.Brass : PoliticsUi.LineSoft,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = active ? 2 : 1,
                BorderWidthBottom = 0,
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                ContentMarginLeft = 10f,
                ContentMarginRight = 10f,
                ContentMarginTop = 5f,
                ContentMarginBottom = 5f
            };
            var hov = (StyleBoxFlat)s.Duplicate();
            hov.BgColor = PoliticsUi.BgRowAlt;
            _tabButtons[i].AddThemeStyleboxOverride("normal", s);
            _tabButtons[i].AddThemeStyleboxOverride("hover", hov);
            _tabButtons[i].AddThemeStyleboxOverride("pressed", s);
            _tabButtons[i].AddThemeColorOverride("font_color", active ? PoliticsUi.Ink : PoliticsUi.Muted);
            _tabButtons[i].AddThemeColorOverride("font_hover_color", PoliticsUi.Gold);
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
                OverviewModule.Build(_body, st, c, loreLeaders, note, NavigateTo, _laws.ActiveAgenda, _government.GetGroupSummaries(c));
                break;
            case ModuleTab.Government:
                _government.Build(_body, c, loreLeaders, Refresh);
                break;
            case ModuleTab.Laws:
                _laws.Build(_body, c, Refresh);
                break;
            case ModuleTab.Institutions:
                InstitutionsModule.Build(_body, c, loreLeaders);
                break;
        }
    }
}
