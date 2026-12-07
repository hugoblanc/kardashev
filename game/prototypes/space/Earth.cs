using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render;

namespace Kardashev.Client.Prototypes.Space;

/// <summary>
/// The low-poly Earth of the mock-up: faceted continents from <see cref="EarthMap"/>, a sparse cloud shell,
/// an atmosphere rim and the two players' regions. Radius in world units, centred on the node.
/// </summary>
public sealed partial class Earth : Node3D
{
    public float Radius { get; }
    private readonly Node3D _clouds;

    public Earth(float radius, Vector3 sunDirection, bool clouds = true, bool regions = true, int detail = 5, float relief = 1f)
    {
        Radius = radius;
        AddChild(new MeshInstance3D
        {
            Name = "Globe",
            Mesh = SpaceKit.Faceted(detail, radius, d => EarthMap.Height(d, relief), EarthMap.FaceColor),
            MaterialOverride = SpaceKit.VertexColor(0.85f),
        });
        _clouds = new Node3D { Name = "Clouds" };
        AddChild(_clouds);
        if (clouds)
        {
            var noise = new FastNoiseLite { Seed = 3, Frequency = 2.4f, FractalOctaves = 3 };
            // No cloud over the player's region: one descends to the age-1 map there.
            var clear = EarthMap.Direction(EarthMap.PlayerRegion.X, EarthMap.PlayerRegion.Y);
            _clouds.AddChild(new MeshInstance3D
            {
                Mesh = SpaceKit.Faceted(4, radius * 1.035f, _ => 0f, d =>
                {
                    float n = noise.GetNoise3D(d.X, d.Y, d.Z) + (Mathf.Abs(d.Y) > 0.5f ? 0.06f : 0f);
                    if (regions && d.Dot(clear) > 0.96f) return new Color(0, 0, 0, 0);
                    return n > 0.34f ? new Color(1f, 1f, 1f, Mathf.Clamp((n - 0.34f) * 4f, 0.45f, 0.7f)) : new Color(0, 0, 0, 0);
                }),
                MaterialOverride = SpaceKit.VertexColor(1f, transparent: true),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        AddChild(SpaceKit.Atmosphere(radius * 1.07f, new Color(0.45f, 0.70f, 1f), sunDirection));
        if (regions)
        {
            AddChild(Region(EarthMap.PlayerRegion, 0, 9f, 1.03f));
            AddChild(Region(EarthMap.FoeRegion, 1, 9f, 1.03f));
        }
    }

    /// <summary>A team-coloured cap over a country: translucent inside, bright rim.</summary>
    private MeshInstance3D Region(Vector2 latLon, int owner, float angleDeg, float shell)
    {
        var centre = EarthMap.Direction(latLon.X, latLon.Y);
        float cosIn = Mathf.Cos(Mathf.DegToRad(angleDeg - 1.4f)), cosOut = Mathf.Cos(Mathf.DegToRad(angleDeg));
        var team = Palette.TeamColor(owner);
        return new MeshInstance3D
        {
            Name = owner == 0 ? "PlayerRegion" : "FoeRegion",
            Mesh = SpaceKit.Faceted(6, Radius * shell, _ => 0f, d =>
            {
                float c = d.Dot(centre);
                if (c < cosOut) return new Color(0, 0, 0, 0);
                return c < cosIn ? new Color(team, 0.95f) : new Color(team, 0.14f);
            }),
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public void Spin(float delta) => _clouds.RotateY(delta * 0.012f);
}
