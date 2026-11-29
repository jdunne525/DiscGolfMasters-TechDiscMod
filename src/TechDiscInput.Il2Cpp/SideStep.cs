// SideStep.cs - the mod's own side step: one tap of Z or X slides the player one step
// to the left or right of the aim they are holding, over a few tenths of a second, and
// leaves them standing there. The throw that follows - yours, or a Tech Disc throw that
// AutoThrow releases - leaves from wherever that step actually put you.
//
// The game's own lean-out is a hold. Its bindings read a control held while the move
// happens (the mouse's middle button with a sideways move, the gamepad's left trigger or
// the left stick pushed sideways - InputActions map actions LeanOutLeft / LeanOutRight),
// and PlayerInput's own state is a mode that is switched on and off again
// (OnXStepModeChanged(active, snapToPosition), xStepModeChangedEvent, PowerBarUI.OnXStepChanged).
// Nothing is keyboard-bound to it, and a Tech Disc throw arrives over the network while
// nobody is at the keyboard at all - so holding a key to keep a position was never going
// to be how this round is played. What this class does instead:
//
//   * one press = one step, and the step is taken gradually (SideStepSeconds) rather than as
//     a jump, so the player walks the step rather than appearing at the end of it;
//   * the step stays put, and it is *held*: the player stays where it landed through the
//     throw and the flight after it, until the game moves them itself - to the next lie, a
//     re-throw, a restarted hole - which takes the shift back to 0 because it belonged to
//     that lie. Whether the game has done that is read from its own numbers (the lie's
//     distance to the basket, the throw count) *and* from the player being off the spot the
//     mod left them on: those numbers also move a frame or two late, and one of them flips
//     on a centimetre, and either read alone dropped a step the player was still standing on.
//   * pressing the other key steps back, and one key (Backspace) walks back to the lie the
//     game put you at, gradually, rather than snapping;
//   * one step is about a metre, and Controls.SideStepMaxM (1 m by default) is the reach of
//     the control either way: a press past it says so rather than walking further;
//   * everything said is measured from where the player really stands, not from what was
//     asked for, and a step the game genuinely refuses is said as refused.
//
// Holding is not a nicety - it is the whole of the control, because the game takes the
// player back to where it put them. PlayerInput.Update calls UpdatePlayerPositionOnTeepad
// every frame while the player stands within 2 m of the tee pad (PlayerBehaviour
// .IsPositionAtTheTeepad), and that walks the player towards the pad's own spot at
// Time.deltaTime * 1f - one metre a second. Measured in play: Z stepped 1 m, the player
// stood there for the length of the step, and was back at the lie inside a second, and the
// throw that followed logged the lie rather than the step. Two things answer it, and both
// are here:
//
//   * TeepadPrefix is a Harmony prefix on that private method: while the mod holds a
//     position the walk-back is skipped, so the game's tee-pad rule is not fought frame on
//     frame. It runs untouched when nothing is held, which is what leaves the game's own
//     lean-out (its triggers, its middle button) working;
//   * Tick puts the player back on the spot they stepped to on every frame it is standing
//     there, so no other rule of the game's quietly re-centres them either. It writes only
//     when the player has drifted off that spot, and it gives up - and says so - if the game
//     keeps taking them back harder than a frame's drag can explain.
//
// Left and right mean what they mean on the screen: the player's right is the aim's right, so
// the step goes sideways to the line you are throwing along and the aim itself is not touched.
// The aim is only ever read (the game owns that transform - see the long note in Plugin.cs
// about why a pitch written into it is not an aim), and moving the player moves the aim holder
// with it, which is what keeps the aim pointed the same way while the disc leaves from a
// different spot.
//
// The move goes through the game's own public seam, PlayerBehaviour.TeleportPlayer, so
// whatever that keeps in step - the position event the game publishes, whatever reads it -
// stays in step. Setting the transform is the fallback if a later build has no such method.
//
// Nothing here decides anything about a throw. It moves a standing player, and only while the
// game is ReadyToThrow: a player mid-swing, mid-flight or walking to a lie is the game's own,
// and a step that was still sliding when the disc left simply stops where it stopped.
// While the game's own lean-out is active (InputHandler.IsSidestepActive) the mod releases
// its step and lets that control have the position, because the person is moving the player
// by hand at that moment.
// Controls.SideStep is the switch; with it off these keys do nothing at all, the hold is off,
// and the game's own lean-out controls are the only ones in the game.

using BepInEx.Configuration;
using Dgm;
using System;
using UnityEngine;

namespace TechDiscInput
{
    internal static class SideStep
    {
        // Handed to it by TechDiscInputPlugin.Load; it reads them, and it is what makes the
        // keys do nothing when the switch is off.
        internal static ConfigEntry<bool> Enabled;
        /// How far one press asks to move, in Unity's metres (1 m is 3.3 ft).
        internal static ConfigEntry<float> StepM;
        /// How long the step takes. It is the difference between a step and a jump.
        internal static ConfigEntry<float> Seconds;
        /// How far from the lie the mod will hold the player at all, in either direction.
        /// 1 m by default: the control is a step to one side, not a walk away from the lie.
        internal static ConfigEntry<float> MaxM;

        // Where the game put the player (the anchor: the lie), the shift the player is
        // actually on, and the shift a step in flight is heading for. Only x and z matter: the
        // player's own height is theirs, and a step is sideways along the ground.
        private static Vector3 _anchor;
        private static Vector3 _shift;
        private static bool _haveAnchor;

        // The step in flight: from _slideFrom to _slideTarget over Seconds seconds.
        private static Vector3 _slideFrom, _slideTarget;
        private static bool _sliding;
        private static float _slideT;

        // True once the player has stood at a lie with the keys in use, which is what makes
        // the release line say "sidestep none" rather than say nothing at all.
        private static bool _haveStanding;

        // The step the mod wants the player standing on, and whether it is being held this
        // frame. _holding outlives a frame - it is the mod's intent, and it survives a throw
        // and a flight, because the step belongs to the lie - while _heldFrame is only true on
        // the frames the player is standing at that lie, which is what the tee-pad patch
        // reads: during a runup or a flight the game owns the player and its own position
        // rules must run untouched.
        private static bool _holding;
        private static bool _heldFrame;
        // Frames in a row the game has put the player further off the held spot than a frame's
        // drag can account for. Enough of them and the step is released rather than fought.
        private static int _resist;

        // A player further than this from the lie, sideways, is the game having moved them to
        // another lie rather than a step or a clamp. A throw's own animation moves the
        // character about this much (measured: 1.52 m by the time DiscBehaviour.Throw had run),
        // which is why it is generous - and why the comparison below is only made while the
        // player is standing, not during a throw.
        private const float LieChangeM = 0.8f;
        // The game's own answer to a move we asked for is this far from what we asked: a clamp
        // or a nudge rather than a lagging frame.
        private const float OverrideM = 0.15f;
        // Below this the player is where the mod left them. The tee pad's walk-back moves the
        // player Time.deltaTime * 1f per frame (0.016 m at 60 fps), so a step held against it
        // is re-asserted well below OverrideM and never reads as the game having moved them.
        private const float DragM = 0.01f;
        // About a sixth of a second of real resistance before the step is released.
        private const int ResistFrames = 10;
        // Below this the shift is nothing: a rounding, a step undone.
        private const float NoShiftM = 0.05f;
        private const float FtPerM = 3.28084f;

        /// The line the status box prints, or null when there is nothing to say. StatusHud
        /// reads it; it is written here, on the frame loop that knows the player.
        internal static string HudLine;

        private static float StepValue() => StepM == null ? 1f : Math.Max(0.05f, StepM.Value);
        private static float SecondsValue() => Seconds == null ? 0.45f : Math.Max(0.05f, Seconds.Value);
        private static float MaxValue() => MaxM == null ? 1f : Math.Max(0.05f, MaxM.Value);

        /// <summary>
        /// Standing at a lie with a shot being lined up - the one state a step belongs to.
        /// RunupOngoing is deliberately not in it: the runup moves the player along its own
        /// sequence, and a step taken during it would fight that.
        /// </summary>
        private static bool Standing(PlayerBehaviour p)
        {
            try { return p != null && p.playerState == PlayerState.ReadyToThrow; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// The game's own lean-out is driving the player - the left and right triggers, the
        /// middle mouse button with a sideways move, the stick. It is a hold the person is
        /// pressing, so while it is on the mod stands back: its step is released, its hold is
        /// off, and the game's position rules run as they ship. Said so that the log says the
        /// step went away because a hand took over, not because the game re-centred it.
        /// </summary>
        private static bool GameLeans()
        {
            try { return InputHandler.IsSidestepActive(); }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Harmony prefix on the game's private PlayerInput.UpdatePlayerPositionOnTeepad, the
        /// frame rule that walks a player standing near the tee pad back to the pad's own spot
        /// at 1 m per second. Returning false skips it, and that is done only on the frames the
        /// mod is holding a stepped position at the lie it is holding it from; every other frame
        /// - no step, a runup, a flight, the game's own lean-out - the method runs as shipped.
        /// </summary>
        internal static bool TeepadPrefix() => !_heldFrame;

        /// <summary>
        /// The player's right, flattened to the ground: the direction a step goes for a press
        /// of X. It is the aim's right - the same Cross(up, forward) the drift line uses to say
        /// which side a disc curved to - so "right" means the same in both places. The aim
        /// holder is read, never written; if this build cannot answer with it, the line to the
        /// basket is the fall-back, which is the same sideways direction for any shot at the
        /// basket.
        /// </summary>
        private static bool RightOf(PlayerBehaviour p, out Vector3 right)
        {
            right = Vector3.zero;
            if (p == null) return false;

            Vector3 fwd = Vector3.zero;
            try
            {
                var holder = p.GetAimHolder();
                if (holder != null) fwd = holder.forward;
            }
            catch (Exception) { fwd = Vector3.zero; }

            if (fwd.sqrMagnitude < 1e-6f)
            {
                try { fwd = p.GetDirectionToBasket(); }
                catch (Exception) { fwd = Vector3.zero; }
            }

            var flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude < 1e-6f) return false;
            right = Vector3.Cross(Vector3.up, flat.normalized);
            return right.sqrMagnitude > 1e-6f;
        }

        /// <summary>
        /// Ask for one step: dir -1 left, +1 right, as the person sees it. It is queued as a
        /// slide from where the player stands now to the new spot, so a second press before the
        /// first step lands keeps walking rather than teleporting, and a press of the other key
        /// walks back. Where the step actually lands is decided by Tick, which reads the player
        /// back: the game can and does keep them closer than this asked.
        /// </summary>
        internal static void Step(PlayerBehaviour p, int dir)
        {
            if (Enabled == null || !Enabled.Value) return;
            // Nothing is said with no player: a press in a menu is not a side step.
            if (p == null || !Standing(p)) return;

            if (!RightOf(p, out var right))
            {
                Log("side step: the aim could not be read, so there is no left or right to step to");
                return;
            }

            var pos = Position(p);
            if (!_haveAnchor) { _anchor = pos; _shift = Vector3.zero; _haveAnchor = true; }

            // A step that is still sliding is extended from where it is heading, not from
            // where the player is: two quick presses walk two steps, they do not cancel.
            var from = _sliding ? _slideTarget : _shift;
            float step = StepValue();
            var side = step * (dir >= 0 ? 1f : -1f);
            var want = from + right * side;

            var max = MaxValue();
            var flat = new Vector3(want.x, 0f, want.z);
            bool limited = flat.magnitude > max;
            if (limited) want = flat.normalized * Math.Min(flat.magnitude, max);

            var move = new Vector3(want.x - from.x, 0f, want.z - from.z);
            if (move.magnitude < NoShiftM)
            {
                var at = new Vector3(from.x, 0f, from.z).magnitude;
                Log($"side step: {(dir >= 0 ? "right" : "left")} is not available - the player is already " +
                    $"{at:0.##} m ({at * FtPerM:0.#} ft) from the lie and Controls.SideStepMaxM is " +
                    $"{max:0.##} m ({max * FtPerM:0.#} ft)");
                return;
            }

            _slideFrom = _shift;
            _slideTarget = want;
            _slideT = 0f;
            _sliding = true;
            // From here the mod wants the player on the spot the step is heading for, and
            // holds them there once it lands.
            _holding = true;
            _resist = 0;

            var to = new Vector3(want.x, 0f, want.z).magnitude;
            Log($"side step: {(dir >= 0 ? "right" : "left")} {step:0.##} m ({step * FtPerM:0.#} ft), " +
                $"taken over {SecondsValue():0.00} s, asking for {to:0.##} m ({to * FtPerM:0.#} ft) from the lie" +
                (limited ? $" - that is the limit, Controls.SideStepMaxM {max:0.##} m" : ""));
        }

        /// <summary>
        /// Walk back to where the game put the player, gradually, the same way a step is taken.
        /// With no shift on the player it says so rather than pretending to move.
        /// </summary>
        internal static void Back(PlayerBehaviour p)
        {
            if (Enabled == null || !Enabled.Value) return;
            if (p == null || !Standing(p)) return;

            var from = new Vector3(_shift.x, 0f, _shift.z).magnitude;
            if (!_haveAnchor || (from < NoShiftM && !_sliding))
            {
                Log("side step: the player is where the game put them, so there is nothing to walk back");
                return;
            }

            _slideFrom = _shift;
            _slideTarget = Vector3.zero;
            _slideT = 0f;
            _sliding = true;
            // Walking back is the end of the step: nothing is held once they are on the lie,
            // and the game's own position rules are the player's again.
            _holding = false;
            _resist = 0;
            Log($"side step: back to the lie, {from:0.##} m ({from * FtPerM:0.#} ft), " +
                $"taken over {SecondsValue():0.00} s");
        }

        /// <summary>
        /// The frame loop the plugin already has: keep the slide moving, and keep everything
        /// this class says measured from where the player actually stands. Called every frame
        /// with the player Unity has in the scene, which may be none.
        /// </summary>
        internal static void Tick(PlayerBehaviour p, float dt)
        {
            if (Enabled == null || !Enabled.Value || p == null)
            {
                HudLine = null;
                _sliding = false;
                _holding = false;
                _heldFrame = false;
                _resist = 0;
                _shift = Vector3.zero;
                _haveAnchor = false;
                _haveStanding = false;
                _lieDist = -1;
                _throws = -1;
                return;
            }

            var pos = Position(p);

            // Standing at a lie with a shot being lined up is the only state this class acts
            // in. Mid-swing, mid-flight or walking to a lie, the game owns the player: nothing
            // is compared and nothing is moved there, because a throw's own animation walks the
            // character about a metre and reading that as "the game moved the player" would drop
            // a step that is still wanted for the next shot.
            if (!Standing(p))
            {
                // A step still sliding when the game threw stops where it stopped: the disc
                // leaves from there, and the shift stands at that. The step itself is kept - it
                // belongs to this lie, and the release line and ApplyToThrow both read it after
                // the game has taken the throw - but nothing is held on these frames, so the
                // game's own position rules, the tee pad's walk-back among them, run untouched
                // through a runup, a swing and a flight.
                _sliding = false;
                _heldFrame = false;
                HudLine = null;
                return;
            }

            _haveStanding = true;

            if (!_haveAnchor)
            {
                _anchor = pos;
                _shift = Vector3.zero;
                _haveAnchor = true;
                _holding = false;
                _heldFrame = false;
                StampLie(p);
                // Said once per lie, because it is the number the throw's own start is compared
                // with: without it, "the player stands 2 m right of the lie" has nothing beside
                // it to check against.
                Log($"side step: the lie is at ({_anchor.x:0.0}, {_anchor.y:0.0}, {_anchor.z:0.0}) - " +
                    "a step starts from here");
            }
            else if (GameLeans())
            {
                // A hand is moving the player with the game's own lean-out. The mod's step is
                // released - that control is a hold the game walks back when it is let go, and
                // fighting it would be the mod over the person, not the other way round - and
                // the reading follows where they went, so the next press starts from there.
                if (_holding || _sliding)
                    Log("side step: the game's own lean-out has the player, so the mod's step is " +
                        "released - the next press starts from where they stand");
                _sliding = false;
                _holding = false;
                _heldFrame = false;
                _resist = 0;
                _shift = Measured(pos);
                StampLie(p);
            }
            else if (_sliding)
            {
                // A step being walked is held from the first frame: the tee pad's walk-back
                // would otherwise pull against it the whole 0.45 s.
                _heldFrame = true;
                _slideT += dt;
                float k = Mathf.Clamp01(_slideT / SecondsValue());
                float s = k * k * (3f - 2f * k);       // ease in and out, not a straight run
                var ask = Vector3.Lerp(_slideFrom, _slideTarget, s);
                Move(p, new Vector3(_anchor.x + ask.x, pos.y, _anchor.z + ask.z));

                // Read the player back rather than trusting the ask: the game has its own say
                // over where a player may stand.
                _shift = Measured(pos);

                if (k >= 1f)
                {
                    _sliding = false;
                    var at = Position(p);
                    _shift = Measured(at);
                    var len = new Vector3(_shift.x, 0f, _shift.z).magnitude;
                    var asked = new Vector3(_slideTarget.x, 0f, _slideTarget.z).magnitude;
                    var along = AlongAim(p, _shift);
                    _resist = 0;
                    // Whatever the player is actually standing on is now the spot the mod
                    // holds them on - including a step the game shortened, and including a
                    // walk back to the lie, which leaves nothing to hold.
                    _holding = len >= NoShiftM;

                    if (len < NoShiftM)
                        Log($"side step: the player is back on the lie at " +
                            $"({at.x:0.0}, {at.y:0.0}, {at.z:0.0}) - nothing is held there, so the game's " +
                            "own position rules have them again");
                    else if (Math.Abs(asked - len) > OverrideM)
                        Log($"side step: the game kept the player at {len:0.##} m ({len * FtPerM:0.#} ft) from " +
                            $"this lie, not {asked:0.##} m ({asked * FtPerM:0.#} ft) - it does not let them stand " +
                            $"that far from it, so the next step starts from here. " +
                            $"at ({at.x:0.0}, {at.y:0.0}, {at.z:0.0}), and they are held there");
                    else
                        Log($"side step: the player stands {len:0.##} m ({len * FtPerM:0.#} ft) from the lie, " +
                            (float.IsNaN(along) ? "with the aim unread to say which side"
                                                : $"{Signed(along)} m from the line being thrown ({(along >= 0f ? "right" : "left")} of it)") +
                            $", at ({at.x:0.0}, {at.y:0.0}, {at.z:0.0}), and is held there - the throw leaves from here");
                }
            }
            else
            {
                var measured = Measured(pos);
                var where = _anchor + _shift;
                double d = DistXZ(pos, where);
                var len = new Vector3(measured.x, 0f, measured.z).magnitude;
                var wanted = new Vector3(_shift.x, 0f, _shift.z).magnitude;

                int lieNow = LieDistanceToBasket(p);
                int throwsNow = ThrowCount(p);
                bool signalled = (lieNow >= 0 && _lieDist >= 0 && lieNow != _lieDist) ||
                                 (throwsNow >= 0 && _throws >= 0 && throwsNow != _throws);
                // A signal from the game's own numbers is only a relocation when the player is
                // not standing where the mod left them. Measured on Canon Park 2: the throw
                // count and the ceil'd lie-to-basket distance both move a frame or two after
                // the game has relocated the player, and the distance is CeilToInt, so a basket
                // settling by a centimetre flips it - either one read on its own dropped a step
                // the player was still standing on, at the very spot they were stepped to.
                bool relocated = d > LieChangeM || (signalled && d > OverrideM);

                if (relocated)
                {
                    // The game's own lie moved: the next lie, back to the tee, a re-throw, a
                    // restarted hole. The shift belonged to the lie it was taken from, so it
                    // goes with that lie. The game's own numbers say this rather than a
                    // distance alone, because the mod now moves the player itself and a
                    // distance could not tell the two apart - and the numbers alone would drop
                    // a step that is still stood on.
                    Log($"side step: the game has moved the player to its own lie at " +
                        $"({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}) - the step is dropped and the next " +
                        "one starts from here");
                    _anchor = pos;
                    _shift = Vector3.zero;
                    _holding = false;
                    _heldFrame = false;
                    _resist = 0;
                    StampLie(p);
                }
                else
                {
                    // The game's numbers moved without moving the player, so the step stands
                    // and only the reading of the lie is refreshed - otherwise this frame would
                    // go on reporting the same change for the rest of the hole.
                    if (signalled) { _lieDist = lieNow; _throws = throwsNow; }

                    if (_holding && wanted >= NoShiftM)
                    {
                        // The step is still what is wanted, so the player goes back on the spot
                        // they stepped to. This is the half the game takes away otherwise:
                        // its tee-pad rule walks the player back to the pad's own spot at 1 m per
                        // second, and a step that only faded back to the lie is what the control
                        // looked like before it was held. Written only once they have drifted off
                        // the spot, so a frame where nothing moved says nothing to the game's own
                        // position listeners.
                        _heldFrame = true;
                        if (d > DragM)
                            Move(p, new Vector3(where.x, pos.y, where.z));

                        if (d > OverrideM)
                        {
                            // Further off the spot than one frame of the game's walk-back can
                            // explain, so something is putting them elsewhere harder than this can
                            // answer. Give it the position rather than fight it frame on frame.
                            _resist++;
                            if (_resist >= ResistFrames)
                            {
                                Log($"side step: the game keeps taking the player back to {len:0.##} m " +
                                    $"({len * FtPerM:0.#} ft) from this lie rather than the {wanted:0.##} m " +
                                    $"({wanted * FtPerM:0.#} ft) the step asked for, so the step is released and " +
                                    $"the next one starts from where they stand, at " +
                                    $"({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0})");
                                _shift = measured;
                                _holding = false;
                                _heldFrame = false;
                                _resist = 0;
                            }
                        }
                        else
                        {
                            _resist = 0;
                        }
                    }
                    else
                    {
                        // Nothing held: the game owns the position. Follow it, so the panel and the
                        // next press both start from the ground the player is really on.
                        _heldFrame = false;
                        _resist = 0;
                        if (d > OverrideM)
                        {
                            if (len > NoShiftM)
                            {
                                // A clamp or a nudge at this lie: the game kept them closer than
                                // the press asked. Follow it.
                                Log($"side step: the game put the player at {len:0.##} m ({len * FtPerM:0.#} ft) from " +
                                    $"this lie, not {wanted:0.##} m - at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0})");
                                _shift = measured;
                            }
                            else
                            {
                                // They are back on the lie. The anchor is the lie, so it moves to them.
                                _anchor = pos;
                                _shift = Vector3.zero;
                            }
                        }
                        else
                        {
                            // Where the mod left them, to within a rounding: keep the reading exact
                            // so a small ground snap shows up as the position it is, not as a step.
                            _shift = measured;
                        }
                    }
                }
            }

            HudLine = HudText(p);
        }

        // The game's own numbers for where it has put the player. Both are read every standing
        // frame and compared with the frame before: the mod moves the player itself now, so a
        // distance between the player and the anchor cannot tell "the game relocated them"
        // from "the mod stepped them sideways", and these two can.
        private static int _lieDist = -1;
        private static int _throws = -1;

        /// <summary>Distance from the game's own lie to the basket, in metres; -1 when this
        /// build will not answer. It moves when the game relocates the player, and never
        /// when the mod does.</summary>
        private static int LieDistanceToBasket(PlayerBehaviour p)
        {
            try { return p.GetCurrentLieDistanceToBasket(); }
            catch (Exception) { return -1; }
        }

        /// <summary>Throws on this hole as the game counts them, including penalties; -1 when
        /// this build will not answer. A throw is the only thing that ends a lie, so its
        /// count ending a step is the game saying so rather than the mod guessing.</summary>
        private static int ThrowCount(PlayerBehaviour p)
        {
            try { return p.GetCurrentThrowCount(true, -1); }
            catch (Exception) { return -1; }
        }

        /// <summary>Record the game's own lie numbers for the spot the anchor now stands at,
        /// which is where a step will be taken from.</summary>
        private static void StampLie(PlayerBehaviour p)
        {
            _lieDist = LieDistanceToBasket(p);
            _throws = ThrowCount(p);
            _resist = 0;
        }

        /// <summary>A signed reading with the sign written by hand: the custom format
        /// "+0.0;-0.0" prints a value that rounds to zero as "-+0.0", because .NET takes the
        /// sign from the number and the section from the rounded result.</summary>
        private static string Signed(float v) => (v >= 0f ? "+" : "-") + Math.Abs(v).ToString("0.0");

        /// <summary>
        /// How far the player actually stands from the lie, sideways, in their own view of it:
        /// positive is right, negative is left. NaN when the aim cannot be read, which the panel
        /// says rather than printing a distance that would be a guess.
        /// </summary>
        private static float AlongAim(PlayerBehaviour p, Vector3 shift)
        {
            if (!RightOf(p, out var right)) return float.NaN;
            return Vector3.Dot(shift, right);
        }

        /// <summary>
        /// Put the throw on the spot the player stepped to. Called from the plugin's patch on
        /// PlayerBehaviour.ThrowDisc, after the game has built the throw and placed the disc, and
        /// before the flight begins.
        ///
        /// It is needed because the game places the disc at its own throw point rather than at
        /// where the player stands. Measured on Canon Park 1: with the player stepped 1.72 m to
        /// the right of the tee lie, at (540.2, 40.0, 673.9), the disc's start came back as
        /// (542.2, 41.4, 674.0) - the lie, not the player - so a step taken before a throw would
        /// change nothing about where the disc leaves, which is the one thing this control is for.
        ///
        /// So the disc goes sideways by the shift the player is standing on, and the player is put
        /// back on that spot if the runup walked them off it. Both are said in the log, and the
        /// throw's own `start=` line is the check that it took.
        /// </summary>
        internal static void ApplyToThrow(PlayerBehaviour p, DiscBehaviour disc)
        {
            if (Enabled == null || !Enabled.Value || !_haveAnchor) return;
            var shift = new Vector3(_shift.x, 0f, _shift.z);
            if (shift.magnitude < NoShiftM) return;

            var ft = shift.magnitude * FtPerM;

            // The player, first: the runup and the throw's own animation move them, and a step
            // they were left on should be the spot the disc is thrown from.
            var standing = Vector3.zero;
            bool havePlayer = p != null;
            if (havePlayer)
            {
                var pp = Position(p);
                standing = new Vector3(_anchor.x + shift.x, pp.y, _anchor.z + shift.z);
                if (DistXZ(pp, standing) > OverrideM)
                {
                    Move(p, standing);
                    Log($"side step: the player is put back on the spot they stepped to, " +
                        $"{shift.magnitude:0.##} m ({ft:0.#} ft) from the lie, at " +
                        $"({standing.x:0.0}, {standing.y:0.0}, {standing.z:0.0})");
                }
            }

            if (disc == null) return;
            Vector3 dp;
            try { dp = disc.transform.position; }
            catch (Exception e) { Log($"side step: the disc could not be read ({e.Message})"); return; }

            float atLie = DistXZ(dp, _anchor);
            float atPlayer = havePlayer ? DistXZ(dp, standing) : float.MaxValue;

            if (atLie <= atPlayer && atLie < 1.5f)
            {
                // The game put the disc on the lie. It goes to where the player stands.
                var to = dp + shift;
                try
                {
                    disc.transform.position = to;
                    Log($"side step: the disc was at the lie ({atLie:0.##} m away) and is moved " +
                        $"{shift.magnitude:0.##} m ({ft:0.#} ft) to where the player stands - the flight " +
                        $"leaves from ({to.x:0.0}, {to.y:0.0}, {to.z:0.0})");
                }
                catch (Exception e)
                {
                    Log($"side step: the disc could not be moved ({e.Message}), so this throw " +
                        "leaves from the lie and the step changed nothing about it");
                }
            }
            else if (atPlayer <= 0.5f)
            {
                Log($"side step: the game already throws the disc from where the player stands " +
                    $"({atPlayer:0.##} m away), so nothing was moved");
            }
        }

        private static float DistXZ(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// The status box's line: where the player stands relative to the lie they are throwing
        /// from, and the keys. Feet as well as metres, because feet is the unit the game prints
        /// distances in and the unit the throw's landing line uses.
        /// </summary>
        private static string HudText(PlayerBehaviour p)
        {
            var m = AlongAim(p, _shift);
            if (float.IsNaN(m)) return "sidestep  the aim is unread, so there is no left or right";
            if (Math.Abs(m) < NoShiftM) return "sidestep  at the lie  (Z left, X right)";
            var ft = Math.Abs(m) * FtPerM;
            return $"sidestep  {Signed(m)} m ({ft:0.0} ft) {(m >= 0f ? "right" : "left")} of the lie" +
                   (_sliding ? "  (stepping)" : "");
        }

        /// <summary>
        /// What the release line says about where this disc left from: the shift the player was
        /// really on, measured along the aim the disc was released along. Null when the player
        /// never stood at a lie with the keys in use, which is the case where the line says
        /// nothing rather than claiming a distance of 0.
        /// </summary>
        internal static string ReleaseText()
        {
            if (!_haveStanding) return null;
            var m = AlongAim(LatestPlayer(), _shift);
            if (float.IsNaN(m)) return "unread aim";
            if (Math.Abs(m) < NoShiftM) return "none";
            return $"{m:0.##} m ({Math.Abs(m) * FtPerM:0.#} ft) {(m >= 0f ? "right" : "left")} of the lie";
        }

        /// <summary>
        /// The player the mod last moved, for the release line only. The plugin finds the player
        /// every frame anyway; this is the same object Unity has in the scene.
        /// </summary>
        private static PlayerBehaviour LatestPlayer()
        {
            try { return UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>(); }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// The player's distance from the lie, sideways only, as the world sees it: what the
        /// panel and the log report, because it is read from the player and not from the ask.
        /// </summary>
        private static Vector3 Measured(Vector3 pos)
        {
            return new Vector3(pos.x - _anchor.x, 0f, pos.z - _anchor.z);
        }

        private static Vector3 Position(PlayerBehaviour p)
        {
            try { return p.transform.position; }
            catch (Exception) { return Vector3.zero; }
        }

        // TeleportPlayer is the game's own public seam for putting a player somewhere; it
        // publishes the position change the game's own listeners read. A transform write is the
        // fall-back for a build that has no such method, and which one is in use is said once
        // rather than on every step.
        private static bool _useTeleport = true;
        private static bool _teleportSaid;

        private static void Move(PlayerBehaviour p, Vector3 pos)
        {
            if (_useTeleport)
            {
                try
                {
                    p.TeleportPlayer(pos);
                    if (!_teleportSaid)
                    {
                        _teleportSaid = true;
                        Log("side step: moving the player through PlayerBehaviour.TeleportPlayer");
                    }
                    return;
                }
                catch (Exception e)
                {
                    _useTeleport = false;
                    Log($"side step: PlayerBehaviour.TeleportPlayer is not available here ({e.Message}); " +
                        "setting the player's transform instead");
                }
            }

            try { p.transform.position = pos; }
            catch (Exception e) { Log($"side step: the player could not be moved ({e.Message})"); }
        }

        private static void Log(string line)
        {
            if (TechDiscInputPlugin.Log == null) return;
            TechDiscInputPlugin.Log.LogInfo(line);
        }
    }
}
