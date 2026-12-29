using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Tam ekran Osmanlı Hükümet ve Siyaset penceresi.
/// Birinci başlık "Hükümet Unsurları": Padişah ve Sadrazam portreleri sol sütunda yer alır,
/// sağ alan ileride eklenecek yeni bölümler için temiz bırakılır.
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
    private Label _footerRegime = null!;
    private Control _body = null!;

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

        var shellStyle = new StyleBoxFlat
        {
            BgColor = PoliticsUi.BgWindow,
            BorderColor = PoliticsUi.Brass,
            ShadowColor = new Color(0f, 0f, 0f, 0.55f),
            ShadowSize = 14,
            ShadowOffset = new Vector2(0f, 4f)
        };
        shellStyle.SetBorderWidthAll(2);
        shellStyle.SetCornerRadiusAll(5);
        _panel.AddThemeStyleboxOverride("panel", shellStyle);

        // Koyu zümrüt brokar doku katmanı (ClipChildren kullanılmadığı için tüm içerik %100 parlak görünür)
        var bgTex = PoliticsUi.VelvetBackground(0.55f);
        if (bgTex != null)
            _panel.AddChild(bgTex);

        var root = new VBoxContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        root.AddThemeConstantOverride("separation", 0);

        // --- Üst Başlık Bandı ---
        var headerBand = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var hdrStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.042f, 0.074f, 0.068f, 0.96f),
            BorderColor = PoliticsUi.BrassSoft,
            BorderWidthBottom = 1,
            ContentMarginLeft = 22f,
            ContentMarginRight = 18f,
            ContentMarginTop = 14f,
            ContentMarginBottom = 12f
        };
        headerBand.AddThemeStyleboxOverride("panel", hdrStyle);

        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddThemeConstantOverride("separation", 14);

        var flagFrame = new PanelContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        flagFrame.AddThemeStyleboxOverride("panel", PoliticsUi.Box(
            new Color(0.04f, 0.06f, 0.055f, 1f),
            PoliticsUi.BrassSoft,
            borderW: 1, margin: 2f, radius: 2, shadow: 3));

        _flag = new TextureRect
        {
            CustomMinimumSize = new Vector2(60f, 40f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        flagFrame.AddChild(_flag);

        var titleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        titleCol.AddThemeConstantOverride("separation", 2);
        titleCol.AddChild(PoliticsUi.Text("Hükümet Unsurları", 22, PoliticsUi.Gold, shadow: true));
        _countryTitle = PoliticsUi.Text("", 12, PoliticsUi.Muted);
        titleCol.AddChild(_countryTitle);

        var closeBtn = new Button
        {
            Text = "✕",
            CustomMinimumSize = new Vector2(34f, 34f),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = "Kapat"
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 14);
        closeBtn.AddThemeStyleboxOverride("normal", PoliticsUi.Box(new Color(0.085f, 0.135f, 0.125f, 0.94f), PoliticsUi.BrassSoft, 1, 0f, 4));
        closeBtn.AddThemeStyleboxOverride("hover", PoliticsUi.Box(new Color(0.16f, 0.23f, 0.21f, 0.98f), PoliticsUi.Gold, 1, 0f, 4));
        closeBtn.AddThemeStyleboxOverride("pressed", PoliticsUi.Box(new Color(0.12f, 0.18f, 0.16f, 0.98f), PoliticsUi.Gold, 1, 0f, 4));
        closeBtn.AddThemeColorOverride("font_color", PoliticsUi.Muted);
        closeBtn.AddThemeColorOverride("font_hover_color", PoliticsUi.Gold);
        closeBtn.Pressed += () => _panel.Visible = false;

        header.AddChild(flagFrame);
        header.AddChild(titleCol);
        header.AddChild(closeBtn);
        headerBand.AddChild(header);
        root.AddChild(headerBand);

        // --- Ana Tam Ekran İçerik Alanı ---
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };

        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 24);
        pad.AddThemeConstantOverride("margin_right", 24);
        pad.AddThemeConstantOverride("margin_top", 20);
        pad.AddThemeConstantOverride("margin_bottom", 20);

        var body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 12);
        _body = body;

        pad.AddChild(body);
        scroll.AddChild(pad);
        root.AddChild(scroll);

        // --- İnce Alt Şerit ---
        var footerBand = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var ftrStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.042f, 0.072f, 0.066f, 0.94f),
            BorderColor = PoliticsUi.BrassSoft,
            BorderWidthTop = 1,
            ContentMarginLeft = 22f,
            ContentMarginRight = 22f,
            ContentMarginTop = 7f,
            ContentMarginBottom = 7f
        };
        footerBand.AddThemeStyleboxOverride("panel", ftrStyle);

        _footerRegime = PoliticsUi.Text("", 11, PoliticsUi.MutedDim);
        _footerRegime.HorizontalAlignment = HorizontalAlignment.Left;
        footerBand.AddChild(_footerRegime);
        root.AddChild(footerBand);

        _panel.AddChild(root);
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
        _footerRegime.Text = c.Tag == "OTT"
            ? $"Dîvân-ı Hümâyûn  •  {PoliticsUi.RegimeNameTr(c.Regime)}"
            : PoliticsUi.RegimeNameTr(c.Regime);

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        var (loreLeaders, _) = _countryLore(c.DisplayName);
        OverviewModule.Build((VBoxContainer)_body, c, loreLeaders);
    }
}
