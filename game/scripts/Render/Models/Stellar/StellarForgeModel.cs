using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Forge stellaire (5x5), the anchor of the solar system: built by art/models/stellar_forge.py. Running, the Flux core
/// breathes and the gimbal ring turns around it; producing, both go faster and the mast beacon blinks quicker.
/// A strike winds everything down and dims the core.
/// </summary>
public sealed class StellarForgeModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new(StellarModels.Forge, ModelKind.Building, 3.0f, 5, (owner, seed) => new StellarForgeModel(owner, seed),
    [
        .. Poses(Breath),
        new("En production", ModelState.Default with { Producing = true }, Breath),
    ]);

    private const float Breath = 2.4f;
    private readonly StandardMaterial3D? _flux;
    private readonly float _glow;
    private float _turn, _phase;

    private StellarForgeModel(int owner, int seed) : base(StellarModels.Forge, owner, seed)
    {
        _flux = StellarModels.OwnMaterial(Scene, "flux");
        _glow = _flux?.EmissionEnergyMultiplier ?? 1f;
        _phase = seed % 11 / 11f;
    }

    protected override void Run(in ModelState s)
    {
        float pace = s.Producing ? 2.2f : 1f;
        _phase = (_phase + s.Dt * Drive * pace / Breath) % 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(_phase * Mathf.Tau);
        if (_flux != null) _flux.EmissionEnergyMultiplier = _glow * Mathf.Lerp(0.15f, 0.75f + 0.5f * pulse, Drive);
        if (Part("Core") is { } core) core.Scale = Vector3.One * (1f + 0.04f * pulse * Drive);
        _turn = Mathf.PosMod(_turn + s.Dt * Drive * 0.8f * pace, Mathf.Tau);
        if (Part("Gimbal") is { } gimbal) gimbal.Rotation = new Vector3(0, _turn, 0);
        float blink = s.Producing ? 0.5f : 1.4f;
        Show("Beacon", Drive > 0.5f && Mathf.PosMod(s.Time + Seed * 0.31f, blink) < blink * 0.4f);
    }
}
