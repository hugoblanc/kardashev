using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>What clicking the objective does: start building, select the building to use, or open the Government panel.</summary>
public enum GuideAction { None, Build, SelectBuilding, OpenGovernment }

/// <param name="Key">Building to build or select (content key), for Build and SelectBuilding.</param>
/// <param name="Done">Prerequisites of the Planetary project already met, out of <see cref="Total"/>.</param>
public sealed record GuideStep(string Text, string Detail, GuideAction Action, string? Key, int Done, int Total);

/// <summary>
/// The "Prochaine étape" objective: the next thing to do toward the Planetary project, computed from the real state.
/// Each prerequisite is either met, actionable now, waiting (under way: a construction, a research, the genius
/// gauge) or blocked by an earlier one. The first actionable step wins, so the player always has something to do;
/// when everything is under way, the guide says what it is waiting for.
/// </summary>
public static class ProgressionGuide
{
    private enum State { Done, Actionable, Waiting, Blocked }

    private sealed record Item(State State, GuideStep? Step);

    public static GuideStep? Next(Simulation sim, int player)
    {
        var p = sim.Players[player];
        if (sim.IsOver || p.Defeated) return null;
        var checklist = SystemsInfo.PlanetaryChecklist(sim, player);
        int done = checklist.Count(r => r.Done), total = checklist.Count;
        GuideStep Step(string text, string detail, GuideAction action = GuideAction.None, string? key = null) => new(text, detail, action, key, done, total);

        if (p.PlanetaryActive)
            return Step($"Défendez votre Centre spatial : {SystemsInfo.Clock(sim.PlanetaryTicksRemaining(player))} avant la victoire",
                        "L'adversaire est averti et peut détruire le Centre spatial pour annuler le projet.", GuideAction.SelectBuilding, sim.Content.Rules.SpaceportKey);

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
        if (p.GeniusHosted) return new(State.Done, null);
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
        string boost = sim.GeniusAccelerated(player) ? "Émergence doublée." : $"Doublée si vous parvenez à {SystemsInfo.GeniusCondition(genius.Accelerator)}.";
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
}
