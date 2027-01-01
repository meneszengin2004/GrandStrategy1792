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
    private Control _gdpChip = null!;
    private Label _stabilityValue = null!;
    private ProgressBar _stabilityBar = null!;
    private Control _stabilityChip = null!;
    private Label _popValue = null!;
    private Control _popChip = null!;
    private Label _subArmy = null!, _subTax = null!, _subProvs = null!;
    private Label _warBadge = null!;
    private readonly Button[] _speedPips = new Button[5];
    private Control _gdpPopup = null!;
    private GdpChartControl _gdpChart = null!;
    private Label _gdpPopupTitle = null!, _gdpPopupValue = null!, _gdpPopupDelta = null!, _gdpPopupMeta = null!;
    private readonly List<(string Label, double Value)> _gdpHistory = new();
    private int _gdpHistoryCountryId = -1;
    private int _gdpLastMonthKey = -1;
    private Font _uiFont = null!;
    private Font _uiFontBold = null!;
    private Font _serifTitleFont = null!;
    private Label _date = null!, _pauseStatus = null!, _speed = null!;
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

    // Victoria 3 estetiğinde koyu arduvaz-zümrüt & şampanya altını üst panel paleti
    private static readonly Color BarText = new("f0e7d4");
    private static readonly Color BarChampagne = new("d7c6a2");
    private static readonly Color BarGold = new("ebd08b");
    private static readonly Color BarMuted = new(0.82f, 0.77f, 0.66f, 0.68f);
    private static readonly Color BarHairline = new(0.75f, 0.64f, 0.42f, 0.22f);
    private static readonly Color GoodSage = new("7cd082");
    private static readonly Color BadCoral = new("e26a62");

    private void InitTopBarFonts()
    {
        _uiFont = new SystemFont
        {
            FontNames = new[] { "Segoe UI", "Inter", "Noto Sans", "Liberation Sans", "Arial" },
            FontWeight = 500,
            Antialiasing = TextServer.FontAntialiasing.Gray
        };
        _uiFontBold = new SystemFont
        {
            FontNames = new[] { "Segoe UI", "Inter", "Noto Sans", "Liberation Sans", "Arial" },
            FontWeight = 700,
            Antialiasing = TextServer.FontAntialiasing.Gray
        };
        _serifTitleFont = FermanTheme.BodyBold;
    }

    private static Label TopLabel(string text, Font font, int size, Color color, bool shadow = false)
    {
        var lbl = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        lbl.AddThemeFontOverride("font", font);
        lbl.AddThemeFontSizeOverride("font_size", size);
        lbl.AddThemeColorOverride("font_color", color);
        if (shadow)
        {
            lbl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
            lbl.AddThemeConstantOverride("shadow_offset_x", 0);
            lbl.AddThemeConstantOverride("shadow_offset_y", 1);
        }
        return lbl;
    }

    private void BuildCornerHud()
    {
        InitTopBarFonts();

        // İnce, ferah ve sakin 56px üst şerit (Victoria 3 ritminde iki satırlı bilgi kümesi)
        var topBar = new Control
        {
            Name = "TopBar",
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetRight = 0f,
            OffsetTop = 0f,
            OffsetBottom = 56f,
            Theme = FermanTheme.GetSharedTheme(),
            MouseFilter = Control.MouseFilterEnum.Stop
        };

        // İpeksi koyu arduvaz-zümrüt arka plan dokusu
        if (ResourceLoader.Exists("res://assets/ui/topbar/topbar_bg.png"))
        {
            var bgTex = new TextureRect
            {
                Texture = GD.Load<Texture2D>("res://assets/ui/topbar/topbar_bg.png"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            bgTex.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            topBar.AddChild(bgTex);
        }
        else
        {
            var fallback = new ColorRect { Color = new Color("1b2321"), MouseFilter = Control.MouseFilterEnum.Ignore };
            fallback.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            topBar.AddChild(fallback);
        }

        // Alt ince şampanya-altın çizgi (doku içinde de var, düşük çözünürlükte netlik sağlar)
        var botLine = new ColorRect
        {
            Color = new Color(0.68f, 0.56f, 0.34f, 0.55f),
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetTop = -1f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        topBar.AddChild(botLine);

        var row = new HBoxContainer();
        row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        row.AddThemeConstantOverride("separation", 14);

        // --- SOL: Büyük, sade şampanya kenarlıklı bayrak (çerçeve taşması ve kesilme yok) ---
        var flagBorder = new PanelContainer
        {
            CustomMinimumSize = new Vector2(80f, 54f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var fbStyle = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.35f),
            BorderColor = new Color(0.72f, 0.60f, 0.36f, 0.58f),
            BorderWidthRight = 1,
            ContentMarginLeft = 0f,
            ContentMarginRight = 1f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 1f
        };
        flagBorder.AddThemeStyleboxOverride("panel", fbStyle);

        _flagButton = new TextureButton
        {
            CustomMinimumSize = new Vector2(78f, 52f),
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            TextureFilter = Control.TextureFilterEnum.Linear,
            FocusMode = Control.FocusModeEnum.None,
            TooltipText = "Devlet panelini aç",
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        _flagButton.Pressed += ShowOwnCountry;
        flagBorder.AddChild(_flagButton);
        row.AddChild(flagBorder);

        // --- BAYRAĞIN HEMEN YANI: İki satırlı zarif küme ---
        var stackCol = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        stackCol.AddThemeConstantOverride("separation", 2);

        // 1. Satır: Ana sayılar (GSYİH, İstikrar, Nüfus) — ferah, renk kodlu, ikonlu
        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 22);

        (_gdpChip, _gdpValue) = BuildSleekMetric("$0", "res://assets/ui/topbar/icon_gdp.png", BarGold, withBar: false);
        _gdpChip.MouseEntered += ShowGdpPopup;
        _gdpChip.MouseExited += HideGdpPopup;
        row1.AddChild(_gdpChip);

        (_stabilityChip, _stabilityValue) = BuildSleekMetric("%0", "res://assets/ui/topbar/icon_stability.png", GoodSage, withBar: true);
        row1.AddChild(_stabilityChip);

        (_popChip, _popValue) = BuildSleekMetric("0", "res://assets/ui/topbar/icon_population.png", BarText, withBar: false);
        row1.AddChild(_popChip);

        _warBadge = TopLabel("", _uiFontBold, 11, BadCoral, shadow: true);
        _warBadge.VerticalAlignment = VerticalAlignment.Center;
        _warBadge.Visible = false;
        row1.AddChild(_warBadge);

        stackCol.AddChild(row1);

        // 2. Satır: Sakin ikincil bilgi bandı — Devlet adı • Ordu • Vergi • Eyalet
        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 10);

        _topCountry = TopLabel("", _serifTitleFont, 15, BarChampagne, shadow: true);
        _topCountry.VerticalAlignment = VerticalAlignment.Center;
        _topCountry.MouseFilter = Control.MouseFilterEnum.Stop;
        _topCountry.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        _topCountry.TooltipText = "Devlet panelini aç";
        _topCountry.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                ShowOwnCountry();
        };
        row2.AddChild(_topCountry);

        row2.AddChild(TopDot());
        _subArmy = TopLabel("0 asker", _uiFont, 11, BarMuted);
        _subArmy.VerticalAlignment = VerticalAlignment.Center;
        row2.AddChild(_subArmy);

        row2.AddChild(TopDot());
        _subTax = TopLabel("Vergi %0", _uiFont, 11, BarMuted);
        _subTax.VerticalAlignment = VerticalAlignment.Center;
        row2.AddChild(_subTax);

        row2.AddChild(TopDot());
        _subProvs = TopLabel("0 eyalet", _uiFont, 11, BarMuted);
        _subProvs.VerticalAlignment = VerticalAlignment.Center;
        row2.AddChild(_subProvs);

        stackCol.AddChild(row2);
        row.AddChild(stackCol);

        // Ortadaki sakin nefes alanı (Victoria 3 gibi temiz boşluk)
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

        // --- SAĞ: Sakin tarih bloğu + şampanya kenarlıklı oynat/hız konsolu ---
        var rightPad = new MarginContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        rightPad.AddThemeConstantOverride("margin_right", 14);

        var rightRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        rightRow.AddThemeConstantOverride("separation", 12);

        // Tarih + (Duraklatıldı / Akıyor)
        var dateCol = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        dateCol.AddThemeConstantOverride("separation", 0);
        _date = TopLabel("", _uiFontBold, 13, BarText, shadow: true);
        _date.HorizontalAlignment = HorizontalAlignment.Right;
        _pauseStatus = TopLabel("(Duraklatıldı)", _uiFont, 10, BarMuted);
        _pauseStatus.HorizontalAlignment = HorizontalAlignment.Right;
        dateCol.AddChild(_date);
        dateCol.AddChild(_pauseStatus);
        rightRow.AddChild(dateCol);

        // İnce dikey ayırıcı
        rightRow.AddChild(new ColorRect
        {
            Color = BarHairline,
            CustomMinimumSize = new Vector2(1f, 28f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        // Kompakt Oynat/Duraklat düğmesi (gürültülü mavi yerine şampanya/koyu cam)
        _pauseButton = BarBtn("▶", TogglePause, width: 32f, height: 28f, accent: true);
        _pauseButton.TooltipText = "Başlat / Duraklat (Boşluk)";
        rightRow.AddChild(_pauseButton);

        // 5 tıklanabilir şampanya hız çubuğu + mikro - / +
        var speedCol = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        speedCol.AddThemeConstantOverride("separation", 2);

        var speedTop = new HBoxContainer();
        speedTop.AddThemeConstantOverride("separation", 3);
        for (int i = 0; i < 5; i++)
        {
            int level = i + 1;
            var pip = new Button
            {
                CustomMinimumSize = new Vector2(8f, 16f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                TooltipText = $"Hız: {level}x"
            };
            pip.Pressed += () => { _sim.SpeedLevel = level; RefreshTopBar(); };
            _speedPips[i] = pip;
            speedTop.AddChild(pip);
        }
        speedCol.AddChild(speedTop);

        var speedBot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        speedBot.AddThemeConstantOverride("separation", 4);
        speedBot.AddChild(BarBtn("−", () => ChangeSpeed(-1), width: 16f, height: 12f, flat: true));
        _speed = TopLabel("2x", _uiFontBold, 10, BarGold);
        _speed.HorizontalAlignment = HorizontalAlignment.Center;
        speedBot.AddChild(_speed);
        speedBot.AddChild(BarBtn("+", () => ChangeSpeed(1), width: 16f, height: 12f, flat: true));
        speedCol.AddChild(speedBot);

        rightRow.AddChild(speedCol);
        rightPad.AddChild(rightRow);
        row.AddChild(rightPad);

        topBar.AddChild(row);
        AddChild(topBar);

        BuildGdpPopup();
    }

    private (Control Host, Label Value) BuildSleekMetric(string initial, string iconPath, Color valueColor, bool withBar)
    {
        var host = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        host.AddThemeConstantOverride("separation", 6);

        if (ResourceLoader.Exists(iconPath))
        {
            var icon = new TextureRect
            {
                Texture = GD.Load<Texture2D>(iconPath),
                CustomMinimumSize = new Vector2(21f, 21f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.Linear,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            host.AddChild(icon);
        }

        var val = TopLabel(initial, _uiFontBold, 15, valueColor, shadow: true);
        val.VerticalAlignment = VerticalAlignment.Center;
        host.AddChild(val);

        if (withBar)
        {
            _stabilityBar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 100,
                Value = 0,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(40f, 4f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            var bgBar = new StyleBoxFlat { BgColor = new Color(1f, 1f, 1f, 0.14f) };
            bgBar.SetCornerRadiusAll(2);
            _stabilityBar.AddThemeStyleboxOverride("background", bgBar);
            var fillBar = new StyleBoxFlat { BgColor = valueColor };
            fillBar.SetCornerRadiusAll(2);
            _stabilityBar.AddThemeStyleboxOverride("fill", fillBar);
            host.AddChild(_stabilityBar);
        }

        return (host, val);
    }

    private Label TopDot() => TopLabel("•", _uiFont, 10, new Color(0.75f, 0.64f, 0.42f, 0.45f));

    private void StyleSpeedPips(int level, bool paused)
    {
        for (int i = 0; i < 5; i++)
        {
            bool active = i < level;
            Color bg = active
                ? (paused ? new Color("8f7a4c") : new Color("e2be6d"))
                : new Color(1f, 1f, 1f, 0.12f);
            Color edge = active ? new Color("f5da98") : new Color(0.72f, 0.60f, 0.36f, 0.25f);
            var st = new StyleBoxFlat { BgColor = bg, BorderColor = edge };
            st.SetBorderWidthAll(1);
            st.SetCornerRadiusAll(1);
            _speedPips[i].AddThemeStyleboxOverride("normal", st);
            _speedPips[i].AddThemeStyleboxOverride("hover", st);
            _speedPips[i].AddThemeStyleboxOverride("pressed", st);
        }
    }

    private void BuildGdpPopup()
    {
        var card = new PanelContainer
        {
            Name = "GdpPopup",
            Visible = false,
            CustomMinimumSize = new Vector2(316f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TopLevel = true
        };
        var cardStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.13f, 0.125f, 0.96f),
            BorderColor = new Color("b89b60"),
            ContentMarginLeft = 14f,
            ContentMarginRight = 14f,
            ContentMarginTop = 12f,
            ContentMarginBottom = 12f,
            ShadowColor = new Color(0f, 0f, 0f, 0.55f),
            ShadowSize = 12,
            ShadowOffset = new Vector2(0f, 4f)
        };
        cardStyle.SetBorderWidthAll(1);
        cardStyle.SetCornerRadiusAll(3);
        card.AddThemeStyleboxOverride("panel", cardStyle);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);

        var header = new HBoxContainer();
        _gdpPopupTitle = TopLabel("Yıllık GSYİH Trendi", _uiFontBold, 12, BarGold);
        _gdpPopupTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _gdpPopupDelta = TopLabel("", _uiFontBold, 11, GoodSage);
        header.AddChild(_gdpPopupTitle);
        header.AddChild(_gdpPopupDelta);
        col.AddChild(header);

        _gdpPopupValue = TopLabel("$0", _uiFontBold, 20, BarText, shadow: true);
        col.AddChild(_gdpPopupValue);

        _gdpChart = new GdpChartControl(_uiFont)
        {
            CustomMinimumSize = new Vector2(288f, 116f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        col.AddChild(_gdpChart);

        _gdpPopupMeta = TopLabel("", _uiFont, 11, BarMuted);
        col.AddChild(_gdpPopupMeta);

        card.AddChild(col);
        _gdpPopup = card;
        AddChild(_gdpPopup);
    }

    private void ShowGdpPopup()
    {
        if (_gdpPopup == null) return;
        UpdateGdpPopupContent();
        var rect = _gdpChip.GetGlobalRect();
        _gdpPopup.Position = new Vector2(rect.Position.X, 62f);
        _gdpPopup.Visible = true;
    }

    private void HideGdpPopup()
    {
        if (_gdpPopup != null)
            _gdpPopup.Visible = false;
    }

    private void RecordGdpSample(CountryState c)
    {
        var date = State.CurrentDate.ToCalendarDate();
        int monthKey = date.Year * 12 + date.Month;
        double annualUsd = (c.MonthlyGdp.Raw / (double)Fixed64.OneRaw) * GdpToDollarRate * 12.0;

        if (_gdpHistoryCountryId != c.Id.Value)
        {
            _gdpHistory.Clear();
            _gdpHistoryCountryId = c.Id.Value;
            _gdpLastMonthKey = -1;
        }

        string label = date.ToString("MMM yy", Turkish);
        if (_gdpHistory.Count == 0 || monthKey != _gdpLastMonthKey)
        {
            _gdpHistory.Add((label, annualUsd));
            _gdpLastMonthKey = monthKey;
            if (_gdpHistory.Count > 24)
                _gdpHistory.RemoveAt(0);
        }
        else
        {
            _gdpHistory[^1] = (label, annualUsd);
        }
    }

    private void UpdateGdpPopupContent()
    {
        var c = State.Countries[PlayerId];
        double monthlyUsd = (c.MonthlyGdp.Raw / (double)Fixed64.OneRaw) * GdpToDollarRate;
        double annualUsd = monthlyUsd * 12.0;
        _gdpPopupValue.Text = FormatUsdExact(annualUsd);
        _gdpPopupMeta.Text = $"Aylık üretim: {FormatUsdExact(monthlyUsd)}  •  {_gdpHistory.Count} aylık veri";

        if (_gdpHistory.Count >= 2 && _gdpHistory[0].Value > 0)
        {
            double pct = (annualUsd - _gdpHistory[0].Value) / _gdpHistory[0].Value * 100.0;
            string sign = pct >= 0 ? "+" : "";
            _gdpPopupDelta.Text = $"{sign}%{pct.ToString("N1", Turkish)}";
            _gdpPopupDelta.AddThemeColorOverride("font_color", pct >= 0 ? GoodSage : BadCoral);
        }
        else
        {
            _gdpPopupDelta.Text = "Başlangıç";
            _gdpPopupDelta.AddThemeColorOverride("font_color", BarMuted);
        }

        _gdpChart.SetData(_gdpHistory);
    }

    private Button BarBtn(string text, Action onPressed, float width = 0f, float height = 24f, bool accent = false, bool flat = false)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(width, height)
        };
        btn.AddThemeFontOverride("font", _uiFontBold);
        btn.AddThemeFontSizeOverride("font_size", flat ? 11 : 13);

        var norm = new StyleBoxFlat
        {
            BgColor = flat ? Colors.Transparent : new Color(0.08f, 0.11f, 0.105f, 0.85f),
            BorderColor = flat ? Colors.Transparent : new Color(0.74f, 0.61f, 0.36f, 0.72f),
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 0f
        };
        norm.SetBorderWidthAll(flat ? 0 : 1);
        norm.SetCornerRadiusAll(3);

        var hov = new StyleBoxFlat
        {
            BgColor = new Color(0.74f, 0.61f, 0.36f, 0.24f),
            BorderColor = new Color("ebd08b"),
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 0f
        };
        hov.SetBorderWidthAll(flat ? 0 : 1);
        hov.SetCornerRadiusAll(3);

        btn.AddThemeStyleboxOverride("normal", norm);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", hov);
        btn.AddThemeColorOverride("font_color", accent ? BarGold : BarMuted);
        btn.AddThemeColorOverride("font_hover_color", BarText);
        btn.AddThemeColorOverride("font_pressed_color", BarGold);
        btn.Pressed += onPressed;
        return btn;
    }

    /// <summary>GSYİH hover kartında çizilen özel çizgi/alan grafiği.</summary>
    private sealed partial class GdpChartControl : Control
    {
        private readonly Font _font;
        private List<(string Label, double Value)> _points = new();

        public GdpChartControl(Font font) => _font = font;

        public void SetData(List<(string Label, double Value)> points)
        {
            _points = new List<(string, double)>(points);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var size = Size;
            float left = 4f, right = size.X - 4f, top = 12f, bottom = size.Y - 22f;
            float w = System.Math.Max(1f, right - left);
            float h = System.Math.Max(1f, bottom - top);

            // Arka plan ızgara kutusu
            DrawRect(new Rect2(left, top, w, h), new Color(1f, 1f, 1f, 0.035f));
            for (int i = 0; i <= 3; i++)
            {
                float y = top + h * i / 3f;
                DrawLine(new Vector2(left, y), new Vector2(right, y), new Color(0.84f, 0.74f, 0.54f, 0.14f), 1f);
            }

            if (_points.Count == 0)
                return;

            double min = _points[0].Value, max = _points[0].Value;
            foreach (var p in _points)
            {
                if (p.Value < min) min = p.Value;
                if (p.Value > max) max = p.Value;
            }
            if (max - min < 1.0)
            {
                min *= 0.92;
                max *= 1.08;
                if (max - min < 1.0) { min = 0; max = 100; }
            }
            else
            {
                double pad = (max - min) * 0.15;
                min -= pad;
                max += pad;
            }

            var coords = new Vector2[_points.Count];
            if (_points.Count == 1)
            {
                float y = top + h * 0.5f;
                coords[0] = new Vector2(left + w * 0.5f, y);
                DrawLine(new Vector2(left, y), new Vector2(right, y), new Color(0.88f, 0.70f, 0.33f, 0.45f), 2f);
                DrawCircle(coords[0], 4f, new Color("e0b254"));
                DrawString(_font, new Vector2(left + 4f, top + 16f), "Aylar ilerledikçe eğri oluşur",
                    HorizontalAlignment.Left, -1, 10, new Color(0.84f, 0.74f, 0.54f, 0.65f));
            }
            else
            {
                for (int i = 0; i < _points.Count; i++)
                {
                    float x = left + w * i / (_points.Count - 1f);
                    float t = (float)((_points[i].Value - min) / (max - min));
                    float y = bottom - h * t;
                    coords[i] = new Vector2(x, y);
                }

                // Yumuşak altın alan dolgusu
                var poly = new Vector2[coords.Length + 2];
                Array.Copy(coords, poly, coords.Length);
                poly[^2] = new Vector2(coords[^1].X, bottom);
                poly[^1] = new Vector2(coords[0].X, bottom);
                DrawColoredPolygon(poly, new Color(0.88f, 0.70f, 0.33f, 0.18f));

                // Ana trend çizgisi
                DrawPolyline(coords, new Color("e0b254"), 2.2f, true);

                // Noktalar (son nokta vurgulu)
                for (int i = 0; i < coords.Length; i++)
                {
                    bool last = i == coords.Length - 1;
                    DrawCircle(coords[i], last ? 3.8f : 2.2f, last ? new Color("fff0c8") : new Color("e0b254"));
                }
            }

            // X ekseni başlangıç / güncel tarih etiketleri
            DrawString(_font, new Vector2(left, size.Y - 6f), _points[0].Label,
                HorizontalAlignment.Left, -1, 10, new Color(0.84f, 0.74f, 0.54f, 0.75f));
            if (_points.Count > 1)
            {
                DrawString(_font, new Vector2(left, size.Y - 6f), _points[^1].Label,
                    HorizontalAlignment.Right, w, 10, new Color(0.84f, 0.74f, 0.54f, 0.85f));
            }
        }
    }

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
            OffsetTop = 64f,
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
        RecordGdpSample(c);
        _gdpValue.Text = FormatUsdCompact(annualGdpUsd);
        _gdpChip.TooltipText = "";
        if (_gdpPopup != null && _gdpPopup.Visible)
            UpdateGdpPopupContent();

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

        // Nüfus
        _popValue.Text = FormatPopCompact(c.Population);
        int provCount = State.ProvincesOf(PlayerId).Count();
        _popChip.TooltipText = $"Nüfus: {c.Population.ToString("N0", Turkish)}\nEyalet: {provCount}\nOrdu: {c.Soldiers.ToString("N0", Turkish)} asker";

        // İkincil satır (sade ve okunur)
        _subArmy.Text = $"{FormatPopCompact(c.Soldiers)} asker";
        _subTax.Text = $"Vergi %{Pct(c.TaxRate)}";
        _subProvs.Text = $"{provCount} eyalet";

        // Savaşta ise ince uyarı etiketi
        int warCount = State.Diplomacy.Wars.Count(w => w.Involves(PlayerId));
        _warBadge.Visible = warCount > 0;
        if (warCount > 0) _warBadge.Text = $"Savaşta ({warCount})";

        var date = State.CurrentDate.ToCalendarDate();
        _date.Text = date.ToString("d MMM yyyy", Turkish);
        _pauseStatus.Text = _sim.IsPaused ? "(Duraklatıldı)" : "(Çalışıyor)";
        _pauseButton.Text = _sim.IsPaused ? "▶" : "❚❚";
        _speed.Text = $"{_sim.SpeedLevel}x";
        StyleSpeedPips(_sim.SpeedLevel, _sim.IsPaused);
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

    private static string FormatPopCompact(long people)
    {
        if (people >= 1_000_000_000L) return $"{(people / 1_000_000_000.0).ToString("N2", Turkish)} Mr";
        if (people >= 1_000_000L) return $"{(people / 1_000_000.0).ToString("N1", Turkish)} Mn";
        if (people >= 1_000L) return $"{(people / 1_000.0).ToString("N0", Turkish)} B";
        return people.ToString("N0", Turkish);
    }

    private static string FormatUsdExact(double value) =>
        (value < 0 ? "-$" : "$") + System.Math.Abs(value).ToString("N0", Turkish);

    private static string Millions(long people) => people >= 1_000_000
        ? $"{(people / 1_000_000.0).ToString("N1", Turkish)} milyon"
        : people.ToString("N0", Turkish);
}