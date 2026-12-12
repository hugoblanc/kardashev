#!/bin/sh
# Validates one civilisation before it is handed in (docs/design/civilisations/GABARIT.md, section 10):
#   1. the build, then the nations' tests: framework, bench of every unique unit, guard of the balance (every pair, 35 to 65 %
#      or within 3 standard deviations, NationBalance.GuardThreshold), real names, reference replays;
#   2. the bench of the nation's unique units at equal cost (--nation-bench), against their family, targets and counters;
#   3. its games against every other nation, four levels, 20 games a pair (ten seeds, each nation once at each seat),
#      judged on the band of 40 to 60 % (NationBalance.Threshold, --nation-check).
# One line "NATION-CHECK <clé> ... OK|ÉCHEC" per part; exit code 0 only if everything passes.
# Usage: tools/check-nation.sh <clé> [--games N] [--start-age 2|3|4]   (~4 min of tests, the balance guards being most of them, then ~20 s per other nation for the games)
#   --start-age N: the games start at age N (the menu's « Âge de départ », ScenarioCatalog.ForAge) and end with it, on seeds of their own;
#   at age 4 no bot plays the galaxy yet (lot 7b): the games stop at the time limit and are decided on points (NationBalance.Adjudicate).
set -e
cd "$(dirname "$0")/.."
key=${1:?usage: tools/check-nation.sh <clé> [--games N] [--start-age 2|3|4]}
shift
dotnet build Kardashev.slnx -nologo -v q
dotnet build src/Headless -c Release -nologo -v q
tools/lock.sh tests dotnet test src/Sim.Tests --no-build \
  --filter "FullyQualifiedName~Nation|FullyQualifiedName~NationBalanceTests|FullyQualifiedName~RealWorldNamesTests|FullyQualifiedName~ReferenceReplayTests"
tools/lock.sh tests dotnet src/Headless/bin/Release/net10.0/Headless.dll --nation-check "$key" "$@"
echo "NATION-CHECK $key : OK"
