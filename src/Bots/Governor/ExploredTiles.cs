using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Governor;

/// <summary>
/// The tiles of one map a player has explored, from the sight of its and its allies' units and buildings: the client's
/// fog of war (game/scripts/Render/FogOfWar.cs) without the rendering, for the headless runs and the tests of the governor.
/// </summary>
public sealed class ExploredTiles
{
    private readonly int _player;
    private readonly int _theatre;
    private bool[] _seen = [];
    private int _width;

    public ExploredTiles(int player, int theatre)
    {
        _player = player;
        _theatre = theatre;
    }

    public bool IsExplored(int x, int y) => x >= 0 && y >= 0 && x < _width && y * _width + x < _seen.Length && _seen[y * _width + x];

    public void Update(Simulation sim)
    {
        var map = sim.Theatres[_theatre].Map;
        if (_seen.Length != map.Width * map.Height) { _seen = new bool[map.Width * map.Height]; _width = map.Width; }
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Theatre != _theatre || e.Owner < 0 || sim.AreEnemies(_player, e.Owner)) continue;
            int sight = e.Kind == EntityKind.Unit ? sim.UnitDef(e).SightTiles : sim.BuildingDef(e).SightTiles + sim.BuildingDef(e).Size / 2;
            int cx = e.Position.TileX, cy = e.Position.TileY, r2 = sight * sight + sight;
            for (int dy = -sight; dy <= sight; dy++)
                for (int dx = -sight; dx <= sight; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (dx * dx + dy * dy <= r2 && map.InBounds(x, y)) _seen[y * _width + x] = true;
                }
        }
    }
}
