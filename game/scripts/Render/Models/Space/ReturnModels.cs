using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Provisional shapes for the ways back to a lost map and the satellites (lot 4): the Pas de tir on the Earth, the
/// Constellation in orbit, and the Station module and Return capsule, which never stand on a map and only show as
/// icons in the production queue. Primitives, like the rest of the orbit, until the final models (lot 9).
/// </summary>
public static class ReturnModels
{
    public static readonly ModelSpec LaunchPad = new(Kardashev.Sim.Content.GameContent.LaunchPadKey, ModelKind.Building, 2.6f, 3, (o, s) => new LaunchPadModel(o, s));
    public static readonly ModelSpec Constellation = new(Kardashev.Sim.Content.GameContent.ConstellationKey, ModelKind.Unit, 0.9f, 1, (o, s) => new SatelliteModel(Kardashev.Sim.Content.GameContent.ConstellationKey, o, s, false));
    public static readonly ModelSpec StationModule = new("station_module", ModelKind.Unit, 0.9f, 1, (o, s) => new SatelliteModel("station_module", o, s, true));
    public static readonly ModelSpec ReturnCapsule = new("return_capsule", ModelKind.Unit, 0.8f, 1, (o, s) => new CapsuleModel(o, s));
}

/// <summary>A concrete pad, a service tower and a rocket in the owner's colour, standing ready.</summary>
public sealed class LaunchPadModel : Model
{
    public LaunchPadModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.LaunchPadKey, owner, seed)
    {
        var concrete = Palette.Mat(new Color(0.55f, 0.55f, 0.53f), 0.9f, 0f);
        Box(Root, new Vector3(2.7f, 0.16f, 2.7f), new Vector3(0, 0.08f, 0), concrete);
        Box(Root, new Vector3(0.9f, 0.1f, 0.9f), new Vector3(0, 0.2f, 0), OrbitModels.Dark);
        Box(Root, new Vector3(0.22f, 2.4f, 0.22f), new Vector3(-0.85f, 1.36f, -0.85f), OrbitModels.Dark);
        Box(Root, new Vector3(0.6f, 0.08f, 0.08f), new Vector3(-0.55f, 1.9f, -0.85f), OrbitModels.Dark);
        Cyl(Root, 0.2f, 0.24f, 1.7f, new Vector3(0, 1.1f, 0), OrbitModels.Hull, 12);
        Cyl(Root, 0.0f, 0.2f, 0.45f, new Vector3(0, 2.17f, 0), Team(owner), 12);
        Box(Root, new Vector3(0.62f, 0.3f, 0.06f), new Vector3(0, 0.42f, 0), Team(owner));
        Box(Root, new Vector3(0.06f, 0.3f, 0.62f), new Vector3(0, 0.42f, 0), Team(owner));
    }

    public override void Animate(in ModelState s) => Grow(Root, s);
}

/// <summary>A satellite: a body in the owner's colour between two solar wings; the station module adds a docking ring.</summary>
public sealed class SatelliteModel : Model
{
    private readonly Node3D _body;

    public SatelliteModel(string key, int owner, int seed, bool module) : base(key, owner, seed)
    {
        _body = Pivot(Root, "Body", new Vector3(0, OrbitModels.Hover + 0.2f, 0));
        var panel = Palette.Mat(new Color(0.16f, 0.24f, 0.45f), 0.3f, 0.6f);
        if (module)
        {
            Cyl(_body, 0.22f, 0.22f, 0.7f, Vector3.Zero, OrbitModels.Hull, 12).RotationDegrees = new Vector3(0, 0, 90);
            Cyl(_body, 0.25f, 0.25f, 0.12f, new Vector3(0.38f, 0, 0), Team(owner), 12).RotationDegrees = new Vector3(0, 0, 90);
        }
        else Box(_body, new Vector3(0.26f, 0.26f, 0.26f), Vector3.Zero, Team(owner));
        Box(_body, new Vector3(0.18f, 0.02f, 0.5f), new Vector3(0, 0, 0.42f), panel);
        Box(_body, new Vector3(0.18f, 0.02f, 0.5f), new Vector3(0, 0, -0.42f), panel);
        Sphere(_body, 0.05f, new Vector3(0, 0.17f, 0), TeamGlow(owner), 6, 3);
    }

    public override void Animate(in ModelState s) => _body.Rotation = new Vector3(0, s.Time * 0.3f + Seed, 0);
}

/// <summary>A blunt return capsule, heat shield down, in the owner's colour.</summary>
public sealed class CapsuleModel : Model
{
    public CapsuleModel(int owner, int seed) : base("return_capsule", owner, seed)
    {
        Cyl(Root, 0.14f, 0.34f, 0.42f, new Vector3(0, 0.33f, 0), OrbitModels.Hull, 14);
        Cyl(Root, 0.34f, 0.36f, 0.08f, new Vector3(0, 0.08f, 0), Palette.Mat(new Color(0.3f, 0.2f, 0.15f), 0.8f, 0f), 14);
        Box(Root, new Vector3(0.5f, 0.06f, 0.06f), new Vector3(0, 0.32f, 0.23f), Team(owner));
        Sphere(Root, 0.06f, new Vector3(0, 0.6f, 0), TeamGlow(owner), 6, 3);
    }

    public override void Animate(in ModelState s) { }
}
