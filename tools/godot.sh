#!/bin/sh
# Lance Godot pour un agent ou un script sans jamais prendre le focus clavier d'Hugo ni passer au premier plan.
# Usage : tools/godot.sh [arguments de Godot]          (mêmes arguments que le binaire Godot)
#   --headless parmi les arguments : aucune fenêtre (tout sauf l'image, voir CLAUDE.md).
#   Sinon, sur macOS : la fenêtre s'ouvre derrière les autres et l'application n'est jamais activée, grâce à
#   tools/nofocus/nofocus.m chargé dans Godot (compilé à la première utilisation dans ~/Library/Caches/kardashev-nofocus).
#   GODOT_BIN : un autre binaire (l'application exportée) ; KARDASHEV_FOREGROUND=1 : lancement normal, au premier plan.
# Aucun replay n'est écrit parmi les vraies parties d'Hugo (KARDASHEV_NO_REPLAY).
# tools/lock.sh godot remplace le binaire Godot par ce script : passer par le verrou suffit.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BIN="${GODOT_BIN:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" KARDASHEV_NO_REPLAY=1
CFLAGS="-dynamiclib -arch arm64 -arch x86_64 -fobjc-arc -framework AppKit -Wall -Wextra"

# Prints the path of the compiled library, built again when its source or its flags change.
nofocus_lib() {
    SRC="$ROOT/tools/nofocus/nofocus.m"
    DIR="$HOME/Library/Caches/kardashev-nofocus"
    KEY="$( { cat "$SRC" && echo "$CFLAGS"; } | shasum -a 256 | cut -c1-16)"
    [ -n "$KEY" ] || return 1
    LIB="$DIR/nofocus-$KEY.dylib"
    [ -f "$LIB" ] && { echo "$LIB"; return 0; }
    mkdir -p "$DIR" && chmod 700 "$DIR" || return 1
    SDK="$(xcrun --sdk macosx --show-sdk-path)" || return 1
    # Built aside then moved: two launches at once never load a half-written library.
    # shellcheck disable=SC2086
    if xcrun clang -isysroot "$SDK" $CFLAGS -o "$LIB.$$" "$SRC" >&2 && mv -f "$LIB.$$" "$LIB"; then echo "$LIB"; return 0; fi
    rm -f "$LIB.$$"
    return 1
}

# A hardened binary without com.apple.security.cs.allow-dyld-environment-variables ignores the library, silently.
accepts_injection() {
    codesign -d --verbose=1 "$BIN" 2>&1 | grep -q 'flags=.*runtime' || return 0
    codesign -d --entitlements - --xml "$BIN" 2>/dev/null | grep -q 'allow-dyld-environment-variables</key><true/>'
}

refuse() {
    echo "tools/godot.sh : $1, Godot n'est pas lancé (il prendrait le focus) ; --headless ou KARDASHEV_FOREGROUND=1 pour passer outre" >&2
    exit 2
}

HEADLESS=0
for a in "$@"; do [ "$a" = --headless ] && HEADLESS=1; done
if [ "$HEADLESS" = 0 ] && [ "${KARDASHEV_FOREGROUND:-}" != 1 ] && [ "$(uname)" = Darwin ]; then
    accepts_injection || refuse "$BIN refuse les bibliothèques injectées (runtime renforcé)"
    LIB="$(nofocus_lib)" || refuse "impossible de compiler tools/nofocus/nofocus.m"
    export DYLD_INSERT_LIBRARIES="$LIB"
fi
exec "$BIN" "$@"
