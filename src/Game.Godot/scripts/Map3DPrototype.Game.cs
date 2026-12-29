using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GrandStrategy.GodotBridge;
using GrandStrategy.Sim.Core.State;
using FileAccess = Godot.FileAccess;

namespace GrandStrategy.GodotClient;

/// <summary>Harita ile oynanış (Sim.Core) arasındaki bağlantı: kurulum, zaman, seçim, diplomasi modu.</summary>
public partial class Map3DPrototype
{
    private const ulong CampaignSeed = 1792;
    private SimulationBridge? _sim;
    private GameHud? _hud;
    private int _seasonMonth = 1;

    private void InitGame()
    {
        try
        {
            var topology = MapTopology.Build(_idGrid, _idsW, _idsH);
            var seeds = new List<ProvinceSeed>(_names.Count);
            foreach (var (pid, label) in _names)
            {
                var parts = label.Split('•');
                if (parts.Length < 2) continue;
                string country = NormalizeCountryName(parts[0].Replace(" (Osmanlı Vasalı)", "").Trim());
                seeds.Add(new ProvinceSeed(pid, country, parts[1].Trim()));
            }

            var state = ScenarioBuilder.Build(seeds, topology, TerrainOf,
                FileAccess.GetFileAsString("res://assets/data/economy_1792.json"), CampaignSeed, msg => GD.PushWarning(msg));
            var ottoman = state.Countries.Values.FirstOrDefault(c => c.Tag == "OTT") ?? state.Countries.Values.First();
            state.PlayerCountryId = ottoman.Id.Value;

            // adjacency.json sonradan bölünen eyaletleri bilmiyor; kıyı/komşu bilgisini ids.png'den tazele.
            foreach (var (pid, geo) in topology)
            {
                _adjMeta.TryGetValue(pid, out var old);
                _adjMeta[pid] = (geo.Coastal, old.InlandSea, geo.Neighbors.Length, old.StraitCount);
            }

            _sim = new SimulationBridge(state);
            _hud = new GameHud { Name = "GameHud" };
            AddChild(_hud);
            _hud.Setup(_sim,
                new HudInfo(
                    pid => _provCenters.TryGetValue(pid, out var center)
                        ? DescribeTerrain(center)
                        : DescribeTerrain(GeoToMap(topology[pid])),
                    name => _countryMeta.TryGetValue(name, out var meta)
                        ? (string.Join("  •  ", new[] { meta.Head, meta.Gov }.Where(s => s.Length > 0)), meta.Note)
                        : ("", ""),
                    pid => _provColors.TryGetValue(pid, out var col) ? col : Colors.Gray),
                RefreshDiplomacyMap);
            _hud.SelectionChanged += OnHudSelection;
            UpdateStatusBar();
        }
        catch (Exception ex)
        {
            GD.PushError($"Oynanış başlatılamadı: {ex}");
            _statusLabel.Text = $"Oynanış başlatılamadı: {ex.Message}";
        }
    }

    private void OnHudSelection(int pid)
    {
        _selectedId = pid;
        _land.SetShaderParameter("selected_id", _selectedId);
        UpdateStatusBar();
    }

    private Vector2 GeoToMap(ProvinceGeo geo) =>
        new(geo.CentroidX / (float)_idsW * WorldW, geo.CentroidY / (float)_idsH * (WorldH + Top) - Top);

    private TerrainType TerrainOf(ProvinceGeo geo)
    {
        int x = Mathf.Clamp(geo.CentroidX * _terrain.GetWidth() / _idsW, 0, _terrain.GetWidth() - 1);
        int y = Mathf.Clamp(geo.CentroidY * _terrain.GetHeight() / _idsH, 0, _terrain.GetHeight() - 1);
        var c = _terrain.GetPixel(x, y);
        return c.A > 0.45f ? TerrainType.Polar
             : c.R > 0.42f ? TerrainType.Mountain
             : c.G > 0.48f ? TerrainType.Arid
             : c.B > 0.45f ? TerrainType.Forest
             : TerrainType.Plains;
    }

    private void AdvanceGame(double delta)
    {
        if (_sim == null || _sim.Advance(delta) == 0) return;
        _hud?.MarkDirty();

        var date = _sim.State.CurrentDate.ToCalendarDate();
        if (date.Month != _seasonMonth)
        {
            _seasonMonth = date.Month;
            _seasonPhase = (date.DayOfYear - 1) / 365f % 1f;
            ApplySeason();
            RefreshDiplomacyMap();
        }
        else
        {
            UpdateStatusBar();
        }
    }

    private void RefreshDiplomacyMap()
    {
        if (_mapMode == 6) UpdateModeLut(6);
    }

    private Color DiplomacyColor(int pid)
    {
        if (_sim == null || !_sim.State.Provinces.TryGetValue(pid, out var province))
            return new Color(0f, 0f, 0f, 0f);

        var state = _sim.State;
        int me = state.PlayerCountryId, owner = province.OwnerId;
        var d = state.Diplomacy;
        if (owner == me) return new Color(0.86f, 0.66f, 0.22f, 0.90f);
        if (state.Countries[owner].OverlordId == me) return new Color(0.90f, 0.80f, 0.48f, 0.88f);
        if (d.WarBetween(me, owner) != null) return new Color(0.70f, 0.16f, 0.14f, 0.90f);
        if (d.Allied(me, owner)) return new Color(0.22f, 0.56f, 0.30f, 0.88f);
        if (d.Trading(me, owner)) return new Color(0.24f, 0.50f, 0.68f, 0.88f);

        float t = Mathf.Clamp(d.Relation(me, owner) / 100f, -1f, 1f);
        var neutral = new Color(0.66f, 0.63f, 0.56f, 0.80f);
        var tint = t < 0f ? new Color(0.78f, 0.46f, 0.34f, 0.84f) : new Color(0.50f, 0.70f, 0.48f, 0.84f);
        return neutral.Lerp(tint, Mathf.Abs(t));
    }
}
