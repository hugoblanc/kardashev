using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render;

/// <summary>
/// Low-poly models built from primitives. Buildings are centred on their footprint, at ground level.
/// Units face +X. Children named "Rotors", "Wheel", "Turret", "Cargo", "Smoke" are animated by <see cref="EntityVisual"/>.
/// </summary>
public static class ModelFactory
{
    private static readonly Dictionary<string, Mesh> MeshCache = new();

    /// <summary>Height of the top of the model, for health bars.</summary>
    public static float HeightOf(string key) => key switch
    {
        "hq" => 2.9f, "housing" => 2.1f, "farm" => 1.2f, "mine" => 1.9f, "thermal" => 2.4f,
        "solar" => 0.8f, "fusion" => 2.6f, "business" => 3.5f, "barracks" => 1.6f, "factory" => 2.0f, "spaceport" => 3.4f,
        "worker" => 0.85f, "infantry" => 0.95f, "tank" => 0.8f, "drone" => 1.9f, "artillery" => 0.95f,
        "forest" => 1.4f, "ore" => 0.8f,
        _ => 1f,
    };

    public static Node3D Building(string key, int owner)
    {
        var root = new Node3D { Name = key };
        var team = Palette.TeamMat(owner);
        var glow = Palette.TeamGlow(owner);
        switch (key)
        {
            case "hq": Hq(root, team, glow); break;
            case "housing": Housing(root, team, glow); break;
            case "farm": Farm(root, team); break;
            case "mine": Mine(root, team); break;
            case "thermal": Thermal(root, team); break;
            case "solar": Solar(root, team); break;
            case "fusion": Fusion(root, team, glow); break;
            case "business": Business(root, team, glow); break;
            case "barracks": Barracks(root, team, glow); break;
            case "factory": Factory(root, team, glow); break;
            case "spaceport": Spaceport(root, team, glow); break;
            default: Box(root, new Vector3(1.8f, 1f, 1.8f), new Vector3(0, 0.5f, 0), team); break;
        }
        return root;
    }

    public static Node3D Unit(string key, int owner)
    {
        var root = new Node3D { Name = key };
        var team = Palette.TeamMat(owner);
        var glow = Palette.TeamGlow(owner);
        switch (key)
        {
            case "worker": Worker(root, team); break;
            case "infantry": Infantry(root, team); break;
            case "tank": Tank(root, team, glow); break;
            case "drone": Drone(root, team, glow); break;
            case "artillery": Artillery(root, team, glow); break;
            default: Box(root, new Vector3(0.4f, 0.4f, 0.4f), new Vector3(0, 0.2f, 0), team); break;
        }
        return root;
    }

    public static Node3D Node(string key, int seed)
    {
        var root = new Node3D { Name = key };
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 7919 + 13) };
        if (key == "forest") Tree(root, rng); else OreRocks(root, rng);
        return root;
    }

    // Buildings ------------------------------------------------------------------------------

    private static void Hq(Node3D r, Material team, Material glow)
    {
        var concrete = Palette.Mat(Palette.Concrete);
        var glass = Palette.Mat(Palette.Glass, 0.12f, 0.6f);
        Box(r, new Vector3(3.8f, 0.2f, 3.8f), new Vector3(0, 0.1f, 0), Palette.Mat(Palette.ConcreteDark));
        Box(r, new Vector3(3.84f, 0.07f, 3.84f), new Vector3(0, 0.2f, 0), team);
        Box(r, new Vector3(1.6f, 0.12f, 0.5f), new Vector3(0, 0.26f, 1.65f), concrete);
        Box(r, new Vector3(3.0f, 1.1f, 2.2f), new Vector3(0, 0.78f, -0.2f), concrete);
        Box(r, new Vector3(3.04f, 0.28f, 2.24f), new Vector3(0, 0.95f, -0.2f), glass);
        Box(r, new Vector3(1.4f, 1.0f, 2.6f), new Vector3(0, 0.72f, -0.2f), concrete);
        for (int i = 0; i < 6; i++)
            Cyl(r, 0.075f, 0.075f, 1.0f, new Vector3(-1.25f + i * 0.5f, 0.75f, 1.2f), concrete, 8);
        Box(r, new Vector3(3.0f, 0.16f, 0.55f), new Vector3(0, 1.3f, 1.15f), concrete);
        Box(r, new Vector3(3.02f, 0.05f, 0.05f), new Vector3(0, 1.22f, 1.43f), glow);
        Cyl(r, 0.85f, 0.85f, 0.35f, new Vector3(0, 1.5f, -0.2f), concrete, 20);
        Box(r, new Vector3(1.72f, 0.06f, 0.06f), new Vector3(0, 1.66f, 0.65f), glow);
        Hemisphere(r, 0.8f, new Vector3(0, 1.67f, -0.2f), glass);
        Cyl(r, 0.02f, 0.02f, 0.6f, new Vector3(0, 2.6f, -0.2f), Palette.Mat(Palette.MetalLight), 6);
        Sphere(r, 0.06f, new Vector3(0, 2.92f, -0.2f), glow);
        Cyl(r, 0.03f, 0.03f, 2.6f, new Vector3(1.65f, 1.4f, 1.65f), Palette.Mat(Palette.MetalLight), 6);
        Box(r, new Vector3(0.62f, 0.36f, 0.03f), new Vector3(1.96f, 2.5f, 1.65f), team);
    }

    private static void Housing(Node3D r, Material team, Material glow)
    {
        var glass = Palette.Mat(Palette.Glass, 0.15f, 0.5f);
        Box(r, new Vector3(1.9f, 0.08f, 1.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.ConcreteDark));
        Tower(r, new Vector3(-0.42f, 0, -0.38f), new Vector3(0.82f, 1.9f, 0.82f), Palette.Mat(Palette.Concrete), glass, team);
        Tower(r, new Vector3(0.45f, 0, 0.42f), new Vector3(0.8f, 1.25f, 0.72f), Palette.Mat(new Color(0.86f, 0.83f, 0.76f)), glass, team);
        Box(r, new Vector3(0.05f, 0.05f, 0.7f), new Vector3(0.86f, 0.6f, 0.42f), glow);
    }

    private static void Tower(Node3D r, Vector3 at, Vector3 size, Material wall, Material glass, Material roof)
    {
        Box(r, size, at + new Vector3(0, size.Y / 2 + 0.08f, 0), wall);
        int floors = (int)(size.Y / 0.3f) - 1;
        for (int i = 0; i < floors; i++)
            Box(r, new Vector3(size.X + 0.02f, 0.11f, size.Z + 0.02f), at + new Vector3(0, 0.36f + i * 0.3f, 0), glass);
        Box(r, new Vector3(size.X + 0.04f, 0.08f, size.Z + 0.04f), at + new Vector3(0, size.Y + 0.12f, 0), roof);
    }

    private static void Farm(Node3D r, Material team)
    {
        Box(r, new Vector3(2.9f, 0.06f, 2.9f), new Vector3(0, 0.03f, 0), Palette.Mat(Palette.Soil));
        for (int i = 0; i < 7; i++)
        {
            var c = i % 2 == 0 ? Palette.CropGreen : Palette.Crop;
            Box(r, new Vector3(1.75f, 0.16f, 0.22f), new Vector3(-0.45f, 0.1f, -1.13f + i * 0.375f), Palette.Mat(c));
        }
        Box(r, new Vector3(0.75f, 0.5f, 0.95f), new Vector3(0.95f, 0.3f, -0.7f), Palette.Mat(new Color(0.88f, 0.86f, 0.8f)));
        Prism(r, new Vector3(0.85f, 0.35f, 1.05f), new Vector3(0.95f, 0.72f, -0.7f), team);
        Cyl(r, 0.26f, 0.26f, 1.05f, new Vector3(1.0f, 0.55f, 0.6f), Palette.Mat(Palette.MetalLight, 0.4f, 0.5f), 12);
        Hemisphere(r, 0.26f, new Vector3(1.0f, 1.07f, 0.6f), Palette.Mat(Palette.MetalLight, 0.4f, 0.5f));
    }

    private static void Mine(Node3D r, Material team)
    {
        var metal = Palette.Mat(Palette.Metal, 0.5f, 0.6f);
        Box(r, new Vector3(1.9f, 0.08f, 1.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.Asphalt));
        foreach (var (x, z) in new[] { (-0.55f, -0.65f), (-0.05f, -0.65f), (-0.55f, -0.15f), (-0.05f, -0.15f) })
            Box(r, new Vector3(0.08f, 1.55f, 0.08f), new Vector3(x, 0.85f, z), metal);
        for (int i = 0; i < 3; i++)
            Box(r, new Vector3(0.58f, 0.05f, 0.58f), new Vector3(-0.3f, 0.5f + i * 0.45f, -0.4f), metal);
        var wheel = new Node3D { Name = "Wheel", Position = new Vector3(-0.3f, 1.72f, -0.4f) };
        r.AddChild(wheel);
        var w = Cyl(wheel, 0.3f, 0.3f, 0.07f, Vector3.Zero, Palette.Mat(Palette.MetalLight, 0.4f, 0.6f), 10);
        w.RotationDegrees = new Vector3(90, 0, 0);
        Box(wheel, new Vector3(0.56f, 0.05f, 0.09f), Vector3.Zero, metal);
        Box(r, new Vector3(0.75f, 0.5f, 0.65f), new Vector3(0.5f, 0.33f, 0.45f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(0.79f, 0.1f, 0.69f), new Vector3(0.5f, 0.6f, 0.45f), team);
        var pile = Sphere(r, 0.35f, new Vector3(-0.45f, 0.08f, 0.5f), Palette.Mat(new Color(0.55f, 0.38f, 0.22f)), 7, 4);
        pile.Scale = new Vector3(1.2f, 0.6f, 1f);
        var belt = Box(r, new Vector3(0.9f, 0.05f, 0.14f), new Vector3(-0.35f, 0.55f, 0.05f), metal);
        belt.RotationDegrees = new Vector3(0, 90, 35);
    }

    private static void Thermal(Node3D r, Material team)
    {
        var concrete = Palette.Mat(Palette.Concrete);
        Box(r, new Vector3(2.9f, 0.08f, 2.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.ConcreteDark));
        foreach (var (x, z) in new[] { (-0.7f, -0.55f), (0.35f, -0.85f) })
        {
            Cyl(r, 0.42f, 0.62f, 1.1f, new Vector3(x, 0.63f, z), concrete, 16);
            Cyl(r, 0.5f, 0.42f, 0.6f, new Vector3(x, 1.48f, z), concrete, 16);
            Cyl(r, 0.44f, 0.44f, 0.02f, new Vector3(x, 1.78f, z), Palette.Mat(Palette.Metal), 16);
            Smoke(r, new Vector3(x, 1.8f, z), new Color(0.95f, 0.95f, 0.95f, 0.55f), 0.45f);
        }
        Box(r, new Vector3(1.3f, 0.7f, 0.85f), new Vector3(0.55f, 0.43f, 0.75f), Palette.Mat(Palette.MetalLight));
        Box(r, new Vector3(1.34f, 0.14f, 0.89f), new Vector3(0.55f, 0.72f, 0.75f), team);
        Cyl(r, 0.08f, 0.12f, 2.1f, new Vector3(1.15f, 1.1f, -0.1f), concrete, 10);
        Cyl(r, 0.085f, 0.09f, 0.25f, new Vector3(1.15f, 1.95f, -0.1f), team, 10);
        Smoke(r, new Vector3(1.15f, 2.2f, -0.1f), new Color(0.35f, 0.35f, 0.37f, 0.5f), 0.18f);
    }

    /// <summary>A tokamak hall: white dome over a glowing plasma ring, team-coloured service block and heat exchangers.</summary>
    private static void Fusion(Node3D r, Material team, Material glow)
    {
        var concrete = Palette.Mat(Palette.Concrete);
        Box(r, new Vector3(2.9f, 0.08f, 2.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.ConcreteDark));
        Cyl(r, 1.05f, 1.15f, 0.9f, new Vector3(-0.2f, 0.53f, -0.15f), concrete, 24);
        Hemisphere(r, 1.05f, new Vector3(-0.2f, 0.98f, -0.15f), Palette.Mat(new Color(0.92f, 0.93f, 0.95f), 0.35f));
        var ring = new MeshInstance3D
        {
            Mesh = CachedTorus(1.1f, 1.32f), Position = new Vector3(-0.2f, 1.02f, -0.15f),
            MaterialOverride = Palette.Mat(new Color(0.35f, 0.8f, 1f), 0.3f, 0f, 2.4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        r.AddChild(ring);
        Cyl(r, 0.08f, 0.08f, 0.5f, new Vector3(-0.2f, 2.2f, -0.15f), Palette.Mat(Palette.MetalLight), 8);
        Sphere(r, 0.11f, new Vector3(-0.2f, 2.48f, -0.15f), glow, 10, 6);
        Box(r, new Vector3(0.9f, 0.75f, 0.7f), new Vector3(0.85f, 0.45f, 0.95f), Palette.Mat(Palette.MetalLight));
        Box(r, new Vector3(0.94f, 0.12f, 0.74f), new Vector3(0.85f, 0.86f, 0.95f), team);
        foreach (var x in new[] { 0.75f, 1.1f })
            Cyl(r, 0.14f, 0.16f, 0.7f, new Vector3(x, 0.43f, -0.95f), Palette.Mat(Palette.Metal), 12);
    }

    private static void Solar(Node3D r, Material team)
    {
        Box(r, new Vector3(2.9f, 0.04f, 2.9f), new Vector3(0, 0.02f, 0), Palette.Mat(new Color(0.48f, 0.5f, 0.42f)));
        var panel = Palette.Mat(Palette.Solar, 0.15f, 0.6f);
        var frame = Palette.Mat(Palette.MetalLight);
        for (int ix = 0; ix < 3; ix++)
            for (int iz = 0; iz < 3; iz++)
            {
                var at = new Vector3(-0.92f + ix * 0.92f, 0.3f, -0.9f + iz * 0.88f);
                Box(r, new Vector3(0.05f, 0.28f, 0.05f), at + new Vector3(0, -0.14f, 0), frame);
                var p = Box(r, new Vector3(0.82f, 0.04f, 0.6f), at, panel);
                p.RotationDegrees = new Vector3(28, 0, 0);
            }
        Box(r, new Vector3(0.3f, 0.3f, 0.25f), new Vector3(1.25f, 0.15f, 1.3f), team);
    }

    private static void Business(Node3D r, Material team, Material glow)
    {
        Box(r, new Vector3(2.9f, 0.08f, 2.9f), new Vector3(0, 0.04f, 0), Palette.Mat(new Color(0.72f, 0.72f, 0.7f)));
        var glass = Palette.Mat(new Color(0.2f, 0.34f, 0.46f), 0.22f, 0.45f);
        Box(r, new Vector3(1.3f, 2.9f, 1.3f), new Vector3(-0.35f, 1.53f, -0.35f), glass);
        for (int i = 0; i < 9; i++)
            Box(r, new Vector3(1.34f, 0.04f, 1.34f), new Vector3(-0.35f, 0.4f + i * 0.32f, -0.35f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(1.36f, 0.16f, 1.36f), new Vector3(-0.35f, 3.03f, -0.35f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(0.9f, 0.18f, 0.9f), new Vector3(-0.35f, 3.18f, -0.35f), Palette.Mat(Palette.ConcreteDark));
        Box(r, new Vector3(1.38f, 0.05f, 1.38f), new Vector3(-0.35f, 3.1f, -0.35f), glow);
        Cyl(r, 0.02f, 0.02f, 0.4f, new Vector3(-0.35f, 3.42f, -0.35f), Palette.Mat(Palette.MetalLight), 6);
        Box(r, new Vector3(1.0f, 0.65f, 1.7f), new Vector3(0.85f, 0.4f, 0.35f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(1.02f, 0.2f, 1.72f), new Vector3(0.85f, 0.5f, 0.35f), glass);
        Box(r, new Vector3(1.04f, 0.06f, 1.74f), new Vector3(0.85f, 0.76f, 0.35f), team);
    }

    private static void Barracks(Node3D r, Material team, Material glow)
    {
        var olive = Palette.Mat(new Color(0.42f, 0.45f, 0.36f));
        Box(r, new Vector3(2.9f, 0.06f, 2.9f), new Vector3(0, 0.03f, 0), Palette.Mat(new Color(0.5f, 0.5f, 0.45f)));
        Box(r, new Vector3(1.9f, 0.7f, 1.1f), new Vector3(-0.35f, 0.4f, -0.75f), olive);
        Box(r, new Vector3(1.94f, 0.14f, 1.14f), new Vector3(-0.35f, 0.62f, -0.75f), team);
        Prism(r, new Vector3(1.0f, 0.55f, 1.2f), new Vector3(0.95f, 0.33f, -0.7f), olive);
        Box(r, new Vector3(0.04f, 0.04f, 1.22f), new Vector3(0.95f, 0.62f, -0.7f), glow);
        Cyl(r, 0.62f, 0.62f, 0.04f, new Vector3(0.45f, 0.08f, 0.65f), Palette.Mat(Palette.Asphalt), 20);
        var ring = new MeshInstance3D { Mesh = CachedTorus(0.42f, 0.48f), MaterialOverride = Palette.Mat(new Color(0.95f, 0.85f, 0.3f)), Position = new Vector3(0.45f, 0.1f, 0.65f) };
        r.AddChild(ring);
        Box(r, new Vector3(0.06f, 1.3f, 0.06f), new Vector3(-1.15f, 0.65f, 0.95f), Palette.Mat(Palette.Metal));
        Box(r, new Vector3(0.4f, 0.25f, 0.4f), new Vector3(-1.15f, 1.38f, 0.95f), olive);
        Box(r, new Vector3(0.44f, 0.05f, 0.44f), new Vector3(-1.15f, 1.52f, 0.95f), team);
        Cyl(r, 0.02f, 0.02f, 1.6f, new Vector3(-0.9f, 1.0f, -1.1f), Palette.Mat(Palette.MetalLight), 6);
        Box(r, new Vector3(0.5f, 0.3f, 0.03f), new Vector3(-0.63f, 1.62f, -1.1f), team);
    }

    private static void Factory(Node3D r, Material team, Material glow)
    {
        var wall = Palette.Mat(Palette.MetalLight, 0.6f, 0.3f);
        var roof = Palette.Mat(Palette.Metal, 0.5f, 0.5f);
        Box(r, new Vector3(3.9f, 0.08f, 3.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.Asphalt));
        Box(r, new Vector3(2.9f, 1.0f, 2.3f), new Vector3(-0.35f, 0.58f, -0.5f), wall);
        for (int i = 0; i < 4; i++)
            Prism(r, new Vector3(0.725f, 0.42f, 2.3f), new Vector3(-1.44f + i * 0.725f, 1.29f, -0.5f), roof);
        Box(r, new Vector3(2.94f, 0.12f, 2.34f), new Vector3(-0.35f, 0.98f, -0.5f), team);
        Box(r, new Vector3(1.1f, 0.72f, 0.05f), new Vector3(-0.35f, 0.44f, 0.66f), Palette.Mat(Palette.Asphalt));
        Box(r, new Vector3(1.0f, 0.06f, 0.06f), new Vector3(-0.35f, 0.83f, 0.68f), glow);
        Cyl(r, 0.12f, 0.16f, 1.9f, new Vector3(1.45f, 1.0f, -1.3f), Palette.Mat(Palette.ConcreteDark), 10);
        Smoke(r, new Vector3(1.45f, 2.0f, -1.3f), new Color(0.4f, 0.4f, 0.42f, 0.5f), 0.2f);
        Cyl(r, 0.3f, 0.3f, 0.7f, new Vector3(1.4f, 0.43f, 0.55f), Palette.Mat(Palette.Concrete, 0.4f, 0.3f), 12);
        Cyl(r, 0.3f, 0.3f, 0.7f, new Vector3(1.4f, 0.43f, 1.25f), Palette.Mat(Palette.Concrete, 0.4f, 0.3f), 12);
    }

    private static void Spaceport(Node3D r, Material team, Material glow)
    {
        var white = Palette.Mat(new Color(0.93f, 0.93f, 0.92f), 0.4f);
        Box(r, new Vector3(3.9f, 0.08f, 3.9f), new Vector3(0, 0.04f, 0), Palette.Mat(Palette.Concrete));
        Cyl(r, 1.0f, 1.15f, 0.28f, new Vector3(0.45f, 0.22f, 0.35f), Palette.Mat(Palette.ConcreteDark), 20);
        Cyl(r, 0.22f, 0.22f, 2.3f, new Vector3(0.45f, 1.5f, 0.35f), white, 14);
        Cyl(r, 0.0f, 0.22f, 0.55f, new Vector3(0.45f, 2.92f, 0.35f), team, 14);
        Cyl(r, 0.23f, 0.23f, 0.12f, new Vector3(0.45f, 2.1f, 0.35f), team, 14);
        foreach (var dz in new[] { -0.3f, 0.3f })
        {
            Cyl(r, 0.1f, 0.1f, 1.3f, new Vector3(0.45f, 1.0f, 0.35f + dz), white, 10);
            Cyl(r, 0.0f, 0.1f, 0.25f, new Vector3(0.45f, 1.77f, 0.35f + dz), white, 10);
        }
        Box(r, new Vector3(0.28f, 3.0f, 0.28f), new Vector3(-0.2f, 1.6f, 0.35f), Palette.Mat(Palette.Metal, 0.5f, 0.6f));
        Box(r, new Vector3(0.45f, 0.06f, 0.08f), new Vector3(0.05f, 2.4f, 0.35f), Palette.Mat(Palette.Metal, 0.5f, 0.6f));
        Sphere(r, 0.05f, new Vector3(-0.2f, 3.15f, 0.35f), glow);
        Box(r, new Vector3(1.1f, 0.6f, 0.85f), new Vector3(-1.2f, 0.38f, -1.25f), Palette.Mat(Palette.Concrete));
        Box(r, new Vector3(1.12f, 0.18f, 0.87f), new Vector3(-1.2f, 0.45f, -1.25f), Palette.Mat(Palette.Glass, 0.1f, 0.6f));
        Box(r, new Vector3(1.14f, 0.07f, 0.89f), new Vector3(-1.2f, 0.7f, -1.25f), team);
    }

    // Units ---------------------------------------------------------------------------------

    private static void Worker(Node3D r, Material team)
    {
        var body = new Node3D { Name = "Body" };
        r.AddChild(body);
        var pants = Palette.Mat(new Color(0.22f, 0.27f, 0.36f));
        Box(body, new Vector3(0.14f, 0.26f, 0.2f), new Vector3(0, 0.13f, 0), pants);
        Box(body, new Vector3(0.2f, 0.28f, 0.3f), new Vector3(0, 0.4f, 0), team);
        Sphere(body, 0.1f, new Vector3(0, 0.63f, 0), Palette.Mat(Palette.Skin), 8, 5);
        Hemisphere(body, 0.115f, new Vector3(0, 0.66f, 0), Palette.Mat(Palette.HardHat, 0.5f));
        var cargo = Box(body, new Vector3(0.18f, 0.18f, 0.18f), new Vector3(-0.17f, 0.42f, 0), Palette.Mat(Palette.Wood));
        cargo.Name = "Cargo";
        cargo.Visible = false;
    }

    private static void Infantry(Node3D r, Material team)
    {
        var body = new Node3D { Name = "Body" };
        r.AddChild(body);
        var olive = Palette.Mat(new Color(0.3f, 0.33f, 0.26f));
        Box(body, new Vector3(0.15f, 0.28f, 0.22f), new Vector3(0, 0.14f, 0), olive);
        Box(body, new Vector3(0.22f, 0.3f, 0.32f), new Vector3(0, 0.43f, 0), team);
        Sphere(body, 0.1f, new Vector3(0, 0.67f, 0), Palette.Mat(Palette.Skin), 8, 5);
        Hemisphere(body, 0.12f, new Vector3(0, 0.69f, 0), olive);
        Box(body, new Vector3(0.45f, 0.06f, 0.06f), new Vector3(0.18f, 0.45f, 0.12f), Palette.Mat(Palette.Metal, 0.4f, 0.5f));
        Box(body, new Vector3(0.12f, 0.2f, 0.26f), new Vector3(-0.15f, 0.45f, 0), olive);
    }

    private static void Tank(Node3D r, Material team, Material glow)
    {
        var dark = Palette.Mat(Palette.Asphalt);
        foreach (var z in new[] { -0.3f, 0.3f })
            Box(r, new Vector3(1.05f, 0.24f, 0.18f), new Vector3(0, 0.13f, z), dark);
        Box(r, new Vector3(0.98f, 0.24f, 0.56f), new Vector3(0, 0.3f, 0), team);
        Prism(r, new Vector3(0.2f, 0.16f, 0.56f), new Vector3(0.52f, 0.25f, 0), team).RotationDegrees = new Vector3(0, 0, -90);
        var turret = new Node3D { Name = "Turret", Position = new Vector3(-0.08f, 0.5f, 0) };
        r.AddChild(turret);
        Box(turret, new Vector3(0.5f, 0.18f, 0.44f), Vector3.Zero, Palette.Mat(new Color(0.35f, 0.38f, 0.34f)));
        Box(turret, new Vector3(0.52f, 0.04f, 0.46f), new Vector3(0, 0.1f, 0), team);
        var barrel = Cyl(turret, 0.035f, 0.045f, 0.65f, new Vector3(0.55f, 0.02f, 0), Palette.Mat(Palette.Metal, 0.4f, 0.6f), 8);
        barrel.RotationDegrees = new Vector3(0, 0, -90);
        Box(turret, new Vector3(0.08f, 0.05f, 0.08f), new Vector3(-0.15f, 0.12f, 0.12f), glow);
    }

    private static void Drone(Node3D r, Material team, Material glow)
    {
        var body = new Node3D { Name = "Body", Position = new Vector3(0, 1.5f, 0) };
        r.AddChild(body);
        Box(body, new Vector3(0.34f, 0.1f, 0.26f), Vector3.Zero, team);
        Box(body, new Vector3(0.16f, 0.06f, 0.12f), new Vector3(0.12f, -0.06f, 0), Palette.Mat(Palette.Metal));
        Sphere(body, 0.05f, new Vector3(0.0f, -0.07f, 0), glow, 8, 4);
        var arm = Palette.Mat(Palette.Metal, 0.5f, 0.4f);
        var rotors = new Node3D { Name = "Rotors" };
        body.AddChild(rotors);
        foreach (var a in new[] { 45f, 135f, 225f, 315f })
        {
            var dir = new Vector3(Mathf.Cos(Mathf.DegToRad(a)), 0, Mathf.Sin(Mathf.DegToRad(a)));
            var armMesh = Box(body, new Vector3(0.32f, 0.03f, 0.04f), dir * 0.2f, arm);
            armMesh.RotationDegrees = new Vector3(0, -a, 0);
            var rotor = Cyl(rotors, 0.13f, 0.13f, 0.01f, dir * 0.34f + new Vector3(0, 0.05f, 0), Palette.Unshaded(new Color(0.85f, 0.9f, 0.95f, 0.35f)), 12);
            rotor.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            Box(rotors, new Vector3(0.26f, 0.012f, 0.03f), dir * 0.34f + new Vector3(0, 0.055f, 0), arm);
        }
    }

    private static void Artillery(Node3D r, Material team, Material glow)
    {
        var dark = Palette.Mat(Palette.Asphalt);
        foreach (var z in new[] { -0.3f, 0.3f })
            for (int i = 0; i < 3; i++)
            {
                var w = Cyl(r, 0.13f, 0.13f, 0.1f, new Vector3(-0.3f + i * 0.3f, 0.13f, z), dark, 10);
                w.RotationDegrees = new Vector3(90, 0, 0);
            }
        Box(r, new Vector3(1.0f, 0.2f, 0.5f), new Vector3(0, 0.3f, 0), team);
        Box(r, new Vector3(0.28f, 0.26f, 0.48f), new Vector3(0.38f, 0.52f, 0), Palette.Mat(new Color(0.35f, 0.38f, 0.34f)));
        Box(r, new Vector3(0.05f, 0.1f, 0.4f), new Vector3(0.53f, 0.55f, 0), Palette.Mat(Palette.Glass, 0.1f, 0.5f));
        var turret = new Node3D { Name = "Turret", Position = new Vector3(-0.2f, 0.48f, 0) };
        r.AddChild(turret);
        Box(turret, new Vector3(0.36f, 0.18f, 0.36f), Vector3.Zero, Palette.Mat(new Color(0.35f, 0.38f, 0.34f)));
        var barrel = Cyl(turret, 0.04f, 0.055f, 1.15f, new Vector3(0.45f, 0.3f, 0), Palette.Mat(Palette.Metal, 0.4f, 0.6f), 8);
        barrel.RotationDegrees = new Vector3(0, 0, -62);
        Box(turret, new Vector3(0.08f, 0.05f, 0.08f), new Vector3(-0.12f, 0.12f, 0.1f), glow);
    }

    // Nodes ---------------------------------------------------------------------------------

    private static void Tree(Node3D r, RandomNumberGenerator rng)
    {
        float s = rng.RandfRange(0.85f, 1.2f);
        var t = new Node3D { Name = "Tree", Position = new Vector3(rng.RandfRange(-0.15f, 0.15f), 0, rng.RandfRange(-0.15f, 0.15f)), Scale = Vector3.One * s };
        r.AddChild(t);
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

    private static void OreRocks(Node3D r, RandomNumberGenerator rng)
    {
        var rocks = new Node3D { Name = "Rocks" };
        r.AddChild(rocks);
        var rock = Palette.Mat(new Color(0.5f, 0.47f, 0.45f), 0.95f);
        for (int i = 0; i < 3; i++)
        {
            var m = Sphere(rocks, rng.RandfRange(0.2f, 0.32f), new Vector3(rng.RandfRange(-0.22f, 0.22f), 0.1f, rng.RandfRange(-0.22f, 0.22f)), rock, 6, 4);
            m.Scale = new Vector3(1f, rng.RandfRange(0.6f, 0.9f), 1f);
        }
        var ore = Palette.Mat(Palette.Ore, 0.35f, 0.4f, 0.35f);
        for (int i = 0; i < 3; i++)
        {
            var c = Cyl(rocks, 0.0f, 0.08f, rng.RandfRange(0.35f, 0.55f), new Vector3(rng.RandfRange(-0.2f, 0.2f), 0.25f, rng.RandfRange(-0.2f, 0.2f)), ore, 5);
            c.RotationDegrees = new Vector3(rng.RandfRange(-20, 20), 0, rng.RandfRange(-20, 20));
        }
        rocks.RotationDegrees = new Vector3(0, rng.RandfRange(0, 360), 0);
    }

    /// <summary>Construction site: corner poles, level rings and safety stripes around the footprint.</summary>
    public static Node3D Scaffold(int size, float height)
    {
        var root = new Node3D { Name = "Scaffold" };
        var pole = Palette.Mat(new Color(0.95f, 0.72f, 0.18f), 0.6f, 0.2f);
        var beam = Palette.Mat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.4f);
        float h = size / 2f - 0.08f;
        foreach (var (x, z) in new[] { (-h, -h), (h, -h), (-h, h), (h, h) })
            Box(root, new Vector3(0.07f, height, 0.07f), new Vector3(x, height / 2, z), pole);
        int levels = Mathf.Max(2, (int)(height / 0.6f));
        for (int i = 1; i <= levels; i++)
        {
            float y = height * i / levels;
            Box(root, new Vector3(size - 0.12f, 0.04f, 0.04f), new Vector3(0, y, -h), beam);
            Box(root, new Vector3(size - 0.12f, 0.04f, 0.04f), new Vector3(0, y, h), beam);
            Box(root, new Vector3(0.04f, 0.04f, size - 0.12f), new Vector3(-h, y, 0), beam);
            Box(root, new Vector3(0.04f, 0.04f, size - 0.12f), new Vector3(h, y, 0), beam);
        }
        Box(root, new Vector3(size - 0.05f, 0.03f, size - 0.05f), new Vector3(0, 0.015f, 0), Palette.Mat(new Color(0.55f, 0.46f, 0.34f)));
        return root;
    }

    // Effects -------------------------------------------------------------------------------

    private static void Smoke(Node3D r, Vector3 at, Color color, float size)
    {
        var p = new CpuParticles3D
        {
            Name = "Smoke", Position = at, Amount = 10, Lifetime = 3.0f, Preprocess = 3.0f,
            Direction = Vector3.Up, Spread = 12f, InitialVelocityMin = 0.35f, InitialVelocityMax = 0.55f,
            Gravity = new Vector3(0.12f, 0.05f, 0.04f), ScaleAmountMin = 0.8f, ScaleAmountMax = 1.2f,
            LocalCoords = false,
        };
        var mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 8, Rings = 4 };
        var mat = Palette.Unshaded(color);
        mat.VertexColorUseAsAlbedo = true;
        mesh.Material = mat;
        p.Mesh = mesh;
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 0.4f));
        curve.AddPoint(new Vector2(1, 1.6f));
        p.ScaleAmountCurve = curve;
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1, 1, 1, color.A));
        ramp.SetColor(1, new Color(1, 1, 1, 0));
        p.ColorRamp = ramp;
        p.Color = new Color(color.R, color.G, color.B, 1);
        p.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        r.AddChild(p);
    }

    // Primitive helpers -----------------------------------------------------------------------

    public static MeshInstance3D Box(Node3D parent, Vector3 size, Vector3 pos, Material mat)
    {
        var key = $"box{size}";
        if (!MeshCache.TryGetValue(key, out var mesh)) MeshCache[key] = mesh = new BoxMesh { Size = size };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Cyl(Node3D parent, float top, float bottom, float height, Vector3 pos, Material mat, int segments = 12)
    {
        var key = $"cyl{top},{bottom},{height},{segments}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new CylinderMesh { TopRadius = top, BottomRadius = bottom, Height = height, RadialSegments = segments, Rings = 1 };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Sphere(Node3D parent, float radius, Vector3 pos, Material mat, int segments = 12, int rings = 6)
    {
        var key = $"sph{radius},{segments},{rings}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = segments, Rings = rings };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Hemisphere(Node3D parent, float radius, Vector3 pos, Material mat)
    {
        var key = $"hemi{radius}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new SphereMesh { Radius = radius, Height = radius, IsHemisphere = true, RadialSegments = 16, Rings = 6 };
        return Add(parent, mesh, pos, mat);
    }

    public static MeshInstance3D Prism(Node3D parent, Vector3 size, Vector3 pos, Material mat)
    {
        var key = $"prism{size}";
        if (!MeshCache.TryGetValue(key, out var mesh)) MeshCache[key] = mesh = new PrismMesh { Size = size };
        return Add(parent, mesh, pos, mat);
    }

    public static Mesh CachedTorus(float inner, float outer)
    {
        var key = $"torus{inner},{outer}";
        if (!MeshCache.TryGetValue(key, out var mesh))
            MeshCache[key] = mesh = new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = 32, RingSegments = 4 };
        return mesh;
    }

    private static MeshInstance3D Add(Node3D parent, Mesh mesh, Vector3 pos, Material mat)
    {
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos, MaterialOverride = mat };
        parent.AddChild(mi);
        return mi;
    }
}
