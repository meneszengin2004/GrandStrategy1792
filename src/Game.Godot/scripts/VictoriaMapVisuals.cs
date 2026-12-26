using Godot;

namespace GrandStrategy1792.Map;

/// <summary>
/// Victoria 3 seviyesi atmosfer, PBR detay dokulari ve 3D dunya objeleri denetleyicisi:
/// - 4x Seamless PBR detay setini (Albedo+Height + Normal) mipmap'li yukler
/// - ACES Filmic Tonemapping + dengeli HDR Bloom + Altin Saat isiklandirmasi
/// - 3D Orman, Sehir ve Gemi katmanini (VictoriaMapProps) yonetir
/// - F7: 3D Orman/Sehir ac/kapa | F8: Otomatik zoom kagit haritasi | F9: 3 isik atmosferi
/// </summary>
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
        _sun = FindPrimaryDirectionalLight(root);

        if (_worldEnv == null)
        {
            _worldEnv = new WorldEnvironment { Name = "VictoriaWorldEnvironment" };
            AddChild(_worldEnv);
        }

        var env = _worldEnv.Environment ?? new Godot.Environment();
        _skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.24f, 0.44f, 0.72f),
            SkyHorizonColor = new Color(0.86f, 0.80f, 0.68f),
            GroundBottomColor = new Color(0.14f, 0.16f, 0.19f),
            GroundHorizonColor = new Color(0.68f, 0.64f, 0.56f),
            SunAngleMax = 24f,
            SunCurve = 0.08f
        };

        env.BackgroundMode = Godot.Environment.BGMode.Sky;
        env.Sky = new Sky { SkyMaterial = _skyMat };
        env.AmbientLightSource = Godot.Environment.AmbientSource.Sky;
        env.AmbientLightSkyContribution = 0.70f;
        env.AmbientLightColor = new Color(0.70f, 0.78f, 0.90f);
        env.AmbientLightEnergy = 0.52f;

        env.TonemapMode = Godot.Environment.ToneMapper.Aces;
        env.TonemapExposure = 1.00f;
        env.TonemapWhite = 1.25f;

        env.GlowEnabled = true;
        env.GlowNormalized = true;
        env.GlowIntensity = 0.22f;
        env.GlowStrength = 0.55f;
        env.GlowBloom = 0.03f;
        env.GlowHdrThreshold = 1.22f;
        env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight;

        env.AdjustmentEnabled = true;
        env.AdjustmentBrightness = 1.00f;
        env.AdjustmentContrast = 1.05f;
        env.AdjustmentSaturation = 1.05f;
        env.FogEnabled = false;

        _worldEnv.Environment = env;

        if (_sun == null)
        {
            _sun = new DirectionalLight3D { Name = "VictoriaSun" };
            AddChild(_sun);
        }

        _sun.ShadowEnabled = true;
        _sun.ShadowBias = 0.015f;
        _sun.ShadowNormalBias = 0.25f;
        _sun.ShadowBlur = 1.15f;
        _sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
        _sun.DirectionalShadowMaxDistance = 240f;
        _sun.DirectionalShadowFadeStart = 0.78f;
        _sun.DirectionalShadowSplit1 = 0.06f;
        _sun.DirectionalShadowSplit2 = 0.18f;
        _sun.DirectionalShadowSplit3 = 0.45f;

        _skyFill = GetNodeOrNull<DirectionalLight3D>("VictoriaSkyFill");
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
        string absPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(absPath))
        {
            var img = new Image();
            if (img.Load(absPath) == Error.Ok)
            {
                img.GenerateMipmaps();
                var tex = ImageTexture.CreateFromImage(img);
                _land.SetShaderParameter(uniformName, tex);
                return true;
            }
        }
        var fallback = ResourceLoader.Load<Texture2D>(resPath);
        if (fallback != null)
        {
            _land.SetShaderParameter(uniformName, fallback);
            return true;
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
            _sun.RotationDegrees = new Vector3(-50f, -125f, 0f);
            _sun.LightColor = new Color(1.0f, 0.97f, 0.91f);
            _sun.LightEnergy = 1.48f;
            _sun.LightSpecular = 0.80f;
            _skyFill.RotationDegrees = new Vector3(-55f, 55f, 0f);
            _skyFill.LightColor = new Color(0.64f, 0.79f, 0.98f);
            _skyFill.LightEnergy = 0.34f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.20f, 0.46f, 0.78f);
                _skyMat.SkyHorizonColor = new Color(0.80f, 0.84f, 0.86f);
            }
        }
        else if (mood == 2)
        {
            moodName = "Dramatik Gun Batimi";
            _sun.RotationDegrees = new Vector3(-21f, -112f, 0f);
            _sun.LightColor = new Color(1.0f, 0.84f, 0.64f);
            _sun.LightEnergy = 1.52f;
            _sun.LightSpecular = 0.90f;
            _skyFill.RotationDegrees = new Vector3(-48f, 68f, 0f);
            _skyFill.LightColor = new Color(0.48f, 0.62f, 0.88f);
            _skyFill.LightEnergy = 0.38f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.18f, 0.28f, 0.54f);
                _skyMat.SkyHorizonColor = new Color(0.95f, 0.70f, 0.50f);
            }
        }
        else
        {
            moodName = "Victoria Altin Saat";
            _sun.RotationDegrees = new Vector3(-33f, -138f, 0f);
            _sun.LightColor = new Color(1.0f, 0.945f, 0.84f);
            _sun.LightEnergy = 1.42f;
            _sun.LightSpecular = 0.82f;
            _skyFill.RotationDegrees = new Vector3(-52f, 42f, 0f);
            _skyFill.LightColor = new Color(0.60f, 0.76f, 0.96f);
            _skyFill.LightEnergy = 0.34f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.24f, 0.44f, 0.72f);
                _skyMat.SkyHorizonColor = new Color(0.86f, 0.80f, 0.68f);
            }
        }

        Vector3 dirToSun = _sun.GlobalTransform.Basis.Z.Normalized();
        _land?.SetShaderParameter("sun_dir", dirToSun);
        GD.Print($"[VictoriaMapVisuals] Isik atmosferi: {moodName}");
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

    private static DirectionalLight3D? FindPrimaryDirectionalLight(Node root)
    {
        if (root is DirectionalLight3D dl && dl.Name != "VictoriaSkyFill") return dl;
        foreach (Node child in root.GetChildren())
        {
            var found = FindPrimaryDirectionalLight(child);
            if (found != null) return found;
        }
        return null;
    }
}