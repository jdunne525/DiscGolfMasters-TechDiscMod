#!/usr/bin/env python3
"""tools/simple-tune/make-files.py - write the rows and the flight requests the simple tune is fitted on.

OBSOLETE with the engine it feeds: the rows are thrown on `base` and asked as TechDisc flights to
fit the speed gain of `SimpleTunedBaseGame`, which this build no longer has.

  python tools/simple-tune/make-files.py

The files, in this folder:

  releases.csv    the POST /v2/flights requests: every disc here at its own flight numbers, at every
                  speed the game was thrown at
  rows-base.csv   the game's aerodynamics as installed (`base`), one row per release, so the game's
                  carry-at-speed curve is measured rather than modelled
  rows-extend.csv  the top of the curve, thrown after rows-base.csv: the putter molds at two speeds
                  above the fitted axis, and the spot discs above theirs, because a gain at the top
                  of the axis puts the disc at a speed the game has to have been thrown at for the
                  curve to say anything about it. No flight is asked for the putters' two top speeds;
                  they are curve points, not fitted rows.
  rows-check.csv  the same releases flown on the tuned engine, which is the round that says the
                  gain bought what the fit says it bought
  rows-retry.csv  the releases a round lost and threw again, at the speed they asked for

The disc the tune is fitted for is the game's **Pure** mold - `3/3/-1/175`, read back from a
throw's `mold_*` columns rather than from a label - and TechDisc is asked for a disc with **those
same numbers**. One disc on both sides of the comparison: a 3-speed putter's game throw scored
against a 3-speed putter's flight, so what a row leaves over is the game's speed scale and not the
difference between two different molds. Each spot-check disc is asked the same way, each for its
own numbers; none of them is scored against another disc's flight, because a gain fitted by
comparing two different discs answers for neither of them.

The endpoint takes speed, glide, turn and weight, so `fade` is written in the release file for the
reader and is not sent - see the note in releases.csv. What the servers model beyond those four,
including the fade and the plastic, is their model of the same flight numbers, not a second disc.

The release shape is the roster's, held identical for every row: launch 8 degrees, nose 0, hyzer 0,
aim straight down the Driving Range's line, named still air, spin welded to the speed at the
measured 20.32 rpm per mph. One variable per row - the mph - because a speed scalar is the only
thing this engine moves.
"""

import os

HERE = os.path.dirname(os.path.abspath(__file__))

RPM_PER_MPH = 20.32          # measured: the game welds 53.1 mph -> 1079.3 rpm
LAUNCH_DEG = 8.0
NOSE_DEG = 0.0               # the game's sign, and 0 either way
HYZER_DEG = 0.0
AIM_DEG = 0.0
CALM = "0/0/0"               # a named still air, not an empty column

# The speed axis. Every 5 mph from 20 to 70, then 80, 90 and 100: a putter thrown at 20 mph is the
# low end of what a Tech Disc reports, and the high end is where the game's putter stalls against
# its own flight, which is the disagreement a single constant cannot cover at both ends.
FIT_SPEEDS = [20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 80, 90, 100]

# Which of the fitted molds the gain is fitted on, and said to be fitted on. The Pure mold is the
# game's own putter at the numbers a Tech Disc disc is asked with, so it is the disc both sides of
# the comparison are the same disc; the fit is read on it and the other molds are read against it
# as a spot check.
FIT_CODE = "PUR"

# How much further the game is thrown than the axis is fitted. A gain of x1.18 on a 100 mph throw
# asks what the mold does at 118 mph, and a carry curve that stops at 100 answers that with its own
# top rather than with a throw. The putters are thrown to 120, the spot discs to 110 over their own
# top of 90.
CURVE_EXTRA = {"JUD": [110, 120], "PUR": [110, 120], "CAP": [100, 110], "EXP": [100, 110],
               "FUS": [100, 110]}

# The game's own molds, each with the flight numbers the game flies it with - read from the
# telemetry's mold_* columns of the throws, which is the game saying its mold's numbers rather
# than a label repeating what the row asked for.
FIT_MOIDS = [
    dict(code="PUR", mold="Pure", numbers="3/3/-1/175", speed=3, glide=3, turn=-1, fade=1,
         mold_type="Putter", weight_g=175, dia_m=0.210),
    # The second putter, thrown over the whole axis too: a law fitted on one mold is read on the
    # other mold of the same class, which is the nearest spot check to the fitted disc.
    dict(code="JUD", mold="Judge", numbers="2/4/0/175", speed=2, glide=4, turn=0, fade=0.5,
         mold_type="Putter", weight_g=175, dia_m=0.210),
]

# The spot check: three discs across the game's speed range, thrown at seven speeds each, against
# their own flight numbers. Same release shape, so the only difference between a row and its
# target is the disc and the mph.
CHECK_SPEEDS = [30, 40, 50, 60, 70, 80, 90]
CHECK_DISCS = [
    dict(code="CAP", mold="Captain", numbers="13/5/-2/175", speed=13, glide=5, turn=-2, fade=2,
         mold_type="DistanceDriver", weight_g=175, dia_m=0.210),
    dict(code="EXP", mold="Explorer", numbers="7/5/0/175", speed=7, glide=5, turn=0, fade=2,
         mold_type="FairwayDriver", weight_g=175, dia_m=0.210),
    dict(code="FUS", mold="Fuse", numbers="5/6/-1/175", speed=5, glide=6, turn=-1, fade=0,
         mold_type="Midrange", weight_g=175, dia_m=0.210),
]

ALL_MOIDS = FIT_MOIDS + CHECK_DISCS

# Releases the base round lost, thrown on the extension round: a swing that started before the
# disc was armed leaves no telemetry row (PUR-20, the session's first throw), and a throw that met
# the driving range's own basket is discarded as a hit rather than read as a carry (JUD-55).
RETRIES = [("PUR", 20), ("JUD", 55)]

# The two curve points the extension round lost: both of the Captain's throws above the speeds it
# is read at met foliage, and the harness discards a throw that brushed trees rather than reading
# the carry off it. They are thrown on their own round so the round's file says what it threw.
RETRY2 = [("CAP", 100), ("CAP", 110)]

# The round that throws the tune: speeds inside the fitted axis, one disc per row, the same
# releases the base round flew so the two rounds read against the same flights.
CHECK_ROUND = [("PUR", 20), ("PUR", 25), ("PUR", 40), ("PUR", 55), ("PUR", 70), ("PUR", 90),
               # The other putter over the same speeds: the gain is one law on every disc, so the
               # round that judges it throws the disc it was fitted on and the disc nearest it.
               ("JUD", 25), ("JUD", 40), ("JUD", 55), ("JUD", 70),
               ("CAP", 40), ("CAP", 60),
               ("EXP", 40), ("EXP", 60),
               ("FUS", 40), ("FUS", 60)]


def rpm(mph):
    return round(mph * RPM_PER_MPH, 1)


def release_line(d, mph):
    return ",".join([
        "%s-%g" % (d["code"], mph), d["mold"], d["mold_type"],
        "%g" % d["speed"], "%g" % d["glide"], "%g" % d["turn"], "%g" % d["fade"],
        "%g" % d["weight_g"], "%g" % d["dia_m"], "%g" % mph, "%g" % rpm(mph),
        "%g" % LAUNCH_DEG, "%g" % HYZER_DEG, "%g" % NOSE_DEG, "0", "false", "false"])


def row_line(seq, code, mph, numbers, mold, engine):
    return "%d,%s-%g,game,%g,%g,%g,%g,%g,%g,%s,%s,%s,%s" % (
        seq, code, mph, mph, rpm(mph), HYZER_DEG, NOSE_DEG, LAUNCH_DEG, AIM_DEG,
        numbers, CALM, mold, engine)


def write(path, lines):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print("wrote %s (%d rows)" % (path, len([l for l in lines if l and not l.startswith("#")])))


def main():
    releases = [
        "# The releases the simple tune is fitted on: launch 8, nose 0, hyzer 0, spin welded to the",
        "# speed at 20.32 rpm per mph, the Driving Range's own line.",
        "#",
        "# Every row asks for the disc that row is thrown with, at that mold's own numbers: PUR rows",
        "# ask for a 3/3/-1/175 disc because the game's Pure mold is a 3/3/-1/175 disc, and the same",
        "# for JUD/CAP/EXP/FUS. That is the whole point of the file - the game's throw is scored",
        "# against the flight of the numbers that throw's mold carries, and not against some other",
        "# disc's flight.",
        "# PUR and JUD are asked at every speed on the fitted axis; CAP/EXP/FUS at the seven speeds",
        "# they are read at, plus two speeds above, so that a gain's product at their top is a speed",
        "# the flight was asked at.",
        "#",
        "# `fade` is carried because a request without it was modelled as fade 3, which is what put",
        "# a fade-0 disc 74 m over. It is not sent to the endpoint: the flight body takes speed,",
        "# glide, turn and weight only, so what the servers do with a fade is their model of these",
        "# flight numbers rather than a second disc.",
        "id,disc,mold_type,speed,glide,turn,fade,weight_g,dia_m,mph,rpm,launchAngle,hyzerAngle,noseAngle,wobble,forehand,lefty",
    ]
    for d in FIT_MOIDS:
        for mph in FIT_SPEEDS:
            releases.append(release_line(d, mph))
    for d in CHECK_DISCS:
        for mph in CHECK_SPEEDS + CURVE_EXTRA[d["code"]]:
            releases.append(release_line(d, mph))
    write(os.path.join(HERE, "releases.csv"), releases)

    base = [
        "# The game's aerodynamics as installed, at every speed the fit reads: 49 throws on the",
        "# Driving Range's flat field in named still air, one row per release. `engine base` is",
        "# deliberate - the curve being measured is the game's carry at a speed, and the tune's",
        "# scale is what is fitted from it, so the rows must fly the unmodified engine.",
        "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
        "# `noseDeg` is the game's sign (positive nose down); launch 8 with",
        "# Debug.LaunchAngleMode = Replace so the row's 8 degrees is the whole release angle.",
        "# The flightNumbers column names each mold's own numbers; a game row is flown by the mold,",
        "# not by those four, and they are written so a reader can see which disc each row is. The",
        "# telemetry answers the mold's numbers back in its mold_* columns, which is where the",
        "# releases file takes them from.",
    ]
    seq = 1
    for d in FIT_MOIDS:
        for mph in FIT_SPEEDS:
            base.append(row_line(seq, d["code"], mph, d["numbers"], d["mold"], "base"))
            seq += 1
    for d in CHECK_DISCS:
        for mph in CHECK_SPEEDS:
            base.append(row_line(seq, d["code"], mph, d["numbers"], d["mold"], "base"))
            seq += 1
    write(os.path.join(HERE, "rows-base.csv"), base)

    by_code = {d["code"]: d for d in ALL_MOIDS}
    extend = [
        "# The top of the carry curve, thrown after rows-base.csv. `engine base` again: these are",
        "# curve points, so the mold's carry at a speed above the fitted axis is the game's own.",
        "#",
        "# The `*-retry` rows are releases thrown again because the base round lost them: a throw",
        "# that met something is discarded by the harness, and a swing made before the disc was",
        "# armed leaves no telemetry row at all. Both are the same release, so the retry stands for",
        "# it - the id keeps the speed it asked for and only the `-retry` suffix is added. This",
        "# round's are PUR-20-retry, the session's first swing, which was thrown before the disc was",
        "# armed, and JUD-55-retry, which met the driving range's own basket.",
        "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
    ]
    seq = 1
    for code, mph in RETRIES:
        d = by_code[code]
        extend.append(row_line(seq, code, mph, d["numbers"], d["mold"], "base")
                      .replace("%s-%g," % (code, mph), "%s-%g-retry," % (code, mph)))
        seq += 1
    for code, speeds in CURVE_EXTRA.items():
        for mph in speeds:
            extend.append(row_line(seq, code, mph, by_code[code]["numbers"],
                                   by_code[code]["mold"], "base"))
            seq += 1
    write(os.path.join(HERE, "rows-extend.csv"), extend)

    check = [
        "# The same releases flown on the tune (`engine simpletuned`), so the round that judges the",
        "# polynomial throws the polynomial rather than a prediction of it. Each row's speed is a",
        "# speed inside the fitted axis; the engine moves it from there.",
        "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
    ]
    seq = 1
    for code, mph in CHECK_ROUND:
        d = by_code[code]
        check.append(row_line(seq, code, mph, d["numbers"], d["mold"], "simpletuned"))
        seq += 1
    write(os.path.join(HERE, "rows-check.csv"), check)

    retry = [
        "# The curve points the extension round lost: both of the Captain's throws above the speeds",
        "# it is read at met foliage, and the harness discards a throw that brushed trees rather than",
        "# reading a carry off it. `engine base` - they are curve points, the mold's own carry at a",
        "# speed. The `-retry` id says which release they stand for; the speed they asked for is the",
        "# one the id names. Thrown once: CAP-100-retry came back clean and CAP-110-retry met foliage",
        "# again, so the Captain's curve is read to 100 mph and nothing above it is claimed for it.",
        "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
    ]
    seq = 1
    for code, mph in RETRY2:
        d = by_code[code]
        retry.append(row_line(seq, code, mph, d["numbers"], d["mold"], "base")
                     .replace("%s-%g," % (code, mph), "%s-%g-retry," % (code, mph)))
        seq += 1
    write(os.path.join(HERE, "rows-retry.csv"), retry)


if __name__ == "__main__":
    main()
