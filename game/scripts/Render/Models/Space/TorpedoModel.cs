using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Torpilleur cinétique: built by art/models/torpedo.py. Two big launch tubes beside a narrow hull; the noses of the
/// loaded torpedoes show at the mouths. A shot empties the tubes with the muzzle flash, then the next pair slides in.
/// </summary>
public sealed class TorpedoModel : StellarShip
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.TorpedoKey, ModelKind.Unit, 0.5f, 1, (owner, seed) => new TorpedoModel(owner, seed),
        ShipPoses(new ModelPose("Rechargement", ModelState.Default with { Action = UnitAction.Attack, Aiming = true, SinceShot = Gone + Reload * 0.5f }, 1.2f)))
    { Machine = true };

    /// <summary>Seconds with empty tubes after a shot, then seconds for the next torpedoes to slide in, and how far back they start.</summary>
    private const float Gone = 0.5f, Reload = 1.0f, Slide = 0.14f;

    private readonly Node3D? _payload;
    private readonly Vector3 _payloadRest;

    private TorpedoModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.TorpedoKey, owner, seed)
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
