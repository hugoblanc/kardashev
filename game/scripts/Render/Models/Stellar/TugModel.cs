using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Remorqueur d'astéroïdes: built by art/models/tug.py. A shot throws the rock held between the rails: it vanishes
/// with the muzzle flash, then a new rock slides forward into the jaws.
/// </summary>
public sealed class TugModel : StellarShip
{
    public static readonly ModelSpec Spec = new(StellarModels.Tug, ModelKind.Unit, 0.65f, 1, (owner, seed) => new TugModel(owner, seed),
        ShipPoses(new ModelPose("Rechargement", ModelState.Default with { Action = UnitAction.Attack, Aiming = true, SinceShot = Gone + Reload * 0.5f }, 1.2f)))
    { Machine = true };

    /// <summary>Seconds without a rock after a shot, then seconds for the next one to slide in, and how far back it starts.</summary>
    private const float Gone = 0.6f, Reload = 1.2f, Slide = 0.35f;

    private readonly Node3D? _payload;
    private readonly Vector3 _payloadRest;

    private TugModel(int owner, int seed) : base(StellarModels.Tug, owner, seed)
    {
        _payload = Part("Payload");
        _payloadRest = _payload?.Position ?? Vector3.Zero;
    }

    protected override void Fly(in ModelState s)
    {
        if (_payload == null) return;
        float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp((s.SinceShot - Gone) / Reload, 0f, 1f));
        _payload.Visible = s.SinceShot >= Gone;
        _payload.Position = _payloadRest - new Vector3(Slide * (1f - back), 0, 0);
    }
}
