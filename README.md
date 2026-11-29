# Disc Golf Masters — Tech Disc input mod

This is a mod for feeding a **Tech Disc** into **Disc Golf Masters** on Steam as the input to a throw.
The mod reads throws from Tech Disc, and throws them in the game.
Please note this mod will not work without a Tech Disc "Play" subscription to get the required API key.

The mod is intended to be easy to set up and use.
1. Install the mod loader onto your system via the Windows installer.
2. In the mod loader gui setup tool, click the Install button to install the mod into the game.  (Please note the game won't let you buy things when the mod is installed, so click the uninstall button within the mod loader gui tool to disable the mod to be able to purchase things.  The mod can be reinstalled afterwards.  (No need to uninstall the mod loader fully).
3. In the mod loader, enter your tech disc API key then click "Save key" and "Check it works" to confirm.  
4. Connect your Tech Disc using whatever method you prefer, either via PC or via a phone.  I've only tested with the tech disc connected to an Android phone using Tech Disc's app, though I'm sure any other method should work fine.
5. In game, you can either throw using the Tech Disc by throwing your physical disc or the normal in-game mouse or keyboard controls still work as well.  


## Implementation details: 

| File | What it answers |
|---|---|
| `README.md` (this file) | What this is, and how to install it, switch it on and play with it |
| **[plans/techdisc-implementation.md](plans/techdisc-implementation.md)** | **The implementation details**: how the mod reaches the throw code, the classes and config keys behind each behaviour, the launch-angle arithmetic, what the on-screen box and the aiming dashes draw and how that was measured, the file-by-file layout, and how the plugin and the installer are built |
| [plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md) | Everything about modding this game, and the proof that a mod can reach the throw code. Section **4b** is the shipped-game work: the mod loads, drives the menus to a hole, and a scripted throw releases a disc there with the launch override applied |
| [plans/techdisc-api-v2.md](plans/techdisc-api-v2.md) | The TechDisc V2 API as it is published: the four release numbers, the server-time cursor rules that say a throw is new, low-speed attempts, rate limits, and where the play token is kept |
| [plans/handoff-next-session.md](plans/handoff-next-session.md) | The established facts and measured numbers a next session should not re-derive |

## Install it: one setup program

```bat
_sandbox\installer-out\TechDiscMod-Setup-1.0.0.exe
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

## Advanced debugging... Check the API before a session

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

The mod loads through BepInEx 6 (modding framework for Unity) into an IL2CPP game, so a folder without `GameAssembly.dll` 
is refused by the installer.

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

How to build the installer: Build it once here:
```bat
tools\build-installer.cmd          :: stages the mod and the panel, compiles the setup program
```

