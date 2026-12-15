# Disc Golf Masters — Tech Disc input mod

Throw your **Tech Disc** and the disc in **Disc Golf Masters** throws with the same
throw: your speed, spin, hyzer, nose angle and launch angle. A small box on the left of
the screen shows what the mod is doing while you play, and a control panel window is
where you put your Tech Disc key in.

Please note this mod requires a Tech Disc API Key, available via a Play subscription to be able to run.  

It loads into the shipped Steam build. Installed means it works — there is nothing to
turn on, and taking it out puts the game back exactly as Steam installed it.

## Download

https://github.com/jdunne525/DiscGolfMasters-TechDiscMod/releases

What this version changes since the one before it is in
[RELEASE_NOTES.md](RELEASE_NOTES.md), which is the text that release is shared with.

## Install

1. Close Disc Golf Masters.
2. Run **`TechDiscMod-Setup-x.x.x.exe`** — the setup file this mod is shared as, built from
   this repository by `tools\build-installer.cmd` (it lands in this repo's `installer\` folder).
   It finds the game through Steam and puts the mod's files in **`C:\Games\DiscGolfMasters_TechDiscMod`**
   unless you choose another folder; the game folder is shown on the page after it, so you can
   confirm which install is meant or pick another. A game folder that is not this game is refused
   with the reason, not written into.
3. Leave the box on the last page ticked — **"Open the Tech Disc control panel"** — and the
   panel opens as soon as the install finishes.

You get: the mod in its own folder, with two files in the game folder that load it —
`winhttp.dll` and a `doorstop_config.ini` pointing at the mod's folder — a **DGM tech disc mod
control panel** shortcut on your Desktop (and in the Start menu), and the same panel from the Start
menu's "Tech Disc mod" folder. Nothing else about your game is touched, and you need no other
program to run it.

![The Tech Disc control panel as it ships: what the mod is and where its files are, the
buttons that put it in and take it out, what it does in game, and the four options for which
engine flies a disc (the screenshot below still shows the panel with the speed-scalar option that
this build dropped). The window scrolls to the rest - your Tech Disc key, and what the mod is
doing](img/CfgtoolScreenshot1.png)

The window scrolls when it cannot show everything: the mouse wheel, `PageUp` / `PageDown` /
`Home` / `End`, or the bar at its right edge. Make it taller and more of it fits.

## Game launch

Disc Golf Masters shows one dialog any time it starts with a mod in it:

![Disc Golf Masters saying a game modification was identified](img/screenshots_warning.png)

**Press Enter** and the game continues. Two things to know:

* **Online modes are closed on this machine while the mod is installed** — the game refuses
  its anti-cheat handshake when a modification is present. Solo rounds, practice and offline
  games are unaffected. Uninstalling gives online modes back.
* The mod is part of the game from the next launch. If the green box on the left of the
  screen is missing, the mod is not in — the panel says so.
* Please note the game won't let you buy things when the mod is installed, so click the uninstall button within the mod loader gui tool to disable the mod to be able to purchase things.  The mod can be reinstalled afterwards.  (No need to uninstall the mod loader fully).

## The loader, and the other mod

The loading files - `doorstop_config.ini` and `winhttp.dll` in the game folder, `BepInEx\` and the
.NET runtime beside the game - belong to the [Disc Golf Masters mod loader](docs/mod-loader.md), a
repo of its own, not to this mod. Any mod installed first brings it; a mod installed second finds it
and adds only its own plugin, so both mods load through one loader and each has its own install,
uninstall and on/off switch. `tools\loader.cmd mods` lists what loads here and `tools\loader.cmd
disable -Mod coursestudio` switches the other one with the loader's own verb; `tools\loader.cmd
status` says the same on the command line. This mod's own panel stays this mod's - its throws, its
tuning, its token - and lists no other mod. The setup installs the loader's window,
**Disc Golf Masters Mod Manager**, and a "Disc Golf Masters Mod Manager" shortcut for it in the Start
Menu and on the Desktop, so either mod can be installed, switched off, switched back on or taken out
from there rather than from this mod's panel, and each mod's own control panel opens from there as
that mod's own executable. Uninstalling one mod leaves the
other loading, and the loader goes only when the last mod is gone - which puts the game folder back
to what Steam installed.

## Put your Tech Disc key in

The panel's **"Tech Disc API key"** box is the only thing you have to add. Get a Play token
from the TechDisc web or mobile app (it needs the `loadLastThrow` permission), paste it, and
press **Save key**. The panel then shows its length, a fingerprint and its expiry day — never
the key itself. When the token expires, paste a new one: the running mod notices it within
about a second, so no restart and no reinstall. The key is kept with the game's own data, not
inside the mod, and removing it is a button in the same box.

## Play

Throw your Tech Disc as you normally would. Within a second or two the mod reads that throw
from Tech Disc and the disc in the game releases with those numbers. `TechDisc.AutoThrow` is on by
default — that release is how the mod is meant to work, so it is no longer a box on the panel; a
run that wants the game's own release and only the Tech Disc's numbers writes `false` into that key
in the mod's config file while the game is closed.

A throw only releases when the game is ready to throw and no disc is in flight. A throw that
arrives while you are walking to the next lie saves its numbers and says so instead of firing
into a menu, and the next disc you throw gets them. **Nothing is written to a throw that isn't
armed**: with no Tech Disc throw waiting, your swing gives the disc the game's own numbers. A putt
is the game's own throw — a drive's numbers are never put on a putt swing — unless the panel's
**"No in-game putting mode"** box (`TechDisc.PuttingUsesSelectedEngine`) is ticked, which throws a
Tech Disc thrown in putting mode as the throw it was reported instead.

The box on the left of the screen shows it all while a hole is loaded: `TECH DISC` in green,
the link's state, which physics engine the mod is loaded with (`engine  game physics, speed x1.06-1.28`,
`engine  Tech Disc flight, with wind`), the release angle, and the throw's numbers as your Tech
Disc recorded them — `speed 58.3 mph`, `spin -1120.0 rpm`, `hyzer +10.0°`, `nose +4.0°`,
`launch +7.0°` — with the distance the game scored for that disc under them once it has landed
(`distance  53.7 m (176.0 ft)`). The small line at the bottom names the keys:
`arrows aim  z/x/bs = lie  P engine  G repeat` — `P engine` names the key that changes which
engine the next throw flies ([below](#the-key-that-changes-the-engine)) and `G repeat` the key that
throws the last throw again on that engine ([below](#the-key-that-throws-the-last-throw-again)).
Both words are the keys your config names, so a config that names no key prints no key. The line has
48 characters to work in, so with both key words on it `backspace` is written `bs` and `the lie` is
written `lie`; with only the engine key on it, the same line reads
`arrows aim  z/x/backspace = the lie  P engine`. What those numbers were
turned into on the way to the disc — a spin's magnitude, a flipped sign, an aim added to the
launch angle — is not on the box; it is in the throw's line in `BepInEx\LogOutput.log`.

![In game: the box on the left says TECH DISC and lists the throw's numbers](img/screenshots_a.png)

### Forehand and backhand

Your throw says which arm made it, and the game lines you up with one arm at a time — `F` is its
own switch between them. When your throw was made with the arm you are **not** lined up in, the
mod moves you before the disc is released, using the game's own switch rather than writing a flag
onto the disc, so the stance, the animation and the spin direction follow the arm and not only the
numbers. The box's status line says which arm you stand in — `arm backhand`, `arm forehand` — and
it moves when you press `F` yourself, because the word is the game's stance.

It only moves between stances that have both arms: standing, runup and kneeling. A putt swing and
the sideways stances are left exactly as the game has them, and a throw that names no arm — a
putt, a tomahawk — changes nothing. `TechDisc.AutoSwitchArm` is the switch, on by default; with it
off the mod still reports the arm your throw was made with and `F` is the only thing that switches
it. A switch costs the game's next swing its power for a moment, so the release waits that moment
out instead of throwing a weak disc.

The box's status line also says which **hand** the game throws with — `lefty` or `righty`. That is
your own setting on the game's settings screen, and the mod never changes it on a throw's behalf:
what it does when it moves under you is the game's business, not a throw's. So a throw made with
the other hand than the game is in is **reported rather than fixed** — an amber line on the box,
`lefty throw  game right-handed  Lefty mode on`, and the same thing said in a sentence in the log —
because that disc flies the way the game throws, not the way you threw. Put Lefty mode where your
throw was made and the line goes away. The arm switch above still runs in that case, so a
left-handed forehand still lines you up forehand; the warning says the hand is what is left wrong.

### Stepping to the side

A Tech Disc throw arrives over the network while nobody is at the keyboard, so a position you
have to *hold* a key for is a position you cannot throw from. The mod's side step is a **tap**:

| key | what one press does |
|---|---|
| `Z` | one step to the **left** of the aim you are holding |
| `X` | one step to the **right** of it |
| `Backspace` | walk back to the lie the game put you at |

One press is one step, walked rather than teleported, and about a metre. A metre is the whole
reach of the control, so pressing past it says so instead of walking you away from the shot
you are lining up — and you **stay** where the step landed, through the throw and the flight
after it. The aim is untouched: a step goes sideways to the line being thrown. When the game
moves you to a new lie, the step ends and the game's own lean-out takes the position back the
moment you move it by hand.

### Steering with the arrow keys

The direction a throw leaves along is the aim you are holding, and the arrow keys change it the
way the mouse does:

| key | what holding it does |
|---|---|
| `Up` / `Down` | raise or lower the **launch angle** the disc leaves at |
| `Left` / `Right` | turn the aim **sideways**, and with it the line the drift is measured against |

They are the game's own aim, not a copy of it: an arrow moves the aim the game itself turns, so
the game's turn rate, its ±30 degree cap and its tee-pad sideways limit apply as they ship —
measured on Canon Park 1, a right arrow swept 21 degrees across the fairway while a left arrow
at the same lie was held at the aim the hole gave. Hold a key to keep turning, let go to stop;
the aim stays where you left it and the disc leaves along it. The box no longer prints the turn
under its angle line — its last line names the keys — and the throw's log line carries how far
the arrows had turned the aim, measured against the aim the game pointed you at, as `aimkeys=`.

Two config entries belong to them: `Controls.AimKeys` (the switch, on by default) and
`Controls.AimKeyStrength` (how fast an arrow turns the aim, 0.2 to 1 — the game reads a stick
under 0.20 as nothing, so 0.2 is the floor; 1 is a gamepad stick shoved all the way over). With
the switch off the arrows raise nothing and the aim is the mouse's and the stick's alone. The
arrows are in neither the game's own gameplay keys nor any of its input callbacks, so they cost
no game control; and like the mouse's aim they stand back while a menu, a transition screen or
the action wheel has the screen.

### Flying the disc on the Tech Disc's simulated path

The app's default: the flight selection names `TechDiscWithWind` unless you move it, and
`tools\mod.cmd play-normal` writes it back. With the selection on **"Game engine as installed"** or
**"Game engine + fitted numbers"**, the game's aerodynamics fly
every disc, this hole's wind included, exactly as they always have. The panel's
**"TechDisc path, no wind"** and **"TechDisc path, with wind"** radios switch this engine on and
off - they write
`TechDisc.FlightEngine` as `TechDiscNoWind` and `TechDiscWithWind` -
`tools\mod.cmd status` says which engine is selected, and `tools\mod.cmd play-normal` writes the
selection back to `TechDiscWithWind`.

On, a Tech Disc throw waits a moment for the Tech Disc servers to simulate it
(`TechDisc.FlightWaitSec`, 4 s by default) and the disc then flies the path that came back: the
game's aerodynamics step is turned off for that one disc, and the game takes the disc back at
the first touch of the real ground, or when the path runs out, gravity back on. Everything else
stays the game's - the camera, the roll, the grounding, the lie, the score, and every throw that
did not come from your Tech Disc.

What that simulation does not have is **wind**. The flight request carries no wind field at all,
so the disc flies in still air however much breeze the hole has; and its own ground is a flat
plane below the release rather than this hole's terrain, which is why the disc is handed back
above the real ground instead of flown down to that plane. So a simulated flight lands where the
simulation says it does, which is usually shorter than the same throw flown by the game into a
breeze, and its drift is the throw's own lean rather than the hole's wind.

**"TechDisc path, with wind"** (`TechDisc.FlightEngine = TechDiscWithWind`, the radio that replaced
`TechDisc.SimulatedFlightWind`) puts the game's own wind terms on the disc beside the path: two of
them on its velocity - `WindPushForce`, the downwind push the game applies above a metre off the
ground, and the drag the changed airspeed adds - so a headwind shortens such a flight and a crosswind
drifts it, and one on its attitude, the wind part of the game's pitching moment, which is below.
The path flown is still the still-air path that came back: the wind's lift half cannot be put on a
disc whose pose is written from the path every frame, and a lift delta on top of a path that already
balances gravity climbs the disc out of it. The two velocity terms are applied only above a metre off
the ground, where a disc catches no wind at all - the shipped step gates only its push there, and
reading the hole's wind into the drag of a disc that has already met the ground is what moved a disc
that should have been rolling. `TechDisc.WindStrength` sets how hard those two push and is **0.5 by
default**, half the shipped step's accelerations, because those accelerations
belong to a response - the lift the same airspeed adds, the moment that turns the disc into the
wind, the climb and the longer flight that follow - none of which a disc whose pose comes from a
still-air path can have. The two halves have their own knobs, because they do not transfer equally:
`TechDisc.WindDragFraction` is the drag half alone and `TechDisc.WindPushFraction` is the crosswind
push alone, each 0 to 1 and each multiplying whichever shape is chosen. The push is at **1** because
it is the half that measured right: at Minoka Springs a 5 m/s crosswind moved the game's disc 13.1 m
downwind and a disc flying the path 11.7 m, with carry untouched on both sides. The drag half is the
one that does not transfer: a 5 m/s headwind cost the game's throw 14.1 m of carry and cost the same
throw on the path 40.8 m at strength 1, and `0.35` on that key lands it at -14.4 m.
[analysis/flight-comparison/wind-minoka/README.md](analysis/flight-comparison/wind-minoka/README.md)
is that measurement, and that same table is why `0.5` is a **stopgap rather than a fit**: no constant
fits the along-line wind at both speeds (0.35 lands the 5 m/s headwind and misses the 10 m/s one by
5 m), a tailwind needs far less than that (the game's disc gains 1.7 m where a path's disc gained
27.7 m at strength 1), and halving strength halves the crosswind push that already matched.
[plans/wind-refit-on-a-path.md](plans/wind-refit-on-a-path.md) is the refit: what to throw, the
fitted two-branch drag curve it produces, where those numbers live, and the gate that says it landed.

**The drag half has a shape, and the shape is what the refit fits.** `TechDisc.WindDragShape` is
`Shipped` or `Fitted`. `Shipped` is a flat 1 of the shipped drag delta - the reference acceleration,
and what every committed wind row was measured at. `Fitted` is
[`src/TechDiscInput.Il2Cpp/WindResponse.cs`](src/TechDiscInput.Il2Cpp/WindResponse.cs): two branches
over the along-line air, 0 at calm, because the half of the game's response a path cannot carry is a
different half on each side of it - lift and climb against a headwind, lift loss and an early drop
with a tailwind. Its default is `Shipped`: the curve carries one measured anchor (the `0.35` at a
5 m/s headwind) and the rest is inferred from strength-1 rows, and the gate the plan sets - the
fitted shape agreeing with the game's flight at Minoka Springs YELLOW 1 **and** the Driving Range,
on both the Explorer and the Captain - has no thrown row scored against it yet. So the curve is
reachable by asking for it and is not what anybody plays on, and `0.5` stays the play default. A row
says which shape flew in its `wind_drag_shape` column, next to `wind_push_fraction`, and
`wind_gated_frames` says how many of its frames were under the metre and applied nothing. The coupled
answer is a different engine: `TechDisc.FlightEngine = TunedBaseGameEngine`, where the game's
aerodynamics own the attitude and lift, drag and moment are all live.

**The third term is the wind's turn of the disc, and it is an attitude rather than a torque.**
`TechDisc.WindLeanFraction` is the pitching moment's wind part, 0 to 1 and **1 by default**: the
game's aerodynamic step scales its moment by the same airspeed squared that scales its drag, and a
spinning disc answers that torque by walking the axis it spins about, which is what a thrower calls
turn and fade - a headwind walks a nose-up disc's axis toward hyzer harder than its angle of attack
already does, and a tailwind walks it the other way. Only the moment's *wind* part is read - the
airspeed minus the disc's own speed - because the turnover the Tech Disc servers already put on the
path is the disc's own moment, and asking for it again turns the disc over twice. `0` is the attitude
a simulated disc held before this existed. The walk is put on the disc's pose and never into its
angular velocity beside the spin, because a lean written into the same vector as a drive's 117 rad/s
of spin sweeps the disc's axis around a cone instead of leaning it. It is not scaled by
`TechDisc.WindStrength`, whose 0.5 stands in for a flight response the velocity terms never get, and
it is held inside 60 deg/s and inside 30 degrees of the attitude the path asked for, with a ceiling
reached said in the handback line. Its magnitude comes from the game's own captured calm-air trails
([analysis/tuned-physics/attitude-trails.md](analysis/tuned-physics/attitude-trails.md)), not from a
throw in a wind, so it is the one wind term with no thrown row against it -
[plans/todo-left-open.md](plans/todo-left-open.md), item 9, is that measurement - and a flight row
says what it was given and what it walked in its `wind_lean_fraction` and `wind_lean_deg` columns.
[`src/TechDiscInput.Il2Cpp/WindLean.cs`](src/TechDiscInput.Il2Cpp/WindLean.cs) is the law.

**A disc flying a path keeps the spin the throw gave it, and takes its lean from the direction the
path's disc faces.** The path drives the disc's position and velocity, but a disc's rotation is not a
position: it is the state the game inherits the frame it takes the disc back, and it is what holds the
disc's axis up. A body written with no spin along its own axis carries no angular momentum, so the
pitching moment `DiscFlightBehaviour.PitchingMoment` pushes every step swings that axis to wherever
the moment points instead of precessing it - which is a disc tumbling through the air and rolling over
as it lands. The turn the path's quaternion samples report between frames is neither the disc's
angular velocity nor its orientation: a drive's samples sit 19 ms apart and its attitude turns over
120 degrees between them, past half a turn, so the reported turn is the aliased short way round about
an axis that moves with the spin phase - the pose comes out right and the disc's axis does not. And a
lean written into the same angular velocity as a spin is not a lean: PhysX turns a body by the vector
it is given, so 3 rad/s of lean beside a drive's 117 rad/s of spin turns the body about an axis tilted
1.5 degrees off the disc's own and sweeps its axis around that cone nineteen times a second, which
wobbles a disc that is flying its line perfectly. `src/TechDiscInput.Il2Cpp/DiscAttitude.cs` is the
rule: the spin comes from the throw - the game's own `launchRPM * 0.10472`, read off the body it just
wrote - bled at the game's own rate and written along the disc's own axis and nothing across it; the
lean is the direction each of the path's attitudes carries as the disc's face, which holds none of the
spin and turns only as the disc leans, asked as its change since the path's own release normal and put
on the disc as its pose, rate-limited. Which way the simulator's disc faces is read off the path's
turns rather than assumed, and the throw's log line says how it was read. `tools\panel-test.cmd`
checks the arithmetic, including that a lean written beside a spin swings the disc's own axis while a
spin alone does not, and that the spin handed back points within a few degrees of the disc's own axis.

**The disc the path is computed for is the disc that flies.** A path is a flight for one disc, and
the game plays it back onto the disc it is throwing, so the request asks for that disc's own
numbers: the mold in the player's hand - its `speed`, `glide` and `turn`, and its mass in
kilograms sent as the endpoint's `weight` in grams, since the endpoint has no field for fade.
A throw whose disc cannot be read falls back to the four numbers the throw itself reported, and
that fallback is checked at the release: if the path on hand was computed for a different disc
than the one leaving, the game's own engine flies it and the log says so. Asking for a Bolt's
path and flying it onto an Explorer is a flight for a disc that is not in the scene. A mold the
endpoint cannot fly at all - a mass outside its 135..180 g range - is not a disagreement, only a
disc nothing can be compared against: that path is flown on the numbers it was asked for, and the
line says which disc those numbers came from. The launch
line and the request line both name the disc the numbers came from, so a flight read back
afterwards says which disc was simulated.


### Which engine flies which disc

Three engines are in this mod, and the panel selects one of them with four radio options that write
one key, `TechDisc.FlightEngine`:

| the radio option | what flies a disc thrown with your **Tech Disc** |
| --- | --- |
| `BaseGameEngine` | the game's own physics engine exactly as installed, nothing moved |
| `TunedBaseGameEngine` | that engine with `TechDisc.TunedFlight`'s fitted numbers on it |
| `TechDiscNoWind` | a Tech Disc path (`TechDisc.SimulatedFlight`) flown in still air |
| `TechDiscWithWind` - last in the panel, and the app's default | that same path with the game's own wind terms put on it |

Under them, the panel's **"Wind off for the selected engine"** box
(`TechDisc.ForceDisableWind`) overrides the selection about the air alone: on, the game's wind
samples answer calm and no wind term goes on a simulated path, whichever option is chosen - which
silences the wind `TechDiscWithWind` asks for. It changes no engine, no putt and no swing of the
game's own controls, and `Debug.NoWind` is the harness's own version of the same calm.

Which engine flies which disc is a rule, stated once in
`src/TechDiscInput.Il2Cpp/FlightRule.cs` and checked without the game by `tools/panel-test.cmd`:

* a disc thrown with your **Tech Disc** flies the engine the selection names;
* a disc thrown with **Disc Golf Masters' own controls** flies the game's engine **unmodified** -
  not tuned, not a path. Both are Tech Disc corrections: the
  tuning is numbers fitted against Tech Disc flights, and a path is a Tech Disc flight.
  Neither has anything to do with a
  swing made with the mouse, so putting one on it is the mistake the launch numbers were already
  made for;
* a **putt** flies the game's engine **unmodified** for the same reason, and because the tuning
  knows drive-shaped throws (40 to 65 mph) and a putt is not one. The game putting is read two
  ways - the throw's own `isPutt`, and the game's putting style being what the player is throwing
  with (`InputHandler.IsPuttingStyleActive`, the crosshair on screen) - and either one is enough;
* a **measurement run** flies the selected engine on every throw of it, however it was thrown -
  that is what a comparison between two engines is made of, and the throws such a run makes are
  made with the game's own controls. The keys that say so are `Debug.TestFlightEngine` and the
  harness (`Debug.ThrowScriptFile`, `Debug.RecordFlight`, `Debug.FixDisc`, `Debug.NoWind`,
  `Debug.WindOverride`, `Debug.AeroProbeFile`, `Debug.AttitudeProbeFile`);
* `TechDisc.AlwaysUseSelectedEngine` - the panel's **"Selected engine for every throw"** box -
  says the same thing on purpose: the selected engine flies every disc, your own swings and putts
  included, even the throws made with the game's own controls;
* `TechDisc.PuttingUsesSelectedEngine` - the panel's **"No in-game putting mode"** box, off by
  default - is the narrower ask of the two: it reaches a Tech Disc throw thrown while the game is
  in putting mode and nothing else. Off, that throw is a game putt - the game takes its speed from
  the distance to the basket, none of the Tech Disc's numbers go on the disc, and the game's engine
  flies it unmodified. On, the throw is thrown as the throw it was reported - its own speed, spin,
  hyzer, nose and launch on the disc, flown by the engine `TechDisc.FlightEngine` names. A putt you
  swing with the game's own controls stays the game's own throw either way, because it is not a
  Tech Disc throw, and neither box puts an engine on a disc the game threw;
* and **the moment the disc comes into contact with anything** - ground, a trunk, a chain, the
  basket, a brush of grass - the borrowed engine is done with it: from that frame the game's
  unmodified aerodynamics fly the rest of the flight. A simulated path is handed back; the tuned
  numbers come off the disc. The game's
  collision callback and the foliage sweep both feed this,
  and each says in the log what the disc met. A contact in the first quarter-second after the
  release is the disc leaving the hand rather than a hit, and a foliage brush in a measurement run
  is not a revert either, because such a run decides what still counts as clean with
  `Debug.MaxFoliageHits`.

The four options replaced three switches - `TechDisc.SimulatedFlight`, `TechDisc.TunedFlight` and
`TechDisc.SimulatedFlightWind`. They are still read, and while `TechDisc.FlightEngine` names
nothing they are what decides the engine, because a harness cfg or a file an older build left was
written to fly something, and reading it as this app's default would change a flight nobody asked
to have changed. The plugin then writes the key and those three switches back to match what it
settled on, so a config says one engine rather than two, and the line under the radios says when an
old switch was what chose it.

Every throw says which engine flew it: the launch line's `flight=` part, and the lines
`game physics:` / `simulated flight:` in `BepInEx/LogOutput.log`. The panel's `disc flight` line
says the same rule from the config, in the plugin's own words - it calls the same
`FlightRule.Decide` the game calls at the release - and startup logs `WHICH ENGINE FLIES A DISC`.

#### The key that changes the engine

One key moves the selection without leaving the hole: `Controls.EngineKey`, **P** by default. One
press takes the selection to the next of the four options, in the order the panel lists them, and
the last wraps back to the first — four presses are back where you started. Each press writes
`TechDisc.FlightEngine` and the three switches the selection replaced, which is the same thing a
radio writes, so a choice made on the tee is kept: the box's `engine` line reads it on its next
redraw, the next throw flies it, the next launch starts on it, and `tools\mod.cmd status` says it.
A disc already in the air keeps the engine it left with, because every engine asks which one it is
at the release.

It is the selection and nothing else: the wind box, the always-on box and the rule about which
discs the engine is put on are untouched by a press.

The name is the input system's own — `P`, `G`, `F7`, `Tab`, `PageUp` — and spaces and hyphens are
ignored, so `left-arrow` reads as `LeftArrow`. A number is not a key name: the digit keys are
`Digit1` to `Digit0` and the numpad's `Numpad0` to `Numpad9`, and a bare `1` is refused rather than
read as some key that happens to have the value 1. Empty names no key, and then the panel's radios
are the only way to choose; the box's line drops its engine half rather than naming a key that does
nothing. A name this build already uses is refused, and the log says what that key does instead:
`F9`, `F10`, `F12`, `Z`, `X`, `Backspace` and the four arrows. **P** is the default because the
shipped game binds nothing to it — its bindings are `W A S D E C Q 1 2 Space Shift Ctrl Alt Enter
Escape Tab PageUp PageDown Home End Comma Period` plus the arrows, and `F` switches the throwing
arm — so a key outside those costs no game control. Startup logs `ENGINE KEY:` with the key and
what one press does, or `ENGINE KEY OFF` with the reason the config's name named nothing, and
`tools\mod.cmd status` says the same three things about the key in the file: that it names nothing,
that its name is refused, or that it is a key other than the default.


#### The key that throws the last throw again

One key throws the last throw again: `Controls.ReplayKey`, **G** by default. A press repeats the
throw the last disc left with — its speed in mph, its spin in rpm, its hyzer, its nose angle, its
release angle, and the arm and hand it was thrown with — and it repeats it however that throw was
made: with the game's own mouse swing, with your Tech Disc, or by a measurement row. What is
repeated is the release the game built, read off the disc as it left, not a config value and not a
throw pulled from your Tech Disc history; a swing the mod wrote nothing onto repeats exactly as a
throw it wrote onto does.

The engine it flies is the one `TechDisc.FlightEngine` holds **at the moment of the press**, not the
engine the original throw flew: every engine asks which one it is at the release. Select one engine,
throw, press `P` to move the selection, press **G**, and the same throw flies the other engine —
which is how one throw is read on two physics engines. A repeated putt is the exception, and it is
the game's rule rather than this key's: putting keeps the game's own engine unless
**"No in-game putting mode"** (`TechDisc.PuttingUsesSelectedEngine`) is ticked.

The release angle is carried as an angle **above the aim** rather than above the horizontal, because
the next lie aims somewhere else and an absolute elevation on that aim would throw the disc into the
ground on a downhill lie or into the sky on an uphill one. Pressed at the lie the throw was made
from, where the aim has not moved, the release vector is reproduced exactly; pressed further down the
fairway, the throw leaves at the same angle above the aim you are holding. What is not repeated is
the disc's wobble: the game derives off-axis torque from the accuracy of the swing, and there is no
swing to repeat.

The name is the input system's own, and is read the same way `Controls.EngineKey` is read. A key the
shipped game binds is refused here, because this press swings a disc and a second action on the same
press would be a throw nobody meant — `Space`, `Shift`, `E`, `F`, `R`, `Tab`, `PageUp`, `Home`, `End`,
`Enter` and the arrows are refused, and the refusal line names the action that key owns. The two key
entries cannot both hold one key. Empty names no key, and the box drops its `repeat` word.
`Debug.EnableDebugControls` is the switch on this key: off, no press repeats anything. Startup logs
`REPEAT KEY:` with the key and what a press does, or `REPEAT KEY OFF` with the reason — an empty
name, a name the game already binds, or the debug switch off — and `tools\mod.cmd status` says the
same about the key in the file.

#### The switch on the debug controls

`Debug.EnableDebugControls` is one box on the panel and one key in the file, and it is on by default.
It governs the keys that exist to measure or drive the game rather than play it: **F9** (tap = the UI
pointer step in UI-driver mode, hold = one scripted throw), **F10** (tap = power-sample logging,
hold = the launch override), **F12** (tap = the UI driver, hold = the game's own debug UI) and the
repeat key. Off reads none of them, which is a play session with the harness silent: nothing swings
a disc that you did not swing.

What it does not switch is deliberate. `Controls.SideStep`, `Controls.AimKeys` and `Controls.EngineKey`
are play controls rather than measuring ones, and each keeps its own switch. And every `Debug.*` key
that is a run's setup rather than a press — `Debug.ThrowScriptFile`, `Debug.RecordFlight`,
`Debug.NoWind`, `Debug.TestFlightEngine` — goes on doing what a measurement file asks for, because a
control switch should not silently disarm a run. Startup logs `DEBUG CONTROLS ON` with the keys it
covers, or `DEBUG CONTROLS OFF` with the reason the switch says none of them are read.

### The engine a session defaults to

`TechDiscWithWind` is the app's default: the last radio in the panel, the engine a session flies
when `TechDisc.FlightEngine` names nothing and no older switch is on, and the engine
`tools\mod.cmd play-normal` writes back. A Tech Disc throw holds at the release while the TechDisc
servers compute its path (up to `TechDisc.FlightWaitSec`, 4 seconds) and then flies that path with
the game's own wind terms on it. With no play token there is no path to fly, so the game's own
engine throws that disc and the log says `no path: no play token`; a play that wants the game's own
aerodynamics with nothing asked of the servers picks the panel's first radio,
`TechDisc.FlightEngine = BaseGameEngine`.

The option that used to be the default, `SimpleTunedBaseGame`, is gone from this build: it put a
gain fitted on the throw's release speed onto the disc and moved nothing else about the flight. A
config that still holds that value is read as no choice, like any value this build offers no engine
under, so the default engine answers and the key is rewritten to it - with a line in the log saying
the value was dropped. `tools\simple-tune\` and `analysis\simple-tune\` keep the rounds and the
fit that law was measured on; nothing in the build reads them.

### Flying the disc on the tuned game engine

Not selected by default, and an unselected engine is again the game's own flight. This is one way to
get a Tech Disc-ish flight, and it asks nothing of the Tech Disc servers: the game's own physics
engine flies the disc - its lift, drag, pitching moment, spin, this hole's wind, its terrain - with
a handful of numbers moved on top of that step. The panel's **"Game engine + fitted numbers"** radio
switches it - `TechDisc.FlightEngine = TunedBaseGameEngine`, which also switches on the
`TechDisc.TunedFlight` switch this selection replaced - `tools\mod.cmd status` says which engine is
selected, and `tools\mod.cmd play-normal` writes the selection back to `TechDiscWithWind`.

It is put on a disc thrown with your Tech Disc, like the path is: a disc thrown with the game's
own controls, and a putt, fly the game's aerodynamics unmodified while the option is selected,
because the fitted numbers are a Tech Disc correction measured on drive-shaped throws. The override box and an
armed measurement run are the exceptions, and a disc comes back to the unmodified numbers the
moment it touches anything - which is *Which engine flies which disc* above.

The numbers come from `analysis\tuned-physics\tuned-flight.cfg`, fitted by the tuner in
`src\TechDiscPhysics` against the flights the measurement harness had already saved: the game's
own recorded throws first, then the Tech Disc flights saved beside them, both with the wind off.
Most of the difference those flights showed was sideways - a disc with turn -2 drifts to your
LEFT in the game and to the RIGHT in a Tech Disc flight - and the tuning puts a turn-and-fade
term into the game's step, which is the one thing its aerodynamics have no place for. It is
measured where the throw happens: on Minoka Springs 1 with the wind off, eighteen throws over a
Captain, an Explorer and a Fuse, the game's first touch came down within **3.99 m** of the Tech
Disc flight's carry and **2.98 m** of its sideways line on the worst of them - the disc still
lands a little short of the server's carry, and the 20 m of sideways disagreement is gone.
[analysis/tuned-physics/acceptance.md](analysis/tuned-physics/acceptance.md) is that table, row
by row. The tuning knows drive-shaped throws - 40 to 65 mph, three molds, hyzer -10 to +10 - so a
putt, a roller or a disc far outside that set is outside what it was fitted to.

**Wind keeps working.** The tuning was fitted in still air precisely so that it is not a wind
correction, and the hole's breeze still pushes a tuned disc. That the two disagree in a breeze is
the thing to play with next: a simulated path has no wind at all, and this engine does.

To put your own tuning in: run `dotnet run --project src\TechDiscPhysics -- fit` (it reads the
saved flights and writes `analysis\tuned-physics\tuned-flight.cfg`, one set of numbers per mold),
then either leave the file there for a game run from this folder, copy it next to the mod's own
files, or name it with `TechDisc.TunedFlightFile`. A file that cannot be read leaves the game's
aerodynamics alone and says so in the log.
[analysis/tuned-physics/README.md](analysis/tuned-physics/README.md) is the
whole of it - the ten numbers, what each does, what the fit was fitted on and what it still gets
wrong.

### The Driving Range: one huge flat field, offered in four winds

A course that is nothing but a field: **3000 m of ground at one height, nothing standing in the way
of a throw**, with its basket **1000 m (3281 ft) out** so a hole is a dozen throws rather than two,
and offered in **four layouts over that one field that differ only in the air over it** —
`No wind (Calm 0.0 m/s)`, `Light wind (Light Breeze 4.0 m/s, 8.9 mph)`,
`Moderate wind (Moderate Breeze 8.0 m/s, 17.9 mph)` and `Strong wind (Strong Breeze
12.0 m/s, 26.8 mph)`. Each card reads its wind in those two words and nothing else — the shipped
layout box holds a word like `Gold`, and the course's name in front of a wind band overflowed it.
It exists because every engine comparison in this repo is read against a
flight with nothing in it but the disc and the air — on a real hole the fairway tilts, the wind
gusts and swings, and a drive that clips a tree is thrown away as a hit rather than measured. The
calm layout is that field, and it is what every flight record here was thrown in; the three winds
are the same ground to throw into, where a wind can be measured and the ground cannot be blamed for
any of it. On by default, which only offers the cards: nothing about a hole you play moves until one
of them is picked, and `TechDisc.DrivingRangeCourse` off puts the course lists back to what the game
ships.

The panel's **Offer the Driving Range course** box (`TechDisc.DrivingRangeCourse`) adds the course and
its four layouts to the game's course lists — the offline mode's list included, where each layout is a
row of its own — and touches nothing else: play a layout and the hole is the field with that layout's
air, play any other course and the game is as installed. The panel's **"Loaded hole becomes that
field"** box (`Debug.DrivingRangeOnHole`) is the
measurement run's version of the same field, put onto whichever hole is loaded, because the solo
front end is the game's own and a mod can ask it for a card but not insist; it flattens somebody's
hole, so `tools\mod.cmd play-normal` writes it off. `TechDisc.DrivingRangeBaseLayout` names which layout lends the range
its scene and its hole — this build ships three course scenes and no new scene can be added to a
shipped IL2CPP build, so the field is always put over a hole the game can load; empty prefers
`Canon_Park`, and a name matching nothing is said in the log with the card not added. `TechDisc.DrivingRangeLayout`
names which layout the air over a field comes from **where the round names none** — a
`Debug.DrivingRangeOnHole` run, which never presses a card — and it never overwrites a layout you
picked in the menu: empty is the calm field, `light`, `moderate` and `strong` name the three winds,
and a word naming none of them is said in the log with the calm field flown. What the
loaded scene actually holds — each root object's layer, its renderer and collider counts, its
distance from the tee, its components — is `Debug.RangeWorldProbe`, off by default: the field clears
a course down to an empty flat play area, and that clearing rule is written against what a course
really contains rather than against a guess about its layers.

Which course a round is playing, and which layout of it, is read from the game rather than assumed —
the round's own layout, the layout or solo course the round was built from, the course screen that
loaded the hole, and the round's own weather, which is one of this course's own four records only
when the round came from its cards. Any one of them naming the range makes the loaded hole the field,
and the layout named there decides how much air moves over it; a hole
whose round names another course is left exactly as the game loaded it, with what each of those
answered written in the log. `driving range: field built in scene …` is the line that says the tee you
are standing on is the field; it ends with the layout and the air it carries and where that reading
came from. Pressing **Driving Range** in the menu's COURSES grid is not yet a way to fly it: that grid
was measured to draw the five courses its own prefab carries, with the range in every course list
including the menu's own, and none of the four seams that could put a card on it answered —
[plans/driving-range-course.md](plans/driving-range-course.md), "The course picker's card". Until that
is settled, the wind layouts are flown with **"Loaded hole becomes that field"** and
`TechDisc.DrivingRangeLayout` naming the air, which is the path the startup line and the field line
report.

What the field does to the game, and why each piece is there, is
[plans/driving-range-course.md](plans/driving-range-course.md). The short version: the course's
terrain is off as ground, as foliage and as paint — its collider off, its foliage drawing off and
the `Terrain` **component** that draws the hillside off, because a plane laid over a terrain still
shows the terrain through it — and a plane takes its place, with the game's **three** reads of the
ground (`Terrain.SampleHeight`, `TerrainData.GetInterpolatedHeight`, `SurfaceMapper.GetMainTexture`
and its layer mix) all answering that one plane, so a landing does not depend on which read
happened to fire. Everything within `DrivingRange.ClearRadiusM` of the tee-to-basket line that draws
a mesh or blocks a disc is switched off **by what it is, not by its layer**: a course's swingset,
river, rocks and park furniture are on `Default`, the same layer the player and the disc are on, so
a layer list cannot clear them without clearing the thrower; what stays is the plane, the player,
the disc, the basket and its chains, the tee pad and the game's own interface. The basket is put
`DrivingRange.TargetDistanceM` — 1000 m, 3281 ft — out along the line the borrowed hole throws at,
so a hole on the range is a dozen throws rather than two and the distance on the screen is the
distance to that basket; nothing is out of bounds; and each layout's wind is the **course's own
weather** — its own `CourseCondition`, from `Calm 0.0 m/s` to `Strong Breeze 12.0 m/s`, put into the
weather manager the aerodynamics sample every step — so the wind on the screen, the round's weather
line and a flight record's wind column all say the air that layout carries, the game's own gust and
swing run on it, and `Debug.NoWind` and `Debug.WindOverride` stay the switches they are: a test that
wants a wind that repeats names one, and that wind outranks the layout's. Recorded flights say which ground
they were thrown over: the telemetry CSV gained `range` and `range_field_y`, and the flight line
says `ground: the driving range's flat field at y …`.

### The understable disc pack

The panel's **“Understable disc pack”** box (`TechDisc.UnderstableDiscPack`, off by default)
adds fourteen understable molds to the round's bag once a round is loaded, beside the discs the
round dealt: Latitude 64 Bolt 13/6/-2/3, Diamond 8/6/-3/1 and Keystone 2/5/-1/1; Westside
Underworld 7/6/-3/1, Seer 7/5/-2/1, Queen 14/5/-3/2 and Swan 1 Reborn 3/3/-2/0; Discraft Nuke
SS 13/5/-3/3, Scorch 11/6/-2/2, Fierce 3/4/-2/0, Comet 4/5/-2/1, Meteor 5/5/-3/1, Buzzz SS
5/4/-2/1 and APX 2/2/-1/1. The game's own disc swap reaches them like any disc of the bag, and
the game's selector prints each disc's mold name and its speed/glide/turn/fade — that is the
labelling the pack carries, because no artwork is shipped or fetched; each disc carries its own
colourway so the fourteen are tellable apart in the hand. Off, the bag holds only the discs the
round dealt, and nothing is built. The startup line in `BepInEx\LogOutput.log` names every disc
with its numbers, and the line that feeds the bag says how many went in. The flight of a pack
disc is the path the Tech Disc servers compute for a disc with those same numbers - the request
carries the mold's own speed/glide/turn/weight - and the game's physics engine keeps the throw,
the grounding, the lie and the scoring, taking the disc back at the first touch of real ground;
no other disc's flight path is played onto one. On the game's own physics engine with no path
asked - `TechDisc.FlightEngine = TunedBaseGameEngine` with `TechDisc.TunedFlightFile =
tuned-flight-all-discs.cfg` - the pack flies the roster's trained sections of its own, each fitted
on six saved TechDisc flights of that mold, measured within a few metres of the TechDisc flight for
its numbers (a mean of 0.6-1.7 m of carry, worst 5.08 m on one 70 mph putter release); without
those sections the class tables left the pack a mean ~26 m off. `plans/understable-disc-pack.md`
is the design and the measurement.

## Take it out

**Add and remove programs** → "Tech Disc mod for Disc Golf Masters" → Uninstall. It removes
exactly what the setup program added: the mod's folder, and the loader and the config it wrote
into the game folder. Close the game first — a running game holds `winhttp.dll`, so the uninstall
says "close the game" and removes nothing rather than take half of it out and leave the rest.
The game's own files are never modified, so afterwards the game is as Steam installed it and
online modes work again.

The panel's **Uninstall** button and `TechDiscMod\tools\mod.cmd uninstall` take the same two
files out without removing the mod's own folder. When a file will not delete — the game still up,
Steam still verifying its files — the uninstall reports it, exits saying the job is not finished,
and leaves the game folder's `doorstop_config.ini` beside the loader that stayed: that file is
what says the loader came from this mod, so the next Uninstall names it and takes it out. Until
it does, the panel and `tools\mod.cmd status` say **NOT FULLY UNINSTALLED** rather than calling
the game folder clean.

A mod that needs no loader of its own can be loaded through this one: BepInEx loads every plugin
dll in the mod folder's `BepInEx\plugins`, subfolders included. Course Studio does that on
purpose — when this mod put the loader in the game first, its setup installs
`CustomCourseLoader` into this mod's plugin folder, with its courses and imported maps beside
it, and both load at the same launch. Uninstalling then takes out only the files this setup
wrote: the plugin dll, the loader's core, the panel, the game folder's two files. The mod's
folder and that mod's plugin, courses and maps stay, because they are not this setup's, and the
uninstall says so. Nothing loads that plugin after the game folder's two files go — its own setup
gives it a loader of its own — and deleting the mod's folder by hand takes it out with everything
else in it.

## If something looks wrong

| you see | what it means |
|---|---|
| no green `TECH DISC` box on the left | the mod is not loaded; the panel says "NOT INSTALLED" |
| panel says `NOT FULLY UNINSTALLED` | the loader is still in the game folder and its config is gone — an Uninstall that could not delete it, almost always a game still running. Close the game and press Uninstall again: it takes that file out |
| box says `not armed — …` | a throw arrived and was not put on a disc, with the reason |
| box's `engine` line says one engine and a disc flew another | that line is the app's selection; a disc thrown with the game's own controls and every putt fly the game's engine untouched, and a disc that touches something hands a borrowed engine back mid-flight — the throw's line in the log names the engine that disc flew |
| arrow keys turn nothing | a menu, a transition screen or the action wheel has the screen, as they do the mouse's aim; or the aim already sits at the limit this tee pad allows |
| the disc fades the other way from your throw | check the box's `arm` word: a forehand throw only moves your stance if the stance you are in has a forehand version, and `TechDisc.AutoSwitchArm` off leaves the switch to `F` |
| amber line on the box: `lefty throw …` / `righty throw …` | your throw's hand and the game's Lefty mode are different hands, so the disc flies the game's way; set Lefty mode on the game's settings screen — the mod will not do it for you |
| game starts with the modification dialog | normal; press Enter |
| the log fills with `System.MissingMethodException: Method not found: 'UnityEngine.Vector3 UnityEngine.Rigidbody.get_velocity()'` (or `LODGroup.SetLODs`, `Font.CreateDynamicFontFromOSFont`) every physics step, and a throw's `launch:` line prints while its `throw landed:` line never does | not this mod: that is another plugin in the same `BepInEx\plugins` folder calling a Unity method this game build no longer has. The line under the exception names the plugin's own code, and this mod reads the disc's speed through `Rigidbody.linearVelocity`, which that build does have. Measured 2026-12-11 with Course Studio 0.5.118 loaded: its patch runs at the START of the game's `DiscBehaviour.FixedUpdate`, its `body.velocity` call throws out of that patch every step, and the game's own throw bookkeeping never runs - the disc comes to rest on the fairway and the hole never takes the next lie, on a shipped course as much as on an imported one. With that plugin's dll set aside the same swing lands and the hole moves on. `plans\course-studio-coexistence.md` is the whole measurement |
| panel shows a key with an expiry in the past | paste a new Play token |
| the disc flies nothing like your throw | check the box's numbers — they are what your Tech Disc recorded — and the throw's line in `BepInEx\LogOutput.log`, which says what the disc was actually given; the nose angle's sign is `TechDisc.InvertNose`, on by default and no longer a box on the panel, because the Tech Disc gives nose-up as positive while the game's nose field tilts the nose DOWN for a positive value |
| the disc flies short and even, and the panel's line under the radios says a Tech Disc path is selected | that path is simulated in **still air** - the request carries no wind - and down to a flat plane rather than this hole's terrain, so the game takes the disc back at the real ground. Choose **"Game engine as installed"** for the hole's own physics, or **"TechDisc path, with wind"** for a wind on the disc |
| the disc flies nothing like your Tech Disc throw, and the box's and the panel's engine line reads `engine  game physics, tuned` | that engine is the game's own physics with fitted numbers, not the server's flight: it is closer, not identical, and it knows drive-shaped throws. Choose **"Game engine as installed"** for the game as installed |
| the disc flies as though the hole has no breeze | the panel's **"Wind off for the selected engine"** box is ticked (`TechDisc.ForceDisableWind`): the game's wind samples answer calm for whichever engine is selected, and the option that asks for a wind is left without one. `Debug.NoWind` is the harness's own version of the same calm |
| a throw carries further or shorter than the last session's, with nothing else changed | which engine is selected - the game's own flight, its flight with fitted numbers, or a path the TechDisc servers computed - and the throw's `FLIGHT` line in `BepInEx\LogOutput.log`, which names the engine and the numbers it flew. **"Game engine as installed"** flies the speed the game gave the disc |
| the ground under you is a flat green plane, and the log says `driving range: field built in scene …` | the Driving Range is what is loaded - `TechDisc.DrivingRangeCourse` playing one of its four layout cards, or `Debug.DrivingRangeOnHole` putting the field on whichever hole is loaded. That plane is the ground the tunes are measured on, and the line ends with the layout and its air - `the air over the field is Moderate Breeze 8.0 m/s of layout Moderate wind, from …`; leave the hole and its own terrain comes back |
| a wind layout was picked and the screen still says no wind | the harness is answering the wind samples, not the hole: `Debug.NoWind` or `TechDisc.ForceDisableWind` answers calm in front of `GetWindAtPos`, and the field's build line says so - `Debug.NoWind or TechDisc.ForceDisableWind is on, so the wind samples are answered calm by the harness rather than by this hole's weather`. A layout's wind is the hole's weather and those two switches outrank it, which is what makes a wind testable on any engine |
| the Driving Range is in the log's card lines but no Driving Range card is on the COURSES grid | measured, and open: that grid draws the courses its own prefab carries, and a course added to the game's layout lists, the offline list and the menu's master course list is not drawn on it. `Debug.DrivingRangeOnHole` with `TechDisc.DrivingRangeLayout` flies the same field with the same air without a card, and `plans\driving-range-course.md` says which seams were tried |
| the Driving Range card was picked and the hole still looks like the course it borrowed | the log says why: `a hole is loaded in scene … but the round does not say it is the range - …` writes out what each place the game says its course answered. The field is put on a hole only when one of those readings names this course, and `Debug.DrivingRangeOnHole` is the switch that puts it on whichever hole is loaded without the card |

**Open log file** in the panel's "Where it is" group opens the mod's own log, which says what
loaded, what it patched and what each throw did.

## For whoever builds it

The repository holds the plugin, the panel, the command-line scripts and the setup program's
script. One build target: the shipped IL2CPP build.

```bat
tools\build-installer.cmd      :: stages the plugin, BepInEx and the panel, compiles the setup
                                 :: program into installer\TechDiscMod-Setup-<version>.exe,
                                 :: e.g. TechDiscMod-Setup-0.1.16+ca6fca8a.exe (see "The version" below)
tools\mod-version.cmd          :: the version string on its own; -show for its parts,
                                 :: -selftest to check how it is worked out
tools\build-deploy-il2cpp.ps1  :: just the plugin and its deploy folder
tools\mod-gui.cmd              :: the panel from a repo checkout
tools\mod.cmd status           :: what is where, and what the next launch does
tools\panel-test.cmd           :: the plugin's own rules, checked without the game: which engine flies
                                 :: which throw, the launch mapping and every refusal in it, the sign
                                 :: switches, the repeat key's record, the Driving Range's readings, and
                                 :: how wide each line the on-screen box draws is
tools\uninstall-test.cmd       :: the install/uninstall checks on scratch folders: no game, no network
tools\mod-gui.cmd --selftest   :: the panel's own checks: no game, no network
tools\techdisc-reader-test.sh  :: the TechDisc reads and the token rules: no game, and the last check
                                 :: asks the live API what it answers without a key
dotnet run --project src\TechDiscPhysics -- fit
                                 :: fits the tuned flight engine on the flights the measurement harness
                                 :: saved, and writes analysis\tuned-physics\tuned-flight.cfg; no game, no network
dotnet test tests\TechDiscPhysics.Tests
                                 :: the tuner's own checks: the game's step as arithmetic, the saved
                                 :: flights read back, and what the fit is allowed to move
```

**The version** is one string, and nothing types it by hand. `tools\mod-version.psm1` (run it with
`tools\mod-version.cmd`) reads the release tag the last release was cut at - the newest tag the
commit being built can reach, `v0.1.43` at the time of writing, where the first release was
`v0.1.0` - adds the commits since it to the last number, and puts the first 8 characters of the
newest commit on the end: `0.1.16+ca6fca8a`. The plugin build stamps it, so the version the game logs at startup
(`TechDiscInput v0.1.16+ca6fca8a awake`) is that string; `tools\build-installer.cmd` names the
setup program for the same string and refuses to compile a setup program whose version is not the
plugin's; and `tools\mod.cmd status` reads the version out of the plugin dll the game loads. A tag
cut at a new release continues the count from the number that release is named for, so the last
number only ever goes up. A build made with edits that are not committed says so with `-dirty`.

| document | what it answers |
|---|---|
| **[plans/techdisc-implementation.md](plans/techdisc-implementation.md)** | how the mod reaches the throw code, the classes and config keys behind each behaviour, the launch-angle arithmetic, what the on-screen box draws and how each of those was measured, the file-by-file layout, and how the plugin and the installer are built |
| [plans/techdisc-api-v2.md](plans/techdisc-api-v2.md) | the TechDisc V2 API as published: the release numbers, the server-time rules that say a throw is new, rate limits, where the play token is kept |
| [plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md) | everything about modding this game, and the proof a mod can reach the throw code |
| [plans/game-physics-vs-techdisc.md](plans/game-physics-vs-techdisc.md) | the game's flight physics read out of the decompiled game: why a disc can fly shorter in game than the TechDisc simulation says, what the two sides do not share, and what it would take to have the game fly a simulated path |
| [plans/driving-range-course.md](plans/driving-range-course.md) | the Driving Range: the course of one huge flat field that the tunes are measured on, offered in four layouts over that field that differ only in the wind, how a course and its layouts are added to a shipped IL2CPP build at runtime, which scene it borrows, the three ground reads it answers, what is cleared off the field, which layout a round is played at and how that is read, and what a run has to check in the game |
| [plans/wind-refit-on-a-path.md](plans/wind-refit-on-a-path.md) | why the wind on a simulated path is currently halved rather than fitted, what the Minoka rows say each direction needs, and the measurement, the fitted curve and the gate that would replace the half |
| [analysis/flight-comparison/README.md](analysis/flight-comparison/README.md) | the same releases flown on both engines and measured: the throw matrix, the wind off, 80-plus telemetry columns per throw, and `flight-comparison-report.md` saying how far the two engines disagree and how far a repeat throw repeats |
| [analysis/tuned-physics/README.md](analysis/tuned-physics/README.md) | the tuned flight engine's other half: the ten numbers it puts on the game's aerodynamics, how they were fitted against the saved Tech Disc flights with the wind off, what that leaves wrong, and how to re-fit |
| [analysis/tuned-physics/acceptance.md](analysis/tuned-physics/acceptance.md) | the same option measured in the shipped game: eighteen throws, three discs, wind off, the game's first touch against the server's flight read at that throw's own touch height, and the metres per row |
| [plans/handoff-next-session.md](plans/handoff-next-session.md) | established facts and measured numbers a next session should not re-derive |

Studied against the shipped EA build: Steam app **2819400** (Spin Off Games / Bonus Stage
Publishing), version 0.4.0, buildNumber 4744, Unity 6000.3.27f1, IL2CPP. Building needs the
.NET SDK and, for the setup program, [Inno Setup 6](https://jrsoftware.org/); a folder without
`GameAssembly.dll` is not this build and is refused by the installer, the panel and the scripts
alike.
