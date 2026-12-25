using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Victoria 3 kağıt harita (19. yüzyıl gravür atlas) vektör harita kontrolcüsü:
/// - %100 vektör mimari (Polygon2D / Line2D / ArrayMesh / özel _Draw() + shader).
/// - Kıyı sığ deniz kademeleri, kıyı içi gölge, nehirler, dağ sırası taramaları, pusula gülleri ve kesikli enlem-boylam ağı.
/// - Ortak kenarları paylaştırılmış organik iç vilayet sınırları ve çift geçişli devlet sınırları.
/// - Spline/kavisli gerçek font kerning'li kartografik ülke tipografisi (DrawChar + ince parşömen hale).
/// - Performans: sınır kalınlıkları yalnızca zoom değiştiğinde, hover yalnızca fare konumu değiştiğinde güncellenir.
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
    private Node2D _cityLayer = null!;
    private Node2D _labelLayer = null!;
    private CanvasLayer _vignetteLayer = null!;

    private ShaderMaterial? _oceanMat;
    private double _elapsed;

    private readonly List<Line2D> _coastContourLines = new();
    private readonly List<(Line2D Shadow, Line2D Ink)> _innerCoastLines = new();
    private readonly List<(Line2D Halo, Line2D Line, int Tier)> _riverLines = new();
    private readonly List<Line2D> _provinceBorderLines = new();
    private readonly List<(Line2D Shadow, Line2D Line, bool Major)> _countryBorderLines = new();

    private readonly List<(CurvedAtlasLabel Node, int Priority)> _curvedLabels = new();
    private readonly List<Label> _countryMinorLabels = new();
    private readonly List<Node2D> _capitalMarkers = new();
    private readonly List<Node2D> _cityMarkers = new();
    private readonly List<(Label Lbl, bool IsCapital)> _cityLabels = new();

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
    private string _hoveredCountry = "";
    private string _hoveredName = "";
    private string _hoveredCap = "";

    private float _worldW = 8000f;
    private float _worldH = 5000f;
    private const float ArcticTopMargin = 280f;

    // Kirli-durum (dirty tracking) alanları — her kare gereksiz CPU işi yapılmaz
    private float _lastZoom = -1f;
    private Vector2 _lastMouseWorld = new(float.NaN, float.NaN);

    // 19. yüzyıl taşbaskı (lithography) / Victoria 3 kağıt harita renk paleti
    private static readonly Dictionary<string, Color> MajorPalette = new()
    {
        ["Osmanlı İmparatorluğu"]     = new Color("a45247"), // sıcak bordo-kiremit
        ["Avusturya / Kutsal Roma"]   = new Color("d1c295"), // soluk krem-altın
        ["Rus İmparatorluğu"]         = new Color("667e5f"), // soluk zeytin-yeşil
        ["Fransa Krallığı"]           = new Color("536e8c"), // tozlu lacivert
        ["Büyük Britanya"]            = new Color("a85f63"), // soluk gül-kırmızı
        ["İran (Kaçar)"]              = new Color("56847b"), // yumuşak adaçayı-turkuaz
        ["İspanya Krallığı"]          = new Color("c19b58"), // soluk kehribar-hardal
        ["Portekiz Krallığı"]         = new Color("5f836a"), // yumuşak çam-adaçayı
        ["Prusya Krallığı"]           = new Color("5d6774"), // serin kurşuni-lacivert
        ["Lehistan-Litvanya Birliği"] = new Color("8d6677"), // tozlu erik-gül
        ["İsveç Krallığı"]            = new Color("638498"), // kuzey fiyort mavisi
        ["Danimarka-Norveç"]          = new Color("965d5a"), // soluk tuğla
        ["Hollanda (Birleşik Eyal.)"] = new Color("bc8352"), // yumuşak bakır-turuncu
        ["Fas Sultanlığı"]            = new Color("b27e61"), // sıcak çöl kiremiti
        ["ABD (1792)"]                = new Color("567795"), // soluk çelik mavisi
        ["Qing Hanedanı"]             = new Color("c2a15b"), // imparatorluk hardalı
        ["Tokugawa Japonya"]          = new Color("ac726c"), // soluk mercan-kil
        ["Maratha Konfederasyonu"]    = new Color("c18e5d"), // yumuşak safran
    };

    private static readonly Color HoverTintGold = new("d4a85a");
    private static readonly Color ParchmentRef = new("cfc0a2");

    private static Color ResolveCountryColor(string country, Color rawCol)
    {
        if (MajorPalette.TryGetValue(country, out Color curated))
            return curated;
        return ToPaperWash(rawCol);
    }

    private static Color ToPaperWash(Color src)
    {
        Color washed = src.Lerp(ParchmentRef, 0.30f);
        float lum = washed.R * 0.299f + washed.G * 0.587f + washed.B * 0.114f;
        return washed.Lerp(new Color(lum, lum * 0.965f, lum * 0.90f), 0.18f);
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
        AddChild(_cityLayer);
        AddChild(_labelLayer);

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

        // İlk karede zoom-bağımlı kalınlık ve görünürlükleri uygula
        ApplyZoomDependentVisuals(_camera.Zoom.X);
        _lastZoom = _camera.Zoom.X;
        UpdateStatusBar();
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

        // Açık okyanuslarda 4 zarif 19. yüzyıl gravür pusula gülü
        (float lon, float lat, float radius)[] roses =
        {
            (-36f,  32f, 128f), // Kuzey Atlantik
            (-18f, -19f, 118f), // Güney Atlantik
            ( 72f, -19f, 122f), // Hint Okyanusu
            (-140f, 12f, 134f), // Pasifik
        };

        foreach (var (lon, lat, radius) in roses)
        {
            var rose = new CompassRoseNode
            {
                Position = ProjectMiller(lon, lat, _worldW, _worldH),
                Radius = radius
            };
            _nauticalOverlayLayer.AddChild(rose);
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

        // 3 kademeli %100 vektör sığ deniz halkası (ArrayMesh — tek draw call / kademe!)
        var bandColors = new Dictionary<string, Color>
        {
            ["outer"] = new Color(0.24f, 0.39f, 0.47f, 0.30f),
            ["mid"]   = new Color(0.32f, 0.49f, 0.56f, 0.42f),
            ["inner"] = new Color(0.46f, 0.63f, 0.68f, 0.56f),
        };
        var contourColors = new Dictionary<string, Color>
        {
            ["outer"] = new Color(0.76f, 0.84f, 0.83f, 0.14f),
            ["mid"]   = new Color(0.80f, 0.87f, 0.85f, 0.21f),
            ["inner"] = new Color(0.84f, 0.89f, 0.86f, 0.30f),
        };

        foreach (var band in root.GetProperty("bands").EnumerateArray())
        {
            string id = band.GetProperty("id").GetString() ?? "outer";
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

                var mi = new MeshInstance2D
                {
                    Mesh = mesh,
                    Modulate = bandColors.GetValueOrDefault(id, new Color(0.3f, 0.45f, 0.55f, 0.3f))
                };
                _coastShelfLayer.AddChild(mi);
            }

            // İnce kıyı tarama / izobat kontur çizgileri
            Color cCol = contourColors.GetValueOrDefault(id, new Color(0.8f, 0.86f, 0.85f, 0.20f));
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
                    Width = 0.8f,
                    DefaultColor = cCol,
                    JointMode = Line2D.LineJointMode.Round,
                    Antialiased = true
                };
                _coastShelfLayer.AddChild(line);
                _coastContourLines.Add(line);
            }
        }

        // Kıyı içi hafif gölge + keskin gravür kıyı çizgisi
        var innerShadowCol = new Color(0.10f, 0.08f, 0.05f, 0.17f);
        var shorelineInkCol = new Color(0.14f, 0.11f, 0.08f, 0.68f);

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
                Width = 4.2f,
                DefaultColor = innerShadowCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            var ink = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = 1.0f,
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

        var desertColor = new Color("d6cab0");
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
            _statusLabel.Text = "Hata: world_1792_provinces.json bulunamadı.";
            return;
        }

        string json = Godot.FileAccess.GetFileAsString(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        _worldW = root.GetProperty("worldWidth").GetSingle();
        _worldH = root.GetProperty("worldHeight").GetSingle();

        var provBorderCol = new Color(0.16f, 0.12f, 0.08f, 0.34f);
        var countryShadowCol = new Color(0.11f, 0.08f, 0.05f, 0.22f);
        var countryBorderCol = new Color(0.11f, 0.08f, 0.05f, 0.88f);

        int groupId = 0;
        foreach (var p in root.GetProperty("provinces").EnumerateArray())
        {
            string country = p.GetProperty("country").GetString() ?? "";
            string name = p.GetProperty("name").GetString() ?? "";
            string capital = p.GetProperty("capital").GetString() ?? "";
            Color rawCol = new Color(p.GetProperty("color").GetString() ?? "#8f8470");
            Color col = ResolveCountryColor(country, rawCol);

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
            }

            if (list.Count > 0)
            {
                _groupToIndices[groupId] = list;
                groupId++;
            }
        }

        // Tekilleştirilmiş ortak organik iç vilayet sınırları (boşluksuz, örtüşmesiz, çift alfa yok!)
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

                var pLine = new Line2D
                {
                    Points = pts,
                    Closed = false,
                    Width = 0.72f,
                    DefaultColor = provBorderCol,
                    JointMode = Line2D.LineJointMode.Round,
                    BeginCapMode = Line2D.LineCapMode.Round,
                    EndCapMode = Line2D.LineCapMode.Round,
                    Antialiased = true
                };
                _provinceBorderLayer.AddChild(pLine);
                _provinceBorderLines.Add(pLine);
            }
        }

        // Çift geçişli devlet sınırları (yumuşak mürekkep gölgesi + keskin gravür çizgi)
        foreach (var cb in root.GetProperty("countryBorders").EnumerateArray())
        {
            bool major = cb.GetProperty("major").GetBoolean();
            var ring = cb.GetProperty("ring");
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
                Width = major ? 5.2f : 3.0f,
                DefaultColor = countryShadowCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryShadowLayer.AddChild(shadow);

            var cLine = new Line2D
            {
                Points = pts,
                Closed = true,
                Width = major ? 1.85f : 1.08f,
                DefaultColor = countryBorderCol,
                JointMode = Line2D.LineJointMode.Round,
                Antialiased = true
            };
            _countryBorderLayer.AddChild(cLine);
            _countryBorderLines.Add((shadow, cLine, major));
        }

        // Kartografik serif fontlar
        var atlasCountryFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 600
        };
        var atlasCityFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 500,
            FontItalic = true
        };
        var atlasCapFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700
        };

        // Başkent madalyonları ve şehir noktaları + zarif italik etiketler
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
                Text = isCountryCap ? city.ToUpper(TrCulture) : city,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            cLbl.AddThemeFontOverride("font", isCountryCap ? atlasCapFont : atlasCityFont);
            cLbl.AddThemeFontSizeOverride("font_size", isCountryCap ? 9 : 7);
            cLbl.AddThemeColorOverride("font_color", isCountryCap
                ? new Color(0.11f, 0.08f, 0.05f, 0.92f)
                : new Color(0.15f, 0.11f, 0.08f, 0.84f));
            cLbl.AddThemeColorOverride("font_outline_color", new Color(0.94f, 0.89f, 0.78f, 0.36f));
            cLbl.AddThemeConstantOverride("outline_size", 1);
            cLbl.ResetSize();
            cLbl.Position = new Vector2(cx, cy - (isCountryCap ? 10.5f : 7.5f)) - cLbl.GetMinimumSize() * 0.5f;
            _labelLayer.AddChild(cLbl);
            _cityLabels.Add((cLbl, isCountryCap));
        }

        // Kavisli (spline) büyük devlet ve bölge adları — gerçek Font.DrawChar kerning!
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

                var cNode = new CurvedAtlasLabel
                {
                    LabelText = txt,
                    Spine = pts,
                    ArcLength = arcLen,
                    Font = atlasCountryFont,
                    PreferredSize = sizeHint,
                    IsMajor = priority == 1,
                    InkColor = priority == 1
                        ? new Color("1d160f") with { A = 0.84f }
                        : new Color("241b13") with { A = 0.68f },
                    HaloColor = new Color(0.94f, 0.89f, 0.78f, priority == 1 ? 0.28f : 0.20f)
                };
                _labelLayer.AddChild(cNode);
                _curvedLabels.Add((cNode, priority));
                curvedNames.Add(txt);
            }
        }

        // Küçük / ikincil devletler (yalnızca yakınlaşınca görünür, büyük isimlerle çakışmaz)
        var skipMinorDuplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Cezayir", "Trablusgarp", "Brezilya", "La Plata"
        };
        foreach (var l in root.GetProperty("labels").EnumerateArray())
        {
            bool major = l.GetProperty("major").GetBoolean();
            if (major) continue; // Büyük devletlerin tamamı kavisli spline olarak çizildi

            if (l.TryGetProperty("hidden_low_zoom", out var hiddenEl) && hiddenEl.GetBoolean())
                continue;

            string rawText = l.GetProperty("text").GetString() ?? "";
            if (rawText.Length > 26 || skipMinorDuplicates.Contains(rawText) || curvedNames.Contains(rawText))
                continue;

            float lx = l.GetProperty("x").GetSingle();
            float ly = l.GetProperty("y").GetSingle();
            int size = l.GetProperty("size").GetInt32();

            var lbl = new Label
            {
                Text = rawText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontOverride("font", atlasCityFont);
            lbl.AddThemeFontSizeOverride("font_size", Mathf.Clamp(size - 2, 7, 10));
            lbl.AddThemeColorOverride("font_color", new Color(0.14f, 0.11f, 0.08f, 0.72f));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.94f, 0.89f, 0.78f, 0.26f));
            lbl.AddThemeConstantOverride("outline_size", 1);
            lbl.ResetSize();
            lbl.Position = new Vector2(lx, ly) - lbl.GetMinimumSize() * 0.5f;
            _labelLayer.AddChild(lbl);
            _countryMinorLabels.Add(lbl);
        }
    }

    private void BuildMountains()
    {
        const string mPath = "res://assets/map/mountains_1792.json";
        if (!Godot.FileAccess.FileExists(mPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(mPath);
        using var doc = JsonDocument.Parse(json);

        var node = new MountainHachureNode();
        foreach (var rng in doc.RootElement.GetProperty("ranges").EnumerateArray())
        {
            foreach (var pk in rng.GetProperty("peaks").EnumerateArray())
            {
                var l = pk.GetProperty("l");
                var p = pk.GetProperty("p");
                var r = pk.GetProperty("r");
                var m = pk.GetProperty("m");
                node.Peaks.Add((
                    new Vector2(l[0].GetSingle(), l[1].GetSingle()),
                    new Vector2(p[0].GetSingle(), p[1].GetSingle()),
                    new Vector2(r[0].GetSingle(), r[1].GetSingle()),
                    new Vector2(m[0].GetSingle(), m[1].GetSingle())
                ));
            }
        }
        _reliefLayer.AddChild(node);
    }

    private void BuildRivers()
    {
        const string rPath = "res://assets/map/rivers_1792.json";
        if (!Godot.FileAccess.FileExists(rPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(rPath);
        using var doc = JsonDocument.Parse(json);

        var riverHaloCol = new Color(0.86f, 0.82f, 0.72f, 0.22f);
        var riverInkMajor = new Color(0.20f, 0.36f, 0.46f, 0.78f);
        var riverInkMinor = new Color(0.23f, 0.39f, 0.48f, 0.62f);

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
                Width = tier == 1 ? 2.4f : 1.5f,
                DefaultColor = riverHaloCol,
                JointMode = Line2D.LineJointMode.Round,
                BeginCapMode = Line2D.LineCapMode.Round,
                EndCapMode = Line2D.LineCapMode.Round,
                Antialiased = true
            };
            var line = new Line2D
            {
                Points = pts,
                Width = tier == 1 ? 1.25f : 0.78f,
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

        var rect = new ColorRect
        {
            Position = new Vector2(0f, -ArcticTopMargin),
            Size = new Vector2(_worldW, _worldH + ArcticTopMargin),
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
        vigMat.SetShaderParameter("intensity", 0.24f);
        vigMat.SetShaderParameter("softness", 0.62f);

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

        float z = Mathf.Max(_camera.Zoom.X, 0.20f);
        bool zoomChanged = !Mathf.IsEqualApprox(z, _lastZoom, 0.001f);
        if (zoomChanged)
        {
            _lastZoom = z;
            ApplyZoomDependentVisuals(z);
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
        float cwMajor = Mathf.Clamp(1.85f / z, 0.40f, 2.75f);
        float cwMinor = Mathf.Clamp(1.08f / z, 0.26f, 1.75f);
        foreach (var (shadow, line, major) in _countryBorderLines)
        {
            float w = major ? cwMajor : cwMinor;
            line.Width = w;
            shadow.Width = w * 2.65f;
        }

        float pw = Mathf.Clamp(0.66f / z, 0.14f, 1.05f);
        foreach (var line in _provinceBorderLines)
            line.Width = pw;

        float contourW = Mathf.Clamp(0.75f / z, 0.22f, 1.15f);
        foreach (var line in _coastContourLines)
            line.Width = contourW;

        float shoreInkW = Mathf.Clamp(1.05f / z, 0.28f, 1.65f);
        float shoreShadW = shoreInkW * 3.8f;
        foreach (var (shadow, ink) in _innerCoastLines)
        {
            ink.Width = shoreInkW;
            shadow.Width = shoreShadW;
        }

        float rMajorW = Mathf.Clamp(1.25f / z, 0.34f, 1.95f);
        float rMinorW = Mathf.Clamp(0.78f / z, 0.20f, 1.25f);
        bool showMinorRivers = z >= 0.72f;
        foreach (var (halo, line, tier) in _riverLines)
        {
            bool vis = tier == 1 || showMinorRivers;
            halo.Visible = vis;
            line.Visible = vis;
            if (!vis) continue;
            float w = tier == 1 ? rMajorW : rMinorW;
            line.Width = w;
            halo.Width = w * 1.9f;
        }

        float mScale = Mathf.Clamp(1.0f / Mathf.Sqrt(z), 0.50f, 1.32f);
        bool showCapitals = z >= 0.68f;
        foreach (var m in _capitalMarkers)
        {
            m.Visible = showCapitals;
            m.Scale = new Vector2(mScale, mScale);
        }

        bool showCities = z >= 1.18f;
        foreach (var m in _cityMarkers)
        {
            m.Visible = showCities;
            m.Scale = new Vector2(mScale, mScale);
        }

        foreach (var (lbl, isCap) in _cityLabels)
            lbl.Visible = isCap ? z >= 0.85f : showCities;

        bool showMinorCountries = z >= 1.20f;
        foreach (var lbl in _countryMinorLabels)
            lbl.Visible = showMinorCountries;

        // Kavisli başlıklar yaklaşınca zarifçe saydamlaşır, şehir/vilayet adlarına yer açar
        float majorAlpha = z >= 1.45f ? Mathf.Clamp(1.0f - (z - 1.45f) * 0.58f, 0.14f, 1.0f) : 1.0f;
        float subAlpha = z < 0.75f
            ? Mathf.Clamp((z - 0.52f) / 0.23f, 0f, 1f)
            : (z >= 1.75f ? Mathf.Clamp(1.0f - (z - 1.75f) * 0.55f, 0.20f, 1.0f) : 1.0f);
        float p3Alpha = z < 0.95f
            ? Mathf.Clamp((z - 0.78f) / 0.17f, 0f, 1f)
            : (z >= 2.0f ? Mathf.Clamp(1.0f - (z - 2.0f) * 0.50f, 0.25f, 1.0f) : 1.0f);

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
        }
    }

    private void SetGroupTint(int groupId, int mode)
    {
        if (groupId < 0 || !_groupToIndices.TryGetValue(groupId, out var indices))
            return;

        foreach (int idx in indices)
        {
            var e = _provinces[idx];
            if (mode == 0) e.Poly.Color = e.BaseColor;
            else if (mode == 1) e.Poly.Color = e.BaseColor.Lightened(0.11f);
            else e.Poly.Color = e.BaseColor.Lerp(HoverTintGold, 0.34f);
        }
    }

    private void UpdateHover(Vector2 mp)
    {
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
            _hoveredCountry = foundCountry;
            _hoveredName = foundName;
            _hoveredCap = foundCap;

            if (_hoveredGroup >= 0 && _hoveredGroup != _selectedGroup)
                SetGroupTint(_hoveredGroup, 1);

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
        }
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
        var minorCol = new Color(0.87f, 0.81f, 0.68f, 0.085f);
        var majorCol = new Color(0.89f, 0.82f, 0.66f, 0.145f);

        // Her 15 derecede bir boylam (meridyen)
        for (int lon = -165; lon <= 165; lon += 15)
        {
            float x = (lon + 180f) / 360f * _worldW;
            bool prime = lon == 0;
            DrawDashedLine(new Vector2(x, -_topMargin), new Vector2(x, _worldH),
                prime ? majorCol : minorCol, prime ? 1.15f : 0.85f, 18f, true, true);
        }

        // Her 15 derecede bir enlem (paralel) + Ekvator + Dönenceler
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
        var ink = new Color(0.86f, 0.79f, 0.65f, 0.24f);
        var inkStrong = new Color(0.90f, 0.83f, 0.68f, 0.36f);
        var shade = new Color(0.08f, 0.14f, 0.20f, 0.34f);
        var rhumb = new Color(0.85f, 0.78f, 0.64f, 0.065f);

        // 16 ince kerteriz ışını
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(dir * (Radius * 0.25f), dir * (Radius * 4.6f), rhumb, 0.75f, true);
        }

        // Dış derece halkaları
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

        // 8 ara/ana kol (klasik yarısı koyu yarısı açık gravür yıldız)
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
/// %100 vektör 19. yüzyıl gravür dağ sırası taramaları (Stieler's Handatlas / Victoria 3 stili).
/// </summary>
public partial class MountainHachureNode : Node2D
{
    public readonly List<(Vector2 L, Vector2 P, Vector2 R, Vector2 M)> Peaks = new();

    public override void _Draw()
    {
        var shadeCol = new Color(0.18f, 0.13f, 0.08f, 0.17f);
        var litCol = new Color(0.95f, 0.90f, 0.78f, 0.10f);
        var strokeCol = new Color(0.19f, 0.14f, 0.09f, 0.28f);

        foreach (var (l, p, r, m) in Peaks)
        {
            // Güneş sol-üstten: sol yamaç hafif aydınlık, sağ yamaç yumuşak sepya gölge
            DrawColoredPolygon(new[] { l, p, m }, litCol);
            DrawColoredPolygon(new[] { m, p, r }, shadeCol);
            DrawPolyline(new[] { l, p, r }, strokeCol, 0.82f, true);
        }
    }
}

/// <summary>
/// Gerçek Font kerning/glyph aralığıyla eğimli/kavisli (spline) kartografik metin çizici.
/// TrackText boşluk hilesi kullanmaz; her harf yerel eğri teğetine oturtulur ve
/// otomatik ölçeklenerek denizlere/komşulara taşması engellenir.
/// </summary>
public partial class CurvedAtlasLabel : Node2D
{
    public string LabelText = "";
    public Vector2[] Spine = Array.Empty<Vector2>();
    public float ArcLength;
    public Font? Font;
    public int PreferredSize = 18;
    public bool IsMajor = true;
    public Color InkColor = new(0.11f, 0.085f, 0.059f, 0.84f);
    public Color HaloColor = new(0.94f, 0.89f, 0.78f, 0.26f);

    public override void _Draw()
    {
        if (Font == null || Spine.Length < 2 || string.IsNullOrEmpty(LabelText))
            return;

        // Kümülatif yay uzunluğu tablosu
        float[] cumLen = new float[Spine.Length];
        for (int i = 1; i < Spine.Length; i++)
            cumLen[i] = cumLen[i - 1] + Spine[i - 1].DistanceTo(Spine[i]);

        float totalLen = cumLen[^1];
        if (totalLen < 12f)
            return;

        // Harf başına gerçek advance genişliğini ölç ve yay uzunluğuna sığdır
        float trackingRatio = IsMajor ? 0.24f : 0.16f;
        int fontSize = Mathf.Max(6, PreferredSize);

        float MeasureWidth(int sz, out float[] advances, out float trackingPx)
        {
            advances = new float[LabelText.Length];
            trackingPx = sz * trackingRatio;
            float sum = 0f;
            for (int i = 0; i < LabelText.Length; i++)
            {
                char ch = LabelText[i];
                float adv = Font.GetCharSize(ch, sz).X;
                if (i > 0)
                {
                    // Gerçek OpenType / HarfBuzz kerning çifti farkı
                    float pairW = Font.GetStringSize(LabelText.Substring(i - 1, 2), HorizontalAlignment.Left, -1, sz).X;
                    float prevW = Font.GetStringSize(LabelText.Substring(i - 1, 1), HorizontalAlignment.Left, -1, sz).X;
                    float kern = (pairW - prevW) - adv;
                    adv += Mathf.Clamp(kern, -sz * 0.25f, sz * 0.25f);
                }
                if (ch == ' ')
                    adv = Mathf.Max(adv, sz * 0.34f);
                advances[i] = adv;
                sum += adv;
                if (i < LabelText.Length - 1)
                    sum += trackingPx;
            }
            return sum;
        }

        float totalWidth = MeasureWidth(fontSize, out float[] advs, out float tracking);
        float maxSafeWidth = totalLen * 0.96f;
        if (totalWidth > maxSafeWidth && totalWidth > 0.01f)
        {
            fontSize = Mathf.Max(6, Mathf.FloorToInt(fontSize * (maxSafeWidth / totalWidth)));
            totalWidth = MeasureWidth(fontSize, out advs, out tracking);
        }

        // Geniş ülke yaylarında harfler arası zarif kartografik yayılım (tüm eğriyi taşmadan doldurur)
        float extraSpace = Mathf.Max(0f, totalLen * 0.90f - totalWidth);
        if (LabelText.Length > 1 && extraSpace > 0f)
        {
            float maxExtraPerGap = fontSize * (IsMajor ? 0.95f : 0.50f);
            float perGap = Mathf.Min(extraSpace / (LabelText.Length - 1), maxExtraPerGap);
            tracking += perGap;
            totalWidth += perGap * (LabelText.Length - 1);
        }

        float startDist = (totalLen - totalWidth) * 0.5f;
        float ascent = Font.GetAscent(fontSize);
        float descent = Font.GetDescent(fontSize);
        float baselineOffsetY = (ascent - descent) * 0.5f;
        int outlineSize = IsMajor ? Mathf.Clamp(fontSize / 10, 1, 2) : 1;

        float cursor = startDist;
        for (int i = 0; i < LabelText.Length; i++)
        {
            char ch = LabelText[i];
            float adv = advs[i];
            float midDist = cursor + adv * 0.5f;

            SampleSpine(cumLen, midDist, out Vector2 pos, out float angle);

            DrawSetTransform(pos, angle, Vector2.One);
            Vector2 drawPos = new(-adv * 0.5f, baselineOffsetY);

            if (ch != ' ')
            {
                if (HaloColor.A > 0.01f)
                    Font.DrawCharOutline(GetCanvasItem(), drawPos, ch, fontSize, outlineSize, HaloColor);
                Font.DrawChar(GetCanvasItem(), drawPos, ch, fontSize, InkColor);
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

        // Yumuşak yerel teğet açısı (komşu segmentlerle yumuşatılmış)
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
        var gold = new Color(0.71f, 0.53f, 0.24f, 0.92f);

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
