using Godot;
using System;
using System.Collections.Generic;

namespace GrandStrategy1792.Map;

/// <summary>
/// Haritaya yakin zoom'da gercek 3D yasam katan MultiMesh dunya objeleri:
/// - 12 bolgeye ayrilmis (frustum-culled) ruzgarda sallanan 3D cam ve mese ormani
/// - Her vilayet merkezinde 18. yy kubbeli/kuleli 3D sehir dioramasi + egimli arazi etegi
/// - Kiyi vilayetlerinin aciklarinda sallanan 3D yelkenli gemiler
/// - Uzaklasip kagit haritasina gecerken sifir-CPU GPU shader olceklemesiyle puruzsuzce gizlenir
/// </summary>
public partial class VictoriaMapProps : Node3D
{
    private ShaderMaterial? _land;
    private ShaderMaterial? _treeMat;
    private ShaderMaterial? _cityMat;
    private ShaderMaterial? _shipMat;
    private bool _userEnabled = true;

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

        float distFade = 1.0f - Mathf.SmoothStep(155.0f, 245.0f, camDist);
        float scale = distFade * (1.0f - Mathf.SmoothStep(0.15f, 0.72f, atlasBlend));
        Visible = scale > 0.015f;
        if (!Visible) return;

        _treeMat?.SetShaderParameter("prop_scale", scale);
        _cityMat?.SetShaderParameter("prop_scale", Mathf.Clamp(scale * 1.15f, 0.0f, 1.0f));
        _shipMat?.SetShaderParameter("prop_scale", scale);
    }

    private void BuildWorldProps()
    {
        if (_land == null) return;
        Vector2 mapSize = _land.GetShaderParameter("map_size").AsVector2();
        if (mapSize.X <= 1f || mapSize.Y <= 1f) mapSize = new Vector2(800f, 528f);
        float heightScale = _land.GetShaderParameter("height_scale").AsSingle();
        if (heightScale <= 0.1f) heightScale = 5.8f;

        Image? terrImg = LoadMapImage("res://assets/map/gpu/terrain_atlas.png")
                         ?? LoadMapImage("res://assets/map/clean/terrain.png");
        Image? coastImg = LoadMapImage("res://assets/map/clean/coast.png");
        Image? idsImg = LoadMapImage("res://assets/map/clean/ids.png");
        if (terrImg == null || coastImg == null || idsImg == null)
        {
            GD.Print("[VictoriaMapProps] Harita dokulari okunamadi, 3D objeler atlandi.");
            return;
        }

        _treeMat = CreatePropShader(swayAmp: 0.038f, bobAmp: 0.0f, roughness: 0.90f, warmGlow: false);
        _cityMat = CreatePropShader(swayAmp: 0.0f, bobAmp: 0.0f, roughness: 0.80f, warmGlow: true);
        _shipMat = CreatePropShader(swayAmp: 0.018f, bobAmp: 0.025f, roughness: 0.65f, warmGlow: false);

        ArrayMesh pineMesh = BuildPineMesh();
        ArrayMesh oakMesh = BuildBroadleafMesh();
        ArrayMesh cityMesh = BuildCityClusterMesh();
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
        int iw = idsImg.GetWidth(), ih = idsImg.GetHeight();

        var rng = new Random(1792);
        const int GridX = 520, GridZ = 344;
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
                if (cPix.R < 0.58f) continue;

                Color tPix = terrImg.GetPixel((int)(u * (tw - 1)), (int)(v * (th - 1)));
                float forest = tPix.B;
                float elev = tPix.R;
                float arid = tPix.G;
                if (forest < 0.24f || elev > 0.56f || arid > 0.62f || tPix.A > 0.52f) continue;

                int count = forest > 0.52f ? 2 : (rng.NextDouble() < forest * 1.50 ? 1 : 0);
                if (count == 0) continue;

                int rx = Mathf.Clamp((int)(u * RegX), 0, RegX - 1);
                int rz = Mathf.Clamp((int)(v * RegZ), 0, RegZ - 1);
                int regIdx = rz * RegX + rx;

                for (int k = 0; k < count; k++)
                {
                    float wx = (gx + (float)rng.NextDouble()) * stepX;
                    float wz = (gz + (float)rng.NextDouble()) * stepZ;
                    float su = Mathf.Clamp(wx / mapSize.X, 0f, 0.9999f);
                    float sv = Mathf.Clamp(wz / mapSize.Y, 0f, 0.9999f);

                    float cRaw = SampleBilinearR(coastImg, su, sv);
                    if (cRaw < 0.56f) continue;
                    float eRaw = SampleBilinearR(terrImg, su, sv);
                    float wy = SampleLandY(cRaw, eRaw, heightScale) - 0.03f;

                    float sc = (0.18f + (float)rng.NextDouble() * 0.16f) * (0.82f + forest * 0.40f);
                    float rotY = (float)(rng.NextDouble() * Math.PI * 2.0);
                    var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f))
                        .Scaled(new Vector3(sc, sc * (0.88f + (float)rng.NextDouble() * 0.28f), sc));
                    var xf = new Transform3D(basis, new Vector3(wx, wy, wz));

                    bool isPine = (v < 0.34f) || (eRaw > 0.22f) || (latNorm > 0.55f) || rng.NextDouble() < 0.38;
                    float hueShift = (float)(rng.NextDouble() - 0.5);
                    if (isPine)
                    {
                        pineXforms[regIdx].Add(xf);
                        pineColors[regIdx].Add(new Color(
                            Mathf.Clamp(0.84f + hueShift * 0.16f, 0.65f, 1.05f),
                            Mathf.Clamp(0.92f + hueShift * 0.14f, 0.72f, 1.08f),
                            Mathf.Clamp(0.82f - hueShift * 0.10f, 0.65f, 1.02f)
                        ));
                    }
                    else
                    {
                        oakXforms[regIdx].Add(xf);
                        oakColors[regIdx].Add(new Color(
                            Mathf.Clamp(0.92f + hueShift * 0.24f, 0.70f, 1.15f),
                            Mathf.Clamp(0.96f + hueShift * 0.16f, 0.74f, 1.12f),
                            Mathf.Clamp(0.80f - hueShift * 0.12f, 0.62f, 1.00f)
                        ));
                    }
                }
            }
        }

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
                Color idPix = idsImg.GetPixel((int)(u * (iw - 1)), (int)(v * (ih - 1)));
                int pid = Mathf.RoundToInt(idPix.R * 255f) + Mathf.RoundToInt(idPix.G * 255f) * 256;
                if (pid < 2) continue;

                float cRaw = coastImg.GetPixel((int)(u * (cw - 1)), (int)(v * (ch - 1))).R;
                if (cRaw > 0.52f)
                {
                    sumU[pid] = sumU.GetValueOrDefault(pid) + u;
                    sumV[pid] = sumV.GetValueOrDefault(pid) + v;
                    cntP[pid] = cntP.GetValueOrDefault(pid) + 1;
                }
                else if (cRaw > 0.28f && cRaw < 0.42f && !coastCand.ContainsKey(pid))
                {
                    coastCand[pid] = new Vector2(u, v);
                }
            }
        }

        var cityXforms = new List<Transform3D>(cntP.Count);
        var cityColors = new List<Color>(cntP.Count);
        var shipXforms = new List<Transform3D>(coastCand.Count);
        var shipColors = new List<Color>(coastCand.Count);

        foreach (var kv in cntP)
        {
            int pid = kv.Key;
            if (kv.Value < 2) continue;
            float u = (float)(sumU[pid] / kv.Value);
            float v = (float)(sumV[pid] / kv.Value);

            float cRaw = SampleBilinearR(coastImg, u, v);
            if (cRaw < 0.48f) continue;

            float eRaw = SampleBilinearR(terrImg, u, v);
            float wy = SampleLandY(cRaw, eRaw, heightScale) - 0.01f;

            float importance = Mathf.Clamp(Mathf.Sqrt(kv.Value) / 14.0f, 0.72f, 1.32f);
            float sc = 0.38f * importance;
            float rotY = (pid * 1.61803f) % (Mathf.Pi * 2f);
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(sc, sc, sc));
            cityXforms.Add(new Transform3D(basis, new Vector3(u * mapSize.X, wy, v * mapSize.Y)));

            float tint = 0.90f + ((pid * 37) % 100) / 500.0f;
            cityColors.Add(new Color(tint, tint * 0.98f, tint * 0.94f));
        }

        int shipIdx = 0;
        foreach (var kv in coastCand)
        {
            if ((shipIdx++ % 2) != 0) continue;
            Vector2 uv = kv.Value;
            Vector2 bestUv = uv;
            float bestC = 1.0f;
            for (int a = 0; a < 8; a++)
            {
                float ang = a * Mathf.Pi * 0.25f;
                float tu = Mathf.Clamp(uv.X + Mathf.Cos(ang) * 0.0045f, 0.01f, 0.99f);
                float tv = Mathf.Clamp(uv.Y + Mathf.Sin(ang) * 0.0068f, 0.01f, 0.99f);
                float tc = SampleBilinearR(coastImg, tu, tv);
                if (tc < bestC) { bestC = tc; bestUv = new Vector2(tu, tv); }
            }
            if (bestC > 0.26f) continue;

            float sc = 0.30f;
            float rotY = (kv.Key * 2.39996f) % (Mathf.Pi * 2f);
            var basis = Basis.FromEuler(new Vector3(0f, rotY, 0f)).Scaled(new Vector3(sc, sc, sc));
            shipXforms.Add(new Transform3D(basis, new Vector3(bestUv.X * mapSize.X, -0.02f, bestUv.Y * mapSize.Y)));
            shipColors.Add(new Color(1.0f, 0.98f, 0.94f));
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
                SpawnMultiMesh($"Pines_{rx}_{rz}", pineMesh, _treeMat, pineXforms[idx], pineColors[idx], regAabb, castShadow: true);
                SpawnMultiMesh($"Oaks_{rx}_{rz}", oakMesh, _treeMat, oakXforms[idx], oakColors[idx], regAabb, castShadow: true);
            }
        }

        var fullAabb = new Aabb(new Vector3(0f, -2f, 0f), new Vector3(mapSize.X, heightScale + 12f, mapSize.Y));
        SpawnMultiMesh("Cities1792", cityMesh, _cityMat, cityXforms, cityColors, fullAabb, castShadow: true);
        SpawnMultiMesh("CoastalShips", shipMesh, _shipMat, shipXforms, shipColors, fullAabb, castShadow: true);

        GD.Print($"[VictoriaMapProps] Olusturuldu: {totalTrees} 3D agac, {cityXforms.Count} 3D sehir, {shipXforms.Count} 3D gemi.");
    }

    private static float SampleLandY(float coastRaw, float elevRaw, float heightScale)
    {
        float landT = Mathf.SmoothStep(0.365f, 0.62f, coastRaw);
        return Mathf.Lerp(0.0f, Mathf.Pow(Mathf.Clamp(elevRaw, 0f, 1f), 1.12f) * heightScale + 0.14f, landT);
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
    }

    private static ShaderMaterial CreatePropShader(float swayAmp, float bobAmp, float roughness, bool warmGlow)
    {
        var sh = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_back;

uniform float prop_scale = 1.0;
uniform float sway_amp = 0.0;
uniform float bob_amp = 0.0;
uniform float surf_roughness = 0.85;
uniform float warm_glow = 0.0;

void vertex() {
    vec3 origin = MODEL_MATRIX[3].xyz;
    VERTEX *= prop_scale;
    if (sway_amp > 0.0001) {
        float h = max(VERTEX.y - 0.12 * prop_scale, 0.0);
        VERTEX.x += sin(TIME * 1.45 + origin.x * 0.45 + origin.z * 0.25) * sway_amp * h;
        VERTEX.z += cos(TIME * 1.15 + origin.z * 0.45) * sway_amp * 0.8 * h;
    }
    if (bob_amp > 0.0001) {
        VERTEX.y += sin(TIME * 1.85 + origin.x * 0.7 + origin.z * 0.5) * bob_amp * prop_scale;
    }
}

void fragment() {
    ALBEDO = COLOR.rgb;
    ROUGHNESS = surf_roughness;
    SPECULAR = 0.12;
    if (warm_glow > 0.5 && COLOR.r > 0.92 && COLOR.g > 0.72 && COLOR.b < 0.48) {
        EMISSION = vec3(1.0, 0.74, 0.34) * 1.20;
    }
}
"
        };
        var mat = new ShaderMaterial { Shader = sh };
        mat.SetShaderParameter("prop_scale", 1.0f);
        mat.SetShaderParameter("sway_amp", swayAmp);
        mat.SetShaderParameter("bob_amp", bobAmp);
        mat.SetShaderParameter("surf_roughness", roughness);
        mat.SetShaderParameter("warm_glow", warmGlow ? 1.0f : 0.0f);
        return mat;
    }

    private static ArrayMesh BuildPineMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddPrism(st, new Vector3(0, -0.14f, 0), 0.11f, 0.07f, 0.54f, 6, new Color(0.28f, 0.19f, 0.12f), new Color(0.24f, 0.16f, 0.10f));
        AddCone(st, new Vector3(0, 0.28f, 0), 0.54f, 0.88f, 7, new Color(0.11f, 0.23f, 0.12f), new Color(0.18f, 0.33f, 0.16f));
        AddCone(st, new Vector3(0, 0.74f, 0), 0.40f, 0.80f, 7, new Color(0.14f, 0.28f, 0.14f), new Color(0.23f, 0.40f, 0.19f));
        AddCone(st, new Vector3(0, 1.18f, 0), 0.25f, 0.66f, 6, new Color(0.18f, 0.34f, 0.16f), new Color(0.29f, 0.47f, 0.22f));
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildBroadleafMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddPrism(st, new Vector3(0, -0.14f, 0), 0.12f, 0.08f, 0.74f, 6, new Color(0.30f, 0.21f, 0.13f), new Color(0.26f, 0.18f, 0.11f));
        AddOctaCluster(st, new Vector3(0.00f, 0.94f, 0.00f), 0.56f, 0.46f, new Color(0.16f, 0.31f, 0.12f), new Color(0.30f, 0.48f, 0.18f));
        AddOctaCluster(st, new Vector3(0.28f, 0.80f, 0.18f), 0.38f, 0.34f, new Color(0.15f, 0.29f, 0.11f), new Color(0.28f, 0.45f, 0.17f));
        AddOctaCluster(st, new Vector3(-0.25f, 0.82f, -0.19f), 0.40f, 0.34f, new Color(0.14f, 0.28f, 0.12f), new Color(0.26f, 0.43f, 0.18f));
        AddOctaCluster(st, new Vector3(-0.10f, 0.78f, 0.26f), 0.32f, 0.28f, new Color(0.15f, 0.30f, 0.12f), new Color(0.29f, 0.46f, 0.17f));
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildCityClusterMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var skirtCol = new Color(0.46f, 0.43f, 0.37f);
        var plazaCol = new Color(0.60f, 0.56f, 0.48f);
        var wallCol = new Color(0.86f, 0.81f, 0.71f);
        var roofCol = new Color(0.62f, 0.27f, 0.19f);
        var slateCol = new Color(0.34f, 0.38f, 0.44f);
        var goldDome = new Color(0.84f, 0.72f, 0.42f);
        var lantern = new Color(0.98f, 0.78f, 0.35f);

        AddPrism(st, new Vector3(0, -0.45f, 0), 1.62f, 1.34f, 0.59f, 8, skirtCol, plazaCol * 1.04f);

        AddBox(st, new Vector3(0, 0.14f, 0), new Vector3(0.56f, 0.56f, 0.56f), wallCol);
        AddCone(st, new Vector3(0, 0.70f, 0), 0.42f, 0.52f, 8, slateCol, goldDome);
        AddBox(st, new Vector3(0.42f, 0.14f, -0.10f), new Vector3(0.24f, 0.82f, 0.24f), wallCol * 0.96f);
        AddCone(st, new Vector3(0.42f, 0.96f, -0.10f), 0.18f, 0.38f, 6, slateCol, goldDome);
        AddBox(st, new Vector3(0.0f, 0.52f, 0.29f), new Vector3(0.14f, 0.14f, 0.04f), lantern);

        Vector3[] offsets =
        {
            new(-0.72f, 0.14f, -0.35f),
            new(-0.56f, 0.14f,  0.52f),
            new( 0.68f, 0.14f,  0.42f),
            new( 0.76f, 0.14f, -0.48f),
            new( 0.08f, 0.14f, -0.78f),
            new(-0.10f, 0.14f,  0.80f),
        };
        for (int i = 0; i < offsets.Length; i++)
        {
            float w = (i % 2 == 0) ? 0.38f : 0.30f;
            float h = (i % 3 == 0) ? 0.34f : 0.26f;
            float d = (i % 2 == 0) ? 0.30f : 0.36f;
            AddBox(st, offsets[i], new Vector3(w, h, d), wallCol * (0.92f + (i % 3) * 0.04f));
            AddCone(st, offsets[i] + new Vector3(0, h, 0), Mathf.Max(w, d) * 0.78f, 0.24f, 4, roofCol * (0.90f + (i % 2) * 0.12f), roofCol);
            if (i % 2 == 0)
                AddBox(st, offsets[i] + new Vector3(0, h * 0.55f, d * 0.52f), new Vector3(0.10f, 0.10f, 0.03f), lantern);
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
        var sail = new Color(0.95f, 0.92f, 0.84f);
        var sailShade = new Color(0.88f, 0.84f, 0.75f);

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