# The tuned flight engine has to land within 5 m, on several discs

Written 2026-11-27 at the start of attempt 2 of task `vcixpTMQc4u8`. This is the plan for the
next session, and the acceptance test it has to pass. The option itself is built and committed
(`X1.(main).45`, `7ea94ed`); what it does is not yet close enough, and this file says by how much
and what to change.

**The test is met.** With `TechDisc.TunedFlight` on and the wind off, on Minoka Springs YELLOW 1,
eighteen clean throws - six Captain, six Explorer, six Fuse - the game's first touch came down
within **3.99 m** of the Tech Disc flight's carry and **2.98 m** of its sideways line on the worst
of them ([../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md) is the
row table and the five rounds it took to get there). Per mold the tuning now holds a section in
`tuned-flight.cfg`, and read as the shipped game answers it the tuner says the same thing:
worst 3.98 m carry, 3.64 m sideways over the 36 fetched flights
(`eval --tuning analysis/tuned-physics/tuned-flight.cfg --curves analysis/tuned-physics/curve-capture.csv`,
which prints both readings and answers the 5 m question with its exit code).

Four causes, four changes: the file the game reads now carries the whole edit per mold (cause 1),
the server's path is read back at the height the game's disc actually touched at (cause 2), the
model flies the disc's own captured curve tables instead of the three presets in the code
(`Debug.AeroProbeFile`, cause 3), and the release file states the mold's fade so a target row and
a Captain row mean the same throw (cause 4). What this plan did **not** assume: the game's disc
meets this hole's ground about 2 m short of where the model's flat plane is crossed, on every mold,
which is measured rather than modelled (`analysis/tuned-physics/game-transfer.csv`,
`fit --game-bias`) - and the harness's round-to-round target-moving loop, which this file's own
first version left in `_sandbox\acceptance.py`, diverged for four rounds and was replaced by that
measurement.

**What of the order of work below is built, and what each round measured, is in
[tuned-flight-within-5m-status.md](tuned-flight-within-5m-status.md).** Read it before re-running
anything: the rounds it records are the state of the folder, and a refit is not the same tuning as
the one that was thrown.

Read first: [game-physics-vs-techdisc.md](game-physics-vs-techdisc.md) for the two flight engines
and option D, [../analysis/tuned-physics/README.md](../analysis/tuned-physics/README.md) for what
the fit was fitted on, and `G:\work\git\pithagoras\data\task-briefs\vcixpTMQc4u8\task-brief.md`
for the standing instructions (do not commit that brief).

## The acceptance test, and nothing less

With `TechDisc.TunedFlight` on and the wind off, the game's flight must agree with TechDisc's
flight to **within 5 m on carry and within 5 m sideways**, and that must be shown on **several
discs** - at least Captain (13/5/-2/2), Explorer (7/5/0/2) and one mid or putter - measured **in
the shipped game** as well as in the tuner. Mean error is not the test; the worst disc and the
worst condition are.

The task says one final accepted answer must contain `<PROMISE>THIS TASK IS DONE</PROMISE>`. Do
not print it while that test is unmet, and do not print it at all if it cannot be met.

## Where the miss comes from, measured

The pair that checked the option (`plans/game-physics-vs-techdisc.md`, option D) threw one pinned
Captain release on Canon Park 1, wind off:

| | along the aim | across it |
|---|---|---|
| game as installed | 89.1 m | 16.0 m left |
| game, tuned | 94.8 m | 25.9 m right |
| TechDisc's flight for that release | 120.6 m | 31.9 m right |

Sideways went from 48 m apart to 6 m. Carry is still **25.8 m short**. Four causes, and they are
in the order that has to fix them.

**1 - the game gets less than the fit measured.** `fit` writes `tuned-flight.cfg` as the stage-2
tuning (`Applied`), but stage 2 was fitted on `Applied ∘ Calibrated`. The game applies the file,
so the game runs the shorter half of the edit. Measured:

    dotnet run --project src/TechDiscPhysics -c Release -- eval --tuning analysis/tuned-physics/tuned-flight.cfg
    sim: 17 conditions, mean |error| carry 17.368 m, right 18.298 m

not the report's stage-2 9.5 m / 6.9 m. Fix: the file the game reads carries the whole edit, and
`eval` on that file alone is the acceptance metric - which was later read again, because the game's
disc touches this hole's ground about 2 m short of where the model's flat plane is crossed, so the
metric is `eval --game-bias analysis\tuned-physics\game-transfer.csv` and the tuner prints both
readings. The 5 m has to be true there before it is true in game.

**2 - the targets are said at the wrong height.** The saved `sim_*` rows end at the flat plane the
request asked for, 5 m below the release; the game's disc meets this hole's fairway about 1 m
below the release, and the game's number is its first touch of that ground. A carry read at one
height against a touch at another is not a comparison, and it is worth most of the 25.8 m. Fix:
ask for each flight with a plane deep enough that no fairway cuts the path short, keep every
sample, and read the path back at the height the game's disc actually touched at.
`tools/techdisc-flights.py` is written for exactly that and has not been run:
`--releases <file> --out <dir> --drop 6` fetches and saves each path with its index, and
`--targets <dir> --csv <file> --target-drop <metre>` writes the flights as rows
`src/TechDiscPhysics` already reads, each ended at the fairway's height. It needs a release file
(`id,disc,mold_type,speed,glide,turn,fade,weight_g,dia_m,mph,rpm,launchAngle,hyzerAngle,
noseAngle,forehand,lefty`).

**3 - the model flies preset curves, not the shipped curve asset.** `AeroMath.GameCurvePresets`
are the three coefficient sets copied out of `DiscFlightCurves.SetAnimationCurvesDriver/Mid/
Putter`; a mold's real `AnimationCurve` asset is not in this repo and nothing writes it. Stage 1
of the fit is the stand-in, and its residual - mean carry error 5.4 m before any tuning is
applied - is the floor under everything above it. Fix: one plugin switch, `Debug.AeroProbeFile`,
that samples the flying disc's own `GetCl/GetCd/GetCm` over angle and writes
`curve,angleRadians,value` rows; run the shipped game once per mold class thrown; refit with
`fit --curves <capture.csv>`. `DiscFlightCurves.GetCl(AoA)` is `cl.Evaluate(AoA)` and the angle
is in **radians**. The reader already exists (`TelemetryTargets.CurveCapture`, `fit --curves`);
the writer does not. Probe with the tuning off, or the capture records the tuned curves.

**4 - TechDisc's `flightNumbers` carry no fade; the game's mold does.** The API body takes
speed, glide, turn and weight. Captain is 13/5/-2 with fade 2, and the tuner's turn and fade
terms are accelerations per flight number, so a target row that says fade 0 and a game disc with
fade 2 make the same fitted number mean two different throws. The release file and the rows it
produces must state the mold's fade.

## Data from the TechDisc servers

Up to about **50 data sets**, and **at least 30 seconds between requests** - `tools/techdisc-flights.py`
defaults `--pause 30` and waits out a `429` on `Retry-After`; keep both. A `422` is not retried,
because the guide says not to retry the same request. The play token is
`%LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters\TechDiscInput\play-token.txt` (209 chars,
fingerprint `245f0c48`, expires 2027-01-24Z) and is never printed. Everything else keeps using
the flights already saved in `analysis/flight-comparison/data/`.

Suggested budget: ~18 Captain, ~10 Explorer, ~8 mid, ~6 putter, spread over speed 40-75 mph,
hyzer -10/0/+10, launch 4/8/12, spin from the measured ratio (55 mph came off at 1118 rpm, so
~20.3 rpm per mph unless a release states its own).

## Order of work

1. Fetch the flights (`<= 50`, `>= 30 s` apart), save the paths.
2. Add `Debug.AeroProbeFile` to the plugin, build, run the shipped game once over the molds
   thrown, and capture the curve tables.
3. Feed both into the tuner: `--curves` for the asset, the new targets CSV for the TechDisc rows.
4. Make the game-facing file the whole edit, and read acceptance off `eval`.
5. Refit. If one global set of ten numbers cannot hold every disc inside 5 m, tune per mold
   class - the plugin knows `DiscMold.moldType` and can apply the class's section.
6. Throw it in the shipped game: each fetched release, on each disc, `TunedFlight` on, wind off,
   and compare the game's first touch against the saved path read at the height that touch
   happened at. Table of metres per disc and condition, pass/fail per row.
7. Write the metres into `analysis/tuned-physics/report.md`, `README.md`,
   `analysis/tuned-physics/README.md`, this file and the tests, and say plainly which rows pass
   and which do not. Close [todo-left-open.md](todo-left-open.md) items 7 and 8 as far as they go.

## Commands

    dotnet build src/TechDiscPhysics -c Release
    dotnet test tests/TechDiscPhysics.Tests -c Release --nologo   # 70 today
    dotnet run --project src/TechDiscPhysics -c Release -- fit --out analysis/tuned-physics
    dotnet run --project src/TechDiscPhysics -c Release -- eval --tuning analysis/tuned-physics/tuned-flight.cfg
    dotnet build -c Release src/TechDiscInput.Il2Cpp              # one known CS0472 warning
    cmd //c "tools\panel-test.cmd"                                # 321 today
    cmd //c "tools\mod-gui.cmd --selftest"                        # 178 today

Driving the shipped game, all scratch and untracked and all of it working: `_sandbox/run-measure.sh <cfg> <tag> game|sim [n]`,
`_sandbox/run-tuned.sh`, configs `_sandbox/cfg/M-game.cfg`, `_sandbox/cfg/TU-off.cfg`,
`_sandbox/cfg/TU-on.cfg`, rows `analysis/flight-comparison/rows-game.csv`, log
`_sandbox/game-full/BepInEx/LogOutput.log`, `_sandbox/fg.ps1` to bring the window forward (every
script needs it, Unity takes no input from a background window). PowerShell needs
`-ExecutionPolicy Bypass`. Skills worth reading before driving the game: `check-techdisc-mod`,
`drive-game-from-screenshots`.

## Things that already cost time

* **IL2CPP compiles short methods into their callers.** `DiscFlightBehaviour.AngleOfAttack` and
  `DiscFlightBehaviour.SetInertiaTensor` were patched first and measured 0 calls; the edits moved
  to the curve reads and to the `Throw` that writes the inertia tensor. Patch where the value is
  used or written, and check the counts the `ThrowComplete` postfix logs. Patch count is 18 and
  the line is `Harmony patches applied: 18`.
* `ForceMode.Force` divides by mass, so turn and fade go in as `accel * rb.mass`.
* `residuals.csv` holds residuals **normalised** per metric (carry 60, right 15, apex 5, air
  time 5, end spin 300). Metres are `target - simulated`, never the `residual` column.
* Literal Windows paths in docs, PS1 and python must be `analysis\tuned-physics\tuned-flight.cfg`;
  a stray `\t`, `\f` or `\b` inside those strings has corrupted files twice.
* The option stays default-off and off touches nothing. Wind stays in the game's flight; it is
  zero only while the numbers are found.
* Commits take the `X1.(main).NN` prefix from this repo's hooks; the next is `X1.(main).46`.
