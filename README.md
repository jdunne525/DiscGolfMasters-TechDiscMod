# Disc Golf Masters — Tech Disc input mod

Feasibility study, plan and working mod for feeding a **Tech Disc** (a thrown
disc-shaped controller) into **Disc Golf Masters** on Steam as the input to a throw.
The mod loads into the shipped build, reads your throws from Tech Disc, and throws
them in the game: run `_sandbox\installer-out\TechDiscMod-Setup-1.0.0.exe` (built by
`tools\build-installer.cmd`) and it finds the game, puts the mod in it and offers the
control panel; or `tools\mod-gui.cmd` opens that panel from a repo checkout, and
`tools\mod.cmd install` and `tools\mod.cmd enable` do the same from a prompt.
"Install it" below says which to use, and "Play with it" says how to start a round.

* Task started: 2026-11-24
* Game: Disc Golf Masters, Steam app **2819400** (Spin Off Games / Bonus Stage Publishing)
* Local build studied: the **shipped EA build**, version **0.4.0**, buildNumber **4744**,
  Unity **6000.3.27f1**, scripting backend **IL2CPP**,
  installed at `G:\Games\steam_joe\steamapps\common\Disc Golf Masters`

The mod is built for that build only: it loads through BepInEx 6 into an IL2CPP game, so a
folder without `GameAssembly.dll` is refused by the installer, the panel and `tools\mod.cmd`
alike rather than installed into. (An early proof-of-concept ran on a Mono install; that code
is gone, and what it measured is in
[plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md).)

What this is, how to install it and how to play with it is below. How it works — the
patches, the config keys, the launch-angle arithmetic, what the on-screen lines say and
how each of those was measured — is in
**[plans/techdisc-implementation.md](plans/techdisc-implementation.md)**.

## Where each thing is written down

| File | What it answers |
|---|---|
| `README.md` (this file) | What this is, and how to install it, switch it on and play with it |
| **[plans/techdisc-implementation.md](plans/techdisc-implementation.md)** | **The implementation details**: how the mod reaches the throw code, the classes and config keys behind each behaviour, the launch-angle arithmetic, what the on-screen box and the aiming dashes draw and how that was measured, the file-by-file layout, and how the plugin and the installer are built |
| [plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md) | Everything about modding this game, and the proof that a mod can reach the throw code. Section **4b** is the shipped-game work: the mod loads, drives the menus to a hole, and a scripted throw releases a disc there with the launch override applied |
| [plans/techdisc-api-v2.md](plans/techdisc-api-v2.md) | The TechDisc V2 API as it is published: the four release numbers, the server-time cursor rules that say a throw is new, low-speed attempts, rate limits, and where the play token is kept |
| [plans/handoff-next-session.md](plans/handoff-next-session.md) | The established facts and measured numbers a next session should not re-derive |

## Layout

| Path | What it is |
|---|---|
| `plans/` | The documents in the table above |
| `src/TechDiscInput.Il2Cpp/` | The plugin for the **shipped** game (BepInEx 6 / IL2CPP) — the mod itself |
| `src/TechDiscReader/` | The same API at the command line: server time, discs, latest throw, a throw by id |
| `src/TechDiscModGui/`, `tools/mod-gui.cmd` | The switches in a window instead of a prompt |
| `src/TechDiscPanelCheck/`, `tools/panel-test.cmd` | The on-screen throw stats checked without the game |
| `installer/techdisc-mod.iss`, `installer/install-notes.txt`, `installer/README-installed.txt` | The setup program's script, what it shows before installing, and the readme it leaves next to the installed mod |
| `tools/build-installer.ps1`, `tools/build-installer.cmd` | Build `TechDiscMod-Setup-<version>.exe`: stages the plugin, BepInEx and the panel, then compiles the setup program |
| `tools/mod.ps1`, `tools/mod.cmd` | The mod's on/off switch and status: `install`, `enable`, `disable`, `uninstall`, `play-normal`, `status` |
| `tools/dgm-paths.ps1` | Where the game is and where the mod's files are — dot-sourced by the scripts above so they all answer the same way |
| `tools/techdisc-token.ps1`, `tools/techdisc-token.cmd` | Where the play token lives, when it expires, and how to change it (the token is never printed) |
| `tools/reader.cmd` | The command-line reader without typing the `dotnet run` line |
| `tools/techdisc-stub.py`, `tools/techdisc-reader-test.sh` | A local stand-in for the API's contract, and the checks that run the reader against it |
| `tools/gen-proxies.ps1`, `tools/build-deploy-il2cpp.ps1`, `tools/install-mod.ps1`, `tools/uninstall-mod.ps1` | Building, staging and installing the IL2CPP mod |
| `screenshots/`, `img/` | What it looks like in game |
| `_sandbox/` | Local scratch: the deploy folders, the installer payload and its output, logs (not in git) |

What each file holds — the plugin's classes and what they patch, what each script does, and
what each check compiles — is in
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "What each file is".

## Install it: one setup program

For somebody who only wants to play, there is one file to run. Build it once here:

```bat
tools\build-installer.cmd          :: stages the mod and the panel, compiles the setup program
_sandbox\installer-out\TechDiscMod-Setup-1.0.0.exe   :: the file you hand over
```

That .exe finds the game on its own: Steam's registry entry says where Steam is, that
install's `steamapps\libraryfolders.vdf` lists the libraries, and a library's
`appmanifest_2819400.acf` names the install folder. The folder it found is shown for the
person to confirm or change. When nothing turns up it says so and asks for the folder — the
one holding `Disc Golf Masters.exe` — and a folder with no `GameAssembly.dll` is refused with
the reason rather than installed into. It then puts BepInEx 6, the plugin, the panel and the
command-line switches in the game folder, writes the `doorstop_config.ini` that points at them,
and offers the panel at the end. "Add and remove programs" removes exactly what it added.

Whoever gets that file needs no repo, no .NET SDK and no path typed in: the panel it installs
is self-contained, and the installed `TechDiscMod\tools\mod.cmd` works on the game folder it
stands in. `installer\README-installed.txt` is what they read afterwards. `tools\install-mod.ps1`
is the same mod installed as two files in the game folder with BepInEx kept in a deploy folder
elsewhere, which is the layout a repo checkout uses.

Building it needs Inno Setup 6 (https://jrsoftware.org/); when none is installed
`tools\build-installer.cmd` prints where to get it and stops without touching the game.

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

`tools\mod.cmd status` answers "what is where, and what the next launch does?" — the game
folder, whether BepInEx will load, which plugin dll and when it was built, where the log is,
whether a play token is present, and what is armed at launch. The throw source is the same
answer every time: with the plugin loaded the Tech Disc throws, and there is no switch for
it. It also lists any play change the plugin's config file still holds — a launch override
left on, a drive's numbers in a `Launch.*` key, the menu driver allowed, a `TechDisc.Enabled`
key an older plugin wrote — because BepInEx saves that file and a test run's values survive it.

### Playing without the mod writing on your throw

There is no throw-source switch to turn off: the Tech Disc is the source whenever the plugin
loads, and a throw that arrives from your account puts its numbers on the next disc. What
leaves a throw to the game is the absence of anything armed — **nothing armed means nothing
written**: with no Tech Disc throw and `Launch.Enabled` off, your swing gives the disc the
game's own speed, spin, hyzer, nose and angle, whatever the config file holds. A putt is the
game's own throw whatever is armed — a drive's numbers are never put on a putt swing, so
putting cannot be made to fly like a drive. `tools\mod.cmd play-normal` puts the plugin's
config file back to that play state in one command (`tools/normal-play.cfg` is the file it
copies), and the play token is deliberately not in it.

What the game ships is `tools\mod.cmd disable`: BepInEx does not load at all.

### Side step: one press moves you to one side, and you stay there

The game's own lean-out is a **hold**: its bindings read a control held while the move
happens — the mouse's middle button with a sideways move, the gamepad's left trigger or the
left stick pushed sideways (`InputActions` map actions `LeanOutLeft` / `LeanOutRight`). A
Tech Disc throw arrives over the network while nobody is at the keyboard at all, so a
position you hold a key to keep is a position you cannot throw from. The mod's own side step
(`src/TechDiscInput.Il2Cpp/SideStep.cs`) is a **tap** instead:

| key | what one press does |
|---|---|
| `Z` | one step to the **left** of the aim you are holding |
| `X` | one step to the **right** of it |
| `Backspace` | walk back to the lie the game put you at |

One press is one step, walked rather than teleported, and about a metre — **1 m either way is
the reach of the control** (`Controls.SideStepMaxM`), so a run of presses cannot walk you away
from the shot you are lining up: a press past the limit says so instead. The player **stays
where the step landed** — through the throw and the flight after it — because the mod holds
them there. Press the other key to step back one step at a time, and `Backspace` walks back to
the lie. Nothing has to be held on the keyboard, and the aim itself is untouched: a step goes
sideways to the line being thrown. The game moving you to its own lie — the next lie, a
re-throw, a restarted hole — ends the step, and the game's own lean-out takes the position
back the moment you move it by hand. `Controls.SideStep = false` puts the keys away, takes the
hold off, and leaves the game's own lean-out controls the only ones. How far a step goes and
what the game allows, where the disc then leaves from, the tee pad's own rule that walks a
player back to the pad and what answers it, and the lines that say all of this are in
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "Side step".

## The control panel: the same switches in a window

For someone who does not want a prompt at all:

```bat
tools\mod-gui.cmd
```

One window, five groups, no tabs, and it scrolls: the page is as tall as its content and
the window as tall as it can be, so a small window moves the bottom of the page behind a
scrollbar instead of cutting a group off, and a narrow one rewraps the text rather than
losing the end of a path.

| group | what it is for |
|---|---|
| Where it is | the game folder and its backend, the deploy folder, the plugin dll and when it was built, the mod's config file, the log — each said as present or missing, never assumed |
| The mod's switch | `Install`, `Turn ON`, `Turn OFF`, `Uninstall`, `Rebuild plugin`, `Refresh`, and starting the game directly or through Steam |
| What the mod does in game | `TechDisc.AutoThrow`, `Debug.ShowStatusHud` and `TechDisc.InvertNose`. The throw source has no switch: the Tech Disc throws whenever the mod loads, and the line says so |
| Tech Disc API key | paste a Play token, save it, see its length/fingerprint/expiry, remove it, and "Check it works" against the API the game will call |
| What happened | the output of whatever just ran, and the tail of `LogOutput.log` |

The same exe answers without a window, which is how a script reads it:

```bat
tools\mod-gui.cmd --status      the state, as text (the panel's "Where it is")
tools\mod-gui.cmd --check-key   the stored key, asked against the API: 200/204 or the error
tools\mod-gui.cmd --selftest    its own checks — no game, no network, no real files touched
```

The window decides nothing the command line decides differently: every switch runs this
repo's own `tools\*.ps1`, so the panel and `tools\mod.cmd` cannot drift apart, and nothing
destructive happens without asking. What those rules are, what `--selftest` covers, how the
panel is built and why it reads and writes the plugin's own token store, are in
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "The control panel".

## What is on screen while you play

* **The Tech Disc's side of the throw**, in a box against the left edge of the screen while a
  hole is loaded: `TECH DISC` in green, the link's state on one line under it, the release
  angle under that, where the side step left you, and under those the Tech Disc throw the mod
  has registered — a label and a number per input, big enough to read at a glance, the launch
  angle among them with the aim it is added to and the angle that comes out of the two.
  At the bottom of the box, in small type, the keys of the side step: `z left  x right
  backspace to the lie`. `Debug.ShowStatusHud = false` hides the box; every throw's log line
  says what wrote it whatever the box does.
* **Two dashes at the crosshairs** while a shot is being lined up: a pale one at the 0-degree
  direction, and a green one at the angle the disc would leave at when a Tech Disc launch
  angle is armed. Each is about 22 px wide with its label beside it, not a line across the
  view, and it is drawn only while a shot is being lined up — a menu, a lie-to-lie dialog and
  a disc already in flight carry no dash. `Debug.ShowAngleLines = false` draws nothing on the view.
* **Nothing written on a throw** while nothing is armed: your swing, and the game's own speed,
  spin, hyzer, nose and angle, whatever the config file holds. The box says `not armed — …`
  with the reason when a throw arrived and was not put on a disc.

The box and the dashes are drawn by the mod, so a screen showing **neither** is a screen the
mod is not in: `tools\mod.cmd status` answers whether BepInEx will load at the next launch, and
`tools\mod.cmd enable` puts it back. (`tools\mod.cmd disable` is the state where the game starts
as shipped, and it is also what a check of "the mod off boots clean" leaves behind — see
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "The status box".)

The box's size and placement, the exact wording of its lines, the arithmetic the angle line
adds up, and how each of those marks is checked are in
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "The status box",
"The launch angle" and "The throw's numbers on screen".

## Playing a round with Tech Disc

With the mod loaded and the token stored, a round plays like this: you throw your
Tech Disc, the mod reads that throw from the API within a second or two, and the disc in
the game releases with your speed, spin, hyzer, nose angle and launch angle
(`TechDisc.AutoThrow`, on by default). Turn `AutoThrow` off if you would rather release
with the game's own controls and only borrow the numbers. A throw only releases when the
game is ready to throw and no disc is in flight — a throw that lands while you are walking
to the next lie arms the numbers and says so instead of firing into a menu.

The plugin reads this account's throws from `https://api.techdisc.com` and puts their
`speedMph`, `spinRpm`, `hyzerAngle`, `noseAngle` and `launchAngle` on the launch override as
soon as it loads — there is no `TechDisc.Enabled` to turn that on, and nothing else asks;
`ApplyThrowToLaunch` is what lets it write. The nose angle goes in with its sign flipped
(`TechDisc.InvertNose`, on by default): Tech Disc gives nose-up as positive, while the game's
nose field tilts the nose *down* for a positive value, so a reported nose-up throw written as
it came pitched into its own climb and flew far short of what it measured. What the API gives,
and how a throw is known to be new, is [plans/techdisc-api-v2.md](plans/techdisc-api-v2.md).

## The Tech Disc play token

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

## Check the API before a session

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

Every timestamp the mod reports is Tech Disc's server clock, and this PC's clock is only ever
printed as a drift figure — see
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "Which clock decides
whether a throw is new".

## Building the plugin yourself

One plugin project: the shipped game is IL2CPP and the mod loads into it. For that build:
`tools\gen-proxies.ps1` for the install you are targeting, then
`tools\build-deploy-il2cpp.ps1` for the BepInEx deploy folder and the staged plugin.
`tools\install-mod.ps1` and `tools\uninstall-mod.ps1` point a game folder at the mod — two
files added, nothing removed — and `tools\mod.cmd` is the same thing as the on/off switch
described above. `tools\dgm-paths.ps1` is where they all read the game's location from.

`tools\build-installer.cmd` then stages what those produced — the loader, BepInEx, the plugin,
its config as the mod ships it (off, swinging with the game's own values) and the panel — and
compiles `installer\techdisc-mod.iss` with Inno Setup's ISCC into
`_sandbox\installer-out\TechDiscMod-Setup-<version>.exe`. Nothing about the game's folder is
baked into it: the setup program looks the install up when it runs.

The commands in full, the harness keys in play (`F9`, `F10`, `F12`, each carrying a tap and a
hold action), the scripted end-to-end run `tools/drive-to-hole.sh`, and the
gotchas around menu driving, the proxy cache, and the EA build's modification dialog are in
[plans/techdisc-implementation.md](plans/techdisc-implementation.md), "Build and run against
the shipped game (IL2CPP)".
