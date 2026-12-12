using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Quartier résidentiel (2x2): built by art/models/housing.py. Once lived in, windows light up and go dark
/// in two groups, out of step from one block to the next, and the rooftop heat pump fan turns.
/// Upgrades: a fifth storey that lifts the roof terrace (neutral), solar panels on the houses (virtuous),
/// or cheap glossy cladding with a scorch mark (predatory).
/// </summary>
public sealed class HousingModel : GlbModel
{
    public static readonly ModelSpec Spec = SpecFor("housing");

    /// <summary>The regional variants (housing_&lt;style&gt;, <see cref="ArchitectureStyles"/>): same parts, same animation.</summary>
    public static readonly ModelSpec[] Regional = ArchitectureStyles.Variants("housing", SpecFor);

    private static ModelSpec SpecFor(string key) => new(key, ModelKind.Building, 1.9f, 2, (owner, seed) => new HousingModel(key, owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("Habité", ModelState.Default, 12f),
        new("Grève", ModelState.Default with { OnStrike = true }, 12f),
        .. UpgradePoses(12f),
    ]);

    /// <summary>One storey of art/models/housing.py: the raise lifts the roof terrace and its fan by this much.</summary>
    private const float Storey = 0.37f;
    private readonly Vector3 _roofHome, _fanHome;

    private float _fan;

    private HousingModel(string key, int owner, int seed) : base(key, owner, seed)
    {
        _roofHome = Part("rooftop")?.Position ?? Vector3.Zero;
        _fanHome = Part("Fan")?.Position ?? Vector3.Zero;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool running = s.Complete && !s.OnStrike;
        float t = s.Time + Seed * 2.3f;
        Show("lights_a", running && Mathf.Sin(t * 0.5f) > -0.4f);
        Show("lights_b", running && Mathf.Sin(t * 0.37f + 2f) > 0f);
        if (running) _fan = Mathf.Wrap(_fan + s.Dt * 9f, 0f, Mathf.Tau);
        var lift = Vector3.Up * (ShowUpgrades(s).HasFlag(UpgradeMarks.Neutral) ? Storey : 0f);
        if (Part("rooftop") is { } roof) roof.Position = _roofHome + lift;
        if (Part("Fan") is { } fan)
        {
            fan.Position = _fanHome + lift;
            fan.Rotation = new Vector3(0, _fan, 0);
        }
    }
}
