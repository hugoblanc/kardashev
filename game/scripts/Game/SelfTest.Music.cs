using System.Linq;
using Godot;
using Kardashev.Client.Audio;

namespace Kardashev.Client.Game;

/// <summary>
/// Sound checks of the second pass: the music's two moods per age and its silences, the voices of each nation, and the
/// Earth's ambience by biome. The music is driven by <see cref="MusicPlayer.Tick"/> inside one frame, so minutes of
/// play take no time and the match's own intensity cannot interfere.
/// </summary>
public sealed partial class SelfTest
{
    private static readonly string[] OwnVoices = ["usa", "china"];

    private void MusicMoodChecks(AudioManager audio)
    {
        var music = audio.Music;
        var lengths = Enumerable.Range(1, MusicPlayer.Ages).SelectMany(a => new[] { MusicPlayer.Track(a, false), MusicPlayer.Track(a, true) })
            .Select(t => (t, AudioCatalog.Load($"{AudioCatalog.Root}/music/{t}.ogg")?.GetLength() ?? 0)).ToList();
        var off = lengths.Where(l => l.Item2 < 120 || l.Item2 > 190).Select(l => $"{l.t} {l.Item2:0} s").ToList();
        Check(off.Count == 0, $"audio : {lengths.Count} musiques de partie, une calme et une tendue par âge, de 2 à 3 min{(off.Count > 0 ? ", hors bornes : " + string.Join(", ", off) : "")}");

        void Run(float intensity, float seconds)
        {
            music.SetIntensity(intensity);
            for (float t = 0; t < seconds; t += 0.25f) music.Tick(0.25);
        }
        music.PlayMatch(2);
        Run(0, 1);
        bool calm = music.CurrentTrack == "age2_calm" && !music.Tense;
        Run(1, 2);
        bool tense = music.CurrentTrack == "age2_tense";
        Run(0.3f, 60);
        bool held = music.Tense;
        Run(0, 12);
        bool stillTense = music.Tense;
        Run(0, 15);
        bool back = !music.Tense && music.CurrentTrack == "age2_calm";
        Check(calm && tense && held && stillTense && back,
              $"audio : la musique passe de la piste calme à la tendue au combat , reste tendue entre les deux seuils et revient au calme après {MusicPlayer.CalmAfterSeconds:0} s de répit (calme {calm}, combat {tense}, tient à 0,3 {held}, tient {stillTense}, retour {back})");

        for (int i = 0; i < 1200 && !music.Resting; i++) music.Tick(0.25);
        bool resting = music.Resting && music.CurrentTrack == null;
        Run(1, 2);
        bool fight = !music.Resting && music.CurrentTrack == "age2_tense";
        music.SetAge(3);
        music.Tick(0.1);
        bool age = music.CurrentTrack == "age3_tense";
        Check(resting && fight && age, $"audio : silence après une piste calme, un combat relance la piste tendue, l'âge suivant change de piste (silence {resting}, combat {fight}, âge {age})");
        music.Stop();
    }

    private void NationVoiceChecks(AudioManager audio)
    {
        var cues = AudioCatalog.All.Where(c => c.Bus == AudioBus.Voices).ToList();
        var bad = OwnVoices.SelectMany(n => cues.Where(c =>
        {
            var own = AudioCatalog.NationStreams(c, n);
            return own.Length < 3 || own.Length > 5 || own.Intersect(AudioCatalog.Streams(c)).Any();
        }).Select(c => $"{n}/{c.Name}")).ToList();
        bool fallback = cues.All(c => AudioCatalog.NationStreams(c, "atlantide") == AudioCatalog.Streams(c));
        Check(bad.Count == 0 && fallback,
              $"audio : {OwnVoices.Length} nations ont leurs propres voix, 3 à 5 par réplique ({cues.Count} répliques), une autre nation garde les voix françaises{(bad.Count > 0 ? ", manquent : " + string.Join(", ", bad.Take(6)) : "")}{(fallback ? "" : ", repli absent")}");

        // By default (Hugo 11/12) every nation speaks French: the match's last line is a French file, whether the
        // player's nation has its own voices or not (a nation without falls back on them). With the setting on, a line
        // for China plays a Chinese file.
        string? nation = _match.Sound.Nation;
        bool off = !AudioSettings.NationVoices;
        bool french = nation != null && audio.LastVoice is { } last && last.Nation == nation
            && AudioCatalog.Streams(AudioCatalog.Get(last.Cue)!).Contains(last.Stream);
        bool chinaOff = audio.Play("select_soldier", "china") && audio.LastVoice is { } fr
            && AudioCatalog.Streams(AudioCatalog.Get("select_soldier")!).Contains(fr.Stream);
        AudioSettings.NationVoices = true;
        // Another cue: select_soldier, just played, waits out its minimum interval.
        bool chinaOn = audio.Play("move_soldier", "china") && audio.LastVoice is { } zh
            && AudioCatalog.NationStreams(AudioCatalog.Get("move_soldier")!, "china").Contains(zh.Stream)
            && !AudioCatalog.Streams(AudioCatalog.Get("move_soldier")!).Contains(zh.Stream);
        AudioSettings.NationVoices = false;
        Check(off && french && chinaOff && chinaOn,
              $"audio : par défaut aucune voix étrangère, toutes les nations parlent français ({nation ?? "aucune"}, dernière réplique {audio.LastVoice?.Cue} : {french}, Chine {chinaOff}) ; le réglage « voix dans la langue de la nation » fait parler la Chine en mandarin ({chinaOn})");
    }

    private void BiomeAmbienceChecks()
    {
        var missing = EarthAmbience.Biomes.Where(b => AudioCatalog.Ambience(b).Length < 2).ToList();
        Check(missing.Count == 0, $"audio : une ambiance en boucle par biome ({EarthAmbience.Biomes.Length}){(missing.Count > 0 ? ", manquent : " + string.Join(", ", missing) : "")}");

        // A map whose west is desert and east is jungle: the camera's side decides, after the hold.
        string? Split(int x, int y) => x < 50 ? "Desert" : "Jungle";
        var earth = new EarthAmbience();
        bool west = earth.Update(Split, 20, 20, "Continent", 0.1f) == "desert";
        bool hold = earth.Update(Split, 80, 20, "Continent", 0.1f) == "desert";
        string after = "";
        for (int i = 0; i < 25; i++) after = earth.Update(Split, 80, 20, "Continent", 0.1f);
        bool none = new EarthAmbience().Update(null, 0, 0, "Archipelago", 0.1f) == "beach" && EarthAmbience.ForMapType("Lakes") == "lakes"
            && new EarthAmbience().Update((_, _) => "Temperate", 0, 0, "Lakes", 0.1f) == "lakes"
            && new EarthAmbience().Update((_, _) => "Temperate", 0, 0, "Pangaea", 0.1f) == "temperate";
        Check(west && hold && after == "jungle" && none,
              $"audio : l'ambiance suit le biome dominant sous la caméra après {EarthAmbience.HoldSeconds:0} s, et le type de carte sans biome (ouest {west}, tient {hold}, est {after}, repli {none})");
    }
}
