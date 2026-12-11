using System.Collections.Generic;
using Kardashev.Sim.Core;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.World;

/// <summary>
/// The map types with relief and climates (docs/design/rapport-biomes.md). Every feature that changes the game (a mesa,
/// a lake, a river and its fords, a sandbar) is laid once per seat, at the same turn around the centre, and the hills come
/// from noise averaged over those turns: each seat gets the same land, as it gets the same start kit.
/// </summary>
internal static partial class MapGenerator
{
    /// <summary>How the contested fields of step 3 are drawn: one field per <see cref="Divisor"/> tiles of map side.</summary>
    internal sealed record FieldStyle(int Divisor, int ForestPercent, int ForestMin, int ForestMax, int Spread)
    {
        public static readonly FieldStyle Default = new(12, 60, 10, 22, 3);
    }

    /// <summary>Elevation of every start zone: high enough that the land around can sink toward water.</summary>
    internal const int StartElevation = 12;
    /// <summary>Tiles beyond the start zone over which its flat ground eases into the land around.</summary>
    private const int StartBlend = 10;

    /// <param name="starts">The ring's slots, in ring order (not player order): features are drawn per pair of neighbouring slots.</param>
    private static FieldStyle PaintBiomeMap(MapType type, Map map, DetRandom rng, List<(int X, int Y)> starts, long firstAngle, bool[] taken, List<NodePlacement> nodes)
    {
        var s = new Shaper(map, rng, starts, firstAngle, taken);
        FieldStyle style;
        switch (type)
        {
            case MapType.Highlands: style = s.Highlands(); break;
            case MapType.Desert: style = s.Desert(); break;
            case MapType.Tundra: style = s.Tundra(); break;
            case MapType.Jungle: style = s.Jungle(); break;
            case MapType.Savanna: style = s.Savanna(); break;
            case MapType.Archipelago: style = s.Archipelago(); break;
            default: style = s.Pangaea(); break;
        }
        s.Settle();
        // A feature's resources stay out of every start kit's reach, like the contested fields.
        foreach (var (key, x, y) in s.Placements)
            if (!NearAnyStart(starts, x, y, ClearRadius + 3)) TryPlace(map, nodes, taken, key, x, y);
        return style;
    }

    /// <summary>One map being shaped: heights, tiles kept free of cliffs, climates, and the resources a feature brings.</summary>
    private sealed class Shaper
    {
        private readonly Map _map;
        private readonly DetRandom _rng;
        private readonly List<(int X, int Y)> _starts;
        private readonly bool[] _taken;
        private readonly int _size, _n;
        private readonly Fix _centre, _ring;
        private readonly long[] _slots, _mids;
        private int[] _h = [];
        /// <summary>Tiles that never become a cliff: passes, ramps, fords.</summary>
        private readonly bool[] _keep;
        public readonly List<(string Key, int X, int Y)> Placements = new();

        public Shaper(Map map, DetRandom rng, List<(int X, int Y)> starts, long firstAngle, bool[] taken)
        {
            _map = map;
            _rng = rng;
            _starts = starts;
            _taken = taken;
            _size = map.Width;
            _n = starts.Count;
            _centre = Fix.Ratio(_size - 1, 2);
            var dx = Fix.FromInt(starts[0].X) - _centre;
            var dy = Fix.FromInt(starts[0].Y) - _centre;
            _ring = Fix.Sqrt(dx * dx + dy * dy);
            _slots = SlotAngles(_n, firstAngle);
            _mids = new long[_n];
            for (int k = 0; k < _n; k++)
            {
                long next = k + 1 < _n ? _slots[k + 1] : _slots[0] + FullTurn;
                _mids[k] = (_slots[k] + next) / 2;
            }
            _keep = new bool[_size * _size];
        }

        private void Hills(int cell, int amplitude) => _h = Relief.Noise(_rng, _size, cell, amplitude, _n);

        private void AddHills(int cell, int amplitude)
        {
            var more = Relief.Noise(_rng, _size, cell, amplitude, _n);
            for (int i = 0; i < _h.Length; i++) _h[i] += more[i];
        }

        private void Climate(Biome b)
        {
            for (int y = 0; y < _size; y++)
                for (int x = 0; x < _size; x++) _map.SetBiome(x, y, b);
        }

        /// <summary>
        /// The point at this turn (thousandths of a degree) and this distance from the map centre, unrounded: a feature drawn
        /// around it is the same, turned, around every seat. The map centre itself is a tile corner, (size - 1) / 2.
        /// </summary>
        private (Fix X, Fix Y) At(long angle, Fix radius) => (_centre + radius * FixTrig.Cos(angle), _centre + radius * FixTrig.Sin(angle));

        private (Fix X, Fix Y) Centre => (_centre, _centre);

        private static (int X, int Y) Tile((Fix X, Fix Y) p) => (p.X.ToIntRound(), p.Y.ToIntRound());

        private Fix Ring(int percent) => _ring * percent / 100;

        /// <summary>Calls <paramref name="paint"/> for each tile of the disk, with its squared distance to the centre (rounded down).</summary>
        private void Disk((Fix X, Fix Y) c, int radius, System.Action<int, int, int> paint)
        {
            int x0 = c.X.ToIntFloor() - radius - 1, y0 = c.Y.ToIntFloor() - radius - 1;
            for (int y = y0; y <= y0 + 2 * radius + 3; y++)
                for (int x = x0; x <= x0 + 2 * radius + 3; x++)
                {
                    var dx = Fix.FromInt(x) - c.X;
                    var dy = Fix.FromInt(y) - c.Y;
                    int d2 = (dx * dx + dy * dy).ToIntFloor();
                    if (d2 <= radius * radius + radius && x > 0 && y > 0 && x < _size - 1 && y < _size - 1) paint(x, y, d2);
                }
        }

        private bool InStartZone(int x, int y) => NearAnyStart(_starts, x, y, ClearRadius);

        private void Water(int x, int y, TileFeature feature = TileFeature.None)
        {
            if (InStartZone(x, y)) return;
            _map.SetTerrain(x, y, Terrain.Water);
            if (feature != TileFeature.None) _map.SetFeature(x, y, feature);
        }

        /// <summary>A shallow crossing: walkable at a wade, kept clear of trees and cliffs.</summary>
        private void Ford(int x, int y)
        {
            if (InStartZone(x, y)) return;
            _map.SetTerrain(x, y, Terrain.Grass);
            _map.SetFeature(x, y, TileFeature.Ford);
            _keep[y * _size + x] = true;
            _taken[y * _size + x] = true;
        }

        private int[]? _shore;

        /// <summary>A lake whose shore wanders up to two tiles in and out, the same way around every seat.</summary>
        private void Lake((Fix X, Fix Y) c, int radius, TileFeature feature = TileFeature.None)
        {
            _shore ??= Relief.Noise(_rng, _size, 5, 4, _n);
            Disk(c, radius + 2, (x, y, d2) =>
            {
                int r = radius - 2 + _shore[y * _size + x];
                if (d2 <= r * r + r) Water(x, y, feature);
            });
        }

        /// <summary>A flat top at <paramref name="top"/>, its rim left to the cliffs of <see cref="Settle"/>.</summary>
        private void Plateau((Fix X, Fix Y) c, int radius, int top) => Disk(c, radius, (x, y, _) => _h[y * _size + x] = top);

        /// <summary>
        /// A ramp from (x0, y0), on a plateau of height <paramref name="top"/>, down to the ground at (x1, y1): heights eased
        /// along the way and kept free of cliffs, <paramref name="halfWidth"/> tiles on each side of the line.
        /// </summary>
        private void Ramp(int x0, int y0, int x1, int y1, int top, int halfWidth)
        {
            int bottom = _h[y1 * _size + x1];
            Band(x0, y0, x1, y1, halfWidth, (x, y, t) =>
            {
                int i = y * _size + x;
                _h[i] = top + (int)((bottom - top) * t.Raw / Fix.One.Raw);
                _keep[i] = true;
            });
        }

        /// <summary>Calls <paramref name="paint"/> for each tile within <paramref name="halfWidth"/> of the segment, with its place along it (0 to 1).</summary>
        private void Band(int x0, int y0, int x1, int y1, int halfWidth, System.Action<int, int, Fix> paint)
        {
            int minX = System.Math.Min(x0, x1) - halfWidth - 1, maxX = System.Math.Max(x0, x1) + halfWidth + 1;
            int minY = System.Math.Min(y0, y1) - halfWidth - 1, maxY = System.Math.Max(y0, y1) + halfWidth + 1;
            var ux = Fix.FromInt(x1 - x0);
            var uy = Fix.FromInt(y1 - y0);
            var len2 = ux * ux + uy * uy;
            if (len2 == Fix.Zero) return;
            var reach2 = Fix.FromInt(halfWidth) + Fix.Half;
            reach2 *= reach2;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    if (x < 1 || y < 1 || x >= _size - 1 || y >= _size - 1) continue;
                    var vx = Fix.FromInt(x - x0);
                    var vy = Fix.FromInt(y - y0);
                    var t = Fix.Clamp((vx * ux + vy * uy) / len2, Fix.Zero, Fix.One);
                    var px = vx - ux * t;
                    var py = vy - uy * t;
                    if (px * px + py * py <= reach2) paint(x, y, t);
                }
        }

        // Map types ------------------------------------------------------------------------------------------

        /// <summary>Half width of a ridge's rock crest, in tiles.</summary>
        private static readonly Fix Crest = Fix.Ratio(5, 2);

        /// <summary>
        /// Alpine: a ridge between each pair of neighbouring bases, from near the centre to the map's edge, rising in cliffs
        /// on both sides and crossed by one pass, a saddle at the same distance on every ridge; a high massif in the middle.
        /// Fights happen at the passes, and a ridge hides what lies behind it.
        /// </summary>
        public FieldStyle Highlands()
        {
            Hills(24, 22);
            Climate(Biome.Alpine);
            int inner = _size / 7, passAt = _size * 2 / 7;
            const int passHalf = 3;
            var add = new int[_h.Length];
            for (int k = 0; k < _n; k++)
            {
                var cos = FixTrig.Cos(_mids[k]);
                var sin = FixTrig.Sin(_mids[k]);
                for (int y = 0; y < _size; y++)
                    for (int x = 0; x < _size; x++)
                    {
                        var vx = Fix.FromInt(x) - _centre;
                        var vy = Fix.FromInt(y) - _centre;
                        // Unrounded distances: a rounded one jumps by a whole tile, and the slope with it.
                        var along = vx * cos + vy * sin;
                        if (along < Fix.FromInt(inner - 6)) continue;
                        var d = Fix.Abs(vx * sin - vy * cos) + Fix.Max(Fix.Zero, Fix.FromInt(inner) - along);
                        var fromPass = Fix.Max(Fix.Zero, Fix.Abs(along - Fix.FromInt(passAt)) - Fix.FromInt(passHalf));
                        bool crest = d <= Crest, pass = fromPass == Fix.Zero;
                        // A rock crest five tiles wide, then foothills that can be climbed; the pass is a low saddle,
                        // and the foothills ease down to it over ten tiles on each side.
                        var ridge = crest ? Fix.FromInt(84) - d * 4 : Fix.Max(Fix.Zero, Fix.FromInt(56) - d * 4);
                        var saddle = Fix.Max(Fix.Zero, Fix.FromInt(26) - d * 4);
                        var h = pass ? saddle : crest ? ridge : saddle + (ridge - saddle) * Fix.Min(fromPass, Fix.FromInt(10)) / 10;
                        int i = y * _size + x;
                        if (h.ToIntRound() > add[i]) add[i] = h.ToIntRound();
                        if (pass && d <= Crest + Fix.One) { _keep[i] = true; _taken[i] = true; }
                        else if (crest && along >= Fix.FromInt(inner) && !InStartZone(x, y)) _map.SetTerrain(x, y, Terrain.Rock);
                    }
            }
            var massif = Fix.FromInt(_size / 14 + 1);
            for (int y = 0; y < _size; y++)
                for (int x = 0; x < _size; x++)
                {
                    int i = y * _size + x;
                    var dx = Fix.FromInt(x) - _centre;
                    var dy = Fix.FromInt(y) - _centre;
                    var dc = Fix.Sqrt(dx * dx + dy * dy);
                    var h = dc <= massif ? Fix.FromInt(96) - dc * 3 : Fix.FromInt(46) - (dc - massif) * 4;
                    add[i] = System.Math.Max(add[i], h.ToIntRound());
                    if (dc <= massif) _map.SetTerrain(x, y, Terrain.Rock);
                    _h[i] += add[i];
                }
            return FieldStyle.Default;
        }

        /// <summary>
        /// Dunes, a mesa between each pair of neighbours with one ramp toward the centre and metal on its top, an oasis of
        /// palms between each pair further out, a larger one in the middle. Sandstorms cross the middle (Simulation.Terrain.cs).
        /// </summary>
        public FieldStyle Desert()
        {
            Hills(9, 12);
            AddHills(26, 16);
            Climate(Biome.Desert);
            int mesa = System.Math.Max(5, _size / 18);
            const int top = 44;
            for (int k = 0; k < _n; k++)
            {
                var m = At(_mids[k], Ring(55));
                Plateau(m, mesa, top);
                var (ex, ey) = Tile(At(_mids[k], Ring(55) - Fix.FromInt(mesa - 1)));
                var (rx, ry) = Tile(At(_mids[k], Ring(55) - Fix.FromInt(mesa + 9)));
                Ramp(ex, ey, rx, ry, top, 1);
                var (mx, my) = Tile(m);
                for (int i = 0; i < 5; i++) Placements.Add(("ore", mx - 1 + i % 3, my - 1 + i / 3 * 2));
                Oasis(At(_mids[k], Ring(95)), 2, 10);
            }
            Oasis(Centre, 3, 16);
            // The middle's metal faces each seat alike, outside the ring of palms.
            for (int k = 0; k < _n; k++)
                for (int j = -1; j <= 1; j++)
                    if (_n <= 4 || j != 0) Placements.Add(("ore", Tile(At(_slots[k] + j * 14_000, Fix.FromInt(8))).X, Tile(At(_slots[k] + j * 14_000, Fix.FromInt(8))).Y));
            return new FieldStyle(18, 0, 0, 0, 3);
        }

        /// <summary>A pond ringed with palms on green ground.</summary>
        private void Oasis((Fix X, Fix Y) c, int pond, int palms)
        {
            Disk(c, pond + 5, (x, y, _) => { if (!InStartZone(x, y)) _map.SetBiome(x, y, Biome.Oasis); });
            Lake(c, pond);
            for (int i = 0; i < palms; i++)
            {
                long angle = FullTurn * i / palms;
                var r = Fix.FromInt(pond + 2 + i % 2);
                Placements.Add(("forest", (c.X + r * FixTrig.Cos(angle)).ToIntRound(), (c.Y + r * FixTrig.Sin(angle)).ToIntRound()));
            }
        }

        /// <summary>Snowy hills, conifer woods, a lake between each pair of neighbours and one in the middle: they freeze in winter.</summary>
        public FieldStyle Tundra()
        {
            Hills(20, 26);
            Climate(Biome.Tundra);
            int lake = System.Math.Min(6, System.Math.Max(4, _size / 18));
            for (int k = 0; k < _n; k++) Lake(At(_mids[k], Ring(62)), lake, TileFeature.Freezes);
            Lake(Centre, System.Math.Min(7, System.Math.Max(5, _size / 14)), TileFeature.Freezes);
            return new FieldStyle(12, 75, 10, 20, 3);
        }

        /// <summary>Dense forest on hills; a lake in the middle and a river from it to the edge between each pair of neighbours, with two fords.</summary>
        public FieldStyle Jungle()
        {
            Hills(14, 30);
            Climate(Biome.Jungle);
            int lake = System.Math.Max(5, _size / 12);
            Lake(Centre, lake);
            for (int k = 0; k < _n; k++) River(_mids[k], lake - 1, [Ring(50), Ring(105)]);
            return new FieldStyle(6, 85, 14, 28, 4);
        }

        /// <summary>
        /// A meandering river three tiles wide along this turn, from <paramref name="from"/> tiles out to the edge, waded
        /// at each of <paramref name="fords"/> (distances from the centre). The meander is the same on every river.
        /// </summary>
        private void River(long angle, int from, Fix[] fords)
        {
            var cos = FixTrig.Cos(angle);
            var sin = FixTrig.Sin(angle);
            for (int y = 1; y < _size - 1; y++)
                for (int x = 1; x < _size - 1; x++)
                {
                    var vx = Fix.FromInt(x) - _centre;
                    var vy = Fix.FromInt(y) - _centre;
                    var along = vx * cos + vy * sin;
                    if (along < Fix.FromInt(from)) continue;
                    var across = vx * sin - vy * cos;
                    var meander = FixTrig.Sin(along.Raw * 22_000 / Fix.One.Raw) * 2;
                    if (Fix.Abs(across - meander) > Fix.Ratio(3, 2)) continue;
                    bool ford = false;
                    foreach (var f in fords) if (Fix.Abs(along - f) <= Fix.FromInt(2)) ford = true;
                    if (ford) Ford(x, y);
                    else Water(x, y);
                }
        }

        /// <summary>
        /// Open grassland: low hills, a water hole between each pair of neighbours, sparse acacias, and in the middle a
        /// high rocky outcrop with a ramp toward each seat and the richest metal on its top.
        /// </summary>
        public FieldStyle Savanna()
        {
            Hills(26, 22);
            Climate(Biome.Savanna);
            int radius = System.Math.Max(6, _size / 12);
            const int top = 40;
            Plateau(Centre, radius, top);
            for (int k = 0; k < _n; k++)
            {
                var (x0, y0) = Tile(At(_slots[k], Fix.FromInt(radius - 2)));
                var (x1, y1) = Tile(At(_slots[k], Fix.FromInt(radius + 9)));
                Ramp(x0, y0, x1, y1, top, 1);
                Lake(At(_mids[k], Ring(75)), 3);
            }
            // Twelve deposits on the top, a square of four tiles without its corners: the same turned a quarter around.
            int c0 = _size / 2 - 2;
            for (int i = 0; i < 16; i++)
                if (i is not (0 or 3 or 12 or 15)) Placements.Add(("ore", c0 + i % 4, c0 + i / 4));
            return new FieldStyle(12, 70, 5, 11, 4);
        }

        /// <summary>
        /// One island per base, an island between each pair of neighbours and one in the middle, joined by sandbars waded at a
        /// walk: from each base to the middle and to both neighbouring islands, and from each of those to the middle.
        /// </summary>
        public FieldStyle Archipelago()
        {
            Hills(18, 20);
            var coast = Relief.Noise(_rng, _size, 8, 6, _n);
            Climate(Biome.Jungle);
            _beaches = true;
            var land = new bool[_h.Length];
            void Island((Fix X, Fix Y) c, int radius) =>
                Disk(c, radius + 3, (x, y, d2) => { if (d2 <= (radius + coast[y * _size + x] - 3) * (radius + coast[y * _size + x] - 3)) land[y * _size + x] = true; });
            foreach (var (sx, sy) in _starts) Island((Fix.FromInt(sx), Fix.FromInt(sy)), ClearRadius + 6);
            Island(Centre, System.Math.Max(8, _size / 8));
            var mids = new (int X, int Y)[_n];
            for (int k = 0; k < _n; k++)
            {
                var m = At(_mids[k], Ring(85));
                mids[k] = Tile(m);
                Island(m, System.Math.Max(8, _size / 11));
            }
            for (int y = 1; y < _size - 1; y++)
                for (int x = 1; x < _size - 1; x++)
                    if (!land[y * _size + x]) Water(x, y);
            void Bar((int X, int Y) a, (int X, int Y) b) =>
                Band(a.X, a.Y, b.X, b.Y, 1, (x, y, _) => { if (_map.GetTerrain(x, y) == Terrain.Water) Ford(x, y); });
            for (int k = 0; k < _n; k++)
            {
                // Toward the middle island's near shore on each seat's side, so the bars are the same turned around.
                Bar(_starts[k], Tile(At(_slots[k], Fix.FromInt(4))));
                Bar(_starts[k], mids[k]);
                Bar(_starts[(k + 1) % _n], mids[k]);
                Bar(mids[k], Tile(At(_mids[k], Fix.FromInt(4))));
            }
            // Random fields mostly fall in the sea: every island between two bases carries wood and metal, the middle one metal
            // facing each seat, so a long match still has something to fight over once the home islands are bare.
            for (int k = 0; k < _n; k++)
            {
                for (int j = -1; j <= 1; j++)
                    for (int r = 4; r <= 6; r += 2)
                    {
                        var (fx, fy) = Tile(At(_mids[k] + j * 4_000, Ring(85) - Fix.FromInt(r)));
                        Placements.Add(("forest", fx, fy));
                    }
                for (int j = -1; j <= 1; j++)
                {
                    var (ox, oy) = Tile(At(_mids[k] + j * 4_000, Ring(85) - Fix.FromInt(1)));
                    Placements.Add(("ore", ox, oy));
                    var (cx, cy) = Tile(At(_slots[k] + j * 14_000, Fix.FromInt(5)));
                    Placements.Add(("ore", cx, cy));
                }
            }
            return new FieldStyle(12, 60, 8, 16, 3);
        }

        /// <summary>
        /// Every climate on one continent, from two noises of heat and rain turned like the seats: each seat gets the same
        /// climates around it. Rivers with one ford run from the central hills to the edge between neighbours, and before
        /// each base a tundra lake freezes in winter.
        /// </summary>
        public FieldStyle Pangaea()
        {
            Hills(22, 30);
            var heat = Relief.Noise(_rng, _size, 40, 100, _n);
            var rain = Relief.Noise(_rng, _size, 30, 100, _n);
            for (int y = 0; y < _size; y++)
                for (int x = 0; x < _size; x++)
                {
                    int i = y * _size + x, t = heat[i], w = rain[i];
                    var b = t > 68 && w < 45 ? Biome.Desert
                        : t > 62 && w >= 55 ? Biome.Jungle
                        : t > 52 ? Biome.Savanna
                        : t < 28 ? Biome.Tundra
                        : _h[i] > 24 ? Biome.Alpine
                        : Biome.Temperate;
                    _map.SetBiome(x, y, NearAnyStart(_starts, x, y, ClearRadius + 3) ? Biome.Temperate : b);
                }
            for (int k = 0; k < _n; k++)
            {
                River(_mids[k], _size / 5, [Ring(75)]);
                var l = At(_slots[k], Ring(52));
                Disk(l, 8, (x, y, _) => { if (!InStartZone(x, y)) _map.SetBiome(x, y, Biome.Tundra); });
                Lake(l, 4, TileFeature.Freezes);
            }
            return FieldStyle.Default;
        }

        // Settling ---------------------------------------------------------------------------------------------

        /// <summary>
        /// Final heights: land sinks gently toward water, each start zone is flat at <see cref="StartElevation"/> and eases
        /// into the land around, then the higher tile of every step steeper than <see cref="Relief.MaxClimb"/> becomes a cliff
        /// (the lower one when the higher is kept), so that no two walkable neighbours differ by more than that.
        /// </summary>
        public void Settle()
        {
            var toWater = WaterDistance();
            for (int y = 0; y < _size; y++)
                for (int x = 0; x < _size; x++)
                {
                    int i = y * _size + x;
                    int h = _h[i] + StartElevation / 2;
                    if (toWater[i] == 0) h = 0;
                    else h = System.Math.Min(h, 1 + 3 * toWater[i]);
                    if (_beaches && toWater[i] <= 2 && !InStartZone(x, y)) _map.SetBiome(x, y, Biome.Beach);
                    _h[i] = StartBlended(x, y, h);
                    _map.SetElevation(x, y, _h[i]);
                }
            // A step neither tile of which may turn to rock (a pass, a ford, a start zone) is eased instead; easing can steepen
            // the next step, so the sweep repeats until every walkable step is a climb.
            for (int sweep = 0; sweep < 16; sweep++)
            {
                bool eased = false;
                for (int y = 1; y < _size - 1; y++)
                    for (int x = 1; x < _size - 1; x++)
                    {
                        eased |= CliffBetween(x, y, x + 1, y);
                        eased |= CliffBetween(x, y, x, y + 1);
                    }
                if (!eased) break;
            }
        }

        /// <summary>The shores are beaches (the archipelago's): sand, and palms instead of the jungle's trees.</summary>
        private bool _beaches;

        private int StartBlended(int x, int y, int h)
        {
            long best = long.MaxValue;
            foreach (var (sx, sy) in _starts)
            {
                long d2 = (long)(x - sx) * (x - sx) + (long)(y - sy) * (y - sy);
                if (d2 < best) best = d2;
            }
            if (best <= (long)ClearRadius * ClearRadius) return StartElevation;
            int d = Fix.Sqrt(Fix.FromInt((int)System.Math.Min(best, 1_000_000))).ToIntRound();
            if (d >= ClearRadius + StartBlend) return h;
            return StartElevation + (h - StartElevation) * (d - ClearRadius) / StartBlend;
        }

        /// <summary>Turns one tile of a too steep walkable step to rock, or eases the step; true when it eased one.</summary>
        private bool CliffBetween(int ax, int ay, int bx, int by)
        {
            if (!Walkable(ax, ay) || !Walkable(bx, by)) return false;
            int ha = _h[ay * _size + ax], hb = _h[by * _size + bx];
            if (System.Math.Abs(ha - hb) <= Relief.MaxClimb) return false;
            var (hx, hy, lx, ly) = ha > hb ? (ax, ay, bx, by) : (bx, by, ax, ay);
            if (Cliffable(hx, hy)) { _map.SetTerrain(hx, hy, Terrain.Rock); return false; }
            if (Cliffable(lx, ly)) { _map.SetTerrain(lx, ly, Terrain.Rock); return false; }
            int high = _h[hy * _size + hx], low = _h[ly * _size + lx];
            // A start zone stays flat: the other tile moves.
            if (InStartZone(hx, hy)) SetHeight(lx, ly, high - Relief.MaxClimb);
            else SetHeight(hx, hy, low + Relief.MaxClimb);
            return true;
        }

        private void SetHeight(int x, int y, int h)
        {
            _h[y * _size + x] = h;
            _map.SetElevation(x, y, h);
        }

        private bool Walkable(int x, int y) => _map.GetTerrain(x, y) == Terrain.Grass;
        private bool Cliffable(int x, int y) => !_keep[y * _size + x] && !InStartZone(x, y);

        /// <summary>Per tile, in tiles over eight neighbours, the way to the nearest water or ford (0 there), capped at 30.</summary>
        private int[] WaterDistance()
        {
            var d = new int[_size * _size];
            var queue = new Queue<int>();
            for (int i = 0; i < d.Length; i++)
            {
                int x = i % _size, y = i / _size;
                bool wet = _map.GetTerrain(x, y) == Terrain.Water || _map.Has(x, y, TileFeature.Ford);
                bool edge = x == 0 || y == 0 || x == _size - 1 || y == _size - 1;
                d[i] = wet && !edge ? 0 : 30;
                if (d[i] == 0) queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % _size, y = i / _size;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= _size || ny >= _size) continue;
                        int j = ny * _size + nx;
                        if (d[j] <= d[i] + 1) continue;
                        d[j] = d[i] + 1;
                        queue.Enqueue(j);
                    }
            }
            return d;
        }
    }
}
