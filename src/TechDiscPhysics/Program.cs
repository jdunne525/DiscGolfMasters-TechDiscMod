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

        /// <summary>The TechDisc flights the tuning is fitted to. These are the /v2/flights answers
        /// saved by tools\techdisc-flights.py, each path read at the depth of the game row it is
        /// paired with (`--depths`), so a target's carry is measured to the ground the game's disc
        /// actually touched - which is what the pair is compared at. The two `simulated-path` files
        /// that came before these were read at a dropped 5.0 and 7.5 m instead, and fitting them
        /// fitted a flight to a ground its pair never reached.</summary>
        private static readonly string[] DefaultTechFiles =
        {
            "analysis/flight-comparison/data/techdisc-flights-targets.csv",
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
                case "predict": return Predict(rest);
                case "throw": return Throw(rest);
                case "trail": return Trail(rest);
                case "transfer": return Transfer(rest);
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
            Console.WriteLine("       [--curves capture.csv] [--tolerance m] [--game-bias file|none]");
            Console.WriteLine("      eval and throw fly the rows with the shipped curve capture unless");
            Console.WriteLine("      --curves says otherwise: the code's own preset tables are another disc,");
            Console.WriteLine("      and the errors or the path would be about that disc rather than about");
            Console.WriteLine("      the tuning.");
            Console.WriteLine("  throw <mph> <rpm> <hyzerDeg> <noseDeg> <launchDeg> [--disc name] [--mold mold]");
            Console.WriteLine("        [--mass kg] [--dia m] [--turn n] [--fade f] [--plane m] [--tuning path.cfg]");
            Console.WriteLine("        [--wind x,y,z] [--maxsec s] [--path out.csv] [--curves capture.csv]");
            Console.WriteLine("  predict [--sim f.csv ...] [--tuning path.cfg] [--curves capture.csv]");
            Console.WriteLine("          [--depths row.csv] [--wind x,y,z] [--out path.csv]");
            Console.WriteLine("      predict flies target rows with a tuning and writes what the model says");
            Console.WriteLine("      they land, each at the depth --depths gives it, for the acceptance run.");
            Console.WriteLine("  trail [--file attitude.csv] [--tuning path.cfg] [--curves capture.csv]");
            Console.WriteLine("        [--wind x,y,z] [--maxsec s] [--all]");
            Console.WriteLine("      trail reads the shipped disc's per-frame motion written by");
            Console.WriteLine("      Debug.AttitudeProbeFile and flies the same release in the model, side by side.");
            Console.WriteLine("  transfer [--scores acceptance-rN-acc-*.csv ...] [--predictions model-predictions.csv]");
            Console.WriteLine("           [--out game-transfer.csv]");
            Console.WriteLine("      transfer measures, per mold, how far the shipped game's first touch sits from");
            Console.WriteLine("      the model's flight of the same throw - the file `fit --game-bias` and");
            Console.WriteLine("      `eval --game-bias` read. --predictions is `predict --depths` over the same rows.");
            Console.WriteLine("  fit and eval take [--game-bias game-transfer.csv] [--game-bias none];");
            Console.WriteLine("      with the file present they read the acceptance metric as the game answers it.");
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
            string curveText = null;
            if (curveFile != null)
            {
                if (!File.Exists(curveFile)) { problems.Add("no curve capture at " + curveFile); }
                else
                {
                    curveText = File.ReadAllText(curveFile);
                    List<string> captured = CurveCapture.MoldTypes(curveText);
                    if (captured.Count > 0)
                        problems.Add("curves captured from the shipped asset for " + captured.Count +
                                     " molds: " + string.Join(", ", captured.ToArray()) +
                                     "; a mold not listed there is flown on the code presets");
                    else
                    {
                        // The old shape: one untagged table, read as the DistanceDriver class.
                        DiscSpec driver = DiscSpec.ForMold("DistanceDriver", 0.175, 0.210);
                        basis = CurveCapture.Apply(driver, curveText, problems);
                    }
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

            // The roster fit (plans\tuned-flight-every-disc.md): a file whose class tables are accepted
            // and must not be re-fitted, with the new discs corrected on top of them and the law
            // regressed over those corrections. Without it the fit is round 6's method unchanged.
            string classBasisPath = o.Value("class-basis", null);
            TuningFile classBasis = null;
            if (classBasisPath != null)
            {
                if (!File.Exists(classBasisPath))
                {
                    Console.WriteLine("no class basis at " + classBasisPath);
                    return 1;
                }
                List<string> cp = new List<string>();
                classBasis = TuningFile.FromCfg(File.ReadAllText(classBasisPath), out cp);
                foreach (string p in cp) problems.Add(p);
                Console.WriteLine("class basis: " + classBasisPath + " (sections for "
                                  + string.Join(", ", classBasis.ClassSections().ToArray())
                                  + "), kept as accepted; a class with no section there is fitted on"
                                  + " the flights its thrown discs pooled");
            }

            // The measured metres between the model's landing and the shipped game's first touch.
            // It is applied by default when the file is there, because what the game is handed is
            // the edit that puts the shipped disc on TechDisc's flight, not the edit that puts the
            // model's reimplementation on it. `--game-bias none` scores the model's own landing.
            string biasArg = o.Value("game-bias", DefaultGameTransferFile);
            List<string> biasProblems = new List<string>();
            GameTransfer bias = biasArg == null || biasArg.Equals("none", StringComparison.OrdinalIgnoreCase)
                ? null : GameTransfer.ReadFile(biasArg, out biasProblems);
            foreach (string p in biasProblems) problems.Add(p);
            Console.WriteLine("game transfer: " + (bias == null || bias.IsEmpty()
                ? "none - stage 2 is scored on the model's own landing"
                : biasArg + " (" + bias + ") - stage 2 is scored on the landing the game is measured to give"));

            TuningRun run = Tuner.Run(gameCases, techCases, basis, restarts, seed, 60,
                                      o.Flag("no-calibrate"), wind, Console.WriteLine, tuneParams,
                                      curveText, bias, classBasis);
            run.UsedCapturedCurves = curveText != null;
            run.GameBiasFile = bias == null || bias.IsEmpty() ? null : biasArg;
            foreach (string p in problems) run.Notes.Add(p);

            Directory.CreateDirectory(outDir);
            // Three files, because three different things are being described.
            //
            // `tuned-flight.cfg` is what the game is handed: the whole edit per mold - stage 1's
            // calibration with stage 2's tune on top. The plan's cause 1 is exactly this file. A file carrying only the tune was fitted with something underneath
            // it that the game never got, so the game flew the shorter half of the edit and `eval`
            // on the file said 17.4 m where the report's stage 2 said 9.5 m. The plugin patches the
            // eight quantities the tuner moves - the lift, drag and moment curve reads, the angle of
            // attack, the spin bleed, the inertia tensor, the turn and fade forces - so the whole
            // edit is expressible in game and is what the fit flew.
            //
            // `model-calibration.cfg` is stage 1 on its own, per mold: what the model needs to fly a
            // mold the way the game flies it with the option off. `eval` measures the game's own rows
            // with it, and `trail` measures it frame by frame against Debug.AttitudeProbeFile.
            //
            // `model-combined.cfg` is the same numbers as tuned-flight.cfg, written under the
            // tuner's own name so that "what the game is handed" and "what the model flew" are two
            // files a reader can diff rather than one file and a claim.
            TuningFile gameFile = classBasis != null ? Report.RosterFileOf(run) : Report.GameFileOf(run);
            if (classBasis != null)
            {
                List<string> sectioned = new List<string>();
                foreach (string d in run.CorrectedDiscs())
                    if (run.FullDiscSections.Contains(d)) sectioned.Add(d);
                List<string> corrected = new List<string>();
                foreach (string d in run.CorrectedDiscs())
                    if (!run.FullDiscSections.Contains(d)) corrected.Add(d);
                Report.WriteTuningFile(gameFile, Path.Combine(outDir, "tuned-flight.cfg"),
                                       "Roster fit: " + run.TechCases.Count + " TechDisc flights of "
                                       + Report.CountDiscs(run.TechCases) + " discs, wind zero, over the accepted "
                                       + "class tables of " + classBasisPath + ". Class tables kept as accepted: "
                                       + string.Join(", ", classBasis.ClassSections().ToArray())
                                       + "; corrections on three rows of a disc (two sideways accelerations over "
                                       + "the class): " + string.Join(", ", corrected.ToArray())
                                       + (sectioned.Count > 0
                                           ? "; sections of their own, fitted on " + Tuner.MinTechForMoldTune
                                             + " rows or more (curve side included): "
                                             + string.Join(", ", sectioned.ToArray())
                                           : "")
                                       + "; the law for a disc nobody threw: "
                                       + (run.Law != null && run.Law.Law.HasTerms() ? run.Law.Law.ToString() : "not fitted")
                                       + ". Read by TechDisc.TunedFlight: name, then mold type, then class, "
                                       + "then law, then base.");
                Console.WriteLine();
                Console.WriteLine("wrote " + Path.Combine(outDir, "tuned-flight.cfg") + " (roster fit)");
                foreach (string disc in run.CorrectedDiscs())
                    Console.WriteLine("  [" + disc + "] on " + run.DiscClass[disc] + ": "
                                      + run.CorrectionSection[disc]);
                if (run.Law != null && run.Law.Law.HasTerms())
                {
                    Console.WriteLine("  [Law]: " + run.Law.Law);
                    Console.WriteLine("  law held-out error: turn " + Num3(run.Law.LooRmseTurn)
                                      + ", fade " + Num3(run.Law.LooRmseFade)
                                      + " m/s^2 per number, in-sample turn " + Num3(run.Law.FitRmseTurn)
                                      + ", fade " + Num3(run.Law.FitRmseFade));
                    List<string> ld = new List<string>(run.Law.LooTurnByDisc.Keys);
                    ld.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string d in ld)
                        Console.WriteLine("    " + d + ": held-out turn " + Num3(run.Law.LooTurnByDisc[d])
                                          + (run.Law.LooFadeByDisc.ContainsKey(d)
                                             ? ", held-out fade " + Num3(run.Law.LooFadeByDisc[d]) : ", fade not exercised"));
                }
            }
            else if (!gameFile.Base.IsIdentity() || gameFile.Sections.Count > 0)
                Report.WriteTuningFile(gameFile, Path.Combine(outDir, "tuned-flight.cfg"),
                                       "Fitted " + run.TechCases.Count + " TechDisc flights, wind zero, "
                                       + (run.Calibrate == null ? "on the curves it flies" : "from a model calibrated on "
                                                                  + run.GameCases.Count + " game flights")
                                       + ". What TechDisc.TunedFlight puts on the game's aerodynamics: the whole "
                                       + "edit - the calibration with the tune - with a section per mold fitted on "
                                       + "flights of its own (" + string.Join(", ", run.TunedMolds().ToArray()) + ").");
            if (run.Calibrate != null || run.CalibrateByMold.Count > 0)
                Report.WriteTuningFile(Report.CalibrationFileOf(run), Path.Combine(outDir, "model-calibration.cfg"),
                                       "Stage 1 alone, per mold: what the tuner's model needs to fly this mold the way "
                                       + "the shipped game flies it with TechDisc.TunedFlight off. Its part of "
                                       + "tuned-flight.cfg, written out on its own so the two halves of the edit can be "
                                       + "read apart, and measured frame by frame by `trail`.");
            if (run.Combined != null)
                Report.WriteTuningFile(Report.CombinedFileOf(run), Path.Combine(outDir, "model-combined.cfg"),
                                       "What the tuner's own model flies each mold's TechDisc rows with. The same "
                                       + "numbers tuned-flight.cfg carries - a mold's calibration with its tune on top - "
                                       + "under the tuner's name, so the game's file and the model's stand are two "
                                       + "files rather than a file and a claim.");
            if (run.Calibrate != null)
                Report.WriteCfg(run.Calibrate.Result.Tuning, Path.Combine(outDir, "calibration.cfg"),
                                "Stage 1 only, shared across molds: the numbers model-calibration.cfg carries as its "
                                + "base, written out on their own for a reader holding one set of numbers.");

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
            if (run.Applied != null) Console.WriteLine("the tune, shared base:  " + run.Applied);
            foreach (string mold in run.TunedMolds())
                Console.WriteLine("the tune for " + mold + ": " + gameFile.For(mold));
            if (run.Combined != null)
                Console.WriteLine("the model flies a distance driver with: " + run.CombinedFor("DistanceDriver"));
            return 0;
        }

        /// <summary>Fly recorded conditions with a tuning file and say how far they land from the
        /// flight they were meant to match. This is the metric the plan's 5 m is read off: a
        /// TechDisc row is flown with the calibration of its mold under that mold's tune, which is
        /// the tuner's stand for the shipped game flying the tuned disc, so the errors printed here
        /// for `sim` are the errors the game shows if it flies as the model says it does. The plan
        /// asks for the worst disc and worst condition, not the mean, so the worst row is printed
        /// and the exit code answers with it.</summary>
        private static int Eval(List<string> args)
        {
            Opts o = new Opts(args);
            string tuningPath = o.Value("tuning", Path.Combine("analysis", "tuned-physics", "tuned-flight.cfg"));
            List<string> problems = new List<string>();
            TuningFile file = new TuningFile();
            if (File.Exists(tuningPath))
                file = TuningFile.FromCfg(File.ReadAllText(tuningPath), out problems);
            else { Console.WriteLine("no tuning file at " + tuningPath + "; the game's own values are used"); }
            foreach (string p in problems) Console.WriteLine("  " + p);

            string calPath = o.Value("calibration", Path.Combine("analysis", "tuned-physics", "model-calibration.cfg"));
            TuningFile cal = new TuningFile();
            List<string> calProblems = new List<string>();
            if (File.Exists(calPath))
            {
                cal = TuningFile.FromCfg(File.ReadAllText(calPath), out calProblems);
                Console.WriteLine("calibration: " + calPath + " ("
                                  + (cal.Sections.Count > 0
                                     ? "sections for " + string.Join(", ", cal.SectionNames().ToArray())
                                     : "one base set") + ")");
            }
            else Console.WriteLine("no calibration file at " + calPath + "; the model flies the curves it is given");
            foreach (string p in calProblems) Console.WriteLine("  " + p);

            double tolerance = o.Double("tolerance", 5.0);

            // The metres the shipped game's disc is from what the model flies with the same
            // numbers. With it, the metric below answers the plan's question - where the game's
            // first touch lands against TechDisc's flight - rather than where the model's flat
            // plane is crossed. `--game-bias none` reads the model's own landing.
            string biasArg = o.Value("game-bias", DefaultGameTransferFile);
            List<string> biasProblems = new List<string>();
            GameTransfer bias = biasArg == null || biasArg.Equals("none", StringComparison.OrdinalIgnoreCase)
                ? null : GameTransfer.ReadFile(biasArg, out biasProblems);
            foreach (string p in biasProblems) Console.WriteLine("  " + p);

            Vec3 wind = o.Wind();
            DiscSpec basis = null;
            // The curves the shipped game flies with, the same default `predict` and `trail` use:
            // eval reads the tuned engine as the game flies it, and the code's own preset tables are
            // a different disc - flown without them, a tuned row lands tens of metres short of the
            // flight it is being judged against and the errors say nothing about the tuning.
            string curveFile = o.Value("curves", DefaultCurveFile);
            string curveText = null;
            if (curveFile != null && File.Exists(curveFile))
            {
                curveText = File.ReadAllText(curveFile);
                List<string> captured = CurveCapture.MoldTypes(curveText);
                Console.WriteLine("curves: " + (captured.Count > 0
                    ? "the shipped asset for " + captured.Count + " molds (" + string.Join(", ", captured.ToArray()) + ")"
                    : "one untagged table, read as the DistanceDriver class"));
                if (captured.Count == 0)
                    basis = CurveCapture.Apply(DiscSpec.ForMold("DistanceDriver", 0.175, 0.210),
                                              curveText, problems);
            }
            else if (curveFile != null)
                Console.WriteLine("no curve capture at " + curveFile + "; the code presets are flown");

            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(basis, wind, 20.0, curveText);
            bool judged = false;
            double worstCarry = double.NaN, worstRight = double.NaN;
            foreach (string side in new[] { "game", "sim" })
            {
                string[] files = o.Files(side, side == "game" ? DefaultGameFiles : DefaultTechFiles);
                TelemetryLoad load = TelemetryTargets.Load(files, side == "game" ? "game" : "techdisc");
                List<FlightCase> cases = TelemetryTargets.CasesWithOrigin(load, side == "game" ? "game" : "techdisc");
                if (cases.Count == 0) continue;

                // A game row is the game flying itself with the option off, so the model stands for
                // it with the calibration of its mold alone. A TechDisc row is the game flying the
                // tuned disc, and tuned-flight.cfg carries the whole edit - stage 1's calibration is
                // inside it - so that file alone is the tuned flight, exactly as the game reads it:
                // the disc's own section by name, then its mold type, then its class, then the law
                // computed from its mold's fields, then the base. Composing the calibration under it
                // again would correct the disc twice.
                Dictionary<string, int> tierCount = new Dictionary<string, int>();
                Func<FlightCase, AeroTuning> which = c =>
                {
                    if (side == "game") return cal.For(c.Throw.MoldType);
                    TuningTier tier;
                    AeroTuning t = file.For(c.Throw.Disc, c.Throw.MoldType, c.Throw.SpeedRating,
                                           c.Throw.TurnNumber, c.Throw.FadeNumber, c.Throw.MassKg, out tier);
                    string k = tier.ToString();
                    int n; tierCount.TryGetValue(k, out n); tierCount[k] = n + 1;
                    return t;
                };

                Dictionary<string, double> err = MeanAbsOverCase(cases, sim, which);
                double worstC = double.NaN, worstR = double.NaN;
                string worstLabel = "", worstDisc = "";
                Dictionary<string, int> nBy = new Dictionary<string, int>();
                Dictionary<string, double> sumC = new Dictionary<string, double>();
                Dictionary<string, double> sumR = new Dictionary<string, double>();
                foreach (FlightCase c in cases)
                {
                    FlightResult r;
                    try { r = sim(c, which(c)); }
                    catch (Exception) { continue; }
                    double dc = r.CarryM - c.Target.CarryM;
                    double dr = r.RightM - c.Target.RightM;
                    if (double.IsNaN(dc) || double.IsNaN(dr)) continue;
                    if (double.IsNaN(worstC) || Math.Abs(dc) > Math.Abs(worstC))
                    { worstC = dc; worstLabel = c.Throw.Label; worstDisc = c.Throw.MoldType; }
                    if (double.IsNaN(worstR) || Math.Abs(dr) > Math.Abs(worstR)) worstR = dr;
                    string k = c.Throw.MoldType ?? "";
                    int n; nBy.TryGetValue(k, out n); nBy[k] = n + 1;
                    double a; sumC.TryGetValue(k, out a); sumC[k] = a + Math.Abs(dc);
                    double b; sumR.TryGetValue(k, out b); sumR[k] = b + Math.Abs(dr);
                }
                Console.WriteLine(side + ": " + cases.Count + " conditions, flown with "
                                  + (side == "game" ? "the calibration alone"
                                                     : "tuned-flight.cfg alone, as the game reads it"));
                foreach (FlightMetric m in FlightMetrics.All)
                {
                    string name = FlightMetrics.Name(m);
                    double v;
                    if (!err.TryGetValue(name, out v)) continue;
                    Console.WriteLine("  mean |error| " + name + " "
                                      + v.ToString("0.000", CultureInfo.InvariantCulture));
                }
                // The flight part way through: what the disc was leaning and how high it was at
                // five times through it, which is how the plan asks the lie to be reached.
                for (int kind = 0; kind < Residuals.AttitudeSlots; kind += Residuals.AttitudeSamples)
                {
                    int trailKind = kind / Residuals.AttitudeSamples;
                    string name = Residuals.AttitudeName(trailKind);
                    double v;
                    if (!err.TryGetValue(name, out v) || double.IsNaN(v)) continue;
                    Console.WriteLine("  mean |error| " + name + " part way through "
                                      + v.ToString("0.000", CultureInfo.InvariantCulture)
                                      + (trailKind == 2 ? " m" : " deg"));
                }
                List<string> molds = new List<string>(nBy.Keys);
                molds.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string mold in molds)
                    Console.WriteLine("  " + mold + " (" + nBy[mold] + " conditions): mean carry "
                                      + (sumC[mold] / nBy[mold]).ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m, mean right "
                                      + (sumR[mold] / nBy[mold]).ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m, worst carry "
                                      + WorstOfCase(cases, sim, which, mold, true).ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m, worst right "
                                      + WorstOfCase(cases, sim, which, mold, false).ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m");
                if (tierCount.Count > 0)
                {
                    List<string> tiers = new List<string>(tierCount.Keys);
                    tiers.Sort();
                    List<string> said = new List<string>();
                    foreach (string t in tiers) said.Add(t + " " + tierCount[t]);
                    Console.WriteLine("  tiers the discs were looked up in: " + string.Join(", ", said.ToArray()));
                }
                Console.WriteLine("  worst carry " + worstC.ToString("0.00", CultureInfo.InvariantCulture)
                                  + " m (" + worstDisc + " `" + worstLabel + "`), worst right "
                                  + worstR.ToString("0.00", CultureInfo.InvariantCulture) + " m");
                if (side == "sim")
                {
                    // The same rows with the option off - the calibration alone, no tune - which is
                    // the flight the tune is buying, and the model's stand for the untuned game.
                    double offC = WorstOfCase(cases, sim, c => cal.For(c.Throw.MoldType), null, true);
                    double offR = WorstOfCase(cases, sim, c => cal.For(c.Throw.MoldType), null, false);
                    Dictionary<string, double> errOff = MeanAbsOverCase(cases, sim, c => cal.For(c.Throw.MoldType));
                    double meanC; errOff.TryGetValue("carry", out meanC);
                    double meanR; errOff.TryGetValue("right", out meanR);
                    Console.WriteLine("  the same rows with the option off, calibration alone: mean carry "
                                      + meanC.ToString("0.00", CultureInfo.InvariantCulture) + " m, mean right "
                                      + meanR.ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m, worst carry " + offC.ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m, worst right " + offR.ToString("0.00", CultureInfo.InvariantCulture)
                                      + " m");
                    for (int kind = 0; kind < Residuals.AttitudeSlots; kind += Residuals.AttitudeSamples)
                    {
                        int trailKind = kind / Residuals.AttitudeSamples;
                        string unit = trailKind == 2 ? " m" : " deg";
                        string name = Residuals.AttitudeName(trailKind);
                        double offv, onv;
                        if (!errOff.TryGetValue(name, out offv) || double.IsNaN(offv)) continue;
                        err.TryGetValue(name, out onv);
                        Console.WriteLine("  " + name + " part way through: "
                                          + offv.ToString("0.00", CultureInfo.InvariantCulture) + unit
                                          + " with the option off, "
                                          + (double.IsNaN(onv) ? "-" : onv.ToString("0.00", CultureInfo.InvariantCulture))
                                          + unit + " with the tune");
                    }
                }
                bool ok = !double.IsNaN(worstC) && !double.IsNaN(worstR)
                          && Math.Abs(worstC) <= tolerance && Math.Abs(worstR) <= tolerance;
                Console.WriteLine("  every condition within "
                                  + tolerance.ToString("0.0", CultureInfo.InvariantCulture) + " m of carry and "
                                  + tolerance.ToString("0.0", CultureInfo.InvariantCulture) + " m sideways: "
                                  + (ok ? "yes" : "no"));
                if (side == "sim")
                {
                    judged = true;
                    worstCarry = worstC;
                    worstRight = worstR;

                    // The same flights read as the shipped game answers them: the model's landing
                    // with the measured transfer added. This is the row the plan's 5 m is judged
                    // on, because the test is the game's first touch, not the model's plane.
                    if (bias != null && !bias.IsEmpty())
                    {
                        Func<FlightCase, AeroTuning, FlightResult> asGame = Tuner.WithGameTransfer(sim, bias);
                        double gC = double.NaN, gR = double.NaN;
                        string gLabel = "", gDisc = "";
                        Dictionary<string, int> gN = new Dictionary<string, int>();
                        Dictionary<string, double> gSumC = new Dictionary<string, double>();
                        Dictionary<string, double> gSumR = new Dictionary<string, double>();
                        foreach (FlightCase c in cases)
                        {
                            FlightResult r;
                            try { r = asGame(c, which(c)); }
                            catch (Exception) { continue; }
                            double dc = r.CarryM - c.Target.CarryM;
                            double dr = r.RightM - c.Target.RightM;
                            if (double.IsNaN(dc) || double.IsNaN(dr)) continue;
                            if (double.IsNaN(gC) || Math.Abs(dc) > Math.Abs(gC))
                            {
                                gC = dc;
                                gLabel = c.Throw.Label;
                                gDisc = string.IsNullOrEmpty(c.Throw.Disc) ? c.Throw.MoldType
                                       : c.Throw.Disc + ", " + c.Throw.MoldType;
                            }
                            if (double.IsNaN(gR) || Math.Abs(dr) > Math.Abs(gR)) gR = dr;
                            string k = c.Throw.MoldType ?? "";
                            int n; gN.TryGetValue(k, out n); gN[k] = n + 1;
                            double a; gSumC.TryGetValue(k, out a); gSumC[k] = a + Math.Abs(dc);
                            double b; gSumR.TryGetValue(k, out b); gSumR[k] = b + Math.Abs(dr);
                        }
                        Console.WriteLine("  read as the shipped game answers it, the model's landing "
                                          + "plus " + bias + " (" + biasArg + "):");
                        List<string> gmolds = new List<string>(gN.Keys);
                        gmolds.Sort(StringComparer.OrdinalIgnoreCase);
                        foreach (string mold in gmolds)
                            Console.WriteLine("    " + mold + " (" + gN[mold] + " conditions): mean carry "
                                              + (gSumC[mold] / gN[mold]).ToString("0.00", CultureInfo.InvariantCulture)
                                              + " m, mean right "
                                              + (gSumR[mold] / gN[mold]).ToString("0.00", CultureInfo.InvariantCulture)
                                              + " m, worst carry "
                                              + WorstOfCase(cases, asGame, which, mold, true).ToString("0.00", CultureInfo.InvariantCulture)
                                              + " m, worst right "
                                              + WorstOfCase(cases, asGame, which, mold, false).ToString("0.00", CultureInfo.InvariantCulture)
                                              + " m");
                        // Per disc, because plans\tuned-flight-every-disc.md's gate is the worst row of
                        // each disc and not the worst row of the run: five fairway drivers averaging 4 m
                        // can still hold one disc at 18 m.
                        Dictionary<string, int> dN = new Dictionary<string, int>();
                        foreach (FlightCase c in cases)
                        {
                            string k = string.IsNullOrEmpty(c.Throw.Disc) ? (c.Throw.MoldType ?? "") : c.Throw.Disc;
                            int n; dN.TryGetValue(k, out n); dN[k] = n + 1;
                        }
                        List<string> discs = new List<string>(dN.Keys);
                        discs.Sort(StringComparer.OrdinalIgnoreCase);
                        bool allDiscs = true;
                        foreach (string disc in discs)
                        {
                            double dc = WorstOfDisc(cases, asGame, which, disc, true);
                            double dr = WorstOfDisc(cases, asGame, which, disc, false);
                            bool dok = !double.IsNaN(dc) && !double.IsNaN(dr)
                                       && Math.Abs(dc) <= tolerance && Math.Abs(dr) <= tolerance;
                            if (!dok) allDiscs = false;
                            Console.WriteLine("    " + disc + " (" + dN[disc] + " throws): worst carry "
                                              + Fmt(dc) + " m, worst right " + Fmt(dr) + " m  "
                                              + (double.IsNaN(dc) || double.IsNaN(dr) ? "no rows to read"
                                                 : (dok ? "inside " : "over ")
                                                 + tolerance.ToString("0.0", CultureInfo.InvariantCulture) + " m"));
                        }
                        Console.WriteLine("    every disc's worst row inside "
                                          + tolerance.ToString("0.0", CultureInfo.InvariantCulture)
                                          + " m on carry and sideways: " + (allDiscs ? "yes" : "no"));
                        bool gok = !double.IsNaN(gC) && !double.IsNaN(gR)
                                   && Math.Abs(gC) <= tolerance && Math.Abs(gR) <= tolerance;
                        Console.WriteLine("    worst carry "
                                          + gC.ToString("0.00", CultureInfo.InvariantCulture) + " m ("
                                          + gDisc + " `" + gLabel + "`), worst right "
                                          + gR.ToString("0.00", CultureInfo.InvariantCulture) + " m");
                        Console.WriteLine("    the game's first touch within "
                                          + tolerance.ToString("0.0", CultureInfo.InvariantCulture)
                                          + " m of TechDisc's flight on carry and "
                                          + tolerance.ToString("0.0", CultureInfo.InvariantCulture)
                                          + " m sideways on every condition: " + (gok ? "yes" : "no"));
                        worstCarry = gC;
                        worstRight = gR;
                    }
                }
            }
            if (judged && (Math.Abs(worstCarry) > tolerance || Math.Abs(worstRight) > tolerance)) return 1;
            return 0;
        }

        /// <summary>The mean absolute error per metric over conditions, each flown with the tuning
        /// its own mold is given. `Tuner.MeanAbs` takes one tuning for every case, which for a
        /// sectioned file is not what was flown: the mean a reader compares against the worst row
        /// has to be the mean of the same flights the worst row is read from.</summary>
        private static Dictionary<string, double> MeanAbsOverCase(List<FlightCase> cases,
                                                                  Func<FlightCase, AeroTuning, FlightResult> sim,
                                                                  Func<FlightCase, AeroTuning> which)
        {
            Dictionary<string, double> sum = new Dictionary<string, double>();
            Dictionary<string, int> n = new Dictionary<string, int>();
            foreach (FlightCase c in cases)
            {
                FlightResult r;
                try { r = sim(c, which(c)); }
                catch (Exception) { continue; }
                foreach (FlightMetric m in FlightMetrics.All)
                {
                    double want = c.Target.Get(m);
                    double got = r.Get(m);
                    if (double.IsNaN(got) || double.IsNaN(want)) continue;
                    string name = FlightMetrics.Name(m);
                    double a; sum.TryGetValue(name, out a); sum[name] = a + Math.Abs(got - want);
                    int k; n.TryGetValue(name, out k); n[name] = k + 1;
                }
                // And the flight between the release and the lie, at the five times the row states.
                AttitudeTarget trail = c.Target.AttitudeOrNone();
                for (int slot = 0; slot < Residuals.AttitudeSlots; slot += Residuals.AttitudeSamples)
                {
                    int kind = slot / Residuals.AttitudeSamples;
                    for (int j = 0; j < trail.Count; j++)
                    {
                        double roll, nose, height;
                        if (!r.SampleAt(trail.Time(j), out roll, out nose, out height)) continue;
                        double want = kind == 0 ? trail.Roll(j) : kind == 1 ? trail.Nose(j) : trail.Height(j);
                        double got2 = kind == 0 ? roll : kind == 1 ? nose : height;
                        if (double.IsNaN(got2) || double.IsNaN(want)) continue;
                        string name = Residuals.AttitudeName(kind);
                        double a; sum.TryGetValue(name, out a); sum[name] = a + Math.Abs(got2 - want);
                        int k; n.TryGetValue(name, out k); n[name] = k + 1;
                    }
                }
            }
            Dictionary<string, double> outMap = new Dictionary<string, double>();
            foreach (KeyValuePair<string, int> kv in n)
                outMap[kv.Key] = sum[kv.Key] / kv.Value;
            return outMap;
        }

        /// <summary>The largest |error| one mold's rows show, so a report can name the disc that
        /// fails rather than only the average that passes.</summary>
        private static double WorstOfCase(List<FlightCase> cases, Func<FlightCase, AeroTuning, FlightResult> sim,
                                         Func<FlightCase, AeroTuning> which, string mold, bool carry)
        {
            double worst = double.NaN;
            foreach (FlightCase c in cases)
            {
                if (mold != null && (c.Throw.MoldType ?? "") != mold) continue;
                FlightResult r;
                try { r = sim(c, which(c)); }
                catch (Exception) { continue; }
                double d = carry ? r.CarryM - c.Target.CarryM : r.RightM - c.Target.RightM;
                if (double.IsNaN(d)) continue;
                if (double.IsNaN(worst) || Math.Abs(d) > Math.Abs(worst)) worst = d;
            }
            return worst;
        }

        /// <summary>The same question for one disc, by name: the gate is each disc's worst row, so a
        /// run is reported disc by disc rather than as one worst row over the roster.</summary>
        private static double WorstOfDisc(List<FlightCase> cases, Func<FlightCase, AeroTuning, FlightResult> sim,
                                         Func<FlightCase, AeroTuning> which, string disc, bool carry)
        {
            double worst = double.NaN;
            foreach (FlightCase c in cases)
            {
                string k = string.IsNullOrEmpty(c.Throw.Disc) ? (c.Throw.MoldType ?? "") : c.Throw.Disc;
                if (!k.Equals(disc ?? "", StringComparison.OrdinalIgnoreCase)) continue;
                FlightResult r;
                try { r = sim(c, which(c)); }
                catch (Exception) { continue; }
                double d = carry ? r.CarryM - c.Target.CarryM : r.RightM - c.Target.RightM;
                if (double.IsNaN(d)) continue;
                if (double.IsNaN(worst) || Math.Abs(d) > Math.Abs(worst)) worst = d;
            }
            return worst;
        }

        /// <summary>`predict`: what the model flies each target row with a given tuning, at a given
        /// ground depth, written out as rows. The acceptance harness needs this and nothing else does.
        /// It measures where the tuned game landed and wants the model's answer for the same release
        /// at the height that throw's disc actually touched, so that the difference between the two
        /// is the model being a model - a flat plane against this hole's fairway, no bounce, no roll -
        /// rather than two different drop planes. The fit's own `simulated-throws.csv` flies every row
        /// at the plane its target row names, which is the wrong plane for a throw that touched
        /// somewhere else: half a metre of depth is several metres of carry.</summary>
        private static int Predict(List<string> args)
        {
            Opts o = new Opts(args);
            string tuningPath = o.Value("tuning", Path.Combine("analysis", "tuned-physics", "tuned-flight.cfg"));
            TuningFile file = new TuningFile();
            List<string> problems = new List<string>();
            if (File.Exists(tuningPath))
                file = TuningFile.FromCfg(File.ReadAllText(tuningPath), out problems);
            else Console.WriteLine("no tuning file at " + tuningPath + "; the model flies the curves as they are");
            foreach (string p in problems) Console.WriteLine("  " + p);

            string curveFile = o.Value("curves", DefaultCurveFile);
            string curveText = null;
            DiscSpec basis = null;
            if (curveFile != null && File.Exists(curveFile))
            {
                curveText = File.ReadAllText(curveFile);
                List<string> captured = CurveCapture.MoldTypes(curveText);
                if (captured.Count == 0)
                    basis = CurveCapture.Apply(DiscSpec.ForMold("DistanceDriver", 0.175, 0.210), curveText, problems);
            }
            else Console.WriteLine("no curve capture at " + curveFile + "; the code presets are flown");

            TelemetryLoad load = TelemetryTargets.Load(o.Files("sim", DefaultTechFiles), "techdisc");
            List<FlightCase> cases = TelemetryTargets.CasesWithOrigin(load, "techdisc");
            if (cases.Count == 0) { Console.WriteLine("no TechDisc rows to fly"); return 2; }

            Dictionary<string, double> depth = ReadDepths(o.Value("depths", null));
            if (depth.Count > 0)
                foreach (FlightCase c in cases)
                {
                    double above;
                    if (depth.TryGetValue(c.Throw.Label ?? "", out above))
                        c.Target.GroundBelowReleaseM = -above;
                }

            Vec3 wind = o.Wind();
            double maxSec = o.Double("maxsec", 20);
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(basis, wind, maxSec, curveText);

            string outPath = o.Value("out", Path.Combine("analysis", "tuned-physics", "model-predictions.csv"));
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("label,disc,mold,mph,rpm,hyzer_deg,nose_deg,launch_deg,"
                          + "ground_below_release_m,carry,right,apex,air_sec,target_carry,target_right");
            Dictionary<string, double> sumC = new Dictionary<string, double>();
            Dictionary<string, double> sumR = new Dictionary<string, double>();
            Dictionary<string, int> n = new Dictionary<string, int>();
            int flown = 0;
            foreach (FlightCase c in cases)
            {
                FlightResult r;
                // The disc the row names, not merely its class: a file that gives one disc a section
                // of its own is asked what that disc flies, and reading the row by mold type alone
                // would answer with the class table - the same mistake that made a measured game
                // transfer compare a disc's own game flight against its class's model flight.
                TuningTier readTier;
                try
                {
                    r = sim(c, file.For(c.Throw.Disc, c.Throw.MoldType, c.Throw.SpeedRating,
                                        c.Throw.TurnNumber, c.Throw.FadeNumber, c.Throw.MassKg,
                                        out readTier));
                }
                catch (Exception) { continue; }
                if (double.IsNaN(r.CarryM)) continue;
                flown++;
                sb.Append(c.Throw.Label).Append(',').Append(c.Throw.Disc).Append(',').Append(c.Throw.MoldType).Append(',');
                Num(sb, c.Throw.SpeedMph); Num(sb, c.Throw.SpinRpm); Num(sb, c.Throw.HyzerDeg);
                Num(sb, c.Throw.NoseAngleDeg); Num(sb, c.Throw.LaunchElevationDeg);
                Num(sb, c.Target.GroundBelowReleaseM);
                Num(sb, r.CarryM); Num(sb, r.RightM); Num(sb, r.ApexAboveReleaseM); Num(sb, r.EndSec);
                Num(sb, c.Target.CarryM); Num(sb, c.Target.RightM);
                sb.Length--;
                sb.AppendLine();
                string k = c.Throw.MoldType ?? "";
                double a; sumC.TryGetValue(k, out a); sumC[k] = a + (r.CarryM - c.Target.CarryM);
                double b; sumR.TryGetValue(k, out b); sumR[k] = b + (r.RightM - c.Target.RightM);
                int m; n.TryGetValue(k, out m); n[k] = m + 1;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".");
            File.WriteAllText(outPath, sb.ToString());
            Console.WriteLine("predicted " + flown + " of " + cases.Count + " rows with " + tuningPath
                              + (depth.Count > 0 ? ", each read at the depth that throw touched (" + depth.Count + " rows)" : "")
                              + " -> " + outPath);
            List<string> molds = new List<string>(n.Keys);
            molds.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string mold in molds)
                Console.WriteLine("  " + mold + " (" + n[mold] + "): mean carry error "
                                  + (sumC[mold] / n[mold]).ToString("+0.00;-0.00", CultureInfo.InvariantCulture)
                                  + " m, mean sideways error "
                                  + (sumR[mold] / n[mold]).ToString("+0.00;-0.00", CultureInfo.InvariantCulture) + " m");
            return 0;
        }

        /// <summary>`row_id,touch_above_release` rows, written by the acceptance harness from its own
        /// scoring: how far above the release the game's disc met the ground. Negative is below it.</summary>
        private static Dictionary<string, double> ReadDepths(string path)
        {
            Dictionary<string, double> outMap = new Dictionary<string, double>();
            if (path == null || !File.Exists(path)) return outMap;
            string[] lines = File.ReadAllText(path).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < lines.Length; i++)
            {
                string[] p = lines[i].Split(',');
                if (p.Length < 2) continue;
                double v;
                if (double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    outMap[p[0].Trim()] = v;
            }
            return outMap;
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
                // The mold's turn and fade flight numbers. Every other command takes them from the row
                // it flies; a single release names them, because the tuned engine's turn and fade
                // terms are multiplied by them and a throw that leaves them at 0 flies without the
                // mold's own turn and fade - which is a different disc, not the Captain at 70 mph.
                TurnNumber = o.Double("turn", 0),
                FadeNumber = o.Double("fade", 0),
                Label = "single",
            };
            DiscSpec spec = DiscSpec.ForMold(t.MoldType, t.MassKg, t.DiameterM);
            spec.Turn = t.TurnNumber;
            spec.Fade = t.FadeNumber;
            // The curves the shipped game flies with, the same default `eval`, `predict` and `trail`
            // use. Without them this throw is flown on the three tables compiled into
            // `DiscFlightCurves`, which is a different disc: a `--path` written from it is that other
            // disc's path, and a trail compared against a captured throw disagrees by the curve tables
            // rather than by the model.
            string curveFile = o.Value("curves", DefaultCurveFile);
            bool captured = curveFile != null && File.Exists(curveFile);
            if (captured)
                spec = CurveCapture.Apply(spec, File.ReadAllText(curveFile), new List<string>());
            else if (curveFile != null)
                Console.WriteLine("no curve capture at " + curveFile + "; the code presets are flown");

            // The same sectioned read as `trail`: the throw names its mold, so the mold's own
            // section is what it flies, not the last section in the file.
            TuningFile tuningFile = new TuningFile();
            string tuningPath = o.Value("tuning", null);
            List<string> problems;
            if (tuningPath != null && File.Exists(tuningPath))
                tuningFile = TuningFile.FromCfg(File.ReadAllText(tuningPath), out problems);
            else problems = new List<string>();
            foreach (string p in problems) Console.WriteLine("  " + p);
            AeroTuning tuning = tuningPath == null ? AeroTuning.Identity() : tuningFile.For(t.MoldType);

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
            Console.WriteLine("  curves: " + (captured ? curveFile
                              : "the code's own preset tables, no capture at " + curveFile));
            Console.WriteLine("  mold numbers: turn " + Fmt(t.TurnNumber) + ", fade " + Fmt(t.FadeNumber)
                              + (t.TurnNumber == 0 && t.FadeNumber == 0
                                 ? " (nothing: the tuned engine's turn and fade terms are read off these,"
                                   + " so a mold that turns and fades wants --turn and --fade)" : ""));
            Console.WriteLine("  tuning: " + tuning
                              + (tuningPath == null ? " (the game's own values: pass --tuning for the tuned engine)" : ""));
            string pathFile = o.Value("path", null);
            if (pathFile != null && r.Path.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("t_sec,carry_m,right_m,height_m,speed_mps,spin_rpm,aoa_deg,tilt_deg,roll_deg,nose_deg");
                foreach (FlightSample s in r.Path)
                {
                    StringBuilder line = new StringBuilder();
                    Num(line, s.TimeSec); Num(line, s.CarryM); Num(line, s.RightM); Num(line, s.HeightM);
                    Num(line, s.SpeedMps); Num(line, s.SpinRpm); Num(line, s.AoaDeg); Num(line, s.TiltDeg);
                    Num(line, s.RollDeg); Num(line, s.NoseDeg);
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

        /// A number a reader compares against a gate, in metres, or `-` where nothing was measured.
        private static string Num3(double v)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static void Num(StringBuilder sb, double v)
        {
            sb.Append(v.ToString("0.0000", CultureInfo.InvariantCulture)).Append(',');
        }

        /// <summary>`--key value`, `--flag`, `--key=a=b` for paths, and bare positionals.</summary>
        /// <summary>`trail` - read the shipped disc's own motion and say whether the model flies
        /// it the same way. The capture and the comparison live in AttitudeTrails.cs, which the
        /// tests use the same way; this prints what it found, frame by frame, because the point of
        /// a trail is to see where an error starts rather than only where it ends.
        ///
        /// plans	uned-flight-within-5m.md's first step is that the model reproduce the game's
        /// flights before anything is tuned on top of it, and until this capture existed the only
        /// evidence for that was the landing spot - which any wrong rotational law can be fitted
        /// to. Captured with TechDisc.TunedFlight off, since it is the game as installed that the
        /// model has to reproduce.</summary>
        private static int Trail(List<string> args)
        {
            Opts o = new Opts(args);
            string file = o.Value("file", DefaultTrailFile);
            if (!File.Exists(file)) { Console.WriteLine("no trail file at " + file); return 2; }
            string curveFile = o.Value("curves", DefaultCurveFile);
            string curveText = File.Exists(curveFile) ? File.ReadAllText(curveFile) : "";

            // Read as a file with sections, and take each throw's mold out of it. `AeroTuning.FromCfg`
            // knows nothing of sections and hands back whichever section was parsed last, so a
            // sectioned tuned-flight.cfg flew every throw on the last mold's numbers - a Captain on
            // [Midrange] - and `trail` reported from that that the model cannot carry a tuning.
            TuningFile tuningFile = new TuningFile();
            string tuningPath = o.Value("tuning", null);
            List<string> problems;
            if (tuningPath != null && File.Exists(tuningPath))
                tuningFile = TuningFile.FromCfg(File.ReadAllText(tuningPath), out problems);
            else problems = new List<string>();
            foreach (string p in problems) Console.WriteLine("  " + p);
            bool sectioned = tuningFile.Sections.Count > 0;

            Vec3 wind = o.Wind();
            bool every = o.Flag("all");
            double maxSec = o.Double("maxsec", 25);
            double metres = o.Double("tolerance", 5.0);
            double degrees = o.Double("degrees", 5.0);

            List<CapturedThrow> captured = AttitudeTrails.Read(File.ReadAllText(file));
            if (captured.Count == 0) { Console.WriteLine("no throws in " + file); return 2; }
            Console.WriteLine("ATTITUDE TRAILS - " + file + ", " + captured.Count + " throw(s)");
            Console.WriteLine("tuning: " + (tuningPath == null ? "the game's own aerodynamics, untouched"
                                                               : tuningPath)
                              + (sectioned ? ", a section per mold: each throw is flown its own"
                                           : ", one set of numbers for every throw"));
            Console.WriteLine("curves: " + (curveText.Length > 0 ? curveFile : "the mold's preset table"));
            Console.WriteLine();

            double worstCarry = 0, worstRight = 0, worstRoll = 0, worstNose = 0;
            bool all = true;
            foreach (CapturedThrow tr in captured)
            {
                AeroTuning tuning = tuningPath == null ? AeroTuning.Identity() : tuningFile.For(tr.MoldType);
                FlightResult r = AttitudeTrails.Fly(tr, curveText, tuning, wind, maxSec);
                TrailFidelity f = AttitudeTrails.Compare(tr, r, every);
                double[] touch = tr.Samples[tr.TouchIndex];

                Console.WriteLine(tr.Row + ": " + tr.MoldType + ", " + Fmt(tr.SpeedMph) + " mph, "
                                  + Fmt(tr.SpinRpm) + " rpm, hyzer " + Fmt(tr.HyzerDeg)
                                  + ", nose " + Fmt(tr.NoseDeg) + ", launch " + Fmt(tr.ElevDeg)
                                  + ", ground " + Fmt(tr.GroundBelowReleaseM) + " m below the release");
                Console.WriteLine("      flown with " + tuning);
                Console.WriteLine("          model carry " + Fmt(r.CarryM) + " m vs game " + Fmt(touch[1])
                                  + " (" + Signed(f.CarryErrorM) + "), right " + Fmt(r.RightM) + " vs "
                                  + Fmt(touch[2]) + " (" + Signed(f.RightErrorM) + "), air "
                                  + Fmt(r.EndSec) + " s vs " + Fmt(touch[0]) + " s"
                                  + ", apex " + Fmt(r.ApexAboveReleaseM) + " m");

                int step = every ? 1 : 30;
                Console.WriteLine("      t   carry  game   right  game   height  game    roll  game    nose  game   spin  game");
                for (int i = 0; i <= tr.TouchIndex; i += step)
                {
                    double[] s = tr.Samples[i];
                    FlightSample m = AttitudeTrails.NearestSample(r.Path, s[0]);
                    Console.WriteLine("    " + Num(s[0]) + " " + Num(m.CarryM) + " " + Num(s[1])
                                      + "  " + Num(m.RightM) + " " + Num(s[2])
                                      + "  " + Num(m.HeightM) + " " + Num(s[3])
                                      + "  " + Num(m.RollDeg) + " " + Num(s[12])
                                      + "  " + Num(m.NoseDeg) + " " + Num(s[13])
                                      + "  " + Num(m.SpinRpm) + " " + Num(s[11]));
                }
                Console.WriteLine("      worst roll error " + Fmt(f.WorstRollDeg) + " deg, worst nose error "
                                  + Fmt(f.WorstNoseDeg) + " deg over " + f.Frames + " sampled frame(s)");
                Console.WriteLine();

                if (Math.Abs(f.CarryErrorM) > Math.Abs(worstCarry)) worstCarry = f.CarryErrorM;
                if (Math.Abs(f.RightErrorM) > Math.Abs(worstRight)) worstRight = f.RightErrorM;
                worstRoll = Math.Max(worstRoll, f.WorstRollDeg);
                worstNose = Math.Max(worstNose, f.WorstNoseDeg);
                all = all && f.Within(metres, degrees);
            }

            Console.WriteLine("WORST over the captured throws: carry " + Signed(worstCarry)
                              + " m, right " + Signed(worstRight) + " m, roll " + Fmt(worstRoll)
                              + " deg, nose " + Fmt(worstNose) + " deg");
            Console.WriteLine("Within " + metres.ToString("0.0", CultureInfo.InvariantCulture)
                              + " m on the landing and " + degrees.ToString("0.0", CultureInfo.InvariantCulture)
                              + " deg of attitude: " + (all ? "yes" : "no"));
            return all ? 0 : 1;
        }

        /// <summary>`transfer`: the metres between the shipped game's first touch and what the model
        /// flies the same throw with the same numbers, per mold class, written as the file
        /// `fit --game-bias` and `eval --game-bias` read.
        ///
        /// Two files give it: the acceptance round's scored rows (the game's own touch of this hole's
        /// ground, from its telemetry) and `predict --depths` over the same releases (the model's
        /// landing read at each throw's own touch height). Their difference is not a mistake in
        /// either of them - a flat plane at the depth a throw touched at is not the sloped ground the
        /// disc found - and it is a couple of metres, which is the size of the plan's tolerance
        /// (plans\tuned-flight-within-5m.md), so it is measured and carried. It is a measurement at
        /// the tuning that was in force when it was taken.</summary>
        private static int Transfer(List<string> args)
        {
            Opts o = new Opts(args);
            string[] scoreFiles = o.Files("scores", new string[0]);
            if (scoreFiles.Length == 0)
            {
                Console.WriteLine("transfer needs --scores <acceptance-rN-acc-<disc>-rN.csv> ...");
                return 2;
            }
            string predPath = o.Value("predictions",
                                      Path.Combine("analysis", "tuned-physics", "model-predictions.csv"));
            string outPath = o.Value("out", DefaultGameTransferFile);
            if (!File.Exists(predPath))
            {
                Console.WriteLine("no model flights at " + predPath + "; run `predict --depths` over the "
                                  + "same rows first, or point --predictions at the file it wrote");
                return 2;
            }

            Dictionary<string, string> mold = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> disc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, double[]> model = new Dictionary<string, double[]>();
            foreach (Dictionary<string, string> r in ReadCsvRows(predPath))
            {
                string id = LabelOf(Value(r, "label"));
                if (id.Length == 0) continue;
                mold[id] = Value(r, "mold");
                disc[id] = Value(r, "disc");
                double c, rt;
                if (!TryNum(Value(r, "carry"), out c) || !TryNum(Value(r, "right"), out rt)) continue;
                model[id] = new double[] { c, rt };
            }
            if (model.Count == 0)
            {
                Console.WriteLine("no usable flights in " + predPath);
                return 2;
            }

            Dictionary<string, List<double[]>> by =
                new Dictionary<string, List<double[]>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, List<double[]>> byClass =
                new Dictionary<string, List<double[]>>(StringComparer.OrdinalIgnoreCase);
            int thrown = 0, noFlight = 0;
            foreach (string f in scoreFiles)
            {
                if (!File.Exists(f)) { Console.WriteLine("no scored rows at " + f); continue; }
                foreach (Dictionary<string, string> r in ReadCsvRows(f))
                {
                    if (Value(r, "clean") != "1") continue;
                    thrown++;
                    string id = LabelOf(Value(r, "row_id"));
                    double gc, gr;
                    if (!TryNum(Value(r, "game_carry"), out gc) || !TryNum(Value(r, "game_right"), out gr)) continue;
                    double[] m;
                    if (!model.TryGetValue(id, out m)) { noFlight++; continue; }
                    string k = disc.ContainsKey(id) && disc[id].Length > 0 ? disc[id]
                             : (mold.ContainsKey(id) && mold[id].Length > 0 ? mold[id] : "DistanceDriver");
                    List<double[]> list;
                    if (!by.TryGetValue(k, out list)) { list = new List<double[]>(); by[k] = list; }
                    list.Add(new double[] { gc - m[0], gr - m[1] });
                    string ck = mold.ContainsKey(id) && mold[id].Length > 0 ? mold[id] : k;
                    List<double[]> clist;
                    if (!byClass.TryGetValue(ck, out clist)) { clist = new List<double[]>(); byClass[ck] = clist; }
                    clist.Add(new double[] { gc - m[0], gr - m[1] });
                }
            }
            if (by.Count == 0)
            {
                Console.WriteLine("nothing to measure: no clean scored row matched a model flight.");
                return 2;
            }

            GameTransfer transfer = new GameTransfer();
            List<string> molds = new List<string>(by.Keys);
            molds.Sort(StringComparer.OrdinalIgnoreCase);
            Console.WriteLine("GAME TRANSFER - the shipped game's first touch against the model's flight "
                              + "of the same throw, at " + predPath);
            foreach (string moldName in molds)
            {
                List<double[]> v = by[moldName];
                double sumC = 0, sumR = 0, minC = double.NaN, maxC = double.NaN,
                       minR = double.NaN, maxR = double.NaN;
                foreach (double[] d in v)
                {
                    sumC += d[0]; sumR += d[1];
                    if (double.IsNaN(minC) || d[0] < minC) minC = d[0];
                    if (double.IsNaN(maxC) || d[0] > maxC) maxC = d[0];
                    if (double.IsNaN(minR) || d[1] < minR) minR = d[1];
                    if (double.IsNaN(maxR) || d[1] > maxR) maxR = d[1];
                }
                transfer.Set(moldName, sumC / v.Count, sumR / v.Count);
                Console.WriteLine("  " + moldName + " over " + v.Count + " clean throw(s): game is "
                                  + Signed(sumC / v.Count) + " m on carry, " + Signed(sumR / v.Count)
                                  + " m sideways of the model; rows spread " + Signed(minC) + " to " + Signed(maxC)
                                  + " m carry, " + Signed(minR) + " to " + Signed(maxR) + " m sideways");
            }
            // The mold row too, so a file measured disc by disc still answers a caller that asks by
            // mold - a tuning file's class section, or a row that names no disc. It is the mean of
            // that mold's throws, which is what one number per mold means; the rows above it are the
            // same throws resolved to the disc that flew them.
            List<string> classes = new List<string>(byClass.Keys);
            classes.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string cls in classes)
            {
                List<double[]> v = byClass[cls];
                double sumC = 0, sumR = 0;
                foreach (double[] d in v) { sumC += d[0]; sumR += d[1]; }
                transfer.Set(cls, sumC / v.Count, sumR / v.Count);
            }
            GameTransfer.WriteCsv(transfer, outPath);
            Console.WriteLine("wrote " + outPath + " - " + thrown + " clean throw(s) scored, "
                              + noFlight + " without a model flight of their own");
            Console.WriteLine("a row's spread around its mold's mean is the part one number per mold cannot "
                              + "carry; it is reported here so the 5 m question is read honestly.");
            Console.WriteLine("a key naming a disc is that disc's own measurement and a key naming a mold is "
                              + "the mean of that mold's throws; a fit asks the disc first and the mold when "
                              + "the file has no row for the disc.");
            return 0;
        }

        /// <summary>`id,disc,...` rows off disk, keyed by header. Values keep their text so the
        /// caller decides what is a number. The quoting is honoured: the acceptance harness writes
        /// reasons like `clean (brushed 3 foliage, at or under Debug.MaxFoliageHits)`, and splitting
        /// on every comma would move the columns that come after it.</summary>
        private static List<Dictionary<string, string>> ReadCsvRows(string path)
        {
            List<Dictionary<string, string>> rows = new List<Dictionary<string, string>>();
            string[] lines = File.ReadAllText(path, Encoding.UTF8)
                                 .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return rows;
            string[] header = SplitCsvLine(lines[0]);
            for (int i = 0; i < header.Length; i++) header[i] = header[i].Trim();
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.StartsWith("#")) continue;
                string[] p = SplitCsvLine(line);
                Dictionary<string, string> row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int k = 0; k < header.Length; k++)
                    row[header[k]] = k < p.Length ? p[k].Trim() : "";
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>A CSV line into fields, with `"..."` honoured and `""` read as a quote.</summary>
        private static string[] SplitCsvLine(string line)
        {
            List<string> fields = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else quoted = false;
                    }
                    else sb.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { fields.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            fields.Add(sb.ToString());
            if (fields.Count > 0 && fields[0].Length > 0 && fields[0][0] == '\uFEFF')
                fields[0] = fields[0].Substring(1);
            return fields.ToArray();
        }

        private static string Value(Dictionary<string, string> row, string key)
        {
            string v;
            return row.TryGetValue(key, out v) ? v : "";
        }

        private static bool TryNum(string text, out double v)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        /// <summary>The release a row names, without the harness's marks on it: a throw the hole
        /// made the disc hit something again is written `script-CAP-06-retry2`, and it is still
        /// CAP-06's release.</summary>
        private static string LabelOf(string id)
        {
            if (id == null) return "";
            string s = id.Trim();
            if (s.StartsWith("script-")) s = s.Substring("script-".Length);
            int cut = s.IndexOf("-retry", StringComparison.OrdinalIgnoreCase);
            if (cut >= 0) s = s.Substring(0, cut);
            return s;
        }

        private static string Signed(double v) { return (v >= 0 ? "+" : "") + Fmt(v); }

        private static string Num(double v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture).PadLeft(6);
        }

        private static readonly string DefaultTrailFile =
            "analysis/flight-comparison/data/attitude-cap.csv";
        private static readonly string DefaultCurveFile =
            "analysis/tuned-physics/curve-capture.csv";
        private static readonly string DefaultGameTransferFile =
            "analysis/tuned-physics/game-transfer.csv";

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
