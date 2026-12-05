#!/bin/bash
# run-wind.sh - the three wind sessions of this folder, on the Minoka driver.
#
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh main
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh damped
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh off
#
# Each variant is a config in cfg/ and a row file beside this script, and README.md says what the
# session measures:
#
#   main    SimulatedFlightWind on, WindStrength 1, WindDragFraction 1, no Debug.WindOverride -
#           12 rows, calm/head/tail/cross on both engines plus a repeat and a doubled crosswind.
#           -> ../data/wind-minoka.csv
#   damped  the same four sim throws with WindDragFraction 0.35, the value that lands a headwind's
#           carry loss near the game's. -> ../data/wind-minoka-damped.csv
#   off     the option OFF with Debug.WindOverride armed and a row naming its own wind, to show a
#           simulated path flies the calm path it was given. -> ../data/wind-minoka-off.csv
#
# The config is staged into _sandbox/cfg/ because that is where the driver reads it from; the
# dll is staged by the driver itself from src\TechDiscInput.Il2Cpp\bin\Release. Close the game
# first: the driver kills it, and a running game rewrites its config when it exits.
#
# `--max-retries 0` on all three: a throw that met something is dropped and said, not re-aimed,
# because these sessions compare winds at one tee, not aims.
set -u
REPO=/g/work/git/DiscGolfMasters_TechDiscMod
AN=$REPO/analysis/flight-comparison
HERE=$AN/wind-minoka

VARIANT=${1:-main}
case "$VARIANT" in
  main)   NAME=W-wind;         TAG=wind-minoka;          ROWS=rows-wind.csv;        MAXT=12 ;;
  damped) NAME=W-wind-damped;  TAG=wind-minoka-damped;   ROWS=rows-wind-damped.csv; MAXT=4 ;;
  off)    NAME=W-wind-off;     TAG=wind-minoka-off;      ROWS=rows-wind-off.csv;    MAXT=3 ;;
  *) echo "variant is main, damped or off (got '$VARIANT')"; exit 1 ;;
esac

[ -f "$HERE/cfg/$NAME.cfg" ] || { echo "no $HERE/cfg/$NAME.cfg"; exit 1; }
mkdir -p "$REPO/_sandbox/cfg"
cp "$HERE/cfg/$NAME.cfg" "$REPO/_sandbox/cfg/$NAME.cfg" || { echo "could not stage the config"; exit 1; }

export ROWFILE="$HERE/$ROWS"
export TELE="$AN/data/$TAG.csv"
export CARD='CourseLayoutRoot/CourseConditions(Clone)  @(721,775)'
export MAXR=0
export EXPECT_COURSE=Yellow
rm -f "$TELE"
bash "$AN/explorer-minoka/run-measure-minoka.sh" "$NAME" "$TAG" sim "$MAXT"
