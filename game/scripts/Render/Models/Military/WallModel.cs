using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Mur (1x1), built by art/models/wall.py: a concrete post and four half slabs, one toward each side of the tile. Only the
/// slabs toward another wall or gate of the same owner show (<see cref="ModelState.Links"/>), so a line reads as one wall,
/// a corner as a corner; a lone stretch stands east-west.
/// </summary>
public sealed class WallModel : GlbModel
{
    public static readonly ModelSpec Spec = new(Kardashev.Sim.Content.GameContent.WallKey, ModelKind.Building, 1.2f, 1, (owner, seed) => new WallModel(owner, seed),
    [
        new("Chantier 40 %", ModelState.Default with { Progress = 0.4f, Links = WallLinks.East | WallLinks.West }),
        new("Ligne", ModelState.Default with { Links = WallLinks.East | WallLinks.West }),
        new("Coin", ModelState.Default with { Links = WallLinks.East | WallLinks.South }),
        new("Croisement", ModelState.Default with { Links = WallLinks.All }),
        new("En feu", ModelState.Default with { Health = 0.2f, Links = WallLinks.North | WallLinks.South }),
    ]);

    // Blender's +Y is the game's -Z (north) once exported to glTF.
    private readonly Node3D? _east, _west, _north, _south;

    private WallModel(int owner, int seed) : base(Kardashev.Sim.Content.GameContent.WallKey, owner, seed)
    {
        _east = Part("ArmXp");
        _west = Part("ArmXn");
        _north = Part("ArmYp");
        _south = Part("ArmYn");
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        int links = s.Links == 0 ? WallLinks.East | WallLinks.West : s.Links;
        Show(_east, links, WallLinks.East);
        Show(_west, links, WallLinks.West);
        Show(_north, links, WallLinks.North);
        Show(_south, links, WallLinks.South);
    }

    private static void Show(Node3D? arm, int links, int side)
    {
        if (arm != null) arm.Visible = (links & side) != 0;
    }
}

/// <summary>Bits of <see cref="ModelState.Links"/>: the sides of a wall's tile with a neighbour of its owner.</summary>
public static class WallLinks
{
    public const int East = 1, West = 2, South = 4, North = 8, All = 15;
}
