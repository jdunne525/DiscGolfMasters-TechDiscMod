# Every disc this account owns, and what its flight measured

`plans/tuned-flight-every-disc.md` asked for tuned flight from a transform rather than
hand-tuned disc by disc, and for the whole roster to be tested on the Driving Range.
This document is the answer, and `tools/acceptance/all-discs.py` writes it from the
committed files, so a reader can re-write it without this session.

Round `roster-acc3`, driving range, calm layout wind, `Debug.NoWind` on the throws so each
row's own wind column is the only air the disc is handed.

## The discs the game says it has

`Debug.DiscListFile` wrote this table out of the shipped build: the prototype list the
game builds discs from, and the bag the round was dealt. The bag is what a throw can
actually hold, so the roster is chosen from it.

| source | mold | class | speed | glide | turn | fade | mass kg | diameter m | jxy | jz | count |
|---|---|---|---|---|---|---|---|---|---|---|---|
| prototype | DD1 | DistanceDriver | 11.0000 | 6.0000 | -1.0000 | 2.0000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 5 |
| prototype | CD1 | FairwayDriver | 9.0000 | 5.0000 | -1.0000 | 2.0000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 12 |
| prototype | Pure | Putter | 3.0000 | 3.0000 | -1.0000 | 1.0000 | 0.1750 | 0.2100 | 0.0042 | 0.0085 | 1 |
| bag | Captain | DistanceDriver | 13.0000 | 5.0000 | -2.0000 | 2.0000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 1 |
| bag | Escape | FairwayDriver | 9.0000 | 5.0000 | -1.0000 | 2.0000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 1 |
| bag | Explorer | FairwayDriver | 7.0000 | 5.0000 | 0.0000 | 2.0000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 1 |
| bag | Malm | FairwayDriver | 10.0000 | 4.0000 | 0.0000 | 2.5000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 1 |
| bag | Maverick | FairwayDriver | 7.0000 | 4.0000 | -1.5000 | 2.0000 | 0.1750 | 0.2100 | 0.0039 | 0.0077 | 1 |
| bag | Fuse | Midrange | 5.0000 | 6.0000 | -1.0000 | 0.0000 | 0.1750 | 0.2100 | 0.0041 | 0.0082 | 1 |
| bag | Trust | Midrange | 5.0000 | 5.0000 | 0.0000 | 2.0000 | 0.1750 | 0.2100 | 0.0041 | 0.0082 | 1 |
| bag | Judge | Putter | 2.0000 | 4.0000 | 0.0000 | 0.5000 | 0.1750 | 0.2100 | 0.0042 | 0.0085 | 1 |
| bag | Pure | Putter | 3.0000 | 3.0000 | -1.0000 | 1.0000 | 0.1750 | 0.2100 | 0.0042 | 0.0085 | 1 |

Thrown: Captain, Escape, Explorer, Fuse, Judge, Malm, Maverick, Pure, Trust - 9 molds, which is every mold
the bag holds. 2 molds the prototype list holds were never dealt into a bag this account owns, so they
were not thrown and are left to the law or the base.

## What one class shares, and what it does not

Stage 0's question was whether a class flies one curve asset. `curve-capture-all-discs.csv`
holds a captured `cl`/`cd`/`cm` block per mold, written by the probe on each disc's first
throw; `tools/acceptance/curve-compare.py` compares them. Where two discs of one class
differ on the moment curve, one class table cannot put both on TechDisc's flight, and
that is what decided which discs needed more than a correction.

## The throws

Three throws of every disc, fixed by the plan: R1 55 mph hyzer 0, R2 40 mph hyzer +10,
R3 55 mph hyzer -10, launch 8 degrees, nose 0, spin at 20.32 rpm per mph. Trust and
Maverick were thrown three more each, because a disc's own section needs
`Tuner.MinTechForMoldTune` rows and those two needed their curve side moved.

| row | disc | class | mph | hyzer | game carry | game right | TechDisc carry | TechDisc right | read below | carry error | right error | result |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| CAP-R1 | Captain | DistanceDriver | 55.000 | 0.000 | 109.956 | 28.552 | 380 | 7.665 | 1.237 | 1.64 | -1.90 | pass |
| CAP-R2 | Captain | DistanceDriver | 40.000 | 10.000 | 47.503 | -10.919 | 149 | 3.770 | 1.236 | -1.85 | 0.62 | pass |
| CAP-R3 | Captain | DistanceDriver | 55.000 | -10.000 | 69.810 | 22.323 | 216 | 4.216 | 1.269 | -2.95 | -1.23 | pass |
| ESC-R1 | Escape | FairwayDriver | 55.000 | 0.000 | 89.917 | -4.000 | 336 | 7.235 | 1.258 | -7.78 | -1.14 | pass |
| ESC-R2 | Escape | FairwayDriver | 40.000 | 10.000 | 45.462 | -6.212 | 141 | 3.464 | 1.255 | 0.01 | 4.41 | pass |
| ESC-R3 | Escape | FairwayDriver | 55.000 | -10.000 | 91.500 | 31.363 | 336 | 6.106 | 1.218 | 1.70 | 0.78 | pass |
| EXP-R1 | Explorer | FairwayDriver | 55.000 | 0.000 | 84.531 | -17.619 | 303 | 6.454 | 1.250 | -2.66 | -1.83 | pass |
| EXP-R2 | Explorer | FairwayDriver | 40.000 | 10.000 | 40.544 | -9.825 | 131 | 3.161 | 1.218 | -1.44 | -0.01 | pass |
| EXP-R3 | Explorer | FairwayDriver | 55.000 | -10.000 | 95.418 | 6.531 | 331 | 6.945 | 1.266 | -0.77 | -3.43 | pass |
| MAL-R1 | Malm | FairwayDriver | 55.000 | 0.000 | 82.532 | -21.216 | 281 | 5.973 | 1.297 | -5.46 | -1.99 | pass |
| MAL-R2 | Malm | FairwayDriver | 40.000 | 10.000 | 40.334 | -10.442 | 119 | 2.862 | 1.259 | 0.14 | -1.46 | pass |
| MAL-R3 | Malm | FairwayDriver | 55.000 | -10.000 | 94.566 | 0.896 | 312 | 6.660 | 1.255 | -3.55 | 1.41 | pass |
| MAV-R1 | Maverick | FairwayDriver | 55.000 | 0.000 | 100.982 | 4.470 | 338 | 7.103 | 1.264 | 3.51 | -1.26 | pass |
| MAV-R2 | Maverick | FairwayDriver | 40.000 | 10.000 | 46.034 | -7.075 | 144 | 3.460 | 1.215 | 0.62 | 2.13 | pass |
| MAV-R3 | Maverick | FairwayDriver | 55.000 | -10.000 | 76.391 | 28.073 | 274 | 4.973 | 1.208 | -1.46 | 3.89 | pass |
| FUS-R1 | Fuse | Midrange | 55.000 | 0.000 | 91.957 | 4.828 | 342 | 7.198 | 1.265 | 0.08 | -2.37 | pass |
| FUS-R2 | Fuse | Midrange | 40.000 | 10.000 | 46.709 | -9.840 | 154 | 3.792 | 1.204 | 0.17 | 0.45 | pass |
| FUS-R3 | Fuse | Midrange | 55.000 | -10.000 | 74.082 | 25.271 | 281 | 5.276 | 1.238 | -2.03 | -1.30 | pass |
| TRU-R1 | Trust | Midrange | 55.000 | 0.000 | 83.131 | -14.543 | 304 | 6.418 | 1.228 | -1.91 | -0.99 | pass |
| TRU-R2 | Trust | Midrange | 40.000 | 10.000 | 40.381 | -9.587 | 135 | 3.224 | 1.248 | -1.76 | 0.02 | pass |
| TRU-R3 | Trust | Midrange | 55.000 | -10.000 | 92.300 | 9.370 | 330 | 6.792 | 1.252 | 0.01 | -3.75 | pass |
| JUD-R1 | Judge | Putter | 55.000 | 0.000 | 80.600 | -8.990 | 298 | 6.146 | 1.284 | -0.80 | -0.19 | pass |
| JUD-R2 | Judge | Putter | 40.000 | 10.000 | 37.440 | -6.840 | 138 | 3.159 | 1.215 | -3.61 | 1.09 | pass |
| JUD-R3 | Judge | Putter | 55.000 | -10.000 | 84.026 | 14.085 | 318 | 6.058 | 1.227 | 1.23 | -2.20 | pass |
| PUR-R1 | Pure | Putter | 55.000 | 0.000 | 86.467 | 0.770 | 314 | 6.407 | 1.254 | -1.24 | -0.85 | pass |
| PUR-R2 | Pure | Putter | 40.000 | 10.000 | 39.904 | -6.576 | 142 | 3.219 | 1.215 | -2.58 | 0.67 | pass |
| PUR-R3 | Pure | Putter | 55.000 | -10.000 | 73.252 | 19.333 | 279 | 4.921 | 1.213 | -1.28 | -0.27 | pass |
| TRU-X1 | Trust | Midrange | 65.000 | 0.000 | 107.016 | -15.054 | 424 | 7.855 | 1.237 | -0.21 | 0.08 | pass |
| TRU-X2 | Trust | Midrange | 45.000 | -10.000 | 65.323 | 2.185 | 218 | 5.119 | 1.220 | -0.20 | -3.70 | pass |
| TRU-X3 | Trust | Midrange | 40.000 | 0.000 | 47.108 | -7.675 | 156 | 3.949 | 1.227 | -1.40 | -1.30 | pass |
| MAV-X1 | Maverick | FairwayDriver | 65.000 | 0.000 | 127.251 | 41.841 | 479 | 8.109 | 1.225 | 8.17 | 6.89 | pass |
| MAV-X2 | Maverick | FairwayDriver | 45.000 | -10.000 | 67.323 | 18.043 | 226 | 4.690 | 1.224 | 3.55 | 4.02 | pass |
| MAV-X3 | Maverick | FairwayDriver | 40.000 | -10.000 | 54.000 | 11.685 | 175 | 3.971 | 1.238 | 2.50 | 3.84 | pass |

## What each disc could have been given, and what it was

The transform has three tiers below the class table: the law computed from a mold's own
fields, a two-number correction on three rows, and - for a disc thrown six times - a
section of its own that moves its curve side too. Each row below is the worst clean row
of that disc under that reading, read as the shipped game answers it: the model's landing
with game-transfer-roster.csv's metres added.

| disc | rows | class only | law only | as shipped | what it was given |
|---|---|---|---|---|---|
| Captain | 3 | -1.65 / -1.42 inside | 31.53 / -34.56 over | -1.93 / -0.89 inside | correction (two accelerations) |
| Escape | 3 | 3.94 / 10.94 over | -9.88 / -10.11 over | -6.29 / 4.06 inside | correction (two accelerations) |
| Explorer | 3 | -2.79 / -1.78 inside | -6.74 / -4.02 inside | -2.87 / -2.64 inside | correction (two accelerations) |
| Fuse | 3 | -2.04 / -2.48 inside | -13.91 / -9.99 over | -2.23 / -2.02 inside | correction (two accelerations) |
| Judge | 3 | -4.27 / -1.97 inside | -20.89 / -8.94 over | -4.22 / -1.04 inside | correction (two accelerations) |
| Malm | 3 | -0.85 / 19.50 over | -7.60 / 11.95 over | -4.08 / 3.73 inside | correction (two accelerations) |
| Maverick | 6 | 18.44 / 21.61 over | 7.49 / -12.35 over | 6.30 / 7.03 inside | its own section (curve side included) |
| Pure | 3 | -3.51 / -1.15 inside | -22.52 / -7.18 over | -2.74 / -0.54 inside | correction (two accelerations) |
| Trust | 6 | -21.43 / -35.92 over | -16.86 / -9.39 over | -2.92 / -2.83 inside | its own section (curve side included) |

## The tuning the game reads

`analysis/tuned-physics/tuned-flight-all-discs.cfg`, read through `TechDisc.TunedFlightFile`.
The class tables of `analysis/tuned-physics/tuned-flight.cfg` are kept as they were
fitted in round 6 - the plan forbids re-fitting an accepted disc, and a class whose only
thrown disc was one of them is that disc's numbers.

| section | lift | drag | moment | moment offset | aoa deg | spin bleed | turn | fade |
|---|---|---|---|---|---|---|---|---|
| base | 1.000 | 1.000 | 1.000 | 0.000 | 0.000 | 0.020 | 0.000 | 0.000 |
| DistanceDriver | 1.095 | 1.024 | 0.800 | -0.005 | 0.522 | 0.050 | 0.104 | 0.205 |
| FairwayDriver | 1.155 | 1.066 | 0.830 | 0.001 | 1.087 | 0.050 | 2.048 | -0.358 |
| Midrange | 1.138 | 0.840 | 2.279 | 0.002 | 1.363 | 0.050 | 0.354 | 2.604 |
| Putter | 1.003 | 0.722 | 1.522 | -0.001 | 1.310 | 0.050 | -0.842 | -1.016 |
| Captain (its own) | 1.095 | 1.024 | 0.800 | -0.005 | 0.522 | 0.050 | 0.194 | 0.323 |
| Escape (its own) | 1.155 | 1.066 | 0.830 | 0.001 | 1.087 | 0.050 | 2.551 | 0.459 |
| Explorer (its own) | 1.155 | 1.066 | 0.830 | 0.001 | 1.087 | 0.050 | 2.048 | -0.260 |
| Fuse (its own) | 1.138 | 0.840 | 2.279 | 0.002 | 1.363 | 0.050 | 0.400 | 2.604 |
| Judge (its own) | 1.003 | 0.722 | 1.522 | -0.001 | 1.310 | 0.050 | -0.842 | -1.391 |
| Malm (its own) | 1.155 | 1.066 | 0.830 | 0.001 | 1.087 | 0.050 | 2.048 | 0.411 |
| Maverick (its own) | 1.149 | 0.986 | 1.242 | -0.000 | 0.261 | 0.050 | 1.200 | 0.678 |
| Pure (its own) | 1.003 | 0.722 | 1.522 | -0.001 | 1.310 | 0.050 | 0.282 | 0.591 |
| Trust (its own) | 1.068 | 0.835 | 1.028 | -0.001 | 1.504 | 0.050 | 0.354 | -0.135 |

The law, for a disc nobody threw: turn 0.856670 per turn number plus 0.000000 per point of the speed rating; fade 0.022047 per fade number plus 0.000000 per point of the speed rating. A disc in the law
tier flies its own curve asset at identity scales with these two accelerations under
it - never the file's base, which is another class's coefficient scales.

### How the law's terms were chosen

From `analysis/tuned-physics/roster-fit.md`, the fit that wrote the file:

- * turn law keeps its base alone: no term survived leave-one-out, so the transform says this acceleration is one number for every disc
- * fade law keeps its base alone: no term survived leave-one-out, so the transform says this acceleration is one number for every disc

## The gate

10 m worst clean row per disc, carry and sideways (`plans/tuned-flight-every-disc.md`),
and 25 m treated as a wrong number rather than a difficult disc.

| disc | clean rows | worst carry | worst right | inside 10 m |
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

Overall worst clean row: carry 8.17 m, sideways 6.89 m. Every disc inside the gate: yes.

The three discs tuned in round 6 are measured here too: Captain, Explorer, Fuse. Their 5 m claim is `analysis/flight-comparison/acceptance.md`'s round 6 and the
assertions in `tests/TechDiscPhysics.Tests/DataTests.cs`; this round re-throws them so
the roster's numbers are not quoted over a claim nobody re-measured.

## What the roster did not measure

- Classes reached with one disc only: DistanceDriver (Captain). A class table fitted on one disc is that disc's numbers, and `roster-fit.md` says so rather than calling it a class fit.
- Molds the prototype list holds that no bag this account owns dealt: CD1, DD1. They were not thrown, so nothing here speaks for them, and the law or the base
  answers for a disc dealt into a later bag.
- Mass and diameter are identical for every disc this game holds, so a law term in
  mass has nothing to say and the fit drops it; the note in the fit report is the record.
- Wind. The TechDisc API answers still air, so a wind row has no saved path to be scored
  against and the wind is measured as a difference instead - tuned against untuned, the
  same release, in [../flight-comparison/wind-roster.md](../flight-comparison/wind-roster.md).
  The tuning is not a wind correction and a breeze still moves a tuned disc.
- A row whose disc never landed is kept and not scored; one such row was re-asked once
  and the re-asked row is the one that is fitted on.

