using Godot;
using static Kardashev.Client.Render.Models.ModelKit;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Provisional models of the orbit's content (lot 3): simple primitives, readable from the space board's zoom, until
/// the final models wait for Hugo's go (lot 9). Ships hover a little above the board; units face +X.
/// </summary>
public static class OrbitModels
{
    public const float Hover = 0.35f;

    public static readonly ModelSpec Dock = new(Kardashev.Sim.Content.GameContent.OrbitalDockKey, ModelKind.Building, 2.2f, 5, (o, s) => new DockModel(o, s));
    public static readonly ModelSpec CargoShip = new("cargo", ModelKind.Unit, 0.9f, 1, (o, s) => new ShipModel("cargo", o, s, ShipShape.Cargo)) { Machine = true };
    public static readonly ModelSpec Fighter = new("fighter", ModelKind.Unit, 0.8f, 1, (o, s) => new ShipModel("fighter", o, s, ShipShape.Fighter)) { Machine = true };
    public static readonly ModelSpec Frigate = new("frigate", ModelKind.Unit, 1.0f, 1, (o, s) => new ShipModel("frigate", o, s, ShipShape.Frigate)) { Machine = true };
    public static readonly ModelSpec Torpedo = new(Kardashev.Sim.Content.GameContent.TorpedoKey, ModelKind.Unit, 0.9f, 1, (o, s) => new ShipModel(Kardashev.Sim.Content.GameContent.TorpedoKey, o, s, ShipShape.Torpedo)) { Machine = true };
    public static readonly ModelSpec Platform = new(Kardashev.Sim.Content.GameContent.DefensePlatformKey, ModelKind.Building, 1.4f, 3, (o, s) => new PlatformModel(o, s));
    public static readonly ModelSpec Regolith = new("regolith", ModelKind.Node, 0.6f, 1, (o, s) => new RockModel("regolith", s, new Color(0.62f, 0.60f, 0.56f), Palette.Ore));
    public static readonly ModelSpec Asteroid = new("asteroid", ModelKind.Node, 0.8f, 1, (o, s) => new RockModel("asteroid", s, new Color(0.38f, 0.35f, 0.33f), Palette.Ore));

    internal static StandardMaterial3D Hull => Palette.Mat(Palette.MetalLight, 0.45f, 0.5f);
    internal static StandardMaterial3D Dark => Palette.Mat(Palette.Metal, 0.5f, 0.4f);
}
