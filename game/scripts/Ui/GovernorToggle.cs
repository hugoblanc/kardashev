using System;
using Godot;
using Kardashev.Client.Match;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// The square gear beside a map's tab (lot G of plan-technique-age4.md): lit while the map's governor is on, a click opens
/// its panel. Shown only for a map the player holds.
/// </summary>
public sealed partial class GovernorToggle : Button
{
    public const int Side = 40;
    /// <summary>Space between the tab and the gear.</summary>
    public const int Gap = 4;

    private readonly Simulation _sim;
    private readonly GovernorDriver _governors;
    private readonly int _theatre;
    private readonly StyleBoxFlat _box;
    private double _refresh;

    public GovernorToggle(Simulation sim, GovernorDriver governors, int theatre, Action<int> open)
    {
        _sim = sim;
        _governors = governors;
        _theatre = theatre;
        Name = $"Governor{theatre}";
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(Side, Side);
        Size = CustomMinimumSize;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _box = UiTheme.ButtonBox(new Color(0.06f, 0.09f, 0.12f, 0.92f), new Color(1, 1, 1, 0.12f));
        foreach (var style in new[] { "normal", "hover", "pressed", "disabled" }) AddThemeStyleboxOverride(style, _box);
        Pressed += () => open(_theatre);
        Refresh();
    }

    public bool Lit => _governors.IsOn(_theatre);

    public override void _Process(double delta)
    {
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.25;
        Refresh();
    }

    private void Refresh()
    {
        var me = _sim.Players[_governors.Player];
        Visible = me.InTheatre(_theatre) && !me.Defeated && !_sim.IsOver && !_governors.Suspended;
        _box.BorderColor = Lit ? UiTheme.Accent : new Color(1, 1, 1, 0.12f);
        _box.SetBorderWidthAll(Lit ? 2 : 1);
        string map = _sim.Theatres[_theatre].Def.Name;
        TooltipText = Lit
            ? $"Gouverneur de la carte « {map} » : allumé.\nIl remet au travail les inactifs, loge, répare et rebâtit, dans son budget.\nClic : le régler ou l'éteindre."
            : $"Gouverneur de la carte « {map} » : éteint.\nAllumé, il garde la carte en marche pendant que vous jouez ailleurs :\ninactifs remis au travail, logement, réparations, sans jamais former d'armée.\nClic : l'allumer.";
        QueueRedraw();
    }

    public override void _Draw()
    {
        // A gear: eight teeth around a ring, the colour of the state.
        var c = Size / 2;
        var color = Lit ? UiTheme.Accent : new Color(UiTheme.TextDim, 0.7f);
        const int teeth = 8;
        float outer = 13f, inner = 10f;
        var points = new Vector2[teeth * 4];
        for (int i = 0; i < teeth; i++)
        {
            float a = Mathf.Tau * i / teeth, half = Mathf.Tau / teeth / 4;
            points[i * 4] = c + Vector2.FromAngle(a - half * 1.6f) * inner;
            points[i * 4 + 1] = c + Vector2.FromAngle(a - half * 0.9f) * outer;
            points[i * 4 + 2] = c + Vector2.FromAngle(a + half * 0.9f) * outer;
            points[i * 4 + 3] = c + Vector2.FromAngle(a + half * 1.6f) * inner;
        }
        DrawColoredPolygon(points, color);
        DrawCircle(c, inner - 0.5f, color);
        DrawCircle(c, 4.5f, new Color(0.06f, 0.09f, 0.12f));
    }
}
