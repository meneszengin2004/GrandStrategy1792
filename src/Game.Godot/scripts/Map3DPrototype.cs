using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace GrandStrategy.GodotClient;

/// <summary>
/// 3D Victoria 3 tarzi harita (v2):
/// - Temiz 8K tek piksel-tek sahip veri (Avustralya ve Amerika kabileleri temiz).
/// - 3D dalgali okyanus + sig kiyi turkuaz gecisi + parsomen toprak (id=1).
/// - 3D araziye oturan nehirler (rivers_1792.json).
/// - MSDF 3D egimli ulke isimleri ve yaklasinca acilan sehir/vilayet adlari.
/// - Tiklayarak vilayet secimi, WASD/Shift kamera sinirlari ve 1-2-3 harita modlari.
/// </summary>
public partial class Map3DPrototype : Node3D
{
    private const string Dir = "res://assets/map/clean/";
    private const float S = 0.1f;            // harita birimi -> 3D birim
    private const float WorldW = 8000f, WorldH = 5000f, Top = 280f;
    private const float HeightScale = 3.6f;

    private static readonly CultureInfo TrCulture = new("tr-TR");

    private Image _ids = null!, _terrain = null!, _coast = null!;
    private ShaderMaterial _land = null!;
    private readonly ShaderMaterial[] _borderMats = new ShaderMaterial[3];
    private ShaderMaterial? _riverMat;

    private readonly Dictionary<int, string> _names = new();
    private readonly Dictionary<int, Color> _provColors = new();
    private readonly List<Label3D> _countryLabels = new();
    private readonly List<Label3D> _seaLabels = new();
    private readonly Dictionary<int, Vector2> _provCenters = new();
    private readonly List<(Label3D Lbl, bool IsCapital)> _cityLabels = new();

    private Camera3D _cam = null!;
    private Label _statusLabel = null!;
    private PanelContainer _infoCard = null!;
    private Label _cardTitle = null!, _cardSub = null!, _cardMeta = null!;
    private Label _cardLore = null!;
    private readonly Dictionary<string, (string Tag, string Regime, int Tier, string Head, string Gov, string Note)> _countryMeta = new();
    private Image _modeLutImg = null!;
    private DirectionalLight3D _sun = null!;
    private float _seasonPhase = 0.025f; // 10 Ocak 1792 baslangici
    private static readonly string[] MonthsTr = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
    private ImageTexture _modeLutTex = null!;
    private readonly Dictionary<int, (bool Coastal, int NeighborCount)> _adjMeta = new();
    private Label _modeLabel = null!;

    private int _hoveredId = -1;
    private int _selectedId = -1;
    private int _mapMode = 2; // 0: Siyasi Hibrit, 1: Fiziki Arazi, 2: Kagit Atlas (varsayilan 1836 tasbaski)
    private float _atlasBlend = 1f;
    private ShaderMaterial? _vignetteMat;
    private Vector2 _lastMouseScreen = new(-999, -999);

    public Vector2 Focus = new(472, 200);    // Baslangic: Osmanli, Balkanlar, Avusturya
    public float Distance = 155f;
    private Vector2 _targetFocus = new(472, 200);
    private float _targetDistance = 155f;

    // Klasik Victoria 3 / Paradox 1792 siyasi renk paleti
    private static readonly Dictionary<string, Color> IconicColors = new()
    {
        ["Osmanlı İmparatorluğu"] = new Color("9e3430"),
        ["Osmanlı İmparatorluğu (Barka)"] = new Color("a8433e"),
        ["Habsburg / Kutsal Roma"] = new Color("dfd29b"),
        ["Prusya Krallığı"] = new Color("4c5c6e"),
        ["Lehistan-Litvanya Birliği"] = new Color("9e546b"),
        ["Rus İmparatorluğu"] = new Color("4f7548"),
        ["Fransa Krallığı"] = new Color("365c96"),
        ["Büyük Britanya"] = new Color("b84c52"),
        ["Büyük Britanya (İrlanda)"] = new Color("6f9468"),
        ["Rupert's Land"] = new Color("b85a5f"),
        ["Quebec"] = new Color("c26569"),
        ["Acadian Peninsula (UK)"] = new Color("b84c52"),
        ["British Guiana"] = new Color("b04e54"),
        ["İspanya Krallığı"] = new Color("d9ab43"),
        ["Yeni İspanya"] = new Color("d6a43a"),
        ["Florida (İspanya)"] = new Color("cfa038"),
        ["Luisiana"] = new Color("c49b4d"),
        ["Viceroyalty of New Granada"] = new Color("dcb14c"),
        ["Viceroyalty of Peru"] = new Color("cfa03e"),
        ["Viceroyalty of the Río de la Plata"] = new Color("d4b264"),
        ["Portekiz Krallığı"] = new Color("3f7d58"),
        ["Viceroyalty of Brazil"] = new Color("47855c"),
        ["Hollanda (Birleşik Eyal.)"] = new Color("d67e36"),
        ["İsveç Krallığı"] = new Color("4a7fb5"),
        ["Danimarka-Norveç"] = new Color("b36250"),
        ["İran"] = new Color("3d8c7d"),
        ["Qing Hanedanı"] = new Color("e0b84c"),
        ["Tokugawa Japonya"] = new Color("b55852"),
        ["Maratha Konfederasyonu"] = new Color("cf7c3c"),
        ["ABD (1792)"] = new Color("426c9e"),
        ["Fas Sultanlığı"] = new Color("c26542"),
        ["Cezayir Dayılığı"] = new Color("6c8a72"),
        ["Tunus Beyliği"] = new Color("8c7288"),
        ["Trablusgarp Beyliği"] = new Color("7e8c68"),
        ["Napoli ve Sicilya Krallığı"] = new Color("8c6f9c"),
        ["Papalık Devleti"] = new Color("e6dfbe"),
        ["Sardunya Krallığı"] = new Color("6d91a8"),
        ["İsviçre Konfederasyonu"] = new Color("c44b47"),
        ["Bavyera Elektörlüğü"] = new Color("6ea3c9"),
        ["Saksonya Elektörlüğü"] = new Color("7a9e6c"),
        ["Hannover Elektörlüğü"] = new Color("a35b5f"),
        ["Hive Hanlığı"] = new Color("c49a4e"),
        ["Buhara Emirliği"] = new Color("74568a"),
        ["Hokand Hanlığı"] = new Color("3f8591"),
        ["Kazak Cüzleri"] = new Color("7a9c68"),
        ["Türkmen Boyları"] = new Color("b86c48"),
        ["Azerbaycan Hanlıkları"] = new Color("8c5f4c"),
        ["Çerkezya"] = new Color("6d8759"),
        ["Haydarabad Nizamlığı"] = new Color("6f5b8e"),
        ["Malay Sultanlıkları"] = new Color("4d8a78"),
        ["Afganistan (Dürrani)"] = new Color("8a6a5e"),
        ["Nepal Krallığı"] = new Color("9e4b47"),
        ["Kore (Joseon)"] = new Color("5a739c"),
        ["Đại Việt"] = new Color("a87a4e"),
        ["Siyam (Rattanakosin)"] = new Color("6d7ca6"),
        ["Burma (Konbaung)"] = new Color("5d8c68"),
        ["Hollanda Doğu Hint Adaları"] = new Color("c97b38"),
    };

    private static Color GetProvinceColor(string cname, string fallbackHex, int pid)
    {
        Color baseCol = IconicColors.TryGetValue(cname, out var ic) ? ic : Color.FromHtml(fallbackHex);
        // Her vilayete cok hafif deterministik ton farki (sabit FNV-1a benzeri hash — her acilista ayni!)
        float jitter = (((pid * 2654435761u) & 255u) / 255f - 0.5f) * 0.085f;
        return new Color(
            Mathf.Clamp(baseCol.R + jitter, 0.06f, 0.96f),
            Mathf.Clamp(baseCol.G + jitter * 0.94f, 0.06f, 0.96f),
            Mathf.Clamp(baseCol.B + jitter * 0.88f, 0.06f, 0.96f),
            1f
        );
    }

    // 18 buyuk devlet icin 3D harita ustu yazi ayarlari (world lon->x, lat->y koordinatlari yerine dogrudan JSON merkezinden)
    private static readonly HashSet<string> MajorCountries = new()
    {
        "Osmanlı İmparatorluğu",
        "Avusturya / Kutsal Roma",
        "Prusya Krallığı",
        "Lehistan-Litvanya Birliği",
        "Rus İmparatorluğu",
        "Fransa Krallığı",
        "Büyük Britanya",
        "İspanya Krallığı",
        "Portekiz Krallığı",
        "Hollanda (Birleşik Eyal.)",
        "İsveç Krallığı",
        "Danimarka-Norveç",
        "İran (Kaçar)",
        "Fas Sultanlığı",
        "ABD (1792)",
        "Qing Hanedanı",
        "Tokugawa Japonya",
        "Maratha Konfederasyonu",
        "Yeni İspanya",
        "Viceroyalty of Brazil",
        "Viceroyalty of New Granada",
        "Viceroyalty of Peru",
        "Viceroyalty of the Río de la Plata",
        "Rupert's Land"
    };

    private static readonly Dictionary<string, (string Display, float YawDeg, int Size, float OffX, float OffY)> CountryLabelMeta = new()
    {
        ["Çerkezya"] = ("ÇERKEZYA", 0f, 44, 0f, 0f),
        ["Haydarabad Nizamlığı"] = ("HAYDARABAD", 0f, 44, 0f, 0f),
        ["Malay Sultanlıkları"] = ("MALAY\nSULTANLIKLARI", 0f, 40, 0f, 0f),
        ["Azerbaycan Hanlıkları"] = ("AZERBAYCAN\nHANLIKLARI", 0f, 40, 0f, 0f),
        ["Kazak Cüzleri"] = ("KAZAK\nCÜZLERİ", 0f, 52, 0f, 0f),
        ["Hive Hanlığı"] = ("HİVE\nHANLIĞI", 0f, 42, 0f, 0f),
        ["Buhara Emirliği"] = ("BUHARA\nEMİRLİĞİ", 0f, 42, 0f, 0f),
        ["Hokand Hanlığı"] = ("HOKAND", 0f, 38, 0f, 0f),
        ["Türkmen Boyları"] = ("TÜRKMEN\nBOYLARI", 0f, 40, 0f, 0f),
        ["OSMANLI\nİMPARATORLUĞU"] = ("OSMANLI\nİMPARATORLUĞU", 5f, 30, 12f, 22f),
        ["AVUSTURYA\nKUTSAL ROMA"] = ("AVUSTURYA", 8f, 24, 0f, 8f),
        ["BÜYÜK\nBRİTANYA"] = ("BRİTANYA", 72f, 20, 0f, 0f),
        ["DANİMARKA\nNORVEÇ"] = ("DANİMARKA-\nNORVEÇ", 48f, 18, 0f, 0f),
        ["İSVEÇ"] = ("İSVEÇ", 56f, 24, 0f, 0f),
        ["FRANSA"] = ("FRANSA", 4f, 28, 0f, 0f),
        ["İSPANYA"] = ("İSPANYA", 3f, 26, 0f, 0f),
        ["PORTEKİZ"] = ("PORTEKİZ", 82f, 13, 0f, 0f),
        ["PRUSYA"] = ("PRUSYA", 6f, 19, 10f, -6f),
        ["LEHİSTAN\nLİTVANYA"] = ("LEHİSTAN\nLİTVANYA", 5f, 22, 6f, 0f),
        ["RUS\nİMPARATORLUĞU"] = ("RUS İMPARATORLUĞU", 4f, 40, 20f, 10f),
        ["İRAN"] = ("İRAN", -10f, 26, 0f, 0f),
        ["FAS"] = ("FAS", 28f, 18, 0f, 0f),
        ["HOLLANDA"] = ("HOLLANDA", 12f, 12, 0f, 0f),
        ["ABD (1792)"] = ("ABD (1792)", 10f, 28, 0f, 0f),
        ["QING\nHANEDANI"] = ("QING HANEDANI", 4f, 40, 0f, 0f),
        ["TOKUGAWA\nJAPONYA"] = ("JAPONYA", 42f, 20, 0f, 0f),
        ["MARATHA"] = ("MARATHA", -8f, 24, 0f, 0f),
    };

    private static Image Load(string p) => ResourceLoader.Load<Texture2D>(p).GetImage();

    public override void _Ready()
    {
        _ids = Load(Dir + "ids.png");
        _terrain = Load("res://assets/map/gpu/terrain_atlas.png");
        _coast = Load(Dir + "coast.png");
        var size = new Vector2(WorldW * S, (WorldH + Top) * S);

        var lut = Image.CreateEmpty(256, 16, false, Image.Format.Rgba8);
        var activeIds = new HashSet<int>();
        // ids.png uzerinde gercekten yer alan (temizlenmemis) eyalet ID'lerini topla
        for (int y = 0; y < _ids.GetHeight(); y += 8)
        {
            for (int x = 0; x < _ids.GetWidth(); x += 8)
            {
                var c = _ids.GetPixel(x, y);
                int pid = c.R8 + c.G8 * 256;
                if (pid >= 2) activeIds.Add(pid);
            }
        }

        var cityCapitals = new List<(string City, string Country, Vector2 WorldPos, bool IsCap, Color Bg)>();

        using (var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/map/world_1792_provinces.json")))
        {
            int id = 2;
            foreach (var p in doc.RootElement.GetProperty("provinces").EnumerateArray())
            {
                string rawForCol = p.GetProperty("country").GetString() ?? "";
                string mappedForCol = rawForCol switch
                {
                    "Hong Kong" => "Qing Hanedanı",
                    "Kingdom of the Two Sicilies" => "Napoli ve Sicilya Krallığı",
                    "Avusturya / Kutsal Roma" or "Milano (Avusturya)" or "Lombardy" or "Avusturya Hollandası" => "Habsburg / Kutsal Roma",
                    "İran (Kaçar)" => "İran",
                    "Cyrenaica" => "Osmanlı İmparatorluğu (Barka)",
                    "Algiers" => "Cezayir Dayılığı",
                    "Tunus Eyaleti" => "Tunus Beyliği",
                    "Trablusgarp" => "Trablusgarp Beyliği",
                    "Kingdom of Ireland" => "Büyük Britanya (İrlanda)",
                    "Guanches" => "İspanya Krallığı",
                    "Mahratta states" or "India" => "Maratha Konfederasyonu",
                    "British Guiana" => "İngiliz Guyanası",
                    "Burma (Konbaung)" => "Burma (Konbaung)",
                    "Ceylon (Dutch)" => "Seylan (Hollanda)",
                    "Hollanda Doğu Hint Adaları" => "Hollanda Doğu Hint Adaları",
                    "Ethiopia" => "Etiyopya İmparatorluğu",
                    "Golconda" => "Haydarabad Nizamlığı",
                    "Hausa States" => "Hausa Devletleri",
                    "Malaya" => "Malay Sultanlıkları",
                    "Merina Kingdom" => "Merina Krallığı",
                    "Oman" => "Umman İmamlığı",
                    "Philippines" => "Filipinler (İspanya)",
                    "Portuguese East Africa" => "Portekiz Doğu Afrikası",
                    "Portuguese Guinea" => "Portekiz Ginesi",
                    "Siyam (Rattanakosin)" => "Siyam (Rattanakosin)",
                    "Republic of the Seven Zenden" => "Valais (Yedi Zenden)",
                    "Spanish Guinea" => "İspanyol Ginesi",
                    "Viceroyalty of Brazil" => "Brezilya Genel Valiliği",
                    "Viceroyalty of New Granada" => "Yeni Granada Genel Valiliği",
                    "Viceroyalty of Peru" => "Peru Genel Valiliği",
                    "Viceroyalty of the Río de la Plata" => "Río de la Plata Genel Valiliği",
                    _ => rawForCol
                };
                var col = GetProvinceColor(mappedForCol, p.GetProperty("color").GetString() ?? "#8c806c", id);
                string pname = p.GetProperty("name").GetString() ?? "";
                string rawCname = p.GetProperty("country").GetString() ?? "";
                string cname = rawCname switch
                {
                    "Hong Kong" => "Qing Hanedanı",
                    "Kingdom of the Two Sicilies" => "Napoli ve Sicilya Krallığı",
                    "Avusturya / Kutsal Roma" or "Milano (Avusturya)" or "Lombardy" or "Avusturya Hollandası" => "Habsburg / Kutsal Roma",
                    "İran (Kaçar)" => "İran",
                    "Cyrenaica" => "Osmanlı İmparatorluğu (Barka)",
                    "Algiers" => "Cezayir Dayılığı",
                    "Tunus Eyaleti" => "Tunus Beyliği",
                    "Trablusgarp" => "Trablusgarp Beyliği",
                    "Kingdom of Ireland" => "Büyük Britanya (İrlanda)",
                    "Guanches" => "İspanya Krallığı",
                    "Mahratta states" or "India" => "Maratha Konfederasyonu",
                    "British Guiana" => "İngiliz Guyanası",
                    "Burma (Konbaung)" => "Burma (Konbaung)",
                    "Ceylon (Dutch)" => "Seylan (Hollanda)",
                    "Hollanda Doğu Hint Adaları" => "Hollanda Doğu Hint Adaları",
                    "Ethiopia" => "Etiyopya İmparatorluğu",
                    "Golconda" => "Haydarabad Nizamlığı",
                    "Hausa States" => "Hausa Devletleri",
                    "Malaya" => "Malay Sultanlıkları",
                    "Merina Kingdom" => "Merina Krallığı",
                    "Oman" => "Umman İmamlığı",
                    "Philippines" => "Filipinler (İspanya)",
                    "Portuguese East Africa" => "Portekiz Doğu Afrikası",
                    "Portuguese Guinea" => "Portekiz Ginesi",
                    "Siyam (Rattanakosin)" => "Siyam (Rattanakosin)",
                    "Republic of the Seven Zenden" => "Valais (Yedi Zenden)",
                    "Spanish Guinea" => "İspanyol Ginesi",
                    "Viceroyalty of Brazil" => "Brezilya Genel Valiliği",
                    "Viceroyalty of New Granada" => "Yeni Granada Genel Valiliği",
                    "Viceroyalty of Peru" => "Peru Genel Valiliği",
                    "Viceroyalty of the Río de la Plata" => "Río de la Plata Genel Valiliği",
                    _ => rawCname
                };
                string cap = p.TryGetProperty("capital", out var capEl) ? (capEl.GetString() ?? "") : "";
                bool isCap = p.TryGetProperty("isCountryCapital", out var icEl) && icEl.GetBoolean();

                lut.SetPixel(id % 256, id / 256, col);
                _provColors[id] = col;
                _names[id] = (!string.IsNullOrEmpty(cap) && !pname.Contains(cap, StringComparison.OrdinalIgnoreCase)) ? $"{cname}  •  {pname} ({cap})" : $"{cname}  •  {pname}";

                if (activeIds.Contains(id) && !string.IsNullOrEmpty(cap))
                {
                    float cx = p.GetProperty("capX").GetSingle();
                    float cy = p.GetProperty("capY").GetSingle();
                    if (cx > 1f && cy > 1f)
                    {
                        cityCapitals.Add((cap, cname, new Vector2(cx, cy), isCap, col));
                        _provCenters[id] = new Vector2(cx, cy);
                    }
                }
                id++;
            }

            // 3D Ulke ve bolge isimleri
            BuildCountryLabels(doc.RootElement);
        }

        _land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain3d.gdshader") };
        _land.SetShaderParameter("ids_tex", ImageTexture.CreateFromImage(_ids));
        _land.SetShaderParameter("lut_tex", ImageTexture.CreateFromImage(lut));
        _land.SetShaderParameter("rim_tex", ImageTexture.CreateFromImage(Load(Dir + "rim.png")));
        _land.SetShaderParameter("terrain_tex", ImageTexture.CreateFromImage(_terrain));
        var normImg = ResourceLoader.Exists(Dir + "terrain_normal.png")
            ? Load(Dir + "terrain_normal.png")
            : Image.CreateEmpty(2, 2, false, Image.Format.Rgb8);
        normImg.GenerateMipmaps();
        _land.SetShaderParameter("normal_tex", ImageTexture.CreateFromImage(normImg));
        _land.SetShaderParameter("coast_tex", ImageTexture.CreateFromImage(_coast));
        var bathyImg = ResourceLoader.Exists(Dir + "bathy.png")
            ? Load(Dir + "bathy.png")
            : Image.CreateEmpty(2, 2, false, Image.Format.L8);
        _land.SetShaderParameter("bathy_tex", ImageTexture.CreateFromImage(bathyImg));
        var parchImg = ResourceLoader.Exists(Dir + "parchment_tile_2048.png")
            ? Load(Dir + "parchment_tile_2048.png")
            : Image.CreateEmpty(2, 2, false, Image.Format.Rgb8);
        parchImg.GenerateMipmaps();
        _land.SetShaderParameter("parchment_tex", ImageTexture.CreateFromImage(parchImg));
        var bdrImg = ResourceLoader.Exists(Dir + "borders_overlay.png")
            ? Load(Dir + "borders_overlay.png")
            : Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
        bdrImg.GenerateMipmaps();
        _land.SetShaderParameter("borders_tex", ImageTexture.CreateFromImage(bdrImg));
        var rivImg = ResourceLoader.Exists(Dir + "rivers_overlay.png")
            ? Load(Dir + "rivers_overlay.png")
            : Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
        rivImg.GenerateMipmaps();
        _land.SetShaderParameter("rivers_tex", ImageTexture.CreateFromImage(rivImg));
        var ocdImg = ResourceLoader.Exists(Dir + "ocean_details_overlay.png")
            ? Load(Dir + "ocean_details_overlay.png")
            : Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
        ocdImg.GenerateMipmaps();
        _land.SetShaderParameter("ocean_details_tex", ImageTexture.CreateFromImage(ocdImg));
        _land.SetShaderParameter("map_size", size);
        _land.SetShaderParameter("map_mode", _mapMode);
        _land.SetShaderParameter("atlas_blend", _atlasBlend);
        _land.SetShaderParameter("season_phase", _seasonPhase);
        _land.SetShaderParameter("height_scale", HeightScale);

        var plane = new PlaneMesh
        {
            Size = size,
            SubdivideWidth = 1000,
            SubdivideDepth = 660,
            CenterOffset = new Vector3(size.X / 2, 0, size.Y / 2)
        };
        AddChild(new MeshInstance3D
        {
            Mesh = plane,
            MaterialOverride = _land,
            CustomAabb = new Aabb(new Vector3(0, -2, 0), new Vector3(size.X, 30, size.Y))
        });

        // Kiyi ve sinirlar artik borders_overlay.png uzerinden sabit kalinlikta shader'da ciziliyor
        // BuildBorders();
        // Kaba mavi nehir seritleri sinirlari ve etiketleri kestigi icin kapatildi
        // BuildRivers();
        BuildSeaLabels();
        BuildAtlasFrame(size);
        BuildCityLabels(cityCapitals);

        _sun = new DirectionalLight3D
        {
            LightEnergy = 0.90f,
            LightColor = new Color(1.0f, 0.95f, 0.86f),
            ShadowEnabled = true,
            ShadowBlur = 2.0f,
            ShadowOpacity = 0.36f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = 420f
        };
        _sun.RotationDegrees = new Vector3(-40, -48, 0);
        AddChild(_sun);

        var fill = new DirectionalLight3D { LightEnergy = 0.16f, LightColor = new Color(0.72f, 0.82f, 0.96f) };
        fill.RotationDegrees = new Vector3(-55, 132, 0);
        AddChild(fill);

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.036f, 0.084f, 0.130f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.74f, 0.80f, 0.89f),
            AmbientLightEnergy = 0.34f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.90f,
            AdjustmentEnabled = true,
            AdjustmentBrightness = 1.02f,
            AdjustmentContrast = 1.12f,
            AdjustmentSaturation = 1.18f,
            FogEnabled = true,
            FogLightColor = new Color(0.72f, 0.77f, 0.82f),
            FogDensity = 0.00014f,
            FogAerialPerspective = 0.18f,
        };
        AddChild(new WorldEnvironment { Environment = env });

        if (ResourceLoader.Exists("res://shaders/paper_vignette.gdshader"))
        {
            var vigLayer = new CanvasLayer { Layer = 2 };
            _vignetteMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/paper_vignette.gdshader") };
            _vignetteMat.SetShaderParameter("intensity", 0.22f);
            _vignetteMat.SetShaderParameter("softness", 0.58f);
            var vigRect = new ColorRect
            {
                Material = _vignetteMat,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorsPreset = (int)Control.LayoutPreset.FullRect
            };
            vigRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            vigLayer.AddChild(vigRect);
            AddChild(vigLayer);
        }

        _cam = new Camera3D { Fov = 35, Far = 3000 };
        AddChild(_cam);

        LoadAdjacencyMeta();
        InitModeLut();
        LoadCountryMeta();
        BuildHud();
        _targetFocus = Focus;
        _targetDistance = Distance;
        UpdateCamera();
    }

    private void ApplySeason()
    {
        _land?.SetShaderParameter("season_phase", _seasonPhase);
        if (_sun != null)
        {
            // Mevsime bagli hafif gunes egimi (gun-gece dongusu yok)
            float tilt = -48f - Mathf.Cos(_seasonPhase * Mathf.Tau) * 10f;
            _sun.RotationDegrees = new Vector3(tilt, -36f + Mathf.Sin(_seasonPhase * Mathf.Tau) * 8f, 0f);
        }
        UpdateStatusBar();
    }

    private void LoadAdjacencyMeta()
    {
        string aPath = Dir + "adjacency.json";
        if (!FileAccess.FileExists(aPath)) return;
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(aPath));
        if (!doc.RootElement.TryGetProperty("provinces", out var provs)) return;
        foreach (var prop in provs.EnumerateObject())
        {
            if (!int.TryParse(prop.Name, out int pid)) continue;
            bool coastal = prop.Value.TryGetProperty("coastal", out var cEl) && cEl.GetBoolean();
            int nbCount = prop.Value.TryGetProperty("neighbors", out var nEl) ? nEl.GetArrayLength() : 0;
            _adjMeta[pid] = (coastal, nbCount);
        }
    }

    private void InitModeLut()
    {
        _modeLutImg = Image.CreateEmpty(4096, 1, false, Image.Format.Rgba8);
        _modeLutTex = ImageTexture.CreateFromImage(_modeLutImg);
        UpdateModeLut(_mapMode);
        _land.SetShaderParameter("mode_lut", _modeLutTex);
    }

    private void UpdateModeLut(int mode)
    {
        if (_modeLutImg == null || _modeLutTex == null) return;
        // 4096x1 = 16 KB RGBA8: mod degisimi sadece bu tabloyu gunceller (Bolum 4.5)
        for (int pid = 2; pid < 4096; pid++)
        {
            Color col = new Color(0f, 0f, 0f, 0f);
            if (mode == 5 && _adjMeta.TryGetValue(pid, out var am))
            {
                float t = Mathf.Clamp(am.NeighborCount / 8f, 0f, 1f);
                col = am.Coastal
                    ? new Color(0.18f, 0.56f - t * 0.14f, 0.62f, 0.84f)   // Kiyi vilayeti: deniz turkuazi
                    : new Color(0.76f - t * 0.16f, 0.62f - t * 0.18f, 0.36f, 0.82f); // Ic bolge: sicak okre
            }
            _modeLutImg.SetPixel(pid, 0, col);
        }
        _modeLutTex.Update(_modeLutImg);
    }

    private void LoadCountryMeta()
    {
        const string mPath = "res://assets/data/countries_1792_sample.json";
        if (!FileAccess.FileExists(mPath)) return;
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(mPath));
        if (!doc.RootElement.TryGetProperty("countries", out var arr)) return;
        foreach (var c in arr.EnumerateArray())
        {
            string name = c.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "") : "";
            if (string.IsNullOrEmpty(name)) continue;
            string tag = c.TryGetProperty("tag", out var tEl) ? (tEl.GetString() ?? "") : "";
            int tier = c.TryGetProperty("tier", out var trEl) ? trEl.GetInt32() : 3;
            string reg = c.TryGetProperty("regime", out var rEl) ? (rEl.GetString() ?? "") : "";
            string regTr = reg switch
            {
                "AbsoluteMonarchy" => "Mutlak Monarşi",
                "ConstitutionalMonarchy" => "Meşruti Monarşi",
                "Republic" => "Cumhuriyet",
                _ => reg
            };
            string head = "";
            if (c.TryGetProperty("headOfState", out var hs))
                head = $"{hs.GetProperty("title").GetString()}: {hs.GetProperty("name").GetString()}";
            string gov = "";
            if (c.TryGetProperty("headOfGovernment", out var hg))
                gov = $"{hg.GetProperty("title").GetString()}: {hg.GetProperty("name").GetString()}";
            string note = c.TryGetProperty("historicalNote", out var hn) ? (hn.GetString() ?? "") : "";
            _countryMeta[name] = (tag, regTr, tier, head, gov, note);
        }
    }

    private void BuildHud()
    {
        var ui = new CanvasLayer();
        var panel = new PanelContainer
        {
            AnchorTop = 1f,
            AnchorBottom = 1f,
            AnchorRight = 1f,
            OffsetTop = -40f,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Begin
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.09f, 0.075f, 0.058f, 0.86f),
            BorderColor = new Color(0.65f, 0.52f, 0.30f, 0.65f),
            BorderWidthTop = 1,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
        panel.AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);

        _statusLabel = new Label
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Text = "1792 3D Harita  |  Kaydır: WASD / Sağ Tık  •  Yakınlaş: Tekerlek  •  Modlar: 1 / 2 / 3"
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 15);
        _statusLabel.AddThemeColorOverride("font_color", new Color("f3e7ce"));

        _modeLabel = new Label
        {
            Text = "[1] Hibrit  [2] Fiziki  [3] ● Atlas  [4] Ticaret  [5] Rakım  [6] Kıyı",
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _modeLabel.AddThemeFontSizeOverride("font_size", 13);
        _modeLabel.AddThemeColorOverride("font_color", new Color("d6bd8a"));

        row.AddChild(_statusLabel);
        row.AddChild(_modeLabel);
        panel.AddChild(row);
        ui.AddChild(panel);

        // Faz 4: Victoria 3 esinli koyu yesil & pirinc cerceveli vilayet bilgi karti (sag ust)
        _infoCard = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            OffsetLeft = -286f,
            OffsetRight = -16f,
            OffsetTop = 16f,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var cardStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.125f, 0.112f, 0.92f),
            BorderColor = new Color(0.68f, 0.54f, 0.30f, 0.88f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 10,
            ContentMarginBottom = 10,
            ShadowColor = new Color(0f, 0f, 0f, 0.45f),
            ShadowSize = 6
        };
        _infoCard.AddThemeStyleboxOverride("panel", cardStyle);

        var cardBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        cardBox.AddThemeConstantOverride("separation", 4);

        _cardTitle = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _cardTitle.AddThemeFontSizeOverride("font_size", 16);
        _cardTitle.AddThemeColorOverride("font_color", new Color("f0d494"));

        _cardSub = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _cardSub.AddThemeFontSizeOverride("font_size", 13);
        _cardSub.AddThemeColorOverride("font_color", new Color("f3ead6"));

        _cardMeta = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _cardMeta.AddThemeFontSizeOverride("font_size", 12);
        _cardMeta.AddThemeColorOverride("font_color", new Color("b8c4bd"));

        cardBox.AddChild(_cardTitle);
        _cardLore = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(248f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _cardLore.AddThemeFontSizeOverride("font_size", 11);
        _cardLore.AddThemeColorOverride("font_color", new Color("d6cbb2"));

        cardBox.AddChild(_cardSub);
        cardBox.AddChild(_cardMeta);
        cardBox.AddChild(_cardLore);
        _infoCard.AddChild(cardBox);
        ui.AddChild(_infoCard);
        AddChild(ui);
    }

    private float Sample(Image img, Vector2 w)
    {
        float x = Mathf.Clamp(w.X / WorldW * img.GetWidth() - 0.5f, 0, img.GetWidth() - 1.001f);
        float y = Mathf.Clamp((w.Y + Top) / (WorldH + Top) * img.GetHeight() - 0.5f, 0, img.GetHeight() - 1.001f);
        int ix = (int)x, iy = (int)y;
        float a = Mathf.Lerp(img.GetPixel(ix, iy).R, img.GetPixel(ix + 1, iy).R, x - ix);
        float b = Mathf.Lerp(img.GetPixel(ix, iy + 1).R, img.GetPixel(ix + 1, iy + 1).R, x - ix);
        return Mathf.Lerp(a, b, y - iy);
    }

    private float HeightAt(Vector2 w)
    {
        float coast = Mathf.SmoothStep(0.12f, 0.64f, Sample(_coast, w));
        if (_mapMode == 2) return Mathf.Lerp(0.0f, 0.45f, coast);
        return Mathf.Lerp(-0.18f, Sample(_terrain, w) * HeightScale + 0.30f, coast);
    }

    private float MaxHeightNear(Vector2 w, float r)
    {
        float best = HeightAt(w);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -2; dx <= 2; dx++)
                best = Mathf.Max(best, HeightAt(w + new Vector2(dx * r * 0.5f, dy * r * 0.5f)));
        return best;
    }

    private void BuildBorders()
    {
        var verts = new List<Vector3>[] { new(), new(), new() };
        var uvs = new List<Vector2>[] { new(), new(), new() };
        var offs = new List<Vector2>[] { new(), new(), new() };

        using var r = new BinaryReader(new MemoryStream(FileAccess.GetFileAsBytes(Dir + "borders.bin")));
        int count = r.ReadInt32();
        for (int c = 0; c < count; c++)
        {
            int kind = r.ReadByte();
            int n = r.ReadInt32();
            var raw = new Vector2[n];
            for (int i = 0; i < n; i++) raw[i] = new Vector2(r.ReadSingle(), r.ReadSingle());

            var p = new List<Vector2> { raw[0] };
            for (int i = 1; i < n; i++)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(raw[i - 1].DistanceTo(raw[i]) / 4f));
                for (int k = 1; k <= steps; k++) p.Add(raw[i - 1].Lerp(raw[i], (float)k / steps));
            }

            bool closed = p[0].DistanceTo(p[^1]) < 0.01f;
            var miter = new Vector2[p.Count];
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 prev = i > 0 ? p[i - 1] : closed ? p[^2] : p[i];
                Vector2 next = i < p.Count - 1 ? p[i + 1] : closed ? p[1] : p[i];
                Vector2 d0 = (p[i] - prev).Normalized(), d1 = (next - p[i]).Normalized();
                if (d0 == Vector2.Zero) d0 = d1;
                if (d1 == Vector2.Zero) d1 = d0;
                Vector2 n0 = d0.Orthogonal(), m = (n0 + d1.Orthogonal()).Normalized();
                miter[i] = m / Math.Max(m.Dot(n0), 0.5f);
            }

            var pos = new Vector3[p.Count];
            for (int i = 0; i < p.Count; i++)
                pos[i] = new Vector3(p[i].X * S, HeightAt(p[i]) + 0.11f + 0.025f * (2 - kind), (p[i].Y + Top) * S);

            for (int i = 0; i < p.Count - 1; i++)
            {
                void V(int j, float side) { verts[kind].Add(pos[j]); uvs[kind].Add(new Vector2(side, 0)); offs[kind].Add(miter[j] * side); }
                V(i, -1); V(i, 1); V(i + 1, 1);
                V(i, -1); V(i + 1, 1); V(i + 1, -1);
            }
        }

        Color[] ink = { new(0.05f, 0.10f, 0.13f, 0.78f), new(0.07f, 0.045f, 0.025f, 0.96f), new(0.11f, 0.075f, 0.045f, 0.68f) };
        var shader = GD.Load<Shader>("res://shaders/border3d.gdshader");
        for (int k = 0; k < 3; k++)
        {
            var arr = new Godot.Collections.Array();
            arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex] = verts[k].ToArray();
            arr[(int)Mesh.ArrayType.TexUV] = uvs[k].ToArray();
            arr[(int)Mesh.ArrayType.TexUV2] = offs[k].ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            _borderMats[k] = new ShaderMaterial { Shader = shader, RenderPriority = 3 - k };
            _borderMats[k].SetShaderParameter("ink", ink[k]);
            _borderMats[k].SetShaderParameter("casing_alpha", k == 1 ? 0.38f : (k == 0 ? 0.18f : 0.0f));
            AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _borderMats[k], ExtraCullMargin = 5 });
        }
    }

    private void BuildRivers()
    {
        const string rPath = "res://assets/map/rivers_1792.json";
        if (!FileAccess.FileExists(rPath)) return;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var offs = new List<Vector2>();

        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(rPath));
        string key = doc.RootElement.TryGetProperty("rivers", out _) ? "rivers" : "segments";
        if (!doc.RootElement.TryGetProperty(key, out var listEl)) return;

        foreach (var rv in listEl.EnumerateArray())
        {
            if (!rv.TryGetProperty("pts", out var ptsEl)) continue;
            int n = ptsEl.GetArrayLength();
            if (n < 2) continue;
            var raw = new Vector2[n];
            int k = 0;
            foreach (var pt in ptsEl.EnumerateArray())
                raw[k++] = new Vector2(pt[0].GetSingle(), pt[1].GetSingle());

            var p = new List<Vector2> { raw[0] };
            for (int i = 1; i < n; i++)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(raw[i - 1].DistanceTo(raw[i]) / 5f));
                for (int j = 1; j <= steps; j++) p.Add(raw[i - 1].Lerp(raw[i], (float)j / steps));
            }

            var miter = new Vector2[p.Count];
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 prev = i > 0 ? p[i - 1] : p[i];
                Vector2 next = i < p.Count - 1 ? p[i + 1] : p[i];
                Vector2 d0 = (p[i] - prev).Normalized(), d1 = (next - p[i]).Normalized();
                if (d0 == Vector2.Zero) d0 = d1;
                if (d1 == Vector2.Zero) d1 = d0;
                Vector2 n0 = d0.Orthogonal(), m = (n0 + d1.Orthogonal()).Normalized();
                miter[i] = m / Math.Max(m.Dot(n0), 0.5f);
            }

            var pos = new Vector3[p.Count];
            for (int i = 0; i < p.Count; i++)
                pos[i] = new Vector3(p[i].X * S, HeightAt(p[i]) + 0.085f, (p[i].Y + Top) * S);

            for (int i = 0; i < p.Count - 1; i++)
            {
                void V(int j, float side) { verts.Add(pos[j]); uvs.Add(new Vector2(side, 0)); offs.Add(miter[j] * side); }
                V(i, -1); V(i, 1); V(i + 1, 1);
                V(i, -1); V(i + 1, 1); V(i + 1, -1);
            }
        }

        if (verts.Count == 0) return;
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arr[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arr[(int)Mesh.ArrayType.TexUV2] = offs.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        _riverMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/border3d.gdshader"), RenderPriority = 1 };
        _riverMat.SetShaderParameter("ink", new Color(0.11f, 0.25f, 0.34f, 0.78f));
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _riverMat, ExtraCullMargin = 5 });
    }

    private void SpawnCurvedLabel(
        string text, List<Vector2> rawPts, SystemFont font, int fontSize, float pxSize,
        Color ink, float usableRatio, bool isSea, float extraTracking = 0.0f)
    {
        if (rawPts.Count < 2 || string.IsNullOrWhiteSpace(text)) return;
        var pts = new List<Vector2>(rawPts);
        for (int it = 0; it < 2 && pts.Count >= 3; it++)
        {
            var nxt = new List<Vector2>(pts.Count * 2) { pts[0] };
            for (int k = 0; k < pts.Count - 1; k++)
            {
                nxt.Add(pts[k] * 0.75f + pts[k + 1] * 0.25f);
                nxt.Add(pts[k] * 0.25f + pts[k + 1] * 0.75f);
            }
            nxt.Add(pts[^1]);
            pts = nxt;
        }

        var cum = new float[pts.Count];
        for (int i = 1; i < pts.Count; i++)
            cum[i] = cum[i - 1] + pts[i].DistanceTo(pts[i - 1]);
        float totalLen = cum[^1];
        if (totalLen < 24f) return;

        string display = text.Replace("\n", " ").Trim();
        var advances = new float[display.Length];
        float textWorldLen = 0f;
        for (int ci = 0; ci < display.Length; ci++)
        {
            float gw = font.GetStringSize(display[ci].ToString(), HorizontalAlignment.Left, -1, fontSize).X * pxSize / S;
            if (display[ci] == ' ') gw *= 0.80f;
            advances[ci] = Mathf.Max(gw, 1.5f);
            textWorldLen += advances[ci];
        }

        float usableLen = totalLen * usableRatio;
        float maxGap = fontSize * pxSize / S * (isSea ? 0.65f : 0.34f);
        float autoGap = display.Length > 1 ? Mathf.Clamp((usableLen - textWorldLen) / (display.Length - 1), 0f, maxGap) : 0f;
        float gap = Mathf.Max(autoGap, extraTracking * fontSize * pxSize / S);
        float finalSpan = textWorldLen + gap * Mathf.Max(display.Length - 1, 0);
        float fitScale = finalSpan > usableLen && finalSpan > 0.1f ? usableLen / finalSpan : 1.0f;
        float cursor = (totalLen - finalSpan * fitScale) * 0.5f;

        Vector2 midPt = SamplePolyline(pts, cum, totalLen * 0.5f, out _);
        float baseY = isSea ? 0.22f : Mathf.Max(MaxHeightNear(midPt, totalLen * 0.26f), 0.15f) + 0.24f;

        for (int ci = 0; ci < display.Length; ci++)
        {
            char ch = display[ci];
            float adv = advances[ci] * fitScale;
            float distS = cursor + adv * 0.5f;
            cursor += adv + gap * fitScale;
            if (ch == ' ') continue;

            Vector2 pos = SamplePolyline(pts, cum, Mathf.Clamp(distS, 0f, totalLen), out Vector2 tan);
            float yawDeg = Mathf.RadToDeg(Mathf.Atan2(-tan.Y, tan.X));
            if (yawDeg > 90f || yawDeg < -90f) yawDeg += 180f;

            var chLbl = new Label3D
            {
                Text = ch.ToString(),
                Font = font,
                FontSize = fontSize,
                PixelSize = pxSize * fitScale,
                OutlineSize = 0,
                Modulate = ink,
                Position = new Vector3(pos.X * S, isSea ? baseY : Mathf.Max(baseY, HeightAt(pos) + 0.18f), (pos.Y + Top) * S),
                RotationDegrees = new Vector3(-90f, yawDeg, 0f),
                DoubleSided = false,
                RenderPriority = isSea ? 6 : 10,
                AlphaCut = Label3D.AlphaCutMode.Disabled,
                Billboard = BaseMaterial3D.BillboardModeEnum.Disabled
            };
            AddChild(chLbl);
            if (isSea) _seaLabels.Add(chLbl);
            else _countryLabels.Add(chLbl);
        }
    }

    private void BuildCountryLabels(JsonElement docRoot)
    {
        var serifFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 16,
            MsdfSize = 64,
            GenerateMipmaps = true
        };

        var ink = new Color(0.11f, 0.085f, 0.060f, 0.90f);
        var skipSpines = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RUMELİ", "SURİYE" };

        if (docRoot.TryGetProperty("labelSpines", out var spines))
        {
            foreach (var sp in spines.EnumerateArray())
            {
                string rawText = (sp.GetProperty("text").GetString() ?? "").Trim();
                if (string.IsNullOrWhiteSpace(rawText) || skipSpines.Contains(rawText)) continue;

                var pts = new List<Vector2>();
                foreach (var pt in sp.GetProperty("pts").EnumerateArray())
                    pts.Add(new Vector2(pt[0].GetSingle(), pt[1].GetSingle()));

                int sz = sp.TryGetProperty("sizeHint", out var sh) ? Mathf.Clamp(sh.GetInt32(), 10, 30) : 16;
                string display = rawText.Replace("\n", " ").Trim();
                float usableRatio = display.Length >= 14 ? 0.68f : 0.74f;
                SpawnCurvedLabel(display, pts, serifFont, sz * 3, 0.030f, ink, usableRatio, isSea: false);
            }
        }

    }

    private static Vector2 SamplePolyline(List<Vector2> pts, float[] cum, float dist, out Vector2 tangent)
    {
        dist = Mathf.Clamp(dist, 0f, cum[^1]);
        for (int i = 1; i < pts.Count; i++)
        {
            if (dist <= cum[i] || i == pts.Count - 1)
            {
                float seg = Mathf.Max(0.0001f, cum[i] - cum[i - 1]);
                float t = Mathf.Clamp((dist - cum[i - 1]) / seg, 0f, 1f);
                tangent = (pts[i] - pts[i - 1]).Normalized();
                return pts[i - 1].Lerp(pts[i], t);
            }
        }
        tangent = Vector2.Right;
        return pts[^1];
    }

    private void BuildSeaLabels()
    {
        var seaFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 500,
            FontItalic = true,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 16,
            MsdfSize = 60,
            GenerateMipmaps = true
        };

        var seaInk = new Color(0.13f, 0.21f, 0.27f, 0.76f);
        var seas = new (string Name, float X0, float Y0, float Xm, float Ym, float X1, float Y1, int Size)[]
        {
            ("ATLAS OKYANUSU",  2900f, 2210f, 3190f, 2110f, 3480f, 2060f, 32),
            ("BÜYÜK OKYANUS",    660f, 2740f,  980f, 2670f, 1300f, 2620f, 34),
            ("HİNT OKYANUSU",   5440f, 3360f, 5760f, 3410f, 6080f, 3350f, 30),
            ("AKDENİZ",         4185f, 1958f, 4345f, 1938f, 4505f, 1958f, 15),
            ("KARADENİZ",       4665f, 1682f, 4752f, 1664f, 4838f, 1680f, 11),
            ("KUZEY DENİZİ",    4015f, 1190f, 4068f, 1152f, 4125f, 1125f, 11),
            ("BALTIK DENİZİ",   4355f, 1142f, 4412f, 1085f, 4465f, 1032f,  9),
            ("KIZILDENİZ",      4798f, 2285f, 4855f, 2395f, 4915f, 2500f, 10),
            ("BASRA KÖRFEZİ",   5085f, 2180f, 5142f, 2226f, 5198f, 2265f,  8),
            ("ARAP DENİZİ",     5320f, 2550f, 5460f, 2528f, 5600f, 2555f, 16),
            ("BENGAL KÖRFEZİ",  5840f, 2580f, 5980f, 2555f, 6120f, 2582f, 16),
        };

        foreach (var (name, x0, y0, xm, ym, x1, y1, sz) in seas)
        {
            var pts = new List<Vector2> { new(x0, y0), new(xm, ym), new(x1, y1) };
            SpawnCurvedLabel(name, pts, seaFont, sz * 3, 0.032f, seaInk, 0.86f, isSea: true, extraTracking: 0.14f);
        }
    }

    private void BuildAtlasFrame(Vector2 size)
    {
        // Harita cevresinde koyu ceviz ahsap masa yuzeyi (boslukta kesilmez!)
        var deskMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.14f, 0.095f, 0.068f),
            Roughness = 0.88f,
            MetallicSpecular = 0.12f
        };
        var deskMesh = new PlaneMesh
        {
            Size = new Vector2(size.X + 420f, size.Y + 420f),
            CenterOffset = new Vector3(size.X * 0.5f, -0.55f, size.Y * 0.5f)
        };
        AddChild(new MeshInstance3D { Mesh = deskMesh, MaterialOverride = deskMat });

        // Enlem / boylam derece sayilari (neatline kenarlari boyunca MSDF)
        var degFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 600,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 12,
            MsdfSize = 40,
            GenerateMipmaps = true
        };
        var degInk = new Color(0.92f, 0.88f, 0.78f, 0.90f);

        for (int lon = -160; lon <= 160; lon += 20)
        {
            float x = (lon + 180f) / 360f * size.X;
            string txt = lon == 0 ? "0°" : (lon < 0 ? $"{-lon}°B" : $"{lon}°D");
            foreach (float z in new[] { -6.5f, size.Y + 6.5f })
            {
                AddChild(new Label3D
                {
                    Text = txt,
                    Font = degFont,
                    FontSize = 36,
                    PixelSize = 0.045f,
                    OutlineSize = 0,
                    Modulate = degInk,
                    Position = new Vector3(x, 0.65f, z),
                    RotationDegrees = new Vector3(-90f, 0f, 0f),
                    DoubleSided = false,
                    RenderPriority = 8
                });
            }
        }

        float myTop = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(78f)));
        float myBot = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(-56f)));
        for (int lat = -40; lat <= 70; lat += 20)
        {
            float my = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(lat)));
            float wy = (myTop - my) / (myTop - myBot) * 5000f;
            float z = (wy + Top) * S;
            string txt = lat == 0 ? "0°" : (lat > 0 ? $"{lat}°K" : $"{-lat}°G");
            foreach (float x in new[] { -9.5f, size.X + 9.5f })
            {
                AddChild(new Label3D
                {
                    Text = txt,
                    Font = degFont,
                    FontSize = 36,
                    PixelSize = 0.045f,
                    OutlineSize = 0,
                    Modulate = degInk,
                    Position = new Vector3(x, 0.65f, z),
                    RotationDegrees = new Vector3(-90f, 0f, 0f),
                    DoubleSided = false,
                    RenderPriority = 8
                });
            }
        }
    }

    private void BuildCityLabels(List<(string City, string Country, Vector2 WorldPos, bool IsCap, Color Bg)> cities)
    {
        var cityFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 600,
            FontItalic = true,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 12,
            MsdfSize = 40,
            GenerateMipmaps = true
        };
        var capFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 12,
            MsdfSize = 44,
            GenerateMipmaps = true
        };

        foreach (var (city, _, wp, isCap, bg) in cities)
        {
            var ink = new Color(0.12f, 0.09f, 0.06f, 0.95f);
            var halo = new Color(0.96f, 0.92f, 0.84f, 0.78f);

            var lbl3d = new Label3D
            {
                Text = isCap ? $"★ {city}" : $"• {city}",
                Font = isCap ? capFont : cityFont,
                FontSize = isCap ? 36 : 28,
                PixelSize = 0.019f,
                OutlineSize = 2,
                Modulate = ink,
                OutlineModulate = halo,
                Position = new Vector3(wp.X * S, HeightAt(wp) + 0.30f, (wp.Y + Top) * S),
                RotationDegrees = new Vector3(-90f, 0f, 0f),
                DoubleSided = false,
                NoDepthTest = true,
                RenderPriority = 12,
                Visible = isCap
            };
            AddChild(lbl3d);
            _cityLabels.Add((lbl3d, isCap));
        }
    }

    public void UpdateCamera()
    {
        Distance = Mathf.Clamp(Distance, 32f, 670f);
        Focus.X = Mathf.Clamp(Focus.X, 15f, WorldW * S - 15f);
        Focus.Y = Mathf.Clamp(Focus.Y, 15f, (WorldH + Top) * S - 15f);

        float pitch = Mathf.DegToRad(Mathf.Lerp(46f, 82f, Mathf.SmoothStep(30f, 580f, Distance)));
        var target = new Vector3(Focus.X, 1.8f, Focus.Y);
        _cam.Position = target + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)) * Distance;
        _cam.Rotation = new Vector3(-pitch, 0, 0);
        _land.SetShaderParameter("cam_dist", Distance);

        float w = Mathf.Clamp(Distance * 0.00105f, 0.085f, 0.42f);
        float provAlpha = 0.72f * (1f - Mathf.SmoothStep(240f, 520f, Distance));
        if (_borderMats[0] != null && _borderMats[1] != null && _borderMats[2] != null)
        {
            _borderMats[2].SetShaderParameter("ink", new Color(0.11f, 0.075f, 0.045f, provAlpha));
            _borderMats[0].SetShaderParameter("width", w * 0.85f);
            _borderMats[1].SetShaderParameter("width", w * 1.48f);
            _borderMats[2].SetShaderParameter("width", w * 0.82f);
        }

        if (_riverMat != null)
        {
            float rAlpha = 0.78f * (1f - Mathf.SmoothStep(320f, 650f, Distance));
            _riverMat.SetShaderParameter("ink", new Color(0.10f, 0.25f, 0.36f, rAlpha));
            _riverMat.SetShaderParameter("width", w * 0.72f);
        }

        // Ulke isimleri koyu murekkep olarak kalir, cok yaklasinca nazikce soluklasir
        float cAlpha = Distance < 100f ? Mathf.Clamp(0.78f + (Distance - 32f) / 68f * 0.22f, 0.78f, 1.0f) : 1.0f;
        foreach (var l in _countryLabels)
        {
            l.Modulate = new Color(0.09f, 0.065f, 0.042f, 0.88f * cAlpha);
            l.OutlineModulate = new Color(0.93f, 0.89f, 0.80f, 0.26f * cAlpha);
        }

        // Sehir/vilayet isimleri yalnizca yeterince yaklasinca acilir (kalabalik olmaz!)
        float seaAlpha = Mathf.Lerp(0.62f, 0.82f, Mathf.SmoothStep(60f, 300f, Distance));
        var seaCol = _atlasBlend > 0.5f ? new Color(0.13f, 0.21f, 0.27f, seaAlpha) : new Color(0.88f, 0.93f, 0.95f, seaAlpha);
        foreach (var sl in _seaLabels)
            sl.Modulate = seaCol;

        bool showCaps = Distance < 185f;
        bool showCities = Distance < 82f;
        foreach (var (lbl, isCap) in _cityLabels)
            lbl.Visible = isCap ? showCaps : showCities;

        UpdateStatusBar();
    }

    private void SetMapMode(int mode)
    {
        _mapMode = mode;
        UpdateModeLut(mode);
        _land.SetShaderParameter("map_mode", mode);
        _modeLabel.Text = mode switch
        {
            0 => "[1] ● Hibrit  [2] Fiziki  [3] Atlas  [4] Ticaret  [5] Rakım  [6] Kıyı",
            1 => "[1] Hibrit  [2] ● Fiziki  [3] Atlas  [4] Ticaret  [5] Rakım  [6] Kıyı",
            2 => "[1] Hibrit  [2] Fiziki  [3] ● Atlas  [4] Ticaret  [5] Rakım  [6] Kıyı",
            3 => "[1] Hibrit  [2] Fiziki  [3] Atlas  [4] ● Ticaret  [5] Rakım  [6] Kıyı",
            4 => "[1] Hibrit  [2] Fiziki  [3] Atlas  [4] Ticaret  [5] ● Rakım  [6] Kıyı",
            _ => "[1] Hibrit  [2] Fiziki  [3] Atlas  [4] Ticaret  [5] Rakım  [6] ● Kıyı"
        };
    }

    private string DescribeTerrain(Vector2 w)
    {
        float x = Mathf.Clamp(w.X / WorldW * _terrain.GetWidth() - 0.5f, 0, _terrain.GetWidth() - 1.001f);
        float y = Mathf.Clamp((w.Y + Top) / (WorldH + Top) * _terrain.GetHeight() - 0.5f, 0, _terrain.GetHeight() - 1.001f);
        var tc = _terrain.GetPixel((int)x, (int)y);
        int elevM = Mathf.RoundToInt(8850f * Mathf.Pow(Mathf.Clamp(tc.R, 0f, 1f), 1f / 0.78f));
        string bio = tc.A > 0.45f ? "Zirve / Kar"
                   : tc.R > 0.42f ? "Dağlık"
                   : tc.G > 0.48f ? "Çöl / Bozkır"
                   : tc.B > 0.45f ? "Orman"
                   : "Ova";
        return $"{bio} • {elevM:N0} m";
    }

    private void UpdateStatusBar()
    {
        int active = _selectedId >= 2 ? _selectedId : _hoveredId;
        string name = active >= 2 && _names.TryGetValue(active, out var n) ? n : "Açık Deniz / Sahipsiz Bölge";
        string tag = active == _selectedId && _selectedId >= 2 ? " [Seçili]" : "";
        string terrInfo = active >= 2 && _provCenters.TryGetValue(active, out var pc) ? $"   |   {DescribeTerrain(pc)}" : "";
        int mIdx = Mathf.Clamp((int)(_seasonPhase * 12f) % 12, 0, 11);
        if (_statusLabel != null) _statusLabel.Text = $"{MonthsTr[mIdx]} 1792  •  {name}{tag}{terrInfo}   |   Mesafe: {Distance:F0}   |   Q/E: Mevsim";
        if (_infoCard != null)
        {
            if (active >= 2 && _names.TryGetValue(active, out var fullName))
            {
                var parts = fullName.Split('•');
                string cName = parts[0].Trim();
                string pName = parts.Length > 1 ? parts[1].Trim() : "Vilayet";
                string adjInfo = _adjMeta.TryGetValue(active, out var am) ? $" • {(am.Coastal ? "Kıyı" : "İç Bölge")} ({am.NeighborCount} komşu)" : "";
                string terr = (_provCenters.TryGetValue(active, out var cpt) ? DescribeTerrain(cpt) : "Arazi verisi yok") + adjInfo;
                if (_countryMeta.TryGetValue(cName, out var meta))
                {
                    _cardTitle.Text = $"{cName} [{meta.Tag}]" + (active == _selectedId ? "  • Seçili" : "");
                    _cardSub.Text = $"{pName}  |  {meta.Regime} (Sınıf {meta.Tier})";
                    _cardMeta.Text = $"{terr}\n{meta.Head}  •  {meta.Gov}";
                    _cardLore.Text = meta.Note;
                    _cardLore.Visible = !string.IsNullOrEmpty(meta.Note);
                }
                else
                {
                    _cardTitle.Text = cName + (active == _selectedId ? "  • Seçili" : "");
                    _cardSub.Text = pName;
                    _cardMeta.Text = terr;
                    _cardLore.Text = "";
                    _cardLore.Visible = false;
                }
                _infoCard.Visible = true;
            }
            else
            {
                _infoCard.Visible = false;
            }
        }
    }

    public override void _Process(double delta)
    {
        float targetBlend = (_mapMode == 2 || _mapMode == 3) ? 1f : 0f;
        if (Mathf.Abs(_atlasBlend - targetBlend) > 0.002f)
        {
            _atlasBlend = Mathf.Lerp(_atlasBlend, targetBlend, Mathf.Clamp((float)delta * 4.5f, 0f, 1f));
            _land.SetShaderParameter("atlas_blend", _atlasBlend);
            _vignetteMat?.SetShaderParameter("intensity", Mathf.Lerp(0.22f, 0.46f, _atlasBlend));
        }

        float speed = Distance * (Input.IsKeyPressed(Key.Shift) ? 1.8f : 0.85f) * (float)delta;
        var dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1;
        if (dir != Vector2.Zero) _targetFocus += dir.Normalized() * speed;
        _targetDistance = Mathf.Clamp(_targetDistance, 32f, 670f);
        _targetFocus.X = Mathf.Clamp(_targetFocus.X, 15f, WorldW * S - 15f);
        _targetFocus.Y = Mathf.Clamp(_targetFocus.Y, 15f, (WorldH + Top) * S - 15f);
        float camLerp = Mathf.Clamp((float)delta * 10.5f, 0f, 1f);
        if (Focus.DistanceSquaredTo(_targetFocus) > 0.0004f || Mathf.Abs(Distance - _targetDistance) > 0.01f)
        {
            Focus = Focus.Lerp(_targetFocus, camLerp);
            Distance = Mathf.Lerp(Distance, _targetDistance, camLerp);
            UpdateCamera();
        }

        var mouse = GetViewport().GetMousePosition();
        if (mouse.DistanceSquaredTo(_lastMouseScreen) < 0.25f) return;
        _lastMouseScreen = mouse;

        Vector3 o = _cam.ProjectRayOrigin(mouse), d = _cam.ProjectRayNormal(mouse);
        if (d.Y >= -0.01f) return;
        float y = 0.6f;
        Vector2 w = Vector2.Zero;
        for (int i = 0; i < 5; i++)
        {
            Vector3 hit = o + d * ((y - o.Y) / d.Y);
            w = new Vector2(hit.X / S, hit.Z / S - Top);
            y = HeightAt(w);
        }
        int px = (int)(w.X / WorldW * _ids.GetWidth()), py = (int)((w.Y + Top) / (WorldH + Top) * _ids.GetHeight());
        int id = -1;
        if (px >= 0 && py >= 0 && px < _ids.GetWidth() && py < _ids.GetHeight())
        {
            var c = _ids.GetPixel(px, py);
            id = c.R8 + c.G8 * 256;
        }
        int nextHover = id >= 2 ? id : -1;
        if (nextHover != _hoveredId)
        {
            _hoveredId = nextHover;
            _land.SetShaderParameter("hovered_id", _hoveredId);
            UpdateStatusBar();
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.Key1) SetMapMode(0);
            else if (k.Keycode == Key.Key2) SetMapMode(1);
            else if (k.Keycode == Key.Key3) SetMapMode(2);
            else if (k.Keycode == Key.Key4) SetMapMode(3);
            else if (k.Keycode == Key.Key5) SetMapMode(4);
            else if (k.Keycode == Key.Key6) SetMapMode(5);
            else if (k.Keycode == Key.Q) { _seasonPhase = (_seasonPhase + 11f / 12f) % 1f; ApplySeason(); }
            else if (k.Keycode == Key.E) { _seasonPhase = (_seasonPhase + 1f / 12f) % 1f; ApplySeason(); }
        }
        else if (e is InputEventMouseButton { Pressed: true } b)
        {
            if (b.ButtonIndex == MouseButton.WheelUp) { _targetDistance = Mathf.Clamp(_targetDistance * 0.86f, 32f, 670f); }
            else if (b.ButtonIndex == MouseButton.WheelDown) { _targetDistance = Mathf.Clamp(_targetDistance * 1.16f, 32f, 670f); }
            else if (b.ButtonIndex == MouseButton.Left)
            {
                _selectedId = _hoveredId;
                _land.SetShaderParameter("selected_id", _selectedId);
                UpdateStatusBar();
            }
        }
        else if (e is InputEventMouseMotion m && (m.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
        {
            _targetFocus -= m.Relative * Distance * 0.00072f;
            UpdateCamera();
        }
    }
}
