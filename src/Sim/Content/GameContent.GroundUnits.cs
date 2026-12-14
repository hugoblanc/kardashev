using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Four ground units of age 1 that fill the holes of the first triangle (docs/design/unites-sol-age1.md): a long range
/// anti-infantry marksman and a medic at the Base militaire, a fast scout car that hunts artillery and workers and a
/// mobile anti-air battery at the Complexe industriel. Common to every nation.
/// Registered after every other unit, so that the indexes of age 1 and 2 never move (reference replays, saves).
/// </summary>
public sealed partial class GameContent
{
    public const string SniperKey = "sniper";
    public const string MedicKey = "medic";
    public const string ReconKey = "recon";
    public const string AntiAirKey = "antiair";

    private static void AddGroundUnits(GameContent c)
    {
        c.Add(new UnitDef
        {
            // Outranges everything but the artillery and picks soldiers off; paper-thin, and helpless against vehicles and drones.
            Key = SniperKey, Name = "Tireur d'élite", Cost = new(55, 0, 40), Hp = 45, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(200), Damage = 16, Range = Fix.FromInt(9), AttackCooldownTicks = 35,
            Bonuses = [new(ArmorClass.Infantry, 200), new(ArmorClass.Civilian, 100), new(ArmorClass.Vehicle, -75), new(ArmorClass.Air, -60),
                       new(ArmorClass.Siege, -50), new(ArmorClass.Building, -80)],
            TrainTicks = Seconds(20), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // No weapon: heals the wounded soldiers around it, and keeps behind the front while nobody needs it.
            Key = MedicKey, Name = "Infirmier", Cost = new(40, 0, 25), Hp = 50, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(220), Heal = 6, Range = Fix.FromInt(3), AttackCooldownTicks = Seconds(1),
            TrainTicks = Seconds(16), SightTiles = 8,
        });
        c.Add(new UnitDef
        {
            // The fastest ground unit: raids workers, runs down artillery and marksmen, loses any fair fight against an army.
            Key = ReconKey, Name = "Éclaireur", Cost = new(25, 45, 30), Hp = 100, Armor = ArmorClass.Vehicle,
            Speed = TilesPerSecond(360), Radius = Fix.Cents(45), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 16,
            Bonuses = [new(ArmorClass.Siege, 200), new(ArmorClass.Civilian, 120), new(ArmorClass.Infantry, -70), new(ArmorClass.Vehicle, -60),
                       new(ArmorClass.Air, -60), new(ArmorClass.Building, -70)],
            TrainTicks = Seconds(16), EnergyUpkeep = 1, SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // Shreds drones from beyond their reach, and is nearly harmless against everything that drives or walks.
            Key = AntiAirKey, Name = "Batterie antiaérienne", Cost = new(35, 75, 40), Hp = 140, Armor = ArmorClass.Vehicle,
            Speed = TilesPerSecond(180), Radius = Fix.Cents(50), Damage = 8, Range = Fix.FromInt(7), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Air, 400), new(ArmorClass.Infantry, -75), new(ArmorClass.Civilian, -50), new(ArmorClass.Vehicle, -60),
                       new(ArmorClass.Siege, -50), new(ArmorClass.Building, -80)],
            TrainTicks = Seconds(22), Pop = 2, EnergyUpkeep = 2, SightTiles = 9,
            // Its radar jams the link of the autonomous units around it (Simulation.Jamming.cs): the counter of the AI's units.
            JamRadiusTiles = 6,
        });
    }
}
