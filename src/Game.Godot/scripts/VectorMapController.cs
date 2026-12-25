using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Victoria 3 kağıt harita (19. yüzyıl gravür atlas) vektör harita kontrolcüsü (v2):
/// - GPU-kırpmalı (ClipChildren) Victoria 3 suluboya iç kenar şeridi: sıfır okyanus taşması, sıfır köşe kırılması.
/// - 19. yüzyıl resimsel (painterly) gölgeli dağ kabartmaları + yumuşak doruk siluetleri (tırtıl çizgisi yok).
/// - 4 yönlü akıllı başkent/şehir ve küçük devlet etiket çakışma önleyici + gerçek font kutulu kavisli başlıklar.
/// - Birleşik 19. yüzyıl koyu sepya taşbaskı tipografi + O(1) uzamsal ızgara + altın gravür seçim çerçevesi.
/// </summary>
public partial class VectorMapController : Node2D
{
    private static readonly CultureInfo TrCulture = new("tr-TR");

    private MapCamera _camera = null!;
    private Label _statusLabel = null!;

    private Node2D _oceanLayer = null!;
    private Node2D _nauticalOverlayLayer = null!;
    private Node2D _coastShelfLayer = null!;
    private Node2D _baseLandLayer = null!;
    private Node2D _landLayer = null!;
    private Node2D _innerCoastLayer = null!;
    private Node2D _reliefLayer = null!;
    private Node2D _riverLayer = null!;
    private Node2D _grainLayer = null!;
    private Node2D _provinceBorderLayer = null!;
    private Node2D _countryShadowLayer = null!;
    private Node2D _countryBorderLayer = null!;
    private Node2D _selectionOutlineLayer = null!;
    private Node2D _cityLayer = null!;
    private Node2D _labelLayer = null!;
    private CanvasLayer _vignetteLayer = null!;

    private ShaderMaterial? _oceanMat;
    private double _elapsed;

    private readonly List<Line2D> _coastContourLines = new();
    private readonly List<(Line2D Shadow, Line2D Ink)> _innerCoastLines = new();
    private readonly List<(Line2D Halo, Line2D Line, int Tier)> _riverLines = new();
    private readonly List<(Line2D Highlight, Line2D Ink)> _provinceBorderLines = new();
    private readonly List<(Line2D Shadow, Line2D Line, bool Major)> _countryBorderLines = new();

    private readonly List<(CurvedAtlasLabel Node, int Priority)> _curvedLabels = new();
    private readonly List<MinorCountryLabelEntry> _countryMinorLabels = new();
    private readonly List<Node2D> _capitalMarkers = new();
    private readonly List<Node2D> _cityMarkers = new();

    private struct MinorCountryLabelEntry
    {
        public Label Lbl;
        public Vector2 Anchor;
    }

    private struct CityLabelEntry
    {
        public Label Lbl;
        public Vector2 Anchor;
        public bool IsCapital;
    }
    private readonly List<CityLabelEntry> _cityLabels = new();
    private SoftMountainReliefNode? _mountainNode;
    private ProvinceOutlineNode _selectionOutlineNode = null!;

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

    private struct CountryBorderRing
    {
        public Vector2[] Pts;
        public Rect2 Bounds;
        public bool Major;
        public string OwnerCountry;
    }

    private readonly List<ProvinceEntry> _provinces = new();
    private readonly Dictionary<int, List<int>> _groupToIndices = new();
    private readonly Dictionary<string, Color> _countryColorLookup = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Color> _countryRichColorLookup = new(StringComparer.OrdinalIgnoreCase);

    // O(1) uzamsal vilayet tarama ızgarası
    private const int GridCols = 64;
    private const int GridRows = 40;
    private readonly List<int>?[,] _spatialGrid = new List<int>?[GridCols, GridRows];

    private int _selectedGroup = -1;
    private int _hoveredGroup = -1;
    private string _hoveredCountry = "";
    private string _hoveredName = "";
    private string _hoveredCap = "";

    private float _worldW = 8000f;
    private float _worldH = 5000f;
    private const float ArcticTopMargin = 280f;

    // Kirli-durum (dirty tracking)
    private float _lastZoom = -1f;
    private Vector2 _lastMouseWorld = new(float.NaN, float.NaN);

    // 19. yüzyıl taşbaskı (lithography) / Victoria 3 kağıt harita zengin sınır renk paleti
    private static readonly Dictionary<string, Color> MajorPalette = new()
    {
        ["Osmanlı İmparatorluğu"]     = new Color("a64c40"), // sıcak bordo-kiremit
        ["Avusturya / Kutsal Roma"]   = new Color("d4be84"), // imparatorluk krem-altın
        ["Rus İmparatorluğu"]         = new Color("5f7e58"), // imparatorluk zeytin-yeşil
        ["Fransa Krallığı"]           = new Color("56779c"), // tozlu kraliyet mavisi
        ["Büyük Britanya"]            = new Color("ad5d63"), // soluk gül-kırmızı
        ["İran (Kaçar)"]              = new Color("52867c"), // yumuşak adaçayı-turkuaz
        ["İspanya Krallığı"]          = new Color("c69c52"), // soluk kehribar-hardal
        ["Portekiz Krallığı"]         = new Color("5a8468"), // yumuşak çam-adaçayı
        ["Prusya Krallığı"]           = new Color("5d6c7d"), // Prusya kurşuni-mavisi
        ["Lehistan-Litvanya Birliği"] = new Color("926579"), // tozlu erik-gül
        ["İsveç Krallığı"]            = new Color("60869e"), // kuzey fiyort mavisi
        ["Danimarka-Norveç"]          = new Color("9c5e5a"), // soluk tuğla
        ["Hollanda (Birleşik Eyal.)"] = new Color("c2834e"), // yumuşak bakır-turuncu
        ["Fas Sultanlığı"]            = new Color("b57e5e"), // sıcak çöl kiremiti
        ["ABD (1792)"]                = new Color("587c9e"), // soluk çelik mavisi
        ["Qing Hanedanı"]             = new Color("c6a054"), // imparatorluk hardalı
        ["Tokugawa Japonya"]          = new Color("b0706a"), // soluk mercan-kil
        ["Maratha Konfederasyonu"]    = new Color("c68d56"), // yumuşak safran
    };

    private static readonly Color HoverTintGold = new("dcb25e");
    private static readonly Color ParchmentRef = new("dad0b6");
    private static readonly Color DesertBaseColor = new("ddd3bc");

    // Kontrast etiket çiftleri — 19. yüzyıl taşbaskı koyu sepya mürekkep öncelikli
    private static readonly Color LightTextOnDark = new("f5ebd6");
    private static readonly Color DarkHaloOnDark = new(0.102f, 0.075f, 0.051f, 0.72f);
    private static readonly Color DarkTextOnLight = new("1c140d");
    private static readonly Color LightHaloOnLight = new(0.968f, 0.935f, 0.858f, 0.62f);

    /// <summary>
    /// Sınır suluboya şeridi için zengin, doygun ülke rengi.
    /// </summary>
    private static Color ResolveRichCountryColor(string country, Color rawCol)
    {
        if (MajorPalette.TryGetValue(country, out Color curated))
            return curated;
        return ToPaperWash(rawCol, 0.22f);
    }

    /// <summary>
    /// Ülke iç dolgusu için Victoria 3 tarzı havadar parşömen-suluboya tonu.
    /// İç dolgu hafifçe parşömene açılır, sınırlar zengin suluboya şeridiyle derinlik kazanır.
    /// </summary>
    private static Color ResolveInteriorCountryColor(string country, Color rawCol)
    {
        Color rich = ResolveRichCountryColor(country, rawCol);
        return rich.Lerp(ParchmentRef, 0.32f);
    }

    private static Color ToPaperWash(Color src, float parchmentMix = 0.30f)
    {
        Color washed = src.Lerp(ParchmentRef, parchmentMix);
        float lum = washed.R * 0.299f + washed.G * 0.587f + washed.B * 0.114f;
        return washed.Lerp(new Color(lum, lum * 0.965f, lum * 0.90f), 0.18f);
    }

    private static float Luminance(Color c) => c.R * 0.299f + c.G * 0.587f + c.B * 0.114f;

    private static (Color Ink, Color Halo, bool IsDarkBg) GetContrastPair(Color bg, float inkAlpha = 0.94f)
    {
        // 19. yüzyıl kağıt atlaslarında mürekkep koyu sepyadır; yalnızca çok koyu renklerde krem kullanılır
        bool darkBg = Luminance(bg) < 0.38f;
        if (darkBg)
            return (LightTextOnDark with { A = inkAlpha }, DarkHaloOnDark, true);
        return (DarkTextOnLight with { A = inkAlpha }, LightHaloOnLight, false);
    }

    private bool TrySampleProvinceAt(Vector2 pt, out ProvinceEntry hit)
    {
        hit = default;
        if (_worldW <= 0f || _worldH <= 0f) return false;

        int gx = Mathf.Clamp((int)(pt.X / _worldW * GridCols), 0, GridCols - 1);
        int gy = Mathf.Clamp((int)(pt.Y / _worldH * GridRows), 0, GridRows - 1);
        var cell = _spatialGrid[gx, gy];
        if (cell == null) return false;

        for (int i = cell.Count - 1; i >= 0; i--)
        {
            var p = _provinces[cell[i]];
            if (!p.Bounds.HasPoint(pt)) continue;
            if (Geometry2D.IsPointInPolygon(pt, p.Poly.Polygon))
            {
                hit = p;
                return true;
            }
        }
        return false;
    }

    private Color SampleBackgroundColorAt(Vector2 pt, Color fallback)
    {
        if (TrySampleProvinceAt(pt, out var hit))
            return hit.BaseColor;
        return fallback;
    }

    private void IndexProvinceInGrid(int provIndex, Rect2 bounds)
    {
        int x0 = Mathf.Clamp((int)(bounds.Position.X / _worldW * GridCols), 0, GridCols - 1);
        int x1 = Mathf.Clamp((int)((bounds.Position.X + bounds.Size.X) / _worldW * GridCols), 0, GridCols - 1);
        int y0 = Mathf.Clamp((int)(bounds.Position.Y / _worldH * GridRows), 0, GridRows - 1);
        int y1 = Mathf.Clamp((int)((bounds.Position.Y + bounds.Size.Y) / _worldH * GridRows), 0, GridRows - 1);

        for (int gx = x0; gx <= x1; gx++)
        {
            for (int gy = y0; gy <= y1; gy++)
            {
                _spatialGrid[gx, gy] ??= new List<int>(4);
                _spatialGrid[gx, gy]!.Add(provIndex);
            }
        }
    }

    private static Vector2 ProjectMiller(float lonDeg, float latDeg, float worldW, float worldH)
    {
        float x = (lonDeg + 180f) / 360f * worldW;
        float myTop = MillerY(78f);
        float myBot = MillerY(-56f);
        float y = (myTop - MillerY(latDeg)) / (myTop - myBot) * worldH;
        return new Vector2(x, y);
    }

    private static float MillerY(float latDeg)
    {
        float lat = Mathf.DegToRad(Mathf.Clamp(latDeg, -80f, 84f));
        return 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * lat));
    }

    public override void _Ready()
    {
        _camera = GetNode<MapCamera>("MapCamera");
        _statusLabel = GetNode<Label>("HUD/InfoPanel/StatusLabel");

        LoadWorldDimensions();

        _oceanLayer = new Node2D { Name = "OceanLayer" };
        _nauticalOverlayLayer = new Node2D { Name = "NauticalOverlayLayer" };
        _coastShelfLayer = new Node2D { Name = "CoastShelfLayer" };
        _baseLandLayer = new Node2D { Name = "BaseLandLayer" };
        _landLayer = new Node2D { Name = "LandLayer" };
        _innerCoastLayer = new Node2D { Name = "InnerCoastLayer" };
        _reliefLayer = new Node2D { Name = "ReliefLayer" };
        _riverLayer = new Node2D { Name = "RiverLayer" };
        _grainLayer = new Node2D { Name = "GrainLayer" };
        _provinceBorderLayer = new Node2D { Name = "ProvinceBorderLayer" };
        _countryShadowLayer = new Node2D { Name = "CountryShadowLayer" };
        _countryBorderLayer = new Node2D { Name = "CountryBorderLayer" };
        _selectionOutlineLayer = new Node2D { Name = "SelectionOutlineLayer" };
        _cityLayer = new Node2D { Name = "CityLayer" };
        _labelLayer = new Node2D { Name = "LabelLayer" };

        AddChild(_oceanLayer);
        AddChild(_nauticalOverlayLayer);
        AddChild(_coastShelfLayer);
        AddChild(_baseLandLayer);
        AddChild(_landLayer);
        AddChild(_innerCoastLayer);
        AddChild(_reliefLayer);
        AddChild(_riverLayer);
        AddChild(_grainLayer);
        AddChild(_provinceBorderLayer);
        AddChild(_countryShadowLayer);
        AddChild(_countryBorderLayer);
        AddChild(_selectionOutlineLayer);
        AddChild(_cityLayer);
        AddChild(_labelLayer);

        _selectionOutlineNode = new ProvinceOutlineNode();
        _selectionOutlineLayer.AddChild(_selectionOutlineNode);

        BuildOcean();
        BuildNauticalGuides();
        BuildCoastEffects();
        BuildBaseContinentsClean();
        BuildProvincesWorld();
        BuildMountains();
        BuildRivers();
        BuildParchmentOverlay();
        BuildVignette();

        _camera.SetWorldBounds(_worldW, _worldH, ArcticTopMargin);
        _camera.Position = new Vector2(_worldW * 0.585f, _worldH * 0.345f);
        _camera.Zoom = new Vector2(1.06f, 1.06f);
        _camera.ClampToBounds();

        ApplyZoomDependentVisuals(_camera.Zoom.X);
        _lastZoom = _camera.Zoom.X;
        UpdateStatusBar();
    }

    private void LoadWorldDimensions()
    {
        const string path = "res://assets/map/world_1792_provinces.json";
        if (!Godot.FileAccess.FileExists(path))
            return;

        string json = Godot.FileAccess.GetFileAsString(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("worldWidth", out var wEl))
            _worldW = wEl.GetSingle();
        if (root.TryGetProperty("worldHeight", out var hEl))
            _worldH = hEl.GetSingle();
    }

    private void BuildOcean()
    {
        var grainTex = GD.Load<Texture2D>("res://assets/map/parchment_grain.png");
        var oceanShader = GD.Load<Shader>("res://shaders/ocean_bg.gdshader");
        _oceanMat = new ShaderMaterial { Shader = oceanShader };
        _oceanMat.SetShaderParameter("grain_tex", grainTex);

        var rect = new ColorRect
        {
            Position = new Vector2(0f, -ArcticTopMargin),
            Size = new Vector2(_worldW, _worldH + ArcticTopMargin),
            Material = _oceanMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _oceanLayer.AddChild(rect);
    }

    private void BuildNauticalGuides()
    {
        var grid = new NauticalGridNode(_worldW, _worldH, ArcticTopMargin);
        _nauticalOverlayLayer.AddChild(grid);

        (float lon, float lat, float radius)[] roses =
        {
            (-36f,  32f, 128f),
            (-18f, -19f, 118f),
            ( 72f, -19f, 122f),
            (-140f, 12f, 134f),
        };

        foreach (var (lon, lat, radius) in roses)
        {
            _nauticalOverlayLayer.AddChild(new CompassRoseNode
            {
                Position = ProjectMiller(lon, lat, _worldW, _worldH),
                Radius = radius
            });
        }
    }

    private void BuildCoastEffects()
    {
        const string coastPath = "res://assets/map/coast_rings_1792.json";
        if (!Godot.FileAccess.FileExists(coastPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(coastPath);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Yumuşak, parşömene uyumlu kıyı batimetrisi
        var bandColors = new Dictionary<string, Color>
        {
            ["b5"] = new Color(0.36f, 0.46f, 0.48f, 0.050f),
            ["b4"] = new Color(0.41f, 0.51f, 0.52f, 0.070f),
            ["b3"] = new Color(0.48f, 0.56f, 0.56f, 0.095f),
            ["b2"] = new Color(0.56f, 0.62f, 0.60f, 0.120f),
            ["b1"] = new Color(0.66f, 0.69f, 0.63f, 0.160f),
        };
        // 19. yüzyıl bakır baskı kıyı dalga çizgileri (waterlines)
        var contourColors = new Dictionary<string, Color>
        {
            ["b5"] = new Color(0.85f, 0.82f, 0.73f, 0.075f),
            ["b4"] = new Color(0.85f, 0.82f, 0.73f, 0.100f),
            ["b3"] = new Color(0.87f, 0.84f, 0.75f, 0.135f),
            ["b2"] = new Color(0.88f, 0.85f, 0.76f, 0.175f),
            ["b1"] = new Color(0.18f, 0.14f, 0.10f, 0.220f),
        };

        foreach (var band in root.GetProperty("bands").EnumerateArray())
        {
            string id = band.GetProperty("id").GetString() ?? "b5";
            var trisEl = band.GetProperty("tris");
            int triCount = trisEl.GetArrayLength();
            if (triCount > 0)
            {
                var verts = new Vector2[triCount * 3];
                int vi = 0;
                foreach (var t in trisEl.EnumerateArray())
                {
                    verts[vi++] = new Vector2(t[0].GetSingle(), t[1].GetSingle());
                    verts[vi++] = new Vector2(t[2].GetSingle(), t[3].GetSingle());
                    verts[vi++] = new Vector2(t[4].GetSingle(), t[5].GetSingle());
                }

                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = verts;

                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

                _coastShelfLayer.AddChild(new MeshInstance2D
                {
                    Mesh = mesh,
                    Modulate = bandColors.GetValueOrDefault(id, new Color(0.41f, 0.51f, 0.52f, 0.075f))
                });
            }

            if (contourColors.TryGetValue(id, out Color cCol))
            {
                foreach (var ring in band.GetProperty("contours").EnumerateArray())
                {
                    int len = ring.GetArrayLength();
                    if (len < 3) continue;
                    var pts = new Vector2[len];
                    int k = 0;
                    foreach (var pt in ring.EnumerateArray())
                        pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                    var line = new Line2D
                    {
                        Points = pts,
                        Closed = true,
                        Width = 0.62f,
                        DefaultColor = cCol,
                        JointMode = Line2D.LineJointMode.Round,
                        Antialiased = true
                    };
                    _coastShelfLayer.AddChild(line);
                    _coastContourLines.Add(line);
                }
            }
        }

        // Kıyı içi sıcak sepya gölge + keskin gravür kıyı çizgisi
        var innerShadowCol = new Color(0.11f, 0.08f, 0.05f, 0.16f);
        var shorelineInkCol = new Color(0.14f, 0.10f, 0.07f, 0.72f);

        foreach (var ring in root.GetProperty("coastLines").EnumerateArray())
        {
            int len = ring.GetArrayLength();
            if (len < 3) continue;
            var pts = new Vector2[len];
            int k = 0;
            foreach (var pt in ring.EnumerateArray())
                pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            var shadow = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = 3.0f,
                DefaultColor = innerShadowCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            var ink = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = 0.96f,
                DefaultColor = shorelineInkCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _innerCoastLayer.AddChild(shadow);
            _innerCoastLayer.AddChild(ink);
            _innerCoastLines.Add((shadow, ink));
        }
    }

    private void BuildBaseContinentsClean()
    {
        const string basePath = "res://assets/map/base_land_vector.json";
        if (!Godot.FileAccess.FileExists(basePath))
            return;

        string json = Godot.FileAccess.GetFileAsString(basePath);
        using var doc = JsonDocument.Parse(json);

        foreach (var ring in doc.RootElement.GetProperty("rings").EnumerateArray())
        {
            var pts = new Vector2[ring.GetArrayLength()];
            int k = 0;
            foreach (var pt in ring.EnumerateArray())
                pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            if (pts.Length < 3) continue;

            _baseLandLayer.AddChild(new Polygon2D
            {
                Polygon = pts,
                Color = DesertBaseColor,
                Antialiased = true
            });
        }
    }

    private void BuildProvincesWorld()
    {
        const string path = "res://assets/map/world_1792_provinces.json";
        if (!Godot.FileAccess.FileExists(path))
        {
            _statusLabel.Text = "Hata: world_1792_provinces.json bulunamadı.";
            return;
        }

        string json = Godot.FileAccess.GetFileAsString(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        _worldW = root.GetProperty("worldWidth").GetSingle();
        _worldH = root.GetProperty("worldHeight").GetSingle();

        // Çift tonlu zarif gravür iç vilayet sınırları
        var provHighlightCol = new Color(0.970f, 0.928f, 0.835f, 0.24f);
        var provInkCol = new Color(0.115f, 0.082f, 0.052f, 0.48f);

        var countryShadowCol = new Color(0.11f, 0.080f, 0.050f, 0.24f);
        var countryBorderCol = new Color(0.11f, 0.080f, 0.050f, 0.90f);

        int groupId = 0;
        foreach (var p in root.GetProperty("provinces").EnumerateArray())
        {
            string country = p.GetProperty("country").GetString() ?? "";
            string name = p.GetProperty("name").GetString() ?? "";
            string capital = p.GetProperty("capital").GetString() ?? "";
            Color rawCol = new Color(p.GetProperty("color").GetString() ?? "#8f8470");
            Color richCol = ResolveRichCountryColor(country, rawCol);
            Color interiorCol = ResolveInteriorCountryColor(country, rawCol);

            _countryRichColorLookup.TryAdd(country, richCol);
            _countryColorLookup.TryAdd(country, interiorCol);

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
                    Color = interiorCol,
                    Antialiased = true
                };
                _landLayer.AddChild(poly);

                var bounds = new Rect2(minX, minY, maxX - minX, maxY - minY);
                int idx = _provinces.Count;
                _provinces.Add(new ProvinceEntry
                {
                    Poly = poly,
                    Bounds = bounds,
                    Country = country,
                    Name = name,
                    Capital = capital,
                    BaseColor = interiorCol,
                    GroupId = groupId
                });
                IndexProvinceInGrid(idx, bounds);
                list.Add(idx);
            }

            if (list.Count > 0)
            {
                _groupToIndices[groupId] = list;
                groupId++;
            }
        }

        // Çift tonlu organik iç vilayet sınırları
        if (root.TryGetProperty("internalBorders", out var internalBorders))
        {
            foreach (var ib in internalBorders.EnumerateArray())
            {
                var ptsEl = ib.GetProperty("pts");
                int len = ptsEl.GetArrayLength();
                if (len < 2) continue;

                var pts = new Vector2[len];
                int k = 0;
                foreach (var pt in ptsEl.EnumerateArray())
                    pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                var highlight = new Line2D
                {
                    Points = pts,
                    Closed = false,
                    Width = 1.55f,
                    DefaultColor = provHighlightCol,
                    JointMode = Line2D.LineJointMode.Round,
                    BeginCapMode = Line2D.LineCapMode.Round,
                    EndCapMode = Line2D.LineCapMode.Round,
                    Antialiased = true
                };
                var ink = new Line2D
                {
                    Points = pts,
                    Closed = false,
                    Width = 0.78f,
                    DefaultColor = provInkCol,
                    JointMode = Line2D.LineJointMode.Round,
                    BeginCapMode = Line2D.LineCapMode.Round,
                    EndCapMode = Line2D.LineCapMode.Round,
                    Antialiased = true
                };
                _provinceBorderLayer.AddChild(highlight);
                _provinceBorderLayer.AddChild(ink);
                _provinceBorderLines.Add((highlight, ink));
            }
        }

        // Devlet sınırlarını oku, sahibini üçgenleme ile %100 kesin tespit et
        var bordersByCountry = new Dictionary<string, List<CountryBorderRing>>(StringComparer.OrdinalIgnoreCase);

        foreach (var cb in root.GetProperty("countryBorders").EnumerateArray())
        {
            bool major = cb.GetProperty("major").GetBoolean();
            var ring = cb.GetProperty("ring");
            int len = ring.GetArrayLength();
            if (len < 3) continue;

            var pts = new Vector2[len];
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

            var bounds = new Rect2(minX, minY, maxX - minX, maxY - minY);
            string owner = ResolveRingOwnerCountry(pts, bounds);
            if (!string.IsNullOrEmpty(owner))
            {
                if (!bordersByCountry.TryGetValue(owner, out var list))
                {
                    list = new List<CountryBorderRing>();
                    bordersByCountry[owner] = list;
                }
                list.Add(new CountryBorderRing
                {
                    Pts = pts,
                    Bounds = bounds,
                    Major = major,
                    OwnerCountry = owner
                });
            }

            var shadow = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = major ? 4.4f : 2.6f,
                DefaultColor = countryShadowCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryShadowLayer.AddChild(shadow);

            var cLine = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = major ? 1.80f : 1.05f,
                DefaultColor = countryBorderCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryBorderLayer.AddChild(cLine);
            _countryBorderLines.Add((shadow, cLine, major));
        }

        // GPU-kırpmalı (ClipChildren) Victoria 3 suluboya iç kenar şeridi:
        // Her vilayet kendi ülkesinin sınır şeridini donanım stencil ile tam kendi poligonuna kırpar.
        // Sonuç: Okyanusa, göle veya komşu ülkeye 0 piksel taşma ve 0 köşe kırılması!
        BuildClippedWatercolorBands(bordersByCountry);

        // Yüksek keskinlikli MSDF gravür serif fontlar
        var atlasCountryFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 16,
            MsdfSize = 48,
            GenerateMipmaps = true
        };
        var atlasCityFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 600,
            FontItalic = true,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 16,
            MsdfSize = 48,
            GenerateMipmaps = true
        };
        var atlasCapFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 16,
            MsdfSize = 48,
            GenerateMipmaps = true
        };

        // Başkent ve şehir işaretçileri + etiketleri
        foreach (var cap in root.GetProperty("capitals").EnumerateArray())
        {
            string city = cap.GetProperty("city").GetString() ?? "";
            string country = cap.GetProperty("country").GetString() ?? "";
            float cx = cap.GetProperty("x").GetSingle();
            float cy = cap.GetProperty("y").GetSingle();
            bool isCountryCap = cap.GetProperty("isCountryCapital").GetBoolean();

            var anchor = new Vector2(cx, cy);
            var marker = new CartographicMarker
            {
                Position = anchor,
                IsCapital = isCountryCap
            };
            _cityLayer.AddChild(marker);
            if (isCountryCap) _capitalMarkers.Add(marker);
            else _cityMarkers.Add(marker);

            Color fallbackBg = _countryColorLookup.TryGetValue(country, out Color cBg) ? cBg : DesertBaseColor;
            Color bg = SampleBackgroundColorAt(anchor, fallbackBg);
            var (ink, halo, _) = GetContrastPair(bg, isCountryCap ? 0.98f : 0.94f);

            var cLbl = new Label
            {
                Text = isCountryCap ? city.ToUpper(TrCulture) : city,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            cLbl.AddThemeFontOverride("font", isCountryCap ? atlasCapFont : atlasCityFont);
            cLbl.AddThemeFontSizeOverride("font_size", isCountryCap ? 42 : 34);
            cLbl.AddThemeColorOverride("font_color", ink);
            cLbl.AddThemeColorOverride("font_outline_color", halo);
            cLbl.AddThemeConstantOverride("outline_size", isCountryCap ? 7 : 5);
            cLbl.ResetSize();
            cLbl.PivotOffset = cLbl.GetMinimumSize() * 0.5f;

            _labelLayer.AddChild(cLbl);
            _cityLabels.Add(new CityLabelEntry
            {
                Lbl = cLbl,
                Anchor = anchor,
                IsCapital = isCountryCap
            });
        }

        // Başkentler çakışma testinde daima küçük şehirlere öncelik kazansın
        _cityLabels.Sort((a, b) => b.IsCapital.CompareTo(a.IsCapital));

        // Kavisli büyük devlet ve bölge başlıkları
        var curvedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("labelSpines", out var spinesEl))
        {
            foreach (var sp in spinesEl.EnumerateArray())
            {
                string txt = sp.GetProperty("text").GetString() ?? "";
                float arcLen = sp.GetProperty("arcLen").GetSingle();
                int sizeHint = sp.GetProperty("sizeHint").GetInt32();
                int priority = sp.GetProperty("priority").GetInt32();

                var ptsEl = sp.GetProperty("pts");
                var pts = new Vector2[ptsEl.GetArrayLength()];
                int k = 0;
                foreach (var pt in ptsEl.EnumerateArray())
                    pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                if (pts.Length < 2 || string.IsNullOrWhiteSpace(txt)) continue;

                if (pts[0].X > pts[^1].X)
                    Array.Reverse(pts);

                Vector2 midPt = pts[pts.Length / 2];
                Color sampleBg = SampleBackgroundColorAt(midPt, DesertBaseColor);
                var (ink, halo, _) = GetContrastPair(sampleBg, priority == 1 ? 0.93f : 0.84f);

                var cNode = new CurvedAtlasLabel
                {
                    LabelText = txt,
                    Spine = pts,
                    ArcLength = arcLen,
                    Font = atlasCountryFont,
                    PreferredSize = sizeHint,
                    IsMajor = priority == 1,
                    InkColor = ink,
                    HaloColor = halo
                };
                cNode.BuildExclusionRects();
                _labelLayer.AddChild(cNode);
                _curvedLabels.Add((cNode, priority));
                curvedNames.Add(txt);
            }
        }

        // İkincil / küçük devlet etiketleri (çakışma sistemine entegre)
        var skipMinorDuplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Cezayir", "Trablusgarp", "Brezilya", "La Plata"
        };
        foreach (var l in root.GetProperty("labels").EnumerateArray())
        {
            bool major = l.GetProperty("major").GetBoolean();
            if (major) continue;

            if (l.TryGetProperty("hidden_low_zoom", out var hiddenEl) && hiddenEl.GetBoolean())
                continue;

            string rawText = l.GetProperty("text").GetString() ?? "";
            if (rawText.Length > 26 || skipMinorDuplicates.Contains(rawText) || curvedNames.Contains(rawText))
                continue;

            float lx = l.GetProperty("x").GetSingle();
            float ly = l.GetProperty("y").GetSingle();
            int size = l.GetProperty("size").GetInt32();

            var anchor = new Vector2(lx, ly);
            Color bg = SampleBackgroundColorAt(anchor, DesertBaseColor);
            var (ink, halo, _) = GetContrastPair(bg, 0.88f);

            var lbl = new Label
            {
                Text = rawText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontOverride("font", atlasCityFont);
            lbl.AddThemeFontSizeOverride("font_size", Mathf.Clamp((size - 1) * 4, 32, 44));
            lbl.AddThemeColorOverride("font_color", ink);
            lbl.AddThemeColorOverride("font_outline_color", halo);
            lbl.AddThemeConstantOverride("outline_size", 5);
            lbl.ResetSize();
            Vector2 mSz = lbl.GetMinimumSize();
            lbl.PivotOffset = mSz * 0.5f;
            lbl.Scale = new Vector2(0.25f, 0.25f);
            lbl.Position = anchor - mSz * 0.5f;
            _labelLayer.AddChild(lbl);
            _countryMinorLabels.Add(new MinorCountryLabelEntry
            {
                Lbl = lbl,
                Anchor = anchor
            });
        }
    }

    /// <summary>
    /// Bir ülke sınır halkasının iç bölgesini üçgenleme ile örnekleyerek kesin sahip ülkeyi bulur.
    /// </summary>
    private string ResolveRingOwnerCountry(Vector2[] pts, Rect2 bounds)
    {
        var votes = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        int[] tris = Geometry2D.TriangulatePolygon(pts);
        if (tris != null && tris.Length >= 3)
        {
            int triCount = tris.Length / 3;
            int step = Math.Max(1, triCount / 28);
            for (int t = 0; t < triCount; t += step)
            {
                Vector2 a = pts[tris[t * 3]];
                Vector2 b = pts[tris[t * 3 + 1]];
                Vector2 c = pts[tris[t * 3 + 2]];
                float area = Mathf.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) * 0.5f;
                if (area < 0.05f) continue;

                Vector2 centroid = (a + b + c) / 3.0f;
                if (TrySampleProvinceAt(centroid, out var hit))
                    votes[hit.Country] = votes.GetValueOrDefault(hit.Country) + area;
            }
        }

        if (votes.Count == 0)
        {
            // Yedek: sınır kutusu merkezi veya poligon ortalaması
            Vector2 center = bounds.GetCenter();
            if (TrySampleProvinceAt(center, out var hit))
                return hit.Country;
        }

        string best = "";
        float bestScore = 0f;
        foreach (var kv in votes)
        {
            if (kv.Value > bestScore)
            {
                bestScore = kv.Value;
                best = kv.Key;
            }
        }
        return best;
    }

    /// <summary>
    /// Her vilayetin içine kendi ülkesinin sınırlarını 3 katmanlı yumuşak suluboya şeridi olarak
    /// GPU stencil (ClipChildren) ile kırparak ekler.
    /// </summary>
    private void BuildClippedWatercolorBands(Dictionary<string, List<CountryBorderRing>> bordersByCountry)
    {
        foreach (var prov in _provinces)
        {
            if (string.IsNullOrEmpty(prov.Country)) continue;
            if (!bordersByCountry.TryGetValue(prov.Country, out var rings)) continue;

            Color richCol = _countryRichColorLookup.TryGetValue(prov.Country, out Color rc)
                ? rc
                : prov.BaseColor.Darkened(0.20f);
            Color pigment = richCol.Darkened(0.24f);

            Rect2 expanded = prov.Bounds.Grow(22f);
            bool anyAdded = false;

            foreach (var ring in rings)
            {
                if (!ring.Bounds.Intersects(expanded))
                    continue;

                var subPolylines = ExtractPolylinesNearBounds(ring.Pts, expanded, out bool allClosed);
                if (subPolylines.Count == 0)
                    continue;

                if (!anyAdded)
                {
                    prov.Poly.ClipChildren = CanvasItem.ClipChildrenMode.AndDraw;
                    anyAdded = true;
                }

                // 3 kademeli yumuşak suluboya geçişi (dış yarısı GPU tarafından tam sıfır taşmayla kırpılır)
                float wOuter = ring.Major ? 28.0f : 18.0f;
                float wMid   = ring.Major ? 15.0f : 10.0f;
                float wInner = ring.Major ? 6.5f  : 4.5f;

                Color cOuter = pigment with { A = ring.Major ? 0.14f : 0.11f };
                Color cMid   = pigment with { A = ring.Major ? 0.19f : 0.15f };
                Color cInner = pigment.Darkened(0.08f) with { A = ring.Major ? 0.24f : 0.19f };

                foreach (var sub in subPolylines)
                {
                    AddWatercolorStroke(prov.Poly, sub, allClosed, wOuter, cOuter);
                    AddWatercolorStroke(prov.Poly, sub, allClosed, wMid, cMid);
                    AddWatercolorStroke(prov.Poly, sub, allClosed, wInner, cInner);
                }
            }
        }
    }

    private static void AddWatercolorStroke(Polygon2D parent, Vector2[] pts, bool closed, float width, Color color)
    {
        parent.AddChild(new Line2D
        {
            Points = pts,
            Closed = closed,
            Width = width,
            DefaultColor = color,
            JointMode = Line2D.LineJointMode.Round,
            BeginCapMode = Line2D.LineCapMode.Round,
            EndCapMode = Line2D.LineCapMode.Round,
            Antialiased = true
        });
    }

    /// <summary>
    /// Kapalı bir ülke sınır halkasından yalnızca hedef vilayet kutusuna yakın segmentleri çıkarır.
    /// </summary>
    private static List<Vector2[]> ExtractPolylinesNearBounds(Vector2[] ring, Rect2 expanded, out bool allClosed)
    {
        var result = new List<Vector2[]>();
        allClosed = false;
        int n = ring.Length;
        if (n < 3) return result;

        var segKeep = new bool[n];
        int keptCount = 0;

        for (int i = 0; i < n; i++)
        {
            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % n];
            float minX = MathF.Min(a.X, b.X);
            float minY = MathF.Min(a.Y, b.Y);
            float maxX = MathF.Max(a.X, b.X);
            float maxY = MathF.Max(a.Y, b.Y);
            if (expanded.Intersects(new Rect2(minX, minY, maxX - minX + 0.01f, maxY - minY + 0.01f)))
            {
                segKeep[i] = true;
                keptCount++;
            }
        }

        if (keptCount == 0)
            return result;

        if (keptCount == n)
        {
            allClosed = true;
            result.Add(ring);
            return result;
        }

        // Köşe birleşimlerinin vilayet sınırında kesilmemesi için 1 segment genişlet
        var dilated = new bool[n];
        int dilatedCount = 0;
        for (int i = 0; i < n; i++)
        {
            if (segKeep[i] || segKeep[(i - 1 + n) % n] || segKeep[(i + 1) % n])
            {
                dilated[i] = true;
                dilatedCount++;
            }
        }

        if (dilatedCount == n)
        {
            allClosed = true;
            result.Add(ring);
            return result;
        }

        // İlk false segmentten başla ki 0 noktasından saran run bölünmesin
        int start = 0;
        for (int i = 0; i < n; i++)
        {
            if (!dilated[i])
            {
                start = i;
                break;
            }
        }

        var current = new List<Vector2>();
        for (int step = 0; step < n; step++)
        {
            int idx = (start + step) % n;
            if (dilated[idx])
            {
                if (current.Count == 0)
                    current.Add(ring[idx]);
                current.Add(ring[(idx + 1) % n]);
            }
            else if (current.Count >= 2)
            {
                result.Add(current.ToArray());
                current.Clear();
            }
        }
        if (current.Count >= 2)
            result.Add(current.ToArray());

        return result;
    }

    private void BuildMountains()
    {
        const string mPath = "res://assets/map/mountains_1792.json";
        if (!Godot.FileAccess.FileExists(mPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(mPath);
        using var doc = JsonDocument.Parse(json);

        var node = new SoftMountainReliefNode();
        _mountainNode = node;
        foreach (var rng in doc.RootElement.GetProperty("ranges").EnumerateArray())
        {
            float scale = rng.GetProperty("scale").GetSingle();
            foreach (var sp in rng.GetProperty("spines").EnumerateArray())
            {
                int len = sp.GetArrayLength();
                if (len < 2) continue;
                var pts = new Vector2[len];
                int k = 0;
                foreach (var pt in sp.EnumerateArray())
                    pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());
                node.Spines.Add((pts, scale));
            }
        }
        node.RebuildMounds();
        _reliefLayer.AddChild(node);
    }

    private void BuildRivers()
    {
        const string rPath = "res://assets/map/rivers_1792.json";
        if (!Godot.FileAccess.FileExists(rPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(rPath);
        using var doc = JsonDocument.Parse(json);

        var riverHaloCol = new Color(0.92f, 0.88f, 0.78f, 0.25f);
        var riverInkMajor = new Color(0.18f, 0.34f, 0.44f, 0.85f);
        var riverInkMinor = new Color(0.22f, 0.38f, 0.47f, 0.68f);

        foreach (var rv in doc.RootElement.GetProperty("rivers").EnumerateArray())
        {
            int tier = rv.GetProperty("tier").GetInt32();
            var ptsEl = rv.GetProperty("pts");
            int len = ptsEl.GetArrayLength();
            if (len < 2) continue;

            var pts = new Vector2[len];
            int k = 0;
            foreach (var pt in ptsEl.EnumerateArray())
                pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            var halo = new Line2D
            {
                Points = pts,
                Width = tier == 1 ? 2.2f : 1.4f,
                DefaultColor = riverHaloCol,
                JointMode = Line2D.LineJointMode.Round,
                BeginCapMode = Line2D.LineCapMode.Round,
                EndCapMode = Line2D.LineCapMode.Round,
                Antialiased = true
            };
            var line = new Line2D
            {
                Points = pts,
                Width = tier == 1 ? 1.2f : 0.76f,
                DefaultColor = tier == 1 ? riverInkMajor : riverInkMinor,
                JointMode = Line2D.LineJointMode.Round,
                BeginCapMode = Line2D.LineCapMode.Round,
                EndCapMode = Line2D.LineCapMode.Round,
                Antialiased = true
            };
            _riverLayer.AddChild(halo);
            _riverLayer.AddChild(line);
            _riverLines.Add((halo, line, tier));
        }
    }

    private void BuildParchmentOverlay()
    {
        var grainTex = GD.Load<Texture2D>("res://assets/map/parchment_grain.png");
        var ovShader = GD.Load<Shader>("res://shaders/parchment_overlay.gdshader");
        var ovMat = new ShaderMaterial { Shader = ovShader };
        ovMat.SetShaderParameter("grain_tex", grainTex);
        ovMat.SetShaderParameter("strength", 0.16f);
        ovMat.SetShaderParameter("relief_strength", 0.14f);

        _grainLayer.AddChild(new ColorRect
        {
            Position = new Vector2(0f, -ArcticTopMargin),
            Size = new Vector2(_worldW, _worldH + ArcticTopMargin),
            Material = ovMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
    }

    private void BuildVignette()
    {
        _vignetteLayer = new CanvasLayer { Layer = 2 };
        var vigShader = GD.Load<Shader>("res://shaders/paper_vignette.gdshader");
        var vigMat = new ShaderMaterial { Shader = vigShader };
        vigMat.SetShaderParameter("intensity", 0.25f);
        vigMat.SetShaderParameter("softness", 0.61f);

        _vignetteLayer.AddChild(new ColorRect
        {
            AnchorRight = 1f,
            AnchorBottom = 1f,
            Material = vigMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        AddChild(_vignetteLayer);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _oceanMat?.SetShaderParameter("time_sec", (float)_elapsed);

        float z = Mathf.Max(_camera.Zoom.X, 0.20f);
        bool zoomChanged = !Mathf.IsEqualApprox(z, _lastZoom, 0.001f);
        if (zoomChanged)
        {
            _lastZoom = z;
            ApplyZoomDependentVisuals(z);
        }

        var vpRect = GetViewport().GetVisibleRect();
        Vector2 screenMouse = GetViewport().GetMousePosition();
        if (!vpRect.HasPoint(screenMouse))
        {
            if (_hoveredGroup >= 0)
            {
                if (_hoveredGroup != _selectedGroup) SetGroupTint(_hoveredGroup, 0);
                _hoveredGroup = -1;
                RefreshSelectionOutlines();
                UpdateStatusBar();
            }
            return;
        }

        Vector2 mp = GetGlobalMousePosition();
        bool mouseMoved = float.IsNaN(_lastMouseWorld.X) || mp.DistanceSquaredTo(_lastMouseWorld) > 0.04f;
        if (mouseMoved)
        {
            _lastMouseWorld = mp;
            UpdateHover(mp);
        }
        else if (zoomChanged)
        {
            UpdateStatusBar();
        }
    }

    private void ApplyZoomDependentVisuals(float z)
    {
        float cwMajor = Mathf.Clamp(1.80f / z, 0.38f, 2.70f);
        float cwMinor = Mathf.Clamp(1.05f / z, 0.25f, 1.70f);
        foreach (var (shadow, line, major) in _countryBorderLines)
        {
            float w = major ? cwMajor : cwMinor;
            line.Width = w;
            shadow.Width = w * 2.50f;
        }

        float pwInk = Mathf.Clamp(0.86f / z, 0.22f, 1.30f);
        float pwHi = pwInk * 1.90f;
        foreach (var (highlight, ink) in _provinceBorderLines)
        {
            ink.Width = pwInk;
            highlight.Width = pwHi;
        }

        float contourW = Mathf.Clamp(0.62f / z, 0.16f, 0.96f);
        foreach (var line in _coastContourLines)
            line.Width = contourW;

        float shoreInkW = Mathf.Clamp(0.96f / z, 0.26f, 1.48f);
        float shoreShadW = shoreInkW * 3.1f;
        foreach (var (shadow, ink) in _innerCoastLines)
        {
            ink.Width = shoreInkW;
            shadow.Width = shoreShadW;
        }

        float rMajorW = Mathf.Clamp(1.22f / z, 0.32f, 1.90f);
        float rMinorW = Mathf.Clamp(0.76f / z, 0.20f, 1.22f);
        bool showMinorRivers = z >= 0.70f;
        foreach (var (halo, line, tier) in _riverLines)
        {
            bool vis = tier == 1 || showMinorRivers;
            halo.Visible = vis;
            line.Visible = vis;
            if (!vis) continue;
            float w = tier == 1 ? rMajorW : rMinorW;
            line.Width = w;
            halo.Width = w * 1.85f;
        }

        _selectionOutlineNode.SetZoom(z);

        // Kavisli başlıklar 1.22x'ten itibaren zarifçe filigranlaşır
        float majorAlpha = z >= 1.22f ? Mathf.Clamp(1.0f - (z - 1.22f) * 0.72f, 0.16f, 1.0f) : 1.0f;
        float subAlpha = z < 0.75f
            ? Mathf.Clamp((z - 0.52f) / 0.23f, 0f, 1f)
            : (z >= 1.65f ? Mathf.Clamp(1.0f - (z - 1.65f) * 0.62f, 0.18f, 1.0f) : 1.0f);
        float p3Alpha = z < 0.95f
            ? Mathf.Clamp((z - 0.78f) / 0.17f, 0f, 1f)
            : (z >= 1.95f ? Mathf.Clamp(1.0f - (z - 1.95f) * 0.55f, 0.20f, 1.0f) : 1.0f);

        var occupiedRects = new List<Rect2>(320);
        foreach (var (node, priority) in _curvedLabels)
        {
            float a = priority switch
            {
                1 => majorAlpha,
                2 => subAlpha,
                _ => p3Alpha
            };
            node.Visible = a > 0.02f;
            node.Modulate = new Color(1f, 1f, 1f, a);

            if (a > 0.42f)
            {
                foreach (var r in node.ExclusionRects)
                    occupiedRects.Add(r);
            }
        }

        float mScale = Mathf.Clamp(1.0f / Mathf.Sqrt(z), 0.48f, 1.25f);
        bool showCapitals = z >= 0.72f;
        foreach (var m in _capitalMarkers)
        {
            m.Visible = showCapitals;
            m.Scale = new Vector2(mScale, mScale);
        }

        bool showCities = z >= 1.25f;
        foreach (var m in _cityMarkers)
        {
            m.Visible = showCities;
            m.Scale = new Vector2(mScale, mScale);
        }

        // 1. Öncelik: Ülke başkentleri (4 yönlü akıllı yerleştirme: üst -> alt -> sağ -> sol)
        float lblScale = Mathf.Clamp(1.0f / Mathf.Pow(z, 0.48f), 0.28f, 0.96f) * 0.25f;
        float padWorld = 3.5f / z;

        foreach (var entry in _cityLabels)
        {
            if (!entry.IsCapital) continue;
            PlaceCityLabelSmart(entry, z >= 0.90f, z, mScale, lblScale, padWorld, occupiedRects);
        }

        // 2. Öncelik: Küçük/ikincil devlet adları (çakışma sistemine dahil, derinde yumuşar)
        bool showMinorCountries = z >= 1.24f;
        float minorAlpha = z >= 2.20f ? Mathf.Clamp(1.0f - (z - 2.20f) * 0.45f, 0.35f, 1.0f) : 1.0f;
        foreach (var mc in _countryMinorLabels)
        {
            if (!showMinorCountries)
            {
                mc.Lbl.Visible = false;
                continue;
            }
            Vector2 minSz = mc.Lbl.GetMinimumSize();
            Vector2 visualSz = minSz * 0.25f;
            var rect = new Rect2(mc.Anchor - visualSz * 0.5f, visualSz).Grow(padWorld);

            bool collides = IntersectsAny(occupiedRects, rect);
            mc.Lbl.Visible = !collides;
            if (!collides)
            {
                mc.Lbl.Modulate = new Color(1f, 1f, 1f, minorAlpha);
                occupiedRects.Add(rect);
            }
        }

        // 3. Öncelik: Diğer vilayet şehirleri
        foreach (var entry in _cityLabels)
        {
            if (entry.IsCapital) continue;
            PlaceCityLabelSmart(entry, z >= 1.38f, z, mScale, lblScale, padWorld, occupiedRects);
        }

        // Resimsel dağ kabartmaları genel görünümde zengin, derin yaklaşımda ferah
        if (_mountainNode != null)
        {
            float mAlpha = z <= 1.65f
                ? 0.90f
                : Mathf.Clamp(0.90f - (z - 1.65f) * 0.38f, 0.30f, 0.90f);
            _mountainNode.Modulate = new Color(1f, 1f, 1f, mAlpha);
            _mountainNode.Visible = mAlpha > 0.01f;
        }
    }

    private static void PlaceCityLabelSmart(
        CityLabelEntry entry,
        bool allowed,
        float z,
        float mScale,
        float lblScale,
        float padWorld,
        List<Rect2> occupiedRects)
    {
        if (!allowed)
        {
            entry.Lbl.Visible = false;
            return;
        }

        Vector2 minSz = entry.Lbl.GetMinimumSize();
        Vector2 visualSize = minSz * lblScale;
        float markerR = (entry.IsCapital ? 5.0f : 2.3f) * mScale;
        float gap = (entry.IsCapital ? 7.0f : 5.2f) / z;
        float halfW = visualSize.X * 0.5f;
        float halfH = visualSize.Y * 0.5f;

        // 4 aday konum: Üst, Alt, Sağ, Sol
        Vector2 cTop = new(entry.Anchor.X, entry.Anchor.Y - markerR - gap - halfH);
        Vector2 cBot = new(entry.Anchor.X, entry.Anchor.Y + markerR + gap + halfH);
        Vector2 cRight = new(entry.Anchor.X + markerR + gap + halfW, entry.Anchor.Y);
        Vector2 cLeft = new(entry.Anchor.X - markerR - gap - halfW, entry.Anchor.Y);

        Span<Vector2> candidates = stackalloc Vector2[4] { cTop, cBot, cRight, cLeft };
        int candidateCount = entry.IsCapital ? 4 : 2;

        for (int i = 0; i < candidateCount; i++)
        {
            Vector2 center = candidates[i];
            Rect2 rect = new Rect2(center - visualSize * 0.5f, visualSize).Grow(padWorld);
            if (!IntersectsAny(occupiedRects, rect))
            {
                occupiedRects.Add(rect);
                entry.Lbl.Visible = true;
                entry.Lbl.Scale = new Vector2(lblScale, lblScale);
                entry.Lbl.PivotOffset = minSz * 0.5f;
                entry.Lbl.Position = center - minSz * 0.5f;
                return;
            }
        }

        entry.Lbl.Visible = false;
    }

    private static bool IntersectsAny(List<Rect2> rects, Rect2 candidate)
    {
        for (int i = 0; i < rects.Count; i++)
        {
            if (rects[i].Intersects(candidate))
                return true;
        }
        return false;
    }

    private void SetGroupTint(int groupId, int mode)
    {
        if (groupId < 0 || !_groupToIndices.TryGetValue(groupId, out var indices))
            return;

        foreach (int idx in indices)
        {
            var e = _provinces[idx];
            if (mode == 0) e.Poly.Color = e.BaseColor;
            else if (mode == 1) e.Poly.Color = e.BaseColor.Lightened(0.08f);
            else e.Poly.Color = e.BaseColor.Lerp(HoverTintGold, 0.28f);
        }
    }

    private void RefreshSelectionOutlines()
    {
        _selectionOutlineNode.ClearRings();

        if (_hoveredGroup >= 0 && _hoveredGroup != _selectedGroup && _groupToIndices.TryGetValue(_hoveredGroup, out var hIndices))
        {
            foreach (int idx in hIndices)
                _selectionOutlineNode.AddHoverRing(_provinces[idx].Poly.Polygon);
        }

        if (_selectedGroup >= 0 && _groupToIndices.TryGetValue(_selectedGroup, out var sIndices))
        {
            foreach (int idx in sIndices)
                _selectionOutlineNode.AddSelectedRing(_provinces[idx].Poly.Polygon);
        }

        _selectionOutlineNode.QueueRedraw();
    }

    private void UpdateHover(Vector2 mp)
    {
        int foundGroup = -1;
        string foundCountry = "";
        string foundName = "";
        string foundCap = "";

        if (TrySampleProvinceAt(mp, out var hit))
        {
            foundGroup = hit.GroupId;
            foundCountry = hit.Country;
            foundName = hit.Name;
            foundCap = hit.Capital;
        }

        if (foundGroup != _hoveredGroup)
        {
            if (_hoveredGroup >= 0 && _hoveredGroup != _selectedGroup)
                SetGroupTint(_hoveredGroup, 0);

            _hoveredGroup = foundGroup;
            _hoveredCountry = foundCountry;
            _hoveredName = foundName;
            _hoveredCap = foundCap;

            if (_hoveredGroup >= 0 && _hoveredGroup != _selectedGroup)
                SetGroupTint(_hoveredGroup, 1);

            RefreshSelectionOutlines();
            UpdateStatusBar();
        }
    }

    private void UpdateStatusBar()
    {
        if (_hoveredGroup >= 0)
        {
            if (!string.IsNullOrEmpty(_hoveredCap))
                _statusLabel.Text = $"{_hoveredCountry}  •  {_hoveredName} ({_hoveredCap})  |  Yakınlaştırma: {_camera.Zoom.X:F2}x  |  1792 Gravür Atlas";
            else
                _statusLabel.Text = $"{_hoveredCountry}  |  Yakınlaştırma: {_camera.Zoom.X:F2}x  |  1792 Gravür Atlas";
        }
        else
        {
            _statusLabel.Text = $"Açık Deniz / Sahipsiz Bölge  |  Yakınlaştırma: {_camera.Zoom.X:F2}x  |  Kaydır: WASD / Sağ Tık";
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

            RefreshSelectionOutlines();
        }
    }
}

/// <summary>
/// Üzerine gelinen ve seçilen vilayetler için Victoria 3 tarzı altın/mürekkep gravür seçim çerçevesi.
/// </summary>
public partial class ProvinceOutlineNode : Node2D
{
    private readonly List<Vector2[]> _hoverRings = new();
    private readonly List<Vector2[]> _selectedRings = new();
    private float _zoom = 1.0f;

    public void SetZoom(float zoom)
    {
        _zoom = Mathf.Max(zoom, 0.25f);
        if (_hoverRings.Count > 0 || _selectedRings.Count > 0)
            QueueRedraw();
    }

    public void ClearRings()
    {
        _hoverRings.Clear();
        _selectedRings.Clear();
    }

    public void AddHoverRing(Vector2[] pts) => _hoverRings.Add(pts);
    public void AddSelectedRing(Vector2[] pts) => _selectedRings.Add(pts);

    public override void _Draw()
    {
        float wHover = Mathf.Clamp(1.35f / _zoom, 0.35f, 2.2f);
        float wSelOuter = Mathf.Clamp(3.10f / _zoom, 0.80f, 4.6f);
        float wSelInner = Mathf.Clamp(1.55f / _zoom, 0.45f, 2.4f);

        var hoverCol = new Color(0.96f, 0.90f, 0.72f, 0.60f);
        var selGlow = new Color(0.16f, 0.11f, 0.06f, 0.50f);
        var selGold = new Color(0.91f, 0.74f, 0.36f, 0.95f);

        foreach (var pts in _hoverRings)
        {
            if (pts.Length < 3) continue;
            DrawClosedPolyline(pts, hoverCol, wHover);
        }

        foreach (var pts in _selectedRings)
        {
            if (pts.Length < 3) continue;
            DrawClosedPolyline(pts, selGlow, wSelOuter);
            DrawClosedPolyline(pts, selGold, wSelInner);
        }
    }

    private void DrawClosedPolyline(Vector2[] pts, Color col, float width)
    {
        DrawPolyline(pts, col, width, true);
        DrawLine(pts[^1], pts[0], col, width, true);
    }
}

/// <summary>
/// Kesikli enlem/boylam deniz atlası çizgileri (ekvator ve dönenceler vurgulu).
/// </summary>
public partial class NauticalGridNode : Node2D
{
    private readonly float _worldW;
    private readonly float _worldH;
    private readonly float _topMargin;

    public NauticalGridNode(float worldW, float worldH, float topMargin)
    {
        _worldW = worldW;
        _worldH = worldH;
        _topMargin = topMargin;
    }

    public override void _Draw()
    {
        var minorCol = new Color(0.89f, 0.83f, 0.70f, 0.09f);
        var majorCol = new Color(0.91f, 0.84f, 0.68f, 0.16f);

        for (int lon = -165; lon <= 165; lon += 15)
        {
            float x = (lon + 180f) / 360f * _worldW;
            bool prime = lon == 0;
            DrawDashedLine(new Vector2(x, -_topMargin), new Vector2(x, _worldH),
                prime ? majorCol : minorCol, prime ? 1.15f : 0.85f, 18f, true, true);
        }

        (float lat, bool major)[] lats =
        {
            (66.5f, false), (60f, false), (45f, false), (30f, false),
            (23.5f, true),  (15f, false), (0f, true),   (-15f, false),
            (-23.5f, true), (-30f, false), (-45f, false)
        };
        float myTop = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(78f)));
        float myBot = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(-56f)));
        foreach (var (lat, major) in lats)
        {
            float my = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(lat)));
            float y = (myTop - my) / (myTop - myBot) * _worldH;
            bool isEquator = Mathf.IsZeroApprox(lat);
            DrawDashedLine(new Vector2(0f, y), new Vector2(_worldW, y),
                major ? majorCol : minorCol,
                isEquator ? 1.35f : (major ? 1.0f : 0.80f),
                isEquator ? 26f : 16f, true, true);
        }
    }
}

/// <summary>
/// 19. yüzyıl deniz atlası %100 vektör pusula gülü + ince kerteriz (rhumb) ışınları.
/// </summary>
public partial class CompassRoseNode : Node2D
{
    public float Radius = 120f;

    public override void _Draw()
    {
        var ink = new Color(0.89f, 0.82f, 0.68f, 0.24f);
        var inkStrong = new Color(0.92f, 0.85f, 0.70f, 0.36f);
        var shade = new Color(0.11f, 0.16f, 0.21f, 0.32f);
        var rhumb = new Color(0.87f, 0.80f, 0.66f, 0.06f);

        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(dir * (Radius * 0.25f), dir * (Radius * 4.6f), rhumb, 0.75f, true);
        }

        DrawArc(Vector2.Zero, Radius, 0f, Mathf.Tau, 64, ink, 1.05f, true);
        DrawArc(Vector2.Zero, Radius * 0.91f, 0f, Mathf.Tau, 64, ink, 0.75f, true);
        DrawArc(Vector2.Zero, Radius * 0.44f, 0f, Mathf.Tau, 48, ink, 0.80f, true);

        for (int i = 0; i < 32; i++)
        {
            float a = i * Mathf.Tau / 32f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float inner = (i % 4 == 0) ? Radius * 0.84f : Radius * 0.91f;
            DrawLine(dir * inner, dir * Radius, ink, (i % 4 == 0) ? 1.0f : 0.65f, true);
        }

        for (int i = 0; i < 8; i++)
        {
            bool cardinal = (i % 2 == 0);
            float a = -Mathf.Pi / 2f + i * Mathf.Tau / 8f;
            float tipR = cardinal ? Radius * 0.86f : Radius * 0.60f;
            float sideR = cardinal ? Radius * 0.145f : Radius * 0.105f;

            var tip = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * tipR;
            var left = new Vector2(Mathf.Cos(a - 0.5f), Mathf.Sin(a - 0.5f)) * sideR;
            var right = new Vector2(Mathf.Cos(a + 0.5f), Mathf.Sin(a + 0.5f)) * sideR;

            DrawColoredPolygon(new[] { Vector2.Zero, tip, left }, inkStrong);
            DrawColoredPolygon(new[] { Vector2.Zero, right, tip }, shade);
            DrawPolyline(new[] { left, tip, right }, inkStrong, 0.75f, true);
        }

        DrawCircle(Vector2.Zero, Radius * 0.065f, inkStrong);
        DrawArc(Vector2.Zero, Radius * 0.065f, 0f, Mathf.Tau, 16, shade, 0.8f, true);
    }
}

/// <summary>
/// 19. yüzyıl resimsel (painterly) katmanlı kabartma + zarif gölgeli tepe siluetleri (tırtıl çizgisi yok).
/// Kuzeyden güneye Y-sıralı çizimle doğal 2.5D atlas perspektifi sağlar.
/// </summary>
public partial class SoftMountainReliefNode : Node2D
{
    public readonly List<(Vector2[] Pts, float Scale)> Spines = new();

    private struct MountainMound
    {
        public Vector2 BaseCenter;
        public float HalfWidth;
        public float Height;
        public float PeakSkew;
        public float Scale;
    }

    private readonly List<MountainMound> _mounds = new();

    public void RebuildMounds()
    {
        _mounds.Clear();
        int spineIdx = 0;

        foreach (var (pts, scale) in Spines)
        {
            spineIdx++;
            if (pts.Length < 2) continue;

            float[] cum = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++)
                cum[i] = cum[i - 1] + pts[i - 1].DistanceTo(pts[i]);

            float totalLen = cum[^1];
            if (totalLen < 6f) continue;

            // Ana sıradağ tepeleri + yan etek tepeleri (doğal genişlikte organik dağ kümesi)
            float spacing = Mathf.Max(8.5f, 11.0f * scale);
            int count = Mathf.Max(2, (int)(totalLen / spacing));

            for (int s = 0; s <= count; s++)
            {
                float u = count == 0 ? 0.5f : (float)s / count;
                float dist = Mathf.Clamp(u * totalLen, 0f, totalLen);
                SampleSpinePoint(pts, cum, dist, out Vector2 pos, out Vector2 tan);
                Vector2 norm = new Vector2(-tan.Y, tan.X);

                float taper = 0.42f + 0.58f * Mathf.Sin(u * Mathf.Pi);
                float h1 = Hash01(spineIdx * 997 + s * 41);
                float h2 = Hash01(spineIdx * 541 + s * 23);
                float h3 = Hash01(spineIdx * 313 + s * 67);

                // Merkez doruk
                float latJitter = (h1 - 0.5f) * 6.5f * scale;
                float hw = (7.2f + h2 * 4.2f) * scale * taper;
                float hh = (4.8f + h3 * 3.4f) * scale * taper;
                _mounds.Add(new MountainMound
                {
                    BaseCenter = pos + norm * latJitter + new Vector2(0f, hh * 0.30f),
                    HalfWidth = hw,
                    Height = hh,
                    PeakSkew = (h2 - 0.5f) * 0.24f,
                    Scale = scale
                });

                // Geniş sıradağlarda yumuşak yan etek tepeleri
                if (s > 0 && s < count && h1 > 0.36f)
                {
                    float sideSign = (s % 2 == 0) ? 1f : -1f;
                    float sideOff = sideSign * (5.0f + h3 * 4.5f) * scale * taper;
                    float subHw = hw * 0.72f;
                    float subHh = hh * 0.64f;
                    _mounds.Add(new MountainMound
                    {
                        BaseCenter = pos + norm * sideOff + new Vector2(0f, subHh * 0.30f),
                        HalfWidth = subHw,
                        Height = subHh,
                        PeakSkew = (h1 - 0.5f) * 0.26f,
                        Scale = scale * 0.82f
                    });
                }
            }
        }

        // Kuzeyden güneye sırala ki güneydeki tepeler kuzeydekilerin eteğini doğal örtsün
        _mounds.Sort((a, b) => a.BaseCenter.Y.CompareTo(b.BaseCenter.Y));
    }

    public override void _Draw()
    {
        // 1. Çok yumuşak, geniş katmanlı topografik gölge & ışık yıkaması (NW güneş -> SE gölge)
        var litWide = new Color(0.975f, 0.945f, 0.875f, 0.048f);
        var litCore = new Color(0.975f, 0.945f, 0.875f, 0.055f);
        var shWide  = new Color(0.16f, 0.11f, 0.065f, 0.042f);
        var shMid   = new Color(0.15f, 0.10f, 0.060f, 0.055f);
        var shCore  = new Color(0.14f, 0.095f, 0.055f, 0.058f);

        foreach (var (pts, scale) in Spines)
        {
            if (pts.Length < 2) continue;

            float off = 3.8f * scale;
            var litPts = new Vector2[pts.Length];
            var shPts1 = new Vector2[pts.Length];
            var shPts2 = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                litPts[i] = pts[i] + new Vector2(-off, -off * 0.85f);
                shPts1[i] = pts[i] + new Vector2(off * 1.15f, off * 1.05f);
                shPts2[i] = pts[i] + new Vector2(off * 0.50f, off * 0.45f);
            }

            DrawPolyline(litPts, litWide, 18.0f * scale, true);
            DrawPolyline(litPts, litCore, 9.0f * scale, true);
            DrawPolyline(shPts1, shWide, 22.0f * scale, true);
            DrawPolyline(shPts1, shMid, 12.5f * scale, true);
            DrawPolyline(shPts2, shCore, 6.2f * scale, true);
        }

        // 2. Zarif, el çizimi 19. yüzyıl gravür tepe siluetleri (NW aydınlık / SE yumuşak gölgeli yamaç)
        var litSlopeCol  = new Color(0.975f, 0.942f, 0.865f, 0.18f);
        var shadSlopeCol = new Color(0.17f, 0.115f, 0.068f, 0.21f);
        var ridgeInkLit  = new Color(0.20f, 0.140f, 0.085f, 0.20f);
        var ridgeInkShad = new Color(0.15f, 0.100f, 0.058f, 0.30f);
        var slopeShadeStroke = new Color(0.16f, 0.105f, 0.060f, 0.19f);

        foreach (var m in _mounds)
        {
            Vector2 c = m.BaseCenter;
            float hw = m.HalfWidth;
            float hh = m.Height;

            Vector2 leftBase  = c + new Vector2(-hw, 0f);
            Vector2 rightBase = c + new Vector2(hw, 0f);
            Vector2 peak      = c + new Vector2(hw * m.PeakSkew, -hh);

            // Yumuşak kavisli sol (NW) ve sağ (SE) yamaç kontrol noktaları
            Vector2 leftMid1  = leftBase.Lerp(peak, 0.42f) + new Vector2(0f, hh * 0.10f);
            Vector2 leftMid2  = leftBase.Lerp(peak, 0.76f) + new Vector2(-hw * 0.04f, -hh * 0.03f);
            Vector2 rightMid1 = peak.Lerp(rightBase, 0.26f) + new Vector2(hw * 0.05f, -hh * 0.03f);
            Vector2 rightMid2 = peak.Lerp(rightBase, 0.62f) + new Vector2(0f, hh * 0.09f);

            // Orta sırt gölge ayırıcı hattı (doruktan tabana hafif kavisli)
            Vector2 ridgeBase = c + new Vector2(hw * (m.PeakSkew - 0.14f), hh * 0.05f);
            Vector2 ridgeMid  = peak.Lerp(ridgeBase, 0.52f) + new Vector2(-hw * 0.06f, 0f);

            // Sol aydınlık yamaç dolgusu
            DrawColoredPolygon(new[] { leftBase, leftMid1, leftMid2, peak, ridgeMid, ridgeBase }, litSlopeCol);
            // Sağ gölgeli yamaç dolgusu
            DrawColoredPolygon(new[] { ridgeBase, ridgeMid, peak, rightMid1, rightMid2, rightBase }, shadSlopeCol);

            // Sağ gölgeli yamaç içinde 2 ince gravür tarama eğrisi (yamaç boyunca akar, dışarı taşmaz)
            float sw = Mathf.Clamp(0.52f * m.Scale, 0.38f, 0.82f);
            DrawLine(peak.Lerp(rightMid1, 0.45f), ridgeBase.Lerp(rightBase, 0.38f), slopeShadeStroke, sw, true);
            DrawLine(rightMid1.Lerp(rightMid2, 0.35f), ridgeBase.Lerp(rightBase, 0.72f), slopeShadeStroke, sw * 0.9f, true);

            // İnce tepe silueti (sağ taraf hafifçe daha belirgin)
            DrawPolyline(new[] { leftBase, leftMid1, leftMid2, peak }, ridgeInkLit, sw * 0.95f, true);
            DrawPolyline(new[] { peak, rightMid1, rightMid2, rightBase }, ridgeInkShad, sw * 1.10f, true);
        }
    }

    private static float Hash01(int n)
    {
        uint x = (uint)n;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return (x & 0xFFFF) / 65535f;
    }

    private static void SampleSpinePoint(Vector2[] pts, float[] cum, float dist, out Vector2 pos, out Vector2 tan)
    {
        int seg = 0;
        for (int i = 0; i < cum.Length - 1; i++)
        {
            if (dist <= cum[i + 1] || i == cum.Length - 2)
            {
                seg = i;
                break;
            }
        }

        float l0 = cum[seg];
        float l1 = cum[seg + 1];
        float t = l1 > l0 ? (dist - l0) / (l1 - l0) : 0f;
        pos = pts[seg].Lerp(pts[seg + 1], t);

        Vector2 pBack = pts[Mathf.Max(0, seg - 1)];
        Vector2 pFwd = pts[Mathf.Min(pts.Length - 1, seg + 2)];
        Vector2 diff = pFwd - pBack;
        tan = diff.LengthSquared() > 1e-4f ? diff.Normalized() : Vector2.Right;
    }
}

/// <summary>
/// Gerçek Font kerning/glyph aralığıyla eğimli/kavisli (spline) kartografik metin çizici.
/// Gerçek çizilen font boyutuna göre hassas başkent/şehir çakışma kutuları üretir.
/// </summary>
public partial class CurvedAtlasLabel : Node2D
{
    public string LabelText = "";
    public Vector2[] Spine = Array.Empty<Vector2>();
    public float ArcLength;
    public Font? Font;
    public int PreferredSize = 18;
    public bool IsMajor = true;
    public Color InkColor = new(0.110f, 0.078f, 0.051f, 0.93f);
    public Color HaloColor = new(0.968f, 0.935f, 0.858f, 0.60f);

    public readonly List<Rect2> ExclusionRects = new();

    private void ComputeLayout(float totalLen, out int fontSize, out float[] advs, out float tracking, out float totalWidth)
    {
        float trackingRatio = IsMajor ? 0.28f : 0.18f;
        fontSize = Mathf.Max(7, PreferredSize);

        float MeasureWidth(int sz, out float[] a, out float tPx)
        {
            a = new float[LabelText.Length];
            tPx = sz * trackingRatio;
            float sum = 0f;
            for (int i = 0; i < LabelText.Length; i++)
            {
                char ch = LabelText[i];
                float adv = Font!.GetCharSize(ch, sz).X;
                if (i > 0)
                {
                    float pairW = Font.GetStringSize(LabelText.Substring(i - 1, 2), HorizontalAlignment.Left, -1, sz).X;
                    float prevW = Font.GetStringSize(LabelText.Substring(i - 1, 1), HorizontalAlignment.Left, -1, sz).X;
                    float kern = (pairW - prevW) - adv;
                    adv += Mathf.Clamp(kern, -sz * 0.25f, sz * 0.25f);
                }
                if (ch == ' ')
                    adv = Mathf.Max(adv, sz * 0.34f);
                a[i] = adv;
                sum += adv;
                if (i < LabelText.Length - 1)
                    sum += tPx;
            }
            return sum;
        }

        totalWidth = MeasureWidth(fontSize, out advs, out tracking);
        float maxSafeWidth = totalLen * 0.96f;
        if (totalWidth > maxSafeWidth && totalWidth > 0.01f)
        {
            fontSize = Mathf.Max(7, Mathf.FloorToInt(fontSize * (maxSafeWidth / totalWidth)));
            totalWidth = MeasureWidth(fontSize, out advs, out tracking);
        }

        float extraSpace = Mathf.Max(0f, totalLen * 0.90f - totalWidth);
        if (LabelText.Length > 1 && extraSpace > 0f)
        {
            float maxExtraPerGap = fontSize * (IsMajor ? 0.92f : 0.48f);
            float perGap = Mathf.Min(extraSpace / (LabelText.Length - 1), maxExtraPerGap);
            tracking += perGap;
            totalWidth += perGap * (LabelText.Length - 1);
        }
    }

    public void BuildExclusionRects()
    {
        ExclusionRects.Clear();
        if (Font == null || Spine.Length < 2 || string.IsNullOrEmpty(LabelText))
            return;

        float[] cumLen = new float[Spine.Length];
        for (int i = 1; i < Spine.Length; i++)
            cumLen[i] = cumLen[i - 1] + Spine[i - 1].DistanceTo(Spine[i]);

        float totalLen = cumLen[^1];
        if (totalLen < 12f) return;

        ComputeLayout(totalLen, out int fontSize, out float[] advs, out float tracking, out float totalWidth);

        float boxH = Mathf.Max(7f, fontSize * 0.80f);
        float startDist = (totalLen - totalWidth) * 0.5f;
        float cursor = startDist;

        for (int i = 0; i < LabelText.Length; i++)
        {
            float adv = advs[i];
            if (LabelText[i] != ' ')
            {
                float midDist = cursor + adv * 0.5f;
                SampleSpine(cumLen, midDist, out Vector2 pos, out _);
                float boxW = Mathf.Max(adv * 0.95f, boxH * 0.72f);
                ExclusionRects.Add(new Rect2(pos - new Vector2(boxW * 0.5f, boxH * 0.5f), new Vector2(boxW, boxH)));
            }
            cursor += adv + tracking;
        }
    }

    public override void _Draw()
    {
        if (Font == null || Spine.Length < 2 || string.IsNullOrEmpty(LabelText))
            return;

        float[] cumLen = new float[Spine.Length];
        for (int i = 1; i < Spine.Length; i++)
            cumLen[i] = cumLen[i - 1] + Spine[i - 1].DistanceTo(Spine[i]);

        float totalLen = cumLen[^1];
        if (totalLen < 12f)
            return;

        ComputeLayout(totalLen, out int fontSize, out float[] advs, out float tracking, out float totalWidth);

        const float overSample = 4.0f;
        int drawFontSize = Mathf.Max(28, Mathf.RoundToInt(fontSize * overSample));
        float startDist = (totalLen - totalWidth) * 0.5f;
        float ascent = Font.GetAscent(drawFontSize);
        float descent = Font.GetDescent(drawFontSize);
        float baselineOffsetY = (ascent - descent) * 0.5f;
        int outlineSize = IsMajor ? Mathf.Clamp(drawFontSize / 12, 4, 8) : Mathf.Clamp(drawFontSize / 14, 3, 6);

        float cursor = startDist;
        for (int i = 0; i < LabelText.Length; i++)
        {
            char ch = LabelText[i];
            float adv = advs[i];
            float midDist = cursor + adv * 0.5f;

            SampleSpine(cumLen, midDist, out Vector2 pos, out float angle);

            if (angle > Mathf.Pi * 0.5f) angle -= Mathf.Pi;
            else if (angle < -Mathf.Pi * 0.5f) angle += Mathf.Pi;

            DrawSetTransform(pos, angle, new Vector2(1.0f / overSample, 1.0f / overSample));
            Vector2 drawPos = new(-adv * 0.5f * overSample, baselineOffsetY);

            if (ch != ' ')
            {
                if (HaloColor.A > 0.01f)
                    Font.DrawCharOutline(GetCanvasItem(), drawPos, ch, drawFontSize, outlineSize, HaloColor);
                Font.DrawChar(GetCanvasItem(), drawPos, ch, drawFontSize, InkColor);
            }

            cursor += adv + tracking;
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void SampleSpine(float[] cumLen, float dist, out Vector2 pos, out float angle)
    {
        float clamped = Mathf.Clamp(dist, 0f, cumLen[^1]);
        int seg = 0;
        for (int i = 0; i < cumLen.Length - 1; i++)
        {
            if (clamped <= cumLen[i + 1] || i == cumLen.Length - 2)
            {
                seg = i;
                break;
            }
        }

        float l0 = cumLen[seg];
        float l1 = cumLen[seg + 1];
        float t = l1 > l0 ? (clamped - l0) / (l1 - l0) : 0f;
        pos = Spine[seg].Lerp(Spine[seg + 1], t);

        Vector2 pBack = Spine[Mathf.Max(0, seg - 1)];
        Vector2 pFwd = Spine[Mathf.Min(Spine.Length - 1, seg + 2)];
        Vector2 tan = pFwd - pBack;
        angle = tan.LengthSquared() > 0.0001f ? tan.Angle() : 0f;
    }
}

/// <summary>
/// Unicode emoji yerine %100 keskin vektör çizimli 19. yüzyıl başkent madalyonu ve şehir noktası.
/// </summary>
public partial class CartographicMarker : Node2D
{
    public bool IsCapital;

    public override void _Draw()
    {
        var ink = new Color(0.13f, 0.09f, 0.06f, 0.94f);
        var cream = new Color(0.96f, 0.91f, 0.80f, 0.96f);
        var gold = new Color(0.73f, 0.54f, 0.24f, 0.94f);

        if (IsCapital)
        {
            DrawCircle(Vector2.Zero, 4.9f, cream);
            DrawArc(Vector2.Zero, 4.9f, 0f, Mathf.Tau, 24, ink, 1.1f, true);
            DrawArc(Vector2.Zero, 3.55f, 0f, Mathf.Tau, 24, gold, 0.78f, true);

            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.Pi / 2f + i * Mathf.Pi / 5f;
                float r = (i % 2 == 0) ? 2.7f : 1.18f;
                pts[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            DrawColoredPolygon(pts, ink);
        }
        else
        {
            DrawCircle(Vector2.Zero, 2.15f, cream);
            DrawArc(Vector2.Zero, 2.15f, 0f, Mathf.Tau, 16, ink, 0.85f, true);
        }
    }
}
