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

        /// <summary>The accepted class numbers a roster fit is fitted over, or null when the run fits
        /// from scratch. plans\tuned-flight-every-disc.md fits class tables from pooled rows, and the
        /// same plan forbids re-fitting the three discs already accepted at 5 m - which is the same
        /// prohibition as re-fitting the class tables those discs were fitted on, because a class with
        /// one thrown disc in round 6 *is* that disc's numbers. So a roster run hands the accepted file
        /// in: the classes it covers are kept as they were shipped, and only a class with no accepted
        /// table is fitted from that class's pooled rows. The report says which is which.</summary>
        public TuningFile ClassBasis;

        /// <summary>Per disc name, the correction its own rows were fitted for: two numbers, the turn
        /// and fade accelerations, on top of its class table. Three rows are twelve residuals and two
        /// parameters, which is a fit rather than a memorisation; ten numbers on three rows is what
        /// `MinTechForMoldTune` exists to stop.</summary>
        public readonly Dictionary<string, FitStage> TuneByDisc =
            new Dictionary<string, FitStage>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What a corrected disc's `[DiscName]` section of the file carries: its class table
        /// with its correction on top. A section replaces the base rather than multiplying it, so the
        /// section carries the ten numbers and not only the two that moved.</summary>
        public readonly Dictionary<string, AeroTuning> CorrectionSection =
            new Dictionary<string, AeroTuning>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Which mold type each corrected disc was corrected over, so the file and the report
        /// can say which class table a correction sits on.</summary>
        public readonly Dictionary<string, string> DiscClass =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The discs whose own rows reach `MinTechForMoldTune`, so their header moves the
        /// curve side as well as the two accelerations. They stay out of the law's points: the law
        /// answers the accelerations of a disc nobody threw from discs corrected on two numbers each,
        /// and a disc whose curves were fitted along with them is not that kind of answer.</summary>
        public readonly HashSet<string> FullDiscSections =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The transform fitted over the corrections: the two accelerations of a disc nobody
        /// threw, from its mold's own fields, with its terms chosen by leave-one-out.</summary>
        public LawRegression Law;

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

        /// <summary>The whole edit a corrected disc is given: its own section where it has one, its
        /// class's numbers where it does not. This is the name-first lookup the game uses.</summary>
        public AeroTuning ForDisc(string discName, string moldType)
        {
            AeroTuning s;
            if (!string.IsNullOrEmpty(discName) && CorrectionSection.TryGetValue(discName, out s) && s != null)
                return s;
            return CombinedFor(moldType);
        }

        /// The discs that got a correction of their own, by name.
        public List<string> CorrectedDiscs()
        {
            List<string> names = new List<string>(CorrectionSection.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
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
            DiscSpec spec = DiscSpec.ForMold(t.MoldType, t.MassKg, t.DiameterM)
                                      .WithMoldName(t.Disc ?? "");
            // The basis is a capture read for one class, the old shape; a tagged capture is the
            // probe's shape and wins over it for the molds it names.
            if (basis != null && basis.MoldClass == spec.MoldClass)
            {
                spec = spec.WithCurves(basis.Lift, basis.Drag, basis.Moment);
                spec.InertiaScale = basis.InertiaScale;
            }
            if (!string.IsNullOrEmpty(curveText) && CurveCapture.Covers(curveText, spec.MoldType, spec.MoldName))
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
                // The mold's name is in the key: two discs of one class can share mass, diameter,
                // turn and fade - the curve capture says Captain and Explorer do - and then share
                // one simulator, which would fly one disc on the other's captured curve block.
                string key = (c.Throw.Disc ?? "") + "|" + c.Throw.MoldType
                             + "|" + c.Throw.MassKg.ToString("0.000", CultureInfo.InvariantCulture)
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
            return Run(gameCases, techCases, basis, restarts, seed, lmIterations, skipCalibrate, wind,
                       progress, tuneParams, curveText, gameBias, null);
        }

        /// <summary>The run. With a `classBasis` file it is plans\tuned-flight-every-disc.md's roster
        /// fit: the accepted class tables are kept, a class with no accepted table is fitted on the
        /// rows its thrown discs pooled, each thrown disc is corrected by two numbers on its own three
        /// rows, and the law is regressed over those corrections. Without it the run is the round-6
        /// method unchanged: a calibration, one shared tune, and a section per mold with enough rows.
        ///
        /// Stage 1 is skipped in roster mode on purpose: the accepted file's numbers already carry the
        /// calibration they were fitted with, and putting a fresh calibration under them would double
        /// the correction and hand the game a disc nobody flew.</summary>
        public static TuningRun Run(List<FlightCase> gameCases, List<FlightCase> techCases,
                                    DiscSpec basis, int restarts, int seed, int lmIterations,
                                    bool skipCalibrate, Vec3 wind, Action<string> progress,
                                    ParamSet tuneParams, string curveText, GameTransfer gameBias,
                                    TuningFile classBasis)
        {
            TuningRun run = new TuningRun();
            run.GameCases = gameCases ?? new List<FlightCase>();
            run.TechCases = techCases ?? new List<FlightCase>();
            run.SpecBasis = basis;
            run.CurveText = curveText;
            run.GameBias = gameBias;
            run.ClassBasis = classBasis;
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

            if (run.GameCases.Count > 0 && !skipCalibrate && classBasis == null)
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
            else if (classBasis != null)
                run.Notes.Add("stage 1 not run: this is a roster fit over an accepted file, whose numbers already "
                              + "carry the calibration they were fitted with, and putting a fresh one under them "
                              + "would hand the game the correction twice");
            else
                run.Notes.Add("no game-engine flights given, so stage 1 was not run");

            // The roster fit: class tables where a class has no accepted table, a two-number
            // correction per thrown disc, and the law regressed over those corrections.
            if (classBasis != null)
            {
                FitClassTables(run, simGame, restarts, seed, lmIterations, tuneParams, progress);
                FitDiscCorrections(run, simGame, restarts, seed, lmIterations, progress);
                FitLaw(run, progress);
                return run;
            }

            if (run.TechCases.Count > 0 && classBasis == null)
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
                GameTransfer g = bias.For(c.Throw.Disc, c.Throw.MoldType);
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

        /// <summary>The fewest rows a disc needs for a correction of its own. Three is the roster's
        /// throw count per disc (plans\tuned-flight-every-disc.md): twelve residuals against two
        /// numbers. `MinTechForMoldTune` stays at six, because a full ten-number section on three rows
        /// is the memorisation that constant exists to stop.</summary>
        public const int MinTechForDiscCorrection = 3;

        /// <summary>The accepted class numbers for a mold type, or null when the file says nothing
        /// about it. The base is not an answer here: the base is what an untuned disc flies, and a
        /// class that only has the base is a class nobody has fitted.</summary>
        private static AeroTuning AcceptedFor(TuningFile file, string moldType)
        {
            if (file == null) return null;
            string t = (moldType ?? "").Trim();
            AeroTuning found;
            if (t.Length > 0 && file.Sections.TryGetValue(t, out found)) return found;
            if (file.Sections.TryGetValue(Molds.ClassOf(t).ToString(), out found)) return found;
            return null;
        }

        /// <summary>Group a disc's flights by its mold's name rather than its class: `Malm` and
        /// `Maverick` are two discs of one class, and a fit that reads them as one group puts one
        /// disc's answer on the other.</summary>
        private static Dictionary<string, List<FlightCase>> GroupsByDisc(List<FlightCase> cases)
        {
            Dictionary<string, List<FlightCase>> by = new Dictionary<string, List<FlightCase>>(StringComparer.OrdinalIgnoreCase);
            foreach (FlightCase c in cases)
            {
                string key = (c.Throw.Disc ?? "").Trim();
                if (key.Length == 0) key = c.Throw.Label;
                List<FlightCase> list;
                if (!by.TryGetValue(key, out list)) { list = new List<FlightCase>(); by[key] = list; }
                list.Add(c);
            }
            return by;
        }

        /// <summary>The class tables of a roster fit: kept where the accepted file has them, fitted
        /// from that class's pooled rows where it does not. Pooled rows are three throws per disc times
        /// however many discs of the class were thrown, which is enough for a class fit - and enough
        /// only of a class: two discs of one class share a curve asset and differ in their flight
        /// numbers, which is what a class table is for.</summary>
        private static void FitClassTables(TuningRun run,
                                           Func<FlightCase, AeroTuning, FlightResult> simGame,
                                           int restarts, int seed, int lmIterations,
                                           ParamSet tuneParams, Action<string> progress)
        {
            Dictionary<string, List<FlightCase>> techBy = GroupsByMold(run.TechCases);
            List<string> kept = new List<string>();
            List<string> fitted = new List<string>();
            List<string> bare = new List<string>();
            List<string> names = new List<string>(techBy.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string mold in names)
            {
                List<FlightCase> cases = techBy[mold];
                AeroTuning accepted = AcceptedFor(run.ClassBasis, mold);
                if (accepted != null)
                {
                    run.TuneSection[mold] = accepted;
                    kept.Add(mold + " (" + cases.Count + " flights)");
                    progress("  class " + mold + ": the accepted numbers are kept, fitted over "
                             + cases.Count + " of its flights");
                    continue;
                }
                if (cases.Count < MinTechForMoldTune)
                {
                    bare.Add(mold + " (" + cases.Count + " flights)");
                    progress("  class " + mold + ": no accepted table and " + cases.Count
                             + " flights, under " + MinTechForMoldTune + ", so its discs ride on the"
                             + " base or the law");
                    continue;
                }
                ParamSet ps = tuneParams ?? ParamSet.Fine();
                FitStage s = FitStageOf("class:" + mold, cases, simGame, ps, AeroTuning.Identity(),
                                        restarts, seed, lmIterations,
                                        "the game's own aerodynamics on " + CurvesText(run.CurveText)
                                        + ", fitted on " + cases.Count + " pooled flights of " + mold
                                        + (run.GameBias == null || run.GameBias.IsEmpty() ? ""
                                           : ", asked for the landing the shipped game is measured to give"));
                run.TuneByMold[mold] = s;
                if (s.Result != null && s.Result.Values != null)
                    run.TuneSection[mold] = ps.TuningOf(s.Result.Values, AeroTuning.Identity());
                fitted.Add(mold + " (" + cases.Count + " flights, " + DistinctDiscs(cases) + " discs)");
                progress("  class " + mold + ": fitted on " + cases.Count + " pooled flights"
                         + " - cost " + s.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + s.CostBasis.ToString("0.0000", CultureInfo.InvariantCulture)
                         + "  " + s.Result.Describe());
            }
            if (kept.Count > 0)
                run.Notes.Add("class tables kept as accepted, not re-fitted: " + string.Join(", ", kept.ToArray())
                              + " - plans\tuned-flight-every-disc.md forbids re-fitting an accepted disc, "
                              + "and a class whose only thrown disc was one of them is that disc's numbers");
            if (fitted.Count > 0)
                run.Notes.Add("class tables fitted from pooled rows: " + string.Join(", ", fitted.ToArray()));
            if (bare.Count > 0)
                run.Notes.Add("classes with no table of their own: " + string.Join(", ", bare.ToArray())
                              + " - their discs are covered by the law or by the base, and the report says which");
        }

        /// <summary>Each thrown disc's own two-number correction, fitted on its own rows over its
        /// class table. The acceleration whose flight number is 0 is left at the class number: a turn
        /// number of 0 multiplies the turn acceleration to nothing, so a fit on those rows would be
        /// choosing a number no flight of that disc exercises - the plan calls that out as a value that
        /// must not be quoted as tuned.</summary>
        private static void FitDiscCorrections(TuningRun run,
                                               Func<FlightCase, AeroTuning, FlightResult> simGame,
                                               int restarts, int seed, int lmIterations,
                                               Action<string> progress)
        {
            Dictionary<string, List<FlightCase>> byDisc = GroupsByDisc(run.TechCases);
            List<string> names = new List<string>(byDisc.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            List<string> done = new List<string>();
            List<string> short_ = new List<string>();
            foreach (string name in names)
            {
                List<FlightCase> cases = byDisc[name];
                string mold = (cases[0].Throw.MoldType ?? "").Trim();
                bool turn = false, fade = false;
                foreach (FlightCase c in cases)
                {
                    if (c.Throw.TurnNumber != 0) turn = true;
                    if (c.Throw.FadeNumber != 0) fade = true;
                }
                if (cases.Count < MinTechForDiscCorrection)
                {
                    short_.Add(name + " (" + cases.Count + " rows)");
                    continue;
                }
                if (!turn && !fade)
                {
                    short_.Add(name + " (both its turn and fade numbers are 0, so nothing to correct)");
                    continue;
                }
                AeroTuning basis = run.CombinedFor(mold);
                // Six rows of one disc is `MinTechForMoldTune`, the floor a full section may be
                // fitted on. A disc that needs more than its accelerations - one whose curve asset is
                // not its class's, which stage 0 sees in the captured blocks - reaches that floor by
                // being thrown more, not by a correction being widened.
                bool full = cases.Count >= MinTechForMoldTune;
                ParamSet ps = full ? ParamSet.Section(turn, fade) : ParamSet.Correction(turn, fade);
                FitStage s = FitStageOf("correction:" + name, cases, simGame, ps, basis,
                                        restarts, seed, lmIterations,
                        "the numbers of its class " + (mold.Length > 0 ? mold : "(none)") + ", on "
                                        + cases.Count + " of its own throws"
                                        + (full ? " - enough of them for its own curve-side numbers" : "")
                                        + (run.GameBias == null || run.GameBias.IsEmpty() ? ""
                                           : ", asked for the landing the shipped game is measured to give"));
                run.TuneByDisc[name] = s;
                if (s.Result != null && s.Result.Values != null)
                {
                    AeroTuning sec = basis.ComposedWith(ps.TuningOf(s.Result.Values, AeroTuning.Identity()));
                    // Spin bleed and transverse drag are replaced, not multiplied, by a tuning, so a
                    // composition with an identity would quietly reset them to the game's 0.02 and
                    // 0.05. A correction moves the two accelerations and nothing else, so the class's
                    // step numbers stay in its header; a section of its own fitted them and keeps them.
                    if (!full)
                    {
                        sec.SpinBleedRadPerStep = basis.SpinBleedRadPerStep;
                        sec.TransverseDragPerStep = basis.TransverseDragPerStep;
                    }
                    run.CorrectionSection[name] = sec;
                    run.DiscClass[name] = mold;
                    if (full) run.FullDiscSections.Add(name);
                    done.Add(name + " on " + mold + ": " + s.Result.Describe()
                             + (full ? " (a section of its own, " + cases.Count + " rows, curve side included)"
                                : (turn && fade ? ""
                                                 : " (only the number its rows exercise:"
                                                   + (turn ? " turn" : "") + (fade ? " fade" : "") + ")")));
                }
                progress("  " + name + ": " + (full ? "sectioned on " : "corrected on ") + cases.Count
                         + " throws over " + basis
                         + " - cost " + s.CostFitted.ToString("0.0000", CultureInfo.InvariantCulture)
                         + " from " + s.CostBasis.ToString("0.0000", CultureInfo.InvariantCulture)
                         + "  " + s.Result.Describe());
            }
            if (done.Count > 0)
                run.Notes.Add("discs corrected on their own rows, two numbers each: "
                              + string.Join("; ", done.ToArray()));
            if (run.FullDiscSections.Count > 0)
                run.Notes.Add("discs with a section of their own, fitted on " + MinTechForMoldTune
                              + " or more of their own rows: "
                              + string.Join(", ", new List<string>(run.FullDiscSections).ToArray())
                              + " - their curve-side numbers moved with their accelerations, so they"
                              + " are not points of the law");
            if (short_.Count > 0)
                run.Notes.Add("discs left without a correction: " + string.Join(", ", short_.ToArray())
                              + " - under " + MinTechForDiscCorrection + " clean rows of their own, or "
                              + "insensitive to both accelerations");
        }

        /// <summary>Regress the law over the discs that were corrected: each corrected disc's own two
        /// accelerations, against its mold's ratings, class and mass, with its terms chosen by
        /// leave-one-out.</summary>
        private static void FitLaw(TuningRun run, Action<string> progress)
        {
            Dictionary<string, List<FlightCase>> byDisc = GroupsByDisc(run.TechCases);
            List<LawPoint> points = new List<LawPoint>();
            foreach (string name in run.CorrectedDiscs())
            {
                if (run.FullDiscSections.Contains(name)) continue;
                AeroTuning sec;
                if (!run.CorrectionSection.TryGetValue(name, out sec) || sec == null) continue;
                List<FlightCase> cases;
                if (!byDisc.TryGetValue(name, out cases) || cases.Count == 0) continue;
                ThrowSetup t = cases[0].Throw;
                LawPoint p = new LawPoint
                {
                    Disc = name,
                    SpeedRating = t.SpeedRating,
                    TurnRating = t.TurnNumber,
                    FadeRating = t.FadeNumber,
                    MassKg = t.MassKg,
                    Class = Molds.ClassOf(t.MoldType),
                    TurnAccel = sec.TurnAccelPerTurnNumber,
                    FadeAccel = sec.FadeAccelPerFadeNumber,
                    TurnVisible = t.TurnNumber != 0,
                    FadeVisible = t.FadeNumber != 0,
                };
                points.Add(p);
            }
            run.Law = LawFitter.Fit(points);
            foreach (string n in run.Law.Notes) { progress("  " + n); run.Notes.Add(n); }
            if (run.Law.Law.HasTerms())
            {
                progress("  law: " + run.Law.Law);
                run.Notes.Add("the law as fitted: " + run.Law.Law
                              + "; held-out turn error " + R(run.Law.LooRmseTurn)
                              + ", held-out fade error " + R(run.Law.LooRmseFade)
                              + " m/s^2 per number");
            }
            else run.Notes.Add("no law was fitted, so an unthrown disc falls to the file's base");
        }

        private static string R(double v)
        {
            return double.IsNaN(v) ? "n/a" : v.ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// How many discs a group holds, by name - so a class note can say whether a table was fitted
        /// on one disc's throws or on several discs' own.
        private static int DistinctDiscs(List<FlightCase> cases)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FlightCase c in cases)
                if (!string.IsNullOrEmpty(c.Throw.Disc)) names.Add(c.Throw.Disc);
            return names.Count;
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


