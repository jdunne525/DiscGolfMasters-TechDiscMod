#!/bin/bash
# drive-to-hole.sh - start the modded game copy, walk the menus with the plugin's
# UI driver (F12 dump, F9 pointer step, F10 press), and fire one scripted throw on
# the tee box. Everything it does is visible in BepInEx/LogOutput.log.
set -u

REPO=/g/work/git/DiscGolfMasters_TechDiscMod
GAME=$REPO/_sandbox/game-full
# The log of the game this script starts. game-full's own doorstop_config.ini points inside
# game-full - the setup program rewrote it when it was used as the install test - so that is the
# folder the launched process loads from and writes to; reading a deploy folder's log instead waits
# on a file that never advances and reports "plugin frame loop never ran" for a game that is up.
LOG=$GAME/BepInEx/LogOutput.log
SKILL=/g/work/git/pithagoras/data/agent-home/skills/drive-game-from-screenshots/scripts
IDX=$REPO/tools/ui-index.py
OUT=/c/Users/Joe/AppData/Local/Temp

key() {  # key <combo> [holdMs]
  if [ $# -ge 2 ]; then
    powershell -NoProfile -ExecutionPolicy Bypass -File "$SKILL/input.ps1" \
      -ProcessName "Disc Golf Masters" -Combo "$1" -HoldMs "$2" >/dev/null 2>&1
  else
    powershell -NoProfile -ExecutionPolicy Bypass -File "$SKILL/input.ps1" \
      -ProcessName "Disc Golf Masters" -Combo "$1" >/dev/null 2>&1
  fi
  sleep 0.5
}

shot() {
  powershell -NoProfile -ExecutionPolicy Bypass -File "$SKILL/shot.ps1" \
    -ProcessName "Disc Golf Masters" -Out "C:\\Users\\Joe\\AppData\\Local\\Temp\\$1" >/dev/null 2>&1
}

# index of the first button whose dumped line contains $1, within the last dump
index_of() { python "$IDX" "$LOG" "$1"; }

# step the pointer to that button and press it; $2 = seconds to wait afterwards
press() {
  local i
  i=$(index_of "$1")
  if [ "$i" = "-1" ]; then echo "NOT FOUND: $1"; return 1; fi
  echo "target '$1' -> index $i"
  for ((n = 0; n < i; n++)); do key f9; done
  key f10
  sleep "$2"
  shot "$3"
}

rm -f "$LOG" "$OUT"/drive-*.png
powershell -NoProfile -Command "Start-Process -FilePath 'G:\work\git\DiscGolfMasters_TechDiscMod\_sandbox\game-full\Disc Golf Masters.exe' -ArgumentList '-logFile','G:\work\git\DiscGolfMasters_TechDiscMod\_sandbox\player-drive3.log' -WorkingDirectory 'G:\work\git\DiscGolfMasters_TechDiscMod\_sandbox\game-full'" >/dev/null
echo "launching..."; sleep 55
grep -q "frame loop running" "$LOG" || { echo "plugin frame loop never ran"; exit 1; }

key f12                     # UI driver mode on, first dump
press "SideMenu_New/PlayButton  @" 6 drive-1-menu.png
key f12; key f12            # re-dump the course list
press "CourseLayoutRoot/CourseConditions(Clone)  @(274" 12 drive-2-course.png
key f12; key f12            # re-dump the layout page
press "PlayButton_OnScreenUIKeyButton" 50 drive-3-loaded.png

echo "--- tee box; leave UI mode, then F10 tap = sample logging, F9 hold = throw ---"
key f12          # UI driver off
key f10          # sample logging on
key f10 900      # launch override on (nose / spin / wobble / speed from config)
key f9 1200      # scripted throw
# the flight takes ~10 s, then the game advances the lie; wait for the landing line
for ((n = 0; n < 30; n++)); do
  grep -q "throw landed" "$LOG" && break
  sleep 2
done
sleep 4
shot 4-landing.png
grep -E "scripted throw|hook:|launch:|throw landed|power input|override|pointer|UI click|scene '" "$LOG" | grep -v "pointer" | tail -30
