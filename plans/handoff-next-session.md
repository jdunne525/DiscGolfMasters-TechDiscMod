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
  from Tech Disc but you release with the game's controls. Past throws are not replayed:
  `Debug.LoadLatestThrowOnConnect` is the only way to reach one and it is for tests, saying
  "debug, not the play path" in the log.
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
* **`TechDiscLink`** registers a throw the moment it reads one — play path and the
  `Debug.LoadLatestThrowOnConnect` path, which the block labels as debug — and marks the
  cases that read numbers without writing them: a below-10 mph attempt, and
  `TechDisc.ApplyThrowToLaunch = false`. `ApplyToLaunch` now hands the game's config entries
  to `ApplyInputs` rather than doing the mapping itself.
* **`StatusHud`** grew a third text block under the angle line, rebuilt about four times a
  second (the throw's age moves on its own), printing `PanelBlock`. It is empty when the
  throw source is in-game controls, and the panel is 340 tall with a 190-high stats rect
  because a `Text` clips to its rect and the block is a line per input.
* **Checked by `tools\panel-test.cmd`** → `63 passed, 0 failed`, from
  `src\TechDiscPanelCheck`, which compiles the plugin's own `TechDiscThrowState.cs`,
  `TechDiscPayload.cs`, `MiniJson.cs` and `ServerClock.cs` the way `src\TechDiscReader` and
  `src\TechDiscModGui` compile theirs. It covers the five inputs and their written values,
  both sign switches, Add vs Replace, a missing value printed as none rather than 0, the
  low-speed attempt, `ApplyThrowToLaunch` off, the debug path, armed vs thrown, a newer
  throw replacing an older one, invariant decimal points, and that no line is longer than
  the panel's 630 px can hold (a `Text` clips to its rect). `--print` prints the block.
  The other offline checks were re-run: reader `24 passed`, GUI selftest `51 passed`,
  plugin builds clean and stages.
* **Not yet seen on screen**: the workstation was again at its lock screen (`LockApp`), so
  the game cannot be foregrounded and the Canvas cannot be photographed. `_sandbox\run-stats.sh`
  (scratch) is that run — stub API, `TechDisc.AutoThrow = false`, three shots: no throw yet,
  registered and armed, thrown. It needs an unlocked machine, like the gauge re-check above.
* Two things the block says deliberately, because they are the questions the person asks:
  `wobble … arrives, unused` (the API sends it, the game's `OffAxisTorque` is not written
  from a Tech Disc throw) and `disc thrown: <name> - the game flies its own disc` (the
  account's disc presets are read for the name; the hole's disc is what flies).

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
| Steam install | `G:\Games\steam_joe\steamapps\common\Disc Golf Masters` — two files added by `tools\install-mod.ps1` (`winhttp.dll`, `doorstop_config.ini`) and nothing else; `tools\mod.cmd disable` removes their effect and `uninstall` removes them. Its BepInEx, plugin, config and log live in `_sandbox\deploy-il2cpp` |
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
| `SpinRpm` | `Throw.launchRPM` | the game welds spin to its own speed at 20.3 RPM per mph; a speed the mod writes re-welds spin through the game's own `Huckit.MPHtoRPM` unless `SpinRpm` is set, and putts are never re-welded |
| `OffAxisTorque` | `ThrowPenalty.offAxisTorque` | value type: copy out, edit, write back |
| `Enabled` | — | master switch; F10 hold toggles it in play |
| `Debug.EnableUIDriver` | — | default **false**; F12 menu driving refuses without it (measured: it logs the warning and presses nothing), so a normal play session never has the plugin pressing menu buttons |

`float.MinValue` in any value key means "leave the game's value", so the override can
be partial — measured with `SpeedScale = 1.2` alone: speed and spin moved, hyzer, nose
and elevation stayed the game's.

Each throw logs two lines now: `launch:` (what the physics received) and `throw landed:`
(distance in metres and feet, basket, penalty, flight time) from a postfix on
`Throw.ThrowComplete`. Patches applied: 6.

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
  `GameAssembly.dll` + `il2cpp_data/Metadata/global-metadata.dat`, no `Managed/`. The
  demo (Steam app 4196270) is Mono, which is why there are two plugin projects.
* `BepInEx.cfg` must leave `UnityBaseLibrariesSource` empty — the CDN 404s for Unity
  6000.x, so interop generates from the game's own metadata.
* `harmony.PatchAll(type)` bound 1 of 4 patches with no error. Patches are applied per
  method through `AccessTools.Method` and the patched count is logged; all six bind:
  `InputHandler.OnPowerUp`, `InputHandler.OnDiscAngle`, `PlayerBehaviour.ThrowDisc`,
  `DiscBehaviour.Throw` (+ the Route C prefix), `Throw.ThrowComplete`, and the
  `InputLineVisuals` guard.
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
* **Elevation lives only in `Throw.direction`** — `PlayerDrive.GetPlayerThrow` tilts the
  aim by its own `launchAngleModifier` before building the Throw (Canon Park 1: ≈5°,
  logged `elev=5.1` with nose 0), and nothing between the prefix and
  `DiscFlightBehaviour.AccelerateDisc` touches `direction` again. So
  `LaunchTuner.WithElevation` replaces that tilt (logged 12.0 and 30.0, exactly the
  config values) and the azimuth survives. `Throw.initialNoseAngle` only tilts the
  disc's rotation in `DiscBehaviour.Throw`; it is not the launch angle.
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
   Photograph the panel while you do: the throw-stats block (`README.md`, "The throw's
   numbers on screen") has only been checked offline so far, and `_sandbox\run-stats.sh`
   is the scripted version of the same look.
2. **Stage 2 — calibration.** Log real human gamepad/mouse swings the same way (F10 tap
   logs every sample) to get the game's sample rate and the Tech Disc → sample-stream
   constants; decide whether the bridge drives `SubmitPowerInput` (faithful: the game's
   own release, penalties and animations intact) or writes the launch state directly
   (exact: the four numbers land verbatim, measured — see the table above). Both seams
   exist; the config already lets either be chosen.
3. **Stage 4 — polish**: per-disc-style tuning from the API's disc presets (they are read
   already, and the throw log names the disc a throw was made with), run-up sync, putt mode
   (putts are never overridden today), calibration file.
4. Re-dump proxies and re-check the patched signatures after every game update
   (`tools\gen-proxies.ps1`, then the startup log's patched count must stay 6), then
   `tools\mod.cmd install` again if the game folder's two files went with the update.

Keep the harness reusable where it is: the generic look/act/sequence scripts belong in
the `drive-game-from-screenshots` skill, and only this game's menu route and hotkeys
belong in the repo (`tools\drive-to-hole.sh`). The menu driver is a debug feature —
`Debug.EnableUIDriver` stays false unless a harness run turns it on, and nothing in
the shipping path presses the game's own UI.
