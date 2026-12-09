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
| `src/TechDiscInput.Il2Cpp/` | The plugin for the **shipped** game: BepInEx 6 / IL2CPP, Harmony patches, injected MonoBehaviour frame loop, UI driver that presses the game's own menu buttons, scripted throw, launch override, `AngleProjection` — the direction arithmetic the launch angle and the on-screen lines share — `TechDiscLink` — the API poller that puts a throw's numbers on the override — `TechDiscThrowState`, the throw the mod has registered and what it put on the disc, `StatusHud`, the box on the left edge that says what the link is doing, lists that throw's numbers at 20 px — the launch angle with the aim it is added to — and puts `arrows aim  z left  x right  backspace = the lie` under them, and `AngleLines`, the dash at the crosshairs that marks 0 degrees and the dash at the angle the disc leaves at, both only while a shot is being lined up, and `SideStep`, the tap-based side step: `Z`/`X` walk you one step left or right of the aim and leave you there to throw from, and `AimKeys`, the arrow keys that steer that aim the way the mouse does - `Up`/`Down` raise or lower the launch angle, `Left`/`Right` turn it sideways, all of it through the game's own `InputHandler.onLeftStickInputChanged` so the game's rate, its +-30 degree cap and its tee-pad limit are the ones that apply, and `ThrowStyle` with `ArmStyleRule`, which moves the game's own forehand/backhand stance (`InputHandler.CurrentInputStyle`, switched with `InputHandler.SetInputStyle` - the game's `F` key call) when a Tech Disc throw was made with the arm the player is not lined up in |, and `TechDiscFlight` with `SimulatedFlight` — option C's flight: the `POST /v2/flights` body and the path it returns, in the simulator's own frame with no Unity type in the file, and the injected component that asks for a throw's path and plays it onto the disc when `TechDisc.SimulatedFlight` is on |
| `src/TechDiscReader/` | The same API at the command line: server time, discs, latest throw, a throw by id, and the documented new-throw wait loop. It compiles the plugin's `MiniJson.cs`, `ServerClock.cs`, `TechDiscTokenStore.cs` and `TechDiscPayload.cs`, so what it tests is what the game runs |
| `tools/mod.ps1`, `tools/mod.cmd` | Put the mod in and say what is where: `install`, `uninstall`, `play-normal`, `status`. There is no on and no off, so `enable` and `disable` are accepted only to say so - `enable` installs, `disable` points at `uninstall` and `play-normal`. There is no throw-source action either: the Tech Disc throws whenever the plugin loads. `mod.cmd` is the double-clickable wrapper that gets past PowerShell's script-execution policy |
| `src/TechDiscModGui/`, `tools/mod-gui.cmd` | The same things in a window instead of a prompt: one `Install` button, `Uninstall`, `Rebuild plugin`, `Refresh`, starting the game, what the mod does in game, the API key, the log. The readme calls it "The control panel". It runs the repo's `tools\*.ps1` rather than re-implementing them, and it reads and writes the play token through `TechDiscTokenStore` - the plugin's own file, compiled in here as `src/TechDiscReader` compiles it |
| `tools/gen-proxies.ps1` | Generate Il2CppInterop proxy assemblies from an IL2CPP install (compile-time types) |
| `tools/build-deploy-il2cpp.ps1` | Fetch + stage the BepInEx 6 Unity.IL2CPP deploy folder, build and stage the IL2CPP plugin |
| `tools/dgm-paths.ps1` | Where the game install is and where the mod's files are, dot-sourced by the scripts below so they all answer the same way: Steam's registry entry, its library folders, the app manifest for app 2819400, then the usual library roots; and the deploy folder read out of the game's own `doorstop_config.ini` |
| `tools/install-mod.ps1`, `tools/uninstall-mod.ps1` | Put the mod's two files in a game folder and take them out again; `install-mod.ps1` writes its own marker in the ini and refuses a folder with no `GameAssembly.dll` |
| `installer/techdisc-mod.iss`, `installer/install-notes.txt`, `installer/README-installed.txt` | The setup program: Inno Setup script that finds the game the same way and puts BepInEx, the plugin, the panel and the tools in the mod's own folder - `C:\Games\DiscGolfMasters_TechDiscMod` unless another is chosen - gives the game the two files that load them, and writes the ini from its own paths; what it says before installing, and the readme it leaves behind |
| `tools/build-installer.ps1`, `tools/build-installer.cmd` | Stage the payload (loader, BepInEx, dotnet, plugin, config with the launch override off, panel publish, tools), refuse to compile when a staged file is missing, take the version from `tools/mod-version.psm1` and hand it to the plugin build, refuse to compile a setup program whose version is not the plugin's, and compile the setup program with ISCC |
| `tools/mod-version.psm1`, `tools/mod-version.ps1`, `tools/mod-version.cmd` | The mod's version string, worked out from git rather than typed: the newest release tag reachable from HEAD (`v0.1.43`, and `v0.1.0` was the first), the commits since it added to the last number, and the first 8 characters of HEAD after a `+` — `0.1.16+ca6fca8a`. The module holds the scheme, the `.ps1` is its command line (`-Show`, `-OutFile`, `-PropertyValue`) and the `.cmd` runs that; `-selftest` checks the scheme on throwaway repos |
| `tools/techdisc-token.ps1`, `tools/techdisc-token.cmd` | Where the play token lives, when it expires, and how to change it (the token is never printed) |
| `tools/reader.cmd` | The command-line reader without needing to type the `dotnet run` line |
| `tools/techdisc-stub.py`, `tools/techdisc-reader-test.sh` | A local stand-in for the API's contract, and the checks that run the reader against it — the cursor rules, the low-speed rule, the skew rule, and the replay of a throw captured from the real API with `--raw-out`. `--forehand` says its injected drive as a sidearm throw and `--inject-second-after` sends a second throw with the other arm, which is how a game run measures the stance switch in both directions. It answers `POST /v2/flights` too — a flight path in the documented arrays, with the endpoint's two refusals — so `TechDisc.SimulatedFlight` can be run in the game with nothing real asked of it |
| `src/TechDiscPanelCheck/`, `tools/panel-test.cmd` | The on-screen throw stats checked without the game: the mapping from a Tech Disc value to a game value, the lines the panel prints, and the forehand/backhand stance table the switch reads — and the flight request's body, the path read back from a response, and the frame map the simulated flight crosses. Compiles the plugin's own files, as the reader and the control panel do |
| `_sandbox/` | Local scratch: copies of the installs + the deploy folders and logs (not in git) |

## Installed means loaded — there is no switch

One line decides whether the mod loads: `enabled = true` in the game folder's
`doorstop_config.ini` hands the process to BepInEx, `enabled = false` leaves it alone. An
install writes it `true` — `tools\install-mod.ps1` and the setup program both — so
installed means working and there is nothing to turn on afterwards. Nothing takes it back
except taking the mod out: `tools\mod.cmd uninstall` (or the setup program's own Uninstall,
which knows every file it put down) removes the loader and the ini, and the game then starts
exactly as shipped. `enable` and `disable` are still accepted at a prompt so that an old note
does not error: `enable` installs, and `disable` says there is no switch and names
`uninstall` and `play-normal`. The panel writes no `doorstop_config.ini` at all — it runs
`tools\mod.ps1`, which is the only writer besides the setup program.

There is no `techdisc-on` / `techdisc-off` and no in-game chord for the throw source either:
with the plugin loaded the Tech Disc throws. What is left to change is what a throw *writes*:
`tools\mod.cmd play-normal` still
writes the plugin's config back to the game's own play — which now means that nothing is
armed, so no numbers go onto any disc — and it drops the two keys the plugin stopped
reading, `TechDisc.Enabled` and `Debug.LaunchOverrideInGameControls`, which a stale file
can still hold and which say nothing.

## The control panel: the rules it is built on, and how it is built

Two rules hold it together. **The window decides nothing the command line decides
differently** — every switch runs the repo's own `tools\*.ps1`, so the panel and `tools\mod.cmd`
cannot drift apart, and the token goes through the plugin's own `TechDiscTokenStore`, which is
why the fingerprint the panel prints is the fingerprint in the plugin's log line. **Nothing
destructive happens quietly**: `Uninstall` asks first, and `Install`, `Uninstall` and `Rebuild`
refuse while the game is running, because the loader holds the plugin dll and the shim.
There is no on/off action left to keep available while the game runs: an install or an
uninstall is the only thing that touches the loader, and both need the game closed. The key box is masked and its
content is never written to the log pane: that pane is what gets pasted into a bug report.

`--selftest` prints `== N passed, M failed` like `tools\techdisc-reader-test.sh`. It covers the
parts a mistake in would silently get wrong: a key read from the right section (the plugin has
`Enabled` in both `[Launch]` and `[TechDisc]`), a key written back inside its own section, the
deploy folder read out of the doorstop ini rather than assumed, the Steam records that name the
install folder, the widths a small window wraps to, the wheel's and the keyboard's scroll
arithmetic including the clamp at both ends, and no report ever containing the token.

The window is a scrolling page, not a fixed-height form: one `AutoScroll` panel holds a table
that sizes itself to its content, every group is `AutoSize` in both directions, and the only
absolute height left is the log box, which scrolls inside itself. Absolute row heights are what
cut a group off before. A short window therefore moves the bottom of the page behind a
scrollbar; a narrow one rewraps - `MainForm.PageWrap.For(clientWidth)` is the arithmetic, and
`--selftest` checks it - so a long path takes a second line instead of ending at the right
edge. `WM_MOUSEWHEEL` is routed by a message filter to the scrollable control under the pointer,
which is what makes the wheel scroll the page over a label or a button, and the log box over
the log box: Windows otherwise sends the wheel to whatever holds the focus. `ProcessCmdKey` does
the same for the keyboard, because the page holds no focus of its own.

What each of those does was measured on the real window at its 656x459 size by
`_sandbox\scroll-measure.ps1`, which scrolls with the wheel, the keys and the scrollbar and
reads the page's position off the banner's own screen row (the topmost UIA element is a title-bar
button, so a ruler taken from it measured the title bar, not the page):

* the wheel clamps at both ends — scrolled past the bottom it stops at 930 px with no content
  below the client's bottom edge, scrolled past the top it stops at 0;
* a wheel **inside the log box** scrolls the log and leaves the page where it was (930 → 930, the
  log's own pixels changed); a wheel **over a label** scrolls the page (930 → 546 → 930) and leaves
  the log's pixels unchanged;
* `PageUp` 930 → 510, `PageDown` → 930, `Home` → 0, `End` → 930, and `PageUp` with the log clicked
  scrolls the log rather than the page;
* arrow keys are left to the focused control — they move focus between the buttons (`Refresh` →
  `Start the game`) rather than scrolling, which is what a dialog's arrows are for, and that is
  why `PageScrollApplies` gives the page the arrows only when nothing focusable has the focus;
* dragging the scrollbar's thumb 144 px down moved the page 0 → 503 px. The bar is Windows' own on
  `Panel.AutoScroll` — nothing in the panel draws it — so the thumb's rows are read from the
  pixels at the client's right edge (track ≈ 240 grey, thumb ≈ 205) and the page is what had to
  follow it.

Needs the .NET SDK; the wrapper builds it on the first start. With no argument it opens
`src\TechDiscModGui\bin\Release\net8.0-windows\TechDiscModGui.exe`; with an argument it runs the
same dll through `dotnet`, because a prompt does not wait for a windowed exe and the lines would
land after the prompt came back.

## The status box: what it says, how big it is, and where it sits

**The Tech Disc's side of the throw is said on screen**, in a box against the left edge of
the screen, centred vertically, that appears while a hole is loaded: `TECH DISC` in green,
the link's state on one line under it - with the arm and the hand the game throws with after it -
the release angle under that, what the arrow keys have
turned that aim, where the side step left you, and under those the Tech Disc throw the mod has
registered - a label and a number per input, big enough to read at a glance
(`Debug.ShowStatusHud = false` hides the box; the log always says what wrote a throw). It is
430 px wide and 350 tall - a 22 px title, a 14 px status line, a 14 px line under it for the one
warning the box carries (a throw whose hand is not the game's), a 20 px body of nine lines and a
14 px note under it - and it is placed clear of the game's own UI: the bottom-left corner, where
the "Hold to Replay" prompt appears after a disc has flown, is left to the game, and so is the
game's own launch-angle dial at the middle of the screen.
Every throw's log line names what wrote it too:

```
launch: mph=53.5 rpm=972.1 hyzer=13.8 nose=6.6 elev=9.1 ... source=techdisc throw 1795136250
launch: mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=5.3 ... source=game controls
```

The second line is what a throw with nothing armed still reads: the game's own swing gives
the disc its numbers, and the source of that line is `game controls` whether or not the
plugin is loaded. Measured from Canon Park 1's tee with nothing armed, after a test run's
config file had been cleared with `tools\mod.cmd play-normal`: `mph=53.1 rpm=1079.3
hyzer=0.0 nose=0.0 elev=4.8`, 275.0 ft, 38.6 ft left of the aim line — the game's own throw.

**The note under the block is the keys that move you and the aim**: `arrows aim  z left  x
right  backspace = the lie`, in the smallest type on the box. It is the one line on the box that
offers an action rather than reporting a reading, and neither the arrow keys nor the side step
has a control of the game's own to point at - the two lines above the numbers say where the aim
and the last step left you, this says what presses them. It replaced the note that named
`Ctrl+F12`, which went with the throw-source switch; the measurement of that note is kept below
because it is what sized the box.

Measured at 1920x1080 with `_sandbox/run-off.sh`, which drives to Canon Park 1 and shoots:
the darkened backing spans rows 387..691 - the box is centred, so the 25 px it gained went 12
rows up and 12 down, and the course sign below it is still the game's - with the note's glyphs
on rows 666..674, eight rows under where the longest body line lands. That gap is the whole of
why the body is sized by its longest body: this build's font puts its 20 px lines on a 23 px
pitch, and a `Text` clips to its rect rather than growing, so a line past the rect is not drawn
at all. The longest body was eight lines (the angle line, the side step line and the throw's six)
at 205 px; the arrow keys' turn line makes it nine, so the body rect is 228 px and the box 328.
The box is centred vertically, and that centring is what the rows above follow: 305 tall put its
top at (1080 - 305) / 2 = 387, which is exactly the row the measured backing starts on, so 328
tall puts it at 376 and its bottom at 704 - 13 rows higher and 13 lower, and the note's glyphs land
on rows 679..687 by the same arithmetic, still above the game's own bottom-left corner.

The hand warning's line is what took it from 328 to 350 px, sitting between the status line and the
body (`WarnY`, `WarnH` 19 px at the status font) so the numbers below it do not jump when a throw
arrives with the wrong hand. Read off a screenshot of the mismatch run at 1600x900
(`_sandbox\lefty-series.sh`, scratch): the title, the status line with its arm and hand words,
the amber warning, the nine body lines including the launch line and the key note under them, all
inside the box, with the game's `Hold to Replay` prompt still below it.

**The box needs the loader, and that is the whole of "the pane is gone".** It is drawn by the
plugin, so with BepInEx not loading nothing is drawn — no box, no dashes, no `TechDiscInput`
lines in the log — and the game is the one as shipped. The paragraph below is the record of a
2026-11-28 measurement taken while an on/off switch still existed; `enabled = false`, `MOD IS OFF`,
`GAME CONTROLS` and `Ctrl+F12` are all gone from the mod, and what loads now is decided by the
install alone. Measured on the installed game:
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
happens — the mouse's middle button with a sideways move, the gamepad's left and right triggers,
the left stick pushed sideways — and `PlayerInput` keeps it as a mode that is switched on and
off again (`OnXStepModeChanged(active, snapToPosition)`, `xStepModeChangedEvent`,
`PowerBarUI.OnXStepChanged`; the runup shares that mode, which is why the mod reads
`InputHandler.IsSidestepActive()` for the lean-out rather than the mode flag). Nothing on the
keyboard is bound to it, and a Tech Disc throw arrives over the network while nobody is at the
keyboard at all, so a position you hold a key to keep is a position you cannot throw from.

The mod's own side step (`src/TechDiscInput.Il2Cpp/SideStep.cs`) is a tap instead — `Z`, `X`
and `Backspace`, listed with what each press does in the readme's side-step table.

One press is one step of `Controls.SideStepDistanceM` (1 m, about 3.3 ft), taken over
`Controls.SideStepSeconds` (0.45 s) so the player walks it rather than appearing at the end
of it, and the player **stays where the step landed** — through the throw and the flight after
it — because the mod **holds** them on that spot. Press the other key to step back one step at
a time, `Backspace` walks back to the lie. `Controls.SideStepMaxM` (1 m) is the reach either
way: it is a step to one side, not a walk away from the shot being lined up, and a press past
it says so rather than moving further. `Controls.SideStep` off puts the keys away, takes the
hold off, and leaves the game's own lean-out controls the only ones. Nothing has to be *held on
the keyboard*: a Tech Disc throw arrives over the network with nobody at the keyboard, which is
what this control is for.

Left and right are the aim's left and right, so a step goes sideways to the line being thrown
and the aim itself is untouched: the aim holder travels with the player, pointing where it
pointed. What ends a shift is the game moving the player to its own lie (the next lie, a
re-throw, a restarted hole): the step belonged to the lie it was taken from, so the next one
starts from where you stand now. The mod moved the player itself, so a distance between the
player and the lie cannot tell "the game relocated them" from "the mod stepped them sideways".
Two of the game's own numbers are read every standing frame instead — `GetCurrentLieDistanceToBasket`
and `GetCurrentThrowCount` — and a change in either only ends a step when the player is also
off the spot the mod left them on. Measured on Canon Park 2 before that was settled: the throw
count moves a frame or two after the game relocates the player, and the lie distance is a
`CeilToInt` of the distance to the basket, so a basket settling by a centimetre flips it, and
either read on its own dropped a step the player was still standing on, at the very spot they
had been stepped to.

**Where the disc leaves from.** The game puts the disc at where the player stands — measured on
Canon Park 1, the player stepped 1 m right of the lie to (540.9, 40.0, 673.9) and the disc
placed at (541.0, 41.0, 674.3), the usual 0.35 m between feet and release point — so a throw
after a step leaves from the stepped spot. Measured in the shipped game, stepping on the tee and
then throwing:

```text
side step: the lie is at (541.9, 40.0, 674.0) - a step starts from here
side step: right 1 m (3.3 ft), taken over 0.45 s, asking for 1 m (3.3 ft) from the lie
side step: the player stands 1 m (3.3 ft) from the lie, +1.0 m from the line being thrown (right of it), at (540.9, 40.0, 673.9), and is held there - the throw leaves from here
after the call: ... player=(540.9, 40.0, 673.9) discPos=(541.0, 41.0, 674.3)
launch: mph=53.1 rpm=1079.3 ... source=game controls start=(541.2, 41.4, 674.0) sidestep=1 m (3.3 ft) right of the lie
```

and the same at a fairway lie, `after the call: ... player=(554.6, 40.6, 591.3)` with
`sidestep=1 m (3.3 ft) right of the lie`.

**The tee pad walks you back, and the step answers it.** This is what made the control look
broken: `PlayerInput.Update` calls `UpdatePlayerPositionOnTeepad()` every frame while the player
stands within 2 m of the pad (`PlayerBehaviour.IsPositionAtTheTeepad`), and that walks them
 towards the pad's own spot — `GetPositionFromTeepad() + targetLiePositionOffset` — at
`Time.deltaTime * 1f`, one metre a second. A 1 m step was therefore walked back inside a second,
whether or not the key was still held, and the throw that followed logged the lie. Two things
answer it, both in `SideStep.cs`:

* `TeepadPrefix` is a Harmony prefix on that private method, registered like every other patch
  in `Plugin.cs`. It returns false only on the frames the mod is holding a stepped position at
  the lie it is holding it from, so the game's tee-pad rule is not fought frame on frame. Every
  other frame — no step, a runup, a swing, a flight, the game's own lean-out — it runs as
  shipped, which is what leaves `targetLiePositionOffset` (the pad corner the game walks you to
  when you aim off the pad) and the lean-out working;
* `Tick` puts the player back on the spot they stepped to whenever they have drifted off it
  (more than 0.01 m, which is a frame of that walk-back), through the same
  `PlayerBehaviour.TeleportPlayer` seam as a step. It gives up and says so if something keeps
  taking the player back further than 0.15 m for about a sixth of a second, rather than fighting
  it frame on frame.

The mod stands back while the game's own lean-out is driving the player
(`InputHandler.IsSidestepActive`): the step is released, the hold is off, and the next press
starts from where the hand moved them. Measured: nothing released a held step while standing at
the lie in the shipped game, so the yield does not fire on its own. Verified in the shipped game
by stepping, standing 12 s — longer than the walk-back takes to undo a 1 m step — and then
throwing: the player was still on the stepped spot and `launch:` read
`sidestep=1 m (3.3 ft) right of the lie` on both the tee and a fairway lie.

Everything said about a step is **measured from the player**, never from what was asked for, so
the game having its own say about a position shows up rather than being hidden:

```text
side step: the lie is at (553.8, 40.4, 591.1) - a step starts from here
side step: right 1 m (3.3 ft), taken over 0.45 s, asking for 1 m (3.3 ft) from the lie
side step: the player stands 1 m (3.3 ft) from the lie, +1.0 m from the line being thrown (right of it), at (552.9, 40.4, 591.6), and is held there - the throw leaves from here
side step: right is not available - the player is already 1 m (3.3 ft) from the lie and Controls.SideStepMaxM is 1 m (3.3 ft)
side step: back to the lie, 1 m (3.3 ft), taken over 0.45 s
side step: the player is back on the lie at (553.8, 40.4, 591.1) - nothing is held there, so the game's own position rules have them again
side step: the game kept the player at 0.6 m (2.0 ft) from this lie, not 2 m (6.6 ft) - it does not let them stand that far from it, so the next step starts from here. at (553.2, 40.4, 591.4), and they are held there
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

## The arrow keys: steering the aim, and the seam the mouse aims through

**The aim is the direction the disc leaves along**, so a key that changes the aim changes the
throw: `Up`/`Down` raise or lower the launch angle, `Left`/`Right` turn it sideways. The mod
feeds the game's own aiming seam rather than moving the aim transform, because the game owns
that transform - over the throw, through the flight, and again when it points it at the basket
for the next lie (`PlayerBehaviour.MoveToLie`, which is why an aim read outside a lined-up shot
is about -8.5 degrees, not an aim).

The seam, read off the decompiled build:

```text
InputHandler.MouseLook(context)   -> onLeftStickInputChanged.Invoke(mouse delta)
PlayerInput.OnLeftStickInputChanged(v) -> lookInput = |v| < 0.2 ? zero : v   (ReadyToThrow / RunupOngoing only)
PlayerInput.Update                 -> if (lookInput != zero) UpdatePlayerRotation(lookInput)
PlayerInput.UpdatePlayerRotation   -> yaw about world up, pitch about the holder's right,
                                      scaled by (aimSpeed + rotationSpeedUp) * dt * 50,
                                      clamped to aimHolder.forward.y = +-0.5 (~+-30 degrees),
                                      with maxTeepadSidewayRotation around the tee pad
PlayerBehaviour.ThrowDisc(GetAimHolder().forward)   <- what the disc is released with
```

`AimKeys` raises `InputHandler.onLeftStickInputChanged` - the event the mouse's own look
raises - with a vector made of the four arrow keys, scaled by `Controls.AimKeyStrength` (default
0.25, floored at 0.2 because `OnLeftStickInputChanged` reads a stick under 0.2 magnitude as
nothing), every frame one is held, and with `Vector2.zero` on the frame the last one comes up.
The zero matters: `lookInput` keeps the vector it was last given, so a key that came up without
an answer leaves an aim turning by itself. Because the plugin's frame loop may run after
`PlayerInput.Update` rather than before it, a second zero is said while the aim is still moving
the way the released key pointed - bounded, and stopped the moment the aim settles or moves
somebody else's way.

Two things about patching this build came out of putting the raise somewhere, and both are worth
not re-deriving:

* **A Harmony prefix on a MonoBehaviour's `Update` never runs here.** Unity IL2CPP calls it
  through its own invoker, which keeps the method pointer Harmony did not replace; the patch was
  applied and logged (`patched PlayerInput.Update with LookPrefix`) and its log line never
  appeared. A method the game calls from its own code patches normally - that is how
  `InputHandler.OnPowerUp`, `PlayerBehaviour.ThrowDisc` and `DiscBehaviour.Throw` are hooked -
  so the raise also sits in a postfix on `InputHandler.MouseLook`, for input styles where the
  mouse does aim and would otherwise clear the arrow's vector on the next frame;
* **`InputHandler.MouseLook` itself never runs** in the mouse-and-keyboard style on this build:
  a postfix on it counted 0 calls while a tee was being aimed at, mouse moves included. The aim
  is whatever `PlayerInput` holds, and here the plugin's frame loop is the only thing raising
  that event. The UI driver's test mode says it once per launch
  (`aim keys: ... the game's mouse look has raised 0 times`), because "did my key reach the game
  at all" is the question a test run asks first.

Measured on Canon Park 1 of `_sandbox\game-full`, from the tee with the game's own aim at
-0.1 degrees above level:

```text
aim keys: first arrow press - raising the game's own look input with (0.00, 1.00) at push 0.25; the game's gate reads transition clear, course introduction clear, action wheel clear, input disabled clear
aim keys: the aim is +2.0 degrees up and 0.0 degrees right of where the game pointed it - 1.9 degrees above level at azimuth 178.6, and that is the direction the disc leaves along
aim keys: the aim is +12.2 degrees up and 0.0 degrees right of where the game pointed it - 10.1 ... (up held 1.5 s)
aim keys: the aim is -8.2 degrees up ...                                        (down, through level)
aim keys: the aim is +11.0 degrees up and -8.9 degrees left of where the game pointed it - 10.9 degrees above level at azimuth 169.7
hook: PlayerBehaviour.ThrowDisc dir=(0.17, 0.19, -0.97) aim=+11.1 ...
launch: mph=53.1 rpm=1079.3 ... elev=15.5 ... sidestep=-0.99 m (3.2 ft) left of the lie aimkeys=+11.2 up, -8.9 left of the aim the game pointed
```

That disc went OUT OF BOUNDS, which is the point: the arrows moved the direction enough to leave
the fairway. A throw with the arrows untouched carries no `aimkeys=` at all, and its angle line
reads `aim keys  none  (the game's own aim)` - the turn is measured against the aim the game
pointed you at, and the anchor is retaken whenever the game owns the aim again (a new lie, a
re-throw, a restarted hole), so a steered aim that the game keeps for the next shot is reported
as that shot's own aim rather than as a turn. The turn also showed the game's own limit doing its
work: a right arrow swept 21 degrees across the fairway while a left arrow at the same lie
changed nothing, because `maxTeepadSidewayRotation` holds the aim to where this pad allows it. A
step of the rate is worth saying: the game's turn rate ramps while a key is held, so a short tap
moves the aim about a degree and a long hold sweeps tens of degrees - the game's feel, not a
per-press amount.

The arrows are in neither this build's gameplay `InputActions` bindings nor any
`Dgm.InputHandler` callback, so they cost no game control, and they stand back on the game's own
mouse-look gate (`TransitionScreen`, `CourseIntroduction`, `ActionWheelUI`, the result and pause
menus, `InputHandler.InputDisabled`), which is read only while a key is held. `Controls.AimKeys`
switches them off, and with the switch off the last vector is answered with a zero rather than
left on `lookInput`.

One thing about driving it from a script, which cost a session to find: **arrow keys are
extended keys**. `SendInput` without `KEYEVENTF_EXTENDEDKEY` delivers an event Unity's keyboard
never reads, so the mod looked inert while the same harness's `Z`, `X` and F-keys worked.
`skills\drive-game-from-screenshots\scripts\input.ps1` sets that flag now, and
`_sandbox\ar-go.sh` is the scratch driver that walks this build from the splash screen to a tee
and leaves the game running for steering tests.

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

The EA build shows a "game modification identified" dialog on launch; Enter
dismisses it and only online play is lost. Launch parameters are edited in the
config file and picked up on the next start (interop assemblies are cached, so a
restart is ~20 s). Close the game before rebuilding — the loader holds the dll.

`tools/drive-to-hole.sh` is the scripted end-to-end run: launch, walk
`SOLO → CANON PARK → PLAY` with the UI driver, throw, and print the launch line. Two things
about walking this build's menus were measured doing this task's runs; `_sandbox\run-nose.sh`
is the walk that gets both right:

* The menus answer **Enter** with whatever is highlighted, but the course card list does not -
  Enter on that list moves the driver off the screen it was reading. So: two Enters (the
  modification dialog, then the highlighted `SOLO`), then the card pressed, then Enters until
  the log shows the hole's own scene (`scene 'Canon_Park'`) - the course's own screen does
  answer Enter with its Play item.
* The button to press has to be recognised on the **pointer's own line**, not from an index read
  out of the dump: `UI pointer: [i/N] …` and `button[i] …` are not the same order, so a driver
  that steps the dump's index presses something else and waits for a `UI click: [i]` that never
  comes. Step F9 until the newest pointer line names the button, then press F10.

## The setup program a player runs

`tools\build-installer.cmd` → `installer\TechDiscMod-Setup-<version>.exe`, the same folder as the
`.iss` it was compiled from (the `.iss` names its own folder as `OutputDir`, so a plain `ISCC` run
lands there too). The
version is worked out by `tools\mod-version.psm1` from git — the newest release tag reachable from
HEAD (`v0.1.43`, the first release being `v0.1.0`), the commits since it on the last number, and the
first 8 characters of HEAD — and the same string is passed to
the plugin build and stamped into the dll (`Plugin.PluginVersion` is that stamp), so the setup
program, the dll it carries, the version the game logs and the marker line the installer writes
into the ini cannot disagree. `build-installer.ps1` reads `ProductVersion` back out of the plugin
it staged and refuses to compile when it is not the version the setup program is named for;
`installer\techdisc-mod.iss` refuses to compile without `AppVersion`.

The mod's files are in the mod's own folder and the game folder is given only `winhttp.dll` and
`doorstop_config.ini`, which points at that folder — the same shape `tools\install-mod.ps1` has
always made with a repo deploy folder. Changing where the mod lives therefore changes one written
line and the two files the game is handed, and every tool still reads the answer out of the ini
rather than assuming it.

What it does, and how each part was checked against `_sandbox\game-full` (a copy of the real
install, so the real exe and the real `GameAssembly.dll`) rather than a dummy folder — re-run
2026-11-30 with the mod in `C:\Games\DiscGolfMasters_TechDiscMod`:

| part | measured |
|---|---|
| where the mod goes | `DefaultDirName` is `C:\Games\DiscGolfMasters_TechDiscMod`, and `UsePreviousAppDir=no` so a machine that installed this AppId somewhere else is not handed that folder back as the default. The folder page's own messages say "Where the mod's files go". `ModHomeProblem` refuses a name with no drive letter and a bare drive root, with the reason on the page |
| finding the game | Steam's registry, `libraryfolders.vdf`, `appmanifest_2819400.acf`, then the usual library roots; what was found is shown on the info page and on the game's own page (`CreateInputDirPage` after `wpSelectDir`), and `NextClick` refuses a folder with no `Disc Golf Masters.exe` or no `GameAssembly.dll` with the reason. `PrepareToInstall` is the same check a silent run cannot skip, and says what to do when nothing was found. `/GameDir=<folder>` names the game for a silent run — `InitializeSetup` validates it there, and a silent run without it gets what Steam recorded |
| the game's two files | `winhttp.dll` is copied to the game folder by a `[Files]` entry whose `DestDir` is `{code:GameFolder}` — with `Check: GameFolderIsNotModFolder`, so an install whose mod folder was chosen inside the game does not copy it twice. `ssPostInstall` writes the whole `doorstop_config.ini` into the game folder, with `enabled = true` and absolute `target_assembly` / `coreclr_path` / `corlib_dir` naming the mod's folder. Verified after a silent install into `C:\Games\DiscGolfMasters_TechDiscMod` with `/GameDir` at `_sandbox\game-full`: that game folder held exactly those two files and nothing else of the mod, and launching it logged `Loading [TechDiscInput 0.0.1]`, `Harmony patches applied: 8`, the status HUD and `TechDisc link: listening from launch` — all of it read from the mod's folder |
| the record of the game | `<mod folder>\TechDiscMod\game-folder.txt`, the game folder on its first line, written at install. `ModPaths.RecordedGameDir` and `Get-DgmRecordedGameDir` read it and believe it only when that folder really holds the shipped build, so the installed panel and `mod.cmd` answer the right game on a machine whose Steam registry says nothing — measured on the installed panel's `--status` and the installed `mod.cmd status` |
| staging | the payload's contents are copied *into* the staged folders (`dotnet\*` → `mod\dotnet`), not the folders themselves: `Copy-Item` puts a source folder inside an existing destination, which put `coreclr.dll` at `dotnet\dotnet\coreclr.dll` — the loader then looked at `dotnet\coreclr.dll`, found nothing and the game started with no mod and no message. The staged folder is named `mod` because those files go to the mod's folder, not the game's. The build now refuses to compile when `winhttp.dll`, `BepInEx\core\BepInEx.Unity.IL2CPP.dll`, `dotnet\coreclr.dll`, the plugin dll or its config is missing from the payload |
| the panel, always | the panel is installed without being asked (it is what the install is for), gets a Start-menu shortcut always and a Desktop shortcut under a task ticked by default — "Create a shortcut on the Desktop for the Tech Disc control panel", seen ticked on the wizard's Extras page |
| opening it at the end | the finish page's `postinstall` entry "Open the Tech Disc control panel (paste your Play token there)" is ticked by default (Inno ticks a postinstall box unless `unchecked` is given, and it is the only entry there) — seen ticked, and pressing Finish started `TechDiscModGui.exe` reading the folder it had just installed into |
| taking it out | `unins000.exe /VERYSILENT` removed the mod's folder whole — including the interop assemblies, the type cache and the past-launch logs a launched game writes into `BepInEx`, which the install log never saw — and removed the game folder's `winhttp.dll` and its `doorstop_config.ini`, the ini by `CurUninstallStepChanged` reading the marker line first so a config someone else wrote stays, and the Desktop shortcut. The game's own files were left. Measured twice: with the mod folder outside the game, and with the mod folder chosen inside a throwaway game folder, where the whole-folder delete is pointed at a folder that does not exist so the game folder survives |

The wizard was driven from screenshots (`_sandbox\shots\wiz-tasks.png`, `wiz-finish.png`), which is
also how the finish page's ticked box was confirmed: the Inno wizard exposes no UIA control types or
rectangles, so its buttons are clicked at the pixel position read off its own client capture.

## The Mono proof-of-concept, removed

The first plugin in this repo was built for a Mono install and reached the throw code by
reflection into the game's `Managed/*.dll`. It is gone: `src/TechDiscInput/`,
`tools/build-deploy.ps1` and the demo's Steam app id are out of the tree, and every tool here
now looks for the shipped IL2CPP install only (Steam app 2819400, `GameAssembly.dll` present).
What that build proved - that BepInEx injects into this game, that Harmony patches attach to
`Dgm.InputHandler`, `Dgm.PlayerBehaviour` and `Dgm.DiscBehaviour`, and that a plugin frame loop
runs - is recorded in [plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md)
alongside the backend evidence, and none of it has to be re-run to work on the shipped game.

The keys that were pressed there (`F10` sample every throw input, `Ctrl+F9` one scripted throw,
`Ctrl+F8` the launch override, `Ctrl+F11` the game's own debug UI) are the same harness the
IL2CPP plugin carries, with the keys listed above.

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

## The nose angle: the game's positive is nose-down, and a short flight was the sign

**`Throw.initialNoseAngle` is not nose-up positive.** `DiscBehaviour.Throw` applies it as
`transform.localEulerAngles.x += t.initialNoseAngle`, and Unity turns a transform downward for
a positive X, so a positive value tilts the disc's nose at the ground. Tech Disc reports
nose-up as positive, as disc golf says it, so the two are mirror images and
`TechDisc.InvertNose` (added by this task, default **true**) negates the reported value before
it is written.

The measurement is one throw's numbers served twice through the stub on the shipping wait path
(`_sandbox\run-nose.sh`, Canon Park 1, same tee `start=(542.2, 41.4, 674.0)`, same disc
`Explorer`, `mph=53.1 rpm=973.6 hyzer=1.1 elev=7.1` with the course tilt dropped, `noseAngle
9.2` in both runs):

| `TechDisc.InvertNose` | what the launch line read | what the disc did |
|---|---|---|
| `false` — the reported number as it came | `launch: … nose=9.2 … elev=7.1` | `throw landed: distance=31.2 m (102.3 ft) … duration=2.8s` — along the aim line (drift 0.1 ft), skimming it |
| `true` — negated | `launch: … nose=-9.2 … elev=7.1` | `throw landed: distance=66.6 m (218.4 ft) … duration=8.7s` |

Tech Disc's own physics report ~213 ft for those numbers. The negated run is at 218 ft with
8.7 s of flight; the other is at 102 ft in 2.8 s, which is the flight the person described.
The game's own level throw from that tee (`nose=0.0 elev=5.3`, measured earlier) goes 275 ft,
so the nose-down launch was not the game refusing a high launch angle: a disc released nose-down
into its own climb presents a negative angle of attack, and `DiscFlightBehaviour.AngleOfAttack()`
- `Vector3.Angle(rb.linearVelocity, transform.up) - 90°`, which feeds `flightCurves.GetCl` and
`GetCd` - is exactly where that costs lift.

**The launch angle itself was not the fault, and it is now readable.** Both runs logged
`elev->7.1 (game -0.0 + tech 7.1)`: the vector did leave along the reported angle. What made it
look like a flat launch was the disc's attitude under the wrong nose sign, and what made it look
unreadable was the panel: the launch line is the block's last line and used to fall outside the
body's rect (see "The throw's numbers on screen"), so the one number that says the release angle
was the number that vanished. It now prints its own base - `launch +7.1°  + aim 0.0° = +7.1°`,
`(the whole angle)` in `Replace`, `(aim unread)` with no player in the scene - and `LaunchTuner`
still writes the summed elevation into the release direction, which is the same base the `0°`
dash on the aiming view is measured from.

One thing the game adds that the mod does not: `PlayerDrive.noseAngleModifier` and
`launchAngleModifier` are applied to the `Throw` after `PlayerBehaviour.ThrowDisc` builds it,
so a course or a stance can nudge nose and elevation past what was written. `LaunchTuner` writes
at `DiscBehaviour.Throw`, which is after both, so its numbers are the last word on the disc.

## The forehand throw: its hyzer angle goes in negated, because a forehand disc fades the other way

**A hyzer angle is the disc's own tilt, and the tilt that fades a backhand disc left fades a
forehand disc right.** The arm comes from the other side, so the number that has to reach the
disc is the negation of the number the throw reported. `TechDiscThrowState.HyzerForDisc(angle,
forehand, lefty)` is that rule and `LaunchTuner` applies it at the release, because
`Throw.forehand` and `Throw.lefty` are on the disc that leaves and nowhere else: `ApplyInputs`
deliberately maps the angle without them, which is also why the rule sits in
`TechDiscThrowState` - it is the one part of the release that `tools\panel-test.cmd` can check.

A 0-degree disc stays 0 rather than becoming `-0`, so neither the log nor the box prints a minus
sign for an angle that did not move. The hand is folded in too, and was not when this section was
first written: it was measured later, and the rule and the four flights behind it are in the
section on the throwing hand below. Every run in this section was thrown right-handed
(`lefty=False`), so the numbers below stand as they were measured.

Measured on the shipped build, Canon Park 1, one stub throw served twice
(`_sandbox\run-fh.sh`, scratch), same tee and same numbers both times - `mph=58.3 rpm=1120.0
hyzer=10.0 nose=4.0 launch=7.0`, the course tilt dropped, `InvertNose` on and `InvertHyzer` /
`InvertSpin` off, the release the harness's own F9 hold - with the second run toggling the
game's forehand with F before it:

| the swing | what the override wrote | what the launch line said | the flight |
|---|---|---|---|
| backhand | `hyzer->10.0` | `hyzer=10.0 … forehand=False lefty=False` | `throw landed: 66.4 m (217.7 ft) … duration=6.4s`, `drift: 40.2 ft left of the aim line, 213.9 ft along it` |
| forehand | `hyzer->-10.0 (forehand, negated)` | `hyzer=-10.0 … forehand=True lefty=False` | `throw landed: 45.0 m (147.5 ft) … duration=5.2s`, `drift: 36.9 ft right of the aim line, 142.7 ft along it` |

The reported +10° is a hyzer, so it has to fall toward the disc's hyzer side whichever arm holds
it: left for the backhand, right for the forehand. That is what the two rows say. The play
report this came from was the forehand disc crossing the line to the left side, which is the
backhand's fade; the negation is the whole change, and the forehand's shorter flight is the
game's own - this build carries `BackhandStrongerThanForehand` and
`ForehandStrongerThanBackhand` - on the same 58.3 mph and 1120 rpm.

The box says it too. `LaunchTuner` reports the disc's number back to the state
(`TechDiscThrowState.RecordReleaseValue`), so after a forehand throw the throw's block reads
`hyzer +10.0° -> -10.0°`: what Tech Disc reported, then what the disc took, the same arrow the
nose and spin lines use for their sign switches.

## The arm a throw was made with: the game's own forehand/backhand stance is moved before the disc is released

**A Tech Disc throw says which arm made it, and the game lines a player up with one arm at a
time.** `Dgm.InputHandler.CurrentInputStyle` is that stance and `InputHandler.SetInputStyle(style,
snap)` is how it changes - the same call the game's own `F` key (`ForhandToggle`) makes. The style
is not a label: `PlayerBehaviour.GetActiveThrowType` picks the `PlayerThrow` asset the disc is
built from out of `standstillThrow`, `standstillForehandThrow`, `runupThrow`, `runupForehandThrow`,
`kneeBackhandThrow` and `kneeForehandThrow`, so the stance carries the animation, the release point
and the spin direction. A throw made with the arm the player is not lined up in therefore has to
move the stance before the disc leaves, and it is moved by asking the game for its own switch.
Nothing writes `Throw.forehand` and nothing fakes a swing: those would give a disc the arm's
numbers without the arm's flight.

**The arm comes from the throw record's `primaryType`, not from the spin's sign.**
`ThrowRecord.Forehand` / `ThrowRecord.ArmOf` read it: `RHBH` and `LHBH` are backhand, `RHFH`,
`LHFH` and anything naming a forehand or a sidearm are forehand, and everything else - `putt`, a
tomahawk, a classification this reader has not seen - names no arm and answers `null`, which asks
nothing. `spinRpm` is documented as signed and was still refused: the account's own throw
`1795136250` is `RHBH` with `spinRpm +972.1` while the documentation's RHBH example is `-1071.56`,
and a sign that disagrees with the record's own classification in the first record looked at is
not something to move a player's stance on. `secondaryType` carries the disc's angle ("Hyzer",
"Hyzer flip"), not the arm, so it is not read either. The summary line gained `arm=forehand` /
`arm=backhand` next to `type=`.

**`ArmStyleRule` is the game's `InputStyle` enum stated as integers**, because the enum is the
game's and only a dump of this build says its numbers: standstill 0 and 1, runup 2 and 3, knee 13
and 14 are the three stances with both arms. The putting styles 4-6, the sidestep styles 7-12 and
the knee putts 15-16 are swings of their own - `Sidestep_forehandRight` names an arm but has no
backhand twin - so `HasTwoArms` answers false for them, `Twin` answers -1, and the switch leaves
them exactly as the game has them rather than guessing a stance. `Twin` returns the style
unchanged when it already is the wanted arm, because standing in it is not a switch. The table is
compiled into `src\TechDiscPanelCheck` and `tools\panel-test.cmd` checks it - the map, the names,
the one-arm styles, and that no switch ever jumps a stance - which is the only way it can be
checked at all. `ThrowStyle.cs`, which calls the game, is not compiled there.

**`ThrowStyle` is the ask**, and it is asked only when the throw's numbers went onto the disc
(`TechDiscThrowState.WrittenToDisc`): numbers the game is not going to take must not move where
the player stands. It tries at once, and when the player cannot throw it waits in `Tick` for
`PlayerState.ReadyToThrow` or `PlayerState.RunupOngoing`, saying once that it waits rather than
once a frame. An ask is dropped when the link's state is dropped, and when a putt took the disc -
a drive that asked for the other arm and lost its numbers to a putt must not have its stance move
owed to a later disc. `TechDisc.AutoSwitchArm` (on by default) is the switch: off, the throw's arm
is still reported in the log and on the box and `F` is the only thing that moves the stance.

**A switch puts the next swing behind, so the release waits for the game.** Right after a style
switch the game refuses a power change (`DoPreventPowerChangeDueToRecentInputStyleSwitch`), so a
swing fired into a switch comes out with nothing behind it. `ScriptedThrow.ReleaseForTechDiscThrow`
holds that swing and `Update` fires it when the game stops refusing, with `ThrowStyle.SettleCapSec`
(1.2 s) as the cap - a throw nobody released is a throw lost, so the cap is the out, and
`ThrowStyle.StopSettling()` is called as it goes so a later swing is not held behind the same
switch twice. The four reasons a throw cannot release were folded into `WhyNotReleasable()`, which
the held swing asks again before it fires.

Measured on the shipped build, Canon Park 1, `_sandbox\run-arm.sh` and `_sandbox\run-arm2.sh`
(scratch): the stub's `--forehand` says the same measured drive as `RHFH`, `--inject-second-after`
sends a second throw with the other arm, `TechDisc.AutoThrow` and `TechDisc.AutoSwitchArm` are on,
the EA build's modification dialog is dismissed with an injected Enter and the menu is walked with
the plugin's own UI driver.

| the stance, the throw | what the switch said | what the disc took |
|---|---|---|
| lined up backhand, `type=RHFH arm=forehand` | `was thrown forehand and the player was lined up in Standstill_backhand: the game's own style switch moved it to Standstill_forehand - the same switch the F key makes`, then `it will not take a power change yet, so the swing waits for that to settle` | `hyzer->-10.0 (forehand, negated)`, `launch: … hyzer=-10.0 … forehand=True`, `throw landed: 45.2 m (148.2 ft) … penalized=False`, `drift: 38.7 ft right of the aim line, 143.0 ft along it` |
| lined up forehand by the person's own injected `f`, `type=RHBH arm=backhand` | `was thrown backhand and the player was lined up in Standstill_forehand: the game's own style switch moved it to Standstill_backhand - the same switch the F key makes` | `launch: … hyzer=10.0 … forehand=False` - no negation |
| the arm already right | `was thrown backhand and the game is lined up in Standstill_backhand, which is that arm - nothing to switch` | released as thrown |
| no hole loaded | `was thrown forehand and the player is nowhere, so the stance is not moved yet - it moves as soon as a throw can be made from it` | nothing moved, nothing released |

The forehand disc's 38.7 ft of right drift is the same side and near the same size as the hand-
thrown forehand of the section above (36.9 ft right), so a switched stance flies the way a stance
the person switched into themselves flies.

**The box says the stance on its status line**, `arm backhand` / `arm forehand` after the link's
words - `ThrowStyle.ArmWord()`, composed into the line by `TechDiscThrowState.StatusLine`. It is a
state of the game rather than a number Tech Disc reported, so it is not in the throw's block of
numbers, and the word changing is the switch whether this mod made it or the person made it with
`F`: measured on screen, the line read `arm backhand` at the tee, `arm forehand` after an injected
`f`, and `arm backhand` again after a backhand throw moved it back. `StatusMaxChars` (58, the box's
410 px at the status font's 14 px) keeps it inside the panel and the link's own words give way to the
stance word; the hand's word joins that line further down this file.

## A throw's throwing hand: read, reported, and never moved

Written 2026-11-30 for [techdisc-lefty-throws.md](techdisc-lefty-throws.md). The person who plays
here set two rules, and they pull in different directions:

* **Never change the throwing hand in the game on a throw's behalf.** What happens to the game when
  its hand setting moves under the player is not known from here, and it is a setting the player
  chooses on the settings screen. A throw whose hand differs from the game's is therefore
  **reported and left alone**.
* **When the throw's hand and the game's hand agree, the throw has to be right** - arm, tilt, spin
  side - so a left-handed player who has set Lefty mode gets a disc that flies the way their throw
  was made.

**Handedness is a player setting, not a style.** The game's 17 `InputStyle` values are stance x arm
plus the putt and sidestep styles, so the arm switch of the section above cannot reach handedness,
and there is no style to ask for. What the build keeps is one static: `Dgm.SettingsManager.LeftyMode`,
written by `SettingsManager.SetLeftyMode(bool)` (which fires `OnLeftyModeChanged`, which
`PlayerBehaviour` follows with `WaitTheSetLeftyToAnimator`, so the animation follows the setting),
stored under `SettingsManager.playerPrefsKey_useLeftyMode` = `"useLefty"`, and toggled on the
settings screen (`SubMenuSettingsSetup.leftyModeToggle`, `SettingsContextEnum.LeftyMode = 6`).
Unity stores PlayerPrefs in the registry under the hashed value name
`useLefty_h2392278340` - not `useLefty`, so a `reg query` that greps for the plain key name finds
nothing and reads as "unset" when the setting is on. `SettingsManager.BeforeSceneLoad` writes the
default 0 for it before the first scene, which is why an entry that is absent and one that holds 0
are the same play.

**Reading it is `ThrowRecord.Lefty` / `ThrowRecord.HandOf`.** Two fields of a throw record name a
hand: `handedness` (`LEFT`/`RIGHT`, trimmed, case-insensitive) and `primaryType`'s `L`/`R` prefix
(`LHBH`, `LHFH`), and a spelled-out `LEFT-forehand` reads as well. When they disagree
`primaryType` wins - it is the record's own classification of the throw and what the arm is read
from, and a `handedness` that contradicts it is the field nobody threw with - and when neither says
anything the answer is `null`, which warns about nothing. The spin's sign is not read for it, for
the same reason it was refused for the arm. `TechDiscThrowState.Lefty` carries it and is cleared
with the rest, and the summary line gained `hand=left` / `hand=right` beside `arm=`.

**The tilt is where the hand changes the numbers, and the measurement said the game does not do it
for you.** `Throw.initialHyzerAngle` goes into the disc's local Z
(`transform.localEulerAngles.z += t.initialHyzerAngle` in `DiscBehaviour.Throw`), while the side
arithmetic is the game's own and mirrors with both flags:

```csharp
Throw.SpinDirection() = 1 * (forehand ? -1 : 1) * (lefty ? -1 : 1)
ThrowAngles.SpinDirection(false, false) =  1   (false, true) = -1   (true, false) = -1   (true, true) = 1
ThrowAngles.RollerSide(PlayerStandstillDriveSettings, false) = -1   (..., true) = 1
```

Those four values and the `RollerSide` pair were read out of the shipped build rather than reasoned,
with `Debug.LeftyProbe` (below). The flights say what the tilt does - Canon Park 1's tee, the
Explorer, the same armed numbers every time (58.3 mph, 1120 rpm, hyzer +10, nose +4, launch +7,
course tilt dropped, `InvertNose` on, `InvertHyzer` and `InvertSpin` off), Lefty mode set from the
harness key on the frame loop's first frame:

| the throw the stub named | Lefty mode | what the disc took | where it ended |
|---|---|---|---|
| `RHBH` (the right-handed baseline) | off | `hyzer->10.0`, `lefty=False` | `drift: 22.7 ft left of the aim line, 62.5 ft along it` - the same numbers earlier in this file, on the same tee: `drift: 40.2 ft left of the aim line, 213.9 ft along it` |
| `LHBH`, before the change below | on | `hyzer->10.0`, `lefty=True` | `drift: 24.5 ft left of the aim line, 306.7 ft along it` |
| `LHBH`, after the change below | on | `hyzer->-10.0 (left-hand disc, negated)`, `lefty=True` | `drift: 67.5 ft right of the aim line, 176.2 ft along it` |
| `LHFH` | on | `hyzer->-10.0 (forehand, negated)`, `lefty=True` | `drift: 11.5 ft left of the aim line, 307.8 ft along it` |
| the game's own controls, nothing armed | on | `hyzer=0.0`, `lefty=True` | `drift: 20.5 ft right of the aim line, 256.5 ft along it` |
| the game's own controls, nothing armed | off | `hyzer=0.0`, `lefty=False` | `drift: 36.1 ft left of the aim line, 273.2 ft along it` (another such run: 42.5 ft left, 273.5 along) |

Two things come out of that, and **only the side of the line is read from them**: how far a throw
travels and how far it strays depend on where the game had the aim at that lie and on what the disc
hit on the way - the same armed numbers came out 62.5 ft along in one run and 306.7 in another, and
92.5 ft off the line in the mismatch run below against 22.7 here.

A left-handed disc with nothing tilted fades on the **mirrored** side of the line from a
right-handed one (20.5 ft right against 36.1 ft left) - the game mirrors a lefty disc's spin and its
natural fade by itself, exactly as the side-arithmetic table says. But the tilt does not come along.
A left-handed backhand disc handed the right-handed disc's `+10` faded **left**, the same side as
that baseline rather than its mirror, and turned over to `-10` it faded **right** - so the game's
tilt is the same world tilt in either hand and a left-handed throw's angle has to be turned over to
fade on its own side. That last run ended `penalized=True`, so 67.5 ft says which side of the line
the disc went, not a clean fairway flight. A left-handed forehand disc handed the forehand's `-10`
faded left, which *is* the mirror of the right-handed forehand's 36.9 ft right, so that one needs no
more than the negation it already had.

**So `TechDiscThrowState.HyzerForDisc(angle, forehand, lefty)` negates when either flag says the
throw is the mirror of a right-handed backhand one - `forehand || lefty` - and a disc that is both
is negated once, not twice.** 0 stays 0. The two flags are the *disc's* own at the release
(`Throw.forehand`, `Throw.lefty`), read in `Plugin.LaunchTuner` rather than from the Tech Disc
record, because the disc flies with the hand it was built with: a left-handed throw arriving while
the game throws right-handed is built as a right-handed disc, and it is the warning below that says
the flight is not the throw's. `HyzerNegatedBecause` says which flag turned the number over, so the
log reads `hyzer->-10.0 (left-hand disc, negated)` rather than naming the arm when it was the hand.
The box needed no change: `RecordReleaseValue` already makes its arrow show both numbers.

**What is assumed, not measured**, is that Tech Disc's `hyzerAngle` says the tilt as its thrower
made it - which is what makes the mirrored side the thing to aim at. The schema calls the value
"the *corrected* value for display" and says nothing about handedness
([techdisc-api-v2.md](techdisc-api-v2.md)); no left-hand throw has ever arrived from the account to
check it against, and there is no history endpoint to look for one in.

**The warning, and no switch.** `TechDiscThrowState.HandMismatchLine` is the box's line and
`HandMismatchLog` the log's sentence, both null when the two hands agree or either is unknown:

```
lefty throw  game right-handed  Lefty mode on
righty throw  game left-handed  Lefty mode off

launch: ... source=techdisc throw 1796066059
techdisc throw 1796066059 was thrown left-hand and the game is in right-hand mode, so the disc
will fly right-handed - Lefty mode is on the game's settings screen; nothing here changes it,
because that setting is the player's own
```

The line sits under the link's line in the status font and in amber - `WarnY` between the status
line and the body, `WarnH` 19 px, and `PanelH` 328 to 350 px for the new line, the same arithmetic
the arrow keys' line used when it took the body rect from 205 to 228. `WarnMaxChars` is 48, the
budget the key note under the numbers was measured at. It is drawn only while such a throw's
numbers are on a disc (`WrittenToDisc`), including after that disc has flown - which is when the
player is wondering why the flight looked wrong - and it goes the moment the game is in the throw's
hand. Read off a screenshot of the mismatch run (`LHBH` from the stub while the game threw
right-handed): the status line `listening 127.0.0.1:8099 - nothing ~  arm backhand  righty`, the
amber `lefty throw  game right-handed  Lefty mode on` under it, the nine body lines and the key
note still inside the box, and the game's bottom-left `Hold to Replay` prompt untouched.

The arm switch of the section above still runs in the mismatch case - the arm is still the throw's
arm and the game's own `F`-key switch is the game's own business - and the warning says the hand is
what is left wrong. That run's disc said `forehand=False lefty=False`, `hyzer->10.0` (a right-handed
disc, so no hand negation) and `drift: 92.5 ft left of the aim line`, which is the right-handed
flight. There is no config key for the hand and nothing derived from a throw calls `SetLeftyMode`.

**The two harness keys are how any of this was measurable.** `Debug.LeftyProbe` logs the table above
on the frame loop's first frame and again once a player is in the scene (`RollerSide` asks about the
player's own `PlayerThrow` asset, which only exists on a hole). `Debug.LeftyMode` is a string:
empty (the default) leaves the setting alone and says so in the log; `true`/`false` calls
`SetLeftyMode` once on that first frame and logs the value read back
(`lefty mode: was right-handed, now left-handed (Debug.LeftyMode)`). **That is the only call to
`SetLeftyMode` in the plugin**, and its own description text says it is not a gameplay feature.
`ThrowStyle.Tick` reads the setting every frame for the box's word and nothing else. The settings
screen's toggle is a Unity `Toggle` rather than a `Button`, so the UI driver's `F9`/`F10` cannot
press it, which is a second reason the measurement went through the key.

Because that key moves a setting the player owns, `tools\mod.cmd status` names a set
`Debug.LeftyMode` and says where the setting really lives, `tools\mod.cmd play-normal` writes a
config without it, and a measurement run ends with a launch that sets it back and a re-read of
`HKCU\Software\Spinoff Games\Disc Golf Masters`'s `useLefty_h2392278340`. The runs above ended that
way: `lefty mode: was left-handed, now right-handed`, and the entry back at `0`. The game's own
throw stats record handedness too (`ThrowStatsRecord.IsLefty`), so a lefty run writes lefty stats -
it is not an inert run.

**The box says the hand on its status line** - `arm backhand  righty`, `arm forehand  lefty` - the
word read from `SettingsManager.LeftyMode` in `ThrowStyle.Tick` beside the arm word, so it moves
when the player changes the setting on the settings screen exactly as the arm word moves with `F`.
`StatusMaxChars` (58) still holds the box's 410 px at the status font's 14 px with the hand's word
on the end of it - seven or eight characters once the two spaces before it are counted, against the
`StatusLine` check's longest pairing of the link's words, the arm and the hand - and the line's
composition moved to `TechDiscThrowState.StatusLine` so
`tools\panel-test.cmd` measures the line the box draws rather than a copy of it: the link's words
give way first, which is what the screenshot above shows (`nothing ~` cut short, `arm backhand
righty` intact).

**`tools\techdisc-stub.py --lefty`** says the injected drive as `handedness "LEFT"` with
`primaryType LHBH`, and `--lefty --forehand` as `LHFH`, same numbers as the measured drive; they are
synthetic and say what the mod does with a left-hand record, never what a device sent.

**Checked without the game:** `tools\panel-test.cmd` **253 passed, 0 failed** - the hand reading
(including the two fields disagreeing, and a record naming neither), the tilt over the four arm x
handedness combinations, the negation's reason words, the warning's text and width, the status
line's width; `tools/techdisc-reader-test.sh` 32 passed, 0 failed; the control panel's `--selftest`
117 passed, 0 failed; the plugin builds with 0 warnings and 0 errors. `ThrowStyle` stays out of the
check, and the box's pixels are only ever checked by a screenshot.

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
sidestep  2.4 m (7.9 ft) right of the lie
thrown  1795136250  4 s ago
speed 53.4 mph
spin -972.1 rpm -> 972.1
hyzer +13.8°
nose +6.6° -> -6.6°
launch +9.2°  + aim -0.1° = +9.1°
```

Eight body lines - the angle line, the side step line and the throw's six - which is what the
body's rect holds, and the note under it is the side step's keys.

`screenshots/techdisc-inputs-armed-on-the-tee-panel.png` and
`screenshots/techdisc-inputs-after-the-throw-panel.png` are the same box at **nine** lines,
from before the state line and the id line were folded into one: there `armed  (you release)`
and `thrown  (you release)` each hold a line of their own, and `launch` is the line that has
fallen out of the bottom of the rect - the shape the missing-launch-angle complaint was about.
The block above is what the box prints now.

The first three lines are the box's own - the Tech Disc, the link, the release angle - and
`tools\panel-test.cmd --print` prints everything from `thrown` down, which is
`TechDiscThrowState.PanelBlock`, without the game. What the five inputs are, and what the
throw also carries:

| the Tech Disc throw | where it goes in the game | what the line says |
|---|---|---|
| `speedMph` | `Throw.launchSpeed` | `speed 53.4 mph` |
| `spinRpm` (negative for backspin) | `Throw.launchRPM` | `spin -972.1 rpm -> 972.1` when the magnitude or `TechDisc.InvertSpin` changed it, and one number when it did not |
| `hyzerAngle` | `Throw.initialHyzerAngle` | `hyzer +13.8°`, or `hyzer +13.8° -> -13.8°` when `TechDisc.InvertHyzer` flips the sign. A disc thrown forehand takes the negated angle on top of that switch, so its line reads `hyzer +10.0° -> -10.0°` |
| `noseAngle` | `Throw.initialNoseAngle`, negated by `TechDisc.InvertNose` | `nose +6.6° -> -6.6°`, or one number with the switch off |
| `launchAngle` | `Throw.direction` — there is no elevation field, so the aim pitch plus this tilts the vector | `launch +9.2°`: the throw's own angle. What it is added to - the aim above it, or nothing in `LaunchAngleMode = Replace` - is the `angle` line's business |
| `wobble` | nowhere: the game's own wobble torque stands | not on the box at all. The throw's log line names it, and the box has no room to spend on a value the game does not take |
| `discPresetId`, `flightNumbers` | nowhere: the game flies the disc of the hole, whatever the throw was made with | not on the box either. The preset the throw names is looked up from the account's discs (`GET /v2/discs`) and written in the throw's log line and its record line; a box that asked which disc the throw used would be asking about a disc the game is not throwing |

The lines that replace that block say why there is nothing to throw with, in the same few
words: `no throw yet` before the first one arrives, `not armed - a 6.8 mph attempt` for the
low-speed rule (the API sends an attempt with its speed alone, and the mod never applies
one), and `not armed - ApplyThrowToLaunch is off`, `not armed - older than the recent window`,
`not armed - the game threw a putt` for the three ways numbers arrive without reaching the
disc. Each input line then ends in `  (game)`, which says the game threw its own value, and the
reason is said once rather than on all five lines: a `Text` clips to its rect. A value this
throw did not carry prints `spin --` - never a 0 that looks like a measured zero. The state of
the throw shares the block's first line with the id and the age: `armed  <id>  <age> ago` while
no disc has been released with these numbers (a throw that lands while you are walking to the
next lie), `thrown  <id>  <age> ago` once `LaunchTuner` has released one. Who releases the disc
(`TechDisc.AutoThrow`) is no longer said on that line, and the throw's type (`RHBH / Hyzer`) is
not on it either: both are in the throw's log line, and the line they freed is the one the
launch angle needed.

**The block is six lines because a seventh cost the launch angle.** It used to be seven - the
id and age on a line of their own, the armed/thrown state on another, and the five inputs under
them - and with the angle line and the side step line above that made nine body lines on a rect
that holds eight. A `Text` neither scrolls nor grows: the ninth line was drawn below the rect
and lost, and the line that was lost was `launch`, which is the one number a person looks for on
the tee. That is the whole of "the launch angle shows briefly and then disappears": the launch
line is the block's last line, so a block that reached nine lines cut exactly that one. Two
changes brought it to six - the state folded onto the id line, because the `auto release` /
`you release` bracket named `TechDisc.AutoThrow`, which the log names and the control panel
offers, and held nothing else; and the launch line carrying its own base,
`launch +9.2°  + aim -0.1° = +9.1°`, so the number it is added to and the angle that comes out
of the two sit on the same line as the throw's own angle.

Measured at 1920x1080 on Canon Park 1 with the stub serving one throw's numbers
(`_sandbox/run-nose.sh`, `_sandbox/NB-registered.png`): the body's eight lines run rows
452..635 - the launch line occupies rows 606..635 - inside a rect that ends at row 656, with the
note's glyphs at rows 665..678 and the darkened backing ending at 692. Nothing is drawn past the
rect, and the launch line is drawn whether or not anything is armed.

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
Canvas - so a screenshot of a hole is still the check that the block is drawn
(`screenshots/techdisc-inputs-after-the-throw.png` is a whole frame with the game's own corner
UI next to it, at nine lines, as above).

## The link's state line under the source name

**The line under the box's name is the link answering "is it hearing my Tech Disc at all".**
It says the state and the host, in the few characters the box has: `connecting`,
`listening api.techdisc.com`, `listening 127.0.0.1:8099 - nothing new` (the long-poll expired
with 204 and the same cursor went out again), `throw detected (api.techdisc.com)`,
`53.4 mph - an attempt, not a throw`, `a throw 2 h old - too old, not armed`,
`no play token: run tools\techdisc-token.cmd`, `token refused (401) - needs a new one`,
`link error (503: service unavailable) - retry 4 s`. Whatever a line leaves out -
the HTTP body, the cursor, the clock skew, the retry backoff - is in the log, and `Short(...)`
cuts a server's own error text to what the box can hold. The line used to read
`the mod writes nothing: your swing is the throw` when the throw source was the game's own
controls, and `link off` when the link was switched off; both went with that switch. The link
now runs from the moment the plugin loads, and what stops it asking anything is the absence of
a play token, which is its own line above.

## Which clock decides whether a throw is new

Every timestamp the mod reports is Tech Disc's server clock: the cursor that arms the
new-throw wait comes from `GET /v2/time` and from a consumed throw's own `throwTime`, and
this PC's clock is only ever printed as a drift figure — never used to decide whether a
throw is new or recent.

## The flight itself: the game's physics engine, or a TechDisc-simulated path

`TechDisc.SimulatedFlight` is the mod's one switch that changes how a disc flies. It is
[game-physics-vs-techdisc.md](game-physics-vs-techdisc.md)'s option C, and it is off by default
- which is not only the default but the whole of normal play, because with it off nothing in
`SimulatedFlight.cs` touches a disc and no flight request is sent. `tools\mod.cmd play-normal`
writes it off in words, the panel's box under "What the mod does in game" sets it either way,
and `tools\mod.cmd status` says which is on.

| key | default | what it is for |
|---|---|---|
| `TechDisc.SimulatedFlight` | `false` | the game's own physics engine flies every disc; on, a Tech Disc throw flies the path `POST /v2/flights` returned for it |
| `TechDisc.FlightMaxVerticalDropM` | `5` | how far below the release the simulator's flat ground plane is asked for, before the hole's own drop from player to basket is added. The plane is not where the disc lands, so it only has to be generous enough that the path does not stop in the air. The simulator's own range is 0.5 to 1000 m (`FlightRequest.ClampDrop`) |
| `TechDisc.FlightWaitSec` | `4` | how long a Tech Disc throw's auto-release may wait for its path before the game is told to release anyway. Only read while the option is on |

**Two files, split so the arithmetic can be checked without the game.**
`TechDiscFlight.cs` holds the numbers and no Unity type at all: `FlightRequest.Build` (the body,
with the refusals - a below-10 mph attempt, no `spinRpm`, no `launchAngle`, not all four
`flightNumbers` inside the simulator's ranges), `FlightPath.Parse`/`SampleAt` (the `t`/`p`/`v`
and quaternion arrays, non-uniform timestamps, repeated boundary samples dropped, quaternions
normalized, shapes accepted rather than assumed), `FlightAxes` and `FlightRotation`. It is
compiled by `src\TechDiscPanelCheck` and checked by `tools\panel-test.cmd`.
`SimulatedFlight.cs` is an injected `MonoBehaviour` on its own `GameObject`: it asks the API
when a throw is armed, plays the path onto the thrown disc in its own `Update`, and hands the
disc back. `TechDiscLink` gained `Instance`/`TokenValue` (so the POST uses the token the link
already read, and the same `BaseUrlSafe()` address) and `ArmedThrowId` (a path belongs to the
throw it was asked for, and a disc thrown while a different throw is armed must not fly it).

**The frame.** The simulation is right-handed NWU; Unity's world is left-handed with `+Z` at the
aim, `+Y` up and `+X` at the thrower's right - so the simulation's **west** is the thrower's
left, and pairing west with `+X` would mirror the disc's lean and its spin. Positions and axes
go through the three unit vectors of `FlightAxes` (the aim's azimuth only: the launch angle is
inside the path, so a tilted aim must not tilt the frame), and a rotation crosses the same map
with its **angle negated**. `FlightRotation` states it as an axis and an angle rather than a
quaternion product so a check can name it, and the check is the game's own spin rule:
`ThrowAngles.SpinDirection(false, false)` is `+1` for a right-hand backhand disc, which spins
clockwise seen from above, which in Unity is a **positive** turn about `+Y` - the panel check
asserts the mapped turn comes out exactly that way. The attitude is applied as a delta from the
path's first sample onto the pose the game gave the disc at the release, because nobody has
published how the simulator's local disc axes line up with the game's and a difference would
otherwise read as a disc lying on its side. `Delta` also says the turn the short way round, so a
frame past half a spin reports the complement of the turn rather than the turn itself.

**The rotation is not that turn.** A turn said the short way round, divided by a 20 ms frame, is up
to 157 rad/s about an axis that changes frame to frame, and the first version of the path player
wrote exactly that onto the body as its `angularVelocity`. Two things came of it. A disc with
nothing along its own axis has no angular momentum, so its axis holds nothing up - which is what
"no gyroscopic stability" looks like from the camera - and the frame the game takes the disc back,
`PitchingMoment` pushes a torque at a body with no angular momentum, which swings the axis to where
the torque points instead of precessing it, so a disc that was flying level rolled over on the
fairway. So the spin is not read from the path at all: `DiscAttitude.cs` takes it from the throw -
the game's own `launchRPM * 0.10472` with its lefty and forehand signs, read off the body
`AccelerateDisc` has just written and fallen back to the throw record when the body answers no
spin - and bleeds it at the shipped `AngularDragForce` rate, `MoveTowards(y, 0, 0.02)` per 0.02 s
step. What the path contributes to the angular velocity is only the tilt of the disc's face normal
toward the tilt the path asks for this frame, which is the disc's lean (hyzer and nose are both
tilts of that normal) and is clamped to 3 rad/s; the spin phase is not asked for, because a disc is
symmetric about its own axis and asking for it is what aliased. Measured against the body's own pose
rather than against the previous sample, so a pose that has drifted is corrected instead of
integrated. `maxAngularVelocity` is re-stated at the game's own 99999 (`DiscFlightBehaviour.Start`),
because Unity's default of 7 rad/s would swallow a drive's 117 rad/s silently, and the handback
leaves that angular velocity on the body with gravity back on and the two dampings at the game's
airborne values. The panel check measures the arithmetic, including that what is handed back points
within a few degrees of the disc's own axis.

**What is switched off, and what is not.** One Harmony prefix on
`Dgm.DiscFlightBehaviour.FixedUpdate` returns `false` while the simulation drives that disc, and
that method is the whole aero step on this build: `DragForce`, `LiftForce`, `PitchingMoment`,
`AngularDragForce`, `WindPushForce`, the two dampings and `UpdateThrowData`. `Throw.currentSpeed`
and `Throw.currentRPM` are what `UpdateThrowData` kept fresh, so they are written from the path
in the same units and formulas the game's own lines use (`* 2.23694`, `y * 30/π`).
`DiscBehaviour.FixedUpdate` - `GroundAction`, `CollisionChecker`, the throw's end rules,
`Throw.FlightUpdate` for replay - is untouched, which is what lets the handback happen at the
game's own `IsGrounded`. Gravity and the two dampings are set by hand while driving (the patched
step is what zeroes them), gravity goes back on at the handback and the dampings are said again
there, so the frame after the handback does not depend on whether the patched step ever ran. The
disc is driven **by velocity**, which is the plan's rule, because a velocity-driven body still
collides - chains, basket, trees, the ground solver; if the aerodynamics patch did not fire, which
this build is known for on a MonoBehaviour's own `Update`/`FixedUpdate`, the pose is set instead so
the disc visibly flies the path, and the handback line says which mode ran by counting the steps the
patch skipped. The wind is applied the same way the velocity is - as a bias added beside the path,
not as `AddForce`, which the next frame's velocity write would erase - and both of its terms hold
above one metre off the ground, where the shipped step gates only its `WindPushForce`.

**Measured on the shipped build, Canon Park 1, against `tools\techdisc-stub.py`, option on.**
The patch does fire on `DiscFlightBehaviour.FixedUpdate` (unlike the `PlayerInput.Update` case
in [techdisc-lefty-throws.md](techdisc-lefty-throws.md)'s side effect 2):

```
FLIGHT PHYSICS: TECHDISC SIMULATION - ... (TechDisc.SimulatedFlight)
simulated flight (TechDisc.SimulatedFlight): ON - ... in still air (the flight request carries no wind), ...
Harmony patches applied: 9
simulated flight: asking for throw 1796285827 (58.3 mph, spin -1120, launch 7, disc 9/5/-1/175, drop 5 m)
simulated flight: throw 1796285827's release waits for its path, up to 6 s (TechDisc.FlightWaitSec); ...
simulated flight: throw 1796285827 has a path: 29 samples over 1.41 s, ending 34.8 m along the line and -5.6 m below the release
simulated flight: releasing throw 1796285827 (its path is on hand)
simulated flight: throw 1796285827 drives the disc (29 samples over 1.41 s, ...; no wind in it, and its flat ground sits below the hole's)
launch: mph=58.3 rpm=1120.0 hyzer=10.0 nose=-4.0 oatTorque=0.00 elev=7.4 ... flight=simulated path (throw 1796285827, 29 samples, 1.41 s) start=(592.4, 41.5, 659.9)
simulated flight: handed back after 1.42 s, 34.8 m along the throw's line (the simulated path ran out); the game's aerodynamics were skipped for 142 steps
throw landed: distance=32.1 m (105.4 ft) basket=False putt=False penalized=True duration=4.8s disc=Captain source=techdisc throw 1796285827
drift: 38.2 ft right of the aim line, 98.1 ft along it
```

The stub's shape is a shape, not TechDisc's model, so what those numbers prove is the mechanism:
the request went out with the throw's own numbers, the release waited and went as soon as the
path was on hand, the disc was driven for 1.42 s of path while the game's aerodynamics were
skipped for 142 steps, the game then flew the remaining 3.4 s to the ground and scored it, and
the throw went out of bounds on a stub path that ended 5 m below the release - a short flight
off Canon Park 1's fairway, which is what the OB dialog and `penalized=True` are about. With
the option off the same run logs no request, no path, no driving and no handback at all, and the
launch line reads `flight=game physics`.

**What it cannot do is wind.** `POST /v2/flights` takes no wind field - nothing in
`speedMph`/`spinRpm`/`launchAngle`/`releaseState`/`flightNumbers`/`maxVerticalDrop` says a
breeze - so a disc on that path flies in still air whatever the hole's `CourseCondition` says,
and `WindPushForce` is exactly the thing the patch turned off. Its ground is the flat
`maxVerticalDrop` plane, not this hole's terrain (the plan's R6), the disc flown is the throw's
`flightNumbers` rather than the hole's mold (R1), and the distance the player sees is the game's
roll to the final lie while the log's carry is the path's (R5). All four are said in the config
entry's own description, in the panel's note, in the README and in the log line printed at
Awake, so nobody has to rediscover them from a flight that looks wrong.

`tools\techdisc-stub.py` answers `POST /v2/flights` with the documented arrays - non-uniform
sample times, positions at 3 decimals, quaternion parts at 6 so they are not unit length, a sign
flip where the spin crosses half a turn - and reproduces the two refusals the endpoints have:
`422 low_speed_throw` under 10 mph and a 422 for a body without all four flight numbers. A game
run can therefore be driven through the whole option, both ways, without a play token.

## The measurement harness: wind off, throws from a file, every flight written to a CSV

[game-physics-vs-techdisc.md](game-physics-vs-techdisc.md) says a flight cannot be compared with
a simulation while the hole's wind is in it, and that the plugin's `Launch.*` keys cannot carry a
parameter sweep because BepInEx reads them once, at load. Measuring the two engines against each
other needed four things the mod did not have, and they are here as five harness switches, each
off by default so a normal session reads no file, records nothing, pins no disc and flies in the
hole's own wind. `tools\mod.cmd play-normal` writes all of them off and `tools\mod.cmd status`
says if any is on. What was measured with them, and what it said, is
[../analysis/flight-comparison/README.md](../analysis/flight-comparison/README.md).

| key | default | what it is for |
|---|---|---|
| `Debug.NoWind` | `false` | `WindHarness` answers `Vector3.zero` (and gust factor 0) from both `WeatherManager.GetWindAtPos` overloads, so the aerodynamics fly in still air. Nothing else about the hole is touched - its `CourseCondition`, HUD label and particles stay - and each overload counts the samples it answered, because a patch that binds and never runs is this build's known hazard and a "wind off" that never fired would quietly be "wind on". The gust overload's third parameter is `out float`, a by-ref type in this build's metadata: asking `AccessTools.Method` for a plain `float` finds nothing and the patch silently does not bind |
| `Debug.RecordFlight` | `false` | `FlightRecorder`, an injected `MonoBehaviour`, follows the thrown disc and writes one CSV row per throw: where it left from and along which aim, apex above the release and above the ground, the first touch of the ground (when, how far along the aim line, how far to one side, how fast, at what rpm), the roll from that touch to the final lie, the game's own `distance`, the wind samples asked and answered calm, the mold with its four numbers, mass and diameter, the hole and pin, what it hit, and either `clean` or the reason it is not. The game's `distance` is a 3-D line to the final lie with the roll inside it, which is not the quantity a simulated path ends at, so the touch and the roll are recorded apart |
| `Debug.FlightLogFile`, `Debug.SessionTag` | empty | where the rows go and what tag each row carries, so several sessions land in one file and stay told apart |
| `Debug.ThrowScriptFile`, `Debug.ScriptFlightNumbers` | empty | `ThrowScript` reads a CSV of throws and arms the next row when a throw is asked for, instead of the `Launch.*` values: `seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers`. The file is re-read on every throw, so a retry row appended while a run is going is the next throw's. `mode=sim` asks `POST /v2/flights` for that row's path and flies the disc on it (option C); `mode=game` writes the row onto the disc and leaves the flight to the game |
| `Debug.FixDisc`, `Debug.FixDiscMold` | `false`, empty | a prefix on `PlayerBehaviour.ThrowDisc` replaces the disc in the player's hand just before the game builds the `Throw`. The round restart between throws deals a disc out and the disc it deals is not the same disc each time - one session came back with a distance driver on one throw and mid-range discs on others - so a row that changed only its speed would also have changed its mold, and the aerodynamics read the mold's speed/glide/turn/fade, its mass and its diameter. With a name, the disc is built from the game's own prototype list; without one, the first throw's disc is captured and pinned. Every row carries the mold, so the pin can be checked |
| `Debug.RestartHoleAfterThrowSec`, `Debug.RestartIfThrowStallsSec` | `0` | the hole restart the task asked for, timed instead of clicked: the pause menu's own `RestartRound` is called on the game's object, because a loaded hole's button dump reports 0 buttons and injected pointer input does not reach Unity's mouse device on this machine. The second key covers a throw that never ends - an out-of-bounds dialog waits on a click the harness cannot make, and without it a run stops throwing and every later key press does nothing |
| `Debug.MaxFoliageHits` | `0` | how many foliage contacts a throw may brush and still count as a clean row. A tree, an obstacle, the chains, a penalty or a one-frame speed loss always discards it; a wooded fairway clips leaves on the way down, so with `0` every fast or high release is discarded and the sweep never gets a number |
| `Debug.AeroProbeFile` | empty | `AeroProbe`, an injected `MonoBehaviour`, samples the flying disc's own `DiscFlightCurves.GetCl/GetCd/GetCm` over angle in radians during a throw and writes `curve,angleRadians,value` rows, one mold per session (`Debug.FixDiscMold` pins which). This is the mold's real curve asset, which is not in this repo and which the tuner used to stand in for with the three presets compiled into `DiscFlightCurves`: `fit --curves analysis\tuned-physics\curve-capture.csv` flies those tables instead, and stage 1 of the fit came back near identity once they were in it |
| `Debug.AttitudeProbeFile` | empty | `AttitudeTrail` writes the flying disc frame by frame - time, along/across/height, velocity, the three angular-velocity components, spin rpm, roll and nose, in the thrower's frame - so the tuner can be checked against a game throw as a *flight*, not only as a landing: `trail` compares the two at the first touch. A landing can be matched by a wrong rotational law that cancels at one speed, which is what this file exists to catch |
| `Launch.AimOffsetDeg` | `0` | turns the release direction sideways, positive to the thrower's right, leaving the launch angle alone. The game's aim is what the mouse and the arrow keys hold and the harness cannot reach the mouse, so this is the only way a run can move a throw off the tree it hit. A script row's own `aimOffsetDeg` is added to it |

**Recording what the disc hit, not just where it landed.** `CollisionProbe` prefixes
`DiscCollision.OnCollisionEnter` and takes the layer name of what the disc met (`Terrain`,
`TerrainTrees`, `Obstacles`, `Chains`, `Basket`, ...), and `FoliageProbe` prefixes
`FoliageImpactSystem.Register` for the leaf contacts a collision callback never sees, counted only
when they land within 3 m of the disc. That is what decides a short throw is a throw that flew
into the woods rather than a short flight: the row keeps the hit list and the reason, and the run
tries the same throw again from a line turned away from the side it drifted to. Both probes are
patched always and return immediately while no throw is being recorded, so normal play pays
nothing for them.

**One harness switch, one line in the log.** `Debug.NoWind`, `Debug.RecordFlight`,
`Debug.ThrowScriptFile` and `Debug.FixDisc` each say what they are doing at startup and the launch
line of every throw repeats the wind state and the disc pin, because a flight that comes out
shorter or straighter than another run's is read as a physics difference unless the record says
the wind was switched off and the disc was pinned.

## The tuned game engine: the game's own flight step, with fitted numbers on it

`TechDisc.TunedFlight` is the mod's other way to change how a disc flies, and the one that
asks nothing of anybody. [game-physics-vs-techdisc.md](game-physics-vs-techdisc.md) measured
how far the game's aerodynamics are from a Tech Disc simulation - 15.2 m short on average, and
across the aim line on the *other side* of it, -9.9 m in game against +13.8 m in the paths -
and option C answered that by handing the disc to a path the servers computed. This option
answers it by keeping the game's own `DiscFlightBehaviour` - its lift along the disc's curve
asset, its drag, its pitching moment, its spin bleed, this hole's `WindPushForce`, its PhysX,
its terrain - and moving numbers on top of that step. They are fitted in
[src\TechDiscPhysics](../src/TechDiscPhysics) against flights the measurement harness already
saved, written to `analysis\tuned-physics\tuned-flight.cfg`, and read by the plugin.
[../analysis/tuned-physics/README.md](../analysis/tuned-physics/README.md) is the fitting side:
what the fit was fitted on, how it was solved, and how far off it still is.

| key | default | what it is for |
|---|---|---|
| `TechDisc.TunedFlight` | `false` | on, the game's own aerodynamics fly every disc with the fitted edit on them. Off - normal play - no patch of `TunedFlight.cs` touches anything, and a round flies as the game was installed |
| `TechDisc.TunedFlightFile` | empty | which tuning file to read. Empty looks for `tuned-flight.cfg` next to the mod's own files, then in the game's `Low\Spinoff Games\Disc Golf Masters\TechDiscInput` data folder, then in `analysis\tuned-physics` of the game's working folder. A bare name is looked for in those three; a path with a separator in it is read as given. A file that cannot be read leaves the game's aerodynamics alone and says so in the log |

The panel's `Fly the disc on the tuned game engine (TechDisc.TunedFlight)` box sets the first
key, `tools\mod.cmd play-normal` writes it off, and `tools\mod.cmd status` says which flight
option is on - including both being on, which it reports as both rather than picking one. The
two options are alternatives: while a simulated path is driving a disc, every tuned-flight patch
declines to touch that disc, because the game's step is already switched off for it.

**The seams, and why they are the seams they are.** Five patched methods:

| patched | handlers | what it moves |
|---|---|---|
| `DiscFlightCurves.GetCl`/`GetCd`/`GetCm` | prefix + postfix | the angle the coefficient is read at, shifted; the coefficient itself, scaled (`GetCm` also shifted) - which is what the game's own `DiscFlightModel.CurveEdit` numbers do to a curve asset |
| `DiscFlightBehaviour.AngularDragForce` | prefix + postfix | the spin bled per step and the transverse spin damped per step, in the shipped method's own two shapes - `1 - 0.05 * TimeStepFactor()` and `MoveTowards(y, 0, 0.02)` - with the fitted amounts in place of 0.05 and 0.02 |
| `DiscFlightBehaviour.Throw` | postfix | the mold's inertia tensor, scaled, after the game wrote it from `jxy * mass` and `jz * mass`; and the release the turn/fade term is measured against |
| `DiscFlightBehaviour.FixedUpdate` | postfix | the mold's `turn` and `fade` as sideways acceleration - the one term the shipped aerodynamics have no place for |
| `Throw.ThrowComplete` | postfix | one line per throw saying whether the patches ran |

Two of those seams are not where they were written first. `DiscFlightBehaviour.AngleOfAttack`
is the method that computes the angle of attack and `DiscFlightBehaviour.SetInertiaTensor` is
the method that writes the tensor; both were patched and measured to fire **0 times** - the
first run's count line read `coefficients 14703, angle 0, angular drag 921, inertia 0,
turn/fade force 921`. Each is a few lines of arithmetic, and this build's IL2CPP compiles such a
method into its caller, so Harmony replaced a body nobody calls. The angle now goes on the three
curve reads that use it - a prefix shifts the `AoA` argument before `AnimationCurve.Evaluate` -
and the tensor rides on the `Throw` that writes it: the same two edits, moved to the two places
the game actually goes through. The count line then reads `coefficients 14976, angle 14976,
angular drag 813, inertia 1, turn/fade force 813`, and `Harmony patches applied` is 18 where it
was 20.

**The turn and fade term is the disagreement in one place.** The game has no turn or fade number
in its flight: a disc turns there because its pitching moment precesses. Tech Disc's model has
both, and they are what makes a Captain (turn -2) drift to the thrower's LEFT in game and to the
RIGHT in a server's flight. The term is the server's shape - turn while the disc is near its
release speed, fade as it loses it, both needing spin to exist at all, with the forehand and
lefty sign the game's own release uses - applied along the disc's heading. Both coefficients at
0 leave the term out, which is the game as it flies today. It is sent as
`AddForce(right * accel * rb.mass, ForceMode.Force)` because the fitted number is an
acceleration and that mode divides by the mass: a 0.23 kg disc would otherwise get 4.3 times the
acceleration the tuner fitted. `WindPushForce` goes the other way round - the game sends a force
and the tuner's `WindPush` divides that same shape by the mass - so each side is consistent with
its own.

**Wind stays.** `WindPushForce` and `AirSpeed` run as shipped, so a breeze on the hole still
moves a tuned disc, and the tuning is not a wind correction: the fit was done with
`Debug.NoWind` so a fitted number is never a breeze in disguise. A tuned flight whose patches
never fired would look exactly like a disc that simply flies badly, which is why each patch
counts the frames it fired and the throw's last line says so.

**Measured on the shipped build, Canon Park 1, wind off, the same release twice each way.** The
two runs differ in one key, `TechDisc.TunedFlight`. The disc is pinned to a Captain, the row is
the matrix's `B` release (55 mph, 1118 rpm, hyzer 0, nose 0, launch 8 degrees, aim 12 degrees
left), the tee is the round restart's own, and no throw met anything:

```
FLIGHT TUNING: FLIGHT TUNING OFF - the game's own aerodynamics, exactly as installed, fly every
  disc (TechDisc.TunedFlight is off)                          [Harmony patches applied: 18]
launch: mph=55.0 rpm=1118.0 hyzer=0.0 nose=0.0 oatTorque=0.00 elev=8.0 ... disc=Captain
  discpin=pinned to Captain 13/5/-2/2 source=measurement script row T-c1 flight=game physics wind=OFF
throw landed: distance=93.8 m (307.8 ft) basket=False putt=False penalized=False duration=7.8s
drift: 59.7 ft left of the aim line, 301.9 ft along it
flight telemetry: row=T-c1 ... apex=5.6 m above the release ... first touch 5.92 s, 89.1 m along
  the aim, 16.0 m left of it, 14.1 m/s; ... wind: off, 1706 samples taken by the flight, 1706
  answered calm; ... CLEAN
throw landed: distance=94.2 m (309.2 ft) ...     [the same row again: 89.2 m along, 16.2 m left]

FLIGHT TUNING: FLIGHT TUNING ON from ...\analysis\tuned-physics\tuned-flight.cfg - the game's own
  DiscFlightBehaviour flies every disc, wind included, with lift x1.213  drag x1.211
  moment x0.670 + 0.0003  aoa -0.7 deg  spin bleed 0.000 rad/step  transverse drag 0.300/step
  inertia x0.557  turn 2.216  fade 0.309 m/s2 per number
throw landed: distance=101.4 m (332.6 ft) basket=False putt=False penalized=False duration=9.1s
drift: 72.2 ft right of the aim line, 324.6 ft along it
flight telemetry: row=T-c1 ... apex=4.4 m above the release ... first touch 6.77 s, 94.8 m along
  the aim, 25.9 m right of it, 11.9 m/s; ... wind: off, 2011 samples taken by the flight, 2011
  answered calm; ... CLEAN
tuned flight patch counts: coefficients 14976, angle 14976, angular drag 813, inertia 1,
  turn/fade force 813
```

That release's Tech Disc flight, saved by the harness, is 120.6 m along the aim and 31.9 m to
the right of it. The game as installed flies it 89.1 m along and 16.0 m to the **wrong** side of
the line - 48 m from the server's drift; tuned, the same disc flies 94.8 m along and 25.9 m to
the right side, 6 m from it. The tuner's own model predicted this throw's tuned flight at
94.0 m along and 4.95 m of apex against the 94.8 m and 4.4 m measured, and the model has no
terrain, so what is left there is the fairway the disc came down on. Carry is still 26 m short
of the server's number: [../analysis/tuned-physics/README.md](../analysis/tuned-physics/README.md)
says what that is made of, and what this tuning does not know.

**That 26 m is closed, and it took more than one disc to say so.**
[tuned-flight-within-5m.md](tuned-flight-within-5m.md) is the plan that chased it and
[../analysis/tuned-physics/acceptance.md](../analysis/tuned-physics/acceptance.md) is the answer:
on Minoka Springs YELLOW 1, wind off, eighteen clean throws over a Captain, an Explorer and a
Fuse, the game's first touch within 3.99 m of the server flight's carry and 2.98 m of its
sideways line on the worst row. Three things changed. `tuned-flight.cfg` now carries the **whole**
edit - stage 1's calibration under stage 2's tune, because the tune was fitted with it - and it
carries a `[MoldType]` section per mold, which the plugin resolves at the throw from the flying
disc's `DiscMold.moldType`: one set of ten numbers does not hold a distance driver, a fairway
driver and a midrange inside 5 m, and a mold with no section rides on the base. The model the fit
runs flies the disc's own captured curve tables rather than the three presets in `DiscFlightCurves`,
which the two harness switches below wrote. And the fit asks for the landing the **shipped game**
is measured to give rather than the landing its own flat plane is crossed at, by the metres in
`analysis\tuned-physics\game-transfer.csv` - about 2 m short of the model, on every mold, which is
this hole's ground and not something a knob can buy back.

**Nothing is fitted at load and nothing is asked of the network.** `TunedFlight.Load()` reads one
small text file. It runs at `Awake` and again on the first throw of a session that found nothing,
so a fit that finishes while a game is open is read by the next throw - the normal way a person
tunes, not an edge case. A file missing a key leaves that number at the game's own value, and a
value that cannot be parsed is reported and ignored rather than guessed at, so a half-written
tuning moves what it names and nothing else.
