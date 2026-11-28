# Disc Golf Masters — Tech Disc input mod

Feasibility study, plan and working mod for feeding a **Tech Disc** (a thrown
disc-shaped controller) into **Disc Golf Masters** on Steam as the input to a throw.
The mod loads into the shipped build, reads your throws from Tech Disc, and throws
them in the game: `tools\mod-gui.cmd` opens a window that installs it, turns it on and
off and holds the Tech Disc API key, or `tools\mod.cmd install` and `tools\mod.cmd enable`
do the same from a prompt, and "Play with it" below says what is on screen while you play.

* Task started: 2026-11-24
* Game: Disc Golf Masters, Steam app **2819400** (Spin Off Games / Bonus Stage Publishing)
* Local build studied: the **shipped EA build**, version **0.4.0**, buildNumber **4744**,
  Unity **6000.3.27f1**, scripting backend **IL2CPP**,
  installed at `G:\Games\steam_joe\steamapps\common\Disc Golf Masters`
* Also studied: **Disc Golf Masters Demo**, Steam app **4196270**, build **22567959**,
  installed at `G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo` — that one
  is **Mono**, which is why there are two plugin projects

Everything about modding this game, and the proof that a mod can reach the throw
code, is in **[plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md)**.
Section **4b** is the shipped-game work: the mod loads, drives the menus to a hole,
and a scripted throw releases a disc there with the launch override applied.

## Layout

| Path | What it is |
|---|---|
| `plans/techdisc-input-feasibility.md` | The findings: Steam/store evidence, engine + scripting backend, the throw input pipeline, three mod routes, risks, staged plan |
| `plans/techdisc-api-v2.md` | The TechDisc V2 API as it is published: the four release numbers, the server-time cursor rules that say a throw is new, low-speed attempts, rate limits, and where the play token is kept |
| `src/TechDiscInput.Il2Cpp/` | The plugin for the **shipped** game: BepInEx 6 / IL2CPP, Harmony patches, injected MonoBehaviour frame loop, UI driver that presses the game's own menu buttons, scripted throw, launch override, `AngleProjection` — the direction arithmetic the launch angle and the on-screen lines share — `TechDiscLink` — the API poller that puts a throw's numbers on the override — `TechDiscThrowState`, the throw the mod has registered and what it put on the disc, `StatusHud`, the box on the left edge that says which source is throwing, what the link is doing and lists that throw's numbers at 20 px, and `AngleLines`, the dash at the crosshairs that marks 0 degrees and the dash at the angle the disc leaves at, both only while a shot is being lined up, and `SideStep`, the tap-based side step: `Z`/`X` walk you one step left or right of the aim and leave you there to throw from |
| `src/TechDiscReader/` | The same API at the command line: server time, discs, latest throw, a throw by id, and the documented new-throw wait loop. It compiles the plugin's `MiniJson.cs`, `ServerClock.cs`, `TechDiscTokenStore.cs` and `TechDiscPayload.cs`, so what it tests is what the game runs |
| `src/TechDiscInput/` | The plugin for the **Mono demo**: same idea, BepInEx 5, reflection into the game's `Managed/*.dll` |
| `tools/mod.ps1`, `tools/mod.cmd` | The mod's on/off switch and status: `install`, `enable`, `disable`, `uninstall`, `techdisc-on`, `techdisc-off`, `play-normal`, `status`. `mod.cmd` is the double-clickable wrapper that gets past PowerShell's script-execution policy |
| `src/TechDiscModGui/`, `tools/mod-gui.cmd` | The same switches in a window instead of a prompt: install, on/off, uninstall, the throw source, the API key, the log. "The control panel" below. It runs the `tools\*.ps1` above rather than re-implementing them, and it reads and writes the play token through `TechDiscTokenStore` - the plugin's own file, compiled in here as `src/TechDiscReader` compiles it |
| `tools/gen-proxies.ps1` | Generate Il2CppInterop proxy assemblies from an IL2CPP install (compile-time types) |
| `tools/build-deploy-il2cpp.ps1` | Fetch + stage the BepInEx 6 Unity.IL2CPP deploy folder, build and stage the IL2CPP plugin |
| `tools/build-deploy.ps1`, `tools/install-mod.ps1`, `tools/uninstall-mod.ps1` | Same for the Mono demo; `install-mod.ps1` picks BepInEx 5 or 6 by looking for `GameAssembly.dll` |
| `tools/techdisc-token.ps1`, `tools/techdisc-token.cmd` | Where the play token lives, when it expires, and how to change it (the token is never printed) |
| `tools/reader.cmd` | The command-line reader without needing to type the `dotnet run` line |
| `tools/techdisc-stub.py`, `tools/techdisc-reader-test.sh` | A local stand-in for the API's contract, and the checks that run the reader against it — the cursor rules, the low-speed rule, the skew rule, and the replay of a throw captured from the real API with `--raw-out` |
| `src/TechDiscPanelCheck/`, `tools/panel-test.cmd` | The on-screen throw stats checked without the game: the mapping from a Tech Disc value to a game value, and the lines the panel prints. Compiles the plugin's own files, as the reader and the control panel do |
| `_sandbox/` | Local scratch: copies of the installs + the deploy folders and logs (not in git) |

## Play with it: turning the mod on and off

Nothing here needs a modding knowledge, a game folder you edit by hand, or a Steam
"verify integrity". Two commands, once each:

```bat
tools\mod.cmd install     :: puts the mod's two files in the game folder, switched off
tools\mod.cmd enable      :: from the next launch, the Tech Disc throws for you
```

and to go back to the game exactly as shipped:

```bat
tools\mod.cmd disable     :: the game launches untouched; the files stay, ready to re-enable
tools\mod.cmd uninstall   :: or remove the two files entirely
```

`tools\mod.cmd status` answers "what is where, and which of the two is throwing next time I
launch?" — the game folder, whether BepInEx will load, which plugin dll and when it was
built, where the log is, whether a play token is present, and the throw source at launch. It
also lists any play change the plugin's config file still holds — a launch override left on,
a drive's numbers in a `Launch.*` key, the menu driver allowed — because BepInEx saves that
file and a test run's values survive it.

### Playing with the mouse or gamepad

`tools\mod.cmd techdisc-off` (or `Ctrl+F12` in play) leaves the mod loaded but throws come
from the game's own controls, and then **the mod writes nothing on a throw**: your swing,
and the game's own speed, spin, hyzer, nose and angle, whatever the config file holds. A
putt is the game's own throw in either source — a drive's numbers are never put on a putt
swing, so putting cannot be made to fly like a drive. `tools\mod.cmd play-normal` puts the
plugin's config file back to that play state in one command (`tools/normal-play.cfg` is the
file it copies), and the play token is deliberately not in it.

What the game ships is `tools\mod.cmd disable`: BepInEx does not load at all.

### Side step: one press moves you to one side, and you stay there

The game's own lean-out is a **hold**. Its bindings read a control held while the move
happens — the mouse's middle button with a sideways move, the gamepad's left trigger or the
left stick pushed sideways (`InputActions` map actions `LeanOutLeft` / `LeanOutRight`), and
`PlayerInput` keeps it as a mode that is switched on and off again
(`OnXStepModeChanged(active, snapToPosition)`). Nothing on the keyboard is bound to it, and a
Tech Disc throw arrives over the network while nobody is at the keyboard at all, so a position
you hold a key to keep is a position you cannot throw from.

The mod's own side step (`src/TechDiscInput.Il2Cpp/SideStep.cs`) is a tap instead:

| key | what one press does |
|---|---|
| `Z` | one step to the **left** of the aim you are holding |
| `X` | one step to the **right** of it |
| `Backspace` | walk back to the lie the game put you at |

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

## The control panel: the same switches in a window

For someone who does not want a prompt at all:

```bat
tools\mod-gui.cmd
```

One window, five groups, no tabs:

| group | what it is for |
|---|---|
| Where it is | the game folder and its backend, the deploy folder, the plugin dll and when it was built, the mod's config file, the log — each said as present or missing, never assumed |
| The mod's switch | `Install`, `Turn ON`, `Turn OFF`, `Uninstall`, `Rebuild plugin`, `Refresh`, and starting the game directly or through Steam |
| Throw source | Tech Disc or the game's own controls, plus `TechDisc.AutoThrow` and `Debug.ShowStatusHud` |
| Tech Disc API key | paste a Play token, save it, see its length/fingerprint/expiry, remove it, and "Check it works" against the API the game will call |
| What happened | the output of whatever just ran, and the tail of `LogOutput.log` |

Two rules hold it together. **The window decides nothing the command line decides
differently** — every switch runs the repo's own `tools\*.ps1`, so the panel and `tools\mod.cmd`
cannot drift apart, and the token goes through the plugin's own `TechDiscTokenStore`, which is
why the fingerprint the panel prints is the fingerprint in the plugin's log line. **Nothing
destructive happens quietly**: `Uninstall` asks first, and `Install`, `Uninstall` and `Rebuild`
refuse while the game is running, because the loader holds the plugin dll and the shim.
`Turn ON` and `Turn OFF` stay available while it runs — they only edit
`doorstop_config.ini`, and take effect on the next launch. The key box is masked and its
content is never written to the log pane: that pane is what gets pasted into a bug report.

The same exe answers without a window, which is how a script reads it:

```bat
tools\mod-gui.cmd --status      the state, as text (the panel's "Where it is")
tools\mod-gui.cmd --check-key   the stored key, asked against the API: 200/204 or the error
tools\mod-gui.cmd --selftest    its own checks — no game, no network, no real files touched
```

`--selftest` prints `== N passed, M failed` like `tools\techdisc-reader-test.sh`. It covers the
parts a mistake in would silently get wrong: a key read from the right section (the plugin has
`Enabled` in both `[Launch]` and `[TechDisc]`), a key written back inside its own section, the
deploy folder read out of the doorstop ini rather than assumed, and no report ever containing
the token.

Needs the .NET SDK; the wrapper builds it on the first start. With no argument it opens
`src\TechDiscModGui\bin\Release\net8.0-windows\TechDiscModGui.exe`; with an argument it runs the
same dll through `dotnet`, because a prompt does not wait for a windowed exe and the lines would
land after the prompt came back.

**What the two switches actually are.** `enable` / `disable` change one line in the game
folder's `doorstop_config.ini`: `enabled = true` hands the process to BepInEx, `enabled =
false` leaves it alone. Nothing else is touched, so turning the mod off needs no rebuild
and survives a game update (after an update, re-run `install`, then regenerate the proxies
and rebuild). `techdisc-on` / `techdisc-off` — or **Ctrl+F12 in game** — choose the throw
source, and BepInEx saves that key, so what you last chose in game is what the next launch
starts with.

**Which source is throwing is said on screen**, in a box against the left edge of the
screen, centred vertically, that appears while a hole is loaded: `TECH DISC` in green or
`GAME CONTROLS` in grey, the link's state on one line under it, the release angle under that,
and under those the Tech Disc throw the mod has registered - a label and a number per input,
big enough to read at a glance (`Debug.ShowStatusHud = false` hides the box; the log always
says the source). It is 430 px wide and 280 tall - a 22 px title, a 14 px status line and a
20 px body - and it is placed clear of the game's own UI: the bottom-left corner, where
the "Hold to Replay" prompt appears after a disc has flown, is left to the game, and so is
the game's own launch-angle dial at the middle of the screen. Every throw's log line names
its source too:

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

With `TechDisc.Enabled` on and the token stored, a round plays like this: you throw your
Tech Disc, the mod reads that throw from the API within a second or two, and the disc in
the game releases with your speed, spin, hyzer, nose angle and launch angle
(`TechDisc.AutoThrow`, on by default). Turn `AutoThrow` off if you would rather release
with the game's own controls and only borrow the numbers. A throw only releases when the
game is ready to throw and no disc is in flight — a throw that lands while you are walking
to the next lie arms the numbers and says so instead of firing into a menu.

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

## Read a throw from Tech Disc

`TechDisc.Enabled` (off by default, and `tools\mod.cmd enable` turns it on) makes the
plugin read this account's throws from `https://api.techdisc.com` and put their
`speedMph`, `spinRpm`, `hyzerAngle`, `noseAngle` and `launchAngle` on the launch override;
`ApplyThrowToLaunch` is what lets it write. What the API gives, and how a throw is known to
be new, is [plans/techdisc-api-v2.md](plans/techdisc-api-v2.md).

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

**A throw already on the account can still be thrown, as test data.** The API hands a client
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

### The launch angle: added to the game's, on a 0-degree base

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

### The launch angle on the aiming view: the 0-degree dash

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

### The throw's numbers on screen, as soon as the throw is registered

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

The **play token is not in the plugin and not in the mod's config file**. It sits with the
game's own data, and rotating it is overwriting that file — no rebuild, no restart, the
running plugin notices the change within about a second:

```powershell
tools\techdisc-token.ps1                       # where it is, and when the current one dies
tools\techdisc-token.ps1 -Token "<token>"      # store a new one (or -FromClipboard, -FromStdin)
tools\techdisc-token.ps1 -Clear                # forget it
# %LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters\TechDiscInput\play-token.txt
```

(`tools\techdisc-token.cmd` is the same, for a machine where PowerShell scripts are
"running scripts is disabled" — the default, and why every `.cmd` wrapper here passes
`-ExecutionPolicy Bypass`.)

The control panel writes and reads the same file through the same class: paste a key, save
it, and its length, fingerprint and expiry appear (`tools\mod-gui.cmd`, "The control panel"
above). Neither the panel nor these scripts ever print the key itself.

The command-line reader is the same code without the game, and is how the API is checked
before a session:

```powershell
tools\reader.cmd time       # the server clock, and the drift line
tools\reader.cmd discs      # this account's disc presets
tools\reader.cmd latest     # the newest eligible throw (204 = none)
tools\reader.cmd watch      # the documented new-throw loop
tools\reader.cmd latest --raw-out <path>   # that throw as the API sent it, for a replay
tools\reader.cmd discs --raw-out <path>    # the presets likewise, so the disc is named
bash tools/techdisc-reader-test.sh   # the contract checks, against a local stub
tools\panel-test.cmd        # the on-screen throw stats, checked without the game
```

Or the long form, which is what `.cmd` runs and which needs the .NET SDK:

```powershell
dotnet run --project src\TechDiscReader -c Release -- latest
dotnet run --project src\TechDiscReader -c Release -- throw <id>
                                              # an older throw: the API lists none,
                                              # so an id is the only other address
```

Every timestamp the mod reports is Tech Disc's server clock: the cursor that arms the
new-throw wait comes from `GET /v2/time` and from a consumed throw's own `throwTime`, and
this PC's clock is only ever printed as a drift figure — never used to decide whether a
throw is new or recent.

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
