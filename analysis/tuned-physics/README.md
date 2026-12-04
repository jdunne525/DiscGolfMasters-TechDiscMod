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

## The files

| file | what it is |
|---|---|
| `tuned-flight.cfg` | the edit the game is given. Read by `TechDisc.TunedFlight` when the option is on |
| `calibration.cfg` | stage 1's answer: the tuner's own correction from the code's curve presets to the game's measured flights. Not applied in game |
| `model-combined.cfg` | stage 1 and stage 2 together - what the tuner's model flies the TechDisc rows with. Also not what the game is given |
| `report.md` | what was fitted, on which flights, the numbers, the residuals per condition, and what the option does to each recorded release |
| `simulated-throws.csv` | every throw the model flew: its target, what the game's own engine made of it, what each tuning made of it |
| `residuals.csv` | the same differences per metric - the numbers the fit minimised |
| `paths\<label>.csv` | a throw's saved path, written with `--paths` |

Re-fit with:

```bat
dotnet run --project src\TechDiscPhysics -- fit
```

which reads the telemetry the measurement harness already saved
([analysis/flight-comparison/README.md](../flight-comparison/README.md)) and writes this
folder. Nothing in the tuner reaches the network: the Tech Disc side is the `sim_*` columns
the harness saved when it pulled those paths, so the servers are asked for nothing here, and
every throw a run simulates is written out so a later run reads an earlier one. Wind is zero
in both stages, as the task asks; `--wind x,y,z` exists so a wind can be simulated later
without changing the model.

## What is fitted, and how

The model in `src\TechDiscPhysics` is the game's own step written in plain double
arithmetic: `DiscFlightBehaviour.FixedUpdate` read out of the decompiled build - lift along
the disc's coefficient curve, drag, pitching moment, the spin bleed and transverse damping of
`AngularDragForce`, the inertia tensor from the mold, `WindPushForce`, gravity - so the ten
numbers below mean the same thing in the tuner and in the game.

**Stage 1 calibrates the model on the game's own flights.** The tuner starts from the three
coefficient presets in `DiscFlightCurves` (`SetAnimationCurvesDriver`, `...Mid`,
`...Putter`), which are code, not the curve asset a mold actually flies; the model that starts
from them flies the game's recorded releases 28 m short on average. Stage 1 moves the numbers
until the model lands on the throws the game really made - 34 conditions of carry, sideways
drift, apex and air time, wind off - and ends 5.4 m off on carry, 2.3 m off across it. That
residual is mostly the curve asset the tuner cannot see; it is kept separate from the tuning
because the game does not need correcting for being the game.

**Stage 2 tunes on the Tech Disc flights.** Same ten numbers, held to a fine tune's bounds,
against 17 conditions taken from the saved `sim_*` columns. Its answer is `tuned-flight.cfg`:
the step from a game-like flight to a Tech Disc flight, applied to a game that is already
game-like. The two stages compose as `Applied ∘ Calibrated`, which is what the model flies the
TechDisc rows with; the game gets `Applied` alone, and `model-combined.cfg` says what the fit
was set up with.

The fit itself is not a sweep. Cost is the sum of squared residuals, each normalised by the
spread of that metric across the flights, so carry, drift, apex and air time are compared with
each other rather than added in metres. Each stage is Levenberg-Marquardt with a measured
Jacobian (each number nudged, the flights re-flown), started from several points so a bound
does not decide the answer, and it reports what it did: cost, iterations, the costs of every
start, which numbers sit on a bound, how many times the flights were evaluated. A throw is
150 to 490 steps of arithmetic, so a stage costs tens of thousands of throws and takes about
a minute - all of it local.

## What the option does to a throw

`tuned-flight.cfg` as it stands:

```
liftScale=1.213049          dragScale=1.211168
momentScale=0.670255        momentOffset=0.000258
aoaOffsetDeg=-0.668159      spinBleedRadPerStep=0.000000
transverseDragPerStep=0.300000
inertiaScale=0.557129
turnAccelPerTurnNumber=2.216036    fadeAccelPerFadeNumber=0.309313
```

The biggest of them is the last pair, because they are the only term the shipped aerodynamics
do not have: the mold's `turn` and `fade` numbers, added as sideways acceleration, turn while
the disc is near its release speed and fade as it loses it, both needing spin to exist. The
game has no turn or fade in its flight - a disc turns there because its pitching moment
precesses - which is why a Captain (turn -2) drifts to the thrower's LEFT in game and to the
RIGHT in a Tech Disc flight: the comparison measured the game's rows at -9.9 m across the aim
line and the simulated paths at +13.8 m
([../flight-comparison/flight-comparison-report.md](../flight-comparison/flight-comparison-report.md)).
That term moves the game's own recorded flights by 19.0 m sideways on average, onto the side
they were flying the wrong way on, and takes the across-line difference on the fitted flights
from 15.6 m to 6.9 m. The
`report.md` section "What the option does to a throw in the game" lists every recorded release
with the game's flight and the tuned flight beside it.

## What this tuning is not

* **Not a match.** The tuned engine's mean difference to the Tech Disc flights it was fitted to
  is 9.5 m of carry, 6.9 m across, 0.67 m of apex and 0.68 s of air time. That is much closer
  than the game as installed, and it is not the same flight: the model has no terrain, no
  chains, no roll, and the game's flight has all three.
* **Fitted on 17 conditions**, from 41 saved rows, over two molds and a handful of hyzer and
  speed variations. A 55 mph drive on Canon Park's fairway is what this tuning knows; a putt,
  a roller, a 120 mph throw and a disc with turn -5 are outside the data, and the tuning says
  nothing about them.
* **Not a wind tuning.** Wind is present in the model and in the game and was set to zero for
  the fitting, so the tuning is not a wind correction and a breeze still moves a tuned disc.
  What the wind does to a tuned disc versus to a Tech Disc flight - which has no wind at all -
  is the next thing to measure; see [../../plans/todo-left-open.md](../../plans/todo-left-open.md).
* **Not the curve asset.** A table of the flying disc's real `AnimationCurve` keys can be fed
  in with `--curves`, which would take stage 1's guess out; nothing writes such a table yet, so
  stage 1 is the correction that stands in for it. Until one exists, the tuning is fitted on top
  of a model whose curves were fitted to the game rather than read from it.
* Two of the ten numbers sit on a bound (`transverseDragPerStep` at its ceiling,
  `spinBleedRadPerStep` at zero); `report.md` says so. `--bounds coarse` was measured as an
  alternative and came back no better, so the tight bounds are not what limits the fit.
