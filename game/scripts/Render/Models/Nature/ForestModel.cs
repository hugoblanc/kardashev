using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>Forêt: one tree per node, conifer or broadleaf, varied by the seed.</summary>
public sealed class ForestModel : Model
{
    public static readonly ModelSpec Spec = new("forest", ModelKind.Node, 1.4f, 1, (owner, seed) => new ForestModel(owner, seed));

    private ForestModel(int owner, int seed) : base("forest", owner, seed)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 7919 + 13) };
        float s = rng.RandfRange(0.85f, 1.2f);
        var t = new Node3D { Name = "Tree", Position = new Vector3(rng.RandfRange(-0.15f, 0.15f), 0, rng.RandfRange(-0.15f, 0.15f)), Scale = Vector3.One * s };
        Root.AddChild(t);
        Cyl(t, 0.06f, 0.09f, 0.4f, new Vector3(0, 0.2f, 0), Palette.Mat(Palette.Wood), 6);
        var leaves = Palette.Mat(rng.Randf() < 0.5f ? Palette.Leaves : Palette.LeavesDark);
        if (rng.Randf() < 0.3f)
        {
            Sphere(t, 0.36f, new Vector3(0, 0.72f, 0), Palette.Mat(new Color(0.3f, 0.5f, 0.22f)), 7, 5);
        }
        else
        {
            Cyl(t, 0.0f, 0.42f, 0.7f, new Vector3(0, 0.68f, 0), leaves, 7);
            Cyl(t, 0.0f, 0.32f, 0.55f, new Vector3(0, 1.02f, 0), leaves, 7);
        }
        t.RotationDegrees = new Vector3(0, rng.RandfRange(0, 360), 0);
    }
}
