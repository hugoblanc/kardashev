using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// The First Petal on its L1 slot, provisional (primitives only, the final model waits for Hugo, lot 9): a launch
/// frame in the owner's colour, a mast, and the first collector of the Dyson swarm, three golden sail petals that
/// unfold as the site rises and turn, glowing, during the countdown.
/// </summary>
public sealed class PetalModel : Model
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.PetalKey, ModelKind.Building, 3.2f, 3, (o, s) => new PetalModel(o, s));

    private static readonly Color Gold = new(1f, 0.78f, 0.32f);
    private readonly Node3D _sail;
    private readonly MeshInstance3D _core;

    public PetalModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.PetalKey, owner, seed)
    {
        Cyl(Root, 1.35f, 1.45f, 0.3f, new Vector3(0, 0.15f, 0), OrbitModels.Dark, 6);
        Cyl(Root, 1.0f, 1.1f, 0.2f, new Vector3(0, 0.4f, 0), Team(owner), 6);
        Cyl(Root, 0.12f, 0.16f, 2.2f, new Vector3(0, 1.5f, 0), OrbitModels.Hull, 8);
        _core = Sphere(Root, 0.3f, new Vector3(0, 2.65f, 0), Palette.Glow(Gold, 1.2f), 10, 5);
        _sail = Pivot(Root, "Sail", new Vector3(0, 2.65f, 0));
        var gold = Palette.Mat(Gold, 0.3f, 0.8f, 0.35f);
        for (int i = 0; i < 3; i++)
        {
            var arm = Pivot(_sail, $"Petal{i}");
            arm.Rotation = new Vector3(0, i * Mathf.Tau / 3, 0);
            var leaf = Pivot(arm, "Leaf", new Vector3(0.95f, 0, 0));
            // Tilted up like an opening flower; a flat box reads as a sail from the RTS camera.
            leaf.Rotation = new Vector3(0, 0, 0.35f);
            Box(leaf, new Vector3(1.5f, 0.05f, 0.75f), Vector3.Zero, gold);
            Box(leaf, new Vector3(1.6f, 0.07f, 0.08f), Vector3.Zero, OrbitModels.Hull);
        }
    }

    public override void Animate(in ModelState s)
    {
        Grow(Root, s);
        // The petals unfold with the work, then turn while the countdown runs (Producing).
        float open = s.Complete ? 1f : Mathf.Clamp(s.Progress * 1.2f - 0.2f, 0.05f, 1f);
        _sail.Scale = new Vector3(open, 1f, open);
        _sail.Rotation = new Vector3(0, s.Producing ? s.Time * 0.4f : 0f, 0);
        _core.Visible = s.Complete;
    }
}
