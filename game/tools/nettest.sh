#!/bin/sh
# Test réseau de bout en bout sur cette machine : deux jeux Godot, un hôte et un invité reliés en TCP par localhost.
# Une IA joue chaque joueur, la partie s'arrête au même tick des deux côtés et chacun compare son état final.
# L'invité coupe sa connexion en cours de partie et doit se reconnecter tout seul (0 pour ne pas couper).
#
#   game/tools/nettest.sh [DOSSIER] [SECONDES_DE_JEU] [COUPURE_A_S]
#   game/tools/nettest.sh /tmp/nettest 120 40
#   HOST_ARGS="--net-bots 1 --seed 4" game/tools/nettest.sh   # réglages de plus pour l'hôte
#   NETTEST_WINDOWS=1 game/tools/nettest.sh                     # avec fenêtres (derrière les autres) et captures
#   GODOT_BIN=CHEMIN game/tools/nettest.sh                      # un autre binaire Godot, toujours lancé par tools/godot.sh
#
# Code de sortie 0 si les deux verdicts sont OK. Journaux et verdicts dans DOSSIER (et captures avec NETTEST_WINDOWS=1).
# Ne tue que ses deux processus, jamais les autres Godot de la machine.
set -u
DIR=${1:-/tmp/nettest}
GAME_SECONDS=${2:-120}
DROP_AT=${3:-40}
GODOT=$(cd "$(dirname "$0")/../.." && pwd)/tools/godot.sh
# Sans fenêtre par défaut : le réseau ne dépend pas de l'image.
DISPLAY_ARGS="--headless"
[ "${NETTEST_WINDOWS:-}" = 1 ] && DISPLAY_ARGS=""
PORT=$((47850 + $$ % 100))
LIMIT=$((GAME_SECONDS + 240))

cd "$(dirname "$0")/../.." || exit 2
mkdir -p "$DIR"
rm -f "$DIR"/nettest-*.txt "$DIR"/nettest-*.png

DROP_ARGS=""
[ "$DROP_AT" != "0" ] && DROP_ARGS="--nettest-drop-at $DROP_AT"

"$GODOT" $DISPLAY_ARGS --path game --resolution 1280x720 --host "$PORT" --name Hote --nettest "$DIR" --nettest-seconds "$GAME_SECONDS" --fast 4 ${HOST_ARGS:-} \
    > "$DIR/hote.log" 2>&1 &
HOST_PID=$!
sleep 4
# shellcheck disable=SC2086
"$GODOT" $DISPLAY_ARGS --path game --resolution 1280x720 --join "127.0.0.1:$PORT" --name Invite --nettest "$DIR" $DROP_ARGS --fast 4 \
    > "$DIR/invite.log" 2>&1 &
GUEST_PID=$!

# Garde-fou : au-delà du temps prévu, on arrête nos deux processus (et eux seuls).
( sleep "$LIMIT"; kill "$HOST_PID" "$GUEST_PID" 2>/dev/null ) > /dev/null 2>&1 &
WATCHDOG=$!

wait "$HOST_PID"; HOST_CODE=$?
wait "$GUEST_PID"; GUEST_CODE=$?
pkill -P "$WATCHDOG" 2>/dev/null
wait "$WATCHDOG" 2>/dev/null

grep -h "nettest\]" "$DIR/hote.log" "$DIR/invite.log"
cat "$DIR"/nettest-*.txt 2>/dev/null
if [ "$HOST_CODE" = 0 ] && [ "$GUEST_CODE" = 0 ]; then
    echo "NETTEST : les deux machines sont d'accord"
    exit 0
fi
echo "NETTEST : échec (hôte $HOST_CODE, invité $GUEST_CODE), voir $DIR/hote.log et $DIR/invite.log"
exit 1
