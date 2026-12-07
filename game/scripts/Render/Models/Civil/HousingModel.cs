using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Quartier résidentiel (2x2): built by art/models/housing.py. Once lived in, windows light up and go dark
/// in two groups, out of step from one block to the next, and the rooftop heat pump fan turns.
/// </summary>
public sealed class HousingModel : GlbModel
{
    public static readonly ModelSpec Spec = new("housing", ModelKind.Building, 1.9f, 2, (owner, seed) => new HousingModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("Habité", ModelState.Default, 12f),
        new("Grève", ModelState.Default with { OnStrike = true }, 12f),
    ]);

    private float _fan;

    private HousingModel(int owner, int seed) : base("housing", owner, seed) { }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool running = s.Complete && !s.OnStrike;
        float t = s.Time + Seed * 2.3f;
        Show("lights_a", running && Mathf.Sin(t * 0.5f) > -0.4f);
        Show("lights_b", running && Mathf.Sin(t * 0.37f + 2f) > 0f);
        if (running) _fan = Mathf.Wrap(_fan + s.Dt * 9f, 0f, Mathf.Tau);
        if (Part("Fan") is { } fan) fan.Rotation = new Vector3(0, _fan, 0);
    }
}
