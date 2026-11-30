// Switching the game between forehand and backhand, with the game's own switch.
//
// A Tech Disc throw says which arm it was made with (`ThrowRecord.Forehand`), and the game
// lines a player up with one arm at a time (`Dgm.InputHandler.CurrentInputStyle`). A throw
// made with the arm the player is NOT lined up in is a throw the disc cannot leave with as
// reported: thrown backhand while the game stands in `Runup_forehand`, the disc would fly as
// a forehand and the hyzer angle would be negated for a style nobody used. So the mod moves
// the player to the other arm before the disc is released, and it moves them the way the game
// does it: `InputHandler.SetInputStyle(style)`, which is what the game's own `F` key
// (`ForhandToggle`) goes through.
//
// Nothing here throws with a forehand by hand. `Throw.forehand` is not written, the swing is
// not faked: the style field is the game's, and the disc the game builds from it
// (`PlayerBehaviour.GetActiveThrowType` choosing among its standstill, runup and knee
// `PlayerThrow` assets, forehand or backhand) is what carries the arm. That is also why the
// switch is a stance change and not a flag: the animation, the release point and the spin
// direction follow it.
//
// Only a stance with both arms can be moved - see ArmStyleRule - so a putting or sidestep
// style is left to the game, and an unfamiliar one is reported rather than guessed at.
//
// The switch waits for the player to be able to throw: a style moved mid-swing or mid-flight
// is a stance changed while nobody is in it, so the ask stands until `ReadyToThrow` or
// `RunupOngoing` comes back, and a throw nobody released never changes the player's stance.
// After a switch the game refuses a power change for a moment of its own
// (`DoPreventPowerChangeDueToRecentInputStyleSwitch`), so ScriptedThrow holds the swing it
// was about to fire until that passes - otherwise the switch the mod just made would cost the
// throw its power.
//
// `TechDisc.AutoSwitchArm` is the switch: off, the mod still reports the throw's arm in the
// log and on the panel, and the player's own `F` key is the only thing that moves the stance.

using System;
using BepInEx.Configuration;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    internal static class ThrowStyle
    {
        /// TechDisc.AutoSwitchArm: switch the game's throwing style to the arm a Tech Disc
        /// throw was made with. Bound in Plugin.Awake, read by TechDiscLink and ThrowStyle.
        internal static ConfigEntry<bool> Enabled;

        /// How long ScriptedThrow may wait for the game's own "a style was just switched" guard
        /// before throwing anyway: the guard is the game's business and it is not measured here,
        /// so a swing must not be held for it indefinitely.
        public const float SettleCapSec = 1.2f;

        // The arm the armed throw was made with and the throw that said so. Null when nothing
        // is owed: the ask is cleared once the stance matches, once it proves unmovable, and
        // when the link's state is dropped.
        private static bool? _want;
        private static string _wantThrow;
        private static bool _waited;        // the ask has already said it is waiting, once

        // The unscaled time of the switch this mod last made, or -1. It is only a timestamp
        // for this mod's own switch, so the game's guard is consulted after a switch the mod
        // caused and not after one the player made with F.
        private static float _switchedAt = -1f;

        private static string _armWord;      // the panel's word for the stance, refreshed each frame
        private static bool? _hand;          // the game's throwing hand, refreshed each frame
        private static string _handWord;     // the panel's word for it
        private static PlayerBehaviour _player;      // the frame loop's player, from Tick
        private static bool _warned;         // one line about a failure to read the game's style

        /// <summary>The arm the game is lined up in right now - "forehand", "backhand", or
        /// null when the style names no arm (a putting style). For the panel's status line.</summary>
        internal static string ArmWord() => _armWord;

        /// <summary>The hand the game throws with right now - "lefty" or "righty", null when this
        /// build does not answer. Read from `SettingsManager.LeftyMode` on the frame loop, so the
        /// word moves when the player changes the setting on the settings screen, which is the only
        /// place it is set in a play session.
        ///
        /// Reading is all this does. The mod never moves that setting on a throw's behalf - see
        /// `TechDiscThrowState.HandMismatchLine` and LeftyHarness.cs, which holds the plugin's only
        /// call to `SetLeftyMode`, behind `Debug.LeftyMode`. The warning is not read from here: a
        /// throw can arrive on the link's own thread, where the frame's value may be a frame old,
        /// so `TechDiscLink` reads `LeftyHarness.ReadGameLefty()` directly.</summary>
        internal static string HandWord() => _handWord;

        /// <summary>
        /// Ask for the arm a Tech Disc throw was made with, at the moment its numbers are
        /// armed. <paramref name="forehand"/> null means the throw named no arm, which asks
        /// nothing and is only reported.
        /// </summary>
        internal static void WantArm(bool? forehand, string throwId, string throwType)
        {
            if (!forehand.HasValue)
            {
                Log($"techdisc throw {throwId} names no arm in its throw type" +
                    (string.IsNullOrEmpty(throwType) ? "" : $" ({throwType})") +
                    ", so the game keeps the stance it is in");
                return;
            }

            var arm = ArmStyleRule.ArmWord(forehand.Value);
            if (Enabled != null && !Enabled.Value)
            {
                Log($"techdisc throw {throwId} was thrown {arm}; TechDisc.AutoSwitchArm is off, " +
                    $"so the game stays in {ArmStyleRule.Name(Current())} and the F key is the only switch");
                return;
            }

            _want = forehand;
            _wantThrow = throwId;
            _waited = false;
            SwitchNow();
        }

        /// <summary>Clear an ask the disc is no longer going to throw with.</summary>
        internal static void Forget()
        {
            _want = null;
            _wantThrow = null;
        }

        /// <summary>Stop treating the switch this mod made as recent. ScriptedThrow calls it
        /// when it releases the disc after its own waiting cap, so the game's guard cannot hold
        /// a later swing behind a switch that has already been paid for.</summary>
        internal static void StopSettling() => _switchedAt = -1f;

        /// <summary>Once a frame: what stance the game is in and what hand it throws with, for the
        /// panel, and the ask if the player has become able to throw since the throw arrived.</summary>
        internal static void Tick(PlayerBehaviour player)
        {
            _player = player;
            int current = Current();
            var arm = ArmStyleRule.ArmOf(current);
            _armWord = arm.HasValue ? ArmStyleRule.ArmWord(arm.Value) : null;
            _hand = LeftyHarness.ReadGameLefty();
            _handWord = TechDiscThrowState.HandWord(_hand);
            if (_want != null) SwitchNow();
        }

        /// <summary>
        /// Move the game to the stance of the arm asked for, if it can be moved this moment.
        /// Returns whether the stance is the asked one now.
        /// </summary>
        private static bool SwitchNow()
        {
            if (_want == null) return true;
            int current;
            try
            {
                current = (int)InputHandler.CurrentInputStyle;
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    Warn("techdisc: the game's throwing style could not be read (" + e.GetType().Name +
                       "), so forehand throws are left to the player's F key");
                }
                _want = null;
                return false;
            }

            // A stance with one arm only - a putt swing, a sidestep, a style this build does
            // not name - has nothing to switch to, and standing the player in another stance
            // would change more than the arm.
            if (!ArmStyleRule.HasTwoArms(current))
            {
                Log($"techdisc throw {_wantThrow} was thrown {ArmStyleRule.ArmWord(_want.Value)} but the game's " +
                    $"style {ArmStyleRule.Name(current)} has no other arm to switch to, so it is left as it is");
                _want = null;
                return false;
            }

            // Not while a swing is running or a disc is flying: the ask waits for the lie, and
            // says so once rather than every frame it waits.
            var p = _player;
            if (p == null ||
                (p.playerState != PlayerState.ReadyToThrow &&
                 p.playerState != PlayerState.RunupOngoing))
            {
                if (!_waited)
                {
                    _waited = true;
                    Log($"techdisc throw {_wantThrow} was thrown {ArmStyleRule.ArmWord(_want.Value)} and the player " +
                        $"is {(p == null ? "nowhere" : p.playerState.ToString())}, so the stance is not moved yet - " +
                        "it moves as soon as a throw can be made from it");
                }
                return false;
            }
            _waited = false;

            var twin = ArmStyleRule.Twin(current, _want.Value);
            var arm = ArmStyleRule.ArmWord(_want.Value);
            if (twin == current)
            {
                Log($"techdisc throw {_wantThrow} was thrown {arm} and the game is lined up in " +
                            $"{ArmStyleRule.Name(current)}, which is that arm - nothing to switch");
                _want = null;
                return true;
            }
            if (twin < 0)
            {
                Log($"techdisc throw {_wantThrow} was thrown {arm} but {ArmStyleRule.Name(current)} " +
                            "has no twin for it, so the stance is left to the player");
                _want = null;
                return false;
            }

            InputHandler.SetInputStyle((InputHandler.InputStyle)twin, false);
            _switchedAt = Time.unscaledTime;
            var after = (int)InputHandler.CurrentInputStyle;
            Log($"techdisc throw {_wantThrow} was thrown {arm} and the player was lined up in " +
                        $"{ArmStyleRule.Name(current)}: the game's own style switch moved it to " +
                        $"{ArmStyleRule.Name(twin)}" +
                        (after == twin ? "" : $" (the game left it in {ArmStyleRule.Name(after)})") +
                        " - the same switch the F key makes");
            _want = null;
            return after == twin;
        }

        /// <summary>Whether the game still refuses a power change because a style was just
        /// switched - the guard a switch this mod made puts the next swing behind.</summary>
        internal static bool Settling()
        {
            if (_switchedAt < 0f) return false;
            bool guard;
            try
            {
                guard = InputHandler.DoPreventPowerChangeDueToRecentInputStyleSwitch();
            }
            catch (Exception)
            {
                guard = false;
            }
            if (!guard)
            {
                _switchedAt = -1f;
                return false;
            }
            return true;
        }

        private static int Current()
        {
            try { return (int)InputHandler.CurrentInputStyle; }
            catch (Exception) { return -1; }
        }

        private static void Log(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogInfo(line);
        }

        private static void Warn(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogWarning(line);
        }
    }
}
