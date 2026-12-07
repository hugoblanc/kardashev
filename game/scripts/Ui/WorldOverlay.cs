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
    private WorldView _world = null!;
    private RtsCamera _camera = null!;
    private PlayerInput _input = null!;
    private int _player;

    public void Init(Simulation sim, WorldView world, RtsCamera camera, PlayerInput input, int player)
    {
        _sim = sim;
        _world = world;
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
            int maxHp = e.Kind == EntityKind.Unit ? _sim.UnitDef(e).Hp : _sim.BuildingDef(e).Hp;
            bool building = e.Kind == EntityKind.Building;
            bool site = building && !e.IsComplete;
            if (!isSel && e.Hp >= maxHp && !site) continue;

            float top = site ? 0.4f + v.Height * Mathf.Clamp(SimBridge.ToFloat(e.BuildProgress) / _sim.BuildingDef(e).BuildTicks, 0.05f, 1f) : v.Height;
            var anchor = v.Root.Position + new Vector3(0, top + 0.35f, 0);
            if (cam.IsPositionBehind(anchor)) continue;
            var p = cam.UnprojectPosition(anchor);
            float w = building ? 64f : 32f;
            float h = building ? 6f : 4f;
            var rect = new Rect2(p.X - w / 2, p.Y - h, w, h);
            float frac = Mathf.Clamp((float)e.Hp / maxHp, 0f, 1f);
            var color = e.Owner == _player ? HpColor(frac) : e.Owner < 0 ? WorldView.NeutralColor : WorldView.EnemyColor;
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
            }
        }

        DrawOrders();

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
            if (u.Order == OrderKind.Patrol)
            {
                var a = SimBridge.ToWorld(u.PatrolFrom);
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
                    if (_sim.Get(q.TargetId) is not { } t) continue;
                    pos = SimBridge.ToWorld(t.Position);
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
        if (_sim.Get(u.TargetId) is not { } t) return null;
        return (SimBridge.ToWorld(t.Position), u.Order == OrderKind.Attack ? WorldView.EnemyColor : WorldView.NeutralColor);
    }

    private Color QueuedColor(QueuedOrder q) => q.Type switch
    {
        Kardashev.Sim.Commands.CommandType.Move => WorldView.OwnColor,
        Kardashev.Sim.Commands.CommandType.Patrol => WorldView.PatrolColor,
        Kardashev.Sim.Commands.CommandType.Interact => _sim.Get(q.TargetId) is { } t && _sim.AreEnemies(_player, t.Owner) ? WorldView.EnemyColor : WorldView.NeutralColor,
        _ => WorldView.EnemyColor,
    };

    private void Segment(Vector3 a, Vector3 b, Color color)
    {
        var cam = _camera.Camera;
        a.Y = b.Y = 0.05f;
        if (cam.IsPositionBehind(a) || cam.IsPositionBehind(b)) return;
        var pa = cam.UnprojectPosition(a);
        var pb = cam.UnprojectPosition(b);
        if (pa.DistanceTo(pb) < 4f) return;
        DrawDashedLine(pa, pb, new Color(0, 0, 0, 0.35f), 3.5f, 7f);
        DrawDashedLine(pa, pb, new Color(color, 0.85f), 1.6f, 7f);
    }

    /// <summary>A small pennant planted on the ground; <paramref name="index"/> &gt; 0 prints its rank in the queue.</summary>
    private void Flag(Vector3 at, Color color, int index = 0)
    {
        var cam = _camera.Camera;
        at.Y = 0;
        if (cam.IsPositionBehind(at)) return;
        var p = cam.UnprojectPosition(at);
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
            DrawString(font, top + new Vector2(-15, 9), index.ToString(), HorizontalAlignment.Right, 10, 11, new Color(1, 1, 1, 0.95f));
        }
    }

    private static Color HpColor(float f) =>
        f > 0.6f ? new Color(0.35f, 0.95f, 0.45f) : f > 0.3f ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.3f, 0.25f);
}
