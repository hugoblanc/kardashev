#!/bin/sh
# Prépare l'archive à envoyer à CapRover : captain-definition à la racine, et seulement les sources du serveur
# (src/Sim, src/Bots, src/Net, src/Server), sans bin/ ni obj/. Quelques centaines de Ko au lieu de tout le dépôt.
#   deploy/caprover/pack.sh [ARCHIVE]          (par défaut /tmp/kardashev-server.tar)
#   caprover deploy -t /tmp/kardashev-server.tar
# Voir docs/serveur-en-ligne.md.
set -eu
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="${1:-/tmp/kardashev-server.tar}"
STAGE="$(mktemp -d "${TMPDIR:-/tmp}/kardashev-pack.XXXXXX")"
trap 'rm -rf "$STAGE"' EXIT
cd "$ROOT"
# Only committed files: what is deployed is exactly a commit, never a work in progress.
git archive --format=tar HEAD src/Sim src/Bots src/Net src/Server | tar -x -C "$STAGE"
cp deploy/caprover/captain-definition .dockerignore "$STAGE/"
tar -cf "$OUT" -C "$STAGE" .
echo "archive $OUT ($(du -k "$OUT" | cut -f1) Ko), commit $(git rev-parse --short HEAD)$([ -n "$(git status --porcelain -- src/Sim src/Bots src/Net src/Server)" ] && echo ", ATTENTION : des modifications non commitées ne sont pas dans l'archive")"
