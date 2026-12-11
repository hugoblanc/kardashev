#!/bin/zsh
# Double-clic dans le Finder : regarde deux IA Normal jouer une partie jusqu'à l'âge 3, accélérée, sans brouillard.
# Pendant la partie : + et - changent la vitesse, les onglets à gauche (ou F6) changent de carte.
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 KARDASHEV_FOREGROUND=1
dotnet build game/Game.csproj -v q -nologo || { echo "La compilation a échoué."; read; exit 1; }
exec /Applications/Godot_mono.app/Contents/MacOS/Godot --path game --autoplay --level normal --max-age 3 --fast 8 --reveal --seed $RANDOM
