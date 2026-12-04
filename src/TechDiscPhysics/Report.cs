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
                AeroTuning game = run.Calibrate != null ? run.Calibrate.Effective : AeroTuning.Identity();
                AeroTuning tuned = TuningFor(run, c);
                Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0);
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
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0);
            foreach (FitStage stage in new[] { run.Calibrate, run.Tune })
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

        public static void WritePaths(string dir, TuningRun run, Vec3 wind)
        {
            Directory.CreateDirectory(dir);
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0);
            foreach (FlightCase c in AllCases(run))
            {
                AeroTuning tuned = run.Combined ?? AeroTuning.Identity();
                FlightResult r = Safe(sim, c, tuned);
                if (r.Path.Count == 0) continue;
                string file = Path.Combine(dir, Sanitize(c.Origin + "-" + c.Throw.Label) + ".csv");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("t_sec,carry_m,right_m,height_m,speed_mps,spin_rpm,aoa_deg,tilt_deg,target_carry,target_right,target_apex,target_air_sec");
                foreach (FlightSample s in r.Path)
                {
                    StringBuilder line = new StringBuilder();
                    Num(line, s.TimeSec); Num(line, s.CarryM); Num(line, s.RightM); Num(line, s.HeightM);
                    Num(line, s.SpeedMps); Num(line, s.SpinRpm); Num(line, s.AoaDeg); Num(line, s.TiltDeg);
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
            if (run.Applied != null)
            {
                sb.AppendLine("`analysis\\tuned-physics\\tuned-flight.cfg`, read when `TechDisc.TunedFlight` is on:");
                sb.AppendLine();
                sb.AppendLine("```");
                sb.Append(run.Applied.ToCfg());
                sb.AppendLine("```");
                sb.AppendLine();
                sb.AppendLine("The model flies the TechDisc rows with the calibration and the tune together, which is");
                sb.AppendLine("how the fit was set up; the game gets only the tune, because the game's curves are the");
                sb.AppendLine("disc's own asset and stage 1 already accounts for the difference between that asset and");
                sb.AppendLine("the code presets the tuner had to start from"
                              + (run.UsedCapturedCurves ? " (this run read the captured curves, so stage 1 has little to correct)" : "") + ".");
            }
            else
                sb.AppendLine("No tune was fitted: no TechDisc flights were given.");
            sb.AppendLine();

            sb.AppendLine("## Per condition, the tuned engine against the flight it was fitted to");
            sb.AppendLine();
            sb.AppendLine("| side | condition | carry m | right m | apex m | air s |");
            sb.AppendLine("|---|---|---|---|---|---|");
            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(run.SpecBasis, wind, 20.0);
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
                sb.AppendLine("With `TechDisc.TunedFlight` on, the game flies a release with the edit on top of its own");
                sb.AppendLine("aerodynamics: `Applied`, with no calibration, because the game needs no correction for");
                sb.AppendLine("being the game. The game-engine rows above are the same releases flown that way, and the");
                sb.AppendLine("model flies them with `Applied ∘ Calibrated` - the column below is that model. It is the");
                sb.AppendLine("step between the option off and the option on, and where it points is the Tech Disc flight");
                sb.AppendLine("the release was asked for.");
                sb.AppendLine();
                sb.AppendLine("| Release | Disc | Mold | MPH | RPM | Hyzer | Nose | Elev | Turn | Fade | Game carry | Tuned carry | Game right | Tuned right | Game air | Tuned air | Game apex | Tuned apex |");
                sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
                double movedCarry = 0, movedRight = 0;
                foreach (FlightCase c in run.GameCases)
                {
                    FlightResult tuned = Safe(sim, c, run.Combined);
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

        /// <summary>The tuning a case is measured with: a game row is read against the
        /// calibration, a TechDisc row against the tune on top of it.</summary>
        public static AeroTuning TuningFor(TuningRun run, FlightCase c)
        {
            if (run.Tune != null && run.Tune.Cases.Contains(c)) return run.Tune.Effective;
            if (run.Calibrate != null) return run.Calibrate.Effective;
            return run.Tune != null ? run.Tune.Effective : AeroTuning.Identity();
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
