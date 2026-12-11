using Godot;

namespace Kardashev.Client.Ui;

public enum VectorGlyph { Rocket, Planet, Crosshair, Shield }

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
        switch (_glyph)
        {
            case VectorGlyph.Rocket: DrawRocket(P, s); break;
            case VectorGlyph.Crosshair: DrawCrosshair(P, s); break;
            case VectorGlyph.Shield: DrawShield(P, s); break;
            default: DrawPlanet(P, s); break;
        }
    }

    /// <summary>An army attack tier (M8): a sight.</summary>
    private void DrawCrosshair(System.Func<float, float, Vector2> p, float s)
    {
        float w = s * 0.08f;
        DrawArc(p(0.5f, 0.5f), s * 0.28f, 0, Mathf.Tau, 40, _color, w, true);
        DrawLine(p(0.5f, 0.1f), p(0.5f, 0.32f), _color, w, true);
        DrawLine(p(0.5f, 0.68f), p(0.5f, 0.9f), _color, w, true);
        DrawLine(p(0.1f, 0.5f), p(0.32f, 0.5f), _color, w, true);
        DrawLine(p(0.68f, 0.5f), p(0.9f, 0.5f), _color, w, true);
        DrawCircle(p(0.5f, 0.5f), s * 0.07f, UiTheme.Warning, true, -1, true);
    }

    /// <summary>An army armour tier (M8): a shield with a chevron.</summary>
    private void DrawShield(System.Func<float, float, Vector2> p, float s)
    {
        Vector2[] outline = [p(0.5f, 0.1f), p(0.82f, 0.22f), p(0.78f, 0.58f), p(0.5f, 0.9f), p(0.22f, 0.58f), p(0.18f, 0.22f)];
        DrawColoredPolygon(outline, _color);
        DrawPolyline([.. outline, outline[0]], UiTheme.Accent, s * 0.05f, true);
        DrawPolyline([p(0.32f, 0.42f), p(0.5f, 0.6f), p(0.68f, 0.42f)], UiTheme.Accent, s * 0.09f, true);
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
