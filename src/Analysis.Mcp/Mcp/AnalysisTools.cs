using System;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Kardashev.Analysis.Mcp;

/// <summary>
/// The tools Claude calls. Each one reads an archived match of the replays folder, named by its id: never a path. They
/// write nothing, contact nothing, and refuse a match of another version of the game with a sentence for the player.
/// </summary>
[McpServerToolType]
public sealed class AnalysisTools(AnalysisCache cache)
{
    private const string GameParameter =
        "Identifiant de la partie, tel que list_games le donne (par exemple « partie-2026-12-11_20-32-23 »). Vide ou « derniere-partie » : la dernière partie jouée.";

    [McpServerTool(Name = "list_games", Title = "Parties récentes", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Liste les parties solo archivées par le jeu Kardashev (terminées, ou quittées par le joueur : celles-ci ne s'analysent pas), les plus récentes d'abord : identifiant, date, durée, joueurs avec leur nation et leur niveau d'IA, carte, et issue si la partie a déjà été analysée. Ne rejoue rien : rapide.")]
    public string ListGames([Description("Nombre de parties à lister, 10 par défaut (le jeu en garde 10).")] int limit = 10)
    {
        var games = cache.Library.List();
        var sb = new StringBuilder();
        sb.AppendLine($"# Parties archivées ({games.Count})");
        sb.AppendLine();
        sb.AppendLine($"Dossier : {cache.Library.Folder}");
        sb.AppendLine("Le jeu archive chaque partie solo quand elle se termine ou quand on la quitte ; il garde les 10 dernières. Seules les parties finies (victoire, défaite ou abandon) s'analysent.");
        sb.AppendLine();
        if (games.Count == 0)
        {
            sb.AppendLine("Aucune partie : jouez une partie solo jusqu'au bout (ou quittez-la), elle apparaîtra ici.");
            return sb.ToString();
        }
        sb.AppendLine("| partie | date | durée | joueurs | carte | issue |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var game in games.Take(Math.Clamp(limit, 1, 50)))
        {
            string row;
            try
            {
                var save = GameAnalyzer.Load(game);
                var seats = GameAnalyzer.Seats(save, AnalysisCache.Content.Value);
                var setup = save.Replay.Setup;
                string outcome = cache.Known(game) is { } known ? Report.Outcome(known) : "game_summary pour la connaître";
                row = $"{Report.Clock(save.Replay.FinalTick)} | {string.Join(" contre ", seats.GroupBy(s => s.Team).Select(t => string.Join(" + ", t.Select(s => s.Label))))} | " +
                      $"{GameAnalyzer.MapName(setup.MapType)}, âge max {setup.MaxAge} | {outcome}";
            }
            catch (AnalysisException ex)
            {
                row = $"- | - | - | illisible : {ex.Message}";
            }
            sb.AppendLine($"| {game.Id} | {Report.Date(game)} | {row} |");
        }
        return sb.ToString();
    }

    [McpServerTool(Name = "game_summary", Title = "Bilan d'une partie", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Bilan d'une partie terminée de Kardashev, rejouée exactement depuis son archive : issue, durée, carte, et pour chaque joueur l'âge atteint, la récolte, les pertes, l'armée au plus fort, les premiers combats, les ressources restées en stock, la production à l'arrêt, les ouvriers inactifs, la répartition des dépenses ; puis les écarts qui expliquent l'issue. Le premier appel sur une partie la rejoue (quelques secondes), les suivants sont immédiats. N'analyse que les parties finies (victoire, défaite ou abandon) : une partie quittée avant la fin pourrait encore être reprise, elle est refusée.")]
    public string GameSummary([Description(GameParameter)] string game = "", CancellationToken cancel = default) =>
        Run(() => Report.Summary(cache.Get(game, cancel)));

    [McpServerTool(Name = "game_timeline", Title = "Minute par minute", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("L'état de chaque joueur minute par minute : ouvriers (et inactifs), armée (nombre, PV, valeur), bâtiments, tourelles, stocks de nourriture, matériaux, crédits et ressources spatiales, récolte par minute, unités tuées et perdues, bâtiments perdus, âge, recherches, population. Pour voir quand l'écart s'est creusé.")]
    public string GameTimeline(
        [Description(GameParameter)] string game = "",
        [Description("Une ligne toutes les N minutes. 0 (par défaut) : 1 minute, élargi seul au-delà de 160 lignes.")] int step_minutes = 0,
        [Description("Première minute montrée, 0 par défaut.")] int from_minute = 0,
        [Description("Dernière minute montrée ; -1 (par défaut) : jusqu'à la fin.")] int to_minute = -1,
        [Description("Sièges des joueurs à montrer (0 pour J0...) ; vide : tous.")] int[]? players = null,
        CancellationToken cancel = default) =>
        Run(() => Report.Timeline(cache.Get(game, cancel), step_minutes, from_minute, to_minute, players));

    [McpServerTool(Name = "game_events", Title = "Moments clés", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Les moments clés d'une partie, dans l'ordre : premiers coups portés entre joueurs, batailles et raids (avec les pertes de chacun et le lieu), bâtiments perdus, catastrophes climatiques, changements d'âge et arrivées sur une nouvelle carte, recherches terminées, génies, émeutes, Projet planétaire, défaites (un abandon est dit comme tel) et fin de partie. Types : age, attaque, bataille, batiment_perdu, catastrophe, climat, defaite, emeutes, fin, genie, projet, recherche.")]
    public string GameEvents(
        [Description(GameParameter)] string game = "",
        [Description("Types de moments à garder (par exemple [\"bataille\", \"batiment_perdu\"]) ; vide : tous.")] string[]? kinds = null,
        [Description("Siège d'un joueur pour ne garder que ses moments (et ceux de toute la partie) ; -1 (par défaut) : tous.")] int player = -1,
        CancellationToken cancel = default) =>
        Run(() => Report.Events(cache.Get(game, cancel), kinds, player));

    [McpServerTool(Name = "compare_players", Title = "Comparer deux joueurs", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Compare deux joueurs d'une partie, période par période (10 minutes), puis classe les écarts qui expliquent l'issue, chiffrés : taille de l'armée, récolte, ressources qui dorment en stock, casernes et usines à l'arrêt, ouvriers inactifs, population pleine, répartition des dépenses, échanges de pertes, première unité militaire, défenses. Par défaut : le joueur contre l'adversaire qui a gagné (ou le plus fort).")]
    public string ComparePlayers(
        [Description(GameParameter)] string game = "",
        [Description("Siège du premier joueur ; -1 (par défaut) : le joueur humain.")] int player_a = -1,
        [Description("Siège du second joueur ; -1 (par défaut) : l'adversaire du premier qui a gagné, ou le plus fort.")] int player_b = -1,
        CancellationToken cancel = default) =>
        Run(() => Report.Compare(cache.Get(game, cancel), player_a, player_b));

    /// <summary>A refusal for the player keeps its sentence: the SDK passes the message of an <see cref="McpException"/> on.</summary>
    private static string Run(Func<string> tool)
    {
        try { return tool(); }
        catch (AnalysisException ex) { throw new McpException(ex.Message); }
    }

    /// <summary>What the server tells the model when it connects (the tools say the rest).</summary>
    public const string Instructions =
        "Serveur d'analyse des parties du jeu Kardashev (RTS). Il rejoue exactement les parties solo que le jeu a archivées, " +
        "et en tire des chiffres. Il refuse une partie quittée avant la fin, qui pourrait encore être reprise : il ne montre jamais ce que l'adversaire cache dans une partie qui continue. " +
        "Il ne modifie aucun fichier et ne contacte aucun réseau. " +
        "Il montre l'état de tous les joueurs, adversaires compris, ce qui n'est possible qu'une fois la partie finie. " +
        "Pour un bilan : list_games, puis game_summary, game_timeline et compare_players sur la même partie ; game_events pour les moments clés. " +
        "Les joueurs sont nommés J0, J1... par siège ; « vous » est le joueur humain. " +
        "Un abandon fait disparaître d'un coup tout ce qui restait au joueur (ABANDON dans game_timeline) : ce ne sont ni des pertes au combat ni une base détruite.";
}
