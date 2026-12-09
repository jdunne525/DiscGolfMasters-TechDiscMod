// FlightModel.cs - one throw, flown outside the game.
//
// The step is the shipped build's airborne step. DiscFlightBehaviour.FixedUpdate measures the
// angle of attack, the airspeed and the three coefficients, pushes lift, drag and a pitching
// moment onto the Rigidbody, bleeds the spin and drags the transverse spin; this integrates the
// same forces on the same step.
//
// The pitching moment turns the disc over, and how it does that is measured rather than assumed.
// `Debug.AttitudeProbeFile` writes the shipped disc's attitude every frame of a throw; reading it
// against the moment the shipped step must have been applying at that frame says the disc's axis
// moves along the torque vector at the quasi-steady gyroscopic rate,
//
//     |du/dt| = |torque| / ((jz - jxy) * mass * |spin|)
//
// with the game's own transverse damping on it - Huckit's denominator, which is (jz - jxy) * mass
// and not the rigid body's own (jz - jxy) * mass^2, so it is about 3 times the ideal symmetric-top
// rate a PhysX tensor would give. The three captured trails are reproduced by that law with the
// tuning at identity: carry within 3.3 m, roll within 2.7 deg, nose within 3.1 deg, and the model's
// roll ends 2.0-2.5 deg short of the game's, which is left as a floor rather than fitted away
// (analysis/tuned-physics/attitude-trails.md, `trail`).
// Integrating the rigid body's Euler equations against its reported angular velocity instead - the
// first thing to try, and tried - turns the axis tens of revolutions a second, because what PhysX
// reports at 52 rad/s across the axis is a nutation its 0.02 s step states and does not integrate.
// This model steps the measured rate, which is why its identity needs no momentScale to match the
// game's own roll.
//
// What is left out, and said so in the tuner's report:
//   - the ground under a real hole is not a plane. A case carries the depth of its own ground
//     below its own release, which is what the recorder measured at the first touch.
//   - a disc below 0.1 m/s is not flown by the aerodynamics: the shipped step switches the
//     rigid body's damping to 1 instead. The model drops the aerodynamics the same way.
//   - the attitude rate is the quasi-steady precession, so a disc whose spin has bled to near
//     zero is not flown: the shipped step's own MoveTowards leaves 0.02 rad per step, and the
//     rate divides by the spin. Below 1 rad/s of spin the model stops moving the attitude, which
//     is where a landed disc's tumbling begins and no comparison is being made anyway.
//
// Wind stays in. AirSpeed subtracts the wind along the airflow the same way the game does, and
// WindPushForce is the shipped formula including its GroundDistance > 1 m gate, so a run with a
// wind in it means the same thing here as it does in game.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TechDiscPhysics
{
    /// <summary>How a throw was released, in the numbers the recorder prints and TechDisc uses.</summary>
    public sealed class ThrowSetup
    {
        public double SpeedMph;
        public double SpinRpm;
        /// <summary>The game's own initialHyzerAngle: positive tilts the disc's top to the
        /// thrower's LEFT, which is hyzer for a right-hand backhand throw. A forehand's negated
        /// angle is already negated by the time the game holds it, so this is taken as read.</summary>
        public double HyzerDeg;
        /// <summary>The game's own initialNoseAngle. Positive is nose DOWN: Unity tilts a
        /// transform downward for a positive X euler, which is the negation of the API's
        /// nose-up-positive.</summary>
        public double NoseAngleDeg;
        public double LaunchElevationDeg;
        public bool Forehand;
        public bool Lefty;
        public string Disc = "";
        public string MoldType = "DistanceDriver";
        public double MassKg = 0.175;
        public double DiameterM = 0.210;
        /// <summary>The mold's turn and fade flight numbers, as the disc pin and the telemetry
        /// row carry them.</summary>
        public double TurnNumber;
        public double FadeNumber;
        /// <summary>The mold's speed and glide ratings. They fly nothing - the curves and the mass
        /// do the flying - but they are what the law reads: plans\tuned-flight-every-disc.md's
        /// transform takes the two accelerations from a mold's own ratings, and a rating nobody
        /// recorded would be a law fitted on a guess.</summary>
        public double SpeedRating;
        public double GlideRating;
        public string Label = "";
    }

    /// <summary>One step of the saved path.</summary>
    public struct FlightSample
    {
        public double TimeSec;
        public double CarryM;
        public double RightM;
        public double HeightM;
        public double SpeedMps;
        public double SpinRpm;
        public double AoaDeg;
        public double TiltDeg;
        /// <summary>The attitude and the angular velocity, in the same signs
        /// Debug.AttitudeProbeFile writes from the shipped disc, so a model path and a recorded
        /// trail can be read line against line.</summary>
        public double RollDeg;
        public double NoseDeg;
        public double OmegaAimRadPerSec;
        public double OmegaRightRadPerSec;
        public double OmegaUpRadPerSec;
    }

    /// <summary>What a flight did, read the way the recorder reads a real throw.</summary>
    public sealed class FlightResult
    {
        public double CarryM;
        public double RightM;
        public double ApexAboveReleaseM;
        public double EndSec;
        public double EndSpinRpm;
        public double EndBelowReleaseM;
        public int Steps;
        public bool RanOutOfTime;
        public List<FlightSample> Path = new List<FlightSample>();

        /// <summary>What this flight was leaning at a named time, read off the saved path.
        /// A time past the last step answers the last step: a disc that has met the ground keeps
        /// the attitude it met it with, so a flight that lands early is wrong by the amount and in
        /// the direction the difference says, rather than by nothing.
        /// Needs `recordPath`; a flight flown without a saved path has nothing to read.</summary>
        public bool SampleAt(double t, out double rollDeg, out double noseDeg, out double heightM)
        {
            rollDeg = double.NaN;
            noseDeg = double.NaN;
            heightM = double.NaN;
            if (Path.Count == 0) return false;
            if (t <= Path[0].TimeSec || Path.Count == 1)
            {
                rollDeg = Path[0].RollDeg;
                noseDeg = Path[0].NoseDeg;
                heightM = Path[0].HeightM;
                return true;
            }
            for (int i = 1; i < Path.Count; i++)
            {
                if (Path[i].TimeSec < t) continue;
                FlightSample a = Path[i - 1], b = Path[i];
                double span = b.TimeSec - a.TimeSec;
                double k = span <= 1e-9 ? 1.0 : (t - a.TimeSec) / span;
                if (k < 0.0) k = 0.0; else if (k > 1.0) k = 1.0;
                rollDeg = a.RollDeg + (b.RollDeg - a.RollDeg) * k;
                noseDeg = a.NoseDeg + (b.NoseDeg - a.NoseDeg) * k;
                heightM = a.HeightM + (b.HeightM - a.HeightM) * k;
                return true;
            }
            FlightSample last = Path[Path.Count - 1];
            rollDeg = last.RollDeg;
            noseDeg = last.NoseDeg;
            heightM = last.HeightM;
            return true;
        }

        public double Get(FlightMetric m)
        {
            switch (m)
            {
                case FlightMetric.Carry: return CarryM;
                case FlightMetric.Right: return RightM;
                case FlightMetric.Apex: return ApexAboveReleaseM;
                case FlightMetric.AirTime: return EndSec;
                case FlightMetric.EndSpin: return EndSpinRpm;
                default: return double.NaN;
            }
        }
    }

    public enum FlightMetric { Carry, Right, Apex, AirTime, EndSpin }

    public static class FlightMetrics
    {
        public static readonly FlightMetric[] All =
            { FlightMetric.Carry, FlightMetric.Right, FlightMetric.Apex, FlightMetric.AirTime };

        public static string Name(FlightMetric m)
        {
            switch (m)
            {
                case FlightMetric.Carry: return "carry";
                case FlightMetric.Right: return "right";
                case FlightMetric.Apex: return "apex";
                case FlightMetric.AirTime: return "airTime";
                case FlightMetric.EndSpin: return "endSpin";
                default: return "?";
            }
        }
    }

    /// <summary>What a flight looked like part way through, at named times.
    ///
    /// The acceptance test judges a lie, which is one point of a flight; the tuning is built by
    /// matching the flight, and a lie alone leaves a hundred ways to reach it. The saved TechDisc
    /// answers carry the disc's quaternion at every sample, and tools\techdisc-flights.py reads it
    /// into the roll and nose below at a fifth, two fifths, three fifths and four fifths of the
    /// flight's own air time and at the touch itself, beside the height at those times - which
    /// says the max height and the shape under it, not only the apex. The signs are the trail's:
    /// roll positive is the disc's top tilted to the thrower's left, nose positive is nose up,
    /// height is above the release.
    ///
    /// The answer's frame is the thrower's frame mirrored: its `y` is positive to the thrower's
    /// RIGHT, where this model's ground frame has y to the left (FlightEngine.RightOf), so the
    /// tool negates it on the way in. Checked against the release rather than assumed: CAP-06 is
    /// asked at `hyzerAngle +10`, launch 8, nose 0, and its saved quaternion at t = 0 reads back
    /// roll +10.1 deg, nose +7.9 deg.</summary>
    public sealed class AttitudeTarget
    {
        /// <summary>How many readings a row may state. tools\techdisc-flights.py writes five;
        /// `Residuals` carries a slot for each of them, and a row that states fewer pays nothing
        /// for the rest.</summary>
        public const int MaxSamples = 5;

        public readonly List<double> TimesSec = new List<double>();
        public readonly List<double> RollDeg = new List<double>();
        public readonly List<double> NoseDeg = new List<double>();
        public readonly List<double> HeightM = new List<double>();

        public int Count { get { return TimesSec.Count; } }
        public bool Has { get { return TimesSec.Count > 0; } }

        /// <summary>One reading, keeping the three series the same length as the times.</summary>
        public void Add(double timeSec, double rollDeg, double noseDeg, double heightM)
        {
            TimesSec.Add(timeSec);
            RollDeg.Add(rollDeg);
            NoseDeg.Add(noseDeg);
            HeightM.Add(heightM);
        }

        public double Time(int i) { return TimesSec[i]; }
        public double Roll(int i) { return RollDeg[i]; }
        public double Nose(int i) { return NoseDeg[i]; }
        public double Height(int i) { return HeightM[i]; }
    }

    /// <summary>What a throw is measured to have done, and how far below its own release its
    /// ground was.</summary>
    public struct FlightTarget
    {
        /// <summary>The flight part way through, when the row states one. A `FlightTarget` built by
        /// hand holds none, which is the same as a row with no attitude columns.</summary>
        public AttitudeTarget Attitude;
        public double GroundBelowReleaseM;
        public double CarryM;
        public double RightM;
        public double ApexAboveReleaseM;
        public double AirTimeSec;
        public double EndSpinRpm;
        public bool HasEndSpin;

        /// <summary>The attitude trail, or an empty one. A struct built by hand has no trail rather
        /// than a broken one, and a row with no trail pays nothing in the residuals.</summary>
        public AttitudeTarget AttitudeOrNone()
        {
            return Attitude ?? new AttitudeTarget();
        }

        public double Get(FlightMetric m)
        {
            switch (m)
            {
                case FlightMetric.Carry: return CarryM;
                case FlightMetric.Right: return RightM;
                case FlightMetric.Apex: return ApexAboveReleaseM;
                case FlightMetric.AirTime: return AirTimeSec;
                case FlightMetric.EndSpin: return EndSpinRpm;
                default: return double.NaN;
            }
        }
    }

    public sealed class FlightCase
    {
        public ThrowSetup Throw;
        public FlightTarget Target;
        public string Source = "";
        public string Origin = "";
        public int Rows = 1;

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "{0} {1}: {2:0.0} mph {3:0} rpm hyzer {4:0.#} nose {5:0.#} launch {6:0.#} on {7}",
                Origin, Throw.Label, Throw.SpeedMph, Throw.SpinRpm, Throw.HyzerDeg,
                Throw.NoseAngleDeg, Throw.LaunchElevationDeg, Throw.Disc);
        }
    }

    /// <summary>The state between steps: the disc's attitude as the game's own tool holds it
    /// (roll about the aim, nose about the lateral, and nothing about the spin axis, which a
    /// disc is symmetric about), its velocity and its position in the ground frame.</summary>
    public sealed class FlightState
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public double RollRad;
        public double NoseRad;
        public double SpinRadPerSec;
        /// <summary>The rigid body's angular velocity in the ground frame. The shipped disc has
        /// one of these and this model now holds it: the pitching moment pushes it, the game's
        /// AngularDragForce damps it, and it is what turns the disc over.</summary>
        public Vec3 OmegaGround;
        public double TimeSec;
        public double ApexM;
        public double LastAoaDeg;
        public double LastSpeedMps;
        public double LastTiltDeg;
        /// <summary>The speed the disc left with. The turn and fade terms are measured against
        /// it: a disc turns while it is still near its release speed and fades as it loses it.</summary>
        public double ReleaseSpeedMps;
        /// <summary>The spin the disc left with, in rad/s. Turn and fade need spin to exist: a
        /// disc that has bled its spin stops turning and fading.</summary>
        public double ReleaseSpinRadPerSec;
        /// <summary>+1 for a right-hand backhand throw, mirrored for a forehand or a lefty throw.
        /// A mold's turn and fade numbers are written for a right-hand backhand, so the sideways
        /// drift they produce mirrors with the arm, the same way the game mirrors the spin.</summary>
        public double ArmSign = 1.0;

        public double SpinRpm { get { return Math.Abs(SpinRadPerSec) * 60.0 / (2.0 * Math.PI); } }
    }

    public static class FlightEngine
    {
        public const double AirDensity = 1.18;
        public const double Gravity = 9.81;
        public const double FixedStepSec = GameStep.FixedStepSec;
        public const double MphToMps = 0.44704;
        /// <summary>Below this the shipped step stops flying the disc aerodynamically.</summary>
        public const double AeroMinSpeedMps = 0.1;
        /// <summary>WindPushForce only pushes while the disc is this above the ground.</summary>
        public const double WindPushHeightM = 1.0;

        /// <summary>
        /// The game builds the spin with AddTorque(transform.up * rpm), and the precession that
        /// PhysX then produces in Unity's left-handed frame is the mirror of the right-hand-rule
        /// direction the game's own Huckit tool writes. Measured, not reasoned: the baseline rows
        /// of analysis\flight-comparison\per-condition.csv drift 12 to 17 m to the thrower's LEFT
        /// from a flat release, and the unmirrored rate carries them the same distance to the
        /// right. The mirror is on the spin only, which is the only thing precession reads, so it
        /// leaves the tilt and the aerodynamics as the game measures them.
        /// </summary>
        public const double RightHandBackhandSpinSign = -1.0;

        /// <summary>Convert the model's ground frame to the recorder's names: carry along the
        /// aim, right positive to the thrower's right (the ground frame's y is the thrower's
        /// left), height above the release.</summary>
        public static double RightOf(Vec3 groundPosition) { return -groundPosition.Y; }

        public static FlightState Release(ThrowSetup t, DiscSpec disc, AeroTuning tuning)
        {
            double speed = t.SpeedMph * MphToMps;
            double elev = t.LaunchElevationDeg * Math.PI / 180.0;

            FlightState s = new FlightState();
            s.Velocity = new Vec3(speed * Math.Cos(elev), 0, speed * Math.Sin(elev));
            s.Position = Vec3.Zero;
            s.RollRad = t.HyzerDeg * Math.PI / 180.0 * (t.Lefty ? -1.0 : 1.0);
            s.NoseRad = -t.NoseAngleDeg * Math.PI / 180.0;

            // Huckit's own release: the disc's attitude is its hyzer and nose, and the launch
            // angle is added on as the disc's nose seen from the aim, so a disc released flat to
            // its own path has its plane along the path.
            Mat3 g2d = Mat3.GroundDisc(s.RollRad, s.NoseRad, 0);
            Vec3 added = g2d.Multiply(new Vec3(0, elev, 0));
            s.RollRad += added.X;
            s.NoseRad += added.Y;

            double spinDir = (t.Forehand ? -1.0 : 1.0) * (t.Lefty ? -1.0 : 1.0);
            s.ArmSign = spinDir;
            s.SpinRadPerSec = RightHandBackhandSpinSign * spinDir * t.SpinRpm * 2.0 * Math.PI / 60.0;
            // The shipped release is `rb.AddTorque(transform.up * rpmRad, ForceMode.VelocityChange)`:
            // a velocity change, so the angular velocity is that vector and nothing else, and the
            // disc starts with no transverse spin. The mirror on the spin number is the reflection
            // between Unity's left-handed world and this frame - x along the aim, y to the
            // thrower's left, z up is a right-handed frame - which is also why a right-hand
            // backhand disc's angular velocity reads negative about its own axis here.
            Vec3 releaseUp = new Vec3(g2d.M20, g2d.M21, g2d.M22);
            s.OmegaGround = releaseUp * s.SpinRadPerSec;
            s.TimeSec = 0;
            s.ApexM = 0;
            s.ReleaseSpeedMps = speed > 1e-9 ? speed : 1e-9;
            s.ReleaseSpinRadPerSec = Math.Abs(s.SpinRadPerSec) > 1e-9 ? Math.Abs(s.SpinRadPerSec) : 1e-9;
            return s;
        }

        /// <summary>One physics step. groundBelowReleaseM is where this case's ground sits below
        /// its release, which is also what WindPushForce's height gate is measured against.</summary>
        public static void Step(FlightState s, DiscSpec disc, AeroTuning tuning, Vec3 wind,
                                double groundBelowReleaseM, double dt)
        {
            double speed = s.Velocity.Length();
            Mat3 g2d = Mat3.GroundDisc(s.RollRad, s.NoseRad, 0);
            Mat3 d2g = Mat3.DiscGround(s.RollRad, s.NoseRad, 0);

            double iPrecess = disc.PrecessionInertia;

            // AngularDragForce: the component about the disc's own axis moved toward 0 by
            // SpinBleedRadPerStep. The transverse components it also scales by (1 - 0.05) are the
            // quasi-steady part of the precession, so they arrive as transverseDragPerStep on the
            // drift rate below rather than as a second state the model would have to hold.
            Vec3 discUp = new Vec3(g2d.M20, g2d.M21, g2d.M22);
            double spin = MoveTowards(s.SpinRadPerSec, 0.0, tuning.SpinBleedRadPerStep);
            double transverseDrag = 1.0 - tuning.TransverseDragPerStep;
            if (transverseDrag < 0.0) transverseDrag = 0.0;

            Vec3 accel = new Vec3(0, 0, -Gravity);
            Vec3 attitudeRate = Vec3.Zero;
            double beta = 0;
            double aoa = s.LastAoaDeg;

            if (speed > AeroMinSpeedMps)
            {
                Vec3 fwd = s.Velocity.Normalized();
                Vec3 velDisc = g2d.Multiply(s.Velocity);
                beta = -Math.Atan2(velDisc.Y, velDisc.X);
                Mat3 d2s = Mat3.DiscSlip(beta);
                Vec3 velSlip = d2s.Multiply(velDisc);
                // The angle the disc really flies at, and the angle the three curves are read at.
                // `aoaOffsetDeg` moves only the reading: the shipped step measures the angle of
                // attack once and hands it to GetCl/GetCd/GetCm, and nothing else in the step uses
                // it - the lift direction comes from the disc's own attitude and the airspeed from
                // its velocity. The model used to fold the offset into the one angle it had, so the
                // offset also swung the lift and drag frame by that angle and bought carry the game
                // cannot buy. Measured against a tuned disc's own trail (`trail` on
                // analysis\flight-comparison\data\attitude-capT.csv, the Captain of
                // analysis\flight-comparison\data\attitude-cap.csv thrown with the tuning of
                // analysis\tuned-physics\tuned-flight.cfg): the model's carry ran 4 to 17 m past the
                // game's for an offset of 0.8 to 3.4 degrees, which is most of the distance the
                // acceptance round found the tuned game short by.
                aoa = -Math.Atan2(velSlip.Z, velSlip.X);
                double aoaRead = aoa + tuning.AoaOffsetDeg * Math.PI / 180.0;

                // AirSpeed: the wind's component along the airflow subtracted from the speed, and
                // the forces the shipped step builds from it: 0.5 * airDensity * airspeed^2 * area.
                double airspeed = speed - Vec3.Dot(wind, fwd);
                double qDyn = 0.59 * airspeed * airspeed * disc.AreaM2;

                double cl = tuning.LiftAt(aoaRead, disc.Lift);
                double cd = tuning.DragAt(aoaRead, disc.Drag);
                double cm = tuning.MomentAt(aoaRead, disc.Moment);

                double drag = qDyn * cd;
                double lift = qDyn * cl;
                double moment = qDyn * disc.DiameterM * cm;

                // Gravity read in the wind frame, the way Huckit sums it with lift and drag.
                Vec3 weight = new Vec3(0, 0, -Gravity * disc.MassKg);
                Vec3 weightWind = Mat3.SlipWind(aoa).Multiply(d2s.Multiply(g2d.Multiply(weight)));

                Vec3 accelWind = new Vec3((weightWind.X - drag) / disc.MassKg,
                                          weightWind.Y / disc.MassKg,
                                          (weightWind.Z + lift) / disc.MassKg);
                Vec3 accelSlip = Mat3.WindSlip(aoa).Multiply(accelWind);
                accel = d2g.Multiply(Mat3.SlipDisc(beta).Multiply(accelSlip));

                // The pitching moment's precession. The shipped step puts the torque
                // `windCoordinateTransform.right * num * -1f` on the rigid body, with
                // num = 0.59 * airspeed^2 * area * diameter * cm, and the trails say the disc's
                // axis then moves along that torque vector at num / ((jz - jxy) * mass * spin).
                // Unity's world is left-handed and this frame is its mirror, which flips both the
                // spin and the torque, and the two flips leave the drift rate along the airflow's
                // sideways axis with the sign written here: a nose-up disc banks toward hyzer,
                // which is the fade a right-hand backhand throw drifts to the thrower's left.
                // The rate itself carries the spin's sign, because that is what a gyroscopic axis
                // answers with: dL/dt = torque with L along the disc's axis at I*spin, so the axis
                // walks one way for a backhand and the other for a forehand. `ArmSign` is that
                // mirror - the same one the turn and fade term below is multiplied by, and the
                // reason `AForehandDiscDriftsTheOtherWayFromABackhandDisc` holds.
                Vec3 vHat = s.Velocity.Normalized();
                Vec3 windUp = (discUp - vHat * Vec3.Dot(discUp, vHat)).Normalized();
                Vec3 windRight = Vec3.Cross(vHat, windUp);
                double precess = Math.Abs(spin) > 1e-3 && iPrecess > 1e-12
                    ? moment * transverseDrag / (iPrecess * Math.Abs(spin))
                    : 0.0;
                attitudeRate = windRight * (-precess * s.ArmSign);

                // The mold's turn and fade, in the shape TechDisc's model uses them: turn while
                // the disc is still fast, fade as it slows, both sideways along the aim line.
                // Zero coefficients leave this term out, which is the game as it flies today.
                double fraction = speed / s.ReleaseSpeedMps;
                if (fraction > 1.0) fraction = 1.0;
                double turnAccel = -(disc.Turn * tuning.TurnAccelPerTurnNumber) * fraction * fraction
                                   - (disc.Fade * tuning.FadeAccelPerFadeNumber) * (1.0 - fraction);
                double spinRatio = Math.Abs(spin) / s.ReleaseSpinRadPerSec;
                if (spinRatio > 1.0) spinRatio = 1.0;
                turnAccel *= spinRatio * s.ArmSign;
                accel += new Vec3(0, -turnAccel, 0);

                if (wind.Length() > 1e-12 && s.Position.Z + groundBelowReleaseM > WindPushHeightM)
                    accel += WindPush(wind, fwd, g2d, disc.MassKg);
            }

            Vec3 pos = s.Position + s.Velocity * dt + accel * (0.5 * dt * dt);
            s.Velocity = s.Velocity + accel * dt;

            // The attitude: the disc's axis walked along the precession rate for one step, and the
            // two angles the model carries read back off it. Nothing here depends on the angle the
            // disc has spun to, because a disc's aerodynamics do not either.
            Vec3 up = (discUp + attitudeRate * dt).Normalized();
            double nx = up.X;
            if (nx > 1.0) nx = 1.0; else if (nx < -1.0) nx = -1.0;
            s.NoseRad = -Math.Asin(nx);
            s.RollRad = Math.Atan2(up.Y, up.Z);
            // The angular velocity the rigid body would be holding to move its axis this way: the
            // spin about the disc's axis plus the transverse part that carries the drift. Written
            // out so a model path and a Debug.AttitudeProbeFile trail can be read line against line.
            s.OmegaGround = up * spin - Vec3.Cross(attitudeRate, up);

            s.Position = pos;
            s.SpinRadPerSec = spin;
            s.TimeSec += dt;
            if (pos.Z > s.ApexM) s.ApexM = pos.Z;

            s.LastAoaDeg = aoa * 180.0 / Math.PI;
            s.LastSpeedMps = speed;
            double d = Vec3.Dot(up, Vec3.Up);
            s.LastTiltDeg = Math.Acos(d > 1 ? 1 : d < -1 ? -1 : d) * 180.0 / Math.PI;
        }

        /// <summary>`Mathf.MoveTowards`, which is what the shipped AngularDragForce bleeds the
        /// spin with: at most this much per step, and it does not overshoot 0.</summary>
        private static double MoveTowards(double current, double target, double maxDelta)
        {
            if (maxDelta <= 0.0) return current;
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        /// <summary>WindPushForce, as shipped: a fraction of the wind vector, the fraction built
        /// from how square-on the wind is to the disc and to the line of flight.</summary>
        private static Vec3 WindPush(Vec3 wind, Vec3 fwd, Mat3 g2d, double massKg)
        {
            Vec3 windNorm = wind.Normalized();
            Vec3 up = new Vec3(g2d.M20, g2d.M21, g2d.M22);
            double du = Vec3.Dot(up, windNorm);
            double angleDeg = Math.Acos(du > 1 ? 1 : du < -1 ? -1 : du) * 180.0 / Math.PI;

            // The shipped code reads atan2(v.z, v.x) in Unity's names. This frame's forward is
            // the game's z and its left is the game's -x, so the same pair is read here as
            // atan2(x, -y).
            double courseDeg = Math.Atan2(fwd.X, -fwd.Y) * 180.0 / Math.PI;
            double windDeg = Math.Atan2(windNorm.X, -windNorm.Y) * 180.0 / Math.PI;
            double delta = (windDeg - courseDeg + 180.0) % 360.0 - 180.0;
            double crossTerm = Math.Abs(Math.Sin(delta * Math.PI / 180.0));

            double along = 0.01 * crossTerm;
            double side = Math.Min(Math.Abs(90.0 - angleDeg), 90.0) / 90.0 * 0.1 * crossTerm;
            // AddForce with ForceMode.Force: the force divided by the mass is the acceleration.
            return wind * ((along + side) / massKg);
        }

        /// <summary>Run a throw to its ground, or to maxSec. The crossing of the ground is
        /// interpolated, so carry and air time are the crossing's and not the last step's.</summary>
        public static FlightResult Simulate(ThrowSetup t, DiscSpec disc, AeroTuning tuning, Vec3 wind,
                                            double groundBelowReleaseM, double maxSec = 20.0,
                                            double dt = FixedStepSec, bool recordPath = false)
        {
            FlightState s = Release(t, disc, tuning);
            FlightResult r = new FlightResult();
            double planeY = -groundBelowReleaseM;
            double prevZ = s.Position.Z;
            Vec3 prevPos = s.Position;

            int steps = 0;
            if (recordPath) AddSample(r, s);
            while (s.TimeSec < maxSec)
            {
                steps++;
                Step(s, disc, tuning, wind, groundBelowReleaseM, dt);
                if (recordPath) AddSample(r, s);

                if (s.Position.Z <= planeY && s.Position.Z < prevZ)
                {
                    double f = prevZ > planeY ? (prevZ - planeY) / (prevZ - s.Position.Z) : 1.0;
                    if (f < 0) f = 0;
                    if (f > 1) f = 1;
                    Vec3 crossed = prevPos + (s.Position - prevPos) * f;
                    r.CarryM = crossed.X;
                    r.RightM = RightOf(crossed);
                    r.EndSec = s.TimeSec - dt * (1.0 - f);
                    r.EndBelowReleaseM = crossed.Z;
                    r.EndSpinRpm = s.SpinRpm;
                    r.ApexAboveReleaseM = s.ApexM;
                    r.Steps = steps;
                    r.RanOutOfTime = false;
                    return r;
                }
                prevZ = s.Position.Z;
                prevPos = s.Position;
            }
            r.CarryM = s.Position.X;
            r.RightM = RightOf(s.Position);
            r.EndSec = s.TimeSec;
            r.EndBelowReleaseM = s.Position.Z;
            r.EndSpinRpm = s.SpinRpm;
            r.ApexAboveReleaseM = s.ApexM;
            r.Steps = steps;
            r.RanOutOfTime = true;
            return r;
        }

        private static void AddSample(FlightResult r, FlightState s)
        {
            r.Path.Add(new FlightSample
            {
                TimeSec = s.TimeSec,
                CarryM = s.Position.X,
                RightM = RightOf(s.Position),
                HeightM = s.Position.Z,
                SpeedMps = s.LastSpeedMps,
                SpinRpm = -s.SpinRadPerSec * 30.0 / Math.PI,
                AoaDeg = s.LastAoaDeg,
                TiltDeg = s.LastTiltDeg,
                RollDeg = s.RollRad * 180.0 / Math.PI,
                NoseDeg = s.NoseRad * 180.0 / Math.PI,
                // The trail's omega columns are the rigid body's angular velocity read on the
                // aim axes in Unity's left-handed world; this frame is its mirror, and an angular
                // velocity is a pseudovector, so each component is negated on the way across
                // (which is the same reflection as the mirrored spin).
                OmegaAimRadPerSec = -s.OmegaGround.X,
                OmegaRightRadPerSec = s.OmegaGround.Y,
                OmegaUpRadPerSec = -s.OmegaGround.Z,
            });
        }
    }
}
