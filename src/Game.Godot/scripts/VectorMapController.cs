using Godot;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Harita Adim 4 — Victoria 3 Kagit Harita (Engraved Atlas):
/// - Mobil oyun tipi beyaz+kalin siyah konturlu yazilar tamamen kaldirildi.
/// - Yerine koyu murekkep serif tipografi, genis harf araligi ve ulke eksenine gore egimli yerlesim.
/// - Cift gecisli ulke sinirlari (yumusak murekkep golgesi + keskin koyu cizgi) ve ince sepya vilayet sinirlari.
/// - Unicode ★/● yerine %100 vektor cizimli baskent rozeti ve ince sehir noktalari.
/// - Desature/pastel 19. yuzyil litografi/parsomen renk paleti + ekran kenari vinyeti.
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
    private Node2D _countryShadowLayer = null!;
    private Node2D _countryBorderLayer = null!;
    private Node2D _cityLayer = null!;
    private Node2D _labelLayer = null!;
    private CanvasLayer _vignetteLayer = null!;

    private ShaderMaterial? _oceanMat;
    private double _elapsed;

    private readonly List<Line2D> _provinceBorderLines = new();
    private readonly List<(Line2D Shadow, Line2D Line, bool Major)> _countryBorderLines = new();
    private readonly List<Label> _countryMajorLabels = new();
    private readonly List<Label> _countryMinorLabels = new();
    private readonly List<Node2D> _capitalMarkers = new();
    private readonly List<Node2D> _cityMarkers = new();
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

    // 18 buyuk devlet icin harita uzerinde zarif aci (derece) ayarlari
    private static readonly Dictionary<string, float> LabelAngles = new()
    {
        ["OSMANLI\nİMPARATORLUĞU"] = -8.5f,
        ["AVUSTURYA\nKUTSAL ROMA"] = -10.0f,
        ["BÜYÜK\nBRİTANYA"] = -70.0f,
        ["DANİMARKA\nNORVEÇ"] = -48.0f,
        ["İSVEÇ"] = -52.0f,
        ["FRANSA"] = -4.0f,
        ["İSPANYA"] = -3.0f,
        ["PORTEKİZ"] = -82.0f,
        ["PRUSYA"] = -8.0f,
        ["LEHİSTAN\nLİTVANYA"] = -7.0f,
        ["RUS\nİMPARATORLUĞU"] = -5.0f,
        ["İRAN"] = 12.0f,
        ["FAS"] = -32.0f,
        ["HOLLANDA"] = -15.0f,
        ["ABD (1792)"] = -12.0f,
        ["QING\nHANEDANI"] = -3.0f,
        ["TOKUGAWA\nJAPONYA"] = -42.0f,
        ["MARATHA"] = 8.0f,
    };

    private static string TrackText(string text, int spaces = 1)
    {
        if (spaces <= 0 || string.IsNullOrEmpty(text)) return text;
        string sep = new string(' ', spaces);
        var lines = text.Split('\n');
        var sb = new StringBuilder();
        for (int li = 0; li < lines.Length; li++)
        {
            if (li > 0) sb.Append('\n');
            string line = lines[li].Trim();
            for (int i = 0; i < line.Length; i++)
            {
                sb.Append(line[i]);
                if (i < line.Length - 1)
                {
                    if (line[i] == ' ') sb.Append(' ');
                    else sb.Append(sep);
                }
            }
        }
        return sb.ToString();
    }

    private static Color ToPaperWash(Color src)
    {
        var parchment = new Color("cfc0a2");
        var washed = src.Lerp(parchment, 0.27f);
        float lum = washed.R * 0.299f + washed.G * 0.587f + washed.B * 0.114f;
        return washed.Lerp(new Color(lum, lum * 0.96f, lum * 0.89f), 0.16f);
    }

    public override void _Ready()
    {
        _camera = GetNode<Camera2D>("MapCamera");
        _statusLabel = GetNode<Label>("HUD/InfoPanel/StatusLabel");

        _oceanLayer = new Node2D { Name = "OceanLayer" };
        _baseLandLayer = new Node2D { Name = "BaseLandLayer" };
        _landLayer = new Node2D { Name = "LandLayer" };
        _grainLayer = new Node2D { Name = "GrainLayer" };
        _provinceBorderLayer = new Node2D { Name = "ProvinceBorderLayer" };
        _countryShadowLayer = new Node2D { Name = "CountryShadowLayer" };
        _countryBorderLayer = new Node2D { Name = "CountryBorderLayer" };
        _cityLayer = new Node2D { Name = "CityLayer" };
        _labelLayer = new Node2D { Name = "LabelLayer" };

        AddChild(_oceanLayer);
        AddChild(_baseLandLayer);
        AddChild(_landLayer);
        AddChild(_grainLayer);
        AddChild(_provinceBorderLayer);
        AddChild(_countryShadowLayer);
        AddChild(_countryBorderLayer);
        AddChild(_cityLayer);
        AddChild(_labelLayer);

        BuildOcean();
        BuildBaseContinentsClean();
        BuildProvincesWorld();
        BuildParchmentOverlay();
        BuildVignette();

        _camera.Position = new Vector2(_worldW * 0.585f, _worldH * 0.345f);
        _camera.Zoom = new Vector2(1.06f, 1.06f);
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

        var gridColor = new Color(0.86f, 0.80f, 0.66f, 0.08f);
        for (int i = 1; i < 24; i++)
        {
            float gx = _worldW * i / 24f;
            var line = new Line2D { Width = 1.0f, DefaultColor = gridColor, Antialiased = true };
            line.AddPoint(new Vector2(gx, 0));
            line.AddPoint(new Vector2(gx, _worldH));
            _oceanLayer.AddChild(line);
        }
        for (int j = 1; j < 14; j++)
        {
            float gy = _worldH * j / 14f;
            var line = new Line2D { Width = 1.0f, DefaultColor = gridColor, Antialiased = true };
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

        var desertColor = new Color("d2c5a6");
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

        var provBorderCol = new Color(0.16f, 0.12f, 0.08f, 0.36f);
        var countryShadowCol = new Color(0.12f, 0.09f, 0.06f, 0.20f);
        var countryBorderCol = new Color(0.12f, 0.09f, 0.06f, 0.88f);

        int groupId = 0;
        foreach (var p in root.GetProperty("provinces").EnumerateArray())
        {
            string country = p.GetProperty("country").GetString() ?? "";
            string name = p.GetProperty("name").GetString() ?? "";
            string capital = p.GetProperty("capital").GetString() ?? "";
            Color rawCol = new Color(p.GetProperty("color").GetString() ?? "#8f8470");
            Color col = ToPaperWash(rawCol);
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

                if (isSubdivided)
                {
                    var pLine = new Line2D
                    {
                        Points = pts,
                        Closed = true,
                        Width = 0.75f,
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

        foreach (var cb in root.GetProperty("countryBorders").EnumerateArray())
        {
            bool major = cb.GetProperty("major").GetBoolean();
            var ring = cb.GetProperty("ring");
            var pts = new Vector2[ring.GetArrayLength()];
            int k = 0;
            foreach (var pt in ring.EnumerateArray())
                pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            if (pts.Length < 3) continue;

            var shadow = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = major ? 5.6f : 3.2f,
                DefaultColor = countryShadowCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryShadowLayer.AddChild(shadow);

            var cLine = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = major ? 1.9f : 1.15f,
                DefaultColor = countryBorderCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryBorderLayer.AddChild(cLine);
            _countryBorderLines.Add((shadow, cLine, major));
        }

        var atlasCountryFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 600
        };
        var atlasCityFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 500,
            FontItalic = true
        };
        var atlasCapFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700
        };

        foreach (var cap in root.GetProperty("capitals").EnumerateArray())
        {
            string city = cap.GetProperty("city").GetString() ?? "";
            float cx = cap.GetProperty("x").GetSingle();
            float cy = cap.GetProperty("y").GetSingle();
            bool isCountryCap = cap.GetProperty("isCountryCapital").GetBoolean();

            var marker = new CartographicMarker
            {
                Position = new Vector2(cx, cy),
                IsCapital = isCountryCap
            };
            _cityLayer.AddChild(marker);
            if (isCountryCap) _capitalMarkers.Add(marker);
            else _cityMarkers.Add(marker);

            var cLbl = new Label
            {
                Text = isCountryCap ? TrackText(city.ToUpperInvariant(), 1) : city,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            cLbl.AddThemeFontOverride("font", isCountryCap ? atlasCapFont : atlasCityFont);
            cLbl.AddThemeFontSizeOverride("font_size", isCountryCap ? 10 : 8);
            cLbl.AddThemeColorOverride("font_color", isCountryCap ? new Color(0.11f, 0.08f, 0.05f, 0.92f) : new Color(0.14f, 0.11f, 0.08f, 0.82f));
            cLbl.AddThemeColorOverride("font_outline_color", new Color(0.93f, 0.88f, 0.78f, 0.42f));
            cLbl.AddThemeConstantOverride("outline_size", 2);
            cLbl.ResetSize();
            cLbl.Position = new Vector2(cx, cy - (isCountryCap ? 12f : 8.5f)) - cLbl.GetMinimumSize() * 0.5f;
            _labelLayer.AddChild(cLbl);
            _cityLabels.Add(cLbl);
        }

        foreach (var l in root.GetProperty("labels").EnumerateArray())
        {
            string rawText = l.GetProperty("text").GetString() ?? "";
            float lx = l.GetProperty("x").GetSingle();
            float ly = l.GetProperty("y").GetSingle();
            int size = l.GetProperty("size").GetInt32();
            bool major = l.GetProperty("major").GetBoolean();

            string display = major ? TrackText(rawText, rawText.Length > 14 ? 1 : 2) : rawText;
            int adjSize = major ? Mathf.Max(10, (int)(size * 0.78f)) : Mathf.Max(8, (int)(size * 0.82f));

            var lbl = new Label
            {
                Text = display,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontOverride("font", atlasCountryFont);
            lbl.AddThemeFontSizeOverride("font_size", adjSize);
            lbl.AddThemeColorOverride("font_color", major ? new Color(0.12f, 0.09f, 0.06f, 0.82f) : new Color(0.15f, 0.12f, 0.09f, 0.68f));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.92f, 0.87f, 0.76f, 0.24f));
            lbl.AddThemeConstantOverride("outline_size", 2);
            lbl.AddThemeConstantOverride("line_spacing", major ? 2 : 0);
            lbl.ResetSize();

            Vector2 minSz = lbl.GetMinimumSize();
            lbl.PivotOffset = minSz * 0.5f;
            lbl.Position = new Vector2(lx, ly) - minSz * 0.5f;
            if (LabelAngles.TryGetValue(rawText, out float deg))
                lbl.RotationDegrees = deg;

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
        ovMat.SetShaderParameter("strength", 0.28f);

        var rect = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(_worldW, _worldH),
            Material = ovMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _grainLayer.AddChild(rect);
    }

    private void BuildVignette()
    {
        _vignetteLayer = new CanvasLayer { Layer = 2 };
        var vigShader = GD.Load<Shader>("res://shaders/paper_vignette.gdshader");
        var vigMat = new ShaderMaterial { Shader = vigShader };
        vigMat.SetShaderParameter("intensity", 0.26f);
        vigMat.SetShaderParameter("softness", 0.60f);

        var vigRect = new ColorRect
        {
            AnchorRight = 1f,
            AnchorBottom = 1f,
            Material = vigMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _vignetteLayer.AddChild(vigRect);
        AddChild(_vignetteLayer);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _oceanMat?.SetShaderParameter("time_sec", (float)_elapsed);

        float z = Mathf.Max(_camera.Zoom.X, 0.22f);

        float cwMajor = Mathf.Clamp(1.85f / z, 0.42f, 2.8f);
        float cwMinor = Mathf.Clamp(1.10f / z, 0.28f, 1.8f);
        foreach (var (shadow, line, major) in _countryBorderLines)
        {
            line.Width = major ? cwMajor : cwMinor;
            shadow.Width = (major ? cwMajor : cwMinor) * 2.75f;
        }

        float pw = Mathf.Clamp(0.68f / z, 0.14f, 1.1f);
        foreach (var line in _provinceBorderLines)
            line.Width = pw;

        float mScale = Mathf.Clamp(1.0f / Mathf.Sqrt(z), 0.55f, 1.35f);
        bool showCapitals = z >= 0.72f;
        foreach (var m in _capitalMarkers)
        {
            m.Visible = showCapitals;
            m.Scale = new Vector2(mScale, mScale);
        }

        bool showCities = z >= 1.12f;
        foreach (var m in _cityMarkers)
        {
            m.Visible = showCities;
            m.Scale = new Vector2(mScale, mScale);
        }
        foreach (var lbl in _cityLabels)
            lbl.Visible = showCities;

        bool showMinorCountries = z >= 1.15f;
        foreach (var lbl in _countryMinorLabels)
            lbl.Visible = showMinorCountries;

        float majorAlpha = z >= 1.35f ? Mathf.Clamp(1.0f - (z - 1.35f) * 0.55f, 0.16f, 1.0f) : 1.0f;
        foreach (var lbl in _countryMajorLabels)
            lbl.Modulate = new Color(1f, 1f, 1f, majorAlpha);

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
            else if (mode == 1) e.Poly.Color = e.BaseColor.Lightened(0.12f);
            else e.Poly.Color = e.BaseColor.Lerp(new Color("d4a85a"), 0.34f);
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
                _statusLabel.Text = $"{foundCountry}  •  {foundName} ({foundCap})  |  Zoom: {_camera.Zoom.X:F2}x  |  Kağıt Harita (Adım 4)";
            else
                _statusLabel.Text = $"{foundCountry}  |  Zoom: {_camera.Zoom.X:F2}x  |  Kağıt Harita (Adım 4)";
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

/// <summary>
/// Unicode emoji yerine %100 keskin vektor cizimli 19. yuzyil baskent rozeti ve sehir noktasi.
/// </summary>
public partial class CartographicMarker : Node2D
{
    public bool IsCapital;

    public override void _Draw()
    {
        var ink = new Color(0.14f, 0.10f, 0.07f, 0.92f);
        var cream = new Color(0.95f, 0.90f, 0.78f, 0.95f);

        if (IsCapital)
        {
            DrawCircle(Vector2.Zero, 4.6f, cream);
            DrawArc(Vector2.Zero, 4.6f, 0f, Mathf.Tau, 20, ink, 1.1f, true);
            DrawArc(Vector2.Zero, 3.3f, 0f, Mathf.Tau, 20, new Color(0.68f, 0.50f, 0.22f, 0.9f), 0.7f, true);

            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.Pi / 2f + i * Mathf.Pi / 5f;
                float r = (i % 2 == 0) ? 2.6f : 1.15f;
                pts[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            DrawColoredPolygon(pts, ink);
        }
        else
        {
            DrawCircle(Vector2.Zero, 2.2f, cream);
            DrawArc(Vector2.Zero, 2.2f, 0f, Mathf.Tau, 14, ink, 0.85f, true);
        }
    }
}
