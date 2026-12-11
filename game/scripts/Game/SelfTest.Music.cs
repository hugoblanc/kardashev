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
              $"audio : la musique passe de la piste calme à la tendue au combat et revient au calme après {MusicPlayer.CalmAfterSeconds:0} s de répit, sans osciller entre les deux seuils (calme {calm}, combat {tense}, tient à 0,3 {held}, tient {stillTense}, retour {back})");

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
            var own = AudioCatalog.Streams(c, n);
            return own.Length < 3 || own.Length > 5 || own.Intersect(AudioCatalog.Streams(c)).Any();
        }).Select(c => $"{n}/{c.Name}")).ToList();
        bool fallback = cues.All(c => AudioCatalog.Streams(c, "atlantide") == AudioCatalog.Streams(c));
        Check(bad.Count == 0 && fallback,
              $"audio : {OwnVoices.Length} nations ont leurs propres voix, 3 à 5 par réplique ({cues.Count} répliques), une autre nation garde les voix françaises{(bad.Count > 0 ? ", manquent : " + string.Join(", ", bad.Take(6)) : "")}{(fallback ? "" : ", repli absent")}");

        // The match spoke with the local player's nation; a line asked for China plays a Chinese file.
        string? nation = _match.Sound.Nation;
        bool match = audio.LastVoice is { } last && last.Nation == nation && AudioCatalog.Streams(AudioCatalog.Get(last.Cue)!, nation).Contains(last.Stream);
        bool china = audio.Play("select_soldier", "china") && audio.LastVoice is { } spoken
            && AudioCatalog.Streams(AudioCatalog.Get("select_soldier")!, "china").Contains(spoken.Stream);
        Check(match && china, $"audio : la voix suit la nation du joueur ({nation ?? "aucune"}, dernière réplique {audio.LastVoice?.Cue}), une réplique pour la Chine joue un fichier chinois (partie {match}, Chine {china})");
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
        bool none = new EarthAmbience().Update(null, 0, 0, "Archipelago", 0.1f) == "beach" && EarthAmbience.ForMapType("Lakes") == "lakes";
        Check(west && hold && after == "jungle" && none,
              $"audio : l'ambiance suit le biome dominant sous la caméra après {EarthAmbience.HoldSeconds:0} s, et le type de carte sans biome (ouest {west}, tient {hold}, est {after}, repli {none})");
    }
}
