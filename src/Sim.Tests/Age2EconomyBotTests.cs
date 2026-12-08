using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kardashev.Bots;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;
using Kardashev.Sim.Scenarios;
using Xunit.Abstractions;

namespace Kardashev.Sim.Tests;

/// <summary>
/// The age 2 economy alongside real bots (lot 6a): the bots still play only the Earth (lot 7b will take them to
/// orbit), so a small script runs the age 2 economy of each player on top of its bot, by commands only, the way a
/// player would. The minute by minute table is the balance check of the lot report.
/// </summary>
public class Age2EconomyBotTests(ITestOutputHelper output)
{
    private const int TicksPerMinute = 60 * Simulation.TicksPerSecond;

    /// <summary>Two Nanofabriques, then a Pas de tir, an Étoile captive and a Datacité; Cargos on an asteroid and on the Moon; then Frégates as the stocks allow.</summary>
    private sealed class Age2Script(int player)
    {
        private static readonly string[] Plan = [GameContent.NanofactoryKey, GameContent.NanofactoryKey, GameContent.LaunchPadKey, GameContent.CaptiveStarKey, GameContent.DatacityKey];
        private bool _cargosSent;

        public IEnumerable<Command> Think(Simulation sim)
        {
            var me = sim.Players[player];
            if (!_cargosSent) { _cargosSent = true; foreach (var c in SendCargos(sim)) yield return c; }
            // The bot may take the builders back: a site left alone gets them again every ten seconds.
            if (Building(sim) is { } site && sim.Tick % (10 * Simulation.TicksPerSecond) == 0 && Builders(sim) is { Length: > 0 } back)
                yield return Command.Interact(player, back, site.Id);
            var next = NextInPlan(sim);
            if (next != null && Building(sim) == null)
            {
                var def = sim.Content.Buildings[next];
                if (me.CanAfford(def.Cost) && sim.MeetsRequirements(player, def) && Spot(sim, def) is { } spot && Builders(sim) is { Length: > 0 } builders)
                {
                    yield return Command.Build(player, builders, def.Index, spot.X, spot.Y);
                }
            }
            var frigate = sim.Content.Units["frigate"];
            var dock = sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == GameContent.OrbitalDockKey);
            if (next == null && dock != null && dock.ProductionQueue.Count == 0 && me.CanAfford(frigate.Cost))
                yield return Command.Train(player, dock.Id, frigate.Index);
        }

        /// <summary>The first building of the plan not standing yet (a refused order or a lost building is tried again), or null.</summary>
        private string? NextInPlan(Simulation sim)
        {
            for (int i = 0; i < Plan.Length; i++)
            {
                int wanted = Plan.Take(i + 1).Count(k => k == Plan[i]);
                int owned = sim.Entities.Count(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).Key == Plan[i]);
                if (owned < wanted) return Plan[i];
            }
            return null;
        }

        private IEnumerable<Command> SendCargos(Simulation sim)
        {
            var cargos = sim.Entities.Where(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == GameContent.CargoKey).ToList();
            string[] nodes = ["asteroid", "regolith"];
            for (int i = 0; i < cargos.Count && i < nodes.Length; i++)
            {
                var node = sim.Entities.Where(e => e.Alive && e.Kind == EntityKind.ResourceNode && e.Theatre == cargos[i].Theatre && sim.NodeDef(e).Key == nodes[i])
                    .OrderBy(e => FixVec2.DistanceSquared(e.Position, cargos[i].Position).Raw).First();
                yield return Command.Interact(player, [cargos[i].Id], node.Id);
            }
        }

        private Entity? Building(Simulation sim) =>
            sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && !e.IsComplete && sim.BuildingDef(e).Age > 1);

        private int[] Builders(Simulation sim) =>
            sim.Entities.Where(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && e.Theatre == Simulation.Ground && sim.UnitDef(e).Key == "worker")
                .Take(3).Select(e => e.Id).ToArray();

        private (int X, int Y)? Spot(Simulation sim, BuildingDef def)
        {
            var hq = sim.Entities.FirstOrDefault(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);
            if (hq == null) return null;
            var map = sim.Theatres[Simulation.Ground].Map;
            for (int r = 6; r < 30; r++)
                for (int y = hq.TileY - r; y <= hq.TileY + r; y++)
                    for (int x = hq.TileX - r; x <= hq.TileX + r; x++)
                        if (sim.CanBuildAt(player, Simulation.Ground, def.Index, x, y) && map.CanPlace(x - 1, y - 1, def.Size + 2)) return (x, y);
            return null;
        }
    }

    private static int Frigates(Simulation sim, int player) =>
        sim.Entities.Count(e => e.Alive && e.Owner == player && e.Kind == EntityKind.Unit && sim.UnitDef(e).Key == "frigate");

    [Theory]
    [InlineData(1UL, BotLevel.Normal)]
    [InlineData(4UL, BotLevel.Hard)]
    public void The_age_2_economy_runs_beside_the_bots(ulong seed, BotLevel level)
    {
        var sim = Simulation.Create(new MatchSetup { Seed = seed, MaxAge = 2, Scenario = ScenarioCatalog.Orbit.Key });
        // The age 2 upgrades (lot 6c) stay with the script's player: the bots of this lot price a cost in the first three
        // stocks only, so an upgrade paid in Compute looks free to them and they would buy them all at once.
        var difficulty = level == BotLevel.Hard ? Bots.Skirmish.BotDifficulty.Hard : Bots.Skirmish.BotDifficulty.Normal;
        string[] age2 = sim.Content.Techs.All.Where(t => t.Age > 1).Select(t => t.Key).ToArray();
        var bots = Enumerable.Range(0, 2).Select(p => new Bots.Skirmish.SkirmishBot(p, difficulty, seed) { ForbiddenTechs = age2 }).ToArray();
        var scripts = Enumerable.Range(0, 2).Select(p => new Age2Script(p)).ToArray();
        var inv = CultureInfo.InvariantCulture;
        output.WriteLine("min joueur matériaux matav masse he3 calcul MW-terre réseau thermique frégates climat");
        var commands = new List<Command>();
        // Peaks, not final stocks: since lot 6c the bots spend Compute and Orbital mass on age 2 upgrades and Docks.
        var maxMass = new Fix[2];
        var maxCompute = new Fix[2];
        for (int minute = 1; minute <= 15 && !sim.IsOver; minute++)
        {
            for (int t = 0; t < TicksPerMinute && !sim.IsOver; t++)
            {
                commands.Clear();
                for (int p = 0; p < 2; p++)
                {
                    commands.AddRange(bots[p].Think(sim));
                    if (sim.Tick % Simulation.TicksPerSecond == 0) commands.AddRange(scripts[p].Think(sim));
                }
                sim.Step(commands);
                foreach (var p in sim.Players)
                {
                    maxMass[p.Index] = Fix.Max(maxMass[p.Index], p.OrbitalMass);
                    maxCompute[p.Index] = Fix.Max(maxCompute[p.Index], p.Compute);
                }
            }
            foreach (var p in sim.Players)
                output.WriteLine(string.Create(inv, $"{minute,3} p{p.Index} {p.Materials.ToIntFloor(),6} {p.AdvancedMaterials.ToIntFloor(),5} {p.OrbitalMass.ToIntFloor(),5} {p.Helium3.ToIntFloor(),4} {p.Compute.ToIntFloor(),5} {p.EconomyIn(Simulation.Ground).EnergyProduced,5} {p.EconomyIn(Simulation.Ground).EnergyRatio,5} {sim.ThermalLoad(p.Index),3} {Frigates(sim, p.Index),3} {sim.ClimateDeg}"));
        }

        // A player driven off the Earth by the other bot lost its buildings there with it.
        Assert.All(sim.Players.Where(p => p.InTheatre(Simulation.Ground)), p =>
        {
            Assert.True(sim.Entities.Count(e => e.Alive && e.Owner == p.Index && e.Kind == EntityKind.Building && e.IsComplete && sim.BuildingDef(e).Age > 1) >= 3,
                $"p{p.Index} raised its age 2 buildings");
            Assert.True(maxCompute[p.Index] > Fix.Zero, $"p{p.Index} computes: the whole chain up to the Datacité ran");
        });
        Assert.All(sim.Players, p => Assert.True(maxMass[p.Index] > Fix.FromInt(sim.Content.OrbitArrivalStock.OrbitalMass), "the Pas de tir launched mass"));
        int frigates = Frigates(sim, 0) + Frigates(sim, 1);
        Assert.True(frigates >= 2, $"the orbit is fed: Frégates paid in Orbital mass and Advanced materials ({frigates})");
    }
}
