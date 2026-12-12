using System;
using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.World;

namespace Kardashev.Client.Ui;

/// <summary>What clicking the objective does: start building, select the building to use, open the Government panel, or show a map.</summary>
public enum GuideAction { None, Build, SelectBuilding, OpenGovernment, ShowMap, OpenMarket, OpenAi }

/// <param name="Key">Building to build or select (content key), for Build and SelectBuilding.</param>
/// <param name="Done">Prerequisites of the Planetary project already met, out of <see cref="Total"/> (0 after the project).</param>
/// <param name="Map">Theatre where the step is done, -1 for the Earth of age 1: a click shows that map first.</param>
public sealed record GuideStep(string Text, string Detail, GuideAction Action, string? Key, int Done, int Total, int Map = -1);

/// <summary>
/// The "Prochaine étape" objective: the next thing to do toward the Planetary project, computed from the real state.
/// Each prerequisite is either met, actionable now, waiting (under way: a construction, a research, the genius
/// gauge) or blocked by an earlier one. The first actionable step wins, so the player always has something to do;
/// when everything is under way, the guide says what it is waiting for. Once the project has opened the orbit (age 2),
/// the guide follows the map shown, and first of all leads back to a lost map. Once the Petal has opened the solar
/// system (age 3), the system's chain leads on every map: Segments, then the system's buildings, then more Segments.
/// </summary>
public static partial class ProgressionGuide
{
    private enum State { Done, Actionable, Waiting, Blocked }

    private sealed record Item(State State, GuideStep? Step);

    /// <summary>
    /// The next step for this player, the map <paramref name="shown"/> on screen. <paramref name="explored"/> says whether
    /// the player's fog has uncovered a tile (theatre, x, y): the client only builds on explored tiles, so the guide sends
    /// a scout first rather than ask for a building in the black. Null (tests, tools): every tile counts as explored.
    /// </summary>
    public static GuideStep? Next(Simulation sim, int player, int shown = Simulation.Ground, Func<int, int, int, bool>? explored = null)
    {
        var p = sim.Players[player];
        if (sim.IsOver || p.Defeated) return null;
        _explored = explored ?? ((_, _, _) => true);
        if (p.PlanetaryDone) return BeyondProject(sim, player, shown);
        // Only the sandbox of --theatre galaxy puts an age 1 player in the galaxy: its steps, not the Earth's.
        if (sim.Theatres[shown].Def.Key == GameContent.GalaxyTheatre && p.InTheatre(shown)) return InGalaxy(sim, player, shown, shown, Simple(0, 0));
        // Only the sandbox of --theatre solar puts an age 1 player in the system: its chain, not the Earth's.
        if (sim.Theatres[shown].Def.Key == GameContent.SolarTheatre && p.InTheatre(shown)) return InSystem(sim, player, shown, shown, Simple(0, 0));
        var checklist = SystemsInfo.PlanetaryChecklist(sim, player);
        int done = checklist.Count(r => r.Done), total = checklist.Count;
        GuideStep Step(string text, string detail, GuideAction action = GuideAction.None, string? key = null) => new(text, detail, action, key, done, total);

        if (p.PlanetaryActive)
            return Step($"Défendez votre Centre spatial : {SystemsInfo.Clock(sim.PlanetaryTicksRemaining(player))} avant {SystemsInfo.ProjectGoal(sim)}",
                        "L'adversaire est averti et peut détruire le Centre spatial pour annuler le projet.", GuideAction.SelectBuilding, sim.Content.Rules.SpaceportKey);

        // A stock piling up beyond what the project will need, another short: the market turns one into the other.
        if (Surplus(sim, player, Step) is { } trade) return trade;
        if (AiProgramme(sim, player, Step) is { } ai) return ai;
        Item[] items = [Spaceport(sim, player, Step), Launchers(sim, player, Step), Launches(sim, player, Step), Genius(sim, player, Step), Power(sim, player, Step)];
        if (items.FirstOrDefault(i => i.State == State.Actionable) is { } next) return next.Step;
        if (items.FirstOrDefault(i => i.State == State.Waiting) is { } wait) return wait.Step;
        // A nation without a genius stays blocked: say so rather than offer a launch the rules refuse.
        if (sim.PlanetaryBlocker(player) is { } blocker) return Step("Projet planétaire hors d'atteinte", blocker + ".");

        var path = sim.PlanetaryPathFor(player);
        var cost = sim.PlanetaryCost(player, path);
        string missing = SystemsInfo.Missing(p, cost);
        string pathText = $"Voie {SystemsInfo.PathName(path)} ({p.CleanEnergyPercent} % d'énergie propre) : {Texts.CostText(cost)}.";
        return missing.Length > 0
            ? Step("Réunissez le coût du Projet planétaire", $"{pathText} Encore {missing.Replace("il manque ", "")}.")
            : Step("Lancez le Projet planétaire au Centre spatial !", pathText + $" {SystemsInfo.Duration(sim.Content.Rules.PlanetaryTicks)} à tenir.", GuideAction.SelectBuilding, sim.Content.Rules.SpaceportKey);
    }

    /// <summary>The building chain toward the spaceport: the first one missing is the step.</summary>
    private static Item Spaceport(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        string spaceport = sim.Content.Rules.SpaceportKey;
        if (sim.HasCompletedBuilding(player, spaceport)) return new(State.Done, null);
        var chain = Chain(sim, spaceport);
        foreach (var key in chain)
        {
            if (sim.HasCompletedBuilding(player, key)) continue;
            var def = sim.Content.Buildings[key];
            if (SystemsInfo.OwnBuilding(sim, player, key, complete: false) is { } site)
                return new(State.Waiting, step($"{def.Name} en construction : {(int)(100 * SimBridge.ToFloat(site.BuildProgress) / def.BuildTicks)} %",
                    key == spaceport ? "Ensuite : Lanceurs réutilisables et lancements de satellites." : "Des ouvriers en plus le finissent plus vite.", GuideAction.SelectBuilding, key));
            var cost = sim.BuildingCost(player, def);
            var next = chain.SkipWhile(k => k != key).Skip(1).Select(k => sim.Content.Buildings[k].Name).ToList();
            string why = key == spaceport ? "Il ouvre les lancements de satellites et le Projet planétaire."
                : $"Ensuite : {string.Join(", puis ", next)}, pour les lancements et le Projet planétaire.";
            string missing = SystemsInfo.Missing(sim.Players[player], cost);
            return new(State.Actionable, step($"Construisez : {def.Name}", $"{why} Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.Build, key));
        }
        return new(State.Done, null);
    }

    /// <summary>Prerequisite buildings first, the target last (Base militaire, Complexe industriel, Centre spatial).</summary>
    private static string[] Chain(Simulation sim, string key)
    {
        var chain = new System.Collections.Generic.List<string>();
        void Add(string k)
        {
            foreach (var req in sim.Content.Buildings[k].RequiresBuildings) Add(req);
            if (!chain.Contains(k)) chain.Add(k);
        }
        Add(key);
        return chain.ToArray();
    }

    private static Item Launchers(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        var rules = sim.Content.Rules;
        var tech = sim.Content.Techs[rules.RequiredTech];
        if (sim.Players[player].HasTech(tech.Index)) return new(State.Done, null);
        if (!sim.HasCompletedBuilding(player, rules.SpaceportKey)) return new(State.Blocked, null);
        var building = sim.Content.Buildings[tech.Building].Name;
        if (SystemsInfo.QueuedCount(sim, player, tech.Index) > 0)
        {
            int pct = (int)(100 * (SystemsInfo.Researching(sim, player, tech.Index)?.Progress ?? 0));
            return new(State.Waiting, step($"Recherche en cours : {tech.Name} ({pct} %)", "Requise pour le Projet planétaire, elle rend aussi les lancements moins chers.", GuideAction.SelectBuilding, tech.Building));
        }
        string missing = SystemsInfo.Missing(sim.Players[player], sim.TechCost(player, tech));
        return new(State.Actionable, step($"Recherchez {tech.Name} au {building}", $"Requise pour le Projet planétaire. Coût : {Texts.CostText(sim.TechCost(player, tech))}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.SelectBuilding, tech.Building));
    }

    private static Item Launches(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        var rules = sim.Content.Rules;
        var p = sim.Players[player];
        if (p.Launches >= rules.RequiredLaunches) return new(State.Done, null);
        if (!sim.HasCompletedBuilding(player, rules.SpaceportKey)) return new(State.Blocked, null);
        var launch = sim.Content.Techs.All.First(t => t.IsLaunch);
        int queued = SystemsInfo.QueuedCount(sim, player, launch.Index);
        string counter = $"{p.Launches}/{rules.RequiredLaunches}";
        if (p.Launches + queued >= rules.RequiredLaunches)
            return new(State.Waiting, step($"Lancements en cours : {counter}", $"Chaque lancement prend {SystemsInfo.Duration(launch.ResearchTicks)} au Centre spatial.", GuideAction.SelectBuilding, rules.SpaceportKey));
        string missing = SystemsInfo.Missing(p, sim.TechCost(player, launch));
        return new(State.Actionable, step($"Lancez des satellites au Centre spatial : {counter}",
            $"Il en faut {rules.RequiredLaunches}. Coût : {Texts.CostText(sim.TechCost(player, launch))} chacun" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.SelectBuilding, rules.SpaceportKey));
    }

    private static Item Genius(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        var p = sim.Players[player];
        var genius = sim.GeniusOf(player);
        // Hosted, or ruled out by a technology with the gauge full (Simulation.GeniusRequirementMet).
        if (sim.GeniusRequirementMet(player)) return new(State.Done, null);
        if (genius == null) return new(State.Blocked, null);
        var rules = sim.Content.Rules;
        int gauge = p.GeniusGauge.ToIntFloor();
        if (gauge >= rules.GeniusGaugeMax)
        {
            string missing = SystemsInfo.Missing(p, genius.HostCost);
            return new(State.Actionable, missing.Length > 0
                ? step($"Réunissez {Texts.CostText(genius.HostCost)} pour accueillir {genius.Name}", $"Votre génie est prêt ({missing}). Puis Gouvernement (F4) : Accueillir.", GuideAction.OpenGovernment, null)
                : step($"Accueillez votre génie : {genius.Name}", $"Gouvernement (F4) : Accueillir, pour {Texts.CostText(genius.HostCost)}. Requis pour le Projet planétaire.", GuideAction.OpenGovernment, null));
        }
        if (sim.GeniusBrainDrain(player))
            return new(State.Actionable, step($"Remontez la Cohésion au-dessus de {rules.GeniusBlockedBelowCohesion}",
                "La fuite des cerveaux bloque l'émergence de votre génie. Décrets vertueux dans Gouvernement (F4).", GuideAction.OpenGovernment, null));
        int pts = SystemsInfo.GeniusPointsPer10s(sim, player);
        string eta = pts > 0 ? $"Environ {System.Math.Max(1, (int)System.Math.Ceiling((rules.GeniusGaugeMax - gauge) * 10.0 / pts / 60))} min." : "La jauge est arrêtée.";
        string boost = sim.GeniusAccelerated(player) ? "Émergence doublée." : $"Doublée si vous parvenez à {SystemsInfo.GeniusCondition(sim.Content, genius)}.";
        return new(State.Waiting, step($"Votre génie émerge : {gauge}/{rules.GeniusGaugeMax}", $"{eta} {boost}", GuideAction.OpenGovernment, null));
    }

    private static Item Power(Simulation sim, int player, System.Func<string, string, GuideAction, string?, GuideStep> step)
    {
        var p = sim.Players[player];
        int need = sim.Content.Rules.RequiredMegawatts;
        if (p.EnergyProduced >= need) return new(State.Done, null);
        bool fusion = sim.MeetsRequirements(player, sim.Content.Buildings["fusion"]);
        string plant = fusion ? "fusion" : "solar";
        string choice = fusion ? "centrales à fusion (120 MW chacune)" : "parcs solaires (propres) ou des centrales thermiques (polluantes)";
        return new(State.Actionable, step($"Produisez {need} MW : {p.EnergyProduced} MW aujourd'hui",
            $"Indice Kardashev {SystemsInfo.Kardashev(sim, player)} sur {SystemsInfo.RequiredIndex(sim)} requis. Construisez des {choice}. {sim.Content.Rules.TransitionCleanPercent} % d'énergie propre rendent le projet moins cher.", GuideAction.Build, plant));
    }

    // After the project (age 2) -----------------------------------------------------------------------

    private delegate GuideStep MapStep(string text, string detail, GuideAction action = GuideAction.None, string? key = null, int map = -1);

    /// <summary>
    /// The orbit is open: a lost map comes first (the Module or the Capsule), then a Petal under way (an enemy's to
    /// destroy, ours to defend or finish), then the map shown: put the Cargos to work and raise a fleet in orbit, then
    /// the First Petal, the victory of age 2; the reminder of what eliminates an opponent when the Petal is out of reach.
    /// </summary>
    private static GuideStep? BeyondProject(Simulation sim, int player, int shown)
    {
        int orbit = sim.TheatreIndex(GameContent.OrbitTheatre);
        if (orbit < 0) return null;
        var p = sim.Players[player];
        int solar = sim.TheatreIndex(GameContent.SolarTheatre);
        bool system = solar >= 0 && p.InTheatre(solar);
        int galaxy = sim.TheatreIndex(GameContent.GalaxyTheatre);
        bool inGalaxy = galaxy >= 0 && p.InTheatre(galaxy);
        var Step = Simple(0, 0);
        // The orbit first: the Earth and the system both come back through it. From the system, the Shuttle is the short way;
        // from the galaxy alone, the system first (the Vaisseau de retour), whose Shuttle then brings the orbit back.
        if (!p.InTheatre(orbit)) return system ? ShuttleBack(sim, player, solar, Step) : inGalaxy ? ReturnShipStep(sim, player, galaxy, Step) : BackToOrbit(sim, player, Step);
        if (!p.InTheatre(Simulation.Ground)) return BackToEarth(sim, player, orbit, Step);
        // The system lost: the Citadel's 200 Flux are a shorter way back than the Dock's Swarm seed.
        if (p.PetalDone && solar >= 0 && !system) return inGalaxy ? ReturnShipStep(sim, player, galaxy, Step) : SeedBack(sim, player, orbit, Step);
        if (galaxy >= 0 && !inGalaxy && p.ArrivedAt(galaxy) >= 0) return GalacticSeedStep(sim, player, solar, Step);
        if (RunningPetal(sim, player, orbit, Step) is { } running) return running;
        if (solar >= 0 && RunningGreatBeam(sim, player, solar, orbit, Step) is { } beam) return beam;
        // A countdown of the galaxy, an enemy's or ours (lot 6c of plan-technique-age4.md), on every map.
        if (galaxy >= 0 && RunningGalaxyVictory(sim, player, Step) is { } victory) return victory;
        if (inGalaxy) return InGalaxy(sim, player, galaxy, shown, Step);
        if (system) return InSystem(sim, player, solar, shown, Step);
        return sim.Theatres[shown].Def.Key switch
        {
            GameContent.OrbitTheatre => InOrbit(sim, player, orbit, Step),
            GameContent.GroundTheatre => OnEarth(sim, player, orbit, Step),
            _ => null,
        };
    }

    /// <summary>The fog predicate of the current <see cref="Next"/> call; the guide runs on the main thread only.</summary>
    private static Func<int, int, int, bool> _explored = (_, _, _) => true;

    private static MapStep Simple(int done, int total) =>
        (text, detail, action, key, map) => new(text, detail, action, key, done, total, map);

    /// <summary>The Petal opens the solar system rather than winning: the match has that map (age 3).</summary>
    private static bool PetalOpensSystem(Simulation sim) => SystemsInfo.HasSolarSystem(sim);

    /// <summary>A Petal under way comes before the rest: an enemy's countdown to stop, ours to defend, our site to finish.</summary>
    private static GuideStep? RunningPetal(Simulation sim, int player, int orbit, MapStep step)
    {
        var foe = sim.Players.Where(f => !f.Defeated && f.PetalActive && sim.AreEnemies(player, f.Index)).OrderBy(f => sim.PetalTicksRemaining(f.Index)).FirstOrDefault();
        if (foe != null)
        {
            string name = Texts.PlayerName(sim, foe.Index, player);
            string end = PetalOpensSystem(sim) ? $"{name} entre dans le système solaire" : $"{name} gagne la partie";
            return step($"Détruisez le Premier Pétale de {name} : {SystemsInfo.Clock(sim.PetalTicksRemaining(foe.Index))}", $"À la fin du décompte, {end}. Son chantier est à L1, en orbite.", GuideAction.ShowMap, null, orbit);
        }
        if (sim.Players[player].PetalActive)
            return step($"Défendez votre Premier Pétale : {SystemsInfo.Clock(sim.PetalTicksRemaining(player))} avant {(PetalOpensSystem(sim) ? "l'ouverture du système solaire" : "la victoire")}",
                "Détruit, il perd tout son décompte. Gardez une flotte à L1.", GuideAction.SelectBuilding, GameContent.PetalKey, orbit);
        if (sim.FindPetal(player) is { IsComplete: false } site)
            return step($"Premier Pétale en construction : {(int)(100 * SimBridge.ToFloat(site.BuildProgress) / sim.Content.Buildings[GameContent.PetalKey].BuildTicks)} %",
                "Des Cargos en plus le finissent plus vite. Achevé, il lance un décompte que chacun voit.", GuideAction.SelectBuilding, GameContent.PetalKey, orbit);
        return null;
    }

    /// <summary>The Petal to start, the victory of age 2; null when the player cannot (its L1 slot taken, no orbit in the match).</summary>
    private static GuideStep? StartPetal(Simulation sim, int player, int orbit, MapStep step)
    {
        if (sim.PetalBlocker(player) != null) return null;
        var def = sim.Content.Buildings[GameContent.PetalKey];
        var cost = sim.BuildingCost(player, def);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        string countdown = SystemsInfo.Duration(sim.Content.PetalCountdownTicks);
        string gives = PetalOpensSystem(sim) ? "ouvre le système solaire" : "donne la victoire";
        if (missing.Length > 0 && MissingProducer(sim, player, cost, step) is { } producer) return producer;
        var sources = Cost.Kinds.Where(k => cost[k] > sim.Players[player].Get(k).ToIntFloor()).Select(SystemsInfo.EarthSource).OfType<string>().ToList();
        string from = sources.Count > 0 ? $" {Texts.Capitalized(string.Join(" ; ", sources))}." : "";
        return missing.Length > 0
            ? step("Réunissez le coût du Premier Pétale", $"Bâti par vos Cargos sur votre emplacement de L1, il {gives} après {countdown} de décompte. Coût : {Texts.CostText(cost)} ({missing}).{from}", GuideAction.None, null, orbit)
            : step("Bâtissez le Premier Pétale à L1", $"Vos Cargos le bâtissent sur votre emplacement de L1 ; achevé, il {gives} après {countdown} de décompte. Coût : {Texts.CostText(cost)}.", GuideAction.Build, GameContent.PetalKey, orbit);
    }

    /// <summary>
    /// The Earth building that makes a stock the Petal still lacks, when the player has none: without it, "gather the
    /// cost" leads nowhere. The Nanofabrique comes first: the Petal costs more Advanced materials than Compute. The
    /// Orbital mass is the orbit's own (lot E2): the Cargos gather it, and the step "gather the cost" says so.
    /// </summary>
    private static GuideStep? MissingProducer(Simulation sim, int player, Cost petal, MapStep step)
    {
        var p = sim.Players[player];
        (string Key, ResourceKind Stock, string Why)[] chain =
        [
            (GameContent.NanofactoryKey, ResourceKind.AdvancedMaterials, "Bâtie sur Terre par vos ouvriers, elle change les Crédits en matériaux avancés, que demandent le Premier Pétale, la flotte et les autres bâtiments de l'âge 2."),
            (GameContent.DataCenterKey, ResourceKind.Compute, "Bâti sur Terre par vos ouvriers, il produit le Calcul, que demandent le Premier Pétale et les Torpilleurs : rien ne le produit en orbite."),
        ];
        foreach (var (key, stock, why) in chain)
        {
            if (petal[stock] <= p.Get(stock).ToIntFloor() || SystemsInfo.OwnBuilding(sim, player, key, complete: false) != null) continue;
            var def = sim.Content.Buildings[key];
            if (!sim.MeetsRequirements(player, def)) continue;
            var cost = sim.BuildingCost(player, def);
            string lacking = SystemsInfo.Missing(p, cost);
            return step($"Construisez : {def.Name}", $"Pour le Premier Pétale. {why} Coût : {Texts.CostText(cost)}" + (lacking.Length > 0 ? $" ({lacking})." : "."), GuideAction.Build, key, Simulation.Ground);
        }
        return null;
    }

    private static GuideStep BackToOrbit(Simulation sim, int player, MapStep step)
    {
        const string pad = GameContent.LaunchPadKey;
        var module = sim.Content.Units[GameContent.StationModuleKey];
        if (Training(sim, player, module.Index) is { } running)
            return step($"Module de station en route : {running.Percent} %", "Il rend un Dock orbital dans votre zone de départ de l'orbite.", GuideAction.SelectBuilding, pad, Simulation.Ground);
        if (SystemsInfo.OwnBuilding(sim, player, pad, complete: true) != null)
            return step("Orbite perdue : lancez un Module de station au Pas de tir", $"Coût : {Texts.CostText(sim.UnitCost(player, module))}. Il rend un Dock orbital achevé.", GuideAction.SelectBuilding, pad, Simulation.Ground);
        if (SystemsInfo.OwnBuilding(sim, player, pad, complete: false) is { } site)
            return step($"Pas de tir en construction : {(int)(100 * SimBridge.ToFloat(site.BuildProgress) / sim.Content.Buildings[pad].BuildTicks)} %", "Ensuite : un Module de station pour revenir en orbite.", GuideAction.SelectBuilding, pad, Simulation.Ground);
        // Back from a Capsule, the headquarters is a bare site and the chain to the Pas de tir starts from the Base militaire.
        if (!sim.Entities.Any(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.IsComplete && sim.BuildingDef(e).IsHeadquarters)
            && sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters) is { } hq)
            return step($"Orbite perdue : achevez d'abord votre {sim.BuildingDef(hq).Name} ({(int)(100 * SimBridge.ToFloat(hq.BuildProgress) / sim.BuildingDef(hq).BuildTicks)} %)",
                "Vos ouvriers y déposent leurs récoltes. Ensuite, le chemin du retour en orbite : jusqu'au Pas de tir.", GuideAction.SelectBuilding, sim.BuildingDef(hq).Key, Simulation.Ground);
        var def = sim.Content.Buildings[pad];
        if (!sim.MeetsRequirements(player, def))
        {
            var chain = Chain(sim, pad);
            foreach (var key in chain)
            {
                if (key == pad || sim.HasCompletedBuilding(player, key)) continue;
                var link = sim.Content.Buildings[key];
                if (SystemsInfo.OwnBuilding(sim, player, key, complete: false) is { } rising)
                    return step($"{link.Name} en construction : {(int)(100 * SimBridge.ToFloat(rising.BuildProgress) / link.BuildTicks)} %", "Des ouvriers en plus le finissent plus vite.", GuideAction.SelectBuilding, key, Simulation.Ground);
                var rest = chain.SkipWhile(k => k != key).Skip(1).Select(k => sim.Content.Buildings[k].Name);
                return step($"Orbite perdue : reconstruisez : {link.Name}", $"Ensuite : {string.Join(", puis ", rest)}, d'où part le Module de station. Coût : {Texts.CostText(sim.BuildingCost(player, link))}.", GuideAction.Build, key, Simulation.Ground);
            }
        }
        return step("Orbite perdue : construisez un Pas de tir", $"Il lance le Module de station qui rend un Dock orbital. Coût : {Texts.CostText(sim.BuildingCost(player, def))}.", GuideAction.Build, pad, Simulation.Ground);
    }

    private static GuideStep BackToEarth(Simulation sim, int player, int orbit, MapStep step)
    {
        var capsule = sim.Content.Units[GameContent.ReturnCapsuleKey];
        if (Training(sim, player, capsule.Index) is { } running)
            return step($"Capsule de retour en route : {running.Percent} %", "Elle pose un chantier de Centre de gouvernement et trois ouvriers sur Terre.", GuideAction.SelectBuilding, GameContent.OrbitalDockKey, orbit);
        return step("Terre perdue : lancez une Capsule de retour au Dock", $"Coût : {Texts.CostText(sim.UnitCost(player, capsule))}. Un chantier de Centre de gouvernement et trois ouvriers près de votre ancien départ.", GuideAction.SelectBuilding, GameContent.OrbitalDockKey, orbit);
    }

    private static GuideStep InOrbit(Simulation sim, int player, int orbit, MapStep step)
    {
        // The victory comes first once it is affordable: the Cargos idle in orbit are the ones the click sends.
        if (StartPetal(sim, player, orbit, step) is { Action: GuideAction.Build, Key: GameContent.PetalKey } build) return build;
        var own = sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == orbit && e.Kind == EntityKind.Unit).ToList();
        int idle = own.Count(e => sim.UnitDef(e).CanGather && e.Order == OrderKind.Idle && e.OrderQueue.Count == 0);
        if (idle > 0)
            return step($"Mettez vos Cargos au travail ({idle} inactif{(idle > 1 ? "s" : "")})", "Les astéroïdes donnent la masse orbitale, les astéroïdes métalliques vers le globe des matériaux avancés, le régolithe de la Lune de l'Hélium-3 : sélectionnez-les, puis clic droit dessus. Tout revient au Dock orbital.", GuideAction.None, null, orbit);
        if (HousingStep(sim, player, orbit, GameContent.OrbitalHabitatKey, step) is { } housing) return housing;
        if (!own.Any(e => Match.MatchStats.IsMilitary(sim.UnitDef(e))))
            return step("Formez une flotte au Dock orbital", "Chasseurs rapides contre les Cargos, Frégates blindées à longue portée.", GuideAction.SelectBuilding, GameContent.OrbitalDockKey, orbit);
        bool massShort = sim.PetalBlocker(player) == null
            && sim.BuildingCost(player, sim.Content.Buildings[GameContent.PetalKey]).OrbitalMass > sim.Players[player].OrbitalMass.ToIntFloor();
        return (massShort ? SupplyStep(sim, player, GameContent.OrbitSupplyKey, sim.Content.Rules.SpaceportKey, Simulation.Ground, step) : null)
            ?? StartPetal(sim, player, orbit, step) ?? EliminationStep(sim, player, step, orbit);
    }

    /// <summary>The map's population is full: an Habitat there (lot E2), before any other purchase.</summary>
    private static GuideStep? HousingStep(Simulation sim, int player, int map, string key, MapStep step)
    {
        var eco = sim.Players[player].EconomyIn(map);
        if (!sim.Content.Buildings.Contains(key) || eco.PopUsed < eco.PopCap || eco.PopCap >= sim.Content.PopulationHardCap) return null;
        var def = sim.Content.Buildings[key];
        if (!sim.MeetsRequirements(player, def)) return null;
        var cost = sim.BuildingCost(player, def);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        return step($"Population pleine : bâtissez un {def.Name}", $"Il loge {def.PopProvided} de population sur cette carte. Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."),
            missing.Length > 0 ? GuideAction.None : GuideAction.Build, key, map);
    }

    /// <summary>
    /// Food piles up, the supply is affordable and none is under way: launch it (lot E2), the stock the Earth leaves
    /// unused turned into a worker and a stock where the player now builds.
    /// </summary>
    private static GuideStep? SupplyStep(Simulation sim, int player, string key, string from, int fromMap, MapStep step)
    {
        if (!sim.Content.Units.Contains(key)) return null;
        var supply = sim.Content.Units[key];
        var price = sim.UnitCost(player, supply);
        var me = sim.Players[player];
        if (sim.DeliveryBlocker(player, supply) != null || !me.CanAfford(price) || me.Food < Kardashev.Sim.Math.Fix.FromInt(2 * price.Food)
            || Training(sim, player, supply.Index) != null || SystemsInfo.OwnBuilding(sim, player, from, complete: true) == null) return null;
        return step($"Envoyez un {supply.Name}", $"{Texts.BlurbOf(sim.Content, key)} Coût : {Texts.CostText(price)}. Votre Nourriture en trop sert enfin.",
            GuideAction.SelectBuilding, from, fromMap);
    }

    private static GuideStep OnEarth(Simulation sim, int player, int orbit, MapStep step) =>
        StartPetal(sim, player, orbit, step) ?? EliminationStep(sim, player, step, orbit, toOrbit: true);

    /// <summary>The rule of the ages beyond the first: an opponent is out only once it has lost every map it holds.</summary>
    private static GuideStep EliminationStep(Simulation sim, int player, MapStep step, int orbit, bool toOrbit = false)
    {
        var foe = sim.Players.FirstOrDefault(f => !f.Defeated && sim.AreEnemies(player, f.Index));
        string hint = toOrbit ? $" Votre orbite : onglet « {sim.Theatres[orbit].Def.Name} » ou F6." : "";
        if (foe == null) return step("Tenez vos cartes", "Aucun adversaire debout." + hint, toOrbit ? GuideAction.ShowMap : GuideAction.None, null, orbit);
        var maps = sim.Theatres.Where(t => foe.InTheatre(t.Index)).ToList();
        string name = Texts.PlayerName(sim, foe.Index, player);
        var anchorNames = maps.Select(t => sim.Content.Buildings.Contains(t.Def.AnchorBuilding) ? sim.Content.Buildings[t.Def.AnchorBuilding].Name : t.Def.Name).ToList();
        string anchors = anchorNames.Count > 1 ? $"{string.Join(", ", anchorNames.Take(anchorNames.Count - 1))} et {anchorNames[^1]}" : string.Concat(anchorNames);
        return step($"Éliminez {name} sur chacune de ses cartes", $"{name} tient : {string.Join(", ", maps.Select(t => t.Def.Name))}. À détruire : {anchors}.{hint}",
            toOrbit ? GuideAction.ShowMap : GuideAction.None, null, orbit);
    }

    // The solar system (age 3) ---------------------------------------------------------------------------

    /// <summary>
    /// The system's buildings after the first Segment, in the order of the design (section 4): the Compute substrate, the
    /// Stellar yard, the Scoop station; a key the content does not have is skipped. The Grand Faisceau comes after the
    /// Segments of every slot (<see cref="GreatBeamStep"/>).
    /// </summary>
    public static readonly (string Key, string Why)[] SystemChain =
    [
        (GameContent.ComputeSubstrateKey, "Il change le Flux en Calcul, dans le système même."),
        (GameContent.StellarYardKey, "Il construit la flotte du système."),
        (GameContent.ScoopStationKey, "Elle reçoit l'Hélium-3 que les Essaims écopent autour des géantes gazeuses."),
    ];

    /// <summary>
    /// The system's chain (plan-technique-age3.md, section 6): a Construction swarm when none is left, a first Segment,
    /// the idle Swarms put to work, the system's buildings, then a Segment on each of our slots, then the elimination
    /// reminder. Shown on every map once the system is held; from another map, a click shows the system.
    /// </summary>
    private static GuideStep InSystem(Simulation sim, int player, int solar, int shown, MapStep step)
    {
        MapStep there = (text, detail, action, key, _) =>
            step(text, detail, action == GuideAction.None && shown != solar ? GuideAction.ShowMap : action, key, solar);
        var own = sim.Entities.Where(e => e.Alive && e.Owner == player && e.Theatre == solar).ToList();
        var swarms = own.Where(e => e.Kind == EntityKind.Unit && sim.UnitDef(e).CanGather).ToList();
        if (swarms.Count == 0) return SwarmStep(sim, player, there);
        int segmentDef = sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey);
        int standing = own.Count(e => e.Kind == EntityKind.Building && e.DefIndex == segmentDef && e.IsComplete);
        int rising = own.Count(e => e.Kind == EntityKind.Building && e.DefIndex == segmentDef && !e.IsComplete);
        if (standing + rising == 0) return ExploreStep(sim, player, solar, own, there) ?? SegmentStep(sim, player, standing, first: true, there);

        int idle = swarms.Count(e => e.Order == OrderKind.Idle && e.OrderQueue.Count == 0);
        if (idle > 0)
            return there($"Mettez vos Essaims au travail ({idle} inactif{(idle > 1 ? "s" : "")})",
                "La ceinture et les planètes rocheuses donnent des matériaux avancés, les géantes gazeuses de l'Hélium-3 : sélectionnez-les, puis clic droit dessus. Ils rapportent à la Forge stellaire.");

        foreach (var (key, why) in SystemChain)
        {
            if (!sim.Content.Buildings.Contains(key) || SystemsInfo.OwnBuilding(sim, player, key, complete: false) != null) continue;
            var def = sim.Content.Buildings[key];
            if (!sim.MeetsRequirements(player, def)) continue;
            var cost = sim.BuildingCost(player, def);
            string missing = SystemsInfo.Missing(sim.Players[player], cost);
            return there($"Construisez : {def.Name}", $"{why} Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.Build, key);
        }

        if (HousingStep(sim, player, solar, GameContent.SolarHabitatKey, there) is { } housing) return housing;
        if (FleetStep(sim, player, own, there) is { } fleet) return fleet;
        if (standing + rising < sim.Content.GreatBeamSegments) return FoundryStep(sim, player, there) ?? SegmentStep(sim, player, standing, first: false, there);
        return GreatBeamStep(sim, player, standing, there) ?? EliminationStep(sim, player, there, solar);
    }

    /// <summary>
    /// A Grand Faisceau under way comes before the rest, on every map: an enemy's countdown to stop (in the system, or by
    /// taking one of its maps), ours to defend, our site to finish.
    /// </summary>
    private static GuideStep? RunningGreatBeam(Simulation sim, int player, int solar, int orbit, MapStep step)
    {
        var me = sim.Players[player];
        var foe = sim.Players.Where(f => !f.Defeated && f.GreatBeamActive && sim.AreEnemies(player, f.Index)).OrderBy(f => sim.GreatBeamTicksRemaining(f.Index)).FirstOrDefault();
        if (foe != null)
        {
            string name = Texts.PlayerName(sim, foe.Index, player);
            string clock = SystemsInfo.Clock(sim.GreatBeamTicksRemaining(foe.Index));
            if (sim.GreatBeamWaiting(foe.Index))
            {
                string wait = SystemsInfo.Clock(sim.GreatBeamWaitLeft(foe.Index));
                return me.ArrivedAt(solar) >= 0
                    ? step($"Grand Faisceau de {name} : décompte dans {wait}", "Il ne compte pas encore : bâtissez une flotte et détruisez-le dans le disque de captage avant.", GuideAction.ShowMap, null, solar)
                    : step($"Grand Faisceau de {name} : décompte dans {wait} au plus", $"Son décompte démarrera {SystemsInfo.Duration(sim.Content.GreatBeamGraceTicks)} après votre arrivée dans le système : achevez votre Premier Pétale.", GuideAction.ShowMap, null, orbit);
            }
            if (sim.GreatBeamSuspended(foe.Index))
                return step($"Grand Faisceau de {name} arrêté à {clock}", "Son décompte attend tant qu'il ne tient pas toutes ses cartes : gardez-lui cette carte, et détruisez le Grand Faisceau dans le système solaire.",
                    GuideAction.ShowMap, null, me.InTheatre(solar) ? solar : orbit);
            return me.InTheatre(solar)
                ? step($"Détruisez le Grand Faisceau de {name} : {clock}", $"{BeamEnd(sim, name)} Il est dans le disque de captage ; prendre à {name} sa Terre ou son orbite l'arrête aussi.", GuideAction.ShowMap, null, solar)
                : step($"Arrêtez le Grand Faisceau de {name} : {clock}", $"{BeamEnd(sim, name)} Sans accès au système, prenez-lui l'orbite ou la Terre : son décompte s'arrête tant qu'il ne les tient pas.", GuideAction.ShowMap, null, orbit);
        }
        if (me.GreatBeamActive && sim.GreatBeamWaiting(player))
            return step($"Défendez votre Grand Faisceau : décompte dans {SystemsInfo.Clock(sim.GreatBeamWaitLeft(player))}",
                $"Il attend que {AwaitedRivals(sim, player)} soit dans le système depuis {SystemsInfo.Duration(sim.Content.GreatBeamGraceTicks)} ({SystemsInfo.Duration(sim.Content.GreatBeamRivalWaitTicks)} au plus). Gardez une flotte dans le disque.",
                GuideAction.SelectBuilding, GameContent.GreatBeamKey, solar);
        if (me.GreatBeamActive)
            return sim.GreatBeamSuspended(player)
                ? step($"Grand Faisceau arrêté à {SystemsInfo.Clock(sim.GreatBeamTicksRemaining(player))}", "Reprenez la carte perdue (Module de station, Capsule, Graine ou Navette) : le décompte repart où il en était.", GuideAction.None, null, solar)
                : step($"Défendez votre Grand Faisceau : {SystemsInfo.Clock(sim.GreatBeamTicksRemaining(player))} avant {(sim.GreatBeamOpensGalaxy ? "le bras galactique" : "la victoire")}",
                    "Détruit, il perd tout son décompte ; une carte perdue l'arrête. Gardez une flotte dans le disque et vos trois ancres debout.", GuideAction.SelectBuilding, GameContent.GreatBeamKey, solar);
        if (sim.FindGreatBeam(player) is { IsComplete: false } site)
            return step($"Grand Faisceau en construction : {(int)(100 * SimBridge.ToFloat(site.BuildProgress) / sim.Content.Buildings[GameContent.GreatBeamKey].BuildTicks)} %",
                "Des Essaims en plus le finissent plus vite. Achevé, il attend les adversaires puis lance un décompte que chacun voit.", GuideAction.SelectBuilding, GameContent.GreatBeamKey, solar);
        return null;
    }

    /// <summary>What the end of an enemy's countdown does: it wins at age 3, it opens the galaxy to that enemy at age 4.</summary>
    private static string BeamEnd(Simulation sim, string name) =>
        sim.GreatBeamOpensGalaxy ? $"À la fin du décompte, {name} entre dans le bras galactique." : $"À la fin du décompte, {name} gagne la partie.";

    /// <summary>"Chine", "Chine et Inde": the enemies a complete Grand Faisceau of the player still waits for (lot 0).</summary>
    private static string AwaitedRivals(Simulation sim, int player)
    {
        var names = sim.GreatBeamAwaitedRivals(player).Select(o => Texts.PlayerName(sim, o.Index, player)).ToList();
        return names.Count <= 1 ? $"l'adversaire ({names.FirstOrDefault()})" : $"les adversaires ({string.Join(", ", names.Take(names.Count - 1))} et {names[^1]})";
    }

    /// <summary>Every slot holds a Segment: the Grand Faisceau, or what it still waits for.</summary>
    private static GuideStep? GreatBeamStep(Simulation sim, int player, int standing, MapStep step)
    {
        if (!sim.Content.Buildings.Contains(GameContent.GreatBeamKey)) return null;
        var def = sim.Content.Buildings[GameContent.GreatBeamKey];
        if (sim.GreatBeamRequirement(player) is { } segments)
            return step($"Achevez vos Segments : {standing}/{sim.Content.GreatBeamSegments}", $"{segments} pour poser le Grand Faisceau, {(sim.GreatBeamOpensGalaxy ? "la porte du bras galactique" : "la victoire de l'âge 3")}.", GuideAction.None);
        if (sim.GreatBeamBlocker(player) != null) return null;
        var cost = sim.BuildingCost(player, def);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        string path = sim.GreatBeamPathFor(player) == GreatBeamPath.Arche ? "Voie de l'Arche" : $"Voie de la Conquête (+{sim.Content.GreatBeamConquestPercent - 100} %)";
        string countdown = SystemsInfo.Duration(sim.Content.GreatBeamCountdownTicks);
        return missing.Length > 0
            ? step("Réunissez le coût du Grand Faisceau", $"{path} : {Texts.CostText(cost)}. Encore {missing.Replace("il manque ", "")}.", GuideAction.None)
            : step("Bâtissez le Grand Faisceau", $"Vos Essaims le bâtissent où vous le posez dans le disque de captage ; achevé et les adversaires installés, il {(sim.GreatBeamOpensGalaxy ? "ouvre le bras galactique" : "donne la victoire")} après {countdown} de décompte, si vous tenez toutes vos cartes. {path} : {Texts.CostText(cost)}.",
                GuideAction.Build, GameContent.GreatBeamKey);
    }

    /// <summary>A Chantier stellaire standing and no warship in the system yet: the Voiles come for the Segments (design, section 5).</summary>
    private static GuideStep? FleetStep(Simulation sim, int player, List<Entity> own, MapStep step)
    {
        if (!sim.Content.Buildings.Contains(GameContent.StellarYardKey) || SystemsInfo.OwnBuilding(sim, player, GameContent.StellarYardKey, complete: true) == null) return null;
        if (own.Any(e => e.Kind == EntityKind.Unit && Match.MatchStats.IsMilitary(sim.UnitDef(e)))) return null;
        return step("Formez une flotte au Chantier stellaire",
            "Quelques Corvettes dans le disque de captage arrêtent les Voiles qui viennent raser vos Segments ; Frégates et Nuées tiennent la ligne, le Remorqueur abat les Forges.",
            GuideAction.SelectBuilding, GameContent.StellarYardKey);
    }

    /// <summary>No Construction swarm left in the system: the Forge trains one, paid without Flux (design, section 2.2).</summary>
    private static GuideStep SwarmStep(Simulation sim, int player, MapStep step)
    {
        var swarm = sim.Content.Units[GameContent.ConstructionSwarmKey];
        if (Training(sim, player, swarm.Index) is { } running)
            return step($"Essaim de construction en formation : {running.Percent} %", "Il récolte et bâtit les Segments.", GuideAction.SelectBuilding, GameContent.StellarForgeKey);
        string missing = SystemsInfo.Missing(sim.Players[player], sim.UnitCost(player, swarm));
        return step("Formez un Essaim de construction à la Forge stellaire",
            $"Il bâtit les Segments et récolte la ceinture. Coût : {Texts.CostText(sim.UnitCost(player, swarm))}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.SelectBuilding, GameContent.StellarForgeKey);
    }

    /// <summary>
    /// No tile of the capture disk where a Segment could stand is explored yet: the client refuses a building in the black,
    /// so the guide sends a scout toward the Sun first (lot E2).
    /// </summary>
    private static GuideStep? ExploreStep(Simulation sim, int player, int solar, List<Entity> own, MapStep step)
    {
        if (DiskExplored(sim, player, solar)) return null;
        var probe = sim.Content.Units.Contains(GameContent.SolarProbeKey) ? sim.Content.Units[GameContent.SolarProbeKey] : null;
        bool scouting = probe != null && own.Any(e => e.Kind == EntityKind.Unit && e.DefIndex == probe.Index);
        const string why = "Aucune place libre du disque de captage, autour du Soleil, n'est encore explorée : on ne bâtit que là où l'on a vu.";
        return scouting || probe == null
            ? step("Explorez le disque de captage", $"{why} Sélectionnez votre Sonde solaire ou un Essaim, puis clic droit vers le Soleil.", GuideAction.None)
            : step("Explorez le disque de captage : formez une Sonde solaire", $"{why} La Forge stellaire forme la Sonde (touche {CommandGrid.Label(CommandGrid.SlotOf[GameContent.SolarProbeKey])}), rapide et presque gratuite ; un Essaim envoyé vers le Soleil le fait aussi.",
                GuideAction.SelectBuilding, GameContent.StellarForgeKey);
    }

    /// <summary>Some spot of the capture disk where this player may raise a Segment is explored, both corners of its footprint.</summary>
    private static bool DiskExplored(Simulation sim, int player, int solar)
    {
        var t = sim.Theatres[solar];
        if (t.Solar is not { } disk) return true;
        int def = sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey), size = sim.Content.Buildings[def].Size, r = disk.CaptureOuter;
        for (int y = t.Hub.Y - r; y <= t.Hub.Y + r; y++)
            for (int x = t.Hub.X - r; x <= t.Hub.X + r; x++)
                if (_explored(solar, x, y) && _explored(solar, x + size - 1, y + size - 1) && sim.CanBuildAt(player, solar, def, x, y)) return true;
        return false;
    }

    /// <summary>
    /// Segments wait for Advanced materials while Flux piles up unused, and no Fonderie solaire stands: one turns the Flux
    /// into what the Segments lack (decision 75, lot E2).
    /// </summary>
    private static GuideStep? FoundryStep(Simulation sim, int player, MapStep step)
    {
        const int spareFlux = 1500;
        var me = sim.Players[player];
        int segment = sim.BuildingCost(player, sim.Content.Buildings[GameContent.SwarmSegmentKey]).AdvancedMaterials;
        if (!sim.Content.Buildings.Contains(GameContent.SolarFoundryKey) || me.Flux < Kardashev.Sim.Math.Fix.FromInt(spareFlux) || me.AdvancedMaterials >= Kardashev.Sim.Math.Fix.FromInt(segment)
            || SystemsInfo.OwnBuilding(sim, player, GameContent.SolarFoundryKey, complete: false) != null) return null;
        var def = sim.Content.Buildings[GameContent.SolarFoundryKey];
        var cost = sim.BuildingCost(player, def);
        if (!sim.Players[player].CanAfford(cost)) return null;
        return step($"Construisez : {def.Name}", $"Plus de {spareFlux} Flux dorment : elle en change {def.ConsumesPerMinute.Flux} par minute en {def.ProducesPerMinute.AdvancedMaterials} matériaux avancés. Coût : {Texts.CostText(cost)}.", GuideAction.Build, GameContent.SolarFoundryKey);
    }

    /// <summary>A Segment to put on one of our slots of the ring: the source of the Flux and of the Sun's share.</summary>
    private static GuideStep SegmentStep(Simulation sim, int player, int standing, bool first, MapStep step)
    {
        var def = sim.Content.Buildings[GameContent.SwarmSegmentKey];
        var cost = sim.BuildingCost(player, def);
        string missing = SystemsInfo.Missing(sim.Players[player], cost);
        string text = first ? "Posez un Segment d'essaim dans le disque de captage" : $"Posez un autre Segment d'essaim : {standing * SystemsInfo.SunPercentPerSegment} % du Soleil capté";
        string why = $"Un Essaim de construction le bâtit où vous voulez dans le disque de captage : jusqu'à +{def.FluxPerMinute * sim.Content.SegmentNearYieldPercent / 100} Flux par minute près du Soleil, {def.FluxPerMinute * sim.Content.SegmentFarYieldPercent / 100} au bord, et {SystemsInfo.SunPercentPerSegment} % du Soleil capté" + (sim.Players[player].GreatBeamDone ? "." : $" ; {sim.Content.GreatBeamSegments} ouvrent le Grand Faisceau.");
        return step(text, $"{why} Coût : {Texts.CostText(cost)}" + (missing.Length > 0 ? $" ({missing})." : "."), GuideAction.Build, GameContent.SwarmSegmentKey);
    }

    /// <summary>The orbit lost, the system held: a Return shuttle from the Forge, five minutes of a lone Forge's Flux.</summary>
    private static GuideStep ShuttleBack(Simulation sim, int player, int solar, MapStep step)
    {
        var shuttle = sim.Content.Units[GameContent.ReturnShuttleKey];
        if (Training(sim, player, shuttle.Index) is { } running)
            return step($"Navette de retour en route : {running.Percent} %", "Elle rend un Dock orbital dans votre zone de départ de l'orbite.", GuideAction.SelectBuilding, GameContent.StellarForgeKey, solar);
        string missing = SystemsInfo.Missing(sim.Players[player], sim.UnitCost(player, shuttle));
        string or = sim.Players[player].InTheatre(Simulation.Ground) ? " Un Module de station, au Pas de tir sur Terre, le fait aussi." : " La Terre se reprend ensuite depuis l'orbite.";
        return step("Orbite perdue : produisez une Navette de retour à la Forge stellaire",
            $"Coût : {Texts.CostText(sim.UnitCost(player, shuttle))}" + (missing.Length > 0 ? $" ({missing})" : "") + $". Elle rend un Dock orbital achevé.{or}", GuideAction.SelectBuilding, GameContent.StellarForgeKey, solar);
    }

    /// <summary>The system lost, the orbit held: a Swarm seed from the Dock.</summary>
    private static GuideStep SeedBack(Simulation sim, int player, int orbit, MapStep step)
    {
        var seed = sim.Content.Units[GameContent.SwarmSeedKey];
        if (Training(sim, player, seed.Index) is { } running)
            return step($"Graine d'essaim en route : {running.Percent} %", "Elle rend une Forge stellaire, deux Essaims de construction et un stock dans votre secteur du système.", GuideAction.SelectBuilding, GameContent.OrbitalDockKey, orbit);
        string missing = SystemsInfo.Missing(sim.Players[player], sim.UnitCost(player, seed));
        return step("Système perdu : produisez une Graine d'essaim au Dock orbital",
            $"Coût : {Texts.CostText(sim.UnitCost(player, seed))}" + (missing.Length > 0 ? $" ({missing})" : "") + ". Elle rend une Forge stellaire et deux Essaims de construction dans votre secteur.", GuideAction.SelectBuilding, GameContent.OrbitalDockKey, orbit);
    }

    /// <summary>The first building of the player producing this unit, and how far along the unit is.</summary>
    private static (Entity Building, int Percent)? Training(Simulation sim, int player, int unitDef)
    {
        foreach (var e in sim.Entities)
        {
            if (!e.Alive || e.Owner != player || e.Kind != EntityKind.Building || !e.ProductionQueue.Contains(unitDef)) continue;
            int pct = e.ProductionQueue[0] == unitDef ? (int)(100 * SimBridge.ToFloat(e.ProductionProgress) / sim.Content.Units[unitDef].TrainTicks) : 0;
            return (e, pct);
        }
        return null;
    }
}
