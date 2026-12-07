#!/bin/zsh
# Double-clic dans le Finder : compile et lance Kardashev.
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build game/Game.csproj -v q -nologo || { echo "La compilation a échoué."; read; exit 1; }
exec /Applications/Godot_mono.app/Contents/MacOS/Godot --path game
