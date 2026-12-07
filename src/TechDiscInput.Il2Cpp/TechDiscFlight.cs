// Option C of plans\game-physics-vs-techdisc.md: the disc flies along a path the TechDisc
// simulation computed, instead of along the path the game's own aerodynamics give it.
//
// Two things live here, both of them numbers rather than Unity:
//
//   * the request the mod sends to POST /v2/flights, built from the throw record the link
//     already holds (ThrowRecord keeps releaseState, flightNumbers, wobble, upsideDown, the
//     signed spin and the launch angle, so nothing new has to be parsed);
//   * the path that comes back - t, p, v and the quaternions - sampled at a playback clock.
//
// What the simulation is and is not, said plainly because it is the whole cost of the option:
// the request carries no wind field, because the API takes none. Nothing in
// speedMph/spinRpm/launchAngle/releaseState/flightNumbers/maxVerticalDrop says "breeze from
// the north", so a disc flown on that path flies in still air whatever the hole's
// CourseCondition says. Its ground is a flat plane maxVerticalDrop below the release, not the
// hole's terrain, which is why the disc is handed back to the game at the first touch of the
// real ground rather than flown to the plane.
//
// The request is sent with the API's own conventions and nothing of the game's: the sign
// switches the game needs (TechDisc.InvertNose, InvertSpin, InvertHyzer) exist because the
// game's fields run the other way, and the simulation is the API's own model. Turning a spin
// over on the way to the simulator would ask for the mirrored throw.
//
// The axes are mapped as a rotation, not as a relabel, and the reason is worth writing out.
// The simulation's frame is right-handed, with x along the throw's north, y west and z up.
// Unity's world is left-handed: with its +Z taken as the aim the player is holding and its +Y
// as up, its +X is the thrower's right. Pairing the simulation's west with that +X would
// mirror the disc's lean and its spin, and a right-hand throw would arrive left-handed - so
// the simulation's west maps to Unity's left, and a rotation crosses the same map with its
// angle negated, which is what a right-handed-to-left-handed change of frame does. The game's
// own spin rule is the check on that: ThrowAngles.SpinDirection(false, false) is +1 for a
// right-hand backhand disc, which spins CLOCKWISE seen from above, and in Unity a clockwise
// spin from above is a POSITIVE rotation about +Y - the negation the mapping applies is what
// turns the simulation's negative spin about its +up into that positive rotation.
//
// No Unity or BepInEx type appears in this file on purpose: src\TechDiscPanelCheck compiles
// it and checks the body, the parse and the axes without the game (tools\panel-test.cmd).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscInput
{
    /// <summary>
    /// The body of a POST /v2/flights request for one throw, and the reasons a throw cannot
    /// ask for a flight at all.
    /// </summary>
    internal static class FlightRequest
    {
        /// The API's own low-speed rule: all three flight endpoints answer 422
        /// (`low_speed_throw`) below 10 mph, and the docs say not to retry the same request.
        internal const double LowSpeedMph = 10.0;

        /// The simulator's own range for maxVerticalDrop, in metres.
        internal const double MinDropM = 0.5;
        internal const double MaxDropM = 1000.0;

        /// <summary>
        /// The request body, or null with the reason it was not built. The body is the
        /// documented one: speed, signed spin and launch separately, the measured
        /// `releaseState` unchanged when it is there (and the top-level hyzer/nose/wobble
        /// only when it is not, because with measured state the API ignores those three),
        /// the throw's own four flight numbers, and the plane to fly to.
        /// </summary>
        /// <param name="maxVerticalDropM">how far below the release the simulator's ground
        /// plane sits. The caller takes it from the hole, not from this file: the disc is
        /// handed back at the first touch of the real ground, so this number only has to be
        /// generous enough that the path does not run out above that ground.</param>
        /// <param name="discNumbers">the four numbers to fly, when the caller knows which disc
        /// flies. The path is played back onto the disc the game is throwing, so the numbers
        /// asked for should be that disc's; the throw record's own numbers describe the disc the
        /// Tech Disc was thrown with, which is a different disc whenever the game's mold is not
        /// that one. Null asks for the throw's own numbers, as before.</param>
        /// <param name="used">which set the body carries: `discNumbers` when it was usable, the
        /// throw record's otherwise. The caller logs it, because "which disc did this path fly"
        /// is the question a simulated flight is read by.</param>
        internal static string Build(ThrowRecord t, double maxVerticalDropM, out string whyNot) =>
            Build(t, maxVerticalDropM, null, out whyNot, out _);

        internal static string Build(ThrowRecord t, double maxVerticalDropM, Dictionary<string, object> discNumbers,
                                     out string whyNot, out Dictionary<string, object> used)
        {
            whyNot = null;
            used = null;
            if (t == null) { whyNot = "no throw record"; return null; }
            if (t.IsLowSpeed) { whyNot = "a below-10 mph attempt: the API answers 422 for a flight request"; return null; }

            if (!t.SpeedMph.HasValue) { whyNot = "the throw reports no speedMph"; return null; }
            if (!t.SpinRpm.HasValue) { whyNot = "the throw reports no spinRpm, and the flight needs it"; return null; }
            if (!t.LaunchDeg.HasValue) { whyNot = "the throw reports no launchAngle, and the flight needs it"; return null; }
            if (t.SpeedMph.Value < LowSpeedMph)
            { whyNot = $"{t.SpeedMph.Value:0.0} mph is below the flight endpoint's 10 mph"; return null; }

            Dictionary<string, object> numbers;
            // The disc the game flies wins over the disc the throw was made with, but only when
            // its numbers are inside the ranges the endpoint accepts - an out-of-range field is a
            // 400 naming that field, and a throw whose own numbers are fine is a better flight
            // than a request that cannot be answered.
            if (discNumbers != null && FlightRule.ValidNumbers(discNumbers, out _)) numbers = discNumbers;
            else if (!t.TrySimFlightNumbers(out numbers))
            {
                // The simulator flies a disc from these four numbers and refuses a request
                // without them, so a throw that does not report them asks for nothing rather
                // than for a flight on a disc nobody chose.
                whyNot = "the throw's flightNumbers are not all four of speed/glide/turn/weight inside the simulator's ranges";
                return null;
            }
            used = numbers;

            var sb = new StringBuilder();
            var w = new Writer(sb);
            w.ObjectStart();
            w.Num("speedMph", t.SpeedMph.Value);
            // The spin as the API sent it, sign included: the docs say spinRpm is signed and
            // the sign is to be preserved. plans\game-physics-vs-techdisc.md notes the
            // account's own record came back RHBH with a positive spin against the docs'
            // negative example, and sending the sign the API returned is what that note
            // settles: it is their model, their data.
            w.Num("spinRpm", t.SpinRpm.Value);
            w.Num("launchAngle", t.LaunchDeg.Value);

            if (t.HasReleaseState())
            {
                // Unchanged, exactly as the guide says: releaseHyzerAngle, releaseNoseAngle,
                // gamma, wx, wy. With these the top-level angles are ignored by the API.
                w.Name("releaseState");
                w.ObjectStart();
                foreach (var k in new[] { "releaseHyzerAngle", "releaseNoseAngle", "gamma", "wx", "wy" })
                    if (MiniJson.TryDouble(t.ReleaseState, k, out var v)) w.Num(k, v);
                w.ObjectEnd();
            }
            else
            {
                // The documented fallback: display metrics, with the wobble the throw reported
                // (0 when it reported none).
                if (t.HyzerDeg.HasValue) w.Num("hyzerAngle", t.HyzerDeg.Value);
                if (t.NoseDeg.HasValue) w.Num("noseAngle", t.NoseDeg.Value);
                w.Num("wobble", t.WobbleDeg ?? 0.0);
            }

            if (t.UpsideDown == true) w.Name("upsideDown").Raw("true");

            w.Name("flightNumbers");
            w.ObjectStart();
            foreach (var k in new[] { "speed", "glide", "turn", "weight" })
                if (MiniJson.TryDouble(numbers, k, out var v)) w.Num(k, v);
            w.ObjectEnd();
            w.Num("maxVerticalDrop", ClampDrop(maxVerticalDropM));
            w.ObjectEnd();
            return sb.ToString();
        }

        /// <summary>The drop the request will carry, inside the simulator's range.</summary>
        internal static double ClampDrop(double m)
        {
            if (double.IsNaN(m) || double.IsInfinity(m)) return 1.5;
            return m < MinDropM ? MinDropM : (m > MaxDropM ? MaxDropM : m);
        }

        /// <summary>What the request says about the disc, for the log line: the four numbers
        /// the simulator flies with, since R1 of the physics review is that the disc the game
        /// flies is the hole's mold and the disc the simulation flies is this one.</summary>
        internal static string DiscNumbers(ThrowRecord t) =>
            t == null ? "none" : ThrowRecord.Numbers(t.FlightNumbers, "/").TrimEnd('/');

        /// <summary>Any four numbers, in the same shape, for a log line that names the disc the
        /// request was actually built from.</summary>
        internal static string DiscNumbers(Dictionary<string, object> numbers) =>
            ThrowRecord.Numbers(numbers, "/").TrimEnd('/');

        /// <summary>Writes the request body, keeping the commas in the right places.</summary>
        private sealed class Writer
        {
            private readonly StringBuilder _sb;
            private bool _emptyScope = true;
            private bool _pendingName;

            internal Writer(StringBuilder sb) { _sb = sb; }

            internal Writer Name(string key)
            {
                if (!_emptyScope) _sb.Append(',');
                _emptyScope = true;
                _sb.Append('"').Append(key).Append("\":");
                _pendingName = true;
                return this;
            }

            internal Writer ObjectStart() { Sep(); _sb.Append('{'); _emptyScope = true; return this; }
            internal Writer ObjectEnd() { _sb.Append('}'); _emptyScope = false; _pendingName = false; return this; }

            internal Writer Num(string key, double v) =>
                Name(key).Raw(v.ToString("0.######", CultureInfo.InvariantCulture));

            internal Writer Raw(string text)
            {
                if (!_pendingName) Name("");
                _sb.Append(text);
                _emptyScope = false;
                _pendingName = false;
                return this;
            }

            private void Sep()
            {
                if (!_emptyScope) _sb.Append(',');
                _emptyScope = true;
            }
        }
    }

    /// <summary>
    /// Where the simulation's frame lands in the game's world: the simulation flies along its
    /// own north, so the mod points that north at the aim the player is holding. One mapping, for
    /// a position, a velocity or a direction - and the map is a reflection, because the simulation's
    /// frame is right-handed and Unity's is left-handed.
    ///
    /// That reflection is why a disc's lean is carried across as the two directions its attitude
    /// change starts and ends at rather than as an axis and an angle: an axis and an angle crossing
    /// a mirror needs the angle negated, and a direction needs nothing. Turn between two mapped
    /// directions is measured in the game's world, where the turn and its axis are already the
    /// game's own - which src\TechDiscPanelCheck holds to, along with the reflection itself.
    /// </summary>
    internal readonly struct FlightAxes
    {
        /// The aim's horizontal direction: the simulation's +x.
        internal readonly double Ax, Ay, Az;
        /// The thrower's left, which is the simulation's +y (west).
        internal readonly double Bx, By, Bz;
        /// Up, the simulation's +z.
        internal readonly double Cx, Cy, Cz;

        internal FlightAxes(double aimX, double aimY, double aimZ)
        {
            // The aim's azimuth only: the simulation's north is horizontal and its launch
            // angle is inside the path, so a tilted aim must not tilt the frame too.
            var fx = aimX;
            var fz = aimZ;
            var len = Math.Sqrt(fx * fx + fz * fz);
            if (len < 1e-6) { Ax = 0; Ay = 0; Az = 1; } else { Ax = fx / len; Ay = 0; Az = fz / len; }

            // The game's own right: Unity's Cross(up, flatForward) is the thrower's right in
            // this build (DiscBehaviour's drift line reads it that way), so the thrower's left -
            // which is the simulation's west - is its negative. With up = (0,1,0), that cross
            // is (aim.z, 0, -aim.x).
            var rx = Az;
            var rz = -Ax;
            var rl = Math.Sqrt(rx * rx + rz * rz);
            if (rl < 1e-6) { Bx = 1; By = 0; Bz = 0; } else { Bx = -rx / rl; By = 0; Bz = -rz / rl; }

            Cx = 0; Cy = 1; Cz = 0;
        }

        /// <summary>A simulation position relative to the release point, in the game's world. The
        /// same map carries a velocity and a direction, which is what a disc's face normal is.</summary>
        internal void Map(double x, double y, double z, out double ox, out double oy, out double oz)
        {
            ox = x * Ax + y * Bx + z * Cx;
            oy = x * Ay + y * By + z * Cy;
            oz = x * Az + y * Bz + z * Cz;
        }
    }

    /// <summary>
    /// The changes of attitude a played-back path carries. `Delta` reads the turn between two of the
    /// path's quaternion samples, as an axis and an angle in the simulation's own frame; the disc's
    /// face direction is what the flight flies (`FlightPath.SampleNormalAt`), and `Delta` is what
    /// reads the disc's own axis out of a whole trail of them (`FlightPath.AssessDiscAxis`).
    ///
    /// It is stated as an axis and an angle rather than as a quaternion product for the same reason
    /// the frame map is written out rather than folded into a matrix: the two frames differ by a
    /// reflection, and a reflection is easy to get wrong silently in a product and hard to get wrong
    /// silently in an axis and an angle that a check can name.
    /// </summary>
    internal static class FlightRotation
    {
        /// <summary>
        /// The rotation that carries the attitude `w0,x0,y0,z0` to `w,x,y,z`: q * conj(q0), a turn
        /// in the simulation's world frame rather than in the disc's own. False when the attitude did
        /// not change, or when either quaternion is unusable.
        ///
        /// This is not what a disc is flown with. Between two of a drive's samples it is the disc's
        /// spin, past half a turn and reported the short way round about an axis that moves with the
        /// spin phase; the half that is flown is the direction those attitudes carry, below. What
        /// this is for is reading the disc's axis out of a whole trail, where the axes the turns
        /// report are the spin axis as each sample holds it.
        /// </summary>
        internal static bool Delta(double w, double x, double y, double z,
                                   double w0, double x0, double y0, double z0,
                                   out double axisX, out double axisY, out double axisZ, out double deg)
        {
            axisX = 0; axisY = 0; axisZ = 0; deg = 0;

            // q * conj(q0), Hamilton's four terms with the second quaternion conjugated and each
            // sign written out, because the signs are where this goes wrong: the product's parts are
            // w1*w2 - x1*x2 - y1*y2 - z1*z2, w1*x2 + x1*w2 + y1*z2 - z1*y2,
            // w1*y2 - x1*z2 + y1*w2 + z1*x2 and w1*z2 + x1*y2 - y1*x2 + z1*w2 with
            // (w2,x2,y2,z2) = (w0,-x0,-y0,-z0). What settles whether they are right is an invariant
            // src\TechDiscPanelCheck holds this to: a direction turned by q0 and then by this change
            // comes out the same as the direction q itself carries, for every pair of attitudes.
            // Flip one of these signs and the change is reported about an axis up to 175 degrees off
            // the axis the two attitudes really differ by, while its size stays within 5 degrees -
            // which is a disc's lean reported as its roll.
            var dw = w * w0 + x * x0 + y * y0 + z * z0;
            var dx = -w * x0 + x * w0 - y * z0 + z * y0;
            var dy = -w * y0 + y * w0 - z * x0 + x * z0;
            var dz = -w * z0 + z * w0 - x * y0 + y * x0;

            var n = Math.Sqrt(dw * dw + dx * dx + dy * dy + dz * dz);
            if (n < 1e-9 || !double.IsFinite(n)) return false;
            dw /= n; dx /= n; dy /= n; dz /= n;

            var half = Math.Acos(dw < -1 ? -1 : (dw > 1 ? 1 : dw));
            var s = Math.Sin(half);
            if (s < 1e-6) return false;         // no turn in this step
            axisX = dx / s; axisY = dy / s; axisZ = dz / s;
            deg = half * 2.0 * 180.0 / Math.PI;
            // Said the short way round. A quaternion carries a rotation, not the number of
            // turns, and acos only sees half of it: 200 degrees about this axis is the same
            // pose change as -160 degrees about it, and the short one is what a frame's spin
            // means - the disc's own orientation comes out the same either way.
            if (deg > 180.0) deg -= 360.0;
            return true;
        }

        /// <summary>
        /// A direction carried by an attitude: the vector `vx,vy,vz` turned by the unit quaternion
        /// `w,x,y,z`, in the same frame the quaternion turns in.
        ///
        /// This is how a disc's face normal is read out of a path, and it is read this way rather
        /// than as a turn between two samples because a direction cannot be aliased. The turn
        /// between two of a path's attitude samples is the disc's spin, and a disc spinning 18 times
        /// a second between samples tens of milliseconds apart has turned past half a circle, so
        /// `Delta` reports it the short way round - the pose comes out right and the axis does not,
        /// because the short way is about a different axis than the long one. The face normal of the
        /// attitude is whatever the attitude is, one sample at a time, and it turns only as fast as
        /// the disc's lean does: half a degree between samples at the fastest on every path
        /// measured, against the over 120 degrees the attitude itself turns.
        ///
        /// Written as the matrix of a quaternion rather than as `q * v * conj(q)` because the
        /// product is where a sign goes wrong silently, and because the six terms that make the
        /// matrix are the same six `Delta` is made of.
        /// </summary>
        internal static void ApplyUnit(double w, double x, double y, double z,
                                      double vx, double vy, double vz,
                                      out double ox, out double oy, out double oz)
        {
            ox = (1 - 2 * (y * y + z * z)) * vx + 2 * (x * y - z * w) * vy + 2 * (x * z + y * w) * vz;
            oy = 2 * (x * y + z * w) * vx + (1 - 2 * (x * x + z * z)) * vy + 2 * (y * z - x * w) * vz;
            oz = 2 * (x * z - y * w) * vx + 2 * (y * z + x * w) * vy + (1 - 2 * (x * x + y * y)) * vz;
        }
    }

    /// <summary>
    /// The path the simulation returned: times, positions, velocities and quaternions, in the
    /// simulation's own frame and units (metres, seconds, NWU). The timestamps are
    /// non-uniform, so playback reads them rather than assuming a step.
    /// </summary>
    internal sealed class FlightPath
    {
        internal double[] T;
        internal double[] X, Y, Z;
        internal double[] Vx, Vy, Vz;
        /// Quaternions, normalized. Null when the response carried none: the disc then flies
        /// the path's shape with the orientation the game gave it at the release.
        internal double[] Qw, Qx, Qy, Qz;

        internal int Count;
        internal double EndSec;
        /// The lowest z in the path, metres below the release (negative) or 0.
        internal double LowestZ;

        /// <summary>The disc's face normal in the simulator's own local frame, a unit vector: the
        /// direction its attitude quaternions carry as the thrower's up. `SampleNormalAt` turns this
        /// by a sample's quaternion and gets the direction the disc is facing in the world.
        ///
        /// It is read off the path rather than assumed to be the simulator's local +z, because the
        /// sentence that says which way a simulator's disc faces is nobody's published contract and
        /// a disc flown on the wrong normal leans the wrong way for its whole flight. What it is
        /// read from is the path's own turns: between two samples the disc's quaternion moves almost
        /// entirely by the disc's spin, and a spin is a turn about the disc's own axis, so the axis
        /// the first turns agree on is the axis the disc faces. Measured over the sixty paths
        /// under `analysis\flight-comparison\data`, that axis is the simulator's local +z to within
        /// 0.03 degrees on every one of them - the convention holds, and this reads it instead of
        /// trusting it.</summary>
        internal double AxisX, AxisY, AxisZ;
        /// <summary>How far the turns read from agree with each other, in degrees. Large means they
        /// are not all about one axis, which is a path with too little spin to read an axis off.</summary>
        internal double AxisSpreadDeg;
        /// <summary>How far the axis read from sits off the simulator's local +z, in degrees.
        /// `AxisNote` says which axis is flown and what the trail answered.</summary>
        internal double AxisOffLocalUpDeg;
        internal string AxisNote = "";

        /// <summary>
        /// Read one flight response. Shapes are accepted rather than assumed, because the
        /// published schema is the OpenAPI file and this build has only the prose: the
        /// documented parallel arrays (`t`, `p`, `v`, `qw`/`qx`/`qy`/`qz`), a `q` array of
        /// four, quaternions or vectors as objects naming their parts, and a list of sample
        /// objects under `samples`, `path`, `flight` or the response's own wrapper. A stream
        /// body is not read here - the mod asks for the whole flight, not the stream.
        /// </summary>
        internal static FlightPath Parse(string json, out string whyNot)
        {
            whyNot = null;
            var root = MiniJson.ParseObject(json);
            if (root == null) { whyNot = "the response is not a JSON object"; return null; }

            var o = root;
            var t = Doubles(o, "t");
            if (t == null)
            {
                // A wrapper the docs do not name: the path may sit one level down.
                foreach (var key in new[] { "flight", "data", "result", "path" })
                {
                    var child = MiniJson.Child(o, key);
                    if (child == null) continue;
                    var found = Doubles(child, "t");
                    if (found != null) { o = child; t = found; break; }
                }
            }
            if (t == null) { whyNot = "the response carries no t array of sample times"; return null; }

            var p = Triple(o, "p", "pos", "position", "positions");
            if (p == null) { whyNot = "the response carries no p array of positions"; return null; }

            var v = Triple(o, "v", "vel", "velocity", "velocities");
            var q = Quaternions(o);

            // A streamed body repeats the boundary sample in every chunk; the whole-flight
            // response can repeat its last one the same way. Two samples at one time make the
            // interpolation stutter, so a sample at a time already taken is dropped.
            var keep = new List<int>();
            double prev = double.NaN;
            for (var i = 0; i < t.Length; i++)
            {
                if (!double.IsFinite(t[i])) continue;
                if (!double.IsNaN(prev) && t[i] <= prev) continue;
                if (i >= p.Length / 3) break;
                if (!double.IsFinite(p[i * 3]) || !double.IsFinite(p[i * 3 + 1]) || !double.IsFinite(p[i * 3 + 2])) continue;
                prev = t[i];
                keep.Add(i);
            }
            if (keep.Count < 2) { whyNot = "the path has fewer than two usable samples"; return null; }

            var path = new FlightPath
            {
                T = new double[keep.Count],
                X = new double[keep.Count], Y = new double[keep.Count], Z = new double[keep.Count],
                Vx = v == null ? null : new double[keep.Count],
                Vy = v == null ? null : new double[keep.Count],
                Vz = v == null ? null : new double[keep.Count],
                Count = keep.Count,
            };
            for (var k = 0; k < keep.Count; k++)
            {
                var i = keep[k];
                path.T[k] = t[i];
                path.X[k] = p[i * 3]; path.Y[k] = p[i * 3 + 1]; path.Z[k] = p[i * 3 + 2];
                if (v != null && i * 3 + 2 < v.Length)
                {
                    path.Vx[k] = v[i * 3]; path.Vy[k] = v[i * 3 + 1]; path.Vz[k] = v[i * 3 + 2];
                }
                if (path.Z[k] < path.LowestZ) path.LowestZ = path.Z[k];
            }
            path.EndSec = path.T[keep.Count - 1];

            if (q != null)
            {
                path.Qw = new double[keep.Count]; path.Qx = new double[keep.Count];
                path.Qy = new double[keep.Count]; path.Qz = new double[keep.Count];
                var anyBad = false;
                for (var k = 0; k < keep.Count; k++)
                {
                    var i = keep[k];
                    if (i * 4 + 3 >= q.Length) { anyBad = true; break; }
                    var w = q[i * 4]; var x = q[i * 4 + 1]; var y = q[i * 4 + 2]; var z = q[i * 4 + 3];
                    if (!double.IsFinite(w) || !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z)) { anyBad = true; break; }
                    var n = Math.Sqrt(w * w + x * x + y * y + z * z);
                    if (n < 1e-9) { anyBad = true; break; }
                    // Positions arrive at 3 decimals and quaternion parts at 6, so they are
                    // not unit-length by construction and must be normalized before use.
                    path.Qw[k] = w / n; path.Qx[k] = x / n; path.Qy[k] = y / n; path.Qz[k] = z / n;
                }
                if (anyBad) { path.Qw = null; path.Qx = null; path.Qy = null; path.Qz = null; }
            }
            path.AssessDiscAxis();
            return path;
        }

        /// <summary>
        /// Read the disc's face normal out of the attitude trail: the axis its turns agree on, read
        /// in the disc's own frame rather than in the air it flies through. Called from `Parse`, so
        /// every path that carries quaternions has an axis and says how it was read.
        ///
        /// Each turn between two samples is the disc's spin followed by the lean it picked up in
        /// that step, so the turn's axis is the spin axis as that sample's attitude holds it - and
        /// carrying it back by the inverse of the sample's own attitude puts every one of them in the
        /// disc's frame, where they land on the same direction. Averaging the axes as world
        /// directions would not: the disc's axis swings through the air as it leans, and the average
        /// of those is a direction no sample ever faced. This is what a disc's face is in the
        /// simulator's local frame, which is the direction `SampleNormalAt` carries forward.
        ///
        /// Three things make this refuse and fall back to the simulator's local +z, which is what
        /// the sixty measured paths answer anyway: too few turns to average, turns whose size says
        /// none of it is a spin, and turns that do not agree on one axis. A path with little spin is
        /// the second case - with a putt's 300 rpm a sample moves 35 degrees rather than a drive's
        /// 129, and what a turn that small is about is the disc's lean rather than its axis.
        /// </summary>
        private void AssessDiscAxis()
        {
            AxisX = 0; AxisY = 0; AxisZ = 1;
            AxisSpreadDeg = 0; AxisOffLocalUpDeg = 0;
            if (Qw == null)
            {
                AxisNote = "no quaternions, so the disc keeps the attitude the game gave it";
                return;
            }

            const int pairs = 12;
            var sumX = 0.0; var sumY = 0.0; var sumZ = 0.0;
            var sumDeg = 0.0;
            var read = 0;
            for (var i = 0; i + 1 < Count && read < pairs; i++)
            {
                if (!FlightRotation.Delta(Qw[i + 1], Qx[i + 1], Qy[i + 1], Qz[i + 1],
                                          Qw[i], Qx[i], Qy[i], Qz[i],
                                          out var ax, out var ay, out var az, out var deg))
                    continue;               // two samples at one pose: nothing to read from that
                var len = Math.Sqrt(ax * ax + ay * ay + az * az);
                if (len < 1e-9 || !double.IsFinite(len)) continue;
                ax /= len; ay /= len; az /= len;
                // The axis as the air sees it, put into the disc's own frame by the inverse of the
                // attitude it was read from. Every sample then reports the same direction, however
                // far the disc has leaned since.
                FlightRotation.ApplyUnit(Qw[i], -Qx[i], -Qy[i], -Qz[i], ax, ay, az,
                                         out ax, out ay, out az);
                // An aliased turn is reported the short way round, which flips the axis with the
                // angle, so each axis is put on the same side as the ones already gathered.
                if (read > 0 && ax * sumX + ay * sumY + az * sumZ < 0)
                { ax = -ax; ay = -ay; az = -az; }
                sumX += ax; sumY += ay; sumZ += az;
                sumDeg += Math.Abs(deg);
                read++;
            }
            if (read < 3)
            {
                AxisNote = $"{read} of the trail's turns carry an axis, which is too few to read one " +
                           "off, so the disc's face is taken as the simulator's local +z";
                return;
            }
            var meanDeg = sumDeg / read;
            if (meanDeg < 40.0)
            {
                // Too little turn between samples for any of it to be the disc's spin. A drive's
                // samples answer some 120 degrees; a putt at 300 rpm answers 34, and what a turn that
                // small is about is the disc's lean rather than its axis, which would be read as the
                // face normal and lean the disc the wrong way for its whole flight.
                AxisNote = $"the trail's samples turn {meanDeg:0.#} deg on average, which is too little " +
                           "to be a spin, so the disc's face is taken as the simulator's local +z";
                return;
            }

            var n = Math.Sqrt(sumX * sumX + sumY * sumY + sumZ * sumZ);
            if (n < 1e-9 || !double.IsFinite(n))
            {
                AxisNote = "the trail's turns cancel rather than point, so the disc's face is taken " +
                           "as the simulator's local +z";
                return;
            }
            var mx = sumX / n; var my = sumY / n; var mz = sumZ / n;
            var spread = 0.0;
            foreach (var (vx, vy, vz) in TurnsOfAxis())
            {
                var c = Math.Clamp(vx * mx + vy * my + vz * mz, -1.0, 1.0);
                var d = Math.Acos(c) * 180.0 / Math.PI;
                if (d > 90.0) d = 180.0 - d;      // the axis is a line, not an arrow
                if (d > spread) spread = d;
            }
            AxisSpreadDeg = spread;
            if (spread > 25.0)
            {
                AxisNote = $"the trail's first {read} turns spread {spread:0.#} deg rather than " +
                           "agreeing on one axis, so the disc's face is taken as the simulator's " +
                           "local +z";
                return;
            }

            // The disc's top face, not its underside: a spin the other way reports its axis the
            // other way, and which end of that line the disc faces is settled by the simulator's
            // local frame, where the disc's face is +z.
            if (mz < 0) { mx = -mx; my = -my; mz = -mz; }
            AxisX = mx; AxisY = my; AxisZ = mz;
            AxisOffLocalUpDeg = Math.Acos(Math.Clamp(AxisZ, -1.0, 1.0)) * 180.0 / Math.PI;
            AxisNote = AxisOffLocalUpDeg <= 15.0
                ? $"its turns agree on one axis within {spread:0.#} deg, which sits " +
                  $"{AxisOffLocalUpDeg:0.#} deg off the simulator's local +z"
                : $"its turns agree on one axis within {spread:0.#} deg but that axis sits " +
                  $"{AxisOffLocalUpDeg:0.#} deg off the simulator's local +z, so it is flown as read";
        }

        /// <summary>The turn axes `AssessDiscAxis` gathered, each in the disc's own frame, re-read
        /// for the spread.</summary>
        private System.Collections.Generic.IEnumerable<(double, double, double)> TurnsOfAxis()
        {
            for (var i = 0; i + 1 < Count && i < 12; i++)
                if (FlightRotation.Delta(Qw[i + 1], Qx[i + 1], Qy[i + 1], Qz[i + 1],
                                         Qw[i], Qx[i], Qy[i], Qz[i],
                                         out var ax, out var ay, out var az, out _))
                {
                    var l = Math.Sqrt(ax * ax + ay * ay + az * az);
                    if (l < 1e-9 || !double.IsFinite(l)) continue;
                    FlightRotation.ApplyUnit(Qw[i], -Qx[i], -Qy[i], -Qz[i],
                                             ax / l, ay / l, az / l, out ax, out ay, out az);
                    yield return (ax, ay, az);
                }
        }

        /// <summary>
        /// The direction the disc faces at one playback second, in the simulator's own frame: its
        /// face normal carried by the path's interpolated attitude. False when the path carries no
        /// quaternions, which is the case where the disc keeps the attitude the game gave it.
        ///
        /// A direction rather than a rotation, and that is the point: this is the half of the
        /// simulator's attitude that a disc's lean is made of, and it carries none of the disc's
        /// spin, so it turns slowly enough to be flown. See `FlightRotation.ApplyUnit`.
        /// </summary>
        internal bool SampleNormalAt(double sec, out double x, out double y, out double z)
        {
            x = 0; y = 0; z = 0;
            if (Qw == null) return false;
            SampleAt(sec, out _, out _, out _, out _, out _, out _,
                     out var qw, out var qx, out var qy, out var qz);
            FlightRotation.ApplyUnit(qw, qx, qy, qz, AxisX, AxisY, AxisZ, out x, out y, out z);
            var n = Math.Sqrt(x * x + y * y + z * z);
            if (n < 1e-9 || !double.IsFinite(n)) { x = 0; y = 0; z = 1; return false; }
            x /= n; y /= n; z /= n;
            return true;
        }

        /// <summary>
        /// The path at one playback second: positions and velocities linearly between the two
        /// samples around it, quaternions by the shortest-path interpolation of those two.
        /// A clock past the last sample sits on the last sample rather than extrapolating -
        /// the guide says to pause at the end of the buffer, and the disc is handed back to
        /// the game when the path runs out anyway.
        /// </summary>
        internal void SampleAt(double sec, out double x, out double y, out double z,
                               out double vx, out double vy, out double vz,
                               out double qw, out double qx, out double qy, out double qz)
        {
            var i = IndexAt(sec);
            var j = i + 1 < Count ? i + 1 : i;
            var span = T[j] - T[i];
            var k = span > 1e-9 ? (sec - T[i]) / span : 0.0;
            if (k < 0) k = 0; if (k > 1) k = 1;

            x = Lerp(X[i], X[j], k); y = Lerp(Y[i], Y[j], k); z = Lerp(Z[i], Z[j], k);
            if (Vx != null) { vx = Lerp(Vx[i], Vx[j], k); vy = Lerp(Vy[i], Vy[j], k); vz = Lerp(Vz[i], Vz[j], k); }
            else { vx = 0; vy = 0; vz = 0; }

            qw = 1; qx = 0; qy = 0; qz = 0;
            if (Qw != null)
            {
                var w0 = Qw[i]; var a0 = Qx[i]; var b0 = Qy[i]; var c0 = Qz[i];
                var w1 = Qw[j]; var a1 = Qx[j]; var b1 = Qy[j]; var c1 = Qz[j];
                // The shortest way round: a quaternion and its negative are the same turn.
                var dot = a0 * a1 + b0 * b1 + c0 * c1 + w0 * w1;
                if (dot < 0) { a1 = -a1; b1 = -b1; c1 = -c1; w1 = -w1; }
                qw = Lerp(w0, w1, k); qx = Lerp(a0, a1, k); qy = Lerp(b0, b1, k); qz = Lerp(c0, c1, k);
                var n = Math.Sqrt(qw * qw + qx * qx + qy * qy + qz * qz);
                if (n > 1e-9) { qw /= n; qx /= n; qy /= n; qz /= n; }
            }
        }

        /// <summary>The speed at one playback second, in the mph the game's Throw records
        /// (the game's own UpdateThrowData converts m/s by 2.23694).</summary>
        internal double SpeedMphAt(double sec)
        {
            SampleAt(sec, out _, out _, out _, out var vx, out var vy, out var vz, out _, out _, out _, out _);
            return Math.Sqrt(vx * vx + vy * vy + vz * vz) * 2.23694;
        }

        /// <summary>How far the path travelled along the throw's own line, in metres - the
        /// simulation's carry, which is not the game's distance (R5: the game counts the roll
        /// to the final lie, the path ends at ground contact).</summary>
        internal double CarryM => Count == 0 ? 0 : X[Count - 1];

        /// <summary>The sample index at or before `sec`.</summary>
        private int IndexAt(double sec)
        {
            if (sec <= T[0]) return 0;
            if (sec >= EndSec) return Count - 1;
            var lo = 0; var hi = Count - 1;
            while (hi - lo > 1)
            {
                var mid = (lo + hi) / 2;
                if (T[mid] <= sec) lo = mid; else hi = mid;
            }
            return lo;
        }

        private static double Lerp(double a, double b, double k) => a + (b - a) * k;

        /// <summary>One line for the log: what the path is, before any of it is flown.</summary>
        internal string Summary() =>
            $"{Count} samples over {EndSec:0.##} s, ending {X[Count - 1]:0.#} m along the line " +
            $"and {LowestZ:0.#} m below the release" +
            (Qw == null ? ", no quaternions (the disc keeps the game's own attitude)" : "") +
            (Vx == null ? ", no velocities" : "");

        private static double[] Doubles(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.TryGetValue(key, out var v)) return null;
            if (v is not List<object> items) return null;
            var outp = new double[items.Count];
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i] is not double d) return null;
                outp[i] = d;
            }
            return outp;
        }

        /// <summary>A list of three-number records under the first key that holds one: an
        /// array of arrays, or an array of objects naming x/y/z (or 0/1/2).</summary>
        private static double[] Triple(Dictionary<string, object> o, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (o == null || !o.TryGetValue(key, out var v)) continue;
                var flat = Flatten(v);
                if (flat != null && flat.Length >= 3) return flat;
            }
            return null;
        }

        private static double[] Quaternions(Dictionary<string, object> o)
        {
            if (o == null) return null;
            var w = Doubles(o, "qw"); var x = Doubles(o, "qx"); var y = Doubles(o, "qy"); var z = Doubles(o, "qz");
            if (w != null && x != null && y != null && z != null &&
                w.Length == x.Length && w.Length == y.Length && w.Length == z.Length)
            {
                var outp = new double[w.Length * 4];
                for (var i = 0; i < w.Length; i++)
                {
                    outp[i * 4] = w[i]; outp[i * 4 + 1] = x[i]; outp[i * 4 + 2] = y[i]; outp[i * 4 + 3] = z[i];
                }
                return outp;
            }
            return Flatten(ChildValue(o, "q", "quaternion", "quaternions", "rot", "orientation"));
        }

        private static object ChildValue(Dictionary<string, object> o, params string[] keys)
        {
            foreach (var k in keys)
                if (o != null && o.TryGetValue(k, out var v)) return v;
            return null;
        }

        /// <summary>Flatten a list of three- or four-number records into one double array, or
        /// a flat list of numbers as it is. Returns null when the shape is neither.</summary>
        private static double[] Flatten(object v)
        {
            if (v is not List<object> items) return null;
            if (items.Count == 0) return null;

            if (items[0] is double)
            {
                var flat = new double[items.Count];
                for (var i = 0; i < items.Count; i++)
                    if (items[i] is not double d) return null;
                    else flat[i] = d;
                return flat;
            }

            var width = WidthOf(items[0]);
            if (width == 0) return null;
            var outp = new double[items.Count * width];
            for (var i = 0; i < items.Count; i++)
            {
                var part = PartOf(items[i], width);
                if (part == null) return null;
                for (var k = 0; k < width; k++) outp[i * width + k] = part[k];
            }
            return outp;
        }

        private static int WidthOf(object item)
        {
            if (item is List<object> l) return l.Count;
            if (item is Dictionary<string, object> o)
                return o.ContainsKey("w") ? 4 : (o.ContainsKey("x") ? 3 : 0);
            return 0;
        }

        private static double[] PartOf(object item, int width)
        {
            if (item is List<object> l)
            {
                if (l.Count != width) return null;
                var p = new double[width];
                for (var k = 0; k < width; k++)
                    if (l[k] is not double d) return null;
                    else p[k] = d;
                return p;
            }
            if (item is Dictionary<string, object> o)
            {
                var keys = width == 4
                    ? new[] { "w", "x", "y", "z" }
                    : new[] { "x", "y", "z" };
                var p = new double[width];
                for (var k = 0; k < width; k++)
                    if (!MiniJson.TryDouble(o, keys[k], out var d)) return null;
                    else p[k] = d;
                return p;
            }
            return null;
        }
    }
}
