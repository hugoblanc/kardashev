using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace Kardashev.Client.Watch;

/// <summary>
/// The QA notes of watched matches (Q or F8): one line per note in <see cref="NotesFile"/>, with the game time, the map,
/// the camera, the speed and what each AI was doing, a capture beside it, and the replay of the match up to that moment.
/// On Hugo's Mac: ~/Library/Application Support/Godot/app_userdata/Kardashev/qa-notes/notes.md.
/// </summary>
public static class QaNotes
{
    /// <summary>Where the notes go; a check points it at its own folder so it never writes among Hugo's notes.</summary>
    public static string Folder { get; set; } = ProjectSettings.GlobalizePath("user://qa-notes");
    public const string NotesName = "notes.md";
    public static string NotesFile => Path.Combine(Folder, NotesName);

    /// <summary>Writes the note and its capture; returns the note's line.</summary>
    public static string Write(IEnumerable<string> facts, Image? capture)
    {
        Directory.CreateDirectory(Folder);
        var now = DateTime.Now;
        string shot = $"capture-{now:yyyy-MM-dd_HH-mm-ss}.png";
        bool saved = capture != null && capture.SavePng(Path.Combine(Folder, shot)) == Error.Ok;
        bool fresh = !File.Exists(NotesFile);
        string line = $"- {now:yyyy-MM-dd HH:mm:ss} · {string.Join(" · ", facts)}{(saved ? $" · capture {shot}" : "")}";
        using (var w = File.AppendText(NotesFile))
        {
            if (fresh) w.WriteLine("# Notes QA du mode spectateur\n\nUne ligne par appui sur Q (ou F8) pendant une partie regardée. Les captures sont à côté de ce fichier.\n");
            w.WriteLine(line);
        }
        return line;
    }
}
