using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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

        /// <summary>A CSV to write the game's disc list to. Debug.DiscListFile. Empty writes nothing.
        /// plans\tuned-flight-every-disc.md needs the roster from the game rather than from a wiki:
        /// the discs a tuning is fitted for are the discs the game has, with the numbers the flight
        /// reads - moldType, the four flight numbers, mass, diameter, jxy, jz - and nothing in this
        /// repo or in the game's readable data says what those are.</summary>
        internal static string ListFilePath = "";

        private static Disc _fixed;
        private static string _why = "nothing pinned yet";

        // The dump's own state: which half of the file has been written. The prototype list is a
        // static loaded from addressables and answers on the menu; the bag only exists once a round
        // is loaded, so the two halves land at different moments and the file is written once each.
        private static bool _protosWritten;
        private static bool _bagWritten;
        private static double _bagNextTry;
        private static int _bagTries;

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
        /// The mold the run names - Debug.FixDiscMold or a row's mold column - whether or not the
        /// pin has been picked yet: the prototype list's first entry whose mold name contains it,
        /// the same search the throw's own pick makes. Null when the run names no mold or the list
        /// holds none. The flight request reads a row's disc through this, so a row that pins a
        /// mold asks the path for that mold's numbers at arm time, before the throw's pick.
        internal static DiscMold MoldNamed(string moldName)
        {
            var want = (moldName ?? "").Trim();
            if (want.Length == 0) return null;
            try
            {
                var list = DiscPrototype.prototypeList;
                if (list == null) return null;
                var low = want.ToLowerInvariant();
                foreach (var p in list)
                {
                    var m = p == null ? null : p.mold;
                    if (m != null && m.moldName != null && m.moldName.ToLowerInvariant().Contains(low))
                        return m;
                }
            }
            catch (Exception)
            {
                return null;
            }
            return null;
        }

        /// The disc the run flies, for the flight request's numbers: the picked pin's mold first,
        /// then the mold the run names but has not picked yet. Null when nothing is pinned.
        internal static DiscMold PinnedOrNamedMold()
        {
            if (!Fix) return null;
            var m = _fixed == null ? null : _fixed.Mold;
            if (m != null) return m;
            return MoldNamed(MoldName);
        }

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
            var bagHolds = BagMoldNames();
            return "the disc moves to the mold '" + want + "'" + turnedOn + ", from " +
                   (string.IsNullOrEmpty(from) ? "the disc this run was pinning as dealt" : "the mold '" + from + "'") +
                   (holds == null ? "" : "; the game's prototype list holds " + holds) +
                   (bagHolds == null ? "" : "; the round's bag holds " + bagHolds);
        }

        /// <summary>
        /// Write the game's disc list, once, to Debug.DiscListFile. Called from the frame loop, so a
        /// session that is only walking menus still gets its prototype list, and a session that reaches
        /// a tee also gets the bag that round dealt.
        ///
        /// Two sources, because the question "which discs do I have" has two answers and they are not
        /// the same list: `prototype` rows are every mold the game's prototype list holds - the molds a
        /// throw can be pinned to, which is what a tuning has to cover - and `bag` rows are the discs
        /// the round dealt into the player's bag, which is what a person actually throws. One row per
        /// distinct mold, with how many entries share it: the prototype list holds the same mold under
        /// several plastics and stamps, and a roster is a list of molds, not of plastic variants.
        ///
        /// Off by default: with Debug.DiscListFile empty nothing is read and no file is written.
        /// </summary>
        internal static void DumpLists(PlayerBehaviour player)
        {
            if (string.IsNullOrEmpty(ListFilePath) || _protosWritten && _bagWritten) return;

            var now = UnityEngine.Time.unscaledTime;
            if (!_protosWritten) { WritePrototypes(); _bagNextTry = now + 2.0; }
            else if (!_bagWritten && now >= _bagNextTry)
            {
                _bagNextTry = now + 2.0;
                WriteBag(player);
            }
        }

        /// One row per distinct mold, with the fields the flight and the tuner read. The key is the
        /// numbers rather than the name, because two prototypes of one name can carry different mass
        /// and the roster has to say so.
        private sealed class MoldRow
        {
            public string name;
            public string type;
            public float speed, glide, turn, fade, mass, dia, jxy, jz;
            public int count;
            public string extras = "";
            public bool Same(MoldRow o) {
                return o.name == name && o.type == type && o.speed == speed && o.glide == glide &&
                       o.turn == turn && o.fade == fade && o.mass == mass && o.dia == dia &&
                       o.jxy == jxy && o.jz == jz;
            }
        }

        private static MoldRow RowOf(DiscMold m, string extra) {
            var r = new MoldRow();
            r.name = m.moldName ?? "";
            r.type = m.moldType.ToString();
            r.speed = m.speed; r.glide = m.glide; r.turn = m.turn; r.fade = m.fade;
            r.mass = m.mass; r.dia = m.diameter; r.jxy = m.jxy; r.jz = m.jz;
            r.extras = extra ?? "";
            return r;
        }

        private static string Fmt(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);

        private static List<MoldRow> Distinct(List<MoldRow> rows) {
            var outRows = new List<MoldRow>();
            foreach (var r in rows) {
                MoldRow seen = null;
                foreach (var o in outRows) if (o.Same(r)) { seen = o; break; }
                if (seen == null) { r.count = 1; outRows.Add(r); }
                else { seen.count++; if (seen.extras.Length < 120 && !seen.extras.Contains(r.extras))
                           seen.extras = (seen.extras.Length == 0 ? "" : seen.extras + " ") + r.extras; }
            }
            outRows.Sort((a, b) => {
                int c = string.Compare(a.type, b.type, StringComparison.Ordinal);
                return c != 0 ? c : string.Compare(a.name, b.name, StringComparison.Ordinal);
            });
            return outRows;
        }

        private static void WritePrototypes()
        {
            List<MoldRow> rows;
            try {
                var list = DiscPrototype.prototypeList;
                if (list == null) return;      // not loaded yet; asked again on a later frame
                rows = new List<MoldRow>();
                foreach (var p in list) {
                    var m = p == null ? null : p.mold;
                    if (m == null) continue;
                    string extra = "";
                    try { extra = p.PlasticName() ?? ""; } catch (Exception) { }
                    rows.Add(RowOf(m, extra));
                }
            } catch (Exception e) {
                Warn("disc list: the prototype list could not be read (" + e.GetType().Name + ": " + e.Message + ")");
                _protosWritten = true;
                return;
            }

            if (rows.Count == 0) return;
            var distinct = Distinct(rows);
            var sb = new StringBuilder();
            sb.AppendLine("# The game's disc list, written by Debug.DiscListFile. Nothing was changed");
            sb.AppendLine("# by the mod to reach these numbers: they are the mold fields the shipped");
            sb.AppendLine("# build's flight reads, off Dgm.DiscMold.");
            sb.AppendLine("# source,moldName,moldType,speed,glide,turn,fade,massKg,diameterM,jxy,jz,count,plastics");
            sb.AppendLine("# source `prototype` = a mold the game's prototype list holds, count = the");
            sb.AppendLine("# prototype entries sharing it (the same mold under several plastics and stamps).");
            sb.AppendLine("# source `bag` = a disc the round dealt into the player's bag, count = how many.");
            foreach (var r in distinct)
                sb.AppendLine("prototype," + r.name + "," + r.type + "," + Fmt(r.speed) + "," + Fmt(r.glide) +
                              "," + Fmt(r.turn) + "," + Fmt(r.fade) + "," + Fmt(r.mass) + "," + Fmt(r.dia) +
                              "," + Fmt(r.jxy) + "," + Fmt(r.jz) + "," + r.count + "," + r.extras);
            Write(sb.ToString(), "prototype");
            _protosWritten = true;
            Say("disc list: " + distinct.Count + " distinct molds from " + rows.Count +
                " prototype entries written to " + ListFilePath);
        }

        private static void WriteBag(PlayerBehaviour player)
        {
            List<MoldRow> rows;
            try {
                var bag = player == null ? null : player.GetCurrentBag();
                var discs = bag == null ? null : bag.discs;
                if (discs == null || discs.Count == 0) {
                    // No bag yet: no round is loaded. Asked again for a while, then given up on - a
                    // dump run that never reaches a tee is a dump of the prototype list, and saying
                    // so beats looking for a bag for the rest of the session.
                    _bagTries++;
                    if (_bagTries == 30) {
                        _bagWritten = true;
                        Warn("disc list: no bag was ever read, so " + ListFilePath + " holds the prototype " +
                             "list only - a round has to be loaded for PlayerBehaviour.GetCurrentBag to answer");
                    }
                    return;
                }
                rows = new List<MoldRow>();
                foreach (var d in discs) {
                    var m = d == null ? null : d.Mold;
                    if (m == null) continue;
                    rows.Add(RowOf(m, d.prototypeID ?? ""));
                }
            } catch (Exception e) {
                Warn("disc list: the bag could not be read (" + e.GetType().Name + ": " + e.Message + ")");
                _bagWritten = true;
                return;
            }

            var distinct = Distinct(rows);
            var sb = new StringBuilder();
            foreach (var r in distinct)
                sb.AppendLine("bag," + r.name + "," + r.type + "," + Fmt(r.speed) + "," + Fmt(r.glide) +
                              "," + Fmt(r.turn) + "," + Fmt(r.fade) + "," + Fmt(r.mass) + "," + Fmt(r.dia) +
                              "," + Fmt(r.jxy) + "," + Fmt(r.jz) + "," + r.count + "," + r.extras);
            Append(sb.ToString());
            _bagWritten = true;
            Say("disc list: " + distinct.Count + " distinct molds from " + rows.Count +
                " discs in the round's bag appended to " + ListFilePath +
                " (bag " + (player != null && player.GetCurrentBag() != null
                            ? player.GetCurrentBag().bagName ?? "?" : "?") + ")");
        }

        private static void Write(string text, string what)
        {
            try {
                string dir = Path.GetDirectoryName(ListFilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(ListFilePath, text, Encoding.UTF8);
            } catch (Exception e) {
                Warn("disc list: " + ListFilePath + " could not be written (" + e.Message + "), so the " +
                     what + " half of the dump is lost");
            }
        }

        private static void Append(string text)
        {
            try {
                File.AppendAllText(ListFilePath, text, Encoding.UTF8);
            } catch (Exception e) {
                Warn("disc list: " + ListFilePath + " could not be appended to (" + e.Message + ")");
            }
        }

        private static void Say(string line) { TechDiscInputPlugin.Log.LogInfo(line); }
        private static void Warn(string line) { TechDiscInputPlugin.Log.LogWarning(line); }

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

        /// <summary>The mold names the round's bag holds, for the same log line. The prototype list
        /// answers lazily - measured on this build it held 3 molds and 18 prototype entries on the
        /// menu while the round's bag held 9 molds - and a mold that is only in the bag is a mold a
        /// row can be thrown with, so its names belong beside the prototype names.</summary>
        private static string BagMoldNames()
        {
            try {
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerBehaviour>();
                var bag = player == null ? null : player.GetCurrentBag();
                var discs = bag == null ? null : bag.discs;
                if (discs == null) return null;
                var sb = new System.Text.StringBuilder();
                var shown = 0;
                foreach (var d in discs) {
                    var m = d == null ? null : d.Mold;
                    if (m == null || string.IsNullOrEmpty(m.moldName)) continue;
                    if (shown > 0) sb.Append(", ");
                    sb.Append(m.moldName);
                    shown++;
                    if (shown == 24) { sb.Append(", ..."); break; }
                }
                return shown == 0 ? "nothing" : sb.ToString();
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

                if (_fixed == null) _fixed = Pick(db, player);
                if (_fixed == null) return;   // nothing to pin to; leave the game's disc alone

                db.disc = _fixed;
            }
            catch (Exception e)
            {
                _why = e.GetType().Name + ": " + e.Message;
                Fix = false;   // say it once in Describe() rather than every throw
            }
        }

        /// <summary>The Disc to pin to: the named mold's prototype, that mold as the round's bag
        /// holds it, or a copy of the disc in hand.
        ///
        /// The bag is tried second and is not a nicety: the prototype list is loaded lazily and was
        /// measured holding 3 molds and 18 entries on the menu, while the round dealt a bag of 9
        /// molds - so a mold this run is asked to throw, and owns, can be absent from the list a pin
        /// looks in. A row whose mold is only in the bag is pinned from the bag, and the disc it
        /// flies is the disc the account holds rather than a prototype of it.</summary>
        private static Disc Pick(DiscBehaviour db, PlayerBehaviour player)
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
                var fromBag = PickFromBag(player, want);
                if (fromBag != null) return fromBag;
                _why = $"no prototype whose mold matches '{MoldName}' in the game's prototype list, " +
                       "and no disc in the round's bag either";
                return null;
            }
            return db.disc != null ? new Disc(db.disc) : null;
        }

        /// That mold as the round's bag holds it, or null. The bag's own Disc is copied rather than
        /// handed over, so the round keeps its disc and the pinned one is this run's.
        private static Disc PickFromBag(PlayerBehaviour player, string wantLower)
        {
            try
            {
                var bag = player == null ? null : player.GetCurrentBag();
                var discs = bag == null ? null : bag.discs;
                if (discs == null) return null;
                foreach (var d in discs)
                {
                    var m = d == null ? null : d.Mold;
                    if (m == null || m.moldName == null) continue;
                    if (m.moldName.ToLowerInvariant().Contains(wantLower))
                    {
                        _why = $"pinned to '{MoldName}' from the round's bag ({bag.bagName ?? "?"}), " +
                               "because the prototype list has no entry for it";
                        return new Disc(d);
                    }
                }
            }
            catch (Exception e)
            {
                _why = "the round's bag could not be read (" + e.GetType().Name + ": " + e.Message + ")";
            }
            return null;
        }
    }
}
