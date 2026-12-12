using System.Collections.Generic;

namespace Kardashev.Sim.World;

/// <summary>
/// Deterministic 8-directional A* on the tile grid. Integer costs (10 straight, 14 diagonal),
/// ties broken by insertion order, so every machine computes the same path.
/// </summary>
public sealed class Pathfinder
{
    private const int StraightCost = 10;
    private const int DiagonalCost = 14;
    private static readonly int[] Dx = [1, -1, 0, 0, 1, 1, -1, -1];
    private static readonly int[] Dy = [0, 0, 1, -1, 1, -1, 1, -1];

    private readonly Map _map;
    private readonly int[] _gScore;
    private readonly int[] _cameFrom;
    private readonly int[] _visitStamp;
    private readonly bool[] _closed;
    private int _stamp;
    private readonly PriorityQueue<int, long> _open = new();

    /// <summary>Nodes one search may expand before it settles for the closest tile found (budget of the theatre).</summary>
    public int MaxExpandedNodes { get; }
    /// <summary>How far, in rings of tiles, a blocked goal looks for a free tile to aim at instead.</summary>
    public int BlockedGoalRings { get; }
    /// <summary>Diagnostics only (performance tools): searches run and nodes expanded since the start. Not part of the state.</summary>
    public long Searches { get; private set; }
    public long Expanded { get; private set; }

    /// <summary>
    /// Nodes a search may expand when its goal lies in another region than its start (walled in by buildings, rock or
    /// water): it can only end on the closest tile found, so it no longer floods the whole budget to learn that. The
    /// workers of four players sent to one walled-in deposit cost two full searches each: 136 searches, 1 million nodes
    /// and 90 ms in one tick of an 8-player match (lot 10). The regions are only looked at once a search reaches this
    /// many nodes, so that the short searches never pay for rebuilding them after a building rose or fell.
    /// </summary>
    public const int UnreachableBudget = 1000;

    /// <summary>Region of each tile free of any occupant (0 = blocked), by the moves of the search; rebuilt when the map changes.</summary>
    private readonly int[] _region;
    private int _regionVersion = -1;
    private readonly Queue<int> _flood = new();

    /// <summary>Slopes and fords of the Earth; null elsewhere, where every step costs its length.</summary>
    private readonly TerrainCosts? _costs;

    // Walls and gates (Simulation.Fortifications.cs) -------------------------------------------------------------------
    // The regions above treat every gate as blocked. Who may cross which gate is a small graph on top of them, one per
    // player (and one for nobody, the open gates only): each gate tile is a node joined to the regions and gates it touches.
    // A gate opening or closing only rebuilds that graph, never the flood of the whole map.

    /// <summary>Extra cost of stepping onto an enemy wall or gate in a breach search: worth a detour of this many tiles.</summary>
    public const int BreachStepCost = 30 * StraightCost;
    /// <summary>Node of each gate tile in the graph above (0 = no gate), from the last flood; null on a map without any.</summary>
    private int[]? _gateNode;
    private readonly List<int> _gateTiles = new();
    private int _labels;
    private readonly int[]?[] _parent = new int[]?[MatchSetup.MaxPlayers + 1];
    private readonly int[] _parentVersion = new int[MatchSetup.MaxPlayers + 1];
    private readonly int[] _parentGateVersion = new int[MatchSetup.MaxPlayers + 1];
    private int _passer = -1;
    private bool _breach;

    /// <summary>The last <see cref="FindPath"/> ended on its goal (or the free tile it aimed at instead of a blocked one).</summary>
    public bool LastReached { get; private set; }

    public Pathfinder(Map map, int maxExpandedNodes = 8000, int blockedGoalRings = 8, TerrainCosts? costs = null)
    {
        _map = map;
        _costs = costs;
        MaxExpandedNodes = maxExpandedNodes;
        BlockedGoalRings = blockedGoalRings;
        int n = map.Width * map.Height;
        _gScore = new int[n];
        _cameFrom = new int[n];
        _visitStamp = new int[n];
        _closed = new bool[n];
        _region = new int[n];
        System.Array.Fill(_parentVersion, -1);
    }

    private static int Heuristic(int x, int y, int gx, int gy)
    {
        int dx = x > gx ? x - gx : gx - x;
        int dy = y > gy ? y - gy : gy - y;
        int min = dx < dy ? dx : dy;
        int max = dx < dy ? dy : dx;
        return DiagonalCost * min + StraightCost * (max - min);
    }

    /// <summary>
    /// Path from start to goal, excluding the start tile. When the goal is unreachable or blocked
    /// (for example a building), returns the path to the explored tile closest to it.
    /// <paramref name="ignoreOccupant"/> lets a unit path into the tiles of its own target. <paramref name="passer"/> is the
    /// player whose unit walks: it crosses the gates of its side, closed or open, and anyone's open gate; -1 crosses only
    /// open gates. With <paramref name="breach"/>, the walls and gates closed to it can be crossed too, each step on one
    /// costing <see cref="BreachStepCost"/>: the path shows which of them to break.
    /// </summary>
    public List<(int X, int Y)> FindPath(int sx, int sy, int gx, int gy, int ignoreOccupant = 0, int passer = -1, bool breach = false)
    {
        _passer = passer;
        _breach = breach;
        LastReached = false;
        var result = new List<(int, int)>();
        if (!_map.InBounds(sx, sy) || !_map.InBounds(gx, gy)) return result;
        if (sx == gx && sy == gy) { LastReached = true; return result; }
        // A blocked goal (a building, rock) cannot be reached: aim at the nearest free tile around it.
        // Searching toward the blocked tile itself explored the whole map budget before giving up.
        if (!Passable(gx, gy, ignoreOccupant) && NearestPassable(gx, gy, ignoreOccupant) is var (fx, fy))
        {
            (gx, gy) = (fx, fy);
            if (sx == gx && sy == gy) { LastReached = true; return result; }
        }

        _stamp++;
        _open.Clear();
        int w = _map.Width;
        int start = sy * w + sx;
        int goal = gy * w + gx;
        long seq = 0;

        Touch(start);
        _gScore[start] = 0;
        _cameFrom[start] = -1;
        _open.Enqueue(start, Priority(Heuristic(sx, sy, gx, gy), seq++));

        int best = start;
        int bestH = Heuristic(sx, sy, gx, gy);
        int expanded = 0;
        bool regionsChecked = false;
        Searches++;

        while (_open.Count > 0 && expanded < MaxExpandedNodes)
        {
            if (expanded == UnreachableBudget && !regionsChecked && !breach)
            {
                regionsChecked = true;
                if (Unreachable(sx, sy, gx, gy, ignoreOccupant)) break;
            }
            int current = _open.Dequeue();
            if (_closed[current]) continue;
            _closed[current] = true;
            expanded++;
            if (current == goal) { best = goal; break; }

            int cx = current % w, cy = current / w;
            int h = Heuristic(cx, cy, gx, gy);
            if (h < bestH) { bestH = h; best = current; }

            for (int dir = 0; dir < 8; dir++)
            {
                int nx = cx + Dx[dir], ny = cy + Dy[dir];
                if (!_map.InBounds(nx, ny)) continue;
                int ni = ny * w + nx;
                if (!Passable(nx, ny, ignoreOccupant)) continue;
                // No corner cutting through blocked tiles.
                if (dir >= 4 && (!Passable(cx + Dx[dir], cy, ignoreOccupant) || !Passable(cx, cy + Dy[dir], ignoreOccupant)))
                    continue;

                Touch(ni);
                if (_closed[ni]) continue;
                int g = _gScore[current] + StepCost(cx, cy, nx, ny, dir >= 4 ? DiagonalCost : StraightCost);
                if (breach && _map.IsHostileFortification(nx, ny, passer) && _map.GetOccupant(nx, ny) != ignoreOccupant) g += BreachStepCost;
                if (g < _gScore[ni])
                {
                    _gScore[ni] = g;
                    _cameFrom[ni] = current;
                    _open.Enqueue(ni, Priority(g + Heuristic(nx, ny, gx, gy), seq++));
                }
            }
        }

        Expanded += expanded;
        LastReached = best == goal;
        for (int node = best; node != start && node >= 0; node = _cameFrom[node])
            result.Add((node % w, node / w));
        result.Reverse();
        return result;
    }

    /// <summary>Closest passable tile within <see cref="BlockedGoalRings"/> rings of (x, y), first in scan order on ties; null when none.</summary>
    private (int X, int Y)? NearestPassable(int x, int y, int ignoreOccupant)
    {
        for (int r = 1; r <= BlockedGoalRings; r++)
        {
            (int X, int Y)? best = null;
            int bestD = int.MaxValue;
            for (int ty = y - r; ty <= y + r; ty++)
                for (int tx = x - r; tx <= x + r; tx++)
                {
                    if (System.Math.Max(System.Math.Abs(tx - x), System.Math.Abs(ty - y)) != r || !Passable(tx, ty, ignoreOccupant)) continue;
                    int d = (tx - x) * (tx - x) + (ty - y) * (ty - y);
                    if (d < bestD) { bestD = d; best = (tx, ty); }
                }
            if (best != null) return best;
        }
        return null;
    }

    /// <summary>
    /// True only when the goal surely cannot be reached by <paramref name="passer"/>'s units: its tile is blocked for them,
    /// or it lies in another region than the start once the gates they cross are counted. With
    /// <paramref name="ignoreOccupant"/>, the goal inside that footprint is reachable when any tile around the footprint is
    /// in the start's region; any other case with an ignored occupant, or a start on a blocked tile, is left to the full
    /// search (false), since the footprint may join two regions.
    /// </summary>
    public bool SurelyUnreachable(int sx, int sy, int gx, int gy, int ignoreOccupant, int passer)
    {
        if (!_map.InBounds(sx, sy) || !_map.InBounds(gx, gy)) return true;
        _passer = passer;
        _breach = false;
        return Unreachable(sx, sy, gx, gy, ignoreOccupant);
    }

    /// <summary>Region of a tile for <paramref name="passer"/>'s units, gates crossed; 0 on a tile they cannot stand on. Equal ids, same region.</summary>
    public int RegionOf(int x, int y, int passer)
    {
        if (!_map.InBounds(x, y)) return 0;
        _passer = passer;
        _breach = false;
        return RegionRoot(Links(passer), x, y);
    }

    private bool Unreachable(int sx, int sy, int gx, int gy, int ignoreOccupant)
    {
        if (!Passable(gx, gy, ignoreOccupant)) return true;
        var parent = Links(_passer);
        int from = RegionRoot(parent, sx, sy);
        if (from == 0) return false;
        if (ignoreOccupant == 0) return RegionRoot(parent, gx, gy) != from;
        if (_map.GetOccupant(gx, gy) != ignoreOccupant) return false;
        // The footprint of the ignored occupant around the goal: buildings and nodes are squares of at most a few tiles.
        for (int y = gy - MaxFootprint; y <= gy + MaxFootprint; y++)
            for (int x = gx - MaxFootprint; x <= gx + MaxFootprint; x++)
            {
                if (!_map.InBounds(x, y) || _map.GetOccupant(x, y) != ignoreOccupant) continue;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (_map.InBounds(x + dx, y + dy) && RegionRoot(parent, x + dx, y + dy) == from) return false;
            }
        return true;
    }

    /// <summary>Root of a tile's region in the passer's graph: its flooded region, or its gate's node if the passer crosses it; 0 when blocked.</summary>
    private int RegionRoot(int[] parent, int x, int y)
    {
        int i = y * _map.Width + x;
        int node = _region[i];
        if (node == 0 && _gateNode != null && _gateNode[i] != 0 && _map.GatePasses(x, y, _passer)) node = _gateNode[i];
        return node == 0 ? 0 : Root(parent, node);
    }

    private static int Root(int[] parent, int a)
    {
        while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; }
        return a;
    }

    /// <summary>
    /// The regions joined by the gates <paramref name="passer"/> crosses (its side's, and any open one), rebuilt when the
    /// map or a gate changed. Path halving changes the shape of the trees, never which roots are equal.
    /// </summary>
    private int[] Links(int passer)
    {
        _passer = passer;  // Passable and GatePasses below read it
        EnsureRegions();
        int key = passer < 0 || passer >= MatchSetup.MaxPlayers ? MatchSetup.MaxPlayers : passer;
        int nodes = _labels + 1 + _gateTiles.Count;
        var parent = _parent[key];
        if (parent != null && parent.Length >= nodes && _parentVersion[key] == _regionVersion && _parentGateVersion[key] == _map.GateVersion) return parent;
        if (parent == null || parent.Length < nodes) _parent[key] = parent = new int[nodes];
        _parentVersion[key] = _regionVersion;
        _parentGateVersion[key] = _map.GateVersion;
        for (int i = 0; i < nodes; i++) parent[i] = i;
        int w = _map.Width;
        foreach (int g in _gateTiles)
        {
            int gx = g % w, gy = g / w;
            if (!_map.GatePasses(gx, gy, _passer)) continue;
            for (int dir = 0; dir < 8; dir++)
            {
                int nx = gx + Dx[dir], ny = gy + Dy[dir];
                if (!Passable(nx, ny, 0)) continue;
                if (dir >= 4 && (!Passable(gx + Dx[dir], gy, 0) || !Passable(gx, gy + Dy[dir], 0))) continue;
                int n = RegionNode(nx, ny);
                if (n == 0) continue;
                int a = Root(parent, _gateNode![g]), b = Root(parent, n);
                if (a != b) parent[a < b ? b : a] = a < b ? a : b;
            }
        }
        return parent;
    }

    /// <summary>A tile's node in the gates' graph: its region, or its gate's node.</summary>
    private int RegionNode(int x, int y)
    {
        int i = y * _map.Width + x;
        return _region[i] != 0 ? _region[i] : _gateNode != null ? _gateNode[i] : 0;
    }

    /// <summary>Largest side of a footprint, minus one: the search for the ignored occupant's tiles around the goal.</summary>
    public const int MaxFootprint = 6;

    /// <summary>
    /// Labels the regions of free tiles with the moves of the search (8 directions, no corner cutting), when the map changed.
    /// Every gate counts as blocked here; each gate tile gets its node of the gates' graph (<see cref="Links"/>).
    /// </summary>
    private void EnsureRegions()
    {
        if (_regionVersion == _map.Version) return;
        _regionVersion = _map.Version;
        System.Array.Clear(_region);
        _gateTiles.Clear();
        int w = _map.Width, h = _map.Height, label = 0;
        for (int i = 0; i < _region.Length; i++)
        {
            if (_region[i] != 0 || !Open(i % w, i / w)) continue;
            _region[i] = ++label;
            _flood.Enqueue(i);
            while (_flood.TryDequeue(out int c))
            {
                int cx = c % w, cy = c / w;
                for (int dir = 0; dir < 8; dir++)
                {
                    int nx = cx + Dx[dir], ny = cy + Dy[dir];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h || _region[ny * w + nx] != 0 || !Open(nx, ny)) continue;
                    if (dir >= 4 && (!Open(cx + Dx[dir], cy) || !Open(cx, cy + Dy[dir]))) continue;
                    _region[ny * w + nx] = label;
                    _flood.Enqueue(ny * w + nx);
                }
            }
        }
        _labels = label;
        if (!_map.HasFortifications) { _gateNode = null; return; }
        if (_gateNode == null) _gateNode = new int[_region.Length]; else System.Array.Clear(_gateNode);
        for (int i = 0; i < _region.Length; i++)
            if (_map.IsGate(i % w, i / w))
            {
                _gateTiles.Add(i);
                _gateNode[i] = label + _gateTiles.Count;
            }
    }

    /// <summary>A tile free for everyone, every gate closed: the ground of the regions.</summary>
    private bool Open(int x, int y) => _map.InBounds(x, y) && _map.GetTerrain(x, y) == Terrain.Grass && _map.GetOccupant(x, y) == 0;

    /// <summary>The step's length divided by the speed kept on it: a climb or a ford costs time, so the search weighs it.</summary>
    private int StepCost(int ax, int ay, int bx, int by, int length)
    {
        if (_costs == null || !_map.HasRelief && !_map.HasFeatures) return length;
        return length * 100 / _costs.StepPercent(_map, ax, ay, bx, by);
    }

    private bool Passable(int x, int y, int ignoreOccupant)
    {
        if (!_map.InBounds(x, y)) return false;
        if (_map.GetTerrain(x, y) != Terrain.Grass) return false;
        int occ = _map.GetOccupant(x, y);
        if (occ == 0 || (ignoreOccupant != 0 && occ == ignoreOccupant)) return true;
        if (!_map.HasFortifications) return false;
        return _map.GatePasses(x, y, _passer) || _breach && _map.IsHostileFortification(x, y, _passer);
    }

    private void Touch(int i)
    {
        if (_visitStamp[i] == _stamp) return;
        _visitStamp[i] = _stamp;
        _gScore[i] = int.MaxValue;
        _closed[i] = false;
        _cameFrom[i] = -1;
    }

    private static long Priority(int f, long seq) => ((long)f << 32) | seq;
}
