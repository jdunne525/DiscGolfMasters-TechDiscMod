using System;
using Dgm;

namespace TechDiscInput
{
    //
    // Pin the disc a throw is made with.
    //
    // Measurement reason. A throw is described by its release numbers - speed, spin, hyzer,
    // nose, launch angle - and by the disc those numbers are put on. The aerodynamics read the
    // mold's speed/glide/turn/fade and its mass and diameter, so a throw that changed only its
    // speed and also changed its disc changed two things.
    //
    // And it does change: the round restart the measurement harness uses between throws deals
    // out a disc for the hole, and the disc it deals is not the same disc each time. A session
    // at one tee on one hole was recorded with a Captain (13/5/-2/2, a distance driver) on one
    // throw and with discs of 5/6/-1 and 7/5/0 on others, none of them asked for. The rows in a
    // sweep say "one variable changed"; the game was changing the mold underneath them.
    //
    // So when Debug.FixDisc is on, the disc the player holds is replaced with one fixed Disc
    // instance just before the game builds the throw (a prefix on PlayerBehaviour.ThrowDisc).
    // With Debug.FixDiscMold naming a mold, that instance is built from the game's own
    // prototype list, so a session says which disc it flew. With no name, the first throw's
    // disc is captured and every later throw gets that same one. Either way the telemetry row
    // carries the mold, so a reader can check that the disc really did not move.
    //
    // Off by default: normal play keeps whatever disc the hole dealt out.
    //
    internal static class DiscHarness
    {
        /// Whether the disc is pinned. Debug.FixDisc.
        internal static bool Fix;

        /// A mold name to pin to, matched against the game's prototype list. Debug.FixDiscMold.
        /// Empty means: keep the disc the first throw was dealt, and pin every later throw to it.
        internal static string MoldName = "";

        private static Disc _fixed;
        private static string _why = "nothing pinned yet";

        internal static string StartupText()
        {
            if (Fix == false) return "the disc is whatever the hole deals out (Debug.FixDisc is off), as in normal play";
            return $"pinned" + (string.IsNullOrEmpty(MoldName) ? " to the disc the first throw is dealt"
                                                               : $" to the mold named '{MoldName}'")
                   + " - a throw that changes one release number changes only that number (Debug.FixDisc)";
        }

        /// What the pin is holding now, in the words the launch line prints.
        internal static string Describe()
        {
            if (!Fix) return "disc as dealt";
            var m = _fixed == null ? null : _fixed.Mold;
            if (m == null) return "pinned to nothing (" + _why + ")";
            return $"pinned to {m.moldName} {m.speed}/{m.glide}/{m.turn}/{m.fade}";
        }

        /// <summary>
        /// Move the pin to another mold, because a row of the measurement script named one: the name
        /// is remembered and the disc picked again at the next throw, because the game's prototype
        /// list is what answers, and the disc this throw was dealt is not the mold the row asked
        /// for. A table of discs is a table of rows naming their mold, thrown one after another in
        /// one session, and this is the part that changes the disc between them.
        ///
        /// A row naming a mold switches Debug.FixDisc on and says so in the clause it hands back:
        /// without the pin the row's mold would be remembered and never put in the player's hand, so
        /// the throw would fly the disc the hole dealt while its log line named another.
        /// </summary>
        /// <returns>a clause for the launch line saying what moved, or null when the row named
        /// nothing and nothing moved.</returns>
        internal static string Retarget(string moldName)
        {
            var want = (moldName ?? "").Trim();
            if (want.Length == 0) return null;

            var wasOn = Fix;
            var from = MoldName;
            Fix = true;
            var turnedOn = wasOn ? "" : " (Debug.FixDisc was off, and a row that names a mold switches it on: " +
                                    "pinned, or the row flies the disc the hole dealt while naming another)";

            if (string.Equals(from, want, StringComparison.OrdinalIgnoreCase) && _fixed != null)
                return "the disc stays " + want + ", which this run already pins" + turnedOn;

            MoldName = want;
            _fixed = null;   // picked again at the next throw, from the game's prototype list
            _why = $"looking for a prototype whose mold matches '{want}'";

            // The names the list holds are said with the move, because a mold the list has no
            // prototype for is a row that flew a different disc, and what the list does hold is what
            // the next row has to be written with. The pick itself happens at the throw, and
            // Describe() says it there.
            var holds = MoldNames();
            return "the disc moves to the mold '" + want + "'" + turnedOn + ", from " +
                   (string.IsNullOrEmpty(from) ? "the disc this run was pinning as dealt" : "the mold '" + from + "'") +
                   (holds == null ? "" : "; the game's prototype list holds " + holds);
        }

        /// The mold names the game's prototype list holds, for a log line, capped so a list of
        /// dozens is not printed in full. Null when the list is not readable.
        private static string MoldNames()
        {
            try {
                var list = DiscPrototype.prototypeList;
                if (list == null) return null;
                var sb = new System.Text.StringBuilder();
                var shown = 0;
                foreach (var p in list) {
                    var m = p == null ? null : p.mold;
                    if (m == null || string.IsNullOrEmpty(m.moldName)) continue;
                    if (shown > 0) sb.Append(", ");
                    sb.Append(m.moldName);
                    shown++;
                    if (shown == 24) { sb.Append(", ..."); break; }
                }
                return sb.Length == 0 ? "nothing" : sb.ToString();
            } catch (Exception) {
                return null;
            }
        }

        /// <summary>The mold this run pins, or null when nothing is pinned. A simulated flight
        /// asks for it before it asks the game for the disc in hand: a run that pins a mold is
        /// flying that mold on purpose, so the disc the servers are asked to fly is that one,
        /// whether or not the game has put it in the player's hand yet.</summary>
        internal static DiscMold PinnedMold() => Fix ? (_fixed == null ? null : _fixed.Mold) : null;

        /// Replace the disc the player holds with the fixed one. Called from a prefix on
        /// PlayerBehaviour.ThrowDisc, before the game builds the Throw from it.
        internal static void Apply(PlayerBehaviour player)
        {
            if (!Fix) return;
            try
            {
                var db = player != null ? player.GetCurrentDisc() : UnityEngine.Object.FindAnyObjectByType<DiscBehaviour>();
                if (db == null)
                {
                    _why = "no DiscBehaviour in the scene";
                    return;
                }

                if (_fixed == null) _fixed = Pick(db);
                if (_fixed == null) return;   // nothing to pin to; leave the game's disc alone

                db.disc = _fixed;
            }
            catch (Exception e)
            {
                _why = e.GetType().Name + ": " + e.Message;
                Fix = false;   // say it once in Describe() rather than every throw
            }
        }

        /// The Disc to pin to: the named mold's prototype, or a copy of the disc in hand.
        private static Disc Pick(DiscBehaviour db)
        {
            if (!string.IsNullOrEmpty(MoldName))
            {
                var want = MoldName.ToLowerInvariant();
                var list = DiscPrototype.prototypeList;
                if (list != null)
                {
                    foreach (var p in list)
                    {
                        var m = p == null ? null : p.mold;
                        if (m != null && m.moldName != null && m.moldName.ToLowerInvariant().Contains(want))
                            return new Disc(p);
                    }
                }
                _why = $"no prototype whose mold matches '{MoldName}' in the game's prototype list";
                return null;
            }
            return db.disc != null ? new Disc(db.disc) : null;
        }
    }
}
