using System.Collections.Generic;
using System.Linq;
using Kardashev.Sim.Math;

namespace Kardashev.Sim.Content;

/// <summary>How hard a nation is to pick up (the choice-of-nation screen).</summary>
public enum NationDifficulty : byte { Easy, Medium, Demanding }

/// <summary>A line of a nation's sheet: what it says, and where it comes from ("Nation", "Génie, après 3 lancements"...).</summary>
public readonly record struct SheetLine(string Text, string Source);

/// <summary>A unique unit beside its family: where it trains, what it replaces, and how its figures differ from the family's.</summary>
public sealed record UniqueUnitSheet(UnitDef Unit, UnitDef Family, BuildingDef Building, bool Replaces, IReadOnlyList<string> Better, IReadOnlyList<string> Worse);

/// <summary>
/// A nation as the choice-of-nation screen shows it. The advantages, drawbacks and unit comparisons are read from the
/// content (its modifiers, its genius', its unique units against their family), so they follow every balance change; only
/// the difficulty and the advice are written by hand (<see cref="NationGuide"/>). Presentation only: no rule reads it.
/// </summary>
public sealed class NationSheet
{
    public required NationDef Nation { get; init; }
    public required GeniusDef Genius { get; init; }
    public required NationDifficulty Difficulty { get; init; }
    public required IReadOnlyList<SheetLine> Advantages { get; init; }
    public required IReadOnlyList<SheetLine> Drawbacks { get; init; }
    public required IReadOnlyList<UniqueUnitSheet> Units { get; init; }
    /// <summary>The technologies and buildings only this nation has.</summary>
    public required IReadOnlyList<TechDef> Techs { get; init; }
    public required IReadOnlyList<BuildingDef> Buildings { get; init; }
    /// <summary>"Comment en tirer parti": the hand-written advice, names resolved from the content.</summary>
    public required IReadOnlyList<string> Tips { get; init; }

    public static string DifficultyName(NationDifficulty d) => d switch
    {
        NationDifficulty.Easy => "Facile",
        NationDifficulty.Medium => "Moyenne",
        _ => "Exigeante",
    };

    /// <summary>The source of the genius' age 4 lines, which the menu hides while age 4 cannot be chosen there.</summary>
    public const string Age4GeniusSource = "Génie, âge 4";

    public static NationSheet Build(GameContent c, string key)
    {
        var nation = c.Nations[key];
        var genius = c.Geniuses[nation.Genius];
        var guide = NationGuide.For(key);
        var good = new List<SheetLine>();
        var bad = new List<SheetLine>();
        void Add(IEnumerable<Modifier> mods, string source)
        {
            foreach (var (text, isGood) in Lines(c, key, mods))
                (isGood ? good : bad).Add(new SheetLine(text, source));
        }
        Add(nation.Modifiers, "Nation");
        if (nation.ExtraStartingWorkers != 0)
            (nation.ExtraStartingWorkers > 0 ? good : bad).Add(new SheetLine($"{Signed(nation.ExtraStartingWorkers)} ouvriers au départ", "Nation"));
        Add(genius.Modifiers, "Génie");
        Add(genius.SignatureModifiers, SignatureSource(c, genius));
        Add(genius.Age3Modifiers, "Génie, âge 3");
        Add(genius.Age4Modifiers, Age4GeniusSource);
        return new NationSheet
        {
            Nation = nation, Genius = genius, Difficulty = guide?.Difficulty ?? NationDifficulty.Medium,
            Advantages = good, Drawbacks = bad,
            Units = nation.UniqueUnits.Select(nu => UnitSheet(c, nu)).ToList(),
            Techs = c.Techs.All.Where(t => t.Nation == key).ToList(),
            Buildings = c.Buildings.All.Where(b => b.Nation == key).ToList(),
            Tips = guide == null ? [] : guide.Tips.Select(t => NationGuide.Render(c, key, t)).ToList(),
        };
    }

    /// <summary>When the genius' signature effects start: after its launches, from an age, at a number of workers.</summary>
    public static string SignatureSource(GameContent c, GeniusDef g) =>
        g.SignatureLaunches > 0 ? $"Génie, après {g.SignatureLaunches} lancements"
        : g.SignatureAge > 0 ? $"Génie, dès l'âge {g.SignatureAge}"
        : g.SignatureWorkers > 0 ? $"Génie, à {g.SignatureWorkers} ouvriers"
        : g.SignatureTech != null ? $"Génie, avec {c.Techs[g.SignatureTech].Name}"
        : "Génie";

    // Modifiers ----------------------------------------------------------------------------------

    internal enum Shown : byte { Percent, Points, CentiCredits, Credits, Mw, Count, Hundredths }

    /// <summary>
    /// How a stat reads: its label, whether a higher value helps its owner, how its value is shown, and whether the value is
    /// shown negated (a stat that counts what is avoided, like <see cref="Stat.ClimateFarmResilience"/>, reads as a loss cut).
    /// Null for a stat no sheet knows yet: the nation sheet test fails on it.
    /// </summary>
    internal static (string Label, bool HigherHelps, Shown Shown, bool Negate)? Info(Stat s) => s switch
    {
        Stat.GatherRate => ("Collecte", true, Shown.Percent, false),
        Stat.FarmYield => ("Rendement", true, Shown.Percent, false),
        Stat.BusinessIncome => ("Revenus", true, Shown.Percent, false),
        Stat.CreditsCentiPerSecond => ("Revenu", true, Shown.CentiCredits, false),
        Stat.RenewableCost => ("Coût", false, Shown.Percent, false),
        Stat.RenewableOutput or Stat.FossilOutput or Stat.FusionOutput => ("MW produits", true, Shown.Percent, false),
        Stat.Emissions => ("Émissions", false, Shown.Percent, false),
        Stat.UnitProductionSpeed => ("Vitesse de formation des unités", true, Shown.Percent, false),
        Stat.ResearchSpeed => ("Vitesse de recherche", true, Shown.Percent, false),
        Stat.BuildSpeed => ("Vitesse de construction", true, Shown.Percent, false),
        Stat.VehicleUpkeep => ("Électricité consommée par les véhicules", false, Shown.Percent, false),
        Stat.LaunchCost => ("Coût des lancements", false, Shown.Percent, false),
        Stat.PlanetaryCost => ("Coût du Projet planétaire", false, Shown.Percent, false),
        Stat.CohesionTarget => ("Cohésion", true, Shown.Points, false),
        Stat.ClimateFarmResilience => ("Pertes agricoles dues au climat", true, Shown.Percent, true),
        Stat.HomeDefense => ("Défense près du Centre de gouvernement", true, Shown.Percent, false),
        Stat.MaterialsGather => ("Matériaux récoltés", true, Shown.Percent, false),
        Stat.FossilFuel => ("Combustible", false, Shown.Percent, false),
        Stat.MilitaryProductionSpeed => ("Vitesse de formation des unités de combat", true, Shown.Percent, false),
        Stat.InfantryArmor => ("Dégâts subis par l'infanterie", true, Shown.Percent, true),
        Stat.VehicleArmor => ("Dégâts subis par les véhicules", true, Shown.Percent, true),
        // +1 consumes 1 MW less (Stat.BuildingEnergy).
        Stat.BuildingEnergy => ("Électricité consommée", true, Shown.Mw, true),
        Stat.BuildingPop => ("Population logée", true, Shown.Count, false),
        Stat.OrbitalGather => ("Collecte en orbite", true, Shown.Percent, false),
        Stat.BuildingOutput => ("Production", true, Shown.Percent, false),
        Stat.BuildingInput => ("Consommation", false, Shown.Percent, false),
        Stat.FluxYield => ("Flux produit", true, Shown.Percent, false),
        Stat.UnitCost or Stat.BuildingCost => ("Coût", false, Shown.Percent, false),
        Stat.UnitHealth => ("PV", true, Shown.Percent, false),
        Stat.BuildingRange => ("Portée", true, Shown.Percent, false),
        Stat.BuildingDamage or Stat.UnitDamage => ("Dégâts", true, Shown.Percent, false),
        Stat.Helium3Depletion => ("Hélium-3 prélevé aux gisements", false, Shown.Percent, false),
        Stat.CohesionPerBuildings => ("Cohésion par groupe de bâtiments", true, Shown.Points, false),
        Stat.OthersFluxYield => ("Flux des autres joueurs", false, Shown.Percent, false),
        Stat.Helium3Gather => ("Hélium-3 récolté", true, Shown.Percent, false),
        Stat.UnitRange => ("Portée", true, Shown.Hundredths, false),
        Stat.UnitArmor => ("Dégâts subis", true, Shown.Percent, true),
        Stat.GarrisonDamage => ("Dégâts par unité abritée", true, Shown.Percent, false),
        Stat.TradeFee => ("Commission du Marché", false, Shown.Points, false),
        Stat.DisasterDamage => ("Dégâts des catastrophes", false, Shown.Percent, false),
        Stat.DisasterIncome => ("À chaque catastrophe sur la Terre", true, Shown.Credits, false),
        Stat.PredatoryCohesion => ("Cohésion perdue par les choix prédateurs", false, Shown.Percent, false),
        Stat.AllEmissions => ("Émissions de tous les joueurs", false, Shown.Percent, false),
        Stat.BuildingHealth => ("PV", true, Shown.Percent, false),
        Stat.ExoticMatterGather => ("Matière exotique récoltée", true, Shown.Percent, false),
        Stat.ExoticMatterDepletion => ("Matière exotique prélevée aux gisements", false, Shown.Percent, false),
        Stat.PortalTransit => ("Durée du transit par les Portails", false, Shown.Percent, false),
        Stat.CohesionPerHeldStars => ("Cohésion par groupe d'étoiles tenues", true, Shown.Points, false),
        _ => null,
    };

    /// <summary>
    /// The lines of a list of modifiers, each with whether it helps its owner; modifiers of one stat and one value on several
    /// units or buildings share a line ("Blindé, Artillerie : coût -15 %").
    /// </summary>
    public static IEnumerable<(string Text, bool Good)> Lines(GameContent c, string nation, IEnumerable<Modifier> mods)
    {
        var groups = new List<(Modifier First, List<string> Subjects)>();
        foreach (var m in mods)
        {
            var subjects = Subjects(c, nation, m);
            int i = groups.FindIndex(g => g.First.Stat == m.Stat && g.First.Value == m.Value && g.First.PerMinute == m.PerMinute
                                          && g.Subjects.Count > 0 && subjects.Count > 0);
            if (i >= 0) { foreach (var s in subjects) if (!groups[i].Subjects.Contains(s)) groups[i].Subjects.Add(s); }
            else groups.Add((m, subjects));
        }
        foreach (var (m, subjects) in groups) yield return Line(c, m, subjects);
    }

    /// <summary>What a modifier applies to, by name: its unit, its building, or the power plants of its energy source.</summary>
    private static List<string> Subjects(GameContent c, string nation, Modifier m)
    {
        if (m.Unit != null)
        {
            int n = c.Nations.Contains(nation) ? c.Nations.IndexOf(nation) : -1;
            return [c.Units[c.UnitFor(n, m.Unit, MatchSetup.MaxSupportedAge)].Name];
        }
        if (m.Building != null) return [c.Buildings[m.Building].Name];
        EnergySource? source = m.Stat switch
        {
            Stat.RenewableCost or Stat.RenewableOutput => EnergySource.Renewable,
            Stat.FossilOutput or Stat.FossilFuel => EnergySource.Fossil,
            Stat.FusionOutput => EnergySource.Fusion,
            _ => null,
        };
        if (source is { } s)
            return c.Buildings.All.Where(b => b.Source == s && b.EnergyDelta > 0 && GameContent.ForNation(b.Nation, nation)).Select(b => b.Name).ToList();
        string? one = m.Stat switch
        {
            Stat.FarmYield => "farm",
            Stat.BusinessIncome => "business",
            _ => null,
        };
        return one != null && c.Buildings.Contains(one) ? [c.Buildings[one].Name] : [];
    }

    private static (string Text, bool Good) Line(GameContent c, Modifier m, List<string> subjects)
    {
        var info = Info(m.Stat);
        if (info is not { } i) return ($"{m.Stat} {Signed(m.Value)}", m.Value > 0);
        bool good = (m.Value > 0) == i.HigherHelps;
        int shown = i.Negate ? -m.Value : m.Value;
        string value = i.Shown switch
        {
            Shown.Percent => $"{Signed(shown)} %",
            Shown.Points when m.Stat == Stat.TradeFee => $"{c.Market.Commission(m.Value)} % au lieu de {c.Market.CommissionPercent} %",
            Shown.Points => Signed(shown),
            Shown.CentiCredits => $"{SignedHundredths(shown)} Crédit{(System.Math.Abs(shown) >= 200 ? "s" : "")}/s",
            Shown.Credits => $"{Signed(shown)} Crédits",
            Shown.Mw => $"{Signed(shown)} MW",
            Shown.Hundredths => $"{SignedHundredths(shown)} case",
            _ => Signed(shown),
        };
        if (m.PerMinute != 0) value += $" ({Signed(m.PerMinute)} par minute)";
        // "Coût" reads "coût" after its subject; an acronym ("MW", "PV") keeps its capitals.
        string after = i.Label.Length > 1 && char.IsUpper(i.Label[1]) ? i.Label : $"{char.ToLowerInvariant(i.Label[0])}{i.Label[1..]}";
        // A building that makes Compute only (the Centre de données): "calcul" says what grows, in a line short enough not to wrap.
        if (m.Stat == Stat.BuildingOutput && m.Building != null && c.Buildings[m.Building].ProducesPerMinute is var made
            && made.Compute > 0 && made == new Cost(0, 0, 0, Compute: made.Compute))
            after = "calcul";
        string label = subjects.Count > 0 ? $"{string.Join(", ", subjects)} : {after}" : m.Stat switch
        {
            Stat.UnitCost => "Coût des unités",
            Stat.BuildingCost => "Coût des bâtiments",
            Stat.UnitHealth => "PV des unités",
            Stat.UnitDamage => "Dégâts des unités",
            Stat.BuildingOutput => "Production des bâtiments",
            Stat.BuildingInput => "Consommation des bâtiments",
            _ => i.Label,
        };
        // A sum of Credits reads value first: "+150 Crédits à chaque catastrophe sur la Terre".
        return (i.Shown == Shown.Credits ? $"{value} {char.ToLowerInvariant(label[0])}{label[1..]}" : $"{label} {value}", good);
    }

    private static string Signed(int v) => v > 0 ? $"+{v}" : v < 0 ? $"-{-v}" : "0";

    /// <summary>A signed value in hundredths, French style: "+1,5" for 150, "-0,25" for -25.</summary>
    private static string SignedHundredths(int v) => (v < 0 ? "-" : "+") + Unsigned(v);

    private static string Unsigned(int hundredths)
    {
        int a = hundredths < 0 ? -hundredths : hundredths;
        return $"{a / 100}{Cents(a)}";
    }

    /// <summary>The decimals of a value in hundredths, French style: ",5" for 150, ",25" for 125, "" for 200.</summary>
    private static string Cents(int hundredths)
    {
        int frac = (hundredths < 0 ? -hundredths : hundredths) % 100;
        return frac == 0 ? "" : frac % 10 == 0 ? $",{frac / 10}" : $",{frac:00}";
    }

    // Unique units -------------------------------------------------------------------------------

    private static UniqueUnitSheet UnitSheet(GameContent c, NationUnit nu)
    {
        var u = c.Units[nu.Unit];
        var f = c.Units[u.BaseUnit!];
        var better = new List<string>();
        var worse = new List<string>();
        void Compare(string what, long mine, long theirs, bool higherHelps)
        {
            if (theirs <= 0 || mine <= 0) return;
            long pct = ((mine - theirs) * 200 / theirs + (mine >= theirs ? 1 : -1)) / 2;
            if (System.Math.Abs(pct) < 3) return;
            ((pct > 0) == higherHelps ? better : worse).Add($"{what} {(pct > 0 ? "+" : "-")}{System.Math.Abs(pct)} %");
        }
        Compare("PV", u.Hp, f.Hp, true);
        if (u.Damage > 0 && f.Damage > 0)
            Compare("Dégâts/s", (long)u.Damage * f.AttackCooldownTicks, (long)f.Damage * u.AttackCooldownTicks, true);
        if (u.Damage > 0 && f.Damage > 0 && u.Range != f.Range)
            (u.Range > f.Range ? better : worse).Add($"Portée {Tiles(u.Range)} au lieu de {Tiles(f.Range)}");
        Compare("Vitesse", u.Speed.Raw, f.Speed.Raw, true);
        if (u.SightTiles != f.SightTiles) (u.SightTiles > f.SightTiles ? better : worse).Add($"Vue {u.SightTiles} au lieu de {f.SightTiles}");
        Compare("Formation", u.TrainTicks, f.TrainTicks, false);
        if (u.Pop != f.Pop) (u.Pop < f.Pop ? better : worse).Add($"Population {u.Pop} au lieu de {f.Pop}");
        if (u.EnergyUpkeep > f.EnergyUpkeep) worse.Add($"Consomme {u.EnergyUpkeep} MW");
        if (u.Damage == 0 && f.Damage > 0) worse.Add("Sans arme");
        if (u.RepairPerSecond > f.RepairPerSecond) better.Add($"Répare {u.RepairPerSecond} PV/s autour de lui");
        if (u.RegenPerSecond > f.RegenPerSecond) better.Add("Se répare hors du combat");
        if (u.CamouflageForestTiles > f.CamouflageForestTiles) better.Add("Camouflé immobile près des arbres");
        if (u.SplashRadius > f.SplashRadius) better.Add("Dégâts de zone");
        if (u.MinRange > f.MinRange) worse.Add($"Portée minimale {Tiles(u.MinRange)}");
        bool shells = u.ShellSpeed > Fix.Zero && f.ShellSpeed <= Fix.Zero;
        if (shells) worse.Add("Tire des obus : ne touche pas les unités volantes");
        // Only a change of role: a bonus that moves by half the damage or more (a shell already says it misses the air).
        foreach (var armor in System.Enum.GetValues<ArmorClass>())
        {
            int mine = Bonus(u, armor), theirs = Bonus(f, armor);
            if (System.Math.Abs(mine - theirs) < RoleChange || shells && armor == ArmorClass.Air) continue;
            string was = theirs == 0 ? "" : $" au lieu de {Signed(theirs)} %";
            (mine > theirs ? better : worse).Add($"Contre {Against(armor)} {Signed(mine)} %{was}");
        }
        foreach (var k in Cost.Kinds)
        {
            int mine = u.Cost[k], theirs = f.Cost[k];
            if (mine == theirs) continue;
            (mine < theirs ? better : worse).Add(theirs == 0 ? $"Coûte aussi {mine} {StockName(k)}"
                : mine == 0 ? $"Ne coûte plus de {StockName(k)}" : $"Coût : {mine} {StockName(k)} au lieu de {theirs}");
        }
        return new UniqueUnitSheet(u, f, c.Buildings[nu.Building], nu.Replaces, better, worse);
    }

    private const int RoleChange = 50;

    private static int Bonus(UnitDef u, ArmorClass armor)
    {
        foreach (var b in u.Bonuses) if (b.Against == armor) return b.Percent;
        return 0;
    }

    private static string Against(ArmorClass armor) => armor switch
    {
        ArmorClass.Civilian => "les civils",
        ArmorClass.Infantry => "l'infanterie",
        ArmorClass.Vehicle => "les véhicules",
        ArmorClass.Air => "les unités aériennes",
        ArmorClass.Siege => "les unités de siège",
        ArmorClass.Building => "les bâtiments",
        ArmorClass.Ship => "les vaisseaux",
        ArmorClass.Fighter => "les chasseurs",
        ArmorClass.Torpedo => "les torpilleurs",
        ArmorClass.Drone => "les drones",
        _ => armor.ToString(),
    };

    /// <summary>A stock as the player reads it in a price, like the client's StockStyle.Lower.</summary>
    private static string StockName(ResourceKind k) => k switch
    {
        ResourceKind.Food => "nourriture",
        ResourceKind.Materials => "matériaux",
        ResourceKind.Credits => "Crédits",
        ResourceKind.Compute => "calcul",
        ResourceKind.AdvancedMaterials => "matériaux avancés",
        ResourceKind.OrbitalMass => "masse orbitale",
        ResourceKind.Helium3 => "hélium-3",
        ResourceKind.Flux => "flux",
        ResourceKind.ExoticMatter => "matière exotique",
        _ => k.ToString(),
    };

    /// <summary>A distance in tiles, French style: "4", "3,5".</summary>
    private static string Tiles(Fix f) => Unsigned((int)(f.Raw * 100 / Fix.OneRaw));
}
