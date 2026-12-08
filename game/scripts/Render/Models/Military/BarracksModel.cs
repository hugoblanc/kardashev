using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Base militaire (3x3): built by art/models/barracks.py.
/// While training, the gate leaves slide open, the boom barrier lifts and the guard post beacon flashes;
/// the team flag flies whenever the base runs.
/// Upgrades: crates of body armour (neutral), a recruiting tent for citizen reservists (virtuous),
/// or black SUVs and an unmarked office for a private military company (predatory).
/// </summary>
public sealed class BarracksModel : GlbModel
{
    public static readonly ModelSpec Spec = new("barracks", ModelKind.Building, 2.2f, 3, (owner, seed) => new BarracksModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("Terminé", ModelState.Default, 4f),
        new("En production", ModelState.Default with { Producing = true }, 4f),
        .. UpgradePoses(4f),
    ]);

    private const float GateTravel = 0.4f, GateSpeed = 0.5f;
    private readonly Node3D? _gateL, _gateR, _boom, _flag, _beacon;
    private readonly Vector3 _gateLHome, _gateRHome;
    private float _open;

    private BarracksModel(int owner, int seed) : base("barracks", owner, seed)
    {
        _gateL = Part("Gate_L");
        _gateR = Part("Gate_R");
        _boom = Part("Boom");
        _flag = Part("Flag");
        _beacon = Part("Beacon");
        _gateLHome = _gateL?.Position ?? Vector3.Zero;
        _gateRHome = _gateR?.Position ?? Vector3.Zero;
        if (_beacon != null) _beacon.Visible = false;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        ShowUpgrades(s);
        bool running = s.Complete && !s.OnStrike;
        bool producing = running && s.Producing;
        _open = Mathf.MoveToward(_open, producing ? 1f : 0f, s.Dt * GateSpeed / GateTravel);
        float slide = Mathf.SmoothStep(0f, 1f, _open) * GateTravel;
        if (_gateL != null) _gateL.Position = _gateLHome + Vector3.Left * slide;
        if (_gateR != null) _gateR.Position = _gateRHome + Vector3.Right * slide;
        if (_boom != null) _boom.Rotation = new Vector3(0, 0, -1.35f * Mathf.SmoothStep(0f, 1f, _open));  // the boom points to -X: lifting is a negative roll
        if (_beacon != null) _beacon.Visible = producing && Mathf.PosMod(s.Time + Seed * 0.13f, 0.6f) < 0.35f;
        if (_flag != null)
        {
            float t = s.Time + Seed * 0.7f;
            _flag.Rotation = running ? new Vector3(0, 0.22f * Mathf.Sin(t * 1.7f) + 0.08f * Mathf.Sin(t * 4.3f), 0) : Vector3.Zero;
        }
    }
}
