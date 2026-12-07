# Wind on a simulated path — Minoka Springs YELLOW 1

Whether wind can be put on the Tech Disc flight at all, and what it does when it is. The
question the task asked, answered with a measurement rather than an argument.

**Short answer.** A wind flight cannot be requested. `POST /v2/flights` has no wind field —
`speed`, `spin`, `launch`, the measured release state, the disc's four numbers and
`maxVerticalDrop` — so every path that comes back is a path through still air, and a still-air
path cannot be turned into a wind flight afterwards. What *can* be done is the part of the
game's wind that needs no aerodynamics to compute: two of the four things
`DiscFlightBehaviour.FixedUpdate` does with the wind vector are accelerations, and accelerations
can be integrated into a velocity beside the path. `TechDisc.SimulatedFlightWind` does those two
(`src\TechDiscInput.Il2Cpp\WindDrift.cs`, `SimulatedFlight.WindStep`). The other two are a lift
delta and a pitching moment about the wind's right axis. The lift cannot be put on a disc whose pose
the path overwrites every frame; the moment can be put on it as the axis walk that torque produces
rather than as the torque, which `src\TechDiscInput.Il2Cpp\WindLean.cs` and
`TechDisc.WindLeanFraction` now do — added after the rows below were thrown, so no row here carries
it. So: wind on a simulated path is possible, partially, and the measurement below says how far the
part reaches.

## What the game's own wind does, in the shipped code

`_sandbox\decomp2\all\Dgm\DiscFlightBehaviour.cs`, read against
`_sandbox\decomp2\all\Dgm\WeatherManager.cs`:

| the wind's term | what it is | can a path carry it |
| --- | --- | --- |
| `AirSpeed()` | `|v| − wind · v̂`, scaling lift, drag and pitching moment together | the **drag** half yes (a velocity change); the lift half no |
| `WindPushForce()` | downwind push, gated to `GroundDistance > 1 m`, scaled by how broadside the disc is to the wind and by `|sin|` of the angle between wind and flight line | yes — it is a force on the body |
| pitching moment about the wind's right axis | turns the disc into or out of the wind | as a torque no — the pose is written from the path each frame, so there is nothing for a torque to turn; as the axis walk that torque produces, yes — `WindLean.cs` rolls the disc's axis by the moment's *wind part* on the axis-walk law `analysis\tuned-physics\attitude-trails.md` measured, and the row's `wind_lean_deg` column says how far it got walked. No row below was thrown with it on. |
| the gust factor `GetWindAtPos` returns | 0.56–1.75× the hole's wind, ±53° of direction | not applied: a named test wind is steady, so a repeated row repeats |

The lift half of the airspeed term is the one that cannot be put back, and the arithmetic is in
`WindDrift`'s header: a 5 m/s headwind on a 26 m/s disc is a 19 % airspeed increase, which on a
path already balancing gravity is about **0.4 g upward**. Pushed onto a path, that climbs the
disc out of it — a disc leaving its path is no longer flying a Tech Disc flight.

## How the test was run

Minoka Springs YELLOW 1 (`CourseLayoutRoot/CourseConditions(Clone) @(721,775)`), hole 1, where
the fairway is open. One release, repeated: the Explorer baseline of `../explorer-minoka` —
55 mph, 1118 rpm, hyzer 0, nose 0, launch 8°, aim +136° to the thrower's right, disc `7/5/0/175`.
The hole's own condition says *Calm Breeze*, so every wind below is a named one.

A wind is written `along/across/up` in metres per second against the throw's own aim — the air's
velocity, so a **headwind is a negative along number**. `Debug.WindOverride` names the wind a
whole session throws; a row's own `wind` column (`rows-wind.csv`) names one throw's and outranks
it. Both are harness switches, both are off in normal play, and both go through the same patched
`WeatherManager.GetWindAtPos`, which is what makes the two engines of a comparison mean the same
weather. `Debug.NoWind` outranks a named wind: it is the switch that makes a repeat repeatable.

`rows-wind.csv` — 12 rows, `--max-retries 0` so a throw that met something is dropped rather than
re-aimed, the round restarted to the same pad after each:

```
seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind
1,W-g-calm,game,55.000,1118.000,0.000,0.000,8.000,136.000,7/5/0/175,0/0/0
2,W-s-calm,sim,  ...                                        ...            0/0/0
3,W-g-head5,game,...                                        ...           -5/0/0
4,W-s-head5,sim, ...                                        ...           -5/0/0
5,W-g-tail5,game,...                                        ...            5/0/0
6,W-s-tail5,sim, ...                                        ...            5/0/0
7,W-g-cross5,game,...                                       ...            0/5/0
8,W-s-cross5,sim, ...                                       ...            0/5/0
9,W-g-head10,game,...                                       ...          -10/0/0
10,W-s-head10,sim, ...                                      ...          -10/0/0
11,W-s-head5b,sim, ...                                      ...           -5/0/0   (repeat of row 4)
12,W-s-cross10,sim, ...                                     ...           0/10/0   (double of row 8)
```

`mode=game` is the reference: the game's own `DiscFlightBehaviour`, handed the named wind every
step. `mode=sim` is the thing being tested: the path `POST /v2/flights` returned for that row,
with the wind term on its velocity. Rows 11 and 12 are the sim side checking itself.

```
bash analysis/flight-comparison/wind-minoka/run-wind.sh main      # run 1
bash analysis/flight-comparison/wind-minoka/run-wind.sh damped    # run 2
bash analysis/flight-comparison/wind-minoka/run-wind.sh off       # run 3
```

Run 1 (`cfg/W-wind.cfg`: `SimulatedFlightWind = true`, `WindStrength = 1`, `WindDragFraction = 1`,
no `Debug.WindOverride`) → `../data/wind-minoka.csv`. Run 2 (`cfg/W-wind-damped.cfg`, the same four
sim throws with `WindDragFraction = 0.35`) → `../data/wind-minoka-damped.csv`. All 16 rows
`clean=1`; `wind_samples_named` equals `wind_samples_asked` on every row, so the named wind was
answered on every sample and the hole's Calm Breeze never got in.

Run 3 (`cfg/W-wind-off.cfg`, `rows-wind-off.csv`): the option **off** with
`Debug.WindOverride = -5/0/0` armed and a row naming its own `-10/0/0` → `../data/wind-minoka-off.csv`.
All three threw the calm path — 88.1, 88.4, 87.2 m along and −17.5, −17.7, −17.3 m of the aim,
against run 1's calm sim row at 88.5 m and −17.9 m — with `wind_strength`, `wind_drag_fraction`
and the three bias columns at 0 and `wind_bias_samples` at 0, while `wind_samples_named` shows the
harness answering the named wind to everything that asked. A named wind with the option off is a
wind nothing applies: the switch off leaves the still-air path alone.

## What came back

Final lie, metres along the aim line and to one side (`−` = the thrower's left). Same release in
every row, so only the wind and the engine differ.

| wind | game (reference) | Δ vs its calm | path, drag 1.0 | Δ | path, drag 0.35 | Δ |
| --- | --- | --- | --- | --- | --- | --- |
| calm | 86.2 m, −19.3 m | — | 88.5 m, −17.9 m | — | 89.0 m, −17.1 m | — |
| head 5 m/s | 72.1 m, −22.3 m | **−14.1 m** | 47.7 m, −15.9 m | **−40.8 m** | 74.6 m, −17.3 m | **−14.4 m** |
| head 10 m/s | 45.7 m, −12.5 m | **−40.5 m** | 24.1 m, −8.5 m | **−64.4 m** | 53.4 m, −17.2 m | **−35.6 m** |
| tail 5 m/s | 87.9 m, −13.7 m | **+1.7 m** | 116.2 m, −22.1 m | **+27.7 m** | not run | — |
| cross 5 m/s (to the right) | 83.6 m, −6.2 m | **+13.1 m downwind** | 84.6 m, −6.2 m | **+11.7 m** | 86.9 m, −7.2 m | **+9.9 m** |
| cross 10 m/s (sim, drag 1.0) | — | — | 79.4 m, +7.6 m | **+25.5 m** | — | — |

Three things follow, and they are the answer:

1. **The push term matches.** A 5 m/s crosswind moved the game's disc 13.1 m downwind and a disc
   flying the path 11.7 m — within 1.4 m on a 84 m flight — and doubling the wind roughly doubled
   the drift (25.5 m). Carry is untouched on both sides (83.6 vs 84.6 m), exactly as the shipped
   step intends, since `WindPushForce` has no along-line component. Crosswind wind on a path
   works.
2. **The drag term overshoots, by about 3×.** A 5 m/s headwind costs the game's throw 14.1 m of
   carry and costs the same throw on a path 40.8 m. The reason is visible in the rows: under the
   headwind the game's disc *climbs and stays up* — apex above the release 4.28 → 7.28 → 9.81 m
   and duration 8.38 → 9.91 → 11.85 s from calm to 5 to 10 m/s — because the same airspeed
   increase that adds drag also adds lift, and the pitching moment settles the disc at a new angle
   of attack. A path-driven disc has neither half of that response: its pose is the path's, so the
   wind only slows it, and it lands early. Damping the drag half to `0.35` lands the 5 m/s
   headwind at −14.4 m against the game's −14.1 m, and the 10 m/s one at −35.6 m against −40.5 m.
   A tailwind over-carries at either setting (+27.7 m at drag 1.0 against the game's +1.7 m) for
   the same reason in reverse — a tailwind takes lift away, and nothing on a path can drop it.
3. **A named wind repeats.** Rows 4 and 11 are the same throw in the same named wind: 47.7 m and
   48.4 m apart, 0.7 m on the lie, with the accumulated wind bias −11.586 and −11.582 m/s — the
   term is deterministic, and the 0.7 m is the game's own roll and collision, not the wind. The
   gust factor is zeroed for a named wind, which is why this holds at all.

## The switches, and what to set

| key | default | what it is |
| --- | --- | --- |
| `TechDisc.SimulatedFlightWind` | `false` | put the game's two transferable wind terms on a disc flying a path. Off asks for nothing and adds nothing, and normal play leaves it off |
| `TechDisc.WindStrength` | `0.5` | both terms together, 0 to 2. `1` is the shipped step's own accelerations, which is what every run below was measured at; `0.5` is the default for play, because the shipped accelerations belong to a response a path cannot carry (see below) |
| `TechDisc.WindDragFraction` | `1` | the drag half alone, 0 to 1. `0.35` is where a headwind's carry loss matches the game's at this tee; `1` is the shipped drag, which overshoots by ~3×. It multiplies whichever shape `WindDragShape` chose |
| `TechDisc.WindPushFraction` | `1` | the crosswind push alone, 0 to 1. `1` is the shipped `WindPushForce` whole and is the value the crosswind rows above support; the key exists so an oblique wind can be read as one half or the other |
| `TechDisc.WindDragShape` | `Shipped` | which drag the along-line wind is read through: `Shipped` is the flat 1 every row in this file was thrown at, `Fitted` is the two-branch curve of [../wind-refit/README.md](../wind-refit/README.md) |
| `Debug.WindOverride` | empty | the wind a session throws, `along/across/up` m/s against each throw's aim, steady |
| a row's `wind` column | absent | one row's wind, outranking the box |
| `Debug.NoWind` | `false` | still air, and it outranks a named wind |

The default drag fraction stays at `1` on purpose: that is the reference implementation's own
acceleration, and the fitted value is a measurement of one tee, not the shipped behaviour. A run
that wants the game's *flight* rather than the game's *accelerations* sets `0.35`.

The default strength does not stay at `1`, and the two overshoots above are why: the shipped step's
accelerations are one part of a response, and the other parts - the lift the same airspeed adds, the
pitching moment that settles the disc at a new angle of attack, the climb and the longer flight that
follow - are precisely the halves a disc whose pose is written from a path every frame cannot have.
Whole, the accelerations took 40.8 m of carry off a 5 m/s headwind where the game's own throw lost
14.1 m, and gave 27.7 m back on a tailwind where the game's disc gained 1.7 m. `0.5` is the default
for play: a light wind moves the disc plainly without taking the flight away from the path, and a run
that wants the shipped acceleration asks for `1` in its own config, as the three runs here do.

One more thing both terms now hold, which the shipped step does not: nothing is applied below one
metre off the ground. `WindPushForce` already gates itself there; `AirSpeed()` - and with it the drag
this file copies - reads the hole's wind at any height, including the last metre of a flight, where a
disc is landing, rolling or about to be handed back. `WindDrift.FeelsWind` is that single gate, and
the handback line counts the frames it gated, so a flight that sampled the wind and moved nothing
reads as the gate rather than as a term that never ran.

## What the record carries

`data/wind-minoka.csv` and `data/wind-minoka-damped.csv`, 90 columns. New wind columns:
`wind_override` (the wind the throw was answered with, in words — taken at the launch line, since
the harness clears it when the throw completes), `wind_samples_named` and `wind_samples_calm`
against `wind_samples_asked`, then on `sim` rows only `wind_strength`, `wind_drag_fraction`,
`wind_bias_along`, `wind_bias_right`, `wind_bias_up`, `wind_bias_samples` — the velocity the wind
had taken off the path at the handback, in the thrower's words. A `game` row leaves those six
empty: the path metrics are the last path the harness flew, and a game row reading them would
report the throw before it.

Since those two files were written the row carries three more columns on `sim` rows —
`wind_lean_fraction`, `wind_lean_deg` and `wind_lean_peak_deg_per_s` — for the third wind term, the
pitching moment walked onto the disc's attitude (`src\TechDiscInput.Il2Cpp\WindLean.cs`). No
committed row of this folder has them, because no row of this folder was thrown with that term.

The launch line says `wind=OVERIDDEN to 5.0 m/s head (…)`, the landing line says
`wind: named: …, N samples taken, N answered with the named wind`, and startup says
`PATH WIND: ON at strength 1 … with the drag half at 1 of itself`. A patch that bound but never
ran is this build's known hazard, so the counts are the check that it did.

## What is not done, and what would be needed

- **No wind lift, no wind moment.** The path writes the pose every frame. Getting them would mean
  letting the game's aerodynamics own the attitude — which is `TechDisc.TunedFlight`, a different
  option that flies the game's engine with fitted numbers, not a path.
- **The along-line wind's carry effect is a drag correction, not a coupled flight.** Matching it
  at every wind strength and both directions at once needs the lift and moment halves, so one
  fraction cannot fit head and tail together; 0.35 fits a headwind and leaves a tailwind
  over-carried. The measurement above also says a *constant* fraction cannot fit one direction at
  two speeds - 0.35 lands the 5 m/s headwind and misses the 10 m/s one by 5 m, because the drag
  delta is read off the disc's own velocity and a disc slowed less keeps a bigger airspeed
  difference. [../../../plans/wind-refit-on-a-path.md](../../../plans/wind-refit-on-a-path.md) is the refit
  that replaces the halved default with a fitted two-branch curve, and what it has to throw to get
  one. [../wind-refit/README.md](../wind-refit/README.md) is that refit's own folder: the curve and
  where each anchor came from, the cells at both tees, the gate, and its residuals. This tee is its
  tee A - `bash analysis/flight-comparison/wind-refit/run-refit.sh a-head` (or `a-tail`, `a-cross`,
  `a-oblique`, `a-stopgap`), which runs the `head`, `tail`, `cross`, `oblique` and `stopgap` variants
  of `run-wind.sh` with the rows of this folder's `rows-head.csv` and friends. None of those rows has
  been thrown yet, and the committed sim rows of this file cannot be reused for the fit: they were
  thrown before the metre-high gate existed.
- **The path's ground is still its own flat plane**, `maxVerticalDrop` below the release, so the
  wind cannot move a disc onto terrain the path never saw; the disc is handed back to the game at
  the real ground, and the roll from there is the game's.
- **Only the disc's velocity is moved, not the path.** A disc is held inside 15 m/s of its path's
  velocity (`MaxWindBiasMps`); a run that reaches the cap says so in the log, because beyond it a
  disc is not flying a Tech Disc flight any more.
- **HUD and wind zone still read the hole's condition** during a named-wind throw. That is the
  harness being a harness; what the disc felt is in the row, not on the screen.
