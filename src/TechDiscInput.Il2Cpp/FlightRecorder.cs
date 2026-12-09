// What a throw actually did, in a row of a CSV.
//
// The plugin already logged two lines per throw - `launch:` (the state the physics received)
// and `throw landed:` (the game's distance, the penalty, the flight time) - plus a drift line.
// That is not enough to compare a flight with a simulation: the game's distance is a 3-D line
// from the hand to the final lie, roll included (plans\game-physics-vs-techdisc.md's R5), and
// a simulation ends at ground contact on a flat plane. Comparing those two numbers compares two
// different quantities. So this file records the flight itself:
//
//   * where the disc left from, along which aim, with which launch state;
//   * every frame's position, so the apex (above the release and above the ground under it),
//     the lowest point and the speed through the flight are measured rather than guessed;
//   * the first touch of the ground - when, how far along the aim line, how far to one side,
//     how fast it was moving then - which is the number a simulation's last sample answers to;
//   * the roll from that touch to the final lie, reported beside it rather than folded in;
//   * what the disc hit: the game's own collision callback names the layer it hit (Terrain,
//     TerrainTrees, Obstacles, Chains, Basket, ...), the foliage sweep's impact registration,
//     the chain-collision velocity cap, and the game's own penalty flag. A throw that hit
//     something is a discarded data item, and the flags are what say so;
//   * for a disc flown on a simulated path, the path's own numbers (carry, sideways, apex,
//     length) and where the disc was handed back to the game, so the path and the flight can be
//     read apart.
//
// One CSV row per throw, appended as the throw ends, and one log line with the same numbers so
// a run can be read from the log without the file. The file is written where the config points;
// empty means the game's own data folder, which is what a normal session would use, and a
// harness run points it at the repo's measurement folder.
//
// Every lateral number is in metres, positive to the RIGHT of the aim line the disc left along
// - the same side Plugin.LateralDriftFt calls right (`Vector3.Cross(up, aim)`), and the
// simulation's west (its +y, the thrower's left) is negated into it. A hyzer fade therefore
// reads negative.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using Dgm;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace TechDiscInput
{
    /// The per-throw telemetry. An injected MonoBehaviour so it can sample the disc every
    /// frame; the patches in Plugin.cs hand it the release and the end.
    public class FlightRecorder : MonoBehaviour
    {
        /// Debug.RecordFlight: off writes nothing and samples nothing.
        internal static BepInEx.Configuration.ConfigEntry<bool> RecordOn;

        /// Debug.FlightLogFile: where the CSV goes. Empty = TechDiscInput\flight-telemetry.csv
        /// in the game's own data folder; a path with a separator in it is taken against the
        /// game's working folder, which is how a measurement run points it at the repo.
        internal static BepInEx.Configuration.ConfigEntry<string> LogPath;

        /// Debug.SessionTag: written into every row, so several runs of throws land in one file
        /// and stay told apart (game-physics vs simulated-path, one tag each).
        internal static BepInEx.Configuration.ConfigEntry<string> SessionTag;

        private static FlightRecorder _current;

        public FlightRecorder(IntPtr ptr) : base(ptr) { _current = this; }

        internal static void Create()
        {
            ClassInjector.RegisterTypeInIl2Cpp<FlightRecorder>();
            var go = new GameObject("TechDiscFlightRecorder");
            GameObject.DontDestroyOnLoad(go);
            go.AddComponent<FlightRecorder>();
        }

        /// Where the CSV goes: the same rule TechDiscLink's throw log uses, so a harness run
        /// can name a repo path and a bare name still lands in the game's data folder.
        internal static string Path_() =>
            TechDiscTokenStore.ResolvePath(LogPath == null ? "" : (LogPath.Value ?? ""), "flight-telemetry.csv");

        /// The columns, in the order a row is written. All lengths metres, all angles degrees,
        /// all lateral numbers positive to the right of the aim line. `range` is 1 on a row thrown
        /// on the Driving Range - one flat field at `range_field_y`, with nothing standing in the way
        /// and the air of whichever of its layouts was played, which the `wind` column carries -
        /// which is what lets a tuning fitted on those rows be told
        /// apart from a tuning fitted on fairways, and a row from a hole that merely happens to be
        /// flat from one that is flat because a course said so.
        internal static readonly string[] Columns =
        {
            "tag", "seq", "row_id", "mode", "source", "flight", "engine", "course", "range", "range_field_y",
            "hole", "pin", "putt", "forehand", "lefty",
            "disc", "mold_type", "mold_speed", "mold_glide", "mold_turn", "mold_fade", "mold_mass_kg", "mold_dia_m",
            "rb_mass_kg",
            "mph", "rpm", "hyzer_deg", "nose_deg", "oat_torque", "elev_deg", "aim_azimuth_deg", "aim_offset_deg",
            "start_x", "start_y", "start_z",
            "wind_off", "wind_course", "wind_override", "wind_samples_asked", "wind_samples_calm",
            "wind_samples_named", "wind_strength", "wind_drag_fraction", "wind_push_fraction",
            "wind_drag_shape",
            "wind_lean_fraction", "wind_lean_deg", "wind_lean_peak_deg_per_s",
            "wind_bias_along", "wind_bias_right", "wind_bias_up", "wind_bias_samples",
            "wind_gated_frames",
            "apex_y", "apex_above_release", "apex_above_ground", "apex_time",
            "release_ms", "min_ms", "samples",
            "touch_time", "touch_x", "touch_y", "touch_z", "touch_carry", "touch_right",
            "touch_above_release", "touch_ms", "touch_rpm",
            "final_x", "final_y", "final_z", "final_carry", "final_right",
            "game_distance", "roll", "duration",
            "basket", "penalized", "collided_object", "hit_chains", "chain_out",
            "foliage_hits", "hit_layers", "hard_stop", "spike", "roller",
            "sim_samples", "sim_end_sec", "sim_carry", "sim_right", "sim_apex", "sim_end_below",
            "handback_sec", "handback_why", "aero_steps_skipped",
            "clean", "discard_reason", "utc",
        };

        // ---- the throw being recorded ----
        private bool _active;
        private int _seq;
        private DiscBehaviour _disc;
        private Throw _throw;
        private Rigidbody _rb;
        private Vector3 _start, _aim, _right, _flatAim;
        private float _releaseY;
        private float _t0;
        private float _lastSampleT;
        private float _lastSpeed;
        private int _samples;
        private int _droppedCount;

        private float _apexY, _apexAboveGround, _apexTime;
        private float _releaseMs;
        private float _minSpeed = float.MaxValue;
        private bool _touched;
        private float _touchTime, _touchMs, _touchRpm;
        private Vector3 _touchPos;
        private float _touchAboveRelease;

        private string _rowId = "", _mode = "", _flightNote = "", _engineNote = "";
        /// <summary>The wind the harness was answering when this throw left, in the thrower's
        /// words, or empty when the hole's own wind ran. Taken at the launch line, because the
        /// harness clears it when the throw completes.</summary>
        private string _windAnswer = "";
        private string _course = "", _hole = "", _pin = "";
        private float _aimOffset;
        /// How many foliage contacts still count as a clean flight. Debug.MaxFoliageHits.
        internal static int MaxFoliageHits = 0;

        private int _foliageHits;
        private int _hardStops;
        private readonly StringBuilder _hitLayers = new StringBuilder();

        /// Begin a throw. Called from the DiscBehaviour.Throw postfix, after LaunchTuner and
        /// after SimulatedFlight.AttachTo, so what it reads is the state the disc really left
        /// with and the flight note says who is flying it.
        internal static void BeginThrow(DiscBehaviour disc, Throw t)
        {
            var r = _current;
            if (r == null) return;
            if (RecordOn == null || !RecordOn.Value) return;
            if (disc == null || t == null) return;

            r._active = true;
            r._seq++;
            r._disc = disc;
            r._throw = t;
            r._rb = disc.GetRigidbody();
            r._start = t.startPosition;
            r._releaseY = r._start.y;
            r._aim = t.direction;
            r._flatAim = new Vector3(r._aim.x, 0f, r._aim.z);
            if (r._flatAim.sqrMagnitude < 1e-8f) r._flatAim = new Vector3(0f, 0f, 1f);
            r._flatAim = r._flatAim.normalized;
            r._right = Vector3.Cross(Vector3.up, r._flatAim);
            r._t0 = Time.time;
            r._lastSampleT = r._t0;
            r._lastSpeed = r._rb == null ? 0f : r._rb.linearVelocity.magnitude;
            r._releaseMs = r._lastSpeed;
            r._samples = 0;
            r._droppedCount = 0;
            r._apexY = r._start.y;
            r._apexAboveGround = disc.GroundDistance;
            r._apexTime = 0f;
            r._minSpeed = float.MaxValue;
            r._touched = false;
            r._touchTime = 0f;
            r._touchMs = 0f;
            r._touchRpm = 0f;
            r._touchPos = r._start;
            r._touchAboveRelease = 0f;
            r._foliageHits = 0;
            r._hardStops = 0;
            r._hitLayers.Clear();
            // The wind this throw is being answered with, taken now: by the landing the harness
            // has cleared it, and a row that says nothing about the wind is a row that cannot be
            // read next to the row of the same throw in the other wind.
            r._windAnswer = WindHarness.AnswerText;
            HoleHarness.NoteThrowStarted();
            r._rowId = ThrowScript.RowId ?? "";
            r._mode = ThrowScript.Mode ?? "";
            r._aimOffset = ThrowScript.AimOffsetDeg;
            r._flightNote = SimulatedFlight.FlightNote();
            // Which flight engine the throw is being built on. `flight` says whether a path is being
            // flown, but the game's own engine and the tuned one both answer "game physics", and a
            // sweep that puts three engines in one file is read by this column. It is taken at the
            // release, which is when the selection is asked of.
            r._engineNote = FlightRule.Key(FlightEngine.SelectedOption()) +
                            (FlightEngine.ForceDisableWind() ? " (TechDisc.ForceDisableWind)" : "");
            ReadPlace(r);
            AttitudeTrail.BeginThrow(t, disc, r._start, r._flatAim, r._right, r._t0);
        }

        /// The game's own collision callback on the disc, from a prefix in Plugin.cs. `layer`
        /// is the layer name of what it hit, which is how a tree is told from the fairway.
        internal static void NoteCollision(string layerName, string objectName, Vector3 point)
        {
            var r = _current;
            if (r == null || !r._active) return;
            if (r._hitLayers.Length > 0) r._hitLayers.Append("|");
            r._hitLayers.Append((layerName ?? "?") + ":" + (objectName ?? "?"));
        }

        /// The foliage impact system registered an impact near the disc: grass, bush or tree.
        internal static void NoteFoliage(Vector3 worldPos, float speed)
        {
            var r = _current;
            if (r == null || !r._active) return;
            if (Vector3.Distance(worldPos, r._disc == null ? r._start : r._disc.transform.position) > 3f) return;
            r._foliageHits++;
            if (r._hitLayers.Length > 0) r._hitLayers.Append("|");
            r._hitLayers.Append($"foliage:{speed:0.0}m/s");
        }

        /// The throw ended. Write the row, and say the same in the log.
        internal static void NoteComplete(Throw t, Vector3 endPosition, bool isInsideBasket)
        {
            var r = _current;
            if (r == null || !r._active || r._throw != t) return;
            r._active = false;
            HoleHarness.NoteThrowEnded();
            try { r.Write(t, endPosition, isInsideBasket); }
            catch (Exception e) { TechDiscInputPlugin.Log.LogWarning($"flight telemetry row failed: {e.Message}"); }
            AttitudeTrail.End();
        }

        private void Update()
        {
            if (!_active || RecordOn == null || !RecordOn.Value) return;
            if (_disc == null || _rb == null) { _droppedCount++; return; }
            if (!_disc.IsThrown) { if (_disc.ThrowComplete) return; _droppedCount++; return; }

            var p = _disc.transform.position;
            var now = Time.time;
            var dt = now - _lastSampleT;
            _lastSampleT = now;
            if (dt <= 0f) return;
            _samples++;

            var speed = _rb.linearVelocity.magnitude;
            if (speed < _minSpeed) _minSpeed = speed;
            AttitudeTrail.Sample(p, _rb.linearVelocity, _rb.rotation, _rb.angularVelocity, now);

            // A drop this sudden while still in the air is a collision, not aerodynamics: the
            // chain-collision cap (plans\game-physics-vs-techdisc.md R11) clamps to 10 m/s in
            // one step, and a tree takes a comparable bite out of a 24 m/s disc.
            if (_lastSpeed > 6f && speed < _lastSpeed * 0.65f && _disc.GroundDistance > 0.4f) _hardStops++;
            _lastSpeed = speed;

            var above = _disc.GroundDistance;
            if (p.y > _apexY) { _apexY = p.y; _apexTime = now - _t0; }
            if (above > _apexAboveGround) _apexAboveGround = above;

            // The first touch. GroundDistance is the game's own height above the ground, and
            // IsGrounded is its own answer; the 0.15 s grace is because the disc leaves from
            // the hand about a metre over the pad and can read grounded for a frame.
            if (!_touched && now - _t0 > 0.15f && (_disc.IsGrounded || above < 0.25f))
            {
                _touched = true;
                _touchTime = now - _t0;
                _touchPos = p;
                _touchAboveRelease = p.y - _releaseY;
                _touchMs = speed;
                _touchRpm = _throw == null ? 0f : _throw.currentRPM;
            }
        }

        private void Write(Throw t, Vector3 end, bool basket)
        {
            var mold = t.disc == null ? null : t.disc.Mold;
            var flat = _flatAim;
            var right = _right;
            var offEnd = end - _start;
            var offTouch = _touchPos - _start;
            var carryEnd = Vector3.Dot(offEnd, flat);
            var rightEnd = Vector3.Dot(offEnd, right);
            var carryTouch = _touched ? Vector3.Dot(offTouch, flat) : 0f;
            var rightTouch = _touched ? Vector3.Dot(offTouch, right) : 0f;
            var roll = _touched ? Vector3.Distance(_touchPos, end) : 0f;
            var azimuth = Math.Atan2(flat.x, flat.z) * 180.0 / Math.PI;

            SimulatedFlight.PathMetrics sim;
            var haveSim = SimulatedFlight.LastPathMetrics(out sim);

            // Calm, not Debug.NoWind alone: the app's ForceDisableWind box answers the game's wind
            // samples calm too, and a row flown in still air that said wind on would be read
            // against a windy row as a physics difference.
            var windOff = WindHarness.Calm;
            var hitChains = _disc != null && _disc.hasHitChains;
            var collided = t.hasCollidedWithObject;
            var layers = _hitLayers.ToString();
            var blocked = BlockedLayers(layers);

            // The rule this dataset is measured under: a throw that hit a tree or an obstacle,
            // that met the chains, that was penalized, or that lost its speed in one frame, is
            // not a flight the launch state explains - it is discarded and the aim moves.
            // Foliage is counted the same way only past Debug.MaxFoliageHits: a throw that
            // brushed a few leaves on its way down, with no hard collider and no speed drop,
            // still flew the air the row describes, and a hole whose corridor is wooded would
            // otherwise throw away every fast and high release the matrix asks for. The count is
            // in the row either way, and a clean row that brushed is said as brushed.
            // A `sim` row is a path the harness put on the disc, not a throw the game's rules
            // judged: the path ends by stopping the disc, which the game reads as a penalty and
            // as a one-frame loss of speed. Those two say nothing about the flight on a sim row,
            // so they are written into the row instead of discarding it. What the disc really
            // met - a hard collider, the chains - discards it on either side.
            var simRow = _mode == "sim";
            var reason = "";
            if (blocked != null) reason = "hit " + blocked;
            if (_foliageHits > MaxFoliageHits) reason = (reason.Length > 0 ? reason + "; " : "") + _foliageHits + " foliage hit(s)";
            if (hitChains || t.chainOut) reason = (reason.Length > 0 ? reason + "; " : "") + "chains/basket";
            if (!simRow && t.wasPenalized) reason = (reason.Length > 0 ? reason + "; " : "") + "penalized";
            if (!simRow && _hardStops > 0) reason = (reason.Length > 0 ? reason + "; " : "") + _hardStops + " hard speed drop(s)";
            if (_droppedCount > 5) reason = (reason.Length > 0 ? reason + "; " : "") + _droppedCount + " lost-frame samples";
            var clean = reason.Length == 0;
            if (clean && simRow && (t.wasPenalized || _hardStops > 0))
                reason = "clean (path flown; the game's rules flagged " +
                         (t.wasPenalized ? "a penalty" : "the path's last frame") +
                         (_hardStops > 0 ? " and a speed drop at the path's end" : "") + ")";
            if (clean && _foliageHits > 0)
                reason = $"clean (brushed {_foliageHits} foliage, at or under Debug.MaxFoliageHits)";

            var sb = new StringBuilder();
            Add(sb, Tag());
            Add(sb, _seq);
            Add(sb, _rowId);
            Add(sb, _mode);
            Add(sb, LaunchState.Source);
            // Which numbers the disc flew, when the tuned engine was on: the tier the throw was looked
            // up in. "game physics" is what the game's engine and the tuned one both answer, and a row
            // that does not say which numbers its disc flew cannot be read against a row that does
            // (plans\tuned-flight-every-disc.md: no scoring a row the log does not name).
            Add(sb, _flightNote + TunedFlight.TierNote());
            Add(sb, _engineNote);
            Add(sb, _course);
            // Whether this throw was made on the driving range, and at what height its ground is.
            // `course` already names the course, but `Debug.DrivingRangeOnHole` puts the field onto
            // a hole of another course, so the course name alone cannot say a flight was thrown
            // over one height - and a tuning read against another run's rows needs to know that.
            Add(sb, DrivingRangeWorld.Active ? 1 : 0);
            Add(sb, DrivingRangeWorld.Active ? DrivingRangeWorld.FieldY : double.NaN);
            Add(sb, _hole);
            Add(sb, _pin);
            Add(sb, t.isPutt);
            Add(sb, t.forehand);
            Add(sb, t.lefty);
            Add(sb, mold == null ? TechDiscInputPlugin.DiscName(t) : mold.moldName);
            Add(sb, mold == null ? "?" : mold.moldType.ToString());
            Add(sb, mold == null ? double.NaN : mold.speed);
            Add(sb, mold == null ? double.NaN : mold.glide);
            Add(sb, mold == null ? double.NaN : mold.turn);
            Add(sb, mold == null ? double.NaN : mold.fade);
            Add(sb, mold == null ? double.NaN : mold.mass);
            Add(sb, mold == null ? double.NaN : mold.diameter);
            // The disc's own rigidbody mass, which is what the game divides its aerodynamic
            // forces by and what SetInertiaTensor multiplied the mold's constants by. It is not
            // the mold's listed mass: the tuned engine's turn and fade force is sent as an
            // acceleration times this number, and src\TechDiscPhysics flies a disc on a mass, so
            // the fit needs the one the flying disc actually has rather than the one its card
            // prints.
            Add(sb, _rb == null ? double.NaN : _rb.mass);
            Add(sb, t.launchSpeed);
            Add(sb, t.launchRPM);
            Add(sb, t.initialHyzerAngle);
            Add(sb, t.initialNoseAngle);
            Add(sb, t.throwPenalties.offAxisTorque);
            Add(sb, TechDiscInputPlugin.ElevationDeg(t));
            Add(sb, azimuth);
            Add(sb, _aimOffset);
            Add(sb, _start.x); Add(sb, _start.y); Add(sb, _start.z);
            Add(sb, windOff);
            Add(sb, WindHarness.CourseWind);
            Add(sb, _windAnswer);
            Add(sb, WindHarness.Asked);
            Add(sb, WindHarness.Answered);
            Add(sb, WindHarness.Overridden);
            // What the wind term did to a disc flying a path - the wind's own block, because a
            // column is read by name and a row's values must land where its header says. Only a
            // `sim` row is asked: the path metrics are the last path the harness flew, so a
            // `game` row reading them would report a bias from the throw before it. A row whose
            // wind_strength is 0 had no wind term at all, which is what makes an off run provably
            // the still-air path, and a `game` row's wind is the game's aerodynamics, which show
            // in the flight itself rather than in a bias.
            //
            // wind_push_fraction and wind_drag_shape join wind_strength and wind_drag_fraction
            // because the refit of plans\wind-refit-on-a-path.md fits the two halves apart and fits
            // a shape: a row that cannot say which shape ran cannot be used to fit it, and an
            // oblique row's bias cannot be attributed to one half without knowing what the other was
            // given. wind_gated_frames is the count SimulatedFlight already logs - the frames the
            // metre-high gate applied nothing on - because the fit wants to know how much of a flight
            // was below the metre, and a log line is not a column.
            //
            // wind_lean_fraction / wind_lean_deg / wind_lean_peak_deg_per_s are the wind's moment term
            // (WindLean.cs): what share of the game's wind-driven pitching moment the sim side walked
            // onto the disc's attitude, and how far its axis ended up rolled off the attitude its path
            // asked for, positive being toward hyzer for a right-hand backhand throw. A trail written
            // by Debug.AttitudeProbeFile samples the disc's own rigid body, so the same roll_deg
            // column shows this on a sim-side flight and the game's own turnover on a game-side
            // flight, and the two at the same wind are the comparison that says whether the term
            // matches. A row that cannot say what it walked cannot be scored against a trail.
            Add(sb, simRow && haveSim ? sim.WindStrength : "");
            Add(sb, simRow && haveSim ? sim.WindDragFraction : "");
            Add(sb, simRow && haveSim ? sim.WindPushFraction : "");
            Add(sb, simRow && haveSim ? sim.WindDragShapeKey : "");
            Add(sb, simRow && haveSim ? sim.WindLeanFraction : "");
            Add(sb, simRow && haveSim ? sim.WindLeanDeg : "");
            Add(sb, simRow && haveSim ? sim.WindLeanPeakDegPerSec : "");
            Add(sb, simRow && haveSim ? sim.WindBiasAlongMps : "");
            Add(sb, simRow && haveSim ? sim.WindBiasRightMps : "");
            Add(sb, simRow && haveSim ? sim.WindBiasUpMps : "");
            Add(sb, simRow && haveSim ? sim.WindSamples : "");
            Add(sb, simRow && haveSim ? sim.WindGatedFrames : "");
            Add(sb, _apexY);
            Add(sb, _apexY - _releaseY);
            Add(sb, _apexAboveGround);
            Add(sb, _apexTime);
            Add(sb, _releaseMs);
            Add(sb, _minSpeed == float.MaxValue ? double.NaN : _minSpeed);
            Add(sb, _samples);
            Add(sb, _touched ? _touchTime : double.NaN);
            Add(sb, _touched ? _touchPos.x : double.NaN);
            Add(sb, _touched ? _touchPos.y : double.NaN);
            Add(sb, _touched ? _touchPos.z : double.NaN);
            Add(sb, _touched ? carryTouch : double.NaN);
            Add(sb, _touched ? rightTouch : double.NaN);
            Add(sb, _touched ? _touchAboveRelease : double.NaN);
            Add(sb, _touched ? _touchMs : double.NaN);
            Add(sb, _touched ? _touchRpm : double.NaN);
            Add(sb, end.x); Add(sb, end.y); Add(sb, end.z);
            Add(sb, carryEnd);
            Add(sb, rightEnd);
            Add(sb, t.distance);
            Add(sb, roll);
            Add(sb, t.GetThrowDuration());
            Add(sb, basket);
            Add(sb, t.wasPenalized);
            Add(sb, collided);
            Add(sb, hitChains);
            Add(sb, t.chainOut);
            Add(sb, _foliageHits);
            Add(sb, layers);
            Add(sb, _hardStops);
            Add(sb, t.IsSpikeHyzerRelease());
            Add(sb, t.IsRollerRelease());
            Add(sb, haveSim ? sim.Samples : "");
            Add(sb, haveSim ? sim.EndSec : "");
            Add(sb, haveSim ? sim.CarryM : "");
            Add(sb, haveSim ? sim.RightM : "");
            Add(sb, haveSim ? sim.ApexAboveReleaseM : "");
            Add(sb, haveSim ? sim.EndBelowReleaseM : "");
            Add(sb, haveSim ? sim.HandbackSec : "");
            Add(sb, haveSim ? sim.HandbackWhy : "");
            Add(sb, haveSim ? sim.AeroStepsSkipped : "");
            Add(sb, clean);
            Add(sb, reason);
            Add(sb, DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));

            var file = Path_();
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            if (!File.Exists(file) || new FileInfo(file).Length == 0)
            {
                var head = new StringBuilder();
                for (int i = 0; i < Columns.Length; i++)
                {
                    if (i > 0) head.Append(',');
                    head.Append(Columns[i]);
                }
                File.AppendAllText(file, head + Environment.NewLine);
            }
            File.AppendAllText(file, sb + Environment.NewLine);

            TechDiscInputPlugin.Log.LogInfo(
                $"flight telemetry: row={_rowId} mode={_mode} seq={_seq} " +
                $"apex={_apexY - _releaseY:0.0} m above the release ({_apexAboveGround:0.0} m above the ground) at {_apexTime:0.00} s, " +
                $"min speed {_minSpeed:0.0} m/s over {_samples} samples; " +
                (_touched
                    ? $"first touch {_touchTime:0.00} s, {carryTouch:0.0} m along the aim, {Math.Abs(rightTouch):0.0} m {(rightTouch >= 0 ? "right" : "left")} of it, {_touchMs:0.0} m/s"
                    : "first touch not seen") +
                $"; final lie {carryEnd:0.0} m along, {Math.Abs(rightEnd):0.0} m {(rightEnd >= 0 ? "right" : "left")}, " +
                $"roll {roll:0.0} m, game distance {t.distance:0.0} m ({t.distance * 3.28084:0.0} ft) in {t.GetThrowDuration():0.0}s; " +
                $"wind: {(WindHarness.Calm ? (WindHarness.ForcedOffOnly ? "off, forcibly (calm)" : "off (calm)") : WindHarness.AnswerText.Length > 0 ? "named: " + WindHarness.AnswerText : "the hole's own")}, " +
                $"{WindHarness.Asked} samples taken by the flight, {WindHarness.Answered} answered calm, " +
                $"{WindHarness.Overridden} answered with the named wind; " +
                (DrivingRangeWorld.Active
                    ? $"ground: the driving range's flat field at y {DrivingRangeWorld.FieldY:0.00}, no hole terrain under it; "
                    : "ground: this hole's own terrain; ") +
                $"flags: hit[{(layers.Length == 0 ? "none" : layers)}] foliage={_foliageHits} chains={hitChains} " +
                $"penalized={t.wasPenalized} hard drops={_hardStops}; " +
                (clean ? "CLEAN" : "DISCARDED: " + reason) +
                $" -> {file}");
        }

        /// Where this throw is being made. A dataset read later has to say which course and
        /// which hole it is - the tee position alone does not tell a reader what the fairway was.
        private static void ReadPlace(FlightRecorder r)
        {
            try
            {
                var rm = RoundManager.currentRound;
                if (rm != null)
                {
                    r._course = rm.roundProperties != null ? (rm.roundProperties.courseName ?? "?") : "?";
                    r._hole = rm.CurrentHole != null ? rm.CurrentHole.holeNumber.ToString() : "?";
                }
                var cm = UnityEngine.Object.FindAnyObjectByType<CourseManager>();
                if (cm != null)
                {
                    if (string.IsNullOrEmpty(r._course) || r._course == "?")
                        r._course = cm.layoutToPlay != null ? cm.layoutToPlay.name : "?";
                    var pin = cm.GetCurrentPinVariant();
                    // `GetCurrentPinVariant` returns the variant by value, so there is nothing to
                    // compare with null here; the name is what the row wants.
                    r._pin = pin.ToString();
                }
            }
            catch (Exception e)
            {
                r._course = "unreadable (" + e.GetType().Name + ")";
            }
        }

        /// The layers that make a throw's flight not a flight of the launch state. Terrain and
        /// the ground are where the disc is meant to end up; everything else in this build's
        /// layer list is an obstacle the disc met on the way (DiscCollision names them).
        private static string BlockedLayers(string layers)
        {
            if (string.IsNullOrEmpty(layers)) return null;
            foreach (var part in layers.Split('|'))
            {
                var name = part.Split(':')[0];
                if (name == "Terrain" || name == "Ground" || name == "Water" || name == "Default") continue;
                if (name.StartsWith("foliage")) continue;   // counted separately
                return part;
            }
            return null;
        }

        private static string Tag() => SessionTag == null ? "" : (SessionTag.Value ?? "");

        private static void Add(StringBuilder sb, object v)
        {
            if (sb.Length > 0) sb.Append(',');
            var s = Text(v);
            // A field with a comma in it (a flight note, a layer list) is quoted, so the row
            // keeps one field per column.
            if (s.IndexOf(',') >= 0) sb.Append('"').Append(s.Replace("\"", "\"\"")).Append('"');
            else sb.Append(s);
        }

        private static string Text(object v)
        {
            if (v == null) return "";
            if (v is double d)
                return double.IsNaN(d) || double.IsInfinity(d) ? "" : d.ToString("0.000", CultureInfo.InvariantCulture);
            if (v is float f)
                return float.IsNaN(f) || float.IsInfinity(f) ? "" : f.ToString("0.000", CultureInfo.InvariantCulture);
            if (v is bool b) return b ? "1" : "0";
            return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        }
    }
}
