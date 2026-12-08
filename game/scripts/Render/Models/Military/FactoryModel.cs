using System.Linq;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Complexe industriel (4x4): built by art/models/factory.py.
/// Running: the stacks smoke. Producing: the roller door rolls up, the gantry crane shuttles a tank hull,
/// a drone takes off and circles over its pad, the door beacons flash. On strike everything stops.
/// Upgrades: pallets of reactive armour tiles (neutral), a battery container and chargers (virtuous),
/// or a test bench where a hull is "calibrated" and blows black smoke (predatory).
/// </summary>
public sealed class FactoryModel : GlbModel
{
    public static readonly ModelSpec Spec = new("factory", ModelKind.Building, 3.0f, 4, (owner, seed) => new FactoryModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("Terminé", ModelState.Default, 4f),
        new("En production", ModelState.Default with { Producing = true }, 8f),
        .. UpgradePoses(8f),
    ]);

    private readonly Node3D? _door, _crane, _hook, _drone, _beacon;
    private readonly Vector3 _craneHome, _hookHome, _droneHome;
    private readonly CpuParticles3D[] _smoke;
    private readonly CpuParticles3D _exhaust;
    private float _open, _fly, _phase;

    private FactoryModel(int owner, int seed) : base("factory", owner, seed)
    {
        _door = Part("Door");
        _crane = Part("Crane");
        _hook = Part("Hook");
        _drone = Part("Drone");
        _beacon = Part("Beacon");
        _craneHome = _crane?.Position ?? Vector3.Zero;
        _hookHome = _hook?.Position ?? Vector3.Zero;
        _droneHome = _drone?.Position ?? Vector3.Zero;
        if (_beacon != null) _beacon.Visible = false;
        // Blender (x, y, z) is Godot (x, z, -y): the stack tops of factory.py.
        ModelKit.Smoke(Root, new Vector3(1.35f, 3.05f, -1.5f), new Color(0.42f, 0.42f, 0.44f, 0.5f), 0.16f);
        ModelKit.Smoke(Root, new Vector3(1.7f, 2.4f, -1.15f), new Color(0.5f, 0.5f, 0.52f, 0.4f), 0.12f);
        _smoke = [.. Root.FindChildren("Smoke*", "CPUParticles3D", true, false).Cast<CpuParticles3D>()];
        // Exhaust of the test bench (predatory upgrade), off until the upgrade is bought.
        ModelKit.Smoke(Root, new Vector3(-0.05f, 0.52f, 1.38f), new Color(0.08f, 0.08f, 0.08f, 0.85f), 0.09f);
        _exhaust = (CpuParticles3D)Root.GetChild(Root.GetChildCount() - 1);
        _exhaust.Name = "Exhaust";
        _exhaust.Emitting = false;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        var marks = ShowUpgrades(s);
        bool running = s.Complete && !s.OnStrike;
        bool producing = running && s.Producing;
        foreach (var p in _smoke) p.Emitting = running;
        _exhaust.Emitting = running && marks.HasFlag(UpgradeMarks.Predatory);

        _open = Mathf.MoveToward(_open, producing ? 1f : 0f, s.Dt * 1.2f);
        if (_door != null) _door.Scale = new Vector3(1f, 1f - 0.88f * Mathf.SmoothStep(0f, 1f, _open), 1f);

        if (producing) _phase += s.Dt;
        float shuttle = producing ? Mathf.Sin(_phase * 0.9f) : 0f;
        float lift = producing ? 0.18f * (0.5f - 0.5f * Mathf.Cos(_phase * 1.8f)) : 0f;
        var travel = new Vector3(0, 0, 0.5f * shuttle);  // along the rails (Blender Y is Godot -Z)
        if (_crane != null) _crane.Position = _craneHome + travel;
        if (_hook != null) _hook.Position = _hookHome + travel + Vector3.Up * lift;

        _fly = Mathf.MoveToward(_fly, producing ? 1f : 0f, s.Dt * 0.6f);
        if (_drone != null)
        {
            float f = Mathf.SmoothStep(0f, 1f, _fly), a = _phase * 1.3f;
            _drone.Position = _droneHome + new Vector3(Mathf.Cos(a) * 0.35f * f, f * (0.7f + 0.05f * Mathf.Sin(_phase * 3f)), Mathf.Sin(a) * 0.35f * f);
            _drone.Rotation = new Vector3(0, -a * f, 0.12f * f);
        }
        if (_beacon != null) _beacon.Visible = producing && Mathf.PosMod(s.Time + Seed * 0.11f, 0.7f) < 0.4f;
    }
}
