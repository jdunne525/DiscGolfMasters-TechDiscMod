// Back to the tee by the game's own restart, without a mouse.
//
// The measurement this harness makes is the same throw repeated, and a repeated throw has to
// start from the same place. The game's way back to the tee is its own restart - Escape, then
// the restart button - which restarts the round and puts the player on hole 1's pad again. That
// button cannot be pressed from outside: the plugin's button dump on a loaded hole says
// `scene 'Canon_Park': 0 buttons`, so there is no `Button.onClick` to invoke and no pointer
// input reaches Unity's mouse device on this machine. What is reachable is the same method that
// button calls, on the object that holds it: `Dgm.PauseMenu.RestartRound()`.
//
// So the harness asks the game to restart itself, once per throw, a set number of seconds after
// the throw ended - which is the pause menu's restart, only timed instead of clicked. Nothing
// else is involved: no scene reload from outside, no scores written, no game restart, no
// `Application.LoadLevel`. A round restart is a course load, which is why the wait after it is
// long, and why the harness says out loud when the tee is ready rather than letting the driver
// guess from a timer.
//
// Two switches, both off by default, so normal play never restarts a round on its own:
//
//   Debug.RestartHoleAfterThrowSec  0 = off. >0 = restart this many seconds after a throw ends.
//   Debug.RestartIfThrowStallsSec   0 = off. >0 = a throw that has not ended by then is stalled
//                                   (an out-of-bounds dialog waits on a click the harness cannot
//                                   make) and the round is restarted to get past it, said in the
//                                   log as a stall rather than passed off as a flight.
//
// Both count on unscaled time, because a pause menu or a load stops scaled time and the wait is
// meant to be wall-clock.

using System;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    internal static class HoleHarness
    {
        /// Debug.RestartHoleAfterThrowSec.
        internal static float RestartAfterSec;

        /// Debug.RestartIfThrowStallsSec.
        internal static float StallSec;

        private static float _restartAt = float.MaxValue;
        private static bool _waitingToRestart;
        private static bool _asked;
        private static float _stallAt = float.MaxValue;
        private static int _restarts;

        /// When the last throw ended, in the same clock everything else here uses. A run that asks
        /// for one throw per row has to know which row it is waiting on: this is the line that says
        /// the throw the last row asked for is over.
        internal static float LastThrowEndedAt { get; private set; }

        /// <summary>
        /// Whether a restart has been asked for and the tee has not come back from it yet - either
        /// the countdown between a throw ending and the restart, or the course load after the
        /// restart was pressed. It matters because between those two the game is not on the tee: it
        /// is on the lie the disc left, and a throw made there is a throw from 90 m down the fairway
        /// that the restart then wipes out of the air mid-flight. Nothing else says this: the player
        /// reads ReadyToThrow the whole time.
        /// </summary>
        internal static bool RestartPending => _waitingToRestart || _asked;

        /// How many times this session has been put back on the tee.
        internal static int Restarts => _restarts;

        /// A throw ended: the tee is owed to the next one.
        internal static void NoteThrowEnded()
        {
            LastThrowEndedAt = Time.unscaledTime;
            _stallAt = float.MaxValue;
            if (RestartAfterSec <= 0f) return;
            _waitingToRestart = true;
            _restartAt = Time.unscaledTime + RestartAfterSec;
            TechDiscInputPlugin.Log.LogInfo($"measurement harness: the round restarts in {RestartAfterSec:0.#} s, " +
                                            "so the next throw leaves from the same tee");
        }

        /// A throw began: the watchdog starts, so a throw that never ends is said and recovered.
        internal static void NoteThrowStarted()
        {
            _stallAt = StallSec > 0f ? Time.unscaledTime + StallSec : float.MaxValue;
        }

        /// Called every frame from the plugin's update, whether or not anything is armed.
        internal static void Tick()
        {
            if (RestartAfterSec <= 0f && StallSec <= 0f) return;

            if (_stallAt != float.MaxValue && Time.unscaledTime >= _stallAt)
            {
                _stallAt = float.MaxValue;
                TechDiscInputPlugin.Log.LogWarning($"measurement harness: a throw has not finished within {StallSec:0.#} s - " +
                                                  "the game is waiting on something (an out-of-bounds dialog waits on a click " +
                                                  "the harness cannot make), so that throw is not a data point and the round " +
                                                  "restarts to get to the tee");
                Restart("stalled throw");
            }

            if (_waitingToRestart && Time.unscaledTime >= _restartAt)
            {
                _waitingToRestart = false;
                Restart("after the throw");
            }

            if (_asked && TeeReady())
            {
                _asked = false;
                _restarts++;
                TechDiscInputPlugin.Log.LogInfo($"measurement harness: back at the tee and ready to throw " +
                                                $"(restart {_restarts}) - the next throw is from the same pad");
            }
        }

        /// The tee, as the game's own state says: a player ready to throw, no disc in the air,
        /// no swing running. This is the same three tests a Tech Disc throw's auto-release
        /// makes before it lets the disc go.
        internal static bool TeeReady()
        {
            try
            {
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                if (player == null) return false;
                if (player.playerState != PlayerState.ReadyToThrow) return false;
                var disc = UnityEngine.Object.FindAnyObjectByType<DiscBehaviour>();
                if (disc != null && disc.IsThrown) return false;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// The game's restart, by the object that owns the pause menu's restart button, and the
        /// round manager behind it when the menu object is not in the scene. Last resort is the
        /// player's own hole restart, which resets the hole without a course load.
        private static void Restart(string why)
        {
            try
            {
                var pm = PauseMenu.Instance;
                if (pm != null)
                {
                    pm.RestartRound();
                    _asked = true;
                    TechDiscInputPlugin.Log.LogInfo($"measurement harness: the round restarts ({why}) - " +
                                                    "PauseMenu.RestartRound, the pause menu's own restart button");
                    return;
                }

                var rm = RoundManager.currentRound;
                if (rm != null)
                {
                    if (!rm.CanRestart())
                    {
                        TechDiscInputPlugin.Log.LogWarning($"measurement harness: {rm.GetType().Name} says it cannot restart " +
                                                           "a round - the round is left as it is");
                        return;
                    }
                    rm.RestartRound();
                    _asked = true;
                    TechDiscInputPlugin.Log.LogInfo($"measurement harness: the round restarts ({why}) - " +
                                                    $"{rm.GetType().Name}.RestartRound, with no PauseMenu in the scene");
                    return;
                }

                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
                if (player != null && cm != null)
                {
                    int nr = rm?.CurrentHole != null ? rm.CurrentHole.holeNumber : 1;
                    var hole = cm.GetHoleSettings(nr);
                    if (hole != null)
                    {
                        player.RestartHole(hole);
                        _asked = true;
                        TechDiscInputPlugin.Log.LogInfo($"measurement harness: hole {nr} restarts ({why}) - " +
                                                       "PlayerBehaviour.RestartHole, with no round manager in the scene");
                        return;
                    }
                }
                TechDiscInputPlugin.Log.LogWarning($"measurement harness: nothing in the scene can restart the round " +
                                                   $"({why}) - no PauseMenu, no RoundManager, no hole settings");
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogWarning($"measurement harness: the restart failed ({why}): " +
                                                   $"{e.GetType().Name}: {e.Message}");
            }
        }

        internal static string StartupText()
        {
            if (RestartAfterSec <= 0f && StallSec <= 0f)
                return "no automatic restart: the game goes back to the tee only when someone presses Escape and restarts";
            var s = RestartAfterSec > 0f
                ? $"restarts the round {RestartAfterSec:0.#} s after each throw ends (the pause menu's own restart)"
                : "does not restart after a throw";
            if (StallSec > 0f) s += $", and restarts if a throw has not finished within {StallSec:0.#} s";
            return s;
        }
    }
}
