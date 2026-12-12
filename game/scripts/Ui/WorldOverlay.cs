using Godot;
using Kardashev.Client.Game;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>2D layer over the 3D view: health bars, construction progress, selection rectangle, mode hint.</summary>
public sealed partial class WorldOverlay : Control
{
    private Simulation _sim = null!;
    private TheatreViews _views = null!;
    private WorldView _world => _views.View;
    private RtsCamera _camera = null!;
    private PlayerInput _input = null!;
    private int _player;

    public void Init(Simulation sim, TheatreViews views, RtsCamera camera, PlayerInput input, int player)
    {
        _sim = sim;
        _views = views;
        _camera = camera;
        _input = input;
        _player = player;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_sim == null) return;
        var cam = _camera.Camera;
        var selected = new System.Collections.Generic.HashSet<int>(_input.Selection);
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Kind == EntityKind.ResourceNode) continue;
            if (!_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible || !_world.Fog.InSight(e)) continue;
            bool isSel = selected.Contains(e.Id);
            int maxHp = _sim.MaxHp(e);
            bool building = e.Kind == EntityKind.Building;
            bool site = building && !e.IsComplete;
            if (!isSel && e.Hp >= maxHp && !site && !Engaged(e)) continue;

            float top = site ? 0.4f + v.Height * Mathf.Clamp(SimBridge.ToFloat(e.BuildProgress) / _sim.BuildingDef(e).BuildTicks, 0.05f, 1f) : v.Height;
            var anchor = v.Root.Position + new Vector3(0, top + 0.35f, 0);
            if (cam.IsPositionBehind(anchor)) continue;
            var p = cam.UnprojectPosition(anchor);
            float w = building ? 64f : 32f;
            float h = building ? 6f : 4f;
            var rect = new Rect2(p.X - w / 2, p.Y - h, w, h);
            float frac = Mathf.Clamp((float)e.Hp / maxHp, 0f, 1f);
            var color = e.Owner == _player ? HpColor(frac) : WorldView.RelationColor(_sim, _player, e.Owner);
            DrawRect(rect.Grow(1), new Color(0, 0, 0, 0.75f));
            DrawRect(new Rect2(rect.Position, new Vector2(w * frac, h)), color);
            if (site)
            {
                float prog = Mathf.Clamp(SimBridge.ToFloat(e.BuildProgress) / _sim.BuildingDef(e).BuildTicks, 0f, 1f);
                var pr = new Rect2(rect.Position + new Vector2(0, h + 3), new Vector2(w, 4));
                DrawRect(pr.Grow(1), new Color(0, 0, 0, 0.75f));
                DrawRect(new Rect2(pr.Position, new Vector2(w * prog, 4)), new Color(1f, 0.8f, 0.25f));
            }
            else if (building && e.ProductionQueue.Count > 0 && e.Owner == _player)
            {
                var unit = _sim.Content.Units[e.ProductionQueue[0]];
                float prog = Mathf.Clamp(SimBridge.ToFloat(e.ProductionProgress) / unit.TrainTicks, 0f, 1f);
                var pr = new Rect2(rect.Position + new Vector2(0, h + 3), new Vector2(w, 4));
                DrawRect(pr.Grow(1), new Color(0, 0, 0, 0.75f));
                DrawRect(new Rect2(pr.Position, new Vector2(w * prog, 4)), UiTheme.Accent);
                // Queue length beside the bars: with several buildings selected, each shows what it received.
                var pill = new Rect2(rect.End.X + 5, rect.Position.Y - 2, 17, h + 9);
                DrawRect(pill, new Color(0.03f, 0.05f, 0.07f, 0.85f));
                DrawRect(pill, new Color(UiTheme.Accent, 0.7f), false, 1f);
                DrawString(UiTheme.Bold, new Vector2(pill.Position.X, pill.End.Y - 3), e.ProductionQueue.Count.ToString(), HorizontalAlignment.Center, pill.Size.X, 13, UiTheme.Accent);
                if (e.LoopsProduction)
                {
                    // The loop's mark in a pill of its own beside the count, readable over any roof.
                    var loop = new Rect2(pill.End.X + 2, pill.Position.Y, pill.Size.X, pill.Size.Y);
                    DrawRect(loop, new Color(0.03f, 0.05f, 0.07f, 0.85f));
                    DrawRect(loop, new Color(UiTheme.Accent, 0.7f), false, 1f);
                    DrawString(UiTheme.Bold, new Vector2(loop.Position.X, loop.End.Y - 3), Hud.LoopGlyph, HorizontalAlignment.Center, loop.Size.X, 13, UiTheme.Accent);
                }
            }
        }

        DrawQueuePops();
        DrawPortalLinks();
        DrawOrders();
        DrawHoverHint();

        if (_input.Dragging)
        {
            var rect = new Rect2(_input.DragStart, Vector2.Zero).Expand(_input.MousePos);
            DrawRect(rect, new Color(0.35f, 1f, 0.55f, 0.10f));
            DrawRect(rect, new Color(0.35f, 1f, 0.55f, 0.9f), false, 1.5f);
        }
        if (_input.Mode is InputMode.AttackMove or InputMode.Patrol)
        {
            var m = _input.MousePos;
            var c = _input.Mode == InputMode.Patrol ? WorldView.PatrolColor : WorldView.EnemyColor;
            DrawArc(m, 11, 0, Mathf.Tau, 24, c, 2f);
            DrawLine(m + new Vector2(-16, 0), m + new Vector2(-6, 0), c, 2f);
            DrawLine(m + new Vector2(6, 0), m + new Vector2(16, 0), c, 2f);
            DrawLine(m + new Vector2(0, -16), m + new Vector2(0, -6), c, 2f);
            DrawLine(m + new Vector2(0, 6), m + new Vector2(0, 16), c, 2f);
        }
    }

    // Production feedback ----------------------------------------------------------------------------

    private const double PopSeconds = 0.8;
    private readonly System.Collections.Generic.Dictionary<int, int> _queueSeen = new();
    private readonly System.Collections.Generic.List<(int Id, double Born)> _pops = new();

    /// <summary>A "+1" rising over each own building whose queue just grew.</summary>
    private void DrawQueuePops()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        foreach (var e in _sim.Entities)
        {
            if (e.Kind != EntityKind.Building || e.Owner != _player) continue;
            // The queue and the loop's waiting units: a loop paying its next unit again is no new order.
            int n = e.Alive ? Kardashev.Sim.Simulation.QueueLength(e) : 0;
            if (_queueSeen.TryGetValue(e.Id, out int before) && n > before) _pops.Add((e.Id, now));
            _queueSeen[e.Id] = n;
        }
        _pops.RemoveAll(p => now - p.Born > PopSeconds);
        var cam = _camera.Camera;
        foreach (var (id, born) in _pops)
        {
            if (!_world.Visuals.TryGetValue(id, out var v) || !v.Root.Visible) continue;
            var anchor = v.Root.Position + new Vector3(0, v.Height + 0.35f, 0);
            if (cam.IsPositionBehind(anchor)) continue;
            float t = (float)((now - born) / PopSeconds);
            // Right of the queue pill, rising and fading.
            var p = cam.UnprojectPosition(anchor) + new Vector2(60, 4 - 26 * t);
            var c = new Color(UiTheme.Accent.Lightened(0.35f), 1f - t * t);
            DrawStringOutline(UiTheme.Bold, p, "+1", HorizontalAlignment.Left, -1, 19, 4, new Color(0.02f, 0.04f, 0.06f, c.A * 0.8f));
            DrawString(UiTheme.Bold, p, "+1", HorizontalAlignment.Left, -1, 19, c);
        }
    }

    public int ActivePops => _pops.Count;

    // Hover hint -------------------------------------------------------------------------------------

    /// <summary>What a right click would do here, next to the pointer (Réparer, Construire...).</summary>
    private void DrawHoverHint()
    {
        if (_input.HoverHint is not { } hint) return;
        var font = UiTheme.Bold;
        var size = font.GetStringSize(hint, HorizontalAlignment.Left, -1, 13);
        var at = _input.MousePos + new Vector2(18, 14);
        var box = new Rect2(at, size + new Vector2(16, 6));
        var accent = hint.StartsWith(PlayerInput.RepairHint) ?UiTheme.Good : UiTheme.Accent;
        DrawRect(box, new Color(0.04f, 0.06f, 0.08f, 0.88f));
        DrawRect(box, new Color(accent, 0.8f), false, 1.2f);
        DrawString(font, at + new Vector2(8, 3 + font.GetAscent(13)), hint, HorizontalAlignment.Left, -1, 13, accent);
    }

    // Order paths ------------------------------------------------------------------------------------

    private const int MaxPathsDrawn = 40;
    private readonly System.Collections.Generic.HashSet<(int, int)> _flagsDrawn = new();

    /// <summary>
    /// For each selected own unit: a dashed line from the unit through its current target and every
    /// queued waypoint, with a flag on each waypoint (one flag per spot even for a whole group).
    /// </summary>
    private void DrawOrders()
    {
        _flagsDrawn.Clear();
        int drawn = 0;
        foreach (var id in _input.Selection)
        {
            if (drawn >= MaxPathsDrawn) break;
            if (_sim.Get(id) is not { Kind: EntityKind.Unit } u || u.Owner != _player || !_world.Visuals.TryGetValue(id, out var v)) continue;
            if (u.Order == OrderKind.Idle && u.OrderQueue.Count == 0) continue;
            drawn++;
            var from = v.Root.Position;
            // On its way through the Portals (lot 6d): to the entry, the jump, then on from the exit.
            if (_sim.RouteOf(u) is { } route)
            {
                var color = u.Order switch
                {
                    OrderKind.Patrol => WorldView.PatrolColor,
                    OrderKind.AttackMove or OrderKind.Attack => WorldView.EnemyColor,
                    _ => WorldView.OwnColor,
                };
                var entry = SimBridge.ToWorld(route.Entry.Position);
                var exit = SimBridge.ToWorld(route.Exit.Position);
                Segment(from, entry, color);
                Jump(entry, exit);
                from = exit;
            }
            if (u.Order == OrderKind.Patrol)
            {
                var a = _sim.RouteOf(u) != null ? from : SimBridge.ToWorld(u.PatrolFrom);
                var b = SimBridge.ToWorld(u.TargetPos);
                Segment(a, b, WorldView.PatrolColor);
                Flag(a, WorldView.PatrolColor);
                Flag(b, WorldView.PatrolColor);
            }
            else if (CurrentGoal(u) is { } goal)
            {
                // Plain economy orders without a queue speak for themselves: no line to every tree.
                bool walking = u.Order is OrderKind.Move or OrderKind.AttackMove;
                if (!walking && u.OrderQueue.Count == 0) continue;
                Segment(from, goal.Pos, goal.Color);
                from = goal.Pos;
                Flag(goal.Pos, goal.Color);
            }
            for (int i = 0; i < u.OrderQueue.Count; i++)
            {
                var q = u.OrderQueue[i];
                Vector3 pos;
                if (q.Type == Kardashev.Sim.Commands.CommandType.Interact)
                {
                    if (_sim.Get(q.TargetId) is not { } t || SeenPosition(t) is not { } seen) continue;
                    pos = seen;
                }
                else pos = SimBridge.ToWorld(q.TargetPos);
                var color = QueuedColor(q);
                Segment(from, pos, color);
                Flag(pos, color, i + 1);
                from = pos;
            }
        }
    }

    private (Vector3 Pos, Color Color)? CurrentGoal(Entity u)
    {
        switch (u.Order)
        {
            case OrderKind.Move: return (SimBridge.ToWorld(u.TargetPos), WorldView.OwnColor);
            case OrderKind.AttackMove: return (SimBridge.ToWorld(u.TargetPos), WorldView.EnemyColor);
            case OrderKind.Idle: return null;
        }
        if (_sim.Get(u.TargetId) is not { } t || SeenPosition(t) is not { } seen) return null;
        return (seen, u.Order == OrderKind.Attack ? WorldView.EnemyColor : WorldView.NeutralColor);
    }

    /// <summary>Where to draw a target: a remembered building where it was seen, nothing for a unit hidden by the fog.</summary>
    private Vector3? SeenPosition(Entity t) =>
        _world.Fog.InSight(t) ? SimBridge.ToWorld(t.Position)
        : _world.Visuals.TryGetValue(t.Id, out var v) && v.Root.Visible ? new Vector3(v.Root.Position.X, 0, v.Root.Position.Z)
        : null;

    /// <summary>The violet of the Portals' horizon: the jumps of an order and the links of a network.</summary>
    public static readonly Color PortalColor = new(0.8f, 0.55f, 1f);

    /// <summary>A jump through the Portals: a ring on the entry and the exit, a faint dotted link between them.</summary>
    private void Jump(Vector3 entry, Vector3 exit)
    {
        var cam = _camera.Camera;
        entry.Y = Ground(entry) + 0.05f;
        exit.Y = Ground(exit) + 0.05f;
        foreach (var at in new[] { entry, exit })
        {
            if (cam.IsPositionBehind(at)) continue;
            var p = cam.UnprojectPosition(at);
            if (!p.IsFinite() || !Screen(30f).HasPoint(p)) continue;
            DrawArc(p, 11f, 0, Mathf.Tau, 24, new Color(0, 0, 0, 0.45f), 4f);
            DrawArc(p, 11f, 0, Mathf.Tau, 24, PortalColor, 2f);
        }
        if (cam.IsPositionBehind(entry) || cam.IsPositionBehind(exit)) return;
        if (Clip(cam.UnprojectPosition(entry), cam.UnprojectPosition(exit), Screen(20f)) is not { } seen) return;
        DrawDashedLine(seen.Item1, seen.Item2, new Color(PortalColor, 0.45f), 1.2f, 3f);
    }

    /// <summary>A selected own Portal shows its network: a jump to each of the player's other open Portals on this map.</summary>
    private void DrawPortalLinks()
    {
        if (_input.Selection.Count != 1 || _sim.Get(_input.Selection[0]) is not { } portal || !_sim.IsOpenPortal(portal, _player)) return;
        var from = SimBridge.ToWorld(portal.Position);
        foreach (var other in _sim.OpenPortals(_player, portal.Theatre))
            if (other != portal) Jump(from, SimBridge.ToWorld(other.Position));
    }

    private Color QueuedColor(QueuedOrder q) => q.Type switch
    {
        Kardashev.Sim.Commands.CommandType.Move => WorldView.OwnColor,
        Kardashev.Sim.Commands.CommandType.Patrol => WorldView.PatrolColor,
        Kardashev.Sim.Commands.CommandType.Interact => _sim.Get(q.TargetId) is { } t && _sim.AreEnemies(_player, t.Owner) ? WorldView.EnemyColor : WorldView.NeutralColor,
        _ => WorldView.EnemyColor,
    };

    private float Ground(Vector3 p) => Render.GroundHeight.At(_world.Map, p.X, p.Z);

    private void Segment(Vector3 a, Vector3 b, Color color)
    {
        var cam = _camera.Camera;
        a.Y = Ground(a) + 0.05f;
        b.Y = Ground(b) + 0.05f;
        if (cam.IsPositionBehind(a) || cam.IsPositionBehind(b)) return;
        if (Clip(cam.UnprojectPosition(a), cam.UnprojectPosition(b), Screen(20f)) is not { } seen) return;
        var (pa, pb) = seen;
        if (pa.DistanceTo(pb) < 4f) return;
        DrawDashedLine(pa, pb, new Color(0, 0, 0, 0.35f), 3.5f, 7f);
        DrawDashedLine(pa, pb, new Color(color, 0.85f), 1.6f, 7f);
    }

    /// <summary>The viewport grown by <paramref name="margin"/> pixels.</summary>
    private Rect2 Screen(float margin) => GetViewportRect().Grow(margin);

    /// <summary>
    /// The part of the segment inside <paramref name="area"/>, or null (Liang-Barsky). A point just in front of the camera
    /// plane projects millions of pixels away: drawn as is, a pennant there collapses into a polygon Godot cannot
    /// triangulate, and a dashed line asks for millions of dashes.
    /// </summary>
    public static (Vector2 A, Vector2 B)? Clip(Vector2 a, Vector2 b, Rect2 area)
    {
        if (!a.IsFinite() || !b.IsFinite()) return null;
        float t0 = 0f, t1 = 1f;
        var d = b - a;
        System.Span<float> p = [-d.X, d.X, -d.Y, d.Y];
        System.Span<float> q = [a.X - area.Position.X, area.End.X - a.X, a.Y - area.Position.Y, area.End.Y - a.Y];
        for (int i = 0; i < 4; i++)
        {
            if (p[i] == 0f) { if (q[i] < 0f) return null; continue; }
            float t = q[i] / p[i];
            if (p[i] < 0f) t0 = Mathf.Max(t0, t);
            else t1 = Mathf.Min(t1, t);
            if (t0 > t1) return null;
        }
        return (a + d * t0, a + d * t1);
    }

    /// <summary>A small pennant planted on the ground; <paramref name="index"/> &gt; 0 prints its rank in the queue.</summary>
    private void Flag(Vector3 at, Color color, int index = 0)
    {
        var cam = _camera.Camera;
        at.Y = Ground(at);
        if (cam.IsPositionBehind(at)) return;
        var p = cam.UnprojectPosition(at);
        // Off screen, nothing to see; far off screen, the pennant would be degenerate (see Clip).
        if (!p.IsFinite() || !Screen(30f).HasPoint(p)) return;
        if (!_flagsDrawn.Add(((int)p.X / 6, (int)p.Y / 6))) return;
        var top = p - new Vector2(0, 22);
        DrawLine(p + new Vector2(1, 0), top + new Vector2(1, 0), new Color(0, 0, 0, 0.5f), 2.5f);
        DrawLine(p, top, new Color(0.92f, 0.94f, 0.96f), 1.6f);
        var cloth = new[] { top, top + new Vector2(13, 4.5f), top + new Vector2(0, 9) };
        DrawColoredPolygon(cloth, color);
        DrawPolyline([cloth[0], cloth[1], cloth[2]], new Color(0, 0, 0, 0.45f), 1f);
        DrawCircle(p, 2.6f, new Color(color, 0.9f));
        if (index > 0)
        {
            var font = UiTheme.Bold;
            DrawString(font, top + new Vector2(-15, 9), index.ToString(), HorizontalAlignment.Right, 10, 13, new Color(1, 1, 1, 0.95f));
        }
    }

    /// <summary>A unit that fired (or healed) in the last seconds shows its bar even unhurt: a fight reads at a glance.</summary>
    private bool Engaged(Entity e) => e.Kind == EntityKind.Unit && _sim.Tick - e.LastAttackTick < EngagedTicks;
    private const int EngagedTicks = 3 * Simulation.TicksPerSecond;

    private static Color HpColor(float f) =>
        f > 0.6f ? new Color(0.35f, 0.95f, 0.45f) : f > 0.3f ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.3f, 0.25f);
}
