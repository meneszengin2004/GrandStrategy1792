using Godot;

namespace GrandStrategy.GodotClient;

/// <summary>
/// Grand Strategy 1792 — Faz 2 Yatay Sarmalı (Infinite Horizontal Wrapping) Harita Kamerası:
/// - 180° Pasifik sınırında kesintisiz sonsuz yatay dönüş (PosMod).
/// - Dikey sınır kilidi, fare imlecine odaklı zoom, WASD / Ok tuşları, sağ/orta tık sürükleme.
/// - Bilgi panelindeki "Ülkeye Odaklan" butonu için yumuşak FocusOn geçişi.
/// </summary>
public partial class MapCamera : Camera2D
{
    [Export] public float PanSpeed = 950f;
    [Export] public float ZoomStep = 1.16f;
    [Export] public float MinZoomLimit = 0.24f;
    [Export] public float MaxZoomLimit = 10.0f;

    private float _worldW = 8000f;
    private float _worldH = 5000f;
    private float _topMargin = 280f;

    private bool _dragging;
    private bool _focusing;
    private Vector2 _focusTargetPos;
    private float _focusTargetZoom = -1f;

    public void SetWorldBounds(float worldW, float worldH, float topMargin)
    {
        _worldW = Mathf.Max(worldW, 100f);
        _worldH = Mathf.Max(worldH, 100f);
        _topMargin = Mathf.Max(topMargin, 0f);
        ClampToBounds();
    }

    /// <summary>
    /// En kısa sarmalı yatay yoldan hedef dünya noktasına yumuşakça odaklanır.
    /// </summary>
    public void FocusOn(Vector2 targetWorldPos, float targetZoom = -1f)
    {
        _focusTargetPos = new Vector2(Mathf.PosMod(targetWorldPos.X, _worldW), targetWorldPos.Y);
        _focusTargetZoom = targetZoom > 0f ? Mathf.Clamp(targetZoom, ComputeMinZoom(), MaxZoomLimit) : -1f;
        _focusing = true;
    }

    private float ComputeMinZoom()
    {
        Vector2 vp = GetViewportRect().Size;
        if (vp.X <= 1f || vp.Y <= 1f)
            return MinZoomLimit;

        float totalH = _worldH + _topMargin;
        float minZoomY = vp.Y / totalH;
        // 3x yatay ayna ([-W, 2W]) sınırları içinde kalması için görünür genişlik <= 1.35 * _worldW
        float minZoomX = vp.X / (_worldW * 1.35f);
        return Mathf.Max(MinZoomLimit, Mathf.Max(minZoomY, minZoomX));
    }

    public void ClampToBounds()
    {
        float minZ = ComputeMinZoom();
        float z = Mathf.Clamp(Zoom.X, minZ, MaxZoomLimit);
        if (!Mathf.IsEqualApprox(z, Zoom.X, 0.0001f))
            Zoom = new Vector2(z, z);

        // Yatayda 180° Pasifik boyunca sonsuz kesintisiz sarmalama!
        float x = Mathf.PosMod(Position.X, _worldW);

        // Dikeyde harita üst/alt sınırlarını koru
        Vector2 vp = GetViewportRect().Size;
        float halfH = (vp.Y * 0.5f) / Mathf.Max(z, 0.1f);
        float minY = -_topMargin + halfH;
        float maxY = _worldH - halfH;
        float y = minY <= maxY
            ? Mathf.Clamp(Position.Y, minY, maxY)
            : (-_topMargin + _worldH) * 0.5f;

        Position = new Vector2(x, y);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        Vector2 dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))    dir.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))  dir.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))  dir.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1f;

        if (dir.LengthSquared() > 0f)
        {
            _focusing = false;
            Position += dir.Normalized() * (PanSpeed / Mathf.Max(Zoom.X, 0.25f)) * dt;
            ClampToBounds();
            return;
        }

        if (_focusing)
        {
            float t = 1f - Mathf.Exp(-8.5f * dt);
            float dx = _focusTargetPos.X - Position.X;
            if (dx > _worldW * 0.5f) dx -= _worldW;
            else if (dx < -_worldW * 0.5f) dx += _worldW;

            float dy = _focusTargetPos.Y - Position.Y;
            Position += new Vector2(dx * t, dy * t);

            bool zoomDone = true;
            if (_focusTargetZoom > 0f)
            {
                float nz = Mathf.Lerp(Zoom.X, _focusTargetZoom, t);
                Zoom = new Vector2(nz, nz);
                zoomDone = Mathf.Abs(nz - _focusTargetZoom) < 0.01f;
            }

            ClampToBounds();

            if (Mathf.Abs(dx) < 2.0f && Mathf.Abs(dy) < 2.0f && zoomDone)
                _focusing = false;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Middle)
            {
                _dragging = mb.Pressed;
                if (mb.Pressed) _focusing = false;
                return;
            }

            if (mb.Pressed && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
            {
                // Fare UI panelinin üstündeyse harita zoom yapmasın
                if (GetViewport().GuiGetHoveredControl() != null)
                    return;

                _focusing = false;
                float oldZoom = Zoom.X;
                float factor = mb.ButtonIndex == MouseButton.WheelUp ? ZoomStep : (1f / ZoomStep);
                float newZoom = Mathf.Clamp(oldZoom * factor, ComputeMinZoom(), MaxZoomLimit);

                if (!Mathf.IsEqualApprox(oldZoom, newZoom, 0.0001f))
                {
                    Vector2 vpCenter = GetViewportRect().Size * 0.5f;
                    Vector2 mouseOffset = GetViewport().GetMousePosition() - vpCenter;
                    Zoom = new Vector2(newZoom, newZoom);
                    Position += mouseOffset * (1f / oldZoom - 1f / newZoom);
                    ClampToBounds();
                }
            }
        }
        else if (@event is InputEventMouseMotion mm && _dragging)
        {
            _focusing = false;
            Position -= mm.Relative / Mathf.Max(Zoom.X, 0.1f);
            ClampToBounds();
        }
    }
}
