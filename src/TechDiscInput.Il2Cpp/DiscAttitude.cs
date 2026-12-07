// DiscAttitude.cs - how a disc flying a played-back Tech Disc path is spun and leaned, written
// as plain numbers so src\TechDiscPanelCheck checks it with no game.
//
// The disc a simulated path drives has no aerodynamics running: the patched
// `DiscFlightBehaviour.FixedUpdate` skips its step for that body, and this component writes the
// disc's velocity every frame. What it has to write beside the velocity is a rotation, and a
// disc's rotation is the thing that makes a disc a disc.
//
// A flying disc spins about its own axis at about 1000 to 1200 rpm - 105 to 126 rad/s - and that
// spin is its gyroscopic stability: the angular momentum along its axis is what makes a sideways
// torque move the axis slowly instead of flipping the disc. The game's own aerodynamics depend on
// it. `PitchingMoment` pushes `windCoordinateTransform.right * num * -1f` as a torque every
// physics step, and `AngularDragForce` damps whatever transverse spin that produces by 5% per step
// while `Mathf.MoveTowards(vector.y, 0f, 0.02f)` bleeds the spin along the axis. With the axial
// spin present the transverse part is small and damped, and the disc rolls over gradually; with it
// absent the same torque is applied to a body carrying almost no angular momentum, the axis swings
// to wherever the moment points, and the disc tumbles. That is what a disc handed back without a
// spin does the frame the game takes it over, which is why a simulated flight's ground contact
// reads as the disc misbehaving rather than landing.
//
// Two mistakes this file exists to prevent, both of them read off the sixty paths under
// `analysis\flight-comparison\data` and replayed frame by frame the way `SimulatedFlight.Step`
// replays them.
//
// The first is reading a body's rotation out of the path's quaternion samples as
// `(turn since the last frame) / dt` and writing that as the angular velocity. Those samples carry
// the disc's spin, and a spin of 18 revolutions a second between samples tens of milliseconds apart
// is more than half a turn between them. `FlightRotation.Delta` says the change the short way round
// - 200 degrees about an axis is the same pose change as -160 degrees about it - so an aliased
// sample arrives as a turn of up to 180 degrees about an axis that changes frame to frame, and 180
// degrees in a 20 ms frame is 157 rad/s about that shifting axis: a disc tumbling at twenty
// revolutions a second about an axis that has no relationship to the disc.
//
// The second is subtler, and it is the one that wobbles a disc that is flying its path perfectly:
// a transverse rate added to a spin, in one angular velocity. PhysX turns a body by the vector it
// is given, so a lean of 3 rad/s written beside a drive's 117 rad/s of spin makes the body turn
// about an axis tilted 1.5 degrees off the disc's own, and over the 134 degrees of a 20 ms step that
// sweeps the disc's axis around a cone. On RNG-01, replayed at a 20 ms frame with the two engines
// agreeing on the release attitude, that is the disc's axis 14.5 degrees off the simulator's own
// face normal on average and 50 degrees at the worst frame; give the two engines 2 degrees of
// disagreement at the release and it is 66 degrees on average and 159 at the worst. And the cone is
// swept at the spin rate - nineteen times a second - which is what reads as a disc wobbling while it
// flies a line that is fine.
//
// So the two things a disc's rotation is made of are kept apart, and each is written the way that
// does not disturb the other:
//
//   * the spin, which comes from the throw - the game wrote it onto the body before this component
//     took the disc over - bled at the game's own rate, and written along the disc's own axis and
//     nothing else, so the body is turned about its own axis and its axis holds;
//   * the lean, the hyzer and nose the simulation flew. That is the direction the disc faces, so it
//     is read as a direction - `FlightPath.SampleNormalAt`, a face normal, which cannot be aliased
//     and carries no spin - and it is put on the disc by writing the pose, which cannot tilt the
//     axis the body spins about.
//
// Everything here is doubles rather than Vector3 so the panel check compiles it; `SimulatedFlight`
// is the half that puts the result on a Rigidbody.

using System;

namespace TechDiscInput
{
    internal static class DiscAttitude
    {
        /// <summary>The game's own conversion from RPM to radians per second.
        /// `DiscFlightBehaviour.AccelerateDisc` does `currentThrow.launchRPM * 0.10472f` and hands
        /// the result to `rb.AddTorque(transform.up * ..., ForceMode.VelocityChange)`, and
        /// `UpdateThrowData` reads the body back as `local.y * 30 / PI`. 0.10472 is Pi/30 to five
        /// decimals, which is what the shipped code uses, so this is the game's number rather than
        /// a prettier one.</summary>
        public const double RadPerSecPerRpm = 0.10472;

        /// The same conversion the other way, which is what `Throw.currentRPM` holds: the game's
        /// `30f / MathF.PI`.</summary>
        public const double RpmPerRadPerSec = 30.0 / Math.PI;

        /// <summary>The spin the game bleeds per second. `AngularDragForce` does
        /// `Mathf.MoveTowards(vector.y, 0f, 0.02f)` on the body's spin about its own axis once per
        /// physics step, and the step is 0.02 s, which is one rad/s per second of flight. A drive
        /// at 1080 rpm (113 rad/s) therefore gives up about 3 rpm a second, which over a four
        /// second flight is 12 rpm: small, but it is the shipped rate and it is the rate the game
        /// keeps once it takes the disc back.</summary>
        public const double SpinBleedRadPerSec = 1.0;

        /// <summary>The most the path may turn the disc's axis per second, in rad/s.
        /// 3 rad/s is 172 degrees a second. A disc's own turnover over a three second flight is tens
        /// of degrees, so this is generous about what a flight can legitimately ask for and refuse
        /// anything an aliased or coarse quaternion could ask for: the aliased spin this file
        /// removes reaches 157 rad/s, fifty times this ceiling.</summary>
        public const double MaxAttitudeRateRadPerSec = 3.0;

        /// <summary>The most a frame's angular velocity may carry in total, in rad/s - about 2100
        /// rpm, against the 105 to 126 rad/s a drive releases at. The ceiling is above any throw
        /// the link can report and below anything that reads as a spinning top rather than a disc.
        /// `DiscFlightBehaviour.Start` sets `rb.maxAngularVelocity = 99999f`, so the body is not
        /// what limits this; it is the limit that says a written angular velocity is still a disc's
        /// rotation.</summary>
        public const double MaxAngularVelocityRadPerSec = 220.0;

        /// <summary>The body's ceiling for angular velocity, the game's own.
        /// `DiscFlightBehaviour.Start` writes 99999, and a Rigidbody clamps what it integrates at
        /// its own `maxAngularVelocity` - Unity's default is 7 rad/s, which would silently swallow
        /// the 113 rad/s this file writes. The player re-states the game's number rather than
        /// inventing one, because the spin is only real if the body is allowed to carry it.</summary>
        public const float BodyMaxAngularVelocity = 99999f;

        /// <summary>The spin a release carries, signed the way the game signs it:
        /// `launchRPM * 0.10472` about the disc's up, negated once for a lefty throw and once for a
        /// forehand (`AccelerateDisc`'s `num3` and `num4`). A disc that is both is negated twice and
        /// spins the right-handed way, which is the game's rule and not a correction.</summary>
        public static double ReleaseSpinRadPerSec(double launchRpm, bool lefty, bool forehand)
        {
            double s = launchRpm * RadPerSecPerRpm;
            if (lefty) s = -s;
            if (forehand) s = -s;
            return s;
        }

        /// <summary>The spin a body's angular velocity carries along the disc's own axis, in rad/s,
        /// with its sign. A component of the disc's rotation, not its total: what a disc's RPM read
        /// out of the body is, which is `UpdateThrowData`'s `local.y`.</summary>
        public static double SpinAlongAxis(in D3 angularVelocity, in D3 discUp)
        {
            var up = discUp.Normalized();
            return angularVelocity.Dot(up);
        }

        /// <summary>The game's RPM readout for a body's angular velocity: the disc's spin about its
        /// own axis, in RPM, which is `transform.InverseTransformDirection(rb.angularVelocity).y`
        /// times 30/Pi.</summary>
        public static double RpmOf(in D3 angularVelocity, in D3 discUp) =>
            SpinAlongAxis(angularVelocity, discUp) * RpmPerRadPerSec;

        /// <summary>One frame's worth of the disc's spin: the release spin bled by the game's own
        /// rate over the seconds flown so far. `MoveTowards` toward zero, which is what the shipped
        /// `AngularDragForce` does - it never crosses zero and never reverses.</summary>
        public static double SpinRadPerSec(double releaseSpinRadPerSec, double flightSec)
        {
            if (double.IsNaN(releaseSpinRadPerSec)) return 0.0;
            double s = releaseSpinRadPerSec;
            if (flightSec <= 0) return s;
            double bleed = SpinBleedRadPerSec * flightSec;
            return Math.Abs(s) <= bleed ? 0.0 : s - Math.Sign(s) * bleed;
        }

        /// <summary>The spin as a world-frame angular velocity: along the disc's own axis, which is
        /// the axis a disc spins about. Nothing else is in it.</summary>
        public static D3 SpinVector(in D3 discUp, double spinRadPerSec) =>
            discUp.Normalized().Times(spinRadPerSec);

        /// <summary>The angle between two directions, in degrees, 0 to 180. Either being a zero
        /// vector has no angle with anything and answers 0.</summary>
        public static double AngleDeg(in D3 a, in D3 b)
        {
            var x = a.Normalized();
            var y = b.Normalized();
            if (x.IsZero || y.IsZero) return 0.0;
            // Atan2 of the cross and the dot rather than acos of a normalized dot: the same answer,
            // and it needs neither division nor a clamp to stay finite.
            return Math.Atan2(x.Cross(y).Length, x.Dot(y)) * 180.0 / Math.PI;
        }

        /// <summary>A direction turned about an axis by an angle in degrees - the same rotation
        /// `Quaternion.AngleAxis` applies, in doubles, so the lean a path asks for can be checked
        /// with no game. The axis does not have to be unit length; a direction turned about its own
        /// axis comes back as it was.</summary>
        public static D3 RotateAbout(in D3 v, in D3 axis, double deg)
        {
            var k = axis.Normalized();
            if (k.IsZero || !double.IsFinite(deg)) return v;
            var rad = deg * Math.PI / 180.0;
            var c = Math.Cos(rad);
            var s = Math.Sin(rad);
            return v.Times(c).Plus(k.Cross(v).Times(s)).Plus(k.Times(k.Dot(v) * (1.0 - c)));
        }

        /// <summary>
        /// The turn that carries one face normal onto another, as a world-frame axis and an angle in
        /// degrees - the spin-free part of an attitude change, which is all a disc's lean is.
        ///
        /// The turn is the shortest one: about the axis perpendicular to both normals, by the angle
        /// between them. Asked the other way - by whatever rotation the two attitudes differ by - the
        /// answer contains the disc's spin, and a spin is the part that cannot be flown as a rate.
        ///
        /// False when either normal is unusable or the two already point the same way.
        /// </summary>
        public static bool NormalTurn(in D3 fromNormal, in D3 toNormal, out D3 axis, out double deg)
        {
            axis = new D3(0, 0, 0);
            deg = 0.0;
            var a = fromNormal.Normalized();
            var b = toNormal.Normalized();
            if (a.IsZero || b.IsZero) return false;
            var cross = a.Cross(b);
            var len = cross.Length;
            // Nothing to turn about: either the two already point the same way, or they point
            // opposite ways, which is a flipped disc. No path asks for that and guessing an axis
            // for it would turn the disc about an axis nobody measured.
            if (!double.IsFinite(len) || len < 1e-9) return false;
            deg = Math.Atan2(len, a.Dot(b)) * 180.0 / Math.PI;
            if (deg < 1e-6) return false;
            axis = cross.Normalized();
            return true;
        }

        /// <summary>
        /// One frame's change of attitude, as a rate, with the spin taken out of it.
        ///
        /// `axis` and `deg` are a turn in the game's world - from a face normal to the face normal
        /// the path says the disc has this frame, which is what `NormalTurn` answers - and `discUp`
        /// is the disc's own axis as it sits this frame. The turn divided by the frame's time is a
        /// rate; the part of it along `discUp` is dropped, because the spin the disc flies with comes
        /// from the throw instead (`SpinVector`), and what is left is the disc's lean turning - its
        /// hyzer and nose changing - kept inside `MaxAttitudeRateRadPerSec`.
        ///
        /// This is the rate the game is handed at the ground, not the rate the disc is flown with:
        /// the lean itself is put on the disc by writing its pose, because a transverse rate written
        /// beside the spin tilts the axis the body is turned about (the header's second mistake).
        ///
        /// False when there is nothing to add: no time, no turn, no usable axis, or a turn that was
        /// pure spin.
        /// </summary>
        public static bool AttitudeRate(in D3 axis, double deg, double dt, in D3 discUp, out D3 rate)
        {
            rate = new D3(0, 0, 0);
            if (dt <= 1e-6 || !double.IsFinite(deg) || Math.Abs(deg) < 1e-9) return false;
            var n = axis.Length;
            if (n < 1e-9 || !double.IsFinite(n)) return false;

            var omega = axis.Normalized().Times(deg * Math.PI / 180.0 / dt);
            var up = discUp.Normalized();
            if (up.IsZero) return false;

            var across = omega.Minus(up.Times(omega.Dot(up)));
            double len = across.Length;
            if (len < 1e-9) return false;
            if (len > MaxAttitudeRateRadPerSec) across = across.Normalized().Times(MaxAttitudeRateRadPerSec);
            rate = across;
            return true;
        }

        /// <summary>The angular velocity a flight reports: the disc's spin along its own axis plus
        /// the rate at which its lean is changing, held inside `MaxAngularVelocityRadPerSec`. The two
        /// parts are perpendicular by construction - `AttitudeRate` removed the axial component - so
        /// the sum's length is the disc's spin with a little more on top of it. This is what the game
        /// is handed at the ground; the body in flight is given the spin alone, for the reason in the
        /// header.</summary>
        public static D3 AngularVelocity(in D3 spin, in D3 attitudeRate)
        {
            var v = spin.Plus(attitudeRate);
            if (v.Length > MaxAngularVelocityRadPerSec)
                v = v.Normalized().Times(MaxAngularVelocityRadPerSec);
            return v;
        }

        /// <summary>How much of the spin a disc flying a path still carries: 1 is the release spin
        /// still in full. It is said as a fraction so the log and the panel check can ask the same
        /// question - a disc that has lost most of its spin is a disc about to tumble, whichever
        /// engine is flying it.</summary>
        public static double SpinFraction(double releaseSpinRadPerSec, double currentSpinRadPerSec)
        {
            if (Math.Abs(releaseSpinRadPerSec) < 1e-6) return 0.0;
            return Math.Abs(currentSpinRadPerSec) / Math.Abs(releaseSpinRadPerSec);
        }

        /// <summary>The words for a log line: the spin in RPM, which is the unit every throw line in
        /// this mod uses. Rounded to a whole number because a disc's spin is reported whole
        /// everywhere else.</summary>
        public static string SpinText(double spinRadPerSec) =>
            (spinRadPerSec * RpmPerRadPerSec).ToString("0") + " rpm";
    }
}
