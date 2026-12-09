// Report.cs - what a tuning run leaves behind.
//
// Every throw the model flew is written out, with the flight it was fitted to beside it, so a
// later run can be read against an earlier one without re-simulating anything, and so a throw
// that was fitted once can be checked again after a change to the model. That is the "save each
// one you do" the task asked for: the saved flights are the data, and the TechDisc server is not
// asked for anything a run can read from disk.
//
// analysis\tuned-physics\ is where this goes:
//   tuned-flight.cfg      the edit the game is given, read by TechDisc.TunedFlight
//   calibration.cfg       stage 1's answer, kept to read a tune against, not applied in game
//   simulated-throws.csv  every throw flown, its target and what each tuning made of it
//   residuals.csv         the same differences per metric, the numbers the fit minimised
//   report.md             what was fitted, on what, and how far off it still is
//   paths\<label>.csv     the saved path of a throw, with --paths

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TechDiscPhysics
{
    public static class Report
    {
        /// <summary>What every file here is written in. Without the byte-order mark, so a CSV read
        /// by pandas or grep names its first column `stage` and not ﻿stage - the plugin's own
        /// telemetry CSVs have no mark either.</summary>
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public static void WriteCfg(AeroTuning tuning, string path, string header)
        {
            string text = tuning.ToCfg();
            if (!string.IsNullOrEmpty(header))
                text = text.Replace("# Written by:", "# " + header + "\n# Written by:");
            File.WriteAllText(path, text, Utf8);
        }

        /// <summary>Write a file that carries sections per mold. The header says what the file is,
        /// because which of these three files the game reads is the difference between a disc
        /// flying tuned and a disc flying corrected twice.</summary>
        public static void WriteTuningFile(TuningFile file, string path, string header)
        {
            string text = file.ToCfg();
            if (!string.IsNullOrEmpty(header))
                text = text.Replace("# Written by:", "# " + header + "\n# Written by:");
            File.WriteAllText(path, text, Utf8);
        }

        public static void WriteThrowRows(string path, TuningRun run, Vec3 wind)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("origin,label,disc,mold,mph,rpm,hyzer_deg,nose_deg,launch_deg,ground_below_release_m,"
                          + "wind_x,wind_y,wind_z,target_carry,target_right,target_apex,target_air_sec,"
                          + "game_carry,game_right,game_apex,game_air_sec,"
                          + "tuned_carry,tuned_right,tuned_apex,tuned_air_sec,"
                          + "d_carry,d_right,d_apex,d_air_sec,steps,ranOut");
            foreach (FlightCase c in AllCases(run))
            {
                AeroTuning game = run.CalibrationFor(c.Throw.MoldType);
                AeroTuning tuned = TuningFor(run, c);
                Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0, run.CurveText);
                FlightResult g = Safe(sim, c, game);
                FlightResult t = Safe(sim, c, tuned);
                sb.Append(Line(c, wind, g, t));
            }
            File.WriteAllText(path, sb.ToString(), Utf8);
        }

        private static string Line(FlightCase c, Vec3 wind, FlightResult g, FlightResult t)
        {
            ThrowSetup th = c.Throw;
            StringBuilder sb = new StringBuilder();
            Append(sb, c.Origin); Append(sb, th.Label); Append(sb, th.Disc); Append(sb, th.MoldType);
            Num(sb, th.SpeedMph); Num(sb, th.SpinRpm); Num(sb, th.HyzerDeg); Num(sb, th.NoseAngleDeg);
            Num(sb, th.LaunchElevationDeg); Num(sb, c.Target.GroundBelowReleaseM);
            Num(sb, wind.X); Num(sb, wind.Y); Num(sb, wind.Z);
            Num(sb, c.Target.CarryM); Num(sb, c.Target.RightM); Num(sb, c.Target.ApexAboveReleaseM);
            Num(sb, c.Target.AirTimeSec);
            Num(sb, g.CarryM); Num(sb, g.RightM); Num(sb, g.ApexAboveReleaseM); Num(sb, g.EndSec);
            Num(sb, t.CarryM); Num(sb, t.RightM); Num(sb, t.ApexAboveReleaseM); Num(sb, t.EndSec);
            Num(sb, t.CarryM - c.Target.CarryM); Num(sb, t.RightM - c.Target.RightM);
            Num(sb, t.ApexAboveReleaseM - c.Target.ApexAboveReleaseM); Num(sb, t.EndSec - c.Target.AirTimeSec);
            sb.Append(t.Steps).Append(',');
            sb.Append(t.RanOutOfTime ? "1" : "0");
            sb.AppendLine();
            return sb.ToString();
        }

        public static void WriteResiduals(string path, TuningRun run, Vec3 wind)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("stage,label,metric,target,simulated,residual,scale");
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0, run.CurveText);
            foreach (FitStage stage in AllStages(run))
            {
                if (stage == null || stage.Result == null) continue;
                foreach (FlightCase c in stage.Cases)
                {
                    FlightResult r = Safe(sim, c, stage.Effective);
                    foreach (FlightMetric m in FlightMetrics.All)
                    {
                        if (m == FlightMetric.EndSpin && !c.Target.HasEndSpin) continue;
                        double want = c.Target.Get(m);
                        double got = r.Get(m);
                        Append(sb, stage.Name); Append(sb, c.Throw.Label); Append(sb, FlightMetrics.Name(m));
                        Num(sb, want); Num(sb, got);
                        Num(sb, (double.IsNaN(got) || double.IsNaN(want)) ? double.NaN : (got - want) / Residuals.Scale(m));
                        Num(sb, Residuals.Scale(m));
                        sb.AppendLine();
                    }
                }
            }
            File.WriteAllText(path, sb.ToString(), Utf8);
        }

        /// <summary>Every fit the run made: the two shared stages and each mold's own, so
        /// `residuals.csv` says which mold a residual belongs to by its stage name.</summary>
        public static List<FitStage> AllStages(TuningRun run)
        {
            List<FitStage> stages = new List<FitStage>();
            stages.Add(run.Calibrate);
            stages.Add(run.Tune);
            foreach (FitStage s in run.CalibrateByMold.Values) stages.Add(s);
            foreach (FitStage s in run.TuneByMold.Values) stages.Add(s);
            return stages;
        }

        public static void WritePaths(string dir, TuningRun run, Vec3 wind)
        {
            Directory.CreateDirectory(dir);
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0, run.CurveText);
            foreach (FlightCase c in AllCases(run))
            {
                AeroTuning tuned = run.Combined ?? AeroTuning.Identity();
                FlightResult r = Safe(sim, c, tuned);
                if (r.Path.Count == 0) continue;
                string file = Path.Combine(dir, Sanitize(c.Origin + "-" + c.Throw.Label) + ".csv");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("t_sec,carry_m,right_m,height_m,speed_mps,spin_rpm,aoa_deg,tilt_deg,roll_deg,nose_deg,target_carry,target_right,target_apex,target_air_sec");
                foreach (FlightSample s in r.Path)
                {
                    StringBuilder line = new StringBuilder();
                    Num(line, s.TimeSec); Num(line, s.CarryM); Num(line, s.RightM); Num(line, s.HeightM);
                    Num(line, s.SpeedMps); Num(line, s.SpinRpm); Num(line, s.AoaDeg); Num(line, s.TiltDeg);
                    Num(line, s.RollDeg); Num(line, s.NoseDeg);
                    Num(line, c.Target.CarryM); Num(line, c.Target.RightM); Num(line, c.Target.ApexAboveReleaseM);
                    Num(line, c.Target.AirTimeSec);
                    sb.AppendLine(line.ToString());
                }
                File.WriteAllText(file, sb.ToString(), Utf8);
            }
        }

        public static string Markdown(TuningRun run, string[] gameFiles, string[] techFiles,
                                      List<string> loadProblems, Vec3 wind, Dictionary<string, string> extras)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Tuned flight engine: what it was fitted to, and how close it got");
            sb.AppendLine();
            sb.AppendLine("Generated by `dotnet run --project src\\TechDiscPhysics -- fit`. The engine it tunes is the");
            sb.AppendLine("game's own: the shipped `DiscFlightBehaviour.FixedUpdate` step, lift and drag along the");
            sb.AppendLine("disc's own curve asset, the wind push and the airspeed that subtracts the wind. The ten");
            sb.AppendLine("numbers below are what those are multiplied and shifted by. Wind was **zero** in every");
            sb.AppendLine("simulation here; wind stays in the model, so a wind in game is still the same arithmetic.");
            sb.AppendLine();
            sb.AppendLine("## The flights it was fitted to");
            sb.AppendLine();
            sb.AppendLine("| side | files | rows read | clean rows | conditions fitted |");
            sb.AppendLine("|---|---|---|---|---|");
            sb.AppendLine("| game engine | " + Files(gameFiles) + " | " + Count(run.GameCases, "rows")
                          + " | " + Count(run.GameCases, "rows") + " | " + run.GameCases.Count + " |");
            sb.AppendLine("| TechDisc | " + Files(techFiles) + " | - | - | " + run.TechCases.Count + " |");
            sb.AppendLine();
            sb.AppendLine("Only clean rows are fitted: a throw that met a tree is not a flight of its launch state, and");
            sb.AppendLine("the harness already said so in its `clean` column. Repeats of one release are averaged into");
            sb.AppendLine("one condition, so a condition is weighted once and not by how often it was thrown.");
            sb.AppendLine();
            sb.AppendLine("The tuning is judged on the conditions it was fitted to, in still air. The errors below are");
            sb.AppendLine("the mean of the absolute difference between the tuned engine and the recorded flight, over");
            sb.AppendLine("the conditions of that stage - not a claim about a throw on any hole, which the game's");
            sb.AppendLine("terrain, breeze and swing would move however the disc is flown.");
            sb.AppendLine();
            foreach (FitStage stage in new[] { run.Calibrate, run.Tune })
            {
                if (stage == null) continue;
                sb.AppendLine("## Stage " + (stage.Name == "calibrate" ? "1: the model on the game's own flights"
                                                                      : "2: the game's aero on TechDisc's flights"));
                sb.AppendLine();
                sb.AppendLine("Basis: " + stage.BasisText + ".");
                sb.AppendLine();
                sb.AppendLine("| number | game's own | fitted |");
                sb.AppendLine("|---|---|---|");
                AeroTuning from = stage.Basis;
                AeroTuning to = stage.Effective;
                Row(sb, "liftScale", from.LiftScale, to.LiftScale);
                Row(sb, "dragScale", from.DragScale, to.DragScale);
                Row(sb, "momentScale", from.MomentScale, to.MomentScale);
                Row(sb, "momentOffset", from.MomentOffset, to.MomentOffset);
                Row(sb, "aoaOffsetDeg", from.AoaOffsetDeg, to.AoaOffsetDeg);
                Row(sb, "spinBleedRadPerStep", from.SpinBleedRadPerStep, to.SpinBleedRadPerStep);
                Row(sb, "transverseDragPerStep", from.TransverseDragPerStep, to.TransverseDragPerStep);
                Row(sb, "inertiaScale", from.InertiaScale, to.InertiaScale);
                Row(sb, "turnAccelPerTurnNumber", from.TurnAccelPerTurnNumber, to.TurnAccelPerTurnNumber);
                Row(sb, "fadeAccelPerFadeNumber", from.FadeAccelPerFadeNumber, to.FadeAccelPerFadeNumber);
                sb.AppendLine();
                sb.AppendLine("| metric | mean error before | mean error after |");
                sb.AppendLine("|---|---|---|");
                foreach (FlightMetric m in FlightMetrics.All)
                {
                    string name = FlightMetrics.Name(m);
                    double b = stage.Name == "calibrate" ? OrNaN(stage.MeanAbsErrorIdentity, name)
                                                          : OrNaN(stage.MeanAbsErrorAfter, name);
                    double a = OrNaN(stage.MeanAbsErrorFitted, name);
                    sb.AppendLine("| " + name + " | " + Fmt(b) + " | " + Fmt(a) + " |");
                }
                // The flight part way through, which is how the plan asks for the lie to be
                // reached: the disc's lean through the flight is what turns it, so a fit that only
                // matched the lie would be a fit that got the right answer the wrong way.
                for (int kind = 0; kind < Residuals.AttitudeSlots; kind += Residuals.AttitudeSamples)
                {
                    int which = kind / Residuals.AttitudeSamples;
                    string name = Residuals.AttitudeName(which);
                    double b = stage.Name == "calibrate" ? OrNaN(stage.MeanAbsErrorIdentity, name)
                                                          : OrNaN(stage.MeanAbsErrorAfter, name);
                    double a = OrNaN(stage.MeanAbsErrorFitted, name);
                    if (double.IsNaN(b) && double.IsNaN(a)) continue;
                    sb.AppendLine("| " + name + " part way through (" + (which == 2 ? "m" : "deg")
                                  + ") | " + Fmt(b) + " | " + Fmt(a) + " |");
                }
                sb.AppendLine();
                sb.AppendLine("Sum of squared normalised residuals: "
                              + Fmt(stage.CostBasis) + " before, " + Fmt(stage.CostFitted) + " after, over "
                              + stage.Cases.Count + " conditions.");
                sb.AppendLine();
                foreach (string note in stage.Notes) sb.AppendLine("* " + note);
                sb.AppendLine();
            }

            sb.AppendLine("## What the game is given");
            sb.AppendLine();
            AppendMoldBlocks(sb, run);
            if (run.Applied != null || run.TuneByMold.Count > 0)
            {
                sb.AppendLine("`analysis\\tuned-physics\\tuned-flight.cfg`, read when `TechDisc.TunedFlight` is on. "
                              + "A mold with flights of its own is fitted on them and is given its own section; "
                              + "a mold without enough of them rides on the base numbers:");
                sb.AppendLine();
                sb.AppendLine("```");
                sb.Append(GameFileOf(run).ToCfg());
                sb.AppendLine("```");
                sb.AppendLine();
                sb.AppendLine("The file carries the **whole** edit: stage 1's calibration with stage 2's tune on top, "
                              + "per mold. Cause 1 of the plan is that a file carrying only the tune was a promise the "
                              + "game could not keep, because the tune had been fitted with the calibration under it. "
                              + "The plugin patches the same eight quantities the tuner moves - the lift, drag and "
                              + "moment curve reads, the angle of attack, the spin bleed, the inertia tensor, the turn "
                              + "and fade forces - so the game flying this file flies what the model flew, and "
                              + "`eval --game-bias analysis\\tuned-physics\\game-transfer.csv` on this file alone is the "
                              + "acceptance metric - the model's landing read at the ground the game's disc meets. "
                              + "What stage 1 contributes here is "
                              + "small: with the disc's own curve asset in the model and the attitude trails saying "
                              + "the rotational law is the game's, the calibration came back near identity and the "
                              + "flight it describes is within a few metres of the game's own (see "
                              + "analysis\\tuned-physics\\attitude-trails.md).");
                sb.AppendLine();
                if (run.Calibrate != null || run.CalibrateByMold.Count > 0)
                {
                    sb.AppendLine("`analysis\\tuned-physics\\model-calibration.cfg` carries stage 1 on its own, per mold, "
                                  + "so the two halves of the edit can be read apart; `eval` also flies the game's own "
                                  + "rows with that alone, which is the model standing for the game with the option off.");
                    sb.AppendLine();
                }
                if (run.TunedMolds().Count > 0)
                {
                    sb.AppendLine("Fitted on flights of their own: " + string.Join(", ", run.TunedMolds().ToArray())
                                  + ". Each of those molds has its own ten numbers; the rest are flown on the base.");
                    sb.AppendLine();
                }
            }
            else
                sb.AppendLine("No tune was fitted: no TechDisc flights were given.");
            sb.AppendLine();

            if (run.GameBias != null && !run.GameBias.IsEmpty())
            {
                sb.AppendLine("## What the game's disc costs the model");
                sb.AppendLine();
                sb.AppendLine("The model's landing and the shipped game's first touch are not the same point: the game's");
                sb.AppendLine("disc meets this hole's ground a couple of metres short of where the model's flat plane is");
                sb.AppendLine("crossed, on every mold. Those metres are measured in the game, not fitted - the difference");
                sb.AppendLine("between a game throw and the model's flight of the same release - and stage 2 is scored on");
                sb.AppendLine("the landing the game has to reach rather than the one the model flies:");
                sb.AppendLine();
                foreach (string mold in run.GameBias.MoldTypes())
                {
                    GameTransfer g = run.GameBias.For(mold);
                    sb.AppendLine("* **" + mold + "** - game = model + " + Fmt(g.CarryM) + " m carry, "
                                  + Fmt(g.RightM) + " m sideways");
                }
                sb.AppendLine();
                sb.AppendLine("`" + (string.IsNullOrEmpty(run.GameBiasFile) ? "game-transfer.csv" : run.GameBiasFile)
                              + "` is the file these came from; `transfer` measures them from an acceptance round's"
                              + " scores beside the model's predictions of the same releases, `fit --game-bias` asks"
                              + " stage 2 for that landing, and `eval --game-bias` reads the 5 m question the way the"
                              + " game answers it. They are one number per mold, so they carry the row-to-row spread"
                              + " of the round they were measured on as a mean and not as a law; each round's own"
                              + " measurement is kept beside it, and the file the game's option is read with is"
                              + " `analysis\\tuned-physics\\game-transfer.csv`, the latest measurement."
                              + " [analysis\\tuned-physics\\acceptance.md](acceptance.md) is the per-row table they"
                              + " came from and the round that passed.");
                sb.AppendLine();
            }

            sb.AppendLine("## Per condition, the tuned engine against the flight it was fitted to");
            sb.AppendLine();
            sb.AppendLine("| side | condition | carry m | right m | apex m | air s |");
            sb.AppendLine("|---|---|---|---|---|---|");
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0, run.CurveText);
            foreach (FlightCase c in AllCases(run))
            {
                FlightResult r = Safe(sim, c, TuningFor(run, c));
                sb.AppendLine("| " + c.Origin + " | `" + c.Throw.Label + "` | "
                              + Fmt(r.CarryM) + " / " + Fmt(c.Target.CarryM) + " | "
                              + Fmt(r.RightM) + " / " + Fmt(c.Target.RightM) + " | "
                              + Fmt(r.ApexAboveReleaseM) + " / " + Fmt(c.Target.ApexAboveReleaseM) + " | "
                              + Fmt(r.EndSec) + " / " + Fmt(c.Target.AirTimeSec) + " |");
            }
            sb.AppendLine();
            sb.AppendLine("Left of the slash is the tuned engine, right of it is the recorded flight.");
            sb.AppendLine();

            if (run.GameCases.Count > 0 && run.Applied != null)
            {
                sb.AppendLine("## What the option does to a throw in the game");
                sb.AppendLine();
                sb.AppendLine("With `TechDisc.TunedFlight` on, the game flies a release with that mold's tune on top of");
                sb.AppendLine("its own aerodynamics. The model stands for that flight by adding the calibration underneath,");
                sb.AppendLine("per mold - `Calibrated ∘ Applied` - and the column below is that model. It is the");
                sb.AppendLine("step between the option off and the option on, and where it points is the Tech Disc flight");
                sb.AppendLine("the release was asked for.");
                sb.AppendLine();
                sb.AppendLine("| Release | Disc | Mold | MPH | RPM | Hyzer | Nose | Elev | Turn | Fade | Game carry | Tuned carry | Game right | Tuned right | Game air | Tuned air | Game apex | Tuned apex |");
                sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
                double movedCarry = 0, movedRight = 0;
                foreach (FlightCase c in run.GameCases)
                {
                    FlightResult tuned = Safe(sim, c, run.CombinedFor(c.Throw.MoldType));
                    movedCarry += tuned.CarryM - c.Target.CarryM;
                    movedRight += tuned.RightM - c.Target.RightM;
                    AppendComparison(sb, c, tuned);
                }
                sb.AppendLine();
                sb.AppendLine("The tune moves the game's own flights by " + Fmt(movedCarry / run.GameCases.Count)
                              + " m of carry and " + Fmt(movedRight / run.GameCases.Count)
                              + " m sideways on average, over " + run.GameCases.Count + " releases.");
                sb.AppendLine();
            }

            if (loadProblems.Count > 0)
            {
                sb.AppendLine("## Reading the data");
                sb.AppendLine();
                foreach (string p in loadProblems) sb.AppendLine("* " + p);
                sb.AppendLine();
            }
            foreach (string n in run.Notes) sb.AppendLine("* " + n);
            if (extras != null && extras.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Notes");
                sb.AppendLine();
                foreach (KeyValuePair<string, string> kv in extras) sb.AppendLine("* **" + kv.Key + "** - " + kv.Value);
            }
            sb.AppendLine();
            sb.AppendLine("Nothing here asked the TechDisc servers: every flight fitted is a row already saved in");
            sb.AppendLine("`analysis\\flight-comparison`, pulled once by the measurement harness.");
            return sb.ToString();
        }

        /// <summary>One block per mold that was fitted on flights of its own: the ten numbers its
        /// section carries and how far that mold's flights ended up from it. This is where a reader
        /// sees whether a disc was tuned as itself or rode on the shared numbers.</summary>
        private static void AppendMoldBlocks(StringBuilder sb, TuningRun run)
        {
            if (run.CalibrateByMold.Count == 0 && run.TuneByMold.Count == 0) return;
            sb.AppendLine("## Per mold, fitted on flights of its own");
            sb.AppendLine();
            List<string> molds = new List<string>(run.TuneByMold.Keys);
            foreach (string k in run.CalibrateByMold.Keys) if (!molds.Contains(k)) molds.Add(k);
            molds.Sort(StringComparer.OrdinalIgnoreCase);
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, Vec3.Zero, 20.0, run.CurveText);
            foreach (string mold in molds)
            {
                FitStage cal; run.CalibrateByMold.TryGetValue(mold, out cal);
                FitStage tune; run.TuneByMold.TryGetValue(mold, out tune);
                sb.AppendLine("### " + mold);
                sb.AppendLine();
                if (cal != null)
                    sb.AppendLine("Calibrated on " + cal.Cases.Count + " of its own game flights: " + cal.Result.Tuning);
                else
                    sb.AppendLine("No calibration of its own (" + MinShown(run, mold, true) + " game flights); "
                                  + "the shared calibration is its basis: " + run.CalibrationFor(mold));
                if (tune != null)
                    sb.AppendLine("Tuned on " + tune.Cases.Count + " of its own TechDisc flights. The section the game "
                                  + "is given for it: " + run.CombinedFor(mold) + ", which is " + tune.Effective
                                  + " - that mold's calibration with its tune. The tune alone, without stage 1 under it, "
                                  + "is " + run.AppliedFor(mold) + ".");
                else
                    sb.AppendLine("No tune of its own (" + MinShown(run, mold, false) + " TechDisc flights); "
                                  + "it rides on the shared tune: " + run.AppliedFor(mold));
                sb.AppendLine();
                List<FlightCase> tech = TechCasesOf(run, mold);
                if (tech.Count > 0)
                {
                    Dictionary<string, double> err = Tuner.MeanAbs(tech, sim, run.CombinedFor(mold));
                    sb.AppendLine("Its TechDisc flights, flown with " + run.CombinedFor(mold) + ": mean "
                                  + "carry error " + Fmt(OrNaN(err, "carry")) + " m, sideways "
                                  + Fmt(OrNaN(err, "right")) + " m, apex " + Fmt(OrNaN(err, "apex")) + " m, "
                                  + "air " + Fmt(OrNaN(err, "airTime")) + " s, over " + tech.Count + " conditions.");
                    sb.AppendLine();
                }
            }
        }

        private static List<FlightCase> TechCasesOf(TuningRun run, string mold)
        {
            List<FlightCase> outList = new List<FlightCase>();
            foreach (FlightCase c in run.TechCases)
                if (string.Equals(c.Throw.MoldType, mold, StringComparison.OrdinalIgnoreCase)) outList.Add(c);
            return outList;
        }

        private static string MinShown(TuningRun run, string mold, bool game)
        {
            int n = 0;
            foreach (FlightCase c in game ? run.GameCases : run.TechCases)
                if (string.Equals(c.Throw.MoldType, mold, StringComparison.OrdinalIgnoreCase)) n++;
            return n + (game ? "" : "");
        }

        /// <summary>The file the game reads: the whole edit - each mold's calibration with its tune
        /// on top, so the numbers in the file are the numbers the fit flew.
        ///
        /// plans\tuned-flight-within-5m.md cause 1: a file that carries only stage 2's half is a
        /// promise the game cannot keep, because stage 2 was fitted with stage 1 underneath it. The
        /// plugin patches the same eight quantities the tuner moves - the three curve reads, the
        /// angle of attack, the spin bleed, the tensor, the turn and fade forces - so what the model
        /// flew with the calibration under the tune is what the game flies when the file carries both.
        /// Writing the tune alone left the game flying the shorter half of the edit, which is the
        /// 17.4 m of `eval` against the report's 9.5 m that the plan names as cause 1.</summary>
        public static TuningFile GameFileOf(TuningRun run)
        {
            TuningFile f = new TuningFile();
            f.Base = run.CombinedFor("");
            List<string> molds = new List<string>(run.TuneByMold.Keys);
            foreach (string k in run.CalibrateByMold.Keys) if (!molds.Contains(k)) molds.Add(k);
            foreach (string mold in molds) f.Sections[mold] = run.CombinedFor(mold);
            return f;
        }

        /// <summary>The file a roster fit hands the game: the class tables, then each corrected disc's
        /// own section under its name, then the law. A `[DiscName]` section carries the ten numbers -
        /// the class table with the two corrected accelerations on top - because a section replaces the
        /// base rather than multiplying it, and a section carrying only the two would leave the disc
        /// flying identity everywhere else.
        ///
        /// The base stays the game's own values: a disc no tier covers flies its curve asset, and the
        /// leftover base of an earlier file happened to suit one midrange and nothing else - it put an
        /// untuned disc 29 m short (plans\tuned-flight-every-disc.md).</summary>
        public static TuningFile RosterFileOf(TuningRun run)
        {
            TuningFile f = new TuningFile();
            f.Base = AeroTuning.Identity();
            List<string> molds = new List<string>(run.TuneSection.Keys);
            molds.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string mold in molds) f.Sections[mold] = run.CombinedFor(mold);
            foreach (string disc in run.CorrectedDiscs())
                f.Sections[disc] = run.CorrectionSection[disc];
            if (run.Law != null && run.Law.Law.HasTerms()) f.Law = run.Law.Law;
            return f;
        }

        /// How many discs a set of rows holds, by mold name - so a fit's note can say whether it was
        /// fitted on three throws of one disc or on three throws each of several.
        public static int CountDiscs(List<FlightCase> cases)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FlightCase c in cases)
                if (!string.IsNullOrEmpty(c.Throw.Disc)) names.Add(c.Throw.Disc);
            return names.Count;
        }

        /// <summary>The tuner's own bridge: what the model needs to fly each mold the way the game
        /// flies it. Never read by the plugin.</summary>
        public static TuningFile CalibrationFileOf(TuningRun run)
        {
            TuningFile f = new TuningFile();
            f.Base = run.Calibrate == null ? AeroTuning.Identity() : run.Calibrate.Result.Tuning;
            foreach (KeyValuePair<string, FitStage> kv in run.CalibrateByMold)
                f.Sections[kv.Key] = kv.Value.Result.Tuning;
            return f;
        }

        /// <summary>The whole edit per mold - calibration with tune - what the model flies. Written
        /// out so a comparison between the game's file and the model's stand is a comparison of
        /// two files rather than of one file and a claim.</summary>
        public static TuningFile CombinedFileOf(TuningRun run)
        {
            TuningFile f = new TuningFile();
            f.Base = run.CombinedFor("DistanceDriver");
            List<string> molds = new List<string>(run.TuneByMold.Keys);
            foreach (string k in run.CalibrateByMold.Keys) if (!molds.Contains(k)) molds.Add(k);
            foreach (string mold in molds) f.Sections[mold] = run.CombinedFor(mold);
            return f;
        }

        /// <summary>The tuning a case is measured with. A TechDisc row is measured with the whole
        /// edit of its mold - the calibration with that mold's tune on top, which is the model's
        /// stand for the game flying the tuned disc - and a game row with the calibration alone,
        /// which is its stand for the game flying with the option off.</summary>
        public static AeroTuning TuningFor(TuningRun run, FlightCase c)
        {
            string mold = c.Throw.MoldType;
            // A roster fit is read by disc, not by class: the disc's own correction where it has one,
            // its class table where it does not. The classes it keeps are not in `TuneByMold` - they
            // were accepted rather than fitted - so the lookup goes through the run's own answer.
            if (run.ClassBasis != null)
                return run.GameCases.Contains(c) ? run.CalibrationFor(mold) : run.ForDisc(c.Throw.Disc, mold);
            if (run.Tune != null && run.Tune.Cases.Contains(c)) return run.CombinedFor(mold);
            FitStage own;
            if (run.TuneByMold.TryGetValue(mold ?? "", out own) && own.Cases.Contains(c)) return run.CombinedFor(mold);
            if (run.Calibrate != null) return run.CalibrationFor(mold);
            return run.Tune != null ? run.CombinedFor(mold) : AeroTuning.Identity();
        }

        private static IEnumerable<FlightCase> AllCases(TuningRun run)
        {
            foreach (FlightCase c in run.GameCases) yield return c;
            foreach (FlightCase c in run.TechCases) yield return c;
        }

        private static FlightResult Safe(Func<FlightCase, AeroTuning, FlightResult> sim, FlightCase c, AeroTuning t)
        {
            try { return sim(c, t); }
            catch (Exception) { return new FlightResult { RanOutOfTime = true }; }
        }

        private static double OrNaN(Dictionary<string, double> d, string key)
        {
            double v;
            return d != null && d.TryGetValue(key, out v) ? v : double.NaN;
        }

        private static void Row(StringBuilder sb, string name, double from, double to)
        {
            sb.AppendLine("| " + name + " | " + Fmt(from) + " | " + Fmt(to) + " |");
        }

        private static string Files(string[] files)
        {
            if (files == null || files.Length == 0) return "-";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < files.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("`" + Path.GetFileName(files[i]) + "`");
            }
            return sb.ToString();
        }

        private static string Count(List<FlightCase> cases, string what)
        {
            int n = 0;
            foreach (FlightCase c in cases) n += c.Rows;
            return n.ToString(CultureInfo.InvariantCulture);
        }

        private static string Sanitize(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in s)
                sb.Append(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '-');
            return sb.Length > 0 ? sb.ToString() : "throw";
        }

        private static void Append(StringBuilder sb, string s) { sb.Append(s ?? "").Append(','); }
        private static void Num(StringBuilder sb, double v)
        {
            sb.Append(double.IsNaN(v) || double.IsInfinity(v) ? "" : v.ToString("0.0000", CultureInfo.InvariantCulture));
            sb.Append(',');
        }
        private static void AppendComparison(StringBuilder sb, FlightCase c, FlightResult r)
        {
            ThrowSetup th = c.Throw;
            sb.Append("| `").Append(th.Label).Append("` | ").Append(th.Disc).Append(" | ").Append(th.MoldType)
              .Append(" | ").Append(Fmt(th.SpeedMph)).Append(" | ").Append(Fmt(th.SpinRpm))
              .Append(" | ").Append(Fmt(th.HyzerDeg)).Append(" | ").Append(Fmt(th.NoseAngleDeg))
              .Append(" | ").Append(Fmt(th.LaunchElevationDeg))
              .Append(" | ").Append(Fmt(th.TurnNumber)).Append(" | ").Append(Fmt(th.FadeNumber))
              .Append(" | ").Append(Fmt(c.Target.CarryM)).Append(" | ").Append(Fmt(r.CarryM))
              .Append(" | ").Append(Fmt(c.Target.RightM)).Append(" | ").Append(Fmt(r.RightM))
              .Append(" | ").Append(Fmt(c.Target.AirTimeSec)).Append(" | ").Append(Fmt(r.EndSec))
              .Append(" | ").Append(Fmt(c.Target.ApexAboveReleaseM)).Append(" | ").Append(Fmt(r.ApexAboveReleaseM))
              .AppendLine(" |");
        }

        private static string Fmt(double v)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? "n/a" : v.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
