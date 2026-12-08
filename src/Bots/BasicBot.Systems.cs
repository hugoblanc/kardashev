using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots;

/// <summary>Ethical stance of a bot: which decrees, technologies and power plants it picks.</summary>
public enum BotProfile : byte
{
    /// <summary>Original behaviour: ignores decrees, research, genius and the Planetary project.</summary>
    Balanced,
    /// <summary>Social decrees, clean energy, aims at the cheaper Transition path.</summary>
    Virtuous,
    /// <summary>Tax haven, deregulation, coal and fracking: strong early, pays later.</summary>
    Predator,
}

/// <summary>Use of the age 1 systems, kept apart from the economy and army logic.</summary>
public sealed partial class BasicBot
{
    private const int Progressive = 1, TaxHaven = 2, FourDayWeek = 1, Deregulation = 2, StatusQuo = 0;
    private const int BusinessTarget = 3;
    private const int VirtuousWaveSize = 16;
    private const int MinArmyWhileSaving = 12;
    private const int FoodGlut = 800;
    private const int StalledSiteTicks = 30 * Simulation.TicksPerSecond;
    private readonly Dictionary<int, (Fix Progress, int Tick)> _siteWatch = new();

    public BotProfile Profile { get; } = BotProfile.Balanced;

    /// <summary>The virtuous bot holds a bigger army at home, where high cohesion gives a defense bonus.</summary>
    public BasicBot(int player, BotProfile profile) : this(player)
    {
        Profile = profile;
        if (profile == BotProfile.Virtuous) AttackWaveSize = VirtuousWaveSize;
    }

    private bool UsesSystems => Profile != BotProfile.Balanced;

    private string[] ResearchOrder => Profile == BotProfile.Virtuous
        ? ["solar_learning", "agroecology", "fusion"]
        : ["fracking", "fertilizers"];

    private void ThinkSystems(Simulation sim, PlayerState me, List<Entity> buildings, List<Entity> workers)
    {
        if (!UsesSystems) return;
        ResumeStalledConstruction(sim, buildings, workers);
        MoveFarmersToMaterials(sim, me, workers);
        ChooseDecrees(sim, me);
        foreach (var b in buildings.Where(b => b.IsComplete && b.ResearchQueue.Count == 0)) Research(sim, me, b);
        if (sim.GeniusCanBeHosted(Player)) _out.Add(Command.HostGenius(Player));
        TryStartPlanetaryProject(sim, me, buildings);
    }

    /// <summary>
    /// A site whose builder died or got stuck blocks the one-building-at-a-time plan:
    /// when its progress has not moved for a while, send another worker.
    /// </summary>
    private void ResumeStalledConstruction(Simulation sim, List<Entity> buildings, List<Entity> workers)
    {
        foreach (var site in buildings.Where(b => !b.IsComplete))
        {
            if (!_siteWatch.TryGetValue(site.Id, out var seen) || seen.Progress != site.BuildProgress)
            {
                _siteWatch[site.Id] = (site.BuildProgress, sim.Tick);
                continue;
            }
            if (sim.Tick - seen.Tick < StalledSiteTicks) continue;
            _siteWatch[site.Id] = (site.BuildProgress, sim.Tick);
            var builder = workers.FirstOrDefault(w => !_busy.Contains(w.Id) && w.TargetId != site.Id
                && (w.Order == OrderKind.Idle || w.Order == OrderKind.Gather && w.CarryAmount == Fix.Zero));
            if (builder == null) return;
            _out.Add(Command.Interact(Player, [builder.Id], site.Id));
            _busy.Add(builder.Id);
        }
    }

    /// <summary>The late game is paid in materials (power plants, spaceport): do not let food pile up.</summary>
    private void MoveFarmersToMaterials(Simulation sim, PlayerState me, List<Entity> workers)
    {
        if (me.Food < me.Materials * 2 + Fix.FromInt(FoodGlut)) return;
        var farmer = workers.FirstOrDefault(w => !_busy.Contains(w.Id) && w.Order == OrderKind.Gather && w.CarryAmount == Fix.Zero
            && sim.Get(w.TargetId) is { Kind: EntityKind.Building, Theatre: Simulation.Ground });
        var node = farmer == null ? null : NearestNode(sim, farmer.Position);
        if (node == null) return;
        _out.Add(Command.Interact(Player, [farmer!.Id], node.Id));
        _busy.Add(farmer.Id);
    }

    private void ChooseDecrees(Simulation sim, PlayerState me)
    {
        int tax = sim.Content.Decrees.IndexOf("tax"), labor = sim.Content.Decrees.IndexOf("labor");
        if (Profile == BotProfile.Virtuous)
        {
            SetDecree(sim, me, tax, Progressive);
            SetDecree(sim, me, labor, FourDayWeek);
            return;
        }
        // Greenwashing: brain drain blocks the genius the Planetary project needs, so the predator
        // buys some social peace back once its spaceport stands, then returns to its ways.
        if (!me.GeniusHosted && sim.GeniusBrainDrain(Player) && sim.HasCompletedBuilding(Player, sim.Content.Rules.SpaceportKey))
        {
            SetDecree(sim, me, tax, StatusQuo);
            SetDecree(sim, me, labor, StatusQuo);
            return;
        }
        SetDecree(sim, me, tax, TaxHaven);
        // A predator still steps back from the brink: riots would stop its army.
        int cohesion = me.Cohesion.ToIntFloor();
        if (cohesion < 20) SetDecree(sim, me, labor, StatusQuo);
        else if (cohesion > 32) SetDecree(sim, me, labor, Deregulation);
    }

    private void SetDecree(Simulation sim, PlayerState me, int decree, int option)
    {
        if (me.DecreeOption(decree) != option && sim.DecreeCooldownRemaining(Player, decree) == 0)
            _out.Add(Command.SetDecree(Player, decree, option));
    }

    private void Research(Simulation sim, PlayerState me, Entity building)
    {
        var key = sim.BuildingDef(building).Key;
        IEnumerable<string> wanted = key == sim.Content.Rules.SpaceportKey
            ? ["reusable_launchers", "launch"]
            : ResearchOrder;
        foreach (var techKey in wanted)
        {
            var tech = sim.Content.Techs[techKey];
            if (tech.IsLaunch && me.Launches >= sim.Content.Rules.RequiredLaunches) continue;
            if (!tech.Repeatable && me.HasTech(tech.Index)) continue;
            if (techKey == "fusion" && !sim.HasCompletedBuilding(Player, sim.Content.Rules.SpaceportKey)) return;
            if (sim.ResearchBlocker(Player, building, tech) == null) _out.Add(Command.Research(Player, building.Id, tech.Index));
            return; // keep resources for the next item in order rather than skipping ahead
        }
    }

    private void TryStartPlanetaryProject(Simulation sim, PlayerState me, List<Entity> buildings)
    {
        if (sim.PlanetaryBlocker(Player) != null) return;
        var spaceport = buildings.FirstOrDefault(b => b.IsComplete && sim.BuildingDef(b).Key == sim.Content.Rules.SpaceportKey);
        if (spaceport != null && me.CanAfford(sim.PlanetaryCost(Player, sim.PlanetaryPathFor(Player))))
            _out.Add(Command.StartPlanetaryProject(Player, spaceport.Id));
    }

    /// <summary>
    /// The army would otherwise spend every credit: once it has a minimal guard, pause it
    /// until the next step toward the Planetary project is affordable.
    /// </summary>
    private bool SavingForGoals(Simulation sim, PlayerState me, List<Entity> buildings, int armySize)
    {
        if (!UsesSystems) return false;
        if (sim.PlanetaryBlocker(Player) == null) return true;
        if (armySize < MinArmyWhileSaving) return false;
        var goal = NextGoalCost(sim, me, buildings);
        return goal is { } cost && !me.CanAfford(cost);
    }

    private Cost? NextGoalCost(Simulation sim, PlayerState me, List<Entity> buildings)
    {
        bool Has(string key) => buildings.Any(b => sim.BuildingDef(b).Key == key);
        var spaceport = sim.Content.Rules.SpaceportKey;
        var genius = sim.GeniusOf(Player);
        if (genius != null && !me.GeniusHosted && me.GeniusGauge >= Fix.FromInt(sim.Content.Rules.GeniusGaugeMax)) return genius.HostCost;
        if (!Has("barracks")) return null;
        if (!Has("factory")) return sim.BuildingCost(Player, sim.Content.Buildings["factory"]);
        if (!Has(spaceport)) return sim.BuildingCost(Player, sim.Content.Buildings[spaceport]);
        if (!sim.HasTech(Player, sim.Content.Rules.RequiredTech)) return sim.Content.Techs[sim.Content.Rules.RequiredTech].Cost;
        if (me.Launches < sim.Content.Rules.RequiredLaunches) return sim.TechCost(Player, sim.Content.Techs["launch"]);
        if (Profile == BotProfile.Virtuous && !sim.HasTech(Player, "fusion")) return sim.Content.Techs["fusion"].Cost;
        return null;
    }

    private string EnergyBuildingKey(Simulation sim) => Profile switch
    {
        BotProfile.Predator => "thermal",
        BotProfile.Virtuous when sim.MeetsRequirements(Player, sim.Content.Buildings["fusion"]) => "fusion",
        BotProfile.Virtuous => "solar",
        _ => Player % 2 == 0 ? "thermal" : "solar",
    };

    /// <summary>Late-game construction toward the Planetary project: spaceport, credits, then 400 MW.</summary>
    private string? NextSystemsBuilding(Simulation sim, PlayerState me, List<Entity> buildings)
    {
        if (!UsesSystems || buildings.All(b => sim.BuildingDef(b).Key != "factory")) return null;
        int Count(string key) => buildings.Count(b => sim.BuildingDef(b).Key == key);
        if (Count(sim.Content.Rules.SpaceportKey) == 0) return sim.Content.Rules.SpaceportKey;
        if (Count("business") < BusinessTarget) return "business";
        if (me.EnergyProduced < sim.Content.Rules.RequiredMegawatts + me.EnergyConsumed / 2) return EnergyBuildingKey(sim);
        return null;
    }

    /// <summary>When an enemy launches its Planetary project, every soldier goes for its spaceport.</summary>
    private bool StrikeEnemyPlanetaryProject(Simulation sim, List<Entity> army)
    {
        if (!UsesSystems || army.Count == 0) return false;
        // Plays the Earth only: a spaceport elsewhere is out of reach of this army.
        var spaceport = sim.Players
            .Where(p => p.PlanetaryActive && sim.AreEnemies(Player, p.Index))
            .Select(p => sim.Get(p.PlanetarySpaceportId))
            .FirstOrDefault(e => e is { Theatre: Simulation.Ground });
        if (spaceport == null) return false;
        var units = army.Where(u => u.TargetId != spaceport.Id).Select(u => u.Id).ToArray();
        if (units.Length > 0) _out.Add(Command.Interact(Player, units, spaceport.Id));
        return true;
    }
}
