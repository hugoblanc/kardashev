using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Cargo: built by art/models/cargo.py. A cab, an open frame behind it and an arm with a two-jaw grab under the nose.
/// The four containers show while it carries a load; at work (gathering or building) the arm dips and the jaws
/// snap shut and open again, in rhythm.
/// </summary>
public sealed class CargoModel : StellarShip
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.CargoKey, ModelKind.Unit, 0.5f, 1, (owner, seed) => new CargoModel(owner, seed),
    [
        new("Repos", ModelState.Default, 2.8f),
        new("Vol, chargé", ModelState.Default with { Speed = 3f, Cargo = Cargo.Wood }, 1.2f),
        new("Récolte", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "asteroid" }, Cycle),
        new("Chantier", ModelState.Default with { Action = UnitAction.Build, TargetKey = Kardashev.Sim.Content.GameContent.OrbitalDockKey }, Cycle),
    ])
    { Machine = true };

    /// <summary>Seconds of one grab at work; how far the arm dips and the jaws open, in radians.</summary>
    private const float Cycle = 1.2f, Dip = 0.45f, Open = 0.5f;

    private readonly Node3D? _load, _arm, _jawL, _jawR;
    private readonly Basis _armRest, _jawLRest, _jawRRest;
    private float _work, _phase;

    private CargoModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.CargoKey, owner, seed)
    {
        _load = Part("Load");
        _arm = Part("Arm");
        _jawL = Part("Jaw_l");
        _jawR = Part("Jaw_r");
        _armRest = _arm?.Basis ?? Basis.Identity;
        _jawLRest = _jawL?.Basis ?? Basis.Identity;
        _jawRRest = _jawR?.Basis ?? Basis.Identity;
        _phase = seed % 11 / 11f;
    }

    protected override void Fly(in ModelState s)
    {
        if (_load != null) _load.Visible = s.Cargo != Cargo.None;
        bool working = s.Action is UnitAction.Gather or UnitAction.Build && !s.Moving;
        _work = Mathf.MoveToward(_work, working ? 1f : 0f, s.Dt * 3f);
        _phase = (_phase + s.Dt / Cycle) % 1f;
        // The grab: the arm dips while the jaws close, then rises open; at rest the arm stows up and the jaws half shut.
        float wave = 0.5f - 0.5f * Mathf.Cos(_phase * Mathf.Tau);
        float dip = _work * Dip * wave, open = Open * (0.3f + 0.7f * _work * (1f - wave));
        if (_arm != null) _arm.Basis = _armRest * new Basis(Vector3.Back, -dip);
        if (_jawL != null) _jawL.Basis = _jawLRest * new Basis(Vector3.Up, open);
        if (_jawR != null) _jawR.Basis = _jawRRest * new Basis(Vector3.Up, -open);
    }
}
