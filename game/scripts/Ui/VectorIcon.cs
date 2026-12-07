using Godot;

namespace Kardashev.Client.Ui;

public enum VectorGlyph { Rocket, Planet }

/// <summary>
/// Small icons drawn with lines, for actions that have no 3D model (a satellite launch, the Planetary project).
/// Drawn in a unit square scaled to the control, so they stay sharp at any size.
/// </summary>
public sealed partial class VectorIcon : Control
{
    private readonly VectorGlyph _glyph;
    private readonly Color _color;

    public VectorIcon(VectorGlyph glyph, Color? color = null)
    {
        _glyph = glyph;
        _color = color ?? UiTheme.Text;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        float s = Mathf.Min(Size.X, Size.Y);
        var o = (Size - new Vector2(s, s)) / 2;
        Vector2 P(float x, float y) => o + new Vector2(x, y) * s;
        if (_glyph == VectorGlyph.Rocket) DrawRocket(P, s); else DrawPlanet(P, s);
    }

    private void DrawRocket(System.Func<float, float, Vector2> p, float s)
    {
        var flame = new Color(1f, 0.62f, 0.25f);
        DrawColoredPolygon([p(0.5f, 0.08f), p(0.62f, 0.3f), p(0.62f, 0.68f), p(0.38f, 0.68f), p(0.38f, 0.3f)], _color);
        DrawColoredPolygon([p(0.38f, 0.5f), p(0.26f, 0.74f), p(0.38f, 0.68f)], UiTheme.Accent);
        DrawColoredPolygon([p(0.62f, 0.5f), p(0.74f, 0.74f), p(0.62f, 0.68f)], UiTheme.Accent);
        DrawCircle(p(0.5f, 0.38f), s * 0.055f, UiTheme.Accent, true, -1, true);
        DrawColoredPolygon([p(0.42f, 0.7f), p(0.58f, 0.7f), p(0.5f, 0.92f)], flame);
    }

    private void DrawPlanet(System.Func<float, float, Vector2> p, float s)
    {
        var sea = new Color(0.25f, 0.55f, 0.95f);
        var land = new Color(0.45f, 0.85f, 0.45f);
        DrawCircle(p(0.5f, 0.5f), s * 0.3f, sea, true, -1, true);
        DrawCircle(p(0.42f, 0.42f), s * 0.11f, land, true, -1, true);
        DrawCircle(p(0.6f, 0.6f), s * 0.08f, land, true, -1, true);
        // An orbit ring in front: the passage to type I.
        DrawSetTransform(p(0.5f, 0.5f), -0.35f, new Vector2(1f, 0.32f));
        DrawArc(Vector2.Zero, s * 0.46f, 0, Mathf.Tau, 48, _color, s * 0.07f, true);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        DrawCircle(p(0.86f, 0.36f), s * 0.05f, UiTheme.Credits, true, -1, true);
    }
}
