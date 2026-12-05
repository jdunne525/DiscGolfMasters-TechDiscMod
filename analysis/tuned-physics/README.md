# The tuned flight engine: the game's own aerodynamics, with fitted numbers on top

`TechDisc.TunedFlight` is the mod's second way to fly a disc. `TechDisc.SimulatedFlight`
asks the Tech Disc servers for a path and plays it; this option asks nothing of anybody.
The disc is flown by the game's own `DiscFlightBehaviour` - its lift curve, its drag, its
pitching moment, its spin bleed, this hole's wind, its PhysX - with a handful of numbers
moved on top of that step. Those numbers are fitted, here, against flights already saved.

The option is off by default and off is normal play: no patch touches a disc, and a round
flies exactly as the game was installed. [plans/techdisc-implementation.md](../../plans/techdisc-implementation.md),
section "The tuned game engine", is the plugin side - the config keys, the patched methods and
what each one changes. This folder is the fitting side and what it produced.

**The tuning holds inside 5 m of the Tech Disc flight in the shipped game.**
[acceptance.md](acceptance.md) is that measurement - three discs, eighteen throws, wind off,
worst row 3.99 m of carry and 2.98 m sideways - and it is the number the option is kept to.

## The files

| file | what it is |
|---|---|
| `tuned-flight.cfg` | the edit the game is given: a base plus a `[MoldType]` section per mold. Read by `TechDisc.TunedFlight` when the option is on |
| `model-calibration.cfg` | stage 1's answer alone, per mold: the tuner's correction from the curve asset to the game's measured flights. Not applied in game |
| `model-combined.cfg` | stage 1 and stage 2 together on one set of numbers - what the tuner's model flies the TechDisc rows with when no mold is named |
| `calibration.cfg` | the same stage-1 answer before it was split per mold |
| `curve-capture.csv` | the flying disc's own `GetCl/GetCd/GetCm` tables, sampled from the curve asset in the shipped game by `Debug.AeroProbeFile`. `fit --curves` and `eval --curves` fly these instead of the three presets compiled into `DiscFlightCurves` |
| `game-transfer.csv` | the measured metres between the model's landing and the shipped game's first touch, per mold. `fit --game-bias` and `eval --game-bias` read it |
| `game-transfer-r5.csv` | the measurement the tuning in `tuned-flight.cfg` was fitted with, kept so that file can be reproduced |
| `attitude-trails.md` | the model against a game throw frame by frame - position, roll, nose, spin - which is what says the rotational law is the game's and not a law that happens to land right |
| `acceptance.md` | the in-game 5 m test: how a throw is scored, the rounds, the metres per row |
| `report.md` | what was fitted, on which flights, the numbers, the residuals per condition, and what the option does to each recorded release |
| `simulated-throws.csv` | every throw the model flew: its target, what the game's own engine made of it, what each tuning made of it |
| `residuals.csv` | the same differences per metric - the numbers the fit minimised |
| `paths\<label>.csv` | a throw's saved path, written with `--paths` |

Re-fit with:

```bat
dotnet run --project src\TechDiscPhysics -- fit --curves analysis\tuned-physics\curve-capture.csv ^
    --game-bias analysis\tuned-physics\game-transfer.csv --restarts 20 --out analysis\tuned-physics
```

which reads the telemetry the measurement harness already saved
([analysis/flight-comparison/README.md](../flight-comparison/README.md)) and the Tech Disc
flights saved by `tools\techdisc-flights.py`, and writes this folder. Nothing in the tuner
reaches the network: the Tech Disc side is the `sim_*` columns those saved paths were read at,
so the servers are asked for nothing here, and every throw a run simulates is written out so a
later run reads an earlier one. Wind is zero in both stages, as the task asks; `--wind x,y,z`
exists so a wind can be simulated later without changing the model.

The `tuned-flight.cfg` in this folder is the one the game was thrown with, and it is reproduced
exactly by that command with `--game-bias game-transfer-r5.csv` in place of `game-transfer.csv`:
round 6 measured the transfer afresh and the numbers it gave are what `game-transfer.csv` holds
now. A fit on the fresher measurement moves each mold's numbers by a few hundredths, except the
Midrange's fade acceleration (2.604 to 1.694 m/s2 per fade number), and reads the same 5 m answer.

## What is fitted, and how

The model in `src\TechDiscPhysics` is the game's own step written in plain double
arithmetic: `DiscFlightBehaviour.FixedUpdate` read out of the decompiled build - lift along
the disc's coefficient curve, drag, pitching moment, the spin bleed and transverse damping of
`AngularDragForce`, the inertia tensor from the mold, `WindPushForce`, gravity - so the ten
numbers below mean the same thing in the tuner and in the game. Its attitude trail is measured
against a real game throw in [attitude-trails.md](attitude-trails.md): the model lands within
3.3 m and its roll and nose within 3 deg of the disc the game flew.

**Stage 1 calibrates the model on the game's own flights.** It starts from the disc's own curve
tables - `curve-capture.csv`, sampled off the flying disc in the shipped game - and moves the
numbers until the model lands on the throws the game really made: 33 conditions of carry,
sideways drift, apex and air time, wind off. It ends 2.14 m off on carry and 2.14 m off across
it, per mold where a mold has enough flights of its own. That residual is what the model and the
game still disagree about when both are flying the same curves - the spin bleed and the attitude
rate the shipped disc answers a torque with. It is kept separate from the tuning because the game
does not need correcting for being the game, and it is not what the game is handed.

**Stage 2 tunes on the Tech Disc flights.** Same ten numbers, held to a fine tune's bounds,
against 36 conditions taken from the saved `/v2/flights` paths - 18 Captain, 10 Explorer, 8 Fuse -
each read at the height the game's disc actually met the ground at, wind zero. It fits **per
mold**: one set of ten numbers cannot hold a distance driver, a fairway driver and a midrange
inside 5 m, and the plugin knows `DiscMold.moldType` well enough to apply a mold's own section.
Its answer is `tuned-flight.cfg`, and it is scored not on the landing the model flies but on the
landing the shipped game is measured to give - `game-transfer.csv`, the 2 m or so the game's disc
loses to the hole's ground (see [GameTransfer.cs](../../src/TechDiscPhysics/GameTransfer.cs)).
Read that way the tuning is within 5 m on carry and sideways on every one of the 36 conditions;
read as the model's own flat-plane landing it is 6.4 m out on its worst row, and that is the
difference the transfer file exists to say out loud.

The fit itself is not a sweep. Cost is the sum of squared residuals, each normalised by the
spread of that metric across the flights, with carry and sideways given the same scale - the
acceptance test asks the same number of metres of each, so a cost that weighted carry at a third
of sideways would trade carry away to buy a sideways line. Each stage is Levenberg-Marquardt with
a measured Jacobian (each number nudged, the flights re-flown), started from several points so a
bound does not decide the answer, and it reports what it did: cost, iterations, the costs of every
start, which numbers sit on a bound, how many times the flights were evaluated. A throw is 150 to
490 steps of arithmetic, so a stage costs tens of thousands of throws and takes about a minute -
all of it local.

## What the option does to a throw

`tuned-flight.cfg` as it stands, a section per mold (the base is what a mold without its own
section is flown on):

| mold | lift | drag | moment | moment offset | aoa offset | spin bleed | transverse drag | inertia | turn | fade |
|---|---|---|---|---|---|---|---|---|---|---|
| base | 1.799 | 1.279 | 1.562 | 0.0027 | -1.28 deg | 0.050 | 0.050 | 1.000 | 0.621 | 0.562 |
| DistanceDriver | 1.095 | 1.024 | 0.800 | -0.0049 | +0.52 deg | 0.050 | 0.050 | 1.000 | 0.104 | 0.205 |
| FairwayDriver | 1.155 | 1.066 | 0.830 | 0.0008 | +1.09 deg | 0.050 | 0.050 | 1.000 | 2.048 | -0.358 |
| Midrange | 1.138 | 0.840 | 2.279 | 0.0019 | +1.36 deg | 0.050 | 0.050 | 1.000 | 0.354 | 2.604 |

The biggest of them are the last pair, because they are the only term the shipped aerodynamics
do not have: the mold's `turn` and `fade` numbers, added as sideways acceleration, turn while
the disc is near its release speed and fade as it loses it, both needing spin to exist. The
game has no turn or fade in its flight - a disc turns there because its pitching moment
precesses - which is why a Captain (turn -2) drifts to the thrower's LEFT in game and to the
RIGHT in a Tech Disc flight: the comparison measured the game's rows at -9.9 m across the aim
line and the simulated paths at +13.8 m
([../flight-comparison/flight-comparison-report.md](../flight-comparison/flight-comparison-report.md)).
That term is what closes it: the tune moves the game's own recorded flights by 6.1 m of carry and
16.4 m sideways on average over 33 releases, onto the side they were flying the wrong way on. The
`report.md` section "What the option does to a throw in the game" lists every recorded release
with the game's flight and the tuned flight beside it.

## What this tuning is not

* **Not a match.** Within 5 m of the Tech Disc flight is what the acceptance test asks for and
  what it measured - worst row 3.99 m of carry, 2.98 m sideways, in game. It is still not the same
  flight: the model has no terrain, no chains, no roll, and the game's flight has all three. The
  errors in `report.md` are the model's own landing against the saved path, where the worst row is
  6.4 m, and [acceptance.md](acceptance.md) says why the game's number is the smaller one.
* **Fitted on 36 conditions**, drive-shaped: 40-65 mph, hyzer -10 to +10, three molds. A putt, a
  roller, a 120 mph throw and a disc with turn -5 are outside the data, and a mold with no section
  of its own rides on the base numbers - which were fitted with only one midrange flight under
  them, so nothing here speaks for a putter.
* **Not a wind tuning.** Wind is present in the model and in the game and was set to zero for the
  fitting and for the acceptance round, so the tuning is not a wind correction and a breeze still
  moves a tuned disc. What the wind does to a tuned disc versus to a Tech Disc flight - which has
  no wind at all - is the next thing to measure; see
  [../../plans/todo-left-open.md](../../plans/todo-left-open.md).
* **One transfer number per mold.** `game-transfer.csv` is a mean over the clean throws of the
  round it was measured on; `transfer` prints each row's spread around it, because one number per
  mold cannot carry that, and it is the reason a round is thrown in the game rather than read off
  the tuner.
* `spinBleedRadPerStep` sits on its bound in both stages (0.04, then 0.05, against the game's own
  0.02); `report.md` says so. `--bounds coarse` was measured as an alternative and came back no
  better, so the bounds are not what limits the fit.
