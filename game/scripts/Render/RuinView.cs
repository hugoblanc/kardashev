using System.Collections.Generic;
using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Render;

/// <summary>
/// The ruins of the galaxy board (GalaxyBoard) once plundered (lot 6a of plan-technique-age4.md): a plundered ruin
/// vanishes when the player sees its place, never before, so that its disappearance tells nothing the player did not
/// witness. Runs after its WorldView, which reveals the scenery first explored in the same frame.
/// </summary>
public sealed partial class RuinView : Node
{
    private Simulation _sim = null!;
    private FogOfWar _fog = null!;
    private readonly List<(Ruin Ruin, Node3D Piece)> _ruins = new();
    private readonly HashSet<int> _gone = new();

    public void Init(Simulation sim, FogOfWar fog, Node board)
    {
        _sim = sim;
        _fog = fog;
        foreach (var ruin in sim.Ruins)
            if (board.FindChild($"Ruin{ruin.Index}", true, false) is Node3D piece) _ruins.Add((ruin, piece));
    }

    /// <summary>Whether the player has seen this ruin plundered (its piece is hidden for good).</summary>
    public bool SeenGone(int ruin) => _gone.Contains(ruin);

    /// <summary>Whether this ruin's piece is drawn on the board, null when the board has none (self-test).</summary>
    public bool? PieceShown(int ruin) => _ruins.Find(x => x.Ruin.Index == ruin).Piece?.Visible;

    public override void _Process(double delta)
    {
        foreach (var (ruin, piece) in _ruins)
        {
            if (!_gone.Contains(ruin.Index) && ruin.Pillaged && _fog.IsVisible(ruin.Centre.X.ToIntFloor(), ruin.Centre.Y.ToIntFloor())) _gone.Add(ruin.Index);
            if (_gone.Contains(ruin.Index)) piece.Visible = false;
        }
    }
}
