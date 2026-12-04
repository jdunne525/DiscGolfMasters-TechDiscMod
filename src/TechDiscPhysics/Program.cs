// Program.cs - the tuner at the command line.
//
//   dotnet run --project src\TechDiscPhysics -- fit
//       Fit on the flights saved in analysis\flight-comparison, write analysis\tuned-physics.
//   dotnet run --project src\TechDiscPhysics -- fit --sim-only --restarts 24 --seed 7 --paths
//       Same, stage 2 only, with more starts, and each throw's path written out.
//   dotnet run --project src\TechDiscPhysics -- eval --tuning analysis\tuned-physics\tuned-flight.cfg
//       Read the residuals of a tuning already written, without fitting.
//   dotnet run --project src\TechDiscPhysics -- throw 55 1118 0 0 8 --plane 5
//       Fly one throw and print what it did. Wind is zero unless --wind says otherwise.
//
// No command here reaches the network. What is fitted is what the measurement harness already
// saved, and what a run writes is saved too, so a later run reads an earlier one.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TechDiscPhysics
{
    public static class Program
    {
        /// <summary>Same as Report's: no byte-order mark on anything a run writes.</summary>
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        private static readonly string[] DefaultGameFiles =
        {
            "analysis/flight-comparison/data/game-physics-windoff.csv",
            "analysis/flight-comparison/data/game-physics-disc-varied.csv",
            "analysis/flight-comparison/data/game-physics-explorer-minoka.csv",
        };

        private static readonly string[] DefaultTechFiles =
        {
            "analysis/flight-comparison/data/simulated-path.csv",
            "analysis/flight-comparison/data/simulated-path-explorer.csv",
        };

        public static int Main(string[] args)
        {
            if (args.Length == 0) { Usage(); return 2; }
            string command = args[0];
            List<string> rest = new List<string>();
            for (int i = 1; i < args.Length; i++) rest.Add(args[i]);

            switch (command)
            {
                case "fit": return Fit(rest);
                case "eval": return Eval(rest);
                case "throw": return Throw(rest);
                case "help": case "--help": Usage(); return 0;
                default: Usage(); return 2;
            }
        }

        private static void Usage()
        {
            Console.WriteLine("usage:");
            Console.WriteLine("  fit [--game f.csv ...] [--sim f.csv ...] [--out dir] [--curves capture.csv]");
            Console.WriteLine("      [--restarts n] [--seed n] [--no-calibrate] [--sim-only] [--paths]");
            Console.WriteLine("      [--wind x,y,z] [--cfg path] [--report path]");
            Console.WriteLine("  eval [--tuning path.cfg] [--game f.csv ...] [--sim f.csv ...] [--wind x,y,z]");
            Console.WriteLine("  throw <mph> <rpm> <hyzerDeg> <noseDeg> <launchDeg> [--disc name] [--mold mold]");
            Console.WriteLine("        [--mass kg] [--dia m] [--plane m] [--tuning path.cfg] [--wind x,y,z]");
            Console.WriteLine("        [--maxsec s] [--path out.csv] [--curves capture.csv]");
            Console.WriteLine("Wind is 0,0,0 unless --wind gives a vector. The tuning is the game's own aero");
            Console.WriteLine("with ten numbers moved; see analysis\\tuned-physics\\README.md.");
        }

        private static int Fit(List<string> args)
        {
            Opts o = new Opts(args);
            string[] gameFiles = o.Files("game", o.Flag("sim-only") ? new string[0] : DefaultGameFiles);
            string[] techFiles = o.Files("sim", DefaultTechFiles);
            string outDir = o.Value("out", Path.Combine("analysis", "tuned-physics"));
            Vec3 wind = o.Wind();
            int restarts = o.Int("restarts", 12);
            int seed = o.Int("seed", 20260714);

            List<string> problems = new List<string>();
            TelemetryLoad game = TelemetryTargets.Load(gameFiles, "game");
            TelemetryLoad tech = TelemetryTargets.Load(techFiles, "techdisc");
            problems.AddRange(game.Problems);
            problems.AddRange(tech.Problems);
            // Which stage a row belongs to is what the row states, not which file it was read
            // from: a simulated-path run also records the game's own throws, and those are the
            // flights stage 1 calibrates on.
            List<FlightCase> gameCases = TelemetryTargets.CasesWithOrigin(game, "game");
            gameCases.AddRange(TelemetryTargets.CasesWithOrigin(tech, "game"));
            List<FlightCase> techCases = TelemetryTargets.CasesWithOrigin(tech, "techdisc");
            techCases.AddRange(TelemetryTargets.CasesWithOrigin(game, "techdisc"));
            int foreign = game.RowsForeignPath + tech.RowsForeignPath;
            if (foreign > 0)
                problems.Add(foreign + " rows carried a TechDisc path that another throw asked for "
                             + "(the recorder keeps the last request in its columns), so they were "
                             + "read as game-engine rows, not as TechDisc flights");
            if (game.RowsNotClean > 0)
                problems.Add(game.RowsNotClean + " game rows the harness did not call clean were not fitted");
            if (tech.RowsReplayHit > 0)
                problems.Add(tech.RowsReplayHit + " TechDisc rows were kept although the game's replay of that path "
                             + "met something: the path the server returned is the flight either way");
            if (game.RowsSkipped > 0) problems.Add(game.RowsSkipped + " game rows had no usable flight and were skipped");
            if (tech.RowsSkipped > 0) problems.Add(tech.RowsSkipped + " TechDisc rows had no usable flight and were skipped");

            DiscSpec basis = null;
            string curveFile = o.Value("curves", null);
            if (curveFile != null)
            {
                if (!File.Exists(curveFile)) { problems.Add("no curve capture at " + curveFile); }
                else
                {
                    DiscSpec driver = DiscSpec.ForMold("DistanceDriver", 0.175, 0.210);
                    basis = CurveCapture.Apply(driver, File.ReadAllText(curveFile), problems);
                }
            }

            Console.WriteLine("game flights:   " + gameCases.Count + " conditions from " + game.RowsRead + " rows");
            Console.WriteLine("TechDisc flights: " + techCases.Count + " conditions from " + tech.RowsRead + " rows");
            if (gameCases.Count == 0 && techCases.Count == 0)
            {
                Console.WriteLine("nothing to fit. Check the file paths, and that the harness's clean rows are there.");
                foreach (string p in problems) Console.WriteLine("  " + p);
                return 1;
            }

            string bounds = o.Value("bounds", "fine").ToLowerInvariant();
            ParamSet tuneParams = bounds == "coarse" ? ParamSet.Coarse() : ParamSet.Fine();
            Console.WriteLine("stage 2 bounds: " + bounds);
            TuningRun run = Tuner.Run(gameCases, techCases, basis, restarts, seed, 60,
                                      o.Flag("no-calibrate"), wind, Console.WriteLine, tuneParams);
            run.UsedCapturedCurves = curveFile != null;
            foreach (string p in problems) run.Notes.Add(p);

            Directory.CreateDirectory(outDir);
            // What the game is handed: stage 2's edit alone. Stage 1's calibration is not in it,
            // and must not be. The calibration exists because the tuner's own model is a
            // reimplementation of the game and not the game - its curves are code presets, its
            // precession is an approximation - and it is what makes that model fly like the
            // recorded game flights. The game already flies like itself, so handing it the
            // calibration would correct a difference it does not have. The edit is the step from
            // a game-like flight to a TechDisc flight, and the game is the game-like side.
            if (run.Applied != null)
                Report.WriteCfg(run.Applied, Path.Combine(outDir, "tuned-flight.cfg"),
                                "Fitted " + run.TechCases.Count + " TechDisc flights, wind zero, from "
                                + (run.Calibrate == null ? "the preset curves" : "a model calibrated on "
                                                           + run.GameCases.Count + " game flights")
                                + ". This file is what TechDisc.TunedFlight applies to the game's aerodynamics.");
            if (run.Combined != null)
                Report.WriteCfg(run.Combined, Path.Combine(outDir, "model-combined.cfg"),
                                "What the tuner's own model flies the TechDisc rows with: stage 1 and stage 2 together, "
                                + "which is how the fit was set up. Not what the game is given - the game gets tuned-flight.cfg, "
                                + "because the game needs no correction for being the game.");
            if (run.Calibrate != null)
                Report.WriteCfg(run.Calibrate.Result.Tuning, Path.Combine(outDir, "calibration.cfg"),
                                "Stage 1 only: the model's correction from the preset curves to the game's own flights. "
                                + "Not applied in game, where the disc flies its own curve asset.");

            Report.WriteThrowRows(Path.Combine(outDir, "simulated-throws.csv"), run, wind);
            Report.WriteResiduals(Path.Combine(outDir, "residuals.csv"), run, wind);
            if (o.Flag("paths")) Report.WritePaths(Path.Combine(outDir, "paths"), run, wind);

            string report = Report.Markdown(run, gameFiles, techFiles, problems, wind, null);
            string reportPath = o.Value("report", Path.Combine(outDir, "report.md"));
            File.WriteAllText(reportPath, report, Utf8);

            Console.WriteLine();
            Console.WriteLine("wrote " + reportPath);
            Console.WriteLine("wrote " + Path.Combine(outDir, "simulated-throws.csv") + " (" +
                              CountRows(run) + " throws)");
            if (run.Applied != null) Console.WriteLine("the game is given: " + run.Applied);
            if (run.Combined != null) Console.WriteLine("the model flies with:  " + run.Combined);
            return 0;
        }

        private static int Eval(List<string> args)
        {
            Opts o = new Opts(args);
            string tuningPath = o.Value("tuning", Path.Combine("analysis", "tuned-physics", "tuned-flight.cfg"));
            AeroTuning tuning = AeroTuning.Identity();
            List<string> problems = new List<string>();
            if (File.Exists(tuningPath))
                tuning = AeroTuning.FromCfg(File.ReadAllText(tuningPath), out problems);
            else { Console.WriteLine("no tuning file at " + tuningPath + "; the game's own values are used"); }
            foreach (string p in problems) Console.WriteLine("  " + p);

            Vec3 wind = o.Wind();
            DiscSpec basis = null;
            string curveFile = o.Value("curves", null);
            if (curveFile != null && File.Exists(curveFile))
                basis = CurveCapture.Apply(DiscSpec.ForMold("DistanceDriver", 0.175, 0.210),
                                          File.ReadAllText(curveFile), problems);

            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(basis, wind, 20.0);
            foreach (string side in new[] { "game", "sim" })
            {
                string[] files = o.Files(side, side == "game" ? DefaultGameFiles : DefaultTechFiles);
                TelemetryLoad load = TelemetryTargets.Load(files, side == "game" ? "game" : "techdisc");
                List<FlightCase> cases = TelemetryTargets.CasesWithOrigin(load, side == "game" ? "game" : "techdisc");
                if (cases.Count == 0) continue;
                Dictionary<string, double> err = Tuner.MeanAbs(cases, sim, tuning);
                Console.WriteLine(side + ": " + cases.Count + " conditions");
                foreach (FlightMetric m in FlightMetrics.All)
                    Console.WriteLine("  mean |error| " + FlightMetrics.Name(m) + " "
                                      + err[FlightMetrics.Name(m)].ToString("0.000", CultureInfo.InvariantCulture));
                Console.WriteLine("  sum of squared normalised residuals "
                                  + Residuals.CostOf(Residuals.Of(cases, tuning, sim, FlightMetrics.All))
                                      .ToString("0.0000", CultureInfo.InvariantCulture));
            }
            return 0;
        }

        private static int Throw(List<string> args)
        {
            Opts o = new Opts(args);
            List<string> pos = o.Positional();
            if (pos.Count < 5) { Console.WriteLine("throw needs: mph rpm hyzerDeg noseDeg launchDeg"); return 2; }
            ThrowSetup t = new ThrowSetup
            {
                SpeedMph = Parse(pos[0], 0),
                SpinRpm = Parse(pos[1], 0),
                HyzerDeg = Parse(pos[2], 0),
                NoseAngleDeg = Parse(pos[3], 0),
                LaunchElevationDeg = Parse(pos[4], 0),
                Disc = o.Value("disc", "disc"),
                MoldType = o.Value("mold", "DistanceDriver"),
                MassKg = o.Double("mass", 0.175),
                DiameterM = o.Double("dia", 0.210),
                Forehand = o.Value("mode", "bh") == "fh",
                Lefty = o.Flag("lefty"),
                Label = "single",
            };
            DiscSpec spec = DiscSpec.ForMold(t.MoldType, t.MassKg, t.DiameterM);
            string curveFile = o.Value("curves", null);
            if (curveFile != null && File.Exists(curveFile))
                spec = CurveCapture.Apply(spec, File.ReadAllText(curveFile), new List<string>());

            AeroTuning tuning = AeroTuning.Identity();
            string tuningPath = o.Value("tuning", null);
            List<string> problems;
            if (tuningPath != null && File.Exists(tuningPath))
                tuning = AeroTuning.FromCfg(File.ReadAllText(tuningPath), out problems);
            else problems = new List<string>();
            foreach (string p in problems) Console.WriteLine("  " + p);

            Vec3 wind = o.Wind();
            double plane = o.Double("plane", 0);
            double maxSec = o.Double("maxsec", 20);
            bool path = o.Flag("path") || o.Value("path", null) != null;
            FlightResult r = FlightEngine.Simulate(t, spec, tuning, wind, plane, maxSec, FlightEngine.FixedStepSec, path);

            Console.WriteLine(t.Label + ": " + t.SpeedMph.ToString("0.0", CultureInfo.InvariantCulture) + " mph, "
                              + t.SpinRpm.ToString("0", CultureInfo.InvariantCulture) + " rpm, hyzer "
                              + t.HyzerDeg.ToString("0.#", CultureInfo.InvariantCulture) + " deg, nose "
                              + t.NoseAngleDeg.ToString("0.#", CultureInfo.InvariantCulture) + " deg, launch "
                              + t.LaunchElevationDeg.ToString("0.#", CultureInfo.InvariantCulture) + " deg, "
                              + t.MoldType + ", ground " + plane.ToString("0.00", CultureInfo.InvariantCulture)
                              + " m below the release, wind " + wind);
            Console.WriteLine("  carry   " + Fmt(r.CarryM) + " m");
            Console.WriteLine("  right   " + Fmt(r.RightM) + " m  (positive is the thrower's right)");
            Console.WriteLine("  apex    " + Fmt(r.ApexAboveReleaseM) + " m above the release");
            Console.WriteLine("  air     " + Fmt(r.EndSec) + " s to the ground" + (r.RanOutOfTime ? " (ran out of time)" : ""));
            Console.WriteLine("  spin    " + Fmt(r.EndSpinRpm) + " rpm at the ground, " + r.Steps + " steps");
            Console.WriteLine("  tuning: " + tuning);
            string pathFile = o.Value("path", null);
            if (pathFile != null && r.Path.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("t_sec,carry_m,right_m,height_m,speed_mps,spin_rpm,aoa_deg,tilt_deg");
                foreach (FlightSample s in r.Path)
                {
                    StringBuilder line = new StringBuilder();
                    Num(line, s.TimeSec); Num(line, s.CarryM); Num(line, s.RightM); Num(line, s.HeightM);
                    Num(line, s.SpeedMps); Num(line, s.SpinRpm); Num(line, s.AoaDeg); Num(line, s.TiltDeg);
                    sb.AppendLine(line.ToString());
                }
                File.WriteAllText(pathFile, sb.ToString(), Utf8);
                Console.WriteLine("  path written to " + pathFile);
            }
            return 0;
        }

        private static int CountRows(TuningRun run)
        {
            int n = 0;
            foreach (FlightCase c in run.GameCases) n += c.Rows;
            foreach (FlightCase c in run.TechCases) n += c.Rows;
            return n;
        }

        private static double Parse(string s, double fallback)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private static string Fmt(double v)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? "n/a" : v.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static void Num(StringBuilder sb, double v)
        {
            sb.Append(v.ToString("0.0000", CultureInfo.InvariantCulture)).Append(',');
        }

        /// <summary>`--key value`, `--flag`, `--key=a=b` for paths, and bare positionals.</summary>
        private sealed class Opts
        {
            private readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            private readonly List<string> _positional = new List<string>();

            public Opts(List<string> args)
            {
                for (int i = 0; i < args.Count; i++)
                {
                    string a = args[i];
                    if (a.StartsWith("--"))
                    {
                        string key = a.Substring(2);
                        int eq = key.IndexOf('=');
                        if (eq >= 0) { _map[key.Substring(0, eq)] = key.Substring(eq + 1); continue; }
                        if (i + 1 < args.Count && !args[i + 1].StartsWith("--"))
                        {
                            List<string> vals = new List<string> { args[i + 1] };
                            i++;
                            while (i + 1 < args.Count && !args[i + 1].StartsWith("--") && LooksLikeFile(args[i + 1]))
                            { i++; vals.Add(args[i]); }
                            _map[key] = string.Join("\u0001", vals);
                        }
                        else _map[key] = "1";
                    }
                    else _positional.Add(a);
                }
            }

            private static bool LooksLikeFile(string s)
            {
                return s.IndexOf('/') >= 0 || s.IndexOf('\\') >= 0 || s.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
            }

            public string Value(string key, string fallback)
            {
                string v;
                if (!_map.TryGetValue(key, out v) || v.Length == 0) return fallback;
                return v.Split('\u0001')[0];
            }

            public string[] Files(string key, string[] fallback)
            {
                string v;
                if (!_map.TryGetValue(key, out v) || v.Length == 0) return fallback;
                return v.Split('\u0001');
            }

            public bool Flag(string key) { return _map.ContainsKey(key); }
            public int Int(string key, int fallback)
            {
                string v;
                int n;
                return _map.TryGetValue(key, out v) && int.TryParse(v, out n) ? n : fallback;
            }
            public double Double(string key, double fallback)
            {
                string v;
                double d;
                return _map.TryGetValue(key, out v)
                       && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : fallback;
            }
            public List<string> Positional() { return _positional; }

            /// <summary>Wind, default zero: the task tunes in still air, and the wind is put back
            /// by asking for it here or by leaving the game's own weather alone.</summary>
            public Vec3 Wind()
            {
                string v;
                if (!_map.TryGetValue("wind", out v) || v.Length == 0) return Vec3.Zero;
                string[] parts = v.Split(',');
                double x = parts.Length > 0 ? Parse(parts[0], 0) : 0;
                double y = parts.Length > 1 ? Parse(parts[1], 0) : 0;
                double z = parts.Length > 2 ? Parse(parts[2], 0) : 0;
                return new Vec3(x, y, z);
            }
        }
    }
}
