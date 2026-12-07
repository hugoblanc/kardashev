using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>Ferme (3x3), built by art/models/farm.py: fields, team-roofed barn, silo, and a wind pump that turns while it runs.</summary>
public sealed class FarmModel : ProductionBuilding
{
    public static readonly ModelSpec Spec = new("farm", ModelKind.Building, 1.75f, 3, (owner, seed) => new FarmModel(owner, seed), Poses(1f));

    private FarmModel(int owner, int seed) : base("farm", owner, seed) { }

    // Blender's Y axis (the rotor's axle, facing the camera) is Godot's -Z.
    protected override void Run(in ModelState s) => Part("Rotor")?.RotateZ(-s.Dt * 3.5f * Drive);
}
