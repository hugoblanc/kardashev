using System.Linq;
using Godot;
using Kardashev.Client.Render.Models;

namespace Kardashev.Client.Render.Gallery;

/// <summary>
/// <c>--gallery styles[:hq,housing]</c>: each building that has regional variants (<see cref="ArchitectureStyles"/>), in every
/// style side by side, first at the game camera's distance and pixel scale (blue and red alternate, as two players would),
/// then one 3/4 close-up per style with its nations and triangle count. The check that a base reads as its region's
/// while staying the same building.
/// </summary>
public sealed partial class ModelGallery
{
    private void BuildStyles(Vector2 size)
    {
        string[] wanted = _what.Contains(':') ? _what[(_what.IndexOf(':') + 1)..].Split(',') : [];
        var styles = ArchitectureStyles.All;
        var keys = ModelRegistry.All.Where(s => s.Kind == ModelKind.Building && styles.Any(st => ModelRegistry.Find($"{s.Key}_{st.Key}") != null))
            .Select(s => s.Key).Where(k => wanted.Length == 0 || wanted.Contains(k)).ToList();
        if (keys.Count == 0) { Title("Aucun bâtiment avec des variantes régionales <clé>_<style>", new Vector2(20, 20)); return; }
        Title("Styles régionaux : chaque bâtiment dans chaque style, à la distance de jeu puis en gros plan", new Vector2(12, 4));
        // Close-ups get a fixed height; the game-distance rows share the rest in proportion to the footprint, so each
        // building is drawn at the match's pixel scale without being cut.
        const float top = 30, closeH = 200;
        float closeW = size.X / styles.Count, spare = size.Y - top - keys.Count * closeH, y = top;
        int footprints = keys.Sum(k => ModelRegistry.Find(k)!.Footprint);
        foreach (var key in keys)
        {
            var specs = styles.Select(s => ModelRegistry.Find($"{key}_{s.Key}") ?? ModelRegistry.Find(key)!).ToList();
            float gameH = spare * specs[0].Footprint / footprints;
            var game = NewCell(new Rect2(0, y, size.X, gameH), $"{key} à la distance de jeu : {string.Join(", ", styles.Select(s => s.Name))}");
            float step = specs[0].Footprint + 1.6f;
            for (int i = 0; i < specs.Count; i++)
                Place(game, specs[i], i % 2, new Vector3((i - (specs.Count - 1) / 2f) * step, 0, 0), 0f, ModelState.Default);
            GameCamera(game, specs[0], gameH);
            for (int i = 0; i < specs.Count; i++)
            {
                var close = NewCell(new Rect2(i * closeW, y + gameH, closeW, closeH),
                    $"{styles[i].Name}, {Triangles(specs[i])} tri\n{string.Join(", ", styles[i].Nations)}");
                Place(close, specs[i], 0, Vector3.Zero, 0f, ModelState.Default);
                CloseUp(close, specs[i], single: true);
            }
            y += gameH + closeH;
        }
    }
}
