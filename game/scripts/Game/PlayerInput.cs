using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

public enum InputMode { Normal, Build, AttackMove, Patrol, Repair }

/// <summary>
/// Turns mouse and keyboard into selection changes and <see cref="Command"/>s for the local player.
/// Never touches the simulation directly: every order goes through <see cref="MatchDriver.Submit"/>.
/// Shift turns any order into a queued one (waypoints), as in every RTS since the genre settled.
/// With several maps (theatres), everything here works on the map shown: picking, selection, groups, orders.
/// An order therefore never mixes units of two maps; each map keeps its own selection for when the player comes back.
/// </summary>
public sealed partial class PlayerInput : Node
{
    public const float DragThreshold = 6f;
    public const string RepairHint = "Réparer";
    public const string BuildHint = "Construire";
    /// <summary>Removes the selection. Backspace is not free: it brings back the previous view.</summary>
    public const Key DeleteKey = Key.Delete;
    public const double DeleteConfirmSeconds = 3;
    public const double DoubleClickSeconds = 0.35;
    public static readonly double[] Speeds = [0.5, 1, 1.5, 2, 3, 4];

    public List<int> Selection { get; } = new();
    public InputMode Mode { get; private set; }
    public int BuildDef { get; private set; } = -1;
    public bool Dragging => _dragging;
    public Vector2 DragStart => _dragStart;
    /// <summary>Called for keys not handled here (the command grid lives in the HUD).</summary>
    public Func<InputEventKey, bool>? HotkeyHandler { get; set; }
    /// <summary>True when the HUD shows a button on this physical key (it then does not pan the camera).</summary>
    public Func<Key, bool>? SlotInUse { get; set; }
    public event Action<string>? Message;
    public event Action? HelpToggled;
    public event Action? GovernmentToggled;
    /// <summary>Escape first closes an open panel (the HUD answers true), then cancels the mode or the selection.</summary>
    public Func<bool>? CloseOverlay { get; set; }
    /// <summary>Where the last attack on the player happened, set by the HUD; null on another map than the one it happened on.</summary>
    public Vector3? LastAlert
    {
        get => _lastAlertTheatre == Theatre ? _lastAlert : null;
        set => (_lastAlert, _lastAlertTheatre) = (value, Theatre);
    }
    private Vector3? _lastAlert;
    private int _lastAlertTheatre;
    public IReadOnlyDictionary<int, List<int>> Groups => _groups;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private TheatreViews _views = null!;
    /// <summary>The view of the map shown: picking goes through its models, so it only ever finds entities of that map.</summary>
    private WorldView _world => _views.View;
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
    private int _idleWorkerCursor, _idleArmyCursor, _buildingCursor, _hqCursor;
    private readonly Dictionary<int, List<int>> _selectionByTheatre = new();

    public void Init(Simulation sim, MatchDriver driver, TheatreViews views, RtsCamera camera, int player)
    {
        _sim = sim;
        _driver = driver;
        _views = views;
        _camera = camera;
        _player = player;
        camera.IsKeyReserved = (physical, logical) =>
            (SlotInUse?.Invoke(physical) ?? false) || HasOwnUnits && logical is Key.A or Key.S or Key.P;
    }

    /// <summary>Index of the map shown, in <see cref="Simulation.Theatres"/>.</summary>
    public int Theatre => _views.Current;
    public bool OnShownMap(Entity e) => e.Theatre == Theatre;

    public bool HasOwnUnits => Selection.Any(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player);
    public IEnumerable<Entity> SelectedEntities => Selection.Select(id => _sim.Get(id)).Where(e => e != null)!;
    // The selection only holds entities of the map shown (pruned every frame); the filter keeps orders right even
    // within the frame of a switch.
    private int[] OwnUnitIds() => Selection.Where(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player && OnShownMap(e)).ToArray();
    private int[] BuilderIds() => Selection.Where(id => _sim.Get(id) is { Kind: EntityKind.Unit } e && e.Owner == _player && OnShownMap(e) && _sim.UnitDef(e).CanBuild).ToArray();

    /// <summary>Before another map is shown: this map's selection is kept for the way back, modes and drags end.</summary>
    public void LeaveTheatre()
    {
        CancelMode();
        _world.ShowRally(null);
        _selectionByTheatre[Theatre] = Selection.ToList();
        Selection.Clear();
        _mouseDown = _dragging = false;
    }

    /// <summary>After another map is shown: its selection comes back as the player left it (the dead removed).</summary>
    public void EnterTheatre()
    {
        Selection.Clear();
        if (_selectionByTheatre.TryGetValue(Theatre, out var kept))
            Selection.AddRange(kept.Where(id => _sim.Get(id) is { } e && OnShownMap(e)));
        _world.SetSelection(Selection);
    }

    public override void _ExitTree() => Input.SetDefaultCursorShape(Input.CursorShape.Arrow);

    public override void _Process(double delta)
    {
        // An enemy building out of sight is only a memory: selecting it would show its live state, and losing
        // the selection when it dies would reveal the destruction.
        // An own unit inside a Portal stays selected: it is back in a few seconds (Simulation.Portals.cs).
        Selection.RemoveAll(id => _sim.Get(id) is not { } e ? !_sim.IsInTransit(id, _player) : !_world.Fog.CanSee(e)
            || (e.Kind == EntityKind.Building && e.Owner != _player && !_world.Fog.InSight(e)));
        // Units that turned rogue (Simulation.AiDrift.cs) leave a group selection; one alone can still be inspected.
        if (Selection.Count > 1)
            Selection.RemoveAll(id => _sim.Get(id) is { } e && Simulation.IsRogue(e.Owner));
        _world.SetSelection(Selection);
        UpdateGhost();
        UpdateRallyFlag();
        if (Mode is InputMode.AttackMove or InputMode.Patrol && !HasOwnUnits) CancelMode();
        if (Mode == InputMode.Repair && BuilderIds().Length == 0) CancelMode();
        UpdateHoverHint();
    }

    // Queries used by the HUD -------------------------------------------------------------------

    public bool IsIdle(Entity e) => e.Order == OrderKind.Idle && e.OrderQueue.Count == 0;
    public bool IsWorker(Entity e) => e.Kind == EntityKind.Unit && _sim.UnitDef(e).CanGather;
    public bool IsMilitary(Entity e) => e.Kind == EntityKind.Unit && !_sim.UnitDef(e).CanGather && (_sim.UnitDef(e).Damage > 0 || _sim.UnitDef(e).Heal > 0);

    public List<Entity> IdleWorkers() => OwnAlive().Where(e => IsWorker(e) && IsIdle(e)).ToList();
    public List<Entity> IdleMilitary() => OwnAlive().Where(e => IsMilitary(e) && IsIdle(e)).ToList();
    /// <summary>The player's live entities on the map shown: idle counters, cycles and "select all" never reach another map.</summary>
    private IEnumerable<Entity> OwnAlive() => _sim.Entities.Where(e => e.Alive && e.Owner == _player && OnShownMap(e));

    // Public actions (also used by HUD buttons) ------------------------------------------------

    public void StartBuild(int buildingDef)
    {
        Mode = InputMode.Build;
        BuildDef = buildingDef;
    }

    /// <summary>
    /// The First Petal has one place, the player's L1 slot: no footprint to aim, the selected Cargos go straight there
    /// (lot 6c). The simulation checks the rest, as for any site.
    /// </summary>
    public void BuildPetal(int buildingDef)
    {
        if (_sim.PetalSite(_player) is not { } site) return;
        if (_sim.PetalBlocker(_player) is { } reason) { Message?.Invoke(reason); return; }
        if (SystemsInfo.Unaffordable(_sim.Players[_player], _sim.BuildingCost(_player, _sim.Content.Buildings[buildingDef])) is { } poor) { Message?.Invoke(poor); return; }
        var builders = BuilderIds();
        if (builders.Length == 0) return;
        _driver.Submit(Command.Build(_player, builders, buildingDef, site.TileX, site.TileY));
        _world.SpawnMarker(new Vector3(site.TileX + site.Size / 2f, 0, site.TileY + site.Size / 2f), WorldView.OwnColor);
        Message?.Invoke("Vos Cargos partent bâtir le Premier Pétale sur votre emplacement de L1");
    }

    /// <summary>
    /// The Grand Faisceau stands anywhere in the capture disk around the Sun (lot E1): its footprint is aimed like any
    /// building's, once its blocker (twenty Segments, a single one at a time) is out of the way.
    /// </summary>
    public void BuildGreatBeam(int buildingDef)
    {
        if (_sim.GreatBeamBlocker(_player) is { } reason) { Message?.Invoke(reason); return; }
        if (SystemsInfo.Unaffordable(_sim.Players[_player], _sim.BuildingCost(_player, _sim.Content.Buildings[buildingDef])) is { } poor) { Message?.Invoke(poor); return; }
        var builders = _sim.Theatres[Theatre].Def.Key == Kardashev.Sim.Content.GameContent.SolarTheatre ? BuilderIds() : [];
        if (builders.Length == 0) { Message?.Invoke("Sélectionnez des Essaims de construction dans le système solaire"); return; }
        StartBuild(buildingDef);
    }

    public void BeginAttackMove()
    {
        if (HasOwnUnits) Mode = InputMode.AttackMove;
    }

    public void BeginPatrol()
    {
        if (HasOwnUnits) Mode = InputMode.Patrol;
    }

    /// <summary>Repair button: the next left click on a damaged building (or a site) sends the selected workers there.</summary>
    public void BeginRepair()
    {
        if (BuilderIds().Length > 0) Mode = InputMode.Repair;
    }

    public void CancelMode()
    {
        _wallFrom = null;
        Mode = InputMode.Normal;
        BuildDef = -1;
        _world.HideGhost();
    }

    public void StopSelected()
    {
        var units = OwnUnitIds();
        if (units.Length > 0) _driver.Submit(Command.Stop(_player, units));
    }

    public void SetStance(UnitStance stance)
    {
        var units = OwnUnitIds();
        if (units.Length > 0) _driver.Submit(Command.SetStance(_player, units, stance));
    }

    /// <summary>
    /// Alt (Option on a Mac) held with a right click: each unit at its own speed instead of a group march, for a chase or
    /// a retreat. Not with a left click, which Alt turns into an ally signal (AllySignals).
    /// </summary>
    private static bool LooseMarch => Input.IsKeyPressed(Key.Alt);

    public void Train(int building, int unitDef) => _driver.Submit(Command.Train(_player, building, unitDef));

    /// <summary>The Replicator studies or plunders a ruin of the galaxy (lot 6a of plan-technique-age4.md).</summary>
    public void RuinWork(int replicator, int ruin, bool pillage) => _driver.Submit(Command.RuinWork(_player, [replicator], ruin, pillage));

    /// <summary>The Collector siphons the star of its disk (lot 6e of plan-technique-age4.md).</summary>
    public void SiphonStar(int collector) => _driver.Submit(Command.SiphonStar(_player, collector));

    /// <summary>Units ordered this tick and not yet in the queues: two quick presses must not both pick the same building.</summary>
    private readonly Dictionary<int, (int Seen, int Pending)> _pendingTrain = new();

    /// <summary>
    /// Queues <paramref name="count"/> units over the selected buildings, each in the least loaded one (as in Age of Empires).
    /// Returns how many orders were sent.
    /// </summary>
    public int TrainSpread(IEnumerable<Entity> buildings, int unitDef, int count)
    {
        var open = buildings.Where(b => b.Alive && b.IsComplete && b.Owner == _player).ToList();
        var picks = SpreadOrder(open.Select(Pending).ToList(), count, Simulation.MaxQueue);
        foreach (int i in picks)
        {
            Train(open[i].Id, unitDef);
            var p = _pendingTrain[open[i].Id];
            _pendingTrain[open[i].Id] = (p.Seen, p.Pending + 1);
        }
        return picks.Count;
    }

    /// <summary>Queue length counting the orders sent but not applied yet; they are dropped once the queue has moved.</summary>
    private int Pending(Entity b)
    {
        int now = Simulation.QueueLength(b);
        if (!_pendingTrain.TryGetValue(b.Id, out var p) || p.Seen != now) _pendingTrain[b.Id] = p = (now, 0);
        return now + p.Pending;
    }

    /// <summary>For each of <paramref name="count"/> units, the index of the least loaded queue (first one on a tie), skipping full ones.</summary>
    public static List<int> SpreadOrder(IReadOnlyList<int> loads, int count, int max)
    {
        var load = loads.ToArray();
        var picks = new List<int>();
        for (int n = 0; n < count; n++)
        {
            int best = -1;
            for (int j = 0; j < load.Length; j++)
                if (load[j] < max && (best < 0 || load[j] < load[best])) best = j;
            if (best < 0) break;
            load[best]++;
            picks.Add(best);
        }
        return picks;
    }

    public void CancelTrain(int building) => _driver.Submit(Command.CancelTrain(_player, building));
    public void CancelTrainAt(int building, int slot, int unitDef = -1) => _driver.Submit(Command.CancelTrainAt(_player, building, slot, unitDef));
    public void Research(int building, int tech) => _driver.Submit(Command.Research(_player, building, tech));
    public void CancelResearch(int building) => _driver.Submit(Command.CancelResearch(_player, building));
    public void StartPlanetaryProject(int spaceport) => _driver.Submit(Command.StartPlanetaryProject(_player, spaceport));

    public void CancelResearchAt(int building, int slot) => _driver.Submit(Command.CancelResearchAt(_player, building, slot));

    public void Select(IEnumerable<int> ids, bool add = false)
    {
        if (!add) Selection.Clear();
        // Only the map shown can be selected: a caller that finds an entity on another map selects nothing.
        foreach (var id in ids)
            if (!Selection.Contains(id) && _sim.Get(id) is { } e && OnShownMap(e)) Selection.Add(id);
    }

    public void CenterOnSelection()
    {
        var list = SelectedEntities.ToList();
        if (list.Count == 0) return;
        var sum = Vector3.Zero;
        foreach (var e in list) sum += SimBridge.ToWorld(e.Position);
        _camera.JumpTo(sum / list.Count);
    }

    /// <summary>Selects the next idle worker (or military unit) and centres on it; with <paramref name="all"/>, every one of them.</summary>
    public void SelectIdle(bool military, bool all)
    {
        var idle = military ? IdleMilitary() : IdleWorkers();
        if (idle.Count == 0) { Message?.Invoke(military ? "Aucune unité militaire inactive" : "Aucun ouvrier inactif"); return; }
        if (all) { Select(idle.Select(e => e.Id)); CenterOnSelection(); return; }
        ref int cursor = ref military ? ref _idleArmyCursor : ref _idleWorkerCursor;
        var next = Cycle(idle, cursor);
        cursor = next.Id;
        Select(new[] { next.Id });
        CenterOnSelection();
    }

    /// <summary>The entity after <paramref name="lastId"/> in Id order, wrapping around.</summary>
    private static Entity Cycle(List<Entity> list, int lastId) => list.FirstOrDefault(e => e.Id > lastId) ?? list[0];

    public void SelectAllMilitary()
    {
        var army = OwnAlive().Where(IsMilitary).Select(e => e.Id).ToList();
        if (army.Count == 0) { Message?.Invoke("Aucune unité militaire"); return; }
        Select(army);
    }

    public void GoToHeadquarters()
    {
        var hqs = OwnAlive().Where(e => e.Kind == EntityKind.Building && _sim.BuildingDef(e).IsHeadquarters).ToList();
        if (hqs.Count == 0) return;
        var hq = Cycle(hqs, _hqCursor);
        _hqCursor = hq.Id;
        Select(new[] { hq.Id });
        CenterOnSelection();
    }

    /// <summary>
    /// Whether what this building trains walks out of it, so that a rally point means something: not when all it makes
    /// lands on another map (the Pas de tir's Module, the Centre spatial's supply of lot E2).
    /// </summary>
    public static bool Rallies(Simulation sim, BuildingDef def)
    {
        foreach (var key in def.Trains)
            if (sim.Content.Units[key].Delivers == Delivery.None) return true;
        return false;
    }

    /// <summary>Next production building: of the selected type when a building is selected, else any.</summary>
    public void CycleProductionBuildings()
    {
        int? def = SelectedEntities.FirstOrDefault(e => e.Owner == _player && e.Kind == EntityKind.Building && _sim.BuildingDef(e).Trains.Length > 0)?.DefIndex;
        var list = OwnAlive().Where(e => e.Kind == EntityKind.Building && e.IsComplete && _sim.BuildingDef(e).Trains.Length > 0 && (def == null || e.DefIndex == def)).ToList();
        if (list.Count == 0) { Message?.Invoke("Aucun bâtiment de production"); return; }
        var next = Cycle(list, _buildingCursor);
        _buildingCursor = next.Id;
        Select(new[] { next.Id });
        CenterOnSelection();
    }

    /// <summary>Every own entity of the same kind and type as <paramref name="e"/>, on the whole map shown.</summary>
    public void SelectAllOfType(Entity e, bool add)
    {
        Select(OwnAlive().Where(o => o.Kind == e.Kind && o.DefIndex == e.DefIndex).Select(o => o.Id), add);
    }

    public void JumpToLastAlert()
    {
        if (LastAlert is { } p) _camera.JumpTo(p);
        else Message?.Invoke("Aucune alerte récente");
    }

    public void TogglePause()
    {
        if (!_driver.IsSolo) { Message?.Invoke("Pause indisponible en multijoueur"); return; }
        _driver.Paused = !_driver.Paused;
    }

    /// <summary>Takes + and - instead of the step list below (a watched match paces itself); true when it did.</summary>
    public Func<int, bool>? SpeedOverride { get; set; }

    public void ChangeSpeed(int direction)
    {
        if (!_driver.IsSolo) { Message?.Invoke("Vitesse fixe en multijoueur"); return; }
        if (SpeedOverride?.Invoke(direction) == true) return;
        // From any speed, --fast 8 included: the next step up or down, never stuck above the list.
        double speed = direction > 0 ? Speeds.FirstOrDefault(s => s > _driver.Speed + 1e-6, Speeds[^1]) : Speeds.LastOrDefault(s => s < _driver.Speed - 1e-6, Speeds[0]);
        _driver.Speed = speed;
        Message?.Invoke($"Vitesse x{speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')}");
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
                if (Mode == InputMode.Build && IsWallDef) { BeginWallLine(); return; }
                if (Mode == InputMode.Build) { PlaceBuilding(mb.ShiftPressed); return; }
                if (Mode is InputMode.AttackMove or InputMode.Patrol) { IssueModeOrder(mb.Position, mb.ShiftPressed); return; }
                if (Mode == InputMode.Repair) { RepairAt(mb.Position, mb.ShiftPressed); return; }
                _mouseDown = true;
                _dragStart = mb.Position;
            }
            else if (_wallFrom != null) PlaceWallLine(mb.ShiftPressed);
            else if (_mouseDown)
            {
                _mouseDown = false;
                if (_dragging) { _dragging = false; BoxSelect(_dragStart, mb.Position, mb.ShiftPressed); }
                else ClickSelect(mb.Position, mb.ShiftPressed, mb.CtrlPressed || mb.MetaPressed);
            }
        }
        else if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
        {
            if (Mode != InputMode.Normal) { CancelMode(); return; }
            RightClick(mb.Position, mb.ShiftPressed);
        }
    }

    private bool OnKey(InputEventKey key)
    {
        var code = key.Keycode;
        bool ctrl = key.CtrlPressed || key.MetaPressed;
        if (code == Key.Escape)
        {
            if (CloseOverlay?.Invoke() == true) return true;
            if (Mode != InputMode.Normal) CancelMode(); else Selection.Clear();
            return true;
        }
        // Digits by position: on AZERTY the unshifted key gives & é " ' ( ...
        var digit = key.PhysicalKeycode is >= Key.Key0 and <= Key.Key9 ? key.PhysicalKeycode : code is >= Key.Key0 and <= Key.Key9 ? code : Key.None;
        if (digit != Key.None) { GroupKey(digit == Key.Key0 ? 10 : (int)(digit - Key.Key0), ctrl, key.ShiftPressed); return true; }
        if (HotkeyHandler != null && !ctrl && HotkeyHandler(key)) return true;
        switch (code)
        {
            case Key.S when HasOwnUnits: StopSelected(); return true;
            case Key.A when HasOwnUnits: BeginAttackMove(); return true;
            case Key.P when HasOwnUnits: BeginPatrol(); return true;
            case Key.Period: SelectIdle(false, ctrl); return true;
            case Key.Comma: SelectIdle(true, ctrl); return true;
            case Key.F2: SelectAllMilitary(); return true;
            case Key.H: GoToHeadquarters(); return true;
            case Key.Tab: CycleProductionBuildings(); return true;
            case Key.Space: CenterOnSelection(); return true;
            case Key.Home: JumpToLastAlert(); return true;
            case Key.Backspace when key.MetaPressed: DeleteSelection(); return true;
            case Key.Backspace: _camera.BackToPreviousView(); return true;
            case Key.F1: HelpToggled?.Invoke(); return true;
            case DeleteKey: DeleteSelection(); return true;
            case Key.F3 or Key.Pause: TogglePause(); return true;
            case Key.F4: GovernmentToggled?.Invoke(); return true;
            case Key.Plus or Key.KpAdd: ChangeSpeed(+1); return true;
            case Key.KpSubtract: ChangeSpeed(-1); return true;
        }
        // The two keys right of the digits, by position: = and - on QWERTY, ) and = on AZERTY.
        if (key.PhysicalKeycode == Key.Equal) { ChangeSpeed(+1); return true; }
        if (key.PhysicalKeycode == Key.Minus) { ChangeSpeed(-1); return true; }
        // Same keys by position, for layouts where . and , need Shift (AZERTY).
        if (key.PhysicalKeycode == Key.Period) { SelectIdle(false, ctrl); return true; }
        if (key.PhysicalKeycode == Key.Comma) { SelectIdle(true, ctrl); return true; }
        return false;
    }

    /// <summary>Ctrl = save the selection, Shift = add the selection to the group, alone = recall (twice quickly: centre).</summary>
    private void GroupKey(int g, bool ctrl, bool shift)
    {
        var own = Selection.Where(id => _sim.Get(id) is { } e && e.Owner == _player && e.Kind != EntityKind.ResourceNode).ToList();
        if (ctrl)
        {
            _groups[g] = own;
            Message?.Invoke($"Groupe {g % 10} enregistré");
            return;
        }
        if (shift)
        {
            var group = _groups.TryGetValue(g, out var existing) ? existing : _groups[g] = new List<int>();
            group.RemoveAll(id => _sim.Get(id) == null && !_sim.IsInTransit(id, _player));
            foreach (var id in own) if (!group.Contains(id)) group.Add(id);
            Select(group.Where(id => _sim.Get(id) is { } e && OnShownMap(e)));
            Message?.Invoke($"Ajouté au groupe {g % 10}");
            return;
        }
        if (!_groups.TryGetValue(g, out var ids)) return;
        ids.RemoveAll(id => _sim.Get(id) == null && !_sim.IsInTransit(id, _player));
        if (ids.Count == 0) return;
        // A group can span maps (ships in orbit, troops on Earth): a recall takes its members on the map shown.
        var here = ids.Where(id => _sim.Get(id) is { } e && OnShownMap(e)).ToList();
        if (here.Count == 0) { Message?.Invoke($"Groupe {g % 10} : sur une autre carte"); return; }
        Select(here);
        double now = Time.GetTicksMsec() / 1000.0;
        if (_lastGroupKey == g && now - _lastGroupTime < DoubleClickSeconds) CenterOnSelection();
        _lastGroupKey = g;
        _lastGroupTime = now;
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
        bool valid = CanPlaceHere(tx, ty, def.Size);
        _world.ShowGhost(def.Key, tx, ty, def.Size, valid);
        if (_wallFrom is { } from) _world.ShowWallLine(WallLineTiles(from, (tx, ty)));
        else _world.HideWallLine();
    }

    // Wall lines (M2): press on the first tile, drag, release on the last; the simulation lays the sites it can.

    /// <summary>The tile where the wall line being drawn starts, null when none is drawn.</summary>
    private (int X, int Y)? _wallFrom;

    private bool IsWallDef => BuildDef >= 0 && _sim.Content.Buildings[BuildDef].Fort == FortKind.Wall;

    private void BeginWallLine()
    {
        if (_camera.GroundPoint(MousePos) is not { } g) return;
        _wallFrom = FootprintAt(g, 1);
    }

    private List<(int X, int Y, bool Valid)> WallLineTiles((int X, int Y) from, (int X, int Y) to) =>
        Simulation.WallLine(from.X, from.Y, to.X, to.Y).Select(t => (t.X, t.Y, CanPlaceHere(t.X, t.Y, 1))).ToList();

    /// <summary>Release: the line from the press to here, as many sites as the player can pay; Shift keeps the mode.</summary>
    private void PlaceWallLine(bool shift)
    {
        var from = _wallFrom!.Value;
        _wallFrom = null;
        _world.HideWallLine();
        if (_camera.GroundPoint(MousePos) is not { } g) return;
        var to = FootprintAt(g, 1);
        var line = WallLineTiles(from, to);
        if (!line.Any(t => t.Valid)) { Message?.Invoke("Emplacement impossible"); return; }
        // The simulation lays a site on every free tile, even unexplored or under a building remembered in the fog: such a
        // line would build where the preview shows red, and tell what the fog hides.
        if (line.Any(t => !t.Valid && _sim.CanBuildAt(_player, Theatre, BuildDef, t.X, t.Y))) { Message?.Invoke("Le tracé passe par une zone inconnue"); return; }
        var def = _sim.Content.Buildings[BuildDef];
        if (SystemsInfo.Unaffordable(_sim.Players[_player], _sim.BuildingCost(_player, def)) is { } poor) { Message?.Invoke(poor); return; }
        var workers = BuilderIds();
        if (workers.Length == 0) { CancelMode(); return; }
        var end = line[^1];
        var cmd = Command.BuildLine(_player, workers, BuildDef, from.X, from.Y, end.X, end.Y);
        _driver.Submit(shift ? cmd.AsQueued() : cmd);
        _world.SpawnMarker(new Vector3(from.X + 0.5f, 0, from.Y + 0.5f), WorldView.OwnColor);
        if (line.Count > 1) _world.SpawnMarker(new Vector3(end.X + 0.5f, 0, end.Y + 0.5f), WorldView.OwnColor);
        if (!shift) CancelMode();
    }

    private static (int, int) FootprintAt(Vector3 ground, int size) =>
        (Mathf.RoundToInt(ground.X - size / 2f), Mathf.RoundToInt(ground.Z - size / 2f));

    /// <summary>
    /// What the player knows: a free and explored spot, not covered by a remembered ruin
    /// (a green footprint there would reveal that the building is gone).
    /// </summary>
    internal bool CanPlaceHere(int tx, int ty, int size) =>
        _sim.CanBuildAt(_player, Theatre, BuildDef, tx, ty) && AreaExplored(tx, ty, size) && !_world.RememberedOverlaps(tx, ty, size);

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

    /// <summary>Shift keeps the mode and queues the site behind the workers' current orders.</summary>
    private void PlaceBuilding(bool shift)
    {
        var def = _sim.Content.Buildings[BuildDef];
        if (_camera.GroundPoint(MousePos) is not { } g) return;
        var (tx, ty) = FootprintAt(g, def.Size);
        if (!CanPlaceHere(tx, ty, def.Size)) { Message?.Invoke("Emplacement impossible"); return; }
        if (SystemsInfo.Unaffordable(_sim.Players[_player], _sim.BuildingCost(_player, def)) is { } poor) { Message?.Invoke(poor); return; }
        var workers = BuilderIds();
        if (workers.Length == 0) { CancelMode(); return; }
        var cmd = Command.Build(_player, workers, BuildDef, tx, ty);
        _driver.Submit(shift ? cmd.AsQueued() : cmd);
        _world.SpawnMarker(new Vector3(tx + def.Size / 2f, 0, ty + def.Size / 2f), WorldView.OwnColor);
        if (!shift) CancelMode();
    }

    private void IssueModeOrder(Vector2 screen, bool shift)
    {
        var units = OwnUnitIds();
        bool patrol = Mode == InputMode.Patrol;
        if (!shift) CancelMode();
        if (units.Length == 0) return;
        var target = EntityAt(screen);
        if (!patrol && target != null && _sim.AreEnemies(_player, target.Owner))
        {
            Submit(Command.Interact(_player, units, target.Id), shift);
            _world.SpawnMarker(SimBridge.ToWorld(target.Position), WorldView.EnemyColor);
            return;
        }
        if (_camera.GroundPoint(screen) is not { } g) return;
        var pos = SimBridge.ToFix(g);
        Submit(patrol ? Command.Patrol(_player, units, pos) : Command.AttackMove(_player, units, pos), shift);
        _world.SpawnMarker(g, patrol ? WorldView.PatrolColor : WorldView.EnemyColor);
    }

    private void Submit(Command cmd, bool queued) => _driver.Submit(queued ? cmd.AsQueued() : cmd);

    private void RightClick(Vector2 screen, bool shift)
    {
        var target = EntityAt(screen);
        var units = OwnUnitIds();
        if (units.Length > 0)
        {
            // Same target as the hover hint (WorkTargetAt): for workers, a damaged own machine is repaired
            // (Simulation.MachineRepair.cs); any other own unit in front of a site or damaged building is see-through.
            bool repair = BuilderIds().Length > 0 && target is { Kind: EntityKind.Unit } && NeedsWork(target);
            if (!repair && target is { Kind: EntityKind.Unit } mate && mate.Owner == _player && EntityAt(screen, skipUnits: true) is { } behind && NeedsWork(behind)) target = behind;
            if (target != null && (repair || !(target.Kind == EntityKind.Unit && target.Owner == _player)))
            {
                // A repair goes to the workers only: the soldiers selected with them would pile up on the vehicle.
                Submit(Command.Interact(_player, repair ? BuilderIds() : units, target.Id), shift);
                _world.SpawnMarker(SimBridge.ToWorld(target.Position), _sim.AreEnemies(_player, target.Owner) ? WorldView.EnemyColor : WorldView.NeutralColor);
                return;
            }
            if (_camera.GroundPoint(screen) is not { } g) return;
            OrderAt(g, shift);
            return;
        }
        // Production buildings selected: set their rally point (on a resource, new workers go and gather it).
        // Own units are see-through here: workers standing on an ore field must not hide it.
        if (target is { Kind: EntityKind.Unit }) target = EntityAt(screen, skipUnits: true);
        foreach (var e in SelectedEntities)
        {
            if (e.Kind != EntityKind.Building || e.Owner != _player || !Rallies(_sim, _sim.BuildingDef(e))) continue;
            Vector3? at = target != null ? SimBridge.ToWorld(target.Position) : _camera.GroundPoint(screen);
            if (at is not { } p) return;
            _driver.Submit(Command.SetRally(_player, e.Id, SimBridge.ToFix(p)));
            _world.SpawnMarker(p, WorldView.OwnColor);
        }
    }

    /// <summary>A move order on a ground point (right click on the map or on the minimap); in attack-move or patrol mode, that order.</summary>
    public void OrderAt(Vector3 ground, bool shift)
    {
        var units = OwnUnitIds();
        if (units.Length > 0 && Mode is InputMode.AttackMove or InputMode.Patrol)
        {
            bool patrol = Mode == InputMode.Patrol;
            var pos = SimBridge.ToFix(ground);
            Submit(patrol ? Command.Patrol(_player, units, pos) : Command.AttackMove(_player, units, pos, LooseMarch), shift);
            _world.SpawnMarker(ground, patrol ? WorldView.PatrolColor : WorldView.EnemyColor);
            if (!shift) CancelMode();
            return;
        }
        if (units.Length == 0)
        {
            foreach (var e in SelectedEntities)
                if (e.Kind == EntityKind.Building && e.Owner == _player && Rallies(_sim, _sim.BuildingDef(e)))
                    _driver.Submit(Command.SetRally(_player, e.Id, SimBridge.ToFix(ground)));
            return;
        }
        Submit(Command.Move(_player, units, SimBridge.ToFix(ground), LooseMarch), shift);
        _world.SpawnMarker(ground, WorldView.OwnColor);
    }

    // Repair and hover hint ---------------------------------------------------------------------------

    /// <summary>What a right click would do under the pointer, shown beside it; null when nothing special.</summary>
    public string? HoverHint { get; private set; }

    /// <summary>
    /// What the workers can work on: an own site to finish, an own damaged building, or an own damaged vehicle, artillery
    /// piece or drone (Simulation.MachineRepair.cs).
    /// </summary>
    private bool NeedsWork(Entity? e) =>
        e is { Kind: EntityKind.Building } b && b.Owner == _player
        && (!b.IsComplete || b.Hp < _sim.MaxHp(b) && !_sim.BuildingDef(b).IsFarm)
        || e is { Kind: EntityKind.Unit } u && _sim.NeedsMachineRepair(_player, u);

    /// <summary>What a worker would work on under the pointer: a damaged machine first, else the building behind the units.</summary>
    private Entity? WorkTargetAt(Vector2 screen) =>
        EntityAt(screen) is { Kind: EntityKind.Unit } u && _sim.NeedsMachineRepair(_player, u) ? u : EntityAt(screen, skipUnits: true);

    private void UpdateHoverHint()
    {
        string? hint = null;
        bool overUi = GetViewport().GuiGetHoveredControl() != null;
        bool onTarget = false;
        if (Mode == InputMode.Repair && !overUi)
        {
            var r = WorkTargetAt(MousePos);
            onTarget = NeedsWork(r);
            hint = onTarget ? WorkHint(r!, true) : "Réparer : cliquez un bâtiment ou un véhicule endommagé";
        }
        else if (Mode == InputMode.Normal && !_dragging && !overUi && BuilderIds().Length > 0 && WorkTargetAt(MousePos) is { } t && NeedsWork(t))
        {
            onTarget = true;
            hint = WorkHint(t, false);
        }
        if (hint == HoverHint) return;
        HoverHint = hint;
        Input.SetDefaultCursorShape(onTarget ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
    }

    /// <summary>
    /// "Construire" on a site; on a damaged building or machine, "Réparer" with the materials a full repair costs
    /// (the simulation charges half the building's or the machine's materials for its whole health).
    /// </summary>
    private string WorkHint(Entity b, bool repairMode)
    {
        if (b.Kind == EntityKind.Unit)
        {
            var price = Ui.StockStyle.Flow(_sim.MachineRepairCost(b));
            return price.Length > 0 ? $"{RepairHint} : {price}" : RepairHint;
        }
        if (!b.IsComplete) return repairMode ? RepairHint : BuildHint;
        var def = _sim.BuildingDef(b);
        int Half(int amount) => (int)Math.Ceiling(amount * Math.Max(0, _sim.MaxHp(b) - b.Hp) / (2.0 * def.Hp));
        // Age 2 buildings are repaired with Advanced materials (Simulation.UpdateRepair).
        var cost = Ui.StockStyle.Flow(new Kardashev.Sim.Content.Cost(0, Half(def.Cost.Materials), 0, AdvancedMaterials: Half(def.Cost.AdvancedMaterials)));
        return cost.Length > 0 ? $"{RepairHint} : {cost}" : RepairHint;
    }

    private void RepairAt(Vector2 screen, bool shift)
    {
        var builders = BuilderIds();
        var target = WorkTargetAt(screen);
        if (builders.Length == 0) { CancelMode(); return; }
        if (!NeedsWork(target)) { Message?.Invoke("Cliquez un bâtiment ou un véhicule endommagé, ou un chantier"); return; }
        Submit(Command.Interact(_player, builders, target!.Id), shift);
        _world.SpawnMarker(SimBridge.ToWorld(target.Position), WorldView.OwnColor);
        if (!shift) CancelMode();
    }

    // Delete ------------------------------------------------------------------------------------------

    private double _deleteArmedAt = -100;
    private string _deleteArmedFor = "";

    /// <summary>True while a second press of Suppr would destroy the selected buildings.</summary>
    public bool DeleteArmed => Time.GetTicksMsec() / 1000.0 - _deleteArmedAt < DeleteConfirmSeconds;
    /// <summary>The last delete order sent (self-test), or null.</summary>
    public Command? LastDelete { get; private set; }

    /// <summary>
    /// Suppr (Cmd + Retour arrière on a Mac): removes the own units and buildings selected. A single unit goes at once;
    /// for several, or any building, a first press asks for confirmation and a second one within three seconds destroys.
    /// </summary>
    public void DeleteSelection()
    {
        var own = SelectedEntities.Where(e => e.Owner == _player && e.Kind != EntityKind.ResourceNode).ToList();
        if (own.Count == 0) return;
        var ids = own.Select(e => e.Id).ToArray();
        string key = string.Join(",", ids);
        var buildings = own.Where(e => e.Kind == EntityKind.Building).ToList();
        if ((buildings.Count > 0 || own.Count > 1) && !(DeleteArmed && _deleteArmedFor == key))
        {
            _deleteArmedAt = Time.GetTicksMsec() / 1000.0;
            _deleteArmedFor = key;
            string what = own.Count == 1 ? _sim.BuildingDef(buildings[0]).Name : buildings.Count == 0 ? $"{own.Count} unités" : $"{own.Count} unités et bâtiments";
            if (buildings.Any(b => _sim.BuildingDef(b).IsHeadquarters)) what += " (sans le Centre de gouvernement, la partie est perdue)";
            Message?.Invoke($"Suppr à nouveau pour détruire : {what}");
            return;
        }
        _deleteArmedAt = -100;
        // No refund, and losing the last headquarters loses the match: hence the confirmation above.
        LastDelete = Command.Delete(_player, ids);
        _driver.Submit(LastDelete);
    }

    // Picking -------------------------------------------------------------------------------------

    /// <summary>The entity under a screen point: units by screen distance, buildings and resources by ray (buildings on their drawn shape).</summary>
    public Entity? EntityAt(Vector2 screen, bool skipUnits = false)
    {
        var cam = _camera.Camera;
        float pxPerMetre = PixelsPerMetre();
        Entity? best = null;
        float bestDist = float.MaxValue;
        foreach (var e in _sim.Entities)
        {
            if (skipUnits) break;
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
            if (Picking.RayHit(box, from, dir) is not float t || t >= bestT) continue;
            // A finished building is hit on its triangles: its mast or flag pole must not hide what stands behind.
            if (e.Kind == EntityKind.Building && e.IsComplete)
            {
                // Its lower part stays a solid box: a click between two columns still takes it.
                var body = new Aabb(box.Position, new Vector3(size, h * 0.35f, size));
                if ((Picking.RayHit(body, from, dir) ?? Picking.MeshHit(v.ModelRoot, from, dir)) is not float precise || precise >= bestT) continue;
                t = precise;
            }
            bestT = t;
            best = e;
        }
        return best;
    }

    private float PixelsPerMetre()
    {
        var cam = _camera.Camera;
        var f = _camera.Focus;
        return cam.UnprojectPosition(f).DistanceTo(cam.UnprojectPosition(f + Vector3.Right));
    }

    private void ClickSelect(Vector2 screen, bool add, bool ctrl)
    {
        var e = EntityAt(screen);
        double now = Time.GetTicksMsec() / 1000.0;
        bool doubleClick = e != null && e.Id == _lastClickId && now - _lastClickTime < DoubleClickSeconds;
        _lastClickTime = now;
        _lastClickId = e?.Id ?? 0;
        if (e == null) { if (!add) Selection.Clear(); return; }
        if (ctrl && e.Owner == _player) { SelectAllOfType(e, add); return; }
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
