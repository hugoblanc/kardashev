using System.Collections.Generic;
using Godot;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>Player-facing French texts that are not in the game content.</summary>
public static class Texts
{
    public static string Nation(string key) => key switch
    {
        "usa" => "États-Unis",
        "china" => "Chine",
        _ => key,
    };

    /// <summary>Keyboard shortcut of each build or train button.</summary>
    public static readonly Dictionary<string, Key> Hotkeys = new()
    {
        ["housing"] = Key.H, ["farm"] = Key.F, ["mine"] = Key.M, ["thermal"] = Key.T, ["solar"] = Key.P,
        ["business"] = Key.B, ["barracks"] = Key.C, ["factory"] = Key.I, ["spaceport"] = Key.E, ["hq"] = Key.G,
        ["worker"] = Key.O, ["infantry"] = Key.F, ["tank"] = Key.B, ["drone"] = Key.R, ["artillery"] = Key.T,
    };

    public static readonly Dictionary<string, string> Blurb = new()
    {
        ["hq"] = "Siège du pouvoir. Forme les ouvriers, reçoit nourriture et matériaux. Le perdre, c'est perdre la partie.",
        ["housing"] = "Loge 10 habitants de plus.",
        ["farm"] = "Source de nourriture inépuisable, 3 ouvriers à la fois.",
        ["mine"] = "Dépôt de matériaux à placer près des gisements et des forêts.",
        ["thermal"] = "Beaucoup d'énergie, bon marché, mais réchauffe le climat.",
        ["solar"] = "Énergie propre, plus chère et moins puissante.",
        ["business"] = "Produit des crédits en continu.",
        ["barracks"] = "Forme les fantassins.",
        ["factory"] = "Forme blindés, drones et artillerie.",
        ["spaceport"] = "Première étape vers l'âge planétaire.",
        ["worker"] = "Récolte, construit et répare.",
        ["infantry"] = "Polyvalent, efficace contre les drones.",
        ["tank"] = "Lourd, écrase l'infanterie.",
        ["drone"] = "Rapide, vole au-dessus des obstacles, chasse les blindés.",
        ["artillery"] = "Très longue portée, détruit les bâtiments.",
    };

    public static string Order(Entity e) => e.Order switch
    {
        OrderKind.Idle => "Au repos",
        OrderKind.Move => "En déplacement",
        OrderKind.AttackMove => "Attaque-déplacement",
        OrderKind.Attack => "Au combat",
        OrderKind.Gather => "Récolte",
        OrderKind.ReturnCargo => "Rapporte sa cargaison",
        OrderKind.Build => "Construction",
        _ => "",
    };

    public static string Resource(ResourceKind k) => k switch
    {
        ResourceKind.Food => "nourriture",
        ResourceKind.Materials => "matériaux",
        _ => "crédits",
    };

    public static string CostText(Cost c)
    {
        var parts = new List<string>();
        if (c.Food > 0) parts.Add($"{c.Food} nourriture");
        if (c.Materials > 0) parts.Add($"{c.Materials} matériaux");
        if (c.Credits > 0) parts.Add($"{c.Credits} crédits");
        return parts.Count == 0 ? "Gratuit" : string.Join(", ", parts);
    }
}
