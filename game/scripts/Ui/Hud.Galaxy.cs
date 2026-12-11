using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The victories of the galaxy in the HUD (lot 6c of plan-technique-age4.md), on the model of the Grand Faisceau
/// (Hud.GreatBeam.cs): a banner per running countdown, ours in the accent colour and an enemy's in red. The Type III is a
/// team's, so it has one banner per team, keyed by the local player for ours and by the team's lowest living seat for an
/// enemy's; the Cerveau en couches has one per player. Each banner says when its countdown waits for the enemies (the grace
/// and the valve of lot 0), when it is stopped (a map lost, a strike, the Cerveau's star disputed) and what starts it again;
/// a message tells when one stops, resumes or starts after the wait, and an alert announces each step of an enemy's.
/// </summary>
public sealed partial class Hud
{
    private readonly Dictionary<int, (PanelContainer Panel, Label Text, ProgressBar Bar)> _typeIIIBanners = new();
    private readonly Dictionary<int, (PanelContainer Panel, Label Text, ProgressBar Bar)> _brainBanners = new();
    /// <summary>Countdowns seen stopped, and seen waiting, at the last frame: "t3:" for a Type III, "brain:" for a Cerveau.</summary>
    private readonly HashSet<string> _galaxyStopped = new(), _galaxyWaiting = new();

    /// <summary>Text of the Type III banner shown for this player (the local player for ours), for the self-test; empty when hidden.</summary>
    public string TypeIIIBannerText(int player) => _typeIIIBanners.TryGetValue(player, out var b) && b.Panel.Visible ? b.Text.Text : "";

    /// <summary>Text of the Cerveau en couches banner of this player, for the self-test; empty when hidden.</summary>
    public string LayeredBrainBannerText(int player) => _brainBanners.TryGetValue(player, out var b) && b.Panel.Visible ? b.Text.Text : "";

    private bool OnMyTeam(int player) => _sim.Players[player].Team == _sim.Players[_player].Team;

    /// <summary>The living member of this player's team with the lowest seat: the one whose Type III the simulation announces.</summary>
    private int TeamLead(int player) =>
        _sim.Players.FirstOrDefault(o => !o.Defeated && o.Team == _sim.Players[player].Team)?.Index ?? player;

    private void UpdateGalaxyCountdowns()
    {
        if (_sim.TheatreIndex(GameContent.GalaxyTheatre) < 0) return;
        var shown = new HashSet<int>();
        foreach (var lead in _sim.Players.Where(p => !p.Defeated && TeamLead(p.Index) == p.Index))
        {
            // Ours under the local player's seat, so that it takes our colours whoever leads the team.
            bool ours = OnMyTeam(lead.Index);
            int key = ours ? _player : lead.Index;
            shown.Add(key);
            UpdateTypeIIIBanner(key, lead.Index, lead.TypeIIIActive && !_sim.IsOver && (ours || _sim.AreEnemies(_player, lead.Index)));
        }
        foreach (int key in _typeIIIBanners.Keys.Where(k => !shown.Contains(k)).ToList()) UpdateTypeIIIBanner(key, key, false);
        foreach (var p in _sim.Players)
            UpdateBrainBanner(p.Index, p.LayeredBrainActive && !_sim.IsOver);
    }

    private void UpdateTypeIIIBanner(int key, int player, bool active)
    {
        if (!_typeIIIBanners.TryGetValue(key, out var c))
        {
            if (!active) return;
            c = CountdownBanner(key);
            _typeIIIBanners[key] = c;
        }
        c.Panel.Visible = active && !_government.Visible;
        if (!active) { _galaxyStopped.Remove($"t3:{key}"); _galaxyWaiting.Remove($"t3:{key}"); return; }
        bool stopped = _sim.TypeIIISuspended(player), waiting = _sim.TypeIIIWaiting(player);
        c.Text.Text = TypeIIIText(player, key == _player, stopped, waiting);
        c.Bar.Value = _sim.TypeIIIProgressPercent(player);
        c.Bar.Modulate = stopped || waiting ? new Color(1, 1, 1, 0.45f) : Colors.White;
        Toggled($"t3:{key}", waiting, stopped, () => AnnounceGalaxyCountdown(player, key == _player, "type III"),
            s => AnnounceGalaxyPause(player, key == _player, "type III", s));
    }

    private void UpdateBrainBanner(int player, bool active)
    {
        if (!_brainBanners.TryGetValue(player, out var c))
        {
            if (!active) return;
            c = CountdownBanner(player);
            _brainBanners[player] = c;
        }
        c.Panel.Visible = active && !_government.Visible;
        if (!active) { _galaxyStopped.Remove($"brain:{player}"); _galaxyWaiting.Remove($"brain:{player}"); return; }
        bool stopped = _sim.LayeredBrainSuspended(player), waiting = _sim.LayeredBrainWaiting(player);
        c.Text.Text = BrainText(player, stopped, waiting);
        c.Bar.Value = _sim.LayeredBrainProgressPercent(player);
        c.Bar.Modulate = stopped || waiting ? new Color(1, 1, 1, 0.45f) : Colors.White;
        Toggled($"brain:{player}", waiting, stopped, () => AnnounceGalaxyCountdown(player, OnMyTeam(player), "Cerveau en couches"),
            s => AnnounceGalaxyPause(player, OnMyTeam(player), "Cerveau en couches", s));
    }

    /// <summary>Calls <paramref name="started"/> when a wait ends, <paramref name="paused"/> when a countdown stops or resumes.</summary>
    private void Toggled(string id, bool waiting, bool stopped, System.Action started, System.Action<bool> paused)
    {
        if (!waiting && _galaxyWaiting.Remove(id)) started();
        else if (waiting) _galaxyWaiting.Add(id);
        if (waiting || stopped == _galaxyStopped.Contains(id)) return;
        if (stopped) _galaxyStopped.Add(id); else _galaxyStopped.Remove(id);
        paused(stopped);
    }

    private string TypeIIIText(int player, bool ours, bool stopped, bool waiting)
    {
        string remaining = SystemsInfo.Clock(_sim.TypeIIITicksRemaining(player));
        string who = ours ? "" : $" ({TeamName(player)})";
        int held = _sim.StarsHeld(player), threshold = _sim.TypeIIIThreshold;
        if (waiting)
        {
            string left = SystemsInfo.Clock(_sim.TypeIIIWaitLeft(player));
            return ours ? $"Type III atteint ({held}/{threshold} étoiles) : le décompte démarre dans {left} au plus, le temps que {Awaited(player)}."
                : $"ALERTE : l'adversaire{who} tient {held} étoiles sur {_sim.GalaxyStars}, son décompte du type III démarre dans {left} au plus. Disputez ses étoiles !";
        }
        if (stopped)
        {
            string lost = TeamLostMaps(player);
            return ours ? $"Type III : décompte arrêté à {remaining}. Reprenez {lost} pour qu'il reparte."
                : $"Type III de l'adversaire{who} : décompte arrêté à {remaining} tant qu'il n'a pas repris {lost}.";
        }
        return ours ? $"Type III : {held}/{threshold} étoiles tenues, victoire dans {remaining}. Gardez-les toutes !"
            : $"ALERTE : l'adversaire{who} tient {held} étoiles sur {_sim.GalaxyStars}, type III dans {remaining}. Rasez ou disputez ses étoiles !";
    }

    /// <summary>An ally's Cerveau wins for us too: its banner reads as ours, with its owner's name.</summary>
    private string BrainText(int player, bool stopped, bool waiting)
    {
        string text = OwnBrainText(player, stopped, waiting);
        const string head = "Cerveau en couches";
        return player != _player && OnMyTeam(player) && text.StartsWith(head)
            ? $"{head} allié ({Texts.PlayerName(_sim, player, _player)}){text[head.Length..]}" : text;
    }

    private string OwnBrainText(int player, bool stopped, bool waiting)
    {
        string remaining = SystemsInfo.Clock(_sim.LayeredBrainTicksRemaining(player));
        bool mine = OnMyTeam(player);
        string nation = Texts.PlayerName(_sim, player, _player);
        if (waiting)
        {
            string left = SystemsInfo.Clock(_sim.LayeredBrainWaitLeft(player));
            return mine ? $"Cerveau en couches achevé : le décompte démarre dans {left} au plus, le temps que {Awaited(player)}."
                : $"ALERTE : le décompte du Cerveau en couches adverse ({nation}) démarre dans {left} au plus. Détruisez-le avant !";
        }
        if (stopped)
        {
            if (_sim.LayeredBrainStarDisputed(player))
                return mine ? $"Cerveau en couches : décompte arrêté à {remaining}, son étoile est disputée. Rasez le Collecteur ennemi de son disque !"
                    : $"Cerveau en couches adverse ({nation}) : décompte arrêté à {remaining} tant que son étoile est disputée.";
            string lost = LostMaps(player);
            if (mine)
                return lost.Length > 0 ? $"Cerveau en couches : décompte arrêté à {remaining}. Reprenez {lost} pour qu'il reparte."
                    : $"Cerveau en couches en grève : décompte arrêté à {remaining}.";
            return $"Cerveau en couches adverse ({nation}) : décompte arrêté à {remaining}" + (lost.Length > 0 ? $" tant qu'il n'a pas repris {lost}." : " (grève).");
        }
        return mine ? $"Cerveau en couches achevé : transcendance dans {remaining}. Défendez-le et tenez son étoile !"
            : $"ALERTE : le Cerveau en couches de l'adversaire ({nation}) l'emporte dans {remaining}. Détruisez-le, ou disputez son étoile !";
    }

    /// <summary>"l'adversaire s'installe" or "les adversaires s'installent": the enemies a countdown in the galaxy waits for.</summary>
    private string Awaited(int player)
    {
        int galaxy = _sim.TheatreIndex(GameContent.GalaxyTheatre);
        return _sim.AwaitedRivals(player, galaxy).Count() > 1 ? "les adversaires s'installent" : "l'adversaire s'installe";
    }

    /// <summary>"Chine 2", or "Chine 2 et Inde" for a team of several living players.</summary>
    private string TeamName(int player)
    {
        var names = _sim.Players.Where(o => !o.Defeated && o.Team == _sim.Players[player].Team).Select(o => Texts.PlayerName(_sim, o.Index, _player)).ToList();
        return string.Join(" et ", names);
    }

    /// <summary>The maps lost by the members of this player's team: a Type III stops when any of them loses one.</summary>
    private string TeamLostMaps(int player)
    {
        var lost = _sim.Players.Where(o => !o.Defeated && o.Team == _sim.Players[player].Team).Select(o => LostMaps(o.Index)).FirstOrDefault(s => s.Length > 0);
        return lost ?? "la carte perdue";
    }

    private void AnnounceGalaxyPause(int player, bool ours, string what, bool stopped)
    {
        string name = ours ? "" : $" adverse ({Texts.PlayerName(_sim, player, _player)})";
        if (ours) ShowMessage(stopped ? $"Décompte du {what} arrêté" : $"Décompte du {what} reparti", 0, null, stopped ? UiTheme.Warning : UiTheme.Good);
        else ShowMessage(stopped ? $"Décompte du {what}{name} arrêté" : $"ALERTE : le décompte du {what}{name} repart", 0, null, stopped ? UiTheme.Good : UiTheme.Warning);
    }

    /// <summary>The wait for the enemies is over: the countdown to the victory starts.</summary>
    private void AnnounceGalaxyCountdown(int player, bool ours, string what)
    {
        string duration = SystemsInfo.Clock(what == "type III" ? _sim.TypeIIITicksRemaining(player) : _sim.LayeredBrainTicksRemaining(player));
        if (ours) ShowMessage($"Décompte du {what} lancé : victoire dans {duration}", 0, null, UiTheme.Good);
        else ShowMessage($"ALERTE : le décompte du {what} adverse ({Texts.PlayerName(_sim, player, _player)}) démarre : il gagne dans {duration}", 0, null, UiTheme.Warning);
    }

    private void HandleGalaxyVictoryEvent(SimEvent ev)
    {
        bool ours = OnMyTeam(ev.B);
        if (!ours && !_sim.AreEnemies(_player, ev.B)) return;
        string nation = Texts.PlayerName(_sim, ev.B, _player);
        switch (ev.Type)
        {
            case SimEventType.TypeIIIStarted:
                // Ours: the banner, shown from this frame on, is the one message.
                if (!ours) ShowMessage($"ALERTE : l'adversaire ({TeamName(ev.B)}) tient {ev.C} étoiles sur {_sim.GalaxyStars}, le seuil du type III. Disputez ses étoiles !", 0, null, UiTheme.Warning);
                break;
            case SimEventType.TypeIIICancelled:
                ShowMessage(ours ? $"Type III perdu : {ev.C}/{_sim.TypeIIIThreshold} étoiles, le décompte repart de zéro"
                    : $"Type III adverse ({TeamName(ev.B)}) brisé : sous le seuil, son décompte repart de zéro", 0, null, ours ? UiTheme.Warning : UiTheme.Good);
                break;
            case SimEventType.LayeredBrainStarted:
                if (ev.B == _player) ShowMessage("Chantier du Cerveau en couches ouvert : vos Réplicateurs le bâtissent", 0);
                else if (ours) ShowMessage($"Votre allié ({nation}) bâtit un Cerveau en couches : sa transcendance est aussi la vôtre", 0, null, UiTheme.Good);
                else if (!ours) PetalAlert(ev, $"ALERTE : l'adversaire ({nation}) bâtit un Cerveau en couches dans le bras galactique. Clic ou Origine : y aller");
                break;
            case SimEventType.LayeredBrainCountdownStarted:
                if (ours) break;
                PetalAlert(ev, _sim.LayeredBrainWaiting(ev.B)
                    ? $"ALERTE : Cerveau en couches adverse ({nation}) achevé, son décompte démarre dans {SystemsInfo.Clock(_sim.LayeredBrainWaitLeft(ev.B))} au plus. Clic ou Origine : y aller"
                    : $"ALERTE : le Cerveau en couches de l'adversaire ({nation}) est achevé, il gagne dans {SystemsInfo.Duration(_sim.Content.LayeredBrainCountdownTicks)}. Clic ou Origine : y aller");
                break;
            case SimEventType.LayeredBrainCancelled:
                ShowMessage(ev.B == _player ? "Cerveau en couches détruit : son décompte est perdu"
                    : ours ? $"Cerveau en couches allié ({nation}) détruit : son décompte est perdu" : $"Cerveau en couches adverse ({nation}) détruit",
                    0, null, ours ? UiTheme.Warning : UiTheme.Good);
                break;
        }
    }

    /// <summary>The Cerveau en couches' rules in its build tooltip: where, what it needs, its path and price, its countdown.</summary>
    private string LayeredBrainRules()
    {
        var c = _sim.Content;
        int held = _sim.StarsHeld(_player);
        bool choir = _sim.LayeredBrainPathFor(_player) == LayeredBrainPath.Choir;
        string path = choir ? $"Voie du Choeur (Cohésion au moins {c.LayeredBrainChoirCohesion}, aucune ruine pillée)"
            : $"Voie de l'Avaleur : +{c.LayeredBrainSwallowerPercent - 100} % (Cohésion sous {c.LayeredBrainChoirCohesion} ou ruine pillée)";
        return $"{(held >= c.LayeredBrainStars ? "✓" : "✗")} {c.LayeredBrainStars} étoiles tenues ({held}/{c.LayeredBrainStars})\n"
            + "Dans le disque d'une étoile que vous tenez, hors des zones de départ : il la tient comme un Collecteur.\n"
            + $"{path}.\n"
            + $"Décompte : {SystemsInfo.Duration(c.LayeredBrainCountdownTicks)}, arrêté si son étoile est disputée ou si vous perdez une carte ; détruit, tout est perdu.\n"
            + $"Il démarre {SystemsInfo.Duration(c.GreatBeamGraceTicks)} après l'arrivée du dernier adversaire dans la galaxie, au plus tard {SystemsInfo.Duration(c.GreatBeamRivalWaitTicks)} après l'achèvement.\n"
            + "Au bout du décompte : la transcendance, victoire.";
    }
}
