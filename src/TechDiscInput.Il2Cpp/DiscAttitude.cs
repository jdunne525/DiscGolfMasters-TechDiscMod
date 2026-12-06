// DiscAttitude.cs - how a disc flying a played-back Tech Disc path is spun, written as plain
// numbers so src\TechDiscPanelCheck checks it with no game.
//
// The disc a simulated path drives has no aerodynamics running: `SimulatedFlight` holds the disc,
// the patched `DiscFlightBehaviour.FixedUpdate` skips its step for that body, and this component
// writes the disc's velocity every frame. What it has to write beside the velocity is a rotation,
// and a disc's rotation is the thing that makes a disc a disc.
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
// The mistake this file exists to prevent is the one the first version of the path player made: it
// read the rotation from the path's own quaternion samples as
// `(turn since the last frame) / dt` and wrote that as the body's angular velocity. Those samples
// carry the disc's spin, and a spin of 18 revolutions a second between samples spaced tens of
// milliseconds apart is more than half a turn between them. `FlightRotation.Delta` says the change
// the short way round - 200 degrees about an axis is the same pose change as -160 degrees about it -
// so an aliased sample arrives as a turn of up to 180 degrees about an axis that changes frame to
// frame, and 180 degrees in a 20 ms frame is 157 rad/s about that shifting axis. The disc is then
// tumbling at more than twenty revolutions a second about an axis that has no relationship to the
// disc, with nothing along its own axis to hold it up.
//
// So the turn a frame reports is split here into the two things it actually means:
//
//   * the part along the disc's own axis, which is its spin. That is not taken from the samples at
//     all - it comes from the throw's release spin, which the game itself wrote onto the body before
//     this component took the disc over, and which is bled at the game's own rate;
//   * the part across that axis, which is the disc's lean changing: the hyzer and nose angles the
//     simulation flew. That is kept, and it is clamped, because the samples are interpolated and a
//     coarse sample spacing can say a lean changed faster than any disc leans.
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

        /// <summary>
        /// One frame's change of attitude, as a rate, with the spin taken out of it.
        ///
        /// `axis` and `deg` are the turn the path reported since the previous frame - a world-frame
        /// axis and an angle in degrees, already crossed into Unity's axes - and `discUp` is the
        /// disc's own axis as it sits this frame. The turn divided by the frame's time is the body's
        /// angular velocity; the part of it along `discUp` is the spin the samples carry, and it is
        /// dropped, because that is the aliased part and because the spin the disc flies with comes
        /// from the throw instead (`SpinVector`). What is left is the disc's lean turning - its hyzer
        /// and nose changing - and that is kept, clamped to `MaxAttitudeRateRadPerSec`.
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

        /// <summary>The angular velocity one frame writes: the disc's spin along its own axis plus
        /// the rate at which its lean is changing, held inside `MaxAngularVelocityRadPerSec`. The
        /// two parts are perpendicular by construction - `AttitudeRate` removed the axial component -
        /// so the sum's length is the disc's spin with a little more on top of it.</summary>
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
