// The wind, off - for measurement only.
//
// plans\game-physics-vs-techdisc.md's R4 is the reason this file exists: the game samples
// `WeatherManager.GetWindAtPos(disc position, height above ground)` every physics step, and
// that one vector scales the lift, the drag and the pitching moment (airspeed is |v| minus the
// wind along the disc's own forward) and then pushes the disc sideways near the ground. The
// gust factor the same call returns swings the speed between about 0.56 and 1.75 times the
// hole's wind and swings the direction 53 degrees, so a throw repeated at the same tee with the
// same launch state does not fly the same way twice, and nothing about the flight can be
// compared with a simulation that has no wind in it.
//
// So: one prefix on each `GetWindAtPos` overload answers `Vector3.zero` while
// `Debug.NoWind` is on, and the game's aerodynamics then read still air. Nothing else in the
// game is touched - the wind zone, the particles, the audio and the HUD's wind label all stay
// what the hole's CourseCondition says, which is why the record says what the hole *would*
// have blown rather than pretending the hole was calm.
//
// It is a harness switch, off by default, and it is off in normal play: with the key unset the
// prefixes return true and the original method runs untouched.
//
// The prefixes are two because the method has two overloads and the three-argument one is the
// one the aerodynamics step reads on this build (the plan's reading of the April bodies). Each
// counts the samples it answered, so a run says whether a patch fired rather than assuming it:
// a patch that binds and never runs is this build's known hazard, and "wind off" that never
// fired would silently be "wind on".

using System;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    internal static class WindHarness
    {
        /// Debug.NoWind. Off = the game's wind reading runs untouched.
        internal static bool Off;

        /// How many wind samples this throw the harness answered with zero, and how many the
        /// game asked for. Read at the throw and at the landing.
        private static int _answered;
        private static int _asked;

        /// The samples the flight asked for, and how many of them the harness answered calm.
        /// Read at the landing: a patch that bound and never ran is this build's known hazard,
        /// and a "wind off" that never fired would quietly be "wind on".
        internal static int Asked => _asked;
        internal static int Answered => _answered;

        /// What the hole's own CourseCondition says the wind is, read once per throw. It is not
        /// what the disc felt while NoWind was on - it is what the disc would have felt.
        internal static string CourseWind = "not read";

        /// The prefixes, one per overload. Returning false replaces the result; the gust factor
        /// goes to 0 as well, so a caller that reads it sees calm rather than a gust of nothing.
        internal static bool WindPrefix(ref UnityEngine.Vector3 __result)
        {
            _asked++;
            if (!Off) return true;
            __result = UnityEngine.Vector3.zero;
            _answered++;
            return false;
        }

        internal static bool WindPrefixGust(ref UnityEngine.Vector3 __result, ref float gustFactor)
        {
            _asked++;
            if (!Off) return true;
            __result = UnityEngine.Vector3.zero;
            gustFactor = 0f;
            _answered++;
            return false;
        }

        /// Start counting for a throw, and read what the hole's condition says the wind is.
        /// Called from the launch line, so every throw's record carries both.
        internal static void BeginThrow()
        {
            _answered = 0;
            _asked = 0;
            CourseWind = ReadCourseWind();
        }

        /// "wind off (0 of 142 samples answered calm)" or "wind on (course: Canon Park, 4.0 m/s
        /// Moderate Breeze)". One phrase, used in the launch line and in the telemetry row.
        internal static string Describe()
        {
            var hole = "course " + CourseWind;
            if (!Off) return $"on ({hole}; the game's own reading)";
            return $"OFF ({hole}; every sample this throw asks for answers calm - the count is in the telemetry row, " +
                   "because the flight has not started yet at this line)";
        }

        /// Say it once at startup, because a flight that is shorter or straighter than another
        /// run's is read as a physics difference unless the record says the wind was switched.
        internal static string StartupText() =>
            Off
                ? "WIND OFF - WeatherManager.GetWindAtPos answers Vector3.zero, so the game's " +
                  "aerodynamics fly in still air (Debug.NoWind; a harness switch, normal play leaves it off)"
                : "WIND ON - the game's own gusts and breeze are in every flight, as they always were";

        private static string Format(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// The hole's own wind, from the condition the round loaded. Read-only; nothing here
        /// changes it, and the CourseCondition is what the HUD's wind label reads too.
        private static string ReadCourseWind()
        {
            try
            {
                var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
                var c = cm == null ? null : cm.courseConditionToPlay;
                if (c != null)
                    return $"{c.conditionName ?? "?"} {(c.windSpeed):0.0} m/s {(c.windSpeedName ?? "?")}";

                // No condition on the manager: the plan's R4 says GetWindAtPos then falls back
                // to a constant 1 m/s +X wind, which is worth saying out loud.
                var wm = WeatherManager.Instance;
                if (wm == null) return "no CourseManager condition and no WeatherManager in the scene";
                return $"no condition loaded; WeatherManager.windSpeed {wm.windSpeed:0.0} m/s, " +
                       $"conditions {wm.HasConditions}, seed {wm.ConditionsSeed} " +
                       "(GetWindAtPos answers a constant breeze when no condition is loaded)";
            }
            catch (Exception e)
            {
                return "unreadable (" + e.GetType().Name + ": " + e.Message + ")";
            }
        }
    }
}
