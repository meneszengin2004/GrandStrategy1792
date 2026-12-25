using Godot;

namespace GrandStrategy.GodotClient;

public partial class MapCamera : Camera2D
{
    [Export] public float MinZoom = 0.22f;
    [Export] public float MaxZoom = 12.0f;
    [Export] public float ZoomStep = 0.18f;
    [Export] public float PanSpeed = 720.0f;

    private bool _dragging;
    private Vector2 _lastMouse;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
                ApplyZoom(1.0f + ZoomStep);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
                ApplyZoom(1.0f - ZoomStep);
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
            Position += dir.Normalized() * (PanSpeed / Zoom.X) * (float)delta;
    }

    private void ApplyZoom(float factor)
    {
        float next = Mathf.Clamp(Zoom.X * factor, MinZoom, MaxZoom);
        Zoom = new Vector2(next, next);
    }
}
