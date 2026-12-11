using Kardashev.Sim.World;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Which model draws a forest or a metal deposit in each climate of the Earth (docs/design/rapport-biomes.md): palms in the desert,
/// snowy conifers in the tundra and the mountains, sandstone or snowy granite around the metal. The simulation key stays
/// "forest" or "ore": only the drawing changes.
/// </summary>
public static class BiomeModels
{
    public static string For(string modelKey, Biome biome) => (modelKey, biome) switch
    {
        ("forest", Biome.Desert or Biome.Oasis or Biome.Beach) => ForestModel.Desert.Key,
        ("forest", Biome.Tundra or Biome.Alpine) => ForestModel.Tundra.Key,
        ("forest", Biome.Jungle) => ForestModel.Jungle.Key,
        ("forest", Biome.Savanna) => ForestModel.Savanna.Key,
        ("ore", Biome.Desert or Biome.Oasis or Biome.Savanna) => OreModel.Desert.Key,
        ("ore", Biome.Tundra or Biome.Alpine) => OreModel.Snow.Key,
        ("ore", Biome.Jungle) => OreModel.Jungle.Key,
        _ => modelKey,
    };
}
