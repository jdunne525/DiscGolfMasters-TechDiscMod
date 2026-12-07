#!/bin/bash
# run-wind.sh - the three wind sessions of this folder, on the Minoka driver.
#
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh main
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh damped
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh off
#   bash analysis/flight-comparison/wind-minoka/run-wind.sh head   (and tail, cross, oblique, stopgap)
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
# The four fit variants are tee A of plans\wind-refit-on-a-path.md - the same tee and the same
# Explorer release line, one cell group each, at strength 1 with the drag half read through the
# fitted shape (TechDisc.WindDragShape = Fitted) and the push half held at 1:
#
#   head    along-line air at -2.5, -5, -7.5, -10 m/s, two sim throws and one `game` reference each,
#           plus the file's own calm pair. -> ../data/wind-refit-a-head.csv
#   tail    the same four speeds with the air driving the disc. -> ../data/wind-refit-a-tail.csv
#   cross   across at +-5 and +-10 m/s, the push half's cells. -> ../data/wind-refit-a-cross.csv
#   oblique along -3.5 with across +3.5, and along +3.5 with across +3.5 - the cells that say which
#           half of the term a disagreement came from. -> ../data/wind-refit-a-oblique.csv
#   stopgap the 0.5 play default's own rows (Shipped shape, strength 0.5, no game rows), which are
#           the figures plans\wind-refit-on-a-path.md had only inferred. -> ../data/wind-refit-a-stopgap.csv
#
# Tee B - the Driving Range, the Captain - is ../wind-refit/run-refit.sh, which throws these same
# cell groups on the flat field. ../wind-refit/README.md is the fit and its residuals; neither tee
# has been thrown under this plan yet, and until both have, the fitted shape is not the default.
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
  main)     NAME=W-wind;      TAG=wind-minoka;          ROWS=rows-wind.csv;        MAXT=12 ;;
  damped)   NAME=W-wind-damped; TAG=wind-minoka-damped; ROWS=rows-wind-damped.csv; MAXT=4 ;;
  off)      NAME=W-wind-off;  TAG=wind-minoka-off;      ROWS=rows-wind-off.csv;    MAXT=3 ;;
  head)     NAME=W-head;      TAG=wind-refit-a-head;    ROWS=rows-head.csv;        MAXT=15 ;;
  tail)     NAME=W-tail;      TAG=wind-refit-a-tail;    ROWS=rows-tail.csv;        MAXT=15 ;;
  cross)    NAME=W-cross;     TAG=wind-refit-a-cross;   ROWS=rows-cross.csv;       MAXT=15 ;;
  oblique)  NAME=W-oblique;   TAG=wind-refit-a-oblique; ROWS=rows-oblique.csv;     MAXT=9 ;;
  stopgap)  NAME=W-stopgap;   TAG=wind-refit-a-stopgap; ROWS=rows-stopgap.csv;     MAXT=10 ;;
  *) echo "variant is main, damped, off, head, tail, cross, oblique or stopgap (got '$VARIANT')"; exit 1 ;;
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
