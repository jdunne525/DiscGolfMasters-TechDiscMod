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
// What a row is, column by column, and what each column means when it is empty, is
// MeasurementRow.cs - the parsing of it, which holds no Unity and is compiled into
// src\TechDiscPanelCheck so the format is checked without the game. This file is the half that
// needs the game: it reads the file, arms the row through the mapping a real Tech Disc throw goes
// through, moves the disc and the flight engine when the row asks for either, and asks the game
// for the throw.
//
//   seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine
//   1,W-C-B,game,55,1117.6,0,-3,5,0,13/5/-2/175,0/0/0,Captain,BaseGameEngine
//
// `mode` is `game` or `sim`: `sim` asks POST /v2/flights for this row's path and flies the disc
// along it (TechDisc.FlightEngine has to name one of the two TechDisc options - TechDiscNoWind,
// TechDiscWithWind - for that to mean anything, and the request is only made for a `sim` row, so
// a `game` row in a session that flies a path still flies the game's own physics). `game`
// writes the row's numbers onto the disc and leaves the flight to the game. A `sim` row asks for
// its path with the `flightNumbers` column's numbers when it names them, with the pinned mold's
// own numbers when it names none and the run pins a mold - the path is then computed for the disc
// the row throws - and with Debug.ScriptFlightNumbers' default when it names none and nothing is
// pinned. `aimOffsetDeg` turns the release direction sideways by that many degrees in the game's
// own sense - positive to the thrower's RIGHT - which is how a throw that met a tree is moved a
// few degrees and tried again without touching the aim the mouse holds.
//
// `wind` is optional: "along/across/up" in metres per second, read against this row's own aim,
// which is how one session throws calm, head, tail and crosswind at one tee (Debug.WindOverride
// says the same thing for every row of a file; a row's own column outranks it). A headwind is a
// NEGATIVE along number, because the column is the air's velocity and a headwind is air moving at
// the thrower, and a positive across number is air moving toward the thrower's right. The wind is
// steady for the length of the throw - no gust, no perlin swing - so a repeat of the row repeats.
// A `game` row throws it through the game's own aerodynamics, which is the reference; a `sim` row
// throws it through the wind term TechDisc.SimulatedFlightWind puts on the path - the selection
// asks for that as TechDiscWithWind - which is the thing being compared. Row 1 above is a 5 m/s
// headwind.
//
// `mold` pins the disc this row is thrown with, and `engine` moves the flight selection to the
// engine that row flies before the disc is thrown. Those two are what make one session a table: a
// row per disc, a row per engine, and the telemetry row naming both. A mold names the game's own
// disc prototype (DiscHarness), and an engine name is read by the same loose spelling as
// TechDisc.FlightEngine (FlightRule.TryParseOption), written by the same writer as the panel's
// radio and the in-game cycle key (Plugin.WriteFlightOption).
//
// Nothing here is a gameplay feature: `Debug.ThrowScriptFile` empty means no file is read, no
// row is armed, no aim is turned, no disc or engine is moved, and a throw is the game's own swing
// or the Tech Disc throw the link brought back, exactly as in normal play.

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

        /// How many rows this session has armed, which is how a run driver knows what comes next
        /// and how it says "the file is out of rows" rather than throwing an empty swing.
        internal static int Armed => _armed;

        /// Whether the file holds the row with this sequence number. A run driver asks it before it
        /// asks for a throw, so the last row of a sweep is not followed by a swing that had no row
        /// behind it.
        internal static bool HasRow(int seq) => ReadRow(seq) != null;

        internal static bool Enabled => !string.IsNullOrWhiteSpace(FilePath);

        /// The id the throw the mod is making is keyed by. `script-` prefix says it is a row and
        /// not an account throw, and LaunchTuner's source line reads it as a script row.
        public static string ThrowIdOf(MeasurementRow r) => "script-" + r.Id;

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
            if (!WindHarness.SetRowOverride(row.Wind) && row.HasWind)
                TechDiscInputPlugin.Log.LogWarning($"measurement script row {row.Id}: wind {row.Wind} is not " +
                                                   "\"along/across/up\" numbers, so this throw flies the hole's own wind");

            // The disc this row is thrown with, then the engine that flies it. Both are moved
            // before the disc leaves, because both are decided at the release: the mold the game
            // throws is read by the aerodynamics and by the flight request, and the engine is
            // asked of the selection when the throw is built.
            var movedDisc = row.HasMold ? DiscHarness.Retarget(row.Mold) : null;
            var movedEngine = row.HasEngine ? SelectEngineForRow(row) : null;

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
                                            (what == "" ? " (nothing was written)" : $" onto the disc:{what}") +
                                            (movedDisc == null ? "" : "; " + movedDisc) +
                                            (movedEngine == null ? "" : "; " + movedEngine));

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

        /// Move the flight selection to the engine this row names, and say what moved. The name is
        /// read by FlightRule.TryParseOption - the same loose reading as the config key
        /// TechDisc.FlightEngine - and written by the same writer as the panel's radio and the
        /// in-game cycle key, so a row's engine is the selection the next throw flies and the
        /// selection the config file holds afterwards.
        ///
        /// A name that matches nothing is said and changes nothing: a row whose engine was
        /// miswritten flies the engine the session already held, and the log says which row asked
        /// for something that was not taken rather than leaving the row to be read as its engine.
        private static string SelectEngineForRow(MeasurementRow row)
        {
            FlightEngineOption option;
            if (!FlightRule.TryParseOption(row.Engine, out option))
            {
                TechDiscInputPlugin.Log.LogWarning($"measurement script row {row.Id}: engine {row.Engine} names " +
                                                   "none of the four the panel lists, so this throw flies the engine " +
                                                   "the session holds (" +
                                                   FlightRule.Key(FlightEngine.SelectedOption()) + ")");
                return null;
            }

            var from = FlightEngine.SelectedOption();
            TechDiscInputPlugin.WriteFlightOption(option);
            // The tuned option reads its numbers from a file, and the cycle key looks for it at the
            // press rather than at the next throw; a row is the same kind of moment.
            if (FlightRule.KindOf(option) == FlightEngineKind.TunedGameEngine) TunedFlight.Load();
            return "the flight engine moved from " + FlightRule.Key(from) + " to " + FlightRule.Key(option) +
                   " (" + FlightRule.PositionText(option) + ", " + FlightRule.OptionText(option,
                   FlightEngine.ForceDisableWind()) + "), written to " + FlightRule.OptionKey +
                   " as a press of " + FlightRule.EngineKeyKey + " writes it";
        }

        /// The row with this sequence number, or null. Re-read every throw, so a row appended
        /// during a run (a retry with a different aim) is picked up.
        private static MeasurementRow ReadRow(int seq)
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
                    if (!MeasurementRow.IsRowLine(line)) continue;
                    string whyNot;
                    MeasurementRow row;
                    if (!MeasurementRow.TryParse(line, seq, out row, out whyNot))
                    {
                        if (whyNot != null)
                            TechDiscInputPlugin.Log.LogWarning($"measurement script row {seq}: {whyNot}");
                        continue;
                    }
                    if (row.Numbers.Length == 0) row.Numbers = DefaultNumbers;
                    var tooMany = row.WhyNotUsable(line.Split(',').Length);
                    if (tooMany != null)
                        TechDiscInputPlugin.Log.LogWarning($"measurement script row {row.Id}: {tooMany}");
                    return row;
                }
            } catch (Exception e) {
                TechDiscInputPlugin.Log.LogWarning($"measurement script: {FilePath} could not be read ({e.Message})");
            }
            return null;
        }

        /// The throw record a row stands for, in the API's shape. `noseAngle` is the row's nose
        /// negated - the API gives nose-up as positive, the row gives the game's nose - and the
        /// spin is sent positive, which is the sign the account's own RHBH record came back with
        /// and the one the simulation fades a hyzer to the thrower's left with.
        private static string BuildJson(MeasurementRow r)
        {
            double speed, glide, turn, weight;
            // A row that pins a mold and names no numbers asks the path for that mold's own
            // numbers, so the flight is computed for the disc the row throws rather than for
            // middle values that belong to no disc - a path asked for one disc and played onto
            // another is the thing the request's own numbers exist to prevent. A row that names
            // numbers keeps them, and a row that names neither falls back as ParseNumbers does.
            var pinned = DiscHarness.PinnedOrNamedMold();
            if (!r.NumbersNamed && pinned != null)
            {
                speed = pinned.speed;
                glide = pinned.glide;
                turn = pinned.turn;
                weight = pinned.mass * 1000.0;
            }
            else
            {
                ParseNumbers(r.Numbers, out speed, out glide, out turn, out weight);
            }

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

        private static double Num(string s)
        {
            double v;
            return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
        }

        private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        internal static string StartupText() =>
            Enabled
                ? $"measurement script ON: rows come from {FilePath}; the next throw takes row {_armed + 1}, " +
                  "and each row's numbers are armed the way a Tech Disc throw's are. " +
                  "Rows: " + string.Join(",", MeasurementRow.Columns) +
                  " - wind is along/across/up m/s against that row's aim, a headwind negative along and " +
                  "a wind blowing toward the thrower's right positive across; mold names the disc that " +
                  "row is thrown with; engine names the flight engine that row flies"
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
