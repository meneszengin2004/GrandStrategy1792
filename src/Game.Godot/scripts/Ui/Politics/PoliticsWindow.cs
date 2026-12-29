using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Sade ve özgün Hükümet ve Siyaset penceresi.
/// Birinci başlık "Hükümet Unsurları": şimdilik yalnızca Padişah ve Sadrazam portreleri.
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
            Visible = false,
            ClipChildren = CanvasItem.ClipChildrenMode.AndDraw
        };
        _panel.AddThemeStyleboxOverride("panel", PoliticsUi.Box(new Color(0.068f, 0.114f, 0.106f, 0.97f), PoliticsUi.Brass, 2, 0f, 6, shadow: 10));

        var pad = new MarginContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f
        };
        pad.AddThemeConstantOverride("margin_left", 24);
        pad.AddThemeConstantOverride("margin_right", 24);
        pad.AddThemeConstantOverride("margin_top", 18);
        pad.AddThemeConstantOverride("margin_bottom", 20);

        var root = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 14);

        // --- Üst Başlık: Bayrak + Ülke Adı + "Hükümet Unsurları" + Kapat ---
        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddThemeConstantOverride("separation", 14);

        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(64f, 42f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        titleCol.AddThemeConstantOverride("separation", 2);
        titleCol.AddChild(PoliticsUi.Text("Hükümet Unsurları", 22, PoliticsUi.Gold, shadow: true));
        _countryTitle = PoliticsUi.Text("", 12, PoliticsUi.Muted);
        titleCol.AddChild(_countryTitle);

        var closeBtn = new Button
        {
            Text = "✕  Kapat",
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 12);
        closeBtn.AddThemeStyleboxOverride("normal", PoliticsUi.Box(new Color(0.10f, 0.16f, 0.15f, 0.96f), PoliticsUi.BrassSoft, 1, 8f, 4));
        closeBtn.AddThemeStyleboxOverride("hover", PoliticsUi.Box(new Color(0.16f, 0.24f, 0.22f, 0.98f), PoliticsUi.Gold, 1, 8f, 4));
        closeBtn.AddThemeColorOverride("font_color", PoliticsUi.Ink);
        closeBtn.AddThemeColorOverride("font_hover_color", PoliticsUi.Gold);
        closeBtn.Pressed += () => _panel.Visible = false;

        header.AddChild(_flag);
        header.AddChild(titleCol);
        header.AddChild(closeBtn);
        root.AddChild(header);
        root.AddChild(PoliticsUi.Divider());

        // --- İçerik Alanı (yalnızca Hükümet Unsurları) ---
        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        _body.AddThemeConstantOverride("separation", 16);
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
