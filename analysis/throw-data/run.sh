#!/bin/bash
# run.sh - throw the sweep again in the shipped game, with nobody at the machine.
#
#   bash analysis/throw-data/run.sh
#
# Stages the built plugin and this folder's run.cfg into _sandbox/game-full, launches the game,
# and waits for the plugin's auto-run to say it is done. The run itself is MeasurementRun.cs:
# Debug.MeasurementAutoRun presses the game's own menu buttons from inside the process - no key
# and no pointer, so a locked workstation is not in the way - plays the Driving Range card, and
# then throws one row of rows.csv per throw, waiting between them for the round to come back to
# the tee. The answer is sweep.csv, one telemetry row per throw; tables.py reads it.
#
# Boot here is slow (~100 s to the frame loop) and 27 throws at ~30 s each, so this waits
# ~20 minutes. The plugin log is _sandbox/game-full/BepInEx/LogOutput.log: `field built` says the
# range's field is under the round, `auto-run: done` says the rows ran out.
set -eu

REPO="$(cd "$(dirname "$0")/../.." && pwd)"
GAME="$REPO/_sandbox/game-full"
DATA="$REPO/analysis/throw-data"
LOG="$GAME/BepInEx/LogOutput.log"

taskkill //F //IM "Disc Golf Masters.exe" >/dev/null 2>&1 || true
sleep 2

cp "$REPO/src/TechDiscInput.Il2Cpp/bin/Release/net6.0/TechDiscInput.Il2Cpp.dll" "$GAME/BepInEx/plugins/"
cp "$REPO/analysis/tuned-physics/tuned-flight.cfg" "$GAME/BepInEx/plugins/"
python "$DATA/make-cfg.py"
cp "$DATA/run.cfg" "$GAME/BepInEx/config/com.techdisc.input.cfg"

mv "$LOG" "$LOG.previous" 2>/dev/null || true
rm -f "$DATA/sweep.csv"

# PowerShell takes Windows paths, and bash gives /g/... to it, which is a path PowerShell
# cannot find - the same command reads as a valid one in bash and fails with
# DirectoryNotFoundException in PowerShell.
GAMEW="$(cd "$GAME" && pwd -W)"
DATAW="$(cd "$DATA" && pwd -W)"
powershell -NoProfile -Command "Start-Process -FilePath '$GAMEW\Disc Golf Masters.exe' -ArgumentList '-logFile','$DATAW\player.log' -WorkingDirectory '$GAMEW'"

# Poll rather than sleep: the boot has gone past 100 s on this machine, and a driver that gives
# up early reports a dead run for a game that was still loading.
for i in $(seq 1 80); do
  sleep 15
  if [ -f "$LOG" ] && grep -q "auto-run: done" "$LOG"; then break; fi
  if [ -f "$LOG" ] && grep -q "auto-run: stopped" "$LOG"; then
    echo "the auto-run stopped before reaching a tee; read $LOG"
    exit 1
  fi
done

echo "rows thrown: $(grep -c 'measurement script: row' "$LOG" || true)"
echo "telemetry rows: $(grep -c 'flight telemetry: row=' "$LOG" || true)"
echo "field built: $(grep -c 'field built' "$LOG" || true)"
if [ -f "$DATA/sweep.csv" ]; then python "$DATA/tables.py" "$DATA/sweep.csv" | head -20; fi

# The scratch game is left on normal play: a launch of it afterwards should not throw discs by
# itself. The sweep's own config is this folder's run.cfg, and make-cfg.py writes it again.
cp "$REPO/tools/normal-play.cfg" "$GAME/BepInEx/config/com.techdisc.input.cfg"
