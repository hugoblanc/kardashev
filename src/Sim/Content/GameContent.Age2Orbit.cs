using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The orbit's first content (plan-technique-age2.md, lot 3): the Dock, anchor of the map, and three test
/// ships. Costs are provisional and paid in Materials and Credits until the age 2 resources exist (lot 6a);
/// the Dock gives no MW, because the power grid of each map comes with lot 4. Nothing of it can be reached in a
/// normal match yet: only the sandbox opens the orbit (<see cref="Simulation.SandboxAddOrbit"/>).
/// </summary>
public sealed partial class GameContent
{
    public const string OrbitalDockKey = "orbital_dock";

    private static void AddAge2Orbit(GameContent c)
    {
        c.Add(new UnitDef
        {
            Key = "cargo", Name = "Cargo", Theatre = OrbitTheatre, Cost = new(0, 70, 0), Hp = 120, Armor = ArmorClass.Civilian,
            Speed = TilesPerSecond(400), Radius = Fix.Cents(45), Damage = 0, CanGather = true, CanBuild = true,
            CarryCapacity = 20, GatherRate = Fix.Ratio(1, 10), TrainTicks = Seconds(15), SightTiles = 9,
        });
        c.Add(new UnitDef
        {
            Key = "fighter", Name = "Chasseur orbital", Theatre = OrbitTheatre, Cost = new(0, 60, 60), Hp = 90, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Civilian, 100)], TrainTicks = Seconds(18), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            Key = "frigate", Name = "Frégate laser", Theatre = OrbitTheatre, Cost = new(0, 120, 120), Hp = 320, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            TrainTicks = Seconds(30), Pop = 2, SightTiles = 10,
        });

        c.Add(new BuildingDef
        {
            Key = OrbitalDockKey, Name = "Dock orbital", Theatre = OrbitTheatre, Cost = new(0, 600, 400), Hp = 4000,
            Size = World.OrbitMapGenerator.DockSize, BuildTicks = Seconds(90), PopProvided = 10,
            Trains = ["cargo", "fighter", "frigate"], DropOff = [ResourceKind.Materials], SightTiles = 12,
        });

        c.Add(new ResourceNodeDef { Key = "regolith", Name = "Régolithe lunaire", Kind = NodeKind.Ore, Gives = ResourceKind.Materials, Amount = 800, MaxGatherers = 3 });
        c.Add(new ResourceNodeDef { Key = "asteroid", Name = "Astéroïde", Kind = NodeKind.Ore, Gives = ResourceKind.Materials, Amount = 400, MaxGatherers = 2 });
    }
}
