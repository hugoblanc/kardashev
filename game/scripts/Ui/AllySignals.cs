using System.Collections.Generic;
using Godot;
using Kardashev.Client.Audio;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Ui;

/// <summary>
/// Signals to the allies: Alt + click on the ground or the minimap, or the signal button then a click, drops a
/// pulsing marker that the player and the allies see on the map and the minimap, with a sound. The marker travels as a
/// <see cref="CommandType.Signal"/> command, which the simulation ignores: the lockstep is the only channel every
/// machine shares. The local player's own marker shows at once, without waiting for the tick.
/// </summary>
public sealed partial class AllySignals : Control
{
    public readonly record struct Signal(int Theatre, Vector3 At, int Player, double Born);

    public const double Seconds = 6;
    /// <summary>One signal per player at a time on each map: a new one replaces the old one, so spam cannot pile up.</summary>
    private const double MinInterval = 0.4;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private TheatreViews _views = null!;
    private RtsCamera _camera = null!;
    private Minimap _minimap = null!;
    private int _player;
    private readonly List<Signal> _signals = new();
    private double _lastPlaced = -100;

    public System.Action<string>? Message { get; set; }
    /// <summary>The next left click drops a signal (set by the signal button or Alt + F).</summary>
    public bool Armed { get; private set; }
    public IReadOnlyList<Signal> Active => _signals;
    /// <summary>Signals received from the other machines (or the other seats of this one) since the start.</summary>
    public int Received { get; private set; }
    public event System.Action? ArmedChanged;

    public void Init(Simulation sim, MatchDriver driver, TheatreViews views, RtsCamera camera, Minimap minimap, int player)
    {
        (_sim, _driver, _views, _camera, _minimap, _player) = (sim, driver, views, camera, minimap, player);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        driver.TickExecuted += OnTick;
    }

    public override void _ExitTree()
    {
        if (_driver != null) _driver.TickExecuted -= OnTick;
        if (Armed) SetArmed(false);
    }

    public void SetArmed(bool on)
    {
        if (Armed == on) return;
        Armed = on;
        Input.SetDefaultCursorShape(on ? Input.CursorShape.Cross : Input.CursorShape.Arrow);
        if (on) Message?.Invoke("Signal : clic sur la carte ou la minicarte (Échap ou clic droit : annuler)");
        ArmedChanged?.Invoke();
    }

    private static double Now => Time.GetTicksMsec() / 1000.0;

    /// <summary>Drops a signal of the local player on the map shown, and sends it to the allies.</summary>
    public void Place(Vector3 at)
    {
        // Too soon after the last one: the click is ignored and the button stays armed for the next.
        if (Now - _lastPlaced < MinInterval) return;
        SetArmed(false);
        _lastPlaced = Now;
        at = OnMap(_views.Current, at);
        Add(new Signal(_views.Current, at, _player, Now));
        _driver.Submit(Command.Signal(_player, _views.Current, SimBridge.ToFix(at)));
    }

    private void OnTick(int tick, IReadOnlyList<Command> commands)
    {
        foreach (var c in commands)
        {
            if (c.Type != CommandType.Signal || c.Player == _player || c.Player < 0 || c.Player >= _sim.Players.Count) continue;
            if (_sim.AreEnemies(_player, c.Player) || c.DefIndex < 0 || c.DefIndex >= _sim.Theatres.Count) continue;
            Received++;
            Add(new Signal(c.DefIndex, OnMap(c.DefIndex, SimBridge.ToWorld(c.TargetPos)), c.Player, Now));
            string who = Texts.PlayerName(_sim, c.Player, _player);
            Message?.Invoke(c.DefIndex == _views.Current ? $"{who} : signal" : $"{who} : signal sur {_sim.Theatres[c.DefIndex].Def.Name}");
        }
    }

    private Vector3 OnMap(int theatre, Vector3 at)
    {
        var map = _sim.Theatres[theatre].Map;
        return new Vector3(Mathf.Clamp(at.X, 0, map.Width), 0, Mathf.Clamp(at.Z, 0, map.Height));
    }

    private void Add(Signal s)
    {
        _signals.RemoveAll(o => o.Player == s.Player && o.Theatre == s.Theatre);
        _signals.Add(s);
        if (AudioManager.Instance is { } audio) audio.Play(AudioCatalog.Get("signal_ally") != null ? "signal_ally" : "unit_ready");
    }

    public override void _Process(double delta)
    {
        double now = Now;
        _signals.RemoveAll(s => now - s.Born > Seconds);
        if (Armed && !IsVisibleInTree()) SetArmed(false);
        QueueRedraw();
    }

    /// <summary>
    /// Alt + left click, or a left click while armed: on the minimap, its point; on the open ground, the ground point.
    /// Over any other part of the interface the click goes on to it. Read before the interface, so the minimap
    /// does not start a camera drag and the ground does not start a box selection.
    /// </summary>
    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventKey { Pressed: true, Echo: false } k && Armed && k.Keycode == Key.Escape)
        {
            SetArmed(false);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (ev is not InputEventMouseButton { Pressed: true } mb) return;
        if (Armed && mb.ButtonIndex == MouseButton.Right)
        {
            SetArmed(false);
            GetViewport().SetInputAsHandled();
            return;
        }
        // Ctrl + Alt is AltGr on a Windows AZERTY keyboard: not a signal.
        if (mb.ButtonIndex != MouseButton.Left || !(Armed || mb.AltPressed && !mb.CtrlPressed)) return;
        var hovered = GetViewport().GuiGetHoveredControl();
        Vector3? at = hovered == _minimap ? _minimap.ToWorld(mb.Position - _minimap.GetGlobalRect().Position)
            : hovered == null ? _camera.GroundPoint(mb.Position) : null;
        if (at is not { } point) return;
        Place(point);
        GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        if (_sim == null) return;
        double now = Now;
        var cam = _camera.Camera;
        foreach (var s in _signals)
        {
            if (s.Theatre != _views.Current || cam.IsPositionBehind(s.At)) continue;
            float age = (float)(now - s.Born);
            float fade = Mathf.Clamp(((float)Seconds - age) / 1.2f, 0f, 1f);
            var color = MarkerColor(s.Player);
            // Rings that spread on the ground, drawn in perspective; a beam and a diamond above the spot.
            for (int ring = 0; ring < 2; ring++)
            {
                float t = (age * 0.8f + ring * 0.5f) % 1f;
                GroundRing(s.At, 0.6f + 3.4f * t, new Color(color, fade * (1f - t)), 3f);
            }
            GroundRing(s.At, 0.5f, new Color(color, fade), 2f);
            var foot = cam.UnprojectPosition(s.At);
            var head = cam.UnprojectPosition(s.At + new Vector3(0, 3.2f, 0));
            DrawLine(foot, head, new Color(color, 0.8f * fade), 3f, true);
            float bob = 4f * Mathf.Sin(age * 5f);
            Diamond(head + new Vector2(0, bob - 10), 11f, new Color(color, fade));
        }
    }

    /// <summary>The sender's colour as the minimap shows it: its seat colour, or green and yellow in the relations scheme.</summary>
    public Color MarkerColor(int player) =>
        player == _player ? MinimapFilter.Me : _minimap.Filter.Relations ? MinimapFilter.Ally : Palette.TeamColor(player).Lightened(0.25f);

    private void GroundRing(Vector3 at, float radius, Color color, float width)
    {
        var pts = new Vector2[33];
        for (int i = 0; i <= 32; i++)
        {
            float a = i * Mathf.Tau / 32;
            pts[i] = _camera.Camera.UnprojectPosition(at + new Vector3(Mathf.Cos(a) * radius, 0.05f, Mathf.Sin(a) * radius));
        }
        DrawPolyline(pts, color, width, true);
    }

    /// <summary>The marker head, also drawn on the minimap: a diamond with a dark outline.</summary>
    public static void Diamond(CanvasItem on, Vector2 c, float r, Color color)
    {
        Vector2[] outline = [c + new Vector2(0, -r - 2), c + new Vector2(r + 2, 0), c + new Vector2(0, r + 2), c + new Vector2(-r - 2, 0)];
        on.DrawColoredPolygon(outline, new Color(0, 0, 0, 0.7f * color.A));
        on.DrawColoredPolygon([c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0)], color);
        on.DrawColoredPolygon([c + new Vector2(0, -r * 0.45f), c + new Vector2(r * 0.45f, 0), c + new Vector2(0, r * 0.45f), c + new Vector2(-r * 0.45f, 0)], new Color(1, 1, 1, 0.85f * color.A));
    }

    private void Diamond(Vector2 c, float r, Color color) => Diamond(this, c, r, color);
}
