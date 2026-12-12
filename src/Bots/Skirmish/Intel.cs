using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>An enemy building as the bot last saw it: a building does not move, so its place stays true until seen gone.</summary>
internal sealed class KnownBuilding
{
    public int Id, Owner, DefIndex;
    public FixVec2 Position;
    public bool Complete, IsHeadquarters;
    public int SeenTick;
}

/// <summary>An enemy unit as the bot last saw it: where, what and how hurt, at <see cref="SeenTick"/>.</summary>
internal sealed class KnownUnit
{
    public int Id, Owner, DefIndex;
    public FixVec2 Position;
    public double HpShare;
    public bool Gatherer;
    public int SeenTick;
}

/// <summary>
/// What a human in the bot's seat would know about the Earth (Hugo's 2026-12-11 match: the bots read the whole simulation
/// through the fog). The bot sees what its units, its buildings, its allies' and the Constellations' sectors see, with the
/// rules of the client's fog (game/scripts/Render/FogOfWar.cs): sight of each entity, ridges and storms. It remembers the
/// enemy buildings it saw until it sees their spot empty, and the enemy units it saw for <see cref="UnitMemorySeconds"/>,
/// or until one vanishes from well inside its sight (it died there). Nothing else of the enemy is ever read: every
/// enemy entity of the Earth is looked at only to test whether its tile is in sight.
/// Runs on the seat's machine only (bots may use doubles); its lists follow the entity order, so a headless match replays.
/// </summary>
internal sealed class Intel
{
    /// <summary>An enemy unit out of sight is forgotten after this long: a human's picture of an army ages too.</summary>
    public const int UnitMemorySeconds = 240;
    /// <summary>A unit last seen this far inside the sight that is no longer there did not walk out between two looks: it died.</summary>
    private const int VanishTiles = 3;

    private bool[] _visible = [];
    private int _width, _height;
    private int _lastTick = -1;
    private readonly List<KnownBuilding> _buildings = new();
    private readonly List<KnownUnit> _units = new();
    /// <summary>Lookups by id only, never iterated.</summary>
    private readonly Dictionary<int, KnownBuilding> _buildingById = new();
    private readonly Dictionary<int, KnownUnit> _unitById = new();
    private readonly List<Entity> _visibleEnemies = new();
    private readonly HashSet<int> _seenNow = new();

    /// <summary>Enemy buildings known (seen once, not seen gone since), by ascending id.</summary>
    public IReadOnlyList<KnownBuilding> Buildings => _buildings;
    /// <summary>Enemy units seen within <see cref="UnitMemorySeconds"/>, by ascending id, those in sight now included.</summary>
    public IReadOnlyList<KnownUnit> Units => _units;
    /// <summary>Enemy units and buildings of the Earth in sight now, in entity order: the only live enemy entities the bot reads.</summary>
    public IReadOnlyList<Entity> VisibleEnemies => _visibleEnemies;

    public bool Visible(int x, int y) => x >= 0 && y >= 0 && x < _width && y < _height && _visible[y * _width + x];
    public bool Visible(FixVec2 p) => Visible(p.TileX, p.TileY);

    /// <summary>Whether this enemy building has been seen and not seen gone since.</summary>
    public bool Knows(int buildingId) => _buildingById.ContainsKey(buildingId);

    /// <summary>Last tick the bot saw a building of <paramref name="owner"/> (-1 = never): how fresh its picture of that base is.</summary>
    public int LastSawBase(int owner)
    {
        int last = -1;
        foreach (var b in _buildings) if (b.Owner == owner && b.SeenTick > last) last = b.SeenTick;
        return last;
    }

    public void Update(Simulation sim, int player)
    {
        if (sim.Tick == _lastTick) return;
        int previous = _lastTick;
        _lastTick = sim.Tick;
        var map = sim.Theatres[Simulation.Ground].Map;
        if (_visible.Length != map.Width * map.Height) { _width = map.Width; _height = map.Height; _visible = new bool[_width * _height]; }
        System.Array.Clear(_visible);
        See(sim, player);
        Observe(sim, player, previous);
    }

    /// <summary>Stamps the sight of every entity of the player and its allies, and the Constellations' sectors.</summary>
    private void See(Simulation sim, int player)
    {
        bool blockable = sim.SightIsBlocked(Simulation.Ground);
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Theatre != Simulation.Ground || e.Owner < 0 || e.Kind == EntityKind.ResourceNode) continue;
            if (e.Owner != player && sim.AreEnemies(player, e.Owner)) continue;
            int sight = sim.SightTilesOf(e);
            int cx = e.Position.TileX, cy = e.Position.TileY, r2 = sight * sight + sight;
            for (int dy = -sight; dy <= sight; dy++)
                for (int dx = -sight; dx <= sight; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= _width || y >= _height || _visible[y * _width + x]) continue;
                    if (blockable && !sim.SeesTile(e, x, y)) continue;
                    _visible[y * _width + x] = true;
                }
        }
        foreach (var p in sim.Players)
        {
            if (sim.AreEnemies(player, p.Index)) continue;
            foreach (var s in sim.ConstellationSectors(p.Index))
                for (int y = s.Y; y < s.Y + s.Height; y++)
                    for (int x = s.X; x < s.X + s.Width; x++)
                        if (x < _width && y < _height) _visible[y * _width + x] = true;
        }
        // The objectives its team holds (an Antenne relais shows far), as the client's fog shows them.
        foreach (var (centre, sight) in sim.ObjectiveSight(player))
        {
            int cx = centre.TileX, cy = centre.TileY, r2 = sight * sight + sight;
            for (int dy = -sight; dy <= sight; dy++)
                for (int dx = -sight; dx <= sight; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (dx * dx + dy * dy <= r2 && x >= 0 && y >= 0 && x < _width && y < _height) _visible[y * _width + x] = true;
                }
        }
    }

    private void Observe(Simulation sim, int player, int previous)
    {
        _visibleEnemies.Clear();
        _seenNow.Clear();
        foreach (var e in sim.Entities)
        {
            // A rogue AI's units (Simulation.AiDrift.cs) are enemies like any other; the nature is not.
            if (!e.Alive || e.Theatre != Simulation.Ground || e.Owner == Simulation.NatureOwner || e.Kind == EntityKind.ResourceNode) continue;
            // A camouflaged unit stays out of sight like it does for a human (Simulation.Camouflage.cs).
            if (!sim.AreEnemies(player, e.Owner) || !Visible(e.Position) || sim.HiddenFrom(player, e)) continue;
            _visibleEnemies.Add(e);
            _seenNow.Add(e.Id);
            if (e.Kind == EntityKind.Building) Remember(sim, e);
            else Remember(sim, e, sim.UnitDef(e).CanGather);
        }
        // A building whose spot is in sight and that is not seen there is gone.
        _buildings.RemoveAll(b =>
        {
            bool gone = !_seenNow.Contains(b.Id) && Visible(b.Position);
            if (gone) _buildingById.Remove(b.Id);
            return gone;
        });
        int expiry = _lastTick - UnitMemorySeconds * Simulation.TicksPerSecond;
        _units.RemoveAll(u =>
        {
            bool forget = !_seenNow.Contains(u.Id) && (u.SeenTick < expiry || u.SeenTick == previous && WellInSight(u.Position));
            if (forget) _unitById.Remove(u.Id);
            return forget;
        });
    }

    private bool WellInSight(FixVec2 p)
    {
        int x = p.TileX, y = p.TileY;
        return Visible(x, y) && Visible(x - VanishTiles, y) && Visible(x + VanishTiles, y) && Visible(x, y - VanishTiles) && Visible(x, y + VanishTiles);
    }

    private void Remember(Simulation sim, Entity e)
    {
        if (!_buildingById.TryGetValue(e.Id, out var b))
        {
            b = new KnownBuilding { Id = e.Id, Owner = e.Owner, DefIndex = e.DefIndex, IsHeadquarters = sim.BuildingDef(e).IsHeadquarters };
            _buildingById[e.Id] = b;
            Insert(_buildings, b, x => x.Id);
        }
        b.Position = e.Position;
        b.Complete = e.IsComplete;
        b.SeenTick = _lastTick;
    }

    private void Remember(Simulation sim, Entity e, bool gatherer)
    {
        if (!_unitById.TryGetValue(e.Id, out var u))
        {
            u = new KnownUnit { Id = e.Id, Owner = e.Owner, DefIndex = e.DefIndex, Gatherer = gatherer };
            _unitById[e.Id] = u;
            Insert(_units, u, x => x.Id);
        }
        u.Owner = e.Owner; // a unit can turn rogue (Simulation.AiDrift.cs)
        u.Position = e.Position;
        u.HpShare = (double)e.Hp / sim.MaxHp(e);
        u.SeenTick = _lastTick;
    }

    /// <summary>Keeps a list in ascending id order: new entities have the highest ids, so this is nearly always an append.</summary>
    private static void Insert<T>(List<T> list, T item, System.Func<T, int> id)
    {
        int i = list.Count;
        while (i > 0 && id(list[i - 1]) > id(item)) i--;
        list.Insert(i, item);
    }
}
