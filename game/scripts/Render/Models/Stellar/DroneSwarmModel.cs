using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Nuée de drones: built by art/models/drone_swarm.py. Seven drones drift around their place in the cloud, each on its
/// own clock; on a shot they all dart toward the target, then fall back into the cloud.
/// </summary>
public sealed class DroneSwarmModel : StellarShip
{
    public static readonly ModelSpec Spec = new(StellarModels.Swarm, ModelKind.Unit, 0.75f, 1, (owner, seed) => new DroneSwarmModel(owner, seed), ShipPoses()) { Machine = true };

    private const int Count = 7;
    private readonly Node3D?[] _drones = new Node3D?[Count];
    private readonly Vector3[] _rest = new Vector3[Count];

    private DroneSwarmModel(int owner, int seed) : base(StellarModels.Swarm, owner, seed)
    {
        for (int i = 0; i < Count; i++)
        {
            _drones[i] = Part($"Drone{i}");
            _rest[i] = _drones[i]?.Position ?? Vector3.Zero;
        }
        // The drones would shade each other into a darker blue: each one keeps the team colour.
        NoShadow(Scene);
    }

    private static void NoShadow(Node node)
    {
        if (node is GeometryInstance3D g) g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        foreach (var c in node.GetChildren()) NoShadow(c);
    }

    protected override void Fly(in ModelState s)
    {
        float dart = s.SinceShot < 0.4f ? Mathf.Sin(s.SinceShot / 0.4f * Mathf.Pi) * 0.18f : 0f;
        float aim = s.Aiming ? s.AimYaw : 0f;
        var toward = new Vector3(Mathf.Cos(aim), 0, -Mathf.Sin(aim));
        for (int i = 0; i < Count; i++)
        {
            if (_drones[i] is not { } d) continue;
            float t = s.Time * (1.1f + i * 0.13f) + i * 1.7f + Seed;
            d.Position = _rest[i] + new Vector3(Mathf.Cos(t) * 0.05f, Mathf.Sin(t * 1.3f) * 0.04f, Mathf.Sin(t) * 0.05f) + toward * dart;
            d.Rotation = new Vector3(0, aim * Mathf.Min(1f, dart * 8f), Mathf.Sin(t * 0.9f) * 0.06f);
        }
    }
}
