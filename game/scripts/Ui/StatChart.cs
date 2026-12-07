using System;
using System.Collections.Generic;
using Godot;
using Kardashev.Client.Match;

namespace Kardashev.Client.Ui;

/// <summary>
/// A line chart over the match time, drawn by hand: one line per player in team colours, threshold lines,
/// the key moments as vertical marks, and the values under the mouse.
/// </summary>
public sealed partial class StatChart : Control
{
    public sealed record Series(string Name, Color Color, IReadOnlyList<(int Second, double Value)> Points);
    public sealed record Reference(double Value, string Label, Color Color);

    private const float PadLeft = 62, PadRight = 18, PadTop = 38, PadBottom = 28;
    private const int TitleSize = 15, AxisSize = 12, TipSize = 13;

    private readonly string _title;
    private readonly IReadOnlyList<Series> _series;
    private readonly IReadOnlyList<MatchMoment> _moments;
    private readonly Func<double, string> _format;
    private readonly int _endSecond;
    private readonly double _min, _max, _step;
    private float? _hoverX;

    public IReadOnlyList<Reference> References { get; init; } = [];
    /// <summary>Format of the axis labels when the value format is too long for the margin.</summary>
    public Func<double, string>? AxisFormat { get; init; }

    public StatChart(string title, IReadOnlyList<Series> series, IReadOnlyList<MatchMoment> moments, int endSecond,
        Func<double, string> format, double? fixedMax = null, double fixedMin = 0, double minSpan = 1)
    {
        _title = title;
        _series = series;
        _moments = moments;
        _format = format;
        _endSecond = Math.Max(1, endSecond);
        double max = fixedMin + minSpan;
        foreach (var s in series)
            foreach (var (_, v) in s.Points) max = Math.Max(max, v);
        _min = fixedMin;
        (_max, _step) = fixedMax is { } fm ? (fm, NiceStep((fm - fixedMin) / 4)) : NiceRange(fixedMin, max);
        // Whole counts never get fractional grid lines: with no kill at all the axis read "0, 0, 0, 1, 1".
        if (format == Int && _step < 1) { _step = 1; _max = Math.Max(1, Math.Ceiling(_max)); }
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(320, 200);
        ClipContents = true;
    }

    /// <summary>A round axis top and step: 0 to 13 709 gives 0 to 15 000 by 5 000.</summary>
    private static (double Max, double Step) NiceRange(double min, double max)
    {
        double step = NiceStep((max - min) / 4);
        return (min + Math.Ceiling((max - min) / step) * step, step);
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0) return 1;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        foreach (double m in new[] { 1, 2, 2.5, 5, 10 })
            if (m * mag >= raw) return m * mag;
        return 10 * mag;
    }

    private Rect2 Plot => new(PadLeft, PadTop, Size.X - PadLeft - PadRight, Size.Y - PadTop - PadBottom);

    private float X(double second) => Plot.Position.X + (float)(second / _endSecond) * Plot.Size.X;
    private float Y(double value) =>
        Plot.End.Y - (float)((Math.Clamp(value, _min, _max) - _min) / (_max - _min)) * Plot.Size.Y;

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is not InputEventMouseMotion mm) return;
        _hoverX = Plot.HasPoint(mm.Position) ? mm.Position.X : null;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseExit) { _hoverX = null; QueueRedraw(); }
    }

    /// <summary>Test hook: shows the values at this fraction of the match, as if the mouse were there.</summary>
    public void HoverAt(float fraction)
    {
        _hoverX = Plot.Position.X + Mathf.Clamp(fraction, 0, 1) * Plot.Size.X;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var box = UiTheme.Panel(8);
        box.ShadowSize = 0;
        box.BgColor = new Color(0.04f, 0.06f, 0.085f, 0.95f);
        box.BorderColor = new Color(1, 1, 1, 0.08f);
        DrawStyleBox(box, new Rect2(Vector2.Zero, Size));
        DrawString(UiTheme.Bold, new Vector2(16, 25), _title, HorizontalAlignment.Left, Size.X * 0.55f, TitleSize, UiTheme.Text);
        DrawLegend();
        DrawAxes();
        foreach (var r in References) DrawReference(r);
        foreach (var m in _moments) DrawMoment(m);
        foreach (var s in _series) DrawSeries(s);
        if (_hoverX is { } hx) DrawHover(hx);
    }

    private void DrawLegend()
    {
        float x = Size.X - PadRight;
        for (int i = _series.Count - 1; i >= 0; i--)
        {
            var s = _series[i];
            float w = UiTheme.Font.GetStringSize(s.Name, HorizontalAlignment.Left, -1, AxisSize).X;
            x -= w;
            DrawString(UiTheme.Font, new Vector2(x, 24), s.Name, HorizontalAlignment.Left, -1, AxisSize, UiTheme.TextDim);
            x -= 18;
            DrawRect(new Rect2(x, 16, 12, 3), s.Color);
            x -= 14;
        }
    }

    private void DrawAxes()
    {
        var grid = new Color(1, 1, 1, 0.07f);
        for (double v = _min; v <= _max + _step * 0.01; v += _step)
        {
            float y = Y(v);
            DrawLine(new Vector2(Plot.Position.X, y), new Vector2(Plot.End.X, y), grid, 1);
            DrawString(UiTheme.Font, new Vector2(4, y + 4), (AxisFormat ?? _format)(v), HorizontalAlignment.Right, PadLeft - 12, AxisSize, UiTheme.TextDim);
        }
        int minutes = Math.Max(1, _endSecond / 60);
        int every = Array.Find(new[] { 1, 2, 5, 10, 15, 20, 30, 60 }, m => minutes / m <= 7);
        if (every == 0) every = 60;
        for (int m = 0; m * 60 <= _endSecond; m += every)
        {
            float x = X(m * 60);
            DrawLine(new Vector2(x, Plot.End.Y), new Vector2(x, Plot.End.Y + 4), new Color(1, 1, 1, 0.25f), 1);
            string label = m == 0 ? "0" : $"{m} min";
            // The last label is kept inside the frame.
            float left = Mathf.Min(x - 40, Size.X - 84);
            DrawString(UiTheme.Font, new Vector2(left, Plot.End.Y + 19), label, HorizontalAlignment.Center, 80, AxisSize, UiTheme.TextDim);
        }
        DrawLine(new Vector2(Plot.Position.X, Plot.End.Y), Plot.End, new Color(1, 1, 1, 0.25f), 1);
    }

    private void DrawReference(Reference r)
    {
        if (r.Value <= _min || r.Value >= _max) return;
        float y = Y(r.Value);
        DrawDashedLine(new Vector2(Plot.Position.X, y), new Vector2(Plot.End.X, y), new Color(r.Color, 0.55f), 1, 5);
        float w = UiTheme.Font.GetStringSize(r.Label, HorizontalAlignment.Left, -1, AxisSize - 1).X;
        DrawString(UiTheme.Font, new Vector2(Plot.End.X - w - 4, y - 4), r.Label, HorizontalAlignment.Left, -1, AxisSize - 1, new Color(r.Color, 0.9f));
    }

    private void DrawMoment(MatchMoment m)
    {
        float x = X(m.Second);
        var c = MomentColor(m);
        DrawDashedLine(new Vector2(x, Plot.Position.Y), new Vector2(x, Plot.End.Y), new Color(c, 0.35f), 1, 3);
        var top = new Vector2(x, Plot.Position.Y);
        DrawColoredPolygon([top + new Vector2(0, -5), top + new Vector2(4, 0), top + new Vector2(0, 5), top + new Vector2(-4, 0)], c);
    }

    /// <summary>Amber, apart from the orange-red of the second team.</summary>
    public static readonly Color ClimateMoment = new(1f, 0.80f, 0.25f);

    public static Color MomentColor(MatchMoment m) =>
        m.Kind == MomentKind.ClimateTier ? ClimateMoment : Render.Palette.TeamColor(m.Player).Lightened(0.25f);

    private void DrawSeries(Series s)
    {
        if (s.Points.Count == 0) return;
        if (s.Points.Count == 1)
        {
            DrawCircle(new Vector2(X(s.Points[0].Second), Y(s.Points[0].Value)), 2.5f, s.Color);
            return;
        }
        var pts = new Vector2[s.Points.Count];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(X(s.Points[i].Second), Y(s.Points[i].Value));
        DrawPolyline(pts, s.Color, 2, true);
    }

    private void DrawHover(float hx)
    {
        double second = (hx - Plot.Position.X) / Plot.Size.X * _endSecond;
        DrawLine(new Vector2(hx, Plot.Position.Y), new Vector2(hx, Plot.End.Y), new Color(1, 1, 1, 0.35f), 1);
        var lines = new List<(string Text, Color Color)> { (Clock((int)Math.Round(second)), UiTheme.TextDim) };
        foreach (var s in _series)
        {
            if (At(s.Points, second) is not { } p) continue;
            DrawCircle(new Vector2(X(p.Second), Y(p.Value)), 4, s.Color);
            DrawCircle(new Vector2(X(p.Second), Y(p.Value)), 2, Colors.White);
            lines.Add(($"{s.Name} : {_format(p.Value)}", s.Color.Lightened(0.35f)));
        }
        foreach (var m in _moments)
            if (Math.Abs(X(m.Second) - hx) <= 6) lines.Add((m.Label, MomentColor(m)));

        float w = 0;
        foreach (var (t, _) in lines) w = Math.Max(w, UiTheme.Font.GetStringSize(t, HorizontalAlignment.Left, -1, TipSize).X);
        var size = new Vector2(w + 20, lines.Count * 19 + 12);
        var pos = new Vector2(hx + 12, Plot.Position.Y + 6);
        if (pos.X + size.X > Size.X - 4) pos.X = hx - 12 - size.X;
        var tip = UiTheme.Panel(6);
        tip.ShadowSize = 4;
        DrawStyleBox(tip, new Rect2(pos, size));
        for (int i = 0; i < lines.Count; i++)
            DrawString(UiTheme.Font, pos + new Vector2(10, 21 + i * 19), lines[i].Text, HorizontalAlignment.Left, -1, TipSize, lines[i].Color);
    }

    /// <summary>The last point at or before this second (the value shown at that time).</summary>
    private static (int Second, double Value)? At(IReadOnlyList<(int Second, double Value)> pts, double second)
    {
        if (pts.Count == 0) return null;
        int lo = 0, hi = pts.Count - 1;
        if (second <= pts[0].Second) return pts[0];
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (pts[mid].Second <= second) lo = mid; else hi = mid - 1;
        }
        return pts[lo];
    }

    public static string Clock(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

    // Value formats --------------------------------------------------------------------------------------

    /// <summary>13709 becomes "13 709" (a plain space: the narrow one is missing from some system fonts).</summary>
    public static string Int(double v) => Math.Round(v).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
    public static string Percent(double v) => $"{Math.Round(v)} %";
    public static string Megawatts(double v) => $"{Int(v)} MW";
    public static string Degrees(double v) => "+" + Texts.Number(v, "0.00") + " °C";
    public static string Index(double v) => Texts.Number(v, "0.00");
}
