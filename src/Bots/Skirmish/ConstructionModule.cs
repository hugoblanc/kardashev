using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Bots.Skirmish;

/// <summary>
/// Build order: houses ahead of need, power ahead of consumption, farms for the food workers,
/// mines next to remote resources, then the production and credits buildings of the level.
/// The first unaffordable wish is reserved so that unit production does not starve it.
/// </summary>
internal sealed class ConstructionModule
{
    private readonly Placement _placement = new();

    public void Think(BotContext c, EconomyModule eco)
    {
        if (c.Hq == null) return;
        KeepSitesStaffed(c);
        int maxSites = c.Profile.ConstructionSites;
        if (c.PlanetaryCommitted) maxSites++;
        if (c.UnderConstruction() >= maxSites) return;
        var wish = NextWish(c, eco);
        if (wish == null) return;
        var def = c.Sim.Content.Buildings[wish];
        if (!c.Sim.MeetsRequirements(c.Player, def)) return;
        var cost = c.Sim.BuildingCost(c.Player, def);
        if (!c.CanAfford(cost, ignoreReserve: true)) { c.Reserved = cost; return; }
        Place(c, def, wish == "mine" ? eco.BestNode : null);
    }

    private string? NextWish(BotContext c, EconomyModule eco)
    {
        var p = c.Profile;
        int workers = c.Workers.Count;
        int minute = c.Minute;
        bool houseBuilding = Building(c, "housing");
        int production = c.CountBuildings("barracks") + c.CountBuildings("factory") + 1;

        if (!houseBuilding && c.Me.PopCap < c.Sim.Content.PopulationHardCap
            && c.Me.PopCap - c.Me.PopUsed <= p.HouseMargin + production) return "housing";
        if (NeedsPower(c) && EnergyPlanner.PowerPlant(c) is { } plant) return plant;
        if (eco.DesiredFoodWorkers > eco.FarmSlots && !Building(c, "farm")) return "farm";
        // Before the mine: once the base runs dry, a mine by a far node pays less than a Centre de recyclage.
        if (WantsRecycling(c, eco)) return GameContent.RecyclingKey;
        if (p.BuildMines && eco.BestNode != null && eco.BestNodeDropOffTiles > 7 && !Building(c, "mine") && workers >= 8) return "mine";
        if (OrbitModule.EarthWish(c.Sim, c.Player, p.Orbit) is { } age2 && !Building(c, age2)) return age2;
        if (SolarModule.EarthWish(c.Sim, c.Player) is { } age3 && !Building(c, age3)) return age3;

        int barracks = c.CountBuildings("barracks"), factories = c.CountBuildings("factory"), business = c.CountBuildings("business");
        // The rush raises its barracks sooner, and a second one before the factory.
        bool rush = c.Strategy.Current == StrategyKind.Rush && c.Strategy.NextKind == WaveKind.Rush;
        if (barracks == 0 && workers >= (rush ? 6 : 8)) return "barracks";
        if (rush && barracks < 2 && barracks < p.MaxBarracks && workers >= 11) return "barracks";
        if (business == 0 && workers >= 10) return "business";
        if (factories == 0 && workers >= 12) return "factory";
        if (business < 2 && business < p.MaxBusiness && workers >= System.Math.Min(16, p.MaxWorkers)) return "business";
        if (barracks < 2 && barracks < p.MaxBarracks && workers >= 20) return "barracks";
        if (factories < 2 && factories < p.MaxFactories && workers >= 24) return "factory";
        if (DefenseModule.Wish(c) is { } tower && !Building(c, tower)) return tower;
        if (AiModule.Wish(c) is { } dataCenter && !Building(c, dataCenter)) return dataCenter;
        if (business < p.MaxBusiness && workers >= 26 && minute >= 9) return "business";
        if (SystemsModule.NextBuilding(c) is { } goal) return goal;
        // Floating resources mean production is the bottleneck: add a production building.
        if (Floating(c) && !Building(c, "barracks") && !Building(c, "factory"))
        {
            if (factories < p.MaxFactories) return "factory";
            if (barracks < p.MaxBarracks) return "barracks";
        }
        return null;
    }

    /// <summary>One more Centre de recyclage once the map runs dry (it needs a finished Centre d'affaires).</summary>
    private static bool WantsRecycling(BotContext c, EconomyModule eco) =>
        !Building(c, GameContent.RecyclingKey) && c.CountBuildings("business", completeOnly: true) > 0
        && c.CountBuildings(GameContent.RecyclingKey) < eco.RecyclersWanted(c);

    private static bool Floating(BotContext c) =>
        c.Me.Food + c.Me.Materials > Fix.FromInt(1000) && c.Me.Credits > Fix.FromInt(300);

    private static bool Building(BotContext c, string key)
    {
        foreach (var b in c.Buildings)
            if (!b.IsComplete && c.Sim.BuildingDef(b).Key == key) return true;
        return false;
    }

    /// <summary>Power counts plants under construction and the consumption of sites and army to come.</summary>
    private static bool NeedsPower(BotContext c)
    {
        int produced = 0, consumed = 0;
        foreach (var b in c.Buildings)
        {
            int delta = c.Sim.BuildingDef(b).EnergyDelta;
            if (delta > 0) produced += delta; else consumed -= delta;
        }
        foreach (var u in c.Army) consumed += c.Sim.UnitDef(u).EnergyUpkeep;
        int margin = 8 + c.Minute / 2;
        return produced < consumed + margin;
    }

    private void Place(BotContext c, BuildingDef def, Entity? nearNode)
    {
        (int X, int Y)? spot;
        if (nearNode != null)
            spot = _placement.Find(c, def.Size, nearNode.Position, 1, 4, 0, avoidResources: false);
        else
        {
            var center = c.Hq!.Position;
            bool military = def.Trains.Length > 0 && !def.IsHeadquarters && !Supplies.OnlySupplies(c.Sim, def);
            if (military && c.EnemyHq != null) center = BotContext.Toward(center, c.EnemyHq.Position, 7);
            if (def.Key == GameContent.TowerKey) { center = DefenseModule.TowerSpot(c); military = true; }
            spot = _placement.Find(c, def.Size, center, military ? 2 : 4, 22, 1, avoidResources: true)
                ?? _placement.Find(c, def.Size, c.Hq.Position, 4, 26, 1, avoidResources: false);
        }
        if (spot == null) return;
        var site = FixVec2.TileCenter(spot.Value.X, spot.Value.Y);
        var builder = PickBuilder(c, site);
        if (builder == null) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.Value.X, spot.Value.Y));
        c.Reserve(c.Sim.BuildingCost(c.Player, def));
    }

    /// <summary>Nearest worker not carrying much, so little cargo is lost on the way.</summary>
    private static Entity? PickBuilder(BotContext c, FixVec2 site)
    {
        Entity? best = null;
        long bestD = long.MaxValue;
        foreach (var w in c.Workers)
        {
            if (c.Busy.Contains(w.Id) || w.Order == OrderKind.Build) continue;
            if (w.CarryAmount > Fix.FromInt(5)) continue;
            long d = BotContext.Dist2(w.Position, site);
            if (d < bestD) { bestD = d; best = w; }
        }
        return best;
    }

    /// <summary>A site whose builder died or got distracted gets the nearest worker; big sites get a second one.</summary>
    private static void KeepSitesStaffed(BotContext c)
    {
        bool wallBuilt = false;
        foreach (var w in c.Workers)
            if (w.Order == OrderKind.Build && c.Sim.Get(w.TargetId) is { } s && WallModule.IsFortification(c.Sim, s.DefIndex)) { wallBuilt = true; break; }
        foreach (var b in c.Buildings)
        {
            if (b.IsComplete) continue;
            // A wall line goes on from site to site with its builders (Simulation.Fortifications.cs): one worker brought back
            // to it only when nobody builds any of it.
            if (WallModule.IsFortification(c.Sim, b.DefIndex))
            {
                if (wallBuilt) continue;
                wallBuilt = true;
            }
            int builders = 0;
            foreach (var w in c.Workers) if (w.Order == OrderKind.Build && w.TargetId == b.Id) builders++;
            int wanted = c.Sim.BuildingDef(b).BuildTicks < 600 ? 1 : c.Profile.BuildersPerBigSite;
            if (builders >= wanted) continue;
            var w2 = PickBuilder(c, b.Position);
            if (w2 != null) c.Issue(Command.Interact(c.Player, [w2.Id], b.Id));
        }
    }
}
