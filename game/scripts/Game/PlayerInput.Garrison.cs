using System.Linq;
using Kardashev.Sim;
using Kardashev.Sim.Commands;

namespace Kardashev.Client.Game;

/// <summary>Shelter (Simulation.Garrison.cs): the general alert, its end, and letting the occupants of a building out.</summary>
public sealed partial class PlayerInput
{
    /// <summary>F7: every own worker on the Earth runs to the nearest shelter with room (Centre de gouvernement, Tourelle).</summary>
    public void SoundAlert()
    {
        var workers = _sim.Entities.Where(e => e.Alive && e.Owner == _player && e.Theatre == Simulation.Ground && IsWorker(e)).Select(e => e.Id).ToArray();
        if (workers.Length == 0) { Message?.Invoke("Aucun ouvrier à mettre à l'abri"); return; }
        _driver.Submit(Command.Garrison(_player, workers));
        Message?.Invoke("Alerte générale : les ouvriers courent s'abriter   (F8 : retour au travail)");
    }

    /// <summary>F8: every shelter lets its occupants out, the workers back to their work.</summary>
    public void AllClear()
    {
        _driver.Submit(Command.AllClearAlert(_player));
        Message?.Invoke("Fin d'alerte : retour au travail");
    }

    public void Ungarrison(int[] buildings) => _driver.Submit(Command.Ungarrison(_player, buildings));
}
