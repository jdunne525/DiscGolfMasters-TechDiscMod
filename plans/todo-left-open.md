# Left open — no on/off switch, an installer a player runs, a panel that scrolls

Written 2026-11-28 for task `ZcQT6oC2hZGm`, updated 2026-11-29 after task `9gw0gdMGyfGR`
closed most of it, again 2026-11-30 after the left-handed throws of
[techdisc-lefty-throws.md](techdisc-lefty-throws.md) were measured (item 6 below), and again
2026-12-06 after the Driving Range card was played from the front end (item 11 below), and again
2026-12-08 after task `9_yMW_XRH6wA` answered the "always use selected engine" report
(item 14 below), and again 2026-12-11 after Course Studio was set up on this mod's loader
(item 21 below). The record
of what was built and measured is
[handoff-next-session.md](handoff-next-session.md), sections "Since this file was written:
one build target, an installer, and a window that scrolls" and "…no on and no off, and the
panel is what the installer is for".

## Done and verified (so nobody re-does it)

* Demo/Mono support removed: `src/TechDiscInput/`, `tools/build-deploy.ps1` deleted, Steam app
  `4196270` gone from the tree, docs corrected; a folder with no `GameAssembly.dll` is refused.
* `tools\dgm-paths.ps1` — one Steam lookup for the scripts; `ModPaths.cs` and the installer's
  Pascal follow the same rules.
* `tools\build-installer.cmd` → `installer\TechDiscMod-Setup-<version>.exe` (~70 MB, in the repo's
  installer folder next to the `.iss`, and gitignored — it is built from this repo, not committed),
  compiled with Inno Setup 6.7.4 at `_sandbox\innosetup\`. The version is worked out by
  `tools\mod-version.psm1` from the release tag, the commits since it and HEAD's hash. Re-run
  `cmd /c tools\build-installer.cmd` after any change to `tools\` or `src\TechDiscModGui\` — the
  payload is staged from the working tree.
* **The payload is flat and checked.** `dotnet\*` and `BepInEx\core\*` are copied into the staged
  `mod\` folders (a folder copied into an existing folder nests one level and hides `coreclr.dll`
  from the path the ini names), and the build refuses to compile unless `winhttp.dll`,
  `BepInEx\core\BepInEx.Unity.IL2CPP.dll`, `dotnet\coreclr.dll`, the plugin dll and its config are
  where the written ini points.
* **The mod has a folder of its own.** `C:\Games\DiscGolfMasters_TechDiscMod` is the default
  (`UsePreviousAppDir=no`, so an older install's folder is not handed back), the game folder is
  chosen on its own page and gets only `winhttp.dll` and the ini that points at the mod's folder,
  and `<mod folder>\TechDiscMod\game-folder.txt` records which game was wired — which is what
  `ModPaths.RecordedGameDir` and `Get-DgmRecordedGameDir` answer from when Steam's records say
  nothing. A mod folder chosen inside the game still works: the shim is not copied twice, and no
  folder is ever deleted by folder when it is the game's - its own two files go by the install log,
  file by file. **Changed 2026-12-11:** `{code:ModFolderToDelete}` is gone, and `{app}\BepInEx` and
  `{app}\dotnet` are no longer listed here at all. `CurUninstallStepChanged` asks at the start of the
  uninstall whether another mod's plugin dll sits in this loader's plugin folder - Course Studio
  installs itself into it on purpose, with its courses and imported maps beside its dll - and with
  one there nothing is swept, only the files this setup wrote go; with none there `BepInEx`,
  `dotnet` and the mod's own folder are swept at `usPostUninstall`, which is what the old
  `[UninstallDelete]` lines did for the interop assemblies, type cache and logs a launched game
  writes into `BepInEx`. See [course-studio-coexistence.md](course-studio-coexistence.md).
* **Installed means loaded.** Every writer of `doorstop_config.ini` writes `enabled = true`; there is
  no enable/disable verb left in the panel or the installer, and `mod.cmd enable|disable` only point
  at `install`, `uninstall` and `play-normal`.
* **The installer a player runs, verified against `_sandbox\game-full`** (a copy of the real install):
  silent install into `C:\Games\DiscGolfMasters_TechDiscMod` with `/GameDir` naming that game, the
  game folder left with exactly the two files and an ini pointing at the mod's folder, the game
  launching to `frame loop running` with `Harmony patches applied: 8` and the link listening, the
  installed panel and installed `mod.cmd status` answering about that game through the record file,
  and the uninstall taking it all back out — the mod's folder whole, including what a launched game
  wrote into `BepInEx`, and the game's two files. Driven through the wizard too: the
  Desktop-shortcut task ticked by default and the finish page's "Open the Tech Disc control panel"
  ticked by default, with Finish starting the panel on that folder.
* **The panel scrolls, and every way of scrolling is measured**: wheel (clamped both ends), wheel
  inside the log vs over a label, `PageUp`/`PageDown`/`Home`/`End`, the scrollbar thumb dragged, and
  arrow keys left to the focused control. `_sandbox\scroll-measure.ps1` does it, and `--selftest` is
  117 checks including the wheel and key arithmetic and the mod-folder install's record file.
* `tools\install-mod.ps1` / `tools\uninstall-mod.ps1` have `[CmdletBinding()]` and `-DryRun`; a fresh
  install writes `enabled = true`, and a `doorstop_config.ini` without this mod's marker is refused
  unless `-Force`.
* The version is read from `<Version>` in `src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj` and
  passed to ISCC; `techdisc-mod.iss` refuses to compile without it.
* README.md is the player's document (install, first launch, token, playing, uninstall) with the
  `img/` images in it; `img/CfgtoolScreenshot1.png` is a capture of the panel as it ships — re-shot
  2026-12-09 from the panel this release's payload carries, at the window height a person lands on,
  so it shows the five engine options and the boxes below them. `img/screenshots_a.png` is still the
  older in-game draw (item 4).
* **The release is built and loaded.** `installer\TechDiscMod-Setup-0.1.43+91579a4b.exe` (70.4 MB),
  built at `91579a4` with `cmd /c tools\build-installer.cmd`: the version `0.1.43+91579a4b` came from
  `v0.1.0` plus the 43 commits since it, the plugin the payload carries is stamped the same string,
  and the tag `v0.1.43` is cut at that commit, so the next build counts from 43. Its config is
  `tools\normal-play.cfg` — the game's own engine selected, the launch override off, every harness
  switch off, no wind named, no file path from this machine, no token — whatever this machine's own
  install holds. At that commit: `tools\panel-test.cmd` 888 checks, `tools\mod-gui.cmd --selftest`
  376, `tools\uninstall-test.cmd` 64, `tools\mod-version.cmd -selftest` 19,
  `bash tools\techdisc-reader-test.sh` 32 and `dotnet test tests\TechDiscPhysics.Tests` 100, all
  passing. Then the deployed build was loaded in the Steam install this machine plays on:
  `TechDiscInput v0.1.43+91579a4b awake`, `Harmony patches applied: 24`, `frame loop running`,
  `WHICH ENGINE FLIES A DISC: the game's own physics engine exactly as installed
  (TechDisc.FlightEngine = BaseGameEngine) … (TechDisc.AlwaysUseSelectedEngine is off)`,
  `DEBUG CONTROLS ON`, the Driving Range offered in its 4 layouts, telemetry and the measurement
  script off, the play token read from its own file and the API connected. What was committed after
  that commit is documents and a scratch-run path only — README's version paragraph naming the tag
  it reads, the plans and the two tool comments naming it, a fifth step in the wizard's own
  `install-notes.txt` on the Driving Range card, and `tools\drive-to-hole.sh` reading the log of the
  game it starts — so nothing the setup program carries changed, and those ride in the next build.
* **Every disc this account owns is tuned and thrown** (`plans\tuned-flight-every-disc.md`). Nine molds
  from the bag, 33 rows on the Driving Range, worst row 8.17 m of carry and 6.89 m sideways against
  each disc's own TechDisc flight; the accepted three discs stay inside their own 5 m. The tuning is
  `analysis\tuned-physics\tuned-flight-all-discs.cfg` — accepted class tables, the law for a disc nobody
  threw, and a header per thrown disc — and `analysis\tuned-physics\all-discs.md` says what was measured,
  written by `tools\acceptance\all-discs.py` from committed files. `tests\TechDiscPhysics.Tests\RosterTests.cs`
  asserts the gate from those files. The wind is measured as tuned-against-untuned in
  `analysis\flight-comparison\wind-roster.md`, because the TechDisc API answers still air.

## Still open

1. **Closed 2026-12-07: the setup program was run against the real Steam install.** This machine
   plays on that install now. `<game>\doorstop_config.ini` carries
   `# TechDiscInput doorstop config (written by TechDiscMod-Setup 0.1.31+6cae3f8a)` and points at
   `C:\Games\DiscGolfMasters_TechDiscMod`, `<game>\winhttp.dll` is the loader beside it, and
   `<mod>\TechDiscMod\game-folder.txt` records `G:\Games\steam_joe\steamapps\common\Disc Golf
   Masters` — which is what the installed panel and `mod.cmd status` answer about, through the record
   file rather than through Steam's own records. `_sandbox\deploy-il2cpp` is unpointed at and its
   files are untouched; the ini the game folder carried before that install pointed there, and
   putting it back is `tools\mod.cmd install` (`tools\install-mod.ps1` writes an ini for the deploy
   folder it is given). What the item warned about is still the rule, and it is how an update is
   recovered from: the setup program writes its own ini over whatever is in the game folder — which
   is what running it again after a Steam "verify integrity" puts the loader back — while its
   uninstall removes only an ini carrying this mod's marker line.
2. **The marker's tail.** Ownership of `doorstop_config.ini` is decided on the prefix
   `# TechDiscInput doorstop config`, which all three writers share, so a hand-written ini carrying
   that prefix counts as ours. Kept deliberately — it means a file this toolchain wrote is never
   overwritten by another tool's file — but if that is thought too loose, decide the rule and change
   the three places together (`tools\dgm-paths.ps1`, `ModPaths.DoorstopMarker`,
   `installer\techdisc-mod.iss`).
3. **The panel's arrow keys.** They move focus between the controls rather than scrolling the page,
   which is what a dialog's arrows do and what `PageScrollApplies` keeps them doing. It is measured
   and intended; if it is ever thought wrong, the page's own scroll is already in `ProcessCmdKey` and
   the change is one condition there.
4. **A screenshot for the README's in-game line.** `img/screenshots_a.png` is the player's image and
   shows the box as an older build drew it. If it should show the current box — the engine line under
   the link's state, the throw's numbers with nothing beside them, the game's distance under the
   launch line and the keys on the last line — re-shoot it from a run of `_sandbox\run-mode.sh`.
   The three shots this session measured are in `screenshots\techdisc-pane-no-throw-panel.png`,
   `screenshots\techdisc-pane-throw-armed-panel.png` and
   `screenshots\techdisc-pane-throw-landed-distance-panel.png`; none of them is framed as the
   README's image is, and the player's own image has not been overwritten. The last line now names
   the engine key too (`arrows aim  z/x/backspace = the lie  P engine`), so that image is a word
   further out of date; the three shots of the cycle are
   `screenshots\techdisc-engine-key-tuned-panel.png`,
   `screenshots\techdisc-engine-key-wind-panel.png` and
   `screenshots\techdisc-engine-key-no-key-note-panel.png`, the last being the note with no engine
   half at all. With both key words on the line the 48-character box answers
   `arrows aim  z/x/bs = lie  P engine  G repeat` — `backspace` written `bs` and `the lie` written
   `lie` is what gives the two key words room — and with only the engine key it keeps
   `arrows aim  z/x/backspace = the lie  P engine`; the README quotes both as the code answers them,
   so that image is now the only thing on that line still out of date.
5. **`_sandbox\fakegame`, `_sandbox\fakegame2`, `_sandbox\installer-payload`,
   `_sandbox\innosetup` and `_sandbox\game-full`'s own BepInEx folder are scratch** (gitignored).
   Nothing depends on them; delete at will.
   `_sandbox\innosetup` is a per-user Inno Setup install and is what `tools\build-installer.ps1`
   finds first. `_sandbox\game-full` is the installed copy the tests use — its
   `doorstop_config.ini` points at the BepInEx inside that folder, so a scratch run has to copy the
   built dll into `_sandbox\game-full\BepInEx\plugins`, while the real Steam install points at
   `_sandbox\deploy-il2cpp`; `_sandbox\game-full-doorstop-backup.ini` is the ini it had before the
   installer's own was written.
6. **The arm switch, and the hand warning, have only been played standing still.** What has been
   played: the standstill switch both ways (`RHBH`→`RHFH` and back), a stance already in the right
   arm, no hole loaded, and — 2026-11-30 — the left-handed cases at the same tee, standing still:
   `LHBH` and `LHFH` with Lefty mode on, and `LHBH` arriving while the game throws right-handed,
   which is the mismatch the warning is written for. What has not: the runup (2/3) and knee (13/14)
   stances, which `ArmStyleRule` gives twins and `tools\panel-test.cmd` checks but no run has thrown
   from — in either hand — and the "style has no other arm to switch to" line (a putt swing, a
   sidestep), reached only in the check. Lefty mode has not been moved *during* a hole either: every
   lefty run set it on the frame loop's first frame, before the menu was walked, so what the game
   does with a stance or an animation when the setting changes mid-round is still unknown, which is
   why nothing derived from a throw touches it. All of it is one run away: a hole where the game
   puts you in a runup, a putt swing with a drive's numbers armed, and the settings screen's Lefty
   toggle pressed between two throws. See
   [handoff-next-session.md](handoff-next-session.md), "a throw's arm moves the game's
   forehand/backhand stance" and "a throw's hand is read, reported, never moved".
7. **The tuned flight engine is fitted in still air and was thrown in still air.**
   `TechDisc.TunedFlight` was fitted with `Debug.NoWind` - the task asks the wind to stay present
   but be zero while the numbers are found - and the rounds that checked it in game ran the same
   way, so what a tuned disc does in a hole's breeze, against the game as installed, has not
   been measured. It matters more than it looks: a Tech Disc flight has no wind in it at all, so a
   tuned disc with the hole's wind and a simulated path without it will disagree *more* in a
   breeze, not less. One run with `Debug.NoWind` off and the option both ways says how much a
   breeze moves a tuned disc; after that the wind term can be fitted the same way the rest of it
   was, with the tuner's `--wind` and rows flown in a named wind. What has been measured since, with
   the tune on: round dr-1 on the Driving Range, 10 Captain throws at 65-100 mph with hyzer -15 and
   +15, first touch within 5 m of each throw's own Tech Disc flight (worst 4.80 m of carry, 4.08 m
   across) and the flight shape beside it - the tuned model 1.02 deg of roll, 0.43 deg of nose and
   0.53 m of height off the answer's trail. What the tuning also does not
   know: it is fitted on 36 conditions of drive-shaped throws over three molds (Captain, Explorer,
   Fuse) at 40-65 mph and hyzer -10 to +10, so a putt, a roller, a forehand, a disc with turn
   outside the -2 to 0 range and a mold with no section of its own are outside the data, and
   nothing has been measured with a tuning applied to them. The within-5 m answer itself is
   measured and is in [../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md);
   what is open here is only the wind and the discs outside that set.
   See [../analysis/tuned-physics/README.md](../analysis/tuned-physics/README.md), "What this
   tuning is not".
8. **Closed 2026-12-05: the curve table the tuner's `--curves` reads now has a writer.**
   Stage 1 of the fit existed because the tuner started from the three coefficient sets
   `DiscFlightCurves` holds in code (`SetAnimationCurvesDriver`, `...Mid`, `...Putter`) and a
   mold's real curve asset is not in this repo: the model calibrated on the game's own flights
   ended 5.4 m off on carry, and that residual was the floor under the tuning. `Debug.AeroProbeFile`
   (`src\TechDiscInput.Il2Cpp\AeroProbe.cs`) now samples a flying disc's own `GetCl/GetCd/GetCm`
   over angle in radians and writes `curve,angleRadians,value` rows, and
   `analysis\tuned-physics\curve-capture.csv` holds the three molds thrown through it. With that in
   place stage 1 came back near identity and ends 2.14 m off on carry instead of 5.4 m, and the
   tuning it sits under was accepted within 5 m in the shipped game.
   What is left of the item: the capture covers DistanceDriver, FairwayDriver and Midrange, so a
   putter's mold is still flown on the code's preset tables and on the base numbers, and no mold's
   capture was taken at the angles a putt flies at. Item 7 is the other half of what is still open.

9. **Wind on a simulated path is three terms, not the wind.** The panel's **"TechDisc path, with
   wind"** radio - `TechDisc.FlightEngine = TechDiscWithWind`, which writes the switch below - is what
   asks for a wind on a path today, and
   `TechDisc.ForceDisableWind` takes that wind away again whatever is selected.
   `TechDisc.SimulatedFlightWind`
   (`src\TechDiscInput.Il2Cpp\WindDrift.cs`, `SimulatedFlight.WindStep`) puts the game's own
   `WindPushForce` and the drag the changed airspeed adds onto a disc flying a `POST /v2/flights`
   path, and those two are the whole of what a path can take in its *velocity*: the wind's lift half
   acts on an attitude the path overwrites every frame and the lift the wind adds is about
   0.4 g at a 5 m/s headwind, which would climb a disc out of its own path. Its pitching moment has
   since been added as the third term, as an attitude rather than a torque - `src\TechDiscInput.Il2Cpp\WindLean.cs`
   and `TechDisc.WindLeanFraction`, below. Measured at Minoka
   Springs YELLOW 1 against the game's own aerodynamics in a named wind
   ([../analysis/flight-comparison/wind-minoka/README.md](../analysis/flight-comparison/wind-minoka/README.md)):
   the push matches - a 5 m/s crosswind moved the game's disc 13.1 m downwind and a path's disc
   11.7 m - and the drag overshoots, with a 5 m/s headwind costing the game's throw 14.1 m of
   carry and the same throw on a path 40.8 m at `WindDragFraction = 1` (14.4 m at 0.35). What is
   open: no single fraction fits both directions, because a tailwind over-carries (+27.7 m against
   the game's +1.7 m) for the same reason in reverse and damping the drag does not fix it; the
   along-line wind is a drag correction rather than a coupled flight, so a headwind that both
   shortens and lengthens the game's flight (apex 4.3 to 9.8 m, duration 8.4 to 11.9 s) is only
   half answered; and nothing has been measured with `TechDisc.TunedFlight` and the wind term
   together, or on a hole whose own breeze is the wind rather than a named one. The path's ground
   is still its own flat plane, so wind cannot move a disc onto terrain the path never saw.
   Two things changed since that measurement, both of them about how hard a wind should move a disc
   the game's aerodynamics are not flying: both terms now hold below 1 m off the ground
   (`WindDrift.FeelsWind`, where the shipped step gates only its push), and `TechDisc.WindStrength`
   defaults to 0.5 rather than 1, which is half the acceleration the rows above were measured at - so
   a headwind now costs a path-driven disc roughly half of that 40.8 m and a tailwind returns about
   half of the 27.7 m, neither of them re-thrown. Half is a stopgap, not a fit: the headwind's own
   fitted value is 0.35, a tailwind needs far less than half, and the crosswind push already matches
   at strength 1, so one multiplier halves the term that transfers well. The refit of [wind-refit-on-a-path.md](wind-refit-on-a-path.md) is
   implemented and unmeasured, which is what this item now is. Implemented: the drag half has a shape
   - `TechDisc.WindDragShape = Shipped` (a flat 1, what every committed row was thrown at) or `Fitted`
   (`src\TechDiscInput.Il2Cpp\WindResponse.cs`, two branches over the along-line air, 0 at calm, a head
   branch above a tail branch); `TechDisc.WindPushFraction` puts a knob on the crosswind half so an
   oblique row can be attributed to one half; `WindDrift.StepAccel` composes the two terms from the
   three switches; and the row says which shape flew (`wind_drag_shape`) and how many of its frames were
   under the metre and applied nothing (`wind_gated_frames`). The curve is checked by
   `tools\panel-test.cmd` for its anchors, its interpolation, its clamp and its two branches never
   crossing. Unmeasured: the curve has one anchor that is a measurement (0.35 at a 5 m/s headwind) and
   the rest is inferred from the strength-1 rows above, and its gate - the fitted shape agreeing with the
   game's flight at Minoka Springs YELLOW 1 **and** the Driving Range, on both the Explorer and the
   Captain - has no thrown row scored against it. So `WindResponse.GateMet` is false, `Shipped` is the
   default shape and `0.5` stays the play default. The route is
   [../analysis/flight-comparison/wind-refit/README.md](../analysis/flight-comparison/wind-refit/README.md)
   with `run-refit.sh a-head`, `a-tail`, `a-cross`, `a-oblique`, `b-head`, `b-tail`, `b-cross`,
   `b-oblique`; `a-stopgap` throws the 0.5 default's own head-5, head-10, tail-5 and cross-5 rows - the
   figures above that are still halved arithmetic rather than thrown, and the four throws to start with.
   Both tees need an unlocked desktop with the game's window foreground, and tee B has never been thrown
   in named air at all: its first session has to prove `wind_samples_named == wind_samples_asked` on the
   course whose own condition is Calm before any curve is read from it. Until the gate is met the
   along-line wind on a path is a damped drag and not a coupled flight, and a wind flight that wants the
   game's *flight* should be flown by `TechDisc.FlightEngine = TunedBaseGameEngine`, where the game's
   aerodynamics own the attitude. Still owed beside that, and unrelated to the curve: a flight on the
   shipped build since the disc's rotation changed - the spin the path carries (`DiscAttitude.cs`) is
   measured by `tools\panel-test.cmd` and not yet by a trail file, because the machine was locked
   (`LockApp`) before the menu walk reached a hole.

   The third wind term, and the one the paragraph above said a path could not carry: the game scales
   its `PitchingMoment` by the same airspeed squared that scales its drag, and a spinning disc answers
   that torque by walking its axis, which is the turnover a thrower calls turn and fade. Implemented:
   `WindLean.cs` states the law the shipped game's own captured trails gave - the axis walks at
   `moment / ((jz - jxy) * mass * spin)`, with the game's 0.95 transverse damping on it
   ([../analysis/tuned-physics/attitude-trails.md](../analysis/tuned-physics/attitude-trails.md),
   reproduced to within 2.7 deg of roll with nothing fitted) - on the moment's *wind part* only, so the
   turn and fade the servers already put on the path are not counted twice; `SimulatedFlight` walks the
   disc's axis about its own line of flight, which is the roll a gyroscopic turn of the axis is and what
   leaves the angle of attack where the next frame reads it, and writes it as the disc's pose beside the
   path's lean, never into the body's angular velocity; `TechDisc.WindLeanFraction` says how much of it
   runs, 0 to 1 and 1 by default, and it is separate from the drag and push fractions because it is a
   separate term - those move the disc's velocity, this moves its attitude, and a run can want one
   without the other. The row carries `wind_lean_fraction`, `wind_lean_deg` and
   `wind_lean_peak_deg_per_s`, and `Debug.AttitudeProbeFile` samples the same rigid body on both sides
   of a comparison, so `roll_deg` reads the game's own turnover on a `mode=game` throw and the borrowed
   one on a path throw at the same wind. Unmeasured, and it is the only wind term with no thrown row:
   its magnitude is derived from calm-air trails, not from a wind. What settles it is the wind-refit
   route with `Debug.AttitudeProbeFile` on - one tee, one disc, one named wind, `mode=game` against
   `mode=sim`, the two trails against each other - which no session has done yet. While it is unmeasured
   the walk is held inside 60 deg/s and 30 deg off the attitude the path asked for, and reaching either
   ceiling is said in the handback line. `tools\panel-test.cmd` checks its arithmetic and its direction,
   including that a headwind walks a right-hand backhand disc toward hyzer and a lefty or forehand disc
   the other way, which is the sign a run in a wind cannot report on its own.

10. **One transfer number per mold does not hold two grounds.** On the Driving Range's flat field the
    DistanceDriver's first touch sits -4.32/-1.75 m from the model's flight of the same throw
    (`analysis\tuned-physics\game-transfer-range.csv`), where the Minoka fairway measured -2.55/-0.06 m
    (`game-transfer.csv`, the bias the tuning is fitted with). `GameTransfer` holds one pair per mold,
    so a fit scored through either of them pays for the other: refitting on both target sets at once
    improves the range's own numbers (0.66 deg of roll, 0.22 deg of nose, game-side worst 4.03 m) and
    puts the worst Minoka row outside 5 m, at -5.12 m of carry on `CAP-18`. What would settle it is a
    transfer read per row rather than per mold - the touch depth a row already carries, asked of a
    table keyed by mold and depth - which `fit --game-bias` and `eval --game-bias` cannot do today.
    Until then the range answer is thrown in the game rather than predicted, which is how round dr-1
    was reported.
11. **Closed 2026-12-06: the Driving Range card is reached from the front end.** The card route
    (`TechDisc.DrivingRangeCourse`) now plays: the range card is on the course-picker page as
    `CourseConditions(Clone)` below the shipped courses, pressing it and Play loads the borrowed
    `Canon_Park` scene and the field is built on it, and a Captain thrown from that tee landed
    182.3 m over the plane with `NO WIND 0.0 mph` and no penalty. What it took was two things the
    card route needed and the harness route did not: the round's own layout as the reading that says
    this course is being played (`CourseManager.layoutToPlay` answers the borrowed course whatever
    was picked), and a retry clock of the field's own - `KeepField` had been sharing the offer
    loop's second and was refused it every frame. Pressing another course's card with the range
    offered leaves that hole alone and writes what each reading said. Measured facts and the table of
    readings are in [driving-range-course.md](driving-range-course.md), "Which course the round says
    it is playing". What a round played *as* the card does with its borrowed par and basket is still
    unread: a throw was flown on it, not a round finished on it.
12. **The game's disc loses spin about twice as fast as the model's, and nothing scores it.** On the
    Driving Range round the flying disc gave up 9-37% of its rpm before the field and the model's
    flight of the same release 5-19% - RNG-04 1408 rpm to 1192 in game against 1423 to 1307 in the
    model, mean 123 rpm apart at the touch and 80 rpm over the answer's five sample times - because
    `spinBleedRadPerStep` is fitted through what a flight lands at, never through what it arrives at in
    rpm. It is worth doing because spin is the denominator of the precession rate, so it is the same
    error as the roll one step back. The Tech Disc side cannot settle it: the saved answers state no
    spin, and the rotation their quaternions make about the disc's own axis sums to 495-694 rpm
    whatever the throw was asked at - the answer carries the tilt, not the spin rate. What would settle
    it is the game's own `Debug.AttitudeProbeFile` trail as a residual of its own in stage 1, on the
    capture this round already wrote (`analysis\flight-comparison\data\dr-range-captain-r1-attitude.csv`);
    `_sandbox\spin-trail.py` (scratch) is the reading that found it. The round's lie holds either way.
13. **The pose the game throws with and the attitude the path starts from disagree by a few
    degrees, and the flight now keeps the game's.** Measured on Canon Park 1 with a recorded path
    (`RNG-01.json`, a Captain at 58.3 mph): 5.8 deg between the disc axis the game left the disc on
    and the face normal the path's first sample carries, and 14.2 deg on the stub's synthetic trail.
    A simulated flight asks the path for the *change* in that normal and puts it on the game's axis,
    so the disc flies the path's lean from the pose the game threw it in and the disagreement is kept
    for the whole flight - the drive line and the handback line both say the number. Fitting it away
    would need to know how the simulator's local disc axes line up with the game's, which is nobody's
    published contract; what is known is that its disc's face is its local +z to 0.03 deg on all
    sixty measured paths (`FlightPath.AssessDiscAxis`). The other half has not been tried: whether
    the game's release pose should be moved onto the simulator's attitude instead, and what that
    costs the hyzer the game reports.
14. **A swing of the game's own controls cannot be put on a simulated path, and the alternative -
    asking the servers after the disc has left - is untried.**
    `TechDisc.AlwaysUseSelectedEngine` cannot put a simulated path on a disc that carries no throw:
    `POST /v2/flights` is built from a throw's own speed, spin, hyzer, nose and launch and is keyed by
    that throw, and a mouse swing reports none of them until the disc has left, a game-control putt
    takes its speed from the distance to the basket, and a launch armed from `Launch.Enabled` arms no
    throw id at all (`FlightRule.Decide`'s `canAskForPath`, read from `LaunchState.ThrownThrowId`). That
    is why every selection gives one flight for such a swing - `BaseGameEngine`,
    `TunedBaseGameEngine` with no `tuned-flight.cfg` read, and both path options - which is where the
    "the disc flew the same whatever I picked" report of task `9_yMW_XRH6wA` came from. The one
    selection that moved such a disc was `SimpleTunedBaseGame`, by its release scalar, and that
    option is gone from this build: it is no longer a selection, and an old config naming it is read
    as no choice and falls back on `TechDiscWithWind` - a path, which such a swing cannot be given. So
    now every selection flies a game-controls swing on the game's own engine, and what is reported is
    the ruling line saying so. What the task changed is that the
    panel's engine line, the engine key's press line and the throw's own log line now say which disc
    flies what and why, and `WindHarness.TickHoleWind` writes `WIND HERE:` at the tee, so "no wind" and
    "this hole is calm" are told apart - the Driving Range's own condition is Calm 0 m/s and its card is
    the default, so a wind test there shows nothing on any engine. Measured in the shipped build on
    Canon Park 1 with the box on (`_sandbox\run-always-says.sh` with `_sandbox\cfg\AS-says.cfg`,
    scratch): `WIND HERE: Gentle Breeze 5.0 m/s` at the tee, so wind is on for the game's engine there;
    one swing at 53.1 mph flew 71.2 m on `TechDiscNoWind` (which is the game's engine, the ruling line
    saying so) and 94.9 m on the tuned engine with `tuned-flight.cfg` in place - the same release,
    23.7 m apart; with that file moved aside the press read `engine  game physics, no tuning file`;
    pressing `Controls.ReplayKey` after the swing armed `replay-1-1`, asked the servers and flew a
    311-sample path, handed back at the real ground at 101.8 m - the box plus the repeat key is the way
    such a throw reaches a path. What is still open is the other answer: the numbers a swing left with are
    readable after the release, so a path could be asked then and the disc handed onto it mid-flight,
    which nobody has tried and which would change what "the engine flies this throw" means partway
    through a flight - it is not what the box says today.
15. **The driving range's three wind layouts are offered and not yet thrown.** The course now carries
    four layouts over the one flat field - Calm 0.0 m/s, Light Breeze 4.0, Moderate Breeze 8.0, Strong
    Breeze 12.0 (`plans\driving-range-course.md`, "The layouts") - and the shipped build accepted all four
    at startup (`card added as Driving Range (CourseID 90) with 4 layouts over one field`, `the solo
    course list now holds Driving Range with 4 layouts`, no error line). What has no measurement behind it
    is a round played at a wind layout: this machine's desktop answered no input while the task ran
    (`GetForegroundWindow()` 0 with `LogonUI.exe` up), so no `field built` line naming a wind, no
    `WeatherManager now reports 12.0 m/s` line, and no sight of what the four rows look like on the
    course-picker page. `_sandbox\dr-card.sh <cfg> <prefix> <needle>` with `_sandbox\cfg\RW-strong.cfg`
    (scratch) is that walk when the desktop answers input again. It matters for the tuning work because
    item 10's flat-field transfer number was read on the calm layout: a wind layout is the same ground
    with air moving over it, which is where a `--game-bias` number and a wind term can be told apart,
    and where the acceptance rows of `analysis\tuned-physics\acceptance.md` could be thrown into a wind
    the ground cannot be blamed for.
16. **The Driving Range's card is not on the course picker's grid.** The four layouts are in the game's
    layout dictionaries and lists, in `CourseLayout.LayoutOrder`, in the offline front end's solo list and —
    since this session — in the menu manager's master course list, written as a scene loads so a scene's own
    screens see it (`plans\driving-range-course.md`, "The course picker's card"). The COURSES grid still drew
    the five shipped courses, walked from screenshots with the UI driver on. Four seams were tried and each
    is recorded as it answered: a postfix replacing `DGMMenuManager.get_CoursesData`'s result never ran (the
    getter is compiled into its callers), the same getter with a parameterless postfix fired and ended the
    game by calling itself through the patch, a postfix on the grid's `AddElement` bound cleanly and never
    ran, and finding the live list answered nothing — `FindAnyObjectByType` searches only the active scene,
    `FindObjectsByType<CourseListView>` found no object while the page was on screen, and a name scan of the
    three loaded menu scenes looked at 1439 components and found no `*ListView` component. What is left is to
    find what actually builds that grid — the cards are `CourseConditions(Clone)` under a `CourseLayoutRoot`,
    so the thing that instantiates them is not a `GenericListView` under that name — and to add the course to
    whatever it reads. Until then a wind layout is flown with `Debug.DrivingRangeOnHole` and
    `TechDisc.DrivingRangeLayout`, and item 15's thrown-wind measurement waits on the same walk.
17. **A game transfer is measured at a tuning, and a big move of the curve side invalidates it.**
    Round `roster-acc2` (`analysis\tuned-physics\acceptance.md`) is that measured: Trust's own section,
    fitted against a transfer measured under the tuning before it, landed 11-20 m short in the game.
    A fit may lean on `analysis\tuned-physics\game-transfer-roster.csv` for accelerations; moving lift,
    drag and moment by tens of percent changes what the game answers the same numbers with. What is
    left is to fit the curve side against the game's own response - two thrown rounds of one disc give
    a per-disc slope of game metres per model metre - or to re-measure the transfer after every such
    move and refit, which is the loop this session ran one step at a time.
18. **Classes with one thrown disc, and molds never dealt.** `DistanceDriver`'s class table is Captain's
    numbers, so a second distance driver dealt into a bag rides on them; `CD1` and `DD1` are in the
    prototype list and were never dealt, so nothing measured them. Both are stated in
    `analysis\tuned-physics\all-discs.md`. A bag with more discs, or a save that can be dealt one, is
    what closes this.
19. **The law earned nothing on this roster.** Leave-one-out kept only the two base terms, so the
    transform says one turn acceleration and one fade acceleration for every disc — which the fitted
    per-disc headers contradict, since they differ by more than the law's base does. A law that
    generalizes needs flights of molds outside this bag (item 18), and mass and diameter are identical
    for every mold the game holds, so no term in them can be tested at all.
20. **`trail` and a single `throw` read the tuning by mold type.** `predict` was fixed to ask the disc
    first — the bug that made round `roster-acc2` overshoot, see `analysis\tuned-physics\acceptance.md` —
    but a captured attitude trail records no disc name, so those two commands fly a disc with its own
    section on its class's table. Either the trail's rows carry the disc, or the commands say in their
    output which section they used.
21. **Course Studio's plugin throws out of the game's `DiscBehaviour.FixedUpdate` on this build, so a
    throw never lands while it is loaded.** Added 2026-12-11 for the coexistence work of
    [course-studio-coexistence.md](course-studio-coexistence.md). Both mods load through one BepInEx and
    this mod's side is done — its uninstall leaves that mod's files alone and its scripts say what shares
    the loader — but `CustomCourseLoader` 0.5.118 reads `Rigidbody.velocity`, calls
    `LODGroup.SetLODs`, `Font.CreateDynamicFontFromOSFont` and a `RenderTexture.GetTemporary` overload
    this Unity build does not have, and its call site's own `try/catch` cannot catch a
    `MissingMethodException` thrown when the caller is compiled. The exception leaves its prefix on
    `DiscBehaviour.FixedUpdate`, Il2CppInterop logs it, and the game's own body never runs: the `launch:`
    line prints, `throw landed:` does not, and the hole never takes the next lie - on a shipped course as
    much as on an imported one. Nothing here fixes it: it is four call sites and a guard on their side,
    measured against this build's generated interop assemblies, where `get_linearVelocity` exists and
    `get_velocity` does not. Until they rebuild, a throwing session needs their dll out of the plugin
    folder - `_sandbox\cs-auto.sh` with `DISABLE_COURSE_STUDIO=1` renames it aside and puts it back.
    Updated 2026-12-12 (task `JnJbxc1cvbCV`): fixed in the clone
    `G:\work\git\DiscGolfMasters_CourseStudio`, and exported for handover as
    `patches\0001-coexistence-and-shared-loader.patch` and `patches\course-studio-coexistence.diff`
    from base `d4f7615` - the patches on `DiscBehaviour.FixedUpdate`, `.Throw` and `.GroundAction` are
    out, the four absent members are gone or resolved at runtime behind a load-time self-check that
    logs what this build answers, the build compiles against the installed game's `BepInEx\interop`
    with a release gate that fails a dll asking a member that interop does not answer, and loading is
    delegated to the mod loader repo. Measured with both plugins enabled on the real install: a swing
    of the game's own controls lands on a shipped course and on Hood Corner DGC, the hole takes the
    next lie, and the log holds `0` exceptions. This item stays open for the half that is not ours:
    nothing is pushed to their remote, so a person installing Course Studio from
    `josesantosdigital/disc-golf-masters-course-studio` still gets the plugin that breaks the throw
    until upstream takes the patch.
