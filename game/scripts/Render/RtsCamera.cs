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
    /// <summary>Pan speed multiplier, from the player's settings.</summary>
    public float ScrollSpeed { get; set; } = 1f;
    public bool KeyboardEnabled { get; set; } = true;
    /// <summary>Asked for each pan key (physical, logical): true means that key is busy with a command right now.</summary>
    public Func<Key, Key, bool>? IsKeyReserved { get; set; }
    public Vector2 MapSize { get; set; } = new(96, 96);
    /// <summary>Fraction of the camera distance: the bottom HUD hides about a quarter of the screen.</summary>
    public float HudCompensation { get; set; } = 0.09f;
    /// <summary>Width of the edge-scroll band, as a fraction of the shorter side of the screen.</summary>
    public const float EdgeFraction = 0.028f;
    /// <summary>Speed at the inner border of the band; it climbs to full speed at the very edge.</summary>
    public const float EdgeMinSpeed = 0.3f;
    /// <summary>Band over buttons, tooltips and the minimap near the edge: they stay usable.</summary>
    public const float EdgeBandOverInterface = 5f;
    /// <summary>Set while the minimap is being dragged: the drag decides where the camera looks.</summary>
    public bool EdgeScrollSuspended { get; set; }
    /// <summary>Last pointer position seen in an input event, in viewport pixels (synthetic events of self-tests included).</summary>
    public Vector2 Pointer { get; private set; } = new(-1, -1);
    private bool _pointerInside = true;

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

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouse m)
        {
            Pointer = m.Position;
            _pointerInside = true;
        }
    }

    public override void _Notification(int what)
    {
        // In a window, leaving it must not keep the map scrolling from the last edge position.
        if (what == NotificationWMMouseExit) _pointerInside = false;
        else if (what == NotificationWMMouseEnter) _pointerInside = true;
    }

    /// <summary>
    /// Pan direction from the pointer: each axis is 0 outside the edge band, then grows from
    /// <see cref="EdgeMinSpeed"/> at its inner border to 1 at the edge of the screen.
    /// </summary>
    public static Vector2 EdgeScrollVector(Vector2 pointer, Vector2 screen, float band)
    {
        if (pointer.X < 0 || pointer.Y < 0 || pointer.X > screen.X || pointer.Y > screen.Y) return Vector2.Zero;
        static float Ramp(float distance, float band) =>
            distance >= band ? 0f : Mathf.Lerp(1f, EdgeMinSpeed, Mathf.Clamp(distance / band, 0f, 1f));
        return new Vector2(Ramp(screen.X - pointer.X, band) - Ramp(pointer.X, band), Ramp(screen.Y - pointer.Y, band) - Ramp(pointer.Y, band));
    }

    /// <summary>Edge-scroll band in viewport pixels (about 25 px on a 1600 x 900 canvas, whatever the window size).</summary>
    public static float EdgeBand(Vector2 screen) => Mathf.Max(14f, Mathf.Min(screen.X, screen.Y) * EdgeFraction);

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
        if (move != Vector2.Zero) move = move.Normalized();
        if (EdgeScroll && _pointerInside && !_dragPan && !EdgeScrollSuspended && DisplayServer.WindowIsFocused())
        {
            var vp = GetViewport();
            var screen = vp.GetVisibleRect().Size;
            float band = IsPreciseControl(vp.GuiGetHoveredControl()) ? EdgeBandOverInterface : EdgeBand(screen);
            move = (move + EdgeScrollVector(Pointer, screen, band)).LimitLength(1f);
        }
        if (move != Vector2.Zero)
        {
            float speed = _distance * 1.15f * ScrollSpeed;
            _focus += new Vector3(move.X, 0, move.Y) * speed * dt;
            Clamp();
        }
        _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-dt * 12f));
        ApplyTransform();
    }

    /// <summary>A control aimed at precisely (button, tooltip, minimap): there the band shrinks; over a plain panel it stays full.</summary>
    private static bool IsPreciseControl(Control? c)
    {
        for (; c != null; c = c.GetParent() as Control)
            if (c is BaseButton || c.TooltipText.Length > 0) return true;
        return false;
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
