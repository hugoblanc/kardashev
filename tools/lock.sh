#!/bin/sh
# Verrou machine partagé par tous les worktrees, avec un nombre de places par nom :
#   tests : 1 place (un dotnet test occupe déjà ~7 cœurs ; deux en même temps finissent chacun deux fois plus tard)
#   godot : 4 places (un selftest suit l'horloge, pas le processeur : 4 en parallèle + un dotnet test passent 310/310
#           sans ralentir, mesuré le 09/12/2026 ; au-delà, on attend)
# Usage : tools/lock.sh <godot|tests> <commande> [arguments...]   (LOCK_SLOTS=N pour changer le nombre de places)
# Avec godot, un binaire Godot en premier argument est remplacé par tools/godot.sh (jamais de focus volé).
# Attend une place, lance la commande, libère la place à la sortie (même sur Ctrl+C ou kill).
# Une place dont le processus est mort est reprise automatiquement : ne jamais la supprimer à la main, ne jamais pkill un Godot.
NAME="${1:?nom du verrou : godot ou tests}"
shift
case "$NAME" in godot) DEFAULT=6 ;; *) DEFAULT=2 ;; esac
SLOTS="${LOCK_SLOTS:-$DEFAULT}"
BASE=/tmp/kardashev-locks
mkdir -p "$BASE"
SHOWN=0
DIR=""
while [ -z "$DIR" ]; do
    i=1
    while [ "$i" -le "$SLOTS" ]; do
        D="$BASE/$NAME.$i"
        if mkdir "$D" 2>/dev/null; then DIR="$D"; break; fi
        HOLDER="$(cat "$D/pid" 2>/dev/null)"
        if [ -n "$HOLDER" ] && ! kill -0 "$HOLDER" 2>/dev/null; then
            # mv is atomic: of two waiters that saw the same dead holder, only one moves the place away.
            # If the place moved away is no longer the dead one (taken back meanwhile), put it back.
            if mv "$D" "$D.dead.$$" 2>/dev/null; then
                if [ "$(cat "$D.dead.$$/pid" 2>/dev/null)" = "$HOLDER" ]; then rm -rf "$D.dead.$$"; else mv "$D.dead.$$" "$D"; fi
            fi
            continue
        fi
        i=$((i + 1))
    done
    [ -n "$DIR" ] && break
    if [ "$SHOWN" = 0 ]; then
        echo "verrou $NAME : $SLOTS place(s) prise(s), en attente ($(cat "$BASE/$NAME".*/who 2>/dev/null | tr '\n' ';'))" >&2
        SHOWN=1
    fi
    sleep 2
done
echo $$ >"$DIR/pid"
echo "pid $$, $(pwd), depuis $(date +%H:%M:%S)" >"$DIR/who"
trap '[ "$(cat "$DIR/pid" 2>/dev/null)" = $$ ] && rm -rf "$DIR"' EXIT
trap 'exit 130' INT TERM
# Un jeu lancé par un agent n'écrit pas de replay dans user://replays, le dossier des vraies parties d'Hugo.
export KARDASHEV_NO_REPLAY=1
# Godot passe par tools/godot.sh, qui ne prend jamais le focus d'Hugo : le binaire Godot est remplacé où qu'il soit
# dans la commande (derrière perl ou caffeinate aussi), et les scripts qui lisent $GODOT (game/tools/*.sh) le reçoivent.
if [ "$NAME" = godot ]; then
    GODOT="$(cd "$(dirname "$0")" && pwd)/godot.sh"
    export GODOT
    for a in "$@"; do
        shift
        if [ "$(basename -- "$a")" = Godot ] && [ -f "$a" ] && [ -x "$a" ]; then export GODOT_BIN="$a"; set -- "$@" "$GODOT"; else set -- "$@" "$a"; fi
    done
fi
"$@"
