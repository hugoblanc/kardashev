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
    public static Color TeamColor(int player) =>
        player >= 0 ? _seatColors[player % _seatColors.Length] : Kardashev.Sim.Simulation.IsRogue(player) ? Rogue : new Color(0.8f, 0.8f, 0.8f);

    /// <summary>A rogue AI's units (Simulation.AiDrift.cs): an acid green that no seat wears, whoever watches.</summary>
    public static readonly Color Rogue = new(0.72f, 1.00f, 0.05f);

    private static Color[] _seatColors = Team;
    // Indexes into Team. Red means "enemy" everywhere else (rings, health bars, alerts), so allies take the cold colours first.
    private static readonly int[] AllyOrder = { 5, 2, 4, 3, 7, 6, 1 };
    private static readonly int[] EnemyOrder = { 1, 6, 3, 7, 4, 2, 5 };
    /// <summary>Red: the colour of the first enemy, never given to an ally.</summary>
    public static Color FirstEnemyColor => Team[EnemyOrder[0]];

    /// <summary>
    /// Colours every seat from the viewer's side, for the whole match (models, minimap, lists, end screen):
    /// the viewer blue, allies cyan, green, purple, enemies red, orange, yellow, pink. Colours by seat made
    /// the ally of a 2 against 2 red.
    /// </summary>
    public static void AssignSeatColors(IReadOnlyList<int> teams, int viewer) => _seatColors = SeatColors(teams, viewer);

    public static Color[] SeatColors(IReadOnlyList<int> teams, int viewer)
    {
        var colors = new Color[teams.Count];
        var used = new bool[Team.Length];
        colors[viewer] = Team[0];
        used[0] = true;
        // Enemies first, so a lone enemy facing seven allies still gets red.
        foreach (bool enemies in new[] { true, false })
            for (int p = 0; p < teams.Count; p++)
            {
                if (p == viewer || (teams[p] != teams[viewer]) != enemies) continue;
                int pick = System.Array.Find(enemies ? EnemyOrder : AllyOrder, i => !used[i]);
                if (used[pick]) throw new System.ArgumentException($"{teams.Count} seats, only {Team.Length} colours.");
                used[pick] = true;
                colors[p] = Team[pick];
            }
        return colors;
    }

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
