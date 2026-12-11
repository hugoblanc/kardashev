using System.Linq;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Tests;

/// <summary>
/// France (GameContent.Nation.France.cs, docs/design/civilisations/france.md): what its buildings train, its own power plant,
/// and the generic rules it relies on (a fusion-source plant is clean, only fossil plants take the fossil fuel upgrades).
/// The place of its ships in each triangle is in OrbitFleetTests, SolarFleetTests and GalaxyFleetTests.
/// </summary>
public class NationFranceTests
{
    private static Simulation Bench(string a = "france", string b = "usa")
    {
        var sim = Simulation.CreateBench(new MatchSetup { Seed = 3, Players = [new(a, 0), new(b, 1)] });
        for (int p = 0; p < 2; p++) sim.SandboxGive(p, new Cost(5000, 5000, 5000));
        return sim;
    }

    private static Entity SpawnNearHq(Simulation sim, int player, string key)
    {
        var hq = sim.Entities.First(e => e.Owner == player && e.Kind == EntityKind.Building && sim.BuildingDef(e).IsHeadquarters);
        for (int dx = -14; dx <= 14; dx += 4)
            for (int dy = -14; dy <= 14; dy += 4)
                if (System.Math.Abs(dx) + System.Math.Abs(dy) >= 8 && sim.SandboxSpawnBuilding(key, player, hq.Position.TileX + dx, hq.Position.TileY + dy) is { } b)
                    return b;
        throw new System.InvalidOperationException("no room for " + key);
    }

    [Fact]
    public void France_adds_the_chasseur_alpin_and_replaces_one_ship_on_each_map_from_its_age()
    {
        var c = GameContent.CreateDefault();
        int france = c.Nations.IndexOf("france");
        Assert.Equal(["infantry", "sniper", "medic", GameContent.AlpineChasseurKey], c.TrainsFor(france, c.Buildings["barracks"], 1));
        Assert.Equal(GameContent.AvisoKey, c.UnitFor(france, GameContent.FrigateKey, 2));
        Assert.Equal(GameContent.TokamakFrigateKey, c.UnitFor(france, GameContent.StellarFrigateKey, 3));
        Assert.Equal(GameContent.StarFortressKey, c.UnitFor(france, GameContent.WorldShipKey, 4));
        Assert.DoesNotContain(GameContent.FrigateKey, c.TrainsFor(france, c.Buildings[GameContent.OrbitalDockKey], 2));
        Assert.Equal(GameContent.FrigateKey, c.UnitFor(c.Nations.IndexOf("usa"), GameContent.FrigateKey, 2));
    }

    [Fact]
    public void The_nuclear_plant_is_french_and_waits_for_the_industrial_complex()
    {
        var sim = Bench();
        var plant = sim.Content.Buildings[GameContent.NuclearPlantKey];
        Assert.False(sim.MeetsRequirements(1, plant));
        Assert.False(sim.MeetsRequirements(0, plant));
        SpawnNearHq(sim, 0, "barracks");
        SpawnNearHq(sim, 0, "factory");
        SpawnNearHq(sim, 1, "barracks");
        SpawnNearHq(sim, 1, "factory");
        sim.Run(1);
        Assert.True(sim.MeetsRequirements(0, plant));
        Assert.False(sim.MeetsRequirements(1, plant));
    }

    [Fact]
    public void A_french_bot_builds_its_nuclear_plant()
    {
        // The bots' energy planner reads every plant of the content the player may build: no rule names this one.
        var sim = Simulation.Create(new MatchSetup { Seed = 4, Players = [new("france", 0), new("usa", 1)] });
        var bots = new[] { Kardashev.Bots.BotFactory.CreateBot(Kardashev.Bots.BotLevel.Normal, 0, seed: 4), Kardashev.Bots.BotFactory.CreateBot(Kardashev.Bots.BotLevel.Normal, 1, seed: 4) };
        bool built = false;
        for (int t = 0; t < 20 * 60 * Simulation.TicksPerSecond && !sim.IsOver && !built; t++)
        {
            sim.Step(bots.SelectMany(b => b.Think(sim)).ToList());
            if (t % 100 == 0)
                built = sim.Entities.Any(e => e.Alive && e.Owner == 0 && e.Kind == EntityKind.Building && e.IsComplete && sim.BuildingDef(e).Key == GameContent.NuclearPlantKey);
        }
        Assert.True(built, "aucune Centrale nucléaire achevée en 20 minutes");
    }

    [Fact]
    public void The_nuclear_plant_is_clean_takes_the_nuclear_bonus_and_burns_credits_untouched_by_the_fossil_upgrades()
    {
        var sim = Bench("france", "france");
        sim.Run(1);
        int before = sim.Players[0].EnergyFusion;
        SpawnNearHq(sim, 0, GameContent.NuclearPlantKey);
        // The fossil fuel upgrade of the thermal plant must not cut the uranium bill.
        sim.SandboxGrantTech(0, "thermal_relaxed");
        sim.Run(1);
        // 70 MW, +15 % from the Parc nucléaire: counted as fusion, so as clean energy for the Transition path.
        Assert.Equal(before + 70 * 115 / 100, sim.Players[0].EnergyFusion);
        Assert.True(sim.Players[0].CleanEnergyPercent > 0);

        var credits = sim.Players[0].Credits;
        var otherCredits = sim.Players[1].Credits;
        sim.Run(10 * Simulation.TicksPerSecond);
        // Ten seconds at 0.3 Credit/s, beside the same income as the other French seat, which has no plant.
        var paid = (sim.Players[1].Credits - otherCredits) - (sim.Players[0].Credits - credits);
        Assert.InRange(paid.ToIntRound(), 2, 4);
    }
}
