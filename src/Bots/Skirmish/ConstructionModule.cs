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
        int maxSites = c.Profile.Level == BotDifficulty.Hard ? 3 : c.Profile.Level == BotDifficulty.Normal ? 2 : 1;
        if (c.UnderConstruction() >= maxSites) return;
        var wish = NextWish(c, eco);
        if (wish == null) return;
        var def = c.Sim.Content.Buildings[wish];
        if (!c.Sim.MeetsRequirements(c.Player, def)) return;
        if (!c.CanAfford(def.Cost, ignoreReserve: true)) { c.Reserved = def.Cost; return; }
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
        if (NeedsPower(c)) return PowerPlant(c);
        if (eco.DesiredFoodWorkers > eco.FarmSlots && !Building(c, "farm")) return "farm";
        if (p.BuildMines && eco.BestNode != null && eco.BestNodeDropOffTiles > 7 && !Building(c, "mine") && workers >= 8) return "mine";

        int barracks = c.CountBuildings("barracks"), factories = c.CountBuildings("factory"), business = c.CountBuildings("business");
        if (barracks == 0 && workers >= 8) return "barracks";
        if (business == 0 && workers >= 10) return "business";
        if (factories == 0 && workers >= 12) return "factory";
        if (business < 2 && business < p.MaxBusiness && workers >= 16) return "business";
        if (barracks < 2 && barracks < p.MaxBarracks && workers >= 20) return "barracks";
        if (factories < 2 && factories < p.MaxFactories && workers >= 24) return "factory";
        if (business < p.MaxBusiness && workers >= 26 && minute >= 9) return "business";
        // Floating resources mean production is the bottleneck: add a production building.
        if (Floating(c) && !Building(c, "barracks") && !Building(c, "factory"))
        {
            if (factories < p.MaxFactories) return "factory";
            if (barracks < p.MaxBarracks) return "barracks";
        }
        return null;
    }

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

    private static string PowerPlant(BotContext c)
    {
        // Normal bots alternate, so the climate gauge sees some of both; Hard and Easy go fossil.
        if (c.Profile.Level == BotDifficulty.Normal && c.CountBuildings("thermal") > c.CountBuildings("solar")
            && c.CanAfford(c.Sim.Content.Buildings["solar"].Cost, ignoreReserve: true)) return "solar";
        return "thermal";
    }

    private void Place(BotContext c, BuildingDef def, Entity? nearNode)
    {
        (int X, int Y)? spot;
        if (nearNode != null)
            spot = _placement.Find(c, def.Size, nearNode.Position, 1, 4, 0, avoidResources: false);
        else
        {
            var center = c.Hq!.Position;
            bool military = def.Trains.Length > 0 && !def.IsHeadquarters;
            if (military && c.EnemyHq != null) center = BotContext.Toward(center, c.EnemyHq.Position, 7);
            spot = _placement.Find(c, def.Size, center, military ? 2 : 4, 22, 1, avoidResources: true)
                ?? _placement.Find(c, def.Size, c.Hq.Position, 4, 26, 1, avoidResources: false);
        }
        if (spot == null) return;
        var site = FixVec2.TileCenter(spot.Value.X, spot.Value.Y);
        var builder = PickBuilder(c, site);
        if (builder == null) return;
        c.Issue(Command.Build(c.Player, [builder.Id], def.Index, spot.Value.X, spot.Value.Y));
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
        foreach (var b in c.Buildings)
        {
            if (b.IsComplete) continue;
            int builders = 0;
            foreach (var w in c.Workers) if (w.Order == OrderKind.Build && w.TargetId == b.Id) builders++;
            int wanted = c.Profile.Level == BotDifficulty.Easy || c.Sim.BuildingDef(b).BuildTicks < 600 ? 1 : 2;
            if (builders >= wanted) continue;
            var w2 = PickBuilder(c, b.Position);
            if (w2 != null) c.Issue(Command.Interact(c.Player, [w2.Id], b.Id));
        }
    }
}
