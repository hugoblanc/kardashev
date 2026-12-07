using Godot;
using Kardashev.Sim.Math;

namespace Kardashev.Client;

/// <summary>
/// Conversions between simulation space (tiles, fixed point) and Godot world space (1 tile = 1 metre,
/// sim X = world X, sim Y = world Z). <see cref="ToFix(Vector3)"/> is the only place where a float
/// becomes a simulation value: it rounds to the fixed-point grid once, so every machine receives the
/// exact same integer in the command.
/// </summary>
public static class SimBridge
{
    public static FixVec2 ToFix(Vector3 world) =>
        new(Fix.FromRaw((long)System.Math.Round(world.X * Fix.OneRaw)), Fix.FromRaw((long)System.Math.Round(world.Z * Fix.OneRaw)));

    public static Vector3 ToWorld(FixVec2 p, float height = 0f) =>
        new((float)p.X.ToDoubleForDisplay(), height, (float)p.Y.ToDoubleForDisplay());

    public static float ToFloat(Fix f) => (float)f.ToDoubleForDisplay();
}
