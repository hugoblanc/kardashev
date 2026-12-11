using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// Ranges drawn on the ground, over the 3D view (manques-genre.md, element 7):
/// - the attack range of the selected units, one outline per type around the whole group (the union of their circles,
///   never a pile of rings); with several types at once, only the type under the pointer (in the world or in the
///   selection panel), or every type while <see cref="ShowAllKey"/> is held;
/// - with that key held, the sight range too, dashed;
/// - the closest range of a unit that cannot fire point-blank, when the content has one (<see cref="UnitSheet.MinRange"/>);
/// - the range of a defensive building selected, under the pointer, or being placed;
/// - over an enemy under the pointer with attackers selected: whether they reach it.
/// </summary>
public sealed partial class RangeRings : Control
{
    /// <summary>Held: the ranges of every selected type, and their sight.</summary>
    public const Key ShowAllKey = Key.Alt;

    private Simulation _sim = null!;
    private TheatreViews _views = null!;
    private RtsCamera _camera = null!;
    private PlayerInput _input = null!;
    private int _player;
    private WorldView World => _views.View;

    /// <summary>Meta of a control of the selection panel that stands for a unit type (its key): hovering it shows that type's range.</summary>
    public const string TypeMeta = "range_unit_key";

    /// <summary>What the last frame drew, for the self-test: kind ("attaque", "vision", "minimum", "bâtiment", "pose"), key, radius in tiles.</summary>
    public List<(string Kind, string Key, float Radius)> Drawn { get; } = new();
    /// <summary>The verdict drawn over the enemy under the pointer, null when none.</summary>
    public string? TargetVerdict { get; private set; }

    private static readonly Color[] GroupColors =
    [
        new(0.45f, 0.90f, 1f), new(1f, 0.82f, 0.40f), new(0.62f, 1f, 0.55f), new(0.95f, 0.62f, 1f),
        new(1f, 0.62f, 0.55f), new(0.55f, 0.85f, 1f), new(1f, 1f, 0.6f), new(0.7f, 0.75f, 1f),
    ];
    private static readonly Color MinColor = new(1f, 0.45f, 0.35f);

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

    /// <summary>
    /// Seconds Alt must be held before the ranges show: Alt + 1 to 4, Alt + C, Alt + F and Alt + click belong to the
    /// minimap (MinimapBar, AllySignals), and those quick chords must not flash every ring.
    /// </summary>
    private const double ShowAllDelay = 0.25;
    private double _altHeld;

    public override void _Process(double delta)
    {
        _altHeld = Input.IsKeyPressed(ShowAllKey) ? _altHeld + delta : 0;
        QueueRedraw();
    }

    /// <summary>True while the show-all key is held; the self-test sets it without a real key.</summary>
    public bool? ForceShowAll { get; set; }
    private bool ShowAll => ForceShowAll ?? _altHeld >= ShowAllDelay;

    public override void _Draw()
    {
        Drawn.Clear();
        _labels.Clear();
        TargetVerdict = null;
        if (_sim == null || !IsVisibleInTree()) return;
        var ui = GetViewport().GuiGetHoveredControl();
        var hovered = ui != null || _input.Dragging ? null : _input.EntityAt(_input.MousePos);
        bool all = ShowAll;

        var groups = new SortedDictionary<int, (UnitDef Def, int Owner, List<Vector2> Centers)>();
        foreach (var id in _input.Selection)
        {
            if (_sim.Get(id) is not { Alive: true } e || !Shown(e, out var at)) continue;
            if (e.Kind == EntityKind.Building) { BuildingRing(e, at, "bâtiment", all); continue; }
            if (e.Kind != EntityKind.Unit) continue;
            var def = _sim.UnitDef(e);
            // A worker's tool reaches its own feet: a ring there says nothing.
            if (def.Damage <= 0 && def.Heal <= 0 || def.CanGather) continue;
            if (!groups.TryGetValue(def.Index, out var g)) groups[def.Index] = g = (def, e.Owner, new List<Vector2>());
            g.Centers.Add(at);
        }

        // Read from the hovered control every frame: the panel is rebuilt when a selected unit dies, under a still pointer.
        string? focus = ui != null && ui.HasMeta(TypeMeta) ? ui.GetMeta(TypeMeta).AsString() : null;
        if (focus == null && hovered is { Kind: EntityKind.Unit } h && _input.Selection.Contains(h.Id)) focus = _sim.UnitDef(h).Key;
        bool one = groups.Count <= 1;
        int index = 0;
        foreach (var (def, owner, centers) in groups.Values)
        {
            var color = GroupColors[index++ % GroupColors.Length];
            if (!one && !all && def.Key != focus) continue;
            if (owner != _player && owner >= 0 && _sim.AreEnemies(_player, owner)) color = WorldView.EnemyColor.Lightened(0.3f);
            float reach = SimBridge.ToFloat(def.Radius) + UnitSheet.Range(def);
            string label = one && !all ? $"Portée {Texts.Number(UnitSheet.Range(def))}" : $"{def.Name} {Texts.Number(UnitSheet.Range(def))}";
            Outline(centers, reach, color, false, label);
            Drawn.Add(("attaque", def.Key, reach));
            float min = UnitSheet.MinRange(def);
            if (min > 0)
            {
                Outline(centers, SimBridge.ToFloat(def.Radius) + min, MinColor, false, null);
                Drawn.Add(("minimum", def.Key, min));
            }
            if (all)
            {
                Outline(centers, def.SightTiles, new Color(color, 0.75f), true, one ? $"Vision {def.SightTiles}" : null);
                Drawn.Add(("vision", def.Key, def.SightTiles));
            }
        }

        if (hovered is { Kind: EntityKind.Building } hb && !_input.Selection.Contains(hb.Id) && Shown(hb, out var hat)) BuildingRing(hb, hat, "bâtiment", false);
        if (World.Ghost is { } ghost && _input.Mode == InputMode.Build && _sim.Content.Buildings[ghost.Key] is { Damage: > 0 } gdef)
        {
            float r = SimBridge.ToFloat(_sim.BuildingRange(_player, gdef)) + gdef.Size / 2f;
            Outline([new Vector2(ghost.Center.X, ghost.Center.Z)], r, GroupColors[0], false, $"Portée {Texts.Number(SimBridge.ToFloat(_sim.BuildingRange(_player, gdef)))}");
            Drawn.Add(("pose", gdef.Key, r));
        }
        if (hovered != null) DrawTargetVerdict(hovered);
    }

    /// <summary>Where an entity of the map shown stands on screen, if the player sees it.</summary>
    private bool Shown(Entity e, out Vector2 at)
    {
        at = default;
        if (e.Theatre != _views.Current || !World.Visuals.TryGetValue(e.Id, out var v) || !v.Root.Visible || !World.Fog.InSight(e)) return false;
        at = new Vector2(v.Root.Position.X, v.Root.Position.Z);
        return true;
    }

    private void BuildingRing(Entity b, Vector2 at, string kind, bool all)
    {
        var def = _sim.BuildingDef(b);
        if (def.Damage <= 0 || !b.IsComplete) return;
        // An opponent's upgrades stay hidden: its range is the content's.
        bool mine = b.Owner == _player;
        float range = SimBridge.ToFloat(mine ? _sim.BuildingRange(_player, def) : def.Range);
        bool foe = b.Owner >= 0 && _sim.AreEnemies(_player, b.Owner);
        var color = foe ? WorldView.EnemyColor.Lightened(0.3f) : GroupColors[0];
        // "de base": an opponent's research may carry it further (the Lance-faisceau's Optique adaptative).
        Outline([at], range + def.Size / 2f, color, false, mine ? $"Portée {Texts.Number(range)}" : $"Portée de base {Texts.Number(range)}");
        Drawn.Add((kind, def.Key, range + def.Size / 2f));
        if (all)
        {
            // From the centre of the footprint, the storm's cap included (Simulation.SightTilesOf).
            int sight = _sim.SightTilesOf(b);
            Outline([at], sight, new Color(color, 0.75f), true, null);
            Drawn.Add(("vision", def.Key, sight));
        }
    }

    // Outline of a union of circles ----------------------------------------------------------------

    private readonly List<Vector2> _segments = new();
    private readonly List<(float D, int J)> _near = new();
    private readonly Dictionary<(int, int), List<int>> _grid = new();

    /// <summary>
    /// The outer edge of the circles of <paramref name="radius"/> tiles around <paramref name="centers"/>: each circle is
    /// sampled and only the arcs outside every other circle are drawn, so a group shows one shape. Dashed for the sight.
    /// </summary>
    private void Outline(List<Vector2> centers, float radius, Color color, bool dashed, string? label)
    {
        var cam = _camera.Camera;
        int n = centers.Count;
        if (n == 0 || radius <= 0.05f) return;
        float px = ScreenRadius(centers[0], radius);
        if (px < 4f) return;
        int steps = Mathf.Clamp((int)(px * Mathf.Tau / (dashed ? 9f : 12f)), 24, 160);
        if (dashed && steps % 2 == 1) steps++;
        var area = GetViewportRect().Grow(40f);
        // The label sits on the highest point of the outline that is on screen, between the top bar and the bottom panel.
        var view = GetViewportRect();
        var labelArea = new Rect2(view.Position + new Vector2(60, 90), view.Size - new Vector2(120, 90 + Hud.BottomHeight + 40));
        float inside = radius * radius * 0.998f;
        Vector2? top = null;
        _segments.Clear();
        // Circles that can overlap are found through a grid of cells as wide as a diameter: a 500 unit army stays cheap.
        float cell = 2 * radius;
        _grid.Clear();
        for (int i = 0; i < n; i++)
        {
            var key = ((int)Mathf.Floor(centers[i].X / cell), (int)Mathf.Floor(centers[i].Y / cell));
            if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = new List<int>();
            list.Add(i);
        }
        for (int i = 0; i < n; i++)
        {
            var c = centers[i];
            _near.Clear();
            int cx = (int)Mathf.Floor(c.X / cell), cy = (int)Mathf.Floor(c.Y / cell);
            for (int gx = cx - 1; gx <= cx + 1; gx++)
                for (int gy = cy - 1; gy <= cy + 1; gy++)
                {
                    if (!_grid.TryGetValue((gx, gy), out var list)) continue;
                    foreach (int j in list)
                    {
                        if (j == i) continue;
                        float d = c.DistanceSquaredTo(centers[j]);
                        if (d < 4 * radius * radius) _near.Add((d, j));
                    }
                }
            _near.Sort((a, b) => a.D.CompareTo(b.D));
            Vector2 prevScreen = default;
            bool prevOk = false;
            for (int s = 0; s <= steps; s++)
            {
                float a = s * Mathf.Tau / steps;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                bool outside = true;
                foreach (var (_, j) in _near)
                    if (p.DistanceSquaredTo(centers[j]) < inside) { outside = false; break; }
                // On the drawn relief (biomes): a ring over a hill follows its slope instead of floating through it.
                var world = outside ? new Vector3(p.X, (World.Space ? 0f : GroundHeight.At(World.Map, p.X, p.Y)) + 0.06f, p.Y) : default;
                bool ok = outside && !cam.IsPositionBehind(world);
                var screen = ok ? cam.UnprojectPosition(world) : default;
                if (ok && prevOk && (!dashed || s % 2 == 0) && WorldOverlay.Clip(prevScreen, screen, area) is { } seg)
                {
                    _segments.Add(seg.A);
                    _segments.Add(seg.B);
                    if (labelArea.HasPoint(screen) && (top == null || screen.Y < top.Value.Y)) top = screen;
                }
                prevScreen = screen;
                prevOk = ok;
            }
        }
        if (_segments.Count < 2) return;
        var points = _segments.ToArray();
        // A soft halo of the ring's colour, a dark edge, then the line: read on grass, snow, sand and space alike.
        if (!dashed) DrawMultiline(points, new Color(color, 0.16f), 7f, true);
        DrawMultiline(points, new Color(0, 0, 0, dashed ? 0.3f : 0.45f), dashed ? 3f : 3.6f, true);
        DrawMultiline(points, new Color(color, dashed ? 0.7f : 0.95f), dashed ? 1.4f : 2f, true);
        if (label != null && top is { } t) Label(t + new Vector2(0, -6), label, color);
    }

    private float ScreenRadius(Vector2 center, float radius)
    {
        var cam = _camera.Camera;
        var a = new Vector3(center.X, 0, center.Y);
        var b = a + new Vector3(radius, 0, 0);
        if (cam.IsPositionBehind(a) || cam.IsPositionBehind(b)) return 100f;
        return cam.UnprojectPosition(a).DistanceTo(cam.UnprojectPosition(b));
    }

    private readonly List<Rect2> _labels = new();

    /// <summary>A label centred on <paramref name="at"/>, moved down past the labels already drawn this frame.</summary>
    private void Label(Vector2 at, string text, Color color)
    {
        var font = UiTheme.Bold;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 13);
        var pos = at - new Vector2(size.X / 2, 0);
        var box = new Rect2(pos - new Vector2(2, font.GetAscent(13)), size + new Vector2(4, 2));
        for (int i = 0; i < 6 && _labels.Any(r => r.Intersects(box)); i++)
        {
            pos.Y += box.Size.Y;
            box.Position += new Vector2(0, box.Size.Y);
        }
        _labels.Add(box);
        DrawStringOutline(font, pos, text, HorizontalAlignment.Left, -1, 13, 4, new Color(0.02f, 0.04f, 0.06f, 0.85f));
        DrawString(font, pos, text, HorizontalAlignment.Left, -1, 13, color);
    }

    // Target under the pointer ---------------------------------------------------------------------

    public const string InRangeText = "À portée";
    public const string OutOfRangeText = "Hors de portée";

    /// <summary>
    /// Brackets around an enemy under the pointer while attackers are selected, and whether they reach it: "À portée"
    /// (with how many of them when not all), "Hors de portée", or "Trop près" for a unit that cannot fire that close.
    /// </summary>
    private void DrawTargetVerdict(Entity target)
    {
        if (target.Owner < 0 || !_sim.AreEnemies(_player, target.Owner) || !Shown(target, out _)) return;
        if (_input.Mode is not (InputMode.Normal or InputMode.AttackMove)) return;
        int attackers = 0, reach = 0, tooClose = 0, hidden = 0;
        foreach (var id in _input.Selection)
        {
            if (_sim.Get(id) is not { Alive: true, Kind: EntityKind.Unit } u || u.Owner != _player || u.Theatre != target.Theatre) continue;
            var def = _sim.UnitDef(u);
            if (def.Damage <= 0 || def.CanGather) continue;
            attackers++;
            if (!CanSpot(u, def, target)) { hidden++; continue; }
            float d = EdgeDistance(u, target) - SimBridge.ToFloat(def.Radius) - TargetRadius(target);
            if (d <= Reach(u, def, target))
            {
                if (d < UnitSheet.MinRange(def)) tooClose++;
                else reach++;
            }
        }
        if (attackers == 0 || !World.Visuals.TryGetValue(target.Id, out var v)) return;
        TargetVerdict = reach == attackers ? InRangeText : reach > 0 ? $"{InRangeText} : {reach} sur {attackers}"
            : tooClose > 0 ? "Trop près" : hidden == attackers ? "Hors de vue (crête ou tempête)" : OutOfRangeText;
        var color = reach > 0 ? UiTheme.Good : UiTheme.Warning;
        var cam = _camera.Camera;
        var anchor = v.Root.Position + new Vector3(0, v.Flying ? EntityVisual.FlyHeight : v.Height * 0.5f, 0);
        if (cam.IsPositionBehind(anchor)) return;
        var c = cam.UnprojectPosition(anchor);
        float half = Mathf.Clamp(ScreenRadius(new Vector2(v.Root.Position.X, v.Root.Position.Z), System.Math.Max(v.Radius, v.Footprint / 2f) + 0.2f), 12f, 90f);
        Brackets(c, half, color);
        Label(c + new Vector2(0, -half - 8), TargetVerdict, color);
    }

    private void Brackets(Vector2 c, float half, Color color)
    {
        float arm = Mathf.Max(5f, half * 0.4f);
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            var corner = c + new Vector2(sx * half, sy * half);
            Vector2[] pts = [corner + new Vector2(-sx * arm, 0), corner, corner + new Vector2(0, -sy * arm)];
            DrawPolyline(pts, new Color(0, 0, 0, 0.5f), 3.6f, true);
            DrawPolyline(pts, color, 1.8f, true);
        }
    }

    /// <summary>Distance from a unit's centre to the target's centre (a unit) or the edge of its footprint, as the simulation measures it.</summary>
    private float EdgeDistance(Entity u, Entity target)
    {
        var p = SimBridge.ToWorld(u.Position);
        if (target.Kind == EntityKind.Unit) return p.DistanceTo(SimBridge.ToWorld(target.Position));
        int size = target.Kind == EntityKind.Building ? _sim.BuildingDef(target).Size : 1;
        float cx = Mathf.Clamp(p.X, target.TileX, target.TileX + size);
        float cz = Mathf.Clamp(p.Z, target.TileY, target.TileY + size);
        return new Vector2(p.X - cx, p.Z - cz).Length();
    }

    // The terrain rules of Simulation.ReachOf and CanSpot (biomes), mirrored for display: they are internal to the
    // simulation, so a change there (Sim/Simulation.Terrain.cs) must be made here too.

    /// <summary>Range against this target where both stand: a tile more from high ground, the storm's cap inside a sandstorm.</summary>
    private float Reach(Entity u, UnitDef def, Entity target)
    {
        float range = UnitSheet.Range(def);
        var c = _sim.Content;
        bool flies = def.Flying || target.Kind == EntityKind.Unit && _sim.UnitDef(target).Flying;
        if (range >= 2 && !flies && World.Map.HasRelief && (_sim.ElevationOf(u) - _sim.ElevationOf(target)) / c.HighGroundStep >= c.HighGroundRangeSteps) range += 1;
        if (_sim.StormsOn(u.Theatre) && (_sim.InStorm(u.Theatre, u.Position) || _sim.InStorm(target.Theatre, target.Position)))
            range = Mathf.Min(range, c.StormSightTiles);
        return range;
    }

    /// <summary>No ridge between them (unless one flies): the line of sight of the simulation.</summary>
    private bool CanSpot(Entity u, UnitDef def, Entity target)
    {
        var map = World.Map;
        if (!map.HasRelief || def.Flying || target.Kind == EntityKind.Unit && _sim.UnitDef(target).Flying) return true;
        var (tx, ty) = target.Kind == EntityKind.Building
            ? (target.TileX + _sim.BuildingDef(target).Size / 2, target.TileY + _sim.BuildingDef(target).Size / 2)
            : (target.Position.TileX, target.Position.TileY);
        return map.LineOfSight(u.Position.TileX, u.Position.TileY, tx, ty);
    }

    private float TargetRadius(Entity target) => target.Kind == EntityKind.Unit ? SimBridge.ToFloat(_sim.UnitDef(target).Radius) : 0f;
}
