// DataTests.cs - the tuning against the repo's own saved flights.
//
// Nothing here talks to the TechDisc servers. The flights are the rows the measurement harness
// already wrote into analysis\flight-comparison\data: the game's own flights in its touch_*
// columns, TechDisc's flights in the sim_* columns of the mode=sim rows. The tuning those rows
// produced is in analysis\tuned-physics, and these tests hold it to what it was fitted for:
// closer to TechDisc's flights than the game's own aerodynamics, without losing the game.

using System;
using System.Collections.Generic;
using System.IO;
using TechDiscPhysics;
using Xunit;

namespace TechDiscPhysics.Tests
{
    public class TelemetryParsingTests
    {
        private static readonly string[] Columns =
        {
            "tag", "seq", "row_id", "mode", "flight", "disc", "mold_type", "mold_speed", "mold_glide", "mold_turn",
            "mold_fade", "mold_mass_kg", "mold_dia_m", "mph", "rpm", "hyzer_deg", "nose_deg", "elev_deg",
            "forehand", "lefty", "touch_carry", "touch_right", "touch_above_release", "touch_time",
            "touch_rpm", "apex_above_release", "sim_carry", "sim_right", "sim_apex", "sim_end_sec",
            "sim_end_below", "clean", "discard_reason",
        };

        /// <summary>A telemetry row built from the columns it needs, every other column left
        /// empty. Writing them in the header's order is the only way the clean flag lands in the
        /// column the reader looks at.</summary>
        private static string Row(string rowId, string mode, Dictionary<string, string> values)
        {
            // The defaults first, then the caller's values over them: a row that says mph 0 must
            // read mph 0, which is the whole point of the throw-with-no-speed test below.
            Dictionary<string, string> all = new Dictionary<string, string>();
            all["tag"] = "t";
            all["seq"] = "1";
            all["row_id"] = rowId;
            all["mode"] = mode;
            all["disc"] = "Captain";
            all["mold_type"] = "DistanceDriver";
            all["mold_speed"] = "13";
            all["mold_glide"] = "5";
            all["mold_turn"] = "-2";
            all["mold_fade"] = "2";
            all["mold_mass_kg"] = "0.175";
            all["mold_dia_m"] = "0.210";
            all["mph"] = "55";
            all["rpm"] = "1118";
            all["hyzer_deg"] = "0";
            all["nose_deg"] = "0";
            all["elev_deg"] = "8";
            all["forehand"] = "0";
            all["lefty"] = "0";
            foreach (KeyValuePair<string, string> kv in values) all[kv.Key] = kv.Value;
            string[] cells = new string[Columns.Length];
            for (int i = 0; i < Columns.Length; i++)
            {
                string v;
                cells[i] = all.TryGetValue(Columns[i], out v) ? v : "";
                // Quoted the way the recorder quotes it: a flight note is a sentence with commas.
                if (cells[i].IndexOf(',') >= 0)
                    cells[i] = "\"" + cells[i].Replace("\"", "\"\"") + "\"";
            }
            return string.Join(",", cells);
        }

        private static Dictionary<string, string> V(params string[] pairs)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            for (int i = 0; i < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return d;
        }

        private static string TempCsv(string name, string[] rows)
        {
            string path = Path.Combine(Path.GetTempPath(), "techdisc-test-" + name + ".csv");
            List<string> lines = new List<string>();
            lines.Add(string.Join(",", Columns));
            lines.AddRange(rows);
            File.WriteAllText(path, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine,
                              System.Text.Encoding.UTF8);
            return path;
        }

        [Fact]
        public void AGameRowIsATargetFromItsOwnFirstTouch()
        {
            string f = TempCsv("game", new[] { Row("A-r1", "game", V("touch_carry", "88.2", "touch_right", "-16.7",
                                                                  "touch_above_release", "-1.3", "touch_time", "5.98",
                                                                  "touch_rpm", "1010", "apex_above_release", "5.6", "clean", "1")) });
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            Assert.Empty(load.Problems);
            FlightCase c = Assert.Single(load.Cases);
            Assert.Equal(88.2, c.Target.CarryM, 6);
            Assert.Equal(-16.7, c.Target.RightM, 6);
            Assert.Equal(5.98, c.Target.AirTimeSec, 6);
            // The row's touch_above_release is how far above its release the ground was; the model
            // wants the ground as a positive distance below the release.
            Assert.Equal(1.3, c.Target.GroundBelowReleaseM, 6);
            Assert.Equal(5.6, c.Target.ApexAboveReleaseM, 6);
            Assert.True(c.Target.HasEndSpin);
            Assert.Equal(1010, c.Target.EndSpinRpm, 6);
            Assert.Equal("A-r1", c.Throw.Label);
            Assert.Equal(-2, c.Throw.TurnNumber, 6);
            Assert.Equal(2, c.Throw.FadeNumber, 6);
        }

        [Fact]
        public void AGamesRowThatMetATreeIsNotAFlightOfItsLaunchState()
        {
            string f = TempCsv("dirty", new[] { Row("A-r2", "game", V("touch_carry", "40", "touch_right", "-2",
                                                                   "touch_above_release", "-1", "touch_time", "3", "clean", "0",
                                                                   "discard_reason", "hit TerrainTrees")) });
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            Assert.Equal(1, load.RowsRead);
            Assert.Equal(1, load.RowsNotClean);
            Assert.Empty(load.Cases);
        }

        [Fact]
        public void ATechDiscPathRowIsTargetedEvenWhenTheGameReplayMetSomething()
        {
            // The server's flight is the target and the game's replay of it is not: a tree in the
            // replay says nothing about what the server computed for the same release.
            string f = TempCsv("sim", new[] { Row("B-r1", "sim", V("sim_carry", "120.6", "sim_right", "31.9",
                                                                "sim_apex", "5.7", "sim_end_sec", "8.83", "sim_end_below", "-5",
                                                                "touch_carry", "55", "clean", "0",
                                                                "discard_reason", "hit TerrainTrees:HardCollider")) });
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            FlightCase c = Assert.Single(load.Cases);
            Assert.Equal(120.6, c.Target.CarryM, 6);
            Assert.Equal(31.9, c.Target.RightM, 6);
            Assert.Equal(8.83, c.Target.AirTimeSec, 6);
            Assert.Equal(5.0, c.Target.GroundBelowReleaseM, 6);
            Assert.Equal(1, load.RowsReplayHit);
            Assert.False(c.Target.HasEndSpin);   // the server's answer carries no end spin
        }

        [Fact]
        public void RepeatsOfOneReleaseAreAveragedIntoOneCondition()
        {
            string f = TempCsv("repeat", new[]
            {
                Row("C-r1", "game", V("touch_carry", "80", "touch_right", "-10", "touch_above_release", "-1",
                                      "touch_time", "5", "clean", "1")),
                Row("C-r1", "game", V("touch_carry", "90", "touch_right", "-12", "touch_above_release", "-1",
                                      "touch_time", "6", "clean", "1")),
            });
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            FlightCase c = Assert.Single(load.Cases);
            Assert.Equal(2, c.Rows);
            Assert.Equal(85.0, c.Target.CarryM, 6);
            Assert.Equal(-11.0, c.Target.RightM, 6);
        }

        [Fact]
        public void ADifferentReleaseIsItsOwnCondition()
        {
            string f = TempCsv("two", new[]
            {
                Row("D-r1", "game", V("touch_carry", "80", "touch_right", "-10", "touch_above_release", "-1",
                                      "touch_time", "5", "clean", "1")),
                Row("D-r2", "game", V("touch_carry", "80", "touch_right", "-10", "touch_above_release", "-1",
                                      "touch_time", "5", "clean", "1")),
            });
            // Same release, different row ids: one condition, because it is the same throw.
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            Assert.Single(load.Cases);
        }

        [Fact]
        public void ARowCarryingAnotherThrowsPathIsReadAsItsOwnGameFlight()
        {
            // The recorder keeps the last path it was asked for in its columns, so the throw the
            // harness made with its own controls right after a scripted one arrives with that
            // script's sim_* numbers and its own touch_* numbers. Reading the sim_* columns here
            // would fit the engine to a flight some other disc flew.
            string f = TempCsv("foreign", new[] { Row("", "", V("flight", "game physics (the flight was asked for throw script-E-r1, not for this disc)",
                                                            "sim_carry", "120.6", "sim_right", "31.9",
                                                            "sim_apex", "5.7", "sim_end_sec", "8.83", "sim_end_below", "-5",
                                                            "touch_carry", "83.2", "touch_right", "-9.6",
                                                            "touch_above_release", "-1.0", "touch_time", "4.97",
                                                            "touch_rpm", "1021", "apex_above_release", "2.5", "clean", "1")) });
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            FlightCase c = Assert.Single(load.Cases);
            Assert.Equal(83.2, c.Target.CarryM, 6);
            Assert.Equal(-9.6, c.Target.RightM, 6);
            Assert.Equal(1, load.RowsForeignPath);
            Assert.Equal(0, load.RowsReplayHit);
            Assert.Equal("game", c.Origin);
        }

        [Fact]
        public void TheRowsOfOneFileAreSplitByWhatTheyStateNotByTheFile()
        {
            string f = TempCsv("split", new[]
            {
                Row("E-r1", "sim", V("flight", "simulated path (throw script-E-r1, 370 samples, 8.83 s)",
                                     "sim_carry", "120.6", "sim_right", "31.9", "sim_apex", "5.7",
                                     "sim_end_sec", "8.83", "sim_end_below", "-5", "clean", "1")),
                Row("E-r2", "game", V("flight", "game physics", "touch_carry", "83.2", "touch_right", "-9.6",
                                      "touch_above_release", "-1", "touch_time", "4.97", "clean", "1")),
                Row("", "", V("flight", "game physics (the flight was asked for throw script-E-r1, not for this disc)",
                             "mph", "40", "sim_carry", "120.6", "sim_end_sec", "8.83",
                             "touch_carry", "44", "touch_right", "-6", "touch_above_release", "-1",
                             "touch_time", "3.3", "clean", "1")),
            });
            TelemetryLoad load = TelemetryTargets.Load(new[] { f }, "test");
            Assert.Equal(2, TelemetryTargets.CasesWithOrigin(load, "game").Count);
            FlightCase tech = Assert.Single(TelemetryTargets.CasesWithOrigin(load, "techdisc"));
            Assert.Equal(120.6, tech.Target.CarryM, 6);
            Assert.Equal(1, load.RowsForeignPath);
        }

        [Fact]
        public void AFileThatIsNotTelemetryIsSaidRatherThanGuessedAt()
        {
            string path = Path.Combine(Path.GetTempPath(), "techdisc-test-notcsv.csv");
            File.WriteAllText(path, "hello,world\n1,2\n");
            TelemetryLoad load = TelemetryTargets.Load(new[] { path }, "test");
            Assert.NotEmpty(load.Problems);
            Assert.Contains("mph", string.Join(" ", load.Problems.ToArray()));
        }

        [Fact]
        public void AMissingFileIsSaid()
        {
            TelemetryLoad load = TelemetryTargets.Load(
                new[] { Path.Combine(Path.GetTempPath(), "techdisc-test-absent.csv") }, "test");
            Assert.NotEmpty(load.Problems);
            Assert.Contains("no such file", string.Join(" ", load.Problems.ToArray()));
        }

        [Fact]
        public void AThrowWithNoSpeedOrNoSpinIsNotAThrow()
        {
            string path = Path.Combine(Path.GetTempPath(), "techdisc-test-zero.csv");
            File.WriteAllText(path, string.Join(",", Columns) + "\n" +
                               Row("E-r1", "game", V("mph", "0", "touch_carry", "80", "touch_right", "-10",
                                                     "touch_above_release", "-1", "touch_time", "5", "clean", "1")));
            TelemetryLoad load = TelemetryTargets.Load(new[] { path }, "test");
            Assert.Equal(1, load.RowsSkipped);
            Assert.Empty(load.Cases);
        }
    }

    public class SavedFlightsTests
    {
        private static readonly string[] GameFiles =
        {
            Path.Combine("analysis", "flight-comparison", "data", "game-physics-windoff.csv"),
            Path.Combine("analysis", "flight-comparison", "data", "game-physics-disc-varied.csv"),
            Path.Combine("analysis", "flight-comparison", "data", "game-physics-explorer-minoka.csv"),
        };

        /// <summary>The TechDisc flights the tuning was fitted to: the servers' saved paths, each
        /// read at the depth of the game throw it is paired with, so a target's carry is measured
        /// to the ground the game's disc actually touched. `simulated-path.csv` and
        /// `simulated-path-explorer.csv` are the same releases read at a dropped 5.0 and 7.5 m
        /// instead - a flight asked for a ground its pair never reached - so holding the tuning to
        /// those rows would test an ask the fit was never given.</summary>
        private static readonly string[] TechFiles =
        {
            Path.Combine("analysis", "flight-comparison", "data", "techdisc-flights-targets.csv"),
        };

        /// <summary>The server's flights of the game rows' own releases, saved before the depth
        /// reading above existed. They are the pair the two engines were first compared on - the
        /// same disc, speed, spin, hyzer, nose and launch, one flown by the game and one computed
        /// by the server - which is what the disagreement below is about.</summary>
        private static readonly string[] SimPairFiles =
        {
            Path.Combine("analysis", "flight-comparison", "data", "simulated-path.csv"),
            Path.Combine("analysis", "flight-comparison", "data", "simulated-path-explorer.csv"),
        };

        /// <summary>The repository root, found by walking up from the test assembly: the data is
        /// in the repo, not copied next to the tests.</summary>
        private static string RepoRoot()
        {
            DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                if (File.Exists(Path.Combine(d.FullName, "analysis", "flight-comparison", "data", "simulated-path.csv")))
                    return d.FullName;
                d = d.Parent;
            }
            throw new InvalidOperationException("no analysis\\flight-comparison\\data above " + AppContext.BaseDirectory);
        }

        private static string At(string rel) { return Path.Combine(RepoRoot(), rel); }

        private static List<FlightCase> Load(string[] rel, string side)
        {
            string[] paths = new string[rel.Length];
            for (int i = 0; i < rel.Length; i++) paths[i] = At(rel[i]);
            TelemetryLoad load = TelemetryTargets.Load(paths, "saved flights");
            Assert.Empty(load.Problems);
            List<FlightCase> cases = TelemetryTargets.CasesWithOrigin(load, side);
            Assert.NotEmpty(cases);
            return cases;
        }

        /// <summary>The tuning file as the game and the tuner read it: a base and a section per
        /// mold. `AeroTuning.FromCfg` reads one set of ten numbers and has nowhere to put a
        /// section, so a test that read tuned-flight.cfg through it would fly a Captain on whatever
        /// section the file happened to end with.</summary>
        private static TuningFile ReadFile(string name)
        {
            List<string> problems;
            TuningFile f = TuningFile.FromCfg(File.ReadAllText(At(Path.Combine("analysis", "tuned-physics", name))),
                                              out problems);
            Assert.Empty(problems);
            Assert.NotEmpty(f.SectionNames());
            return f;
        }

        /// <summary>The curve tables the fit flew on, read out of the shipped assets by
        /// `Debug.AeroProbeFile`. The preset tables in the code are a different disc: a cfg fitted
        /// on the captured tables is not read back against the presets.</summary>
        private static string Curves()
        {
            return File.ReadAllText(At(Path.Combine("analysis", "tuned-physics", "curve-capture.csv")));
        }

        private static double MeanAbs(List<FlightCase> cases,
                                      Func<FlightCase, AeroTuning, FlightResult> sim,
                                      Func<string, AeroTuning> which, FlightMetric m)
        {
            double sum = 0;
            int n = 0;
            foreach (FlightCase c in cases)
            {
                FlightResult r = sim(c, which(c.Throw.MoldType));
                double got = r.Get(m), want = c.Target.Get(m);
                if (double.IsNaN(got) || double.IsNaN(want)) continue;
                sum += Math.Abs(got - want);
                n++;
            }
            return n > 0 ? sum / n : double.NaN;
        }

        /// <summary>The row furthest from its target on this metric, signed, across every mold's
        /// own section - the worst row, which is what plans\tuned-flight-within-5m.md is judged on
        /// rather than the mean.</summary>
        private static double WorstAbs(List<FlightCase> cases,
                                       Func<FlightCase, AeroTuning, FlightResult> sim,
                                       Func<string, AeroTuning> which, FlightMetric m)
        {
            double worst = double.NaN;
            foreach (FlightCase c in cases)
            {
                FlightResult r = sim(c, which(c.Throw.MoldType));
                double got = r.Get(m), want = c.Target.Get(m);
                if (double.IsNaN(got) || double.IsNaN(want)) continue;
                if (double.IsNaN(worst) || Math.Abs(got - want) > Math.Abs(worst)) worst = got - want;
            }
            return worst;
        }

        /// <summary>The cost the fit minimized, read with a section per mold: the same normalized
        /// residuals, mold by mold, added. A single tuning over rows of three molds is not the
        /// thing that was fitted, so its cost is not comparable to the fit's.</summary>
        private static double Cost(List<FlightCase> cases,
                                   Func<FlightCase, AeroTuning, FlightResult> sim,
                                   Func<string, AeroTuning> which)
        {
            Dictionary<string, List<FlightCase>> by = new Dictionary<string, List<FlightCase>>();
            foreach (FlightCase c in cases)
            {
                string k = c.Throw.MoldType ?? "";
                List<FlightCase> list;
                if (!by.TryGetValue(k, out list)) { list = new List<FlightCase>(); by[k] = list; }
                list.Add(c);
            }
            double sum = 0;
            foreach (KeyValuePair<string, List<FlightCase>> kv in by)
                sum += Residuals.CostOf(Residuals.Of(kv.Value, which(kv.Key), sim, FlightMetrics.All));
            return sum;
        }

        [Fact]
        public void TheSavedTechDiscFlightsAreEnoughToTuneAgainst()
        {
            List<FlightCase> tech = Load(TechFiles, "techdisc");
            Assert.True(tech.Count >= 10, "only " + tech.Count + " TechDisc conditions are on disk");
            foreach (FlightCase c in tech)
            {
                Assert.True(c.Target.CarryM > 10, c.Throw.Label + " carry " + c.Target.CarryM);
                Assert.True(c.Target.AirTimeSec > 1, c.Throw.Label + " air time " + c.Target.AirTimeSec);
            }
        }

        [Fact]
        public void TheGameRowsAndTheTechDiscRowsOfOneReleaseDisagreeAboutTheFlight()
        {
            // The gap the whole option exists for, asserted from the data rather than claimed. The
            // two sides share releases - the same disc, speed, spin, hyzer, nose and launch, one
            // flown by the game and one computed by TechDisc for the same numbers - and on those
            // the game's first touch falls short of the server's carry and away from the server's
            // sideways line. The sides are not always mirror images across the whole set of discs,
            // so what is asserted is the size of the disagreement, not its sign.
            List<FlightCase> game = Load(GameFiles, "game");
            List<FlightCase> tech = Load(SimPairFiles, "techdisc");
            Dictionary<string, FlightCase> byKey = new Dictionary<string, FlightCase>();
            foreach (FlightCase c in tech) byKey[Key(c)] = c;
            int pairs = 0;
            double shortBy = 0, apartSide = 0, longerAir = 0;
            foreach (FlightCase g in game)
            {
                FlightCase t;
                if (!byKey.TryGetValue(Key(g), out t)) continue;
                pairs++;
                shortBy += t.Target.CarryM - g.Target.CarryM;
                apartSide += Math.Abs(t.Target.RightM - g.Target.RightM);
                longerAir += t.Target.AirTimeSec - g.Target.AirTimeSec;
            }
            Assert.True(pairs >= 5, "only " + pairs + " releases are on both sides");
            Assert.True(shortBy / pairs > 10.0, "the game is short by " + (shortBy / pairs) + " m on average");
            Assert.True(apartSide / pairs > 8.0, "the sideways lines are " + (apartSide / pairs) + " m apart on average");
            Assert.True(longerAir / pairs > 0.5, "the server's flights hang " + (longerAir / pairs) + " s longer on average");
        }

        [Fact]
        public void TheCalibrationReproducesTheGamesOwnFlights()
        {
            // Stage 1's claim, checked on the rows it was fitted to: the tuner's model, corrected
            // by calibration, flies like the game. This is what makes stage 2's edit a step from
            // the game rather than a step from a model nobody has measured. It is read on the
            // captured curve tables and with calibration's own section per mold, which is what the
            // fit minimized and what the game applies.
            List<FlightCase> game = Load(GameFiles, "game");
            Func<FlightCase, AeroTuning, FlightResult> sim =
                Tuner.MakeSimulator(null, Vec3.Zero, 20.0, Curves());
            TuningFile calibration = ReadFile("model-calibration.cfg");
            AeroTuning identity = AeroTuning.Identity();
            double before = MeanAbs(game, sim, delegate(string mold) { return identity; }, FlightMetric.Carry);
            double after = MeanAbs(game, sim, delegate(string mold) { return calibration.For(mold); },
                                   FlightMetric.Carry);
            Assert.True(after < before, "calibration: " + after + " m vs identity " + before + " m");
            // The captured tables are the shipped disc's own coefficients, so a model with no
            // correction is already within a few metres of the game's flights. What the
            // calibration buys is the rest of the step - the spin bleed and the attitude rate the
            // shipped disc answers a torque with - and it holds the model to about 2 m of a game
            // throw, which is what makes stage 2's edit a step from the game and not from a model
            // nobody measured.
            Assert.True(after < 3.0, "calibration carry error " + after + " m");
        }

        [Fact]
        public void TheTuningMovesTheGamesOwnFlightsOntoTechDiscsFlights()
        {
            // Stage 2's claim: with the game-like side under it, the numbers in tuned-flight.cfg
            // land closer to TechDisc's flights than the game-like side alone. In game that is
            // exactly the pair of flights a person sees: TechDisc.TunedFlight off, and on.
            List<FlightCase> tech = Load(TechFiles, "techdisc");
            Func<FlightCase, AeroTuning, FlightResult> sim =
                Tuner.MakeSimulator(null, Vec3.Zero, 20.0, Curves());
            TuningFile gameLike = ReadFile("model-calibration.cfg");
            TuningFile edit = ReadFile("tuned-flight.cfg");
            Func<string, AeroTuning> untuned = delegate(string mold) { return gameLike.For(mold); };
            // tuned-flight.cfg is the whole edit - stage 1's correction with stage 2's tune on top
            // of it - because the game flies this file alone and needs no second file.
            Func<string, AeroTuning> tuned = delegate(string mold) { return edit.For(mold); };
            foreach (string mold in new[] { "DistanceDriver", "FairwayDriver" })
                Assert.False(edit.For(mold).IsIdentity());

            double costBefore = Cost(tech, sim, untuned);
            double costAfter = Cost(tech, sim, tuned);
            Assert.True(costAfter < costBefore / 3.0,
                        "cost " + costAfter + " against untuned " + costBefore);

            foreach (FlightMetric m in new[] { FlightMetric.Carry, FlightMetric.Right, FlightMetric.Apex })
            {
                double before = MeanAbs(tech, sim, untuned, m);
                double after = MeanAbs(tech, sim, tuned, m);
                Assert.True(after < before, FlightMetrics.Name(m) + ": tuned " + after + " not better than untuned " + before);
            }
            // Air time is the one the fit gives a little back: it is bought with the sideways
            // line, and a fit that traded nothing would not be a fit at all. Half a second is
            // the allowance this tuning is held to.
            double airBefore = MeanAbs(tech, sim, untuned, FlightMetric.AirTime);
            double airAfter = MeanAbs(tech, sim, tuned, FlightMetric.AirTime);
            Assert.True(airAfter < airBefore + 0.5, "air time " + airAfter + " against untuned " + airBefore);

            Assert.True(MeanAbs(tech, sim, tuned, FlightMetric.Carry) < 20.0);
            Assert.True(MeanAbs(tech, sim, tuned, FlightMetric.Right) < 15.0);
            Assert.True(MeanAbs(tech, sim, tuned, FlightMetric.Apex) < 2.0);
            // What the option is for, at the scale the acceptance test asks for. The model flies
            // its own landing; the shipped disc's first touch of this hole's ground is that landing
            // plus the metres analysis\tuned-physics\game-transfer.csv measured between them
            // (GameTransfer.cs), so the pair below is the plan's 5 m read in the tuner, and
            // `_sandbox\acceptance.py` is the same read taken in the game.
            List<string> biasProblems = new List<string>();
            GameTransfer bias = GameTransfer.ReadFile(
                At(Path.Combine("analysis", "tuned-physics", "game-transfer.csv")), out biasProblems);
            Assert.Empty(biasProblems);
            Assert.False(bias.IsEmpty());
            Func<FlightCase, AeroTuning, FlightResult> asGame = Tuner.WithGameTransfer(sim, bias);
            Assert.True(Math.Abs(WorstAbs(tech, asGame, tuned, FlightMetric.Carry)) < 5.0,
                        "the game's worst carry row " + WorstAbs(tech, asGame, tuned, FlightMetric.Carry) + " m");
            Assert.True(Math.Abs(WorstAbs(tech, asGame, tuned, FlightMetric.Right)) < 5.0,
                        "the game's worst sideways row " + WorstAbs(tech, asGame, tuned, FlightMetric.Right) + " m");
        }

        [Fact]
        public void TheTuningTheGameIsGivenIsTheEditAlone()
        {
            // tuned-flight.cfg is the file the game reads, so it carries stage 1's correction with
            // stage 2's tune on top of it: TechDisc.TunedFlight hands the game one set of numbers,
            // not two. What it must not do is stand still - a file whose every mold is identity
            // leaves the game flying its own aerodynamics, which is the option being off.
            TuningFile given = ReadFile("tuned-flight.cfg");
            TuningFile calibration = ReadFile("model-calibration.cfg");
            foreach (string mold in new[] { "DistanceDriver", "FairwayDriver", "Midrange" })
            {
                Assert.False(given.For(mold).IsIdentity(), mold + " is given nothing");
                Assert.NotEqual(given.For(mold).LiftScale, calibration.For(mold).LiftScale, 6);
                Assert.NotEqual(given.For(mold).MomentScale, calibration.For(mold).MomentScale, 6);
            }
            // Its step amounts replace the game's rather than being added to them, so a file with
            // them left out leaves the shipped amounts in place.
            string cfg = given.Base.ToCfg()
                         .Replace("spinBleedRadPerStep=", "#spinBleedRadPerStep=")
                         .Replace("transverseDragPerStep=", "#transverseDragPerStep=");
            List<string> problems;
            AeroTuning untouched = AeroTuning.FromCfg(cfg, out problems);
            Assert.Empty(problems);
            Assert.Equal(0.02, untouched.SpinBleedRadPerStep, 9);
            Assert.Equal(0.05, untouched.TransverseDragPerStep, 9);
        }

        [Fact]
        public void EveryTunedThrowWasSavedAndEveryOneIsAFlightOfItsRelease()
        {
            // The task asked for each throw to be saved rather than re-thrown at the servers: the
            // tuner's own throws are written out as rows, and each row must be a flight, not a
            // blank or a flight that ran out of its clock.
            string path = At(Path.Combine("analysis", "tuned-physics", "simulated-throws.csv"));
            string[] lines = File.ReadAllLines(path);
            Assert.True(lines.Length > 30, "only " + lines.Length + " rows were saved");
            Dictionary<string, int> col = new Dictionary<string, int>();
            string[] header = lines[0].Split(',');
            for (int i = 0; i < header.Length; i++) col[header[i]] = i;
            Assert.True(col.ContainsKey("tuned_carry") && col.ContainsKey("tuned_right") && col.ContainsKey("wind_x"));
            int rows = 0, ranOutOfTime = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                string[] f = lines[i].Split(',');
                double carry = double.Parse(f[col["tuned_carry"]], System.Globalization.CultureInfo.InvariantCulture);
                Assert.False(double.IsNaN(carry));
                Assert.True(carry > 5, "row " + i + " carry " + carry);
                Assert.True(double.Parse(f[col["target_carry"]], System.Globalization.CultureInfo.InvariantCulture) > 0);
                if (f[col["ranOut"]].Trim() == "1") ranOutOfTime++;
                rows++;
            }
            Assert.True(rows >= 19);
            Assert.Equal(0, ranOutOfTime);
        }

        [Fact]
        public void TheSavedThrowRowsWereThrownInStillAir()
        {
            // The task's zero-wind rule: the tuning was fitted in still air so that a breeze is
            // not baked into the numbers, and the saved rows say so on every line.
            string path = At(Path.Combine("analysis", "tuned-physics", "simulated-throws.csv"));
            string[] lines = File.ReadAllLines(path);
            string[] header = lines[0].Split(',');
            int x = Array.IndexOf(header, "wind_x");
            int y = Array.IndexOf(header, "wind_y");
            int z = Array.IndexOf(header, "wind_z");
            Assert.True(x >= 0 && y >= 0 && z >= 0);
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                string[] f = lines[i].Split(',');
                Assert.Equal(0.0, double.Parse(f[x], System.Globalization.CultureInfo.InvariantCulture), 6);
                Assert.Equal(0.0, double.Parse(f[y], System.Globalization.CultureInfo.InvariantCulture), 6);
                Assert.Equal(0.0, double.Parse(f[z], System.Globalization.CultureInfo.InvariantCulture), 6);
            }
        }

        private static string Key(FlightCase c)
        {
            ThrowSetup t = c.Throw;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}|{1}|{2:0.0}|{3:0}|{4:0.0}|{5:0.0}|{6:0.0}", t.Disc.ToLowerInvariant(), t.MoldType,
                Math.Round(t.SpeedMph * 10) / 10, Math.Round(t.SpinRpm), Math.Round(t.HyzerDeg * 10) / 10,
                Math.Round(t.NoseAngleDeg * 10) / 10, Math.Round(t.LaunchElevationDeg * 10) / 10);
        }

        private static double MeanCarryError(List<FlightCase> cases,
                                             Func<FlightCase, AeroTuning, FlightResult> sim,
                                             Func<string, AeroTuning> which)
        {
            return MeanAbs(cases, sim, which, FlightMetric.Carry);
        }
    }
}
