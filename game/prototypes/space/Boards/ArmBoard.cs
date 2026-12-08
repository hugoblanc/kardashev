using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Prototypes.Space.Boards;

/// <summary>
/// Age 4 board: a stretch of the Orion arm as a continuous playing surface, no graph and no lanes. Stars are the
/// places where one builds (a Dyson swarm is the base of this age), nebulae are the fields harvesters work, fleets
/// cross open space like units cross the age-1 map.
/// </summary>
public sealed partial class ArmBoard : Board
{
    public static readonly Vector3 Sol = new(92, 0, 150);

    private static readonly (string Name, Vector3 At, int Owner, Color Colour, float Size)[] Stars =
    [
        ("Soleil", Sol, 0, new Color(1f, 0.85f, 0.55f), 1f),
        ("Alpha du Centaure", new(122, 0, 168), 0, new Color(1f, 0.9f, 0.65f), 1.1f),
        ("Étoile de Barnard", new(70, 0, 118), 0, new Color(1f, 0.55f, 0.35f), 0.7f),
        ("Epsilon Eridani", new(120, 0, 126), 0, new Color(1f, 0.75f, 0.45f), 0.8f),
        ("Sirius", new(214, 0, 96), 1, new Color(0.75f, 0.85f, 1f), 1.4f),
        ("Procyon", new(236, 0, 126), 1, new Color(0.95f, 0.95f, 0.85f), 1.1f),
        ("Tau Ceti", new(196, 0, 66), 1, new Color(1f, 0.85f, 0.6f), 0.9f),
        ("Wolf 359", new(48, 0, 176), -1, new Color(1f, 0.45f, 0.3f), 0.6f),
        ("Lalande 21185", new(150, 0, 192), -1, new Color(1f, 0.55f, 0.35f), 0.65f),
        ("Véga", new(268, 0, 64), -1, new Color(0.75f, 0.85f, 1f), 1.3f),
        ("Altaïr", new(170, 0, 140), -1, new Color(0.9f, 0.92f, 1f), 1f),
        ("Kapteyn", new(36, 0, 96), -1, new Color(1f, 0.6f, 0.4f), 0.6f),
    ];

    public override int Age => 4;
    public override string MapName => "Bras d'Orion";
    public override Vector2 Size => new(300, 240);
    public override float MinZoom => 18f;
    public override float MaxZoom => 200f;
    public override float ShipSpeed => 16f;
    public override string ShipName => "croiseur";
    public override (string Name, Color Colour)[] Resources =>
        [("Énergie des essaims", UiTheme.Credits), ("Gaz de nébuleuse", new Color(0.85f, 0.55f, 1f)), ("Matière exotique", UiTheme.Energy)];

    private readonly List<Node3D> _swarms = new();

    protected override void Build()
    {
        Stock["Énergie des essaims"] = 18400;
        Stock["Gaz de nébuleuse"] = 2300;
        Stock["Matière exotique"] = 75;
        BuildArmBackground();
        foreach (var (name, at, owner, colour, size) in Stars) Star(name, at, owner, colour, size);
        AddPortal(Sol + new Vector3(0, 0, 7f), 2, "Descendre : système solaire (âge 3)");

        var nebula = Nebula(new Vector3(160, 0, 98), new Color(0.75f, 0.4f, 1f), 3);
        Nebula(new Vector3(60, 0, 60), new Color(0.35f, 0.7f, 1f), 9);
        var field = new Field { Position = nebula, Resource = "Gaz de nébuleuse" };
        Fields.Add(field);
        for (int i = 0; i < 4; i++) SpawnHarvester(0, field, Stars[3].At + new Vector3(5, 0, 0), i * 0.25f, size: 1.4f);
        var exotic = new Field { Position = new Vector3(232, 0, 170), Resource = "Matière exotique" };
        Fields.Add(exotic);
        var deposit = BoardKit.Deposit(new Color(0.4f, 1f, 0.85f), 7);
        deposit.Position = exotic.Position;
        deposit.Scale = Vector3.One * 1.8f;
        AddChild(deposit);
        Name3D("Matière exotique (étoile à neutrons)", exotic.Position + new Vector3(0, 2.5f, 0), new Color(0.6f, 1f, 0.9f), 16);
        for (int i = 0; i < 2; i++) SpawnHarvester(1, exotic, Stars[5].At + new Vector3(0, 0, 6), 0.2f + i * 0.5f, size: 1.4f);

        for (int i = 0; i < 12; i++) Spawn(0, CraftRole.Warship, new Vector3(140 + i % 4 * 3.4f, 0, 150 + i / 4 * 3.4f), 1.5f);
        for (int i = 0; i < 9; i++) Spawn(1, CraftRole.Warship, new Vector3(196 + i % 3 * 3.4f, 0, 110 + i / 3 * 3.4f), 1.5f);
    }

    /// <summary>The arm itself: a dense band of faint background stars and dust crossing the plate.</summary>
    private void BuildArmBackground()
    {
        var rng = new RandomNumberGenerator { Seed = 21 };
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new SphereMesh { Radius = 0.09f, Height = 0.18f, RadialSegments = 6, Rings = 3 }, InstanceCount = 5200 };
        for (int i = 0; i < mm.InstanceCount; i++)
        {
            float x = rng.RandfRange(-10, Size.X + 10);
            float centre = 150 - 0.45f * (x - 150) + 18 * Mathf.Sin(x / 60f);
            float z = centre + rng.Randfn(0, 36);
            float s = rng.RandfRange(0.5f, 1.4f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * s), new Vector3(x, rng.RandfRange(-5f, -1f), z)));
            var tint = new Color(0.75f, 0.82f, 1f).Lerp(new Color(1f, 0.85f, 0.7f), rng.Randf());
            mm.SetInstanceColor(i, tint * rng.RandfRange(0.35f, 1f));
        }
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int i = 0; i < 14; i++)
        {
            float x = 10 + i * 22;
            var dust = SpaceKit.Glow(70, new Color(0.35f, 0.4f, 0.7f, 0.18f));
            dust.Position = new Vector3(x, -6, 150 - 0.45f * (x - 150) + 18 * Mathf.Sin(x / 60f));
            AddChild(dust);
        }
    }

    private void Star(string name, Vector3 at, int owner, Color colour, float size)
    {
        if (owner >= 0) Holders.Add(owner);
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.6f * size, Height = 3.2f * size }, Position = at, MaterialOverride = SpaceKit.Emissive(colour, 3f) });
        var glow = SpaceKit.Glow(16 * size, colour with { A = 0.9f });
        glow.Position = at;
        AddChild(glow);
        Landmarks.Add((at, owner < 0 ? colour * 0.8f : Palette.TeamColor(owner), 2.5f * size));
        var labelColour = owner < 0 ? new Color(0.85f, 0.86f, 0.9f) : Palette.TeamColor(owner).Lightened(0.4f);
        Name3D(owner < 0 ? name : $"{name} ({(owner == 0 ? "vous" : "Chine")})", at + new Vector3(0, 3.5f * size, 0), labelColour, 18);
        if (owner < 0) return;
        Territory(at, 15 + 6 * size, owner);
        // A Dyson swarm: the base of a civilisation at this age, team-coloured mirrors around its star.
        var swarm = new Node3D { Position = at };
        var mirror = SpaceKit.Emissive(Palette.TeamColor(owner).Lightened(0.3f), 0.8f);
        int n = owner == 0 && name == "Soleil" ? 40 : 18;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * i / n;
            float r = 4.5f * size + (i % 3) * 0.7f;
            var panel = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.06f, RadialSegments = 6 }, MaterialOverride = mirror };
            panel.Position = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a * 3) * 0.5f, Mathf.Sin(a) * r);
            panel.Rotation = new Vector3(0, -a, 1.2f);
            swarm.AddChild(panel);
        }
        AddChild(swarm);
        _swarms.Add(swarm);
    }

    private Vector3 Nebula(Vector3 centre, Color colour, int seed)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        for (int i = 0; i < 9; i++)
        {
            var g = SpaceKit.Glow(rng.RandfRange(14, 26), colour with { A = 0.35f });
            g.Position = centre + new Vector3(rng.RandfRange(-11, 11), -1, rng.RandfRange(-8, 8));
            AddChild(g);
        }
        Name3D("Nébuleuse", centre + new Vector3(0, 2f, 0), colour.Lightened(0.4f), 16);
        Landmarks.Add((centre, colour with { A = 0.5f }, 9f));
        return centre;
    }

    protected override void Animate(float dt)
    {
        foreach (var s in _swarms) s.RotateY(dt * 0.05f);
    }
}
