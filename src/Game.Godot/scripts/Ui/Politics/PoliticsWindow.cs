using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Kenardan kenara tam ekran, diğer oyunlardan bağımsız Osmanlı Hükümet Unsurları ekranı:
/// Solda dikey bordo omurga, derin mat zümrüt yüzey, saten pirinç çizgiler ve klasik serif tipografi.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Government, Laws, Institutions }

    // --- Bağımsız Osmanlı Paleti (Zümrüt + Dikey Bordo Omurga + Saten Pirinç) ---
    public static readonly Color EmeraldCanvas = new("0f211e");
    public static readonly Color EmeraldRecess = new("0b1816");
    public static readonly Color EmeraldBand = new("162b27");
    public static readonly Color BurgundySpine = new("421a21");
    public static readonly Color SatinBrass = new("bfa062");
    public static readonly Color BrassHair = new(0.749f, 0.627f, 0.384f, 0.48f);
    public static readonly Color BrassFaint = new(0.749f, 0.627f, 0.384f, 0.24f);
    public static readonly Color IvoryText = new("f2ead8");
    public static readonly Color MutedBrass = new("b3a17e");

    private static Font? _serifFont;

    /// <summary>Windows ve Linux sistemlerde sıfır ek dosya ile çalışan klasik serif yazı tipi.</summary>
    public static Font SerifFont => _serifFont ??= new SystemFont
    {
        FontNames = new[] { "Georgia", "Palatino Linotype", "Times New Roman", "Liberation Serif", "DejaVu Serif" },
        FontWeight = 400,
        Antialiasing = TextServer.FontAntialiasing.Gray
    };

    public static Label SerifLabel(string text, int size, Color color)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", SerifFont);
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        return lbl;
    }

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

    private Panel _panel = null!;
    private Label _countrySubtitle = null!;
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
            Visible = false,
            ZIndex = 50
        };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = EmeraldCanvas });

        var rootRow = new HBoxContainer();
        rootRow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        rootRow.AddThemeConstantOverride("separation", 0);

        // --- Sol Dikey Bordo Omurga ---
        rootRow.AddChild(BuildBurgundySpine());

        // --- Ana Zümrüt Alan ---
        var mainWrap = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        // İnce saten pirinç dış çerçeve çizgisi (sağ-üst / sağ-alt köşe çentikli)
        var frameLine = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        frameLine.AnchorLeft = 0f;
        frameLine.AnchorTop = 0f;
        frameLine.AnchorRight = 1f;
        frameLine.AnchorBottom = 1f;
        frameLine.OffsetLeft = 6f;
        frameLine.OffsetTop = 14f;
        frameLine.OffsetRight = -16f;
        frameLine.OffsetBottom = -14f;
        var frameStyle = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0f),
            BorderColor = new Color(SatinBrass.R, SatinBrass.G, SatinBrass.B, 0.72f),
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderWidthLeft = 1
        };
        frameLine.AddThemeStyleboxOverride("panel", frameStyle);
        mainWrap.AddChild(frameLine);
        // Sol bordo omurganın bitişiğinde kesintisiz çift dikey pirinç çizgi
        mainWrap.AddChild(new ColorRect
        {
            Color = SatinBrass,
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetRight = 2f,
            OffsetTop = 0f,
            OffsetBottom = 0f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        mainWrap.AddChild(new ColorRect
        {
            Color = new Color(SatinBrass.R, SatinBrass.G, SatinBrass.B, 0.72f),
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 6f,
            OffsetRight = 7f,
            OffsetTop = 14f,
            OffsetBottom = -14f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        var rightEdge = new ColorRect
        {
            Color = new Color(SatinBrass.R, SatinBrass.G, SatinBrass.B, 0.72f),
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = -17f,
            OffsetRight = -16f,
            OffsetTop = 14f,
            OffsetBottom = -14f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        mainWrap.AddChild(rightEdge);

        var pad = new MarginContainer();
        pad.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        pad.AddThemeConstantOverride("margin_left", 48);
        pad.AddThemeConstantOverride("margin_right", 44);
        pad.AddThemeConstantOverride("margin_top", 38);
        pad.AddThemeConstantOverride("margin_bottom", 30);

        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        col.AddThemeConstantOverride("separation", 0);

        // --- Sade Tipografik Üst Başlık (Serif) ---
        var headerWrap = new MarginContainer();
        headerWrap.AddThemeConstantOverride("margin_bottom", 18);

        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddThemeConstantOverride("separation", 16);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 4);
        titleCol.AddChild(SerifLabel("Hükümet Unsurları", 34, IvoryText));

        _countrySubtitle = PoliticsUi.Text("", 11, MutedBrass);
        titleCol.AddChild(_countrySubtitle);

        var closeBtn = new Button
        {
            Text = "✕",
            CustomMinimumSize = new Vector2(36f, 36f),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = "Kapat"
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 15);
        closeBtn.AddThemeStyleboxOverride("normal", PoliticsUi.Box(new Color(0f, 0f, 0f, 0.14f), BrassHair, 1, 0f, 0));
        closeBtn.AddThemeStyleboxOverride("hover", PoliticsUi.Box(new Color(0.26f, 0.10f, 0.13f, 0.65f), SatinBrass, 1, 0f, 0));
        closeBtn.AddThemeStyleboxOverride("pressed", PoliticsUi.Box(BurgundySpine, SatinBrass, 1, 0f, 0));
        closeBtn.AddThemeColorOverride("font_color", MutedBrass);
        closeBtn.AddThemeColorOverride("font_hover_color", IvoryText);
        closeBtn.Pressed += () => _panel.Visible = false;

        header.AddChild(titleCol);
        header.AddChild(closeBtn);
        headerWrap.AddChild(header);
        col.AddChild(headerWrap);

        // Başlık altı tek ince saten pirinç çizgi (DÎVÂN-I HÜMÂYÛN şeridi doğrudan altına oturur)
        col.AddChild(new ColorRect
        {
            Color = BrassHair,
            CustomMinimumSize = new Vector2(0f, 1f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        // --- Ana Gövde (üst boşluk yok, Dîvân şeridi çizgiye yapışık durur) ---
        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        col.AddChild(_body);

        pad.AddChild(col);
        mainWrap.AddChild(pad);
        rootRow.AddChild(mainWrap);
        _panel.AddChild(rootRow);

        return _panel;
    }

    private static Control BuildBurgundySpine()
    {
        var spine = new PanelContainer
        {
            CustomMinimumSize = new Vector2(54f, 0f),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var spineStyle = new StyleBoxFlat
        {
            BgColor = BurgundySpine,
            BorderColor = SatinBrass,
            BorderWidthRight = 2
        };
        spine.AddThemeStyleboxOverride("panel", spineStyle);

        var center = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        center.AddThemeConstantOverride("separation", 104);

        var dotTop = PoliticsUi.Text("•", 14, new Color(0.75f, 0.63f, 0.38f, 0.62f));
        dotTop.HorizontalAlignment = HorizontalAlignment.Center;
        var diamond = PoliticsUi.Text("◆", 15, SatinBrass);
        diamond.HorizontalAlignment = HorizontalAlignment.Center;
        var dotBot = PoliticsUi.Text("•", 14, new Color(0.75f, 0.63f, 0.38f, 0.62f));
        dotBot.HorizontalAlignment = HorizontalAlignment.Center;

        center.AddChild(dotTop);
        center.AddChild(diamond);
        center.AddChild(dotBot);
        spine.AddChild(center);

        return spine;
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
        _ = st.ProvincesOf(playerId).FirstOrDefault()?.Pid ?? -1;
        _ = _getFlag;
        _ = _provinceColor;

        _countrySubtitle.Text = $"{c.DisplayName.ToUpperInvariant()}  •  OCAK 1792";

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        var (loreLeaders, _) = _countryLore(c.DisplayName);
        OverviewModule.Build(_body, c, loreLeaders);
    }
}
