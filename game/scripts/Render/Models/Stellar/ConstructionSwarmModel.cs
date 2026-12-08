using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Essaim de construction: built by art/models/construction_swarm.py. Its three small drones circle the module, faster
/// at work; the tractor beam glows while it gathers or builds, and the rock it carries shows on the way back.
/// </summary>
public sealed class ConstructionSwarmModel : StellarShip
{
    public static readonly ModelSpec Spec = new(StellarModels.Builder, ModelKind.Unit, 0.65f, 1, (owner, seed) => new ConstructionSwarmModel(owner, seed),
    [
        new("Repos", ModelState.Default, 2.8f),
        new("Vol", ModelState.Default with { Speed = 3f }, 1.2f),
        new("Récolte", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "asteroid" }, 1.2f),
        new("Retour chargé", ModelState.Default with { Speed = 3f, Cargo = Cargo.Ore }, 1.2f),
        new("Chantier", ModelState.Default with { Action = UnitAction.Build, TargetKey = StellarModels.Segment }, 1.2f),
    ]) { Machine = true };

    private readonly Node3D? _orbiters, _tractor;
    private float _spin;

    private ConstructionSwarmModel(int owner, int seed) : base(StellarModels.Builder, owner, seed)
    {
        _orbiters = Part("Orbiters");
        _tractor = Part("Tractor");
        _spin = seed * 0.9f;
    }

    protected override void Fly(in ModelState s)
    {
        bool working = s.Action is UnitAction.Gather or UnitAction.Build;
        _spin = Mathf.PosMod(_spin + s.Dt * (working ? 4f : 1.4f), Mathf.Tau);
        if (_orbiters != null) _orbiters.Rotation = new Vector3(0, _spin, 0);
        if (_tractor != null)
        {
            _tractor.Visible = working;
            _tractor.Scale = new Vector3(1f + 0.15f * Mathf.Sin(s.Time * 14f + Seed), 1f, 1f);
        }
        Show("Cargo", s.Cargo != Cargo.None);
    }
}
