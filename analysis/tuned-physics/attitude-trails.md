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

## What it changed

* `DiscSpec.PrecessionInertia` - `(jz - jxy) * mass`, the denominator the trail divides by, kept
  apart from `ITransverse` and `IUp`, which are the rigid body's own inertias and are still what
  the inertia patch writes.
* `FlightModel` steps the axis by that measured rate instead of integrating the body's angular
  velocity, and carries `OmegaGround` from it so a trail's `omega_*` columns have something to be
  compared with.
* `trail` in the tuner, the command above.
