using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Réseau de froid (2x2): built by art/models/cooling.py. A district cooling plant with a shaded cool island in
/// front; its three rooftop fans turn once it runs, and stop under construction or on strike.
/// </summary>
public sealed class CoolingModel : GlbModel
{
    public static readonly ModelSpec Spec = new("cooling", ModelKind.Building, 1.2f, 2, (owner, seed) => new CoolingModel(owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("En service", ModelState.Default, 6f),
        new("Grève", ModelState.Default with { OnStrike = true }, 6f),
    ]);

    private static readonly string[] Fans = ["Fan_0", "Fan_1", "Fan_2"];
    private float _fan;

    private CoolingModel(int owner, int seed) : base("cooling", owner, seed) { }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        if (s.Complete && !s.OnStrike) _fan = Mathf.Wrap(_fan + s.Dt * 6f, 0f, Mathf.Tau);
        for (int i = 0; i < Fans.Length; i++)
            if (Part(Fans[i]) is { } fan) fan.Rotation = new Vector3(0, _fan * (i == 2 ? 0.7f : 1f) + i, 0);
    }
}
