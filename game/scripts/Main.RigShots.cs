using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Math;

namespace Kardashev.Client;

/// <summary>
/// --rigshots DOSSIER (with --theatre test): the skinned workers of two nations side by side at work and two squads of
/// soldiers meeting below them, captured at the
/// game's camera distance and close up, plus a numbered series of frames for a video (prototype of
/// _sessions/2026-12-07-rts-futuriste-mvp/essai-squelette-ouvrier). Seat 0 is drawn American, seat 1 Chinese.
/// </summary>
public sealed partial class Main
{
    private double _rigClock = -1;
    private int _rigShot, _rigFrame;
    private Vector3 _rigCentre;

    private static readonly (double At, float Zoom, string Name)[] RigShots =
    [
        (5.0, 24f, "partie-distance-de-jeu"), (5.6, 11f, "partie-zoom-proche"),
        (9.0, 24f, "partie-distance-de-jeu-2"), (9.6, 11f, "partie-zoom-proche-2"),
    ];
    /// <summary>The video: the workers reach their wood and ore, cut, mine, and the runner meets the sandbox's soldier.</summary>
    private const double FramesFrom = 0.6, FramesTo = 4.6, FrameStep = 1.0 / 15;

    private void ProbeRigShots(double delta)
    {
        if (_match == null || !_args.TryGetValue("rigshots", out var dir)) return;
        var sim = _match.Sim;
        if (_rigClock < 0)
        {
            if (!sim.IsSandbox) { GD.PushWarning("--rigshots demande --theatre test"); _args.Remove("rigshots"); return; }
            Render.ModelFactory.SeatNations = ["usa", "china"];
            Render.ModelFactory.NationModels = _args.GetValueOrDefault("perf-models") != "old";  // the same scene with the shared rigid models
            StageRigScene(sim);
            _rigClock = 0;
            return;
        }
        _rigClock += delta;
        if (_args.TryGetValue("rigmovie", out var seconds)) { FilmRigScene(double.Parse(seconds, System.Globalization.CultureInfo.InvariantCulture)); return; }
        System.IO.Directory.CreateDirectory(dir);
        if (_rigClock >= FramesFrom - 0.3 && _rigClock < FramesTo)
        {
            _match.Camera.SetZoom(11f);
            _match.Camera.LookAtPoint(_rigCentre);
            // Numbered without gaps (ffmpeg reads a contiguous series), one frame per step of display time.
            if (_rigClock >= FramesFrom + _rigFrame * FrameStep) Save(System.IO.Path.Combine(dir, $"video_{_rigFrame++:D3}.png"));
            return;
        }
        if (_rigShot >= RigShots.Length) { GD.Print($"RIGSHOTS {dir}"); GetTree().Quit(); return; }
        var (at, zoom, name) = RigShots[_rigShot];
        if (_rigClock >= at - 0.3 && _rigClock < at) { _match.Camera.SetZoom(zoom); _match.Camera.LookAtPoint(_rigCentre); }
        if (_rigClock >= at) { Save(System.IO.Path.Combine(dir, name + ".png")); _rigShot++; }
    }

    /// <summary>
    /// --rigmovie SECONDS (with --rigshots): no capture, the scene at the game's camera distance under a title, then quit.
    /// Made to be filmed with --fixed-fps 30 --write-movie FILE.avi.
    /// </summary>
    private void FilmRigScene(double seconds)
    {
        if (_rigShot == 0)
        {
            _rigShot = 1;
            var layer = new CanvasLayer { Layer = 100 };
            var title = new Label { Text = "En partie, à la distance de jeu", Position = new Vector2(GetViewport().GetVisibleRect().Size.X / 2 - 290, 80) };  // between the side buttons and the objective panel
            title.AddThemeFontSizeOverride("font_size", 40);
            title.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
            title.AddThemeConstantOverride("shadow_offset_x", 2);
            title.AddThemeConstantOverride("shadow_offset_y", 2);
            layer.AddChild(title);
            AddChild(layer);
        }
        _match!.Camera.SetZoom(24f);
        _match.Camera.LookAtPoint(_rigCentre);
        if (_rigClock >= seconds) { GD.Print("RIGMOVIE fin"); GetTree().Quit(); }
    }

    private void Save(string path)
    {
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"capture : {path}");
    }

    /// <summary>A small wood and an ore deposit, four workers of each nation (two cut, one mines, one runs back and
    /// forth) and three soldiers of each nation who meet below them.</summary>
    private void StageRigScene(Sim.Simulation sim)
    {
        static FixVec2 At(int x, int y) => FixVec2.TileCenter(x, y);
        var forest = new List<int>();
        foreach (var (x, y) in new[] { (18, 16), (19, 16), (20, 15) })
            if (sim.SandboxSpawnNode("forest", x, y) is { } n) forest.Add(n.Id);
        var ore = sim.SandboxSpawnNode("ore", 24, 16)?.Id ?? 0;
        var crews = new int[2][];
        for (int side = 0; side < 2; side++)
            crews[side] = Enumerable.Range(0, 4).Select(i => sim.SandboxSpawnUnit("worker", side, At(17 + side * 5 + i, 19)).Id).ToArray();
        for (int side = 0; side < 2; side++)
        {
            var c = crews[side];
            if (forest.Count > 0) _match!.Driver.Submit(Command.Interact(side, [c[0], c[1]], forest[side % forest.Count]));
            if (ore != 0) _match!.Driver.Submit(Command.Interact(side, [c[2]], ore));
            _match!.Driver.Submit(Command.Patrol(side, [c[3]], At(15 + side * 12, 22)));
            // Three soldiers per side come from either edge and meet below the workers: aim, fire, reload, death.
            var squad = Enumerable.Range(0, 3).Select(i => sim.SandboxSpawnUnit("infantry", side, At(side == 0 ? 11 : 31, 23 + i)).Id).ToArray();
            _match!.Driver.Submit(Command.AttackMove(side, squad, At(side == 0 ? 26 : 16, 24)));
        }
        _rigCentre = SimBridge.ToWorld(At(21, 18));
        _match!.SwitchTheatre(Sim.Simulation.Ground, _rigCentre);
        _match.Camera.SetZoom(24f);
        _match.Camera.LookAtPoint(_rigCentre);
    }
}
