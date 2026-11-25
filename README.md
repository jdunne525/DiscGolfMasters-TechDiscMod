# Disc Golf Masters — Tech Disc input mod

Feasibility study and plan for feeding a **Tech Disc** (a thrown disc-shaped
controller) into **Disc Golf Masters** on Steam as the input to a throw.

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
| `src/TechDiscInput.Il2Cpp/` | The plugin for the **shipped** game: BepInEx 6 / IL2CPP, Harmony patches, injected MonoBehaviour frame loop, UI driver that presses the game's own menu buttons, scripted throw, launch override, and `TechDiscLink` — the API poller that puts a throw's numbers on the override |
| `src/TechDiscReader/` | The same API at the command line: server time, discs, latest throw, a throw by id, and the documented new-throw wait loop. It compiles the plugin's `MiniJson.cs`, `ServerClock.cs`, `TechDiscTokenStore.cs` and `TechDiscPayload.cs`, so what it tests is what the game runs |
| `src/TechDiscInput/` | The plugin for the **Mono demo**: same idea, BepInEx 5, reflection into the game's `Managed/*.dll` |
| `tools/gen-proxies.ps1` | Generate Il2CppInterop proxy assemblies from an IL2CPP install (compile-time types) |
| `tools/build-deploy-il2cpp.ps1` | Fetch + stage the BepInEx 6 Unity.IL2CPP deploy folder, build and stage the IL2CPP plugin |
| `tools/build-deploy.ps1`, `tools/install-mod.ps1`, `tools/uninstall-mod.ps1` | Same for the Mono demo; `install-mod.ps1` picks BepInEx 5 or 6 by looking for `GameAssembly.dll` |
| `tools/techdisc-token.ps1` | Where the play token lives, when it expires, and how to change it (the token is never printed) |
| `tools/techdisc-stub.py`, `tools/techdisc-reader-test.sh` | A local stand-in for the API's contract, and the checks that run the reader against it — the cursor rules, the low-speed rule, the skew rule |
| `_sandbox/` | Local scratch: copies of the installs + the deploy folders and logs (not in git) |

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
| Ctrl+F12 | the TechDisc link on/off (nothing is requested while it is off) | the same: Ctrl decides what an F12 release does, however long the press |

The EA build shows a "game modification identified" dialog on launch; Enter
dismisses it and only online play is lost. Launch parameters are edited in the
config file and picked up on the next start (interop assemblies are cached, so a
restart is ~20 s). Close the game before rebuilding — the loader holds the dll.

`tools/drive-to-hole.sh` is the scripted end-to-end run: launch, walk
`SOLO → CANON PARK → PLAY` with the UI driver, throw, and print the launch line.

## Read a throw from Tech Disc

`TechDisc.Enabled` (off by default) makes the plugin read this account's throws from
`https://api.techdisc.com` and put their `speedMph`, `spinRpm`, `hyzerAngle`, `noseAngle`
and `launchAngle` on the launch override; `ApplyThrowToLaunch` is what lets it write.
What the API gives, and how a throw is known to be new, is
[plans/techdisc-api-v2.md](plans/techdisc-api-v2.md).

The **play token is not in the plugin and not in the mod's config file**. It sits with the
game's own data, and rotating it is overwriting that file — no rebuild, no restart, the
running plugin notices the change within about a second:

```powershell
tools\techdisc-token.ps1                       # where it is, and when the current one dies
tools\techdisc-token.ps1 -Token "<token>"      # store a new one (or -FromClipboard, -FromStdin)
tools\techdisc-token.ps1 -Clear                # forget it
# %LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters\TechDiscInput\play-token.txt
```

The command-line reader is the same code without the game, and is how the API is checked
before a session:

```powershell
dotnet run --project src\TechDiscReader -- time      # the server clock, and the drift line
dotnet run --project src\TechDiscReader -- discs     # this account's disc presets
dotnet run --project src\TechDiscReader -- latest    # the newest eligible throw (204 = none)
dotnet run --project src\TechDiscReader -- throw <id>  # an older throw: the API lists none,
                                                       # so an id is the only other address
dotnet run --project src\TechDiscReader -- watch     # the documented new-throw loop
bash tools/techdisc-reader-test.sh                   # the contract checks, against a local stub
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
