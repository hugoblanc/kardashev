using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Sim;

/// <summary>
/// Maps beyond the Earth (plan-technique-age2.md, sections 3.1 and 3.8): creating the orbit, placing a
/// player's anchor in its start zone, and the building rules that depend on the map.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>
    /// Index of the theatre with this content key in the match, -1 when the match does not have it. It may differ
    /// from <see cref="TheatreDef.Index"/> (the content order) when the sandbox adds test theatres, which play by
    /// the Earth's rules and share its key: this finds the Earth first.
    /// </summary>
    public int TheatreIndex(string key)
    {
        foreach (var t in _theatres)
            if (t.Def.Key == key) return t.Index;
        return -1;
    }

    /// <summary>
    /// Adds the orbit map with its resources. Setup only, like every theatre: nothing in it draws from the
    /// match's random generator. Opening it to a player (its Dock, lot 4) is <see cref="SpawnStartAnchor"/>.
    /// </summary>
    internal Theatre AddOrbitTheatre()
    {
        if (TheatreIndex(GameContent.OrbitTheatre) >= 0) throw new System.InvalidOperationException("The match already has its orbit.");
        var layout = OrbitMapGenerator.Generate();
        var theatre = AddTheatre(Content.Theatres[GameContent.OrbitTheatre], layout.Map, layout);
        foreach (var node in layout.Nodes)
            SpawnNode(Content.Nodes.IndexOf(node.NodeKey), node.X, node.Y, theatre.Index);
        return theatre;
    }

    /// <summary>The theatre's anchor building, complete, on the anchor tile of the player's start zone.</summary>
    internal Entity SpawnStartAnchor(int player, Theatre theatre)
    {
        if (theatre.AnchorDef < 0 || player >= theatre.StartZones.Count)
            throw new System.InvalidOperationException($"Theatre {theatre.Def.Key} has no start for player {player}.");
        var zone = theatre.StartZones[player];
        return SpawnBuilding(theatre.AnchorDef, player, zone.AnchorX, zone.AnchorY, complete: true, theatre.Index);
    }

    /// <summary>
    /// Whether <paramref name="player"/> may raise this building at (tileX, tileY) on this map: a building of the
    /// map (no Dock on the Earth, no Centre de gouvernement in orbit), free tiles, and outside another player's
    /// start zone. A Build command that fails it is ignored, before anything is paid.
    /// </summary>
    public bool CanBuildAt(int player, int theatre, int buildingDef, int tileX, int tileY)
    {
        var t = _theatres[theatre];
        var def = Content.Buildings[buildingDef];
        return def.Theatre == t.Def.Key
            && t.Map.CanPlace(tileX, tileY, def.Size)
            && !t.InOtherStartZone(player, tileX, tileY, def.Size);
    }
}
