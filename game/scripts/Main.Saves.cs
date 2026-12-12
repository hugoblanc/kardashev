using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Kardashev.Client.Game;
using Kardashev.Net.Replays;
using Kardashev.Sim.Scenarios;

namespace Kardashev.Client;

/// <summary>Starting points (--scenario) and resuming a saved match (--load, F9).</summary>
public sealed partial class Main
{
    private string ScenarioArg()
    {
        // --start-age N: the menu's « Âge de départ », the start of that age (4 too, which the menu still greys).
        if (!_args.ContainsKey("scenario") && _args.TryGetValue("start-age", out var ageArg))
        {
            if (int.TryParse(ageArg, out int age) && age is >= Kardashev.Sim.MatchSetup.FirstAge and <= 4) return ScenarioCatalog.ForAge(age).Key;
            GD.PushWarning($"--start-age {ageArg} : âge de 1 à 4 attendu, départ de l'âge 1");
            return ScenarioCatalog.Default;
        }
        string key = _args.GetValueOrDefault("scenario", ScenarioCatalog.Default);
        if (ScenarioCatalog.Find(key) != null) return key;
        GD.PushWarning($"--scenario {key} inconnu ({ScenarioCatalog.Keys}) : {ScenarioCatalog.Default}");
        return ScenarioCatalog.Default;
    }

    /// <summary>The start and age of --theatre orbit: the orbit open for both players from tick 0.</summary>
    private static readonly string OrbitScenario = ScenarioCatalog.Orbit.Key;
    private const int OrbitAge = 2;

    /// <summary>
    /// --scenario on top of the chosen options, before they are validated: a start of a later age (orbite) raises the
    /// maximum age unless --max-age says otherwise, which validation then refuses.
    /// </summary>
    private MatchOptions WithScenarioArg(MatchOptions chosen)
    {
        if (!_args.ContainsKey("scenario") && !_args.ContainsKey("start-age")) return chosen;
        string key = ScenarioArg();
        int minAge = ScenarioCatalog.Find(key)!.MinAge;
        return chosen with { Scenario = key, MaxAge = _args.ContainsKey("max-age") ? chosen.MaxAge : System.Math.Max(chosen.MaxAge, minAge) };
    }

    /// <summary>--max-age: an unsupported age or a non-number is kept invalid (0) so that StartMatch refuses the match, as the headless tools do.</summary>

    private int MaxAgeArg() => int.TryParse(_args.GetValueOrDefault("max-age", "1"), out int age) ? age : 0;

    private void LoadQuickSaveLater() => Callable.From(() =>
    {
        if (_match != null && !_match.Driver.IsSolo) { _match.Hud.ShowMessage("Reprise impossible en partie en réseau"); return; }
        if (File.Exists(QuickSave.QuickPath)) LoadSave(QuickSave.QuickPath);
        else _match?.Hud.ShowMessage("Aucune sauvegarde rapide : F5 pour sauvegarder");
    }).CallDeferred();

    /// <summary>Replaces the current screen with the saved match. On failure the current screen stays, with the reason.</summary>
    private void LoadSave(string path)
    {
        var match = new MatchScene { Name = "Match" };
        try
        {
            var save = SaveGame.Load(path);
            var options = SaveOptions.ToOptions(save);
            match.Setup(options with { RevealMap = options.RevealMap || _args.ContainsKey("reveal") }, save);
        }
        catch (Exception ex)
        {
            // Whatever the file holds (missing, damaged, hostile, other version), the game on screen goes on.
            match.Free();
            GD.PushError($"reprise impossible ({path}) : {ex}");
            string reason = ex switch
            {
                FileNotFoundException or DirectoryNotFoundException => "fichier introuvable",
                InvalidDataException or UnshowableMatchException => ex.Message,
                _ => "sauvegarde illisible",
            };
            if (_match != null) _match.Hud.ShowMessage("Reprise impossible : " + reason);
            else if (_current is Ui.MainMenu menu) menu.ResumeFailed("Reprise impossible : " + reason);
            else if (_current == null) ShowMenu();
            return;
        }
        GD.Print($"partie reprise : {path}, tick {match.Sim.Tick} rejoué en {match.RestoreTime.TotalMilliseconds:0} ms, empreinte {match.Sim.ComputeHash():x16} identique à la sauvegarde");
        Swap(match);
        match.Exit += () => CallDeferred(MethodName.ShowMenu);
        match.LoadRequested += LoadQuickSaveLater;
        int seconds = match.Sim.Tick / Sim.Simulation.TicksPerSecond;
        match.Hud.ShowMessage($"Partie reprise à {seconds / 60}:{seconds % 60:00}");
    }

    /// <summary>Test hook (selftest): a new match with other options, the current one is freed.</summary>
    public MatchScene Restart(MatchOptions options)
    {
        var match = new MatchScene { Name = "Match" };
        match.Setup(options);
        Swap(match);
        match.Exit += () => CallDeferred(MethodName.ShowMenu);
        match.LoadRequested += LoadQuickSaveLater;
        return match;
    }

    /// <summary>The match on screen, if any (the selftest follows it after F9).</summary>
    public MatchScene? CurrentMatch => _match;
}
