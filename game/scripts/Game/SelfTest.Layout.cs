using System.Linq;
using Godot;

namespace Kardashev.Client.Game;

public sealed partial class SelfTest
{
    /// <summary>No HUD block overlaps another or leaves the screen, whatever the resolution.</summary>
    private void LayoutCheck(string when)
    {
        var screen = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
        var boxes = Hud.LayoutBoxes().Select(b => (b.Name, Rect: b.Box.GetGlobalRect())).ToList();
        var outside = boxes.Where(b => !screen.Encloses(b.Rect)).Select(b => $"{b.Name} {b.Rect}").ToList();
        var overlaps = (from a in boxes
                        from b in boxes
                        where string.CompareOrdinal(a.Name, b.Name) < 0 && a.Rect.Intersects(b.Rect)
                        select $"{a.Name} {a.Rect} / {b.Name} {b.Rect}").ToList();
        Check(outside.Count == 0 && overlaps.Count == 0,
              $"mise en page {when} ({screen.Size.X:0} x {screen.Size.Y:0}) : {boxes.Count} blocs, aucun chevauchement ni débordement" +
              (outside.Count + overlaps.Count > 0 ? " - " + string.Join(" ; ", outside.Concat(overlaps)) : ""));
        TextSizeCheck(when);
    }

    /// <summary>No text shown on screen is smaller than <see cref="Ui.UiTheme.MinTextSize"/>.</summary>
    private void TextSizeCheck(string when)
    {
        var small = Ui.UiTheme.TextsTooSmall(GetTree().Root);
        Check(small.Count == 0, $"taille du texte {when} : rien sous {Ui.UiTheme.MinTextSize}" + (small.Count > 0 ? " - " + string.Join(" ; ", small.Take(6)) : ""));
    }
}
