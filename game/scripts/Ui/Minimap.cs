using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// Whole-map view of the map shown: terrain, fog, debris fields and their counter (orbit), entities in team colours,
/// camera footprint, alert pings and allied signals. <see cref="Filter"/> picks which entities show (all, military,
/// economy, terrain only) and their colours (seat colours or me, allies, enemies); <see cref="MinimapBar"/> sets it.
/// Left click or drag moves the camera; right click orders the selection there (Shift queues).
/// Square, like the view: the camera looks straight north (<see cref="RtsCamera"/>, no yaw), so the map's grid is the
/// screen's and a diamond would only tilt what the player sees.
/// </summary>
public sealed partial class Minimap : Control
{
    private Simulation _sim = null!;
    private TheatreViews _views = null!;
    private WorldView _world => _views.View;
    private RtsCamera _camera = null!;
    private int _player;
    /// <summary>Terrain picture of each map, drawn once.</summary>
    private readonly System.Collections.Generic.Dictionary<int, ImageTexture> _terrains = new();
    private ImageTexture _terrain => _terrains.TryGetValue(_views.Current, out var t) ? t : _terrains[_views.Current] = ImageTexture.CreateFromImage(_world.MinimapImage());
    private Kardashev.Sim.World.Map Map => _world.Map;
    private bool _dragging;
    private readonly System.Collections.Generic.List<(Vector3 At, int Theatre, double Born)> _pings = new();
    private const double PingSeconds = 4;

    public System.Action<Vector3, bool>? RightClickOrder { get; set; }
    public int ActivePings => _pings.Count;
    public MinimapFilter Filter { get; private set; } = null!;
    public AllySignals? Signals { get; set; }
    /// <summary>Entities drawn on the last frame, and how many of them have each role (for the self-test).</summary>
    public (int Drawn, int Military, int Economy) LastDrawn { get; private set; }
    private (int Drawn, int Military, int Economy) _counting;

    /// <summary>Pulsing red rings on the minimap where something happened, on the map shown.</summary>
    public void Ping(Vector3 at) => _pings.Add((at, _views.Current, Time.GetTicksMsec() / 1000.0));

    public void Init(Simulation sim, TheatreViews views, RtsCamera camera, int player)
    {
        _sim = sim;
        _views = views;
        _camera = camera;
        _player = player;
        Filter = new MinimapFilter(sim);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        TooltipText = "Minicarte : clic ou glisser pour déplacer la vue, clic droit pour un ordre\nAlt + clic : signal aux alliés";
    }

    public override void _Process(double delta)
    {
        // A release outside the window never reaches us.
        if (_dragging && !Input.IsMouseButtonPressed(MouseButton.Left)) SetDragging(false);
        QueueRedraw();
    }

    public bool Dragging => _dragging;

    public override void _ExitTree()
    {
        if (_dragging) SetDragging(false);
    }

    private void SetDragging(bool on)
    {
        _dragging = on;
        _camera.EdgeScrollSuspended = on;
    }

    private float MiniScale => Mathf.Min(Size.X / Map.Width, Size.Y / Map.Height);
    /// <summary>A map that is not square sits in the middle of the square.</summary>
    private Vector2 Offset => (Size - new Vector2(Map.Width, Map.Height) * MiniScale) / 2;
    private Vector2 ToMini(float x, float z) => Offset + new Vector2(x, z) * MiniScale;
    /// <summary>The ground point under a point of this control, on the map shown.</summary>
    public Vector3 ToWorld(Vector2 local)
    {
        var w = ((local - Offset) / MiniScale).Clamp(Vector2.Zero, new Vector2(Map.Width, Map.Height));
        return new Vector3(w.X, 0, w.Y);
    }

    public override void _Draw()
    {
        if (_sim == null) return;
        var full = new Rect2(Offset, new Vector2(Map.Width, Map.Height) * MiniScale);
        DrawTextureRect(_terrain, full, false);
        DrawFogShade();
        if (Filter.Mode is MinimapMode.All or MinimapMode.Terrain) DrawDebris();

        _counting = default;
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || !_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible) continue;
            DrawEntity(v);
        }
        foreach (var v in _world.Remembered) DrawEntity(v);
        LastDrawn = _counting;
        DrawObjectives();
        DrawPings();
        DrawSignals();
        DrawDisasterZones();
        DrawCameraFootprint();
        DrawFrame(full);
        DrawDebrisCounter();
    }

    public static readonly Color DebrisColor = new(1f, 0.55f, 0.25f);

    /// <summary>Debris fields of the map shown that the player has seen: orange haze, stronger where denser.</summary>
    private void DrawDebris()
    {
        foreach (var d in _sim.Debris)
        {
            if (d.Theatre != _views.Current || d.ExpiresTick <= _sim.Tick || _world.Debris?.Seen(d.Id) != true) continue;
            var c = ToMini(SimBridge.ToFloat(d.Position.X), SimBridge.ToFloat(d.Position.Y));
            float r = Mathf.Max(2f, SimBridge.ToFloat(d.RadiusAt(_sim.Tick)) * MiniScale);
            float density = Mathf.Clamp((float)d.MassAt(_sim.Tick) / _sim.Content.DebrisFieldMaxMass, 0.2f, 1f);
            DrawCircle(c, r, new Color(DebrisColor, 0.25f + 0.35f * density));
        }
    }

    /// <summary>The map's debris counter (0 to 100), on a map that keeps debris: the design's gauge of the orbit's state.</summary>
    private void DrawDebrisCounter()
    {
        if (!_sim.Theatres[_views.Current].Def.LeavesDebris) return;
        int counter = _sim.DebrisCounter(_views.Current);
        string text = $"Débris {counter}/{_sim.Content.DebrisCounterMax}";
        const int size = 13;
        var at = new Vector2(4, Size.Y - 6);
        var width = UiTheme.Font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        DrawRect(new Rect2(at.X - 2, at.Y - size - 1, width + 4, size + 5), new Color(0, 0, 0, 0.6f));
        DrawString(UiTheme.Font, at, text, HorizontalAlignment.Left, -1, size, counter > 0 ? DebrisColor : UiTheme.TextDim);
    }

    private void DrawEntity(EntityVisual v)
    {
        var role = Filter.RoleOf(v.Kind, v.Key);
        if (!MinimapFilter.Shows(Filter.Mode, role)) return;
        _counting = (_counting.Drawn + 1, _counting.Military + ((role & MinimapFilter.Role.Military) != 0 ? 1 : 0),
            _counting.Economy + ((role & MinimapFilter.Role.Economy) != 0 ? 1 : 0));
        var p = ToMini(v.Root.Position.X, v.Root.Position.Z);
        switch (v.Kind)
        {
            case EntityKind.ResourceNode:
                var c = v.Forest ? new Color(0.12f, 0.3f, 0.14f) : new Color(0.95f, 0.65f, 0.25f);
                DrawRect(new Rect2(p - Vector2.One * MiniScale * 0.5f, Vector2.One * MiniScale), c);
                break;
            case EntityKind.Building:
                float s = v.Footprint * MiniScale;
                var r = new Rect2(p - Vector2.One * s / 2, Vector2.One * s);
                DrawRect(r.Grow(1), new Color(0, 0, 0, 0.8f));
                DrawRect(r, Filter.ColorOf(v.Owner, _player).Lightened(0.1f));
                break;
            default:
                float u = Mathf.Max(2.5f, MiniScale * 1.1f);
                DrawRect(new Rect2(p - Vector2.One * u / 2, Vector2.One * u), Filter.ColorOf(v.Owner, _player).Lightened(0.35f));
                break;
        }
    }

    /// <summary>
    /// The neutral objectives the player has explored (M18), in the colour of their holder as last seen: a diamond for the
    /// Gisement, a ringed dot for the Antenne relais, a square for the Dépôt (hollow once searched).
    /// </summary>
    private void DrawObjectives()
    {
        if (_world.Objectives is not { } view) return;
        var outline = new Color(0.02f, 0.03f, 0.04f, 0.9f);
        float s = Mathf.Max(3.5f, MiniScale * 2.2f);
        foreach (var o in _sim.Objectives)
        {
            var seen = view.SeenOf(o.Index);
            if (!seen.Explored) continue;
            var c = ToMini(SimBridge.ToFloat(o.Centre.X), SimBridge.ToFloat(o.Centre.Y));
            var color = Kardashev.Client.Render.ObjectiveView.HolderColor(seen.Holder);
            switch (o.Kind)
            {
                case Kardashev.Sim.Content.ObjectiveKind.Deposit:
                    Vector2[] diamond = [c + new Vector2(0, -s), c + new Vector2(s, 0), c + new Vector2(0, s), c + new Vector2(-s, 0)];
                    DrawColoredPolygon(diamond, color);
                    DrawPolyline([.. diamond, diamond[0]], outline, 1.2f);
                    break;
                case Kardashev.Sim.Content.ObjectiveKind.Relay:
                    DrawCircle(c, s * 0.55f, color);
                    DrawArc(c, s, 0, Mathf.Tau, 20, outline, 2.4f);
                    DrawArc(c, s, 0, Mathf.Tau, 20, color, 1.2f);
                    break;
                default:
                    var r = new Rect2(c - Vector2.One * s * 0.8f, Vector2.One * s * 1.6f);
                    DrawRect(r.Grow(1), outline);
                    if (seen.Emptied) { DrawRect(r, outline); DrawRect(r, color, false, 1.5f); }
                    else DrawRect(r, color);
                    break;
            }
        }
    }

    private void DrawPings()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        _pings.RemoveAll(p => now - p.Born > PingSeconds);
        foreach (var (at, theatre, born) in _pings)
        {
            if (theatre != _views.Current) continue;
            float age = (float)(now - born);
            var c = ToMini(at.X, at.Z);
            float pulse = age % 1f;
            float alpha = 1f - age / (float)PingSeconds;
            DrawArc(c, 4 + 14 * pulse, 0, Mathf.Tau, 28, new Color(1f, 0.3f, 0.25f, alpha * (1 - pulse)), 2f);
            DrawCircle(c, 3f, new Color(1f, 0.35f, 0.3f, alpha));
        }
    }

    /// <summary>The zones a climate disaster threatens (biomes v2), as on the map: a pulsing ring during the warning, filled once it strikes.</summary>
    private void DrawDisasterZones()
    {
        if (_sim.Disaster is not { } def || _world.Disasters is not { } view) return;
        var color = DisasterInfo.ColorOf(def.Kind);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 5f);
        foreach (var zone in _sim.DisasterZones)
        {
            if (!view.Shown(zone)) continue;
            var at = SimBridge.ToWorld(zone.Centre);
            var c = ToMini(at.X, at.Z);
            float r = zone.Radius * MiniScale;
            DrawCircle(c, r, new Color(color, _sim.DisasterStriking ? 0.45f : 0.12f + 0.12f * pulse));
            DrawArc(c, r, 0, Mathf.Tau, 32, new Color(color, _sim.DisasterStriking ? 0.95f : 0.55f + 0.45f * pulse), 2f, true);
        }
    }

    /// <summary>Allied and own signals on the map shown: rings that spread from a diamond, in the sender's colour.</summary>
    private void DrawSignals()
    {
        if (Signals == null) return;
        double now = Time.GetTicksMsec() / 1000.0;
        foreach (var s in Signals.Active)
        {
            if (s.Theatre != _views.Current) continue;
            float age = (float)(now - s.Born);
            float fade = Mathf.Clamp(((float)AllySignals.Seconds - age) / 1.2f, 0f, 1f);
            var color = Signals.MarkerColor(s.Player);
            var c = ToMini(s.At.X, s.At.Z);
            float t = age * 1.25f % 1f;
            DrawArc(c, 5 + 13 * t, 0, Mathf.Tau, 28, new Color(color, fade * (1 - t)), 2f, true);
            AllySignals.Diamond(this, c, 4.5f, new Color(color, fade));
        }
    }

    /// <summary>A thin accent outline with brighter corner brackets: the frame of a screen, not a cut-out square.</summary>
    private void DrawFrame(Rect2 full)
    {
        DrawRect(full, new Color(UiTheme.Accent, 0.3f), false, 1f);
        var bracket = new Color(UiTheme.Accent, 0.85f);
        float len = Mathf.Min(16f, full.Size.X / 6);
        foreach (var (corner, dir) in new[] { (full.Position, new Vector2(1, 1)), (new Vector2(full.End.X, full.Position.Y), new Vector2(-1, 1)),
                                              (full.End, new Vector2(-1, -1)), (new Vector2(full.Position.X, full.End.Y), new Vector2(1, -1)) })
        {
            var at = corner + dir;
            DrawPolyline([at + new Vector2(0, dir.Y * len), at, at + new Vector2(dir.X * len, 0)], bracket, 2f);
        }
    }

    private void DrawFogShade()
    {
        // Coarse 2x2-tile cells: plenty for a 200 px minimap and cheap to draw every frame.
        const int step = 2;
        for (int y = 0; y < Map.Height; y += step)
            for (int x = 0; x < Map.Width; x += step)
            {
                // Space maps are drawn from the seed (lot E1): what was never seen stays black there too (decision 78).
                // A space map's never-seen tiles are opaque: its bright stars would show through an almost black shade.
                float a = _world.Fog.IsVisible(x, y) ? 0f : _world.Fog.IsExplored(x, y) ? 0.45f : _world.Space ? 1f : 0.92f;
                if (a <= 0f) continue;
                DrawRect(new Rect2(ToMini(x, y), Vector2.One * MiniScale * step), new Color(0.01f, 0.015f, 0.02f, a));
            }
    }

    private void DrawCameraFootprint()
    {
        var vp = GetViewport().GetVisibleRect().Size;
        var corners = new[] { new Vector2(0, 0), new Vector2(vp.X, 0), new Vector2(vp.X, vp.Y), new Vector2(0, vp.Y) };
        var pts = new Vector2[5];
        for (int i = 0; i < 4; i++)
        {
            var g = _camera.GroundPoint(corners[i]) ?? _camera.Focus;
            pts[i] = ToMini(Mathf.Clamp(g.X, 0, Map.Width), Mathf.Clamp(g.Z, 0, Map.Height));
        }
        pts[4] = pts[0];
        DrawPolyline(pts, Colors.White, 1.5f);
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                SetDragging(mb.Pressed);
                if (mb.Pressed) MoveCamera(mb.Position);
            }
            else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
                RightClickOrder?.Invoke(ToWorld(mb.Position), mb.ShiftPressed);
            AcceptEvent();
        }
        else if (ev is InputEventMouseMotion mm && _dragging)
        {
            MoveCamera(mm.Position);
            AcceptEvent();
        }
    }

    private void MoveCamera(Vector2 local)
    {
        // Dragged past the border: the camera stops at the map edge instead of jumping off it.
        _camera.LookAtPoint(ToWorld(local));
    }
}
