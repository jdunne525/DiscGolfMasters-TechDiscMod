#!/bin/bash
# run-refit.sh - the throwing route of plans\wind-refit-on-a-path.md, at both tees.
#
#   bash analysis/flight-comparison/wind-refit/run-refit.sh a-head
#   bash analysis/flight-comparison/wind-refit/run-refit.sh a-tail
#   bash analysis/flight-comparison/wind-refit/run-refit.sh a-cross
#   bash analysis/flight-comparison/wind-refit/run-refit.sh a-oblique
#   bash analysis/flight-comparison/wind-refit/run-refit.sh a-stopgap
#   bash analysis/flight-comparison/wind-refit/run-refit.sh b-head
#   bash analysis/flight-comparison/wind-refit/run-refit.sh b-tail
#   bash analysis/flight-comparison/wind-refit/run-refit.sh b-cross
#   bash analysis/flight-comparison/wind-refit/run-refit.sh b-oblique
#
# `a` is tee A, Minoka Springs YELLOW 1 on the Explorer baseline release; `b` is tee B, the
# Driving Range on the Captain release of ../acceptance-dr-1.csv. Each is one cell group of the
# plan's 14 cells per disc per tee, so a session is 15 rows (9 for the oblique group) rather than
# the whole tee, and a disagreement between two groups has an owner. README.md says what each group
# is for and what the gate scores.
#
# Tee A hands off to ../wind-minoka/run-wind.sh, which already stages its config into
# _sandbox/cfg/, walks the front end onto the Minoka YELLOW tee and throws with `--max-retries 0`;
# the five new variants there (head, tail, cross, oblique, stopgap) are this plan's cells.
#
# Tee B is the Driving Range, and the range's route is scratch by design:
# _sandbox/dr-range.sh stages the config and walks the dialogs and the menus onto the field, and
# _sandbox/throw-loop.sh throws once the game sits on it. Both read _sandbox/cfg/, so this script
# copies cfg/R-refit-b-<cells>.cfg there first. The field is reached through Debug.DrivingRangeOnHole,
# which puts the flat field on whatever hole is loaded - no card needle is needed, and none of this
# copies Minoka's pixel coordinates. What tee B's first session has to prove, before any curve is
# read from it, is that a named wind reaches the course whose own condition is Calm: the calm pair
# and the named rows must show `wind_samples_named == wind_samples_asked`.
#
# Close the game first. The drivers kill it, and a running game rewrites its config when it exits.
# The desktop has to be unlocked and the game's window foregroundable: every injected key goes to
# whatever holds the foreground, and a session that starts against LockApp.exe loses the game.
set -u
REPO=/g/work/git/DiscGolfMasters_TechDiscMod
HERE=$REPO/analysis/flight-comparison/wind-refit
AN=$REPO/analysis/flight-comparison
GAME=$REPO/_sandbox/game-full

GROUP=${1:-}
case "$GROUP" in
  a-head)    exec bash "$AN/wind-minoka/run-wind.sh" head ;;
  a-tail)    exec bash "$AN/wind-minoka/run-wind.sh" tail ;;
  a-cross)   exec bash "$AN/wind-minoka/run-wind.sh" cross ;;
  a-oblique) exec bash "$AN/wind-minoka/run-wind.sh" oblique ;;
  a-stopgap) exec bash "$AN/wind-minoka/run-wind.sh" stopgap ;;
  b-head)    CELLS=head; MAXT=15 ;;
  b-tail)    CELLS=tail; MAXT=15 ;;
  b-cross)   CELLS=cross; MAXT=15 ;;
  b-oblique) CELLS=oblique; MAXT=9 ;;
  *) echo "group is a-head, a-tail, a-cross, a-oblique, a-stopgap, b-head, b-tail, b-cross or b-oblique (got '$GROUP')"; exit 1 ;;
esac

NAME=R-refit-b-$CELLS
TAG=wind-refit-b-$CELLS
ROWS=$HERE/rows-b-$CELLS.csv
TELE=$AN/data/$TAG.csv
CFGNAME=$NAME

[ -f "$HERE/cfg/$NAME.cfg" ] || { echo "no $HERE/cfg/$NAME.cfg"; exit 1; }
[ -f "$HERE/rows-b-$CELLS.csv" ] || { echo "no $ROWS"; exit 1; }
mkdir -p "$REPO/_sandbox/cfg" "$AN/data"
cp "$HERE/cfg/$NAME.cfg" "$REPO/_sandbox/cfg/$CFGNAME.cfg" || { echo "could not stage the config"; exit 1; }
rm -f "$TELE"

# Onto the field. dr-range.sh presses the dialogs and walks the front end; it does not throw.
bash "$REPO/_sandbox/dr-range.sh" "$CFGNAME" "DR-$CELLS" || {
  echo "the menu route did not reach a hole. Reach it by hand with the tools in" \
       "drive-game-from-screenshots (a screenshot, a click at its coordinates), then run:"
  echo "  ROWFILE=$ROWS TELE=$TELE MAXR=0 bash _sandbox/throw-loop.sh $CFGNAME $TAG sim $MAXT"
  exit 1
}

# The throw loop throws into the game that is up, so the navigation above survives it.
ROWFILE="$ROWS" TELE="$TELE" MAXR=0 bash "$REPO/_sandbox/throw-loop.sh" "$CFGNAME" "$TAG" sim "$MAXT"

echo "rows: $TELE"
echo "Score them against plans\\wind-refit-on-a-path.md's gate, then read README.md's fit table."
