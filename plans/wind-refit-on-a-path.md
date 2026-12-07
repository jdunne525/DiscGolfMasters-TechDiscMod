# Refitting the wind on a simulated path, so it matches the game's flight rather than the game's accelerations

Written because the default was halved and the halving is not a fit. `TechDisc.WindStrength`
is `0.5` (`WindDrift.DefaultStrength`) because the task asked for about half of what was being seen,
and half of an over-strong term is still the wrong term in the wrong directions. This plan is the
refit: what to measure, what to fit, where the fitted numbers live, what the defaults become, and
what the gate is that says the refit landed.

**Read `analysis/flight-comparison/wind-minoka/README.md` first.** It holds the only wind
measurement in the repo, and every number below is copied from it rather than re-derived.

## Why half is a stopgap, stated with the measured rows

One release repeated at Minoka Springs YELLOW 1 — Explorer 7/5/0/175, 55 mph, 1118 rpm, hyzer 0,
nose 0, launch 8°, aim +136° — flown twice: once by the game's own `DiscFlightBehaviour`
(`mode=game`), once on the `POST /v2/flights` path with the wind term on its velocity
(`mode=sim`). Δ is that row's carry against its own calm row.

| wind | game Δcarry | path at strength 1, drag 1 | what a flat coefficient would need | the fit needs |
| --- | --- | --- | --- | --- |
| head 5 m/s | −14.1 m | −40.8 m | 0.35 | 0.35 — measured: drag 0.35 gives −14.4 m |
| head 10 m/s | −40.5 m | −64.4 m | 0.63, and the naive scaling is wrong | ~0.4–0.5, to be measured |
| tail 5 m/s | +1.7 m | +27.7 m | 0.06 | ~0.06–0.1, unmeasured at any other speed |
| cross 5 m/s | +13.1 m downwind drift | +11.7 m drift, carry untouched | 1.12 | **1** — this term already matches |
| cross 10 m/s | not run | +25.5 m | — | a game row is missing |

Three things that table says, and they are the whole argument:

1. **The along-line wind is the drag term alone.** `WindDrift.PushAccel` reproduces the shipped
   `WindPushForce`, which is scaled by `|sin|` of the angle between the line of flight and the air
   — so a wind straight down the line of flight is not crosswise at all and the push applies
   *nothing* to a headwind or a tailwind. Every along-line effect in those rows comes from
   `DragDeltaAccel`, and `TechDisc.WindDragFraction` is the knob on it.
2. **The crosswind is the push term alone, and at strength 1 it already matches** — 11.7 m against
   the game's 13.1 m on an 84 m flight, with carry untouched on both sides. So the 0.5 default
   halves a term that measured right: a 5 m/s crosswind would drift a driven disc about 6 m where
   the game's disc drifts 13 m — inferred rather than thrown, and the most trustworthy of these
   inferences, because `WindPushForce` reads the wind and the disc's angles and not the disc's own
   speed, so halving it halves the drift nearly linearly. The stopgap is not merely imprecise, it
   is wrong in the direction where the shipped term transfers best.
3. **No constant fits the along-line wind at both speeds.** The measured damped run is drag 0.35 at
   both strengths: −14.4 m at head 5 (the game's −14.1) and −35.6 m at head 10 (the game's −40.5).
   The naive ratio 40.5/64.4 = 0.63 is not what 0.35 measured, and it cannot be: the drag delta is
   read off the disc's *own* velocity, so a disc that is slowed less stays faster and keeps a
   bigger airspeed difference. The relation between the fraction and the carry loss is a curve with
   feedback in it, and it has to be measured at several speeds, not scaled.

And the reason there is a gap at all is in the wind README's own rows: under a headwind the game's
disc *climbs and stays up* — apex above the release 4.28 → 7.28 → 9.81 m and duration 8.38 → 9.91
→ 11.85 s from calm to 5 to 10 m/s — because the same airspeed increase that adds drag also adds
lift, and the pitching moment settles the disc at a new angle of attack. A path-driven disc had
neither half: its pose was written from the path every frame, so the wind only slowed it and it
landed early. The moment half has since been put back as an attitude walk — `WindLean.cs` rolls the
disc's axis by the wind's part of the same moment, on the game's measured precession law — but the
lift half is still absent, and it is the climb that lift buys which keeps the game's disc airborne,
so the gap this plan fits is unchanged. A tailwind is the same absence in reverse — the game's disc loses lift and drops, gaining
1.7 m, while a driven disc is simply accelerated along its path and gains 27.7 m.

**So the honest answer to "why half" is:** half was the task's own number, it is one knob, and it
is wrong in three directions at once — too much headwind (about 1.4× at 5 m/s), far too much
tailwind (about 8×), and half as much crosswind as the game's. All three are inferred from the
strength-1 rows rather than thrown, which is what the plan's first four throws are for. It is a
setting to play on until the refit below lands, not a fit.

## What the refit fits

Not accelerations. The fit target is the **game's deltas** — Δcarry along the aim, Δdrift across it,
Δduration and Δapex as reported columns — per wind direction and speed, at two tees and with two
discs. The coefficients are whatever reproduces those deltas; the shipped acceleration stays
reachable as a shape.

### The mechanism to fit into (decision: shape + signed direction, one new key)

`WindDrift` keeps its two terms and gains a *shape* for the drag half:

* `TechDisc.WindDragShape = Shipped` — a flat 1, exactly today's reference acceleration, and what
  every existing row was measured at.
* `TechDisc.WindDragShape = Fitted` — a two-branch curve over the along-line air:
  `WindResponse.DragDirectionFraction(wind.Dot(vHat))`, one branch for air braking the disc
  (headwind, `airspeed > |v|`) and one for air driving it (tailwind), because the missing response
  is different in the two cases — the headwind's missing half is lift and climb, the tailwind's is
  lift *loss* and an early drop. Interpolated between measured anchors, 0 at calm.
* `TechDisc.WindDragFraction` stays as it means today — a multiplier of whichever shape is chosen,
  1 being the shape itself — and `TechDisc.WindStrength` stays the user's knob on both terms
  together, back to **1** once the fitted shape is the default. The two keys multiply, so a run can
  still ask for the shipped acceleration whole (`Shipped`, strength 1) or for nothing along-line
  (`0`), and the fitted damping is a committed curve rather than something a play config quietly
  moves.
* `TechDisc.WindPushFraction` (0 to 1, default 1) is added so the crosswind half can be measured
  independently of the drag half. It is not expected to move from 1 — the push matches — but
  without a knob there is no way to say *which* half an oblique row's bias came from, and an
  oblique wind is the row that tests the split.

The curve itself goes in a new `src/TechDiscInput.Il2Cpp/WindResponse.cs`, doubles and bools with no
Unity in it, in the same pattern as `DiscAttitude.cs` and `FlightRule.cs`: anchors as constants,
`DragDirectionFraction(alongMps)` as a piecewise-linear read that `WindDrift` asks and `src\TechDiscPanelCheck` compiling
it so `tools\panel-test.cmd` checks the anchors, the interpolation, the clamp, that calm answers 0
and that the two branches never cross into each other. A fitted curve that is not checkable is a
number nobody can defend.

### What is deliberately not fitted

* **The wind's lift delta.** The path writes the pose every frame; a lift delta
  on a path already balancing gravity is about 0.4 g upward at a 5 m/s headwind and climbs the disc
  out of its own path. This refit claims carry, drift and duration, and the lift delta is neither.
* **The wind's pitching moment is not fitted here - it is a term of its own.** What this plan said
  when it was written was that a torque has nothing to turn on a disc whose pose is written every
  frame. The torque is still not handed to the body, but the turn it produces is: the wind's
  airspeed scales `PitchingMoment` as surely as it scales drag, and the axis that pose holds can be
  walked by the game's own measured precession law. That is `src\TechDiscInput.Il2Cpp\WindLean.cs`
  and `TechDisc.WindLeanFraction`, added after this plan was written, and it is deliberately not
  part of this refit's fit: it carries no fitted constant, it reads the moment's wind part only so
  the path's own turnover is not doubled, and it moves the disc's attitude rather than its line -
  the spatial path this option promises to fly is untouched by it. Its magnitude is derived from
  `analysis\tuned-physics\attitude-trails.md` rather than thrown in a wind, and the row that would
  settle it is a `Debug.AttitudeProbeFile` trail of a simulated throw in a named wind against the
  `mode=game` trail of the same release at the same tee, which is this plan's own route with the
  trail switch on. Turnover is therefore no longer out of scope for a path flight; a *fitted carry
  curve* still is not turnover, and this plan's gate is still only about carry, drift and duration.
* **A path stretched in time.** A tempting alternative — advance the path clock slower under a
  headwind to reproduce the game's longer flight — was rejected for this refit: it moves the disc
  off its spatial path, which is the thing the option promises to fly, and it changes the handback
  point. Recorded here so it is not re-proposed as if it were free.
* **The physically correct option is a different engine.** A coupled wind response needs the game's
  aerodynamics owning the attitude, which is `TechDisc.FlightEngine = TunedBaseGameEngine`
  (`src\TechDiscInput.Il2Cpp\TunedFlight.cs`) — the game's engine with fitted coefficients, where
  lift, drag and moment are all live. If this refit's gate cannot be met, that option is the answer
  for wind flights and the path option's README should say so rather than carry a deeper curve.

## The measurement

Two tees, two discs, named winds only (`Debug.WindOverride` or a row's `wind` column; the gust
factor is zeroed for a named wind, which is the only reason a repeated row repeats to 0.7 m).
**The committed sim rows cannot be reused**: they were thrown before `WindDrift.FeelsWind` existed,
so they had wind applied below the metre and any curve fitted to them is a curve for the ungated
code. The `mode=game` reference rows are still valid - the game's own push gate is unchanged and
its airspeed term reads wind at any height on purpose - but every sim row of the fit is a new throw
with the gate in it, and the anchors are fitted against the game rows, not against the old sim rows.

**Tee A — Minoka Springs YELLOW 1**, the existing route:
`bash analysis/flight-comparison/wind-minoka/run-wind.sh <variant>`, with new variants added to its
case list — `head`, `tail`, `cross`, `oblique`, each a `cfg/W-<variant>.cfg` and a
`rows-<variant>.csv` beside the script, `--max-retries 0`, and one `mode=game` reference row per
sim row.

**Tee B — the Driving Range** (`plans\driving-range-course.md`, `src\TechDiscInput.Il2Cpp\DrivingRange.cs`):
flat ground, nothing standing on it, no OB lines, so no row is discarded by a trunk and the roll
after the handback is level. Its own condition is Calm, and a named wind is answered by the same
patched `WeatherManager.GetWindAtPos`, so the tee can be thrown in named air — that has to be
proven first by one calm row and one named row reading `wind_samples_named == wind_samples_asked`.
The route is `_sandbox\dr-range.sh <cfg> <prefix>` then the throw loop, with the course-card needle
taken from a live button dump (`tools\ui-index.py`) rather than copied from Minoka's pixel
coordinates. `analysis\flight-comparison\acceptance-dr-1.csv` holds 10 clean game/sim rows from
that course, so the route works for a calm flight; the wind variant of it is new.

**Cells.** Along-line air at −10, −7.5, −5, −2.5, +2.5, +5, +7.5, +10 m/s; across at ±5 and ±10;
and two oblique rows (along −3.5 / across +3.5 and along +3.5 / across +3.5) — the oblique rows are
what show a signed drag split and a push fraction disagreeing on a diagonal wind. Two throws per
cell, one `game` reference throw per cell, `clean=1` only.

**Discs.** Explorer `7/5/0/175` (the existing baseline release) and Captain (the Driving Range
rows' disc). The drag delta is read off the disc's own `GetCd` curve and its area, so a curve fitted
on one mold is a claim about the other until it is thrown on the other.

**Cost.** 14 cells per disc per tee; two tees and two discs is 56 cells, and 2 sim throws plus 1
`game` reference throw per cell is ~170 throws. At roughly 55 s per throw with a round restart to
the same pad (`Debug.RestartHoleAfterThrowSec`), plus a boot per session, that is about 3 h of
throwing and 4–5 h of machine time, spread over at least two days because the machine has to be
unlocked and the game's modal dialogs need a foreground window. Fit on tee A with the Explorer first
— 42 throws, and it is the only cell set with a committed `game` reference at two wind speeds —
then check the curve on tee B and on the second disc. Do not fit on both tees at once, or a
disagreement between them has no owner.

**What the rows must carry.** The existing 90 columns are enough for the fit except for three this
plan adds to `FlightRecorder`'s wind block:

* `wind_push_fraction`, and `wind_drag_shape` next to the existing `wind_strength` and
  `wind_drag_fraction` — a row that cannot say which shape ran cannot be used to fit it;
* `wind_gated_frames`, the count `SimulatedFlight` already logs (`WindDrift.FeelsWind`) — the fit
  wants to know how much of a flight was below the metre and applied nothing, and a log line is not
  a column.

`wind_bias_along` / `_right` / `_up` at the handback, `duration`, `apex_above_release`,
`touch_carry` versus `final_carry`, `roll`, `touch_rpm` and `handback_why` are already there, and
the fit uses `touch_carry` (through the air) as well as `final_carry` (after the game's roll): a
curve that matches the lie but not the touch is matching the roll by accident.

## The gate, and what changes when it is met

| cell | gate against the game's Δ |
| --- | --- |
| head 2.5, 5 m/s | Δcarry within 3 m, drift within 2 m |
| head 7.5, 10 m/s | Δcarry within 5 m |
| tail 2.5, 5 m/s | Δcarry within 3 m |
| tail 7.5, 10 m/s | Δcarry within 5 m |
| cross 5, 10 m/s | drift within 3 m, carry untouched to 2 m |
| oblique both signs | drift and carry each within 4 m |
| duration, head rows | within 1.5 s — reported, and expected to miss at the strong heads, because the climb is the half a path cannot have |
| every row | `clean=1`, `wind_samples_named == wind_samples_asked`, `wind_gated_frames > 0` on the head rows, no new `hard_stop`/`spike`, `touch_rpm` within 15% of `rpm` — the gap being the game's own spin bleed over the flight |

Met at tee A **and** tee B **and** on both discs: `WindDragShape` defaults to `Fitted`,
`WindStrength` goes back to 1, `WindDragFraction` stays 1, and the curve's anchors and the fitted
residuals go in `analysis/flight-comparison/wind-refit/README.md` with the CSVs beside them. Not
met: the `0.5` stopgap stays as the play default, and the wind README and `plans\todo-left-open.md`
item 9 say in the same words that the path option's along-line wind is a damped drag rather than a
coupled flight, and that `TunedBaseGameEngine` is what a wind flight should use.

An interim config change that needs no code and may be worth doing before the fit — `WindStrength =
1` with `WindDragFraction = 0.35` — gives the headwind the measured match (−14.4 m against −14.1 m)
and the crosswind the measured match (11.7 m against 13.1 m), at the cost of leaving the tailwind
over-carried. It is not "half of what was being seen", so it is not done by this plan; it is listed
so the choice is made on purpose rather than by default.

## Files this touches

* `src\TechDiscInput.Il2Cpp\WindResponse.cs` (new) — the fitted anchors and `DragDirectionFraction`,
  doubles with no Unity, compiled into `src\TechDiscPanelCheck`.
* `src\TechDiscInput.Il2Cpp\WindDrift.cs` — the shape choice, the signed branch, `WindPushFraction`,
  and the header rewritten so it says the shipped acceleration is a shape rather than the answer.
* `src\TechDiscInput.Il2Cpp\SimulatedFlight.cs` — the two new knobs read beside the two existing
  ones, the startup line, the handback line saying the shape that ran.
* `src\TechDiscInput.Il2Cpp\Plugin.cs` — `WindDragShape` and `WindPushFraction` bound with
  descriptions that name the tees and the residuals; `WindStrength`'s description changes when the
  default moves back to 1.
* `src\TechDiscInput.Il2Cpp\FlightRecorder.cs` — the three new columns.
* `src\TechDiscPanelCheck\PanelCheck.cs`, `TechDiscPanelCheck.csproj` — the curve's checks.
* `src\TechDiscModGui\MainForm.cs`, `tools\normal-play.cfg`, `README.md` — the wording.
* `analysis\flight-comparison\wind-refit\` (new) — cfgs, row files, `run-refit.sh`, the CSVs, the
  README with the fit and its residuals; `analysis\flight-comparison\wind-minoka\README.md` gains a
  pointer to it; `plans\todo-left-open.md` item 9 is rewritten from "open" to whatever the gate
  answered.

## Where it starts

The first four throws are not a fit: they are the `0.5` default's own head-5, head-10, tail-5 and
cross-5 sim rows, which have never been thrown. Section 2's 0.5 figures are inferred from strength-1
rows, and the feedback in `DragDeltaAccel` is exactly the reason an inference there cannot be
trusted. Then the head curve is fitted at tee A on the Explorer, because the head rows are the ones
with a reference measurement at two speeds already committed.

**Blocked, once:** the last session's menu walk died with `LockApp.exe` running — every injected key
went to the lock screen and the game process went away. Any of the above needs an unlocked desktop
with the game's window foreground.

## What is implemented, and what is still thrown-less

The mechanism in "What the refit fits" is in, and nothing of the measurement is:

* `src\TechDiscInput.Il2Cpp\WindResponse.cs` (new) — `WindDragShape`, the two anchor branches, and
  `DragDirectionFraction`. Its `GateMet` is `false` and `DefaultShape` is `Shipped`, stated in the
  file anchor by anchor with which anchors are measurements and which are inferred.
* `WindDrift.cs` — `DragDeltaAccel` gains the shape (the five-argument call still means the flat 1),
  and `StepAccel` composes the two terms from the three switches so the composition is checkable.
  The header now says the shipped acceleration is a shape rather than the answer.
* `SimulatedFlight.cs` — `TechDisc.WindPushFraction` and `TechDisc.WindDragShape` read beside the
  two existing knobs, and the startup line, the flight line and the handback line all say the shape
  that ran. One deliberate change: a frame that applies nothing — the gate, a calm sample, a wind
  read that threw — returns the bias already accumulated instead of zero, because that bias is
  momentum the disc has and dropping it for a frame flickers the disc's velocity at the metre.
* `Plugin.cs` — both keys bound, with the tees and the residuals in their descriptions, and
  `WindStrength`'s description saying plainly that `0.5` is a stopgap and what gate retires it.
* `FlightRecorder.cs` — `wind_push_fraction`, `wind_drag_shape` and `wind_gated_frames`.
* `PanelCheck.cs` and its csproj — the curve's checks: anchors, interpolation, clamp, calm answering
  0, the branches never crossing, and `StepAccel`'s three knobs each moving its own half.
* `src\TechDiscModGui\MainForm.cs`, `tools\normal-play.cfg`, `tools\mod.ps1`, `README.md` — the
  wording, including the two keys and the `Shipped` default.
* `analysis\flight-comparison\wind-refit\` — `README.md` (the fit, its residuals, the gate),
  `run-refit.sh`, tee B's cfgs and row files; `wind-minoka\run-wind.sh` gained the `head`, `tail`,
  `cross`, `oblique` and `stopgap` variants with their cfgs and row files, and its README points here.

Not thrown: no cell at either tee, so no anchor re-fitted, `WindDragShape` still defaults to
`Shipped`, `WindStrength` still defaults to `0.5`, and `plans\todo-left-open.md` item 9 says the
path's along-line wind is a damped drag with `TunedBaseGameEngine` as the coupled answer. The gate is
a measurement; committing a curve is not a way to meet it.
