using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>One prerequisite of the Planetary project, as the player sees it.</summary>
/// <param name="Short">A few words, for the one-line checklist of the spaceport panel.</param>
public readonly record struct Requirement(string Label, string Short, bool Done, string Progress);

/// <summary>
/// Read-only views of the age 1 systems for the HUD: research state, planetary checklist, cohesion sources.
/// Only ever about the local player, except what the rules make public (a running Planetary project).
/// </summary>
public static class SystemsInfo
{
    public static string TagText(EthicsTag tag) => tag switch
    {
        EthicsTag.Virtuous => "Vertueux",
        EthicsTag.Predatory => "Prédateur",
        _ => "Neutre",
    };

    public static Color TagColor(EthicsTag tag) => tag switch
    {
        EthicsTag.Virtuous => UiTheme.Good,
        EthicsTag.Predatory => UiTheme.Warning,
        _ => UiTheme.TextDim,
    };

    /// <summary>Building whose model stands for a technology in the HUD.</summary>
    public static string IconKey(TechDef tech) => tech.IsUpgrade ? tech.Building : tech.Key switch
    {
        "solar_learning" or "saudi_diversification" => "solar",
        "fracking" => "thermal",
        "pioneer_front" => "forest",
        "northern_sea_route" or "regulatory_easing" => "business",
        "agroecology" or "fertilizers" => "farm",
        "fusion" => "fusion",
        "firebreaks" => "forest",
        "foundations" => "housing",
        _ => "spaceport",
    };

    public static string Seconds(int ticks) => $"{(ticks + Simulation.TicksPerSecond - 1) / Simulation.TicksPerSecond} s";

    /// <summary>"3 minutes" or "45 s": a rule duration in words.</summary>
    public static string Duration(int ticks)
    {
        int s = (ticks + Simulation.TicksPerSecond - 1) / Simulation.TicksPerSecond;
        return s % 60 == 0 ? $"{s / 60} minute{(s >= 120 ? "s" : "")}" : $"{s} s";
    }

    /// <summary>The Kardashev index the Planetary project asks for, from its megawatts.</summary>
    public static string RequiredIndex(Simulation sim) =>
        Texts.Number(SimBridge.ToFloat(Sim.Math.KardashevScale.Index(sim.Content.Rules.RequiredMegawatts)), "0.00");

    public static string Clock(int ticks)
    {
        int s = (ticks + Simulation.TicksPerSecond - 1) / Simulation.TicksPerSecond;
        return $"{s / 60}:{s % 60:00}";
    }

    public static string Kardashev(Simulation sim, int player) => Texts.Number(SimBridge.ToFloat(sim.KardashevIndex(player)), "0.00");

    /// <summary>A match beyond age 1: the Planetary project opens the orbit instead of winning (lot 4).</summary>
    public static bool ProjectOpensOrbit(Simulation sim) => sim.Setup.MaxAge > MatchSetup.FirstAge;

    /// <summary>A match of age 3: the First Petal opens the solar system instead of winning (lot 4 of plan-technique-age3.md).</summary>
    public static bool HasSolarSystem(Simulation sim) => sim.TheatreIndex(GameContent.SolarTheatre) >= 0;

    /// <summary>Each standing Swarm segment captures this share of the Sun (design-age3-stellaire.md, section 3.2).</summary>
    public const int SunPercentPerSegment = 1;

    /// <summary>Standing Swarm segments of one player: its share of the Sun, never a total of every player (which passes 100 %).</summary>
    public static int Segments(Simulation sim, int player)
    {
        if (!sim.Content.Buildings.Contains(GameContent.SwarmSegmentKey)) return 0;
        int def = sim.Content.Buildings.IndexOf(GameContent.SwarmSegmentKey), n = 0;
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def && e.IsComplete) n++;
        return n;
    }

    /// <summary>What the Planetary project brings in this match: "la victoire" or "l'ouverture de l'orbite".</summary>
    public static string ProjectGoal(Simulation sim) => ProjectOpensOrbit(sim) ? "l'ouverture de l'orbite" : "la victoire";

    /// <summary>The launch button's counter: launches toward the project, then Earth sectors shown from orbit.</summary>
    public static string LaunchBadge(Simulation sim, int player)
    {
        var next = sim.NextLaunchOutcome(player);
        return $"{System.Math.Min(next.Done, next.Total)}/{next.Total}";
    }

    /// <summary>
    /// What the next launch brings, for the launch button's tooltip: the launches already queued at the Spaceports count,
    /// so a player who queues many is told when the next one becomes useless.
    /// </summary>
    public static string NextLaunchText(Simulation sim, int player)
    {
        var next = sim.NextLaunchOutcome(player);
        int queued = QueuedCount(sim, player, sim.Content.Techs.All.First(t => t.IsLaunch).Index);
        int after = next.Done + queued;
        string waiting = queued > 0 ? $" ({queued} en file)" : "";
        string project = $"Satellites lancés : {System.Math.Min(next.Done, next.Total)}/{next.Total} requis pour le Projet planétaire{waiting}.\n";
        string sectors = $"Secteurs de la Terre révélés depuis l'orbite : {System.Math.Min(next.Done, next.Total)}/{next.Total}{waiting}.\n";
        return next.Outcome switch
        {
            LaunchOutcome.TowardProject when after < next.Total => project + $"Prochain lancement : {after + 1}/{next.Total} pour le Projet planétaire.",
            LaunchOutcome.TowardProject or LaunchOutcome.ProjectLaunchesDone => project + (ProjectOpensOrbit(sim)
                ? "Un lancement de plus ne sert à rien avant l'ouverture de l'orbite ;\nensuite, chacun y pose une Constellation qui révèle un secteur de la Terre."
                : "Un lancement de plus ne sert à rien."),
            LaunchOutcome.RevealsSector when after < next.Total => sectors + $"Prochain lancement : une Constellation près de votre Dock orbital,\nqui révèle un nouveau secteur de la Terre ({after + 1}/{next.Total}).",
            LaunchOutcome.RevealsSector => sectors + "Les lancements en file révèlent déjà toute la Terre : un de plus ne sert à rien.",
            LaunchOutcome.EarthAllShown => sectors + "Toute la Terre est déjà visible : ce lancement ne sert à rien.",
            _ => "Plus de Dock orbital : ce lancement ne pose rien en orbite. Reprenez l'orbite d'abord.",
        };
    }

    public static int Cohesion(PlayerState p) => p.Cohesion.ToIntFloor();
    public static int CohesionTarget(PlayerState p) => p.CohesionTarget.ToIntFloor();

    /// <summary>What is missing to pay <paramref name="cost"/>, or "" when affordable.</summary>
    public static string Missing(PlayerState p, Cost cost)
    {
        var parts = new List<string>();
        foreach (var k in Cost.Kinds)
            if (cost[k] - p.Get(k).ToIntFloor() is > 0 and var lacking) parts.Add($"{Texts.Count(lacking)} {StockStyle.Lower(k)}");
        return parts.Count == 0 ? "" : "il manque " + string.Join(", ", parts);
    }

    /// <summary>The refusal of a purchase the player cannot pay, naming what is missing; null when affordable.</summary>
    public static string? Unaffordable(PlayerState p, Cost cost) =>
        !p.CanAfford(cost) && Missing(p, cost) is { Length: > 0 } missing ? $"Ressources insuffisantes : {missing}" : null;

    /// <summary>The Earth building an age 2 stock comes from, in a sentence; null for the stocks gathered or of the system.</summary>
    public static string? EarthSource(ResourceKind kind) => kind switch
    {
        ResourceKind.Compute => "le calcul vient des Centres de données, bâtis sur Terre par vos ouvriers",
        ResourceKind.AdvancedMaterials => "les matériaux avancés viennent des Nanofabriques, bâties sur Terre par vos ouvriers",
        ResourceKind.OrbitalMass => "la masse orbitale vient des astéroïdes de l'orbite, que récoltent les Cargos, ou de la Terre par le Ravitaillement orbital et le Pas de tir",
        _ => null,
    };

    /// <summary>Technologies and launches queued in the player's buildings, in queue order.</summary>
    public static int QueuedCount(Simulation sim, int player, int tech) =>
        sim.Entities.Where(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building).Sum(e => e.ResearchQueue.Count(t => t == tech));

    /// <summary>The own building researching <paramref name="tech"/> first in its queue, with its progress 0..1.</summary>
    public static (Entity Building, float Progress)? Researching(Simulation sim, int player, int tech)
    {
        foreach (var e in sim.Entities)
            if (e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.ResearchQueue.Count > 0 && e.ResearchQueue[0] == tech)
                return (e, Mathf.Clamp(SimBridge.ToFloat(e.ResearchProgress) / sim.Content.Techs[tech].ResearchTicks, 0f, 1f));
        return null;
    }

    public static Entity? OwnBuilding(Simulation sim, int player, string key, bool complete)
    {
        int def = sim.Content.Buildings.IndexOf(key);
        return sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.DefIndex == def && (!complete || e.IsComplete));
    }

    /// <summary>The five prerequisites of the Planetary project, in the order the simulation checks them.</summary>
    public static List<Requirement> PlanetaryChecklist(Simulation sim, int player)
    {
        var p = sim.Players[player];
        var rules = sim.Content.Rules;
        var tech = sim.Content.Techs[rules.RequiredTech];
        var genius = sim.GeniusOf(player);
        int gauge = p.GeniusGauge.ToIntFloor();
        return
        [
            new(sim.Content.Buildings[rules.SpaceportKey].Name, sim.Content.Buildings[rules.SpaceportKey].Name, sim.HasCompletedBuilding(player, rules.SpaceportKey), ""),
            new(tech.Name, tech.Name, p.HasTech(tech.Index), ""),
            sim.GeniusRefusedBy(player) != null
                ? new("Jauge d'émergence pleine (génie écarté)", "Génie", sim.GeniusRequirementMet(player), $"jauge {gauge}/{rules.GeniusGaugeMax}")
                : new(genius == null ? "Génie accueilli" : $"Génie accueilli ({genius.Name})", "Génie", p.GeniusHosted, p.GeniusHosted ? "" : $"jauge {gauge}/{rules.GeniusGaugeMax}"),
            new($"{rules.RequiredLaunches} lancements de satellites", "Lancements", p.Launches >= rules.RequiredLaunches, $"{System.Math.Min(p.Launches, rules.RequiredLaunches)}/{rules.RequiredLaunches}"),
            new($"{rules.RequiredMegawatts} MW (indice {RequiredIndex(sim)})", $"{rules.RequiredMegawatts} MW", p.EnergyProduced >= rules.RequiredMegawatts, $"{p.EnergyProduced}/{rules.RequiredMegawatts}"),
        ];
    }

    public static string PathName(PlanetaryPath path) => path == PlanetaryPath.Transition ? "Transition" : "Puissance";

    /// <summary>Where the cohesion target comes from: base, decrees, technologies, genius, climate.</summary>
    public static List<(string Source, int Points)> CohesionSources(Simulation sim, int player)
    {
        var p = sim.Players[player];
        var c = sim.Content;
        int decrees = 0, techs = 0, genius = 0, climate = 0, predatory = 0;
        int nation = p.NationIndex >= 0 ? Points(sim, c.Nations[p.NationIndex].Modifiers, 0) : 0;
        for (int d = 0; d < c.Decrees.Count; d++)
        {
            var option = c.Decrees[d].Options[p.DecreeOption(d)];
            decrees += Points(sim, option.Modifiers, p.DecreeChangedTick(d));
            if (option.Tag == EthicsTag.Predatory) predatory += Points(sim, option.Modifiers, p.DecreeChangedTick(d), penaltiesOnly: true);
        }
        for (int t = 0; t < c.Techs.Count; t++)
        {
            if (!p.HasTech(t)) continue;
            techs += Points(sim, c.Techs[t].Modifiers, p.TechResearchedTick(t));
            if (c.Techs[t].Tag == EthicsTag.Predatory) predatory += Points(sim, c.Techs[t].Modifiers, p.TechResearchedTick(t), penaltiesOnly: true);
        }
        if (sim.GeniusOf(player) is { } g && p.GeniusHosted)
        {
            genius += Points(sim, g.Modifiers, p.GeniusHostedTick);
            if (g.SignatureInService(p, sim.Content)) genius += Points(sim, g.SignatureModifiers, p.GeniusHostedTick);
        }
        for (int t = 0; t < sim.ClimateTier; t++) climate += Points(sim, c.ClimateTiers[t].Modifiers, 0);
        var list = new List<(string, int)> { ("Base", c.Rules.CohesionBase) };
        if (nation != 0) list.Add(("Nation", nation));
        if (decrees != 0) list.Add(("Décrets", decrees));
        if (techs != 0) list.Add(("Technologies", techs));
        if (genius != 0) list.Add(("Génie", genius));
        if (climate != 0) list.Add(("Climat", climate));
        // Stat.PredatoryCohesion, the same reckoning as Simulation.AddPredatoryCohesion.
        int extra = predatory * p.Modifier(Stat.PredatoryCohesion) / 100;
        if (extra != 0) list.Add(("Choix prédateurs", extra));
        return list;
    }

    /// <summary>Cohesion target points of a set of modifiers, with their drift since <paramref name="sinceTick"/> (same rule as the simulation).</summary>
    private static int Points(Simulation sim, Modifier[] modifiers, int sinceTick, bool penaltiesOnly = false)
    {
        int minutes = System.Math.Max(0, sim.Tick - sinceTick) / (60 * Simulation.TicksPerSecond);
        int sum = 0;
        foreach (var m in modifiers)
        {
            if (m.Stat != Stat.CohesionTarget) continue;
            int drift = m.PerMinute * minutes;
            drift = m.PerMinute < 0 ? System.Math.Max(drift, m.Cap) : System.Math.Min(drift, m.Cap);
            if (penaltiesOnly && (m.Value + drift >= 0 || m.Building != null || m.Unit != null)) continue;
            sum += m.Value + drift;
        }
        return sum;
    }

    /// <summary>What the current cohesion does, in one line.</summary>
    public static string CohesionEffect(Simulation sim, int player)
    {
        var r = sim.Content.Rules;
        int c = Cohesion(sim.Players[player]);
        if (c > r.CohesionBonusAbove) return $"Pays uni : production, recherche et collecte +{r.CohesionBonusPercent} %, défense près du Centre de gouvernement +{r.CohesionDefensePercent} %.";
        if (c < r.RiotsBelow) return "Émeutes : plus aucune unité produite, grèves et fuite des cerveaux.";
        if (c < r.StrikesBelow) return $"Grèves possibles et fuite des cerveaux (génie bloqué). Production, recherche et collecte -{r.CohesionMalusPercent} %.";
        if (c < r.CohesionMalusBelow) return $"Pays divisé : production, recherche et collecte -{r.CohesionMalusPercent} %.";
        return $"Aucun effet entre {r.CohesionMalusBelow} et {r.CohesionBonusAbove}. Au-dessus de {r.CohesionBonusAbove} : bonus de production et de défense.";
    }

    public static Color CohesionColor(Simulation sim, int value)
    {
        var r = sim.Content.Rules;
        return value > r.CohesionBonusAbove ? UiTheme.Good : value < r.StrikesBelow ? UiTheme.Warning : value < r.CohesionMalusBelow ? new Color(1f, 0.75f, 0.4f) : UiTheme.Text;
    }

    public static string GeniusCondition(GameContent content, GeniusDef g) => g.Accelerator switch
    {
        Sim.Content.GeniusCondition.HasSpaceport => "avoir un Centre spatial",
        Sim.Content.GeniusCondition.ThreeRenewableParks => "avoir 3 parcs solaires",
        Sim.Content.GeniusCondition.ThreeMines => "avoir 3 Mines achevées",
        Sim.Content.GeniusCondition.Workers => $"avoir {g.AcceleratorCount} ouvriers",
        Sim.Content.GeniusCondition.Buildings => $"avoir {Buildings(content, g)}",
        Sim.Content.GeniusCondition.ForestStanding => $"garder debout {g.AcceleratorCount} % des arbres présents au départ à {g.AcceleratorRadiusTiles} cases de votre Centre de gouvernement",
        _ => "aucune condition",
    };

    /// <summary>What <see cref="Sim.Content.GeniusCondition.Buildings"/> counts, with its number: « 2 × Complexe industriel ».</summary>
    private static string Buildings(GameContent content, GeniusDef g)
    {
        string what = g.AcceleratorBuilding is { } key ? content.Buildings[key].Name + " achevé" : g.AcceleratorSource switch
        {
            EnergySource.Fossil => "centrales thermiques achevées",
            EnergySource.Renewable => "centrales renouvelables achevées",
            EnergySource.Fusion => "centrales nucléaires ou à fusion achevées",
            _ => "bâtiments achevés",
        };
        return g.AcceleratorBuilding != null ? $"{g.AcceleratorCount} × {what}" : $"{g.AcceleratorCount} {what}";
    }

    /// <summary>Where the genius' signature stands, in a sentence, for a hosted genius (empty when it has none).</summary>
    public static string SignatureStatus(Simulation sim, int player, GeniusDef g)
    {
        var p = sim.Players[player];
        bool on = g.SignatureInService(p, sim.Content);
        if (g.SignatureLaunches > 0)
            return $"{RealWorldNames.ConstellationName} : {System.Math.Min(p.Launches, g.SignatureLaunches)}/{g.SignatureLaunches} lancements" + (on ? ", en service." : ".");
        if (g.SignatureAge > 0) return "Signature : " + (on ? "en service." : $"à l'âge {g.SignatureAge}.");
        if (g.SignatureWorkers > 0) return "Signature : " + (on ? "en service." : $"à {g.SignatureWorkers} ouvriers (record {p.PeakWorkers}).");
        if (g.SignatureTech is { } tech) return "Signature : " + (on ? "en service." : $"une fois {sim.Content.Techs[tech].Name} recherchée.");
        return "";
    }

    /// <summary>Gauge points per 10 seconds right now (0 under brain drain).</summary>
    public static int GeniusPointsPer10s(Simulation sim, int player)
    {
        if (sim.GeniusBrainDrain(player) || sim.Players[player].GeniusHosted) return 0;
        int universities = sim.Entities.Count(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && e.IsComplete
                                                   && sim.BuildingDef(e).IsHeadquarters && !e.IsOnStrike(sim.Tick));
        return universities * (sim.GeniusAccelerated(player) ? 2 : 1);
    }
}
