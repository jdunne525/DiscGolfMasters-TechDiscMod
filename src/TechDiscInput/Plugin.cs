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

        private void Awake()
        {
            Log = Logger;
            _logSamples = Config.Bind("Debug", "LogPowerSamples", false,
                "Log every Vector2 the game receives as throw power input.");

            Log.LogInfo($"{PluginName} v{PluginVersion} awake");

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(InputProbe));
            Log.LogInfo("Harmony patches applied: InputHandler.OnPowerUp, InputHandler.OnDiscAngle, PlayerBehaviour.ThrowDisc");

            InputHandler.onPowerInputChanged.AddListener(OnPowerInputChanged);

            var go = new GameObject("TechDiscInput_PoC");
            DontDestroyOnLoad(go);
            go.AddComponent<ScriptedThrow>();
            Log.LogInfo("Hotkeys: Ctrl+F9 = scripted throw (needs a player on a hole), F10 = toggle power-sample logging");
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
