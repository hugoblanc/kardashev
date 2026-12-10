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
    /// <summary>Pale sunlight: the Credits are a deeper gold, and both may sit in one cost line or tooltip.</summary>
    public static readonly Color Flux = new(1.00f, 0.96f, 0.70f);
    /// <summary>Vivid magenta: it sits beside the pale Flux in the galaxy's top bar, and is deeper than the Helium-3's pink.</summary>
    public static readonly Color ExoticMatter = new(1.00f, 0.30f, 0.62f);

    /// <summary>The age that brings a stock: before it, the stock is not in play and stays out of the top bar.</summary>
    public static int AgeOf(ResourceKind k) => k switch
    {
        ResourceKind.Food or ResourceKind.Materials or ResourceKind.Credits => 1,
        ResourceKind.Compute or ResourceKind.AdvancedMaterials or ResourceKind.OrbitalMass or ResourceKind.Helium3 => 2,
        ResourceKind.Flux => 3,
        ResourceKind.ExoticMatter => 4,
        _ => throw Cost.UnknownKind(k),
    };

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
        ResourceKind.ExoticMatter => "Matière exotique",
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
        ResourceKind.ExoticMatter => "matière exotique",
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
        ResourceKind.ExoticMatter => ExoticMatter,
        _ => throw Cost.UnknownKind(k),
    };

    /// <summary>"120 matériaux et 60 calcul" for a flow, "" when none.</summary>
    public static string Flow(Cost c, string separator = " et ") =>
        string.Join(separator, Cost.Kinds.Where(k => c[k] > 0).Select(k => $"{Texts.Count(c[k])} {Lower(k)}"));
}
