// WindLean.cs - what the game's aerodynamics do to a disc's *attitude* with a wind, and how much
// of that a disc flying a Tech Disc path is given. Doubles and words, no Unity in it, so
// src\TechDiscPanelCheck measures it with no game (see the wind-lean section there).
//
// This is the third wind term, and it is the half `WindDrift.cs` said it could not offer: the
// pitching moment. `DiscFlightBehaviour.FixedUpdate` samples the wind, computes
// `airspeed = |v| - wind · v̂` and scales lift, drag and pitching moment together by it, so a wind
// does not only slow a disc - it changes the moment that turns the disc over. The shipped body is
//
//   num = 0.59 * airspeed^2 * area * diameter * GetCm(angleOfAttack)
//   rb.AddTorque(windCoordinateTransform.right * num * -1f)          (_sandbox\decomp2\all\Dgm\DiscFlightBehaviour.cs)
//
// and a spinning disc answers that torque by walking its axis, which is what a thrower calls turn
// and fade. Under a headwind the airspeed is higher, so the moment is bigger and the disc's axis is
// walked harder the way its angle of attack is already walking it; under a tailwind the airspeed is
// lower and the walk reverses. Until this file the wind on a path-driven disc moved its velocity
// only, and its pose stayed the still-air path's pose however much air was moving - which is the
// difference the wind README's own rows showed: the game's disc under a 5 m/s headwind climbed
// (apex 4.28 -> 7.28 -> 9.81 m, duration 8.38 -> 9.91 -> 11.85 s) while the path's disc held its
// attitude and landed early.
//
// What is borrowed is the moment's *wind part* and nothing else. The path already carries the
// disc's own turn and fade, computed by the Tech Disc simulator in still air, so applying the whole
// shipped moment would turn the disc over twice and move it off the flight it was asked for.
// `MomentDeltaNum` is therefore the difference between the moment at the wind's airspeed and the
// moment at the disc's own speed - the same subtraction `WindDrift.DragDeltaAccel` makes for drag -
// and at calm air it answers 0 exactly. Everything else about the disc's attitude is the path's:
// the path's lean is still what `SimulatedFlight` writes, and this walks the axis from there.
//
// The rate the axis walks at is measured law, not a guess. `analysis\tuned-physics\attitude-trails.md`
// captured the shipped game's disc frame by frame (`Debug.AttitudeProbeFile`, three throws in
// `analysis\flight-comparison\data\attitude-cap.csv`) and found the axis moving at
//
//   |du/dt| = |moment| / ((jz - jxy) * mass * spin)
//
// along the torque vector, with the game's own transverse damping on it - 0.13 to 0.19 rad/s over
// the glide of those throws, reproduced by `src\TechDiscPhysics\FlightModel.cs` to within 2.7 deg
// of roll and 3.1 deg of nose with nothing fitted. `(jz - jxy) * mass` is what the game wrote onto
// the disc's own inertia tensor (`DiscFlightBehaviour.SetInertiaTensor` writes
// `new Vector3(jxy * rb.mass, jz * rb.mass, jxy * rb.mass)`), and `spin` is the disc's own spin,
// bled at the game's rate. Read on the captured trails that law gives 3 to 10 deg/s of axis walk
// for a Captain at 45 to 60 mph against those 7.7 to 10.9 deg/s measured, which is the 7 % the
// trails file calls its known floor. So `LeanRateDegPerSec` is that law with the wind's moment
// delta in its numerator, and the same subtraction keeps the path's own turnover out of it. Read on
// the CAP-01 trail's own frames - the law saying 3.3 deg/s of walk at the throw and 10.2 deg/s at
// 3.5 s, against that throw's measured 6.3 deg/s of roll over its glide - a 5 m/s headwind adds
// 1.5 deg/s early and 8.8 deg/s later in the same flight, a 10 m/s one 3.3 and 20.2 deg/s, and a
// 5 m/s tailwind takes the walk the other way by 1.2 and 6.1 deg/s.
//
// The direction comes out of the same law, and it is worth spelling out because it is the part a
// sign nobody checked gets backwards:
//
//   * A spinning disc answers a torque perpendicular to its axis by walking its axis along the
//     torque: dL/dt = torque with L = (jz - jxy) * mass * spin along the axis, so
//     du/dt = torque / ((jz - jxy) * mass * spin), with the spin's sign carried.
//   * The shipped torque is `windRight * (num * -1)` with `windRight` the disc's own axis crossed
//     into the line of flight - the thrower's right for a flat right-hand backhand disc. The
//     captured moment curve is positive above a flat angle of attack and negative below it
//     (`analysis\tuned-physics\curve-capture.csv`, crossing near 0.03 deg), so a nose-up disc has
//     `num` positive, its torque along its wind-frame LEFT, and its axis walking that way: toward
//     hyzer. That is what the captured trails show - CAP-01's roll running 0 -> 2.4 -> 17.7 ->
//     32.8 deg toward hyzer over its glide - and the walk turns the other way when the disc flies
//     nose-down, which is the late part of a throw.
//   * A headwind scales whichever way that walk is going, because it scales the airspeed the
//     moment is built from: a drive into a wind leans harder the way it was already leaning, and
//     the trails' 5-to-10 m/s rows show the game's disc doing exactly that while climbing and
//     staying airborne longer. A tailwind scales it down. A lefty or a forehand disc, whose spin is
//     negative in the game's frame, gets the whole thing mirrored - the same mirror
//     `FlightModel.RightHandBackhandSpinSign` and `ArmSign` carry, arrived at here by dividing by
//     the signed spin rather than by its magnitude.
//
// `SimulatedFlight` applies the walk as a rotation about the frame's own line of flight, which is
// the axis the walk lies along: the wind frame's right axis is perpendicular to both the disc's
// axis and the line of flight, so walking the axis is rolling the disc about its flight line and
// the angle of attack is unchanged by it. The lean is put on the disc as its pose, the same way
// the path's lean is, and never into the body's angular velocity - `DiscAttitude.cs` says why a
// transverse rate written beside a spin sweeps the axis around a cone at the spin rate.
//
// Two things this does NOT borrow, both stated so they are not read in by accident:
//
//   * The wind's lift delta. On a path already balancing gravity it is about 0.4 g upward at a
//     5 m/s headwind and it climbs the disc out of its own flight (`WindDrift.cs` does that
//     arithmetic, and plans\wind-refit-on-a-path.md rejects it for the same reason). Turnover is
//     the attitude half the path can carry without leaving itself; climb is not.
//   * The sideways drift a leaned disc's lift produces. The path flies no lift term at all, so a
//     disc turned over by this term shows it in its attitude, in the drag coefficient its angle of
//     attack now reads, in the face the wind's push catches, and in the attitude the game inherits
//     at the handback - not in metres of drift through the air. A wind flight that wants the drift
//     as well wants `TechDisc.FlightEngine = TunedBaseGameEngine`, where the game's aerodynamics
//     own the attitude.
//
// The magnitude is derived rather than thrown: no wind throw has been captured with
// `Debug.AttitudeProbeFile` against a `mode=game` trail yet, so `Measured` is false, the ceiling
// below holds the walk inside a bounded departure from the path, and `TechDisc.WindLeanFraction`
// is the knob that says how much of the borrowed law a run is given (0 turns the attitude term off
// and leaves the two velocity terms of `WindDrift` alone).

using System;
using System.Globalization;

namespace TechDiscInput
{
    /// <summary>
    /// The wind's pitching moment, read as the disc's turnover: the axis walk the game's
    /// `PitchingMoment` would give a spinning disc, for the part of that moment the wind accounts
    /// for and no part of the path's own.
    /// </summary>
    internal static class WindLean
    {
        /// <summary>The config key the fraction is bound under, said here so the plugin's bind,
        /// the startup line and the telemetry row's header cannot name it three ways.</summary>
        public const string ConfigKey = "WindLeanFraction";

        /// <summary>How much of the borrowed law runs by default: all of it. The law is the game's
        /// own measured precession law and its numerator is the wind's own moment delta, so there
        /// is no fitted constant in it to halve the way <see cref="WindDrift.DefaultStrength"/>
        /// halves the two accelerations. The wind itself is off in normal play, so this default
        /// only moves a disc whose throw asked for wind.</summary>
        public const double DefaultFraction = 1.0;

        /// <summary>The most the fraction may be asked for: the law whole. Above 1 the term would
        /// be a turnover the game does not have.</summary>
        public const double MaxFraction = 1.0;

        /// <summary>The game's own transverse damping, the factor the measured law carries:
        /// `AngularDragForce` scales the spin across the disc's axis by 0.95 every physics step, and
        /// that transverse part is the quasi-steady precession itself, so the walk rate is read with
        /// the damping on it - as <c>FlightModel.Step</c> does, and as the trails agree.</summary>
        public const double TransverseDragPerStep = 0.05;

        /// <summary>The most the wind may walk the disc's axis per second, in degrees per second.
        /// Read on the captured curves the disc's own calm moment walks the axis at 3 to 10 deg/s,
        /// and the wind's part is that much multiplied by the ratio of the two squares of airspeed:
        /// on the CAP-01 trail's own frames a 5 m/s headwind asks for 1.5 deg/s at the throw and
        /// 8.8 deg/s 3.5 s in, and a 10 m/s one for 3.3 and 20.2 deg/s. 60 deg/s is therefore above
        /// anything a named wind asks of the law while still far under the
        /// <see cref="DiscAttitude.MaxAttitudeRateRadPerSec"/> ceiling (172 deg/s) that says a
        /// frame's turn is a disc leaning rather than tumbling - the cap is a guard against a broken
        /// path or a bad coefficient, not the ceiling the physics runs at.</summary>
        public const double MaxRateDegPerSec = 60.0;

        /// <summary>The most the wind may take the disc's axis away from the attitude its path
        /// asks for, in degrees, whichever way it is walking. The velocity bias has a ceiling for
        /// the same reason (<c>SimulatedFlight.MaxWindBiasMps</c>): past it a disc is not flying
        /// the Tech Disc flight any more. 30 deg is roughly the whole of a drive's turn and fade
        /// together, so a flight that reaches it has been turned over as hard as a disc of the
        /// game's own and is said in the log.</summary>
        public const double MaxLeanDeg = 30.0;

        /// <summary>Below this much spin there is no axis walk to ask for, in radians per second
        /// (about 10 rpm). The rate divides by the spin, because a gyroscopic axis answers a torque
        /// at a rate inversely proportional to the angular momentum it carries, so a disc that has
        /// bled its spin away would answer a small torque with a huge walk. <c>FlightModel</c>
        /// stops moving the attitude at the same point, for the same reason: below 1 rad/s of spin a
        /// disc is at the end of its flight or tumbling, and the shipped step's own
        /// <c>MoveTowards</c> leaves it there rather than precessing it.</summary>
        public const double MinSpinRadPerSec = 1.0;

        /// <summary>Below this cosine of the angle of attack there is no roll axis to walk along.
        /// The axis walk is a rotation about the line of flight, and the part of the disc's axis
        /// that such a rotation moves is `cos(angle of attack)`: a disc flying on its side - angle
        /// of attack near 90 degrees, which is what a tumbling disc or a disc handed back mid-roll
        /// reads as - has no part of its axis across its flight line to turn, and dividing by what
        /// approaches 0 would invent a rate.</summary>
        public const double MinCosAngleOfAttack = 0.2;

        /// <summary>The denominator the measured law divides by: <c>(jz - jxy) * mass</c>, the
        /// disc's axial inertia less its transverse, in kg·m². The game writes that tensor from the
        /// mold's own two constants (<c>SetInertiaTensor</c>), and the trails file names this
        /// difference - not the axial inertia alone - as what the measured axis drift divides by.
        /// Zero or negative answers 0, which turns the term off: a mold that cannot give the
        /// difference is a mold whose precession rate is unknown, and 0 says so rather than
        /// guessing one.</summary>
        internal static double PrecessionInertiaKgM2(double massKg, double jxy, double jz)
        {
            if (!(massKg > 1e-6) || !(jz > jxy)) return 0.0;
            return (jz - jxy) * massKg;
        }

        /// <summary>
        /// The pitching moment the wind alone accounts for, in the game's own units of
        /// <c>num</c> - newton-metres of torque before the frame's sign is applied.
        ///
        /// The shipped moment is <c>0.59 * airspeed^2 * area * diameter * GetCm(aoa)</c> and the
        /// same disc in calm air has <c>0.59 * |v|^2 * area * diameter * GetCm(aoa)</c>, so the
        /// difference the wind is responsible for is the difference of the two squares at the same
        /// coefficient. A headwind (airspeed above the ground speed) makes it carry the sign of
        /// <c>GetCm</c>; a tailwind flips it. At calm air the two squares are equal and this answers
        /// 0, which is the whole point of subtracting rather than reading the moment outright: the
        /// path already flew the disc's own moment, and this is only what the air changed.
        /// </summary>
        internal static double MomentDeltaNum(in D3 wind, in D3 velocity, double momentCoefficient,
                                              double areaM2, double diameterM)
        {
            if (wind.IsZero || areaM2 <= 1e-9 || diameterM <= 1e-9) return 0.0;
            var v = velocity.Normalized();
            if (v.IsZero) return 0.0;
            double speed = velocity.Length;
            double airspeed = speed - wind.Dot(v);
            return WindDrift.AirConstant * (airspeed * airspeed - speed * speed)
                   * areaM2 * diameterM * momentCoefficient;
        }

        /// <summary>
        /// How fast the wind walks the disc's axis, in degrees per second about the line of flight,
        /// signed so that positive rolls the disc's axis toward its wind-frame left - hyzer for a
        /// right-hand backhand throw, the fade side - and negative rolls it toward its wind-frame
        /// right, the turn side. A lefty or forehand disc's spin is negative, and dividing by the
        /// signed spin mirrors both halves of its flight the way the game's body mirrors them.
        ///
        /// `discUp` is the axis the disc sits on this frame, `velocity` the velocity it is actually
        /// flown at (the path's, plus the wind bias so far), `spinRadPerSec` its own spin with its
        /// sign, bled at the game's rate, and `precessionInertiaKgM2` the mold's
        /// <see cref="PrecessionInertiaKgM2"/>. `fraction` is <c>TechDisc.WindLeanFraction</c>.
        ///
        /// False when there is nothing to walk: no wind, no coefficient, no inertia the mold
        /// answers, a disc whose spin has bled away, a disc flying on its side, or a walk that
        /// would need no rotation at all.
        /// </summary>
        internal static bool LeanRateDegPerSec(in D3 wind, in D3 velocity, in D3 discUp,
                                               double momentCoefficient, double areaM2, double diameterM,
                                               double precessionInertiaKgM2, double spinRadPerSec,
                                               double fraction, out double degPerSec)
        {
            degPerSec = 0.0;
            if (wind.IsZero || fraction <= 0.0) return false;
            if (!(Math.Abs(spinRadPerSec) > MinSpinRadPerSec) || !(precessionInertiaKgM2 > 1e-12)) return false;

            var v = velocity.Normalized();
            var up = discUp.Normalized();
            if (v.IsZero || up.IsZero) return false;

            // The part of the disc's axis a rotation about the line of flight moves, which is the
            // sine of the angle between the axis and the flight line and therefore the cosine of the
            // angle of attack: a disc flying flat has all of its axis across its flight line and
            // turns by the whole of the walk, and a disc flying on its side - angle of attack near 90
            // degrees, which is what a tumbling disc or a disc handed back mid-roll reads as - has
            // none of it, and dividing by what approaches 0 would invent a rate.
            double sinRoll = v.Cross(up).Length;
            if (sinRoll < MinCosAngleOfAttack) return false;

            double num = MomentDeltaNum(wind, velocity, momentCoefficient, areaM2, diameterM);
            if (Math.Abs(num) < 1e-12) return false;

            // dL/dt = torque, and L is (jz - jxy) * mass * spin along the disc's axis, so the axis
            // walks along the torque at num / (iPrecess * spin) with the spin's sign carried - the
            // mirror `FlightModel.Step` reaches by way of its mirrored frame, where the same law is
            // `windRight * (-precess * ArmSign)` with precess over |spin|.
            //
            // The torque is `windRight * (num * -1)` and windRight is normalize(up x vHat), so the
            // walk is num * (vHat x up) / (iPrecess * spin). A rotation about the line of flight
            // moves the axis at exactly rate * (vHat x up), and |vHat x up| is sin of the angle
            // between them - cos of the angle of attack - which is the division by sinRoll below.
            // Positive about the line of flight is therefore the walk toward the disc's wind-frame
            // left: hyzer for a right-hand backhand disc, the side CAP-01's roll ran to.
            double radPerSec = num * (1.0 - TransverseDragPerStep) * fraction
                               / (precessionInertiaKgM2 * spinRadPerSec * sinRoll);
            if (double.IsNaN(radPerSec) || double.IsInfinity(radPerSec)) return false;

            double deg = radPerSec * 180.0 / Math.PI;
            if (Math.Abs(deg) > MaxRateDegPerSec) deg = Math.Sign(deg) * MaxRateDegPerSec;
            if (Math.Abs(deg) < 1e-9) return false;
            degPerSec = deg;
            return true;
        }

        /// <summary>Advance the accumulated wind lean by one frame's walk, held inside
        /// <see cref="MaxLeanDeg"/> either way. A walk that reverses takes the lean back rather
        /// than piling up: the turn half and the fade half of a throw run in opposite directions,
        /// and a disc whose wind lean only grew would end its flight rolled over in the direction
        /// of its early turn.</summary>
        internal static double LeanAfter(double degSoFar, double degPerSec, double dt)
        {
            if (!(dt > 0.0) || double.IsNaN(degPerSec)) return degSoFar;
            double next = degSoFar + degPerSec * dt;
            if (next > MaxLeanDeg) next = MaxLeanDeg;
            if (next < -MaxLeanDeg) next = -MaxLeanDeg;
            return next;
        }

        /// <summary>The lean in the thrower's words, for the handback line and the panel: the
        /// magnitude and which way the disc was walked. `deg` is the signed accumulated lean,
        /// positive being toward hyzer for a right-hand backhand throw.</summary>
        internal static string LeanText(double deg)
        {
            double a = Math.Abs(deg);
            if (a < 0.05) return "no wind lean";
            string side = deg > 0 ? "toward hyzer (the fade side of a right-hand backhand throw)"
                                  : "toward turn (away from it)";
            return $"{a:0.##} deg of wind lean {side}";
        }

        /// <summary>What the fraction is worth, in words, for the startup line and the panel. A
        /// fraction of 0 is said as the attitude term being off rather than as the wind being off,
        /// because the two velocity terms keep running at any fraction here.</summary>
        internal static string FractionText(double fraction)
        {
            if (fraction <= 0.0)
                return "wind lean OFF - the moment's wind part is not applied, so the disc holds the " +
                       "attitude its still-air path asks for";
            return $"wind lean ON at {fraction:0.##} of the game's own moment law" +
                   (fraction >= MaxFraction ? " (whole)" : "");
        }

        /// <summary>The law, in the words the startup line prints: what is applied, where the rate
        /// comes from, and whether that is measured in a wind or derived from the measured law.</summary>
        internal static string Text(double fraction) =>
            FractionText(fraction) +
            (fraction <= 0.0 ? "" : $", whose rate is the measured axis-walk law - moment over " +
             $"(jz - jxy) * mass * spin, with the game's {1.0 - TransverseDragPerStep:0.##} transverse " +
             $"damping on it - read on the wind's moment delta only, so the path's own turn and fade " +
             $"are not doubled, and held inside {MaxRateDegPerSec:0.#} deg/s and {MaxLeanDeg:0.#} deg") +
            (Measured ? "" : ". No wind throw has been trailed against a game-side attitude trail yet, " +
                            "so the rate is derived from " + Provenance() + " rather than measured in a wind");

        /// <summary>Where the law came from, in one clause. Said with the file so a log line can
        /// point at the measurement rather than at a number.</summary>
        internal static string Provenance() =>
            "analysis\\tuned-physics\\attitude-trails.md, which captured the shipped game's disc " +
            "frame by frame and found that law reproducing its axis to within 2.7 deg of roll";

        /// <summary>Whether this term's magnitude has been thrown against the game's own disc in a
        /// named wind. **Not yet**: the law and its denominator are measurements of the shipped
        /// game in calm air (`Debug.AttitudeProbeFile`, three Captain trails), and the wind part is
        /// the same law on a subtracted moment. The check that would set this is a
        /// `Debug.AttitudeProbeFile` trail of a `mode=sim` throw in a named wind against the
        /// `mode=game` trail of the same release at the same tee - the route of
        /// analysis\flight-comparison\wind-refit\ with the trail switch on - and no such row exists
        /// yet. While it is false the fraction is the knob a run turns, and the ceilings above are
        /// what bounds a term nobody has scored.</summary>
        public const bool Measured = false;

        /// <summary>The anchors the startup line quotes: what each of the wind speeds the wind rows
        /// are thrown at is worth as a multiple of the disc's own calm moment, read at a drive's
        /// 24.6 m/s (55 mph). The moment is proportional to the square of the airspeed, so these are
        /// the ratios between the wind's turnover and the path's own - said as numbers so a run can
        /// see, from its log, how much extra turnover it asked for.</summary>
        internal static string ScaleLine(double speedMps)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("the wind's own share of a disc's calm moment at " +
                      speedMps.ToString("0.0", CultureInfo.InvariantCulture) + " m/s: ");
            double[] heads = { -2.5, -5.0, -10.0, 5.0 };
            for (int i = 0; i < heads.Length; i++)
            {
                double along = heads[i];
                double ratio = MomentScale(speedMps, along);
                sb.Append(along.ToString("0.#", CultureInfo.InvariantCulture) + " m/s: " +
                          ratio.ToString("0.##", CultureInfo.InvariantCulture) + "x of the calm moment");
                if (i < heads.Length - 1) sb.Append(", ");
            }
            return sb.ToString();
        }

        /// <summary>How much of the disc's own calm moment a wind adds, at a given ground speed and
        /// along-line wind. The moment is proportional to the square of the airspeed, so this is
        /// the ratio of the two squares: 0 at calm, positive for a headwind (the argument is the
        /// air's along number, negative being a headwind), negative for a tailwind. Exported so the
        /// panel check can measure the arithmetic and a log line can quote it.</summary>
        internal static double MomentScale(double speedMps, double alongWindMps)
        {
            if (!(speedMps > 1e-6)) return 0.0;
            double airspeed = speedMps - alongWindMps;
            return (airspeed * airspeed - speedMps * speedMps) / (speedMps * speedMps);
        }
    }
}
