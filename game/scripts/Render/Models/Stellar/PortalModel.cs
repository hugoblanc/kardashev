using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Portail (3x3) of the galaxy, built by art/models/portal.py: a ring standing on a hexagonal base, its violet horizon
/// held by two pylons. Open, the inner crown turns in the plane of the ring and the horizon glows; under construction or
/// during a strike the crown stops and the horizon goes dim.
/// </summary>
public sealed class PortalModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(GameContent.PortalKey, ModelKind.Building, 2.2f, 3, (owner, seed) => new PortalModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }, 8f),
        new("Ouvert", ModelState.Default, 8f),
        new("En feu", ModelState.Default with { Health = 0.2f }, 8f),
    ]);

    private readonly Node3D? _ring;
    private readonly StandardMaterial3D? _horizon;
    private readonly float _glow;
    private float _turn;

    private PortalModel(int owner, int seed) : base(GameContent.PortalKey, owner, seed)
    {
        _ring = Part("Ring");
        _horizon = StellarModels.OwnMaterial(Scene, "plasma");
        _glow = _horizon?.EmissionEnergyMultiplier ?? 1f;
        _turn = seed % 13 / 13f * Mathf.Tau;
    }

    protected override void Run(in ModelState s)
    {
        _turn = Mathf.PosMod(_turn + s.Dt * Drive * 0.6f, Mathf.Tau);
        // The ring stands across the screen: its crown turns about the axis that goes through it, toward the camera.
        if (_ring != null) _ring.Basis = new Basis(Vector3.Back, _turn);
        if (_horizon != null) _horizon.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.1f, 1f, Drive);
    }
}
