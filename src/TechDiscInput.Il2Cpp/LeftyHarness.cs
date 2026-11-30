// The throwing hand: reading the game's own setting, and the two harness keys that let a
// measurement be taken in it.
//
// The game's throwing hand is a player setting, not part of a throw's style. Its 17
// `InputStyle` values are stance x arm (plus the putt and sidestep styles), so the arm switch
// (`ThrowStyle`) cannot reach handedness, and the build keeps it in one place:
// `Dgm.SettingsManager.LeftyMode`, written by `SettingsManager.SetLeftyMode(bool)`, stored
// under `SettingsManager.playerPrefsKey_useLeftyMode`, toggled on the settings screen
// (`SubMenuSettingsSetup.leftyModeToggle`) and followed by the animator
// (`PlayerBehaviour.SettingsManager_OnLeftyModeChanged`).
//
// **The mod never moves that setting on a throw's behalf.** What happens to the game when
// `LeftyMode` changes under the player is not known here, and it is a setting the player
// chooses themselves, so a throw whose hand differs from the game's is reported and left
// alone - see `TechDiscThrowState.HandMismatchLog` and `HandMismatchLine`. The only call to
// `SetLeftyMode` in this plugin is the one below, behind `Debug.LeftyMode`, and it exists so
// the lefty case can be measured at all: read the game's side arithmetic with
// `Debug.LeftyProbe`, stand the player in the other hand with `Debug.LeftyMode`, throw, and
// take it back out before the run ends.
//
// Both keys are off by default, and both say what they are in their own description text, so
// nobody later reads them as a feature. `tools\mod.cmd status` names a set `Debug.LeftyMode`,
// and `tools\mod.cmd play-normal` writes the file without it.
//
// Nothing else in the plugin calls `SetLeftyMode`, and nothing derived from a throw reads it
// to change the player's stance: `ThrowStyle` reads it only to print the hand on the box.

using BepInEx.Configuration;
using Dgm;
using System;

namespace TechDiscInput
{
    internal static class LeftyHarness
    {
        /// Debug.LeftyProbe: log the shipped build's own side arithmetic once, on the frame
        /// loop's first frame. Bound in Plugin.Load.
        internal static ConfigEntry<bool> Probe;

        /// Debug.LeftyMode, the harness's own hand setting: an empty string leaves the game's
        /// setting untouched, "true" and "false" are applied once on that same first frame.
        /// Bound in Plugin.Load.
        internal static ConfigEntry<string> Mode;

        private static bool _done;         // the first-frame run has happened
        private static bool _teeLogged;    // the table has been re-read with a player in the scene

        /// <summary>How the harness's key reads: null (an empty value) means the game's own
        /// setting is not touched at all.</summary>
        internal static bool? ModeValue()
        {
            var s = Mode == null ? "" : (Mode.Value ?? "").Trim();
            if (s.Length == 0) return null;
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1" ||
                s.Equals("on", StringComparison.OrdinalIgnoreCase) || s.Equals("left", StringComparison.OrdinalIgnoreCase))
                return true;
            if (s.Equals("false", StringComparison.OrdinalIgnoreCase) || s == "0" ||
                s.Equals("off", StringComparison.OrdinalIgnoreCase) || s.Equals("right", StringComparison.OrdinalIgnoreCase))
                return false;
            return null;
        }

        /// <summary>What the harness's key will be read as, said in the startup line and in
        /// `tools\mod.cmd status`: the hand it sets, or that the game's own setting stands.</summary>
        internal static string DescribeMode()
        {
            var v = ModeValue();
            if (v == null) return "off: the game's throwing hand is untouched";
            var s = Mode == null ? "" : (Mode.Value ?? "").Trim();
            return $"ON - this launch calls SettingsManager.SetLeftyMode({v.Value}) once, " +
                   $"on the frame loop's first frame, because Debug.LeftyMode = \"{s}\". " +
                   "That is the player's own setting, on the game's settings screen, and it is " +
                   "not a gameplay switch: set it back to an empty value when the measurement is done";
        }

        /// <summary>The game's throwing hand, read from its own setting. Null when the build
        /// does not answer - which is said as unknown rather than guessed as right-handed.</summary>
        internal static bool? ReadGameLefty()
        {
            try { return SettingsManager.LeftyMode; }
            catch (Exception) { return null; }
        }

        /// <summary>Once per launch: the probe's table, then the harness's hand setting. Called
        /// from the frame loop, every frame: with the keys off it does nothing and logs nothing.</summary>
        internal static void Tick(PlayerBehaviour player)
        {
            if (!_done)
            {
                _done = true;
                if (Probe != null && Probe.Value) LogTable(player, "on the frame loop's first frame");
                ApplyMode();
                return;
            }

            // RollerSide is asked about the player's own throw asset, which only exists on a
            // hole, so the first frame cannot answer it. Re-read those two lines - and the hand
            // the setting holds now - as soon as a player is in the scene.
            if (Probe != null && Probe.Value && player != null && !_teeLogged)
            {
                _teeLogged = true;
                LogTable(player, "with a player in the scene");
            }
        }

        private static void ApplyMode()
        {
            var want = ModeValue();
            if (!want.HasValue)
            {
                var known = ReadGameLefty();
                Log($"lefty mode: {Hand(known)} (the game's own setting; Debug.LeftyMode is empty, " +
                    "so nothing here changes it)");
                return;
            }

            var before = ReadGameLefty();
            try
            {
                SettingsManager.SetLeftyMode(want.Value);
            }
            catch (Exception e)
            {
                Warn($"lefty mode: SettingsManager.SetLeftyMode({want.Value}) could not be called " +
                     $"({e.GetType().Name}); the game keeps {Hand(before)}");
                return;
            }
            var after = ReadGameLefty();
            Log($"lefty mode: was {Hand(before)}, now {Hand(after)} (Debug.LeftyMode) - this is the " +
                "game's own setting, the settings screen's toggle, and the harness key that names it " +
                "is the only place this mod ever calls SetLeftyMode. Put Debug.LeftyMode back to an " +
                "empty value when the measurement is done: the setting is the player's");
        }

        /// <summary>
        /// The side arithmetic the hyzer rule is keyed on, read from the shipped build rather
        /// than reasoned out: the spin's direction for the four arm x handedness combinations,
        /// the roller side for the player's active throw type in both hands, and where the game
        /// keeps the hand it itself holds. Reading is all this does.
        /// </summary>
        private static void LogTable(PlayerBehaviour player, string where)
        {
            Log($"lefty probe: the game's own side arithmetic, read from this build {where}");
            foreach (var forehand in new[] { false, true })
                foreach (var lefty in new[] { false, true })
                    Log($"  ThrowAngles.SpinDirection(forehand={forehand}, lefty={lefty}) = " +
                        SpinDirection(forehand, lefty));

            var throwType = ActiveThrowType(player);
            if (throwType == null)
                Log("  ThrowAngles.RollerSide: no player in the scene yet, so no throw type to ask about - " +
                    "it is logged again as soon as one is");
            else
                foreach (var lefty in new[] { false, true })
                    Log($"  ThrowAngles.RollerSide({ThrowTypeName(throwType)}, lefty={lefty}) = " + RollerSide(throwType, lefty));

            var key = PrefKey();
            Log($"  SettingsManager.playerPrefsKey_useLeftyMode = \"{key}\", " +
                $"SettingsManager.LeftyMode = {Hand(ReadGameLefty())}" +
                (key == null ? "" : $", PlayerPrefs[{key}] = {Pref(key)}"));
        }

        private static string SpinDirection(bool forehand, bool lefty)
        {
            try { return ThrowAngles.SpinDirection(forehand, lefty).ToString(); }
            catch (Exception e) { return "unreadable (" + e.GetType().Name + ")"; }
        }

        private static string ThrowTypeName(PlayerThrow t)
        {
            if (t == null) return "none";
            try { return string.IsNullOrEmpty(t.name) ? t.GetType().Name : t.name; }
            catch (Exception) { return "unreadable"; }
        }

        private static string RollerSide(PlayerThrow throwType, bool lefty)
        {
            try { return ThrowAngles.RollerSide(throwType, lefty).ToString(); }
            catch (Exception e) { return "unreadable (" + e.GetType().Name + ")"; }
        }

        private static PlayerThrow ActiveThrowType(PlayerBehaviour player)
        {
            if (player == null) return null;
            try { return player.GetActiveThrowType(); }
            catch (Exception) { return null; }
        }

        private static string PrefKey()
        {
            try { return SettingsManager.playerPrefsKey_useLeftyMode; }
            catch (Exception) { return null; }
        }

        private static string Pref(string key)
        {
            try { return UnityEngine.PlayerPrefs.HasKey(key) ? UnityEngine.PlayerPrefs.GetInt(key).ToString() : "absent"; }
            catch (Exception e) { return "unreadable (" + e.GetType().Name + ")"; }
        }

        /// <summary>"left-handed", "right-handed" or "unknown", for the log lines.</summary>
        internal static string Hand(bool? lefty) =>
            lefty == null ? "unknown (this build did not answer)"
                          : lefty.Value ? "left-handed" : "right-handed";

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
