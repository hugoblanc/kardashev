using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Client.Game;

/// <summary>
/// A match with several maps (theatres), lots 5a and 5b of docs/design/plan-technique-age2.md: one view per theatre,
/// one shown, a tab per map (<see cref="TheatreTabs"/>) and the F6 key to switch, one camera framing per theatre, and
/// the mock-up's cut (the last picture of the map left fades and zooms away under the HUD). A match with a single map
/// shows neither tabs nor key. The player shows only the maps it holds or has held: the orbit of an age 2 match is a
/// locked tab until the Planetary project opens it.
/// </summary>
public sealed partial class MatchScene
{
    /// <summary>Key of the orbital theatre (lot 3), drawn as a space board. --theatre orbit starts a real age 2 match there.</summary>
    public const string OrbitTheatre = GameContent.OrbitTheatre;
    /// <summary>--theatre orbit-test: a sandbox match with the real orbit and a few fleets spawned outside the rules.</summary>
    public const string OrbitSandbox = "orbit-test";
    /// <summary>
    /// --theatre solar: a sandbox match with three maps, the Earth, the real orbit and the real solar system of lot 3
    /// (its Forges and Swarms), a few ships on each space map, shown on the system. Until lot 4 opens the system in a
    /// real match, the only way to see it.
    /// </summary>
    public const string SolarSandbox = GameContent.SolarTheatre;
    /// <summary>
    /// --theatre galaxy: a sandbox match with four maps, the Earth, the real orbit and system with a few ships, and the
    /// real galaxy of lot 3 of plan-technique-age4.md opened to every player as the Grand Faisceau opens it (Citadel, two
    /// Replicators, arrival stock), shown on the galaxy. One player per seat of --players (2 to 8), on the galaxy of
    /// that many seats. Until lot 4 opens the galaxy from a start, the way to see it.
    /// </summary>
    public const string GalaxySandbox = GameContent.GalaxyTheatre;
    /// <summary>--theatre test: a sandbox match with an empty test map next to the Earth, drawn as terrain.</summary>
    public const string TestTheatre = "test";
    /// <summary>Next map the player may show; the tabs do the same with the mouse.</summary>
    public const Key SwitchKey = Key.F6;
    public const float CutSeconds = 1.1f, SettleSeconds = 1.5f;

    /// <summary>
    /// The match is a sandbox built for the map switch (--theatre test or orbit-test): spawned outside the rules, so it
    /// cannot be saved or replayed. A real match reaches the orbit with the planetary Project (lot 4).
    /// </summary>
    public bool TheatreSandbox => _sim.IsSandbox;

    private int _sandboxTheatre = -1;
    private readonly Dictionary<int, RtsCamera.ViewState> _cameraViews = new();
    private WorldEnvironment? _environment;
    private Godot.Environment? _groundEnvironment, _spaceEnvironment;
    private int _switchPending = -1;
    private ulong _switchAskedFrame;
    private TextureRect? _cut;
    private float _cutLeft, _cutScale;
    private (float From, float To, float Elapsed)? _settle;
    /// <summary>Where the camera looks once the asked map is shown (an alert, the guide), null for its last framing.</summary>
    private Vector3? _switchFocus;
    private Ui.TheatreTabs? _tabs;

    private Simulation CreateSimulation(MatchOptions o, GameContent content)
    {
        // A start that opens the map (--scenario systeme, --scenario galaxie) shows the real one: --theatre solar and
        // --theatre galaxy are their sandboxes otherwise.
        var start = Kardashev.Sim.Scenarios.ScenarioCatalog.Find(o.Scenario);
        bool realMap = o.Theatre == SolarSandbox && start is { SystemOpen: true } || o.Theatre == GalaxySandbox && start is { GalaxyOpen: true };
        if (o.Theatre is TestTheatre or OrbitSandbox or SolarSandbox or GalaxySandbox && !realMap) return CreateTheatreSandbox(o, content);
        if (o.Theatre != null && !content.Theatres.Contains(o.Theatre))
            GD.PushWarning($"--theatre {o.Theatre} inconnu ({string.Join(", ", content.Theatres.All.Select(d => d.Key))}, {OrbitSandbox}, {TestTheatre}) : la Terre");
        return o.Bench ? Simulation.CreateBench(o.ToSetup(), content) : Simulation.Create(o.ToSetup(), content);
    }

    /// <summary>
    /// Two players on an Earth with a headquarters each (CreateSandbox), and a second map: the real orbit with its Docks
    /// and Cargos (SandboxAddOrbit, lot 3), or an empty test map drawn as terrain; with --theatre solar, the orbit and
    /// then the solar system with its Forges and Swarms (SandboxAddSolar, lot 3 of age 3). Each side gets a few warships
    /// on each map but the Earth, far apart; on the Earth, an enemy stands on the tiles the player's fleet sees on the map
    /// shown, so the fog of each map is checked against the other. The space anchors stand far out on maps wider than
    /// the Earth (lot E1): an own probe on the map shown watches an open tile that the Earth also has, and the enemy
    /// stands on that tile of the Earth.
    /// </summary>
    private Simulation CreateTheatreSandbox(MatchOptions o, GameContent content)
    {
        bool galaxy = o.Theatre == GalaxySandbox;
        // The galaxy's side follows the Earth's (GalaxyMapGenerator.SideFor), so its sandbox keeps the size of the setup.
        int size = galaxy ? Math.Max(o.MapSize, MapSizes.Small) : o.Theatre == SolarSandbox ? 160 : 96;
        var sim = Simulation.CreateSandbox(galaxy ? Math.Clamp(o.Seats.Count, 2, MatchSetup.MaxPlayers) : 2, size, content, o.Seed);
        static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);
        for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit("worker", LocalPlayer, At(8 + i, 9));
        for (int i = 0; i < 3; i++) sim.SandboxSpawnUnit("infantry", LocalPlayer, At(8 + i, 11));
        for (int i = 0; i < 3; i++) sim.SandboxSpawnUnit("infantry", 1, At(80 + i, 83));

        int t;
        (int X, int Y) own;
        if (o.Theatre == TestTheatre)
        {
            t = sim.SandboxAddTheatre(96, 80);
            sim.SandboxSpawnBuilding("hq", LocalPlayer, 12, 12, t);
            sim.SandboxSpawnBuilding("hq", 1, 78, 62, t);
            own = (14, 14);
            SpawnFleets(sim, t, own, (80, 64), "infantry", "tank");
        }
        else
        {
            t = sim.SandboxAddOrbit();
            SpawnFleets(sim, t, DockTile(sim, t, LocalPlayer), DockTile(sim, t, 1), "fighter", "frigate");
            if (o.Theatre is SolarSandbox or GalaxySandbox)
            {
                t = sim.SandboxAddSolar();
                SpawnFleets(sim, t, DockTile(sim, t, LocalPlayer), DockTile(sim, t, 1), GameContent.CorvetteKey, GameContent.StellarFrigateKey);
            }
            if (galaxy) t = AddGalaxy(sim);
            own = DockTile(sim, t, LocalPlayer);
        }
        _sandboxTheatre = t;
        var watch = (X: Math.Min(own.X + 7, size - 6), Y: Math.Min(own.Y + 6, size - 6));
        if (o.Theatre != TestTheatre)
        {
            watch = WatchTile(sim, t, size);
            sim.SandboxSpawnUnit(SandboxProbe(sim, t), LocalPlayer, At(watch.X, watch.Y), t);
        }
        sim.SandboxSpawnUnit("infantry", 1, At(watch.X, watch.Y));
        return sim;
    }

    /// <summary>
    /// The galaxy of the sandbox: every player completes its Grand Faisceau and enters it as a real match would (its
    /// Citadel, two Replicators, the arrival stock); no warship yet (lot 6b), so our side gets a second probe beside
    /// its Citadel. Returns the galaxy's index.
    /// </summary>
    private static int AddGalaxy(Simulation sim)
    {
        foreach (var p in sim.Players)
        {
            sim.SandboxCompleteGreatBeam(p.Index);
            sim.SandboxOpenTheatre(p.Index, GameContent.GalaxyTheatre);
        }
        int t = sim.TheatreIndex(GameContent.GalaxyTheatre);
        var (x, y) = DockTile(sim, t, LocalPlayer);
        var map = sim.Theatres[t].Map;
        int sx = x < map.Width / 2 ? 1 : -1, sy = y < map.Height / 2 ? 1 : -1;
        sim.SandboxSpawnUnit(GameContent.GalacticProbeKey, LocalPlayer, FixVec2.TileCenter(x + sx * 6, y + sy * 6), t);
        return t;
    }

    /// <summary>The probe our side keeps on a space map of the sandbox, to watch the tile of <see cref="WatchTile"/>.</summary>
    public static string SandboxProbe(Simulation sim, int theatre) => sim.Theatres[theatre].Def.Key switch
    {
        GameContent.SolarTheatre => GameContent.SolarProbeKey,
        GameContent.GalaxyTheatre => GameContent.GalacticProbeKey,
        _ => GameContent.OrbitalProbeKey,
    };

    /// <summary>
    /// An open tile of a space map inside the Earth's bounds, nearest the Earth's centre, out of reach of the enemy
    /// anchor's guns: our probe watches it there, and an enemy stands on the same tile of the Earth.
    /// </summary>
    private static (int X, int Y) WatchTile(Simulation sim, int theatre, int earthSize)
    {
        var map = sim.Theatres[theatre].Map;
        var foe = DockTile(sim, theatre, 1);
        int c = earthSize / 2, reach = GameContent.AnchorRange + 6;
        for (int r = 0; r < c - 6; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    int x = c + dx, y = c + dy;
                    if ((x - foe.X) * (x - foe.X) + (y - foe.Y) * (y - foe.Y) <= reach * reach) continue;
                    if (OpenAround(map, x, y)) return (x, y);
                }
        return (c, c);
    }

    private static bool OpenAround(Kardashev.Sim.World.Map map, int x, int y)
    {
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                if (!map.InBounds(x + dx, y + dy) || !map.IsWalkable(x + dx, y + dy)) return false;
        return true;
    }

    /// <summary>
    /// Four light and two heavy units of ours beside our anchor, on its side toward the map's centre (space anchors stand
    /// near the edge) and clear of the workers it spawned; four light enemy ones beside theirs.
    /// </summary>
    private static void SpawnFleets(Simulation sim, int theatre, (int X, int Y) own, (int X, int Y) foe, string light, string heavy)
    {
        static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);
        var map = sim.Theatres[theatre].Map;
        int sx = own.X < map.Width / 2 ? 1 : -1, sy = own.Y < map.Height / 2 ? 1 : -1;
        int row = sim.Theatres[theatre].Def.Generator == TheatreGenerator.Ground ? 5 : 11;
        for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit(light, LocalPlayer, At(own.X + sx * (6 + i), own.Y + sy * row), theatre);
        for (int i = 0; i < 2; i++) sim.SandboxSpawnUnit(heavy, LocalPlayer, At(own.X + sx * (6 + 2 * i), own.Y + sy * (row + 2)), theatre);
        for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit(light, 1, At(foe.X - 4 + i, foe.Y - 4), theatre);
    }

    private static (int X, int Y) DockTile(Simulation sim, int theatre, int player)
    {
        var zone = sim.Theatres[theatre].StartZones[player];
        return (zone.AnchorX, zone.AnchorY);
    }

    /// <summary>Drawn as a space board, with the space sky and camera: the orbit and the solar system (the view picks the board by generator).</summary>
    private bool IsSpaceTheatre(int theatre) => _sim.Theatres[theatre].Def.Generator != TheatreGenerator.Ground;

    private int StartTheatre()
    {
        if (_sandboxTheatre >= 0) return _sandboxTheatre;
        // A real match opens on a map the player holds: --theatre orbit with a start before the orbit shows the Earth.
        if (_options.Theatre is { } key)
            for (int t = 0; t < _sim.Theatres.Count; t++)
                if (_sim.Theatres[t].Def.Key == key && _sim.Players[LocalPlayer].InTheatre(t)) return t;
        return Simulation.Ground;
    }

    /// <summary>
    /// First framing of a map: on the player's anchor there (the headquarters on Earth), else on one of its entities,
    /// else the centre. The Earth keeps exactly the framing of an age-1 match.
    /// </summary>
    private RtsCamera.ViewState StartView(int theatre)
    {
        var map = _sim.Theatres[theatre].Map;
        var size = new Vector2(map.Width, map.Height);
        var anchor = _sim.Theatres[theatre].Def.AnchorBuilding;
        var own = _sim.Entities.Where(e => e.Alive && e.Owner == LocalPlayer && e.Theatre == theatre).ToList();
        var home = own.FirstOrDefault(e => e.Kind == EntityKind.Building && _sim.BuildingDef(e).Key == anchor)
            ?? own.FirstOrDefault(e => e.Kind == EntityKind.Building) ?? own.FirstOrDefault();
        var focus = home != null ? SimBridge.ToWorld(home.Position) + new Vector3(3, 0, 4) : new Vector3(size.X / 2, 0, size.Y / 2);
        if (!IsSpaceTheatre(theatre)) return new(size, 11f, 52f, 400f, 0.09f, focus, 24f, null);
        if (_sim.Theatres[theatre].Def.Generator == TheatreGenerator.Solar)
        {
            // The system: the widest zoom takes in the whole board, planets and belt, as on the mock-up. The Forge stands
            // far out (lot E1): the first framing keeps it in view, leaning a little toward the Sun.
            var sun = new Vector3(size.X / 2, 0, size.Y / 2);
            if (home != null) focus += (sun - focus).LimitLength(14f);
            return new(size, 16f, 260f, 2000f, 0.05f, focus, 85f, null);
        }
        if (_sim.Theatres[theatre].Def.Generator == TheatreGenerator.Galaxy)
        {
            // The galaxy (272 to 496 tiles): the first framing takes in the Citadel and its three stars, leaning toward
            // the black hole; the widest zoom takes in the whole arm, far corners included,
            // like the system's.
            var hole = new Vector3(_sim.Theatres[theatre].Hub.X, 0, _sim.Theatres[theatre].Hub.Y);
            if (home != null) focus += (hole - focus).LimitLength(10f);
            return new(size, 16f, Mathf.Clamp(Mathf.Max(size.X, size.Y) * 1.3f, 340f, 650f), 2000f, 0.05f, focus, 72f, null);
        }
        // Space: a wider zoom range and a far plane deep enough for the globe and the stars, as on the mock-up's boards.
        float max = Mathf.Clamp(Mathf.Max(size.X, size.Y) * 0.75f, 52f, 170f);
        // Start close enough to read the ships (the orbit is 220 tiles wide); the wheel zooms out to the whole board.
        return new(size, 14f, max, 2000f, 0.05f, focus, Mathf.Min(max * 0.45f, 38f), null);
    }

    private void ReadyTheatres()
    {
        _environment = GetChildren().OfType<WorldEnvironment>().FirstOrDefault();
        _groundEnvironment = _environment?.Environment;
        ApplyEnvironment();
        if (!_views.Several) return;
        _tabs = _hud.AddTheatreTabs(CanShow, t => SwitchTheatre(t), (t, at) => SwitchTheatre(t, at));
        ReadyGovernors();
        var layer = new CanvasLayer { Name = "Cut", Layer = _ui.Layer - 1 };
        AddChild(layer);
        _cut = new TextureRect { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
        _cut.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_cut);
    }

    /// <summary>
    /// Whether the player may show this map: one it holds or has held (a lost map keeps its last seen state), every
    /// map in a sandbox (spawned outside the rules) and every map once the match is over or the player is out.
    /// Read from the rules, so that a loaded save agrees: everyone held the Earth, and the other maps open with the age
    /// that opens them (the Project for the orbit, or the start "orbite", which counts it as done).
    /// </summary>
    public bool CanShow(int theatre)
    {
        if (theatre < 0 || theatre >= _views.Views.Count) return false;
        var me = _sim.Players[LocalPlayer];
        return TheatreSandbox || theatre == Simulation.Ground || me.InTheatre(theatre) || me.Age >= _sim.Theatres[theatre].Def.Age || _sim.IsOver || me.Defeated
            || WatchCanShow(theatre);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode == SwitchKey && _views.Several)
        {
            NextTheatre();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>The next map the player may show, in content order (the Earth after the last one).</summary>
    public void NextTheatre()
    {
        int count = _views.Views.Count;
        for (int step = 1; step < count; step++)
        {
            int t = (_views.Current + step) % count;
            if (CanShow(t)) { SwitchTheatre(t); return; }
        }
    }

    /// <summary>
    /// Asks for another map, framed on <paramref name="focus"/> when given (an alert, the guide), else where the
    /// player left it. The HUD is hidden for one frame so the picture of the map left is taken without it; the
    /// switch itself happens on the next frame (<see cref="ProcessTheatres"/>). On the map already shown, the camera
    /// only moves. False when there is nothing to switch.
    /// </summary>
    public bool SwitchTheatre(int target, Vector3? focus = null)
    {
        bool ended = EndScreen is { MapMode: false };
        if (!_views.Several || ended || !CanShow(target) || _switchPending >= 0) return false;
        if (target == _views.Current)
        {
            if (focus is { } at) { Camera.JumpTo(at); _directorTarget = at; }
            return focus != null;
        }
        _switchPending = target;
        _switchFocus = focus;
        _switchAskedFrame = Engine.GetProcessFrames();
        _ui.Visible = false;
        return true;
    }

    /// <summary>A switch has been asked and not done yet.</summary>
    public bool Switching => _switchPending >= 0;
    /// <summary>The camera of the map just shown is still settling after the cut.</summary>
    public bool Settling => _settle != null;
    /// <summary>The sky and light in use: the game's own on Earth, the space one on a space board.</summary>
    public Godot.Environment? ShownEnvironment => _environment?.Environment;

    private void ProcessTheatres(double delta)
    {
        // The picture is taken one frame after the request, once a frame has been drawn without the HUD.
        if (_switchPending >= 0 && Engine.GetProcessFrames() > _switchAskedFrame)
        {
            int target = _switchPending;
            _switchPending = -1;
            var frame = NoWindow.Active ? null : GetViewport().GetTexture().GetImage();
            _ui.Visible = true;
            bool up = target > _views.Current;
            ShowTheatre(target);
            StartCut(frame, up);
        }
        AdvanceCut((float)delta);
        Governors?.Update();
    }

    private void ShowTheatre(int target)
    {
        _cameraViews[_views.Current] = Camera.SaveView();
        PlayerInput.LeaveTheatre();
        _views.Show(target);
        Camera.RestoreView(_cameraViews.TryGetValue(target, out var kept) ? kept : StartView(target));
        if (_switchFocus is { } focus) Camera.LookAtPoint(focus);
        _switchFocus = null;
        PlayerInput.EnterTheatre();
        ApplyEnvironment();
        _directorTarget = Camera.Focus;
    }

    /// <summary>The space sky while a space board is shown, the game's own sky on Earth.</summary>
    private void ApplyEnvironment()
    {
        if (_environment == null) return;
        bool space = _views.View.Space;
        if (space) _spaceEnvironment ??= SpaceBoard.Environment();
        _environment.Environment = space ? _spaceEnvironment : _groundEnvironment;
    }

    /// <summary>
    /// The mock-up's cut (game/prototypes/space/Boards/BoardProto.cs): the last picture of the map left stays under the
    /// HUD and grows (going down to an older map) or shrinks (going up) while it fades, and the camera of the new map
    /// starts from the matching zoom and settles.
    /// </summary>
    private void StartCut(Image? frame, bool up)
    {
        if (_cut == null) return;
        // Without a window nothing was drawn: the cut runs on an empty picture, the camera settles all the same.
        _cut.Texture = frame == null ? null : ImageTexture.CreateFromImage(frame);
        _cut.Visible = true;
        _cut.Modulate = Colors.White;
        _cut.Scale = Vector2.One;
        _cutLeft = CutSeconds;
        _cutScale = up ? 0.35f : 2.6f;
        float settle = Camera.Distance;
        float from = Mathf.Clamp(settle * (up ? 0.55f : 1.6f), Camera.MinDistance, Camera.MaxDistance);
        _settle = (from, settle, 0f);
        Camera.SetZoom(from);
    }

    private void AdvanceCut(float delta)
    {
        if (_settle is { } s)
        {
            float elapsed = s.Elapsed + delta;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, elapsed / SettleSeconds));
            Camera.SetZoom(Mathf.Lerp(s.From, s.To, k));
            _settle = k >= 1f ? null : (s.From, s.To, elapsed);
        }
        if (_cut is not { Visible: true } cut) return;
        _cutLeft -= delta;
        float t = 1f - Mathf.Clamp(_cutLeft / CutSeconds, 0f, 1f);
        cut.PivotOffset = cut.Size / 2;
        cut.Scale = Vector2.One * Mathf.Lerp(1f, _cutScale, t * (2 - t));
        float a = 1f - t;
        cut.Modulate = new Color(1, 1, 1, a * a * (3 - 2 * a));
        if (_cutLeft <= 0) cut.Visible = false;
    }
}
