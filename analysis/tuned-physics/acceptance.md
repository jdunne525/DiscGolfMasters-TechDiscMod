# The acceptance test: does a tuned disc land within 5 m of its Tech Disc flight, in the game

[../../plans/tuned-flight-within-5m.md](../../plans/tuned-flight-within-5m.md) is the requirement.
It is not a cost and not a mean: `TechDisc.TunedFlight` on, the hole's wind off, the game's **first
touch** of the ground within **5 m** of the Tech Disc flight on carry and within **5 m** sideways,
on more than one disc, and the **worst row** has to be inside that - a row at 9 m fails the round
however good the average is. Measured in the shipped game, not in the tuner.

**It passes.** Round 6, below: 18 clean throws over three discs, worst carry 3.99 m, worst
sideways 2.98 m. And it passes on the Driving Range, where the throws are faster and lean harder
than round 6 ever asked: round dr-1 below, 10 throws at 65-100 mph with hyzer -15, 0 and +15,
worst carry 4.80 m, worst sideways 4.08 m.

## How a throw is scored

The harness (`_sandbox\acceptance.py`, scratch, not in git) throws on **Minoka Springs YELLOW 1**
with aim +136 deg - the band that hole holds without trees or penalties, found by a 10-throw sweep -
with `Debug.NoWind` on, `Debug.FixDisc` pinning one mold, and `TechDisc.TunedFlight` on. Six
releases per disc, the same matrix the fit was fitted to:

| disc | mold | releases |
|---|---|---|
| Captain | DistanceDriver 13/5/-2/2 | 40 and 55 mph at hyzer 0, 45 mph at hyzer +10 and -10, 40 mph nose +10, 50 mph nose +10 |
| Explorer | FairwayDriver 7/5/0/2 | 40/45/55 mph, hyzer 0/+10/-10 |
| Fuse | Midrange 5/6/-1/0 | 40/55/65 mph, hyzer 0/+10/-10 |

Spin is the measured ratio (~20.3 rpm per mph) unless the row states its own. Each throw writes a
`Debug.RecordFlight` telemetry row (`analysis\flight-comparison\data\acc-<disc>-rN.csv`), whose
`carry`/`right` are the disc's **first touch** along and across the aim line, and its
`touch_below` - the height below the release that touch happened at.

The Tech Disc side is the saved `/v2/flights` path of that release, read at *that throw's own*
touch height (`tools\techdisc-flights.py --targets --depths`). That is not a refinement: the path
asked for a ground 5 m under the release, the game's disc met fairway about 1 m under it, and read
at the flat plane the carries differ by metres before either engine is blamed.

A throw that hits a tree, leaves or a penalty is `DISCARDED`, not scored - a flight into a wood is
not a flight to fit against. A round is only a pass when every row is clean *and* every clean row
is inside 5 m on both numbers.

## The rounds

| round | clean | worst carry | worst sideways | what changed before it |
|---|---|---|---|---|
| 1 | 11/18 | 12.96 m | 4.97 m | the plan's diagnosis: the game was given stage 2 alone while stage 2 had been fitted composed with stage 1, and the targets were read at a flat plane |
| 2 | 18/18 | 16.55 m | 8.06 m | whole edit in one file, per mold; targets read at each row's depth |
| 3 | 18/18 | 23.06 m | 11.01 m | curve capture in the fit (`--curves`), refit |
| 4 | 18/18 | 26.14 m | 12.27 m | carry weighted like sideways in the cost; the harness moving its own targets by the last round's gap |
| 5 | 18/18 | 5.35 m | 2.51 m | the target-moving loop replaced by the measured game transfer (`game-transfer.csv`, `fit --game-bias`) |
| 6 | **18/18** | **3.99 m** | **2.98 m** | refit on the transfer round 5 measured | **pass** |

Rounds 2-4 got worse as the harness corrected itself, which is what said the correction was wrong:
the loop moved the fit's *targets* by the measured game/model gap times a gain, but that gap is a
property of the tuning it was about to change, so each round chased yesterday's flight. Round 5
stopped moving the targets and measured the gap instead.

## Round 6, row by row

Metres are `game - TechDisc`, both read at the game's own touch height. Every row is clean.

| row | mph | hyzer | game carry | TechDisc carry | carry err | game right | TechDisc right | right err |
|---|---|---|---|---|---|---|---|---|
| CAP-02 | 40 | 0 | 58.16 | 59.64 | -1.48 | -11.20 | -9.57 | -1.63 |
| CAP-06 | 55 | +10 | 102.23 | 102.99 | -0.76 | -15.36 | -13.10 | -2.27 |
| CAP-11 | 45 | 0 | 73.41 | 75.23 | -1.82 | -8.69 | -5.70 | -2.98 |
| CAP-12 | 45 | -10 | 59.66 | 59.43 | +0.23 | 12.87 | 13.12 | -0.24 |
| CAP-14 | 40 | +10 | 51.98 | 54.09 | -2.10 | -16.58 | -16.85 | +0.27 |
| CAP-18 | 50 | +10 | 85.88 | 89.44 | -3.56 | -9.86 | -9.32 | -0.55 |
| EXP-01 | 55 | 0 | 85.00 | 87.23 | -2.22 | -17.08 | -15.84 | -1.23 |
| EXP-02 | 40 | 0 | 52.02 | 52.56 | -0.54 | -12.31 | -11.46 | -0.85 |
| EXP-06 | 55 | +10 | 76.00 | 79.78 | -3.78 | -24.55 | -26.33 | +1.78 |
| EXP-07 | 55 | 0 | 85.97 | 89.95 | -3.99 | -9.25 | -8.11 | -1.15 |
| EXP-08 | 55 | 0 | 76.81 | 77.45 | -0.64 | -22.27 | -19.98 | -2.29 |
| EXP-10 | 45 | -10 | 67.21 | 67.63 | -0.42 | 3.77 | 5.46 | -1.69 |
| MID-01 | 55 | 0 | 91.06 | 90.82 | +0.23 | 5.09 | 7.68 | -2.59 |
| MID-02 | 40 | 0 | 54.14 | 55.40 | -1.25 | -6.58 | -6.07 | -0.52 |
| MID-05 | 55 | -10 | 73.46 | 75.40 | -1.95 | 24.30 | 25.74 | -1.44 |
| MID-06 | 55 | +10 | 84.08 | 84.99 | -0.91 | -18.24 | -19.52 | +1.29 |
| MID-07 | 55 | 0 | 84.50 | 87.25 | -2.75 | 11.20 | 11.09 | +0.10 |
| MID-08 | 65 | +10 | 93.36 | 91.88 | +1.48 | -22.77 | -22.57 | -0.20 |

Score files, one per disc: `../flight-comparison/acceptance-r6-acc-Captain-r6.csv`,
`...-Explorer-r6.csv`, `...-Fuse-r6.csv`. Rounds 1-5 are beside them, kept because they are the
record of a correction that made things worse and of the one that did not.

The errors are almost all negative on carry: at 5 m the tuned disc is still a little short of its
Tech Disc flight, on every disc and at every speed in the set, and the sideways line is now within
3 m rather than 20 m - which was the big one, since a Captain with turn -2 used to drift to the
thrower's LEFT in game and to their RIGHT in the server's flight.

## Driving Range round dr-1: the higher-speed drives, on flat ground

Round 6 stops at 65 mph and hyzer +10. The Driving Range ([../../plans/driving-range-course.md](../../plans/driving-range-course.md))
was built for the rest of the question: a flat field with nothing on it and no wind, so a throw
there says what the flight did rather than what a fairway slope or a tree answered.

Twenty-four Captain releases in `analysis\flight-comparison\data\flight-requests-range.csv`: the whole
hyzer sweep -15, -10, -5, 0, +5, +10, +15 at 70 and at 80 mph, +-10 at 75 mph, -10 to +10 at 90 mph,
the two ends of the sweep at 65 mph and one row at 100 mph. Launch 8 deg, nose 0, spin at the
measured 20.33 rpm per mph, the Captain the game flies (13/5/-2/2, 175 g, 0.210 m). The Tech Disc
side is the saved `/v2/flights` answer of each of the 24
(`analysis\flight-comparison\data\techdisc-flights-range`), read at the height that throw's own disc
met the field at where it was thrown (`--targets --depths`) and otherwise at 1.5 m below its release,
a shade deeper than the 1.28-1.39 m the thrown rows measured. Ten of them were thrown in the game;
those are the rows below.

Metres are `game - TechDisc`, both read at the game's own touch height. The last column is the
recorder's clean flag, and the three zeroes are explained below the table.

| row | mph | hyzer | game carry | TechDisc carry | carry err | game right | TechDisc right | right err | clean |
|---|---|---|---|---|---|---|---|---|---|
| RNG-01 | 70 | -15 | 73.34 | 75.42 | -2.08 | 17.80 | 18.85 | -1.04 | 1 |
| RNG-04 | 70 | 0 | 95.42 | 98.36 | -2.94 | 26.87 | 28.82 | -1.95 | 1 |
| RNG-07 | 70 | +15 | 134.55 | 139.35 | **-4.80** | 40.40 | 44.48 | **-4.08** | 1 |
| RNG-08 | 80 | -15 | 82.19 | 83.81 | -1.62 | 17.49 | 18.33 | -0.85 | 1 |
| RNG-11 | 80 | 0 | 101.63 | 103.54 | -1.92 | 23.91 | 25.38 | -1.46 | 0 |
| RNG-14 | 80 | +15 | 124.96 | 127.80 | -2.83 | 29.32 | 31.77 | -2.46 | 0 |
| RNG-16 | 90 | 0 | 108.91 | 110.15 | -1.25 | 21.77 | 22.75 | -0.98 | 0 |
| RNG-20 | 65 | -15 | 69.00 | 71.29 | -2.29 | 17.91 | 18.97 | -1.06 | 1 |
| RNG-21 | 65 | +15 | 149.66 | 146.02 | +3.64 | 13.02 | 10.13 | +2.89 | 1 |
| RNG-24 | 100 | 0 | 116.95 | 117.55 | -0.60 | 20.00 | 20.46 | -0.46 | 1 |

**Worst carry 4.80 m, worst sideways 4.08 m, every row inside 5 m on both.** Score file:
`../flight-comparison/acceptance-dr-1.csv`; the telemetry rows are
`../flight-comparison/data/dr-range-captain-r1.csv` and their frame-by-frame attitude is
`dr-range-captain-r1-attitude.csv`.

The three rows with a zero clean flag were flagged for a hard speed drop, and each of them met
`Rock_Overgrown_I_LOD00`, `Concrete_fence_element_LOD0` or `Cube (67)` - objects the range's own
build leaves standing because they sit on the `Default` layer, which holds the player and the disc
and cannot be switched off. The recorder writes a row's contacts in the order they happened, and the
field is the first entry in every row of this round, flagged or not, so the props were met after the
first touch, during the roll, and the touch the row measures is its own: those three errors (-1.92,
-2.83, -1.25 m of carry) sit with the clean rows rather than apart from them. Five of the seven clean
rows met a prop too - the flag is about a speed drop, not about what was touched.

Two things this round measured that round 6 could not:

* **The release height over flat ground.** Every touch came 1.28-1.39 m below the release, which is
  the height the game throws the disc from. The range's targets are read at those depths, not at the
  1.5 m the first release file guessed, and the 10 flights that were thrown in game are read at their
  own touch.
* **The transfer on ground that never drops away.** `transfer` over this round's clean rows gives
  DistanceDriver -4.32/-1.75 m against the model's flight of the same throw, where the fairway's
  ground gave -2.55/-0.06 m - see [game-transfer-range.csv](game-transfer-range.csv). Read the range
  rows through that flat-field number, `eval --game-bias game-transfer-range.csv` says the game's
  first touch is within 5 m of TechDisc's flight on every one of the 24 range conditions, worst
  -3.52 m of carry and -3.79 m sideways.

The same round also says how the disc flew, not only where it landed. Read at the answer's own five
sample times, each one before that throw's first touch - 41 readings over the ten throws - the shipped
disc is 2.17 deg of roll, 0.37 deg of nose and 0.41 m of height from the Tech Disc answer, and the
tuned model's flight of the same release is 0.98 deg, 0.24 deg and 0.46 m from it: on those three
numbers, in those units, at those times, the tune sits closer to the server's flight than the shipped
disc does. Model against game at the same times is 2.56 deg of roll, 0.40 deg of nose and 0.81 m of
height; over every frame up to the touch it is 2.45 deg, 0.43 deg and 0.88 m, with 0.41 m of carry and
0.72 m sideways between them - the per-throw table is in
[attitude-trails.md](attitude-trails.md). Over all 24 range conditions `eval` reads the same trail as
1.02 deg of roll, 0.43 deg of nose and 0.53 m of height, against 20.65 deg, 3.66 deg and 2.53 m with
the tuning off (see [README.md](README.md)).

Spin is the one number the round says the tune does *not* hold: the game's disc gives up about twice
the fraction the model's does. RNG-04 starts the flight at 1408 rpm - the swing asks 1423 and gives
away 15 on the way out of the hand - and reads 1192 rpm at the field, 15% gone, where the model's
flight of the same release reads 1307 rpm, 8% gone; on RNG-21, the round's longest flight, the game is
37% gone at the touch and the model 19%. Over the ten throws the game gives up between 9% and 37% of
its spin before the field and the model between 5% and 19%, the two largest losses being RNG-21 and
RNG-07 at 10.5 s and 9.0 s of flight, so the losses follow how long the disc is in the air. Mean gap
at the touch 123 rpm; over the answer's five sample times, 80 rpm. It sits inside the 5 m gate, and it
cannot be settled from the Tech Disc side: the answer states no spin, and its orientation sequence
turns about the disc's axis 31-89 times over a flight, 495-694 rpm, whatever the throw was asked at -
the answer carries the disc's tilt and not its spin rate. What can settle it is the game's own probe
trail, which is what the spin column above is, read into stage 1 as a number of its own rather than
through the landing it implies; see [todo item 12](../../plans/todo-left-open.md).

## Round 7: every disc this account owns, on the Driving Range

`plans/tuned-flight-every-disc.md` widened the roster from three discs to the nine the bag
holds, and the gate from 5 m to 10 m worst row per disc. Round 7 is that round: 33 rows, three
throws of every disc at the plan's fixed releases (55 mph hyzer 0, 40 mph hyzer +10, 55 mph
hyzer -10), plus three more each for Trust and Maverick, which needed their curve side moved
and a disc's own section is fitted on `Tuner.MinTechForMoldTune` = 6 rows. Calm, Driving Range,
`Debug.NoWind`, each flight scored against the TechDisc path of its own release read at the
height that throw touched.

| disc | clean rows | worst carry | worst sideways | inside 10 m |
|---|---|---|---|---|
| Captain | 3 | 2.95 | 1.90 | yes |
| Escape | 3 | 7.78 | 4.41 | yes |
| Explorer | 3 | 2.66 | 3.43 | yes |
| Fuse | 3 | 2.03 | 2.37 | yes |
| Judge | 3 | 3.61 | 2.20 | yes |
| Malm | 3 | 5.46 | 1.99 | yes |
| Maverick | 6 | 8.17 | 6.89 | yes |
| Pure | 3 | 2.58 | 0.85 | yes |
| Trust | 6 | 1.91 | 3.75 | yes |

33/33 clean, no row over the tolerance, worst row 8.17 m of carry and 6.89 m sideways. The
three discs round 6 was accepted on stay inside their own 5 m here. `all-discs.md` is the
document the plan asked for and `tools/acceptance/all-discs.py` writes it from these files.

The rounds that got there, in the order they were thrown:

| round | rows | worst carry | worst sideways | what was tried |
|---|---|---|---|---|
| `roster-base` | 27 | 27.03 m | 46.75 m | the untuned game against each disc's own TechDisc flight |
| `roster-tuned1` | 27 | 17.90 m | 26.26 m | class tables only, no per-disc header |
| `roster-acc` | 30 | 3.99 m | 14.50 m | corrections per disc; one anhyzer row of Maverick over |
| `roster-acc2` | 34 | 20.08 m | 11.88 m | sections for Trust and Maverick, fitted against a **wrong** transfer - see below |
| `roster-acc3` | 33 | **8.17 m** | **6.89 m** | the same sections fitted against a corrected transfer: **pass** |

`roster-acc2` is kept because it says what the mistake was. `predict` read the tuning file by
mold type, so a disc with a section of its own was predicted on its class's table while the game
had flown the section. `transfer` then measured the gap between those two different flights and
reported Trust's game disc as 11.6 m long of the model, which the next fit paid for by pulling
Trust's section 11.6 m short. The game, told to fly the pulled-short section, landed 11-20 m
short of TechDisc. With `predict` asking the disc first - as `eval`, the fit and the plugin
already do - the same throws measure Trust's transfer at -2.6 m carry and -0.6 m sideways,
the numbers round 7 is fitted on.

Two things this round establishes rather than assumes:

* A transfer is measured *at a tuning*. It is a property of the game's response to those numbers,
  so a fit may lean on it but may not move a disc's curve side by tens of metres and expect the
  same offset back. `game-transfer-roster.csv` is measured at the shipped tuning, and its rows
  spread by up to 6 m around each disc's mean, which is why the gate is read from a thrown round.
* The law earns nothing here. Leave-one-out dropped every law term but the two bases, so for the
  discs this account owns a fitted header beats a transform computed from the mold's fields; the
  law is what answers for a disc nobody threw, and it is kept for that.

## What the game's disc costs the model

`game-transfer.csv` is the measured distance between what the tuner's model flies and where the
shipped game's disc touches with the same numbers: `game = model + carryM/rightM`. Round 6 measured
DistanceDriver -2.55/-0.06 m, FairwayDriver -2.04/-0.90 m, Midrange -2.19/-0.29 m. The game's disc
touches about 2 m short of the model's flat-plane crossing on every mold; that is the hole's
ground, not a law the tuning can buy back, so stage 2 asks the model for the landing the game has
to reach (`fit --game-bias`) and the 5 m question is read the way the game answers it
(`eval --game-bias`, which says *yes* on these numbers).

## What this does not cover

* **Wind.** Fitted with the wind off and accepted with the wind off. A hole's breeze still pushes a
  tuned disc and does not push a simulated path at all, so the two disagree more in a breeze; that
  is [../../plans/todo-left-open.md](../../plans/todo-left-open.md) item 7.
* **Other holes and discs.** Round 6 is one hole (Minoka Springs YELLOW 1) and three molds
  (DistanceDriver, FairwayDriver, Midrange) at 40-65 mph, hyzer -10..+10; round dr-1 is the Driving
  Range's flat field, one mold (DistanceDriver) at 65-100 mph, hyzer -15..+15. A putter, a roller, a
  120 mph throw, a mold with no section in `tuned-flight.cfg` - the base numbers fly those, and the
  base was fitted on a Midrange row only, so nothing here says what they do. Both rounds are flat or
  fairway: nothing here is measured against water, a tree face or a penalty.
* **The roll.** The numbers above stop at the first touch, which is what the requirement asks for.
  Where the disc ends up after it rolls is the game's physics and is not compared.
