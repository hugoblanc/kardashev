using System;

namespace Kardashev.Client.Watch;

/// <summary>
/// The speed of a watched match. The action plays at the reading speed (x1 or x2, + and - change it, up to x32); with
/// <see cref="SkipDeadTime"/>, a calm that lasts is sped up to x16 then x32 and falls back to the reading speed as soon
/// as something worth seeing starts. <see cref="StartSkip"/> runs at x32 until the next key moment.
/// </summary>
public sealed class WatchPace
{
    public static readonly double[] Steps = [0.5, 1, 2, 4, 8, 16, 32];
    public const double DeadSpeed = 16, DeepDeadSpeed = 32, SkipSpeed = 32;
    /// <summary>Real seconds of calm before speeding up (a lull between two fights is not a dead time), then before x32.</summary>
    public const double CalmBeforeFast = 2, CalmBeforeFastest = 10;

    public WatchPace(WatchSettings settings)
    {
        Reading = Math.Clamp(settings.ReadingSpeed, Steps[0], Steps[^1]);
        SkipDeadTime = settings.SkipDeadTime;
    }

    public double Reading { get; private set; }
    public bool SkipDeadTime { get; set; }
    public bool Skipping { get; private set; }
    /// <summary>
    /// Fastest speed of a dead time: x32, or x16 once the machine has shown it cannot draw x32 smoothly (with four AIs or
    /// more, a tick costs too much). A skip (N) asked by the spectator keeps x32.
    /// </summary>
    public double DeepLimit { get; set; } = DeepDeadSpeed;
    /// <summary>Real seconds since the last thing worth seeing.</summary>
    public double Calm { get; private set; }
    /// <summary>The speed asked by the last <see cref="Update"/>.</summary>
    public double Speed { get; private set; } = 1;

    /// <summary>One step up or down from the reading speed, whatever it was; leaves a skip.</summary>
    public void Step(int direction)
    {
        Skipping = false;
        Reading = direction > 0 ? Next(Reading) : Previous(Reading);
    }

    public static double Next(double speed)
    {
        foreach (var s in Steps) if (s > speed + 1e-6) return s;
        return Steps[^1];
    }

    public static double Previous(double speed)
    {
        for (int i = Steps.Length - 1; i >= 0; i--) if (Steps[i] < speed - 1e-6) return Steps[i];
        return Steps[0];
    }

    public void StartSkip() => Skipping = true;

    /// <summary>A key moment came: a skip ends there.</summary>
    public void MomentArrived() => Skipping = false;

    /// <param name="interesting">Something worth seeing is going on or about to (a fight, an army on the march, a countdown ending).</param>
    /// <param name="realDelta">Real seconds since the last call.</param>
    public double Update(bool interesting, double realDelta)
    {
        Calm = interesting ? 0 : Calm + realDelta;
        Speed = Skipping ? Math.Max(SkipSpeed, Reading)
            : !SkipDeadTime || Calm < CalmBeforeFast ? Reading
            : Math.Max(Reading, Calm < CalmBeforeFastest ? DeadSpeed : Math.Min(DeepDeadSpeed, DeepLimit));
        return Speed;
    }

    /// <summary>The speed as the console shows it: "x1", "x0,5", "x32".</summary>
    public static string Label(double speed) => "x" + speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
}
