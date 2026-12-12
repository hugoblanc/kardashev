using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// Climate disasters in the HUD (biomes v2, rapport-biomes-v2.md): a banner from the warning to the end of the disaster, in
/// its colour, with the time left, what it does, its countermeasure and the climate behind its severity; a click on it
/// shows the player's zone. The zone itself is drawn on the map (Render/DisasterView) and the minimap.
/// </summary>
public sealed partial class Hud
{
    private PanelContainer? _disasterPanel;
    private Label _disasterTitle = null!, _disasterDetail = null!;
    private ProgressBar _disasterBar = null!;
    private StyleBoxFlat _disasterStyle = null!;
    /// <summary>What the disaster destroyed of ours, told once it is over.</summary>
    private int _disasterBuildingsLost, _disasterUnitsLost;
    /// <summary>The disaster under way drew a zone of ours.</summary>
    private bool _disasterOurs;
    /// <summary>The warning last seen (tick, disaster): a new one resets the losses and pings our zone, also after a reload.</summary>
    private (int Tick, int Def) _disasterSeen = (-1, -1);

    /// <summary>The banner's title, for the self-test; empty when hidden.</summary>
    public string DisasterBannerText => _disasterPanel is { Visible: true } ? _disasterTitle.Text + "\n" + _disasterDetail.Text : "";

    /// <summary>The climate gauge of the top bar, for the self-test.</summary>
    public ClimateGauge Climate => _climate;

    private void UpdateDisasterBanner()
    {
        var def = _sim.Disaster;
        if (def != null && _disasterSeen != (_sim.DisasterWarnTick, def.Index)) NewDisasterWarning(def);
        bool concerned = def != null && (Watching || _sim.DisasterZoneOf(_player) != null) && !_sim.IsOver;
        if (!concerned) { if (_disasterPanel != null) _disasterPanel.Visible = false; return; }
        _disasterPanel ??= DisasterBanner();
        _disasterPanel.Visible = !_government.Visible;
        var color = DisasterInfo.ColorOf(def!.Kind);
        _disasterStyle.BorderColor = new Color(color, 0.9f);
        _disasterTitle.AddThemeColorOverride("font_color", color.Lightened(0.35f));
        bool striking = _sim.DisasterStriking;
        int left = striking ? _sim.DisasterEndTick - _sim.Tick : _sim.DisasterStartTick - _sim.Tick;
        string where = Watching ? "zones marquées sur la carte" : "votre zone est marquée sur la carte et la mini-carte, clic : y aller";
        _disasterTitle.Text = striking
            ? $"{def.Name.ToUpperInvariant()} EN COURS : encore {SystemsInfo.Seconds(left)}  ·  {where}"
            : $"ALERTE {def.Name.ToUpperInvariant()} dans {SystemsInfo.Seconds(left)}  ·  {where}";
        string status = DisasterInfo.Status(_sim, def, _player) is { } covered ? $"Protégé : {covered}." : $"Parade : {DisasterInfo.Counter(_sim, def)}.";
        string liability = Watching ? "" : $"\n{Capitalized(DisasterInfo.Liability(_sim, _player))} (le plus gros pollueur : 100 %).";
        _disasterDetail.Text = $"{Capitalized(DisasterInfo.Effect(_sim, def, _sim.DisasterSeverity))} ; {DisasterInfo.Severity(_sim)}.\n{status}{liability}";
        int span = striking ? _sim.DisasterEndTick - _sim.DisasterStartTick : _sim.DisasterStartTick - _sim.DisasterWarnTick;
        _disasterBar.Value = 100.0 * left / System.Math.Max(1, span);
        ((StyleBoxFlat)_disasterBar.GetThemeStylebox("fill")).BgColor = color;
    }

    private static string Capitalized(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private PanelContainer DisasterBanner()
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(760, 0),
            MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Clic : voir votre zone menacée" };
        _disasterStyle = UiTheme.Panel(8);
        _disasterStyle.SetBorderWidthAll(2);
        _disasterStyle.ContentMarginLeft = _disasterStyle.ContentMarginRight = 18;
        panel.AddThemeStyleboxOverride("panel", _disasterStyle);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 4);
        panel.AddChild(col);
        _disasterTitle = UiTheme.Label("", 16, UiTheme.Text, true);
        _disasterTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _disasterTitle.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(_disasterTitle);
        _disasterDetail = UiTheme.Label("", 13, UiTheme.Text);
        _disasterDetail.HorizontalAlignment = HorizontalAlignment.Center;
        _disasterDetail.MouseFilter = MouseFilterEnum.Ignore;
        col.AddChild(_disasterDetail);
        _disasterBar = Bar(UiTheme.Warning, 0);
        _disasterBar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _disasterBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = UiTheme.Warning, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 });
        col.AddChild(_disasterBar);
        panel.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ShowDisasterZone();
        };
        _topColumn.AddChild(panel);
        _topColumn.MoveChild(panel, 0);
        return panel;
    }

    /// <summary>The camera on the player's zone, which also becomes the alert the Home key goes back to.</summary>
    public void ShowDisasterZone()
    {
        if (_sim.DisasterZoneOf(_player) is not { } zone) return;
        if (_input.Theatre != Simulation.Ground) { ShowMessage("La catastrophe frappe la Terre : affichez la Terre pour voir la zone", 0); return; }
        _input.LastAlert = SimBridge.ToWorld(zone.Centre);
        _input.JumpToLastAlert();
    }

    private void NewDisasterWarning(Kardashev.Sim.Content.DisasterDef def)
    {
        _disasterSeen = (_sim.DisasterWarnTick, def.Index);
        _disasterBuildingsLost = _disasterUnitsLost = 0;
        _disasterOurs = _sim.DisasterZoneOf(_player) != null && !Watching;
        if (_disasterOurs && _input.Theatre == Simulation.Ground) _minimap.Ping(SimBridge.ToWorld(_sim.DisasterZoneOf(_player)!.Value.Centre));
    }

    /// <summary>The disaster's events for the messages: what it destroyed of ours, summed up at its end.</summary>
    private void OnDisasterEvent(SimEvent ev)
    {
        switch (ev.Type)
        {
            case SimEventType.DisasterKilled when ev.B == _player:
                if (ev.C == (int)Kardashev.Sim.Entities.EntityKind.Building) _disasterBuildingsLost++; else _disasterUnitsLost++;
                break;
            case SimEventType.DisasterEnded when _disasterOurs:
                _disasterOurs = false;
                string name = _sim.Content.Disasters[ev.B].Name;
                if (_disasterBuildingsLost + _disasterUnitsLost > 0)
                    ShowMessage($"{name} terminée : {Losses()}. Le réchauffement rend les suivantes plus fréquentes et plus graves.", 0, null, UiTheme.Warning);
                else ShowMessage($"{name} terminée sans perte", 0, null, UiTheme.Good);
                break;
        }
    }

    private string Losses()
    {
        var parts = new System.Collections.Generic.List<string>();
        if (_disasterBuildingsLost > 0) parts.Add($"{_disasterBuildingsLost} bâtiment{(_disasterBuildingsLost > 1 ? "s" : "")} détruit{(_disasterBuildingsLost > 1 ? "s" : "")}");
        if (_disasterUnitsLost > 0) parts.Add($"{_disasterUnitsLost} mort{(_disasterUnitsLost > 1 ? "s" : "")}");
        return string.Join(", ", parts);
    }
}
