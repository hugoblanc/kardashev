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
    /// <summary>
    /// Width of the edge-scroll band on the physical screen: the same finger-width on a laptop, a 4K monitor
    /// or a small window, whatever the resolution and the Retina scale.
    /// </summary>
    public const float EdgeMillimetres = 15f;
    /// <summary>The band never takes more than this share of the shorter side of a small window.</summary>
    public const float EdgeMaxFraction = 0.1f;
    /// <summary>Speed at the inner border of the band; it climbs to full speed at the very edge.</summary>
    public const float EdgeMinSpeed = 0.3f;
    /// <summary>
    /// Band over buttons, tooltips and the minimap near the edge, in viewport pixels: they stay usable.
    /// Not in millimetres on purpose: in full screen the pointer stops on the last pixel, which is always inside it.
    /// </summary>
    public const float EdgeBandOverInterface = 5f;
    /// <summary>Set while the minimap is being dragged: the drag decides where the camera looks.</summary>
    public bool EdgeScrollSuspended { get; set; }
    /// <summary>Last pointer position seen in an input event, in viewport pixels (synthetic events of self-tests included).</summary>
    public Vector2 Pointer { get; private set; } = new(-1, -1);
    private bool _pointerInside = true;
    /// <summary>No mouse event yet: <see cref="Pointer"/> means nothing, and pinned on the edge it would scroll.</summary>
    private bool _pointerSeen;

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
    public float Distance => _distance;

    /// <summary>
    /// Everything that belongs to one map: its size, zoom range, far plane, HUD compensation and where the camera
    /// looked. A match keeps one per theatre and swaps them when the player switches maps.
    /// </summary>
    public sealed record ViewState(Vector2 MapSize, float MinDistance, float MaxDistance, float Far, float HudCompensation, Vector3 Focus, float Distance, Vector3? Previous);

    public ViewState SaveView() => new(MapSize, MinDistance, MaxDistance, Camera.Far, HudCompensation, _focus, _targetDistance, _previousView);

    public void RestoreView(ViewState v)
    {
        (MapSize, MinDistance, MaxDistance, HudCompensation, _previousView) = (v.MapSize, v.MinDistance, v.MaxDistance, v.HudCompensation, v.Previous);
        Camera.Far = v.Far;
        _dragPan = false;
        _focus = new Vector3(v.Focus.X, 0, v.Focus.Z);
        Clamp();
        SetZoom(v.Distance);
    }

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
            _pointerSeen = true;
        }
    }

    public override void _Notification(int what)
    {
        // Out of the window, the pointer is read from the screen instead (see OutsidePointer).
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

    /// <summary>
    /// Edge band in viewport pixels for a band of <paramref name="millimetres"/> on the physical screen:
    /// <paramref name="window"/> is the window size in physical pixels, <paramref name="dpi"/> the screen density.
    /// </summary>
    public static float EdgeBand(Vector2 viewport, Vector2 window, float dpi, float millimetres)
    {
        float physical = millimetres * dpi / 25.4f;
        float viewportPerPixel = window.X > 0 ? viewport.X / window.X : 1f;
        return Mathf.Clamp(physical * viewportPerPixel, 6f, Mathf.Min(viewport.X, viewport.Y) * EdgeMaxFraction);
    }

    /// <summary>Physical density of the window's screen; 96 dpi times the system scale if the system does not say.</summary>
    public static float ScreenDpi(int screen)
    {
        int dpi = DisplayServer.ScreenGetDpi(screen);
        return dpi is >= 60 and <= 800 ? dpi : 96f * DisplayServer.ScreenGetScale(screen);
    }

    private int _dpiScreen = -1;
    private float _dpi = 96f;

    /// <summary>The density only changes when the window moves to another screen: asked again then only.</summary>
    private float CurrentDpi()
    {
        int screen = DisplayServer.WindowGetCurrentScreen();
        if (screen != _dpiScreen) (_dpiScreen, _dpi) = (screen, ScreenDpi(screen));
        return _dpi;
    }

    /// <summary>
    /// A pointer that left the window (second monitor, window smaller than the screen) seen from the viewport:
    /// pinned on the edge it went past, so the map keeps scrolling that way. Null while it is over the window.
    /// </summary>
    public static Vector2? OutsidePointer(Vector2 mouse, Vector2 windowPosition, Vector2 windowSize, Vector2 viewport)
    {
        if (windowSize.X <= 0 || windowSize.Y <= 0) return null;
        var local = (mouse - windowPosition) * viewport / windowSize;
        if (local.X >= 0 && local.Y >= 0 && local.X < viewport.X && local.Y < viewport.Y) return null;
        return local.Clamp(Vector2.Zero, viewport);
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
        if (move != Vector2.Zero) move = move.Normalized();
        if (EdgeScroll && !_dragPan && !EdgeScrollSuspended && DisplayServer.WindowIsFocused())
            move = (move + EdgeMove()).LimitLength(1f);
        if (move != Vector2.Zero)
        {
            float speed = _distance * 1.15f * ScrollSpeed;
            _focus += new Vector3(move.X, 0, move.Y) * speed * dt;
            Clamp();
        }
        _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-dt * 12f));
        ApplyTransform();
    }

    /// <summary>Pan from the pointer near or past an edge of the window, the band sized on the physical screen.</summary>
    private Vector2 EdgeMove()
    {
        var vp = GetViewport();
        var screen = vp.GetVisibleRect().Size;
        var window = (Vector2)DisplayServer.WindowGetSize();
        float dpi = CurrentDpi();
        if (!_pointerInside)
        {
            // Past the edge of the window: full speed that way, as long as the window keeps the focus.
            var outside = OutsidePointer(DisplayServer.MouseGetPosition(), DisplayServer.WindowGetPosition(), window, screen);
            return outside is { } p ? EdgeScrollVector(p, screen, EdgeBand(screen, window, dpi, EdgeMillimetres)) : Vector2.Zero;
        }
        if (!_pointerSeen) return Vector2.Zero;
        var hovered = vp.GuiGetHoveredControl();
        float band = IsPreciseControl(hovered) ? EdgeBandOverInterface : EdgeBand(screen, window, dpi, EdgeMillimetres);
        // A box selection dragged past the edge keeps receiving motion events outside the viewport: pin it on the edge.
        return EdgeScrollVector(Pointer.Clamp(Vector2.Zero, screen), screen, band);
    }

    /// <summary>
    /// A control aimed at precisely (button, tooltip, minimap, a value of the top bar with the help cursor):
    /// there the band shrinks; over a plain panel it stays full.
    /// </summary>
    private static bool IsPreciseControl(Control? c)
    {
        for (; c != null; c = c.GetParent() as Control)
            if (c is BaseButton || c.TooltipText.Length > 0 || c.MouseDefaultCursorShape == Control.CursorShape.Help) return true;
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
