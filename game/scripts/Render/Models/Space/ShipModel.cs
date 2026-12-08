using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

public enum ShipShape { Cargo, Fighter, Frigate, Torpedo }

/// <summary>A ship: a hull in metal, a stripe in the owner's colour, a glowing engine at the back; it bobs in place.</summary>
public sealed class ShipModel : Model
{
    private readonly Node3D _body;

    public ShipModel(string key, int owner, int seed, ShipShape shape) : base(key, owner, seed)
    {
        _body = Pivot(Root, "Body", new Vector3(0, OrbitModels.Hover, 0));
        var hull = OrbitModels.Hull;
        switch (shape)
        {
            case ShipShape.Cargo:
                Box(_body, new Vector3(0.7f, 0.3f, 0.42f), new Vector3(-0.05f, 0.15f, 0), hull);
                Box(_body, new Vector3(0.42f, 0.26f, 0.46f), new Vector3(-0.1f, 0.42f, 0), Team(owner));
                Box(_body, new Vector3(0.18f, 0.2f, 0.3f), new Vector3(0.36f, 0.2f, 0), OrbitModels.Dark);
                break;
            case ShipShape.Fighter:
                Prism(_body, new Vector3(0.7f, 0.12f, 0.6f), new Vector3(0, 0.1f, 0), Team(owner)).RotationDegrees = new Vector3(0, -90, 0);
                Box(_body, new Vector3(0.6f, 0.16f, 0.16f), new Vector3(0, 0.18f, 0), hull);
                break;
            case ShipShape.Frigate:
                Box(_body, new Vector3(1.1f, 0.26f, 0.34f), new Vector3(0, 0.15f, 0), hull);
                Box(_body, new Vector3(0.5f, 0.14f, 0.38f), new Vector3(-0.1f, 0.34f, 0), Team(owner));
                Cyl(_body, 0.04f, 0.04f, 0.5f, new Vector3(0.6f, 0.2f, 0), OrbitModels.Dark).RotationDegrees = new Vector3(0, 0, 90);
                break;
            case ShipShape.Torpedo:
                // Provisional (lot 9 waits for Hugo): a long hull with a launch tube on each side.
                Box(_body, new Vector3(0.95f, 0.2f, 0.26f), new Vector3(0, 0.14f, 0), hull);
                Box(_body, new Vector3(0.36f, 0.12f, 0.3f), new Vector3(-0.2f, 0.29f, 0), Team(owner));
                Cyl(_body, 0.06f, 0.06f, 0.7f, new Vector3(0.1f, 0.14f, 0.2f), OrbitModels.Dark).RotationDegrees = new Vector3(0, 0, 90);
                Cyl(_body, 0.06f, 0.06f, 0.7f, new Vector3(0.1f, 0.14f, -0.2f), OrbitModels.Dark).RotationDegrees = new Vector3(0, 0, 90);
                break;
        }
        Sphere(_body, shape == ShipShape.Frigate ? 0.13f : 0.09f, new Vector3(shape == ShipShape.Frigate ? -0.57f : -0.38f, 0.17f, 0), TeamGlow(owner), 8, 4);
    }

    public override void Animate(in ModelState s) =>
        _body.Position = new Vector3(0, OrbitModels.Hover + Mathf.Sin(s.Time * 1.8f + Seed) * 0.04f, 0);
}
