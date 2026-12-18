// AimKeys.cs - the arrow keys steer the throw direction the way the mouse does: up and down
// raise or lower the launch angle, left and right turn the aim sideways, and the disc leaves
// along wherever the aim was steered to.
//
// The mouse aims through one seam, and this class uses that same seam rather than imitating
// it. `InputHandler.MouseLook` reads the mouse's delta and raises the static event
// `onLeftStickInputChanged`; `PlayerInput` listens to that event, puts the vector on its own
// `lookInput`, and `PlayerInput.Update` turns the aim holder with `UpdatePlayerRotation`:
// yaw about the world's up, pitch about the holder's right, the turn scaled by
// `(aimSpeed + rotationSpeedUp) * Time.deltaTime * 50` and capped at
// `aimHolder.forward.y = +-0.5` (about +-30 degrees), with `maxTeepadSidewayRotation` holding
// the aim near the tee pad during a runup. The direction the disc is released along is that
// same holder's forward, which `PlayerInput` passes to `PlayerBehaviour.ThrowDisc`.
//
// So the arrows are the same event, raised from the keyboard:
//
//   * the frame loop (`ScriptedThrow.Update`, then Tick here) raises the event every frame an
//     arrow is held, which is what a held mouse is: a stream, not a tap. Measured on Canon
//     Park 1 with the shipped build: an up arrow held 1.5 s took the aim from -0.1 to +14.1
//     degrees above level, the game released along `dir=(0.17, 0.19, -0.97)` - the steered aim,
//     not the aim the hole gave - and the throw's launch line carried
//     `aimkeys=+11.2 up, -8.9 left of the aim the game pointed`;
//   * `MouseLookPostfix` is a Harmony postfix on `InputHandler.MouseLook`, the method the
//     mouse's look action calls. It says the arrow vector right after the mouse says its own,
//     so that on a frame where the mouse does aim, the keyboard is still the last word on
//     `lookInput`. In the mouse-and-keyboard build that was measured this callback never ran at
//     all (the test mode's line says `the game's mouse look has raised 0 times`), so the frame
//     loop is what carries the stream there; the postfix is for the input styles that do raise
//     it, where an aim the arrows steered would otherwise be cleared by the mouse's own zero on
//     the next frame;
//   * a prefix on `PlayerInput.Update` was tried first and measured: it never ran. Unity IL2CPP
//     calls a MonoBehaviour's Update through its own invoker, which keeps the method pointer
//     Harmony did not replace, while a method the game calls from its own code - which is how
//     MouseLook is called, from the input system's callbacks - patches the way the other
//     patches in this plugin do;
//   * on the frame the last arrow is released the event is raised with `Vector2.zero`, and
//     again while the aim is still going the arrow's way. The game stops turning when the
//     stream stops, and `lookInput` otherwise keeps the last vector it was given - an aim that
//     kept turning by itself after the key came up would be this mod's bug, not the game's
//     rule. Measured: the aim stopped at the angle it was steered to and stayed there through
//     the throw and the re-throw, rather than running on to the +-30 degree cap;
//   * everything the mouse's aim has - the ramp-up, the +-30 degree cap, the tee-pad limit, the
//     obstacle check, the throw animator following the aim - is the game's own, because this
//     class never touches the holder. It raises an input and the game aims. Measured: at the tee
//     a right arrow swept 21 degrees across the fairway while a left arrow at the same lie
//     changed nothing, which is `maxTeepadSidewayRotation` saying where this pad lets the aim
//     point - the game's limit, not the mod refusing a key.
//
// That is also why the rest of the mod needs no change to see it. The steered aim is the aim
// the game releases along, so the release record the launch angle is added to
// (`LaunchState.RecordReleaseAim`), the box's `angle aim ...` line, the dash on the view and
// the drift line's aim all read the steered direction: an up-arrow raises the launch angle the
// disc leaves at, and a left-arrow moves the line the drift is measured against.
//
// What one arrow key means on the screen is the game's own sign, which is the mouse's: a mouse
// delta up raises the aim, a delta right turns it right (`Rotate(up, +x)`), and the game's
// azimuth - `AngleProjection.AzimuthDeg`, atan2(x, z) - grows toward the right, so a positive
// turn is a turn right and a positive pitch is an aim above level, the convention every angle
// in this mod uses.
//
// The reading in the log is measured off the direction the game handed to
// `ThrowDisc`, against the aim that direction was turned from: the anchor is the aim the game
// held when nothing was being steered, and it is re-taken whenever the game re-points the aim
// itself (a new lie, a re-throw, a restarted hole - the states that are not "a shot being
// lined up" are the ones where the game owns that transform). So the number says how far the
// aim moved from where the game aimed you, and it is the number the disc actually carries.
//
// Controls.AimKeyStrength is how hard an arrow pushes the seam. The game reads a stick under
// 0.2 magnitude as nothing (`PlayerInput.OnLeftStickInputChanged`), so 0.2 is the floor, and 1
// is a gamepad stick shoved all the way over - about 110 degrees a second once the game's own
// ramp is up, which is a mouse flick rather than a keyboard aim.
//
// Controls.AimKeys is the switch; with it off the arrows raise nothing, and the aim is the
// mouse's and the gamepad stick's alone. Arrow keys are in neither the shipped gameplay
// binding set (that map uses W A S D E F R H N C, space, enter, escape, shift, ctrl, alt) nor
// any of `Dgm.InputHandler`'s callbacks, so this key costs no game control. A harness that
// drives the game from outside has to send them as extended keys (SendInput's
// KEYEVENTF_EXTENDEDKEY): an arrow key sent without that flag is not the arrow key Unity's
// keyboard reads, and the press is simply never seen - which was measured once here as a
// mod that did nothing while the same harness's Z, X and F-keys worked.
//
// A postfix is a place the game's own frame runs through, so everything here is wrapped: an
// exception thrown from it would be the game's input callback failing, and the mod has no
// business doing that.

using BepInEx.Configuration;
using Dgm;
using Dgm.UI.Managers;
using Dgm.UI.Managers.StaticData;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TechDiscInput
{
    internal static class AimKeys
    {
        /// <summary>Set by the plugin: whether the UI driver's test mode is on. In that mode the
        /// arrow keys' state is said to the log, because "did my key reach the game" is the
        /// question a test run asks first.</summary>
        internal static System.Func<bool> UiModeOn;

        // Handed to it by TechDiscInputPlugin.Load; it reads them, and it is what makes the
        // arrows do nothing when the switch is off.
        internal static ConfigEntry<bool> Enabled;
        /// How hard an arrow key pushes the game's look seam, 0.2..1.
        internal static ConfigEntry<float> Strength;

        // The game's own stick deadzone: below this magnitude OnLeftStickInputChanged writes
        // Vector2.zero and the aim does not move, so a strength under it is a key that does
        // nothing. It is the floor for Controls.AimKeyStrength for that reason.
        private const float Deadzone = 0.2f;
        // The default strength, and the one a hand on a keyboard asks for: about a quarter of
        // a stick shoved over, which the game turns at roughly 25-30 degrees a second.
        private const float DefaultStrength = 0.25f;
        // Below this the aim has not turned: a rounding, or a push undone.
        private const float NoTurnDeg = 0.15f;
        // A new log line once the aim has moved this much since the last one. Arrow keys are a
        // hold, so a line per frame would be a page of them for one second of steering.
        private const float LogEveryDeg = 2f;

        // The aim the arrow keys started from: the game's own aim, taken while nothing was being
        // steered, and re-taken whenever the game owns the aim again (see the note above).
        private static float _anchorPitch = float.NaN;
        private static float _anchorAzimuth = float.NaN;

        // Whether an arrow is down this frame, and whether one was down last frame - the edge
        // that says "the stream ends here" and the zero that goes with it.
        private static bool _steering;
        private static bool _wasSteering;

        // The last vector the arrows raised, and how many more zeros they still intend to say.
        // `lookInput` keeps the vector it was last given, so a key that came up has to be
        // answered with a zero - and the plugin's own frame may run after `PlayerInput.Update`
        // rather than before it, in which case the first zero is read a frame late and the aim
        // turns for one more frame. The count is the second say, and it is bounded so it cannot
        // chase a mouse that starts moving right after the key came up.
        private static Vector2 _lastLook;
        private static int _pendingZero;
        private const int MaxStopSays = 3;
        // The aim's turn in the previous reading, so the frame-to-frame movement can be told
        // from the whole turn: only a movement still going the arrow's way is the retained
        // vector, and a movement the other way is somebody else's mouse.
        private static float _prevPitchDelta;
        private static float _prevTurnDelta;

        // What the last log line said, so a hold says a few lines and not one per frame.
        private static float _lastLoggedDeg;

        // The aim-key turn the disc that just left was steered by, said in the throw's launch
        // line. Taken from the direction the game handed to PlayerBehaviour.ThrowDisc, which is
        // the vector that disc's Throw was built from - the only trustworthy aim there is.
        private static float _releasePitch = float.NaN;
        private static float _releaseTurn = float.NaN;

        private static float StrengthValue()
        {
            var s = Strength == null ? DefaultStrength : Strength.Value;
            if (float.IsNaN(s)) return DefaultStrength;
            return Math.Clamp(s, Deadzone, 1f);
        }

        /// <summary>Said in the plugin's startup line, so the file and the log agree.</summary>
        internal static string StrengthText() => StrengthValue().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Harmony postfix on the game's `InputHandler.MouseLook`, the callback the mouse's look
        /// action calls. It raises the arrow keys' vector after the mouse raised its own, so the
        /// keyboard is the last thing on `lookInput` when the game turns the aim; on a frame with
        /// no arrow held it raises nothing, which is what leaves the mouse and the gamepad stick
        /// aiming exactly as they ship.
        /// </summary>
        internal static void MouseLookPostfix()
        {
            try
            {
                _lookCalls++;
                // Said once, because whether this patch runs at all is the difference between a
                // key that was never sent and a seam that is never reached.
                if (!_saidFirstLook)
                {
                    _saidFirstLook = true;
                    Log("aim keys: the game's mouse-look callback is patched - the arrow keys are " +
                        "added to the look input it raises");
                }

                var v = ArrowVector();
                if (v != Vector2.zero)
                {
                    Invoke(v);
                    return;
                }

                // The stream ended and the game's `lookInput` still holds the last arrow vector:
                // say zero here too, on the frame the mouse said its own vector, so the aim is
                // stopped on the read that follows rather than a frame later.
                if (_pendingZero > 0)
                {
                    _pendingZero = 0;
                    Invoke(Vector2.zero);
                }
            }
            catch (Exception e)
            {
                // Never let a postfix take the game's input callback down with it.
                SayRaisedFailed(e.Message);
                _steering = false;
                _wasSteering = false;
            }
        }

        // The failure of the raise, said once rather than every frame. Both of this class's
        // catches sit on a seam the game calls every frame - MouseLook and the frame loop - so a
        // failure that repeats wrote a line per frame: measured on a build with no
        // Dgm.QuickChatWheelUI, 33,151 identical lines and an 8.3 MB LogOutput.log in one
        // session, and the arrows raised nothing through all of it.
        //
        // So the first of each kind of failure is said, a repetition is counted in silence and
        // said once every RepetitionEvery of them - a failure still going a minute later is worth
        // another line, a failure said 60 times a second is not - and the count rides on whichever
        // sentence comes next when the failure changes.
        private const int RepetitionEvery = 600;
        private static string _raisedWhy = "";
        private static int _raisedCount;

        private static void SayRaisedFailed(string why)
        {
            why = string.IsNullOrEmpty(why) ? "no message" : why;
            if (why == _raisedWhy)
            {
                _raisedCount++;
                if (_raisedCount % RepetitionEvery == 0)
                    Log($"aim keys: the look input still cannot be raised ({why}) - {_raisedCount} times " +
                        "so far, and one line every " + RepetitionEvery + " of them rather than one a frame");
                return;
            }

            if (_raisedCount > 1)
                Log($"aim keys: that last failure had happened {_raisedCount} times, so only the first of " +
                    "it and one line every " + RepetitionEvery + " were said");
            _raisedWhy = why;
            _raisedCount = 1;
            Log($"aim keys: the look input could not be raised ({why}); the mouse and " +
                "the stick still aim as they ship");
        }

        /// <summary>
        /// Raise the arrow keys' vector on the plugin's own frame, so a held arrow is a stream on
        /// every frame and not only on the frames the mouse happens to move on. Called from
        /// ScriptedThrow.Update through Tick.
        /// </summary>
        private static void Raise()
        {
            var v = ArrowVector();
            if (v != Vector2.zero)
            {
                Invoke(v);
                _lastLook = v;
                _pendingZero = 0;
            }
            else if (_wasSteering)
            {
                // The stream ends: lookInput goes to zero and the game stops turning the aim,
                // exactly as it does when the mouse stops moving. The postfix says it again on
                // the next frame, and Tick says it while the aim is still going the arrow's way,
                // because this frame may run after `PlayerInput.Update` read the old vector.
                Invoke(Vector2.zero);
                _pendingZero = MaxStopSays;
            }

            _wasSteering = _steering;
        }

        // Cached for the frame: the postfix and the frame loop ask in the same frame and the
        // game's gate is a handful of static reads that need only be asked once.
        private static int _arrowFrame = -1;
        private static Vector2 _arrow;

        /// <summary>The arrow keys' look vector this frame - zero when no arrow is down, when the
        /// game says the mouse is not aiming, or when the switch is off.</summary>
        private static Vector2 ArrowVector()
        {
            var frame = Time.frameCount;
            if (frame != _arrowFrame)
            {
                _arrowFrame = frame;
                _arrow = ReadArrow();
            }
            return _arrow;
        }

        private static Vector2 ReadArrow()
        {
            if (Enabled == null || !Enabled.Value)
            {
                // Switched off with a key still down: the last vector is still on the game's
                // lookInput, and `PlayerInput.Update` turns the aim on whatever is there. Say
                // zero once, the word the game's own mouse uses when the pointer reaches the
                // screen's edge, rather than leave an aim turning with nothing holding it.
                _steering = false;
                if (_wasSteering) Invoke(Vector2.zero);
                _wasSteering = false;
                _pendingZero = 0;
                return Vector2.zero;
            }

            var kb = Keyboard.current;
            if (kb == null)
            {
                _steering = false;
                _wasSteering = false;
                _pendingZero = 0;
                return Vector2.zero;
            }

            // isPressed is the hold; wasPressedThisFrame catches a press that began and
            // ended between two frames, which the game's own stream would have caught as a
            // delta. Pressed and released inside one frame steers for that frame and the
            // zero above stops it on the next.
            float x = Axis(kb.rightArrowKey, kb.leftArrowKey);
            float y = Axis(kb.upArrowKey, kb.downArrowKey);
            var pressed = x != 0f || y != 0f;

            // The mouse's own gate: `InputHandler.MouseLook` raises nothing while a
            // transition screen, a course introduction, the action wheel, a menu or the
            // game's InputDisabled flag has the screen. The arrows are that mouse's aim, so
            // they stand back on the same words.
            var blocked = pressed && GameBlocksAim();
            _steering = pressed && !blocked;

            // Said once, because whether the arrow keys do anything at all is the question
            // a person asks first, and this is the one place that knows the answer: the key,
            // what the game's gate said, and whether the game's event is there to raise.
            if (!_saidFirstPress && pressed)
            {
                _saidFirstPress = true;
                Log($"aim keys: first arrow press - {(blocked ? "the game says the mouse is not aiming right now, so nothing was raised"
                                                              : "raising the game's own look input")} " +
                    $"with ({x:0.00}, {y:0.00}) at push {StrengthValue():0.00}; the game's gate reads " +
                    $"transition {Gate(TransitionScreen.IsCurrentlyShowing())}, course introduction " +
                    $"{Gate(CourseIntroduction.IsShowing)}, action wheel {WheelGateText()}, " +
                    $"input disabled {Gate(InputHandler.InputDisabled)}");
            }

            if (!_steering) return Vector2.zero;
            var s = StrengthValue();
            return new Vector2(x * s, y * s);
        }

        /// <summary>Raise the game's own look event. The one thing this class hands the game.</summary>
        private static void Invoke(Vector2 look)
        {
            var ev = InputHandler.onLeftStickInputChanged;
            if (ev == null) return;
            ev.Invoke(look);
        }

        private static bool _saidFirstPress;

        // ---- the action wheel's gate, and the only place that names its type ----
        //
        // `Dgm.QuickChatWheelUI` is this build's wheel surface (the 2026-12-16 game has no
        // `Dgm.ActionWheelUI`), and not every build has it. A type a method names but cannot
        // load makes that method uncompilable, and the TypeLoadException is thrown where it is
        // *called* - the try inside the uncompilable method never gets to run. Measured on a
        // build with no such type: the arrow vector threw on every frame, so the arrows raised
        // nothing and never said why, and the two catches - which are on seams the game calls
        // every frame - wrote a line each frame instead.
        //
        // So the read is alone in ReadWheelGate, its caller ProbeWheelGate catches what that
        // method cannot compile, and everything downstream reads the cached answer. An unread
        // gate is not a reason to stop the aim, which is the rule GameBlocksAim already used.
        private static bool? _wheelOpen;
        private static string _wheelWhy = "";
        private static bool _wheelTried;
        private static bool _wheelSaid;

        /// <summary>The one method in this file that names the wheel's type. It is small on
        /// purpose: everything that must survive its absence lives outside it.</summary>
        private static void ReadWheelGate()
        {
            if (_wheelTried) return;
            _wheelTried = true;
            try { _wheelOpen = QuickChatWheelUI.IsAnyOpen; }
            catch (Exception e) { _wheelWhy = e.Message; }
        }

        /// <summary>Ask the wheel's gate once, on the frame loop, and say a failure once. This is
        /// the caller that catches what ReadWheelGate cannot compile, so the exception is caught
        /// here rather than 30 lines down in a method whose own try never runs.</summary>
        private static void ProbeWheelGate()
        {
            try { ReadWheelGate(); }
            catch (Exception e) { _wheelTried = true; _wheelWhy = e.Message; }

            if (_wheelWhy.Length == 0 || _wheelSaid) return;
            _wheelSaid = true;
            Log($"aim keys: the action wheel's gate could not be read on this build ({_wheelWhy}); it " +
                "is taken as clear, so the arrows aim as they ship and the other four gates still read");
        }

        /// <summary>What the first-press line says about the wheel's gate.</summary>
        private static string WheelGateText()
        {
            if (_wheelWhy.Length > 0) return "not read on this build";
            if (_wheelOpen == null) return "not read yet";
            return Gate(_wheelOpen.Value);
        }

        // How many times the game's mouse-look callback has run, and whether it has been said.
        private static int _lookCalls;
        private static bool _saidFirstLook;

        // The test mode's one line: whether the keyboard is there and whether the game's own
        // mouse-look seam runs, which is what a test run wants before it blames a key.
        private static bool _saidTestMode;
        private static string Gate(bool blocked) => blocked ? "blocking" : "clear";

        private static float Axis(UnityEngine.InputSystem.Controls.KeyControl positive,
                                  UnityEngine.InputSystem.Controls.KeyControl negative)
        {
            var p = positive.isPressed || positive.wasPressedThisFrame;
            var n = negative.isPressed || negative.wasPressedThisFrame;
            if (p && n) return 0f;      // both arrows are the mouse sitting still
            return p ? 1f : (n ? -1f : 0f);
        }

        // The game's own words for "the mouse is not aiming right now"; see GameBlocksAim. They
        // are read only while an arrow is held, so a frame with no arrow held asks the game for
        // nothing.

        /// <summary>The mouse's gate, read from the game: true when the game has the screen and
        /// the mouse is not aiming. Only called while an arrow is held.</summary>
        private static bool GameBlocksAim()
        {
            try
            {
                // The five words `InputHandler.IsNormalPlayerInputDisabled` answers with, read
                // off the game's own statics in the game's own order. That method cannot be
                // called from here: the proxy assembly gives its only overload a CallbackContext,
                // which a plugin has no way to build - and it is the game's own conditions that
                // are wanted, not a guess at them.
                if (TransitionScreen.IsCurrentlyShowing()) return true;
                if (CourseIntroduction.IsShowing) return true;
                // The wheel's own reading, cached by ProbeWheelGate: a build with no wheel surface
                // has no answer here, and no answer is not a reason to stop the aim.
                if (_wheelOpen == true) return true;
                if (DGMMenuManager.Exists)
                {
                    var menu = DGMMenuManager.Instance.GetCurrentMenuType();
                    if (menu == EMenuType.ResultScreen || menu == EMenuType.InGamePause) return true;
                }
                return InputHandler.InputDisabled;
            }
            catch (Exception)
            {
                // An unread gate is not a reason to stop the aim: the state gate on the game's
                // own listener is what decides what the vector does to.
                return false;
            }
        }

        /// <summary>
        /// The frame loop's turn: raise the arrow keys' stream, then read what the aim turned to -
        /// a log line when it has moved enough to be worth one. The screen no longer carries the
        /// arrows' turn; the throw's launch line carries it as `aimkeys=`. It reads the aim holder
        /// and writes nothing to it.
        /// </summary>
        internal static void Tick(PlayerBehaviour p, float dt)
        {
            // The stream first, and whatever else this frame can say: a frame with no player to
            // measure, or with the switch gone off, is still a frame a key came up on, and the
            // zero that stops the aim has to be said on it.
            ProbeWheelGate();

            try { Raise(); }
            catch (Exception e)
            {
                SayRaisedFailed(e.Message);
                _steering = false;
                _wasSteering = false;
            }

            if (Enabled == null || !Enabled.Value || p == null)
            {
                _anchorPitch = float.NaN;
                _anchorAzimuth = float.NaN;
                _lastLoggedDeg = 0f;
                _prevPitchDelta = 0f;
                _prevTurnDelta = 0f;
                return;
            }

            try
            {
                // The two states the game releases a disc from - the same pair the aim is read
                // in for the release record, and the same pair a Tech Disc throw releases into.
                // Outside them the game owns that transform: it turns it over the throw and points
                // it at the basket for the next lie, so an aim measured there belongs to no shot.
                var lining = p.playerState == PlayerState.ReadyToThrow ||
                             p.playerState == PlayerState.RunupOngoing;
                if (!lining)
                {
                    // The game is re-aiming, or a disc is flying: the arrow keys' turn ends
                    // with the shot it was taken for, and the anchor goes with it. The stop is
                    // not chased through here either - the aim moving over a throw is the
                    // game's own turn, and the net answers only a movement still going the
                    // released key's way while a shot is being lined up.
                    _anchorPitch = float.NaN;
                    _anchorAzimuth = float.NaN;
                    _lastLoggedDeg = 0f;
                    _pendingZero = 0;
                    _lastLook = Vector2.zero;
                    _prevPitchDelta = 0f;
                    _prevTurnDelta = 0f;
                    return;
                }

                var holder = p.GetAimHolder();
                if (holder == null) return;
                var fwd = holder.forward;
                var pitch = (float)AngleProjection.ElevationDeg(fwd.x, fwd.y, fwd.z);
                var azimuth = (float)AngleProjection.AzimuthDeg(fwd.x, fwd.y, fwd.z);
                if (float.IsNaN(pitch) || float.IsNaN(azimuth)) return;

                if (float.IsNaN(_anchorPitch))
                {
                    _anchorPitch = pitch;
                    _anchorAzimuth = azimuth;
                    _lastLoggedDeg = 0f;
                }

                var pitchDelta = pitch - _anchorPitch;
                var turnDelta = (float)AngleProjection.TurnDeg(_anchorAzimuth, azimuth);

                if (!_steering && Math.Abs(pitchDelta) < NoTurnDeg && Math.Abs(turnDelta) < NoTurnDeg)
                {
                    // Nothing is being steered and the aim is where the game put it: the anchor
                    // follows the game, so a mouse move between two presses is absorbed and the
                    // number says what this shot's arrows turned, not what the hole did.
                    _anchorPitch = pitch;
                    _anchorAzimuth = azimuth;
                    pitchDelta = 0f;
                    turnDelta = 0f;
                }

                // The aim is still going after the arrow came up: that is the vector the game is
                // still holding, not somebody's mouse, so say zero until it stops. The movement
                // is read frame to frame because the whole turn above is the arrow's own doing.
                if (_pendingZero > 0 && !_steering)
                {
                    var goingOurs = StillGoing(pitchDelta - _prevPitchDelta, turnDelta - _prevTurnDelta);
                    if (goingOurs)
                    {
                        Invoke(Vector2.zero);
                        _pendingZero--;
                    }
                    else
                    {
                        _pendingZero = 0;
                        _lastLook = Vector2.zero;
                    }
                }

                _prevPitchDelta = pitchDelta;
                _prevTurnDelta = turnDelta;

                if (UiModeOn != null && UiModeOn() && !_saidTestMode)
                {
                    _saidTestMode = true;
                    var kb = Keyboard.current;
                    Log($"aim keys: the UI driver's test mode is on, so what the arrow keys read " +
                        $"is said here once: switch {(Enabled != null && Enabled.Value ? "on" : "off")}, " +
                        $"push {StrengthText()}, keyboard {(kb == null ? "absent" : "present")}, " +
                        $"the game's mouse look has raised {_lookCalls} times" +
                        (_lookCalls == 0 ? " (this build does not aim with the mouse, so the arrows " +
                                          "are the ones raising that look input)" : ""));
                }

                var moved = Math.Max(Math.Abs(pitchDelta), Math.Abs(turnDelta));
                if (Math.Abs(moved - _lastLoggedDeg) >= LogEveryDeg)
                {
                    _lastLoggedDeg = moved;
                    if (moved < NoTurnDeg)
                        Log($"aim keys: the aim is back where the game pointed it " +
                            $"({pitch:0.0} up, {azimuth:0.0} azimuth) - the arrows are turned off");
                    else
                        Log($"aim keys: the aim is {Signed(pitchDelta)} degrees up and " +
                            $"{Signed(turnDelta)} degrees {(turnDelta >= 0f ? "right" : "left")} of where the game " +
                            $"pointed it - {pitch:0.0} degrees above level at azimuth {azimuth:0.0}, and that is " +
                            "the direction the disc leaves along");
                }
            }
            catch (Exception e)
            {
                Log($"aim keys: the aim could not be read ({e.Message}); a turn of the aim is " +
                    "said in the log line only");
            }
        }

        /// <summary>Whether this frame's movement is the arrow's turn still going - the aim
        /// moving the way the last raised vector pointed. Anything else is the mouse or the
        /// game re-aiming, and the arrows have no business answering it with a zero.</summary>
        private static bool StillGoing(float dPitch, float dTurn)
        {
            if (Math.Abs(dPitch) < NoTurnDeg && Math.Abs(dTurn) < NoTurnDeg) return false;
            if (dPitch > 0f && _lastLook.y > 0f) return true;
            if (dPitch < 0f && _lastLook.y < 0f) return true;
            if (dTurn > 0f && _lastLook.x > 0f) return true;
            return dTurn < 0f && _lastLook.x < 0f;
        }

        /// <summary>
        /// The aim this disc was released along, measured against the aim the game held: said in
        /// the throw's launch line, so a row of the calibration record says how much of the
        /// launch angle and which azimuth came from the keyboard. Called from the
        /// PlayerBehaviour.ThrowDisc hook with the vector the game itself handed over - the one
        /// aim that survives a throw.
        /// </summary>
        internal static void NoteRelease(Vector3 dir)
        {
            _releasePitch = float.NaN;
            _releaseTurn = float.NaN;
            if (Enabled == null || !Enabled.Value) return;
            if (float.IsNaN(_anchorPitch)) return;
            var pitch = (float)AngleProjection.ElevationDeg(dir.x, dir.y, dir.z);
            var azimuth = (float)AngleProjection.AzimuthDeg(dir.x, dir.y, dir.z);
            if (float.IsNaN(pitch) || float.IsNaN(azimuth)) return;

            var pitchDelta = pitch - _anchorPitch;
            var turnDelta = (float)AngleProjection.TurnDeg(_anchorAzimuth, azimuth);
            if (Math.Abs(pitchDelta) < NoTurnDeg && Math.Abs(turnDelta) < NoTurnDeg) return;

            _releasePitch = pitchDelta;
            _releaseTurn = turnDelta;
        }

        /// <summary>The launch line's `aimkeys=` value, or null when the arrows turned nothing:
        /// a throw nobody steered says nothing about steering.</summary>
        internal static string ReleaseText()
        {
            var parts = new System.Collections.Generic.List<string>();
            if (!float.IsNaN(_releasePitch)) parts.Add($"{Signed(_releasePitch)} up");
            if (!float.IsNaN(_releaseTurn))
                parts.Add($"{Signed(_releaseTurn)} {(_releaseTurn >= 0f ? "right" : "left")}");
            if (parts.Count == 0) return null;
            return string.Join(", ", parts) + " of the aim the game pointed";
        }

        private static string Signed(float deg) =>
            deg.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture);

        private static void Log(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogInfo(line);
        }
    }
}
