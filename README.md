# Disc Golf Masters — Tech Disc input mod

Feasibility study and plan for feeding a **Tech Disc** (a thrown disc-shaped
controller) into **Disc Golf Masters** on Steam as the input to a throw.

* Task started: 2026-11-24
* Game: Disc Golf Masters, Steam app **2819400** (Spin Off Games / Bonus Stage Publishing)
* Local build studied: **Disc Golf Masters Demo**, Steam app **4196270**, build **22567959**,
  installed at `G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo`

Everything about modding this game, and the proof that a mod can reach the throw
code, is in **[plans/techdisc-input-feasibility.md](plans/techdisc-input-feasibility.md)**.

## Layout

| Path | What it is |
|---|---|
| `plans/techdisc-input-feasibility.md` | The findings: Steam/store evidence, engine + scripting backend, the throw input pipeline, three mod routes, risks, staged plan |
| `src/TechDiscInput/` | BepInEx plugin (proof-of-concept): logs the game's throw input and each throw's launch state, can fire a scripted throw, and can override spin / nose angle / wobble / speed |
| `tools/install-mod.ps1`, `tools/uninstall-mod.ps1`, `tools/build-deploy.ps1` | Install / remove / rebuild the mod against a game install |
| `_sandbox/` | Local scratch: a copy of the demo + the BepInEx deploy folder (not in git) |

## Build and run the proof-of-concept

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
