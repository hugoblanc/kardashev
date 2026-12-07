using System.Collections.Generic;
using Godot;

namespace Kardashev.Client.Prototypes.Space;

/// <summary>
/// Fixed-step clock and automatic captures (--screenshot-series DIR): the mock-up declares the instants of
/// its key pictures; the mock-up's clock advances 1/60 s per frame. The engine's own frame time still varies: run with Godot's
/// --fixed-fps 60 for repeatable pictures.
/// </summary>
public sealed class ShotSeries
{
    private readonly string? _dir;
    private readonly string _prefix;
    private readonly List<(double Time, string Name)> _shots;
    private int _next;
    private int _settle = -1;

    public ShotSeries(string? dir, string prefix, List<(double Time, string Name)> shots)
    {
        _dir = dir;
        _prefix = prefix;
        _shots = shots;
        if (_dir != null) DirAccess.MakeDirRecursiveAbsolute(System.IO.Path.GetFullPath(_dir));
    }

    public bool Active => _dir != null;

    /// <summary>Time step of this frame: fixed while capturing, zero while a capture settles.</summary>
    public double Step(double delta, double clock) => !Active ? delta : _settle >= 0 ? 0 : 1.0 / 60.0;

    /// <summary>Call once per frame after the scene is updated. Returns true when the series is complete.</summary>
    public bool Update(Viewport viewport, double clock)
    {
        if (!Active || _next >= _shots.Count) return Active && _next >= _shots.Count;
        if (_settle < 0 && clock >= _shots[_next].Time) _settle = 3;
        if (_settle < 0) return false;
        if (_settle-- > 0) return false;
        var img = viewport.GetTexture().GetImage();
        string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(_dir!, $"{_prefix}-{_next + 1}-{_shots[_next].Name}.png"));
        var err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"capture : {path} (t = {clock:0.00} s)" : $"échec de la capture {path} : {err}");
        _next++;
        return _next >= _shots.Count;
    }
}
