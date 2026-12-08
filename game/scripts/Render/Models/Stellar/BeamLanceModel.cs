using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Lance-faisceau (2x2), the defence tower of the system: built by art/models/beam_lance.py. The turret follows its
/// target and comes back to rest; a shot lights the muzzle flash and the lens flares, then dims while it recharges.
/// </summary>
public sealed class BeamLanceModel : GlbModel
{
    public static readonly ModelSpec Spec = new(StellarModels.Lance, ModelKind.Building, 1.75f, 2, (owner, seed) => new BeamLanceModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f }),
        new("Veille", ModelState.Default),
        new("Visée", ModelState.Default with { Aiming = true, AimYaw = -0.9f }, 1.2f),
        new("Tir", ModelState.Default with { Aiming = true, AimYaw = 0.5f, Action = UnitAction.Attack, SinceShot = 0.03f }, 1.2f),
        new("Grève", ModelState.Default with { OnStrike = true }),
        new("En feu", ModelState.Default with { Health = 0.2f }),
        new("Neutre", ModelState.Default with { Upgrades = UpgradeMarks.Neutral }),
    ]);

    private readonly Node3D? _turret, _flash;
    private readonly StandardMaterial3D? _flux;
    private readonly float _glow;
    private readonly Color _albedo;

    private BeamLanceModel(int owner, int seed) : base(StellarModels.Lance, owner, seed)
    {
        _turret = Part("Turret");
        _flash = Part("Flash");
        if (_flash != null) _flash.Visible = false;
        _flux = StellarModels.OwnMaterial(Scene, "flux");
        _glow = _flux?.EmissionEnergyMultiplier ?? 1f;
        _albedo = _flux?.AlbedoColor ?? Colors.White;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        ShowUpgrades(s);
        if (_turret != null) Turrets.Aim(_turret, s);
        if (_flash != null) _flash.Visible = s.SinceShot < 0.1f;
        // The lens flares on the shot, then comes back over a second, as the Flux recharges it.
        float charge = Mathf.Clamp(s.SinceShot / 1f, 0f, 1f);
        if (_flux == null) return;
        _flux.EmissionEnergyMultiplier = _glow * (s.OnStrike ? 0.15f : s.SinceShot < 0.1f ? 1.6f : Mathf.Lerp(0.3f, 1f, charge));
        _flux.AlbedoColor = s.OnStrike ? _albedo.Darkened(0.7f) : _albedo;
    }
}
