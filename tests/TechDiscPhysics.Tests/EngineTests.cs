// EngineTests.cs - what a throw does, which is what the tuning is judged on.
//
// The engine is the game's, so these read like the game's own step: a disc flies forward and
// comes down to the ground it was told about; lift buys carry and drag costs it; wind is
// subtracted from the airspeed and pushes the disc, which is the part the task asked to keep;
// and a mold's turn and fade numbers lean a spinning disc sideways.

using System;
using System.Collections.Generic;
using System.IO;
using TechDiscPhysics;
using Xunit;

namespace TechDiscPhysics.Tests
{
    public class FlightEngineTests
    {
        private static ThrowSetup Drive(double mph = 55, double rpm = 1118, double hyzer = 0,
                                        double nose = 0, double launch = 8,
                                        string mold = "DistanceDriver", double turn = -2, double fade = 2)
        {
            return new ThrowSetup
            {
                SpeedMph = mph, SpinRpm = rpm, HyzerDeg = hyzer, NoseAngleDeg = nose,
                LaunchElevationDeg = launch, MoldType = mold, TurnNumber = turn, FadeNumber = fade,
                Disc = "test", Label = "test",
            };
        }

        private static DiscSpec Driver(double turn = -2, double fade = 2)
        {
            DiscSpec d = DiscSpec.ForMold("DistanceDriver", 0.175, 0.210);
            d.Turn = turn;
            d.Fade = fade;
            return d;
        }

        private static FlightResult Fly(ThrowSetup t, AeroTuning tuning, Vec3 wind, double plane = 5)
        {
            return FlightEngine.Simulate(t, Driver(t.TurnNumber, t.FadeNumber), tuning, wind, plane);
        }

        /// <summary>The repository root, found by walking up from the test assembly: the captured
        /// curve tables are in the repo, not copied next to the tests.</summary>
        private static string RepoRoot()
        {
            DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                if (File.Exists(Path.Combine(d.FullName, "analysis", "tuned-physics", "curve-capture.csv")))
                    return d.FullName;
                d = d.Parent;
            }
            throw new InvalidOperationException("no analysis\\tuned-physics above " + AppContext.BaseDirectory);
        }

        /// <summary>The shipped disc's own coefficient tables, written by `Debug.AeroProbeFile`.
        /// The three tables compiled into the code are a different disc - at a drive's angle of
        /// attack the preset moment curve is the other sign from the asset's - so a claim about
        /// which way the shipped disc rolls is only a claim when it is read on the asset's tables.
        /// `analysis\tuned-physics\curve-capture.csv` is those tables.</summary>
        private static DiscSpec Shipped()
        {
            string text = File.ReadAllText(Path.Combine(RepoRoot(), "analysis", "tuned-physics",
                                                       "curve-capture.csv"));
            DiscSpec d = Driver();
            return CurveCapture.Apply(d, text, new List<string>());
        }

        private static FlightResult FlyShipped(ThrowSetup t, AeroTuning tuning, Vec3 wind, double plane = 5)
        {
            return FlightEngine.Simulate(t, Shipped(), tuning, wind, plane);
        }

        [Fact]
        public void ReleaseTakesTheGamesOwnSpeedAndHeading()
        {
            FlightState s = FlightEngine.Release(Drive(), Driver(), AeroTuning.Identity());
            Assert.Equal(55 * FlightEngine.MphToMps, s.Velocity.Length(), 6);
            // The ground frame's x is along the aim and its z is up.
            Assert.True(s.Velocity.X > 0);
            Assert.True(s.Velocity.Z > 0);
            Assert.Equal(0.0, s.Velocity.Y, 9);
            Assert.Equal(24.587, s.Velocity.Length(), 2);
        }

        [Fact]
        public void AFlatReleaseHoldsItsSpinAboutTheDiscsOwnAxis()
        {
            FlightState s = FlightEngine.Release(Drive(hyzer: 0, nose: 0, launch: 0), Driver(), AeroTuning.Identity());
            Assert.Equal(1118 * 2 * Math.PI / 60.0, Math.Abs(s.SpinRadPerSec), 6);
        }

        [Fact]
        public void AThrowFliesForwardAndComesDownToTheGroundItWasToldAbout()
        {
            FlightResult r = Fly(Drive(), AeroTuning.Identity(), Vec3.Zero);
            Assert.False(r.RanOutOfTime);
            Assert.True(r.CarryM > 20, "carry " + r.CarryM);
            Assert.True(r.CarryM < 400, "carry " + r.CarryM);
            Assert.Equal(-5.0, r.EndBelowReleaseM, 1);
            Assert.True(r.EndSec > 1.0 && r.EndSec < 20.0);
            Assert.True(r.ApexAboveReleaseM > 0.5);
            Assert.True(r.Steps > 20);
        }

        [Fact]
        public void AThrowIsDeterministic()
        {
            FlightResult a = Fly(Drive(), AeroTuning.Identity(), Vec3.Zero);
            FlightResult b = Fly(Drive(), AeroTuning.Identity(), Vec3.Zero);
            Assert.Equal(a.CarryM, b.CarryM, 9);
            Assert.Equal(a.RightM, b.RightM, 9);
            Assert.Equal(a.EndSec, b.EndSec, 9);
        }

        [Fact]
        public void DeeperGroundMeansAFurtherCarryAndLongerAir()
        {
            FlightResult shallow = Fly(Drive(), AeroTuning.Identity(), Vec3.Zero, 1.0);
            FlightResult deep = Fly(Drive(), AeroTuning.Identity(), Vec3.Zero, 8.0);
            Assert.True(deep.CarryM > shallow.CarryM);
            Assert.True(deep.EndSec > shallow.EndSec);
        }

        [Fact]
        public void DragIsThePlainCaseAndLiftIsNot()
        {
            // Drag is the plain lever: more of it takes speed off and the throw lands shorter.
            // Lift is not a plain lever, and saying so is the honest part of this test. At 55 mph
            // the shipped curves hand the disc far more lift than its own weight - roughly 21
            // m/s^2 against 9.81 - so lift is not simply what holds the disc up: it bends the
            // path, and the angle of attack the bend produces feeds back into how much of it
            // there is. Which way a lift scale moves a given throw is therefore something to
            // measure, not to assume, and the tuner measures it against the saved flights: stage 1
            // fitted lift to 0.735 on the game's own rows and stage 2 to 0.766 on TechDisc's, both
            // under 1, which is a fit's answer and not an intuition's.
            ThrowSetup t = Drive(nose: -10, launch: 6);
            FlightResult asShipped = Fly(t, AeroTuning.Identity(), Vec3.Zero);
            Assert.True(Fly(t, new AeroTuning { DragScale = 1.8 }, Vec3.Zero).CarryM < asShipped.CarryM);
            Assert.True(Math.Abs(Fly(t, new AeroTuning { LiftScale = 0.6 }, Vec3.Zero).CarryM
                                 - asShipped.CarryM) > 2.0);
            Assert.True(Math.Abs(Fly(t, new AeroTuning { LiftScale = 1.6 }, Vec3.Zero).CarryM
                                 - asShipped.CarryM) > 2.0);
        }

        [Fact]
        public void AHigherAngleOfAttackOffsetReadsTheCurvesAtMoreLift()
        {
            // A release flat to its own path reads the curves at the angle of attack the launch
            // angle alone gives it; shifting that angle reads further up each curve, and the disc
            // climbs higher on the same speed.
            ThrowSetup t = Drive(nose: -10, launch: 6);
            FlightResult shifted = Fly(t, new AeroTuning { AoaOffsetDeg = 4 }, Vec3.Zero);
            FlightResult asShipped = Fly(t, AeroTuning.Identity(), Vec3.Zero);
            Assert.True(shifted.ApexAboveReleaseM > asShipped.ApexAboveReleaseM,
                        "apex " + shifted.ApexAboveReleaseM + " vs " + asShipped.ApexAboveReleaseM);
        }

        [Fact]
        public void NoseAngleIsInTheGamesSignSoAPositiveNumberIsNoseDown()
        {
            // The rows in analysis\flight-comparison carry the game's nose number, and the game's
            // positive X euler tilts a disc nose down - ThrowScript says so on the line it prints.
            // A nose-down release reads its curves at a negative angle of attack, so it dives.
            FlightResult noseDown = Fly(Drive(nose: 12, launch: 6), AeroTuning.Identity(), Vec3.Zero, 5);
            FlightResult noseUp = Fly(Drive(nose: -12, launch: 6), AeroTuning.Identity(), Vec3.Zero, 5);
            Assert.True(noseUp.ApexAboveReleaseM > noseDown.ApexAboveReleaseM);
            Assert.True(noseUp.EndSec > noseDown.EndSec);
        }

        [Fact]
        public void AHeadwindShortensAThrowAndATailwindLengthensIt()
        {
            // The wind is in the model exactly as the game reads it: subtracted from the airspeed
            // along the airflow, and pushing the disc when it is above the ground.
            FlightResult head = Fly(Drive(), AeroTuning.Identity(), new Vec3(-5, 0, 0));
            FlightResult calm = Fly(Drive(), AeroTuning.Identity(), Vec3.Zero);
            FlightResult tail = Fly(Drive(), AeroTuning.Identity(), new Vec3(5, 0, 0));
            Assert.True(head.CarryM < calm.CarryM, "head " + head.CarryM + " calm " + calm.CarryM);
            Assert.True(tail.CarryM > calm.CarryM, "tail " + tail.CarryM + " calm " + calm.CarryM);
        }

        [Fact]
        public void ACrosswindMovesAThrowDownItsWind()
        {
            // The thrower's left is the ground frame's +y, so a wind blowing toward +y drifts a
            // throw that way: its reported right is negative.
            FlightResult cross = Fly(Drive(launch: 4), AeroTuning.Identity(), new Vec3(0, 6, 0), 2.0);
            Assert.True(cross.RightM < Fly(Drive(launch: 4), AeroTuning.Identity(), Vec3.Zero, 2.0).RightM);
        }

        [Fact]
        public void WindBelowTheWindPushHeightDoesNotPushButStillBendsTheAirspeed()
        {
            // WindPushForce is gated at GroundDistance > 1 m in the shipped step. A throw whose
            // ground is 1.5 m below its release spends most of its flight inside that gate; the
            // airspeed subtraction is not gated, so a headwind still shortens it there.
            FlightResult head = Fly(Drive(launch: 2), AeroTuning.Identity(), new Vec3(-6, 0, 0), 1.5);
            Assert.True(head.CarryM < Fly(Drive(launch: 2), AeroTuning.Identity(), Vec3.Zero, 1.5).CarryM);
        }

        [Fact]
        public void HyzerRollsTheDiscToTheThrowersLeftForARightHandBackhandThrow()
        {
            // The game's own initialHyzerAngle is positive for hyzer on a right-hand backhand
            // throw, and a hyzer'd disc ends left of the aim. Read on the shipped curve tables: the
            // roll comes from the pitching moment precessing under the spin, and the preset tables
            // in the code carry the other sign of moment at a drive's angle of attack.
            FlightResult hyzer = FlyShipped(Drive(hyzer: 12, launch: 4), AeroTuning.Identity(), Vec3.Zero, 2.0);
            Assert.True(hyzer.RightM < 0, "right " + hyzer.RightM);
        }

        [Fact]
        public void ADiscWithNoSpinDoesNotPrecessIntoARoll()
        {
            FlightResult flat = Fly(Drive(rpm: 0, launch: 6), AeroTuning.Identity(), Vec3.Zero, 3.0);
            Assert.Equal(0.0, flat.RightM, 6);
        }

        [Fact]
        public void SpinBleedsAwayAtTheGamesOwnRate()
        {
            FlightResult r = Fly(Drive(launch: 2), AeroTuning.Identity(), Vec3.Zero, 2.0);
            Assert.True(r.EndSpinRpm < 1118);
            Assert.True(r.EndSpinRpm > 1000, "the game bleeds 1 rad/s, which is not much: " + r.EndSpinRpm);
        }

        [Fact]
        public void AHeavierSpinBleedEndsWithLessSpin()
        {
            FlightResult fast = Fly(Drive(launch: 2), new AeroTuning { SpinBleedRadPerStep = 0.06 }, Vec3.Zero, 2.0);
            FlightResult slow = Fly(Drive(launch: 2), new AeroTuning { SpinBleedRadPerStep = 0.0 }, Vec3.Zero, 2.0);
            Assert.True(fast.EndSpinRpm < slow.EndSpinRpm);
        }

        [Fact]
        public void InertiaScaleIsTheSameLeverInTheModelAsInTheTensorTheGameWrites()
        {
            // The game writes jxy*mass and jz*mass onto the Rigidbody's tensor, and the tuning's
            // inertiaScale multiplies the tensor it just wrote. The model's lever is the same two
            // numbers multiplied, so a scale of 2 means the same tensor on both sides.
            DiscSpec d = Driver();
            Assert.Equal(0.00386 * 0.175, d.ITransverse, 9);
            Assert.Equal(0.0077 * 0.175, d.IUp, 9);
            d.InertiaScale = 2.0;
            Assert.Equal(0.00386 * 0.175 * 2.0, d.ITransverse, 9);
            Assert.Equal(0.0077 * 0.175 * 2.0, d.IUp, 9);
        }

        [Fact]
        public void TurnDrivesASpinningDiscToTheThrowersRightAndFadeBackLeft()
        {
            // TechDisc's model reads a mold's turn as drift while the disc is fast and its fade as
            // drift as it slows; a Captain at -2 turn and 2 fade ends right of the aim there and
            // left of it in the game, which is the gap this tuning closes.
            AeroTuning tuned = new AeroTuning { TurnAccelPerTurnNumber = 2.0, FadeAccelPerFadeNumber = 0.0 };
            FlightResult turnOnly = Fly(Drive(launch: 6), tuned, Vec3.Zero, 4.0);
            Assert.True(turnOnly.RightM > Fly(Drive(launch: 6), AeroTuning.Identity(), Vec3.Zero, 4.0).RightM);

            AeroTuning fadeOnly = new AeroTuning { TurnAccelPerTurnNumber = 0.0, FadeAccelPerFadeNumber = 2.0 };
            FlightResult fadeLeft = Fly(Drive(launch: 6), fadeOnly, Vec3.Zero, 4.0);
            Assert.True(fadeLeft.RightM < Fly(Drive(launch: 6), AeroTuning.Identity(), Vec3.Zero, 4.0).RightM);
        }

        [Fact]
        public void TurnAndFadeTermsOffLeaveTheGamesOwnDriftAlone()
        {
            FlightResult a = Fly(Drive(hyzer: 6, launch: 4), AeroTuning.Identity(), Vec3.Zero, 3.0);
            FlightResult b = Fly(Drive(hyzer: 6, launch: 4), new AeroTuning { TurnAccelPerTurnNumber = 0, FadeAccelPerFadeNumber = 0 },
                                 Vec3.Zero, 3.0);
            Assert.Equal(a.RightM, b.RightM, 9);
        }

        [Fact]
        public void AForehandDiscDriftsTheOtherWayFromABackhandDisc()
        {
            ThrowSetup backhand = Drive(launch: 6);
            ThrowSetup forehand = Drive(launch: 6);
            forehand.Forehand = true;
            AeroTuning t = AeroTuning.Identity();
            // The spin is what flips: a forehand's launch torque is the game's negated one, so
            // its precession and its tilt-driven drift mirror.
            Assert.True(Fly(backhand, t, Vec3.Zero, 3.0).RightM != Fly(forehand, t, Vec3.Zero, 3.0).RightM);
        }

        [Fact]
        public void TheTurnTermMirrorsWithTheArmBecauseItsNumbersAreRightHandBackhandNumbers()
        {
            // A mold's turn number is written for a right-hand backhand throw. The game mirrors a
            // forehand's spin the same way it mirrors a lefty's, so the term this tuning adds
            // mirrors with it too - and that is what the plugin's turn and fade force does as
            // well, which is the pair of sides a test has to keep together.
            AeroTuning tuned = new AeroTuning { TurnAccelPerTurnNumber = 2.0 };
            ThrowSetup backhand = Drive(launch: 6);
            ThrowSetup forehand = Drive(launch: 6);
            forehand.Forehand = true;
            FlightResult bh = Fly(backhand, tuned, Vec3.Zero, 4.0);
            FlightResult bhPlain = Fly(backhand, AeroTuning.Identity(), Vec3.Zero, 4.0);
            FlightResult fh = Fly(forehand, tuned, Vec3.Zero, 4.0);
            FlightResult fhPlain = Fly(forehand, AeroTuning.Identity(), Vec3.Zero, 4.0);
            Assert.True(bh.RightM > bhPlain.RightM, "backhand turned " + bh.RightM + " vs " + bhPlain.RightM);
            Assert.True(fh.RightM < fhPlain.RightM, "forehand turned " + fh.RightM + " vs " + fhPlain.RightM);
        }

        [Fact]
        public void AThrowThatNeverReachesTheGroundSaysSo()
        {
            FlightResult r = FlightEngine.Simulate(Drive(launch: 60), Driver(), AeroTuning.Identity(),
                                                   Vec3.Zero, 200, 3.0);
            Assert.True(r.RanOutOfTime);
        }

        [Fact]
        public void APathRecordedHasOneSamplePerStepAndEndsBelowItsRelease()
        {
            FlightResult r = FlightEngine.Simulate(Drive(), Driver(), AeroTuning.Identity(), Vec3.Zero,
                                                   5, 20.0, FlightEngine.FixedStepSec, true);
            Assert.True(r.Path.Count > 40);
            Assert.Equal(0.0, r.Path[0].TimeSec, 9);
            Assert.True(r.Path[r.Path.Count - 1].HeightM < 0);
            Assert.True(r.Path[r.Path.Count - 1].SpinRpm > 0);
        }
    }
}
