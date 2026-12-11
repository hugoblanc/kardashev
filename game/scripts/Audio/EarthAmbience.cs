using System;
using System.Collections.Generic;

namespace Kardashev.Client.Audio;

/// <summary>
/// Which ambience plays on the Earth: the biome covering most of the ground around the point the camera looks at
/// (ambience/amb_&lt;biome&gt;_N.ogg), held for <see cref="HoldSeconds"/> before it takes over so a pan along a border never
/// flickers between two; on temperate ground of a continent, lakes or highlands map, that map type's own ambience.
/// </summary>
public sealed class EarthAmbience
{
    /// <summary>The biomes that have their own ambience, as named by the simulation (Kardashev.Sim.World.Biome), lowercase.</summary>
    public static readonly string[] Biomes = ["temperate", "desert", "oasis", "tundra", "jungle", "savanna", "alpine", "beach"];
    /// <summary>Half the side of the sampled square (tiles), the spacing of its samples, and how long a new biome must lead.</summary>
    public const int Radius = 12, Step = 3;
    public const float HoldSeconds = 2f;

    private string? _shown, _leader;
    private float _held;

    /// <summary>
    /// The ambience of a map type: the biome that rules it, or the map type itself for the first three (their ambiences
    /// predate the biomes). By name, so map types added with the biomes need nothing here.
    /// </summary>
    public static string ForMapType(string mapType) => mapType.ToLowerInvariant() switch
    {
        "lakes" => "lakes",
        "highlands" => "highlands",
        "desert" => "desert",
        "tundra" => "tundra",
        "jungle" => "jungle",
        "savanna" => "savanna",
        "archipelago" => "beach",
        _ => "continent",
    };

    /// <summary>The biome under most samples of the square around (x, y); null if no sample has a biome with an ambience.</summary>
    public static string? Dominant(Func<int, int, string?> biomeAt, int x, int y)
    {
        var counts = new Dictionary<string, int>();
        string? best = null;
        for (int dy = -Radius; dy <= Radius; dy += Step)
        for (int dx = -Radius; dx <= Radius; dx += Step)
        {
            if (biomeAt(x + dx, y + dy)?.ToLowerInvariant() is not { } b || Array.IndexOf(Biomes, b) < 0) continue;
            int n = counts[b] = counts.GetValueOrDefault(b) + 1;
            if (best == null || n > counts[best]) best = b;
        }
        return best;
    }

    /// <summary>
    /// The ambience to play now. <paramref name="biomeAt"/> null (a map without biomes): the map type's.
    /// Otherwise the dominant biome, once it has led for <see cref="HoldSeconds"/>; the first one plays at once.
    /// </summary>
    public string Update(Func<int, int, string?>? biomeAt, int x, int y, string mapType, float delta)
    {
        string? now = biomeAt == null ? null : Dominant(biomeAt, x, y);
        if (now == null) return _shown ?? ForMapType(mapType);
        // The temperate ground of the first three map types keeps their own ambience (a map without biomes is all temperate).
        if (now == "temperate" && ForMapType(mapType) is "continent" or "lakes" or "highlands" && mapType.ToLowerInvariant() != "pangaea")
            now = ForMapType(mapType);
        if (_shown == null || now == _shown)
        {
            _shown = now;
            _leader = null;
            return now;
        }
        _held = now == _leader ? _held + delta : 0;
        _leader = now;
        if (_held >= HoldSeconds) _shown = now;
        return _shown;
    }
}
