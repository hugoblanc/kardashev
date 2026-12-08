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
/// A match with several maps (theatres), lot 5a of docs/design/plan-technique-age2.md: one view per theatre, one shown,
/// a switch by a provisional key (F6) and button, one camera framing per theatre, and the mock-up's cut (the last
/// picture of the map left fades and zooms away under the HUD). A match with a single map shows neither key nor button.
/// </summary>
public sealed partial class MatchScene
{
    /// <summary>Key of the orbital theatre (lot 3), drawn as a space board.</summary>
    public const string OrbitTheatre = "orbit";
    /// <summary>--theatre test: a sandbox match with an empty test map next to the Earth, drawn as terrain.</summary>
    public const string TestTheatre = "test";
    /// <summary>Provisional switch key, until the map tabs of lot 5b.</summary>
    public const Key SwitchKey = Key.F6;
    public const float CutSeconds = 1.1f, SettleSeconds = 1.5f;

    /// <summary>
    /// The match is a sandbox built for the map switch (--theatre test or orbit): spawned outside the rules, so it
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

    private Simulation CreateSimulation(MatchOptions o, GameContent content)
    {
        if (o.Theatre is TestTheatre or OrbitTheatre) return CreateTheatreSandbox(o, content);
        if (o.Theatre != null && o.Theatre != GameContent.GroundTheatre)
            GD.PushWarning($"--theatre {o.Theatre} inconnu ({GameContent.GroundTheatre}, {OrbitTheatre}, {TestTheatre}) : la Terre");
        return Simulation.Create(o.ToSetup(), content);
    }

    /// <summary>
    /// Two players on a 96-tile Earth with a headquarters each (CreateSandbox), and a second map: the real orbit with
    /// its Docks and Cargos (SandboxAddOrbit, lot 3), or an empty test map drawn as terrain. Each side gets a few
    /// warships there, far apart; on the Earth, an enemy stands on the tiles the player's fleet sees on the other map,
    /// so the fog of each map is checked against the other.
    /// </summary>
    private Simulation CreateTheatreSandbox(MatchOptions o, GameContent content)
    {
        var sim = Simulation.CreateSandbox(2, 96, content, o.Seed);
        static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);
        for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit("worker", LocalPlayer, At(8 + i, 9));
        for (int i = 0; i < 3; i++) sim.SandboxSpawnUnit("infantry", LocalPlayer, At(8 + i, 11));
        for (int i = 0; i < 3; i++) sim.SandboxSpawnUnit("infantry", 1, At(80 + i, 83));

        int t;
        (int X, int Y) own, foe;
        string light, heavy;
        if (o.Theatre == OrbitTheatre)
        {
            t = sim.SandboxAddOrbit();
            own = DockTile(sim, t, LocalPlayer);
            foe = DockTile(sim, t, 1);
            (light, heavy) = ("fighter", "frigate");
        }
        else
        {
            t = sim.SandboxAddTheatre(96, 80);
            sim.SandboxSpawnBuilding("hq", LocalPlayer, 12, 12, t);
            sim.SandboxSpawnBuilding("hq", 1, 78, 62, t);
            (own, foe) = ((14, 14), (80, 64));
            (light, heavy) = ("infantry", "tank");
        }
        _sandboxTheatre = t;
        for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit(light, LocalPlayer, At(own.X + 6 + i, own.Y + 5), t);
        for (int i = 0; i < 2; i++) sim.SandboxSpawnUnit(heavy, LocalPlayer, At(own.X + 6 + 2 * i, own.Y + 7), t);
        for (int i = 0; i < 4; i++) sim.SandboxSpawnUnit(light, 1, At(foe.X - 4 + i, foe.Y - 4), t);
        sim.SandboxSpawnUnit("infantry", 1, At(Math.Min(own.X + 7, 90), Math.Min(own.Y + 6, 90)));
        return sim;
    }

    private static (int X, int Y) DockTile(Simulation sim, int theatre, int player)
    {
        var zone = sim.Theatres[theatre].StartZones[player];
        return (zone.AnchorX, zone.AnchorY);
    }

    private bool IsSpaceTheatre(int theatre) => _sim.Theatres[theatre].Def.Key == OrbitTheatre;

    private int StartTheatre()
    {
        if (_sandboxTheatre >= 0) return _sandboxTheatre;
        if (_options.Theatre is { } key)
            for (int t = 0; t < _sim.Theatres.Count; t++)
                if (_sim.Theatres[t].Def.Key == key) return t;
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
        _hud.AddTheatreButton(NextTheatre);
        UpdateTheatreButton();
        var layer = new CanvasLayer { Name = "Cut", Layer = _ui.Layer - 1 };
        AddChild(layer);
        _cut = new TextureRect { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
        _cut.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_cut);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode == SwitchKey && _views.Several)
        {
            NextTheatre();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>The next map, in content order (the Earth after the last one).</summary>
    public void NextTheatre() => SwitchTheatre((_views.Current + 1) % _views.Views.Count);

    /// <summary>
    /// Asks for another map. The HUD is hidden for one frame so the picture of the map left is taken without it; the
    /// switch itself happens on the next frame (<see cref="ProcessTheatres"/>). False when there is nothing to switch.
    /// </summary>
    public bool SwitchTheatre(int target)
    {
        if (!_views.Several || EndScreen != null || target == _views.Current || target < 0 || target >= _views.Views.Count || _switchPending >= 0) return false;
        _switchPending = target;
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
            var frame = GetViewport().GetTexture().GetImage();
            _ui.Visible = true;
            bool up = target > _views.Current;
            ShowTheatre(target);
            StartCut(frame, up);
        }
        AdvanceCut((float)delta);
    }

    private void ShowTheatre(int target)
    {
        _cameraViews[_views.Current] = Camera.SaveView();
        PlayerInput.LeaveTheatre();
        _views.Show(target);
        Camera.RestoreView(_cameraViews.TryGetValue(target, out var kept) ? kept : StartView(target));
        PlayerInput.EnterTheatre();
        ApplyEnvironment();
        UpdateTheatreButton();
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

    private void UpdateTheatreButton()
    {
        int next = (_views.Current + 1) % _views.Views.Count;
        _hud.SetTheatreButton(_sim.Theatres[_views.Current].Def.Name, _sim.Theatres[next].Def.Name);
    }

    /// <summary>
    /// The mock-up's cut (game/prototypes/space/Boards/BoardProto.cs): the last picture of the map left stays under the
    /// HUD and grows (going down to an older map) or shrinks (going up) while it fades, and the camera of the new map
    /// starts from the matching zoom and settles.
    /// </summary>
    private void StartCut(Image frame, bool up)
    {
        if (_cut == null) return;
        _cut.Texture = ImageTexture.CreateFromImage(frame);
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
