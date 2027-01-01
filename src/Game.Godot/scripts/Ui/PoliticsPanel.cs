using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using GrandStrategy.GodotBridge;
using GrandStrategy.Sim.Core.Commands;
using GrandStrategy.Sim.Core.Math;
using GrandStrategy.Sim.Core.State;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Tüm devletler için genel geçer SİYASET paneli.
/// 4 üst başlık: Umumi Bakış, Hükümet, Bürokratik Hiyerarşi, Zümreler ve Çıkar Grupları.
/// </summary>
public partial class PoliticsPanel : PanelContainer
{
    public enum PoliticsTab
    {
        Overview = 0,
        Government = 1,
        Bureaucracy = 2,
        Factions = 3
    }

    private static readonly CultureInfo Turkish = new("tr-TR");

    private static readonly (PoliticsTab Tab, string Title, string IconSlug)[] Tabs =
    {
        (PoliticsTab.Overview, "Umumi Bakış", "tab_overview"),
        (PoliticsTab.Government, "Hükümet", "tab_cabinet"),
        (PoliticsTab.Bureaucracy, "Bürokratik Hiyerarşi", "tab_laws"),
        (PoliticsTab.Factions, "Zümreler ve Çıkar Grupları", "tab_groups")
    };

    private SimulationBridge _sim = null!;
    private HudInfo _info = null!;
    private Func<string, Color, Texture2D> _flagLoader = null!;
    private Action _onChanged = () => { };

    private TextureRect _headerFlag = null!;
    private Label _headerCountry = null!;
    private Label _headerSubtitle = null!;
    private readonly Button[] _tabButtons = new Button[4];
    private VBoxContainer _content = null!;
    private Label _feedbackLabel = null!;

    private PoliticsTab _activeTab = PoliticsTab.Overview;
    private string _feedback = "";

    private SimState State => _sim.State;
    private int PlayerId => State.PlayerCountryId;

    public void Setup(SimulationBridge sim, HudInfo info, Func<string, Color, Texture2D> flagLoader, Action onChanged)
    {
        _sim = sim;
        _info = info;
        _flagLoader = flagLoader;
        _onChanged = onChanged;

        Name = "PoliticsPanel";
        Visible = false;
        Theme = FermanTheme.GetSharedTheme();

        // Ekranın ortasında geniş, ferah ferman paneli (tüm çözünürlüklerde dengeli)
        AnchorLeft = 0.08f;
        AnchorRight = 0.92f;
        AnchorTop = 0.09f;
        AnchorBottom = 0.91f;
        OffsetLeft = 0f;
        OffsetRight = 0f;
        OffsetTop = 0f;
        OffsetBottom = 0f;
        MouseFilter = MouseFilterEnum.Stop;

        AddThemeStyleboxOverride("panel", FermanTheme.ParchmentBox(FermanTheme.IznikCobalt, borderW: 2, margin: 0f, shadow: 10));

        BuildShell();
    }

    public void Open(PoliticsTab tab = PoliticsTab.Overview)
    {
        _activeTab = tab;
        _feedback = "";
        Visible = true;
        Refresh();
    }

    public void Toggle()
    {
        if (Visible)
            Visible = false;
        else
            Open(_activeTab);
    }

    public void Close() => Visible = false;

    public void RefreshIfVisible()
    {
        if (Visible)
            Refresh();
    }

    // ------------------------------------------------------------------ kabuk

    private void BuildShell()
    {
        var layers = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        layers.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layers.AddChild(FermanTheme.BuildParchmentBackdrop(withCompass: true, compassAlpha: 0.11f, compassScale: 0.82f));

        var col = new VBoxContainer();
        col.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        col.AddThemeConstantOverride("separation", 0);

        // --- Üst başlık bandı (SİYASET + aktif devlet bilgisi + kapat) ---
        var hdrBand = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hdrBand.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = FermanTheme.IznikNavy,
            BorderColor = FermanTheme.GoldBright,
            BorderWidthBottom = 2,
            ContentMarginLeft = 16f,
            ContentMarginRight = 14f,
            ContentMarginTop = 10f,
            ContentMarginBottom = 10f
        });

        var hdrRow = new HBoxContainer();
        hdrRow.AddThemeConstantOverride("separation", 12);

        if (ResourceLoader.Exists("res://assets/ui/icon_politics.png"))
        {
            hdrRow.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>("res://assets/ui/icon_politics.png"),
                CustomMinimumSize = new Vector2(36f, 36f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.Linear,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore
            });
        }

        _headerFlag = new TextureRect
        {
            CustomMinimumSize = new Vector2(48f, 32f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore
        };
        hdrRow.AddChild(_headerFlag);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 1);
        var sectionLbl = FermanTheme.DisplayLabel("SİYASET", 18, FermanTheme.GoldLight, shadow: true);
        _headerCountry = FermanTheme.BodyLabel("", 14, FermanTheme.InkOnDark, bold: true);
        _headerSubtitle = FermanTheme.BodyLabel("", 12, new Color(0.88f, 0.82f, 0.68f, 0.88f));
        var subRow = new HBoxContainer();
        subRow.AddThemeConstantOverride("separation", 10);
        subRow.AddChild(_headerCountry);
        subRow.AddChild(FermanTheme.BodyLabel("•", 12, FermanTheme.GoldBright));
        subRow.AddChild(_headerSubtitle);
        titleCol.AddChild(sectionLbl);
        titleCol.AddChild(subRow);
        hdrRow.AddChild(titleCol);

        var closeBtn = FermanTheme.StyledButton(" ✕ ", Close, danger: true, size: 13);
        closeBtn.CustomMinimumSize = new Vector2(34f, 30f);
        closeBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        hdrRow.AddChild(closeBtn);

        hdrBand.AddChild(hdrRow);
        col.AddChild(hdrBand);

        // --- 4 Üst Başlık Sekme Çubuğu ---
        var tabBar = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tabBar.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = FermanTheme.ParchmentCard,
            BorderColor = FermanTheme.BrassSoft,
            BorderWidthBottom = 1,
            ContentMarginLeft = 14f,
            ContentMarginRight = 14f,
            ContentMarginTop = 7f,
            ContentMarginBottom = 7f
        });

        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 8);
        for (int i = 0; i < Tabs.Length; i++)
        {
            var (tab, title, iconSlug) = Tabs[i];
            var btn = new Button
            {
                Text = title,
                ToggleMode = true,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0f, 36f),
                ExpandIcon = true
            };
            btn.AddThemeFontOverride("font", FermanTheme.DisplayFont);
            btn.AddThemeFontSizeOverride("font_size", 12);
            var tabTex = FermanTheme.TabIcon(iconSlug);
            if (tabTex != null)
            {
                btn.Icon = tabTex;
                btn.AddThemeConstantOverride("icon_max_width", 20);
                btn.AddThemeConstantOverride("h_separation", 7);
            }
            btn.Pressed += () =>
            {
                _activeTab = tab;
                _feedback = "";
                Refresh();
            };
            _tabButtons[i] = btn;
            tabRow.AddChild(btn);
        }
        tabBar.AddChild(tabRow);
        col.AddChild(tabBar);
        col.AddChild(FermanTheme.Flourish(12f));

        // --- Kaydırılabilir içerik alanı ---
        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 20);
        pad.AddThemeConstantOverride("margin_right", 20);
        pad.AddThemeConstantOverride("margin_top", 8);
        pad.AddThemeConstantOverride("margin_bottom", 14);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };

        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_content);
        pad.AddChild(scroll);
        col.AddChild(pad);

        _feedbackLabel = FermanTheme.BodyLabel("", 13, FermanTheme.BadText, bold: true, wrap: true);
        _feedbackLabel.Visible = false;
        col.AddChild(_feedbackLabel);

        layers.AddChild(col);
        AddChild(layers);
    }

    // ------------------------------------------------------------------ yenileme

    public void Refresh()
    {
        if (!State.Countries.TryGetValue(PlayerId, out var c))
            return;

        var homePid = State.ProvincesOf(PlayerId).FirstOrDefault()?.Pid ?? -1;
        var fallback = homePid >= 0 ? _info.ProvinceColor(homePid) : FermanTheme.SealCrimson;
        _headerFlag.Texture = _flagLoader(c.Tag, fallback);
        _headerCountry.Text = c.DisplayName;
        _headerSubtitle.Text = RegimeLabel(c);

        // Sekme vurguları
        for (int i = 0; i < _tabButtons.Length; i++)
        {
            bool active = (int)_activeTab == i;
            var btn = _tabButtons[i];
            btn.SetPressedNoSignal(active);
            btn.AddThemeStyleboxOverride("normal", active
                ? FermanTheme.Box(FermanTheme.IznikNavy, FermanTheme.GoldBright, 1, 8f, 3)
                : FermanTheme.Box(FermanTheme.ParchmentBase, FermanTheme.BrassSoft, 1, 8f, 3));
            btn.AddThemeStyleboxOverride("hover", active
                ? FermanTheme.Box(FermanTheme.IznikNavy, FermanTheme.GoldLight, 1, 8f, 3)
                : FermanTheme.Box(FermanTheme.ParchmentHover, FermanTheme.IznikCobalt, 1, 8f, 3));
            btn.AddThemeStyleboxOverride("pressed",
                FermanTheme.Box(FermanTheme.IznikNavy, FermanTheme.GoldBright, 1, 8f, 3));
            btn.AddThemeColorOverride("font_color", active ? FermanTheme.GoldLight : FermanTheme.InkDeep);
            btn.AddThemeColorOverride("font_hover_color", active ? FermanTheme.GoldLight : FermanTheme.IznikNavy);
            btn.AddThemeColorOverride("font_pressed_color", FermanTheme.GoldLight);
        }

        foreach (var child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        switch (_activeTab)
        {
            case PoliticsTab.Overview: BuildOverview(c); break;
            case PoliticsTab.Government: BuildGovernment(c); break;
            case PoliticsTab.Bureaucracy: BuildBureaucracy(c); break;
            default: BuildFactions(c); break;
        }

        _feedbackLabel.Visible = _feedback.Length > 0;
        _feedbackLabel.Text = _feedback;
    }

    // ------------------------------------------------------------------ 1) Umumi Bakış

    private void BuildOverview(CountryState c)
    {
        var provinces = State.ProvincesOf(c.Id.Value).ToList();
        int stab = Pct(c.Stability);
        int tax = Pct(c.TaxRate);
        int activeWars = State.Diplomacy.Wars.Count(w => w.Involves(c.Id.Value));
        int allies = State.Countries.Keys.Count(id => id != c.Id.Value && State.Diplomacy.Allied(c.Id.Value, id));
        int vassals = State.Countries.Values.Count(o => o.OverlordId == c.Id.Value);
        double annualGdp = (c.MonthlyGdp.Raw / (double)Fixed64.OneRaw) * 12.0;

        // Üst özet KPI kartları (3 sütun × 2 satır)
        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);

        grid.AddChild(KpiCard("Devlet İstikrarı", $"%{stab}", FermanTheme.RatingTextColor(stab),
            FermanTheme.ThinBar(stab, FermanTheme.RatingColor(stab), 6f)));
        grid.AddChild(KpiCard("Vergi Oranı", $"%{tax}", FermanTheme.IznikNavy,
            FermanTheme.ThinBar(tax, FermanTheme.IznikCobalt, 6f)));
        grid.AddChild(KpiCard("Hazine ve Net Akış", Num(c.Treasury), FermanTheme.InkDeep,
            FermanTheme.BodyLabel($"Aylık net: {Signed(c.Budget.Balance)}", 12,
                c.Budget.Balance < Fixed64.Zero ? FermanTheme.BadText : FermanTheme.GoodText, bold: true)));
        grid.AddChild(KpiCard("Nüfus ve Eyalet", FormatMillions(c.Population), FermanTheme.InkDeep,
            FermanTheme.BodyLabel($"{provinces.Count} eyalet ({provinces.Count(p => p.IsCoastal)} kıyı)", 12, FermanTheme.InkMuted)));
        grid.AddChild(KpiCard("Ordu ve Seferberlik", c.Soldiers.ToString("N0", Turkish), FermanTheme.InkDeep,
            FermanTheme.BodyLabel($"Durum: {MobLabel(c.Mobilization)}", 12, FermanTheme.InkMuted)));
        grid.AddChild(KpiCard("Yıllık Üretim (GSYİH)", $"${annualGdp.ToString("N0", Turkish)}", FermanTheme.BronzeDark,
            FermanTheme.BodyLabel($"Savaş: {activeWars}  •  Müttefik: {allies}  •  Bağlı: {vassals}", 12, FermanTheme.InkMuted)));

        _content.AddChild(grid);

        // Hızlı yönetim kararları
        _content.AddChild(SectionHeader("Yönetim Kararları"));
        var actionsRow = new HBoxContainer();
        actionsRow.AddThemeConstantOverride("separation", 10);

        var taxCard = CardBox();
        taxCard.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var taxCol = new VBoxContainer();
        taxCol.AddThemeConstantOverride("separation", 6);
        taxCol.AddChild(FermanTheme.DisplayLabel("VERGİ POLİTİKASI", 12, FermanTheme.IznikNavy));
        taxCol.AddChild(FermanTheme.BodyLabel($"Mevcut vergi oranı: %{tax}. Düşük vergi istikrarı güçlendirir, yüksek vergi hazineyi besler.", 12, FermanTheme.InkMuted, wrap: true));
        var taxBtns = new HBoxContainer();
        taxBtns.AddThemeConstantOverride("separation", 6);
        taxBtns.AddChild(CmdBtn("Vergiyi %1 Düşür", new SetTaxRateCommand(c.Id.Value, Fixed64.FromBasisPoints((tax - 1) * 100))));
        taxBtns.AddChild(CmdBtn("Vergiyi %1 Artır", new SetTaxRateCommand(c.Id.Value, Fixed64.FromBasisPoints((tax + 1) * 100))));
        taxCol.AddChild(taxBtns);
        taxCard.AddChild(taxCol);
        actionsRow.AddChild(taxCard);

        var mobCard = CardBox();
        mobCard.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var mobCol = new VBoxContainer();
        mobCol.AddThemeConstantOverride("separation", 6);
        mobCol.AddChild(FermanTheme.DisplayLabel("SEFERBERLİK DÜZEYİ", 12, FermanTheme.IznikNavy));
        mobCol.AddChild(FermanTheme.BodyLabel("Asker sayısını ve ordu bakım giderini doğrudan belirler.", 12, FermanTheme.InkMuted, wrap: true));
        var mobBtns = new HBoxContainer();
        mobBtns.AddThemeConstantOverride("separation", 6);
        foreach (var (lvl, label) in new[] { (MobilizationLevel.Peace, "Barış"), (MobilizationLevel.Reinforced, "Takviye"), (MobilizationLevel.War, "Savaş") })
        {
            mobBtns.AddChild(CmdBtn(c.Mobilization == lvl ? $"● {label}" : label, new SetMobilizationCommand(c.Id.Value, lvl), primary: c.Mobilization == lvl));
        }
        mobCol.AddChild(mobBtns);
        mobCard.AddChild(mobCol);
        actionsRow.AddChild(mobCard);

        _content.AddChild(actionsRow);

        // Ülke kısa notu
        var (leaders, note) = _info.CountryLore(c.DisplayName);
        if (leaders.Length > 0 || note.Length > 0)
        {
            _content.AddChild(SectionHeader("Tarihî ve İdarî Not"));
            var noteCard = CardBox();
            var nc = new VBoxContainer();
            nc.AddThemeConstantOverride("separation", 4);
            if (leaders.Length > 0)
                nc.AddChild(FermanTheme.BodyLabel(leaders, 13, FermanTheme.InkDeep, bold: true, wrap: true));
            if (note.Length > 0)
                nc.AddChild(FermanTheme.BodyLabel(note, 13, FermanTheme.InkBody, wrap: true));
            noteCard.AddChild(nc);
            _content.AddChild(noteCard);
        }
    }

    // ------------------------------------------------------------------ 2) Hükümet

    private void BuildGovernment(CountryState c)
    {
        var (hosTitle, hogTitle) = GovernmentTitles.Resolve(c.Tag, c.Regime);

        var regimeCard = CardBox(border: FermanTheme.IznikCobalt);
        var rc = new VBoxContainer();
        rc.AddThemeConstantOverride("separation", 4);
        rc.AddChild(FermanTheme.DisplayLabel($"YÖNETİM BİÇİMİ: {RegimeLabel(c).ToUpper(Turkish)}", 13, FermanTheme.IznikNavy));
        rc.AddChild(FermanTheme.BodyLabel(RegimeDescription(c.Regime), 13, FermanTheme.InkBody, wrap: true));
        regimeCard.AddChild(rc);
        _content.AddChild(regimeCard);

        // Devlet Başkanı ve Yürütme Başı kartları
        var leadersRow = new HBoxContainer();
        leadersRow.AddThemeConstantOverride("separation", 12);
        leadersRow.AddChild(BuildLeaderCard(hosTitle, c.HeadOfState, "Devlet Başkanı", c));
        leadersRow.AddChild(BuildLeaderCard(hogTitle, c.HeadOfGovernment, "Yürütme Başı", c));
        _content.AddChild(leadersRow);

        // Aylık bütçe dökümü
        _content.AddChild(SectionHeader("Devlet Hazinesi ve Bütçe Dengesi"));
        var budCard = CardBox();
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 6);
        var b = c.Budget;
        AddPair(grid, "Vergi Geliri", Signed(b.Taxes), FermanTheme.GoodText);
        AddPair(grid, "Yönetim Gideri", Signed(-b.Administration), FermanTheme.BadText);
        AddPair(grid, "Ticaret Geliri", Signed(b.Trade), FermanTheme.GoodText);
        AddPair(grid, "Ordu Gideri", Signed(-b.Army), FermanTheme.BadText);
        AddPair(grid, "Haraç / Bağlı Geliri", Signed(b.TributeReceived), FermanTheme.GoodText);
        AddPair(grid, "Ödenen Haraç", Signed(-b.TributePaid), FermanTheme.BadText);
        AddPair(grid, "Toplam Gelir", Signed(b.Income), FermanTheme.GoodText);
        AddPair(grid, "Aylık Net", Signed(b.Balance), b.Balance < Fixed64.Zero ? FermanTheme.BadText : FermanTheme.GoodText);
        budCard.AddChild(grid);
        _content.AddChild(budCard);
    }

    private Control BuildLeaderCard(string resolvedTitle, LeaderState leader, string roleTag, CountryState c)
    {
        var card = CardBox();
        card.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);

        var placeholder = FermanTheme.LoadPath("res://assets/ui/politics/portrait_placeholder.png");
        if (placeholder != null)
        {
            top.AddChild(new TextureRect
            {
                Texture = placeholder,
                CustomMinimumSize = new Vector2(56f, 56f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore
            });
        }

        var meta = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        meta.AddThemeConstantOverride("separation", 2);
        meta.AddChild(FermanTheme.DisplayLabel(roleTag.ToUpper(Turkish), 10, FermanTheme.InkMuted));
        meta.AddChild(FermanTheme.DisplayLabel(string.IsNullOrWhiteSpace(leader.DisplayName) ? resolvedTitle : leader.DisplayName, 16, FermanTheme.InkDeep));
        meta.AddChild(FermanTheme.BodyLabel($"{resolvedTitle}  •  Doğum: {leader.BirthYear}", 12, FermanTheme.BronzeDark, italic: true));
        top.AddChild(meta);
        col.AddChild(top);

        col.AddChild(FermanTheme.Divider(8f));

        col.AddChild(SkillRow("İdarî Yetkinlik", Pct(leader.AdministrativeSkill), FermanTheme.IznikCobalt));
        col.AddChild(SkillRow("Reform Eğilimi", Pct(leader.ReformInclination), FermanTheme.IznikTurquoise));
        col.AddChild(SkillRow("Meşruiyet", Pct(leader.Legitimacy), FermanTheme.RatingColor(Pct(leader.Legitimacy))));

        card.AddChild(col);
        return card;
    }

    // ------------------------------------------------------------------ 3) Bürokratik Hiyerarşi

    private void BuildBureaucracy(CountryState c)
    {
        var (hosTitle, hogTitle) = GovernmentTitles.Resolve(c.Tag, c.Regime);
        var provinces = State.ProvincesOf(c.Id.Value).ToList();
        double avgDev = provinces.Count > 0 ? provinces.Average(p => p.Development) : 1.0;
        int coastal = provinces.Count(p => p.IsCoastal);
        int inland = provinces.Count - coastal;
        string vassalNote = c.IsSubject
            ? $"Bu devlet {State.Countries[c.OverlordId].DisplayName} devletine bağlıdır."
            : $"Bağımsız devlet  •  {State.Countries.Values.Count(o => o.OverlordId == c.Id.Value)} bağlı yönetim";

        _content.AddChild(FermanTheme.BodyLabel(
            "Her devlet için genel geçer 4 kademeli idarî zincir. Makam adları ve yükler ülke rejimine göre uyarlanır.",
            13, FermanTheme.InkMuted, italic: true, wrap: true));

        _content.AddChild(HierarchyTier("1. Kademe — Egemenlik Makamı",
            $"{hosTitle}: {c.HeadOfState.DisplayName}",
            $"Meşruiyet: %{Pct(c.HeadOfState.Legitimacy)}  •  {vassalNote}",
            FermanTheme.IznikNavy, FermanTheme.InkOnDark));

        _content.AddChild(TierArrow());

        _content.AddChild(HierarchyTier("2. Kademe — Merkezi Yürütme ve Kabine",
            $"{hogTitle}: {c.HeadOfGovernment.DisplayName}",
            $"Aylık idare gideri: {Num(c.Budget.Administration)}  •  İdarî yetkinlik: %{Pct(c.HeadOfGovernment.AdministrativeSkill)}  •  Reform eğilimi: %{Pct(c.HeadOfGovernment.ReformInclination)}",
            FermanTheme.ParchmentCard, FermanTheme.InkDeep));

        _content.AddChild(TierArrow());

        _content.AddChild(HierarchyTier("3. Kademe — Eyalet / Bölge Yönetimi",
            $"{provinces.Count} Eyalet ({coastal} kıyı, {inland} iç bölge)",
            $"Ortalama gelişmişlik: {avgDev.ToString("N1", Turkish)} / {ProvinceState.MaxDevelopment}  •  Toplam nüfus: {FormatMillions(c.Population)}",
            FermanTheme.ParchmentCard, FermanTheme.InkDeep));

        _content.AddChild(TierArrow());

        _content.AddChild(HierarchyTier("4. Kademe — Yerel ve Mali İdare",
            $"Vergi Toplama Oranı: %{Pct(c.TaxRate)}",
            $"Aylık vergi tahsilatı: {Signed(c.Budget.Taxes)}  •  Ticaret geliri: {Signed(c.Budget.Trade)}  •  Devlet istikrarı: %{Pct(c.Stability)}",
            FermanTheme.ParchmentWell, FermanTheme.InkDeep));
    }

    private Control HierarchyTier(string tierLabel, string mainTitle, string detail, Color bg, Color fg)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", FermanTheme.Box(bg, FermanTheme.Brass, borderW: 1, margin: 12f, radius: 3, shadow: 3));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 3);
        Color mutedFg = fg == FermanTheme.InkOnDark ? FermanTheme.GoldLight : FermanTheme.InkMuted;
        col.AddChild(FermanTheme.DisplayLabel(tierLabel.ToUpper(Turkish), 10, mutedFg));
        col.AddChild(FermanTheme.DisplayLabel(mainTitle, 15, fg));
        col.AddChild(FermanTheme.BodyLabel(detail, 12, fg == FermanTheme.InkOnDark ? new Color(0.92f, 0.87f, 0.76f) : FermanTheme.InkBody, wrap: true));
        panel.AddChild(col);
        return panel;
    }

    private Control TierArrow()
    {
        var lbl = FermanTheme.DisplayLabel("▼", 12, FermanTheme.Brass);
        lbl.HorizontalAlignment = HorizontalAlignment.Center;
        lbl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return lbl;
    }

    // ------------------------------------------------------------------ 4) Zümreler ve Çıkar Grupları

    private void BuildFactions(CountryState c)
    {
        _content.AddChild(FermanTheme.BodyLabel(
            "Ülkenin mevcut rejimi, vergi oranı, istikrarı ve seferberlik durumuna göre hesaplanan genel zümre ve çıkar grupları dengesi.",
            13, FermanTheme.InkMuted, italic: true, wrap: true));

        var factions = ComputeGenericFactions(c);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);

        foreach (var f in factions)
        {
            var card = CardBox();
            card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 6);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 10);
            var icon = FermanTheme.FactionIcon(f.IconKey);
            if (icon != null)
            {
                top.AddChild(new TextureRect
                {
                    Texture = icon,
                    CustomMinimumSize = new Vector2(44f, 44f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = TextureFilterEnum.Linear,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    MouseFilter = MouseFilterEnum.Ignore
                });
            }
            var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            info.AddThemeConstantOverride("separation", 1);
            info.AddChild(FermanTheme.DisplayLabel(f.Name, 14, FermanTheme.IznikNavy));
            info.AddChild(FermanTheme.BodyLabel(f.Role, 12, FermanTheme.InkMuted, wrap: true));
            top.AddChild(info);
            col.AddChild(top);

            col.AddChild(SkillRow("Nüfuz", $"%{f.Influence}", f.Influence, FermanTheme.IznikCobalt));
            col.AddChild(SkillRow("Memnuniyet", $"%{f.Loyalty}", f.Loyalty, FermanTheme.RatingColor(f.Loyalty)));
            col.AddChild(FermanTheme.BodyLabel(f.Stance, 11, FermanTheme.InkDim, italic: true, wrap: true));

            card.AddChild(col);
            grid.AddChild(card);
        }

        _content.AddChild(grid);
    }

    private sealed record FactionVm(string IconKey, string Name, string Role, int Influence, int Loyalty, string Stance);

    private List<FactionVm> ComputeGenericFactions(CountryState c)
    {
        int stab = Pct(c.Stability);
        int tax = Pct(c.TaxRate);
        bool atWar = State.Diplomacy.IsAtWar(c.Id.Value);
        bool republic = c.Regime is RegimeType.ParliamentaryRepublic or RegimeType.PresidentialRepublic or RegimeType.CouncilRepublic;
        bool absMon = c.Regime is RegimeType.AbsoluteMonarchy or RegimeType.Shogunate;

        int palaceInf = absMon ? 26 : (republic ? 12 : 18);
        int bureauInf = republic ? 20 : 16;
        int clergyInf = absMon ? 16 : (republic ? 9 : 13);
        int landInf = absMon ? 18 : 13;
        int armyInf = c.Mobilization switch { MobilizationLevel.War => 24, MobilizationLevel.Reinforced => 18, _ => 13 };
        int tradeInf = Math.Max(8, 100 - (palaceInf + bureauInf + clergyInf + landInf + armyInf));

        int taxPenalty = (tax - 20) * 2;
        int warBonusArmy = atWar ? 10 : 0;
        int warPenaltyTrade = atWar ? -12 : 4;

        int ClampPct(int v) => Math.Clamp(v, 5, 98);

        return new List<FactionVm>
        {
            new("saray", "Merkez İktidar / Saray Çevresi", "Yürütme gücü ve hükümetin çekirdek desteği",
                palaceInf, ClampPct(stab + 8 - taxPenalty / 2), "Yüksek meşruiyet ve istikrar ister."),
            new("kalemiye", "Sivil Bürokrasi", "Maliye, diplomasi ve merkezi yönetim kadroları",
                bureauInf, ClampPct(stab + 4), "Düzenli idarî bütçe ve reform uyumunu destekler."),
            new("ulema", "Din ve Yargı Kurumu", "Geleneksel hukuk, eğitim ve toplumsal meşruiyet",
                clergyInf, ClampPct(stab - (Pct(c.HeadOfGovernment.ReformInclination) > 65 ? 10 : -2)), "Hızlı dönüşümlere karşı temkinlidir."),
            new("ayanlar", "Toprak Sahipleri / Taşra Seçkinleri", "Yerel yönetim ve tarımsal üretim güçleri",
                landInf, ClampPct(stab - taxPenalty), "Düşük vergi ve yerel özerklikten yanadır."),
            new("yeniceri", "Ordu ve Askerî Sınıf", "Kara-deniz savunması ve seferberlik gücü",
                armyInf, ClampPct(stab + warBonusArmy + (c.Mobilization == MobilizationLevel.Peace ? -4 : 6)), "Güçlü askerî bütçe ve yüksek hazırlık bekler."),
            new("esnaf", "Tüccar ve Üretici Sınıf", "Şehir ticareti, zanaat ve piyasa canlılığı",
                tradeInf, ClampPct(stab - taxPenalty + warPenaltyTrade), "Barış, düşük vergi ve ticaret güvenliği ister.")
        };
    }

    // ------------------------------------------------------------------ yardımcılar

    private PanelContainer CardBox(Color? border = null)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", FermanTheme.Box(FermanTheme.ParchmentBase, border ?? FermanTheme.BrassSoft, 1, 12f, 3, shadow: 3));
        return p;
    }

    private Control KpiCard(string title, string value, Color valueColor, Control footer)
    {
        var p = CardBox();
        p.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 4);
        col.AddChild(FermanTheme.DisplayLabel(title.ToUpper(Turkish), 10, FermanTheme.InkMuted));
        col.AddChild(FermanTheme.DisplayLabel(value, 18, valueColor));
        col.AddChild(footer);
        p.AddChild(col);
        return p;
    }

    private Control SectionHeader(string text)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        box.AddChild(FermanTheme.Divider(8f));
        box.AddChild(FermanTheme.DisplayLabel(text.ToUpper(Turkish), 13, FermanTheme.IznikNavy));
        return box;
    }

    private Control SkillRow(string label, int pct, Color fill) => SkillRow(label, $"%{pct}", pct, fill);

    private Control SkillRow(string label, string rightText, int pct, Color fill)
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        var line = new HBoxContainer();
        var l = FermanTheme.BodyLabel(label, 12, FermanTheme.InkMuted);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var r = FermanTheme.BodyLabel(rightText, 12, FermanTheme.InkDeep, bold: true);
        line.AddChild(l);
        line.AddChild(r);
        col.AddChild(line);
        col.AddChild(FermanTheme.ThinBar(pct, fill, 6f));
        return col;
    }

    private Button CmdBtn(string text, ICommand command, bool primary = false)
    {
        bool allowed = command.CanExecute(State, out var reason);
        var btn = FermanTheme.StyledButton(text, () =>
        {
            _feedback = _sim.TryExecute(command, out var why) ? "" : why ?? "";
            Refresh();
            _onChanged();
        }, primary: primary, size: 12);
        btn.Disabled = !allowed;
        btn.TooltipText = reason ?? "";
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return btn;
    }

    private static void AddPair(GridContainer grid, string name, string value, Color color)
    {
        grid.AddChild(FermanTheme.BodyLabel(name, 12, FermanTheme.InkMuted));
        grid.AddChild(FermanTheme.BodyLabel(value, 13, color, bold: true));
    }

    private static string RegimeLabel(CountryState c) => c.Regime switch
    {
        RegimeType.AbsoluteMonarchy => "Mutlak Monarşi",
        RegimeType.ConstitutionalMonarchy => "Meşruti Monarşi",
        RegimeType.Shogunate => "Şogunluk",
        RegimeType.ParliamentaryRepublic => "Parlamenter Cumhuriyet",
        RegimeType.PresidentialRepublic => "Başkanlık Cumhuriyeti",
        _ => "Konsey Cumhuriyeti"
    };

    private static string RegimeDescription(RegimeType r) => r switch
    {
        RegimeType.AbsoluteMonarchy => "Egemenlik tek bir hükümdarda toplanır; yürütme ve kabine atamaları doğrudan merkezden yönetilir.",
        RegimeType.ConstitutionalMonarchy => "Hükümdarın yetkileri anayasal kurumlar ve kabine/parlamento dengesiyle sınırlandırılmıştır.",
        RegimeType.Shogunate => "Törensel egemenlik makamının yanında fiilî askerî ve idarî yönetim şogunluk hiyerarşisindedir.",
        RegimeType.ParliamentaryRepublic => "Yürütme organı meclis çoğunluğuna karşı sorumludur; hükümet başkanı kabineye liderlik eder.",
        RegimeType.PresidentialRepublic => "Seçilmiş başkan hem devlet başkanı hem yürütme başı olarak merkezi idareyi yönetir.",
        _ => "Devlet yönetimi merkezi konsey ve yürütme kurulları aracılığıyla kolektif olarak sürdürülür."
    };

    private static string MobLabel(MobilizationLevel m) => m switch
    {
        MobilizationLevel.Peace => "Barış",
        MobilizationLevel.Reinforced => "Takviye",
        _ => "Savaş"
    };

    private static int Pct(Fixed64 value) => (int)System.Math.Round(value.Raw * 100.0 / Fixed64.OneRaw);
    private static string Num(Fixed64 value) => value.ToIntTruncated().ToString("N0", Turkish);
    private static string Signed(Fixed64 value)
    {
        long v = value.ToIntTruncated();
        return (v > 0 ? "+" : "") + v.ToString("N0", Turkish);
    }

    private static string FormatMillions(long people) => people >= 1_000_000
        ? $"{(people / 1_000_000.0).ToString("N1", Turkish)} Mn"
        : people.ToString("N0", Turkish);
}
