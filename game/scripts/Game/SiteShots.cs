using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// KARDASHEV_SITESHOTS=DOSSIER with KARDASHEV_SITESHOTS_PLAN: the pictures of the website (site/tools/captures.sh).
/// They are not taken from the window: a second viewport looks at the same world through its own camera, so a picture
/// has no HUD, any size and any angle, and the match on screen is left as it is. An environment variable rather than
/// an option, so that Main.cs, shared with other work, stays as it is. Quits once done.
///
/// The plan is a list of shots separated by "|", each a list of "key=value" separated by spaces:
/// name (file name), map (ground, orbit, solar, galaxy), at (base, foe, center, hub, fight, army, high, ford, ice, X,Y, rel:FX,FY
/// or the key of a building or unit; fight plays on until one breaks out, at most "patience" seconds of game), dist, pitch, yaw, fov, dx, dz (offset of the point looked at), up (height of the point looked at),
/// hshift, vshift (the camera slid sideways or up, in tiles),
/// wait (seconds of game played before the shot), speed (of that wait), winter (1: plays on until winter), reveal (1: no fog of war), labels (0: no name
/// on the board), size (WxH), frames, sweep and motion (a sequence of pictures while the camera turns by that many degrees, the game at that speed),
/// fleet and gap (sandbox: two fleets raised around the point and sent at each other).
/// </summary>
public sealed partial class SiteShots : Node
{
    /// <summary>A capture tool: armed only for a match started from the command line, never from the menu.</summary>
    public static string? Requested
    {
        get
        {
            if (System.Environment.GetEnvironmentVariable("KARDASHEV_SITESHOTS") is not { Length: > 0 } dir) return null;
            var args = OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToList();
            return args.Contains("--autostart") || args.Contains("--theatre") ? dir : null;
        }
    }

    private readonly string _dir;
    private MatchScene _match = null!;
    private SubViewport _viewport = null!;
    private Camera3D _camera = null!;

    public SiteShots(string dir) => _dir = System.IO.Path.GetFullPath(dir);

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
            GD.PrintErr($"SITESHOTS ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(30);
        Node n = GetParent();
        while (n is not MatchScene) n = n.GetParent();
        _match = (MatchScene)n;
        _match.StopDirector();
        _match.Camera.EdgeScroll = false;
        _viewport = new SubViewport
        {
            Size = new Vector2I(2560, 1440),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Msaa3D = Viewport.Msaa.Msaa4X,
            ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa,
            PositionalShadowAtlasSize = 4096,
        };
        AddChild(_viewport);
        _camera = new Camera3D { Near = 0.5f, Far = 4000f };
        _viewport.AddChild(_camera);
        _camera.Current = true;

        string plan = System.Environment.GetEnvironmentVariable("KARDASHEV_SITESHOTS_PLAN") ?? "";
        foreach (var shot in plan.Split('|', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries))
            await Take(Parse(shot));
        GD.Print("SITESHOTS OK");
        GetTree().Quit(0);
    }

    private static Dictionary<string, string> Parse(string shot) =>
        shot.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Select(kv => kv.Split('=', 2)).Where(kv => kv.Length == 2).ToDictionary(kv => kv[0], kv => kv[1]);

    private static float Num(Dictionary<string, string> shot, string key, float otherwise) =>
        shot.TryGetValue(key, out var v) ? float.Parse(v, CultureInfo.InvariantCulture) : otherwise;

    private async Task Take(Dictionary<string, string> shot)
    {
        var sim = _match.Sim;
        if (shot.TryGetValue("map", out var map))
        {
            int target = sim.TheatreIndex(map);
            if (target < 0) { GD.PrintErr($"SITESHOTS : carte {map} absente de la partie"); return; }
            if (target != _match.Views.Current)
            {
                if (!_match.SwitchTheatre(target)) { GD.PrintErr($"SITESHOTS : carte {map} fermée au joueur"); return; }
                while (_match.Switching) await Frames(1);
                await Frames(20);
            }
        }
        if (Num(shot, "wait", 0) is > 0 and var wait)
        {
            int end = sim.Tick + (int)(wait * Simulation.TicksPerSecond);
            _match.Driver.Speed = Num(shot, "speed", 12);
            while (sim.Tick < end && !sim.IsOver) await Frames(1);
            _match.Driver.Speed = 1;
            await Frames(30);
        }
        if (Num(shot, "winter", 0) > 0 && sim.HasSeasons)
        {
            _match.Driver.Speed = 16;
            while (!sim.IsWinter && !sim.IsOver) await Frames(1);
            _match.Driver.Speed = 1;
            await Frames(30);
        }
        if (shot.GetValueOrDefault("at") == "fight" && Target("fight") == null)
        {
            int end = sim.Tick + (int)(Num(shot, "patience", 600) * Simulation.TicksPerSecond);
            _match.Driver.Speed = 6;
            while (sim.Tick < end && !sim.IsOver && Target("fight") == null) await Frames(1);
            _match.Driver.Speed = 1;
            await Frames(45);
        }
        if (Num(shot, "reveal", 0) > 0)
        {
            _match.Views.View.Fog.Disabled = true;
            _match.Views.View.Fog.Refresh();
        }
        if (Num(shot, "labels", 1) <= 0)
            foreach (var label in Labels(_match)) label.Text = ""; // WorldView shows them again each frame: emptied instead.
        if (shot.TryGetValue("size", out var size) && size.Split('x') is { Length: 2 } wh)
            _viewport.Size = new Vector2I(int.Parse(wh[0]), int.Parse(wh[1]));

        if (shot.TryGetValue("fleet", out var fleet) && Target(shot.GetValueOrDefault("at", "base")) is { } field)
        {
            Clash(fleet, field, Num(shot, "gap", 14));
            await Frames(10);
        }
        if (Target(shot.GetValueOrDefault("at", "base")) is not { } at) { GD.PrintErr($"SITESHOTS : rien à cadrer pour {shot.GetValueOrDefault("name")}"); return; }
        at += new Vector3(Num(shot, "dx", 0), Num(shot, "up", 0), Num(shot, "dz", 0));
        float dist = Num(shot, "dist", 30), pitch = Num(shot, "pitch", 55), yaw = Num(shot, "yaw", 0);
        _camera.Fov = Num(shot, "fov", 40);
        // The subject off-centre without turning the camera: room for a text beside it.
        _camera.HOffset = Num(shot, "hshift", 0);
        _camera.VOffset = Num(shot, "vshift", 0);
        // The game's own camera follows: what the game draws or hides around the player's view is drawn here too.
        _match.Camera.LookAtPoint(at);
        _match.Camera.SetZoom(dist);
        string name = shot.GetValueOrDefault("name", "capture");
        int frames = (int)Num(shot, "frames", 1);
        // Saving a picture takes longer than a frame of the film: the game is slowed down by as much while filming.
        if (frames > 1) _match.Driver.Speed = Num(shot, "motion", 1);
        float sweep = Num(shot, "sweep", 0);
        for (int i = 0; i < frames; i++)
        {
            Aim(at, dist, pitch, yaw + (frames > 1 ? sweep * i / (frames - 1) : 0));
            await Frames(i == 0 ? 20 : 1);
            await Save(frames > 1 ? $"{name}-{i:0000}.png" : $"{name}.png");
        }
        _match.Driver.Speed = 1;
    }

    /// <summary>
    /// "fleet=corvette:8,stellar_frigate:4" in a sandbox: this fleet for each of the first two players, on either side
    /// of the point, sent at each other. The fight then shows with at=fight.
    /// </summary>
    private void Clash(string fleet, Vector3 at, float gap)
    {
        var sim = _match.Sim;
        if (!sim.IsSandbox) { GD.PrintErr("SITESHOTS : fleet demande un bac à sable (--theatre)"); return; }
        int shown = _match.Views.Current;
        var map = sim.Theatres[shown].Map;
        var keys = fleet.Split(',').Select(k => k.Split(':')).SelectMany(k => Enumerable.Repeat(k[0], k.Length > 1 ? int.Parse(k[1]) : 1)).ToList();
        for (int side = 0; side < 2; side++)
        {
            var ids = new List<int>();
            for (int i = 0; i < keys.Count; i++)
            {
                int x = (int)(at.X + (side == 0 ? -gap : gap) + (side == 0 ? -1 : 1) * (i / 5) * 2);
                int y = (int)(at.Z + (i % 5 - 2) * 2);
                var tile = Kardashev.Sim.Math.FixVec2.TileCenter(Mathf.Clamp(x, 2, map.Width - 3), Mathf.Clamp(y, 2, map.Height - 3));
                ids.Add(sim.SandboxSpawnUnit(keys[i], side, tile, shown).Id);
            }
            var goal = Kardashev.Sim.Math.FixVec2.TileCenter((int)(at.X + (side == 0 ? gap : -gap)), (int)at.Z);
            _match.Driver.Submit(Kardashev.Sim.Commands.Command.AttackMove(side, ids.ToArray(), goal));
        }
    }

    private static IEnumerable<Label3D> Labels(Node node)
    {
        foreach (var child in node.GetChildren(true))
        {
            if (child is Label3D label) yield return label;
            foreach (var deeper in Labels(child)) yield return deeper;
        }
    }

    private void Aim(Vector3 at, float dist, float pitchDegrees, float yawDegrees)
    {
        float pitch = Mathf.DegToRad(pitchDegrees), yaw = Mathf.DegToRad(yawDegrees);
        var back = new Vector3(Mathf.Cos(pitch) * Mathf.Sin(yaw), Mathf.Sin(pitch), Mathf.Cos(pitch) * Mathf.Cos(yaw));
        _camera.GlobalPosition = at + back * dist;
        _camera.LookAt(at, pitchDegrees > 89 ? Vector3.Forward : Vector3.Up);
    }

    private Vector3? Target(string at)
    {
        var sim = _match.Sim;
        int shown = _match.Views.Current;
        var theatre = sim.Theatres[shown];
        var here = sim.Entities.Where(e => e.Alive && e.Theatre == shown).ToList();
        Vector3? Anchor(bool mine) => here.FirstOrDefault(e => e.Kind == EntityKind.Building && (e.Owner == MatchScene.LocalPlayer) == mine && e.Owner >= 0) is { } b
            ? SimBridge.ToWorld(b.Position) : null;
        switch (at)
        {
            case "base": return Anchor(true);
            case "foe": return Anchor(false);
            case "center": return new Vector3(theatre.Map.Width / 2f, 0, theatre.Map.Height / 2f);
            case "hub": return new Vector3(theatre.Hub.X, 0, theatre.Hub.Y);
            case "fight":
                var firing = here.Where(e => e.Kind == EntityKind.Unit && sim.Tick - e.LastAttackTick < 3 * Simulation.TicksPerSecond).Select(e => SimBridge.ToWorld(e.Position)).ToList();
                return Densest(firing);
            case "high": return Highest(theatre.Map);
            case "ford": return Find(theatre.Map, (x, y) => theatre.Map.Has(x, y, Kardashev.Sim.World.TileFeature.Ford));
            case "ice": return Find(theatre.Map, (x, y) => theatre.Map.Has(x, y, Kardashev.Sim.World.TileFeature.Freezes));
            case "army":
                return Densest(here.Where(e => e.Kind == EntityKind.Unit && e.Owner == MatchScene.LocalPlayer && sim.UnitDef(e).Damage > 0).Select(e => SimBridge.ToWorld(e.Position)).ToList());
        }
        // "rel:0.2,0.5": a point of the map by its fractions, whatever the size of the map.
        if (at.StartsWith("rel:") && at[4..].Split(',') is { Length: 2 } f)
            return new Vector3(theatre.Map.Width * float.Parse(f[0], CultureInfo.InvariantCulture), 0, theatre.Map.Height * float.Parse(f[1], CultureInfo.InvariantCulture));
        if (at.Split(',') is { Length: 2 } xy && float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
            && float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float z)) return new Vector3(x, 0, z);
        var named = here.Where(e => e.Kind == EntityKind.Building ? sim.BuildingDef(e).Key == at : e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == at)
            .OrderBy(e => e.Owner == MatchScene.LocalPlayer ? 0 : 1).FirstOrDefault();
        return named != null ? SimBridge.ToWorld(named.Position) : null;
    }

    private static Vector3 Highest(Kardashev.Sim.World.Map map)
    {
        (int X, int Y) best = (map.Width / 2, map.Height / 2);
        int top = int.MinValue;
        for (int y = 2; y < map.Height - 2; y++)
            for (int x = 2; x < map.Width - 2; x++)
                if (map.IsWalkable(x, y) && map.Elevation(x, y) > top) { top = map.Elevation(x, y); best = (x, y); }
        return new Vector3(best.X + 0.5f, 0, best.Y + 0.5f);
    }

    /// <summary>The middle of the widest stretch of tiles of this kind (a lake rather than a puddle).</summary>
    private static Vector3? Find(Kardashev.Sim.World.Map map, System.Func<int, int, bool> what)
    {
        (int X, int Y)? best = null;
        int most = 0;
        for (int y = 4; y < map.Height - 4; y += 2)
            for (int x = 4; x < map.Width - 4; x += 2)
            {
                if (!what(x, y)) continue;
                int count = 0;
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                        if (what(x + dx, y + dy)) count++;
                if (count > most) { most = count; best = (x, y); }
            }
        return best is { } b ? new Vector3(b.X + 0.5f, 0, b.Y + 0.5f) : null;
    }

    /// <summary>The middle of the biggest group of points within 8 tiles of one of them.</summary>
    private static Vector3? Densest(List<Vector3> points)
    {
        if (points.Count == 0) return null;
        var best = points.OrderByDescending(p => points.Count(q => q.DistanceSquaredTo(p) < 64f)).First();
        var group = points.Where(q => q.DistanceSquaredTo(best) < 64f).ToList();
        return group.Aggregate(Vector3.Zero, (acc, q) => acc + q) / group.Count;
    }

    private async Task Save(string file)
    {
        string path = System.IO.Path.Combine(_dir, file);
        if (NoWindow.Skips(path)) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var err = _viewport.GetTexture().GetImage().SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} (tick {_match.Sim.Tick})" : $"échec de la capture {file} : {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
