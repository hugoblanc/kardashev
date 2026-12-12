#!/bin/sh
# Vérification d'un worktree, résumée en une ligne « VERIFY ... ».
# Usage : tools/verify.sh quick [age1,...,age4]    build, tests (seulement ceux qui lisent game/ si rien n'a changé sous src/ depuis main),
#                                                  selftest en 1600x900 sans fenêtre (sections données, toutes par défaut)
#         tools/verify.sh full                     build, tests, selftest complet en 1600x900 et 1280x720 en parallèle, fenêtrés,
#                                                  avec leurs captures
#         tools/verify.sh build                    build et tests seulement
# Les tests et chaque selftest passent par tools/lock.sh (places machine : 1 dotnet test, 4 Godot).
# La dernière ligne VERIFY est aussi écrite dans $VERIFY_LOGS/last-verify, que l'intégrateur lit pour la règle de fusion.
# Sans fenêtre (Godot --headless) : tous les contrôles tournent, seules les captures sont sautées ;
# VERIFY_WINDOW=1 tools/verify.sh quick ... pour avoir aussi les captures.
# Les selftests fenêtrés passent par tools/godot.sh : jamais de focus pris, la fenêtre s'ouvre derrière les autres.
# Chaque selftest a un délai maximal (VERIFY_TIMEOUT, 900 s par défaut) : au-delà, il est arrêté et compté en échec.
# caffeinate empêche la mise en veille du Mac pendant la vérification.
# Journaux : $VERIFY_LOGS, par défaut /tmp/kardashev-verify/<nom du worktree>.
set -u
LEVEL="${1:-quick}"
SECTIONS="${2:-}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
WINDOW=0; [ "$LEVEL" = full ] || [ "${VERIFY_WINDOW:-}" = 1 ] && WINDOW=1
TIMEOUT="${VERIFY_TIMEOUT:-900}"
LOGS="${VERIFY_LOGS:-/tmp/kardashev-verify/$(basename "$ROOT")}"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
case "$LEVEL" in quick|full|build) ;; *) echo "niveau inconnu : $LEVEL (quick, full ou build)" >&2; exit 2 ;; esac
[ "$LEVEL" = full ] && [ -n "$SECTIONS" ] && { echo "full ne prend pas de section" >&2; exit 2; }
mkdir -p "$LOGS"
cd "$ROOT" || exit 2
# One verification at a time per worktree: two would share their logs.
if ! mkdir "$LOGS/running" 2>/dev/null; then
    OTHER="$(cat "$LOGS/running/pid" 2>/dev/null)"
    if [ -n "$OTHER" ] && kill -0 "$OTHER" 2>/dev/null; then echo "une vérification tourne déjà dans ce worktree (pid $OTHER)" >&2; exit 2; fi
    rm -rf "$LOGS/running"; mkdir "$LOGS/running" || exit 2
fi
echo $$ >"$LOGS/running/pid"
trap 'rm -rf "$LOGS/running"' EXIT
# The commit and the uncommitted files are read at the start, and compared at the end: a commit made during the run
# must not be reported as verified.
tree_state() { git rev-parse HEAD; git status --porcelain; git diff HEAD | git hash-object --stdin; }
TREE="$(tree_state)"
HEAD="$(git rev-parse --short HEAD)"
DIRTY=""; [ -z "$(git status --porcelain)" ] || DIRTY="+modifs"
START=$(date +%s)
OK=1
SUMMARY=""
note() { SUMMARY="$SUMMARY | $1"; }
elapsed() { echo "$(( ($(date +%s) - $1) / 60 )) min $(( ($(date +%s) - $1) % 60 )) s"; }

T=$(date +%s)
if caffeinate -i dotnet build Kardashev.slnx -nologo >"$LOGS/build.log" 2>&1; then
    WARN=$(grep -Eo '[0-9]+ (Avertissement|Warning)' "$LOGS/build.log" | tail -1 | grep -Eo '^[0-9]+')
    [ "${WARN:-0}" = 0 ] || OK=0
    note "build ${WARN:-0} avert. ($(elapsed "$T"))"
else
    OK=0; note "build ÉCHEC (voir $LOGS/build.log)"
fi

# quick on a branch that changes nothing under src/ since main (committed or not): only the tests that read game/
# (RealWorldNamesTests scans the texts shown to the player) can see the change.
# quick also leaves out the guard of the nations from the age 2 start (~3 min, trait AgeBalance): full runs it.
FILTER=""
[ "$LEVEL" = quick ] && FILTER="Category!=AgeBalance"
if [ "$LEVEL" = quick ] && BASE=$(git merge-base HEAD main 2>/dev/null); then
    [ -z "$(git diff --name-only "$BASE" -- src; git ls-files --others --exclude-standard -- src)" ] && FILTER="FullyQualifiedName~RealWorldNames"
fi
if [ "$OK" = 1 ]; then
    T=$(date +%s)
    caffeinate -i "$ROOT/tools/lock.sh" tests dotnet test Kardashev.slnx --no-build ${FILTER:+--filter "$FILTER"} >"$LOGS/tests.log" 2>&1 || OK=0
    [ "$FILTER" = "FullyQualifiedName~RealWorldNames" ] && note "rien sous src/ depuis main : seulement les tests qui lisent game/"
    # The French summary puts a non-breaking space before the colons: match digits, not spaces.
    TESTS=$(grep -E '(ussite|Passed)' "$LOGS/tests.log" | LC_ALL=C sed -E 's/.*(ussite|Passed)[^0-9]*([0-9]+).*total[^0-9]*([0-9]+).* - ([A-Za-z.]+)\.Tests\.dll.*/\4 \2\/\3/' | tr '\n' ' ')
    [ -n "$TESTS" ] || OK=0
    [ "$OK" = 1 ] && note "tests ${TESTS}($(elapsed "$T"))" || note "tests ÉCHEC ${TESTS}(voir $LOGS/tests.log)"
fi

# Writes one summary piece to $LOGS/selftest-<res>.note and returns non-zero on failure.
selftest() {
    RES="$1"
    T=$(date +%s)
    LOG="$LOGS/selftest-$RES.log"
    ONLY=""
    [ -n "$SECTIONS" ] && ONLY="--selftest-only $SECTIONS"
    DISPLAY_ARGS="--headless"; MODE=" sans fenêtre"
    [ "$WINDOW" = 1 ] && { DISPLAY_ARGS=""; MODE=""; }
    # perl alarm: the signal survives exec, so only this Godot is stopped at the deadline.
    # shellcheck disable=SC2086
    caffeinate -i "$ROOT/tools/lock.sh" godot perl -e 'alarm shift; exec @ARGV' "$TIMEOUT" \
        "$ROOT/tools/godot.sh" $DISPLAY_ARGS --path game --resolution "$RES" --selftest "$LOGS/selftest-$RES.png" $ONLY >"$LOG" 2>&1
    CODE=$?
    LINE=$(grep -Eo 'AUTOTEST [0-9]+/[0-9]+ OK.*' "$LOG" | tail -1 | sed 's/AUTOTEST //')
    if [ "$CODE" = 142 ]; then echo "selftest $RES DÉLAI DÉPASSÉ ${TIMEOUT} s ($LOG)" >"$LOG.note"; return 1
    elif [ "$CODE" != 0 ] || [ -z "$LINE" ]; then echo "selftest $RES ÉCHEC ${LINE:-sans résultat} (code $CODE, $LOG)" >"$LOG.note"; return 1
    fi
    echo "selftest $RES$MODE $LINE ($(elapsed "$T"))" >"$LOG.note"
}

if [ "$OK" = 1 ] && [ "$LEVEL" != build ]; then
    RESOLUTIONS=1600x900
    [ "$LEVEL" = full ] && RESOLUTIONS="1600x900 1280x720"
    # Both resolutions at once: a selftest follows the clock, not the CPU (see tools/lock.sh).
    PIDS=""
    for R in $RESOLUTIONS; do rm -f "$LOGS/selftest-$R.log.note"; selftest "$R" & PIDS="$PIDS $!"; done
    for P in $PIDS; do wait "$P" || OK=0; done
    for R in $RESOLUTIONS; do note "$(cat "$LOGS/selftest-$R.log.note" 2>/dev/null || echo "selftest $R sans résultat")"; done
fi

if [ "$(tree_state)" != "$TREE" ]; then OK=0; note "arbre modifié pendant la vérification : relancer"; fi
STATE=OK; [ "$OK" = 1 ] || STATE=ÉCHEC
RESULT="VERIFY $LEVEL${SECTIONS:+ $SECTIONS} $STATE$SUMMARY | $(elapsed "$START") | $HEAD$DIRTY | journaux $LOGS"
echo "$RESULT" | tee "$LOGS/last-verify"
[ "$OK" = 1 ]
