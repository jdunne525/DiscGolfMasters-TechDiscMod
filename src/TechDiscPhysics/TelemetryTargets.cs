// TelemetryTargets.cs - the flights the tuning is fitted to, read from the harness's own CSV.
//
// analysis\flight-comparison\data\flight-telemetry-style files are one row per throw the
// measurement harness made: the release numbers the disc left with, where its first touch of the
// ground came along and across the aim, how high it went above the release, how long it was in
// the air to that touch, and the flags that say whether the throw flew the air its row describes
// or met a tree on the way. Rows flagged not clean are not flights of the launch state, so they
// are not fitted; that is the harness's own rule (FlightRecorder.Write) and this reads the
// answer out of the column it wrote.
//
// Which columns state the flight is decided per row, not per file: a row states a TechDisc path
// in its sim_* columns only when the row itself flew that path. The recorder writes the last
// path it was asked for into every row while the flight option is on, so the throw the harness
// made with its own controls right after a scripted one carries that script's sim_* numbers -
// and its own flight in touch_*. Reading those sim_* columns as the flight of that row's release
// would fit the engine to a flight some other disc flew, so the row's mode and flight note say
// whose path it is, and a row that did not fly the path it carries is read as a game row.
//
// The same release repeated is averaged into one condition. The game is deterministic with the
// wind off - the explorer run repeats a throw to 0.12 m of carry - so three repeats of one row
// are three readings of one flight, not three flights, and fitting them as three would weight a
// condition by how many times somebody pressed the key.
//
// The ground is the row's own: touch_above_release says how far below its release the disc
// touched, which is the depth of that hole's ground at that lie. A TechDisc path ends on flat
// ground at the release's own level, so its rows carry near-zero depths and the game's carry the
// slope below the tee. Comparing carry to carry therefore compares the two flights to the depth
// each of them actually fell to.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TechDiscPhysics
{
    public sealed class TelemetryLoad
    {
        public List<FlightCase> Cases = new List<FlightCase>();
        public List<string> Problems = new List<string>();
        public int RowsRead;
        public int RowsSkipped;
        public int RowsNotClean;
        /// <summary>Rows whose TechDisc numbers were kept although the game's replay of that path
        /// met something on the way.</summary>
        public int RowsReplayHit;
        /// <summary>Rows carrying a TechDisc path that belongs to another throw - the recorder's
        /// last request, still in the columns when the row itself flew game physics.</summary>
        public int RowsForeignPath;
    }

    public static class TelemetryTargets
    {
        /// <summary>Read telemetry rows as flight cases, repeats of one release averaged.</summary>
        public static TelemetryLoad Load(string[] files, string origin)
        {
            TelemetryLoad load = new TelemetryLoad();
            Dictionary<string, List<FlightCase>> byKey = new Dictionary<string, List<FlightCase>>();

            foreach (string file in files)
            {
                if (!File.Exists(file))
                {
                    load.Problems.Add("no such file: " + file);
                    continue;
                }
                string[] lines;
                try { lines = File.ReadAllLines(file, Encoding.UTF8); }
                catch (Exception e) { load.Problems.Add(file + " could not be read: " + e.Message); continue; }
                if (lines.Length < 2) { load.Problems.Add(file + " has no rows"); continue; }

                Dictionary<string, int> col = MapColumns(lines[0]);
                string missing = RequiredColumnsMissing(col);
                if (missing != null)
                {
                    load.Problems.Add(file + " is not a flight telemetry file: no " + missing + " column");
                    continue;
                }

                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.Trim().Length == 0) continue;
                    string[] f = Split(line);
                    load.RowsRead++;

                    // A mode=sim row's TechDisc numbers come from the /v2/flights answer, which a
                    // tree in the game's replay of that path does not change; the row's clean flag
                    // is about the replay. A game row's touch_* is the flight itself, so a row the
                    // harness did not call clean is not a flight of its launch state.
                    bool carriesPath = HasValue(f, col, "sim_carry");
                    bool flewPath = carriesPath && FlewThePath(f, col);
                    if (carriesPath && !flewPath) load.RowsForeignPath++;
                    if (!flewPath && Flag(f, col, "clean") == false)
                    {
                        load.RowsNotClean++;
                        continue;
                    }

                    FlightCase c = Parse(f, col, file, flewPath);
                    if (c == null) { load.RowsSkipped++; continue; }
                    if (flewPath && Flag(f, col, "clean") == false) load.RowsReplayHit++;

                    string key = ConditionKey(c);
                    List<FlightCase> list;
                    if (!byKey.TryGetValue(key, out list)) { list = new List<FlightCase>(); byKey[key] = list; }
                    list.Add(c);
                }
            }

            foreach (KeyValuePair<string, List<FlightCase>> kv in byKey)
            {
                List<FlightCase> group = kv.Value;
                FlightCase first = group[0];
                FlightTarget t = first.Target;
                // The side this condition belongs to is what the row states, not which file it
                // came from: a simulated-path file holds the game's own throws too.
                string side = first.Origin;
                t.GroundBelowReleaseM = Average(group, x => x.Target.GroundBelowReleaseM);
                t.CarryM = Average(group, x => x.Target.CarryM);
                t.RightM = Average(group, x => x.Target.RightM);
                t.ApexAboveReleaseM = Average(group, x => x.Target.ApexAboveReleaseM);
                t.AirTimeSec = Average(group, x => x.Target.AirTimeSec);
                t.EndSpinRpm = Average(group, x => x.Target.EndSpinRpm);
                bool hasSpin = false;
                foreach (FlightCase x in group) if (x.Target.HasEndSpin) hasSpin = true;
                t.HasEndSpin = hasSpin;
                // The trail is not averaged: repeats of one release fly the same path, so the
                // readings of the row that has them are the condition's. Times averaged across a
                // row that states them and one that does not would name a time no flight was read at.
                foreach (FlightCase x in group)
                    if (x.Target.Attitude != null && x.Target.Attitude.Has) { t.Attitude = x.Target.Attitude; break; }
                FlightCase avg = new FlightCase
                {
                    Throw = first.Throw,
                    Target = t,
                    Source = first.Source,
                    Origin = side,
                    Rows = group.Count,
                };
                load.Cases.Add(avg);
            }
            load.Cases.Sort(delegate (FlightCase a, FlightCase b)
            {
                return string.Compare(a.Throw.Label, b.Throw.Label, StringComparison.OrdinalIgnoreCase);
            });
            return load;
        }

        /// <summary>Whether this row's sim_* columns are the flight of this row's own release.
        /// The recorder writes mode from the script row that armed the throw and the flight note
        /// from what the disc was actually flown on, so a row that says game physics did not fly
        /// a path however full its sim_* columns are.</summary>
        private static bool FlewThePath(string[] f, Dictionary<string, int> col)
        {
            string mode = Str(f, col, "mode", "");
            string note = Str(f, col, "flight", "");
            if (mode.Length == 0 && note.Length == 0) return true;   // a file with neither column
            bool modeSaysSim = mode.Equals("sim", StringComparison.OrdinalIgnoreCase);
            bool noteSaysPath = note.StartsWith("simulated path", StringComparison.OrdinalIgnoreCase);
            return modeSaysSim || noteSaysPath;
        }

        private static FlightCase Parse(string[] f, Dictionary<string, int> col, string file, bool fromPath)
        {
            double mph = Num(f, col, "mph");
            double rpm = Num(f, col, "rpm");
            double hyzer = Num(f, col, "hyzer_deg");
            double nose = Num(f, col, "nose_deg");
            double elev = Num(f, col, "elev_deg");
            if (double.IsNaN(mph) || double.IsNaN(rpm) || mph <= 0 || rpm <= 0) return null;
            if (double.IsNaN(hyzer)) hyzer = 0;
            if (double.IsNaN(nose)) nose = 0;
            if (double.IsNaN(elev)) elev = 0;

            // The flight this row says the throw made. A row that flew a path states the TechDisc
            // path in its sim_* columns; a game row states its own first touch in touch_*.
            double carry = fromPath ? Num(f, col, "sim_carry") : Num(f, col, "touch_carry");
            double right = OrZero(fromPath ? Num(f, col, "sim_right") : Num(f, col, "touch_right"));
            double apex = OrZero(fromPath ? Num(f, col, "sim_apex") : Num(f, col, "apex_above_release"));
            double air = fromPath ? Num(f, col, "sim_end_sec") : Num(f, col, "touch_time");
            double belowRelease = fromPath ? Num(f, col, "sim_end_below") : Num(f, col, "touch_above_release");
            double spinRpm = fromPath ? double.NaN : Num(f, col, "touch_rpm");
            if (double.IsNaN(carry) || double.IsNaN(air) || air <= 0) return null;
            if (double.IsNaN(belowRelease)) belowRelease = 0;

            ThrowSetup t = new ThrowSetup
            {
                SpeedMph = mph,
                SpinRpm = rpm,
                HyzerDeg = hyzer,
                NoseAngleDeg = nose,
                LaunchElevationDeg = elev,
                Forehand = Flag(f, col, "forehand") == true,
                Lefty = Flag(f, col, "lefty") == true,
                Disc = Str(f, col, "disc", "disc"),
                MoldType = Str(f, col, "mold_type", "DistanceDriver"),
                MassKg = OrDefault(Num(f, col, "rb_mass_kg"),
                                   OrDefault(Num(f, col, "mold_mass_kg"), DefaultMassKg)),
                DiameterM = OrDefault(Num(f, col, "mold_dia_m"), 0.210),
                TurnNumber = OrZero(Num(f, col, "mold_turn")),
                FadeNumber = OrZero(Num(f, col, "mold_fade")),
                SpeedRating = OrZero(Num(f, col, "mold_speed")),
                GlideRating = OrZero(Num(f, col, "mold_glide")),
            };
            string rowId = Str(f, col, "row_id", "");
            t.Label = rowId.Length > 0 ? rowId : LabelOf(t);
            string origin = fromPath ? "techdisc" : "game";

            FlightTarget target = new FlightTarget
            {
                GroundBelowReleaseM = -belowRelease,
                CarryM = carry,
                RightM = right,
                ApexAboveReleaseM = apex,
                AirTimeSec = air,
                EndSpinRpm = spinRpm,
                HasEndSpin = !double.IsNaN(spinRpm),
                // What the flight looked like part way through, when this row states it. Read only
                // from a row that flew the path it carries, for the same reason its sim_carry is
                // read only then: the recorder leaves the last request's numbers in the columns of
                // the game throw that followed it.
                Attitude = fromPath ? ReadAttitude(f, col) : null,
            };
            return new FlightCase
            {
                Throw = t,
                Target = target,
                Source = file,
                Origin = origin,
            };
        }

        /// <summary>The flight part way through, from the columns tools\techdisc-flights.py writes
        /// beside the end numbers: the time, the roll, the nose and the height at each of the named
        /// times through the flight. A column missing, or a time that is not a time, leaves that
        /// reading out rather than inventing one, so a file written before these columns existed
        /// reads as a flight with no trail and pays nothing for it.</summary>
        private static AttitudeTarget ReadAttitude(string[] f, Dictionary<string, int> col)
        {
            AttitudeTarget trail = new AttitudeTarget();
            for (int i = 1; i <= AttitudeTarget.MaxSamples; i++)
            {
                double t = Num(f, col, "sim_att_sec" + i);
                double roll = Num(f, col, "sim_att_roll" + i);
                double nose = Num(f, col, "sim_att_nose" + i);
                double height = Num(f, col, "sim_att_height" + i);
                if (double.IsNaN(t) || t <= 0 || double.IsNaN(roll) || double.IsNaN(nose)
                    || double.IsNaN(height)) continue;
                trail.Add(t, roll, nose, height);
            }
            return trail;
        }

        /// The release, rounded: two rows that differ by 0.01 mph are the same throw. The side is
        /// part of the key, because the same release stated by a game row and by a path row is two
        /// different flights and averaging them would ask the engine to land between them.
        private static string ConditionKey(FlightCase c)
        {
            ThrowSetup t = c.Throw;
            return string.Format(CultureInfo.InvariantCulture,
                "{9}|{10:0.0}|{0}|{1}|{2:0.0}|{3:0}|{4:0.0}|{5:0.0}|{6:0.0}|{7}|{8}",
                t.Disc.ToLowerInvariant(), t.MoldType, Math.Round(t.SpeedMph * 10) / 10,
                Math.Round(t.SpinRpm), Math.Round(t.HyzerDeg * 10) / 10, Math.Round(t.NoseAngleDeg * 10) / 10,
                Math.Round(t.LaunchElevationDeg * 10) / 10, t.Forehand ? "fh" : "bh", t.Lefty ? "lefty" : "righty",
                c.Origin, Math.Round(c.Target.GroundBelowReleaseM * 2) / 2);
        }

        /// <summary>The cases of one side: the game's own flights, or the flights TechDisc
        /// returned. Which side a case is on is read from the row, so a file that holds both
        /// sides feeds both stages.</summary>
        public static List<FlightCase> CasesWithOrigin(TelemetryLoad load, string origin)
        {
            List<FlightCase> outList = new List<FlightCase>();
            foreach (FlightCase c in load.Cases)
                if (string.Equals(c.Origin, origin, StringComparison.OrdinalIgnoreCase)) outList.Add(c);
            return outList;
        }

        /// <summary>The mass a row that states none flies on. A row can state the mold's listed
        /// mass (mold_mass_kg, what the disc's card prints) or the rigidbody's own (rb_mass_kg,
        /// what the game divides its aerodynamic forces by); a file from before the recorder wrote
        /// the latter states the former, and a row that states neither is flown on this.</summary>
        public const double DefaultMassKg = 0.175;

        public static string LabelOf(ThrowSetup t)
        {
            return string.Format(CultureInfo.InvariantCulture, "S{0:0}P{1:0}H{2:0.#}N{3:0.#}L{4:0.#}",
                t.SpeedMph, t.SpinRpm, t.HyzerDeg, t.NoseAngleDeg, t.LaunchElevationDeg);
        }

        private static double Average(List<FlightCase> group, Func<FlightCase, double> pick)
        {
            double sum = 0;
            int n = 0;
            foreach (FlightCase c in group)
            {
                double v = pick(c);
                if (double.IsNaN(v)) continue;
                sum += v;
                n++;
            }
            return n == 0 ? double.NaN : sum / n;
        }

        private static double OrDefault(double v, double d) { return double.IsNaN(v) ? d : v; }

        private static readonly char[] Delim = { ',' };

        /// <summary>A telemetry row is written with quoted fields when a field holds a comma
        /// (a flight note, a hit list), so a plain Split would shift every column after it.</summary>
        private static string[] Split(string line)
        {
            List<string> outFields = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else if (ch == '"') quoted = false;
                    else cur.Append(ch);
                    continue;
                }
                if (ch == '"') { quoted = true; continue; }
                if (ch == ',') { outFields.Add(cur.ToString()); cur.Clear(); continue; }
                cur.Append(ch);
            }
            outFields.Add(cur.ToString());
            return outFields.ToArray();
        }

        private static Dictionary<string, int> MapColumns(string header)
        {
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string[] names = Split(header);
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i].Trim();
                if (n.Length > 0 && !map.ContainsKey(n)) map[n] = i;
            }
            return map;
        }

        private static readonly string[] Required =
        {
            "mph", "rpm", "hyzer_deg", "nose_deg", "elev_deg", "clean",
        };

        private static string RequiredColumnsMissing(Dictionary<string, int> col)
        {
            foreach (string name in Required)
                if (!col.ContainsKey(name)) return name;
            if (!col.ContainsKey("touch_carry") && !col.ContainsKey("sim_carry"))
                return "touch_carry or sim_carry";
            return null;
        }

        private static bool HasValue(string[] f, Dictionary<string, int> col, string name)
        {
            int i;
            return col.TryGetValue(name, out i) && i >= 0 && i < f.Length && f[i].Trim().Length > 0;
        }

        private static double Num(string[] f, Dictionary<string, int> col, string name)
        {
            int i;
            if (!col.TryGetValue(name, out i)) return double.NaN;
            return Num(f, i);
        }

        private static double OrZero(double v) { return double.IsNaN(v) ? 0 : v; }

        private static bool? Flag(string[] f, Dictionary<string, int> col, string name)
        {
            int i;
            if (!col.TryGetValue(name, out i)) return null;
            return Flag(f, i);
        }

        private static double Num(string[] f, int i)
        {
            if (i < 0 || i >= f.Length) return double.NaN;
            double v;
            if (!double.TryParse(f[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return double.NaN;
            return v;
        }

        private static bool? Flag(string[] f, int i)
        {
            if (i < 0 || i >= f.Length) return null;
            string s = f[i].Trim();
            if (s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            if (s == "0" || s.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            return null;
        }

        private static string Str(string[] f, Dictionary<string, int> col, string name, string fallback)
        {
            int i;
            if (!col.TryGetValue(name, out i) || i < 0 || i >= f.Length) return fallback;
            string s = f[i].Trim();
            return s.Length == 0 ? fallback : s;
        }
    }

    /// <summary>A curve table read in place of the code presets. Rows are `curve,angleRadians,value`
    /// with curve one of cl, cd, cm, and two columns the shipped probe adds behind them when it
    /// sampled more than one mold: `curve,angleRadians,value,moldType,moldName`. The probe is
    /// Debug.AeroProbeFile; before it existed these tables were written by hand out of
    /// DiscFlightCurves' editor methods, and the code presets stand in for any mold no capture
    /// covers.</summary>
    public static class CurveCapture
    {
        public static AeroCurve Read(string text, string which)
        {
            return Read(text, which, null);
        }

        /// <summary>The table one curve of one mold flies on, read for that mold's name when the
        /// caller names one. A capture that names no mold is read for every mold, which is what a
        /// hand-written table of one class means; a capture that names molds is read for the mold it
        /// names. Rows for other molds are not mixed in: two `DistanceDriver` blocks on one angle
        /// axis would be an average of two discs, and the shipped probe writes one block per mold
        /// thrown, so the name column is what tells them apart. Where the caller's disc has no block
        /// of its own and others of its class do, nothing is read - the presets stand in for a disc
        /// nobody sampled rather than one disc's asset flying another.</summary>
        public static AeroCurve Read(string text, string which, string moldType)
        {
            return Read(text, which, moldType, null);
        }

        public static AeroCurve Read(string text, string which, string moldType, string moldName)
        {
            List<double> angles = new List<double>();
            List<double> values = new List<double>();
            List<double> classAngles = new List<double>();
            List<double> classValues = new List<double>();
            if (string.IsNullOrEmpty(text)) return null;
            string want = (moldType ?? "").Trim();
            string name = (moldName ?? "").Trim();
            // A class whose blocks are named is a class sampled disc by disc; an unnamed row in it
            // belongs to a disc that is not this one.
            bool classIsNamed = name.Length > 0 && HasNamedRowsFor(text, want);
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(',');
                if (f.Length < 3) continue;
                if (!f[0].Trim().Equals(which, StringComparison.OrdinalIgnoreCase)) continue;
                string rowName = f.Length >= 5 ? f[4].Trim() : "";
                if (name.Length > 0 && rowName.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    Add(angles, values, f);
                    continue;
                }
                if (classIsNamed) continue;
                if (!RowIsFor(f, want)) continue;
                Add(classAngles, classValues, f);
            }
            List<double> use = angles.Count >= 2 ? angles : classAngles;
            List<double> useV = angles.Count >= 2 ? values : classValues;
            if (use.Count < 2) return null;
            int[] order = SortedOrder(use);
            double[] a2 = new double[order.Length];
            double[] v2 = new double[order.Length];
            for (int i = 0; i < order.Length; i++) { a2[i] = use[order[i]]; v2[i] = useV[order[i]]; }
            return new AeroCurve(a2, v2);
        }

        private static void Add(List<double> angles, List<double> values, string[] f)
        {
            double a, v;
            if (!double.TryParse(f[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out a)) return;
            if (!double.TryParse(f[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return;
            angles.Add(a);
            values.Add(v);
        }

        /// Whether the capture holds rows naming a mold of this mold type - the state that says the
        /// asset was sampled per disc, and that a row naming no disc is somebody else's block.
        public static bool HasNamedRowsFor(string text, string moldType)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string want = (moldType ?? "").Trim();
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(',');
                if (f.Length < 5) continue;
                if (f[4].Trim().Length == 0) continue;
                if (want.Length == 0 || ClassTagMatches(f, want)) return true;
            }
            return false;
        }

        /// Whether a row's mold-type column is this mold's type or its class.
        private static bool ClassTagMatches(string[] f, string want)
        {
            string tag = f.Length >= 4 ? f[3].Trim() : "";
            if (tag.Length == 0) return false;
            if (tag.Equals(want, StringComparison.OrdinalIgnoreCase)) return true;
            MoldClass tagClass = Molds.ClassOf(tag);
            return tag.Equals(tagClass.ToString(), StringComparison.OrdinalIgnoreCase)
                && tagClass == Molds.ClassOf(want);
        }

        /// Whether a row is a row for this mold. `want` empty asks for the rows that name no mold,
        /// which is the shape a single-mold capture has. A row naming a mold matches that mold's
        /// own type or its class, so a `FairwayDriver` row is not read for a `DistanceDriver` but
        /// a `Driver` row is read for both.
        private static bool RowIsFor(string[] f, string want)
        {
            string tag = f.Length >= 4 ? f[3].Trim() : "";
            if (want.Length == 0) return tag.Length == 0;
            if (tag.Length == 0) return true;
            if (tag.Equals(want, StringComparison.OrdinalIgnoreCase)) return true;
            // A tag naming a class ("Driver") covers every mold of that class, which is how the
            // shipped presets are built; a tag naming a mold type covers only that mold.
            MoldClass tagClass = Molds.ClassOf(tag);
            return tag.Equals(tagClass.ToString(), StringComparison.OrdinalIgnoreCase)
                && tagClass == Molds.ClassOf(want);
        }

        /// Which mold types a capture has rows for, as written. A refit is told this so a reader
        /// can see that a disc it fitted was flown on captured curves and a disc it did not was
        /// flown on the presets.
        public static List<string> MoldTypes(string text)        {
            List<string> outList = new List<string>();
            if (string.IsNullOrEmpty(text)) return outList;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(',');
                if (f.Length < 4) continue;
                string tag = f[3].Trim();
                if (tag.Length == 0) continue;
                if (!outList.Contains(tag)) outList.Add(tag);
            }
            outList.Sort();
            return outList;
        }

        /// <summary>Whether a capture holds rows for this mold - its own block, or a table of its
        /// class in a capture that sampled no disc by name. Rows that name no mold are not coverage
        /// for a named capture: they are a hand-written table of one class, and reading them for a
        /// mold nobody sampled would put one disc's curves on another. The simulator applies a
        /// capture to a disc only when this says yes.</summary>
        public static bool Covers(string text, string moldType)
        {
            return Covers(text, moldType, null);
        }

        public static bool Covers(string text, string moldType, string moldName)
        {
            string name = (moldName ?? "").Trim();
            if (name.Length > 0 && MoldNames(text).Contains(name)) return true;
            if (HasNamedRowsFor(text, moldType)) return false;
            foreach (string tag in MoldTypes(text))
                if (RowIsFor(new[] { "cl", "0", "0", tag }, moldType)) return true;
            return false;
        }

        /// The mold names a capture holds rows for, as written. So a report can say which discs flew
        /// their own asset and which flew the presets.
        public static List<string> MoldNames(string text)
        {
            List<string> outList = new List<string>();
            if (string.IsNullOrEmpty(text)) return outList;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(',');
                if (f.Length < 5) continue;
                string nm = f[4].Trim();
                if (nm.Length == 0) continue;
                if (!outList.Contains(nm)) outList.Add(nm);
            }
            outList.Sort();
            return outList;
        }


        private static int[] SortedOrder(List<double> values)
        {
            int[] order = new int[values.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, delegate (int i, int j) { return values[i].CompareTo(values[j]); });
            return order;
        }

        /// <summary>Read a captured set and put it on a disc. Returns the disc unchanged when the
        /// file holds no usable table for its mold, so a caller keeps the presets rather than
        /// flying on an empty curve. `problems` may be null: a caller that reads a capture per
        /// disc, as the simulator does, says nothing about it each time.</summary>
        public static DiscSpec Apply(DiscSpec disc, string text, List<string> problems)
        {
            AeroCurve cl = Read(text, "cl", disc.MoldType, disc.MoldName);
            AeroCurve cd = Read(text, "cd", disc.MoldType, disc.MoldName);
            AeroCurve cm = Read(text, "cm", disc.MoldType, disc.MoldName);
            if (cl == null && cd == null && cm == null)
                return disc;
            if (problems != null)
            {
                problems.Add("curves read from the capture" + (disc.MoldName.Length > 0 ? " of " + disc.MoldName : "")
                             + ": cl " + (cl == null ? "missing, preset kept" : cl.KeyCount + " keys")
                             + ", cd " + (cd == null ? "missing, preset kept" : cd.KeyCount + " keys")
                             + ", cm " + (cm == null ? "missing, preset kept" : cm.KeyCount + " keys"));
            }
            return disc.WithCurves(cl ?? disc.Lift, cd ?? disc.Drag, cm ?? disc.Moment);
        }
    }
}
