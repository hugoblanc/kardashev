using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim;

public sealed partial class Simulation
{
    private void UpdateBuildings()
    {
        // Snapshot the count: units spawned this tick are appended and must not be updated now.
        int count = _entities.Count;
        for (int i = 0; i < count; i++)
        {
            var b = _entities[i];
            if (!b.Alive || b.Kind != EntityKind.Building || !b.IsComplete) continue;
            var def = BuildingDef(b);
            var player = _players[b.Owner];
            if (def.Damage > 0) UpdateBuildingDefense(b, def);
            if (b.IsOnStrike(Tick)) continue;
            // The fossil fuel upgrades (fracking, the thermal plant's) burn less coal and gas, not another source's fuel.
            if (def.FuelCentiPerSecond > 0)
                PayFuel(player, def.Source == EnergySource.Fossil ? player.Scale(Stat.FossilFuel, def.FuelCentiPerSecond) : def.FuelCentiPerSecond);
            if (IsConverter(def)) RunConversion(b, def, player);

            if (def.CreditsPerSecond > 0)
            {
                // The HQ base tax is not business income: business bonuses do not apply to it.
                var income = Fix.Ratio(def.CreditsPerSecond, TicksPerSecond) * player.EconomyIn(b.Theatre).EnergyRatio;
                player.Credits += def.IsHeadquarters ? income : player.Scale(Stat.BusinessIncome, income);
            }
            if (def.FluxPerMinute > 0 && Tick % TicksPerSecond == 0) player.Flux += FluxPerSecond(b);

            if (b.ProductionQueue.Count > 0 && !player.Rioting) UpdateProduction(b, player);
            if (b.LoopWaitingItems.Count > 0) RefillLoop(b, player);
            if (b.ResearchQueue.Count > 0) UpdateResearch(b, player);
        }
    }

    private void UpdateProduction(Entity b, PlayerState player)
    {
        var unit = Content.Units[b.ProductionQueue[0]];
        var total = Fix.FromInt(unit.TrainTicks);
        var grid = player.Economies[b.Theatre];
        if (b.ProductionProgress < total) b.ProductionProgress += ProductionPace(b, unit);
        if (b.ProductionProgress < total) return;

        if (unit.Delivers != Delivery.None)
        {
            if (SupplyWaitsFor(player, unit) is { } full)
            {
                if (Tick % TicksPerSecond == 0) Emit(SimEventType.PopulationCapped, full, b.Owner);
                return; // waits for room on the other map, like any unit for a house
            }
            var paid = b.ProductionPaid[0];
            b.ProductionItems.RemoveAt(0);
            b.ProductionPaidItems.RemoveAt(0);
            b.ProductionProgress = Fix.Zero;
            LoopBack(b, unit.Index);
            Deliver(b, player, unit, paid);
            return;
        }
        // A unit that takes no room (Pop 0, a crewless robot) is never held back by the houses.
        if (unit.Pop > 0 && grid.PopUsed + unit.Pop > grid.PopCap)
        {
            if (Tick % TicksPerSecond == 0) Emit(SimEventType.PopulationCapped, b, b.Owner);
            return; // stalls until a house is built
        }
        b.ProductionItems.RemoveAt(0);
        b.ProductionPaidItems.RemoveAt(0);
        b.ProductionProgress = Fix.Zero;
        LoopBack(b, unit.Index);
        var spawned = SpawnUnitNear(unit.Index, b.Owner, b, b.RallyPoint);
        grid.PopUsed += unit.Pop;
        Emit(SimEventType.UnitTrained, spawned, b.Owner);

        if (b.RallyPoint is { } rally)
        {
            var onTarget = EntityAtTile(b.Theatre, rally.TileX, rally.TileY);
            if (onTarget != null && onTarget.Id != b.Id) AssignInteraction(spawned, onTarget);
            else
            {
                spawned.Order = OrderKind.Move;
                spawned.TargetPos = rally;
                // A far rally point goes through the Portals too (Simulation.Portals.cs).
                GoTo(spawned, rally, 0, UnitRoute(spawned, rally));
            }
        }
    }

    /// <summary>
    /// Flux one building makes each second. Paid once a second rather than every tick, so that 30 and 60 per minute
    /// add up exactly (a twentieth of 0.5 is not a whole number of fixed-point steps): five minutes of a lone Forge buy
    /// the 150 Flux of a Navette, not 149.96.
    /// </summary>
    /// <param name="sitePercent">The building's yield where it stands (<see cref="SegmentYieldPercent"/>), 100 by default.</param>
    public static Fix FluxPerSecond(PlayerState player, BuildingDef def, int sitePercent = 100) =>
        Fix.Ratio((long)def.FluxPerMinute * player.Percent(Stat.FluxYield) * sitePercent * BuildingPercent(player, def, Stat.BuildingOutput), 100L * 100 * 100 * 60);

    /// <summary>Combat units also follow the military production upgrades; workers do not.</summary>
    private static int MilitaryPercent(PlayerState player, UnitDef unit) =>
        (unit.Damage > 0 || unit.Heal > 0) && !unit.CanGather ? player.Percent(Stat.MilitaryProductionSpeed) : 100;

    /// <summary>Fossil plants burn fuel: an empty treasury does not stop them, it just stays at zero.</summary>
    private static void PayFuel(PlayerState player, int centiPerSecond) =>
        player.Credits = Fix.Max(Fix.Zero, player.Credits - Fix.Ratio(centiPerSecond, 100 * TicksPerSecond));

    private Entity? EntityAtTile(int theatre, int x, int y)
    {
        var map = _theatres[theatre].Map;
        return map.InBounds(x, y) ? Get(map.GetOccupant(x, y)) : null;
    }

    private void UpdateBuildingDefense(Entity b, Content.BuildingDef def)
    {
        if (b.AttackCooldown > 0) { b.AttackCooldown--; return; }
        if ((Tick + b.Id) % 4 != 0) return;
        var reach = BuildingRange(b.Owner, def) + Fix.FromInt(def.Size) / 2;
        var target = FindNearestEnemy(b, reach);
        if (target == null || target.Kind != EntityKind.Unit) return;
        if (def.FluxPerShot > 0)
        {
            var player = _players[b.Owner];
            var price = Fix.FromInt(def.FluxPerShot);
            if (player.Flux < price) return;
            player.Flux -= price;
        }
        DealDamage(b, def.Damage + GarrisonShot(b, target), [], target);
        b.AttackCooldown = def.AttackCooldownTicks;
    }
}
