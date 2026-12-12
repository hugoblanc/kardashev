using System;
using System.Collections.Generic;
using System.Linq;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Regional building styles, shared by several nations as in Age of Empires (art/lib/architecture.py): same footprint,
/// silhouette and animated parts as the common model, with another roof shape, facade and a few details.
/// A building with a variant for a style has a model "&lt;key&gt;_&lt;style&gt;"; <see cref="ModelFactory.ModelKey(string, string?)"/>
/// picks it for the owner's nation. Rendering only: the simulation and the content never see a style.
/// </summary>
public static class ArchitectureStyles
{
    public sealed record Style(string Key, string Name, string[] Nations);

    /// <summary>The common models are the European style: it has no variant files.</summary>
    public const string Common = "europe";

    public static readonly IReadOnlyList<Style> All =
    [
        new(Common, "Europe", ["france", "russia"]),
        new("northamerica", "Amérique du Nord", ["usa"]),
        new("eastasia", "Asie de l'Est", ["china", "japan", "south_korea"]),
        new("middleeast", "Moyen-Orient et Asie du Sud", ["saudi_arabia", "india"]),
        new("tropical", "Afrique et Amérique latine", ["nigeria", "brazil"]),
    ];

    private static readonly Dictionary<string, Style> ByNation = All.SelectMany(s => s.Nations.Select(n => (n, s))).ToDictionary(p => p.n, p => p.s);

    /// <summary>The style a nation builds in, or null for a nation no style lists (drawn with the common models).</summary>
    public static Style? Of(string? nation) => nation != null ? ByNation.GetValueOrDefault(nation) : null;

    /// <summary>The model key of a building in the nation's style ("hq_eastasia"), or null for the common style.</summary>
    public static string? VariantKey(string key, string? nation) =>
        Of(nation) is { Key: not Common } style ? $"{key}_{style.Key}" : null;

    /// <summary>
    /// One spec per regional style whose .glb exists (art/build.sh &lt;key&gt;_&lt;style&gt;): a missing variant falls back on the
    /// common model instead of a placeholder box. <paramref name="make"/> builds the spec of a variant key.
    /// </summary>
    public static ModelSpec[] Variants(string key, Func<string, ModelSpec> make) =>
        All.Where(s => s.Key != Common).Select(s => $"{key}_{s.Key}")
            .Where(k => Godot.FileAccess.FileExists($"{RigCatalog.Folder}/{k}.glb")).Select(make).ToArray();
}
