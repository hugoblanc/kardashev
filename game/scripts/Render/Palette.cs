using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Render;

/// <summary>Shared colours and materials. Materials are cached: hundreds of entities share a handful of them.</summary>
public static class Palette
{
    public static readonly Color[] Team =
    {
        new(0.16f, 0.52f, 1.00f),
        new(0.95f, 0.22f, 0.18f),
        new(0.20f, 0.80f, 0.35f),
        new(0.95f, 0.75f, 0.15f),
        new(0.62f, 0.36f, 0.95f),
        new(0.10f, 0.82f, 0.82f),
        new(0.98f, 0.50f, 0.10f),
        new(0.95f, 0.40f, 0.70f),
    };

    public static readonly Color Concrete = new(0.80f, 0.80f, 0.78f);
    public static readonly Color ConcreteDark = new(0.58f, 0.59f, 0.60f);
    public static readonly Color Metal = new(0.26f, 0.29f, 0.33f);
    public static readonly Color MetalLight = new(0.55f, 0.58f, 0.62f);
    public static readonly Color Glass = new(0.18f, 0.32f, 0.42f);
    public static readonly Color Solar = new(0.10f, 0.16f, 0.36f);
    public static readonly Color Asphalt = new(0.20f, 0.21f, 0.22f);
    public static readonly Color Wood = new(0.42f, 0.28f, 0.17f);
    public static readonly Color Leaves = new(0.20f, 0.42f, 0.20f);
    public static readonly Color LeavesDark = new(0.13f, 0.33f, 0.18f);
    public static readonly Color Crop = new(0.78f, 0.70f, 0.30f);
    public static readonly Color CropGreen = new(0.40f, 0.62f, 0.22f);
    public static readonly Color Soil = new(0.43f, 0.32f, 0.22f);
    public static readonly Color Rock = new(0.47f, 0.45f, 0.43f);
    public static readonly Color Ore = new(0.85f, 0.55f, 0.20f);
    public static readonly Color Skin = new(0.86f, 0.68f, 0.52f);
    public static readonly Color HardHat = new(0.98f, 0.78f, 0.12f);
    public static readonly Color Olive = new(0.30f, 0.33f, 0.24f);

    private static readonly Dictionary<(Color, float, float, float), StandardMaterial3D> Cache = new();

    public static StandardMaterial3D Mat(Color c, float roughness = 0.8f, float metallic = 0f, float emission = 0f)
    {
        var key = (c, roughness, metallic, emission);
        if (Cache.TryGetValue(key, out var m)) return m;
        m = new StandardMaterial3D { AlbedoColor = c, Roughness = roughness, Metallic = metallic };
        if (emission > 0)
        {
            m.EmissionEnabled = true;
            m.Emission = c;
            m.EmissionEnergyMultiplier = emission;
        }
        Cache[key] = m;
        return m;
    }

    public static StandardMaterial3D TeamMat(int player) => Mat(TeamColor(player), 0.55f, 0.1f);
    public static StandardMaterial3D TeamGlow(int player) => Mat(TeamColor(player).Lightened(0.15f), 0.4f, 0f, 1.3f);
    public static Color TeamColor(int player) => player >= 0 ? Team[player % Team.Length] : new Color(0.8f, 0.8f, 0.8f);

    public static StandardMaterial3D Unshaded(Color c, bool transparent = true, bool noDepth = false)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = c,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = transparent ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            NoDepthTest = noDepth,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        return m;
    }

    public static StandardMaterial3D Glow(Color c, float energy)
    {
        var m = Unshaded(c);
        m.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        m.AlbedoColor = c * energy;
        return m;
    }
}
