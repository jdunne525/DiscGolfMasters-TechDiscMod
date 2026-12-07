# The wind refit: the fitted drag curve, the cells it is fitted on, and what it has to agree with

This folder is the route and the record of
[../../plans/wind-refit-on-a-path.md](../../plans/wind-refit-on-a-path.md): refitting the wind put
on a disc flying a Tech Disc path so that its **flight** matches the game's flight, rather than its
accelerations matching the game's accelerations. The curve itself is
[`src/TechDiscInput.Il2Cpp/WindResponse.cs`](../../src/TechDiscInput.Il2Cpp/WindResponse.cs),
`TechDisc.WindDragShape = Fitted`; the shape it is multiplied by is `TechDisc.WindDragFraction`, and
the other half of the term is `TechDisc.WindPushFraction`.

**State of this folder: the route is built, the rows are not thrown, and the gate is unmet.** No row
at either tee has been scored against the gate, so `WindResponse.GateMet` is `false`, the default
shape is `Shipped` and `TechDisc.WindStrength` stays at the `0.5` stopgap. Nothing in play reads the
curve until a run asks for it by name.

## Why a curve instead of a number

The only committed wind measurement is
[../wind-minoka/README.md](../wind-minoka/README.md), one release at Minoka Springs YELLOW 1 flown
twice - once by the game's own aerodynamics, once on the `POST /v2/flights` path with the wind term
on its velocity. Its Δ against its own calm row:

| wind | game Δcarry | path at strength 1, drag 1 | drag 0.35 | what the fit needs |
| --- | --- | --- | --- | --- |
| head 5 m/s | −14.1 m | −40.8 m | −14.4 m | 0.35, measured |
| head 10 m/s | −40.5 m | −64.4 m | −35.6 m | ~0.46, inferred from those two sim rows and that game row |
| tail 5 m/s | +1.7 m | +27.7 m | not run | ~0.06, inferred |
| cross 5 m/s | +13.1 m drift | +11.7 m drift | — | **1**, this half already matches |
| cross 10 m/s | not run | +25.5 m | — | a game row is missing |

One constant cannot sit in that table: `0.35` lands the 5 m/s headwind and misses the 10 m/s one by
4.9 m, and the reason it misses is feedback - `DragDeltaAccel` is read off the disc's own velocity,
so a disc slowed less stays faster and keeps a bigger airspeed difference. And the two directions of
the along-line air are not one curve, because the half of the game's response a path cannot carry is
a different half on each side of it: against a headwind it is the lift and the climb (the game's
apex above the release went 4.28 → 7.28 → 9.81 m and its duration 8.38 → 9.91 → 11.85 s from calm to
5 to 10 m/s), with a tailwind it is the lift loss and the early drop (the game's disc gained 1.7 m
where a path-driven disc gained 27.7 m).

## The curve, and where each anchor came from

`WindResponse.DragDirectionFraction(alongMps)` is piecewise-linear over |along-line air| on the
branch the sign chooses - head where the air brakes the disc, tail where the air drives it - 0 at
calm, held at its last anchor beyond 10 m/s.

| along m/s | head | tail | where the number comes from |
| --- | --- | --- | --- |
| 0 | 0.00 | 0.00 | calm: no airspeed difference, so no delta and nothing to damp |
| 2.5 | 0.18 | 0.03 | interpolated; thrown at no speed yet, at either tee, on either disc |
| 5 | 0.35 | 0.06 | **head 5 measured** (drag 0.35 gave −14.4 m against the game's −14.1 m); tail 5 inferred from the game's +1.7 m against the term's +27.7 m |
| 7.5 | 0.41 | 0.08 | interpolated; the game was never thrown at this speed |
| 10 | 0.46 | 0.10 | head 10 inferred between the two committed sim rows at that wind; tail 10 is a deliberate upper bound with no game row behind it |

Only one of those twenty numbers is a measurement. `tools\panel-test.cmd` checks the anchors, the
interpolation, the clamp, that calm answers 0 and that the two branches never cross - the shape is
checkable even while its values are provisional, because a fitted curve nobody can check is a number
nobody can defend.

**Residuals of the curve as it stands**, against the committed rows it was inferred from:

| cell | the game's Δ | what the fitted shape would give at strength 1 | residual |
| --- | --- | --- | --- |
| head 5 | −14.1 m | −14.4 m (the measured anchor) | 0.3 m |
| head 10 | −40.5 m | −40.5 m by construction of the 0.46 anchor | 0, by construction - not a measurement |
| tail 5 | +1.7 m | +1.7 m by construction of the 0.06 anchor | 0, by construction - not a measurement |
| cross 5 | +13.1 m drift | +11.7 m (push at 1) | 1.4 m |

The head-10 and tail-5 rows of that table are the curve being read back into the rows its anchors
were solved from, which is arithmetic, not evidence. The evidence is the gate below.

## What is deliberately not fitted

The wind's lift delta. The path writes the disc's pose every frame, so a
lift delta on a path already balancing gravity is about 0.4 g upward at a 5 m/s headwind and climbs
the disc out of its own path. Turnover relative to the wind is not fitted here either, and no longer
for the reason this said when it was written: the pitching moment's wind part is applied as an axis
walk by `src\TechDiscInput.Il2Cpp\WindLean.cs` (`TechDisc.WindLeanFraction`), which moves the disc's
attitude and not its line, carries no fitted constant, and is scored by trails rather than by this
curve's landing rows - see [../wind-minoka/README.md](../wind-minoka/README.md).
This curve still claims carry, drift and duration, not attitude. A path stretched in time was
rejected for the same reason - it moves the disc off its spatial path, which is what the option
promises to fly, and it moves the handback point. The coupled answer is a different engine:
`TechDisc.FlightEngine = TunedBaseGameEngine`, where the game's aerodynamics own the attitude.

## The route

```
bash analysis/flight-comparison/wind-refit/run-refit.sh a-head      # tee A, Explorer
bash analysis/flight-comparison/wind-refit/run-refit.sh a-tail
bash analysis/flight-comparison/wind-refit/run-refit.sh a-cross
bash analysis/flight-comparison/wind-refit/run-refit.sh a-oblique
bash analysis/flight-comparison/wind-refit/run-refit.sh a-stopgap   # the 0.5 default's own rows
bash analysis/flight-comparison/wind-refit/run-refit.sh b-head      # tee B, Driving Range, Captain
bash analysis/flight-comparison/wind-refit/run-refit.sh b-tail
bash analysis/flight-comparison/wind-refit/run-refit.sh b-cross
bash analysis/flight-comparison/wind-refit/run-refit.sh b-oblique
```

`a-*` hands off to [../wind-minoka/run-wind.sh](../wind-minoka/run-wind.sh), whose `head`, `tail`,
`cross`, `oblique` and `stopgap` variants are the cells; their cfgs and row files sit beside that
script (`cfg/W-head.cfg`, `rows-head.csv`, …) because that is the tee's existing route. `b-*` stages
`cfg/R-refit-b-<cells>.cfg` into `_sandbox/cfg/`, walks the game onto the flat field through
`Debug.DrivingRangeOnHole` with `_sandbox/dr-range.sh`, and throws with `_sandbox/throw-loop.sh`.
Both tee A and tee B throw with `--max-retries 0`: a throw that met something is dropped and said,
not re-aimed, because these sessions compare winds, not aims.

Rows go to `../data/wind-refit-a-<cells>.csv` and `../data/wind-refit-b-<cells>.csv`. Each file
carries its own calm pair (two sim throws and one `game` reference), so a wind's Δ is computable
from the file it came from. The fit uses `touch_carry` (through the air) as well as `final_carry`
(after the game's roll): a curve that matches the lie but not the touch is matching the roll by
accident.

**The committed sim rows cannot be reused.** They were thrown before `WindDrift.FeelsWind` existed,
so they had wind applied below the metre and any curve fitted to them is a curve for the ungated
code. The `mode=game` reference rows are still valid - the game's own push gate is unchanged and its
airspeed term reads wind at any height on purpose - but every sim row of the fit is a new throw.

Cost: 54 rows at tee A (15 + 15 + 15 + 9, plus 10 stopgap rows), 54 at tee B. Roughly 55 s per throw
with a restart to the same pad, so about 55 min of throwing per tee plus a boot per session. Fit tee
A on the Explorer first - it is the only cell set with committed `game` references at two wind
speeds - then check the curve at tee B and on the second disc. Do not fit on both tees at once, or a
disagreement between them has no owner.

Before any tee B curve is read, that tee has to prove a named wind reaches a course whose own
condition is Calm: `wind_samples_named == wind_samples_asked` on its named rows. `../acceptance-dr-1.csv`
proves the route throws on the field in calm air; named air on that field has never been thrown.

## The gate

Δ against the game's Δ in the same file, `clean=1` rows only:

| cell | gate |
| --- | --- |
| head 2.5, 5 m/s | Δcarry within 3 m, drift within 2 m |
| head 7.5, 10 m/s | Δcarry within 5 m |
| tail 2.5, 5 m/s | Δcarry within 3 m |
| tail 7.5, 10 m/s | Δcarry within 5 m |
| cross 5, 10 m/s | drift within 3 m, carry untouched to 2 m |
| oblique both signs | drift and carry each within 4 m |
| duration, head rows | within 1.5 s - reported, and expected to miss at the strong heads, because the climb is the half a path cannot have |
| every row | `clean=1`, `wind_samples_named == wind_samples_asked`, `wind_gated_frames > 0` on the head rows, no new `hard_stop`/`spike`, `touch_rpm` within 15% of `rpm` |

**Met at tee A and tee B and on both discs**: `TechDisc.WindDragShape` defaults to `Fitted`,
`TechDisc.WindStrength` goes back to `1`, `WindDragFraction` stays `1`, and this README holds the
re-fitted anchors and the residuals with the CSVs beside them.

**Not met**: the `0.5` stopgap stays the play default, `WindDragShape` stays `Shipped`, and
[../wind-minoka/README.md](../wind-minoka/README.md) and
[../../plans/todo-left-open.md](../../plans/todo-left-open.md) item 9 say in the same words that the
path option's along-line wind is a damped drag rather than a coupled flight, and that
`TunedBaseGameEngine` is what a wind flight should use.

## What a row says about the wind

Three columns join the row's wind block, and the gate and the fit both need them:
`wind_push_fraction`, `wind_drag_shape` (the word `WindResponse.Key` writes) beside the existing
`wind_strength` and `wind_drag_fraction`, and `wind_gated_frames` - the frames the disc was under a
metre off the ground, sampled and applied to nothing. A row that cannot say which shape flew cannot
be used to fit one, and a fit that does not know how much of a flight was below the metre is a fit to
a flight it did not see.

## Interim setting that needs no code

`WindStrength = 1` with `WindDragFraction = 0.35` gives the headwind the measured match (−14.4 m
against −14.1 m) and the crosswind the measured match (11.7 m against 13.1 m) at the cost of leaving
the tailwind over-carried. It is not "half of what was being seen", so it is not what play ships on;
it is listed so the choice is made on purpose rather than by default. It is exactly what
`cfg/W-wind-damped.cfg` of the tee A route already runs, and it is not a fit for the same reason
`0.35` is not one: it is one number at two speeds.
