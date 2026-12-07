using Godot;
using Kardashev.Client.Render;

namespace Kardashev.Client.Prototypes.Space.Boards;

public enum CraftRole { Warship, Harvester, Cargo }

/// <summary>
/// A mock unit of the space boards: a ship that moves like an age-1 unit (straight to its target, stops on
/// arrival), can be selected, and depending on its role fights, harvests or hauls. Rendering and toy rules only.
/// </summary>
public sealed partial class Craft : Node3D
{
    public const float Hover = 0.7f;

    public int Team { get; }
    public CraftRole Role { get; }
    public float Speed { get; set; }
    public float Health { get; set; } = 1f;
    public float Size { get; }
    public Vector3? Target { get; set; }
    /// <summary>Harvester and cargo loop: the field (or far dock) and the home dock, in board coordinates.</summary>
    public Vector3 Field { get; set; }
    public Vector3 Dock { get; set; }
    public bool Loaded { get; set; }
    public float Work { get; set; }
    public float SinceShot { get; set; } = 9f;

    private readonly MeshInstance3D _ring;
    private readonly MeshInstance3D _cargo;
    private readonly Node3D _body;
    private float _bob;

    public Craft(int owner, CraftRole role, float size, int seed)
    {
        Team = owner;
        Role = role;
        Size = size;
        _bob = seed * 1.7f;
        AddChild(_body = Hull(owner, role, size));
        _ring = SpaceKit.Ring(size * 0.95f, size * 0.12f, new Color(0.45f, 1f, 0.55f, 0.9f), 40);
        _ring.Position = new Vector3(0, -Hover + 0.05f, 0);
        _ring.Visible = false;
        AddChild(_ring);
        _cargo = SpaceKit.Glow(size * 1.1f, role == CraftRole.Cargo ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.7f, 0.3f));
        _cargo.Position = new Vector3(0, 0.25f * size, 0);
        _cargo.Visible = false;
        _body.AddChild(_cargo);
    }

    public bool Selected
    {
        get => _ring.Visible;
        set => _ring.Visible = value;
    }

    /// <summary>One step towards the target; true when arrived (or no target).</summary>
    public bool Step(float dt)
    {
        _bob += dt;
        _body.Position = new Vector3(0, Mathf.Sin(_bob * 1.3f) * 0.06f * Size, 0);
        _cargo.Visible = Loaded;
        if (Target is not { } t) return true;
        var to = new Vector3(t.X - Position.X, 0, t.Z - Position.Z);
        float d = to.Length();
        if (d < 0.15f)
        {
            Target = null;
            return true;
        }
        var dir = to / d;
        Position += dir * Mathf.Min(d, Speed * dt);
        Face(dir, dt);
        return false;
    }

    public void Face(Vector3 dir, float dt)
    {
        float yaw = Mathf.Atan2(-dir.X, -dir.Z);
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, 1f - Mathf.Exp(-dt * 8f)), 0);
    }

    /// <summary>Low-poly hulls in the style of the age-1 vehicles: team-coloured body, grey armour, engine glow.</summary>
    private static Node3D Hull(int owner, CraftRole role, float s)
    {
        var root = new Node3D();
        var team = Palette.TeamColor(owner);
        var armour = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.65f, 0.7f), Roughness = 0.55f, Metallic = 0.3f };
        var paint = new StandardMaterial3D { AlbedoColor = team, Roughness = 0.5f };
        void Box(Vector3 size, Vector3 at, Material m) =>
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size * s }, Position = at * s, MaterialOverride = m });
        switch (role)
        {
            case CraftRole.Warship:
                Box(new Vector3(0.42f, 0.22f, 1.5f), Vector3.Zero, armour);
                Box(new Vector3(0.9f, 0.06f, 0.5f), new Vector3(0, 0, 0.25f), paint);
                Box(new Vector3(0.22f, 0.16f, 0.5f), new Vector3(0, 0.16f, 0.1f), paint);
                var nose = new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.42f, 0.5f, 0.22f) * s }, MaterialOverride = armour };
                nose.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
                nose.Position = new Vector3(0, 0, -1f) * s;
                root.AddChild(nose);
                break;
            case CraftRole.Harvester:
                Box(new Vector3(0.7f, 0.4f, 0.9f), Vector3.Zero, armour);
                Box(new Vector3(0.72f, 0.12f, 0.5f), new Vector3(0, 0.26f, 0.1f), paint);
                Box(new Vector3(0.14f, 0.14f, 0.7f), new Vector3(-0.3f, -0.05f, -0.65f), armour);
                Box(new Vector3(0.14f, 0.14f, 0.7f), new Vector3(0.3f, -0.05f, -0.65f), armour);
                break;
            default:
                Box(new Vector3(0.36f, 0.3f, 0.5f), new Vector3(0, 0, -0.8f), paint);
                for (int i = 0; i < 3; i++) Box(new Vector3(0.5f, 0.42f, 0.42f), new Vector3(0, 0, -0.3f + i * 0.48f), armour);
                break;
        }
        var engine = SpaceKit.Glow(0.9f * s, team.Lightened(0.4f));
        engine.Position = new Vector3(0, 0, role == CraftRole.Cargo ? 0.95f : 0.8f) * s;
        root.AddChild(engine);
        return root;
    }
}
