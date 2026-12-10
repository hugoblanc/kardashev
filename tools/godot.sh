#!/bin/sh
# Lance Godot pour un agent ou un script sans jamais prendre le focus clavier d'Hugo ni passer au premier plan.
# Usage : tools/godot.sh [arguments de Godot]          (même arguments que le binaire Godot)
#   --headless parmi les arguments : aucune fenêtre (tout sauf les captures, voir CLAUDE.md).
#   Sinon, sur macOS : la fenêtre s'ouvre derrière les autres et l'application n'est jamais activée, grâce à
#   tools/nofocus/nofocus.m chargé dans Godot (compilé à la première utilisation dans ~/Library/Caches/kardashev-nofocus).
#   KARDASHEV_FOREGROUND=1 : lancement normal, au premier plan.
# tools/lock.sh godot remplace le binaire Godot par ce script : passer par le verrou suffit.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BIN="${GODOT_BIN:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"

# Prints the path of the compiled library, built again when its source changes.
nofocus_lib() {
    SRC="$ROOT/tools/nofocus/nofocus.m"
    DIR="$HOME/Library/Caches/kardashev-nofocus"
    LIB="$DIR/nofocus-$(shasum -a 256 "$SRC" | cut -c1-16).dylib"
    [ -f "$LIB" ] && { echo "$LIB"; return 0; }
    mkdir -p "$DIR" && chmod 700 "$DIR" || return 1
    SDK="$(xcrun --sdk macosx --show-sdk-path)" || return 1
    # Built aside then moved: two launches at once never load a half-written library.
    xcrun clang -isysroot "$SDK" -dynamiclib -arch arm64 -arch x86_64 -fobjc-arc -framework AppKit -Wall -Wextra -Werror \
        -o "$LIB.$$" "$SRC" >&2 && mv -f "$LIB.$$" "$LIB" && echo "$LIB"
}

HEADLESS=0
for a in "$@"; do [ "$a" = --headless ] && HEADLESS=1; done
if [ "$HEADLESS" = 0 ] && [ "${KARDASHEV_FOREGROUND:-}" != 1 ] && [ "$(uname)" = Darwin ]; then
    LIB="$(nofocus_lib)" || { echo "tools/godot.sh : impossible de compiler tools/nofocus/nofocus.m, Godot n'est pas lancé (il prendrait le focus) ; --headless ou KARDASHEV_FOREGROUND=1 pour passer outre" >&2; exit 2; }
    export DYLD_INSERT_LIBRARIES="$LIB"
fi
exec "$BIN" "$@"
