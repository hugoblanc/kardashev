using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Entities;

namespace Kardashev.Sim.Tests;

internal static class TestUtil
{
    public static Simulation NewMatch(ulong seed = 7, int size = 96) => Simulation.Create(new MatchSetup { Seed = seed, MapSize = size });

    public static void Run(this Simulation sim, int ticks, params Command[] firstTickCommands)
    {
        sim.Step(firstTickCommands);
        for (int i = 1; i < ticks; i++) sim.Step([]);
    }

    public static Entity Hq(this Simulation sim, int player) =>
        sim.Entities.First(e => e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);

    public static List<Entity> UnitsOf(this Simulation sim, int player, string key) =>
        sim.Entities.Where(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == key).ToList();

    public static Entity NearestNode(this Simulation sim, Entity from, string key) =>
        sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && sim.NodeDef(e).Key == key)
           .OrderBy(e => Math.FixVec2.DistanceSquared(e.Position, from.Position).Raw).First();
}
