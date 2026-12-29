using System;
using System.Linq;
using Godot;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Victoria 3 tarzı büyük, modüler Hükümet ve Siyaset penceresi.
/// 4 bağımsız modül sekmesine ayrılmıştır: Genel Bakış, Kabine, Yasalar ve Reformlar, Çıkar Grupları.
/// </summary>
public sealed class PoliticsWindow
{
    public enum ModuleTab { Overview, Cabinet, Laws, InterestGroups }

    private static readonly Color Gold = new("f0d494");
    private static readonly Color Ink = new("f3ead6");
    private static readonly Color Muted = new("b8c4bd");
    private static readonly Color Green = new("9fd08a");
    private static readonly Color Bad = new("e59a8c");

    private readonly Func<SimState> _state;
    private readonly Func<string, (string Leaders, string Note)> _countryLore;
    private readonly Func<string, Color, Texture2D> _getFlag;
    private readonly Func<int, Color> _provinceColor;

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
        _panel.AddThemeStyleboxOverride("panel", Box(new Color(0.055f, 0.105f, 0.095f, 0.97f), 2, 18f));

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
        _title = Text("", 22, Gold, wrap: true);
        _subtitle = Text("Hükümet ve Siyaset", 13, Muted);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);
        header.AddChild(_flag);
        header.AddChild(titles);
        header.AddChild(Btn(" ✕  Kapat ", () => _panel.Visible = false, 13));
        root.AddChild(header);

        // --- Modül Sekme Şeridi ---
        var tabBar = new HBoxContainer();
        tabBar.AddThemeConstantOverride("separation", 6);
        string[] labels = { "Genel Bakış", "Kabine ve Liderlik", "Yasalar ve Reformlar", "Çıkar Grupları" };
        for (int i = 0; i < labels.Length; i++)
        {
            var tab = (ModuleTab)i;
            var btn = Btn(labels[i], () =>
            {
                _activeTab = tab;
                Refresh();
            }, 13);
            btn.ToggleMode = true;
            btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _tabButtons[i] = btn;
            tabBar.AddChild(btn);
        }
        root.AddChild(tabBar);

        // --- Kaydırılabilir Modül İçeriği ---
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 10);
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
        _subtitle.Text = $"Hükümet ve Siyaset  •  {RegimeNameTr(c.Regime)}";

        for (int i = 0; i < _tabButtons.Length; i++)
            _tabButtons[i].SetPressedNoSignal(i == (int)_activeTab);

        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        switch (_activeTab)
        {
            case ModuleTab.Overview: BuildOverviewModule(st, c); break;
            case ModuleTab.Cabinet: BuildCabinetModule(c); break;
            case ModuleTab.Laws: BuildLawsModule(c); break;
            case ModuleTab.InterestGroups: BuildInterestGroupsModule(c); break;
        }
    }

    // --------------------------------------------------------- Modül 1: Genel Bakış

    private void BuildOverviewModule(SimState st, CountryState c)
    {
        var (loreLeaders, note) = _countryLore(c.DisplayName);
        var (hosName, hogName) = ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);

        var cols = Columns();
        var left = Col();
        var right = Col();

        var leadCard = Card("DEVLET YÖNETİMİ VE LİDERLİK", out var lc);
        var lg = Grid();
        Row(lg, "Rejim", RegimeNameTr(c.Regime));
        Row(lg, c.HeadOfState.Title, hosName);
        Row(lg, c.HeadOfGovernment.Title, hogName);
        Row(lg, "Statü", c.IsSubject ? $"Bağlı Devlet ({st.Countries[c.OverlordId].DisplayName})" : "Bağımsız Egemen Devlet");
        lc.AddChild(lg);
        if (!string.IsNullOrWhiteSpace(note))
            lc.AddChild(Text(note, 12, Muted, wrap: true));
        left.AddChild(leadCard);

        var stabCard = Card("SİYASİ İSTİKRAR VE MEŞRUİYET", out var sc);
        int stabPct = Pct(c.Stability);
        AddMeter(sc, "İstikrar", stabPct, 16f);
        int legitPct = Pct(c.HeadOfState.Legitimacy);
        if (legitPct <= 0) legitPct = System.Math.Clamp(stabPct + 12, 20, 95);
        AddMeter(sc, "Hükümdar / Hükümet Meşruiyeti", legitPct, 14f);
        left.AddChild(stabCard);

        var sysCard = Card("YÖNETİM SİSTEMİ", out var sysc);
        sysc.AddChild(Text(RegimeNameTr(c.Regime), 17, Ink));
        sysc.AddChild(Text(RegimeDescTr(c.Regime), 12, Muted, wrap: true));
        right.AddChild(sysCard);

        var instCard = Card("HÜKÜMET VE SİYASİ YAPI (1792)", out var ic);
        var ig = Grid();
        Row(ig, "Yürütme", c.Regime == RegimeType.AbsoluteMonarchy ? "Saray ve Divan / Kabine" : "Hükümet / Meclis");
        Row(ig, "Yasama", c.Regime is RegimeType.ParliamentaryRepublic or RegimeType.ConstitutionalMonarchy ? "Temsili Meclis" : "Ferman / Hükümdar İradesi");
        Row(ig, "Devlet Başkanı", c.HeadOfState.Title);
        Row(ig, "Yürütme Başı", c.HeadOfGovernment.Title);
        ic.AddChild(ig);
        right.AddChild(instCard);

        cols.AddChild(left);
        cols.AddChild(right);
        _body.AddChild(cols);
    }

    // --------------------------------------------------------- Modül 2: Kabine ve Liderlik

    private void BuildCabinetModule(CountryState c)
    {
        var (loreLeaders, _) = _countryLore(c.DisplayName);
        var (hosName, hogName) = ResolveLeaderNames(loreLeaders, c.HeadOfState, c.HeadOfGovernment);

        var cols = Columns();
        var left = Col();
        var right = Col();

        left.AddChild(BuildLeaderCard("DEVLET BAŞKANI", c.HeadOfState, hosName, c.Stability));
        right.AddChild(BuildLeaderCard("YÜRÜTME BAŞI", c.HeadOfGovernment, hogName, c.Stability));

        cols.AddChild(left);
        cols.AddChild(right);
        _body.AddChild(cols);

        var councilCard = Card("YÜRÜTME KURULU VE YETKİ DAĞILIMI", out var cc);
        var g = Grid();
        Row(g, "Devlet İdaresi", c.Tag == "OTT" ? "Dîvân-ı Hümâyûn (Bâb-ı Âli)" : "Kraliyet / Devlet Kabinesi");
        Row(g, "Atama Usulü", c.Regime == RegimeType.ParliamentaryRepublic ? "Meclis Güvenoyu" : "Hükümdar Takdiri");
        Row(g, "Dönem / Geçiş", c.IsTransitionEraActive ? "Aktif Reform / Geçiş Çağı" : "Klasik Düzen");
        cc.AddChild(g);
        _body.AddChild(councilCard);
    }

    private PanelContainer BuildLeaderCard(string heading, LeaderState l, string resolvedName, Fixed64 stability)
    {
        var card = Card(heading, out var box);
        box.AddChild(Text(resolvedName, 19, Ink, wrap: true));
        box.AddChild(Text(l.Title, 12, Muted));

        int admin = Pct(l.AdministrativeSkill);
        if (admin <= 0) admin = 55;
        int reform = Pct(l.ReformInclination);
        if (reform <= 0) reform = 40;
        int legit = Pct(l.Legitimacy);
        if (legit <= 0) legit = System.Math.Clamp(Pct(stability) + 8, 25, 95);

        AddMeter(box, "İdari Yetkinlik", admin, 12f);
        AddMeter(box, "Reform Eğilimi", reform, 12f);
        AddMeter(box, "Meşruiyet", legit, 12f);
        return card;
    }

    // --------------------------------------------------------- Modül 3: Yasalar ve Reformlar

    private void BuildLawsModule(CountryState c)
    {
        var cols = Columns();
        var left = Col();
        var right = Col();

        var govLaw = Card("YÖNETİM VE İKTİDAR YASALARI", out var gl);
        var g1 = Grid();
        Row(g1, "Yönetim İlkeleri", RegimeNameTr(c.Regime));
        Row(g1, "Güç Dağılımı", c.Regime == RegimeType.AbsoluteMonarchy ? "Otokrasi" : (c.Regime == RegimeType.ConstitutionalMonarchy ? "Sınırlı Temsil" : "Seçimli Meclis"));
        Row(g1, "Vatandaşlık", c.Tag == "OTT" ? "Millet Sistemi" : "Geleneksel Tevaa / Yurttaş");
        Row(g1, "Din ve Devlet", c.Tag == "OTT" ? "Şer'i ve Örfi Hukuk" : "Devlet Kilisesi / Geleneksel");
        gl.AddChild(g1);
        left.AddChild(govLaw);

        var secLaw = Card("HUKUK VE İDARİ DÜZEN", out var sl);
        var g2 = Grid();
        Row(g2, "Bürokrasi", "Atamalı Bürokrasi");
        Row(g2, "Yerel Yönetim", c.Tag == "OTT" ? "Eyalet ve Sancak Sistemi" : "Eyalet / İdari Bölge");
        Row(g2, "Sansür ve Basın", c.Regime == RegimeType.ParliamentaryRepublic ? "Sınırlı Basın Özgürlüğü" : "Devlet Denetimi");
        Row(g2, "Reform Eğilimi", c.Tag == "OTT" ? "Nizam-ı Cedid Hazırlığı" : "Dönem Statükosu");
        sl.AddChild(g2);
        right.AddChild(secLaw);

        cols.AddChild(left);
        cols.AddChild(right);
        _body.AddChild(cols);

        var noteCard = Card("REFORM DURUMU", out var nc);
        nc.AddChild(Text("Yasa değiştirme ve meclis oylaması mekanikleri sonraki aşamada bu modüle bağlanacaktır.", 12, Muted, wrap: true));
        _body.AddChild(noteCard);
    }

    // --------------------------------------------------------- Modül 4: Çıkar Grupları

    private void BuildInterestGroupsModule(CountryState c)
    {
        bool isOtt = c.Tag == "OTT";
        var groups = isOtt
            ? new (string Name, string Role, int Clout, string Stance)[]
            {
                ("Saray ve Hânedan", "Mutlak otorite ve merkezi reformlar", 28, "Sadık"),
                ("Bâb-ı Âli (Bürokrasi)", "Divan ve taşra yönetimi", 22, "Reformcu"),
                ("Ulema", "Hukuk, eğitim ve dini meşruiyet", 19, "Muhafazakâr"),
                ("Yeniçeri ve Ordu", "Askerî güç ve başkent dengesi", 18, "Gelenekçi"),
                ("Âyân ve Eşraf", "Eyalet ileri gelenleri ve yerel güç", 13, "Özerklikçi")
            }
            : new (string Name, string Role, int Clout, string Stance)[]
            {
                ("Hükümdar / Saray", "Yürütme ve hanedan çıkarları", 28, "Merkeziyetçi"),
                ("Soylular ve Toprak Sahipleri", "Geleneksel imtiyaz ve taşra", 24, "Muhafazakâr"),
                ("Bürokrasi ve İdareciler", "Devlet çarkı ve vergi düzeni", 18, "Düzen Yanlısı"),
                ("Ruhban Sınıfı", "Eğitim ve toplumsal meşruiyet", 16, "Gelenekçi"),
                ("Ordu Komutanlığı", "Savunma ve askerî harcamalar", 14, "Sadık")
            };

        var cols = Columns();
        var left = Col();
        var right = Col();

        for (int i = 0; i < groups.Length; i++)
        {
            var g = groups[i];
            var card = Card(g.Name.ToUpperInvariant(), out var box);
            box.AddChild(Text(g.Role, 12, Muted, wrap: true));
            AddMeter(box, $"Siyasi Etki (%{g.Clout})  •  Tutum: {g.Stance}", g.Clout, 12f);
            if (i % 2 == 0) left.AddChild(card);
            else right.AddChild(card);
        }

        cols.AddChild(left);
        cols.AddChild(right);
        _body.AddChild(cols);
    }

    // --------------------------------------------------------- Yardımcılar

    private static HBoxContainer Columns()
    {
        var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 14);
        return h;
    }

    private static VBoxContainer Col()
    {
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 12);
        return v;
    }

    private static PanelContainer Card(string heading, out VBoxContainer content)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", Box(new Color(0.08f, 0.15f, 0.132f, 0.94f), 1, 14f));
        content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 6);
        content.AddChild(Text(heading, 12, Gold));
        card.AddChild(content);
        return card;
    }

    private static void AddMeter(VBoxContainer parent, string label, int value, float height)
    {
        var col = value >= 60 ? new Color("4f9654") : (value >= 35 ? new Color("c89d42") : new Color("b0463c"));
        var txtCol = value >= 60 ? Green : (value >= 35 ? Gold : Bad);
        parent.AddChild(Text(label.Contains('%') ? label : $"{label}: %{value}", 13, txtCol));

        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = value,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0f, height)
        };
        var bg = new StyleBoxFlat { BgColor = new Color(0.04f, 0.07f, 0.06f, 0.95f) };
        bg.SetCornerRadiusAll(3);
        var fg = new StyleBoxFlat { BgColor = col };
        fg.SetCornerRadiusAll(3);
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        parent.AddChild(bar);
    }

    private static (string Hos, string Hog) ResolveLeaderNames(string loreLeaders, LeaderState hos, LeaderState hog)
    {
        string hosName = StripPrefix(hos.DisplayName is { Length: > 0 } h && h != "—" ? h : "", hos.Title);
        string hogName = StripPrefix(hog.DisplayName is { Length: > 0 } g && g != "—" ? g : "", hog.Title);
        if ((hosName.Length == 0 || hogName.Length == 0) && !string.IsNullOrWhiteSpace(loreLeaders))
        {
            var parts = loreLeaders.Split('•', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (hosName.Length == 0 && parts.Length >= 1) hosName = StripPrefix(parts[0], hos.Title);
            if (hogName.Length == 0 && parts.Length >= 2) hogName = StripPrefix(parts[1], hog.Title);
        }
        return (hosName.Length > 0 ? hosName : "Bilinmiyor", hogName.Length > 0 ? hogName : "—");
    }

    private static string StripPrefix(string raw, string title)
    {
        string s = raw.Trim();
        int colon = s.IndexOf(':');
        if (colon >= 0 && colon < s.Length - 1)
            return s[(colon + 1)..].Trim();
        if (!string.IsNullOrWhiteSpace(title) && s.StartsWith(title, StringComparison.OrdinalIgnoreCase))
            return s[title.Length..].TrimStart(':', ' ', '-');
        return s;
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

    private static int Pct(Fixed64 value) => (int)System.Math.Round(value.Raw * 100.0 / Fixed64.OneRaw);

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
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", size);
        button.AddThemeStyleboxOverride("normal", Box(new Color(0.11f, 0.18f, 0.155f, 0.96f), 1, 6f));
        button.AddThemeStyleboxOverride("hover", Box(new Color(0.20f, 0.30f, 0.24f, 0.98f), 1, 6f));
        button.AddThemeStyleboxOverride("pressed", Box(new Color(0.36f, 0.28f, 0.12f, 0.98f), 1, 6f));
        button.AddThemeColorOverride("font_color", Ink);
        button.Pressed += onPressed;
        return button;
    }

    private static GridContainer Grid()
    {
        var g = new GridContainer { Columns = 2 };
        g.AddThemeConstantOverride("h_separation", 18);
        g.AddThemeConstantOverride("v_separation", 5);
        return g;
    }

    private static void Row(GridContainer g, string key, string value)
    {
        g.AddChild(Text(key, 12, Muted));
        var v = Text(value, 12, Ink, wrap: true);
        v.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        g.AddChild(v);
    }
}
