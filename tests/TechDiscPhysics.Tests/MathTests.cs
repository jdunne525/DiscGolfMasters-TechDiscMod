// MathTests.cs - the arithmetic under the flight: curves, frames, tuning numbers, and the fitter.
//
// These are the parts a wrong sign would ruin quietly. A curve that is not a cubic Hermite reads
// a coefficient nobody drew; a frame that is not the transpose of its inverse reads the angle of
// attack on the wrong axis; a tuning whose inverse is not its inverse tunes a disc twice.

using System;
using System.Collections.Generic;
using TechDiscPhysics;
using Xunit;

namespace TechDiscPhysics.Tests
{
    public class CurveTests
    {
        [Fact]
        public void CurveHoldsItsEndValuesOutsideItsKeys()
        {
            AeroCurve c = new AeroCurve(new[] { -1.0, 0.0, 1.0 }, new[] { 0.2, 0.5, 0.9 });
            Assert.Equal(0.2, c.Evaluate(-5.0), 9);
            Assert.Equal(0.9, c.Evaluate(5.0), 9);
            Assert.Equal(0.5, c.Evaluate(0.0), 9);
        }

        [Fact]
        public void CurvePassesThroughEveryKey()
        {
            double[] angles = GameCurvePresets.Angles;
            AeroCurve cl = GameCurvePresets.Lift(MoldClass.Driver);
            for (int i = 0; i < angles.Length; i++)
                Assert.Equal(GameCurvePresets.DriverCl[i], cl.Evaluate(angles[i]), 6);
        }

        [Fact]
        public void CurveIsAHermiteBetweenItsKeys()
        {
            // Two keys with values 0 and 1 over a unit span: the Hermite through them with a
            // tangent of 1 at each end is t at the ends and s(1-t)*2*t + t^3 in the middle.
            AeroCurve c = new AeroCurve(new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 });
            double t = 0.4;
            double want = (2 * t * t * t - 3 * t * t + 1) * 0.0 + (t * t * t - 2 * t * t + t) * 1.0
                          + (-2 * t * t * t + 3 * t * t) * 1.0 + (t * t * t - t * t) * 1.0;
            Assert.Equal(want, c.Evaluate(t), 9);
        }

        [Fact]
        public void DriverCurveReadsLessLiftAtANegativeAngleThanAtZero()
        {
            AeroCurve cl = GameCurvePresets.Lift(MoldClass.Driver);
            Assert.True(cl.Evaluate(-0.05) < cl.Evaluate(0.0));
            Assert.True(cl.Evaluate(0.1) > cl.Evaluate(0.0));
        }

        [Fact]
        public void CurveRefusesUnsortedKeys()
        {
            Assert.Throws<ArgumentException>(
                () => new AeroCurve(new[] { 0.0, -1.0, 1.0 }, new[] { 0.0, 0.1, 0.2 }));
        }

        [Fact]
        public void MoldInertiaFollowsTheShippedConstants()
        {
            double jxy, jz;
            Molds.Inertia("DistanceDriver", out jxy, out jz);
            Assert.Equal(0.00386, jxy, 6);
            Assert.Equal(0.0077, jz, 6);
            Molds.Inertia("Midrange", out jxy, out jz);
            Assert.Equal(0.00406, jxy, 6);
            Assert.Equal(0.00815, jz, 6);
            Molds.Inertia("Putter", out jxy, out jz);
            Assert.Equal(0.00423, jxy, 6);
            Assert.Equal(0.00846, jz, 6);
        }

        [Fact]
        public void InertiaTensorCarriesTheMassAsTheGameWritesIt()
        {
            DiscSpec d = DiscSpec.ForMold("DistanceDriver", 0.175, 0.210);
            Assert.Equal(0.00386 * 0.175, d.ITransverse, 9);
            Assert.Equal(0.0077 * 0.175, d.IUp, 9);
            Assert.True(d.IUp > d.ITransverse);   // a disc is harder to roll than to spin
            Assert.Equal(0.210 * 0.210 * Math.PI / 4.0, d.AreaM2, 9);
        }
    }

    public class FrameTests
    {
        [Fact]
        public void GroundDiscAndDiscGroundAreEachOther()
        {
            Mat3 a = Mat3.GroundDisc(0.3, -0.2, 0.1);
            Mat3 b = Mat3.DiscGround(0.3, -0.2, 0.1);
            Mat3 identity = a.Multiply(b);
            Assert.Equal(1.0, identity.M00, 9);
            Assert.Equal(0.0, identity.M01, 9);
            Assert.Equal(0.0, identity.M02, 9);
            Assert.Equal(0.0, identity.M10, 9);
            Assert.Equal(1.0, identity.M11, 9);
            Assert.Equal(0.0, identity.M12, 9);
            Assert.Equal(0.0, identity.M20, 9);
            Assert.Equal(0.0, identity.M21, 9);
            Assert.Equal(1.0, identity.M22, 9);
        }

        [Fact]
        public void SlipWindAndWindSlipAreEachOther()
        {
            Mat3 a = Mat3.SlipWind(0.4);
            Mat3 b = Mat3.WindSlip(0.4);
            Vec3 v = new Vec3(1.0, 2.0, 3.0);
            Vec3 back = b.Multiply(a.Multiply(v));
            Assert.Equal(v.X, back.X, 9);
            Assert.Equal(v.Y, back.Y, 9);
            Assert.Equal(v.Z, back.Z, 9);
        }

        [Fact]
        public void SlipFrameTurnsAboutTheSpinAxisOnly()
        {
            // The disc's own up is unchanged by the slip frame: the slip frame is the disc frame
            // yawed about its spin axis, so the z row stays (0,0,1).
            Mat3 s = Mat3.DiscSlip(0.7);
            Assert.Equal(0.0, s.M20, 9);
            Assert.Equal(0.0, s.M21, 9);
            Assert.Equal(1.0, s.M22, 9);
        }

        [Fact]
        public void GroundFrameHasItsYToTheThrowersLeft()
        {
            // T.ToUnityCoord(v) = (v.x, v.z, v.y) is the shipped map, so the ground frame's y is
            // Unity's z (the thrower's left, since Unity's +z is left of a +x-forward throw) and
            // the reported right is the negation of y.
            Assert.Equal(-2.0, FlightEngine.RightOf(new Vec3(10, 2, 1)), 9);
            Assert.Equal(2.0, FlightEngine.RightOf(new Vec3(10, -2, 1)), 9);
        }
    }

    public class TuningTests
    {
        [Fact]
        public void IdentityIsTheGameAsItFliesToday()
        {
            AeroTuning t = AeroTuning.Identity();
            Assert.True(t.IsIdentity());
            double key = 0.05235987756;   // the eleventh key of all three curves
            Assert.Equal(0.25, t.LiftAt(key, GameCurvePresets.Lift(MoldClass.Driver)), 6);
            Assert.Equal(0.073, t.DragAt(key, GameCurvePresets.Drag(MoldClass.Driver)), 6);
            Assert.Equal(-0.004, t.MomentAt(key, GameCurvePresets.Moment(MoldClass.Driver)), 6);
        }

        [Fact]
        public void CfgRoundTripsEveryNumber()
        {
            AeroTuning t = new AeroTuning
            {
                LiftScale = 0.8, DragScale = 1.2, MomentScale = 0.4, MomentOffset = 0.002,
                AoaOffsetDeg = 3.5, SpinBleedRadPerStep = 0.01, TransverseDragPerStep = 0.11,
                InertiaScale = 2.0, TurnAccelPerTurnNumber = 1.7, FadeAccelPerFadeNumber = 0.6,
            };
            List<string> problems;
            AeroTuning back = AeroTuning.FromCfg(t.ToCfg(), out problems);
            Assert.Empty(problems);
            Assert.Equal(t.LiftScale, back.LiftScale, 6);
            Assert.Equal(t.DragScale, back.DragScale, 6);
            Assert.Equal(t.MomentScale, back.MomentScale, 6);
            Assert.Equal(t.MomentOffset, back.MomentOffset, 6);
            Assert.Equal(t.AoaOffsetDeg, back.AoaOffsetDeg, 6);
            Assert.Equal(t.SpinBleedRadPerStep, back.SpinBleedRadPerStep, 6);
            Assert.Equal(t.TransverseDragPerStep, back.TransverseDragPerStep, 6);
            Assert.Equal(t.InertiaScale, back.InertiaScale, 6);
            Assert.Equal(t.TurnAccelPerTurnNumber, back.TurnAccelPerTurnNumber, 6);
            Assert.Equal(t.FadeAccelPerFadeNumber, back.FadeAccelPerFadeNumber, 6);
        }

        [Fact]
        public void CfgLeavesTheGameAloneOnANumberItCannotReadAndSaysSo()
        {
            List<string> problems;
            AeroTuning t = AeroTuning.FromCfg("liftScale=0.9\nmomentOffset=nonsense\nbogus=1\n", out problems);
            Assert.Equal(0.9, t.LiftScale, 6);
            Assert.Equal(1.0, t.MomentScale, 6);
            Assert.Equal(2, problems.Count);
        }

        [Fact]
        public void MissingKeysKeepTheGamesOwnValues()
        {
            List<string> problems;
            AeroTuning t = AeroTuning.FromCfg("# nothing here\ndragScale=2\n", out problems);
            Assert.Empty(problems);
            Assert.Equal(2.0, t.DragScale, 6);
            Assert.Equal(1.0, t.LiftScale, 6);
            Assert.Equal(0.02, t.SpinBleedRadPerStep, 9);
            Assert.Equal(0.05, t.TransverseDragPerStep, 9);
        }

        [Fact]
        public void SpinBleedIsAcceptedPerSecondAsTheShippedConstantNamesIt()
        {
            List<string> problems;
            AeroTuning t = AeroTuning.FromCfg("spinBleedRadPerSec=1\n", out problems);
            Assert.Empty(problems);
            Assert.Equal(0.02, t.SpinBleedRadPerStep, 9);   // 1 rad/s at the 0.02 s step
        }

        [Fact]
        public void ComposeMultipliesTheCurveScalesAndShiftsTheMomentOffset()
        {
            AeroTuning a = new AeroTuning { LiftScale = 2.0, MomentScale = 3.0, MomentOffset = 0.1 };
            AeroTuning b = new AeroTuning { LiftScale = 0.5, MomentScale = 2.0, MomentOffset = 0.2 };
            AeroTuning c = a.ComposedWith(b);
            Assert.Equal(1.0, c.LiftScale, 9);
            Assert.Equal(6.0, c.MomentScale, 9);
            // a's offset is scaled by b's scale before b's offset is added: the order the game's
            // own CurveEdit applies them.
            Assert.Equal(0.4, c.MomentOffset, 9);
        }

        [Fact]
        public void ComposeReplacesTheStepAmountsAndAddsTheTurnAndFadeTerms()
        {
            AeroTuning a = new AeroTuning { SpinBleedRadPerStep = 0.03, TransverseDragPerStep = 0.2,
                                            TurnAccelPerTurnNumber = 1.0 };
            AeroTuning b = new AeroTuning { SpinBleedRadPerStep = 0.01, TransverseDragPerStep = 0.05,
                                            TurnAccelPerTurnNumber = 2.0 };
            AeroTuning c = a.ComposedWith(b);
            Assert.Equal(0.01, c.SpinBleedRadPerStep, 9);
            Assert.Equal(0.05, c.TransverseDragPerStep, 9);
            Assert.Equal(3.0, c.TurnAccelPerTurnNumber, 9);
        }

        [Fact]
        public void InverseUndoesACurveEdit()
        {
            AeroTuning t = new AeroTuning { LiftScale = 0.7, DragScale = 1.4, MomentScale = 0.5,
                                            MomentOffset = 0.003, AoaOffsetDeg = 4.0, InertiaScale = 3.0 };
            AeroTuning back = t.ComposedWith(t.Inverse());
            Assert.True(back.IsIdentity() || Math.Abs(back.LiftScale - 1.0) < 1e-9);
            Assert.Equal(1.0, back.LiftScale, 9);
            Assert.Equal(1.0, back.DragScale, 9);
            Assert.Equal(1.0, back.MomentScale, 9);
            Assert.Equal(0.0, back.MomentOffset, 9);
            Assert.Equal(0.0, back.AoaOffsetDeg, 9);
            Assert.Equal(1.0, back.InertiaScale, 9);
        }
    }

    public class FitterTests
    {
        [Fact]
        public void LinearSolverSolvesASmallSystem()
        {
            double[,] a = { { 2, 1 }, { 1, 3 } };
            double[] b = { 5, 10 };
            double[] x;
            Assert.True(Fitter.Solve(a, b, out x));
            Assert.Equal(1.0, x[0], 9);
            Assert.Equal(3.0, x[1], 9);
        }

        [Fact]
        public void LinearSolverRefusesASingularMatrix()
        {
            double[,] a = { { 1, 2 }, { 2, 4 } };
            double[] x;
            Assert.False(Fitter.Solve(a, new[] { 1.0, 2.0 }, out x));
        }

        [Fact]
        public void LevenbergMarquardtSolvesAConsistentSystemToItsRoot()
        {
            // Three residuals of one parameter that agree on p = 2: the cost there is 0, and a
            // Gauss-Newton step on a linear residual lands on it in one step.
            ParamSet ps = new ParamSet(new Param("p", -5.0, 5.0, 0.0));
            int evals;
            FitResult r = Fitter.LevenbergMarquardt(ps, new[] { 0.0 },
                delegate(double[] v)
                {
                    double p = v[0];
                    return new[] { p - 2.0, 2 * p - 4.0, 3 * p - 6.0 };
                }, 30, out evals);
            Assert.Equal(2.0, r.Values[0], 4);
            Assert.True(r.Cost < 1e-6, "cost " + r.Cost);
        }

        [Fact]
        public void LevenbergMarquardtFindsTheCompromiseOfAnInconsistentSystem()
        {
            // No p makes these three zero, which is what a fit to measured flights is: several
            // throws that cannot all be met. The least-squares answer of 2p-3, p+1 and 4p-8 is
            // p = 74/42, from 42p - 74 = 0, and its cost is the residual left over.
            ParamSet ps = new ParamSet(new Param("p", -5.0, 5.0, 0.0));
            int evals;
            FitResult r = Fitter.LevenbergMarquardt(ps, new[] { 0.0 },
                delegate(double[] v)
                {
                    double p = v[0];
                    return new[] { 2 * p - 3, p + 1, 4 * p - 8 };
                }, 30, out evals);
            Assert.Equal(74.0 / 42.0, r.Values[0], 4);
            double p = 74.0 / 42.0;
            Assert.Equal((2 * p - 3) * (2 * p - 3) + (p + 1) * (p + 1) + (4 * p - 8) * (4 * p - 8),
                         r.Cost, 3);
        }

        [Fact]
        public void PatternSearchFindsASmoothMinimumWithoutADerivative()
        {
            ParamSet ps = new ParamSet(new Param("p", -4.0, 4.0, -3.0));
            int evals;
            FitResult r = Fitter.PatternSearch(ps, new[] { -3.0 },
                delegate(double[] v) { return new[] { v[0] - 1.7 }; }, 80, 0.2, out evals);
            Assert.Equal(1.7, r.Values[0], 2);
        }

        [Fact]
        public void FitNeverLeavesItsBounds()
        {
            ParamSet ps = new ParamSet(new Param("p", 0.0, 1.0, 0.5));
            int evals;
            // The minimum of this residual is outside the bound, so the answer must sit on it.
            FitResult r = Fitter.LevenbergMarquardt(ps, new[] { 0.5 },
                delegate(double[] v) { return new[] { v[0] - 10.0 }; }, 30, out evals);
            Assert.Equal(1.0, r.Values[0], 6);
        }

        [Fact]
        public void MultiStartSaysWhichStartsItTried()
        {
            ParamSet ps = new ParamSet(new Param("p", 0.0, 2.0, 1.0));
            FitResult r = Fitter.MultiStart(ps, delegate(double[] v) { return new[] { v[0] - 1.25 }; },
                                            2, 7, 20);
            Assert.Equal(1.25, r.Values[0], 2);
            string notes = string.Join(" ", r.Notes.ToArray());
            Assert.Contains("starts tried: 3", notes);
            Assert.Contains("second best cost", notes);
        }

        [Fact]
        public void ResidualsAreNormalisedByTheQuantityTheyMeasure()
        {
            // A 15 m carry error and a 15 m sideways error are asked for equally. Carry used to be
            // normalised by 60 and sideways by 15, which made a metre of carry a quarter of a metre
            // sideways to the cost and let the fit spend carry to buy the line; the acceptance test
            // (plans\tuned-flight-within-5m.md) asks for the same number of metres of each.
            Assert.Equal(Residuals.Scale(FlightMetric.Right), Residuals.Scale(FlightMetric.Carry), 9);
            Assert.Equal(1.0, 15.0 / Residuals.Scale(FlightMetric.Right), 9);
            Assert.Equal(1.0, 5.0 / Residuals.Scale(FlightMetric.Apex), 9);
        }

        [Fact]
        public void ResidualsTreatANumberThatIsNotANumberAsWrongRatherThanAsACrash()
        {
            // A tuning that cannot produce a flight must read as a bad tuning rather than throw:
            // the fitter spends every evaluation inside this function.
            FlightCase c = Case();
            Func<FlightCase, AeroTuning, FlightResult> sim =
                delegate(FlightCase x, AeroTuning t)
                {
                    return new FlightResult
                    {
                        CarryM = double.NaN, RightM = double.NaN,
                        ApexAboveReleaseM = double.NaN, EndSec = double.NaN,
                    };
                };
            double[] r = Residuals.Of(new[] { c }, AeroTuning.Identity(), sim, FlightMetrics.All);
            Assert.Equal(Residuals.SlotsPerCase(FlightMetrics.All), r.Length);
            // The four end numbers of a flight that produced no numbers are wrong. The trail slots
            // of a row that states no trail are nothing to score, and a fit that paid 100 for them
            // would score every game row as broken.
            for (int j = 0; j < FlightMetrics.All.Length; j++)
                Assert.Equal(Residuals.BadResidual, r[j], 6);
            for (int k = FlightMetrics.All.Length; k < r.Length; k++)
                Assert.Equal(0.0, r[k], 6);
        }

        [Fact]
        public void ResidualsTreatATuningThatThrowsAsWrongToo()
        {
            FlightCase c = Case();
            // With a trail stated, so the slots that read the flight part way through are scored
            // too: a simulator that cannot fly the disc cannot say what it was leaning either, and
            // a fit that read a missing flight as a perfect attitude would stop matching the trail.
            AttitudeTarget trail = new AttitudeTarget();
            trail.Add(0.5, 10.0, 5.0, 1.0);
            c.Target.Attitude = trail;
            Func<FlightCase, AeroTuning, FlightResult> sim =
                delegate(FlightCase x, AeroTuning t) { throw new InvalidOperationException("a bad tuning"); };
            double[] r = Residuals.Of(new[] { c }, AeroTuning.Identity(), sim, FlightMetrics.All);
            // Everything that had a flight to read is wrong; the readings the row does not state
            // stay nothing to score. The slots are laid out kind first: reading j of the roll
            // block, then of the nose block, then of the height block.
            for (int j = 0; j < FlightMetrics.All.Length; j++)
                Assert.Equal(Residuals.BadResidual, r[j], 6);
            for (int kind = 0; kind < 3; kind++)
                Assert.Equal(Residuals.BadResidual,
                             r[FlightMetrics.All.Length + kind * Residuals.AttitudeSamples], 6);
            for (int k = 0; k < Residuals.AttitudeSlots; k++)
            {
                if (Residuals.AttitudeIndex(k) == 0) continue;
                Assert.Equal(0.0, r[FlightMetrics.All.Length + k], 6);
            }
        }

        [Fact]
        public void ATrailIsScoredAtTheTimesTheRowNamesAndNotAtTheFlightsOwnEnd()
        {
            // One reading at 1.0 s. The flight's own samples are at 0.5 s and 1.5 s, so what it was
            // leaning at the named time is the midpoint of the two, and each of the three readings
            // is paid by its own scale - 10 degrees of lean, 3 metres of height.
            FlightCase c = Case();
            AttitudeTarget trail = new AttitudeTarget();
            trail.Add(1.0, 10.0, 0.0, 0.0);
            c.Target.Attitude = trail;
            Func<FlightCase, AeroTuning, FlightResult> sim = delegate(FlightCase x, AeroTuning t)
            {
                FlightResult r = new FlightResult
                {
                    CarryM = 60.0, RightM = 5.0, ApexAboveReleaseM = 3.0, EndSec = 2.0,
                };
                r.Path.Add(new FlightSample { TimeSec = 0.5, RollDeg = 10.0, NoseDeg = 0.0, HeightM = 0.0 });
                r.Path.Add(new FlightSample { TimeSec = 1.5, RollDeg = 30.0, NoseDeg = 10.0, HeightM = 4.0 });
                return r;
            };
            double[] r = Residuals.Of(new[] { c }, AeroTuning.Identity(), sim, FlightMetrics.All);
            double roll = r[FlightMetrics.All.Length + 0];
            double nose = r[FlightMetrics.All.Length + Residuals.AttitudeSamples];
            double height = r[FlightMetrics.All.Length + 2 * Residuals.AttitudeSamples];
            Assert.Equal((20.0 - 10.0) / Residuals.AttitudeScale(0) * Math.Sqrt(Residuals.AttitudeWeight(0)),
                         roll, 6);
            Assert.Equal((5.0 - 0.0) / Residuals.AttitudeScale(1) * Math.Sqrt(Residuals.AttitudeWeight(1)),
                         nose, 6);
            Assert.Equal((2.0 - 0.0) / Residuals.AttitudeScale(2) * Math.Sqrt(Residuals.AttitudeWeight(2)),
                         height, 6);
            // The trail counts, but under the lie: the acceptance test is the landing, and the
            // plan names the trail as the way to it, not as a second test to pass.
            Assert.True(Residuals.AttitudeWeight(0) < Residuals.Weight(FlightMetric.Carry));
            Assert.True(Residuals.AttitudeWeight(0) > Residuals.Weight(FlightMetric.Apex));
        }

        [Fact]
        public void AFlightThatLandedBeforeTheTimeNamedSaysWhatItMetTheGroundWith()
        {
            FlightResult r = new FlightResult();
            r.Path.Add(new FlightSample { TimeSec = 0.0, RollDeg = 5.0, NoseDeg = 8.0, HeightM = 0.0 });
            r.Path.Add(new FlightSample { TimeSec = 1.0, RollDeg = 25.0, NoseDeg = 12.0, HeightM = -1.5 });
            double roll, nose, height;
            Assert.True(r.SampleAt(0.5, out roll, out nose, out height));
            Assert.Equal(15.0, roll, 6);
            Assert.Equal(10.0, nose, 6);
            Assert.Equal(-0.75, height, 6);
            // Past the last step the answer is the last step: a disc that has landed keeps the
            // attitude it landed with, and a flight that is not there yet has nothing to say.
            Assert.True(r.SampleAt(9.0, out roll, out nose, out height));
            Assert.Equal(25.0, roll, 6);
            Assert.Equal(12.0, nose, 6);
            Assert.Equal(-1.5, height, 6);
            Assert.False(new FlightResult().SampleAt(0.1, out roll, out nose, out height));
        }

        [Fact]
        public void TheTrailMeansSayWhichOfTheThreeTheyAre()
        {
            // The three readings of a trail are reported in their own units, so the nose line must
            // carry the nose degrees and the height line the metres - a loop that counted the slots
            // instead of the kinds once read the height twice and printed the nose error in metres.
            FlightCase c = Case();
            AttitudeTarget trail = new AttitudeTarget();
            trail.Add(1.0, 0.0, 0.0, 0.0);
            c.Target.Attitude = trail;
            Func<FlightCase, AeroTuning, FlightResult> sim = delegate(FlightCase x, AeroTuning t)
            {
                FlightResult r = new FlightResult
                {
                    CarryM = 90.0, RightM = -14.0, ApexAboveReleaseM = 5.6, EndSec = 5.8,
                };
                r.Path.Add(new FlightSample { TimeSec = 1.0, RollDeg = 0.0, NoseDeg = 20.0, HeightM = 3.0 });
                return r;
            };
            Dictionary<string, double> mean = Tuner.MeanAbs(new List<FlightCase> { c }, sim, AeroTuning.Identity());
            Assert.Equal(0.0, mean[Residuals.AttitudeName(0)], 6);
            Assert.Equal(20.0, mean[Residuals.AttitudeName(1)], 6);
            Assert.Equal(3.0, mean[Residuals.AttitudeName(2)], 6);
        }

        [Fact]
        public void TheFaceNormalOfASavedPathReadsBackTheReleaseThatWasThrown()
        {
            // tools\techdisc-flights.py turns the answer's quaternion into the tuner's roll and
            // nose. Its arithmetic is here so the sign can be held: the answer's frame has y to
            // the thrower's RIGHT and this model's ground frame has y to the thrower's left, so
            // the sideways term is negated on the way across, and the two are otherwise the
            // model's own reading of the disc's face normal.
            //
            // The quaternions the server sent for the two mirrored releases of one throw, read out
            // of the answers on disk (analysis\flight-comparison\data\techdisc-flights\CAP-05.json
            // and CAP-06.json, each at t = 0): 55 mph, launch 8, nose 0, one asked at
            // `hyzerAngle +10` and the other at `-10`.
            double w = 0.99377, z = 0.00608;
            double nx = 2 * w * (-0.06949) + 2 * z * 0.08694;
            double ny = -2 * w * 0.08694 + 2 * z * (-0.06949);
            double nz = 1 - 2 * (0.08694 * 0.08694 + 0.06949 * 0.06949);
            double norm = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            double roll = Math.Atan2(-ny / norm, nz / norm) * 180.0 / Math.PI;
            double nose = -Math.Asin(Math.Max(-1.0, Math.Min(1.0, nx / norm))) * 180.0 / Math.PI;
            Assert.Equal(10.09, roll, 1);
            Assert.Equal(7.88, nose, 1);
            // And the mirror of it, from CAP-05's own quaternion rather than from flipping two
            // signs by hand: the -10 release leans the other way by the same amount and holds the
            // same nose, which is what says the negation belongs to the frame and not to a
            // preference. A sign read the other way would have the fit pulling every tuned disc
            // toward the wrong side of the line.
            double mx = -0.08694, mz = -0.00608;
            double mnx = 2 * w * (-0.06949) + 2 * mz * mx;
            double mny = -2 * w * mx + 2 * mz * (-0.06949);
            double mnz = 1 - 2 * (mx * mx + 0.06949 * 0.06949);
            double mnorm = Math.Sqrt(mnx * mnx + mny * mny + mnz * mnz);
            double mirrorRoll = Math.Atan2(-mny / mnorm, mnz / mnorm) * 180.0 / Math.PI;
            double mirrorNose = -Math.Asin(Math.Max(-1.0, Math.Min(1.0, mnx / mnorm))) * 180.0 / Math.PI;
            Assert.Equal(-10.09, mirrorRoll, 1);
            Assert.Equal(7.88, mirrorNose, 1);
        }

        [Fact]
        public void ATuningFileGivesEachMoldItsOwnSection()
        {
            // One set of ten numbers cannot hold a distance driver, a fairway driver and a
            // midrange inside 5 m of TechDisc's flight, so tuned-flight.cfg carries a section per
            // mold. A reader that took the last section would fly a Captain on the Midrange's
            // numbers, which is the bug the tuner's `trail` and `throw` commands had.
            List<string> problems;
            TuningFile f = TuningFile.FromCfg(
                "liftScale=1.5\n[DistanceDriver]\nliftScale=1.1\n[FairwayDriver]\nliftScale=1.2\n[Midrange]\nliftScale=1.3\n",
                out problems);
            Assert.Empty(problems);
            Assert.Equal(3, f.Sections.Count);
            Assert.Equal(1.5, f.Base.LiftScale, 9);
            Assert.Equal(1.1, f.For("DistanceDriver").LiftScale, 9);
            Assert.Equal(1.2, f.For("FairwayDriver").LiftScale, 9);
            Assert.Equal(1.3, f.For("Midrange").LiftScale, 9);
            // A mold with no section of its own takes the base.
            Assert.Equal(1.5, f.For("UnknownMold").LiftScale, 9);
            Assert.True(f.Changes("DistanceDriver"));
            // A [Driver] header is the class, so a mold type nobody named by itself is still
            // driven by the driver's numbers.
            TuningFile byClass = TuningFile.FromCfg("liftScale=1.5\n[Driver]\nliftScale=1.1\n", out problems);
            Assert.Empty(problems);
            Assert.Equal(1.1, byClass.For("DistanceDriver").LiftScale, 9);
            Assert.Equal(1.1, byClass.For("A Mold Nobody Named").LiftScale, 9);
            Assert.Equal(1.5, byClass.For("Putter").LiftScale, 9);
            Assert.False(TuningFile.FromCfg("liftScale=1\ndragScale=1\nmomentScale=1\nmomentOffset=0\naoaOffsetDeg=0\nspinBleedRadPerStep=0.02\ntransverseDragPerStep=0.05\ninertiaScale=1\nturnAccelPerTurnNumber=0\nfadeAccelPerFadeNumber=0\n",
                                            out problems).Changes("DistanceDriver"));
        }

        [Fact]
        public void TheGameTransferShiftsTheModelsLandingOntoTheGamesFirstTouch()
        {
            // The metres between the model's landing and the shipped disc's first touch, measured
            // per mold (GameTransfer.cs). The game touching 2 m short of the model is a transfer of
            // -2 m, and the model read as the game answers it lands 2 m shorter.
            List<string> problems;
            GameTransfer bias = GameTransfer.FromCsv(
                "# comment\nmoldType,carryM,rightM\nDistanceDriver,-2.5,-0.2\nMidrange,-1.0,0.4\n",
                out problems);
            Assert.Empty(problems);
            Assert.Equal(2, bias.Count);
            Assert.Equal(-2.5, bias.For("DistanceDriver").CarryM, 9);
            Assert.Equal(-0.2, bias.For("DistanceDriver").RightM, 9);
            Assert.Equal(-1.0, bias.For("Midrange").CarryM, 9);
            // A mold with no measurement of its own is left alone rather than given another
            // mold's ground: a putter on a flat fairway is not a distance driver on this hole.
            Assert.Equal(0.0, bias.For("Putter").CarryM, 9);
            Assert.Equal(0.0, bias.For("Putter").RightM, 9);
            Assert.True(new GameTransfer().IsEmpty());
            Assert.False(bias.IsEmpty());

            FlightCase c = Case();
            Func<FlightCase, AeroTuning, FlightResult> sim =
                delegate(FlightCase x, AeroTuning t) { return new FlightResult { CarryM = 90.0, RightM = 5.0, EndSec = 5.0 }; };
            FlightResult shifted = Tuner.WithGameTransfer(sim, bias)(c, AeroTuning.Identity());
            Assert.Equal(87.5, shifted.CarryM, 9);
            Assert.Equal(4.8, shifted.RightM, 9);
            Assert.Equal(5.0, shifted.EndSec, 9);
        }

        private static FlightCase Case()
        {
            return new FlightCase
            {
                Throw = new ThrowSetup { SpeedMph = 55, SpinRpm = 1118, Label = "t", Disc = "Captain", MoldType = "DistanceDriver" },
                Target = new FlightTarget { CarryM = 90, RightM = -14, ApexAboveReleaseM = 5.6, AirTimeSec = 5.8 },
                Origin = "test",
            };
        }
    }
}
