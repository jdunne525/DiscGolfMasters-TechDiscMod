// ThrowReplay.cs - the last throw this session threw, and what throwing it again means.
//
// One key does this (`Controls.ReplayKey`, `G` by default, and only while
// `Debug.EnableDebugControls` is on): it takes the throw the last disc left with and throws it
// again - the same speed, the same spin, the same hyzer, the same nose, the same release angle
// above the aim, the same arm - on the physics engine selected NOW rather than the one the
// original disc flew. That last part is the reason the key exists: throw with one engine, move
// `TechDisc.FlightEngine` to another, press the key, and the same throw is flown by the other
// engine. Nothing about the original throw is re-read from the network or from the config; what
// is repeated is what the disc actually left with, which is why a swing made with the game's own
// controls repeats just as a throw that came from your Tech Disc does.
//
// What is recorded is the launch state at the release, read off the `Throw` the game built, in
// the GAME's conventions: mph, RPM, the angle on the disc, the nose in the game's sign (positive
// nose down), the elevation the direction left along, the aim it was released along, the disc's
// own arm and hand flags. The record is kept in the game's conventions on purpose. The API's
// conventions are mirror images in two places (nose-up positive, backspin negative for the docs'
// RHBH example) and the three `TechDisc.Invert*` switches sit between them, so a replay restates
// the game numbers back into the API's shape at the moment it is armed, with the switches as they
// are then, and goes through `TechDiscThrowState.ApplyInputs` - the same mapping a Tech Disc throw
// goes through, and the reason the panel's numbers are the numbers on the disc. Re-running that
// mapping is also what makes the replay follow a switch someone moved since the throw: a repeat
// is "throw that throw again now", not "write out what the last disc happened to be given".
//
// The elevation is the one number that cannot be carried as an absolute. A throw's release angle
// is an angle ABOVE THE AIM it was released along - Canon Park 1's tee aims at -0.2 degrees and
// the game's own tilt puts the disc at +5.0, and the Tech Disc's `launchAngle` is added to the
// aim rather than replacing it. The player has moved by the time the key is pressed: the next lie
// aims somewhere else, usually at the basket from further down the fairway. Writing the original
// disc's elevation above the horizontal onto a different aim would throw the disc into the ground
// on a downhill lie and into the sky on an uphill one, so what is kept is the pair - the elevation
// and the aim it was released along - and what is armed is their difference. A repeat pressed at
// the lie the throw was made from, where the aim has not moved, therefore reproduces the original
// release vector exactly.
//
// The direction sideways is deliberately the aim of the lie the repeat is thrown from, not the
// recorded vector: the game aims its own line at the next lie, a replay is meant to fly that
// fairway, and the numbers that made the throw are the numbers being repeated. The recorded
// direction and start are kept anyway, because a throw that flew wrong is read from what it did.
//
// A putt is recorded as a putt and repeats as one: `LaunchOverride` lets a putt's numbers onto a
// putt swing and refuses a drive's numbers on one, and `FlightRule` keeps putting on the game's
// own engine unless `TechDisc.PuttingUsesSelectedEngine` is on. Nothing here overrides that.
//
// No Unity, no BepInEx and no game type appears in this file, for the same reason FlightRule.cs
// and LaunchOverride.cs hold theirs: `src\TechDiscPanelCheck` compiles it and checks the restated
// numbers, the elevation rule and the refusal lines without the game (`tools\panel-test.cmd`).

using System;
using System.Globalization;
using System.Text;

namespace TechDiscInput
{
    internal static class ThrowReplay
    {
        /// The word that says a disc flew with a repeated throw's numbers. `LaunchTuner` writes it
        /// into `LaunchState.Source` and `FlightEngine.ThrownByReplay` reads it back, so the engine
        /// rule and the log line are told from the same string rather than from a flag that outlives
        /// the throw it describes.
        internal const string RepeatSourcePrefix = "repeat ";

        /// The prefix a repeated throw is keyed by. `LaunchOverride.ThrowId` and
        /// `TechDiscLink.ArmedThrowId` hold it, and `SimulatedFlight` matches a disc to the path
        /// asked for by that id - so a repeat is a throw for the flight's bookkeeping exactly as a
        /// measurement row is (whose `script-` prefix does the same job).
        internal const string ReplayIdPrefix = "replay-";

        /// One throw, as the disc left with it. Every number is the game's own, at the release.
        internal sealed class Signature
        {
            /// Which throw this is in the session, counted from the first disc that flew.
            public long Seq;

            /// What threw it: `LaunchState.Source` at the release - "game controls",
            /// "techdisc throw 1795136250", "measurement script row B-g1", or a "repeat of ...".
            public string Source;

            /// The id that throw was keyed by, null when the game threw it on its own.
            public string ThrowId;

            public double Mph;
            /// `Throw.launchRPM`, sign included. The game welds it to speed and takes the spin's
            /// side from the arm and hand, not from this sign, so the magnitude is what repeats.
            public double Rpm;
            /// `Throw.initialHyzerAngle` - the angle on the DISC, after the forehand and left-hand
            /// negation. Turning it back over is what arms a repeat, because that negation belongs
            /// to the disc that leaves and only the game knows which style it is thrown with.
            public double DiscHyzerDeg;
            /// `Throw.initialNoseAngle`, in the game's sign: positive tilts the nose DOWN.
            public double NoseDeg;
            /// `Throw.throwPenalties.offAxisTorque`, NaN when the game's own wobble stood.
            public double OatDeg = double.NaN;
            /// The elevation the direction left along, degrees above level, up positive - after
            /// anything the mod wrote onto it.
            public double ElevDeg;
            /// The aim that release was made along, in the same convention, NaN when no
            /// `PlayerBehaviour.ThrowDisc` call recorded one.
            public double AimDeg = double.NaN;

            /// The disc's own flags, which is what the arm switch and the hyzer negation are keyed on.
            public bool Forehand;
            public bool Lefty;
            public bool Putt;

            public string Disc;
            /// The direction the disc flew along and the point it left from, kept as readings: a
            /// repeat flies the aim of the lie it is pressed at, not this vector.
            public double DirX, DirY, DirZ;
            public double StartX, StartY, StartZ;

            /// How many times this throw has been thrown again, which is what makes the log say
            /// "repeat 2 of ..." rather than a second copy of the same line.
            public int Repeats;

            /// The release angle as an angle above the aim: what a repeat arms, and NaN when the
            /// aim was never recorded.
            public double AngleAboveAimDeg =>
                double.IsNaN(AimDeg) || double.IsNaN(ElevDeg) ? double.NaN : ElevDeg - AimDeg;

            public bool HasAngleAboveAim => !double.IsNaN(AngleAboveAimDeg);
        }

        /// The throw the last disc flew. Null until a throw has been released in this session: a
        /// repeat asks for the throw you made, and a session that has not thrown one has nothing to
        /// repeat. It is deliberately not kept in the config file - a throw left in a file would be
        /// the throw the next session repeats, which is the stale-throw mistake this mod already
        /// refuses to make about the launch values.
        internal static Signature Last;

        /// How many discs have flown this session, which is the number in a signature's `Seq`.
        private static long _seq;

        /// Set when a press arms a repeat, and cleared only by `Clear`. It is NOT what says whether
        /// the disc now releasing carries a repeat's numbers - `LaunchTuner` reads that off
        /// `LaunchOverride.ThrowId`, because a Tech Disc throw arriving after a press arms its own
        /// numbers over the same memory, and a flag left set from the press would put that throw's
        /// angle above an aim instead of on the base the config's mode asks for. It is kept because
        /// "what did the last press ask for" is a fact a reader of the harness wants, and because a
        /// press whose release the game refused leaves its numbers armed for the next disc - that
        /// disc is still the throw this press repeated.
        internal static bool Repeating;

        /// What `LaunchState.Source` says for the throw being armed, kept for `LaunchTuner` to put on
        /// the launch state: the throw it repeats and how many times it has been thrown.
        internal static string ArmedSourceLabel;

        /// The angle a repeat armed onto `LaunchOverride.LaunchAngle`: degrees above the aim when
        /// the aim was recorded, the absolute elevation when it was not (which `RepeatIsAbsolute`
        /// says, and which `LaunchTuner` then throws in Replace shape rather than adding to an aim
        /// nobody read).
        internal static float ArmedAngleDeg = float.MinValue;
        internal static bool RepeatIsAbsolute;

        /// The number of the repeat being armed, held until its disc actually flies.
        private static int _pendingRepeats;

        /// A throw flew. A disc thrown with a repeat's numbers does not become the new "last
        /// throw": the throw being repeated stays the thing on record, so a second press of the key
        /// repeats the same throw and says so, rather than repeating a copy and climbing
        /// "repeat of repeat of ...".
        internal static Signature NoteThrow(string source, string throwId, double mph, double rpm,
                                           double discHyzerDeg, double noseDeg, double oatDeg,
                                           double elevDeg, double aimDeg, bool forehand, bool lefty,
                                           bool putt, string disc, double dx, double dy, double dz,
                                           double sx, double sy, double sz)
        {
            if (IsRepeatSource(source))
            {
                if (Last != null && _pendingRepeats > 0) Last.Repeats = _pendingRepeats;
                _pendingRepeats = 0;
                return Last;
            }

            var s = new Signature
            {
                Seq = ++_seq,
                Source = source ?? "game controls",
                ThrowId = throwId,
                Mph = mph,
                Rpm = rpm,
                DiscHyzerDeg = discHyzerDeg,
                NoseDeg = noseDeg,
                OatDeg = oatDeg,
                ElevDeg = elevDeg,
                AimDeg = aimDeg,
                Forehand = forehand,
                Lefty = lefty,
                Putt = putt,
                Disc = disc,
                DirX = dx, DirY = dy, DirZ = dz,
                StartX = sx, StartY = sy, StartZ = sz,
            };
            Last = s;
            _pendingRepeats = 0;
            return s;
        }

        /// Forget the throw on record. The harness's own reset, and what a run that wants a clean
        /// slate asks for; nothing in normal play calls it.
        internal static void Clear()
        {
            Last = null;
            _seq = 0;
            _pendingRepeats = 0;
            Repeating = false;
            ArmedAngleDeg = float.MinValue;
            RepeatIsAbsolute = false;
            ArmedSourceLabel = null;
        }

        /// Whether a launch state came from the repeat key. Said from `LaunchState.Source`, which
        /// is this disc's own record of what threw it, rather than from `Repeating`: numbers armed
        /// by a press that a putt swing refused are not a repeated throw on a disc.
        internal static bool IsRepeatSource(string source) =>
            source != null && source.StartsWith(RepeatSourcePrefix, StringComparison.OrdinalIgnoreCase);

        /// Whether there is a throw to repeat, and why there is not when there isn't.
        internal static bool HasThrow(out string whyNot)
        {
            if (Last == null)
            {
                whyNot = "no throw has flown this session, so there is nothing to repeat " +
                         "(throw one first, with the game's controls or with your Tech Disc)";
                return false;
            }
            whyNot = null;
            return true;
        }

        /// The id a repeat is keyed by: the throw it repeats and how many times it has been thrown.
        internal static string ReplayIdOf(Signature s, int repeatNumber) =>
            ReplayIdPrefix + s.Seq + "-" + repeatNumber;

        /// What `LaunchState.Source` says for a repeated throw: which throw it repeats, so a launch
        /// line reads `source=repeat 2 of techdisc throw 1795136250` and a game swing that was
        /// repeated reads `source=repeat 1 of game controls`.
        internal static string SourceLabelOf(Signature s, int repeatNumber) =>
            RepeatSourcePrefix + repeatNumber + " of " + (s.Source ?? "game controls");

        /// The throw as the API would state it: the game's numbers restated in the API's
        /// conventions through the three sign switches as they are set now, so the mapping in
        /// `TechDiscThrowState.ApplyInputs` writes the numbers the original disc was given.
        ///
        /// `launchAngle` is the throw's elevation above the horizontal, which is what the flight
        /// endpoint wants; the angle ARMED onto the disc is the angle above the aim, and
        /// `Arm` says so where it writes it.
        ///
        /// There is no `throwTime`: a repeat is not a throw that happened, and a record claiming a
        /// time would read as a recent one wherever a recency rule is applied - the same reason a
        /// measurement row carries none. There is no `wobble` either: the API's wobble is not the
        /// game's off-axis torque, which the game derives from the swing's accuracy and which
        /// `LaunchTuner` takes from the config for every throw.
        internal static string ApiJsonOf(Signature s, bool invertHyzer, bool invertSpin, bool invertNose)
        {
            // The angle on the disc turned back into the angle the mapping takes. HyzerForDisc is
            // its own inverse - one negation, keyed on the same two flags - so a repeat arrives at
            // the same disc number the original disc carried, whatever those flags were.
            double armedHyzer = TechDiscThrowState.HyzerForDisc((float)s.DiscHyzerDeg, s.Forehand, s.Lefty);
            double apiHyzer = invertHyzer ? -armedHyzer : armedHyzer;

            // The magnitude, in whichever sign the switch says the game's RPM is written with. The
            // mapping takes the magnitude of what it is handed, so the sign here decides the sign on
            // the disc and nothing else.
            double apiSpin = Math.Abs(s.Rpm) * (invertSpin ? -1f : 1f);

            // The game's nose is nose-down positive; the API's is nose-up positive.
            double apiNose = invertNose ? -s.NoseDeg : s.NoseDeg;

            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"id\":\"").Append(ReplayIdOf(s, s.Repeats + 1)).Append("\",");
            sb.Append("\"speedMph\":").Append(Fmt(s.Mph)).Append(',');
            sb.Append("\"spinRpm\":").Append(Fmt(apiSpin)).Append(',');
            sb.Append("\"hyzerAngle\":").Append(Fmt(apiHyzer)).Append(',');
            sb.Append("\"noseAngle\":").Append(Fmt(apiNose)).Append(',');
            sb.Append("\"launchAngle\":").Append(Fmt(s.ElevDeg)).Append(',');
            sb.Append("\"primaryType\":\"").Append(PrimaryTypeOf(s)).Append("\",");
            sb.Append("\"secondaryType\":\"Replay\",");
            sb.Append("\"handedness\":\"").Append(s.Lefty ? "LEFT" : "RIGHT").Append("\",");
            // No `flightNumbers`: a repeat's path is asked for the disc the game is about to throw,
            // which is the disc the path gets played back onto - SimulatedFlight asks every throw that
            // is not a measurement row for exactly that. The numbers the throw it repeats carried
            // describe the disc that one flew, which is a different disc whenever the game has since
            // dealt another mold, and a path for that disc would be refused at the release.
            sb.Append("\"discPresetId\":\"replay\",");
            sb.Append("\"client\":\"repeat-key\",");
            sb.Append("\"tags\":[\"repeat\"]");
            sb.Append('}');
            return sb.ToString();
        }

        /// The throw's own classification, in the API's words: `putt` for a putt - which is what
        /// makes `TechDiscThrowState.IsPutt` say a repeat's numbers belong on a putt swing - and
        /// otherwise the arm and the hand the disc was built with, so `ThrowRecord.Forehand` and
        /// `ThrowRecord.Lefty` read back what the original disc carried and the stance switch asks
        /// for the arm the original throw was thrown with.
        internal static string PrimaryTypeOf(Signature s)
        {
            if (s.Putt) return "putt";
            return (s.Lefty ? "LH" : "RH") + (s.Forehand ? "FH" : "BH");
        }

        /// What the box prints under the numbers for a repeat, in the place the disc's name would
        /// be: which throw is being thrown again, with the disc it flew on. `TechDiscThrowState.
        /// Register` takes this as the disc label and the panel prints no disc line, so it is the
        /// log's and the reader's sentence rather than the box's.
        internal static string DiscLabelOf(Signature s, int repeatNumber) =>
            "repeat " + repeatNumber + " of throw " + (s.ThrowId ?? "?") +
            " (" + (string.IsNullOrEmpty(s.Disc) ? "unknown disc" : s.Disc) + ")";

        /// The one line that says what is being repeated, for the log: the numbers as the disc left
        /// with them, the arm and hand, and the angle above the aim.
        internal static string Describe(Signature s)
        {
            var sb = new StringBuilder();
            sb.Append(Fmt(s.Mph)).Append(" mph, ").Append(Fmt(s.Rpm)).Append(" rpm, ")
              .Append("hyzer ").Append(Angle(s.DiscHyzerDeg)).Append(", nose ").Append(Angle(s.NoseDeg))
              .Append(", elev ").Append(Angle(s.ElevDeg)).Append(", aim ").Append(Angle(s.AimDeg));
            if (s.HasAngleAboveAim) sb.Append(" = ").Append(Angle(s.AngleAboveAimDeg)).Append(" above the aim");
            sb.Append(s.Putt ? ", putt" : s.Forehand ? ", forehand" : ", backhand");
            sb.Append(s.Lefty ? ", left-hand" : ", right-hand");
            sb.Append(", disc ").Append(string.IsNullOrEmpty(s.Disc) ? "?" : s.Disc);
            return sb.ToString();
        }

        /// The spin's sign, said when the switch in force cannot write the sign the disc left with.
        /// The mapping takes a magnitude, so a repeat always gets the throw's RPM; only its sign can
        /// be moved by `TechDisc.InvertSpin`, and the game's RPM is positive for every throw
        /// measured here, so this is a config that has been edited rather than a case.
        internal static string SpinSignNote(Signature s, bool invertSpin)
        {
            if (Math.Abs(s.Rpm) < 1e-6) return null;
            var written = Math.Abs(s.Rpm) * (invertSpin ? -1f : 1f);
            if (Math.Sign(written) == Math.Sign(s.Rpm)) return null;
            return "the throw left with " + Fmt(s.Rpm) + " rpm and TechDisc.InvertSpin writes a repeat's " +
                   "spin as " + Fmt(written) + ", so the magnitude repeats and the sign follows the switch";
        }

        /// The angle to arm onto `LaunchOverride.LaunchAngle`: the recorded angle above the aim, or
        /// the recorded elevation itself when no aim was recorded - `RepeatIsAbsolute` says which,
        /// and `LaunchTuner` throws an absolute angle in Replace shape so it is not added to an aim
        /// nobody read. `float.MinValue` is "arm nothing": a throw whose elevation was never read
        /// keeps the game's own angle rather than inventing one.
        internal static float ArmAngleDeg(Signature s, out bool absolute)
        {
            absolute = false;
            if (s == null) return float.MinValue;
            if (s.HasAngleAboveAim) return (float)s.AngleAboveAimDeg;
            if (double.IsNaN(s.ElevDeg)) return float.MinValue;
            absolute = true;
            return (float)s.ElevDeg;
        }

        /// Arm the throw the key asked for: register it the way a Tech Disc throw registers, put its
        /// numbers on the launch override through the same mapping a Tech Disc throw goes through,
        /// and say what went on. Returns false and changes nothing when there is no throw to repeat.
        ///
        /// <paramref name="write"/> is the writer - in the game, `LaunchOverride.Arm` - exactly as
        /// `TechDiscLink.ApplyToLaunch` hands one, so the mapping the panel prints is the mapping
        /// this throw goes through too.
        internal static bool TryArm(bool invertHyzer, bool invertSpin, bool invertNose,
                                   bool replaceLaunchMode, Func<string, float, bool> write,
                                   out string id, out string sourceLabel, out string discLabel,
                                   out string numbersWritten, out string said, out ThrowRecord record)
        {
            id = null; sourceLabel = null; discLabel = null; numbersWritten = ""; said = null;
            record = null;
            string whyNot;
            if (!HasThrow(out whyNot)) { said = whyNot; return false; }

            var s = Last;
            var n = s.Repeats + 1;
            id = ReplayIdOf(s, n);
            sourceLabel = SourceLabelOf(s, n);
            discLabel = DiscLabelOf(s, n);

            record = ThrowRecord.FromJson(ApiJsonOf(s, invertHyzer, invertSpin, invertNose));
            if (record == null)
            {
                said = "the throw could not be restated as a record, so nothing was armed";
                return false;
            }

            // The same two calls a Tech Disc throw goes through, in the same order, so a repeat's
            // numbers reach the disc by the mapping the panel prints rather than by a second one.
            TechDiscThrowState.Register(record, discLabel);
            numbersWritten = TechDiscThrowState.ApplyInputs(record, invertHyzer, invertSpin, invertNose,
                                                            replaceLaunchMode, write);

            // The launch angle is the one number a repeat cannot arm as it was reported. The record
            // carries the elevation above the horizontal - which is what the flight endpoint is
            // asked for - and the disc takes the angle above the aim this lie is holding.
            bool absolute;
            ArmedAngleDeg = ArmAngleDeg(s, out absolute);
            RepeatIsAbsolute = absolute;
            // float.MinValue is LaunchOverride's own "not armed", so a throw whose elevation was
            // never read leaves the game's own angle standing rather than arming a made-up one.
            LaunchOverride.LaunchAngle = ArmedAngleDeg;

            LaunchOverride.ThrowId = id;
            Repeating = true;
            ArmedSourceLabel = sourceLabel;
            _pendingRepeats = n;

            said = sourceLabel + ": " + Describe(s);
            var spin = SpinSignNote(s, invertSpin);
            if (spin != null) said += " - " + spin;
            if (!absolute && !double.IsNaN(s.OatDeg) && s.OatDeg != 0.0)
                said += " - the wobble the throw left with (" + Fmt(s.OatDeg) +
                        ") is not repeated: the game derives off-axis torque from the swing's accuracy";
            return true;
        }

        private static string Fmt(double v) =>
            double.IsNaN(v) ? "nan" : v.ToString("0.###", CultureInfo.InvariantCulture);

        /// A signed angle in the log's shape: "+5.0", "-0.2", "0.0" - a zero that moved nothing
        /// keeps no sign, the same rule the panel's numbers follow.
        private static string Angle(double v) =>
            double.IsNaN(v) ? "not read"
                            : v.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
    }
}
