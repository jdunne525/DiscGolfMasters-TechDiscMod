#!/bin/bash
# The driver this dataset was made with: one measurement session in the shipped game.
#
# The paths below are the machine this run was made on - the repo, a scratch copy of the game at
# _sandbox/game-full, and the drive-the-game-from-screenshots skill's scripts. It is kept so the
# numbers in flight-comparison-report.md can be made again; it is not part of the plugin and
# nothing in the mod calls it.
#
#   bash analysis/flight-comparison/run-measure.sh <cfg-name> <tag> <mode: game|sim> [max-throws]
#
# Environment:
#   ROWFILE  the harness row file the plugin reads      (default analysis/flight-comparison/rows-<mode>.csv)
#   TELE     the telemetry file to judge throws from     (default analysis/flight-comparison/data/<tag>.csv)
#   CARD     the course card to click in the menu        (default the @(274,775) card)
#   MAXR     retries after-throw.py may append per throw (default 3)
#   EXPECT_COURSE  stop the session if the first throw lands on another course
#
# It stages the config and the built dll into _sandbox/game-full, launches the game, walks the
# menus onto a hole, then throws the harness's rows one after another. The plugin does the
# throwing (Debug.ThrowScriptFile arms each row) and the game's own round restart after each
# throw (Debug.RestartHoleAfterThrowSec); this script only presses keys, waits for the log lines
# that say a throw happened, and asks analysis/flight-comparison/after-throw.py after each one
# whether the throw is a data point or a throw that met something and must be tried again.
set -u
REPO=/g/work/git/DiscGolfMasters_TechDiscMod
GAME=$REPO/_sandbox/game-full
LOG=$GAME/BepInEx/LogOutput.log
CFG=$GAME/BepInEx/config/com.techdisc.input.cfg
DLLSRC=$REPO/src/TechDiscInput.Il2Cpp/bin/Release/net6.0/TechDiscInput.Il2Cpp.dll
SKILL=/g/work/git/pithagoras/data/agent-home/skills/drive-game-from-screenshots/scripts
AN=$REPO/analysis/flight-comparison
OUTD=/c/Users/Joe/AppData/Local/Temp/dgmshots
OUTW='C:\Users\Joe\AppData\Local\Temp\dgmshots'
PS="powershell -NoProfile -ExecutionPolicy Bypass -File"

NAME=${1:-M-game}; TAG=${2:-game-physics}; MODE=${3:-game}; MAXT=${4:-40}; MAXR=${MAXR:-3}
PREFIX="M-$MODE"
ROWS="${ROWFILE:-$AN/rows-$MODE.csv}"
TELE="${TELE:-$AN/data/$TAG.csv}"
# CARD=none plays whatever course the front end has already selected, which is the offline
# route; anything else is the pointer text of the course card to click.
CARD="${CARD:-CourseLayoutRoot/CourseConditions(Clone)  @(274)}"
[ "$CARD" = "none" ] && CARD=""
SHOTN=0

mkdir -p "$OUTD"

# The game window comes up minimized on some boots and loses the foreground on others, and
# keys sent to a window that is not foreground are keys nobody receives - a run that looks like
# the game ignoring the harness is usually a run pressing a background window.
focus() { $PS "$REPO/_sandbox/fg.ps1" >/dev/null 2>&1; sleep 0.6; }
key() {
  focus
  if [ $# -ge 2 ]; then
    $PS "$SKILL/input.ps1" -ProcessName "Disc Golf Masters" -Combo "$1" -HoldMs "$2" >/dev/null 2>&1
  else
    $PS "$SKILL/input.ps1" -ProcessName "Disc Golf Masters" -Combo "$1" >/dev/null 2>&1
  fi
  sleep 0.5
}
key_until() {
  local combo="$1" hold="$2" want="$3" tries="${4:-4}"
  for ((n = 1; n <= tries; n++)); do
    if [ "$hold" = "0" ]; then key "$combo"; else key "$combo" "$hold"; fi
    for ((s = 0; s < 8; s++)); do grep -c -- "$want" "$LOG" 2>/dev/null | grep -qv '^0$' && return 0; sleep 1; done
    echo "  try $n of '$combo' did not produce '$want'"
  done
  echo "  GAVE UP on '$want'"; return 1
}
shot() {
  SHOTN=$((SHOTN + 1))
  $PS "$SKILL/shot.ps1" -ProcessName "Disc Golf Masters" -Out "$OUTW\\$PREFIX-$SHOTN.png" >/dev/null 2>&1
  echo "  shot $OUTW\\$PREFIX-$SHOTN.png"
}
count_of() { local n; n=$(grep -c -- "$1" "$LOG" 2>/dev/null); echo "${n:-0}"; }
wait_more() {   # pattern, seconds-to-wait, previous-count  -> true when the count grew
  local want="$1" secs="$2" before="$3" now
  for ((n = 0; n < secs; n++)); do
    now=$(count_of "$want")
    [ "$now" -gt "$before" ] && return 0
    sleep 1
  done
  echo "  no new '$want' within $secs s (still $(count_of "$want"), was $before)"
  return 1
}
last_pointer() { grep -a "UI pointer: \[" "$LOG" 2>/dev/null | tail -1; }
scene_name() {
  grep -aE "scene '[A-Za-z_]+'" "$LOG" 2>/dev/null | tail -1 |
    sed -E "s/.*scene '([A-Za-z_]+)'.*/\1/"
}

# Step the menu pointer until the button it is on matches the wanted text, then click it. The
# match is on the pointer's own line, not on an index read out of the button dump: the dump and
# the pointer list are not the same length, so an index from one is a different button in the
# other, and one run clicked a top-bar tab and changed the screen under itself.
press() {
  local want="$1" wait="$2" line before
  for ((round = 0; round < 14; round++)); do
    echo "$(last_pointer)" | grep -qF -- "$want" && break
    key f9
  done
  line=$(last_pointer)
  if ! echo "$line" | grep -qF -- "$want"; then
    echo "  NEVER REACHED: $want (pointer is on: $line)"
    return 1
  fi
  echo "  pointer on: $line"
  before=$(count_of "UI click: ")
  for ((n = 1; n <= 5; n++)); do
    key f10
    [ "$(count_of "UI click: ")" -gt "$before" ] && break
    echo "  try $n of f10 made no click"
  done
  [ "$(count_of "UI click: ")" -le "$before" ] && { echo "  no click landed"; return 1; }
  grep -a "UI click: " "$LOG" | tail -1 | cut -c1-140
  sleep "$wait"
}

# A menu screen's own name. On a hole the dump names the HUD's own scene (TopBarUI) instead,
# so this says whether the route reached the game or is still in the front end.
is_menu_scene() {
  local s; s=$(scene_name)
  case "$s" in
    MenuBackground|SplashScene|CourseIntroduction|'') return 0 ;;
    *) return 1 ;;
  esac
}

launch_game() {
  $PS "$REPO/_sandbox/kill-runner.ps1" -Keep "$TAG" 2>/dev/null | tail -2 || true
  taskkill //F //IM "Disc Golf Masters.exe" >/dev/null 2>&1
  sleep 2
  rm -f "$LOG"
  powershell -NoProfile -Command "Start-Process -FilePath '$(cygpath -w "$GAME")\Disc Golf Masters.exe' -ArgumentList '-logFile','$(cygpath -w "$REPO")\_sandbox\player-$PREFIX.log' -WorkingDirectory '$(cygpath -w "$GAME")'" >/dev/null
  for i in $(seq 1 60); do grep -q "frame loop running" "$LOG" 2>/dev/null && break; sleep 3; done
  grep -q "frame loop running" "$LOG" || { echo "  no frame loop after 180 s"; return 1; }
  return 0
}

# Tap the menu driver on until a UI scene with buttons is up; the EA modification prompt and any
# dialog are dismissed with Enter first.
wait_menu() {
  for ((n = 0; n < 20; n++)); do
    key f12
    # The game often comes back into the hole it was on: its buttons are the in-game action
    # wheel, and stepping that wheel with the pointer is not a way through a menu - a click on
    # a wheel choice is a throw of a different kind.
    grep -qa "IngameUI" "$LOG" && return 3
    grep -qE "scene '[A-Za-z_]+': [1-9][0-9]* buttons" "$LOG" && return 0
    # "Connection to services could not be established" - the game's own offline way in. The
    # offline menu is the same front end with the same Play button, so a run does not wait on
    # the network: Offline, SOLO, and whatever course the game has selected.
    if grep -qa "SplashScreen/Content/error" "$LOG"; then
      echo "  splash error page; going in through Offline"
      press "OfflineButton" 10 && continue
    fi
    key f12
    sleep 10
  done
  return 1
}

# Boot the game and walk the menus onto a hole. Returns 0 only when the dump says the front end
# is gone; a boot that lands on the splash error page or the offline lobby is a bad boot and the
# caller relaunches rather than navigating a screen no throw can be made from.
enter_hole() {
  on_hole() {
    echo "  the game came up on the hole it was on"
    key_until f12 0 "UI driver mode: off" 5 || return 1
    echo "  scene: $(scene_name)"
    return 0
  }
  grep -qa "IngameUI" "$LOG" && { on_hole; return $?; }
  for n in 1 2 3 4; do key enter; done
  sleep 5
  wait_menu
  rc=$?
  case $rc in
    0) : ;;
    3) on_hole ;;
    2) echo "  booted into the splash error page"; return 2 ;;
    *) echo "  no menu with buttons"; return 1 ;;
  esac
  grep -aE "scene '[A-Za-z_]+': [1-9][0-9]* buttons" "$LOG" | tail -1
  if grep -q "LobbySelectionsContainer\|SplashScreen/Content/error" "$LOG"; then
    echo "  front end is the offline lobby or an error page, not the main menu"
    return 2
  fi
  # The game often comes back into the hole it was on, so the front end is only walked when the
  # dump says the front end is what is up. A course scene names the course (Canon_Park) and its
  # buttons are the in-game action wheel.
  if grep -qa "IngameUI" "$LOG"; then
    echo "  the game came up on a hole already"
    key_until f12 0 "UI driver mode: off" 5 || return 1
    echo "  scene: $(scene_name)"
    return 0
  fi
  press "SideMenu_New/PlayButton  @" 6 || return 1
  key f12; key f12
  if [ -n "$CARD" ]; then
    press "$CARD" 12 || return 1
    key f12; key f12
  else
    echo "  no card asked for; playing the course the screen has selected"
  fi
  press "PlayButton_OnScreenUIKeyButton" 50 || return 1
  sleep 20
  key_until f12 0 "UI driver mode: off" 5 || return 1
  echo "  scene: $(scene_name)$(is_menu_scene && echo ' (still a menu scene; the first throw says)')"
  return 0
}

cp "$REPO/_sandbox/cfg/$NAME.cfg" "$CFG" || { echo "no $NAME.cfg"; exit 1; }
cp "$DLLSRC" "$GAME/BepInEx/plugins/TechDiscInput.Il2Cpp.dll" || { echo "no built dll"; exit 1; }

attempt=0
while :; do
  attempt=$((attempt + 1))
  echo "== launch $attempt of $NAME (tag $TAG, mode $MODE)"
  launch_game || { [ $attempt -ge 3 ] && { echo "== could not boot"; exit 1; }; continue; }
  echo "== startup lines"
  grep -E "Harmony patches applied|WIND:|MEASUREMENT:|TELEMETRY:|TEE:|DISC:|FLIGHT PHYSICS" "$LOG" | tail -10
  enter_hole && break
  echo "== bad boot ($attempt); relaunching"
  shot
  [ $attempt -ge 3 ] && { echo "== could not reach a hole after $attempt launches"; taskkill //F //IM "Disc Golf Masters.exe" >/dev/null 2>&1; exit 1; }
done

echo "== on the hole; throwing rows"
shot

thrown=0
while [ "$thrown" -lt "$MAXT" ]; do
  before_launch=$(count_of "launch: mph")
  before_tel=$(count_of "flight telemetry: row=")
  before_tee=$(count_of "back at the tee")

  focus
  key f9 1200
  thrown=$((thrown + 1))

  if ! wait_more "launch: mph" 30 "$before_launch"; then
    shot
    echo "== no throw; stopping"
    break
  fi
  grep -a "launch: mph" "$LOG" | tail -1
  sleep 2; shot

  if [ -n "${EXPECT_COURSE:-}" ]; then
    got=$(python - "$TELE" "$TAG" <<'PY'
import csv, sys
rows = [r for r in csv.DictReader(open(sys.argv[1], encoding='utf-8')) if r.get('row_id')]
rows = [x for x in rows if x.get('tag') == sys.argv[2]]
print(rows[-1].get('course', '') if rows else '')
PY
)
    if [ -n "$got" ] && [ "$got" != "$EXPECT_COURSE" ]; then
      echo "== landed on course '$got', this dataset is on '$EXPECT_COURSE'; stopping"
      break
    fi
    [ -n "$got" ] && echo "  course: $got"
  fi

  if ! wait_more "flight telemetry: row=" 75 "$before_tel"; then
    shot
    echo "== throw did not finish"
    break
  fi
  grep -a "flight telemetry: row=" "$LOG" | tail -1

  dec=$(python "$AN/after-throw.py" --tag "$TAG" --mode "$MODE" --dir "$AN" --rows-file "$ROWS" --max-retries "$MAXR" --tele "$TELE")
  echo "  $dec"
  case "$dec" in
    NOPULL*) echo "== no telemetry row read; stopping"; break ;;
    DROPPED*) ;;
  esac

  if ! wait_more "back at the tee" 200 "$before_tee"; then
    shot
    echo "== the round did not come back to the tee; stopping"
    break
  fi
done

echo "== throws made: $thrown"
grep -aE "launch: mph|flight telemetry: row=|measurement harness|measurement script: row" "$LOG" | tail -40
taskkill //F //IM "Disc Golf Masters.exe" >/dev/null 2>&1
echo "== done ($NAME / $TAG)"
