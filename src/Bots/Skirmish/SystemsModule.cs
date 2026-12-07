using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Age 1 systems, driven by the ethical stance (<see cref="BotProfile"/>), the same rules as
/// <see cref="BasicBot"/>: decrees, research, hosting the genius, and the Planetary project
/// (spaceport, launches, start). Balanced ignores them. Separately from the stance, every level
/// but Easy sends its whole army at an enemy spaceport whose Planetary project has started.
/// </summary>
internal sealed class SystemsModule
{
    private const int Progressive = 1, TaxHaven = 2, FourDayWeek = 1, Deregulation = 2, StatusQuo = 0;

    public void Think(BotContext c)
    {
        if (c.Stance == BotProfile.Balanced || c.Second % 2 != 0) return;
        ChooseDecrees(c);
        foreach (var b in c.Buildings)
            if (b.IsComplete && b.ResearchQueue.Count == 0) Research(c, b);
        if (c.Sim.GeniusCanBeHosted(c.Player)) c.Issue(Command.HostGenius(c.Player));
        TryStartPlanetaryProject(c);
    }

    /// <summary>Next building toward the Planetary project, once the army buildings stand.</summary>
    public static string? NextBuilding(BotContext c)
    {
        if (c.Stance == BotProfile.Balanced || c.CountBuildings("factory") == 0 || c.Workers.Count < 20 || c.Minute < 10) return null;
        var spaceport = c.Sim.Content.Rules.SpaceportKey;
        if (c.CountBuildings(spaceport) == 0) return spaceport;
        if (c.CountBuildings("business") < 3) return "business";
        if (c.Me.EnergyProduced < c.Sim.Content.Rules.RequiredMegawatts + c.Me.EnergyConsumed / 2) return PowerPlant(c);
        return null;
    }

    /// <summary>Power plant of the stance: fossil for the predator, clean for the virtuous.</summary>
    public static string PowerPlant(BotContext c) => c.Stance switch
    {
        BotProfile.Predator => "thermal",
        BotProfile.Virtuous when c.Sim.MeetsRequirements(c.Player, c.Sim.Content.Buildings["fusion"]) => "fusion",
        BotProfile.Virtuous => "solar",
        _ => c.Profile.Level == BotDifficulty.Normal && c.CountBuildings("thermal") > c.CountBuildings("solar") ? "solar" : "thermal",
    };

    /// <summary>The enemy spaceport running a Planetary project, if any: it must fall before the project ends.</summary>
    public static Entity? EnemyPlanetarySpaceport(BotContext c)
    {
        if (c.Profile.Level == BotDifficulty.Easy) return null;
        foreach (var p in c.Sim.Players)
            if (p.PlanetaryActive && c.Sim.AreEnemies(c.Player, p.Index) && c.Sim.Get(p.PlanetarySpaceportId) is { } port) return port;
        return null;
    }

    private static void ChooseDecrees(BotContext c)
    {
        int tax = c.Sim.Content.Decrees.IndexOf("tax"), labor = c.Sim.Content.Decrees.IndexOf("labor");
        if (c.Stance == BotProfile.Virtuous)
        {
            SetDecree(c, tax, Progressive);
            SetDecree(c, labor, FourDayWeek);
            return;
        }
        // Brain drain blocks the genius the Planetary project needs: buy social peace back once the spaceport stands.
        if (!c.Me.GeniusHosted && c.Sim.GeniusBrainDrain(c.Player) && c.Sim.HasCompletedBuilding(c.Player, c.Sim.Content.Rules.SpaceportKey))
        {
            SetDecree(c, tax, StatusQuo);
            SetDecree(c, labor, StatusQuo);
            return;
        }
        SetDecree(c, tax, TaxHaven);
        int cohesion = c.Me.Cohesion.ToIntFloor();
        if (cohesion < 20) SetDecree(c, labor, StatusQuo);
        else if (cohesion > 32) SetDecree(c, labor, Deregulation);
    }

    private static void SetDecree(BotContext c, int decree, int option)
    {
        if (c.Me.DecreeOption(decree) != option && c.Sim.DecreeCooldownRemaining(c.Player, decree) == 0)
            c.Issue(Command.SetDecree(c.Player, decree, option));
    }

    private static void Research(BotContext c, Entity building)
    {
        var key = c.Sim.BuildingDef(building).Key;
        string[] wanted = key == c.Sim.Content.Rules.SpaceportKey ? ["reusable_launchers", "launch"]
            : c.Stance == BotProfile.Virtuous ? ["solar_learning", "agroecology", "fusion"]
            : ["fracking", "fertilizers"];
        foreach (var techKey in wanted)
        {
            var tech = c.Sim.Content.Techs[techKey];
            if (tech.IsLaunch && c.Me.Launches >= c.Sim.Content.Rules.RequiredLaunches) continue;
            if (!tech.Repeatable && c.Me.HasTech(tech.Index)) continue;
            if (techKey == "fusion" && !c.Sim.HasCompletedBuilding(c.Player, c.Sim.Content.Rules.SpaceportKey)) return;
            if (c.Sim.ResearchBlocker(c.Player, building, tech) == null) c.Issue(Command.Research(c.Player, building.Id, tech.Index));
            return; // keep resources for the next item in order rather than skipping ahead
        }
    }

    private static void TryStartPlanetaryProject(BotContext c)
    {
        if (c.Sim.PlanetaryBlocker(c.Player) != null) return;
        foreach (var b in c.Buildings)
            if (b.IsComplete && c.Sim.BuildingDef(b).Key == c.Sim.Content.Rules.SpaceportKey
                && c.Me.CanAfford(c.Sim.PlanetaryCost(c.Player, c.Sim.PlanetaryPathFor(c.Player))))
            {
                c.Issue(Command.StartPlanetaryProject(c.Player, b.Id));
                return;
            }
    }
}
