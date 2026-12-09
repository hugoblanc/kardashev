using System.Collections.Generic;
using Kardashev.Sim;
using Kardashev.Sim.Commands;
using Kardashev.Sim.Content;
using Kardashev.Sim.Entities;

namespace Kardashev.Client.Ui;

/// <summary>
/// The stocks that hold something up right now, each with why, for the top bar (lot E3): the building in hand that the
/// stocks cannot pay, the guide's next step that they cannot pay, an order the simulation refused for want of stock
/// (a few seconds), and a converter or a fuelled plant standing still for want of its input. Client only, read from the
/// simulation and from the orders sent.
/// </summary>
public sealed class StockShortages
{
    /// <summary>How long a refused order keeps its stocks in red.</summary>
    private const int RefusalTicks = 8 * Simulation.TicksPerSecond;
    /// <summary>How long after it was sent a refusal is put on the last order (the network delays it a few ticks); later, it is someone else's (a repair).</summary>
    private const int ReplyTicks = 2 * Simulation.TicksPerSecond;

    private readonly Simulation _sim;
    private readonly int _player;
    private (Cost Cost, string Name, int Tick)? _lastOrder;
    private readonly Dictionary<ResourceKind, (string Reason, int Until)> _refused = new();
    private readonly Dictionary<ResourceKind, string> _blocking = new();
    private (int Tick, string? Guide, int Placing) _computed = (-1, null, -1);

    public StockShortages(Simulation sim, int player)
    {
        _sim = sim;
        _player = player;
    }

    /// <summary>Remembers what the last paid order cost, so that a refusal can tell which stock was missing.</summary>
    public void Sent(Command c)
    {
        if (c.Player != _player) return;
        var content = _sim.Content;
        (Cost, string)? order = c.Type switch
        {
            CommandType.Build when c.DefIndex >= 0 && c.DefIndex < content.Buildings.Count
                => (_sim.BuildingCost(_player, content.Buildings[c.DefIndex]), content.Buildings[c.DefIndex].Name),
            CommandType.Train when c.DefIndex >= 0 && c.DefIndex < content.Units.Count
                => (_sim.UnitCost(_player, content.Units[c.DefIndex]), content.Units[c.DefIndex].Name),
            CommandType.Research when c.DefIndex >= 0 && c.DefIndex < content.Techs.Count
                => (_sim.TechCost(_player, content.Techs[c.DefIndex]), content.Techs[c.DefIndex].Name),
            CommandType.StartPlanetaryProject => (_sim.PlanetaryCost(_player, _sim.PlanetaryPathFor(_player)), "Projet planétaire"),
            _ => null,
        };
        if (order is var (cost, name)) _lastOrder = (cost, name, _sim.Tick);
    }

    /// <summary>A refusal for want of stock soon after a paid order: the stocks that order lacked stay in red for a few seconds.</summary>
    public void Read(List<SimEvent> events)
    {
        foreach (var ev in events)
        {
            if (ev.Type != SimEventType.NotEnoughResources || ev.B != _player || _lastOrder is not var (cost, name, sent)) continue;
            _lastOrder = null;
            if (_sim.Tick - sent > ReplyTicks) continue;
            var me = _sim.Players[_player];
            foreach (var k in Cost.Kinds)
                if (cost[k] - me.Get(k).ToIntFloor() is > 0 and var lacking)
                    _refused[k] = ($"{name} refusé : il manquait {Texts.Count(lacking)}", _sim.Tick + RefusalTicks);
            _computed = (-1, null, -1);
        }
    }

    /// <summary>The stocks in shortage and why, recomputed once per tick or when the guide or the building in hand changes.</summary>
    public IReadOnlyDictionary<ResourceKind, string> Blocking(GuideStep? guide, int placingDef)
    {
        var key = (_sim.Tick, guide?.Action == GuideAction.Build ? guide.Key : null, placingDef);
        if (key == _computed) return _blocking;
        _computed = key;
        _blocking.Clear();
        var me = _sim.Players[_player];
        if (placingDef >= 0) Lacks(_sim.BuildingCost(_player, _sim.Content.Buildings[placingDef]), $"{_sim.Content.Buildings[placingDef].Name} à poser");
        if (key.Item2 is { } next && _sim.Content.Buildings.Contains(next))
            Lacks(_sim.BuildingCost(_player, _sim.Content.Buildings[next]), $"Prochaine étape, {_sim.Content.Buildings[next].Name}");
        foreach (var (k, (reason, until)) in _refused)
            if (until > _sim.Tick) _blocking.TryAdd(k, reason);
        StalledConverters(me);
        return _blocking;

        void Lacks(Cost cost, string what)
        {
            foreach (var k in Cost.Kinds)
                if (cost[k] - me.Get(k).ToIntFloor() is > 0 and var lacking) _blocking.TryAdd(k, $"{what} : il manque {Texts.Count(lacking)}");
        }
    }

    /// <summary>Own converters and fuelled plants with an input run dry: the stock they wait for.</summary>
    private void StalledConverters(PlayerState me)
    {
        foreach (var e in _sim.Entities)
        {
            if (!e.Alive || e.Owner != _player || e.Kind != EntityKind.Building || !e.IsComplete) continue;
            var def = _sim.BuildingDef(e);
            if (def.ConsumesPerMinute == Cost.None || _sim.ConverterFed(_player, def)) continue;
            string state = def.EnergyDelta > 0 ? $"à {def.UnfueledEnergyPercent} % de ses MW" : "à l'arrêt";
            foreach (var k in Cost.Kinds)
                if (def.ConsumesPerMinute[k] != 0 && me.Get(k) < Kardashev.Sim.Math.Fix.One)
                    _blocking.TryAdd(k, $"{def.Name} {state} faute de {StockStyle.Lower(k)}");
        }
    }
}
