using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client;

/// <summary>
/// --perf S: measures the frame time of a running match for S real seconds, then prints the numbers and quits.
/// The screen caps the frame rate (120 Hz here, even without vsync), so the frame time says little under the cap:
/// the CPU time of the visual update and of the render, the draw calls and the triangles are the figures to compare.
/// Sampling starts once the match has played --perf-from seconds of game (default 30): the armies are out.
/// </summary>
public sealed partial class Main
{
    private readonly List<double> _perfFrames = new(), _perfWorld = new(), _perfCpu = new(), _perfGpu = new();
    private readonly List<int> _perfDraws = new(), _perfPrims = new();
    private double _perfElapsed = -1;

    private void ProbePerf(double delta)
    {
        if (!_args.TryGetValue("perf", out var span) || _match == null) return;
        double from = _args.TryGetValue("perf-from", out var f) ? double.Parse(f, System.Globalization.CultureInfo.InvariantCulture) : 30;
        if (_perfElapsed < 0)
        {
            Engine.MaxFps = 0;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
            if (_match.Sim.Tick < from * Sim.Simulation.TicksPerSecond) return;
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
        if (_perfElapsed < double.Parse(span, System.Globalization.CultureInfo.InvariantCulture)) return;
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
}
