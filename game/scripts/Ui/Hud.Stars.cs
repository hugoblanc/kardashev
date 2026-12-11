using System.Linq;
using Godot;
using Kardashev.Sim;
using Kardashev.Sim.Content;

namespace Kardashev.Client.Ui;

/// <summary>
/// The stars of the galaxy in the HUD (lot 5b of plan-technique-age4.md): the "Étoiles tenues : n / seuil" box of the
/// galaxy's top bar, with the Kardashev index and the galaxy's total in its tooltip only (design-age4-galactique.md,
/// section 3.3), and the alerts of a star of ours taken, disputed or lost, named after the galaxy like every alert from
/// another map. Read from the simulation, never fed back.
/// </summary>
public sealed partial class Hud
{
    public const string StarsTitle = "Étoiles tenues";
    /// <summary>
    /// A light green, apart from every colour of the galaxy's bar: the gold of a star read as the Flux's sunlight next to it,
    /// white as the population; the Food's green is never on this bar.
    /// </summary>
    private static readonly Color StarColour = new(0.62f, 0.98f, 0.55f);

    private Label _stars = null!;
    private Control _starsBox = null!;

    /// <summary>Holder of each star of the galaxy at the last look (team, or the simulation's NoHolder or Disputed); null before the first.</summary>
    private int[]? _starHolders;
    private int _starsReadTick = -1, _starsBoxTick = -1;

    /// <summary>The value of the stars box, "" when hidden: for the self-test.</summary>
    public string StarsText => _starsBox.Visible ? _stars.Text : "";
    public string StarsTip => _starsBox.TooltipText;

    private int Galaxy => _sim.TheatreIndex(GameContent.GalaxyTheatre);

    private void UpdateStarsBox()
    {
        // Holding a star walks every entity: once per tick, not once per frame.
        if (!_starsBox.Visible || _starsBoxTick == _sim.Tick) return;
        _starsBoxTick = _sim.Tick;
        string text = $"{_sim.StarsHeld(_player)} / {_sim.TypeIIIThreshold}";
        if (_stars.Text != text) _stars.Text = text;
    }

    /// <summary>What a star held is, how many the camp holds out of the galaxy's, and where the index stands.</summary>
    private string StarsTooltip()
    {
        int held = _sim.StarsHeld(_player), threshold = _sim.TypeIIIThreshold;
        bool team = _sim.Players.Count(p => p.Team == _sim.Players[_player].Team) > 1;
        return $"Étoiles tenues par votre {(team ? "équipe" : "camp")} : {held} sur les {_sim.GalaxyStars} étoiles du bras galactique.\n"
               + "Une étoile est tenue avec un Collecteur stellaire achevé dans son disque, sans aucun Collecteur ennemi : disputée, elle ne compte pour personne."
               + (team ? "\nUne étoile tenue par deux alliés compte une seule fois." : "") + "\n"
               + $"Indice Kardashev : {SystemsInfo.Kardashev(_sim, _player)}. {threshold} étoiles tenues donnent 3,00, le type III ; l'échelle est logarithmique, chaque étoile de plus compte peu.";
    }

    /// <summary>
    /// Every few ticks: a star of ours newly held, disputed (an enemy Collector stands in its disk) or lost (our Collectors
    /// there are gone). The first look only remembers, so that a start or a loaded save announces nothing.
    /// </summary>
    private void WatchStars()
    {
        int galaxy = Galaxy;
        if (galaxy < 0 || _sim.Tick - _starsReadTick < Simulation.TicksPerSecond / 2) return;
        _starsReadTick = _sim.Tick;
        int team = _sim.Players[_player].Team;
        var now = _sim.StarHolders(galaxy);
        var before = _starHolders;
        _starHolders = now;
        // The galaxy lost: its own message says everything there is gone, one alert per star would only stack under it.
        if (before == null || before.Length != now.Length || !_sim.Players[_player].InTheatre(galaxy)) return;
        for (int i = 0; i < now.Length; i++)
        {
            if (now[i] == before[i]) continue;
            var at = SimBridge.ToWorld(_sim.Theatres[galaxy].Stars[i].Centre);
            string? what = (before[i] == team, now[i] == team, now[i] == Simulation.Disputed) switch
            {
                (false, true, _) => $"étoile tenue, {_sim.StarsHeld(_player)} / {_sim.TypeIIIThreshold}",
                (true, false, true) => "une de nos étoiles est disputée, un Collecteur ennemi s'y est posé",
                (true, false, false) => "étoile perdue, nos Collecteurs y sont détruits",
                _ => null,
            };
            if (what == null) continue;
            bool good = now[i] == team;
            // Like every other message: the map named and the click offered only when the galaxy is not on screen.
            string text = galaxy == _input.Theatre ? Texts.Capitalized(what) : OnMap(galaxy, $"{what}.  Clic : y aller");
            ShowMessage(text, 0, () => GoTo(galaxy, at), good ? UiTheme.Good : UiTheme.Warning, key: $"etoile:{i}");
        }
    }

    /// <summary>The galaxy's housing once the content has one (lot 6a), otherwise its anchor, the only one today.</summary>
    private string GalaxyHousing()
    {
        var housing = _sim.Content.Buildings.All.FirstOrDefault(b => b.Theatre == GameContent.GalaxyTheatre && b.PopProvided > 0 && b.Key != GameContent.CitadelKey);
        return housing != null ? $"un {housing.Name}" : "une autre Citadelle";
    }
}
