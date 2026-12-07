using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

public enum InputMode { Normal, Build, AttackMove }

/// <summary>
/// Turns mouse and keyboard into selection changes and <see cref="Command"/>s for the local player.
/// Never touches the simulation directly: every order goes through <see cref="MatchDriver.Submit"/>.
/// </summary>
public sealed partial class PlayerInput : Node
{
    public const float DragThreshold = 6f;
    public const double DoubleClickSeconds = 0.35;

    public List<int> Selection { get; } = new();
    public InputMode Mode { get; private set; }
    public int BuildDef { get; private set; } = -1;
    public bool Dragging => _dragging;
    public Vector2 DragStart => _dragStart;
    /// <summary>Called for keys not handled here (build and train shortcuts live in the HUD).</summary>
    public Func<InputEventKey, bool>? HotkeyHandler { get; set; }
    public event Action<string>? Message;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private WorldView _world = null!;
    private RtsCamera _camera = null!;
    private int _player;
    private bool _dragging;
    private bool _mouseDown;
    private Vector2 _dragStart;
    private double _lastClickTime;
    private int _lastClickId;
    private readonly Dictionary<int, List<int>> _groups = new();
    private int _lastGroupKey = -1;
    private double _lastGroupTime;

    public void Init(Simulation sim, MatchDriver driver, WorldView world, RtsCamera camera, int player)
    {
        _sim = sim;
        _driver = driver;
        _world = world;
        _camera = camera;
        _player = player;
        camera.IsKeyReserved = key => (key == Key.A || key == Key.S) && HasOwnUnits;
    }

    public bool HasOwnUnits => Selection.Any(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player);
    public IEnumerable<Entity> SelectedEntities => Selection.Select(id => _sim.Get(id)).Where(e => e != null)!;
    private int[] OwnUnitIds() => Selection.Where(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player).ToArray();

    public override void _Process(double delta)
    {
        Selection.RemoveAll(id => _sim.Get(id) is not { } e || !_world.Fog.CanSee(e));
        _world.SetSelection(Selection);
        UpdateGhost();
        UpdateRallyFlag();
        if (Mode == InputMode.AttackMove && !HasOwnUnits) CancelMode();
    }

    // Public actions (also used by HUD buttons) ------------------------------------------------

    public void StartBuild(int buildingDef)
    {
        Mode = InputMode.Build;
        BuildDef = buildingDef;
    }

    public void BeginAttackMove()
    {
        if (HasOwnUnits) Mode = InputMode.AttackMove;
    }

    public void CancelMode()
    {
        Mode = InputMode.Normal;
        BuildDef = -1;
        _world.HideGhost();
    }

    public void StopSelected()
    {
        var units = OwnUnitIds();
        if (units.Length > 0) _driver.Submit(Command.Stop(_player, units));
    }

    public void Train(int building, int unitDef) => _driver.Submit(Command.Train(_player, building, unitDef));
    public void CancelTrain(int building) => _driver.Submit(Command.CancelTrain(_player, building));

    public void Select(IEnumerable<int> ids, bool add = false)
    {
        if (!add) Selection.Clear();
        foreach (var id in ids) if (!Selection.Contains(id)) Selection.Add(id);
    }

    public void CenterOnSelection()
    {
        var list = SelectedEntities.ToList();
        if (list.Count == 0) return;
        var sum = Vector3.Zero;
        foreach (var e in list) sum += SimBridge.ToWorld(e.Position);
        _camera.LookAtPoint(sum / list.Count);
    }

    // Input --------------------------------------------------------------------------------------

    public override void _UnhandledInput(InputEvent ev)
    {
        switch (ev)
        {
            case InputEventMouseButton mb:
                OnMouseButton(mb);
                break;
            case InputEventMouseMotion mm when _mouseDown:
                if (!_dragging && mm.Position.DistanceTo(_dragStart) > DragThreshold && Mode == InputMode.Normal) _dragging = true;
                break;
            case InputEventKey { Pressed: true } key:
                if (OnKey(key)) GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void OnMouseButton(InputEventMouseButton mb)
    {
        if (mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                if (Mode == InputMode.Build) { PlaceBuilding(mb.ShiftPressed); return; }
                if (Mode == InputMode.AttackMove) { IssueAttackMove(mb.Position); return; }
                _mouseDown = true;
                _dragStart = mb.Position;
            }
            else if (_mouseDown)
            {
                _mouseDown = false;
                if (_dragging) { _dragging = false; BoxSelect(_dragStart, mb.Position, mb.ShiftPressed); }
                else ClickSelect(mb.Position, mb.ShiftPressed);
            }
        }
        else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
        {
            if (Mode != InputMode.Normal) { CancelMode(); return; }
            RightClick(mb.Position);
        }
    }

    private bool OnKey(InputEventKey key)
    {
        var code = key.Keycode;
        bool ctrl = key.CtrlPressed || key.MetaPressed;
        if (code == Key.Escape)
        {
            if (Mode != InputMode.Normal) CancelMode(); else Selection.Clear();
            return true;
        }
        if (code >= Key.Key1 && code <= Key.Key9)
        {
            int g = (int)(code - Key.Key0);
            if (ctrl) { _groups[g] = OwnUnitIds().Concat(Selection.Where(id => _sim.Get(id) is { Kind: EntityKind.Building } b && b.Owner == _player)).ToList(); Message?.Invoke($"Groupe {g} enregistré"); }
            else if (_groups.TryGetValue(g, out var ids))
            {
                Select(ids.Where(id => _sim.Get(id) != null), key.ShiftPressed);
                double now = Time.GetTicksMsec() / 1000.0;
                if (_lastGroupKey == g && now - _lastGroupTime < DoubleClickSeconds) CenterOnSelection();
                _lastGroupKey = g;
                _lastGroupTime = now;
            }
            return true;
        }
        if (HotkeyHandler != null && !ctrl && HotkeyHandler(key)) return true;
        if (code == Key.S && HasOwnUnits) { StopSelected(); return true; }
        if (code == Key.A && HasOwnUnits) { BeginAttackMove(); return true; }
        if (code == Key.Space) { CenterOnSelection(); return true; }
        if (code == Key.Home || code == Key.Period)
        {
            var hq = _sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == _player && e.Kind == EntityKind.Building && _sim.BuildingDef(e).IsHeadquarters);
            if (hq != null) { Select(new[] { hq.Id }); CenterOnSelection(); }
            return true;
        }
        return false;
    }

    /// <summary>Last pointer position seen in an input event (also works with synthetic events in self-tests).</summary>
    public Vector2 MousePos { get; private set; }

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouse m) MousePos = m.Position;
    }

    private void UpdateGhost()
    {
        if (Mode != InputMode.Build || BuildDef < 0) { _world.HideGhost(); return; }
        var def = _sim.Content.Buildings[BuildDef];
        if (_camera.GroundPoint(MousePos) is not { } g) return;
        var (tx, ty) = FootprintAt(g, def.Size);
        bool valid = _sim.CanPlaceBuilding(BuildDef, tx, ty) && AreaExplored(tx, ty, def.Size);
        _world.ShowGhost(def.Key, tx, ty, def.Size, valid);
    }

    private static (int, int) FootprintAt(Vector3 ground, int size) =>
        (Mathf.RoundToInt(ground.X - size / 2f), Mathf.RoundToInt(ground.Z - size / 2f));

    private bool AreaExplored(int tx, int ty, int size)
    {
        for (int y = ty; y < ty + size; y++)
            for (int x = tx; x < tx + size; x++)
                if (!_world.Fog.IsExplored(x, y)) return false;
        return true;
    }

    private void UpdateRallyFlag()
    {
        Vector3? rally = null;
        if (Selection.Count == 1 && _sim.Get(Selection[0]) is { Kind: EntityKind.Building } b && b.Owner == _player && b.RallyPoint is { } p)
            rally = SimBridge.ToWorld(p);
        _world.ShowRally(rally);
    }

    private void PlaceBuilding(bool keepMode)
    {
        var def = _sim.Content.Buildings[BuildDef];
        if (_camera.GroundPoint(MousePos) is not { } g) return;
        var (tx, ty) = FootprintAt(g, def.Size);
        if (!_sim.CanPlaceBuilding(BuildDef, tx, ty) || !AreaExplored(tx, ty, def.Size)) { Message?.Invoke("Emplacement impossible"); return; }
        if (!_sim.Players[_player].CanAfford(def.Cost)) { Message?.Invoke("Ressources insuffisantes"); return; }
        var workers = Selection.Where(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player && _sim.UnitDef(e).CanBuild).ToArray();
        if (workers.Length == 0) { CancelMode(); return; }
        _driver.Submit(Command.Build(_player, workers, BuildDef, tx, ty));
        _world.SpawnMarker(new Vector3(tx + def.Size / 2f, 0, ty + def.Size / 2f), WorldView.OwnColor);
        if (!keepMode) CancelMode();
    }

    private void IssueAttackMove(Vector2 screen)
    {
        var units = OwnUnitIds();
        CancelMode();
        if (units.Length == 0) return;
        var target = EntityAt(screen);
        if (target != null && _sim.AreEnemies(_player, target.Owner))
        {
            _driver.Submit(Command.Interact(_player, units, target.Id));
            _world.SpawnMarker(SimBridge.ToWorld(target.Position), WorldView.EnemyColor);
            return;
        }
        if (_camera.GroundPoint(screen) is not { } g) return;
        _driver.Submit(Command.AttackMove(_player, units, SimBridge.ToFix(g)));
        _world.SpawnMarker(g, WorldView.EnemyColor);
    }

    private void RightClick(Vector2 screen)
    {
        var target = EntityAt(screen);
        var units = OwnUnitIds();
        if (units.Length > 0)
        {
            if (target != null && !(target.Kind == EntityKind.Unit && target.Owner == _player))
            {
                _driver.Submit(Command.Interact(_player, units, target.Id));
                _world.SpawnMarker(SimBridge.ToWorld(target.Position), _sim.AreEnemies(_player, target.Owner) ? WorldView.EnemyColor : WorldView.NeutralColor);
                return;
            }
            if (_camera.GroundPoint(screen) is not { } g) return;
            _driver.Submit(Command.Move(_player, units, SimBridge.ToFix(g)));
            _world.SpawnMarker(g, WorldView.OwnColor);
            return;
        }
        // A production building selected: set its rally point.
        foreach (var e in SelectedEntities)
        {
            if (e.Kind != EntityKind.Building || e.Owner != _player || _sim.BuildingDef(e).Trains.Length == 0) continue;
            Vector3? at = target != null ? SimBridge.ToWorld(target.Position) : _camera.GroundPoint(screen);
            if (at is not { } p) return;
            _driver.Submit(Command.SetRally(_player, e.Id, SimBridge.ToFix(p)));
            _world.SpawnMarker(p, WorldView.OwnColor);
        }
    }

    // Picking -------------------------------------------------------------------------------------

    /// <summary>The entity under a screen point: units by screen distance, buildings and resources by ray.</summary>
    public Entity? EntityAt(Vector2 screen)
    {
        var cam = _camera.Camera;
        float pxPerMetre = PixelsPerMetre();
        Entity? best = null;
        float bestDist = float.MaxValue;
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Kind != EntityKind.Unit || !_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible) continue;
            var center = v.Root.Position + new Vector3(0, v.Flying ? EntityVisual.FlyHeight : v.Height * 0.45f, 0);
            if (cam.IsPositionBehind(center)) continue;
            float d = cam.UnprojectPosition(center).DistanceTo(screen);
            float radius = Mathf.Clamp(v.Radius * pxPerMetre * 1.3f, 10f, 48f);
            if (d < radius && d < bestDist) { best = e; bestDist = d; }
        }
        if (best != null) return best;

        var from = cam.ProjectRayOrigin(screen);
        var dir = cam.ProjectRayNormal(screen);
        float bestT = float.MaxValue;
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Kind == EntityKind.Unit || !_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible) continue;
            float size = e.Kind == EntityKind.Building ? _sim.BuildingDef(e).Size : 0.9f;
            float h = e.Kind == EntityKind.Building && !e.IsComplete ? 0.6f : v.Height;
            var box = new Aabb(v.Root.Position - new Vector3(size / 2, 0, size / 2), new Vector3(size, h, size));
            if (RayHit(box, from, dir) is float t && t < bestT) { bestT = t; best = e; }
        }
        return best;
    }

    /// <summary>Slab test: distance along the ray to the box, or null when it misses.</summary>
    private static float? RayHit(Aabb box, Vector3 from, Vector3 dir)
    {
        float tMin = 0f, tMax = float.MaxValue;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = from[axis], d = dir[axis], lo = box.Position[axis], hi = box.End[axis];
            if (Mathf.Abs(d) < 1e-6f) { if (o < lo || o > hi) return null; continue; }
            float t1 = (lo - o) / d, t2 = (hi - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return null;
        }
        return tMin;
    }

    private float PixelsPerMetre()
    {
        var cam = _camera.Camera;
        var f = _camera.Focus;
        return cam.UnprojectPosition(f).DistanceTo(cam.UnprojectPosition(f + Vector3.Right));
    }

    private void ClickSelect(Vector2 screen, bool add)
    {
        var e = EntityAt(screen);
        double now = Time.GetTicksMsec() / 1000.0;
        bool doubleClick = e != null && e.Id == _lastClickId && now - _lastClickTime < DoubleClickSeconds;
        _lastClickTime = now;
        _lastClickId = e?.Id ?? 0;
        if (e == null) { if (!add) Selection.Clear(); return; }
        if (doubleClick && e.Owner == _player)
        {
            var same = OnScreen().Where(o => o.Owner == _player && o.Kind == e.Kind && o.DefIndex == e.DefIndex).Select(o => o.Id);
            Select(same, add);
            return;
        }
        if (add && e.Owner == _player && Selection.All(id => _sim.Get(id)?.Owner == _player))
        {
            if (Selection.Contains(e.Id)) Selection.Remove(e.Id); else Selection.Add(e.Id);
            return;
        }
        Select(new[] { e.Id });
    }

    private IEnumerable<Entity> OnScreen()
    {
        var cam = _camera.Camera;
        var rect = GetViewport().GetVisibleRect();
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || !_world.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible) continue;
            if (cam.IsPositionBehind(v.Root.Position)) continue;
            if (rect.HasPoint(cam.UnprojectPosition(v.Root.Position))) yield return e;
        }
    }

    private void BoxSelect(Vector2 a, Vector2 b, bool add)
    {
        var rect = new Rect2(a, Vector2.Zero).Expand(b);
        var cam = _camera.Camera;
        var picked = new List<int>();
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner != _player || e.Kind != EntityKind.Unit || !_world.Visuals.TryGetValue(e.Id, out var v)) continue;
            var p = v.Root.Position + new Vector3(0, v.Flying ? EntityVisual.FlyHeight : 0.3f, 0);
            if (!cam.IsPositionBehind(p) && rect.Grow(6).HasPoint(cam.UnprojectPosition(p))) picked.Add(e.Id);
        }
        if (picked.Count == 0 && !add) { Selection.Clear(); return; }
        if (add) Selection.RemoveAll(id => _sim.Get(id)?.Owner != _player);
        Select(picked, add);
    }
}
