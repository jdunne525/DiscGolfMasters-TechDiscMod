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
//   G     one press throws the last throw again (Controls.ReplayKey) - see below
//
// Ctrl+F9 also fires, for a hand pressing a real Ctrl: hardware modifiers are seen,
// only injected ones are not. That is the demo build's key, kept so both builds
// share it.
//
// The side step's keys are a different shape: Z steps left, X steps right, Backspace
// walks back to the lie (SideStep.cs). They carry one action each and no key is held,
// because the point of them is that nothing has to be held to keep the position: a Tech
// Disc throw arrives over the network while nobody is at the keyboard, and a position you
// hold a key to keep is a position you cannot throw from. The mod holds the stepped
// position itself, against the game's own rule that walks a player back to the spot it
// chose, which is what made a step fade back to the lie. They are chosen from the keys
// this build's InputActions bind nothing to (its gameplay map uses W A S D E F R H N C,
// space, enter, escape, shift, ctrl and alt), so a step does not also change the disc,
// the throw style or anything else.
//
// The repeat key is a third shape: one press of Controls.ReplayKey (G by default) throws the
// last throw again - the speed, spin, hyzer, nose, release angle above the aim and the arm the
// last disc left with, whether that throw was made with the game's own controls or with a Tech
// Disc - on the physics engine the selection holds at the moment of the press, not the engine
// that throw flew. ThrowReplay.cs is what is remembered and what a press arms; FlightRule is
// where the engine rule says a repeat flies the selection, and the engine is decided at the
// release, so "throw that throw on the other engine" is one press after moving the selection.
// G is chosen for the same reason P was: the shipped bindings use none of the keys this needs.
//
// The four keys above that exist to measure or drive the game rather than play it - F9, F10, F12
// and the repeat key - are behind one switch, Debug.EnableDebugControls, on by default because
// those keys are how a session has been driven for as long as they existed. Off reads none of
// them: a play session with the harness silent. The side step, the arrow-key aim and the flight
// cycle key are play controls rather than measuring ones, and each keeps its own switch.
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
//   Launch.HyzerAngleDeg   -> Throw.initialHyzerAngle  (disc angle, game's sign;
//                                                       negated on a forehand throw,
//                                                       which fades the other way)
//   Launch.NoseAngleDeg    -> Throw.initialNoseAngle   (nose angle)
//   Launch.LaunchAngleDeg  -> Throw.direction          (elevation: tilt, aim kept)
//   Launch.SpinRpm         -> Throw.launchRPM          (the game welds spin to the
//                                                       speed unless set: 20.3 RPM
//                                                       per mph, Huckit.MPHtoRPM, so
//                                                       a written speed re-welds it)
//
// The Tech Disc is the throw source, with nothing to switch: a throw that arrives from the
// account puts its numbers on the next disc, and with TechDisc.AutoThrow (the default) the
// arrival releases it - you throw your Tech Disc and the game throws the disc. There is no
// key and no config key that turns this off, and no harness exception, because the two
// sources were one switch too many: what remains are the rules that say which numbers go
// onto which disc. LaunchOverride.Writes is the one rule that says whether a throw is
// written at all, and nothing is written while nothing is armed - no Tech Disc throw and no
// Launch.Enabled - so a disc thrown with no Tech Disc throw behind it still leaves with the
// game's own speed, spin, hyzer, nose and angle. A swing the game is putting with takes only
// a putt's numbers - a drive's numbers cannot describe a 20-foot touch, and writing them was
// what made putting broken. tools\mod.cmd uninstall takes the whole plugin out, which is the
// way to play the game exactly as shipped. StatusHud prints the release angle, and AngleLines
// draws a horizontal line across the aiming view at the level direction of the aim - the 0
// degrees the crosshairs are offset from - so what angle the disc will leave at, and how far
// that is from level, are visible in play.
//
// A throw says which ARM it was made with, in its primary type (RHBH, RHFH), and the game
// lines a player up with one arm at a time: `Dgm.InputHandler.CurrentInputStyle`. A throw
// made with the arm the player is not lined up in asks the game to move to the other one,
// before the disc is released, and it asks with the game's own switch - `ThrowStyle` calls
// `InputHandler.SetInputStyle`, the same call the game's F key makes - so the stance, the
// animation and the spin direction follow the arm instead of a flag being written onto the
// disc. `TechDisc.AutoSwitchArm` is that switch; the arm the game stands in is on the panel's
// status line. A stance with only one arm - a putt swing, a sidestep - is left exactly as the
// game has it, and the swing a switch just put behind waits for the game to take a power
// change again before it fires.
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
        // The version this build carries, stamped at build time from git by the StampModVersion
        // target of TechDiscInput.Il2Cpp.csproj: the release tag's build number plus the commits
        // since it, plus the first 8 characters of the commit it was built from (0.1.16+ca6fca8a).
        // The same string names the setup program that carries this dll, so what the game logs
        // here is what the installer was called, and tools\mod.cmd status reads it back out of
        // the dll.
        public const string PluginVersion = ModVersionInfo.Value;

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
        internal static ConfigEntry<bool> _leftyProbe;
        internal static ConfigEntry<string> _leftyMode;
        internal static ConfigEntry<float> _scriptPower;
        internal static ConfigEntry<string> _scriptMethod;
        internal static ConfigEntry<bool> _skipLineVisuals;
        internal static ConfigEntry<float> _aimOffsetDeg;

        // The measurement harness: the wind switched off, the flight recorded to a CSV, and the
        // throws taken from a file of rows. Three harness keys, all off by default, so a normal
        // session reads no file, records no rows and flies in the hole's own wind.
        internal static ConfigEntry<bool> _noWind;
        internal static ConfigEntry<string> _windOverride;
        internal static ConfigEntry<bool> _recordFlight;
        internal static ConfigEntry<string> _flightLogFile;
        internal static ConfigEntry<string> _sessionTag;
        internal static ConfigEntry<string> _throwScriptFile;
        internal static ConfigEntry<string> _scriptNumbers;
        internal static ConfigEntry<float> _restartAfterThrowSec;
        internal static ConfigEntry<float> _restartIfStallSec;
        internal static ConfigEntry<int> _maxFoliageHits;
        internal static ConfigEntry<bool> _fixDisc;
        internal static ConfigEntry<string> _fixDiscMold;
        internal static ConfigEntry<string> _discListFile;
        internal static ConfigEntry<string> _aeroProbeFile;
        internal static ConfigEntry<string> _attitudeProbeFile;

        // The TechDisc link. Its settings are here, its behaviour in TechDiscLink.cs. It is
        // always listening: there is no switch for the throw source any more.
        internal static ConfigEntry<string> _techBaseUrl;
        internal static ConfigEntry<string> _techTokenFile;
        internal static ConfigEntry<bool> _techApplyToLaunch;
        internal static ConfigEntry<float> _techRecentWindowSec;
        internal static ConfigEntry<float> _techTimeoutSec;
        internal static ConfigEntry<bool> _techInvertHyzer;
        internal static ConfigEntry<bool> _techInvertSpin;
        internal static ConfigEntry<bool> _techInvertNose;
        internal static ConfigEntry<bool> _techDiscPresets;
        internal static ConfigEntry<bool> _understablePack;
        internal static ConfigEntry<bool> _techLogThrows;
        internal static ConfigEntry<string> _techThrowLog;
        internal static ConfigEntry<bool> _techAutoThrow;
        internal static ConfigEntry<bool> _techAutoArm;
        internal static ConfigEntry<bool> _techSimulatedFlight;
        internal static ConfigEntry<float> _techFlightDropM;
        internal static ConfigEntry<float> _techFlightWaitSec;
        internal static ConfigEntry<bool> _techSimWind;
        internal static ConfigEntry<float> _techWindStrength;
        internal static ConfigEntry<float> _techWindDragFraction;
        internal static ConfigEntry<float> _techWindPushFraction;
        internal static ConfigEntry<string> _techWindDragShape;
        internal static ConfigEntry<float> _techWindLeanFraction;
        // The tuned flight: the game's own aerodynamics with the numbers src\TechDiscPhysics
        // fitted, read from tuned-flight.cfg. TunedFlight.cs holds the patches; the switch is
        // off by default and off changes nothing about how a disc flies.
        internal static ConfigEntry<bool> _tunedFlight;
        internal static ConfigEntry<string> _tunedFlightFile;

        // Which engine a disc is let fly on. FlightRule.cs states the rule - a disc thrown with a
        // Tech Disc throw flies the engine the selection names, a disc thrown with the game's own
        // controls and a putt fly the game's engine unmodified, and a disc that touches anything
        // goes back to it - and these are the keys that bend it: the selection the GUI's radio
        // writes, the box that forces the wind off, the override box the GUI shows, and the one key
        // that says a session is measuring an engine on purpose.
        internal static ConfigEntry<string> _flightEngine;
        internal static ConfigEntry<bool> _windOffAlways;
        internal static ConfigEntry<bool> _alwaysSelected;
        internal static ConfigEntry<bool> _puttingUsesSelected;
        internal static ConfigEntry<bool> _testEngine;

        // The driving range: a course that is one huge flat field, offered in layouts that differ
        // only in the air over it, to test the flight engines on. DrivingRange.cs is the course as
        // numbers and words; DrivingRangeWorld.cs is the half that puts it in a scene.
        // DrivingRangeCourse adds the card to the game's own course lists and off leaves the menus as
        // the game ships them; DrivingRangeLayout is which of the course's layouts the air over a
        // field comes from when the round names none; DrivingRangeOnHole is the harness's version of
        // the same field, put onto whatever hole is loaded, for a run that cannot reach the card;
        // DrivingRangeBaseLayout is which layout lends the range its scene and its hole - this build
        // ships three course scenes and no new scene can be added to a shipped IL2CPP build, so a
        // field is always put over a hole the game can load.
        internal static ConfigEntry<bool> _drivingRangeCourse;
        internal static ConfigEntry<string> _drivingRangeBaseLayout;
        internal static ConfigEntry<string> _drivingRangeLayout;
        internal static ConfigEntry<bool> _drivingRangeOnHole;
        internal static ConfigEntry<bool> _rangeWorldProbe;

        // The side step: Z and X move the player sideways off the line they are throwing
        // along, one press one step, gradually, and the player stays where the step landed.
        // Its behaviour is in SideStep.cs; the keys are read in the frame loop below.
        internal static ConfigEntry<bool> _sideStep;
        internal static ConfigEntry<float> _sideStepM;
        internal static ConfigEntry<float> _sideStepSecs;
        internal static ConfigEntry<float> _sideStepMaxM;

        // The arrow keys: they steer the aim the way the mouse does, up and down raising or
        // lowering the launch angle and left and right turning the direction sideways. Their
        // behaviour is in AimKeys.cs, and the one place they touch the game is the game's own
        // look event, raised after the mouse's own raise in InputHandler.MouseLook.
        internal static ConfigEntry<bool> _aimKeys;
        internal static ConfigEntry<float> _aimKeyStrength;

        // Controls.EngineKey: the key that cycles the flight selection in game. The cycle itself is
        // FlightRule.Next, the writing is WriteFlightOption below, and the press is read in the
        // frame loop; this is the one entry that says which key carries it and, when it is empty,
        // that no key does.
        internal static ConfigEntry<string> _engineKey;

        // The plugin's own config, held for the static writers: Config is BasePlugin's instance
        // property, and the two things that put a flight selection into the file - the settle at
        // Awake and one press of the cycle key on the game's frame - are both static, because the
        // frame loop is an injected component rather than part of the plugin's own object.
        private static BepInEx.Configuration.ConfigFile _cfg;

        // A Tech Disc throw's numbers go onto LaunchOverride (memory, for the one disc that
        // flies with them), not onto the Launch.* config entries: BepInEx saves those, so a
        // throw written there outlived the session and threw every later disc - including
        // every putt - at that throw's speed. The repeat key arms that same memory for the same
        // reason, and what it repeats is held in memory too (ThrowReplay.Last): a throw kept in
        // the file would be the throw the next session throws.

        // Controls.ReplayKey: the key that throws the last throw again. One entry says which key
        // carries the press and, when it is empty or its name is refused, that no key does; the
        // press is read in the frame loop and the throw it repeats is ThrowReplay's.
        internal static ConfigEntry<string> _replayKey;

        // Debug.EnableDebugControls: the one switch on the keys that measure or drive the game
        // rather than play it - F9, F10, F12 and the repeat key. On is the default: those keys are
        // how a session is driven unattended and how a flight is measured, and taking them away by
        // default would break the harness rather than tidy the settings.
        internal static ConfigEntry<bool> _debugControls;

        public override void Load()
        {
            Log = base.Log;   // static handle so the patch classes can log too
            _cfg = Config;    // and the same for the config, which the static flight writers save
            _logSamples = Config.Bind("Debug", "LogPowerSamples", false,
                "Log every Vector2 the game receives as throw power input.");

            _tuneOn = Config.Bind("Launch", "Enabled", false,
                "Override the launch state (spin, nose angle, wobble, speed) of every throw, with the values in this file rather than a Tech Disc throw's. Off by default: a throw then comes from the game's own swing unless a Tech Disc throw arms its numbers. tools\\mod.cmd play-normal puts this back off.");
            _noseDeg = Config.Bind("Launch", "NoseAngleDeg", float.MinValue,
                "Nose angle in degrees, in the game's own sign: positive tilts the nose DOWN (it is the disc's X euler, which Unity turns downward for a positive value). The Tech Disc reports nose-up as positive, so a Tech Disc throw's nose comes in negated - TechDisc.InvertNose. float.MinValue = use the game's value.");
            _spinRpm = Config.Bind("Launch", "SpinRpm", float.MinValue,
                "Release spin in RPM. The game otherwise welds it to speed at ~20.3 RPM per mph.");
            _oatTorque = Config.Bind("Launch", "OffAxisTorque", float.MinValue,
                "Wobble torque about the disc's right axis at release. The game derives it from throw accuracy.");
            _speedScale = Config.Bind("Launch", "SpeedScale", 1f,
                "Multiplier on launch speed in mph (20..60 from the game, before penalties). SpeedMph wins if both are set.");
            _speedMph = Config.Bind("Launch", "SpeedMph", float.MinValue,
                "Absolute launch speed in mph, over whatever the swing produced. This and NoseAngleDeg, HyzerAngleDeg and LaunchAngleDeg are the four values a Tech Disc swing reports.");
            _hyzerDeg = Config.Bind("Launch", "HyzerAngleDeg", float.MinValue,
                "Initial hyzer / disc angle in degrees, in the game's own sign convention - the same value its angle input feeds. A disc thrown forehand takes the negated angle: the game flips a forehand's spin but not its tilt, so the angle that fades a backhand disc left has to be negated to fade a forehand disc right.");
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
            // The throwing hand. The mod never changes it on a throw's behalf - a throw whose
            // hand differs from the game's is reported, not fixed - so these two keys are how
            // the left-handed case can be measured at all: one reads the build's own side
            // arithmetic, the other stands the player in the other hand for the measurement and
            // for nothing else. LeftyHarness.cs is the only place SetLeftyMode is called.
            _leftyProbe = Config.Bind("Debug", "LeftyProbe", false,
                "Log the shipped build's own side arithmetic once, on the frame loop's first frame: ThrowAngles.SpinDirection for the four arm x handedness combinations, ThrowAngles.RollerSide for the player's active throw type in both hands, and the game's own throwing-hand setting and the player-pref key behind it. It reads and changes nothing; it is what the hyzer rule for a left-handed disc is keyed on, measured rather than reasoned out.");
            _leftyMode = Config.Bind("Debug", "LeftyMode", "",
                "Harness only, and the ONLY place this mod ever calls SettingsManager.SetLeftyMode. Empty (the default) = the game's throwing hand is untouched. \"true\" or \"false\" calls SetLeftyMode once, on the frame loop's first frame, and logs the value read back. LeftyMode is the player's own setting - the settings screen's toggle - so a measurement run sets it back to an empty value before it ends: tools\\mod.cmd play-normal writes the file without this key, and tools\\mod.cmd status names it while it is set. Nothing derived from a throw reads or writes it.");
            _scriptPower = Config.Bind("Launch", "ScriptedPower", 0.8f,
                "Power (0..1) set on the player at the release, before the throw is fired.");
            _scriptMethod = Config.Bind("Launch", "ScriptedMethod", "Swing",
                "How F9-hold throws: Swing = only the submitted swing, and the game releases on its own (measured to work); ThrowDisc = also call the game's release method with the launch values above; TestThrow = the game's own debug throw, for comparison.");
            _skipLineVisuals = Config.Bind("Debug", "SkipInputLineVisuals", false,
                "Skip InputLineVisuals.OnPlayerStateChanged. That subscriber throws ArgumentOutOfRangeException when a player-state change arrives without the input lines a real swing draws, and the exception aborts PlayerBehaviour.ThrowDisc; a submitted swing draws the lines so it is not needed, but an explicit ThrowDisc/TestThrow release without one is aborted unless this is on.");
            // The three harness keys. Each is off by default and each says so at startup, because
            // a flight read as a physics difference is a wrong reading if the wind was switched
            // off or the aim was turned for a measurement run that nobody remembered.
            _noWind = Config.Bind("Debug", "NoWind", false,
                "Harness only, and off by default: WeatherManager.GetWindAtPos answers Vector3.zero, so the game's aerodynamics fly the disc in still air. plans\\game-physics-vs-techdisc.md's R4 - a wind scales lift, drag and pitching moment together and swings 53 degrees with the gust - is why repeated throws at one tee do not repeat, and why a flight cannot be compared with a simulation that has no wind in it. Nothing else about the hole changes: its CourseCondition, its HUD label and its particles stay as they are, and the log says what the hole's wind would have been. tools\\mod.cmd play-normal writes it off.");
            _windOverride = Config.Bind("Debug", "WindOverride", "",
                "Harness only, and empty by default: WeatherManager.GetWindAtPos answers a wind the run names instead of the hole's, steady for the length of a throw - no gust, no perlin swing, so a repeated row repeats. Written as \"along/across/up\" in metres per second, read against each throw's own release direction: along is the air moving toward the target, so a HEADwind is a NEGATIVE along number (-5/0/0), a tailwind is 5/0/0 and a wind blowing to the thrower's right is 0/5/0. It is the in-game reference for a wind condition: the game's own aerodynamics are handed that vector every step, and TechDisc.SimulatedFlightWind applies the same vector to a simulated path, so one file of rows throws calm, head, tail and crosswind at one tee and both sides of the comparison mean the same weather. A harness row's own `wind` column outranks it. It is ignored while Debug.NoWind is on, because NoWind is the switch that makes a repeat repeatable. The hole's CourseCondition, HUD label and particles are untouched, and the log says both. tools\\mod.cmd play-normal writes it empty.");
            _recordFlight = Config.Bind("Debug", "RecordFlight", false,
                "Harness only: record each throw to a CSV row - where it left from and along which aim, its apex above the release and above the ground, its first touch of the ground (when, how far along, how far to one side, how fast), the roll from that touch to the final lie, and what it hit. The game's own distance line is a 3-D line to the final lie with the roll inside it, which is not the quantity a simulated path ends at, so the comparison needs the touch and the roll apart. Off draws nothing and writes nothing.");
            _flightLogFile = Config.Bind("Debug", "FlightLogFile", "",
                "Where that CSV goes. Empty = flight-telemetry.csv in TechDiscInput\\ in the game's own data folder. A path with a separator in it is taken against the game's working folder, which is how a measurement run points it at a file in the repo.");
            _sessionTag = Config.Bind("Debug", "SessionTag", "",
                "A short name written into every telemetry row, so runs of throws from several sessions land in one file and stay told apart - for example game-physics or simulated-path.");
            _throwScriptFile = Config.Bind("Debug", "ThrowScriptFile", "",
                "Harness only: a CSV file of throws, taken one per throw in order, instead of the Launch.* config values (which BepInEx reads once, at startup, so a sweep of them would be a restart per throw). Rows are: seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers[,wind] - mode `sim` flies the disc on a POST /v2/flights path for that row, mode `game` writes the row onto the disc and leaves the flight to the game; noseDeg is in the game's sign (positive nose down) and aimOffsetDeg turns the release direction that many degrees to the thrower's right. `wind` is the optional eleventh column: \"along/across/up\" m/s against that row's own aim, so a headwind is a negative along number and one file throws calm, head, tail and crosswind at one tee; it outranks Debug.WindOverride for that throw. The file is re-read on every throw, so a row appended during a run is the next throw's. Empty = off, and then a throw is the game's swing or a Tech Disc throw's.");
            _scriptNumbers = Config.Bind("Debug", "ScriptFlightNumbers", "10/5/-1/175",
                "The disc the script's rows fly when a row names none, as speed/glide/turn/weight - the four numbers the flight endpoint takes, weight in grams. Only read while Debug.ThrowScriptFile names a file.");
            _restartAfterThrowSec = Config.Bind("Debug", "RestartHoleAfterThrowSec", 0f,
                "Harness only, and 0 (off) by default: this many seconds after a throw ends, the game restarts the round by its own restart - the same thing the pause menu's restart button does, timed instead of clicked, so the next throw leaves from the same tee instead of the last lie. It is called on the game's own object (Dgm.PauseMenu.RestartRound) because the button itself cannot be pressed from outside: the button dump on a loaded hole says scene 'Canon_Park': 0 buttons, and no injected pointer input reaches Unity's mouse device on this machine. A round restart is a course load, so expect a long wait; the harness logs when the tee is ready again. tools\\mod.cmd play-normal writes 0.");
            _restartIfStallSec = Config.Bind("Debug", "RestartIfThrowStallsSec", 0f,
                "Harness only, and 0 (off) by default: a throw that has not finished within this many seconds is said to have stalled and the round restarts. An out-of-bounds dialog waits on a click the harness cannot make, so without this a measurement run stops throwing and every later key press does nothing. 0 leaves the game waiting for a person.");
            _maxFoliageHits = Config.Bind("Debug", "MaxFoliageHits", 0,
                "Harness only, and 0 by default: how many foliage contacts a throw may make and still count as a clean flight row. A tree, an obstacle, the chains, a penalty or a one-frame speed loss always discards the throw. A hole whose fairway is wooded clips leaves on the way down, and with 0 every fast or high release is discarded; a measurement run raises this to a handful (8) so a throw that brushed leaves without a hard hit or a speed drop is kept, and the row says how many it brushed. tools\\mod.cmd play-normal writes 0.");
            _fixDisc = Config.Bind("Debug", "FixDisc", false,
                "Harness only, and off by default: the disc the player holds is replaced just before the game builds a throw, so every throw in a run is flown by the same mold. The round restart between throws deals a disc out, and the disc it deals is not the same disc each time - a session at one tee was recorded with a distance driver on one throw and mid-range discs on others - so a row that changed only its speed would also have changed its disc, and the aerodynamics read the mold's speed/glide/turn/fade, its mass and its diameter. With Debug.FixDiscMold naming a mold, the disc is built from the game's own prototype list and the run says which disc it flew; with no name, the first throw's disc is captured and pinned for the rest. Every telemetry row carries the mold, so this can be checked. tools\\mod.cmd play-normal writes false.");
            _fixDiscMold = Config.Bind("Debug", "FixDiscMold", "",
                "A mold name to pin the throws to, matched case-insensitively against the game's disc prototypes (for example Captain). Only read while Debug.FixDisc is on. Empty pins to whatever disc the first throw was dealt.");
            _discListFile = Config.Bind("Debug", "DiscListFile", "",
                "Harness only, and empty by default: the game's own disc list is written to this CSV, so a roster of discs is taken from the game rather than guessed. One row per distinct mold - source,moldName,moldType,speed,glide,turn,fade,massKg,diameterM,jxy,jz,count,plastics - with `prototype` rows for the molds the game's prototype list holds (count = the prototype entries sharing that mold, which is the same mold under several plastics and stamps) and `bag` rows for the discs the loaded round dealt into the player's bag. The prototype half is written as soon as that list is loaded, which is on the menu; the bag half waits for a round. Nothing is changed to read it, and nothing is written twice. src\\TechDiscPhysics fits the discs these rows name (plans\\tuned-flight-every-disc.md). Empty, the default, writes nothing and reads nothing.");
            _aeroProbeFile = Config.Bind("Debug", "AeroProbeFile", "",
                "Harness only, and empty by default: the flying disc's own coefficient curves are sampled over angle and appended to this CSV as curve,angleRadians,value,moldType,moldName rows - one block per mold, on that mold's first throw of the session. src\\TechDiscPhysics reads the file with fit --curves, which puts the shipped curve asset where its own preset coefficient sets stand, and plans\\tuned-flight-within-5m.md names that stand-in as the floor under every error above it. The sample reads the disc's AnimationCurve fields, not GetCl/GetCd/GetCm, so the tuned flight's own scales are not recorded as the asset. Empty writes nothing and samples nothing. The angles are radians, sampled -1.57 to 1.57 every 0.01, which is finer than the assets' own key spacing.");
            _attitudeProbeFile = Config.Bind("Debug", "AttitudeProbeFile", "",
                "Harness only, and empty by default: every frame of every throw is appended to this CSV - position along and across the aim line, height above the release, velocity, the rigid body's angular velocity resolved on the aim axes, the spin about the disc's own axis, and the disc's roll and nose angles. src\\TechDiscPhysics reads the file with `trail`, which flies the same release in the model and prints the two side by side, so the model's rotational law is checked against what PhysX did rather than against where the throw landed. plans\\tuned-flight-within-5m.md's step 1 is that check: a tune fitted on a model that rolls the disc at the wrong rate lands metres short in the game at one speed and metres long at another. Empty samples nothing and writes nothing. Needs Debug.RecordFlight on, because the trail is sampled by the same recorder.");
            _aimOffsetDeg = Config.Bind("Launch", "AimOffsetDeg", 0f,
                "Turn the release direction this many degrees sideways, positive to the thrower's RIGHT, leaving the launch angle alone. The game's aim is what the mouse and the arrow keys hold and the harness cannot reach the mouse, so this is the one way a measurement run can move a throw off a tree it hit. A script row's own aimOffsetDeg is added to it. 0 changes nothing.");

            // The TechDisc link: reads this account's throws from https://api.techdisc.com
            // and puts their release numbers on the interface above. Off by default, so a
            // normal play session makes no requests. The play token is NOT a config key - it
            // is a file in the game's own data folder, rotated with tools\techdisc-token.ps1.
            _techBaseUrl = Config.Bind("TechDisc", "BaseUrl", "https://api.techdisc.com",
                "The TechDisc API's base URL. Only for testing against a local stand-in (tools\\techdisc-stub.py); the real service needs no change.");
            _techTokenFile = Config.Bind("TechDisc", "TokenFile", "",
                "Path of the play-token file. Empty = the default next to the game's own data: %LOCALAPPDATA%\\Low\\Spinoff Games\\Disc Golf Masters\\TechDiscInput\\play-token.txt. A bare file name is taken against that folder; a path with a separator in it is taken against the game's working folder. The token itself never goes in this file or the log.");
            _techApplyToLaunch = Config.Bind("TechDisc", "ApplyThrowToLaunch", true,
                "Write a received throw's numbers onto the launch override, switching Launch.Enabled on to use them. On by default: with the link on, that is what makes a Tech Disc throw fly as it was thrown. Turn it off to watch the numbers arrive without the game changing.");
            _techAutoThrow = Config.Bind("TechDisc", "AutoThrow", true,
                "Release the disc in the game when a throw arrives from TechDisc: you throw the Tech Disc, the game throws the disc. Off = the numbers come from TechDisc but you release with the game's own controls. Only a throw inside the recent window releases, and only when the game is ready to throw.");
            _techAutoArm = Config.Bind("TechDisc", "AutoSwitchArm", true,
                "Switch the game's throwing style to the arm a Tech Disc throw was made with, before the disc is released. A throw says its arm in its primary type (RHBH backhand, RHFH forehand); if the game is lined up with the other arm, the mod moves it with the game's own switch - the one the F key uses - so the stance, the animation and the spin follow. Off leaves the stance alone: the throw's arm is still reported, and the game's F key is the only thing that switches it.");
            _sideStep = Config.Bind("Controls", "SideStep", true,
                "Let Z and X step the player left or right of the aim they are holding: one press is one step, the step is taken over Controls.SideStepSeconds rather than as a jump, and the player is held there until the game moves them to its own lie. Off makes those keys do nothing, takes the hold away, and leaves the game's own lean-out controls the only ones.");
            _sideStepM = Config.Bind("Controls", "SideStepDistanceM", 1f,
                "How far one press steps, in Unity's metres (1 m is 3.3 ft). Controls.SideStepMaxM is the reach either way, so a second press in the same direction says it is already there and the other key steps back.");
            _sideStepSecs = Config.Bind("Controls", "SideStepSeconds", 0.45f,
                "How long a step takes. It is the difference between walking a step and appearing at the end of it.");
            _sideStepMaxM = Config.Bind("Controls", "SideStepMaxM", 1f,
                "How far from the lie the mod will hold the player, either side. 1 m by default, which is the reach of the control: one press of Z or X is about a metre, and a press past this says so rather than walking further. It is there so a run of presses cannot move the player away from the shot they are lining up. What the panel and the log report is where the player actually stands.");
            _aimKeys = Config.Bind("Controls", "AimKeys", true,
                "Let the arrow keys steer the aim, as the mouse does: up and down raise or lower the launch angle, left and right turn the direction sideways. They go through the game's own aiming seam - the same event its mouse look raises - so the turn is the game's own rate, its own +-30 degree cap and its own tee-pad limit, and the disc leaves along the aim you steered to. Off makes the arrows raise nothing, and the aim is the mouse's and the stick's alone.");
            _aimKeyStrength = Config.Bind("Controls", "AimKeyStrength", 0.25f,
                "How hard an arrow key pushes that seam, 0.2 to 1. 0.2 is the game's own stick deadzone - below it it reads a key as nothing - and 1 is a stick shoved all the way over, which is a mouse flick rather than a keyboard aim. 0.25 turns the aim at roughly 25-30 degrees a second.");
            _engineKey = Config.Bind("Controls", "EngineKey", FlightRule.DefaultEngineKey,
                "One key that changes which physics engine the tech disc flies on: press it and the flight selection moves to the next of the four options the control panel lists, and round again from the last back to the first. Each press writes TechDisc.FlightEngine - the same key the panel's radio writes - and the three switches that selection replaced, so the choice is kept: the pane's engine line reads it, the next throw flies it, and the next launch starts on it. A disc already in flight keeps the engine it left with, because the engine is decided at the release. The name is the input system's own (P, G, F7, Tab, PageUp; spaces and hyphens are ignored, so left-arrow is LeftArrow; a number is not a key name, because the digit keys are Digit1 to Digit0 and the numpad's are Numpad0 to Numpad9). Empty names no key and leaves the panel's radio as the only way to change the selection. A name this build already uses is refused rather than doubled: F9, F10, F12, Z, X, Backspace, the four arrows and whatever Controls.ReplayKey names - one press can carry only one action. P is the default because the game binds nothing to it - its shipped bindings are W A S D E C Q 1 2 Space Shift Ctrl Alt Enter Escape Tab PageUp PageDown Home End Comma Period, plus the arrows, and F switches the throwing arm - so a name outside those is a key that costs no game control");

            _replayKey = Config.Bind("Controls", "ReplayKey", FlightRule.DefaultReplayKey,
                "One key that throws the last throw again. A press repeats the throw the last disc flew exactly as it left: its speed in mph, its spin in rpm, its hyzer, its nose angle, its release angle above the aim it was released along, and the arm and hand it was thrown with - however that throw was made, with the game's own controls or with your Tech Disc, and whether or not the mod wrote anything onto that disc. What is repeated is the release the game built, read at the throw, not a config value and not a throw pulled from the account's history. The engine it flies is the one TechDisc.FlightEngine holds at the moment of the press, not the engine the original throw flew: the engine is decided at the release, so select one engine, throw, press the cycle key to move the selection, press this key, and the same throw flies the other engine - which is how one throw is read on two physics engines. The release angle is carried as an angle above the aim rather than above the horizontal, because the next lie aims somewhere else and an absolute elevation there would throw the disc into the ground or the sky; pressed at the lie the throw was made from, where the aim has not moved, the release vector is reproduced exactly. The name is the input system's own (G is the default, and K, L, U, O and F7 are names it reads; spaces and hyphens are ignored, so left-arrow is LeftArrow; a number is not a key name, because the digit keys are Digit1 to Digit0 and the numpad's are Numpad0 to Numpad9). A key the game binds is refused, because this press swings a disc and a second action on the same press would be a throw nobody meant - the refusal line names the action that key owns, which is why Space, Shift, E, F, Tab, PageUp, Home, End and the arrows are not repeat keys. Controls.EngineKey and this entry may not name one key: a press carries one action, so when both name the same key both are refused and each line says the other entry holds it. Empty names no key. Debug.EnableDebugControls is the switch on this key: off, no press repeats anything. G is the default because the game binds nothing to it, and because it sits beside P: throw, move the engine, repeat");

            _debugControls = Config.Bind("Debug", "EnableDebugControls", true,
                "The one switch on the controls that exist to measure or drive the game rather than play it: F9 (tap = the UI pointer step in UI-driver mode, hold = one scripted throw), F10 (tap = power-sample logging, hold = the launch override), F12 (tap = the UI driver, hold = the game's own debug UI) and Controls.ReplayKey (one press throws the last throw again). On is the default, because those keys are how a session is driven unattended and how a flight is measured. Off reads none of them: the game's own controls, the arrow keys, the side step and a Tech Disc throw are the whole interface, and no press swings a disc the person did not swing. What is NOT behind this switch: Controls.SideStep, Controls.AimKeys and Controls.EngineKey, which are play controls and each has its own switch; and every Debug.* key that is a run's setup rather than a press - Debug.ThrowScriptFile, Debug.RecordFlight, Debug.NoWind, Debug.TestFlightEngine and the rest go on doing what a measurement file asks for, because a control switch should not silently disarm a run. Debug.EnableUIDriver stays the switch on F12's menu driving: this switch says whether F12 is read at all, that one says what its tap does.");

            SideStep.Enabled = _sideStep;
            SideStep.StepM = _sideStepM;
            SideStep.Seconds = _sideStepSecs;
            SideStep.MaxM = _sideStepMaxM;
            AimKeys.Enabled = _aimKeys;
            AimKeys.Strength = _aimKeyStrength;
            LeftyHarness.Probe = _leftyProbe;
            LeftyHarness.Mode = _leftyMode;
            WindHarness.Off = _noWind != null && _noWind.Value;
            WindHarness.SetOverride(_windOverride == null ? "" : _windOverride.Value);
            ThrowScript.FilePath = _throwScriptFile == null ? "" : (_throwScriptFile.Value ?? "");
            ThrowScript.DefaultNumbers = _scriptNumbers == null ? "10/5/-1/175" : (_scriptNumbers.Value ?? "10/5/-1/175");
            HoleHarness.RestartAfterSec = _restartAfterThrowSec == null ? 0f : _restartAfterThrowSec.Value;
            HoleHarness.StallSec = _restartIfStallSec == null ? 0f : _restartIfStallSec.Value;
            FlightRecorder.MaxFoliageHits = _maxFoliageHits == null ? 0 : _maxFoliageHits.Value;
            DiscHarness.Fix = _fixDisc != null && _fixDisc.Value;
            DiscHarness.MoldName = _fixDiscMold == null ? "" : (_fixDiscMold.Value ?? "");
            DiscHarness.ListFilePath = _discListFile == null ? "" : (_discListFile.Value ?? "");
            AeroProbe.FilePath = _aeroProbeFile == null ? "" : (_aeroProbeFile.Value ?? "");
            AttitudeTrail.FilePath = _attitudeProbeFile == null ? "" : (_attitudeProbeFile.Value ?? "");
            FlightRecorder.RecordOn = _recordFlight;
            FlightRecorder.LogPath = _flightLogFile;
            FlightRecorder.SessionTag = _sessionTag;
            // While the UI driver's test mode is on, one line says what the arrow keys have to
            // work with - the switch, the push, the keyboard, and whether the game's mouse-look
            // seam runs here at all. Whether a key reached the game is the first thing a person
            // wants to know when an arrow does nothing.
            AimKeys.UiModeOn = () => ScriptedThrow.Current != null && ScriptedThrow.Current.UiModeOn;

            _techRecentWindowSec = Config.Bind("TechDisc", "RecentWindowSec", 120f,
                "How old a throw may be, in seconds counted against TechDisc's server time, to count as recent. The PC's own clock is never used for this.");
            _techTimeoutSec = Config.Bind("TechDisc", "RequestTimeoutSec", 95f,
                "Seconds a request may take before it is given up on. The API holds a new-throw wait for ~60 s, so this must be above that.");
            _techInvertHyzer = Config.Bind("TechDisc", "InvertHyzer", false,
                "Negate the hyzer angle the API reports before writing it. Tech Disc reports positive as hyzer; the game's own sign convention is what has to be matched, so this is for the first manual test to settle. It composes with the forehand negation: a forehand disc takes the negated angle whatever this switch says.");
            _techInvertSpin = Config.Bind("TechDisc", "InvertSpin", false,
                "Negate the spin the API reports. Tech Disc reports backspin as negative; the game's launchRPM sign is what has to be matched, so magnitude is used unless this is on.");
            _techInvertNose = Config.Bind("TechDisc", "InvertNose", true,
                "Negate the nose angle the API reports. Tech Disc gives nose-up as positive; the game's initialNoseAngle is the disc's X euler, which Unity tilts downward for a positive value, so its positive is nose-down. On by default, because writing the reported number pitched the disc nose-down into its own climb and the flight fell short of what the throw measured.");
            _techDiscPresets = Config.Bind("TechDisc", "PullDiscPresets", true,
                "Fetch the disc presets once per connection, so the disc a throw was made with can be named in the log.");
            _understablePack = Config.Bind("TechDisc", "UnderstableDiscPack", false,
                "Add the understable disc pack to the round's bag: fourteen understable molds - Latitude 64 Bolt 13/6/-2/3, Diamond 8/6/-3/1 and Keystone 2/5/-1/1; Westside Underworld 7/6/-3/1, Seer 7/5/-2/1, Queen 14/5/-3/2 and Swan 1 Reborn 3/3/-2/0; Discraft Nuke SS 13/5/-3/3, Scorch 11/6/-2/2, Fierce 3/4/-2/0, Comet 4/5/-2/1, Meteor 5/5/-3/1, Buzzz SS 5/4/-2/1 and APX 2/2/-1/1 - built at runtime with each one's own flight numbers and its class's own curve asset, and added to the bag the round deals beside the discs it dealt. The game's own disc swap reaches them like any disc of the bag, and the game's selector prints each disc's mold name and its speed/glide/turn/fade - that is the labelling the pack carries, because no artwork is shipped or fetched. Off by default: the bag is what the round dealt.");
            _techLogThrows = Config.Bind("TechDisc", "LogThrows", true,
                "Append each received throw as a JSON line to TechDiscInput\\techdisc-throws.jsonl in the game's data folder, timestamped by the server's clock.");
            _techThrowLog = Config.Bind("TechDisc", "ThrowLogFile", "",
                "Where that throw log goes. Empty = TechDiscInput\\techdisc-throws.jsonl in the game's own data folder. A path with a separator in it is taken against the game's working folder, which is how a test run is pointed at a scratch file instead.");
            // Option C of plans\game-physics-vs-techdisc.md: the disc flies along a path the
            // TechDisc simulation computed instead of along the game's own aerodynamics. Its bound
            // default is off, but the plugin keeps it equal to TechDisc.FlightEngine and that key's
            // own default is TechDiscWithWind, so the engine a session that names nothing flies is
            // this one. With the switch off no flight request is sent and nothing in
            // SimulatedFlight.cs touches a disc, which is what a selection of BaseGameEngine or
            // TunedBaseGameEngine means.
            _techSimulatedFlight = Config.Bind("TechDisc", "SimulatedFlight", false,
                "Fly the disc on a flight path the TechDisc simulation computed for the Tech Disc throw, instead of on the path the game's own physics engine gives it. Off, no request is sent and the game's physics engine flies every disc. On, the mod asks POST /v2/flights for the throw's path and drives the disc along it, and the game keeps the throw, the camera, the grounding, the lie and the scoring - the disc is handed back at the first touch of the real ground, or when the path runs out, with gravity back on. What it cannot do is wind: the flight request has no wind field in it, so the disc flies in still air whatever the hole's CourseCondition says, and its own ground is a flat plane below the release rather than this hole's terrain. The disc asked for is the one the game throws - that mold's own speed/glide/turn/weight go into the request, with the throw's numbers as the fallback when no disc can be read - so a path is not played onto a disc it was not computed for, and the distance is the path's carry while the game scores the roll to the final lie. A disc thrown with the game's own controls, and a putt, fly the game's own physics engine unmodified whatever this is set to; TechDisc.AlwaysUseSelectedEngine, or an armed measurement run, is the exception. This switch and the selection are the same engine said two ways: the app's default selection is TechDiscWithWind, which switches this on, and the plugin writes this key to match the selection at startup and on every press of the cycle key - so a session that names nothing flies a path, and a session that selects BaseGameEngine or TunedBaseGameEngine sends no request at all. The app's radio switches this on for the two TechDisc selections, TechDiscNoWind and TechDiscWithWind, and writes it off for the two that fly the game's engine; a config that holds no TechDisc.FlightEngine value is read through this switch, and the plugin writes it back to match what it settled on.");
            _techFlightDropM = Config.Bind("TechDisc", "FlightMaxVerticalDropM", 5f,
                "How far below the release the simulator's flat ground plane is asked for, in metres, before the hole's own drop from the player to the basket is added. The plane is not where the disc lands - the disc is handed back to the game at the real ground - so it only has to be deep enough that the path does not stop in the air. The simulator's own range is 0.5 to 1000 m.");
            _techFlightWaitSec = Config.Bind("TechDisc", "FlightWaitSec", 4f,
                "How long a Tech Disc throw's release may wait for its flight path to arrive, in seconds, before the game is told to release anyway. Only read while TechDisc.SimulatedFlight is on; with it off a throw releases as fast as it does today.");
            // The wind, on a disc flying a path. The request the path comes back from has no wind
            // field, so the path is a still-air path and no wind flight can be asked for; what can be
            // done is the game's own wind terms put on the disc beside the path - the two that need no
            // aerodynamics to compute go on its velocity (WindDrift.cs states which two), and the
            // pitching moment goes on its attitude as the axis walk that torque produces
            // (WindLean.cs), which is the turnover this used to say a path could not carry. The wind's
            // lift half is the one that cannot be borrowed: it would climb the disc out of its path.
            _techSimWind = Config.Bind("TechDisc", "SimulatedFlightWind", false,
                "Off, a disc flying a TechDisc.SimulatedFlight path flies the still-air path the servers returned, whatever the hole's wind is, because the flight request carries no wind field and a still-air path cannot be turned into a wind flight after it is computed. On is what TechDiscWithWind asks for, and TechDiscWithWind is the app's default selection, so a session that names nothing flies a path with the game's wind terms on it. On, the wind moves the disc: every frame it samples the wind the game's own aerodynamics would be handed (WeatherManager.GetWindAtPos at the disc, so Debug.NoWind and Debug.WindOverride are both in it) and applies two of the shipped step's wind terms to its velocity - WindPushForce, the downwind push the game applies above 1 m off the ground, and the drag the changed airspeed adds, which is what makes a headwind shorten a flight and a tailwind carry it. Both of them only above 1 m off the ground: a disc under a metre down catches no wind at all, where the shipped step gates only its push and reads the hole's wind into its drag at any height (WindDrift.FeelsWind). The path is otherwise flown exactly as it came back. The lift half of the wind's airspeed term is NOT applied and cannot be: a lift delta pushed on top of a path that already balances gravity climbs the disc out of it (WindDrift.cs does that arithmetic: a 5 m/s headwind on a 26 m/s disc is about 0.4 g upward). The pitching-moment half IS applied, as an attitude rather than as a torque - see TechDisc.WindLeanFraction, which is on by default and is the wind's turnover: the wind's airspeed scales the shipped moment as surely as it scales drag, so a headwind walks the disc's axis harder the way its angle of attack is already walking it and a tailwind takes the walk the other way. It needs TechDisc.SimulatedFlight to be on to mean anything, and it is on for the selection that asks for a wind - TechDiscWithWind, the app's default - and off for the other three. Wind conditions for a test run come from Debug.WindOverride or a harness row's `wind` column. The app's radio switches this on for TechDiscWithWind alone, and TechDisc.ForceDisableWind leaves it off whatever the selection was; the plugin writes it back to match what it settled on.");
            _techWindDragFraction = Config.Bind("TechDisc", "WindDragFraction", 1f,
                "How much of the wind's drag term a simulated-path disc is given, on its own, 0 to 1, only read while TechDisc.SimulatedFlightWind is on. It multiplies whichever TechDisc.WindDragShape was chosen, so 1 is the shape itself and 0 takes the along-line wind away while leaving the crosswind push alone. The wind's two terms do not transfer equally, so they are separate: the downwind push drifts a disc flying a path about where the game drifts a disc of its own (at Minoka Springs YELLOW 1, a 5 m/s crosswind moved the game's disc 13.1 m downwind and the path's disc 11.7 m), while the drag the changed airspeed adds takes off far more carry than the game's disc loses - a 5 m/s headwind cost the game's throw 14.1 m of carry and cost the same throw on a path 40.8 m with the shipped shape at 1. The gap is the lift the wind also adds and the pitching moment that settles it: the game's disc pitches up, climbs and stays airborne longer - its apex went 4.3 m to 7.3 m to 9.8 m and its duration 8.4 s to 9.9 s to 11.9 s from calm to 5 to 10 m/s - and a disc whose pose is written from a path every frame has no part of that response, so it only slows. With the shipped shape, 0.35 is where tee A says a headwind lands, at -14.4 m of carry for a 5 m/s headwind against the game's -14.1 m, and -35.6 m for a 10 m/s one against the game's -40.5 m - a 4.9 m residual at the stronger wind, which is why a constant is a stopgap and WindDragShape is the curve. The residuals of the fitted shape are unmeasured so far: analysis\\flight-comparison\\wind-refit\\ is the run that would report them at tee A (Minoka Springs YELLOW 1) and tee B (the Driving Range) on both the Explorer and the Captain, and analysis\\flight-comparison\\wind-minoka\\README.md is the measurement this paragraph quotes. It changes nothing about the push term.");
            _techWindStrength = Config.Bind("TechDisc", "WindStrength", (float)WindDrift.DefaultStrength,
                "How much of the game's own wind terms a simulated-path disc is given, 0 to 2, only read while TechDisc.SimulatedFlightWind is on. 1 is the shipped step's own accelerations - the same WindPushForce and the same drag delta the game would have applied to a disc it was flying itself, scaled by whichever TechDisc.WindDragShape is chosen. The default is 0.5, half of them, because those accelerations belong to a response the driven disc does not have: the game's own disc pitches up into a headwind, catches the lift the same airspeed adds and stays airborne, while a disc whose pose comes from a still-air path only slows. Measured at Minoka Springs YELLOW 1 with the whole acceleration on, a 5 m/s headwind took 40.8 m of carry off a path-driven disc where the same throw lost 14.1 m flown by the game's own aerodynamics, and a 5 m/s tailwind gave it 27.7 m back where the game's disc gained 1.7 m (analysis\\flight-comparison\\wind-minoka\\README.md); half of the acceleration is what a light wind is worth on a path, and a run that wants the shipped step's whole term asks for 1. Half is a stopgap, not a fit: at 0.5 a 5 m/s headwind still costs about 20 m where the game lost 14.1 m, a tailwind still gives back about 14 m where the game gained 1.7 m, and the crosswind - the one term that matched at 1, 11.7 m against the game's 13.1 m - drifts about 6 m instead. plans\\wind-refit-on-a-path.md sets the gate this number goes back to 1 for: the fitted shape agreeing with the game's flight at tee A and tee B on both discs. Until those rows are thrown and inside that gate, 0.5 stays the play default. Below that the wind moves the disc less than it moves a disc of the game's own; above 1 more. The bias the wind accumulates is held inside 15 m/s, because a disc 30 m/s off its path is not flying it any more, and a run that reaches that cap is said in the log. It is applied above 1 m off the ground only, both terms: a disc closer to the ground than that catches no wind, and what the wind already took off the path stays taken.");
            _techWindPushFraction = Config.Bind("TechDisc", "WindPushFraction", 1f,
                "How much of the wind's downwind push a simulated-path disc is given, on its own, 0 to 1, only read while TechDisc.SimulatedFlightWind is on. 1 is the shipped WindPushForce whole, and that is the value the measurement supports: at Minoka Springs YELLOW 1 a 5 m/s crosswind drifted the game's disc 13.1 m and the path's disc 11.7 m - a 1.4 m residual on an 84 m flight - with carry untouched on both sides, and doubling the wind roughly doubled the drift (25.5 m). This half is not expected to move. It is a switch because the two halves are fitted apart: an oblique wind (along and across at once) disagrees through one of them, and without a knob on the push there is no way to say which half a diagonal row's bias came from. 0 leaves the along-line drag alone and turns the crosswind off; the refit runs it at 1 at both tees (analysis\\flight-comparison\\wind-refit\\) and reports the oblique residuals against the game's drift.");
            _techWindDragShape = Config.Bind("TechDisc", WindResponse.ConfigKey, WindResponse.Key(WindResponse.DefaultShape),
                "Which drag the along-line wind is read through on a simulated-path disc: Shipped or Fitted, only read while TechDisc.SimulatedFlightWind is on. Shipped is a flat 1 of the shipped drag delta - the reference acceleration, and the shape every committed wind row of analysis\\flight-comparison\\wind-minoka was measured at. Fitted is WindResponse.cs's curve over the along-line air, which damps the two directions by different amounts because the half of the game's response that is missing is different on each side of it: a headwind's missing half is the lift and climb the same airspeed buys (the game's apex went 4.3 m to 7.3 m to 9.8 m and its duration 8.4 s to 9.9 s to 11.9 s from calm to 5 to 10 m/s), a tailwind's is the lift loss and early drop (the game gained 1.7 m where the whole delta gained 27.7 m). TechDisc.WindDragFraction multiplies whichever shape runs, so Shipped at 1 is the shipped acceleration whole and 0 is nothing along-line either way. The default is Shipped, and Fitted becomes the default only when the refit's gate is met - the fitted anchors right now carry one measured value, the 0.35 that landed a 5 m/s headwind at tee A's -14.4 m against the game's -14.1 m, and that row was thrown before the metre-high gate existed; the 2.5, 7.5 and 10 m/s anchors and the whole tail branch are inferred, and tee B (the Driving Range) and the Captain have never been thrown in a named wind. analysis\\flight-comparison\\wind-refit\\ is the route, its README is the fit and its residuals, and plans\\wind-refit-on-a-path.md is the gate. A row says which shape flew in its wind_drag_shape column, because a row that cannot say it cannot be fitted.");
            // The third wind term, and the one the other two were said to be impossible without: the
            // game's pitching moment, whose wind part walks a spinning disc's axis. WindLean.cs states
            // the law and where it was measured; the term is a pose change, not a force, so it does
            // not touch the line the path flew.
            _techWindLeanFraction = Config.Bind("TechDisc", WindLean.ConfigKey, (float)WindLean.DefaultFraction,
                "How much of the game's wind-driven pitching moment is walked onto the attitude of a disc flying a TechDisc.SimulatedFlight path, 0 to 1, only read while TechDisc.SimulatedFlightWind is on, and 1 - the law whole - by default. The game's AeroStep scales its pitching moment by the airspeed squared, the same factor that scales its drag, and a spinning disc answers that torque by walking the axis it spins about: a headwind raises the airspeed and walks the disc's axis harder the way its angle of attack is already walking it - toward hyzer while the disc flies nose-up, the other way while it flies nose-down - and a tailwind lowers the airspeed and takes the walk the other way. Only the moment's WIND part is read - the airspeed minus the disc's own speed - because the turnover the servers already put on the path is the disc's own moment and asking for it again would double it. 0 is exactly the attitude a simulated disc held before this existed. It is a separate switch from TechDisc.WindDragFraction and TechDisc.WindPushFraction because it is a separate term: those two move the disc's velocity and this moves its attitude, and a run that wants the carry and the drift without the turnover, or the turnover without the carry, asks for one of them. It is NOT scaled by TechDisc.WindStrength, whose 0.5 default stands in for a flight response the velocity terms never get; the rate is the game's own measured axis-walk law - moment over (jz - jxy) * mass * spin, with the game's 0.95 transverse damping on it - and that law is what analysis\\tuned-physics\\attitude-trails.md found reproducing the captured trails (0.13 to 0.19 rad/s of axis movement over a glide, reproduced to within 2.7 deg of roll with nothing fitted). Read on one of those captured trails' own frames, a 5 m/s headwind adds 1.5 deg/s of walk at the throw and 8.8 deg/s 3.5 s into the same flight, a 10 m/s headwind 3.3 and 20.2 deg/s, and a 5 m/s tailwind walks it back by 1.2 and 6.1 deg/s - against the 3 to 10 deg/s that disc's own calm moment already walks it. The walk is a roll about the line of flight, which is what a gyroscopic turn of the axis is and what leaves the angle of attack alone, and it mirrors with a lefty or a forehand throw through the sign of the spin. It is held inside 60 deg/s and inside 30 degrees off the attitude the path asked for, and a ceiling reached is said in the log. Its magnitude is derived from a calm-air measurement, not thrown in a wind: the check that would settle it is a Debug.AttitudeProbeFile trail of a simulated throw in a named wind against the mode=game trail of the same release at the same tee. Wind conditions for a test run come from Debug.WindOverride or a harness row's `wind` column, and a row says what it walked in its wind_lean_deg column.");
            // The other answer to the same gap between the game's flights and TechDisc's: not
            // flying a path the server computed, but moving the game's own aerodynamics to where
            // the server's flights are. The numbers are fitted offline by src\TechDiscPhysics from
            // the flights the measurement harness saved, so turning this on asks the server for
            // nothing and the disc is still flown by the game's own DiscFlightBehaviour, wind
            // included, on this hole's own terrain.
            _tunedFlight = Config.Bind("TechDisc", "TunedFlight", false,
                "Fly the disc on the game's own physics engine with a fitted tuning on top of it, so its flight lands where TechDisc's simulation says a throw lands. Off by default: the game's aerodynamics fly every disc exactly as installed. On, the game's DiscFlightBehaviour still flies the disc - its lift along the disc's own curve asset, its drag, its pitching moment, its spin bleed, its wind push, this hole's terrain and the game's scoring all as shipped - and the numbers from tuned-flight.cfg are put on those: the lift, drag and moment coefficients scaled, the angle they are read at shifted, the spin bled and the transverse spin damped per step, the mold's inertia tensor scaled, and the mold's turn and fade added as sideways acceleration in the shape TechDisc's model uses them. Nothing is requested from TechDisc for this, and it composes with Debug.NoWind for a measurement run. It is the alternative to TechDisc.SimulatedFlight, which flies a path the server computed instead, and the plugin writes this switch off for every selection but this one - normal play flies that path, because the app's default selection is TechDiscWithWind. It is put on a disc thrown with your Tech Disc: a disc thrown with the game's own controls, and a putt, fly the game's aerodynamics unmodified while it is on, because the fitted numbers are a Tech Disc correction measured on drive-shaped throws. TechDisc.AlwaysUseSelectedEngine, or an armed measurement run, is the exception, and a disc comes back to the game's unmodified aerodynamics the moment it touches anything. The app's radio switches this on for TunedBaseGameEngine and writes it off for the other three selections; a config that holds no TechDisc.FlightEngine value is read through this switch, and the plugin writes it back to match what it settled on.");
            _tunedFlightFile = Config.Bind("TechDisc", "TunedFlightFile", "",
                "Which tuning file TunedFlight reads. Empty looks for tuned-flight.cfg next to the mod's own files, then in the game's TechDiscInput data folder, then in analysis\\tuned-physics of the game's working folder - which is where dotnet run --project src\\TechDiscPhysics fit writes it. A bare name is looked for in those three places; a path with a separator in it is read as given. A file that cannot be read leaves the game's own aerodynamics alone and says so in the log.");
            // The selection the app's radio writes: one key, four values, in the order the panel
            // lists them. It is a string rather than three bools because the panel's radio has one
            // value and a file that holds one value cannot say two engines at once. The bound
            // default is empty, not an option's name: an empty value is no choice, which leaves a
            // config an older build left flying the engine its own switches named, and only a file
            // that names nothing and switched nothing falls back on the app's default - the Tech
            // Disc flight with the game's wind on it, the last option in the panel.
            _flightEngine = Config.Bind("TechDisc", "FlightEngine", "",
                "Which flight engine a disc thrown with your Tech Disc is flown on. The app's radio writes " +
                "this key, and its four options are its four values: BaseGameEngine is the game's own " +
                "physics engine exactly as installed, which moves nothing; TunedBaseGameEngine is that " +
                "engine with the tuning src\\TechDiscPhysics fitted onto it, read from tuned-flight.cfg; " +
                "TechDiscNoWind flies a path POST /v2/flights computed for the throw, in still air, on a " +
                "flat plane rather than this hole's terrain; TechDiscWithWind - the app's default, and the " +
                "engine a session falls back on when this key names nothing - flies that same path with the " +
                "game's own wind terms put on it. A disc thrown with the game's own controls, and every " +
                "putt, fly the game's own physics engine unmodified whatever this says - " +
                "TechDisc.AlwaysUseSelectedEngine, or an armed measurement run, is the exception, and a disc " +
                "comes back to the game's unmodified engine the moment it touches anything. An empty value - " +
                "what a fresh config holds - is read as no choice: the three switches this selection replaced - " +
                "TechDisc.SimulatedFlight, TechDisc.TunedFlight, TechDisc.SimulatedFlightWind - are still read " +
                "when this key names nothing, so a harness cfg or a file an older build left flies the engine " +
                "it was written to fly, and the plugin then writes those switches back to match what it " +
                "settled on. A value this build offers no engine under - SimpleTunedBaseGame among them, the " +
                "option that moved the release speed by a fitted gain and is gone from this build - is read " +
                "as no choice like any other, and " + FlightRule.OptionKey + " is then rewritten as whatever " +
                "no choice settled on.");
            // The wind box. It overrides the selection about the wind and about nothing else, so a
            // file that says the engine with wind in it and says the wind off cannot contradict
            // itself: the box wins, and the log says which box decided the air.
            _windOffAlways = Config.Bind("TechDisc", "ForceDisableWind", false,
                "Force the game's wind off, whichever flight engine is selected. On: WeatherManager.GetWindAtPos " +
                "answers calm for every sample a flight takes, so a disc the game's own aerodynamics fly feels " +
                "still air whatever the hole's CourseCondition says, and no wind term is put on a disc flying a " +
                "simulated path. It overrides the selection's own wind either way, so it silences the wind the " +
                "TechDiscWithWind option asks for, and a wind named by Debug.WindOverride or by a harness row's " +
                "`wind` column is answered calm while it is on - Debug.NoWind is the harness's own version of " +
                "the same calm. Off (normal play): the hole's own wind is in the flight, and " +
                "TechDiscWithWind puts the game's wind terms on a path. It changes nothing about which engine " +
                "flies a disc, and it does not make a session a measurement run - your own swings and putts fly " +
                "the game's own physics engine unmodified with it on or off.");
            // The override box. Off is normal play: the selection is a Tech Disc correction, so it
            // is used for a disc thrown with a Tech Disc throw, and a disc thrown with the mouse -
            // or putted - flies the game's engine exactly as installed.
            // On says "I know how this disc was thrown; fly the selected engine anyway".
            _alwaysSelected = Config.Bind("TechDisc", "AlwaysUseSelectedEngine", false,
                "Always use the selected flight engine, however the disc was thrown. Off (the default, and normal " +
                "play): the engine TechDisc.FlightEngine selects applies to a disc thrown with your Tech " +
                "Disc, and a disc thrown with the game's own controls or thrown as a putt flies the game's own " +
                "physics engine unmodified. On: the engine that selection names flies every disc, your own " +
                "swings and putts included. Both settings hand the disc back to the game's unmodified engine the " +
                "moment it comes into contact with anything - ground, a trunk, a chain, the basket, a bush - and a " +
                "measurement run already flies the engine under test on every throw of it without this box, " +
                "because comparing two engines is what such a run is for. One selection cannot be put on a swing " +
                "of the game's own controls with this box: a simulated path is computed by POST /v2/flights from " +
                "a throw's own speed, spin, hyzer, nose and launch, and a swing made with the mouse reports none " +
                "of them until the disc has left, so such a disc flies the game's engine with the tuning this " +
                "option's other two selections lay on it, and only a throw your Tech Disc sent, a harness row, or " +
                "a throw Controls.ReplayKey throws again carries numbers a path can be asked for. That is how one " +
                "throw is compared on two engines: swing, move the selection, press the repeat key.");
            // The putting box. Off is normal play and is the game's own putting mode: the game's putt
            // swing throws the disc at a speed it takes from the distance to the basket, none of the
            // Tech Disc's numbers go on it, and the game's engine flies it. On asks for the throw the
            // person actually made: a Tech Disc throw thrown in putting mode keeps its numbers and
            // flies the selected engine. Putts swung with the game's own controls are the game's
            // either way - they are not Tech Disc throws - and the config's Launch.* values are not a
            // Tech Disc throw either, so a harness still refuses to write them onto a putt swing.
            _puttingUsesSelected = Config.Bind("TechDisc", "PuttingUsesSelectedEngine", false,
                "Don't use the game's putting mode for Tech Disc throws. Off (the default, and normal " +
                "play): throwing your Tech Disc while the game is in putting mode throws a game putt - the " +
                "game takes the speed from how far the basket is, none of the Tech Disc's numbers go on the " +
                "disc, and the game's own physics engine flies it unmodified. On: a Tech Disc throw thrown " +
                "in putting mode is thrown as the throw it was reported - its own speed, spin, hyzer, nose " +
                "and launch go on the disc and it flies the engine TechDisc.FlightEngine selects, like any " +
                "other Tech Disc throw. A putt you throw with the game's own controls flies the game's own " +
                "engine either way, because it is not a Tech Disc throw, and a putt the Tech Disc itself " +
                "reported is a putt and keeps its own numbers either way.");
            // One key that says this session exists to test an engine, so the engine under test is
            // flown on every throw of it - including the throws made with the game's own controls,
            // which is how the runs that fitted the tuning were thrown.
            _testEngine = Config.Bind("Debug", "TestFlightEngine", false,
                "This session is testing a flight engine on purpose. On: the engine TechDisc.FlightEngine " +
                "selects flies every throw however it was thrown - a throw made with the " +
                "game's own controls and a putt included - so two engines can be compared on the same swings. Off " +
                "(normal play): your own swings and putts fly the game's own physics engine unmodified. The " +
                "measurement harness says the same thing without this key, through Debug.RecordFlight, " +
                "Debug.ThrowScriptFile, Debug.FixDisc, Debug.NoWind, Debug.WindOverride, Debug.AeroProbeFile or " +
                "Debug.AttitudeProbeFile. Either way a disc returns to the game's own engine the moment it comes " +
                "into contact with anything, except foliage in a measurement run, where Debug.MaxFoliageHits " +
                "decides what still counts as a clean flight.");

            // The driving range: the course the engines are tested on. On by default, because the
            // flat field and its still air are what this mod exists to measure; it is offered rather
            // than forced - playing the card is the only thing it does - and Debug.DrivingRangeOnHole,
            // which flattens a hole of another course, stays off.
            _drivingRangeCourse = Config.Bind("TechDisc", "DrivingRangeCourse", true,
                "Add the Driving Range to the game's course lists: a course that is one huge flat " +
                "field with nothing on it and no wind, built at runtime over the scene and the hole of " +
                "the layout TechDisc.DrivingRangeBaseLayout names. It is there because every flight " +
                "comparison in this repo needs a hole whose ground is one height and whose air does not " +
                "move: on a real hole the fairway tilts, the wind gusts and swings 53 degrees " +
                "(plans\\game-physics-vs-techdisc.md's R4) and a drive that clips a tree is discarded " +
                "rather than measured. It is offered rather than forced: playing that course is the only " +
                "thing this key does - no other hole is touched, and every course the game ships stays in " +
                "the list beside it. On by default, because the field's one-height ground and still air " +
                "are what this mod's flights are measured against; off puts the course lists back to " +
                "exactly what the game ships. " +
                "The field is the course's own ground and the course's own weather, not Debug.NoWind: " +
                "a run that wants a headwind at the range still names one. It is offered in " +
                DrivingRange.LayoutOptions.Length + " layouts over the one field, differing only in the " +
                "air over it - " + DrivingRange.LayoutListText() + " - because a layout of a course in " +
                "this game carries a scene, a hole, a par, a length, a difficulty and one weather " +
                "record, and of those only the weather moves a disc. Play a layout and its wind comes " +
                "with it into the hole, so the HUD's wind label, the round's weather line and the wind " +
                "column of a flight all say the same air.");
            _drivingRangeLayout = Config.Bind("TechDisc", "DrivingRangeLayout", "",
                "Which of the Driving Range's layouts the air over the field comes from, matched loosely " +
                "(light, moderate, strong, strong breeze, driving_range_strong and calm each name one): " +
                DrivingRange.LayoutListText() + ". It answers only where the round names no layout - a " +
                "Debug.DrivingRangeOnHole run flattening somebody else's hole, or a round that says it " +
                "is the range without saying which layout of it - because the layout pressed on the " +
                "card is the wind the person playing it asked for and a file must not overwrite a pick. " +
                "Empty, the default, is " + DrivingRange.WindText(DrivingRange.DefaultLayoutIndex) + ": " +
                "the calm field every flight comparison of this repo was thrown on, so a measurement " +
                "run written before these layouts existed flies the same air as it did. A name that " +
                "matches nothing is said in the log and the calm field is flown.");
            _drivingRangeBaseLayout = Config.Bind("TechDisc", "DrivingRangeBaseLayout", "",
                "Which layout the Driving Range borrows its scene and its hole from, matched loosely " +
                "(Canon, canon_bronze and Canon_Bronze_CourseLayout.asset name the same layout). Empty, " +
                "the default, takes the first loaded layout whose scene this build can load, preferring " +
                "Canon_Park because that is the scene a measurement run of this repo reached offline. " +
                "A name that matches nothing is said in the log and the card is not added: the field has " +
                "to stand in a scene the game can load, and this build ships Canon_Park, " +
                "MapleHill_Unified and Nothern Pine.");
            _drivingRangeOnHole = Config.Bind("Debug", "DrivingRangeOnHole", false,
                "Harness only, and off by default: make the hole that is loaded the driving range, " +
                "whatever course it belongs to - the course's terrain off as ground and as paint, a flat " +
                "plane in its place, its trees and ground detail cleared, the props on the vegetation, " +
                "obstacle and water layers switched out, nothing out of bounds, and the hole's weather " +
                "replaced with the weather TechDisc.DrivingRangeLayout names - the calm field with that " +
                "key empty. This is how a measurement run reaches the field when the course card is not " +
                "the way to a tee: the offline solo front end is the game's own, and a mod can ask it " +
                "for a card but not insist. It changes the ground under a hole of another course, so it " +
                "is a harness switch and tools\\mod.cmd play-normal writes it off.");
            _rangeWorldProbe = Config.Bind("Debug", "RangeWorldProbe", false,
                "Harness only, and off by default: log what the loaded scene holds, one line per root " +
                "object - its name, its layer, whether it is on, how many renderers and colliders stand " +
                "under it, how far from the tee and which components it carries. The driving range clears " +
                "the scene down to an empty flat field, and this is how that clearing rule is written " +
                "against what a course actually contains rather than against a guess about its layers. It " +
                "changes nothing in the scene; it only says what is there.");

            // A measurement run that drives the game itself. Reaching a tee used to need injected
            // keys and the F12/F9/F10 UI driver, which reach Unity only while a desktop owns the
            // foreground; MeasurementRun.cs presses the game's own buttons from inside the process
            // instead, which needs no foreground and nobody at the machine. These are read once, at
            // Awake, because they describe a run rather than a thing to change between throws.
            MeasurementRun.Enabled = Config.Bind("Debug", "MeasurementAutoRun", false,
                "Harness only, and off by default: this run drives the game to a tee by itself and then throws " +
                "one row of Debug.ThrowScriptFile per throw. The game's own menu buttons are pressed from inside " +
                "the process (Button.onClick.Invoke), so no key and no pointer is sent and the run works with the " +
                "workstation locked or with nobody at the machine - injected keys reach Unity only while a desktop " +
                "owns the foreground. The route is the game's own solo front end: the build's dialog is dismissed, " +
                "SOLO is pressed, the card Debug.AutoRunCourseCard names is played, a layout is picked and PLAY " +
                "loads the round; from then on the run throws one row and waits for the hole " +
                "Debug.RestartHoleAfterThrowSec restarts puts back on the tee. It presses at most 20 buttons, never " +
                "presses anything once a hole is loaded, and says in the log every button it found and every press " +
                "it made. tools\\mod.cmd play-normal writes false.").Value;
            MeasurementRun.CourseNeedle = Config.Bind("Debug", "AutoRunCourseCard", "Driving Range",
                "Which course card the auto-run plays, matched case-insensitively against the text the card's own " +
                "label components hold. 'Driving Range', the default, is the card TechDisc.DrivingRangeCourse " +
                "offers; the daily challenge is a card of the same shape, which is why the text rather than the " +
                "position picks between them. When no card's text matches, the run plays Debug.AutoRunCardIndex and " +
                "says so in the log.").Value;
            MeasurementRun.CardIndex = Config.Bind("Debug", "AutoRunCardIndex", -1,
                "Press this card of the course list instead of matching its text: 0 is the first card the list " +
                "prints. -1, the default, means match Debug.AutoRunCourseCard. The order of the list is the game's, " +
                "so this is the fallback for a build whose card text cannot be read.").Value;
            MeasurementRun.LayoutNeedle = Config.Bind("Debug", "AutoRunLayoutCard", "",
                "Which layout entry the auto-run picks on the course page, matched the same way a card is matched. " +
                "Empty, the default, takes the first entry the page offers. On the driving range the entries are " +
                "the course's layouts and each one's text names the wind it flies, so a run that names its wind per " +
                "row wants 'Calm' here: the field calm under it, and the row the only wind in the throw.").Value;
            MeasurementRun.StepSec = Config.Bind("Debug", "AutoRunStepSec", 1.2f,
                "How long the auto-run waits between looks at the screen. A screen the game changes on its own - the " +
                "course list arriving after SOLO - is read on the next look, so this is the run's patience.").Value;
            MeasurementRun.ThrowAfterSec = Config.Bind("Debug", "AutoRunThrowAfterSec", 3f,
                "How long after the tee reads ready the auto-run asks for its first throw. The player state says " +
                "ReadyToThrow before the game has finished putting the player on the pad, and a swing asked for in " +
                "that moment is a swing the game refuses.").Value;
            MeasurementRun.LogButtons = Config.Bind("Debug", "AutoRunLogButtons", true,
                "Say the buttons the auto-run found, with their hierarchy paths and their text, whenever that list " +
                "changes. The list is how the route of a later build is written again from the log rather than from " +
                "a screenshot, and it is what shows a dialog the run has to dismiss. On, because a run is watched " +
                "through the log.").Value;

            TechDiscLink.BaseUrl = _techBaseUrl;
            TechDiscLink.TokenFile = _techTokenFile;
            TechDiscLink.ApplyThrowToLaunch = _techApplyToLaunch;
            TechDiscLink.RecentWindowSec = _techRecentWindowSec;
            TechDiscLink.RequestTimeoutSec = _techTimeoutSec;
            TechDiscLink.InvertHyzer = _techInvertHyzer;
            TechDiscLink.InvertSpin = _techInvertSpin;
            TechDiscLink.InvertNose = _techInvertNose;
            TechDiscLink.PullDiscNumbers = _techDiscPresets;
            TechDiscLink.LogThrows = _techLogThrows;
            TechDiscLink.ThrowLogFile = _techThrowLog;
            TechDiscLink.AutoThrow = _techAutoThrow;
            TechDiscLink.LaunchMode = _launchMode;
            ThrowStyle.Enabled = _techAutoArm;

            SimulatedFlight.FlightOption = _techSimulatedFlight;
            SimulatedFlight.FlightDropOption = _techFlightDropM;
            SimulatedFlight.FlightWaitOption = _techFlightWaitSec;
            SimulatedFlight.WindOption = _techSimWind;
            SimulatedFlight.WindStrengthOption = _techWindStrength;
            SimulatedFlight.WindDragFractionOption = _techWindDragFraction;
            SimulatedFlight.WindPushFractionOption = _techWindPushFraction;
            SimulatedFlight.WindDragShapeOption = _techWindDragShape;
            SimulatedFlight.WindLeanFractionOption = _techWindLeanFraction;
            TunedFlight.Enabled = _tunedFlight;
            TunedFlight.CfgFile = _tunedFlightFile;
            TunedFlight.Load();
            // Which engine a disc is let fly on. FlightRule.cs holds the rule; this hands it the
            // selection, the wind box, the three switches the selection replaced, the override box,
            // and the harness keys that say a session is measuring.
            FlightEngine.OptionEntry = _flightEngine;
            FlightEngine.WindOffOption = _windOffAlways;
            FlightEngine.CycleKeyEntry = _engineKey;
            FlightEngine.ReplayKeyEntry = _replayKey;
            FlightEngine.DebugControls = _debugControls;
            FlightEngine.SimulatedFlightOption = _techSimulatedFlight;
            FlightEngine.TunedFlightOption = _tunedFlight;
            FlightEngine.PathWindOption = _techSimWind;
            FlightEngine.AlwaysSelected = _alwaysSelected;
            FlightEngine.PuttingSelected = _puttingUsesSelected;
            FlightEngine.TestEngine = _testEngine;
            FlightEngine.NoWind = _noWind;
            FlightEngine.WindOverride = _windOverride;
            FlightEngine.RecordFlight = _recordFlight;
            FlightEngine.FixDisc = _fixDisc;
            FlightEngine.ThrowScriptFile = _throwScriptFile;
            FlightEngine.AeroProbeFile = _aeroProbeFile;
            FlightEngine.AttitudeProbeFile = _attitudeProbeFile;

            // The course of one flat field. These three are the whole of it: the card in the
            // game's lists, the layout it borrows, and the harness switch that puts the field on
            // the loaded hole. DrivingRangeWorld.Tick is what builds the field.
            DrivingRangeWorld.OfferCourse = _drivingRangeCourse != null && _drivingRangeCourse.Value;
            DrivingRangeWorld.ForceOnHole = _drivingRangeOnHole != null && _drivingRangeOnHole.Value;
            DrivingRangeWorld.WantedBase = _drivingRangeBaseLayout == null ? ""
                                                                            : (_drivingRangeBaseLayout.Value ?? "");
            DrivingRangeWorld.WantedLayout = _drivingRangeLayout == null ? ""
                                                                          : (_drivingRangeLayout.Value ?? "");
            DrivingRangeWorld.Probe = _rangeWorldProbe != null && _rangeWorldProbe.Value;

            // The understable disc pack: off, the bag is what the round dealt. UnderstablePack.Tick
            // is what feeds the bag once a round is loaded.
            UnderstablePack.Enabled = _understablePack != null && _understablePack.Value;

            // Make the config say one thing. A file that names an engine through one of the three
            // switches the app's selection replaced is honoured - such a file was written to fly
            // something - and the selection key and those switches are then written back to match
            // what was settled on, so a config cannot hold two engines and the app's radio shows
            // what this session is actually flying.
            SettleFlightOption();

            StatusHud.LaunchOn = _tuneOn;
            StatusHud.ShowHud = _showHud;
            StatusHud.TechLaunchDeg = _launchDeg;
            StatusHud.KeepCourseAngle = _keepCourseAngle;
            StatusHud.LaunchMode = _launchMode;

            AngleLines.ShowLines = _showAngleLines;

            Log.LogInfo($"{PluginName} v{PluginVersion} awake (IL2CPP build, BepInEx 6)");
            // Whether a throw made with the other arm moves the game's stance: said at Awake,
            // because a forehand throw that flies backhand looks like a bad throw rather than
            // like a switch that is off.
            Log.LogInfo("forehand switching " +
                        (_techAutoArm != null && _techAutoArm.Value
                            ? "on: a Tech Disc throw made with the other arm moves the game's throwing style before the disc is released (TechDisc.AutoSwitchArm)"
                            : "off: TechDisc.AutoSwitchArm is false, so the game keeps its stance and the F key is the only switch"));

            var harmony = new Harmony(PluginGuid);
            // Patch each method by hand rather than PatchAll: a patch that does not bind
            // is otherwise invisible, and the calibration table depends on all four.
            Patch(harmony, typeof(InputHandler), nameof(InputHandler.OnPowerUp), typeof(InputProbe), nameof(InputProbe.OnPowerUpPostfix), null, null);
            Patch(harmony, typeof(InputHandler), nameof(InputHandler.OnDiscAngle), typeof(InputProbe), nameof(InputProbe.OnDiscAnglePostfix), null, null);
            // The solo front end's controller, caught where the game binds and enables it: this
            // build's front end is a Unity UIElements screen, so the auto-run's UGUI button walk
            // reads nothing on it and the run starts its round on this instance's own start call.
            Patch(harmony, typeof(SoloModeViewController), "BindView", typeof(SoloControllerProbe), nameof(SoloControllerProbe.OnBind), null, null);
            Patch(harmony, typeof(SoloModeViewController), "OnEnable", typeof(SoloControllerProbe), nameof(SoloControllerProbe.OnEnable), null, null);
            // The disc is pinned in a prefix on ThrowDisc: that is the moment the game has the
            // player and the disc in hand and has not built the Throw from them yet.
            Patch(harmony, typeof(PlayerBehaviour), nameof(PlayerBehaviour.ThrowDisc), typeof(InputProbe), nameof(InputProbe.ThrowDiscPostfix), typeof(DiscGuard), nameof(DiscGuard.Prefix));
            Patch(harmony, typeof(DiscBehaviour), nameof(DiscBehaviour.Throw), typeof(InputProbe), nameof(InputProbe.DiscThrowPostfix), typeof(LaunchTuner), nameof(LaunchTuner.Prefix));
            Patch(harmony, typeof(Throw), nameof(Throw.ThrowComplete), typeof(InputProbe), nameof(InputProbe.ThrowCompletePostfix), null, null);
            Patch(harmony, typeof(InputLineVisuals), nameof(InputLineVisuals.OnPlayerStateChanged), null, null, typeof(VisualsGuard), nameof(VisualsGuard.Prefix));
            // The game's frame rule that walks a player standing near the tee pad back to the
            // pad's own spot at 1 m per second - the thing that turned a step into a brief
            // sidestep that faded back to the lie. The prefix skips it while the mod holds a
            // stepped position and lets it run every other frame.
            Patch(harmony, typeof(Dgm.PlayerInput), "UpdatePlayerPositionOnTeepad", null, null, typeof(SideStep), nameof(SideStep.TeepadPrefix));
            // The arrow keys' seam: the game's own mouse-look callback, so the keyboard's look
            // input is raised where the mouse's is and `lookInput` holds the arrow on the frame
            // the game turns the aim. It raises the game's own onLeftStickInputChanged event -
            // what its mouse look raises - and on a frame where no arrow is held it raises
            // nothing at all. A prefix on PlayerInput.Update was measured first and never ran:
            // Unity IL2CPP calls a MonoBehaviour's Update through its own invoker, which keeps
            // the method pointer Harmony did not replace; a method the game calls from its own
            // code, which is how MouseLook is called, patches the way these others do.
            Patch(harmony, typeof(Dgm.InputHandler), nameof(Dgm.InputHandler.MouseLook),
                  typeof(AimKeys), nameof(AimKeys.MouseLookPostfix), null, null);
            // Option C's one lever into the game's own physics: while a disc is being driven
            // along a simulated path, that disc's aerodynamics step is skipped, so the game is
            // not pushing the disc the simulation is holding. Every other disc, and every
            // frame that is not driving one, runs it untouched. FixedUpdate is the game's own
            // message here, which on this IL2CPP build is the one kind of patch measured to
            // load and never run, so the handback line in the log says whether it fired.
            Patch(harmony, typeof(DiscFlightBehaviour), "FixedUpdate", null, null,
                  typeof(FlightGuard), nameof(FlightGuard.Prefix));
            // The tuned flight: the game's own aerodynamic step, with the fitted numbers put on
            // each of its seams. Five patches, because the game's flight is five methods, and each
            // one is edited where the game reads it - the coefficient the disc's curve asset
            // returned, the angle it was read at, the spin the step bleeds, the tensor the throw
            // wrote, and the turn and fade the shipped aerodynamics have no term for. Every one
            // of them declines to touch anything while the tuning is off or a simulated path is
            // driving this disc, and the log counts the frames each fired.
            // Patch helper's order is postfix first, then prefix - the order the calls above
            // use, so a pair reads as its two halves in that order too. The angle goes on the
            // three curve reads as a prefix, because the method that computes it is compiled into
            // the step by IL2CPP and a patch on that body was measured to fire 0 times; the same
            // is true of the mold's tensor setter, so that edit rides on Throw.
            Patch(harmony, typeof(DiscFlightBehaviour), "AngularDragForce",
                  typeof(TunedFlight.AngularDragPatch), nameof(TunedFlight.AngularDragPatch.Postfix),
                  typeof(TunedFlight.AngularDragPatch), nameof(TunedFlight.AngularDragPatch.Prefix));
            Patch(harmony, typeof(DiscFlightCurves), "GetCl",
                  typeof(TunedFlight.LiftCurvePatch), nameof(TunedFlight.LiftCurvePatch.Postfix),
                  typeof(TunedFlight.LiftCurvePatch), nameof(TunedFlight.LiftCurvePatch.Prefix));
            Patch(harmony, typeof(DiscFlightCurves), "GetCd",
                  typeof(TunedFlight.DragCurvePatch), nameof(TunedFlight.DragCurvePatch.Postfix),
                  typeof(TunedFlight.DragCurvePatch), nameof(TunedFlight.DragCurvePatch.Prefix));
            Patch(harmony, typeof(DiscFlightCurves), "GetCm",
                  typeof(TunedFlight.MomentCurvePatch), nameof(TunedFlight.MomentCurvePatch.Postfix),
                  typeof(TunedFlight.MomentCurvePatch), nameof(TunedFlight.MomentCurvePatch.Prefix));
            Patch(harmony, typeof(DiscFlightBehaviour), "Throw",
                  typeof(TunedFlight.ThrowPatch), nameof(TunedFlight.ThrowPatch.Postfix),
                  null, null);
            Patch(harmony, typeof(DiscFlightBehaviour), "FixedUpdate",
                  typeof(TunedFlight.TurnFadePatch), nameof(TunedFlight.TurnFadePatch.Postfix),
                  null, null);
            Patch(harmony, typeof(Throw), nameof(Throw.ThrowComplete),
                  typeof(TunedFlight), nameof(TunedFlight.ThrowCompletePostfix), null, null);
            // The wind, off, for a measurement run. Two overloads, because the aerodynamics step
            // reads the three-argument one and something else may read the two-argument one; a
            // prefix on each answers calm, and WindHarness counts the samples it answered so a
            // run says whether the patch fired rather than assuming it did.
            Patch(harmony, typeof(WeatherManager), nameof(WeatherManager.GetWindAtPos), null, null,
                  typeof(WindGuards), nameof(WindGuards.PrefixTwoArgs),
                  new[] { typeof(UnityEngine.Vector3), typeof(float) });
            // The gust overload's third parameter is `out float`, which in this build's metadata
            // is a by-ref type: asking AccessTools for a plain float finds nothing, and a wind
            // patch that does not bind is a wind patch that never ran.
            Patch(harmony, typeof(WeatherManager), nameof(WeatherManager.GetWindAtPos), null, null,
                  typeof(WindGuards), nameof(WindGuards.PrefixGust),
                  new[] { typeof(UnityEngine.Vector3), typeof(float), typeof(float).MakeByRefType() });
            // What the disc hit. The game's own collision callback on the disc names the layer it
            // met (Terrain, TerrainTrees, Obstacles, Chains, Basket, ...), which is how a throw
            // that flew into a tree is told from a throw that landed in the fairway; a discarded
            // data item is decided from that, not from a distance that looks short.
            Patch(harmony, typeof(DiscCollision), "OnCollisionEnter",
                  null, null, typeof(CollisionProbe), nameof(CollisionProbe.Prefix));
            // The foliage sweep: grass, bush and tree impacts are registered here, and the disc
            // banks off foliage rather than only bouncing off it, so a touch of a tree branch
            // that a collision callback never sees still shows up.
            Patch(harmony, typeof(FoliageImpactSystem), nameof(FoliageImpactSystem.Register),
                  null, null, typeof(FoliageProbe), nameof(FoliageProbe.Prefix));
            // What the game reads about the ground, answered with the driving range's one plane -
            // only while a hole of that course is loaded, and the original read every other hole.
            // Three reads because the game asks three ways: the height a disc is grounded at, the
            // heightmap's own normalized height, and the surface texture a resting disc is given.
            Patch(harmony, typeof(Terrain), nameof(Terrain.SampleHeight), null, null,
                  typeof(DrivingRangeWorld.DrivingRangeGroundPatches),
                  nameof(DrivingRangeWorld.DrivingRangeGroundPatches.SampleHeightPrefix));
            Patch(harmony, typeof(TerrainData), nameof(TerrainData.GetInterpolatedHeight), null, null,
                  typeof(DrivingRangeWorld.DrivingRangeGroundPatches),
                  nameof(DrivingRangeWorld.DrivingRangeGroundPatches.InterpolatedHeightPrefix));
            Patch(harmony, typeof(SurfaceMapper), nameof(SurfaceMapper.GetMainTexture), null, null,
                  typeof(DrivingRangeWorld.DrivingRangeGroundPatches),
                  nameof(DrivingRangeWorld.DrivingRangeGroundPatches.MainTexturePrefix));
            // The surface in the layer-mix form too, because the surface mapper reads the ground in
            // both: a field whose friction depended on where the disc landed is not a flat field.
            Patch(harmony, typeof(SurfaceMapper), nameof(SurfaceMapper.GetTextureMix), null, null,
                  typeof(DrivingRangeWorld.DrivingRangeGroundPatches),
                  nameof(DrivingRangeWorld.DrivingRangeGroundPatches.TextureMixPrefix));
            // A field has no edge a disc can be out of, so the borrowed scene's own out-of-bounds
            // areas answer "inside" while the range is what is being played.
            Patch(harmony, typeof(OutOfBoundsManager), nameof(OutOfBoundsManager.IsInOBAreaCheck), null, null,
                  typeof(DrivingRangeWorld.DrivingRangeBoundsPatches),
                  nameof(DrivingRangeWorld.DrivingRangeBoundsPatches.ObCheckPrefix));
            Patch(harmony, typeof(OutOfBoundsManager), nameof(OutOfBoundsManager.IsPointInsidePlayArea), null, null,
                  typeof(DrivingRangeWorld.DrivingRangeBoundsPatches),
                  nameof(DrivingRangeWorld.DrivingRangeBoundsPatches.InsidePlayAreaPrefix));
            // The driving range has to be in the game's master course list before a scene's own screens
            // build themselves from it, and those screens are built in Start calls of the scene that
            // loads. A Harmony patch cannot reach that moment: patching the course picker's view
            // controller was measured never to fire (Unity IL2CPP calls a MonoBehaviour's own messages
            // through its invoker), patching the two-line course-list getter never fired either (IL2CPP
            // compiles such a getter into its callers, and the version that did fire read the getter back
            // through itself and ended the game), and patching the grid's AddElement - the game code that
            // fills a list - bound cleanly and still never fired, because that method is a generic
            // instantiation this build shares rather than one it compiles. The scene-loaded event comes
            // between the scene's Awake calls and its Start calls, so this is the moment the list can
            // still be written before a scene reads it. What it puts there is the course entry, not a
            // card: the COURSES grid was measured to draw the courses its own prefab carries, and the
            // card is the open work of plans\todo-left-open.md item 16.
            // This build's Il2CppInterop refuses to convert a managed method into a UnityAction:
            // ConvertDelegate registers the generated delegate class and the injection rejects it
            // ("Base class Il2CppSystem.Object is value type"), measured on the 2026-12-16 game
            // build - the same refusal Course Studio met, and its runbook says to work around in
            // code rather than in the loader. The refusal must not abort Load(): everything below
            // these two lines - the injected MonoBehaviours, the frame loop, the panel - is what the
            // mod is. The scene-loaded offer degrades instead: DrivingRangeWorld.OfferForScene is
            // retried from the frame loop's Tick, so the course is still offered, a frame later than
            // the screens built from the list would have read it.
            try
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded +=
                    (UnityAction<UnityEngine.SceneManagement.Scene, UnityEngine.SceneManagement.LoadSceneMode>)
                        DrivingRangeSceneLoaded;
            }
            catch (Exception e)
            {
                Log.LogWarning($"the scene-loaded hook could not be subscribed on this build's interop ({e.Message}) - " +
                               "the driving range offer falls back to the frame loop, one frame after the screens it feeds");
            }
            Log.LogInfo($"Harmony patches applied: {harmony.GetPatchedMethods().Count()}");
            // What else loads through this loader, and which of it sits on the game's throw. Said at
            // load rather than after a round nobody could explain: see Coexistence.cs.
            Coexistence.ReportAtLoad();

            // The same delegate conversion, for the harness's power-input sample line. Unload
            // null-checks _powerListener, so a refusal here leaves the mod whole and only silent.
            try
            {
                _powerListener = (UnityAction<Vector2>)OnPowerInputChanged;
                InputHandler.onPowerInputChanged.AddListener(_powerListener);
            }
            catch (Exception e)
            {
                _powerListener = null;
                Log.LogWarning($"the power-input listener could not be subscribed on this build's interop ({e.Message}) - " +
                               "the Debug.LogSamples power lines will not print");
            }

            // Injected MonoBehaviours: Il2CppInterop builds the native side of the type, and
            // Unity then calls their Update() on them like any other component. This loader's
            // Il2CppInterop refuses every injection against the 2026-12-16 game build (Unity
            // 6000.6): its Class::Init signature scan is exhausted on the new GameAssembly and the
            // base class then reads as a value type - the same refusal Course Studio met, and its
            // runbook says to handle it in code rather than in the loader. So each component is
            // attempted and its loss said, not thrown: Load() is what installs everything else,
            // and the patches above are in either way. What the game is missing is said once, as a
            // list, after the attempts.
            var go = new GameObject("TechDiscInput_PoC");
            GameObject.DontDestroyOnLoad(go);
            var missing = new List<string>();
            Inject<ScriptedThrow>(go, "the frame loop - the F9/F10/F12 keys, a throw's auto-release, the side step and the arrow-key aim", missing);
            Inject<TechDiscLink>(go, "the Tech Disc link - throws from the API never arrive and nothing is armed", missing);
            Inject<StatusHud>(go, "the on-screen panel", missing);
            Inject<AngleLines>(go, "the aiming dashes on the view", missing);
            try
            {
                SimulatedFlight.Create();
            }
            catch (Exception e)
            {
                missing.Add(nameof(SimulatedFlight));
                Log.LogWarning($"SimulatedFlight could not be injected on this build's interop ({e.Message}) - no disc flies a Tech Disc flight path; the game's own engine flies every disc");
            }
            try
            {
                FlightRecorder.Create();
            }
            catch (Exception e)
            {
                missing.Add(nameof(FlightRecorder));
                Log.LogWarning($"FlightRecorder could not be injected on this build's interop ({e.Message}) - no flight telemetry is recorded");
            }
            if (missing.Count > 0)
                Log.LogWarning($"this build's interop refuses to inject {missing.Count} of the mod's own components ({string.Join(", ", missing)}): " +
                               "the game runs the mod's patches on its throw seams, but nothing of the mod's own runs - no Tech Disc throws, no keys, no panel. " +
                               "These come back with a loader whose Il2CppInterop injects into this game's Unity 6000.6.");
            Log.LogInfo("Hotkeys: F9 tap = UI pointer step, F9 hold = scripted throw; F10 tap = sample log, F10 hold = launch override; F12 tap = UI driver mode, F12 hold = game debug UI");
            Log.LogInfo($"side step: Z steps left, X steps right of the aim you are holding, Backspace walks back to the lie. " +
                        $"One press is one step ({(_sideStepM != null ? _sideStepM.Value : 1f):0.##} m, {(_sideStepM != null ? _sideStepM.Value : 1f) * 3.28084:0.#} ft) taken over " +
                        $"{(_sideStepSecs != null ? _sideStepSecs.Value : 0.45f):0.00} s, up to {(_sideStepMaxM != null ? _sideStepMaxM.Value : 1f):0.##} m " +
                        $"({(_sideStepMaxM != null ? _sideStepMaxM.Value : 1f) * 3.28084:0.#} ft) from the lie either way (Controls.SideStepMaxM), and the mod holds you there - " +
                        $"the game's own walk-back to the lie or the tee pad no longer takes it away - so the throw (yours, or a Tech Disc throw " +
                        $"releasing itself) leaves from that position. Nothing is held while the game's own lean-out is moving you. " +
                        $"{(_sideStep != null && _sideStep.Value ? "on" : "off")} (Controls.SideStep)");
            Log.LogInfo($"aim keys: the arrow keys steer the aim as the mouse does - up and down " +
                        $"raise or lower the launch angle, left and right turn the direction sideways. " +
                        $"They raise the game's own look input, so the turn is the game's own rate, its " +
                        $"own +-30 degree cap and its own tee-pad limit, and the disc leaves along the aim " +
                        $"you steered to - which is the aim the box's angle line, the dash on the view and " +
                        $"the drift line all read. " +
                        $"{(_aimKeys != null && _aimKeys.Value ? "on" : "off")} (Controls.AimKeys), " +
                        $"push {AimKeys.StrengthText()} (Controls.AimKeyStrength; the game reads a stick " +
                        $"under 0.20 as nothing, so that is the floor)");
            // Whether this launch stands the player in the other throwing hand. Said at Awake,
            // because a game that starts left-handed because a test run left this key set is a
            // machine handed over wrong, not a measurement.
            Log.LogInfo("lefty harness: " + LeftyHarness.DescribeMode() +
                        (_leftyProbe != null && _leftyProbe.Value
                            ? "; Debug.LeftyProbe is on, so the build's side arithmetic is logged on the first frame"
                            : "; Debug.LeftyProbe is off"));
            Log.LogInfo("THROW SOURCE: " + ThrowSourceName() + " - it is always the Tech Disc, and it is shown on screen too (Debug.ShowStatusHud)");
            Log.LogInfo($"TechDisc link: listening from launch; play token {TechDiscTokenStore.Describe(TechDiscTokenStore.ReadToken(TechDiscTokenStore.TokenPath(_techTokenFile.Value), out _))} " +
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
                        "numbers are never written onto a putt, whatever Launch.Enabled says" +
                        (_puttingUsesSelected != null && _puttingUsesSelected.Value
                            ? " - EXCEPT HERE: TechDisc.PuttingUsesSelectedEngine is on, so a Tech Disc throw " +
                              "thrown in putting mode keeps its own numbers and flies the selected engine"
                            : " (TechDisc.PuttingUsesSelectedEngine is off)"));
            // Whether the disc flies on the game's own physics or a TechDisc simulation, and which
            // of the four selections this session flies. Said at Awake because the difference is the
            // whole flight, and the reason it can look wrong is the wind one of them does not have.
            Log.LogInfo("FLIGHT PHYSICS: " + FlightPhysicsText());
            // The tuning the game's own aerodynamics are flying with, said at Awake: a disc that
            // flies differently from every other run of this mod is the wrong conclusion if a
            // fitted tuning was loaded and nobody said it was.
            Log.LogInfo("FLIGHT TUNING: " + TunedFlight.StartupText());
            // Which engine flies which disc, and what bends that rule, said at Awake next to the two
            // switches it comes from: "this disc flew like the game's own although a flight option was
            // on" is the wrong conclusion when the rule - or the override box - is what decided it.
            Log.LogInfo("WHICH ENGINE FLIES A DISC: " + FlightEngine.StartupText());
            // The switch on the keys that measure or drive the game rather than play it, said before
            // the keys it governs: F9 doing nothing is the wrong conclusion to draw when this is off,
            // and so is a harness key that someone expected a measurement file to have turned off.
            Log.LogInfo(FlightEngine.DebugControlsText());
            // The key that moves the selection in game, said at Awake beside the selection itself:
            // a person who presses and sees the engine line stay put needs the reason in the log,
            // which is either an empty Controls.EngineKey or a name this build already uses.
            Log.LogInfo(FlightEngine.CycleKeyText());
            // The key that throws the last throw again, said beside the key that moves the engine: a
            // press that repeats nothing needs its reason in the log, which is an empty
            // Controls.ReplayKey, a name the game already binds, or Debug.EnableDebugControls off.
            Log.LogInfo(FlightEngine.ReplayKeyText());
            // Whether a disc flying a simulated path is given a wind. It is the one thing the
            // path cannot have come from the servers, so a flight that lands short of the same
            // throw's other run is the wrong conclusion if a wind term was armed and unsaid.
            Log.LogInfo("PATH WIND: " + SimulatedFlight.WindStartupText());
            // The three harness switches, said at startup: a flight that reads different from
            // another run's is the wrong conclusion if the wind was off, a file of rows was
            // driving the throws, or the aim was turned off a tree.
            Log.LogInfo("WIND: " + WindHarness.StartupText());
            Log.LogInfo("MEASUREMENT: " + ThrowScript.StartupText());
            Log.LogInfo("TEE: " + HoleHarness.StartupText());
            Log.LogInfo("DISC: " + DiscHarness.StartupText());
            // The pack of extra discs, said at startup: which molds go into the round's bag, with
            // their numbers, is what a session may throw - and what the selector will label them
            // with, because the pack carries no artwork.
            Log.LogInfo("UNDERSTABLE DISC PACK: " + UnderstablePack.StartupText());
            Log.LogInfo("AUTO-RUN: " + MeasurementRun.StartupText());
            // The course of one flat field, said at startup: whether a card was added to the game's
            // menus, and whether the holes of this session are fields rather than the courses they
            // belong to, is the difference between two runs of the same engine.
            Log.LogInfo("COURSE: " + DrivingRange.StartupText(DrivingRangeWorld.OfferCourse,
                                                            DrivingRangeWorld.ForceOnHole,
                                                            DrivingRangeWorld.WantedBase,
                                                            DrivingRangeWorld.WantedLayout));
            Log.LogInfo("TELEMETRY: " + (FlightRecorder.RecordOn != null && FlightRecorder.RecordOn.Value
                ? $"recording each throw to {FlightRecorder.Path_()}" +
                  $" (tag '{(FlightRecorder.SessionTag == null ? "" : FlightRecorder.SessionTag.Value)}')"
                : "off - no flight rows are written (Debug.RecordFlight)"));
        }

        /// <summary>
        /// What the launch seam does when this session starts, in the words the log and the
        /// panel use: writing from the config file, waiting for a Tech Disc throw to arm one,
        /// or leaving every throw to the game's own swing. A Launch.Enabled a test run left
        /// switched on is said plainly, because with nothing armed it is what throws - that is
        /// the state that used to change a throw made with a mouse, so it is worth reading off
        /// the first line rather than deducing from a config file.
        /// </summary>
        private static string WritesAtLaunch()
        {
            if (LaunchOverride.Writes(_tuneOn.Value, false, false))
                return "the mod writes on throws: the launch override is armed (Launch.Enabled, or a Tech Disc throw's numbers)";
            return "nothing armed yet: the game's own swing gives every throw its speed, spin, hyzer, nose and angle " +
                   "until a Tech Disc throw arrives and arms its numbers" +
                   (_tuneOn.Value ? "" : " (Launch.Enabled is off)");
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
        /// The selection, written into the file the plugin reads.
        ///
        /// TechDisc.FlightEngine is the one key the app's radio writes. A config that names nothing
        /// there and holds one of the three switches the selection replaced - SimulatedFlight,
        /// TunedFlight, SimulatedFlightWind - is read as the engine that switch names, because such
        /// a file, a harness cfg or one an older build left, was written to fly it, and reading it
        /// as the app's new default would change a flight nobody asked to have changed. Then both
        /// are written to agree: the selection key gets the engine that was settled on, and the
        /// three switches get the state that engine needs, so the file says one engine and the
        /// radio shows it. A file that already agrees is not rewritten.
        ///
        /// A value that names nothing this build offers is the other case worth saying out loud: it
        /// is read as no choice, exactly as an empty value is, and the settle then writes the key as
        /// whatever no choice settled on. SimpleTunedBaseGame - the option that put a fitted gain on
        /// the release speed - is gone from this build and lands in that case rather than being read
        /// into the option nearest its name.
        /// </summary>
        private void SettleFlightOption()
        {
            var option = FlightEngine.Effective(out var chosenBy);
            var held = FlightEngine.RawOption();
            WriteFlightOption(option);

            if (chosenBy != null)
                Log.LogInfo("flight engine " + FlightRule.Key(option) + " - " + chosenBy + ", because " + FlightRule.OptionKey +
                            " names nothing; that key and the three switches the selection replaced are " +
                            "written to match it, so this file says one engine");
            if (held.Length > 0 && !FlightRule.TryParseOption(held, out _))
                Log.LogInfo(FlightRule.OptionKey + " held '" + held + "', which this build offers no engine " +
                            "under, so it is read as no choice and rewritten as " + FlightRule.Key(option) +
                            "; the four this build offers are " + FlightRule.Key(FlightRule.Options[0]) + ", " +
                            FlightRule.Key(FlightRule.Options[1]) + ", " + FlightRule.Key(FlightRule.Options[2]) +
                            " and " + FlightRule.Key(FlightRule.Options[3]) +
                            ", and the three switches the selection replaced are written to match");
        }

        /// <summary>
        /// Put `option` into the config: the selection key, and the three switches that selection
        /// replaced set to the state this engine needs. One writer for both things that choose an
        /// engine - the settle at startup, and one press of the cycle key in game - so the two
        /// cannot leave the file holding two engines, and so a choice made on the tee is kept the
        /// same way a choice made in the panel is: in the file, under the key the next launch reads.
        ///
        /// The switches are written because they are still what the two engines drive at runtime,
        /// and because a file that names an engine two ways is read differently by the panel, by
        /// tools\mod.cmd status and by a build before the selection. The wind switch follows
        /// FlightRule.WindFlies, so TechDisc.ForceDisableWind still outranks the option that asks
        /// for a wind.
        /// </summary>
        internal static void WriteFlightOption(FlightEngineOption option)
        {
            var want = FlightRule.Key(option);
            var wantPath = FlightRule.KindOf(option) == FlightEngineKind.SimulatedPath;
            var wantTuned = FlightRule.KindOf(option) == FlightEngineKind.TunedGameEngine;
            var wantWind = FlightRule.WindFlies(option, FlightEngine.ForceDisableWind());

            var changed = false;
            if (_flightEngine != null && _flightEngine.Value != want)
            { _flightEngine.Value = want; changed = true; }
            if (_techSimulatedFlight != null && _techSimulatedFlight.Value != wantPath)
            { _techSimulatedFlight.Value = wantPath; changed = true; }
            if (_tunedFlight != null && _tunedFlight.Value != wantTuned)
            { _tunedFlight.Value = wantTuned; changed = true; }
            if (_techSimWind != null && _techSimWind.Value != wantWind)
            { _techSimWind.Value = wantWind; changed = true; }

            if (changed) _cfg?.Save();
        }

        /// <summary>
        /// One press of the cycle key: the selection moves to the next option the panel lists and is
        /// written into the config, so it is the selection on the next throw, on the next launch and
        /// in the pane's engine line on its next redraw. The press changes nothing else - it is the
        /// selection, not the wind box, not the override box, and not which discs the engine is put
        /// on, which FlightRule's rule still decides.
        ///
        /// A disc already in flight keeps the engine it left with: every engine asks
        /// FlightEngine.DecideForThrow at the release, so a press mid-flight cannot take an engine
        /// away from a disc that is flying on one, which is the same reason a contact hands it back.
        /// </summary>
        internal static void CycleFlightEngine()
        {
            var from = FlightEngine.Effective(out _);
            var to = FlightRule.Next(from);
            WriteFlightOption(to);
            // The tuned option's line and the press's own sentence both say what the tuning is, so
            // the file is looked for at the press rather than left to the next throw: a press that
            // moves to the tuned option is the moment a person wants to know whether there is one.
            if (FlightRule.KindOf(to) == FlightEngineKind.TunedGameEngine) TunedFlight.Load();

            var line = "flight engine: " + FlightRule.Key(from) + " -> " + FlightRule.Key(to) +
                       " (" + FlightRule.PositionText(to) + ", of the four the panel lists) - " +
                       FlightRule.OptionText(to, FlightEngine.ForceDisableWind()) + "; " +
                       FlightRule.OptionKey + " written to the config and the three switches the " +
                       "selection replaced written to match it, so this choice is kept through a " +
                       "restart. The pane's engine line reads " +
                       "\"" + FlightRule.PanelEngineLine(to, FlightEngine.ForceDisableWind(),
                                                          TunedFlight.HasTuning) + "\" " +
                       "and the next throw flies it; a disc already in flight keeps the engine it " +
                       "left with";
            // Which discs the new option is put on. The selection moved; whether that reaches a swing
            // made with the game's own controls is the rule's answer, and a press that moves the
            // selection with TechDisc.AlwaysUseSelectedEngine off reaches only the throws the Tech
            // Disc sent. This is the press at which "I changed the engine and the disc flew the same"
            // is said, so the answer is printed here, from the same Decide the release calls.
            line += ". " + FlightRule.PressedReachText(to, FlightEngine.ForceDisableWind(),
                                                       FlightEngine.AlwaysOn(), FlightEngine.PuttingUsesSelected(),
                                                       TunedFlight.HasTuning);
            var repeat = FlightEngine.ReplayKeyWord();
            line += ". " + (repeat == null
                       ? FlightRule.ReplayKeyKey + " names no key, so this press cannot be tested on the " +
                         "throw that just flew - the comparison would be between two swings that are " +
                         "not the same swing"
                       : FlightRule.ReplayKeyKey + " (" + repeat + ") throws the last throw again on the " +
                         "engine held now, which is how one throw is compared on two engines: swing, " +
                         "press " + FlightRule.DefaultEngineKey + " to move the selection, press " + repeat);
            // What the new option needs that the old one did not, said at the press rather than
            // left to a throw that then does not do what the line just promised.
            if (FlightRule.KindOf(to) == FlightEngineKind.SimulatedPath)
                line += ". A path is asked of the TechDisc servers at the release, so the link " +
                        "needs its play token and its address for this option to fly a path";
            else if (FlightRule.KindOf(to) == FlightEngineKind.TunedGameEngine)
                line += ". The tuning is read from " +
                        (string.IsNullOrEmpty(TunedFlight.SourcePath)
                            ? "tuned-flight.cfg, which has not been read yet - it is read again at " +
                              "the next throw, and says so if nothing is there"
                            : TunedFlight.SourcePath);
            Log.LogInfo(line);
        }

        /// <summary>
        /// What flies a disc in this session, in the words the log uses: the selection, whether it
        /// asks for a path or the game's own aerodynamics, what is moved on top of the game's engine,
        /// and whether there is any air in the flight. A flight that reads different from another
        /// run's is the wrong conclusion unless the record says which engine and which wind ran.
        /// </summary>
        private static string FlightPhysicsText()
        {
            var option = FlightEngine.SelectedOption();
            if (FlightRule.KindOf(option) == FlightEngineKind.SimulatedPath)
            {
                var air = FlightEngine.WindOnDisc()
                    ? "with the game's own wind terms put on it: the request itself carries no wind field, so " +
                      "the path is a still-air path and the air is added to the disc beside it " +
                      "(TechDisc.SimulatedFlightWind, WindStrength, WindDragFraction)"
                    : "on a path computed in still air (that request carries no wind field, so the hole's breeze " +
                      "is not in the path the servers returned and no wind term is put on it"
                      + (FlightEngine.ForceDisableWind() ? ", which TechDisc.ForceDisableWind forces calm either way" : "") + ")";
                return "TECHDISC SIMULATION (" + FlightRule.Key(option) + ") - a Tech Disc throw's disc flies the " +
                       "path POST /v2/flights returned for it, " + air + ", on a flat plane rather than this hole's " +
                       "terrain; the game keeps the throw, the grounding, the lie and the scoring, and the disc is " +
                       "handed back at the first touch of the real ground or when the path runs out, still spinning " +
                       "about its own axis at the spin the throw released with - the disc's spin comes from the throw " +
                       "and its lean from the direction the path's disc faces, because a turn read between two of the " +
                       "path's attitude samples is the disc's spin come back aliased, and a lean written into the same " +
                       "angular velocity as a spin makes the body turn about an axis off its own, which wobbles a disc " +
                       "that is flying its line perfectly (DiscAttitude.cs) " +
                       "(TechDisc.SimulatedFlight)";
            }

            var moved = FlightEngine.Selected() == FlightEngineKind.TunedGameEngine
                ? "with TechDisc's fitted tuning on it "
                : "exactly as installed, which moves nothing ";
            return "THE GAME'S OWN PHYSICS ENGINE, " + moved + "(" + FlightRule.Key(option) + ") - every disc is " +
                   "flown by DiscFlightBehaviour, " +
                   (FlightEngine.ForceDisableWind()
                       ? "in still air, because TechDisc.ForceDisableWind answers calm whatever the selection asks for"
                       : "the hole's own wind included") + ", as it has always been in this mod; no flight path " +
                   "is requested";
        }

        /// <summary>Called for every scene the game loads, from the scene-loaded event. The driving
        /// range's entry in the game's master course list is written here, because the screens built from
        /// that list are built in this scene's Start calls and an Update - where the rest of this mod's
        /// work runs - comes a frame after them. The rest of the course's work is untouched: the field
        /// still waits for a hole, and the frame loop still keeps the entry in the lists.</summary>
        private static void DrivingRangeSceneLoaded(UnityEngine.SceneManagement.Scene scene,
                                                    UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            DrivingRangeWorld.OfferForScene(scene.name);
        }

        /// <summary>
        /// One injected component on the mod's object, and its loss said out loud: an interop that
        /// refuses the injection throws, and Load() is what installs everything else - an
        /// uncaught refusal here took the whole plugin down on the 2026-12-16 build.
        /// </summary>
        private static void Inject<T>(GameObject go, string whatItCarries, List<string> missing) where T : UnityEngine.Component
        {
            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<T>();
                go.AddComponent<T>();
            }
            catch (Exception e)
            {
                missing.Add(typeof(T).Name);
                Log.LogWarning($"{typeof(T).Name} could not be injected on this build's interop ({e.Message}) - {whatItCarries} is missing");
            }
        }

        /// <summary>
        /// One patch, with the failure said out loud: on IL2CPP a patch that does not
        /// bind costs nothing at build time and simply never logs.
        /// </summary>
        /// <summary>
        /// One patch, named by method. `paramTypes` is there for the methods this build has more
        /// than one of - WeatherManager.GetWindAtPos has two overloads, and AccessTools.Method
        /// with no types picks neither. A method that is not in this build warns and is skipped,
        /// which is how a harness patch on a build that renamed it says so instead of failing.
        /// </summary>
        /// The solo front end's own controller, caught by the patches above: the auto-run starts
        /// its round on it when the screen holds no UGUI button to press, which is every screen of
        /// this build - its front end is a Unity UIElements screen.
        internal static SoloModeViewController SoloController;

        private static void Patch(Harmony harmony, Type target, string method,
                                  Type postHolder, string postfix, Type preHolder, string prefix,
                                  Type[] paramTypes = null)
        {
            var m = paramTypes == null ? AccessTools.Method(target, method)
                                       : AccessTools.Method(target, method, paramTypes);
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

        /// Catches the solo front end's controller when the game binds or enables it - the way
        /// Course Studio catches it on its selector hook. This build's front end is a Unity
        /// UIElements screen, so the auto-run's UGUI button walk reads nothing on it and the run
        /// starts its round on this instance's own start call instead.
        internal static class SoloControllerProbe
        {
            internal static void OnBind(SoloModeViewController __instance)
            {
                TechDiscInputPlugin.SoloController = __instance;
            }

            internal static void OnEnable(SoloModeViewController __instance)
            {
                TechDiscInputPlugin.SoloController = __instance;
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
                // How much of this disc's direction the arrow keys turned, measured against the aim
                // the game held before they touched it and off the vector the game itself handed
                // over, so the throw's launch line says what the keyboard put on the disc.
                AimKeys.NoteRelease(throwingDirection);
                Log.LogInfo($"hook: PlayerBehaviour.ThrowDisc dir={throwingDirection} " +
                            $"aim={StatusHud.Deg((float)AngleProjection.ElevationDeg(throwingDirection.x, throwingDirection.y, throwingDirection.z))} " +
                            $"nose={noseAngle:0.00} hyzer={hyzerAngle:0.00} " +
                            $"lineDeviation={throwPenalty.lineAimdeviationPercentage:0.00} runupDeviation={throwPenalty.runupDeviationPercentage:0.00}");
            }

            // The launch state the rigid body actually receives. This is the row a
            // TechDisc calibration table is built from: one line per throw.
            [HarmonyPatch(typeof(DiscBehaviour), nameof(DiscBehaviour.Throw))]
            internal static void DiscThrowPostfix(DiscBehaviour __instance, Throw t)
            {
                if (t == null) return;
                // The disc that flew before this one leaves the panel's distance line as this one
                // does: the distance under the throw's numbers belongs to the disc that flew with
                // them, so a second disc thrown with the same numbers cannot inherit the first's
                // landing.
                LaunchState.NoteRelease();
                // The throw this disc left with, kept for the key that throws it again. Read here
                // rather than at PlayerBehaviour.ThrowDisc because this is the launch state the rigid
                // body is about to receive - after anything the mod wrote onto it - and a repeat has
                // to reproduce what the disc actually left with, however it was thrown. The aim it was
                // released along goes in beside the elevation: what a repeat carries is an angle above
                // an aim, and the next lie holds a different aim.
                ThrowReplay.NoteThrow(LaunchState.Source, LaunchState.ThrownThrowId,
                                      t.launchSpeed, t.launchRPM, t.initialHyzerAngle,
                                      t.initialNoseAngle, t.throwPenalties.offAxisTorque,
                                      ElevationDeg(t),
                                      LaunchState.ReleaseAimKnown ? LaunchState.AimPitchDeg : float.NaN,
                                      t.forehand, t.lefty, t.isPutt, DiscName(t),
                                      t.direction.x, t.direction.y, t.direction.z,
                                      t.startPosition.x, t.startPosition.y, t.startPosition.z);
                // Option C, when it is on and a path for this throw is on hand: the disc's pose
                // as the game left it is the start, and the path only ever moves it from there.
                // With the option off this returns without looking at anything.
                SimulatedFlight.AttachTo(__instance, t);
                // Where the disc left from, and the side step the player stood at when it
                // left: the two together are how a shifted position is read back from a throw,
                // because a drift line measures the flight against the aim line from the start
                // and so cannot see a start that moved.
                // What the hole's own wind is, and the count of samples the harness answered
                // calm or with a named wind, reset for this throw: a flight is compared against
                // the air it flew through, and the TechDisc simulation's path has none in it at
                // all. The release direction goes in because a named wind is written against it:
                // -5/0/0 is a 5 m/s headwind for this throw whichever way it was aimed.
                WindHarness.BeginThrow(t.direction);
                var sp = t.startPosition;
                var step = SideStep.ReleaseText();
                var steer = AimKeys.ReleaseText();
                Log.LogInfo($"launch: mph={t.launchSpeed:0.0} rpm={t.launchRPM:0.0} " +
                            $"hyzer={t.initialHyzerAngle:0.0} nose={t.initialNoseAngle:0.0} " +
                            $"oatTorque={t.throwPenalties.offAxisTorque:0.00} elev={ElevationDeg(t):0.0} " +
                            $"putt={t.isPutt} forehand={t.forehand} lefty={t.lefty} disc={DiscName(t)} " +
                            $"discpin={DiscHarness.Describe()} " +
                            $"source={LaunchState.Source} " +
                            $"flight={SimulatedFlight.FlightNote()} " +
                            $"wind={WindHarness.Describe()} " +
                            $"start=({sp.x:0.0}, {sp.y:0.0}, {sp.z:0.0})" +
                            (step == null ? "" : $" sidestep={step}") +
                            (steer == null ? "" : $" aimkeys={steer}"));
                // The flight itself, sampled from here: the apex, the first touch of the ground,
                // the roll from that touch to the final lie, and everything the disc hit. The
                // game's distance is a line to the final lie with the roll inside it, which is
                // not the quantity a simulated path ends at, so both halves are recorded.
                FlightRecorder.BeginThrow(__instance, t);
                // The watch on this disc's completion: launch: above is written, throw landed: below
                // is the game's own Throw.ThrowComplete. A disc that never gets that line is said by
                // Coexistence.Tick rather than left as a round that simply did not advance.
                Coexistence.NoteLaunch($"disc={DiscName(t)}, source={LaunchState.Source}, putt={t.isPutt}");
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
                    // The distance the panel prints under the throw's numbers, for the disc this
                    // mod released with those numbers. A game-controls swing records null, because
                    // there is no Tech Disc throw on the box for it to sit under.
                    LaunchState.NoteLanding(m);
                    Log.LogInfo($"throw landed: distance={m:0.0} m ({m * 3.28084:0.0} ft) " +
                                $"basket={isInsideBasket} putt={__instance.isPutt} " +
                                $"penalized={__instance.wasPenalized} duration={__instance.duration:0.0}s " +
                                $"disc={DiscName(__instance)} source={LaunchState.Source}");
                    // Which way the disc left the aim line. The launch line says a hyzer
                    // angle was written; this says which side it actually curved to, which
                    // is the only way to know the sign convention matches the Tech Disc's.
                    var drift = LateralDriftFt(__instance, endPosition);
                    if (drift != null) Log.LogInfo(drift);
                    // Close the row for this throw: first touch and roll beside the game's own
                    // distance, and the flags that say whether it hit something.
                    FlightRecorder.NoteComplete(__instance, endPosition, isInsideBasket);
                    // The named wind, if this throw flew one, stops being answered here - after
                    // the row was written, so the row carries it. Between throws the wind zone,
                    // the audio and the HUD get the hole's own reading back.
                    WindHarness.EndThrow();
                    // The disc completed: the watch stops for it, and the next launch starts a new one.
                    Coexistence.NoteComplete();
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
        /// The wind, off. One prefix per `GetWindAtPos` overload: while Debug.NoWind is on each
        /// answers calm and counts the sample, so the launch line says whether a patch that bound
        /// actually ran - a patch that binds and never runs is this build's known hazard, and
        /// "wind off" that never fired would quietly be "wind on".
        /// </summary>
        [HarmonyPatch]
        internal static class WindGuards
        {
            [HarmonyPatch(typeof(WeatherManager), nameof(WeatherManager.GetWindAtPos))]
            internal static bool PrefixTwoArgs(ref UnityEngine.Vector3 __result) =>
                WindHarness.WindPrefix(ref __result);

            [HarmonyPatch(typeof(WeatherManager), nameof(WeatherManager.GetWindAtPos))]
            internal static bool PrefixGust(ref UnityEngine.Vector3 __result, ref float gustFactor) =>
                WindHarness.WindPrefixGust(ref __result, ref gustFactor);
        }

        /// <summary>
        /// The disc, pinned. A prefix on `PlayerBehaviour.ThrowDisc` that puts the fixed disc in
        /// the player's hand before the game builds the Throw from it, while Debug.FixDisc is on.
        /// Said at the launch line as `discpin=`, and the mold is in every telemetry row, so a
        /// run that quietly kept changing discs cannot be read as a run that did not.
        /// </summary>
        [HarmonyPatch(typeof(PlayerBehaviour), nameof(PlayerBehaviour.ThrowDisc))]
        internal static class DiscGuard
        {
            internal static void Prefix(PlayerBehaviour __instance) => DiscHarness.Apply(__instance);
        }

        /// <summary>
        /// The disc's own collision callback, read and passed on: the layer the disc met, the
        /// name of the object, the point. Nothing is changed. A throw that flew into a tree is a
        /// data item this task discards and re-throws a few degrees over, not a throw flown
        /// through the tree, so the only thing taken from it is which layer it met.
        /// </summary>
        [HarmonyPatch]
        internal static class CollisionProbe
        {
            [HarmonyPatch(typeof(DiscCollision), "OnCollisionEnter")]
            internal static void Prefix(DiscCollision __instance, UnityEngine.Collision collision)
            {
                if (collision == null) return;
                try
                {
                    var c = collision.collider;
                    if (c == null) return;
                    var go = c.gameObject;
                    var layer = go == null ? "?" : UnityEngine.LayerMask.LayerToName(go.layer);
                    var name = go == null ? "?" : go.name;
                    var point = collision.contacts.Length > 0
                        ? collision.contacts[0].point
                        : (_disc() == null ? UnityEngine.Vector3.zero : _disc().transform.position);
                    FlightRecorder.NoteCollision(string.IsNullOrEmpty(layer) ? "(no layer)" : layer, name, point);
                    // The same contact is the end of a borrowed engine: a disc flying a simulated
                    // path is handed back, a disc flying the tuned numbers stops being tuned, and
                    // from this frame the game's own unmodified aerodynamics fly the rest of the
                    // flight. Which body met it comes from the component that was called - the
                    // collision's other side is terrain or a tree, which has no body to name the
                    // disc by - so a disc that is not the one flying, another player's disc or a
                    // throw's collisions after its flight ended, changes nothing, and each engine
                    // holds its own guard against the overlap at the hand the disc left.
                    var rb = __instance == null ? null
                        : __instance.rb != null ? __instance.rb : __instance.GetComponent<UnityEngine.Rigidbody>();
                    FlightEngine.NoteContact(rb,
                        (string.IsNullOrEmpty(layer) ? "(no layer)" : layer) + " " + name);
                }
                catch (Exception e)
                {
                    Log.LogWarning($"disc collision probe: {e.Message}");
                }
            }

            private static DiscBehaviour _disc() => UnityEngine.Object.FindAnyObjectByType<DiscBehaviour>();
        }

        /// <summary>
        /// The foliage sweep: grass, bush and branch impacts are registered here. It is the
        /// visual and audio system, but it is called where the disc met foliage, and foliage
        /// moves a disc (plans\game-physics-vs-techdisc.md's foliage push), so a branch a
        /// collision callback never raised still counts as a hit.
        /// </summary>
        [HarmonyPatch]
        internal static class FoliageProbe
        {
            [HarmonyPatch(typeof(FoliageImpactSystem), nameof(FoliageImpactSystem.Register))]
            internal static void Prefix(UnityEngine.Vector3 worldPos, float speed)
            {
                FlightRecorder.NoteFoliage(worldPos, speed);
                // A branch banks the disc off, and no collision callback says so, so this is the
                // other half of "the disc touched something". In a measurement run it is not: see
                // FlightEngine.NoteFoliageContact.
                FlightEngine.NoteFoliageContact(speed);
            }
        }

        /// <summary>
        /// Option C's aerodynamics switch: while the simulated flight drives a disc, that
        /// disc's own aerodynamics step is skipped, so gravity, lift, drag and the wind are not
        /// pushing a disc the path is holding. Everything else about the flight behaviour runs
        /// untouched, and every other disc runs untouched: the ground blend, the grounding
        /// test and the rest of DiscBehaviour.FixedUpdate stay in charge, which is what lets
        /// the handback happen at the real ground.
        /// </summary>
        [HarmonyPatch]
        internal static class FlightGuard
        {
            [HarmonyPatch(typeof(DiscFlightBehaviour), "FixedUpdate")]
            internal static bool Prefix(DiscFlightBehaviour __instance)
            {
                if (!SimulatedFlight.Drives(__instance)) return true;
                SimulatedFlight.NoteAeroStepSkipped();
                return false;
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
                // Said for every throw, before any of the returns below: what the aim of this disc
                // was, and whether a release record stood behind it at all. The repeat key reads it
                // from the postfix, and it is the prefix that takes the record.
                LaunchState.ReleaseAimKnown = hasRelease;
                if (hasRelease)
                {
                    // The box and the dash say the aim this disc left with, for as long as it is
                    // in the air, so the number on the screen is the number on the disc.
                    LaunchState.AimPitchDeg = releaseAim;
                    LaunchState.AimDirWorld = releaseDir;
                }

                var tuneOn = _tuneOn != null && _tuneOn.Value;
                var putting = t.isPutt;
                // A putt swing takes a putt's numbers and refuses a drive's: the game says
                // which swing this is, and the throw the link brought back says which of the
                // two it is. Said before the write rule, because this is the case where numbers
                // were armed and this disc is not the one to take them. TechDisc.PuttingUsesSelected
                // Engine is read here rather than remembered at Awake, because it is the same value
                // the engine rule is read with at this release and the two must answer one throw
                // the same way.
                var armedIsPutt = TechDiscThrowState.IsPutt;
                var puttingUsesSelected = FlightEngine.PuttingUsesSelected();

                if (LaunchOverride.LeftToTheGame(putting, armedIsPutt, puttingUsesSelected))
                {
                    LaunchState.Source = "game controls";
                    LaunchState.ThrownThrowId = null;
                    if (LaunchOverride.Armed)
                    {
                        Log.LogInfo($"putt: the game's own putt throws - the numbers from techdisc throw " +
                                    $"{LaunchOverride.ThrowId ?? "?"} were dropped, nothing was written, " +
                                    "and the stance that throw asked for with them");
                        LaunchOverride.Clear();
                        TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenPutt);
                        // A drive that asked for the other arm and then lost its numbers to a
                        // putt must not have its stance move owed to a later disc.
                        ThrowStyle.Forget();
                    }
                    return;
                }

                // Whether the mod touches this disc at all: a throw whose numbers are armed -
                // a Tech Disc throw's, or Launch.Enabled with the config's values - is written,
                // anything else leaves with the game's own launch state.
                if (!LaunchOverride.Writes(tuneOn, putting, armedIsPutt, puttingUsesSelected))
                {
                    LaunchState.Source = "game controls";
                    LaunchState.ThrownThrowId = null;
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
                    // The angle the disc takes is the mapped angle turned over when this disc is a
                    // forehand disc or a left-hand one: the game mirrors a throw's spin with the arm
                    // and the hand but tilts the disc the same way in world terms either way, so a
                    // throw that is the mirror of a right-handed backhand one has to have its angle
                    // turned over to fade on its own side. Both flags are the disc's own, read here
                    // rather than from the Tech Disc record, because the disc flies with the hand it
                    // was built with and the hand warning says so when the two differ. The rule and
                    // the four flights it comes from are TechDiscThrowState.HyzerForDisc; the number
                    // it lands on is reported back there, so the arrow on the box is the number on
                    // the disc.
                    var discHyzer = TechDiscThrowState.HyzerForDisc(hyzer, t.forehand, t.lefty);
                    var whyNegated = TechDiscThrowState.HyzerNegatedBecause(t.forehand, t.lefty);
                    t.initialHyzerAngle = discHyzer;
                    changed += $" hyzer->{discHyzer:0.0}" +
                               (whyNegated == null ? "" : $" ({whyNegated}, negated)");
                    if (discHyzer != hyzer)
                        TechDiscThrowState.RecordReleaseValue("hyzerAngle", discHyzer);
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
                    // A repeated throw carries its own release angle, and it is the one number armed
                    // in a shape other than the one it was thrown with: the angle the last disc left
                    // with ABOVE the aim it left along (ThrowReplay), because the next lie aims
                    // somewhere else and an absolute elevation on a different aim would throw the disc
                    // into the ground on a downhill lie and into the sky on an uphill one. That angle
                    // goes over the aim this release holds, so Add mode reproduces it; the hole's own
                    // tilt is not added a second time, because the recorded angle already carries the
                    // tilt the original disc left with. Where no aim was recorded for the throw, the
                    // armed number is the elevation above the horizontal and Replace shape is the only
                    // way to land on it.
                    // Known from the id on the armed numbers rather than from a flag set at the press:
                    // the press that armed these numbers is one throw ago, and a Tech Disc throw that
                    // arrives after it arms its own numbers over the same memory. The id is what says
                    // which throw the numbers on this disc came from, so it is what says whether this
                    // disc is a repeat.
                    var repeating = armed && LaunchOverride.ThrowId != null &&
                                    LaunchOverride.ThrowId.StartsWith(ThrowReplay.ReplayIdPrefix,
                                                                      StringComparison.OrdinalIgnoreCase);
                    bool replace = !repeating && _launchMode != null &&
                                   _launchMode.Value.Trim().StartsWith("Replace", StringComparison.OrdinalIgnoreCase);
                    if (repeating && ThrowReplay.RepeatIsAbsolute) replace = true;
                    // The base the armed angle meets: the aim the player is holding (up positive,
                    // 0 = level), or that plus what the game adds on this hole. The same base the
                    // panel's angle line and the dash on the view print - and for a repeat the aim
                    // alone, which is what makes the number on the panel read as the throw's own.
                    float base_ = repeating && !ThrowReplay.RepeatIsAbsolute
                              ? (float.IsNaN(aim) ? gameElev : aim)
                              : float.IsNaN(aim) ? gameElev
                              : (_keepCourseAngle != null && _keepCourseAngle.Value ? aim + courseMod : aim);
                    float total = replace ? launchDeg : base_ + launchDeg;
                    t.direction = WithElevation(t.direction, total);
                    LaunchState.TotalDeg = total;
                    changed += $" elev->{total:0.0}" +
                               (repeating
                                   ? (ThrowReplay.RepeatIsAbsolute
                                          ? $" (repeat: {launchDeg:0.0} above the horizontal - the throw it repeats was released with no aim recorded)"
                                          : $" (repeat: aim {base_:0.0} + {launchDeg:0.0} above it)")
                                   : replace ? $" (replace: tech {launchDeg:0.0})"
                                             : $" (game {base_:0.0} + tech {launchDeg:0.0})") +
                               (float.IsNaN(courseMod) ? ""
                                    : repeating
                                        ? $", course tilt {courseMod:0.0} not added (a repeat carries the tilt the throw it repeats left with)"
                                        : $", course tilt {courseMod:0.0} " +
                                          (_keepCourseAngle != null && _keepCourseAngle.Value ? "kept" : "dropped"));
                }
                // A measurement row may turn the throw sideways a few degrees. The aim is the
                // mouse's and the harness cannot reach the mouse, so this is the only way a throw
                // that met a tree is re-thrown a few degrees over it without touching the
                // elevation it was just set to: the yaw is about `up`, so the launch angle the
                // line above wrote is left exactly as it was. A row's own offset adds to the
                // config's, and both at 0 change nothing at all.
                var yaw = _aimOffsetDeg.Value + ThrowScript.AimOffsetDeg;
                if (Math.Abs(yaw) > 1e-4f)
                {
                    t.direction = ThrowScript.Yaw(t.direction, yaw);
                    changed += $" aim->{yaw:+0.0#;-0.0#;0.0} deg right";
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
                // A measurement row is a throw the harness made, not a throw the account sent,
                // and a record that says which row it was is the record a dataset is read from.
                if (armed)
                {
                    var tid = LaunchOverride.ThrowId ?? "?";
                    // A repeated throw says which throw it repeats, because the numbers on the disc
                    // are that throw's and not a Tech Disc throw's: `source=repeat 2 of techdisc throw
                    // 1795136250` and `source=repeat 1 of game controls` are the two readings a
                    // translated throw is checked from.
                    if (tid.StartsWith(ThrowReplay.ReplayIdPrefix, StringComparison.OrdinalIgnoreCase))
                        return ThrowReplay.ArmedSourceLabel ?? (ThrowReplay.RepeatSourcePrefix + tid);
                    return tid.StartsWith("script-")
                        ? "measurement script row " + tid.Substring(7)
                        : "techdisc throw " + tid;
                }
                if (_tuneOn == null || !_tuneOn.Value) return "game controls";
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
            internal static float SpeedToRpm(float mph)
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
            /// <summary>Whether the UI driver's test mode is on - the mode that reads the arrow
            /// keys' state to the log too, so a test run says whether a key arrived at all.</summary>
            internal bool UiModeOn => _uiMode;
            // The side step's keys, edge-detected: Z left, X right, Backspace back to the lie.
            private bool _zWasDown, _xWasDown, _backWasDown;
            private bool _engineWasDown;
            private bool _replayWasDown;
            private string _uiScene = "";
            private readonly List<UnityEngine.UI.Button> _uiButtons = new List<UnityEngine.UI.Button>();
            private readonly List<string> _uiPaths = new List<string>();
            private int _uiIndex;

            // The one frame loop the TechDisc link asks for a release, so a throw that
            // arrives over the network can release the disc the same way a key does.
            internal static ScriptedThrow Current;

            // A release the game's style switch put behind. The game refuses a power change
            // for a moment after a style switch (DoPreventPowerChangeDueToRecentInputStyleSwitch),
            // so a swing fired straight into a switch comes out with no power behind it; the
            // release waits for that moment to pass rather than throw a weak disc.
            private string _switchRelease;
            private float _switchReleaseAt;

            // Il2CppInterop calls this constructor when IL2CPP instantiates the type.
            public ScriptedThrow(IntPtr ptr) : base(ptr) { Current = this; }

            /// <summary>
            /// Release a disc because a Tech Disc throw arrived. Only when the game is on a
            /// hole and ready to throw, and only when no disc is already in flight: a throw
            /// that lands while the player is between lies must not fire into a menu or
            /// into a flight that is already going.
            ///
            /// A stance the mod just moved to the throw's arm puts the swing behind: the game
            /// will not take a power change for a moment after its own style switch, so the
            /// release is held until it stops refusing (ThrowStyle.SettleCapSec at most) and
            /// then fires anyway. A switch that cost the throw its power is worse than a
            /// switch that waited, and a throw nobody released is a throw lost.
            /// </summary>
            internal static void ReleaseForTechDiscThrow(string throwId)
            {
                var s = Current;
                if (s == null) { Log.LogWarning("techdisc: no frame loop component, so the throw could not be released"); return; }
                var why = WhyNotReleasable();
                if (why != null)
                {
                    Log.LogInfo($"{ReleaseLabel(throwId)}: {why}, so nothing was released");
                    return;
                }
                if (ThrowStyle.Settling())
                {
                    s._switchRelease = throwId;
                    s._switchReleaseAt = Time.unscaledTime;
                    Log.LogInfo($"{ReleaseLabel(throwId)}: the game's throwing style was switched for this throw " +
                                "and it will not take a power change yet, so the swing waits for that to settle");
                    return;
                }
                s.FireRelease(throwId);
            }

            /// <summary>Which throw a release line is about. A repeated throw says so: its numbers
            /// came from a disc that already flew, and a log line that called it a techdisc throw
            /// would say the account sent it. `ThrowReplay.ReplayIdPrefix` is what tells the two
            /// apart, the same id `SimulatedFlight` matches a path by.</summary>
            private static string ReleaseLabel(string throwId) =>
                throwId != null && throwId.StartsWith(ThrowReplay.ReplayIdPrefix,
                                                      StringComparison.OrdinalIgnoreCase)
                    ? "repeat " + throwId
                    : "techdisc throw " + throwId;

            /// <summary>Why a Tech Disc throw cannot release the disc this moment, in the few
            /// clauses the log line has room for, or null when it can.</summary>
            private static string WhyNotReleasable()
            {
                var s = Current;
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                if (player == null) return "no PlayerBehaviour in the scene (the numbers are armed for the next throw)";
                if (player.playerState != PlayerState.ReadyToThrow && player.playerState != PlayerState.RunupOngoing)
                    return $"the player is {player.playerState}, not ready to throw";
                var disc = UnityEngine.Object.FindAnyObjectByType<DiscBehaviour>();
                if (disc != null && disc.IsThrown) return "a disc is already in flight";
                if (s == null || s._phase != Phase.Idle) return "a swing is already running";
                return null;
            }

            /// <summary>Begin the game's own swing. Everything about the throw after this point
            /// is the game's: the windup, the flick, the release.</summary>
            private void FireRelease(string throwId)
            {
                Log.LogInfo($"{ReleaseLabel(throwId)}: releasing the disc in the game with these numbers");
                _phase = Phase.Windup;
                _t = 0f;
                _samples = 0;
            }

            /// <summary>
            /// Throw the last throw again, because `Controls.ReplayKey` was pressed: the numbers the
            /// last disc left with, however that throw was made - with the game's own controls or with
            /// a Tech Disc - armed onto the next disc and released through the same swing a Tech Disc
            /// throw goes through. ThrowReplay is what is remembered and how the game's numbers are
            /// restated in the Tech Disc's conventions; what this does is the part that needs the game:
            /// ask for a path if the engine selected NOW flies one, ask for the arm the throw was made
            /// with, and release.
            ///
            /// Nothing here says which engine the throw it repeats flew. `FlightEngine.DecideForThrow`
            /// is asked at the release and reads the selection at that moment, so a press made after
            /// the cycle key moved the selection flies the same throw on the engine it moved to - which
            /// is the whole point of the key: one throw, two physics engines, read side by side.
            ///
            /// A press with no throw on record, or with the game not in a state to release a disc, says
            /// so and touches nothing: nothing is armed, so no later disc is thrown with numbers nobody
            /// asked for.
            /// </summary>
            private void RepeatLastThrow()
            {
                var why = WhyNotReleasable();
                if (why != null)
                {
                    Log.LogInfo($"repeat: {why}, so nothing was thrown");
                    return;
                }

                var replace = TechDiscLink.LaunchMode != null &&
                              TechDiscLink.LaunchMode.Value.Trim().StartsWith("Replace",
                                                                              StringComparison.OrdinalIgnoreCase);
                string id, source, discLabel, written, said;
                ThrowRecord record;
                if (!ThrowReplay.TryArm(TechDiscLink.InvertHyzer != null && TechDiscLink.InvertHyzer.Value,
                                        TechDiscLink.InvertSpin != null && TechDiscLink.InvertSpin.Value,
                                        TechDiscLink.InvertNose == null || TechDiscLink.InvertNose.Value,
                                        replace,
                                        (name, v) => { LaunchOverride.Arm(name, v); return true; },
                                        out id, out source, out discLabel, out written, out said, out record))
                {
                    Log.LogInfo("repeat: " + said);
                    return;
                }

                Log.LogInfo($"repeat: {said}" +
                            (written == "" ? " - nothing was written onto the disc" : $" - armed onto the disc:{written}"));

                // A flight path belongs to the throw it was asked for, and SimulatedFlight matches a
                // disc to its path by this id. The path is asked for exactly when the selection NOW
                // flies one, which may be the opposite of what the throw being repeated flew: throw on
                // the game's engine, move the selection to a path, press the key, and this disc flies
                // the path the same release computes.
                TechDiscLink.ArmedThrowId = id;
                if (SimulatedFlight.OptionOn)
                {
                    SimulatedFlight.RequestFlight(record, id);
                    // The release waits for the path the same way a Tech Disc throw's does, and lets go
                    // when the path is on hand, when the request answers nothing, or when the wait runs
                    // out - the fail-open rule the option already has.
                    if (SimulatedFlight.HoldsRelease(id))
                    {
                        Log.LogInfo($"repeat: {source} - the release waits for its path");
                        return;
                    }
                }

                // Which arm this throw was made with, asked before the disc is released, for the same
                // reason a Tech Disc throw asks: the game lines a player up with one arm at a time, and
                // only numbers that are going onto a disc owe a stance to the throw they came from. The
                // hand is the one thing the mod will not move, so a mismatch is said and left.
                if (TechDiscThrowState.WrittenToDisc)
                {
                    var handWarn = TechDiscThrowState.HandMismatchLog(id, TechDiscThrowState.Lefty,
                                                                      LeftyHarness.ReadGameLefty());
                    if (handWarn != null) Log.LogWarning(handWarn);
                    ThrowStyle.WantArm(TechDiscThrowState.Forehand ?? false, id, TechDiscThrowState.ThrowType);
                }

                ReleaseForTechDiscThrow(id);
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
                // Once, on this first frame: the build's side arithmetic, and the harness's own
                // throwing hand if Debug.LeftyMode names one. Both are test features; with the
                // keys off this does nothing at all.
                LeftyHarness.Tick(player);
                // The understable disc pack, when TechDisc.UnderstableDiscPack is on: the molds are
                // built once and the round's bag is fed once. Off, this looks at nothing. Ahead of
                // the disc list dump, so the dump's bag half says the bag the pack fed, not the one
                // before it.
                UnderstablePack.Tick(player);
                // The game's disc list, when Debug.DiscListFile names a file. Off, nothing is read
                // and no file is written.
                DiscHarness.DumpLists(player);
                // A run that drives the game itself: walking the front end until a hole is loaded,
                // then throwing the script file's rows. Off, this looks at nothing.
                MeasurementRun.Tick(player);
                // The throw that never finished, if this disc is flying past Coexistence.TimeoutSeconds:
                // one error naming what is loaded here and the command that takes the other plugin out.
                Coexistence.Tick(player);
                // The switch on the keys that measure or drive the game rather than play it. Off, F9,
                // F10, F12 and the repeat key are not read at all; the side step, the arrow keys and
                // the flight cycle key are play controls and are read whatever this says.
                var debugOn = FlightEngine.DebugControlsOn();
                if (kb != null && debugOn)
                {
                    // Fraps on this machine emits a bare F9 of its own, so a tap of F9
                    // outside UI mode does nothing; a hold is the deliberate throw.
                    Track(kb.f9Key, ref _held9,
                        () => { if (_uiMode) StepUi(); else Log.LogInfo("F9 tap ignored - hold F9 >= 0.6 s to throw"); },
                        () => { if (player != null) FireScripted(); else Log.LogInfo("F9 held: no PlayerBehaviour in the scene, nothing to throw"); });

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
                                        $"(mph={_speedMph.Value}, hyzer={_hyzerDeg.Value}, nose={_noseDeg.Value}, " +
                                        $"elev={_launchDeg.Value}, rpm={_spinRpm.Value}, oat={_oatTorque.Value}, " +
                                        $"speedScale={_speedScale.Value}; launch angle mode={_launchMode.Value}, " +
                                        $"course angle kept={_keepCourseAngle.Value})");
                        });

                    // F12 is the harness's key: its tap drives the menus, its hold the game's
                    // own debug UI. It used to carry Ctrl as a third action - the throw source
                    // on and off - which is gone: the Tech Disc is the throw source, always.
                    Track(kb.f12Key, ref _held12,
                        () => ToggleUiMode(),
                        () => ToggleDebugUI());

                    if (kb.f9Key.isPressed && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && player != null)
                        FireScripted();
                }

                // The play controls, read whether or not the harness keys are on.
                if (kb != null)
                {
                    // The side step. One press, one step: these are edge-detected rather than
                    // read as held, which is the whole point of the control - a Tech Disc throw
                    // arrives while nobody is holding anything, so a position you have to hold
                    // a key to keep is a position you cannot throw from.
                    Press(kb.zKey, ref _zWasDown, () => SideStep.Step(player, -1));
                    Press(kb.xKey, ref _xWasDown, () => SideStep.Step(player, +1));
                    Press(kb.backspaceKey, ref _backWasDown, () => SideStep.Back(player));

                    // The flight selection's cycle key: one press, the next option the panel lists,
                    // written into the config so it is kept. It changes a setting rather than the
                    // player or a throw, so it works in a menu as well as on a hole - the choice is
                    // about the next throw wherever that throw is made - and the key the entry names
                    // is read from the config rather than hard-wired, so a name that clashes with a
                    // key someone wants for something else is a config edit rather than a rebuild.
                    var cycle = FlightEngine.CycleKeyControl(kb);
                    if (cycle != null) Press(cycle, ref _engineWasDown, CycleFlightEngine);

                    // The repeat key: one press, the last throw thrown again. One action per press and
                    // nothing held, like the side step - the throw it repeats is already known, so a
                    // press needs no second action to tell it apart from, and a key held out is one
                    // repeat rather than a march of discs. It is read only while Debug.EnableDebugControls
                    // is on, which is what makes FlightEngine.ReplayKeyControl answer null with it off.
                    var replay = FlightEngine.ReplayKeyControl(kb);
                    if (replay != null) Press(replay, ref _replayWasDown, RepeatLastThrow);
                }

                SideStep.Tick(player, Time.deltaTime);
                // The arrow keys' stream and reading: what they have raised, what the aim turned
                // to, for the box and the log. They are read on the game's own mouse-look frame
                // too, in AimKeys.MouseLookPostfix.
                AimKeys.Tick(player, Time.deltaTime);
                // The measurement harness's own frame: the restart that takes the player back to
                // the tee after a throw, and the watchdog for a throw the game is waiting on.
                // Off by default, and it does nothing at all unless its two keys say otherwise.
                HoleHarness.Tick();
                // The driving range: the card in the game's lists, and the flat field on the hole
                // being played. It waits here for the game's own layouts to arrive, and for a hole
                // that has finished loading before it puts a field under the tee.
                DrivingRangeWorld.Tick(Time.unscaledTime);
                // The air the loaded hole is holding, said once per hole: what the game's
                // aerodynamics will be handed, and what the wind box and the harness override do to
                // it. A throw's own `wind=` phrase is read after the disc lands; this is the line
                // that answers "is there any wind here" at the tee, and a calm hole - the Driving
                // Range's own condition - is the answer a person needs before concluding a flight
                // selection did nothing.
                WindHarness.TickHoleWind();
                // The stance the armed throw wants. This is where a switch that had to wait for
                // the player to be ready to throw happens, before any swing of this frame - the
                // person's own or the one a Tech Disc throw asked for.
                ThrowStyle.Tick(player);
                // A swing that was held behind the game's style switch. It goes when the game
                // stops refusing a power change, and when ThrowStyle.SettleCapSec passes it goes
                // whatever the game says: the throw is the point, the wait is only so the switch
                // does not cost the throw its power.
                if (_switchRelease != null &&
                    (!ThrowStyle.Settling() || Time.unscaledTime - _switchReleaseAt > ThrowStyle.SettleCapSec))
                {
                    var id = _switchRelease;
                    _switchRelease = null;
                    ThrowStyle.StopSettling();
                    var blocked = WhyNotReleasable();
                    if (blocked == null) FireRelease(id);
                    else Log.LogInfo($"{ReleaseLabel(id)}: the swing waited for the style switch and then found " +
                                     $"{blocked}, so nothing was released");
                }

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
            /// Turn the UI driver mode on or off: F12's tap, and the only thing that takes the
            /// plugin's menu pressing out of a session without a restart.
            /// </summary>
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
            /// The throw a throw key asks for. When Debug.ThrowScriptFile names a file, the
            /// throw's numbers come from the next row of it and that row is armed before the
            /// disc leaves; a `sim` row releases the disc itself once its flight path is on hand,
            /// and a `game` row - or no file at all, which is normal play - swings here exactly
            /// as it always did.
            /// </summary>
            private void FireScripted()
            {
                if (ThrowScript.TryPrepareAndRelease()) return;
                Fire();
            }

            /// <summary>
            /// Throw with the numbers the harness has already armed - the measurement script's next
            /// row, or whatever else registered a record - through the game's own swing, asked for by
            /// something other than a key. `who` says what asked, in the log line, because a swing
            /// nobody held has to be told from one somebody did, and a run that throws 27 discs with
            /// nobody at the machine is exactly the thing a log has to be able to say.
            ///
            /// The same refusals a Tech Disc throw meets are refused here: not on a hole, not while a
            /// disc is in the air, not while a swing is running. Nothing is armed until the throw is
            /// asked for, so a refusal costs no row - ThrowScript arms its row inside
            /// TryPrepareAndRelease, which is only reached when the disc can actually leave.
            /// </summary>
            /// <returns>whether a swing was started or a release was held for a path.</returns>
            internal static bool AskForArmedThrow(string who)
            {
                var s = Current;
                if (s == null) { Log.LogWarning($"{who}: no frame loop component, so nothing was thrown"); return false; }
                var why = WhyNotReleasable();
                if (why != null) { Log.LogInfo($"{who}: {why}, so nothing was thrown"); return false; }
                // The game refuses a power change for a moment after its own style switch. A run does
                // not switch stances, but a row can arrive while a switch the person made is still
                // settling, and waiting a moment is better than a disc thrown with no power behind it.
                if (ThrowStyle.Settling())
                {
                    Log.LogInfo($"{who}: the game's throwing style is still settling after its switch, so this " +
                                "throw waits for the next look rather than losing its power");
                    return false;
                }
                Log.LogInfo($"{who}: asked for a throw with the numbers the harness holds");
                if (ThrowScript.TryPrepareAndRelease()) return true;
                s.Fire();
                return true;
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
