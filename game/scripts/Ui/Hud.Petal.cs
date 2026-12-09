using System.Collections.Generic;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The First Petal in the HUD (lot 6c): a banner per running countdown, ours in the accent colour and an enemy's in
/// red, as for the Planetary project, and an alert at each step of an enemy Petal, as Age of Empires announces a Wonder.
/// In a match of age 3 the same countdown opens the solar system instead of winning (plan-technique-age3.md, lot 4).
/// </summary>
public sealed partial class Hud
{
    private readonly Dictionary<int, (PanelContainer Panel, Label Text, ProgressBar Bar)> _petalBanners = new();

    /// <summary>Players whose Petal banner is shown, for the self-test.</summary>
    public IEnumerable<int> PetalBannersShown
    {
        get
        {
            foreach (var (player, banner) in _petalBanners)
                if (banner.Panel.Visible) yield return player;
        }
    }

    /// <summary>The Petal opens the solar system rather than winning: the match has that map.</summary>
    private bool PetalOpensSystem => SystemsInfo.HasSolarSystem(_sim);

    private bool PetalShown(int player) =>
        _sim.Players[player].PetalActive && !_sim.IsOver && (player == _player || _sim.AreEnemies(_player, player));

    private void UpdatePetalCountdowns()
    {
        foreach (var p in _sim.Players)
        {
            bool active = PetalShown(p.Index);
            if (!_petalBanners.TryGetValue(p.Index, out var c))
            {
                if (!active) continue;
                c = CountdownBanner(p.Index);
                _petalBanners[p.Index] = c;
            }
            c.Panel.Visible = active && !_government.Visible;
            if (!active) continue;
            string remaining = SystemsInfo.Clock(_sim.PetalTicksRemaining(p.Index));
            string nation = Texts.Nation(p.Nation);
            c.Text.Text = (p.Index == _player, PetalOpensSystem) switch
            {
                (true, false) => $"Premier Pétale achevé : victoire dans {remaining}. Défendez-le sur L1 !",
                (true, true) => $"Premier Pétale achevé : le système solaire s'ouvre dans {remaining}. Défendez-le sur L1 !",
                (false, false) => $"ALERTE : le Premier Pétale de l'adversaire ({nation}) l'emporte dans {remaining}. Détruisez-le sur L1 !",
                (false, true) => $"ALERTE : le Premier Pétale de l'adversaire ({nation}) lui ouvre le système solaire dans {remaining}. Détruisez-le sur L1 !",
            };
            c.Bar.Value = _sim.PetalProgressPercent(p.Index);
        }
    }

    private void HandlePetalEvent(SimEvent ev)
    {
        bool mine = ev.B == _player;
        if (!mine && !_sim.AreEnemies(_player, ev.B)) return;
        string nation = Texts.Nation(_sim.Players[ev.B].Nation);
        switch (ev.Type)
        {
            case SimEventType.PetalStarted:
                if (mine) ShowMessage("Chantier du Premier Pétale ouvert sur L1 : vos Cargos le bâtissent", 0);
                else PetalAlert(ev, $"ALERTE : l'adversaire ({nation}) bâtit son Premier Pétale sur L1. Clic ou Origine : y aller");
                break;
            case SimEventType.PetalCountdownStarted:
                string duration = SystemsInfo.Duration(_sim.Content.PetalCountdownTicks);
                if (mine) ShowMessage(PetalOpensSystem ? $"Premier Pétale achevé : tenez {duration} pour ouvrir le système solaire" : $"Premier Pétale achevé : tenez {duration} pour l'emporter", 0);
                else PetalAlert(ev, PetalOpensSystem
                    ? $"ALERTE : le Premier Pétale de l'adversaire ({nation}) est achevé, il lui ouvre le système solaire dans {duration}. Clic ou Origine : y aller"
                    : $"ALERTE : le Premier Pétale de l'adversaire ({nation}) est achevé, il gagne dans {duration}. Clic ou Origine : y aller");
                break;
            case SimEventType.PetalCancelled:
                ShowMessage(mine ? "Premier Pétale détruit : son décompte est perdu" : $"Premier Pétale adverse ({nation}) détruit", 0, null, mine ? UiTheme.Warning : UiTheme.Good);
                break;
        }
    }

    /// <summary>
    /// The alert points at the wonder (Petal or Grand Faisceau) when its map is the one shown; elsewhere it still warns,
    /// without promising a jump it cannot make.
    /// </summary>
    private void PetalAlert(SimEvent ev, string text)
    {
        if (_sim.Get(ev.A) is { } petal && _input.OnShownMap(petal))
        {
            var at = SimBridge.ToWorld(petal.Position);
            _minimap.Ping(at);
            _input.LastAlert = at;
            ShowMessage(text, 0, () => _input.JumpToLastAlert(), UiTheme.Warning);
        }
        else ShowMessage(text.Replace(". Clic ou Origine : y aller", ""), 0, null, UiTheme.Warning);
    }
}
