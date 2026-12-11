using Godot;
using Kardashev.Client.Render;
using Kardashev.Client.Ui;

namespace Kardashev.Client.Watch;

/// <summary>
/// The banner under the top bar that announces each key moment as it comes: the game time, what happened, on which map.
/// It stays <see cref="Seconds"/> real seconds then fades; a new moment replaces it.
/// </summary>
public sealed partial class MomentBanner : PanelContainer
{
    public const double Seconds = 6;
    private Label _time = null!, _title = null!, _map = null!;
    private ColorRect _swatch = null!;
    private double _left;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var st = UiTheme.Panel(8);
        st.ContentMarginLeft = st.ContentMarginRight = 18;
        st.ContentMarginTop = st.ContentMarginBottom = 7;
        st.BorderColor = new Color(UiTheme.Accent, 0.55f);
        AddThemeStyleboxOverride("panel", st);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);
        _swatch = new ColorRect { CustomMinimumSize = new Vector2(6, 22), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(_swatch);
        _time = UiTheme.Label("", 16, UiTheme.Accent, true);
        row.AddChild(_time);
        _title = UiTheme.Label("", 18, UiTheme.Text, true);
        row.AddChild(_title);
        _map = UiTheme.Label("", 14, UiTheme.TextDim);
        _map.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(_map);
        Visible = false;
    }

    public string Text => _title.Text;

    public void Show(KeyMoment m, string map)
    {
        _time.Text = SystemsInfo.Clock(m.Tick);
        _title.Text = m.Title;
        _map.Text = map;
        _swatch.Color = m.Player >= 0 ? Palette.TeamColor(m.Player) : UiTheme.Accent;
        _left = Seconds;
        Modulate = Colors.White;
        Visible = true;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _left -= delta;
        if (_left < 1) Modulate = new Color(1, 1, 1, (float)System.Math.Max(0, _left));
        if (_left <= 0) Visible = false;
    }
}
