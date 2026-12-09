#!/usr/bin/env python3
"""tools/simple-tune/make-files.py - write the rows and the flight requests the simple tune is fitted on.

  python tools/simple-tune/make-files.py

Three files, in this folder:

  releases.csv    the POST /v2/flights requests: the Berg's own flight numbers at every speed the
                  game was thrown at, plus the three spot-check discs at theirs
  rows-base.csv   the game's aerodynamics as installed (`base`), one row per release, so the game's
                  carry-at-speed curve is measured rather than modelled
  rows-extend.csv  the top of the curve, thrown after rows-base.csv: the putter molds at two speeds
                  above the fitted axis, and the spot discs above theirs, because a gain at the top
                  of the axis puts the disc at a speed the game has to have been thrown at for the
                  curve to say anything about it. No flight is asked for the putters' two top speeds;
                  they are curve points, not fitted rows.
  rows-check.csv  the same releases flown on the tuned engine, which is the round that says the
                  gain bought what the fit says it bought

The disc the tune is fitted for is the account's **Berg** - `1/1/0/174`, a Kastaplast putter
(`speed 1, glide 1, turn 0, weight 174`, flightPlate `puddle`) - and the game has no Berg mold: the
prototype list holds DD1, CD1 and Pure, and the bag holds nine molds none of which is a Berg. So
the fit pairs the Berg's flight with the game's two putter molds, thrown at the same releases, and
the disc the polynomial is fitted on is the one of those two that lands closest to the Berg over
the whole speed axis - which is a measurement, not a guess at which putter resembles a Berg.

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
# the Berg's flight, which is the disagreement a single constant cannot cover at both ends.
FIT_SPEEDS = [20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 80, 90, 100]

# How much further the game is thrown than the axis is fitted. A gain of x1.16 on a 100 mph throw
# asks what the mold does at 116 mph, and a carry curve that stops at 100 answers that with its own
# top rather than with a throw. The putters are thrown to 120, the spot discs to 110 over their own
# top of 90.
CURVE_EXTRA = {"JUD": [110, 120], "PUR": [110, 120], "CAP": [100, 110], "EXP": [100, 110],
               "FUS": [100, 110]}

# The Berg, as this account's disc list reports it, and the game's two putter molds - the discs
# that Berg's throw can actually be flown by in this game.
BERG = dict(code="BER", name="Berg", mold_type="Putter", speed=1, glide=1, turn=0, fade=1,
            weight_g=174, dia_m=0.210)
FIT_MOIDS = [
    dict(code="JUD", mold="Judge", numbers="2/4/0/175", speed=2, glide=4, turn=0, fade=0.5,
         mold_type="Putter", weight_g=175, dia_m=0.210),
    dict(code="PUR", mold="Pure", numbers="3/3/-1/175", speed=3, glide=3, turn=-1, fade=1,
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

# The round that throws the tune: speeds inside the fitted axis, one disc per row, the same
# releases the base round flew so the two rounds read against the same flights.
CHECK_ROUND = [("JUD", 25), ("JUD", 40), ("JUD", 55), ("JUD", 70),
               # 20 is the axis's bottom, where the law reads 1.0 and the throw is the game's own
               # speed; 90 is near its top, where the clamp has not yet taken the curve.
               ("PUR", 20), ("PUR", 25), ("PUR", 40), ("PUR", 55), ("PUR", 70), ("PUR", 90),
               ("CAP", 40), ("CAP", 60),
               ("EXP", 40), ("EXP", 60),
               ("FUS", 40), ("FUS", 60)]


def rpm(mph):
    return round(mph * RPM_PER_MPH, 1)


def release_line(d, mph):
    return ",".join([
        "%s-%g" % (d["code"], mph), d.get("name") or d["mold"], d["mold_type"],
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
        "# BER rows ask for the account's Berg - 1/1/0/174 - because that is the disc the tune is",
        "# fitted for; the game has no Berg mold, so its two putter molds are thrown at these same",
        "# releases and the closest one over the whole speed axis is the disc the fit is read on.",
        "# CAP/EXP/FUS rows ask for the game's own disc numbers, and are the spot check the tune is",
        "# then read against. The spot discs are asked for two speeds above the speeds they are read",
        "# at, so that a gain's product at their top is a speed the game was thrown at.",
        "#",
        "# `fade` is carried because a request without it was modelled as fade 3, which is what put",
        "# a fade-0 disc 74 m over. It is not sent to the endpoint: the flight body takes speed,",
        "# glide, turn and weight only.",
        "id,disc,mold_type,speed,glide,turn,fade,weight_g,dia_m,mph,rpm,launchAngle,hyzerAngle,noseAngle,wobble,forehand,lefty",
    ]
    for mph in FIT_SPEEDS:
        releases.append(release_line(BERG, mph))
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
        "# not by those four, and they are written so a reader can see which disc each row is.",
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

    by_code = {d["code"]: d for d in FIT_MOIDS + CHECK_DISCS}
    extend = [
        "# The top of the carry curve, thrown after rows-base.csv. `engine base` again: these are",
        "# curve points, so the mold's carry at a speed above the fitted axis is the game's own.",
        "# CAP-90-retry is the Captain thrown again because its first throw met 18 trees and the",
        "# harness discarded it, which is the driving range's own line rather than the throw.",
        "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
    ]
    seq = 1
    extend.append(row_line(seq, "CAP", 90, by_code["CAP"]["numbers"], "Captain", "base")
                  .replace(",CAP-90,", ",CAP-90-retry,"))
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


if __name__ == "__main__":
    main()
