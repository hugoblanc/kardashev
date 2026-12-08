using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centre d'affaires (3x3): built by art/models/business.py. Once open, the panoramic lift rides up and down
/// the front of the tower, pausing at the top and at the bottom, the shop is lit and the spire beacon blinks.
/// Upgrades: a microwave relay mast for high-frequency trading (neutral), market stalls of the social economy
/// on the forecourt (virtuous), or a helipad with the shareholder's black helicopter (predatory).
/// </summary>
public sealed class BusinessModel : GlbModel
{
    public static readonly ModelSpec Spec = new("business", ModelKind.Building, 3.5f, 3, (owner, seed) => new BusinessModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("En marche", ModelState.Default, LiftCycle),
        new("Grève", ModelState.Default with { OnStrike = true }, LiftCycle),
        .. UpgradePoses(LiftCycle),
    ]);

    /// <summary>Lift round trip in seconds, and its travel height (Blender lift shaft, in metres).</summary>
    private const float LiftCycle = 8f, LiftTravel = 2.1f;
    private readonly Vector3 _liftRest;
    private float _lift;

    private BusinessModel(int owner, int seed) : base("business", owner, seed) => _liftRest = Part("Lift")?.Position ?? Vector3.Zero;

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        ShowUpgrades(s);
        bool running = s.Complete && !s.OnStrike;
        if (running) _lift = Mathf.Wrap(_lift + s.Dt, 0f, LiftCycle);
        if (Part("Lift") is { } lift) lift.Position = _liftRest + Vector3.Up * LiftTravel * LiftHeight((_lift + Seed * 1.7f) / LiftCycle);
        Show("Beacon", running && (s.Time + Seed * 0.31f) % 1.5f < 0.4f);
        Show("lit", running);
    }

    /// <summary>0 at the bottom, 1 at the top: a pause at each end, a smooth ride in between.</summary>
    private static float LiftHeight(float cycle)
    {
        float u = cycle - Mathf.Floor(cycle);
        float ride = u < 0.5f ? Mathf.Clamp((u - 0.1f) / 0.35f, 0f, 1f) : 1f - Mathf.Clamp((u - 0.6f) / 0.35f, 0f, 1f);
        return Mathf.SmoothStep(0f, 1f, ride);
    }
}
