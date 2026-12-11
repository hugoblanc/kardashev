using Godot;
using Kardashev.Client.Render;

namespace Kardashev.Client.Ui;

/// <summary>The minimap with its button column, and the allied signals drawn over the map.</summary>
public sealed partial class Hud
{
    private const int MinimapPanelMargin = 6;
    private const int MinimapGap = 4;
    private const int MinimapSide = BottomHeight - 2 * MinimapPanelMargin;
    private const float MinimapPanelWidth = BottomHeight + MinimapGap + MinimapBar.Width;

    private AllySignals _signals = null!;
    private MinimapBar _minimapBar = null!;

    public AllySignals Signals => _signals;
    public MinimapBar MinimapButtons => _minimapBar;

    /// <summary>Added before the panels: the markers on the ground pass under the interface.</summary>
    private void BuildSignals()
    {
        _signals = new AllySignals { Name = "AllySignals" };
        AddChild(_signals);
    }

    /// <summary>The square minimap in the screen corner, its buttons on the inner side, towards the selection panel.</summary>
    private Minimap BuildMinimap(Control panel, TheatreViews world, RtsCamera camera)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", MinimapGap);
        panel.AddChild(row);
        var minimap = new Minimap { CustomMinimumSize = new Vector2(MinimapSide, MinimapSide) };
        row.AddChild(minimap);
        minimap.Init(_sim, world, camera, _player);
        _signals.Init(_sim, _driver, world, camera, minimap, _player);
        _signals.Message = ShowMessage;
        minimap.Signals = _signals;
        _minimapBar = new MinimapBar { Name = "MinimapBar" };
        row.AddChild(_minimapBar);
        _minimapBar.Init(minimap, _signals);
        return minimap;
    }
}
