using System.Collections.Generic;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// <c>--gallery reel</c>: the two skeletal workers side by side, every gesture in turn under its title, while the camera
/// circles them; quits at the end. Made to be filmed: <c>--fixed-fps 30 --write-movie FILE.avi</c>.
/// </summary>
public sealed partial class ModelGallery
{
    private sealed record ReelShot(string Title, ModelState State, float Seconds, bool Death = false);

    private static readonly ReelShot[] Reel =
    [
        new("Repos", ModelState.Default, 4f),
        new("Course", ModelState.Default with { Speed = 2.2f }, 4f),
        new("Course chargée, retour au dépôt", ModelState.Default with { Speed = 2.2f, Cargo = Cargo.Wood }, 3.5f),
        new("Coupe du bois", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "forest" }, 4f),
        new("Minage", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "ore" }, 4f),
        new("Ferme, récolte", ModelState.Default with { Action = UnitAction.Gather, TargetKey = "farm" }, 4f),
        new("Construction", ModelState.Default with { Action = UnitAction.Build, TargetKey = "housing" }, 4.5f),
        new("Mort", ModelState.Default, 4.5f, Death: true),
    ];

    private const float ReelOrbitSeconds = 34f, ReelRadius = 3.4f, ReelHeight = 1.7f;
    private static readonly Vector3 ReelFocus = new(0.5f, 0.55f, 0.5f);

    private readonly List<(Model Model, ModelState State)> _reel = new();
    private Camera3D? _reelCamera;
    private Label? _reelTitle;
    private float _reelClock;
    private int _reelShot = -1;

    private bool IsReel => _what == "reel";

    private void BuildReel(Vector2 size)
    {
        var cell = NewCell(new Rect2(0, 0, size.X, size.Y), "");
        Place(cell, WorkerRigModel.Usa, 0, -ScreenRight * 0.45f, 0f, ModelState.Default);
        Place(cell, WorkerRigModel.China, 1, ScreenRight * 0.45f, 0f, ModelState.Default);
        _reel.AddRange(cell.Models);
        cell.Models.Clear();  // the reel drives them, not the gallery clock
        _reelCamera = new Camera3D { Fov = 30f, Current = true, Near = 0.05f };
        cell.Viewport.AddChild(_reelCamera);
        _reelTitle = ReelLabel(40, new Vector2(40, 30));
        ReelLabel(20, new Vector2(40, size.Y - 56)).Text =
            "Ouvrier américain (bleu) et ouvrier chinois (rouge) : un squelette, des animations CC0 (Quaternius), une tenue par nation";
        OrbitReelCamera();
    }

    private Label ReelLabel(int fontSize, Vector2 at)
    {
        var l = new Label { Position = at };
        l.AddThemeFontSizeOverride("font_size", fontSize);
        l.AddThemeColorOverride("font_color", new Color(1, 1, 1));
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
        l.AddThemeConstantOverride("shadow_offset_x", 2);
        l.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(l);
        return l;
    }

    private void ProcessReel(float dt)
    {
        _reelClock += dt;
        float start = 0f;
        int shot = 0;
        while (shot < Reel.Length && _reelClock >= start + Reel[shot].Seconds) start += Reel[shot++].Seconds;
        if (shot >= Reel.Length) { GD.Print("REEL fin"); GetTree().Quit(); return; }
        var current = Reel[shot];
        if (shot != _reelShot)
        {
            _reelShot = shot;
            _reelTitle!.Text = current.Title;
        }
        for (int i = 0; i < _reel.Count; i++)
        {
            var (m, s) = _reel[i];
            if (current.Death) m.Die(_reelClock - start < dt ? 0f : dt);
            else
            {
                s = current.State with { Time = s.Time + dt, Dt = dt };
                m.Update(s);
            }
            _reel[i] = (m, s);
        }
        OrbitReelCamera();
    }

    /// <summary>One slow turn over the whole reel, starting from the 3/4 front of the close-ups.</summary>
    private void OrbitReelCamera()
    {
        float start = Mathf.Atan2(CloseDir.Z, CloseDir.X);
        float a = start + Mathf.Tau * _reelClock / ReelOrbitSeconds;
        var eye = ReelFocus + new Vector3(Mathf.Cos(a) * ReelRadius, ReelHeight, Mathf.Sin(a) * ReelRadius);
        _reelCamera!.LookAtFromPosition(eye, ReelFocus, Vector3.Up);
    }
}
