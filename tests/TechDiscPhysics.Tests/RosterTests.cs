using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TechDiscPhysics;
using Xunit;

namespace TechDiscPhysics.Tests
{
    /// <summary>What `plans/tuned-flight-every-disc.md` asked for, asserted from the files the
    /// roster is committed in: every disc this account owns flies inside 10 m of TechDisc's
    /// flight of the same throw, on the Driving Range, and the tuning the game is given is the
    /// file that produced that round rather than a file fitted in this session and left in a
    /// scratch folder.</summary>
    public class RosterTests
    {
        private static string At(string rel)
        {
            // The same marker the other data tests walk up to: this project has no solution file
            // at its root, and a committed data file is the thing that says where the repository is.
            DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                if (File.Exists(Path.Combine(d.FullName, "analysis", "tuned-physics", "game-transfer.csv")))
                    return Path.Combine(d.FullName, rel);
                d = d.Parent;
            }
            throw new InvalidOperationException("no analysis\\tuned-physics above " + AppContext.BaseDirectory);
        }

        /// <summary>The acceptance round as `tools/techdisc-flights.py --compare` wrote it: one row
        /// per throw, the game's first touch and TechDisc's landing of the same release side by
        /// side, and a `result` that says whether the row is inside the tolerance or why it is not
        /// a measurement at all.</summary>
        private static List<Dictionary<string, string>> Round(string rel)
        {
            List<Dictionary<string, string>> rows = new List<Dictionary<string, string>>();
            // ReadAllText strips the byte-order mark these writers put on the file; reading it as
            // UTF-8 by name would leave it on the first header name and every lookup would miss.
            string[] lines = File.ReadAllText(At(rel)).Split('\n');
            string[] header = null;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] parts = line.Split(',');
                if (header == null)
                {
                    header = parts;
                    continue;
                }
                Dictionary<string, string> row = new Dictionary<string, string>();
                for (int i = 0; i < header.Length && i < parts.Length; i++) row[header[i]] = parts[i];
                rows.Add(row);
            }
            return rows;
        }

        private static double Num(Dictionary<string, string> row, string key)
        {
            string v;
            double d;
            return row.TryGetValue(key, out v) && double.TryParse(v, NumberStyles.Float,
                   CultureInfo.InvariantCulture, out d) ? d : double.NaN;
        }

        /// <summary>The gate the plan set: 10 m on carry and sideways for the worst clean row of
        /// each disc. A row whose disc never landed, or whose flight was penalized, is not a
        /// measurement of the tuning and is skipped rather than counted as a pass.</summary>
        [Fact]
        public void EveryDiscTheBagHoldsLandsInsideTenMetresOfTechDiscInTheGame()
        {
            List<Dictionary<string, string>> rows =
                Round(Path.Combine("analysis", "flight-comparison", "acceptance-roster-acc3.csv"));
            Assert.NotEmpty(rows);

            Dictionary<string, double[]> worst = new Dictionary<string, double[]>();
            Dictionary<string, int> clean = new Dictionary<string, int>();
            foreach (Dictionary<string, string> r in rows)
            {
                string disc = r.ContainsKey("disc") ? r["disc"] : "";
                Assert.True(disc.Length > 0, r["row_id"] + " names no disc");
                double c = Num(r, "carry_error"), s = Num(r, "right_error");
                double[] w;
                if (!worst.TryGetValue(disc, out w)) { w = new double[] { 0, 0 }; worst[disc] = w; }
                int n;
                clean.TryGetValue(disc, out n);
                string result = r.ContainsKey("result") ? r["result"] : "";
                if (result.StartsWith("DISCARD") || double.IsNaN(c) || double.IsNaN(s)) continue;
                clean[disc] = n + 1;
                w[0] = Math.Max(w[0], Math.Abs(c));
                w[1] = Math.Max(w[1], Math.Abs(s));
            }

            Assert.True(worst.Count >= 9, "only " + worst.Count + " discs were thrown");
            foreach (KeyValuePair<string, double[]> kv in worst)
            {
                Assert.True(clean[kv.Key] >= 3, kv.Key + " has only " + clean[kv.Key] + " clean rows");
                Assert.True(kv.Value[0] <= 10.0,
                            kv.Key + "'s worst carry row is " + kv.Value[0].ToString("0.00") + " m");
                Assert.True(kv.Value[1] <= 10.0,
                            kv.Key + "'s worst sideways row is " + kv.Value[1].ToString("0.00") + " m");
                // 25 m sideways is not a difficult disc but a wrong number, and the plan says so.
                Assert.True(kv.Value[1] < 25.0, kv.Key + " is " + kv.Value[1] + " m sideways");
            }
        }

        /// <summary>The same gate read through the tuner instead of the game: the committed tuning
        /// flown on the committed TechDisc targets, with the metres the shipped game was measured
        /// to add. This is what fails when somebody edits the tuning file without throwing it, so
        /// the round above is not the only thing standing between an edit and a claim.</summary>
        [Fact]
        public void TheCommittedRosterTuningReadsInsideTenMetresInTheTuner()
        {
            List<string> problems = new List<string>();
            TuningFile tuning = TuningFile.FromCfg(
                File.ReadAllText(At(Path.Combine("analysis", "tuned-physics", "tuned-flight-all-discs.cfg"))),
                out problems);
            Assert.Empty(problems);
            GameTransfer bias = GameTransfer.ReadFile(
                At(Path.Combine("analysis", "tuned-physics", "game-transfer-roster.csv")),
                out problems);
            Assert.Empty(problems);
            Assert.False(bias.IsEmpty());

            TelemetryLoad load = TelemetryTargets.Load(
                new[] { At(Path.Combine("analysis", "tuned-physics", "data", "roster-targets.csv")) },
                "saved flights");
            Assert.Empty(load.Problems);
            List<FlightCase> cases = TelemetryTargets.CasesWithOrigin(load, "techdisc");
            Assert.True(cases.Count >= 30, "only " + cases.Count + " roster conditions on disk");

            Func<FlightCase, AeroTuning, FlightResult> sim = Tuner.MakeSimulator(
                null, Vec3.Zero, 20.0,
                File.ReadAllText(At(Path.Combine("analysis", "tuned-physics", "curve-capture-all-discs.csv"))));
            Func<FlightCase, AeroTuning, FlightResult> asGame = Tuner.WithGameTransfer(sim, bias);

            Dictionary<string, double> worstC = new Dictionary<string, double>();
            Dictionary<string, double> worstR = new Dictionary<string, double>();
            foreach (FlightCase c in cases)
            {
                TuningTier tier;
                AeroTuning given = tuning.For(c.Throw.Disc, c.Throw.MoldType, c.Throw.SpeedRating,
                                             c.Throw.TurnNumber, c.Throw.FadeNumber, c.Throw.MassKg, out tier);
                FlightResult r = asGame(c, given);
                string disc = c.Throw.Disc ?? c.Throw.MoldType;
                double dc = r.CarryM - c.Target.CarryM, dr = r.RightM - c.Target.RightM;
                double w;
                worstC.TryGetValue(disc, out w);
                worstC[disc] = double.IsNaN(w) ? Math.Abs(dc) : Math.Max(w, Math.Abs(dc));
                worstR.TryGetValue(disc, out w);
                worstR[disc] = double.IsNaN(w) ? Math.Abs(dr) : Math.Max(w, Math.Abs(dr));
            }

            foreach (KeyValuePair<string, double> kv in worstC)
                Assert.True(kv.Value <= 10.0, kv.Key + " reads " + kv.Value.ToString("0.00") +
                                            " m on carry in the tuner");
            foreach (KeyValuePair<string, double> kv in worstR)
                Assert.True(kv.Value <= 10.0, kv.Key + " reads " + kv.Value.ToString("0.00") +
                                             " m sideways in the tuner");
        }

        /// <summary>The three discs tuned before the roster existed are still inside their own 5 m
        /// claim on the roster's rows: the plan forbids re-fitting an accepted disc, so a roster fit
        /// that moved them is a regression, not a rounding difference.</summary>
        [Fact]
        public void TheDiscsTunedInRoundSixAreStillInsideFiveMetres()
        {
            List<Dictionary<string, string>> rows =
                Round(Path.Combine("analysis", "flight-comparison", "acceptance-roster-acc3.csv"));
            string[] accepted = { "Captain", "Explorer", "Fuse" };
            foreach (string disc in accepted)
            {
                double worstC = 0, worstR = 0;
                foreach (Dictionary<string, string> r in rows)
                {
                    if (r["disc"] != disc) continue;
                    string result = r.ContainsKey("result") ? r["result"] : "";
                    if (result.StartsWith("DISCARD")) continue;
                    worstC = Math.Max(worstC, Math.Abs(Num(r, "carry_error")));
                    worstR = Math.Max(worstR, Math.Abs(Num(r, "right_error")));
                }
                Assert.True(worstC <= 5.0, disc + " carry " + worstC.ToString("0.00") + " m");
                Assert.True(worstR <= 5.0, disc + " sideways " + worstR.ToString("0.00") + " m");
            }
        }

        /// <summary>The tuning the game reads covers the roster: a disc the bag holds is given
        /// something of its own, and a mold nobody threw is answered by the law rather than by the
        /// file's base, which is another class's coefficient scales.</summary>
        [Fact]
        public void EveryThrownDiscIsGivenSomethingAndEveryOtherMoldIsGivenTheLaw()
        {
            List<string> problems = new List<string>();
            TuningFile tuning = TuningFile.FromCfg(
                File.ReadAllText(At(Path.Combine("analysis", "tuned-physics", "tuned-flight-all-discs.cfg"))),
                out problems);
            Assert.Empty(problems);
            Assert.NotNull(tuning.Law);
            Assert.True(tuning.Law.HasTerms(), "the file holds no law terms, so an untuned mold gets the base");

            foreach (string disc in new[] { "Captain", "Escape", "Explorer", "Fuse", "Judge",
                                            "Malm", "Maverick", "Pure", "Trust" })
            {
                string mold = RosterMold(disc);
                TuningTier tier;
                AeroTuning given = tuning.For(disc, mold, 0, 0, 0, 0.175, out tier);
                Assert.True(tier == TuningTier.Correction || tier == TuningTier.Disc || tier == TuningTier.Class,
                            disc + " is answered by " + tier + " rather than by a table of its own or its class");
                Assert.False(given.IsIdentity(), disc + " is given nothing");
            }

            // A mold of a class nobody pooled: the law, and identity scales under it.
            TuningTier lawTier;
            AeroTuning law = tuning.For("NobodyThrewMe", "ControlDriver", 8, -1, 2, 0.175, out lawTier);
            Assert.Equal(TuningTier.Law, lawTier);
            Assert.Equal(1.0, law.LiftScale, 6);
            Assert.NotEqual(0.0, law.TurnAccelPerTurnNumber + law.FadeAccelPerFadeNumber);
        }
        /// <summary>The mold a roster disc is dealt as, read from the roster table the plan's round
        /// is built from. The class tier is found by mold type, so a test that asked for a disc with
        /// no mold would ask a question the game never asks.</summary>
        private static string RosterMold(string disc)
        {
            foreach (string line in File.ReadAllText(
                         At(Path.Combine("tools", "acceptance", "roster", "discs.csv"))).Split('\n'))
            {
                if (line.StartsWith("#") || line.Length == 0) continue;
                string[] parts = line.Split(',');
                if (parts.Length > 1 && parts[0] == disc) return parts[1];
            }
            throw new Exception(disc + " is not in tools/acceptance/roster/discs.csv");
        }
    }
}
