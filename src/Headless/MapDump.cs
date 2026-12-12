using System.IO.Compression;
using Kardashev.Sim;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Content;
using Kardashev.Sim.World;

namespace Kardashev.Headless;

/// <summary>
/// --mapdump FILE.png [--map TYPE] [--players N] [--size S] [--seed N]: the Earth of a match drawn one pixel per tile
/// (four with --scale 4), without Godot: climates, elevation as shading, water, fords, cliffs, resources and starts. The quick
/// look at a map generator.
/// </summary>
internal static class MapDump
{
    public static bool Handles(Dictionary<string, string> opts) => opts.ContainsKey("mapdump");

    public static int Run(Dictionary<string, string> opts)
    {
        int players = int.Parse(opts.GetValueOrDefault("players", "2"));
        var type = Enum.Parse<MapType>(opts.GetValueOrDefault("map", "continent"), ignoreCase: true);
        int size = opts.TryGetValue("size", out var s) ? int.Parse(s) : MapSizes.MinFor(players);
        int scale = int.Parse(opts.GetValueOrDefault("scale", "4"));
        var sim = Simulation.Create(new MatchSetup
        {
            Seed = ulong.Parse(opts.GetValueOrDefault("seed", "1")), MapSize = size, MapType = type,
            Players = Enumerable.Range(0, players).Select(p => new PlayerSetup(p % 2 == 0 ? "usa" : "china", p)).ToList(),
        });
        var map = sim.Theatres[Simulation.Ground].Map;
        var rgb = new byte[size * scale * size * scale * 3];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var (r, g, b) = Colour(map, x, y);
                Fill(rgb, size * scale, x * scale, y * scale, scale, r, g, b);
            }
        foreach (var e in sim.Entities)
        {
            if (e.Kind == EntityKind.ResourceNode)
            {
                bool ore = sim.NodeDef(e).Key == "ore";
                Fill(rgb, size * scale, e.TileX * scale + 1, e.TileY * scale + 1, scale - 2, ore ? (byte)230 : (byte)20, ore ? (byte)120 : (byte)70, ore ? (byte)20 : (byte)25);
            }
            else if (e.Kind == EntityKind.Building)
                Fill(rgb, size * scale, e.TileX * scale, e.TileY * scale, sim.BuildingDef(e).Size * scale, 200, 30, 200);
        }
        // Neutral objectives (M18): a ring around each zone, yellow Gisement, cyan Antenne relais, white Dépôt abandonné.
        int zone = sim.Content.ObjectiveZoneTiles;
        foreach (var o in sim.Objectives)
        {
            var (r, g, b) = o.Kind switch { ObjectiveKind.Deposit => ((byte)250, (byte)210, (byte)40), ObjectiveKind.Relay => ((byte)60, (byte)230, (byte)250), _ => ((byte)250, (byte)250, (byte)250) };
            for (int y = o.TileY - zone; y <= o.TileY + zone; y++)
                for (int x = o.TileX - zone; x <= o.TileX + zone; x++)
                {
                    int d2 = (x - o.TileX) * (x - o.TileX) + (y - o.TileY) * (y - o.TileY);
                    if (d2 <= zone * zone + zone && d2 >= (zone - 1) * (zone - 1)) Fill(rgb, size * scale, x * scale, y * scale, scale, r, g, b);
                }
            Fill(rgb, size * scale, o.TileX * scale, o.TileY * scale, scale, r, g, b);
        }
        var path = opts["mapdump"];
        File.WriteAllBytes(path, Png(size * scale, size * scale, rgb));
        string kinds = string.Join(" ", sim.Objectives.GroupBy(o => o.Kind).Select(k => $"{k.Key}={k.Count()}"));
        Console.WriteLine($"{path} : {type} {size}x{size}, {players} joueurs, relief {(map.HasRelief ? "oui" : "non")}, objectifs {kinds}");
        return 0;
    }

    private static (byte, byte, byte) Colour(Map map, int x, int y)
    {
        int h = map.Elevation(x, y);
        if (map.Has(x, y, TileFeature.Ford)) return (120, 200, 230);
        if (map.GetTerrain(x, y) == Terrain.Water) return map.Has(x, y, TileFeature.Freezes) ? ((byte)150, (byte)190, (byte)230) : ((byte)30, (byte)80, (byte)150);
        if (map.GetTerrain(x, y) == Terrain.Rock) return Shade((90, 80, 75), h);
        var c = map.BiomeAt(x, y) switch
        {
            Biome.Desert => (210, 180, 120),
            Biome.Tundra => (220, 225, 230),
            Biome.Jungle => (40, 110, 40),
            Biome.Savanna => (180, 170, 80),
            Biome.Alpine => (110, 150, 90),
            Biome.Beach => (230, 215, 160),
            Biome.Oasis => (90, 170, 70),
            _ => (90, 140, 60),
        };
        return Shade(c, h);
    }

    private static (byte, byte, byte) Shade((int R, int G, int B) c, int h)
    {
        int k = 70 + System.Math.Min(h, 100) * 6 / 10;
        return ((byte)System.Math.Min(255, c.R * k / 100), (byte)System.Math.Min(255, c.G * k / 100), (byte)System.Math.Min(255, c.B * k / 100));
    }

    private static void Fill(byte[] rgb, int width, int x0, int y0, int side, byte r, byte g, byte b)
    {
        for (int y = y0; y < y0 + side; y++)
            for (int x = x0; x < x0 + side; x++)
            {
                if (x < 0 || y < 0 || x >= width || y >= width) continue;
                int i = (y * width + x) * 3;
                rgb[i] = r; rgb[i + 1] = g; rgb[i + 2] = b;
            }
    }

    private static byte[] Png(int w, int h, byte[] rgb)
    {
        var raw = new MemoryStream();
        for (int y = 0; y < h; y++)
        {
            raw.WriteByte(0);
            raw.Write(rgb, y * w * 3, w * 3);
        }
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, true)) raw.WriteTo(zs);
        var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var header = new byte[13];
        BigEndian(header, 0, w); BigEndian(header, 4, h);
        header[8] = 8; header[9] = 2;
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", z.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        BigEndian(len, 0, data.Length);
        s.Write(len);
        var body = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type).CopyTo(body, 0);
        data.CopyTo(body, 4);
        s.Write(body);
        var crc = new byte[4];
        BigEndian(crc, 0, (int)Crc(body));
        s.Write(crc);
    }

    private static void BigEndian(byte[] b, int at, int v)
    {
        b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
    }

    private static uint Crc(byte[] data)
    {
        uint c = 0xffffffff;
        foreach (byte b in data)
        {
            c ^= b;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
        }
        return c ^ 0xffffffff;
    }
}
