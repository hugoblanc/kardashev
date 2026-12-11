using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace Kardashev.Client.Watch;

/// <summary>
/// The QA notes of watched matches (B or F8): one line per note in <see cref="NotesFile"/>, with the game time, the map,
/// the camera, the speed and what each AI was doing, a capture beside it, and the replay of the match up to that moment.
/// On Hugo's Mac: ~/Library/Application Support/Godot/app_userdata/Kardashev/qa-notes/notes.md.
/// </summary>
public static class QaNotes
{
    /// <summary>Where the notes go; a check points it at its own folder so it never writes among Hugo's notes.</summary>
    public static string Folder { get; set; } = ProjectSettings.GlobalizePath("user://qa-notes");
    public const string NotesName = "notes.md";
    public static string NotesFile => Path.Combine(Folder, NotesName);

    /// <summary>
    /// Writes the note, its capture and a copy of <paramref name="replay"/> (the replay of the match so far, which the
    /// next watched match would overwrite); returns the note's line.
    /// </summary>
    public static string Write(IEnumerable<string> facts, Image? capture, string? replay)
    {
        Directory.CreateDirectory(Folder);
        var now = DateTime.Now;
        string stamp = $"{now:yyyy-MM-dd_HH-mm-ss-fff}";
        string shot = $"capture-{stamp}.png", copy = $"replay-{stamp}.kdsave";
        bool saved = capture != null && capture.SavePng(Path.Combine(Folder, shot)) == Error.Ok;
        bool copied = false;
        if (replay != null && File.Exists(replay))
        {
            File.Copy(replay, Path.Combine(Folder, copy), overwrite: true);
            copied = true;
        }
        bool fresh = !File.Exists(NotesFile);
        string line = $"- {now:yyyy-MM-dd HH:mm:ss} · {string.Join(" · ", facts)}{(saved ? $" · capture {shot}" : "")}{(copied ? $" · replay {copy}" : "")}";
        using (var w = File.AppendText(NotesFile))
        {
            if (fresh) w.WriteLine("# Notes QA du mode spectateur\n\nUne ligne par appui sur B (ou F8) pendant une partie regardée. Les captures et les replays sont à côté de ce fichier ; un replay se rouvre avec --load FICHIER.\n");
            w.WriteLine(line);
        }
        return line;
    }
}
