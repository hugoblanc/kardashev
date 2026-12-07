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
            if (!_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible) continue;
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

        if (_input.Dragging)
        {
            var rect = new Rect2(_input.DragStart, Vector2.Zero).Expand(GetViewport().GetMousePosition());
            DrawRect(rect, new Color(0.35f, 1f, 0.55f, 0.10f));
            DrawRect(rect, new Color(0.35f, 1f, 0.55f, 0.9f), false, 1.5f);
        }
        if (_input.Mode == InputMode.AttackMove)
        {
            var m = GetViewport().GetMousePosition();
            DrawArc(m, 11, 0, Mathf.Tau, 24, WorldView.EnemyColor, 2f);
            DrawLine(m + new Vector2(-16, 0), m + new Vector2(-6, 0), WorldView.EnemyColor, 2f);
            DrawLine(m + new Vector2(6, 0), m + new Vector2(16, 0), WorldView.EnemyColor, 2f);
            DrawLine(m + new Vector2(0, -16), m + new Vector2(0, -6), WorldView.EnemyColor, 2f);
            DrawLine(m + new Vector2(0, 6), m + new Vector2(0, 16), WorldView.EnemyColor, 2f);
        }
    }

    private static Color HpColor(float f) =>
        f > 0.6f ? new Color(0.35f, 0.95f, 0.45f) : f > 0.3f ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.3f, 0.25f);
}
