using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centre de recyclage (3x3), provisional primitives until a Blender model: a sorting hall under a team-coloured
/// roof band, a conveyor that carries bales of sorted waste into it while it runs, and a pile of materials
/// (planks and ingots) on the way out. Everything stops during a strike.
/// </summary>
public sealed class RecyclingModel : Model
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.RecyclingKey, ModelKind.Building, 2.2f, 3, (o, s) => new RecyclingModel(o, s));

    private const int Bales = 3;
    private const float BeltSeconds = 3f;
    // The belt rises from the hopper (front left) to the hall's door.
    private static readonly Vector3 BeltStart = new(-1.15f, 0.42f, 0.95f), BeltEnd = new(-0.35f, 0.95f, 0.25f);

    private readonly MeshInstance3D[] _bales = new MeshInstance3D[Bales];
    private float _belt;

    public RecyclingModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.RecyclingKey, owner, seed)
    {
        var concrete = Palette.Mat(Palette.ConcreteDark, 0.9f, 0f);
        var wall = Palette.Mat(Palette.Concrete, 0.8f, 0f);
        var metal = Palette.Mat(Palette.Metal, 0.5f, 0.4f);
        Box(Root, new Vector3(2.9f, 0.12f, 2.9f), new Vector3(0, 0.06f, 0), concrete);
        // Sorting hall, its roof band in the owner's colour, a roll-up door facing the belt.
        Box(Root, new Vector3(1.7f, 1.15f, 1.5f), new Vector3(0.45f, 0.7f, -0.35f), wall);
        Prism(Root, new Vector3(1.8f, 0.4f, 1.6f), new Vector3(0.45f, 1.47f, -0.35f), metal);
        Box(Root, new Vector3(1.74f, 0.14f, 1.54f), new Vector3(0.45f, 1.2f, -0.35f), Team(owner));
        Box(Root, new Vector3(0.05f, 0.6f, 0.55f), new Vector3(-0.42f, 0.45f, 0.1f), Palette.Mat(Palette.Asphalt, 0.7f, 0.2f));
        // Hopper and rising conveyor.
        Box(Root, new Vector3(0.55f, 0.4f, 0.55f), new Vector3(-1.15f, 0.32f, 1.0f), metal);
        var belt = Box(Root, new Vector3(0.28f, 0.05f, 1.25f), (BeltStart + BeltEnd) / 2 - new Vector3(0, 0.06f, 0), Palette.Mat(Palette.Asphalt, 0.9f, 0f));
        belt.LookAtFromPosition(belt.Position, belt.Position + (BeltEnd - BeltStart), Vector3.Up);
        // Bales of sorted waste: glass, plastic, cardboard.
        Color[] sorted = [new(0.25f, 0.6f, 0.35f), new(0.25f, 0.45f, 0.75f), new(0.72f, 0.58f, 0.35f)];
        for (int i = 0; i < Bales; i++) _bales[i] = Box(Root, new Vector3(0.2f, 0.16f, 0.2f), BeltStart, Palette.Mat(sorted[i], 0.85f, 0f));
        // What comes out: a stack of planks and ingots by the back door.
        for (int i = 0; i < 3; i++) Box(Root, new Vector3(0.7f, 0.07f, 0.12f), new Vector3(1.0f, 0.16f + 0.07f * i, 1.0f + (i % 2) * 0.03f), Palette.Mat(Palette.Wood, 0.9f, 0f));
        for (int i = 0; i < 4; i++) Box(Root, new Vector3(0.22f, 0.1f, 0.12f), new Vector3(0.45f + 0.24f * (i % 2), 0.17f + 0.1f * (i / 2), 1.05f), Palette.Mat(Palette.Ore, 0.4f, 0.6f));
        Sphere(Root, 0.07f, new Vector3(0.45f, 1.75f, -0.35f), TeamGlow(owner), 6, 3);
    }

    public override void Animate(in ModelState s)
    {
        Grow(Root, s);
        bool running = s.Complete && !s.OnStrike;
        if (running) _belt = (_belt + s.Dt / BeltSeconds) % 1f;
        for (int i = 0; i < Bales; i++)
        {
            float t = (_belt + i / (float)Bales) % 1f;
            _bales[i].Position = BeltStart + (BeltEnd - BeltStart) * t + new Vector3(0, 0.1f, 0);
            _bales[i].Visible = s.Complete && t < 0.94f;
        }
    }
}
