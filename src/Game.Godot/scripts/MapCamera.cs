using Godot;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Harita kamerası: fare imlecine odaklı zoom (zoom-to-cursor),
/// 8000x5000 dünya sınırlarına kenetlenme ve akıcı kaydırma.
/// </summary>
public partial class MapCamera : Camera2D
{
    [Export] public float MinZoom = 0.20f;
    [Export] public float MaxZoom = 12.0f;
    [Export] public float ZoomStep = 0.16f;
    [Export] public float PanSpeed = 760.0f;

    [Export] public Rect2 WorldBounds = new(0f, -160f, 8000f, 5160f);

    private bool _dragging;
    private Vector2 _lastMouse;

    public override void _Ready()
    {
        ClampToBounds();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
                ApplyZoomAtScreenPoint(1.0f + ZoomStep, mb.Position);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
                ApplyZoomAtScreenPoint(1.0f / (1.0f + ZoomStep), mb.Position);
            else if (mb.ButtonIndex is MouseButton.Middle or MouseButton.Right)
            {
                _dragging = mb.Pressed;
                _lastMouse = mb.Position;
            }
        }
        else if (@event is InputEventMouseMotion mm && _dragging)
        {
            Position += (_lastMouse - mm.Position) / Zoom.X;
            _lastMouse = mm.Position;
            ClampToBounds();
        }
    }

    public override void _Process(double delta)
    {
        Vector2 dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1;

        if (dir != Vector2.Zero)
        {
            float speedMul = Input.IsKeyPressed(Key.Shift) ? 1.85f : 1.0f;
            Position += dir.Normalized() * ((PanSpeed * speedMul) / Zoom.X) * (float)delta;
            ClampToBounds();
        }
    }

    public void SetWorldBounds(float width, float height, float topMargin = 160f)
    {
        WorldBounds = new Rect2(0f, -topMargin, width, height + topMargin);
        ClampToBounds();
    }

    private void ApplyZoomAtScreenPoint(float factor, Vector2 screenPos)
    {
        Vector2 vpSize = GetViewportRect().Size;
        Vector2 offsetFromCenter = screenPos - vpSize * 0.5f;

        Vector2 worldBefore = Position + offsetFromCenter / Zoom;
        float minFitZoom = Mathf.Max(MinZoom, Mathf.Min(vpSize.X / WorldBounds.Size.X, vpSize.Y / WorldBounds.Size.Y));
        float next = Mathf.Clamp(Zoom.X * factor, minFitZoom, MaxZoom);

        if (Mathf.IsEqualApprox(next, Zoom.X))
            return;

        Zoom = new Vector2(next, next);
        Position = worldBefore - offsetFromCenter / Zoom;
        ClampToBounds();
    }

    public void ClampToBounds()
    {
        Vector2 vpSize = GetViewportRect().Size;
        if (vpSize.X <= 0f || vpSize.Y <= 0f || Zoom.X <= 0f)
            return;

        Vector2 halfView = (vpSize * 0.5f) / Zoom;

        float minX = WorldBounds.Position.X + halfView.X;
        float maxX = WorldBounds.End.X - halfView.X;
        float minY = WorldBounds.Position.Y + halfView.Y;
        float maxY = WorldBounds.End.Y - halfView.Y;

        float cx = minX <= maxX ? Mathf.Clamp(Position.X, minX, maxX) : WorldBounds.GetCenter().X;
        float cy = minY <= maxY ? Mathf.Clamp(Position.Y, minY, maxY) : WorldBounds.GetCenter().Y;

        Position = new Vector2(cx, cy);
    }
}
