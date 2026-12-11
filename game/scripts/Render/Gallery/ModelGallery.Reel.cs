using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// <c>--gallery reel[:role,role]</c>: for each role (by default every role with skinned characters), its characters of
/// every nation side by side, each gesture of the role's sheet in turn under its title, then the death, while the camera
/// circles them; quits at the end. Made to be filmed: <c>--fixed-fps 30 --write-movie FILE.avi</c>.
/// </summary>
public sealed partial class ModelGallery
{
    private sealed record ReelShot(RigCatalog.Role Role, string Title, ModelState State, float Seconds, bool Death = false, bool Burst = false);

    private const float ReelRadius = 3.6f, ReelHeight = 1.7f, ReelTurnSeconds = 40f;
    private static readonly Vector3 ReelFocus = new(0.5f, 0.6f, 0.5f);

    private readonly List<ReelShot> _reelShots = new();
    private readonly Dictionary<RigCatalog.Role, List<(Model Model, ModelState State)>> _reelCast = new();
    private Camera3D? _reelCamera;
    private Label? _reelTitle, _reelCaption;
    private float _reelClock;
    private int _reelShot = -1;

    private bool IsReel => _what == "reel" || _what.StartsWith("reel:");

    private void BuildReel(Vector2 size)
    {
        string[] wanted = _what.Contains(':') ? _what[(_what.IndexOf(':') + 1)..].Split(',') : [];
        var cell = NewCell(new Rect2(0, 0, size.X, size.Y), "");
        foreach (var role in RigCatalog.Roles.Where(r => wanted.Length == 0 || wanted.Contains(r.Key)))
        {
            var specs = RigCatalog.Specs.Where(s => RigCatalog.RoleOf(s.Key) == role).ToList();
            if (specs.Count == 0) continue;
            var cast = new List<(Model, ModelState)>();
            for (int i = 0; i < specs.Count; i++)
            {
                Place(cell, specs[i], i % 2, ScreenRight * (i - (specs.Count - 1) / 2f) * 0.95f, 0f, ModelState.Default);
                cast.Add(cell.Models[^1]);
                cell.Models[^1].Model.Root.GetParent<Node3D>().Visible = false;
            }
            _reelCast[role] = cast;
            foreach (var pose in role.Poses)
            {
                bool burst = pose.State.Action == UnitAction.Attack && pose.State.SinceShot < 0.5f;
                _reelShots.Add(new(role, $"{role.Name} : {pose.Label.ToLowerInvariant()}", pose.State, Mathf.Clamp(pose.Period * 2.2f, 2.6f, 4.2f), Burst: burst));
            }
            _reelShots.Add(new(role, $"{role.Name} : mort", ModelState.Default, 3.6f, Death: true));
        }
        cell.Models.Clear();  // the reel drives them, not the gallery clock
        _reelCamera = new Camera3D { Fov = 30f, Current = true, Near = 0.05f };
        cell.Viewport.AddChild(_reelCamera);
        _reelTitle = ReelLabel(40, new Vector2(40, 30));
        _reelCaption = ReelLabel(20, new Vector2(40, size.Y - 56));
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
        while (shot < _reelShots.Count && _reelClock >= start + _reelShots[shot].Seconds) start += _reelShots[shot++].Seconds;
        if (shot >= _reelShots.Count) { GD.Print("REEL fin"); GetTree().Quit(); return; }
        var current = _reelShots[shot];
        var cast = _reelCast[current.Role];
        if (shot != _reelShot)
        {
            if (_reelShot < 0 || _reelShots[_reelShot].Role != current.Role) ShowCast(current.Role);
            _reelShot = shot;
            _reelTitle!.Text = current.Title;
            _reelCaption!.Text = string.Join("   ", cast.Select((c, i) => $"{c.Model.Root.Name} ({(i % 2 == 0 ? "bleu" : "rouge")})"))
                + " : un squelette, des animations CC0 (Quaternius) et composées, une tenue par nation";
        }
        float local = _reelClock - start;
        for (int i = 0; i < cast.Count; i++)
        {
            var (m, s) = cast[i];
            if (current.Death) m.Die(local < dt ? 0f : dt);
            else
            {
                s = current.State with { Time = s.Time + dt, Dt = dt };
                if (current.Burst) s.SinceShot = local % 1f;
                m.Update(s);
            }
            cast[i] = (m, s);
        }
        OrbitReelCamera();
    }

    /// <summary>Only the characters of the role being shown stand on the stage.</summary>
    private void ShowCast(RigCatalog.Role role)
    {
        foreach (var (r, cast) in _reelCast)
            foreach (var (m, _) in cast)
                m.Root.GetParent<Node3D>().Visible = r == role;
    }

    /// <summary>The camera keeps turning slowly around the stage, starting from the 3/4 front of the close-ups.</summary>
    private void OrbitReelCamera()
    {
        float start = Mathf.Atan2(CloseDir.Z, CloseDir.X);
        float a = start + Mathf.Tau * _reelClock / ReelTurnSeconds;
        var eye = ReelFocus + new Vector3(Mathf.Cos(a) * ReelRadius, ReelHeight, Mathf.Sin(a) * ReelRadius);
        _reelCamera!.LookAtFromPosition(eye, ReelFocus, Vector3.Up);
    }
}
