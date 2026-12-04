#!/bin/bash
# The driver this dataset runs on: run-measure.sh's session, with the front end of the boot
# that carries the Minoka Springs YELLOW hole walked the way it actually is.
#
#   bash analysis/flight-comparison/explorer-minoka/run-measure-minoka.sh \
#        <cfg-name> <tag> <mode: game|sim> [max-throws]
#
# Everything else - staging the dll and the config into _sandbox/game-full, the throw loop, the
# hole restart, after-throw.py after each throw, the EXPECT_COURSE guard - is the driver in
# ../run-measure.sh, unchanged. What differs is enter_hole:
#
#   This build's front end boots onto the PLAY tab, and that tab *is* the course list: the
#   screen's buttons are the four CourseConditions cards, and no Canvas/.../SideMenu_New/PlayButton
#   row of play modes is on it. run-measure.sh presses that Play row before the card, so on this
#   boot it steps the pointer over a button that is not there and calls the boot bad. Here the
#   Play row is pressed only when the screen's own button dump has it, which keeps the older
#   route (splash error page -> Offline -> the mode list) working too.
#
#   The course card is picked by its pointer text, and the Minoka Springs card is the second one:
#   CARD="CourseLayoutRoot/CourseConditions(Clone)  @(721,775)". Its layout tiers are
#   YELLOW -9, BLUE -9, RED -9, BLACK -9 and YELLOW is the one the page has selected on entry
#   (the other three are locked on this save), so no tier press is needed - see README.md.
#
# Environment (same as run-measure.sh):
#   ROWFILE  the harness row file the plugin reads
#   TELE     the telemetry file to judge throws from
#   CARD     the course card's pointer text (default the Minoka Springs card; "none" plays
#            whatever the front end has selected)
#   MAXR     retries after-throw.py may append per throw (default 3)
#   EXPECT_COURSE  stop the session if the first throw lands on another course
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
SEP='\'
PS="powershell -NoProfile -ExecutionPolicy Bypass -File"

NAME=${1:-M-game-explorer}; TAG=${2:-game-explorer-minoka}; MODE=${3:-game}; MAXT=${4:-40}; MAXR=${MAXR:-3}
PREFIX="M-$MODE-explorer"
ROWS="${ROWFILE:-$AN/explorer-minoka/rows-$MODE-explorer.csv}"
TELE="${TELE:-$AN/data/$TAG.csv}"
CARD="${CARD:-CourseLayoutRoot/CourseConditions(Clone)  @(721,775)}"
[ "$CARD" = "none" ] && CARD=""
SHOTN=0

mkdir -p "$OUTD"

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
  $PS "$SKILL/shot.ps1" -ProcessName "Disc Golf Masters" -Out "${OUTW}${SEP}${PREFIX}-${SHOTN}.png" >/dev/null 2>&1
  echo "  shot ${OUTW}${SEP}${PREFIX}-${SHOTN}.png"
}
count_of() { local n; n=$(grep -c -- "$1" "$LOG" 2>/dev/null); echo "${n:-0}"; }
wait_more() {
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
  grep -aE "scene '[A-Za-z_0-9]+'" "$LOG" 2>/dev/null | tail -1 |
    sed -E "s/.*scene '([A-Za-z_0-9]+)'.*/\1/"
}
# The buttons of the newest dump only - a screen's list, not everything the log has ever listed.
last_dump() {
  local n
  n=$(grep -a -n "scene '[A-Za-z_0-9]*': [0-9]* buttons" "$LOG" 2>/dev/null | tail -1 | cut -d: -f1)
  [ -z "$n" ] && return 1
  tail -n "+$n" "$LOG" | grep -a "button\["
}
dump_has() { last_dump | grep -qF -- "$1"; }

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

is_menu_scene() {
  local s; s=$(scene_name)
  case "$s" in
    MenuBackground|SplashScene|CourseIntroduction|'') return 0 ;;
    *) return 1 ;;
  esac
}

launch_game() {
  powershell -NoProfile -ExecutionPolicy Bypass -File "$REPO/_sandbox/kill-runner.ps1" -Keep "$TAG" 2>/dev/null | tail -2 || true
  taskkill //F //IM "Disc Golf Masters.exe" >/dev/null 2>&1
  sleep 2
  rm -f "$LOG"
  powershell -NoProfile -Command "Start-Process -FilePath '$(cygpath -w "$GAME")\Disc Golf Masters.exe' -ArgumentList '-logFile','$(cygpath -w "$REPO")\_sandbox\player-$PREFIX.log' -WorkingDirectory '$(cygpath -w "$GAME")'" >/dev/null
  for i in $(seq 1 60); do grep -q "frame loop running" "$LOG" 2>/dev/null && break; sleep 3; done
  grep -q "frame loop running" "$LOG" || { echo "  no frame loop after 180 s"; return 1; }
  return 0
}

wait_menu() {
  for ((n = 0; n < 20; n++)); do
    key f12
    grep -qa "IngameUI" "$LOG" && return 3
    grep -qE "scene '[A-Za-z_0-9]+': [1-9][0-9]* buttons" "$LOG" && return 0
    if grep -qa "SplashScreen/Content/error" "$LOG"; then
      echo "  splash error page; going in through Offline"
      press "OfflineButton" 10 && continue
    fi
    key f12
    sleep 10
  done
  return 1
}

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
  grep -aE "scene '[A-Za-z_0-9]+': [1-9][0-9]* buttons" "$LOG" | tail -1
  if grep -qa "LobbySelectionsContainer\|SplashScreen/Content/error" "$LOG"; then
    echo "  front end is the offline lobby or an error page, not the course list"
    return 2
  fi
  if grep -qa "IngameUI" "$LOG"; then
    echo "  the game came up on a hole already"
    key_until f12 0 "UI driver mode: off" 5 || return 1
    echo "  scene: $(scene_name)"
    return 0
  fi
  # The play-mode list only exists on the boot that shows it. On this one the PLAY tab already
  # shows the course cards, so pressing a row that is not there would fail the whole session.
  if dump_has "SideMenu_New/PlayButton"; then
    press "SideMenu_New/PlayButton  @" 6 || return 1
  else
    echo "  no play-mode list on this screen; the PLAY tab is the course list"
  fi
  key f12; key f12
  if [ -n "$CARD" ]; then
    press "$CARD" 12 || return 1
    key f12; key f12
  else
    echo "  no card asked for; playing the course the screen has selected"
  fi
  if ! dump_has "PlayButton_OnScreenUIKeyButton"; then
    echo "  the course page has no Play button; the card press did not open it"
    return 1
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
