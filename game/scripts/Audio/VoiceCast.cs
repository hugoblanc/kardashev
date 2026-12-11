using System.Collections.Generic;

namespace Kardashev.Client.Audio;

/// <summary>
/// Who says each unit line: the characters of tools/gen-sfx.py (LINES, NATION_LINES) and the order in which it wrote
/// their takes, as recorded per file in art/audio/elevenlabs/manifest.json ("voice"). No audio is generated again: the
/// files stay as they are, this table only tells them apart, so a unit can keep one character (Hugo 11/12).
/// The selftest compares it with the manifest, file by file.
/// </summary>
public static class VoiceCast
{
    /// <summary>
    /// Characters per voice folder and family, in the script's order. French cast (voice/): each character says every
    /// line of a kind in turn, so its takes are one block (select_civil_1 to _5 the farmer, _6 to _10 the worker...).
    /// A nation's cast (voice/&lt;nation&gt;/): each line is said once, the characters alternate (take 1 the first, take 2 the second...).
    /// </summary>
    private static readonly Dictionary<string, string[]> Casts = new()
    {
        ["voice/civil"] = ["paysan_sud_ouest", "ouvriere_nord", "apprenti_marseille"],
        ["voice/soldier"] = ["sergent", "jeune_soldat", "caporale"],
        ["voice/crew"] = ["chef_de_char", "pilote_blinde"],
        ["voice/space"] = ["commandante", "pilote_spatial"],
        ["voice/usa/civil"] = ["usa_contremaitre", "usa_fermiere"],
        ["voice/usa/soldier"] = ["usa_sergent", "usa_soldate"],
        ["voice/usa/crew"] = ["usa_chef_de_char", "usa_pilote_blinde"],
        ["voice/usa/space"] = ["usa_capitaine", "usa_pilote_spatial"],
        ["voice/china/civil"] = ["china_gongtou", "china_nongfu"],
        ["voice/china/soldier"] = ["china_banzhang", "china_xinbing"],
        ["voice/china/crew"] = ["china_chezhang", "china_jiashiyuan"],
        ["voice/china/space"] = ["china_jianzhang", "china_feixingyuan"],
    };

    /// <summary>The characters of a family in a voice folder ("voice", "voice/usa"), in the script's order; empty for the announcers.</summary>
    public static string[] Cast(string folder, string family) => Casts.GetValueOrDefault($"{folder}/{family}") ?? [];

    /// <summary>True for a unit line of a family of the table (not an announcer's): such a file must have a character.</summary>
    public static bool IsUnitLine(string path)
    {
        int slash = path.LastIndexOf('/');
        if (slash < 0) return false;
        string stem = path[(slash + 1)..];
        int first = stem.IndexOf('_'), last = stem.LastIndexOf('_');
        return first >= 0 && last > first && Cast(path[..slash], stem[(first + 1)..last]).Length > 0;
    }

    /// <summary>
    /// The character of a take: <paramref name="path"/> is the file under the audio root ("voice/select_civil_7.ogg",
    /// "voice/usa/move_crew_2.ogg"), <paramref name="takes"/> the number of takes of its cue in that folder.
    /// Null for an announcer's line or a file outside the table.
    /// </summary>
    public static string? SpeakerOf(string path, int takes)
    {
        int slash = path.LastIndexOf('/');
        if (slash < 0 || !path.EndsWith(".ogg")) return null;
        string folder = path[..slash], stem = path[(slash + 1)..^4];
        int last = stem.LastIndexOf('_'), first = stem.IndexOf('_');
        if (first < 0 || last <= first || !int.TryParse(stem[(last + 1)..], out int take) || take < 1 || take > takes) return null;
        var cast = Cast(folder, stem[(first + 1)..last]);
        if (cast.Length == 0) return null;
        if (folder != "voice") return cast[(take - 1) % cast.Length];
        if (takes % cast.Length != 0) return null;
        return cast[(take - 1) / (takes / cast.Length)];
    }
}
