using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Godot;
using GrandStrategy1792.Map;
using FileAccess = Godot.FileAccess;

namespace GrandStrategy.GodotClient;

/// <summary>
/// 3D Victoria 3 tarzi harita (v2):
/// - Temiz 8K tek piksel-tek sahip veri (Avustralya ve Amerika kabileleri temiz).
/// - 3D dalgali okyanus + sig kiyi turkuaz gecisi + parsomen toprak (id=1).
/// - 3D araziye oturan nehirler (rivers_1792.json).
/// - MSDF 3D egimli ulke isimleri ve yaklasinca acilan sehir/vilayet adlari.
/// - Tiklayarak vilayet secimi, WASD/Shift kamera sinirlari ve 1-6 harita modlari.
/// </summary>
public partial class Map3DPrototype : Node3D
{
    private const string Dir = "res://assets/map/clean/";
    private const float S = 0.1f;            // harita birimi -> 3D birim
    private const float WorldW = 8000f, WorldH = 5000f, Top = 280f;
    private const float HeightScale = 5.8f;
    private const int TerrainChunksX = 16;
    private const int TerrainChunksZ = 11; // 800/16=50, 528/11=48 (tam bolunur, sifir dikis)

    private static readonly CultureInfo TrCulture = new("tr-TR");

    private ushort[] _idGrid = Array.Empty<ushort>();
    private int _idsW, _idsH;
    private Image _terrain = null!, _coast = null!;
    private ShaderMaterial _land = null!;
    private readonly PlaneMesh[] _chunkMeshes = new PlaneMesh[4];
    private readonly List<MeshInstance3D> _terrainChunks = new();
    private int _currentTerrainLod = 0;
    private bool _terrainCastShadows = false;
    private int _atlasDebug = 0;
    private readonly ShaderMaterial[] _borderMats = new ShaderMaterial[3];
    private ShaderMaterial? _riverMat;

    private readonly Dictionary<int, string> _names = new();
    private readonly Dictionary<int, Color> _provColors = new();
    private readonly List<(Label3D Lbl, float FlatY, float TerrainY, int Tier)> _countryLabels = new();
    private readonly List<(Vector2 Pos, Vector2 Half)> _countryGlyphBoxes = new();
    private float _lastLabelDist = -1f;
    private readonly List<Label3D> _seaLabels = new();
    private readonly Dictionary<int, Vector2> _provCenters = new();
    private static readonly HashSet<string> MajorCapitals = new(StringComparer.OrdinalIgnoreCase)
    {
        "İstanbul", "Kostantiniyye", "Londra", "Paris", "Viyana", "Berlin",
        "Sankt-Peterburg", "St. Petersburg", "Moskova", "Madrid", "Lizbon",
        "Roma", "Napoli", "Kahire", "Tahran", "Pekin", "Kalküta", "Delhi",
        "Tokyo", "Edo", "Philadelphia", "Washington", "Varşova", "Stockholm",
        "Kopenhag", "Amsterdam", "Brüksel", "Atina", "Belgrad", "Bükreş",
        "Sofya", "Cezayir", "Tunus", "Trablus", "Trablusgarp", "Fas",
        "Bağdat", "Şam", "Kudüs", "Halep", "Mekke", "Kiev", "Venedik"
    };
    private readonly List<(Label3D Lbl, int Tier, float FlatY, float TerrainY, Vector2 MapPos, Vector2 HalfBox)> _cityLabels = new();
    private float _lastCityOverlapDist = -1f;

    private Camera3D _cam = null!;
    private Label _statusLabel = null!;
    private PanelContainer _infoCard = null!;
    private Label _cardTitle = null!, _cardSub = null!, _cardMeta = null!;
    private Label _cardLore = null!;
    private readonly Dictionary<string, (string Tag, string Regime, int Tier, string Head, string Gov, string Note)> _countryMeta = new();
    private Image _modeLutImg = null!;
    private VictoriaMapVisuals? _visuals;
    private float _seasonPhase = 0.025f; // 10 Ocak 1792 baslangici
    private static readonly string[] MonthsTr = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
    private ImageTexture _modeLutTex = null!;
    private readonly Dictionary<int, (bool Coastal, bool InlandSea, int NeighborCount, int StraitCount)> _adjMeta = new();
    private Label _modeLabel = null!;

    private int _hoveredId = -1;
    private int _selectedId = -1;
    private int _mapMode = 2; // 0: Siyasi Hibrit, 1: Fiziki Arazi, 2: Kagit Atlas (varsayilan 1836 tasbaski)
    private float _atlasBlend = 1f;
    private ShaderMaterial? _vignetteMat;
    private Vector2 _lastMouseScreen = new(-999, -999);

    private float _lastCountryAlpha = -1f;
    private Color _lastSeaCol = new(-1f, -1f, -1f, -1f);
    private float _lastMajorAlpha = -1f;
    private float _lastCapAlpha = -1f;
    private float _lastCityAlpha = -1f;

    public Vector2 Focus = new(472, 200);    // Baslangic: Osmanli, Balkanlar, Avusturya
    public float Distance = 155f;
    private Vector2 _targetFocus = new(472, 200);
    private float _targetDistance = 155f;

    // Klasik Victoria 3 / Paradox 1792 siyasi renk paleti
    private static readonly Dictionary<string, Color> IconicColors = new()
    {
        ["Osmanlı İmparatorluğu"] = new Color("9e3430"),
        ["Amerika Birleşik Devletleri"] = new Color("4e78a8"),
        ["Birleşik Eyaletler (Hollanda)"] = new Color("d17f3a"),
        ["Yemen Zeydi İmamlığı"] = new Color("8c6b48"),
        ["Arkat (Karnatik) Nevablığı"] = new Color("c28c5c"),
        ["Hollanda Antilleri"] = new Color("d17f3a"),
        ["Osmanlı İmparatorluğu (Barka)"] = new Color("a8433e"),
        ["Habsburg / Kutsal Roma"] = new Color("dfd29b"),
        ["Prusya Krallığı"] = new Color("4c5c6e"),
        ["Lehistan-Litvanya Birliği"] = new Color("9e546b"),
        ["Rus İmparatorluğu"] = new Color("4f7548"),
        ["Fransa Krallığı"] = new Color("365c96"),
        ["Büyük Britanya"] = new Color("b84c52"),
        ["Büyük Britanya (İrlanda)"] = new Color("6f9468"),
        ["Rupert's Land"] = new Color("b85a5f"),
        ["Rupert Toprağı"] = new Color("b85a5f"),
        ["Quebec"] = new Color("5b5696"),
        ["Akadya Yarımadası (İngiltere)"] = new Color("b84c52"),
        ["British Guiana"] = new Color("b04e54"),
        ["İngiliz Guyanası"] = new Color("b04e54"),
        ["Britanya Guyanası"] = new Color("b04e54"),
        ["İspanya Krallığı"] = new Color("d9ab43"),
        ["Yeni İspanya"] = new Color("8c854b"),
        ["Florida (İspanya)"] = new Color("c96e7a"),
        ["Luisiana"] = new Color("b56852"),
        ["Filipinler (İspanya)"] = new Color("d4a84a"),
        ["İspanyol Ginesi"] = new Color("cca042"),
        ["Viceroyalty of New Granada"] = new Color("dcb14c"),
        ["Yeni Granada Genel Valiliği"] = new Color("c99132"),
        ["Viceroyalty of Peru"] = new Color("cfa03e"),
        ["Peru Genel Valiliği"] = new Color("5d9aa6"),
        ["Viceroyalty of the Río de la Plata"] = new Color("d4b264"),
        ["Río de la Plata Genel Valiliği"] = new Color("d4b86a"),
        ["Portekiz Krallığı"] = new Color("3f7d58"),
        ["Viceroyalty of Brazil"] = new Color("47855c"),
        ["Brezilya Genel Valiliği"] = new Color("47855c"),
        ["Portekiz Doğu Afrikası"] = new Color("4a8460"),
        ["Portekiz Ginesi"] = new Color("4a8460"),
        ["Hollanda (Birleşik Eyal.)"] = new Color("d67e36"),
        ["Seylan (Hollanda)"] = new Color("cc7a38"),
        ["Hollanda Doğu Hint Adaları"] = new Color("c97b38"),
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
        ["Sardunya Krallığı"] = new Color("5d9cb5"),
        ["İsviçre Konfederasyonu"] = new Color("c44b47"),
        ["Bavyera Elektörlüğü"] = new Color("6ea3c9"),
        ["Saksonya Elektörlüğü"] = new Color("4a8f5e"),
        ["Hannover Elektörlüğü"] = new Color("a35b5f"),
        ["Hive Hanlığı"] = new Color("c49a4e"),
        ["Buhara Emirliği"] = new Color("74568a"),
        ["Hokand Hanlığı"] = new Color("3f8591"),
        ["Kazak Cüzleri"] = new Color("7a9c68"),
        ["Türkmen Boyları"] = new Color("b86c48"),
        ["Azerbaycan Hanlıkları"] = new Color("8c5f4c"),
        ["Eflak Voyvodalığı"] = new Color("c9a24b"),
        ["Boğdan Voyvodalığı"] = new Color("4e7496"),
        ["Çerkezya"] = new Color("a88a56"),
        ["Mapuche Konfederasyonu"] = new Color("b38b59"),
        ["Tehuelçe"] = new Color("9aa382"),
        ["Ateş Toprağı"] = new Color("7c8f99"),
        ["Sardinya Krallığı"] = new Color("567da6"),
        ["Malta Şövalyeleri"] = new Color("b03b3b"),
        ["Şirvan Hanlığı"] = new Color("b86f48"),
        ["Bakü & Kuba Hanlığı"] = new Color("4e789c"),
        ["Karabağ Hanlığı"] = new Color("9e566e"),
        ["Gence & Şeki Hanlığı"] = new Color("c9a64c"),
        ["Bengal"] = new Color("d4b04c"),
        ["Avadh (Oudh)"] = new Color("9e5a6e"),
        ["Ambur"] = new Color("4a8c7e"),
        ["Mysore"] = new Color("3d7a52"),
        ["Gooty"] = new Color("a86544"),
        ["Malabar"] = new Color("b88442"),
        ["Multan"] = new Color("9e7b44"),
        ["Sind Emirliği"] = new Color("b87648"),
        ["Kamboçya"] = new Color("7a5470"),
        ["Baden"] = new Color("4e8a8a"),
        ["Württemberg"] = new Color("826d96"),
        ["Türingiya"] = new Color("84a678"),
        ["Mecklenburg-Schwerin"] = new Color("b89c4e"),
        ["Mecklenburg-Strelitz"] = new Color("c9aa66"),
        ["Milano (Avusturya)"] = new Color("d6c89c"),
        ["Dahomey"] = new Color("b05848"),
        ["Oyo"] = new Color("58668a"),
        ["Kanem-Bornu"] = new Color("6e4e5c"),
        ["Darfur"] = new Color("a86a3a"),
        ["Vaday Sultanlığı"] = new Color("4b857e"),
        ["Venedik Cumhuriyeti"] = new Color("3c7c7a"),
        ["Toskana Büyük Dükalığı"] = new Color("b58a66"),
        ["Parma"] = new Color("a66878"),
        ["Modena"] = new Color("6b5485"),
        ["Lucca"] = new Color("7ba08e"),
        ["Massa"] = new Color("a38f73"),
        ["Lüksemburg"] = new Color("8ca3b0"),
        ["Holstein"] = new Color("44748c"),
        ["Hamburg"] = new Color("c98c38"),
        ["Bremen"] = new Color("a87464"),
        ["Lübeck"] = new Color("9c4e4a"),
        ["Braunschweig"] = new Color("b59a4a"),
        ["Oldenburg"] = new Color("5a89a8"),
        ["Anhalt"] = new Color("a66872"),
        ["Hohenzollern"] = new Color("c29b4a"),
        ["Necid"] = new Color("c2aa72"),
        ["Brunei"] = new Color("b8a24a"),
        ["Koşinşin"] = new Color("a84a52"),
        ["Arakan"] = new Color("3d7578"),
        ["Kap Kolonisi"] = new Color("b88b62"),
        ["Merina Krallığı"] = new Color("8a6a9c"),
        ["Hausa Devletleri"] = new Color("d49a3a"),
        ["Haydarabad Nizamlığı"] = new Color("6f5b8e"),
        ["Malay Sultanlıkları"] = new Color("4d8a78"),
        ["Afganistan (Dürrani)"] = new Color("9e4a3c"),
        ["Nepal Krallığı"] = new Color("9e4b47"),
        ["Kore (Joseon)"] = new Color("5a739c"),
        ["Dai Viet (Vietnam)"] = new Color("c4983c"),
        ["Siyam (Rattanakosin)"] = new Color("6d7ca6"),
        ["Burma (Konbaung)"] = new Color("6d5278"),
        ["Etiyopya İmparatorluğu"] = new Color("567d62"),
        ["Umman İmamlığı"] = new Color("9c6a4a"),
    };

    private static string NormalizeCountryName(string raw) => raw switch
    {
        "Hong Kong" => "Qing Hanedanı",
        "Kingdom of the Two Sicilies" or "İki Sicilya Krallığı" => "Napoli ve Sicilya Krallığı",
        "Avusturya / Kutsal Roma" or "Milano (Avusturya)" or "Lombardy" or "Avusturya Hollandası" => "Habsburg / Kutsal Roma",
        "İran (Kaçar)" => "İran",
        "Cyrenaica" => "Osmanlı İmparatorluğu (Barka)",
        "Algiers" => "Cezayir Dayılığı",
        "Tunus Eyaleti" => "Tunus Beyliği",
        "Trablusgarp" => "Trablusgarp Beyliği",
        "Kingdom of Ireland" or "İrlanda Krallığı" => "Büyük Britanya (İrlanda)",
        "Guanches" => "İspanya Krallığı",
        "Mahratta states" or "Maratha Devletleri" or "India" => "Maratha Konfederasyonu",
        "British Guiana" or "Britanya Guyanası" => "İngiliz Guyanası",
        "Burma (Konbaung)" => "Burma (Konbaung)",
        "Ceylon (Dutch)" => "Seylan (Hollanda)",
        "Hollanda Doğu Hint Adaları" => "Hollanda Doğu Hint Adaları",
        "Ethiopia" => "Etiyopya İmparatorluğu",
        "Golconda" => "Haydarabad Nizamlığı",
        "Hausa States" => "Hausa Devletleri",
        "Malaya" => "Malay Sultanlıkları",
        "Merina Kingdom" => "Merina Krallığı",
        "Oman" => "Umman İmamlığı",
        "Philippines" or "Filipinler" => "Filipinler (İspanya)",
        "Portuguese East Africa" => "Portekiz Doğu Afrikası",
        "Portuguese Guinea" => "Portekiz Ginesi",
        "Siyam (Rattanakosin)" => "Siyam (Rattanakosin)",
        "Republic of the Seven Zenden" or "Yedi Zenden Cumhuriyeti" => "Valais (Yedi Zenden)",
        "Spanish Guinea" => "İspanyol Ginesi",
        "Viceroyalty of Brazil" => "Brezilya Genel Valiliği",
        "Viceroyalty of New Granada" => "Yeni Granada Genel Valiliği",
        "Viceroyalty of Peru" => "Peru Genel Valiliği",
        "Viceroyalty of the Río de la Plata" => "Río de la Plata Genel Valiliği",
        _ => raw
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

    private static Image Load(string p) => ResourceLoader.Load<Texture2D>(p).GetImage();

    private void BuildIdGrid(Image idsImg, HashSet<int> activeIds)
    {
        if (idsImg.IsCompressed()) idsImg.Decompress();
        _idsW = idsImg.GetWidth();
        _idsH = idsImg.GetHeight();
        int total = _idsW * _idsH;
        _idGrid = new ushort[total];

        var fmt = idsImg.GetFormat();
        if (fmt == Image.Format.Rgb8 || fmt == Image.Format.Rgba8)
        {
            int stride = fmt == Image.Format.Rgba8 ? 4 : 3;
            byte[] data = idsImg.GetData();
            for (int i = 0; i < total; i++)
            {
                int o = i * stride;
                int pid = data[o] + (data[o + 1] << 8);
                _idGrid[i] = (ushort)pid;
                if (pid >= 2) activeIds.Add(pid);
            }
        }
        else
        {
            for (int y = 0; y < _idsH; y++)
            {
                int row = y * _idsW;
                for (int x = 0; x < _idsW; x++)
                {
                    var c = idsImg.GetPixel(x, y);
                    int pid = c.R8 + (c.G8 << 8);
                    _idGrid[row + x] = (ushort)pid;
                    if (pid >= 2) activeIds.Add(pid);
                }
            }
        }
    }

    private int GetProvinceIdAtPixel(int px, int py)
    {
        if ((uint)px >= (uint)_idsW || (uint)py >= (uint)_idsH) return -1;
        return _idGrid[py * _idsW + px];
    }

    public override void _Ready()
    {
        var idsImg = Load(Dir + "ids.png");
        _terrain = Load("res://assets/map/gpu/terrain_atlas.png");
        _coast = Load(Dir + "coast.png");
        var size = new Vector2(WorldW * S, (WorldH + Top) * S);

        var lut = Image.CreateEmpty(256, 16, false, Image.Format.Rgba8);
        var activeIds = new HashSet<int>();
        // Tum pikselleri eksiksiz tara (kucuk ada ve sehir devletleri kacmasin) + hizli ushort[] onbellegi
        BuildIdGrid(idsImg, activeIds);

        var cityCapitals = new List<(string City, string Country, Vector2 WorldPos, bool IsCap, Color Bg)>();

        using (var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/map/world_1792_provinces.json")))
        {
            int id = 2;
            foreach (var p in doc.RootElement.GetProperty("provinces").EnumerateArray())
            {
                string rawCname = p.GetProperty("country").GetString() ?? "";
                string cname = NormalizeCountryName(rawCname);
                var col = GetProvinceColor(cname, p.GetProperty("color").GetString() ?? "#8c806c", id);
                string pname = p.GetProperty("name").GetString() ?? "";
                string cap = p.TryGetProperty("capital", out var capEl) ? (capEl.GetString() ?? "") : "";
                bool isCap = p.TryGetProperty("isCountryCapital", out var icEl) && icEl.GetBoolean();

                lut.SetPixel(id % 256, id / 256, col);
                _provColors[id] = col;
                _names[id] = (!string.IsNullOrEmpty(cap) && !pname.Contains(cap, StringComparison.OrdinalIgnoreCase))
                    ? $"{cname}  •  {pname} ({cap})"
                    : $"{cname}  •  {pname}";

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
        _land.SetShaderParameter("ids_tex", ImageTexture.CreateFromImage(idsImg));
        // GPU dokusu olusturuldu, CPU tarafinda artik _idGrid kullaniliyor
        VictoriaMapProps.SharedIdGrid = _idGrid;
        VictoriaMapProps.SharedIdW = _idsW;
        VictoriaMapProps.SharedIdH = _idsH;
        VictoriaMapProps.SharedCoast = _coast;
        VictoriaMapProps.SharedTerrain = _terrain;
        idsImg.Dispose();

        RegisterExtraProvinces(lut);
        _land.SetShaderParameter("lut_tex", ImageTexture.CreateFromImage(lut));
        _land.SetShaderParameter("has_packed_rim", 1.0f);

        // KRITIK FIX: VictoriaMapVisuals sahneye hic eklenmiyordu (PBR detay dokulari + 3D agac/baskent/sehir/gemi kapaliydi!)
        var vicVisuals = new VictoriaMapVisuals { Name = "VictoriaMapVisuals" };
        vicVisuals.Initialize(_land);
        AddChild(vicVisuals);
        _visuals = vicVisuals;
        lut.Dispose();
        _land.SetShaderParameter("rim_tex", ImageTexture.CreateFromImage(Load(Dir + "rim.png")));
        _land.SetShaderParameter("terrain_tex", ImageTexture.CreateFromImage(_terrain));

        Texture2D LoadDisplayTex(string file, Image.Format fallbackFmt, Color fallbackCol, bool mip = true)
        {
            string p = Dir + file;
            var imported = ResourceLoader.Load<Texture2D>(p);
            if (imported != null) return imported;
            var img = ResourceLoader.Exists(p) ? Load(p) : Image.CreateEmpty(2, 2, false, fallbackFmt);
            if (!ResourceLoader.Exists(p)) img.Fill(fallbackCol);
            if (mip) img.GenerateMipmaps();
            var tex = ImageTexture.CreateFromImage(img);
            img.Dispose();
            return tex;
        }
        _land.SetShaderParameter("normal_tex", LoadDisplayTex("terrain_normal.png", Image.Format.Rgb8, new Color(0.5f, 1.0f, 0.5f)));
        _land.SetShaderParameter("coast_tex", ImageTexture.CreateFromImage(_coast));
        _land.SetShaderParameter("bathy_tex", LoadDisplayTex("bathy.png", Image.Format.L8, Colors.Black, false));
        _land.SetShaderParameter("parchment_tex", LoadDisplayTex("parchment_tile_2048.png", Image.Format.Rgb8, Colors.White));
        _land.SetShaderParameter("borders_tex", LoadDisplayTex("borders_overlay.png", Image.Format.Rgba8, new Color(0, 0, 0, 0)));
        _land.SetShaderParameter("rivers_tex", LoadDisplayTex("rivers_overlay.png", Image.Format.Rgba8, new Color(0, 0, 0, 0)));
        _land.SetShaderParameter("ocean_details_tex", LoadDisplayTex("ocean_details_overlay.png", Image.Format.Rgba8, new Color(0, 0, 0, 0)));
        float myTop = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(78f)));
        float myBot = 1.25f * Mathf.Log(Mathf.Tan(Mathf.Pi / 4f + 0.4f * Mathf.DegToRad(-56f)));
        _land.SetShaderParameter("map_size", size);
        _land.SetShaderParameter("miller_bounds", new Vector2(myTop, myBot));
        _land.SetShaderParameter("map_mode", _mapMode);
        _land.SetShaderParameter("atlas_blend", _atlasBlend);
        _land.SetShaderParameter("season_phase", _seasonPhase);
        _land.SetShaderParameter("height_scale", HeightScale);

        BuildTerrainChunks(size);

        BuildSeaLabels();
        BuildAtlasFrame(size);
        BuildCityLabels(cityCapitals);

        // Gunes ve WorldEnvironment tek yerden yonetilir: VictoriaMapVisuals.

        if (ResourceLoader.Exists("res://shaders/paper_vignette.gdshader"))
        {
            var vigLayer = new CanvasLayer { Layer = 2 };
            _vignetteMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/paper_vignette.gdshader") };
            _vignetteMat.SetShaderParameter("intensity", Mathf.Lerp(0.22f, 0.46f, _atlasBlend));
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
        SyncLabelHeightsAndSeaColors();
        UpdateCamera();
    }

    private void BuildTerrainChunks(Vector2 size)
    {
        float chunkW = size.X / TerrainChunksX;
        float chunkH = size.Y / TerrainChunksZ;
        var chunkSize = new Vector2(chunkW, chunkH);
        var center = new Vector3(chunkW * 0.5f, 0f, chunkH * 0.5f);

        // 3 paylasimli LOD mesh'i (komsu parcalar daima ayni LOD'da -> sifir T-kavsak/catlak)
        // 4 kademeli LOD: cam_dist < 85 iken ekrandaki parcalarda 3x daha keskin 3D dag/vadi
        _chunkMeshes[0] = new PlaneMesh { Size = chunkSize, SubdivideWidth = 108, SubdivideDepth = 104, CenterOffset = center };
        _chunkMeshes[1] = new PlaneMesh { Size = chunkSize, SubdivideWidth = 63, SubdivideDepth = 61, CenterOffset = center };
        _chunkMeshes[2] = new PlaneMesh { Size = chunkSize, SubdivideWidth = 31, SubdivideDepth = 30, CenterOffset = center };
        _chunkMeshes[3] = new PlaneMesh { Size = chunkSize, SubdivideWidth = 15, SubdivideDepth = 15, CenterOffset = center };

        _currentTerrainLod = Distance >= 410f ? 3 : (Distance >= 255f ? 2 : (Distance >= 145f ? 1 : 0));
        var initMesh = _chunkMeshes[_currentTerrainLod];
        var chunkAabb = new Aabb(new Vector3(0f, -1.5f, 0f), new Vector3(chunkW, HeightScale + 5.0f, chunkH));

        _terrainCastShadows = _atlasBlend < 0.45f;
        var chunksRoot = new Node3D { Name = "TerrainChunks" };
        AddChild(chunksRoot);

        for (int cz = 0; cz < TerrainChunksZ; cz++)
        {
            for (int cx = -4; cx < TerrainChunksX + 4; cx++)
            {
                var mi = new MeshInstance3D
                {
                    Mesh = initMesh,
                    MaterialOverride = _land,
                    Position = new Vector3(cx * chunkW, 0f, cz * chunkH),
                    CustomAabb = chunkAabb,
                    CastShadow = (_terrainCastShadows && cx >= 0 && cx < TerrainChunksX) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                };
                chunksRoot.AddChild(mi);
                _terrainChunks.Add(mi);
            }
        }
    }

    private void UpdateTerrainLod()
    {
        if (_terrainChunks.Count == 0) return;
        int nextLod = _currentTerrainLod;
        if (Distance > 420f) nextLod = 3;
        else if (Distance > 265f && (_currentTerrainLod < 2 || Distance < 395f)) nextLod = 2;
        else if (Distance > 150f && (_currentTerrainLod < 1 || Distance < 245f)) nextLod = 1;
        else if (Distance < 138f) nextLod = 0;
        if (nextLod == _currentTerrainLod) return;
        _currentTerrainLod = nextLod;
        var mesh = _chunkMeshes[nextLod];
        foreach (var chunk in _terrainChunks)
            chunk.Mesh = mesh;
    }

    private void ApplySeason()
    {
        _land?.SetShaderParameter("season_phase", _seasonPhase);
        _visuals?.SetSeason(_seasonPhase);
        UpdateStatusBar();
    }

    private void LoadAdjacencyMeta()
    {
        string aPath = Dir + "adjacency.json";
        if (!FileAccess.FileExists(aPath)) return;
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(aPath));

        var straitCounts = new Dictionary<int, int>();
        if (doc.RootElement.TryGetProperty("straits", out var straitsArr))
        {
            foreach (var st in straitsArr.EnumerateArray())
            {
                if (st.TryGetProperty("from", out var fEl) && st.TryGetProperty("to", out var tEl))
                {
                    int a = fEl.GetInt32(), b = tEl.GetInt32();
                    straitCounts[a] = straitCounts.GetValueOrDefault(a) + 1;
                    straitCounts[b] = straitCounts.GetValueOrDefault(b) + 1;
                }
            }
        }

        // Kanonik sema: { "provinces": { "<id>": { "coastal": bool, "inlandSea": bool, "neighbors": [...] } } }
        if (doc.RootElement.TryGetProperty("provinces", out var provs))
        {
            foreach (var prop in provs.EnumerateObject())
            {
                if (!int.TryParse(prop.Name, out int pid)) continue;
                bool coastal = prop.Value.TryGetProperty("coastal", out var cEl) && cEl.GetBoolean();
                bool inlandSea = prop.Value.TryGetProperty("inlandSea", out var iEl) && iEl.GetBoolean();
                int nbCount = prop.Value.TryGetProperty("neighbors", out var nEl) ? nEl.GetArrayLength() : 0;
                _adjMeta[pid] = (coastal, inlandSea, nbCount, straitCounts.GetValueOrDefault(pid));
            }
            return;
        }

        // Eski pipeline semasi yedegi: { "coastal": [...], "adj": { "<id>": [...] } }
        var coastalSet = new HashSet<int>();
        if (doc.RootElement.TryGetProperty("coastal", out var coastalArr))
        {
            foreach (var el in coastalArr.EnumerateArray())
                coastalSet.Add(el.GetInt32());
        }
        if (doc.RootElement.TryGetProperty("adj", out var adjObj))
        {
            foreach (var prop in adjObj.EnumerateObject())
            {
                if (!int.TryParse(prop.Name, out int pid)) continue;
                _adjMeta[pid] = (coastalSet.Contains(pid), false, prop.Value.GetArrayLength(), straitCounts.GetValueOrDefault(pid));
            }
        }
        foreach (int cid in coastalSet)
        {
            if (!_adjMeta.ContainsKey(cid))
                _adjMeta[cid] = (true, false, 0, straitCounts.GetValueOrDefault(cid));
        }
    }

    private void RegisterExtraProvinces(Image lut)
    {
        void SetExtra(int id, string label, Color col)
        {
            _names[id] = label;
            _provColors[id] = col;
            lut.SetPixel(id % 256, id / 256, col);
        }

        // Osmanli 1792 Patch
        SetExtra(756, "Osmanlı İmparatorluğu  •  Cezayir-i Bahr-i Sefid Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 756));
        SetExtra(757, "Osmanlı İmparatorluğu  •  Niş Sancağı", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 757));
        // Faz 17: 1792 Osmanli Eyalet Bolunmesi (PDF arastirmasina gore)
        SetExtra(785, "Osmanlı İmparatorluğu  •  Silistre (Özi) Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 785));
        SetExtra(786, "Osmanlı İmparatorluğu  •  Maraş (Dulkadir) Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 786));
        SetExtra(787, "Osmanlı İmparatorluğu  •  Kars Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 787));
        SetExtra(788, "Osmanlı İmparatorluğu  •  Çıldır (Ahıska) Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 788));
        SetExtra(789, "Osmanlı İmparatorluğu  •  Rakka Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 789));
        SetExtra(790, "Osmanlı İmparatorluğu  •  Trablusşam Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 790));
        SetExtra(791, "Osmanlı İmparatorluğu  •  Sayda Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 791));
        SetExtra(792, "Osmanlı İmparatorluğu  •  Şehrizor Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 792));
        SetExtra(793, "Osmanlı İmparatorluğu  •  Cidde Eyaleti", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 793));
        SetExtra(794, "Ragusa Cumhuriyeti  •  Dubrovnik", GetProvinceColor("Ragusa Cumhuriyeti", "#8e7652", 794));
        // Faz 20: Kuresel 1792 Harita Denetimi Duzeltmeleri ve Yeni Tarihi Devletler
        SetExtra(795, "Qing Hanedanı  •  Tayvan (Formosa)", GetProvinceColor("Qing Hanedanı", "#d1a838", 795));
        SetExtra(796, "Büyük Britanya  •  Newfoundland", GetProvinceColor("Büyük Britanya", "#b84b4b", 796));
        SetExtra(797, "İsveç Krallığı  •  İsveç Pomeranyası", GetProvinceColor("İsveç Krallığı", "#4a76a8", 797));
        SetExtra(798, "Qing Hanedanı  •  Güney Tibet & Lhasa", GetProvinceColor("Qing Hanedanı", "#d1a838", 798));
        SetExtra(799, "Ainu (Ezo)  •  Hokkaido", GetProvinceColor("Ainu (Ezo)", "#6c8e78", 799));
        SetExtra(800, "Qing Hanedanı  •  Sahalin (Kuyi)", GetProvinceColor("Qing Hanedanı", "#d1a838", 800));
        SetExtra(801, "Rus İmparatorluğu  •  Kuril Adaları", GetProvinceColor("Rus İmparatorluğu", "#4a7352", 801));
        SetExtra(802, "İspanya Krallığı  •  Malvinas (Falkland)", GetProvinceColor("İspanya Krallığı", "#d4a644", 802));
        SetExtra(803, "İspanya Krallığı  •  Chiloé", GetProvinceColor("İspanya Krallığı", "#d4a644", 803));
        SetExtra(804, "İspanya Krallığı  •  Santo Domingo", GetProvinceColor("İspanya Krallığı", "#d4a644", 804));
        SetExtra(805, "Büyük Britanya  •  Britanya Hondurası (Belize)", GetProvinceColor("Büyük Britanya", "#b84b4b", 805));
        SetExtra(806, "Miskito Krallığı  •  Miskito Sahili", GetProvinceColor("Miskito Krallığı", "#7d9e64", 806));
        SetExtra(807, "Butan Krallığı  •  Punakha", GetProvinceColor("Butan Krallığı", "#c9743c", 807));
        // Faz 22: Dunyadaki Tum Kucuk Adalar ve Takimadalar (1792)
        SetExtra(808, "Hawaii Krallığı  •  Hawaii", GetProvinceColor("Hawaii Krallığı", "#c46b5a", 808));
        SetExtra(809, "Fiji Şeflikleri  •  Viti Levu", GetProvinceColor("Fiji Şeflikleri", "#6a9e8c", 809));
        SetExtra(810, "Yeni Kaledonya  •  Kanak", GetProvinceColor("Yeni Kaledonya", "#889e6e", 810));
        SetExtra(811, "Samoa  •  Savai'i & Upolu", GetProvinceColor("Samoa", "#5f8ea8", 811));
        SetExtra(812, "Tonga İmparatorluğu  •  Tongatapu", GetProvinceColor("Tonga İmparatorluğu", "#a86b82", 812));
        SetExtra(813, "Fransa Krallığı  •  Kerguelen Adaları", GetProvinceColor("Fransa Krallığı", "#3a5a8c", 813));
        SetExtra(814, "İspanya Krallığı  •  Kanarya Adaları", GetProvinceColor("İspanya Krallığı", "#d4a644", 814));
        SetExtra(815, "Komor Sultanlıkları  •  Komorlar", GetProvinceColor("Komor Sultanlıkları", "#52946d", 815));
        SetExtra(816, "Portekiz Krallığı  •  Cape Verde", GetProvinceColor("Portekiz Krallığı", "#3b7a57", 816));
        SetExtra(817, "Portekiz Krallığı  •  Azor Adaları", GetProvinceColor("Portekiz Krallığı", "#3b7a57", 817));
        SetExtra(818, "Portekiz Krallığı  •  Madeira", GetProvinceColor("Portekiz Krallığı", "#3b7a57", 818));
        SetExtra(819, "Portekiz Krallığı  •  São Tomé ve Príncipe", GetProvinceColor("Portekiz Krallığı", "#3b7a57", 819));
        SetExtra(820, "Fransa Krallığı  •  Mauritius", GetProvinceColor("Fransa Krallığı", "#3a5a8c", 820));
        SetExtra(821, "Fransa Krallığı  •  Réunion", GetProvinceColor("Fransa Krallığı", "#3a5a8c", 821));
        SetExtra(822, "Fransa Krallığı  •  Seyşeller", GetProvinceColor("Fransa Krallığı", "#3a5a8c", 822));
        SetExtra(823, "Mahra Sultanlığı  •  Sokotra", GetProvinceColor("Mahra Sultanlığı", "#b88a56", 823));
        SetExtra(824, "Maldivler Sultanlığı  •  Malé", GetProvinceColor("Maldivler Sultanlığı", "#4d8ca0", 824));
        SetExtra(825, "Andaman ve Nikobar Adaları  •  Port Blair", GetProvinceColor("Andaman ve Nikobar Adaları", "#7c9460", 825));
        SetExtra(826, "Büyük Britanya  •  St. Helena", GetProvinceColor("Büyük Britanya", "#b84b4b", 826));
        SetExtra(827, "Büyük Britanya  •  Bermuda", GetProvinceColor("Büyük Britanya", "#b84b4b", 827));
        SetExtra(828, "İspanya Krallığı  •  Galápagos", GetProvinceColor("İspanya Krallığı", "#d4a644", 828));
        SetExtra(829, "Tahiti Krallığı  •  Pōmare", GetProvinceColor("Tahiti Krallığı", "#b8785a", 829));
        SetExtra(830, "Vanuatu  •  Yeni Hebridler", GetProvinceColor("Vanuatu", "#78997e", 830));
        SetExtra(831, "Solomon Adaları  •  Guadalcanal", GetProvinceColor("Solomon Adaları", "#6b8e5e", 831));
        SetExtra(832, "Danimarka-Norveç  •  Faroe Adaları", GetProvinceColor("Danimarka-Norveç", "#a84a56", 832));
        SetExtra(833, "Büyük Britanya  •  Güney Georgia", GetProvinceColor("Büyük Britanya", "#b84b4b", 833));
        SetExtra(834, "Tristan da Cunha  •  Tristan da Cunha", GetProvinceColor("Tristan da Cunha", "#7e8e9e", 834));
        // Faz 23: Doğu Afrika, Afrika Boynuzu, Zanzibar & Mozambik (1792) + Büyük tek eyaletli devletlerin bölünmesi
        SetExtra(165, "Portekiz Doğu Afrikası  •  Moçambique & Nampula", GetProvinceColor("Portekiz Doğu Afrikası", "#3b7a57", 165));
        SetExtra(166, "Zanzibar Sultanlığı  •  Zanzibar & Svahili Kıyısı", GetProvinceColor("Zanzibar Sultanlığı", "#7a528a", 166));
        SetExtra(835, "Kilwa Sultanlığı  •  Kilwa", GetProvinceColor("Kilwa Sultanlığı", "#b87a4b", 835));
        SetExtra(836, "Geledi Sultanlığı  •  Mogadişu & Benadir", GetProvinceColor("Geledi Sultanlığı", "#5a8c6b", 836));
        SetExtra(837, "Hobyo & Ajuuran  •  Hobyo", GetProvinceColor("Hobyo & Ajuuran", "#9c7e4a", 837));
        SetExtra(838, "Majeerteen Sultanlığı  •  Bosaso & Alula", GetProvinceColor("Majeerteen Sultanlığı", "#4d7894", 838));
        SetExtra(839, "Warsangali Sultanlığı  •  Las Khorey", GetProvinceColor("Warsangali Sultanlığı", "#8f624c", 839));
        SetExtra(840, "Harar Emirliği  •  Harar & Ogaden", GetProvinceColor("Harar Emirliği", "#a85252", 840));
        SetExtra(841, "Portekiz Doğu Afrikası  •  Sofala & Inhambane", GetProvinceColor("Portekiz Doğu Afrikası", "#3b7a57", 841));

        // Güney Amerika eyalet ayrımları
        SetExtra(842, "Yeni Granada Genel Valiliği  •  Karakas (Venezuella)", GetProvinceColor("Yeni Granada Genel Valiliği", "#c99132", 842));
        SetExtra(843, "Yeni Granada Genel Valiliği  •  Quito (Ekvador)", GetProvinceColor("Yeni Granada Genel Valiliği", "#c99132", 843));
        SetExtra(844, "Yeni Granada Genel Valiliği  •  Panama", GetProvinceColor("Yeni Granada Genel Valiliği", "#c99132", 844));
        SetExtra(845, "Peru Genel Valiliği  •  Trujillo (Kuzey Peru)", GetProvinceColor("Peru Genel Valiliği", "#5d9aa6", 845));
        SetExtra(846, "Peru Genel Valiliği  •  Cuzco & Arequipa", GetProvinceColor("Peru Genel Valiliği", "#5d9aa6", 846));
        SetExtra(847, "Şili Genel Kaptanlığı  •  Santiago", GetProvinceColor("Şili Genel Kaptanlığı", "#c47451", 847));
        SetExtra(848, "Brezilya Genel Valiliği  •  Bahia (Salvador)", GetProvinceColor("Brezilya Genel Valiliği", "#3d8754", 848));
        SetExtra(849, "Brezilya Genel Valiliği  •  São Paulo & Rio Grande", GetProvinceColor("Brezilya Genel Valiliği", "#3d8754", 849));
        SetExtra(850, "Brezilya Genel Valiliği  •  Mato Grosso & Goiás", GetProvinceColor("Brezilya Genel Valiliği", "#3d8754", 850));
        SetExtra(851, "Río de la Plata Genel Valiliği  •  Tucumán & Mendoza", GetProvinceColor("Río de la Plata Genel Valiliği", "#c9a85c", 851));
        SetExtra(852, "Tehuelçe  •  Güney Patagonya (Santa Cruz)", GetProvinceColor("Tehuelçe", "#9aa382", 852));
        SetExtra(853, "Mapuche Konfederasyonu  •  Batı Patagonya (Aysén)", GetProvinceColor("Mapuche Konfederasyonu", "#b38b59", 853));

        // Kuzey Amerika eyalet ayrımları
        SetExtra(854, "Quebec  •  Yukarı Kanada (Ontario)", GetProvinceColor("Quebec", "#5b5696", 854));
        SetExtra(855, "Quebec  •  New Brunswick & Gaspé", GetProvinceColor("Quebec", "#5b5696", 855));
        SetExtra(856, "Rupert Toprağı  •  Ungava & Doğu Hudson", GetProvinceColor("Rupert Toprağı", "#a86b58", 856));
        SetExtra(857, "Rupert Toprağı  •  Yeni Kaledonya (BC)", GetProvinceColor("Rupert Toprağı", "#a86b58", 857));
        SetExtra(858, "Luisiana  •  Yukarı Luisiana (Arkansas)", GetProvinceColor("Luisiana", "#b56852", 858));
        SetExtra(859, "Yeni İspanya  •  Kaliforniya", GetProvinceColor("Yeni İspanya", "#c99738", 859));
        SetExtra(860, "Yeni İspanya  •  Sonora & Chihuahua", GetProvinceColor("Yeni İspanya", "#c99738", 860));
        SetExtra(861, "Yeni İspanya  •  Yucatán & Tabasco", GetProvinceColor("Yeni İspanya", "#c99738", 861));
        SetExtra(862, "Yeni İspanya  •  Guatemala (Orta Amerika)", GetProvinceColor("Yeni İspanya", "#c99738", 862));

        // Hollanda Doğu Hint Adaları & Afganistan
        SetExtra(863, "Hollanda Doğu Hint Adaları  •  Sumatra", GetProvinceColor("Hollanda Doğu Hint Adaları", "#cf7b34", 863));
        SetExtra(864, "Hollanda Doğu Hint Adaları  •  Kalimantan (Borneo)", GetProvinceColor("Hollanda Doğu Hint Adaları", "#cf7b34", 864));
        SetExtra(865, "Hollanda Doğu Hint Adaları  •  Sulawesi & Moluklar", GetProvinceColor("Hollanda Doğu Hint Adaları", "#cf7b34", 865));
        SetExtra(866, "Afganistan (Dürrani)  •  Herat & Kandahar", GetProvinceColor("Afganistan (Dürrani)", "#6b8e55", 866));

        // Patagonya 1792 devlet/bolge ayrimi
        SetExtra(758, "Mapuche Konfederasyonu  •  Araukanya", GetProvinceColor("Mapuche Konfederasyonu", "#b38b59", 758));
        SetExtra(759, "Tehuelçe  •  Doğu Patagonya", GetProvinceColor("Tehuelçe", "#9aa382", 759));
        SetExtra(760, "Ateş Toprağı  •  Tierra del Fuego", GetProvinceColor("Ateş Toprağı", "#7c8f99", 760));

        // Bati Akdeniz adalari
        SetExtra(761, "Sardinya Krallığı  •  Sardunya", GetProvinceColor("Sardinya Krallığı", "#567da6", 761));
        SetExtra(762, "Fransa Krallığı  •  Korsika", GetProvinceColor("Fransa Krallığı", "#3a5a8c", 762));
        SetExtra(763, "İspanya Krallığı  •  Balear Adaları", GetProvinceColor("İspanya Krallığı", "#d4a644", 763));
        SetExtra(764, "Malta Şövalyeleri  •  Malta", GetProvinceColor("Malta Şövalyeleri", "#b03b3b", 764));

        // Bolunen buyuk eyaletler
        SetExtra(765, "Brezilya Genel Valiliği  •  Bahia & Pernambuco", GetProvinceColor("Brezilya Genel Valiliği", "#3d8754", 765));
        SetExtra(766, "Brezilya Genel Valiliği  •  Grão-Pará & Amazonya", GetProvinceColor("Brezilya Genel Valiliği", "#3d8754", 766));
        SetExtra(767, "Río de la Plata Genel Valiliği  •  Córdoba & Cuyo", GetProvinceColor("Río de la Plata Genel Valiliği", "#c9a85c", 767));
        SetExtra(768, "Río de la Plata Genel Valiliği  •  Yukarı Peru & Tucumán", GetProvinceColor("Río de la Plata Genel Valiliği", "#c9a85c", 768));
        SetExtra(769, "Yeni İspanya  •  Yeni Leon & Texas", GetProvinceColor("Yeni İspanya", "#c99738", 769));
        SetExtra(770, "Rupert Toprağı  •  Athabasca & Batı Kanada", GetProvinceColor("Rupert Toprağı", "#a86b58", 770));
        SetExtra(771, "Rus İmparatorluğu  •  Lena & Kuzey Yenisey", GetProvinceColor("Rus İmparatorluğu", "#4a7352", 771));
        SetExtra(772, "Rus İmparatorluğu  •  Yeniseysk & Turuhansk", GetProvinceColor("Rus İmparatorluğu", "#4a7352", 772));
        SetExtra(773, "Rus İmparatorluğu  •  Ob & Yamal", GetProvinceColor("Rus İmparatorluğu", "#4a7352", 773));
        SetExtra(774, "Rus İmparatorluğu  •  Transbaykalya (Çita)", GetProvinceColor("Rus İmparatorluğu", "#4a7352", 774));
        SetExtra(775, "Rus İmparatorluğu  •  Peçora & Komi", GetProvinceColor("Rus İmparatorluğu", "#4a7352", 775));
        SetExtra(776, "Qing Hanedanı  •  Heilongjiang & Amur", GetProvinceColor("Qing Hanedanı", "#d1a838", 776));
        SetExtra(777, "Qing Hanedanı  •  Tarım & Hotan", GetProvinceColor("Qing Hanedanı", "#d1a838", 777));
        SetExtra(748, "Şirvan Hanlığı  •  Şirvan & Şamahı", GetProvinceColor("Şirvan Hanlığı", "#b86f48", 748));
        SetExtra(778, "Bakü & Kuba Hanlığı  •  Bakü / Kuba", GetProvinceColor("Bakü & Kuba Hanlığı", "#4e789c", 778));
        SetExtra(779, "Karabağ Hanlığı  •  Karabağ (Şuşa)", GetProvinceColor("Karabağ Hanlığı", "#9e566e", 779));
        SetExtra(780, "Gence & Şeki Hanlığı  •  Gence / Şeki", GetProvinceColor("Gence & Şeki Hanlığı", "#c9a64c", 780));
        SetExtra(783, "İmereti Krallığı  •  Kutaisi (Batı Gürcistan)", GetProvinceColor("İmereti Krallığı", "#a85f3c", 783));
        SetExtra(784, "Kartli-Kaheti Krallığı  •  Tiflis (Doğu Gürcistan)", GetProvinceColor("Kartli-Kaheti Krallığı", "#6b4f8c", 784));
        _provCenters[748] = new Vector2(5033.2f, 1730.6f);
        _provCenters[755] = new Vector2(4862.3f, 1593.9f);
        _provCenters[778] = new Vector2(5071.3f, 1770.7f);
        _provCenters[779] = new Vector2(5015.6f, 1782.4f);
        _provCenters[780] = new Vector2(4984.4f, 1720.9f);
        SetExtra(781, "Osmanlı İmparatorluğu  •  Sudan (Sevakin) Sancağı", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 781));
        SetExtra(782, "Osmanlı İmparatorluğu  •  Habeş Eyaleti (Masava)", GetProvinceColor("Osmanlı İmparatorluğu", "#9e3430", 782));
        SetExtra(12, "Eflak Voyvodalığı (Osmanlı Vasalı)  •  Bükreş", new Color("c9a24b"));
        SetExtra(13, "Boğdan Voyvodalığı (Osmanlı Vasalı)  •  Yaş", new Color("4e7496"));
        _provCenters[12] = new Vector2(4571.3f, 1610.5f);
        _provCenters[13] = new Vector2(4609.4f, 1522.6f);
        _provCenters[32] = new Vector2(4881.8f, 2354.6f);
        _provCenters[781] = new Vector2(4741.2f, 2370.3f);
        _provCenters[782] = new Vector2(4843.8f, 2526.5f);

        // Eklenen/bolunen eyaletlerin arazi/tiklama merkezleri
        _provCenters[756] = new Vector2(4590.8f, 1769.7f);
        _provCenters[757] = new Vector2(4486.3f, 1631.0f);
        _provCenters[758] = new Vector2(2385.7f, 4724.6f);
        _provCenters[759] = new Vector2(2530.3f, 4270.5f);
        _provCenters[760] = new Vector2(2478.5f, 4930.7f);
        _provCenters[761] = new Vector2(4201.2f, 1769.7f);
        _provCenters[762] = new Vector2(4201.2f, 1701.3f);
        _provCenters[763] = new Vector2(4066.4f, 1799.0f);
        _provCenters[764] = new Vector2(4321.3f, 1931.8f);
        _provCenters[765] = new Vector2(2957.0f, 3266.7f);
        _provCenters[766] = new Vector2(2692.4f, 3198.3f);
        _provCenters[767] = new Vector2(2702.1f, 3824.3f);
        _provCenters[768] = new Vector2(2527.3f, 3547.0f);
        _provCenters[769] = new Vector2(1682.6f, 2152.5f);
        _provCenters[770] = new Vector2(1767.6f, 1231.6f);
        _provCenters[771] = new Vector2(7252.9f, 705.3f);
        _provCenters[772] = new Vector2(6043.0f, 556.9f);
        _provCenters[773] = new Vector2(5457.0f, 643.8f);
        _provCenters[774] = new Vector2(6531.2f, 1245.3f);
        _provCenters[775] = new Vector2(5179.7f, 663.3f);
        _provCenters[776] = new Vector2(6839.8f, 1338.1f);
        _provCenters[777] = new Vector2(6018.6f, 1813.6f);
    }

    private void InitModeLut()
    {
        _modeLutImg = Image.CreateEmpty(4096, 1, false, Image.Format.Rgba8);
        _modeLutTex = ImageTexture.CreateFromImage(_modeLutImg);
        // Eklenen/bolunen eyaletler (756-771) artik lut_tex yuklenmeden ONCE RegisterExtraProvinces() icinde boyaniyor.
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
                float t = Mathf.Clamp((am.NeighborCount + am.StraitCount) / 8f, 0f, 1f);
                col = am.Coastal
                    ? new Color(0.18f, 0.56f - t * 0.14f, 0.62f, 0.84f)   // Acik deniz kiyisi: turkuaz
                    : am.InlandSea
                        ? new Color(0.28f, 0.44f, 0.50f, 0.82f)           // Kapali ic deniz (Hazar/Aral): petrol mavisi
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
            Text = "1792 3D Harita  |  Kaydır: WASD / Sağ Tık  •  Yakınlaş: Tekerlek  •  Modlar: 1-6"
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
            OffsetLeft = -424f,
            OffsetRight = -18f,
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

        _cardMeta = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _cardMeta.AddThemeFontSizeOverride("font_size", 12);
        _cardMeta.AddThemeColorOverride("font_color", new Color("b8c4bd"));

        _cardLore = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(248f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _cardLore.AddThemeFontSizeOverride("font_size", 11);
        _cardLore.AddThemeColorOverride("font_color", new Color("d6cbb2"));

        cardBox.AddChild(_cardTitle);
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

    private float TerrainHeightAt(Vector2 w)
    {
        float coast = Mathf.SmoothStep(0.366f, 0.58f, Sample(_coast, w));
        float elev = Mathf.Clamp(Sample(_terrain, w), 0f, 1f);
        return Mathf.Lerp(0.0f, Mathf.Pow(elev, 1.08f) * HeightScale + 0.16f, coast);
    }

    private float FlatHeightAt(Vector2 w)
    {
        float coast = Mathf.SmoothStep(0.366f, 0.58f, Sample(_coast, w));
        return Mathf.Lerp(0.0f, 0.10f, coast);
    }

    // terrain3d.gdshader vertex() ile birebir ayni yukseklik (Mod 2 & Mod 3 dahil)
    private float HeightAt(Vector2 w) => Mathf.Lerp(TerrainHeightAt(w), FlatHeightAt(w), _atlasBlend);

    private float MaxHeightNear(Vector2 w, float r, bool terrain)
    {
        float best = terrain ? TerrainHeightAt(w) : FlatHeightAt(w);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                var pt = w + new Vector2(dx * r * 0.5f, dy * r * 0.5f);
                best = Mathf.Max(best, terrain ? TerrainHeightAt(pt) : FlatHeightAt(pt));
            }
        return best;
    }

    private void SpawnCurvedLabel(
        string text, List<Vector2> rawPts, SystemFont font, int fontSize, float pxSize,
        Color ink, float usableRatio, bool isSea, float extraTracking = 0.0f, int labelTier = 1)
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
        float flatBaseY = isSea ? 0.22f : Mathf.Max(MaxHeightNear(midPt, totalLen * 0.26f, terrain: false), 0.15f) + 0.24f;
        float terrBaseY = isSea ? 0.22f : Mathf.Max(MaxHeightNear(midPt, totalLen * 0.26f, terrain: true), 0.15f) + 0.28f;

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

            float flatY = isSea ? flatBaseY : Mathf.Max(flatBaseY, FlatHeightAt(pos) + 0.18f);
            float terrY = isSea ? terrBaseY : Mathf.Max(terrBaseY, TerrainHeightAt(pos) + 0.24f);
            float yNow = Mathf.Lerp(terrY, flatY, _atlasBlend);

            var chLbl = new Label3D
            {
                Text = ch.ToString(),
                Font = font,
                FontSize = fontSize,
                PixelSize = pxSize * fitScale,
                OutlineSize = isSea ? 1 : 2,
                Modulate = ink,
                OutlineModulate = isSea ? new Color(0.92f, 0.95f, 0.96f, 0.14f) : new Color(0.95f, 0.91f, 0.82f, 0.48f),
                Position = new Vector3(pos.X * S, yNow, (pos.Y + Top) * S),
                RotationDegrees = new Vector3(-90f, yawDeg, 0f),
                DoubleSided = false,
                RenderPriority = isSea ? 6 : 10,
                AlphaCut = Label3D.AlphaCutMode.Disabled,
                Billboard = BaseMaterial3D.BillboardModeEnum.Disabled
            };
            AddChild(chLbl);
            if (isSea) _seaLabels.Add(chLbl);
            else
            {
                _countryLabels.Add((chLbl, flatY, terrY, labelTier));
                float glyphHalf = Mathf.Clamp(fontSize * pxSize * fitScale * 0.42f, 0.7f, 4.5f);
                _countryGlyphBoxes.Add((new Vector2(pos.X * S, (pos.Y + Top) * S), new Vector2(glyphHalf, glyphHalf * 0.78f)));
            }
        }
    }

    private void BuildCountryLabels(JsonElement docRoot)
    {
        var serifFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 20,
            MsdfSize = 72,
            GenerateMipmaps = true
        };

        // Victoria 3 tarzı koyu demir-mazı / sepya kartografik mürekkep
        var ink = new Color(0.055f, 0.040f, 0.028f, 0.95f);
        var skipSpines = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RUMELİ", "SURİYE" };

        // Büyük devletlere doğal bölge ekseni eğimi / kavis (Victoria 3 hibrit hiyerarşisi)
        var spineOverrides = new Dictionary<string, (List<Vector2> Pts, int Sz, float Ratio)>(StringComparer.OrdinalIgnoreCase)
        {
            ["OSMANLI İMPARATORLUĞU"] = (new List<Vector2> { new(4508f, 1680f), new(4632f, 1740f), new(4762f, 1796f), new(4898f, 1840f) }, 23, 0.80f),
            ["FRANSA"]                = (new List<Vector2> { new(3990f, 1598f), new(4056f, 1558f), new(4122f, 1528f) }, 21, 0.78f),
            ["AVUSTURYA"]             = (new List<Vector2> { new(4292f, 1558f), new(4402f, 1528f), new(4512f, 1508f) }, 17, 0.78f),
            ["İSPANYA"]               = (new List<Vector2> { new(3852f, 1838f), new(3916f, 1812f), new(3978f, 1796f) }, 18, 0.78f),
            ["PRUSYA"]                = (new List<Vector2> { new(4265f, 1346f), new(4336f, 1322f), new(4406f, 1302f) }, 13, 0.78f),
        };

        if (docRoot.TryGetProperty("labelSpines", out var spines))
        {
            foreach (var sp in spines.EnumerateArray())
            {
                string rawText = (sp.GetProperty("text").GetString() ?? "").Trim();
                if (string.IsNullOrWhiteSpace(rawText) || skipSpines.Contains(rawText)) continue;

                string display = rawText.Replace("\n", " ").Trim();
                List<Vector2> pts;
                int sz;
                float usableRatio;
                if (spineOverrides.TryGetValue(display, out var ov))
                {
                    pts = ov.Pts;
                    sz = ov.Sz;
                    usableRatio = ov.Ratio;
                }
                else
                {
                    pts = new List<Vector2>();
                    foreach (var pt in sp.GetProperty("pts").EnumerateArray())
                        pts.Add(new Vector2(pt[0].GetSingle(), pt[1].GetSingle()));
                    sz = sp.TryGetProperty("sizeHint", out var sh) ? Mathf.Clamp(sh.GetInt32(), 10, 30) : 16;
                    usableRatio = display.Length >= 14 ? 0.72f : 0.76f;
                }

                float approxLen = 0f;
                for (int pi = 1; pi < pts.Count; pi++) approxLen += pts[pi].DistanceTo(pts[pi - 1]);
                int tier = (sz >= 19 || approxLen >= 220f) ? 0 : (sz >= 14 || approxLen >= 115f) ? 1 : 2;
                SpawnCurvedLabel(display, pts, serifFont, sz * 3, 0.032f, ink, usableRatio, isSea: false, labelTier: tier);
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

        var seaInk = new Color(0.11f, 0.19f, 0.26f, 0.84f);
        var seas = new (string Name, float X0, float Y0, float Xm, float Ym, float X1, float Y1, int Size)[]
        {
            ("ATLAS OKYANUSU",  2740f, 2440f, 3080f, 2360f, 3420f, 2310f, 32),
            ("BÜYÜK OKYANUS",    660f, 2740f,  980f, 2670f, 1300f, 2620f, 34),
            ("HİNT OKYANUSU",   5440f, 3360f, 5760f, 3410f, 6080f, 3350f, 30),
            ("AKDENİZ",         4185f, 1958f, 4345f, 1938f, 4505f, 1958f, 15),
            ("KARADENİZ",       4665f, 1682f, 4752f, 1664f, 4838f, 1680f, 11),
            ("ADALAR DENİZİ",   4536f, 1806f, 4550f, 1802f, 4564f, 1804f, 6),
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
        var deskMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.14f, 0.095f, 0.068f),
            Roughness = 0.88f,
            MetallicSpecular = 0.12f
        };
        var deskMesh = new PlaneMesh
        {
            Size = new Vector2(size.X * 1.65f + 420f, size.Y + 420f),
            CenterOffset = new Vector3(size.X * 0.5f, -0.55f, size.Y * 0.5f)
        };
        AddChild(new MeshInstance3D { Mesh = deskMesh, MaterialOverride = deskMat });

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
            foreach (float x in Array.Empty<float>()) // Faz 21: Pasifik kesintisiz birlestigi icin yan kenar etiketleri kaldirildi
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

        var ordered = new List<(string City, Vector2 WorldPos, int Tier)>(cities.Count);
        foreach (var (city, _, wp, isCap, _) in cities)
        {
            int tier = isCap ? (MajorCapitals.Contains(city) ? 0 : 1) : 2;
            ordered.Add((city, wp, tier));
        }
        ordered.Sort((a, b) => a.Tier.CompareTo(b.Tier));

        foreach (var (city, wp, tier) in ordered)
        {
            bool isCap = tier <= 1;
            var font = isCap ? capFont : cityFont;
            int fontSize = tier == 0 ? 38 : (tier == 1 ? 34 : 26);
            float pxSize = tier == 0 ? 0.021f : (tier == 1 ? 0.0185f : 0.0165f);
            string txt = tier == 0 ? $"★ {city}" : (tier == 1 ? $"◆ {city}" : $"• {city}");
            Vector2 textSz = font.GetStringSize(txt, HorizontalAlignment.Left, -1, fontSize) * pxSize;
            Vector2 halfBox = new(textSz.X * 0.54f + 0.55f, textSz.Y * 0.58f + 0.38f);

            var ink = new Color(0.12f, 0.09f, 0.06f, 0.95f);
            var halo = new Color(0.96f, 0.92f, 0.84f, 0.78f);
            float flatY = FlatHeightAt(wp) + (tier == 0 ? 0.34f : 0.30f);
            float terrY = TerrainHeightAt(wp) + (tier == 0 ? 0.38f : 0.34f);

            var lbl3d = new Label3D
            {
                Text = txt,
                Font = font,
                FontSize = fontSize,
                PixelSize = pxSize,
                OutlineSize = tier == 0 ? 3 : 2,
                Modulate = ink,
                OutlineModulate = halo,
                Position = new Vector3(wp.X * S, Mathf.Lerp(terrY, flatY, _atlasBlend), (wp.Y + Top) * S),
                RotationDegrees = new Vector3(-90f, 0f, 0f),
                DoubleSided = false,
                NoDepthTest = true,
                RenderPriority = tier == 0 ? 14 : (tier == 1 ? 13 : 12),
                Visible = tier == 0
            };
            AddChild(lbl3d);
            _cityLabels.Add((lbl3d, tier, flatY, terrY, new Vector2(wp.X * S, (wp.Y + Top) * S), halfBox));
        }
    }

    private void SyncLabelHeightsAndSeaColors()
    {
        foreach (var (lbl, flatY, terrY, _) in _countryLabels)
        {
            var p = lbl.Position;
            p.Y = Mathf.Lerp(terrY, flatY, _atlasBlend);
            lbl.Position = p;
        }
        foreach (var (lbl, _, flatY, terrY, _, _) in _cityLabels)
        {
            var p = lbl.Position;
            p.Y = Mathf.Lerp(terrY, flatY, _atlasBlend);
            lbl.Position = p;
        }
        UpdateSeaLabelColors();
    }

    private void UpdateSeaLabelColors()
    {
        float seaAlpha = Mathf.Lerp(0.56f, 0.80f, Mathf.SmoothStep(55f, 260f, Distance));
        var physCol = new Color(0.88f, 0.93f, 0.95f, seaAlpha);
        var atlasCol = new Color(0.15f, 0.22f, 0.27f, seaAlpha * 0.92f);
        var seaCol = physCol.Lerp(atlasCol, _atlasBlend);
        if (Mathf.Abs(seaCol.R - _lastSeaCol.R) < 0.004f && Mathf.Abs(seaCol.A - _lastSeaCol.A) < 0.004f)
            return;
        _lastSeaCol = seaCol;
        var seaHalo = new Color(0.92f, 0.95f, 0.96f, Mathf.Lerp(0.24f, 0.0f, _atlasBlend) * seaAlpha);
        int seaOutline = _atlasBlend > 0.5f ? 0 : 1;
        foreach (var sl in _seaLabels)
        {
            sl.Modulate = seaCol;
            sl.OutlineModulate = seaHalo;
            sl.OutlineSize = seaOutline;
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
        UpdateTerrainLod();

        float w = Mathf.Clamp(Distance * 0.00105f, 0.085f, 0.42f);
        float provAlpha = 0.28f * (1f - Mathf.SmoothStep(150f, 360f, Distance));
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

        float baseCAlpha = _atlasBlend > 0.5f
            ? Mathf.SmoothStep(48f, 86f, Distance)
            : Mathf.SmoothStep(74f, 128f, Distance);
        if (Mathf.Abs(baseCAlpha - _lastCountryAlpha) >= 0.005f || Mathf.Abs(Distance - _lastLabelDist) >= 1.5f)
        {
            _lastCountryAlpha = baseCAlpha;
            _lastLabelDist = Distance;
            // Uzak zoomda kucuk Avrupa devletlerinin etiketleri yumusakca gizlenir (cakisma yok)
            float t0 = baseCAlpha;
            float t1 = baseCAlpha * (1f - Mathf.SmoothStep(340f, 480f, Distance) * 0.85f);
            float t2 = baseCAlpha * (1f - Mathf.SmoothStep(185f, 275f, Distance));
            bool isAtlasInk = _atlasBlend > 0.5f;
            foreach (var (l, _, _, tier) in _countryLabels)
            {
                float a = tier == 0 ? t0 : (tier == 1 ? t1 : t2);
                bool vis = a > 0.03f;
                l.Visible = vis;
                if (vis)
                {
                    l.OutlineSize = isAtlasInk ? 0 : 2;
                    l.Modulate = isAtlasInk
                        ? new Color(0.16f, 0.125f, 0.095f, 0.90f * a)
                        : new Color(0.055f, 0.040f, 0.028f, 0.95f * a);
                    l.OutlineModulate = isAtlasInk
                        ? new Color(0.95f, 0.92f, 0.85f, 0.0f)
                        : new Color(0.95f, 0.91f, 0.82f, 0.48f * a);
                }
            }
        }

        UpdateSeaLabelColors();

        float atlasCityMul = 1f - 0.15f * _atlasBlend;
        float majorAlpha = (1f - Mathf.SmoothStep(160f, 235f, Distance)) * atlasCityMul;
        float capAlpha = (1f - Mathf.SmoothStep(102f, 150f, Distance)) * atlasCityMul;
        float cityAlpha = (1f - Mathf.SmoothStep(54f, 88f, Distance)) * (1f - _atlasBlend * 0.45f);
        if (Mathf.Abs(majorAlpha - _lastMajorAlpha) >= 0.005f || Mathf.Abs(capAlpha - _lastCapAlpha) >= 0.005f || Mathf.Abs(cityAlpha - _lastCityAlpha) >= 0.005f || Mathf.Abs(Distance - _lastCityOverlapDist) >= 3.0f)
        {
            _lastMajorAlpha = majorAlpha;
            _lastCapAlpha = capAlpha;
            _lastCityAlpha = cityAlpha;
            _lastCityOverlapDist = Distance;
            // Faz 2: Oncelik sirasina gore (Tier 0 -> 1 -> 2) uzaysal cakisma engelleme
            float padScale = Mathf.Clamp(Distance / 68f, 0.82f, 1.45f);
            var placed = new List<(Vector2 Pos, Vector2 Half)>(64);
            bool checkCountryOverlap = _lastCountryAlpha > 0.35f;
            foreach (var (lbl, tier, _, _, mapPos, halfBox) in _cityLabels)
            {
                float a = tier == 0 ? majorAlpha : (tier == 1 ? capAlpha : cityAlpha);
                if (a <= 0.02f)
                {
                    lbl.Visible = false;
                    continue;
                }
                Vector2 hb = halfBox * padScale;
                bool overlaps = false;
                if (checkCountryOverlap && tier >= 2)
                {
                    for (int gi = 0; gi < _countryGlyphBoxes.Count; gi++)
                    {
                        if (!_countryLabels[gi].Lbl.Visible) continue;
                        var (gPos, gHalf) = _countryGlyphBoxes[gi];
                        if (Mathf.Abs(mapPos.X - gPos.X) < hb.X + gHalf.X &&
                            Mathf.Abs(mapPos.Y - gPos.Y) < hb.Y + gHalf.Y)
                        {
                            overlaps = true;
                            break;
                        }
                    }
                }
                if (overlaps)
                {
                    lbl.Visible = false;
                    continue;
                }
                for (int pi = 0; pi < placed.Count; pi++)
                {
                    var (pPos, pHalf) = placed[pi];
                    if (Mathf.Abs(mapPos.X - pPos.X) < hb.X + pHalf.X &&
                        Mathf.Abs(mapPos.Y - pPos.Y) < hb.Y + pHalf.Y)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps)
                {
                    lbl.Visible = false;
                    continue;
                }
                placed.Add((mapPos, hb));
                lbl.Visible = true;
                lbl.OutlineSize = _atlasBlend > 0.5f ? 0 : (tier == 0 ? 3 : 2);
                lbl.Modulate = new Color(0.14f, 0.11f, 0.08f, 0.94f * a);
                lbl.OutlineModulate = new Color(0.96f, 0.92f, 0.84f, Mathf.Lerp(0.84f, 0.12f, _atlasBlend) * a);
            }
        }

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
        return $"{bio} • {elevM.ToString("N0", TrCulture)} m";
    }

    private void UpdateStatusBar()
    {
        int active = _selectedId >= 2 ? _selectedId : _hoveredId;
        string name = active >= 2 && _names.TryGetValue(active, out var n) ? n : "Açık Deniz / Sahipsiz Bölge";
        string tag = active == _selectedId && _selectedId >= 2 ? " [Seçili]" : "";
        string terrInfo = active >= 2 && _provCenters.TryGetValue(active, out var pc) ? $"   |   {DescribeTerrain(pc)}" : "";
        int mIdx = Mathf.Clamp((int)(_seasonPhase * 12f) % 12, 0, 11);
        if (_statusLabel != null) _statusLabel.Text = $"{MonthsTr[mIdx]} 1792 • {name}{tag} | Mesafe: {Distance:F0} | Q/E: Mevsim";
        if (_infoCard != null)
        {
            if (active >= 2 && _names.TryGetValue(active, out var fullName))
            {
                var parts = fullName.Split('•');
                string cName = parts[0].Trim();
                string pName = parts.Length > 1 ? parts[1].Trim() : "Vilayet";
                string adjInfo = "";
                if (_adjMeta.TryGetValue(active, out var am))
                {
                    string coastTag = am.Coastal ? "Kıyı" : (am.InlandSea ? "İç Deniz" : "İç Bölge");
                    string straitTxt = am.StraitCount > 0 ? $", {am.StraitCount} boğaz" : "";
                    adjInfo = $" • {coastTag} ({am.NeighborCount} komşu{straitTxt})";
                }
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
        bool blendChanged = false;
        float targetBlend = (_mapMode == 2 || _mapMode == 3) ? 1f : 0f;
        if (Mathf.Abs(_atlasBlend - targetBlend) > 0.002f)
        {
            _atlasBlend = Mathf.Lerp(_atlasBlend, targetBlend, Mathf.Clamp((float)delta * 4.5f, 0f, 1f));
            if (Mathf.Abs(_atlasBlend - targetBlend) <= 0.002f) _atlasBlend = targetBlend;
            _land.SetShaderParameter("atlas_blend", _atlasBlend);
            _visuals?.SetAtlasBlend(_atlasBlend);
            _vignetteMat?.SetShaderParameter("intensity", Mathf.Lerp(0.22f, 0.42f, _atlasBlend));
            SyncLabelHeightsAndSeaColors();
            bool wantTerrainShadows = _atlasBlend < 0.45f;
            if (wantTerrainShadows != _terrainCastShadows)
            {
                _terrainCastShadows = wantTerrainShadows;
                var sm = wantTerrainShadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
                for (int ci = 0; ci < _terrainChunks.Count; ci++)
                    _terrainChunks[ci].CastShadow = sm;
            }
            blendChanged = true;
        }

        float speed = Distance * (Input.IsKeyPressed(Key.Shift) ? 1.8f : 0.85f) * (float)delta;
        var dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1;
        if (dir != Vector2.Zero) _targetFocus += dir.Normalized() * speed;
        _targetDistance = Mathf.Clamp(_targetDistance, 32f, 670f);
        float _wrapW = WorldW * S;
        if (_targetFocus.X < 0f) { _targetFocus.X += _wrapW; Focus = new Vector2(Focus.X + _wrapW, Focus.Y); }
        else if (_targetFocus.X >= _wrapW) { _targetFocus.X -= _wrapW; Focus = new Vector2(Focus.X - _wrapW, Focus.Y); }
        _targetFocus.Y = Mathf.Clamp(_targetFocus.Y, 12f, (WorldH + Top) * S + 8f);
        float camLerp = Mathf.Clamp((float)delta * 10.5f, 0f, 1f);
        bool camMoved = false;
        if (Focus.DistanceSquaredTo(_targetFocus) > 0.0004f || Mathf.Abs(Distance - _targetDistance) > 0.01f)
        {
            Focus = Focus.Lerp(_targetFocus, camLerp);
            Distance = Mathf.Lerp(Distance, _targetDistance, camLerp);
            UpdateCamera();
            camMoved = true;
        }

        var mouse = GetViewport().GetMousePosition();
        if (!camMoved && !blendChanged && mouse.DistanceSquaredTo(_lastMouseScreen) < 0.25f) return;
        _lastMouseScreen = mouse;

        int id = PickProvinceIdAtScreen(mouse);
        int nextHover = id >= 2 ? id : -1;
        if (nextHover != _hoveredId)
        {
            _hoveredId = nextHover;
            _land.SetShaderParameter("hovered_id", _hoveredId);
            UpdateStatusBar();
        }
    }

    private int PickProvinceIdAtScreen(Vector2 screenPos)
    {
        Vector3 o = _cam.ProjectRayOrigin(screenPos), d = _cam.ProjectRayNormal(screenPos);
        if (d.Y >= -0.01f) return -1;

        // Yukseklik alani uzerinde ikili bolme (bisection) ile hassas kesisim
        float tHi = Mathf.Max(0f, (8.5f - o.Y) / d.Y);
        float tLo = Mathf.Max(tHi, (0.0f - o.Y) / d.Y);
        if (tLo < tHi) (tHi, tLo) = (tLo, tHi);
        float tBest = tLo;
        float tA = tHi, tB = tLo;
        // Once kaba tarama ile ilk yuzey gecisini bul
        const int coarseSteps = 10;
        float prevT = tA;
        Vector3 p0 = o + d * prevT;
        float prevDiff = p0.Y - HeightAt(new Vector2(p0.X / S, p0.Z / S - Top));
        for (int s = 1; s <= coarseSteps; s++)
        {
            float t = Mathf.Lerp(tA, tB, s / (float)coarseSteps);
            Vector3 p = o + d * t;
            float diff = p.Y - HeightAt(new Vector2(p.X / S, p.Z / S - Top));
            if (diff <= 0f && prevDiff > 0f)
            {
                tA = prevT;
                tB = t;
                break;
            }
            prevT = t;
            prevDiff = diff;
        }
        // Ardindan 8 adim ikili bolme (sub-pixel keskinlik)
        for (int i = 0; i < 8; i++)
        {
            float tm = 0.5f * (tA + tB);
            Vector3 pm = o + d * tm;
            float diff = pm.Y - HeightAt(new Vector2(pm.X / S, pm.Z / S - Top));
            if (diff > 0f) tA = tm;
            else tB = tm;
        }
        tBest = 0.5f * (tA + tB);
        Vector3 hit = o + d * tBest;
        Vector2 w = new Vector2(hit.X / S, hit.Z / S - Top);

        int px = Mathf.PosMod((int)MathF.Floor(w.X / WorldW * _idsW), _idsW);
        int py = Mathf.Clamp((int)MathF.Floor((w.Y + Top) / (WorldH + Top) * _idsH), 0, _idsH - 1);
        int id = GetProvinceIdAtPixel(px, py);
        if (id >= 2) return id;

        // Kucuk adalar ve dar kiyilar icin zoom'a bagli en yakin kara parcasi arama
        if (id == 0)
        {
            int maxR = Mathf.Clamp((int)(Distance / 110f) + 2, 2, 5);
            int bestId = -1;
            int bestD2 = int.MaxValue;
            for (int r = 1; r <= maxR; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    int yy = py + dy;
                    if ((uint)yy >= (uint)_idsH) continue;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        int xx = px + dx;
                        if ((uint)xx >= (uint)_idsW) continue;
                        int cand = _idGrid[yy * _idsW + xx];
                        if (cand >= 2)
                        {
                            int d2 = dx * dx + dy * dy;
                            if (d2 < bestD2)
                            {
                                bestD2 = d2;
                                bestId = cand;
                            }
                        }
                    }
                }
                if (bestId >= 2) return bestId;
            }
        }
        return id;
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
        else if (k.Keycode == Key.F10)
        {
            _atlasDebug = (_atlasDebug + 1) % 4;
            _land.SetShaderParameter("atlas_debug", _atlasDebug);
            GD.Print($"[AtlasDebug] mod={_atlasDebug} (0=normal, 1=duz renk, 2=parsomen, 3=tepe golge)");
        }
            else if (k.Keycode == Key.Q) { _seasonPhase = (_seasonPhase + 11f / 12f) % 1f; ApplySeason(); }
            else if (k.Keycode == Key.E) { _seasonPhase = (_seasonPhase + 1f / 12f) % 1f; ApplySeason(); }
            else if (k.Keycode == Key.Home) { _targetFocus = new Vector2(472, 200); _targetDistance = 155f; }
        }
        else if (e is InputEventMouseButton { Pressed: true } b)
        {
            if (b.ButtonIndex == MouseButton.WheelUp) { _targetDistance = Mathf.Clamp(_targetDistance * 0.86f, 32f, 670f); }
            else if (b.ButtonIndex == MouseButton.WheelDown) { _targetDistance = Mathf.Clamp(_targetDistance * 1.16f, 32f, 670f); }
            else if (b.ButtonIndex == MouseButton.Left)
            {
                int freshId = PickProvinceIdAtScreen(b.Position);
                _hoveredId = freshId >= 2 ? freshId : -1;
                _selectedId = _hoveredId;
                _land.SetShaderParameter("hovered_id", _hoveredId);
                _land.SetShaderParameter("selected_id", _selectedId);
                UpdateStatusBar();
            }
        }
        else if (e is InputEventMouseMotion m && (m.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
        {
            _targetFocus -= m.Relative * Distance * 0.00072f;
        }
    }

    public override void _ExitTree()
    {
        VictoriaMapProps.SharedIdGrid = null;
        VictoriaMapProps.SharedIdW = 0;
        VictoriaMapProps.SharedIdH = 0;
        VictoriaMapProps.SharedCoast = null;
        VictoriaMapProps.SharedTerrain = null;
        base._ExitTree();
    }
}
