using System.Collections.Generic;
using Godot;

namespace Kardashev.Client;

/// <summary>
/// --styleshots FICHIER.png (with --theatre test): two small bases side by side on the Earth, a Centre de gouvernement and
/// its houses for each seat, drawn in their nation's regional style (<see cref="Render.Models.ArchitectureStyles"/>),
/// captured from the game's camera at the match's distance, then quit.
/// Add --reveal to lift the fog over the second base. --style-nations usa,china picks the two nations (the default), --style-houses N the houses per seat (4; more for a
/// rendering cost with --perf), --perf-models old draws both seats with the common models.
/// </summary>
public sealed partial class Main
{
    private double _styleClock = -1;

    private void ProbeStyleShots(double delta)
    {
        if (_match == null || !_args.TryGetValue("styleshots", out var file)) return;
        var sim = _match.Sim;
        if (_styleClock < 0)
        {
            if (!sim.IsSandbox) { GD.PushWarning("--styleshots demande --theatre test"); _args.Remove("styleshots"); return; }
            Render.ModelFactory.SeatNations = _args.GetValueOrDefault("style-nations", "usa,china").Split(',');
            Render.ModelFactory.NationModels = _args.GetValueOrDefault("perf-models") != "old";
            int houses = int.Parse(_args.GetValueOrDefault("style-houses", "4"), System.Globalization.CultureInfo.InvariantCulture);
            var centre = StageStyleBases(sim, houses);
            _match.SwitchTheatre(Sim.Simulation.Ground, centre);
            _match.Camera.SetZoom(24f);
            _match.Camera.LookAtPoint(centre);
            _styleClock = 0;
            return;
        }
        _styleClock += delta;
        if (_styleClock < 2.5 || _args.ContainsKey("perf")) return;
        Save(file);
        GD.Print($"STYLESHOTS {string.Join(" / ", Render.ModelFactory.SeatNations!)} : {Render.ModelFactory.ModelKey("hq", Render.ModelFactory.SeatNations![0])}, {Render.ModelFactory.ModelKey("hq", Render.ModelFactory.SeatNations[1])}");
        GetTree().Quit();
    }

    /// <summary>For each seat, a Centre de gouvernement and rows of four houses in front of it, the two bases side by side.</summary>
    private static Vector3 StageStyleBases(Sim.Simulation sim, int houses)
    {
        const int X = 28, Y = 28, Width = 12;
        for (int side = 0; side < 2; side++)
        {
            int x0 = X + side * Width;
            sim.SandboxSpawnBuilding("hq", side, x0 + 1, Y, Sim.Simulation.Ground);
            for (int i = 0; i < houses; i++)
                sim.SandboxSpawnBuilding("housing", side, x0 - 1 + i % 4 * 2, Y + 5 + i / 4 * 2, Sim.Simulation.Ground);
        }
        return SimBridge.ToWorld(Sim.Math.FixVec2.TileCenter(X + Width - 2, Y + 4));
    }
}
