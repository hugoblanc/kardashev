using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>
/// Saudi Arabia (docs/design/civilisations/saudi_arabia.md): an oil rent that pays everything in Credits, then has to
/// diversify before its rent warms everyone's planet. The humour aims at the rent, the sovereign fund and the state
/// megaprojects, never at a people nor a faith. Names of real people and countries come from <see cref="RealWorldNames"/>.
/// </summary>
public sealed partial class GameContent
{
    public const string FacilityGuardKey = "facility_guard";
    public const string TurnkeyFrigateKey = "turnkey_frigate";
    public const string HeliumEscortKey = "helium_escort";
    public const string LineShipKey = "line_ship";
    public const string DiversificationTechKey = "saudi_diversification";

    private static void DefineSaudiArabia(GameContent c)
    {
        c.Add(new GeniusDef
        {
            Key = "saudi_genius", Name = RealWorldNames.SaudiGeniusName, Title = RealWorldNames.SaudiGeniusTitle,
            Inspiration = RealWorldNames.SaudiGeniusInspiration,
            Description = $"Le Fonds achète en gros : commission du Marché 20 % au lieu de 30 %. Dividendes d'{RealWorldNames.SaudiOilCompanyName} : +1,5 Crédit/s. Dès l'orbite ouverte (âge 2), le Fonds rachète les usines : +1 Crédit/s et Nanofabriques -20 % de Crédits consommés. Rendus 3D : Cohésion -5.",
            HostCost = new(0, 0, 300),
            Accelerator = GeniusCondition.Buildings, AcceleratorSource = EnergySource.Fossil, AcceleratorCount = 3,
            Modifiers = [new(Stat.TradeFee, -10), new(Stat.CreditsCentiPerSecond, 150), new(Stat.CohesionTarget, -5)],
            SignatureAge = 2,
            SignatureModifiers = [new(Stat.CreditsCentiPerSecond, 100), new(Stat.BuildingInput, -20, Building: NanofactoryKey)],
            Age3Modifiers = [new(Stat.BuildingCost, -20, Building: ScoopStationKey)],
            Age3Description = "Âge 3 : la rente change de puits, Stations d'écopage -20 %.",
        });
        c.Add(new NationDef
        {
            Key = "saudi_arabia", Name = RealWorldNames.SaudiName, Genius = "saudi_genius",
            Identity = "Une économie de rente qui paie tout en Crédits, puis qui doit se diversifier avant que sa rente ne réchauffe la planète de tout le monde.",
            Description = "Rente pétrolière : Centrales thermiques +15 % de MW et -20 % de combustible. Agriculture en zone aride : Fermes -10 %.",
            Modifiers = [new(Stat.FossilOutput, 15), new(Stat.FossilFuel, -20), new(Stat.FarmYield, -10)],
            UniqueUnits =
            [
                new(FacilityGuardKey, "barracks", Replaces: true),
                // The design adds both beside their common ship; beyond the system the bots train a fixed fleet, so a version
                // takes its common ship's place there (GABARIT.md, section 11).
                new(TurnkeyFrigateKey, OrbitalDockKey, Replaces: true),
                new(HeliumEscortKey, StellarYardKey, Replaces: false),
                new(LineShipKey, GalacticYardKey, Replaces: true),
            ],
            Ai = new NationAi(Rush: 72, Harass: 80, Timing: 120, Boom: 128, UniqueSharePercent: 60),
            // Its place in the AI race (Simulation.ArtificialIntelligence.cs), apart from its bonuses.
            AiCapacityPercent = 15, AiAlignmentPercent = -5,
            AiRace = "Le Fonds achète des puces en gros : capacité de l'IA +15 %, alignement -5 %.",
        });
    }

    private static void AddSaudiArabiaUnique(GameContent c)
    {
        // The Fantassin's place: the same gun and bonuses, paid more in Credits and less in Food (the nation's scarce
        // stock), a little tougher, trained faster. The design's 30 Food and 55 Credits starved the Normal and Hard bots of
        // Credits: they won 15 % of their games (saudi_arabia.md, Équilibre).
        c.Add(new UnitDef
        {
            Key = FacilityGuardKey, Name = "Garde des installations", Nation = "saudi_arabia", BaseUnit = "infantry",
            Description = "Fantassin payé un peu plus en Crédits et moins en Nourriture, un peu plus solide, recruté plus vite. Garde des chantiers nationaux.",
            Cost = new(40, 0, 30), Hp = 66, Armor = ArmorClass.Infantry,
            Speed = TilesPerSecond(220), Damage = 6, Range = Fix.FromInt(4), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Air, 100), new(ArmorClass.Vehicle, -40), new(ArmorClass.Building, -50)], TrainTicks = Seconds(13),
        });
        // The Frégate laser's place at the Dock: the same price at the Nanofabrique's and the Pas de tir's rates, paid
        // mostly in Credits, so it skips the Advanced materials bottleneck; a little more fragile, faster to line up.
        c.Add(new UnitDef
        {
            Key = TurnkeyFrigateKey, Name = "Frégate clé en main", Nation = "saudi_arabia", BaseUnit = FrigateKey, Theatre = OrbitTheatre, Age = 2,
            Description = "Frégate laser payée surtout en Crédits, livrée montée : un peu moins solide, plus vite alignée. Notice jamais ouverte.",
            Cost = new(0, 0, 240, AdvancedMaterials: 40, OrbitalMass: 120), Hp = 288, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(300), Radius = Fix.Cents(60), Damage = 20, Range = Fix.FromInt(6), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 50)], TrainTicks = Seconds(24), Pop = 2, SightTiles = 10,
        });
        // Beside the Frégate à bouclier de glace: no Flux in its price (kept for the Segments), Helium-3 instead, and fast
        // enough to reach a raided Station d'écopage in time; no gain in a straight fight.
        c.Add(new UnitDef
        {
            Key = HeliumEscortKey, Name = "Escorteur d'hélium", Nation = "saudi_arabia", BaseUnit = StellarFrigateKey, Theatre = SolarTheatre, Age = 3,
            Description = "Frégate rapide payée en Hélium-3, sans Flux : elle garde les Stations d'écopage. Le pétrole est d'hier, l'hélium est éternel, du moins jusqu'à la fin du gisement.",
            Cost = new(0, 0, 0, AdvancedMaterials: 90, Helium3: 130), Hp = 300, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(360), Radius = Fix.Cents(60), Damage = 16, Range = Fix.FromInt(5), AttackCooldownTicks = 25,
            Bonuses = [new(ArmorClass.Fighter, 110)], TrainTicks = Seconds(30), Pop = 2, SightTiles = 12,
        });
        // The Vaisseau-monde's place: the megaproject, a long ship that holds a star or a gate better than anyone and
        // hardly moves. Same prey (the Sentinelles), same predator (the Brise-coque).
        c.Add(new UnitDef
        {
            Key = LineShipKey, Name = "Vaisseau-ligne", Nation = "saudi_arabia", BaseUnit = WorldShipKey, Theatre = GalaxyTheatre, Age = 4,
            Description = "Vaisseau-monde tout en longueur : plus solide, plus lent, il tient une étoile ou un portail. Cent soixante-dix kilomètres sur la maquette, le premier tronçon est livré.",
            Cost = new(0, 0, 0, Flux: 240, ExoticMatter: 96), Hp = 1105, Armor = ArmorClass.Ship,
            Speed = TilesPerSecond(160), Radius = Fix.Cents(90), Damage = 18, Range = Fix.FromInt(6), AttackCooldownTicks = 20,
            Bonuses = [new(ArmorClass.Fighter, 200)], TrainTicks = Seconds(61), Pop = 4, SightTiles = 11,
        });

        // The one-way switch of saudi_arabia.md, section 4: it cancels the nation's two thermal bonuses for a solar and
        // business economy that lasts. Nothing gives the rent back. From the Canicules on (the design's own trigger for its
        // bots): open from the start, it was the best solar opening of the game for a player who never built a thermal
        // plant (review, finding 2).
        c.Add(new TechDef
        {
            Key = DiversificationTechKey, Name = "Plan de diversification", Nation = "saudi_arabia", Tag = EthicsTag.Virtuous,
            Description = "Quand vient la canicule, un cabinet de conseil livre quatre cents diapositives : la rente s'efface, le soleil prend le relais. Parcs solaires -20 % de coût et +15 % de MW, Centres d'affaires +10 %, Cohésion +5 ; les bonus thermiques de la nation sont perdus.",
            Cost = new(0, 150, 300), ResearchTicks = Seconds(60), Building = "hq", RequiresClimateTier = 1,
            Modifiers =
            [
                new(Stat.FossilOutput, -15), new(Stat.FossilFuel, 20),
                new(Stat.RenewableCost, -20), new(Stat.RenewableOutput, 15), new(Stat.BusinessIncome, 10), new(Stat.CohesionTarget, 5),
            ],
        });
    }
}
