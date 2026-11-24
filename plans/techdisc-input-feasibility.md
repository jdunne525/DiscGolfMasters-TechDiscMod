# Disc Golf Masters × Tech Disc input mod — feasibility

Study date: 2026-11-24. Steam app **2819400** (*Disc Golf Masters*, Spin Off Games,
published by Bonus Stage, Early Access 2026-06-23, Windows only).
Local build studied: **Disc Golf Masters Demo**, Steam app **4196270**, depot **4196271**,
build id **22567959**, 3.165 GB, installed 2026-04-08 at
`G:\Games\steam_joe\steamapps\common\Disc Golf Masters Demo`.

**Verdict: feasible, and the modding surface is unusually good.** The game is Unity
with the **Mono** scripting backend, unobfuscated C# (`Assembly-CSharp.dll`), no
anti-cheat, and its throw pipeline is driven through **public static UnityEvents**
that a mod can both read and raise. BepInEx + Harmony were run against a copy of
this install and injected successfully. The two real constraints are (1) the game
only starts when launched from a logged-in Steam client, and (2) the installed demo
is a **delisted, April-2026 build**, so the hooks must be re-checked against the
live Early Access build before anything is published.

---

## 1. Does the game say anything about modding? No.

Evidence gathered from Steam and the developer:

| Source | Result |
|---|---|
| Store page (`store.steampowered.com/app/2819400`) | No mention of modding, mod support, Workshop, SDK, or tools. Full text searched for `mod`/`modding`/`workshop`/`UGC`/`custom` — only hits were "customization", "Character Customization". |
| Store categories | `Single-player, Multi-player, PvP, Online PvP, Gamepad Recommended, DualShock Controller Support, DualSense Controller Support, Partial Controller Support, Family Sharing`. **No "Steam Workshop"**, **no "Steam Cloud"**. |
| `https://steamcommunity.com/app/2819400/workshop/` | Redirects to the generic Workshop home → the app has **no Workshop**. |
| Steam news (`ISteamNews/GetNewsForApp`, 24 posts, all patch notes and announcements) | No modding/SDK/toolkit/UGC mention. Roadmap items are courses, discs, pro players, turn-based online lobbies, cosmetics. |
| Steam community hub | Screenshots / discussions / guides / news only, no Workshop section. The closest community ask is a discussion thread titled **"Course editor with community sharing"** (a feature request, not an official tool). Also a thread **"Controller ?"** — controller support is a live topic. |
| Developer site `discgolfmastersgame.com` | No modding mention. Feedback channels: Discord `discord.gg/hSYnFBFfQv` (site) / `discord.gg/9JbxeSW5pf` (Steam news), X `@DiscGolfGame`, `team@bonusstage.co`. |
| ModDB / SteamDB | Both have auto-generated pages for the title (a "mods" page URL exists) but neither is reachable without a browser challenge (Cloudflare), so **unverified**; nothing suggests any published mod. |

So: **no official modding story at all.** Everything below is unofficial modding,
which is possible because of how the game is built.

Two practical consequences: (a) there is no in-game key rebinding either — the
settings are only lefty mode, feet/meters, aim assist, volumes, resolution and
quality (`Dgm.SettingsManager`, PlayerPrefs) — so input changes must come from a
mod or from an external virtual device; (b) if this ever wants to be shared, ask
the devs in Discord first, and keep it out of online/ranked play.

## 2. What the installed demo actually is

Read from the install directory (not the store page):

```
Disc Golf Masters.exe            667 KB   thin Unity launcher
UnityPlayer.dll                  6000.3.11.3145967  → Unity 6000.3.11f1
MonoBleedingEdge/                → Mono scripting backend (NOT IL2CPP)
Disc Golf Masters_Data/Managed/  → readable C# assemblies, incl. Assembly-CSharp.dll (1.2 MB)
WindowsPlayer_player_Master_mono_x64.pdb, UnityPlayer_..._mono_x64.pdb
Disc Golf Masters_Data/app.info  → "Spinoff Games" / "Disc Golf Masters"
Disc Golf Masters_Data/Plugins/x86_64/steam_api64.dll, lib_burst_generated.dll
```

* **Unity 6000.3.11f1**, Windows x64, D3D12, burst, HDRP? no — **URP**.
* **Mono backend**: `MonoBleedingEdge/` + `Managed/*.dll`. No `GameAssembly.dll`, so
  no IL2CPP. This is the best case: the game's C# is **decompilable and patchable**.
* Code is **not obfuscated** — clean namespaces (`Dgm`, `Dgm.Gameplay.Multiplayer`,
  `Dgm.Modules.Services.*`).
* Assemblies that matter: `Assembly-CSharp.dll` (all gameplay), `Dgm.Characters.dll`,
  `Unity.InputSystem.dll` (+ `.ForUI`), `Unity.Netcode.Runtime.dll` +
  `Unity.Networking.Transport`, `com.rlabrecque.steamworks.net.dll`,
  Unity Services (`Authentication`, `Leaderboards`, `CloudSave`, `Analytics`),
  `Unity.Cinemachine`, Addressables, `Newtonsoft.Json`, DOTween.
* The only Addressables bundle of scripts (`..._monoscripts_...bundle`) is 1.7 KB —
  no hidden/hot-updated code. All logic is in `Managed/`.
* **No anti-cheat**: no EAC/ACE dll anywhere in the install. The only "anti cheat"
  string is a `bool enableAntiCheat = true` field in a boilerplate
  `ServerNetworkSettings` ScriptableObject (alongside a literal `adminPassword = "admin123"`),
  i.e. scaffolding, not an anti-cheat integration.
* Save/config location: `%LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters` (PlayerPrefs,
  Unity Services caches). Nothing input-related in there.

## 3. The throw input pipeline (what the mod has to speak)

Decompiled with `ilspycmd` from `Managed/Assembly-CSharp.dll`.

### 3.1 Input System layer

Gameplay actions live in a serialized `InputActionAsset` inside
`Disc Golf Masters_Data/resources.assets` (the action names are there; the binding
paths also turn up in `globalgamemanagers.assets`, `sharedassets3.assets` and the
level files of this install). Extracted from that asset, the gameplay map is:

| Action | Gamepad | Keyboard / mouse |
|---|---|---|
| `PowerUp` | `rightStick` | (mouse route: `MousePower`) |
| `DiscAngle`, `RightStickInput` | `rightStick` | — |
| `Look` (with `StickDeadzone`) | `leftStick` | — |
| `MouseLook` | `rightStickPress` | left/middle button + `delta` |
| `MousePower`, `MouseRightButton` | — | right button + `position` (drag = the throw) |
| `RightTrigger` / `LeftTrigger` | right / left trigger | `rightCtrl` / `leftCtrl` |
| `StartRunup` | right shoulder | `shift` |
| `ToggleInputStyle` (putt/drive/style) | `buttonNorth` | `E` |
| `ForhandToggle` (sic) | `buttonWest` | `F` |
| `ChangeDisc` / `ChangeDiscCategory` | dpad L/R, dpad U/D | `A`/`D`, `W`/`S` |
| `Rethrow` / `MoveToLie` | `buttonEast` / `buttonSouth` | `Space` / — |
| `OverviewCamera` | left shoulder | `C` |
| `Replay` | left stick press | `R` |
| `PauseMenu` | `start` | `escape` |
| `ToggleDebugInputLines` | right stick press | — |
| `DebugJumpToNextHole` | — | `N`, `H` |

Two things to note for Stage 1: `rightStick` feeds both `PowerUp` and `DiscAngle`,
so the throwing stick doubles as the hyzer/angle control; and the asset still
contains **debug actions** (`ToggleDebugInputLines`, `DebugJumpToNextHole`) in the
shipped demo, which will make testing the mod much easier — on-hole jumps and an
overlay of the input lines the game sees.

`Dgm.InputHandler` (MonoBehaviour) receives the action callbacks
(`OnPowerUp`, `OnDiscAngle`, `LeftStickInput`, `RightStickInput`, `MousePower`,
`MouseLook`, `OnLeftTrigger`, `OnRightTrigger`, `ToggleInputStyle`, `OnResetDisc`,
`OnSwapToNextDisc`, …) and republishes them on **public static UnityEvents**
(`Dgm/InputHandler.cs`). The generated C# class `InputActions_DGM` compiled into
the DLL holds only the **UI** map — the gameplay map above exists only as the
serialized asset, so a mod targets the callbacks and the events, not the asset.

```csharp
public static UnityEvent<Vector2> onPowerInputChanged;          // the throw stick/drag stream
public static UnityEvent<Vector2> onHyzerAngleInputChanged;     // hyzer/angle stream
public static UnityEvent<Vector2> onLeftStickInputChanged;      // aiming / look
public static UnityEvent<Vector2> onRightStickInputChanged;
public static UnityEvent<bool>    onLeftTriggerChanged;         // run-up (swapped in lefty mode)
public static UnityEvent<bool>    onRightTriggerChanged;
public static UnityEvent<bool>    onLoadRunupPressed;
public static UnityEvent<InputStyle> onToggleInputStyle;
public static UnityEvent<InputStyle,InputStyle,bool> onInputStyleChanged;
public static UnityEvent<int>     onSwapToNextDisc;
public static UnityEvent<int>     onSwapToNextDiscCategory;
public static UnityEvent          onMoveToLieInputTriggered;
public static UnityEvent          onResetThrowInputPressed;
public static UnityEvent          onToggleOverviewCamera;
public static UnityEvent          onResetThrowInputCanceled;
public static UnityEvent          onStartButtonPressed;
public static UnityEvent          onToggleThrowVariantPressed;
public static UnityEvent<bool>    onToggleActionWheel;
public static UnityEvent<bool>    onToggleShowDebugInputLines;
public static UnityEvent<bool>    onSpectateNextCamera;
public static UnityEvent<bool>    onLeftStickPressed;
public static UnityEvent          onDebugJumpToNextHoleTriggered;
public static bool                InputDisabled;
public static InputStyle CurrentInputStyle;   // 11 styles: standstill/runup backhand &
                                              // forehand, 3 putts, 3 sidesteps
```

`InputHandler.IsNormalPlayerInputDisabled()` gates the *Input-System callbacks*
(menus, action wheel, transitions, `InputDisabled` flag) — it does **not** gate the
static events. That is exactly the seam a mod wants: raise the event and the game
consumes it as if a stick moved.

### 3.2 The throwing motion (`Dgm.PlayerInput`, 1655 lines)

`PlayerInput.OnPowerInputChanged(Vector2 input)` is the heart of it. It keeps a
rolling history of samples — `InputValue { input, delta, inputMagnitude, timeStamp,
hyzerAngle }`, inserted newest-first and pruned to the last **0.2 s**:

* `RefreshIsDoingThrowingMotion()` looks for the **deepest** sample where the stick
  went past `-0.1` in Y with `|x|` below a lateral tolerance, marks it
  `firstThrowInput`, then requires **>3 newer samples with Y > 0.1** or one with
  magnitude ≥ 1 to call the motion complete (`hasCompletedThrowInput`).
* Power: `power = powerAtMinimumThreshold + (1 - powerAtMinimumThreshold) * magnitude`,
  with `PlayerThrow.powerAtMinimumThreshold` default 0.5.
* Accuracy: `GetInputLineDeviationPercentage()` measures how far the pull→flick
  path bent off the straight line through the pull point, scaled by current power.
  That becomes `ThrowPenalty.lineAimdeviationPercentage`, which decides
  `PerfectThrow` (<0.25) / `DecentThrow` (<0.75) / `ShankedThrow`, adds a sideways
  angle penalty (8°, 5° on putts) and off-axis torque (wobble).
* Hyzer: from the stick **angle**, `Mathf.Clamp((90 + atan2(y,x)*57.29578)/45, -1, 1)`
  through `hyzerChangeCurve`, scaled by `MaxAllowedHyzerAngle = 45°`. It is only
  sampled while `input.y <= 0` and before the motion completes — so the **pull-back
  leg** of the path carries the hyzer and the **flick** carries the power. That is
  the shape a TechDisc swing has to be mapped onto.
* Aim direction: left stick / mouse look rotate an `aimHolder` transform; run-up
  (trigger) adds a timing-based deviation (`GetTimeLeftForPerfectThrow()`, 0.4 s window).
* Release: `player.ThrowDisc(direction, noseAngle, hyzerAngle, throwPenalty)`.

### 3.3 Physics handoff (`Dgm.PlayerBehaviour`, `Dgm.PlayerDrive`, `Dgm.Throw`)

```csharp
public void ThrowDisc(Vector3 throwingDirection, float noseAngle, float hyzerAngle, ThrowPenalty throwPenalty)
// → GetActiveThrowType().GetPlayerThrow(...)  (a PlayerThrow ScriptableObject)
```

`PlayerDrive` (drives) maps power to real units:

```csharp
[Tooltip("MPH at 0 power")]   public float minMPH = 20f;
[Tooltip("MPH added at max power")] public float addedMPH_atMaxPower = 40f;
// MPH = minMPH + power * addedMPH ;  RPM = Huckit.MPHtoRPM(MPH)
```

so **power 0..1 ≈ 20..60 mph** plus penalties. Putts go through `PlayerPutt`
(distance-aware, `spinPutt` value). The disc flies on per-disc `DiscFlightCurves`
(ScriptableObject), and the licensed brands named in the demo's level data are
Latitude, Discmania, Westside, Kastaplast, Dynamic Discs and innova — nothing about
flight has to be reimplemented by the mod.

### 3.4 Multiplayer path (relevant to safety, not to feasibility)

`MultiplayerThrowData` serializes `position, playerLiePosition, rotation, direction,
launchSpeed, launchRPM, hyzerAngle, noseAngle, isPutt, forehand, lefty, runup,
sidestep, spinPutt, throwPenalties, throwerId, animationData`. Throws are simulated
locally and replicated; scores go to Unity Services leaderboards. There is no
integrity check on the launch parameters in the client code — which is precisely why
a throw-mod must stay out of online/ranked play.

## 4. What has actually been run (evidence)

A **copy** of the demo was made (`robocopy`, 3.2 GB) into `_sandbox/game`; the Steam
install was not touched. BepInEx 5.4.23.6 (`BepInEx_win_x64`) was staged in
`_sandbox/deploy`, and only two files were put in the game folder
(`winhttp.dll` = Unity Doorstop shim, `doorstop_config.ini` pointing at the external
`BepInEx.Preloader.dll`) so the game folder stays otherwise pristine.

`_sandbox/deploy/BepInEx/LogOutput.log`:

```
[Message:   BepInEx] BepInEx 5.4.23.6 - Disc Golf Masters (4/8/2026 3:42:47 PM)
[Info   :   BepInEx] Running under Unity v6000.3.11.3145967
[Info   :   BepInEx] CLR runtime version: 4.0.30319.42000
[Info   :   BepInEx] Supports SRE: True
[Info   :   BepInEx] Patching [UnityEngine.CoreModule] with [BepInEx.Chainloader]
[Info   :   BepInEx] Loading [TechDiscInput 0.0.1]
[Info   :TechDiscInput] TechDiscInput v0.0.1 awake
[Info   :TechDiscInput] Harmony patches applied: InputHandler.OnPowerUp, InputHandler.OnDiscAngle, PlayerBehaviour.ThrowDisc
[Message:   BepInEx] Chainloader startup complete
```

`PatchAll` succeeding means the three target methods exist and Harmony attached.
The plugin's `Update()` ran, so a mod has a per-frame hook. One run also emitted a
scripted stream on its own, because the fire method was accidentally named
`Start()` and Unity called it as the component's lifecycle callback; the game
accepted 22 samples into `onPowerInputChanged` without an error at that point in
boot, then the method was renamed to `Fire()`. It is a bug, but a useful one: the
bus takes a stream raised from outside the Input System.

The game itself **exited at boot** because it was launched outside Steam:

```
[SteamPlatformService] [Steamworks.NET] SteamAPI_Init() failed: ConnectToGlobalUser failed.
[BaseService] Service initialization failed
```

`G:\Games\steam_joe\config\login.vdf` is absent — the Steam client here is running
but **not logged in**. A modded launch must therefore go through Steam with a
logged-in client (a `steam_appid.txt` naming the demo app did not help either).
After that failure the process does not exit on its own; it was terminated by hand.
A bare `F9` was observed arriving on its own on this machine (Fraps binds F9), so
the plugin's hotkey now asks for `Ctrl+F9` and only fires when a `PlayerBehaviour`
exists in the scene.
The store also says "the game requires internet connection"; offline mode was added
in a later hotfix for the shipped game, not for this demo build.

**Not yet verified (needs a logged-in Steam and a human on a hole):** that raising
`onPowerInputChanged` actually launches a disc in gameplay, and what a real
gamepad/mouse sample stream looks like in-game. That is Stage 1 below; the plugin
already has `F10` (log every sample) and `Ctrl+F9` (fire a scripted pull→flick
stream, gated on a `PlayerBehaviour` existing in the scene).

## 5. Three ways to get the Tech Disc in

### Route A — external virtual gamepad, no code in the game
Tech Disc → bridge app → virtual XInput/DualSense pad (ViGEmBus/ViGEmBridge, vJoy)
→ the game sees a `<Gamepad>` and reads `rightStick` like any other.

* Pros: nothing installed in the game, survives updates, works with the shipped
  game as-is, no BepInEx, no ToS questions about modifying files.
* Cons: the Tech Disc swing has to be *synthesized* as a stick path (pull −Y then
  flick +Y), so swing speed can only reach power through the stick magnitude the
  game samples; ~60 Hz polling; the game's own deviation scoring judges the
  synthesized curve, not the real disc flight; and a virtual pad is a system-wide
  device (it will show up in other games).

### Route B — BepInEx plugin driving the static input bus (**recommended**)
A plugin subscribes to and **raises** `Dgm.InputHandler.onPowerInputChanged` with a
frame-accurate stream built from the swing, plus `onLeftTriggerChanged` for run-up,
`onToggleInputStyle` for putt/drive, `onSwapToNextDisc` for disc choice.

* Pros: full control of timing (the throw detection is a 0.2 s window and needs
  ≥3 rising samples), no fake device, still uses the game's own skill model so it
  stays an honest "throw" rather than a cheat; single plugin file, easy to disable.
* Cons: touches game files (two files + an external folder), hooks break if the
  devs rename things in an update.

### Route C — Harmony patch on the throw itself
Patch `PlayerInput.OnPowerInputChanged` / `PlayerBehaviour.ThrowDisc` and write the
launch parameters straight from the disc: swing speed → power, attitude at release
→ hyzer/nose, azimuth → direction, spin rate → `launchRPM`, and optionally override
`ThrowPenalty`.

* Pros: highest fidelity — you throw the disc you actually throw, and the licensed
  disc physics does the rest.
* Cons: bypasses the game's accuracy/skill model (a perfect real throw would beat a
  perfect stick throw, which is arguably the point, but it also means a bad
  calibration reads as cheating), the most brittle across builds, and unacceptable
  online.

Build **B** first (playable, honest, robust), then add **C** behind a config switch
("direct physics") once the mapping is calibrated. **A** stays as the
no-mod-framework fallback for the shipped game.

## 6. Tech Disc ↔ game contract (the seam, hardware side deferred)

Deliberately protocol-agnostic so the disc side can be settled later.

```
Tech Disc ──(transport TBD: BLE / USB HID / serial / TCP from a phone)──▶ bridge app
bridge app ──UDP or named pipe on 127.0.0.1, ≥100 Hz frames──▶ BepInEx plugin ─▶ Dgm.InputHandler events
```

* Bridge is a separate process (the disc pairing/serial work stays outside Unity).
* Plugin reads frames on a background thread, buffers them, consumes them on the
  Unity main thread in `Update()`.
* Frame content (minimum): timestamp, wrist/tip velocity vector in disc plane,
  attitude (nose up/down, hyzer/anhyzer), spin rate, release flag.
* Mapping to the game (Route B): the swing becomes a pull→flick 2D path where the
  **straightness of the path** carries the accuracy of the real swing, so the
  game's own `lineAimdeviationPercentage` still judges you; speed maps to power via
  `power = 0.5 + 0.5 * magnitude`-style curve, tunable per disc style.
* Mapping to the game (Route C): swing speed → `power` (20–60 mph window), release
  attitude → `hyzerAngle` (clamped ±45°) and `noseAngle`, azimuth → direction,
  spin → `launchRPM`.
* Calibration needs: sample-rate normalization (the game prunes history at 0.2 s),
  a dead zone, and the min/max swing speeds for the 20–60 mph band. Measured in
  Stage 2 with the logging the plugin already emits.

## 7. Risks and unknowns

1. **Build drift is the big one.** The installed demo is a **delisted April 2026
   build** (app 4196270 now returns `success=false` from the Steam API) and the
   shipped Early Access game (app 2819400) is months newer, with patch notes that
   describe physics and mode changes since. Re-check on a live install before
   publishing anything:
   *Mono* (moddable as studied here) = `MonoBleedingEdge/` + `Managed/Assembly-CSharp.dll`;
   *IL2CPP* (different toolchain) = `GameAssembly.dll` + `il2cpp-metadata`. If the
   live build flips to IL2CPP, the same hooks still exist in metadata — the route
   becomes MelonLoader / BepInEx + Il2CppInterop, and `Dgm.*` names survive.
2. **Method-name drift** between versions. Resolve hooks by signature and fail
   soft (log and disable) instead of crashing; keep a version→hook table.
3. **Online integrity.** No anti-cheat exists today, but throw parameters are
   network-serialized and scores go to Unity Services leaderboards
   (`Dgm.MenuUI.LeaderboardServiceInitializer`, `LeaderboardDataHandler`). Treat
   this as single-player / local only, say so plainly in the README, and ask the
   devs before publishing.
4. **Launch must come from Steam** (Steamworks init is fatal). A modded build will
   not travel through cloud streaming either.
5. **Latency budget.** Throw detection window ≈0.2 s, run-up sync window ≈0.4 s.
   Disc → bridge → plugin should stay under ~50 ms and ~100 Hz, or throws will read
   as sloppy.
6. **The demo is a slice** (25 scene files, demo build 22567959, plus a separate
   `Dgm.Characters.Demo.dll` for demo-specific gating) — fine for building the input
   path, not for judging feel, and the live build may gate modes differently.
7. **Input System runs with `Using Windows.Gaming.Input`** (seen in the player log);
   if Route A is used, verify a ViGEm pad is actually picked up as `<Gamepad>`.

## 8. Plan

* **Stage 0 — done (this document).** Engine/backend identified, input pipeline
  mapped, injection proven, plugin skeleton in `src/TechDiscInput/`.
* **Stage 1 — verify in gameplay.** Log into Steam, run
  `tools/install-mod.ps1`, start the demo from Steam, on a hole press `F10` and throw
  a few real gamepad/mouse throws, then `Ctrl+F9`. Expected: the sample log shows
  the pull→flick curve, and the scripted stream produces a disc flight. If the
  scripted throw works, the Tech Disc side is pure engineering from there.
* **Stage 2 — calibration harness.** Dump `PlayerInput` sample lists + the resulting
  `Throw` params (`launchSpeed`, `launchRPM`, hyzer, nose, penalties) to CSV from
  the Harmony postfix; define the Tech Disc → stream constants; measure the game's
  sample rate so the 0.2 s window stays meaningful.
* **Stage 3 — bridge + transport.** Tech Disc reader → localhost socket → plugin.
  Playtest with the real disc; add a HUD line showing swing speed / mapped power.
* **Stage 4 — Route C behind a config switch**, plus polish: per-disc-style tuning,
  run-up sync, putt mode, config file for calibration.
* **Stage 5 — re-check against the live EA build** (and any new demo), then talk to
  the devs in Discord before publishing — they list only "Partial Controller
  Support" today, and official custom-device support would beat a mod.

## 9. Reproducing the findings

```bat
:: decompile (ilspycmd from `dotnet tool install -g ilspycmd`)
ilspycmd -p -o acs "...\Disc Golf Masters_Data\Managed\Assembly-CSharp.dll"

:: engine + backend, no tools needed
::   UnityPlayer.dll → FileVersion 6000.3.11.3145967
::   MonoBleedingEdge/ present + Managed/Assembly-CSharp.dll → Mono backend
:: gameplay action asset: search Disc Golf Masters_Data\resources.assets for
::   "Dgm.InputHandler", "OnPowerUp", "<Gamepad>/rightStick"

:: injection test
::   robocopy the install to _sandbox\game, unzip BepInEx into _sandbox\deploy,
::   put winhttp.dll + doorstop_config.ini in the game folder
::   (target_assembly=G:\...\_sandbox\deploy\BepInEx\core\BepInEx.Preloader.dll)
::   run "Disc Golf Masters.exe" and read _sandbox\deploy\BepInEx\LogOutput.log
```

Steam-side facts came from the public store API (`appdetails`), the news API
(`ISteamNews/GetNewsForApp`) and the community hub pages; nothing needed a login.

For the mod itself, `tools/build-deploy.ps1` (build + stage) and
`tools/install-mod.ps1` / `tools/uninstall-mod.ps1` (two files in the game folder,
nothing else) are the current reproduction path; they were run against the sandbox
copy and the log above is their output.
