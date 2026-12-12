using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Render;

/// <summary>
/// Mirrors one theatre (map) of the simulation in the 3D scene: one <see cref="EntityVisual"/> per entity of that
/// theatre, plus short-lived effects (shots, deaths, order markers) and the building placement ghost.
/// A match has one view per theatre (<see cref="TheatreViews"/>); only the shown one updates every frame.
/// </summary>
public sealed partial class WorldView : Node3D
{
    public static readonly Color OwnColor = new(0.35f, 1f, 0.55f);
    public static readonly Color EnemyColor = new(1f, 0.32f, 0.28f);
    public static readonly Color NeutralColor = new(1f, 0.86f, 0.35f);
    public static readonly Color PatrolColor = new(0.45f, 0.78f, 1f);
    /// <summary>Allied entities: selection ring and health bar.</summary>
    public static readonly Color AllyColor = new(0.40f, 0.85f, 1f);

    /// <summary>Selection and health colour of an entity seen by <paramref name="player"/>: own, ally, enemy or neutral.</summary>
    public static Color RelationColor(Kardashev.Sim.Simulation sim, int player, int owner) =>
        owner == player ? OwnColor : sim.AreEnemies(player, owner) ? EnemyColor : owner < 0 ? NeutralColor : AllyColor;

    public IReadOnlyDictionary<int, EntityVisual> Visuals => _visuals;
    /// <summary>
    /// Enemy buildings and resources that died out of sight: drawn as last seen until the player looks again,
    /// otherwise their disappearance would reveal a destruction the player did not witness.
    /// </summary>
    public IReadOnlyCollection<EntityVisual> Remembered => _remembered.Values;
    public FogOfWar Fog { get; private set; } = null!;
    /// <summary>Climate disasters' zones (biomes v2), on the Earth only.</summary>
    public DisasterView? Disasters { get; private set; }
    /// <summary>Index of the theatre this view draws, in <see cref="Simulation.Theatres"/>.</summary>
    public int Theatre { get; private set; }
    /// <summary>Drawn as a space board (<see cref="SpaceBoard"/> or <see cref="SolarBoard"/>, with the space sky) rather than terrain.</summary>
    public bool Space { get; private set; }
    public Kardashev.Sim.World.Map Map => _sim.Theatres[Theatre].Map;
    /// <summary>Debris fields of this map, on a map that keeps them (the orbit); null on the Earth.</summary>
    public DebrisView? Debris { get; private set; }
    /// <summary>The ruins of the galaxy, hidden once seen plundered (lot 6a); null on the other maps.</summary>
    public RuinView? Ruins { get; private set; }
    /// <summary>The neutral objectives of the Earth as the player knows them (M18); null on the other maps.</summary>
    public ObjectiveView? Objectives { get; private set; }
    /// <summary>Artillery shells in flight on this map, and their blasts.</summary>
    public ShellView Shells { get; private set; } = null!;

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private int _player;
    private readonly Dictionary<int, EntityVisual> _visuals = new();
    private readonly Dictionary<int, EntityVisual> _remembered = new();
    private readonly HashSet<int> _alive = new();
    private readonly HashSet<int> _screens = new();
    private readonly List<int> _toRemove = new();
    /// <summary>Units that went into a building since the last sync: they leave without a death.</summary>
    private readonly HashSet<int> _sheltered = new();
    private readonly HashSet<int> _selected = new();
    private readonly List<Effect> _effects = new();
    private Node3D? _ghost;
    private string? _ghostKey;
    private bool _ghostValid;
    private MeshInstance3D? _ghostFootprint;
    private MeshInstance3D _rallyFlag = null!;
    private float _time;
    private float _hiddenClock;

    private sealed class Effect
    {
        public required Node3D Node;
        public float Age;
        public required float Life;
        public System.Action<Effect, float>? Tick;
        public Vector3 Velocity;
    }

    public void Init(Simulation sim, MatchDriver driver, int player, bool revealAll, int theatre = Simulation.Ground, bool space = false)
    {
        _sim = sim;
        ModelFactory.OwnerNation = owner => ModelFactory.NationOf(sim, owner);
        _driver = driver;
        _player = player;
        Theatre = theatre;
        Space = space;
        Fog = new FogOfWar { Name = "Fog", Disabled = revealAll };
        Fog.Init(sim, player, theatre);
        var board = Board();
        AddChild(board);
        if (Generator == TheatreGenerator.Galaxy) _galaxyBoard = board;
        AddChild(Fog);
        if (!space && StormView.For(sim, theatre) is { } storms) AddChild(storms);
        if (!space && theatre == Simulation.Ground) AddChild(Disasters = DisasterView.Create(sim, player, Fog));
        if (!space && theatre == Simulation.Ground && sim.Objectives.Count > 0) AddChild(Objectives = ObjectiveView.Create(sim, player, Fog));
        // A site's name is drawn above the fog veil: it shows only once its tile has been seen (decision 78), else it
        // would tell where each opponent arrived.
        foreach (var label in System.Linq.Enumerable.OfType<Label3D>(board.FindChildren("SiteLabel", nameof(Label3D), true, false)))
            if (label.GetParent() is Node3D square) _siteLabels.Add((label, (int)square.Position.X, (int)square.Position.Z));
        foreach (var piece in System.Linq.Enumerable.OfType<Node3D>(board.GetChildren()))
            if (piece.HasMeta(GalaxyBoard.SeenWithin)) _hiddenScenery.Add((piece, piece.GetMeta(GalaxyBoard.SeenWithin).AsVector3()));
        if (sim.Theatres[theatre].Def.Key == Kardashev.Sim.Content.GameContent.GalaxyTheatre)
        {
            Ruins = new RuinView { Name = "Ruins" };
            Ruins.Init(sim, Fog, board);
            AddChild(Ruins);
        }
        Shells = new ShellView();
        Shells.Init(sim, driver, Fog, theatre, SpawnBlast);
        AddChild(Shells);
        if (WormholeView.Wanted(sim, theatre))
        {
            var wormholes = new WormholeView();
            AddChild(wormholes);
            wormholes.Init(sim, Fog, player, theatre);
        }
        if (sim.Theatres[theatre].Def.LeavesDebris)
        {
            Debris = new DebrisView();
            Debris.Init(sim, Fog, theatre);
            AddChild(Debris);
        }

        _rallyFlag = new MeshInstance3D { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var flag = new Node3D();
        var pole = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.03f, Height = 1.1f, RadialSegments = 6 };
        _rallyFlag.Mesh = pole;
        _rallyFlag.MaterialOverride = Palette.Mat(Palette.MetalLight);
        var cloth = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.45f, 0.28f, 0.03f) }, Position = new Vector3(0.24f, 0.38f, 0), MaterialOverride = Palette.TeamGlow(player) };
        _rallyFlag.AddChild(cloth);
        AddChild(_rallyFlag);
        Sync(0f);
    }

    /// <summary>
    /// What the map is drawn as, chosen by its generator: terrain, the orbit's board, the solar system's or the galaxy's.
    /// A generator without a board stops here rather than be drawn as another map.
    /// </summary>
    private Node3D Board() => !Space ? TerrainBuilder.Build(Map, Fog) : Generator switch
    {
        TheatreGenerator.Solar => SolarBoard.Build(_sim.Theatres[Theatre]),
        TheatreGenerator.Galaxy => GalaxyBoard.Build(_sim.Theatres[Theatre]),
        TheatreGenerator.Orbit => SpaceBoard.Build(Map, _sim.Theatres[Theatre].Sites, _player, p => Ui.Texts.PlayerName(_sim, p, _player)),
        _ => throw NoBoard(),
    };

    private TheatreGenerator Generator => _sim.Theatres[Theatre].Def.Generator;

    /// <summary>Whether <see cref="Board"/> can draw a map of this generator: every map of the game since lot 5a of plan-technique-age4.md.</summary>
    public static bool HasBoard(TheatreGenerator generator) =>
        generator is TheatreGenerator.Ground or TheatreGenerator.Orbit or TheatreGenerator.Solar or TheatreGenerator.Galaxy;

    private System.NotSupportedException NoBoard() =>
        new($"No board draws the {_sim.Theatres[Theatre].Def.Key} map (generator {Generator}): add its case to WorldView.Board and MinimapImage.");

    /// <summary>The minimap's picture of this map, one pixel per tile, drawn as the map itself is.</summary>
    public Godot.Image MinimapImage() => !Space ? TerrainBuilder.MinimapImage(Map) : Generator switch
    {
        TheatreGenerator.Solar => SolarBoard.MinimapImage(_sim.Theatres[Theatre]),
        TheatreGenerator.Galaxy => GalaxyBoard.MinimapImage(_sim.Theatres[Theatre]),
        TheatreGenerator.Orbit => SpaceBoard.MinimapImage(Map),
        _ => throw NoBoard(),
    };

    public void SetSelection(IEnumerable<int> ids)
    {
        _selected.Clear();
        foreach (var id in ids) _selected.Add(id);
    }

    private readonly List<(Label3D Label, int X, int Y)> _siteLabels = new();
    /// <summary>Scenery still hidden, with the disk (centre x, y and radius in tiles) whose first explored tile reveals it.</summary>
    private readonly List<(Node3D Piece, Vector3 Disk)> _hiddenScenery = new();

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        float dt = (float)delta;
        _time += dt;
        if (!IsVisibleInTree())
        {
            // Not shown: memories (enemy buildings seen, ruins) at 2 Hz, models and effects untouched.
            _hiddenClock += dt;
            if (_hiddenClock < 0.5f) return;
            dt = _hiddenClock;
            _hiddenClock = 0;
        }
        Sync(dt);
        foreach (var (label, x, y) in _siteLabels) label.Visible = Fog.IsExplored(x, y);
        RevealScenery();
        ShowSiphons();
        UpdateEffects(dt);
        LastUpdateMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private Node3D? _galaxyBoard;
    private int _siphonsShown;
    private readonly System.Collections.Generic.HashSet<int> _siphonsSeen = new();

    /// <summary>
    /// The galaxy's stars being siphoned or gone out (lot 6e), redrawn only when one of them changed state. A star going out
    /// shows to everyone; an opponent's siphon only once its star was seen being siphoned, and from then on.
    /// </summary>
    private void ShowSiphons()
    {
        if (_galaxyBoard == null) return;
        var stars = _sim.Theatres[Theatre].Stars;
        int signature = 0;
        foreach (var s in _sim.Siphons)
            if (s.Theatre == Theatre && SiphonShown(s, stars[s.Star])) signature = signature * 31 + s.Star * 3 + (s.Extinct ? 2 : 1);
        if (signature == _siphonsShown) return;
        _siphonsShown = signature;
        foreach (var s in _sim.Siphons)
            if (s.Theatre == Theatre && SiphonShown(s, stars[s.Star])) GalaxyBoard.ShowSiphon(_galaxyBoard, s.Star, stars[s.Star], s.Extinct);
    }

    private bool SiphonShown(Kardashev.Sim.StarSiphon s, Kardashev.Sim.World.StarDisk star)
    {
        if (s.Extinct || !_sim.AreEnemies(_player, s.Player) || _siphonsSeen.Contains(s.Star)) return true;
        if (!Fog.IsVisible(star.Centre.TileX, star.Centre.TileY)) return false;
        _siphonsSeen.Add(s.Star);
        return true;
    }

    /// <summary>A piece of scenery shows once a tile of its disk has been explored, and stays: explored never reverts.</summary>
    private void RevealScenery()
    {
        for (int i = _hiddenScenery.Count - 1; i >= 0; i--)
        {
            var (piece, disk) = _hiddenScenery[i];
            if (!AnyExplored(disk)) continue;
            piece.Visible = true;
            _hiddenScenery.RemoveAt(i);
        }
    }

    /// <summary>Whether the centre or one of twelve points of the rim (and of the half rim) of the disk has been explored.</summary>
    private bool AnyExplored(Vector3 disk)
    {
        if (Fog.IsExplored((int)disk.X, (int)disk.Y)) return true;
        for (int k = 0; k < 12; k++)
        {
            float a = Mathf.Tau * k / 12;
            foreach (float r in new[] { disk.Z, disk.Z / 2 })
                if (Fog.IsExplored((int)(disk.X + Mathf.Cos(a) * r), (int)(disk.Y + Mathf.Sin(a) * r))) return true;
        }
        return false;
    }

    /// <summary>CPU time of the last visual update (models, effects), read by the --perf probe.</summary>
    public static double LastUpdateMs { get; private set; }

    /// <summary>The theatre is shown again: fog and models catch up at once.</summary>
    public void Resync()
    {
        _hiddenClock = 0;
        Fog.Refresh();
        Sync(0f);
    }

    private void Sync(float dt)
    {
        _alive.Clear();
        FindScreens();
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Theatre != Theatre) continue;
            _alive.Add(e.Id);
            // A unit that turned rogue (Simulation.AiDrift.cs) changes owner: its model takes the new colour.
            if (_visuals.TryGetValue(e.Id, out var v) && v.Owner != e.Owner)
            {
                v.Root.QueueFree();
                _visuals.Remove(e.Id);
                v = null;
            }
            if (v == null)
            {
                v = new EntityVisual(_sim, e);
                _visuals[e.Id] = v;
                AddChild(v.Root);
            }
            // Remembered enemy buildings and explored resources keep their last seen state:
            // updating them would show production, strikes or damage through the fog.
            if (Fog.InSight(e)) v.Update(_sim, _driver, e, dt, _time, _screens.Contains(e.Id), WallLinksOf(e));
            bool visible = Fog.CanSee(e);
            v.Root.Visible = visible;
            bool sel = _selected.Contains(e.Id) && visible;
            v.SetSelected(sel, RelationColor(_sim, _player, e.Owner));
        }
        _toRemove.Clear();
        foreach (var id in _visuals.Keys) if (!_alive.Contains(id)) _toRemove.Add(id);
        foreach (var id in _toRemove)
        {
            var v = _visuals[id];
            _visuals.Remove(id);
            if (_sheltered.Remove(id) || ReplacedByGate(v)) { v.Root.QueueFree(); continue; }
            if (v.Root.Visible && v.Kind != EntityKind.Unit && !SeenNow(v))
            {
                v.SetSelected(false, OwnColor);
                _remembered[id] = v;
                continue;
            }
            // A theatre not shown plays no death effect: nobody would see it, and it would still be running when shown.
            if (v.Root.Visible && v.Kind != EntityKind.ResourceNode && IsVisibleInTree())
            {
                SpawnDeath(v);
                LeaveRemains(v);
            }
            else v.Root.QueueFree();
        }
        ForgetRememberedInSight();
    }

    /// <summary>
    /// A wall or gate: the sides of its tile where another of its owner stands and is seen (an arm reaching toward a wall
    /// hidden in the fog would give it away). 0 for any other entity.
    /// </summary>
    private int WallLinksOf(Entity e)
    {
        if (e.Kind != EntityKind.Building || !_sim.IsFortification(e)) return 0;
        int links = 0;
        var map = Map;
        (int Dx, int Dy, int Bit)[] sides = [(1, 0, Models.WallLinks.East), (-1, 0, Models.WallLinks.West), (0, 1, Models.WallLinks.South), (0, -1, Models.WallLinks.North)];
        foreach (var (dx, dy, bit) in sides)
        {
            int x = e.TileX + dx, y = e.TileY + dy;
            if (map.InBounds(x, y) && _sim.Get(map.GetOccupant(x, y)) is { } n && n.Owner == e.Owner && _sim.IsFortification(n) && Fog.CanSee(n)) links |= bit;
        }
        return links;
    }

    /// <summary>A stretch of wall pulled down for a gate (Simulation.Fortifications.cs): it goes without a death.</summary>
    private bool ReplacedByGate(EntityVisual v)
    {
        // Out of sight, an enemy wall stays as last seen, whatever stands there now.
        if (v.Key != GameContent.WallKey || !SeenNow(v)) return false;
        int x = Mathf.FloorToInt(v.Root.Position.X), y = Mathf.FloorToInt(v.Root.Position.Z);
        return Map.InBounds(x, y) && _sim.Get(Map.GetOccupant(x, y)) is { } g && _sim.IsGate(g) && g.Owner == v.Owner;
    }

    private bool SeenNow(EntityVisual v) =>
        v.Owner == _player || (v.Owner >= 0 && !_sim.AreEnemies(_player, v.Owner))
        || Fog.IsVisible(Mathf.FloorToInt(v.Root.Position.X), Mathf.FloorToInt(v.Root.Position.Z));

    /// <summary>Whether a remembered building or resource covers part of this square of tiles.</summary>
    public bool RememberedOverlaps(int tileX, int tileY, int size)
    {
        foreach (var v in _remembered.Values)
        {
            int x0 = Mathf.FloorToInt(v.Root.Position.X - v.Footprint / 2f), y0 = Mathf.FloorToInt(v.Root.Position.Z - v.Footprint / 2f);
            if (x0 < tileX + size && tileX < x0 + v.Footprint && y0 < tileY + size && tileY < y0 + v.Footprint) return true;
        }
        return false;
    }

    private void ForgetRememberedInSight()
    {
        _toRemove.Clear();
        foreach (var (id, v) in _remembered) if (Fog.Disabled || SeenNow(v)) _toRemove.Add(id);
        foreach (var id in _toRemove)
        {
            _remembered[id].Root.QueueFree();
            _remembered.Remove(id);
        }
    }

    /// <summary>
    /// Resource nodes with a gatherer just north of them: the camera looks north, so the tree hides the worker
    /// and its model fades (<see cref="ModelState.Screening"/>).
    /// </summary>
    private void FindScreens()
    {
        _screens.Clear();
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Theatre != Theatre || e.Kind != EntityKind.Unit || e.Order != OrderKind.Gather) continue;
            if (!Fog.CanSee(e)) continue;  // a fading tree must not give away a worker hidden in the fog
            if (_sim.Get(e.TargetId) is not { Kind: EntityKind.ResourceNode } node) continue;
            var d = e.Position - node.Position;
            if (d.Y < Kardashev.Sim.Math.Fix.Zero && d.LengthSquared() < Kardashev.Sim.Math.Fix.FromInt(4)) _screens.Add(node.Id);
        }
    }

    /// <summary>Shots and other per-tick events. Call before the next sync so dead targets still have a position.</summary>
    public void HandleEvents(List<SimEvent> events)
    {
        if (!IsVisibleInTree()) return;
        foreach (var ev in events)
        {
            // Gone into a building, not dead: its visual leaves without a death (Simulation.Garrison.cs).
            if (ev.Type == SimEventType.Sheltered) { _sheltered.Add(ev.A); continue; }
            // Gone into a Portal (Simulation.Portals.cs): it leaves without a death, and comes back as a new visual.
            if (ev.Type == SimEventType.PortalEntered) { _sheltered.Add(ev.A); continue; }
            if (ev.Type is not (SimEventType.Attack or SimEventType.Healed)) continue;
            if (!_visuals.TryGetValue(ev.A, out var from) || !_visuals.TryGetValue(ev.B, out var to)) continue;
            // A shell is drawn in flight and where it lands (ShellView), not as a beam to each unit of its blast.
            if (ev.Type == SimEventType.Attack && from.Kind == EntityKind.Unit && _sim.Content.Units[from.Key].ShellSpeed > Kardashev.Sim.Math.Fix.Zero) continue;
            if (!from.Root.Visible && !to.Root.Visible) continue;
            // A care shows only where its giver is seen: a camouflaged repairer would give itself away (Simulation.Camouflage.cs).
            if (ev.Type == SimEventType.Healed && !from.Root.Visible) continue;
            if (ev.Type == SimEventType.Healed) SpawnHeal(to); else SpawnShot(from, to);
        }
    }

    // Effects -----------------------------------------------------------------------------------

    // Shared by every shot: a burst of fire spawns dozens a second, each only scales its node.
    private static readonly BoxMesh ShotBeam = new() { Size = Vector3.One };
    private static readonly SphereMesh ShotBall = new() { Radius = 1f, Height = 2f, RadialSegments = 8, Rings = 4 };
    private readonly Dictionary<(int Owner, bool Hot), StandardMaterial3D> _shotMats = new();

    /// <summary>The material of a shooter's shots: its team colour, the impact hotter.</summary>
    private StandardMaterial3D ShotMat(int owner, bool hot)
    {
        if (_shotMats.TryGetValue((owner, hot), out var m)) return m;
        // The streak is opaque and plainly the team's colour (an additive glow turns every colour white on the grass);
        // the impact glows.
        var team = Palette.TeamColor(owner);
        return _shotMats[(owner, hot)] = hot ? Palette.Glow(team.Lightened(0.45f), 1.8f) : Palette.Unshaded(team.Lightened(0.2f), transparent: false);
    }

    /// <summary>
    /// A streak from the muzzle to the target in the shooter's team colour (who fires at whom, readable in a melee), a
    /// flash at the muzzle and a burst at the impact; the width and the life still tell the weapon (manques-genre.md, 7).
    /// </summary>
    private void SpawnShot(EntityVisual from, EntityVisual to)
    {
        var target = to.Root.Position + new Vector3(0, to.Flying ? EntityVisual.FlyHeight : Mathf.Min(to.Height * 0.45f, 0.9f), 0);
        var start = from.MuzzlePoint;
        (float width, float life, float burst) style = ModelFactory.Family(from.Key) switch
        {
            // Wide and lasting enough to be caught in a melee seen from the default zoom (most units fire once a second).
            "worker" => (0f, 0.1f, 0.12f),
            "infantry" => (0.07f, 0.24f, 0.18f),
            "tank" => (0.12f, 0.3f, 0.3f),
            "drone" => (0.07f, 0.22f, 0.18f),
            "artillery" => (0.15f, 0.38f, 0.5f),
            // A long, thin streak that lingers: the marksman's shot reads apart from the rifles.
            "sniper" => (0.05f, 0.42f, 0.16f),
            "recon" => (0.06f, 0.2f, 0.16f),
            "antiair" => (0.08f, 0.2f, 0.2f),
            _ => (0.08f, 0.24f, 0.22f),
        };
        // A shooter hidden in the fog does not give its team away: its shot comes in a neutral grey.
        int team = from.Root.Visible ? from.Owner : -1;
        var beamMat = ShotMat(team, false);
        if (style.width > 0)
        {
            float len = start.DistanceTo(target);
            if (len < 0.05f) return;
            var beam = new MeshInstance3D { Mesh = ShotBeam, MaterialOverride = beamMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(beam);
            beam.Position = (start + target) / 2;
            beam.LookAt(target, Mathf.Abs((target - start).Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up);
            float w = style.width;
            beam.Scale = new Vector3(w, w, len);
            AddEffect(beam, style.life, (fx, t) => fx.Node.Scale = new Vector3(w * (1 - t), w * (1 - t), len));
            var muzzle = Ball(start, beamMat, w * 2.2f);
            AddEffect(muzzle, 0.08f, (fx, t) => fx.Node.Scale = Vector3.One * (w * 2.2f * (1f - t)));
        }
        // The impact: a hot burst that swells and vanishes.
        float r = style.burst;
        var burst = Ball(target, ShotMat(team, true), r);
        AddEffect(burst, Mathf.Max(0.18f, style.life * 1.4f), (fx, t) => fx.Node.Scale = Vector3.One * (r * (0.5f + 1.1f * t) * (1f - t * t)));
    }

    private MeshInstance3D Ball(Vector3 at, Material mat, float radius)
    {
        var m = new MeshInstance3D { Mesh = ShotBall, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = at, Scale = Vector3.One * radius };
        AddChild(m);
        return m;
    }

    /// <summary>Where a shell lands: a flash, and a ring the size of its blast that fades, so the zone it covers reads.</summary>
    private void SpawnBlast(Vector3 at, float radius, bool seen)
    {
        if (!seen || !IsVisibleInTree()) return;
        var color = new Color(1f, 0.5f, 0.2f);
        var flash = Flash(at + new Vector3(0, 0.2f, 0), color, 0.35f);
        AddEffect(flash, 0.35f, (fx, t) => fx.Node.Scale = Vector3.One * (0.6f + 1.4f * t));
        var ringMat = Palette.Unshaded(new Color(1f, 0.55f, 0.25f, 0.7f));
        var ring = new MeshInstance3D
        {
            Mesh = Kardashev.Client.Render.Models.ModelKit.CachedTorus(0.9f, 1f),
            MaterialOverride = ringMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = at, Scale = new Vector3(radius, 1, radius),
        };
        AddChild(ring);
        AddEffect(ring, 0.6f, (fx, t) => ringMat.AlbedoColor = new Color(1f, 0.55f, 0.25f, 0.7f * (1 - t)));
    }

    /// <summary>A soft green glow rising from the soldier a medic just healed: never mistaken for a shot.</summary>
    private void SpawnHeal(EntityVisual patient)
    {
        var at = patient.Root.Position + new Vector3(0, Mathf.Min(patient.Height * 0.5f, 0.6f), 0);
        var glow = Flash(at, new Color(0.45f, 1f, 0.55f), 0.12f);
        AddEffect(glow, 0.6f, (fx, t) =>
        {
            fx.Node.Position = at + new Vector3(0, t * 0.5f, 0);
            fx.Node.Scale = Vector3.One * (1f - 0.7f * t);
        });
    }

    private MeshInstance3D Flash(Vector3 at, Color color, float radius)
    {
        var m = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 8, Rings = 4 },
            MaterialOverride = Palette.Glow(color, 2.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = at,
        };
        AddChild(m);
        return m;
    }

    private void SpawnDeath(EntityVisual v)
    {
        bool big = v.Kind == EntityKind.Building;
        var center = v.Root.Position + new Vector3(0, big ? 0.8f : (v.Flying ? EntityVisual.FlyHeight : 0.3f), 0);
        var flash = Flash(center, new Color(1f, 0.6f, 0.25f), big ? 1.2f : IsPerson(v) ? 0.15f : 0.35f);
        AddEffect(flash, big ? 0.6f : 0.35f, (fx, t) =>
        {
            fx.Node.Scale = Vector3.One * (0.5f + t * 1.5f);
            ((StandardMaterial3D)((MeshInstance3D)fx.Node).MaterialOverride).AlbedoColor = new Color(1f, 0.6f, 0.25f) * 2.5f * (1 - t);
        });

        var rng = new RandomNumberGenerator { Seed = (ulong)v.Id };
        int debris = big ? 18 : IsPerson(v) ? 0 : 7;  // people fall (LeaveRemains), they do not burst into cubes
        var debrisMat = Palette.Mat(v.Owner >= 0 ? Palette.TeamColor(v.Owner).Darkened(0.3f) : Palette.Metal);
        for (int i = 0; i < debris; i++)
        {
            float s = big ? rng.RandfRange(0.12f, 0.3f) : rng.RandfRange(0.05f, 0.1f);
            var cube = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One * s }, MaterialOverride = i % 2 == 0 ? debrisMat : Palette.Mat(Palette.Asphalt), Position = center };
            AddChild(cube);
            var vel = new Vector3(rng.RandfRange(-1, 1), rng.RandfRange(1.5f, 3.2f), rng.RandfRange(-1, 1)) * (big ? 2.2f : 1.4f);
            var fx = AddEffect(cube, big ? 1.4f : 0.8f, (e, t) =>
            {
                e.Velocity += new Vector3(0, -9.8f, 0) * (float)GetProcessDeltaTime();
                var p = e.Node.Position + e.Velocity * (float)GetProcessDeltaTime();
                if (p.Y < 0.05f) { p.Y = 0.05f; e.Velocity *= 0.4f; }
                e.Node.Position = p;
                e.Node.RotateX(0.2f);
                if (t > 0.7f) e.Node.Scale = Vector3.One * (1 - (t - 0.7f) / 0.3f);
            });
            fx.Velocity = vel;
        }
        if (big)
            for (int i = 0; i < 6; i++)
            {
                var dust = new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.6f, Height = 1.2f, RadialSegments = 8, Rings = 4 },
                    MaterialOverride = Palette.Unshaded(new Color(0.45f, 0.42f, 0.4f, 0.55f)),
                    Position = v.Root.Position + new Vector3(rng.RandfRange(-1, 1), 0.4f, rng.RandfRange(-1, 1)),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(dust);
                AddEffect(dust, 2.0f, (e, t) =>
                {
                    e.Node.Scale = Vector3.One * (0.6f + t * 1.6f);
                    e.Node.Position += new Vector3(0, 0.4f * (float)GetProcessDeltaTime(), 0);
                    ((StandardMaterial3D)((MeshInstance3D)e.Node).MaterialOverride).AlbedoColor = new Color(0.45f, 0.42f, 0.4f, 0.55f * (1 - t));
                });
            }
    }

    /// <summary>Ground marker for an order: a ring that shrinks and fades.</summary>
    public void SpawnMarker(Vector3 at, Color color)
    {
        var ring = new MeshInstance3D
        {
            Mesh = ModelFactory.CachedTorus(0.42f, 0.5f),
            MaterialOverride = Palette.Unshaded(new Color(color, 0.95f), noDepth: true),
            Position = new Vector3(at.X, GroundHeight.At(Map, at.X, at.Z) + 0.08f, at.Z),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(ring);
        AddEffect(ring, 0.6f, (fx, t) =>
        {
            fx.Node.Scale = Vector3.One * (1.3f - t);
            ((StandardMaterial3D)((MeshInstance3D)fx.Node).MaterialOverride).AlbedoColor = new Color(color, 0.95f * (1 - t));
        });
    }

    private Effect AddEffect(Node3D node, float life, System.Action<Effect, float>? tick)
    {
        var fx = new Effect { Node = node, Life = life, Tick = tick };
        _effects.Add(fx);
        return fx;
    }

    private void UpdateEffects(float dt)
    {
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var fx = _effects[i];
            fx.Age += dt;
            float t = Mathf.Clamp(fx.Age / fx.Life, 0f, 1f);
            fx.Tick?.Invoke(fx, t);
            if (fx.Age >= fx.Life)
            {
                fx.Node.QueueFree();
                _effects.RemoveAt(i);
            }
        }
    }

    // Placement ghost and rally flag ----------------------------------------------------------------

    public void ShowGhost(string key, int tileX, int tileY, int size, bool valid)
    {
        if (_ghostKey != key)
        {
            HideGhost();
            _ghost = ModelFactory.Building(key, _player);
            _ghostKey = key;
            AddChild(_ghost);
            _ghostFootprint = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size, 0.06f, size) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_ghostFootprint);
        }
        if (_ghostValid != valid || _ghostFootprint!.MaterialOverride == null)
        {
            _ghostValid = valid;
            var color = valid ? new Color(0.3f, 1f, 0.45f, 0.45f) : new Color(1f, 0.25f, 0.2f, 0.5f);
            ApplyGhostMaterial(_ghost!, Palette.Unshaded(color));
            _ghostFootprint!.MaterialOverride = Palette.Unshaded(new Color(color, 0.35f));
        }
        var center = new Vector3(tileX + size / 2f, 0, tileY + size / 2f);
        center.Y = Space ? 0f : GroundHeight.At(Map, center.X, center.Z);
        _ghost!.Position = center;
        _ghostFootprint.Position = center + new Vector3(0, 0.05f, 0);
    }

    private static void ApplyGhostMaterial(Node node, Material mat)
    {
        if (node is MeshInstance3D mi) { mi.MaterialOverride = mat; mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
        if (node is CpuParticles3D p) p.Visible = false;
        foreach (var c in node.GetChildren()) ApplyGhostMaterial(c, mat);
    }

    /// <summary>The building being placed and the centre of its footprint, null when none (its range ring, RangeRings).</summary>
    public (string Key, Vector3 Center)? Ghost => _ghost != null && _ghostKey != null ? (_ghostKey, _ghost.Position) : null;

    private readonly List<MeshInstance3D> _lineTiles = new();
    private Material? _lineValid, _lineInvalid;

    /// <summary>A wall line being drawn: one footprint per tile, green where a site can go, red where the line skips.</summary>
    public void ShowWallLine(IReadOnlyList<(int X, int Y, bool Valid)> tiles)
    {
        _lineValid ??= Palette.Unshaded(new Color(0.3f, 1f, 0.45f, 0.4f));
        _lineInvalid ??= Palette.Unshaded(new Color(1f, 0.25f, 0.2f, 0.4f));
        while (_lineTiles.Count < tiles.Count)
        {
            var box = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.92f, 0.06f, 0.92f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(box);
            _lineTiles.Add(box);
        }
        for (int i = 0; i < _lineTiles.Count; i++)
        {
            var box = _lineTiles[i];
            box.Visible = i < tiles.Count;
            if (!box.Visible) continue;
            var (x, y, valid) = tiles[i];
            var c = new Vector3(x + 0.5f, 0, y + 0.5f);
            c.Y = (Space ? 0f : GroundHeight.At(Map, c.X, c.Z)) + 0.05f;
            box.Position = c;
            box.MaterialOverride = valid ? _lineValid : _lineInvalid;
        }
    }

    /// <summary>Tiles of the wall line shown, valid or not (the self-test reads it).</summary>
    public int WallLineShown => _lineTiles.Count(t => t.Visible);

    public void HideWallLine()
    {
        foreach (var t in _lineTiles) t.Visible = false;
    }

    public void HideGhost()
    {
        HideWallLine();
        _ghost?.QueueFree();
        _ghostFootprint?.QueueFree();
        _ghost = null;
        _ghostFootprint = null;
        _ghostKey = null;
    }

    public void ShowRally(Vector3? at)
    {
        _rallyFlag.Visible = at.HasValue;
        if (at is { } p) _rallyFlag.Position = new Vector3(p.X, GroundHeight.At(Map, p.X, p.Z) + 0.55f, p.Z);
    }
}
