// FlightRule.cs - which engine flies a disc, decided from how it was thrown.
//
// There are three engines in this mod:
//
//   * the game's own physics engine exactly as installed - DiscFlightBehaviour, the disc's own
//     curve asset, this hole's wind and terrain (this is what every throw has always flown);
//   * that same engine with the fitted numbers of TechDisc.TunedFlight put on it;
//   * a path the Tech Disc servers computed for the throw, played back over the disc
//     (TechDisc.SimulatedFlight).
//
// The last two are options, and this file is the rule about when they may be used. The reason
// is that both are Tech Disc corrections: the tuning is a set of numbers fitted against Tech
// Disc flights, and a simulated path is a Tech Disc flight. Neither describes a swing made with
// the mouse, and neither describes a putt:
//
//   * a disc thrown with the in-game controls is flown by the game's engine, UNMODIFIED - the
//     person's swing is their own throw, and a fitted correction owed to a Tech Disc flight has
//     nothing to do with it;
//   * a disc thrown while the game is putting is flown by the game's engine, UNMODIFIED, for the
//     same reason and because the tuning knows drive-shaped throws (40 to 65 mph) and a putt is
//     not one of them;
//   * a disc thrown with the Tech Disc follows whichever engine the two boxes select;
//   * a measurement session is armed to test an engine, so there the selected engine flies every
//     throw however it was thrown - that is what a comparison between two engines is made of,
//     and the runs that fitted the tuning were thrown with the game's own swing;
//   * TechDisc.AlwaysUseSelectedEngine says the same thing on purpose: fly the selected engine
//     however the disc was thrown;
//   * and the moment the disc touches something, the borrowed engine is done with it: from the
//     contact on, the game's unmodified engine flies the disc. A simulated path already handed
//     back at the real ground; this widens that to anything the disc met, and gives the tuned
//     engine the same rule.
//
// The rule is stated here as plain numbers and bools - no Unity, no BepInEx, no game type - for
// the same reason LaunchOverride.cs and TechDiscFlight.cs are: src\TechDiscPanelCheck compiles
// this file and checks every branch of it without the game (tools\panel-test.cmd). FlightEngine.cs
// is the other half: it reads the config entries and the game's state, and hands this file the
// bools.
//
// The disc the simulator is asked to fly is decided here too. The throw record carries the
// flight numbers of the disc the Tech Disc was thrown with; the disc that flies in game is the
// mold the game is holding, and the path is played back onto that disc. Asking for a Bolt's path
// and playing it onto an Explorer is a flight computed for a disc that is not there, so the
// numbers asked for are the flying disc's own, and the throw's numbers are the fallback for a
// throw whose disc cannot be read.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TechDiscInput
{
    /// <summary>Who flies a disc.</summary>
    internal enum FlightEngineKind
    {
        /// The game's own aerodynamics exactly as installed. The default, and the whole of normal play.
        GameUnmodified,
        /// The game's own aerodynamics with tuned-flight.cfg's numbers on them (TechDisc.TunedFlight).
        TunedGameEngine,
        /// A path the Tech Disc servers computed (TechDisc.SimulatedFlight).
        SimulatedPath,
    }

    /// <summary>What flies this disc, and the sentence that says why. The sentence goes into the
    /// throw's log line, so a flight read back afterwards says who flew it.</summary>
    internal readonly struct FlightDecision
    {
        internal readonly FlightEngineKind Engine;
        internal readonly string Why;

        internal FlightDecision(FlightEngineKind engine, string why)
        {
            Engine = engine;
            Why = why;
        }

        /// Whether something other than the game's own unmodified aerodynamics is flying it.
        internal bool Borrowed => Engine != FlightEngineKind.GameUnmodified;
    }

    /// <summary>A config key that says this session is measuring flights rather than playing it.
    /// Named by section and key so the plugin - which holds ConfigEntry objects - and the panel -
    /// which reads the config file - ask the same question of the same list and name one session
    /// the same way.</summary>
    internal readonly struct DebugKey
    {
        internal readonly string Section;
        internal readonly string Key;
        /// A string key is armed when it holds something; a bool key is armed when it says true.
        internal readonly bool ArmedWhenNonEmpty;

        internal DebugKey(string section, string key, bool armedWhenNonEmpty)
        {
            Section = section;
            Key = key;
            ArmedWhenNonEmpty = armedWhenNonEmpty;
        }

        internal string Name => Section + "." + Key;
    }

    internal static class FlightRule
    {
        /// The simulator's own ranges for the four numbers a flight request carries. Weight is in
        /// grams. One source for both the throw record's numbers and a mold's, so a request cannot
        /// be built from a check written twice.
        internal static readonly double SpeedMin = 0, SpeedMax = 14;
        internal static readonly double GlideMin = 1, GlideMax = 6;
        internal static readonly double TurnMin = -4, TurnMax = 3;
        internal static readonly double WeightMinG = 135, WeightMaxG = 180;

        /// How far a mold's numbers and the numbers a path was asked for may differ and still be
        /// the same disc. The request writes numbers to six decimals, a mold holds them to about
        /// two, and the weight crosses a kg-to-grams conversion on the way.
        internal static readonly double NumberTol = 0.05;
        internal static readonly double WeightTolG = 1.0;

        /// The keys that say a session exists to measure flights. Each of them is off or empty in
        /// normal play, and each one is a session that puts two engines side by side - which is
        /// the case the rule excepts, because such a run throws with the game's own controls on
        /// purpose and the engine under test is what it is throwing. In the order they are named:
        /// the plain "I am testing an engine" key first, then the harness, so a session that names
        /// a wind and records flights is still named by the first thing that makes it a run.
        internal static readonly DebugKey[] DebugKeys = new[]
        {
            new DebugKey("Debug", "TestFlightEngine", false),
            new DebugKey("Debug", "ThrowScriptFile", true),
            new DebugKey("Debug", "RecordFlight", false),
            new DebugKey("Debug", "FixDisc", false),
            new DebugKey("Debug", "NoWind", false),
            new DebugKey("Debug", "WindOverride", true),
            new DebugKey("Debug", "AeroProbeFile", true),
            new DebugKey("Debug", "AttitudeProbeFile", true),
        };

        /// <summary>Whether a session is measuring flights, and the first key that says so. `read`
        /// answers a section and key with what the config holds, or null where it holds nothing.</summary>
        internal static bool DebugMode(Func<string, string, string> read, out string which)
        {
            which = null;
            if (read == null) return false;
            foreach (var k in DebugKeys)
            {
                var v = read(k.Section, k.Key);
                if (v == null) continue;
                bool armed = k.ArmedWhenNonEmpty
                    ? !string.IsNullOrWhiteSpace(v)
                    : v.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
                if (armed) { which = k.Name; return true; }
            }
            return false;
        }

        /// The engine the two boxes select. A path wins a tuning when both are on, which is what
        /// TunedFlight does today: it declines to touch a disc a path is driving.
        internal static FlightEngineKind Selected(bool simulatedPathOn, bool tunedFlightOn)
        {
            if (simulatedPathOn) return FlightEngineKind.SimulatedPath;
            if (tunedFlightOn) return FlightEngineKind.TunedGameEngine;
            return FlightEngineKind.GameUnmodified;
        }

        /// <summary>
        /// Which engine flies this disc.
        /// </summary>
        /// <param name="simulatedPathOn">TechDisc.SimulatedFlight.</param>
        /// <param name="tunedFlightOn">TechDisc.TunedFlight.</param>
        /// <param name="thrownByTechDisc">The disc left with a Tech Disc throw's numbers - the
        /// throw the link brought back, which is the only throw these engines were fitted for.</param>
        /// <param name="putting">The game is putting with this swing (Throw.isPutt).</param>
        /// <param name="debugModeName">the harness key that says this session is measuring
        /// flights, or null when it is an ordinary session.</param>
        /// <param name="forceAlways">TechDisc.AlwaysUseSelectedEngine.</param>
        internal static FlightDecision Decide(bool simulatedPathOn, bool tunedFlightOn,
                                              bool thrownByTechDisc, bool putting,
                                              string debugModeName, bool forceAlways)
        {
            var selected = Selected(simulatedPathOn, tunedFlightOn);

            if (selected == FlightEngineKind.GameUnmodified)
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "no flight option is on, so the game's own physics engine flies this disc exactly as installed");

            if (forceAlways)
                return new FlightDecision(selected,
                    Name(selected) + " because TechDisc.AlwaysUseSelectedEngine is on, which flies the selected " +
                    "engine however the disc was thrown");

            if (!string.IsNullOrEmpty(debugModeName))
                return new FlightDecision(selected,
                    Name(selected) + " because a measurement run is armed (" + debugModeName + "), and such a run " +
                    "exists to test this engine on every throw of it, however it was thrown");

            if (putting)
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "the game's own physics engine, unmodified, because this is a putt: the game's putt swing throws " +
                    "it, and neither the fitted tuning nor a simulated flight was measured against a putt");

            if (!thrownByTechDisc)
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "the game's own physics engine, unmodified, because the disc was thrown with the in-game " +
                    "controls: the tuning and the simulated path are Tech Disc corrections, and this swing is not " +
                    "a Tech Disc throw");

            return new FlightDecision(selected,
                Name(selected) + " because the disc was thrown with a Tech Disc throw, which is the engine " +
                "the two boxes select for one");
        }

        /// <summary>What an engine is, in the words the log and the panel use.</summary>
        internal static string Name(FlightEngineKind e)
        {
            switch (e)
            {
                case FlightEngineKind.TunedGameEngine:
                    return "the game's own physics engine with the fitted tuning on it";
                case FlightEngineKind.SimulatedPath:
                    return "a Tech Disc simulated flight path";
                default:
                    return "the game's own physics engine, unmodified";
            }
        }

        /// <summary>The sentence said when a contact ends a borrowed engine. `what` is what the
        /// disc met, as the game named it.</summary>
        internal static string ContactRevertSentence(FlightEngineKind was, string what) =>
            "the disc came into contact with " + (string.IsNullOrEmpty(what) ? "something" : what) +
            ", so from here the game's own physics engine, unmodified, flies it " +
            "(" + Name(was) + " stopped at that contact)";

        /// <summary>
        /// Whether these four numbers are inside the ranges the flight endpoint accepts. The API
        /// answers 400 naming a field that is out of range, so a request is built only from
        /// numbers that pass.
        /// </summary>
        internal static bool ValidNumbers(Dictionary<string, object> numbers, out string whyNot)
        {
            whyNot = null;
            if (numbers == null) { whyNot = "no flight numbers"; return false; }
            if (!Number(numbers, "speed", out var speed)) { whyNot = "no speed"; return false; }
            if (!Number(numbers, "glide", out var glide)) { whyNot = "no glide"; return false; }
            if (!Number(numbers, "turn", out var turn)) { whyNot = "no turn"; return false; }
            if (!Number(numbers, "weight", out var weight)) { whyNot = "no weight"; return false; }
            if (speed < SpeedMin || speed > SpeedMax) { whyNot = $"speed {speed:0.##} is outside {SpeedMin:0}..{SpeedMax:0}"; return false; }
            if (glide < GlideMin || glide > GlideMax) { whyNot = $"glide {glide:0.##} is outside {GlideMin:0}..{GlideMax:0}"; return false; }
            if (turn < TurnMin || turn > TurnMax) { whyNot = $"turn {turn:0.##} is outside {TurnMin:0}..{TurnMax:0}"; return false; }
            if (weight < WeightMinG || weight > WeightMaxG) { whyNot = $"weight {weight:0.##} g is outside {WeightMinG:0}..{WeightMaxG:0} g"; return false; }
            return true;
        }

        private static bool Number(Dictionary<string, object> o, string key, out double v)
        {
            v = double.NaN;
            if (o == null || !o.TryGetValue(key, out var raw)) return false;
            if (raw is double d) { v = d; return true; }
            if (raw is long l) { v = l; return true; }
            if (raw is int i) { v = i; return true; }
            if (raw is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p))
            { v = p; return true; }
            return false;
        }

        /// <summary>
        /// The four numbers a flight request needs, taken from the mold the game is throwing.
        /// The mold holds speed/glide/turn/fade and its mass in kilograms; the endpoint takes
        /// speed/glide/turn/weight with the weight in grams and has no fade field. A mold whose
        /// numbers fall outside the endpoint's ranges is said, not sent.
        /// </summary>
        internal static bool TryMoldNumbers(double speed, double glide, double turn, double massKg,
                                            out Dictionary<string, object> numbers, out string whyNot)
        {
            numbers = null;
            if (double.IsNaN(speed) || double.IsNaN(glide) || double.IsNaN(turn) || double.IsNaN(massKg))
            {
                whyNot = "the mold reports no speed, glide, turn or mass";
                return false;
            }
            var weightG = massKg * 1000.0;
            numbers = new Dictionary<string, object>
            {
                { "speed", speed },
                { "glide", glide },
                { "turn", turn },
                { "weight", weightG },
            };
            if (!ValidNumbers(numbers, out whyNot))
            {
                numbers = null;
                return false;
            }
            whyNot = null;
            return true;
        }

        /// <summary>Whether the numbers a path was asked for describe this mold - the check that
        /// says a path on hand belongs to the disc about to fly it.</summary>
        internal static bool NumbersMatch(Dictionary<string, object> asked,
                                          double speed, double glide, double turn, double massKg)
        {
            if (!TryMoldNumbers(speed, glide, turn, massKg, out var moldNumbers, out _)) return false;
            return Matches(asked, moldNumbers);
        }

        /// <summary>Whether two sets of flight numbers name the same disc.</summary>
        internal static bool Matches(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (a == null || b == null) return false;
            return Close(a, b, "speed", NumberTol) && Close(a, b, "glide", NumberTol) &&
                   Close(a, b, "turn", NumberTol) && Close(a, b, "weight", WeightTolG);
        }

        private static bool Close(Dictionary<string, object> a, Dictionary<string, object> b, string key, double tol)
        {
            if (!Number(a, key, out var x) || !Number(b, key, out var y)) return false;
            return Math.Abs(x - y) <= tol;
        }

        /// <summary>Four numbers as the log prints them: speed/glide/turn/weight.</summary>
        internal static string NumbersAsText(Dictionary<string, object> numbers)
        {
            if (numbers == null) return "none";
            var sb = new System.Text.StringBuilder();
            foreach (var k in new[] { "speed", "glide", "turn", "weight" })
            {
                if (Number(numbers, k, out var v))
                    sb.Append(v.ToString("0.##", CultureInfo.InvariantCulture));
                else sb.Append("none");
                sb.Append('/');
            }
            return sb.ToString().TrimEnd('/');
        }
    }
}
