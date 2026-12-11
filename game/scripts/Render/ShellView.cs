using System.Collections.Generic;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;

namespace Kardashev.Client.Render;

/// <summary>
/// The shells of one map in flight (Simulation.Shells): a glowing ball on an arc from the gun to where its target stood,
/// then, where it lands, a flash and a ring the size of the blast, so that the player sees the zone a shell covers and
/// learns to spread out. Drawn only where the player has sight, like a shot.
/// </summary>
public sealed partial class ShellView : Node3D
{
    private const float ArcPerTile = 0.18f;
    private static readonly Color ShellColor = new(1f, 0.55f, 0.2f);
    private static readonly SphereMesh BallMesh = new() { Radius = 0.11f, Height = 0.22f, RadialSegments = 8, Rings = 4 };
    private static readonly StandardMaterial3D BallMat = Palette.Glow(ShellColor, 3f);

    private Simulation _sim = null!;
    private MatchDriver _driver = null!;
    private FogOfWar _fog = null!;
    private int _theatre;
    private System.Action<Vector3, float, bool> _landed = null!;
    private readonly Dictionary<int, (MeshInstance3D Ball, ShellFlight Flight)> _flying = new();
    private readonly HashSet<int> _alive = new();
    private readonly List<int> _gone = new();

    /// <param name="landed">Draws a blast: where, its radius in tiles, and whether the player sees it.</param>
    public void Init(Simulation sim, MatchDriver driver, FogOfWar fog, int theatre, System.Action<Vector3, float, bool> landed)
    {
        _sim = sim;
        _driver = driver;
        _fog = fog;
        _theatre = theatre;
        _landed = landed;
        Name = "Shells";
    }

    /// <summary>Shells drawn now (selftest).</summary>
    public int Flying => _flying.Count;

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        _alive.Clear();
        float now = _sim.Tick + _driver.Alpha;
        foreach (var s in _sim.Shells)
        {
            if (s.Theatre != _theatre) continue;
            _alive.Add(s.Id);
            if (!_flying.TryGetValue(s.Id, out var shown))
            {
                var ball = new MeshInstance3D { Mesh = BallMesh, MaterialOverride = BallMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(ball);
                _flying[s.Id] = shown = (ball, s);
            }
            Place(shown.Ball, s, now);
        }
        _gone.Clear();
        foreach (var id in _flying.Keys) if (!_alive.Contains(id)) _gone.Add(id);
        foreach (var id in _gone)
        {
            var (ball, s) = _flying[id];
            ball.QueueFree();
            _flying.Remove(id);
            var radius = SimBridge.ToFloat(_sim.Content.Units[s.UnitDef].SplashRadius);
            _landed(SimBridge.ToWorld(s.To, 0.1f), radius, Sees(s.To));
        }
    }

    private void Place(MeshInstance3D ball, ShellFlight s, float now)
    {
        float span = Mathf.Max(1, s.ImpactTick - s.FireTick);
        float t = Mathf.Clamp((now - s.FireTick) / span, 0f, 1f);
        var from = SimBridge.ToWorld(s.From, 0.6f);
        var to = SimBridge.ToWorld(s.To, 0.1f);
        float arc = from.DistanceTo(to) * ArcPerTile;
        var at = from.Lerp(to, t) + new Vector3(0, 4f * arc * t * (1 - t), 0);
        ball.Position = at;
        ball.Visible = _fog.Disabled || _fog.IsVisible(Mathf.FloorToInt(at.X), Mathf.FloorToInt(at.Z));
    }

    private bool Sees(Kardashev.Sim.Math.FixVec2 p) => _fog.Disabled || _fog.IsVisible(p.TileX, p.TileY);
}
