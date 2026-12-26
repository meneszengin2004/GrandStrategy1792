using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace GrandStrategy.GodotClient;

/// <summary>3D harita prototipi. Once: python tools/bake_clean_map.py</summary>
public partial class Map3DPrototype : Node3D
{
    private const string Dir = "res://assets/map/clean/";
    private const float S = 0.1f;            // harita birimi -> 3D birim
    private const float WorldW = 8000f, WorldH = 5000f, Top = 280f;
    private const float HeightScale = 14f;

    private Image _ids = null!, _terrain = null!, _coast = null!;
    private ShaderMaterial _land = null!;
    private readonly ShaderMaterial[] _borderMats = new ShaderMaterial[3];
    private readonly Dictionary<int, string> _names = new();
    private Camera3D _cam = null!;
    private Label _label = null!;

    public Vector2 Focus = new(470, 203);    // bakilan nokta (x, z)
    public float Distance = 150f;

    // Kayipsiz import + yeni ImageTexture: Godot'nun 3D icin yeniden sikistirmasi ID'leri bozamaz.
    private static Image Load(string p) => ResourceLoader.Load<Texture2D>(p).GetImage();

    public override void _Ready()
    {
        _ids = Load(Dir + "ids.png");
        _terrain = Load("res://assets/map/gpu/terrain_atlas.png");
        _coast = Load(Dir + "coast.png");
        var size = new Vector2(WorldW * S, (WorldH + Top) * S);

        var lut = Image.CreateEmpty(256, 16, false, Image.Format.Rgba8);
        using (var doc = JsonDocument.Parse(FileAccess.GetFileAsString("res://assets/map/world_1792_provinces.json")))
        {
            int id = 2;
            foreach (var p in doc.RootElement.GetProperty("provinces").EnumerateArray())
            {
                lut.SetPixel(id % 256, id / 256, Color.FromHtml(p.GetProperty("color").GetString()));
                _names[id] = $"{p.GetProperty("name").GetString()} ({p.GetProperty("country").GetString()})";
                id++;
            }
        }

        _land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain3d.gdshader") };
        _land.SetShaderParameter("ids_tex", ImageTexture.CreateFromImage(_ids));
        _land.SetShaderParameter("lut_tex", ImageTexture.CreateFromImage(lut));
        _land.SetShaderParameter("rim_tex", ImageTexture.CreateFromImage(Load(Dir + "rim.png")));
        _land.SetShaderParameter("terrain_tex", ImageTexture.CreateFromImage(_terrain));
        _land.SetShaderParameter("coast_tex", ImageTexture.CreateFromImage(_coast));
        _land.SetShaderParameter("map_size", size);
        _land.SetShaderParameter("height_scale", HeightScale);

        var plane = new PlaneMesh { Size = size, SubdivideWidth = 1100, SubdivideDepth = 726, CenterOffset = new Vector3(size.X / 2, 0, size.Y / 2) };
        AddChild(new MeshInstance3D { Mesh = plane, MaterialOverride = _land, CustomAabb = new Aabb(new Vector3(0, -2, 0), new Vector3(size.X, 30, size.Y)) });

        BuildBorders();

        var sun = new DirectionalLight3D { LightEnergy = 1.25f };
        sun.RotationDegrees = new Vector3(-42, -45, 0);
        AddChild(sun);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.05f, 0.08f, 0.11f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.75f, 0.8f, 0.9f),
            AmbientLightEnergy = 0.55f,
        };
        AddChild(new WorldEnvironment { Environment = env });

        _cam = new Camera3D { Fov = 35, Far = 3000 };
        AddChild(_cam);
        var ui = new CanvasLayer();
        _label = new Label { Position = new Vector2(16, 12) };
        _label.AddThemeFontSizeOverride("font_size", 20);
        ui.AddChild(_label);
        AddChild(ui);
        UpdateCamera();
    }

    private float Sample(Image img, Vector2 w)   // shader'daki doku okumasiyla ayni (bilinear)
    {
        float x = Mathf.Clamp(w.X / WorldW * img.GetWidth() - 0.5f, 0, img.GetWidth() - 1.001f);
        float y = Mathf.Clamp((w.Y + Top) / (WorldH + Top) * img.GetHeight() - 0.5f, 0, img.GetHeight() - 1.001f);
        int ix = (int)x, iy = (int)y;
        float a = Mathf.Lerp(img.GetPixel(ix, iy).R, img.GetPixel(ix + 1, iy).R, x - ix);
        float b = Mathf.Lerp(img.GetPixel(ix, iy + 1).R, img.GetPixel(ix + 1, iy + 1).R, x - ix);
        return Mathf.Lerp(a, b, y - iy);
    }

    private float HeightAt(Vector2 w) =>
        Mathf.Lerp(-0.2f, Sample(_terrain, w) * HeightScale + 0.6f, Mathf.SmoothStep(0.15f, 0.6f, Sample(_coast, w)));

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

            // Araziye oturmasi icin uzun parcalari bol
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
                miter[i] = m / Math.Max(m.Dot(n0), 0.5f);   // koselerde bosluk kalmasin
            }

            var pos = new Vector3[p.Count];
            for (int i = 0; i < p.Count; i++) pos[i] = new Vector3(p[i].X * S, HeightAt(p[i]) + 0.12f + 0.02f * (2 - kind), (p[i].Y + Top) * S);

            for (int i = 0; i < p.Count - 1; i++)
            {
                void V(int j, float side) { verts[kind].Add(pos[j]); uvs[kind].Add(new Vector2(side, 0)); offs[kind].Add(miter[j] * side); }
                V(i, -1); V(i, 1); V(i + 1, 1);
                V(i, -1); V(i + 1, 1); V(i + 1, -1);
            }
        }

        Color[] ink = { new(0.05f, 0.09f, 0.11f, 0.85f), new(0.07f, 0.045f, 0.025f, 0.95f), new(0.10f, 0.065f, 0.04f, 0.75f) };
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
            AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _borderMats[k], ExtraCullMargin = 5 });
        }
    }

    public void UpdateCamera()
    {
        Distance = Mathf.Clamp(Distance, 35f, 900f);
        float pitch = Mathf.DegToRad(Mathf.Lerp(48f, 82f, Mathf.SmoothStep(30f, 600f, Distance)));
        var target = new Vector3(Focus.X, 2f, Focus.Y);
        _cam.Position = target + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)) * Distance;
        _cam.Rotation = new Vector3(-pitch, 0, 0);
        _land.SetShaderParameter("cam_dist", Distance);
        float w = Mathf.Clamp(Distance * 0.0011f, 0.09f, 0.42f);
        // Uzak gorunumde eyalet cizgileri kaybolur, yalniz ulke sinirlari kalir
        float provAlpha = 0.75f * (1f - Mathf.SmoothStep(300f, 650f, Distance));
        _borderMats[2].SetShaderParameter("ink", new Color(0.10f, 0.065f, 0.04f, provAlpha));         // ekranda yaklasik sabit kalinlik
        _borderMats[0].SetShaderParameter("width", w * 0.9f);
        _borderMats[1].SetShaderParameter("width", w * 1.5f);
        _borderMats[2].SetShaderParameter("width", w * 0.85f);
    }

    public override void _Process(double delta)
    {
        var dir = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
        if (dir != Vector2.Zero) { Focus += dir * Distance * 0.8f * (float)delta; UpdateCamera(); }

        // Fare altindaki eyalet: isini arazi yuksekligine dogru yinele
        var mouse = GetViewport().GetMousePosition();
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
        _land.SetShaderParameter("hovered_id", id >= 2 ? id : -1);
        _label.Text = _names.GetValueOrDefault(id, "");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } b && (b.ButtonIndex == MouseButton.WheelUp || b.ButtonIndex == MouseButton.WheelDown))
        {
            Distance *= b.ButtonIndex == MouseButton.WheelUp ? 0.88f : 1.14f;
            UpdateCamera();
        }
        else if (e is InputEventMouseMotion m && (m.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
        {
            Focus -= m.Relative * Distance * 0.0007f;
            UpdateCamera();
        }
    }
}
