using System.Linq;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// <c>--gallery nations[:role,role]</c>: for each role that has skinned characters, the shared model of the role then
/// every nation's character, side by side at the game camera's distance and pixel scale (blue in front, red behind),
/// the same in silhouette, and a 3/4 close-up. This is the check that two nations read apart from afar, and that a
/// character reads at least as well as the old figurine (docs/design/personnages-kit.md).
/// </summary>
public sealed partial class ModelGallery
{
    private void BuildNations(Vector2 size)
    {
        string[] wanted = _what.Contains(':') ? _what[(_what.IndexOf(':') + 1)..].Split(',') : [];
        var roles = RigCatalog.Roles.Where(r => wanted.Length == 0 ? RigCatalog.Specs.Any(s => RigCatalog.RoleOf(s.Key) == r) : wanted.Contains(r.Key)).ToList();
        if (roles.Count == 0) { Title("Aucun personnage <rôle>_<nation> dans game/assets/models", new Vector2(20, 20)); return; }
        float top = 30, rowH = (size.Y - top) / roles.Count, gameW = size.X * 0.36f, closeW = size.X - 2 * gameW;
        Title("Nations côte à côte : le modèle commun du rôle, puis chaque nation (bleu devant, rouge derrière)", new Vector2(12, 4));
        for (int r = 0; r < roles.Count; r++)
        {
            var role = roles[r];
            var shared = ModelRegistry.Find(ModelFactory.ModelKey(role.Key));
            var specs = (shared != null ? new[] { shared } : []).Concat(RigCatalog.Specs.Where(s => RigCatalog.RoleOf(s.Key) == role)).ToList();
            string names = string.Join(", ", specs.Select(s => s.Key));
            var game = NewCell(new Rect2(0, top + r * rowH, gameW, rowH), $"{role.Key} à la distance de jeu : {names}");
            var shadow = NewCell(new Rect2(gameW, top + r * rowH, gameW, rowH), "Silhouette à la distance de jeu", silhouette: true);
            var close = NewCell(new Rect2(2 * gameW, top + r * rowH, closeW, rowH), "Gros plan 3/4");
            foreach (var cell in new[] { game, shadow, close })
                for (int i = 0; i < specs.Count; i++)
                {
                    float x = (i - (specs.Count - 1) / 2f) * 1.6f;
                    Place(cell, specs[i], 0, new Vector3(x, 0, 0.4f), -0.5f, ModelState.Default, 0.8f);
                    if (cell != close) Place(cell, specs[i], 1, new Vector3(x + 0.3f, 0, -1.0f), -0.5f, ModelState.Default with { Speed = 2.2f }, 0.3f);
                }
            NationsCamera(game, rowH);
            NationsCamera(shadow, rowH);
            Silhouette(shadow.Viewport);
            CloseUp(close, specs[0], single: false);
        }
    }

    /// <summary>The match camera, pitch and pixel scale of a 900-pixel-high window, aimed at the middle of the row.</summary>
    private static void NationsCamera(Cell cell, float cellHeight)
    {
        float fov = 2f * Mathf.RadToDeg(Mathf.Atan(Mathf.Tan(Mathf.DegToRad(GameFov / 2f)) * cellHeight / GameWindowHeight));
        var cam = new Camera3D { Fov = fov, Current = true };
        cell.Viewport.AddChild(cam);
        float pitch = Mathf.DegToRad(GamePitch);
        var focus = new Vector3(0.5f, 0.5f, 0.2f);
        cam.LookAtFromPosition(focus + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)) * GameDistance, focus, Vector3.Up);
    }
}
