using Godot;

namespace GrandStrategy.GodotClient.Politics;

/// <summary>
/// Padişah III. Selim için gerçek zamanlı Godot 4 3B karakter vitrini.
/// res://assets/models/selim_iii.glb varsa doğrudan 3B mesh yükler;
/// yoksa selim_iii_3d.png 3B renderını canlı ışık, nefes alma ve fare-paralaks 3B sahne içinde gösterir.
/// </summary>
public partial class Selim3DViewport : SubViewportContainer
{
    private const string ModelPath = "res://assets/models/selim_iii.glb";
    private const string RenderPath = "res://assets/portraits/selim_iii_3d.png";

    private SubViewport _viewport = null!;
    private Node3D _pivot = null!;
    private OmniLight3D _keyLight = null!;
    private float _time;
    private Vector2 _targetTilt = Vector2.Zero;
    private Vector2 _currentTilt = Vector2.Zero;
    private bool _hasRealModel;

    public Selim3DViewport(float width = 240f, float height = 290f)
    {
        CustomMinimumSize = new Vector2(width, height);
        Stretch = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
        TooltipText = "III. Selim — 3B Sahne (fareyi üzerinde gezdirin; res://assets/models/selim_iii.glb eklenirse gerçek 3B model otomatik yüklenir)";
    }

    public override void _Ready()
    {
        _viewport = new SubViewport
        {
            Size = new Vector2I(420, 520),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            TransparentBg = false,
            Msaa3D = Viewport.Msaa.Msaa4X,
            OwnWorld3D = true
        };
        AddChild(_viewport);

        var root = new Node3D();
        _viewport.AddChild(root);

        // Koyu saray ortamı & tonlama
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("16110e"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("e8d2b0"),
            AmbientLightEnergy = 0.45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        root.AddChild(new WorldEnvironment { Environment = env });

        // Kamera
        var cam = new Camera3D
        {
            Position = new Vector3(0f, 0.02f, 2.35f),
            Fov = 36f
        };
        root.AddChild(cam);

        // Sıcak altın ana ışık (nefes aldıkça hafifçe kayar)
        _keyLight = new OmniLight3D
        {
            Position = new Vector3(-1.35f, 0.75f, 1.85f),
            LightColor = new Color("ffdaa0"),
            LightEnergy = 2.6f,
            OmniRange = 7f
        };
        root.AddChild(_keyLight);

        // Hafif soğuk kontur ışığı (sağ kenar derinliği)
        root.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-18f, -135f, 0f),
            LightColor = new Color("9bb8d4"),
            LightEnergy = 0.55f
        });

        _pivot = new Node3D();
        root.AddChild(_pivot);

        // 1) Eğer gerçek GLB 3B model varsa onu yükle
        if (ResourceLoader.Exists(ModelPath))
        {
            var packed = ResourceLoader.Load<PackedScene>(ModelPath);
            if (packed != null)
            {
                var inst = packed.Instantiate<Node3D>();
                inst.Position = new Vector3(0f, -0.85f, 0f);
                _pivot.AddChild(inst);
                _hasRealModel = true;
                return;
            }
        }

        // 2) Yoksa yüksek çözünürlüklü 3B karakter renderını kavisli 3B rölyef düzleminde canlandır
        var tex = ResourceLoader.Exists(RenderPath) ? ResourceLoader.Load<Texture2D>(RenderPath) : null;
        var mesh = new PlaneMesh
        {
            Size = new Vector2(1.48f, 1.97f),
            SubdivideWidth = 16,
            SubdivideDepth = 16,
            Orientation = PlaneMesh.FaceOrientation.Z
        };

        var mat = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            Roughness = 0.62f,
            Metallic = 0.08f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
        };

        var card = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat
        };
        _pivot.AddChild(card);

        // Arka bronz/ahşap derinlik katmanı (paralaks etkisi)
        var backMesh = new PlaneMesh
        {
            Size = new Vector2(2.2f, 2.6f),
            Orientation = PlaneMesh.FaceOrientation.Z
        };
        var backMat = new StandardMaterial3D
        {
            AlbedoColor = new Color("1b1410"),
            Roughness = 0.92f
        };
        root.AddChild(new MeshInstance3D
        {
            Mesh = backMesh,
            MaterialOverride = backMat,
            Position = new Vector3(0f, 0f, -0.35f)
        });
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        // Fare konumuna göre yumuşak 3B dönüş
        Vector2 localMouse = GetLocalMousePosition();
        if (Size.X > 1f && Size.Y > 1f &&
            localMouse.X >= 0f && localMouse.X <= Size.X &&
            localMouse.Y >= 0f && localMouse.Y <= Size.Y)
        {
            float nx = (localMouse.X / Size.X - 0.5f) * 2f;
            float ny = (localMouse.Y / Size.Y - 0.5f) * 2f;
            _targetTilt = new Vector2(-ny * (_hasRealModel ? 10f : 6.5f), nx * (_hasRealModel ? 24f : 11f));
        }
        else
        {
            _targetTilt = Vector2.Zero;
        }

        _currentTilt = _currentTilt.Lerp(_targetTilt, Mathf.Min(1f, dt * 6f));

        float breath = Mathf.Sin(_time * 1.15f);
        float swayY = Mathf.Sin(_time * 0.55f) * (_hasRealModel ? 6f : 1.8f);
        _pivot.RotationDegrees = new Vector3(_currentTilt.X + breath * 0.5f, _currentTilt.Y + swayY, 0f);
        _pivot.Position = new Vector3(0f, breath * 0.012f, 0f);

        _keyLight.Position = new Vector3(
            -1.35f + Mathf.Sin(_time * 0.65f) * 0.35f + _currentTilt.Y * 0.04f,
            0.75f + Mathf.Cos(_time * 0.5f) * 0.12f,
            1.85f
        );
    }
}
