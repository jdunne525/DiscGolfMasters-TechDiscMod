// Option C in play: fly the disc along the path the TechDisc simulation computed.
//
// plans\game-physics-vs-techdisc.md's option C is the only option that makes the disc's
// behaviour change on the player. It works in two halves, and the split is the safety of it:
//
//   * this component asks POST /v2/flights for the armed throw's path, and plays that path
//     back onto the disc's rigidbody each Update - position, rotation, velocity;
//   * the game keeps everything it owns: the throw, the camera, the grounding test, the
//     lie, the scoring, the terrain. The disc is handed back the moment it touches the real
//     ground or the path runs out, gravity goes back on, and the game flies the rest.
//
// It is off by default, and the default is not a setting so much as the rule: with
// TechDisc.SimulatedFlight off, no flight request is sent and nothing in this file touches
// the disc. The whole of the option sits behind that one switch.
//
// What the option costs, in one paragraph because it is stated in the task and in the plan:
// the simulation has no wind. The request body is speed/spin/launch plus the measured release
// state plus the disc's four flight numbers plus maxVerticalDrop, and there is no wind field
// anywhere in it, so the path the servers return is a still-air path however much breeze the
// hole's CourseCondition has. Its ground is a flat plane maxVerticalDrop below the release, not
// the hole's terrain, which is why the handback is at the real ground rather than at the plane.
//
// TechDisc.SimulatedFlightWind is the answer to that, and it is an answer of one kind only. The
// path is a position, a velocity and an attitude history, not a state the wind can act on: the
// servers computed it in still air and nothing in the API takes a wind, so no wind flight can be
// asked for and a still-air path cannot be turned into a wind flight after the fact. What can be
// done is what the game's own aerodynamics do with a wind that needs no aerodynamics to compute:
// WindDrift mirrors `WindPushForce` (the downwind push above 1 m, which the shipped step applies
// to the rigid body as a force) and the drag the changed airspeed adds, and this component
// integrates those two into a velocity bias added to the path's velocity every frame. A headwind
// therefore shortens the flight, a crosswind drifts it downwind, a tailwind carries it, and the
// disc still flies the Tech Disc path for everything else. The lift half of the airspeed term is not
// applied and cannot be: the pose is written from the path each frame, so a lift delta pushed on top
// of a path that already balances gravity climbs the disc out of it (WindDrift's header does that
// arithmetic). The moment half of the same term is applied, as an attitude rather than as a torque:
// the wind's airspeed scales `PitchingMoment` as surely as it scales drag, and a spinning disc
// answers that torque by walking its axis, so `WindLean.cs` says the law and `Step` below puts the
// walk on the disc beside the path's own lean - on the moment's wind part only, so the turn and fade
// the path already flew are not counted twice. The option is off by default, and off asks for
// nothing and adds nothing.
// Two things that term holds which the shipped step does not, both of them because a driven disc is
// not a disc the game's aerodynamics are flying: it catches no wind below a metre off the ground,
// any term (`WindDrift.FeelsWind`), and its strength is half the shipped step's accelerations by
// default (`WindDrift.DefaultStrength`), because those accelerations belong to a response - the lift
// the same airspeed adds, the moment that turns the disc into the wind, the climb and the longer
// hang time that response brings - and a disc flying a recorded path gets none of it. The moment half
// is not covered by that halving: its law is measured against the game's own axis walk, so it is
// asked for by its own fraction and `TechDisc.WindStrength` only says whether there is wind at all.
//
// A third thing is the shape the drag half is read through (`TechDisc.WindDragShape`,
// `WindResponse.cs`): the shipped acceleration is one shape - a flat 1 - and the fitted curve over
// the along-line air is the other. The half-strength default is the play setting while the refit's
// gate is unmet, and `Fitted` at strength 1 is what that refit replaces it with if it lands; see
// plans\wind-refit-on-a-path.md and `analysis\flight-comparison\wind-refit\` for the measurement
// the curve has to answer to. The push half has its own knob (`TechDisc.WindPushFraction`) for the
// same reason it has its own fraction - a 5 m/s crosswind measured 11.7 m of drift on a path against
// the game's 13.1 m, so that half is not the one to turn down, and an oblique row cannot say which
// half its bias came from without a switch on each.
//
// The disc's rotation is the other half of flying a path, and it is the half that says whether the
// disc reads as a disc or as something wobbling. `DiscAttitude.cs` states it, and the rule in one
// sentence: the disc keeps the spin the throw gave it - bled at the game's own rate, written along
// its own axis and nothing else - and the path contributes its lean, which is read as a direction
// the disc's face points at and put on the disc by writing its pose. Two things used to wobble a
// disc that was flying its line exactly, both of them spelled out with their measured numbers in
// that file's header: the turn between two attitude samples is the disc's spin and comes back
// aliased, and a lean written into the same angular velocity as a spin makes the body turn about an
// axis off its own, which drags the disc's axis around a cone at the spin rate. The handback leaves
// a spinning disc, gravity on and the two dampings at the game's own airborne values, which is the
// state a normal throw's last frame leaves.
// The disc it flies is the one the game is throwing - its mold's four flight numbers are what
// the request asks for, with the throw record's own numbers as the fallback when no disc can be
// read - and its distance is the path's carry while the game scores the roll to the final lie.
// Asking for a path computed for the disc the Tech Disc was thrown with and playing it onto a
// different mold is a flight for a disc that is not there, which is why the flying disc's
// numbers are the ones sent.
//
// The frame mapping, the quaternion rule and the reason for both are written out in
// TechDiscFlight.cs, next to the code that does the arithmetic.
//
// The one thing this file cannot promise: the aerodynamics patch on
// DiscFlightBehaviour.FixedUpdate. On this IL2CPP build a patch on a MonoBehaviour's own
// FixedUpdate has been seen to load and never run (plans\techdisc-lefty-throws.md, side
// effect 2), so the flight line in the log says whether it fired. If it did not, the game's
// aerodynamics still push the disc while this component overwrites its pose every frame: the
// pose stays the simulation's, and what drifts is the velocity the game is handed at the
// handback. That is written in the log rather than assumed away.
//
// Who this component takes a disc from is FlightRule's call, not this file's: the path is flown
// for a disc thrown with a Tech Disc throw, and - with the override box off and no measurement
// run armed - not for a disc thrown with the in-game controls and not for a putt. Those fly the
// game's own aerodynamics untouched, exactly as they would with this option off. And the disc
// touching anything ends the path mid-flight: the game's engine flies the rest. See
// FlightEngine.cs for the keys that bend the rule, and NoteContact below for the handback.

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Injection;
using Dgm;
using UnityEngine;
using UnityEngine.Networking;

namespace TechDiscInput
{
    /// <summary>
    /// Requests the simulated flight for the armed throw and plays it back onto the thrown disc.
    /// Injected as a Unity component, and the only place in the mod that moves a disc.
    /// </summary>
    public class SimulatedFlight : MonoBehaviour
    {
        /// <summary>TechDisc.SimulatedFlight: the switch that named the simulated path before the
        /// radio selection existed. The plugin keeps it equal to the selection it settled on, and
        /// FlightEngine.SimulatedFlightOption is this same entry, read as the fallback that decides
        /// the engine when TechDisc.FlightEngine names nothing. Whether a throw flies a path is
        /// answered by PathSelected below, not by this value.</summary>
        internal static BepInEx.Configuration.ConfigEntry<bool> FlightOption;

        /// <summary>How far below the release the simulator's flat ground plane is asked for, in
        /// metres. The plane is not the hole's ground - the disc is handed back at the real
        /// ground - so it only has to be generous enough that the path does not stop in the air.
        /// The hole's own drop from tee to basket is added to it.</summary>
        internal static BepInEx.Configuration.ConfigEntry<float> FlightDropOption;

        /// <summary>How long a Tech Disc throw may wait for its flight path before the game is
        /// told to release anyway. Only read while the option is on: with it off, a throw
        /// releases as fast as it does today.</summary>
        internal static BepInEx.Configuration.ConfigEntry<float> FlightWaitOption;

        /// <summary>TechDisc.SimulatedFlightWind. Off by default: the path is flown as it came
        /// back from the servers, which is a still-air path. On, the wind moves the disc. The
        /// plugin keeps this in step with the selection - only the with-wind option asks for a
        /// wind, and the force-disable box leaves it off whatever the selection was - so a config
        /// file ends up saying one thing rather than two.</summary>
        internal static BepInEx.Configuration.ConfigEntry<bool> WindOption;

        /// <summary>TechDisc.WindStrength: how much of the game's own wind terms are applied,
        /// 0 to 2. 1 is the shipped step's own accelerations; the default is
        /// WindDrift.DefaultStrength, half of them, because a disc the game's aerodynamics are not
        /// flying has none of the response those accelerations belong to.</summary>
        internal static BepInEx.Configuration.ConfigEntry<float> WindStrengthOption;

        /// <summary>TechDisc.WindDragFraction: how much of the drag delta is applied, on its own,
        /// 0 to 1. It is separate because the two terms do not transfer equally - the push half
        /// drifts a path about where the game drifts a disc, and the drag half takes off far more
        /// carry than the game's disc loses. analysis\flight-comparison\wind-minoka\README.md
        /// measures both at Minoka Springs.</summary>
        internal static BepInEx.Configuration.ConfigEntry<float> WindDragFractionOption;

        /// <summary>TechDisc.WindPushFraction: how much of the downwind push is applied, on its own,
        /// 0 to 1, default 1 - the shipped step's whole push, which is the half that measured right
        /// (a 5 m/s crosswind drifted the path's disc 11.7 m against the game's 13.1 m, carry
        /// untouched on both sides). It exists so an oblique row can say which half its bias came
        /// from: without a knob on the push, a diagonal wind's disagreement has no owner.</summary>
        internal static BepInEx.Configuration.ConfigEntry<float> WindPushFractionOption;

        /// <summary>TechDisc.WindDragShape: which drag the along-line wind is read through, as the
        /// word <see cref="WindResponse.Key"/> writes - Shipped (a flat 1, the reference
        /// acceleration and the default while WindResponse.GateMet is false) or Fitted
        /// (WindResponse's curve over the along-line air). WindDragFraction multiplies whichever
        /// shape is chosen, so the two keys are the curve and its scale rather than two numbers doing
        /// the same job.</summary>
        internal static BepInEx.Configuration.ConfigEntry<string> WindDragShapeOption;

        /// <summary>TechDisc.WindLeanFraction: how much of the game's wind-driven pitching moment is
        /// walked onto the disc's attitude, 0 to 1, default 1 - the law whole. The wind's airspeed
        /// scales the shipped `PitchingMoment` as surely as it scales drag, and a spinning disc
        /// answers that torque by walking its axis: a headwind raises the airspeed and walks the axis
        /// harder the way the disc's angle of attack is already walking it - toward hyzer while it
        /// flies nose-up, the other way while it flies nose-down - and a tailwind lowers the airspeed
        /// and takes the walk the other way. This is that part of the game's wind handling, read on
        /// the moment's *wind part* only (`WindLean.cs`), so the turnover the Tech Disc path already
        /// flew is not doubled. It is a separate knob because it is a separate term: the two halves of
        /// `WindDrift` move the disc's velocity and this moves its attitude, and a run that wants the
        /// velocity terms without the attitude change - or the attitude change without the carry -
        /// asks for one of them.</summary>
        internal static BepInEx.Configuration.ConfigEntry<float> WindLeanFractionOption;

        /// The most the wind may take the disc's velocity away from the path's own, in m/s. The
        /// bias is flown, so a disc 30 m/s off its path is no longer flying it.
        private const double MaxWindBiasMps = 15.0;

        /// The component on its GameObject, or null when the option could not be created (the
        /// request needs Unity's web stack, which the plugin only has inside the game).</summary>
        private static SimulatedFlight _current;

        /// <summary>Whether the selection is one of the two options that fly a path. Asked of
        /// the selection rather than of TechDisc.SimulatedFlight, the switch a build before the
        /// selection wrote: a radio moved mid-session answers the next throw, where a switch
        /// settled at startup would go stale under it and leave a disc the rule says flies a
        /// path being flown by the game instead. Where the selection names nothing, the switch
        /// does decide, and FlightEngine's own answer covers that.
        /// </summary>
        internal static bool PathSelected() =>
            FlightEngine.Selected() == FlightEngineKind.SimulatedPath;

        /// <summary>The option, as the game sees it: on when the selection flies a path and the
        /// component exists to use it.</summary>
        internal static bool OptionOn => PathSelected() && _current != null;

        /// <summary>Whether the wind moves a driven disc: the path option on, the component there
        /// to apply it, and the selection asking for a wind with the force-disable box off - which
        /// is FlightEngine's answer, so a radio moved mid-session changes the air on the next
        /// throw rather than at the next restart. Off is the whole of normal play.</summary>
        internal static bool WindOn => OptionOn && FlightEngine.WindOnDisc();

        /// The strength in force, clamped to what the option's own range says. An unreadable entry
        /// answers the default rather than the shipped step's whole acceleration.
        internal static double WindStrength()
        {
            float v = WindStrengthOption == null ? (float)WindDrift.DefaultStrength : WindStrengthOption.Value;
            if (float.IsNaN(v) || v < 0f) return 0.0;
            return v > WindDrift.MaxStrength ? WindDrift.MaxStrength : v;
        }

        /// How much of the drag delta is applied. Clamped to 0..1: it is a fraction of a term the
        /// game applies whole, not a scale meant to exceed it. It multiplies whichever shape
        /// `WindDragShape()` chose, 1 being the shape itself.
        internal static double WindDragFraction()
        {
            float v = WindDragFractionOption == null ? 1f : WindDragFractionOption.Value;
            if (float.IsNaN(v) || v < 0f) return 0.0;
            return v > 1f ? 1.0 : v;
        }

        /// How much of the downwind push is applied. Clamped to 0..1 for the same reason the drag
        /// half is: it is a fraction of the shipped step's own force. A value that is below zero
        /// answers 0, which turns the push off; a value that is not a number at all answers 1, the
        /// value the crosswind rows measured against the game, because a half that cannot be read
        /// should fly the half that was measured rather than vanish.
        internal static double WindPushFraction()
        {
            float v = WindPushFractionOption == null ? 1f : WindPushFractionOption.Value;
            if (float.IsNaN(v)) return 1.0;
            if (v < 0f) return 0.0;
            return v > 1f ? 1.0 : v;
        }

        /// Which drag shape the along-line wind is read through. A key that names nothing - empty,
        /// a typo, a number - answers the default shape rather than guessing, and the startup line
        /// and the row say the shape that ran, because a row that cannot say which shape flew cannot
        /// be used to fit one.
        internal static WindDragShape WindDragShapeValue()
        {
            string v = WindDragShapeOption == null ? null : WindDragShapeOption.Value;
            return WindResponse.TryParse(v, out var shape) ? shape : WindResponse.DefaultShape;
        }

        /// How much of the wind's moment law is walked onto the disc's attitude. Clamped to 0..1 for
        /// the same reason the two fractions are: it is a share of a term the game applies whole, and
        /// above 1 the walk would be a turnover the game's disc does not have. An unreadable entry
        /// answers the default, which is the law whole.
        internal static double WindLeanFraction()
        {
            float v = WindLeanFractionOption == null ? (float)WindLean.DefaultFraction : WindLeanFractionOption.Value;
            if (float.IsNaN(v)) return WindLean.DefaultFraction;
            if (v < 0f) return 0.0;
            return v > WindLean.MaxFraction ? WindLean.MaxFraction : v;
        }

        private PlayerBehaviour _player;

        // The request in flight (or already answered).
        private UnityWebRequest _req;
        private UnityWebRequestAsyncOperation _op;
        private string _reqThrowId;

        // The path that came back for the armed throw, and the throw it belongs to. A path is
        // for one throw only: it is replaced when a new throw is armed, and the one a disc is
        // flying is held apart from it so a throw arriving mid-flight cannot empty the disc.
        private FlightPath _path;
        private string _pathThrowId;
        private string _whyNoPath;
        private FlightPath _flying;
        private string _flyThrowId;

        // The disc being driven, and the pose the game gave it at the release.
        private DiscBehaviour _disc;
        private Throw _throw;
        private Rigidbody _rb;
        private FlightAxes _axes;

        // The disc the request was built from, and why this throw's disc was or was not taken
        // over by the path. `_askedNumbers` is what the path on hand was computed for; the check
        // at the release compares it with the mold about to fly.
        private Dictionary<string, object> _askedNumbers;
        private string _askedDisc = "";
        /// The rule's sentence when it refused this throw's disc, null when it let it fly.
        private string _ruleRefused;

        // What the wind is applied to: the disc's own area and mass, the curve asset its drag is
        // read from, and the velocity the wind has taken away from the path so far. These are the
        // numbers the shipped step would have used had its aerodynamics been running.
        private DiscFlightCurves _curves;
        private double _areaM2;
        private double _massKg;
        private D3 _windBias;
        private int _windSamples;
        private double _windSampleMax;
        /// Frames the wind was sampled on but not applied, because the disc was under a metre off
        /// the ground. Said in the handback line, because a flight that took ten wind samples and
        /// moved nothing is otherwise read as the term not running.
        private int _windGatedFrames;
        private string _windSaid = "";
        /// <summary>The disc's diameter, which the wind's moment is read against: the shipped
        /// `PitchingMoment` is `0.59 * airspeed^2 * area * diameter * GetCm(aoa)`.</summary>
        private double _diameterM;
        /// <summary>`(jz - jxy) * mass` for the disc being flown - the denominator the measured
        /// axis-walk law divides by (`WindLean.PrecessionInertiaKgM2`). 0 when the mold answers no
        /// such difference, which turns the attitude term off rather than guessing a rate.</summary>
        private double _precessKgM2;
        /// <summary>The wind's turnover so far, in degrees about the line of flight, positive being
        /// the walk toward hyzer for a right-hand backhand throw. Held inside
        /// <see cref="WindLean.MaxLeanDeg"/>; it is put on the disc as a rotation of the path's lean,
        /// and it is what the game inherits at the handback.</summary>
        private double _windLeanDeg;
        private double _windLeanPeakDegPerSec;
        private int _windLeanFrames;

        // The disc's rotation. `_releaseSpinRad` is the spin about the disc's own axis the game put
        // on the body when it threw it, `_spinRad` the same spin bled at the game's own rate to
        // where the flight has got to, and `_lastAngVel` the angular velocity the flight reports -
        // that spin along the disc's axis plus the lean the path was flying - which is the state the
        // game inherits the frame this component lets the disc go. The body itself is given the spin
        // alone while it flies, because a lean written into the same vector is turned about that
        // vector and drags the disc's axis with it; see `Step`.
        private double _releaseSpinRad;
        private double _spinRad;
        private D3 _lastAngVel;
        /// Frames the disc's rotation was driven on. Zero means this component never touched the
        /// disc's rotation, so the handback leaves whatever the game's release left.
        private int _spinFrames;
        /// <summary>The axis a pose turns: the same vector the game gave the disc at its release,
        /// read out of the release pose. The lean is measured as a change from the path's own release
        /// normal and put on the disc as a turn of this axis.</summary>
        private D3 _releaseUp;
        /// <summary>The direction the path's disc faces at the path's own release, in the game's
        /// world, and the axis the disc's lean has been turned to so far. `_normalSet` is false for a
        /// path that carries no quaternions, which is the case where the disc keeps the attitude the
        /// game gave it.</summary>
        private D3 _normal0;
        private D3 _poseUp;
        /// <summary>The axis the disc actually sits on this frame: the path's lean (`_poseUp`) rolled
        /// by the wind's turnover about the line of flight. With the wind lean off, or a path that
        /// never sampled a wind, this is `_poseUp` and nothing about a driven disc's rotation changes.
        /// It is what the pose is tipped to, what the spin is written along, what the wind sample is
        /// measured against and what the game inherits at the handback - the disc's axis, in one
        /// number, from whichever of the two engines moved it.</summary>
        private D3 _axisUp;
        private bool _normalSet;
        /// <summary>How far the game's release pose and the path's release attitude disagreed, in
        /// degrees, and how far the disc's axis sat off the direction the path asked for while it
        /// flew. The first is said at the release and the second at the handback, because together
        /// they are the whole of a driven disc's attitude error: what the two engines disagreed about
        /// at the throw, plus anything this component let the disc drift.</summary>
        private double _releaseTiltDeg;
        private double _normalLagDeg;
        private double _normalLagSum;
        private int _normalLagFrames;
        /// <summary>The fastest one frame ever moved the disc's axis, and how far the body ever
        /// sat off the axis the pose asked for. Both are the wobble measured directly: an axis swept
        /// around a cone moves far in a frame and leaves the body behind it, and a disc flown on its
        /// own axis does neither. The body's own number is taken only while the disc is still
        /// flying - the step a disc touches something is turned by the contact solver, and that
        /// turn is the handback, not the flight. Said in the handback line.</summary>
        private double _axisStepDeg;
        private double _bodyTrackDeg;
        private double _bodyTrackSum;
        private int _bodyTrackFrames;
        private Vector3 _release;
        private Quaternion _releaseRot;
        private double _clock;
        private bool _driving;
        private bool _said;

        // Did the aerodynamics patch actually run? Measured, not assumed.
        private int _aeroStepsSkipped;

        // A Tech Disc throw whose disc has not been released yet because its path is still
        // arriving. The game's release is not refused, only held, and it is let go the moment the
        // path is on hand, the request answers, or the wait runs out.
        private string _waitThrowId;
        private double _waitUntil;

        public SimulatedFlight(IntPtr ptr) : base(ptr) { _current = this; }

        internal static void Create()
        {
            ClassInjector.RegisterTypeInIl2Cpp<SimulatedFlight>();
            var go = new GameObject("TechDiscSimulatedFlight");
            GameObject.DontDestroyOnLoad(go);
            go.AddComponent<SimulatedFlight>();
        }

        /// <summary>Said once, on the first frame: whether this option is on, and what it costs.
        /// An Update, not a Start: this component's own Update is what drives the disc, and it is
        /// the message proven to run for an injected type on this build.</summary>
        private void SayOnce()
        {
            _said = true;
            TechDiscInputPlugin.Log.LogInfo("simulated flight (" + FlightRule.OptionKey + "), as " +
                                 FlightRule.Key(FlightEngine.SelectedOption()) + ": " +
                                 (PathSelected()
                                     ? "ON - a disc thrown with a Tech Disc throw flies on the path the TechDisc simulation computed, " +
                                       (WindOn
                                          ? "with the game's own wind terms put on it, which " +
                                            FlightRule.Key(FlightEngineOption.TechDiscWithWind) +
                                            " asks for and no other option does, "
                                          : "a still-air path (the flight request carries no wind), ") +
                                       "handed back to the game at the " +
                                       "real ground or when the path runs out, spinning about its own axis as the throw released it " +
                                       "(DiscAttitude.cs: the disc's spin comes from the throw, not from the path's quaternion " +
                                       "samples, because those samples alias against the spin they carry and writing that as the " +
                                       "body's angular velocity tumbles the disc and leaves it with no angular momentum for the " +
                                       "game's aerodynamics to hold up). A disc thrown with the in-game controls and every putt " +
                                       "fly the game's own physics engine unmodified, and so does a disc from the moment it touches " +
                                       "anything; TechDisc.AlwaysUseSelectedEngine flies the selected engine however the disc was thrown"
                                     : "off - the selection " + FlightRule.Key(FlightEngine.SelectedOption()) +
                                       " flies no simulated path, so the game's own physics engine flies every " +
                                       "disc and no flight request is sent"));
            TechDiscInputPlugin.Log.LogInfo("PATH WIND: " + WindStartupText());
        }

        /// <summary>What the wind switch does, said once at startup, because a flight that lands
        /// 10 m short of the same throw's other run is read as the API changing unless the record
        /// says the wind term was armed.</summary>
        internal static string WindStartupText()
        {
            if (!PathSelected())
                return "OFF, and nothing to apply it to - the selection " + FlightRule.Key(FlightEngine.SelectedOption()) +
                       " flies no simulated path, so the " +
                       "game's own aerodynamics fly every disc and the hole's own wind is in that flight";
            if (FlightEngine.ForceDisableWind())
                return "OFF, FORCIBLY - TechDisc.ForceDisableWind overrides the selection about the wind, so " +
                       "a disc flying " + FlightRule.Key(FlightEngine.SelectedOption()) + " flies the " +
                       "still-air path the servers returned, exactly as it came back, whatever the hole's " +
                       "CourseCondition says and whatever the selection asked for";
            if (!FlightEngine.WindOnDisc())
                return "OFF - a disc flying a simulated path flies the still-air path the servers " +
                       "returned, exactly as it came back, whatever the hole's CourseCondition says " +
                       "(the selection " + FlightRule.Key(FlightEngine.SelectedOption()) + " asks for no wind, " +
                       "which is what every option but the with-wind one leaves)";
            return $"ON at strength {WindStrength():0.##} - the wind the game would hand its aerodynamics " +
                   "(WeatherManager.GetWindAtPos at the disc, so Debug.NoWind and Debug.WindOverride " +
                   "are both in it) is applied as the shipped step's own WindPushForce and as the drag " +
                   "its airspeed term adds, integrated into the disc's velocity beside the path, and only " +
                   $"while the disc is above {WindDrift.PushHeightM:0.#} m off the ground - below that it catches no " +
                   "wind at all, both terms, where the shipped step gates only its push (WindDrift.FeelsWind). " +
                   "The lift half of the airspeed term is not applied - a lift delta would climb the disc " +
                   "out of its own path - while its moment half is applied as an attitude rather than as a " +
                   "torque, because a torque has nothing to turn when the pose is written every frame but " +
                   "the axis that pose holds can still be walked (TechDisc.SimulatedFlightWind, " +
                   $"TechDisc.WindStrength, {WindDrift.DefaultStrength:0.##} by default - the shipped step's whole " +
                   "acceleration on a disc that has none of the game's response to a wind took three times " +
                   "the carry a headwind cost the game's own disc, which is why the default is half of it), " +
                   $"with the drag half at {WindDragFraction():0.##} of itself " +
                   "(TechDisc.WindDragFraction - the two halves are separate switches because the push " +
                   "half drifts a path about where the game drifts a disc and the drag half does not; " +
                   "analysis\\flight-comparison\\wind-minoka\\README.md measures that), " +
                   $"the push half at {WindPushFraction():0.##} of itself " +
                   "(TechDisc.WindPushFraction - the push is the half that matched the game, so it is " +
                   "asked for whole unless a run says otherwise), and read through " +
                   WindResponse.Text(WindDragShapeValue()) + " (TechDisc." + WindResponse.ConfigKey + ": " +
                   WindResponse.AnchorLine() + ")" +
                   "; and the wind's moment half: " + WindLean.Text(WindLeanFraction()) +
                   " (TechDisc." + WindLean.ConfigKey + ", " + WindLean.ScaleLine(24.6) + ")";
        }

        /// <summary>Ask the API for this throw's flight. Called when a throw is armed, which is
        /// the first moment its numbers are all known, and again for nothing when the option is
        /// off: with the option off this returns before it touches the network.</summary>
        internal static void RequestFlight(ThrowRecord t, string throwId)
        {
            var c = _current;
            if (c == null || !OptionOn) return;

            // A new throw replaces the path on hand: it belongs to the throw it was asked for.
            // A disc already flying keeps the path it is playing.
            c._path = null;
            c._pathThrowId = null;
            c._whyNoPath = null;
            c._askedNumbers = null;
            c._askedDisc = "";

            if (string.IsNullOrEmpty(throwId) || t == null)
            {
                c._whyNoPath = "no throw to ask for";
                return;
            }

            var drop = c.DropMetres();
            // Which disc this path is asked for. A measurement row names its own disc in its
            // `flightNumbers` column - that disc is the condition being measured - and every
            // other throw is flown on the disc the game is about to throw, because that is the
            // disc the path gets played back onto.
            Dictionary<string, object> flying = null;
            string flyingLabel = null;
            bool rowNamedItsDisc = throwId != null && throwId.StartsWith("script-",
                                                                            StringComparison.OrdinalIgnoreCase);
            if (!rowNamedItsDisc) flying = c.GameDiscNumbers(out flyingLabel);
            var body = FlightRequest.Build(t, drop, flying, out var whyNot, out var usedNumbers);
            if (body == null)
            {
                c._whyNoPath = whyNot;
                TechDiscInputPlugin.Log.LogInfo($"simulated flight: no request for throw {throwId}: {whyNot}");
                return;
            }

            var token = TechDiscLink.TokenValue;
            if (string.IsNullOrEmpty(token))
            {
                c._whyNoPath = "no play token";
                TechDiscInputPlugin.Log.LogInfo("simulated flight: no request: TechDisc.TokenFile is not readable");
                return;
            }

            c.CancelRequest();
            c._reqThrowId = throwId;
            try
            {
                var url = TechDiscLink.BaseUrlSafe() + "/v2/flights";
                var req = new UnityWebRequest(url, "POST");
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + token);
                var timeout = TechDiscLink.RequestTimeoutSec == null ? 12 : Math.Max(2, (int)Math.Round(TechDiscLink.RequestTimeoutSec.Value));
                req.timeout = timeout;
                c._req = req;
                c._op = req.SendWebRequest();
                c._askedNumbers = usedNumbers;
                c._askedDisc = usedNumbers == flying
                    ? (flyingLabel ?? "the disc the game throws")
                    : "the disc the throw was made with" +
                      (flyingLabel == null ? "" : " (" + flyingLabel + ")");
                var discNote = $"disc {FlightRequest.DiscNumbers(usedNumbers)} from {c._askedDisc}" +
                    (usedNumbers == flying && t.FlightNumbers != null && !FlightRule.Matches(usedNumbers, t.FlightNumbers)
                        ? $"; the throw itself was made with a disc of {FlightRequest.DiscNumbers(t)}"
                        : "");
                TechDiscInputPlugin.Log.LogInfo($"simulated flight: asking for throw {throwId} " +
                                     $"({Fmt(t.SpeedMph, "0.0")} mph, spin {Fmt(t.SpinRpm, "0")}, launch {Fmt(t.LaunchDeg, "0.#")}, " +
                                     $"{discNote}, drop {drop:0.#} m)");
            }
            catch (Exception e)
            {
                c._whyNoPath = "the request could not be sent";
                c.CancelRequest();
                TechDiscInputPlugin.Log.LogError($"simulated flight: POST /flights failed to start: {e.GetType().Name}: {e.Message}");
            }
        }

        /// <summary>Take the disc over, if a path is ready for the throw the game is throwing.
        /// Called from the throw postfix, after the game has set the disc's pose and handed it to
        /// its own physics: whatever the game did at the release is the starting pose, and the
        /// simulation only ever changes it from there.</summary>
        internal static void AttachTo(DiscBehaviour disc, Throw t)
        {
            var c = _current;
            if (c == null || !OptionOn || disc == null || t == null) return;

            // Whether this disc is one the option may take over at all. FlightRule is the single
            // answer both engines get, so a throw cannot fly a path and a tuning at once, and a
            // disc thrown with the mouse or thrown as a putt flies the game's own aerodynamics
            // exactly as it would with the option off.
            var decision = FlightEngine.DecideForThrow(t.isPutt);
            c._ruleRefused = decision.Engine == FlightEngineKind.SimulatedPath ? null : decision.Why;
            if (decision.Engine != FlightEngineKind.SimulatedPath)
            {
                TechDiscInputPlugin.Log.LogInfo($"game physics: this disc flies on the game's own physics " +
                                     $"engine ({decision.Why})");
                return;
            }

            if (c._path == null)
            {
                // The rule can name a path for a swing the person made with the mouse - the
                // override box or a measurement run says so - but a path is only ever asked for a
                // throw that arrived from the Tech Disc, for a throw Controls.ReplayKey restated, or
                // for a harness row that armed itself. With no throw to simulate there is nothing to
                // fly, and the game's own engine does, which is said here rather than left as "the
                // request has not answered". FlightRule's own branch now answers most of those discs
                // before this point; what is left here is a throw that did ask and has no answer yet.
                var nothingToSimulate = TechDiscLink.ArmedThrowId == null && !FlightEngine.ThrownByTechDisc();
                TechDiscInputPlugin.Log.LogInfo($"game physics: this throw flies on the game's own physics" +
                                     $" (no simulated path: {c._whyNoPath ?? (nothingToSimulate
                                         ? "this swing is not a Tech Disc throw, and a path is asked for a throw that " +
                                           "arrives from your Tech Disc, one " + FlightRule.ReplayKeyKey + " repeats, or " +
                                           "a harness row - a swing of your own has no flight for the servers to " +
                                           "compute, so " + FlightRule.AlwaysKey + " cannot put a path on it either"
                                         : "the request has not answered yet")})");
                return;
            }

            if (c._pathThrowId != TechDiscLink.ArmedThrowId)
            {
                TechDiscInputPlugin.Log.LogInfo($"game physics: the path on hand belongs to throw {c._pathThrowId}, " +
                                     $"this throw is {TechDiscLink.ArmedThrowId}; the game's own physics flies it");
                return;
            }

            // The path is a flight computed for one disc. It is flown only when that disc is the
            // disc leaving: playing a Bolt's path onto an Explorer is a flight for a disc that is
            // not in the scene, and the game's own engine is the honest answer to a disc the path
            // was not computed for. A measurement run is the exception it always has been: a row
            // names a disc of its own on purpose, and it is the release state, not the mold, that
            // such a row is comparing.
            var flyingMold = t.disc == null ? null : t.disc.Mold;
            if (flyingMold != null && c._askedNumbers != null && !FlightEngine.DebugMode(out _))
            {
                var moldOk = FlightRule.TryMoldNumbers(flyingMold.speed, flyingMold.glide, flyingMold.turn,
                                                       flyingMold.mass, out _, out var moldWhy);
                if (!moldOk)
                {
                    // Nothing is known about this disc in the endpoint's terms - a mold outside its
                    // weight range, say - so there is no disagreement to refuse. The path on hand is
                    // flown on the numbers it was asked for, and the line says the disc behind those
                    // numbers is not this one.
                    TechDiscInputPlugin.Log.LogInfo($"simulated flight: this disc is " +
                                         $"{flyingMold.moldName} {flyingMold.speed}/{flyingMold.glide}/{flyingMold.turn} " +
                                         $"at {flyingMold.mass * 1000.0:0} g, which the simulator does not fly " +
                                         $"({moldWhy}), so the path is flown on the numbers it was asked for " +
                                         $"({FlightRule.NumbersAsText(c._askedNumbers)}, {c._askedDisc})");
                }
                else if (!FlightRule.NumbersMatch(c._askedNumbers, flyingMold.speed, flyingMold.glide,
                                                  flyingMold.turn, flyingMold.mass))
                {
                    TechDiscInputPlugin.Log.LogInfo($"game physics: the path on hand was computed for a disc of " +
                                         $"{FlightRule.NumbersAsText(c._askedNumbers)} ({c._askedDisc}) and this disc is " +
                                         $"{flyingMold.moldName} {flyingMold.speed}/{flyingMold.glide}/{flyingMold.turn} " +
                                         $"at {flyingMold.mass * 1000.0:0} g, so the game's own physics engine flies it");
                    c._ruleRefused = "the path on hand was computed for a different disc than the one thrown";
                    return;
                }
            }

            c._disc = disc;
            c._throw = t;
            c._rb = disc.GetRigidbody();
            if (c._rb == null)
            {
                c._whyNoPath = "the disc has no rigidbody";
                TechDiscInputPlugin.Log.LogInfo("game physics: no rigidbody on the disc; the game's own physics flies it");
                return;
            }

            c._axes = new FlightAxes(t.direction.x, t.direction.y, t.direction.z);
            c._release = c._rb.position;
            c._releaseRot = disc.transform.rotation;
            c._clock = 0;
            c._driving = true;
            c._aeroStepsSkipped = 0;

            // What the wind terms are applied to. The shipped step computes its area from the
            // mold's diameter and its forces divide by the rigid body's mass, and its drag
            // coefficient comes from the curve asset the throw carried - the same three the game
            // would have used had its aerodynamics been running for this disc.
            c._curves = t.flightCurves;
            var mold = t.disc == null ? null : t.disc.Mold;
            c._areaM2 = mold == null ? 0.0 : WindDrift.DiscArea(mold.diameter);
            c._diameterM = mold == null ? 0.0 : mold.diameter;
            c._massKg = c._rb.mass;
            // The mold's own two inertia constants, which are what `SetInertiaTensor` wrote onto the
            // rigid body this disc is flying on. The measured axis-walk law divides by their
            // difference times the mass, so a disc's turnover under a wind is read on the disc's own
            // inertia rather than on a typical one; a mold that answers no difference answers 0 and
            // the term stays off for it.
            c._precessKgM2 = mold == null ? 0.0
                : WindLean.PrecessionInertiaKgM2(c._rb.mass, mold.jxy, mold.jz);
            c._windBias = new D3(0, 0, 0);
            c._windSamples = 0;
            c._windSampleMax = 0;
            c._windGatedFrames = 0;
            c._windLeanDeg = 0;
            c._windLeanPeakDegPerSec = 0;
            c._windLeanFrames = 0;
            c._windSaid = "";

            // The disc's spin, taken from the body the game just threw. `DiscBehaviour.Throw` calls
            // `DiscFlightBehaviour.Throw`, which calls `AccelerateDisc`, which adds
            // `transform.up * launchRPM * 0.10472 * (lefty ? -1 : 1) * (forehand ? -1 : 1)` as a
            // VelocityChange torque - so by the time this postfix runs, the spin a disc flies with is
            // already on the body, and reading it off the body is reading the game's own answer. The
            // throw's launchRPM is the fallback for a body that answers no spin, which is the same
            // number the game would have written.
            var upAtRelease = disc.transform.up;
            double spinFromBody = DiscAttitude.SpinAlongAxis(
                new D3(c._rb.angularVelocity.x, c._rb.angularVelocity.y, c._rb.angularVelocity.z),
                new D3(upAtRelease.x, upAtRelease.y, upAtRelease.z));
            double spinFromThrow = t.launchRPM > 0f
                ? DiscAttitude.ReleaseSpinRadPerSec(t.launchRPM, t.lefty, t.forehand)
                : 0.0;
            c._releaseSpinRad = Math.Abs(spinFromBody) >= 1.0 ? spinFromBody : spinFromThrow;
            c._spinRad = c._releaseSpinRad;
            c._lastAngVel = new D3(0, 0, 0);
            c._spinFrames = 0;

            // The path leaves the shelf here: it belongs to this disc and to no later one.
            c._flying = c._path;
            c._flyThrowId = c._pathThrowId;
            c._path = null;
            c._pathThrowId = null;

            // The path's own numbers, kept for the telemetry row: what the simulation says the
            // throw is, next to what the disc actually did with it.
            c._last = Measure(c._flying);
            c._last.HandbackSec = 0;
            c._last.HandbackWhy = "still flying";
            c._last.AeroStepsSkipped = 0;
            c._last.WindBiasAlongMps = 0;
            c._last.WindBiasRightMps = 0;
            c._last.WindBiasUpMps = 0;
            c._last.WindSamples = 0;
            c._last.WindStrength = WindOn ? WindStrength() : 0.0;
            c._last.WindDragFraction = WindOn ? WindDragFraction() : 0.0;
            c._last.WindPushFraction = WindOn ? WindPushFraction() : 0.0;
            c._last.WindDragShapeKey = WindOn ? WindResponse.Key(WindDragShapeValue()) : "";
            c._last.WindGatedFrames = 0;
            c._last.WindLeanFraction = WindOn ? WindLeanFraction() : 0.0;
            c._last.WindLeanDeg = 0;
            c._last.WindLeanPeakDegPerSec = 0;
            c._last.WindNote = "";
            c._haveLast = true;

            // The two directions the lean is measured between: the direction the game pointed the
            // disc as it left, and the direction the simulator's own disc faced at its release.
            // Every frame after this asks for the change between the path's release normal and its
            // normal now - the spin-free half of its attitude, which is all a disc's lean is - and
            // turns the game's release axis by that much. Measured as a change rather than flown as
            // an absolute attitude for two reasons: nobody has published how the simulator's local
            // disc axes line up with the game's, and a difference between the two engines' release
            // attitudes read as a disc snapping onto its side in the first frame when flown
            // absolutely. The disagreement is logged, because it is the one attitude error this
            // leaves in.
            var releaseUp = c._releaseRot * UnityEngine.Vector3.up;
            c._releaseUp = new D3(releaseUp.x, releaseUp.y, releaseUp.z).Normalized();
            c._poseUp = c._releaseUp;
            c._axisUp = c._releaseUp;
            c._normalSet = c._flying.SampleNormalAt(0.0, out var n0x, out var n0y, out var n0z);
            if (c._normalSet)
            {
                c._axes.Map(n0x, n0y, n0z, out var gx, out var gy, out var gz);
                c._normal0 = new D3(gx, gy, gz).Normalized();
                c._releaseTiltDeg = DiscAttitude.AngleDeg(c._releaseUp, c._normal0);
            }
            else
            {
                c._normal0 = c._releaseUp;
                c._releaseTiltDeg = 0.0;
            }
            c._normalLagDeg = 0;
            c._normalLagSum = 0;
            c._normalLagFrames = 0;
            c._axisStepDeg = 0;
            c._bodyTrackDeg = 0;
            c._bodyTrackSum = 0;
            c._bodyTrackFrames = 0;

            // The only physics state this option changes: gravity, the two dampings, and the body's
            // ceiling for angular velocity. With the path driving the disc the game's gravity would
            // pull it off the path, and the dampings are what the aerodynamics step zeroes every
            // physics step - and that step is the one the patch turns off, so they are zeroed here
            // instead, or the disc would slow away from the path. The ceiling is the game's own
            // number from `DiscFlightBehaviour.Start` (99999), re-stated rather than invented: a
            // Rigidbody clamps what it integrates at its own maxAngularVelocity, and Unity's default
            // of 7 rad/s would silently swallow the 113 rad/s a drive spins at, which is the whole
            // of a disc's gyroscopic stability. The handback puts gravity back and says the dampings
            // again; the ceiling stays where the game put it.
            c._rb.useGravity = false;
            c._rb.linearDamping = 0f;
            c._rb.angularDamping = 0f;
            c._rb.maxAngularVelocity = DiscAttitude.BodyMaxAngularVelocity;

            TechDiscInputPlugin.Log.LogInfo($"simulated flight: throw {c._flyThrowId ?? "?"} drives the disc " +
                                 $"({c._flying.Summary()}; hyzer {c._throw.initialHyzerAngle:0.#} deg at the release; " +
                                 $"spin carried {DiscAttitude.SpinText(c._releaseSpinRad)} about the disc's own axis, " +
                                 $"with {DiscAttitude.SpinBleedRadPerSec * DiscAttitude.RpmPerRadPerSec:0.#} rpm bled per second as the game bleeds it; " +
                                 $"the disc faces {c._flying.AxisNote}; " +
                                 $"the pose the game gave the disc and the attitude the path starts from disagree " +
                                 $"{c._releaseTiltDeg:0.#} deg, which is the one attitude this leaves to the throw; " +
                                 $"flown on a path asked for {c._askedDisc}: {FlightRequest.DiscNumbers(c._askedNumbers)}; " +
                                 (WindOn
                                     ? $"wind term on at strength {WindStrength():0.##} with the drag half through " +
                                       $"{WindResponse.Key(WindDragShapeValue())}, applied above {WindDrift.PushHeightM:0.#} m off the ground only, so the wind the game samples moves it"
                                     : "no wind term on, so it flies the still-air path whatever the hole's wind is") +
                                 "; its flat ground sits below the hole's; " + decision.Why + ")");
        }

        /// <summary>True when this flight behaviour belongs to the disc the simulation is driving.
        /// The aerodynamics patch asks it every physics step.</summary>
        internal static bool Drives(DiscFlightBehaviour f)
        {
            var c = _current;
            if (c == null || !c._driving || c._rb == null || f == null || f.rb == null) return false;
            return f.rb == c._rb;
        }

        /// <summary>
        /// What the path being flown (or the last one that was) is, in the same convention the
        /// telemetry row uses: metres along the throw's line, metres to the disc's right, metres
        /// of apex above the release. The simulation's own frame says west and up; this says
        /// right and above the release, which is what a game-side row says too, so the two sides
        /// of a comparison read the same columns.
        /// </summary>
        internal struct PathMetrics
        {
            internal int Samples;
            internal double EndSec;
            internal double CarryM;
            internal double RightM;
            internal double ApexAboveReleaseM;
            internal double EndBelowReleaseM;
            internal double HandbackSec;
            internal string HandbackWhy;
            internal int AeroStepsSkipped;
            /// <summary>What the wind term did: the velocity it had taken away from the path at
            /// the handback, in the thrower's words (along the line, to the right, up), the
            /// frames it sampled the wind on, and the strength applied. Zeroes when the term was
            /// off, which is what makes an off run provably untouched.</summary>
            internal double WindBiasAlongMps;
            internal double WindBiasRightMps;
            internal double WindBiasUpMps;
            internal int WindSamples;
            internal double WindStrength;
            internal double WindDragFraction;
            internal double WindPushFraction;
            /// <summary>The drag shape that ran, as <see cref="WindResponse.Key"/> writes it. A row
            /// that cannot say which shape flew cannot be used to fit one, which is why this is a
            /// column rather than a log line.</summary>
            internal string WindDragShapeKey;
            /// <summary>Frames the wind was sampled on and not applied, because the disc was under
            /// <see cref="WindDrift.PushHeightM"/> off the ground. The fit wants to know how much of a
            /// flight the gate took away; a log line is not a column a row is sorted on.</summary>
            internal int WindGatedFrames;
            /// <summary><c>TechDisc.WindLeanFraction</c> as it ran: how much of the game's wind-driven
            /// moment law was walked onto the disc's attitude. 0 when the wind was off, which is what
            /// makes an off row provably a disc that held its path's attitude.</summary>
            internal double WindLeanFraction;
            /// <summary>The wind's turnover at the handback, in degrees about the line of flight,
            /// positive being the walk toward hyzer for a right-hand backhand throw. This is the
            /// attitude the game inherits - the thing a game-side throw's own trail would show as roll
            /// at the same moment - and it is what a trail comparison is scored against.</summary>
            internal double WindLeanDeg;
            /// <summary>The fastest frame's walk, in degrees per second: the peak turnover rate the wind
            /// asked for, which is the number the ceiling is checked against.</summary>
            internal double WindLeanPeakDegPerSec;
            internal string WindNote;
        }

        private PathMetrics _last;
        private bool _haveLast;

        /// <summary>The path the simulation flew most recently, or the one it is flying now.</summary>
        internal static bool LastPathMetrics(out PathMetrics m)
        {
            var c = _current;
            m = c == null ? new PathMetrics() : c._last;
            return c != null && c._haveLast;
        }

        /// Read the shape off the samples: the last one is where the simulation says the disc
        /// ends, the highest is its apex, and its +y (west, the thrower's left) is negated into
        /// "right", which is the sign the telemetry row and the game's drift line use.
        private static PathMetrics Measure(FlightPath p)
        {
            var m = new PathMetrics
            {
                Samples = p.Count,
                EndSec = p.EndSec,
                CarryM = p.X[p.Count - 1],
                RightM = -p.Y[p.Count - 1],
            };
            var release = p.Z[0];
            var apex = double.MinValue;
            for (var i = 0; i < p.Count; i++)
                if (p.Z[i] > apex) apex = p.Z[i];
            m.ApexAboveReleaseM = apex - release;
            m.EndBelowReleaseM = p.Z[p.Count - 1] - release;
            return m;
        }

        /// <summary>Count one physics step of the game's aerodynamics that the patch skipped, so
        /// the handback line can say whether the patch ever ran on this build.</summary>
        internal static void NoteAeroStepSkipped()
        {
            var c = _current;
            if (c != null && c._driving) c._aeroStepsSkipped++;
        }

        /// <summary>
        /// The disc came into contact with something. The path stops flying it here and the game's
        /// own unmodified aerodynamics take the rest of the flight - the rule FlightRule states,
        /// and the widening of what used to be only "the disc touched the real ground".
        ///
        /// The first fraction of a second after the release is not a contact: the disc is put down
        /// at the hand it was thrown from, inside the player's own collider, and the game enables
        /// the disc's collider as it leaves. A contact read there would end every driven flight at
        /// its first frame.
        /// </summary>
        internal static void NoteContact(Rigidbody rb, string what)
        {
            var c = _current;
            if (c == null || !c._driving) return;
            if (c._clock < FlightEngine.ReleaseContactGuardSec) return;
            // Null says "whatever met the foliage": the foliage sweep reports no body. Anything
            // else has to be the disc this component is holding.
            if (rb != null && c._rb != null && rb != c._rb) return;
            c.Detach(FlightRule.ContactRevertSentence(FlightEngineKind.SimulatedPath, what));
        }

        /// <summary>
        /// Hold the game's release of this throw until its flight path is on hand, so that a Tech
        /// Disc throw thrown while the option is on actually flies the path rather than arriving
        /// a frame before it. Only while the option is on, and only while a path could still
        /// come: a throw whose request was refused, or answered, releases on the spot, and a wait
        /// that runs out releases too. With the option off this returns false and nothing about
        /// the release changes.
        /// </summary>
        internal static bool HoldsRelease(string throwId)
        {
            var c = _current;
            if (c == null || !OptionOn) return false;
            if (c._path != null && c._pathThrowId == throwId) return false;
            // Nothing is on its way for this throw - it was refused, or never asked for - so
            // there is nothing to wait for and the release goes now.
            if (c._req == null) return false;

            var secs = FlightWaitOption == null ? 4.0 : Math.Max(0f, FlightWaitOption.Value);
            c._waitThrowId = throwId;
            c._waitUntil = Time.unscaledTime + secs;
            TechDiscInputPlugin.Log.LogInfo($"simulated flight: throw {throwId}'s release waits for its path, up to {secs:0.#} s " +
                                 "(TechDisc.FlightWaitSec); the game releases it the moment the path is on hand");
            return true;
        }

        /// <summary>
        /// Whether a release is being held for a flight path right now. A run that throws the next
        /// row while one is held starts a swing the held release then refuses to run inside - the
        /// log says "a swing is already running, so nothing was released" and that row's disc never
        /// leaves - so a run that throws one row after another waits on this instead.
        /// </summary>
        internal static bool ReleaseHeld
        {
            get
            {
                var c = _current;
                return c != null && c._waitThrowId != null;
            }
        }

        /// <summary>Let go a held release, for one of the three reasons it can end.</summary>
        private void PollWait()
        {
            if (_waitThrowId == null) return;
            var id = _waitThrowId;

            if (_path != null && _pathThrowId == id) { Go(id, "its path is on hand"); return; }
            if (_whyNoPath != null) { Go(id, $"no path: {_whyNoPath}"); return; }
            if (Time.unscaledTime >= _waitUntil) { Go(id, "the path did not arrive in time; the game's own physics flies this disc"); }
        }

        private void Go(string id, string why)
        {
            _waitThrowId = null;
            TechDiscInputPlugin.Log.LogInfo($"simulated flight: releasing throw {id} ({why})");
            TechDiscInputPlugin.ScriptedThrow.ReleaseForTechDiscThrow(id);
        }

        /// <summary>What the flight line in the launch log should say about this throw.</summary>
        internal static string FlightNote()
        {
            var c = _current;
            if (c == null) return "component absent";
            if (!OptionOn) return "game physics";
            if (c._driving) return $"simulated path (throw {c._flyThrowId ?? "?"}, {c._flying.Count} samples, {c._flying.EndSec:0.##} s" +
                                   (WindOn ? $"; wind term on at strength {WindStrength():0.##}, drag half through " +
                                             $"{WindResponse.Key(WindDragShapeValue())} at {WindDragFraction():0.##} of itself, " +
                                             $"push half at {WindPushFraction():0.##}" : "; no wind term") + ")";
            // The rule refused this disc before the path was even looked at: said first, because
            // "no path" would read as a request that failed when the throw was never meant to
            // take a path.
            if (c._ruleRefused != null) return $"game physics ({c._ruleRefused})";
            // Here the option is on and this disc is not on a path, so AttachTo said why it is
            // not; each case is named rather than left as "no path", because these lines are how
            // a flight is read back afterwards.
            if (c._path != null && c._pathThrowId == TechDiscLink.ArmedThrowId)
                return $"game physics (the path for throw {c._pathThrowId} was on hand and this disc took none of it: {c._whyNoPath ?? "no rigidbody"})";
            if (c._req != null) return "simulated path still arriving";
            if (TechDiscLink.ArmedThrowId == null) return "game physics (no Tech Disc throw has arrived, so nothing was asked)";
            return $"game physics ({c._whyNoPath ?? $"the flight was asked for throw {TechDiscLink.ArmedThrowId}, not for this disc"})";
        }

        /// <summary>
        /// The four numbers of the disc the game is about to throw, which is the disc the path is
        /// played back onto. A pinned mold of a measurement run first - that run flies one mold on
        /// purpose - then the disc in the player's hand. Null with a label saying why: a throw whose
        /// disc cannot be read asks for the throw's own numbers rather than for a flight on numbers
        /// nobody has.
        /// </summary>
        private Dictionary<string, object> GameDiscNumbers(out string label)
        {
            label = null;
            try
            {
                var mold = DiscHarness.PinnedMold();
                var whence = "the mold this run pins (Debug.FixDisc)";
                if (mold == null)
                {
                    if (_player == null) _player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                    var db = _player == null ? null : _player.GetCurrentDisc();
                    var disc = db == null ? null : db.disc;
                    mold = disc == null ? null : disc.Mold;
                    whence = "the disc the game throws";
                }
                if (mold == null)
                {
                    label = "no disc readable, so the throw's own numbers are asked for";
                    return null;
                }
                var moldText = $"{mold.moldName} {mold.speed:0.##}/{mold.glide:0.##}/{mold.turn:0.##}" +
                               $" at {mold.mass * 1000.0:0} g";
                if (!FlightRule.TryMoldNumbers(mold.speed, mold.glide, mold.turn, mold.mass,
                                               out var numbers, out var whyNot))
                {
                    label = $"{moldText} is not a disc the simulator flies ({whyNot}), so the throw's own numbers are asked for";
                    return null;
                }
                label = $"{moldText} ({whence})";
                return numbers;
            }
            catch (Exception e)
            {
                label = "the disc in hand could not be read (" + e.GetType().Name + "), " +
                        "so the throw's own numbers are asked for";
                return null;
            }
        }

        /// <summary>A number the API may not have reported: its own value in the format asked
        /// for, or "--" when that throw did not report it.</summary>
        private static string Fmt(double? v, string format) =>
            v.HasValue ? v.Value.ToString(format, System.Globalization.CultureInfo.InvariantCulture) : "--";

        /// <summary>Give the disc back: gravity on, the game's aerodynamics back in charge, the
        /// velocity the simulation had it moving at left in place so the handover is a throw the
        /// game can finish rather than a disc dropped out of the sky.
        ///
        /// The rotation is part of that handover, and it is the part that decides whether the game's
        /// first step of the disc it just took over behaves. `DiscFlightBehaviour.FixedUpdate` pushes
        /// `PitchingMoment` as a torque every step, and a body carrying no angular momentum answers a
        /// torque by swinging its axis wherever the torque points - which is a disc rolling over and
        /// tumbling the instant the game gets it, the thing a simulated flight used to be read as.
        /// The angular velocity this flight reports carries the disc's spin along its own axis and
        /// the lean the path was flying across it, so the disc is handed back as a spinning disc that
        /// is tilted the way the path left it, and the same torque precesses it instead of flipping
        /// it. The two dampings are said again at the same moment, at the values the game's own step
        /// writes for a disc that is still moving, so the frame after the handback does not depend on
        /// whether the aerodynamics patch ever fired on this build.</summary>
        private void Detach(string why)
        {
            if (!_driving) return;
            _driving = false;
            if (_rb != null)
            {
                _rb.useGravity = true;
                _rb.linearDamping = 0f;
                _rb.angularDamping = 0f;
                if (_spinFrames > 0)
                    _rb.angularVelocity = new Vector3((float)_lastAngVel.X,
                                                      (float)_lastAngVel.Y, (float)_lastAngVel.Z);
            }

            if (_haveLast)
            {
                _last.HandbackSec = _clock;
                _last.HandbackWhy = why;
                _last.AeroStepsSkipped = _aeroStepsSkipped;
                _last.WindBiasAlongMps = _windBiasAlong();
                _last.WindBiasRightMps = _windBiasRight();
                _last.WindBiasUpMps = _windBias.Z;
                _last.WindSamples = _windSamples;
                _last.WindStrength = WindOn ? WindStrength() : 0.0;
                _last.WindDragFraction = WindOn ? WindDragFraction() : 0.0;
                _last.WindPushFraction = WindOn ? WindPushFraction() : 0.0;
                _last.WindDragShapeKey = WindOn ? WindResponse.Key(WindDragShapeValue()) : "";
                _last.WindGatedFrames = _windGatedFrames;
                _last.WindLeanFraction = WindOn ? WindLeanFraction() : 0.0;
                _last.WindLeanDeg = _windLeanDeg;
                _last.WindLeanPeakDegPerSec = _windLeanPeakDegPerSec;
                _last.WindNote = _windSaid;
            }

            var carry = _flying != null ? _flying.CarryM : 0;
            if (WindOn && _aeroStepsSkipped == 0 && _windSaid == "")
                _windSaid = "the wind term ran no frame: the aerodynamics patch never fired, so the pose " +
                            "was set from the path every frame and a velocity bias has nothing to move";
            TechDiscInputPlugin.Log.LogInfo($"simulated flight: handed back after {_clock:0.##} s, " +
                                 $"{carry:0.#} m along the throw's line ({why}); " +
                                 $"the game's aerodynamics were skipped for {_aeroStepsSkipped} steps" +
                                 (_aeroStepsSkipped == 0 ? " - the patch did not fire, so the game's aero kept pushing while the path held the pose" : "") +
                                 $"; the disc is handed back spinning at {DiscAttitude.SpinText(_spinRad)} about its own axis " +
                                 $"({DiscAttitude.SpinFraction(_releaseSpinRad, _spinRad):0.##} of the release spin" +
                                 (_spinFrames == 0 ? ", and no frame of this flight wrote a rotation, so what the release left stands" : ")") +
                                 (_normalLagFrames > 0
                                     ? $"; its face normal held {_normalLagSum / _normalLagFrames:0.##} deg off the direction the path asked " +
                                       $"on average and {_normalLagDeg:0.##} at its worst frame, against the " +
                                       $"{_releaseTiltDeg:0.#} deg the release left between the two engines"
                                     : "") +
                                 (_axisStepDeg > 0
                                     ? $"; its axis moved {_axisStepDeg:0.##} deg at its fastest frame and, while it " +
                                       $"was still flying, its body sat {_bodyTrackSum / Math.Max(1, _bodyTrackFrames):0.##} " +
                                       $"deg off that axis on average and {_bodyTrackDeg:0.##} at its widest"
                                     : "") +
                                 (WindOn
                                     ? $"; wind term at strength {WindStrength():0.##}, drag half at {WindDragFraction():0.##} through " +
                                       $"{WindResponse.Key(WindDragShapeValue())}" +
                                       $", push half at {WindPushFraction():0.##}, lean half at {WindLeanFraction():0.##}, " +
                                       $"on {_windSamples} frames" +
                                       (_windGatedFrames > 0
                                           ? $" ({_windGatedFrames} sampled under {WindDrift.PushHeightM:0.#} m off the ground, where no wind term is applied)"
                                           : "") +
                                       $", strongest sample {_windSampleMax:0.0} m/s, bias at the handback " +
                                       $"{_windBiasAlong():0.##} m/s along and {_windBiasRight():0.##} m/s right" +
                                       $"; wind lean at the handback {WindLean.LeanText(_windLeanDeg)}" +
                                       (_windLeanFrames > 0
                                           ? $" over {_windLeanFrames} frames, {_windLeanPeakDegPerSec:0.##} deg/s at its fastest"
                                           : "") +
                                       (_windSaid.Length > 0 ? " (" + _windSaid + ")" : "")
                                     : "; no wind term on"));
            _disc = null;
            _throw = null;
            _flying = null;
            _flyThrowId = null;
            _normalSet = false;
        }

        private void Update()
        {
            if (!_said) SayOnce();
            PollRequest();
            PollWait();
            if (!_driving) return;

            if (_disc == null || _rb == null || !_disc.IsThrown || _disc.ThrowComplete)
            {
                Detach("the game ended the throw");
                return;
            }

            // The path's clock runs on the game's own time, so a paused or slowed game slows the
            // flight with it. A very long frame (a tab switch, a load) does not jump the disc.
            var dt = (double)Time.deltaTime;
            if (dt > 0.25) dt = 0.25;
            _clock += dt;

            if (_clock >= _flying.EndSec)
            {
                Step(_flying.EndSec, 0.0);
                Detach("the simulated path ran out");
                return;
            }

            Step(_clock, dt);

            // The game's grounding test still runs: DiscBehaviour.FixedUpdate is not touched, and
            // IsGrounded is its own answer. (The DiscGroundState beside it is a private field on
            // this build, so it is not read from here; IsGrounded is set by the same test.)
            if (_disc.IsGrounded)
                Detach("the disc touched the real ground");
        }

        /// <summary>Put the disc where the path says it is at this clock.</summary>
        private void Step(double sec, double dt)
        {
            _flying.SampleAt(sec,
                out var px, out var py, out var pz,
                out var vx, out var vy, out var vz,
                out _, out _, out _, out _);

            _axes.Map(px, py, pz, out var ox, out var oy, out var oz);
            var pos = _release + new Vector3((float)ox, (float)oy, (float)oz);
            var axisUpWas = _axisUp;

            // The velocity the disc flies this frame - the path's own, mapped into the game's world.
            // It is mapped before the attitude is settled because the wind step below reads it: the
            // wind's drag, the wind's push and the wind's moment are all read off the air moving past
            // the disc, and that air is this velocity with the wind subtracted from it.
            _axes.Map(vx, vy, vz, out var mvx, out var mvy, out var mvz);
            var vel = new Vector3((float)mvx, (float)mvy, (float)mvz);

            // The spin this frame's attitude is measured against: the release spin, bled at the
            // game's own rate. Read before the wind step because the wind's turnover divides by it -
            // a gyroscopic axis answers a torque at a rate inversely proportional to the spin it
            // carries, which is why a drive turns over slowly early and a disc near the end of its
            // flight, with less spin, leans faster.
            _spinRad = DiscAttitude.SpinRadPerSec(_releaseSpinRad, _clock);

            // The direction the disc is facing this frame, and the direction the path says it
            // faces, to within one frame's turn of the axis.
            //
            // A face normal, not an attitude. The turn between two of a path's attitude samples is
            // the disc's spin - over 120 degrees of it between samples a drive's samples sit 19 ms apart,
            // which is past half a circle and comes back reported the short way round - while the
            // direction that attitude carries as the disc's face holds none of the spin and turns
            // only as the disc leans. Measured over the sixty paths under
            // analysis\flight-comparison\data: half a degree between samples at the fastest, and 7 to
            // 83 degrees of turn across a flight, which is what a hyzer line and a fade look like.
            //
            // The turn is asked as the change since the path's own release normal, put on the axis
            // the game left the disc on. Asked as the whole attitude instead, whatever the two
            // engines disagreed about at the throw would swing the disc's axis at the first frame.
            var want = _poseUp;
            if (_normalSet && _flying.SampleNormalAt(sec, out var nx, out var ny, out var nz))
            {
                _axes.Map(nx, ny, nz, out var gx, out var gy, out var gz);
                var normal = new D3(gx, gy, gz).Normalized();
                want = DiscAttitude.NormalTurn(_normal0, normal, out var leanAxis, out var leanDeg)
                     ? DiscAttitude.RotateAbout(_releaseUp, leanAxis, leanDeg)
                     : _releaseUp;

                // A ceiling on how far one frame may move the axis, which is `MaxAttitudeRateRadPerSec`
                // again and for the same reason: a coarse or broken path can say a disc's face jumped,
                // and a disc that turns that fast reads as a disc thrown onto its side. Measured paths
                // never reach it - 3 rad/s is 172 deg a second against the 26 deg a second the
                // fastest lean in any measured path asks for.
                if (DiscAttitude.NormalTurn(_poseUp, want, out var stepAxis, out var stepDeg))
                {
                    var maxDeg = DiscAttitude.MaxAttitudeRateRadPerSec * dt * 180.0 / Math.PI;
                    _poseUp = DiscAttitude.RotateAbout(_poseUp, stepAxis,
                                                       stepDeg < maxDeg ? stepDeg : maxDeg);
                }
                var lag = DiscAttitude.AngleDeg(_poseUp, want);
                if (lag > _normalLagDeg) _normalLagDeg = lag;
                if (dt > 1e-4) { _normalLagSum += lag; _normalLagFrames++; }
            }

            // The wind, before the attitude is settled and before the velocity is written. The path's
            // velocity is what the servers computed in still air; the bias is what the game's own wind
            // terms would have taken off it had its aerodynamics been running for this disc, and the
            // lean is what its pitching moment would have turned the disc over by. Both are added
            // rather than pushed through AddForce because the velocity and the pose are overwritten
            // every frame - a force would be gone before PhysX integrated it.
            if (WindOn && _aeroStepsSkipped > 0)
                vel = vel + WindStep(pos, vel, dt, axisUpWas);

            // The axis the disc sits on this frame: the path's lean rolled about the line of flight by
            // the turnover the wind's moment has walked. The walk lies across the flight line - the
            // wind frame's right axis is perpendicular to both the disc's axis and its line of flight -
            // so rolling the path's axis about the direction the disc is flying is the walk, and it
            // leaves the angle of attack alone, which is what a roll about the flight line does.
            // A frame with no wind lean gets `_poseUp` back unchanged, so a still-air flight is driven
            // exactly as it was before this term existed.
            var flyDir = new D3(vel.x, vel.y, vel.z);
            _axisUp = _windLeanDeg == 0.0 || flyDir.IsZero
                ? _poseUp
                : DiscAttitude.RotateAbout(_poseUp, flyDir, _windLeanDeg);

            // How far this frame moved the axis the disc actually sits on, path lean and wind lean
            // together. With no wind lean this is the number it was before the turnover term existed.
            var axisMoved = DiscAttitude.AngleDeg(axisUpWas, _axisUp);
            if (axisMoved > _axisStepDeg) _axisStepDeg = axisMoved;

            // The disc's angular velocity: its spin along its own axis and nothing across it.
            //
            // The across part is deliberately not written here, and that is the whole of the wobble
            // this used to have. PhysX turns a body by the vector it is given, so a lean of 3 rad/s
            // written beside a drive's 117 rad/s of spin makes the body turn about an axis tilted 1.5
            // degrees off the disc's own, and the 134 degrees of a 20 ms step sweep the disc's axis around
            // a cone of that half-angle - three degrees of axis every step, twenty steps a second,
            // with the cone's direction swinging 144 degrees from one frame to the next because it is
            // recomputed from whatever the last step just moved. Replaying RNG-01 at a 20 ms frame,
            // with the two engines agreeing at the release, put the flying disc's axis 14.5 degrees off
            // the simulator's own face normal on average and 50 degrees at its worst frame; with the
            // couple of degrees the two engines actually disagree by at a release, 66 degrees on
            // average and 159 at the worst. The path was never the problem: its line was flown exactly,
            // and the wobble was nothing but the disc's axis being dragged off it.
            //
            // What is written to the body is the spin alone, about the axis the disc's pose is being
            // held on, so PhysX turns the body about its own axis and the axis holds - and the lean is
            // left out of the body's angular velocity entirely, because a vector written here is
            // turned about its own direction by the step that follows, which is the cone again and one
            // step of it left showing between two corrections.
            //
            // The lean's rate is still kept in what the flight reports, because it is part of what the
            // game is handed at the ground: the disc the game takes over is leaning the way the path
            // says it is and the wind has turned it, and its `AngularDragForce` damps that part by 5% a
            // step the way it damps any transverse spin. The lean itself goes on the disc as a pose,
            // below, and a pose cannot tilt the axis anything spins about.
            var lean = new D3(0, 0, 0);
            if (dt > 1e-4)
            {
                if (DiscAttitude.NormalTurn(axisUpWas, _axisUp, out var turnAxis, out var turnDeg))
                    DiscAttitude.AttitudeRate(turnAxis, turnDeg, dt, _axisUp, out lean);

                _lastAngVel = DiscAttitude.AngularVelocity(DiscAttitude.SpinVector(_axisUp, _spinRad), lean);
                var bodySpin = DiscAttitude.SpinVector(_axisUp, _spinRad);
                _rb.angularVelocity = new Vector3((float)bodySpin.X, (float)bodySpin.Y,
                                                  (float)bodySpin.Z);
                _spinFrames++;
            }

            // The lean, put on the disc as its pose: the body's own rotation, which already carries
            // the spin PhysX turned it by, tipped so that its axis lands on the direction the path
            // asks for, with the wind's turnover on top of it. Tipping the body's rotation rather than
            // writing one built from the release pose is deliberate - the spin phase is left to the
            // body, because a disc is symmetric about its own axis and the only thing that phase moves
            // is its stamp, and because a pose written from here would have to agree with PhysX about
            // which way a spin turns or the stamp would strobe between the two.
            var pose = _rb.rotation;
            var tilted = false;
            var bodyUp = _rb.rotation * UnityEngine.Vector3.up;
            if (!_disc.IsGrounded)
            {
                var bodyOffPose = DiscAttitude.AngleDeg(new D3(bodyUp.x, bodyUp.y, bodyUp.z), _axisUp);
                if (bodyOffPose > _bodyTrackDeg) _bodyTrackDeg = bodyOffPose;
                if (dt > 1e-4) { _bodyTrackSum += bodyOffPose; _bodyTrackFrames++; }
            }
            if (DiscAttitude.NormalTurn(new D3(bodyUp.x, bodyUp.y, bodyUp.z), _axisUp,
                                        out var tiltAxis, out var tiltDeg))
            {
                pose = UnityEngine.Quaternion.AngleAxis(
                           (float)tiltDeg,
                           new Vector3((float)tiltAxis.X, (float)tiltAxis.Y, (float)tiltAxis.Z))
                       * _rb.rotation;
                tilted = true;
            }

            _rb.linearVelocity = vel;

            // How the disc is put where the path says: its position by velocity when the
            // aerodynamics patch fired, which is the plan's rule - a velocity-driven body still
            // collides, so the chains, the basket, a tree and the ground solver all keep working,
            // and with gravity and damping off the body integrates to the sampled position exactly.
            // When the patch did not fire - the FixedUpdate hazard this build is known for - the
            // position is set instead, so the disc visibly flies the path even while the game's own
            // aerodynamics push it; what is lost then is the collision response along the flight,
            // and the handback line in the log says which of the two modes ran.
            //
            // The rotation is written either way, and that is not a mode: the lean a path flies is a
            // direction the disc must point at, and a direction is put on a body by setting its pose.
            // Nothing else can hold it, because whatever angular velocity is written is turned about
            // its own vector by the next step, which is the cone the frame above keeps the disc out of.
            if (_aeroStepsSkipped == 0) _rb.MovePosition(pos);
            if (tilted) _rb.MoveRotation(pose);

            // What the game would have written had it flown the disc: its own throw record's
            // speed and spin. UpdateThrowData is not called while the disc is held up, so these
            // are written here, in the same units the game's own lines use (mph, RPM) and by the
            // game's own formula - the spin along the disc's own axis, which is what the harness's
            // touch_rpm column and the disc's audio read. Read against the axis this frame held the
            // disc on rather than against the transform, because the transform is the interpolated
            // render pose and lags the physics pose by up to a step.
            if (_throw != null)
            {
                _throw.currentSpeed = (float)(vel.magnitude * 2.23694);
                _throw.currentRPM = (float)DiscAttitude.RpmOf(
                    new D3(_rb.angularVelocity.x, _rb.angularVelocity.y, _rb.angularVelocity.z), _axisUp);
            }
        }

        /// <summary>
        /// One frame of the wind term: sample the wind the game's aerodynamics would be handed, take
        /// the two accelerations the shipped step would have applied with it - each at its own
        /// fraction, the drag half through the chosen <see cref="WindDragShape"/> - add the
        /// strength-weighted sum to the velocity bias this flight has accumulated, and walk the disc's
        /// axis by the turnover the same wind adds to the shipped pitching moment
        /// (<see cref="WindLean"/>).
        ///
        /// The sample goes through `WeatherManager.GetWindAtPos`, which is the game's own source
        /// and the patched one, so Debug.NoWind answers calm here and Debug.WindOverride (or a
        /// harness row's `wind` column) answers a named wind here - one wind for both physics
        /// engines of a measurement run, which is the only way the two sides of a comparison mean
        /// the same weather. The height above the ground is the game's own `GroundDistance`.
        ///
        /// The three terms read one wind sample and one angle of attack each: the drag delta wants
        /// `GetCd` at the angle the game would have computed, the moment wants `GetCm` at the same
        /// angle, and the push wants the axis the disc is being held on. Both coefficients are read
        /// with `TunedFlight.AssetRead` set, so a tuning is never mistaken for weather - the same
        /// bypass the aero probe uses.
        ///
        /// Below `WindDrift.PushHeightM` - one metre - no *new* wind is applied at all, any term,
        /// and the frame is counted as gated rather than skipped: a disc down there is landing,
        /// rolling or about to be handed back, and the wind it is sitting in is the ground's boundary
        /// layer rather than the air the throw flew through. The shipped step gates only its push
        /// there; its airspeed term reads the hole's wind at any height, and carrying that drag onto a
        /// disc whose whole flight is a played-back path is what moved a disc that had already met the
        /// ground. What the wind took off the path above a metre stays in the disc's velocity below it
        /// - that momentum is the disc's own, so a gated frame returns the bias already accumulated
        /// rather than nothing. Dropping it for a frame would be the gate applying a headwind's loss
        /// and then taking it back, which is the flicker a flight read as noise rather than as air. The
        /// lean holds its value on such a frame for the same reason: it is an attitude the disc has,
        /// not a force that expires, and the game inherits it at the handback.
        ///
        /// `axisWas` is the axis the disc sat on entering this frame - the path's lean with whatever
        /// wind lean the flight has already walked - because the shipped step measures the angle of
        /// attack against `transform.up`, which is the pose the disc is actually in.
        /// </summary>
        private Vector3 WindStep(Vector3 pos, Vector3 vel, double dt, D3 axisWas)
        {
            float ground = _disc == null ? 0f : _disc.GroundDistance;
            UnityEngine.Vector3 w;
            try
            {
                var wm = WeatherManager.Instance;
                w = wm == null ? UnityEngine.Vector3.zero
                               : wm.GetWindAtPos(pos, ground);
            }
            catch (Exception e)
            {
                if (_windSaid == "")
                    _windSaid = "the wind could not be read: " + e.GetType().Name;
                return HeldBias();
            }

            _windSamples++;
            if (w.sqrMagnitude < 1e-8f) return HeldBias();
            if (w.magnitude > _windSampleMax) _windSampleMax = w.magnitude;

            // The height gate, before any term is read. The sample is counted above because it
            // says what the air was doing; what is not done is applying it to a disc that is already
            // on its way along the ground.
            if (!WindDrift.FeelsWind(ground))
            {
                _windGatedFrames++;
                return HeldBias();
            }

            var W = new D3(w.x, w.y, w.z);
            var V = new D3(vel.x, vel.y, vel.z);
            // The disc's own axis as this flight holds it, rather than the transform's: the
            // transform is the interpolated render pose, and the axis the wind is measured against
            // is the one the disc is being held on.
            var UP = axisWas;
            var up = new Vector3((float)UP.X, (float)UP.Y, (float)UP.Z);
            double mass = _massKg > 1e-6 ? _massKg : 0.175;

            // The drag the changed airspeed adds and the moment the changed airspeed adds, both read
            // off the disc's own curve asset at the angle of attack the game would have computed for
            // this frame. TunedFlight's scales are bypassed for the reads, the same way the aero probe
            // bypasses them: these are the asset's coefficients, and a tuning is not weather. With no
            // curve asset there is no coefficient to read, and 0 says so to StepAccel, which then
            // applies the push alone - exactly what this step did before the shape existed - and to
            // the lean below, which does not run without a moment to read.
            double cd = 0.0, cm = 0.0;
            if (_curves != null && _areaM2 > 1e-9)
            {
                double aoa = (Vector3.Angle(vel, up) - 90f) * Math.PI / 180.0;
                TunedFlight.AssetRead = true;
                try
                {
                    cd = _curves.GetCd((float)aoa);
                    cm = _curves.GetCm((float)aoa);
                }
                catch (Exception) { cd = 0.0; cm = 0.0; }
                finally { TunedFlight.AssetRead = false; }
            }

            D3 accel;
            if (WindDrift.StepAccel(W, V, UP, ground, cd, _areaM2, mass,
                                    WindStrength(), WindDragFraction(), WindPushFraction(),
                                    WindDragShapeValue(), out accel))
            {
                _windBias = WindDrift.Integrate(_windBias, accel, dt, MaxWindBiasMps);
                if (_windBias.Length >= MaxWindBiasMps - 1e-3 && _windSaid == "")
                    _windSaid = $"the wind bias reached its {MaxWindBiasMps:0} m/s cap, so the disc was held " +
                                "to that much off the path";
            }

            // The turnover the same wind adds to the disc's own pitching moment. Read on the velocity
            // the disc is actually flown at - the path's plus the bias this frame just took off it -
            // because that is the velocity the game's airspeed would have been built from, and on the
            // spin this frame carries, because a gyroscopic axis answers a torque at a rate inversely
            // proportional to its spin. A disc whose mold answers no inertia difference, or a frame
            // with no moment coefficient, walks nothing: there is no rate to claim for it.
            double turnDegPerSec;
            if (cm != 0.0 && _diameterM > 1e-9 && _precessKgM2 > 1e-12 &&
                WindStrength() > 0.0 &&
                WindLean.LeanRateDegPerSec(W, V.Plus(_windBias), UP, cm, _areaM2, _diameterM,
                                           _precessKgM2, _spinRad, WindLeanFraction(),
                                           out turnDegPerSec))
            {
                _windLeanDeg = WindLean.LeanAfter(_windLeanDeg, turnDegPerSec, dt);
                if (Math.Abs(turnDegPerSec) > _windLeanPeakDegPerSec) _windLeanPeakDegPerSec = Math.Abs(turnDegPerSec);
                _windLeanFrames++;
                if (Math.Abs(_windLeanDeg) >= WindLean.MaxLeanDeg - 1e-3 && _windSaid == "")
                    _windSaid = $"the wind lean reached its {WindLean.MaxLeanDeg:0} deg ceiling, so the disc " +
                                "was held that much off the attitude its path asked for";
            }

            return HeldBias();
        }

        /// <summary>The velocity the wind has taken off the path so far, in Unity's axes. Returned
        /// on every frame - the frame that applied a term and the frames that applied nothing -
        /// because the bias is momentum the disc already has, not a force that expires.</summary>
        private Vector3 HeldBias() =>
            new Vector3((float)_windBias.X, (float)_windBias.Y, (float)_windBias.Z);

        /// The bias read in the thrower's words: along the aim's line and to their right, which
        /// is what a telemetry row says about a flight.
        private double _windBiasAlong()
        {
            var aim = new D3(_axes.Ax, _axes.Ay, _axes.Az);
            return WindDrift.FromWorld(_windBias, aim).X;
        }

        private double _windBiasRight()
        {
            var aim = new D3(_axes.Ax, _axes.Ay, _axes.Az);
            return WindDrift.FromWorld(_windBias, aim).Y;
        }


        /// <summary>How far below the release the simulator may fly: the configured allowance,
        /// plus the hole's own drop from the player to the basket. The plane is a floor for the
        /// path, never the ground the disc lands on, so it errs generous.</summary>
        private double DropMetres()
        {
            var extra = FlightDropOption == null ? 5.0 : Math.Max(0.5f, FlightDropOption.Value);
            var drop = extra;
            try
            {
                if (_player == null) _player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                var basket = _player == null ? null : _player.GetBasket();
                if (basket != null)
                {
                    var d = _player.transform.position.y - basket.transform.position.y;
                    if (d > 0) drop += d;
                }
            }
            catch (Exception)
            {
                // No basket found: the configured allowance alone. It only has to be generous.
            }
            return drop;
        }

        private void PollRequest()
        {
            if (_op == null) return;
            if (!_op.isDone) return;

            var req = _req;
            _op = null;
            _req = null;
            if (req == null) return;

            var code = req.responseCode;
            var text = req.downloadHandler != null ? req.downloadHandler.text : null;

            if (req.result != UnityWebRequest.Result.Success)
            {
                // The plan's R13 rule: retry once on a 500/transport error, and not on the 4xx
                // the docs say are never worth retrying. A 429 waits its Retry-After; this
                // component gives up, because the throw it was asked for is already being thrown.
                var retry = code >= 500;
                TechDiscInputPlugin.Log.LogError($"simulated flight: POST /flights for throw {_reqThrowId} -> HTTP {code} " +
                                          $"{Snippet(req.error)}{Snippet(text)}" +
                                          (retry ? " (a 5xx: the same request is not repeated here, because the throw it belongs to is already thrown)" : ""));
                _whyNoPath = $"the flight request answered HTTP {code}";
                req.Dispose();
                return;
            }

            var path = FlightPath.Parse(text, out var whyNot);
            req.Dispose();
            if (path == null)
            {
                _whyNoPath = whyNot;
                TechDiscInputPlugin.Log.LogError($"simulated flight: the response for throw {_reqThrowId} gave no path: {whyNot}{Snippet(text)}");
                return;
            }

            _path = path;
            _pathThrowId = _reqThrowId;
            _whyNoPath = null;
            TechDiscInputPlugin.Log.LogInfo($"simulated flight: throw {_pathThrowId} has a path: {path.Summary()}");
        }

        private void CancelRequest()
        {
            try { _req?.Abort(); } catch (Exception) { }
            try { _req?.Dispose(); } catch (Exception) { }
            _req = null;
            _op = null;
        }

        private void OnDisable()
        {
            if (_driving) Detach("the component was disabled");
            CancelRequest();
        }

        /// <summary>Short enough for a log line, quoted so a JSON body cannot read as noise.</summary>
        private static string Snippet(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var t = s.Length > 220 ? s.Substring(0, 220) + "..." : s;
            return $" | {t.Replace("\n", " ").Replace("\r", " ")}";
        }
    }

}