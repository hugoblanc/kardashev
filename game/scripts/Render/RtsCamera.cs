using System;
using Godot;

namespace Kardashev.Client.Render;

/// <summary>
/// Classic RTS camera: a ground focus point seen from a fixed 55° pitch. Pans with WASD/ZQSD
/// (physical keys, so both layouts work), arrows, screen edges and middle-button drag; the wheel zooms.
/// </summary>
public sealed partial class RtsCamera : Node3D
{
    public const float PitchDegrees = 55f;
    public float MinDistance { get; set; } = 11f;
    public float MaxDistance { get; set; } = 52f;
    public Camera3D Camera { get; private set; } = null!;
    public bool EdgeScroll { get; set; } = true;
    public bool KeyboardEnabled { get; set; } = true;
    /// <summary>Asked for each pan key (physical, logical): true means that key is busy with a command right now.</summary>
    public Func<Key, Key, bool>? IsKeyReserved { get; set; }
    public Vector2 MapSize { get; set; } = new(96, 96);
    /// <summary>Fraction of the camera distance: the bottom HUD hides about a quarter of the screen.</summary>
    public float HudCompensation { get; set; } = 0.09f;

    private float _distance = 26f;
    private float _targetDistance = 26f;
    private Vector3 _focus;
    private Vector3? _previousView;
    private bool _dragPan;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = 40f, Near = 0.5f, Far = 400f, Current = true };
        AddChild(Camera);
        ApplyTransform();
    }

    public Vector3 Focus => _focus;

    /// <summary>A camera jump from a shortcut: remembers where we were, for <see cref="BackToPreviousView"/>.</summary>
    public void JumpTo(Vector3 point)
    {
        if (_focus.DistanceTo(new Vector3(point.X, 0, point.Z)) > 2f) _previousView = _focus;
        LookAtPoint(point);
    }

    /// <summary>Back to the view before the last jump (and forth again on the next call).</summary>
    public bool BackToPreviousView()
    {
        if (_previousView is not { } back) return false;
        _previousView = _focus;
        LookAtPoint(back);
        return true;
    }

    public void LookAtPoint(Vector3 point)
    {
        _focus = new Vector3(point.X, 0, point.Z);
        Clamp();
        ApplyTransform();
    }

    public void SetZoom(float distance)
    {
        _targetDistance = _distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        ApplyTransform();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Middle } mid) _dragPan = mid.Pressed;
        else if (e is InputEventMouseMotion mm && _dragPan)
        {
            // Grab the ground: it follows the pointer.
            var from = GroundPoint(mm.Position - mm.Relative);
            var to = GroundPoint(mm.Position);
            if (from is { } a && to is { } b) LookAtPoint(_focus + (a - b));
        }
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) _targetDistance = Mathf.Max(MinDistance, _targetDistance * 0.88f);
            else if (mb.ButtonIndex == MouseButton.WheelDown) _targetDistance = Mathf.Min(MaxDistance, _targetDistance / 0.88f);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        // The release may happen over the HUD and never reach us.
        if (_dragPan && !Input.IsMouseButtonPressed(MouseButton.Middle)) _dragPan = false;
        var move = Vector2.Zero;
        if (KeyboardEnabled)
        {
            if (Held(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y -= 1;
            if (Held(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1;
            if (Held(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
            if (Held(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        }
        if (EdgeScroll && DisplayServer.WindowIsFocused())
        {
            var vp = GetViewport();
            var mouse = vp.GetMousePosition();
            var size = vp.GetVisibleRect().Size;
            const float edge = 6f;
            if (mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            {
                if (mouse.X < edge) move.X -= 1;
                if (mouse.X > size.X - edge) move.X += 1;
                if (mouse.Y < edge) move.Y -= 1;
                if (mouse.Y > size.Y - edge) move.Y += 1;
            }
        }
        if (move != Vector2.Zero)
        {
            float speed = _distance * 1.15f;
            _focus += new Vector3(move.X, 0, move.Y).Normalized() * speed * dt;
            Clamp();
        }
        _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-dt * 12f));
        ApplyTransform();
    }

    /// <summary>A pan key, by physical position (W on QWERTY = Z on AZERTY), unless it currently means a command.</summary>
    private bool Held(Key physical)
    {
        if (!Input.IsPhysicalKeyPressed(physical)) return false;
        var logical = DisplayServer.KeyboardGetKeycodeFromPhysical(physical);
        return IsKeyReserved == null || !IsKeyReserved(physical, logical);
    }

    private void Clamp()
    {
        _focus.X = Mathf.Clamp(_focus.X, 4f, MapSize.X - 4f);
        _focus.Z = Mathf.Clamp(_focus.Z, 6f, MapSize.Y + 2f);
    }

    private void ApplyTransform()
    {
        if (Camera == null) return;
        // Aim a little in front of the focus so it sits in the middle of the area left free by the HUD.
        Position = _focus + new Vector3(0, 0, _distance * HudCompensation);
        float pitch = Mathf.DegToRad(PitchDegrees);
        Camera.Position = new Vector3(0, Mathf.Sin(pitch) * _distance, Mathf.Cos(pitch) * _distance);
        Camera.RotationDegrees = new Vector3(-PitchDegrees, 0, 0);
    }

    /// <summary>Where a screen point hits the ground plane (y = 0).</summary>
    public Vector3? GroundPoint(Vector2 screen)
    {
        var from = Camera.ProjectRayOrigin(screen);
        var dir = Camera.ProjectRayNormal(screen);
        if (Mathf.Abs(dir.Y) < 1e-4f) return null;
        float t = -from.Y / dir.Y;
        return t < 0 ? null : from + dir * t;
    }
}
