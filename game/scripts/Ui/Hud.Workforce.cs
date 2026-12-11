using Godot;

namespace Kardashev.Client.Ui;

/// <summary>The split of the workers by activity (WorkforcePanel.cs), under the idle counters.</summary>
public sealed partial class Hud
{
    private WorkforcePanel _workforce = null!;

    public WorkforcePanel Workforce => _workforce;

    private void BuildWorkforce()
    {
        _workforce = new WorkforcePanel { Name = "Workforce", SizeFlagsHorizontal = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(IdleButtonWidth, 0) };
        _leftColumn.AddChild(_workforce);
        _workforce.Init(_sim, _input, _player, () => Watching);
    }
}
