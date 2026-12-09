// AeroMath.cs - the arithmetic the disc's flight is built from.
//
// Compiled into the offline tuner (src\TechDiscPhysics), its tests, and the plugin, which runs
// the same arithmetic the tuner fitted. Files shared between projects the way MiniJson.cs and
// TechDiscPayload.cs already are, so a number cannot be read one way by the fit and another way
// by the game.
//
// Everything here is copied from the shipped build, not invented:
//   _sandbox\decomp2\all\Dgm\DiscFlightBehaviour.cs        the airborne step (lift, drag, moment, wind, damping)
//   _sandbox\decomp2\all\Dgm\DiscFlightCurves.cs          the curve asset and the mold presets written in code
//   _sandbox\decomp2\all\Huckit\Huckit.cs and Huckit\T.cs  the game's own flight simulation, in ground /
//                                                          disc / slip / wind frames, with the gyroscopic
//                                                          precession rate the developers wrote out themselves
//   _sandbox\decomp2\all\Dgm\DiscMold.cs                   jxy, jz, mass, diameter per mold
//
// Frames are Huckit's, which is the game's own way of saying it. The ground frame is right
// handed with x along the aim, y to the thrower's LEFT and z up - T.ToUnityCoord(v) = (v.x, v.z,
// v.y) is the map to Unity, so Huckit's y is Unity's z and the thrower's right is -y. Every
// reported number is turned back into the recorder's names: carry along the aim, right positive
// to the thrower's right, apex above the release.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscPhysics
{
    /// <summary>The game's own fixed step. The shipped aerodynamic step scales every per-step
    /// amount by Time.fixedDeltaTime / 0.02 - AngularDragForce's TimeStepFactor - so a tuning's
    /// per-step number is read against this one, and the tuner's FlightEngine steps at it. It
    /// lives here rather than in the integrator because the plugin reads a tuning through
    /// AeroTuning.cs and must convert a per-second amount to the game's step without the
    /// integrator.</summary>
    public static class GameStep
    {
        public const double FixedStepSec = 0.02;
    }

    public struct Vec3
    {
        public double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec3 Zero { get { return new Vec3(0, 0, 0); } }
        public static Vec3 Up { get { return new Vec3(0, 0, 1); } }          // the ground frame's up is z
        public static Vec3 Forward { get { return new Vec3(1, 0, 0); } }     // along the aim
        public static Vec3 Left { get { return new Vec3(0, 1, 0); } }        // the thrower's left
        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator *(Vec3 a, double s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public double Length() { return Math.Sqrt(X * X + Y * Y + Z * Z); }
        public static double Dot(Vec3 a, Vec3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }
        public Vec3 Normalized()
        {
            double l = Length();
            return l > 1e-12 ? new Vec3(X / l, Y / l, Z / l) : Zero;
        }
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:F3}, {1:F3}, {2:F3})", X, Y, Z);
        }
    }

    /// <summary>
    /// A frame change, held as the four rows Huckit's T.cs builds: the rows are the target
    /// frame's basis vectors written in the source frame, and Multiply(v) reads a vector in the
    /// source frame as one in the target frame. Written out in that order rather than derived
    /// from Euler-angle helpers, so the model's frames are the shipped tool's frames key for key.
    /// </summary>
    public struct Mat3
    {
        public double M00, M01, M02, M10, M11, M12, M20, M21, M22;

        public Mat3(double a00, double a01, double a02, double a10, double a11, double a12,
                    double a20, double a21, double a22)
        {
            M00 = a00; M01 = a01; M02 = a02;
            M10 = a10; M11 = a11; M12 = a12;
            M20 = a20; M21 = a21; M22 = a22;
        }

        public Vec3 Multiply(Vec3 v)
        {
            return new Vec3(M00 * v.X + M01 * v.Y + M02 * v.Z,
                            M10 * v.X + M11 * v.Y + M12 * v.Z,
                            M20 * v.X + M21 * v.Y + M22 * v.Z);
        }

        public Mat3 Multiply(Mat3 b)
        {
            return new Mat3(
                M00 * b.M00 + M01 * b.M10 + M02 * b.M20, M00 * b.M01 + M01 * b.M11 + M02 * b.M21, M00 * b.M02 + M01 * b.M12 + M02 * b.M22,
                M10 * b.M00 + M11 * b.M10 + M12 * b.M20, M10 * b.M01 + M11 * b.M11 + M12 * b.M21, M10 * b.M02 + M11 * b.M12 + M12 * b.M22,
                M20 * b.M00 + M21 * b.M10 + M22 * b.M20, M20 * b.M01 + M21 * b.M11 + M22 * b.M21, M20 * b.M02 + M21 * b.M12 + M22 * b.M22);
        }

        /// ground -> disc, at the disc's attitude (roll about x, nose about y, 0 about z).
        public static Mat3 GroundDisc(double rollRad, double noseRad, double zRad)
        {
            double cx = Math.Cos(rollRad), cy = Math.Cos(noseRad), cz = Math.Cos(zRad);
            double sx = Math.Sin(rollRad), sy = Math.Sin(noseRad), sz = Math.Sin(zRad);
            return new Mat3(
                cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz,
                cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz,
                -sy, sx * cy, cx * cy);
        }

        /// disc -> ground, the transpose of the same rotation.
        public static Mat3 DiscGround(double rollRad, double noseRad, double zRad)
        {
            double cx = Math.Cos(rollRad), cy = Math.Cos(noseRad), cz = Math.Cos(zRad);
            double sx = Math.Sin(rollRad), sy = Math.Sin(noseRad), sz = Math.Sin(zRad);
            return new Mat3(
                cy * cz, cy * sz, -sy,
                sx * sy * cz - cx * sz, sx * sy * sz + cx * cz, sx * cy,
                cx * sy * cz + sx * sz, cx * sy * sz - sx * cz, cx * cy);
        }

        /// disc -> slip: about the disc's spin axis, so the slip frame's x lies along the
        /// velocity's projection on the disc's plane.
        public static Mat3 DiscSlip(double betaRad)
        {
            double c = Math.Cos(betaRad), s = Math.Sin(betaRad);
            return new Mat3(c, -s, 0, s, c, 0, 0, 0, 1);
        }

        public static Mat3 SlipDisc(double betaRad)
        {
            double c = Math.Cos(betaRad), s = Math.Sin(betaRad);
            return new Mat3(c, s, 0, -s, c, 0, 0, 0, 1);
        }

        /// slip -> wind: about the slip frame's y, so the wind frame's x is the velocity itself
        /// and its z is the disc's up seen across the airflow - the windCoordinateTransform.up
        /// the game's lift is pushed along.
        public static Mat3 SlipWind(double alphaRad)
        {
            double c = Math.Cos(alphaRad), s = Math.Sin(alphaRad);
            return new Mat3(c, 0, -s, 0, 1, 0, s, 0, c);
        }

        public static Mat3 WindSlip(double alphaRad)
        {
            double c = Math.Cos(alphaRad), s = Math.Sin(alphaRad);
            return new Mat3(c, 0, s, 0, 1, 0, -s, 0, c);
        }
    }

    /// <summary>
    /// A coefficient curve keyed by angle of attack in radians. Unity's AnimationCurve.Evaluate
    /// is a cubic Hermite through its keys with tangents taken from the neighbours, so this is
    /// one too, and outside the keys it holds the end value as an AnimationCurve does.
    /// </summary>
    public sealed class AeroCurve
    {
        private readonly double[] _angles;
        private readonly double[] _values;

        public AeroCurve(double[] anglesRadians, double[] values)
        {
            if (anglesRadians == null) throw new ArgumentNullException("anglesRadians");
            if (values == null) throw new ArgumentNullException("values");
            if (anglesRadians.Length != values.Length)
                throw new ArgumentException("the angle and value tables are different lengths");
            if (anglesRadians.Length < 2) throw new ArgumentException("a curve needs at least two keys");
            _angles = (double[])anglesRadians.Clone();
            _values = (double[])values.Clone();
            for (int i = 1; i < _angles.Length; i++)
                if (_angles[i] <= _angles[i - 1])
                    throw new ArgumentException("the angles must rise at key " + i);
        }

        public int KeyCount { get { return _angles.Length; } }
        public double Angle(int i) { return _angles[i]; }
        public double Value(int i) { return _values[i]; }
        public double MinAngle { get { return _angles[0]; } }
        public double MaxAngle { get { return _angles[_angles.Length - 1]; } }

        public double Evaluate(double angleRadians)
        {
            if (angleRadians <= _angles[0]) return _values[0];
            if (angleRadians >= _angles[_angles.Length - 1]) return _values[_values.Length - 1];
            int i = 0;
            while (i + 2 < _angles.Length && _angles[i + 1] <= angleRadians) i++;
            double h = _angles[i + 1] - _angles[i];
            double t = (angleRadians - _angles[i]) / h;
            double m0 = Tangent(i), m1 = Tangent(i + 1);
            double t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * _values[i] + (t3 - 2 * t2 + t) * h * m0
                 + (-2 * t3 + 3 * t2) * _values[i + 1] + (t3 - t2) * h * m1;
        }

        private double Tangent(int i)
        {
            if (i == 0) return (_values[1] - _values[0]) / (_angles[1] - _angles[0]);
            if (i == _angles.Length - 1)
                return (_values[_values.Length - 1] - _values[_values.Length - 2])
                     / (_angles[_angles.Length - 1] - _angles[_angles.Length - 2]);
            return (_values[i + 1] - _values[i - 1]) / (_angles[i + 1] - _angles[i - 1]);
        }
    }

    /// <summary>
    /// The three coefficient sets DiscFlightCurves writes onto itself from its own context
    /// menu: SetAnimationCurvesDriver, SetAnimationCurvesMid and SetAnimationCurvesPutter, key
    /// for key as the shipped build lists them. They are the starting basis for the tuned
    /// engine: the curve asset a mold actually flies is not in this repo, and the tuner's first
    /// stage fits the model against the game's own measured flights, which is where a shipped
    /// asset that differs from these tables shows up as calibration residual. A curve table read
    /// from the shipped asset replaces them: --curves takes one, and its rows are the disc's own
    /// keys rather than these guesses. Nothing writes such a file yet, which is why stage 1 has
    /// something to correct at all.
    /// </summary>
    public static class GameCurvePresets
    {
        /// <summary>The 26 key angles, in radians, that all three presets share.</summary>
        public static readonly double[] Angles =
        {
            -1.570796327, -0.5235987756, -0.0872664626, -0.06981317008, -0.05235987756, -0.03490658504,
            -0.01745329252, 0.0, 0.01745329252, 0.03490658504, 0.05235987756, 0.06981317008, 0.0872664626,
            0.1047197551, 0.1221730476, 0.1396263402, 0.1570796327, 0.1745329252, 0.1919862177, 0.2094395102,
            0.2268928028, 0.2443460953, 0.2617993878, 0.7853981634, 0.872664626, 1.570796327,
        };

        public static readonly double[] DriverCl =
        {
            0.0, -0.5, -0.034, 0.007, 0.045, 0.076, 0.108, 0.15, 0.179, 0.212, 0.25, 0.286, 0.323, 0.357,
            0.405, 0.463, 0.507, 0.547, 0.591, 0.637, 0.68, 0.73, 0.775, 2.0, 1.0, 0.0,
        };
        public static readonly double[] DriverCd =
        {
            0.2, 0.2, 0.057, 0.051, 0.053, 0.051, 0.052, 0.056, 0.06, 0.062, 0.073, 0.075, 0.084, 0.089,
            0.102, 0.118, 0.127, 0.141, 0.153, 0.167, 0.185, 0.199, 0.22, 0.7, 0.5, 0.6,
        };
        public static readonly double[] DriverCm =
        {
            0.0, -0.15, -0.059, -0.048, -0.04, -0.035, -0.026, -0.02, -0.017, -0.01, -0.004, 0.001, 0.009,
            0.018, 0.02, 0.024, 0.031, 0.038, 0.05, 0.057, 0.064, 0.071, 0.081, 0.24, 0.02, 0.0,
        };
        public static readonly double[] MidCl =
        {
            0.0, -0.5, -0.121, -0.088, -0.061, -0.017, 0.014, 0.053, 0.091, 0.142, 0.182, 0.235, 0.285,
            0.336, 0.38, 0.423, 0.464, 0.509, 0.551, 0.59, 0.637, 0.68, 0.724, 1.5, 0.75, 0.0,
        };
        public static readonly double[] MidCd =
        {
            0.4, 0.25, 0.065, 0.054, 0.054, 0.058, 0.063, 0.067, 0.076, 0.076, 0.086, 0.095, 0.105, 0.109,
            0.124, 0.13, 0.143, 0.159, 0.17, 0.184, 0.198, 0.215, 0.233, 0.7, 0.5, 0.6,
        };
        public static readonly double[] MidCm =
        {
            0.0, -0.1, -0.028, -0.024, -0.023, -0.018, -0.016, -0.015, -0.013, -0.013, -0.012, -0.011,
            -0.007, -0.003, -0.002, 0.002, 0.007, 0.013, 0.018, 0.026, 0.029, 0.035, 0.041, 0.2, 0.02, 0.0,
        };
        public static readonly double[] PutterCl =
        {
            0.0, -1.0, -0.088, -0.049, -0.009, 0.034, 0.093, 0.154, 0.21, 0.256, 0.304, 0.343, 0.383,
            0.426, 0.468, 0.508, 0.549, 0.591, 0.631, 0.672, 0.702, 0.74, 0.78, 1.6, 0.8, 0.0,
        };
        public static readonly double[] PutterCd =
        {
            0.4, 0.188, 0.076, 0.071, 0.07, 0.072, 0.072, 0.084, 0.088, 0.085, 0.102, 0.117, 0.133, 0.141,
            0.157, 0.174, 0.189, 0.203, 0.216, 0.226, 0.245, 0.266, 0.281, 0.7, 0.5, 0.6,
        };
        public static readonly double[] PutterCm =
        {
            0.0, -0.08, -0.015, -0.016, -0.011, -0.01, -0.013, -0.018, -0.018, -0.017, -0.014, -0.014,
            -0.011, -0.008, -0.005, 0.0, 0.005, 0.009, 0.011, 0.02, 0.024, 0.032, 0.039, 0.23, 0.02, 0.0,
        };

        public static AeroCurve Curve(double[] angles, double[] values) { return new AeroCurve(angles, values); }

        public static AeroCurve Lift(MoldClass m)
        {
            return Curve(Angles, m == MoldClass.Putter ? PutterCl : m == MoldClass.Midrange ? MidCl : DriverCl);
        }
        public static AeroCurve Drag(MoldClass m)
        {
            return Curve(Angles, m == MoldClass.Putter ? PutterCd : m == MoldClass.Midrange ? MidCd : DriverCd);
        }
        public static AeroCurve Moment(MoldClass m)
        {
            return Curve(Angles, m == MoldClass.Putter ? PutterCm : m == MoldClass.Midrange ? MidCm : DriverCm);
        }
    }

    /// <summary>Which of the game's three curve presets a mold flies. The game's MouldType has
    /// five values; Putter and Midrange have their own presets and the three kinds of driver
    /// share the driver one.</summary>
    public enum MoldClass { Putter, Midrange, Driver }

    public static class Molds
    {
        /// DiscMold.CalculateInertiaConstants, per MouldType.
        public static void Inertia(string moldType, out double jxy, out double jz)
        {
            string t = (moldType ?? "").Trim();
            if (t.Equals("Putter", StringComparison.OrdinalIgnoreCase)) { jxy = 0.00423; jz = 0.00846; return; }
            if (t.Equals("Midrange", StringComparison.OrdinalIgnoreCase)) { jxy = 0.00406; jz = 0.00815; return; }
            jxy = 0.00386; jz = 0.0077;   // FairwayDriver, ControlDriver, DistanceDriver
        }

        public static MoldClass ClassOf(string moldType)
        {
            string t = (moldType ?? "").Trim();
            if (t.Equals("Putter", StringComparison.OrdinalIgnoreCase)) return MoldClass.Putter;
            if (t.Equals("Midrange", StringComparison.OrdinalIgnoreCase)) return MoldClass.Midrange;
            return MoldClass.Driver;
        }
    }

    /// <summary>One disc: mass, diameter, inertia constants, and the three curves it flies.</summary>
    public sealed class DiscSpec
    {
        public string MoldType = "DistanceDriver";
        /// <summary>The mold's own name as the game's `DiscMold.moldName` writes it - `Captain`,
        /// `Malm`, `Fuse`. A curve capture tagged with mold names is read for this disc and no
        /// other, which is what keeps two discs of one class off one angle axis; empty means the
        /// caller knows only the class, and then only an untagged or class-tagged table is read.</summary>
        public string MoldName = "";
        public MoldClass MoldClass = MoldClass.Driver;
        public double MassKg = 0.175;
        public double DiameterM = 0.210;
        public double Jxy = 0.00386;
        public double Jz = 0.0077;
        /// <summary>The mold's turn and fade flight numbers. The shipped aerodynamics do not read
        /// them, but the tuned engine's turn and fade terms do, so a spec carries them.</summary>
        public double Turn;
        public double Fade;
        public AeroCurve Lift;
        public AeroCurve Drag;
        public AeroCurve Moment;

        public double AreaM2 { get { return Math.PI * 0.25 * DiameterM * DiameterM; } }

        /// <summary>What the mold's constants mean on the Rigidbody. `DiscFlightBehaviour.SetInertiaTensor`
        /// writes `new Vector3(jxy * rb.mass, jz * rb.mass, jxy * rb.mass)` into `rb.inertiaTensor`,
        /// and these two are that tensor, scaled by `InertiaScale` - which is the same lever in game,
        /// a postfix on `SetInertiaTensor` that scales the tensor the game just wrote.
        ///
        /// Unity's inertia tensor is mass-normalized, so what PhysX integrates rotation *with* is the
        /// tensor times the mass again, j * mass^2. That is not what the shipped disc's attitude
        /// divides by: `Debug.AttitudeProbeFile` trails
        /// (analysis/flight-comparison/data/attitude-cap.csv, read by `trail`) measure the disc's
        /// attitude drift rate directly, and it is |torque| / ((jz - jxy) * mass * spin) - about 3
        /// times the ideal gyroscopic precession computed on j * mass^2, and exactly the denominator
        /// Huckit's own tool writes. PhysX integrates rotation on a 0.02 s step, which is longer than
        /// the nutation the Euler equations hold at a drive's spin, and what it settles into is the
        /// slower rate; integrating the Euler equations against the reported angular velocity spins
        /// the axis tens of revolutions a second (analysis/tuned-physics/attitude-trails.md).
        ///
        /// So the model integrates the measured rate, and the lever on that rate is the difference of
        /// these two numbers - which is why `PrecessionInertia` is written as `IUp - ITransverse`
        /// rather than as a third copy of the mold's constants.</summary>
        public double ITransverse { get { return Jxy * MassKg * InertiaScale; } }
        public double IUp { get { return Jz * MassKg * InertiaScale; } }

        /// <summary>(jz - jxy) * mass, the denominator the measured attitude drift divides by.
        /// Half the disc's axial inertia divided by the mass, which is Huckit's `(jxy - jz) * mass`.
        /// `InertiaScale` is on it because it is the tensor's own scale, the same one the game's
        /// `SetInertiaTensor` postfix multiplies.</summary>
        public double PrecessionInertia { get { return IUp - ITransverse; } }

        /// <summary>Multiplier on both inertias. The game writes DiscMold's constants onto the
        /// tensor, so this is the same lever in game: a postfix on DiscFlightBehaviour's
        /// SetInertiaTensor that scales the tensor it just wrote.</summary>
        public double InertiaScale = 1.0;

        public static DiscSpec ForMold(string moldType, double massKg, double diameterM)
        {
            double jxy, jz;
            Molds.Inertia(moldType, out jxy, out jz);
            MoldClass c = Molds.ClassOf(moldType);
            return new DiscSpec
            {
                MoldType = moldType,
                MoldClass = c,
                MassKg = massKg,
                DiameterM = diameterM,
                Jxy = jxy,
                Jz = jz,
                Turn = 0,
                Fade = 0,
                Lift = GameCurvePresets.Lift(c),
                Drag = GameCurvePresets.Drag(c),
                Moment = GameCurvePresets.Moment(c),
            };
        }

        /// <summary>The same disc with its mold's name on it, so a per-disc curve capture is read
        /// for it. Names are what a bag holds; mold types are what a class table is keyed on.</summary>
        public DiscSpec WithMoldName(string name)
        {
            DiscSpec d = Clone();
            d.MoldName = name ?? "";
            return d;
        }

        private DiscSpec Clone()
        {
            return new DiscSpec
            {
                MoldType = MoldType, MoldName = MoldName, MoldClass = MoldClass,
                MassKg = MassKg, DiameterM = DiameterM, Jxy = Jxy, Jz = Jz,
                Turn = Turn, Fade = Fade, Lift = Lift, Drag = Drag, Moment = Moment,
                InertiaScale = InertiaScale,
            };
        }

        /// The same disc with captured curve tables in place of the presets.
        public DiscSpec WithCurves(AeroCurve lift, AeroCurve drag, AeroCurve moment)
        {
            return new DiscSpec
            {
                MoldType = MoldType, MoldName = MoldName, MoldClass = MoldClass,
                MassKg = MassKg, DiameterM = DiameterM, Jxy = Jxy, Jz = Jz,
                Turn = Turn, Fade = Fade,
                Lift = lift, Drag = drag, Moment = moment, InertiaScale = InertiaScale,
            };
        }
    }
}
