using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Sim;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Game;

/// <summary>
/// KARDASHEV_BIOMESHOTS=DOSSIER with --autostart --map TYPE --seed S --reveal: the captures of an Earth map for the review
/// of its biomes (docs/design/rapport-biomes.md). The base up close, the whole map from above, then each feature of the map up close
/// (the highest ground, a ford, a sandstorm, a frozen lake in winter, a forest and a deposit of each climate). An
/// environment variable rather than an option, so that Main.cs, shared with other work, stays as it is. Quits once done.
/// </summary>
public sealed partial class BiomeShots : Node
{
    /// <summary>A test tool: armed only for a match started from the command line (--autostart), never from the menu.</summary>
    public static string? Requested =>
        System.Environment.GetEnvironmentVariable("KARDASHEV_BIOMESHOTS") is { Length: > 0 } d && OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).Contains("--autostart") ? d : null;

    private readonly string _dir;
    private MatchScene _match = null!;
    private string _prefix = "";

    public BiomeShots(string dir) => _dir = System.IO.Path.GetFullPath(dir);

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        _ = Guarded();
    }

    private async Task Guarded()
    {
        try { await Run(); }
        catch (System.Exception e)
        {
            GD.PrintErr($"BIOMESHOTS ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(30);
        Node n = GetParent();
        while (n is not MatchScene) n = n.GetParent();
        _match = (MatchScene)n;
        var sim = _match.Sim;
        var map = sim.Theatres[Simulation.Ground].Map;
        var size = DisplayServer.WindowGetSize();
        _prefix = $"{sim.Setup.MapType.ToString().ToLowerInvariant()}-graine{sim.Setup.Seed}-{size.X}x{size.Y}";
        var cam = _match.Camera;
        cam.EdgeScroll = false;

        await Look(SimBridge.ToWorld(sim.Entities.First(e => e.Alive && e.Owner == MatchScene.LocalPlayer && e.Kind == EntityKind.Building).Position), 16f, "1-base");
        cam.MaxDistance = map.Width * 1.05f;
        cam.Camera.Far = Mathf.Max(cam.Camera.Far, map.Width * 3f);
        await Look(new Vector3(map.Width / 2f, 0, map.Height / 2f + map.Height * 0.12f), cam.MaxDistance, "2-dessus");
        await Look(Highest(map), 16f, "3-relief");
        await Look(Highest(map), 34f, "3-relief-jeu");
        if (Find(map, (x, y) => map.Has(x, y, TileFeature.Ford)) is { } ford) await Look(ford, 13f, "4-gue");
        if (sim.StormsOn(Simulation.Ground)) await Look(SimBridge.ToWorld(sim.Storms[0]), 30f, "5-tempete");
        foreach (var biome in System.Enum.GetValues<Biome>())
        {
            var forest = sim.Entities.FirstOrDefault(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == Simulation.Ground
                && sim.NodeDef(e).Kind == Kardashev.Sim.Content.NodeKind.Forest && map.BiomeAt(e.TileX, e.TileY) == biome);
            if (forest != null) await Look(SimBridge.ToWorld(forest.Position), 12f, $"6-foret-{biome.ToString().ToLowerInvariant()}");
            var ore = sim.Entities.FirstOrDefault(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == Simulation.Ground
                && sim.NodeDef(e).Key == "ore" && map.BiomeAt(e.TileX, e.TileY) == biome && !NearStart(sim, e));
            if (ore != null) await Look(SimBridge.ToWorld(ore.Position), 12f, $"7-metal-{biome.ToString().ToLowerInvariant()}");
        }
        if (sim.HasSeasons && Find(map, (x, y) => map.Has(x, y, TileFeature.Freezes)) is { } lake)
        {
            _match.Driver.Speed = 16;
            while (!sim.IsWinter) await Frames(1);
            _match.Driver.Speed = 1;
            await Frames(20);
            await Look(lake, 20f, "8-lac-gele");
        }
        GD.Print("BIOMESHOTS OK");
        GetTree().Quit(0);
    }

    private static bool NearStart(Simulation sim, Entity node) =>
        sim.Entities.Any(b => b.Alive && b.Kind == EntityKind.Building && b.Owner >= 0 && (b.Position - node.Position).LengthSquared() < Kardashev.Sim.Math.Fix.FromInt(400));

    /// <summary>The walkable tile highest up: a mesa, a plateau or the foot of a crest.</summary>
    private static Vector3 Highest(Map map)
    {
        (int X, int Y) best = (map.Width / 2, map.Height / 2);
        int top = int.MinValue;
        for (int y = 2; y < map.Height - 2; y++)
            for (int x = 2; x < map.Width - 2; x++)
                if (map.IsWalkable(x, y) && map.Elevation(x, y) > top) { top = map.Elevation(x, y); best = (x, y); }
        return new Vector3(best.X + 0.5f, 0, best.Y + 0.5f);
    }

    private static Vector3? Find(Map map, System.Func<int, int, bool> what)
    {
        // The middle of the first run found, so the camera frames the feature rather than its edge.
        for (int y = 2; y < map.Height - 2; y++)
            for (int x = 2; x < map.Width - 2; x++)
                if (what(x, y) && what(x + 1, y) && what(x, y + 1)) return new Vector3(x + 1, 0, y + 1);
        return null;
    }

    private async Task Look(Vector3 at, float distance, string name)
    {
        _match.Camera.LookAtPoint(at);
        _match.Camera.SetZoom(distance);
        await Frames(12);
        string path = System.IO.Path.Combine(_dir, $"{_prefix}-{name}.png");
        if (NoWindow.Capture(GetViewport(), path) is not { } img) return;
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path}" : $"échec de la capture {name} : {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
