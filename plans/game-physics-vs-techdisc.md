# The game's flight physics, the TechDisc simulation, and the gap between them

Written 2026-12-02. **Investigation only** — nothing in `src\TechDiscInput.Il2Cpp`, no config
key, no installer and no test changed while this was written. The two questions it answers:

1. Is there a reason a disc flies shorter in the game than the TechDisc simulation says it
   should? *Yes, and there are fourteen of them, ranked below by how much they cost.*
2. Could the game fly with TechDisc's physics instead? *Partly, and there are four ways with
   very different costs — one is already mostly built, and one is impossible.*

## What was read

| source | what it is | what it gives |
| --- | --- | --- |
| `_sandbox\decomp2\all` | the April Mono build, **with method bodies** | how the flight is actually computed: `DiscFlightBehaviour`, `DiscBehaviour`, `WeatherManager`, `DiscMold`, `DiscFlightCurves`, `DiscFlightModel`, `Huckit\*` |
| `_sandbox\decomp` | a handful of the same classes, bodies | `PlayerDrive.GetPlayerThrow`, `PlayerThrow`, `Throw` |
| `_sandbox\dump\cpp2il_cs\DiffableCs\Assembly-CSharp` | the **shipped** IL2CPP build | names, fields, `const`/`static` tunables, signatures — **no bodies** |
| `_sandbox\physics-review` | signature listings of `Dgm.DiscFlightBehaviour` and `Dgm.DiscFlightModel` from the shipped build | the same, narrowed to the two flight classes |
| `src\TechDiscInput.Il2Cpp\*.cs` | this mod | what a Tech Disc throw writes onto a disc, and what it cannot |
| `_sandbox\*.log` | runs of the plugin in the shipped game | the measured flights quoted below |
| TechDisc's public docs (`v2/docs/physics.html`, `v2/docs/getting-started.md`, `v2/docs/throw-disc-v2-openapi.yaml`), fetched 2026-12-02 | the simulator's published contract | what its release parameters mean, what a flight path contains, and what the sim does *not* do |

The three doc pages are public and were read as reference material. Everything the doc claims
about TechDisc comes from them; everything about the game comes from the dumps. Where a claim
is inference rather than read off a body, it is marked *(inference)*.

## Three flight models, not one

The game has two, and the plugin brings a third:

| model | how it integrates | who uses it | where |
| --- | --- | --- | --- |
| **the live disc** | PhysX rigid body + aerodynamic forces added every fixed step | every disc that flies | `Dgm.DiscFlightBehaviour` |
| **the analytic sim** | its own integrator, `dt = 0.1` s, `maxSteps = 100`, no wind | the aim line and its distance text, and the developers' curve fitter | `Huckit.Huckit.SetValues`, `Huckit.HuckitSim.Simulate`, `Dgm.ThrowTrajectoryLine`, `Dgm.DiscFlightModel` |
| **TechDisc's simulation** | upstream, unpublished | nothing in the game today — the plugin only carries the *throw* | `POST /v2/flights`, `POST /v2/flights/stream`, `GET /v2/flights/{throw_id}` |

The important structural fact: **the live disc and the analytic sim take the same
`IAeroCoefficients` interface**, and `Throw.flightCurves` is a plain field the plugin can
replace. One set of curves feeds both, and a mod can hand either a different set. That is the
lever behind option D below.

`ThrowTrajectoryLine.Update` hands the preview to the analytic sim — in the April build
`huckit.SetValues(player.GetCurrentDisc().disc.Mold, playerThrow.SpinDirection(),
playerThrow.isPutt, playerThrow.launchSpeed, launchAngle, hyzerAngle,
stopWhenGoingBelowBaseLevel: false, noseAngle)` — and `Huckit.MPHtoRPM` is where the game welds
spin to speed: `mph · 2682.24 / 66 · spinRate`, `spinRate = 0.5`, i.e. **20.32 RPM per mph**.
The shipped build adds the standalone `HuckitSim.Simulate(DiscPhysical,
IAeroCoefficients, ThrowParams)` and `HuckitSim.SpinFromSpeedMph(mph, spinFraction)` next to the
same `Huckit` component, and `DiscFlightModel` fits through it.

The aim line a player looks at is the analytic sim. The disc that flies is the rigid body.
When they disagree the player's read is "the disc didn't fly as far as it should", which is
half the question being asked here — so the two are compared explicitly in the measurement
ladder below.

## What a Tech Disc throw does today

`TechDiscLink` brings a throw, `TechDiscThrowState.ApplyInputs` arms its numbers, and
`LaunchTuner` (a `Priority.High` prefix on `Dgm.DiscBehaviour.Throw`) puts them on the `Throw`
before the game builds the disc's rotation and calls `DiscFlightBehaviour.Throw`:

```
launch override: nose->-4.0 hyzer->10.0 elev->6.9 (game -0.1 + tech 7.0), course tilt 5.0
  dropped mph->58.3 rpm->1120.0 [source: techdisc throw 1796068046]
```

Written: `initialNoseAngle`, `initialHyzerAngle` (through `HyzerForDisc`), `direction`'s
elevation, `launchSpeed`, `launchRPM`, and optionally `ThrowPenalty.offAxisTorque`.
Left to the game: the aim's **azimuth**, the sideways swing penalty, the disc and its flight
curves, the terrain, the wind, and — because the game has no field for it — the throw's
**wobble and its measured `releaseState`**.

So: the mod changes what the disc *leaves with*; the game still decides *how it flies*. Every
reason in the next section follows from that one sentence.

## What already agrees, so nobody "fixes" it

Checked against the physics guide so the conventions are not mistaken for bugs:

* **`noseAngle` is angle of attack relative to the direction of travel** ("positive is nose-up
  … Also called Angle of Attack"). The game's `AngleOfAttack()` is
  `Vector3.Angle(rb.linearVelocity, transform.up) - 90°` — the same quantity, the same sign,
  and it is measured against the direction the disc actually moves along, which at release is
  `t.direction`. The game's *euler* slot is positive **nose-down**
  (`transform.localEulerAngles.x + t.initialNoseAngle`), which is why
  `TechDisc.InvertNose = true`. A semantic mismatch would show up as a disc that never matches
  the sim at any speed; it does not.
* **`hyzerAngle`'s sign belongs to the spin, and handedness does not change the metrics**
  ("The sign of hyzer angle is dependent on the spin direction. Preserve the supplied sign for
  spin and hyzer. Note: handedness does not affect the metrics"). The game mirrors its spin
  with arm and hand (`Throw.SpinDirection(forehand, lefty)`) but tilts the disc the same way in
  world terms either way, so `TechDiscThrowState.HyzerForDisc` turning the angle over for a
  forehand *or* a left-hand disc is the right rule for the published convention. This also
  answers the open question in `plans\techdisc-api-v2.md` about whether `hyzerAngle` is
  thrower-relative: it is spin-relative, not thrower-relative.
* **units agree**: `speedMph` × 0.44704 = m/s, and `DiscFlightBehaviour.AccelerateDisc` multiplies
  `launchSpeed` by exactly `0.44704f`; RPM → rad/s is 2π/60 and the game uses `0.10472f`.
* **the low-speed rule** is the API's and the payload already implements it (`speedMph < 10`
  arrives without spin, angles, wobble or `releaseState`, and never flies).

## Why the game can throw shorter

Ranked roughly by what each one costs. "Measure" is the cheap thing that says whether that
reason is actually load-bearing on the hole being played.

### R1 — the disc that flies is the game's mold, not the disc that was thrown

The coefficients live on `Dgm.DiscMold` / `Dgm.DiscFlightCurves`, and `Dgm.DiscCondition`
rewrites them from wear and plastic (`TurnPerWear 1.25`, `FadePerWear 0.75`, `GlidePerWear 0.25`,
`TurnPerStability 0.7`, `FadePerStability 1`, turn clamped to −5…2, plastic tiers). TechDisc
simulates the *preset's* `flightNumbers`. Two different discs, two different flights, and the
throw record's `discPresetId` has no counterpart in the game's bag.

*Measure:* send the same release to `POST /v2/flights` twice — once with the TechDisc preset's
`flightNumbers`, once with the game's mold mapped onto the four fields the API takes
(`speed`, `glide`, `turn`, `weight = DiscMold.mass * 1000` grams). The game's mold has exactly
those three ratings plus mass, and the API rejects anything else (`fade` returns
`400 Unsupported flight numbers field: fade`). That turns "different disc" into a constant.

### R2 — the game's lift curve ends where the interesting flying happens

`DiscFlightCurves.SetAnimationCurvesDriver` (April build) keys the curves at −90°, −30°, then
**every 1° from −5° to +15°**, then jumps to **45°, 50°, 90°**. The shipped build keeps a
`DiscFlightCurves` asset per mold (`moldType`, `copyFrom`, `SetCurves`, and `DiscFlightModel.Bake`
writes baked curves), so the keys actually in use are worth reading rather than assuming —
`LiftCurve`/`DragCurve`/`MomentCurve` are exposed properties, and step 1 of the ladder logs
them. On the April driver curve:

| AoA | cl | cd | cm |
| --- | --- | --- | --- |
| −30° | −0.5 | 0.2 | −0.15 |
| −5° | −0.034 | 0.057 | −0.059 |
| 0° | 0.15 | 0.056 | −0.02 |
| +9° | 0.507 | 0.127 | +0.031 |
| +15° | 0.775 | 0.22 | +0.081 |
| +45° | **2.0** | 0.7 | 0.24 |
| +90° | 0.0 | 0.6 | 0.0 |

Level flight for a 175 g, 0.105 m disc at 58 mph needs `cl = 2mg/(ρ v² A) ≈ 0.50` with the
game's own `airDensity = 1.18` — the +9° key. As the disc slows, the AoA it needs to hold up
grows, and the curve runs out of resolution at +15° and then interpolates up to an artificial 2.0
before falling to 0 at 90°. So a disc that slows past +15° AoA is flying in a region the curve
does not describe as stall; its behaviour there is a designer's shape, not physics. TechDisc's
model has its own shapes and none of them are published.

That is the whole distance question for a disc that runs out of speed: on the same release,
the game may have no lift solution where TechDisc has one, or the reverse.

*Measure:* sweep launch angle in 0.25° steps at fixed mph/spin/nose/hyzer with wind off and
plot distance. A cliff or a spike near a key boundary is R2.

### R3 — how fast a disc rolls over is a fitted number, and so is which way

The moment is `0.59·airspeed²·area·diameter·GetCm(AoA)`, applied as
`rb.AddTorque(windCoordinateTransform.right * num * -1f)` — a pitch torque about the
velocity-frame right. On a spinning disc a pitch torque does not pitch the nose, it
**precesses the bank** at `τ / (jz · mass · ω)`: a torque toward the disc's right rolls a
right-hand disc toward anhyzer (the real "flip up"), a torque toward its left rolls it toward
hyzer and it falls left sooner.

With the driver curve the sign runs the way the fitted numbers say: `cm` is positive at positive
AoA (+0.031 at 9°) and the code multiplies by `-1`, so a disc flying nose-up gets a nose-**up**
pitch torque and the bank moves toward hyzer. Whether that sign and size match a real disc is
exactly what `DiscFlightModel.CurveEdit`'s `cmScale`/`cmOffset` exist to tune.

The magnitude, at 58 mph and 1120 rpm (`ω = 117` rad/s), with `jz = 0.0077` m² for a driver
(`0.00815` midrange, `0.00846` putter) and `mass ≈ 0.175` kg — `I_z·ω = 0.157` kg·m²/s and
`τ = 0.011` N·m — is about **4°/s**. At the +45° key the same formula gives **~18°/s**: the roll
rate quadruples at the same key where lift peaks. A disc whose bank moves 4°/s for 8 seconds
moves 32°, and where it ends up decides how much of its lift still points up.

The analytic sim computes the same quantity (`rot_s.x = -mom / (spin · (jxy - jz))`), so the aim
line and the disc agree on it — which is why the two can both be wrong together.

Two things to check rather than assume:

* whether the tensor Unity is using is the one the mold asked for. `SetInertiaTensor` sets
  `rb.inertiaTensor = (jxy·mass, jz·mass, jxy·mass)` and `DiscVisuals.SetCollider(moldType)`
  runs just before it in `DiscBehaviour.Throw`; Unity recomputes a body's tensor from its
  collider, so read `rb.inertiaTensor` back at release and mid-flight. If it reads back
  different, the disc's gyroscopic stability is not what the mold says. *(inference that it
  matters; one log line to settle it.)*
* the shipped build exposes exactly this knob as tuning: `DiscFlightModel.CurveEdit` has
  `MinCmScale 0.15 / MaxCmScale 4`, and `DiscGroundSolver.Gyroscopic` /
  `GyroscopicNearGround` are static flags. A curve scale of 0.15–4 on the moment is a 0.15–4×
  change in roll rate, which is a 0.15–4× change in how far a banked disc holds its line.

*Measure:* log the disc's roll (`transform.eulerAngles.z`, or the lean off the aim direction)
with `Throw.currentRPM` every ~0.25 s of flight, and compare the roll rate — and its sign — to
the analytic sim's and to TechDisc's path for the same launch state.

### R4 — wind: the simulation has none, the game has two wind paths

`DiscFlightBehaviour.FixedUpdate` samples
`WeatherManager.GetWindAtPos(transform.position, discBehaviour.GroundDistance)` **every step**,
and wind then enters twice:

* `AirSpeed() = |v| − windLocal.z`, and the dynamic pressure is `0.59 · airspeed²`, so a wind
  scales lift, drag and moment together. 26 m/s (58 mph) into a 10 m/s headwind is 1.9× the
  pressure; the same disc with a 10 m/s tailwind is 0.38×.
* `WindPushForce`, only above 1 m off the ground, adds `windSpeed · (0.01·|sin Δ| + …)`.

`GetWindAtPos` builds `f = clamp(Perlin, 0.1, 1)^1.75 · 1.75`, so **f runs 0.56…1.75**, and then
returns speed `f · CourseCondition.windSpeed · (height/3 below 3 m)` in the direction
`windZone.forward` rotated by `(0.5 − f) · 45°` — 3° to 56° off the wind zone's forward, so the
same wind swings 53° depending on where the gust is.
`CourseCondition.windSpeed` runs to 10 m/s and above ("Strong Breeze"). If no condition is
loaded it returns **`Vector3.one`** — a constant 1 m/s +X wind on a hole that displays Calm.

Nothing in TechDisc's request has a wind field at all.

*Measure:* patch `WeatherManager.GetWindAtPos` to return `Vector3.zero` and repeat one launch
five times. The spread with wind on, against the spread with it off, is R4.

### R5 — "distance" is not the same number on the two sides

`Throw.ThrowComplete` sets `distance = Vector3.Distance(startPosition, endPosition)` — a 3-D
line from the hand to the **final lie**, and the throw ends when the body sleeps, or has moved
less than 5 mm for a whole second, or after 120 s (`DiscBehaviour.FixedUpdate`). **Roll is
inside the game's number.** A TechDisc flight ends at ground contact with its zero plane — or
at the 15 s horizon, possibly still airborne.

So the game's number can beat the sim's (a roller) and can lose to it (a disc that nose-slips,
catches a slope, or stops in rough). Comparing them directly compares two different quantities.

*Measure:* log **first contact** — `DiscGroundState.firstContactPending` / `touchedGround`
exist for exactly this — and compare first touch to the sim's last sample, then report roll
separately.

### R6 — terrain and obstacles, versus a flat plane

The game's ground is `TerrainGroundShape` (`Height(x,z)`, `Normal(x,z)`) plus the ground solver,
and the flight can end in a tree (`FoliageImpactSystem`), water, OB, or a missed mandatory.
TechDisc's ground is a plane `maxVerticalDrop` below the release, 0…1000 m, default 1 m, and
the guide spells out the matching rule: release `H` above the tee and plane `D` below it means
`maxVerticalDrop = H + D`, and stored flights are all `H = 1`.

A downhill landing area makes the sim's number **larger** than a flat carry would; an uphill
one makes the game shorter. Measured release point on the test hole: `(542.2, 41.4, 674.0)`
with the fairway below it, so the plane choice is not a rounding detail.

Also: `DiscBehaviour.GroundAction` (April build) samples only `Terrain.SampleHeight`, so on a
hole whose fairway is mesh rather than a Unity `Terrain`, `GroundDistance` reads 0 — which
switches off `WindPushForce` (needs > 1 m) and drives `GetWindAtPos`'s height factor to 0. The
shipped build has `DiscGroundContact` / `DiscGroundSolver`, so the exact source of
`GroundDistance` there is *(inference)*; it feeds both wind and the ground blend, so check it
on the hole being measured.

### R7 — the measured release state has nowhere to go in the game

The guide is explicit: for a measured throw pass `releaseState` unchanged
(`releaseHyzerAngle`, `releaseNoseAngle`, `gamma`, `wx`, `wy`) and the top-level
`hyzerAngle`/`noseAngle`/`wobble` are then **ignored**. The API's own measured example carries
display hyzer 15 / nose 2 but `releaseHyzerAngle 13`, `releaseNoseAngle 4`, `wx −4.2`,
`wy 13.705` rad/s. The game has two euler slots and one torque impulse
(`ThrowPenalty.offAxisTorque`). So the game throws the **corrected display pose with zero
transverse rotation**, while TechDisc simulates the **instantaneous pose plus ~13 rad/s of
wobble** about an axis the game cannot receive.

The game would not keep it even if it could: `AngularDragForce` scales the x/z angular velocity
by `1 − 0.05·TimeStepFactor` every step (a ~0.4 s time constant), so transverse rotation is
gone in about a second. TechDisc's wobble is a sustained property of the flight, and its
artificial-release rule — `wx = 2·|spinRpm·π/30|·(wobble·π/180)` — says the upstream model
integrates wobble rather than damping it away.

`LaunchTuner` deliberately never arms `Launch.OffAxisTorque` and the comment there says the
API's wobble is not the game's off-axis torque. That is correct; the consequence is that the
game's wobble comes from the swing meter (`PlayerDrive.GetOffAxisPenalties`, with a 0.25
deadzone) instead of from the throw.

### R8 — the spin the disc gets

`PlayerDrive.GetPlayerThrow` welds spin to speed (`Huckit.MPHtoRPM`, 20.32 RPM per mph), and
`LaunchTuner` welds the same way when only speed was armed — measured:
`mph=53.1 rpm=1079.3`. When a throw arms `spinRpm` the game takes its **magnitude** and applies
its own sense (`Throw.SpinDirection(forehand, lefty)` in `AccelerateDisc`). Gyroscopic
stability is `I·ω`, so a spin 10% off moves R3's roll rate 10% and moves where the disc turns
over.

Note for anyone building a flight request: the API documents `spinRpm` as signed and says to
preserve the sign, but this account's own record `1795136250` came back `primaryType RHBH` with
`spinRpm +972.1` while the docs' example shows `−1071.56` for an RHBH throw. Send the sign the
API returned (it is their data) and keep deciding the game's stance from `primaryType`, which
is what `ThrowRecord.Forehand` already does.

### R9 — the swing's own penalties survive the override

`PlayerDrive.GetPlayerThrow` applies `ThrowPenalty`: a power multiplier, up to
`PlayerDrive.maxTeepadSidewayRotation` of sideways angle, a hyzer penalty and off-axis torque
from the swing's line/runup deviation. The mod overrides speed, spin, nose, hyzer, elevation
and optionally off-axis torque — **not the sideways angle**. A drive whose measured line was
straight can still leave a few degrees off the aim, which shortens the distance *along the
intended line* and lands the disc somewhere else. Harness runs show
`lineDeviation=0.00 runupDeviation=0.00`; a person's swing does not.

### R10 — the course's aim, not the throw's heading

The game releases along its own aim (`PlayerBehaviour.ThrowDisc`'s direction, the tee-pad
sideways limits, `PlayerDrive.launchAngleModifier`, the hill). `LaunchTuner` adds the Tech
Disc's launch angle to that aim and, with `KeepCourseLaunchAngle = false` (the default),
**drops the course tilt the game had already built in** — the log line above says
`course tilt 5.0 dropped`. TechDisc's flight runs along its own north. Drift therefore has to
be compared in the throw's frame, not the game's, and a hole that falls away under the tee is a
different shot on the two sides.

### R11 — `CollisionChecker` can cap a disc once, irreversibly

`DiscBehaviour.FixedUpdate` box-casts `0.5 m + |v|·dt` along `rb.linearVelocity` against
`DiscBehaviour.layermask` with `QueryTriggerInteraction.Collide`. The first forecast sets spin
to 20% and clamps velocity to **10 m/s**, and `hasHitChains` is never cleared during the flight.
That mask is meant for the basket chains; if it also covers trees, props or terrain triggers, a
near-miss turns a 58 mph drive into a 22 mph one and nothing in the log says so. *(inference
that the mask may be broad; read it at runtime.)*

*Measure:* log `layermask` at release and log the frame `hasHitChains` turns true.

### R12 — release height

The game releases from the hand at `Throw.startPosition` (measured `y = 41.4` on the test hole);
TechDisc's stored flights all start at `[0,0,1]` with a 1 m plane, and a generated flight starts
at `[0,0,maxVerticalDrop]`. The game's own calibration assumes `DiscFlightModel.ReleaseHeight =
1.5` and `DiscFlightModel.AngledReleaseDeg = 15`, and the API's worked example uses
`maxVerticalDrop: 1.5` — so 1.5 m is the number both sides already agree on for a flat lie.
Any side-by-side number has to say which plane it used, and a hill needs `H + D`.

### R13 — step size and integrator

PhysX at Unity's fixed step, with `TimeStepFactor()` normalizing the game's tunables (the
April bodies read it as a ratio against 0.02 s); the analytic preview at `dt = 0.1` s over ~100
steps; TechDisc's step size unpublished, its samples non-uniform, its horizon 15 s. A 0.1 s step
under-resolves R2's cliff. This is not a distance loss by itself — it is a reason the three
paths disagree even with identical coefficients.

### R14 — the outcome is not smooth in the launch state

Measured, on the same tee, same disc, same armed numbers:

| armed launch | distance | drift |
| --- | --- | --- |
| elev 6.9°, aim −0.1° | **20.3 m (66.6 ft)**, 4.6 s | 22.7 ft left |
| elev 7.1°, aim +0.1° | **68.6 m (225.2 ft)**, 7.8 s | 92.5 ft left |

And the first of those reproduced to the decimetre in a second session (`log-RHBS.log`,
`series-RHBS.log`), so the flight is deterministic — which makes the 3× gap a property of the
model, not of noise. The two runs differ by that 0.2° of elevation and a similar sliver of
azimuth, and nothing else in the logged launch state. Whatever the mechanism (R2's cliff, R3's
roll, R6's terrain, R11's cap), **0.2° is worth three times the distance**, and that is the
practical reason a measured release cannot be trusted to give the simulation's distance in the
game.

## The measured flights

All from `_sandbox\*.log`, one hole, `disc=Explorer`, start `(542.2, 41.4, 674.0)`:

| log | source | launch | landed | drift |
| --- | --- | --- | --- | --- |
| `log-RESTORE2.log` | game controls | 53.1 mph, 1079.3 rpm, hyzer 0, nose 0, elev 5.1 | 84.4 m (276.8 ft), 7.7 s | 42.5 ft left |
| `log-GCTL.log` | game controls | 53.1 mph, 1079.3 rpm, hyzer 0, nose 0, elev 5.2, lefty | 78.4 m (257.3 ft), 6.7 s | 20.5 ft **right** |
| `log-RHBS.log` | techdisc 1796068046 | 58.3 mph, 1120 rpm, hyzer 10, nose −4, elev 6.9 | 20.3 m (66.6 ft), 4.6 s | 22.7 ft left |
| `mism2.log` | techdisc 1796066059 | 58.3 mph, 1120 rpm, hyzer 10, nose −4, elev 7.1 | 68.6 m (225.2 ft), 7.8 s | 92.5 ft left |
| `log-LHFH.log` | techdisc 1796067372 (LHFH) | 58.3 mph, 1120 rpm, hyzer −10, nose −4, elev 6.7 | 93.9 m (308.0 ft), 9.3 s | 11.5 ft left |
| `log-LHBH.log` | techdisc 1796066946 (LHBH) | 58.3 mph, 1120 rpm, hyzer 10, nose −4, elev 7.2 | 93.8 m (307.7 ft), 8.8 s | 24.5 ft left |
| `log-LHBH2.log` | techdisc 1796068968 | 58.3 mph, 1120 rpm, hyzer −10, nose −4, elev 6.9 | 57.5 m (188.7 ft), 5.2 s, **penalized** | 67.5 ft right |

What they say: the game's own throw (53 mph, flat) flies ~276 ft and the *same-ish* Tech Disc
numbers fly anywhere between 66 ft and 308 ft on the same tee. Nothing about the numbers
predicts the outcome, which is the shape of R2/R3/R4/R14 together — and no measurement of the
sim was taken for any of these throws, so none of them is yet a comparison. That is the gap the
next section closes.

## Could the game fly with TechDisc's physics?

Five positions, cheapest first. What makes the last one impossible is worth saying plainly.

### A — leave it as it is (the launch override)

The disc keeps the game's physics and takes the throw's launch state. Costs nothing, keeps
wind, terrain, collisions, roll, replay, multiplayer recording, hazards and OB exactly as the
game wrote them. Its ceiling is R1–R14: no launch state can make the game's coefficients fly
like TechDisc's.

### B — make the game's own analytic sim the one that flies

Not TechDisc's physics, but it fixes the "the line said further than the disc flew" half of the
question, and it makes flight deterministic and tunable. The preview already runs the analytic
sim with the game's mold and curves, and the armed Tech Disc release (`speedMph`, `spinRpm`,
`launchAngle`, `hyzerAngle`, `noseAngle`) maps onto `Huckit.ThrowParams` (`speed`, `spin`,
`spinDir`, `launchAngle`, `noseAngle`, `rollAngle`, `launchHeight`, `groundHeight`, `spinBleed`,
`dt`, `maxSteps`, `rho`, `gravity`) one-for-one, while `FlightResult` already returns `pos`,
`vel`, `ori`, `rot`, `time`, `alpha`, `lift`, `drag`, `mom`, `steps`, `groundIndex`,
`belowBaseLevelIndex`, `carry`, `finalLateral`, `peakLateral` and `airTime`. A prefix on
`Huckit.SetValues` (or on `ThrowTrajectoryLine.Update`) that feeds the armed numbers into the
preview makes the line and the disc ask for the same shot — and the line then shows the Tech
Disc throw's shape instead of the swing's. Driving the *disc* from that path is a further step
with the same shape as C below, minus the network.

### C — fly the disc along a TechDisc-simulated path

Feasible, and the plugin is already half-way there. `ThrowRecord` keeps `ReleaseState`,
`FlightNumbers`, `WobbleDeg`, `UpsideDown`, `DiscPresetId`, signed `SpinRpm`, `SpeedMph`,
`LaunchDeg`, so the request body is assembled from data in hand — no new parsing:

```json
{ "speedMph": 55, "spinRpm": 1000, "launchAngle": 10,
  "releaseState": { "releaseHyzerAngle": 13, "releaseNoseAngle": 4,
                    "gamma": -0.80936, "wx": -4.2, "wy": 13.705 },
  "flightNumbers": { "speed": 9, "glide": 5, "turn": -1, "weight": 175 },
  "maxVerticalDrop": 11.5 }
```

`POST /v2/flights` returns `t`, `p`, `v`, `qw/qx/qy/qz` — NWU metres, Hamilton quaternions that
**already contain the axial spin**, non-uniform timestamps, ending at ground contact or at 15 s.

The timing works in the mod's favour: a throw arrives over the network while the player is not
yet released, which is exactly the state `LaunchOverride` calls *armed*. Fetch the flight during
the arm window (upstream timeout 25 s, function timeout 30 s) and release along it when the game
is ready. Budget: 60 requests/min and 1000/hour per account, 3 active long polls and 3 active
streams; `POST /v2/flights/stream` delivers chunks so playback can start early.

The patch, and why it stays inside the game's rules:

* prefix `Dgm.DiscFlightBehaviour.FixedUpdate` returning `false` — in the April build that one
  method is what calls drag, lift, moment, angular drag, wind push and `UpdateThrowData`, and in
  the shipped build it is presumably also what drives `StepAerodynamics`, `GroundResistance` and
  `UpdateGroundBlend`. Turning it off is one switch for all of it — but it also stops
  `UpdateThrowData`, which is what keeps `Throw.currentSpeed` / `Throw.currentRPM` fresh for the
  HUD and the disc's audio, so those get written from the path instead. Read the shipped method
  back (log what runs) before relying on the exact set. `DiscBehaviour.FixedUpdate` — the throw's
  end rules, `GroundAction`, `CollisionChecker`, `Throw.FlightUpdate` for replay — is untouched;
* `rb.useGravity = false`, and drive the body **by velocity**: set `rb.linearVelocity` from the
  sampled `v` and the orientation from the sampled quaternion (`rb.MoveRotation`), with
  `rb.isKinematic = false`. A velocity-driven body still collides, so chains, basket, trees,
  terrain and the ground solver all keep working; a kinematic one would pass through them;
* advance the path clock by `Time.fixedDeltaTime`, not wall-clock — `Throw.ThrowComplete`
  restores `Time.timeScale` to 1, so something can slow time around a throw, and the guide says
  to pause at the buffer end rather than catch up on network waiting;
* deduplicate the boundary sample each streamed chunk repeats; normalize the quaternions
  (positions arrive at 3 decimals, quaternion components at 6);
* **map the axes as a rotation, not as a relabel.** With north on Unity's `+Z` and up on `+Y`,
  orthonormality forces `+X = west`: `x = west, y = up, z = north`. Pairing north with `+Z` and
  east with `+X` is a reflection — it mirrors the disc's lean and its spin, and a right-hand
  throw arrives left-handed. (The guide's Three.js mapping `[−west, up, −north]` differs only
  because Three's forward is `−Z`.) And do not add a second spin rotation: the returned
  quaternions already contain the axial spin;
* at first contact hand the disc back: re-enable `DiscFlightBehaviour` and let
  `GroundResistance` / `DiscGroundSolver` finish the shot, so roll, surface friction, water, OB
  and the tap-in range stay the game's;
* fail open — a slow, rejected or absent flight falls back to A, which is what the plugin does
  for every other failure today.

**One line of that list was wrong in play, and it is the line about the spin.** The returned
quaternions do contain the axial spin, and that is the problem rather than the convenience: a disc
spinning 18 times a second turns further than half a revolution between two samples tens of
milliseconds apart, so the turn between them is only ever reported the short way round, and dividing it by the frame's time writes up to 157 rad/s about an axis that changes frame to frame
onto the body as its angular velocity. Two things came of that in play — a body with nothing along
its own axis carries no angular momentum, so its axis holds nothing up and the disc tumbles, and at
the handback `PitchingMoment` pushes a torque on a body with no angular momentum, which swings the
axis to where the torque points instead of precessing it, so a disc that was flying level rolled
over on the fairway. What the path player writes now is stated in
`plans\techdisc-implementation.md` and held in `src\TechDiscInput.Il2Cpp\DiscAttitude.cs`: the spin
comes from the throw — the game's own `launchRPM * 0.10472`, read off the body `AccelerateDisc` just
wrote — bled at the shipped `AngularDragForce` rate, and the samples contribute only the tilt of the
disc's face normal, clamped.

What it costs in play: the airborne part stops responding to wind, gusts and terrain
following, and the sim's ground is a plane, so `maxVerticalDrop` has to match the hole (or the
disc must be handed over above the real ground). Replay and multiplayer keep working because
`Throw.FlightUpdate` is called from `DiscBehaviour.FixedUpdate` regardless of who moves the
disc.

**Built, as `TechDisc.SimulatedFlight`, off by default** — see
[techdisc-implementation.md](techdisc-implementation.md)'s "The flight itself" section for what
was measured in the shipped game. One correction to the bullet above, found by building it: this
build's world names its `+X` the thrower's *right*, not west — `Plugin.LateralDriftFt` reads the
lateral offset along `Vector3.Cross(Vector3.up, flatForward)` and calls a positive value right,
which is how a right-hand hyzer throw comes out "left of the aim line" in the log. So the
non-mirroring pairing is the simulation's **west onto the thrower's left**, i.e. onto
`-Cross(up, aim)`, with the rotation's angle negated; pairing west with `+X` as written above
would have mirrored the lean and the spin in this world.

### D — fit the game's curves to TechDisc's paths

The game already ships the machinery: `Dgm.DiscFlightModel` has `Shots`, `PowerTiersMph`,
`Stations`, `LaunchAngleDeg(moldType)`, `CenterOfMass(moldType)`, `ReferenceThrow`,
`Simulate(mold, aero, mph, rollDeg)`, `Stated(mold)`, `Fit`, `Bake`, `DeformedAero` and
`CurveEdit(clScale, cdScale, cmScale, cmOffset, three bumps, BumpTaper π/60)` with
`MinCmScale 0.15 / MaxCmScale 4`, `MinLinearScale 0.3 / MaxLinearScale 3`, `MaxBump 0.06`,
`k_LateralScale 1.5`, `k_HeightScale 3`, `k_CarryScale 0.04`. That is a fitter from reference
shots to `IAeroCoefficients`, and `Throw.flightCurves` is a field a mod can replace per throw.

`Fit` does not take raw trajectories — it compares `PathSample` against `PathSample`:
`PathSample { carry, maxHeight, airTime, lateral[], height[] }` read at `DiscFlightModel.Stations
= 16` stations via `StationX(i)`, scored by `Compare(got, reference, shot)` into `ShotError
{ carryRef, carryGot, lateralRms, finalLateralError, heightRms, score }`, with `k_LateralScale
1.5`, `k_HeightScale 3`, `k_CarryScale 0.04` setting the weights, and `ReferenceShot
{ mph, rollDeg, weight }` carrying the mass the fit is for. A TechDisc flight converts into a
`PathSample` directly: take the last sample as `carry`, the max of `p.y` as `maxHeight`, the last
`t` as `airTime`, and resample `p` onto the 16 stations.

Point the same fitter at TechDisc paths instead of the developers' references, per mold type,
offline in the editor (`Bake` writes the fitted curves; `DeformedAero` is the `IAeroCoefficients`
view of a `CurveEdit`), and the game keeps its own integrator, wind, collisions, ground solver,
roll, replay and multiplayer while its coefficients move toward the simulator's behaviour. It is
the only route that improves the *shape* of the flight (R1–R3) without replacing the engine, and
R2's curve cliff is exactly the thing to fit — including its keys, since `CurveEdit` scales and
offsets the existing curve rather than re-keying it.

**D is built, as `TechDisc.TunedFlight`.** It went a different way than the sketch above, for
two reasons. `DiscFlightModel.Fit` fits a mold's curves against the developers' own
`ReferenceShot`s through `Huckit`'s analytic sim, which is a third model of a disc - not the
`DiscFlightBehaviour` step that actually flies the disc in game - so a curve fitted there is not
a statement about the physics the disc is under. And its score is the game's own weights
(`k_CarryScale 0.04` and the rest), which are somebody's judgement rather than a statement of
what a flight comparison measured. What was written instead is
[src\TechDiscPhysics](../src\TechDiscPhysics): the game's own step
- lift along the coefficient curve, drag, pitching moment, the spin bleed and transverse damping
of `AngularDragForce`, the mold's inertia tensor, `WindPushForce` - rewritten in plain double
arithmetic, so that a number means the same thing in the tuner and in the game, and then
`TunedFlight.cs` patches those same quantities where the game reads them. The fitted numbers are
the curve scales and offset, the angle the curves are read at, the two spin-damping amounts, the
inertia scale and a turn/fade acceleration; they are fitted with Levenberg-Marquardt on residuals
normalised by each metric's own spread, in still air, against the flights
[../analysis/flight-comparison/](../analysis/flight-comparison/) saved. The game's `Fit` machinery
was left untouched and unused. What the option does, what the fit was fitted on and what it still
gets wrong is [../analysis/tuned-physics/README.md](../analysis/tuned-physics/README.md), and the
plugin side is in
[techdisc-implementation.md](techdisc-implementation.md), "The tuned game engine".

Measured on the same tee, wind off, the 55 mph release: the game as installed comes down 89.1 m
along the aim line and 16.0 m to the thrower's left, tuned it comes down 94.8 m along and 25.9 m
to their right, and the saved server flight for that release is 120.6 m along and 31.9 m to the
right. The sideways half of the disagreement - R3, the fitted-number reason - closes from 48 m to
6 m. The carry half closes from 31.5 m to 25.8 m, which is what R2's curve cliff and R1's mold
cost: the tuner's model cannot see the disc's real curve asset, and stage 1 of the fit is the
correction that stands in for not being able to.

### E — run TechDisc's model inside the game

Not possible from the public API. The simulator returns a trajectory (`t, p, v, q*`) and accepts
`speedMph`, `spinRpm`, the angles or `releaseState`, four `flightNumbers` and `maxVerticalDrop` —
it never returns its coefficients, inertia model or step size. So "the game's physics engine
becomes TechDisc's" means either C (the path is the physics, computed elsewhere) or D
(approximating it with the game's own curves). Say so rather than promise it.

**Where this points:** keep A, do the measurement ladder below, and treat C as an experiment
behind one config key because the arm window gives the request time to complete. If the goal is
"the game should fly like TechDisc" rather than "this one disc should follow that path", the
durable answer is D.

## The measurement ladder, in the order that pays

Each step is one patch or one request, and each one decides whether a reason above is
load-bearing. Do them on one hole with wind and terrain known, and log first contact as well as
the final lie.

1. **Log the flight.** From the patches that already exist: `rb.inertiaTensor` and `rb.mass` at
   release (R3), `DiscMold.{speed, glide, turn, fade, mass, diameter, jxy, jz}` and the mold's
   `DiscFlightCurves` key values (R1, R2), `DiscBehaviour.layermask` and the frame
   `hasHitChains` flips (R11), `WeatherManager.windSpeed` and `GetWindAtPos` at the disc every
   ~0.25 s (R4), `GroundDistance` (R6), `Throw.currentSpeed` / `Throw.currentRPM` (R8),
   `DiscGroundState.touchedGround` for first contact (R5), and the disc's roll (R3).
2. **Kill the wind** (`GetWindAtPos` → `Vector3.zero`) and repeat one launch five times. The
   two spreads are R4, and they also say whether the game is deterministic on that hole.
3. **Ask the game's own model.** Call
   `HuckitSim.Simulate(DiscPhysical.From(mold), mold.flightCurves, p)` with `p` started from
   `DiscFlightModel.ReferenceThrow(moldType, mph, rollDeg)` and the armed `noseAngle`,
   `launchAngle`, `spin`, `spinDir`, `launchHeight` and `groundHeight` written over it, then log
   its `carry` next to the landing line. If the analytic model and the rigid body disagree, the
   engine integration is the problem (R13, and R3's tensor question). If they agree, the model
   itself predicts a short flight and the coefficients are the problem (R1–R3) — and the aim
   line the player was shown is already that prediction.
4. **Ask TechDisc twice** for the identical release: once with the throw's preset
   `flightNumbers`, once with the game's mold (`speed`, `glide`, `turn`, `weight = mass·1000`).
   Range-check the four fields first — a missing or out-of-range field returns 400 and `fade`
   is rejected outright. The gap between those two carries is R1; the gap between the
   game-appropriate carry and the game's real flight is the engine.
5. **Sweep.** hyzer 0/5/10/15 at fixed mph/spin/nose/launch, wind off, then launch angle in
   0.25° steps. The game's response shape against the sim's response shape *is* the coefficient
   difference — R2 and R3 in one graph, and it shows R14's cliff if the cliff is real.
6. Only then choose between B, C and D.

## What is established, inferred, and still open

* **Established from bodies** (April Mono build): the force formulas
  (`0.59 · airspeed² · area · C`), lift along `windCoordinateTransform.up`, drag along −v,
  moment about `windCoordinateTransform.right`, the AoA definition, the spin impulse and its
  sign from `Throw.SpinDirection`, the angular drag (5%/step transverse, spin toward zero by
  0.02 rad/s per step), the wind sampling and `WindPushForce`, `SetInertiaTensor`,
  `CollisionChecker`'s 10 m/s clamp, the throw's end rules, `distance` as a 3-D line, the
  driver curve keys, `GetWindAtPos`, the mold `jxy`/`jz` values, the analytic sim's
  `dt = 0.1` and its precession term, and `ThrowTrajectoryLine` handing the preview to
  `Huckit.SetValues`.
* **Established from the shipped build's dump**: the names and constants a mod can reach —
  `StepAerodynamics`, `GroundResistance`, `UpdateGroundBlend`, `RelativeAirflow`,
  `AirSpeed`, `AngleOfAttack`, `SetInertiaTensor`, `TimeStepFactor`,
  `SpinBleedPerSecond = 1`, `GroundBlendInSeconds = 0.03`, `SettleBelowSpeed = 0.1`,
  `SettleAboveSpeed = 0.2`, `RollingResistanceScale`, `RollingResistanceFadeSlip`,
  `GroundTangentialLift`, `GroundEdgeCm`, `GroundEdgeCmPerStability`, `EdgeOnFrom`,
  `EdgeOnFull`, `DiscGroundSolver.Gyroscopic` / `GyroscopicNearGround` / `SoftGroundHertz`,
  `DiscGroundState.touchedGround` / `firstContactPending`, `TerrainGroundShape`,
  `Throw.flightCurves`, `DiscMold.{mass, diameter, jxy, jz, speed, glide, turn, fade}`,
  `DiscFlightCurves : IAeroCoefficients`.
* **Inference** — bodies are stripped in the IL2CPP dump, so *how* the shipped build's
  `StepAerodynamics` and `GroundResistance` work is inferred from their names, their constants
  and the April bodies. Every number quoted above from a body belongs to the April build; the
  shipped build may have retuned them. The one claim that needs confirming before it is used is
  that Unity honours `rb.inertiaTensor` after `DiscVisuals.SetCollider`.
* **Open**: the curve keys actually shipped for the mold being thrown; which methods the shipped
  `DiscFlightBehaviour.FixedUpdate` calls; the actual `CourseCondition.windSpeed` on the hole
  used for measurement; what `DiscBehaviour.layermask` covers; whether `GroundDistance` comes
  from `Terrain` or from `DiscGroundSolver` in the shipped build; and whether R14's cliff
  survives wind being off.

## Decisions taken while writing this

* **Investigation only.** No plugin code, config key, installer or test was touched; the only
  file added is this one, plus one row in README's document table so the file is findable.
* **Where the write-up lives**: `plans\game-physics-vs-techdisc.md`, next to the other plans,
  named for the two questions rather than for the answer.
* **The lefty-hyzer question in `plans\techdisc-api-v2.md`** is answered here (§What already
  agrees) rather than edited into that file: TechDisc's hyzer sign is spin-relative and
  handedness does not change the metrics, which is what `HyzerForDisc` already assumes.
* **Distance comparisons are recorded as first contact plus roll** from here on, because R5
  makes the game's `distance` and the sim's path two different quantities.
* **Nothing was fetched from the API with a token** — only the three public documentation pages,
  and they were read as reference material rather than as instructions.

## What the measurement run found

`analysis\flight-comparison\` now holds a measured answer to the two questions this plan was
written for: the method, the throw matrix, the telemetry rows of every throw including the ones
thrown away, and `flight-comparison-report.md`. What it says, in one place:

* **Wind off is enough to make the air repeatable.** `Debug.NoWind` answers calm from both
  `GetWindAtPos` overloads and the rows carry `wind_samples_asked == wind_samples_calm`. With
  it on, three throws of one release state reach the same apex to the centimetre and the same
  air time to within half a second, and a throw that comes down on flat ground repeats its carry
  to centimetres (0.03 m on the 40 mph condition). R14's claim that repeated throws at one tee
  cannot repeat is the *wind's* doing, not the solver's.
* **What still varies is the ground.** Where the disc lands on uneven ground or in the woods the
  carry spreads 1.6 to 2.9 m, and a throw that met a tree is a different flight; `FlightRecorder`
  names the layer it met and discards the row.
* **The two engines disagree about distance and about sideways.** On the same release numbers the
  simulated path carries this disc 8 to 33 m further than the game's physics flew it on every
  condition except the anhyzer one, and it drifts to the thrower's right (+14 m average) where
  the game's disc came down to their left (-10 m). Heights agree within about 2 m.
* **The two sides do not end at the same height.** The simulator has no terrain; the harness asks
  it to fly to `TechDisc.FlightMaxVerticalDropM` below the release, and the game's disc met fairway
  about 1 m below it. The rows carry both (`sim_end_below`, `touch_above_release`) so the gap can
  be read with that difference in mind rather than as pure physics.
* **A fast release at this tee is not measurable.** Every 70 mph throw from the tee this run used
  went into the woods or took a penalty on every line tried, so that condition has no clean game
  row, and the report says so instead of averaging around it.
