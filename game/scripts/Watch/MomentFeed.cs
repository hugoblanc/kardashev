using System.Collections.Generic;
using System.Linq;
using Kardashev.Client.Ui;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Watch;

public enum MomentKind : byte { Chapter, Age, Combat, Genius, Wonder, Setback, Climate, Riots, Eliminated, End }

/// <summary>
/// A key moment of a watched match: when, who (-1 for everyone), on which map and where, what happened (<see cref="Title"/>)
/// and why it matters (<see cref="Why"/>). <see cref="Stop"/>: the first of its kind, worth a pause and its card.
/// </summary>
public sealed record KeyMoment(int Tick, MomentKind Kind, int Player, int Theatre, (float X, float Y)? Focus, string Title, string Why, bool Stop)
{
    public int Second => Tick / Simulation.TicksPerSecond;
    /// <summary>Age reached, for <see cref="MomentKind.Age"/>.</summary>
    public int Age { get; init; }
}

/// <summary>
/// Turns what the simulation already emits (its events) into the key moments of a watched match. Reads only: no
/// effect on the simulation. The first entry on a map comes with the age that opens it, told once as that age.
/// </summary>
public sealed class MomentFeed
{
    private readonly Simulation _sim;
    private readonly HashSet<string> _seen = new();
    private readonly Dictionary<int, int> _riotsAt = new();
    private readonly List<KeyMoment> _all = new();

    public MomentFeed(Simulation sim) => _sim = sim;

    public IReadOnlyList<KeyMoment> All => _all;

    /// <summary>The chapter's start: what the scenario puts on the board, told before the first tick runs.</summary>
    public KeyMoment Chapter()
    {
        var s = Kardashev.Sim.Scenarios.ScenarioCatalog.Find(_sim.Setup.Scenario);
        string ages = _sim.Setup.MaxAge switch
        {
            1 => "jusqu'à l'âge 1 : le Projet planétaire gagne",
            2 => "jusqu'à l'âge 2 : le Premier Pétale gagne",
            3 => "jusqu'à l'âge 3 : le Grand Faisceau gagne",
            _ => $"jusqu'à l'âge {_sim.Setup.MaxAge}",
        };
        string who = string.Join(", ", _sim.Players.Select(p => Name(p.Index)));
        var m = new KeyMoment(_sim.Tick, MomentKind.Chapter, -1, Simulation.Ground, null,
            s == null || s.Key == Kardashev.Sim.Scenarios.ScenarioCatalog.Default ? "Début de la partie" : $"Chapitre : {s.Name}",
            $"{(s?.Description ?? "")} Partie {ages}. En jeu : {who}.".Trim(), true) { Age = _sim.Players.Max(p => p.Age) };
        _all.Add(m);
        return m;
    }

    /// <summary>The moments in these events, in order; also kept in <see cref="All"/>.</summary>
    public List<KeyMoment> Observe(IReadOnlyList<SimEvent> events)
    {
        var found = new List<KeyMoment>();
        // The anchor a map opened with (TheatreOpened) frames the age that opened it, raised in the same tick.
        var anchors = new Dictionary<(int Player, int Theatre), int>();
        foreach (var ev in events)
            if (ev.Type == SimEventType.TheatreOpened) anchors[(ev.B, ev.C)] = ev.A;
        foreach (var ev in events)
            if (Read(ev, anchors) is { } m) found.Add(m);
        _all.AddRange(found);
        return found;
    }

    private KeyMoment? Read(SimEvent ev, Dictionary<(int, int), int> anchors)
    {
        var rules = _sim.Content;
        int orbit = _sim.TheatreIndex(GameContent.OrbitTheatre), solar = _sim.TheatreIndex(GameContent.SolarTheatre);
        switch (ev.Type)
        {
            case SimEventType.Attack:
                return FirstCombat(ev);
            case SimEventType.GeniusArrived when ev.Tick > 0:
            {
                var g = rules.Geniuses[ev.C];
                return Make(ev, MomentKind.Genius, ev.B, Simulation.Ground, $"{Name(ev.B)} accueille son génie : {g.Name}",
                    $"{g.Title}. {g.Description}", "genie");
            }
            case SimEventType.PlanetaryProjectStarted:
                return Make(ev, MomentKind.Wonder, ev.B, Simulation.Ground, $"{Name(ev.B)} lance le Projet planétaire",
                    $"S'il tient {SystemsInfo.Duration(rules.Rules.PlanetaryTicks)} sans perdre son Centre spatial, "
                    + (SystemsInfo.ProjectOpensOrbit(_sim) ? "il passe à l'âge 2 et ouvre l'orbite." : "il gagne la partie.")
                    + " Les adversaires ont ce temps pour le détruire.", "projet");
            case SimEventType.PlanetaryProjectCancelled:
                return Make(ev, MomentKind.Setback, ev.B, Simulation.Ground, $"Projet planétaire de {Name(ev.B)} détruit",
                    "Son Centre spatial est tombé : le décompte est perdu, il faudra tout relancer.", "projet-perdu");
            case SimEventType.PlanetaryProjectCompleted when orbit >= 0:
                return AgeReached(ev, 2, orbit, anchors, $"Âge 2 : {Name(ev.B)} ouvre l'orbite",
                    $"Le Projet planétaire a tenu : {Name(ev.B)} devient une civilisation planétaire. L'orbite terrestre s'ouvre pour lui, "
                    + "une deuxième carte avec un Dock orbital et deux Cargos, où se bâtit le Premier Pétale.");
            case SimEventType.PetalStarted:
                return Make(ev, MomentKind.Wonder, ev.B, orbit, $"{Name(ev.B)} ouvre le chantier du Premier Pétale",
                    $"Bâti sur son point de Lagrange en orbite puis tenu {SystemsInfo.Duration(rules.PetalCountdownTicks)}, "
                    + (solar >= 0 ? "il ouvre le système solaire et l'âge 3." : "il donne la victoire."), "petale");
            case SimEventType.PetalCountdownStarted:
                return Make(ev, MomentKind.Wonder, ev.B, orbit, $"Premier Pétale achevé : {Name(ev.B)}",
                    $"Son décompte de {SystemsInfo.Duration(rules.PetalCountdownTicks)} commence : les adversaires doivent détruire le Pétale avant la fin.", "petale-fini");
            case SimEventType.PetalCancelled:
                return Make(ev, MomentKind.Setback, ev.B, orbit, $"Premier Pétale de {Name(ev.B)} détruit",
                    "Le décompte est perdu : il faudra rebâtir le Pétale sur son point de Lagrange.", "petale-perdu");
            case SimEventType.PetalCompleted when solar >= 0:
                return AgeReached(ev, 3, solar, anchors, $"Âge 3 : {Name(ev.B)} entre dans le système solaire",
                    $"Le Premier Pétale a tenu : {Name(ev.B)} passe à l'âge stellaire. Le système solaire s'ouvre, troisième carte, avec une Forge stellaire "
                    + $"et deux Essaims. On y monte {rules.GreatBeamSegments} Segments d'essaim autour du Soleil, puis le Grand Faisceau.");
            case SimEventType.GreatBeamStarted:
                return Make(ev, MomentKind.Wonder, ev.B, solar, $"{Name(ev.B)} ouvre le chantier du Grand Faisceau",
                    $"Ses Segments d'essaim sont debout. Une fois achevé, le Grand Faisceau doit tenir {SystemsInfo.Duration(rules.GreatBeamCountdownTicks)} : "
                    + (_sim.TheatreIndex(GameContent.GalaxyTheatre) >= 0 ? "il ouvre alors la galaxie." : "c'est la victoire."), "faisceau");
            case SimEventType.GreatBeamCountdownStarted:
                return Make(ev, MomentKind.Wonder, ev.B, solar, $"Grand Faisceau achevé : {Name(ev.B)}",
                    "Son décompte commence (il attend d'abord que les adversaires soient installés dans le système). Il faut le détruire avant la fin.", "faisceau-fini");
            case SimEventType.GreatBeamCancelled:
                return Make(ev, MomentKind.Setback, ev.B, solar, $"Grand Faisceau de {Name(ev.B)} détruit",
                    "Le décompte est perdu, pas les Segments : il peut le rebâtir.", "faisceau-perdu");
            // The victories of the galaxy (lot 6c of plan-technique-age4.md).
            case SimEventType.TypeIIIStarted:
                return Make(ev, MomentKind.Wonder, ev.B, ev.Theatre, $"{Name(ev.B)} tient le seuil du type III",
                    $"Son équipe tient {ev.C} étoiles du bras galactique : si elle les garde {SystemsInfo.Duration(rules.TypeIIICountdownTicks)}, c'est la victoire.", "type3");
            case SimEventType.TypeIIICancelled:
                return Make(ev, MomentKind.Setback, ev.B, ev.Theatre, $"Type III de {Name(ev.B)} brisé",
                    "Une étoile perdue ou disputée l'a fait passer sous le seuil : son décompte repart de zéro.", "type3-perdu");
            case SimEventType.LayeredBrainStarted:
                return Make(ev, MomentKind.Wonder, ev.B, ev.Theatre, $"{Name(ev.B)} ouvre le chantier du Cerveau en couches",
                    $"Des coquilles de calcul autour d'une étoile qu'il tient. Achevé, il doit tenir {SystemsInfo.Duration(rules.LayeredBrainCountdownTicks)} : la transcendance.", "cerveau");
            case SimEventType.LayeredBrainCountdownStarted:
                return Make(ev, MomentKind.Wonder, ev.B, ev.Theatre, $"Cerveau en couches achevé : {Name(ev.B)}",
                    "Son décompte commence (il attend d'abord que les adversaires soient installés dans la galaxie). Il faut le détruire, ou disputer son étoile.", "cerveau-fini");
            case SimEventType.LayeredBrainCancelled:
                return Make(ev, MomentKind.Setback, ev.B, ev.Theatre, $"Cerveau en couches de {Name(ev.B)} détruit",
                    "Le décompte est perdu : il faudra le rebâtir au prix plein.", "cerveau-perdu");
            case SimEventType.TheatreLost:
                return Make(ev, MomentKind.Setback, ev.B, ev.C, $"{Name(ev.B)} perd la carte « {MapName(ev.C)} »",
                    "Sa dernière ancre y est tombée : tout ce qu'il y avait est détruit. Il peut y revenir depuis une autre carte qu'il tient.", "carte-perdue");
            case SimEventType.TheatreOpened when _seen.Contains($"perdue {ev.B} {ev.C}"):
                _seen.Remove($"perdue {ev.B} {ev.C}");
                return Make(ev, MomentKind.Age, ev.B, ev.C, $"{Name(ev.B)} revient sur la carte « {MapName(ev.C)} »",
                    "Une nouvelle ancre s'y pose : il reprend pied sur cette carte.", null);
            case SimEventType.ClimateTierCrossed:
            {
                var tier = rules.ClimateTiers[ev.C];
                return Make(ev, MomentKind.Climate, -1, Simulation.Ground, $"Climat {ClimateGauge.TierDegrees(tier)} : {tier.Name}", tier.Description, "climat");
            }
            case SimEventType.DisasterStarted:
            {
                var d = rules.Disasters[ev.B];
                int zones = _sim.DisasterZones.Count;
                return Make(ev, MomentKind.Climate, zones > 0 ? _sim.DisasterZones[0].Player : -1, Simulation.Ground,
                    $"{d.Name} : {zones} zone{(zones > 1 ? "s" : "")} frappée{(zones > 1 ? "s" : "")}",
                    $"{d.Description} Gravité x{Texts.Number(_sim.DisasterSeverity / 100.0)} : plus le climat chauffe, plus les catastrophes sont fréquentes et graves.", "climat");
            }
            case SimEventType.RiotsStarted:
                // Cohesion can hover around the threshold: one mention per player and three minutes.
                if (_riotsAt.TryGetValue(ev.B, out int at) && ev.Tick - at < 180 * Simulation.TicksPerSecond) return null;
                _riotsAt[ev.B] = ev.Tick;
                return Make(ev, MomentKind.Riots, ev.B, Simulation.Ground, $"Émeutes chez {Name(ev.B)}",
                    "Sa cohésion est tombée trop bas : ses bâtiments ne forment plus d'unités tant que l'ordre n'est pas revenu.", "emeutes");
            case SimEventType.PlayerDefeated:
                return Make(ev, MomentKind.Eliminated, ev.B, Simulation.Ground, $"{Name(ev.B)} est éliminé",
                    "Il a perdu sa dernière carte : il ne joue plus.", null, stop: true);
            case SimEventType.MatchOver:
                return Make(ev, MomentKind.End, -1, Simulation.Ground, EndTitle(ev.B), EndWhy(), null, stop: false);
        }
        return null;
    }

    /// <summary>The first fight between enemies on each map.</summary>
    private KeyMoment? FirstCombat(SimEvent ev)
    {
        if (_sim.Get(ev.A) is not { } a || _sim.Get(ev.B) is not { } t || a.Owner < 0 || t.Owner < 0 || !_sim.AreEnemies(a.Owner, t.Owner)) return null;
        int map = a.Theatre;
        if (!_seen.Add($"combat {map}")) return null;
        string where = map == Simulation.Ground ? "Premier combat" : $"Premier combat : {MapName(map)}";
        string why = _sim.Theatres[map].Def.Key switch
        {
            GameContent.OrbitTheatre => "La guerre gagne l'orbite : y perdre son Dock orbital, c'est perdre la carte et tout ce qu'on y a bâti.",
            GameContent.SolarTheatre => "La guerre gagne le système solaire : la Forge stellaire et les Segments d'essaim sont les cibles.",
            _ => "Les armées se rencontrent : chaque perte coûte des ressources et retarde la course aux âges.",
        };
        var p = a.Position;
        return new KeyMoment(ev.Tick, MomentKind.Combat, a.Owner, map, ((float)p.X.ToDoubleForDisplay(), (float)p.Y.ToDoubleForDisplay()),
            $"{where} : {Name(a.Owner)} contre {Name(t.Owner)}", why, true);
    }

    /// <summary>A player reaches an age: the first one to get there stops the match, the others only get the banner.</summary>
    private KeyMoment AgeReached(SimEvent ev, int age, int map, Dictionary<(int, int), int> anchors, string title, string why)
    {
        bool first = _seen.Add($"age {age}");
        var anchor = anchors.TryGetValue((ev.B, map), out int id) ? _sim.Get(id) : null;
        var focus = anchor == null ? ((float, float)?)null : ((float)anchor.Position.X.ToDoubleForDisplay(), (float)anchor.Position.Y.ToDoubleForDisplay());
        return new KeyMoment(ev.Tick, MomentKind.Age, ev.B, map, focus, title, why, first) { Age = age };
    }

    private KeyMoment Make(SimEvent ev, MomentKind kind, int player, int map, string title, string why, string? key, bool? stop = null)
    {
        if (kind == MomentKind.Setback && ev.Type == SimEventType.TheatreLost) _seen.Add($"perdue {ev.B} {ev.C}");
        bool first = key != null && _seen.Add(key);
        var e = _sim.Get(ev.A);
        if (e != null && ev.Type != SimEventType.PlayerDefeated && ev.Type != SimEventType.MatchOver) map = e.Theatre;
        else if (ev.Theatre >= 0) map = ev.Theatre;
        var focus = e == null ? ((float, float)?)null : ((float)e.Position.X.ToDoubleForDisplay(), (float)e.Position.Y.ToDoubleForDisplay());
        return new KeyMoment(ev.Tick, kind, player, map < 0 ? Simulation.Ground : map, focus, title, why, stop ?? first);
    }

    private string EndTitle(int team)
    {
        if (team < 0) return "Fin : match nul";
        return "Victoire : " + string.Join(" et ", _sim.Players.Where(p => p.Team == team).Select(p => Name(p.Index)));
    }

    private string EndWhy() => _sim.Victory switch
    {
        VictoryKind.Planetary => "Le Projet planétaire a tenu jusqu'au bout : passage au type I.",
        VictoryKind.Petal => "Le Premier Pétale a tenu jusqu'au bout : passage au type II.",
        VictoryKind.GreatBeam => "Le Grand Faisceau a tenu jusqu'au bout.",
        VictoryKind.TypeIII => "Les étoiles du bras galactique ont tenu jusqu'au bout : passage au type III.",
        VictoryKind.Transcendence => "Le Cerveau en couches a tenu jusqu'au bout : la transcendance.",
        VictoryKind.Conquest => "Tous les adversaires sont éliminés.",
        _ => "Aucune civilisation ne reste debout.",
    };

    private string Name(int player) => Texts.PlayerName(_sim, player, -1);
    private string MapName(int theatre) => _sim.Theatres[theatre].Def.Name;
}
