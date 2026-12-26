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
    private const float HeightScale = 14f;

    private static readonly CultureInfo TrCulture = new("tr-TR");

    private Image _ids = null!, _terrain = null!, _coast = null!;
    private ShaderMaterial _land = null!;
    private readonly ShaderMaterial[] _borderMats = new ShaderMaterial[3];
    private ShaderMaterial? _riverMat;

    private readonly Dictionary<int, string> _names = new();
    private readonly Dictionary<int, Color> _provColors = new();
    private readonly List<Label3D> _countryLabels = new();
    private readonly List<(Label3D Lbl, bool IsCapital)> _cityLabels = new();

    private Camera3D _cam = null!;
    private Label _statusLabel = null!;
    private Label _modeLabel = null!;

    private int _hoveredId = -1;
    private int _selectedId = -1;
    private int _mapMode = 0; // 0: Siyasi Hibrit, 1: Fiziki Arazi, 2: Kagit Atlas
    private Vector2 _lastMouseScreen = new(-999, -999);

    public Vector2 Focus = new(472, 200);    // Baslangic: Osmanli, Balkanlar, Avusturya
    public float Distance = 155f;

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

    private static readonly Dictionary<string, (string Display, float YawDeg, int Size)> CountryLabelMeta = new()
    {
        ["OSMANLI\nİMPARATORLUĞU"] = ("OSMANLI\nİMPARATORLUĞU", 8f, 44),
        ["AVUSTURYA\nKUTSAL ROMA"] = ("AVUSTURYA\nKUTSAL ROMA", 10f, 28),
        ["BÜYÜK\nBRİTANYA"] = ("BÜYÜK\nBRİTANYA", 70f, 26),
        ["DANİMARKA\nNORVEÇ"] = ("DANİMARKA\nNORVEÇ", 48f, 22),
        ["İSVEÇ"] = ("İSVEÇ", 54f, 28),
        ["FRANSA"] = ("FRANSA", 4f, 34),
        ["İSPANYA"] = ("İSPANYA", 3f, 32),
        ["PORTEKİZ"] = ("PORTEKİZ", 80f, 18),
        ["PRUSYA"] = ("PRUSYA", 8f, 24),
        ["LEHİSTAN\nLİTVANYA"] = ("LEHİSTAN\nLİTVANYA", 7f, 28),
        ["RUS\nİMPARATORLUĞU"] = ("RUS İMPARATORLUĞU", 5f, 52),
        ["İRAN"] = ("İRAN", -10f, 34),
        ["FAS"] = ("FAS", 28f, 22),
        ["HOLLANDA"] = ("HOLLANDA", 12f, 16),
        ["ABD (1792)"] = ("ABD (1792)", 12f, 34),
        ["QING\nHANEDANI"] = ("QING HANEDANI", 4f, 48),
        ["TOKUGAWA\nJAPONYA"] = ("TOKUGAWA\nJAPONYA", 42f, 24),
        ["MARATHA"] = ("MARATHA", -8f, 28),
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
                var col = Color.FromHtml(p.GetProperty("color").GetString());
                string pname = p.GetProperty("name").GetString() ?? "";
                string cname = p.GetProperty("country").GetString() ?? "";
                string cap = p.TryGetProperty("capital", out var capEl) ? (capEl.GetString() ?? "") : "";
                bool isCap = p.TryGetProperty("isCountryCapital", out var icEl) && icEl.GetBoolean();

                lut.SetPixel(id % 256, id / 256, col);
                _provColors[id] = col;
                _names[id] = !string.IsNullOrEmpty(cap) ? $"{cname}  •  {pname} ({cap})" : $"{cname}  •  {pname}";

                if (activeIds.Contains(id) && !string.IsNullOrEmpty(cap))
                {
                    float cx = p.GetProperty("capX").GetSingle();
                    float cy = p.GetProperty("capY").GetSingle();
                    if (cx > 1f && cy > 1f)
                        cityCapitals.Add((cap, cname, new Vector2(cx, cy), isCap, col));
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
        _land.SetShaderParameter("coast_tex", ImageTexture.CreateFromImage(_coast));
        _land.SetShaderParameter("map_size", size);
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

        BuildBorders();
        BuildRivers();
        BuildCityLabels(cityCapitals);

        var sun = new DirectionalLight3D { LightEnergy = 1.28f, LightColor = new Color(1.0f, 0.96f, 0.89f) };
        sun.RotationDegrees = new Vector3(-44, -42, 0);
        AddChild(sun);

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.042f, 0.088f, 0.128f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.76f, 0.81f, 0.88f),
            AmbientLightEnergy = 0.56f,
        };
        AddChild(new WorldEnvironment { Environment = env });

        _cam = new Camera3D { Fov = 35, Far = 3000 };
        AddChild(_cam);

        BuildHud();
        UpdateCamera();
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
            Text = "[1] Siyasi Hibrit   [2] Fiziki   [3] Kâğıt Atlas",
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _modeLabel.AddThemeFontSizeOverride("font_size", 13);
        _modeLabel.AddThemeColorOverride("font_color", new Color("d6bd8a"));

        row.AddChild(_statusLabel);
        row.AddChild(_modeLabel);
        panel.AddChild(row);
        ui.AddChild(panel);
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
        float coast = Mathf.SmoothStep(0.15f, 0.60f, Sample(_coast, w));
        if (_mapMode == 2) return Mathf.Lerp(0.0f, 0.45f, coast);
        return Mathf.Lerp(-0.22f, Sample(_terrain, w) * HeightScale + 0.6f, coast);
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
                pos[i] = new Vector3(p[i].X * S, HeightAt(p[i]) + 0.12f + 0.025f * (2 - kind), (p[i].Y + Top) * S);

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
                pos[i] = new Vector3(p[i].X * S, HeightAt(p[i]) + 0.09f, (p[i].Y + Top) * S);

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

    private void BuildCountryLabels(JsonElement root)
    {
        if (!root.TryGetProperty("labels", out var labelsEl)) return;

        var serifFont = new SystemFont
        {
            FontNames = new[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman", "Serif" },
            FontWeight = 700,
            MultichannelSignedDistanceField = true,
            MsdfPixelRange = 16,
            MsdfSize = 48,
            GenerateMipmaps = true
        };

        foreach (var l in labelsEl.EnumerateArray())
        {
            bool major = l.GetProperty("major").GetBoolean();
            if (!major) continue;

            string rawText = l.GetProperty("text").GetString() ?? "";
            float lx = l.GetProperty("x").GetSingle();
            float ly = l.GetProperty("y").GetSingle();
            var worldPt = new Vector2(lx, ly);

            string display = rawText;
            float yaw = 0f;
            int sz = 28;
            if (CountryLabelMeta.TryGetValue(rawText, out var meta))
            {
                display = meta.Display;
                yaw = meta.YawDeg;
                sz = meta.Size;
            }

            var lbl3d = new Label3D
            {
                Text = display,
                Font = serifFont,
                FontSize = sz * 2,
                PixelSize = 0.085f,
                OutlineSize = 6,
                Modulate = new Color(0.96f, 0.91f, 0.80f, 0.92f),
                OutlineModulate = new Color(0.10f, 0.075f, 0.05f, 0.88f),
                Position = new Vector3(lx * S, HeightAt(worldPt) + 1.8f, (ly + Top) * S),
                RotationDegrees = new Vector3(-90f, yaw, 0f),
                DoubleSided = false,
                RenderPriority = 10,
                AlphaCut = Label3D.AlphaCutMode.Disabled,
                Billboard = BaseMaterial3D.BillboardModeEnum.Disabled
            };
            AddChild(lbl3d);
            _countryLabels.Add(lbl3d);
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
            float lum = bg.R * 0.299f + bg.G * 0.587f + bg.B * 0.114f;
            bool dark = lum < 0.52f;
            var ink = dark ? new Color(0.96f, 0.92f, 0.83f, 0.96f) : new Color(0.12f, 0.09f, 0.06f, 0.94f);
            var halo = dark ? new Color(0.08f, 0.06f, 0.04f, 0.78f) : new Color(0.95f, 0.90f, 0.80f, 0.55f);

            var lbl3d = new Label3D
            {
                Text = isCap ? $"★ {city.ToUpper(TrCulture)}" : city,
                Font = isCap ? capFont : cityFont,
                FontSize = isCap ? 34 : 26,
                PixelSize = 0.048f,
                OutlineSize = isCap ? 5 : 4,
                Modulate = ink,
                OutlineModulate = halo,
                Position = new Vector3(wp.X * S, HeightAt(wp) + 1.05f, (wp.Y + Top) * S),
                RotationDegrees = new Vector3(-90f, 0f, 0f),
                DoubleSided = false,
                RenderPriority = 11,
                Visible = isCap
            };
            AddChild(lbl3d);
            _cityLabels.Add((lbl3d, isCap));
        }
    }

    public void UpdateCamera()
    {
        Distance = Mathf.Clamp(Distance, 32f, 820f);
        Focus.X = Mathf.Clamp(Focus.X, 15f, WorldW * S - 15f);
        Focus.Y = Mathf.Clamp(Focus.Y, 15f, (WorldH + Top) * S - 15f);

        float pitch = Mathf.DegToRad(Mathf.Lerp(46f, 82f, Mathf.SmoothStep(30f, 580f, Distance)));
        var target = new Vector3(Focus.X, 1.8f, Focus.Y);
        _cam.Position = target + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)) * Distance;
        _cam.Rotation = new Vector3(-pitch, 0, 0);
        _land.SetShaderParameter("cam_dist", Distance);

        float w = Mathf.Clamp(Distance * 0.00105f, 0.085f, 0.42f);
        float provAlpha = 0.72f * (1f - Mathf.SmoothStep(240f, 520f, Distance));
        _borderMats[2].SetShaderParameter("ink", new Color(0.11f, 0.075f, 0.045f, provAlpha));
        _borderMats[0].SetShaderParameter("width", w * 0.85f);
        _borderMats[1].SetShaderParameter("width", w * 1.48f);
        _borderMats[2].SetShaderParameter("width", w * 0.82f);

        if (_riverMat != null)
        {
            float rAlpha = 0.78f * (1f - Mathf.SmoothStep(320f, 650f, Distance));
            _riverMat.SetShaderParameter("ink", new Color(0.10f, 0.25f, 0.36f, rAlpha));
            _riverMat.SetShaderParameter("width", w * 0.72f);
        }

        // Ulke isimleri yaklasinca nazikce seffaflasir
        float cAlpha = Distance < 140f ? Mathf.Clamp((Distance - 65f) / 75f, 0.22f, 1.0f) : 1.0f;
        foreach (var l in _countryLabels)
            l.Modulate = new Color(0.96f, 0.91f, 0.80f, 0.92f * cAlpha);

        // Sehir/vilayet isimleri zoom LOD
        bool showCaps = Distance < 290f;
        bool showCities = Distance < 165f;
        foreach (var (lbl, isCap) in _cityLabels)
            lbl.Visible = isCap ? showCaps : showCities;

        UpdateStatusBar();
    }

    private void SetMapMode(int mode)
    {
        _mapMode = mode;
        _land.SetShaderParameter("map_mode", mode);
        _modeLabel.Text = mode switch
        {
            0 => "[1] ● Siyasi Hibrit   [2] Fiziki   [3] Kâğıt Atlas",
            1 => "[1] Siyasi Hibrit   [2] ● Fiziki   [3] Kâğıt Atlas",
            _ => "[1] Siyasi Hibrit   [2] Fiziki   [3] ● Kâğıt Atlas"
        };
    }

    private void UpdateStatusBar()
    {
        int active = _selectedId >= 2 ? _selectedId : _hoveredId;
        string name = active >= 2 && _names.TryGetValue(active, out var n) ? n : "Açık Deniz / Sahipsiz Bölge";
        string tag = active == _selectedId && _selectedId >= 2 ? "  [Seçili]" : "";
        _statusLabel.Text = $"{name}{tag}   |   Mesafe: {Distance:F0}   |   WASD / Sağ Tık / Tekerlek";
    }

    public override void _Process(double delta)
    {
        float speed = Distance * (Input.IsKeyPressed(Key.Shift) ? 1.8f : 0.85f) * (float)delta;
        var dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1;
        if (dir != Vector2.Zero) { Focus += dir.Normalized() * speed; UpdateCamera(); }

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
        }
        else if (e is InputEventMouseButton { Pressed: true } b)
        {
            if (b.ButtonIndex == MouseButton.WheelUp) { Distance *= 0.88f; UpdateCamera(); }
            else if (b.ButtonIndex == MouseButton.WheelDown) { Distance *= 1.14f; UpdateCamera(); }
            else if (b.ButtonIndex == MouseButton.Left)
            {
                _selectedId = _hoveredId;
                _land.SetShaderParameter("selected_id", _selectedId);
                UpdateStatusBar();
            }
        }
        else if (e is InputEventMouseMotion m && (m.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
        {
            Focus -= m.Relative * Distance * 0.00072f;
            UpdateCamera();
        }
    }
}
