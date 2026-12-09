using System.Collections.Generic;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// The Earth orbit's content (age 2): ships and stations drawn in Blender (art/models/&lt;key&gt;.py, lot C of Hugo's
/// feedback), and the two resource rocks, still primitives. The gallery shows these models over space, as in a match.
/// </summary>
public static class OrbitModels
{
    public static readonly ModelSpec Regolith = new("regolith", ModelKind.Node, 0.6f, 1, (o, s) => new RockModel("regolith", s, new Godot.Color(0.62f, 0.60f, 0.56f), Palette.Ore));
    public static readonly ModelSpec Asteroid = new("asteroid", ModelKind.Node, 0.8f, 1, (o, s) => new RockModel("asteroid", s, new Godot.Color(0.38f, 0.35f, 0.33f), Palette.Ore));
    /// <summary>The deposits of Advanced materials of lot E2: dark metal with steel-blue crystals, apart from the orange of Orbital mass.</summary>
    public static readonly ModelSpec MetalAsteroid = new("metal_asteroid", ModelKind.Node, 0.8f, 1, (o, s) => new RockModel("metal_asteroid", s, MetalRock, MetalOre));
    public static readonly ModelSpec MetalCore = new("metal_core", ModelKind.Node, 0.9f, 1, (o, s) => new RockModel("metal_core", s, MetalRock, MetalOre));
    private static readonly Godot.Color MetalRock = new(0.30f, 0.31f, 0.34f), MetalOre = new(0.45f, 0.72f, 0.95f);

    private static readonly HashSet<string> Keys =
    [
        GameContent.OrbitalDockKey, GameContent.DefensePlatformKey, GameContent.PetalKey,
        GameContent.CargoKey, GameContent.FighterKey, GameContent.FrigateKey, GameContent.TorpedoKey,
        GameContent.ConstellationKey, GameContent.StationModuleKey, GameContent.ReturnCapsuleKey, GameContent.SwarmSeedKey, "regolith", "asteroid",
        GameContent.OrbitalHabitatKey, "metal_asteroid",
    ];

    /// <summary>True for a model of the orbit board.</summary>
    public static bool Contains(string key) => Keys.Contains(key);
}
