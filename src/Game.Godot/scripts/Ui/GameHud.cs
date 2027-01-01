using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using GrandStrategy.GodotBridge;
using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Diplomacy;
using GrandStrategy.Sim.Core.Economy;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient;

/// <summary>Harita tarafının panele verdiği eyalet/devlet ek bilgileri.</summary>
public sealed record HudInfo(
    Func<int, string> DescribeTerrain,
    Func<string, (string Leaders, string Note)> CountryLore,
    Func<int, Color> ProvinceColor);

/// <summary>Sol üst ülke bayrağı, sağ üst tarih/hız rozeti, eyalet/devlet/diplomasi paneli ve haber akışı.</summary>
public partial class GameHud : CanvasLayer
{
    private enum Tab { Province, Country, Diplomacy }

    private static readonly CultureInfo Turkish = new("tr-TR");
    private static readonly Color Gold = FermanTheme.IznikNavy;
    private static readonly Color Ink = FermanTheme.InkDeep;
    private static readonly Color Muted = FermanTheme.InkMuted;
    private static readonly Color Green = FermanTheme.GoodText;
    private static readonly Color Bad = FermanTheme.BadText;

    private SimulationBridge _sim = null!;
    private HudInfo _info = null!;
    private Action _onChanged = () => { };

    // Sim.Core'daki aylık üretim birimi (MonthlyGdp) doğrudan 1:1 Dolar olarak gösterilir.
    // Tarihsel ölçeklendirme yapmak isterseniz bu katsayıyı değiştirin.
    private const double GdpToDollarRate = 1.0;

    private TextureButton _flagButton = null!;
    private ShaderMaterial? _flagMat;
    private Label _topCountry = null!;
    private Label _gdpValue = null!;
    private PanelContainer _gdpChip = null!;
    private Label _stabilityValue = null!;
    private ProgressBar _stabilityBar = null!;
    private PanelContainer _stabilityChip = null!;
    private Label _date = null!, _speed = null!;
    private Button _pauseButton = null!;
    private PanelContainer _panel = null!;
    private Label _title = null!, _subtitle = null!;
    private TextureRect _panelFlag = null!;
    private ColorRect _chip = null!;
    private readonly Dictionary<string, Texture2D> _flagCache = new();
    private VBoxContainer _body = null!;
    private readonly Button[] _tabs = new Button[3];

    private Tab _tab = Tab.Province;
    private int _pid = -1;
    private string _pendingConfirm = "";
    private string _feedback = "";
    private bool _dirty = true;
    private double _sinceRefresh;

    private SimState State => _sim.State;
    private int PlayerId => State.PlayerCountryId;

    /// <summary>Panelden yapılan seçim (komşu bağlantısı, kapatma) haritaya bildirilir; -1 = seçim yok.</summary>
    public event Action<int>? SelectionChanged;

    public void Setup(SimulationBridge sim, HudInfo info, Action onChanged)
    {
        _sim = sim;
        _info = info;
        _onChanged = onChanged;
        Layer = 3;
        BuildCornerHud();
        BuildPanel();
        Refresh();
    }

    public void SelectProvince(int pid)
    {
        _pid = State.Provinces.ContainsKey(pid) ? pid : -1;
        _pendingConfirm = "";
        _feedback = "";
        Refresh();
    }

    /// <summary>Gün ilerlediğinde çağrılır; yenileme tıklamaları bozmayacak sıklıkta yapılır.</summary>
    public void MarkDirty() => _dirty = true;

    public void TogglePause()
    {
        _sim.IsPaused = !_sim.IsPaused;
        RefreshTopBar();
    }

    public void ChangeSpeed(int delta)
    {
        _sim.SpeedLevel = System.Math.Clamp(_sim.SpeedLevel + delta, 1, 5);
        RefreshTopBar();
    }

    public override void _Process(double delta)
    {
        _sinceRefresh += delta;
        if (!_dirty || _sinceRefresh < 0.4 || Input.IsMouseButtonPressed(MouseButton.Left))
            return;
        Refresh();
    }

    // ---------------------------------------------------------------- kurulum

    private static StyleBoxFlat Box(Color bg, int border = 1, float margin = 10f) =>
        FermanTheme.Box(bg, FermanTheme.Brass, border, margin, radius: 2, shadow: 4);

    private static Label Text(string text, int size, Color color, bool wrap = false) =>
        FermanTheme.BodyLabel(text, size, color, bold: false, wrap: wrap);

    private static Button Btn(string text, Action onPressed, int size = 13, bool primary = false, bool danger = false) =>
        FermanTheme.StyledButton(text, onPressed, primary: primary, danger: danger, size: size);

    // Alt durum çubuğu (Map3DPrototype.cs) ile birebir uyumlu koyu espresso & eskitilmiş pirinç palet
    private static readonly Color BarBg = new(0.09f, 0.075f, 0.058f, 0.90f);
    private static readonly Color BarBorder = new(0.65f, 0.52f, 0.30f, 0.72f);
    private static readonly Color BarWell = new(0.04f, 0.032f, 0.025f, 0.62f);
    private static readonly Color BarWellBorder = new(0.65f, 0.52f, 0.30f, 0.38f);
    private static readonly Color BarText = new("f3e7ce");
    private static readonly Color BarGold = new("d6bd8a");
    private static readonly Color BarMuted = new(0.84f, 0.74f, 0.54f, 0.78f);

    private void BuildCornerHud()
    {
        // Tam genişlik koyu üst şerit: alt durum çubuğuyla haritayı tek bir çerçeve gibi sarar
        var topBar = new PanelContainer
        {
            Name = "TopBar",
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetRight = 0f,
            OffsetTop = 0f,
            OffsetBottom = 50f,
            Theme = FermanTheme.GetSharedTheme(),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        var barStyle = new StyleBoxFlat
        {
            BgColor = BarBg,
            BorderColor = BarBorder,
            BorderWidthBottom = 1,
            ContentMarginLeft = 10f,
            ContentMarginRight = 14f,
            ContentMarginTop = 4f,
            ContentMarginBottom = 4f,
            ShadowColor = new Color(0f, 0f, 0f, 0.45f),
            ShadowSize = 6,
            ShadowOffset = new Vector2(0f, 2f)
        };
        topBar.AddThemeStyleboxOverride("panel", barStyle);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);

        // Sol bayrak boşluğu (bayrak direği + dalgalanan bayrak şeridin üzerinde çizilir)
        row.AddChild(new Control
        {
            CustomMinimumSize = new Vector2(68f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        // Devlet adı — kesilmeden tam görünür, tıklanınca devlet panelini açar
        _topCountry = FermanTheme.DisplayLabel("", 15, BarText, shadow: true);
        _topCountry.ClipText = false;
        _topCountry.VerticalAlignment = VerticalAlignment.Center;
        _topCountry.MouseFilter = Control.MouseFilterEnum.Stop;
        _topCountry.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        _topCountry.TooltipText = "Devlet panelini aç";
        _topCountry.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                ShowOwnCountry();
        };
        row.AddChild(_topCountry);

        row.AddChild(BarSeparator());

        // Orta göstergeler: GSYİH ($) ve İstikrar (%)
        var metrics = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        metrics.AddThemeConstantOverride("separation", 12);

        (_gdpChip, _gdpValue) = BuildMetricChip("GSYİH", "$0", new Color("d6a84f"), withBar: false);
        metrics.AddChild(_gdpChip);

        (_stabilityChip, _stabilityValue) = BuildMetricChip("İSTİKRAR", "%0", new Color("6abf78"), withBar: true);
        metrics.AddChild(_stabilityChip);

        row.AddChild(metrics);

        // Esnek boşluk — zaman kontrollerini sağa yaslar
        row.AddChild(new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        row.AddChild(BarSeparator());

        // Sağ: Tarih ve bütünleşik hız kontrolü
        var rightRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        rightRow.AddThemeConstantOverride("separation", 10);

        _date = FermanTheme.DisplayLabel("", 14, BarText, shadow: true);
        _date.HorizontalAlignment = HorizontalAlignment.Right;
        _date.VerticalAlignment = VerticalAlignment.Center;
        rightRow.AddChild(_date);

        _pauseButton = BarBtn("", TogglePause, width: 98f, accent: true);
        rightRow.AddChild(_pauseButton);

        // − 2x + tek bir koyu kapsül içinde
        var speedBox = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var speedStyle = new StyleBoxFlat
        {
            BgColor = BarWell,
            BorderColor = BarWellBorder,
            ContentMarginLeft = 4f,
            ContentMarginRight = 4f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        speedStyle.SetBorderWidthAll(1);
        speedStyle.SetCornerRadiusAll(3);
        speedBox.AddThemeStyleboxOverride("panel", speedStyle);

        var speedRow = new HBoxContainer();
        speedRow.AddThemeConstantOverride("separation", 2);
        var minusBtn = BarBtn("−", () => ChangeSpeed(-1), width: 26f, flat: true);
        _speed = FermanTheme.DisplayLabel("", 13, BarGold, shadow: true);
        _speed.CustomMinimumSize = new Vector2(28f, 0f);
        _speed.HorizontalAlignment = HorizontalAlignment.Center;
        _speed.VerticalAlignment = VerticalAlignment.Center;
        var plusBtn = BarBtn("+", () => ChangeSpeed(1), width: 26f, flat: true);
        speedRow.AddChild(minusBtn);
        speedRow.AddChild(_speed);
        speedRow.AddChild(plusBtn);
        speedBox.AddChild(speedRow);
        rightRow.AddChild(speedBox);

        row.AddChild(rightRow);

        topBar.AddChild(row);
        AddChild(topBar);

        // Sol üst: Pirinç direkte dalgalanan ülke bayrağı
        var flagRoot = new Control
        {
            Name = "FlagRoot",
            AnchorLeft = 0f,
            AnchorTop = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            CustomMinimumSize = new Vector2(74f, 66f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        var waveShader = ResourceLoader.Exists("res://shaders/flag_wave.gdshader")
            ? GD.Load<Shader>("res://shaders/flag_wave.gdshader")
            : null;
        if (waveShader != null)
            _flagMat = new ShaderMaterial { Shader = waveShader };

        _flagButton = new TextureButton
        {
            Position = new Vector2(6f, 2f),
            Size = new Vector2(62f, 44f),
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            TextureFilter = Control.TextureFilterEnum.Linear,
            FocusMode = Control.FocusModeEnum.None,
            TooltipText = "Devlet panelini aç",
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            Material = _flagMat
        };
        _flagButton.Pressed += ShowOwnCountry;
        _flagButton.MouseEntered += () => _flagMat?.SetShaderParameter("hover_boost", 0.14f);
        _flagButton.MouseExited += () => _flagMat?.SetShaderParameter("hover_boost", 0.0f);
        flagRoot.AddChild(_flagButton);

        if (ResourceLoader.Exists("res://assets/ui/flagpole_brass.png"))
        {
            var pole = new TextureRect
            {
                Position = new Vector2(1f, 0f),
                Size = new Vector2(12f, 66f),
                Texture = GD.Load<Texture2D>("res://assets/ui/flagpole_brass.png"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            flagRoot.AddChild(pole);
        }

        AddChild(flagRoot);
    }

    private (PanelContainer Chip, Label Value) BuildMetricChip(string caption, string initial, Color dotColor, bool withBar)
    {
        var chip = new PanelContainer
        {
            CustomMinimumSize = new Vector2(withBar ? 156f : 158f, 36f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        var chipBox = new StyleBoxFlat
        {
            BgColor = BarWell,
            BorderColor = BarWellBorder,
            ContentMarginLeft = 10f,
            ContentMarginRight = 10f,
            ContentMarginTop = 4f,
            ContentMarginBottom = 4f
        };
        chipBox.SetBorderWidthAll(1);
        chipBox.SetCornerRadiusAll(3);
        chip.AddThemeStyleboxOverride("panel", chipBox);

        var col = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        col.AddThemeConstantOverride("separation", 3);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 7);

        // Minimal geometrik rozet (eksik glif riski yok)
        var dot = new Panel
        {
            CustomMinimumSize = new Vector2(8f, 8f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var dotStyle = new StyleBoxFlat { BgColor = dotColor };
        dotStyle.SetCornerRadiusAll(4);
        dot.AddThemeStyleboxOverride("panel", dotStyle);

        var cap = FermanTheme.DisplayLabel(caption, 10, BarMuted);
        cap.VerticalAlignment = VerticalAlignment.Center;

        var val = FermanTheme.DisplayLabel(initial, 14, BarText, shadow: true);
        val.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        val.HorizontalAlignment = HorizontalAlignment.Right;
        val.VerticalAlignment = VerticalAlignment.Center;

        line.AddChild(dot);
        line.AddChild(cap);
        line.AddChild(val);
        col.AddChild(line);

        if (withBar)
        {
            _stabilityBar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 100,
                Value = 0,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0f, 5f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            var bgBar = new StyleBoxFlat { BgColor = new Color(1f, 1f, 1f, 0.12f) };
            bgBar.SetCornerRadiusAll(2);
            _stabilityBar.AddThemeStyleboxOverride("background", bgBar);
            var fillBar = new StyleBoxFlat { BgColor = dotColor };
            fillBar.SetCornerRadiusAll(2);
            _stabilityBar.AddThemeStyleboxOverride("fill", fillBar);
            col.AddChild(_stabilityBar);
        }

        chip.AddChild(col);
        return (chip, val);
    }

    private static Button BarBtn(string text, Action onPressed, float width = 0f, bool accent = false, bool flat = false)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(width, 30f)
        };
        btn.AddThemeFontOverride("font", FermanTheme.DisplayFont);
        btn.AddThemeFontSizeOverride("font_size", flat ? 14 : 11);

        var norm = new StyleBoxFlat
        {
            BgColor = flat ? Colors.Transparent : (accent ? new Color(0.11f, 0.27f, 0.39f, 0.95f) : BarWell),
            BorderColor = flat ? Colors.Transparent : (accent ? new Color("c79e4c") : BarWellBorder),
            ContentMarginLeft = flat ? 4f : 10f,
            ContentMarginRight = flat ? 4f : 10f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        norm.SetBorderWidthAll(flat ? 0 : 1);
        norm.SetCornerRadiusAll(3);

        var hov = new StyleBoxFlat
        {
            BgColor = accent ? new Color(0.16f, 0.36f, 0.50f, 1f) : new Color(0.65f, 0.52f, 0.30f, 0.24f),
            BorderColor = accent ? new Color("e8c87a") : BarBorder,
            ContentMarginLeft = flat ? 4f : 10f,
            ContentMarginRight = flat ? 4f : 10f,
            ContentMarginTop = 2f,
            ContentMarginBottom = 2f
        };
        hov.SetBorderWidthAll(flat ? 0 : 1);
        hov.SetCornerRadiusAll(3);

        btn.AddThemeStyleboxOverride("normal", norm);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", hov);
        btn.AddThemeColorOverride("font_color", accent ? BarText : BarGold);
        btn.AddThemeColorOverride("font_hover_color", new Color("fff5dc"));
        btn.AddThemeColorOverride("font_pressed_color", new Color("e8c87a"));
        btn.Pressed += onPressed;
        return btn;
    }

    private static ColorRect BarSeparator() => new()
    {
        Color = new Color(0.65f, 0.52f, 0.30f, 0.32f),
        CustomMinimumSize = new Vector2(1f, 26f),
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

    private Texture2D GetFlagTexture(string tag, Color fallbackColor)
    {
        string effectiveTag = tag;
        if (tag == "OTT" && State.CurrentDate.ToCalendarDate().Year < 1793)
            effectiveTag = "OTT_1792";

        if (_flagCache.TryGetValue(effectiveTag, out var cached))
            return cached;

        string path = $"res://assets/flags/{effectiveTag}.png";
        Texture2D tex;
        if (!string.IsNullOrWhiteSpace(tag) && ResourceLoader.Exists(path))
        {
            tex = GD.Load<Texture2D>(path);
        }
        else
        {
            var img = Image.CreateEmpty(96, 64, false, Image.Format.Rgba8);
            var dark = fallbackColor.Darkened(0.28f);
            var light = fallbackColor.Lightened(0.22f);
            for (int y = 0; y < 64; y++)
            {
                Color c = y < 21 ? light : (y < 43 ? fallbackColor : dark);
                for (int x = 0; x < 96; x++)
                {
                    bool border = x < 2 || x >= 94 || y < 2 || y >= 62;
                    img.SetPixel(x, y, border ? new Color(0.14f, 0.11f, 0.08f, 1f) : c);
                }
            }
            tex = ImageTexture.CreateFromImage(img);
        }
        _flagCache[effectiveTag] = tex;
        return tex;
    }

    private void BuildPanel()
    {
        _panel = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -428f,
            OffsetRight = -12f,
            OffsetTop = 58f,
            OffsetBottom = -42f,
            Visible = false,
            Theme = FermanTheme.GetSharedTheme()
        };
        _panel.AddThemeStyleboxOverride("panel", FermanTheme.ParchmentBox(FermanTheme.IznikCobalt, borderW: 2, margin: 0f, shadow: 6));

        var panelLayers = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        panelLayers.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        panelLayers.AddChild(FermanTheme.BuildParchmentBackdrop(withCompass: true, compassAlpha: 0.13f, compassScale: 0.92f));

        var column = new VBoxContainer();
        column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        column.AddThemeConstantOverride("separation", 0);

        var hdrBand = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hdrBand.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = FermanTheme.IznikNavy,
            BorderColor = FermanTheme.GoldBright,
            BorderWidthBottom = 2,
            ContentMarginLeft = 12f,
            ContentMarginRight = 10f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        });
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        _chip = new ColorRect { CustomMinimumSize = new Vector2(5f, 36f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _panelFlag = new TextureRect
        {
            CustomMinimumSize = new Vector2(46f, 30f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var titles = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _title = FermanTheme.DisplayLabel("", 16, FermanTheme.InkOnDark, shadow: true);
        _title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _subtitle = FermanTheme.BodyLabel("", 13, FermanTheme.GoldLight, wrap: true);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);
        header.AddChild(_chip);
        header.AddChild(_panelFlag);
        header.AddChild(titles);
        header.AddChild(Btn(" ✕ ", () => { _panel.Visible = false; _pid = -1; SelectionChanged?.Invoke(-1); }, size: 12, danger: true));
        hdrBand.AddChild(header);
        column.AddChild(hdrBand);
        column.AddChild(FermanTheme.Flourish(11f));

        var innerPad = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        innerPad.AddThemeConstantOverride("margin_left", 12);
        innerPad.AddThemeConstantOverride("margin_right", 12);
        innerPad.AddThemeConstantOverride("margin_top", 6);
        innerPad.AddThemeConstantOverride("margin_bottom", 10);

        var innerCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        innerCol.AddThemeConstantOverride("separation", 6);

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 6);
        string[] names = { "EYALET", "DEVLET", "DİPLOMASİ" };
        for (int i = 0; i < 3; i++)
        {
            var tab = (Tab)i;
            _tabs[i] = Btn(names[i], () => { _tab = tab; _pendingConfirm = ""; _feedback = ""; Refresh(); }, size: 11);
            _tabs[i].AddThemeFontOverride("font", FermanTheme.DisplayFont);
            _tabs[i].ToggleMode = true;
            _tabs[i].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tabs.AddChild(_tabs[i]);
        }
        innerCol.AddChild(tabs);
        innerCol.AddChild(FermanTheme.Divider(10f));

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(_body);
        innerCol.AddChild(scroll);
        innerPad.AddChild(innerCol);
        column.AddChild(innerPad);
        panelLayers.AddChild(column);
        _panel.AddChild(panelLayers);
        AddChild(_panel);
    }

    // ---------------------------------------------------------------- yenileme

    private void ShowOwnCountry()
    {
        var home = State.ProvincesOf(PlayerId).FirstOrDefault();
        if (home == null) return;
        _pid = home.Pid;
        SelectionChanged?.Invoke(_pid);
        _tab = Tab.Country;
        _pendingConfirm = "";
        _feedback = "";
        Refresh();
    }

    public void Refresh()
    {
        _dirty = false;
        _sinceRefresh = 0;
        RefreshTopBar();

        if (_pid < 0 || !State.Provinces.TryGetValue(_pid, out var province))
        {
            _panel.Visible = false;
            return;
        }

        var country = State.Countries[province.OwnerId];
        _panel.Visible = true;
        _title.Text = _tab == Tab.Province ? province.Name : country.DisplayName;
        _subtitle.Text = _tab == Tab.Province ? country.DisplayName : StatusLine(country);
        _chip.Color = _info.ProvinceColor(_pid);
        _panelFlag.Texture = GetFlagTexture(country.Tag, _info.ProvinceColor(_pid));
        for (int i = 0; i < 3; i++)
        {
            bool active = i == (int)_tab;
            _tabs[i].SetPressedNoSignal(active);
            _tabs[i].AddThemeColorOverride("font_color", active ? FermanTheme.GoldLight : FermanTheme.InkDeep);
        }

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        switch (_tab)
        {
            case Tab.Province: FillProvince(province, country); break;
            case Tab.Country: FillCountry(country); break;
            default: FillDiplomacy(country); break;
        }

        if (_feedback.Length > 0)
            _body.AddChild(Text(_feedback, 12, Bad, wrap: true));
    }

    private void RefreshTopBar()
    {
        var c = State.Countries[PlayerId];
        var homePid = State.ProvincesOf(PlayerId).FirstOrDefault()?.Pid ?? -1;
        var fallback = homePid >= 0 ? _info.ProvinceColor(homePid) : new Color("9e3430");
        _flagButton.TextureNormal = GetFlagTexture(c.Tag, fallback);
        _flagButton.TooltipText = c.DisplayName;
        _topCountry.Text = c.DisplayName;

        // GSYİH (yıllıklandırılmış = aylık üretim × 12 × katsayı)
        double monthlyGdpUsd = (c.MonthlyGdp.Raw / (double)Fixed64.OneRaw) * GdpToDollarRate;
        double annualGdpUsd = monthlyGdpUsd * 12.0;
        _gdpValue.Text = FormatUsdCompact(annualGdpUsd);
        _gdpChip.TooltipText = $"Yıllık GSYİH: {FormatUsdExact(annualGdpUsd)}\nAylık üretim: {FormatUsdExact(monthlyGdpUsd)}";

        // İstikrar (%)
        int stab = Pct(c.Stability);
        _stabilityValue.Text = $"%{stab}";
        Color stabColor = stab >= 65 ? new Color("6abf78") : (stab >= 45 ? new Color("e0a943") : new Color("df5c55"));
        _stabilityValue.AddThemeColorOverride("font_color", stabColor);
        _stabilityBar.Value = System.Math.Clamp(stab, 0, 100);
        var stabFill = new StyleBoxFlat { BgColor = stabColor };
        stabFill.SetCornerRadiusAll(2);
        _stabilityBar.AddThemeStyleboxOverride("fill", stabFill);
        _stabilityChip.TooltipText = $"İstikrar: %{stab}\nVergi oranı, savaş durumu ve hazine açığından etkilenir.";

        var date = State.CurrentDate.ToCalendarDate();
        _date.Text = date.ToString("d MMM yyyy", Turkish);
        _pauseButton.Text = _sim.IsPaused ? "▶ Başlat" : "❚❚ Duraklat";
        _speed.Text = $"{_sim.SpeedLevel}x";
    }

    // ---------------------------------------------------------------- sekmeler

    private void FillProvince(ProvinceState p, CountryState owner)
    {
        var grid = Grid();
        Row(grid, "Nüfus", p.Population.ToString("N0", Turkish));
        Row(grid, "Yüzölçümü", $"{p.AreaKm2.ToString("N0", Turkish)} km²");
        Row(grid, "Arazi", _info.DescribeTerrain(p.Pid));
        Row(grid, "Ürün", Goods.NameTr(p.Good));
        Row(grid, "Fiyat", $"{State.Market.Prices[(int)p.Good]} altın");
        Row(grid, "Aylık üretim", $"{Num(EconomySystem.OutputValue(State, p))} altın");
        Row(grid, "Gelişmişlik", $"{p.Development} / {ProvinceState.MaxDevelopment}");
        Row(grid, "Konum", $"{(p.IsCoastal ? "Kıyı" : "İç bölge")}, {p.Neighbors.Length} kara komşusu");
        _body.AddChild(grid);

        if (owner.Id.Value == PlayerId)
        {
            var cost = InvestProvinceCommand.Cost(p);
            AddCommand(_body, $"Yatırım yap (+1 gelişmişlik, {Num(cost)} altın)", new InvestProvinceCommand(PlayerId, p.Pid));
        }

        if (p.Neighbors.Length > 0)
        {
            Heading("Komşu eyaletler");
            foreach (int n in p.Neighbors.Take(12))
            {
                if (!State.Provinces.TryGetValue(n, out var q)) continue;
                int target = n;
                var link = Btn($"{q.Name}  —  {State.Countries[q.OwnerId].DisplayName}", () => { SelectProvince(target); SelectionChanged?.Invoke(target); }, 12);
                link.Alignment = HorizontalAlignment.Left;
                link.ClipText = true;
                _body.AddChild(link);
            }
        }
    }

    private void FillCountry(CountryState c)
    {
        int id = c.Id.Value;
        var (leaders, note) = _info.CountryLore(c.DisplayName);
        if (leaders.Length > 0) _body.AddChild(Text(leaders, 12, Ink, wrap: true));

        var grid = Grid();
        Row(grid, "Eyalet", State.ProvincesOf(id).Count().ToString(Turkish));
        Row(grid, "Nüfus", Millions(c.Population));
        Row(grid, "Ordu", c.Soldiers.ToString("N0", Turkish));
        Row(grid, "İstikrar", $"%{Pct(c.Stability)}");
        Row(grid, "Vergi oranı", $"%{Pct(c.TaxRate)}");
        Row(grid, "Aylık üretim", $"{Num(c.MonthlyGdp)} altın");
        Row(grid, "Hazine", $"{Num(c.Treasury)} altın");
        _body.AddChild(grid);

        Heading("Aylık bütçe");
        var budget = Grid();
        var b = c.Budget;
        Row(budget, "Vergiler", Signed(b.Taxes), Green);
        Row(budget, "Ticaret", Signed(b.Trade), Green);
        Row(budget, "Haraç / sömürge geliri", Signed(b.TributeReceived), Green);
        Row(budget, "Yönetim", Signed(-b.Administration), Bad);
        Row(budget, "Ordu", Signed(-b.Army), Bad);
        Row(budget, "Ödenen haraç", Signed(-b.TributePaid), Bad);
        Row(budget, "Net", Signed(b.Balance), b.Balance < Fixed64.Zero ? Bad : Green);
        _body.AddChild(budget);

        if (id == PlayerId)
        {
            Heading("Vergi");
            var tax = new HBoxContainer();
            int pct = Pct(c.TaxRate);
            AddCommand(tax, "Vergiyi %1 düşür", new SetTaxRateCommand(id, Fixed64.FromBasisPoints((pct - 1) * 100)), showReason: false);
            AddCommand(tax, "Vergiyi %1 artır", new SetTaxRateCommand(id, Fixed64.FromBasisPoints((pct + 1) * 100)), showReason: false);
            _body.AddChild(tax);

            Heading("Seferberlik");
            var army = new HBoxContainer();
            foreach (var (level, name) in new[] { (MobilizationLevel.Peace, "Barış"), (MobilizationLevel.Reinforced, "Takviye"), (MobilizationLevel.War, "Savaş") })
                AddCommand(army, c.Mobilization == level ? $"● {name}" : name, new SetMobilizationCommand(id, level), showReason: false);
            _body.AddChild(army);
        }
        else
        {
            var play = Btn("Bu devletle oyna", () =>
            {
                State.PlayerCountryId = id;
                _feedback = "";
                Refresh();
                _onChanged();
            });
            _body.AddChild(play);
        }

        if (note.Length > 0) _body.AddChild(Text(note, 11, Muted, wrap: true));
    }

    private void FillDiplomacy(CountryState other)
    {
        int me = PlayerId, them = other.Id.Value;
        var d = State.Diplomacy;

        if (them == me)
        {
            ListOwnDiplomacy();
            return;
        }

        int relation = d.Relation(me, them);
        var grid = Grid();
        Row(grid, "İlişki", Signed(relation), relation < 0 ? Bad : Green);
        Row(grid, "İttifak", d.Allied(me, them) ? "Var" : "Yok");
        Row(grid, "Ticaret antlaşması", d.Trading(me, them) ? "Var" : "Yok");
        Row(grid, "Ateşkes", d.HasTruce(me, them, State.CurrentDate.DayIndex) ? "Sürüyor" : "Yok");
        _body.AddChild(grid);

        var war = d.WarBetween(me, them);
        if (war != null)
        {
            FillWar(war);
            return;
        }

        AddCommand(_body, $"Elçi gönder (+15 ilişki, {Num(SendEnvoyCommand.Cost)} altın)", new SendEnvoyCommand(me, them));

        if (d.Allied(me, them))
            AddCommand(_body, "İttifakı boz", new BreakTreatyCommand(me, them, TreatyType.Alliance));
        else
            AddCommand(_body, "İttifak teklif et", new ProposeTreatyCommand(me, them, TreatyType.Alliance));

        if (d.Trading(me, them))
            AddCommand(_body, "Ticaret antlaşmasını boz", new BreakTreatyCommand(me, them, TreatyType.Trade));
        else
            AddCommand(_body, "Ticaret antlaşması teklif et", new ProposeTreatyCommand(me, them, TreatyType.Trade));

        int defender = DiplomacyRules.ResolveTarget(State, them);
        if (defender != them && defender != me)
            _body.AddChild(Text($"Bu devlete saldırmak {State.Countries[defender].DisplayName} ile savaş demektir.", 12, Muted, wrap: true));
        AddCommand(_body, "Savaş ilan et", new DeclareWarCommand(me, them), confirm: true);
    }

    private void ListOwnDiplomacy()
    {
        var d = State.Diplomacy;
        foreach (var war in d.Wars.Where(w => w.Involves(PlayerId)).ToList())
            FillWar(war);

        Heading("Antlaşmalar ve bağlılar");
        var grid = Grid();
        foreach (var (id, c) in State.Countries)
        {
            if (id == PlayerId) continue;
            var tags = new List<string>();
            if (d.Allied(PlayerId, id)) tags.Add("İttifak");
            if (d.Trading(PlayerId, id)) tags.Add("Ticaret");
            if (c.OverlordId == PlayerId) tags.Add(c.SubjectKind switch { SubjectKind.Colony => "Sömürge", SubjectKind.PersonalUnion => "Şahsi birlik", _ => "Vasal" });
            if (State.Countries[PlayerId].OverlordId == id) tags.Add("Efendi devlet");
            if (tags.Count > 0) Row(grid, c.DisplayName, string.Join(", ", tags));
        }
        _body.AddChild(grid);
        _body.AddChild(Text("Başka bir devletle görüşmek için haritada onun bir eyaletine tıklayın.", 12, Muted, wrap: true));
    }

    private void FillWar(War war)
    {
        string Names(IEnumerable<int> ids) => string.Join(", ", ids.Select(i => State.Countries[i].DisplayName));
        Heading("Savaş");
        _body.AddChild(Text($"Saldıran: {Names(war.Attackers)}", 12, Ink, wrap: true));
        _body.AddChild(Text($"Savunan: {Names(war.Defenders)}", 12, Ink, wrap: true));
        if (!war.Involves(PlayerId)) return;

        var score = war.ScoreFor(war.Attackers.Contains(PlayerId) ? war.AttackerLeader : war.DefenderLeader);
        _body.AddChild(Text($"Savaş skorunuz: {Signed(score)}", 14, score < Fixed64.Zero ? Bad : Green));
        AddCommand(_body, "Beyaz barış teklif et", new OfferPeaceCommand(PlayerId, war.Id, PeaceTerm.WhitePeace));
        AddCommand(_body, "Tazminat iste (skor +40)", new OfferPeaceCommand(PlayerId, war.Id, PeaceTerm.Reparations));
        AddCommand(_body, "Vasal yap (skor +80)", new OfferPeaceCommand(PlayerId, war.Id, PeaceTerm.Vassalize));
    }

    // ---------------------------------------------------------------- yardımcılar

    private void AddCommand(Container parent, string text, ICommand command, bool showReason = true, bool confirm = false)
    {
        bool allowed = command.CanExecute(State, out var reason);
        string key = command.ToString() ?? text;
        var button = Btn(confirm && _pendingConfirm == key ? $"Emin misiniz? {text}" : text, () =>
        {
            if (confirm && _pendingConfirm != key)
            {
                _pendingConfirm = key;
                Refresh();
                return;
            }
            _pendingConfirm = "";
            _feedback = _sim.TryExecute(command, out var why) ? "" : why ?? "";
            Refresh();
            _onChanged();
        });
        button.Disabled = !allowed;
        button.TooltipText = reason ?? "";
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(button);
        if (!allowed && showReason && reason != null)
            parent.AddChild(Text(reason, 11, Muted, wrap: true));
    }

    private void Heading(string text)
    {
        _body.AddChild(FermanTheme.Divider(10f));
        _body.AddChild(FermanTheme.DisplayLabel(text.ToUpper(Turkish), 12, FermanTheme.IznikNavy));
    }

    private static GridContainer Grid()
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        return grid;
    }

    private static void Row(GridContainer grid, string name, string value, Color? color = null)
    {
        grid.AddChild(Text(name, 12, Muted));
        grid.AddChild(Text(value, 13, color ?? Ink));
    }

    private string StatusLine(CountryState c)
    {
        string regime = c.Regime switch
        {
            RegimeType.AbsoluteMonarchy => "Mutlak monarşi",
            RegimeType.ConstitutionalMonarchy => "Meşruti monarşi",
            RegimeType.Shogunate => "Şogunluk",
            RegimeType.ParliamentaryRepublic or RegimeType.PresidentialRepublic => "Cumhuriyet",
            _ => "Konsey cumhuriyeti"
        };
        if (c.IsSubject) regime += $"  •  {State.Countries[c.OverlordId].DisplayName} devletine bağlı";
        if (c.Id.Value == PlayerId) regime += "  •  Sizin devletiniz";
        return regime;
    }

    private static int Pct(Fixed64 value) => (int)System.Math.Round(value.Raw * 100.0 / Fixed64.OneRaw);
    private static string Num(Fixed64 value) => value.ToIntTruncated().ToString("N0", Turkish);
    private static string Signed(Fixed64 value) => Signed(value.ToIntTruncated());
    private static string Signed(long value) => (value > 0 ? "+" : "") + value.ToString("N0", Turkish);

    private static string FormatUsdCompact(double value)
    {
        double abs = System.Math.Abs(value);
        string sign = value < 0 ? "-" : "";
        if (abs >= 1_000_000_000.0) return $"{sign}${(abs / 1_000_000_000.0).ToString("N2", Turkish)} Mr";
        if (abs >= 1_000_000.0) return $"{sign}${(abs / 1_000_000.0).ToString("N2", Turkish)} Mn";
        if (abs >= 1_000.0) return $"{sign}${(abs / 1_000.0).ToString("N1", Turkish)} B";
        return $"{sign}${abs.ToString("N0", Turkish)}";
    }

    private static string FormatUsdExact(double value) =>
        (value < 0 ? "-$" : "$") + System.Math.Abs(value).ToString("N0", Turkish);

    private static string Millions(long people) => people >= 1_000_000
        ? $"{(people / 1_000_000.0).ToString("N1", Turkish)} milyon"
        : people.ToString("N0", Turkish);
}