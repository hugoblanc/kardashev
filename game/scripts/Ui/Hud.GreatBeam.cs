using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The Grand Faisceau in the HUD (plan-technique-age3.md, lot 6c), on the model of the First Petal (Hud.Petal.cs): a
/// banner per running countdown, ours in the accent colour and an enemy's in red, which says when the countdown waits
/// (a map lost, a strike, the enemies not settled in the system yet, lot 0) and what starts it; an alert at each step of
/// an enemy's, from its site on, as Age of Empires announces a Wonder; a message when a countdown stops or starts. In a
/// match that has the galaxy, every text says that the countdown opens it instead of winning (lot 4 of plan-technique-age4.md).
/// </summary>
public sealed partial class Hud
{
    private readonly Dictionary<int, (PanelContainer Panel, Label Text, ProgressBar Bar)> _beamBanners = new();
    /// <summary>Countdowns seen suspended at the last frame, to tell the player when one stops or resumes.</summary>
    private readonly HashSet<int> _beamsSuspended = new();
    /// <summary>Complete Grand Faisceaux seen waiting for the enemies at the last frame, to tell when their countdown starts.</summary>
    private readonly HashSet<int> _beamsWaiting = new();

    /// <summary>Players whose Grand Faisceau banner is shown, for the self-test.</summary>
    public IEnumerable<int> GreatBeamBannersShown => _beamBanners.Where(b => b.Value.Panel.Visible).Select(b => b.Key);

    /// <summary>Text of the banner of this player's countdown, for the self-test; empty when hidden.</summary>
    public string GreatBeamBannerText(int player) => _beamBanners.TryGetValue(player, out var b) && b.Panel.Visible ? b.Text.Text : "";

    private bool GreatBeamShown(int player) =>
        _sim.Players[player].GreatBeamActive && !_sim.IsOver && (player == _player || _sim.AreEnemies(_player, player));

    private void UpdateGreatBeamCountdowns()
    {
        foreach (var p in _sim.Players)
        {
            bool active = GreatBeamShown(p.Index);
            if (!_beamBanners.TryGetValue(p.Index, out var c))
            {
                if (!active) continue;
                c = CountdownBanner(p.Index);
                _beamBanners[p.Index] = c;
            }
            c.Panel.Visible = active && !_government.Visible;
            if (!active) { _beamsSuspended.Remove(p.Index); _beamsWaiting.Remove(p.Index); continue; }
            bool suspended = _sim.GreatBeamSuspended(p.Index), waiting = _sim.GreatBeamWaiting(p.Index);
            c.Text.Text = BeamWaitText(p.Index) ?? BeamBannerText(p.Index, suspended);
            c.Bar.Value = _sim.GreatBeamProgressPercent(p.Index);
            c.Bar.Modulate = suspended || waiting ? new Color(1, 1, 1, 0.45f) : Colors.White;
            if (!waiting && _beamsWaiting.Remove(p.Index)) AnnounceBeamCountdown(p.Index);
            else if (waiting) _beamsWaiting.Add(p.Index);
            if (suspended == _beamsSuspended.Contains(p.Index)) continue;
            if (suspended) _beamsSuspended.Add(p.Index); else _beamsSuspended.Remove(p.Index);
            AnnounceBeamPause(p.Index, suspended);
        }
    }

    private string BeamBannerText(int player, bool suspended)
    {
        string remaining = SystemsInfo.Clock(_sim.GreatBeamTicksRemaining(player));
        string nation = Texts.PlayerName(_sim, player, _player);
        bool mine = player == _player;
        bool galaxy = _sim.GreatBeamOpensGalaxy;
        if (!suspended && galaxy)
            return mine ? $"Grand Faisceau achevé : la sonde part dans {remaining} et vous ouvre le bras galactique. Tenez vos trois cartes !"
                : $"ALERTE : le Grand Faisceau de l'adversaire ({nation}) lui ouvre le bras galactique dans {remaining}. Détruisez-le, ou prenez-lui une carte !";
        if (!suspended)
            return mine ? $"Grand Faisceau achevé : la sonde part dans {remaining}, victoire. Défendez-le et tenez vos trois cartes !"
                : $"ALERTE : le Grand Faisceau de l'adversaire ({nation}) l'emporte dans {remaining}. Détruisez-le, ou prenez-lui une carte !";
        string lost = LostMaps(player);
        if (mine)
            return lost.Length > 0 ? $"Grand Faisceau : décompte arrêté à {remaining}. Reprenez {lost} pour qu'il reparte."
                : $"Grand Faisceau en grève : décompte arrêté à {remaining}.";
        return $"Grand Faisceau de l'adversaire ({nation}) : décompte arrêté à {remaining}" + (lost.Length > 0 ? $" tant qu'il n'a pas repris {lost}." : " (grève).");
    }

    /// <summary>
    /// Why the complete Grand Faisceau of this player does not count down yet (lot 0 of plan-technique-age4.md): an enemy
    /// not in the system, whose arrival starts the grace, or the grace left to the last one; null once it counts down.
    /// </summary>
    private string? BeamWaitText(int player)
    {
        if (!_sim.GreatBeamWaiting(player)) return null;
        string left = SystemsInfo.Clock(_sim.GreatBeamWaitLeft(player));
        string nation = Texts.PlayerName(_sim, player, _player);
        bool mine = player == _player;
        int solar = _sim.TheatreIndex(GameContent.SolarTheatre);
        var awaited = _sim.GreatBeamAwaitedRivals(player).ToList();
        string grace = $"{_sim.Content.GreatBeamGraceTicks / (60 * Simulation.TicksPerSecond)} min";
        // One line as long as the running countdown's at most: the guide card names the players awaited.
        if (awaited.Any(o => o.ArrivedAt(solar) < 0))
        {
            if (mine) return $"Grand Faisceau achevé : décompte {grace} après l'arrivée adverse dans le système, au plus tard {left}";
            return awaited.Any(o => o.Index == _player && o.ArrivedAt(solar) < 0)
                ? $"Grand Faisceau adverse ({nation}) : décompte {grace} après votre arrivée au système, {left} au plus"
                : $"Grand Faisceau adverse ({nation}) : décompte {grace} après l'arrivée du dernier joueur, au plus tard {left}";
        }
        if (mine) return $"Grand Faisceau achevé : le décompte démarre dans {left}, le temps que {(awaited.Count > 1 ? "les adversaires s'installent" : "l'adversaire s'installe")}.";
        return $"ALERTE : le décompte du Grand Faisceau adverse ({nation}) démarre dans {left}. Détruisez-le avant !";
    }

    /// <summary>The maps this player's age opened and that it no longer holds, "la Terre et l'orbite".</summary>
    private string LostMaps(int player)
    {
        var p = _sim.Players[player];
        var names = _sim.Theatres.Where(t => t.Def.Age <= p.Age && !p.InTheatre(t.Index)).Select(t => Texts.MapWithArticle(t.Def)).ToList();
        return names.Count switch { 0 => "", 1 => names[0], _ => $"{string.Join(", ", names.Take(names.Count - 1))} et {names[^1]}" };
    }

    /// <summary>
    /// What an age 3 building of ours cannot say by itself: a Lance-faisceau with no Flux does not fire (its price per
    /// shot, lot 6b), and a Flux maker in the shade of another player's Light curtain makes less.
    /// </summary>
    private string? Age3BuildingLine(Kardashev.Sim.Content.BuildingDef b)
    {
        if (b.Key == Kardashev.Sim.Content.GameContent.BeamLanceKey && _sim.Players[_player].Flux < Kardashev.Sim.Math.Fix.FromInt(b.FluxPerShot))
            return $"Ne tire pas : plus de Flux ({b.FluxPerShot} Flux par tir)";
        int shade = _sim.LightShade(_player);
        if (b.FluxPerMinute > 0 && shade < 0) return $"Dans l'ombre d'un Rideau de lumière adverse : Flux {shade} %";
        return null;
    }

    /// <summary>The Grand Faisceau's rules in its build tooltip: where, what it needs, its path and price, its countdown.</summary>
    private string GreatBeamRules()
    {
        var c = _sim.Content;
        int standing = _sim.StandingSegments(_player);
        bool arche = _sim.GreatBeamPathFor(_player) == GreatBeamPath.Arche;
        string path = arche ? $"Voie de l'Arche (Cohésion au moins {c.GreatBeamArcheCohesion}, aucun Rideau de lumière)"
            : $"Voie de la Conquête : +{c.GreatBeamConquestPercent - 100} % (Cohésion sous {c.GreatBeamArcheCohesion} ou Rideau de lumière)";
        return $"{(standing >= c.GreatBeamSegments ? "✓" : "✗")} {c.GreatBeamSegments} Segments d'essaim debout ({standing}/{c.GreatBeamSegments})\n"
            + $"Où vous voulez dans le disque de captage, autour du Soleil.\n{path}.\n"
            + $"Décompte : {SystemsInfo.Duration(c.GreatBeamCountdownTicks)}, arrêté tant que vous ne tenez pas toutes vos cartes ; détruit, tout est perdu.\n"
            + $"Il démarre {SystemsInfo.Duration(c.GreatBeamGraceTicks)} après l'arrivée du dernier adversaire dans le système, au plus tard {SystemsInfo.Duration(c.GreatBeamRivalWaitTicks)} après l'achèvement.\n"
            + (_sim.GreatBeamOpensGalaxy ? "Au bout du décompte, la sonde vous ouvre le bras galactique (âge 4) : une Citadelle, deux Réplicateurs et un stock."
                : "Au bout du décompte, la sonde part : victoire.");
    }

    private void AnnounceBeamPause(int player, bool suspended)
    {
        bool mine = player == _player;
        string nation = Texts.PlayerName(_sim, player, _player);
        if (mine) ShowMessage(suspended ? "Décompte du Grand Faisceau arrêté : il faut tenir toutes vos cartes" : "Décompte du Grand Faisceau reparti", 0, null,
            suspended ? UiTheme.Warning : UiTheme.Good);
        else ShowMessage(suspended ? $"Décompte du Grand Faisceau adverse ({nation}) arrêté" : $"ALERTE : le décompte du Grand Faisceau adverse ({nation}) repart", 0, null,
            suspended ? UiTheme.Good : UiTheme.Warning);
    }

    /// <summary>The wait for the enemies is over (lot 0): the countdown to the victory starts.</summary>
    private void AnnounceBeamCountdown(int player)
    {
        string duration = SystemsInfo.Clock(_sim.GreatBeamTicksRemaining(player));
        bool galaxy = _sim.GreatBeamOpensGalaxy;
        if (player == _player) ShowMessage($"Décompte du Grand Faisceau lancé : {(galaxy ? "bras galactique" : "victoire")} dans {duration}", 0, null, UiTheme.Good);
        else ShowMessage($"ALERTE : le décompte du Grand Faisceau adverse ({Texts.PlayerName(_sim, player, _player)}) démarre : il {(galaxy ? "entre dans le bras galactique" : "gagne")} dans {duration}", 0, null, UiTheme.Warning);
    }

    private void HandleGreatBeamEvent(SimEvent ev)
    {
        bool mine = ev.B == _player;
        if (!mine && !_sim.AreEnemies(_player, ev.B)) return;
        string nation = Texts.PlayerName(_sim, ev.B, _player);
        string duration = SystemsInfo.Duration(_sim.Content.GreatBeamCountdownTicks);
        switch (ev.Type)
        {
            case SimEventType.GreatBeamStarted:
                if (mine) ShowMessage("Chantier du Grand Faisceau ouvert dans le disque de captage : vos Essaims le bâtissent", 0);
                else PetalAlert(ev, $"ALERTE : l'adversaire ({nation}) bâtit son Grand Faisceau dans le système solaire. Clic ou Origine : y aller");
                break;
            case SimEventType.GreatBeamCountdownStarted:
                // Ours: the countdown banner, shown from this tick on, is the one message (no toast repeating it).
                if (mine) break;
                if (_sim.GreatBeamWaiting(ev.B))
                    PetalAlert(ev, $"ALERTE : Grand Faisceau adverse ({nation}) achevé, son décompte démarre dans {SystemsInfo.Clock(_sim.GreatBeamWaitLeft(ev.B))} au plus. Clic ou Origine : y aller");
                else PetalAlert(ev, $"ALERTE : le Grand Faisceau de l'adversaire ({nation}) est achevé, il {(_sim.GreatBeamOpensGalaxy ? "entre dans le bras galactique" : "gagne")} dans {duration}. Clic ou Origine : y aller");
                break;
            case SimEventType.GreatBeamCancelled:
                ShowMessage(mine ? "Grand Faisceau détruit : son décompte est perdu" : $"Grand Faisceau adverse ({nation}) détruit", 0, null, mine ? UiTheme.Warning : UiTheme.Good);
                break;
        }
    }
}
