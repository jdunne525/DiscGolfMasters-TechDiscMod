# Tech Disc input mod — implementation details

The readme ([../README.md](../README.md)) holds the high-level overview and how to use the
mod. This file holds how it works: the classes behind each behaviour, the config keys they
read, what they put on screen and on the log, and how each of those claims was measured on
the shipped build. It was moved out of the readme so that the readme stays a high-level
overview of what to run; nothing below was dropped from it, and the numbers are the runs
that produced them.

The game, the backend and the two plugin projects are described in
[techdisc-input-feasibility.md](techdisc-input-feasibility.md); the API's own rules in
[techdisc-api-v2.md](techdisc-api-v2.md); the established facts a next session should not
re-derive in [handoff-next-session.md](handoff-next-session.md).

## What each file is

The layout table the readme used to carry, kept here in full so the paths and what they
hold are still written down in one place.

| Path | What it is |
|---|---|
| `plans/techdisc-input-feasibility.md` | The findings: Steam/store evidence, engine + scripting backend, the throw input pipeline, three mod routes, risks, staged plan |
| `plans/techdisc-api-v2.md` | The TechDisc V2 API as it is published: the four release numbers, the server-time cursor rules that say a throw is new, low-speed attempts, rate limits, and where the play token is kept |
| `src/TechDiscInput.Il2Cpp/` | The plugin for the **shipped** game: BepInEx 6 / IL2CPP, Harmony patches, injected MonoBehaviour frame loop, UI driver that presses the game's own menu buttons, scripted throw, launch override, `AngleProjection` — the direction arithmetic the launch angle and the on-screen lines share — `TechDiscLink` — the API poller that puts a throw's numbers on the override — `TechDiscThrowState`, the throw the mod has registered and what it put on the disc, `StatusHud`, the box on the left edge that says which source is throwing, what the link is doing, lists that throw's numbers at 20 px and puts `ctrl+f12 to enable techdisc` / `ctrl+f12 to disable techdisc` under them, and `AngleLines`, the dash at the crosshairs that marks 0 degrees and the dash at the angle the disc leaves at, both only while a shot is being lined up, and `SideStep`, the tap-based side step: `Z`/`X` walk you one step left or right of the aim and leave you there to throw from |
| `src/TechDiscReader/` | The same API at the command line: server time, discs, latest throw, a throw by id, and the documented new-throw wait loop. It compiles the plugin's `MiniJson.cs`, `ServerClock.cs`, `TechDiscTokenStore.cs` and `TechDiscPayload.cs`, so what it tests is what the game runs |
| `src/TechDiscInput/` | The plugin for the **Mono demo**: same idea, BepInEx 5, reflection into the game's `Managed/*.dll` |
| `tools/mod.ps1`, `tools/mod.cmd` | The mod's on/off switch and status: `install`, `enable`, `disable`, `uninstall`, `techdisc-on`, `techdisc-off`, `play-normal`, `status`. `mod.cmd` is the double-clickable wrapper that gets past PowerShell's script-execution policy |
| `src/TechDiscModGui/`, `tools/mod-gui.cmd` | The same switches in a window instead of a prompt: install, on/off, uninstall, the throw source, the API key, the log. The readme calls it "The control panel". It runs the repo's `tools\*.ps1` rather than re-implementing them, and it reads and writes the play token through `TechDiscTokenStore` - the plugin's own file, compiled in here as `src/TechDiscReader` compiles it |
| `tools/gen-proxies.ps1` | Generate Il2CppInterop proxy assemblies from an IL2CPP install (compile-time types) |
| `tools/build-deploy-il2cpp.ps1` | Fetch + stage the BepInEx 6 Unity.IL2CPP deploy folder, build and stage the IL2CPP plugin |
| `tools/build-deploy.ps1`, `tools/install-mod.ps1`, `tools/uninstall-mod.ps1` | Same for the Mono demo; `install-mod.ps1` picks BepInEx 5 or 6 by looking for `GameAssembly.dll` |
| `tools/techdisc-token.ps1`, `tools/techdisc-token.cmd` | Where the play token lives, when it expires, and how to change it (the token is never printed) |
| `tools/reader.cmd` | The command-line reader without needing to type the `dotnet run` line |
| `tools/techdisc-stub.py`, `tools/techdisc-reader-test.sh` | A local stand-in for the API's contract, and the checks that run the reader against it — the cursor rules, the low-speed rule, the skew rule, and the replay of a throw captured from the real API with `--raw-out` |
| `src/TechDiscPanelCheck/`, `tools/panel-test.cmd` | The on-screen throw stats checked without the game: the mapping from a Tech Disc value to a game value, and the lines the panel prints. Compiles the plugin's own files, as the reader and the control panel do |
| `_sandbox/` | Local scratch: copies of the installs + the deploy folders and logs (not in git) |

## What the two switches actually are

`enable` / `disable` change one line in the game
folder's `doorstop_config.ini`: `enabled = true` hands the process to BepInEx, `enabled =
false` leaves it alone. Nothing else is touched, so turning the mod off needs no rebuild
and survives a game update (after an update, re-run `install`, then regenerate the proxies
and rebuild). `techdisc-on` / `techdisc-off` — or **Ctrl+F12 in game** — choose the throw
source, and BepInEx saves that key, so what you last chose in game is what the next launch
starts with.

## The control panel: the rules it is built on, and how it is built

Two rules hold it together. **The window decides nothing the command line decides
differently** — every switch runs the repo's own `tools\*.ps1`, so the panel and `tools\mod.cmd`
cannot drift apart, and the token goes through the plugin's own `TechDiscTokenStore`, which is
why the fingerprint the panel prints is the fingerprint in the plugin's log line. **Nothing
destructive happens quietly**: `Uninstall` asks first, and `Install`, `Uninstall` and `Rebuild`
refuse while the game is running, because the loader holds the plugin dll and the shim.
`Turn ON` and `Turn OFF` stay available while it runs — they only edit
`doorstop_config.ini`, and take effect on the next launch. The key box is masked and its
content is never written to the log pane: that pane is what gets pasted into a bug report.

`--selftest` prints `== N passed, M failed` like `tools\techdisc-reader-test.sh`. It covers the
parts a mistake in would silently get wrong: a key read from the right section (the plugin has
`Enabled` in both `[Launch]` and `[TechDisc]`), a key written back inside its own section, the
deploy folder read out of the doorstop ini rather than assumed, and no report ever containing
the token.

Needs the .NET SDK; the wrapper builds it on the first start. With no argument it opens
`src\TechDiscModGui\bin\Release\net8.0-windows\TechDiscModGui.exe`; with an argument it runs the
same dll through `dotnet`, because a prompt does not wait for a windowed exe and the lines would
land after the prompt came back.

## The status box: what it says, how big it is, and where it sits

**Which source is throwing is said on screen**, in a box against the left edge of the
screen, centred vertically, that appears while a hole is loaded: `TECH DISC` in green or
`GAME CONTROLS` in grey, the link's state on one line under it, the release angle under that,
and under those the Tech Disc throw the mod has registered - a label and a number per input,
big enough to read at a glance (`Debug.ShowStatusHud = false` hides the box; the log always
says the source). It is 430 px wide and 305 tall - a 22 px title, a 14 px status line, a
20 px body and a 14 px note under it - and it is placed clear of the game's own UI: the
bottom-left corner, where the "Hold to Replay" prompt appears after a disc has flown, is
left to the game, and so is the game's own launch-angle dial at the middle of the screen.
Every throw's log line names its source too:

```
launch: mph=53.5 rpm=972.1 hyzer=13.8 nose=6.6 elev=9.1 ... source=techdisc throw 1795136250
launch: mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=5.3 ... source=game controls
```

With the source on the game's own controls the box and the log say the same thing twice: the
state line reads `the mod writes nothing: your swing is the throw` and the angle line reads
`angle  aim +2.5  (the game's own)`. Measured from Canon Park 1's tee with that source, after
a test run's config file had been cleared with `tools\mod.cmd play-normal`: `mph=53.1
rpm=1079.3 hyzer=0.0 nose=0.0 elev=4.8`, 275.0 ft, 38.6 ft left of the aim line — the game's
own throw.

**The note under the block names the press that switches the source**, in the smallest type on
the box: `ctrl+f12 to enable techdisc` while the game's own controls throw, `ctrl+f12 to
disable techdisc` while a Tech Disc throw does. It says what that press would do from where the
source is now rather than saying "toggle", because a note that does not name the next press
leaves you finding out by pressing it. `StatusHud.SourceHint` reads the same config entry the
title does, so the colour at the top and the note at the bottom cannot disagree; Ctrl+F12 is
the only switch mid-round — the config file is read at launch and a running game rewrites it on
exit — so the box that names the source is where the key is said. Measured at 1920x1080 with
`_sandbox/run-off.sh`, which drives to Canon Park 1, shoots, presses Ctrl+F12, shoots, and
presses it again: the darkened backing spans rows 387..691 — the box is centred, so the 25 px
it gained went 12 rows up and 12 down, and the course sign below it is still the game's — with
the note's glyphs on rows 666..674, eight rows under where the ninth and longest body line
lands (the angle line, the side step line and the throw's seven, on the 23 px pitch this build's
font puts its 20 px lines on), reading `ctrl+f12 to enable techdisc` in the GAME CONTROLS shot,
`ctrl+f12 to disable techdisc` in the shot after the press that logged
`THROW SOURCE is now TECH DISC`, and `enable` again after the press that logged
`THROW SOURCE is now IN GAME CONTROLS`.

**The box needs the loader, and that is the whole of "the pane is gone".** It is drawn by the
plugin, so with BepInEx not loading nothing is drawn — no box, no dashes, no `TechDiscInput`
lines in the log — and the game is the one as shipped. Measured 2026-11-28 on the installed game:
`tools\mod.cmd status` read `installed: yes, doorstop enabled = false -> mod OFF`, and
`G:\Games\steam_joe\steamapps\common\Disc Golf Masters\doorstop_config.ini` held `enabled = false`,
written at 21:31 while the test runs were being done. What wrote it was a check rather than a
change: `tools\mod.cmd disable` with no `-GameDir` resolves to the person's Steam install
(`tools\mod.ps1` searches the library folders), while every `_sandbox` run launches
`_sandbox\game-full`, which keeps its own `doorstop_config.ini` and still held `enabled = true`.
So the check meant to prove "the mod off logs nothing" pressed the switch on the folder nobody was
launching and photographed the copy that was still on — `_sandbox\run-wtoggle.sh` step 2 is that
shape exactly (`MOD IS OFF`, then `TechDiscInput lines: 30`), and the `disable` that wrote the
install's `enabled = false` at 21:31 was followed by a boot of the sandbox copy
(`_sandbox\player-final.log`, 21:32). Nothing pressed `enable` after it, so every launch of the
installed game since — from Steam — has been the game as shipped, and X0.m.22 and X0.m.23 were
photographed in the copy. `tools\mod.cmd enable` then `play-normal` puts the box back; a check
that disables one folder must hand the machine back with `enable`, and it must say which folder
it disabled.

After that, the installed game launched through Steam (`steam://run/2819400`, no extra arguments —
custom arguments make the client wait on its "Launch Game with custom arguments" dialog, and the
exe run directly exits with code 0 after `[ServiceBootloader] Boot step failed: IPlatformService -
Platform service failed to initialize.`) logged
`Harmony patches applied: 6`, `status HUD built …` and `angle lines built …`, and Canon Park 1's
tee drew the box as its two states: `GAME CONTROLS`, `the mod writes nothing: your swing is the
throw`, `angle  aim 0.0  (the game's own)`, `sidestep  at the lie  (Z left, X right)` with
`ctrl+f12 to enable techdisc` at the bottom, and after one Ctrl+F12 `TECH DISC`,
`listening api.techdisc.com`, `no throw yet` with `ctrl+f12 to disable techdisc` —
`screenshots/techdisc-box-back-in-the-installed-game.png` is the first of those. The pale `0°`
dash was at the crosshairs in both, `screenshots/techdisc-0-degree-dash-in-the-installed-game.png`.
The staged dll was rebuilt from HEAD before the run and already held the note: both of its strings,
`ctrl+f12 to enable techdisc` and `ctrl+f12 to disable techdisc`, are in the dll as UTF-16. One line
in the game's own log looks like the mod's and is not: `Unable to use a named GUIStyle without a
current skin` appears in every player log of this build, sandbox copy included, on runs where the
box was built as UGUI.

## Side step: how a step works, and where the disc leaves from

The game's own lean-out is a **hold**. Its bindings read a control held while the move
happens — the mouse's middle button with a sideways move, the gamepad's left trigger or the
left stick pushed sideways (`InputActions` map actions `LeanOutLeft` / `LeanOutRight`), and
`PlayerInput` keeps it as a mode that is switched on and off again
(`OnXStepModeChanged(active, snapToPosition)`). Nothing on the keyboard is bound to it, and a
Tech Disc throw arrives over the network while nobody is at the keyboard at all, so a position
you hold a key to keep is a position you cannot throw from.

The mod's own side step (`src/TechDiscInput.Il2Cpp/SideStep.cs`) is a tap instead — `Z`, `X`
and `Backspace`, listed with what each press does in the readme's side-step table.

One press is one step of `Controls.SideStepDistanceM` (1 m, about 3.3 ft), taken over
`Controls.SideStepSeconds` (0.45 s) so the player walks it rather than appearing at the end
of it, and the player **stays where the step landed** — through the throw and the flight after
it. Press again for another step in the same direction, or press the other key to step back;
`Controls.SideStepMaxM` (5 m) caps how far from the lie the mod asks for, so a run of presses
cannot walk you out of the playing area. `Controls.SideStep` off puts the keys away and leaves
the game's own lean-out controls the only ones. Nothing is held: a Tech Disc throw arrives over
the network with nobody at the keyboard, which is what this control is for.

Left and right are the aim's left and right, so a step goes sideways to the line being thrown
and the aim itself is untouched: the aim holder travels with the player, pointing where it
pointed. What ends a shift is the game moving the player itself (the next lie, a re-throw, a
restarted hole): the step belonged to the lie it was taken from, so the next one starts from
where you stand now.

**Where the disc leaves from.** The game puts the disc at where the player stands — measured on
Canon Park 1, the player 2 m right of the lie at (551.7, 40.4, 592.5) and the disc placed at
(552.0, 41.2, 592.8), the usual 0.35 m between feet and release point — so a throw after a step
leaves from the stepped spot. Checked with a Tech Disc throw thrown from a stepped lie:

```text
side step: the game moved the player to a new lie at (553.5, 40.4, 591.6) - the step is dropped and the next one starts from here
side step: right 1 m (3.3 ft), taken over 0.45 s, asking for 2 m (6.6 ft) from the lie
side step: the player stands 2 m (6.6 ft) from the lie, +2.0 m from the line being thrown (right of it), at (551.7, 40.4, 592.5), and stays there - the throw leaves from here
after the call: ... player=(551.7, 40.4, 592.5) discPos=(552.0, 41.2, 592.8)
launch: mph=51.3 rpm=921.5 ... source=techdisc throw 1795809504 start=(552.0, 41.8, 592.4) sidestep=2 m (6.6 ft) right of the lie
```

**The tee is the game's, not the mod's.** On the tee pad the game puts the player back on the
spot it chose for them when the throw starts, and the disc leaves from there: the same check on
the tee box left `after the call: ... player=(541.9, 40.0, 674.0)` — back at the lie, not the
0.3 m the player had been stepped to — and the release line reads `sidestep=none`. A step on
the tee still moves where you stand and what you are aiming at, which is what you use it for
while lining up; the tee shot itself comes off the pad, because that is the game's rule
(`PlayerInput.UpdatePlayerPositionOnTeepad`, `PlayerBehaviour.IsPositionAtTheTeepad`,
`HoleSettings.IsOnActiveTeepad`). Every shot after the first is thrown from wherever the step
put you.

Everything said about a step is **measured from the player**, never from what was asked for, so
the game having its own say about a position shows up rather than being hidden:

```text
side step: the lie is at (553.5, 40.4, 591.6) - a step starts from here
side step: right 1 m (3.3 ft), taken over 0.45 s, asking for 1 m (3.3 ft) from the lie
side step: the player stands 1 m (3.3 ft) from the lie, +1.0 m from the line being thrown (right of it), at (552.6, 40.4, 592.1), and stays there - the throw leaves from here
side step: the game kept the player at 0.6 m (2.0 ft) from this lie, not 2 m (6.6 ft) - it does not let them stand that far from it, so the next step starts from here
sidestep  +1.0 m (3.3 ft) right of the lie            <- the box on the left edge, while you line up
```

`launch:` carries `start=` and `sidestep=` for exactly this reason: a drift line measures the
flight against the aim line from the throw's own start, so it cannot see a start that moved —
with `start=` beside the lie's own position, the shift on the disc is readable. `after the call:`
prints the player's and the disc's positions at the moment the game took the throw, which is
what says whether the throw left from the step or from the lie.

The keys are chosen from the ones this build's `InputActions` bind nothing to — its gameplay
map uses `W A S D E F R H N C`, `space`, `enter`, `escape`, `shift`, `ctrl` and `alt` — so a
step does not also change the disc, the throw style or the runup. Like the mod's other keys
they are read from `Keyboard.current` in the plugin's frame loop, and each press is taken on
`wasPressedThisFrame` rather than `isPressed`: a key injected and released inside one frame is
invisible to `isPressed` on both frames, and a bare injected Backspace was measured producing
nothing while only `isPressed` was read.

## Build and run against the shipped game (IL2CPP)

```powershell
# proxy assemblies for the install you are targeting (regenerate after every game update)
tools\gen-proxies.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters"

# BepInEx 6 Unity.IL2CPP deploy folder + the staged plugin
tools\build-deploy-il2cpp.ps1

# point a *copy* of the game at the mod (2 files added, nothing removed)
robocopy "G:\Games\steam_joe\steamapps\common\Disc Golf Masters" _sandbox\game-full /E
tools\install-mod.ps1 -GameDir "G:\work\git\DiscGolfMasters_TechDiscMod\_sandbox\game-full"
_sandbox\game-full\"Disc Golf Masters.exe"
# read _sandbox\deploy-il2cpp\BepInEx\LogOutput.log
```

In game — only F9, F10 and F12 reach Unity here, so each key carries a tap and a
hold action (injected Ctrl/Shift/Alt read as unpressed, and injected mouse input
never reaches Unity's Input System, which is why menus are pressed from inside the
mod):

| key | tap | hold (≥ 0.6 s) |
|---|---|---|
| F9 | UI driver: step the button pointer | one scripted throw (on a hole) |
| F10 | log every throw-input sample | toggle the launch override (nose / spin / wobble / speed, from `BepInEx/config/com.techdisc.input.cfg`) |
| F12 | UI driver on/off, dumping every `Button` with its path and screen rect | the game's own debug UI: speed, RPM, hyzer, nose, input count |
| Ctrl+F12 | the throw source: TechDisc link on/off, said in the log and on the panel (nothing is requested while it is off) | the same: Ctrl held at any point during the press decides what the release does |

The EA build shows a "game modification identified" dialog on launch; Enter
dismisses it and only online play is lost. Launch parameters are edited in the
config file and picked up on the next start (interop assemblies are cached, so a
restart is ~20 s). Close the game before rebuilding — the loader holds the dll.

`tools/drive-to-hole.sh` is the scripted end-to-end run: launch, walk
`SOLO → CANON PARK → PLAY` with the UI driver, throw, and print the launch line.

## Build and run the proof-of-concept (Mono demo)

```powershell
# build the plugin and stage it next to the sandbox deploy folder
tools\build-deploy.ps1

# point the game install at the mod (adds 2 files to the game folder, removes nothing)
tools\install-mod.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo"
# launch from Steam (the Steam client must be logged in — the game exits if Steamworks init fails)
# in game:
#   F10      log every throw-input sample
#   Ctrl+F9  fire one scripted throw (while on a hole)
#   Ctrl+F8  toggle the launch override (spin / nose angle / wobble / speed)
#   Ctrl+F11 the game's own debug UI: speed, RPM, hyzer, nose, aim angle
tools\uninstall-mod.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo"
```

What has already been run and recorded: BepInEx injects into this build, Harmony
patches attach to `Dgm.InputHandler`, `Dgm.PlayerBehaviour` and `Dgm.DiscBehaviour`,
and the plugin's frame loop runs. Gameplay verification (an actual throw, and the
launch override changing flight) needs the demo launched from Steam, which needs a
logged-in Steam client — see the plan's Stage 1.

The plugin compiles against the game's own `Managed/*.dll`. On a fresh clone there
is no `_sandbox` copy yet, so either make one:

```bat
robocopy "G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo" _sandbox\game /E
```

or build straight against the install:

```powershell
tools\build-deploy.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo" -DeployDir "G:\work\git\DiscGolfMasters_TechDiscMod\_deploy"
```

## How a throw reaches the disc: the recent window, and numbers held in memory

**Only throws that arrive while you play are thrown.** The shipping path is the long-poll
`GET /v2/throws/latest/wait`, armed with a server-time cursor, and `RecentWindowSec` (120 s
against Tech Disc's clock) says whether a throw is yours-now or history. Nothing reads the
account's history into the game: a throw outside that window is shown on the panel and never
armed, and the one harness switch that used to `GET /v2/throws/latest` on connect
(`Debug.LoadLatestThrowOnConnect`) is gone. A throw's four numbers are held in memory
(`LaunchOverride`) for the one disc that flies with them and are dropped when it does — they
are never written to the `Launch.*` config entries, which BepInEx saves, so no past throw
survives into the next session. Measured: a stub throw armed `mph=58.3 rpm=1120.0
hyzer=10.0 nose=4.0 elev=6.7` and flew 271.9 ft; the very next swing, nothing armed, flew
`mph=53.1 rpm=1079.3 ... source=game controls` at 181.0 ft.

## A throw already on the account, thrown again as test data

The API hands a client
no list and the mod reads no history, so the way to play one of your past throws is to
capture it and replay it: `tools\reader.cmd latest --raw-out <path>` writes the record as the
API sent it (numbers unrounded, the id and the disc kept), and
`tools/techdisc-stub.py --replay <path> --replay-after <sec>` answers the long poll with that
record restamped to its own clock, which is what puts it inside `RecentWindowSec` — the
numbers are the account's, only the arrival is new. Measured on the shipped build, Canon Park
1, the account's newest throw `1795809504` armed `mph=51.3 rpm=921.5 hyzer=9.7 nose=7.6
launch=2.1` and threw at `elev=2.1 (game -0.0 + tech 2.1), course tilt 5.0 dropped`, landing
76.9 ft - `screenshots/techdisc-inputs-after-the-throw.png` shows the panel naming those inputs
with `thrown  (you release)` after that disc flew. The capture holds your account's
own data, so it belongs in `_sandbox/`, never in the repository.

## The launch angle: added to the game's, on a 0-degree base

The game has no launch-angle field — its elevation lives in `Throw.direction`'s y
component, built as *aim pitch + the hole's own tilt* (`PlayerDrive.launchAngleModifier`,
about 5° on Canon Park 1). `LaunchTuner` reads that angle back out of the vector before the
disc is released and then:

* `LaunchAngleMode = Add` (default) — the Tech Disc's `launchAngle` is **added** to the
  game's angle. `Replace` is what the calibration runs used to measure one angle alone.
* `KeepCourseLaunchAngle = false` (default) — the hole's tilt is dropped, so the angle
  **starts at 0**: what is in the throw is the aim you are holding plus what the Tech Disc
  reported. Set it to `true` to keep the game's course tilt as well.
* **The game's angle is read up-positive.** The aim pitch is the elevation of the direction
  the disc flies along — `AngleProjection.ElevationDeg` of the aim holder's `forward`, so an
  aim held above level is positive, an aim held below it negative, level is 0. The game's own
  number for that pitch, `PlayerBehaviour.GetAimUpAngle`, is the aim holder's local euler x,
  and Unity tilts a transform downward for a positive X, so it signs the aim the other way
  round; used as the base it turned an uphill aim into a lower release and a downhill aim into
  a higher one. The base is the direction itself now, which is the convention `LaunchTuner`
  tilts the vector with, the panel's `aim` number and the dash on the view all use: aiming
  uphill raises the release, aiming downhill lowers it, and the `angle` line's sum is what the
  disc is thrown with.
* The box on the left prints the same in one line: `angle  aim +1.1 + tech +9.2 = +10.3`,
  `angle  +9.2  (the whole angle)` in `Replace`, and `angle  aim +1.1  (the game's own)` when
  nothing is armed. The gauge it used to draw - a white tick at 0° and two marks - is gone:
  three numbers on one line say it in far less room, and the game already shows its own
  launch angle at the middle of the screen.

The log line says the arithmetic at release:

```
launch override: nose->6.6 hyzer->13.8 elev->9.1 (game -0.2 + tech 9.2), course tilt 5.3 dropped mph->53.5 rpm->972.1 [source: techdisc throw 1795136250]
```

Measured on the shipped build, Canon Park 1, with a throw from the account behind the play
token in this Task (`_sandbox\run-real.sh`, scratch): the game's own controls give
`mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=5.3`, landing 273 ft; the same tee with that
Tech Disc throw gives `mph=53.5 rpm=972.1 hyzer=13.8 nose=6.6 elev=9.1`, landing 228 ft,
33 ft left of the aim line — more hyzer and a higher release, which is what the API's
`secondaryType: Hyzer` on that throw describes. `TechDisc.InvertHyzer` and
`TechDisc.InvertSpin` are left off: positive hyzer drifts left for an RHBH throw, which is
the game's own convention, and the game's `launchRPM` is a positive magnitude.

## The launch angle on the aiming view: the 0-degree dash

The crosshairs are the middle of the screen, but a launch angle is measured from level, not
from the middle of the screen. So the mod draws the level direction, and the angle on top of
it (`Debug.ShowAngleLines`, on by default; off draws nothing on the view, and the box is the
separate switch `Debug.ShowStatusHud`). Both marks are **a dash at the crosshairs**, as wide
as three characters of their own label font - `AngleLines.DashChars` times the 0.6 em that
font draws and the label's 12 px, so 21.6 px. A segment across the view was the first shape,
and it laid its pixels over the game's own aim marker, which is what sits at the crosshairs;
what is wanted is the gap between that marker and the level direction, read against a mark no
bigger than the word beside it.

* **A pale dash at 0 degrees** - the azimuth the aim holder points along, flattened to 0
  elevation (`AngleProjection.Level`), projected through the game's own camera. Where it lands
  is that camera's answer rather than a fixed pixel, so a view that pitches moves it, and the
  gap between it and the crosshairs is the angle.
* **A green dash at the angle the disc would leave at**, while a launch angle is armed - the
  same aim tilted to `StatusHud.ReleaseDeg()`, which is the arithmetic `LaunchTuner` puts on
  the vector the disc flies with and the number the box prints. Nothing armed, no green dash:
  the `0°` dash alone is the game's own angle, because 0 is a real angle someone could throw.
* **Both only while a shot is being lined up.** They are drawn while the player is in a state
  the game releases a disc from (`PlayerState.ReadyToThrow`, `PlayerState.RunupOngoing`) and go
  when the disc is thrown - in flight, while the camera follows it, on a lie-to-lie dialog, on
  a menu - and come back at the next teepad or lie. A throw already away has no angle left to
  aim at; the box on the left is the separate switch, and it keeps saying what that throw
  carried.

Each dash is a semi-transparent segment with its label (`0°`, `+15.2°`) at its right end, on
its own canvas above the status box. The aiming dash and the box read the same
`StatusHud.ReleaseDeg()`, so the number beside the crosshairs and the number in the box cannot
disagree, and the vector the disc flies with is tilted by the same
`AngleProjection.WithElevation` the green dash is drawn with.

What the dashes claim is direction arithmetic, so it is checked without throwing a disc:
`tools\panel-test.cmd` compiles `AngleProjection.cs` and checks that the flattened direction
is level and keeps the aim's azimuth, that tilting an aim to an angle puts exactly that angle
in the vector, and that an aim above level is a positive angle, an aim below it negative, and
a Tech Disc angle added to either moves the release the same way up.

Measured on the shipped build (`_sandbox\run-sign.sh`, `_sandbox\run-account-shot.sh`, scratch:
Canon Park 1): the dash spans x 948-972 at rows 538-541 of a 1920x1080 window - 22 px, three
characters of the 12 px label - in the middle of the view, which is where the level direction of
a level aim (`angle  aim 0.0  (the game's own)`) belongs. With the account's replayed throw
armed at `+2.1` on an aim the box read as `+0.2`, the box prints
`angle  aim +0.2 + tech +2.1 = +2.3` and the green dash is on rows 504-506 - 35 px above the
pale one, which is 2.3 degrees at that camera's field of view (~16.6 px per degree in the middle
of the view) - in `screenshots/techdisc-aiming-dashes.png`. That disc left the hand at
`elev=2.1 (game -0.0 + tech 2.1), course tilt 5.0 dropped`: the sum at the release, from the aim
as it was then, which is the same arithmetic the dash was drawn from. Nothing armed draws no
release dash at all, and mid-flight the view carries no dash either,
`screenshots/techdisc-dashes-gone-in-flight.png`; at the next lie, 85 ft from the basket, the
`0°` dash is back on rows 500-503 - that lie's horizon - in
`screenshots/techdisc-0-degree-dash-at-a-lie.png`.

Its shape is the reason "I don't see the 0 degree line" is not the same complaint as "the pane is
gone": X0.m.19 made the mark a dash, so there is no horizontal line across the aiming view to
look for — the mark is 22 px at the crosshairs with its `0°` label, and it is absent in a menu, on
a dialog and over a flying disc by design. In the installed game, with the loader switched back on
and the source on the game's own controls, it is x 944-975 on rows 538-541 of a 1920x1080 window —
the same 22 px mark measured before — with its `0°` label from x 979, below the game's own
`341 FT` marker, in `screenshots/techdisc-0-degree-dash-in-the-installed-game.png`.

It is a projection rather than a sticker, which the earlier long-line run showed and the dash
keeps: the same mark sat on rows 540-542 on Canon Park 1's tee and on rows 509-511 once the
camera had pitched to follow the disc.

One thing the harness cannot show: an aim held above or below level. Injected mouse input does
not reach Unity's mouse device here, and arrow keys and clicks leave the aim where the lie put
it - the box read -0.4 to 0.0 degrees across every input tried on hole 2 - so a pitched aim
needs a hand on the mouse. What is measured instead are the claims that do not depend on it:
the armed angle's dash sits at exactly that angle above the level dash, the level dash moves
when the view pitches, and the aim's angle is the elevation of the direction the disc leaves
along, which is the sign the throw is tilted by.

## The throw's numbers on screen, as soon as the throw is registered

A throw the link reads from the API is registered then and there, and the box prints it under
the angle line: one line per input, a label and a number, at a body font of 20 px so the five
numbers are readable from across the room. It shows before a disc has flown with those numbers,
because the question on the tee is "what will this disc leave with", not "what flew last". The
whole box for a throw that carries all five inputs looks like this:

```
TECH DISC
listening api.techdisc.com - throw detected
angle  aim -0.1 + tech +9.2 = +9.1
throw 1795136250  4 s ago  RHBH / Hyzer
armed  (auto release)
speed 53.4 mph
spin -972.1 rpm -> 972.1
hyzer +13.8°
nose +6.6°
launch +9.2°
```

`screenshots/techdisc-inputs-armed-on-the-tee-panel.png` is that block on the shipped build -
the account's own throw replayed through the stub, `armed  (you release)` on the tee before any
disc carried it - and `screenshots/techdisc-inputs-after-the-throw-panel.png` the same box
reading `thrown  (you release)` after a disc flew with it, in
`screenshots/techdisc-inputs-after-the-throw.png` beside the game's own corner UI.

The first three lines are the box's own - the source, the link, the release angle - and
`tools\panel-test.cmd --print` prints everything from `throw` down, which is
`TechDiscThrowState.PanelBlock`, without the game. What the five inputs are, and what the
throw also carries:

| the Tech Disc throw | where it goes in the game | what the line says |
|---|---|---|
| `speedMph` | `Throw.launchSpeed` | `speed 53.4 mph` |
| `spinRpm` (negative for backspin) | `Throw.launchRPM` | `spin -972.1 rpm -> 972.1` when the magnitude or `TechDisc.InvertSpin` changed it, and one number when it did not |
| `hyzerAngle` | `Throw.initialHyzerAngle` | `hyzer +13.8°`, or `hyzer +13.8° -> -13.8°` when `TechDisc.InvertHyzer` flips the sign |
| `noseAngle` | `Throw.initialNoseAngle` | `nose +6.6°` |
| `launchAngle` | `Throw.direction` — there is no elevation field, so the aim pitch plus this tilts the vector | `launch +9.2°`: the throw's own angle. What it is added to - the aim above it, or nothing in `LaunchAngleMode = Replace` - is the `angle` line's business |
| `wobble` | nowhere: the game's own wobble torque stands | not on the box at all. The throw's log line names it, and the box has no room to spend on a value the game does not take |
| `discPresetId`, `flightNumbers` | nowhere: the game flies the disc of the hole, whatever the throw was made with | not on the box either. The preset the throw names is looked up from the account's discs (`GET /v2/discs`) and written in the throw's log line and its record line; a box that asked which disc the throw used would be asking about a disc the game is not throwing |

The lines that replace that block say why there is nothing to throw with, in the same few
words: `no throw yet` before the first one arrives, `not armed - a 6.8 mph attempt` for the
low-speed rule (the API sends an attempt with its speed alone, and the mod never applies
one), and `not armed - ApplyThrowToLaunch is off`, `not armed - the source is the game's
controls`, `not armed - older than the recent window`, `not armed - the game threw a putt`
for the four ways numbers arrive without reaching the disc. Each input line then ends in
`  (game)`, which says the game threw its own value, and the reason is said once rather than
on all five lines: a `Text` clips to its rect. A value this throw did not carry prints
`spin --` - never a 0 that looks like a measured zero. The state line distinguishes armed
from thrown: `armed  (auto release)` when no disc has been released with these numbers yet (a
throw that lands while you are walking to the next lie), `thrown  (you release)` once
`LaunchTuner` has released one, the bracket saying who releases the disc
(`TechDisc.AutoThrow`).

`tools\panel-test.cmd` checks those lines and that mapping without the game, the network or
a play token - `== 122 passed, 0 failed ==`, including that no line is longer than the 410 px
the box gives its 20 px body font (the build's font sets a digit at 0.556 em, so about 41
characters; the check stops at 40, because a clipped line is a number nobody can read). It
compiles the plugin's own
`TechDiscThrowState.cs`, `TechDiscPayload.cs`, `MiniJson.cs` and `ServerClock.cs`, the way
`src\TechDiscReader` and `src\TechDiscModGui` compile theirs, so it reads the code that
ships rather than a copy of it: `TechDiscLink` hands the game's config entries to the same
`TechDiscThrowState.ApplyInputs`, and `StatusHud` prints the same
`TechDiscThrowState.PanelBlock`. What it cannot reach is the pixels - the panel is a Unity
Canvas - so a screenshot of a hole is still the check that the block is drawn. The one taken
against the account's own replayed throw is
`screenshots/techdisc-inputs-after-the-throw.png` (the whole frame, the game's own corner UI
next to it) and `screenshots/techdisc-inputs-after-the-throw-panel.png` / `screenshots/techdisc-inputs-armed-on-the-tee-panel.png`
(the box enlarged, `armed` before the release and `thrown` after it).

## The link's state line under the source name

**The line under the source name is the link answering "is it hearing my Tech Disc at all".**
It says the state and the host, in the few characters the box has: `connecting`,
`listening api.techdisc.com`, `listening 127.0.0.1:8099 - nothing new` (the long-poll expired
with 204 and the same cursor went out again), `throw detected (api.techdisc.com)`,
`53.4 mph - an attempt, not a throw`, `a throw 2 h old - too old, not armed`,
`no play token: run tools\techdisc-token.cmd`, `token refused (401) - needs a new one`,
`link error (503: service unavailable) - retry 4 s`, `link off`. Whatever a line leaves out -
the HTTP body, the cursor, the clock skew, the retry backoff - is in the log, and `Short(...)`
cuts a server's own error text to what the box can hold. With the throw source on the game's
own controls the line is `the mod writes nothing: your swing is the throw`, because no
address is what throws then.

## Which clock decides whether a throw is new

Every timestamp the mod reports is Tech Disc's server clock: the cursor that arms the
new-throw wait comes from `GET /v2/time` and from a consumed throw's own `throwTime`, and
this PC's clock is only ever printed as a drift figure — never used to decide whether a
throw is new or recent.
