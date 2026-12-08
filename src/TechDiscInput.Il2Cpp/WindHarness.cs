// The wind, off - or set to a named one - for measurement only.
//
// plans\game-physics-vs-techdisc.md's R4 is the reason this file exists: the game samples
// `WeatherManager.GetWindAtPos(disc position, height above ground)` every physics step, and
// that one vector scales the lift, the drag and the pitching moment (airspeed is |v| minus the
// wind along the disc's own forward) and then pushes the disc sideways near the ground. The gust
// factor the same call returns swings the speed between about 0.56 and 1.75 times the hole's wind
// and swings the direction 53 degrees, so a throw repeated at the same tee with the same launch
// state does not fly the same way twice, and nothing about the flight can be compared with a
// simulation that has no wind in it.
//
// Two switches sit in front of that call, both of them prefixes on each `GetWindAtPos` overload:
//
//   Debug.NoWind      answers Vector3.zero, so the aerodynamics fly in still air and a repeated
//                     throw repeats. That is what every measurement in this repo has run under.
//   Debug.WindOverride  answers a wind the run names - "along/across/up" in metres per second,
//                     read against the throw's own release direction - steady for the whole throw,
//                     no gust and no perlin swing. This is what makes a wind condition testable:
//                     a headwind, a tailwind, a crosswind and a calm are four rows of one file
//                     instead of four holes' weather, and the game's own aerodynamics are then
//                     the reference for what that wind does to a disc. A harness row can name its
//                     own wind (the `wind` column of Debug.ThrowScriptFile's rows), which is how
//                     one session throws calm, head, tail and cross at one tee.
//
// Nothing else in the game is touched - the wind zone, the particles, the audio and the HUD's
// wind label all stay what the hole's CourseCondition says, which is why the record says what the
// hole *would* have blown rather than pretending the hole was calm. The HUD reading the hole's
// own wind while a throw flies a named one is the harness being a harness: what the disc felt is
// in the telemetry row, not on the screen.
//
// Both are harness switches, both are off in normal play, and with both unset the prefixes
// return true and the original method runs untouched.
//
// The prefixes are two because the method has two overloads and the three-argument one is the
// one the aerodynamics step reads on this build (the plan's reading of the April bodies). Each
// counts the samples it answered, so a run says whether a patch fired rather than assuming it:
// a patch that binds and never runs is this build's known hazard, and "wind off" that never
// fired would silently be "wind on".

using System;
using System.Globalization;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    internal static class WindHarness
    {
        /// Debug.NoWind. Off = the game's wind reading runs untouched.
        internal static bool Off;

        /// TechDisc.ForceDisableWind, the app's box: the wind off whatever the flight selection
        /// asks for. Read live rather than held here, so a radio or box moved mid-session is
        /// answered on the next sample rather than at the next restart.
        private static bool ForcedOff => FlightEngine.ForceDisableWind();

        /// Whether the air is calm for the game: the harness's own switch, or the app's box. Both
        /// answer calm, and both count the sample they answered, because "wind off" that never
        /// fired would quietly be wind on. Internal so a telemetry row says wind off for the box
        /// as it does for Debug.NoWind: a row flown in still air that says wind on is a row that
        /// will be compared against a windy one.
        internal static bool Calm => Off || ForcedOff;

        /// Whether the calm is the app's box rather than the harness's switch. A record naming the
        /// wrong key is a record that sends the next reader to a switch nobody touched.
        internal static bool ForcedOffOnly => !Off && ForcedOff;

        /// Debug.WindOverride: "along/across/up" m/s against the throw's aim, or empty. Parsed
        /// once at startup; a spec that does not parse is reported and then ignored.
        internal static string OverrideSpec = "";
        internal static bool OverrideParsed;
        private static D3 _sessionOverride;

        /// The wind the harness row named for this throw, which outranks Debug.WindOverride.
        /// Set by ThrowScript when a row is armed, cleared with the throw.
        private static D3? _rowOverride;

        // What the prefixes answer while a throw is running, in the game's world axes, and
        // whether there is an answer at all. Cleared when the throw completes, so the override
        // belongs to the flight and not to everything after it.
        private static D3 _answer;
        private static bool _hasAnswer;
        private static string _answerText = "";

        /// How many wind samples this throw the harness answered - with calm, or with the named
        /// wind - and how many the game asked for. Read at the throw and at the landing.
        private static int _answered;
        private static int _asked;
        private static int _overridden;

        /// The samples the flight asked for, and how many of them the harness answered calm.
        /// Read at the landing: a patch that bound and never ran is this build's known hazard,
        /// and a "wind off" that never fired would quietly be "wind on".
        internal static int Asked => _asked;
        internal static int Answered => _answered;

        /// How many of the samples were answered with a named wind rather than calm or the
        /// hole's own reading. A named wind that never fired is a run that measured the hole.
        internal static int Overridden => _overridden;

        /// What the hole's own CourseCondition says the wind is, read once per throw. It is not
        /// what the disc felt while the harness answered a wind of its own - it is what the hole
        /// would have blown.
        internal static string CourseWind = "not read";

        /// The wind this throw is being answered with, in the thrower's words, or empty when the
        /// game's own reading runs. Written into the launch line and the telemetry row.
        internal static string AnswerText => _hasAnswer ? _answerText : "";

        /// Read Debug.WindOverride once, at startup, so a mistyped spec is said once.
        internal static void SetOverride(string spec)
        {
            OverrideSpec = spec ?? "";
            _sessionOverride = new D3(0, 0, 0);
            OverrideParsed = false;
            if (OverrideSpec.Trim().Length == 0) return;
            D3 v;
            if (WindDrift.TryParse(OverrideSpec, out v))
            {
                _sessionOverride = v;
                OverrideParsed = true;
            }
        }

        /// The wind a harness row asked for. Null clears it, which is what a row without a
        /// `wind` column does. False says the row named a wind that could not be read, which the
        /// caller logs: a row that silently flew the hole's own breeze is a row that measured
        /// something else.
        internal static bool SetRowOverride(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) { _rowOverride = null; return true; }
            D3 v;
            if (!WindDrift.TryParse(spec, out v)) { _rowOverride = null; return false; }
            _rowOverride = v;
            return true;
        }

        /// The prefixes, one per overload. Returning false replaces the result; the gust factor
        /// goes to 0 as well, so a caller that reads it sees calm rather than a gust of nothing.
        internal static bool WindPrefix(ref UnityEngine.Vector3 __result)
        {
            _asked++;
            if (Calm)
            {
                __result = UnityEngine.Vector3.zero;
                _answered++;
                return false;
            }
            if (!_hasAnswer) return true;
            __result = new UnityEngine.Vector3((float)_answer.X, (float)_answer.Y, (float)_answer.Z);
            _overridden++;
            return false;
        }

        internal static bool WindPrefixGust(ref UnityEngine.Vector3 __result, ref float gustFactor)
        {
            _asked++;
            if (Calm)
            {
                __result = UnityEngine.Vector3.zero;
                gustFactor = 0f;
                _answered++;
                return false;
            }
            if (!_hasAnswer) return true;
            __result = new UnityEngine.Vector3((float)_answer.X, (float)_answer.Y, (float)_answer.Z);
            gustFactor = 0f;    // a named wind is steady; the gust is what makes throws differ
            _overridden++;
            return false;
        }

        /// Start counting for a throw, work out what the prefixes are to answer for it, and read
        /// what the hole's condition says the wind is. `aim` is the release direction the game is
        /// throwing along, which is what a named wind's "along" means. Called from the launch
        /// line, so every throw's record carries both.
        internal static void BeginThrow(Vector3 aim)
        {
            _answered = 0;
            _asked = 0;
            _overridden = 0;
            CourseWind = ReadCourseWind();

            D3? named = _rowOverride ?? (_sessionOverride.IsZero || !OverrideParsed ? (D3?)null : _sessionOverride);
            // Consumed here rather than kept: a row's wind belongs to the throw it was armed for.
            // A throw that never completes - a stall, a hole restart - would otherwise hand its
            // wind to the next throw, which is a different row and maybe no row at all.
            _rowOverride = null;
            if (Calm)
            {
                // Still air outranks a named wind: Debug.NoWind is the switch that makes a repeat
                // repeatable and TechDisc.ForceDisableWind is the app's version of the same ask, so
                // a run that set both means "calm" in every measurement so far.
                _hasAnswer = false;
                _answerText = "";
                return;
            }
            if (named == null)
            {
                _hasAnswer = false;
                _answerText = "";
                return;
            }
            var world = WindDrift.ToWorld(named.Value, new D3(aim.x, aim.y, aim.z)).World;
            _answer = world;
            _answerText = WindDrift.Describe(named.Value) + " (" + named.Value.Text() +
                          " along/across/up; steady, no gust)";
            _hasAnswer = true;
        }

        /// The throw is over: stop answering, so the wind zone and the audio get the hole's own
        /// reading back between throws.
        internal static void EndThrow()
        {
            _hasAnswer = false;
            _answerText = "";
            _rowOverride = null;
        }

        /// "wind off (0 of 142 samples answered calm)", "wind ON (head 5.0 m/s ...)" or
        /// "wind on (course: Canon Park, 4.0 m/s Moderate Breeze)". One phrase, used in the
        /// launch line and in the telemetry row.
        internal static string Describe()
        {
            var hole = "course " + CourseWind;
            if (Off)
                return $"OFF ({hole}; every sample this throw asks for answers calm - the count is in the telemetry row, " +
                       "because the flight has not started yet at this line)";
            if (ForcedOff)
                return $"OFF, FORCIBLY ({hole}; TechDisc.ForceDisableWind overrides the flight selection, so every " +
                       "sample this throw asks for answers calm and no wind term goes on a simulated path - the " +
                       "count is in the telemetry row)";
            if (_hasAnswer)
                return $"OVERIDDEN to {_answerText} - the game's aerodynamics are handed that vector every step " +
                       $"(the hole's own is {CourseWind}); the sample count is in the telemetry row";
            return $"on ({hole}; the game's own reading)";
        }

        /// Say it once at startup, because a flight that is shorter or straighter than another
        /// run's is read as a physics difference unless the record says the wind was switched.
        internal static string StartupText()
        {
            if (Off)
                return "WIND OFF - WeatherManager.GetWindAtPos answers Vector3.zero, so the game's " +
                       "aerodynamics fly in still air (Debug.NoWind; a harness switch, normal play leaves it off)";
            if (ForcedOff)
                return "WIND OFF, FORCIBLY - TechDisc.ForceDisableWind is on, so WeatherManager.GetWindAtPos " +
                       "answers Vector3.zero whatever the hole's CourseCondition says and whatever the flight " +
                       "selection asks for, and no wind term is put on a disc flying a simulated path. It is the " +
                       "box that overrides the selection about the wind alone; a wind named by Debug.WindOverride " +
                       "or by a harness row's `wind` column is answered calm while it is on";
            if (OverrideSpec.Trim().Length > 0)
                return OverrideParsed
                    ? $"WIND OVERRIDE - WeatherManager.GetWindAtPos answers {OverrideSpec} " +
                      "(along/across/up m/s against each throw's own aim) steadily, with no gust, for the length of " +
                      "a throw, so a wind condition is testable and a repeated throw repeats " +
                      "(Debug.WindOverride; a harness switch, normal play leaves it empty). A harness row's own " +
                      "`wind` column outranks it, which is how one session throws calm, head, tail and cross."
                    : $"WIND OVERRIDE NOT SET - Debug.WindOverride says {OverrideSpec}, which is not " +
                      "\"along/across/up\" numbers, so the hole's own wind runs untouched";
            return "WIND ON - the game's own gusts and breeze are in every flight, as they always were";
        }

        /// What the hole being played holds, said at the tee rather than after a throw: the wind the
        /// game's aerodynamics are handed, what the two switches do to it, and what a disc flying a
        /// Tech Disc path gets instead.
        ///
        /// "The wind isn't taking effect" is asked about a hole, and a hole can genuinely be calm -
        /// the Driving Range's own course condition is, so every engine flies still air there - and the
        /// throw's own `wind=` phrase is only read once the disc has landed. This says it while the
        /// person is standing on the tee, which is the difference between a wind that is off and a
        /// hole that has none.
        internal static string HoleWindText()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(ReadCourseWind());
            if (ForcedOff)
                sb.Append(" - but TechDisc.ForceDisableWind is on, so every sample a flight asks for answers " +
                          "calm and no wind term goes on a simulated path: nothing in this hole's air reaches a " +
                          "disc, whichever engine the selection names");
            else if (Off)
                sb.Append(" - but Debug.NoWind answers calm to every sample; it is a harness switch, and " +
                          "normal play leaves it off");
            else if (OverrideParsed && OverrideSpec.Trim().Length > 0)
                sb.Append(" - and Debug.WindOverride replaces it with " + OverrideSpec.Trim() +
                          " along/across/up m/s, steady, for the length of each throw; a harness row's own " +
                          "wind column outranks that");
            else
                sb.Append(" - the game's aerodynamics are handed this reading every step, so a disc flown by " +
                          "the game's own engine flies it, gust included, whatever the selection names");
            if (SimulatedFlight.PathSelected())
                sb.Append(". A disc flown on a Tech Disc path is given the selection's own wind term instead, " +
                          "because the flight request carries no wind field");
            return sb.ToString();
        }

        // The last hole-wind line written, and when it was taken. The reading costs a CourseManager
        // lookup, so it is asked a few times a second rather than every frame, and a line is written
        // only when what it would say is new - a hole, a wind condition or a switch moving.
        private static string _holeWindSeen = "";
        private static float _holeWindAt = -1f;

        /// One line per hole, and one more whenever the hole's air or a wind switch changes. Called
        /// from the frame loop. Nothing in a menu is worth a line: with no condition and no
        /// WeatherManager there is no hole yet, and that reading says so.
        internal static void TickHoleWind()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (_holeWindAt >= 0f && now - _holeWindAt < 1f) return;
            _holeWindAt = now;
            var line = HoleWindText();
            if (line.StartsWith("no CourseManager condition and no WeatherManager")) return;
            if (line == _holeWindSeen) return;
            _holeWindSeen = line;
            TechDiscInputPlugin.Log.LogInfo("WIND HERE: " + line);
        }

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
