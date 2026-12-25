using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Grand Strategy 1792 — Faz 2 Tam Kartografik GPU Harita Motoru:
/// - Sonsuz çözünürlüklü Vektör GPU Kara + 3x Yatay Dünya Sarmalama (180° Pasifik kesintisiz).
/// - Gerçek zamanlı Fiziki Arazi (Heightmap + NW Hillshading + Biyom Atlası) & yakınlaştıkça beliren kabartma.
/// - Küçük ada/yarımada SDF koyulaşma düzeltmesi.
/// - 28 kavisli italik deniz & okyanus ismi + vilayet/eyalet isim hiyerarşisi + geliştirilmiş koyu zemin okunabilirliği.
/// - 5 Canlı Harita Modu (Siyasi, Fiziki/Arazi, Diplomatik, Ekonomi, Din/Kültür) + Viktorya tarzı arayüz & lejant.
/// - Tıklanan vilayetin tüm ülkesini vurgulama + sol tarafta Vilayet/Devlet Bilgi Paneli.
/// </summary>
public partial class VectorMapController : Node2D
{
    private const string MapAssetPath      = "res://assets/map/world_1792_provinces.json";
    private const string BaseLandAssetPath = "res://assets/map/base_land_vector.json";
    private const string RiversAssetPath   = "res://assets/map/rivers_1792.json";
    private const string MtnAssetPath      = "res://assets/map/mountains_1792.json";
    private const string GpuIdMapPath      = "res://assets/map/gpu/province_id_map.png";
    private const string GpuSdfAtlasPath   = "res://assets/map/gpu/map_sdf_atlas.png";
    private const string GpuTerrainPath    = "res://assets/map/gpu/terrain_atlas.png";
    private const string GpuMetaPath       = "res://assets/map/gpu/gpu_map_meta.json";

    public enum MapMode
    {
        Political = 0,
        Terrain = 1,
        Diplomatic = 2,
        Economy = 3,
        CultureReligion = 4,
    }

    private enum DipRelation
    {
        Self,
        Ally,
        Rival,
        Neutral,
    }

    private sealed class ProvinceMeta
    {
        public int ProvId;
        public int CountryId;
        public string Country = "";
        public string Name = "";
        public string Capital = "";
        public Color PoliticalColor;
        public bool IsMajor;
        public Vector2 LabelAnchor;
        public float LabelArea;
        public float LabelSpan;
        public List<Vector2[]> Rings = new();

        // 1792 tematik & simülasyon verileri
        public string TerrainLabel = "Ova / Tarım Arazisi";
        public string ReligionSphere = "Diğer";
        public Color ReligionColor = new(0.66f, 0.64f, 0.56f);
        public int EconomyScore = 40;
        public int EstimatedPopK = 220;
    }

    private sealed class CountryInfo
    {
        public int CountryId;
        public string Name = "";
        public Color Color;
        public bool IsMajor;
        public int ProvinceCount;
        public int TotalPopK;
        public int AvgEconomy;
        public Vector2 Center;
        public string CapitalCity = "";
        public List<Vector2[]> BorderRings = new();
    }

    private sealed class CityLabelEntry
    {
        public string City = "";
        public string Country = "";
        public Vector2 Anchor;
        public bool IsCountryCapital;
        public bool IsMajorCountry;
        public int Priority;
        public Label LabelNode = null!;
        public CartographicMarker Marker = null!;
    }

    private sealed class CountryLabelEntry
    {
        public string Text = "";
        public Vector2 Anchor;
        public bool IsMajor;
        public Label? FlatLabel;
        public CurvedAtlasLabel? CurvedLabel;
        public float BaseFontSize;
        public float SpineLength;
        public float SpineCenterX;
        public Vector2 LabelSize;
    }

    private sealed class SeaLabelEntry
    {
        public CurvedAtlasLabel CurvedLabel = null!;
        public float SpineCenterX;
        public int Tier; // 1 = Okyanus, 2 = Büyük Deniz, 3 = İç Deniz / Körfez
    }

    private sealed class ProvinceLabelEntry
    {
        public int ProvId;
        public string Text = "";
        public Vector2 Anchor;
        public float Area;
        public float Span;
        public Label LabelNode = null!;
    }

    private sealed class CompassEntry
    {
        public CompassRoseNode Node = null!;
        public Vector2 BasePos;
    }

    private MapCamera _camera = null!;
    private Label _statusLabel = null!;

    // Katmanlar
    private Node2D _oceanLayer = null!;
    private Node2D _nauticalOverlayLayer = null!;
    private Node2D _vectorLandLayer = null!;
    private Node2D _reliefLayer = null!;
    private Node2D _riverLayer = null!;
    private Node2D _vectorBorderLayer = null!;
    private Node2D _selectionOutlineLayer = null!;
    private Node2D _cityLayer = null!;
    private Node2D _labelLayer = null!;

    // GPU kaynakları
    private Image _idMapImage = null!;
    private Image? _terrainImage;
    private Image _countryLutImage = null!;
    private ImageTexture _countryLutTexture = null!;
    private ShaderMaterial _oceanMaterial = null!;
    private ShaderMaterial _landMaterial = null!;
    private ShaderMaterial _countryBorderMat = null!;
    private ShaderMaterial _internalBorderMat = null!;
    private ShaderMaterial _majorRiverMat = null!;
    private ShaderMaterial _minorRiverMat = null!;
    private ProvinceOutlineNode _outlineNode = null!;

    private readonly Dictionary<int, ProvinceMeta> _provincesById = new();
    private readonly Dictionary<string, CountryInfo> _countriesByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, CountryInfo> _countriesById = new();
    private readonly List<CityLabelEntry> _cityEntries = new();
    private readonly List<CountryLabelEntry> _countryLabelEntries = new();
    private readonly List<SeaLabelEntry> _seaLabelEntries = new();
    private readonly List<ProvinceLabelEntry> _provinceLabelEntries = new();
    private readonly List<CompassEntry> _compassEntries = new();
    private readonly List<BatchedMountainLinesNode> _mountainNodes = new();
    private readonly Dictionary<string, float> _countryColorLuma = new(StringComparer.OrdinalIgnoreCase);

    private Font _serifFont = null!;
    private Font _serifBoldFont = null!;
    private Font _seaItalicFont = null!;
    private float _worldW = 8000f;
    private float _worldH = 5000f;
    private float _topMargin = 280f;
    private int _idTexW = 4096;
    private int _idTexH = 2703;

    private MapMode _currentMapMode = MapMode.Political;
    private int _hoveredId = -1;
    private int _selectedId = -1;
    private int _selectedCountryId = -1;
    private float _lastZoom = -1f;
    private float _lastWrapCamX = float.NaN;
    private float _timeSec = 0f;
    private bool _terrainAtlasLoaded;

    // Faz 2 Viktorya HUD elemanları
    private CanvasLayer _uiLayer = null!;
    private PanelContainer _infoCard = null!;
    private ColorRect _infoCrestSwatch = null!;
    private Label _infoCountryTitle = null!;
    private Label _infoProvinceSub = null!;
    private Label _infoCapitalVal = null!;
    private Label _infoProvCountVal = null!;
    private Label _infoTerrainVal = null!;
    private Label _infoReligionVal = null!;
    private Label _infoPopVal = null!;
    private Label _infoEconVal = null!;
    private ProgressBar _infoEconBar = null!;
    private Label _infoDipSummary = null!;
    private PanelContainer _legendPanel = null!;
    private HBoxContainer _legendRow = null!;
    private readonly Dictionary<MapMode, Button> _modeButtons = new();

    private static readonly Color InkDark = new(0.115f, 0.082f, 0.052f, 0.96f);
    private static readonly Color LightInk = new(0.975f, 0.945f, 0.875f, 0.97f);
    private static readonly Color ParchmentHalo = new(0.955f, 0.922f, 0.838f, 0.72f);
    private static readonly Color DarkHalo = new(0.085f, 0.062f, 0.044f, 0.84f);

    // 1792 Tarihsel Diplomatik İlişkiler (anahtar kelime eşleştirmeli)
    private static readonly (string A, string B, DipRelation Rel)[] HistoricalRelations1792 =
    {
        ("osman", "rus", DipRelation.Rival),
        ("osman", "avustur", DipRelation.Rival),
        ("osman", "kutsal roma", DipRelation.Rival),
        ("osman", "iran", DipRelation.Rival),
        ("osman", "kaçar", DipRelation.Rival),
        ("osman", "isveç", DipRelation.Ally),
        ("osman", "frans", DipRelation.Ally),
        ("osman", "lehistan", DipRelation.Ally),
        ("osman", "fas", DipRelation.Ally),

        ("frans", "avustur", DipRelation.Rival),
        ("frans", "kutsal roma", DipRelation.Rival),
        ("frans", "prusya", DipRelation.Rival),
        ("frans", "britanya", DipRelation.Rival),
        ("frans", "ispanya", DipRelation.Rival),
        ("frans", "sardinya", DipRelation.Rival),
        ("frans", "amerika", DipRelation.Ally),

        ("avustur", "prusya", DipRelation.Ally),
        ("avustur", "rus", DipRelation.Ally),
        ("avustur", "britanya", DipRelation.Ally),
        ("avustur", "sardinya", DipRelation.Ally),

        ("britanya", "portekiz", DipRelation.Ally),
        ("britanya", "hollanda", DipRelation.Ally),
        ("britanya", "prusya", DipRelation.Ally),
        ("britanya", "ispanya", DipRelation.Rival),
        ("britanya", "amerika", DipRelation.Rival),

        ("rus", "isveç", DipRelation.Rival),
        ("rus", "lehistan", DipRelation.Rival),
        ("rus", "danimarka", DipRelation.Ally),
        ("rus", "iran", DipRelation.Rival),

        ("ispanya", "portekiz", DipRelation.Rival),
        ("çin", "qing", DipRelation.Ally),
        ("qing", "rus", DipRelation.Rival),
    };

    public override void _Ready()
    {
        _camera = GetNode<MapCamera>("MapCamera");
        _statusLabel = GetNode<Label>("HUD/InfoPanel/StatusLabel");

        LoadFonts();
        CreateLayers();
        BuildGpuVectorMap();
        BuildPhase2Hud();
        ApplyMapMode(MapMode.Political);

        _camera.SetWorldBounds(_worldW, _worldH, _topMargin);
        _camera.Position = new Vector2(_worldW * 0.585f, _worldH * 0.345f);
        _camera.Zoom = new Vector2(1.06f, 1.06f);
        _camera.ClampToBounds();

        UpdateVisualsForZoom(force: true);
        UpdateStatusLabel();
    }

    private void LoadFonts()
    {
        var baseSerif = new SystemFont
        {
            FontNames = new[] { "Georgia", "Palatino Linotype", "Book Antiqua", "Garamond", "Times New Roman", "Serif" },
            FontWeight = 500,
            Antialiasing = TextServer.FontAntialiasing.Gray,
            MultichannelSignedDistanceField = true,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
        };
        var boldSerif = new SystemFont
        {
            FontNames = new[] { "Georgia", "Palatino Linotype", "Book Antiqua", "Garamond", "Times New Roman", "Serif" },
            FontWeight = 700,
            Antialiasing = TextServer.FontAntialiasing.Gray,
            MultichannelSignedDistanceField = true,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
        };
        var italicSerif = new SystemFont
        {
            FontNames = new[] { "Georgia", "Palatino Linotype", "Book Antiqua", "Garamond", "Times New Roman", "Serif" },
            FontWeight = 500,
            FontItalic = true,
            Antialiasing = TextServer.FontAntialiasing.Gray,
            MultichannelSignedDistanceField = true,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
        };
        _serifFont = baseSerif;
        _serifBoldFont = boldSerif;
        _seaItalicFont = italicSerif;
    }

    private void CreateLayers()
    {
        _oceanLayer            = new Node2D { Name = "OceanLayer", ZIndex = -30 };
        _nauticalOverlayLayer  = new Node2D { Name = "NauticalOverlayLayer", ZIndex = -24 };
        _vectorLandLayer       = new Node2D { Name = "VectorLandLayer", ZIndex = -20 };
        _reliefLayer           = new Node2D { Name = "ReliefLayer", ZIndex = -12 };
        _riverLayer            = new Node2D { Name = "RiverLayer", ZIndex = -10 };
        _vectorBorderLayer     = new Node2D { Name = "VectorBorderLayer", ZIndex = -4 };
        _selectionOutlineLayer = new Node2D { Name = "SelectionOutlineLayer", ZIndex = 4 };
        _cityLayer             = new Node2D { Name = "CityLayer", ZIndex = 12 };
        _labelLayer            = new Node2D { Name = "LabelLayer", ZIndex = 18 };

        AddChild(_oceanLayer);
        AddChild(_nauticalOverlayLayer);
        AddChild(_vectorLandLayer);
        AddChild(_reliefLayer);
        AddChild(_riverLayer);
        AddChild(_vectorBorderLayer);
        AddChild(_selectionOutlineLayer);
        AddChild(_cityLayer);
        AddChild(_labelLayer);

        BuildVignetteOverlay();
    }

    private void BuildVignetteOverlay()
    {
        var canvas = new CanvasLayer { Name = "VignetteLayer", Layer = 2 };
        var rect = new ColorRect
        {
            Name = "AtlasVignette",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = Colors.White,
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;
void fragment() {
    vec2 d = UV - vec2(0.5);
    float r = length(d * vec2(1.12, 1.0));
    float vig = smoothstep(0.45, 0.86, r);
    COLOR = vec4(0.11, 0.08, 0.05, vig * 0.24);
}"
        };
        rect.Material = new ShaderMaterial { Shader = shader };
        canvas.AddChild(rect);
        AddChild(canvas);
    }

    /// <summary>
    /// Tek ArrayMesh kaynağını 0 ekstra VRAM ile -W, 0, +W konumlarında 3 kez örnekler (180° yatay sarmalama).
    /// </summary>
    private void AddMirroredMeshInstance(Node2D parent, string baseName, ArrayMesh mesh, ShaderMaterial mat)
    {
        float[] offsets = { -_worldW, 0f, _worldW };
        for (int i = 0; i < offsets.Length; i++)
        {
            var mi = new MeshInstance2D
            {
                Name = i == 1 ? baseName : $"{baseName}_Wrap{i}",
                Mesh = mesh,
                Material = mat,
                Position = new Vector2(offsets[i], 0f),
            };
            parent.AddChild(mi);
        }
    }

    private void BuildGpuVectorMap()
    {
        // 1. GPU meta ve dokuları yükle
        if (!FileAccess.FileExists(GpuMetaPath) || !FileAccess.FileExists(GpuIdMapPath) || !FileAccess.FileExists(GpuSdfAtlasPath))
        {
            GD.PushError("[GPU Map] Pişirilmiş atlas dokuları eksik! Önce 'python tools/bake_gpu_map.py' çalıştırın.");
            return;
        }

        using (var mf = FileAccess.Open(GpuMetaPath, FileAccess.ModeFlags.Read))
        using (var mdoc = JsonDocument.Parse(mf.GetAsText()))
        {
            var mroot = mdoc.RootElement;
            _worldW    = mroot.GetProperty("worldWidth").GetSingle();
            _worldH    = mroot.GetProperty("worldHeight").GetSingle();
            _topMargin = mroot.GetProperty("topMargin").GetSingle();
            _idTexW    = mroot.GetProperty("texWidth").GetInt32();
            _idTexH    = mroot.GetProperty("texHeight").GetInt32();
        }

        _idMapImage = LoadRawImage(GpuIdMapPath);
        _idTexW = _idMapImage.GetWidth();
        _idTexH = _idMapImage.GetHeight();

        var sdfImage = LoadRawImage(GpuSdfAtlasPath);
        var sdfTex = ImageTexture.CreateFromImage(sdfImage);
        var grainTex = CreatePaperGrainTexture(256);

        // Fiziki Arazi Atlası (terrain_atlas.png) — yoksa zarif yedek doku oluştur
        ImageTexture terrainTex;
        Vector2 terrainTexel;
        if (FileAccess.FileExists(GpuTerrainPath))
        {
            _terrainImage = LoadRawImage(GpuTerrainPath);
            terrainTex = ImageTexture.CreateFromImage(_terrainImage);
            terrainTexel = new Vector2(1f / _terrainImage.GetWidth(), 1f / _terrainImage.GetHeight());
            _terrainAtlasLoaded = true;
            GD.Print($"[GPU Map] Fiziki arazi atlası yüklendi: {_terrainImage.GetWidth()}x{_terrainImage.GetHeight()}");
        }
        else
        {
            _terrainImage = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
            _terrainImage.Fill(new Color(0.18f, 0.08f, 0.28f, 0.0f));
            terrainTex = ImageTexture.CreateFromImage(_terrainImage);
            terrainTexel = new Vector2(1f / 64f, 1f / 64f);
            _terrainAtlasLoaded = false;
            GD.Print("[GPU Map] terrain_atlas.png bulunamadı (yedek düz arazi aktif). Tam kabartma için 'python tools/bake_terrain_maps.py' çalıştırın.");
        }

        // 2. Okyanus GPU Quad'ı (3x genişlikte yatay sarmalı — 1 Draw Call)
        var oceanShader = ResourceLoader.Load<Shader>("res://shaders/ocean_gpu.gdshader");
        _oceanMaterial = new ShaderMaterial { Shader = oceanShader };
        _oceanMaterial.SetShaderParameter("sdf_atlas_tex", sdfTex);
        _oceanMaterial.SetShaderParameter("grain_tex", grainTex);
        _oceanMaterial.SetShaderParameter("time_sec", 0f);
        _oceanMaterial.SetShaderParameter("wrap_repeats", 3.0f);

        var oceanRect = new ColorRect
        {
            Name = "OceanGpuRect",
            Position = new Vector2(-_worldW, -_topMargin),
            Size = new Vector2(_worldW * 3f, _worldH + _topMargin),
            Color = Colors.White,
            Material = _oceanMaterial,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _oceanLayer.AddChild(oceanRect);

        // 3. Vilayet LUT dokusu (256x16 = 4096 vilayet, 0ms harita modu değişimi)
        _countryLutImage = Image.CreateEmpty(256, 16, false, Image.Format.Rgba8);
        _countryLutImage.Fill(new Color(0.868f, 0.832f, 0.738f, 1f));
        _countryLutTexture = ImageTexture.CreateFromImage(_countryLutImage);

        // 4. Vektör Kara + Fiziki Arazi GPU Shader'ı
        var landShader = ResourceLoader.Load<Shader>("res://shaders/land_vector_gpu.gdshader");
        _landMaterial = new ShaderMaterial { Shader = landShader };
        _landMaterial.SetShaderParameter("sdf_atlas_tex", sdfTex);
        _landMaterial.SetShaderParameter("terrain_atlas_tex", terrainTex);
        _landMaterial.SetShaderParameter("terrain_texel", terrainTexel);
        _landMaterial.SetShaderParameter("country_lut_tex", _countryLutTexture);
        _landMaterial.SetShaderParameter("grain_tex", grainTex);
        _landMaterial.SetShaderParameter("world_size", new Vector2(_worldW, _worldH));
        _landMaterial.SetShaderParameter("top_margin", _topMargin);
        _landMaterial.SetShaderParameter("zoom_level", 1.06f);
        _landMaterial.SetShaderParameter("map_mode", 0);
        _landMaterial.SetShaderParameter("hovered_id", -1);
        _landMaterial.SetShaderParameter("selected_id", -1);
        _landMaterial.SetShaderParameter("selected_country_id", -1);

        // 5. Vektör Kara Mesh + Sınırlar + Etiketler + Vilayet İsimleri
        BuildVectorLandAndBorders();
        BuildVectorRivers();
        BuildMountainRelief();
        BuildCompassRoses();
        BuildSeaAndOceanLabels();

        // 6. Seçili Ülke + Vilayet + Hover Vektör Çerçeve Katmanı (3x sarmalı)
        _outlineNode = new ProvinceOutlineNode
        {
            Name = "ProvinceOutlineNode",
            WorldWidth = _worldW,
        };
        _selectionOutlineLayer.AddChild(_outlineNode);

        GD.Print($"[GPU Map Faz 2] Hazır: {_provincesById.Count} vilayet, {_countriesById.Count} devlet, {_seaLabelEntries.Count} deniz/okyanus etiketi, {_provinceLabelEntries.Count} vilayet etiketi.");
    }

    private void BuildVectorLandAndBorders()
    {
        var landVerts = new List<Vector2>(280_000);
        var landUvs   = new List<Vector2>(280_000); // UV.x = prov_id, UV.y = country_id

        // 5a. Temel sahipsiz kara (base_land_vector.json -> prov_id = 1, country_id = 0)
        if (FileAccess.FileExists(BaseLandAssetPath))
        {
            using var bf = FileAccess.Open(BaseLandAssetPath, FileAccess.ModeFlags.Read);
            using var bdoc = JsonDocument.Parse(bf.GetAsText());
            foreach (var ringEl in bdoc.RootElement.GetProperty("rings").EnumerateArray())
            {
                var pts = ParsePointArray(ringEl);
                AppendTriangulatedRing(pts, provId: 1, countryId: 0, landVerts, landUvs);
            }
        }

        // 5b. 1792 Vilayet Poligonları, Ülke Kimlikleri, Sınırları ve Etiketleri
        using var f = FileAccess.Open(MapAssetPath, FileAccess.ModeFlags.Read);
        using var doc = JsonDocument.Parse(f.GetAsText());
        var root = doc.RootElement;

        var countrySumCenter = new Dictionary<int, Vector2>();
        var countrySumWeight = new Dictionary<int, float>();
        int nextCountryId = 1;

        int provId = 2;
        foreach (var pEl in root.GetProperty("provinces").EnumerateArray())
        {
            string country = pEl.GetProperty("country").GetString() ?? "";
            string name    = pEl.GetProperty("name").GetString() ?? "";
            string capital = pEl.TryGetProperty("capital", out var capEl) ? (capEl.GetString() ?? "") : "";
            string hex     = pEl.GetProperty("color").GetString() ?? "#888888";
            bool isMajor   = pEl.TryGetProperty("major", out var majEl) && majEl.GetBoolean();
            var col = Color.FromHtml(hex);

            if (!_countriesByName.TryGetValue(country, out var cInfo))
            {
                cInfo = new CountryInfo
                {
                    CountryId = nextCountryId++,
                    Name = country,
                    Color = col,
                    IsMajor = isMajor,
                };
                _countriesByName[country] = cInfo;
                _countriesById[cInfo.CountryId] = cInfo;
                countrySumCenter[cInfo.CountryId] = Vector2.Zero;
                countrySumWeight[cInfo.CountryId] = 0f;
            }
            cInfo.ProvinceCount++;
            if (isMajor) cInfo.IsMajor = true;

            if (!_countryColorLuma.ContainsKey(country))
                _countryColorLuma[country] = 0.299f * col.R + 0.587f * col.G + 0.114f * col.B;

            var meta = new ProvinceMeta
            {
                ProvId = provId,
                CountryId = cInfo.CountryId,
                Country = country,
                Name = name,
                Capital = capital,
                PoliticalColor = col,
                IsMajor = isMajor,
            };

            Vector2[]? largestRing = null;
            float largestArea = -1f;

            foreach (var ringEl in pEl.GetProperty("rings").EnumerateArray())
            {
                var pts = ParsePointArray(ringEl);
                if (pts.Length < 3) continue;
                meta.Rings.Add(pts);
                AppendTriangulatedRing(pts, provId, cInfo.CountryId, landVerts, landUvs);

                float area = ComputePolygonArea(pts);
                if (area > largestArea)
                {
                    largestArea = area;
                    largestRing = pts;
                }
            }

            if (largestRing != null && largestRing.Length >= 3)
            {
                meta.LabelAnchor = ComputeInteriorPoint(largestRing, out float span);
                meta.LabelArea = largestArea;
                meta.LabelSpan = span;

                countrySumCenter[cInfo.CountryId] += meta.LabelAnchor * Mathf.Max(largestArea, 1f);
                countrySumWeight[cInfo.CountryId] += Mathf.Max(largestArea, 1f);
            }

            // 1792 tematik & coğrafi verileri doldur (arazi, din/kültür, ekonomi, nüfus)
            PopulateProvinceThematicData(meta);
            cInfo.TotalPopK += meta.EstimatedPopK;

            _provincesById[provId] = meta;
            provId++;
        }

        // Ülke merkezleri & ortalama ekonomi
        foreach (var kv in _countriesById)
        {
            var ci = kv.Value;
            float w = countrySumWeight.GetValueOrDefault(ci.CountryId, 0f);
            if (w > 0f)
                ci.Center = countrySumCenter[ci.CountryId] / w;

            int sumEcon = 0;
            int cnt = 0;
            foreach (var pm in _provincesById.Values)
            {
                if (pm.CountryId == ci.CountryId)
                {
                    sumEcon += pm.EconomyScore;
                    cnt++;
                }
            }
            ci.AvgEconomy = cnt > 0 ? Mathf.RoundToInt((float)sumEcon / cnt) : 40;
        }

        // Vektör kara ArrayMesh'ini oluştur ve 3x sarmala!
        if (landVerts.Count > 0)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = landVerts.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]  = landUvs.ToArray();

            var landMesh = new ArrayMesh();
            landMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            AddMirroredMeshInstance(_vectorLandLayer, "AllProvincesVectorMesh", landMesh, _landMaterial);
        }

        // 5c. GPU Vektör Sınır Şeritleri + Seçili Ülke Sınırlarını Kaydet
        var borderShader = ResourceLoader.Load<Shader>("res://shaders/border_ribbon.gdshader");
        _countryBorderMat = new ShaderMaterial { Shader = borderShader };
        _countryBorderMat.SetShaderParameter("width_scale", 1.0f);
        _countryBorderMat.SetShaderParameter("opacity_scale", 1.0f);
        _countryBorderMat.SetShaderParameter("ink_color", new Color(0.118f, 0.084f, 0.054f));
        _countryBorderMat.SetShaderParameter("highlight_color", new Color(0.972f, 0.935f, 0.848f));

        _internalBorderMat = new ShaderMaterial { Shader = borderShader };
        _internalBorderMat.SetShaderParameter("width_scale", 1.0f);
        _internalBorderMat.SetShaderParameter("opacity_scale", 0.55f);
        _internalBorderMat.SetShaderParameter("ink_color", new Color(0.140f, 0.102f, 0.068f));
        _internalBorderMat.SetShaderParameter("highlight_color", new Color(0.972f, 0.935f, 0.848f));

        var cbVerts = new List<Vector2>(240_000);
        var cbDirs  = new List<Vector2>(240_000);
        var cbCols  = new List<Color>(240_000);

        foreach (var cb in root.GetProperty("countryBorders").EnumerateArray())
        {
            bool isMajor = cb.TryGetProperty("major", out var mEl) && mEl.GetBoolean();
            var pts = ParsePointArray(cb.GetProperty("ring"));
            if (pts.Length < 3) continue;

            // Ülke sınırı halkasını ilgili ülkeye bağla (tıklayınca tüm ülkeyi çerçevelemek için)
            if (cb.TryGetProperty("country", out var cEl))
            {
                string cName = cEl.GetString() ?? "";
                if (_countriesByName.TryGetValue(cName, out var ci))
                    ci.BorderRings.Add(pts);
            }

            float hiHalf  = isMajor ? 2.10f : 1.35f;
            float inkHalf = isMajor ? 1.02f : 0.66f;
            float hiAlpha = isMajor ? 0.34f : 0.24f;
            float inkAlpha = isMajor ? 0.84f : 0.72f;

            AppendRibbonPolyline(pts, closed: true, hiHalf,  hiAlpha,  tint: 1.0f, cbVerts, cbDirs, cbCols);
            AppendRibbonPolyline(pts, closed: true, inkHalf, inkAlpha, tint: 0.0f, cbVerts, cbDirs, cbCols);
        }

        // Eğer countryBorders JSON'unda "country" alanı yoksa vilayet halkalarından fallback oluştur
        foreach (var ci in _countriesById.Values)
        {
            if (ci.BorderRings.Count == 0)
            {
                foreach (var pm in _provincesById.Values)
                {
                    if (pm.CountryId == ci.CountryId)
                        ci.BorderRings.AddRange(pm.Rings);
                }
            }
        }

        if (cbVerts.Count > 0)
        {
            var cbMesh = BuildRibbonMesh(cbVerts, cbDirs, cbCols);
            AddMirroredMeshInstance(_vectorBorderLayer, "AllVectorBordersMesh", cbMesh, _countryBorderMat);
        }

        if (root.TryGetProperty("internalBorders", out var intArr))
        {
            var ibVerts = new List<Vector2>(160_000);
            var ibDirs  = new List<Vector2>(160_000);
            var ibCols  = new List<Color>(160_000);
            foreach (var ib in intArr.EnumerateArray())
            {
                var pts = ParsePointArray(ib.GetProperty("pts"));
                if (pts.Length < 2) continue;
                AppendRibbonPolyline(pts, closed: false, halfWidth: 0.42f, alpha: 0.36f, tint: 0.0f, ibVerts, ibDirs, ibCols);
            }
            if (ibVerts.Count > 0)
            {
                var ibMesh = BuildRibbonMesh(ibVerts, ibDirs, ibCols);
                AddMirroredMeshInstance(_vectorBorderLayer, "InternalBordersMesh", ibMesh, _internalBorderMat);
            }
        }

        // 5d. Başkentler ve Şehirler
        if (root.TryGetProperty("capitals", out var capArr))
            BuildCapitalsAndCities(capArr);

        // 5e. Kavisli ve Düz Ülke İsimleri
        BuildCountryLabels(root);

        // 5f. Yakınlaştırma Vilayet / Eyalet İsimleri
        BuildProvinceLabels();
    }

    private void PopulateProvinceThematicData(ProvinceMeta meta)
    {
        var (lon, lat) = WorldToLonLat(meta.LabelAnchor.X, meta.LabelAnchor.Y);

        // 1. Arazi / Biyom (terrain_atlas.png'den doğrudan örnekle)
        float elev = 0.16f, arid = 0.10f, veg = 0.30f, cold = 0.0f;
        if (_terrainAtlasLoaded && _terrainImage != null)
        {
            int tx = Mathf.Clamp((int)(Mathf.PosMod(meta.LabelAnchor.X, _worldW) / _worldW * _terrainImage.GetWidth()), 0, _terrainImage.GetWidth() - 1);
            int ty = Mathf.Clamp((int)((meta.LabelAnchor.Y + _topMargin) / (_worldH + _topMargin) * _terrainImage.GetHeight()), 0, _terrainImage.GetHeight() - 1);
            Color tc = _terrainImage.GetPixel(tx, ty);
            elev = tc.R; arid = tc.G; veg = tc.B; cold = tc.A;
        }
        else
        {
            if (Mathf.Abs(lat) > 61f) cold = 0.7f;
            if (lat > 14f && lat < 33f && lon > -16f && lon < 60f) arid = 0.75f;
        }

        meta.TerrainLabel =
            elev > 0.62f ? "Yüksek Dağlık" :
            cold > 0.52f ? "Tundra / Kutup Kuşağı" :
            arid > 0.56f ? "Çöl / Kurak Arazi" :
            elev > 0.42f ? "Yayla / Engebeli" :
            veg  > 0.50f ? "Ormanlık" :
            arid > 0.26f ? "Bozkır / Step" :
                           "Ova / Tarım Arazisi";

        // 2. 1792 Din & Kültür Küresi
        (meta.ReligionSphere, meta.ReligionColor) = ResolveReligion1792(meta.Country, meta.Name, lon, lat);

        // 3. 1792 Tarihsel Ekonomi & Refah Endeksi (1..100) + Tahmini Nüfus (bin)
        float econ = 26f;
        // 1792 dünya refah merkezleri (Batı Avrupa, Kuzey İtalya, İstanbul, Mısır, Bengal, Yangtze, Japonya)
        econ += Gauss2D(lon, lat,  2.5f, 49.5f, 9.0f, 5.5f) * 52f;   // İngiltere - Fransa - Alçak Ülkeler
        econ += Gauss2D(lon, lat, 12.0f, 45.0f, 7.5f, 4.5f) * 44f;   // Kuzey İtalya - Ren - Viyana
        econ += Gauss2D(lon, lat, 29.0f, 41.0f, 6.5f, 3.5f) * 38f;   // İstanbul - Marmara - Ege
        econ += Gauss2D(lon, lat, 31.2f, 30.0f, 4.5f, 3.5f) * 34f;   // Kahire / Nil Deltası
        econ += Gauss2D(lon, lat, 85.0f, 24.5f, 11.0f, 6.5f) * 46f;  // Bengal & Ganj Vadisi
        econ += Gauss2D(lon, lat, 118.0f, 31.5f, 10.0f, 7.0f) * 48f; // Yangtze Deltası & Kanton
        econ += Gauss2D(lon, lat, 137.0f, 35.5f, 5.5f, 4.5f) * 42f;  // Edo / Kyoto
        econ += Gauss2D(lon, lat, -75.0f, 40.0f, 8.0f, 5.5f) * 34f;  // ABD Doğu Kıyısı
        econ += Gauss2D(lon, lat, -99.0f, 19.5f, 5.5f, 4.5f) * 28f;  // Yeni İspanya / Meksika

        if (meta.IsMajor) econ += 7f;
        if (!string.IsNullOrWhiteSpace(meta.Capital)) econ += 6f;
        econ -= arid * 22f;
        econ -= cold * 24f;
        econ -= Mathf.Max(0f, elev - 0.55f) * 20f;

        // Deterministik yerel varyasyon
        uint hash = (uint)(meta.Name.GetHashCode() * 2654435761);
        float jitter = ((hash & 0xFF) / 255f - 0.5f) * 12f;
        meta.EconomyScore = Mathf.Clamp(Mathf.RoundToInt(econ + jitter), 8, 98);

        float popBase = (meta.EconomyScore * 5.8f) + Mathf.Sqrt(Mathf.Max(meta.LabelArea, 10f)) * 2.2f;
        if (lon > 70f && lon < 130f && lat > 8f && lat < 42f) popBase *= 2.4f; // 1792 Hindistan & Çin nüfus yoğunluğu
        meta.EstimatedPopK = Mathf.Clamp(Mathf.RoundToInt(popBase), 18, 4800);
    }

    private static float Gauss2D(float lon, float lat, float cLon, float cLat, float rLon, float rLat)
    {
        float dx = (lon - cLon) / rLon;
        float dy = (lat - cLat) / rLat;
        return Mathf.Exp(-(dx * dx + dy * dy));
    }

    private static (string Sphere, Color Col) ResolveReligion1792(string country, string provName, float lon, float lat)
    {
        string c = (country ?? "").ToLowerInvariant();
        string p = (provName ?? "").ToLowerInvariant();

        // Palet (19. yüzyıl kartografik tonlar)
        var colCatholic   = new Color(0.84f, 0.72f, 0.30f); // Altın sarı
        var colProtestant = new Color(0.32f, 0.52f, 0.74f); // Prusya mavisi
        var colOrthodox   = new Color(0.62f, 0.42f, 0.68f); // Bizans moru
        var colSunni      = new Color(0.28f, 0.58f, 0.38f); // Zümrüt yeşil
        var colShia       = new Color(0.22f, 0.56f, 0.56f); // Turkuaz yeşil
        var colHindu      = new Color(0.84f, 0.50f, 0.24f); // Safran turuncu
        var colEastern    = new Color(0.76f, 0.34f, 0.32f); // Kızıl Çin / Budist
        var colIndigenous = new Color(0.64f, 0.58f, 0.48f); // Toprak parşömen

        // Osmanlı İmparatorluğu: Balkanlar/Yunanistan/Eflak-Boğdan Ortodoks, Anadolu/Ortadoğu/Kuzey Afrika Sünni
        if (c.Contains("osman") || c.Contains("ottoman"))
        {
            if (lon < 26.8f && lat > 36.2f && !p.Contains("bosna") && !p.Contains("arnavut"))
                return ("Ortodoks Hristiyanlık", colOrthodox);
            return ("Sünni İslam", colSunni);
        }

        // Rus İmparatorluğu: Avrupa Rusyası Ortodoks, Kırım/Kazan/Bozkır Sünni, Uzak Sibirya Yerli
        if (c.Contains("rus"))
        {
            if (lon > 92f && lat > 56f) return ("Yerli / Şamanist", colIndigenous);
            if (lon > 46f && lon < 78f && lat < 53f) return ("Sünni İslam", colSunni);
            return ("Ortodoks Hristiyanlık", colOrthodox);
        }

        // İran / Kaçar / Şii kuşağı
        if (c.Contains("iran") || c.Contains("kaçar") || c.Contains("qajar") || c.Contains("pers") || c.Contains("safevi"))
            return ("Şii İslam", colShia);

        // Açık Katolik devletler
        if (c.Contains("frans") || c.Contains("ispanya") || c.Contains("spain") || c.Contains("portekiz") || c.Contains("portugal") ||
            c.Contains("avustur") || c.Contains("lehistan") || c.Contains("poland") || c.Contains("papalık") || c.Contains("venedik") ||
            c.Contains("napoli") || c.Contains("sicilya") || c.Contains("sardinya") || c.Contains("toskana") || c.Contains("bavyera") ||
            c.Contains("yeni ispanya") || c.Contains("brezilya") || c.Contains("peru") || c.Contains("rio de la plata") || c.Contains("yeni granada"))
            return ("Katolik Hristiyanlık", colCatholic);

        // Açık Protestan devletler
        if (c.Contains("britanya") || c.Contains("ingiltere") || c.Contains("prusya") || c.Contains("isveç") || c.Contains("sweden") ||
            c.Contains("danimarka") || c.Contains("norveç") || c.Contains("hollanda") || c.Contains("netherland") || c.Contains("amerika") ||
            c.Contains("hanover") || c.Contains("saksonya") || c.Contains("brandenburg") || c.Contains("isviçre"))
            return ("Protestan Hristiyanlık", colProtestant);

        // Açık Doğu Asya (Konfüçyüs / Budizm / Şinto)
        if (c.Contains("qing") || c.Contains("çin") || c.Contains("china") || c.Contains("japon") || c.Contains("japan") ||
            c.Contains("kore") || c.Contains("joseon") || c.Contains("siam") || c.Contains("burma") || c.Contains("vietnam") ||
            c.Contains("tibet") || c.Contains("moğol"))
            return ("Konfüçyüs / Budizm", colEastern);

        // Açık Hint / Maratha
        if (c.Contains("maratha") || c.Contains("hind") || c.Contains("rajput") || c.Contains("travancore") || c.Contains("nepal") || c.Contains("sikh"))
            return ("Hinduizm / Dharmik", colHindu);

        // Açık İslam devletleri
        if (c.Contains("fas") || c.Contains("cezayir") || c.Contains("tunus") || c.Contains("trablus") || c.Contains("mısır") ||
            c.Contains("memlük") || c.Contains("suud") || c.Contains("diriye") || c.Contains("umman") || c.Contains("yemen") ||
            c.Contains("afgan") || c.Contains("dürrani") || c.Contains("buhara") || c.Contains("hive") || c.Contains("hokand") ||
            c.Contains("kazak") || c.Contains("babür") || c.Contains("mysore") || c.Contains("haydarabad") || c.Contains("sokoto") ||
            c.Contains("bornu") || c.Contains("aceh") || c.Contains("mataram") || c.Contains("sultan"))
            return ("Sünni İslam", colSunni);

        // Coğrafi fallback (Avrupa / Asya / Afrika / Amerika)
        if (lon > -12f && lon < 32f && lat > 35f && lat < 72f)
        {
            if (lon > 18f && lat < 48f) return ("Ortodoks Hristiyanlık", colOrthodox);
            if (lat > 51.5f) return ("Protestan Hristiyanlık", colProtestant);
            return ("Katolik Hristiyanlık", colCatholic);
        }
        if (lon > -18f && lon < 74f && lat > 11f && lat < 45f)
        {
            if (lon > 46f && lon < 60f && lat > 25f && lat < 38f) return ("Şii İslam", colShia);
            return ("Sünni İslam", colSunni);
        }
        if (lon > 68f && lon < 92f && lat > 6f && lat < 32f)
            return ("Hinduizm / Dharmik", colHindu);
        if (lon > 92f && lon < 146f && lat > -8f && lat < 48f)
        {
            if (lat < 6f) return ("Sünni İslam", colSunni);
            return ("Konfüçyüs / Budizm", colEastern);
        }
        if (lon < -30f && lat < 28f && lat > -55f)
            return ("Katolik Hristiyanlık", colCatholic);
        if (lon < -50f && lat >= 28f && lat < 50f)
            return ("Protestan Hristiyanlık", colProtestant);

        return ("Yerli / Geleneksel", colIndigenous);
    }

    private DipRelation GetDiplomaticRelation(string countryA, string countryB)
    {
        if (string.Equals(countryA, countryB, StringComparison.OrdinalIgnoreCase))
            return DipRelation.Self;

        string a = countryA.ToLowerInvariant();
        string b = countryB.ToLowerInvariant();

        foreach (var (k1, k2, rel) in HistoricalRelations1792)
        {
            if ((a.Contains(k1) && b.Contains(k2)) || (a.Contains(k2) && b.Contains(k1)))
                return rel;
        }
        return DipRelation.Neutral;
    }

    private (List<string> Allies, List<string> Rivals) GetCountryDiplomaticLists(string countryName)
    {
        var allies = new List<string>();
        var rivals = new List<string>();
        foreach (var other in _countriesByName.Keys)
        {
            if (string.Equals(other, countryName, StringComparison.OrdinalIgnoreCase)) continue;
            var rel = GetDiplomaticRelation(countryName, other);
            if (rel == DipRelation.Ally && allies.Count < 4) allies.Add(other);
            else if (rel == DipRelation.Rival && rivals.Count < 4) rivals.Add(other);
        }
        return (allies, rivals);
    }

    private void RebuildLutForCurrentMode()
    {
        _countryLutImage.Fill(new Color(0.868f, 0.832f, 0.738f, 1f));

        string focusCountry = "";
        if (_selectedCountryId > 0 && _countriesById.TryGetValue(_selectedCountryId, out var sc))
            focusCountry = sc.Name;
        else if (_hoveredId >= 2 && _provincesById.TryGetValue(_hoveredId, out var hp))
            focusCountry = hp.Country;
        else
            focusCountry = _countriesByName.Keys.FirstOrDefault(k => k.Contains("Osman", StringComparison.OrdinalIgnoreCase))
                           ?? _countriesByName.Keys.FirstOrDefault() ?? "";

        foreach (var kv in _provincesById)
        {
            int pid = kv.Key;
            var meta = kv.Value;
            Color c = _currentMapMode switch
            {
                MapMode.Political => meta.PoliticalColor,
                MapMode.Terrain => meta.PoliticalColor, // Terrain modunda hafif sınır ipucu olarak kullanılır
                MapMode.Diplomatic => GetDiplomaticModeColor(meta.Country, focusCountry),
                MapMode.Economy => GetEconomyModeColor(meta.EconomyScore),
                MapMode.CultureReligion => meta.ReligionColor,
                _ => meta.PoliticalColor,
            };
            _countryLutImage.SetPixel(pid % 256, pid / 256, c);
        }
        _countryLutTexture.Update(_countryLutImage);
    }

    private Color GetDiplomaticModeColor(string country, string focusCountry)
    {
        if (string.IsNullOrEmpty(focusCountry))
            return new Color(0.78f, 0.75f, 0.68f);

        return GetDiplomaticRelation(country, focusCountry) switch
        {
            DipRelation.Self    => new Color(0.22f, 0.64f, 0.34f), // Zümrüt yeşil (Seçili Devlet)
            DipRelation.Ally    => new Color(0.24f, 0.56f, 0.82f), // Kraliyet mavisi (Müttefik / Dost)
            DipRelation.Rival   => new Color(0.78f, 0.24f, 0.22f), // Kızıl (Rakip / Hasım)
            _                   => new Color(0.77f, 0.74f, 0.67f), // Nötr parşömen gri
        };
    }

    private static Color GetEconomyModeColor(int score)
    {
        float t = Mathf.Clamp((score - 10f) / 82f, 0f, 1f);
        var low  = new Color(0.76f, 0.56f, 0.42f); // Yoksul / kırsal toprak
        var mid  = new Color(0.84f, 0.78f, 0.44f); // Orta refah sarı
        var high = new Color(0.24f, 0.64f, 0.38f); // Zengin ticaret / tarım
        var peak = new Color(0.14f, 0.52f, 0.48f); // İmparatorluk metropolü
        if (t < 0.45f) return low.Lerp(mid, t / 0.45f);
        if (t < 0.82f) return mid.Lerp(high, (t - 0.45f) / 0.37f);
        return high.Lerp(peak, (t - 0.82f) / 0.18f);
    }

    public void ApplyMapMode(MapMode mode)
    {
        _currentMapMode = mode;
        _landMaterial.SetShaderParameter("map_mode", (int)mode);
        RebuildLutForCurrentMode();
        UpdateModeButtonStyles();
        UpdateLegendForMode(mode);
        UpdateStatusLabel();
    }

    private void BuildVectorRivers()
    {
        if (!FileAccess.FileExists(RiversAssetPath)) return;
        using var f = FileAccess.Open(RiversAssetPath, FileAccess.ModeFlags.Read);
        using var doc = JsonDocument.Parse(f.GetAsText());

        var borderShader = ResourceLoader.Load<Shader>("res://shaders/border_ribbon.gdshader");
        _majorRiverMat = new ShaderMaterial { Shader = borderShader };
        _majorRiverMat.SetShaderParameter("width_scale", 1.0f);
        _majorRiverMat.SetShaderParameter("opacity_scale", 0.92f);
        _majorRiverMat.SetShaderParameter("ink_color", new Color(0.17f, 0.34f, 0.45f));
        _majorRiverMat.SetShaderParameter("highlight_color", new Color(0.92f, 0.89f, 0.79f));

        _minorRiverMat = new ShaderMaterial { Shader = borderShader };
        _minorRiverMat.SetShaderParameter("width_scale", 1.0f);
        _minorRiverMat.SetShaderParameter("opacity_scale", 0.68f);
        _minorRiverMat.SetShaderParameter("ink_color", new Color(0.22f, 0.38f, 0.48f));
        _minorRiverMat.SetShaderParameter("highlight_color", new Color(0.92f, 0.89f, 0.79f));

        var majV = new List<Vector2>(80_000); var majD = new List<Vector2>(80_000); var majC = new List<Color>(80_000);
        var minV = new List<Vector2>(60_000); var minD = new List<Vector2>(60_000); var minC = new List<Color>(60_000);

        foreach (var rv in doc.RootElement.GetProperty("rivers").EnumerateArray())
        {
            int tier = rv.TryGetProperty("tier", out var tEl) ? tEl.GetInt32() : 2;
            var pts = ParsePointArray(rv.GetProperty("pts"));
            if (pts.Length < 2) continue;

            if (tier == 1)
            {
                AppendRibbonPolyline(pts, closed: false, halfWidth: 1.55f, alpha: 0.30f, tint: 1.0f, majV, majD, majC);
                AppendRibbonPolyline(pts, closed: false, halfWidth: 0.88f, alpha: 0.88f, tint: 0.0f, majV, majD, majC);
            }
            else
            {
                AppendRibbonPolyline(pts, closed: false, halfWidth: 0.54f, alpha: 0.70f, tint: 0.0f, minV, minD, minC);
            }
        }

        if (majV.Count > 0)
            AddMirroredMeshInstance(_riverLayer, "MajorRiversMesh", BuildRibbonMesh(majV, majD, majC), _majorRiverMat);
        if (minV.Count > 0)
            AddMirroredMeshInstance(_riverLayer, "MinorRiversMesh", BuildRibbonMesh(minV, minD, minC), _minorRiverMat);
    }

    private void BuildMountainRelief()
    {
        if (!FileAccess.FileExists(MtnAssetPath)) return;
        using var f = FileAccess.Open(MtnAssetPath, FileAccess.ModeFlags.Read);
        using var doc = JsonDocument.Parse(f.GetAsText());

        var segPoints = new List<Vector2>(24000);
        var segColors = new List<Color>(12000);
        var rng = new Random(1792);

        foreach (var range in doc.RootElement.GetProperty("ranges").EnumerateArray())
        {
            float scale = range.TryGetProperty("scale", out var scEl) ? scEl.GetSingle() : 1.0f;
            foreach (var spineEl in range.GetProperty("spines").EnumerateArray())
            {
                var pts = ParsePointArray(spineEl);
                if (pts.Length < 2) continue;

                float step = Mathf.Lerp(11f, 16f, Mathf.Clamp(scale - 0.5f, 0f, 1f));
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    float len = a.DistanceTo(b);
                    if (len < 1f) continue;
                    Vector2 dir = (b - a) / len;
                    Vector2 perp = new(-dir.Y, dir.X);
                    int count = Mathf.Max(1, Mathf.RoundToInt(len / step));
                    for (int k = 0; k < count; k++)
                    {
                        float t = (k + 0.5f) / count;
                        Vector2 c = a.Lerp(b, t) + perp * (float)((rng.NextDouble() - 0.5) * 4.2 * scale);
                        float h = (4.2f + (float)rng.NextDouble() * 3.8f) * scale;
                        float w = h * 0.92f;
                        Vector2 apex = c + new Vector2(0, -h);
                        Vector2 bl = c + new Vector2(-w, h * 0.35f);
                        Vector2 br = c + new Vector2(w, h * 0.35f);
                        segPoints.Add(bl); segPoints.Add(apex); segColors.Add(new Color(0.95f, 0.91f, 0.81f, 0.44f));
                        segPoints.Add(apex); segPoints.Add(br); segColors.Add(new Color(0.20f, 0.14f, 0.09f, 0.52f));
                    }
                }
            }
        }

        if (segPoints.Count > 0)
        {
            var ptArr = segPoints.ToArray();
            var colArr = segColors.ToArray();
            float[] offsets = { -_worldW, 0f, _worldW };
            for (int i = 0; i < offsets.Length; i++)
            {
                var node = new BatchedMountainLinesNode
                {
                    Name = i == 1 ? "MountainsBaked" : $"MountainsBaked_Wrap{i}",
                    Points = ptArr,
                    Colors = colArr,
                    Position = new Vector2(offsets[i], 0f),
                };
                _reliefLayer.AddChild(node);
                _mountainNodes.Add(node);
            }
        }
    }

    private void BuildCompassRoses()
    {
        var spots = new (float lon, float lat, float radius)[]
        {
            (-36f,  26f, 64f),  // Kuzey Atlas
            (-16f, -26f, 58f),  // Güney Atlas
            ( 74f, -21f, 62f),  // Hint Okyanusu
            (-144f, 16f, 66f),  // Kuzey Pasifik
            (-128f,-24f, 56f),  // Güney Pasifik
        };
        foreach (var (lon, lat, rad) in spots)
        {
            Vector2 pos = ProjectMiller(lon, lat);
            var rose = new CompassRoseNode
            {
                Name = $"CompassRose_{lon}_{lat}",
                Position = pos,
                Radius = rad,
                SerifFont = _serifFont,
            };
            _nauticalOverlayLayer.AddChild(rose);
            _compassEntries.Add(new CompassEntry { Node = rose, BasePos = pos });
        }
    }

    private void BuildSeaAndOceanLabels()
    {
        var seaInk    = new Color(0.875f, 0.915f, 0.915f, 0.84f);
        var seaShadow = new Color(0.115f, 0.190f, 0.235f, 0.72f);

        var seas = new (string Name, (float lon, float lat)[] Pts, float FontSize, int Tier, float Spacing)[]
        {
            // Tier 1: Okyanuslar
            ("KUZEY ATLAS OKYANUSU",  new[] { (-54f, 36f), (-38f, 29f), (-22f, 21f) }, 34f, 1, 0.36f),
            ("GÜNEY ATLAS OKYANUSU",  new[] { (-30f,-14f), (-16f,-24f), ( -2f,-32f) }, 32f, 1, 0.36f),
            ("HİNT OKYANUSU",         new[] { ( 58f,-11f), ( 74f,-17f), ( 92f,-22f) }, 36f, 1, 0.40f),
            ("BÜYÜK OKYANUS",         new[] { (-165f,22f), (-145f,16f), (-125f,10f) }, 40f, 1, 0.42f),
            ("GÜNEY PASİFİK",         new[] { (-146f,-18f),(-126f,-24f),(-106f,-28f)}, 34f, 1, 0.38f),
            ("BATI PASİFİK",          new[] { (136f, 21f), (152f, 17f), (168f, 12f) }, 32f, 1, 0.36f),

            // Tier 2: Büyük Denizler ve Körfezler
            ("AKDENİZ",               new[] { (  4f, 38.2f),( 16f, 35.0f),( 29f, 33.8f) }, 19f, 2, 0.46f),
            ("KARADENİZ",             new[] { (29.5f,43.4f),(34.5f,43.2f),(39.5f,42.8f) }, 12f, 2, 0.34f),
            ("KIZILDENİZ",            new[] { (34.4f,25.6f),(38.0f,20.2f),(41.6f,14.6f) }, 11f, 2, 0.34f),
            ("KUZEY DENİZİ",          new[] { ( 0.8f,57.5f),( 3.4f,55.8f),( 5.8f,54.4f) }, 11f, 2, 0.28f),
            ("BALTIK DENİZİ",         new[] { (16.5f,55.8f),(19.4f,57.8f),(21.0f,60.4f) }, 10f, 2, 0.30f),
            ("HAZAR DENİZİ",          new[] { (50.0f,43.3f),(51.1f,40.5f),(51.4f,38.0f) }, 10f, 2, 0.28f),
            ("UMMAN DENİZİ",          new[] { (58.5f,18.0f),(63.5f,16.5f),(68.5f,15.0f) }, 15f, 2, 0.34f),
            ("BENGAL KÖRFEZİ",        new[] { (84.0f,16.5f),(88.5f,14.5f),(92.5f,12.5f) }, 14f, 2, 0.32f),
            ("GÜNEY ÇİN DENİZİ",      new[] { (110.5f,16.5f),(113.5f,12.5f),(114.8f,8.0f)}, 14f, 2, 0.30f),
            ("JAPON DENİZİ",          new[] { (131.5f,41.5f),(134.5f,39.2f),(137.0f,37.4f)}, 11f, 2, 0.28f),
            ("MEKSİKA KÖRFEZİ",       new[] { (-94.0f,25.5f),(-89.5f,25.2f),(-85.5f,24.5f)}, 14f, 2, 0.30f),
            ("KARAYİP DENİZİ",        new[] { (-80.0f,16.0f),(-73.5f,15.2f),(-66.5f,14.8f)}, 15f, 2, 0.32f),
            ("HUDSON KÖRFEZİ",        new[] { (-88.0f,60.5f),(-84.0f,59.8f),(-80.0f,59.0f)}, 12f, 2, 0.26f),
            ("NORVEÇ DENİZİ",         new[] { ( -2.0f,66.5f),(  3.0f,68.0f),(  8.5f,69.5f)}, 13f, 2, 0.30f),
            ("BERİNG DENİZİ",         new[] { (170.0f,58.5f),(176.0f,57.8f),(179.5f,57.2f)}, 13f, 2, 0.28f),
            ("MERCAN DENİZİ",         new[] { (149.0f,-16.5f),(154.0f,-18.5f),(159.0f,-20.5f)}, 13f, 2, 0.30f),
            ("TASMAN DENİZİ",         new[] { (154.0f,-34.5f),(160.0f,-37.5f),(166.0f,-40.5f)}, 13f, 2, 0.30f),

            // Tier 3: Yakınlaştırmada Beliren İç Denizler & Boğazlar
            ("ADRİYATİK DENİZİ",      new[] { (13.6f,44.4f),(15.8f,42.8f),(18.0f,41.0f) },  8.5f, 3, 0.28f),
            ("EGE DENİZİ",            new[] { (24.4f,39.6f),(25.2f,38.2f),(25.8f,36.8f) },  7.5f, 3, 0.28f),
            ("BASRA KÖRFEZİ",         new[] { (49.4f,28.5f),(52.0f,26.8f),(54.8f,25.8f) },  8.5f, 3, 0.26f),
            ("MANŞ DENİZİ",           new[] { (-4.5f,49.8f),(-1.5f,50.2f),( 1.2f,50.7f) },  7.5f, 3, 0.26f),
            ("MOZAMBİK KANALI",       new[] { (40.5f,-16.0f),(41.5f,-19.5f),(42.0f,-23.0f)},10.5f, 3, 0.28f),
        };

        foreach (var (name, geoPts, fz, tier, spacing) in seas)
        {
            var wpts = new Vector2[geoPts.Length];
            float sumX = 0f;
            for (int i = 0; i < geoPts.Length; i++)
            {
                wpts[i] = ProjectMiller(geoPts[i].lon, geoPts[i].lat);
                sumX += wpts[i].X;
            }
            var curved = new CurvedAtlasLabel
            {
                Name = $"SeaLabel_{name}",
                Text = name,
                Spine = wpts,
                Font = _seaItalicFont,
                FontSize = Mathf.RoundToInt(fz),
                InkColor = seaInk,
                HaloColor = seaShadow,
                CharSpacingMul = spacing,
                HaloOffsetsScale = 0.72f,
            };
            _nauticalOverlayLayer.AddChild(curved);
            _seaLabelEntries.Add(new SeaLabelEntry
            {
                CurvedLabel = curved,
                SpineCenterX = sumX / wpts.Length,
                Tier = tier,
            });
        }
    }

    private void BuildCapitalsAndCities(JsonElement capArr)
    {
        foreach (var cap in capArr.EnumerateArray())
        {
            string city = cap.GetProperty("city").GetString() ?? "";
            string country = cap.GetProperty("country").GetString() ?? "";
            float x = cap.GetProperty("x").GetSingle();
            float y = cap.GetProperty("y").GetSingle();
            bool isCC = cap.TryGetProperty("isCountryCapital", out var ccEl) && ccEl.GetBoolean();
            bool isMaj = cap.TryGetProperty("major", out var majEl) && majEl.GetBoolean();

            if (isCC && _countriesByName.TryGetValue(country, out var ci) && string.IsNullOrEmpty(ci.CapitalCity))
                ci.CapitalCity = city;

            var marker = new CartographicMarker
            {
                Position = new Vector2(x, y),
                IsCountryCapital = isCC,
                IsMajor = isMaj,
                Visible = false,
            };
            _cityLayer.AddChild(marker);

            // Geliştirilmiş koyu arka plan okunabilirliği (yükseltilmiş eşik + güçlü hale)
            float lum = _countryColorLuma.GetValueOrDefault(country, 0.55f);
            bool darkBg = lum < 0.44f;

            var lbl = new Label
            {
                Text = city,
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            lbl.AddThemeFontOverride("font", isCC ? _serifBoldFont : _serifFont);
            lbl.AddThemeFontSizeOverride("font_size", isCC ? 30 : 25);
            lbl.AddThemeColorOverride("font_color", darkBg ? LightInk : InkDark);
            lbl.AddThemeColorOverride("font_outline_color", darkBg ? DarkHalo : ParchmentHalo);
            lbl.AddThemeConstantOverride("outline_size", isCC ? 9 : 7);
            _labelLayer.AddChild(lbl);

            int prio = isCC ? (isMaj ? 1 : 2) : 3;
            _cityEntries.Add(new CityLabelEntry
            {
                City = city,
                Country = country,
                Anchor = new Vector2(x, y),
                IsCountryCapital = isCC,
                IsMajorCountry = isMaj,
                Priority = prio,
                LabelNode = lbl,
                Marker = marker,
            });
        }
        _cityEntries.Sort((a, b) => a.Priority.CompareTo(b.Priority));
    }

    private void BuildCountryLabels(JsonElement root)
    {
        var curvedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("labelSpines", out var spArr))
        {
            foreach (var sp in spArr.EnumerateArray())
            {
                string txt = sp.GetProperty("text").GetString() ?? "";
                var pts = ParsePointArray(sp.GetProperty("pts"));
                if (pts.Length < 2) continue;

                float arcLen = 0f;
                float sumX = 0f;
                for (int i = 0; i < pts.Length; i++)
                {
                    sumX += pts[i].X;
                    if (i > 0) arcLen += pts[i - 1].DistanceTo(pts[i]);
                }
                float fz = Mathf.Clamp(arcLen / Mathf.Max(txt.Length * 0.92f, 4f), 11f, 38f);
                float lum = _countryColorLuma.GetValueOrDefault(txt, 0.55f);
                bool darkBg = lum < 0.42f;

                var curved = new CurvedAtlasLabel
                {
                    Name = $"Curved_{txt}",
                    Text = txt.ToUpper(new CultureInfo("tr-TR")),
                    Spine = pts,
                    Font = _serifBoldFont,
                    FontSize = Mathf.RoundToInt(fz),
                    InkColor = darkBg ? LightInk : InkDark,
                    HaloColor = darkBg ? DarkHalo : ParchmentHalo,
                };
                _labelLayer.AddChild(curved);
                curvedNames.Add(txt);
                _countryLabelEntries.Add(new CountryLabelEntry
                {
                    Text = txt,
                    Anchor = pts[pts.Length / 2],
                    IsMajor = true,
                    CurvedLabel = curved,
                    BaseFontSize = fz,
                    SpineLength = arcLen,
                    SpineCenterX = sumX / pts.Length,
                });
            }
        }

        if (root.TryGetProperty("labels", out var lblArr))
        {
            foreach (var lEl in lblArr.EnumerateArray())
            {
                string txt = lEl.GetProperty("text").GetString() ?? "";
                if (curvedNames.Contains(txt)) continue;
                float x = lEl.GetProperty("x").GetSingle();
                float y = lEl.GetProperty("y").GetSingle();
                bool isMajor = lEl.TryGetProperty("major", out var mEl) && mEl.GetBoolean();
                float lum = _countryColorLuma.GetValueOrDefault(txt, 0.55f);
                bool darkBg = lum < 0.43f;

                var lbl = new Label
                {
                    Text = txt.ToUpper(new CultureInfo("tr-TR")),
                    Visible = false,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                lbl.AddThemeFontOverride("font", isMajor ? _serifBoldFont : _serifFont);
                lbl.AddThemeFontSizeOverride("font_size", isMajor ? 34 : 26);
                lbl.AddThemeColorOverride("font_color", darkBg ? LightInk : InkDark);
                lbl.AddThemeColorOverride("font_outline_color", darkBg ? DarkHalo : ParchmentHalo);
                lbl.AddThemeConstantOverride("outline_size", isMajor ? 8 : 6);
                _labelLayer.AddChild(lbl);

                _countryLabelEntries.Add(new CountryLabelEntry
                {
                    Text = txt,
                    Anchor = new Vector2(x, y),
                    IsMajor = isMajor,
                    FlatLabel = lbl,
                    BaseFontSize = isMajor ? 34f : 26f,
                    LabelSize = lbl.GetMinimumSize(),
                });
            }
        }
    }

    private void BuildProvinceLabels()
    {
        var tr = new CultureInfo("tr-TR");
        foreach (var meta in _provincesById.Values)
        {
            if (string.IsNullOrWhiteSpace(meta.Name) || meta.LabelArea < 160f)
                continue;

            // Tek vilayetli küçük devletlerde ülke adıyla aynı vilayet adını iki kez basma
            if (_countriesById.TryGetValue(meta.CountryId, out var ci) &&
                ci.ProvinceCount <= 1 &&
                string.Equals(meta.Name, meta.Country, StringComparison.OrdinalIgnoreCase))
                continue;

            float lum = _countryColorLuma.GetValueOrDefault(meta.Country, 0.55f);
            bool darkBg = lum < 0.44f;

            var lbl = new Label
            {
                Text = meta.Name.ToUpper(tr),
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            lbl.AddThemeFontOverride("font", _serifFont);
            lbl.AddThemeFontSizeOverride("font_size", 22);
            lbl.AddThemeColorOverride("font_color", darkBg
                ? new Color(0.95f, 0.91f, 0.82f, 0.88f)
                : new Color(0.18f, 0.13f, 0.08f, 0.86f));
            lbl.AddThemeColorOverride("font_outline_color", darkBg ? DarkHalo : ParchmentHalo);
            lbl.AddThemeConstantOverride("outline_size", 6);
            _labelLayer.AddChild(lbl);

            _provinceLabelEntries.Add(new ProvinceLabelEntry
            {
                ProvId = meta.ProvId,
                Text = meta.Name,
                Anchor = meta.LabelAnchor,
                Area = meta.LabelArea,
                Span = meta.LabelSpan,
                LabelNode = lbl,
            });
        }
        // Büyük eyaletlere öncelik ver
        _provinceLabelEntries.Sort((a, b) => b.Area.CompareTo(a.Area));
    }

    // ==================== FAZ 2 VİKTORYA HUD & HARİTA MODU ÇUBUĞU ====================

    private void BuildPhase2Hud()
    {
        _uiLayer = new CanvasLayer { Name = "Phase2HudLayer", Layer = 10 };
        AddChild(_uiLayer);

        BuildMapModeBar();
        BuildProvinceInfoPanel();
    }

    private StyleBoxFlat CreateVictorianPanelStyle(Color bg, Color border, int radius = 6, int padX = 12, int padY = 10)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            ShadowColor = new Color(0f, 0f, 0f, 0.36f),
            ShadowSize = 8,
        };
    }

    private void BuildMapModeBar()
    {
        var anchorBox = new VBoxContainer
        {
            Name = "MapModeAnchor",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        anchorBox.AnchorLeft = 1f;
        anchorBox.AnchorRight = 1f;
        anchorBox.AnchorTop = 1f;
        anchorBox.AnchorBottom = 1f;
        anchorBox.OffsetLeft = -540f;
        anchorBox.OffsetRight = -16f;
        anchorBox.OffsetTop = -104f;
        anchorBox.OffsetBottom = -44f;
        anchorBox.Alignment = BoxContainer.AlignmentMode.End;
        anchorBox.AddThemeConstantOverride("separation", 6);
        _uiLayer.AddChild(anchorBox);

        // Lejant çubuğu (Arazi / Diplomasi / Ekonomi / Din-Kültür modlarında otomatik görünür)
        _legendPanel = new PanelContainer
        {
            Name = "LegendPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
        };
        _legendPanel.AddThemeStyleboxOverride("panel", CreateVictorianPanelStyle(
            new Color(0.115f, 0.095f, 0.075f, 0.90f),
            new Color(0.68f, 0.56f, 0.34f, 0.85f),
            radius: 5, padX: 10, padY: 5));
        _legendRow = new HBoxContainer();
        _legendRow.AddThemeConstantOverride("separation", 12);
        _legendPanel.AddChild(_legendRow);
        anchorBox.AddChild(_legendPanel);

        // Harita Modu Buton Çubuğu
        var barPanel = new PanelContainer
        {
            Name = "MapModeBarPanel",
            MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
        };
        barPanel.AddThemeStyleboxOverride("panel", CreateVictorianPanelStyle(
            new Color(0.11f, 0.09f, 0.07f, 0.94f),
            new Color(0.76f, 0.62f, 0.36f, 0.92f),
            radius: 6, padX: 8, padY: 6));

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 6);
        barPanel.AddChild(hbox);

        var modes = new (MapMode Mode, string Label)[]
        {
            (MapMode.Political,       "1  Siyasi"),
            (MapMode.Terrain,         "2  Arazi"),
            (MapMode.Diplomatic,      "3  Diplomasi"),
            (MapMode.Economy,         "4  Ekonomi"),
            (MapMode.CultureReligion, "5  Din/Kültür"),
        };

        foreach (var (mode, label) in modes)
        {
            var btn = new Button
            {
                Text = label,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            };
            btn.AddThemeFontOverride("font", _serifBoldFont);
            btn.AddThemeFontSizeOverride("font_size", 13);
            MapMode captured = mode;
            btn.Pressed += () => ApplyMapMode(captured);
            hbox.AddChild(btn);
            _modeButtons[mode] = btn;
        }

        anchorBox.AddChild(barPanel);
        UpdateModeButtonStyles();
    }

    private void UpdateModeButtonStyles()
    {
        var activeStyle = CreateVictorianPanelStyle(
            new Color(0.58f, 0.44f, 0.20f, 0.98f),
            new Color(0.95f, 0.82f, 0.48f, 1.0f),
            radius: 4, padX: 10, padY: 5);
        activeStyle.ShadowSize = 0;

        var idleStyle = CreateVictorianPanelStyle(
            new Color(0.18f, 0.15f, 0.12f, 0.92f),
            new Color(0.45f, 0.37f, 0.24f, 0.75f),
            radius: 4, padX: 10, padY: 5);
        idleStyle.ShadowSize = 0;

        var hoverStyle = CreateVictorianPanelStyle(
            new Color(0.28f, 0.22f, 0.16f, 0.95f),
            new Color(0.80f, 0.66f, 0.38f, 0.90f),
            radius: 4, padX: 10, padY: 5);
        hoverStyle.ShadowSize = 0;

        foreach (var kv in _modeButtons)
        {
            bool active = kv.Key == _currentMapMode;
            var btn = kv.Value;
            btn.AddThemeStyleboxOverride("normal", active ? activeStyle : idleStyle);
            btn.AddThemeStyleboxOverride("hover", active ? activeStyle : hoverStyle);
            btn.AddThemeStyleboxOverride("pressed", activeStyle);
            btn.AddThemeColorOverride("font_color", active ? new Color(1f, 0.97f, 0.88f) : new Color(0.88f, 0.83f, 0.72f));
            btn.AddThemeColorOverride("font_hover_color", new Color(1f, 0.97f, 0.88f));
        }
    }

    private void UpdateLegendForMode(MapMode mode)
    {
        foreach (Node ch in _legendRow.GetChildren())
            ch.QueueFree();

        (string Text, Color Swatch)[] items = mode switch
        {
            MapMode.Terrain => new[]
            {
                ("Ova", new Color(0.77f, 0.79f, 0.64f)),
                ("Orman", new Color(0.50f, 0.61f, 0.45f)),
                ("Bozkır", new Color(0.82f, 0.77f, 0.60f)),
                ("Çöl", new Color(0.89f, 0.82f, 0.65f)),
                ("Dağlık", new Color(0.67f, 0.59f, 0.49f)),
                ("Tundra/Kar", new Color(0.92f, 0.92f, 0.88f)),
            },
            MapMode.Diplomatic => new[]
            {
                ("Seçili Devlet", new Color(0.22f, 0.64f, 0.34f)),
                ("Müttefik / Dost", new Color(0.24f, 0.56f, 0.82f)),
                ("Rakip / Hasım", new Color(0.78f, 0.24f, 0.22f)),
                ("Tarafsız", new Color(0.77f, 0.74f, 0.67f)),
            },
            MapMode.Economy => new[]
            {
                ("Düşük Refah", new Color(0.76f, 0.56f, 0.42f)),
                ("Orta Refah", new Color(0.84f, 0.78f, 0.44f)),
                ("Zengin", new Color(0.24f, 0.64f, 0.38f)),
                ("Ticaret Merkezi", new Color(0.14f, 0.52f, 0.48f)),
            },
            MapMode.CultureReligion => new[]
            {
                ("Katolik", new Color(0.84f, 0.72f, 0.30f)),
                ("Protestan", new Color(0.32f, 0.52f, 0.74f)),
                ("Ortodoks", new Color(0.62f, 0.42f, 0.68f)),
                ("Sünni", new Color(0.28f, 0.58f, 0.38f)),
                ("Şii", new Color(0.22f, 0.56f, 0.56f)),
                ("Hindu", new Color(0.84f, 0.50f, 0.24f)),
                ("Doğu Asya", new Color(0.76f, 0.34f, 0.32f)),
            },
            _ => Array.Empty<(string, Color)>(),
        };

        _legendPanel.Visible = items.Length > 0;
        foreach (var (text, col) in items)
        {
            var item = new HBoxContainer();
            item.AddThemeConstantOverride("separation", 5);
            var sw = new ColorRect
            {
                CustomMinimumSize = new Vector2(12, 12),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                Color = col,
            };
            var lbl = new Label { Text = text };
            lbl.AddThemeFontOverride("font", _serifFont);
            lbl.AddThemeFontSizeOverride("font_size", 12);
            lbl.AddThemeColorOverride("font_color", new Color(0.93f, 0.89f, 0.80f));
            item.AddChild(sw);
            item.AddChild(lbl);
            _legendRow.AddChild(item);
        }
    }

    private void BuildProvinceInfoPanel()
    {
        _infoCard = new PanelContainer
        {
            Name = "ProvinceInfoCard",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _infoCard.AnchorLeft = 0f;
        _infoCard.AnchorRight = 0f;
        _infoCard.AnchorTop = 0f;
        _infoCard.AnchorBottom = 0f;
        _infoCard.OffsetLeft = 18f;
        _infoCard.OffsetTop = 18f;
        _infoCard.OffsetRight = 356f;
        _infoCard.OffsetBottom = 420f;

        _infoCard.AddThemeStyleboxOverride("panel", CreateVictorianPanelStyle(
            new Color(0.115f, 0.095f, 0.075f, 0.94f),
            new Color(0.78f, 0.64f, 0.37f, 0.95f),
            radius: 8, padX: 16, padY: 14));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        _infoCard.AddChild(vbox);

        // Üst Başlık: Renk Arması + Ülke Adı + Kapat Butonu
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);

        _infoCrestSwatch = new ColorRect
        {
            CustomMinimumSize = new Vector2(22, 34),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            Color = Colors.Gold,
        };
        headerRow.AddChild(_infoCrestSwatch);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 1);
        _infoCountryTitle = new Label { Text = "Devlet Adı", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _infoCountryTitle.AddThemeFontOverride("font", _serifBoldFont);
        _infoCountryTitle.AddThemeFontSizeOverride("font_size", 18);
        _infoCountryTitle.AddThemeColorOverride("font_color", new Color(0.98f, 0.93f, 0.78f));

        _infoProvinceSub = new Label { Text = "Vilayet Adı" };
        _infoProvinceSub.AddThemeFontOverride("font", _serifFont);
        _infoProvinceSub.AddThemeFontSizeOverride("font_size", 14);
        _infoProvinceSub.AddThemeColorOverride("font_color", new Color(0.82f, 0.76f, 0.64f));

        titleCol.AddChild(_infoCountryTitle);
        titleCol.AddChild(_infoProvinceSub);
        headerRow.AddChild(titleCol);

        var closeBtn = new Button
        {
            Text = "✕",
            Flat = true,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        closeBtn.AddThemeFontSizeOverride("font_size", 16);
        closeBtn.AddThemeColorOverride("font_color", new Color(0.85f, 0.78f, 0.66f));
        closeBtn.Pressed += ClearSelection;
        headerRow.AddChild(closeBtn);
        vbox.AddChild(headerRow);

        vbox.AddChild(new HSeparator());

        // Bilgi Satırları
        _infoCapitalVal   = AddInfoRow(vbox, "Şehir / Merkez:");
        _infoProvCountVal = AddInfoRow(vbox, "Devlet Eyaleti:");
        _infoTerrainVal   = AddInfoRow(vbox, "Coğrafi Arazi:");
        _infoReligionVal  = AddInfoRow(vbox, "1792 Din/Kültür:");
        _infoPopVal       = AddInfoRow(vbox, "Tahmini Nüfus:");
        _infoEconVal      = AddInfoRow(vbox, "Refah Endeksi:");

        _infoEconBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 50,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 10),
        };
        var barBg = new StyleBoxFlat { BgColor = new Color(0.20f, 0.17f, 0.13f, 1f), CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        var barFill = new StyleBoxFlat { BgColor = new Color(0.76f, 0.62f, 0.28f, 1f), CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 };
        _infoEconBar.AddThemeStyleboxOverride("background", barBg);
        _infoEconBar.AddThemeStyleboxOverride("fill", barFill);
        vbox.AddChild(_infoEconBar);

        vbox.AddChild(new HSeparator());

        _infoDipSummary = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _infoDipSummary.AddThemeFontOverride("font", _serifFont);
        _infoDipSummary.AddThemeFontSizeOverride("font_size", 13);
        _infoDipSummary.AddThemeColorOverride("font_color", new Color(0.88f, 0.84f, 0.74f));
        vbox.AddChild(_infoDipSummary);

        // Alt Aksiyon Butonları
        var btnRow = new HBoxContainer();
        btnRow.AddThemeConstantOverride("separation", 8);

        var focusBtn = CreateActionButton("Ülkeye Odaklan");
        focusBtn.Pressed += () =>
        {
            if (_selectedCountryId > 0 && _countriesById.TryGetValue(_selectedCountryId, out var ci))
                _camera.FocusOn(ci.Center, Mathf.Max(_camera.Zoom.X, 1.85f));
        };
        btnRow.AddChild(focusBtn);

        var dipBtn = CreateActionButton("Diplomatik Görünüm");
        dipBtn.Pressed += () => ApplyMapMode(MapMode.Diplomatic);
        btnRow.AddChild(dipBtn);

        vbox.AddChild(btnRow);
        _uiLayer.AddChild(_infoCard);
    }

    private Label AddInfoRow(VBoxContainer parent, string keyText)
    {
        var row = new HBoxContainer();
        var kLbl = new Label
        {
            Text = keyText,
            CustomMinimumSize = new Vector2(126, 0),
        };
        kLbl.AddThemeFontOverride("font", _serifFont);
        kLbl.AddThemeFontSizeOverride("font_size", 13);
        kLbl.AddThemeColorOverride("font_color", new Color(0.74f, 0.68f, 0.58f));

        var vLbl = new Label
        {
            Text = "-",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        vLbl.AddThemeFontOverride("font", _serifBoldFont);
        vLbl.AddThemeFontSizeOverride("font_size", 13);
        vLbl.AddThemeColorOverride("font_color", new Color(0.96f, 0.92f, 0.84f));

        row.AddChild(kLbl);
        row.AddChild(vLbl);
        parent.AddChild(row);
        return vLbl;
    }

    private Button CreateActionButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        btn.AddThemeFontOverride("font", _serifBoldFont);
        btn.AddThemeFontSizeOverride("font_size", 12);
        var normal = CreateVictorianPanelStyle(new Color(0.24f, 0.19f, 0.13f, 0.95f), new Color(0.74f, 0.60f, 0.34f, 0.90f), 4, 8, 6);
        normal.ShadowSize = 0;
        var hover = CreateVictorianPanelStyle(new Color(0.36f, 0.28f, 0.18f, 0.98f), new Color(0.94f, 0.80f, 0.46f, 1.0f), 4, 8, 6);
        hover.ShadowSize = 0;
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", hover);
        btn.AddThemeColorOverride("font_color", new Color(0.98f, 0.94f, 0.84f));
        return btn;
    }

    private void PopulateProvinceInfoPanel(ProvinceMeta meta)
    {
        _countriesById.TryGetValue(meta.CountryId, out var ci);
        _infoCrestSwatch.Color = meta.PoliticalColor;
        _infoCountryTitle.Text = meta.Country;
        _infoProvinceSub.Text = string.IsNullOrWhiteSpace(meta.Name) ? "Merkez Eyalet" : $"Vilayet: {meta.Name}";
        _infoCapitalVal.Text = !string.IsNullOrWhiteSpace(meta.Capital)
            ? meta.Capital
            : (!string.IsNullOrWhiteSpace(ci?.CapitalCity) ? $"{ci.CapitalCity} (Devlet Başkenti)" : "Yerel Yönetim");
        _infoProvCountVal.Text = ci != null ? $"{ci.ProvinceCount} vilayet (Top. ~{FormatPop(ci.TotalPopK)})" : "1 vilayet";
        _infoTerrainVal.Text = meta.TerrainLabel;
        _infoReligionVal.Text = meta.ReligionSphere;
        _infoPopVal.Text = FormatPop(meta.EstimatedPopK);
        _infoEconVal.Text = $"{meta.EconomyScore} / 100";
        _infoEconBar.Value = meta.EconomyScore;

        var (allies, rivals) = GetCountryDiplomaticLists(meta.Country);
        string allyTxt = allies.Count > 0 ? string.Join(", ", allies) : "Resmi müttefik yok";
        string rivalTxt = rivals.Count > 0 ? string.Join(", ", rivals) : "Belirgin büyük hasım yok";
        _infoDipSummary.Text = $"1792 Diplomasi\n• Dost / Müttefik: {allyTxt}\n• Rakip / Hasım: {rivalTxt}";

        _infoCard.Visible = true;
    }

    private static string FormatPop(int popK)
    {
        if (popK >= 1000)
            return $"{popK / 1000f:0.0} Milyon";
        return $"{popK} Bin";
    }

    private void ClearSelection()
    {
        _selectedId = -1;
        _selectedCountryId = -1;
        _landMaterial.SetShaderParameter("selected_id", -1);
        _landMaterial.SetShaderParameter("selected_country_id", -1);
        _outlineNode.SetSelected(null, null);
        _infoCard.Visible = false;
        if (_currentMapMode == MapMode.Diplomatic)
            RebuildLutForCurrentMode();
        UpdateStatusLabel();
    }

    // ==================== GİRDİ & EKRAN GÜNCELLEME ====================

    public override void _Process(double delta)
    {
        _timeSec += (float)delta;
        _oceanMaterial.SetShaderParameter("time_sec", _timeSec);

        // Fare HUD üzerindeyse harita hover'ını temizle
        if (GetViewport().GuiGetHoveredControl() != null)
        {
            if (_hoveredId != -1)
            {
                _hoveredId = -1;
                _landMaterial.SetShaderParameter("hovered_id", -1);
                _outlineNode.SetHover(null);
            }
        }
        else
        {
            int newHover = SampleProvinceIdAt(GetGlobalMousePosition());
            if (newHover != _hoveredId)
            {
                _hoveredId = newHover;
                _landMaterial.SetShaderParameter("hovered_id", _hoveredId);
                _outlineNode.SetHover(_hoveredId >= 2 && _provincesById.TryGetValue(_hoveredId, out var pm) ? pm.Rings : null);
                if (_currentMapMode == MapMode.Diplomatic && _selectedCountryId <= 0)
                    RebuildLutForCurrentMode();
                UpdateStatusLabel();
            }
        }

        // Kamera yatayda hareket ettiğinde etiket/pusula sarmalamasını güncelle
        float camX = _camera.Position.X;
        bool zoomChanged = Mathf.Abs(_camera.Zoom.X - _lastZoom) > 0.008f;
        bool camMovedEnough = float.IsNaN(_lastWrapCamX) || Mathf.Abs(camX - _lastWrapCamX) > 40f;

        if (zoomChanged)
            UpdateVisualsForZoom(force: false);
        else if (camMovedEnough)
            UpdateWrappedDynamicPositions(camX);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Klavye kısayolları: 1-5 Harita Modları, Esc Seçimi Kapat
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Key1: ApplyMapMode(MapMode.Political); return;
                case Key.Key2: ApplyMapMode(MapMode.Terrain); return;
                case Key.Key3: ApplyMapMode(MapMode.Diplomatic); return;
                case Key.Key4: ApplyMapMode(MapMode.Economy); return;
                case Key.Key5: ApplyMapMode(MapMode.CultureReligion); return;
                case Key.Escape: ClearSelection(); return;
            }
        }

        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (GetViewport().GuiGetHoveredControl() != null)
                return;

            int pid = SampleProvinceIdAt(GetGlobalMousePosition());
            if (pid >= 2 && _provincesById.TryGetValue(pid, out var pm))
            {
                _selectedId = pid;
                _selectedCountryId = pm.CountryId;
                _landMaterial.SetShaderParameter("selected_id", _selectedId);
                _landMaterial.SetShaderParameter("selected_country_id", _selectedCountryId);

                var countryRings = _countriesById.TryGetValue(pm.CountryId, out var ci) ? ci.BorderRings : null;
                _outlineNode.SetSelected(pm.Rings, countryRings);
                PopulateProvinceInfoPanel(pm);

                if (_currentMapMode == MapMode.Diplomatic)
                    RebuildLutForCurrentMode();
                UpdateStatusLabel();
            }
            else if (pid <= 1)
            {
                ClearSelection();
            }
        }
    }

    /// <summary>
    /// 180° Pasifik boyunca kesintisiz O(1) vilayet örneklemesi.
    /// </summary>
    private int SampleProvinceIdAt(Vector2 worldPt)
    {
        if (_idMapImage == null) return 0;
        float wrappedX = Mathf.PosMod(worldPt.X, _worldW);
        float u = wrappedX / _worldW;
        float v = (worldPt.Y + _topMargin) / (_worldH + _topMargin);
        if (v < 0f || v >= 1f) return 0;

        int px = Mathf.Clamp((int)(u * _idTexW), 0, _idTexW - 1);
        int py = Mathf.Clamp((int)(v * _idTexH), 0, _idTexH - 1);
        Color c = _idMapImage.GetPixel(px, py);
        return c.R8 + (c.G8 << 8);
    }

    private float WrapXNearCamera(float baseX, float camX)
    {
        float dx = baseX - camX;
        if (dx > _worldW * 0.5f) return baseX - _worldW;
        if (dx < -_worldW * 0.5f) return baseX + _worldW;
        return baseX;
    }

    private float WrapOffsetNearCamera(float centerX, float camX)
    {
        float dx = centerX - camX;
        if (dx > _worldW * 0.5f) return -_worldW;
        if (dx < -_worldW * 0.5f) return _worldW;
        return 0f;
    }

    private void UpdateWrappedDynamicPositions(float camX)
    {
        _lastWrapCamX = camX;

        foreach (var comp in _compassEntries)
            comp.Node.Position = new Vector2(WrapXNearCamera(comp.BasePos.X, camX), comp.BasePos.Y);

        foreach (var sea in _seaLabelEntries)
            sea.CurvedLabel.Position = new Vector2(WrapOffsetNearCamera(sea.SpineCenterX, camX), 0f);

        foreach (var ce in _countryLabelEntries)
        {
            if (ce.CurvedLabel != null)
                ce.CurvedLabel.Position = new Vector2(WrapOffsetNearCamera(ce.SpineCenterX, camX), 0f);
        }

        // Yakınlaştırma katmanındaki etiketler (şehirler, küçük devletler, vilayetler) kamera geçince yeniden hizalansın
        UpdateVisualsForZoom(force: true);
    }

    private void UpdateVisualsForZoom(bool force)
    {
        float z = Mathf.Max(_camera.Zoom.X, 0.2f);
        float camX = _camera.Position.X;
        if (!force && Mathf.Abs(z - _lastZoom) < 0.008f) return;
        _lastZoom = z;
        _lastWrapCamX = camX;

        _landMaterial.SetShaderParameter("zoom_level", z);

        // GPU vektör sınır & nehir kalınlıkları
        float borderScale = Mathf.Clamp(1.0f / Mathf.Pow(z, 0.58f), 0.30f, 1.45f);
        _countryBorderMat.SetShaderParameter("width_scale", borderScale);
        _internalBorderMat.SetShaderParameter("width_scale", Mathf.Clamp(1.0f / Mathf.Pow(z, 0.55f), 0.25f, 1.25f));
        _internalBorderMat.SetShaderParameter("opacity_scale", Mathf.Clamp((z - 0.65f) / 0.85f, 0.22f, 0.82f));

        float riverScale = Mathf.Clamp(1.0f / Mathf.Pow(z, 0.48f), 0.36f, 1.35f);
        _majorRiverMat?.SetShaderParameter("width_scale", riverScale);
        _minorRiverMat?.SetShaderParameter("width_scale", riverScale);
        _minorRiverMat?.SetShaderParameter("opacity_scale", Mathf.Clamp((z - 0.85f) / 0.70f, 0.0f, 0.78f));

        _outlineNode.SetZoom(z);

        float mtnAlpha = Mathf.Clamp((z - 0.45f) / 0.65f, 0.32f, 0.88f);
        foreach (var mn in _mountainNodes)
            mn.Modulate = new Color(1, 1, 1, mtnAlpha);

        // Pusula gülleri (sarmalı)
        foreach (var comp in _compassEntries)
        {
            comp.Node.Position = new Vector2(WrapXNearCamera(comp.BasePos.X, camX), comp.BasePos.Y);
            comp.Node.Modulate = new Color(1, 1, 1, Mathf.Clamp(1.05f - (z - 1.3f) * 0.42f, 0.16f, 0.95f));
        }

        // Deniz ve Okyanus Kavisli İsimleri (zoom katmanına göre yumuşak geçiş)
        foreach (var sea in _seaLabelEntries)
        {
            sea.CurvedLabel.Position = new Vector2(WrapOffsetNearCamera(sea.SpineCenterX, camX), 0f);
            float alpha = sea.Tier switch
            {
                1 => Mathf.Clamp(1.05f - (z - 1.55f) * 0.38f, 0.18f, 0.92f), // Okyanuslar uzaktan net, çok yakında hafifler
                2 => Mathf.Clamp((z - 0.38f) / 0.40f, 0.25f, 0.90f) * Mathf.Clamp(1.25f - (z - 2.8f) * 0.22f, 0.40f, 1.0f),
                _ => Mathf.Clamp((z - 1.05f) / 0.50f, 0.0f, 0.88f),          // Ege, Adriyatik, Basra, Manş yakınlaşınca belirir
            };
            sea.CurvedLabel.Visible = alpha > 0.04f;
            sea.CurvedLabel.Modulate = new Color(1, 1, 1, alpha);
        }

        // 1. Kavisli büyük imparatorluk isimleri
        float curvedAlpha = Mathf.Clamp(1.06f - (z - 2.35f) * 0.24f, 0.38f, 1.0f);
        foreach (var ce in _countryLabelEntries)
        {
            if (ce.CurvedLabel != null)
            {
                ce.CurvedLabel.Position = new Vector2(WrapOffsetNearCamera(ce.SpineCenterX, camX), 0f);
                ce.CurvedLabel.Modulate = new Color(1, 1, 1, curvedAlpha);
                ce.CurvedLabel.Visible = true;
            }
        }

        var occupiedRects = new List<Rect2>(360);
        float invZ = 1f / z;

        // 2. Başkentler ve şehirler (öncelikli yerleştirme + sarmalı X)
        float capZoom = 0.86f;
        float cityZoom = 1.34f;
        float markerScale = Mathf.Clamp(1.0f / Mathf.Pow(z, 0.56f), 0.30f, 1.25f);
        float labelWorldScale = Mathf.Clamp(0.46f / Mathf.Pow(z, 0.72f), 0.11f, 0.56f);

        foreach (var c in _cityEntries)
        {
            float wx = WrapXNearCamera(c.Anchor.X, camX);
            Vector2 wAnchor = new(wx, c.Anchor.Y);

            bool showMarker = c.IsCountryCapital ? z >= capZoom : z >= cityZoom;
            c.Marker.Visible = showMarker;
            if (!showMarker)
            {
                c.LabelNode.Visible = false;
                continue;
            }

            c.Marker.Position = wAnchor;
            c.Marker.Scale = new Vector2(markerScale, markerScale);
            float mAlpha = c.IsCountryCapital
                ? Mathf.Clamp((z - capZoom) / 0.32f, 0.15f, 1.0f)
                : Mathf.Clamp((z - cityZoom) / 0.32f, 0.15f, 0.94f);
            c.Marker.Modulate = new Color(1, 1, 1, mAlpha);

            c.LabelNode.Scale = new Vector2(labelWorldScale, labelWorldScale);
            Vector2 sz = c.LabelNode.GetMinimumSize() * labelWorldScale;
            float offset = (c.IsCountryCapital ? 6.4f : 4.6f) * markerScale;

            if (PlaceLabelSmart(wAnchor, sz, offset, 2.2f * invZ, occupiedRects, out Vector2 placedPos))
            {
                c.LabelNode.Position = placedPos;
                c.LabelNode.Visible = true;
                c.LabelNode.Modulate = new Color(1, 1, 1, mAlpha);
            }
            else
            {
                c.LabelNode.Visible = false;
            }
        }

        // 3. Küçük devlet isimleri
        float minorZoom = 1.22f;
        float minorScale = Mathf.Clamp(0.42f / Mathf.Pow(z, 0.68f), 0.11f, 0.48f);
        foreach (var ce in _countryLabelEntries)
        {
            if (ce.FlatLabel == null) continue;
            if (z < minorZoom && !ce.IsMajor)
            {
                ce.FlatLabel.Visible = false;
                continue;
            }

            float wx = WrapXNearCamera(ce.Anchor.X, camX);
            ce.FlatLabel.Scale = new Vector2(minorScale, minorScale);
            Vector2 sz = ce.LabelSize * minorScale;
            var rect = new Rect2(new Vector2(wx - sz.X * 0.5f, ce.Anchor.Y - sz.Y * 0.5f), sz);
            if (!OverlapsAny(rect, 2.0f * invZ, occupiedRects))
            {
                occupiedRects.Add(rect);
                ce.FlatLabel.Position = rect.Position;
                ce.FlatLabel.Visible = true;
                float a = ce.IsMajor ? 0.95f : Mathf.Clamp((z - minorZoom) / 0.36f, 0.15f, 0.92f);
                ce.FlatLabel.Modulate = new Color(1, 1, 1, a);
            }
            else
            {
                ce.FlatLabel.Visible = false;
            }
        }

        // 4. Vilayet / Eyalet İsimleri (Yakınlaştırma hiyerarşisi: büyük eyaletler >= 1.55x, küçükler >= 2.25x)
        float provScale = Mathf.Clamp(0.38f / Mathf.Pow(z, 0.72f), 0.095f, 0.34f);
        foreach (var pe in _provinceLabelEntries)
        {
            float reqZoom = pe.Area >= 1800f ? 1.52f : (pe.Area >= 650f ? 1.88f : 2.35f);
            if (z < reqZoom)
            {
                pe.LabelNode.Visible = false;
                continue;
            }

            float wx = WrapXNearCamera(pe.Anchor.X, camX);
            pe.LabelNode.Scale = new Vector2(provScale, provScale);
            Vector2 sz = pe.LabelNode.GetMinimumSize() * provScale;

            // Eyalet yazısı vilayet genişliğinin %135'inden çok büyükse ekranda taşmasın
            if (sz.X > pe.Span * 1.45f && z < 3.6f)
            {
                pe.LabelNode.Visible = false;
                continue;
            }

            var rect = new Rect2(new Vector2(wx - sz.X * 0.5f, pe.Anchor.Y - sz.Y * 0.5f), sz);
            if (!OverlapsAny(rect, 2.4f * invZ, occupiedRects))
            {
                occupiedRects.Add(rect);
                pe.LabelNode.Position = rect.Position;
                pe.LabelNode.Visible = true;
                float a = Mathf.Clamp((z - reqZoom) / 0.45f, 0.10f, 0.80f);
                pe.LabelNode.Modulate = new Color(1, 1, 1, a);
            }
            else
            {
                pe.LabelNode.Visible = false;
            }
        }
    }

    private static bool PlaceLabelSmart(Vector2 anchor, Vector2 sz, float offset, float pad, List<Rect2> occupied, out Vector2 placed)
    {
        Vector2[] candidates =
        {
            new(anchor.X + offset,             anchor.Y - sz.Y * 0.52f),
            new(anchor.X - sz.X - offset,      anchor.Y - sz.Y * 0.52f),
            new(anchor.X - sz.X * 0.5f,        anchor.Y - sz.Y - offset * 0.9f),
            new(anchor.X - sz.X * 0.5f,        anchor.Y + offset * 0.85f),
            new(anchor.X + offset * 0.8f,      anchor.Y - sz.Y - offset * 0.45f),
            new(anchor.X - sz.X - offset*0.8f, anchor.Y + offset * 0.45f),
        };
        foreach (var pos in candidates)
        {
            var r = new Rect2(pos, sz);
            if (!OverlapsAny(r, pad, occupied))
            {
                occupied.Add(r);
                placed = pos;
                return true;
            }
        }
        placed = Vector2.Zero;
        return false;
    }

    private static bool OverlapsAny(Rect2 r, float pad, List<Rect2> occupied)
    {
        var expanded = r.Grow(pad);
        for (int i = 0; i < occupied.Count; i++)
            if (expanded.Intersects(occupied[i])) return true;
        return false;
    }

    private void UpdateStatusLabel()
    {
        string modeName = _currentMapMode switch
        {
            MapMode.Political => "Siyasi",
            MapMode.Terrain => "Fiziki/Arazi",
            MapMode.Diplomatic => "Diplomatik",
            MapMode.Economy => "Ekonomi",
            MapMode.CultureReligion => "Din/Kültür",
            _ => "Siyasi",
        };

        string selText = _selectedId >= 2 && _provincesById.TryGetValue(_selectedId, out var sp)
            ? $"Seçili: {sp.Country} — {sp.Name}"
            : "Vilayet seçmek için tıklayın";

        string hovText = _hoveredId >= 2 && _provincesById.TryGetValue(_hoveredId, out var hp)
            ? $" | Üzerinde: {hp.Country} ({hp.Name} • {hp.TerrainLabel})"
            : (_hoveredId == 1 ? " | Sahipsiz / Sömürgeleştirilmemiş Kara" : " | Açık Deniz");

        _statusLabel.Text = $"1792 Vektör GPU Atlas [{modeName}] | {selText}{hovText} | Modlar: 1-5 • Zoom: {_camera.Zoom.X:0.00}x";
    }

    // ==================== GEOMETRİ & PROJEKSİYON YARDIMCILARI ====================

    private static void AppendTriangulatedRing(Vector2[] pts, int provId, int countryId, List<Vector2> outVerts, List<Vector2> outUvs)
    {
        if (pts.Length < 3) return;
        int[] indices = Geometry2D.TriangulatePolygon(pts);
        if (indices == null || indices.Length < 3) return;

        var idUv = new Vector2(provId, countryId);
        for (int i = 0; i < indices.Length; i++)
        {
            outVerts.Add(pts[indices[i]]);
            outUvs.Add(idUv);
        }
    }

    private static void AppendRibbonPolyline(
        Vector2[] pts, bool closed, float halfWidth, float alpha, float tint,
        List<Vector2> outVerts, List<Vector2> outDirs, List<Color> outCols)
    {
        int n = pts.Length;
        int segCount = closed ? n : n - 1;
        if (segCount < 1) return;

        var colNeg = new Color(0.0f, alpha, tint, 1.0f);
        var colPos = new Color(1.0f, alpha, tint, 1.0f);

        for (int i = 0; i < segCount; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % n];
            Vector2 d = b - a;
            float len = d.Length();
            if (len < 0.02f) continue;

            Vector2 normal = new Vector2(-d.Y / len, d.X / len) * halfWidth;
            Vector2 ext = (d / len) * (halfWidth * 0.42f);

            Vector2 pa = a - ext;
            Vector2 pb = b + ext;

            outVerts.Add(pa); outDirs.Add(-normal); outCols.Add(colNeg);
            outVerts.Add(pa); outDirs.Add( normal); outCols.Add(colPos);
            outVerts.Add(pb); outDirs.Add( normal); outCols.Add(colPos);

            outVerts.Add(pa); outDirs.Add(-normal); outCols.Add(colNeg);
            outVerts.Add(pb); outDirs.Add( normal); outCols.Add(colPos);
            outVerts.Add(pb); outDirs.Add(-normal); outCols.Add(colNeg);
        }
    }

    private static ArrayMesh BuildRibbonMesh(List<Vector2> verts, List<Vector2> dirs, List<Color> cols)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV]  = dirs.ToArray();
        arrays[(int)Mesh.ArrayType.Color]  = cols.ToArray();

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static float ComputePolygonArea(Vector2[] pts)
    {
        float area2 = 0f;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % pts.Length];
            area2 += a.X * b.Y - b.X * a.Y;
        }
        return Mathf.Abs(area2) * 0.5f;
    }

    private static Vector2 ComputeInteriorPoint(Vector2[] pts, out float spanX)
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        Vector2 sum = Vector2.Zero;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 p = pts[i];
            sum += p;
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
        }
        spanX = Mathf.Max(maxX - minX, 1f);
        Vector2 centroid = sum / pts.Length;
        if (Geometry2D.IsPointInPolygon(centroid, pts))
            return centroid;

        Vector2 bboxCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        if (Geometry2D.IsPointInPolygon(bboxCenter, pts))
            return bboxCenter;

        // İçbükey vilayetler için 5x5 ızgarada en merkezi iç noktayı bul
        Vector2 best = bboxCenter;
        float bestDist = float.MaxValue;
        for (int gx = 1; gx <= 5; gx++)
        {
            for (int gy = 1; gy <= 5; gy++)
            {
                Vector2 cand = new(Mathf.Lerp(minX, maxX, gx / 6f), Mathf.Lerp(minY, maxY, gy / 6f));
                if (Geometry2D.IsPointInPolygon(cand, pts))
                {
                    float d = cand.DistanceSquaredTo(bboxCenter);
                    if (d < bestDist) { bestDist = d; best = cand; }
                }
            }
        }
        return best;
    }

    private Vector2 ProjectMiller(float lon, float lat)
    {
        float x = (lon + 180f) / 360f * _worldW;
        float myTop = MillerY(78f), myBot = MillerY(-56f);
        float y = (myTop - MillerY(lat)) / (myTop - myBot) * _worldH;
        return new Vector2(x, y);
    }

    private (float Lon, float Lat) WorldToLonLat(float x, float y)
    {
        float wx = Mathf.PosMod(x, _worldW);
        float lon = (wx / _worldW) * 360f - 180f;
        float myTop = MillerY(78f), myBot = MillerY(-56f);
        float my = myTop - (y / _worldH) * (myTop - myBot);
        float latRad = 2.5f * (Mathf.Atan(Mathf.Exp(0.8f * my)) - Mathf.Pi * 0.25f);
        return (lon, Mathf.RadToDeg(latRad));
    }

    private static float MillerY(float latDeg)
    {
        float lat = Mathf.DegToRad(Mathf.Clamp(latDeg, -80f, 84f));
        return 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi * 0.25f + 0.4f * lat));
    }

    private static Vector2[] ParsePointArray(JsonElement arr)
    {
        int len = arr.GetArrayLength();
        var pts = new Vector2[len];
        int i = 0;
        foreach (var pt in arr.EnumerateArray())
            pts[i++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());
        return pts;
    }

    private static Image LoadRawImage(string resPath)
    {
        var img = new Image();
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (img.Load(globalPath) == Error.Ok)
            return img;

        var tex = ResourceLoader.Load<Texture2D>(resPath);
        return tex.GetImage();
    }

    private static ImageTexture CreatePaperGrainTexture(int size)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var rng = new Random(1792);
        var buf = new float[size, size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                buf[x, y] = (float)rng.NextDouble();

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float avg = (buf[x, y] * 2f + buf[(x + 1) % size, y] + buf[(x + size - 1) % size, y]
                           + buf[x, (y + 1) % size] + buf[x, (y + size - 1) % size]) / 6f;
                float fine = buf[(x * 3) % size, (y * 3) % size];
                float v = Mathf.Clamp(avg * 0.70f + fine * 0.30f, 0f, 1f);
                img.SetPixel(x, y, new Color(v, v, v, 1f));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }

    // ==================== ÖZEL ÇİZİM DÜĞÜMLERİ ====================

    private partial class ProvinceOutlineNode : Node2D
    {
        public float WorldWidth = 8000f;
        private List<Vector2[]>? _hoverRings;
        private List<Vector2[]>? _selectedRings;
        private List<Vector2[]>? _selectedCountryRings;
        private float _zoom = 1f;

        public void SetHover(List<Vector2[]>? rings) { _hoverRings = rings; QueueRedraw(); }
        public void SetSelected(List<Vector2[]>? provRings, List<Vector2[]>? countryRings)
        {
            _selectedRings = provRings;
            _selectedCountryRings = countryRings;
            QueueRedraw();
        }
        public void SetZoom(float z) { _zoom = Mathf.Max(z, 0.2f); QueueRedraw(); }

        public override void _Draw()
        {
            float[] offsets = { -WorldWidth, 0f, WorldWidth };
            foreach (float ox in offsets)
            {
                DrawSetTransform(new Vector2(ox, 0f), 0f, Vector2.One);

                // Seçili ülkenin dış sınırı (zarif sıcak parşömen-altın çerçeve)
                if (_selectedCountryRings != null)
                {
                    float wOuter = Mathf.Clamp(3.0f / Mathf.Pow(_zoom, 0.56f), 0.70f, 3.8f);
                    float wInner = Mathf.Clamp(1.35f / Mathf.Pow(_zoom, 0.56f), 0.35f, 1.9f);
                    DrawClosedRings(_selectedCountryRings, new Color(0.98f, 0.90f, 0.62f, 0.38f), wOuter);
                    DrawClosedRings(_selectedCountryRings, new Color(0.99f, 0.94f, 0.74f, 0.72f), wInner);
                }

                // Hover vilayet sınırı
                if (_hoverRings != null)
                {
                    float w = Mathf.Clamp(1.9f / Mathf.Pow(_zoom, 0.58f), 0.45f, 2.4f);
                    DrawClosedRings(_hoverRings, new Color(0.98f, 0.95f, 0.84f, 0.88f), w);
                }

                // Seçili vilayet kraliyet altını çift çerçevesi
                if (_selectedRings != null)
                {
                    float wOut = Mathf.Clamp(4.0f / Mathf.Pow(_zoom, 0.58f), 0.85f, 4.8f);
                    float wIn  = Mathf.Clamp(2.1f / Mathf.Pow(_zoom, 0.58f), 0.48f, 2.7f);
                    DrawClosedRings(_selectedRings, new Color(0.16f, 0.11f, 0.05f, 0.78f), wOut);
                    DrawClosedRings(_selectedRings, new Color(0.97f, 0.81f, 0.37f, 0.98f), wIn);
                }
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        private void DrawClosedRings(List<Vector2[]> rings, Color col, float width)
        {
            foreach (var r in rings)
            {
                if (r.Length < 3) continue;
                var closed = new Vector2[r.Length + 1];
                Array.Copy(r, closed, r.Length);
                closed[r.Length] = r[0];
                DrawPolyline(closed, col, width, antialiased: true);
            }
        }
    }

    private partial class BatchedMountainLinesNode : Node2D
    {
        public Vector2[] Points = Array.Empty<Vector2>();
        public Color[] Colors = Array.Empty<Color>();
        public override void _Draw()
        {
            if (Points.Length >= 2)
                DrawMultilineColors(Points, Colors, 1.35f, antialiased: true);
        }
    }

    private partial class CartographicMarker : Node2D
    {
        public bool IsCountryCapital;
        public bool IsMajor;
        public override void _Draw()
        {
            if (IsCountryCapital)
            {
                float r = IsMajor ? 4.8f : 3.9f;
                DrawCircle(Vector2.Zero, r + 1.8f, new Color(0.11f, 0.08f, 0.05f, 0.85f));
                DrawCircle(Vector2.Zero, r, new Color(0.95f, 0.84f, 0.54f, 0.98f));
                DrawCircle(Vector2.Zero, r * 0.52f, new Color(0.58f, 0.14f, 0.11f, 0.98f));
                DrawArc(Vector2.Zero, r + 0.6f, 0, Mathf.Tau, 24, new Color(0.98f, 0.94f, 0.82f, 0.88f), 0.75f, true);
            }
            else
            {
                float r = 2.6f;
                DrawCircle(Vector2.Zero, r + 1.1f, new Color(0.11f, 0.08f, 0.05f, 0.82f));
                DrawCircle(Vector2.Zero, r, new Color(0.96f, 0.92f, 0.82f, 0.95f));
                DrawCircle(Vector2.Zero, r * 0.42f, new Color(0.14f, 0.10f, 0.06f, 0.92f));
            }
        }
    }

    private partial class CompassRoseNode : Node2D
    {
        public float Radius = 60f;
        public Font SerifFont = null!;
        public override void _Draw()
        {
            var lineCol = new Color(0.93f, 0.89f, 0.78f, 0.22f);
            var boldCol = new Color(0.93f, 0.89f, 0.78f, 0.34f);
            var darkCol = new Color(0.12f, 0.18f, 0.22f, 0.26f);

            DrawArc(Vector2.Zero, Radius, 0, Mathf.Tau, 64, lineCol, 1.0f, true);
            DrawArc(Vector2.Zero, Radius * 0.86f, 0, Mathf.Tau, 64, lineCol, 0.7f, true);

            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.Tau / 16f;
                Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
                float rOut = (i % 4 == 0) ? Radius * 1.18f : (i % 2 == 0 ? Radius * 0.92f : Radius * 0.62f);
                DrawLine(Vector2.Zero, dir * rOut, (i % 4 == 0) ? boldCol : lineCol, (i % 4 == 0) ? 1.1f : 0.7f, true);
            }

            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.Pi * 0.5f - Mathf.Pi * 0.5f;
                Vector2 tip = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Radius * 0.85f);
                Vector2 left = new Vector2(Mathf.Cos(a - 0.35f), Mathf.Sin(a - 0.35f)) * (Radius * 0.20f);
                Vector2 right = new Vector2(Mathf.Cos(a + 0.35f), Mathf.Sin(a + 0.35f)) * (Radius * 0.20f);
                DrawColoredPolygon(new[] { Vector2.Zero, tip, left }, boldCol);
                DrawColoredPolygon(new[] { Vector2.Zero, tip, right }, darkCol);
            }

            if (SerifFont != null)
            {
                float rTxt = Radius * 1.28f;
                DrawString(SerifFont, new Vector2(-5, -rTxt + 5), "K", HorizontalAlignment.Left, -1, 13, boldCol);
                DrawString(SerifFont, new Vector2(-5,  rTxt + 7), "G", HorizontalAlignment.Left, -1, 13, boldCol);
                DrawString(SerifFont, new Vector2( rTxt - 4, 5), "D", HorizontalAlignment.Left, -1, 13, boldCol);
                DrawString(SerifFont, new Vector2(-rTxt - 6, 5), "B", HorizontalAlignment.Left, -1, 13, boldCol);
            }
        }
    }

    private partial class CurvedAtlasLabel : Node2D
    {
        public string Text = "";
        public Vector2[] Spine = Array.Empty<Vector2>();
        public Font Font = null!;
        public int FontSize = 24;
        public Color InkColor = new(0.11f, 0.08f, 0.05f, 0.96f);
        public Color HaloColor = new(0.95f, 0.92f, 0.84f, 0.65f);
        public float CharSpacingMul = 0.24f;
        public float HaloOffsetsScale = 1.0f;

        public override void _Draw()
        {
            if (string.IsNullOrEmpty(Text) || Spine.Length < 2 || Font == null) return;

            var pts = (Vector2[])Spine.Clone();
            if (pts[0].X > pts[^1].X) Array.Reverse(pts);

            var cum = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++)
                cum[i] = cum[i - 1] + pts[i - 1].DistanceTo(pts[i]);
            float totalLen = cum[^1];
            if (totalLen < 8f) return;

            float charSpacing = FontSize * CharSpacingMul;
            var widths = new float[Text.Length];
            float textWidth = 0f;
            for (int i = 0; i < Text.Length; i++)
            {
                widths[i] = Font.GetStringSize(Text[i].ToString(), HorizontalAlignment.Left, -1, FontSize).X;
                textWidth += widths[i];
                if (i < Text.Length - 1) textWidth += charSpacing;
            }

            float scale = textWidth > totalLen * 0.92f ? (totalLen * 0.92f) / textWidth : 1f;
            int effSize = Mathf.Max(7, Mathf.RoundToInt(FontSize * scale));
            float effSpacing = charSpacing * scale;
            float effWidth = textWidth * scale;
            float cursor = (totalLen - effWidth) * 0.5f;

            Vector2[] haloOffsets =
            {
                new(-1.2f, 0), new(1.2f, 0), new(0, -1.2f), new(0, 1.2f),
                new(-0.9f, -0.9f), new(0.9f, 0.9f),
            };

            for (int i = 0; i < Text.Length; i++)
            {
                float w = widths[i] * scale;
                float s = cursor + w * 0.5f;
                cursor += w + effSpacing;

                string ch = Text[i].ToString();
                if (string.IsNullOrWhiteSpace(ch)) continue;

                SamplePolyline(pts, cum, s, out Vector2 pos, out float angle);
                if (angle > Mathf.Pi * 0.5f) angle -= Mathf.Pi;
                if (angle < -Mathf.Pi * 0.5f) angle += Mathf.Pi;

                DrawSetTransform(pos, angle, Vector2.One);
                Vector2 basePt = new(-w * 0.5f, effSize * 0.34f);

                foreach (var ho in haloOffsets)
                    DrawString(Font, basePt + ho * HaloOffsetsScale, ch, HorizontalAlignment.Left, -1, effSize, HaloColor);
                DrawString(Font, basePt, ch, HorizontalAlignment.Left, -1, effSize, InkColor);
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        private static void SamplePolyline(Vector2[] pts, float[] cum, float dist, out Vector2 pos, out float angle)
        {
            dist = Mathf.Clamp(dist, 0f, cum[^1]);
            int idx = 0;
            while (idx < cum.Length - 2 && cum[idx + 1] < dist) idx++;
            float segLen = Mathf.Max(cum[idx + 1] - cum[idx], 0.0001f);
            float t = (dist - cum[idx]) / segLen;
            pos = pts[idx].Lerp(pts[idx + 1], t);
            Vector2 dir = pts[idx + 1] - pts[idx];
            angle = Mathf.Atan2(dir.Y, dir.X);
        }
    }
}
