namespace Kardashev.Sim.World;

/// <summary>
/// What a step from one tile to the next costs a ground unit on the Earth: the climb and the wading. The path search
/// and the movement read the same numbers, so a path goes around a hill exactly when walking around it is faster.
/// </summary>
public sealed record TerrainCosts(int UphillSlowPercentPerUnit, int FordSpeedPercent, int IceSpeedPercent)
{
    /// <summary>Percent of its speed a unit keeps climbing this much between two tiles (going down costs nothing).</summary>
    public static int ClimbPercent(int climb, int slowPerUnit) => climb <= 0 ? 100 : System.Math.Max(20, 100 - climb * slowPerUnit);

    /// <summary>Percent of its speed a unit keeps stepping from tile a to tile b of this map.</summary>
    public int StepPercent(Map map, int ax, int ay, int bx, int by)
    {
        int percent = map.HasRelief ? ClimbPercent(map.Elevation(bx, by) - map.Elevation(ax, ay), UphillSlowPercentPerUnit) : 100;
        if (!map.HasFeatures) return percent;
        var f = map.FeatureAt(bx, by);
        if ((f & TileFeature.Ford) != 0) return percent * FordSpeedPercent / 100;
        if ((f & TileFeature.Ice) != 0) return percent * IceSpeedPercent / 100;
        return percent;
    }
}
