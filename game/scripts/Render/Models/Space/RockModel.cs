using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>A resource rock in space: a few boulders and ore crystals, which shrink as the deposit runs out.</summary>
public sealed class RockModel : Model
{
    private readonly Node3D _rocks;

    public RockModel(string key, int seed, Color rock, Color ore) : base(key, -1, seed)
    {
        _rocks = Pivot(Root, "Rocks");
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        var mat = Palette.Mat(rock, 0.95f);
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(rng.RandfRange(-0.25f, 0.25f), 0.2f, rng.RandfRange(-0.25f, 0.25f));
            Sphere(_rocks, rng.RandfRange(0.18f, 0.3f), at, mat, 6, 4).Scale = new Vector3(1f, 0.7f, 1f);
        }
        Box(_rocks, new Vector3(0.12f, 0.3f, 0.12f), new Vector3(0.05f, 0.4f, 0.05f), Palette.Mat(ore, 0.4f, 0f, 0.6f)).RotationDegrees = new Vector3(15, 30, 10);
        _rocks.Rotation = new Vector3(0, rng.Randf() * Mathf.Tau, 0);
    }

    public override void Animate(in ModelState s)
    {
        float p = Mathf.Clamp(s.Progress, 0f, 1f);
        _rocks.Scale = Vector3.One * (0.6f + 0.4f * p);
    }
}
