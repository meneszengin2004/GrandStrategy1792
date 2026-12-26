using Godot;

namespace GrandStrategy1792.Map;

/// <summary>
/// Victoria 3 seviyesi atmosfer ve isiklandirma denetleyicisi:
/// - ACES Filmic Tonemapping + yumusak HDR Bloom + sicak/soguk renk dengesi
/// - Kuzeybati Altin Saat (Golden Hour) ana gunes + mavi gokyuzu dolgu isigi
/// - F8: Otomatik zoom kagit haritasi ac/kapa | F9: 3 isik atmosferi dongusu
/// </summary>
public partial class VictoriaMapVisuals : Node
{
    private ShaderMaterial? _land;
    private DirectionalLight3D? _sun;
    private DirectionalLight3D? _skyFill;
    private WorldEnvironment? _worldEnv;
    private ProceduralSkyMaterial? _skyMat;

    private bool _autoPaperZoom = true;
    private int _moodIndex = 0; // 0=Victoria Altin Saat, 1=Imparatorluk Ogleni, 2=Dramatik Gun Batimi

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

        if (k.Keycode == Key.F8)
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
        env.TonemapExposure = 1.08f;
        env.TonemapWhite = 1.15f;

        env.GlowEnabled = true;
        env.GlowNormalized = true;
        env.GlowIntensity = 0.34f;
        env.GlowStrength = 0.66f;
        env.GlowBloom = 0.08f;
        env.GlowHdrThreshold = 1.06f;
        env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight;

        env.AdjustmentEnabled = true;
        env.AdjustmentBrightness = 1.02f;
        env.AdjustmentContrast = 1.07f;
        env.AdjustmentSaturation = 1.07f;
        env.FogEnabled = false;

        _worldEnv.Environment = env;

        if (_sun == null)
        {
            _sun = new DirectionalLight3D { Name = "VictoriaSun" };
            AddChild(_sun);
        }

        _sun.ShadowEnabled = true;
        _sun.ShadowBias = 0.06f;
        _sun.ShadowNormalBias = 1.25f;
        _sun.ShadowBlur = 1.55f;
        _sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
        _sun.DirectionalShadowMaxDistance = 420f;
        _sun.DirectionalShadowFadeStart = 0.78f;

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
            _sun.LightEnergy = 1.52f;
            _sun.LightSpecular = 0.85f;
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
            _sun.LightEnergy = 1.58f;
            _sun.LightSpecular = 0.95f;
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
            _sun.LightEnergy = 1.46f;
            _sun.LightSpecular = 0.88f;
            _skyFill.RotationDegrees = new Vector3(-52f, 42f, 0f);
            _skyFill.LightColor = new Color(0.60f, 0.76f, 0.96f);
            _skyFill.LightEnergy = 0.34f;
            if (_skyMat != null)
            {
                _skyMat.SkyTopColor = new Color(0.24f, 0.44f, 0.72f);
                _skyMat.SkyHorizonColor = new Color(0.86f, 0.80f, 0.68f);
            }
        }

        // Godot DirectionalLight3D -Z yonune bakar; gunese dogru vektor +Z'dir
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