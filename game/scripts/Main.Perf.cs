using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client;

/// <summary>
/// --perf S: measures the frame time of a running match for S real seconds, then prints the numbers and quits.
/// The screen caps the frame rate (120 Hz here, even without vsync), so the frame time says little under the cap:
/// the CPU time of the visual update and of the render, the draw calls and the triangles are the figures to compare.
/// Sampling starts once the match has played --perf-from seconds of game (default 30): the armies are out.
/// With --theatre test --perf-units N, two armies of N units are raised on the Earth then and sent at each other
/// (lot E3: the client with armies at the population ceiling).
/// </summary>
public sealed partial class Main
{
    private readonly List<double> _perfFrames = new(), _perfWorld = new(), _perfCpu = new(), _perfGpu = new();
    private readonly List<int> _perfDraws = new(), _perfPrims = new();
    private double _perfElapsed = -1, _perfSpan = -1, _perfFrom;

    private void ProbePerf(double delta)
    {
        ProbeRigShots(delta);
        ProbeStyleShots(delta);
        if (_perfSpan == 0 || _match == null) return;
        if (_perfSpan < 0)
        {
            if (!_args.TryGetValue("perf", out var span)) { _perfSpan = 0; return; }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            _perfSpan = double.Parse(span, inv);
            _perfFrom = _args.TryGetValue("perf-from", out var f) ? double.Parse(f, inv) : 30;
            Engine.MaxFps = 0;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        }
        if (_perfElapsed < 0)
        {
            if (_match.Sim.Tick < _perfFrom * Sim.Simulation.TicksPerSecond) return;
            if (_args.TryGetValue("perf-units", out var units)) RaisePerfArmies(int.Parse(units, System.Globalization.CultureInfo.InvariantCulture));
            _perfElapsed = 0;
            return;
        }
        var rid = GetViewport().GetViewportRid();
        _perfFrames.Add(delta * 1000);
        _perfWorld.Add(Render.WorldView.LastUpdateMs);
        _perfCpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid));
        _perfGpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid));
        _perfDraws.Add((int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
        _perfPrims.Add((int)Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame));
        _perfElapsed += delta;
        if (_perfElapsed < _perfSpan) return;
        static string Stat(List<double> v)
        {
            var sorted = v.OrderBy(x => x).ToList();
            return $"moyenne {v.Average():F2} ms, p95 {sorted[(int)(sorted.Count * 0.95)]:F2} ms";
        }
        GD.Print($"PERF {_perfFrames.Count} images, {_match.World.Visuals.Count} entités affichées, tick {_match.Sim.Tick}");
        GD.Print($"PERF image : {Stat(_perfFrames)}");
        GD.Print($"PERF mise à jour des modèles et effets (CPU) : {Stat(_perfWorld)}");
        GD.Print($"PERF rendu CPU : {Stat(_perfCpu)} ; rendu GPU : {Stat(_perfGpu)} (0 si le pilote ne le mesure pas)");
        GD.Print($"PERF appels de dessin : moyenne {_perfDraws.Average():F0}, max {_perfDraws.Max()} ; triangles : moyenne {_perfPrims.Average() / 1000:F0} k");
        GetTree().Quit();
    }

    private void RaisePerfArmies(int count)
    {
        var sim = _match!.Sim;
        if (!sim.IsSandbox) { GD.PushWarning("--perf-units demande --theatre test"); return; }
        // --perf-mix worker|infantry: two crowds of that single role, as skinned characters of both nations
        // (docs/design/personnages-kit.md); --perf-models old draws them with the shared rigid model instead, and
        // --perf-lod off animates every character every frame, seen or not (RigLod).
        string? role = _args.GetValueOrDefault("perf-mix");
        if (role != null)
        {
            Render.ModelFactory.NationModels = _args.GetValueOrDefault("perf-models") != "old";
            Render.ModelFactory.SeatNations = ["usa", "china"];
            Render.Models.RigLod.Enabled = _args.GetValueOrDefault("perf-lod") != "off";
        }
        string[] mix = role != null ? [role] : ["infantry", "infantry", "tank", "drone", "drone", "artillery"];
        var map = sim.Theatres[Sim.Simulation.Ground].Map;
        var armies = new List<int>[] { new(), new() };
        for (int side = 0; side < 2; side++)
            for (int x = 0, placed = 0; placed < count && x < map.Width / 2 - 4; x++)
                for (int y = 4; placed < count && y < map.Height - 4; y++)
                {
                    int tx = side == 0 ? map.Width / 2 - 4 - x : map.Width / 2 + 4 + x;
                    if (!map.IsWalkable(tx, y)) continue;
                    armies[side].Add(sim.SandboxSpawnUnit(mix[placed % mix.Length], side, Sim.Math.FixVec2.TileCenter(tx, y)).Id);
                    placed++;
                }
        int middle = map.Width / 2;
        _match.Driver.Submit(Sim.Commands.Command.AttackMove(0, armies[0].ToArray(), Sim.Math.FixVec2.TileCenter(middle + 20, map.Height / 2)));
        _match.Driver.Submit(Sim.Commands.Command.AttackMove(1, armies[1].ToArray(), Sim.Math.FixVec2.TileCenter(middle - 20, map.Height / 2)));
        var centre = SimBridge.ToWorld(Sim.Math.FixVec2.TileCenter(middle, map.Height / 2));
        _match.SwitchTheatre(Sim.Simulation.Ground, centre);
        _match.Camera.SetZoom(40);
        _match.Camera.LookAtPoint(centre);
        // --perf-select: the first army selected, so that its rings and panel are drawn too ("alt": every type's ranges).
        if (_args.TryGetValue("perf-select", out var select))
        {
            _match.PlayerInput.Select(armies[0]);
            if (select == "alt") _match.Hud.Rings.ForceShowAll = true;
        }
        string drawn = string.Join(", ", mix.Distinct().SelectMany(k => new[] { 0, 1 }.Select(side => Render.ModelFactory.ModelKey(k, Render.ModelFactory.NationOf(sim, side)))).Distinct());
        GD.Print($"PERF armées : {armies[0].Count} + {armies[1].Count} unités sur la Terre ({drawn}{(Render.Models.RigLod.Enabled ? "" : ", tout animé à chaque image")})");
    }
}
