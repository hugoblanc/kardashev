using System;
using Godot;

namespace Kardashev.Client.Game;

/// <summary>F5 saves the match in user://saves, F9 reloads that save.</summary>
public sealed partial class QuickSave : Node
{
    /// <summary>Where F5 saves; a test points it elsewhere so it never overwrites the player's save.</summary>
    public static string QuickPath { get; set; } = ProjectSettings.GlobalizePath("user://saves/rapide.kdsave");

    private readonly MatchScene _match;

    public QuickSave(MatchScene match) => _match = match;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        // Watching: F5 would overwrite the player's own quick save, F9 would leave for it. The QA note (B) keeps the replay.
        if (_match.Watch != null) return;
        if (key.Keycode == Key.F5) { Save(); GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.F9) { _match.RequestLoad(); GetViewport().SetInputAsHandled(); }
    }

    /// <summary>Saves to <see cref="QuickPath"/>. False (with a message) when this match cannot be saved.</summary>
    public bool Save()
    {
        if (!_match.Driver.IsSolo) { _match.Hud.ShowMessage("Sauvegarde impossible en partie en réseau"); return false; }
        if (_match.TheatreSandbox) { _match.Hud.ShowMessage("Sauvegarde impossible dans une partie de test des cartes"); return false; }
        if (_match.Sim.IsOver)
        {
            _match.Hud.ShowMessage(_match.ArchivedReplay != null ? $"Partie terminée : déjà enregistrée en entier dans replays/{MatchArchive.LatestName}" : "La partie est terminée : rien à sauvegarder");
            return false;
        }
        try
        {
            _match.CreateSave().Save(QuickPath);
            _match.Hud.ShowMessage($"Partie sauvegardée à {Clock(_match.Sim.Tick)} (F9 pour la reprendre)");
            GD.Print($"sauvegarde : {QuickPath} (tick {_match.Sim.Tick}, empreinte {_match.Sim.ComputeHash():x16})");
            return true;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            _match.Hud.ShowMessage("Échec de la sauvegarde : " + ex.Message);
            GD.PushWarning($"sauvegarde impossible : {ex}");
            return false;
        }
    }

    private static string Clock(int tick)
    {
        int s = tick / Kardashev.Sim.Simulation.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }
}
