// LawTests.cs - the transform: a disc nobody threw gets numbers computed from its own mold, a disc
// that was thrown gets its correction, and a law term that leave-one-out does not want is dropped.
//
// plans\tuned-flight-every-disc.md's three tiers are the whole point of the plan, so these read the
// lookup and the regression rather than a flight: which tier answered, what the law says when a mold's
// number is 0, and what happens to two discs of one class in one curve capture.

using System;
using System.Collections.Generic;
using TechDiscPhysics;
using Xunit;

namespace TechDiscPhysics.Tests
{
    public class TierLookupTests
    {
        private const string File =
            "liftScale=1.7\ndragScale=1.2\nmomentScale=1.5\nmomentOffset=0.002\naoaOffsetDeg=-1.2\n" +
            "spinBleedRadPerStep=0.05\ntransverseDragPerStep=0.05\ninertiaScale=1\n" +
            "turnAccelPerTurnNumber=0.62\nfadeAccelPerFadeNumber=0.56\n" +
            "\n[DistanceDriver]\nliftScale=1.09\nturnAccelPerTurnNumber=0.10\nfadeAccelPerFadeNumber=0.20\n" +
            "\n[FairwayDriver]\nliftScale=1.15\ndragScale=1.07\nmomentScale=0.83\nmomentOffset=0.0008\n" +
            "aoaOffsetDeg=1.1\nspinBleedRadPerStep=0.05\ntransverseDragPerStep=0.05\ninertiaScale=1\n" +
            "turnAccelPerTurnNumber=2.05\nfadeAccelPerFadeNumber=-0.36\n" +
            "\n[Malm]\nliftScale=1.15\ndragScale=1.07\nmomentScale=0.83\nmomentOffset=0.0008\n" +
            "aoaOffsetDeg=1.1\nspinBleedRadPerStep=0.05\ntransverseDragPerStep=0.05\ninertiaScale=1\n" +
            "turnAccelPerTurnNumber=0.40\nfadeAccelPerFadeNumber=-0.20\n" +
            "\n[Explorer]\nliftScale=0.95\nmomentScale=1.40\nfadeAccelPerFadeNumber=0.60\n" +
            "\n[Law]\nturnAccelBase=0.620793\nturnAccelPerTurn=-0.15\nturnAccelClassDriver=0.1\n" +
            "fadeAccelBase=0.562008\nfadeAccelPerFade=0.3\nfadeAccelClassMidrange=0.2\n";

        private static TuningFile Read(out List<string> problems)
        {
            return TuningFile.FromCfg(File, out problems);
        }

        [Fact]
        public void AThrownDiscGetsItsOwnCorrectionAheadOfItsClass()
        {
            List<string> problems;
            TuningFile f = Read(out problems);
            Assert.Empty(problems);
            TuningTier tier;
            AeroTuning t = f.For("Malm", "FairwayDriver", 10, 0, 2.5, 0.175, out tier);
            Assert.Equal(TuningTier.Correction, tier);
            Assert.Equal(1.15, t.LiftScale, 6);
            Assert.Equal(0.40, t.TurnAccelPerTurnNumber, 6);
        }

        [Fact]
        public void AHeaderThatMovesItsClasssCurveSideIsASectionOfItsOwn()
        {
            List<string> problems;
            TuningFile f = Read(out problems);
            TuningTier tier;
            // [Explorer] moves liftScale and momentScale against its class: that is a section fitted on
            // six rows of the disc, not a correction, and the log line says which the disc flies.
            AeroTuning t = f.For("Explorer", "FairwayDriver", 7, 0, 2, 0.175, out tier);
            Assert.Equal(TuningTier.Disc, tier);
            Assert.Equal(0.95, t.LiftScale, 6);
        }

        [Fact]
        public void AThrownDiscOfAClassWithItsOwnSectionGetsTheClass()
        {
            List<string> problems;
            TuningFile f = Read(out problems);
            TuningTier tier;
            AeroTuning t = f.For("Captain", "DistanceDriver", 13, -2, 2, 0.175, out tier);
            Assert.Equal(TuningTier.Class, tier);
            Assert.Equal(1.09, t.LiftScale, 6);
            Assert.Equal(0.10, t.TurnAccelPerTurnNumber, 6);
        }

        [Fact]
        public void ADiscNobodyThrewGetsTheLawOnTheGamesOwnCurves()
        {
            List<string> problems;
            TuningFile f = Read(out problems);
            TuningTier tier;
            // A midrange nobody threw: no [Ice...], no [Midrange] section, so the law answers.
            AeroTuning t = f.For("Ice", "Midrange", 5, -1, 3, 0.175, out tier);
            Assert.Equal(TuningTier.Law, tier);
            // Identity on the curve side: the base is another class's coefficient scales, and the plan
            // says an unthrown disc flies its own asset with a sideways correction, not that base.
            Assert.Equal(1.0, t.LiftScale, 9);
            Assert.Equal(0.0, t.AoaOffsetDeg, 9);
            Assert.Equal(0.02, t.SpinBleedRadPerStep, 9);
            // turn: base 0.620793 + perTurn -0.15 * -1 + class offset 0 (Midrange carries none here).
            Assert.Equal(0.620793 + 0.15, t.TurnAccelPerTurnNumber, 6);
            // fade: base 0.562008 + perFade 0.3 * 3 + midrange offset 0.2.
            Assert.Equal(0.562008 + 0.9 + 0.2, t.FadeAccelPerFadeNumber, 6);
        }

        [Fact]
        public void AFileWithNoLawFallsToTheBase()
        {
            List<string> problems;
            TuningFile f = TuningFile.FromCfg("liftScale=1.7\n[DistanceDriver]\nliftScale=1.1\n", out problems);
            TuningTier tier;
            AeroTuning t = f.For("Ice", "Midrange", 5, -1, 3, 0.175, out tier);
            Assert.Equal(TuningTier.Base, tier);
            Assert.Equal(1.7, t.LiftScale, 6);
        }

        [Fact]
        public void LawKeysRoundTripThroughTheFile()
        {
            List<string> problems;
            TuningFile f = Read(out problems);
            Assert.NotNull(f.Law);
            string text = f.ToCfg();
            TuningFile back = TuningFile.FromCfg(text, out problems);
            Assert.Empty(problems);
            Assert.NotNull(back.Law);
            Assert.Equal(f.Law.TurnBase, back.Law.TurnBase, 6);
            Assert.Equal(f.Law.TurnPerTurn, back.Law.TurnPerTurn, 6);
            Assert.Equal(f.Law.FadeClassMidrange, back.Law.FadeClassMidrange, 6);
            // The sections survive too, and are told apart: a class table from a disc's own header.
            Assert.Equal(new[] { "DistanceDriver", "FairwayDriver" }, back.ClassSections().ToArray());
            Assert.Equal(new[] { "Explorer", "Malm" }, back.DiscSections().ToArray());
        }

        [Fact]
        public void AClassOffsetIsWrittenAgainstTheBaseSoTheClassesSumToZero()
        {
            FlightLaw law = new FlightLaw();
            law.TurnBase = 0.6;
            law.TurnClassDriver = 0.1;
            law.TurnClassMidrange = -0.05;
            law.TurnClassPutter = -0.05;
            Assert.Equal(0.7, law.TurnAccel(10, 0, MoldClass.Driver, 0.175), 6);
            Assert.Equal(0.55, law.TurnAccel(10, 0, MoldClass.Midrange, 0.175), 6);
            Assert.Equal(0.55, law.TurnAccel(10, 0, MoldClass.Putter, 0.175), 6);
            Assert.Equal(0.15, law.TurnAccel(10, 0, MoldClass.Driver, 0.175)
                         - law.TurnAccel(10, 0, MoldClass.Midrange, 0.175), 6);
        }

        [Fact]
        public void CorrectionMovesAnAccelerationAndNothingElse()
        {
            AeroTuning basis = AeroTuning.Identity();
            basis.LiftScale = 1.3;
            basis.TurnAccelPerTurnNumber = 0.4;
            AeroTuning edit = AeroTuning.Identity();
            edit.TurnAccelPerTurnNumber = -0.25;
            AeroTuning t = basis.ComposedWith(edit);
            Assert.Equal(0.15, t.TurnAccelPerTurnNumber, 6);
            Assert.Equal(1.3, t.LiftScale, 9);
        }
    }

    public class LawFitterTests
    {
        private static LawPoint P(string disc, double speed, double turn, double fade, MoldClass cls,
                                  double turnAccel, double fadeAccel, double massKg = 0.175)
        {
            return new LawPoint
            {
                Disc = disc, SpeedRating = speed, TurnRating = turn, FadeRating = fade,
                Class = cls, MassKg = massKg,
                TurnAccel = turnAccel, FadeAccel = fadeAccel,
                TurnVisible = turn != 0, FadeVisible = fade != 0,
            };
        }

        /// Four discs whose turn acceleration is exactly -0.2 per turn point plus 0.6, with fade never
        /// exercised by two of them.
        private static List<LawPoint> TurnOnly()
        {
            List<LawPoint> p = new List<LawPoint>();
            p.Add(P("A", 13, -2, 2, MoldClass.Driver, 0.6 + 0.4, 0.2));
            p.Add(P("B", 9, -1, 2, MoldClass.Driver, 0.6 + 0.2, 0.2));
            p.Add(P("C", 5, -1, 0, MoldClass.Midrange, 0.6 + 0.2, 1.1));
            p.Add(P("D", 7, 0, 2, MoldClass.Driver, 0.7, 0.4));      // turn 0: not evidence
            p.Add(P("E", 5, 1, 1, MoldClass.Putter, 0.6 - 0.2, 0.8));
            return p;
        }

        [Fact]
        public void ADiscWhoseNumberIsZeroIsNotEvidenceAboutThatAcceleration()
        {
            LawRegression r = LawFitter.Fit(TurnOnly());
            Assert.Contains(r.LooTurnByDisc.Keys, delegate(string k) { return k == "A"; });
            Assert.DoesNotContain(r.LooTurnByDisc.Keys, delegate(string k) { return k == "D"; });
            // Its fade, on the other hand, was exercised, so it is in the fade law.
            Assert.Contains(r.LooFadeByDisc.Keys, delegate(string k) { return k == "D"; });
            Assert.DoesNotContain(r.LooFadeByDisc.Keys, delegate(string k) { return k == "C"; });
        }

        [Fact]
        public void AConstantColumnIsNotFittedAsATerm()
        {
            // Every disc of this bag weighs the same: mass cannot be fitted from it, and a coefficient
            // written for it would be a made-up number.
            LawRegression r = LawFitter.Fit(TurnOnly());
            Assert.DoesNotContain("mass", r.TermsTurn);
            Assert.Equal(0.0, r.Law.TurnPer100g, 9);
        }

        [Fact]
        public void AVariableThatPredictsTheAnswerSurvivesLeaveOneOut()
        {
            LawRegression r = LawFitter.Fit(TurnOnly());
            Assert.Contains("turn", r.TermsTurn);
            Assert.Equal(0.6, r.Law.TurnBase, 2);
            Assert.Equal(-0.2, r.Law.TurnPerTurn, 2);
            Assert.True(r.LooRmseTurn < 0.05, "held-out error " + r.LooRmseTurn);
        }

        [Fact]
        public void AVariableThatDoesNotPredictTheAnswerIsDropped()
        {
            // turn accel identical for every disc whatever the speed: a speed term would fit the
            // in-sample points by chance and predict none of them held out.
            List<LawPoint> p = new List<LawPoint>();
            p.Add(P("A", 13, -2, 2, MoldClass.Driver, 0.5, 0.2));
            p.Add(P("B", 9, -1, 2, MoldClass.Driver, 0.5, 0.2));
            p.Add(P("C", 7, -1.5, 1, MoldClass.Driver, 0.5, 0.2));
            p.Add(P("D", 5, -1, 0, MoldClass.Midrange, 0.5, 0.9));
            p.Add(P("E", 2, -1, 0.5, MoldClass.Putter, 0.5, 0.2));
            LawRegression r = LawFitter.Fit(p);
            Assert.DoesNotContain("speed", r.TermsTurn);
            Assert.DoesNotContain("turn", r.TermsTurn);
            Assert.Equal(0.5, r.Law.TurnBase, 3);
            Assert.Equal(0.0, r.Law.TurnPerSpeed, 9);
            Assert.Equal(0.0, r.Law.TurnPerTurn, 9);
        }

        [Fact]
        public void ThreeDiscsAreTheFewestThatSayAnythingAboutATerm()
        {
            List<LawPoint> p = new List<LawPoint>();
            p.Add(P("A", 13, -2, 2, MoldClass.Driver, 0.9, 0.2));
            p.Add(P("B", 9, -1, 2, MoldClass.Driver, 0.7, 0.2));
            LawRegression r = LawFitter.Fit(p);
            Assert.Empty(r.TermsTurn);
            Assert.False(r.Law.HasTerms());
            Assert.Contains(r.Notes, delegate(string n) { return n.Contains("not fitted"); });
        }

        [Fact]
        public void AClassThatSitsAboveTheOthersIsWrittenAsItsOwnOffset()
        {
            List<LawPoint> p = new List<LawPoint>();
            p.Add(P("A", 13, -2, 2, MoldClass.Driver, 1.0, 0.2));
            p.Add(P("B", 9, -1, 2, MoldClass.Driver, 1.0, 0.2));
            p.Add(P("C", 5, -1, 1, MoldClass.Midrange, 0.4, 0.2));
            p.Add(P("D", 2, -1, 0.5, MoldClass.Putter, 0.4, 0.2));
            LawRegression r = LawFitter.Fit(p);
            Assert.Contains("class", r.TermsTurn);
            Assert.True(r.Law.TurnClassDriver > r.Law.TurnClassMidrange);
            Assert.True(r.Law.TurnClassDriver > r.Law.TurnClassPutter);
            // Effect codes: the three offsets sum to zero and the base is their grand mean, so each
            // base plus its own offset is the class's fitted acceleration.
            Assert.Equal(0.0, r.Law.TurnClassDriver + r.Law.TurnClassMidrange + r.Law.TurnClassPutter, 6);
            Assert.Equal(0.6, r.Law.TurnBase, 2);
            Assert.Equal(1.0, r.Law.TurnBase + r.Law.TurnClassDriver, 2);
            Assert.Equal(0.4, r.Law.TurnBase + r.Law.TurnClassMidrange, 2);
            Assert.Equal(0.4, r.Law.TurnBase + r.Law.TurnClassPutter, 2);
        }
    }

    public class CurveCaptureByNameTests
    {
        // Two discs of one class, sampled by the shipped probe, and one of another class.
        private const string Capture =
            "# curve,angleRadians,value,moldType,moldName\n" +
            "cl,-0.1,0.20,DistanceDriver,Captain\ncl,0.0,0.40,DistanceDriver,Captain\ncl,0.1,0.60,DistanceDriver,Captain\n" +
            "cl,-0.1,0.15,DistanceDriver,Malm\ncl,0.0,0.30,DistanceDriver,Malm\ncl,0.1,0.45,DistanceDriver,Malm\n" +
            "cl,-0.1,0.90,Midrange,Fuse\ncl,0.0,1.10,Midrange,Fuse\ncl,0.1,1.30,Midrange,Fuse\n";

        [Fact]
        public void TwoDiscsOfOneClassDoNotShareAnAngleAxis()
        {
            AeroCurve captain = CurveCapture.Read(Capture, "cl", "DistanceDriver", "Captain");
            AeroCurve malm = CurveCapture.Read(Capture, "cl", "DistanceDriver", "Malm");
            Assert.NotNull(captain);
            Assert.NotNull(malm);
            Assert.Equal(0.40, captain.Evaluate(0.0), 6);
            Assert.Equal(0.30, malm.Evaluate(0.0), 6);
        }

        [Fact]
        public void ADiscOfAClassSampledByOthersIsNotReadFromThem()
        {
            // A third distance driver nobody sampled: reading Captain's block for it would put one
            // disc's asset on another disc.
            Assert.False(CurveCapture.Covers(Capture, "DistanceDriver", "Nova"));
            Assert.Null(CurveCapture.Read(Capture, "cl", "DistanceDriver", "Nova"));
            Assert.True(CurveCapture.Covers(Capture, "DistanceDriver", "Malm"));
            Assert.True(CurveCapture.Covers(Capture, "Midrange", "Fuse"));
        }

        [Fact]
        public void AnUntaggedCaptureIsStillReadForEveryDiscOfItsClass()
        {
            const string old = "cl,-0.1,0.20,Driver\ncl,0.0,0.40,Driver\ncl,0.1,0.60,Driver\n";
            Assert.True(CurveCapture.Covers(old, "DistanceDriver", "Anything"));
            AeroCurve c = CurveCapture.Read(old, "cl", "DistanceDriver", "Anything");
            Assert.NotNull(c);
            Assert.Equal(0.40, c.Evaluate(0.0), 6);
        }

        [Fact]
        public void TheNamesACaptureHoldsAreListed()
        {
            List<string> names = CurveCapture.MoldNames(Capture);
            Assert.Equal(3, names.Count);
            Assert.Contains("Captain", names);
            Assert.Contains("Malm", names);
            Assert.Contains("Fuse", names);
        }

        [Fact]
        public void ADiscSpecCarriesItsNameThroughACapture()
        {
            DiscSpec d = DiscSpec.ForMold("DistanceDriver", 0.175, 0.210).WithMoldName("Malm");
            DiscSpec with = CurveCapture.Apply(d, Capture, null);
            Assert.Equal("Malm", with.MoldName);
            Assert.Equal(0.30, with.Lift.Evaluate(0.0), 6);
            // The curves changed; the name and the mold's own constants did not.
            Assert.Equal(0.175, with.MassKg, 9);
            Assert.Equal(0.00386, with.Jxy, 9);
        }

        [Fact]
        public void TwoDiscsOfOneClassFlyDifferentCurvesInTheSimulator()
        {
            // Same mass, same diameter, same flight numbers - the state Captain and Explorer are in -
            // and different captured assets. A simulator cached on the mold type alone would fly one
            // disc on the other's curves.
            ThrowSetup a = new ThrowSetup
            {
                SpeedMph = 55, SpinRpm = 1118, HyzerDeg = 0, NoseAngleDeg = 0, LaunchElevationDeg = 8,
                Disc = "Captain", MoldType = "DistanceDriver", MassKg = 0.175, DiameterM = 0.210,
                TurnNumber = -2, FadeNumber = 2,
            };
            ThrowSetup b = new ThrowSetup
            {
                SpeedMph = 55, SpinRpm = 1118, HyzerDeg = 0, NoseAngleDeg = 0, LaunchElevationDeg = 8,
                Disc = "Malm", MoldType = "DistanceDriver", MassKg = 0.175, DiameterM = 0.210,
                TurnNumber = -2, FadeNumber = 2,
            };
            FlightCase ca = new FlightCase { Throw = a, Target = new FlightTarget { CarryM = 100, RightM = 0, AirTimeSec = 4 } };
            FlightCase cb = new FlightCase { Throw = b, Target = new FlightTarget { CarryM = 100, RightM = 0, AirTimeSec = 4 } };
            Func<FlightCase, AeroTuning, FlightResult> sim =
                Tuner.MakeSimulator(null, Vec3.Zero, 20.0, Capture);
            FlightResult ra = sim(ca, AeroTuning.Identity());
            FlightResult rb = sim(cb, AeroTuning.Identity());
            Assert.NotEqual(ra.CarryM, rb.CarryM);
        }
    }

    public class CorrectionParamSetTests
    {
        [Fact]
        public void ACorrectionMovesTwoNumbersAndStartsAtItsClass()
        {
            ParamSet ps = ParamSet.Correction(true, true);
            Assert.Equal(2, ps.Count);
            Assert.Equal("turnAccelPerTurnNumber", ps.Names[0]);
            Assert.Equal("fadeAccelPerFadeNumber", ps.Names[1]);
            double[] at0 = ps.Initial();
            Assert.Equal(0.0, at0[0], 9);
            Assert.Equal(0.0, at0[1], 9);
            AeroTuning t = ps.TuningOf(at0, AeroTuning.Identity());
            Assert.True(t.IsIdentity(), "a correction at its start is the class table unchanged");
        }

        [Fact]
        public void AnAccelerationTheDiscsNumbersCannotExerciseIsNotFree()
        {
            // Malm and Explorer have turn 0: a free turn acceleration on their rows would be a number
            // no flight of theirs moves, and the plan forbids quoting it as tuned.
            ParamSet onlyFade = ParamSet.Correction(false, true);
            Assert.Equal(1, onlyFade.Count);
            Assert.Equal("fadeAccelPerFadeNumber", onlyFade.Names[0]);
            ParamSet none = ParamSet.Correction(false, false);
            Assert.Equal(0, none.Count);
        }
    }
}
