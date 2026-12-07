// AttitudeTrail.cs - the flying disc's own motion, sampled every frame, so the offline model can
// be checked against the mechanism it claims to copy rather than against its landing spot.
//
// plans\tuned-flight-within-5m.md's step 1 is "make the model reproduce the game's flights" - the
// tuning fitted on top of that is what the game is given. Until now the only thing the tuner could
// check a model against was where the throw ended: carry, sideways, apex, air time. Those four
// numbers say nothing about *how* a flight got there, and the how is where the model and PhysX
// disagree. The model rolls the disc over with Huckit's quasi-steady precession rate
// `-mom / (spin * (jxy - jz) * mass)`; PhysX integrates a rigid body's Euler equations on a fixed
// step, which precesses at that rate only when the spin is fast compared with the step. Stage 1 of
// the fit absorbs the difference into `momentScale` and `inertiaScale` - but a scale fitted at one
// spin rate does not hold at another, and stage 1's answer has `inertiaScale` around 5 while the
// game is given a section of its own that changes it again. That is how a tune fitted in the model
// can land 15 m short and 40 m to the wrong side in the game, which is what
// `analysis/flight-comparison/data/acc-Captain-r99.csv` measured.
//
// This writes what the disc actually did, frame by frame, in the same aim frame the model's ground
// frame uses: carry along the aim, sideways positive to the thrower's right, height above the
// release, and beside them the disc's attitude (roll and nose as the model defines them), the
// angular velocity resolved on the aim axes, and the spin about the disc's own axis. With that
// trail the model's rotational law is a thing that can be measured - the roll rate PhysX produced
// at each spin rate and each pitching moment - instead of a thing absorbed into a scale.
//
// A flight driven by `SimulatedFlight` writes this trail from the same rigid body, so one column
// reads both sides of a wind comparison: on a game-engine flight the game's own turnover, on a
// simulated-path flight the path's lean plus the turnover the wind's pitching moment walked onto it
// (`WindLean.cs`). Same wind on both sides - `Debug.WindOverride` or a harness row's `wind` column,
// which the sim samples through the game's own `WeatherManager.GetWindAtPos` - and the two
// `roll_deg` trails against each other are the check that says whether the borrowed term matches;
// the telemetry row's `wind_lean_deg` column says what the sim side walked.
//
// `Debug.AttitudeProbeFile` names the CSV; empty writes nothing and samples nothing, so a normal
// session pays nothing for it. Rows are kept in memory during the throw and appended when it
// ends, next to the throw's telemetry row, because a per-frame file write on a game running at
// hundreds of frames a flight is a harness that measures its own overhead.
//
// The attitude is read from `rb.rotation`, not `transform.rotation`: the flight behaviour's own
// `AngularDragForce` assigns `transform.rotation = rb.rotation` before using the transform, which
// says the two can differ, and the rigid body is what PhysX integrated. Angles are in the model's
// sign conventions so a trail row can be read against a model sample directly: roll positive is
// the disc's top tilted to the thrower's left (hyzer for a right-hand backhand throw), nose
// positive is nose up, and the angular velocity components are positive in the same directions.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using Dgm;
using UnityEngine;

namespace TechDiscInput
{
    internal static class AttitudeTrail
    {
        /// Debug.AttitudeProbeFile: where the trails go. Empty = the trail is off.
        internal static string FilePath = "";

        /// How many throws have been written, so a session can say what it captured.
        internal static int ThrowsWritten;

        private static readonly StringBuilder Buf = new StringBuilder();
        private static bool _on;
        private static Vector3 _start, _aim, _right;
        private static float _t0;
        private static int _samples;

        private const string Header =
            "# The flying disc's own motion, sampled every frame of one throw.\n" +
            "# Written by Debug.AttitudeProbeFile. Frame of reference: x along the aim the disc left\n" +
            "# along, positive away from the thrower; positive sideways to the thrower's RIGHT;\n" +
            "# height above the release point. Angles in degrees, in the offline model's signs:\n" +
            "# roll positive = top tilted to the thrower's left (hyzer for RHBH), nose positive =\n" +
            "# nose up. omega_* are rad/s about those same axes; spin_rpm is about the disc's own\n" +
            "# axis, signed, from the rigid body.\n" +
            "# t_sec,carry_m,right_m,height_m,speed_ms,v_aim,v_right,v_up,omega_aim,omega_right,omega_up,spin_rpm,roll_deg,nose_deg\n";

        /// <summary>Begin a trail. Called from the same place the telemetry row begins, so the
        /// aim frame and the release state are the ones the throw actually left with.</summary>
        internal static void BeginThrow(Throw t, DiscBehaviour disc, Vector3 start, Vector3 flatAim,
                                        Vector3 right, float t0)
        {
            _on = false;
            _samples = 0;
            Buf.Clear();
            if (string.IsNullOrEmpty(FilePath) || t == null) return;

            _start = start;
            _aim = flatAim;
            _right = right;
            _t0 = t0;

            var mold = t.disc == null ? null : t.disc.Mold;
            Buf.AppendLine("# throw row=" + (ThrowScript.RowId ?? "") +
                           " tag=" + (FlightRecorder.SessionTag == null ? "" : FlightRecorder.SessionTag.Value ?? "") +
                           " disc=" + (mold == null ? "?" : mold.moldName ?? "") +
                           " moldType=" + (mold == null ? "?" : mold.moldType.ToString()) +
                           " mph=" + Fmt(t.launchSpeed) + " rpm=" + Fmt(t.launchRPM) +
                           " hyzerDeg=" + Fmt(t.initialHyzerAngle) + " noseDeg=" + Fmt(t.initialNoseAngle) +
                           " elevDeg=" + Fmt(TechDiscInputPlugin.ElevationDeg(t)) +
                           " turn=" + Fmt(mold == null ? double.NaN : mold.turn) +
                           " fade=" + Fmt(mold == null ? double.NaN : mold.fade) +
                           " massKg=" + Fmt(mold == null ? double.NaN : mold.mass) +
                           " diaM=" + Fmt(mold == null ? double.NaN : mold.diameter) +
                           " jxy=" + Fmt(mold == null ? double.NaN : mold.jxy) +
                           " jz=" + Fmt(mold == null ? double.NaN : mold.jz) +
                           " rbMassKg=" + Fmt(disc == null ? double.NaN : disc.GetRigidbody() == null ? double.NaN : disc.GetRigidbody().mass));
            Buf.AppendLine(Header.TrimEnd('\n'));
            Buf.AppendLine("t_sec,carry_m,right_m,height_m,speed_ms,v_aim,v_right,v_up,omega_aim,omega_right,omega_up,spin_rpm,roll_deg,nose_deg");
            _on = true;
        }

        /// <summary>One frame of the throw. `pos`, `velocity` and `omega` are the disc's world
        /// position, world velocity and world angular velocity; `rot` is the rigid body's
        /// rotation.</summary>
        internal static void Sample(Vector3 pos, Vector3 velocity, Quaternion rot, Vector3 omega, float now)
        {
            if (!_on) return;
            if (_aim.sqrMagnitude < 1e-8f) return;

            Vector3 left = -_right;
            Vector3 off = pos - _start;
            Vector3 up = rot * Vector3.up;

            float carry = Vector3.Dot(off, _aim);
            float right = Vector3.Dot(off, _right);
            float height = off.y;

            float speed = velocity.magnitude;

            float rollDeg = (float)(Math.Atan2(Vector3.Dot(up, left), Vector3.Dot(up, Vector3.up)) * 180.0 / Math.PI);
            float d = Vector3.Dot(up, _aim);
            if (d > 1f) d = 1f; else if (d < -1f) d = -1f;
            float noseDeg = (float)(-Math.Asin(d) * 180.0 / Math.PI);

            float spinRads = Vector3.Dot(omega, up);

            Buf.AppendLine(string.Join(",", new string[]
            {
                Fmt(now - _t0), Fmt(carry), Fmt(right), Fmt(height),
                Fmt(speed),
                Fmt(Vector3.Dot(velocity, _aim)), Fmt(Vector3.Dot(velocity, _right)), Fmt(velocity.y),
                Fmt(Vector3.Dot(omega, _aim)), Fmt(Vector3.Dot(omega, _right)), Fmt(omega.y),
                Fmt(spinRads * 30.0f / (float)Math.PI),
                Fmt(rollDeg), Fmt(noseDeg),
            }));
            _samples++;
        }

        /// <summary>The throw ended: append the block and say so in the log.</summary>
        internal static void End()
        {
            if (!_on) return;
            _on = false;
            if (_samples == 0)
            {
                Buf.Clear();
                return;
            }
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(FilePath, Buf.ToString(), Encoding.UTF8);
                ThrowsWritten++;
                TechDiscInputPlugin.Log.LogInfo("ATTITUDE TRAIL: " + _samples + " samples appended to " + FilePath);
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogWarning("ATTITUDE TRAIL: " + FilePath + " could not be written: " + e.Message);
            }
            Buf.Clear();
        }

        /// Off mid-throw (a session that has to stop), so a half throw is not written as a trail.
        internal static void Discard()
        {
            _on = false;
            Buf.Clear();
        }

        private static string Fmt(double v)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? "?" : v.ToString("0.000000", CultureInfo.InvariantCulture);
        }
    }
}
