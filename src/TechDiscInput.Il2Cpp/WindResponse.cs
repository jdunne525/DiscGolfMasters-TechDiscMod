// WindResponse.cs - the along-line wind response of a disc flying a Tech Disc path, stated as
// anchors and doubles, with no Unity in it.
//
// This file answers one question: when the air is moving along the disc's line of flight, how much
// of the shipped drag delta should a path-driven disc be given? It is a *shape*, not a replacement
// for the shipped acceleration: `WindDrift.DragDeltaAccel` is the acceleration the game's
// `AirSpeed()` drag accounts for, and the curve here says how much of it survives on a disc whose
// pose is written from a still-air path every frame.
//
// Why a curve is needed at all, in the numbers `analysis\flight-comparison\wind-minoka\README.md`
// measured at Minoka Springs YELLOW 1 with the Explorer at 55 mph / 1118 rpm / launch 8 / aim +136:
//
//   * at strength 1 a 5 m/s headwind took 40.8 m of carry off a path-driven disc, where the same
//     throw flown by the game's own aerodynamics lost 14.1 m;
//   * the same wind with the drag half at 0.35 took 14.4 m - the game's number;
//   * at 10 m/s the whole term took 64.4 m and 0.35 took 35.6 m, against the game's 40.5 m.
//
// So one constant does not fit one direction at two speeds: 0.35 lands the 5 m/s headwind and
// misses the 10 m/s one by 5 m. The reason is feedback - the drag delta is read off the disc's own
// velocity, so a disc slowed less stays faster and keeps a bigger airspeed difference - which is
// why the fraction has to be read as a curve over the along-line air rather than scaled.
//
// And the two directions are not one curve. The along-line wind is the drag term alone
// (`WindDrift.PushAccel` reproduces `WindPushForce`, which is scaled by `|sin|` of the angle between
// the line of flight and the air and so applies nothing to a wind straight down the line), and the
// half of the game's response that is missing is different on each side of it:
//
//   * a headwind (the air braking the disc, `airspeed > |v|`) adds lift as well as drag, and the
//     game's disc pitches up on it, climbs and stays airborne - its apex above the release went
//     4.28 -> 7.28 -> 9.81 m and its duration 8.38 -> 9.91 -> 11.85 s from calm to 5 to 10 m/s. A
//     path-driven disc cannot have that, so most of the whole drag delta has to be taken back out
//     for its carry to land where the game's did.
//   * a tailwind (the air driving the disc) takes lift away, and the game's disc drops and lands
//     early: it gained 1.7 m where the path-driven disc gained 27.7 m. The missing half there is the
//     drop, so almost all of the accelerating delta has to be taken back out.
//
// Hence two branches over `wind dot vHat`, meeting at 0 at calm, with the head branch above the
// tail branch at every speed. They never cross: a tailwind's fraction is not a headwind's fraction
// read the other way, and the oblique rows of the refit are the cells that would show it if they did.
//
// What is *not* here, and cannot be: the wind's lift delta and its pitching moment. A lift delta on
// a path already balancing gravity is about 0.4 g upward at a 5 m/s headwind and climbs the disc out
// of its own path, and a torque has nothing to turn when the pose is overwritten every frame
// (`WindDrift.cs` does that arithmetic). A coupled wind response belongs to
// `TechDisc.FlightEngine = TunedBaseGameEngine` (`src\TechDiscInput.Il2Cpp\TunedFlight.cs`), where
// the game's aerodynamics own the attitude. This curve claims carry, drift and duration on a path;
// it claims no attitude.
//
// The anchors below are doubles only, so `src\TechDiscPanelCheck` compiles this file and
// `tools\panel-test.cmd` checks the anchors, the interpolation, the clamp, that calm answers 0 and
// that the two branches never cross into each other. A fitted curve that is not checkable is a
// number nobody can defend.

using System;
using System.Globalization;

namespace TechDiscInput
{
    /// <summary>Which drag the along-line wind is read through. The two are the same acceleration
    /// with a different multiplier: <see cref="WindDragShape.Shipped"/> is the flat 1 of the
    /// reference implementation, <see cref="WindDragShape.Fitted"/> is <see cref="WindResponse"/>'s
    /// curve over the along-line air.</summary>
    internal enum WindDragShape
    {
        /// <summary>A flat 1 - exactly the shipped step's drag delta, and what every committed row
        /// of <c>analysis\flight-comparison\wind-minoka</c> was measured at.</summary>
        Shipped,

        /// <summary><see cref="WindResponse.DragDirectionFraction"/> of the shipped delta, read on
        /// the along-line air at the frame being stepped.</summary>
        Fitted,
    }

    /// <summary>
    /// The fitted drag curve, as anchors: piecewise-linear over |along-line air| in m/s, 0 at calm,
    /// held at its last anchor beyond the last measured speed.
    ///
    /// Provenance is stated anchor by anchor because the refit's gate is not met yet
    /// (<see cref="GateMet"/>), and a curve read out of a play default is a claim about the game:
    ///
    ///   along m/s   head   tail   where the number comes from
    ///      0        0.00   0.00   calm: no airspeed difference, so no drag delta and no response
    ///                          missing; the curve must answer 0 there by construction
    ///      2.5      0.18   0.03   interpolated between calm and the 5 m/s anchors; thrown at no
    ///                          speed yet, at either tee, on either disc
    ///      5        0.35   0.06   head 5 MEASURED: WindDragFraction 0.35 at tee A took 14.4 m of
    ///                          carry where the game's throw lost 14.1 m. Tail 5 INFERRED: the game
    ///                          gained 1.7 m and the whole term gained 27.7 m at the same tee, and
    ///                          because the gain is convex in the fraction the linear ratio 1.7/27.7
    ///                          = 0.061 is the floor of what reproduces it
    ///      7.5      0.41   0.08   interpolated between the 5 and 10 anchors; the game was never
    ///                          thrown at this speed at any tee
    ///     10        0.46   0.10   head 10 INFERRED from two committed sim rows and one game row at
    ///                          that wind: drag 1 took 64.4 m, drag 0.35 took 35.6 m, the game lost
    ///                          40.5 m, so the fraction between those two sim rows is
    ///                          0.35 + 0.65 * (40.5 - 35.6) / (64.4 - 35.6) = 0.46. Tail 10 is a
    ///                          deliberate upper bound on the plan's 0.06-0.1 range with no game
    ///                          row behind it at all
    ///
    /// None of the tail branch and none of the 2.5 / 7.5 anchors are measurements. They are the shape
    /// the two measured head anchors and one measured head pair imply, and they are what the refit
    /// throws to replace: plans\wind-refit-on-a-path.md names the cells, the tees and the discs, and
    /// analysis\flight-comparison\wind-refit\ is the route and the record. Until that gate is met at
    /// both tees on both discs, <see cref="DefaultShape"/> stays
    /// <see cref="WindDragShape.Shipped"/> and <see cref="WindDrift.DefaultStrength"/> stays 0.5 -
    /// this curve is reachable by asking for it, not the default anybody plays on.
    /// </summary>
    internal static class WindResponse
    {
        /// <summary>The wind speeds the two branches are anchored at, in |along-line air| m/s,
        /// ascending, starting at calm. They are the refit's cell speeds, so a fitted anchor sits
        /// where a row was thrown rather than between two rows.</summary>
        internal static readonly double[] AlongAnchorMps = { 0.0, 2.5, 5.0, 7.5, 10.0 };

        /// <summary>How much of the shipped drag delta survives where the air is **braking** the
        /// disc (a headwind, `airspeed > |v|`), at each <see cref="AlongAnchorMps"/> speed. The
        /// missing response there is lift and climb, so most of the delta is taken back out.</summary>
        internal static readonly double[] HeadAnchorFraction = { 0.00, 0.18, 0.35, 0.41, 0.46 };

        /// <summary>How much survives where the air is **driving** the disc (a tailwind), at each
        /// speed. The missing response there is lift loss and an early drop, so nearly all of the
        /// accelerating delta is taken back out.</summary>
        internal static readonly double[] TailAnchorFraction = { 0.00, 0.03, 0.06, 0.08, 0.10 };

        /// <summary>The config key this shape is bound under, said here so the plugin's bind, the
        /// startup line and the telemetry row's own note cannot name it two ways.</summary>
        public const string ConfigKey = "WindDragShape";

        /// <summary>The head fraction that was measured rather than inferred, and where: tee A, the
        /// Explorer, a 5 m/s headwind. Said as a number and a wind so a log line or a README can
        /// point at the one anchor that is a measurement of the game's flight.</summary>
        public const double MeasuredHeadAnchorFraction = 0.35;
        public const double MeasuredHeadAnchorMps = 5.0;

        /// <summary>Whether this curve is a measurement of the game's flight at both tees on both
        /// discs, which is the gate plans\wind-refit-on-a-path.md sets for it. **Not met as this
        /// file stands**: the head 5 anchor is measured and everything else is inferred from
        /// strength-1 rows, tee B and the second disc have never been thrown in a named wind, and
        /// the gate is a per-cell agreement - carry within 2 to 5 m, drift within 2 to 3 m - that no
        /// thrown row has been scored against yet. While it is unmet, <see cref="DefaultShape"/> is
        /// Shipped and the 0.5 strength stays the play default.</summary>
        public const bool GateMet = false;

        /// <summary>The shape a config that names nothing gets. Shipped while the gate is unmet, so
        /// turning the wind on does what it does today and nobody plays on an unfitted curve.</summary>
        public const WindDragShape DefaultShape = WindDragShape.Shipped;

        /// <summary>The most a config may be asked to scale the drag half by, unchanged from
        /// <c>TechDisc.WindDragFraction</c>'s own range: it is a fraction of a term the game applies
        /// whole, and the shape is already inside it.</summary>
        public const double MaxFraction = 1.0;

        /// <summary>
        /// How much of the shipped drag delta the fitted shape leaves, for air moving
        /// `alongMps` metres per second along the disc's own line of flight: negative is the air
        /// meeting the disc (a headwind, which is the case `airspeed > |v|` describes), positive is
        /// the air driving it (a tailwind), 0 is calm and answers 0 exactly.
        ///
        /// Piecewise-linear between <see cref="AlongAnchorMps"/> on the branch the sign chooses, and
        /// held at the last anchor beyond the last anchor speed: a 14 m/s wind is outside the fit,
        /// and the last anchor is the honest extrapolation. Growing past it would invent a number
        /// no row was thrown at, and a curve that runs past 1 would hand a driven disc more drag than
        /// the game's own disc has.
        /// </summary>
        internal static double DragDirectionFraction(double alongMps)
        {
            double speed = Math.Abs(alongMps);
            double[] branch = alongMps < 0.0 ? HeadAnchorFraction : TailAnchorFraction;
            if (double.IsNaN(speed) || speed <= 0.0) return 0.0;
            if (speed >= AlongAnchorMps[AlongAnchorMps.Length - 1])
                return branch[branch.Length - 1];

            for (int i = 1; i < AlongAnchorMps.Length; i++)
            {
                if (speed > AlongAnchorMps[i]) continue;
                double lo = AlongAnchorMps[i - 1], hi = AlongAnchorMps[i];
                double t = (speed - lo) / (hi - lo);
                return branch[i - 1] + t * (branch[i] - branch[i - 1]);
            }
            return branch[branch.Length - 1];
        }

        /// <summary>Whether a value names a drag shape. Two words, case ignored and the spaces around
        /// them trimmed, so the config line reads like every other key the plugin binds and a
        /// hand-edited file still reads. Anything else - empty, a typo, a number, a word with a tail
        /// on it - answers false, which leaves the default shape in place rather than quietly flying
        /// something nobody chose.</summary>
        internal static bool TryParse(string value, out WindDragShape shape)
        {
            shape = DefaultShape;
            if (string.IsNullOrWhiteSpace(value)) return false;
            string v = value.Trim();
            if (v.Equals("shipped", StringComparison.OrdinalIgnoreCase)) { shape = WindDragShape.Shipped; return true; }
            if (v.Equals("fitted", StringComparison.OrdinalIgnoreCase)) { shape = WindDragShape.Fitted; return true; }
            return false;
        }

        /// <summary>The word a config line and a telemetry row hold for a shape - the same
        /// capitalisation in both, so a row can be read back against the file that threw it.</summary>
        internal static string Key(WindDragShape shape) =>
            shape == WindDragShape.Fitted ? "Fitted" : "Shipped";

        /// <summary>The shape in the thrower's words, for the startup line and the handback line.
        /// The provenance rides along with it, because a run that fits on a provisional curve has to
        /// be able to see, from the log of the throw, that it was doing so.</summary>
        internal static string Text(WindDragShape shape)
        {
            if (shape == WindDragShape.Shipped)
                return "the shipped shape - a flat 1 of the shipped drag delta at any wind, which is " +
                       "the reference acceleration and what every committed wind row was measured at";
            return $"the fitted shape - a curve over the along-line air, leaving " +
                   $"{DragDirectionFraction(-5.0):0.00} of the shipped drag delta at a 5 m/s headwind and " +
                   $"{DragDirectionFraction(5.0):0.00} at a 5 m/s tailwind, " + Provenance();
        }

        /// <summary>Where the anchors came from, in one clause: measured at the gate, or provisional
        /// with the one measured anchor named.</summary>
        internal static string Provenance() =>
            GateMet
                ? "the fitted anchors are measured - tee A, tee B and both discs agreed inside the gate"
                : "the fitted anchors are provisional: only the " +
                  $"{MeasuredHeadAnchorFraction:0.##} at a {MeasuredHeadAnchorMps:0.#} m/s headwind is " +
                  "measured (analysis\\flight-comparison\\wind-minoka\\README.md) and the rest is inferred " +
                  "from strength-1 rows, so the gate of plans\\wind-refit-on-a-path.md is unmet and " +
                  "the shipped shape is the default";

        /// <summary>The anchors as one line, for the startup log: a run that asks for the fitted
        /// shape should see the numbers it is flying without opening a file.</summary>
        internal static string AnchorLine()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < AlongAnchorMps.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(AlongAnchorMps[i].ToString("0.#", CultureInfo.InvariantCulture) + " m/s: head " +
                          HeadAnchorFraction[i].ToString("0.00", CultureInfo.InvariantCulture) +
                          ", tail " + TailAnchorFraction[i].ToString("0.00", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}
