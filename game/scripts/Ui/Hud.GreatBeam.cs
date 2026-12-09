using System.Collections.Generic;
using System.Linq;
using Godot;
using Kardashev.Sim;

namespace Kardashev.Client.Ui;

/// <summary>
/// The Grand Faisceau in the HUD (plan-technique-age3.md, lot 6c), on the model of the First Petal (Hud.Petal.cs): a
/// banner per running countdown, ours in the accent colour and an enemy's in red, which says when the countdown waits
/// (a map lost, a strike) and what resumes it; an alert at each step of an enemy's, from its site on, as Age of Empires
/// announces a Wonder; a message when a countdown stops or starts again.
/// </summary>
public sealed partial class Hud
{
    private readonly Dictionary<int, (PanelContainer Panel, Label Text, ProgressBar Bar)> _beamBanners = new();
    /// <summary>Countdowns seen suspended at the last frame, to tell the player when one stops or resumes.</summary>
    private readonly HashSet<int> _beamsSuspended = new();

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
            if (!active) { _beamsSuspended.Remove(p.Index); continue; }
            bool suspended = _sim.GreatBeamSuspended(p.Index);
            c.Text.Text = BeamBannerText(p.Index, suspended);
            c.Bar.Value = _sim.GreatBeamProgressPercent(p.Index);
            c.Bar.Modulate = suspended ? new Color(1, 1, 1, 0.45f) : Colors.White;
            if (suspended == _beamsSuspended.Contains(p.Index)) continue;
            if (suspended) _beamsSuspended.Add(p.Index); else _beamsSuspended.Remove(p.Index);
            AnnounceBeamPause(p.Index, suspended);
        }
    }

    private string BeamBannerText(int player, bool suspended)
    {
        string remaining = SystemsInfo.Clock(_sim.GreatBeamTicksRemaining(player));
        string nation = Texts.Nation(_sim.Players[player].Nation);
        bool mine = player == _player;
        if (!suspended)
            return mine ? $"Grand Faisceau achevé : la sonde part dans {remaining}, victoire. Défendez-le et tenez vos trois cartes !"
                : $"ALERTE : le Grand Faisceau de l'adversaire ({nation}) l'emporte dans {remaining}. Détruisez-le, ou prenez-lui une carte !";
        string lost = LostMaps(player);
        if (mine)
            return lost.Length > 0 ? $"Grand Faisceau : décompte arrêté à {remaining}. Reprenez {lost} pour qu'il reparte."
                : $"Grand Faisceau en grève : décompte arrêté à {remaining}.";
        return $"Grand Faisceau de l'adversaire ({nation}) : décompte arrêté à {remaining}" + (lost.Length > 0 ? $" tant qu'il n'a pas repris {lost}." : " (grève).");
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
            + $"Sur votre emplacement de l'anneau de captage, face à l'adversaire.\n{path}.\n"
            + $"Décompte : {SystemsInfo.Duration(c.GreatBeamCountdownTicks)}, arrêté tant que vous ne tenez pas toutes vos cartes ; détruit, tout est perdu.";
    }

    private void AnnounceBeamPause(int player, bool suspended)
    {
        bool mine = player == _player;
        string nation = Texts.Nation(_sim.Players[player].Nation);
        if (mine) ShowMessage(suspended ? "Décompte du Grand Faisceau arrêté : il faut tenir toutes vos cartes" : "Décompte du Grand Faisceau reparti", 0, null,
            suspended ? UiTheme.Warning : UiTheme.Good);
        else ShowMessage(suspended ? $"Décompte du Grand Faisceau adverse ({nation}) arrêté" : $"ALERTE : le décompte du Grand Faisceau adverse ({nation}) repart", 0, null,
            suspended ? UiTheme.Good : UiTheme.Warning);
    }

    private void HandleGreatBeamEvent(SimEvent ev)
    {
        bool mine = ev.B == _player;
        if (!mine && !_sim.AreEnemies(_player, ev.B)) return;
        string nation = Texts.Nation(_sim.Players[ev.B].Nation);
        string duration = SystemsInfo.Duration(_sim.Content.GreatBeamCountdownTicks);
        switch (ev.Type)
        {
            case SimEventType.GreatBeamStarted:
                if (mine) ShowMessage("Chantier du Grand Faisceau ouvert sur l'anneau de captage : vos Essaims le bâtissent", 0);
                else PetalAlert(ev, $"ALERTE : l'adversaire ({nation}) bâtit son Grand Faisceau dans le système solaire. Clic ou Origine : y aller");
                break;
            case SimEventType.GreatBeamCountdownStarted:
                // Ours: the countdown banner, shown from this tick on, is the one message (no toast repeating it).
                if (!mine) PetalAlert(ev, $"ALERTE : le Grand Faisceau de l'adversaire ({nation}) est achevé, il gagne dans {duration}. Clic ou Origine : y aller");
                break;
            case SimEventType.GreatBeamCancelled:
                ShowMessage(mine ? "Grand Faisceau détruit : son décompte est perdu" : $"Grand Faisceau adverse ({nation}) détruit", 0, null, mine ? UiTheme.Warning : UiTheme.Good);
                break;
        }
    }
}
