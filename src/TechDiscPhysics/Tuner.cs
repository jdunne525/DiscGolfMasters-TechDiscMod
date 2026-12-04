// Tuner.cs - the two fits, and what each one says.
//
// Stage 1 calibrates the model against the game's own recorded flights: the presets in
// GameCurvePresets stand in for the disc's curve asset, and the ten numbers are moved until the
// simulation lands on the throws the game really made. That is what makes stage 2 mean anything,
// because the game's flights are the only thing in this repo that says how the shipped engine
// actually behaves, and the presets are a guess at the asset behind it. A --curves table of the
// flying disc's real curve keys puts the asset in place of that guess, and stage 1 then has
// nothing to correct: its numbers come back near 1 and 0, and the report says so. Nothing writes
// such a capture yet, which is why stage 1 is the correction that stands in for it.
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

        /// <summary>The edit the game is given: stage 2's answer, on top of identity.</summary>
        public AeroTuning Applied { get { return Tune == null ? null : Tune.Result.Tuning; } }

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
        /// <summary>The disc a case flies on, from its own mold, mass and diameter.</summary>
        public static DiscSpec SpecFor(ThrowSetup t, DiscSpec basis)
        {
            DiscSpec spec = DiscSpec.ForMold(t.MoldType, t.MassKg, t.DiameterM);
            // A captured curve table is read for one mold; it stands in for that mold class's
            // presets, which is all a run has when the probe wrote the flying disc's keys.
            if (basis != null && basis.MoldClass == spec.MoldClass)
            {
                spec = spec.WithCurves(basis.Lift, basis.Drag, basis.Moment);
                spec.InertiaScale = basis.InertiaScale;
            }
            return spec;
        }

        public static Func<FlightCase, AeroTuning, FlightResult> MakeSimulator(DiscSpec basis, Vec3 wind,
                                                                              double maxSec)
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
                    spec = SpecFor(c.Throw, basis);
                    spec.Turn = c.Throw.TurnNumber;
                    spec.Fade = c.Throw.FadeNumber;
                    cache[key] = spec;
                }
                double plane = c.Target.GroundBelowReleaseM;
                if (double.IsNaN(plane)) plane = 0;
                return FlightEngine.Simulate(c.Throw, spec, tuning, wind, plane, maxSec);
            };
        }

        public static TuningRun Run(List<FlightCase> gameCases, List<FlightCase> techCases,
                                    DiscSpec basis, int restarts, int seed, int lmIterations,
                                    bool skipCalibrate, Vec3 wind, Action<string> progress,
                                    ParamSet tuneParams)
        {
            TuningRun run = new TuningRun();
            run.GameCases = gameCases ?? new List<FlightCase>();
            run.TechCases = techCases ?? new List<FlightCase>();
            run.SpecBasis = basis;
            if (progress == null) progress = delegate(string s) { };

            Func<FlightCase, AeroTuning, FlightResult> sim = MakeSimulator(basis, wind, 20.0);

            if (run.GameCases.Count > 0 && !skipCalibrate)
            {
                progress("stage 1: calibrating the model on " + run.GameCases.Count + " game flights");
                run.Calibrate = FitStageOf("calibrate", run.GameCases, sim, ParamSet.Coarse(),
                                           AeroTuning.Identity(), restarts, seed, lmIterations,
                                           "the game's own aerodynamics (preset curves, game step)");
                progress("  cost " + run.Calibrate.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + run.Calibrate.CostIdentity.ToString("0.0000", CultureInfo.InvariantCulture));
                progress("  " + run.Calibrate.Result.Describe());
            }
            else if (skipCalibrate)
                run.Notes.Add("stage 1 skipped (--no-calibrate): the tune is fitted directly on the preset curves");
            else
                run.Notes.Add("no game-engine flights given, so stage 1 was not run");

            if (run.TechCases.Count > 0)
            {
                AeroTuning basisTuning = run.Calibrate == null ? AeroTuning.Identity() : run.Calibrate.Result.Tuning;
                progress("stage 2: tuning on " + run.TechCases.Count + " TechDisc flights, wind "
                         + (wind.Length() < 1e-9 ? "zero" : wind.ToString()));
                run.Tune = FitStageOf("tune", run.TechCases, sim, tuneParams ?? ParamSet.Fine(), basisTuning,
                                      restarts, seed, lmIterations,
                                      (run.Calibrate == null ? "the game's own aerodynamics"
                                                             : "the game's aerodynamics as calibrated on its own flights"));
                progress("  cost " + run.Tune.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + run.Tune.CostBasis.ToString("0.0000", CultureInfo.InvariantCulture));
                progress("  " + run.Tune.Result.Describe());
            }
            else
                run.Notes.Add("no TechDisc flights given, so the tune (stage 2) was not run");

            return run;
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
            return outMap;
        }
    }
}


