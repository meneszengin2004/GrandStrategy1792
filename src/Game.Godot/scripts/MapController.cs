using Godot;
using System.Collections.Generic;
using System.Text.Json;

namespace GrandStrategy.GodotClient;

public partial class MapController : Node2D
{
    private Sprite2D _mapSprite = null!;
    private ShaderMaterial _mapMaterial = null!;
    private Image _idImage = null!;
    private Camera2D _camera = null!;
    private Label _statusLabel = null!;
    private Node2D _labelsRoot = null!;

    private readonly Dictionary<int, string> _polityNames = new();
    private readonly List<Label> _minorLabels = new();

    private double _elapsed;
    private int _selectedProvId = -1;

    public override void _Ready()
    {
        _mapSprite = GetNode<Sprite2D>("MapSprite");
        _mapMaterial = (ShaderMaterial)_mapSprite.Material;
        _camera = GetNode<Camera2D>("MapCamera");
        _statusLabel = GetNode<Label>("HUD/InfoPanel/StatusLabel");
        _labelsRoot = GetNode<Node2D>("MapLabels");

        foreach (Node child in _labelsRoot.GetChildren())
            child.QueueFree();

        var idTex = GD.Load<Texture2D>("res://assets/map/province_id_map.png");
        _idImage = idTex.GetImage();

        _mapSprite.Texture = idTex;
        _mapMaterial.SetShaderParameter("province_id_map", idTex);
        _mapMaterial.SetShaderParameter("country_lookup", GD.Load<Texture2D>("res://assets/map/country_lookup.png"));
        _mapMaterial.SetShaderParameter("map_fx_aa", GD.Load<Texture2D>("res://assets/map/map_fx_aa.png"));
        _mapMaterial.SetShaderParameter("relief_map", GD.Load<Texture2D>("res://assets/map/relief_map.png"));

        // Kamerayı Avrupa / Akdeniz / Osmanlı merkezine odakla
        _camera.Position = new Vector2(_idImage.GetWidth() * 0.56f, _idImage.GetHeight() * 0.34f);
        _camera.Zoom = new Vector2(0.95f, 0.95f);

        LoadMetadata();
    }

    private void LoadMetadata()
    {
        const string jsonPath = "res://assets/map/provinces_1792.json";
        if (!Godot.FileAccess.FileExists(jsonPath))
            return;

        string json = Godot.FileAccess.GetFileAsString(jsonPath);
        using var doc = JsonDocument.Parse(json);

        foreach (var p in doc.RootElement.GetProperty("provinces").EnumerateArray())
            _polityNames[p.GetProperty("id").GetInt32()] = p.GetProperty("name").GetString() ?? "";

        float w = _idImage.GetWidth();
        float h = _idImage.GetHeight();

        var serifFont = new SystemFont
        {
            FontNames = new[] { "Georgia", "Times New Roman", "Palatino Linotype", "Serif" },
            FontWeight = 700
        };

        foreach (var l in doc.RootElement.GetProperty("labels").EnumerateArray())
        {
            string text = l.GetProperty("text").GetString() ?? "";
            bool isMajor = l.GetProperty("isMajor").GetBoolean();
            float uvx = l.GetProperty("uvX").GetSingle();
            float uvy = l.GetProperty("uvY").GetSingle();
            int fsize = l.GetProperty("fontSize").GetInt32();

            var lbl = new Label
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            lbl.AddThemeFontOverride("font", serifFont);
            lbl.AddThemeFontSizeOverride("font_size", fsize);
            lbl.AddThemeColorOverride("font_color", isMajor ? new Color("f7efe0") : new Color("ebe1cf"));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.07f, 0.06f, 0.92f));
            lbl.AddThemeConstantOverride("outline_size", isMajor ? 5 : 3);

            lbl.ResetSize();
            Vector2 half = lbl.GetMinimumSize() * 0.5f;
            lbl.Position = new Vector2(uvx * w - half.X, uvy * h - half.Y);

            _labelsRoot.AddChild(lbl);
            if (!isMajor) _minorLabels.Add(lbl);
        }
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _mapMaterial.SetShaderParameter("time_sec", (float)_elapsed);

        bool showMinor = _camera.Zoom.X >= 1.25f;
        foreach (var lbl in _minorLabels)
            lbl.Visible = showMinor;

        UpdateHoverPick();
    }

    private void UpdateHoverPick()
    {
        Vector2 local = _mapSprite.ToLocal(GetGlobalMousePosition());
        int px = Mathf.FloorToInt(local.X);
        int py = Mathf.FloorToInt(local.Y);

        if (px < 0 || py < 0 || px >= _idImage.GetWidth() || py >= _idImage.GetHeight())
            return;

        Color c = _idImage.GetPixel(px, py);
        int land = c.B > 0.5f ? 1 : 0;
        int provId = Mathf.RoundToInt(c.R * 255.0f) + Mathf.RoundToInt(c.G * 255.0f) * 256;

        _mapMaterial.SetShaderParameter("hovered_prov_id", land == 1 ? provId : -1);

        if (land == 1 && _polityNames.TryGetValue(provId, out string? pname))
            _statusLabel.Text = $"{pname}  |  Zoom: {_camera.Zoom.X:F2}x";
        else
            _statusLabel.Text = $"Acik Deniz / Okyanus  |  Zoom: {_camera.Zoom.X:F2}x  |  Kaydir: WASD / Sag Tik";
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            Vector2 local = _mapSprite.ToLocal(GetGlobalMousePosition());
            int px = Mathf.FloorToInt(local.X);
            int py = Mathf.FloorToInt(local.Y);
            if (px < 0 || py < 0 || px >= _idImage.GetWidth() || py >= _idImage.GetHeight())
                return;

            Color c = _idImage.GetPixel(px, py);
            if (c.B > 0.5f)
            {
                _selectedProvId = Mathf.RoundToInt(c.R * 255.0f) + Mathf.RoundToInt(c.G * 255.0f) * 256;
                _mapMaterial.SetShaderParameter("selected_prov_id", _selectedProvId);
            }
        }
    }
}
