using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace GrandStrategy1792.Map;

public partial class VictoriaMapProps : Node3D
{
    public static ushort[]? SharedIdGrid;
    public static int SharedIdW;
    public static int SharedIdH;
    public static Image? SharedCoast;
    public static Image? SharedTerrain;

    private ShaderMaterial? _land;
    private ShaderMaterial? _treeMat;
    private ShaderMaterial? _cityMat;
    private ShaderMaterial? _shipMat;
    private ShaderMaterial? _portMat;
    private ShaderMaterial? _riverMat;
    private ShaderMaterial? _tradeRouteMat;
    private MeshInstance3D? _tradeRoutesMesh;
    private MultiMesh? _routeShipsMm;
    private readonly List<(Vector2[] Pts, float[] CumLen, float TotalLen, float Speed, float Phase, float Scale)> _routeShips = new();
    private float _shipTime = 0f;
    private bool _userEnabled = true;
    private float _lastScale = -1f;
    private float _lastAtlas = -1f;
    private bool _shadowsOn = true;
    private readonly List<MultiMeshInstance3D> _shadowCasters = new();

    public void Initialize(ShaderMaterial landMaterial)
    {
        _land = landMaterial;
    }

    public void ToggleEnabled()
    {
        _userEnabled = !_userEnabled;
        Visible = _userEnabled;
        GD.Print($"[VictoriaMapProps] 3D Orman ve Sehirler: {(_userEnabled ? "ACIK" : "KAPALI")}");
    }

    public override void _Ready()
    {
        CallDeferred(nameof(BuildWorldProps));
    }

    public override void _Process(double delta)
    {
        if (_land == null || !_userEnabled) return;
        float camDist = _land.GetShaderParameter("cam_dist").AsSingle();
        float atlasBlend = _land.GetShaderParameter("atlas_blend").AsSingle();

        int mapMode = _land.GetShaderParameter("map_mode").AsInt32();
        bool isTradeMode = mapMode == 3;

        float distFade = 1.0f - Mathf.SmoothStep(165.0f, 255.0f, camDist);
        float scale = distFade * (1.0f - Mathf.SmoothStep(0.15f, 0.72f, atlasBlend));
        float riverFade = (1.0f - Mathf.SmoothStep(185.0f, 290.0f, camDist)) * (1.0f - Mathf.SmoothStep(0.10f, 0.65f, atlasBlend));
        float routeAlpha = isTradeMode
            ? 0.92f
            : (mapMode == 0 ? (1.0f - Mathf.SmoothStep(150.0f, 280.0f, camDist)) * (1.0f - atlasBlend) * 0.42f : 0.0f);

        Visible = (scale > 0.015f) || (riverFade > 0.015f) || (routeAlpha > 0.015f);
        if (!Visible) return;

        if (_tradeRoutesMesh != null && _tradeRouteMat != null)
        {
            _tradeRoutesMesh.Visible = routeAlpha > 0.015f;
            if (_tradeRoutesMesh.Visible)
                _tradeRouteMat.SetShaderParameter("route_alpha", routeAlpha);
        }

        if (_routeShipsMm != null && _routeShips.Count > 0 && (scale > 0.05f || isTradeMode))
        {
            _shipTime += (float)delta;
            for (int i = 0; i < _routeShips.Count; i++)
            {
                var rs = _routeShips[i];
                float cycle = (rs.Phase + _shipTime * rs.Speed / Mathf.Max(rs.TotalLen, 1f)) % 2f;
                bool forward = cycle <= 1f;
                float u = forward ? cycle : (2f - cycle);
                Vector2 pos = SampleRoute(rs.Pts, rs.CumLen, u * rs.TotalLen, out Vector2 tan);
                if (!forward) tan = -tan;
                float yaw = Mathf.Atan2(tan.X, tan.Y);
                var basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(new Vector3(rs.Scale, rs.Scale, rs.Scale));
                float y = 0.14f + Mathf.Sin(_shipTime * 1.9f + i * 1.3f) * 0.018f;
                _routeShipsMm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(pos.X, y, pos.Y)));
            }
        }

        bool wantShadows = (camDist < 175.0f) && (atlasBlend < 0.30f);
        if (wantShadows != _shadowsOn)
        {
            _shadowsOn = wantShadows;
            var mode = wantShadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            for (int i = 0; i < _shadowCasters.Count; i++)
            {
                if (GodotObject.IsInstanceValid(_shadowCasters[i]))
                    _shadowCasters[i].CastShadow = mode;
            }
        }

        _treeMat?.SetShaderParameter("cam_dist", camDist);
        if (Mathf.Abs(scale - _lastScale) < 0.004f && Mathf.Abs(atlasBlend - _lastAtlas) < 0.004f) return;
        _lastScale = scale;
        _lastAtlas = atlasBlend;

        _treeMat?.SetShaderParameter("prop_scale", scale);
        _treeMat?.SetShaderParameter("atlas_blend", atlasBlend);
        _treeMat?.SetShaderParameter("cam_dist", camDist);
        _cityMat?.SetShaderParameter("prop_scale", Mathf.Clamp(scale * 1.15f, 0.0f, 1.0f));
        _cityMat?.SetShaderParameter("atlas_blend", atlasBlend);
        _portMat?.SetShaderParameter("prop_scale", Mathf.Clamp(scale * 1.12f, 0.0f, 1.0f));
        _portMat?.SetShaderParameter("atlas_blend", atlasBlend);
        _shipMat?.SetShaderParameter("prop_scale", scale);
        _shipMat?.SetShaderParameter("atlas_blend", atlasBlend);
        if (_riverMat != null)
        {
            float riverAlpha = (1.0f - Mathf.SmoothStep(185.0f, 290.0f, camDist)) * (1.0f - Mathf.SmoothStep(0.10f, 0.65f, atlasBlend));
            _riverMat.SetShaderParameter("river_alpha", riverAlpha);
            _riverMat.SetShaderParameter("atlas_blend", atlasBlend);
        }
    }

    private void BuildWorldProps()
    {
        if (_land == null) return;
        Vector2 mapSize = _land.GetShaderParameter("map_size").AsVector2();
        if (mapSize.X <= 1f || mapSize.Y <= 1f) mapSize = new Vector2(800f, 528f);
        float heightScale = _land.GetShaderParameter("height_scale").AsSingle();
        if (heightScale <= 0.1f) heightScale = 5.8f;

        bool ownsTerr = SharedTerrain == null;
        bool ownsCoast = SharedCoast == null;
        bool useSharedIds = SharedIdGrid != null && SharedIdW > 0 && SharedIdH > 0;

        Image? terrImg = SharedTerrain
                         ?? LoadMapImage("res://assets/map/gpu/terrain_atlas.png")
                         ?? LoadMapImage("res://assets/map/clean/terrain.png");
        Image? coastImg = SharedCoast ?? LoadMapImage("res://assets/map/clean/coast.png");
        Image? idsImg = useSharedIds ? null : LoadMapImage("res://assets/map/clean/ids.png");
        if (terrImg == null || coastImg == null || (!useSharedIds && idsImg == null))
        {
            if (ownsTerr) terrImg?.Dispose();
            if (ownsCoast) coastImg?.Dispose();
            idsImg?.Dispose();
            GD.Print("[VictoriaMapProps] Harita dokulari okunamadi, 3D objeler atlandi.");
            return;
        }

        // Agaclarda yukari egimli normal + yumusak aydinlatma (siyah karabiber nokta gorunumunu yok eder)
        _treeMat = CreatePropShader(swayAmp: 0.030f, bobAmp: 0.0f, roughness: 0.92f, warmGlow: false, softFoliage: true);
        _cityMat = CreatePropShader(swayAmp: 0.0f, bobAmp: 0.0f, roughness: 0.80f, warmGlow: true, softFoliage: false);
        _shipMat = CreatePropShader(swayAmp: 0.016f, bobAmp: 0.022f, roughness: 0.68f, warmGlow: false, softFoliage: false);
        _portMat = CreatePropShader(swayAmp: 0.0f, bobAmp: 0.0f, roughness: 0.84f, warmGlow: true, softFoliage: false);
        _riverMat = CreateRiverShader();
        _tradeRouteMat = CreateTradeRouteShader();

        ArrayMesh pineMesh = BuildPineMesh();
        ArrayMesh oakMesh = BuildBroadleafMesh();
        ArrayMesh cityMesh = BuildCityClusterMesh();
        ArrayMesh capitalMesh = BuildCapitalClusterMesh();
        ArrayMesh portMesh = BuildPortClusterMesh();
        ArrayMesh shipMesh = BuildSailboatMesh();

        const int RegX = 4, RegZ = 3, RegCount = RegX * RegZ;
        var pineXforms = new List<Transform3D>[RegCount];
        var pineColors = new List<Color>[RegCount];
        var oakXforms = new List<Transform3D>[RegCount];
        var oakColors = new List<Color>[RegCount];
        for (int i = 0; i < RegCount; i++)
        {
            pineXforms[i] = new List<Transform3D>(2048);
            pineColors[i] = new List<Color>(2048);
            oakXforms[i] = new List<Transform3D>(2048);
            oakColors[i] = new List<Color>(2048);
        }

        int tw = terrImg.GetWidth(), th = terrImg.GetHeight();
        int cw = coastImg.GetWidth(), ch = coastImg.GetHeight();
        int iw = useSharedIds ? SharedIdW : idsImg!.GetWidth();
        int ih = useSharedIds ? SharedIdH : idsImg!.GetHeight();

        // 1) Dogal orman korulari (tek tek daginik noktalar yerine birbirine sokulmus yesil kumeler)
        var rng = new Random(1792);
        const int GridX = 560, GridZ = 372;
        float stepX = mapSize.X / GridX;
        float stepZ = mapSize.Y / GridZ;

        for (int gz = 4; gz < GridZ - 4; gz++)
        {
            float v = (gz + 0.5f) / GridZ;
            float latNorm = Mathf.Abs(v - 0.52f) * 2.0f;

            for (int gx = 4; gx < GridX - 4; gx++)
            {
                float u = (gx + 0.5f) / GridX;
                Color cPix = coastImg.GetPixel((int)(u * (cw - 1)), (int)(v * (ch - 1)));
                if (cPix.R < 0.60f) continue;

                Color tPix = terrImg.GetPixel((int)(u * (tw - 1)), (int)(v * (th - 1)));
                float forest = tPix.B;
                float elev = tPix.R;
                float arid = tPix.G;
                if (forest < 0.30f || elev > 0.52f || arid > 0.54f || tPix.A > 0.45f) continue;

                // Organik koru maskesi (acikliklar ve yogun korular olusturur)
                float grove = GroveNoise(u * mapSize.X * 0.22f, v * mapSize.Y * 0.22f);
                if (grove + forest * 0.45f < 0.64f) continue;

                int count = forest > 0.62f ? 4 : (forest > 0.44f ? 3 : 2);
                int rx = Mathf.Clamp((int)(u * RegX), 0, RegX - 1);
                int rz = Mathf.Clamp((int)(v * RegZ), 0, RegZ - 1);
                int regIdx = rz * RegX + rx;

                float baseX = (gx + 0.25f + (float)rng.NextDouble() * 0.5f) * stepX;
                float baseZ = (gz + 0.25f + (float)rng.NextDouble() * 0.5f) * stepZ;

                for (int k = 0; k < count; k++)
                {
                    float wx = baseX + ((float)rng.NextDouble() - 0.5f) * stepX * 0.72f;
                    float wz = baseZ + ((float)rng.NextDouble() - 0.5f) * stepZ * 0.72f;
                    float su = Mathf.Clamp(wx / mapSize.X, 0f, 0.9999f);
                    float sv = Mathf.Clamp(wz / mapSize.Y, 0f, 0.9999f);

                    float cRaw = SampleBilinearR(coastImg, su, sv);
                    if (cRaw < 0.58f) continue;
                    float eRaw = SampleBilinearR(terrImg, su, sv);
                    float wy = SampleLandY(cRaw, eRaw, heightScale) - 0.03f;

                    float sc = (0.21f + (float)rng.NextDouble() * 0.16f) * (0.86f + forest * 0.34f);
                    float rotY = (float)(rng.NextDouble() * Math.PI * 2.0);
                    var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f))
                        .Scaled(new Vector3(sc * 1.12f, sc * (0.85f + (float)rng.NextDouble() * 0.25f), sc * 1.12f));
                    var xf = new Transform3D(basis, new Vector3(wx, wy, wz));

                    bool isPine = (v < 0.34f) || (eRaw > 0.24f) || (latNorm > 0.55f) || rng.NextDouble() < 0.35;
                    float hueShift = (float)(rng.NextDouble() - 0.5);
                    if (isPine)
                    {
                        pineXforms[regIdx].Add(xf);
                        pineColors[regIdx].Add(new Color(
                            Mathf.Clamp(0.98f + hueShift * 0.14f, 0.88f, 1.10f),
                            Mathf.Clamp(1.02f + hueShift * 0.12f, 0.92f, 1.12f),
                            Mathf.Clamp(0.96f - hueShift * 0.08f, 0.88f, 1.04f)
                        ));
                    }
                    else
                    {
                        oakXforms[regIdx].Add(xf);
                        oakColors[regIdx].Add(new Color(
                            Mathf.Clamp(1.08f + hueShift * 0.20f, 0.94f, 1.22f),
                            Mathf.Clamp(1.08f + hueShift * 0.14f, 0.96f, 1.18f),
                            Mathf.Clamp(0.92f - hueShift * 0.10f, 0.82f, 1.02f)
                        ));
                    }
                }
            }
        }

        // 2) Seyrek, buyuk ve anlamli 18. yy Sehir Dioramalari (her vilayete dugme basma yok)
        var sumU = new Dictionary<int, double>();
        var sumV = new Dictionary<int, double>();
        var cntP = new Dictionary<int, int>();
        var coastCand = new Dictionary<int, Vector2>();

        const int CityScanX = 360, CityScanZ = 238;
        for (int gz = 3; gz < CityScanZ - 3; gz++)
        {
            float v = (gz + 0.5f) / CityScanZ;
            for (int gx = 3; gx < CityScanX - 3; gx++)
            {
                float u = (gx + 0.5f) / CityScanX;
                int ix = (int)(u * (iw - 1));
                int iy = (int)(v * (ih - 1));
                int pid;
                if (useSharedIds)
                {
                    pid = SharedIdGrid![iy * iw + ix];
                }
                else
                {
                    Color idPix = idsImg!.GetPixel(ix, iy);
                    pid = Mathf.RoundToInt(idPix.R * 255f) + Mathf.RoundToInt(idPix.G * 255f) * 256;
                }
                if (pid < 2) continue;

                float cRaw = coastImg.GetPixel((int)(u * (cw - 1)), (int)(v * (ch - 1))).R;
                if (cRaw > 0.54f)
                {
                    sumU[pid] = sumU.GetValueOrDefault(pid) + u;
                    sumV[pid] = sumV.GetValueOrDefault(pid) + v;
                    cntP[pid] = cntP.GetValueOrDefault(pid) + 1;
                }
                else if (cRaw > 0.22f && cRaw < 0.36f && !coastCand.ContainsKey(pid))
                {
                    coastCand[pid] = new Vector2(u, v);
                }
            }
        }

        // Buyuk vilayetleri onceliklendir + aralarinda en az 7.2 dunya birimi bosluk birak
        var provList = new List<(int Pid, int Count)>(cntP.Count);
        foreach (var kv in cntP)
        {
            if (kv.Value >= 4) provList.Add((kv.Key, kv.Value));
        }
        provList.Sort((a, b) => b.Count.CompareTo(a.Count));

        var capXforms = new List<Transform3D>(32);
        var capColors = new List<Color>(32);
        var placedCapitals = new List<Vector2>(32);
        var majorCaps = new (string Name, float Wx, float Wy, float ScaleMult)[]
        {
            ("İstanbul",       4643.8f, 1748.0f, 1.48f),
            ("Londra",         3997.3f, 1345.1f, 1.42f),
            ("Paris",          4052.2f, 1451.2f, 1.44f),
            ("Viyana",         4363.8f, 1476.7f, 1.38f),
            ("Madrid",         3917.8f, 1769.8f, 1.28f),
            ("Lizbon",         3806.4f, 1827.8f, 1.22f),
            ("Amsterdam",      4108.9f, 1309.9f, 1.24f),
            ("Berlin",         4297.8f, 1303.3f, 1.28f),
            ("Varşova",        4466.9f, 1315.2f, 1.24f),
            ("Stockholm",      4363.0f,  988.7f, 1.20f),
            ("St. Petersburg", 4674.0f,  982.2f, 1.36f),
            ("Kopenhag",       4260.6f, 1179.7f, 1.18f),
            ("Kahire",         4694.0f, 2130.4f, 1.32f),
            ("Bağdat",         4985.8f, 2019.7f, 1.24f),
            ("Tahran",         5142.0f, 1937.8f, 1.22f),
            ("Pekin",          6586.7f, 1788.2f, 1.40f),
        };
        const float WorldScale = 0.1f;
        const float WorldTop = 280.0f;
        for (int i = 0; i < majorCaps.Length; i++)
        {
            var (_, wxM, wyM, scMult) = majorCaps[i];
            float wx = wxM * WorldScale;
            float wz = (wyM + WorldTop) * WorldScale;
            float u = Mathf.Clamp(wx / mapSize.X, 0f, 0.9999f);
            float v = Mathf.Clamp(wz / mapSize.Y, 0f, 0.9999f);
            float cRaw = SampleBilinearR(coastImg, u, v);
            float eRaw = SampleBilinearR(terrImg, u, v);
            float wy = SampleLandY(Mathf.Max(cRaw, 0.50f), eRaw, heightScale) - 0.01f;
            float sc = 0.30f * scMult;
            float rotY = (i * 1.17f) % (Mathf.Pi * 2f);
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(sc, sc, sc));
            capXforms.Add(new Transform3D(basis, new Vector3(wx, wy, wz)));
            capColors.Add(new Color(1.0f, 0.98f, 0.94f));
            placedCapitals.Add(new Vector2(wx, wz));
        }

        var cityXforms = new List<Transform3D>(256);
        var cityColors = new List<Color>(256);
        var placedCities = new List<Vector2>(256);
        const float MinCitySpacingSq = 7.2f * 7.2f;
        const float MinCapClearSq = 10.5f * 10.5f;

        foreach (var (pid, count) in provList)
        {
            float u = (float)(sumU[pid] / count);
            float v = (float)(sumV[pid] / count);

            float cRaw = SampleBilinearR(coastImg, u, v);
            if (cRaw < 0.52f) continue;

            Vector2 pos2 = new(u * mapSize.X, v * mapSize.Y);
            bool tooClose = false;
            for (int i = 0; i < placedCapitals.Count; i++)
            {
                if (placedCapitals[i].DistanceSquaredTo(pos2) < MinCapClearSq)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;
            for (int i = 0; i < placedCities.Count; i++)
            {
                if (placedCities[i].DistanceSquaredTo(pos2) < MinCitySpacingSq)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;
            placedCities.Add(pos2);

            float eRaw = SampleBilinearR(terrImg, u, v);
            float wy = SampleLandY(cRaw, eRaw, heightScale) - 0.01f;

            float importance = Mathf.Clamp(Mathf.Sqrt(count) / 14.0f, 0.78f, 1.25f);
            float sc = 0.26f * importance;
            float rotY = (pid * 1.61803f) % (Mathf.Pi * 2f);
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(sc, sc, sc));
            cityXforms.Add(new Transform3D(basis, new Vector3(pos2.X, wy, pos2.Y)));

            float tint = 0.92f + ((pid * 37) % 100) / 600.0f;
            cityColors.Add(new Color(tint, tint * 0.98f, tint * 0.95f));
        }

        // 3) Seyrek ve zarif acik deniz yelkenlileri (kiyida beyaz benek spam'i yok)
        var shipXforms = new List<Transform3D>(64);
        var shipColors = new List<Color>(64);
        var placedShips = new List<Vector2>(64);
        const float MinShipSpacingSq = 24.0f * 24.0f;

        // 1792 acik deniz gemi rotalari (0px kiyi tasmasi nedeniyle coastCand bos kaldiginda garantili yelkenli yerlesimi)
        var openSeaShips = new (float Wx, float Wy)[]
        {
            (4720f, 1685f), (4810f, 1700f), // Karadeniz
            (4552f, 1825f),                 // Ege
            (4510f, 1985f), (4310f, 1965f), (4110f, 1915f), // Akdeniz
            (3890f, 1380f), (4090f, 1185f), (4390f, 1105f), // Mans, Kuzey, Baltik
            (3660f, 1795f), (3360f, 1885f), (2690f, 2320f), // Atlantik & Karayipler
            (2040f, 2265f), (2550f, 1765f),                 // Meksika Korfezi & ABD dogusu
            (4850f, 2375f), (5145f, 2235f),                 // Kizildeniz & Basra
            (5410f, 2555f), (5735f, 2835f), (5950f, 2545f), // Hint Okyanusu
            (6225f, 2905f), (6560f, 2450f), (7150f, 1960f), // Malakka, Guney Cin, Japonya
        };
        for (int s = 0; s < openSeaShips.Length; s++)
        {
            float sx = openSeaShips[s].Wx * WorldScale;
            float sz = (openSeaShips[s].Wy + WorldTop) * WorldScale;
            float su = Mathf.Clamp(sx / mapSize.X, 0.01f, 0.99f);
            float sv = Mathf.Clamp(sz / mapSize.Y, 0.01f, 0.99f);
            if (SampleBilinearR(coastImg, su, sv) > 0.24f) continue;
            var pos2 = new Vector2(sx, sz);
            placedShips.Add(pos2);
            float rotY = (s * 2.13f) % (Mathf.Pi * 2f);
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(0.32f, 0.32f, 0.32f));
            shipXforms.Add(new Transform3D(basis, new Vector3(sx, 0.14f, sz)));
            shipColors.Add(new Color(0.95f, 0.93f, 0.88f));
        }

        foreach (var kv in coastCand)
        {
            Vector2 uv = kv.Value;
            Vector2 bestUv = uv;
            float bestC = 1.0f;
            for (int a = 0; a < 8; a++)
            {
                float ang = a * Mathf.Pi * 0.25f;
                float tu = Mathf.Clamp(uv.X + Mathf.Cos(ang) * 0.009f, 0.01f, 0.99f);
                float tv = Mathf.Clamp(uv.Y + Mathf.Sin(ang) * 0.013f, 0.01f, 0.99f);
                float tc = SampleBilinearR(coastImg, tu, tv);
                if (tc < bestC) { bestC = tc; bestUv = new Vector2(tu, tv); }
            }
            if (bestC > 0.16f) continue;

            Vector2 pos2 = new(bestUv.X * mapSize.X, bestUv.Y * mapSize.Y);
            bool tooClose = false;
            for (int i = 0; i < placedShips.Count; i++)
            {
                if (placedShips[i].DistanceSquaredTo(pos2) < MinShipSpacingSq)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;
            placedShips.Add(pos2);

            float sc = 0.24f;
            float rotY = (kv.Key * 2.39996f) % (Mathf.Pi * 2f);
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(sc, sc, sc));
            shipXforms.Add(new Transform3D(basis, new Vector3(pos2.X, -0.02f, pos2.Y)));
            shipColors.Add(new Color(0.95f, 0.92f, 0.86f));
        }

        int totalTrees = 0;
        float regW = mapSize.X / RegX;
        float regH = mapSize.Y / RegZ;
        for (int rz = 0; rz < RegZ; rz++)
        {
            for (int rx = 0; rx < RegX; rx++)
            {
                int idx = rz * RegX + rx;
                var regAabb = new Aabb(new Vector3(rx * regW - 2f, -2f, rz * regH - 2f), new Vector3(regW + 4f, heightScale + 10f, regH + 4f));
                totalTrees += pineXforms[idx].Count + oakXforms[idx].Count;
                // Kucuk agaclarin sert siyah golge benekleri uretmemesi icin castShadow: false
                SpawnMultiMesh($"Pines_{rx}_{rz}", pineMesh, _treeMat, pineXforms[idx], pineColors[idx], regAabb, castShadow: false);
                SpawnMultiMesh($"Oaks_{rx}_{rz}", oakMesh, _treeMat, oakXforms[idx], oakColors[idx], regAabb, castShadow: false);
            }
        }

        // Sehir ve gemileri de agaclar gibi RegX x RegZ bolgelerine bol (gercek frustum culling)
        var cityRegXforms = new List<Transform3D>[RegX * RegZ];
        var cityRegColors = new List<Color>[RegX * RegZ];
        var shipRegXforms = new List<Transform3D>[RegX * RegZ];
        var shipRegColors = new List<Color>[RegX * RegZ];
        for (int i = 0; i < RegX * RegZ; i++)
        {
            cityRegXforms[i] = new List<Transform3D>();
            cityRegColors[i] = new List<Color>();
            shipRegXforms[i] = new List<Transform3D>();
            shipRegColors[i] = new List<Color>();
        }
        for (int i = 0; i < cityXforms.Count; i++)
        {
            int rx = Mathf.Clamp((int)(cityXforms[i].Origin.X / regW), 0, RegX - 1);
            int rz = Mathf.Clamp((int)(cityXforms[i].Origin.Z / regH), 0, RegZ - 1);
            int idx = rz * RegX + rx;
            cityRegXforms[idx].Add(cityXforms[i]);
            cityRegColors[idx].Add(cityColors[i]);
        }
        for (int i = 0; i < shipXforms.Count; i++)
        {
            int rx = Mathf.Clamp((int)(shipXforms[i].Origin.X / regW), 0, RegX - 1);
            int rz = Mathf.Clamp((int)(shipXforms[i].Origin.Z / regH), 0, RegZ - 1);
            int idx = rz * RegX + rx;
            shipRegXforms[idx].Add(shipXforms[i]);
            shipRegColors[idx].Add(shipColors[i]);
        }
        var capRegXforms = new List<Transform3D>[RegX * RegZ];
        var capRegColors = new List<Color>[RegX * RegZ];
        for (int i = 0; i < RegX * RegZ; i++)
        {
            capRegXforms[i] = new List<Transform3D>();
            capRegColors[i] = new List<Color>();
        }
        for (int i = 0; i < capXforms.Count; i++)
        {
            int rx = Mathf.Clamp((int)(capXforms[i].Origin.X / regW), 0, RegX - 1);
            int rz = Mathf.Clamp((int)(capXforms[i].Origin.Z / regH), 0, RegZ - 1);
            int idx = rz * RegX + rx;
            capRegXforms[idx].Add(capXforms[i]);
            capRegColors[idx].Add(capColors[i]);
        }

        for (int rz = 0; rz < RegZ; rz++)
        {
            for (int rx = 0; rx < RegX; rx++)
            {
                int idx = rz * RegX + rx;
                var regAabb = new Aabb(new Vector3(rx * regW - 2f, -2f, rz * regH - 2f), new Vector3(regW + 4f, heightScale + 12f, regH + 4f));
                if (capRegXforms[idx].Count > 0)
                    SpawnMultiMesh($"Capitals_{rx}_{rz}", capitalMesh, _cityMat, capRegXforms[idx], capRegColors[idx], regAabb, castShadow: true);
                if (cityRegXforms[idx].Count > 0)
                    SpawnMultiMesh($"Cities_{rx}_{rz}", cityMesh, _cityMat, cityRegXforms[idx], cityRegColors[idx], regAabb, castShadow: true);
                if (shipRegXforms[idx].Count > 0)
                    SpawnMultiMesh($"Ships_{rx}_{rz}", shipMesh, _shipMat, shipRegXforms[idx], shipRegColors[idx], regAabb, castShadow: true);
            }
        }

        // 4) Faz 3: Tarihi kiyi liman kumeleri (iskele + depo + dalgakiran, deniz egimine gore yonlu)
        var portXforms = new List<Transform3D>(24);
        var portColors = new List<Color>(24);
        var majorPorts = new (string Name, float Wx, float Wy)[]
        {
            ("İstanbul",       4643.8f, 1748.0f),
            ("İzmir",          4602.0f, 1848.0f),
            ("İskenderiye",    4666.0f, 2096.0f),
            ("Venedik",        4276.0f, 1570.0f),
            ("Napoli",         4318.0f, 1762.0f),
            ("Ceneviz",        4198.0f, 1612.0f),
            ("Marsilya",       4118.0f, 1648.0f),
            ("Cádiz",          3862.0f, 1862.0f),
            ("Lizbon",         3806.4f, 1827.8f),
            ("Bordeaux",       3988.0f, 1574.0f),
            ("Londra",         3997.3f, 1345.1f),
            ("Amsterdam",      4108.9f, 1309.9f),
            ("Kopenhag",       4260.6f, 1179.7f),
            ("Stockholm",      4363.0f,  988.7f),
            ("St. Petersburg", 4674.0f,  982.2f),
            ("Kalküta",        5965.0f, 2328.0f),
        };
        for (int i = 0; i < majorPorts.Length; i++)
        {
            float px = majorPorts[i].Wx * WorldScale;
            float pz = (majorPorts[i].Wy + WorldTop) * WorldScale;

            // En yakin su kenarini ve denize bakan yonu (gradient) bul
            float bestSeaC = 1.0f;
            Vector2 bestSeaPos = new(px, pz);
            Vector2 seaDir = Vector2.Right;
            const float SearchR = 2.6f;
            for (int a = 0; a < 16; a++)
            {
                float ang = a * Mathf.Tau / 16f;
                var dir2 = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                for (float d = 0.6f; d <= SearchR; d += 0.65f)
                {
                    float tu = Mathf.Clamp((px + dir2.X * d) / mapSize.X, 0.005f, 0.995f);
                    float tv = Mathf.Clamp((pz + dir2.Y * d) / mapSize.Y, 0.005f, 0.995f);
                    float tc = SampleBilinearR(coastImg, tu, tv);
                    if (tc < 0.36f && tc < bestSeaC)
                    {
                        bestSeaC = tc;
                        bestSeaPos = new Vector2(px + dir2.X * Mathf.Max(d - 0.35f, 0.3f), pz + dir2.Y * Mathf.Max(d - 0.35f, 0.3f));
                        seaDir = dir2;
                        break;
                    }
                }
            }
            if (bestSeaC > 0.36f) continue;

            float rotY = Mathf.Atan2(seaDir.X, seaDir.Y);
            float sc = 0.30f;
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(sc, sc, sc));
            portXforms.Add(new Transform3D(basis, new Vector3(bestSeaPos.X, 0.11f, bestSeaPos.Y)));
            portColors.Add(new Color(0.96f, 0.93f, 0.87f));
        }
        if (portXforms.Count > 0)
        {
            var worldAabb = new Aabb(new Vector3(0f, -2f, 0f), new Vector3(mapSize.X, heightScale + 12f, mapSize.Y));
            SpawnMultiMesh("Ports_Global", portMesh, _portMat, portXforms, portColors, worldAabb, castShadow: true);
        }

        // 5) Faz 3: rivers_1792.json -> tek batch 3D nehir serit mesh'i
        int riverCount = BuildRivers3DMesh(coastImg, terrImg, mapSize, heightScale);

        // 6) Faz 4: Deniz ticaret rotalari + rota uzerinde hareket eden 3D tuccar gemileri
        int routeCount = BuildTradeRoutesAndShips(mapSize, heightScale, shipMesh);

        GD.Print($"[VictoriaMapProps] Olusturuldu: {totalTrees} 3D agac, {capXforms.Count} baskent, {cityXforms.Count} 3D sehir, {portXforms.Count} liman, {riverCount} 3D nehir, {routeCount} rota, {shipXforms.Count + _routeShips.Count} 3D gemi.");
        if (ownsTerr) terrImg.Dispose();
        if (ownsCoast) coastImg.Dispose();
        idsImg?.Dispose();
    }

    private static float GroveNoise(float x, float z)
    {
        float v1 = Mathf.Sin(x * 0.73f + Mathf.Cos(z * 0.61f) * 1.4f) * 0.5f + 0.5f;
        float v2 = Mathf.Cos(z * 0.89f - Mathf.Sin(x * 0.53f) * 1.3f) * 0.5f + 0.5f;
        return v1 * 0.55f + v2 * 0.45f;
    }

    private static float SampleLandY(float coastRaw, float elevRaw, float heightScale)
    {
        float landT = Mathf.SmoothStep(0.366f, 0.58f, coastRaw);
        return Mathf.Lerp(0.0f, Mathf.Pow(Mathf.Clamp(elevRaw, 0f, 1f), 1.08f) * heightScale + 0.16f, landT);
    }

    private static float SampleBilinearR(Image img, float u, float v)
    {
        int w = img.GetWidth();
        int h = img.GetHeight();
        float fx = Mathf.Clamp(u, 0f, 1f) * (w - 1);
        float fy = Mathf.Clamp(v, 0f, 1f) * (h - 1);
        int x0 = Mathf.Clamp((int)Mathf.Floor(fx), 0, w - 1);
        int y0 = Mathf.Clamp((int)Mathf.Floor(fy), 0, h - 1);
        int x1 = Mathf.Min(x0 + 1, w - 1);
        int y1 = Mathf.Min(y0 + 1, h - 1);
        float tx = fx - x0;
        float ty = fy - y0;

        float r00 = img.GetPixel(x0, y0).R;
        float r10 = img.GetPixel(x1, y0).R;
        float r01 = img.GetPixel(x0, y1).R;
        float r11 = img.GetPixel(x1, y1).R;

        return Mathf.Lerp(Mathf.Lerp(r00, r10, tx), Mathf.Lerp(r01, r11, tx), ty);
    }

    private void SpawnMultiMesh(
        string nodeName,
        Mesh mesh,
        ShaderMaterial? mat,
        List<Transform3D> transforms,
        List<Color> colors,
        Aabb aabb,
        bool castShadow)
    {
        if (transforms.Count == 0) return;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = transforms.Count
        };
        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
            mm.SetInstanceColor(i, colors[i]);
        }

        var mmi = new MultiMeshInstance3D
        {
            Name = nodeName,
            Multimesh = mm,
            MaterialOverride = mat,
            CustomAabb = aabb,
            CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(mmi);
        if (castShadow)
            _shadowCasters.Add(mmi);
    }

    private static ShaderMaterial CreatePropShader(float swayAmp, float bobAmp, float roughness, bool warmGlow, bool softFoliage)
    {
        var sh = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_back;

uniform float prop_scale = 1.0;
uniform float atlas_blend = 0.0;
uniform float cam_dist = 100.0;
varying float v_local_y;
uniform float sway_amp = 0.0;
uniform float bob_amp = 0.0;
uniform float surf_roughness = 0.85;
uniform float warm_glow = 0.0;
uniform float soft_foliage = 0.0;

void vertex() {
    v_local_y = VERTEX.y;
    vec3 origin = MODEL_MATRIX[3].xyz;
    VERTEX *= prop_scale;
    // Atlas gecisinde arazi duzlesirken objelerin havada asili kalmasini onler
    float sy = max(length(MODEL_MATRIX[1].xyz), 0.0001);
    float flat_y = min(origin.y, 0.10);
    VERTEX.y += ((flat_y - origin.y) * atlas_blend) / sy;
    float motion_damp = smoothstep(0.05, 0.35, prop_scale);
    if (soft_foliage > 0.5) {
        NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.62));
    }
    if (sway_amp > 0.0001 && motion_damp > 0.001) {
        float h = max(VERTEX.y - 0.12 * prop_scale, 0.0);
        VERTEX.x += sin(TIME * 1.45 + origin.x * 0.45 + origin.z * 0.25) * sway_amp * h * motion_damp;
        VERTEX.z += cos(TIME * 1.15 + origin.z * 0.45) * sway_amp * 0.8 * h * motion_damp;
    }
    if (bob_amp > 0.0001 && motion_damp > 0.001) {
        VERTEX.y += sin(TIME * 1.85 + origin.x * 0.7 + origin.z * 0.5) * bob_amp * prop_scale * motion_damp;
    }
}

void fragment() {
    // Renk sabitleri sRGB secildi; ALBEDO lineer bekler.
    // max: MSAA kenar pikselinde COLOR eksiye tasabilir, pow(eksi) NaN verir (siyah benek)
    vec3 col = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2));
    if (soft_foliage > 0.5) {
        // Yakin zoom'da (cam_dist < 75) yumusak taban-tac AO kontrast dengesi (ek golge maliyeti yok)
        float close_ao = 1.0 - smoothstep(42.0, 80.0, cam_dist);
        float ao = mix(0.78, 1.05, smoothstep(-0.08, 0.88, v_local_y));
        col *= mix(1.0, ao, close_ao);
    }
    ALBEDO = col;
    ROUGHNESS = surf_roughness;
    SPECULAR = soft_foliage > 0.5 ? 0.05 : 0.12;
    if (warm_glow > 0.5 && COLOR.r > 0.92 && COLOR.g > 0.72 && COLOR.b < 0.48) {
        EMISSION = vec3(1.0, 0.74, 0.34) * 1.05;
    }
}
"
        };
        var mat = new ShaderMaterial { Shader = sh };
        mat.SetShaderParameter("prop_scale", 1.0f);
        mat.SetShaderParameter("atlas_blend", 0.0f);
        mat.SetShaderParameter("sway_amp", swayAmp);
        mat.SetShaderParameter("bob_amp", bobAmp);
        mat.SetShaderParameter("surf_roughness", roughness);
        mat.SetShaderParameter("warm_glow", warmGlow ? 1.0f : 0.0f);
        mat.SetShaderParameter("soft_foliage", softFoliage ? 1.0f : 0.0f);
        return mat;
    }

    private static ArrayMesh BuildPineMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddPrism(st, new Vector3(0, -0.14f, 0), 0.11f, 0.07f, 0.48f, 6, new Color(0.28f, 0.20f, 0.13f), new Color(0.24f, 0.17f, 0.11f));
        AddCone(st, new Vector3(0, 0.24f, 0), 0.56f, 0.78f, 7, new Color(0.16f, 0.31f, 0.15f), new Color(0.25f, 0.43f, 0.20f));
        AddCone(st, new Vector3(0, 0.66f, 0), 0.42f, 0.72f, 7, new Color(0.19f, 0.36f, 0.17f), new Color(0.30f, 0.49f, 0.23f));
        AddCone(st, new Vector3(0, 1.04f, 0), 0.27f, 0.58f, 6, new Color(0.23f, 0.41f, 0.19f), new Color(0.35f, 0.55f, 0.26f));
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildBroadleafMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddPrism(st, new Vector3(0, -0.14f, 0), 0.12f, 0.08f, 0.66f, 6, new Color(0.30f, 0.22f, 0.14f), new Color(0.26f, 0.19f, 0.12f));
        AddOctaCluster(st, new Vector3(0.00f, 0.86f, 0.00f), 0.58f, 0.44f, new Color(0.21f, 0.38f, 0.15f), new Color(0.36f, 0.55f, 0.22f));
        AddOctaCluster(st, new Vector3(0.28f, 0.74f, 0.18f), 0.40f, 0.32f, new Color(0.19f, 0.36f, 0.14f), new Color(0.34f, 0.52f, 0.20f));
        AddOctaCluster(st, new Vector3(-0.25f, 0.76f, -0.19f), 0.42f, 0.32f, new Color(0.18f, 0.35f, 0.15f), new Color(0.32f, 0.50f, 0.21f));
        AddOctaCluster(st, new Vector3(-0.10f, 0.72f, 0.26f), 0.34f, 0.26f, new Color(0.20f, 0.37f, 0.15f), new Color(0.35f, 0.53f, 0.21f));
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildCityClusterMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Dev gri sekizgen taban kaldirildi — binalar derin temellerle dogrudan araziye oturur
        var wallCol = new Color(0.90f, 0.85f, 0.75f);
        var roofCol = new Color(0.66f, 0.30f, 0.20f);
        var slateCol = new Color(0.36f, 0.41f, 0.47f);
        var goldDome = new Color(0.86f, 0.74f, 0.44f);
        var lantern = new Color(0.98f, 0.78f, 0.35f);

        // Merkez 18. yy katedral/saray + kule (temeli y = -0.35'ten baslar)
        AddBox(st, new Vector3(0, -0.35f, 0), new Vector3(0.58f, 0.94f, 0.58f), wallCol);
        AddCone(st, new Vector3(0, 0.59f, 0), 0.42f, 0.50f, 8, slateCol, goldDome);
        AddBox(st, new Vector3(0.44f, -0.35f, -0.12f), new Vector3(0.24f, 1.18f, 0.24f), wallCol * 0.96f);
        AddCone(st, new Vector3(0.44f, 0.83f, -0.12f), 0.18f, 0.38f, 6, slateCol, goldDome);
        AddBox(st, new Vector3(0.0f, 0.42f, 0.30f), new Vector3(0.14f, 0.14f, 0.04f), lantern);

        // Cevredeki 7 dogal yerlesimli kiremit catili kasaba evi
        Vector3[] offsets =
        {
            new(-0.76f, -0.35f, -0.32f),
            new(-0.54f, -0.35f,  0.56f),
            new( 0.70f, -0.35f,  0.46f),
            new( 0.80f, -0.35f, -0.52f),
            new( 0.06f, -0.35f, -0.82f),
            new(-0.14f, -0.35f,  0.84f),
            new( 1.05f, -0.35f, -0.02f),
        };
        for (int i = 0; i < offsets.Length; i++)
        {
            float w = (i % 2 == 0) ? 0.40f : 0.32f;
            float h = (i % 3 == 0) ? 0.70f : 0.62f;
            float d = (i % 2 == 0) ? 0.32f : 0.38f;
            AddBox(st, offsets[i], new Vector3(w, h, d), wallCol * (0.91f + (i % 3) * 0.04f));
            AddCone(st, offsets[i] + new Vector3(0, h, 0), Mathf.Max(w, d) * 0.78f, 0.25f, 4, roofCol * (0.90f + (i % 2) * 0.12f), roofCol);
            if (i % 2 == 0)
                AddBox(st, offsets[i] + new Vector3(0, h * 0.78f, d * 0.52f), new Vector3(0.10f, 0.10f, 0.03f), lantern);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildCapitalClusterMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var wallCol = new Color(0.92f, 0.87f, 0.77f);
        var roofCol = new Color(0.68f, 0.30f, 0.19f);
        var slateCol = new Color(0.34f, 0.40f, 0.48f);
        var goldDome = new Color(0.90f, 0.76f, 0.42f);
        var lantern = new Color(0.98f, 0.78f, 0.35f);

        // Zemine tam oturan tas meydan/kaide (egimli tepelerde havada kalmayi onler)
        AddPrism(st, new Vector3(0, -0.45f, 0), 1.72f, 1.56f, 0.50f, 10, new Color(0.56f, 0.52f, 0.45f), new Color(0.76f, 0.71f, 0.61f));

        // Anitsal merkez saray/katedral + altin kubbe + ikiz kule/minare
        AddBox(st, new Vector3(0, -0.35f, 0), new Vector3(0.82f, 1.18f, 0.82f), wallCol);
        AddCone(st, new Vector3(0, 0.83f, 0), 0.56f, 0.62f, 8, slateCol, goldDome);
        AddBox(st, new Vector3(0.58f, -0.35f, -0.18f), new Vector3(0.24f, 1.48f, 0.24f), wallCol * 0.96f);
        AddCone(st, new Vector3(0.58f, 1.13f, -0.18f), 0.18f, 0.46f, 6, slateCol, goldDome);
        AddBox(st, new Vector3(-0.56f, -0.35f, 0.16f), new Vector3(0.22f, 1.38f, 0.22f), wallCol * 0.94f);
        AddCone(st, new Vector3(-0.56f, 1.03f, 0.16f), 0.16f, 0.42f, 6, slateCol, goldDome);
        AddBox(st, new Vector3(0.0f, 0.54f, 0.42f), new Vector3(0.16f, 0.16f, 0.04f), lantern);

        // Iki organik halkada 12 cevre yapisi (genis baskent silueti)
        Vector3[] offsets =
        {
            new(-0.98f, -0.35f, -0.44f),
            new(-0.74f, -0.35f,  0.74f),
            new( 0.92f, -0.35f,  0.60f),
            new( 1.02f, -0.35f, -0.68f),
            new( 0.08f, -0.35f, -1.06f),
            new(-0.18f, -0.35f,  1.08f),
            new( 1.36f, -0.35f, -0.02f),
            new(-1.38f, -0.35f,  0.14f),
            new( 0.62f, -0.35f,  1.18f),
            new(-0.68f, -0.35f, -1.12f),
            new( 1.24f, -0.35f,  0.78f),
            new(-1.26f, -0.35f, -0.78f),
        };
        for (int i = 0; i < offsets.Length; i++)
        {
            float w = (i % 2 == 0) ? 0.44f : 0.36f;
            float h = (i % 3 == 0) ? 0.80f : 0.66f;
            float d = (i % 2 == 0) ? 0.36f : 0.42f;
            AddBox(st, offsets[i], new Vector3(w, h, d), wallCol * (0.90f + (i % 3) * 0.04f));
            AddCone(st, offsets[i] + new Vector3(0, h, 0), Mathf.Max(w, d) * 0.78f, 0.28f, 4, roofCol * (0.90f + (i % 2) * 0.12f), roofCol);
            if (i % 2 == 0)
                AddBox(st, offsets[i] + new Vector3(0, h * 0.78f, d * 0.52f), new Vector3(0.11f, 0.11f, 0.03f), lantern);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildSailboatMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var hullDark = new Color(0.28f, 0.17f, 0.10f);
        var hullDeck = new Color(0.46f, 0.33f, 0.20f);
        var mast = new Color(0.42f, 0.29f, 0.17f);
        var sail = new Color(0.92f, 0.88f, 0.79f);
        var sailShade = new Color(0.84f, 0.79f, 0.70f);

        AddBox(st, new Vector3(0, 0.0f, -0.04f), new Vector3(0.32f, 0.18f, 0.68f), hullDark);
        AddBox(st, new Vector3(0, 0.18f, -0.24f), new Vector3(0.28f, 0.12f, 0.26f), hullDeck);

        Vector3 bFL = new(-0.16f, 0.00f, 0.30f), bFR = new(0.16f, 0.00f, 0.30f);
        Vector3 tFL = new(-0.16f, 0.18f, 0.30f), tFR = new(0.16f, 0.18f, 0.30f);
        Vector3 tipB = new(0.00f, 0.04f, 0.62f), tipT = new(0.00f, 0.22f, 0.66f);
        AddQuad(st, bFR, tipB, tipT, tFR, hullDark * 0.95f);
        AddQuad(st, tipB, bFL, tFL, tipT, hullDark * 0.90f);
        AddTri(st, tFL, tipT, tFR, hullDeck);
        AddBox(st, new Vector3(0, 0.20f, 0.66f), new Vector3(0.04f, 0.04f, 0.28f), mast);

        AddBox(st, new Vector3(0, 0.18f, -0.02f), new Vector3(0.045f, 0.96f, 0.045f), mast);
        AddBox(st, new Vector3(0, 0.18f, 0.24f), new Vector3(0.038f, 0.72f, 0.038f), mast);

        AddBox(st, new Vector3(0, 0.34f, 0.04f), new Vector3(0.58f, 0.42f, 0.04f), sail);
        AddBox(st, new Vector3(0, 0.78f, 0.02f), new Vector3(0.40f, 0.28f, 0.035f), sailShade);
        AddBox(st, new Vector3(0, 0.36f, 0.29f), new Vector3(0.42f, 0.34f, 0.035f), sail * 0.98f);

        Vector3 jTop = new(0.00f, 0.84f, 0.26f);
        Vector3 jBow = new(0.00f, 0.24f, 0.78f);
        Vector3 jMid = new(0.00f, 0.28f, 0.28f);
        AddTri(st, jTop, jBow, jMid, sail);
        AddTri(st, jTop, jMid, jBow, sailShade);

        st.GenerateNormals();
        return st.Commit();
    }

    private int BuildRivers3DMesh(Image coastImg, Image terrImg, Vector2 mapSize, float heightScale)
    {
        const string riverPath = "res://assets/map/rivers_1792.json";
        if (!Godot.FileAccess.FileExists(riverPath) || _riverMat == null) return 0;

        string jsonText = Godot.FileAccess.GetFileAsString(riverPath);
        if (string.IsNullOrEmpty(jsonText)) return 0;

        using var doc = JsonDocument.Parse(jsonText);
        if (!doc.RootElement.TryGetProperty("rivers", out var riversArr)) return 0;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const float WorldScale = 0.1f;
        const float WorldTop = 280.0f;
        int built = 0;

        foreach (var rEl in riversArr.EnumerateArray())
        {
            if (!rEl.TryGetProperty("pts", out var ptsArr)) continue;
            int tier = rEl.TryGetProperty("tier", out var tEl) ? tEl.GetInt32() : 2;
            var pts = new List<Vector2>(ptsArr.GetArrayLength());
            foreach (var pEl in ptsArr.EnumerateArray())
            {
                if (pEl.GetArrayLength() < 2) continue;
                float wx = pEl[0].GetSingle() * WorldScale;
                float wz = (pEl[1].GetSingle() + WorldTop) * WorldScale;
                pts.Add(new Vector2(wx, wz));
            }
            if (pts.Count < 2) continue;

            float baseHalfW = tier == 1 ? 0.34f : 0.21f;
            float distAcc = 0f;
            var leftPts = new Vector3[pts.Count];
            var rightPts = new Vector3[pts.Count];
            var vCoord = new float[pts.Count];

            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i];
                if (i > 0) distAcc += pts[i - 1].DistanceTo(p);
                vCoord[i] = distAcc * 0.28f;

                Vector2 tan;
                if (i == 0) tan = (pts[1] - p).Normalized();
                else if (i == pts.Count - 1) tan = (p - pts[i - 1]).Normalized();
                else tan = (pts[i + 1] - pts[i - 1]).Normalized();
                if (tan.LengthSquared() < 0.0001f) tan = Vector2.Right;
                Vector2 nrm = new(-tan.Y, tan.X);

                float tProg = i / (float)(pts.Count - 1);
                float hw = baseHalfW * Mathf.Lerp(0.55f, 1.25f, tProg);

                float u = Mathf.Clamp(p.X / mapSize.X, 0f, 0.9999f);
                float v = Mathf.Clamp(p.Y / mapSize.Y, 0f, 0.9999f);
                float cRaw = SampleBilinearR(coastImg, u, v);
                float eRaw = SampleBilinearR(terrImg, u, v);
                float y = SampleLandY(Mathf.Max(cRaw, 0.38f), eRaw, heightScale) + 0.055f;

                leftPts[i] = new Vector3(p.X - nrm.X * hw, y, p.Y - nrm.Y * hw);
                rightPts[i] = new Vector3(p.X + nrm.X * hw, y, p.Y + nrm.Y * hw);
            }

            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 l0 = leftPts[i], r0 = rightPts[i];
                Vector3 l1 = leftPts[i + 1], r1 = rightPts[i + 1];
                float v0 = vCoord[i], v1 = vCoord[i + 1];

                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, v0)); st.AddVertex(l0);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, v0)); st.AddVertex(r0);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, v1)); st.AddVertex(r1);

                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, v0)); st.AddVertex(l0);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, v1)); st.AddVertex(r1);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, v1)); st.AddVertex(l1);
            }
            built++;
        }

        if (built == 0) return 0;
        ArrayMesh mesh = st.Commit();
        var mi = new MeshInstance3D
        {
            Name = "Rivers3D",
            Mesh = mesh,
            MaterialOverride = _riverMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(0f, -1f, 0f), new Vector3(mapSize.X, heightScale + 6f, mapSize.Y))
        };
        AddChild(mi);
        return built;
    }

    private static ShaderMaterial CreateRiverShader()
    {
        var sh = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_disabled;

uniform float river_alpha = 1.0;
uniform float atlas_blend = 0.0;

void fragment() {
    float bank = 1.0 - abs(UV.x * 2.0 - 1.0);
    float edge_fade = smoothstep(0.0, 0.32, bank);
    float flow = sin(UV.y * 9.0 - TIME * 2.2) * 0.5 + 0.5;
    float shimmer = pow(flow, 4.0) * 0.16 * bank;

    vec3 deep_riv = pow(vec3(0.11, 0.28, 0.38), vec3(2.2));
    vec3 mid_riv  = pow(vec3(0.18, 0.44, 0.54), vec3(2.2));
    vec3 col = mix(deep_riv, mid_riv, bank * 0.72) + vec3(shimmer * 0.45, shimmer * 0.65, shimmer * 0.75);

    ALBEDO = col;
    ROUGHNESS = 0.22;
    SPECULAR = 0.52;
    ALPHA = edge_fade * river_alpha * 0.90;
}
"
        };
        var mat = new ShaderMaterial { Shader = sh };
        mat.SetShaderParameter("river_alpha", 1.0f);
        mat.SetShaderParameter("atlas_blend", 0.0f);
        return mat;
    }

    private static ArrayMesh BuildPortClusterMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var stoneCol = new Color(0.64f, 0.60f, 0.53f);
        var woodDark = new Color(0.42f, 0.29f, 0.19f);
        var wallCol  = new Color(0.89f, 0.84f, 0.74f);
        var roofCol  = new Color(0.62f, 0.28f, 0.19f);
        var lantern  = new Color(0.98f, 0.78f, 0.35f);

        // Tas rihtim ve dalgakiran (+Z yonu denize bakar)
        AddBox(st, new Vector3(0.0f, -0.35f, -0.25f), new Vector3(1.65f, 0.52f, 0.65f), stoneCol);
        AddBox(st, new Vector3(0.0f, -0.32f,  0.55f), new Vector3(0.32f, 0.46f, 1.15f), woodDark);
        AddBox(st, new Vector3(0.62f, -0.32f, 0.42f), new Vector3(0.24f, 0.46f, 0.86f), woodDark);
        AddBox(st, new Vector3(-0.72f, -0.35f, 0.30f), new Vector3(0.22f, 0.54f, 1.05f), stoneCol * 0.94f);

        // Rihtim depolari ve fener kulesi
        AddBox(st, new Vector3(-0.34f, 0.17f, -0.32f), new Vector3(0.56f, 0.42f, 0.40f), wallCol);
        AddCone(st, new Vector3(-0.34f, 0.59f, -0.32f), 0.44f, 0.22f, 4, roofCol, roofCol * 0.90f);
        AddBox(st, new Vector3(0.38f, 0.17f, -0.28f), new Vector3(0.46f, 0.38f, 0.38f), wallCol * 0.95f);
        AddCone(st, new Vector3(0.38f, 0.55f, -0.28f), 0.36f, 0.20f, 4, roofCol, roofCol * 0.90f);

        // Kucuk deniz feneri
        AddPrism(st, new Vector3(-0.72f, 0.19f, 0.68f), 0.14f, 0.10f, 0.62f, 6, wallCol, wallCol * 0.94f);
        AddBox(st, new Vector3(-0.72f, 0.81f, 0.68f), new Vector3(0.14f, 0.14f, 0.14f), lantern);

        st.GenerateNormals();
        return st.Commit();
    }

    private int BuildTradeRoutesAndShips(Vector2 mapSize, float heightScale, ArrayMesh shipMesh)
    {
        if (_tradeRouteMat == null || _shipMat == null) return 0;

        // 1792 baslica deniz ticaret rotalari (map koordinatlarinda, WorldScale = 0.1f, WorldTop = 280f)
        var routes = new Vector2[][]
        {
            // Istanbul <-> Iskenderiye
            new[] { new Vector2(4638f, 1762f), new Vector2(4565f, 1825f), new Vector2(4548f, 1930f), new Vector2(4610f, 2025f), new Vector2(4666f, 2092f) },
            // Istanbul <-> Karadeniz / Trabzon / Kirim
            new[] { new Vector2(4648f, 1736f), new Vector2(4708f, 1690f), new Vector2(4790f, 1688f), new Vector2(4850f, 1720f) },
            // Istanbul <-> Venedik
            new[] { new Vector2(4632f, 1768f), new Vector2(4552f, 1855f), new Vector2(4455f, 1898f), new Vector2(4368f, 1768f), new Vector2(4295f, 1620f) },
            // Marsilya <-> Iskenderiye
            new[] { new Vector2(4120f, 1664f), new Vector2(4215f, 1785f), new Vector2(4345f, 1915f), new Vector2(4505f, 1985f), new Vector2(4655f, 2088f) },
            // Lizbon <-> Cadiz <-> Marsilya
            new[] { new Vector2(3790f, 1835f), new Vector2(3852f, 1878f), new Vector2(3948f, 1848f), new Vector2(4055f, 1745f), new Vector2(4116f, 1666f) },
            // Londra <-> Amsterdam
            new[] { new Vector2(4018f, 1345f), new Vector2(4062f, 1330f), new Vector2(4100f, 1312f) },
            // Londra <-> Lizbon
            new[] { new Vector2(3965f, 1372f), new Vector2(3865f, 1455f), new Vector2(3765f, 1640f), new Vector2(3788f, 1825f) },
            // Kopenhag <-> Stockholm <-> St. Petersburg
            new[] { new Vector2(4276f, 1170f), new Vector2(4368f, 1118f), new Vector2(4435f, 1020f), new Vector2(4565f, 988f), new Vector2(4662f, 982f) },
            // Kizildeniz <-> Hint Okyanusu
            new[] { new Vector2(4830f, 2320f), new Vector2(4905f, 2465f), new Vector2(5120f, 2535f), new Vector2(5440f, 2545f), new Vector2(5710f, 2505f) },
            // Malakka <-> Guney Cin
            new[] { new Vector2(6160f, 2860f), new Vector2(6320f, 2750f), new Vector2(6480f, 2560f), new Vector2(6620f, 2380f) },
        };

        const float WorldScale = 0.1f;
        const float WorldTop = 280.0f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        _routeShips.Clear();
        var rng = new Random(17924);

        foreach (var raw in routes)
        {
            var pts = new Vector2[raw.Length];
            var cum = new float[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                pts[i] = new Vector2(raw[i].X * WorldScale, (raw[i].Y + WorldTop) * WorldScale);
                if (i > 0) cum[i] = cum[i - 1] + pts[i - 1].DistanceTo(pts[i]);
            }
            float totalLen = cum[^1];
            if (totalLen < 2f) continue;

            // Rotayi duzgun 24 adimda ornekle
            const int Segs = 24;
            const float HalfW = 0.19f;
            var left = new Vector3[Segs + 1];
            var right = new Vector3[Segs + 1];
            var vC = new float[Segs + 1];
            for (int s = 0; s <= Segs; s++)
            {
                float d = totalLen * s / Segs;
                Vector2 pos = SampleRoute(pts, cum, d, out Vector2 tan);
                Vector2 nrm = new(-tan.Y, tan.X);
                left[s] = new Vector3(pos.X - nrm.X * HalfW, 0.11f, pos.Y - nrm.Y * HalfW);
                right[s] = new Vector3(pos.X + nrm.X * HalfW, 0.11f, pos.Y + nrm.Y * HalfW);
                vC[s] = d * 0.55f;
            }
            for (int s = 0; s < Segs; s++)
            {
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, vC[s])); st.AddVertex(left[s]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, vC[s])); st.AddVertex(right[s]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, vC[s + 1])); st.AddVertex(right[s + 1]);

                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, vC[s])); st.AddVertex(left[s]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(1f, vC[s + 1])); st.AddVertex(right[s + 1]);
                st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0f, vC[s + 1])); st.AddVertex(left[s + 1]);
            }

            // Her rotaya 1-2 adet yuzer tuccar gemisi ekle
            int shipPerRoute = totalLen > 45f ? 2 : 1;
            for (int k = 0; k < shipPerRoute; k++)
            {
                float speed = 1.6f + (float)rng.NextDouble() * 0.9f;
                float phase = (k * 0.85f + (float)rng.NextDouble() * 0.6f) % 2f;
                float sc = 0.28f + (float)rng.NextDouble() * 0.08f;
                _routeShips.Add((pts, cum, totalLen, speed, phase, sc));
            }
        }

        var worldAabb = new Aabb(new Vector3(0f, -1f, 0f), new Vector3(mapSize.X, heightScale + 6f, mapSize.Y));
        _tradeRoutesMesh = new MeshInstance3D
        {
            Name = "TradeRoutes3D",
            Mesh = st.Commit(),
            MaterialOverride = _tradeRouteMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = worldAabb,
            Visible = false
        };
        AddChild(_tradeRoutesMesh);

        if (_routeShips.Count > 0)
        {
            _routeShipsMm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = shipMesh,
                InstanceCount = _routeShips.Count
            };
            for (int i = 0; i < _routeShips.Count; i++)
            {
                var rs = _routeShips[i];
                Vector2 p = SampleRoute(rs.Pts, rs.CumLen, 0f, out Vector2 tan);
                var b = Basis.FromEuler(new Vector3(0f, Mathf.Atan2(tan.X, tan.Y), 0f)).Scaled(new Vector3(rs.Scale, rs.Scale, rs.Scale));
                _routeShipsMm.SetInstanceTransform(i, new Transform3D(b, new Vector3(p.X, 0.14f, p.Y)));
                _routeShipsMm.SetInstanceColor(i, new Color(0.98f, 0.94f, 0.86f));
            }
            AddChild(new MultiMeshInstance3D
            {
                Name = "RouteShips3D",
                Multimesh = _routeShipsMm,
                MaterialOverride = _shipMat,
                CustomAabb = worldAabb,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            });
        }
        return routes.Length;
    }

    private static Vector2 SampleRoute(Vector2[] pts, float[] cum, float dist, out Vector2 tangent)
    {
        dist = Mathf.Clamp(dist, 0f, cum[^1]);
        for (int i = 1; i < pts.Length; i++)
        {
            if (dist <= cum[i] || i == pts.Length - 1)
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

    private static ShaderMaterial CreateTradeRouteShader()
    {
        var sh = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_disabled, unshaded;

uniform float route_alpha = 0.0;

void fragment() {
    float center = 1.0 - abs(UV.x * 2.0 - 1.0);
    float line = smoothstep(0.18, 0.62, center);
    float dash = smoothstep(0.32, 0.50, fract(UV.y * 0.55 - TIME * 0.22));
    vec3 gold = pow(vec3(0.94, 0.74, 0.34), vec3(2.2));
    vec3 rim  = pow(vec3(0.45, 0.28, 0.12), vec3(2.2));
    ALBEDO = mix(rim, gold, smoothstep(0.38, 0.85, center));
    ALPHA = line * dash * route_alpha;
}
"
        };
        var mat = new ShaderMaterial { Shader = sh };
        mat.SetShaderParameter("route_alpha", 0.0f);
        return mat;
    }

    private static void AddCone(SurfaceTool st, Vector3 basePos, float r, float h, int segs, Color baseCol, Color tipCol)
    {
        Vector3 tip = basePos + new Vector3(0, h, 0);
        for (int i = 0; i < segs; i++)
        {
            float a0 = i * Mathf.Tau / segs;
            float a1 = (i + 1) * Mathf.Tau / segs;
            Vector3 p0 = basePos + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r);
            Vector3 p1 = basePos + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
            st.SetColor(tipCol); st.AddVertex(tip);
            st.SetColor(baseCol); st.AddVertex(p1);
            st.SetColor(baseCol); st.AddVertex(p0);
        }
    }

    private static void AddPrism(SurfaceTool st, Vector3 basePos, float rBot, float rTop, float h, int segs, Color botCol, Color topCol)
    {
        Vector3 topCenter = basePos + new Vector3(0, h, 0);
        for (int i = 0; i < segs; i++)
        {
            float a0 = i * Mathf.Tau / segs;
            float a1 = (i + 1) * Mathf.Tau / segs;
            Vector3 b0 = basePos + new Vector3(Mathf.Cos(a0) * rBot, 0, Mathf.Sin(a0) * rBot);
            Vector3 b1 = basePos + new Vector3(Mathf.Cos(a1) * rBot, 0, Mathf.Sin(a1) * rBot);
            Vector3 t0 = topCenter + new Vector3(Mathf.Cos(a0) * rTop, 0, Mathf.Sin(a0) * rTop);
            Vector3 t1 = topCenter + new Vector3(Mathf.Cos(a1) * rTop, 0, Mathf.Sin(a1) * rTop);

            st.SetColor(botCol); st.AddVertex(b0);
            st.SetColor(topCol); st.AddVertex(t0);
            st.SetColor(topCol); st.AddVertex(t1);

            st.SetColor(botCol); st.AddVertex(b0);
            st.SetColor(topCol); st.AddVertex(t1);
            st.SetColor(botCol); st.AddVertex(b1);

            st.SetColor(topCol); st.AddVertex(topCenter);
            st.SetColor(topCol); st.AddVertex(t1);
            st.SetColor(topCol); st.AddVertex(t0);
        }
    }

    private static void AddOctaCluster(SurfaceTool st, Vector3 center, float r, float h, Color lowCol, Color hiCol)
    {
        Vector3 top = center + new Vector3(0, h, 0);
        Vector3 bot = center - new Vector3(0, h * 0.65f, 0);
        const int Segs = 6;
        for (int i = 0; i < Segs; i++)
        {
            float a0 = i * Mathf.Tau / Segs;
            float a1 = (i + 1) * Mathf.Tau / Segs;
            Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r);
            Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
            Color midCol = lowCol.Lerp(hiCol, 0.55f);

            st.SetColor(hiCol); st.AddVertex(top);
            st.SetColor(midCol); st.AddVertex(p1);
            st.SetColor(midCol); st.AddVertex(p0);

            st.SetColor(lowCol); st.AddVertex(bot);
            st.SetColor(midCol); st.AddVertex(p0);
            st.SetColor(midCol); st.AddVertex(p1);
        }
    }

    private static void AddBox(SurfaceTool st, Vector3 baseCenter, Vector3 size, Color col)
    {
        float hx = size.X * 0.5f, hy = size.Y, hz = size.Z * 0.5f;
        Vector3 p000 = baseCenter + new Vector3(-hx, 0, -hz);
        Vector3 p100 = baseCenter + new Vector3( hx, 0, -hz);
        Vector3 p101 = baseCenter + new Vector3( hx, 0,  hz);
        Vector3 p001 = baseCenter + new Vector3(-hx, 0,  hz);
        Vector3 p010 = baseCenter + new Vector3(-hx, hy, -hz);
        Vector3 p110 = baseCenter + new Vector3( hx, hy, -hz);
        Vector3 p111 = baseCenter + new Vector3( hx, hy,  hz);
        Vector3 p011 = baseCenter + new Vector3(-hx, hy,  hz);

        AddQuad(st, p001, p101, p111, p011, col);
        AddQuad(st, p100, p000, p010, p110, col * 0.90f);
        AddQuad(st, p000, p001, p011, p010, col * 0.94f);
        AddQuad(st, p101, p100, p110, p111, col * 0.96f);
        AddQuad(st, p011, p111, p110, p010, col * 1.04f);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
    {
        st.SetColor(col); st.AddVertex(a);
        st.SetColor(col); st.AddVertex(b);
        st.SetColor(col); st.AddVertex(c);
        st.SetColor(col); st.AddVertex(a);
        st.SetColor(col); st.AddVertex(c);
        st.SetColor(col); st.AddVertex(d);
    }

    private static void AddTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color col)
    {
        st.SetColor(col); st.AddVertex(a);
        st.SetColor(col); st.AddVertex(b);
        st.SetColor(col); st.AddVertex(c);
    }

    private static Image? LoadMapImage(string resPath)
    {
        string absPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(absPath))
        {
            var img = new Image();
            if (img.Load(absPath) == Error.Ok) return img;
        }
        var tex = ResourceLoader.Load<Texture2D>(resPath);
        var tImg = tex?.GetImage();
        if (tImg != null && tImg.IsCompressed()) tImg.Decompress();
        return tImg;
    }
}