using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Module de station: built by art/models/station_module.py. A pressurised module in the owner's colour; its solar
/// wings rock slowly about their truss, as if tracking the Sun. Seen mostly as an icon in the Pas de tir's queue.
/// </summary>
public sealed class StationModuleModel : GlbModel
{
    /// <summary>One gallery pose: it neither moves nor fires.</summary>
    private static readonly ModelPose[] Still = [new("Repos", ModelState.Default, 6f)];

    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.StationModuleKey, ModelKind.Unit, 0.6f, 1, (owner, seed) => new StationModuleModel(owner, seed), Still);

    private readonly Node3D? _wings;

    private StationModuleModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.StationModuleKey, owner, seed) =>
        _wings = Part("Wings");

    // The truss runs along Blender's Y, Godot's Z: at rest (time 0) the wings lie flat, the best angle for the icon.
    public override void Animate(in ModelState s)
    {
        if (_wings != null) _wings.Rotation = new Vector3(0, 0, 0.35f * Mathf.Sin(s.Time * 0.4f));
    }
}
