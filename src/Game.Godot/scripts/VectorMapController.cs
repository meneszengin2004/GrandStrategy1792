using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Victoria 3 kağıt harita (19. yüzyıl gravür atlas) — Faz 1.6 Sonsuz Çözünürlüklü Hibrit GPU Mimarisi:
/// - 1 Draw Call Okyanus (ocean_gpu.gdshader): Sığ kıta sahanlığı, 1px anti-aliased gravür kıyı çizgileri, deniz ızgarası.
/// - 1 Draw Call Sonsuz Çözünürlüklü Vektör Kara + Vilayet Mesh'i (land_vector_gpu.gdshader):
///   Tüm kıtalar ve 737 vilayet gerçek vektör üçgenleridir (12x zoom'da bile sıfır pikselleşme!),
///   renkler 256x16 GPU LUT'tan, suluboya kenar geçişleri SDF Atlas'tan gelir.
/// - 2 Draw Call GPU Vektör Sınır Mesh'i (border_ribbon.gdshader): Kıyılar, devlet sınırları ve zoom'a göre
///   yumuşakça beliren iç vilayet sınırları her zoom seviyesinde jilet gibi keskin!
/// - 2 Draw Call Resimsel Dağ Kabartmaları (ArrayMesh + DrawMultilineColors) + O(1) hover/seçim.
/// </summary>
public partial class VectorMapController : Node2D
{
    private static readonly CultureInfo TrCulture = new("tr-TR");

    private MapCamera _camera = null!;
    private Label _statusLabel = null!;

    private Node2D _oceanLayer = null!;
    private Node2D _nauticalOverlayLayer = null!;
    private Node2D _vectorLandLayer = null!;
    private Node2D _reliefLayer = null!;
    private Node2D _riverLayer = null!;
    private Node2D _vectorBorderLayer = null!;
    private Node2D _selectionOutlineLayer = null!;
    private Node2D _cityLayer = null!;
    private Node2D _labelLayer = null!;
    private CanvasLayer _vignetteLayer = null!;

    // Faz 1.6 GPU harita kaynakları
    private ShaderMaterial? _oceanMat;
    private ShaderMaterial? _landVectorMat;
    private ShaderMaterial? _mainBorderMat;
    private ShaderMaterial? _provBorderMat;
    private Image? _idImage;
    private Image? _lutImage;
    private ImageTexture? _lutTexture;
    private int _idTexW;
    private int _idTexH;
    private double _elapsed;

    // Hafif üst katmanlar
    private readonly List<(Line2D Halo, Line2D Line, int Tier)> _riverLines = new();
    private readonly List<(CurvedAtlasLabel Node, int Priority)> _curvedLabels = new();
    private readonly List<MinorCountryLabelEntry> _countryMinorLabels = new();
    private readonly List<Node2D> _capitalMarkers = new();
    private readonly List<Node2D> _cityMarkers = new();
    private readonly List<CityLabelEntry> _cityLabels = new();
    private Node2D? _mountainContainer;
    private ProvinceOutlineNode _selectionOutlineNode = null!;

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

    private struct ProvinceMeta
    {
        public int Id;
        public int CountryId;
        public string Country;
        public string Name;
        public string Capital;
        public Color RichColor;
        public Color InteriorColor;
    }

    private readonly Dictionary<int, ProvinceMeta> _provById = new();
    private readonly Dictionary<int, List<Vector2[]>> _provRingsById = new();
    private readonly Dictionary<string, Color> _countryColorLookup = new(StringComparer.OrdinalIgnoreCase);

    private int _selectedProvId = -1;
    private int _hoveredProvId = -1;
    private string _hoveredCountry = "";
    private string _hoveredName = "";
    private string _hoveredCap = "";

    private float _worldW = 8000f;
    private float _worldH = 5000f;
    private float _topMargin = 280f;

    // Kirli-durum (dirty tracking)
    private float _lastZoom = -1f;
    private Vector2 _lastMouseWorld = new(float.NaN, float.NaN);

    // 19. yüzyıl taşbaskı (lithography) / Victoria 3 kağıt harita zengin sınır renk paleti
    private static readonly Dictionary<string, Color> MajorPalette = new()
    {
        ["Osmanlı İmparatorluğu"]     = new Color("b05245"),
        ["Avusturya / Kutsal Roma"]   = new Color("d9c388"),
        ["Rus İmparatorluğu"]         = new Color("65885e"),
        ["Fransa Krallığı"]           = new Color("5c7fa6"),
        ["Büyük Britanya"]            = new Color("b86268"),
        ["İran (Kaçar)"]              = new Color("568f84"),
        ["İspanya Krallığı"]          = new Color("cfa458"),
        ["Portekiz Krallığı"]         = new Color("5e8d6f"),
        ["Prusya Krallığı"]           = new Color("647587"),
        ["Lehistan-Litvanya Birliği"] = new Color("9c6c82"),
        ["İsveç Krallığı"]            = new Color("668ea8"),
        ["Danimarka-Norveç"]          = new Color("a6635e"),
        ["Hollanda (Birleşik Eyal.)"] = new Color("cc8a52"),
        ["Fas Sultanlığı"]            = new Color("bf8462"),
        ["ABD (1792)"]                = new Color("5e84a8"),
        ["Qing Hanedanı"]             = new Color("cfa85a"),
        ["Tokugawa Japonya"]          = new Color("b87670"),
        ["Maratha Konfederasyonu"]    = new Color("cf945c"),
    };

    private static readonly Color ParchmentRef = new("e3dac4");
    private static readonly Color DesertBaseColor = new("ddd4bc");

    // Kontrast etiket çiftleri — 19. yüzyıl taşbaskı koyu sepya mürekkep öncelikli
    private static readonly Color LightTextOnDark = new("f5ebd6");
    private static readonly Color DarkHaloOnDark = new(0.102f, 0.075f, 0.051f, 0.72f);
    private static readonly Color DarkTextOnLight = new("1c140d");
    private static readonly Color LightHaloOnLight = new(0.968f, 0.935f, 0.858f, 0.65f);

    private static Color ResolveRichCountryColor(string country, Color rawCol)
    {
        if (MajorPalette.TryGetValue(country, out Color curated))
            return curated;
        return ToPaperWash(rawCol, 0.18f);
    }

    private static Color ResolveInteriorCountryColor(Color richCol)
        => richCol.Lerp(ParchmentRef, 0.44f);

    private static Color ToPaperWash(Color src, float parchmentMix = 0.25f)
    {
        Color washed = src.Lerp(ParchmentRef, parchmentMix);
        float lum = washed.R * 0.299f + washed.G * 0.587f + washed.B * 0.114f;
        return washed.Lerp(new Color(lum, lum * 0.965f, lum * 0.90f), 0.16f);
    }

    private static float Luminance(Color c) => c.R * 0.299f + c.G * 0.587f + c.B * 0.114f;

    private static (Color Ink, Color Halo, bool IsDarkBg) GetContrastPair(Color bg, float inkAlpha = 0.94f)
    {
        bool darkBg = Luminance(bg) < 0.36f;
        if (darkBg)
            return (LightTextOnDark with { A = inkAlpha }, DarkHaloOnDark, true);
        return (DarkTextOnLight with { A = inkAlpha }, LightHaloOnLight, false);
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

    private static Image? LoadLosslessPng(string resPath)
    {
        if (!Godot.FileAccess.FileExists(resPath))
            return null;

        byte[] bytes = Godot.FileAccess.GetFileAsBytes(resPath);
        if (bytes == null || bytes.Length == 0)
            return null;

        var img = new Image();
        Error err = img.LoadPngFromBuffer(bytes);
        if (err != Error.Ok)
        {
            GD.PushError($"PNG yüklenemedi: {resPath} ({err})");
            return null;
        }
        return img;
    }

    private int SampleProvinceIdAt(Vector2 worldPt)
    {
        if (_idImage == null || _idTexW <= 0 || _idTexH <= 0)
            return 0;

        float totalH = _worldH + _topMargin;
        float u = worldPt.X / _worldW;
        float v = (worldPt.Y + _topMargin) / totalH;
        if (u < 0f || u >= 1f || v < 0f || v >= 1f)
            return 0;

        int px = Mathf.Clamp((int)(u * _idTexW), 0, _idTexW - 1);
        int py = Mathf.Clamp((int)(v * _idTexH), 0, _idTexH - 1);
        Color c = _idImage.GetPixel(px, py);
        return c.R8 + (c.G8 << 8);
    }

    private Color SampleBackgroundColorAt(Vector2 pt, Color fallback)
    {
        int id = SampleProvinceIdAt(pt);
        if (id >= 2 && _provById.TryGetValue(id, out var meta))
            return meta.InteriorColor;
        return fallback;
    }

    /// <summary>
    /// Canlı oyun içi fetih veya harita modu değişimi için tek vilayetin GPU LUT rengini 0 ms'de günceller.
    /// </summary>
    public void SetProvinceRichColor(int provId, Color richColor)
    {
        if (_lutImage == null || _lutTexture == null || provId < 0 || provId >= 4096)
            return;
        _lutImage.SetPixel(provId % 256, provId / 256, richColor);
        _lutTexture.Update(_lutImage);
    }

    public override void _Ready()
    {
        _camera = GetNode<MapCamera>("MapCamera");
        _statusLabel = GetNode<Label>("HUD/InfoPanel/StatusLabel");

        _oceanLayer = new Node2D { Name = "OceanLayer" };
        _nauticalOverlayLayer = new Node2D { Name = "NauticalOverlayLayer" };
        _vectorLandLayer = new Node2D { Name = "VectorLandLayer" };
        _reliefLayer = new Node2D { Name = "ReliefLayer" };
        _riverLayer = new Node2D { Name = "RiverLayer" };
        _vectorBorderLayer = new Node2D { Name = "VectorBorderLayer" };
        _selectionOutlineLayer = new Node2D { Name = "SelectionOutlineLayer" };
        _cityLayer = new Node2D { Name = "CityLayer" };
        _labelLayer = new Node2D { Name = "LabelLayer" };

        AddChild(_oceanLayer);
        AddChild(_nauticalOverlayLayer);
        AddChild(_vectorLandLayer);
        AddChild(_reliefLayer);
        AddChild(_riverLayer);
        AddChild(_vectorBorderLayer);
        AddChild(_selectionOutlineLayer);
        AddChild(_cityLayer);
        AddChild(_labelLayer);

        _selectionOutlineNode = new ProvinceOutlineNode();
        _selectionOutlineLayer.AddChild(_selectionOutlineNode);

        if (!InitGpuTexturesAndOcean())
        {
            _statusLabel.Text = "GPU harita dokuları bulunamadı! Önce 'python tools/bake_gpu_map.py' çalıştırın.";
            return;
        }

        BuildCompassRoses();
        BuildVectorLandBordersAndLabels();
        BuildMountains();
        BuildRivers();
        BuildVignette();

        _camera.SetWorldBounds(_worldW, _worldH, _topMargin);
        _camera.Position = new Vector2(_worldW * 0.585f, _worldH * 0.345f);
        _camera.Zoom = new Vector2(1.06f, 1.06f);
        _camera.ClampToBounds();

        ApplyZoomDependentVisuals(_camera.Zoom.X);
        _lastZoom = _camera.Zoom.X;
        UpdateStatusBar();
    }

    private bool InitGpuTexturesAndOcean()
    {
        const string metaPath = "res://assets/map/gpu/gpu_map_meta.json";
        const string idPath   = "res://assets/map/gpu/province_id_map.png";
        const string sdfPath  = "res://assets/map/gpu/map_sdf_atlas.png";

        if (!Godot.FileAccess.FileExists(metaPath))
            return false;

        _idImage = LoadLosslessPng(idPath);
        Image? sdfImage = LoadLosslessPng(sdfPath);
        if (_idImage == null || sdfImage == null)
            return false;

        _idTexW = _idImage.GetWidth();
        _idTexH = _idImage.GetHeight();

        var sdfTex = ImageTexture.CreateFromImage(sdfImage);

        _lutImage = Image.CreateEmpty(256, 16, false, Image.Format.Rgba8);
        _lutImage.Fill(DesertBaseColor);

        string metaJson = Godot.FileAccess.GetFileAsString(metaPath);
        using (var doc = JsonDocument.Parse(metaJson))
        {
            var root = doc.RootElement;
            if (root.TryGetProperty("worldWidth", out var wEl)) _worldW = wEl.GetSingle();
            if (root.TryGetProperty("worldHeight", out var hEl)) _worldH = hEl.GetSingle();
            if (root.TryGetProperty("topMargin", out var mEl)) _topMargin = mEl.GetSingle();

            foreach (var p in root.GetProperty("provinces").EnumerateArray())
            {
                int id = p.GetProperty("id").GetInt32();
                int countryId = p.GetProperty("countryId").GetInt32();
                string country = p.GetProperty("country").GetString() ?? "";
                string name = p.GetProperty("name").GetString() ?? "";
                string capital = p.GetProperty("capital").GetString() ?? "";
                Color rawCol = new Color(p.GetProperty("color").GetString() ?? "#8f8470");

                Color richCol = ResolveRichCountryColor(country, rawCol);
                Color interiorCol = ResolveInteriorCountryColor(richCol);

                _provById[id] = new ProvinceMeta
                {
                    Id = id,
                    CountryId = countryId,
                    Country = country,
                    Name = name,
                    Capital = capital,
                    RichColor = richCol,
                    InteriorColor = interiorCol
                };
                _countryColorLookup.TryAdd(country, interiorCol);

                if (id >= 0 && id < 4096)
                    _lutImage.SetPixel(id % 256, id / 256, richCol);
            }
        }

        _lutTexture = ImageTexture.CreateFromImage(_lutImage);

        var grainTex = GD.Load<Texture2D>("res://assets/map/parchment_grain.png");

        // 1. Okyanus (1 Draw Call)
        var oceanShader = GD.Load<Shader>("res://shaders/ocean_gpu.gdshader");
        _oceanMat = new ShaderMaterial { Shader = oceanShader };
        _oceanMat.SetShaderParameter("sdf_atlas_tex", sdfTex);
        _oceanMat.SetShaderParameter("grain_tex", grainTex);

        _oceanLayer.AddChild(new ColorRect
        {
            Name = "OceanGpuRect",
            Position = new Vector2(0f, -_topMargin),
            Size = new Vector2(_worldW, _worldH + _topMargin),
            Material = _oceanMat,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        // 2. Sonsuz çözünürlüklü vektör kara shader materyali (1 Draw Call için hazırla)
        var landShader = GD.Load<Shader>("res://shaders/land_vector_gpu.gdshader");
        _landVectorMat = new ShaderMaterial { Shader = landShader };
        _landVectorMat.SetShaderParameter("sdf_atlas_tex", sdfTex);
        _landVectorMat.SetShaderParameter("country_lut_tex", _lutTexture);
        _landVectorMat.SetShaderParameter("grain_tex", grainTex);
        _landVectorMat.SetShaderParameter("world_size", new Vector2(_worldW, _worldH));
        _landVectorMat.SetShaderParameter("top_margin", _topMargin);
        _landVectorMat.SetShaderParameter("hovered_id", -1);
        _landVectorMat.SetShaderParameter("selected_id", -1);

        return true;
    }

    private void BuildCompassRoses()
    {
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

    /// <summary>
    /// 1. Tüm kıtaları ve 737 vilayeti TEK sonsuz çözünürlüklü GPU ArrayMesh'te üçgenler (1 Draw Call).
    /// 2. Tüm kıyı, devlet ve vilayet sınırlarını 2 GPU Vektör Şerit Mesh'inde birleştirir (2 Draw Call).
    /// 3. MSDF tipografi + akıllı başkent/şehir etiketlerini kurar.
    /// </summary>
    private void BuildVectorLandBordersAndLabels()
    {
        const string path = "res://assets/map/world_1792_provinces.json";
        if (!Godot.FileAccess.FileExists(path))
            return;

        // --- A. SONSUZ ÇÖZÜNÜRLÜKLÜ VEKTÖR KARA & VİLAYET MESH'İ (1 DRAW CALL) ---
        var landVerts = new List<Vector2>(262144);
        var landUvs   = new List<Vector2>(262144);

        // A1. Sahipsiz kıta toprakları (ID = 1)
        const string basePath = "res://assets/map/base_land_vector.json";
        if (Godot.FileAccess.FileExists(basePath))
        {
            string bJson = Godot.FileAccess.GetFileAsString(basePath);
            using var bDoc = JsonDocument.Parse(bJson);
            foreach (var ring in bDoc.RootElement.GetProperty("rings").EnumerateArray())
            {
                int len = ring.GetArrayLength();
                if (len < 3) continue;
                var pts = new Vector2[len];
                int k = 0;
                foreach (var pt in ring.EnumerateArray())
                    pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                AppendTriangulatedRing(pts, 1, landVerts, landUvs);
            }
        }

        string json = Godot.FileAccess.GetFileAsString(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // A2. Tüm 737 vilayet (ID = 2..738) — tam vektör keskinliğinde!
        int pid = 2;
        foreach (var p in root.GetProperty("provinces").EnumerateArray())
        {
            var rings = new List<Vector2[]>();
            foreach (var ring in p.GetProperty("rings").EnumerateArray())
            {
                int len = ring.GetArrayLength();
                if (len < 3) continue;
                var pts = new Vector2[len];
                int k = 0;
                foreach (var pt in ring.EnumerateArray())
                    pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                rings.Add(pts);
                AppendTriangulatedRing(pts, pid, landVerts, landUvs);
            }
            _provRingsById[pid] = rings;
            pid++;
        }

        if (landVerts.Count >= 3 && _landVectorMat != null)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = landVerts.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]  = landUvs.ToArray();

            var landMesh = new ArrayMesh();
            landMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

            _vectorLandLayer.AddChild(new MeshInstance2D
            {
                Name = "AllProvincesVectorMesh",
                Mesh = landMesh,
                Material = _landVectorMat
            });
        }

        // --- B. JİLET GİBİ VEKTÖR SINIR ŞERİTLERİ (2 DRAW CALL: İÇ VİLAYET + KIYI/DEVLET) ---
        var ribbonShader = GD.Load<Shader>("res://shaders/border_ribbon.gdshader");

        // B1. İç vilayet sınırları (zoom'a göre yumuşakça belirir)
        var pVerts = new List<Vector2>(65536);
        var pUvs   = new List<Vector2>(65536);
        var pCols  = new List<Color>(65536);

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

                AppendRibbonPolyline(pts, false, 0.78f, 0.22f, 1.0f, pVerts, pUvs, pCols);
                AppendRibbonPolyline(pts, false, 0.36f, 0.42f, 0.0f, pVerts, pUvs, pCols);
            }
        }

        if (pVerts.Count >= 3)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = pVerts.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]  = pUvs.ToArray();
            arrays[(int)Mesh.ArrayType.Color]  = pCols.ToArray();

            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

            _provBorderMat = new ShaderMaterial { Shader = ribbonShader };
            _provBorderMat.SetShaderParameter("width_scale", 1.0f);
            _provBorderMat.SetShaderParameter("opacity_scale", 1.0f);

            _vectorBorderLayer.AddChild(new MeshInstance2D
            {
                Name = "InternalBordersMesh",
                Mesh = mesh,
                Material = _provBorderMat
            });
        }

        // B2. Kıyı çizgisi + Devlet sınırları (major / minor)
        var mVerts = new List<Vector2>(131072);
        var mUvs   = new List<Vector2>(131072);
        var mCols  = new List<Color>(131072);

        const string coastPath = "res://assets/map/coast_rings_1792.json";
        if (Godot.FileAccess.FileExists(coastPath))
        {
            string cJson = Godot.FileAccess.GetFileAsString(coastPath);
            using var cDoc = JsonDocument.Parse(cJson);
            if (cDoc.RootElement.TryGetProperty("coastLines", out var coastLines))
            {
                foreach (var ring in coastLines.EnumerateArray())
                {
                    int len = ring.GetArrayLength();
                    if (len < 3) continue;
                    var pts = new Vector2[len];
                    int k = 0;
                    foreach (var pt in ring.EnumerateArray())
                        pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                    AppendRibbonPolyline(pts, true, 0.56f, 0.74f, 0.0f, mVerts, mUvs, mCols);
                }
            }
        }

        if (root.TryGetProperty("countryBorders", out var countryBorders))
        {
            foreach (var cb in countryBorders.EnumerateArray())
            {
                bool major = cb.GetProperty("major").GetBoolean();
                var ring = cb.GetProperty("ring");
                int len = ring.GetArrayLength();
                if (len < 3) continue;

                var pts = new Vector2[len];
                int k = 0;
                foreach (var pt in ring.EnumerateArray())
                    pts[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

                if (major)
                {
                    AppendRibbonPolyline(pts, true, 2.00f, 0.16f, 0.0f, mVerts, mUvs, mCols);
                    AppendRibbonPolyline(pts, true, 0.86f, 0.88f, 0.0f, mVerts, mUvs, mCols);
                }
                else
                {
                    AppendRibbonPolyline(pts, true, 1.12f, 0.10f, 0.0f, mVerts, mUvs, mCols);
                    AppendRibbonPolyline(pts, true, 0.52f, 0.74f, 0.0f, mVerts, mUvs, mCols);
                }
            }
        }

        if (mVerts.Count >= 3)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = mVerts.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]  = mUvs.ToArray();
            arrays[(int)Mesh.ArrayType.Color]  = mCols.ToArray();

            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

            _mainBorderMat = new ShaderMaterial { Shader = ribbonShader };
            _mainBorderMat.SetShaderParameter("width_scale", 1.0f);
            _mainBorderMat.SetShaderParameter("opacity_scale", 1.0f);

            _vectorBorderLayer.AddChild(new MeshInstance2D
            {
                Name = "CountryAndCoastBordersMesh",
                Mesh = mesh,
                Material = _mainBorderMat
            });
        }

        // --- C. YÜKSEK KESKİNLİKLİ MSDF TİPOGRAFİ VE ŞEHİR İŞARETÇİLERİ ---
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

        _cityLabels.Sort((a, b) => b.IsCapital.CompareTo(a.IsCapital));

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

    private static void AppendTriangulatedRing(
        Vector2[] rawPts,
        int provId,
        List<Vector2> outVerts,
        List<Vector2> outUvs)
    {
        var clean = new List<Vector2>(rawPts.Length);
        for (int i = 0; i < rawPts.Length; i++)
        {
            if (clean.Count == 0 || clean[^1].DistanceSquaredTo(rawPts[i]) > 1e-4f)
                clean.Add(rawPts[i]);
        }
        if (clean.Count >= 2 && clean[0].DistanceSquaredTo(clean[^1]) < 1e-4f)
            clean.RemoveAt(clean.Count - 1);

        if (clean.Count < 3) return;

        Vector2[] pts = clean.ToArray();
        int[] tris = Geometry2D.TriangulatePolygon(pts);
        if (tris == null || tris.Length < 3) return;

        var idUv = new Vector2(provId, 0f);
        for (int i = 0; i < tris.Length; i++)
        {
            outVerts.Add(pts[tris[i]]);
            outUvs.Add(idUv);
        }
    }

    private static void AppendRibbonPolyline(
        Vector2[] rawPts,
        bool closed,
        float halfWidth,
        float alpha,
        float tint,
        List<Vector2> verts,
        List<Vector2> uvs,
        List<Color> cols)
    {
        int n = rawPts.Length;
        if (n < (closed ? 3 : 2)) return;

        var pts = new List<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            if (pts.Count == 0 || pts[^1].DistanceSquaredTo(rawPts[i]) > 1e-4f)
                pts.Add(rawPts[i]);
        }
        if (closed && pts.Count >= 2 && pts[0].DistanceSquaredTo(pts[^1]) < 1e-4f)
            pts.RemoveAt(pts.Count - 1);

        int count = pts.Count;
        if (count < (closed ? 3 : 2)) return;

        var miters = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            bool hasPrev = closed || i > 0;
            bool hasNext = closed || i < count - 1;

            Vector2 n0 = Vector2.Zero;
            Vector2 n1 = Vector2.Zero;

            if (hasPrev)
            {
                Vector2 d0 = (pts[i] - pts[(i - 1 + count) % count]).Normalized();
                n0 = new Vector2(-d0.Y, d0.X);
            }
            if (hasNext)
            {
                Vector2 d1 = (pts[(i + 1) % count] - pts[i]).Normalized();
                n1 = new Vector2(-d1.Y, d1.X);
            }

            Vector2 m;
            if (hasPrev && hasNext)
            {
                Vector2 sum = n0 + n1;
                if (sum.LengthSquared() < 1e-4f)
                {
                    m = n0;
                }
                else
                {
                    m = sum.Normalized();
                    float denom = Mathf.Max(m.Dot(n0), 0.45f);
                    m *= Mathf.Min(1.0f / denom, 1.85f);
                }
            }
            else
            {
                m = hasNext ? n1 : n0;
            }

            miters[i] = m * halfWidth;
        }

        Color colLeft  = new Color(0f, alpha, tint, 1f);
        Color colRight = new Color(1f, alpha, tint, 1f);

        int segCount = closed ? count : count - 1;
        for (int i = 0; i < segCount; i++)
        {
            int j = (i + 1) % count;
            Vector2 p0 = pts[i];
            Vector2 p1 = pts[j];
            Vector2 m0 = miters[i];
            Vector2 m1 = miters[j];

            verts.Add(p0); uvs.Add(m0);  cols.Add(colLeft);
            verts.Add(p0); uvs.Add(-m0); cols.Add(colRight);
            verts.Add(p1); uvs.Add(m1);  cols.Add(colLeft);

            verts.Add(p0); uvs.Add(-m0); cols.Add(colRight);
            verts.Add(p1); uvs.Add(-m1); cols.Add(colRight);
            verts.Add(p1); uvs.Add(m1);  cols.Add(colLeft);
        }
    }

    private static void AppendOpenRibbonTriangles(
        Vector2[] pts,
        float halfWidth,
        Color col,
        List<Vector2> verts,
        List<Color> cols)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector2 p0 = pts[i];
            Vector2 p1 = pts[i + 1];
            Vector2 d = p1 - p0;
            float lenSq = d.LengthSquared();
            if (lenSq < 1e-4f) continue;

            float invLen = 1.0f / Mathf.Sqrt(lenSq);
            Vector2 normal = new Vector2(-d.Y * invLen, d.X * invLen) * halfWidth;

            Vector2 a = p0 + normal;
            Vector2 b = p0 - normal;
            Vector2 c = p1 + normal;
            Vector2 e = p1 - normal;

            verts.Add(a); verts.Add(b); verts.Add(c);
            verts.Add(b); verts.Add(e); verts.Add(c);

            for (int k = 0; k < 6; k++)
                cols.Add(col);
        }
    }

    private void BuildMountains()
    {
        const string mPath = "res://assets/map/mountains_1792.json";
        if (!Godot.FileAccess.FileExists(mPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(mPath);
        using var doc = JsonDocument.Parse(json);

        var spines = new List<(Vector2[] Pts, float Scale)>();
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
                spines.Add((pts, scale));
            }
        }

        var container = new Node2D { Name = "MountainsBaked" };
        _mountainContainer = container;

        var triVerts = new List<Vector2>(32768);
        var triCols = new List<Color>(32768);
        var linePts = new List<Vector2>(16384);
        var lineCols = new List<Color>(8192);

        var litWide = new Color(0.975f, 0.945f, 0.875f, 0.048f);
        var shWide  = new Color(0.16f, 0.11f, 0.065f, 0.045f);
        var shCore  = new Color(0.14f, 0.095f, 0.055f, 0.055f);

        foreach (var (pts, scale) in spines)
        {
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
            AppendOpenRibbonTriangles(litPts, 7.5f * scale, litWide, triVerts, triCols);
            AppendOpenRibbonTriangles(shPts1, 9.5f * scale, shWide, triVerts, triCols);
            AppendOpenRibbonTriangles(shPts2, 4.2f * scale, shCore, triVerts, triCols);
        }

        var mounds = new List<(Vector2 BaseCenter, float HalfWidth, float Height, float PeakSkew, float Scale)>(2048);
        int spineIdx = 0;
        foreach (var (pts, scale) in spines)
        {
            spineIdx++;
            float[] cum = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++)
                cum[i] = cum[i - 1] + pts[i - 1].DistanceTo(pts[i]);

            float totalLen = cum[^1];
            if (totalLen < 6f) continue;

            float spacing = Mathf.Max(10.5f, 13.0f * scale);
            int count = Mathf.Max(2, (int)(totalLen / spacing));

            for (int s = 0; s <= count; s++)
            {
                float u = (float)s / count;
                float dist = Mathf.Clamp(u * totalLen, 0f, totalLen);
                SampleSpinePoint(pts, cum, dist, out Vector2 pos, out Vector2 tan);
                Vector2 norm = new Vector2(-tan.Y, tan.X);

                float taper = 0.44f + 0.56f * Mathf.Sin(u * Mathf.Pi);
                float h1 = Hash01(spineIdx * 997 + s * 41);
                float h2 = Hash01(spineIdx * 541 + s * 23);
                float h3 = Hash01(spineIdx * 313 + s * 67);

                float latJitter = (h1 - 0.5f) * 6.0f * scale;
                float hw = (7.4f + h2 * 4.0f) * scale * taper;
                float hh = (4.8f + h3 * 3.3f) * scale * taper;
                mounds.Add((pos + norm * latJitter + new Vector2(0f, hh * 0.30f), hw, hh, (h2 - 0.5f) * 0.24f, scale));

                if (s > 0 && s < count && h1 > 0.48f)
                {
                    float sideSign = (s % 2 == 0) ? 1f : -1f;
                    float sideOff = sideSign * (5.2f + h3 * 4.2f) * scale * taper;
                    float subHw = hw * 0.72f;
                    float subHh = hh * 0.64f;
                    mounds.Add((pos + norm * sideOff + new Vector2(0f, subHh * 0.30f), subHw, subHh, (h1 - 0.5f) * 0.26f, scale * 0.82f));
                }
            }
        }

        mounds.Sort((a, b) => a.BaseCenter.Y.CompareTo(b.BaseCenter.Y));

        var litSlopeCol  = new Color(0.975f, 0.942f, 0.865f, 0.16f);
        var shadSlopeCol = new Color(0.17f, 0.115f, 0.068f, 0.17f);
        var ridgeInkLit  = new Color(0.20f, 0.140f, 0.085f, 0.16f);
        var ridgeInkShad = new Color(0.15f, 0.100f, 0.058f, 0.23f);
        var slopeStroke  = new Color(0.16f, 0.105f, 0.060f, 0.14f);

        foreach (var m in mounds)
        {
            Vector2 c = m.BaseCenter;
            float hw = m.HalfWidth;
            float hh = m.Height;

            Vector2 leftBase  = c + new Vector2(-hw, 0f);
            Vector2 rightBase = c + new Vector2(hw, 0f);
            Vector2 peak      = c + new Vector2(hw * m.PeakSkew, -hh);
            Vector2 leftMid   = leftBase.Lerp(peak, 0.52f) + new Vector2(-hw * 0.02f, hh * 0.05f);
            Vector2 rightMid  = peak.Lerp(rightBase, 0.48f) + new Vector2(hw * 0.03f, hh * 0.04f);
            Vector2 ridgeBase = c + new Vector2(hw * (m.PeakSkew - 0.14f), hh * 0.05f);

            triVerts.Add(leftBase); triVerts.Add(leftMid);   triVerts.Add(ridgeBase);
            triVerts.Add(leftMid);  triVerts.Add(peak);      triVerts.Add(ridgeBase);
            for (int k = 0; k < 6; k++) triCols.Add(litSlopeCol);

            triVerts.Add(ridgeBase); triVerts.Add(peak);     triVerts.Add(rightMid);
            triVerts.Add(ridgeBase); triVerts.Add(rightMid); triVerts.Add(rightBase);
            for (int k = 0; k < 6; k++) triCols.Add(shadSlopeCol);

            linePts.Add(leftBase); linePts.Add(leftMid);   lineCols.Add(ridgeInkLit);
            linePts.Add(leftMid);  linePts.Add(peak);      lineCols.Add(ridgeInkLit);
            linePts.Add(peak);     linePts.Add(rightMid);  lineCols.Add(ridgeInkShad);
            linePts.Add(rightMid); linePts.Add(rightBase); lineCols.Add(ridgeInkShad);
            linePts.Add(peak.Lerp(rightMid, 0.45f));
            linePts.Add(ridgeBase.Lerp(rightBase, 0.45f));
            lineCols.Add(slopeStroke);
        }

        if (triVerts.Count >= 3)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = triVerts.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = triCols.ToArray();

            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            container.AddChild(new MeshInstance2D { Mesh = mesh });
        }

        if (linePts.Count >= 2)
        {
            container.AddChild(new BatchedMountainLinesNode
            {
                Points = linePts.ToArray(),
                Colors = lineCols.ToArray()
            });
        }

        _reliefLayer.AddChild(container);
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
                RoundPrecision = 3,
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
                RoundPrecision = 3,
                Antialiased = true
            };
            _riverLayer.AddChild(halo);
            _riverLayer.AddChild(line);
            _riverLines.Add((halo, line, tier));
        }
    }

    private void BuildVignette()
    {
        _vignetteLayer = new CanvasLayer { Layer = 2 };
        var vigShader = GD.Load<Shader>("res://shaders/paper_vignette.gdshader");
        var vigMat = new ShaderMaterial { Shader = vigShader };
        vigMat.SetShaderParameter("intensity", 0.23f);
        vigMat.SetShaderParameter("softness", 0.62f);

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
            if (_hoveredProvId >= 0)
            {
                _hoveredProvId = -1;
                _landVectorMat?.SetShaderParameter("hovered_id", -1);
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
        float borderScale = Mathf.Clamp(1.0f / Mathf.Pow(z, 0.88f), 0.22f, 1.60f);
        _mainBorderMat?.SetShaderParameter("width_scale", borderScale);

        if (_provBorderMat != null)
        {
            _provBorderMat.SetShaderParameter("width_scale", borderScale);
            float provOp = Mathf.Clamp((z - 0.55f) / 0.50f, 0.15f, 1.0f);
            _provBorderMat.SetShaderParameter("opacity_scale", provOp);
        }

        _selectionOutlineNode.SetZoom(z);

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

        float lblScale = Mathf.Clamp(1.0f / Mathf.Pow(z, 0.48f), 0.28f, 0.96f) * 0.25f;
        float padWorld = 3.5f / z;

        foreach (var entry in _cityLabels)
        {
            if (!entry.IsCapital) continue;
            PlaceCityLabelSmart(entry, z >= 0.90f, z, mScale, lblScale, padWorld, occupiedRects);
        }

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

        foreach (var entry in _cityLabels)
        {
            if (entry.IsCapital) continue;
            PlaceCityLabelSmart(entry, z >= 1.38f, z, mScale, lblScale, padWorld, occupiedRects);
        }

        if (_mountainContainer != null)
        {
            float mAlpha = z <= 1.65f
                ? 0.88f
                : Mathf.Clamp(0.88f - (z - 1.65f) * 0.38f, 0.28f, 0.88f);
            _mountainContainer.Modulate = new Color(1f, 1f, 1f, mAlpha);
            _mountainContainer.Visible = mAlpha > 0.01f;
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

    private void RefreshSelectionOutlines()
    {
        _selectionOutlineNode.ClearRings();

        if (_hoveredProvId >= 2 && _hoveredProvId != _selectedProvId && _provRingsById.TryGetValue(_hoveredProvId, out var hRings))
        {
            foreach (var r in hRings)
                _selectionOutlineNode.AddHoverRing(r);
        }

        if (_selectedProvId >= 2 && _provRingsById.TryGetValue(_selectedProvId, out var sRings))
        {
            foreach (var r in sRings)
                _selectionOutlineNode.AddSelectedRing(r);
        }

        _selectionOutlineNode.QueueRedraw();
    }

    private void UpdateHover(Vector2 mp)
    {
        int id = SampleProvinceIdAt(mp);
        int foundId = (id >= 2 && _provById.ContainsKey(id)) ? id : -1;

        if (foundId != _hoveredProvId)
        {
            _hoveredProvId = foundId;
            if (foundId >= 2 && _provById.TryGetValue(foundId, out var meta))
            {
                _hoveredCountry = meta.Country;
                _hoveredName = meta.Name;
                _hoveredCap = meta.Capital;
            }
            else
            {
                _hoveredCountry = "";
                _hoveredName = "";
                _hoveredCap = "";
            }

            _landVectorMat?.SetShaderParameter("hovered_id", _hoveredProvId);
            RefreshSelectionOutlines();
            UpdateStatusBar();
        }
    }

    private void UpdateStatusBar()
    {
        if (_hoveredProvId >= 2)
        {
            if (!string.IsNullOrEmpty(_hoveredCap))
                _statusLabel.Text = $"{_hoveredCountry}  •  {_hoveredName} ({_hoveredCap})  |  Yakınlaştırma: {_camera.Zoom.X:F2}x  |  1792 Vektör GPU Atlas";
            else
                _statusLabel.Text = $"{_hoveredCountry}  |  Yakınlaştırma: {_camera.Zoom.X:F2}x  |  1792 Vektör GPU Atlas";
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
            _selectedProvId = _hoveredProvId;
            _landVectorMat?.SetShaderParameter("selected_id", _selectedProvId);
            RefreshSelectionOutlines();
        }
    }
}

/// <summary>
/// Üzerine gelinen ve seçilen vilayetler için jilet gibi vektör altın gravür seçim çerçevesi.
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
        float wHover = Mathf.Clamp(1.30f / _zoom, 0.35f, 2.1f);
        float wSelOuter = Mathf.Clamp(3.00f / _zoom, 0.78f, 4.4f);
        float wSelInner = Mathf.Clamp(1.50f / _zoom, 0.42f, 2.3f);

        var hoverCol = new Color(0.96f, 0.90f, 0.72f, 0.65f);
        var selGlow = new Color(0.16f, 0.11f, 0.06f, 0.52f);
        var selGold = new Color(0.92f, 0.76f, 0.38f, 0.96f);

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
/// Tüm dağ sırt çizgilerini TEK DrawMultilineColors çağrısıyla çizer (sıfır FPS kaybı).
/// </summary>
public partial class BatchedMountainLinesNode : Node2D
{
    public Vector2[] Points = Array.Empty<Vector2>();
    public Color[] Colors = Array.Empty<Color>();

    public override void _Draw()
    {
        if (Points.Length >= 2 && Colors.Length == Points.Length / 2)
            DrawMultilineColors(Points, Colors, 0.55f);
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
/// Gerçek Font kerning/glyph aralığıyla eğimli/kavisli (spline) kartografik metin çizici.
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
    public Color HaloColor = new(0.968f, 0.935f, 0.858f, 0.62f);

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
