#!/usr/bin/env bash
# Hero screenshots: helpers over scripts/dev.sh and the DevBridge photo commands. Start the
# game first with a 16:9 window (KSA_WINDOW=1600x900 scripts/dev.sh restart); recipes are in
# docs/DEVELOPING.md ("Hero shots").
#
#   scripts/photo.sh clean                 hide the menu bar and the location labels
#   scripts/photo.sh mode <Flight|Full|Clean>   press P until the HUD is in that mode
#   scripts/photo.sh advance <t>           run the sim (SPEED, default 10x) until the clock passes t s, then pause
#   scripts/photo.sh shoot <name>          a few frames at 1x (no "paused" overlay), a screenshot, paused again
#   scripts/photo.sh sweep <name> <cols> "t az el dist" ...
#                                          for each: advance to t ("-": stay), set the camera, shoot; then a
#                                          contact sheet screenshots/<name>-sheet.png (FOV, WAITF: frames to settle)
#   scripts/photo.sh capsule <t> [alt]     a new game at t, the Rocket in orbit (default 220 km) staged down
#                                          to its capsule, FLIGHT mode
#   scripts/photo.sh export <png> <jpg>    crop a 3200x1784 shot to 16:9 and scale it to 2560x1440
#
# Leaves the game running: scripts/dev.sh quit when done.
set -euo pipefail

REPO="$(cd "$(dirname "$0")/.." && pwd)"
D="$REPO/scripts/dev.sh"
BOREA=/Applications/Borea.app/Contents/MacOS/borea

die() { echo "photo.sh: $*" >&2; exit 1; }
status() { "$D" call status | python3 -I -c "import json,sys; d=json.load(sys.stdin); print($1)"; }
now() { status 'd["gameSeconds"]'; }
before() { python3 -I -c 'import sys; sys.exit(0 if float(sys.argv[1]) < float(sys.argv[2]) else 1)' "$1" "$2"; }
simspeed() { "$D" call simspeed --data-urlencode "x=$1" >/dev/null; }

# ModernUI's settings in the test instance (the one dev.sh starts), where the HUD saves its mode.
settings_json() {
  local local_instance instance id
  local_instance=$(sed -n 's:.*/Instances/\([^/]*\)/mods/.*:\1:p' "$REPO/Directory.Build.local.props" 2>/dev/null | head -1)
  instance="${KSA_INSTANCE:-${local_instance:-Test}}"
  id=$("$BOREA" instance show "$instance" --json | python3 -I -c 'import json,sys; print(json.load(sys.stdin)["id"])')
  echo "$HOME/Library/Application Support/Borea/Instances/$id/ModernUI/settings.json"
}

shoot() {
  simspeed "${SPEED:-1}"
  "$D" call wait --data-urlencode "frames=${FRAMES:-4}" >/dev/null
  local f
  f=$("$D" shot "$1")
  simspeed 0
  echo "$f"
}

cmd="${1:-}"; shift || true
case "$cmd" in
  clean)
    "$D" call photo --data-urlencode menubar=0 --data-urlencode labels=0
    ;;
  mode)
    [[ $# == 1 ]] || die "mode <Flight|Full|Clean>"
    s=$(settings_json)
    for _ in 1 2 3 4; do
      m=$(python3 -I -c 'import json,sys; print(json.load(open(sys.argv[1]))["Mode"])' "$s")
      [[ $m == "$1" ]] && { echo "$m"; exit 0; }
      "$D" call key --data-urlencode name=P >/dev/null; sleep 0.3
    done
    die "the mode is still $m"
    ;;
  advance)
    [[ $# == 1 ]] || die "advance <game seconds>"
    if before "$(now)" "$1"; then
      simspeed "${SPEED:-10}"
      while before "$(now)" "$1"; do sleep 0.1; done
      simspeed 0
    fi
    now
    ;;
  shoot)
    shoot "${1:-shot}"
    ;;
  sweep)
    [[ $# -ge 3 ]] || die 'sweep <name> <cols> "t az el dist" ...'
    name=$1; cols=$2; shift 2
    tmp=$(mktemp -d)
    i=0; inputs=()
    for spec in "$@"; do
      read -r t az el dist <<<"$spec"
      [[ $t != - ]] && "$0" advance "$t" >/dev/null
      "$D" call orbitcam --data-urlencode "az=$az" --data-urlencode "el=$el" --data-urlencode "dist=$dist" \
        ${FOV:+--data-urlencode "fov=$FOV"} >/dev/null
      "$D" call wait --data-urlencode "frames=${WAITF:-8}" >/dev/null
      f=$(shoot "$name-$i")
      sips -Z 560 "$f" --out "$tmp/$i.png" >/dev/null
      echo "$i: $spec -> $f"
      inputs+=(-i "$tmp/$i.png"); i=$((i + 1))
    done
    rows=$(( (i + cols - 1) / cols ))
    while (( i < rows * cols )); do inputs+=(-f lavfi -i "color=black:s=560x312:d=1"); i=$((i + 1)); done
    filter=""
    for ((r = 0; r < rows; r++)); do
      for ((c = 0; c < cols; c++)); do filter+="[$((r * cols + c))]"; done
      filter+="hstack=$cols[r$r];"
    done
    for ((r = 0; r < rows; r++)); do filter+="[r$r]"; done
    filter+="vstack=$rows"
    [[ $cols == 1 ]] && filter="${filter//hstack=1/null}"
    [[ $rows == 1 ]] && filter="${filter//vstack=1/null}"
    sheet="$REPO/screenshots/$name-sheet.png"
    ffmpeg -loglevel error -y "${inputs[@]}" -filter_complex "$filter" -frames:v 1 "$sheet"
    rm -rf "$tmp"
    echo "$sheet"
    ;;
  capsule)
    [[ $# -ge 1 ]] || die "capsule <t> [alt]"
    KSA_TIME=$1 KSA_VEHICLE=Rocket "$D" flight "${2:-220000}" >/dev/null
    "$0" clean >/dev/null
    "$0" mode Flight >/dev/null
    sleep 2
    # Stage 4 is the capsule alone, parachutes still packed. A click can miss: retry.
    for _ in $(seq 1 12); do
      [[ $(status 'd["vehicle"]["nextStage"]') == 4 ]] && break
      "$D" call click --data-urlencode button=STAGE >/dev/null; sleep 1
      "$D" call click --data-urlencode button=SHUTDOWN >/dev/null; sleep 1
    done
    status 'd["vehicle"]["nextStage"]'
    ;;
  export)
    [[ $# == 2 ]] || die "export <png> <jpg>"
    [[ -e $2 ]] && die "$2 exists; give the new version a new name"
    ffmpeg -loglevel error -i "$1" -vf "crop=trunc(ih*16/9/2)*2:ih,scale=2560:1440:flags=lanczos" -q:v 2 "$2"
    echo "$2"
    ;;
  *)
    sed -n '2,18p' "$0" | sed 's/^# \{0,1\}//'
    ;;
esac
