using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>
/// Centre de gouvernement (4x4): built by art/models/hq.py. Once running, the team flag waves,
/// the dish turns, the offices are lit and the mast beacon blinks (faster while training or researching);
/// a strike stops everything.
/// </summary>
public sealed class HqModel : GlbModel
{
    public static readonly ModelSpec Spec = SpecFor("hq");

    /// <summary>The regional variants (hq_&lt;style&gt;, <see cref="ArchitectureStyles"/>): same parts, same animation.</summary>
    public static readonly ModelSpec[] Regional = ArchitectureStyles.Variants("hq", SpecFor);

    private static ModelSpec SpecFor(string key) => new(key, ModelKind.Building, 3.35f, 4, (owner, seed) => new HqModel(key, owner, seed),
    [
        new("Chantier 30 %", ModelState.Default with { Progress = 0.3f }),
        new("Chantier 70 %", ModelState.Default with { Progress = 0.7f }),
        new("En marche", ModelState.Default, FlagPeriod),
        new("En production", ModelState.Default with { Producing = true }, FlagPeriod),
        new("Grève", ModelState.Default with { OnStrike = true }, FlagPeriod),
    ]);

    /// <summary>Strips and strip width of the flag in art/models/hq.py, and one wave of the flag in seconds.</summary>
    private const int FlagStrips = 4;
    private const float FlagPeriod = Mathf.Tau / FlagSpeed, FlagSpeed = 5.5f;
    private const float FlagStripWidth = 0.2f;
    private readonly Node3D?[] _flag = new Node3D?[FlagStrips];
    private readonly Vector3 _flagRoot;
    private float _dish;

    private HqModel(string key, int owner, int seed) : base(key, owner, seed)
    {
        for (int i = 0; i < FlagStrips; i++) _flag[i] = Part($"flag_{i}");
        _flagRoot = _flag[0]?.Position ?? Vector3.Zero;
    }

    public override void Animate(in ModelState s)
    {
        ModelKit.Grow(Root, s);
        bool running = s.Complete && !s.OnStrike;
        float t = s.Time + Seed * 0.37f;
        Wave(t, s.Complete, running ? 1f : 0f);
        if (running) _dish = Mathf.Wrap(_dish + s.Dt * 0.7f, 0f, Mathf.Tau);
        if (Part("Dish") is { } dish) dish.Rotation = new Vector3(0, _dish, 0);
        // Training or research: the beacon blinks three times faster.
        float blink = s.Producing ? 0.47f : 1.4f;
        Show("Beacon", running && t % blink < blink * 0.32f);
        Show("lit", running);
    }

    /// <summary>
    /// The flag is cut into vertical strips (pivot on the pole side) laid end to end along a travelling wave:
    /// each strip starts where the previous one ends, so the cloth stays continuous. Raised once the building is complete.
    /// </summary>
    private void Wave(float time, bool raised, float wind)
    {
        var p = _flagRoot;
        for (int i = 0; i < FlagStrips; i++)
        {
            if (_flag[i] is not { } strip) continue;
            strip.Visible = raised;
            float yaw = wind * (0.12f + 0.32f * (i + 1) / FlagStrips * Mathf.Sin(time * FlagSpeed - i * 1.3f));
            strip.Position = p;
            strip.Rotation = new Vector3(0, yaw, 0);
            p += new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)) * FlagStripWidth;
        }
    }
}
