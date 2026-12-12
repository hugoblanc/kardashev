#!/bin/sh
# Test réseau de bout en bout sur cette machine : un hôte et 1 à 3 invités Godot reliés en TCP par localhost.
# Une IA joue chaque joueur, la partie s'arrête au même tick partout et chacun compare son état final.
# Le premier invité coupe sa connexion en cours de partie et doit se reconnecter tout seul (0 pour ne pas couper).
#
#   game/tools/nettest.sh [DOSSIER] [SECONDES_DE_JEU] [COUPURE_A_S]
#   game/tools/nettest.sh /tmp/nettest 120 40
#   HOST_ARGS="--net-bots 1 --seed 4" game/tools/nettest.sh   # réglages de plus pour l'hôte
#   NETTEST_WINDOWS=1 game/tools/nettest.sh                     # avec fenêtres (derrière les autres) et captures
#   GODOT_BIN=CHEMIN game/tools/nettest.sh                      # un autre binaire Godot, toujours lancé par tools/godot.sh
#
# En ligne (docs/serveur-en-ligne.md) : --online en premier argument. Les jeux passent par le serveur de parties en ligne
# (WebSocket) au lieu d'une connexion TCP directe : l'hôte crée sa partie (--online-host), les invités la rejoignent par
# son identifiant interne (--online-join), la coupure et la reprise passent par le serveur.
#   game/tools/nettest.sh --online /tmp/nettest-en-ligne 120 40      # lance un serveur local (src/Server) le temps du test
#   SERVER_URL=http://127.0.0.1:8080 game/tools/nettest.sh --online   # contre un serveur déjà lancé (le conteneur Docker)
#
# Quatre clients (lot 8 de plan-technique-age4.md) :
#   GUESTS=3                 nombre d'invités (1 à 3, 1 par défaut)
#   QUIT_AT=S                le dernier invité sauvegarde et ferme son jeu à S secondes de jeu, puis un nouveau jeu
#                            reprend sa place depuis sa sauvegarde (--join FICHIER), comme un joueur après un plantage
#   RESUME=S                 seconde étape : l'hôte reprend la partie sauvegardée à la fin de la première
#                            (--net-resume), de nouveaux invités la rejoignent et elle se joue encore S secondes
#   GUESTS=3 QUIT_AT=70 RESUME=60 HOST_ARGS="--max-age 4 --scenario galaxie" game/tools/nettest.sh /tmp/nettest4 120 40
#   GUEST_NATIONS="france india"  pays choisi par chaque invité dans le salon (--nation), dans l'ordre des invités ; la
#                            ligne « partie réseau » de chaque journal dit les pays reçus par tous
#
# Code de sortie 0 si tous les verdicts sont OK. Journaux et verdicts dans DOSSIER (DOSSIER/reprise pour la seconde
# étape), sauvegardes réseau dans DOSSIER/hote et DOSSIER/inviteN : jamais dans celles du joueur.
# Ne tue que ses propres processus, jamais les autres Godot de la machine.
set -u
ONLINE=0
[ "${1:-}" = --online ] && { ONLINE=1; shift; }
DIR=${1:-/tmp/nettest}
GAME_SECONDS=${2:-120}
DROP_AT=${3:-40}
GUESTS=${GUESTS:-1}
QUIT_AT=${QUIT_AT:-0}
RESUME=${RESUME:-0}
GODOT=$(cd "$(dirname "$0")/../.." && pwd)/tools/godot.sh
# Sans fenêtre par défaut : le réseau ne dépend pas de l'image.
DISPLAY_ARGS="--headless"
[ "${NETTEST_WINDOWS:-}" = 1 ] && DISPLAY_ARGS=""
# Deux plages disjointes : l'étape de reprise ne tombe jamais sur le port de la première étape d'un autre test.
PORT=$((47850 + $$ % 100))
RESUME_PORT=$((47750 + $$ % 100))

case "$GUESTS" in 1|2|3) ;; *) echo "GUESTS=$GUESTS : de 1 à 3 invités"; exit 2 ;; esac
for n in "$GAME_SECONDS" "$DROP_AT" "$QUIT_AT" "$RESUME"; do
    case "$n" in ""|*[!0-9]*) echo "« $n » : les durées sont des nombres entiers de secondes"; exit 2 ;; esac
done
if [ "$QUIT_AT" != 0 ] && { [ "$QUIT_AT" -le "$DROP_AT" ] || [ "$QUIT_AT" -ge "$GAME_SECONDS" ]; }; then
    echo "QUIT_AT=$QUIT_AT doit tomber après la coupure ($DROP_AT s) et avant la fin ($GAME_SECONDS s)"; exit 2
fi
if [ "$QUIT_AT" != 0 ] && [ "$GUESTS" -lt 2 ]; then echo "QUIT_AT demande GUESTS=2 ou plus (le premier invité fait la coupure)"; exit 2; fi

LIMIT=$((GAME_SECONDS + RESUME + 300))
cd "$(dirname "$0")/../.." || exit 2
SERVER_PID=""
if [ "$ONLINE" = 1 ] && [ -z "${SERVER_URL:-}" ]; then
    dotnet build src/Server/Server.csproj -c Release -nologo -v q > /dev/null || { echo "[nettest] serveur : build impossible"; exit 2; }
    mkdir -p "$DIR"
    # Port 0: the system picks a free one, read back from the server's log, so two runs never share a server.
    dotnet src/Server/bin/Release/net10.0/Kardashev.Server.dll --urls "http://127.0.0.1:0" > "$DIR/serveur-en-ligne.log" 2>&1 &
    SERVER_PID=$!
    trap 'kill "$SERVER_PID" 2>/dev/null' EXIT
    tries=0
    until SERVER_URL=$(grep -o 'http://127\.0\.0\.1:[0-9]*' "$DIR/serveur-en-ligne.log" 2>/dev/null | head -1) && [ -n "$SERVER_URL" ] \
        && curl -fs "$SERVER_URL/health" > /dev/null 2>&1; do
        tries=$((tries + 1))
        if [ "$tries" -gt 100 ] || ! kill -0 "$SERVER_PID" 2>/dev/null; then echo "[nettest] serveur local muet"; exit 2; fi
        sleep 0.2
    done
    echo "[nettest] serveur local $SERVER_URL (pid $SERVER_PID)"
fi
[ "$ONLINE" = 1 ] && echo "[nettest] en ligne par $SERVER_URL"

mkdir -p "$DIR"
# Chemin absolu : le jeu lancé avec --path game résout les chemins relatifs depuis game/.
DIR=$(cd "$DIR" && pwd)
# Seulement ses propres fichiers : DOSSIER peut être partagé (/tmp).
rm -f "$DIR"/nettest-*.txt "$DIR"/nettest-*.png "$DIR"/nettest-*.log
[ -d "$DIR/reprise" ] && rm -f "$DIR"/reprise/nettest-*.txt "$DIR"/reprise/nettest-*.png "$DIR"/reprise/nettest-*.log
# Les sauvegardes d'un passage précédent ne doivent jamais servir à celui-ci.
rm -f "$DIR"/hote/reseau-hote.kdsave "$DIR"/invite*/reseau-invite.kdsave "$DIR"/partie-en-ligne.txt "$DIR"/reprise/partie-en-ligne.txt
PIDS=""

host() { # PORT DOSSIER SECONDES SAUVEGARDES JOURNAL [ARGS...]
    port=$1 dir=$2 seconds=$3 saves=$4 log=$5
    shift 5
    # shellcheck disable=SC2086
    if [ "$ONLINE" = 1 ]; then set -- --online-host --server "$SERVER_URL" "$@"; else set -- --host "$port" "$@"; fi
    "$GODOT" $DISPLAY_ARGS --path game --resolution 1280x720 --guests "$GUESTS" --name Hote --nettest "$dir" \
        --nettest-seconds "$seconds" --net-saves "$saves" --fast 4 "$@" > "$log" 2>&1 &
    LAST=$!
    PIDS="$PIDS $LAST"
}

guest() { # CIBLE DOSSIER SAUVEGARDES JOURNAL [ARGS...]
    target=$1 dir=$2 saves=$3 log=$4
    shift 4
    # shellcheck disable=SC2086
    case "$target" in
        *.kdsave) set -- --join "$target" "$@" ;;
        *) if [ "$ONLINE" = 1 ]; then set -- --online-join "$target" --server "$SERVER_URL" "$@"; else set -- --join "$target" "$@"; fi ;;
    esac
    "$GODOT" $DISPLAY_ARGS --path game --resolution 1280x720 --name "Invite" --nettest "$dir" \
        --net-saves "$saves" --fast 4 "$@" > "$log" 2>&1 &
    LAST=$!
    PIDS="$PIDS $LAST"
}

# En ligne : les invités rejoignent la partie par l'identifiant interne que l'hôte écrit une fois sa partie ouverte.
target_of() { # PORT DOSSIER
    if [ "$ONLINE" = 0 ]; then echo "127.0.0.1:$1"; return; fi
    tries=0
    while [ ! -s "$2/partie-en-ligne.txt" ]; do
        tries=$((tries + 1)); [ "$tries" -gt 150 ] && { echo "AUCUNE-PARTIE"; return; }
        sleep 0.2
    done
    tr -d '\n' < "$2/partie-en-ligne.txt"
}

# Garde-fou : au-delà du temps prévu, on arrête nos processus (et eux seuls).
( sleep "$LIMIT" && for p in $(cat "$DIR/.pids" 2>/dev/null); do kill "$p" 2>/dev/null; done ) > /dev/null 2>&1 &
WATCHDOG=$!
track() { echo "$PIDS" > "$DIR/.pids"; }

# Étape 1 : la partie, avec coupure du premier invité et départ puis retour du dernier.
# shellcheck disable=SC2086
host "$PORT" "$DIR" "$GAME_SECONDS" "$DIR/hote" "$DIR/nettest-hote.log" ${HOST_ARGS:-}
CODES=""
WAIT=""
WAIT="$WAIT $LAST"
sleep 4
TARGET=$(target_of "$PORT" "$DIR")
i=1
QUITTER=""
while [ "$i" -le "$GUESTS" ]; do
    set --
    [ "$i" = 1 ] && [ "$DROP_AT" != 0 ] && set -- --nettest-drop-at "$DROP_AT"
    [ "$i" = "$GUESTS" ] && [ "$QUIT_AT" != 0 ] && set -- --nettest-quit-at "$QUIT_AT"
    NATION=$(echo "${GUEST_NATIONS:-}" | awk -v i="$i" '{ print $i }')
    [ -n "$NATION" ] && set -- "$@" --nation "$NATION"
    guest "$TARGET" "$DIR" "$DIR/invite$i" "$DIR/nettest-invite$i.log" "$@"
    if [ "$i" = "$GUESTS" ] && [ "$QUIT_AT" != 0 ]; then QUITTER=$LAST; else WAIT="$WAIT $LAST"; fi
    i=$((i + 1))
    sleep 2
done
track

if [ -n "$QUITTER" ]; then
    wait "$QUITTER"; QUIT_CODE=$?
    SAVE="$DIR/invite$GUESTS/reseau-invite.kdsave"
    if [ "$QUIT_CODE" = 0 ] && [ -f "$SAVE" ]; then
        echo "[nettest] invité $GUESTS : jeu fermé, relancé depuis $SAVE"
        guest "$SAVE" "$DIR" "$DIR/invite$GUESTS" "$DIR/nettest-invite$GUESTS-reprise.log"
        WAIT="$WAIT $LAST"
        track
    else
        echo "[nettest] invité $GUESTS : fermeture ratée (code $QUIT_CODE, sauvegarde $SAVE)"
        CODES="$CODES 1"
    fi
fi
for p in $WAIT; do wait "$p"; CODES="$CODES $?"; done

grep -h "nettest\]" "$DIR"/nettest-*.log
cat "$DIR"/nettest-*.txt 2>/dev/null
FAILED=0
for c in $CODES; do [ "$c" = 0 ] || FAILED=1; done
# Chaque invité joue le pays choisi dans le salon, et chaque machine a reçu les mêmes pays.
if [ -n "${GUEST_NATIONS:-}" ]; then
    i=1
    for n in $GUEST_NATIONS; do
        if grep -h "partie réseau : siège 0," "$DIR/nettest-hote.log" | grep -Eq "pays ([a-z_]+ ){$i}$n( |$)"; then :; else
            echo "[nettest] PAYS : l'invité $i devait jouer $n ($(grep -h 'partie réseau' "$DIR/nettest-hote.log"))"; FAILED=1
        fi
        i=$((i + 1))
    done
    [ "$(grep -h "partie réseau : siège [0-9]*, joueur [0-9]*, tick 0," "$DIR"/nettest-*.log | sed 's/.*pays //' | sort -u | wc -l | tr -d ' ')" = 1 ] \
        || { echo "[nettest] PAYS : les machines n'ont pas reçu les mêmes pays"; FAILED=1; }
    [ "$FAILED" = 0 ] && echo "[nettest] PAYS OK : invités $GUEST_NATIONS"
fi

# Étape 2 : l'hôte reprend la partie sauvegardée, de nouveaux invités la rejoignent.
if [ "$FAILED" = 0 ] && [ "$RESUME" != 0 ]; then
    SAVE="$DIR/hote/reseau-hote.kdsave"
    if [ ! -f "$SAVE" ]; then
        echo "[nettest] reprise : pas de sauvegarde de l'hôte ($SAVE)"
        FAILED=1
    else
        mkdir -p "$DIR/reprise"
        PIDS=""
        CODES=""
        host "$RESUME_PORT" "$DIR/reprise" "$RESUME" "$DIR/reprise/hote" "$DIR/reprise/nettest-hote.log" --net-resume "$SAVE"
        WAIT="$LAST"
        sleep 4
        TARGET=$(target_of "$RESUME_PORT" "$DIR/reprise")
        i=1
        while [ "$i" -le "$GUESTS" ]; do
            guest "$TARGET" "$DIR/reprise" "$DIR/reprise/invite$i" "$DIR/reprise/nettest-invite$i.log"
            WAIT="$WAIT $LAST"
            i=$((i + 1))
            sleep 2
        done
        track
        for p in $WAIT; do wait "$p"; CODES="$CODES $?"; done
        grep -h "nettest\]\|partie réseau" "$DIR"/reprise/nettest-*.log
        cat "$DIR"/reprise/nettest-*.txt 2>/dev/null
        for c in $CODES; do [ "$c" = 0 ] || FAILED=1; done
    fi
fi

[ -n "$SERVER_PID" ] && kill "$SERVER_PID" 2>/dev/null
pkill -P "$WATCHDOG" 2>/dev/null
wait "$WATCHDOG" 2>/dev/null
rm -f "$DIR/.pids"
CLIENTS=$((GUESTS + 1))
if [ "$FAILED" = 0 ]; then
    echo "NETTEST : les $CLIENTS machines sont d'accord$([ "$ONLINE" = 1 ] && echo " en passant par le serveur en ligne")$([ "$RESUME" != 0 ] && echo ", avant et après la reprise de la sauvegarde")"
    exit 0
fi
echo "NETTEST : échec, voir les journaux dans $DIR"
exit 1
