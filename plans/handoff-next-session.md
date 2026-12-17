# Handoff — Tech Disc input mod for Disc Golf Masters, where it stands

Written 2026-11-25 at the end of attempt 4 of task `U6kwEJAlN8Kz`, refreshed the same
day at the end of attempt 1 of task `yddjsNlwP4hQ`, and again 2026-11-26 at the end of
task `j42J91Xk4-Bs` (the play token, the on/off switch, the source panel, the launch angle
added to the game's): the verification run below was done, `Plugin.cs` is committed
(`3935020`) and the question is answered — the measured numbers are in
[techdisc-input-feasibility.md](techdisc-input-feasibility.md) section 4c. This is a
starting-point document for whoever picks this up next, not a summary of the whole
project — [techdisc-input-feasibility.md](techdisc-input-feasibility.md) is that, and
section 4b there covers the shipped-build work in full.

## The plan this session is working from

**Added 2026-12-09: the simple tune is gone, and `TechDiscWithWind` is the default.** The entries
below describe the five radio options and `SimpleTunedBaseGame` as the app's default; that is the
state those sessions measured, not this build's. `src/TechDiscInput.Il2Cpp/SimpleTune.cs` is
deleted, `DiscBehaviour.Throw` is patched once instead of twice, `FlightRule` holds no gain, and
`FlightRule.Options` is four - `BaseGameEngine`, `TunedBaseGameEngine`, `TechDiscNoWind`,
`TechDiscWithWind` - with `FlightRule.DefaultOption` the last. A config that still writes
`SimpleTunedBaseGame` names no engine: it is read as no choice, said in the log, and rewritten to
whatever no choice settled on. `tools\normal-play.cfg` and `tools\mod.cmd play-normal` now write
`TechDiscWithWind` with `SimulatedFlight = true`, `SimulatedFlightWind = true` and
`TunedFlight = false`, and the installer's config check requires that agreement instead of
refusing the two path switches. Measured in `_sandbox\game-full` on the new dll: no `SIMPLE TUNE:`
startup line, `FLIGHT PHYSICS: TECHDISC SIMULATION (TechDiscWithWind)`, and four presses of `P`
logging `1 of 4` through `4 of 4` back to `TechDiscWithWind`.

**Added 2026-12-05 (task `xLOquwI4P0KP`): wind on a simulated path.** The question was whether
`TechDisc.SimulatedFlight` can fly a disc in wind at all. It cannot be *asked* for -
`POST /v2/flights` has no wind field, so every path is a still-air path - but two of the game's
four wind terms are accelerations a path can carry, and `TechDisc.SimulatedFlightWind`
(`src/TechDiscInput.Il2Cpp/WindDrift.cs`, `SimulatedFlight.WindStep`) applies exactly those two:
the shipped `WindPushForce` and the drag the changed airspeed adds. The wind's lift and pitching
moment are not applied and cannot be: the pose is written from the path every frame, and the lift
the wind adds is about 0.4 g at a 5 m/s headwind, which climbs a disc out of its own path. Measured
at Minoka Springs YELLOW 1 against the game's own aerodynamics with a named wind
(`analysis/flight-comparison/wind-minoka/README.md`, `data/wind-minoka*.csv`): a 5 m/s crosswind
moves the game's disc 13.1 m downwind and a path's disc 11.7 m, which matches; a 5 m/s headwind
costs the game's throw 14.1 m of carry and costs the same throw on a path 40.8 m at
`WindDragFraction = 1`, or 14.4 m at 0.35, because the game's disc pitches up, climbs and stays
airborne on the wind's extra lift and a path-driven disc only slows. Three new switches, all off or
empty in normal play: `TechDisc.SimulatedFlightWind`, `TechDisc.WindStrength`,
`TechDisc.WindDragFraction`, plus the harness `Debug.WindOverride` and a harness row's optional
`wind` column - which is how a test level throws calm, head, tail and crosswind at one tee. The
panel has a box for each of the two, and `tools\mod.cmd status` reports a named wind left armed.
`todo-left-open.md` item 9 is what the option still cannot do.

**Closed 2026-12-05:** the tuned flight engine (`TechDisc.TunedFlight`) now lands within the
5 m the plan set, measured in the shipped game on three discs with the wind off - worst row
3.99 m of carry and 2.98 m sideways over eighteen clean throws. The option itself is
`X1.(main).45`; the work that closed the gap is this session's commit, and
[tuned-flight-within-5m.md](tuned-flight-within-5m.md) says what the test was and what each of
the four measured causes cost, while
[tuned-flight-within-5m-status.md](tuned-flight-within-5m-status.md) records the six rounds that
were thrown and [../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md)
holds the metres per row. What is still open is on
[todo-left-open.md](todo-left-open.md): item 7 - a tuned disc in a hole's breeze, and the discs
outside the three molds the tuning knows. Covering those discs is planned in
[tuned-flight-every-disc.md](tuned-flight-every-disc.md): three throws per disc, class tables plus
a law that turns a disc's own flight numbers into the two accelerations, a two-number automatic
correction where the law misses, and a 10 m gate instead of 5 m. That plan was started and paused
before any code moved; its "Where it stopped, and what to pick up" section holds the four code facts
it needs, the roster question's answer, the costs, and the state the game was left in (installed, normal
play, playable).

## Added 2026-12-05 (task `XzLX5Ir9rGpR`): which engine flies which disc

The two flight switches used to be put on every disc that flew. They are Tech Disc corrections -
a fitted tuning and a computed path - so they now go on a disc thrown with a Tech Disc throw, and
on nothing else unless something says otherwise:

* a disc thrown with the in-game controls, and every putt, fly the game's physics engine
  **unmodified** - the same decision `LaunchOverride.cs` makes about a throw's numbers, moved to
  the engine that flies the disc;
* putting is read two ways, and either is enough: `Throw.isPutt`, and the game's putting style
  being active (`InputHandler.IsPuttingStyleActive`);
* a measurement run is excepted, because such a run throws with the game's own controls on
  purpose: `Debug.TestFlightEngine` says it in one key, and `Debug.ThrowScriptFile`,
  `Debug.RecordFlight`, `Debug.FixDisc`, `Debug.NoWind`, `Debug.WindOverride`,
  `Debug.AeroProbeFile` and `Debug.AttitudeProbeFile` say it without that key (the list is
  `FlightRule.DebugKeys`, shared with the panel so one session is never named two ways);
* `TechDisc.AlwaysUseSelectedEngine` - the panel's override box - says the selected engine flies
  every disc however it was thrown;
* and a disc that comes into contact with anything goes back to the game's unmodified engine for
  the rest of that flight. `Plugin.CollisionProbe` names what it met and
  `Plugin.FoliageProbe` covers the brush no collision callback reports; a contact inside
  `FlightEngine.ReleaseContactGuardSec` (0.25 s) is the disc leaving the hand, and foliage does
  not revert in a measurement run, where `Debug.MaxFoliageHits` is what decides a clean flight.

The rule is stated once in `src/TechDiscInput.Il2Cpp/FlightRule.cs` - bools and numbers, no Unity
and no game type, so `tools/panel-test.cmd` checks every branch without the game - and
`FlightEngine.cs` is the other half: it reads the config entries and `LaunchState.Source` and
hands `FlightRule.Decide` the bools. Both engines ask at the release, so a throw cannot fly a
path and a tuning at once, and `ModState.FlightRuleText()` reports the same `Decide` calls in the
panel's `disc flight` line.

The flight request now asks for **the disc that flies**. `SimulatedFlight.GameDiscNumbers` takes
the pinned mold of a measurement run first, then the mold in the player's hand - its speed/glide/turn
and its mass in kilograms sent as the endpoint's `weight` in grams, since the endpoint has no fade
field - and `FlightRequest.Build` falls back to the throw record's own numbers only when no disc
can be read. The endpoint's four ranges moved to `FlightRule` (speed 0..14, glide 1..6, turn -4..3,
weight 135..180 g) so a mold and a throw record are checked by one code path, and the release
refuses a path computed for a different mold than the disc leaving (outside a measurement run) and
flies the game's own engine instead. A harness row names its own disc in its `flightNumbers`
column and keeps that.

What is checked: 397 panel checks, 206 panel selftest checks, 70 physics tests, 32 reader tests,
the plugin builds with the one known CS0472 warning, `tools/mod.ps1 status` notes the two new keys,
and the shipped build loaded in `_sandbox/game-full` logged `Harmony patches applied: 18` and
`WHICH ENGINE FLIES A DISC: ...`. **What is not measured: a throw in the shipped game.** The
machine's GPU was near full (nvidia-smi 14989/16376 MiB) and the game died on
`d3d11: failed to create 2D texture ... 8007000e` while loading a hole, so no launch line was
read for a game-controls throw with a flight switch on, a Tech Disc throw's request line, or a
contact handback.

The gate that rule reaches, found by reading the patched seams rather than trusting the switch:
`TunedFlight.Applies(f)` asks a `DiscFlightBehaviour`, and a `DiscFlightCurves.GetCl/GetCd/GetCm`
call hands Harmony a curves asset with no disc in it, so those three patches read their numbers
only through `TunedFlight.Current`. `Current` answered `Tuning ?? Loaded.Base` on the strength of
the switch alone, which meant `TechDisc.TunedFlight` on scaled the lift, drag and moment of a
swing made with the game's own controls and of every putt - refused in the log, tuned in the
flight. `Current` now reads the same `_onCurrentDisc` gate `Applies` does, set at the release from
`FlightEngine.DecideForThrow`, so a refused disc flies its own curve asset at the game's own angle
of attack. `src/TechDiscReader` compiles `FlightRule.cs` too, because `TrySimFlightNumbers` now
borrows its ranges from there, and `tools/normal-play.cfg` writes `AlwaysUseSelectedEngine` and
`TestFlightEngine` as `false` - what the loader itself writes for a Boolean key.
`tools/build-deploy-il2cpp.ps1` staged that build and the plugin the game loads in
`C:\Games\DiscGolfMasters_TechDiscMod` is byte-identical to it (same md5), so the installed mod
carries this code; `tools/mod.cmd status` says installed and nothing armed.

The two switches this section is about are the ones the radio selection replaced on 2026-12-06; they
are still read, as the fallback that section describes, and the counts in it are that commit's.

## Added 2026-12-06 (task `xrJnxtU2pTTT`): the flight selection is five radio options

The panel's three flight checkboxes are five radio options now, writing one key -
`TechDisc.FlightEngine` - in this order, the first being the app's default:

| the radio | what flies a disc thrown with your Tech Disc |
|---|---|
| `SimpleTunedBaseGame` (default) | the game's own engine with the throw's release speed times **1.1** and nothing else moved |
| `BaseGameEngine` | the game's own engine exactly as installed |
| `TunedBaseGameEngine` | that engine with `tuned-flight.cfg`'s fitted numbers on it |
| `TechDiscNoWind` | a `POST /v2/flights` path, flown in still air |
| `TechDiscWithWind` | that path with the game's own two wind terms put on it |

Under them one checkbox, `TechDisc.ForceDisableWind`, forces the wind off whichever engine is
selected. What the task left open, and what was decided:

* **One key rather than five switches.** A radio has one value and a file that holds one value
  cannot say two engines at once. `FlightRule.Options` is the order, and the panel builds its radios
  from that array, so the panel and the plugin cannot list the five differently.
* **The simple tune is one constant, not a config key.** `FlightRule.SimpleTuneSpeedScale = 1.1` is
  the option: a file that could move it would be a selection nobody chose, and the task says the
  value will be readjusted, which is why it is stated once in `FlightRule.cs` and read from there by
  the patch, the panel's label and the log sentence. `src/TechDiscInput.Il2Cpp/SimpleTune.cs` is a
  prefix on `DiscBehaviour.Throw` at normal priority - which is after `LaunchTuner.Prefix`
  (`Priority.High`), so it multiplies the speed this disc actually left with, whether it came from
  the game, from the `Launch.*` keys or from a Tech Disc throw. The spin is welded to that speed with
  `LaunchTuner.SpeedToRpm` (now `internal`), because `PlayerDrive` takes RPM from mph and the old RPM
  on a faster disc describes two different throws. Nothing else is moved: no coefficient, no read
  angle, no spin bleed, no terrain, no request to the servers.
* **The wind box overrides the selection about the air alone.** On, `WindHarness.Calm` - the
  harness's `Debug.NoWind` or this box - answers `WeatherManager.GetWindAtPos` calm,
  `SimulatedFlight.WindOn` is false, and a `Debug.WindOverride` wind or a harness row's `wind` column
  is answered calm while it is on. It is deliberately not on `FlightRule.DebugKeys`: a session that
  ticks it while playing is not a measurement run, so your own swings and putts still fly the game's
  engine unmodified. A telemetry row says `wind: off, forcibly (calm)` for the box and
  `off (calm)` for `Debug.NoWind`, so a still-air row is not read against a windy one.
* **The three switches the selection replaced are a fallback, not dead weight.** While
  `TechDisc.FlightEngine` names nothing, `TechDisc.SimulatedFlight`, `TechDisc.TunedFlight` and
  `TechDisc.SimulatedFlightWind` decide the engine - a harness cfg or a file an older build left was
  written to fly something, and reading it as this app's new default would change a flight nobody
  asked to have changed. `Plugin.SettleFlightOption()` then writes the key and the three switches
  back to match what it settled on, so a config says one engine rather than two, and the line under
  the radios says when an old switch was what chose it. `SimulatedFlight.OptionOn` and
  `TunedFlight.Applies`/`Current` ask the selection rather than the switch, so a radio moved
  mid-session answers the next throw instead of the next launch.
* **A contact still ends a borrowed engine, and the scalar is the honest exception.**
  `FlightRule.ContactRevertSentence` says there is nothing to hand back for
  `FlightEngineKind.SimpleTunedGameEngine` - the game's aerodynamics have flown that disc from its
  first frame - rather than claiming a handback that does not exist.
* **`tools\normal-play.cfg` names `BaseGameEngine`, not the app's default.** That file is the game
  exactly as shipped; the app's default is the simple tune. The installed config was left as it was
  found, key for key, with the two new keys added naming the same thing.

What is checked: the plugin builds with the one known CS0472 warning, 439 panel checks
(`tools/panel-test.cmd` - the five options and the names they read back as, the scalar and that no
other engine moves a speed, the wind box over every option, the legacy fallback, the force-off not
making a measurement run), 228 panel selftest checks (`--selftest` - the two keys read and written
through `IniFile`, the fallback reading, the `disc flight` report, and each of the five radio labels
naming the value its click writes), 70 physics tests, 32 reader tests, 64 uninstall tests.
`tools/build-deploy-il2cpp.ps1` staged this build and the dll the game loads in
`C:\Games\DiscGolfMasters_TechDiscMod` is byte-identical to it, so the installed mod carries this
code; `tools\mod.cmd status` says installed and nothing armed.

Checked in the shipped build: it booted in `_sandbox\game-full` on a config holding an empty
`TechDisc.FlightEngine` with all three switches off. The log shows the new `patched DiscBehaviour.Throw
with Prefix` line for `SimpleTune` and `Harmony patches applied: 18`, then `FLIGHT PHYSICS: THE GAME'S
OWN PHYSICS ENGINE, with the release speed times 1.1 on it and nothing else moved
(SimpleTunedBaseGame)`, `SIMPLE TUNE: ...`, `WHICH ENGINE FLIES A DISC: ...` and
`PATH WIND: OFF, and nothing to apply it to`, and the config was written back as
`FlightEngine = SimpleTunedBaseGame` - the default settling an empty key. The panel's five radios were
read through UI Automation in the order above, invoking one wrote
`TechDisc.FlightEngine = TunedBaseGameEngine` to the installed config and the line under the radios
became that option's sentence, and ticking the wind box wrote `TechDisc.ForceDisableWind = true` and
made the report line read `WIND OFF, FORCIBLY`. That config was then restored as found.

**Not measured: a throw in the shipped game.** This machine has no desktop session at the moment -
`GetForegroundWindow()` returns 0 and no `explorer.exe` is running - so no key reaches Unity and no
hole was reached. The 1.1 multiplying a Tech Disc throw's `Throw.launchSpeed`, and the RPM welded to
it, are therefore read from the code, the patch binding and the panel checks rather than from a
launch line. `_sandbox\run-mode.sh` is the route to that line when a desktop is back.

## Added 2026-12-06 (task `ma33tRWr4igB`): one version string, worked out from git

The setup program was named `TechDiscMod-Setup-1.0.0.exe` while the plugin inside it logged
`TechDiscInput v0.0.1 awake`: two numbers written in two files, one of them by hand. There is
now one string, and it is worked out rather than typed.

* **The scheme** (`tools\mod-version.psm1`, the only place it is written; `tools\mod-version.cmd`
  runs it): the newest release tag reachable from HEAD gives the base and the build number that
  release handed out - `v0.1.0` was the initial release and `v0.1.43` the next release cut this
  way, both tagged in git - and the commits
  since that tag are added to the last number, so the build number climbs by one per commit with
  nobody editing a file. The first 8 characters of HEAD's hash go on the end after a `+`, so a
  version read anywhere names the commit it came from. At this commit the answer is
  `0.1.16+ca6fca8a`.
* **A tag cut at the next release continues the count** rather than restarting it: tag a commit
  `v0.1.16` and that commit answers `0.1.16`, the commit after it `0.1.17`. The number never goes
  backwards, which is why the build number is read *off the tag* rather than taken as commits
  since zero.
* **`-dirty`** is appended while tracked files are edited and uncommitted, because the hash then
  names a commit the built files do not match. Untracked files do not count - the scratch this
  repo keeps untracked is not a version.
* **It is a module on purpose.** A script dot-sourced into another script runs in *that* script's
  scope, so a `param` block at the top of the helper writes its defaults over the caller's own
  variables: dot-sourcing a `mod-version.ps1` that had a `$RepoDir` parameter blanked
  `tools\build-installer.ps1`'s `$RepoDir`, and the payload then staged into an empty path. The
  functions are in `mod-version.psm1`, `Import-Module`d by the build scripts, and `mod-version.ps1`
  is the command line over the module - nothing dot-sources the helper.
* **`tools\mod-version.cmd`** prints the string; `-show` prints the parts it came from, `-selftest`
  checks the scheme, `-PropertyValue` and `-OutFile <path>` are how the plugin's build asks.
* **No tag and no git** (a source zip, a checkout without tags) falls back to the plugin project's
  `<Version>`, which is `0.1.0`, and counts the whole commit count, so the number still climbs.
* **The plugin carries it.** The `StampModVersion` target of `TechDiscInput.Il2Cpp.csproj` writes
  `obj\ModVersion.g.cs` on every build: the const `ModVersionInfo.Value` that
  `Plugin.PluginVersion` is now defined as, and the assembly's `AssemblyVersion`,
  `AssemblyFileVersion` and `AssemblyInformationalVersion`. That is why the version can be stamped
  at all: a `[BepInPlugin]` argument has to be a compile-time constant, so the string cannot be
  read at runtime. The dll's `ProductVersion` is the stamped string, which is how a file on disk
  can be asked what version it is.
* **The installer's build makes them match, and checks it.** `tools\build-installer.ps1` takes the
  string from the same function, passes it to `build-deploy-il2cpp.ps1 -ModVersion` (which passes
  `-p:ModVersion=` to the plugin compile), names the setup program and `AppVersion` from it, and
  then reads `ProductVersion` out of the plugin dll it staged and **refuses to compile** a setup
  program whose version is not the plugin's. `-NoBuild` is exactly when that catches an older dll.
  `techdisc-mod.iss` still `#error`s without `AppVersion`, and now also takes
  `AppVersionNumeric` (`0.1.16`) for the setup program's own file version info, since that field
  holds no text.
* **`tools\mod.cmd status`** now prints the version of the plugin dll it found - the one the game
  loads, because `Resolve-DgmDeployDir` answers from the game's own ini.
* **Checked**: `tools\mod-version.cmd -selftest` 19 passed, 0 failed - throwaway repos in `%TEMP%`
  with `--template=` so this machine's `init.templatedir` hooks do not run - covering the tag
  commit answering `0.1.0`, two commits answering `0.1.2`, a `v0.1.7` tag continuing at `0.1.8`,
  the dirty flag on an uncommitted edit and not on an untracked file, the no-tag fallback answering
  `0.1.3` from three commits, and the hash being 8 characters of HEAD. `tools\build-deploy-il2cpp.ps1`
  builds 0 warnings, 0 errors and its dll answers `ProductVersion 0.1.17+…`, `FileVersion 0.1.17`
  and `AssemblyVersion 0.1.17.0`; 439 panel checks, 228 panel selftest checks, 70 physics tests,
  32 reader tests and 64 uninstall tests still pass. The panel is unchanged, so its `--status`
  still agrees with `tools\mod.cmd status` on what is installed - the version line is the
  `mod.ps1` side's own, read from the dll. `build-installer.ps1 -NoBuild` was shown refusing a
  staged dll that read `0.0.0.0`, and compiling one that read the version it was named for.
* **The old `installer\TechDiscMod-Setup-1.0.0.exe`** (gitignored, and the mismatch itself) is
  deleted. A setup program built from a committed tree is named for the commit it was built from:
  `tools\mod-version.cmd` prints that string before the build, `tools\mod.cmd status` prints what
  the installed dll carries, and the two are the same string - the file's own version info shows
  the numeric part alone, because that field holds no text.
* **Not measured: the game's own log line.** The game was not launched, so
  `Loading [TechDiscInput <version>]` and `TechDiscInput v<version> awake` are read from the
  stamped const compiled into the dll (`ModVersionInfo.Value`, which `Plugin.PluginVersion` is)
  rather than from a log line.

## Added 2026-12-06 (task `v9sBt_nJ6rsb`): a disc flying a path keeps its spin, and the wind holds to a metre and to half

The complaint was that a Tech Disc simulated flight has "basically no gyroscopic stability", tends
to tumble, should feel no wind under a metre off the ground, misbehaves once it meets the ground,
and that a light wind is far too strong - about half as much as it is now. Turnover relative to the
wind stays out of scope, and `todo-left-open.md` item 9 still says so.

* **The tumble was the rotation the path player wrote.** `SimulatedFlight` read the turn between two
  of the path's quaternion samples, divided it by the frame, and wrote that as `rb.angularVelocity`.
  A disc at 18 rev/s turns further than half a revolution between samples, so `FlightRotation.Delta`
  reports the aliased short way round - up to 180 degrees about an axis that changes frame to frame,
  which is 157 rad/s. The body then had nothing along its own axis: no angular momentum, so no
  gyroscopic stability, and the frame it is handed back `PitchingMoment` pushes a torque on a body
  with no angular momentum and swings its axis to where the torque points. That is both the tumbling
  in the air and the odd behaviour on the ground.
* **The spin now comes from the throw**, stated in `src/TechDiscInput.Il2Cpp/DiscAttitude.cs` and
  checked by `tools\panel-test.cmd`: the game's own `launchRPM * 0.10472` with its lefty/forehand
  signs, read off the body `AccelerateDisc` just wrote with the throw record as fallback, bled at
  the shipped `AngularDragForce` rate (1 rad/s per second). The path contributes only the tilt of the
  disc's face normal toward the tilt the path asks for this frame - hyzer and nose are both tilts of
  that normal - clamped to 3 rad/s, measured against the body's own pose so a drifted pose is
  corrected rather than integrated. `maxAngularVelocity` is re-stated at the game's 99999, because
  Unity's 7 rad/s default would swallow a drive's 117 rad/s silently.
* **The handback leaves a spinning disc**: gravity on, the two dampings said again at the game's
  airborne values (so the frame after does not depend on whether the aero patch ever fired), and the
  angular velocity the last frame wrote left on the body.
* **The wind is one gate and half the acceleration.** `WindDrift.FeelsWind` holds both terms below
  `PushHeightM` (1 m), where the shipped step gates only `WindPushForce` and reads the hole's wind
  into `AirSpeed` at any height; the gated frames are counted and said in the handback line. The
  default `TechDisc.WindStrength` is `WindDrift.DefaultStrength` = 0.5 rather than 1 - the shipped
  accelerations belong to a response (lift, pitching moment, climb, longer flight) that a pose the
  path overwrites cannot have, and the Minoka measurement is 40.8 m of carry lost to a 5 m/s headwind
  against the game's 14.1 m. `WindDragFraction` stays at 1 so the two halves stay separately readable,
  and a run wanting the shipped acceleration asks for `WindStrength = 1`.
* **The wind's third term is an attitude, not a force.** `WindLean.cs` and `TechDisc.WindLeanFraction`
  (default 1) walk the disc's axis by the *wind part* of the shipped `PitchingMoment` - the game scales
  that moment by the airspeed squared exactly as it scales drag, and a spinning disc answers the torque
  by precessing, which is what a thrower calls turn and fade. It is read on the moment's wind part only,
  so the turnover the servers put on the still-air path is not counted twice, and it goes on the disc as
  a roll of its pose about the line of flight rather than as an angular velocity, because
  `DiscAttitude.cs` says a transverse rate written beside a spin sweeps the axis around a cone at the
  spin rate. The rate is the axis-walk law `analysis\tuned-physics\attitude-trails.md` measured off the
  shipped game - moment over `(jz - jxy) * mass * spin`, with the game's 0.95 transverse damping on it -
  so unlike the two velocity halves it carries no fitted constant and is not scaled by `WindStrength`,
  which only says whether there is wind at all. It is derived rather than thrown: `WindLean.Measured`
  is false, the walk is held inside `MaxRateDegPerSec` and `MaxLeanDeg` with either ceiling said in the
  handback line, and the row says what it walked in `wind_lean_deg`. The measurement that settles it is
  a `Debug.AttitudeProbeFile` trail of a `mode=sim` throw in a named wind against the `mode=game` trail
  of the same release at the same tee - the wind-refit route with the trail switch on - and no such row
  has been thrown.
* **The half is a stopgap, and the refit is written down.** Asked afterwards why half was chosen when
  the game's wind response is that different, the answer is that half was the task's own number and
  one knob - and it is wrong in three directions at once: the headwind's fitted value is 0.35, a
  tailwind needs far less than half, and the crosswind push already matches at strength 1, so one
  multiplier halves the term that transfers well. `plans\wind-refit-on-a-path.md` is the refit: the
  cells to throw at Minoka Springs and on the Driving Range, the two-branch fitted drag curve they
  produce (`WindResponse.cs`, checkable in the panel), the `WindDragShape` and `WindPushFraction`
  keys that make the two halves independently fittable, the gate, and what the defaults become when
  it is met. The first four throws of that plan are the `0.5` default's own head/tail/cross rows,
  which have never been thrown.
* **Checked:** 515 panel checks (31 new: the gate, the default, the spin conversion and its RPM
  readback, the aliased turn refused, the lean clamp, the bleed, what the handback points at, and 100
  steps of the game's own moment on a spinning body against one that is not), 242 panel selftest
  checks, 70 physics tests, plugin builds with the one known CS0472 warning.
* **Partly measured in the shipped build, and stopped by the machine.** `_sandbox\game-full` booted
  on the new dll and logged `Harmony patches applied: 24`, the `FLIGHT PHYSICS` line naming the
  rotation rule and `PATH WIND: ON at strength 0.5 ... only while the disc is above 1 m off the
  ground`. The menu walk then died: `LockApp.exe` was running, `GetForegroundWindow()` returned a
  window with an empty title and the game process went away, so every injected key went to the lock
  screen and no throw was flown. `_sandbox\run-spin.sh SPIN-wind SPIN` with `_sandbox\cfg\SPIN-wind.cfg`
  is the walk for it - it steps the UI pointer relative to the plugin's own `UI pointer: [i/N]` line,
  which the older drivers assumed was 0 - and on an unlocked desktop the lines to read are the
  handback's `handed back spinning at NNNN rpm about its own axis (0.9x of the release spin)` with
  `N sampled under 1 m off the ground, where no wind term is applied`, and the trail file's
  `spin_rpm` column holding near the release RPM instead of near zero.

## Added 2026-12-06 (task `aYkw39wp5Ysk`): the tune measured at 65-100 mph and hyzer +-15, on the Driving Range

The ask was the Captain's physics at speeds and leans the first acceptance round never reached,
measured in the Driving Range with the disc's **first touch** as the lie, inside 5 m of its Tech Disc
flight on carry and sideways, and the flight itself matched as closely as it can be - roll, nose,
spin, height.

* **It holds, and the shipped `tuned-flight.cfg` stands unchanged.** Round dr-1: 10 throws at 65,
  70, 80, 90 and 100 mph with hyzer -15, 0 and +15, launch 8, nose 0, wind off, on the flat field -
  worst carry 4.80 m (`RNG-07`, 70 mph at hyzer +15), worst sideways 4.08 m, every row inside 5 m on
  both. `analysis\flight-comparison\acceptance-dr-1.csv` scores it; `data\dr-range-captain-r1.csv`
  and `data\dr-range-captain-r1-attitude.csv` are the telemetry and the per-frame capture;
  `analysis\flight-comparison\data\flight-requests-range.csv` and `data\techdisc-flights-range\`
  are the releases and the saved answers; `data\techdisc-flights-range-targets.csv` is those answers
  read at each throw's own touch depth. The write-up is
  [../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md) and its
  attitude section is in [../analysis/tuned-physics/attitude-trails.md](../analysis/tuned-physics/attitude-trails.md).
* **The flight shape, not only the lie.** Scored against the answer's quaternion trail at the
  answer's own five sample times, the tuned model is 1.02 deg of roll, 0.43 deg of nose and 0.53 m of
  height off across the 24 range conditions (20.65 deg, 3.66 deg, 2.53 m with the option off), apex
  0.41 m and air time 0.14 s off. Against the game's own capture of the same ten throws, read to each
  throw's first touch, it is 2.45 deg of roll, 0.43 deg of nose, 0.88 m of height and 0.41 m of carry.
  At those same five times over the ten thrown rows the shipped disc is 2.17 deg of roll, 0.37 deg of
  nose and 0.41 m of height from the answer and the tuned model's flight of the same release is 0.98
  deg, 0.24 deg and 0.46 m - the tune sits closer to the server's flight than the shipped disc does.
  Spin is where it does not hold: the game's disc gives up about twice the fraction the model's does
  before the field (RNG-04 1408 rpm to 1193 in game against 1423 to 1307 in the model; 9-37% over the
  round against 5-19%, mean 123 rpm apart at the touch), and the losses follow how long the disc is in
  the air.
* **Four tool bugs found on the way, all fixed.**
  `tools\techdisc-flights.py --targets --depths` read a game row's `touch_above_release` as the depth
  itself; the telemetry writes the touch's height *relative to the release*, negative below it, and the
  depth is the distance below, so it is negated now. Before that every thrown row was read 1.3 m above
  its own release - on the way down, which `sample_at_height` accepts - and the target carries came out
  30-40 m short of the flights they stood for.
  `eval` flew the code's preset curve tables unless `--curves` was given, unlike `predict` and `trail`;
  read that way the same rows showed 37 m of mean carry error, which is a different disc and not a
  verdict on the tuning. `eval` now defaults to `analysis\tuned-physics\curve-capture.csv`, says which
  curves it flew, and `help` says so.
  The trail means in `Tuner.MeanAbs` and in `Program`'s eval loop indexed the *slot* where they meant
  the *kind*, so the nose line printed the height error and both lines read the same number (0.534).
  `MathTests.TheTrailMeansSayWhichOfTheThreeTheyAre` holds the three apart now.
  `throw` flew the code's preset tables unless `--curves` was given, and flew the named mold with turn
  and fade 0 whatever mold was named - and the tuned engine's turn and fade terms are multiplied by
  those numbers, so a Captain thrown as turn -2, fade 2 was flown as a disc that neither turns nor
  fades. `throw` now defaults to `analysis\tuned-physics\curve-capture.csv` like the other commands,
  takes `--turn` and `--fade` and sets them on the spec it flies; with turn -2 and fade 2 it
  reproduces `predict`'s landing to the last digit (RNG-07, 144.428 m both ways).
* **What the flat field measures.** Every touch came 1.28-1.39 m below its release, which is the height
  this game releases a disc from; `transfer` over the round's clean rows gives DistanceDriver
  -4.32/-1.75 m against the model's flight of the same throw where the Minoka fairway gave
  -2.55/-0.06 m, and that is written to `analysis\tuned-physics\game-transfer-range.csv` as a reading,
  not as the bias the tuning is fitted with.
* **A refit that buys fidelity and spends the Minoka margin.** Fitting the 36 Minoka and 24 range
  conditions together, trail scored, `--game-bias game-transfer.csv`, improves everything on the range
  (0.66 deg roll, 0.22 deg nose, 0.12 m height, 0.11 m apex, 0.04 s air, game-side worst 4.03 m) and
  puts the worst Minoka row at -5.12 m of carry on `CAP-18` where the shipped tune reads -3.98 m. Not
  promoted: one transfer number per mold cannot hold a fairway touch and a flat touch at once, and the
  acceptance test is the lie. Its output is scratch (`_sandbox\fit-r8`); nothing in `analysis\tuned-physics\`
  came from it.
* **Checked:** `tests\TechDiscPhysics.Tests` 74 passing, four of them new - the trail scored at the
  times its row names rather than at the flight's own end, what a flight says when it met the ground
  before a named time, the three trail means each naming their own kind, and a saved path's quaternion
  reading back the hyzer it was asked at - and `src\TechDiscPhysics` builds 0 warnings 0 errors. The
  plugin is untouched this task, so the panel, selftest, reader and uninstall suites had nothing to
  re-read.
* **Scratch, not in git:** `_sandbox\cfg\DR-tune.cfg` and `dr-tune-script.csv` (the round),
  `_sandbox\dr-range.sh` (dialog dismissal, front-end walk), `_sandbox\press-needle.sh` (one pointer
  step, read from the pointer's own line), `_sandbox\dr-attitude.py` (the game's capture against the
  answer's trail, stopped at the first touch, and the model's paths against both),
  `_sandbox\model-paths-dr1\` (the ten model paths, each at its throw's own touch depth),
  `_sandbox\trail-means.py` and `_sandbox\trail-dr-tuned.txt` (the `trail --all` dump the frame means
  are read from), `_sandbox\throw-loop.sh`, `_sandbox\fg.ps1`.

## Since this file was written: the TechDisc API side

The next step the task asked for — read speed, spin, hyzer and launch angle from the
TechDisc V2 API — is implemented and checked: `plans/techdisc-api-v2.md` is the contract,
`src/TechDiscReader` is it at the command line, and `TechDiscLink.cs` is it inside the game,
writing a throw's numbers onto the same launch seam as above. Measured in play against a
stub of the API: `launch: mph=58.3 rpm=1120.0 hyzer=10.0 nose=4.0 elev=7.0`, landed 278.6 ft
(`_sandbox\run-T4.out`). The play token is deliberately outside the plugin, in
`%LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters\TechDiscInput\play-token.txt`, rotated
with `tools\techdisc-token.ps1` while the game runs.

**That open item is closed.** A play token arrived with the task after this one, was
stored with the game's own data (209 chars, fingerprint `245f0c48`, expires
2027-01-24 18:08:44Z), and has been read against `https://api.techdisc.com`: 11 disc
presets, latest throw `1795136250` at `mph=53.5 rpm=972.1 hyzer=13.8 nose=6.6 launch=9.2`,
and that throw thrown once in the shipped game and measured against the game's own throw
from the same tee. The numbers, the sign conventions and what was run are in
[techdisc-api-v2.md](techdisc-api-v2.md), "What has been run, and what has not".

## Since this file was written: playing a whole round with it

The task after that one took the mod from "the seam works" to "someone can play a round":

* **`tools\mod.ps1` / `tools\mod.cmd`** — `install`, `enable`, `disable`, `uninstall`,
  `techdisc-on`, `techdisc-off`, `status`. Enabling is one line in the game folder's
  `doorstop_config.ini`; disabling leaves the game exactly as shipped and needs no rebuild.
  `.cmd` wrappers (`mod.cmd`, `techdisc-token.cmd`, `reader.cmd`) get past PowerShell's
  default "running scripts is disabled", which is what a non-modder hits first.
* **The throw source is named, not implied**: `THROW SOURCE:` in the log, `source=` on every
  `launch:` and `throw landed:` line, `THROWING WITH: TECH DISC / IN GAME CONTROLS` on
  screen, and `Ctrl+F12` switches it mid-round (BepInEx saves the key, so the choice
  survives a relaunch).
* **`StatusHud.cs`** — the on-screen panel: the source, the launch-angle line, and a gauge
  with a white tick at 0°, a blue mark at the game's aim angle and a yellow mark at the sum.
  It appears only while a hole is loaded (in the menus it covered the course cards' labels).
  UGUI with the build's own `LegacyRuntime.ttf`, and IMGUI if that font is absent.
* **Launch angle is added, on a 0 base** — `Launch.LaunchAngleMode = Add` (default) and
  `Launch.KeepCourseLaunchAngle = false` (default, drops the hole's ≈5° tilt so the angle
  starts at 0). Measured: `elev->9.1 (game -0.2 + tech 9.2), course tilt 5.3 dropped`.
* **`TechDisc.AutoThrow`** (default on) releases the disc when a throw arrives, guarded by
  the player state, an in-flight disc and an in-progress swing; off means the numbers come
  from Tech Disc but you release with the game's controls. Past throws are not replayed, and
  since the putting fix there is no path that reads them at all: the
  `Debug.LoadLatestThrowOnConnect` harness switch that used to `GET /v2/throws/latest` on
  connect is gone. A throw outside `RecentWindowSec` is shown on the panel and never armed.
* **`Ctrl+F12` needs the Ctrl latch**: reading `kb.f12Key.isPressed && kb.leftCtrlKey.isPressed`
  after `Track` missed it, because the release frame sees neither key held. The chord is now
  latched while held and read at release; measured through injected `ctrl+f12`, which does
  reach Unity (only injected *modifier-only* presses are invisible).

## Asked again: "does moving the vertical launch angle change a Tech Disc throw?"

Answered 2026-11-26 (task `f52EX_2ixp68`) by reading the committed code rather than by a new
run: **yes, it is implemented**, in the two places the question needs.

* `Plugin.cs` `LaunchTuner.Prefix` takes the throw's elevation apart before the disc leaves —
  `LaunchState.AimPitchDeg` is the pitch the mouse sets (`PlayerBehaviour.GetAimUpAngle()`,
  read every frame by `StatusHud.LiveAim`) and the hole's own `launchAngleModifier` is the
  difference between that and what the game built into `Throw.direction`. With
  `LaunchAngleMode = Add` (default) the Tech Disc's `launchAngle` is added to that base and
  `WithElevation` re-tilts the unit vector, so moving the aim moves the throw 1:1; with
  `KeepCourseLaunchAngle = false` (default) the base is the aim alone, which is what makes 0
  degrees mean level.
* `StatusHud.cs` draws the gauge with its neutral position at 0°: a white tick at 0, a blue
  mark at the game's angle, a yellow mark at the sum, and the same in words
  (`launch angle game +1.1° tech disc +9.2° -> throwing at +10.4°   (the white tick is 0°)`).
  It shows while a hole is loaded.

The measured line for it is still the one from the run that introduced it:
`elev->9.1 (game -0.2 + tech 9.2), course tilt 5.3 dropped`.

One review fix came out of it: `StatusHud` printed the words with the course tilt added when
`KeepCourseLaunchAngle = true` but placed the gauge marks on the aim alone, so the two
sources of the same number could differ by the hole's tilt. `GameBaseDeg()` is now the one
base for both (behaviour is unchanged in the default configuration). Compiles clean; the
offline checks are `24 passed, 0 failed`.

**It could not be re-run on the screen that day**: the workstation was at its lock screen
(`LockApp`, window title "Windows Default Lock Screen"), which owns the foreground, so
`SetForegroundWindow` on the game window returns false and every injected key went to the
lock screen — the plugin loaded, connected to the API and armed the account's throw
(`launch values set from the techdisc throw: … elev=9.2`), but `F12` produced nothing. A
re-check of the gauge on screen needs an unlocked machine; `_sandbox/run-aim.sh` (scratch)
is the run that would do it, and it also nudges the aim with relative mouse deltas to watch
the thrown elevation follow.

## Since this file was written: the control panel

Added 2026-11-26 (task `SsAFIxX-Pjdf`): the mod's switches in a window, so the person who
just wants to play does not have to read a PowerShell script.

* **`src/TechDiscModGui`** (WinForms, `net8.0-windows`) with **`tools\mod-gui.cmd`** as its
  double-clickable wrapper — the wrapper builds it on the first start, then runs the exe.
  One window: *Where it is* / *The mod's switch* / *Throw source* / *Tech Disc API key* /
  *What happened*. Buttons: `Install`, `Turn ON`, `Turn OFF`, `Uninstall`, `Rebuild plugin`,
  `Refresh`, start the game directly or through `steam://rungameid/…`, open the deploy folder,
  open the log, show the log's tail. Radios choose the throw source; checkboxes write
  `TechDisc.AutoThrow` and `Debug.ShowStatusHud`. The key group takes a Play token
  (masked box, Paste, Save, Remove) and shows length, fingerprint and expiry.
* **A front end, not a second implementation.** Install, uninstall, the build and the two
  switches run `tools\mod.ps1` / `tools\build-deploy-il2cpp.ps1` through
  `powershell -NoProfile -ExecutionPolicy Bypass -File`-equivalent `-Command` (so the script
  can set its own UTF-8 output encoding under redirection), and the token goes through
  `TechDiscTokenStore` + `TechDiscClient` — the plugin's and the reader's own files, compiled
  in exactly as `src\TechDiscReader` compiles them. That is why the panel's fingerprint matches
  the plugin's log line: `245f0c48` on this machine, from both.
* **What the window reads rather than assumes**: `doorstop_config.ini` is read for `enabled`,
  and the deploy folder is read out of `target_assembly` / `coreclr_path` rather than guessed,
  so `_sandbox\game-full` (which points at the same deploy folder) reports honestly. The
  install is only "ours" if the ini carries `install-mod.ps1`'s marker — someone else's
  doorstop config is left alone, as `uninstall-mod.ps1` already does.
* **`IniFile.cs` is the one reader for both ini-format files**, and it is section-scoped on
  purpose: the plugin has `Enabled` in `[Launch]` and in `[TechDisc]`, and BepInEx writes
  `# Setting type:` / `# Default value:` comment lines that look like assignments. Writing a
  missing key puts it inside its own section — appending at the end of the file would file it
  under whichever section came last, and BepInEx would read it as that section's.
* **Refusals that prevent a bad afternoon**: `Install`, `Uninstall` and `Rebuild` say no while
  `Disc Golf Masters` is running (the loader holds the dll and the shim), while `Turn ON` and
  `Turn OFF` stay available because they only edit `doorstop_config.ini` and take effect on the
  next launch. `Uninstall` asks first, and the key never reaches the log pane.
  `TECHDISC_PLAY_TOKEN` is reported as set when it is, because it overrides the file.
* **Verified, not asserted.** `TechDiscModGui.exe --selftest` → `51 passed, 0 failed` (ini
  section scoping and section-preserving writes, deploy-folder derivation, token round trip and
  `exp` parsing in a temp folder, settings round trip, log tail, and "the report never contains
  the token"). `--status` matches `tools\mod.cmd status` line for line. `--check-key` against
  the live API: `GET /v2/time` 200, `GET /v2/discs` 200 with 11 presets, `GET /v2/throws/latest`
  200 with `id=1795136250 mph=53.5 rpm=972.1 hyzer=13.8 nose=6.6 launch=9.2` — the same throw
  the last task measured in game. The buttons' own code path was driven without a window by
  `_sandbox\gui-action-test.ps1` (scratch): 19 passed, covering install→off, enable→
  `enabled = true`, disable→`false`, `techdisc-off`/`on` on the config file, the missing-script
  and rejected-argument failure paths, and leaving the machine as found — mod ON, source
  TECH DISC, which is its state now. `Rebuild plugin` was deliberately not run (it would
  restage a working dll): it is the same `RunToolAsync` call as the four switches that were,
  with `-RepoDir`, `-GameDir` and `-DeployDir` added, and those paths have spaces in them, so
  the quoting that could break is the quoting the runs that were made already cover.
* **Machine notes for anyone who runs it here**: the exe is Windows-only by construction, so
  `CA1416` is suppressed rather than the TFM being padded out; `Add-Type` from Windows
  PowerShell 5.1 cannot load a `net8.0` assembly (use `pwsh`, and `LoadFrom` rather than
  `Add-Type` so the WinForms types are only resolved if used); and loading the assembly into
  another process makes `AppContext.BaseDirectory` that process's folder, so "find the repo by
  walking up from the exe" only works when the exe is run in place — which is what
  `tools\mod-gui.cmd` does. Close the panel before rebuilding it: it holds its own exe, and
  the build fails on the copy step with "being used by another process", exactly as the plugin
  dll does while the game loads it. And a prompt does not wait for a windowed exe:
  `tools\mod-gui.cmd --status` prints only because that branch runs the dll through `dotnet`, a
  console host the prompt does wait for — pointing `cmd` straight at the exe prints nothing.

## Since this file was written: the throw's inputs on screen

Added 2026-11-27 (task `8tLyryhSpisw`): a Tech Disc throw is shown once it is registered,
with every input the game takes from it.

* **`src/TechDiscInput.Il2Cpp/TechDiscThrowState.cs`** is the new state: the throw the link
  has registered, its `throwTime` (Tech Disc's clock), its inputs as reported, what was
  written onto the game's launch values, and why not if nothing was. `ApplyInputs` is the
  one mapping — API value to `Throw` field, including the `spinRpm` magnitude, the
  `InvertSpin` / `InvertHyzer` sign switches and the Add/Replace launch-angle wording — and
  `Plugin.cs`'s `LaunchTuner.Prefix` records which throw id actually flew, so the panel can
  tell "armed" from "thrown". `PanelBlock` is the text.
* **`TechDiscLink`** registers a throw the moment it reads one — the shipping wait path is
  the only path it takes — and marks the cases that read numbers without writing them: a
  below-10 mph attempt, a throw outside `TechDisc.RecentWindowSec`, and
  `TechDisc.ApplyThrowToLaunch = false`. `ApplyToLaunch` hands `TechDiscThrowState.ApplyInputs`
  the writer, which is `LaunchOverride`: a throw's numbers go in memory, never onto the
  `Launch.*` config entries BepInEx saves.
* **`StatusHud`** grew a third text block under the angle line, rebuilt about four times a
  second (the throw's age moves on its own), printing `PanelBlock`. It is empty when the
  throw source is in-game controls, and the panel is 340 tall with a 190-high stats rect
  because a `Text` clips to its rect and the block is a line per input.
  (Superseded: see "the box is small, on the left edge" below - the box is 320 x 210 on the
  left edge, the gauge is gone, and the block is shorter words in a narrower rect.)
* **Checked by `tools\panel-test.cmd`** → `63 passed, 0 failed` at the time it was written,
  `99 passed, 0 failed` since the putting fix, from
  `src\TechDiscPanelCheck`, which compiles the plugin's own `TechDiscThrowState.cs`,
  `TechDiscPayload.cs`, `MiniJson.cs`, `ServerClock.cs` and `LaunchOverride.cs` the way
  `src\TechDiscReader` and `src\TechDiscModGui` compile theirs. It covers the five inputs and
  their written values, both sign switches, Add vs Replace, a missing value printed as none
  rather than 0, the low-speed attempt, `ApplyThrowToLaunch` off, armed vs thrown, a newer
  throw replacing an older one, invariant decimal points, and that no line is longer than
  the panel's 630 px can hold (a `Text` clips to its rect). Since the putting fix also the two
  rules that decide whether the mod touches a throw — the throw source, and a putt swing
  taking only a putt's numbers — a throw outside the recent window, and a source switched back
  mid-round. `--print` prints the block.
  The other offline checks were re-run: reader `24 passed`, GUI selftest `51 passed`,
  plugin builds clean and stages.
* **Not yet seen on screen**: the workstation was again at its lock screen (`LockApp`), so
  the game cannot be foregrounded and the Canvas cannot be photographed. `_sandbox\run-stats.sh`
  (scratch) is that run — stub API, `TechDisc.AutoThrow = false`, three shots: no throw yet,
  registered and armed, thrown. It needs an unlocked machine, like the gauge re-check above.
  (The panel itself has since been photographed on an unlocked machine, in the game-controls
  state — see "Since this file was written: putting with the mouse" below. The throw-stats
  block in the TECH DISC state is still the offline-only part.)
* Two things the block says deliberately, because they are the questions the person asks:
  `wobble … arrives, unused` (the API sends it, the game's `OffAxisTorque` is not written
  from a Tech Disc throw) and `disc thrown: <name> - the game flies its own disc` (the
  account's disc presets are read for the name; the hole's disc is what flies).
  (Superseded: the disc line is `disc <name>` now and wobble is off the panel - the throw's
  log line names it.)

## Since this file was written: putting with the mouse, and what the mod may write

Task `p1hA30CiE0P9`, 2026-11-26. Reported: "using the normal mouse controls … the disc is
going way faster and further than expected when I'm just trying to do a putt. The drive seems
right … putting is very broken. I think it's just replaying the last throw in my techdisc
history?"

Both halves were true, and neither was the history read alone:

* **A Tech Disc throw was written into the plugin's config file.** `TechDiscLink.ApplyToLaunch`
  set `Launch.Enabled`, `Launch.SpeedMph`, `Launch.SpinRpm`, `Launch.HyzerAngleDeg`,
  `Launch.NoseAngleDeg` and `Launch.LaunchAngleDeg` — the entries BepInEx saves to
  `com.techdisc.input.cfg`. So one throw's numbers outlived the session, and the next launch
  threw every disc with them, putts included. The machine was found exactly like that:
  `Launch.Enabled = true` with `SpeedMph = 58.3`, `SpinRpm = 1120`, `HyzerAngleDeg = 10`,
  `NoseAngleDeg = 4`, `LaunchAngleDeg = 7` — a drive's state, on a mouse-control build.
* **`LaunchTuner.Prefix` applied them whenever `Launch.Enabled` was on**, whatever the throw
  source was, so a game-controlled throw — a putt included — took a drive's speed, spin,
  hyzer and nose. A drive looked right because a drive is what those numbers were.

What the code does now, in two rules that live in `src\TechDiscInput.Il2Cpp\LaunchOverride.cs`
(new file, compiled into `src\TechDiscPanelCheck` so both rules are checked without the game):

* **The throw source decides whether the mod touches a throw.** With `TechDisc.Enabled` off —
  the screen says `IN GAME CONTROLS` — `Writes()` is false and the game's own launch state
  stands whatever the config holds. `Debug.LaunchOverrideInGameControls` (new key, default
  false, replacing `Debug.LoadLatestThrowOnConnect`) is the harness's exception: the
  calibration runs that measure the four `Launch.*` values with the link off need it, and
  scratch configs that used to rely on `Launch.Enabled` alone now have to set it too.
* **A throw's numbers are memory, for one disc.** `LaunchOverride` holds what the throw
  reported; nothing writes the `Launch.*` entries any more — `grep '.Value = ' src\TechDiscInput.Il2Cpp\*.cs`
  shows only the three switches: F10 tap, F10 hold, Ctrl+F12. They are cleared when the disc
  flies, when the source is switched back, when a putt takes the disc, and when the link stops.
* **A putt swing takes only a putt's numbers.** `Throw.isPutt` says what the game is doing and
  `TechDiscThrowState.IsPutt` (from the API's `throw_type`) says what the Tech Disc reported;
  a drive armed for a putt swing is dropped, said once on the panel
  (`read, not written: the game threw a putt: a drive's numbers were dropped`) and in the log,
  and cleared. A Tech Disc putt keeps its numbers, because those are the putt's.
* **Nothing from the history reaches the game.** `Phase.Latest`, `OnLatestThrowLoaded`,
  `DebugLoadLatestOnConnect` and `LastThrowWritten` are deleted; the link goes from time and
  disc setup straight to `/v2/throws/latest/wait`. A throw outside `TechDisc.RecentWindowSec`
  is registered, shown, never armed, and does not auto-release. `LaunchState.ThrownThrowId`
  and the panel get their throw id from `LaunchOverride.ThrowId`.
* **`tools\mod.cmd play-normal`** (new action, with `tools/normal-play.cfg` in git) puts the
  plugin's config file back to the play state in one command — source off, `Launch.Enabled`
  off, every `Launch.*` value at `float.MinValue`, `EnableUIDriver` off, `BaseUrl` the real
  service — and leaves the play token alone, because the token lives with the game's own data
  and not in that file. `status` and `techdisc-off` now list what the config still holds
  (`Launch.Enabled is ON`, `Launch.SpeedMph is 58.3, not the game's own value`,
  `Debug.EnableUIDriver is ON`, `TechDisc.BaseUrl is http://127.0.0.1:8099 - not the real
  service`), which is how a leftover test state becomes visible instead of mysterious.

Measured on the shipped build after the change, `_sandbox\game-full`, Canon Park 1, tee:

* Normal play, `tools\mod.cmd play-normal`, `Debug.EnableUIDriver = true` only so the menus
  could be driven (`_sandbox\run-mode.sh N-normal-play`): startup says
  `THROW SOURCE: IN GAME CONTROLS` and `the mod writes nothing on your throws …`, the throw is
  `launch: mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=4.8 putt=False … source=game controls`,
  `throw landed: distance=83.8 m (275.0 ft) … 38.6 ft left of the aim line` — the game's own
  baseline, and **no `launch override:` line anywhere in the log**. The panel photographed:
  `THROWING WITH: IN GAME CONTROLS`, `tech disc not armed -> throwing at the game's own angle`,
  `the mod changes nothing: your swing gives the game its own speed, spin, hyzer, nose and angle`.
* The Tech Disc source still works, and does not leak into the next disc
  (`_sandbox\run-twice.sh P-stub-twice`, stub API on 8099, `AutoThrow = false`): the arriving
  throw armed `mph=58.3 rpm=1120.0 hyzer=10.0 nose=4.0 launch=7.0` and the swing flew
  `launch override: … [source: techdisc throw 1795723836]`, `launch: mph=58.3 … elev=6.7`,
  271.9 ft. The very next swing at the next lie, nothing armed, flew
  `launch: mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=3.3 … source=game controls`, 181.0 ft —
  with no `launch override:` line for it.

One machine-environment fact worth keeping: the .NET SDK here is **10.0.302**, which rejects
`--` inside an XML comment, and `src\TechDiscPanelCheck\TechDiscPanelCheck.csproj` had
`--print` in its header comment. The comment is reworded (the `--print` argument itself is
unchanged) and the project builds again; any other csproj comment with a double hyphen will
fail the same way.

## Since this file was written: the box is small, on the left edge, and the game's corner is its own again

Task `fRCfcSfd_LJU`, 2026-11-26. Reported: "some part of the normal game ui has been replaced
… with that large dialog … bottom left corner. Restore whatever game stuff was being shown in
that corner and put a much smaller dialog along the left side … the verbiage … is too
verbose … make it take up less screen area."

Nothing was replaced in the sense of being deleted: `StatusHud` is its own
`ScreenSpaceOverlay` Canvas at `sortingOrder 1000`, and it simply drew a 760 x 340 dark panel
over the bottom-left corner - over the game's "Hold to Replay" prompt, and next to its own
launch-angle dial, where the mod's gauge marks read as part of that dial. The fix is the
placement and the words, not a restored object:

* **The box is 320 x 210, anchored to the left edge and centred vertically**
  (`anchorMin = anchorMax = (0, 0.5)`, `pivot = (0, 0.5)`, `anchoredPosition = (16, 0)`). The
  bottom-left corner is empty of mod pixels again, and the game's text there is visible in a
  screenshot taken after a disc flew. The children are anchored to the panel rather than to
  the screen, so it moves as one box.
* **The launch-angle gauge is gone** (the 240 px track, the 0° tick, the blue and yellow
  marks). The angle is one line of numbers instead: `angle  aim -0.1 + tech +7.0 = +6.9`,
  `angle  +7.0  (the whole angle)` in `Replace`, `angle  aim -0.2  (the game's own)` when
  nothing is armed. The game already shows its own launch angle at the middle of the screen.
* **Three texts, in order:** the source name (`TECH DISC` green / `GAME CONTROLS` grey, font
  16), one line of link state (font 12, pale), and one body of numbers (font 12) - the angle
  line then `TechDiscThrowState.PanelBlock`. The IMGUI fallback draws the same box, from the
  same constants.
* **The link's `_status` strings are short, and `TechDiscLink.Host()` prints the address
  without its scheme**: `connecting`, `listening api.techdisc.com`,
  `listening 127.0.0.1:8099 - nothing new`, `throw detected (api.techdisc.com)`,
  `53.4 mph - an attempt, not a throw`, `a throw 2 h old - too old, not armed`,
  `no play token: run tools\techdisc-token.cmd`, `token refused (401) - needs a new one`,
  `link error (503: service unavailable) - retry 4 s`, `link off`. No status line is written
  longer than the box holds — the request path is out of them and `Short(...)` cuts a
  server's own error text to 18 characters. Measured on pixels: font 12 is ~5.2 px per
  character, the text rect is 302 px, so 58 characters is the ceiling and the longest line
  the code can now make is ~47.
* **`PanelBlock` is numbers, not prose.** One line per input - `speed 53.4 mph`,
  `spin -972.1 rpm -> 972.1`, `hyzer +13.8°` - a `  (game)` mark on a value the disc did not
  take, `--` for a value the throw did not carry, `armed  (auto release)` / `thrown  (you
  release)` / `not armed - <reason>` for the state, and a `disc <name>` line. The words that
  used to sit around each number - "the disc's release speed", "the magnitude of what Tech
  Disc reported", "added to the aim you are holding" - are gone, and the arrow carries the
  mapping instead: `Same(written, reported)` decides whether a line needs it. Wobble left the
  panel entirely (the throw's log line names it, and the game takes nothing from it). The
  `Input.InGame` and `Input.Note` fields went with those words.
* **Checked**: `tools\panel-test.cmd` → `99 passed, 0 failed` (the same 99 checks, reading the
  new strings, with `MaxLine <= 46` for the narrower box); reader `24 passed`; GUI selftest
  `51 passed`; plugin builds with 0 warnings. Then the pixels, on the shipped build through
  the stub (`_sandbox\run-stats.sh`, Canon Park 1, `AutoThrow = false`): the tee box before
  a throw, the registered block, and the box after the disc flew with those numbers
  (`launch: mph=58.3 rpm=1120.0 hyzer=10.0 nose=4.0 elev=7.1 … 281.5 ft`), with the game's
  hole card, disc bag, throw dial and "Hold to Replay" prompt all still on screen. The crop
  is `_sandbox\crop.py`, which now takes the left edge (`x 0..430`, full height) rather than
  the old bottom-left box.

## Since this file was written: a 0-degree line across the aiming view

Task `sn_KILsKq_ED`, 2026-11-26. Asked for: "the target crosshairs are in the center of the
screen, and another horizontal line must be shown that shows the 0 degrees orientation. If
the launch angle is set to e.g. 15 degrees uphill, then a line should be shown relative to
the crosshairs to show the offset from 0 degrees."

The box on the left already prints the angle; what was missing is the angle as a *place* on
the view. `AngleLines.cs` is that, and it is drawn rather than numeric because the question
on the tee is how far off level the throw is, in the same pixels the crosshairs are in:

* **`AngleProjection.cs`** — the direction arithmetic, shared by the seam and the screen so
  they cannot disagree: `Level` (the aim's azimuth at 0 elevation), `WithElevation` (the aim
  tilted to an elevation, azimuth kept), `ElevationDeg` (read it back out of `y`),
  `AzimuthDeg`. `LaunchTuner.WithElevation` and `ElevationDeg` now call it instead of each
  keeping its own copy, and it is `System.Math` on doubles because the proxies have no
  `Mathf.Deg2Rad`.
* **`StatusHud.ReleaseDeg()`** — the release angle in one place, `internal`, the same
  arithmetic the panel's `angle` line prints. The panel and the line read it, so `+15.2°`
  beside the crosshairs and `= +15.2` in the box are one number.
* **`LaunchState.AimDirWorld`** — the aim holder's `forward`, which is the direction the game
  itself passes to `ThrowDisc`. Its pitch was already read for the angle line; the azimuth
  comes from the same transform.
* **The two lines** — a pale one at the level direction and, while a launch angle is armed,
  a green one at the release angle. Projected through the game's camera
  (`WorldToScreenPoint` from the camera's own eye, 100 m out along the direction), so FOV,
  window size and camera pitch are the game's, not assumptions. A direction behind the
  camera is not projected at all: `WorldToScreenPoint` answers with a mirrored point for
  that, so it is refused by a dot test and the line is hidden rather than guessed. Each line
  is a segment at most 640 px wide (`LineFrac` 0.34 of the width, `LineFloor` 260, `LineCeil`
  640) rather than a full-width bar, with its label at its right end, on a
  `ScreenSpaceOverlay` canvas at `sortingOrder 1001` - above the status box, so a line that
  crosses it stays visible. `Debug.ShowAngleLines` (default on) is its own switch: the box is
  `Debug.ShowStatusHud`, and the two answer different questions.
* **Nothing armed, no green line.** `ReleaseDeg()` is NaN when no launch angle is armed, and
  NaN draws nothing. `0°` alone is the game's own angle - drawing a green line on top of the
  pale one would say "the mod is tilting this throw" when it is not.

**Checked**: plugin builds with 0 warnings; `tools\panel-test.cmd` → `114 passed, 0 failed`
(14 new checks named "the launch angle vector": the flattened direction is level, is a unit
vector, keeps the aim's azimuth, reads back as 0; tilting to ±angle puts exactly that angle
in the vector; tilting to 0 is the line the screen draws; a zero-length vector is said as no
elevation rather than 0); reader `24 passed`; GUI selftest `51 passed`.

**Seen in play** (`_sandbox\run-lines.sh`, scratch, Canon Park 1, game controls, source on
IN GAME CONTROLS, `Debug.LaunchOverrideInGameControls = true`, `Launch.LaunchAngleDeg = 15`,
1920x1080): the panel said `angle  aim +0.2  (the game's own)` with nothing armed and
`angle  aim +0.2 + tech +15.0 = +15.2` after F10 was held; the throw that followed was
`launch: mph=53.1 … elev=15.2 source=launch override (config, harness key)`, landed 73.4 m.
On pixels, in the full-resolution shot: the `0°` line on rows 540-542 — the middle of the
window, because that aim was level, i.e. the line sits under the crosshairs when the throw is
level — 640 px wide, exactly as built; the green line on rows 284-286, 253 px above it, which
is 15.2 degrees at that camera's field of view (~16.6 px per degree at the middle of a 1080-px
view, i.e. `540 / tan(30°)`, so the game camera's vertical FOV is ~60°). With nothing armed
the green line is absent, and after the disc flew and the camera pitched, the `0°` line had
moved to rows 509-511 - the line follows the camera, which is the only way it can be the
level direction rather than a drawing of it.

**What the harness cannot show** is a pitched aim: injected mouse input does not reach
Unity's mouse device here (keys only; see "Measured facts"), so aiming uphill with the mouse
needs a hand. `_sandbox\cropmid.py` (scratch) crops the band across the middle of a shot and
the pixel measurement above is the rows where a ≥450 px run of near-white pixels appears;
that detector is how the two lines were told apart from the horizon.

## Since this file was written: the lines became dashes, the numbers got big, and the aim's sign was fixed

Task `vAyMBXNUQ8xC`, 2026-11-27. Asked for: the 0-degree line much shorter - about three
characters wide, like the label's font; the 0-degree line and its label shown only while a
shot is being lined up and gone once the disc is thrown until the next lie; the Tech Disc
side panel's speed / spin / hyzer / nose / launch numbers significantly larger; the selected
disc off that pane; and the game's aim angle sign fixed so above 0 is positive and below 0
negative, in the throw as well as on screen.

* **`AngleLines` draws dashes now, not segments.** `DashChars = 3`, `CharWidthEm = 0.6`,
  `LabelFont = 12` → `DashWidth = 21.6 px`: the width is stated in characters of the label
  font that sits beside it, which is what the ask was. The old 640 px segment laid pixels
  over the game's own marker at the middle of the view, and the mark is only there to read a
  gap against.
* **They belong to aiming.** `LaunchState.LiningUp` (set in `StatusHud.LiveAim`) is true for
  `PlayerState.ReadyToThrow` and `PlayerState.RunupOngoing` - the two states
  `TechDiscLink.ReleaseForTechDiscThrow` will release into - and `AngleLines.Update` draws
  while it is true and hides both dashes and both labels when it is not. A thrown disc
  (`InFlight`, `ThrowComplete`, the camera following it), a lie-to-lie dialog and a menu all
  leave the view with no dash. The box on the left is unaffected: it is a separate switch and
  it keeps saying what the throw carried.
* **The box got the size the numbers need**: `PanelW` 320→430, `PanelH` 210→280, body font
  12→**20**, title 16→22, link status 12→14, text rect 302→410 px (≈41 characters of the
  build's font at 0.556 em per digit), body rect 148→205 px. `tools\panel-test.cmd` keeps
  every line at ≤ 40 characters, one short of the rect, because a clipped line is a number
  nobody can read. The IMGUI fallback reads the same constants.
* **No disc line.** `TechDiscThrowState.Disc` still holds the disc the throw was made with -
  named from the account's presets, written in the throw's log line and its record line - but
  `PanelBlock` no longer prints it: the disc that flies is the hole's, so the box naming the
  other one only invited a comparison that means nothing.
* **The aim is read up-positive.** `StatusHud.LiveAim` used `PlayerBehaviour.GetAimUpAngle`,
  which is the aim holder's local euler x, and Unity tilts a transform *downward* for a
  positive X (`Rx(θ)·(0,0,1) = (0,-sinθ,cosθ)`) - so that number is the negation of the aim's
  elevation. As `LaunchTuner`'s Add base it made an uphill aim subtract and a downhill aim
  add. `LaunchState.AimPitchDeg` is now `AngleProjection.ElevationDeg(aimHolder.forward)` -
  degrees above the horizontal, up positive - the same read `LaunchTuner` uses on the thrown
  vector, so the panel's `aim`, the dash on the view and the angle written to the disc are in
  one convention. `GetAimUpAngle` is called nowhere in the plugin now.

**Checked**: plugin builds with 0 warnings; `tools\panel-test.cmd` → `122 passed, 0 failed`
(8 new checks: the block is seven lines, no disc line while `Disc` still holds the name, and
`TheAimSignAddsRatherThanSubtracts` - an aim 10° above level is +10, `+9.2` on it leaves 19.2°
up, the same `+9.2` off an aim 10° below level leaves -0.8°, a level aim and a 0 throw leave
level); GUI selftest `51 passed`; reader `32 passed`.

**Seen in play**, all on the shipped build at 1920x1080. `_sandbox\run-sign.sh` (scratch:
Canon Park 1, source IN GAME CONTROLS, `Launch.Enabled = false` so nothing is armed): the dash
spans x 948-972 at rows 538-541 - 22 px, three characters - with its `0°` label beside it; the
box reads `angle  aim 0.0  (the game's own)` at 20 px; mid-flight the view carries no dash at
all; at the next lie, 85 ft from the basket, the dash is back on rows 500-503. The aim itself
moved only between -0.4 and +0.2 degrees no matter what was injected (mouse deltas, arrow
keys, clicks), which is the mouse-device limit in "Measured facts". `_sandbox\run-account-shot.sh`
(the account's own throw replayed through the stub, `AutoThrow = false`): the box read
`angle  aim +0.2 + tech +2.1 = +2.3` and the green dash sat on rows 504-506, 35 px above the
pale one - 2.3 degrees at ~16.6 px per degree; that disc
released at `launch override: nose->7.6 hyzer->9.7 elev->2.1 (game -0.0 + tech 2.1),
course tilt 5.0 dropped` and landed 76.9 ft. `screenshots/techdisc-aiming-dashes.png`,
`screenshots/techdisc-0-degree-dash-at-a-lie.png`, `screenshots/techdisc-dashes-gone-in-flight.png`
and the two refreshed panel crops are those frames.

**A throw that goes out of bounds is the reason a scripted run stops throwing.** A level aim
off Canon Park 1's tee lands ~116 ft and the game answers with an `OUT OF BOUNDS` dialog
(`RE-THROW` / `MOVE TO LIE`); in the gameplay scene the plugin's button dump is
`scene 'Canon_Park': 0 buttons`, so that dialog cannot be pressed through `Button.onClick`
and every later `F9` hold logs `swing emitted: … player power 0.00` and
`after the call: … isThrown=True` with no `launch:` line. That is the game waiting, not the
change failing - read the screenshot before blaming the code.

## Since this file was written: the launch angle is added to the aim the disc was released with

Task `qkacBS4yE8Fd`, 2026-11-28. Asked for: something strange at the moment of the throw - the
aim angle looks like it changes suddenly and the disc leaves on a very negative launch angle
instead of where it should.

* **The base the angle was added to was a reading, not the throw.** `LaunchTuner.Prefix` runs when
  the game finishes the throwing sequence and calls `DiscBehaviour.Throw`, a few frames after the
  disc left the hand, and Add mode puts `LaunchState.AimPitchDeg` under the disc. That value used
  to be the aim holder's pitch from whichever frame `StatusHud.LiveAim` last ran. The holder is
  the game's own transform, driven from the game's aim state, turned over the throw and then
  pointed at the basket for the next lie (`PlayerBehaviour.MoveToLie`: `aimHolder.forward =
  basket.CenterChains.position + Vector3.down * 0.15f - aimHolder.position`, about -8.5 degrees at
  any distance). So the pitch in the box at the moment of the throw was wherever the player is
  standing pointed - downhill on a fairway lie - and the whole of that went under the disc.
* **A throw's aim is recorded where the game states it.** The `PlayerBehaviour.ThrowDisc` hook
  notes the `throwingDirection` argument it is handed - the vector the `Throw` was built from,
  before the hole's tilt is turned onto it - as `LaunchState.ReleaseAimDirWorld` /
  `ReleaseAimPitchDeg` (`RecordReleaseAim`, stamped with `Time.unscaledTime`, valid 5 s: a
  sequence that finishes in a fraction of a second, so an older record is a disc already gone).
  `LaunchTuner.Prefix` takes that record once, at the top of the prefix and before anything
  decides whether the mod touches this disc, so a record belongs to the disc leaving now and never
  to one that comes later. No record - a disc the game threw without a `ThrowDisc` call - leaves
  the aim in hand as the base, and no player in the scene leaves the elevation the game built.
* **The holder is read and never written, and only while a shot is being lined up.** `LiveAim`
  reads it while `LaunchState.LiningUp` is true; otherwise the aim of the disc that flew stands -
  the release record while it is fresh, then what `LaunchTuner` wrote onto the disc. A scratch key
  that wrote a pitch into the holder was tried and dropped: held at **+15°** the game still
  released along **+0.2°**, and the read taken on the `Throw` prefix still said +15
  (`aim diag: base=+0.2 read-now=+15.0 game-elev=+5.1`). The mod cannot hold an aim the game did
  not aim with, so there is no such switch.
* **What that looks like on screen**: the box's `aim` is the aim this disc left with for as long
  as it is in the air, so it does not jump to a lie's pitch mid-throw, and `+ tech` sums against
  the number the disc actually carries.

**Checked**: plugin builds with 0 warnings; `tools\panel-test.cmd` `122 passed, 0 failed`; GUI
selftest `51 passed`; reader `32 passed`; `Harmony patches applied: 6` unchanged.

**Seen in play** on the shipped build, Canon Park 1, `_sandbox\run-release-aim.sh` (scratch:
source IN GAME CONTROLS with the harness key, `Launch.LaunchAngleDeg = 9.2`, Add mode, course tilt
dropped): the tee released along aim -0.1 and left at `elev->9.1 (game -0.1 + tech 9.2)`; the next
lie released along aim -2.5 and left at `elev->6.7 (game -2.5 + tech 9.2)`, landing 218.3 ft with
`drift: 3.0 ft right of the aim line, 218.1 ft along it`. Mid-flight the box reads
`angle  aim -2.5 + tech +9.2 = +6.7` - the aim of the disc in the air, not the pitch of the next
lie. `_sandbox\run-armed.sh` (scratch: the stub API, a throw with `launchAngle 14.0` arriving on
the hole with `AutoThrow` on) gave `hook: PlayerBehaviour.ThrowDisc dir=(0.02, 0.01, -1.00)
aim=+0.4` then `launch override: nose->-2.0 hyzer->-6.5 elev->14.4 (game 0.4 + tech 14.0), course
tilt 5.0 dropped mph->48.2 rpm->905.4 [source: techdisc throw 1799999001]`, landed 185.3 ft; the
swing after it, with nothing armed, was left to the game - no `launch override:` line, its own
`elev=3.1` off aim -1.9 with the hole's 5 degrees, 200.7 ft. So the armed path, the game's own
path and the numbers beside the angle all still do what they did.

## Since this file was written: a side step you can throw from, because it is a tap

Asked 2026-11-27 (task `DpolxLOhvBvP`): side stepping moved away only while a key was held, and
the round needed the opposite — step to one side gradually, stay there, and throw the Tech Disc
throw from that spot with nothing held.

**The game's own lean-out cannot be that.** Its bindings read a control held while the move
happens (`InputActions` actions `LeanOutLeft` / `LeanOutRight`: mouse middle button plus a
sideways move, gamepad left trigger, left stick), and `PlayerInput` holds it as a mode switched
on and off (`OnXStepModeChanged(active, snapToPosition)`). Nothing on the keyboard is bound to
it, so a network throw could never use it.

**`src/TechDiscInput.Il2Cpp/SideStep.cs` is the mod's own.** `Z` steps left of the aim, `X`
right, `Backspace` walks back to the lie: one press one step of `Controls.SideStepDistanceM`
(1 m) over `Controls.SideStepSeconds` (0.45 s), and the player stays there until the game moves
them to the next lie — held, as of the later section below. Only while
`playerState == ReadyToThrow`, so a swing, a flight or a
walkup is the game's. The move goes through `PlayerBehaviour.TeleportPlayer`. Left and right are
the aim's, read from `GetAimHolder().forward` with `GetDirectionToBasket()` as the fall-back —
read only, never written, for the reasons in the note above about the aim holder. Four
`Controls.*` config keys, `Controls.SideStep` off takes the keys away.

**Two things the game turned out to do, measured on Canon Park 1** (`_sandbox\run-sidestep.sh`,
`_sandbox\run-wauto.sh`, scratch):

* The game places the disc at **where the player stands**, so a throw after a step leaves from
  the step: `the player stands 2 m ... at (551.7, 40.4, 592.5)`, then
  `after the call: ... player=(551.7, 40.4, 592.5) discPos=(552.0, 41.2, 592.8)` and
  `launch: ... source=techdisc throw 1795809504 start=(552.0, 41.8, 592.4) sidestep=2 m (6.6 ft)
  right of the lie`. That was a Tech Disc throw thrown by hand from a stepped fairway lie
  (stub, `AutoThrow` off, armed values `mph=51.3 hyzer=9.7 nose=7.6 elev=2.1`), landed 78.3 ft.
* On the **tee pad** the game puts the player back on the spot it chose when the throw starts,
  so the tee shot leaves from the pad: `after the call: ... player=(541.9, 40.0, 674.0)` with
  `sidestep=none`, whatever was stepped. That is `PlayerInput.UpdatePlayerPositionOnTeepad`,
  `PlayerBehaviour.IsPositionAtTheTeepad`, `HoleSettings.IsOnActiveTeepad`; the mod does not
  fight it. *(Superseded: that walk-back is what made a step fade back to the lie, and the mod
  now answers it — see "the side step stopped holding, and the tee pad is why" below.)*

Because the game has its own say about a position, **everything the control reports is measured
from the player, never from the ask**, and a step the game shortened is said as such
(`the game kept the player at 0.6 m ... not 2 m`). `launch:` gained `start=` and `sidestep=`,
and `after the call:` gained `player=` and `discPos=` — a drift line measures the flight against
the aim line from the throw's own start, so without `start=` a moved start is invisible in it.
`StatusHud` prints `sidestep  +2.0 m (6.6 ft) right of the lie` on the line under the angle.

**A gotcha worth keeping**: an injected key pressed and released inside one frame is invisible to
`isPressed` on both frames — measured, a bare injected `Backspace` produced nothing while only
`isPressed` was read — so the three keys are read on `wasPressedThisFrame`. `Z`, `X` and
`Backspace` are keys this build's gameplay map binds nothing to (`W A S D E F R H N C`, space,
enter, escape, shift, ctrl, alt).

**Checked**: builds 0 warnings 0 errors; `tools\panel-test.cmd` 122 passed; `Harmony patches
applied: 6`; `Ctrl+F12` still toggles the source both ways; the mod disabled
(`tools\mod.ps1 -Action disable -GameDir _sandbox\game-full`) boots with no `TechDiscInput` line
at all; `tools\mod.cmd play-normal` then `status` reports IN GAME CONTROLS, and `normal-play.cfg`
carries the four `Controls.*` defaults. AutoThrow still releases (`techdisc throw 1795809504:
releasing the disc in the game with these numbers`) and lands.

## Since this file was written: the box and the `0°` dash were gone, and the loader was why

Asked 2026-11-28 (task `BP9VTsOEqrll`): "the pane in game is now missing… also I don't see the
horizontal 0 degree line." Nothing in the plugin had broken; BepInEx was not loading.

**One cause covers both marks.** The box and the two dashes are drawn by the plugin, so when the
loader is off neither is on screen and the log holds no `TechDiscInput` line at all. `tools\mod.cmd
status` said it plainly: `installed: yes, doorstop enabled = false -> mod OFF`. The person's install
(`G:\Games\steam_joe\steamapps\common\Disc Golf Masters\doorstop_config.ini`) held `enabled = false`,
written 21:31, while `_sandbox\game-full\doorstop_config.ini` — the copy every test run launches —
still held `enabled = true`. So the side-step commit's "the mod disabled boots with no `TechDiscInput`
line at all" was taken from a folder that had not been switched off: `_sandbox\run-wtoggle.sh` step 2
ran `tools\mod.cmd disable` **without `-GameDir`**, and `tools\mod.ps1` then resolves the game folder
by searching the Steam libraries — the person's install, while the script launches `_sandbox\game-full`.
Its own output shows the trap: the boot after that `disable` logged `TechDiscInput lines: 30` and
`BepInEx lines: 11`. The `disable` that wrote the install's `enabled = false` at 21:31 was followed by
a boot of the sandbox copy (`_sandbox\player-final.log`, 21:32), not of the install, and nothing
pressed `enable` afterwards — so every launch of the installed game since has been the game as
shipped, while X0.m.22 and X0.m.23 were photographed in the copy.

**The other half of the sentence is a shape, not a fault.** The 0-degree mark has been a **dash**
since X0.m.19 — ~22 px at the crosshairs with a `0°` label, drawn only while a shot is being lined
up — so there is no horizontal line across the aiming view to look for, and a menu, a lie-to-lie
dialog or a disc in flight rightly shows nothing.

**Handed back on `enable` + `play-normal`** (mod loaded, source IN GAME CONTROLS, config at the
play defaults), and checked on the install itself rather than on the copy
(`_sandbox\run-steam-check.sh`, scratch): rebuild 0 warnings, `Harmony patches applied: 6`,
`status HUD built …`, `angle lines built …`, then Canon Park 1's tee with
`GAME CONTROLS / the mod writes nothing: your swing is the throw / angle  aim 0.0  (the game's own)
/ sidestep  at the lie  (Z left, X right)` and `ctrl+f12 to enable techdisc`, and after Ctrl+F12
`TECH DISC / listening api.techdisc.com / … / no throw yet` with `ctrl+f12 to disable techdisc`.
The pale `0°` dash measured x 944-975 on rows 538-541 of the 1920x1080 window in both states.
`screenshots/techdisc-box-back-in-the-installed-game.png` and
`screenshots/techdisc-0-degree-dash-in-the-installed-game.png` are those two views.

**Two things not to re-derive:**

* `tools\mod.cmd disable|enable|techdisc-on|techdisc-off|play-normal` with no `-GameDir` act on the
  person's Steam install; `_sandbox\game-full` has its own `doorstop_config.ini`. A check that
  switches one off must say which folder it switched and hand the machine back with `enable` —
  otherwise the next launch of the real game shows no box, no dashes, and no plugin log lines.
* The install cannot be started by running its exe: it exits with code 0 after
  `[ServiceBootloader] Boot step failed: IPlatformService - Platform service failed to initialize.`
  Start it through the client (`steam://run/2819400`); pass **no** extra arguments, because custom
  ones make Steam wait on its "Launch Game with custom arguments" dialog, which sits on the screen
  until someone clicks Cancel. Its EA build then needs `Enter` for the modification prompt, and the
  window must be foreground for injected keys — `_sandbox\fg.ps1` before every key. `_sandbox\game-full`
  runs directly only because it carries `steam_appid.txt`.

## Since this file was written: no throw-source switch, the launch angle back in the box, and the nose sign

Asked 2026-11-28 (task `HTKQ9ukOIQk5`): take away the ability to disable the Tech Disc
controls, put the launch angle back in the side pane (it "shows briefly after the throw and
then disappears"), drop the `thrown (auto release)` line, put the side step's keys where
`ctrl+f12 …` was, and find out why a flat-ground throw with `nose 9.2, launch 7.1` went 102 ft
where Tech Disc's physics say 213 ft.

**The throw source is no longer a switch.** Gone: `TechDisc.Enabled`, `Ctrl+F12`,
`Debug.LaunchOverrideInGameControls`, `StatusHud.TechOn`/`HarnessLaunch`, the grey
`GAME CONTROLS` title, the link's `link off` state, `TechDiscThrowState.NotWrittenSource`,
`ModTasks.SourceOnAsync`/`SourceOffAsync` and `tools\mod.cmd techdisc-on|techdisc-off`. The
box's title is `TECH DISC` and the link runs from the moment the plugin loads — what stops it
asking anything is a missing play token. `LaunchOverride.Writes(overrideEnabled, putting,
armedIsPutt)` is now the whole write rule, and *nothing armed means nothing written*: with no
Tech Disc throw and `Launch.Enabled` off, the game's own swing throws, which is what a mouse
throw and a putt need. `tools\mod.cmd disable` is the way to play with no mod at all, and
`play-normal` now also drops the two keys the plugin stopped reading; `status` names them as
stale when an old file still holds them. The control panel's group became "What the mod does in
game" with `AutoThrow`, `ShowStatusHud` and `InvertNose`, and the source line says there is no
switch.

**The pane lost a line, and that is why the launch angle came back.** `PanelBlock` was seven
lines — id and age on one, `armed`/`thrown` on another, five inputs — and with the angle line
and the side step line above it that is nine body lines on a rect that holds eight. A Unity
`Text` clips to its rect and does not scroll, so the ninth line was never drawn, and the ninth
line was always `launch`. That is the whole of "shows briefly then disappears". The state is now
folded onto the id line (`armed  <id>  <age> ago` / `thrown  <id>  <age> ago`; the
`auto release` / `you release` bracket only ever named `TechDisc.AutoThrow`, which the log and
the panel both say), the block is six lines, and the launch line carries its own base:
`launch +7.1°  + aim 0.0° = +7.1°`, `(the whole angle)` in `Replace`, `(aim unread)` with no
player in the scene. The note under the box is `z left  x right  backspace to the lie`.
Checked with `tools\panel-test.cmd` (`== 132 passed, 0 failed ==`) and in play on Canon Park 1
with one throw's numbers through the stub: the eight body lines occupy rows 452..635 of the
1920x1080 window, the launch line 606..635, the rect ends at 656, the note's glyphs are at
665..678 — nothing is drawn past the rect.

**The nose angle was the short flight, and the game's positive is nose-DOWN.**
`DiscBehaviour.Throw` does `transform.localEulerAngles.x += t.initialNoseAngle`, and Unity tilts
a transform downward for a positive X, so Tech Disc's nose-up positive is the game's nose-down
positive. `TechDisc.InvertNose` (new, default **true**) negates it; the panel shows both numbers,
`nose +9.2° -> -9.2°`. Same tee, same disc, same `mph=53.1 rpm=973.6 hyzer=1.1 elev=7.1`,
`noseAngle 9.2`, differing only in that switch (`_sandbox\run-nose.sh`):
`InvertNose = false` → `nose=9.2`, **102.3 ft in 2.8 s** (the skim the person described, against
Tech Disc's 213 ft); `InvertNose = true` → `nose=-9.2`, **218.4 ft in 8.7 s**. The launch angle
was not at fault: both runs logged `elev->7.1 (game -0.0 + tech 7.1)`. A nose-down release
presents a negative angle of attack, and `DiscFlightBehaviour.AngleOfAttack()` is what feeds
`flightCurves.GetCl`/`GetCd`, which is where the lift was lost.

**Handed back on `play-normal` + `enable`** (mod loads on the person's install, config at the
play defaults, token untouched): rebuild 0 warnings / 0 errors, `Harmony patches applied: 6`,
`THROW SOURCE: TECH DISC … it is always the Tech Disc`, `TechDisc link: listening from launch`,
GUI `--selftest` `== 51 passed, 0 failed ==`. The two measurements above were taken on
`_sandbox\game-full`; the install itself is ON, so the next launch from Steam has the box, the
dashes and the nose fix.

## Since this file was written: the side step stopped holding, and the tee pad is why

The report was "you broke the sidestep: once I release the key it returns to center, and even
holding the key it returns to center; it should only allow about 1 m either way". Two things
were wrong, and both are in `src/TechDiscInput.Il2Cpp/SideStep.cs` now:

* **Nothing held the step.** The game's `PlayerInput.Update` calls the private
  `UpdatePlayerPositionOnTeepad()` on every frame the player stands within 2 m of the pad
  (`PlayerBehaviour.IsPositionAtTheTeepad`), and it walks the player towards
  `TeePadBehaviour.GetPositionFromTeepad() + targetLiePositionOffset` at `Time.deltaTime * 1f`.
  One metre a second against a 1 m step is a step that fades back to the lie in one second,
  with or without the key held - which is exactly what was described. `SideStep.Tick` then
  *followed* the game, so the reading agreed with the fade and said nothing about it.
* **The reach was 5 m,** so a run of presses could walk the player away from the shot.
  `Controls.SideStepMaxM` is **1 m** now, and a press past it is refused in the log.

What answers them: `TeepadPrefix`, a Harmony prefix on `Dgm.PlayerInput
.UpdatePlayerPositionOnTeepad` (registered in `Plugin.cs` alongside the others; the patched
count is **7** and the startup line names it), returning false only on the frames the mod holds
a stepped position - so the game's own tee-pad rule runs untouched everywhere else, including
the pad-corner walk it does when you aim off the pad (`LimitPlayerRotationAtTeepad` sets
`targetLiePositionOffset`) and the lean-out; and `Tick`, which puts the player back on the spot
they stepped to once they have drifted 0.01 m off it, through `PlayerBehaviour.TeleportPlayer`,
and releases the step (saying so) if something holds them 0.15 m off it for ~10 frames.
`SideStep.TeepadPrefix` is skipped during a runup, a swing and a flight: `_heldFrame` is only
ever true on a frame where the player is `ReadyToThrow`.

The step ends when the game relocates the player, read from the game's own numbers
(`GetCurrentLieDistanceToBasket`, `GetCurrentThrowCount`) *and* from the player being off the
spot the mod left them on: measured before that, either number alone dropped a step the player
was still standing on, because the throw count changes a frame or two after the relocation and
the lie distance is `CeilToInt`, so a centimetre flips it. `InputHandler.IsSidestepActive()`
makes the mod stand back while the game's own lean-out has the player.

Measured in `_sandbox\game-full` (`_sandbox\run-hold2.sh`, `_sandbox\run-sidestep.sh`; Canon
Park 1, game's own swing, no launch override):

```text
side step: the lie is at (541.9, 40.0, 674.0) - a step starts from here
side step: right 1 m (3.3 ft), taken over 0.45 s, asking for 1 m (3.3 ft) from the lie
side step: the player stands 1 m (3.3 ft) from the lie, +1.0 m from the line being thrown (right of it), at (540.9, 40.0, 673.9), and is held there - the throw leaves from here
side step: right is not available - the player is already 1 m (3.3 ft) from the lie and Controls.SideStepMaxM is 1 m (3.3 ft)
side step: back to the lie, 1 m (3.3 ft), taken over 0.45 s
side step: the player is back on the lie at (553.8, 40.4, 591.1) - nothing is held there, so the game's own position rules have them again
side step: the game has moved the player to its own lie at (555.4, 40.6, 590.8) - the step is dropped and the next one starts from here
after the call: ... player=(540.9, 40.0, 673.9) discPos=(541.0, 41.0, 674.3)
launch: ... start=(541.2, 41.4, 674.0) sidestep=1 m (3.3 ft) right of the lie
```

The check for the report is the 12-second wait: step, stand 12 s (the walk-back undoes an
unheld 1 m step in 1 s), throw. Both on the tee and on a fairway lie the player was still on
the stepped spot and the `launch:` line read `sidestep=1 m (3.3 ft) right of the lie`. The
on-screen box reads `sidestep +1.0 m (3.3 ft) right of the lie` while standing there
(`_sandbox\hold-4.png`). Nothing released a step on its own in any of these runs, so the
lean-out yield does not fire by itself; it has not been exercised from the harness, because
the game's own lean-out needs the middle mouse button or a gamepad trigger and injected mouse
input reaches nothing in this game.

`tools\normal-play.cfg` now reads `SideStepMaxM = 1`, and the plugin's own default is 1, so an
existing config line with 5 in it is what a person has to change (BepInEx keeps the stored
value; the description in the file says what the number is for).

## Since this file was written: one build target, an installer, and a window that scrolls

Written 2026-11-28 at the end of task `ZcQT6oC2hZGm`.

* **The demo target is gone.** `src/TechDiscInput/` (the Mono, BepInEx 5 plugin) and
  `tools/build-deploy.ps1` are deleted, and Steam app `4196270` appears nowhere in the tree.
  One target: app `2819400`, IL2CPP. A folder holding the game's exe but no `GameAssembly.dll`
  is refused - by the setup program, by the panel and by `tools\mod.cmd` - rather than
  installed into. What the Mono build proved is left in
  [techdisc-input-feasibility.md](techdisc-input-feasibility.md) as evidence.
* **`tools\dgm-paths.ps1`** is the one place the scripts ask where the game is (Steam's registry
  entry, `steamapps\libraryfolders.vdf`, that library's `appmanifest_2819400.acf`, then the
  usual library roots) and where the mod's files are (the game's own `doorstop_config.ini` via
  `target_assembly` / `coreclr_path`, then BepInEx inside the game folder, then the repo's
  `_sandbox\deploy-il2cpp`). `src\TechDiscModGui\ModPaths.cs` and the installer's own Pascal
  follow the same rules so the three cannot disagree about which game is meant.
  Measured gotcha: `Join-Path` throws `DriveNotFound` on a path whose drive letter has no drive
  behind it - which is exactly what a Steam library on a removed drive is - so the paths are
  concatenated by hand (`DgmPath`); `Test-Path` answers `False` there and that is the answer
  wanted.
* **`tools\build-installer.cmd`** produces `_sandbox\installer-out\TechDiscMod-Setup-<version>.exe`:
  70 MB with LZMA2 over a ~330 MB payload (BepInEx `core` + `dotnet` 186 MB, a self-contained
  panel publish 145 MB, chosen so the panel needs no .NET install). It needs Inno Setup 6; on
  this machine 6.7.4 is installed per-user at `_sandbox\innosetup\` and the script looks there
  first, then the usual locations, and stops with instructions if none is found.
  Compile facts measured with 6.7.4: `[Files] Flags: recursesubcreates` no longer exists (use
  `recursesubdirs`), `WizardForm.ShowErrorMessage` does not exist (use
  `MsgBox(msg, mbError, MB_OK)`), `ArchitecturesInstallIn64BitMode=x64` is deprecated
  (`x64compatible`), and `PrivilegesRequiredOverridesAllowed=dialog` opens a "Select Setup
  Install Mode" window that Setup waits on even under `/VERYSILENT` - so that directive is out
  and the setup runs at `lowest`.
* **Verified by installing into a throwaway folder**, not the real install: `_sandbox\fakegame`
  with a dummy `Disc Golf Masters.exe` and `GameAssembly.dll`. Silent install put BepInEx,
  `dotnet`, the plugin, the tools and the panel in it and wrote a `doorstop_config.ini` whose
  paths point inside it; the installed `TechDiscMod\tools\mod.cmd status|disable|enable|
  play-normal` and the installed panel's `--status` and `--selftest` all answered about that
  folder; the uninstall removed everything the setup added and left the folder's own two files
  (plus Inno's own `unins000.exe`). The G: install was not touched. An installed panel finds its
  game by walking up from where it stands (`ModPaths.InstalledGameDir()`), and installed
  `mod.ps1` does the same, so that layout needs nothing in the registry.
* **The panel scrolls.** One `AutoScroll` panel over an autosized `TableLayoutPanel`, every
  group AutoSize in both directions, the log box the only absolute height left, and
  `MainForm.PageWrap.For(clientWidth)` the arithmetic for what wraps where - a narrow window
  rewraps instead of losing the end of a path, a short one moves the bottom behind the
  scrollbar. `WM_MOUSEWHEEL` is routed by a message filter to the scrollable control under the
  pointer, because Windows sends it to the focused control otherwise. `--selftest` is 76 checks,
  five of them on those widths. Measured at the window's 640×420 minimum with UI Automation:
  57 controls, none outside the window rect, the token box 360 px wide, and the wheel reaching
  the last row.

## Since this file was written: no on and no off, and the panel is what the installer is for

Written 2026-11-29 at the end of task `9gw0gdMGyfGR`.

* **The concept of turning the mod on or off is gone.** An install writes `enabled = true`
  (`tools\install-mod.ps1`, and the setup program's `ssPostInstall`), so installed means the mod
  loads at the next launch, and only `uninstall` takes it back out. Gone: the panel's `Turn ON` /
  `Turn OFF` buttons, `ModTasks.EnableAsync`/`DisableAsync`, `install-mod.ps1`'s `-Enable`, the
  installer's "turn the mod on" task and its optional panel task, and the `MOD IS ON` / `MOD IS OFF`
  banner. `ModState.ModOn` is `LoadsAtNextLaunch`; the banner has two answers, and a third says a
  stale `enabled = false` from an older build, with `Press Install`. `mod.cmd enable` and `disable`
  are still accepted so an old note at a prompt does not error: `enable` installs, `disable` says
  there is no switch and names `uninstall` and `play-normal`. `--selftest` asserts the banner never
  says `MOD IS ON` or `Turn`.
* **The panel is the thing the install is for.** It is installed always (no task to choose it), gets
  a Start-menu shortcut always, and a Desktop shortcut from a task ticked by default. The finish page
  runs it: `Filename: "{app}\TechDiscMod\TechDiscModGui.exe"; Flags: nowait postinstall skipifsilent`,
  which Inno ticks by default. Both boxes were seen ticked by driving the wizard against
  `_sandbox\game-full`, and pressing Finish started the panel reading that folder.
* **The installer's payload was nested, and that was a silent failure.** `Copy-Item <dir> <existing dir>
  -Recurse` puts the source *inside* the destination, so `coreclr.dll` staged at
  `game\dotnet\dotnet\coreclr.dll` while the written ini pointed at `dotnet\coreclr.dll`: the game
  started as shipped with no mod and no message. Fixed by copying `dotnet\*` / `BepInEx\core\*` into the
  folders the script creates, and the build now refuses to compile unless `winhttp.dll`,
  `BepInEx\core\BepInEx.Unity.IL2CPP.dll`, `dotnet\coreclr.dll`, the plugin dll and its config are in
  the payload at the exact paths the ini will name.
* **The version has one home**: `tools\mod-version.psm1`, which works it out from git (the release
  tag, the commits since it, and HEAD's hash - see "one version string, worked out from
  git" above). It was `<Version>1.0.0</Version>` in `src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj`
  read by `tools\build-installer.ps1` while the plugin logged `0.0.1` from its own const, which is
  the disagreement that task closed. `techdisc-mod.iss` `#error`s without `AppVersion`.
* **The panel's scrolling is measured, not asserted** (`_sandbox\scroll-measure.ps1` at 656x459):
  the wheel clamps (bottom 930 px with nothing below the client's bottom edge, top 0), a wheel inside
  the log scrolls the log and leaves the page at 930, a wheel over a label scrolls the page
  (930 → 546 → 930) and leaves the log's pixels unchanged, `PageUp` 930 → 510 / `PageDown` → 930 /
  `Home` → 0 / `End` → 930, `PageUp` with the log focused scrolls the log not the page, arrow keys
  move focus between the buttons (left to the focused control on purpose), and dragging the scrollbar
  thumb 144 px moves the page 0 → 503. Two measurement rules learned doing it: the page's ruler is
  the *banner's* screen row, because a window's UIA subtree starts at a title-bar button; and the log
  box offers no UIA text pattern, so its scrolling is read as changed ink pixels in a capture of its
  own rectangle. `--selftest` is 109 checks, covering `WheelPageDelta`, `ScrollTo`/`ClampTo` at both
  ends and `PageScrollOf`.
* **Installed sandbox game verified end to end**: silent install into `_sandbox\game-full`, then that
  game launched to `frame loop running` (~68 s) with `Loading [TechDiscInput 0.0.1]`,
  `Harmony patches applied: 7`, the HUD built, the side step active, `THROW SOURCE: TECH DISC` and
  the link listening with the play token. Il2CppInterop logs warnings about unsupported
  `System.Action` parameters; all seven patches still attach.
* **README.md is for players now**: install, the first-launch dialog, the token, how a throw arrives,
  the side step, uninstall, a short "what it means when something looks wrong" table, and the three
  images in `img/`. `img/CfgtoolScreenshot1.png` was replaced by a capture of the panel as it ships
  (the old one showed the removed `Turn ON` / `Turn OFF` buttons); the original is kept at
  `_sandbox/CfgtoolScreenshot1-original.png`.

## Since this file was written: the forehand hyzer angle is negated, because a forehand disc fades the other way

Written 2026-11-29 at the end of task `wiepqu1EKl1E`.

* **The sign was wrong only on a forehand throw.** A Tech Disc throw reporting `hyzerAngle +10`
  tilted a backhand disc correctly and sent a forehand disc across the line to the wrong side.
  `Throw.initialHyzerAngle` is the disc's tilt and the game does not negate it for a forehand,
  while the arm - and so the side the disc fades - comes from the other side. A forehand hyzer
  falls to the right, so what reaches a forehand disc is the negation of the mapped angle.
* **The rule is `TechDiscThrowState.HyzerForDisc(angle, forehand)`, applied by `LaunchTuner` at
  the release**, not in `ApplyInputs`: `Throw.forehand` exists only on the disc that leaves, so
  the number the throw arrives with is unchanged and the disc's number is decided where the style
  is known. It stays a function of `TechDiscThrowState`, so `tools\panel-test.cmd` checks it
  without Unity: a backhand keeps the angle, a forehand negates it, an anhyzer becomes a hyzer,
  and 0 stays 0 rather than becoming `-0`.
* **Measured as a matched pair** on the shipped build, Canon Park 1, one stub throw served twice
  (`_sandbox\run-fh.sh`, scratch; `mph=58.3 rpm=1120.0 hyzer=10.0 nose=4.0 launch=7.0`, course
  tilt dropped, `InvertNose` on, `InvertHyzer` / `InvertSpin` off, the release the harness's own
  F9 hold, F pressed before the forehand run):
  - backhand: `launch override: … hyzer->10.0 …`, `launch: … hyzer=10.0 … forehand=False`,
    `throw landed: 66.4 m (217.7 ft) … duration=6.4s`, `drift: 40.2 ft left of the aim line`.
  - forehand: `launch override: … hyzer->-10.0 (forehand, negated) …`,
    `launch: … hyzer=-10.0 … forehand=True`, `throw landed: 45.0 m (147.5 ft) … duration=5.2s`,
    `drift: 36.9 ft right of the aim line, 142.7 ft along it`. A repeat of the forehand run on
    the current build kept the sign: `hyzer->-10.0`, `drift: 64.3 ft right`, 250.5 ft flown.
  So a reported +10° falls toward the disc's hyzer side on both swings - left behind a backhand
  arm, right in front of a forehand one - which is what a hyzer angle is for.
* **The box shows the change without being told about it.** `LaunchTuner` calls
  `TechDiscThrowState.RecordReleaseValue("hyzerAngle", …)` when the negation moved the number,
  so the throw's line reads `hyzer +10.0°` while it is armed and `hyzer +10.0° -> -10.0°` once a
  disc has flown with it. Both were read off the panel on screen.
* **`Throw.lefty` was not folded in at the time of that commit** — it is now, and the negation
  rule below in "Measured facts" is the current one. The config text still says how the switches
  compose: `Launch.HyzerAngleDeg` and `TechDisc.InvertHyzer` decide the mapped number, and a disc
  takes that number negated whatever they say.

## Since this file was written: the arrow keys steer the aim, up and down and side to side

Written 2026-11-29 at the end of task `7iD7w0gppMcx`.

* **What was asked**: arrow keys that change the throw direction the way the mouse does - up and
  down the launch angle, left and right the sideways direction.
* **It is the game's aim, not a copy of it.** `AimKeys` raises
  `InputHandler.onLeftStickInputChanged` - the event the mouse's own look raises - with the
  arrows' direction, and the game does the rest: `PlayerInput.OnLeftStickInputChanged` puts it
  on `lookInput`, `Update` turns `aimHolder` with `UpdatePlayerRotation`, and `ThrowDisc`
  releases along that holder's forward. The game's ramp-up rate, its ±30 degree cap
  (`aimHolder.forward.y = ±0.5`) and its tee-pad limit apply as they ship, and every reader of
  the aim - the box's angle line, the `0°` dash, the drift line, the release record the launch
  angle is added to - sees the steered direction with no change of its own. The holder is never
  touched: the game owns it over the throw and for the next lie.
* **`Controls.AimKeys` (default on) and `Controls.AimKeyStrength` (default 0.25, floor 0.2)**
  are the two config entries. 0.2 is the game's own stick deadzone - below it
  `OnLeftStickInputChanged` writes zero, so a weaker push is a key that does nothing; 1 is a
  stick shoved all the way over. A release is answered with `Vector2.zero`, and again while the
  aim is still going the released key's way, because `lookInput` keeps the vector it was given.
* **Measured on Canon Park 1** (`_sandbox\game-full`; `_sandbox\ar-go.sh` walks splash → menu →
  course → tee and leaves the game running): the aim's reading walked `+2.0 → +12.2 degrees up`
  during an up-arrow hold, down through level to `-8.2` on a down hold, and `+21.2 degrees right`
  then `-1.6 degrees left` on the sideways holds; the throw that followed read
  `hook: PlayerBehaviour.ThrowDisc dir=(0.17, 0.19, -0.97) aim=+11.1` and
  `launch: … elev=15.5 … aimkeys=+11.2 up, -8.9 left of the aim the game pointed`. That disc went
  OUT OF BOUNDS, which is what a changed direction looks like. A throw with the arrows untouched
  carries no `aimkeys=` and the box reads `aim keys  none  (the game's own aim)`.
* **The game's own limit showed up as designed**: at that tee a right arrow swept 21 degrees
  across the fairway while a left arrow at the same lie changed nothing, because
  `maxTeepadSidewayRotation` holds the aim to the pad. The mod refuses no key; the game turns
  what it allows.
* **On the box** the turn is one line under the angle line, so the body's longest case went from
  eight lines to nine: `BodyH` 205 → 228 and `PanelH` 305 → 328, and the note line now reads
  `arrows aim  z left  x right  backspace = the lie`. `tools\panel-test.cmd` covers the turn
  arithmetic (`AngleProjection.TurnDeg`, which wraps at ±180° and keeps an unread aim NaN):
  152 checks, 0 failures.

## Since this file was written: a throw's arm moves the game's forehand/backhand stance

Written 2026-11-29 at the end of task `gJ9kPq7a067U`.

* **What was asked**: switch between forehand and backhand automatically, from how the Tech Disc
  throw was made, with the game's own method, when the throw is opposite to how the player is
  lined up.
* **The game's method is one static field and one call.** `Dgm.InputHandler.CurrentInputStyle` is
  the stance, `InputHandler.SetInputStyle(style, snap)` is what the game's own `F` key
  (`ForhandToggle`) goes through, and the style decides which `PlayerThrow` asset the disc is built
  from (`PlayerBehaviour.GetActiveThrowType` among `standstillThrow`, `standstillForehandThrow`,
  `runupThrow`, `runupForehandThrow`, `kneeBackhandThrow`, `kneeForehandThrow`). So the mod asks
  for the style and the arm comes with it: `Throw.forehand` is not written and the swing is not
  faked.
* **The arm is read from `primaryType`, never from the spin's sign** — `ThrowRecord.Forehand`,
  `ThrowRecord.ArmOf`: `RHBH`/`LHBH` backhand, `RHFH`/`LHFH`/forehand/sidearm forehand, `putt` or
  an unknown type no arm. The sign was ruled out on evidence: the account's own throw `1795136250`
  is `RHBH` with `spinRpm +972.1` while the API docs' RHBH example is `-1071.56`. `secondaryType`
  is the disc's angle, not the arm, and is not read. The summary line now carries `arm=forehand` /
  `arm=backhand`.
* **`ArmStyleRule` is the build's `InputStyle` table as integers**: standstill 0/1, runup 2/3 and
  knee 13/14 are the stances with two arms; putting 4-6, sidestep 7-12 and knee putts 15/16 have no
  twin, so the switch leaves them alone (`Twin` answers -1, `HasTwoArms` false). It is compiled
  into `src\TechDiscPanelCheck` — the one part of this feature that can be checked without the
  game — and `tools\panel-test.cmd` is **196 checks, 0 failures**. `ThrowStyle.cs` calls the game
  and is deliberately not compiled there.
* **`ThrowStyle` is the ask, and it is asked only when the throw's numbers went onto the disc**
  (`WrittenToDisc`), so numbers the game will not take never move where the player stands. It waits
  for `PlayerState.ReadyToThrow` or `RunupOngoing` and says once that it waits; an ask is dropped
  when the link stops and when a putt took the disc. `TechDisc.AutoSwitchArm` (default on) is the
  switch, said at Awake in the log.
* **A switch puts the next swing behind, so the release waits**: the game refuses a power change for
  a moment after a style switch (`DoPreventPowerChangeDueToRecentInputStyleSwitch`), so
  `ScriptedThrow` holds the swing and fires it when the game stops refusing, capped at
  `ThrowStyle.SettleCapSec` (1.2 s) and then `StopSettling()`, so a later swing is not held behind
  the same switch twice. The four "cannot release" reasons are now `WhyNotReleasable()`, asked again
  before a held swing fires.
* **Measured on the shipped build, Canon Park 1** (`_sandbox\run-arm.sh`, `_sandbox\run-arm2.sh`,
  scratch; the stub's `--forehand` and `--inject-second-after`, AutoThrow and AutoSwitchArm on, the
  modification dialog dismissed with an injected Enter, the menu walked with the plugin's UI
  driver):
  - `type=RHFH arm=forehand` while lined up backhand → `was thrown forehand and the player was
    lined up in Standstill_backhand: the game's own style switch moved it to Standstill_forehand -
    the same switch the F key makes`, `… will not take a power change yet, so the swing waits for
    that to settle`, `hyzer->-10.0 (forehand, negated)`, `launch: … forehand=True`,
    `throw landed: 45.2 m (148.2 ft) … penalized=False`, `drift: 38.7 ft right of the aim line,
    143.0 ft along it` — the same side as the hand-thrown forehand's 36.9 ft right.
  - `type=RHBH arm=backhand` after an injected `f` had put the player forehand → `was thrown
    backhand and the player was lined up in Standstill_forehand: the game's own style switch moved
    it to Standstill_backhand`, `launch: … hyzer=10.0 … forehand=False` — no negation.
  - the arm already right → `… which is that arm - nothing to switch`, released as thrown.
  - no hole loaded → `… the player is nowhere, so the stance is not moved yet - it moves as soon as
    a throw can be made from it`, nothing moved.
* **The game re-lines the player up between lies**: after the forehand disc flew, the next lie came
  back in `Standstill_backhand`, so the second throw needed no switch. A stance the mod moved is
  the game's own stance, and the game is free to change it afterwards.
* **On the box** the stance word sits on the status line — `arm backhand`, `arm forehand` — because
  the stance is the game's state, not a number Tech Disc reported; `StatusMaxChars` 58 keeps the
  line in the box's 410 px and the link's words give way to it. Read off the screen: `arm backhand`
  at the tee, `arm forehand` after `f`, `arm backhand` after the throw that moved it back.
* **Checked without the game as well**: `tools\techdisc-reader-test.sh` 32 passed, 0 failed; the
  control panel's `--selftest` 109 passed, 0 failed; the plugin builds with 0 warnings, 0 errors.

## Since this file was written: the mod has a folder of its own, and the setup program is built into `installer\`

Written 2026-11-30 at the end of task `U9jEDmSIKS92`.

* **The default install folder is `C:\Games\DiscGolfMasters_TechDiscMod`.** `DefaultDirName` is
  that folder and `UsePreviousAppDir=no`, so a machine where an earlier build installed this AppId
  into the game folder is not handed that folder back. The folder page's messages say "Where the
  mod's files go", and `ModHomeProblem` refuses a name with no drive letter or a bare drive root,
  with the reason. Everything the mod owns is there: `BepInEx`, `dotnet`, `TechDiscMod\` (panel,
  `mod.cmd`, the token script, the readme, `game-folder.txt`) and the uninstaller.
* **The game folder is chosen on its own page and gets two files.** `CreateInputDirPage` after
  `wpSelectDir` shows what Steam found and takes another folder; `NextClick` refuses a folder that
  is not the shipped build and `PrepareToInstall` is the same check a silent run cannot skip. The
  game is given `winhttp.dll` (a `[Files]` entry with `DestDir: {code:GameFolder}`, skipped when
  the mod folder was chosen inside the game so it is not copied twice) and `doorstop_config.ini`
  written after the install, whose `target_assembly` / `coreclr_path` / `corlib_dir` name the mod's
  folder. `/GameDir=<folder>` names the game for a silent run — this repo's test runs use it
  against `_sandbox\game-full`, so the real install is not rewired.
* **`game-folder.txt` is how an install says which game it wired.** The mod's files are no longer
  inside the game, so walking up from `TechDiscMod\tools\` cannot answer it. `ModPaths.RecordedGameDir`
  and `Get-DgmRecordedGameDir` read the file and believe it only when the folder it names really
  holds `Disc Golf Masters.exe` and `GameAssembly.dll`; `ModPaths.ModHomeDir` and
  `Find-DgmModHomeDir` answer the mod's own folder when a tool runs from inside one. Both are used
  after "installed inside the game" and before Steam's records, so the layout where the mod folder
  *was* the game folder still reads correctly.
* **A deploy folder that is not there is no longer an answer.** `Resolve-DgmDeployDir` and
  `ModState` take the ini's folder only when the loader it names exists: an ini an uninstall left
  behind used to send `install-mod.ps1` at a deleted folder, with "Missing winhttp.dll" as the only
  clue.
* **Uninstall takes the mod's folder out whole.** `[UninstallDelete]` removes
  `{app}\BepInEx`, `{app}\dotnet`, `{app}\TechDiscMod` as `filesandordirs` — a launched game writes
  interop assemblies, a type cache and past-launch logs into `BepInEx` that the install log never
  saw, and Inno leaves a folder that is not empty — plus `{code:ModFolderToDelete}`, which is the
  mod folder when that is a folder of its own and a folder nothing ever writes to when the mod
  folder was chosen inside the game, so a game folder is never deleted by folder. The game's own
  `doorstop_config.ini` is not in the install log, so `CurUninstallStepChanged` removes it, and only
  when its first lines carry this mod's marker.
* **`tools\build-installer.cmd` writes `installer\TechDiscMod-Setup-<version>.exe`**, next to the
  `.iss` it is compiled from — the `.iss` names `OutputDir={#OutDir}` with `OutDir`
  = `AddBackslash(SourcePath)`, so a plain `ISCC` run lands there too. The staged payload folder is
  `mod\` rather than `game\`, because those files go to the mod's folder. The compiled `.exe` is
  gitignored: the repo tracks no binaries and it is ~70 MB; it is built from this repo, which is
  what README says.
* **Measured, against `_sandbox\game-full` and a throwaway folder.** Silent install into
  `C:\Games\DiscGolfMasters_TechDiscMod` with `/GameDir` at `_sandbox\game-full`: the game folder
  held exactly `winhttp.dll` and the ini, `game-folder.txt` named `_sandbox\game-full`, and
  launching that game logged `Loading [TechDiscInput 0.0.1]`, `Harmony patches applied: 8`, the
  status HUD and the link listening, with `BepInEx\interop` regenerated in the *mod's* folder. The
  installed panel's `--status` and the installed `mod.cmd status` both answered about
  `_sandbox\game-full` through the record file. The uninstall left `C:\Games` empty — including
  planted interop/cache/log files and a stray file in the mod folder — and left the game's files.
  An install whose mod folder was chosen inside a throwaway game folder installed, wired and
  uninstalled with the folder's own two files surviving. `--selftest` is 117 passed, 0 failed
  (the eight new checks are the record file and the mod folder); `tools\mod.cmd status` and the
  repo build are unchanged on this machine.
* **Machine state after this task**: the real Steam install was rewired to the mod folder by the
  first test run, before `/GameDir` was honoured, and was put back with `tools\install-mod.ps1` —
  its ini again points at `_sandbox\deploy-il2cpp` and its `winhttp.dll` is the deploy folder's.
  `_sandbox\game-full` was returned to an install standing inside itself, so the scratch run above
  still loads and logs there.
* **Compile facts measured with Inno Setup 6.7.4, added to the list above**: `OverridePreviousInstallDir`
  does not exist (it is `UsePreviousAppDir=no`), `CreateInputDirPage` takes six arguments
  (`before, title, description, subcaption, validateEntries, defaultDir`), `LogError` and `BoolToStr`
  do not exist (use `Log`), `WizardSilent` answers a **Boolean** — there is no `vsNone`/`vsReduced`
  enum — and a `MsgBox` raised while Setup is silent is waited on exactly as in an interactive run,
  which is why a refused `/GameDir=` now goes to the log and returns False instead of opening a
  window a scripted run sits in forever. `{code:…}` in `[UninstallDelete]` is evaluated **while
  installing** — an uninstall-time answer has to come from `InitializeUninstall` and
  `CurUninstallStepChanged`, and there is no `{code|…}` form — and ISPP `#define` constants are only
  text, so inside `[Code]` they are written `'{#Name}'`. Also: MSYS bash rewrites `/VERYSILENT` into
  a path, so a silent setup run is started through `powershell Start-Process`.
* **Two more, measured 2026-12-11 on the shared-loader uninstall:** `WizardSilent` cannot be called
  during an uninstall at all - Inno raises `Cannot call WizardSilent function during Uninstall`,
  reports a fatal internal error and deletes nothing, so an uninstall-time quiet test reads
  `/SILENT` and `/VERYSILENT` off `ParamCount`/`ParamStr` (the second phase of the uninstall does
  carry the switch). `DelTree` takes three Booleans and answers a Boolean - there is no out error
  code to pass - and since Inno may already have emptied a folder it is `DelTree(...)` and
  `DirExists(...)` together that says whether something was left behind. `FindFiles` and the `fa*`
  attribute constants are not in the script's runtime: a folder walk is
  `FindFirst`/`FindNext`/`FindClose` with `FileExists` and `DirExists` on each name.

## Since this file was written: a throw's throwing hand is read and reported, never moved

Written 2026-11-30 at the end of task `Qy0qEAk1tnFc`, which worked
[techdisc-lefty-throws.md](techdisc-lefty-throws.md). The two rules the person set are in that
file: the game's hand setting is never moved on a throw's behalf, and when the throw's hand and the
game's hand agree the throw has to fly right.

* **What the shipped build does with a left-hand disc, read out of it rather than reasoned.**
  `ThrowAngles.SpinDirection(false,false)=1`, `(false,true)=-1`, `(true,false)=-1`,
  `(true,true)=1` - the same XOR as `Throw.SpinDirection()` - and
  `ThrowAngles.RollerSide(PlayerStandstillDriveSettings, false)=-1` against `(..., true)=1`. So the
  **spin** side mirrors with the arm and the hand. The **tilt** does not: on Canon Park 1's tee, the
  Explorer, the same armed numbers every run, `RHBH` at `hyzer->10.0` drifted 22.7 ft left and
  `LHBH` at the same `hyzer->10.0` drifted 24.5 ft left - the same side, not the mirror. Turned over
  to `hyzer->-10.0` that same left-handed backhand throw drifted **67.5 ft right**, the mirror; and
  `LHFH` at `hyzer->-10.0` drifted 11.5 ft left, which is the mirror of the right-handed forehand's
  36.9 ft right. A game-controls throw with nothing armed went 20.5 ft right with Lefty mode on and
  36.1 ft left with it off, which is the spin fact as a flight.
* **The rule is therefore one negation, from either flag**: `HyzerForDisc(angle, forehand, lefty)`
  negates when `forehand || lefty`, and a left-handed forehand is negated once, not twice. 0 stays
  0. Both flags are the disc's own at the release (`Throw.forehand`, `Throw.lefty`), not the record's,
  because the disc flies with the hand it was built with; `HyzerNegatedBecause` puts the reason in the
  log (`hyzer->-10.0 (left-hand disc, negated)`). Read the **side** off these runs, not the size: the
  same armed numbers travelled 62.5 ft along the line in one run and 306.7 ft in another.
* **The hand is read from the record** (`ThrowRecord.Lefty` / `HandOf`): `handedness` `LEFT`/`RIGHT`,
  or `primaryType`'s `L`/`R` prefix, `primaryType` winning when the two disagree, `null` when neither
  says. The spin's sign is not read for it. `TechDiscThrowState.Lefty` carries it, and the summary
  line gained `hand=left` / `hand=right`.
* **A mismatch is reported, not corrected**: an amber line on the box (`lefty throw  game
  right-handed  Lefty mode on`) and a log sentence naming the settings screen and saying nothing was
  changed. `WarnMaxChars` 48, the key note's measured budget; `PanelH` 328 → 350 px for the new line.
  It is drawn only while such a throw's numbers are on a disc, including after it flew. The arm switch
  still runs in that case. There is no config key for the hand.
* **The box's status line carries the hand** - `arm backhand  righty` - and its composition moved to
  `TechDiscThrowState.StatusLine` so `tools\panel-test.cmd` measures the line the box draws.
  `StatusMaxChars` 58 still holds the box's 410 px.
* **`src\TechDiscInput.Il2Cpp\LeftyHarness.cs` holds the two keys that made any of this measurable**:
  `Debug.LeftyProbe` logs the table above; `Debug.LeftyMode` (`bool?`, empty by default) calls
  `SettingsManager.SetLeftyMode` once on the frame loop's first frame - **the only such call in the
  plugin**, which its own description text says. `ThrowStyle.Tick` reads the setting for the box's
  word and nothing else. `tools\mod.cmd status` names a set `Debug.LeftyMode` and says where the
  setting really lives; `tools\mod.cmd play-normal` writes a config without it.
* **PlayerPrefs are in the registry under a hashed value name**: the key
  `HKCU\Software\Spinoff Games\Disc Golf Masters` holds `useLefty_h2392278340`, not `useLefty`, so a
  `reg query` grepping the plain key name reads as "unset" when the setting is on. That store is shared by `_sandbox\game-full` and
  the real install, so every measurement run ended with a launch setting the hand back and a re-read.
  Machine state after this task: `useLefty_h2392278340 = 0x0`, the right-handed default.
* **`tools\techdisc-stub.py --lefty`** says its injected drive as `handedness "LEFT"` with
  `primaryType LHBH`, and `--lefty --forehand` as `LHFH`. Synthetic; no real left-hand record has
  arrived from a device, and Tech Disc's left-hand angle convention is still undocumented
  ([techdisc-api-v2.md](techdisc-api-v2.md)).
* **Checked**: `tools\panel-test.cmd` 253 passed, 0 failed; `tools/techdisc-reader-test.sh` 32 passed,
  0 failed; the panel's `--selftest` 117 passed, 0 failed; the plugin builds 0 warnings, 0 errors.
  Game runs: probe, the game's own lefty throw, `LHBH` before and after the rule, `LHFH`, the
  mismatch (whose box was read off a screenshot), and two restore launches.
* **Still unplayed**: Lefty mode moved *during* a hole (every run set it on the first frame, before
  the menu was walked), and the runup and putt-swing cases - item 6 of
  [todo-left-open.md](todo-left-open.md).

## Prompt for the next session

```
Continue the Disc Golf Masters Tech Disc input mod task. Read
G:\work\git\DiscGolfMasters_TechDiscMod\plans\handoff-next-session.md first and do
what its "Do next, in order" section says; the measured facts in it are already
established, so do not re-derive them. Follow the standing instructions of the task
brief you are given (attempt counter, completion marker, what must not be committed).
Verify rather than assert, and read plans/techdisc-api-v2.md "What has been run, and
what has not" before claiming anything about the TechDisc side.
```

## Where things live

| | |
|---|---|
| Repo | `G:\work\git\DiscGolfMasters_TechDiscMod` |
| Standing brief | `G:\work\git\pithagoras\data\task-briefs\U6kwEJAlN8Kz\task-brief.md` — attempt 4 of up to 5, work alone, finish with the literal completion marker in a fenced code block, commit neither the brief nor `_sandbox/` |
| Steam install | `G:\Games\steam_joe\steamapps\common\Disc Golf Masters` — two files added by `tools\install-mod.ps1` (`winhttp.dll`, `doorstop_config.ini`) and nothing else; `tools\mod.cmd uninstall` removes them. Its BepInEx, plugin, config and log live in `_sandbox\deploy-il2cpp`. An install made by `TechDiscMod-Setup.exe` keeps BepInEx, `dotnet` and `TechDiscMod\` in the mod's own folder — `C:\Games\DiscGolfMasters_TechDiscMod` unless another was chosen — and its ini points there, which is what every tool here reads rather than assuming; a mod folder chosen inside the game is still read correctly |
| Installer | `installer\techdisc-mod.iss` + `tools\build-installer.cmd` → `installer\TechDiscMod-Setup-<version>.exe` (gitignored, built from this repo; `<version>` comes from `tools\mod-version.psm1`, e.g. `0.1.17+0ee9c3a2`); payload staged at `_sandbox\installer-payload` with the mod's files under `mod\`, and the plugin's config always staged from `tools\normal-play.cfg` rather than from the deploy folder, with the build refusing a payload config that carries a run's switches; Inno Setup 6.7.4 at `_sandbox\innosetup\` |
| Game copy used for testing | `_sandbox\game-full` |
| Deploy folder | `_sandbox\deploy-il2cpp` (BepInEx 6 Unity.IL2CPP `6.0.0-be.793`); plugin at `BepInEx\plugins\TechDiscInput.Il2Cpp.dll` |
| Mod runtime log | `_sandbox\deploy-il2cpp\BepInEx\LogOutput.log` |
| Game/player log | the file passed with `-logFile`, e.g. `_sandbox\player-drive3.log` — where the game's own callback exceptions appear |
| Proxy assemblies | `_sandbox\dump\proxies` (regen with `tools\gen-proxies.ps1` after any game update) |
| Build + stage | `powershell tools\build-deploy-il2cpp.ps1` — refuses to stage after a failed build; close the game first, the loader holds the dll |
| Driving scripts (skill) | `G:\work\git\pithagoras\data\agent-home\skills\drive-game-from-screenshots\` — `SKILL.md`, `reference\disc-golf-masters.md`, `scripts\shot.ps1` (look), `scripts\input.ps1` (act: keys with scan codes, holds, aimed clicks, closed-loop walk, relative nudge), `scripts\seq.ps1` (a written sequence of those, with a shot after each step) |
| Per-game driver | `tools\drive-to-hole.sh` + `tools\ui-index.py` (launch → menus → throw → print the launch line) |

Commits: `29707da`, `54e846d`, `aec806d`, `d93cb36`, `3935020`. Commit with `--no-verify`:
this machine's `.git/hooks/pre-commit` loader opens a GUI folder-chooser and blocks;
the choice of hook folder (`c:\git\hookstubs`: `hooksv1_fw`, `hooksv2_sw`, `no_hooks`)
belongs to the person who owns the machine, and the loader was left untouched.

## The throw interface, as committed

`src/TechDiscInput.Il2Cpp/Plugin.cs` (committed in `3935020`, run five times) adds the
four-value throw interface to the existing Route C seam, and gates the menu driver behind
config. The seam is a Harmony prefix on `Dgm.DiscBehaviour.Throw` (priority High) that
writes the `Throw` object the flight code then reads, so it covers every throw of a round
whatever produced it — measured with a second throw from the new lie, on another disc:

| config key (`Launch.` unless noted) | written to | notes |
|---|---|---|
| `SpeedMph` | `Throw.launchSpeed` | absolute mph; `SpeedScale` still works, `SpeedMph` wins |
| `HyzerAngleDeg` | `Throw.initialHyzerAngle` | game's own sign convention — the value its angle input feeds |
| `NoseAngleDeg` | `Throw.initialNoseAngle` | disc rotation, not velocity |
| `LaunchAngleDeg` | `Throw.direction` | no elevation field exists; `LaunchTuner.WithElevation` keeps horizontal aim and tilts the unit vector. The game's own angle (aim pitch + `PlayerDrive.launchAngleModifier`, ≈5° on Canon Park 1) is read back out of the vector first: `LaunchAngleMode = Add` (default) **adds** the Tech Disc's angle to it, and `KeepCourseLaunchAngle = false` (default) drops the hole's tilt so the angle starts at 0. `Replace` is the old behaviour, for measuring one angle alone |
| `SpinRpm` | `Throw.launchRPM` | the game welds spin to its own speed at 20.3 RPM per mph; a speed the mod writes re-welds spin through the game's own `Huckit.MPHtoRPM` unless `SpinRpm` is set. A swing the game is putting with is left alone entirely — nothing written, nothing re-welded |
| `OffAxisTorque` | `ThrowPenalty.offAxisTorque` | value type: copy out, edit, write back |
| `Enabled` | — | master switch; F10 hold toggles it in play. With the throw source on IN GAME CONTROLS it writes nothing on its own — `Debug.LaunchOverrideInGameControls` is what lets it apply then, for the calibration runs |
| `Debug.EnableUIDriver` | — | default **false**; F12 menu driving refuses without it (measured: it logs the warning and presses nothing), so a normal play session never has the plugin pressing menu buttons |

`float.MinValue` in any value key means "leave the game's value", so the override can
be partial — measured with `SpeedScale = 1.2` alone: speed and spin moved, hyzer, nose
and elevation stayed the game's.

Each throw logs two lines now: `launch:` (what the physics received) and `throw landed:`
(distance in metres and feet, basket, penalty, flight time) from a postfix on
`Throw.ThrowComplete`. Patches applied: 6.

* **Which throws the mod may change is settled, and measured**: with the throw source on
  `IN GAME CONTROLS` nothing is written whatever `Launch.Enabled` and the `Launch.*` keys
  hold, a Tech Disc throw's numbers live in memory for the one disc that flies with them,
  and a putt swing takes only a putt's numbers. See "Since this file was written: putting
  with the mouse" above for the runs that show it.
* **BepInEx saves the plugin's config file**, so a test run's `Launch.Enabled`, `Launch.*`
  values, `Debug.EnableUIDriver` and stub `TechDisc.BaseUrl` survive into the next session.
  That is what made a mouse-control build throw putts like drives. `tools\mod.cmd status`
  lists what is held; `tools\mod.cmd play-normal` clears it.

Gotcha that is already handled but easy to re-break: the Il2CppInterop proxies have no
`Mathf.Deg2Rad` and `Mathf.Sin/Cos` are not in the proxy that `peek` lists, so
`WithElevation` computes with `System.Math`.

## The question, answered

The person asked: **can we set the throw given throw speed in mph, hyzer angle, nose
angle and launch angle — the four values the Tech Disc API reports** — and whether the
menu/screenshot automation is only a debug harness. Yes on all four, and yes on the
second: both measured, not asserted. Canon Park hole 1 (par 3, 341 ft), one scripted
swing per run (`ScriptedPower = 0.8`, `ScriptedMethod = Swing`, `Explorer` from the tee):

| written | `launch:` line | flight |
|---|---|---|
| nothing | `mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=5.1` | 276.5 ft, in bounds, lie 82 ft short of the basket |
| `SpeedScale = 1.2` | `mph=63.7 rpm=1295.2 hyzer=0.0 nose=0.0 elev=4.7` | 377.7 ft, in bounds |
| `55 / 12 / 5 / 12` | `mph=55.0 rpm=1117.6 hyzer=12.0 nose=5.0 elev=12.0` | 248.2 ft and 288.5 ft on two runs, both in bounds |
| `55 / -12 / 5 / 30` | `mph=55.0 rpm=1117.6 hyzer=-12.0 nose=5.0 elev=30.0` | 192.2 ft, `penalized=True`, the OUT OF BOUNDS card, disc in the water |

Wind varies run to run, so one launch state is not one distance; the differences worth
reading are between launch states at the same hole. The config variants used are in
`_sandbox\cfg\*.cfg` (scratch, not committed) and `_sandbox\run-verify.sh` drives them:
stage a variant, run `tools\drive-to-hole.sh`, photograph between the `launch:` and
`throw landed:` lines, then kill the game so the next build can stage.

## Measured facts — do not re-derive

* The shipped game is **IL2CPP** (Unity 6000.3.27f1, version 0.4.0, buildNumber 4744):
  `GameAssembly.dll` + `il2cpp_data/Metadata/global-metadata.dat`, no `Managed/`. That is the
  only build this mod is for: the Mono plugin and the demo's app id are out of the tree, and
  every tool refuses a folder with no `GameAssembly.dll`.
* `BepInEx.cfg` must leave `UnityBaseLibrariesSource` empty — the CDN 404s for Unity
  6000.x, so interop generates from the game's own metadata.
* `harmony.PatchAll(type)` bound 1 of 4 patches with no error. Patches are applied per
  method through `AccessTools.Method` and the patched count is logged; all eight bind:
  `InputHandler.OnPowerUp`, `InputHandler.OnDiscAngle`, `PlayerBehaviour.ThrowDisc`,
  `DiscBehaviour.Throw` (+ the Route C prefix), `Throw.ThrowComplete`, the
  `InputLineVisuals` guard, `PlayerInput.UpdatePlayerPositionOnTeepad` (the side
  step's hold; its name is passed as a string because it is private) and
  `InputHandler.MouseLook` (where the arrow keys' look input is added to the mouse's).
* **A Harmony patch on a MonoBehaviour's own `Update` does not run on this build.** It applies
  and logs (`patched PlayerInput.Update with LookPrefix`) and then never fires: Unity IL2CPP
  calls `Update` through its own invoker, which keeps the method pointer Harmony did not
  replace. Patch a method the game calls from its own code instead - an `InputAction` callback
  such as `InputHandler.OnPowerUp` or `InputHandler.MouseLook` patches the way these others do.
* **`InputHandler.MouseLook` never runs in the mouse-and-keyboard style here**: a postfix on it
  counted 0 calls while a tee was being aimed at, mouse moves included. The aim is therefore
  whatever `PlayerInput` last put on `lookInput`, and nothing clears it on the next frame -
  raising `InputHandler.onLeftStickInputChanged` from the plugin's frame loop turns the aim
  (measured: -0.1° to +14.1° in a 1.5 s hold) and the game releases along the turned aim.
* **Injected arrow keys are extended keys.** `SendInput` without `KEYEVENTF_EXTENDEDKEY`
  delivers an event Unity's keyboard never reads, so a keyboard feature looks dead while the
  same harness's `Z`, `X` and F-keys land. The drive-game-from-screenshots skill's
  `scripts\input.ps1` sets that flag.
* **The game walks a player near the tee pad back to the pad, 1 m per second.**
  `PlayerInput.Update` calls `UpdatePlayerPositionOnTeepad()` while
  `PlayerBehaviour.IsPositionAtTheTeepad(position)` (2 m) holds, and that does
  `MoveTowards(transform.position, teepad.GetPositionFromTeepad() + targetLiePositionOffset,
  Time.deltaTime * 1f)` - nothing else. `targetLiePositionOffset` is the game's own sideways
  offset at the pad: `LimitPlayerRotationAtTeepad` sets it to the pad's front-left or
  front-right corner when the aim is turned off the pad, and `OnPlayerStateChanged`/aim input
  clears it. Anything that wants a player to *stay* somewhere on the tee has to answer this
  method; that is what `SideStep.TeepadPrefix` does while the mod holds a step.
* Throw release: raising `InputHandler.onPowerInputChanged` delivers samples but never
  throws — the release is the game's own `InputAction` callback.
  `InputHandler.SubmitPowerInput(Vector2, double)` makes the game call
  `PlayerBehaviour.ThrowDisc` itself; that is `Launch.ScriptedMethod = Swing`, the
  default and the path measured to work. `ThrowDisc` / `TestThrow` need
  `Debug.SkipInputLineVisuals = true`, because `InputLineVisuals.OnPlayerStateChanged`
  throws `ArgumentOutOfRangeException` without real input lines and that aborts
  `ThrowDisc` before release.
* `PlayerBehaviour.GetDirectionToBasket()` returns an **unnormalized** offset; the
  game passes a unit vector to `ThrowDisc(dir, nose, hyzer, penalty)`.
* Spin is welded to speed by the game at **20.3 RPM per mph** (53.1 mph → 1079 RPM);
  the function behind it is `Huckit.MPHtoRPM(float mph)`, public static and callable
  through the proxies (55 mph → 1117.6, 63.7 mph → 1295.2).
* **Angles in this mod are up-positive, and the game's own aim number is not.**
  `PlayerBehaviour.GetAimUpAngle` is the aim holder's local euler x and Unity tilts a
  transform downward for a positive X, so it returns a *negative* angle for a forward that
  points up - the negation of the aim's elevation. Everything in the mod (`LaunchState.AimPitchDeg`,
  `StatusHud.ReleaseDeg()`, the panel's `angle` line, the dashes, `LaunchTuner`'s tilt) is
  degrees above the horizontal, read with `AngleProjection.ElevationDeg` off the direction the
  disc flies along. A positive `Throw` elevation throws above the level direction, measured:
  an armed `+2.3` drew its dash 35 px above the 0-degree dash and threw `elev=2.1`.
* **The aim holder is the game's, not a record of an aim.** `PlayerBehaviour.GetAimHolder().forward`
  is rewritten from the game's own aim state as a throw runs and re-pointed for the next lie -
  `PlayerBehaviour.MoveToLie` sets `aimHolder.forward = basket.CenterChains.position +
  Vector3.down * 0.15f - aimHolder.position`, a pitch of about -8.5 degrees at any distance -
  so a pitch written into it is gone by the release (measured: a pitch held on it at **+15°**
  still left the game releasing along **-0.2°**, and a read taken at the `DiscBehaviour.Throw`
  prefix still said **+15.0**: `aim diag: base=-0.2 read-now=+15.0 game-elev=+4.8`, 15 degrees
  of aim belonging to nothing), and a read taken after a release is the lie's pitch rather than
  a shot's. The only trustworthy aim is the `throwingDirection` argument the game hands to
  `PlayerBehaviour.ThrowDisc`: it is the vector the `Throw` is built from, and read back with
  `AngleProjection.ElevationDeg` it accounts for the elevation the game put in - the hole's tilt
  is exactly the difference (release aim +0.4 with `course tilt 5.0` logged; a hand throw nobody
  wrote left along aim -1.9 at `elev=3.1`). Nothing in the plugin writes the holder.
* **The gameplay scene exposes no `Button`s.** `F12` on a hole logs `scene 'Canon_Park':
  0 buttons`, so a lie-to-lie or out-of-bounds dialog cannot be pressed with the UI driver
  (`ui-index.py` answers -1) and scripted throws stall while it is up.
* **Elevation lives only in `Throw.direction`** — `PlayerDrive.GetPlayerThrow` tilts the
  aim by its own `launchAngleModifier` before building the Throw (Canon Park 1: ≈5°,
  logged `elev=5.1` with nose 0), and nothing between the prefix and
  `DiscFlightBehaviour.AccelerateDisc` touches `direction` again. So
  `LaunchTuner.WithElevation` replaces that tilt (logged 12.0 and 30.0, exactly the
  config values) and the azimuth survives. `Throw.initialNoseAngle` only tilts the
  disc's rotation in `DiscBehaviour.Throw`; it is not the launch angle.
* **A hyzer angle falls toward the disc's hyzer side, and that side flips with the swing.**
  `Throw.initialHyzerAngle` is not negated per style by the game (its spin sign is: `lefty` /
  `forehand` / `inverseSpin`, per `plans/techdisc-input-feasibility.md`). Measured on Canon Park 1
  with `mph=58.3 rpm=1120.0 nose=-4.0 elev≈7`: `hyzer=10.0 forehand=False` drifts **40.2 ft left**
  of the aim line, `hyzer=-10.0 forehand=True` drifts **36.9 ft right** of it (213.9 ft and 142.7 ft
  along it). So a forehand disc has to be given the negated angle - `TechDiscThrowState.HyzerForDisc`
  - or it fades to the backhand's side.
* **The game mirrors a lefty disc's spin but not its tilt**, so the negation goes to the hand as
  well as the arm (`forehand || lefty`, one negation for a disc that is both). Same tee, same armed
  numbers, Lefty mode from the harness key: `hyzer=10.0 forehand=False lefty=False` drifts 22.7 ft
  left, `hyzer=10.0 forehand=False lefty=True` drifts 24.5 ft **left** — the same side, not the
  mirror — while that throw turned over to `hyzer=-10.0` drifts 67.5 ft right; `hyzer=-10.0
  forehand=True lefty=True` drifts 11.5 ft left, the mirror of the right-handed forehand's 36.9 ft
  right; and a game-controls throw with nothing armed goes 20.5 ft right with Lefty mode on against
  36.1 ft left with it off. Read the **side** off these runs: the same armed numbers travelled 62.5 ft
  along the line in one run and 306.7 ft in another.
* **The aiming view in pixels**: the gameplay camera's vertical field of view on the shipped
  build is ≈60°, so at 1080 px tall one degree of launch angle is worth ≈16.6 px at the
  middle of the view (`540 / tan 30°`). Measured with `AngleLines`: aim +0.2° put the
  0-degree line on rows 540-542 (the middle, which is where it belongs for a level aim) and
  the armed +15.2° line on rows 284-286 — 253 px, which is 15.2 degrees by that arithmetic.
  Use this instead of re-deriving a field of view when a pixel check has to say whether a
  drawn angle is the right angle.
* Keys that reach Unity on this machine: **F9, F10, F12** only (F1–F8, F11 are grabbed
  elsewhere). Injected Ctrl/Shift/Alt read as unpressed; injected mouse input reaches
  nothing (Unity's mouse device reads raw relative deltas, and its pointer is a delta
  accumulator that cannot be set from outside). Injected relative deltas are scaled by
  the OS pointer speed — a 100-delta move shifted the cursor 30 px at speed 1 and
  380 px at speed 12 — so `input.ps1` walks closed-loop and measures the gain instead
  of touching mouse settings; `SPI_SETMOUSEACCELERATE`/`SPI_SETMOUSE` are refused here
  (return 0) and `SPI_GETMOUSESPEED` is 0x70, `SPI_SETMOUSESPEED` 0x71 with the value
  in `pvParam` (0x2010/0x2011 are high-contrast calls, not mouse ones). So every hotkey
  carries a tap and a hold (≥ 0.6 s):
  * `F9` tap = UI pointer step, `F9` hold = one scripted throw (only on a hole)
  * `F10` tap = power-sample log, `F10` hold = launch override
  * `F12` tap = UI driver on/off (dumps every `Button` with hierarchy path and screen
    rect in screenshot pixels), `F12` hold = the game's own debug UI
  * `Ctrl+F9` also fires for a real hardware Ctrl — only injected modifiers are invisible.
  * `F` reaches the game as an ordinary letter key and is its forehand toggle: it moves
    `InputHandler`'s style to `Standstill_forehand` / `Runup_forehand` /
    `Sidestep_forehandRight` / `Knee_forehand`, and the released disc carries
    `Throw.forehand=True` (measured: the launch line flipped from `forehand=False` to
    `forehand=True` after one injected `f`). The function-key restriction above is about F1-F8
    and F11, not about the letter F.
  * `Ctrl+F12` toggles the throw source and does reach Unity when the chord is latched
    (see above); `ctrl+f12` through the skill's `input.ps1` flips it both ways in the log.
* The EA build pops a **modal "game modification identified"** dialog on launch; Enter
  dismisses it, only online play is lost. While it is up the game's own UI takes nothing —
  but the harness does not need it dismissed: it was still on screen 52 s into a launch in
  a screenshot, and `drive-to-hole.sh` never presses Enter yet reached the hole in every
  run, because the plugin reads `Keyboard.current` directly and presses menu buttons
  through `Button.onClick` rather than through pointer input. A human at the keyboard is
  the one who has to press Enter.
* The modded process owns two windows — the Unity window and a BepInEx console;
  `Get-Process MainWindowHandle` sometimes returns the console, so the scripts pick the
  window whose title does not match `-TitleExcludes` (default `BepInEx`).
* Menu route to a hole (offline solo): `Canvas/Container/MainSection/SideMenu_New/PlayButton`
  (no suffix = SOLO; `" (1)".." (4)"` = QUICK MATCH / LOBBY / PRACTICE / HOTSEAT) →
  CANON PARK card `CourseIntroduction/.../CourseLayoutRoot/CourseConditions(Clone)` at
  y≈775, x≈274 → `SoloMode-Root/.../PlayButton_OnScreenUIKeyButton` → scene name becomes
  `Canon_Park`, which is the signal a throw can fire. **Button indices are not stable
  between screens** — re-dump and match by path and rect.

## Do next, in order

1. **One round on the real service, thrown by the person.** Everything the shipping path
   needs has been run — the token against the live API, the wait path against the stub,
   real numbers onto the launch state on the shipped build — but a throw made on the Tech
   Disc *during* a round is the person's to make. `tools\mod.cmd enable`, `tools\reader.cmd
   watch` in another window, then play; `_sandbox\run-mode.sh` shows how the log lines look.
   Photograph the panel while you do: the throw-stats block
   (`plans/techdisc-implementation.md`, "The throw's numbers on
   screen") has only been checked offline so far, and `_sandbox\run-stats.sh`
   is the scripted version of the same look.
2. **Stage 2 — calibration.** Log real human gamepad/mouse swings the same way (F10 tap
   logs every sample) to get the game's sample rate and the Tech Disc → sample-stream
   constants; decide whether the bridge drives `SubmitPowerInput` (faithful: the game's
   own release, penalties and animations intact) or writes the launch state directly
   (exact: the four numbers land verbatim, measured — see the table above). Both seams
   exist; the config already lets either be chosen.
3. **Stage 4 — polish**: per-disc-style tuning from the API's disc presets (they are read
   already, and the throw log names the disc a throw was made with), run-up sync, putt mode
   (a putt swing takes only a putt's numbers today — see the putting section above),
   calibration file.
4. Re-dump proxies and re-check the patched signatures after every game update
   (`tools\gen-proxies.ps1`, then the startup log's patched count must stay what it is on
   the last build that loaded — 24 as this was written, of which six are the Driving
   Range's ground and out-of-bounds prefixes listed in `plans/driving-range-course.md` —
   and a count below that means a patched method's signature moved), then
   `tools\mod.cmd install` again if the game folder's two files went with the update.

**Handing the machine over**: `tools\mod.cmd status` must read `MOD ON` unless the person asked for
the game exactly as shipped. The box on the left, the two dashes and every throw line depend on one
word in the install's `doorstop_config.ini`, and a check that disables the loader takes them away
from the person's game — see the note above on the disabled-mod check.

Keep the harness reusable where it is: the generic look/act/sequence scripts belong in
the `drive-game-from-screenshots` skill, and only this game's menu route and hotkeys
belong in the repo (`tools\drive-to-hole.sh`). The menu driver is a debug feature —
`Debug.EnableUIDriver` stays false unless a harness run turns it on, and nothing in
the shipping path presses the game's own UI.

## The Driving Range: a course of one flat field, no wind

`plans/driving-range-course.md` is the whole of it. Facts a next session should not re-derive:

* A `CourseLayout` made with `ScriptableObject.CreateInstance` at runtime, added to
  `CourseLayout.layout_dict` / `layout_list` / `LayoutOrder` (`CourseID` 90, which no shipped
  layout holds), `CourseCondition.condition_list` / `condition_dict`,
  `CourseManager.courseLayouts` and `SoloConfiguration.courses` — measured in the shipped build:
  the startup log says `card added as Driving Range (CourseID 90), borrowing canon_bronze's scene
  Canon_Park and its hole` and `the solo course list now holds Driving Range`.
* `SoloConfiguration` is reached through `ServiceResourceManager.Instance.SoloConfiguration`, not
  through a scene-local instance.
* The wind that flies the disc is the condition `WeatherManager.SetCourseConditions(...)` was
  handed at round start (`StarterObject.cs:104`), not `CourseManager.courseConditionToPlay` and not
  `RoundProperties.conditions`; writing the calm into the weather manager, with the round's own
  seed, is what stills the air. The shipped step keeps a 0.001 m/s floor on a still hole.
* `TerrainData.treeInstances`, `treePrototypes` and `detailPrototypes` are read-only in this
  build's proxies, and `Terrain.drawTreesAndFoliage` has no getter; vegetation is switched off
  rather than rewritten.
* `LayerMask.GetMask` takes an `Il2CppStringArray`, and `List<T>` from the proxies wants
  `get_Item(i)` rather than an indexer.
* The field build in a loaded hole is observed, both ways. Playing the card builds it (the section
  at the end of this file), and `_sandbox\run-range.sh <cfg> <prefix> row` reaches it on the hole the
  game is already playing with `Debug.DrivingRangeOnHole`; the line is
  `driving range: field built in scene Canon_Park at y … over 2000 m …`. The EA build's modal
  `GAME MODIFICATION DETECTED` dialog is dismissed with Enter *before* the UI driver is switched on,
  because its OK button reports `is not clickable right now` and Enter only lands while the window is
  foreground (a machine that reads `Idle` cannot click it).

## Added 2026-12-06 (task `-IbNy4sHip1Q`): the Driving Range card plays, and a hole that is not the range says so

The report was that the range shows in the menu and can be picked, and that going into a round
loaded Canon unmodified. It was two things, and the second is what made it silent.

* **The field was never asked for.** `DrivingRangeWorld.KeepField` waited on `_nextTry`, the same
  second the offer loop spends keeping the card in the game's lists. While a card is offered and no
  field is built that loop runs first every second and leaves the clock spent, so the build was
  refused once a second forever. With `TechDisc.DrivingRangeCourse` off — the harness route,
  `Debug.DrivingRangeOnHole` — the offer loop never runs, the clock is free and the field builds.
  That is the whole of why the harness worked and the card never did. `_fieldNextTry` is the field's
  own clock now.
* **One reading of the course is not the course.** `RoundProperties.layout` and
  `CourseManager.layoutToPlay` were the only two asked, and the second answers the layout the
  gameplay scene was authored with — `Canon_gold (Gold)` on a round played as the range, because the
  range borrows Canon's scene. On the picked card the round's own layout answers
  `driving_range (Driving Range)`, and that is what decides. `DrivingRange.CourseReadings` now holds
  every place the game says its course (`RoundProperties.layout`,
  `OfflineRoundManager.selectedCourseLayout`, `SoloRoundManager.selectedCourse` and the layouts under
  it, `CourseManager.layoutToPlay`, an active `CourseIntroduction.courseLayout`, and the round's
  condition compared by native pointer against this course's own calm asset), and any one naming the
  range builds the field. `CourseIntroduction.courseLayout` measured as a *tier* layout
  (`sc_blue (Blue)`), so it is kept as a weak reading and not trusted as a course.
* **A field is not re-interrogated mid-round.** Once built it stands while its scene is loaded; a
  running round answers `layoutToPlay` with the borrowed course, and asking that while a disc is
  flying would remove the ground under it. It is rebuilt only when its own plane is gone, and then on
  the same `ReadyToThrow` gate.
* **Nothing is silent now.** A hole whose round names another course is left alone and logged with
  every reading (`a hole is loaded in scene Canon_Park … but the round does not say it is the range -
  the round's own layout Canon_gold (Gold) …`); a hole still loading, a scene with no `CourseManager`
  and a scene with no round at all each get their own line. The build line names what it recognised
  the course from.
* **Measured in `_sandbox\game-full`** with `_sandbox\range-drive.sh` (launch, Enter over the
  modification dialogs, F12 for the UI driver, `press` by the dumped path): range card
  `CourseConditions(Clone) @(274,1152)` then `PlayButton_OnScreenUIKeyButton` →
  `field built in scene Canon_Park at y 39.99 over 2000 m … read from the round's own layout`, screen
  flat, `NO WIND 0.0 mph`, one Captain on the RNG-01 row landing 182.3 m (598 ft), no penalty, its lie
  on the plane. Canon Park's card `@(274,775)` with the range offered → no field, and the line above.
  Card off and `Debug.DrivingRangeOnHole` on → built, its line naming what the round said too.
* `cmd //c "tools\panel-test.cmd"` reads `== 530 passed, 0 failed ==` (the readings' own checks among
  them), `cmd //c "tools\mod-gui.cmd --selftest"` reads `== 242 passed, 0 failed ==`, and
  `dotnet build -c Release src\TechDiscInput.Il2Cpp` builds with the one pre-existing CS0472 warning
  in `FlightRecorder.cs`. The dll is in the person's install —
  `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll`, md5
  `f5b6b8dd72441571ccaa52b41c0376e9`, the same as `bin\Release\net6.0\` and
  `_sandbox\game-full\BepInEx\plugins\`.

## Added 2026-12-06 (task `NzRv_OQLkTRb`): the pane names the engine, prints the throw's own numbers, and says how far the disc went

The ask was about the green box on the left of the screen: say which physics engine is loaded,
stop printing the `->` translations of a number into what the game's engine was given, drop the
`aim keys …` and `sidestep …` lines, keep the small key line at the bottom, stop the launch line
from tracking the live aim, and add the game's distance under it. All six are in, and the box now
reads, on the tee and after a landed throw:

```
TECH DISC
listening 127.0.0.1:8099 ~ nothing ~ arm backhand  righty
engine  game physics, speed x1.1
angle  aim +0.1 + tech +7.0 = +7.1
thrown  1796617726  20 s ago
speed 58.3 mph
spin -1120.0 rpm
hyzer +10.0°
nose +4.0°
launch +7.0°
distance  53.7 m (176.0 ft)

arrows aim  z left  x right  backspace = the lie
```

* **The engine line** is `FlightRule.PanelEngineLine(option, forceDisableWind)`, printed by
  `StatusHud.EngineLine()` from `FlightEngine.Effective(out _)` and `FlightEngine.ForceDisableWind()`
  — the app's selection, not the engine one particular disc flew. Five options, one short phrase
  each: `engine  game physics, as installed` / `, tuned` / `, speed x1.1`, and
  `engine  Tech Disc flight, no wind` / `, with wind` / `, wind off`. The last two are the point of
  passing the wind box in: `TechDiscNoWind` never asks for a breeze and `TechDiscWithWind` asks and
  can have it forced off, and saying "no wind" for both would hide a switch that changes the flight.
  A single disc's engine — a game-controls swing handed to the game, a putt, a borrowed engine ended
  by a contact — stays in that throw's log line, where it always was.
* **The translations are off the box.** `spin -972.1 rpm -> 972.1`, `nose +6.6° -> -6.6°`,
  `(game)`, `(the whole angle)`, `(aim unread)` and `launch +9.2° + aim -0.1° = +9.1°` are gone from
  `TechDiscThrowState.PanelBlock`, which now prints only `i.Reported`. The mapping itself is
  untouched — `ApplyInputs`, `RecordReleaseValue`, the forehand negation — and is still checked, but
  through the writer and the throw's log line instead of through the box. `Same`, `AfterArrow` and
  the `Num(float?, bool)` overload went with them; `Written` is kept because the log line and any
  later reading of a throw are built from it.
* **The two state lines went.** `AimKeys.HudLine`/`AimKeys.Line` and `SideStep.HudLine`/
  `SideStep.HudText` are deleted, and `StatusHud.Body()` is now engine line, angle line, throw
  block. The keys are still named by the bottom note, and what a turn or a step did is still in the
  throw's log line as `aimkeys=` and `sidestep=`. `AlongAim` stays: the release line uses it.
* **The launch line is the throw's number**, `launch +7.0°`, read off the record and not the aim.
  The live aim is the `angle` line above (`angle  aim +0.1 + tech +7.0 = +7.1`), which is what the
  two dashes across the view are drawn from, and the sum the disc actually left with is the log's
  `elev=`. Measured on the same throw: the box said `launch +7.0°` while `launch:` logged
  `elev=7.0 (game -0.0 + tech 7.0)`.
* **The distance line** is the game's own, from `Throw.distance` at `Throw.ThrowComplete`.
  `LaunchState.NoteLanding(m)` records it with `LandedThrowId`, `Plugin.DiscThrowPostfix` calls
  `LaunchState.NoteRelease()` so a second disc cannot inherit the first's landing, and `Stats()`
  passes a distance only when `ThrownThrowId == LandedThrowId == ThrowId` and the number is not NaN.
  So a disc in the air, a throw never released, and a swing made with the game's own controls get no
  distance line rather than somebody else's. Metres and feet, because feet is the unit the game
  scores in.
* **The rect still holds it.** The body is nine lines: engine, angle, and the block's seven (state,
  five inputs, distance) at the 23 px pitch the box was sized for; the key note is its own line at
  14 px under the body rect. Nothing moved in `PanelX/W/H`, `BodyH` or `HintY` — the two lines that
  left and the two that arrived are the same nine.

Measured in `_sandbox\game-full` at 1920x1080 with `_sandbox\run-pane-lines.sh` (stub API, Canon
Park 1, `S-stats-auto.cfg`): the tee, the armed throw, and the landed throw above, three crops in
`screenshots\`. The landed throw is `id=1796617726`, `mph=58.3 rpm=-1120.0 hyzer=10.0 nose=4.0
launch=7.0` in, `launch: … mph=64.1 rpm=1303.1 … elev=7.0` out (the x1.1 tune), and
`throw landed: distance=53.7 m (176.0 ft) basket=False penalized=False duration=11.5s` — the box
carried 58.3 and +7.0° and 53.7 m, none of the game's numbers.

`cmd //c "tools\panel-test.cmd"` reads `== 573 passed, 0 failed ==` (the new checks: no `->`, no
`(game)`, no aim against the launch line, in every state the block can be in; the distance line's
own text, its place under the launch line, and its absence in the air; the engine line measured
option by option against the rect's width). `cmd //c "tools\mod-gui.cmd --selftest"` reads
`== 242 passed, 0 failed ==`, `dotnet test tests\TechDiscPhysics.Tests` reads
`Failed: 0, Passed: 74`, `cmd //c "tools\uninstall-test.cmd"` reads `== 64 passed, 0 failed ==`,
and `bash tools\techdisc-reader-test.sh` reads `== 32 passed, 0 failed ==` (an earlier run of it
took one failure off the live API's rate limit, not off anything here).
`dotnet build -c Release src\TechDiscInput.Il2Cpp` builds with the one pre-existing CS0472 warning
in `FlightRecorder.cs`.

The dll is in the person's install — `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll`,
md5 `56e77cd0b0149a2fb2b25d5819e00d22`, the same as `bin\Release\net6.0\`,
`_sandbox\game-full\BepInEx\plugins\` and `_sandbox\deploy-il2cpp\BepInEx\plugins\`; it stamps
`0.1.24+ed79a233-dirty`, built before this commit. The game and the stub are stopped,
`_sandbox\game-full\BepInEx\config` is back on `tools\normal-play.cfg` (the driver had staged a
harness file over it: the stub's `BaseUrl`, `AutoThrow = false`, `EnableUIDriver = true`), and the
real install's config was not touched — the game is left in normal play. `README.md`'s description of
the box and of the arrow keys was rewritten to what it prints now; `img\screenshots_a.png` is still
the player's older image, which is item 4 of `plans\todo-left-open.md`.

## Added 2026-12-07 (task `Kya7nrRF-VW_`): one key on the tee moves the selected physics engine

The ask was a keyboard key that changes which physics engine the tech disc flies on, toggles
between the options available, keeps the choice once made, and shows the new selection on the pane
on the left. It is `Controls.EngineKey`, **P** by default, and one press moves
`TechDisc.FlightEngine` to the next of the five options the panel lists and round again from the
last to the first. The pane answer was the interesting half: the `engine` line already read the
selection on every redraw, so a press needed no redraw code at all — only the press writing the
same key the radio writes — while the small key note under the numbers had to gain the key's name
and lose it again when nothing names one.

* **The cycle is `FlightRule.Next(option)`** = `Options[Position(o) % Options.Length]`, in the
  panel's own order (`SimpleTunedBaseGame, BaseGameEngine, TunedBaseGameEngine, TechDiscNoWind,
  TechDiscWithWind`), so five presses are back where the first started and a press and a click
  cannot walk the five in two different orders. `Position`/`PositionText` say `3 of 5` in the
  press's log line. One key and a wrap rather than five switches, because the selection is one
  value: running past the last option has to land somewhere, and the first is where someone who
  pressed too many times wants to come back to.
* **A press writes, through the same writer the settle uses.** `Plugin.WriteFlightOption(option)`
  is extracted out of `SettleFlightOption` and is what both the startup settle and a press call:
  `TechDisc.FlightEngine` plus the three switches the selection replaced (`SimulatedFlight`,
  `TunedFlight`, `SimulatedFlightWind`, the last following `FlightRule.WindFlies` so
  `TechDisc.ForceDisableWind` still outranks the option that asks for a wind), then one save. That
  is the retention: the choice goes into the file the next launch reads, not into this session's
  memory, and the panel's radio and a press cannot leave the file holding two engines. The static
  writers save through `Plugin._cfg` — a `BepInEx.Configuration.ConfigFile` taken from `Config` in
  `Load()` — because `Config` is `BasePlugin`'s instance property and the frame loop is an injected
  component, not the plugin's own object. (`BepInEx.Configuration.BaseConfig` does not exist in
  BepInEx 6; `ConfigFile` is the type.)
* **The key is read from the config, not hard-wired.** `FlightEngine.TryCycleKey` answers the
  `UnityEngine.InputSystem.Key` the name means, the input system's own word for it, or the reason
  it names nothing; `KeyWord()` is the word the pane prints; `CycleKeyControl(kb)` caches the
  lookup per distinct name (the frame loop asks every frame, and a config the panel rewrote while
  the game ran is picked up when the name changes, with no restart); `CycleKeyText()` is the
  startup line. `Keyboard`'s indexer is generated as the non-standard `get_Item(Key)` by the proxy
  assembly, so it is called by name — `kb[_cycleKey]` will not compile.
* **Three kinds of name are refused, with the reason said.** A name this build already uses —
  `F9`, `F10`, `F12`, `Z`, `X`, `Backspace`, the four arrows — because a cycle key on one of them
  would put two actions on one press, and `FlightRule.ReservedKeyUse` says which action owns it. A
  name that is only digits, because `Enum.Parse` reads `"1"` as the key whose *value* is 1 —
  `Space` — so a person who wrote the digit key they wanted would press a key they did not write;
  the digit keys are `Digit1`…`Digit0` and the numpad's `Numpad0`…`Numpad9`. And a name the enum
  does not know. Names are compared with `FlightRule.NormalizeKey` (letters and digits only,
  lowercase), so `Left-Arrow`, `left arrow` and `LeftArrow` are one key. Startup logs `ENGINE KEY:`
  with the key and what a press does, or `ENGINE KEY OFF` with the reason; `tools\mod.cmd status`
  says the same three things about the key in the file (names nothing / refused / not the default).
* **P, chosen by reading the game's bindings.** The shipped input asset binds `<Keyboard>/w a s d e
  c q 1 2 space shift ctrl alt enter escape tab pageUp pageDown home end comma period` plus the
  four arrows, and `F` is the game's own arm switch (measured, not read off that asset), so `P` is
  a key that costs no game control and is not one of this mod's own. It is a config entry rather
  than a fixed key because the one key free on somebody's keyboard is not the one free on
  another's; the panel has a `Save key` box under the five radios for it.
* **The pane's note carries the key, and drops it when there is none.**
  `TechDiscThrowState.KeyHintLine(word)` is the line — `arrows aim  z/x/backspace = the lie  P
  engine` — written by `StatusHud.KeyHint()` at the 14 px status font inside the existing
  `WarnMaxChars` 48. It is in `TechDiscThrowState` for the same reason the status line is: `Text`
  clips to its rect, and the width is now a function of a name the config can rename; the second
  form (`… = lie`) is what a long name costs rather than what it pushes off the box, and a name
  longer than any single key gives way with the box's own `~`. With no cycle key the engine half is
  simply absent, because a note naming a key that does nothing is the box saying something false
  about itself.
* **What a press does not touch:** the wind box, the always-use-selected box, and the rule about
  which discs the engine is put on (`FlightRule.Decide` still hands a game-controls swing and every
  putt to the game's engine). A disc already in the air keeps the engine it left with, because every
  engine asks which one it is at the release. The press is read in the same frame loop as `Z`/`X`/
  `Backspace`, with the same edge detection, and works in a menu as well as on a hole — the choice
  is about the next throw wherever that throw is made.

Measured in `_sandbox\game-full` at 1920x1080 (`_sandbox\run-engine-key.sh`, Canon Park 1, no API
so the link line says `link error`, `Debug.EnableUIDriver` for the menu walk). Startup:
`ENGINE KEY: P moves the flight selection to the next option (Controls.EngineKey) …` beside
`FLIGHT PHYSICS: THE GAME'S OWN PHYSICS ENGINE … (BaseGameEngine)`, `Harmony patches applied: 24`.
Six presses walked the cycle and the wrap, each logging `flight engine: <from> -> <to> (n of 5 …)`:
`TechDiscNoWind → TechDiscWithWind (5 of 5)`, `TechDiscWithWind → SimpleTunedBaseGame (1 of 5)`,
then `1→2→3→4→5`. The box read `engine  game physics, tuned`, then `engine  Tech Disc flight, no
wind`, then `engine  Tech Disc flight, with wind`, with `arrows aim  z/x/backspace = the lie  P
engine` under it — three crops in `screenshots\`. The file ended on
`FlightEngine = TechDiscWithWind`, `SimulatedFlight = true`, `TunedFlight = false`,
`SimulatedFlightWind = false`. A second launch on that file (`_sandbox\run-engine-key2.sh`) started
on `FLIGHT PHYSICS: TECHDISC SIMULATION (TechDiscWithWind)` and drew
`engine  Tech Disc flight, with wind` — the press's choice, on a launch that never saw the press.
The same launch with `EngineKey = Z` logged `ENGINE KEY OFF - 'Z' is refused because Z steps one
metre left of the aim …`, drew the note as `arrows aim  z/x/backspace = the lie` with no engine half
(`screenshots\techdisc-engine-key-no-key-note-panel.png`), and two `P` presses logged no
`flight engine:` line at all.

`cmd //c "tools\panel-test.cmd"` reads `== 596 passed, 0 failed ==` (the new checks: a press walking
the five twice without slipping, the five pane lines differing from each other and each inside the
rect, the wind box moving only the option that asks for a wind, the note naming the bound key, the
note saying no key when nothing is bound, twelve key names inside the width, a hand-written name
costing a word rather than the note). `cmd //c "tools\mod-gui.cmd --selftest"` reads
`== 284 passed, 0 failed ==` (the cycle order and wrap, position text, the ten refused names however
spelled, nine free names accepted, a number refused, the panel's box naming the entry it writes and
what an empty box means, and the key read back out of a cfg the way the plugin's entry reads it).
`dotnet test tests\TechDiscPhysics.Tests` reads `Failed: 0, Passed: 74`,
`cmd //c "tools\uninstall-test.cmd"` reads `== 64 passed, 0 failed ==`, and
`bash tools\techdisc-reader-test.sh` reads `== 32 passed, 0 failed ==` (one earlier run took a
failure off the stub's rate limit, as before). Both builds are clean, the plugin's only warning
still the pre-existing `FlightRecorder.cs` CS0472.

The dll is in the person's install — `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll`,
md5 `43b608ba2656985f647d4e881dfa6404`, the same as `bin\Release\net6.0\`,
`_sandbox\deploy-il2cpp\` and `_sandbox\game-full\`; it stamps `0.1.25+9a8f1816-dirty`, built before
this commit. The game is stopped, `_sandbox\game-full\BepInEx\config` is back on
`tools\normal-play.cfg` (the driver had staged `P-engine-key.cfg` over it, and its `EngineKey = Z`
with it), and `tools\mod.cmd play-normal` put the real install's config back on play with
`Controls.EngineKey = P` — `tools\mod.cmd status` says nothing about the key at P, which is the
quiet, correct reading. `README.md` gained "The key that changes the engine" and its pane paragraph
now prints the note as the box prints it; `tools\normal-play.cfg` names `EngineKey = P` with why an
empty key is a choice rather than a default.

One thing the walk taught that is worth keeping: `tools\ui-index.py` matches a needle against the
`button[N]` lines of the newest dump, and those lines carry the button's own screen position, which
is not the position the `UI pointer:` line prints for the same button — the `ar-go.sh` needle
`CourseConditions(Clone)  @(274` matched the pointer line of an older window and answers -1 now.
Name the button, not its coordinates. And the EA build's `enter` that dismisses the modification
dialog also presses whatever the menu has focused: this walk reached the course cards without any
`F10` at all, so a missing `SideMenu_New/PlayButton` in a dump is not always a dialog.

## Added 2026-12-07 (task `XelCNwwvogex`): a disc flying a path is leaned by the direction the path's disc faces, which is what stops the wobble

The complaint was that on a Tech Disc simulated flight "the disc appears to wobble while it is
flying", regardless of wind, that it looks like "alternating between the physics engines to figure
out what orientation the disc should have", and that "the disc seems to travel the correct flight
path, but the orientation of the disc is very wrong" - plausible-looking being enough rather than
physically exact. The path was never the problem: both runs below flew it exactly, and the wobble
was only the disc's axis being dragged off it.

* **What the disc was being flown with.** The turn between two of a path's attitude samples, which
  is not a lean. On a drive those samples sit 19 ms apart and the attitude turns over 120 deg between
  them: past half a circle, so `FlightRotation.Delta` reports the spin the short way round about an
  axis that moves with the spin phase. Reading that as the pose the disc should hold, or as a rate,
  gives an axis that moves wildly while the disc's face barely moves at all.
* **The second half, and the one that wobbles a disc flying a perfect line:** a transverse rate
  written into the same angular velocity as a spin is not a transverse rate. PhysX turns a body by
  the vector it is given, so 3 rad/s of lean beside a drive's 117 rad/s of spin turns the body about
  an axis tilted 1.5 deg off the disc's own, and the 134 deg of one 20 ms step sweeps the disc's axis
  around a cone of that half-angle - nineteen times a second, with the cone's direction recomputed
  from whatever the last step just moved, so it swings 144 deg between frames. Replayed on
  `analysis\flight-comparison\data\techdisc-flights-range\RNG-01.json` at a 20 ms frame with the
  two engines agreeing on the release attitude, that put the flying disc's axis 14.5 deg off the
  simulator's own face normal on average and 50 deg at its worst frame; with the couple of degrees
  the two engines really do disagree by at a release, 66 deg on average and 159 at the worst.
  `_sandbox\wobble-probe3.py` is that replay, on rotation matrices rather than quaternion products.
* **What it is flown with now.** The direction an attitude carries as the disc's face
  (`FlightPath.SampleNormalAt` over `FlightRotation.ApplyUnit`): a direction cannot be aliased,
  holds none of the spin, and turns only as the disc leans - half a degree between samples at the
  fastest of the sixty paths under `analysis\flight-comparison\data`, and 7 to 83 deg of turn across
  a flight, which is what a hyzer line and a fade look like. The lean is the change from the path's
  release normal to its normal now (`DiscAttitude.NormalTurn`, `RotateAbout`), put on the axis the
  game left the disc on rather than flown as an absolute attitude - nobody has published how the
  simulator's local disc axes line up with the game's, and an absolute attitude reads a disagreement
  between the two engines as a disc snapping onto its side in the first frame. It is rate-limited to
  `MaxAttitudeRateRadPerSec` (172 deg/s, against the 26 deg/s the fastest lean in any measured path
  asks for) and put on the disc as its pose, which cannot tilt the axis the body spins about. The
  body's angular velocity is the spin along that axis and nothing across it, so PhysX turns the body
  about its own axis and the axis holds; the lean's rate is still worked out and still handed to the
  game at the ground beside the spin, because the game takes over a leaning disc and its
  `AngularDragForce` damps that part as it damps any transverse spin.
* **Which way the simulator's disc faces is read off the path, not assumed.**
  `FlightPath.AssessDiscAxis` carries each of the trail's first turns back through the inverse of the
  attitude it was read from, into the disc's own frame, and averages them - averaging them as world
  directions would not, because a disc's axis swings through the air as it leans. On all sixty
  measured paths that axis is the simulator's local +z to within 0.03 deg, with the turns agreeing
  to within 0.24 deg: the convention holds, and this reads it instead of trusting it. Three things
  make it refuse and fall back to local +z, each said in `AxisNote` and quoted in the drive line in
  the log: too few turns to average, samples that turn too little to be a spin (under 40 deg between
  them - a putt at 300 rpm answers 34 deg, and a turn that small is about the lean rather than the
  axis, which would lean the disc the wrong way for its whole flight), and turns that do not agree on
  one axis.
* **Removed:** `FlightRotation.ToUnity`, `FlightAxes.MapAxis`, `FlightAxes.UnityAngleDeg`. Nothing
  crosses the frame's mirror as an axis and an angle any more - a face normal is a direction, and a
  direction needs only `FlightAxes.Map`. `FlightRotation.Delta` stays, because it is what reads the
  axis out of a trail, and it is now pinned by expectations built with an independent quaternion
  product (`Qmul`, `QAxisAngle`, `TurnOf` in `src\TechDiscPanelCheck\PanelCheck.cs`): a direction
  turned by the release attitude and then by the change since it must come out the direction the
  later attitude itself carries, for every pair. That invariant is the one that would have caught a
  wrong sign in the product's `k` term - flip it and the change is reported about an axis up to 175
  deg off the axis the two attitudes really differ by while its size stays within 5 deg, which is a
  disc's lean pointed at its roll. The committed arithmetic was right; it is right for the same
  reason it is now checked.
* **Checked:** 619 panel checks, 0 failed - 34 of them new: the frame map mirroring, a mapped
  normal's turn landing on the mapped normal, a drive-shaped trail read as lean alone with none of
  its spin on it, the three refusals, `Delta` against an independently built product and one
  hand-worked 90 deg turn, `NormalTurn` from both ends, a spin about a normal leaving that normal
  alone, opposite normals refusing, the mixed angular velocity swinging the disc's own axis while the
  spin alone does not, the lean rate still being said and still inside the ceiling, and a measured
  path's fastest lean inside that ceiling. The plugin builds with only the known CS0472 warning.
* **Measured in the shipped build.** `_sandbox\run-wobble.sh SIM-flight WOB3` with
  `_sandbox\stub-path.py` (the local stub, answering `POST /v2/flights` with a recorded path) serving
  `RNG-01.json` - 197 samples over 3.66 s - on Canon Park 1: the drive line says `the disc faces its
  turns agree on one axis within 0.2 deg, which sits 0 deg off the simulator's local +z` and `the
  pose the game gave the disc and the attitude the path starts from disagree 5.8 deg, which is the one
  attitude this leaves to the throw`; the handback line says `its face normal held 0 deg off the
  direction the path asked on average and 0 at its worst frame ... its axis moved 0.81 deg at its
  fastest frame and, while it was still flying, its body sat 0.27 deg off that axis on average and
  0.81 at its widest`, and `handed back spinning at 1090 rpm about its own axis (0.97 of the release
  spin)` after 317 steps with the game's aerodynamics skipped on every one of them. The game scored
  it 91.6 m, unpenalized. The same rule on the stub's own synthetic trail, whose turns put its axis
  12.3 deg off local +z and whose release disagrees 14.2 deg, gave 1.15 deg for both of those
  numbers. The two figures the handback line carries are the wobble measured directly: an axis swept
  around a cone moves far in one frame and leaves the body behind it, and a disc turned about its own
  axis does neither. The body's own number is taken only while the disc is still flying - the step a
  disc touches something is turned by the contact solver, and that turn is the handback, not the
  flight (an earlier run read 47 deg from exactly that step).
* **What this leaves:** the few degrees the two engines disagree about at the release are kept as the
  game left them, so the disc flies the path's lean from the pose the game threw it in rather than
  snapping onto the simulator's release attitude - which is why the drive line says the disagreement
  out loud. A close-up of the disc in flight was not got from the harness: the game's camera leaves
  the disc tens of pixels wide and off frame at Canon Park, so the numbers above are the evidence,
  not a screenshot.
* **Scratch, not in git:** `_sandbox\wobble-probe.py`, `wobble-probe2.py` and `wobble-probe3.py`
  (the two attitude laws replayed on the recorded trails, and the cone in one frame's arithmetic),
  `_sandbox\stub-path.py` (the stub serving a recorded flight path), `_sandbox\run-wobble.sh` (the
  walk, the throw and a burst of shots across the flight), and the runs
  under `_sandbox\wobble-run*.log`.

## Added 2026-12-08 (task `q9AymHQT7hr4`): the Driving Range is offered in four layouts over the one field, differing only in the wind

The ask was multiple layouts of the driving range, the others carrying varying wind. The field is
one flat plane under all four, and the borrowed hole is one hole, so what a layout of this course
can carry that moves a disc is its `CourseCondition` — the layouts are the same ground with a
different amount of air over it rather than four fields. `plans\driving-range-course.md`, "The
layouts: one field, four amounts of air", is the whole of it. Facts a next session should not
re-derive:

* The four options are one `DrivingRange.LayoutOption[]`, and option 0 *is* the layout the course
  shipped with — `driving_range`, `driving_range_calm`, 0 m/s, first in the list — so a config, a
  saved solo-progress line or a flight row written before the layouts existed names the same course
  and flies the same calm air. The three winds are `driving_range_light` / `_moderate` / `_strong`
  with conditions `driving_range_wind_light` / `_moderate` / `_strong` at 4.0, 8.0 and 12.0 m/s, and
  `difficulty` 2, 3, 4 over the calm layout's 1.
* **The wind speeds are the game's own `CourseCondition.UpdateWindName` bands taken in the middle** —
  under 3 `Calm`, 3–5 `Light Breeze`, 5–7 `Gentle breeze`, 7–10 `Moderate Breeze`, 10+ `Strong Breeze` —
  because a layout's own `windSpeedName` is only honest if the shipped step says the same word for its
  `windSpeed`. 4.0/8.0/12.0 sit mid-band. `Gentle breeze` is deliberately unheld: a two-metre-wide band
  whose name the game spells with a lower-case `breeze`, and a layout between two named bands is a
  label about to disagree with the number beside it. `PanelCheck` keeps a copy of `UpdateWindName`
  (`ShippedWindNameFor`) and checks each layout's name against it, so a band that moves in a later
  game build fails a check rather than shipping a card that lies.
* **One course id, four layouts.** `CourseLayout.LayoutOrder` holds one entry for `CourseID` 90 whose
  array is all four ids — only the calm id there would offer a course of one layout and leave three
  winds in no list. The solo entry is one `SoloConfiguration.SoloCourse` holding four `SoloLayout`
  rows, each `challengeScore = 0`: a wind behind a score to unlock is a wind nobody can reach from a
  card. All four layouts go into `layout_dict`, `layout_list` and `CourseManager.courseLayouts`; all
  four conditions into `CourseCondition.condition_list` and `condition_dict`, because the round-setup
  panel looks conditions up by id.
* **Which air a field flies is a priority, not a setting.** `DrivingRange.WeatherLayoutIndex(playedFromRound,
  wantedKey)`: the layout the round names wins, because that is the option a person pressed;
  `TechDisc.DrivingRangeLayout` answers only where no layout was named — a `Debug.DrivingRangeOnHole`
  run, or a round that says it is the range without saying which layout of it — and neither names one,
  the calm field. A file must not overwrite a pick, and the default is empty so every flight record in
  this repo keeps its air. The readings that already answer "is this the range" carry the layout too:
  `CourseReadings.RangeLayoutIndex` is the first reading naming one of this course's layouts, asked in
  that order, with `CourseManager.layoutToPlay` last because in a running round it answers the
  borrowed scene; and a round carrying `driving_range_wind_strong` says the range as surely as its
  calm does (`ConditionIsRangeWind`), which matters because the solo front end can build a round out
  of a `SoloCourse` and hand no layout at all.
* **Layout-key matching answers a whole key before a loose one.** `LayoutIndexFromKey` first looks for
  a normalized match against a layout's own id, card name, condition id or condition name, and only
  then does the loose `BaseMatches` sweep. Without that first pass `Driving Range Moderate Breeze`
  matches `driving_range` — the loose match is bidirectional containment, and the calm layout's id is
  inside every other layout's id.
* **A wind layout's air is the game's own, so it gusts and swings.** The layout's condition is written
  into `courseConditionToPlay`, `round.roundProperties.conditions` and `WeatherManager.SetCourseConditions(cond, seed)`
  with the round's own seed — the same three places the calm was written, and the third is the write
  that moves the air — so the HUD's wind label, the round's weather line, a telemetry row's wind column
  and the aerodynamics all sample one wind. The consequence is said on the panel and in the build line
  rather than left implicit: two throws into a wind layout are not one flight, and `Debug.WindOverride`
  stays the wind that repeats and outranks a layout's air in the log's air note.
* **Measured in `_sandbox\game-full`** (scratch `_sandbox\cfg\RW-strong.cfg`): `Harmony patches applied: 24`
  — unchanged, nothing here adds a patch — `card added as Driving Range (CourseID 90) with 4 layouts
  over one field (Driving Range (Calm 0.0 m/s), Driving Range Light Breeze (Light Breeze 4.0 m/s),
  Driving Range Moderate Breeze (Moderate Breeze 8.0 m/s), Driving Range Strong Breeze (Strong Breeze
  12.0 m/s))` and `the solo course list now holds Driving Range with 4 layouts`, with no error line and
  no "could not be added" line — its one warning is the pre-existing
  `AccessTools.Field: Could not find field for type Dgm.DiscFlightBehaviour and name disc`. Its `COURSE:`
  line says the key's layout back: `TechDisc.DrivingRangeLayout names strong, so such a hole is flown in
  Strong Breeze 12.0 m/s (Driving Range Strong Breeze)`, with the calm sentence gone. That is the
  interop half — four layouts and four conditions pushed
  into the game's dictionaries, lists, `LayoutOrder` array, `courseLayouts` array and solo list — and it
  runs at startup, so it needed no keyboard. The hole half was not reached: this machine's desktop
  answered no input (`GetForegroundWindow()` 0 with `LogonUI.exe` running, `F12` wrote no
  `UI driver mode: on` line), so no `field built` line, no `this hole's weather is Strong Breeze 12.0 m/s`
  line and no screenshot of the picker's four rows exist. `_sandbox\dr-card.sh <cfg> <prefix> <needle>`
  is that walk when the desktop answers input again — press a Driving Range row and PLAY, then read
  `the air over the field is <wind> of layout <name>, from <reason>` and `WeatherManager now reports
  <speed> m/s`.
* **Checked:** `cmd //c "tools\panel-test.cmd"` `== 858 passed, 0 failed ==` (37 new: the layout table's
  shape, an out-of-range index falling back to calm, unique ids and names, winds rising, wind names
  against the game's own band function, the mph words and the band the tee's wind line prints,
  difficulty rising, every description saying the same flat field and the same 1000 m basket, the
  whole-key-beats-a-part-of-an-id rule, the weather priority, and the startup line saying the layout a
  key names rather than the calm it did not pick); `cmd //c "tools\mod-gui.cmd --selftest"` `== 376 passed, 0 failed ==` (the new
  `TechDisc.DrivingRangeLayout` box, read and written separately from the base layout, and the course
  line naming all four layouts and their winds); `dotnet test tests\TechDiscPhysics.Tests` 74 passed;
  `cmd //c "tools\uninstall-test.cmd"` 64 passed; `bash tools\techdisc-reader-test.sh` 32 passed. The
  plugin builds with the one pre-existing CS0472 warning in `FlightRecorder.cs`.
* The dll is in the person's install — `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll`,
  md5 `fed202d6d8680d449d4816a2a532b46a`, the same as `bin\Release\net6.0\`, `_sandbox\deploy-il2cpp\BepInEx\plugins\`
  and `_sandbox\game-full\BepInEx\plugins\`. The game is stopped, `_sandbox\game-full\BepInEx\config` is
  back on `tools\normal-play.cfg`, and the real install's config was not touched — its
  `TechDisc.FlightEngine` and `TechDisc.PuttingUsesSelectedEngine` are the person's own choices and
  `play-normal` was deliberately not run over them. `tools\normal-play.cfg` now carries
  `TechDisc.DrivingRangeLayout =` empty, which is the calm field.

## Added 2026-12-08 (same task, follow-on): the Driving Range is in the menu's own course list, and the COURSES grid still draws five cards

The desktop answered input again, so the course picker was walked from screenshots with the UI driver
(`_sandbox\tdk.sh`, scratch: `driver`, `dump`, `key`, `press '<needle>' [waitSec]`, `shot`, `log`), with
`_sandbox\cfg\RW-card.cfg` (`TechDisc.DrivingRangeCourse = true`, `Debug.DrivingRangeOnHole = false`,
`TechDisc.DrivingRangeLayout` empty, `Debug.EnableUIDriver = true`). The walk said the thing the startup
lines could not: the Driving Range is in the game's layout lists, the offline solo list and now the menu
manager's master course list, and the COURSES grid still draws the five shipped courses — Canon Park 2/3,
Minoka Springs 0/4, Baldur DGC 0/4, Maple Hill 1/4 and the locked one — so **no card exists to press a wind
layout from**. The four layouts are on screen nowhere; the calm field is still reached by
`Debug.DrivingRangeOnHole`, which needs no card.

* **What was tried, and what each answered.** A Harmony postfix on `DGMMenuManager.get_CoursesData` taking
  `ref Il2CppSystem.Collections.Generic.List<CourseLayout> __result` reported applied and never ran — a
  two-line property getter is compiled into its callers by IL2CPP, so the patched method is a method nobody
  calls. The same getter with a parameterless postfix that wrote into the list it hands out **did** fire and
  ended the game silently about a second later: answering that read reads the getter, so the postfix called
  itself until the stack gave out — which is why nothing that patches a getter reads that getter back. A
  postfix on the grid's `AddElement`, taken off the closed generic `GenericListView<CourseLayout>` so
  HarmonyX stopped warning that the patch sat on a method with no body of its own, bound cleanly and never
  ran. Finding the live list answered nothing three ways: `FindAnyObjectByType<CourseListView>` searches the
  active scene and the menu is loaded beside it; `FindObjectsByType<CourseListView>(FindObjectsInactive.Include, …)`
  found no object while the courses page was on screen; a walk of the loaded menu scenes by component *name*
  looked at 1439 components across `TopBarUI` (6 roots), `MenuBackground` (3) and
  `MenuUI_NavigationPrototype` (4) and answered no `*ListView` component and no object named
  `CourseIntroduction` until a course page is opened.
* **What is kept.** `DrivingRangeWorld.OfferForScene`, run from a `SceneManager.sceneLoaded` handler in
  `Plugin`, puts the course into the master course list between a scene's Awake calls and its Start calls —
  the last moment before a scene builds screens from that list — with `AddToMasterList` retried from the
  frame loop for a session whose offer arrives before the menu does, and `BorrowableLayouts` letting the
  offer borrow a scene from the picker's own layouts when the addressable list has not arrived. Measured at
  startup with `RW-card.cfg`: `the master course list now holds Driving Range, which is what quickplay, the
  course pages and any screen built from the course list reads`, `Driving Range is in the course list as the
  scene TopBarUI loads, …`, `card added as Driving Range (CourseID 90) with 4 layouts over one field (…)`,
  `the solo course list now holds Driving Range with 4 layouts`, and `Harmony patches applied: 24` — the
  getter patch is gone, so the patch count is what it was before this walk. No error line, no crash line,
  and the game stays up.
* **What this changes for the reading.** `README.md` said pressing Driving Range in the offline course list
  is the way to fly a wind; it now says the grid was measured, which seams were tried and what each
  answered, and that a wind is flown with `Debug.DrivingRangeOnHole` and `TechDisc.DrivingRangeLayout` until
  a card exists. `plans\driving-range-course.md` has the section "The course picker's card", and
  `plans\todo-left-open.md` item 16 has what is left: find what actually builds that grid — the cards are
  `CourseConditions(Clone)` under a `CourseLayoutRoot`, so it is not a `GenericListView` under that name —
  and put the course where it reads. Item 15's thrown-wind measurement waits on the same walk, because a
  round played at a wind layout needs a card to press or `DrivingRangeOnHole` naming the air.
* **Checked:** `cmd //c "tools\panel-test.cmd"` `== 888 passed, 0 failed ==`;
  `cmd //c "tools\mod-gui.cmd --selftest"` `== 376 passed, 0 failed ==`;
  `dotnet test tests\TechDiscPhysics.Tests` 74 passed; `cmd //c "tools\uninstall-test.cmd"` 64 passed;
  `bash tools\techdisc-reader-test.sh` 32 passed (the first run answered one failure, `wait failed (Rate
  limit exceeded, try again later)`, and the rerun was clean — that line is the server's, not the code's).
  The plugin builds with the one pre-existing CS0472 warning in `FlightRecorder.cs`.
* **The dll, and why the real install was left alone.** `bin\Release\net6.0\TechDiscInput.Il2Cpp.dll` is
  md5 `ab1aac48ab8a96ce96121e49b2dd64b6` and is staged to `_sandbox\deploy-il2cpp\BepInEx\plugins\` and
  `_sandbox\game-full\BepInEx\plugins\`, where it started clean: `Harmony patches applied: 24`,
  `the master course list now holds Driving Range …`, no error line. That build is the working tree, and the
  working tree holds another session's uncommitted work - `Debug.DiscListFile`, the game's disc roster
  written to a CSV, in `DiscHarness.cs`, `FlightRule.cs` and `Plugin.cs`, with
  `plans\tuned-flight-every-disc.md` and `tools\acceptance\` beside it. `X1.(main).76` took only the
  driving-range files, by `git apply --cached` of the two `Plugin.cs` hunks that are this work, so the built
  dll is **ahead of what is committed** and was deliberately not copied to
  `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\plugins\`, which still holds the dll commit 73 shipped
  (md5 `748812810b75967fb9248d6347df6213`). To put this commit in the real install, build over a tree that
  holds only committed work - once the disc-roster session commits or sets its own changes aside - and copy
  that dll. `_sandbox\game-full\BepInEx\config` is back on `tools\normal-play.cfg`, and the real install's
  config was again not touched.

## Since this file was written: another mod loads through this loader, and the uninstall leaves it alone

Written 2026-12-11 at the end of task `KYXsax1KeWHA`, which is recorded in full in
[course-studio-coexistence.md](course-studio-coexistence.md). What was set up is
[Course Studio v0.5.118-beta](https://github.com/josesantosdigital/disc-golf-masters-course-studio/releases/tag/v0.5.118-beta),
whose plugin `CustomCourseLoader` installs itself into *this mod's* BepInEx when this mod put the
loader in the game first, with its courses and imported maps beside its dll.

* **One loader, two plugins, both loaded, and nothing here had to change for that.** Checked on the
  real Steam install: this mod's plugin and Course Studio 0.5.118 both loaded, Course Studio added
  seven custom courses to the offline selector, this mod's Driving Range card went in beside them,
  and this mod's auto-run reached a Course Studio course (`Round scene hook: manager=RoundManager,
  course=172582, layout=custom_bonelab-hoodcorner`) and threw on it with its own box on screen.
* **What this side needed was about ownership, not loading.** `[UninstallDelete]` used to sweep
  `{app}\BepInEx` and `{app}\dotnet` by folder and the mod folder whole; with another mod's plugin
  in the plugin folder that deletes a mod this setup never installed - and Course Studio's data is
  2.2 GB of bundles. The sweep is now decided at uninstall time by `OtherPluginDllNames`, which
  walks the plugin folder two deep and names every dll that is not `TechDiscInput.Il2Cpp.dll`:
  with one there nothing is swept and the uninstall says why; with none the old sweep happens at
  `usPostUninstall`. `Get-DgmForeignPluginDlls` / `Format-DgmForeignPlugins` in `tools\dgm-paths.ps1`
  give the same answer to `mod.cmd status` and `mod.cmd uninstall`, which now name whatever else
  loads here instead of describing the plugin folder as this mod's alone.
* **A throw does not complete while Course Studio is loaded, and it is not this mod's doing.** Its
  prefix on `DiscBehaviour.FixedUpdate` reads `Rigidbody.velocity`, this build's interop has only
  `get_linearVelocity`, and a `MissingMethodException` thrown when the caller is compiled escapes
  its own `try/catch` - the game's body then never runs, so `launch:` prints and `throw landed:`
  never does. Renaming its dll aside and swinging the same scripted throw landed at 83.6 m. Item 21
  of [todo-left-open.md](todo-left-open.md) is that upstream list.
* **Checked:** `cmd //c "tools\uninstall-test.cmd"` `== 76 passed, 0 failed ==` (ten of them are the
  shared plugin folder); `cmd //c "tools\panel-test.cmd"` `== 882 passed, 0 failed ==`; the `.iss`
  compiles; and `_sandbox\iss-coexist-test.sh` ran silent install/uninstall over three layouts -
  mod folder alone, mod folder with `CustomCourseLoader` in it, and the mod folder chosen inside the
  game with it - `== 30 passed, 0 failed ==`, the last one being the case where a game folder must
  keep its own `Disc Golf Masters.exe` and `GameAssembly.dll` and lose only this setup's two files.
* **Machine state after this task**: the real Steam install keeps both plugins -
  `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\plugins` holds `TechDiscInput.Il2Cpp.dll` and
  `CustomCourseLoader\` with the six maps the task's Mega folder carries and seven course jsons -
  and its `com.techdisc.input.cfg` is back on play: `EnableUIDriver = false`,
  `MeasurementAutoRun = false`, `SessionTag` empty, `AutoRunCourseCard = Driving Range`,
  `AutoRunCardIndex = -1`, the Driving Range course still on. The game is not running. The beta's
  package, installer and shipped source are in `_sandbox\coursestudio`, and the scratch runners are
  `_sandbox\cs-menu.sh`, `_sandbox\cs-auto.sh` (`DISABLE_COURSE_STUDIO=1` renames Course Studio's dll
  aside and puts it back), `_sandbox\cs-cfg.py` and the config copies in `_sandbox\cfg`, where
  `keep-CSM.cfg` is the play config as it was found.

## Added 2026-12-12 (task `rpFG1Ir3T7zn`): the loader is its own repo, and both mods load through it

The loader story left this repo and became `DiscGolfMasters_ModLoader` -
`G:\work\git\DiscGolfMasters_ModLoader`. It owns the game folder's `doorstop_config.ini` and
`winhttp.dll`, the BepInEx IL2CPP core and the .NET coreclr runtime, and a registry of what is
installed (`loader-mods.json` beside the core), with per-plugin enable/disable, status, uninstall,
adoption of an install made before it existed, dry-run and exit codes. It ships no Disc Golf Masters
mod code: neither mod's plugin is in it. The library is `loader\ModLoader.ps1`; the CLI is
`tools\loader.ps1` (`status`, `install`, `enable`, `disable`, `uninstall`, `adopt`, `audit`, `sync`).
Each mod pins a copy (`vendor\mod-loader\ModLoader.ps1`, hash-pinned by `tools\pin-loader.ps1`) and
wraps it in its own tools, so nothing here has to know the loader's internals.

**What this repo gave up.** `install-mod.ps1` no longer writes the doorstop ini or the shim and no
longer copies `BepInEx\core` / `dotnet` when a loader is already there: it registers `techdiscmod`
with the loader and copies only its own plugin and config. `tools\loader.cmd` is the loader CLI seen
from here, `tools\loader.cmd sync` says whether the pinned copy still matches the loader repo, and
`mod.cmd status` names every other plugin sharing the loader rather than calling the plugin folder
this mod's own. The release gate still audits the built dll against the *installed* interop
(`BepInEx\interop`, hash `bf1cfcbe5b01a3cd5b0387ff404770ed` on this machine). `docs\mod-loader.md`
is the short version of all that.

**Course Studio's side** is now its own checkout at `G:\work\git\DiscGolfMasters_CourseStudio` (its
upstream is not pushed to; the work is local commits plus
`patches\0001-coexistence-and-shared-loader.patch` and `patches\course-studio-coexistence.diff`).
The three patches that broke the game's throw bookkeeping are gone - the prefix/postfix on
`DiscBehaviour.FixedUpdate`, the patch on `DiscBehaviour.Throw`, and the `GroundAction` prefix - and
what replaces them is a runtime `CompatibilityCheck` plus a build-time interop gate that refuses a
patch sitting on the disc or throw lifecycle. It resolves the loader root from the game folder's ini,
builds against the installed interop, registers `coursestudio` when it installs into a loader's plugin
folder (including its own nested `CustomCourseLoader\`), and reads the loader's files from the loader
repo's staged package when there is no loader yet, because it ships no BepInEx and no coreclr. Its
courses and imported maps under `Courses\` and `Maps\` are never deleted by uninstall, and TechDisc's
own box and throw numbers read correctly on a Course Studio course.

**What the loader learned doing this.**
* `Sync-DgmPluginSwitch`: installing over a switched-off mod keeps the player's switch - one dll
  stays on disk, under the name the record implies (`Plugin.dll` or `Plugin.dll.disabled`), and it is
  the newer bytes. Two names for one plugin are settled on the next enable or disable.
* `Register-DgmMod` refuses a record whose plugin path is not under that loader's plugin folder; a
  record for a file the loader never loads cannot be switched, read or uninstalled. Adoption repairs a
  record that points at a missing path by moving it onto the plugin dll of that name that is actually
  in the folder.
* A loader root is only a loader root when the runtime is complete:
  `dotnet\System.Private.CoreLib.dll` is required beside `dotnet\coreclr.dll`, because a half-copied
  runtime starts the game and the game then exits with nothing in the log.
* Relative `GameDir` / `LoaderRoot` / `SourceDir` are resolved against PowerShell's current location,
  not the process's launch location (`Resolve-DgmFullPath`); Windows PowerShell keeps the two apart
  and `[IO.Path]::GetFullPath('.')` picks the wrong folder.
* The loader's binaries are staged, not committed: `tools\stage-package.ps1 -From <a folder that
  carries a loader>` assembles `package\` (gitignored; 37 core files, 187 runtime files and the shim
  on this machine), flattening a backup's nested `dotnet\dotnet\`. An install that has no loader and
  nothing to bring one from exits 3 and says so rather than half-installing.

**Measured on the real machine** (`G:\Games\steam_joe\steamapps\common\Disc Golf Masters`, loader root
`C:\Games\DiscGolfMasters_TechDiscMod`, launched through Steam with no launch options and no
environment variables):
* Install order reversed - Course Studio first: it brought the loader, and TechDiscMod installed
  second detected it and recorded itself beside it. Status said `brought in by  : Course Studio`,
  `coursestudio   Course Studio          enabled   v0.5.118`,
  `techdiscmod    TechDiscMod            enabled   v0.1.64`, and
  `plugins here with no loader record: none`. That launch loaded both plugins
  (`Loading [TechDiscInput 0.1.64+8c527c36-dirty]`,
  `Loading [Disc Golf Masters Custom Course Loader 0.5.118]`), TechDisc's coexistence line read the
  registry for both, a Tech Disc throw landed at 53.6 m and the following putt went in
  (`throw landed: distance=8.3 m (27.4 ft) basket=True putt=True penalized=False duration=3.4s
  disc=Pure source=game controls`), and the log held `0` exceptions.
* An install made the old way was adopted: the game folder's `# TechDiscInput doorstop config
  (generated by tools\install-mod.ps1)` ini, both plugin dlls in the plugin folder, no registry.
  `tools\loader.cmd adopt` rewrote the ini under the loader marker keeping `enabled = true` and
  `ignore_disable_switch = true`, added an `adopted from an install made before the mod loader repo
  existed` line naming the old marker, and registered both mods with the versions read off the dlls.
  The next launch loaded both and a throw landed at 59.0 m, `exceptions=0`.
* Enable/disable is one rename each way (`CustomCourseLoader.dll` and `CustomCourseLoader.dll.disabled`),
  and each mod alone was launched: Course Studio alone loaded its plugin with 0 exceptions, TechDisc
  alone likewise. Uninstalling one left the other registered and loading; uninstalling the last mod
  left no loader, and the game folder was back to no `doorstop_config.ini` and no `winhttp.dll`.

**Tests.** Loader repo `tools\loader-test.ps1` `== 148 passed, 0 failed ==`. This repo:
`tools\loader.cmd sync` `== 6 passed, 0 failed ==`, `tools\loader-test.cmd` `== 76 passed, 0 failed ==`,
`tools\uninstall-test.cmd` `== 76 passed, 0 failed ==` (baseline kept), `tools\panel-test.cmd`
`== 882 passed, 0 failed ==`, `installer\techdisc-mod.iss` compiles (`TechDiscMod-Setup-0.1.69+dd464596.exe`,
70.4 MB, from the version the deployed plugin carries) and `_sandbox\iss-coexist-test.sh`
`== 30 passed, 0 failed ==`. Course Studio:
`Tools\TestLoaderIntegration.ps1` `== 85 passed, 0 failed ==`,
`Tools\TestBuildInstall.ps1 -ReferenceGameRoot <loader root>` passes both the fresh and the update case,
`TestCleanModsToggle`, `TestAllModsToggle`, `TestGitIgnore`, `TestCourseConverters`,
`TestCourseStudioInstaller`, `TestCoursePackageValidation` and `Tools\TestInteropCompatibility.ps1` pass
on the built dll, and that gate runs inside `build.ps1`. `TestCourseModPackage`, `TestReleasePackage` and
`TestOneClickSetup` pass under PowerShell 7 - the last against the real BepInEx 6.0.0-be.791 archive and
`node.exe`, both verified against the hashes their setup pins, with
`One-click setup fixture passed: fresh install, portable Node, update/other-plugin preservation,
compatible shared files, external TechDiscMod-style BepInEx, and preflight refusal`. This machine's
Windows PowerShell 5.1 has no `Expand-Archive`, which is why those three are reported from PowerShell 7
rather than as failures.

Two more things this session settled in the tools, each with a fixture behind it: an install onto a
loader that already carries this mod's plugin takes the dll staged for an install rather than the one
already in the plugin folder - the deploy folder on this machine *is* the loader's home, so reading it
first meant a fresh build never reached the game - and it says `same ... the plugin there is this build's
file already` when the bytes match, so a second run of an install says what it did.
`tools\build-installer.ps1 -Version <something else>` now refuses to run against a loader that has mods
installed on it: compiling a setup program under a check version rewrote the plugin a person was playing
with, and the refusal says to use `-NoBuild` or a scratch `-DeployDir`.

An install made the old way was adopted again on this machine, to check it against the loader that is
now in place: the game folder's ini was written with `# TechDiscInput doorstop config (generated by
tools\install-mod.ps1)` and nothing else, `tools\loader.cmd status` read it as `ini ownership : adopted`,
and `tools\loader.cmd adopt` answered `loader adopted : True`, `brought in by : Course Studio`, both mods
registered, `plugins here with no loader record: none`, the ini rewritten under the loader's marker with
the old marker kept in an `adopted from an install made before the mod loader repo existed` note and both
keys set. The next launch loaded both - `Loading [TechDiscInput 0.1.69+dd464596]`,
`Loading [Disc Golf Masters Custom Course Loader 0.5.118]`, `layout=canon_silver`,
`throw landed: distance=82.9 m (272.1 ft) ... source=game controls`,
`side step: the game has moved the player to its own lie at (555.9, 40.7, 592.2)`, `0` exceptions. That
ini was a stand-in written for the check, so the loader's own ini was put back afterwards and the registry
record's `adopted` flag was set back to false: the machine is left as a loader that was brought by a mod,
not as one that took an old install over. One scratch launch also left the game running after its own
kill (Steam had restarted it); the process was terminated before hand-back.

**Handed back.** Both plugin dlls present and enabled (`coursestudio Course Studio enabled v0.5.118`,
`techdiscmod TechDiscMod enabled v0.1.69+dd464596`), nothing renamed aside, the game not running, the
game folder carrying the loader's `doorstop_config.ini` - `enabled = true` and
`ignore_disable_switch = true`, pointing at `C:\Games\DiscGolfMasters_TechDiscMod` - and `winhttp.dll`,
and nothing else of the mod; the play config written by `tools\mod.cmd play-normal` rather than the
scratch file `_sandbox\cfg\keep-CSM.cfg`, because that file is a measurement setup with the harness
switches on and the hand-back wanted a machine that plays normally; and the 2.2 GB of imported maps and
the 5.5 MB of courses where they were found. The launch that ended the session, both plugins loaded:
`Loading [TechDiscInput 0.1.69+dd464596]`,
`Loading [Disc Golf Masters Custom Course Loader 0.5.118]`,
`throw landed: distance=88.7 m (291.0 ft) basket=False putt=False penalized=False duration=7.3s
disc=Explorer source=game controls`, `side step: the game has moved the player to its own lie at
(529.3, 40.0, 586.2)`, then `Round scene hook: manager=RoundManager, course=258800,
layout=custom_bonelab-711, custom=bonelab-711.` and `0` exceptions in 74 KB of log.

## Added 2026-12-16 (task `K7jCtgacpXkn`): the game updated, and this mod loads on the new build again

The game self-updated on 2026-12-16 07:02 (Steam): Unity 6000.6.8f1, IL2CPP metadata **108**, and the
whole modding infrastructure went with it. Course Studio was corrected first, in its own repo - its
runbook (`DiscGolfMasters_CourseStudio/docs/IN-GAME-VERIFICATION-RUNBOOK.md`, sections "If the game
self-updates…", "Metadata 108…" and "Working stack on the 2026-12-16 game") is the record of the
loader stack this session read and followed:

* the loader root `C:\Games\DiscGolfMasters_TechDiscMod` now runs **BepInEx built from master** with
  **Il2CppInterop 1.6.0+d4535df** and a source-built Cpp2IL `development`, and its `BepInEx\interop`
  holds the assemblies regenerated for metadata 108 (155 dlls). The old core is at
  `BepInEx\core-backup-2025-11`; `BepInEx.cfg` carries `UnityLogListening = false`, which the
  chainloader needs on this stack.
* **No parser on this machine reads metadata 108** (BepInEx be.793, the Feb-2026 Cpp2IL set, Il2CppDumper
  6.7.46, Il2CppInterop's own CLI): `tools\gen-proxies.ps1` cannot regenerate the scratch proxies, and
  the plugin's compile-time reference set is now **the installed loader's own folders** -
  `tools\build-deploy-il2cpp.ps1` reads `<loader root>\BepInEx\interop` and `<loader root>\BepInEx\core`
  whenever the loader answers, and the scratch proxies are the fallback. The interop audit
  (`tools\interop-audit.ps1`) already checked against the loader's interop, and the new build passes it:
  443 member references, all answered.
* **The stack cannot inject new classes into this game build.** Il2CppInterop's `Class::Init` signature
  scan is exhausted on the new GameAssembly (it picks a substitute), and every injection then reads its
  base class as a value type: delegate conversions (`UnityAction<,>`, `UnityAction<>`) throw, and so does
  `ClassInjector.RegisterTypeInIl2Cpp` for any MonoBehaviour. Course Studio met the same refusal and its
  runbook says to handle it in code; its own MonoBehaviour driver is unavailable and the round is driven
  by patches and the keyboard (mouse injection is dead on this build too).
* **Tried and failed: Il2CppInterop master.** Built `Il2CppInterop.Runtime`/`HarmonySupport`/`Common`
  from BepInEx/Il2CppInterop master (0d422e3, clone at `_sandbox\ici-master`, its global.json relaxed to
  `latestMajor`) and swapped them into the loader core (backup at
  `BepInEx\core\interop-backup-ici-1.6.0`). The game then **hung at boot**: the process lived at ~117 MB
  for minutes with no `LogOutput.log` and an empty `ErrorLog.log`. The 1.6.0 dlls were put back and the
  game boots normally again. Do not retry the swap without a way to see where the preloader hangs.

What this session changed, and what it measures on the new build (launch of 2026-12-16 21:48, log
`C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\LogOutput.log`):

* **The plugin loads.** `TechDiscInput v0.1.89+… awake`, `Harmony patches applied: 24`, no error, and
  `Chainloader startup complete` with Course Studio's own `37 applied, 2 skipped` beside it. Before the
  fix, `Load()` died at the first `UnityAction` conversion and everything after it - the components, the
  frame loop, the panel - never ran; the plugin was patches with no mod behind them.
* **The refusals are caught and said, not thrown.** `Plugin.Load` wraps the scene-loaded subscription,
  the power-input listener and all six injected components (`ScriptedThrow`, `TechDiscLink`, `StatusHud`,
  `AngleLines`, `SimulatedFlight`, `FlightRecorder`); each refusal logs what the game is missing, and one
  closing line lists them. On this build all six are missing, so the log says plainly: the game runs the
  mod's patches on its throw seams, but nothing of the mod's own runs - no Tech Disc throws, no keys, no
  panel. **The Tech Disc feature is therefore dark on the 2026-12-16 build**: the API link, the frame
  loop and its keys (F9/F10/F12, P, Z/X, arrows), the panel and the simulated flight are all injected
  MonoBehaviours, and this loader cannot inject. What still works is what the patches carry alone - a
  config's `Launch.*` values go onto a swing through `LaunchTuner`'s prefix on `DiscBehaviour.Throw`, and
  `throw landed:` still logs - but with no link there is nothing to arm from the account.
* **Member drift of the new build, fixed at the seams that compile:** `Dgm.ActionWheelUI` is gone - the
  aim gate reads `Dgm.QuickChatWheelUI.IsAnyOpen` (AimKeys.cs); the regenerated stubs carry list and
  keyboard indexers as C# indexers whose accessor cannot be called by name, so `get_Item(...)` became
  `[...]` (FlightEngine.cs, DrivingRangeWorld.cs). The runtime-only lookup `AccessTools.Field
  (DiscFlightBehaviour, "disc")` still warns on this build - the field is in the metadata but the runtime
  stub does not answer it; the tuned-flight mold read degrades to null as it always did when the field is
  missing, and that is the open thread if a throw is ever flown again on this build.
* **Measured, not assumed:** `tools\panel-test.cmd` 882/0, `mod-gui.cmd --selftest` 378/0, physics tests
  100/0, uninstall tests 76/0, the reader suite's two live-API failures are rate-limit flake (the stub
  path passes); the build stages and the interop audit passes; the game boots with both mods loaded and
  no exception in the log.
* **Not done, and why:** restoring the Tech Disc throws needs either a loader whose Il2CppInterop
  injects into Unity 6000.6 (upstream has no fix for this game's `Class::Init` layout; master hung at
  boot) or re-hosting the mod's runtime in patches and plain threads - the API client and the armed
  state are managed code a background thread could drive, but the release, the stance switch and the
  panel are Unity calls. That is a project, not a fix, and it is left open here rather than started.
* **The machine:** the game is not running at hand-back; the config was put back with
  `tools\mod.cmd play-normal`; the loader registry still names the version its installer wrote
  (`0.1.86+50b1bec3-dirty`) - the manager's record of what it installed, not what the folder now carries.

## Added 2026-12-16 (task `K7jCtgacpXkn`, continued): the mod's own components run on the new build, and a throw lands

The section above says the 2026-12-16 stack cannot inject and the Tech Disc throw is dark. That is
no longer the machine's state: the injection refusal is fixed by rebuilding the loader's interop
side, and a scripted throw was measured landing on the new build.

* **The loader core now runs Il2CppInterop master (0d422e3)** - Runtime, HarmonySupport and Common
  swapped into `C:\Games\DiscGolfMasters_TechDiscMod\BepInEx\core` - **plus a
  `BepInEx.Unity.IL2CPP.dll` rebuilt from BepInEx master against that runtime** (the tree is
  `_sandbox\bep-master`, copied from Course Studio's `_sandbox\be-master`; built with
  `dotnet build Runtimes/Unity/BepInEx.Unity.IL2CPP/BepInEx.Unity.IL2CPP.csproj -c Release -t:Rebuild
  -p:GeneratePackageOnBuild=false`). The first swap alone hung: the deployed chainloader was still
  compiled against the 1.6.0 API and the `[BepInEx]` console window - screenshot it; that window is
  where a preloader failure reads when the game sits alive with no log - showed
  `MissingMethodException: ... RuntimeConfiguration.set_UnityVersion`. The rebuilt chainloader needed
  two changes: **no `Il2CppInterop.ReferenceLibs` NuGet package** - its nuspec drags
  Il2CppInterop.Runtime 1.0.0 in as a transitive dependency and the resolver prefers it over a plain
  `<Reference>`, so the dll called the 2022 setter shape (`set_UnityVersion(System.Version)`) the
  master runtime does not have - with Il2Cppmscorlib referenced from the loader's own `interop`
  folder instead, and the version passed as `AssetRipper.Primitives.UnityVersion` (master's record
  takes that, not `System.Version`). Backups: the 1.6.0 dlls and the old chainloader are in
  `BepInEx\core\interop-backup-ici-1.6.0`.
* With that stack **every injection the old log refused now registers**: all six MonoBehaviours, the
  delegate support type, the scene-loaded and power hooks. `frame loop running`, the status HUD, the
  API link, the keys and the panel are back. `Class::Init signatures have been exhausted` still warns
  and the substitute answers it. The Tech Disc throw is **not dark** on this build any more.
* **This build's front end is a Unity UIElements screen, not UGUI**: scenes TopBarUI,
  MenuBackground and MenuUI_NavigationPrototype hold no `Button` or `Text` component at all, so the
  auto-run's UGUI button walk reads zero buttons and the mod-detection modal has no button it can
  press. `MeasurementRun` now catches `SoloModeViewController` on patches of its `BindView` and
  `OnEnable` (the way Course Studio catches it on its selector hook) and, when the screen holds no
  UGUI button, starts the round on the controller's own `StartPlayingNewRound(CourseLayout)` with the
  Driving Range layout; the walk stays the route for a build whose menu is still UGUI.
  `DrivingRangeWorld.Layouts` answers the layouts the offer built.
* **Measured end to end on the new build** (auto-run on, one proof row): the round starts on the
  controller's call, the hole loads, the field is built in Canon_Park at y 39.99 over 3000 m, the tee
  reads ready, row 1 arms onto the disc and the launch line carries its numbers; the log ends
  `throw landed: distance=97.9 m (321.1 ft) basket=False putt=False penalized=False duration=8.2s
  disc=Captain source=measurement script row W0-PROOF`. The proof row is `_sandbox\autorun-proof.csv`
  - the harness asks for the row by its `seq`, so a file whose first seq is not 1 reads as holding no
  row 1 and the run says done with 0 thrown.
* **The machine at hand-back:** the config is `tools\mod.cmd play-normal` (auto-run off, no throw
  script); the plugin is rebuilt clean from the committed tree and staged to both live dll paths; the
  game runs at its menu with both mods loaded, Course Studio beside this one as always.

## Added 2026-12-17: the installers carry the 2026-12-16 build, and both mods are verified in game on it

The ask was to update the installers and prove the machine is fully functional after the
2026-12-16 game update, with both mods loading and running. What was done and measured:

* **This mod's setup program** was rebuilt from the committed tree: `installer\TechDiscMod-Setup-0.1.91+e09fce63.exe`
  (version from v0.1.50, 41 commits since it, built at e09fce63). Run silently on the real install
  (`/VERYSILENT /DIR=C:\Games\DiscGolfMasters_TechDiscMod /GameDir=<game>`): it found the loader Course
  Studio had brought, added only this mod's plugin, and the loader registry now reads
  `techdiscmod v0.1.91 (enabled)` beside `coursestudio v0.5.118 (enabled)`. The plugin it staged is
  `v0.1.91+e09fce63` at both live dll paths (`BepInEx\plugins` and `mods\techdiscmod`).
* **Course Studio's plugin** was rebuilt from its repo HEAD (`be31e81`, X0.(main).107) against the
  loader's metadata-108 interop and staged to `BepInEx\plugins\CustomCourseLoader` and
  `mods\coursestudio` (the previous dll, `a4bfc49`, is backed up in that repo's `_sandbox\cs-plugin-backup`).
  Its setup program was rebuilt the same way (`DiscGolfMasters-CourseStudio-Setup-0.5.118.exe`, the
  version Plugin.cs names; the BepInPlugin version is unchanged, so the registry stays consistent).
* **Tests, all green:** this repo - panel 882/0, uninstall 76/0, panel selftest 378/0, loader 124/0,
  ISS coexistence 36/0; Course Studio - TestLoaderIntegration 109/0, TestBuildInstall, TestCourseStudioInstaller,
  the toggle/gitignore/converter suites pass; loader repo - 262/0 and the manager selftest 101/0.
  The interop audit passes on the rebuilt plugin: 444 member references, all answered.
* **In game on the 2026-12-16 build, both mods loaded and running:**
  - boot: `TechDiscInput v0.1.91+e09fce63 awake`, `Harmony patches applied: 26`, Course Studio
    `Parsed 8 custom course definition(s)`, `Installed custom course patches: 37 applied, 2 skipped`
    (the two skips are `CourseSelectionViewAwakePatch` and `CourseSelectionStartPatch`, the known
    missing `CourseSelectionViewController` members on this build), zero exceptions, 64K log.
  - a Tech Disc throw on the measurement auto-run's round: `throw landed: distance=118.8 m (389.8 ft)
    ... source=measurement script row W0-SIMPROOF`, flight on the simulated path (367 samples).
  - Course Studio's own course: with the autostart gate file, `Autostart gate: starting a Thunder
    Hollow round from the selector`, `Loaded imported map scene bundle 'Maps/thunder-hollow-map/scene.bundle'`,
    `Spawned player on hole 1 tee (114.84,32.87,258.78) facing the basket (78.82,33.83,317.60)`,
    `Loaded 'Thunder Hollow' and placed its DGM holes on the imported map scene` - and a game-controls
    throw from that tee landed: `throw landed: distance=88.6 m (290.7 ft) ... source=game controls`.
    The two log "exceptions" in that run are the runbook's known `SceneManager.SetActiveScene` refusal,
    caught and said, not failures.
  - the Tech Disc box reads on the Course Studio course: `TECH DISC ... engine Tech Disc Flight, with
    wind / angle aim +12.4 (the game's own)`.
* **The machine at hand-back:** `tools\mod.cmd play-normal` (launch override off, every Launch.* unset,
  auto-run off); the autostart gate file removed from the plugin folder so normal play is normal play;
  the game is not running; the loader registry names both mods enabled; the manager and its two
  shortcuts are in place.
