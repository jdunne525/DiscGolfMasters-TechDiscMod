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
//   * the step stays put. The player stays where it landed through the throw and the flight
//     after it, until the game moves them itself - to the next lie, a re-throw, a restarted
//     hole - which takes the shift back to 0 because it belonged to that lie;
//   * pressing the other key steps back, and one key (Backspace) walks back to the lie the
//     game put you at, gradually, rather than snapping;
//   * everything said is measured from where the player really stands, not from what was
//     asked for. The game keeps its own say over a position, and it does use it: measured on
//     Canon Park 1, a step asked for 1 m and 2 m from the tee both left the player inside the
//     tee pad, about 0.6 m from the lie, because that pad is where the game lets a player
//     stand. So the panel and the log report the position the player is actually on and say
//     plainly when the game kept them closer than the press asked.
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
// Controls.SideStep is the switch; with it off these keys do nothing at all and the game's own
// lean-out controls are the only ones in the game.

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
        /// How far from the lie the mod will ask to stand at all, in either direction.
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

        // A player further than this from the lie, sideways, is the game having moved them to
        // another lie rather than a step or a clamp. A throw's own animation moves the
        // character about this much (measured: 1.52 m by the time DiscBehaviour.Throw had run),
        // which is why it is generous - and why the comparison below is only made while the
        // player is standing, not during a throw.
        private const float LieChangeM = 0.8f;
        // The game's own answer to a move we asked for is this far from what we asked: a clamp
        // or a nudge rather than a lagging frame.
        private const float OverrideM = 0.15f;
        // Below this the shift is nothing: a rounding, a step undone.
        private const float NoShiftM = 0.05f;
        private const float FtPerM = 3.28084f;

        /// The line the status box prints, or null when there is nothing to say. StatusHud
        /// reads it; it is written here, on the frame loop that knows the player.
        internal static string HudLine;

        private static float StepValue() => StepM == null ? 1f : Math.Max(0.05f, StepM.Value);
        private static float SecondsValue() => Seconds == null ? 0.45f : Math.Max(0.05f, Seconds.Value);
        private static float MaxValue() => MaxM == null ? 5f : Math.Max(0.05f, MaxM.Value);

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
                var at = new Vector3(_shift.x, 0f, _shift.z).magnitude;
                Log($"side step: {(dir >= 0 ? "right" : "left")} is not available - the player is already " +
                    $"{at:0.##} m ({at * FtPerM:0.#} ft) from the lie and Controls.SideStepMaxM is " +
                    $"{max:0.##} m ({max * FtPerM:0.#} ft)");
                return;
            }

            _slideFrom = _shift;
            _slideTarget = want;
            _slideT = 0f;
            _sliding = true;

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
                _shift = Vector3.zero;
                _haveAnchor = false;
                _haveStanding = false;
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
                // leaves from there, and the shift stands at that.
                _sliding = false;
                HudLine = null;
                return;
            }

            _haveStanding = true;

            if (!_haveAnchor)
            {
                _anchor = pos;
                _shift = Vector3.zero;
                _haveAnchor = true;
                // Said once per lie, because it is the number the throw's own start is compared
                // with: without it, "the player stands 2 m right of the lie" has nothing beside
                // it to check against.
                Log($"side step: the lie is at ({_anchor.x:0.0}, {_anchor.y:0.0}, {_anchor.z:0.0}) - " +
                    "a step starts from here");
            }
            else if (_sliding)
            {
                _slideT += dt;
                float k = Mathf.Clamp01(_slideT / SecondsValue());
                float s = k * k * (3f - 2f * k);       // ease in and out, not a straight run
                var ask = Vector3.Lerp(_slideFrom, _slideTarget, s);
                Move(p, new Vector3(_anchor.x + ask.x, pos.y, _anchor.z + ask.z));

                // Read the player back rather than trusting the ask: the game has its own say
                // over where a player may stand, and on the tee it uses it every frame.
                _shift = Measured(pos);

                if (k >= 1f)
                {
                    _sliding = false;
                    var at = Position(p);
                    _shift = Measured(at);
                    var len = new Vector3(_shift.x, 0f, _shift.z).magnitude;
                    var asked = new Vector3(_slideTarget.x, 0f, _slideTarget.z).magnitude;
                    var along = AlongAim(p, _shift);

                    if (Math.Abs(asked - len) > OverrideM)
                        Log($"side step: the game kept the player at {len:0.##} m ({len * FtPerM:0.#} ft) from " +
                            $"this lie, not {asked:0.##} m ({asked * FtPerM:0.#} ft) - it does not let them stand " +
                            $"that far from it, so the next step starts from here. " +
                            $"at ({at.x:0.0}, {at.y:0.0}, {at.z:0.0})");
                    else
                        Log($"side step: the player stands {len:0.##} m ({len * FtPerM:0.#} ft) from the lie, " +
                            (float.IsNaN(along) ? "with the aim unread to say which side"
                                                : $"{along:+0.0;-0.0} m from the line being thrown ({(along >= 0f ? "right" : "left")} of it)") +
                            $", at ({at.x:0.0}, {at.y:0.0}, {at.z:0.0}), and stays there - the throw leaves from here");
                }
            }
            else
            {
                var measured = Measured(pos);
                var where = _anchor + _shift;
                float dx = pos.x - where.x, dz = pos.z - where.z;
                double d = Math.Sqrt(dx * dx + dz * dz);

                if (d > OverrideM)
                {
                    // The player is not where the mod left them: the game moved them.
                    var len = new Vector3(measured.x, 0f, measured.z).magnitude;
                    if (len > LieChangeM)
                    {
                        // To the next lie, back to the tee, a re-throw. The shift belonged to
                        // the lie it was taken from, so it goes with that lie.
                        Log($"side step: the game moved the player to a new lie at " +
                            $"({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}) - the step is dropped and the next " +
                            "one starts from here");
                        _anchor = pos;
                        _shift = Vector3.zero;
                    }
                    else if (len > NoShiftM)
                    {
                        // A clamp or a nudge at this lie: the game kept them closer than the
                        // press asked. Follow it, so the panel and the next press both start
                        // from the ground the player is really on.
                        Log($"side step: the game put the player at {len:0.##} m ({len * FtPerM:0.#} ft) from " +
                            $"this lie, not {new Vector3(_shift.x, 0f, _shift.z).magnitude:0.##} m - " +
                            $"at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0})");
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
                    // Where the mod put them, to within a rounding: keep the reading exact so a
                    // small ground snap shows up as the position it is, not as a step.
                    _shift = measured;
                }
            }

            HudLine = HudText(p);
        }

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
            return $"sidestep  {m:+0.0;-0.0} m ({ft:0.0} ft) {(m >= 0f ? "right" : "left")} of the lie" +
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
