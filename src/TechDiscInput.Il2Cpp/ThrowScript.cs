// A file of throws, thrown in order - the measurement harness.
//
// A parameter sweep needs the same throw repeated with one number changed, and the plugin's
// Launch.* config entries cannot do that: BepInEx reads them at Load, so every variant of a
// sweep would be a game restart, and a hole restart is the cheaper thing the game itself offers.
// So the harness reads its throws from a file instead, one row per throw, and takes the next row
// when it is asked to throw. The file is re-read on every throw, which means the person driving
// the run can append a retry row (a different aim, after a throw hit a tree) without restarting
// anything.
//
// The row is written in the API's conventions, because that is what a Tech Disc throw arrives in
// and the row is handed to the same mapping a real throw goes through (TechDiscThrowState.
// ApplyInputs, the writer being LaunchOverride). Only `noseDeg` and `aimOffsetDeg` are written in
// the GAME's sign, because they are what the `launch:` line prints: nose positive is nose DOWN
// there, and the record is built with the negation the shipping path applies. So the row and the
// log line for the throw agree without a second thought about signs.
//
//   seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind
//   1,B-g1,game,55,1100,0,0,8,0,10/5/-1/175,-5/0/0
//
// `mode` is `game` or `sim`: `sim` asks POST /v2/flights for this row's path and flies the disc
// along it (TechDisc.FlightEngine has to name one of the two TechDisc options - TechDiscNoWind,
// TechDiscWithWind - for that to mean anything, and the request is only made for a `sim` row, so
// a `game` row in a session that flies a path still flies the game's own physics). `game`
// writes the row's numbers onto the disc and leaves the flight to the game. `aimOffsetDeg`
// turns the release direction sideways by that many degrees in the game's
// own sense - positive to the thrower's RIGHT - which is how a throw that met a tree is moved a
// few degrees and tried again without touching the aim the mouse holds.
//
// `wind` is the last column and optional: "along/across/up" in metres per second, read against
// this row's own aim, which is how one session throws calm, head, tail and crosswind at one tee
// (Debug.WindOverride says the same thing for every row of a file; a row's own column outranks
// it). A headwind is a NEGATIVE along number, because the column is the air's velocity and a
// headwind is air moving at the thrower. The wind is steady for the length of the throw - no
// gust, no perlin swing - so a repeat of the row repeats. A `game` row throws it through the
// game's own aerodynamics, which is the reference; a `sim` row throws it through the wind term
// TechDisc.SimulatedFlightWind puts on the path - the selection asks for that as
// TechDiscWithWind - which is the thing being compared. Row 1 above is a 5 m/s headwind.
//
// Nothing here is a gameplay feature: `Debug.ThrowScriptFile` empty means no file is read, no
// row is armed, no aim is turned, and a throw is the game's own swing or the Tech Disc throw the
// link brought back, exactly as in normal play.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Dgm;

namespace TechDiscInput
{
    internal static class ThrowScript
    {
        /// Debug.ThrowScriptFile: a CSV of rows. Empty = the harness is off.
        internal static string FilePath = "";

        /// Debug.ScriptFlightNumbers: the disc the rows fly when a row names none, as
        /// "speed/glide/turn/weight" - the four fields the flight endpoint takes. Weight in
        /// grams. It matters for a `sim` row, which is flown by these numbers.
        internal static string DefaultNumbers = "10/5/-1/175";

        /// The row the throw that is happening now was armed from, and how much its aim turned.
        /// Read by FlightRecorder (which rows are whose) and by LaunchTuner (the yaw).
        internal static string RowId;
        internal static string Mode;
        internal static float AimOffsetDeg;

        /// How many rows have been armed, which is which row is next: the file is read again on
        /// every throw, so a row appended between throws is the next throw's.
        private static int _armed;

        internal sealed class Row
        {
            public int Seq;
            public string Id;
            public string Mode;
            public double Mph, Rpm, Hyzer, Nose, Launch, Offset;
            public string Numbers;
            /// <summary>The row's own wind, "along/across/up" m/s against this row's aim, or empty
            /// for the session's Debug.WindOverride or the hole's own wind.</summary>
            public string Wind;

            public string Describe() =>
                $"[{Seq}] {Id} {Mode}: {Mph.ToString("0.0", CultureInfo.InvariantCulture)} mph, " +
                $"{Rpm.ToString("0", CultureInfo.InvariantCulture)} rpm, hyzer {Hyzer:0.#}, nose {Nose:0.#}, " +
                $"launch {Launch:0.#}, aim {(Offset >= 0 ? "+" : "")}{Offset:0.#} deg right, disc {Numbers}" +
                (string.IsNullOrWhiteSpace(Wind) ? "" : $", wind {Wind} along/across/up") +
                $" (nose as the game signs it: positive is nose down)";
        }

        internal static bool Enabled => !string.IsNullOrWhiteSpace(FilePath);

        /// The id the throw the mod is making is keyed by. `script-` prefix says it is a row and
        /// not an account throw, and LaunchTuner's source line reads it as a script row.
        public static string ThrowIdOf(Row r) => "script-" + r.Id;

        /// Prepare the throw the key just asked for. Returns true when the harness released the
        /// disc itself (a `sim` row, whose release waits for its path), false when the caller
        /// should swing as it normally would (a `game` row, or no row at all).
        internal static bool TryPrepareAndRelease()
        {
            AimOffsetDeg = 0f;
            RowId = null;
            Mode = null;
            if (!Enabled) return false;

            var row = ReadRow(_armed + 1);
            if (row == null)
            {
                TechDiscInputPlugin.Log.LogInfo($"measurement script: no row {_armed + 1} in {FilePath} - " +
                                               "this throw is the game's own swing");
                return false;
            }

            _armed++;
            RowId = row.Id;
            Mode = row.Mode;
            AimOffsetDeg = (float)row.Offset;
            // The row's wind, armed before the release so the throw's own wind reading carries it.
            // A wind that does not read is said rather than dropped: the row would otherwise fly
            // the hole's own breeze and be read as the wind its column named.
            if (!WindHarness.SetRowOverride(row.Wind) && !string.IsNullOrWhiteSpace(row.Wind))
                TechDiscInputPlugin.Log.LogWarning($"measurement script row {row.Id}: wind {row.Wind} is not " +
                                                   "\"along/across/up\" numbers, so this throw flies the hole's own wind");

            var record = ThrowRecord.FromJson(BuildJson(row));
            if (record == null)
            {
                TechDiscInputPlugin.Log.LogWarning($"measurement script row {row.Id}: the record could not be built");
                return false;
            }

            // The same arming a Tech Disc throw goes through, so the row's numbers reach the disc
            // by the mapping the panel prints, not by a second one written here.
            TechDiscThrowState.Register(record, $"script row {row.Id} ({row.Numbers})");
            var replace = TechDiscLink.LaunchMode != null &&
                          TechDiscLink.LaunchMode.Value.Trim().StartsWith("Replace", StringComparison.OrdinalIgnoreCase);
            var what = TechDiscThrowState.ApplyInputs(
                record,
                TechDiscLink.InvertHyzer != null && TechDiscLink.InvertHyzer.Value,
                TechDiscLink.InvertSpin != null && TechDiscLink.InvertSpin.Value,
                TechDiscLink.InvertNose == null || TechDiscLink.InvertNose.Value,
                replace,
                (name, v) => { LaunchOverride.Arm(name, v); return true; });
            LaunchOverride.ThrowId = ThrowIdOf(row);
            // A flight path belongs to the throw it was asked for, and SimulatedFlight matches a
            // disc to its path by this id. A row is a throw for that purpose.
            TechDiscLink.ArmedThrowId = ThrowIdOf(row);

            TechDiscInputPlugin.Log.LogInfo($"measurement script: row {row.Describe()} armed" +
                                            (what == "" ? " (nothing was written)" : $" onto the disc:{what}"));

            if (!string.Equals(row.Mode, "sim", StringComparison.OrdinalIgnoreCase)) return false;

            if (!SimulatedFlight.OptionOn)
            {
                TechDiscInputPlugin.Log.LogWarning($"measurement script row {row.Id} asks for a simulated flight, but " +
                                                  "the selection TechDisc.FlightEngine = " +
                                                  FlightRule.Key(FlightEngine.SelectedOption()) +
                                                  " flies no simulated path - the game's own physics flies this disc");
                return false;
            }

            SimulatedFlight.RequestFlight(record, ThrowIdOf(row));
            // The release waits for the path the same way a Tech Disc throw's does, and lets go
            // when the path is on hand, when the request answers nothing, or when the wait runs
            // out - which is the fail-open rule the option already has.
            if (SimulatedFlight.HoldsRelease(ThrowIdOf(row)))
            {
                TechDiscInputPlugin.Log.LogInfo($"measurement script row {row.Id}: the release waits for its path");
                return true;
            }
            TechDiscInputPlugin.ScriptedThrow.ReleaseForTechDiscThrow(ThrowIdOf(row));
            return true;
        }

        /// The row with this sequence number, or null. Re-read every throw, so a row appended
        /// during a run (a retry with a different aim) is picked up.
        private static Row ReadRow(int seq)
        {
            try {
                if (!File.Exists(FilePath))
                {
                    TechDiscInputPlugin.Log.LogWarning($"measurement script: no file at {FilePath}");
                    return null;
                }
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    var f = line.Split(',');
                    if (f.Length < 9) continue;
                    int s;
                    if (!int.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out s)) continue;
                    if (s != seq) continue;

                    var r = new Row
                    {
                        Seq = s,
                        Id = f[1].Trim(),
                        Mode = f[2].Trim().ToLowerInvariant(),
                        Mph = Num(f[3]),
                        Rpm = Num(f[4]),
                        Hyzer = Num(f[5]),
                        Nose = Num(f[6]),
                        Launch = Num(f[7]),
                        Offset = Num(f[8]),
                        Numbers = f.Length > 9 && !string.IsNullOrWhiteSpace(f[9]) ? f[9].Trim() : DefaultNumbers,
                        Wind = f.Length > 10 && !string.IsNullOrWhiteSpace(f[10]) ? f[10].Trim() : "",
                    };
                    if (double.IsNaN(r.Mph)) r.Mph = 55;
                    if (double.IsNaN(r.Rpm)) r.Rpm = r.Mph * 20.32;
                    if (double.IsNaN(r.Hyzer)) r.Hyzer = 0;
                    if (double.IsNaN(r.Nose)) r.Nose = 0;
                    if (double.IsNaN(r.Launch)) r.Launch = 8;
                    if (double.IsNaN(r.Offset)) r.Offset = 0;
                    if (r.Mode != "sim") r.Mode = "game";
                    return r;
                }
            } catch (Exception e) {
                TechDiscInputPlugin.Log.LogWarning($"measurement script: {FilePath} could not be read ({e.Message})");
            }
            return null;
        }

        private static double Num(string s)
        {
            double v;
            return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
        }

        /// The throw record a row stands for, in the API's shape. `noseAngle` is the row's nose
        /// negated - the API gives nose-up as positive, the row gives the game's nose - and the
        /// spin is sent positive, which is the sign the account's own RHBH record came back with
        /// and the one the simulation fades a hyzer to the thrower's left with.
        private static string BuildJson(Row r)
        {
            double speed, glide, turn, weight;
            ParseNumbers(r.Numbers, out speed, out glide, out turn, out weight);

            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"id\":\"").Append(ThrowIdOf(r)).Append("\",");
            sb.Append("\"speedMph\":").Append(Fmt(r.Mph)).Append(',');
            sb.Append("\"spinRpm\":").Append(Fmt(r.Rpm)).Append(',');
            sb.Append("\"hyzerAngle\":").Append(Fmt(r.Hyzer)).Append(',');
            sb.Append("\"noseAngle\":").Append(Fmt(-r.Nose)).Append(',');
            sb.Append("\"launchAngle\":").Append(Fmt(r.Launch)).Append(',');
            sb.Append("\"wobble\":0,");
            sb.Append("\"primaryType\":\"RHBH\",\"secondaryType\":\"Measurement\",\"handedness\":\"RIGHT\",");
            sb.Append("\"flightNumbers\":{\"speed\":").Append(Fmt(speed))
              .Append(",\"glide\":").Append(Fmt(glide))
              .Append(",\"turn\":").Append(Fmt(turn))
              .Append(",\"weight\":").Append(Fmt(weight)).Append("},");
            sb.Append("\"discPresetId\":\"harness\",\"client\":\"measurement-script\",");
            sb.Append("\"deviceUid\":\"measurement-harness\",\"tags\":[\"measurement\"]");
            sb.Append('}');
            // No throwTime: a row is not a throw that happened, and a record that claimed a
            // time would read as a recent one wherever a recency rule is applied.
            return sb.ToString();
        }

        /// "10/5/-1/175" -> speed, glide, turn, weight. Anything unparseable falls back to the
        /// simulator's own middle values, so a typo cannot send a flight request with a zero in it.
        internal static void ParseNumbers(string text, out double speed, out double glide, out double turn, out double weight)
        {
            speed = 10; glide = 5; turn = -1; weight = 175;
            if (string.IsNullOrWhiteSpace(text)) return;
            var parts = text.Split('/');
            if (parts.Length > 0) speed = Clamp(Num(parts[0]), speed, 0, 14);
            if (parts.Length > 1) glide = Clamp(Num(parts[1]), glide, 1, 6);
            if (parts.Length > 2) turn = Clamp(Num(parts[2]), turn, -4, 3);
            if (parts.Length > 3) weight = Clamp(Num(parts[3]), weight, 135, 180);
        }

        private static double Clamp(double v, double fallback, double lo, double hi) =>
            double.IsNaN(v) ? fallback : (v < lo ? lo : (v > hi ? hi : v));

        private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        internal static string StartupText() =>
            Enabled
                ? $"measurement script ON: rows come from {FilePath}; the next throw takes row {_armed + 1}, " +
                  "and each row's numbers are armed the way a Tech Disc throw's are. " +
                  "Rows: seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers[,wind] " +
                  "- wind is along/across/up m/s against that row's aim, a headwind negative along"
                : "measurement script off: no file of throws is read, and a throw is the game's swing or a Tech Disc throw's";

        /// The yaw a row asked for, applied to the release direction. Positive is the thrower's
        /// right, which is Unity's `Cross(up, aim)` - the same vector the drift line calls right.
        /// Rotating about `up` leaves the elevation alone, so it composes with the launch angle.
        internal static UnityEngine.Vector3 Yaw(UnityEngine.Vector3 d, float deg)
        {
            var fx = d.x; var fz = d.z;
            var len = Math.Sqrt(fx * fx + fz * fz);
            if (len < 1e-6 || Math.Abs(deg) < 1e-4f) return d;
            var ux = fx / len; var uz = fz / len;
            // The game's right, off the same cross the drift line reads: (aim.z, 0, -aim.x).
            var rx = uz; var rz = -ux;
            var rad = deg * Math.PI / 180.0;
            var cos = Math.Cos(rad); var sin = Math.Sin(rad);
            return new UnityEngine.Vector3(
                (float)((ux * cos + rx * sin) * len),
                d.y,
                (float)((uz * cos + rz * sin) * len));
        }
    }
}
