// TechDiscInput — proof-of-concept BepInEx plugin for Disc Golf Masters (Unity Mono).
//
// Proven so far: the plugin loads, Harmony patches attach to the game's throw
// input path, and a scripted stick stream can be pushed into the game's static
// input bus (Dgm.InputHandler.onPowerInputChanged) without error. That a stream
// of that shape really launches a disc still has to be watched on screen in a
// running game — see plans/techdisc-input-feasibility.md, Stage 1.
//
// Ctrl+F9 = fire one scripted throw (pull-back then flick forward, ~0.45 s),
//           only while a player exists in the scene, i.e. on a hole
// F10       = toggle logging of every power-input sample
// Ctrl+F11  = toggle the game's own debug UI (InGameViewController.ToggleDebugUI),
//             which shows launch speed, RPM, hyzer, nose angle and input count
//
// Every throw also gets one log line with the launch state the physics actually
// received (speed, RPM, hyzer, nose, wobble torque, elevation) - that is the
// calibration record Stage 2 needs.
//
// Ctrl (not a bare F9) because this machine's Fraps sends F9 on its own, and the
// fire method is deliberately not called Start(): Unity would treat that name as
// the component's lifecycle callback and throw by itself on scene load.

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Dgm;
using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace TechDiscInput
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class TechDiscInputPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.techdisc.input";
        public const string PluginName = "TechDiscInput";
        public const string PluginVersion = "0.0.1";

        internal static ManualLogSource Log;

        private static ConfigEntry<bool> _logSamples;

        // Route C knobs: values written over the game's own launch state.
        // float.MinValue means "leave the game's value alone".
        internal static ConfigEntry<bool> _tuneOn;
        internal static ConfigEntry<float> _noseDeg;
        internal static ConfigEntry<float> _spinRpm;
        internal static ConfigEntry<float> _oatTorque;
        internal static ConfigEntry<float> _speedScale;

        private void Awake()
        {
            Log = Logger;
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
                "Multiplier on launch speed in mph (20..60 from the game, before penalties).");

            Log.LogInfo($"{PluginName} v{PluginVersion} awake");

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(InputProbe));
            harmony.PatchAll(typeof(LaunchTuner));
            Log.LogInfo("Harmony patches applied: InputHandler.OnPowerUp, InputHandler.OnDiscAngle, PlayerBehaviour.ThrowDisc, DiscBehaviour.Throw (log + launch override)");

            InputHandler.onPowerInputChanged.AddListener(OnPowerInputChanged);

            var go = new GameObject("TechDiscInput_PoC");
            DontDestroyOnLoad(go);
            go.AddComponent<ScriptedThrow>();
            Log.LogInfo("Hotkeys: Ctrl+F9 scripted throw, F10 sample log, Ctrl+F8 launch override, Ctrl+F11 debug UI");
        }

        private void OnPowerInputChanged(Vector2 v)
        {
            if (_logSamples.Value)
                Log.LogInfo($"power input: ({v.x:0.000}, {v.y:0.000}) mag {v.magnitude:0.000}");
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
                Log.LogInfo($"hook: PlayerBehaviour.ThrowDisc dir={throwingDirection} nose={noseAngle:0.00} hyzer={hyzerAngle:0.00} " +
                            $"lineDeviation={throwPenalty.lineAimdeviationPercentage:0.00} runupDeviation={throwPenalty.runupDeviationPercentage:0.00}");
            }

            // The launch state the rigid body actually receives. This is the row a
            // TechDisc calibration table is built from: one line per throw.
            [HarmonyPatch(typeof(DiscBehaviour), nameof(DiscBehaviour.Throw))]
            internal static void DiscThrowPostfix(Throw t)
            {
                if (t == null) return;
                Log.LogInfo($"launch: mph={ThrowFields.Speed(t):0.0} rpm={ThrowFields.Rpm(t):0.0} " +
                            $"hyzer={ThrowFields.Hyzer(t):0.0} nose={ThrowFields.Nose(t):0.0} " +
                            $"oatTorque={t.throwPenalties.offAxisTorque:0.00} elev={ThrowFields.ElevationDeg(t):0.0} " +
                            $"putt={t.isPutt} forehand={t.forehand} lefty={t.lefty} disc={ThrowFields.DiscName(t)}");
            }
        }

        /// <summary>
        /// Route C: rewrite the launch state right before the disc is released.
        /// DiscBehaviour.Throw(Throw) is public and receives the Throw object that
        /// the flight code then reads (velocity from launchSpeed + direction, spin
        /// from launchRPM, orientation from initialHyzerAngle / initialNoseAngle,
        /// wobble from throwPenalties.offAxisTorque), so a prefix here is the one
        /// place that covers all of them. Those fields are internal to
        /// Assembly-CSharp, hence the reflection in ThrowFields.
        /// </summary>
        [HarmonyPatch]
        internal static class LaunchTuner
        {
            [HarmonyPatch(typeof(DiscBehaviour), nameof(DiscBehaviour.Throw))]
            [HarmonyPriority(Priority.High)]
            internal static void Prefix(Throw t)
            {
                if (t == null || _tuneOn == null || !_tuneOn.Value) return;

                var changed = "";
                if (_noseDeg.Value != float.MinValue)
                {
                    ThrowFields.SetNose(t, _noseDeg.Value);
                    changed += $" nose->{_noseDeg.Value:0.0}";
                }
                if (_spinRpm.Value != float.MinValue)
                {
                    ThrowFields.SetRpm(t, _spinRpm.Value);
                    changed += $" rpm->{_spinRpm.Value:0.0}";
                }
                if (_oatTorque.Value != float.MinValue)
                {
                    var p = t.throwPenalties;
                    p.offAxisTorque = _oatTorque.Value;
                    t.throwPenalties = p;
                    changed += $" oat->{_oatTorque.Value:0.00}";
                }
                if (Math.Abs(_speedScale.Value - 1f) > 1e-4f)
                {
                    ThrowFields.SetSpeed(t, ThrowFields.Speed(t) * _speedScale.Value);
                    changed += $" mph*{_speedScale.Value:0.00}";
                }
                if (changed.Length > 0)
                    Log.LogInfo("launch override:" + changed);
            }
        }

        /// <summary>
        /// Reflection access to Throw's launch fields, which are internal to
        /// Assembly-CSharp. Fields are cached on first use.
        /// </summary>
        internal static class ThrowFields
        {
            private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            private static FieldInfo Field(string name)
            {
                var fi = typeof(Throw).GetField(name, Flags);
                if (fi == null) Log.LogWarning($"Throw.{name} not found - the game's code changed?");
                return fi;
            }

            private static float GetF(Throw t, string name)
            {
                var fi = Field(name);
                return fi == null ? float.NaN : Convert.ToSingle(fi.GetValue(t));
            }

            private static void SetF(Throw t, string name, float v)
            {
                Field(name)?.SetValue(t, v);
            }

            public static float Speed(Throw t) => GetF(t, "launchSpeed");
            public static void SetSpeed(Throw t, float mph) => SetF(t, "launchSpeed", mph);
            public static float Rpm(Throw t) => GetF(t, "launchRPM");
            public static void SetRpm(Throw t, float rpm) => SetF(t, "launchRPM", rpm);
            public static float Nose(Throw t) => GetF(t, "initialNoseAngle");
            public static void SetNose(Throw t, float deg) => SetF(t, "initialNoseAngle", deg);
            public static float Hyzer(Throw t) => GetF(t, "initialHyzerAngle");
            public static void SetHyzer(Throw t, float deg) => SetF(t, "initialHyzerAngle", deg);

            public static UnityEngine.Vector3 Direction(Throw t)
            {
                var fi = Field("direction");
                return fi == null ? UnityEngine.Vector3.zero : (UnityEngine.Vector3)fi.GetValue(t);
            }

            public static void SetDirection(Throw t, UnityEngine.Vector3 v)
            {
                Field("direction")?.SetValue(t, v);
            }

            public static float ElevationDeg(Throw t)
            {
                var d = Direction(t);
                float m = d.magnitude;
                return m < 1e-6f ? 0f : Mathf.Asin(Mathf.Clamp(d.y / m, -1f, 1f)) * 57.29578f;
            }

            public static string DiscName(Throw t)
            {
                var fi = Field("disc");
                var disc = fi?.GetValue(t) as Disc;
                return (disc != null && disc.Mold != null) ? disc.Mold.moldName : "?";
            }
        }

        /// <summary>
        /// Emits a stick-shaped throwing motion into the game's input bus: pull down,
        /// then flick up. This is the same signal shape a gamepad right stick produces,
        /// and what a TechDisc swing will have to be mapped onto.
        /// </summary>
        internal class ScriptedThrow : MonoBehaviour
        {
            private enum Phase { Idle, Windup, Flick, Done }

            private Phase _phase = Phase.Idle;
            private float _t;
            private int _samples;

            private const float WindupDuration = 0.30f;   // stick slides to -Y
            private const float FlickDuration = 0.14f;    // stick snaps to +Y

            private void Update()
            {
                var kb = Keyboard.current;
                var player = FindAnyObjectByType<PlayerBehaviour>();
                if (kb != null)
                {
                    if (kb.f9Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed && player != null) Fire();
                    if (kb.f8Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed)
                    {
                        _tuneOn.Value = !_tuneOn.Value;
                        Log.LogInfo($"launch override: {(_tuneOn.Value ? "on" : "off")} " +
                                    $"(nose={_noseDeg.Value}, rpm={_spinRpm.Value}, oat={_oatTorque.Value}, speedScale={_speedScale.Value})");
                    }
                    if (kb.f11Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed) ToggleDebugUI();
                    // live nudging while calibration is being worked out
                    if (kb.f12Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed && kb.shiftKey.isPressed)
                    {
                        _noseDeg.Value += 1f;
                        Log.LogInfo($"nose -> {_noseDeg.Value:0.#}");
                    }
                    if (kb.f12Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed && !kb.shiftKey.isPressed)
                    {
                        _noseDeg.Value -= 1f;
                        Log.LogInfo($"nose -> {_noseDeg.Value:0.#}");
                    }
                    if (kb.digit1Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed && kb.altKey.isPressed)
                    {
                        _spinRpm.Value += 50f;
                        Log.LogInfo($"spin -> {_spinRpm.Value:0.#} rpm");
                    }
                    if (kb.digit2Key.wasPressedThisFrame && kb.leftCtrlKey.isPressed && kb.altKey.isPressed)
                    {
                        _spinRpm.Value -= 50f;
                        Log.LogInfo($"spin -> {_spinRpm.Value:0.#} rpm");
                    }
                    if (kb.f10Key.wasPressedThisFrame)
                    {
                        _logSamples.Value = !_logSamples.Value;
                        Log.LogInfo($"power-sample logging: {(_logSamples.Value ? "on" : "off")}");
                    }
                }

                if (_phase == Phase.Idle) return;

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
                    if (k >= 1f) { _phase = Phase.Done; }
                }

                _samples++;
                InputHandler.onPowerInputChanged.Invoke(v);

                if (_phase == Phase.Done)
                {
                    InputHandler.onPowerInputChanged.Invoke(Vector2.zero);
                    Log.LogInfo($"scripted throw emitted, {_samples} samples");
                    _phase = Phase.Idle;
                    _samples = 0;
                }
            }

            private void ToggleDebugUI()
            {
                // The shipped demo keeps MetricsUI (launch speed / RPM / hyzer / nose /
                // input count) switched off; the controller that owns it is public.
                var v = FindAnyObjectByType<Assets._DEV.MainMenuUI.Navigation.InGameViewController>();
                if (v == null)
                {
                    Log.LogWarning("no InGameViewController in the scene - debug UI not available yet");
                    return;
                }
                v.ToggleDebugUI();
                Log.LogInfo("debug UI toggled");
            }

            private void Fire()
            {
                if (_phase != Phase.Idle) return;
                _phase = Phase.Windup;
                _t = 0f;
                _samples = 0;
                Log.LogInfo("scripted throw: start");
            }
        }
    }
}
