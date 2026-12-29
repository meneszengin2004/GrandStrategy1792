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
    private static readonly Color Gold = new("f0d494");
    private static readonly Color Ink = new("f3ead6");
    private static readonly Color Muted = new("b8c4bd");
    private static readonly Color Green = new("9fd08a");
    private static readonly Color Bad = new("e59a8c");

    private SimulationBridge _sim = null!;
    private HudInfo _info = null!;
    private Action _onChanged = () => { };

    private TextureButton _flagButton = null!;
    private ShaderMaterial? _flagMat;
    private Label _date = null!, _speed = null!;
    private Button _pauseButton = null!;
    private PanelContainer _panel = null!;
    private Label _title = null!, _subtitle = null!;
    private TextureRect _panelFlag = null!;
    private ColorRect _chip = null!;
    private readonly Dictionary<string, Texture2D> _flagCache = new();
    private VBoxContainer _body = null!;
    private TextureButton _govButton = null!;
    private PanelContainer _govPanel = null!;
    private TextureRect _govFlag = null!;
    private Label _govTitle = null!, _govSubtitle = null!;
    private VBoxContainer _govBody = null!;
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
        BuildGovSidebar();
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

    private static StyleBoxFlat Box(Color bg, int border = 1, float margin = 10f)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = new Color(0.68f, 0.54f, 0.30f, 0.88f) };
        box.SetBorderWidthAll(border);
        box.SetCornerRadiusAll(4);
        box.SetContentMarginAll(margin);
        return box;
    }

    private static Label Text(string text, int size, Color color, bool wrap = false)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return label;
    }

    private static Button Btn(string text, Action onPressed, int size = 13)
    {
        // FocusMode None: Boşluk tuşu odaktaki düğmeye değil duraklatmaya gitsin.
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", size);
        button.AddThemeStyleboxOverride("normal", Box(new Color(0.14f, 0.20f, 0.17f, 0.95f), 1, 5f));
        button.AddThemeStyleboxOverride("hover", Box(new Color(0.24f, 0.32f, 0.25f, 0.98f), 1, 5f));
        button.AddThemeStyleboxOverride("pressed", Box(new Color(0.38f, 0.30f, 0.14f, 0.98f), 1, 5f));
        button.AddThemeStyleboxOverride("disabled", Box(new Color(0.12f, 0.13f, 0.12f, 0.80f), 1, 5f));
        button.AddThemeColorOverride("font_color", Ink);
        button.Pressed += onPressed;
        return button;
    }

    private void BuildCornerHud()
    {
        // Sol üst: Victoria 3 tarzı pirinç direkte dalgalanan 4K ülke bayrağı (kutu/çerçeve ve istatistik yok)
        var flagRoot = new Control
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            CustomMinimumSize = new Vector2(74f, 68f),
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
            Size = new Vector2(64f, 48f),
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
                Size = new Vector2(12f, 68f),
                Texture = GD.Load<Texture2D>("res://assets/ui/flagpole_brass.png"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = Control.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            flagRoot.AddChild(pole);
        }

        AddChild(flagRoot);

        // Sağ üst: Kompakt tarih ve hız kontrolleri
        var rightCard = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            OffsetLeft = -332f,
            OffsetRight = -12f,
            OffsetTop = 10f
        };
        rightCard.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.068f, 0.052f, 0.90f), 1, 6f));

        var rightRow = new HBoxContainer();
        rightRow.AddThemeConstantOverride("separation", 6);
        _date = Text("", 14, Gold);
        _date.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _pauseButton = Btn("", TogglePause, 12);
        _pauseButton.CustomMinimumSize = new Vector2(86f, 0f);
        _speed = Text("", 13, Muted);
        rightRow.AddChild(_date);
        rightRow.AddChild(_pauseButton);
        rightRow.AddChild(Btn(" − ", () => ChangeSpeed(-1), 12));
        rightRow.AddChild(_speed);
        rightRow.AddChild(Btn(" + ", () => ChangeSpeed(1), 12));
        rightCard.AddChild(rightRow);
        AddChild(rightCard);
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
            OffsetLeft = -424f,
            OffsetRight = -12f,
            OffsetTop = 64f,
            OffsetBottom = -50f,
            Visible = false
        };
        _panel.AddThemeStyleboxOverride("panel", Box(new Color(0.07f, 0.125f, 0.112f, 0.95f), 2, 12f));

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);

        var header = new HBoxContainer();
        _chip = new ColorRect { CustomMinimumSize = new Vector2(6f, 36f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _panelFlag = new TextureRect
        {
            CustomMinimumSize = new Vector2(45f, 30f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var titles = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _title = Text("", 17, Gold, wrap: true);
        _subtitle = Text("", 12, Muted, wrap: true);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);
        header.AddChild(_chip);
        header.AddChild(_panelFlag);
        header.AddChild(titles);
        header.AddChild(Btn(" ✕ ", () => { _panel.Visible = false; _pid = -1; SelectionChanged?.Invoke(-1); }));
        column.AddChild(header);

        var tabs = new HBoxContainer();
        string[] names = { "Eyalet", "Devlet", "Diplomasi" };
        for (int i = 0; i < 3; i++)
        {
            var tab = (Tab)i;
            _tabs[i] = Btn(names[i], () => { _tab = tab; _pendingConfirm = ""; _feedback = ""; Refresh(); });
            _tabs[i].ToggleMode = true;
            _tabs[i].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tabs.AddChild(_tabs[i]);
        }
        column.AddChild(tabs);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_body);
        column.AddChild(scroll);
        _panel.AddChild(column);
        AddChild(_panel);
    }

    private void BuildGovSidebar()
    {
        // Sol yan kenar: Hükümet ve Siyaset dairesel madalyon düğmesi
        _govButton = new TextureButton
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            OffsetLeft = 8f,
            OffsetTop = 92f,
            Size = new Vector2(44f, 44f),
            CustomMinimumSize = new Vector2(44f, 44f),
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            FocusMode = Control.FocusModeEnum.None,
            TooltipText = "Hükümet ve Siyaset",
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        if (ResourceLoader.Exists("res://assets/ui/icon_politics.png"))
            _govButton.TextureNormal = GD.Load<Texture2D>("res://assets/ui/icon_politics.png");
        if (ResourceLoader.Exists("res://assets/ui/icon_politics_hover.png"))
            _govButton.TextureHover = GD.Load<Texture2D>("res://assets/ui/icon_politics_hover.png");
        _govButton.Pressed += ToggleGovPanel;
        AddChild(_govButton);

        // Büyük açılır pencere: Yalnızca Hükümet ve Siyaset (Victoria 3 koyu zümrüt + antik altın stil)
        _govPanel = new PanelContainer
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
        _govPanel.AddThemeStyleboxOverride("panel", Box(new Color(0.055f, 0.105f, 0.095f, 0.97f), 2, 18f));

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 12);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 14);
        _govFlag = new TextureRect
        {
            CustomMinimumSize = new Vector2(66f, 44f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = Control.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var titles = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        _govTitle = Text("", 22, Gold, wrap: true);
        _govSubtitle = Text("Hükümet ve Siyaset", 13, Muted);
        titles.AddChild(_govTitle);
        titles.AddChild(_govSubtitle);
        header.AddChild(_govFlag);
        header.AddChild(titles);
        header.AddChild(Btn(" ✕  Kapat ", () => _govPanel.Visible = false, 13));
        col.AddChild(header);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _govBody = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _govBody.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_govBody);
        col.AddChild(scroll);

        _govPanel.AddChild(col);
        AddChild(_govPanel);
    }

    private void ToggleGovPanel()
    {
        _govPanel.Visible = !_govPanel.Visible;
        if (_govPanel.Visible)
            RefreshGovPanel();
    }

    private static string RegimeNameTr(RegimeType r) => r switch
    {
        RegimeType.AbsoluteMonarchy => "Mutlak Monarşi",
        RegimeType.ConstitutionalMonarchy => "Meşruti Monarşi",
        RegimeType.Shogunate => "Şogunluk",
        RegimeType.ParliamentaryRepublic => "Parlamenter Cumhuriyet",
        RegimeType.PresidentialRepublic => "Başkanlık Cumhuriyeti",
        RegimeType.CouncilRepublic => "Konsey Cumhuriyeti",
        _ => r.ToString()
    };

    private static string RegimeDescTr(RegimeType r) => r switch
    {
        RegimeType.AbsoluteMonarchy => "Egemenlik doğrudan hükümdarda toplanır; yasama ve yürütme saray ile divan/kabine aracılığıyla yürütülür.",
        RegimeType.ConstitutionalMonarchy => "Hükümdarın yetkileri anayasa veya parlamento ile sınırlandırılmıştır; yürütme kabine tarafından paylaşılır.",
        RegimeType.Shogunate => "Merkezi otorite askerî şogunluk tarafından temsil edilir; bölgesel beyler (daimyolar) yarı özerktir.",
        RegimeType.ParliamentaryRepublic => "Devlet başkanı sınırlı yetkiye sahiptir; yürütme meclise karşı sorumlu hükümet tarafından yönetilir.",
        RegimeType.PresidentialRepublic => "Halk/seçiciler tarafından belirlenen başkan yürütmenin başıdır; yasama organı dengeleyici rol oynar.",
        RegimeType.CouncilRepublic => "Siyasi otorite kolektif konseyler ve meclisler eliyle kullanılır.",
        _ => ""
    };

    private static (string Hos, string Hog) ResolveLeaderNames(string loreLeaders, LeaderState hos, LeaderState hog)
    {
        string hosName = hos.DisplayName is { Length: > 0 } h && h != "—" ? h : "";
        string hogName = hog.DisplayName is { Length: > 0 } g && g != "—" ? g : "";
        if ((hosName.Length == 0 || hogName.Length == 0) && !string.IsNullOrWhiteSpace(loreLeaders))
        {
            var parts = loreLeaders.Split('•', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (hosName.Length == 0 && parts.Length >= 1) hosName = parts[0];
            if (hogName.Length == 0 && parts.Length >= 2) hogName = parts[1];
        }
        return (hosName.Length > 0 ? hosName : "Bilinmiyor", hogName.Length > 0 ? hogName : "—");
    }

    private ProgressBar MakeBar(int value, Color fillColor, float height = 14f)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = value,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, height)
        };
        var barBg = new StyleBoxFlat { BgColor = new Color(0.04f, 0.07f, 0.06f, 0.95f) };
        barBg.SetCornerRadiusAll(3);
        var barFg = new StyleBoxFlat { BgColor = fillColor };
        barFg.SetCornerRadiusAll(3);
        bar.AddThemeStyleboxOverride("background", barBg);
        bar.AddThemeStyleboxOverride("fill", barFg);
        return bar;
    }

    private void RefreshGovPanel()
    {
        if (!_govPanel.Visible) return;
        var c = State.Countries[PlayerId];
        var homePid = State.ProvincesOf(PlayerId).FirstOrDefault()?.Pid ?? -1;
        var fallback = homePid >= 0 ? _info.ProvinceColor(homePid) : new Color("9e3430");
        _govFlag.Texture = GetFlagTexture(c.Tag, fallback);
        _govTitle.Text = c.DisplayName;
        _govSubtitle.Text = $"Hükümet ve Siyaset  •  {RegimeNameTr(c.Regime)}";

        foreach (var child in _govBody.GetChildren())
        {
            _govBody.RemoveChild(child);
            child.QueueFree();
        }

        var (loreLeaders, note) = _info.CountryLore(c.DisplayName);
        var (hosName, hogName) = ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);

        // İki sütunlu geniş hükümet & siyaset yerleşimi
        var columns = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 14);

        // --- SOL SÜTUN: Devlet Yönetimi, Liderler ve İstikrar ---
        var leftCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        leftCol.AddThemeConstantOverride("separation", 12);

        var leadCard = new PanelContainer();
        leadCard.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.15f, 0.132f, 0.94f), 1, 14f));
        var leadCol = new VBoxContainer();
        leadCol.AddThemeConstantOverride("separation", 6);
        leadCol.AddChild(Text("DEVLET YÖNETİMİ VE LİDERLİK", 13, Gold));
        var leadGrid = Grid();
        Row(leadGrid, "Rejim", RegimeNameTr(c.Regime));
        Row(leadGrid, c.HeadOfState.Title, hosName);
        Row(leadGrid, c.HeadOfGovernment.Title, hogName);
        Row(leadGrid, "Statü", c.IsSubject ? $"Bağlı Devlet ({State.Countries[c.OverlordId].DisplayName})" : "Bağımsız Egemen Devlet");
        leadCol.AddChild(leadGrid);
        if (!string.IsNullOrWhiteSpace(note))
            leadCol.AddChild(Text(note, 12, Muted, wrap: true));
        leadCard.AddChild(leadCol);
        leftCol.AddChild(leadCard);

        var stabCard = new PanelContainer();
        stabCard.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.15f, 0.132f, 0.94f), 1, 14f));
        var stabCol = new VBoxContainer();
        stabCol.AddThemeConstantOverride("separation", 6);
        stabCol.AddChild(Text("SİYASİ İSTİKRAR VE MEŞRUİYET", 13, Gold));

        int stabPct = Pct(c.Stability);
        stabCol.AddChild(Text($"İstikrar: %{stabPct}", 14, stabPct >= 60 ? Green : (stabPct >= 35 ? Gold : Bad)));
        stabCol.AddChild(MakeBar(stabPct, stabPct >= 60 ? new Color("4f9654") : (stabPct >= 35 ? new Color("c89d42") : new Color("b0463c")), 16f));

        int legitPct = Pct(c.HeadOfState.Legitimacy);
        if (legitPct <= 0) legitPct = System.Math.Clamp(stabPct + 12, 20, 95);
        stabCol.AddChild(Text($"Hükümdar / Hükümet Meşruiyeti: %{legitPct}", 14, legitPct >= 60 ? Green : (legitPct >= 35 ? Gold : Bad)));
        stabCol.AddChild(MakeBar(legitPct, legitPct >= 60 ? new Color("5a9470") : (legitPct >= 35 ? new Color("c89d42") : new Color("b0463c")), 14f));

        stabCard.AddChild(stabCol);
        leftCol.AddChild(stabCard);

        // --- SAĞ SÜTUN: Rejim Sistemi ve Siyasi Kurumlar ---
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 12);

        var sysCard = new PanelContainer();
        sysCard.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.15f, 0.132f, 0.94f), 1, 14f));
        var sysCol = new VBoxContainer();
        sysCol.AddThemeConstantOverride("separation", 6);
        sysCol.AddChild(Text("YÖNETİM SİSTEMİ", 13, Gold));
        sysCol.AddChild(Text(RegimeNameTr(c.Regime), 17, Ink));
        sysCol.AddChild(Text(RegimeDescTr(c.Regime), 12, Muted, wrap: true));
        sysCard.AddChild(sysCol);
        rightCol.AddChild(sysCard);

        var instCard = new PanelContainer();
        instCard.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.15f, 0.132f, 0.94f), 1, 14f));
        var instCol = new VBoxContainer();
        instCol.AddThemeConstantOverride("separation", 6);
        instCol.AddChild(Text("HÜKÜMET VE SİYASİ YAPI (1792)", 13, Gold));
        var instGrid = Grid();
        Row(instGrid, "Yürütme", c.Regime == RegimeType.AbsoluteMonarchy ? "Saray ve Divan / Kabine" : "Hükümet / Meclis");
        Row(instGrid, "Yasama", c.Regime is RegimeType.ParliamentaryRepublic or RegimeType.ConstitutionalMonarchy ? "Temsili Meclis" : "Ferman / Hükümdar İradesi");
        Row(instGrid, "Başkanlık Unvanı", c.HeadOfState.Title);
        Row(instGrid, "Yürütme Unvanı", c.HeadOfGovernment.Title);
        instCol.AddChild(instGrid);
        instCard.AddChild(instCol);
        rightCol.AddChild(instCard);

        columns.AddChild(leftCol);
        columns.AddChild(rightCol);
        _govBody.AddChild(columns);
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
        RefreshGovPanel();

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
            _tabs[i].SetPressedNoSignal(i == (int)_tab);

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

    private void Heading(string text) => _body.AddChild(Text(text, 14, Gold));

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

    private static string Millions(long people) => people >= 1_000_000
        ? $"{(people / 1_000_000.0).ToString("N1", Turkish)} milyon"
        : people.ToString("N0", Turkish);
}
