using System.Linq;
using Godot;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>Name and colour of each stock, the same in the top bar, the cost lines and the tooltips.</summary>
public static class StockStyle
{
    public static readonly Color Compute = new(0.45f, 0.85f, 0.95f);
    // Purple and azure, far enough apart to tell "30 40" (a Cargo) in a cost line: lavender and periwinkle were not.
    public static readonly Color AdvancedMaterials = new(0.80f, 0.58f, 1.00f);
    public static readonly Color OrbitalMass = new(0.42f, 0.70f, 1.00f);
    public static readonly Color Helium3 = new(0.95f, 0.55f, 0.80f);
    /// <summary>Provisional (sunlight gold) until lot 6a of plan-technique-age3.md settles the age 3 display.</summary>
    public static readonly Color Flux = new(1.00f, 0.86f, 0.35f);

    /// <summary>Label of the top bar: "Nourriture", "Hélium-3".</summary>
    public static string Title(ResourceKind k) => k switch
    {
        ResourceKind.Food => "Nourriture",
        ResourceKind.Materials => "Matériaux",
        ResourceKind.Credits => "Crédits",
        ResourceKind.Compute => "Calcul",
        ResourceKind.AdvancedMaterials => "Mat. avancés",
        ResourceKind.OrbitalMass => "Masse orbitale",
        ResourceKind.Helium3 => "Hélium-3",
        ResourceKind.Flux => "Flux",
        _ => throw Cost.UnknownKind(k),
    };

    /// <summary>Name inside a sentence or a cost: "250 matériaux avancés".</summary>
    public static string Lower(ResourceKind k) => k switch
    {
        ResourceKind.Food => "nourriture",
        ResourceKind.Materials => "matériaux",
        ResourceKind.Credits => "crédits",
        ResourceKind.Compute => "calcul",
        ResourceKind.AdvancedMaterials => "matériaux avancés",
        ResourceKind.OrbitalMass => "masse orbitale",
        ResourceKind.Helium3 => "hélium-3",
        ResourceKind.Flux => "flux",
        _ => throw Cost.UnknownKind(k),
    };

    public static Color Color(ResourceKind k) => k switch
    {
        ResourceKind.Food => UiTheme.Food,
        ResourceKind.Materials => UiTheme.Materials,
        ResourceKind.Credits => UiTheme.Credits,
        ResourceKind.Compute => Compute,
        ResourceKind.AdvancedMaterials => AdvancedMaterials,
        ResourceKind.OrbitalMass => OrbitalMass,
        ResourceKind.Helium3 => Helium3,
        ResourceKind.Flux => Flux,
        _ => throw Cost.UnknownKind(k),
    };

    /// <summary>"120 matériaux et 60 calcul" for a flow, "" when none.</summary>
    public static string Flow(Cost c, string separator = " et ") =>
        string.Join(separator, Cost.Kinds.Where(k => c[k] > 0).Select(k => $"{Texts.Count(c[k])} {Lower(k)}"));
}
