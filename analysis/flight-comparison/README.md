# Flight comparison: the game's physics vs the TechDisc simulation

Everything here is measured in the shipped IL2CPP build of Disc Golf Masters with
`TechDiscInput.Il2Cpp.dll` staged into `_sandbox/game-full`, driven by `run-measure.sh` (kept
here; it is a driver, not part of the plugin). The throw matrix is `matrix.py`, the throws are made
by the plugin's measurement harness (`Debug.ThrowScriptFile`), and each throw is written to a
telemetry CSV by `FlightRecorder` while it flies.

## What the two sides are

| side | what flies the disc | telemetry file | rows |
|---|---|---|---|
| game physics | `DiscFlightBehaviour` and the game's own aerodynamics | `data/game-physics-windoff.csv` | one row per thrown line, `mode=game` |
| TechDisc simulation | the path `POST /v2/flights` returned, put onto the disc by `SimulatedFlight` | `data/simulated-path.csv` | one row per kept game throw, `mode=sim` |

The sim rows are the game session's kept throws, same release numbers and same release line,
written by `sim-rows.py` - the same dataset on both engines, which is what makes the difference
between them a difference in physics rather than a difference in what was thrown.

## The hole and the disc

`course=Bronze`, `hole=1`, `pin=Default` - the course and hole the front end had selected for the
offline SOLO game, Canon Park in the scene. Every row carries `course`, `hole`, `pin` and the
release point (`start_x/y/z`) so a run cannot quietly move to another tee: the driver stops a
session whose first throw reports a course other than the one the dataset is on.

The disc is pinned by `Debug.FixDisc` / `Debug.FixDiscMold = Captain` - a DistanceDriver,
13 speed / 5 glide / -2 turn / 2 fade, 175 g. Without the pin a round restart changes the disc in
the bag between throws, which was measured: the first session's rows came back on different
molds, and a throw that changes one release number then also changes the disc.

## Wind

`Debug.NoWind` answers `Vector3.zero` from `WeatherManager.GetWindAtPos` - both overloads, the
`out float gustFactor` one included, whose metadata parameter is by-ref. Wind is off for the
aerodynamics only: the hole's own `CourseCondition`, HUD label and particles stay as they are, so
the row still says what the hole's wind would have been (`wind_course`, e.g.
`Gentle Breeze 5.0 m/s`). Every row of both sessions carries `wind_off=1` and
`wind_samples_asked == wind_samples_calm`, which is the difference between "the patch was
installed" and "this flight was actually flown in still air".

`Debug.WindOverride` is the same two prefixes answering a wind a run *names* instead of calm -
`"along/across/up"` metres per second against each throw's own aim, a headwind a negative along
number, steady for the length of the throw with the gust factor zeroed so a repeated row repeats.
A harness row can name its own in the optional `wind` column, which outranks the config key, and
`Debug.NoWind` outranks both. That is what makes a wind condition testable at one tee: the game's
own aerodynamics are handed the named vector every step, so a `game` row is the reference for what
a wind does, and a `sim` row with `TechDisc.SimulatedFlightWind` on is the thing being compared -
the wind term put on the path's velocity. `wind-minoka/README.md` is that measurement, on the open
fairway of Minoka Springs YELLOW 1: the downwind push moves a path's disc about where it moves a
disc of the game's own, and the drag the changed airspeed adds overshoots the game's carry by
about three times because the wind's lift half cannot be applied to a pose the path overwrites
every frame, and the moment that settles the game's disc is applied only as an attitude walk
(`src\TechDiscInput.Il2Cpp\WindLean.cs`, `wind_lean_deg`) rather than as the climb it buys the
game's disc. Rows of these runs say which wind they flew
(`wind_override`, in words) and what the term did (`wind_bias_along`, `wind_bias_right`,
`wind_bias_up`, `wind_bias_samples`), and a `game` row leaves the four bias columns empty.

## The conditions

One baseline, then one release number changed per condition, three throws each, every row at the
same release line (`--aim`, see below):

| id | changed from the baseline |
|---|---|
| `B` | nothing - 55.0 mph, 1118 rpm, hyzer 0, nose 0, launch 8 deg |
| `S40`, `S70` | release speed 40 and 70 mph, baseline spin kept |
| `L3`, `L14` | launch angle 3 and 14 deg |
| `H-12`, `H+12` | hyzer angle -12 (anhyzer) and +12 deg |
| `P560`, `P1650` | spin 560 and 1650 rpm |

`matrix.json` is the plan; `matrix.py` writes `rows-game.csv` and `rows-sim.csv` from it, and
`compare.py` groups rows back into conditions from it.

## What counts as a data point

`FlightRecorder` decides per row, and the row keeps the reason either way:

- a hit on a hard collider layer (`TerrainTrees`, `Obstacles`, ...), on the chains or basket, a
  penalty, a one-frame loss of speed, or a foliage count above `Debug.MaxFoliageHits` discards a
  game row;
- foliage at or under the tolerance keeps the row and says `clean (brushed n foliage ...)`;
- on a `sim` row the game's penalty flag and the speed drop at the end of the path are recorded
  but do not discard it, because the path stops the disc by design and the game's rules are not
  judging a throw the harness moved.

`after-throw.py` reads the row after each throw and answers `KEEP`, `RETRY` (arm the same throw
again, and after the repeats turn the release line away from the side the throw drifted to) or
`DROPPED`. `fill-rows.py` writes rows for the conditions a session left short, each from a line
turned away from the side that condition drifted to, and those rows join their condition in
`compare.py`.

## Finding the line

`rows-aim.csv` and `rows-aim2.csv` are aim sweeps: the baseline release turned by a few degrees,
one throw per aim, to find a corridor a throw can fly without meeting the woods. `-12 deg` came
down clean at this tee and is the aim the matrix was thrown at; the sweep's rows are kept in
`data/aim.csv` and `data/aim2.csv` as the record of why that aim was chosen.

## Files

- `matrix.py` - the throw matrix, writes the harness row files and `matrix.json`.
- `after-throw.py` - keep / retry / drop, and appends the retry rows.
- `fill-rows.py` - rows for conditions left short, from a turned release line.
- `sim-rows.py` - the sim session's rows, from the game session's kept throws.
- `compare.py` - `flight-comparison-report.md` and `per-condition.csv`.
- `run-measure.sh` - the driver a session runs on: stages the dll and a config into a scratch
  game copy, launches it, walks the menus onto a hole, throws the rows, restarts the hole after
  each throw and asks `after-throw.py` whether the throw counts. Its paths are this machine's.
- `data/*.csv` - the telemetry, 81 columns, one row per throw, including the discarded ones.
- `rows-*.csv` - the harness inputs actually thrown, including appended retry rows.

## The roster rounds

`plans/tuned-flight-every-disc.md` threw the whole bag on the Driving Range rather than one disc
from Canon Park, and those sessions are here:

| file | what it is |
|---|---|
| `data/acc-roster-base.csv` | the untuned game, 27 rows: three throws of each of the nine discs |
| `data/acc-roster-tuned1.csv` | the same 27 rows on class tables alone |
| `data/acc-roster-acc.csv` | 30 rows on the first per-disc corrections - the round that measured the transfer the shipped tuning is fitted with |
| `data/acc-roster-acc2.csv` | 34 rows on a fit leaning on a transfer measured against the wrong model flight; kept because [../tuned-physics/acceptance.md](../tuned-physics/acceptance.md) reads that mistake out of it |
| `data/acc-roster-acc3.csv` | 33 rows on the shipped tuning: every disc inside 10 m |
| `data/acc-maverick-extra.csv`, `data/acc-maverick-x1.csv`, `data/acc-roster-trust-extra.csv` | the extra throws that take a disc to the six rows its own section is fitted on |
| `data/acc-roster-wind.csv` | one release thrown twice, tuned and untuned, in a headwind and a crosswind |
| `acceptance-roster-acc3.csv` and its siblings | each round scored against the TechDisc path of its own row, `game - TechDisc` in metres |
| `wind-roster.md` | what the wind does to a tuned disc and to an untuned one - the wind cannot be scored against TechDisc, because the API answers still air, so it is measured as a difference |

`tools/acceptance/run-discs.py` throws a roster round and watches it, `tools/acceptance/roster-data.py`
joins the TechDisc answers and the touch heights into one committed set, `tools/acceptance/all-discs.py`
writes [../tuned-physics/all-discs.md](../tuned-physics/all-discs.md) from the result, and
`tools/acceptance/wind-compare.py` writes `wind-roster.md`.

## What came out

`flight-comparison-report.md` is the analysis; `per-condition.csv` is the same table in machine
form. In short:

- With the wind off, the game's aerodynamics repeat a release state exactly - apex to the
  centimetre, air time to within half a second - and carry repeats to centimetres where the disc
  comes down on level ground. What still varies is the ground and the trees, not the air.
- On the same release numbers the TechDisc path carries this disc 8 to 33 m further than the
  game's physics flew it, and drifts to the thrower's right where the game's disc came down to
  their left; the two agree on height within about 2 m.
- `S70` has no clean game row: every 70 mph throw from this tee met the woods or took a penalty,
  on the matrix line and on the turned lines tried, and the report says that instead of averaging
  around it.

## How a run is staged

`tools/build-deploy-il2cpp.ps1` builds the plugin and stages it; the driver copies the built dll
and a config into `_sandbox/game-full`, launches the game, and walks the front end (Play, the
course, Play) or takes the hole the game came back into. The config values a measurement run uses
are:

```
NoWind = true
RecordFlight = true
ScriptFlightNumbers = 13/5/-2/175   (the disc a row names no disc for)
Launch.AimOffsetDeg = 0             (each row carries its own aimOffsetDeg instead)
SimulatedFlight = false           (true for the sim session)
FixDisc = true
FixDiscMold = Captain
MaxFoliageHits = 8
RestartHoleAfterThrowSec = 8
RestartIfThrowStallsSec = 45
SessionTag = <the tag written into every row>
ThrowScriptFile = <rows-*.csv>
FlightLogFile = <data/*.csv>
```
