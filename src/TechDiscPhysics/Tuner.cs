// Tuner.cs - the two fits, and what each one says.
//
// Stage 1 calibrates the model against the game's own recorded flights: the presets in
// GameCurvePresets stand in for the disc's curve asset, and the ten numbers are moved until the
// simulation lands on the throws the game really made. That is what makes stage 2 mean anything,
// because the game's flights are the only thing in this repo that says how the shipped engine
// actually behaves, and the presets are a guess at the asset behind it. A --curves table of the
// flying disc's real curve keys puts the asset in place of that guess, and stage 1 then has
// nothing to correct: its numbers come back near 1 and 0, and the report says so. The plugin
// writes such a table from Debug.AeroProbeFile, sampled from the AnimationCurve asset each thrown
// disc holds; without it stage 1 is the correction that stands in for the asset, and its residual
// is the floor under everything fitted above it.
//
// Stage 2 is the fine tune the task asks for. It fits the same ten numbers, held to a fine
// tune's bounds, against the flights TechDisc computed - the rows the harness already pulled from
// /v2/flights and saved, so this stage asks the server for nothing - and its answer is the edit
// applied in game. It is reported both ways: as the numbers the game is given, and as the edit
// on top of the calibration, which is what "tuned to match TechDisc" means when the shipped
// curves are the ones the disc really flies.
//
// Wind is zero in both stages, as the task says. WindPushForce and AirSpeed stay in the model, so
// a run with a wind in it is still the same arithmetic with a wind in it - which is what makes
// the wind keep working after the tuning rather than being tuned away.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscPhysics
{
    public sealed class FitStage
    {
        public string Name;
        public string BasisText;
        public ParamSet Params;
        public FitResult Result;
        public AeroTuning Basis;
        public List<FlightCase> Cases;
        public double CostIdentity;
        public double CostBasis;
        public double CostFitted;
        public Dictionary<string, double> MeanAbsErrorIdentity = new Dictionary<string, double>();
        public Dictionary<string, double> MeanAbsErrorFitted = new Dictionary<string, double>();
        public Dictionary<string, double> MeanAbsErrorAfter = new Dictionary<string, double>();
        public List<string> Notes = new List<string>();

        /// <summary>What the model flies with when this stage's answer is applied on its basis -
        /// the tuning every number in this stage is measured with.</summary>
        public AeroTuning Effective
        {
            get { return (Basis ?? AeroTuning.Identity()).ComposedWith(Result == null ? AeroTuning.Identity() : Result.Tuning); }
        }
    }

    public sealed class TuningRun
    {
        public List<FlightCase> GameCases = new List<FlightCase>();
        public List<FlightCase> TechCases = new List<FlightCase>();
        public List<string> Notes = new List<string>();
        public FitStage Calibrate;
        public FitStage Tune;
        public DiscSpec SpecBasis;
        public bool UsedCapturedCurves;
        /// <summary>The captured curve tables the run flew its discs on, as text - null when the
        /// code presets stood in. Carried on the run so every later simulator (the report's, the
        /// residuals'') reads the same asset the fit did, per mold rather than for one class.
        /// The probe that writes it is Debug.AeroProbeFile in the plugin.</summary>
        public string CurveText;

        /// <summary>The measured metres between the model's landing and the shipped game's first
        /// touch (GameTransfer.cs), or null when the run was asked to score the model's own
        /// landing. Carried on the run so the report can say which of the two its stage-2 numbers
        /// are read as.</summary>
        public GameTransfer GameBias;

        /// <summary>The file that bias was read from, said so the report can name where its
        /// stage-2 numbers were scored from rather than pointing at whatever transfer file sits in
        /// the folder now. Set by the caller, which is the one that knows the path.</summary>
        public string GameBiasFile;

        /// <summary>The edit the game is given: stage 2's answer, on top of identity.</summary>
        public AeroTuning Applied { get { return Tune == null ? null : Tune.Result.Tuning; } }

        /// <summary>Per mold type, the calibration and the tune that mold was fitted with. One set
        /// of ten numbers cannot hold a distance driver, a fairway driver and a midrange inside
        /// 5 m of TechDisc's flight, so a mold with enough flights of its own is fitted on its own
        /// flights and gets its own section of the file. A mold without enough flights is covered
        /// by the global stage above it.</summary>
        public readonly Dictionary<string, FitStage> CalibrateByMold =
            new Dictionary<string, FitStage>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, FitStage> TuneByMold =
            new Dictionary<string, FitStage>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What each mold's section of tuned-flight.cfg carries: the shared tune with that
        /// mold's eight curve and step numbers moved on top of it. It is kept apart from
        /// `TuneByMold`, whose result is the whole edit of the mold - its calibration included -
        /// because the calibration belongs to the model and the section belongs to the disc.</summary>
        public readonly Dictionary<string, AeroTuning> TuneSection =
            new Dictionary<string, AeroTuning>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What the model needs to fly this mold the way the game flies it: the mold's own
        /// calibration where one was fitted, the global calibration otherwise, identity when
        /// stage 1 was not run at all.</summary>
        public AeroTuning CalibrationFor(string moldType)
        {
            FitStage s;
            if (CalibrateByMold.TryGetValue(moldType ?? "", out s) && s.Result != null) return s.Result.Tuning;
            return Calibrate == null ? AeroTuning.Identity() : Calibrate.Result.Tuning;
        }

        /// <summary>The edit this mold is given in the game.</summary>
        public AeroTuning AppliedFor(string moldType)
        {
            AeroTuning s;
            if (TuneSection.TryGetValue(moldType ?? "", out s) && s != null) return s;
            return Tune == null ? AeroTuning.Identity() : Tune.Result.Tuning;
        }

        /// <summary>What the model flies this mold's TechDisc rows with: its calibration with its
        /// tune on top, which is the model's stand for the game flying the tuned disc.</summary>
        public AeroTuning CombinedFor(string moldType)
        {
            return CalibrationFor(moldType).ComposedWith(AppliedFor(moldType));
        }

        /// Which mold types were fitted on flights of their own, so a report can say which disc was
        /// tuned as itself and which rode on the shared numbers.
        public List<string> TunedMolds()
        {
            List<string> names = new List<string>(TuneByMold.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <summary>The whole edit as one tuning, for a reader holding a single set of numbers. The
        /// per-mold sections are what the game and the report use.</summary>

        /// <summary>What the model flies the TechDisc rows with: the calibration with the tune on
        /// top of it.</summary>
        public AeroTuning Combined
        {
            get
            {
                if (Tune == null) return null;
                AeroTuning basis = Calibrate == null ? AeroTuning.Identity() : Calibrate.Result.Tuning;
                return basis.ComposedWith(Tune.Result.Tuning);
            }
        }
    }

    public static class Tuner
    {
        /// <summary>The disc a case flies on, from its own mold, mass and diameter. A capture that
        /// names this mold replaces the preset curves with the shipped asset's own values; a
        /// capture that names others leaves the presets, so a mold nobody probed is fitted on the
        /// guess and the report says which molds that was.</summary>
        public static DiscSpec SpecFor(ThrowSetup t, DiscSpec basis, string curveText)
        {
            DiscSpec spec = DiscSpec.ForMold(t.MoldType, t.MassKg, t.DiameterM);
            // The basis is a capture read for one class, the old shape; a tagged capture is the
            // probe's shape and wins over it for the molds it names.
            if (basis != null && basis.MoldClass == spec.MoldClass)
            {
                spec = spec.WithCurves(basis.Lift, basis.Drag, basis.Moment);
                spec.InertiaScale = basis.InertiaScale;
            }
            if (!string.IsNullOrEmpty(curveText) && CurveCapture.Covers(curveText, spec.MoldType))
                spec = CurveCapture.Apply(spec, curveText, null);
            return spec;
        }

        public static DiscSpec SpecFor(ThrowSetup t, DiscSpec basis)
        {
            return SpecFor(t, basis, null);
        }

        public static Func<FlightCase, AeroTuning, FlightResult> MakeSimulator(DiscSpec basis, Vec3 wind,
                                                                              double maxSec)
        {
            return MakeSimulator(basis, wind, maxSec, null);
        }

        public static Func<FlightCase, AeroTuning, FlightResult> MakeSimulator(DiscSpec basis, Vec3 wind,
                                                                              double maxSec, string curveText)
        {
            return MakeSimulator(basis, wind, maxSec, curveText, true);
        }

        /// <summary>The simulator the fit and the reports read. The saved path is kept by default,
        /// because the residuals are not only the lie: a row that states what the disc was leaning
        /// part way through its flight (AttitudeTarget) can only be scored against a flight that
        /// wrote its steps down, and the few hundred samples a throw costs are nothing beside the
        /// Jacobian that flies the same throw eleven times.</summary>
        public static Func<FlightCase, AeroTuning, FlightResult> MakeSimulator(DiscSpec basis, Vec3 wind,
                                                                              double maxSec, string curveText,
                                                                              bool recordPath)
        {
            Dictionary<string, DiscSpec> cache = new Dictionary<string, DiscSpec>();
            return delegate (FlightCase c, AeroTuning tuning)
            {
                string key = c.Throw.MoldType + "|" + c.Throw.MassKg.ToString("0.000", CultureInfo.InvariantCulture)
                             + "|" + c.Throw.DiameterM.ToString("0.000", CultureInfo.InvariantCulture)
                             + "|" + c.Throw.TurnNumber.ToString("0.0", CultureInfo.InvariantCulture)
                             + "/" + c.Throw.FadeNumber.ToString("0.0", CultureInfo.InvariantCulture);
                DiscSpec spec;
                if (!cache.TryGetValue(key, out spec))
                {
                    spec = SpecFor(c.Throw, basis, curveText);
                    spec.Turn = c.Throw.TurnNumber;
                    spec.Fade = c.Throw.FadeNumber;
                    cache[key] = spec;
                }
                double plane = c.Target.GroundBelowReleaseM;
                if (double.IsNaN(plane)) plane = 0;
                return FlightEngine.Simulate(c.Throw, spec, tuning, wind, plane, maxSec,
                                             FlightEngine.FixedStepSec, recordPath);
            };
        }

        /// <summary>What the model is flying the coefficients of, said in the stage's basis line: a
        /// capture of the shipped curve asset, or the three tables copied out of
        /// `DiscFlightCurves.SetAnimationCurves*`.</summary>
        private static string CurvesText(string curveText)
        {
            return string.IsNullOrEmpty(curveText)
                ? "the preset coefficient tables"
                : "the shipped disc's own curve asset";
        }

        public static TuningRun Run(List<FlightCase> gameCases, List<FlightCase> techCases,
                                    DiscSpec basis, int restarts, int seed, int lmIterations,
                                    bool skipCalibrate, Vec3 wind, Action<string> progress,
                                    ParamSet tuneParams, string curveText, GameTransfer gameBias)
        {
            TuningRun run = new TuningRun();
            run.GameCases = gameCases ?? new List<FlightCase>();
            run.TechCases = techCases ?? new List<FlightCase>();
            run.SpecBasis = basis;
            run.CurveText = curveText;
            run.GameBias = gameBias;
            if (progress == null) progress = delegate(string s) { };

            Func<FlightCase, AeroTuning, FlightResult> sim = MakeSimulator(basis, wind, 20.0, curveText);
            // Stage 2 asks for a landing the shipped game has to reach, not for the landing the
            // model itself flies: the shipped disc meets this hole's ground a couple of metres
            // short of where the model's flat plane is crossed (GameTransfer.cs), so stage 2 is
            // scored on the model's answer with those metres added. Stage 1 is not: its rows ARE
            // the game's flights, and correcting them would correct the game for being the game.
            Func<FlightCase, AeroTuning, FlightResult> simGame =
                gameBias == null || gameBias.IsEmpty() ? sim : WithGameTransfer(sim, gameBias);
            if (gameBias != null && !gameBias.IsEmpty())
                run.Notes.Add("stage 2 was scored on the landing the shipped game is measured to give: "
                              + "the model's flight with the transfer of "
                              + gameBias.Count + " mold rows added ("
                              + gameBias + "). Its mean errors are therefore read as the game's, and "
                              + "tuned-flight.cfg is the edit that puts the shipped disc on TechDisc's flight.");

            if (run.GameCases.Count > 0 && !skipCalibrate)
            {
                progress("stage 1: calibrating the model on " + run.GameCases.Count + " game flights");
                run.Calibrate = FitStageOf("calibrate", run.GameCases, sim, ParamSet.Calibration(),
                                           AeroTuning.Identity(), restarts, seed, lmIterations,
                                           CurvesText(curveText) + ", the game's own aerodynamics");
                progress("  cost " + run.Calibrate.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + run.Calibrate.CostIdentity.ToString("0.0000", CultureInfo.InvariantCulture));
                progress("  " + run.Calibrate.Result.Describe());
            }
            else if (skipCalibrate)
                run.Notes.Add("stage 1 skipped (--no-calibrate): the tune is fitted directly on the curves it flies");
            else
                run.Notes.Add("no game-engine flights given, so stage 1 was not run");

            if (run.TechCases.Count > 0)
            {
                AeroTuning basisTuning = run.Calibrate == null ? AeroTuning.Identity() : run.Calibrate.Result.Tuning;
                progress("stage 2: tuning on " + run.TechCases.Count + " TechDisc flights, wind "
                         + (wind.Length() < 1e-9 ? "zero" : wind.ToString()));
                run.Tune = FitStageOf("tune", run.TechCases, simGame, tuneParams ?? ParamSet.Fine(), basisTuning,
                                      restarts, seed, lmIterations,
                                      (run.Calibrate == null ? "the game's own aerodynamics"
                                                             : "the game's aerodynamics as calibrated on its own flights")
                                      + (gameBias == null || gameBias.IsEmpty() ? ""
                                         : ", asked for the landing the shipped game is measured to give"));
                progress("  cost " + run.Tune.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + run.Tune.CostBasis.ToString("0.0000", CultureInfo.InvariantCulture));
                progress("  " + run.Tune.Result.Describe());
            }
            else
                run.Notes.Add("no TechDisc flights given, so the tune (stage 2) was not run");

            FitMoldGroups(run, sim, simGame, restarts, seed, lmIterations, tuneParams, progress);
            return run;
        }

        /// <summary>The simulator read as the shipped game answers it: the model's landing with the
        /// measured transfer added, so a residual against a TechDisc row is the metres the game's
        /// disc would be from that flight rather than the metres the model is from it.</summary>
        public static Func<FlightCase, AeroTuning, FlightResult> WithGameTransfer(
            Func<FlightCase, AeroTuning, FlightResult> sim, GameTransfer bias)
        {
            return delegate(FlightCase c, AeroTuning t)
            {
                FlightResult r = sim(c, t);
                GameTransfer g = bias.For(c.Throw.MoldType);
                if (g.CarryM == 0.0 && g.RightM == 0.0) return r;
                FlightResult shifted = new FlightResult();
                shifted.CarryM = r.CarryM + g.CarryM;
                shifted.RightM = r.RightM + g.RightM;
                shifted.ApexAboveReleaseM = r.ApexAboveReleaseM;
                shifted.EndSec = r.EndSec;
                shifted.EndSpinRpm = r.EndSpinRpm;
                shifted.EndBelowReleaseM = r.EndBelowReleaseM;
                shifted.Steps = r.Steps;
                shifted.RanOutOfTime = r.RanOutOfTime;
                shifted.Path = r.Path;
                return shifted;
            };
        }

        /// <summary>The fewest flights a mold needs for a section of its own. Below these the
        /// shared numbers are the better answer: ten numbers fitted on three flights of one mold
        /// describe those three throws and nothing else, and the report would say a mold was
        /// tuned when it was only memorised.</summary>
        public const int MinGameForMoldCalibration = 4;
        public const int MinTechForMoldTune = 6;

        /// <summary>Fit each mold that has flights of its own on them, after the shared stages.
        /// A mold's calibration is its own step correction, fitted on the throws that mold made;
        /// its tune is fitted on that mold's TechDisc flights with that correction underneath, so
        /// the numbers it is handed are the numbers that put that mold where TechDisc flies it.</summary>
        private static void FitMoldGroups(TuningRun run, Func<FlightCase, AeroTuning, FlightResult> sim,
                                          Func<FlightCase, AeroTuning, FlightResult> simGame,
                                          int restarts, int seed, int lmIterations, ParamSet tuneParams,
                                          Action<string> progress)
        {
            Dictionary<string, List<FlightCase>> gameBy = GroupsByMold(run.GameCases);
            Dictionary<string, List<FlightCase>> techBy = GroupsByMold(run.TechCases);

            foreach (KeyValuePair<string, List<FlightCase>> kv in gameBy)
            {
                if (kv.Value.Count < MinGameForMoldCalibration) continue;
                progress("  stage 1 for " + kv.Key + ": calibrating on " + kv.Value.Count + " of its own game flights");
                FitStage s = FitStageOf("calibrate:" + kv.Key, kv.Value, sim, ParamSet.Calibration(),
                                        AeroTuning.Identity(), restarts, seed, lmIterations,
                                        CurvesText(run.CurveText) + ", the game's own aerodynamics, calibrated on "
                                        + kv.Key + " flights");
                run.CalibrateByMold[kv.Key] = s;
                progress("    cost " + s.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + s.CostBasis.ToString("0.0000", CultureInfo.InvariantCulture) + "  " + s.Result.Describe());
            }

            foreach (KeyValuePair<string, List<FlightCase>> kv in techBy)
            {
                if (kv.Value.Count < MinTechForMoldTune) continue;
                // The mold's own calibration with the shared tune on top: that is the model's stand
                // for the game flying this mold with the option on, so the numbers fitted here are
                // the step that mold still needs, and the turn and fade the shared tune found stay
                // under them.
                AeroTuning sharedTune = run.Applied ?? AeroTuning.Identity();
                AeroTuning basisTuning = run.CalibrationFor(kv.Key).ComposedWith(sharedTune);
                progress("  stage 2 for " + kv.Key + ": tuning on " + kv.Value.Count + " of its own TechDisc flights"
                         + " over " + basisTuning);
                ParamSet moldParams = ParamSet.Mold();
                FitStage s = FitStageOf("tune:" + kv.Key, kv.Value, simGame, moldParams,
                                        basisTuning, restarts, seed, lmIterations,
                                        "the game's aerodynamics as calibrated on " + kv.Key
                                        + " flights, with the shared tune on top"
                                        + (run.GameBias == null || run.GameBias.IsEmpty() ? ""
                                           : ", asked for the landing the shipped game is measured to give"));
                run.TuneByMold[kv.Key] = s;
                // The stage's answer is an edit on its basis, and the model flew the mold's rows with
                // that basis under it: the mold's calibration and the shared tune. The section the
                // file carries is the whole thing - basis and edit - because the game is handed the
                // file with nothing underneath it, and a section that left the calibration out would
                // leave the game flying the shorter half of what was fitted.
                if (s.Result != null && s.Result.Values != null)
                    run.TuneSection[kv.Key] = sharedTune.ComposedWith(
                        moldParams.TuningOf(s.Result.Values, AeroTuning.Identity()));
                progress("    cost " + s.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + s.CostBasis.ToString("0.0000", CultureInfo.InvariantCulture)
                         + "  the edit this stage fitted " + s.Result.Describe());
                progress("    the section the game is given " + run.CombinedFor(kv.Key));
            }

            if (run.TuneByMold.Count > 0)
                run.Notes.Add("molds fitted on flights of their own, each with its own section of the file: "
                              + string.Join(", ", run.TunedMolds().ToArray()));
            List<string> shared = new List<string>();
            foreach (KeyValuePair<string, List<FlightCase>> kv in techBy)
                if (!run.TuneByMold.ContainsKey(kv.Key))
                    shared.Add(kv.Key + " (" + kv.Value.Count + " flights)");
            if (shared.Count > 0)
                run.Notes.Add("molds left on the shared numbers: " + string.Join(", ", shared.ToArray())
                              + " - under " + MinTechForMoldTune + " TechDisc flights of their own");
        }

        private static Dictionary<string, List<FlightCase>> GroupsByMold(List<FlightCase> cases)
        {
            Dictionary<string, List<FlightCase>> by = new Dictionary<string, List<FlightCase>>(StringComparer.OrdinalIgnoreCase);
            foreach (FlightCase c in cases)
            {
                string key = (c.Throw.MoldType ?? "").Trim();
                if (key.Length == 0) key = "DistanceDriver";
                List<FlightCase> list;
                if (!by.TryGetValue(key, out list)) { list = new List<FlightCase>(); by[key] = list; }
                list.Add(c);
            }
            return by;
        }

        private static FitStage FitStageOf(string name, List<FlightCase> cases,
                                           Func<FlightCase, AeroTuning, FlightResult> sim, ParamSet ps,
                                           AeroTuning basisTuning, int restarts, int seed, int lmIterations,
                                           string basisText)
        {
            FitStage stage = new FitStage();
            stage.Name = name;
            stage.BasisText = basisText;
            stage.Params = ps;
            stage.Basis = basisTuning;
            stage.Cases = cases;

            // The parameters are an edit applied on top of this stage's basis: v at its initial
            // values is the basis itself, so a fit starts where the game flies and moves out from
            // there, and what it returns is the edit the game is given.
            ResidualFunc f = delegate(double[] v)
            {
                AeroTuning edit = ps.TuningOf(v, AeroTuning.Identity());
                return Residuals.Of(cases, basisTuning.ComposedWith(edit), sim, FlightMetrics.All);
            };

            AeroTuning identityTuning = AeroTuning.Identity();
            stage.CostIdentity = Residuals.CostOf(Residuals.Of(cases, identityTuning, sim, FlightMetrics.All));
            stage.CostBasis = Residuals.CostOf(Residuals.Of(cases, basisTuning, sim, FlightMetrics.All));
            stage.MeanAbsErrorIdentity = MeanAbs(cases, sim, identityTuning);
            stage.MeanAbsErrorAfter = MeanAbs(cases, sim, basisTuning);

            FitResult r = Fitter.MultiStart(ps, f, restarts, seed, lmIterations);
            r.Tuning = ps.TuningOf(r.Values, AeroTuning.Identity());
            stage.Result = r;
            stage.CostFitted = r.Cost;
            stage.MeanAbsErrorFitted = MeanAbs(cases, sim, stage.Effective);
            stage.Notes.Add("on the bounds: " + Pinned(ps, r.Values));
            stage.Notes.Add(r.Method);
            stage.Notes.AddRange(r.Notes);
            stage.Notes.Add("evaluations of the flights: " + r.Evaluations);
            stage.Notes.Add("bounds " + ps.BoundsText());
            stage.Notes.Add("basis tuning: " + basisTuning);
            return stage;
        }

        /// <summary>Which numbers the fit pushed against their bound. A tune that wants more than
        /// the bounds allow is a fact a reader needs, not a silent truncation.</summary>
        public static string Pinned(ParamSet ps, double[] values)
        {
            List<string> at = new List<string>();
            for (int i = 0; i < ps.Items.Length; i++)
            {
                Param p = ps.Items[i];
                double tol = 1e-6 + p.Span * 1e-4;
                if (Math.Abs(values[i] - p.Hi) <= tol)
                    at.Add(p.Name + " at its upper " + p.Hi.ToString("0.###", CultureInfo.InvariantCulture));
                else if (Math.Abs(values[i] - p.Lo) <= tol)
                    at.Add(p.Name + " at its lower " + p.Lo.ToString("0.###", CultureInfo.InvariantCulture));
            }
            return at.Count == 0 ? "none" : string.Join(", ", at.ToArray());
        }

        /// <summary>Mean absolute error per metric in the units a person reads: metres and
        /// seconds. The cost the fit minimises is the same differences divided by their scale.</summary>
        public static Dictionary<string, double> MeanAbs(List<FlightCase> cases,
                                                         Func<FlightCase, AeroTuning, FlightResult> sim,
                                                         AeroTuning tuning)
        {
            Dictionary<string, double> outMap = new Dictionary<string, double>();
            foreach (FlightMetric m in FlightMetrics.All)
            {
                double sum = 0;
                int n = 0;
                foreach (FlightCase c in cases)
                {
                    double want = c.Target.Get(m);
                    if (m == FlightMetric.EndSpin && !c.Target.HasEndSpin) continue;
                    double got;
                    try { got = sim(c, tuning).Get(m); }
                    catch (Exception) { got = double.NaN; }
                    if (double.IsNaN(got) || double.IsNaN(want)) continue;
                    sum += Math.Abs(got - want);
                    n++;
                }
                outMap[FlightMetrics.Name(m)] = n == 0 ? double.NaN : sum / n;
            }
            // The trail, in the units it is read in: degrees of lean and metres of height at each
            // of the named times. A set of rows that states no trail reports nothing rather than
            // zero, because zero would read as a perfect match. One flight per case, not one per
            // kind: the three readings come off the same saved path.
            double[] tsum = new double[3];
            int[] tn = new int[3];
            foreach (FlightCase c in cases)
            {
                AttitudeTarget trail = c.Target.AttitudeOrNone();
                if (!trail.Has) continue;
                FlightResult r;
                try { r = sim(c, tuning); } catch (Exception) { r = null; }
                if (r == null) continue;
                for (int j = 0; j < trail.Count; j++)
                {
                    double roll, nose, height;
                    if (!r.SampleAt(trail.Time(j), out roll, out nose, out height)) continue;
                    double[] got = { roll, nose, height };
                    double[] want = { trail.Roll(j), trail.Nose(j), trail.Height(j) };
                    for (int kind = 0; kind < 3; kind++)
                    {
                        if (double.IsNaN(got[kind]) || double.IsNaN(want[kind])) continue;
                        tsum[kind] += Math.Abs(got[kind] - want[kind]);
                        tn[kind]++;
                    }
                }
            }
            for (int kind = 0; kind < 3; kind++)
                outMap[Residuals.AttitudeName(kind)] = tn[kind] == 0 ? double.NaN : tsum[kind] / tn[kind];
            return outMap;
        }
    }
}


