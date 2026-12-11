#!/bin/sh
# Prend les images brutes du site vitrine dans le vrai jeu, sans interface, en 2560x1440.
# Usage : site/tools/captures.sh <dossier brut> [série...]
#   séries : terre voies bataille biomes orbite systeme galaxie flottes equipes film (toutes par défaut)
# Ensuite : site/tools/images.sh <dossier brut> recadre et compresse vers site/img/.
# Chaque série est une partie lancée par tools/lock.sh godot (jamais de focus volé, voir CLAUDE.md). L'outil de prise de
# vue est game/scripts/Game/SiteShots.cs, qui lit le plan ci-dessous : une vue par segment séparé par « | ».
# Les parties sont jouées par les IA à partir d'une graine : deux lancements donnent le même cadre, aux fumées près.
set -u
OUT="${1:?dossier de sortie des images brutes}"
shift
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" PATH="$HOME/.dotnet:$PATH"
mkdir -p "$OUT"
OUT="$(cd "$OUT" && pwd)"
dotnet build "$ROOT/game/Game.csproj" -v q -nologo | tail -2

# shoot PLAN [arguments du jeu] : une partie, les vues du plan, puis le jeu se ferme.
shoot() {
    PLAN="$1"
    shift
    KARDASHEV_SITESHOTS="$OUT" KARDASHEV_SITESHOTS_PLAN="$PLAN" "$ROOT/tools/lock.sh" godot /Applications/Godot_mono.app/Contents/MacOS/Godot \
        --path "$ROOT/game" --resolution 1280x720 "$@" 2>&1 | grep -E "capture|SITESHOTS" || true
}

terre() {
    shoot "name=terre-base at=base dist=27 pitch=36 yaw=18 wait=240 \
        | name=terre-base-large at=base dist=44 pitch=30 yaw=-28 fov=32 \
        | name=terre-mine at=mine dist=11 pitch=30 yaw=40 fov=34 \
        | name=terre-gouvernement at=hq dist=13 pitch=24 yaw=-20 fov=34 up=1 \
        | name=terre-spatial at=spaceport dist=15 pitch=22 yaw=30 fov=34 up=1.5" \
        --autostart --scenario spatial --autoplay --level hard --seed 3 --reveal
}

# Les deux voies de l'axe éthique : le parc solaire et la centrale thermique, de près.
voies() {
    shoot "name=voie-propre at=solar dist=9 pitch=30 yaw=30 fov=34 wait=60 \
        | name=voie-pillage at=thermal dist=11 pitch=24 yaw=-30 fov=34 up=1.2" \
        --autostart --scenario militaire --autoplay --level hard --seed 3 --reveal
}

bataille() {
    shoot "name=bataille at=fight dist=20 pitch=30 yaw=22 fov=36 patience=120 \
        | name=bataille-2 at=fight dist=13 pitch=24 yaw=-35 fov=36 wait=3 speed=1 \
        | name=bataille-3 at=fight dist=30 pitch=42 yaw=10 fov=36 wait=3 speed=1" \
        --theatre test --perf 240 --perf-from 2 --perf-units 70 --reveal
}

# Une carte de chaque type : la base dans son paysage, puis le trait du biome.
biome() {
    TYPE="$1"
    SEED="$2"
    EXTRA="$3"
    shoot "name=biome-$TYPE at=base dist=40 pitch=33 yaw=-30 fov=34 wait=150 $EXTRA" \
        --autostart --scenario eco --map "$TYPE" --seed "$SEED" --autoplay --level normal --reveal
}

biomes() {
    biome continent 3 "| name=biome-continent-2 at=center dist=42 pitch=34 yaw=20 fov=34"
    biome lakes 2 "| name=biome-lakes-2 at=center dist=46 pitch=36 yaw=25 fov=34"
    biome highlands 2 "| name=biome-highlands-2 at=high dist=38 pitch=28 yaw=35 fov=34"
    biome desert 2 "| name=biome-desert-2 at=high dist=36 pitch=30 yaw=-25 fov=34"
    biome tundra 2 "| name=biome-tundra-2 at=ice dist=34 pitch=34 yaw=20 fov=34 winter=1"
    biome jungle 2 "| name=biome-jungle-2 at=ford dist=30 pitch=34 yaw=-20 fov=34"
    biome savanna 2 "| name=biome-savanna-2 at=high dist=36 pitch=30 yaw=30 fov=34"
    biome archipelago 2 "| name=biome-archipelago-2 at=center dist=60 pitch=40 yaw=15 fov=34"
    biome pangaea 2 "| name=biome-pangaea-2 at=center dist=60 pitch=38 yaw=-15 fov=34"
}

orbite() {
    shoot "name=orbite-globe at=hub dist=70 pitch=32 yaw=18 fov=34 wait=200 labels=0 \
        | name=orbite-dock at=orbital_dock dist=20 pitch=28 yaw=-30 fov=34 labels=0 \
        | name=orbite-large at=hub hshift=-30 dist=105 pitch=36 yaw=-8 fov=34 labels=0" \
        --theatre orbit --autoplay --level hard --seed 2 --reveal
}

systeme() {
    shoot "name=systeme-soleil map=solar at=hub dist=90 pitch=30 yaw=20 fov=34 wait=200 labels=0 \
        | name=systeme-forge at=stellar_forge dist=24 pitch=28 yaw=-30 fov=34 labels=0 \
        | name=systeme-saturne at=rel:0.86,0.47 hshift=-15 dist=54 pitch=30 yaw=62 fov=34 labels=0 up=2 \
        | name=systeme-saturne-2 at=rel:0.86,0.47 hshift=-13 dist=44 pitch=34 yaw=30 fov=34 labels=0 up=2 \
        | name=systeme-saturne-3 at=rel:0.86,0.47 hshift=-16 dist=60 pitch=26 yaw=100 fov=34 labels=0 up=2 \
        | name=systeme-jupiter at=rel:0.14,0.53 dist=46 pitch=28 yaw=-62 fov=34 labels=0 up=2" \
        --autostart --max-age 3 --scenario systeme --autoplay --level hard --seed 2 --reveal
}

galaxie() {
    shoot "name=galaxie-arrivee map=galaxy at=base dist=40 pitch=30 yaw=25 fov=34 \
        | name=galaxie-trou-noir at=hub dist=85 pitch=30 yaw=15 fov=34 reveal=1 \
        | name=galaxie-trou-noir-pres at=hub hshift=-15 dist=56 pitch=24 yaw=-12 fov=34 up=2 \
        | name=galaxie-bras at=hub dist=150 pitch=32 yaw=20 fov=34" \
        --theatre galaxy --players 4 --seed 2 --reveal
}

# Des batailles spatiales : dans un bac à sable, deux flottes levées face à face et lancées l'une sur l'autre,
# devant le globe, devant le Soleil, puis au bord du trou noir (la flotte du système y tient lieu de flotte galactique).
flottes() {
    shoot "name=flotte-orbite at=hub dz=38 fleet=fighter:10,frigate:5,torpedo:4 gap=13 dist=30 pitch=20 yaw=14 fov=38 labels=0 up=1 wait=5 speed=1 \
        | name=flotte-orbite-2 at=fight dist=22 pitch=24 yaw=-30 fov=36 wait=3 speed=1 \
        | name=flotte-orbite-3 at=fight dist=16 pitch=18 yaw=40 fov=36 wait=3 speed=1" \
        --theatre orbit-test --seed 2 --reveal
    shoot "name=flotte-systeme map=solar at=hub dz=34 fleet=corvette:10,stellar_frigate:5,drone_swarm:5 gap=13 dist=30 pitch=18 yaw=12 fov=38 labels=0 up=1 wait=5 speed=1 \
        | name=flotte-systeme-2 at=fight dist=22 pitch=22 yaw=-28 fov=36 wait=3 speed=1 \
        | name=flotte-systeme-3 at=fight dist=16 pitch=16 yaw=35 fov=36 wait=3 speed=1" \
        --theatre solar --seed 2 --reveal
    shoot "name=flotte-galaxie map=galaxy at=hub dz=30 fleet=corvette:10,stellar_frigate:5,drone_swarm:5 gap=13 dist=30 pitch=18 yaw=10 fov=38 up=1 wait=5 speed=1 \
        | name=flotte-galaxie-2 at=fight dist=22 pitch=22 yaw=-25 fov=36 wait=3 speed=1" \
        --theatre galaxy --players 2 --seed 2 --reveal
}

# Le film de l'en-tête : 8 secondes au-dessus de la ville, la caméra qui tourne un peu. site/tools/film.sh l'assemble.
film() {
    shoot "name=film at=base dist=27 pitch=36 yaw=18 sweep=12 frames=240 motion=0.45 size=1280x720 wait=240" \
        --autostart --scenario spatial --autoplay --level hard --seed 3 --reveal
}

equipes() {
    shoot "name=equipes at=center dist=120 pitch=50 yaw=0 fov=34 wait=420" \
        --autostart --teams 2v2 --map highlands --scenario militaire --autoplay --level hard --seed 4 --reveal
}

[ $# -eq 0 ] && set -- terre voies bataille biomes orbite systeme galaxie flottes equipes film
for s in "$@"; do "$s"; done
