# Where `tuned-flight-within-5m.md` stands — session log and the next move

Written 2026-12-05 during attempt 4 of the task that implements
[tuned-flight-within-5m.md](tuned-flight-within-5m.md). That file is the requirement and the
diagnosis; this file is the running record of what was built and measured since, what is green and
what is red, and the order the rest is to be done in. Nothing here replaces the plan.

## The state in one line

**The acceptance test is met.** `TechDisc.TunedFlight` on, wind off, the game's first touch within
5 m of the TechDisc flight on carry and within 5 m sideways, on Captain (13/5/-2/2), Explorer
(7/5/0/2) and Fuse (5/6/-1/0), measured in the shipped game: round 6, 18 clean throws, worst row
**3.99 m** carry and **2.98 m** sideways
([../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md)). The tuner
says the same thing read the way the game answers it: worst 3.98 m carry, 3.64 m sideways over the
36 fetched flights. `dotnet test tests\TechDiscPhysics.Tests` is **70 passed / 0 failed**,
`tools\panel-test.cmd` 321 passed, `tools\mod-gui.cmd --selftest` 178 passed.

## The rounds, and what each one was worth

| round | clean | worst carry | worst sideways | what changed before it |
|---|---|---|---|---|
| 1 | 11/18 | 12.96 m | 4.97 m | plan cause 1 and 2: whole edit in the file the game reads, targets read at each row's own touch depth |
| 2 | 18/18 | 16.55 m | 8.06 m | per-mold sections; refit |
| 3 | 18/18 | 23.06 m | 11.01 m | plan cause 3: the captured curve asset in the fit (`--curves`) |
| 4 | 18/18 | 26.14 m | 12.27 m | carry weighted like sideways in the cost, and the harness moving its own targets by the last round's gap |
| 5 | 18/18 | 5.35 m | 2.51 m | the target-moving loop replaced by the measured game transfer |
| 6 | **18/18** | **3.99 m** | **2.98 m** | refit on the transfer round 5 measured | **pass** |

Rounds 2-4 got *worse*, which is the finding worth keeping: `_sandbox\acceptance.py` moved the
fit's targets by the measured game/model gap times a gain, but that gap is a property of the
tuning it was about to change, so each round chased yesterday's flight. Round 5 stopped moving the
targets and measured the gap instead, in the game, per mold (`GameTransfer.cs`), and asked the fit
for the landing the game has to reach. That is the whole of the difference between round 4 and
round 5.

## Measured numbers, as they stand

| what | number | source |
|---|---|---|
| in-game acceptance, worst clean row over the three discs | carry 3.99 m, sideways 2.98 m, 18/18 clean | `analysis\flight-comparison\acceptance-r6-acc-*.csv`, [../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md) |
| the tuner, read as the shipped game answers it (`eval --game-bias`) | worst carry -3.98 m, worst right -3.64 m over 36 conditions: **within 5 m** | `eval --tuning analysis\tuned-physics\tuned-flight.cfg --curves analysis\tuned-physics\curve-capture.csv` |
| the same rows read as the model's own flat-plane landing | worst carry 6.43 m (`CAP-08`) | same command, the line above the transfer |
| the model on the game's own flights, calibration | mean carry 2.136 m, mean right 2.138 m, worst carry -6.11 m | same, the `game:` block |
| the game's disc against the model's flight of the same throw | DistanceDriver -2.55/-0.06 m, FairwayDriver -2.04/-0.90 m, Midrange -2.19/-0.29 m | `analysis\tuned-physics\game-transfer.csv` (round 6), `game-transfer-r5.csv` (round 5) |
| the model against a game throw frame by frame | carry +2.5…+3.3 m, roll ≤ 2.7 deg, nose ≤ 3.1 deg, over three clean Captain throws | [../analysis/tuned-physics/attitude-trails.md](../analysis/tuned-physics/attitude-trails.md) |

## What is built (this attempt's commit)

* **The flights.** `tools\techdisc-flights.py`: `--releases/--out/--drop/--limit`,
  `--targets/--depths/--target-drop`, `--rows/--aim`, `--flights/--compare/--tolerance`. 36 flights
  fetched, one request each, ≥ 30 s apart, token never printed, saved under
  `analysis\flight-comparison\data\techdisc-flights\` with `index.csv`; release file
  `flight-requests.csv` states the mold's **fade** (plan cause 4); targets read at each row's own
  touch depth (plan cause 2).
* **The curve asset and the trails, off the shipped game.** `Debug.AeroProbeFile`
  (`src\TechDiscInput.Il2Cpp\AeroProbe.cs`) samples a flying disc's own `GetCl/GetCd/GetCm` over
  angle and writes `curve,angleRadians,value` rows - `analysis\tuned-physics\curve-capture.csv`,
  three molds (plan cause 3). `Debug.AttitudeProbeFile` (`AttitudeTrail.cs`) writes the
  frame-by-frame trail `src\TechDiscPhysics\AttitudeTrails.cs` compares.
* **The tuner.** `AeroTuning.TuningFile` - a base plus `[MoldType]` sections; `fit` calibrates and
  tunes **per mold** and writes `tuned-flight.cfg` as the whole edit (plan cause 1);
  `TelemetryTargets` reads a curve capture per mold and a `--depths` file; `eval` reports the worst
  row per mold and answers the 5 m question with its exit code; `predict --depths`; `trail`.
* **The game transfer.** `src\TechDiscPhysics\GameTransfer.cs` - per-mold metres between the
  model's landing and the game's first touch - with `transfer` measuring them from an acceptance
  round's scores beside `predict`'s rows, `fit --game-bias` scoring stage 2 on the landing the game
  has to reach, and `eval --game-bias` reading the acceptance metric as the game answers it.
  `Tuner.WithGameTransfer` shifts only carry and right; stage 1 is not biased, because its rows
  *are* the game's flights.
* **The model, in two places that were wrong.** `FlightModel` now reads the lift/drag/moment curves
  at `aoa + AoaOffsetDeg` while keeping the true `aoa` for the aerodynamic frame: folding the
  offset into the frame let a tuning buy carry the game cannot. `Fitter.Scale(Carry)` is 15.0
  rather than 60.0, so carry and sideways cost the same metres, which is what the acceptance test
  asks for. `Program.Trail`/`Throw` resolve `TuningFile.For(moldType)` instead of reading a
  sectioned file as one `AeroTuning` - the earlier "the model cannot transfer a tuning" reading was
  a Captain flown on the Midrange numbers.
* **The plugin.** `TunedFlight.cs` picks the flying disc's mold's section at the throw; off touches
  nothing. Harmony patches applied 18; `tuned flight patch counts` lines in `BepInEx\LogOutput.log`
  through the acceptance rounds.
* **The harness** (`_sandbox\acceptance.py`, scratch, gitignored): one round per disc per session on
  Minoka Springs YELLOW 1 at aim +136, `Debug.NoWind`, pinned mold, `TechDisc.TunedFlight` on; each
  throw scored against its saved path read at that throw's own touch height; between rounds it
  measures the transfer and refits instead of moving targets.

## Tests

`tests\TechDiscPhysics.Tests` is 70. What moved, and why each was the right way round:

* `SavedFlightsTests` reads the sectioned files through `TuningFile` and the captured curve tables,
  which is what the fit minimized and what the game applies; the tuning test's "game-like" side is
  `model-calibration.cfg` and its tuned side is `tuned-flight.cfg` **alone**, because that file now
  carries stage 1 inside it - the earlier composition applied the calibration twice.
* The calibration test now asserts the calibration improves the model and holds it under 3 m of the
  game's own flights, not half of an identity error measured against the code's presets: with the
  asset's tables in the model the uncorrected model was already 3.7 m off, so "halve it" was a
  claim about the presets, not about the game.
* The tuning test asserts the plan's criterion in the tuner: the model's landing shifted by the
  committed `game-transfer.csv`, against the TechDisc flights, worst row under 5 m on carry and
  sideways.
* `EngineTests.HyzerRollsTheDiscToTheThrowersLeftForARightHandBackhandThrow` is read on the
  **captured** tables. On the code's presets it fails by the presets: the shipped moment curve is
  the other sign at a drive's angle of attack, so that test was asserting a disc the game does not
  fly. The forehand-drift test, the inertia tests and the precession split went green with the
  attitude-trail law, unchanged.
* `MathTests` adds a sectioned-file test and a `GameTransfer` test; the residual-scale test asserts
  carry and sideways share one scale.
* `DataTests` holds the 5 m criterion on the flights the tuning was actually fitted to
  (`techdisc-flights-targets.csv`); the older `simulated-path*.csv` rows, read at a dropped
  5.0/7.5 m plane, stay in the test that compares the two engines on one release, which is what
  they are a pair for.

## What is not done, and what the next session should do

1. **A tuned disc in a hole's breeze.** Fitted and accepted with the wind off; a simulated path has
   no wind at all, so the two disagree more in a breeze. todo-left-open item 7.
2. **Discs outside the three molds.** A putter, a roller, a forehand, turn outside -2..0, a mold
   riding on the base numbers - which were fitted with one midrange flight under them. Capture a
   putter's curves with `Debug.AeroProbeFile` before saying anything about one.
3. **`game-transfer.csv` is one number per mold.** `transfer` prints each row's spread around it
   (-3.6 to -0.4 m on a DistanceDriver's carry in round 6); a per-condition transfer, or a transfer
   that reads the hole's ground instead of a constant, is the honest next step if a round starts
   missing again on a new hole.
4. **A refit is not the thrown tuning.** `fit --curves analysis\tuned-physics\curve-capture.csv
   --game-bias analysis\tuned-physics\game-transfer-r5.csv --restarts 20` reproduces
   `tuned-flight.cfg` byte for byte; fitting on the newer round-6 transfer moves each mold by a few
   hundredths except the Midrange's fade acceleration (2.604 → 1.694), and reads the same within-5 m
   answer in the tuner. Any refit has to be thrown again before it is claimed - the game is the
   judge, and a round is ~65 min for three discs.
5. **Rounds 1-4's score CSVs are committed on purpose.** They are the record of a correction that
   made things worse; a future session that "improves" the harness should read them before
   re-deriving that loop. What those scores were scored from is committed beside them - the
   telemetry rows (`data\acc-<disc>-r1..r4.csv`), the touch depths their TechDisc paths were read
   at (`data\acc-depths-r1..r4.csv`), the harness rows thrown (`rows-acc-<disc>-r1..r4.csv`) and
   the target files each refit was fitted to (`data\techdisc-targets-r1..r4.csv`, and the
   `data\techdisc-targets-adjusted-r1..r3.csv` the target-moving loop produced). The r99 set is the
   harness's first smoke round, the one `AttitudeTrail.cs` cites.

## Re-checked end to end (attempt 5, 2026-12-05)

Nothing in the model, the plugin or the tuning changed; what was checked is that the record above
is reproducible from what is in git, because the claim is a number a reader cannot re-measure
without the game.

* `fit --curves analysis\tuned-physics\curve-capture.csv --game-bias analysis\tuned-physics\game-transfer-r5.csv
  --restarts 20` (5 min) writes `tuned-flight.cfg`, `model-calibration.cfg`, `model-combined.cfg`,
  `calibration.cfg`, `simulated-throws.csv`, `residuals.csv` and `report.md` byte for byte into a
  scratch folder - the tuning the game flew is what the committed inputs and code produce.
* `predict --tuning analysis\tuned-physics\tuned-flight.cfg --curves analysis\tuned-physics\curve-capture.csv
  --depths analysis\flight-comparison\data\acc-depths-r6.csv` reproduces
  `model-predictions-r6.csv` byte for byte, and `transfer --scores acceptance-r6-acc-*.csv
  --predictions model-predictions-r6.csv` reproduces `game-transfer.csv`; the same pair on round 5
  reproduces `game-transfer-r5.csv`. The older `model-predictions-r2..r5.csv` do not reproduce
  against the committed tuning, and are kept as records rather than regenerated: each was flown
  with the tuning its round was thrown with, and round 5's tuning file was overwritten by the refit
  that fed round 6. `tuned-flight-r4.cfg` is a kept copy of a tuning of that era, but it is not the
  one `model-predictions-r4.csv` flew - no committed file reproduces those rows, which is why they
  are read as what those rounds said and not as a claim about the tuning now in force.
* `eval --tuning analysis\tuned-physics\tuned-flight.cfg --curves analysis\tuned-physics\curve-capture.csv`
  still answers the 5 m question *yes* (worst -3.98 m carry, -3.64 m sideways, exit 0), and
  re-summing the committed round-6 score CSVs gives the table `acceptance.md` prints: 18/18 clean,
  worst carry 3.99 m, worst sideways 2.98 m, every row `pass`.
* Gates: `dotnet test tests\TechDiscPhysics.Tests -c Release` 70/70, `tools\panel-test.cmd` 321,
  `tools\mod-gui.cmd --selftest` 178, `dotnet build -c Release src\TechDiscInput.Il2Cpp` clean with
  the one known CS0472 warning.

## Machine notes

* `dotnet test tests\TechDiscPhysics.Tests -c Release --nologo` (0.6 s) is the gate.
  `tools\panel-test.cmd` (321) and `tools\mod-gui.cmd --selftest` (178) were re-run with the plugin
  that carries `AeroProbe`/`AttitudeTrail`.
* `eval` **without `--curves analysis\tuned-physics\curve-capture.csv`** flies the code presets and
  reports ~25 m errors - it is not the acceptance metric. Always pass the capture.
* Game driving: `bash _sandbox/run-measure.sh <cfg> <tag> game <n>` with `CARD`, `EXPECT_COURSE`,
  `ROWFILE`, `TELE` set (`_sandbox\acceptance.py:run_session` calls it through
  `C:\Program Files\Git\usr\bin\bash.exe`, because the `bash` on PATH has no `/bin/bash`). The game
  must stay foreground and fullscreen - alt-tab stops throws. Rows the hole cannot hold come back
  `DISCARDED`: a tree hit is not a flight to fit.
* CSV rows the harness writes can carry commas inside a quoted `discard_reason`; anything that
  parses them must honour quotes (`Program.SplitCsvLine` does - naive splitting silently lost the
  Midrange rows and their transfer).
* `residuals.csv` is normalised residuals; metres are `target − simulated`. Literal Windows paths in
  python/PS1 strings must stay `analysis\tuned-physics\tuned-flight.cfg` - a bare `\t`/`\f` has
  corrupted files twice.
