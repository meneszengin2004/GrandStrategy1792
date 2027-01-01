using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.GodotBridge.Governance;
using GrandStrategy.Sim.Core.Governance;

namespace GrandStrategy.GodotClient.Governance;

/// <summary>
/// Evrensel 3 sütunlu Grand Strategy 1792 Yönetim ve Siyaset ekranı (Faz 2).
/// Faz 3'te sağ paneldeki 3B portre yuvasına Character3DStage (LOD0) bağlanacaktır.
/// </summary>
public partial class GovernanceScreen : Control
{
    public enum MainTab { Government, Factions, Laws, Institutions, Provinces, Decisions, Characters }

    private static readonly (MainTab Tab, string Key, string Fallback, string Icon, string[] SubTabs)[] TabDefs =
    {
        (MainTab.Government,   "government",   "Hükümet",    "tab_government",   new[] { "1.1 Lider ve Yürütme", "1.2 Kabine ve Atamalar", "1.3 Meşruiyet ve Kriz" }),
        (MainTab.Factions,     "factions",     "Zümreler",   "tab_factions",     new[] { "2.1 Nüfuz Dağılımı", "2.2 Talepler ve Radikalleşme", "2.3 Lider ve Koalisyon" }),
        (MainTab.Laws,         "laws",         "Kanunlar",   "tab_laws",         new[] { "3.1 Devlet Yasaları", "3.2 Ekonomi ve Vergi", "3.3 Askerî ve Reform Hattı" }),
        (MainTab.Institutions, "institutions", "Kurumlar",   "tab_institutions", new[] { "4.1 Merkez Kapasitesi", "4.2 Hukuk ve Güvenlik", "4.3 Maliye ve Altyapı" }),
        (MainTab.Provinces,    "provinces",    "Taşra",      "tab_provinces",    new[] { "5.1 Özerklik Haritası", "5.2 Vali Atamaları", "5.3 Bağlı Devletler" }),
        (MainTab.Decisions,    "decisions",    "Kararlar",   "tab_decisions",    new[] { "6.1 Aktif Fermanlar", "6.2 Özel Tasarı ve Krizler" }),
        (MainTab.Characters,   "characters",   "Karakterler","tab_characters",   new[] { "7.1 Tüm Karakter Dizini" })
    };

    private GovernanceState _state = null!;
    private GovernanceLocale _locale = null!;
    private GovernanceBridge _bridge = null!;

    private MainTab _activeTab = MainTab.Government;
    private int _activeSubTab = 0;
    private Guid? _selectedCharacterId;

    private Label _headerTitle = null!;
    private Label _headerMeta = null!;
    private HBoxContainer _tabBar = null!;
    private VBoxContainer _subTabBox = null!;
    private VBoxContainer _legitBox = null!;
    private VBoxContainer _centerBox = null!;
    private VBoxContainer _inspectorBox = null!;
    private Label _statusLabel = null!;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        LoadCountry("OTT");
        BuildShell();
        RefreshAll();
    }

    public void LoadCountry(string countryCode)
    {
        (_state, _locale, _bridge) = GovernanceSampleData.Create(countryCode);
        _selectedCharacterId = _state.Characters.Values.FirstOrDefault()?.Id;
        if (_headerTitle != null) RefreshAll();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || @event is not InputEventKey key || !key.Pressed || key.Echo) return;
        switch (key.Keycode)
        {
            case Key.F1: SelectTab(MainTab.Government); break;
            case Key.F2: SelectTab(MainTab.Factions); break;
            case Key.F3: SelectTab(MainTab.Laws); break;
            case Key.F4: SelectTab(MainTab.Institutions); break;
            case Key.F5: SelectTab(MainTab.Provinces); break;
            case Key.F6: SelectTab(MainTab.Decisions); break;
            case Key.F7: SelectTab(MainTab.Characters); break;
            case Key.Escape: Visible = false; break;
        }
    }

    public void SelectTab(MainTab tab, int subIndex = 0)
    {
        _activeTab = tab;
        _activeSubTab = subIndex;
        RefreshAll();
    }

    private void BuildShell()
    {
        var backdrop = new ColorRect { Color = new Color(0.05f, 0.04f, 0.03f, 0.72f) };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 36);
        margin.AddThemeConstantOverride("margin_right", 36);
        margin.AddThemeConstantOverride("margin_top", 28);
        margin.AddThemeConstantOverride("margin_bottom", 28);
        AddChild(margin);

        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.ObsidianBg, GovernanceTheme.Bronze, 2, 12, 6));
        margin.AddChild(frame);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        frame.AddChild(root);

        // Top Header
        var headerPanel = new PanelContainer();
        headerPanel.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.Burgundy, GovernanceTheme.Bronze, 1, 10, 4));
        root.AddChild(headerPanel);

        var hRow = new HBoxContainer();
        hRow.AddThemeConstantOverride("separation", 12);
        headerPanel.AddChild(hRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _headerTitle = GovernanceTheme.MakeTitle("", 19);
        _headerMeta = GovernanceTheme.MakeBody("", 13, GovernanceTheme.GoldText, false);
        titleCol.AddChild(_headerTitle);
        titleCol.AddChild(_headerMeta);
        hRow.AddChild(titleCol);

        // Quick Regime Switcher (multi-regime verification)
        var regimeRow = new HBoxContainer();
        regimeRow.AddThemeConstantOverride("separation", 4);
        foreach (var code in new[] { "OTT", "USA", "GBR", "FRA", "JAP", "QNG" })
        {
            var c = code;
            regimeRow.AddChild(GovernanceTheme.MakeButton(c, () => LoadCountry(c), false, null, 11));
        }
        hRow.AddChild(regimeRow);
        hRow.AddChild(GovernanceTheme.MakeButton("×", () => Visible = false, true, null, 15));

        // 7-Tab Bar
        _tabBar = new HBoxContainer();
        _tabBar.AddThemeConstantOverride("separation", 6);
        root.AddChild(_tabBar);

        // 3-Column Body
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 10);
        root.AddChild(cols);

        // Left Column (Sub-tabs + Legitimacy triad)
        var leftPanel = new PanelContainer { CustomMinimumSize = new Vector2(225, 0) };
        leftPanel.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.EspressoPanel, GovernanceTheme.BronzeDim, 1, 10, 4));
        cols.AddChild(leftPanel);
        var leftCol = new VBoxContainer();
        leftCol.AddThemeConstantOverride("separation", 10);
        leftPanel.AddChild(leftCol);
        leftCol.AddChild(GovernanceTheme.MakeTitle("ALT BAŞLIKLAR", 12, GovernanceTheme.GoldText));
        _subTabBox = new VBoxContainer();
        _subTabBox.AddThemeConstantOverride("separation", 4);
        leftCol.AddChild(_subTabBox);
        leftCol.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        _legitBox = new VBoxContainer();
        _legitBox.AddThemeConstantOverride("separation", 5);
        leftCol.AddChild(_legitBox);

        // Center Column
        var centerPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        centerPanel.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.EspressoPanel, GovernanceTheme.BronzeDim, 1, 12, 4));
        cols.AddChild(centerPanel);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        centerPanel.AddChild(scroll);
        _centerBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _centerBox.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_centerBox);

        // Right Column (Tezkire-i Ahvâl + 3B LOD0 slot)
        var rightPanel = new PanelContainer { CustomMinimumSize = new Vector2(300, 0) };
        rightPanel.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.EspressoPanel, GovernanceTheme.Bronze, 1, 12, 4));
        cols.AddChild(rightPanel);
        _inspectorBox = new VBoxContainer();
        _inspectorBox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(_inspectorBox);

        // Footer
        _statusLabel = GovernanceTheme.MakeBody("Kısayollar: F1–F7 Sekme · ESC Kapat · Faz 3'te canlı 3B portre havuzu bağlanır.", 12, GovernanceTheme.MutedText, false);
        root.AddChild(_statusLabel);
    }

    private void Clear(Node n)
    {
        foreach (var child in n.GetChildren())
        {
            n.RemoveChild(child);
            child.QueueFree();
        }
    }

    public void RefreshAll()
    {
        var snap = _bridge.BuildSnapshot();
        var regimeLabel = _locale.MergeExecutiveCards ? "Başkanlık (Birleşik Tek Kart)" : snap.Regime.ToString();
        _headerTitle.Text = $"{_locale.CountryCode} · {_locale.ExecutiveTitles.GetValueOrDefault("legislature", "Yönetim")}";
        _headerMeta.Text = $"{regimeLabel}  ·  Başkent: {_locale.CapitalFocus}  ·  İstikrar: {snap.Stability}  ·  Kriz: {snap.CrisisMeter}/100";

        // Tabs
        Clear(_tabBar);
        foreach (var def in TabDefs)
        {
            var label = _locale.Tabs.GetValueOrDefault(def.Key, def.Fallback);
            var active = def.Tab == _activeTab;
            var btn = GovernanceTheme.MakeButton(label, () => SelectTab(def.Tab, 0), active, def.Icon, 12);
            btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _tabBar.AddChild(btn);
        }

        // Sub-tabs
        Clear(_subTabBox);
        var activeDef = TabDefs.First(d => d.Tab == _activeTab);
        for (int i = 0; i < activeDef.SubTabs.Length; i++)
        {
            int idx = i;
            var b = GovernanceTheme.MakeButton(activeDef.SubTabs[i], () => { _activeSubTab = idx; RefreshAll(); }, i == _activeSubTab, null, 11);
            b.Alignment = HorizontalAlignment.Left;
            _subTabBox.AddChild(b);
        }

        // Üçlü Meşruiyet
        Clear(_legitBox);
        _legitBox.AddChild(GovernanceTheme.MakeTitle("ÜÇLÜ MEŞRUİYET", 11, GovernanceTheme.GoldText));
        AddLegitBar("Hanedan / Anayasa", snap.LegitimacyDynasty, GovernanceTheme.GoodGreen);
        AddLegitBar("Merkez Kapasitesi", snap.LegitimacyCapacity, GovernanceTheme.WarnAmber);
        AddLegitBar("Taşra Rızası", snap.LegitimacyConsent, snap.LegitimacyConsent < 55 ? GovernanceTheme.DangerRed : GovernanceTheme.GoodGreen);

        // Center Content
        Clear(_centerBox);
        switch (_activeTab)
        {
            case MainTab.Government:   RenderGovernmentTab(snap); break;
            case MainTab.Factions:     RenderFactionsTab(snap); break;
            case MainTab.Laws:         RenderLawsTab(snap); break;
            case MainTab.Institutions: RenderInstitutionsTab(); break;
            case MainTab.Provinces:    RenderProvincesTab(); break;
            case MainTab.Decisions:    RenderDecisionsTab(); break;
            case MainTab.Characters:   RenderCharactersTab(); break;
        }

        RenderInspector(snap);
    }

    private void AddLegitBar(string label, double val, Color color)
    {
        var row = new HBoxContainer();
        row.AddChild(GovernanceTheme.MakeBody(label, 12, GovernanceTheme.ParchmentText, false));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(GovernanceTheme.MakeBody($"{val:0}", 12, color, false));
        _legitBox.AddChild(row);
        _legitBox.AddChild(GovernanceTheme.MakeBar(val, color, 8));
    }

    private void RenderGovernmentTab(GovernanceSnapshot snap)
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle(snap.MergeExecutiveCards ? "YÜRÜTME (TEKİL BAŞKAN KARTI)" : "DEVLET VE HÜKÜMET BAŞI", 14));
        var execCard = new PanelContainer();
        execCard.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.BurgundyDeep, GovernanceTheme.Bronze, 1, 10, 4));
        var execText = snap.MergeExecutiveCards
            ? $"{_locale.ExecutiveTitles.GetValueOrDefault("headOfState", "Başkan")} — Birleşik yürütme yetkisi (çift kart yerine tek odak kartı)."
            : $"{_locale.ExecutiveTitles.GetValueOrDefault("headOfState", "Hükümdar")}  +  {_locale.ExecutiveTitles.GetValueOrDefault("headOfGovernment", "Baş Vezir")}";
        execCard.AddChild(GovernanceTheme.MakeBody(execText, 14, GovernanceTheme.GoldText));
        _centerBox.AddChild(execCard);

        _centerBox.AddChild(GovernanceTheme.MakeTitle($"KABİNE KOLTUKLARI ({snap.Cabinet.Count})", 13));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        foreach (var seat in snap.Cabinet)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.EspressoAlt, seat.IsVacant ? GovernanceTheme.WarnAmber : GovernanceTheme.BronzeDim, 1, 10, 4));
            var v = new VBoxContainer();
            v.AddChild(GovernanceTheme.MakeTitle(seat.SeatTitle, 12, seat.IsVacant ? GovernanceTheme.WarnAmber : GovernanceTheme.GoldText));
            v.AddChild(GovernanceTheme.MakeBody(seat.IsVacant ? "Vekâleten yönetiliyor (Boş)" : $"{seat.HolderName} · İdare {seat.HolderAdmin} · Sadakat %{seat.HolderLoyalty}", 13));
            var sId = seat.SeatId;
            if (!seat.IsVacant)
            {
                v.AddChild(GovernanceTheme.MakeButton("Görevden Al", () => { ExecuteAndRefresh(new DismissCharacterCommand { SeatId = sId }); }, false, "act_dismiss", 11));
            }
            card.AddChild(v);
            grid.AddChild(card);
        }
        _centerBox.AddChild(grid);
    }

    private void RenderFactionsTab(GovernanceSnapshot snap)
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle("ZÜMRELER VE GÜÇ ODAKLARI", 14));
        foreach (var f in snap.Factions)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.EspressoAlt, f.InGovernment ? GovernanceTheme.Bronze : GovernanceTheme.BronzeDim, 1, 10, 4));
            var v = new VBoxContainer();
            v.AddChild(GovernanceTheme.MakeTitle($"{f.Name}  {(f.InGovernment ? "[İktidar]" : "[Muhalefet]")}", 12));
            v.AddChild(GovernanceTheme.MakeBody($"Nüfuz: %{f.CloutPercent:0}  ·  Memnuniyet: {f.Satisfaction}  ·  Radikalleşme: {f.Radicalism}", 13));
            v.AddChild(GovernanceTheme.MakeBar(f.CloutPercent, f.Satisfaction < 0 ? GovernanceTheme.DangerRed : GovernanceTheme.GoodGreen, 8));
            card.AddChild(v);
            _centerBox.AddChild(card);
        }
    }

    private void RenderLawsTab(GovernanceSnapshot snap)
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle("4 AŞAMALI REFORM HATTI", 14));
        if (snap.ActiveReforms.Count == 0)
            _centerBox.AddChild(GovernanceTheme.MakeBody("Aktif reform yok. Yeni bir tasarı başlatabilirsiniz.", 13));
        foreach (var r in snap.ActiveReforms)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(GovernanceTheme.BurgundyDeep, GovernanceTheme.Bronze, 1, 10, 4));
            var v = new VBoxContainer();
            v.AddChild(GovernanceTheme.MakeTitle($"{r.LawCategory}: {r.TargetLawId}", 12));
            v.AddChild(GovernanceTheme.MakeBody($"Aşama: {r.Stage}  ·  İlerleme: %{r.ProgressPercent}", 13));
            v.AddChild(GovernanceTheme.MakeBar(r.ProgressPercent, GovernanceTheme.WarnAmber, 9));
            card.AddChild(v);
            _centerBox.AddChild(card);
        }
        _centerBox.AddChild(GovernanceTheme.MakeButton("Yeni Vergi Reformu Başlat", () =>
            ExecuteAndRefresh(new StartLawReformCommand { LawCategory = "Ticaret Politikası", TargetLawId = "korumaci_gumruk" }), true, "act_reform", 12));
    }

    private void RenderInstitutionsTab()
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle("KURUMLAR VE BÜROKRASİ (1–5)", 14));
        foreach (var kv in _state.Institutions)
        {
            var inst = kv.Value;
            var row = new HBoxContainer();
            row.AddChild(GovernanceTheme.MakeBody($"{inst.Type}  (Seviye {inst.CurrentLevel} → Hedef {inst.TargetLevel})", 13));
            row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
            var t = inst.Type;
            row.AddChild(GovernanceTheme.MakeButton("-", () => ExecuteAndRefresh(new SetInstitutionLevelCommand { Institution = t, TargetLevel = System.Math.Max(1, inst.TargetLevel - 1) }), false, null, 11));
            row.AddChild(GovernanceTheme.MakeButton("+", () => ExecuteAndRefresh(new SetInstitutionLevelCommand { Institution = t, TargetLevel = System.Math.Min(5, inst.TargetLevel + 1) }), true, null, 11));
            _centerBox.AddChild(row);
        }
    }

    private void RenderProvincesTab()
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle($"{_locale.ProvinceLabelSingular.ToUpperInvariant()} YÖNETİMİ VE ÖZERKLİK", 14));
        _centerBox.AddChild(GovernanceTheme.MakeBody($"Merkez: {_locale.CapitalFocus}. Taşra birimleri, vali atamaları ve özerklik vergi verimi Denklem 5.4 üzerinden Faz 4'te haritaya bağlanır.", 13));
    }

    private void RenderDecisionsTab()
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle("FERMANLAR VE ÖZEL KARARLAR", 14));
        _centerBox.AddChild(GovernanceTheme.MakeButton("Olağanüstü Vergi / Destek Fermanı (+4 Rıza)", () =>
            ExecuteAndRefresh(new EnactDecisionCommand { DecisionId = "ferman_riza_1792", ConsentDelta = 4, CrisisDelta = -5 }), true, "law_seal", 12));
    }

    private void RenderCharactersTab()
    {
        _centerBox.AddChild(GovernanceTheme.MakeTitle($"KARAKTER DİZİNİ ({_state.Characters.Count})", 14));
        foreach (var ch in _state.Characters.Values)
        {
            var id = ch.Id;
            var btn = GovernanceTheme.MakeButton($"{ch.Name}  ·  {ch.Title}  (İdare {ch.Admin} / Sadakat %{ch.Loyalty})",
                () => { _selectedCharacterId = id; RenderInspector(_bridge.BuildSnapshot()); },
                _selectedCharacterId == id, "tab_characters", 12);
            btn.Alignment = HorizontalAlignment.Left;
            _centerBox.AddChild(btn);
        }
    }

    private void RenderInspector(GovernanceSnapshot snap)
    {
        Clear(_inspectorBox);
        _inspectorBox.AddChild(GovernanceTheme.MakeTitle("TEZKİRE-İ AHVÂL (3B LOD0)", 12, GovernanceTheme.GoldText));

        // 3B Portrait Viewport placeholder ready for Faz 3 Character3DStage
        var stageBox = new PanelContainer { CustomMinimumSize = new Vector2(0, 170) };
        stageBox.AddThemeStyleboxOverride("panel", GovernanceTheme.MakeBox(new Color("140f0c"), GovernanceTheme.Bronze, 1, 10, 4));
        var stageLbl = GovernanceTheme.MakeBody("3B Portre Sahnesi\n(Character3DStage — Faz 3)\n512×512 SubViewport · 3-Noktalı Işık", 12, GovernanceTheme.MutedText);
        stageLbl.HorizontalAlignment = HorizontalAlignment.Center;
        stageLbl.VerticalAlignment = VerticalAlignment.Center;
        stageBox.AddChild(stageLbl);
        _inspectorBox.AddChild(stageBox);

        if (_selectedCharacterId is Guid sid && _state.Characters.TryGetValue(sid, out var ch))
        {
            _inspectorBox.AddChild(GovernanceTheme.MakeTitle(ch.Name, 16));
            _inspectorBox.AddChild(GovernanceTheme.MakeBody($"{ch.Title} · Yaş {ch.Age} · Sağlık %{ch.Health}", 12, GovernanceTheme.GoldText, false));
            _inspectorBox.AddChild(GovernanceTheme.MakeBody(ch.Bio, 13));
            _inspectorBox.AddChild(GovernanceTheme.MakeBody($"İdare: {ch.Admin}/10  ·  Diplomasi: {ch.Diplomacy}/10  ·  Askeriye: {ch.Military}/10", 12, GovernanceTheme.ParchmentText, false));
            _inspectorBox.AddChild(GovernanceTheme.MakeBar(ch.Loyalty, GovernanceTheme.GoodGreen, 8));
        }

        _inspectorBox.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        _inspectorBox.AddChild(GovernanceTheme.MakeButton("Aylık Tick İlerlet (Test)", () =>
        {
            GovernanceCalculator.RunMonthlyTick(_state);
            _statusLabel.Text = $"Aylık tick çalıştı · SHA-256: {_state.ComputeChecksum()[..16]}…";
            RefreshAll();
        }, true, "act_reform", 11));
    }

    private void ExecuteAndRefresh(IGovernanceCommand cmd)
    {
        var res = _bridge.Execute(cmd);
        _statusLabel.Text = res.IsOk
            ? $"Komut uygulandı · SHA-256: {_state.ComputeChecksum()[..16]}…"
            : $"Reddedildi: {res.ErrorCode}";
        RefreshAll();
    }
}
