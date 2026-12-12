using System;
using System.Collections.Generic;

namespace Kardashev.Sim.Content;

/// <summary>
/// The civilisations (docs/design/civilisations/GABARIT.md). Each one is a file, GameContent.Nation.&lt;Name&gt;.cs, with two
/// steps: Define (its genius and its NationDef, with the age 1 systems, so that the geniuses keep their indexes) and
/// AddUnique (its unique units, buildings and technologies, after every common definition, so that no index moves).
/// No rule of the simulation names a nation: a unique unit is a unit like the others, offered by <see cref="TrainsFor"/>.
/// </summary>
public sealed partial class GameContent
{
    /// <summary>One line per civilisation, in the order of the menu.</summary>
    private static readonly (Action<GameContent> Define, Action<GameContent> AddUnique)[] Civilisations =
    [
        (DefineUsa, AddUsaUnique),
        (DefineChina, AddChinaUnique),
        (DefineNigeria, AddNigeriaUnique),
        (DefineRussia, AddRussiaUnique),
        (DefineFrance, AddFranceUnique),
        (DefineIndia, AddIndiaUnique),
        (DefineJapan, AddJapanUnique),
        (DefineBrazil, AddBrazilUnique),
        (DefineSouthKorea, AddSouthKoreaUnique),
        (DefineSaudiArabia, AddSaudiArabiaUnique),
    ];

    private static void DefineNations(GameContent c)
    {
        foreach (var civ in Civilisations) civ.Define(c);
    }

    private static void AddNationContent(GameContent c)
    {
        foreach (var civ in Civilisations) civ.AddUnique(c);
        CheckNations(c);
        CheckGenericRules(c);
    }

    /// <summary>Ages a unit may require (<see cref="UnitDef.Age"/>): 1 to 4.</summary>
    private const int Ages = 4;
    private string[]?[]? _trains;
    private int[]?[]? _versions;

    /// <summary>A unit, building or nation added after a first look (tests that extend the default content): computed again.</summary>
    private void ForgetNationTables() { _trains = null; _versions = null; }

    /// <summary>
    /// What a building of this nation (index, -1 for none) trains at this age: its common units, each replaced by the
    /// nation's version from the version's age on, then the nation's added units (greyed by the screens until their age).
    /// </summary>
    public string[] TrainsFor(int nation, BuildingDef building, int age)
    {
        if (nation < 0 || nation >= Nations.Count) return building.Trains;
        var table = _trains ??= new string[]?[(Nations.Count) * Buildings.Count * Ages];
        int slot = (nation * Buildings.Count + building.Index) * Ages + System.Math.Min(System.Math.Max(age, 1), Ages) - 1;
        return table[slot] ??= ComputeTrains(Nations[nation], building, System.Math.Min(System.Math.Max(age, 1), Ages));
    }

    private string[] ComputeTrains(NationDef nation, BuildingDef building, int age)
    {
        var list = new List<string>(building.Trains);
        foreach (var nu in nation.UniqueUnits)
        {
            if (nu.Building != building.Key) continue;
            var unit = Units[nu.Unit];
            if (!nu.Replaces) list.Add(unit.Key);
            else if (age >= unit.Age) list[list.IndexOf(unit.BaseUnit!)] = unit.Key;
        }
        return list.ToArray();
    }

    /// <summary>The unit a nation trains for this common unit at this age: its own version when one replaces it, else the common one.</summary>
    public string UnitFor(int nation, string common, int age)
    {
        if (nation < 0 || nation >= Nations.Count) return common;
        foreach (var nu in Nations[nation].UniqueUnits)
            if (nu.Replaces && Units[nu.Unit].BaseUnit == common && age >= Units[nu.Unit].Age) return nu.Unit;
        return common;
    }

    /// <summary>Indexes of the units that are a version of this one (<see cref="UnitDef.BaseUnit"/>): they take its upgrades.</summary>
    public int[] VersionsOf(int unit)
    {
        var table = _versions ??= new int[]?[Units.Count];
        return table[unit] ??= ComputeVersions(unit);
    }

    private int[] ComputeVersions(int unit)
    {
        var list = new List<int>();
        string key = Units[unit].Key;
        foreach (var u in Units.All)
            if (u.BaseUnit == key) list.Add(u.Index);
        return list.ToArray();
    }

    /// <summary>Whether a building, unit or technology reserved to <paramref name="owner"/> (null: to none) may serve this nation.</summary>
    public static bool ForNation(string? owner, string nation) => owner == null || owner == nation;

    /// <summary>
    /// Refuses at start-up a civilisation that the generic rules could not play: a unique unit missing, of another
    /// nation, on another map than its building, listed twice, replacing a unit its building does not train or another
    /// version already replaces, or of a kind the bots do not train yet (GABARIT.md, "Ce que le cadre ne fait pas").
    /// </summary>
    internal static void CheckNations(GameContent c)
    {
        foreach (var nation in c.Nations.All)
        {
            if (!c.Geniuses.Contains(nation.Genius)) throw Bad(nation, $"génie inconnu {nation.Genius}");
            var listed = new List<string>();
            var replaced = new List<string>();
            foreach (var nu in nation.UniqueUnits)
            {
                if (listed.Contains(nu.Unit)) throw Bad(nation, $"{nu.Unit} listée deux fois");
                listed.Add(nu.Unit);
                if (!c.Units.Contains(nu.Unit)) throw Bad(nation, $"unité inconnue {nu.Unit}");
                if (!c.Buildings.Contains(nu.Building)) throw Bad(nation, $"bâtiment inconnu {nu.Building}");
                var unit = c.Units[nu.Unit];
                var building = c.Buildings[nu.Building];
                if (unit.Nation != nation.Key) throw Bad(nation, $"{nu.Unit} doit porter Nation = \"{nation.Key}\"");
                if (unit.Theatre != building.Theatre) throw Bad(nation, $"{nu.Unit} n'est pas sur la carte de {nu.Building}");
                // The base unit is its family: its upgrades, its place in the bots' mix, its model until it has its own.
                if (unit.BaseUnit is not { } baseKey || !c.Units.Contains(baseKey)) throw Bad(nation, $"{nu.Unit} : BaseUnit absente ou inconnue");
                if (c.Units[baseKey].Nation != null || c.Units[baseKey].Theatre != unit.Theatre) throw Bad(nation, $"{nu.Unit} : l'unité de base doit être commune et sur la même carte");
                if (nu.Replaces && Array.IndexOf(building.Trains, unit.BaseUnit) < 0)
                    throw Bad(nation, $"{nu.Unit} remplace {unit.BaseUnit ?? "rien"}, que {nu.Building} ne forme pas");
                if (Array.IndexOf(building.Trains, nu.Unit) >= 0) throw Bad(nation, $"{nu.Unit} ne doit pas être dans les Trains communs de {nu.Building}");
                if (nu.Replaces && replaced.Contains(nu.Building + "/" + baseKey)) throw Bad(nation, $"{baseKey} remplacée deux fois dans {nu.Building}");
                if (nu.Replaces) replaced.Add(nu.Building + "/" + baseKey);
                var family = c.Units[baseKey];
                // The bots train fighters only, chosen from what the building offers on the Earth and in the system;
                // in orbit they keep their three ships, so a version must take one's place there.
                if (family.CanGather || family.CanBuild || family.Delivers != Delivery.None || family.Damage <= 0 && family.Heal <= 0)
                    throw Bad(nation, $"{nu.Unit} : seule une unité de combat a des versions (les bots ne forment pas encore les autres)");
                if (!nu.Replaces && unit.Theatre is not (GroundTheatre or SolarTheatre))
                    throw Bad(nation, $"{nu.Unit} : sur cette carte, une unité propre remplace une unité commune (les bots n'y forment que leur flotte)");
            }
        }
        foreach (var u in c.Units.All)
            if (u.Nation != null && (!c.Nations.Contains(u.Nation) || Array.FindIndex(c.Nations[u.Nation].UniqueUnits, nu => nu.Unit == u.Key) < 0))
                throw new InvalidOperationException($"Unité {u.Key} réservée à {u.Nation}, mais absente de ses UniqueUnits.");
        foreach (var b in c.Buildings.All)
            if (b.Nation != null && !c.Nations.Contains(b.Nation)) throw new InvalidOperationException($"Bâtiment {b.Key} réservé à une nation inconnue {b.Nation}.");
        foreach (var t in c.Techs.All)
            if (t.Nation != null && !c.Nations.Contains(t.Nation)) throw new InvalidOperationException($"Technologie {t.Key} réservée à une nation inconnue {t.Nation}.");
    }

    private static InvalidOperationException Bad(NationDef nation, string why) => new($"Civilisation {nation.Key} : {why}.");
}
