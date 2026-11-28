// TechDiscInput for the SHIPPED Disc Golf Masters (Steam app 2819400).
//
// The shipped game is built with the IL2CPP scripting backend (GameAssembly.dll +
// il2cpp_data/Metadata/global-metadata.dat, no Managed/ folder), unlike the demo this
// repo started on. That changes three things about the plugin, and nothing else:
//
//   * It loads through BepInEx 6 (BepInEx.Unity.IL2CPP), so the plugin derives from
//     BasePlugin and its frame loop is an injected MonoBehaviour (ClassInjector).
//   * Harmony comes from Il2CppInterop.HarmonySupport rather than HarmonyX-on-Mono,
//     but the patch declarations are the same. They are applied one method at a
//     time through AccessTools.Method: harmony.PatchAll(type) bound one of the four
//     here and said nothing about the other three.
//   * It compiles against Il2CppInterop proxy assemblies (tools\gen-proxies.ps1).
//     Those expose the game's internal launch fields as public properties, so the
//     reflection that the Mono build needed (ThrowFields) is gone here.
//
// Hook names were re-checked against the EA build 0.4.0 (buildNumber 4744) dump:
//   Dgm.InputHandler.onPowerInputChanged / OnPowerUp / OnDiscAngle  unchanged
//   Dgm.PlayerBehaviour.ThrowDisc(Vector3, float, float, ThrowPenalty) unchanged
//   Dgm.DiscBehaviour.Throw(Throw) is now Throw(Throw, ulong ownerClientID)
//     (netcode owner id); Harmony still matches the (Throw t) parameter by name.
//   Assets._DEV.MainMenuUI.Navigation.InGameViewController.ToggleDebugUI unchanged
//
// Hotkeys. Only F9, F10 and F12 reach this game on this machine, and injected
// Ctrl/Shift/Alt are invisible to Unity's Input System - so each key carries two
// actions, told apart by how long it is held (tap = primary, hold >= 0.6 s = the
// secondary). Measured, not guessed: F7, F8 and F11 never arrive at all, and the
// Fraps-installed machine sends a bare F9 on its own, which is why F9's own tap
// does nothing outside UI mode.
//
//   key   tap                                        hold (>= 0.6 s)
//   F9    UI mode: move the button pointer one step  fire one scripted throw (on a hole)
//   F10   toggle logging of every power-input sample toggle the launch override
//   F12   toggle UI driver mode (dumps every Button)  toggle the game's own debug UI
//
// Ctrl+F9 also fires, for a hand pressing a real Ctrl: hardware modifiers are seen,
// only injected ones are not. That is the demo build's key, kept so both builds
// share it.
//
// The side step's keys are a different shape: Z steps left, X steps right, Backspace
// walks back to the lie (SideStep.cs). They carry one action each and no hold, because
// the point of them is that nothing has to be held: a Tech Disc throw arrives over the
// network while nobody is at the keyboard, and a position you hold a key to keep is a
// position you cannot throw from. They are chosen from the keys this build's InputActions
// bind nothing to (its gameplay map uses W A S D E F R H N C, space, enter, escape,
// shift, ctrl and alt), so a step does not also change the disc, the throw style or
// anything else.
//
// In UI driver mode the plugin presses the game's own menu buttons through UGUI
// (Button.onClick.Invoke), because injected mouse input does not reach Unity's
// Input System here: relative deltas are what that device reads, and SendInput's
// absolute moves give it none. This is a harness feature, not a gameplay one: it
// stays off unless Debug.EnableUIDriver = true, so a normal play session never has
// the plugin touching menus. The dump lists each button's hierarchy path and the
// pointer walks that list, so menus can be driven from outside and read back from a
// screenshot.
//
// The throw interface is the four numbers a Tech Disc swing reports, written over
// whatever the game computed, on every throw (Route C, LaunchTuner):
//
//   Launch.SpeedMph        -> Throw.launchSpeed        (mph)
//   Launch.HyzerAngleDeg   -> Throw.initialHyzerAngle  (disc angle, game's sign)
//   Launch.NoseAngleDeg    -> Throw.initialNoseAngle   (nose angle)
//   Launch.LaunchAngleDeg  -> Throw.direction          (elevation: tilt, aim kept)
//   Launch.SpinRpm         -> Throw.launchRPM          (the game welds spin to the
//                                                       speed unless set: 20.3 RPM
//                                                       per mph, Huckit.MPHtoRPM, so
//                                                       a written speed re-welds it)
//
// Which source throws is one switch: TechDisc.Enabled (Ctrl+F12 in play). On, the disc
// leaves with the Tech Disc's numbers - and with TechDisc.AutoThrow the arrival of a
// throw releases it, so you throw your Tech Disc and the game throws the disc. Off, the
// game's own controls rule and the mod writes nothing: LaunchOverride.Writes is the one
// rule that says so, and it is the reason a config file a test run left behind cannot
// change a throw someone is making by hand. Debug.LaunchOverrideInGameControls is the
// harness's exception, for the calibration runs that measure the four values with the
// link off. A swing the game is putting with takes only a putt's numbers in either state -
// a drive's numbers cannot describe a 20-foot touch, and writing them was what made
// putting broken. StatusHud names the source on screen and prints the release angle, and
// AngleLines draws a horizontal line across the aiming view at the level direction of the aim -
// the 0 degrees the crosshairs are offset from - so which source is in use, what angle the disc
// will leave at, and how far that is from level are all visible in play.
//
// The launch angle is added to the game's, not swapped for it: Launch.LaunchAngleMode =
// Add puts the game's aim angle and the Tech Disc's launchAngle together, and the game's
// own hole tilt (PlayerDrive.launchAngleModifier, about 5 degrees on Canon Park 1) is
// dropped unless Launch.KeepCourseLaunchAngle is on - which is what makes the launch
// angle start at 0, so a Tech Disc throw at 0 degrees leaves level. Angles are up positive
// in every place they are read, written or drawn: an aim above level is positive and adds,
// an aim below it is negative and subtracts.
//
// Each one is left alone when its config value is float.MinValue, so the override
// can be partial. Values are read from BepInEx/config/com.techdisc.input.cfg at
// start (interop assemblies are cached after the first run, so a restart is ~20 s);
// the F10 hold turns the whole override on and off in play. A later stage replaces
// the file with the Tech Disc bridge, on the same seam.
//
// Every throw also gets one log line with the launch state the physics actually
// received (speed, RPM, hyzer, nose, wobble torque, elevation) and one with where
// that throw ended (distance, basket, penalized, flight time) - together they are
// the calibration record Stage 2 needs, and the pair is what shows an overridden
// launch state really flies differently.

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Dgm;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace TechDiscInput
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class TechDiscInputPlugin : BasePlugin
    {
        public const string PluginGuid = "com.techdisc.input";
        public const string PluginName = "TechDiscInput";
        public const string PluginVersion = "0.0.1";

        internal static new ManualLogSource Log;

        private static ConfigEntry<bool> _logSamples;

        // Il2CppInterop's UnityAction wrapper around the handler. The wrapper has to be
        // kept alive: it is the native-side delegate Unity holds, and RemoveListener
        // needs the same instance that AddListener was given.
        private static UnityAction<Vector2> _powerListener;

        // Route C knobs: values written over the game's own launch state.
        // float.MinValue means "leave the game's value alone".
        internal static ConfigEntry<bool> _tuneOn;
        internal static ConfigEntry<float> _noseDeg;
        internal static ConfigEntry<float> _spinRpm;
        internal static ConfigEntry<float> _oatTorque;
        internal static ConfigEntry<float> _speedScale;
        internal static ConfigEntry<float> _speedMph;
        internal static ConfigEntry<float> _hyzerDeg;
        internal static ConfigEntry<float> _launchDeg;
        internal static ConfigEntry<string> _launchMode;
        internal static ConfigEntry<bool> _keepCourseAngle;
        internal static ConfigEntry<bool> _showHud;
        internal static ConfigEntry<bool> _showAngleLines;
        internal static ConfigEntry<bool> _uiDriver;
        internal static ConfigEntry<float> _scriptPower;
        internal static ConfigEntry<string> _scriptMethod;
        internal static ConfigEntry<bool> _skipLineVisuals;

        // The TechDisc link. Its settings are here, its behaviour in TechDiscLink.cs.
        internal static ConfigEntry<bool> _techOn;
        internal static ConfigEntry<string> _techBaseUrl;
        internal static ConfigEntry<string> _techTokenFile;
        internal static ConfigEntry<bool> _techApplyToLaunch;
        internal static ConfigEntry<float> _techRecentWindowSec;
        internal static ConfigEntry<float> _techTimeoutSec;
        internal static ConfigEntry<bool> _techInvertHyzer;
        internal static ConfigEntry<bool> _techInvertSpin;
        internal static ConfigEntry<bool> _techDiscPresets;
        internal static ConfigEntry<bool> _techLogThrows;
        internal static ConfigEntry<string> _techThrowLog;
        internal static ConfigEntry<bool> _techAutoThrow;
        internal static ConfigEntry<bool> _harnessLaunch;

        // The side step: Z and X move the player sideways off the line they are throwing
        // along, one press one step, gradually, and the player stays where the step landed.
        // Its behaviour is in SideStep.cs; the keys are read in the frame loop below.
        internal static ConfigEntry<bool> _sideStep;
        internal static ConfigEntry<float> _sideStepM;
        internal static ConfigEntry<float> _sideStepSecs;
        internal static ConfigEntry<float> _sideStepMaxM;

        // A Tech Disc throw's numbers go onto LaunchOverride (memory, for the one disc that
        // flies with them), not onto the Launch.* config entries: BepInEx saves those, so a
        // throw written there outlived the session and threw every later disc - including
        // every putt - at that throw's speed.

        public override void Load()
        {
            Log = base.Log;   // static handle so the patch classes can log too
            _logSamples = Config.Bind("Debug", "LogPowerSamples", false,
                "Log every Vector2 the game receives as throw power input.");

            _tuneOn = Config.Bind("Launch", "Enabled", false,
                "Override the launch state (spin, nose angle, wobble, speed) of every throw.");
            _noseDeg = Config.Bind("Launch", "NoseAngleDeg", float.MinValue,
                "Nose angle in degrees (up = positive). float.MinValue = use the game's value.");
            _spinRpm = Config.Bind("Launch", "SpinRpm", float.MinValue,
                "Release spin in RPM. The game otherwise welds it to speed at ~20.3 RPM per mph.");
            _oatTorque = Config.Bind("Launch", "OffAxisTorque", float.MinValue,
                "Wobble torque about the disc's right axis at release. The game derives it from throw accuracy.");
            _speedScale = Config.Bind("Launch", "SpeedScale", 1f,
                "Multiplier on launch speed in mph (20..60 from the game, before penalties). SpeedMph wins if both are set.");
            _speedMph = Config.Bind("Launch", "SpeedMph", float.MinValue,
                "Absolute launch speed in mph, over whatever the swing produced. This and NoseAngleDeg, HyzerAngleDeg and LaunchAngleDeg are the four values a Tech Disc swing reports.");
            _hyzerDeg = Config.Bind("Launch", "HyzerAngleDeg", float.MinValue,
                "Initial hyzer / disc angle in degrees, in the game's own sign convention - the same value its angle input feeds.");
            _launchDeg = Config.Bind("Launch", "LaunchAngleDeg", float.MinValue,
                "Launch (elevation) angle in degrees above the horizontal, up positive. The game has no field for it: it lives in Throw.direction's y component, so the horizontal aim is kept and the vector is tilted. This is the value the Tech Disc API reports as launchAngle.");
            _launchMode = Config.Bind("Launch", "LaunchAngleMode", "Add",
                "How LaunchAngleDeg meets the game's own launch angle. Add (default) = the game's angle plus the Tech Disc's, which is how the two are meant to combine. Replace = the launch angle is the Tech Disc's value alone, which is what the calibration runs used to measure one angle in isolation.");
            _keepCourseAngle = Config.Bind("Launch", "KeepCourseLaunchAngle", false,
                "Keep the tilt the game adds by itself on this hole (PlayerDrive.launchAngleModifier, about 5 degrees on Canon Park 1). Off by default: the launch angle then starts at 0, and only what you aim plus what the Tech Disc reports is in it.");
            _showHud = Config.Bind("Debug", "ShowStatusHud", true,
                "Draw the on-screen status box on the left edge: which source is throwing, what the link is doing, the release angle and the Tech Disc throw's numbers. Off draws nothing.");
            _showAngleLines = Config.Bind("Debug", "ShowAngleLines", true,
                "Draw the 0-degree line across the aiming view, so the game's target crosshairs read as an offset from level, and a green line at the angle the disc would leave at while a launch angle is armed. Off draws nothing on the view; the status box is Debug.ShowStatusHud.");
            _uiDriver = Config.Bind("Debug", "EnableUIDriver", false,
                "Allow F12 to drive the game's menus by pressing its own UI buttons. Off by default: it exists so the harness can reach a hole unattended, and a normal play session should not have it on.");
            _scriptPower = Config.Bind("Launch", "ScriptedPower", 0.8f,
                "Power (0..1) set on the player at the release, before the throw is fired.");
            _scriptMethod = Config.Bind("Launch", "ScriptedMethod", "Swing",
                "How F9-hold throws: Swing = only the submitted swing, and the game releases on its own (measured to work); ThrowDisc = also call the game's release method with the launch values above; TestThrow = the game's own debug throw, for comparison.");
            _skipLineVisuals = Config.Bind("Debug", "SkipInputLineVisuals", false,
                "Skip InputLineVisuals.OnPlayerStateChanged. That subscriber throws ArgumentOutOfRangeException when a player-state change arrives without the input lines a real swing draws, and the exception aborts PlayerBehaviour.ThrowDisc; a submitted swing draws the lines so it is not needed, but an explicit ThrowDisc/TestThrow release without one is aborted unless this is on.");

            // The TechDisc link: reads this account's throws from https://api.techdisc.com
            // and puts their release numbers on the interface above. Off by default, so a
            // normal play session makes no requests. The play token is NOT a config key - it
            // is a file in the game's own data folder, rotated with tools\techdisc-token.ps1.
            _techOn = Config.Bind("TechDisc", "Enabled", false,
                "Read this account's throws from the TechDisc API and use their speed, spin, hyzer and launch angle. Off by default: nothing is requested and nothing is changed until it is on.");
            _techBaseUrl = Config.Bind("TechDisc", "BaseUrl", "https://api.techdisc.com",
                "The TechDisc API's base URL. Only for testing against a local stand-in (tools\\techdisc-stub.py); the real service needs no change.");
            _techTokenFile = Config.Bind("TechDisc", "TokenFile", "",
                "Path of the play-token file. Empty = the default next to the game's own data: %LOCALAPPDATA%\\Low\\Spinoff Games\\Disc Golf Masters\\TechDiscInput\\play-token.txt. A bare file name is taken against that folder; a path with a separator in it is taken against the game's working folder. The token itself never goes in this file or the log.");
            _techApplyToLaunch = Config.Bind("TechDisc", "ApplyThrowToLaunch", true,
                "Write a received throw's numbers onto the launch override, switching Launch.Enabled on to use them. On by default: with the link on, that is what makes a Tech Disc throw fly as it was thrown. Turn it off to watch the numbers arrive without the game changing.");
            _techAutoThrow = Config.Bind("TechDisc", "AutoThrow", true,
                "Release the disc in the game when a throw arrives from TechDisc: you throw the Tech Disc, the game throws the disc. Off = the numbers come from TechDisc but you release with the game's own controls. Only a throw inside the recent window releases, and only when the game is ready to throw.");
            _sideStep = Config.Bind("Controls", "SideStep", true,
                "Let Z and X step the player left or right of the aim they are holding: one press is one step, the step is taken over Controls.SideStepSeconds rather than as a jump, and the player stays there until the game moves them to the next lie. Off makes those keys do nothing and leaves the game's own lean-out controls the only ones.");
            _sideStepM = Config.Bind("Controls", "SideStepDistanceM", 1f,
                "How far one press steps, in Unity's metres (1 m is 3.3 ft). Press again to take another step in the same direction, or the other key to step back.");
            _sideStepSecs = Config.Bind("Controls", "SideStepSeconds", 0.45f,
                "How long a step takes. It is the difference between walking a step and appearing at the end of it.");
            _sideStepMaxM = Config.Bind("Controls", "SideStepMaxM", 5f,
                "How far from the lie a run of presses may ask to stand, either side. It is there so pressing the same key repeatedly cannot walk the player out of the playing area. The game has its own say about a position and can keep the player closer than this; what the panel and the log report is where the player actually stands.");

            SideStep.Enabled = _sideStep;
            SideStep.StepM = _sideStepM;
            SideStep.Seconds = _sideStepSecs;
            SideStep.MaxM = _sideStepMaxM;

            _harnessLaunch = Config.Bind("Debug", "LaunchOverrideInGameControls", false,
                "Harness only: let the Launch.Enabled override apply while the throw source is IN GAME CONTROLS. That is what the calibration runs measured (the four values from the config file, with the link off). Off by default: playing with the mouse or gamepad then throws exactly as the game ships, whatever Launch.Enabled and the Launch.* values say.");
            _techRecentWindowSec = Config.Bind("TechDisc", "RecentWindowSec", 120f,
                "How old a throw may be, in seconds counted against TechDisc's server time, to count as recent. The PC's own clock is never used for this.");
            _techTimeoutSec = Config.Bind("TechDisc", "RequestTimeoutSec", 95f,
                "Seconds a request may take before it is given up on. The API holds a new-throw wait for ~60 s, so this must be above that.");
            _techInvertHyzer = Config.Bind("TechDisc", "InvertHyzer", false,
                "Negate the hyzer angle the API reports before writing it. Tech Disc reports positive as hyzer; the game's own sign convention is what has to be matched, so this is for the first manual test to settle.");
            _techInvertSpin = Config.Bind("TechDisc", "InvertSpin", false,
                "Negate the spin the API reports. Tech Disc reports backspin as negative; the game's launchRPM sign is what has to be matched, so magnitude is used unless this is on.");
            _techDiscPresets = Config.Bind("TechDisc", "PullDiscPresets", true,
                "Fetch the disc presets once per connection, so the disc a throw was made with can be named in the log.");
            _techLogThrows = Config.Bind("TechDisc", "LogThrows", true,
                "Append each received throw as a JSON line to TechDiscInput\\techdisc-throws.jsonl in the game's data folder, timestamped by the server's clock.");
            _techThrowLog = Config.Bind("TechDisc", "ThrowLogFile", "",
                "Where that throw log goes. Empty = TechDiscInput\\techdisc-throws.jsonl in the game's own data folder. A path with a separator in it is taken against the game's working folder, which is how a test run is pointed at a scratch file instead.");

            TechDiscLink.Enabled = _techOn;
            TechDiscLink.BaseUrl = _techBaseUrl;
            TechDiscLink.TokenFile = _techTokenFile;
            TechDiscLink.ApplyThrowToLaunch = _techApplyToLaunch;
            TechDiscLink.RecentWindowSec = _techRecentWindowSec;
            TechDiscLink.RequestTimeoutSec = _techTimeoutSec;
            TechDiscLink.InvertHyzer = _techInvertHyzer;
            TechDiscLink.InvertSpin = _techInvertSpin;
            TechDiscLink.PullDiscNumbers = _techDiscPresets;
            TechDiscLink.LogThrows = _techLogThrows;
            TechDiscLink.ThrowLogFile = _techThrowLog;
            TechDiscLink.AutoThrow = _techAutoThrow;
            TechDiscLink.LaunchMode = _launchMode;

            StatusHud.TechOn = _techOn;
            StatusHud.LaunchOn = _tuneOn;
            StatusHud.HarnessLaunch = _harnessLaunch;
            StatusHud.ShowHud = _showHud;
            StatusHud.TechLaunchDeg = _launchDeg;
            StatusHud.KeepCourseAngle = _keepCourseAngle;
            StatusHud.LaunchMode = _launchMode;

            AngleLines.ShowLines = _showAngleLines;

            Log.LogInfo($"{PluginName} v{PluginVersion} awake (IL2CPP build, BepInEx 6)");

            var harmony = new Harmony(PluginGuid);
            // Patch each method by hand rather than PatchAll: a patch that does not bind
            // is otherwise invisible, and the calibration table depends on all four.
            Patch(harmony, typeof(InputHandler), nameof(InputHandler.OnPowerUp), typeof(InputProbe), nameof(InputProbe.OnPowerUpPostfix), null, null);
            Patch(harmony, typeof(InputHandler), nameof(InputHandler.OnDiscAngle), typeof(InputProbe), nameof(InputProbe.OnDiscAnglePostfix), null, null);
            Patch(harmony, typeof(PlayerBehaviour), nameof(PlayerBehaviour.ThrowDisc), typeof(InputProbe), nameof(InputProbe.ThrowDiscPostfix), null, null);
            Patch(harmony, typeof(DiscBehaviour), nameof(DiscBehaviour.Throw), typeof(InputProbe), nameof(InputProbe.DiscThrowPostfix), typeof(LaunchTuner), nameof(LaunchTuner.Prefix));
            Patch(harmony, typeof(Throw), nameof(Throw.ThrowComplete), typeof(InputProbe), nameof(InputProbe.ThrowCompletePostfix), null, null);
            Patch(harmony, typeof(InputLineVisuals), nameof(InputLineVisuals.OnPlayerStateChanged), null, null, typeof(VisualsGuard), nameof(VisualsGuard.Prefix));
            Log.LogInfo($"Harmony patches applied: {harmony.GetPatchedMethods().Count()}");

            _powerListener = (UnityAction<Vector2>)OnPowerInputChanged;
            InputHandler.onPowerInputChanged.AddListener(_powerListener);

            // An injected MonoBehaviour: Il2CppInterop builds the native side of the
            // type, Unity then calls Update() on it like any other component.
            ClassInjector.RegisterTypeInIl2Cpp<ScriptedThrow>();
            ClassInjector.RegisterTypeInIl2Cpp<TechDiscLink>();
            ClassInjector.RegisterTypeInIl2Cpp<StatusHud>();
            ClassInjector.RegisterTypeInIl2Cpp<AngleLines>();
            var go = new GameObject("TechDiscInput_PoC");
            GameObject.DontDestroyOnLoad(go);
            go.AddComponent<ScriptedThrow>();
            go.AddComponent<TechDiscLink>();
            go.AddComponent<StatusHud>();
            go.AddComponent<AngleLines>();
            Log.LogInfo("Hotkeys: F9 tap = UI pointer step, F9 hold = scripted throw; F10 tap = sample log, F10 hold = launch override; F12 tap = UI driver mode, F12 hold = game debug UI; Ctrl+F12 = the TechDisc link on/off, which is also the throw source");
            Log.LogInfo($"side step: Z steps left, X steps right of the aim you are holding, Backspace walks back to the lie. " +
                        $"One press is one step ({(_sideStepM != null ? _sideStepM.Value : 1f):0.##} m, {(_sideStepM != null ? _sideStepM.Value : 1f) * 3.28084:0.#} ft) taken over " +
                        $"{(_sideStepSecs != null ? _sideStepSecs.Value : 0.45f):0.00} s, and the player stays there - no holding, so the throw (yours, or a Tech Disc throw releasing itself) " +
                        $"leaves from that position. Up to {(_sideStepMaxM != null ? _sideStepMaxM.Value : 5f):0.##} m from the lie " +
                        $"(Controls.SideStepMaxM); {(_sideStep != null && _sideStep.Value ? "on" : "off")} (Controls.SideStep)");
            Log.LogInfo("THROW SOURCE: " + ThrowSourceName() + " - it is shown on screen too (Debug.ShowStatusHud)");
            Log.LogInfo($"TechDisc link: {(_techOn.Value ? "on" : "off")} (no requests while off); play token {TechDiscTokenStore.Describe(TechDiscTokenStore.ReadToken(TechDiscTokenStore.TokenPath(_techTokenFile.Value), out _))} " +
                        $"in {TechDiscTokenStore.TokenPath(_techTokenFile.Value)} - tools\\techdisc-token.ps1 shows and changes it");
            Log.LogInfo($"launch angle: {_launchMode.Value}, course tilt {(_keepCourseAngle.Value ? "kept" : "dropped, so it starts at 0")}; " +
                        $"the box on the left prints the game's angle, the Tech Disc's and the sum, " +
                        $"and {(_showAngleLines.Value ? "a dash at the crosshairs marks 0 degrees" : "the 0-degree dash is off (Debug.ShowAngleLines)")}");
            Log.LogInfo(WritesAtLaunch());
            Log.LogInfo("the base the launch angle is added to is the aim the game released the " +
                        "disc along, recorded at the release (PlayerBehaviour.ThrowDisc): the game " +
                        "re-points the aim holder around a throw and at the basket for the next " +
                        "lie, so a base read from that transform as the disc leaves the hand is the " +
                        "aim of wherever the player is standing then, not of the throw that flew");
            Log.LogInfo("a swing the game is putting with takes only a putt's numbers: a drive's " +
                        "numbers are never written onto a putt, whatever the throw source is");
        }

        /// <summary>
        /// What the launch seam does when this session starts, in the words the log and the
        /// panel use: writing, waiting for a Tech Disc throw to arm one, or keeping out of the
        /// game's throws altogether. A Launch.Enabled a test run left switched on is said
        /// plainly, because with the source on IN GAME CONTROLS it writes nothing - that is the
        /// state that used to change a throw made with a mouse, so it is worth reading off the
        /// first line rather than deducing from a config file.
        /// </summary>
        private static string WritesAtLaunch()
        {
            if (LaunchOverride.Writes(_techOn.Value, _harnessLaunch.Value, _tuneOn.Value, false, false))
                return "the mod writes on throws: the launch override is armed (Launch.Enabled, or a Tech Disc throw's numbers)";
            if (_techOn.Value)
                return "nothing armed yet: the game's own swing gives every throw its speed, spin, hyzer, nose and angle, " +
                       "until a Tech Disc throw arrives and arms its numbers" +
                       (_tuneOn.Value ? "" : " (Launch.Enabled is off)");
            return "the mod writes nothing on your throws: the source is IN GAME CONTROLS, so the game's own swing " +
                   "gives every throw its speed, spin, hyzer, nose and angle" +
                   (_tuneOn.Value
                       ? " - Launch.Enabled is on and Debug.LaunchOverrideInGameControls is off, so what the config file " +
                         "holds is not written: tools\\mod.cmd play-normal puts those keys back"
                       : " (Launch.Enabled is off)");
        }

        public override bool Unload()
        {
            var ev = InputHandler.onPowerInputChanged;
            if (ev != null && _powerListener != null) ev.RemoveListener(_powerListener);
            return base.Unload();
        }

        /// <summary>
        /// The one sentence that says what is throwing, used in the log, on screen and in
        /// the launch line, so a round's record says which source each throw came from.
        /// </summary>
        internal static string ThrowSourceName()
        {
            if (_techOn == null || !_techOn.Value) return "IN GAME CONTROLS";
            var write = _techApplyToLaunch != null && _techApplyToLaunch.Value;
            var auto = _techAutoThrow != null && _techAutoThrow.Value;
            return "TECH DISC" + (write ? "" : " (numbers read but not written)") +
                   (auto ? " (a throw releases the disc)" : " (released by your in-game swing)");
        }

        private void OnPowerInputChanged(Vector2 v)
        {
            if (_logSamples.Value)
                Log.LogInfo($"power input: ({v.x:0.000}, {v.y:0.000}) mag {v.magnitude:0.000}");
        }

        /// <summary>
        /// One patch, with the failure said out loud: on IL2CPP a patch that does not
        /// bind costs nothing at build time and simply never logs.
        /// </summary>
        private static void Patch(Harmony harmony, Type target, string method,
                                  Type postHolder, string postfix, Type preHolder, string prefix)
        {
            var m = AccessTools.Method(target, method);
            if (m == null)
            {
                Log.LogWarning($"no method {target.Name}.{method} in this build - not patched");
                return;
            }
            try
            {
                var post = postfix == null ? null : new HarmonyMethod(AccessTools.Method(postHolder, postfix));
                var pre = prefix == null ? null : new HarmonyMethod(AccessTools.Method(preHolder, prefix));
                harmony.Patch(m, pre, post);
                Log.LogInfo($"patched {target.Name}.{method} with {(prefix != null ? prefix : "")}{(prefix != null && postfix != null ? " + " : "")}{postfix ?? ""}");
            }
            catch (Exception e)
            {
                Log.LogError($"patching {target.Name}.{method} failed: {e.Message}");
            }
        }

        [HarmonyPatch]
        internal static class InputProbe
        {
            [HarmonyPatch(typeof(InputHandler), nameof(InputHandler.OnPowerUp))]
            internal static void OnPowerUpPostfix()
            {
                Log.LogInfo("hook: InputHandler.OnPowerUp fired (gamepad/mouse power action)");
            }

            [HarmonyPatch(typeof(InputHandler), nameof(InputHandler.OnDiscAngle))]
            internal static void OnDiscAnglePostfix()
            {
                Log.LogInfo("hook: InputHandler.OnDiscAngle fired (hyzer/angle action)");
            }

            [HarmonyPatch(typeof(PlayerBehaviour), nameof(PlayerBehaviour.ThrowDisc))]
            internal static void ThrowDiscPostfix(UnityEngine.Vector3 throwingDirection, float noseAngle, float hyzerAngle, ThrowPenalty throwPenalty)
            {
                // The aim this disc is on its way with, recorded here and read back at
                // DiscBehaviour.Throw: this is the moment the game decided where the disc goes,
                // and the only moment that a throw's aim can be read from the game's own vector.
                LaunchState.RecordReleaseAim(throwingDirection);
                Log.LogInfo($"hook: PlayerBehaviour.ThrowDisc dir={throwingDirection} " +
                            $"aim={StatusHud.Deg((float)AngleProjection.ElevationDeg(throwingDirection.x, throwingDirection.y, throwingDirection.z))} " +
                            $"nose={noseAngle:0.00} hyzer={hyzerAngle:0.00} " +
                            $"lineDeviation={throwPenalty.lineAimdeviationPercentage:0.00} runupDeviation={throwPenalty.runupDeviationPercentage:0.00}");
            }

            // The launch state the rigid body actually receives. This is the row a
            // TechDisc calibration table is built from: one line per throw.
            [HarmonyPatch(typeof(DiscBehaviour), nameof(DiscBehaviour.Throw))]
            internal static void DiscThrowPostfix(Throw t)
            {
                if (t == null) return;
                // Where the disc left from, and the side step the player stood at when it
                // left: the two together are how a shifted position is read back from a throw,
                // because a drift line measures the flight against the aim line from the start
                // and so cannot see a start that moved.
                var sp = t.startPosition;
                var step = SideStep.ReleaseText();
                Log.LogInfo($"launch: mph={t.launchSpeed:0.0} rpm={t.launchRPM:0.0} " +
                            $"hyzer={t.initialHyzerAngle:0.0} nose={t.initialNoseAngle:0.0} " +
                            $"oatTorque={t.throwPenalties.offAxisTorque:0.00} elev={ElevationDeg(t):0.0} " +
                            $"putt={t.isPutt} forehand={t.forehand} lefty={t.lefty} disc={DiscName(t)} " +
                            $"source={LaunchState.Source} " +
                            $"start=({sp.x:0.0}, {sp.y:0.0}, {sp.z:0.0})" +
                            (step == null ? "" : $" sidestep={step}"));
            }

            /// <summary>
            /// The other half of the row: where the throw actually ended. The launch
            /// line says the four values were written; this says the flight they caused
            /// is not the flight the game would have thrown. Unity units are metres
            /// here - the HUD prints feet, so both are logged.
            /// </summary>
            [HarmonyPatch(typeof(Throw), nameof(Throw.ThrowComplete))]
            internal static void ThrowCompletePostfix(Throw __instance, Vector3 endPosition, bool isInsideBasket)
            {
                if (__instance == null) return;
                try
                {
                    float m = __instance.distance;
                    Log.LogInfo($"throw landed: distance={m:0.0} m ({m * 3.28084:0.0} ft) " +
                                $"basket={isInsideBasket} putt={__instance.isPutt} " +
                                $"penalized={__instance.wasPenalized} duration={__instance.duration:0.0}s " +
                                $"disc={DiscName(__instance)} source={LaunchState.Source}");
                    // Which way the disc left the aim line. The launch line says a hyzer
                    // angle was written; this says which side it actually curved to, which
                    // is the only way to know the sign convention matches the Tech Disc's.
                    var drift = LateralDriftFt(__instance, endPosition);
                    if (drift != null) Log.LogInfo(drift);
                }
                catch (Exception e)
                {
                    Log.LogWarning($"could not read the finished throw: {e.Message}");
                }
            }
        }

        /// <summary>
        /// The shipped game draws the throw's input lines through this subscriber and
        /// indexes a list only a real swing fills, so a state change that arrives without
        /// one (our scripted throw) throws inside the subscriber and aborts ThrowDisc.
        /// Skipping it is the only way a scripted release gets through; it costs the
        /// on-screen input lines and nothing else.
        /// </summary>
        [HarmonyPatch]
        internal static class VisualsGuard
        {
            [HarmonyPatch(typeof(InputLineVisuals), nameof(InputLineVisuals.OnPlayerStateChanged))]
            internal static bool Prefix()
            {
                return _skipLineVisuals == null || !_skipLineVisuals.Value;
            }
        }

        /// <summary>
        /// Route C: rewrite the launch state right before the disc is released.
        /// DiscBehaviour.Throw(Throw, ulong) is public and receives the Throw object
        /// that the flight code then reads (velocity from launchSpeed + direction, spin
        /// from launchRPM, orientation from initialHyzerAngle / initialNoseAngle, wobble
        /// from throwPenalties.offAxisTorque), so a prefix here is the one place that
        /// covers all of them. The proxy assemblies expose those internal fields as
        /// public properties, so they are written directly.
        /// ThrowPenalty is a value type, so it is copied out, edited and written back.
        /// </summary>
        [HarmonyPatch]
        internal static class LaunchTuner
        {
            [HarmonyPatch(typeof(DiscBehaviour), nameof(DiscBehaviour.Throw))]
            [HarmonyPriority(Priority.High)]
            internal static void Prefix(Throw t)
            {
                if (t == null) return;

                // The aim this disc was released along, recorded when the game called
                // PlayerBehaviour.ThrowDisc: that call is the moment the game decides where the
                // disc goes, and the vector it hands over is the one the Throw was built from.
                // Taken here, before anything decides whether the mod touches this disc, so a
                // record describes the disc leaving now and never a disc that comes after it.
                // The aim holder is not such a record - the game drives that transform from its
                // own aim state, so a pitch put into it is gone by the release (measured on the
                // shipped build: held at +15 degrees, the game still released along +0.2 degrees),
                // and once the disc is gone the game turns the holder to the next lie, where its
                // pitch is the basket's rather than a shot's. A read taken there is the number a
                // person sees jump at the moment of the throw, and Add mode puts whatever base it
                // is given under the disc - so the base is this record, not a read.
                float releaseAim;
                UnityEngine.Vector3 releaseDir;
                var hasRelease = LaunchState.TakeReleaseAim(out releaseAim, out releaseDir);
                if (hasRelease)
                {
                    // The box and the dash say the aim this disc left with, for as long as it is
                    // in the air, so the number on the screen is the number on the disc.
                    LaunchState.AimPitchDeg = releaseAim;
                    LaunchState.AimDirWorld = releaseDir;
                }

                var techOn = _techOn != null && _techOn.Value;
                var harness = _harnessLaunch != null && _harnessLaunch.Value;
                var tuneOn = _tuneOn != null && _tuneOn.Value;
                var putting = t.isPutt;
                // A putt swing takes a putt's numbers and refuses a drive's: the game says
                // which swing this is, and the throw the link brought back says which of the
                // two it is.
                var armedIsPutt = TechDiscThrowState.IsPutt;

                // The throw source decides whether the mod touches this disc at all. With it
                // on IN GAME CONTROLS the person is throwing with the mouse or gamepad, and
                // the game's own launch state stands whatever the config file holds - which is
                // the rule that puts a putt back in the game's own hands.
                if (!LaunchOverride.Writes(techOn, harness, tuneOn, putting, armedIsPutt))
                {
                    LaunchState.Source = "game controls";
                    LaunchState.ThrownThrowId = null;
                    if (LaunchOverride.Armed)
                    {
                        Log.LogInfo($"throw source is the game's controls: techdisc throw " +
                                    $"{LaunchOverride.ThrowId ?? "?"} is read, not thrown, and the game's " +
                                    "own launch state throws this disc");
                        LaunchOverride.Clear();
                        TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenSource);
                    }
                    return;
                }

                // The game is putting and the Tech Disc reported a drive: the game's own short
                // throw stands, its speed coming from the distance to the basket, and what was
                // armed is dropped rather than carried to the next disc.
                if (LaunchOverride.LeftToTheGame(putting, armedIsPutt))
                {
                    LaunchState.Source = "game controls";
                    LaunchState.ThrownThrowId = null;
                    if (LaunchOverride.Armed)
                    {
                        Log.LogInfo($"putt: the game's own putt throws - the numbers from techdisc throw " +
                                    $"{LaunchOverride.ThrowId ?? "?"} were dropped, nothing was written");
                        LaunchOverride.Clear();
                        TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenPutt);
                    }
                    return;
                }

                var armed = LaunchOverride.Armed;
                LaunchState.Source = ThrowSourceLabel(armed);
                // Which registered Tech Disc throw this disc is leaving with, so the panel can
                // say "these numbers flew" rather than "these numbers are armed".
                LaunchState.ThrownThrowId = armed ? LaunchOverride.ThrowId : null;

                // What the disc leaves with: the armed throw's value where it reported one,
                // the config value otherwise (the config is the harness's instrument, and an
                // armed throw never writes into the file that holds it).
                var nose = LaunchOverride.Effective(LaunchOverride.NoseAngle, _noseDeg.Value);
                var hyzer = LaunchOverride.Effective(LaunchOverride.HyzerAngle, _hyzerDeg.Value);
                var speedMph = LaunchOverride.Effective(LaunchOverride.SpeedMph, _speedMph.Value);
                var spinRpm = LaunchOverride.Effective(LaunchOverride.SpinRpm, _spinRpm.Value);
                var launchDeg = LaunchOverride.Effective(LaunchOverride.LaunchAngle, _launchDeg.Value);
                // Wobble is never armed: the API's wobble is not the game's off-axis torque,
                // which the game derives from the swing's accuracy.
                var oat = _oatTorque.Value;

                var changed = "";
                if (nose != float.MinValue)
                {
                    t.initialNoseAngle = nose;
                    changed += $" nose->{nose:0.0}";
                }
                if (hyzer != float.MinValue)
                {
                    t.initialHyzerAngle = hyzer;
                    changed += $" hyzer->{hyzer:0.0}";
                }
                // The game builds its own elevation into direction before this prefix runs
                // (aim pitch + PlayerDrive.launchAngleModifier), so the angle it started with
                // is read back out of the vector and the Tech Disc's angle is added to it. Both
                // are in the one convention - degrees above the horizontal, up positive - which
                // is what makes the aim add rather than subtract: aiming uphill raises the
                // release, aiming downhill lowers it. (The game's own aim angle is the aim
                // holder's local euler x, which runs the other way round; StatusHud.LiveAim
                // reads the pitch off the direction the disc flies along instead.)
                var gameElev = ElevationDeg(t);
                // The base the Tech Disc's angle is added to is that release aim when the record
                // stands behind this disc. With none - a disc the game threw on its own, with no
                // PlayerBehaviour.ThrowDisc call to record - the aim in hand stands, and when no
                // player is in the scene there is no aim at all, so the elevation the game built
                // into this direction stands (the NaN path below).
                var aim = hasRelease ? releaseAim : LaunchState.AimPitchDeg;
                var courseMod = float.IsNaN(aim) ? float.NaN : gameElev - aim;
                LaunchState.GameElevDeg = gameElev;
                LaunchState.CourseModDeg = courseMod;
                LaunchState.TechDeg = launchDeg == float.MinValue ? float.NaN : launchDeg;

                if (launchDeg != float.MinValue)
                {
                    bool replace = _launchMode != null &&
                                   _launchMode.Value.Trim().StartsWith("Replace", StringComparison.OrdinalIgnoreCase);
                    // The base the Tech Disc's angle is added to: the aim the player is
                    // holding (up positive, 0 = level), or that plus what the game adds on this
                    // hole. The same base the panel's angle line and the dash on the view print.
                    float base_ = float.IsNaN(aim) ? gameElev
                              : (_keepCourseAngle != null && _keepCourseAngle.Value ? aim + courseMod : aim);
                    float total = replace ? launchDeg : base_ + launchDeg;
                    t.direction = WithElevation(t.direction, total);
                    LaunchState.TotalDeg = total;
                    changed += $" elev->{total:0.0}" +
                               (replace ? $" (replace: tech {launchDeg:0.0})"
                                        : $" (game {base_:0.0} + tech {launchDeg:0.0})") +
                               (float.IsNaN(courseMod) ? "" : $", course tilt {courseMod:0.0} " +
                                 (_keepCourseAngle != null && _keepCourseAngle.Value ? "kept" : "dropped"));
                }
                bool speedWasOverridden = false;
                if (speedMph != float.MinValue)
                {
                    t.launchSpeed = speedMph;
                    speedWasOverridden = true;
                    changed += $" mph->{speedMph:0.0}";
                }
                else if (Math.Abs(_speedScale.Value - 1f) > 1e-4f)
                {
                    t.launchSpeed = t.launchSpeed * _speedScale.Value;
                    speedWasOverridden = true;
                    changed += $" mph*{_speedScale.Value:0.00}";
                }
                if (spinRpm != float.MinValue)
                {
                    t.launchRPM = spinRpm;
                    changed += $" rpm->{spinRpm:0.0}";
                }
                else if (speedWasOverridden)
                {
                    // The game welds spin to speed - PlayerDrive takes launchRPM from
                    // Huckit.MPHtoRPM of the throw's own mph (measured: 53.1 mph ->
                    // 1079.3 RPM, i.e. the 20.3 RPM per mph the demo's formula gives).
                    // Writing the speed over without that leaves the spin of a
                    // different throw, so the four values would not describe this one.
                    var welded = SpeedToRpm(t.launchSpeed);
                    if (welded != float.MinValue)
                    {
                        t.launchRPM = welded;
                        changed += $" rpm->{welded:0.0} (welded to mph)";
                    }
                }
                if (oat != float.MinValue)
                {
                    var p = t.throwPenalties;
                    p.offAxisTorque = oat;
                    t.throwPenalties = p;
                    changed += $" oat->{oat:0.00}";
                }
                if (changed.Length > 0)
                    Log.LogInfo("launch override:" + changed + " [source: " + LaunchState.Source + "]");

                // The armed throw flew. Its numbers are not the next swing's: with AutoThrow
                // off, the person's following swing is their own unless a new throw arrives.
                if (armed) LaunchOverride.Clear();
            }

            /// <summary>
            /// Which launch state this throw is leaving with, said the same way in the log,
            /// on screen and in the launch line: the Tech Disc throw that armed the values,
            /// the config file, or nothing at all.
            /// </summary>
            private static string ThrowSourceLabel(bool armed)
            {
                if (armed) return "techdisc throw " + (LaunchOverride.ThrowId ?? "?");
                if (_tuneOn == null || !_tuneOn.Value) return "game controls";
                // Only the harness key lets the config through with the source off, so the
                // line says which of the two is writing.
                if (_techOn == null || !_techOn.Value) return "launch override (config, harness key)";
                // The override is on but nothing is armed - no config value - so the game's
                // own swing is what the disc leaves with, and the line says so rather than
                // naming an override that writes nothing.
                return AnyConfigValueArmed() ? "launch override (config)" : "game controls";
            }

            /// <summary>Whether the config file holds anything the prefix could write: a
            /// launch value, or a speed scale away from 1. A Tech Disc throw's numbers are
            /// not in the file - they are in LaunchOverride.</summary>
            private static bool AnyConfigValueArmed() =>
                _noseDeg.Value != float.MinValue || _hyzerDeg.Value != float.MinValue ||
                _speedMph.Value != float.MinValue || _spinRpm.Value != float.MinValue ||
                _launchDeg.Value != float.MinValue || _oatTorque.Value != float.MinValue ||
                Math.Abs(_speedScale.Value - 1f) > 1e-4f;

            /// <summary>
            /// The game's own speed-to-spin weld, so an overridden speed gets the spin
            /// the game would have given it. If the call is not available in a later
            /// build the throw keeps the RPM the game computed, which is the pre-existing
            /// behaviour rather than a guess at the constant.
            /// </summary>
            private static float SpeedToRpm(float mph)
            {
                try
                {
                    return global::Huckit.Huckit.MPHtoRPM(mph);
                }
                catch (Exception e)
                {
                    Log.LogWarning($"Huckit.MPHtoRPM unavailable ({e.Message}); keeping the game's RPM");
                    return float.MinValue;
                }
            }

            /// <summary>
            /// The same aim, tilted to a given elevation, as a unit vector: the game
            /// reads elevation out of direction.y, and there is no separate field for it.
            /// The arithmetic is AngleProjection's, shared with the 0-degree line on screen,
            /// so the line on the view and the vector on the disc cannot disagree. (The
            /// proxies have no Mathf.Deg2Rad, so the trigonometry is System.Math there too.)
            /// </summary>
            public static UnityEngine.Vector3 WithElevation(UnityEngine.Vector3 d, float deg)
            {
                AngleProjection.WithElevation(d.x, d.y, d.z, deg, out double x, out double y, out double z);
                return new UnityEngine.Vector3((float)x, (float)y, (float)z);
            }
        }

        /// <summary>
        /// Where the throw ended relative to the aim line it left along: how far past the
        /// lie, and how far to the left or right of that line. Unity units are metres, so
        /// both are reported in feet, as the HUD does.
        /// </summary>
        private static string LateralDriftFt(Throw t, Vector3 endPosition)
        {
            var d = t.direction;
            var flat = new Vector3(d.x, 0f, d.z);
            if (flat.sqrMagnitude < 1e-8f) return null;
            flat = flat.normalized;
            var right = Vector3.Cross(Vector3.up, flat);   // Unity: Cross(up, forward) = right
            var off = endPosition - t.startPosition;
            float along = Vector3.Dot(off, flat) * 3.28084f;
            float lat = Vector3.Dot(off, right) * 3.28084f;
            return $"drift: {Mathf.Abs(lat):0.0} ft {(lat >= 0f ? "right" : "left")} of the aim line, {along:0.0} ft along it";
        }

        public static float ElevationDeg(Throw t)
        {
            var d = t.direction;
            var e = AngleProjection.ElevationDeg(d.x, d.y, d.z);
            return double.IsNaN(e) ? 0f : (float)e;
        }

        public static string DiscName(Throw t)
        {
            var disc = t.disc;
            return (disc != null && disc.Mold != null) ? disc.Mold.moldName : "?";
        }

        /// <summary>
        /// Frame loop: reads the hotkeys, and fires the scripted throw.
        /// </summary>
        public class ScriptedThrow : MonoBehaviour
        {
            private enum Phase { Idle, Windup, Flick, Release }

            private Phase _phase = Phase.Idle;
            private float _t;
            private int _samples;
            private bool _frameLogged;

            private const float WindupDuration = 0.30f;   // stick slides to -Y
            private const float FlickDuration = 0.14f;    // stick snaps to +Y

            // -1 means released; otherwise seconds the key has been held. Tap vs hold is
            // the only way to get two actions out of the three keys this game accepts.
            private const float HoldThreshold = 0.6f;
            private float _held9 = -1f, _held10 = -1f, _held12 = -1f;

            private bool _uiMode;
            private bool _ctrlOn12;
            // The side step's keys, edge-detected: Z left, X right, Backspace back to the lie.
            private bool _zWasDown, _xWasDown, _backWasDown;
            private string _uiScene = "";
            private readonly List<UnityEngine.UI.Button> _uiButtons = new List<UnityEngine.UI.Button>();
            private readonly List<string> _uiPaths = new List<string>();
            private int _uiIndex;

            // The one frame loop the TechDisc link asks for a release, so a throw that
            // arrives over the network can release the disc the same way a key does.
            internal static ScriptedThrow Current;

            // Il2CppInterop calls this constructor when IL2CPP instantiates the type.
            public ScriptedThrow(IntPtr ptr) : base(ptr) { Current = this; }

            /// <summary>
            /// Release a disc because a Tech Disc throw arrived. Only when the game is on a
            /// hole and ready to throw, and only when no disc is already in flight: a throw
            /// that lands while the player is between lies must not fire into a menu or
            /// into a flight that is already going.
            /// </summary>
            internal static void ReleaseForTechDiscThrow(string throwId)
            {
                var s = Current;
                if (s == null) { Log.LogWarning("techdisc: no frame loop component, so the throw could not be released"); return; }
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                if (player == null)
                {
                    Log.LogInfo($"techdisc throw {throwId}: no PlayerBehaviour in the scene, so nothing was released (the numbers are armed for the next throw)");
                    return;
                }
                if (player.playerState != PlayerState.ReadyToThrow && player.playerState != PlayerState.RunupOngoing)
                {
                    Log.LogInfo($"techdisc throw {throwId}: the player is {player.playerState}, not ready to throw, so nothing was released");
                    return;
                }
                var disc = UnityEngine.Object.FindAnyObjectByType<DiscBehaviour>();
                if (disc != null && disc.IsThrown)
                {
                    Log.LogInfo($"techdisc throw {throwId}: a disc is already in flight, so nothing was released");
                    return;
                }
                if (s._phase != Phase.Idle)
                {
                    Log.LogInfo($"techdisc throw {throwId}: a swing is already running, so nothing was released");
                    return;
                }
                Log.LogInfo($"techdisc throw {throwId}: releasing the disc in the game with these numbers");
                s._phase = Phase.Windup;
                s._t = 0f;
                s._samples = 0;
            }

            private void Update()
            {
                var kb = Keyboard.current;
                // One line the first time Unity calls us: proof the injected component
                // really is in the player loop, and whether the game has a keyboard.
                if (!_frameLogged)
                {
                    _frameLogged = true;
                    Log.LogInfo($"frame loop running: Update on {name}, delta={Time.deltaTime:0.000}s, " +
                                $"Keyboard.current={(kb == null ? "null" : "ready")}");
                }
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                if (kb != null)
                {
                    // Fraps on this machine emits a bare F9 of its own, so a tap of F9
                    // outside UI mode does nothing; a hold is the deliberate throw.
                    Track(kb.f9Key, ref _held9,
                        () => { if (_uiMode) StepUi(); else Log.LogInfo("F9 tap ignored - hold F9 >= 0.6 s to throw"); },
                        () => { if (player != null) Fire(); else Log.LogInfo("F9 held: no PlayerBehaviour in the scene, nothing to throw"); });

                    Track(kb.f10Key, ref _held10,
                        () =>
                        {
                            if (_uiMode) ClickUi(_uiIndex);
                            else
                            {
                                _logSamples.Value = !_logSamples.Value;
                                Log.LogInfo($"power-sample logging: {(_logSamples.Value ? "on" : "off")}");
                            }
                        },
                        () =>
                        {
                            _tuneOn.Value = !_tuneOn.Value;
                            Log.LogInfo($"launch override: {(_tuneOn.Value ? "on" : "off")} " +
                                        (_techOn != null && _techOn.Value ? ""
                                         : (_harnessLaunch != null && _harnessLaunch.Value ? "(the source is IN GAME CONTROLS, and Debug.LaunchOverrideInGameControls lets it apply) "
                                            : "(the source is IN GAME CONTROLS, so it changes nothing: Debug.LaunchOverrideInGameControls is the harness switch) ")) +
                                        $"(mph={_speedMph.Value}, hyzer={_hyzerDeg.Value}, nose={_noseDeg.Value}, " +
                                        $"elev={_launchDeg.Value}, rpm={_spinRpm.Value}, oat={_oatTorque.Value}, " +
                                        $"speedScale={_speedScale.Value}; launch angle mode={_launchMode.Value}, " +
                                        $"course angle kept={_keepCourseAngle.Value})");
                        });

                    // Ctrl held at any point during the F12 press decides what its release
                    // does, the tap and the hold alike. It is latched rather than read on the
                    // release frame, because a key sent by SendKeys (or a person who lets go
                    // of Ctrl first) can release Ctrl a frame before F12.
                    var ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                    if (kb.f12Key.isPressed && ctrl) _ctrlOn12 = true;
                    Track(kb.f12Key, ref _held12,
                        () => { var c = _ctrlOn12; _ctrlOn12 = false; if (c) ToggleTechDisc(); else ToggleUiMode(); },
                        () => { var c = _ctrlOn12; _ctrlOn12 = false; if (c) ToggleTechDisc(); else ToggleDebugUI(); });

                    if (kb.f9Key.isPressed && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && player != null) Fire();

                    // The side step. One press, one step: these are edge-detected rather than
                    // read as held, which is the whole point of the control - a Tech Disc throw
                    // arrives while nobody is holding anything, so a position you have to hold
                    // a key to keep is a position you cannot throw from.
                    Press(kb.zKey, ref _zWasDown, () => SideStep.Step(player, -1));
                    Press(kb.xKey, ref _xWasDown, () => SideStep.Step(player, +1));
                    Press(kb.backspaceKey, ref _backWasDown, () => SideStep.Back(player));
                }

                SideStep.Tick(player, Time.deltaTime);

                if (_phase != Phase.Idle) Step();
            }

            /// <summary>
            /// One action per press, on the frame the key goes down. A key held out is one
            /// step, not a march: the press edge is what a tap means.
            ///
            /// wasPressedThisFrame is the point: a tap that begins and ends between two frames
            /// is invisible to isPressed on both of them, and an injected key is exactly that -
            /// measured here, a bare Backspace press produced nothing while the mod read only
            /// isPressed. The device's own record of what it saw since the last update is what
            /// makes a tap a tap. isPressed still catches a key that is down on this frame and
            /// was seen going down, so a press fires once, not twice.
            /// </summary>
            private void Press(UnityEngine.InputSystem.Controls.KeyControl key, ref bool wasDown, Action onTap)
            {
                var down = key.isPressed;
                if (key.wasPressedThisFrame || (down && !wasDown)) onTap();
                wasDown = down;
            }

            /// <summary>
            /// A stick-shaped swing pushed through the game's own input entry point,
            /// InputHandler.SubmitPowerInput - the method its InputAction callbacks call.
            /// Invoking InputHandler.onPowerInputChanged instead was measured on the
            /// shipped build: the samples reached the listeners and the game never threw,
            /// because the release is an InputAction callback that cannot be raised from
            /// outside the input system.
            /// </summary>
            private void Step()
            {
                _t += Time.deltaTime;
                Vector2 v;

                if (_phase == Phase.Windup)
                {
                    float k = Mathf.Clamp01(_t / WindupDuration);
                    v = new Vector2(0f, -0.85f * k);
                    if (k >= 1f) { _phase = Phase.Flick; _t = 0f; }
                }
                else
                {
                    float k = Mathf.Clamp01(_t / FlickDuration);
                    v = new Vector2(0f, Mathf.Lerp(-0.85f, 0.95f, k));
                    if (k >= 1f) _phase = Phase.Release;
                }

                _samples++;
                InputHandler.SubmitPowerInput(v, (double)Time.time);

                if (_phase != Phase.Release) return;

                InputHandler.SubmitPowerInput(Vector2.zero, (double)Time.time);
                _phase = Phase.Idle;
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                float now = player != null ? player.GetCurrentThrowingPower() : 0f;
                Log.LogInfo($"swing emitted: {_samples} samples, player power {now:0.00}");
                _samples = 0;
                if (player != null) Release(player);
            }

            /// <summary>
            /// Tap/hold discrimination: fires exactly one action per press, on key up.
            /// </summary>
            private void Track(UnityEngine.InputSystem.Controls.KeyControl key, ref float held, Action onTap, Action onHold)
            {
                if (key.isPressed)
                    held = held < 0f ? 0f : held + Time.deltaTime;
                else if (held >= 0f)
                {
                    if (held >= HoldThreshold) onHold(); else onTap();
                    held = -1f;
                }
            }

            /// <summary>
            /// Turn the TechDisc link on or off without leaving the game, for the manual
            /// testing it is meant for. Off stops its requests and aborts the one in flight.
            /// </summary>
            private void ToggleTechDisc()
            {
                if (_techOn == null) return;
                _techOn.Value = !_techOn.Value;
                // Switching back to the game's controls takes the armed numbers off the disc
                // at once, rather than waiting for the link's own stop on the next frame.
                if (!_techOn.Value) LaunchOverride.Clear();
                Log.LogInfo($"THROW SOURCE is now {ThrowSourceName()} " +
                            $"(link: {(_techOn.Value ? "on" : "off")}; throw numbers onto the launch override: " +
                            $"{(_techApplyToLaunch.Value ? "on" : "off")}; a throw releases the disc: " +
                            $"{(_techAutoThrow != null && _techAutoThrow.Value ? "on" : "off")}; " +
                            $"recent window {(_techRecentWindowSec != null ? _techRecentWindowSec.Value : 120f):0.#} s against TechDisc's clock)");
            }

            private void ToggleUiMode()
            {
                if (!_uiMode && !_uiDriver.Value)
                {
                    Log.LogWarning("UI driver is off (Debug.EnableUIDriver = false); it is a harness feature");
                    return;
                }
                _uiMode = !_uiMode;
                Log.LogInfo($"UI driver mode: {(_uiMode ? "on" : "off")}");
                if (_uiMode)
                {
                    // Screens switch inside one scene, so turning the mode on always
                    // re-reads what is actually on screen right now.
                    _uiScene = null;
                    DumpButtons();
                }
            }

            /// <summary>
            /// Every UGUI button Unity has in the loaded scenes, with its hierarchy path.
            /// The list is what the pointer walks; it is rebuilt when the scene changes.
            /// </summary>
            private void DumpButtons()
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (scene.name != _uiScene || _uiButtons.Count == 0)
                {
                    _uiScene = scene.name;
                    _uiButtons.Clear();
                    _uiPaths.Clear();
                    _uiIndex = 0;
                    foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                    {
                        if (b == null) continue;
                        _uiButtons.Add(b);
                        _uiPaths.Add(PathOf(b) + RectOf(b));
                    }
                    Log.LogInfo($"scene '{scene.name}': {_uiButtons.Count} buttons");
                    for (int i = 0; i < _uiPaths.Count; i++)
                        Log.LogInfo($"button[{i}] {_uiPaths[i]}");
                }
                if (_uiButtons.Count > 0)
                    Log.LogInfo($"UI pointer: [{_uiIndex}/{_uiButtons.Count - 1}] {_uiPaths[_uiIndex]}");
            }

            private void StepUi()
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != _uiScene) DumpButtons();
                if (_uiButtons.Count == 0) DumpButtons();
                if (_uiButtons.Count == 0) return;
                _uiIndex = (_uiIndex + 1) % _uiButtons.Count;
                Log.LogInfo($"UI pointer: [{_uiIndex}/{_uiButtons.Count - 1}] {_uiPaths[_uiIndex]}");
            }

            /// <summary>
            /// Press the button Unity would press. onClick is the same UnityEvent the
            /// pointer click invokes, so the menu code cannot tell the difference.
            /// </summary>
            private void ClickUi(int i)
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != _uiScene) DumpButtons();
                if (_uiButtons.Count == 0) DumpButtons();
                if (i < 0 || i >= _uiButtons.Count) { Log.LogWarning($"UI pointer {i} is out of range"); return; }
                var b = _uiButtons[i];
                if (b == null || !b.gameObject.activeInHierarchy || !b.interactable)
                {
                    Log.LogWarning($"button[{i}] {_uiPaths[i]} is not clickable right now");
                    return;
                }
                b.onClick.Invoke();
                Log.LogInfo($"UI click: [{i}] {_uiPaths[i]}");
            }

            /// <summary>
            /// Where the button sits, in the same pixels a screenshot of the window's
            /// client area shows - that is what makes the dump and the picture agree.
            /// </summary>
            private static string RectOf(UnityEngine.Component c)
            {
                var rt = c.GetComponent<UnityEngine.RectTransform>();
                if (rt == null) return "";
                var p = rt.position;
                var s = rt.sizeDelta;
                // Unity's screen Y runs bottom-up; screenshots are measured from the
                // top, so the printed Y is already in screenshot pixels.
                return $"  @({p.x:0},{UnityEngine.Screen.height - p.y:0}) {s.x:0}x{s.y:0}";
            }

            private static string PathOf(UnityEngine.Component c)
            {
                var t = c.transform;
                var path = "";
                while (t != null)
                {
                    path = string.IsNullOrEmpty(path) ? t.name : t.name + "/" + path;
                    t = t.parent;
                }
                return path;
            }

            private void ToggleDebugUI()
            {
                // The shipped game keeps MetricsUI (launch speed / RPM / hyzer / nose /
                // input count) switched off; the controller that owns it is public.
                var v = UnityEngine.Object.FindAnyObjectByType<Assets._DEV.MainMenuUI.Navigation.InGameViewController>();
                if (v == null)
                {
                    Log.LogWarning("no InGameViewController in the scene - debug UI not available yet");
                    return;
                }
                v.ToggleDebugUI();
                Log.LogInfo("debug UI toggled");
            }

            /// <summary>
            /// Start the swing. One throw per hold; a second hold while the swing is
            /// running is ignored.
            /// </summary>
            private void Fire()
            {
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                if (player == null)
                {
                    Log.LogInfo("no PlayerBehaviour in the scene - not on a hole");
                    return;
                }
                if (_phase != Phase.Idle) return;

                _phase = Phase.Windup;
                _t = 0f;
                _samples = 0;
                Log.LogInfo("scripted throw: swing started");
            }

            /// <summary>
            /// The release, after the swing. The game's own release trigger is its
            /// InputAction callback (InputHandler.OnPowerUp), which cannot be raised from
            /// outside, so the release is the public seam it calls instead:
            /// PlayerBehaviour.ThrowDisc, with the player's power set first. The patched
            /// DiscBehaviour.Throw then logs what the physics received.
            /// </summary>
            private void Release(PlayerBehaviour player)
            {
                float power = Mathf.Clamp01(_scriptPower.Value);
                player.SetThrowingPower(power);

                if (_scriptMethod.Value.Equals("Swing", StringComparison.OrdinalIgnoreCase))
                {
                    // Measured on the shipped build: the submitted swing makes the game
                    // call ThrowDisc itself, from its own InputAction callback. Nothing
                    // else is needed, and calling it as well throws twice.
                    Log.LogInfo("release left to the game - the swing is the trigger");
                    ReportThrow(player);
                    return;
                }

                if (_scriptMethod.Value.Equals("TestThrow", StringComparison.OrdinalIgnoreCase))
                {
                    player.TestThrow();
                    Log.LogInfo($"release via TestThrow, power={power:0.00}");
                    ReportThrow(player);
                    return;
                }

                var penalty = new ThrowPenalty(0f, 0f);
                penalty.offAxisTorque = _oatTorque.Value == float.MinValue ? 0f : _oatTorque.Value;
                float nose = _noseDeg.Value == float.MinValue ? 0f : _noseDeg.Value;
                // GetDirectionToBasket is a raw offset; the game's own release passes a
                // unit vector, so normalize before imitating it.
                var dir = player.GetDirectionToBasket();
                if (dir.sqrMagnitude > 1e-6f) dir = dir.normalized;

                player.ThrowDisc(dir, nose, 0f, penalty);
                Log.LogInfo($"release via ThrowDisc: power={power:0.00} nose={nose:0.0} " +
                            $"dir=({dir.x:0.00}, {dir.y:0.00}, {dir.z:0.00}) powerAfter={player.GetCurrentThrowingPower():0.00}");
                ReportThrow(player);
            }

            /// <summary>
            /// Did the game actually take the throw: the disc's own flag and the throw
            /// object it built. Reads the same state the calibration table is taken from.
            /// </summary>
            private void ReportThrow(PlayerBehaviour player)
            {
                var disc = UnityEngine.Object.FindAnyObjectByType<DiscBehaviour>();
                var t = player.GetLatestThrow();
                var pp = player.transform.position;
                var dp = disc == null ? Vector3.zero : disc.transform.position;
                // The player's spot and the disc's, at the moment the game took the throw:
                // they are not the same spot, and which one the flight starts from is the whole
                // question about a side step, so both are printed rather than assumed.
                Log.LogInfo($"after the call: disc={(disc == null ? "none" : disc.name)} " +
                            $"isThrown={(disc == null ? "?" : disc.IsThrown.ToString())} " +
                            $"latestThrow={(t == null ? "none" : $"mph={t.launchSpeed:0.0} rpm={t.launchRPM:0.0} nose={t.initialNoseAngle:0.0}")} " +
                            $"player=({pp.x:0.0}, {pp.y:0.0}, {pp.z:0.0}) " +
                            $"discPos=({dp.x:0.0}, {dp.y:0.0}, {dp.z:0.0})");
                if (disc != null && t != null) SideStep.ApplyToThrow(player, disc);
            }
        }
    }
}
