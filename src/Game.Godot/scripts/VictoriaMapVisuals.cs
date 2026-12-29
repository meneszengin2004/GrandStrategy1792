using Godot;
using System.Collections.Generic;

namespace GrandStrategy1792.Map;

public partial class VictoriaMapVisuals : Node
{
    private ShaderMaterial? _land;
    private DirectionalLight3D? _sun;
    private DirectionalLight3D? _skyFill;
    private WorldEnvironment? _worldEnv;
    private ProceduralSkyMaterial? _skyMat;
    private VictoriaMapProps? _props;

    private bool _autoPaperZoom = true;
    private int _moodIndex = 0;
    private float _atlasBlend = 0f;
    private Color _baseSunColor = new Color(1.0f, 0.95f, 0.85f);
    private float _baseSunSpecular = 0.80f;

    // Oyun baslangici (10 Ocak): mevsim salinimi bu faza gore sifirlanir
    private const float BaseSeasonPhase = 0.025f;
    private float _seasonPhase = BaseSeasonPhase;
    private Vector2 _moodSunAngles = new(-38f, -136f); // x = egim, y = azimut

    public void Initialize(ShaderMaterial landMaterial)
    {
        _land = landMaterial;
    }

    public override void _Ready()
    {
        CallDeferred(nameof(ApplySceneVisuals));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey k || !k.Pressed || k.Echo) return;

        if (k.Keycode == Key.F7)
        {
            _props?.ToggleEnabled();
        }
        else if (k.Keycode == Key.F8)
        {
            _autoPaperZoom = !_autoPaperZoom;
            _land?.SetShaderParameter("auto_paper_zoom", _autoPaperZoom ? 1.0f : 0.0f);
            GD.Print($"[VictoriaMapVisuals] Otomatik zoom kagit haritasi: {(_autoPaperZoom ? "ACIK" : "KAPALI")}");
        }
        else if (k.Keycode == Key.F9)
        {
            _moodIndex = (_moodIndex + 1) % 3;
            ApplyLightingMood(_moodIndex);
        }
    }

    private void ApplySceneVisuals()
    {
        BindPbrDetailTextures();

        Node root = GetParent() ?? this;
        _worldEnv = FindFirstOfType<WorldEnvironment>(root);

        // Sahnedeki tum DirectionalLight3D'leri bul; ilkini gunes yap, fazlalik fill isigini kapat
        var lights = new List<DirectionalLight3D>();
        CollectLights(root, lights);
        foreach (var l in lights)
        {
            if (l.Name == "VictoriaSkyFill")
            {
                _skyFill = l;
            }
            else if (_sun == null)
            {
                _sun = l;
            }
            else
            {
                l.Visible = false;
                l.LightEnergy = 0.0f;
            }
        }

        if (_worldEnv == null)
        {
            _worldEnv = new WorldEnvironment { Name = "VictoriaWorldEnvironment" };
            AddChild(_worldEnv);
        }

        var env = _worldEnv.Environment ?? new Godot.Environment();
        _skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.24f, 0.48f, 0.78f),
            SkyHorizonColor = new Color(0.88f, 0.83f, 0.72f),
            GroundBottomColor = new Color(0.18f, 0.21f, 0.22f),
            GroundHorizonColor = new Color(0.72f, 0.69f, 0.60f),
            SunAngleMax = 24f,
            SunCurve = 0.08f
        };

        env.BackgroundMode = Godot.Environment.BGMode.Sky;
        env.Sky = new Sky { SkyMaterial = _skyMat };
        env.AmbientLightSource = Godot.Environment.AmbientSource.Sky;
        env.AmbientLightSkyContribution = 0.72f;
        env.AmbientLightColor = new Color(0.74f, 0.82f, 0.92f);
        env.AmbientLightEnergy = 0.48f;

        env.TonemapMode = Godot.Environment.ToneMapper.Aces;
        // Beyaz nokta 1.25 iken orta tonlar patliyor, renkler soluyordu
        env.TonemapExposure = 1.0f;
        env.TonemapWhite = 6.0f;

        env.GlowEnabled = true;
        env.GlowNormalized = true;
        env.GlowIntensity = 0.18f;
        env.GlowStrength = 0.48f;
        env.GlowBloom = 0.025f;
        env.GlowHdrThreshold = 1.28f;
        env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight;

        env.AdjustmentEnabled = true;
        env.AdjustmentBrightness = 0.99f;
        env.AdjustmentContrast = 1.13f;
        env.AdjustmentSaturation = 1.28f;
        env.FogEnabled = false;

        _worldEnv.Environment = env;

        if (_sun == null)
        {
            _sun = new DirectionalLight3D { Name = "VictoriaSun" };
            AddChild(_sun);
        }

        _sun.ShadowEnabled = true;
        _sun.ShadowOpacity = 0.44f;
        _sun.ShadowBias = 0.028f;
        _sun.ShadowNormalBias = 0.38f;
        _sun.ShadowBlur = 1.25f;
        _sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
        // Faz 54: Yakin zoom (10f+) icin daha keskin sehir/agac/dag golge kaskatlari
        _sun.DirectionalShadowMaxDistance = 220f;
        _sun.DirectionalShadowFadeStart = 0.80f;
        _sun.DirectionalShadowSplit1 = 0.06f;
        _sun.DirectionalShadowSplit2 = 0.18f;
        _sun.DirectionalShadowSplit3 = 0.44f;

        if (_skyFill == null)
        {
            _skyFill = new DirectionalLight3D
            {
                Name = "VictoriaSkyFill",
                ShadowEnabled = false,
                LightSpecular = 0.0f
            };
            AddChild(_skyFill);
        }

        ApplyLightingMood(_moodIndex);
        if (_land != null)
        {
            _atlasBlend = _land.GetShaderParameter("atlas_blend").AsSingle();
            ApplyAtlasVisualGrade(_atlasBlend);
        }
        _land?.SetShaderParameter("auto_paper_zoom", _autoPaperZoom ? 1.0f : 0.0f);

        if (_land != null && _props == null)
        {
            _props = new VictoriaMapProps { Name = "VictoriaMapProps" };
            _props.Initialize(_land);
            root.AddChild(_props);
        }
    }

    private void BindPbrDetailTextures()
    {
        if (_land == null) return;
        bool ok = true;
        ok &= LoadAndBind("detail_grass_tex", "grass_farmland_albedo.png");
        ok &= LoadAndBind("detail_grass_norm", "grass_farmland_normal.png");
        ok &= LoadAndBind("detail_rock_tex", "rock_cliff_albedo.png");
        ok &= LoadAndBind("detail_rock_norm", "rock_cliff_normal.png");
        ok &= LoadAndBind("detail_forest_tex", "forest_floor_albedo.png");
        ok &= LoadAndBind("detail_forest_norm", "forest_floor_normal.png");
        ok &= LoadAndBind("detail_sand_tex", "desert_sand_albedo.png");
        ok &= LoadAndBind("detail_sand_norm", "desert_sand_normal.png");
        _land.SetShaderParameter("has_detail_tex", ok ? 1.0f : 0.0f);
        GD.Print($"[VictoriaMapVisuals] PBR detay dokulari: {(ok ? "YUKLENDI" : "EKSIK")}");
    }

    private bool LoadAndBind(string uniformName, string fileName)
    {
        if (_land == null) return false;
        string resPath = "res://assets/map/detail/" + fileName;
        var imported = ResourceLoader.Load<Texture2D>(resPath);
        if (imported != null)
        {
            _land.SetShaderParameter(uniformName, imported);
            return true;
        }
        string absPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(absPath))
        {
            var img = new Image();
            if (img.Load(absPath) == Error.Ok)
            {
                img.GenerateMipmaps();
                var tex = ImageTexture.CreateFromImage(img);
                img.Dispose();
                _land.SetShaderParameter(uniformName, tex);
                return true;
            }
            img.Dispose();
        }
        return false;
    }

    private void ApplyLightingMood(int mood)
    {
        if (_sun == null || _skyFill == null) return;

        string moodName;
        if (mood == 1)
        {
            moodName = "Imparatorluk Ogleni";
            _moodSunAngles = new Vector2(-48f, -125f);
            _sun.LightColor = new Color(1.0f, 0.98f, 0.92f);
            _sun.LightEnergy = 1.52f;
            _sun.LightSpecular = 0.78f;
            _skyFill.RotationDegrees = new Vector3(-55f, 55f, 0f);
            _skyFill.LightColor = new Color(0.68f, 0.82f, 0.98f);
            _skyFill.LightEnergy = 0.28f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.20f, 0.48f, 0.80f);
                _skyMat.SkyHorizonColor = new Color(0.82f, 0.86f, 0.88f);
            }
        }
        else if (mood == 2)
        {
            moodName = "Dramatik Gun Batimi";
            _moodSunAngles = new Vector2(-22f, -112f);
            _sun.LightColor = new Color(1.0f, 0.86f, 0.66f);
            _sun.LightEnergy = 1.55f;
            _sun.LightSpecular = 0.86f;
            _skyFill.RotationDegrees = new Vector3(-48f, 68f, 0f);
            _skyFill.LightColor = new Color(0.52f, 0.66f, 0.90f);
            _skyFill.LightEnergy = 0.30f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.18f, 0.30f, 0.56f);
                _skyMat.SkyHorizonColor = new Color(0.95f, 0.72f, 0.52f);
            }
        }
        else
        {
            moodName = "Victoria Altin Saat";
            _moodSunAngles = new Vector2(-38f, -136f);
            _sun.LightColor = new Color(1.0f, 0.94f, 0.83f);
            _sun.LightEnergy = 1.52f;
            _sun.LightSpecular = 0.84f;
            _skyFill.RotationDegrees = new Vector3(-52f, 44f, 0f);
            _skyFill.LightColor = new Color(0.62f, 0.78f, 0.97f);
            _skyFill.LightEnergy = 0.28f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.24f, 0.48f, 0.78f);
                _skyMat.SkyHorizonColor = new Color(0.88f, 0.83f, 0.72f);
            }
        }

        _baseSunColor = _sun.LightColor;
        _baseSunSpecular = _sun.LightSpecular;
        ApplySunAngles();
        ApplyAtlasVisualGrade(_atlasBlend);
        GD.Print($"[VictoriaMapVisuals] Isik atmosferi: {moodName}");
    }

    /// <summary>Mevsime gore gunesi kaydirir (Map3DPrototype Q/E tuslari).</summary>
    public void SetSeason(float seasonPhase)
    {
        _seasonPhase = seasonPhase;
        ApplySunAngles();
    }

    public void SetAtlasMode(bool isAtlas)
    {
        SetAtlasBlend(isAtlas ? 1f : 0f);
    }

    public void SetAtlasBlend(float blend)
    {
        _atlasBlend = Mathf.Clamp(blend, 0f, 1f);
        ApplyAtlasVisualGrade(_atlasBlend);
    }

    private void ApplyAtlasVisualGrade(float b)
    {
        if (_worldEnv?.Environment is { } env)
        {
            // Hibrit/Fiziki (b=0): mevcut ayarlar korunur
            // Atlas (b=1): ne sut gibi soluk ne de neon/camurlu tasbaski dengesi
            env.TonemapExposure = Mathf.Lerp(1.00f, 0.96f, b);
            env.TonemapWhite = Mathf.Lerp(6.00f, 4.40f, b);

            env.GlowIntensity = Mathf.Lerp(0.18f, 0.02f, b);
            env.GlowBloom = Mathf.Lerp(0.025f, 0.0f, b);

            env.AdjustmentBrightness = Mathf.Lerp(0.99f, 1.01f, b);
            env.AdjustmentContrast = Mathf.Lerp(1.13f, 1.09f, b);
            env.AdjustmentSaturation = Mathf.Lerp(1.28f, 1.10f, b);

            env.AmbientLightColor = new Color(0.74f, 0.82f, 0.92f).Lerp(new Color(0.92f, 0.90f, 0.86f), b);
            env.AmbientLightEnergy = Mathf.Lerp(0.48f, 0.54f, b);
        }

        if (_sun != null)
        {
            // Kritik kural korunur: Atlas modunda golge kapali (ucgen/duz cizgi dikisi sifir)
            _sun.ShadowEnabled = b < 0.55f;
            var warmPaperSun = new Color(0.99f, 0.97f, 0.93f);
            _sun.LightColor = _baseSunColor.Lerp(warmPaperSun, b * 0.65f);
            _sun.LightSpecular = Mathf.Lerp(_baseSunSpecular, 0.0f, b);
        }
    }

    private void ApplySunAngles()
    {
        if (_sun == null) return;
        float a = _seasonPhase * Mathf.Tau;
        float a0 = BaseSeasonPhase * Mathf.Tau;
        float pitch = _moodSunAngles.X + (Mathf.Cos(a) - Mathf.Cos(a0)) * 6f;
        float azimuth = _moodSunAngles.Y + (Mathf.Sin(a) - Mathf.Sin(a0)) * 8f;
        _sun.RotationDegrees = new Vector3(pitch, azimuth, 0f);
        _land?.SetShaderParameter("sun_dir", _sun.GlobalTransform.Basis.Z.Normalized());
    }

    private static T? FindFirstOfType<T>(Node root) where T : Node
    {
        if (root is T match) return match;
        foreach (Node child in root.GetChildren())
        {
            T? found = FindFirstOfType<T>(child);
            if (found != null) return found;
        }
        return null;
    }

    private static void CollectLights(Node root, List<DirectionalLight3D> list)
    {
        if (root is DirectionalLight3D dl) list.Add(dl);
        foreach (Node child in root.GetChildren())
            CollectLights(child, list);
    }
}