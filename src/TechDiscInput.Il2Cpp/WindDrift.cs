// WindDrift.cs - what the shipped game's aerodynamics do with a wind, written as plain numbers.
//
// The reference implementation is `_sandbox\decomp2\all\Dgm\DiscFlightBehaviour.cs`, the game's
// own airborne step. It samples the wind once a physics step
// (`WeatherManager.GetWindAtPos(disc position, ground distance)`) and then uses it in three
// places, of which two can be carried onto a flight path and one cannot:
//
//   * `AirSpeed()` - `|v| - wind along v`. Lift, drag and pitching moment are each
//     `0.59 * airspeed^2 * area * coefficient`, so a wind scales all three together: a headwind
//     of 5 m/s on a disc moving at 26 m/s makes the air move past it 31 m/s, which is 44% more
//     lift, 44% more drag and 44% more moment than the same throw in calm air.
//   * `WindPushForce()` - a fraction of the wind vector pushed on the body while it is more than
//     1 m above the ground, the fraction built from how crosswise the wind is to the line of
//     flight and how square-on it is to the disc's face. Nothing in it depends on the disc's
//     curve asset or its airspeed, so it transfers to anything that moves through the air.
//   * the pitching moment about the wind frame's right axis, which is what turns the disc over.
//     A torque cannot be handed to a disc whose attitude is being written from a path every
//     frame, so this file does not offer it.
//
// What this file is for is the second of those two and the drag half of the first: a disc flown
// along a Tech Disc flight path has no aerodynamics running (the game's step is skipped for it)
// and its pose is overwritten every frame, so the only wind terms that survive are the ones that
// change its *velocity*. WindPushForce is one of them by shape, and the drag the changed airspeed
// adds is the other: a headwind slows the disc, a tailwind carries it, which is what a thrower
// calls a wind.
//
// The lift half of the airspeed term is deliberately absent. The numbers say why: FairwayDriver's
// captured curve at a level angle of attack is Cl 0.112 (analysis\tuned-physics\curve-capture.csv),
// and lift is what holds the disc up, so a 5 m/s headwind on a 26 m/s disc adds
// 0.59 * (31^2 - 26^2) * 0.0346 * 0.112 / 0.175 = 3.8 m/s^2 of upward acceleration - about 0.4 g
// pushed on top of a path that already balances gravity. Integrated over a three second flight
// that is 11 m/s of climb nobody flew; the path has no attitude feedback to settle it back. Drag
// has no such problem, because it only ever takes speed away.
//
// Two rules this file holds that the shipped step does not, and both of them are about how hard a
// wind should move a disc the game's aerodynamics are not flying:
//
//   * `FeelsWind` gates *both* terms below 1 m above the ground, where the shipped step gates only
//     its push and leaves AirSpeed - and so its lift, drag and moment - reading the hole's wind at
//     any height. One height, `PushHeightM`, gates everything, so a disc near the ground catches no
//     wind at all rather than a drag nothing down there can see.
//   * `DefaultStrength` is 0.5 rather than the shipped step's 1. The two terms are the accelerations
//     the game would have applied to a disc of its own, and the game has a whole response to a wind
//     beside those accelerations - the lift the same airspeed adds, the pitching moment that turns
//     the disc into the wind, the climb and the longer flight that follow - none of which a disc
//     whose pose comes from a still-air path can have. Applying the accelerations whole without any
//     of that response is what measured as a 5 m/s headwind taking 40.8 m of carry off a path-driven
//     disc where the game's own disc lost 14.1 m
//     (analysis\flight-comparison\wind-minoka\README.md), so half is what a wind is worth on a path
//     and `TechDisc.WindStrength` is the knob a run turns when it wants the shipped acceleration.
//
// Everything here is doubles rather than Vector3 so that src\TechDiscPanelCheck compiles it and
// tools\panel-test.cmd checks the arithmetic with no game (see the wind section there). The
// accelerations are per kilogram: the shipped step calls `rb.AddForce(...)`, which is ForceMode.Force
// and divides by the mass, so every term here divides by the mass too and the caller integrates
// the result.

using System;
using System.Globalization;

namespace TechDiscInput
{
    /// <summary>A plain three-number vector. Unity's Vector3 is not available to the panel
    /// check, which is why this file has its own.</summary>
    internal readonly struct D3
    {
        internal readonly double X, Y, Z;
        internal D3(double x, double y, double z) { X = x; Y = y; Z = z; }

        internal double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        internal double Dot(in D3 o) => X * o.X + Y * o.Y + Z * o.Z;
        internal D3 Cross(in D3 o) =>
            new D3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
        internal D3 Times(double k) => new D3(X * k, Y * k, Z * k);
        internal D3 Plus(in D3 o) => new D3(X + o.X, Y + o.Y, Z + o.Z);
        internal D3 Minus(in D3 o) => new D3(X - o.X, Y - o.Y, Z - o.Z);
        internal D3 Normalized()
        {
            var l = Length;
            return l < 1e-9 ? new D3(0, 0, 0) : new D3(X / l, Y / l, Z / l);
        }
        internal bool IsZero => Length < 1e-9;
        internal string Text() =>
            X.ToString("0.##", CultureInfo.InvariantCulture) + "/" +
            Y.ToString("0.##", CultureInfo.InvariantCulture) + "/" +
            Z.ToString("0.##", CultureInfo.InvariantCulture);
    }

    internal static class WindDrift
    {
        /// <summary>The game's `0.59` air constant, and the metres-per-second-per-mph and
        /// radians-per-degree conversions the shipped step uses.</summary>
        public const double AirConstant = 0.59;

        /// <summary>WindPushForce pushes only while the disc is this far above the ground -
        /// `discBehaviour.GroundDistance > 1f` in the shipped step. It is also the height this
        /// mod gates *both* of its terms at: see `FeelsWind`.</summary>
        public const double PushHeightM = 1.0;

        /// <summary>
        /// Whether the air moves a disc at this height above the ground. Below `PushHeightM` the
        /// answer is no for every term, not only for the push.
        ///
        /// The shipped step gates only `WindPushForce` at 1 m; its `AirSpeed()` - and so the lift,
        /// drag and moment that read it - uses the hole's wind at any height. Both of the terms this
        /// file offers are gated, because a disc close to the ground is a disc that has almost
        /// finished flying: it is landing, rolling, or about to be handed back to the game's engine,
        /// and a wind sample taken there is the boundary layer rather than the air the throw flew
        /// through. A headwind that stops costing carry in the last metre of a flight is not a flight
        /// anyone can tell apart, while a wind that keeps pushing there moves a disc that is already
        /// on its way along the ground, which is what reads as the disc misbehaving at contact.
        /// </summary>
        public static bool FeelsWind(double groundDistanceM) => groundDistanceM > PushHeightM;

        /// <summary>How much of the game's own wind terms a driven disc is given by default: half
        /// of the shipped step's accelerations. The two terms are the accelerations the game would
        /// have applied to a disc it was flying itself, and they are applied to a disc whose pose
        /// and velocity come from a still-air path, so the whole of the shipped response to a wind -
        /// the climb, the longer flight, the turnover into the wind - is absent. Measured at Minoka
        /// Springs YELLOW 1 (analysis\flight-comparison\wind-minoka\README.md), a 5 m/s headwind at
        /// strength 1 cost that disc 40.8 m of carry where the game's own disc lost 14.1 m, so the
        /// shipped acceleration on a path-driven disc is about three times what the same wind does to
        /// a disc the game flew. Half is the setting for play: a light wind moves the disc plainly
        /// without taking the flight away from the path.</summary>
        public const double DefaultStrength = 0.5;

        /// <summary>The most `TechDisc.WindStrength` may be asked for, unchanged from the switch's
        /// own range: 2 is twice the shipped step's accelerations.</summary>
        public const double MaxStrength = 2.0;

        /// The most any single term may push, in m/s^2. A wind sample is the game's own and a
        /// gust can multiply it, and this term is integrated into a velocity that is then flown,
        /// so a wild sample must not be able to fling a disc. 10 m/s^2 is above what the shipped
        /// step produces at the hole's strongest wind (see the note on PushAccel) while still
        /// short of anything that reads as a rocket.</summary>
        public const double MaxAccelMps2 = 10.0;

        /// <summary>
        /// "along/across/up" in metres per second - the form Debug.WindOverride and a harness
        /// row's wind column are written in. Three numbers separated by '/' or ','; a missing
        /// third number is 0. False when it parses as nothing usable, so an empty or mistyped
        /// spec switches nothing rather than answering a wind of zero.
        /// </summary>
        internal static bool TryParse(string spec, out D3 v)
        {
            v = new D3(0, 0, 0);
            if (string.IsNullOrWhiteSpace(spec)) return false;
            var parts = spec.Replace(',', '/').Split('/');
            int n = 0;
            double[] f = new double[3];
            foreach (var p in parts)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                double d;
                if (!double.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    return false;
                if (n >= 3) return false;         // four numbers is a typo, not a wind
                f[n++] = d;
            }
            if (n == 0) return false;
            v = new D3(f[0], f[1], f[2]);
            return true;
        }

        /// <summary>
        /// A wind given relative to the throw - positive along is the air moving toward the
        /// target, so a HEADwind is a negative along number - in the game's world axes. The aim
        /// is the release direction; only its horizontal part turns with the wind, because the
        /// wind's own up is the world's up.
        /// </summary>
        internal static D3ToWorldResult ToWorld(in D3 aimRelative, in D3 aim)
        {
            var flat = new D3(aim.X, 0, aim.Z);
            if (flat.Length < 1e-6) flat = new D3(0, 0, 1);
            flat = flat.Normalized();
            // The game's right hand rule, the one DiscBehaviour's drift line and FlightRecorder
            // both read: Cross(up, aim) = (aim.z, 0, -aim.x).
            var right = new D3(flat.Z, 0, -flat.X);
            return new D3ToWorldResult(
                flat.Times(aimRelative.X).Plus(right.Times(aimRelative.Y)).Plus(new D3(0, aimRelative.Z, 0)));
        }

        internal readonly struct D3ToWorldResult
        {
            internal readonly D3 World;
            internal D3ToWorldResult(D3 w) { World = w; }
        }

        /// <summary>The opposite of ToWorld: a world wind read as along/across/up against an aim.
        /// Used by the log and the telemetry row, which say a wind in the thrower's terms.</summary>
        internal static D3 FromWorld(in D3 wind, in D3 aim)
        {
            var flat = new D3(aim.X, 0, aim.Z);
            if (flat.Length < 1e-6) flat = new D3(0, 0, 1);
            flat = flat.Normalized();
            var right = new D3(flat.Z, 0, -flat.X);
            return new D3(wind.Dot(flat), wind.Dot(right), wind.Y);
        }

        /// <summary>
        /// `WindPushForce`, as the shipped step writes it, as an acceleration.
        ///
        /// The shipped body is:
        ///   num  = |angle(disc up, wind)|                       (0..180 degrees)
        ///   cur  = atan2(v.z, v.x) in degrees                   (the line of flight)
        ///   tgt  = atan2(wind.z, wind.x) in degrees             (where the air is going)
        ///   num2 = |sin(shortest angle between cur and tgt)|    (how crosswise it is)
        ///   num3 = 0.01 * num2
        ///   num4 = clamp(|90 - num|, 0, 90) / 90 * 0.1 * num2
        ///   AddForce(wind * (num3 + num4))                      (Force, so divided by the mass)
        /// and it runs only while `GroundDistance > 1` and the wind is not zero.
        ///
        /// Note what num2 means: a wind straight down the line of flight is not crosswise at all,
        /// so the shipped push does NOTHING to a headwind or a tailwind. Everything that game-side
        /// wind does to a straight-line throw comes from the airspeed term, which is why
        /// DragDeltaAccel is here beside this.
        /// </summary>
        internal static bool PushAccel(in D3 wind, in D3 velocity, in D3 discUp,
                                      double groundDistanceM, double massKg, out D3 accel)
        {
            accel = new D3(0, 0, 0);
            if (wind.IsZero || massKg <= 1e-6) return false;
            // The shipped step's own gate, which `FeelsWind` states for every term this file offers.
            if (!FeelsWind(groundDistanceM)) return false;

            var windN = wind.Normalized();
            double upAngleDeg = AngleDeg(discUp, windN);

            double courseDeg = Math.Atan2(velocity.Z, velocity.X) * 180.0 / Math.PI;
            double windDeg = Math.Atan2(windN.Z, windN.X) * 180.0 / Math.PI;
            double delta = DeltaAngleDeg(courseDeg, windDeg);
            double cross = Math.Abs(Math.Sin(delta * Math.PI / 180.0));
            if (cross <= 1e-9) return false;

            double along = 0.01 * cross;
            double face = Clamp(Math.Abs(90.0 - upAngleDeg), 0.0, 90.0) / 90.0 * 0.1 * cross;
            double k = along + face;
            if (k <= 1e-9) return false;

            accel = Limit(wind.Times(k / massKg));
            return !accel.IsZero;
        }

        /// <summary>
        /// The drag the wind's airspeed adds, as an acceleration. The shipped `DragForce` is
        /// `0.59 * airspeed^2 * area * GetCd(aoa)` pushed along `-vHat`; the same disc in calm
        /// air has `0.59 * |v|^2 * area * GetCd(aoa)`, so the difference the wind alone accounts
        /// for is this, and it is along or against the line of flight: a headwind (air moving at
        /// the thrower) makes it negative, a tailwind positive.
        ///
        /// The airspeed is the game's own: `|v| - wind dot vHat`.
        /// </summary>
        internal static bool DragDeltaAccel(in D3 wind, in D3 velocity, double dragCoefficient,
                                            double areaM2, double massKg, out D3 accel)
        {
            accel = new D3(0, 0, 0);
            if (wind.IsZero || massKg <= 1e-6 || areaM2 <= 1e-9) return false;
            var v = velocity.Normalized();
            if (v.IsZero) return false;

            double speed = velocity.Length;
            double airspeed = speed - wind.Dot(v);
            double d = AirConstant * (airspeed * airspeed - speed * speed) * areaM2 * dragCoefficient / massKg;
            if (Math.Abs(d) < 1e-9) return false;
            // The shipped drag pushes along -vHat at magnitude d, so a positive d (a headwind,
            // airspeed above the ground speed) is a deceleration along the line of flight.
            accel = Limit(v.Times(-d));
            return !accel.IsZero;
        }

        /// <summary>Add one acceleration to an accumulated velocity bias over `dt` seconds, and
        /// hold the bias inside a cap. The cap exists because this bias is flown: a disc whose
        /// velocity is its path plus a bias of 40 m/s is not on its path any more.</summary>
        internal static D3 Integrate(in D3 bias, in D3 accel, double dt, double maxBiasMps)
        {
            if (dt <= 0) return bias;
            var next = bias.Plus(accel.Times(dt));
            if (maxBiasMps > 0 && next.Length > maxBiasMps)
                next = next.Normalized().Times(maxBiasMps);
            return next;
        }

        /// <summary>The area the shipped step computes at the throw:
        /// `MathF.PI * Mathf.Pow(0.5f * disc.diameter, 2f)`.</summary>
        internal static double DiscArea(double diameterM) =>
            Math.PI * Math.Pow(0.5 * diameterM, 2.0);

        /// <summary>How much of a wind it is, in the thrower's words: calm, head, tail, left,
        /// right, or a mixture. Used in the log and the telemetry row so a flight read back
        /// later says the wind it flew in.</summary>
        internal static string Describe(in D3 aimRelative)
        {
            double s = aimRelative.Length;
            if (s < 0.05) return "calm";
            string head = aimRelative.X < -0.05 ? "head" : (aimRelative.X > 0.05 ? "tail" : "");
            string side = aimRelative.Y > 0.05 ? "right" : (aimRelative.Y < -0.05 ? "left" : "");
            string up = aimRelative.Z > 0.05 ? " up" : (aimRelative.Z < -0.05 ? " down" : "");
            string what = head + (head.Length > 0 && side.Length > 0 ? " " : "") + side + up;
            if (what.Length == 0) what = "along";
            return $"{s:0.0} m/s {what}";
        }

        private static double AngleDeg(in D3 a, in D3 b)
        {
            var an = a.Normalized(); var bn = b.Normalized();
            var c = Clamp(an.Dot(bn), -1.0, 1.0);
            return Math.Acos(c) * 180.0 / Math.PI;
        }

        /// <summary>`Mathf.DeltaAngle`, the shortest signed turn between two bearings.</summary>
        private static double DeltaAngleDeg(double current, double target)
        {
            double d = (target - current) % 360.0;
            if (d > 180.0) d -= 360.0;
            if (d < -180.0) d += 360.0;
            return d;
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        private static D3 Limit(D3 a)
        {
            if (a.Length > MaxAccelMps2) return a.Normalized().Times(MaxAccelMps2);
            return a;
        }
    }
}
