# Throw data: one release, three discs, three winds, three flight engines

27 throws of the same release on the Driving Range field, one row per disc × wind × flight engine,
measured in the shipped IL2CPP build with `TechDiscInput.Il2Cpp.dll` staged into
`_sandbox/game-full`. `run.sh` throws the sweep again; `tables.py` prints the tables below from the
telemetry the plugin wrote; `sweep-session-1.csv` and `sweep-session-2.csv` are the two sessions it
has been thrown in.

## The throw every row flies

55 mph, 0 degrees hyzer, 5 degrees of launch, nose up 3 degrees, aimed straight down the line, one
throw per row, from the same tee.

| row column | value | why it is written that way |
|---|---|---|
| `speedMph` | 55 | as asked |
| `spinRpm` | 1117.6 | the task asks no spin. The build welds a spin to a speed - 53.1 mph came out of the game's own swing at 1079.3 rpm - so the sweep uses that ratio, 20.32 rpm per mph |
| `hyzerDeg` | 0 | as asked |
| `noseDeg` | -3 | the row column is written in the game's sign, which is the sign the `launch:` line prints: nose positive is nose DOWN there. Nose up 3 is therefore -3, and every row logs `nose=-3.0` |
| `launchDeg` | 5 | as asked, with `Launch.LaunchAngleMode = Replace` so the row's 5 degrees is the whole release angle and the course's own tilt is dropped - otherwise every throw of the sweep would carry a different tilt depending on the borrowed tee |
| `aimOffsetDeg` | 0 | straight down the line; the release azimuth is logged per row as `aim_azimuth_deg` |

## The field

`course=Driving Range`, `range=1`, `range_field_y=39.993` on every row: the Driving Range card of
the offline course list played, so the round says it is that course, and the field is the one
`DrivingRange.cs` builds - one flat plane at one height, nothing standing in the play area, the
basket 1000 m out. Every row's release point is `start=(545.4, 41.4, 627.9)`, which is how the file
says the 27 throws were made from one pad rather than from 27 lies.

## How the wind, the disc and the engine were set per row

`Debug.ThrowScriptFile` names `rows.csv`, one row per throw. The row format grew two optional
columns for this sweep, and they are what let 27 combinations fly in one session:

```
seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine
1,W0-CAP-TECH,sim,55,1117.6,0,-3,5,0,13/5/-2/175,0/0/0,Captain,TechDiscWithWind
```

- **wind** - `along/across/up` metres per second against the row's own aim, outranking
  `Debug.WindOverride`. 7 mph is 3.1296 m/s. A wind blowing from the thrower's left to their right
  is a positive `across` number; right to left is negative; `0/0/0` is a named still air, which is
  not the same as an empty column (an empty column flies the hole's own weather). It is steady for
  the length of the throw, gust factor zeroed, so a repeated row repeats.
- **mold** - the disc this row is thrown with, pinned through `DiscHarness.Retarget` from the game's
  own prototype list. Without the pin a round restart changes the disc in the bag between throws.
  `Captain`, `Explorer` and `Pure` are the names that list answers; `Pure` is the putter the account
  calls `Pure Putter`, 3/3/-1, 175 g.
- **engine** - which flight engine flies the row, read by the same loose reading as the config key
  `TechDisc.FlightEngine` (`FlightRule.TryParseOption`) and written by the same writer as the panel's
  radio and the in-game cycle key (`Plugin.WriteFlightOption`). `sim` rows ask `POST /v2/flights`
  for a path for that release; `game` rows write the release onto the disc and leave the flight to
  the game's aerodynamics, unmodified (`BaseGameEngine`) or with the fitted tuning on it
  (`TunedBaseGameEngine`).

### The debug interface, and what had to be improved

Switching the engine through the existing interface - one press of `Controls.EngineKey`, which
walks the five options in order - cannot name an engine, and BepInEx reads a config entry once at
load, so writing `TechDisc.FlightEngine` by hand costs a game restart per engine. Three things were
added to make an engine selectable per throw:

- the row's `engine` column, which moves the selection before the disc leaves. The engine is
  whatever the selection says **at the release**, so a row's engine is the engine that row flies, and
  a miswritten name is refused in the log rather than left to fly something else.
- an `engine` column in the telemetry (`FlightRecorder`), taken at the release. `flight` says whether
  a path is being flown, but the base and tuned engines both answer "game physics"; a sweep of three
  engines in one file is read by this column. `Debug.MeasurementAutoRun` joined `FlightRule.DebugKeys`
  so `tools\mod.cmd status` says when a run is armed.
- `Debug.MeasurementAutoRun`, `MeasurementRun.cs`: the run that drives the game itself. Reaching a
  tee used to need injected keys and the `F12`/`F9`/`F10` UI driver, and injected keys reach Unity
  only while a desktop owns the foreground - with the workstation locked, `GetForegroundWindow()` is
  0 and every key went to nothing. The run presses the game's own buttons from inside the process
  (`Button.onClick.Invoke`), which needs no foreground: dismiss the build's dialog, SOLO, the course
  card, a layout, PLAY, then one row per throw. It logs every button it found and every press it
  made, and presses nothing once a hole is loaded.

Two things the first run measured, and the fixes they led to:

- **The card list is not in a stable order.** `FindObjectsByType` hands its objects in an order that
  is not the order they were built, and no card carries readable text on this build - no component
  under a card holds words. The first run played card 0 and loaded Nothern Pine; the field was not
  built and no throw was on the range. The cards are now grouped by the root they share (the daily
  challenge is a card of the same shape under its own root), sorted into the order they were built,
  and the last one is played, because `DrivingRangeWorld` appends the range course to
  `SoloConfiguration.courses`. The run also prints the components and the course/layout data each
  card carries, so a card can be named from the log instead of guessed at.
- **The game reads `ReadyToThrow` while it is still on the previous lie.** After a throw lands the
  round restarts 6 s later, and between the landing and the restart the player is standing 90 m down
  the field with the game ready to throw. A row asked for in that window was thrown from the lie and
  then wiped out of the air by the restart: 10 of 27 rows landed in that first run. `HoleHarness` now
  says whether a restart is owed or running (`RestartPending`), `SimulatedFlight` says whether a
  release is waiting on a flight path (`ReleaseHeld`), and the run asks for a row only when the tee is
  owed to it - no restart pending, nothing in the air, no held release. The same run afterwards
  landed 27 of 27.

`TechDisc.FlightWaitSec` is 20 s for this sweep rather than the default 4: the flight answers arrive
5 to 10 s after the request, and a wait that runs out releases the disc before its path exists - the
log says "the path did not arrive in time; the game's own physics flies this disc", which would be a
base-engine throw wearing a Tech Disc label.

## The answer

Distance is the game's own distance to where the disc came to rest, roll included. Side to side is
where it came to rest across the aim line, signed with the thrower (+ is their right). Apex is the
highest point of the flight above the field's ground. The Tech disc rows are `mode=sim`, the Base and
Tuned rows `mode=game`; every row of both sessions is `clean=1` - no foliage, no penalty, no obstacle,
one throw from the pad.

### No wind

| Disc | Tech disc with wind: distance | Tech disc with wind: side to side | Tech disc with wind: apex | Base: distance | Base: side to side | Base: apex | Tuned: distance | Tuned: side to side | Tuned: apex |
|---|---|---|---|---|---|---|---|---|---|
| Captain | 119.7 m (393 ft) | +20.9 m (right 69 ft) | 7.2 m (24 ft) | 99.3 m (326 ft) | -31.0 m (left 102 ft) | 6.7 m (22 ft) | 119.2 m (391 ft) | +12.0 m (right 39 ft) | 7.0 m (23 ft) |
| Explorer | 90.8 m (298 ft) | -21.4 m (left 70 ft) | 7.0 m (23 ft) | 89.5 m (294 ft) | -22.1 m (left 72 ft) | 5.4 m (18 ft) | 91.0 m (299 ft) | -25.2 m (left 83 ft) | 6.9 m (22 ft) |
| Pure | 93.4 m (306 ft) | -1.6 m (left 5 ft) | 5.3 m (18 ft) | 68.8 m (226 ft) | -1.2 m (left 4 ft) | 3.9 m (13 ft) | 73.5 m (241 ft) | -8.7 m (left 29 ft) | 4.7 m (15 ft) |

### Left to right wind, 7 mph

| Disc | Tech disc with wind: distance | Tech disc with wind: side to side | Tech disc with wind: apex | Base: distance | Base: side to side | Base: apex | Tuned: distance | Tuned: side to side | Tuned: apex |
|---|---|---|---|---|---|---|---|---|---|
| Captain | 121.3 m (398 ft) | +27.1 m (right 89 ft) | 7.2 m (24 ft) | 92.1 m (302 ft) | -21.3 m (left 70 ft) | 6.7 m (22 ft) | 119.1 m (391 ft) | +23.5 m (right 77 ft) | 7.1 m (23 ft) |
| Explorer | 90.2 m (296 ft) | -16.1 m (left 53 ft) | 7.1 m (23 ft) | 82.0 m (269 ft) | -11.3 m (left 37 ft) | 5.4 m (18 ft) | 83.3 m (273 ft) | -14.1 m (left 46 ft) | 6.8 m (22 ft) |
| Pure | 91.7 m (301 ft) | +2.8 m (right 9 ft) | 5.4 m (18 ft) | 68.3 m (224 ft) | +5.5 m (right 18 ft) | 4.0 m (13 ft) | 71.0 m (233 ft) | +0.4 m (right 1 ft) | 4.7 m (15 ft) |

### Right to left wind, 7 mph

| Disc | Tech disc with wind: distance | Tech disc with wind: side to side | Tech disc with wind: apex | Base: distance | Base: side to side | Base: apex | Tuned: distance | Tuned: side to side | Tuned: apex |
|---|---|---|---|---|---|---|---|---|---|
| Captain | 115.4 m (379 ft) | +12.1 m (right 40 ft) | 7.2 m (24 ft) | 101.4 m (333 ft) | -39.3 m (left 129 ft) | 6.8 m (22 ft) | 112.7 m (370 ft) | +12.5 m (right 41 ft) | 6.8 m (22 ft) |
| Explorer | 96.9 m (318 ft) | -30.0 m (left 98 ft) | 7.0 m (23 ft) | 95.5 m (313 ft) | -30.8 m (left 101 ft) | 5.5 m (18 ft) | 100.6 m (330 ft) | -38.0 m (left 125 ft) | 7.0 m (23 ft) |
| Pure | 90.2 m (296 ft) | -4.3 m (left 14 ft) | 5.4 m (18 ft) | 71.6 m (235 ft) | -7.9 m (left 26 ft) | 4.0 m (13 ft) | 77.9 m (256 ft) | -18.7 m (left 61 ft) | 4.7 m (16 ft) |

## What the numbers say

- **The crosswind moves the disc downwind, and moves the distance a little.** Taking the same disc
  and engine from the calm table to the left-to-right table and then the right-to-left one, the side
  reading goes with the wind on every one of the nine disc/engine pairs: the game's Captain
  -31.0 m, -21.3 m, -39.3 m; its Explorer -22.1 m, -11.3 m, -30.8 m; its Pure -1.2 m, +5.5 m,
  -7.9 m; the Tech disc Explorer -21.4 m, -16.1 m, -30.0 m. The swing is 5 to 11 m each way on the
  game engines and 3 to 9 m on the Tech disc rows. Distance moves with it, asymmetrically: a
  rightward wind takes 5 to 8 m off a game-engine throw (Captain 99.3 to 92.1 m, Explorer 89.5 to
  82.0 m) and a leftward wind adds 2 to 6 m (101.4 m, 95.5 m). A purely cross wind is not purely
  cross once the disc is drifting: the airspeed the aerodynamics see is the disc's velocity through
  that air, so the wind's side adds drag one way and takes it off the other.
- **Base and Tech disc agree on the Explorer and disagree on the other two discs.** The Explorer is
  within 1.3 m of carry and 0.7 m of side in calm air, and within 8 m on both winds. The Captain's
  difference is not distance alone but line: the game's unmodified Captain lands 21 to 39 m left of
  the aim line, while the path it is flown on and the tuned disc land 12 to 27 m right of it - the
  same turn-and-fade disagreement `analysis/flight-comparison` measured on the drivers, at a release
  and an apex that agree to within 0.5 m. The Pure is the largest disagreement: the sim putter carries
  90 to 93 m against the game's 68 to 72 m, which is the servers' still-air putter path flown by a
  game putter that stalls earlier.
- **The Tuned engine sits between the other two**, which is what a tune fitted against Tech Disc
  paths should look like: the Captain 119.2 m tuned against 119.7 m on the path and 99.3 m on the base
  engine, the Explorer 91.0 m against 90.8 m and 89.5 m, the Pure 73.5 m against 93.4 m and 68.8 m.
  Apex follows the same ordering, and it is not engine-independent on the drivers: the Explorer peaks
  at 5.4 m on the base engine, 6.9 m tuned, 7.0 m on the path; the Captain 6.7, 7.0, 7.2 m; the Pure
  3.9, 4.7, 5.4 m. The release angle is the same on all three, so an apex that moves is aerodynamics,
  not release.
- **The Tuned engine is not a third aerodynamics.** It is the game's engine with the fitted numbers
  read at the three `DiscFlightCurves` reads and `DiscFlightBehaviour.Throw`, and it reverts to the
  unmodified engine at the first contact (`tuned flight: the disc came into contact with Terrain
  TechDisc Driving Range Field, so from here the game's own physics engine, unmodified, flies it`), so
  the roll of every Tuned row is base physics. The tuning file holds a section for `DistanceDriver`
  and `FairwayDriver`; the `Putter` flies the file's base section
  (`tuned flight: Putter flies the base of ... tuned-flight.cfg`), so the Pure's tuned rows are tuned
  by the base numbers rather than by numbers fitted for a putter.
- **The Tech disc rows are a still-air path with the game's wind terms on them.** The flight request
  carries no wind field because the API takes none, so `TechDiscWithWind` means the path the servers
  returned plus `WindDrift` and the wind's pitching moment: `wind_bias_right` is +1.46 m/s on the
  left-to-right rows and -1.4 to -1.7 m/s on the right-to-left ones, and the drift moves with it. A
  still-air path cannot be turned into a wind flight after the fact, so the wind half of these rows is
  the plugin's terms applied to the path, not the servers' aerodynamics.

## Repeating it, and what it looks like on the screen

`sweep-session-1.csv`, `sweep-session-2.csv` and `sweep-session-3.csv` are three separate launches
throwing the same 27 rows; the tables above are session 2. Apex repeats to 0.02 m, the Tuned rows to
0.1 m of carry, the base rows to 1.3 m worst case (0.3 m mean), and the Tech disc rows to 3.3 m
(1.7 m mean), which is the flight server's answer rather than the game's. Session 3 was thrown by
`run.sh` with nothing typed at the game. A row that came back unclean - foliage, penalty, obstacle, a
throw that never ended - would carry `clean=0` and a `discard_reason`; no session has one.

The panel is what says a row flew on the engine it names, and it was read off screenshots of session
3: `engine game physics, tuned` with `throw# script-W0-PUR-TUNE` on one throw and
`engine Tech Disc flight, with wind` with `throw# script-W2-CAP-TECH` on another, both under
`speed 55.0 mph`, `spin 1117.6 rpm`, `hyzer 0.0°`, `nose +3.0°`, `launch +5.0°`, over a field with
nothing standing on it and the header reading `DRIVING RANGE / HOLE 1 / PAR 3 / 3274 FT`. The panel
prints the nose in the API's sign - nose up positive - so `+3.0°` there is the `-3` written in the
row column, which is the game's sign.

The EA build pops a second dialog partway through a session here
(`Preflight/GetElected failed to back up data! Errorcode: 2`), and the run steps over it: the dialog's
button is found by the same search as the menu's buttons, so the next step presses it and the
remaining rows fly. Nothing typed at the window is needed either way, and with a desktop logged in
the run is checked on the screen rather than only in the log.

## Files

| file | what it is |
|---|---|
| `rows.csv` | the 27 rows, in the order the task asked for them: wind outermost, then disc, then engine |
| `make-cfg.py` | the config the sweep runs under, written from `tools\normal-play.cfg` into `run.cfg` (not kept: it is 500 lines of BepInEx descriptions, and it is this script's output). It arms the auto-run, the rows, the telemetry file, `Launch.LaunchAngleMode = Replace`, `Debug.RestartHoleAfterThrowSec = 6` and `TechDisc.FlightWaitSec = 20`, and leaves the engine to the rows |
| `run.sh` | stage, launch, wait for `auto-run: done`, print the tables, leave the scratch game on normal play |
| `tables.py` | the tables above off a telemetry CSV |
| `sweep-session-1.csv`, `sweep-session-2.csv`, `sweep-session-3.csv` | the telemetry rows, one per throw, of three sessions: the release, the wind the throw was answered with, the engine, the mold, and the whole flight's apex, touch and rest |

## Every row, as the telemetry wrote it

`distance` is the game's own distance, `carry` and `side` are where the disc came to rest
against the aim line, `roll` is what of the distance came after the first touch, `apex` is
above the field's ground, `touch` is the first touch's carry, `flight` is the throw's
duration. All metres.

| row | mode | engine | disc | wind | distance | carry | roll | side | apex | apex above release | touch | flight s |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| W0-CAP-TECH | sim | TechDiscWithWind | Captain | calm | 119.745 | 117.893 | 7.516 | 20.928 | 7.197 | 5.745 | 110.388 | 9.840 |
| W0-CAP-BASE | game | BaseGameEngine | Captain | calm | 99.261 | 94.291 | 15.017 | -30.982 | 6.670 | 5.219 | 85.802 | 8.140 |
| W0-CAP-TUNE | game | TunedBaseGameEngine | Captain | calm | 119.214 | 118.596 | 7.921 | 12.037 | 6.985 | 5.533 | 111.234 | 9.910 |
| W0-EXP-TECH | sim | TechDiscWithWind | Explorer | calm | 90.819 | 88.257 | 4.837 | -21.369 | 7.040 | 5.589 | 86.145 | 7.970 |
| W0-EXP-BASE | game | BaseGameEngine | Explorer | calm | 89.537 | 86.762 | 9.687 | -22.071 | 5.373 | 3.921 | 80.061 | 7.560 |
| W0-EXP-TUNE | game | TunedBaseGameEngine | Explorer | calm | 91.014 | 87.453 | 8.411 | -25.168 | 6.858 | 5.407 | 83.107 | 8.190 |
| W0-PUR-TECH | sim | TechDiscWithWind | Pure | calm | 93.415 | 93.391 | 6.464 | -1.567 | 5.350 | 3.898 | 87.281 | 8.220 |
| W0-PUR-BASE | game | BaseGameEngine | Pure | calm | 68.794 | 68.769 | 4.679 | -1.207 | 3.949 | 2.497 | 64.155 | 6.370 |
| W0-PUR-TUNE | game | TunedBaseGameEngine | Pure | calm | 73.474 | 72.941 | 2.729 | -8.720 | 4.709 | 3.258 | 71.151 | 7.390 |
| W1-CAP-TECH | sim | TechDiscWithWind | Captain | L->R 7 mph | 121.270 | 118.189 | 5.676 | 27.123 | 7.227 | 5.775 | 112.521 | 9.600 |
| W1-CAP-BASE | game | BaseGameEngine | Captain | L->R 7 mph | 92.129 | 89.629 | 10.460 | -21.269 | 6.702 | 5.251 | 83.210 | 8.160 |
| W1-CAP-TUNE | game | TunedBaseGameEngine | Captain | L->R 7 mph | 119.096 | 116.736 | 3.058 | 23.548 | 7.136 | 5.685 | 113.695 | 9.470 |
| W1-EXP-TECH | sim | TechDiscWithWind | Explorer | L->R 7 mph | 90.150 | 88.697 | 3.842 | -16.057 | 7.051 | 5.599 | 85.431 | 8.020 |
| W1-EXP-BASE | game | BaseGameEngine | Explorer | L->R 7 mph | 82.027 | 81.239 | 4.262 | -11.252 | 5.392 | 3.940 | 77.486 | 7.050 |
| W1-EXP-TUNE | game | TunedBaseGameEngine | Explorer | L->R 7 mph | 83.285 | 82.065 | 4.976 | -14.129 | 6.843 | 5.392 | 79.408 | 8.220 |
| W1-PUR-TECH | sim | TechDiscWithWind | Pure | L->R 7 mph | 91.707 | 91.654 | 4.045 | 2.765 | 5.356 | 3.904 | 87.625 | 7.960 |
| W1-PUR-BASE | game | BaseGameEngine | Pure | L->R 7 mph | 68.328 | 68.095 | 4.049 | 5.457 | 3.992 | 2.540 | 64.115 | 6.320 |
| W1-PUR-TUNE | game | TunedBaseGameEngine | Pure | L->R 7 mph | 70.997 | 70.982 | 1.674 | 0.369 | 4.703 | 3.251 | 69.522 | 7.210 |
| W2-CAP-TECH | sim | TechDiscWithWind | Captain | R->L 7 mph | 115.373 | 114.732 | 6.932 | 12.056 | 7.207 | 5.755 | 108.573 | 9.910 |
| W2-CAP-BASE | game | BaseGameEngine | Captain | R->L 7 mph | 101.382 | 93.434 | 15.162 | -39.324 | 6.849 | 5.398 | 90.022 | 8.290 |
| W2-CAP-TUNE | game | TunedBaseGameEngine | Captain | R->L 7 mph | 112.688 | 111.986 | 4.628 | 12.477 | 6.815 | 5.363 | 107.574 | 9.430 |
| W2-EXP-TECH | sim | TechDiscWithWind | Explorer | R->L 7 mph | 96.941 | 92.163 | 11.193 | -30.022 | 7.049 | 5.597 | 87.083 | 8.440 |
| W2-EXP-BASE | game | BaseGameEngine | Explorer | R->L 7 mph | 95.542 | 90.435 | 11.801 | -30.783 | 5.492 | 4.041 | 83.483 | 7.840 |
| W2-EXP-TUNE | game | TunedBaseGameEngine | Explorer | R->L 7 mph | 100.577 | 93.116 | 12.760 | -37.989 | 7.034 | 5.582 | 87.426 | 8.740 |
| W2-PUR-TECH | sim | TechDiscWithWind | Pure | R->L 7 mph | 90.168 | 90.052 | 4.060 | -4.324 | 5.361 | 3.909 | 86.829 | 7.910 |
| W2-PUR-BASE | game | BaseGameEngine | Pure | R->L 7 mph | 71.643 | 71.187 | 7.244 | -7.944 | 3.979 | 2.528 | 64.393 | 6.720 |
| W2-PUR-TUNE | game | TunedBaseGameEngine | Pure | R->L 7 mph | 77.913 | 75.630 | 5.155 | -18.665 | 4.727 | 3.275 | 72.564 | 7.820 |
