using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Finds the skinned characters on their own: every game/assets/models/&lt;role&gt;_&lt;nation&gt;.glb whose role is in
/// <see cref="Roles"/> becomes a <see cref="RigModel"/> under that key, so a new character is a new file and nothing else
/// (docs/design/personnages-kit.md). <see cref="ModelFactory.ModelKey(string, string?)"/> picks it for the owner's
/// nation; a nation without one keeps the shared model of the role.
/// </summary>
public static class RigCatalog
{
    public const string Folder = "res://assets/models";

    /// <summary>
    /// What a role looks like in the gallery (its states, in the order of the sheet) and its height in the gallery.
    /// Role keys are the content's unit keys, plus "striker" (the striking worker of ModelDressing's picket) and
    /// "genius" (gallery and portraits). The scout (recon) is a car: its driver is not a role here yet.
    /// </summary>
    public sealed record Role(string Key, string Name, float Height, ModelPose[] Poses);

    private static readonly ModelState Still = ModelState.Default;
    private static ModelState Moving(float speed, Cargo cargo = Cargo.None) => Still with { Speed = speed, Cargo = cargo };
    private static ModelState Gathering(string target) => Still with { Action = UnitAction.Gather, TargetKey = target };
    private static ModelState Firing(float sinceShot) => Still with { Action = UnitAction.Attack, SinceShot = sinceShot, Aiming = true };
    private static ModelState Gesture(string clip) => Still with { Gesture = clip };

    public static readonly IReadOnlyList<Role> Roles =
    [
        new("worker", "Ouvrier", 1.0f,
        [
            new("Repos", Still, 2.5f), new("Course", Moving(2.2f), 0.65f), new("Marche", Moving(0.8f), 1.3f),
            new("Retour, bois", Moving(2.2f, Cargo.Wood), 0.65f), new("Bois", Gathering("forest"), 0.97f),
            new("Minerai", Gathering("ore"), 1.25f), new("Ferme", Gathering("farm"), 2.5f),
            new("Chantier", Still with { Action = UnitAction.Build, TargetKey = "housing" }, 5.2f),
        ]),
        new("infantry", "Fantassin", 1.05f,
        [
            new("Repos", Still, 2.5f), new("Course", Moving(2.2f), 0.65f), new("Marche", Moving(0.8f), 1.3f),
            new("Visée", Firing(3f), 2.5f), new("Tir", Firing(0.05f), 1f), new("Rechargement", Still with { SinceShot = RigModel.FireWindow + 0.6f }, 1.6f),
        ]),
        new("sniper", "Tireur d'élite", 1.05f,
        [
            new("Repos", Still, 2.5f), new("Course", Moving(2.0f), 0.65f),
            new("Visée", Firing(3f), 2.5f), new("Tir", Firing(0.05f), 1f), new("Rechargement", Still with { SinceShot = RigModel.FireWindow + 0.6f }, 1.6f),
        ]),
        new("medic", "Infirmier", 1.0f, [new("Repos", Still, 2.5f), new("Course", Moving(2.2f), 0.65f), new("Soin", Firing(0.1f), 1f)]),
        new("genius", "Génie", 1.0f, [new("Repos", Still, 2.5f), new("Course", Moving(2.2f), 0.65f), new("Parle", Gesture("talk"), 2.9f), new("Montre", Gesture("point"), 2f)]),
        new("striker", "Piquet de grève", 1.0f, [new("Grève", Still, 2f)]),
    ];

    private static List<ModelSpec>? _specs;

    /// <summary>One spec per character file found, sorted by key.</summary>
    public static IReadOnlyList<ModelSpec> Specs => _specs ??= Discover();

    /// <summary>
    /// The role of a key "&lt;role&gt;_&lt;nation&gt;" whose nation is one of the game's, or null when it is not a character
    /// (a rigid model named "infantry_heavy" stays a rigid model).
    /// </summary>
    public static Role? RoleOf(string key)
    {
        int cut = key.IndexOf('_');
        if (cut <= 0 || !Nations.Contains(key[(cut + 1)..])) return null;
        string role = key[..cut];
        return Roles.FirstOrDefault(r => r.Key == role);
    }

    private static readonly Kardashev.Sim.Content.Registry<Kardashev.Sim.Content.NationDef> Nations =
        Kardashev.Sim.Content.GameContent.CreateDefault().Nations;

    private static List<ModelSpec> Discover()
    {
        var keys = DirAccess.GetFilesAt(Folder).Where(f => f.EndsWith(".glb")).Select(f => f[..^4])
            .Where(k => RoleOf(k) != null).Distinct().OrderBy(k => k, System.StringComparer.Ordinal);
        return keys.Select(SpecFor).ToList();
    }

    public static ModelSpec SpecFor(string key)
    {
        var role = RoleOf(key) ?? throw new System.ArgumentException($"{key} n'est pas un personnage <rôle>_<nation>");
        return new ModelSpec(key, ModelKind.Unit, role.Height, 1, (owner, seed) => new RigModel(key, owner, seed), role.Poses);
    }
}
