namespace Kardashev.Sim.Content;

/// <summary>
/// The solar system's economy beyond the Flux of the Forge and the Segments (plan-technique-age3.md, lot 6a;
/// design-age3-stellaire.md, sections 3 and 4): the Substrat de calcul turns Flux into Compute, and the Station
/// d'écopage takes the Helium-3 of the gas giants, so that the swarms need not fly it back to a far Forge.
/// The flows, per minute: a Segment gives 60 Flux, a Substrat burns 30 of them for 60 Compute, as much as a Centre de données
/// of the Earth makes for 60 MW of its grid. Without Flux in stock, a Substrat stops (the converter rule of age 2).
/// Lot 10 moved half of their Advanced materials to Flux, at the same total price (see GameContent.Age3Fleet.cs).
/// </summary>
public sealed partial class GameContent
{
    public const string ComputeSubstrateKey = "compute_substrate";
    public const string ScoopStationKey = "scoop_station";

    private static void AddAge3Economy(GameContent c)
    {
        // Half a Segment's Flux for a Centre de données's Compute: one Segment keeps two running.
        c.Add(new BuildingDef
        {
            Key = ComputeSubstrateKey, Name = "Substrat de calcul", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 125, Flux: 275), Hp = 1000, Size = 3, BuildTicks = Seconds(60), SightTiles = 6,
            ConsumesPerMinute = new(0, 0, 0, Flux: 30), ProducesPerMinute = new(0, 0, 0, Compute: 60),
        });
        // A drop-off of Helium-3 only: the Advanced materials of the belt and the rocky planets still go to a Forge.
        c.Add(new BuildingDef
        {
            Key = ScoopStationKey, Name = "Station d'écopage", Theatre = SolarTheatre, Age = 3,
            Cost = new(0, 0, 0, AdvancedMaterials: 100, Flux: 200), Hp = 1200, Size = 3, BuildTicks = Seconds(45), SightTiles = 8,
            DropOff = [ResourceKind.Helium3],
        });
    }
}
