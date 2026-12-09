using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Étoile captive (4x4): built by art/models/captive_star.py. While it burns, the two gimbal rings turn about different
/// axes around the small golden sun, which pulses and swells a little; a strike slows the rings to a stop and pales it.
/// Upgrades: frosted coils clamped on the pylons (neutral), trees and a half-full Helium-3 gauge (virtuous), or a
/// shield panel left on the ground, yellow drums and amber lights on the cradle (predatory).
/// </summary>
public sealed class CaptiveStarModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.CaptiveStarKey, ModelKind.Building, 3.1f, 4, (owner, seed) => new CaptiveStarModel(owner, seed), Poses(Pulse));

    private const float Pulse = 1.8f;
    private readonly Node3D? _outer, _inner, _star;
    private readonly StandardMaterial3D? _flux;
    private readonly float _glow;
    private readonly Color _albedo;
    private float _yaw, _roll, _phase;

    private CaptiveStarModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.CaptiveStarKey, owner, seed)
    {
        _outer = Part("Ring0");
        _inner = Part("Ring1");
        _star = Part("Star");
        _flux = StellarModels.OwnMaterial(Scene, "flux");
        _glow = _flux?.EmissionEnergyMultiplier ?? 1f;
        _albedo = _flux?.AlbedoColor ?? Colors.White;
        _yaw = seed % 7;
        _phase = seed % 13 / 13f;
    }

    protected override void Run(in ModelState s)
    {
        _yaw = Mathf.PosMod(_yaw + s.Dt * Drive * 0.7f, Mathf.Tau);
        _roll = Mathf.PosMod(_roll + s.Dt * Drive * 1.3f, Mathf.Tau);
        if (_outer != null) _outer.Rotation = new Vector3(0, _yaw, 0);
        if (_inner != null) _inner.Rotation = new Vector3(_roll, 0, 0);
        _phase = (_phase + s.Dt * Drive / Pulse) % 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau);
        if (_star != null) _star.Scale = Vector3.One * (1f + 0.04f * pulse * Drive);
        if (_flux == null) return;
        _flux.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.12f, 0.8f + 0.4f * pulse, Drive);
        _flux.AlbedoColor = _albedo.Darkened(0.6f * (1f - Drive));
    }
}
