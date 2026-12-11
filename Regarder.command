#!/bin/zsh
# Double-clic dans le Finder : regarde deux IA Normal jouer une partie entière jusqu'à l'âge 3 (mode spectateur).
# L'action passe à x1, les temps morts sont accélérés (x16 puis x32), chaque moment clé s'arrête sur une carte qui l'explique.
# En partie : Espace reprend, + et - vitesse de lecture, L temps morts accélérés ou non, N moment suivant, R caméra auto,
# E explications, I intentions des IA, B note QA (~/Library/Application Support/Godot/app_userdata/Kardashev/qa-notes/notes.md).
# Un chapitre précis (Orbite, Système solaire...) : menu « Regarder une partie », ou --scenario orbite ci-dessous.
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 KARDASHEV_FOREGROUND=1
dotnet build game/Game.csproj -v q -nologo || { echo "La compilation a échoué."; read; exit 1; }
exec /Applications/Godot_mono.app/Contents/MacOS/Godot --path game --watch --level normal --max-age 3 --seed $RANDOM
