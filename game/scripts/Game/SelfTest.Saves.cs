using System.Threading.Tasks;
using Godot;
using Kardashev.Net.Replays;

namespace Kardashev.Client.Game;

/// <summary>Quick save (F5) and starting points: checked without leaving the selftest run.</summary>
public sealed partial class SelfTest
{
    /// <summary>F5 writes the save (in the capture folder, never over the player's own), and replaying it gives the same state.</summary>
    private async Task QuickSaveRoundTrip()
    {
        QuickSave.QuickPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(_screenshot))!, "selftest.kdsave");
        if (System.IO.File.Exists(QuickSave.QuickPath)) System.IO.File.Delete(QuickSave.QuickPath);
        _match.Driver.Paused = true;
        await Frames(2);
        Key(Godot.Key.F5);
        await Frames(2);
        Check(System.IO.File.Exists(QuickSave.QuickPath), $"F5 : partie sauvegardée ({QuickSave.QuickPath})");
        if (System.IO.File.Exists(QuickSave.QuickPath))
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var save = SaveGame.Load(QuickSave.QuickPath);
            var restored = save.Restore(Sim.Content);
            var options = SaveOptions.ToOptions(save);
            Check(restored.Tick == Sim.Tick && restored.ComputeHash() == Sim.ComputeHash() && options.PassiveFoe && options.Rich,
                  $"sauvegarde rejouée : tick {restored.Tick}, même empreinte, options conservées ({clock.ElapsedMilliseconds} ms)");
        }
        _match.Driver.Paused = false;

        // F9: Main replaces the match by the reloaded one (the hash is checked during the load).
        int savedTick = Sim.Tick;
        var before = _match;
        var main = (Main)_match.GetParent();
        Reparent(main);
        Key(Godot.Key.F9);
        await Frames(3);
        if (main.CurrentMatch is { } reloaded && reloaded != before) _match = reloaded;
        Check(_match != before && Sim.Tick >= savedTick && _match.RestoreTime > System.TimeSpan.Zero && _match.Options.PassiveFoe,
              $"F9 : partie reprise au tick {savedTick} en {_match.RestoreTime.TotalMilliseconds:0} ms");
        _match.Camera.EdgeScroll = false;
    }

    /// <summary>Starts a new match from a named starting point (--scenario) with the same test options; this test moves along.</summary>
    private async Task SwitchToScenario(string scenario)
    {
        var main = (Main)_match.GetParent();
        Reparent(main);
        _match = main.Restart(_match.Options with { Scenario = scenario });
        await Frames(30);
        _match.Camera.EdgeScroll = false;
        Check(Sim.Scenario.Key == scenario && Spaceport(MatchScene.LocalPlayer) != null && Spaceport(1) != null,
              $"--scenario {scenario} : la partie démarre avec un Centre spatial de chaque côté");
    }
}
