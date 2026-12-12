#!/bin/sh
# Signe les archives Mac d'une release avec le certificat « Developer ID Application », les fait notariser par Apple,
# agrafe le ticket et refait chaque archive à sa place (docs/distribution.md, « Signature et notarisation Mac »).
#
#   tools/sign-mac.sh ARCHIVE.zip [ARCHIVE.zip...]   archives de tools/export-release.sh (Kardashev.app à la racine),
#                                                    refaites à leur place ; ou directement des Kardashev.app
#   tools/sign-mac.sh --sign-only ARCHIVE.zip...     signe et vérifie sans notariser (spctl dira « Unnotarized »)
#
# Environnement :
#   MACOS_SIGN_IDENTITY   identité de signature (par défaut « Developer ID Application: Hugo Blanc (3V5QFA3LEY) »)
#   MACOS_KEYCHAIN        trousseau où la chercher (la CI en crée un pour le job ; par défaut, ceux de l'utilisateur)
#   APPLE_API_KEY_PATH    chemin du fichier .p8 de la clé API App Store Connect (jamais son contenu)
#   APPLE_API_KEY_ID      identifiant de la clé ; APPLE_API_ISSUER : identifiant de l'émetteur
#
# Chaque application est signée de l'intérieur vers l'extérieur : chaque binaire Mach-O (bibliothèques et outils de
# .NET dans Contents/Resources), puis l'application avec ses droits (tools/sign-mac.entitlements), en runtime renforcé
# et horodatés, comme l'exige la notarisation. Les archives sont envoyées en parallèle à Apple.
set -eu
ROOT=$(cd "$(dirname "$0")/.." && pwd)
ENTITLEMENTS="$ROOT/tools/sign-mac.entitlements"
IDENTITY=${MACOS_SIGN_IDENTITY:-"Developer ID Application: Hugo Blanc (3V5QFA3LEY)"}
NOTARIZE=1
[ "${1:-}" = --sign-only ] && { NOTARIZE=0; shift; }
[ $# -gt 0 ] || { sed -n '2,17p' "$0" >&2; exit 2; }

fail() { echo "sign-mac : $*" >&2; exit 1; }

if [ "$NOTARIZE" = 1 ]; then
    [ -n "${APPLE_API_KEY_ID:-}" ] || fail "APPLE_API_KEY_ID absent (ou --sign-only pour ne pas notariser)"
    [ -n "${APPLE_API_ISSUER:-}" ] || fail "APPLE_API_ISSUER absent (ou --sign-only pour ne pas notariser)"
    [ -r "${APPLE_API_KEY_PATH:-}" ] || fail "APPLE_API_KEY_PATH absent ou illisible (ou --sign-only pour ne pas notariser)"
fi

WORK=$(mktemp -d "${TMPDIR:-/tmp}/sign-mac.XXXXXX")
trap 'rm -rf "$WORK"' EXIT

sign() {
    # --keychain only when given: an empty argument would make codesign look for a keychain named "".
    if [ -n "${MACOS_KEYCHAIN:-}" ]; then
        codesign --force --timestamp --options runtime --keychain "$MACOS_KEYCHAIN" --sign "$IDENTITY" "$@"
    else
        codesign --force --timestamp --options runtime --sign "$IDENTITY" "$@"
    fi
}

# Signs one Kardashev.app from the inside out, then checks what the notary service requires.
sign_app() {
    APP=$1
    MAIN="$APP/Contents/MacOS/Kardashev"
    [ -f "$MAIN" ] || fail "$APP n'a pas d'exécutable Contents/MacOS/Kardashev"
    [ -z "$(find "$APP" -type l)" ] || fail "$APP contient des liens symboliques, que la mise à jour du jeu refuse"
    [ -z "$(find "$APP/Contents" \( -name '*.framework' -o -name '*.bundle' -o -name '*.app' -o -name '*.appex' \))" ] ||
        fail "$APP contient des bundles imbriqués, à signer à part avant l'application (non prévu ici)"
    # Every Mach-O file but the main executable, the deepest first.
    find "$APP/Contents" -type f ! -path "$MAIN" | while IFS= read -r f; do
        case $(file -b "$f") in *Mach-O*) printf '%s\t%s\n' "$(echo "$f" | tr -cd / | wc -c)" "$f" ;; esac
    done | sort -rn | cut -f2- > "$WORK/macho.txt"
    while IFS= read -r f; do
        sign "$f" 2> "$WORK/codesign.err" || { cat "$WORK/codesign.err" >&2; fail "signature de $f"; }
    done < "$WORK/macho.txt"
    sign --entitlements "$ENTITLEMENTS" "$APP" 2> "$WORK/codesign.err" || { cat "$WORK/codesign.err" >&2; fail "signature de $APP"; }
    codesign --verify --deep --strict "$APP" || fail "$APP : signature invalide"
    INFO=$(codesign -dvv "$APP" 2>&1)
    echo "$INFO" | grep -q "^Authority=Developer ID Application:" || fail "$APP n'est pas signée Developer ID"
    echo "$INFO" | grep -q "^CodeDirectory .*flags=0x[0-9a-f]*(runtime)" || fail "$APP n'a pas le runtime renforcé"
    echo "$INFO" | grep -q "^Timestamp=" || fail "$APP n'est pas horodatée"
    echo "  $(wc -l < "$WORK/macho.txt" | tr -d ' ') binaires internes puis l'application, signés Developer ID"
}

notarize() {
    N=$1 APP=$2
    SUBMIT="$WORK/$N/submit.zip"
    ditto -c -k --keepParent "$APP" "$SUBMIT"
    xcrun notarytool submit "$SUBMIT" --key "$APPLE_API_KEY_PATH" --key-id "$APPLE_API_KEY_ID" --issuer "$APPLE_API_ISSUER" \
        --wait --timeout 1h --output-format json > "$WORK/$N/notary.json" 2> "$WORK/$N/notary.err" || true
    rm -f "$SUBMIT"
    STATUS=$(plutil -extract status raw -o - "$WORK/$N/notary.json" 2>/dev/null || echo "sans réponse")
    ID=$(plutil -extract id raw -o - "$WORK/$N/notary.json" 2>/dev/null || echo "")
    echo "notarisation : $STATUS${ID:+ (soumission $ID)}"
    [ "$STATUS" = Accepted ] && return 0
    cat "$WORK/$N/notary.err"
    [ -z "$ID" ] || xcrun notarytool log "$ID" --key "$APPLE_API_KEY_PATH" --key-id "$APPLE_API_KEY_ID" --issuer "$APPLE_API_ISSUER" || true
    return 1
}

# Checks an app as a player's Mac will see it: valid signature, stapled ticket, accepted by Gatekeeper.
check_app() {
    codesign --verify --deep --strict "$1" || fail "$2 : signature invalide"
    spctl -a -vv -t exec "$1" > "$WORK/spctl.txt" 2>&1 || true
    sed 's/^/  spctl : /' "$WORK/spctl.txt"
    [ "$NOTARIZE" = 1 ] || return 0
    xcrun stapler validate "$1" > /dev/null || fail "$2 : ticket de notarisation absent"
    grep -q "source=Notarized Developer ID" "$WORK/spctl.txt" && return 0
    # A machine with Gatekeeper turned off (a CI image may be) cannot assess: the stapled ticket checked above stands.
    grep -qi "disabled" "$WORK/spctl.txt" && { echo "  Gatekeeper désactivé sur cette machine : seul le ticket agrafé est vérifié"; return 0; }
    fail "$2 : refusée par Gatekeeper"
}

# Each input has a working folder numbered like its argument; the app to sign is the input itself for an .app.
app_of() { if [ -d "$1" ]; then echo "$1"; else echo "$WORK/$2/Kardashev.app"; fi; }

i=0
for IN in "$@"; do
    i=$((i + 1))
    mkdir -p "$WORK/$i"
    case $IN in
        *.app) [ -d "$IN" ] || fail "application absente : $IN" ;;
        *.zip)
            [ -f "$IN" ] || fail "archive absente : $IN"
            ditto -x -k "$IN" "$WORK/$i"
            [ -d "$WORK/$i/Kardashev.app" ] || fail "$IN ne contient pas Kardashev.app à sa racine" ;;
        *) fail "ni .zip ni .app : $IN" ;;
    esac
    echo "Signature de $(basename "$IN")"
    sign_app "$(app_of "$IN" "$i")"
done

if [ "$NOTARIZE" = 1 ]; then
    echo "Notarisation par Apple (quelques minutes, toutes en parallèle)"
    i=0
    for IN in "$@"; do
        i=$((i + 1))
        notarize "$i" "$(app_of "$IN" "$i")" > "$WORK/$i/notarize.log" 2>&1 &
        echo $! > "$WORK/$i/pid"
    done
    FAILED=0
    i=0
    for IN in "$@"; do
        i=$((i + 1))
        wait "$(cat "$WORK/$i/pid")" || FAILED=1
        sed "s|^|  $(basename "$IN") : |" "$WORK/$i/notarize.log"
    done
    [ "$FAILED" = 0 ] || fail "notarisation refusée, réponse d'Apple ci-dessus"
    i=0
    for IN in "$@"; do
        i=$((i + 1))
        # The ticket can take a moment to be served after the submission is accepted.
        n=1
        until xcrun stapler staple "$(app_of "$IN" "$i")" > "$WORK/staple.log" 2>&1; do
            [ "$n" -lt 3 ] || { cat "$WORK/staple.log" >&2; fail "agrafage du ticket de $IN"; }
            n=$((n + 1))
            sleep 30
        done
    done
fi

i=0
for IN in "$@"; do
    i=$((i + 1))
    case $IN in
        *.app) check_app "$IN" "$(basename "$IN")" ;;
        *)
            # No resource forks nor extended attributes, as in tools/export-mac.sh: the signature and the stapled ticket
            # are files of the bundle, and the AppleDouble "._" files an unzip tool could create would break the seal.
            ditto -c -k --norsrc --noextattr --keepParent "$WORK/$i/Kardashev.app" "$IN.signe"
            mv -f "$IN.signe" "$IN"
            # Checked once unzipped again, as the player gets it.
            mkdir -p "$WORK/$i/verification"
            ditto -x -k "$IN" "$WORK/$i/verification"
            check_app "$WORK/$i/verification/Kardashev.app" "$(basename "$IN")" ;;
    esac
    if [ "$NOTARIZE" = 1 ]; then echo "$(basename "$IN") : signée, notarisée et agrafée"; else echo "$(basename "$IN") : signée (non notarisée)"; fi
done
