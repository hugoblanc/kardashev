using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;
using Kardashev.Sim;

namespace Kardashev.Client.Watch;

/// <summary>
/// The match on one line: a band coloured by the furthest age reached, a mark for each key moment (a diamond for the
/// ones that stop the match, a dot for the others, in the colour of the player concerned), the minutes underneath and
/// the present as a cursor. The span grows with the match. Hover a mark for its moments, click it to read its card again.
/// </summary>
public sealed partial class MomentTimeline : Control
{
    public const float Height = 46, LabelSize = 13;
    private const float Left = 6, Right = 10, BandY = 18, BandHeight = 8;

    private static readonly Color[] AgeColors =
    [
        new(0.36f, 0.48f, 0.60f),
        new(0.20f, 0.72f, 0.78f),
        new(0.96f, 0.74f, 0.25f),
        new(0.80f, 0.50f, 1.00f),
    ];

    private readonly List<KeyMoment> _moments = new();
    private Func<int> _tick = () => 0;
    private int _lastDrawnSecond = -1;

    /// <summary>A mark was clicked: its moment, for the card.</summary>
    public event Action<KeyMoment>? Picked;

    public MomentTimeline()
    {
        CustomMinimumSize = new Vector2(0, Height);
        MouseFilter = MouseFilterEnum.Stop;
        // Needed for _GetTooltip to be asked at all; the text itself comes from there.
        TooltipText = " ";
    }

    public void Init(Func<int> tick) => _tick = tick;

    public IReadOnlyList<KeyMoment> Moments => _moments;

    public void Add(KeyMoment m)
    {
        _moments.Add(m);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        int second = _tick() / Simulation.TicksPerSecond;
        if (second == _lastDrawnSecond) return;
        _lastDrawnSecond = second;
        QueueRedraw();
    }

    /// <summary>Seconds shown: the match so far and a margin, by whole minutes, at least five.</summary>
    private int Span()
    {
        int now = _tick() / Simulation.TicksPerSecond;
        int minutes = Math.Max(5, (int)Math.Ceiling(now * 1.1 / 60.0) + 1);
        return minutes * 60;
    }

    private float X(int second) => Left + (Size.X - Left - Right) * second / Span();

    public override void _Draw()
    {
        var font = UiTheme.Font;
        int span = Span(), now = _tick() / Simulation.TicksPerSecond;
        float width = Size.X - Left - Right;
        DrawRect(new Rect2(Left, BandY, width, BandHeight), new Color(1, 1, 1, 0.06f));
        // The age band: each age from the first player who reached it.
        var ages = _moments.Where(m => m.Kind is MomentKind.Age or MomentKind.Chapter && m.Age > 0).GroupBy(m => m.Age).Select(g => g.First()).OrderBy(m => m.Tick).ToList();
        for (int i = 0; i < ages.Count; i++)
        {
            float from = X(ages[i].Second), to = X(i + 1 < ages.Count ? ages[i + 1].Second : now);
            if (to <= from) continue;
            var color = AgeColors[Math.Clamp(ages[i].Age - 1, 0, AgeColors.Length - 1)];
            DrawRect(new Rect2(from, BandY, to - from, BandHeight), color);
            if (i == 0 && ages[i].Kind == MomentKind.Chapter && ages[i].Age == 1) continue;
            DrawString(font, new Vector2(from + 2, BandY - 4), $"Âge {ages[i].Age}", HorizontalAlignment.Left, -1, (int)LabelSize, color);
        }
        // Minutes under the band, a round step that keeps the labels apart.
        int step = new[] { 1, 2, 5, 10, 15, 20, 30, 60 }.First(s => width / (span / 60f / s) >= 84 || s == 60);
        for (int m = 0; m * 60 <= span; m += step)
        {
            float x = X(m * 60);
            DrawLine(new Vector2(x, BandY + BandHeight), new Vector2(x, BandY + BandHeight + 4), new Color(1, 1, 1, 0.3f));
            if (x < Size.X - 30) DrawString(font, new Vector2(x - (m == 0 ? 0 : 8), Height - 2), $"{m} min", HorizontalAlignment.Left, -1, (int)LabelSize, UiTheme.TextDim);
        }
        foreach (var m in _moments.Where(m => m.Kind != MomentKind.Chapter))
        {
            var c = new Vector2(X(m.Second), BandY + BandHeight / 2);
            var color = m.Player >= 0 ? Palette.TeamColor(m.Player) : new Color(1, 1, 1);
            if (m.Stop) Diamond(c, 7, color);
            else
            {
                DrawCircle(c, 3.5f, new Color(0, 0, 0, 0.7f));
                DrawCircle(c, 2.5f, color);
            }
        }
        float nx = X(now);
        DrawLine(new Vector2(nx, BandY - 6), new Vector2(nx, BandY + BandHeight + 6), Colors.White, 2);
    }

    private void Diamond(Vector2 c, float r, Color color)
    {
        Vector2[] outer = [c + new Vector2(0, -r - 1.5f), c + new Vector2(r + 1.5f, 0), c + new Vector2(0, r + 1.5f), c + new Vector2(-r - 1.5f, 0)];
        DrawColoredPolygon(outer, new Color(0, 0, 0, 0.75f));
        Vector2[] inner = [c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0)];
        DrawColoredPolygon(inner, color);
    }

    /// <summary>The moments under the pointer, nearest first.</summary>
    private List<KeyMoment> Near(Vector2 at) =>
        _moments.Where(m => m.Kind != MomentKind.Chapter && Math.Abs(X(m.Second) - at.X) <= 7).OrderBy(m => Math.Abs(X(m.Second) - at.X)).ToList();

    public override string _GetTooltip(Vector2 atPosition)
    {
        var near = Near(atPosition);
        if (near.Count == 0) return "La partie, minute par minute : un losange pour chaque moment clé, un point pour les autres.\nClic sur une marque : relire son explication.";
        return string.Join("\n", near.Take(6).Select(m => $"{SystemsInfo.Clock(m.Tick)}  {m.Title}"));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && Near(click.Position).FirstOrDefault() is { } m)
        {
            Picked?.Invoke(m);
            AcceptEvent();
        }
    }
}
