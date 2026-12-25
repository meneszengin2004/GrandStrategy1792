using Godot;
using System.Collections.Generic;
using System.Text.Json;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Harita Adim 3:
/// - 18 buyuk devlet gercek tarihi vilayet / eyalet bolgelerine ayrildi (737 vilayet kaydi).
/// - Cift kademeli sinir sistemi: kalin koyu murekkep devlet siniri + ince sepya vilayet siniri.
/// - Baskent yildizlari (★), sehir noktalari ve zoom'a gore acilan (LOD) vilayet etiketleri.
/// - Vilayet bazli hover ve tiklayarak secim (pirinc-altin vurgu).
/// - %100 GPU Vektor + parsomen dokusu + canli okyanus shader'i.
/// </summary>
public partial class VectorMapController : Node2D
{
    private Camera2D _camera = null!;
    private Label _statusLabel = null!;

    private Node2D _oceanLayer = null!;
    private Node2D _baseLandLayer = null!;
    private Node2D _landLayer = null!;
    private Node2D _grainLayer = null!;
    private Node2D _provinceBorderLayer = null!;
    private Node2D _countryBorderLayer = null!;
    private Node2D _cityLayer = null!;
    private Node2D _labelLayer = null!;

    private ShaderMaterial? _oceanMat;
    private double _elapsed;

    private readonly List<Line2D> _provinceBorderLines = new();
    private readonly List<(Line2D Line, bool Major)> _countryBorderLines = new();
    private readonly List<Label> _countryMajorLabels = new();
    private readonly List<Label> _countryMinorLabels = new();
    private readonly List<Control> _capitalNodes = new();
    private readonly List<Control> _cityNodes = new();
    private readonly List<Label> _cityLabels = new();

    private struct ProvinceEntry
    {
        public Polygon2D Poly;
        public Rect2 Bounds;
        public string Country;
        public string Name;
        public string Capital;
        public Color BaseColor;
        public int GroupId;
    }

    private readonly List<ProvinceEntry> _provinces = new();
    private readonly Dictionary<int, List<int>> _groupToIndices = new();

    private int _selectedGroup = -1;
    private int _hoveredGroup = -1;
    private float _worldW = 8000f;
    private float _worldH = 5000f;

    public override void _Ready()
    {
        _camera = GetNode<Camera2D>("MapCamera");
        _statusLabel = GetNode<Label>("HUD/InfoPanel/StatusLabel");

        _oceanLayer = new Node2D { Name = "OceanLayer" };
        _baseLandLayer = new Node2D { Name = "BaseLandLayer" };
        _landLayer = new Node2D { Name = "LandLayer" };
        _grainLayer = new Node2D { Name = "GrainLayer" };
        _provinceBorderLayer = new Node2D { Name = "ProvinceBorderLayer" };
        _countryBorderLayer = new Node2D { Name = "CountryBorderLayer" };
        _cityLayer = new Node2D { Name = "CityLayer" };
        _labelLayer = new Node2D { Name = "LabelLayer" };

        AddChild(_oceanLayer);
        AddChild(_baseLandLayer);
        AddChild(_landLayer);
        AddChild(_grainLayer);
        AddChild(_provinceBorderLayer);
        AddChild(_countryBorderLayer);
        AddChild(_cityLayer);
        AddChild(_labelLayer);

        BuildOcean();
        BuildBaseContinentsClean();
        BuildProvincesWorld();
        BuildParchmentOverlay();

        // Baslangic kadraji: Osmanli Imparatorlugu, Balkanlar ve Dogu Avrupa vilayetleri
        _camera.Position = new Vector2(_worldW * 0.59f, _worldH * 0.34f);
        _camera.Zoom = new Vector2(1.18f, 1.18f);
    }

    private void BuildOcean()
    {
        var grainTex = GD.Load<Texture2D>("res://assets/map/parchment_grain.png");
        var oceanShader = GD.Load<Shader>("res://shaders/ocean_bg.gdshader");
        _oceanMat = new ShaderMaterial { Shader = oceanShader };
        _oceanMat.SetShaderParameter("grain_tex", grainTex);

        var rect = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(_worldW, _worldH),
            Material = _oceanMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _oceanLayer.AddChild(rect);

        var gridColor = new Color(0.84f, 0.78f, 0.64f, 0.08f);
        for (int i = 1; i < 24; i++)
        {
            float gx = _worldW * i / 24f;
            var line = new Line2D { Width = 1.2f, DefaultColor = gridColor, Antialiased = true };
            line.AddPoint(new Vector2(gx, 0));
            line.AddPoint(new Vector2(gx, _worldH));
            _oceanLayer.AddChild(line);
        }
        for (int j = 1; j < 14; j++)
        {
            float gy = _worldH * j / 14f;
            var line = new Line2D { Width = 1.2f, DefaultColor = gridColor, Antialiased = true };
            line.AddPoint(new Vector2(0, gy));
            line.AddPoint(new Vector2(_worldW, gy));
            _oceanLayer.AddChild(line);
        }
    }

    private void BuildBaseContinentsClean()
    {
        const string basePath = "res://assets/map/base_land_vector.json";
        if (!Godot.FileAccess.FileExists(basePath))
            return;

        string json = Godot.FileAccess.GetFileAsString(basePath);
        using var doc = JsonDocument.Parse(json);

        var desertColor = new Color("c2b596");
        foreach (var ring in doc.RootElement.GetProperty("rings").EnumerateArray())
        {
            var pts = new Vector2[ring.GetArrayLength()];
            int k = 0;
            foreach (var pt in ring.EnumerateArray())
                pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            if (pts.Length < 3) continue;

            var poly = new Polygon2D
            {
                Polygon = pts,
                Color = desertColor,
                Antialiased = true
            };
            _baseLandLayer.AddChild(poly);
        }
    }

    private void BuildProvincesWorld()
    {
        const string path = "res://assets/map/world_1792_provinces.json";
        if (!Godot.FileAccess.FileExists(path))
        {
            _statusLabel.Text = "Hata: world_1792_provinces.json bulunamadi.";
            return;
        }

        string json = Godot.FileAccess.GetFileAsString(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        _worldW = root.GetProperty("worldWidth").GetSingle();
        _worldH = root.GetProperty("worldHeight").GetSingle();

        var provBorderCol = new Color(0.14f, 0.11f, 0.08f, 0.60f);
        var countryBorderCol = new Color("15110c");

        int groupId = 0;
        foreach (var p in root.GetProperty("provinces").EnumerateArray())
        {
            string country = p.GetProperty("country").GetString() ?? "";
            string name = p.GetProperty("name").GetString() ?? "";
            string capital = p.GetProperty("capital").GetString() ?? "";
            Color col = new Color(p.GetProperty("color").GetString() ?? "#8f8470");
            bool isSubdivided = capital.Length > 0;

            var list = new List<int>();
            foreach (var ring in p.GetProperty("rings").EnumerateArray())
            {
                var pts = new Vector2[ring.GetArrayLength()];
                float minX = float.MaxValue, minY = float.MaxValue;
                float maxX = float.MinValue, maxY = float.MinValue;
                int k = 0;
                foreach (var pt in ring.EnumerateArray())
                {
                    float px = pt[0].GetSingle();
                    float py = pt[1].GetSingle();
                    pts[k++] = new Vector2(px, py);
                    if (px < minX) minX = px;
                    if (py < minY) minY = py;
                    if (px > maxX) maxX = px;
                    if (py > maxY) maxY = py;
                }

                if (pts.Length < 3) continue;

                var poly = new Polygon2D
                {
                    Polygon = pts,
                    Color = col,
                    Antialiased = true
                };
                _landLayer.AddChild(poly);

                int idx = _provinces.Count;
                _provinces.Add(new ProvinceEntry
                {
                    Poly = poly,
                    Bounds = new Rect2(minX, minY, maxX - minX, maxY - minY),
                    Country = country,
                    Name = name,
                    Capital = capital,
                    BaseColor = col,
                    GroupId = groupId
                });
                list.Add(idx);

                // Ince ic vilayet siniri (yalnizca alt bolumlere ayrilan buyuk devletler icin)
                if (isSubdivided)
                {
                    var pLine = new Line2D
                    {
                        Points = pts,
                        Closed = true,
                        Width = 0.9f,
                        DefaultColor = provBorderCol,
                        JointMode = Line2D.LineJointMode.Round,
                        Antialiased = true
                    };
                    _provinceBorderLayer.AddChild(pLine);
                    _provinceBorderLines.Add(pLine);
                }
            }

            if (list.Count > 0)
            {
                _groupToIndices[groupId] = list;
                groupId++;
            }
        }

        // Kalin dis devlet sinirlari
        foreach (var cb in root.GetProperty("countryBorders").EnumerateArray())
        {
            bool major = cb.GetProperty("major").GetBoolean();
            var ring = cb.GetProperty("ring");
            var pts = new Vector2[ring.GetArrayLength()];
            int k = 0;
            foreach (var pt in ring.EnumerateArray())
                pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            if (pts.Length < 3) continue;

            var cLine = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = major ? 2.6f : 1.5f,
                DefaultColor = countryBorderCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryBorderLayer.AddChild(cLine);
            _countryBorderLines.Add((cLine, major));
        }

        var serifBold = new SystemFont
        {
            FontNames = new[] { "Georgia", "Times New Roman", "Palatino Linotype", "Serif" },
            FontWeight = 700
        };
        var serifCity = new SystemFont
        {
            FontNames = new[] { "Georgia", "Times New Roman", "Serif" },
            FontWeight = 600
        };

        // Baskent yildizlari ve vilayet merkez noktalari
        foreach (var cap in root.GetProperty("capitals").EnumerateArray())
        {
            string city = cap.GetProperty("city").GetString() ?? "";
            float cx = cap.GetProperty("x").GetSingle();
            float cy = cap.GetProperty("y").GetSingle();
            bool isCountryCap = cap.GetProperty("isCountryCapital").GetBoolean();

            if (isCountryCap)
            {
                var star = new Label
                {
                    Text = "★",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                star.AddThemeFontSizeOverride("font_size", 16);
                star.AddThemeColorOverride("font_color", new Color("f7d475"));
                star.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.06f, 0.04f, 0.95f));
                star.AddThemeConstantOverride("outline_size", 4);
                star.ResetSize();
                star.Position = new Vector2(cx, cy) - star.GetMinimumSize() * 0.5f;
                _cityLayer.AddChild(star);
                _capitalNodes.Add(star);
            }
            else
            {
                var dot = new Label
                {
                    Text = "●",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                dot.AddThemeFontSizeOverride("font_size", 7);
                dot.AddThemeColorOverride("font_color", new Color("f2e6cf"));
                dot.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.06f, 0.04f, 0.92f));
                dot.AddThemeConstantOverride("outline_size", 3);
                dot.ResetSize();
                dot.Position = new Vector2(cx, cy) - dot.GetMinimumSize() * 0.5f;
                _cityLayer.AddChild(dot);
                _cityNodes.Add(dot);
            }

            var cLbl = new Label
            {
                Text = city,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            cLbl.AddThemeFontOverride("font", serifCity);
            cLbl.AddThemeFontSizeOverride("font_size", isCountryCap ? 13 : 10);
            cLbl.AddThemeColorOverride("font_color", isCountryCap ? new Color("fff2cc") : new Color("f0e6d2"));
            cLbl.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.05f, 0.04f, 0.92f));
            cLbl.AddThemeConstantOverride("outline_size", isCountryCap ? 4 : 3);
            cLbl.ResetSize();
            cLbl.Position = new Vector2(cx, cy - (isCountryCap ? 16f : 11f)) - cLbl.GetMinimumSize() * 0.5f;
            _labelLayer.AddChild(cLbl);
            _cityLabels.Add(cLbl);
        }

        // Ulke isimleri
        foreach (var l in root.GetProperty("labels").EnumerateArray())
        {
            string text = l.GetProperty("text").GetString() ?? "";
            float lx = l.GetProperty("x").GetSingle();
            float ly = l.GetProperty("y").GetSingle();
            int size = l.GetProperty("size").GetInt32();
            bool major = l.GetProperty("major").GetBoolean();

            var lbl = new Label
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontOverride("font", serifBold);
            lbl.AddThemeFontSizeOverride("font_size", size);
            lbl.AddThemeColorOverride("font_color", major ? new Color("f8f1e3") : new Color("ede3d2"));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.07f, 0.06f, 0.92f));
            lbl.AddThemeConstantOverride("outline_size", major ? 6 : 4);
            lbl.ResetSize();
            lbl.Position = new Vector2(lx, ly) - lbl.GetMinimumSize() * 0.5f;
            _labelLayer.AddChild(lbl);
            if (major) _countryMajorLabels.Add(lbl);
            else _countryMinorLabels.Add(lbl);
        }
    }

    private void BuildParchmentOverlay()
    {
        var grainTex = GD.Load<Texture2D>("res://assets/map/parchment_grain.png");
        var ovShader = GD.Load<Shader>("res://shaders/parchment_overlay.gdshader");
        var ovMat = new ShaderMaterial { Shader = ovShader };
        ovMat.SetShaderParameter("grain_tex", grainTex);
        ovMat.SetShaderParameter("strength", 0.20f);

        var rect = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(_worldW, _worldH),
            Material = ovMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _grainLayer.AddChild(rect);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _oceanMat?.SetShaderParameter("time_sec", (float)_elapsed);

        float z = Mathf.Max(_camera.Zoom.X, 0.22f);

        // Cift kademeli sinir kalinliklari zoom'a gore keskin olceklenir
        float cwMajor = Mathf.Clamp(2.5f / z, 0.45f, 3.8f);
        float cwMinor = Mathf.Clamp(1.45f / z, 0.30f, 2.4f);
        foreach (var (line, major) in _countryBorderLines)
            line.Width = major ? cwMajor : cwMinor;

        float pw = Mathf.Clamp(0.85f / z, 0.16f, 1.35f);
        foreach (var line in _provinceBorderLines)
            line.Width = pw;

        // Zoom LOD: uzak mesafede sade ulke isimleri, yaklasinca vilayet & sehirler
        bool showMinorCountries = z >= 1.15f;
        foreach (var lbl in _countryMinorLabels)
            lbl.Visible = showMinorCountries;

        // Ulke isimleri cok yaklasinca hafif saydamlasir ki vilayetleri kapatmasin
        float majorAlpha = z >= 1.35f ? Mathf.Clamp(1.0f - (z - 1.35f) * 0.45f, 0.22f, 1.0f) : 1.0f;
        foreach (var lbl in _countryMajorLabels)
            lbl.Modulate = new Color(1f, 1f, 1f, majorAlpha);

        bool showCapitals = z >= 0.75f;
        foreach (var n in _capitalNodes) n.Visible = showCapitals;

        bool showCities = z >= 0.98f;
        foreach (var n in _cityNodes) n.Visible = showCities;
        foreach (var lbl in _cityLabels) lbl.Visible = showCities;

        UpdateHover();
    }

    private void SetGroupTint(int groupId, int mode)
    {
        if (groupId < 0 || !_groupToIndices.TryGetValue(groupId, out var indices))
            return;
        foreach (int idx in indices)
        {
            var e = _provinces[idx];
            if (mode == 0) e.Poly.Color = e.BaseColor;
            else if (mode == 1) e.Poly.Color = e.BaseColor.Lightened(0.18f);
            else e.Poly.Color = e.BaseColor.Lerp(new Color("e0b25c"), 0.42f);
        }
    }

    private void UpdateHover()
    {
        Vector2 mp = GetGlobalMousePosition();
        int foundGroup = -1;
        string foundCountry = "";
        string foundName = "";
        string foundCap = "";

        for (int i = _provinces.Count - 1; i >= 0; i--)
        {
            var p = _provinces[i];
            if (!p.Bounds.HasPoint(mp)) continue;
            if (Geometry2D.IsPointInPolygon(mp, p.Poly.Polygon))
            {
                foundGroup = p.GroupId;
                foundCountry = p.Country;
                foundName = p.Name;
                foundCap = p.Capital;
                break;
            }
        }

        if (foundGroup != _hoveredGroup)
        {
            if (_hoveredGroup >= 0 && _hoveredGroup != _selectedGroup)
                SetGroupTint(_hoveredGroup, 0);

            _hoveredGroup = foundGroup;
            if (_hoveredGroup >= 0 && _hoveredGroup != _selectedGroup)
                SetGroupTint(_hoveredGroup, 1);
        }

        if (foundGroup >= 0)
        {
            if (!string.IsNullOrEmpty(foundCap))
                _statusLabel.Text = $"{foundCountry}  •  {foundName} ({foundCap})  |  Zoom: {_camera.Zoom.X:F2}x  |  Vilayet Sistemi (Adım 3)";
            else
                _statusLabel.Text = $"{foundCountry}  |  Zoom: {_camera.Zoom.X:F2}x  |  Vilayet Sistemi (Adım 3)";
        }
        else
        {
            _statusLabel.Text = $"Açık Deniz / Sahipsiz Bölge  |  Zoom: {_camera.Zoom.X:F2}x  |  Kaydır: WASD / Sağ Tık";
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (_selectedGroup >= 0)
                SetGroupTint(_selectedGroup, 0);

            _selectedGroup = _hoveredGroup;
            if (_selectedGroup >= 0)
                SetGroupTint(_selectedGroup, 2);
        }
    }
}
