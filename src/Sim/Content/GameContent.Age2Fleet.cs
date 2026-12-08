using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// The war in orbit (plan-technique-age2.md, lot 6b; design-age2-planetaire.md, section 3): the triangle
/// Chasseur > Torpilleur > Frégate > Chasseur, the defence platform, and the debris fields that every orbital
/// loss leaves behind (Simulation.Debris.cs).
/// Each ship has its own armour class, so that each bonus of the triangle hits one ship and only that one.
/// </summary>
public sealed partial class GameContent
{
    public const string FighterKey = "fighter";
    public const string FrigateKey = "frigate";
    public const string TorpedoKey = "torpedo";
    public const string DefensePlatformKey = "defense_platform";

    /// <summary>Debris counter of a map at which no new field is laid: the counter can never run away (no Kessler cascade in the MVP).</summary>
    public int DebrisCounterMax { get; init; } = 100;
    /// <summary>A field holds at most this much debris: a new loss inside a full field adds nothing more.</summary>
    public int DebrisFieldMaxMass { get; init; } = 30;
    /// <summary>Debris mass of a loss: its full hit points divided by this, between 2 and 20 (a Chasseur 2, a Frégate 8, a Dock 20).</summary>
    public int DebrisHpPerMass { get; init; } = 40;
    public int DebrisLifetimeTicks { get; init; } = Seconds(120);
    /// <summary>In the dense zone of a map (the low orbit, where the Docks are), a field is half as heavy again and lasts twice as long.</summary>
    public int DebrisDenseLifetimeTicks { get; init; } = Seconds(240);
    /// <summary>Hit points per second taken inside a field: 1, plus one per this much mass left in it.</summary>
    public int DebrisMassPerDamage { get; init; } = 5;

    /// <summary>Earth sectors shown by the Constellations of a player: one each, nearest the player's start first (section 2, "Vision").</summary>
    public int ConstellationSectorColumns { get; init; } = 3;
    public int ConstellationSectorRows { get; init; } = 2;

    private static void AddAge2Fleet(GameContent c)
    {
        c.Add(new UnitDef
        {
            // Fast and light: hunts the Cargos, the Constellations and the slow Torpilleurs.
            Key = FighterKey, Name = "Chasseur orbital", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 60, OrbitalMass: 60), Hp = 90, Armor = ArmorClass.Fighter,
            Speed = TilesPerSecond(600), Radius = Fix.Cents(40), Damage = 8, Range = Fix.FromInt(4), AttackCooldownTicks = 15,
            Bonuses = [new(ArmorClass.Civilian, 100), new(ArmorClass.Torpedo, 100)], TrainTicks = Seconds(18), SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // The line of battle: its close defence lasers shred Chasseurs.
            Key = FrigateKey, Name = "Frégate laser", Theatre = OrbitTheatre, Cost = new(0, 0, 0, AdvancedMaterials: 120, OrbitalMass: 120), Hp = 320, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 50)], TrainTicks = Seconds(30), Pop = 2, SightTiles = 10,
        });
        c.Add(new UnitDef
        {
            // Long range and slow: its kinetic shots break Frégates and orbital buildings, but miss the nimble Chasseurs.
            Key = TorpedoKey, Name = "Torpilleur cinétique", Theatre = OrbitTheatre,
            Cost = new(0, 0, 0, Compute: 20, AdvancedMaterials: 80, OrbitalMass: 100), Hp = 200, Armor = ArmorClass.Torpedo,
            Speed = TilesPerSecond(220), Radius = Fix.Cents(55), Damage = 45, Range = Fix.FromInt(8), AttackCooldownTicks = 50,
            Bonuses = [new(ArmorClass.Ship, 75), new(ArmorClass.Building, 75), new(ArmorClass.Fighter, -50)],
            TrainTicks = Seconds(28), Pop = 2, SightTiles = 11,
        });
        c.Add(new BuildingDef
        {
            // A laser turret that outranges every ship, Torpilleurs included; built by the Cargos anywhere in orbit.
            Key = DefensePlatformKey, Name = "Plateforme de défense", Theatre = OrbitTheatre, Age = 2,
            Cost = new(0, 0, 0, AdvancedMaterials: 150, OrbitalMass: 150), Hp = 1500, Size = 3, BuildTicks = Seconds(40),
            Damage = 25, Range = Fix.FromInt(10), AttackCooldownTicks = 25, SightTiles = 12,
        });
    }
}
