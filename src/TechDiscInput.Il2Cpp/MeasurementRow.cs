// MeasurementRow.cs - one row of the measurement script, read from text.
//
// `Debug.ThrowScriptFile` names a CSV of throws, one row per throw, and the plugin takes the
// next row each time it is asked to throw. The rows are the harness's command line: they are how
// a sweep of release numbers, of discs, of winds and of flight engines is run in one session,
// because BepInEx reads Launch.* once at Load and a sweep of those would otherwise be a restart
// per throw.
//
// The row is written in the API's conventions, because a row is handed to the same mapping a real
// Tech Disc throw goes through (TechDiscThrowState.ApplyInputs, the writer being LaunchOverride).
// Only `noseDeg` and `aimOffsetDeg` are written in the GAME's sign, because they are what the
// `launch:` line prints: nose positive is nose DOWN there, and the record is built with the
// negation the shipping path applies. So the row and the log line for the throw agree without a
// second thought about signs.
//
//   seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine
//   1,W-C-B,game,55,1117.6,0,-3,5,0,13/5/-2/175,0/0/0,Captain,BaseGameEngine
//
// The first nine columns are what a row has always carried; the last four are optional and empty
// means "leave that alone":
//
//   `flightNumbers` the four numbers a flight request is made with when the disc in hand cannot be
//   read (see Debug.ScriptFlightNumbers for the default). Empty, and the run pins a mold -
//   Debug.FixDiscMold or this row's own `mold` column - the request is made with that mold's own
//   numbers, so the path is computed for the disc the row throws rather than for a middle that
//   belongs to no disc; empty with no mold pinned falls back as it did.
//   `wind` "along/across/up" in metres per second against this row's own aim: a headwind is a
//   NEGATIVE along number, because the column is the air's velocity and a headwind is air moving at
//   the thrower; a positive across number is air moving toward the thrower's right. It is steady
//   for the length of the throw - no gust, no perlin swing - so a repeat of the row repeats, and it
//   outranks Debug.WindOverride. `0/0/0` is a named still air, which is a different thing from an
//   empty column: an empty column flies the hole's own weather, `0/0/0` answers calm to every
//   sample the flight asks for.
//   `mold` the disc this row is thrown with, matched case-insensitively against the game's own
//   disc prototypes. A row that names a mold pins the disc for the run, which is what makes a
//   table of discs a comparison of discs rather than of whatever the round dealt out.
//   `engine` which flight engine flies this row, by the same loose spelling the config key
//   TechDisc.FlightEngine takes (FlightRule.TryParseOption): `base`, `tuned`,
//   `TechDiscWithWind`, and the rest of the five. A row that names an engine moves the selection
//   before the disc is thrown, so one session can put three engines side by side; what it writes
//   is the same one key the panel's radio and the in-game cycle key write.
//
// Nothing here touches Unity, the game or BepInEx, for the same reason FlightRule.cs and
// DrivingRange.cs do not: src\TechDiscPanelCheck compiles this file and checks the format
// (tools\panel-test.cmd), so a row that would be read wrong fails a check instead of quietly
// flying something else. ThrowScript.cs is the other half - it reads the file, arms the row
// through the shipping mapping, and asks the game for the throw.

using System;
using System.Globalization;

namespace TechDiscInput
{
    /// <summary>One row of Debug.ThrowScriptFile, and the words that say what it asked for.</summary>
    internal sealed class MeasurementRow
    {
        /// Columns, in order, named as the harness's own header names them. A row needs the first
        /// nine; the last four are optional.
        internal static readonly string[] Columns =
        {
            "seq", "id", "mode", "speedMph", "spinRpm", "hyzerDeg", "noseDeg", "launchDeg",
            "aimOffsetDeg", "flightNumbers", "wind", "mold", "engine",
        };

        /// The fewest columns a row can have, and the most it can carry before it is a typo.
        internal const int MinColumns = 9;
        internal const int MaxColumns = 13;

        /// The spin a row takes when it names none: the speed welded to the RPM the game welds to
        /// it, measured on the shipped build at 53.1 mph -> 1079.3 RPM.
        internal const double RpmPerMph = 20.32;

        public int Seq;
        public string Id;
        public string Mode;
        public double Mph, Rpm, Hyzer, Nose, Launch, Offset;
        public string Numbers;

        /// Whether the row's own flightNumbers column named numbers, before the run's default
        /// fills an empty one. The flight request reads a pinned mold's own numbers when the row
        /// names none, so the default must not hide the emptiness.
        internal bool NumbersNamed;
        /// <summary>"along/across/up" m/s against this row's aim, or empty for the session's
        /// Debug.WindOverride or the hole's own weather.</summary>
        public string Wind;
        /// <summary>A mold name to pin this row's disc to, or empty for what the run pins.</summary>
        public string Mold;
        /// <summary>The engine this row flies, in the loose spelling TechDisc.FlightEngine takes,
        /// or empty for the selection the session holds.</summary>
        public string Engine;

        /// Whether a line of the file is a row at all: not blank, not a comment, and with a
        /// sequence number in its first column.
        internal static bool IsRowLine(string line)
        {
            var s = (line ?? "").Trim();
            if (s.Length == 0 || s.StartsWith("#")) return false;
            int seq;
            return int.TryParse(Field(s, 0).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seq);
        }

        /// <summary>
        /// Read one line of the file. False says the line is not a row, or is a row whose sequence
        /// number is not the one being asked for; `whyNot` says which, in the clause a log line has
        /// room for. A row whose numbers do not parse keeps the default named below rather than
        /// flying a NaN: a typo in a row is a row that measures the wrong thing, and it is said in
        /// Describe() with the number it ended up with.
        /// </summary>
        /// <param name="seq">the sequence number the harness is asking for next.</param>
        internal static bool TryParse(string line, int seq, out MeasurementRow row, out string whyNot)
        {
            row = null;
            whyNot = null;
            var s = (line ?? "").Trim();
            if (s.Length == 0 || s.StartsWith("#")) return false;

            var f = s.Split(',');
            int n;
            if (!int.TryParse(f[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
            {
                whyNot = "its first column is not a sequence number";
                return false;
            }
            if (n != seq) return false;
            if (f.Length < MinColumns)
            {
                whyNot = $"it has {f.Length} columns and a row needs at least {MinColumns}";
                return false;
            }

            row = new MeasurementRow
            {
                Seq = n,
                Id = Field(s, 1).Trim(),
                Mode = Field(s, 2).Trim().ToLowerInvariant(),
                Mph = Num(f[3]),
                Rpm = Num(f[4]),
                Hyzer = Num(f[5]),
                Nose = Num(f[6]),
                Launch = Num(f[7]),
                Offset = Num(f[8]),
                Numbers = f.Length > 9 && !string.IsNullOrWhiteSpace(f[9]) ? f[9].Trim() : "",
                NumbersNamed = f.Length > 9 && !string.IsNullOrWhiteSpace(f[9]),
                Wind = f.Length > 10 && !string.IsNullOrWhiteSpace(f[10]) ? f[10].Trim() : "",
                Mold = f.Length > 11 && !string.IsNullOrWhiteSpace(f[11]) ? f[11].Trim() : "",
                Engine = f.Length > 12 && !string.IsNullOrWhiteSpace(f[12]) ? f[12].Trim() : "",
            };

            if (double.IsNaN(row.Mph)) row.Mph = 55;
            if (double.IsNaN(row.Rpm)) row.Rpm = row.Mph * RpmPerMph;
            if (double.IsNaN(row.Hyzer)) row.Hyzer = 0;
            if (double.IsNaN(row.Nose)) row.Nose = 0;
            if (double.IsNaN(row.Launch)) row.Launch = 8;
            if (double.IsNaN(row.Offset)) row.Offset = 0;
            if (row.Mode != "sim") row.Mode = "game";
            return true;
        }

        /// Whether the row carries something in one of its optional columns.
        internal bool HasWind => !string.IsNullOrWhiteSpace(Wind);
        internal bool HasMold => !string.IsNullOrWhiteSpace(Mold);
        internal bool HasEngine => !string.IsNullOrWhiteSpace(Engine);

        /// What the row asks for, in one line of the log - including the two things a row that
        /// names a mold or an engine changes about the session, because a sweep read afterwards has
        /// to say which disc and which engine each row flew.
        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"[{Seq}] {Id} {Mode}: {Mph.ToString("0.0", CultureInfo.InvariantCulture)} mph, ")
              .Append($"{Rpm.ToString("0", CultureInfo.InvariantCulture)} rpm, hyzer {Hyzer:0.#}, nose {Nose:0.#}, ")
              .Append($"launch {Launch:0.#}, aim {(Offset >= 0 ? "+" : "")}{Offset:0.#} deg right")
              .Append(HasMold ? $", disc {Mold}" : ", disc as the run pins it")
              .Append(HasEngine ? $", engine {Engine}" : ", engine as the session holds it")
              .Append(", flight numbers " + (string.IsNullOrWhiteSpace(Numbers) ? "(the run's default)" : Numbers))
              .Append(HasWind ? $", wind {Wind} along/across/up" : ", wind as the session names it")
              .Append(" (nose as the game signs it: positive is nose down)");
            return sb.ToString();
        }

        /// What the row got wrong, in the words a warning line has room for, or null. Only the
        /// optional columns can be named here: a row missing a required column is not a row at all
        /// and TryParse says so.
        public string WhyNotUsable(int columns)
        {
            if (columns > MaxColumns)
                return $"it has {columns} columns and a row carries at most {MaxColumns} " +
                       "(" + string.Join(",", Columns) + "), so what was written after column " +
                       MaxColumns + " is not read";
            return null;
        }

        private static string Field(string s, int i)
        {
            var f = s.Split(',');
            return i < f.Length ? f[i] : "";
        }

        private static double Num(string s)
        {
            double v;
            return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN;
        }
    }
}
