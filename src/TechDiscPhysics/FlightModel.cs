// FlightModel.cs - one throw, flown outside the game.
//
// The step is the shipped build's airborne step. DiscFlightBehaviour.FixedUpdate measures the
// angle of attack, the airspeed and the three coefficients, pushes lift, drag and a pitching
// moment onto the Rigidbody, bleeds the spin and drags the transverse spin; Huckit's own
// simulation says what the pitching moment does to the disc's attitude - a gyroscopic precession
// rate of -mom / (spin * (jxy - jz) * mass), written out by the developers in Huckit.cs line for
// line - and that rate is the disc rolling over, which is the whole of turn and fade.
//
// What is left out, and said so in the tuner's report:
//   - PhysX nutates the disc under the same torque; Huckit's rate is the quasi-steady part of it.
//     TransverseDragPerStep is the knob the game's own AngularDragForce gives the mod, so the
//     difference between the two is tunable rather than hidden.
//   - the ground under a real hole is not a plane. A case carries the depth of its own ground
//     below its own release, which is what the recorder measured at the first touch.
//   - a disc below 0.1 m/s is not flown by the aerodynamics: the shipped step switches the
//     rigid body's damping to 1 instead. The model drops the aerodynamics the same way.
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

    /// <summary>What a throw is measured to have done, and how far below its own release its
    /// ground was.</summary>
    public struct FlightTarget
    {
        public double GroundBelowReleaseM;
        public double CarryM;
        public double RightM;
        public double ApexAboveReleaseM;
        public double AirTimeSec;
        public double EndSpinRpm;
        public bool HasEndSpin;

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

            double iUp = disc.IUp;
            double iTrans = disc.ITransverse;

            // The spin about the disc's own axis is bled toward 0 by the game's AngularDragForce
            // (MoveTowards the body frame's y toward 0 by 0.02 each step).
            double spin = s.SpinRadPerSec;
            double bleed = tuning.SpinBleedRadPerStep;
            if (spin > 0) spin = Math.Max(spin - bleed, 0);
            else if (spin < 0) spin = Math.Min(spin + bleed, 0);

            Vec3 accel = new Vec3(0, 0, -Gravity);
            Vec3 rotSlip = Vec3.Zero;
            double beta = 0;
            double aoa = s.LastAoaDeg;

            if (speed > AeroMinSpeedMps)
            {
                Vec3 fwd = s.Velocity.Normalized();
                Vec3 velDisc = g2d.Multiply(s.Velocity);
                beta = -Math.Atan2(velDisc.Y, velDisc.X);
                Mat3 d2s = Mat3.DiscSlip(beta);
                Vec3 velSlip = d2s.Multiply(velDisc);
                aoa = -Math.Atan2(velSlip.Z, velSlip.X) + tuning.AoaOffsetDeg * Math.PI / 180.0;

                // AirSpeed: the wind's component along the airflow subtracted from the speed, and
                // the forces the shipped step builds from it: 0.5 * airDensity * airspeed^2 * area.
                double airspeed = speed - Vec3.Dot(wind, fwd);
                double qDyn = 0.59 * airspeed * airspeed * disc.AreaM2;

                double cl = tuning.LiftAt(aoa, disc.Lift);
                double cd = tuning.DragAt(aoa, disc.Drag);
                double cm = tuning.MomentAt(aoa, disc.Moment);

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

                // The gyroscopic precession of the pitching moment into a roll about the flight
                // direction. Huckit: rot_s.x = -mom / (spin * (jxy - jz) * mass). A positive rate
                // rolls the disc's top toward the ground frame's +y, the thrower's left, which is
                // more hyzer for a right-hand backhand throw - the fade. The game's transverse
                // drag takes a fraction of that roll away each step.
                double denom = spin * (iTrans - iUp);
                double rollRate = Math.Abs(denom) > 1e-12
                    ? -moment / denom * (1.0 - tuning.TransverseDragPerStep)
                    : 0;
                rotSlip = new Vec3(rollRate, 0, 0);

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

            Vec3 rotGround = d2g.Multiply(Mat3.SlipDisc(beta).Multiply(rotSlip));
            s.RollRad += rotGround.X * dt;
            s.NoseRad += rotGround.Y * dt;

            s.Position = pos;
            s.SpinRadPerSec = spin;
            s.TimeSec += dt;
            if (pos.Z > s.ApexM) s.ApexM = pos.Z;

            s.LastAoaDeg = aoa * 180.0 / Math.PI;
            s.LastSpeedMps = speed;
            Vec3 up = new Vec3(g2d.M20, g2d.M21, g2d.M22);
            double d = Vec3.Dot(up, Vec3.Up);
            s.LastTiltDeg = Math.Acos(d > 1 ? 1 : d < -1 ? -1 : d) * 180.0 / Math.PI;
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
                SpinRpm = s.SpinRpm,
                AoaDeg = s.LastAoaDeg,
                TiltDeg = s.LastTiltDeg,
            });
        }
    }
}
