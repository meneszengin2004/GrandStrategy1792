using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Ferman ve Tezhip tarzında tam ekran Hükümet Unsurları penceresi:
/// Sıcak antika parşömen zemin, İznik laciverti + altın varak çift çerçeve,
/// solda kemerli portreler, sağda pusula gülü filigranlı boş modül alanı.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Government, Laws, Institutions }

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

    private Panel _panel = null!;
    private TextureRect _flag = null!;
    private Label _countryTitle = null!;
    private VBoxContainer _body = null!;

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
            OffsetLeft = 64f,
            OffsetRight = -38f,
            OffsetTop = 64f,
            OffsetBottom = -42f,
            Visible = false
        };

        var outerStyle = new StyleBoxFlat
        {
            BgColor = PoliticsUi.FermanBg,
            BorderColor = PoliticsUi.IznikBlue,
            ShadowColor = new Color(0f, 0f, 0f, 0.42f),
            ShadowSize = 14,
            ShadowOffset = new Vector2(0f, 4f)
        };
        outerStyle.SetBorderWidthAll(3);
        outerStyle.SetCornerRadiusAll(2);
        _panel.AddThemeStyleboxOverride("panel", outerStyle);

        // Sıcak antika parşömen dokusu
        var bgTex = PoliticsUi.ParchmentBackground();
        if (bgTex != null)
            _panel.AddChild(bgTex);

        // İç altın varak çerçeve çizgisi
        var innerFrame = new Panel
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 6f,
            OffsetTop = 6f,
            OffsetRight = -6f,
            OffsetBottom = -6f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var innerStyle = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0f),
            BorderColor = PoliticsUi.GoldLeaf
        };
        innerStyle.SetBorderWidthAll(2);
        innerFrame.AddThemeStyleboxOverride("panel", innerStyle);
        _panel.AddChild(innerFrame);

        var pad = new MarginContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        pad.AddThemeConstantOverride("margin_left", 36);
        pad.AddThemeConstantOverride("margin_right", 36);
        pad.AddThemeConstantOverride("margin_top", 24);
        pad.AddThemeConstantOverride("margin_bottom", 26);

        var root = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 18);

        // --- Başlık Alanı ---
        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddThemeConstantOverride("separation", 14);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 4);

        var titleLbl = PoliticsUi.Text("HÜKÜMET UNSURLARI", 28, PoliticsUi.FermanInk);
        titleCol.AddChild(titleLbl);

        var flourishTex = PoliticsUi.LoadFermanTex("header_flourish.png");
        if (flourishTex != null)
        {
            titleCol.AddChild(new TextureRect
            {
                Texture = flourishTex,
                CustomMinimumSize = new Vector2(360f, 16f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }

        var subRow = new HBoxContainer();
        subRow.AddThemeConstantOverride("separation", 10);

        var flagFrame = new PanelContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        flagFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
            PoliticsUi.FermanBg, PoliticsUi.GoldLeaf, borderW: 1, margin: 1f, radius: 1));

        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(38f, 25f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        flagFrame.AddChild(_flag);

        _countryTitle = PoliticsUi.Text("", 13, PoliticsUi.FermanMuted);
        _countryTitle.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        subRow.AddChild(flagFrame);
        subRow.AddChild(_countryTitle);
        titleCol.AddChild(subRow);

        var closeBtn = new Button
        {
            Text = "✕",
            CustomMinimumSize = new Vector2(34f, 34f),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            TooltipText = "Kapat"
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 15);
        closeBtn.AddThemeStyleboxOverride("normal", PoliticsUi.Box(PoliticsUi.FermanPaperSoft, PoliticsUi.GoldLeaf, 1, 0f, 2));
        closeBtn.AddThemeStyleboxOverride("hover", PoliticsUi.Box(new Color("e8dcc2"), PoliticsUi.IznikBlue, 1, 0f, 2));
        closeBtn.AddThemeStyleboxOverride("pressed", PoliticsUi.Box(new Color("ded0b2"), PoliticsUi.IznikBlue, 1, 0f, 2));
        closeBtn.AddThemeColorOverride("font_color", PoliticsUi.FermanInk);
        closeBtn.AddThemeColorOverride("font_hover_color", PoliticsUi.IznikBlue);
        closeBtn.Pressed += () => _panel.Visible = false;

        header.AddChild(titleCol);
        header.AddChild(closeBtn);
        root.AddChild(header);

        // --- Ana Gövde ---
        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddChild(_body);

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

    public void NavigateTo(ModuleTab _)
    {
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
        _countryTitle.Text = $"{c.DisplayName}  •  Ocak 1792";

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        var (loreLeaders, _) = _countryLore(c.DisplayName);
        OverviewModule.Build(_body, c, loreLeaders);
    }
}
