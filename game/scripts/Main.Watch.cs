using System.Collections.Generic;
using System.Linq;
using Kardashev.Client.Game;
using Kardashev.Client.Watch;

namespace Kardashev.Client;

/// <summary>--watch and --watchcheck: a match watched rather than played (see <see cref="WatchController"/>).</summary>
public sealed partial class Main
{
    public const string WatchUsage =
        "--watch                  regarde une partie entre IA (toutes les places, --level normal par défaut), sans brouillard ;\n" +
        "                         réglages : --players N ou --teams, --seed, --map, --max-age (3 par défaut), --scenario (chapitre),\n" +
        "                         --reading-speed X (1), --all-reading (pas de temps morts accélérés), --no-explain (pas de pause aux moments clés)\n" +
        "--watchcheck DOSSIER     partie regardée accélérée depuis « fin-age1 » : vérifie la caméra qui change de carte, la frise,\n" +
        "                         la carte d'explication, les touches et la note QA, mesure la fluidité à x16 et x32, et capture\n";

    private bool WantsWatch => _args.ContainsKey("watch") || _args.ContainsKey("watchcheck");

    /// <summary>The match of --watch: the command line's, with an AI of --level on every seat, the fog lifted.</summary>
    private MatchOptions WatchOptionsFromArgs()
    {
        bool check = _args.ContainsKey("watchcheck");
        var level = ParseLevel(_args.GetValueOrDefault("level", "normal"));
        var o = OptionsFromArgs();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        double reading = _args.TryGetValue("reading-speed", out var r) && double.TryParse(r, System.Globalization.NumberStyles.Float, inv, out var x) ? x : 1;
        o = o with
        {
            Seats = o.Seats.Select(s => s with { Bot = level }).ToList(),
            MaxAge = _args.ContainsKey("max-age") ? o.MaxAge : 3,
            Scenario = check && !_args.ContainsKey("scenario") ? Kardashev.Sim.Scenarios.ScenarioCatalog.EndOfAge1.Key : o.Scenario,
            Watch = new WatchSettings(reading, !_args.ContainsKey("all-reading"), !_args.ContainsKey("no-explain")),
        };
        return o;
    }
}
