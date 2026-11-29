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

### 3.4 What shapes a throw, and who controls each one

The disc is a **rigid body simulated per fixed step** (`Dgm.DiscFlightBehaviour`),
not a canned curve, so a throw is fully described by the launch state plus the
mold's aerodynamics. Verified per parameter:

| Parameter | Where it is set | Input today? | How a mod supplies it |
|---|---|---|---|
| **Speed** (mph) | `PlayerDrive`: `20 + power*40`, then `× GetPenaltyToPowerMultiplier()` (0.96 shank / 0.98 decent, −0.2·runupDev) | yes — right-stick magnitude, or right-button mouse drag | Route B: magnitude in the stream; Route C: real swing speed |
| **Launch (elevation) angle** | `aimHolder.forward.y` clamped to ±0.5 (= ±30°) plus `PlayerDrive.launchAngleModifier`; putts use `angleDistanceCurve × maxAngle(30°)` | yes — `Look` (left stick / mouse delta) aim up/down | Route B: aim first, then throw; Route C: set `direction.y` |
| **Aim azimuth** | `aimHolder` yaw from `Look` | yes | same as above |
| **Hyzer at release** | `virtualAimingObject` Z, written by `PlayerInput.OnHyzerAngleChanged` from the `DiscAngle` action (same right stick) as `clamp((90 + atan2(y,x)·57.29578)/45, −1, 1)` → `hyzerChangeCurve` → `× MaxAllowedHyzerAngle(45°)`; only while `input.y ≤ 0`, and the value stamped on the pull-back sample is what ships | **yes** — `onHyzerAngleInputChanged` | raise that event with the disc's tilt during the pull-back |
| **Nose angle** | passed as `virtualAimingObject` **X**, which no handler ever writes (stays 0), plus the per-style `PlayerThrow.noseAngleModifier` | **no** | set `Throw.initialNoseAngle` (Route C) |
| **Spin** | `launchRPM = Huckit.MPHtoRPM(mph) = mph·2682.24/66·spinRate(0.5)` ≈ **20.3 RPM per mph** (60 mph ≈ 1220 RPM); putts `× spinMod(0.5)`; sign from `lefty`/`forehand`/`inverseSpin` | **no** — welded to speed | set `Throw.launchRPM` (Route C). `DiscFlightBehaviour.UpdateThrowData` back-fills `launchRPM` from the measured RPM if it is 0 |
| **Wobble / off-axis torque** | `DiscFlightBehaviour.AccelerateDisc` does `rb.AddTorque(transform.right * throwPenalties.offAxisTorque)`; that value = `(|lineDev| + |runupDev|) × PlayerThrow.offAxisPenalties(2)` (+ `PlayerPutt.alwaysAddedOffAxis`), with each deviation zeroed below 0.25 | indirectly — from how straight the stick path was | set `throwPenalties.offAxisTorque` from measured OAT (Route C) |
| **Extra hyzer from a bad throw** | `ThrowPenalty.GetPenaltyToHyzer() = |lineDev|·10°`, used only by `PlayerInput.ForceFailedRunupThrow`; `DiscBehaviour.ApplyImmediateHyzerAngle` exists | run-up timing only | — |
| **Forehand / lefty** | `Throw.forehand`, `Throw.lefty` flip the spin sign | yes — `ForhandToggle` (F / buttonWest), `SettingsManager.LeftyMode` | set directly |
| **Run-up** | `runupDeviation` from `GetTimeLeftForPerfectThrow()` over a 0.4 s window | yes — `StartRunup` (shift / right shoulder) | Route B trigger event, or Route C |
| **Disc** | `DiscMold`: `mass, diameter, jxy, jz` (→ `rb.inertiaTensor`) and `DiscFlightCurves` `cl/cd/cm` vs angle of attack; ratings `speed/glide/turn/fade` | yes — bag: `ChangeDisc` (A/D, dpad), `ChangeDiscCategory` (W/S) | pick the disc that matches the real one |
| **Wind** | `WeatherManager.windSpeed` (**public field**) + direction from the `WindZone` forward, gusts from a mask texture; per-course `CourseCondition.windSpeed` via `SetCourseConditions` | no player input; the course sets it | a mod can push real wind into it — `AirSpeed()` and `WindPushForce()` both use it |

The aerodynamics each step, which is what makes hyzer-flip and high-speed turn
emerge instead of being scripted:

```csharp
lift   = 0.59f * airspeed² * area * flightCurves.GetCl(angleOfAttack);   // up
 drag   = 0.59f * airspeed² * area * flightCurves.GetCd(angleOfAttack);
pitch  = 0.59f * airspeed² * area * disc.diameter * flightCurves.GetCm(angleOfAttack); // torque about right
// angular drag: wobble components ×(1 − 0.05·step) per fixed step, spin −0.02 rad/s per step
```

`angleOfAttack = Vector3.Angle(rb.linearVelocity, transform.up) − 90°`, air density
1.18, area from the mold diameter. Pitch torque about the *right* axis precesses
into roll — that is the hyzer flip — and the launch OAT torque is applied the same
way, so **wobble fed in honestly will produce real turn and fade**.

Two more things that matter for calibration:

* **`AimAssist` in the settings is cosmetic.** `SettingsManager.UseAimAssist` only
  hides the flight chart / input lines (`FlightChartVisuals`, `InputLineVisuals`);
  it does not change deviations or penalties.
* **The game already computes predicted trajectories.** `Huckit.SetValues(DiscMold,
  inverseSpin, isPutt, launchSpeed, launchAngle, hyzerAngle, stopWhenBelowBase,
  noseAngle)` integrates a flight outside the game loop — the same math as the
  flight chart. A TechDisc calibration screen can call it to preview where a given
  swing lands. `Dgm.MetricsUI` also prints launch speed, RPM, initial RPM, hyzer,
  nose, aim-up angle and input count; it lives in `globalgamemanagers.assets` with
  `InGameViewController.ToggleDebugUI()` and is off in the shipped build, so a mod
  can switch it on by calling that method.

**Best single hook for all of it:** a Harmony **prefix on the public
`DiscBehaviour.Throw(Throw t)`** — it receives the whole `Throw` right before the
disc is launched, so one patch can rewrite `direction` (speed + elevation),
`launchSpeed`, `launchRPM`, `initialHyzerAngle`, `initialNoseAngle`,
`throwPenalties.offAxisTorque`, `forehand`, `lefty`, `isPutt`. Those fields are
`internal` rather than public, so the patch touches them by reflection (Mono, no
problem). A narrower alternative that needs no reflection is a prefix on
`DiscFlightBehaviour.AccelerateDisc(float launchSpeed, Vector3 direction, float
penaltyOffAxisTorque)` — that covers speed, direction and wobble but not spin,
nose or hyzer.

### 3.5 Multiplayer path (relevant to safety, not to feasibility)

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

## 4b. The shipped game itself (Steam app 2819400) — IL2CPP, and it works

Checked on 2026-11-24 against the full install at
`G:\Games\steam_joe\steamapps\common\Disc Golf Masters`, copied to
`_sandbox\game-full` so the Steam install stays untouched (verified afterwards:
no `winhttp.dll`, no `doorstop_config.ini`, no `BepInEx` there).

| | |
|---|---|
| build_info.json | Unity **6000.3.27f1**, scripting backend **IL2CPP**, version 0.4.0, buildNumber **4744** |
| evidence | `GameAssembly.dll` + `Disc Golf Masters_Data/il2cpp_data/Metadata/global-metadata.dat`; no `Managed/`, no `MonoBleedingEdge/` |
| engine | `UnityPlayer.dll` FileVersion 6000.3.27.43150527 |

So the demo's Mono plugin cannot load there. What was built instead is
`src/TechDiscInput.Il2Cpp/` — BepInEx 6 (`BepInEx.Unity.IL2CPP`), an injected
`MonoBehaviour` for the frame loop, Il2CppInterop proxy assemblies for compile-time
types, and the same Harmony patches. Tools: `tools/gen-proxies.ps1` (Cpp2IL +
Il2CppInterop CLI → `_sandbox/dump/proxies`), `tools/build-deploy-il2cpp.ps1`
(stages the BepInEx 6 CI build `6.0.0-be.793` + the plugin), and `tools/install-mod.ps1`
which now detects an IL2CPP install by `GameAssembly.dll` and writes the
`[Il2Cpp] coreclr_path / Corlib_dir` doorstop keys.

Two build notes that cost time:

* BepInEx 6 downloads Unity base libraries from the Unity CDN and **404s for Unity
  6000.x** (no 6.3 package published); `BepInEx.cfg` must leave
  `UnityBaseLibrariesSource` empty so interop generates from the game's own metadata.
* `harmony.PatchAll(type)` bound **one** of the four patches with no error at all.
  Patching each method explicitly through `AccessTools.Method` + `harmony.Patch`, and
  logging `GetPatchedMethods()`, is what showed the difference — all four now attach:
  `InputHandler.OnPowerUp`, `InputHandler.OnDiscAngle`, `PlayerBehaviour.ThrowDisc`,
  `DiscBehaviour.Throw` (+ the Route C prefix).

**What has been run there** (`tools/drive-to-hole.sh`, logs in
`_sandbox/deploy-il2cpp/BepInEx/LogOutput.log`): the loader injects, interop
assemblies generate, the plugin's frame loop runs, the UI driver walks
`SOLO → CANON PARK → PLAY` into hole 1 (par 3, 341 ft), and a scripted throw
released a disc — the game's own `ThrowDisc` fired and `DiscBehaviour.Throw` logged
`mph=53.1 rpm=1079.3 nose=5.0 elev=5.0 disc=Explorer` with the Route C override on,
and the hole was scored 3. Route C therefore changes what the physics receives in
the shipped build, which is what Stage 2 needs. (The `elev=5.0` there was the game's
own launch angle, not the nose angle that was written: Canon Park 1 throws with
`PlayerDrive.launchAngleModifier` ≈ 5°, and section 4c shows the elevation override
replacing that tilt rather than adding to it.)

How a scripted throw reaches the game on this build, measured:

* Raising `InputHandler.onPowerInputChanged` delivers samples to listeners but the
  game does **not** throw — the release is the game's own `InputAction` callback
  (`InputHandler.OnPowerUp`), which cannot be raised from outside the input system.
* `InputHandler.SubmitPowerInput(Vector2, double)` is the entry point those callbacks
  use; feeding a pull→flick stream through it makes the game call
  `PlayerBehaviour.ThrowDisc` itself, and the disc launches. That is now the default
  (`Launch.ScriptedMethod = Swing`).
* Calling `PlayerBehaviour.ThrowDisc` directly works too, but
  `InputLineVisuals.OnPlayerStateChanged` throws `ArgumentOutOfRangeException` when a
  player-state change arrives without the input lines a real swing draws, and that
  exception aborts `ThrowDisc` before the disc is released — hence
  `Debug.SkipInputLineVisuals` (off by default, needed only for the explicit
  `ThrowDisc`/`TestThrow` paths). `GetDirectionToBasket()` returns an unnormalized
  offset; the game passes a unit vector.
* Spin is welded to speed by the game at **20.3 RPM per mph** (53.1 mph → 1079 RPM,
  57 mph → 1158 RPM), matching what section 6.1 measured on the demo.

Driving the game from a harness (same logs, and screenshots via
`skills/drive-game-from-screenshots/scripts`):

* Unity's Input System here sees injected **keyboard** keys but not injected
  **modifiers** (Ctrl/Shift/Alt read as unpressed) and not injected **mouse** input
  (its mouse device reads raw relative deltas). Each hotkey therefore carries a tap
  and a hold action instead of a modifier combo, and menus are pressed from inside
  the mod through UGUI `Button.onClick`.
* Of F1–F12, only **F9, F10, F12** arrive on this machine; F7, F8 and F11 are grabbed
  before Unity sees them. Hence the tap/hold scheme below.
* On launch the EA build shows a "game modification identified" dialog; pressing
  Enter dismisses it and only online play is lost — singleplayer works, which is all
  this needs. It is a modal dialog: while it is up it eats all input.

| key | tap | hold (≥ 0.6 s) |
|---|---|---|
| F9 | UI driver: step the button pointer | one scripted throw (on a hole) |
| F10 | log every throw-input sample | toggle the launch override |
| F12 | UI driver on/off (dumps every `Button` with its hierarchy path and screen rect) | the game's own debug UI |

### 4c. The four-value throw interface, measured on the shipped build (2026-11-25)

The question was whether a throw can be given as the four numbers a Tech Disc swing
reports — **speed in mph, hyzer angle, nose angle, launch angle**. It can, and it was
run rather than reasoned: `src/TechDiscInput.Il2Cpp/Plugin.cs` writes all four in the
Route C prefix on `DiscBehaviour.Throw`, each left alone when its config value is
`float.MinValue`, and every throw answers with a `launch:` line (what the physics
received) and a new `throw landed:` line — a postfix on `Throw.ThrowComplete` logging
the straight-line distance from release to rest in metres and feet, with basket, penalty
and flight time. Harmony patches applied: 6.

Canon Park hole 1 (par 3, 341 ft), one scripted swing per run
(`Launch.ScriptedPower = 0.8`, `ScriptedMethod = Swing`, `Explorer` from the tee):

| launch state written | `launch:` line | flight |
|---|---|---|
| nothing (every key `float.MinValue`) — the game's own throw | `mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=5.1` | 276.5 ft, in bounds, lie 82 ft short of the basket |
| `SpeedScale = 1.2` only | `mph=63.7 rpm=1295.2 hyzer=0.0 nose=0.0 elev=4.7` | 377.7 ft, in bounds — speed alone moves the same swing ~100 ft |
| `SpeedMph=55 HyzerAngleDeg=12 NoseAngleDeg=5 LaunchAngleDeg=12` | `mph=55.0 rpm=1117.6 hyzer=12.0 nose=5.0 elev=12.0` | 248.2 ft and 288.5 ft on two runs, both in bounds |
| the same with `HyzerAngleDeg=-12 LaunchAngleDeg=30` | `mph=55.0 rpm=1117.6 hyzer=-12.0 nose=5.0 elev=30.0` | 192.2 ft, `penalized=True`, the game's **OUT OF BOUNDS** card, disc in the water |

What those lines say:

* All four land verbatim. `elev` reads back as the config value (12.0, 30.0), so
  `LaunchTuner.WithElevation` **replaces** the game's own ≈5° tilt rather than adding to
  it, and the horizontal aim survives — the azimuth still comes from the game's aim.
* Spin follows the written speed. The game welds RPM to its own mph at 20.3 RPM per mph
  (53.1 → 1079.3), so the prefix re-welds it through the game's own `Huckit.MPHtoRPM`
  (55 → 1117.6, 63.7 → 1295.2); otherwise the disc flies at one speed and spins at
  another. `Launch.SpinRpm` still wins when set, and putts are never re-welded.
* The seam covers every throw of a round, not only the tee shot: a second scripted
  throw from the new lie, on a different disc, logged the same four values
  (`mph=55.0 rpm=1117.6 hyzer=12.0 nose=5.0 elev=12.0 disc=Pure`, 79.2 ft).
* Wind varies run to run, so one launch state is not one distance (the same four values
  flew 248 ft and 288 ft). What means something is the difference between launch states
  at the same hole: speed only +100 ft, and the negative hyzer with a steep launch
  ending in the water instead of the fairway.

The menu driver was checked as the harness feature it claims to be: with
`Debug.EnableUIDriver = false` — the default, and what a play session leaves it — a tap
of F12 logs `UI driver is off (Debug.EnableUIDriver = false); it is a harness feature`,
dumps no buttons and presses nothing. `tools/drive-to-hole.sh` now waits for the
`throw landed:` line and photographs the lie, which is why each row above has a flight
as well as a launch.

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
Patch the public `DiscBehaviour.Throw(Throw t)` (prefix, mutate `t` by reflection)
and write the launch state straight from the disc: swing speed → `launchSpeed`,
attitude at release → `initialHyzerAngle` / `initialNoseAngle`, azimuth +
elevation → `direction`, spin rate → `launchRPM`, off-axis torque →
`throwPenalties.offAxisTorque`.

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
* Mapping to the game (Route C): swing speed → `launchSpeed` (mph), release
  attitude → `initialHyzerAngle` and `initialNoseAngle`, azimuth + elevation →
  `direction`, measured spin → `launchRPM` (the game would otherwise weld spin to
  speed at ~20.3 RPM per mph), measured off-axis torque →
  `throwPenalties.offAxisTorque` — one prefix patch on `DiscBehaviour.Throw`.
* Wind is a separate axis worth keeping honest: `WeatherManager.windSpeed` is a
  public field and the sim uses it, so a real forecast can be pushed in rather
  than pretending the course is calm.
* Calibration needs: sample-rate normalization (the game prunes history at 0.2 s),
  a dead zone, and the min/max swing speeds for the 20–60 mph band. Measured in
  Stage 2 with the logging the plugin already emits.

### 6.1 Spin and nose angle: already wired, calibration is the work

Neither has an input, and both are worth supplying honestly:

* **Nose angle** — `PlayerInput` passes `virtualAimingObject`'s X euler as the nose
  angle, but no handler ever writes that X value, so in play it is 0 plus the
  per-style `PlayerThrow.noseAngleModifier`. The sim reads nose through
  `angleOfAttack`, so nose-down genuinely costs lift and the disc dives sooner.
* **Spin** — welded to speed: `RPM = mph · 2682.24 / 66 · spinRate(0.5)` ≈ **20.3 RPM
  per mph**, so 20 mph ≈ 406 RPM and 60 mph ≈ 1219 RPM. Real drivers come out of a
  hand at roughly 300–600 RPM, so the game's numbers are high; feeding true spin
  changes stability and therefore turn/fade. Spin decays about 9.5 RPM/s in the sim
  (`−0.02 rad/s` per 0.02 s step) and the wobble components decay 5% per step, so
  release spin is a lever that lasts through the flight.

The plumbing is done in `src/TechDiscInput`: `LaunchTuner` is a Harmony prefix on
`DiscBehaviour.Throw(Throw)` that rewrites `initialNoseAngle`, `launchRPM`,
`throwPenalties.offAxisTorque` and `launchSpeed` before the disc is released
(`ThrowFields` reflects over the `internal` fields). Config keys in
`BepInEx/config/com.techdisc.input.cfg`:

| Key | Meaning |
|---|---|
| `Launch.Enabled` | master switch (also toggled with Ctrl+F8) |
| `Launch.NoseAngleDeg` | nose angle; `float.MinValue` = keep the game's value |
| `Launch.SpinRpm` | release spin in RPM |
| `Launch.OffAxisTorque` | wobble torque about the disc's right axis |
| `Launch.SpeedScale` | multiplier on launch mph |

The IL2CPP plugin that runs on the shipped build (`src/TechDiscInput.Il2Cpp`) binds the
same keys plus the four-value interface — `Launch.SpeedMph`, `Launch.HyzerAngleDeg`,
`Launch.LaunchAngleDeg` and `Debug.EnableUIDriver` — and its hotkeys are the tap/hold
ones of section 4b, because injected modifiers do not reach Unity there.

Ctrl+F12 / Ctrl+Shift+F12 nudge nose by ±1°, Ctrl+Alt+1 / Ctrl+Alt+2 nudge spin by
±50 RPM, so calibration happens between throws without restarting. `Ctrl+F11` turns
on the game's own debug UI (`InGameViewController.ToggleDebugUI`) which prints
launch speed, RPM, hyzer, nose, aim-up angle and input count, and every throw is
also logged as one `launch:` line.

What is left is measurement, not code:

1. One reference throw with the override off, to read the game's own numbers off
   the `launch:` line and the debug UI.
2. Nose: map measured nose at release straight in — degrees are already degrees.
   Start here; it is the safest realism win because it cannot destabilize the disc.
3. Spin: two choices. Honest (`SpinRpm` = measured RPM — discs will turn and fade
   more than the game expects, and that is arguably correct), or scaled
   (`SpinRpm = 20.3 · mph · measuredRPM / expectedGameRpm`) to keep the game's disc
   balance while still letting a low-spin throw feel undervalued. Try scaled first,
   then honest, and keep whichever reads right on the same discs.
4. Wobble: `offAxisTorque` is applied with `AddTorque(..., ForceMode.Force)`, so its
   effect depends on the mold's inertia (`jxy · mass`) — calibrate with one shanked
   throw rather than guessing. For an exact wobble rate instead of a torque, patch
   `DiscFlightBehaviour.AccelerateDisc` as a postfix and write
   `rb.angularVelocity` directly.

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
  mapped, injection proven, plugin skeleton in `src/TechDiscInput/`. The shipped
  EA build turned out to be IL2CPP rather than Mono, so the plugin that runs there is
  `src/TechDiscInput.Il2Cpp/` (section 4b).
* **Stage 1 — done on the shipped build** (sections 4b and 4c): the plugin reaches a hole,
  `F10` logs the samples of a submitted swing, and a scripted pull→flick released a disc
  whose launch state and landing were both logged — with the Route C override writing all
  four Tech Disc values verbatim, on every throw of the round.
  What is still open here is the *sample-rate* side: real gamepad/mouse swings from a
  human, logged the same way, to compare against the scripted stream.
* **Stage 2 — calibration harness.** Dump `PlayerInput` sample lists + the resulting
  `Throw` params (`launchSpeed`, `launchRPM`, hyzer, nose, penalties) to CSV from
  the Harmony postfix, now with a landing line beside every launch line; define the
  Tech Disc → stream constants; measure the game's sample rate so the 0.2 s window
  stays meaningful. The four-value seam needs no calibration of its own — it is the
  exact path — so the calibration work belongs to the swing-stream seam
  (`SubmitPowerInput`), which keeps the game's penalties and animations.
* **Stage 3 — bridge + transport.** Tech Disc reader → localhost socket → plugin.
  Playtest with the real disc; add a HUD line showing swing speed / mapped power.
* **Stage 4 — Route C behind a config switch**, plus polish: per-disc-style tuning,
  run-up sync, putt mode, config file for calibration.
* **Stage 5 — re-check against the live EA build** — partly done: the build studied
  here *is* the live EA build (0.4.0 / 4744, IL2CPP), and re-dump proxies with
  `tools/gen-proxies.ps1` whenever it updates. Then talk to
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

For the mod itself, `tools/install-mod.ps1` / `tools/uninstall-mod.ps1` (two files in the game
folder, nothing else) are the current reproduction path; they were run against the sandbox
copy and the log above is their output. `tools/build-deploy.ps1`, which built the Mono plugin
this section was written about, is gone — the Mono plugin was removed and the IL2CPP path below
is the only one. What this section records stays valid as the evidence it is.

For the shipped IL2CPP build the path is:

```bat
:: proxies from the install's metadata (Cpp2IL + Il2CppInterop CLI, fetched by the script)
powershell tools\gen-proxies.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters"

:: BepInEx 6 Unity.IL2CPP deploy folder + staged plugin
powershell tools\build-deploy-il2cpp.ps1

:: two files into a copy of the game, so the Steam install is never touched
copy /E /I "G:\Games\steam_joe\steamapps\common\Disc Golf Masters" _sandbox\game-full
powershell tools\install-mod.ps1 -GameDir "G:\work\git\DiscGolfMasters_TechDiscMod\_sandbox\game-full"
"_sandbox\game-full\Disc Golf Masters.exe"
:: read _sandbox\deploy-il2cpp\BepInEx\LogOutput.log
```

`tools/drive-to-hole.sh` is the scripted end-to-end run (launch, menus,
throw) that produced the throw log in section 4b; the screenshot/click scripts it
calls live in the `drive-game-from-screenshots` skill.
