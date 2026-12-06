# The disc's attitude, frame by frame, in the shipped game

Written 2026-12-04 while [../plans/tuned-flight-within-5m.md](../plans/tuned-flight-within-5m.md)
was being carried out. That plan's test is where the disc lands, and the tuner reaches a landing
through the disc's rotation: its pitching moment, its inertia, its spin bleed and its transverse
damping turn the disc over, and the tilt is what pushes it sideways. Until this capture existed,
the only evidence about that rotation was the landing, which any wrong law can be fitted to -
a moment scale and an inertia scale that cancel each other at 55 mph still disagree at 45 mph.
So the shipped game was asked to write what its disc actually does, every frame, and the model
was compared against the trail rather than against the number at the end of it.

## The capture

`Debug.AttitudeProbeFile` in the plugin (`src\TechDiscInput.Il2Cpp\AttitudeTrail.cs`, sampled from
`FlightRecorder` while the disc is in flight) writes one row per frame:

```
t_sec,carry_m,right_m,height_m,speed_ms,v_aim,v_right,v_up,omega_aim,omega_right,omega_up,spin_rpm,roll_deg,nose_deg
```

with a `# throw` header line carrying the release and the mold's mass, diameter and the two
inertia numbers the game's own `SetInertiaTensor` wrote. Capture it with `TechDisc.TunedFlight`
off and `Debug.NoWind` on, or the trail records the tuned disc and the comparison is circular:
this file is the game as installed. Three throws are on disk in
`data\attitude-cap.csv` (`_sandbox\cfg\TRail-cap.cfg` with
`analysis\flight-comparison\rows-trail-Captain.csv`, Captain at 45, 55 and 60 mph).

The frame is the thrower's: `carry_m` along the aim, `right_m` positive to the thrower's right,
`height_m` above the release. `roll_deg` positive is the top of the disc tilted to the thrower's
left - hyzer for a right-handed backhand throw - and `nose_deg` positive is nose up. The three
`omega_*` are radians per second about those same axes, straight out of `rb.angularVelocity`.

Read it back with:

```bat
dotnet run --project src\TechDiscPhysics -c Release -- trail
```

which flies the same release in the model and prints the two trails side by side.

## What the trail says

**The disc's axis turns slowly; its reported angular velocity does not.** Over the glide of a
captured throw the disc's axis moves at 0.13-0.19 rad/s, while the part of `rb.angularVelocity`
across that axis averages 52-57 rad/s:

| throw | frames | `|du/dt|` of the axis | `|omega|` across the axis | ratio |
|---|---|---|---|---|
| CAP-01, 55 mph | 321 | 0.135 rad/s | 52.2 rad/s | 385x |
| CAP-11, 45 mph | 231 | 0.189 rad/s | 56.5 rad/s | 299x |
| CAP-16, 60 mph | 403 | 0.129 rad/s | 57.2 rad/s | 443x |

A rigid body whose angular velocity is 52 rad/s across its symmetry axis turns its axis at 52
rad/s. This disc does not, so the transverse part of what PhysX reports is a nutation that the
0.02 s fixed step reports and does not integrate. Integrating the rigid body's Euler equations
against that angular velocity - which is the first thing to try, and was tried - spins the disc's
axis tens of revolutions a second and lands nothing resembling a throw.

**What the axis does follow is the quasi-steady precession.** Its rate is the pitching moment over
the spin's angular-momentum leverage, `|moment| / ((jz - jxy) * mass * spin)`, about an axis along
the torque, with the game's own transverse damping on it. That is the law
`src\TechDiscPhysics\FlightModel.cs` integrates, and with the captured coefficient curves and the
tuning at identity it reproduces all three recorded trails:

| throw | model carry vs game | model sideways vs game | worst roll error | worst nose error |
|---|---|---|---|---|
| CAP-01, 55 mph, launch 8 | +3.27 m | +0.50 m | 2.71 deg | 2.88 deg |
| CAP-11, 45 mph, launch 8 | +2.49 m | +0.24 m | 2.55 deg | 2.80 deg |
| CAP-16, 60 mph, launch 12 | +2.92 m | +0.39 m | 2.55 deg | 3.08 deg |

Worst over the three: carry +3.27 m, sideways +0.50 m, roll 2.71 deg, nose 3.08 deg. That is the
model's fidelity to the game before any tuning, and it is why the tuning can be fitted in the
tuner and trusted in the game.

**The law is about 7% slow.** The game's roll at the end of the glide is 2.0-2.5 deg past the
model's - 35.5 against 33.2 deg on CAP-01, 38.6 against 36.2 on CAP-11, 36.1 against 34.7 on
CAP-16, out of 35 deg of roll built over five to seven seconds. Two things could account for it:
the step that advances the axis is the model's discrete `dt` against PhysX's own sub-stepping, and
`AngularDragForce` writes the transverse spin toward 0.02 rather than scaling it, which the model
approximates. It is left as a known floor rather than fitted away, because the tuning's moment
scale buys the same few degrees and the acceptance is measured in the game, where the game's own
rate holds.

## The Driving Range capture, with the tune on

`data\dr-range-captain-r1-attitude.csv` is a second capture, thrown on the Driving Range's flat
field (`_sandbox\cfg\DR-tune.cfg`, tag `dr-tune`): 10 Captain releases at 65-100 mph, hyzer -15, 0
and +15, `TechDisc.FlightEngine = TunedBaseGameEngine`. That is the tuned disc, not the game as
installed, so it is compared against the tuned model and not used as evidence about the law - the
three throws above stay the measurement of the unmodified flight.

`trail --file data\dr-range-captain-r1-attitude.csv --all --tuning tuned-flight.cfg` flies each
release again in the model and writes both, frame by frame. That dump is sampled over the whole
captured throw, and the game's disc rolls on for seconds after it meets the field while the model's
stands where it landed, so the means below are read only over the frames up to each throw's own first
touch - the number the acceptance row measures (`_sandbox\trail-means.py`, scratch, pairs the dump
with the telemetry's `touch_time`):

| throw | mean roll error | mean nose error | mean height error | mean carry error along the frames |
|---|---|---|---|---|
| RNG-20, 65 mph, hyzer -15 | 1.68 deg | 0.25 deg | 0.47 m | 0.37 m |
| RNG-21, 65 mph, hyzer +15 | 1.72 deg | 0.57 deg | 0.77 m | 0.48 m |
| RNG-01, 70 mph, hyzer -15 | 2.06 deg | 0.28 deg | 0.54 m | 0.47 m |
| RNG-04, 70 mph, hyzer 0 | 2.31 deg | 0.47 deg | 0.80 m | 0.39 m |
| RNG-07, 70 mph, hyzer +15 | 2.04 deg | 0.25 deg | 1.19 m | 0.29 m |
| RNG-08, 80 mph, hyzer -15 | 2.61 deg | 0.29 deg | 0.59 m | 0.33 m |
| RNG-11, 80 mph, hyzer 0 | 2.87 deg | 0.47 deg | 0.87 m | 0.48 m |
| RNG-14, 80 mph, hyzer +15 | 3.23 deg | 0.68 deg | 1.22 m | 0.40 m |
| RNG-16, 90 mph, hyzer 0 | 3.28 deg | 0.42 deg | 0.91 m | 0.54 m |
| RNG-24, 100 mph, hyzer 0 | 3.78 deg | 0.37 deg | 0.93 m | 0.38 m |

Over the 2919 frames those ten throws reach: roll 2.45 deg, nose 0.43 deg, height 0.88 m, carry
0.41 m, sideways 0.72 m, spin 50-134 rpm. The roll error grows with speed, which is the same
7%-slow axis step named above showing up where there is more of it to see: on RNG-24, 100 mph, the
game's disc has rolled 93 deg by the frame it meets the field and the model is 9 deg behind it there,
and that row's 3.78 deg is its mean over a flight that starts with the two agreeing. The same row is
0.38 m off on carry, which is the shape paid for rather than the lean.

Against the Tech Disc answer's own trail the two are read at the answer's five sample times
(`sim_att_*` in `data\techdisc-flights-range-targets.csv`), each reading before that throw's first
touch - 41 readings over the ten throws. The game's disc is 2.17 deg of roll, 0.37 deg of nose and
0.41 m of height from the answer at those times; the tuned model's flight of the same release is
0.98 deg, 0.24 deg and 0.46 m from it; the model against the game at the same times is 2.56 deg,
0.40 deg and 0.81 m, which is the 2-3 deg the frame table above measures. Both lean a little harder
than the answer does, the game about twice as much as the model, and the lean is the biggest error
left rather than a one-way bias: the round's largest miss, RNG-07 at -4.80 m of carry, is a hyzer +15
row, while the other +15 row, RNG-21, lands 3.64 m long of the answer.

Spin goes the other way, and is the one number the round says the tune does not hold. The game's disc
gives up roughly twice the fraction of its spin that the model's does before the field: RNG-04 starts
at 1408 rpm (the swing asks 1423) and reads 1192 rpm at the field, 15% gone, where the model's flight
of the same release reads 1307 rpm, 8% gone; over the ten throws the game loses 9-37% and the model
5-19%, the two largest losses being the round's two longest flights, RNG-21 and RNG-07. Mean gap at the
touch 123 rpm, over the answer's five sample times 80 rpm - `_sandbox\spin-trail.py` (scratch) reads
the probe's `spin_rpm`, the model path's `spin_rpm` and the answer's orientations at those five times.
That script is also how the Tech Disc side was found out: the answer states no spin, and the rotation
its quaternion makes about the disc's own axis sums to 31-89 turns over a flight, 495-694 rpm, whatever
the throw was asked at - 47 turns over RNG-24's 4.09 s against a release of 2033 rpm. The answer
therefore checks the disc's tilt and not its spin rate, and the spin gap can only be closed against the
game's own trail: `spinBleedRadPerStep` is fitted today through what a flight lands at, not through
what it arrives at in rpm.

## What it changed

* `DiscSpec.PrecessionInertia` - `(jz - jxy) * mass`, the denominator the trail divides by, kept
  apart from `ITransverse` and `IUp`, which are the rigid body's own inertias and are still what
  the inertia patch writes.
* `FlightModel` steps the axis by that measured rate instead of integrating the body's angular
  velocity, and carries `OmegaGround` from it so a trail's `omega_*` columns have something to be
  compared with.
* `trail` in the tuner, the command above.
