using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kardashev.Bots;
using Kardashev.Client.Render;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Game;

/// <summary>
/// --teamcheck DIR: a 4-player match (2 against 2 by default, --teams or --players to change) played
/// by bots in the real client. Checks the players list, the shared vision with allies, the fog on
/// enemies, the ally colours, then makes the opponents resign one by one and checks the end screen
/// with every player. Captures each step. Prints TEAMCHECK OK or TEAMCHECK ÉCHEC.
/// </summary>
public sealed partial class TeamCheck : Node
{
    private readonly MatchScene _match;
    private readonly string _dir;
    private readonly List<string> _failures = new();

    public TeamCheck(MatchScene match, string dir)
    {
        _match = match;
        _dir = System.IO.Path.GetFullPath(dir);
    }

    private Kardashev.Sim.Simulation Sim => _match.Sim;
    private static int Me => MatchScene.LocalPlayer;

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
            GD.PrintErr($"TEAMCHECK ÉCHEC : exception {e}");
            GetTree().Quit(1);
        }
    }

    private async Task Run()
    {
        await Frames(10);
        var allies = Sim.Players.Where(p => p.Index != Me && !Sim.AreEnemies(Me, p.Index)).Select(p => p.Index).ToList();
        var foes = Sim.Players.Where(p => Sim.AreEnemies(Me, p.Index)).Select(p => p.Index).ToList();
        GD.Print($"  {Sim.Players.Count} joueurs, alliés {string.Join(",", allies)}, adversaires {string.Join(",", foes)}, carte {Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width}");

        var panel = _match.Hud.PlayersShown;
        Check(panel != null && panel.Lines.Count() == Sim.Players.Count && panel.Lines.First() == "Vous", $"liste des joueurs ({(panel == null ? "absente" : string.Join(" | ", panel.Lines))})");
        foreach (int a in allies)
        {
            var hq = Hq(a);
            Check(_match.World.Fog.CanSee(hq) && _match.World.Fog.IsVisible(hq.Position.TileX, hq.Position.TileY), $"vision partagée : la base de l'allié {a} est visible");
        }
        foreach (int f in foes)
            Check(!_match.World.Fog.CanSee(Hq(f)), $"brouillard : la base de l'adversaire {f} est cachée au départ");
        // Every view (models, minimap, players list, end screen) reads Palette.TeamColor.
        Check(allies.All(a => Palette.TeamColor(a) != Palette.FirstEnemyColor), "couleurs : aucun allié en rouge");
        Check(Sim.Players.Select(p => Palette.TeamColor(p.Index)).Distinct().Count() == Sim.Players.Count, "couleurs : une couleur par joueur");
        if (allies.Count > 0 && foes.Count > 0)
        {
            // A signal of an ally is shown and announced; one of an opponent is not.
            var signals = _match.Hud.Signals;
            int before = signals.Received;
            var at = SimBridge.ToWorld(Hq(allies[0]).Position);
            _match.Driver.Submit(Kardashev.Sim.Commands.Command.Signal(allies[0], Kardashev.Sim.Simulation.Ground, SimBridge.ToFix(at)));
            _match.Driver.Submit(Kardashev.Sim.Commands.Command.Signal(foes[0], Kardashev.Sim.Simulation.Ground, SimBridge.ToFix(at)));
            await Until(() => signals.Received > before, "signal d'un allié : reçu", 300);
            Check(signals.Received == before + 1 && signals.Active.Any(s => s.Player == allies[0] && s.At.DistanceTo(at) < 0.5f)
                  && signals.Active.All(s => s.Player != foes[0]), "signal d'un allié : affiché à son endroit ; celui d'un adversaire : ignoré");
        }
        // The players list only shows from three players on: the self-test (two players) never sees it.
        var small = Kardashev.Client.Ui.UiTheme.TextsTooSmall(GetTree().Root);
        Check(small.Count == 0, $"taille du texte : rien sous {Kardashev.Client.Ui.UiTheme.MinTextSize}" + (small.Count > 0 ? " - " + string.Join(" ; ", small.Take(6)) : ""));

        // Frame our base and our ally's, side by side.
        var mine = SimBridge.ToWorld(Hq(Me).Position);
        var mid = allies.Count > 0 ? (mine + SimBridge.ToWorld(Hq(allies[0]).Position)) / 2 : mine;
        _match.Camera.LookAtPoint(mid);
        _match.Camera.SetZoom(52);
        await Frames(30);
        await Shot("equipes-depart.png");

        _match.Driver.Speed = 14;
        await Until(() => Sim.Tick >= 7 * 60 * Kardashev.Sim.Simulation.TicksPerSecond || Sim.IsOver, "7 minutes de jeu");
        _match.Driver.Speed = 1;
        _match.Camera.LookAtPoint(mine);
        _match.Camera.SetZoom(36);
        await Frames(30);
        await Shot("equipes-7min.png");
        Check(!Sim.IsOver, "la partie continue à 7 minutes");
        CheckSave();

        // Opponents resign one by one: the match goes on until the last one is out.
        for (int i = 0; i < foes.Count; i++)
        {
            if (Sim.Players[foes[i]].Defeated) continue;
            _match.Driver.Submit(Command.Resign(foes[i]));
            await Until(() => Sim.Players[foes[i]].Defeated, $"abandon de l'adversaire {foes[i]}");
            await Frames(40);
            if (i < foes.Count - 1)
            {
                Check(!Sim.IsOver, "un adversaire éliminé ne termine pas la partie");
                Check(panel?.Lines.Any(l => l.EndsWith("éliminé")) == true, "liste des joueurs : adversaire éliminé");
                await Shot("equipes-elimine.png");
            }
        }
        await Until(() => _match.EndScreen != null, "écran de fin");
        await Frames(20);
        var end = _match.EndScreen!;
        Check(Sim.IsOver && Sim.WinningTeam == Sim.Players[Me].Team, "victoire de notre équipe");
        Check(end.SummaryVisible, "écran de fin affiché");
        await Shot("equipes-fin.png");
        end.ShowTab(2);
        await Frames(6);
        await Shot("equipes-fin-armee.png");
        end.ShowTab(0);
        end.ViewMap();
        _match.Camera.LookAtPoint(new Vector3(Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Width / 2f, 0, Sim.Theatres[Kardashev.Sim.Simulation.Ground].Map.Height / 2f));
        _match.Camera.SetZoom(52);
        await Frames(40);
        await Shot("equipes-fin-carte.png");

        GD.Print(_failures.Count == 0 ? "TEAMCHECK OK" : "TEAMCHECK ÉCHEC : " + string.Join(" ; ", _failures));
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    /// <summary>A save of this match brings back its seats, teams, AI levels and map options (written in the capture folder).</summary>
    private void CheckSave()
    {
        string path = System.IO.Path.Combine(_dir, "equipes.kdsave");
        _match.CreateSave().Save(path);
        var save = Kardashev.Net.Replays.SaveGame.Load(path);
        var restored = save.Restore(Sim.Content);
        var options = SaveOptions.ToOptions(save);
        var o = _match.Options;
        Check(restored.ComputeHash() == Sim.ComputeHash() && options.Seats.SequenceEqual(o.Seats) && options.MapType == o.MapType
              && options.MapSize == o.MapSize && options.StartingResources == o.StartingResources && options.PlanetaryVictory == o.PlanetaryVictory
              && options.MaxAge == o.MaxAge && options.Scenario == o.Scenario && options.Speed == o.Speed && options.RevealMap == o.RevealMap,
              $"sauvegarde : {options.Seats.Count} sièges, équipes, niveaux, carte et règles conservés, même empreinte");
        // Every bot has the same level here: a mixed table checks that each level returns to its own seat.
        BotLevel[] levels = [BotLevel.VeryEasy, BotLevel.Easy, BotLevel.Normal, BotLevel.Hard, BotLevel.Extreme];
        var mixed = o with { Seats = o.Seats.Select((s, i) => s.Bot == null ? s : s with { Bot = levels[i % levels.Length] }).ToList() };
        var back = SaveOptions.ToOptions(new Kardashev.Net.Replays.SaveGame { Replay = save.Replay, Options = SaveOptions.From(mixed) });
        Check(back.Seats.SequenceEqual(mixed.Seats), "sauvegarde : niveau de chaque IA rendu à son siège");
    }

    private Entity Hq(int player) =>
        Sim.Entities.First(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && Sim.BuildingDef(e).IsHeadquarters);

    private async Task Until(System.Func<bool> done, string what, int maxFrames = 20000)
    {
        for (int i = 0; i < maxFrames && !done(); i++) await Frames(1);
        Check(done(), what);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        string path = System.IO.Path.Combine(_dir, name);
        if (NoWindow.Capture(GetViewport(), path) is not { } img) return;
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} ({img.GetWidth()}x{img.GetHeight()}, tick {Sim.Tick})" : $"échec de la capture {name} : {err}");
    }

    private void Check(bool ok, string what)
    {
        GD.Print((ok ? "  ok     " : "  ÉCHEC  ") + what);
        if (!ok) _failures.Add(what);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
