// The Tech Disc throw that is registered right now - the one whose numbers are on the
// game's launch interface - in the shape the on-screen panel reads it.
//
// PanelBlock is the panel's whole throw block: a label and a number per input, one line
// each, with the state of the throw on the block's first line and the distance the game
// scored for the disc that flew with those numbers under them. It is deliberately spare -
// the panel is a box on the left edge and the game's
// own UI keeps the rest of the screen - so a line gives the number Tech Disc reported and
// nothing else: the translation into what the game's engine was finally given used to be on
// these lines (`spin -972.1 rpm -> 972.1`, `(game)`, the launch line's aim and sum) and is
// now only in the throw's log line. The block is seven lines at most, because the box's body
// rect holds nine and the engine line and the angle line sit above it: an eighth line here
// pushed the launch angle out of that rect once already, and the launch angle is the one
// number a person looks for.
//
// Why this exists as its own thing: a throw arrives as a ThrowRecord, its numbers are
// written onto the launch override, and after that the only trace of them was a line in
// the log. The panel has to say what the disc will leave with *now*, so the registered
// throw is held here: what the Tech Disc reported, what was written onto the game's
// Throw, which reported values the game kept for itself, and whether a disc has already
// flown with them.
//
// The mapping from an API value to a game value - magnitude for spin, the sign switches,
// "added to your aim" versus "the whole launch angle" - lives here rather than in the
// link, because the panel and the disc have to agree about it. One of those switches is
// decided at the release rather than at the arrival, because only the disc knows it: a
// forehand throw negates its hyzer angle (HyzerForDisc), and LaunchTuner reports the number
// back here (RecordReleaseValue) so what this state holds is the number the disc left with.
// The box no longer prints that number - it prints what Tech Disc reported - but the record
// is what the log line and any later reading of the throw are built from. That also makes it
// the one piece of this mod that can be checked without Unity: tools\panel-test.cmd runs the
// mapping and the panel's text over a stub throw, including the low-speed attempt, a throw
// missing one number, and ApplyThrowToLaunch off.
//
// Nothing here writes to the game or decides anything. TechDiscLink registers a throw as
// it handles one and hands it to ApplyInputs; LaunchTuner marks which throw actually flew
// through LaunchState.ThrownThrowId; StatusHud prints PanelBlock. It is display state,
// cleared when the link stops, so the panel cannot keep pointing at numbers no disc will
// take.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscInput
{
    internal static class TechDiscThrowState
    {
        /// <summary>
        /// One value the Tech Disc reported that the game can take, as the API sent it and
        /// as it was written onto the disc. A value the throw did not carry, or that was not
        /// written, is null - and the panel says so rather than showing a zero, because a
        /// zero would read like a measurement of 0.
        /// </summary>
        internal sealed class Input
        {
            /// What the API calls it: "speedMph", "spinRpm", "hyzerAngle", "noseAngle", "launchAngle".
            internal string ApiName;
            /// The short word the panel leads the line with: "speed", "spin", "hyzer", "nose", "launch".
            internal string Word;
            /// "mph", "rpm", "°".
            internal string Unit;
            /// The value in the API's own sign.
            internal double? Reported;
            /// The value written onto the game's Throw, in the game's sign. Null = the game kept its own.
            /// It is what the throw's log line and any later reading of the throw are built
            /// from; the box prints only Reported, because the mapping is the mod's business.
            internal float? Written;
            /// Whether the value's sign is part of its meaning, so the panel keeps the sign
            /// on an angle and drops it on a speed.
            internal bool Signed;
        }

        /// The order the game's launch values are written in, which is the order the log line
        /// has always listed them in. The panel lists them in Inputs order instead, which is
        /// the order a reader expects: speed, spin, hyzer, nose, launch.
        internal static readonly string[] WriteOrder =
        {
            "speedMph", "hyzerAngle", "noseAngle", "launchAngle", "spinRpm",
        };

        internal static bool Registered;
        internal static string ThrowId;
        internal static long ThrowTimeMs;
        internal static bool HasTime;
        /// The API's low-speed rule: under 10 mph it sends an attempt with speed only.
        internal static bool LowSpeed;
        internal static double? LowSpeedMph;
        /// Whether any number went onto the launch override.
        internal static bool WrittenToDisc;
        /// Why they did not, when they did not (ApplyThrowToLaunch off, or nothing in the throw).
        internal static string WhyNotWritten;
        /// primaryType / secondaryType, e.g. "RHBH / Hyzer".
        internal static string ThrowType;
        /// Which arm the throw this state holds was thrown with - true forehand, false
        /// backhand, null when its record named none. It is what ThrowStyle is asked to line
        /// the game up for, and it is the throw's own arm, not the game's stance: the stance
        /// is ThrowStyle.ArmWord, which is where a switch shows up.
        internal static bool? Forehand;
        /// <summary>
        /// Which hand the throw this state holds was made with - true left-hand, false
        /// right-hand, null when its record named neither. It is not a number the disc takes: the
        /// game's throwing hand is the player's own setting, and this is what the box's warning
        /// line and the log's warning line are read against (`HandMismatchLine`,
        /// `HandMismatchLog`). The arm still switches for a throw whose hand the game is not in -
        /// the arm is the throw's arm, and the warning says the hand is what is left wrong.
        /// </summary>
        internal static bool? Lefty;
        /// Whether the throw the Tech Disc reported is a putt. A putt swing takes a putt's
        /// numbers and refuses a drive's, and this is what tells the two apart at the release.
        internal static bool IsPutt;
        /// The disc the throw was made with, named from the account's presets when they were
        /// read. It is deliberately not on the panel: the disc that flies is the hole's, not the
        /// one Tech Disc had in hand, so naming it on the box only invites a comparison that
        /// means nothing. It stays here for whoever wants it, and the launch log line names the
        /// disc that actually left the hand.
        internal static string Disc;
        /// Wobble arrives with every throw; the game's off-axis torque is left to the game, so
        /// the panel names it as reported-and-not-used rather than leaving it unmentioned.
        internal static double? WobbleDeg;
        internal static readonly List<Input> Inputs = new List<Input>();

        /// <summary>
        /// Take the throw as the API sent it. Called once per throw the link handles, before
        /// anything is written.
        /// <paramref name="disc"/> is the disc the throw was made with, named by the link
        /// from the account's presets; it may be null when nothing is known.
        /// </summary>
        internal static void Register(ThrowRecord t, string disc)
        {
            Clear();
            if (t == null) return;

            Registered = true;
            ThrowId = t.Id;
            HasTime = t.HasThrowTime;
            ThrowTimeMs = t.ThrowTimeMs;
            LowSpeed = t.IsLowSpeed;
            LowSpeedMph = t.SpeedMph;
            WobbleDeg = t.WobbleDeg;
            Disc = disc;
            ThrowType = TypeOf(t);
            Forehand = t.Forehand;
            Lefty = t.Lefty;
            IsPutt = string.Equals(t.PrimaryType, "putt", StringComparison.OrdinalIgnoreCase);

            Inputs.Add(new Input
            {
                ApiName = "speedMph", Word = "speed", Unit = "mph",
                Reported = t.SpeedMph,
            });
            Inputs.Add(new Input
            {
                ApiName = "spinRpm", Word = "spin", Unit = "rpm",
                Reported = t.SpinRpm,
            });
            Inputs.Add(new Input
            {
                ApiName = "hyzerAngle", Word = "hyzer", Unit = "°", Signed = true,
                Reported = t.HyzerDeg,
            });
            Inputs.Add(new Input
            {
                ApiName = "noseAngle", Word = "nose", Unit = "°", Signed = true,
                Reported = t.NoseDeg,
            });
            Inputs.Add(new Input
            {
                ApiName = "launchAngle", Word = "launch", Unit = "°", Signed = true,
                Reported = t.LaunchDeg,
            });
        }

        /// <summary>
        /// The throw's numbers onto the game's launch values: for every value the throw
        /// reported, work out the value the game takes - the magnitude of a signed spin, the
        /// sign switches, the launch angle added to or replacing the aim - hand it to
        /// <paramref name="write"/> and record what went in. The link supplies the writer
        /// (the launch-override memory); nothing else decides the mapping, so the panel's
        /// numbers are the numbers on the disc by construction.
        /// </summary>
        /// <returns>The log line's list of what was written (" mph=58.3 hyzer=10.0 ..."),
        /// empty when the throw carried nothing the game can take.</returns>
        internal static string ApplyInputs(ThrowRecord t, bool invertHyzer, bool invertSpin,
                                          bool invertNose, bool replaceLaunchMode, Func<string, float, bool> write)
        {
            if (t == null || !Registered) return "";

            var written = "";
            foreach (var name in WriteOrder)
            {
                var i = Find(name);
                if (i == null || !i.Reported.HasValue) continue;

                float v = (float)i.Reported.Value;
                switch (i.ApiName)
                {
                    case "spinRpm":
                        // Tech Disc reports backspin as negative; the game's launchRPM is
                        // positive unless TechDisc.InvertSpin says otherwise. The two numbers
                        // are the log line's (`spin=-972.1` in, `rpm=972` written); the box
                        // prints only what the throw reported.
                        v = Math.Abs(v) * (invertSpin ? -1f : 1f);
                        break;
                    case "hyzerAngle":
                        // A sign switch is a number change, so the log line's list says it.
                        // Measured in play: the reported positive hyzer drifts an RHBH disc
                        // left, which is a hyzer, so the game's sign is the API's sign. The
                        // forehand negation is deliberately not here: it belongs to the disc
                        // that leaves, and only the game knows which style it is thrown with -
                        // HyzerForDisc and LaunchTuner carry that part.
                        v = invertHyzer ? -v : v;
                        break;
                    case "noseAngle":
                        // The two conventions are mirror images. Tech Disc gives nose-up as
                        // positive, as disc golf says it; the game's initialNoseAngle is added
                        // to the disc's world X euler in DiscBehaviour.Throw, and Unity tilts a
                        // transform downward for a positive X, so its positive is nose DOWN.
                        // Writing the reported number as it came pitched the disc nose-down into
                        // its own climb - the flight the panel called a 213 ft throw landed at
                        // 101 ft, skimming the ground - so the sign is flipped by default
                        // (TechDisc.InvertNose). The number the disc took is said in the log
                        // line (`nose=-9.2`); the box prints the throw's `nose +9.2°`.
                        v = invertNose ? -v : v;
                        break;
                    case "launchAngle":
                        // Add or Replace belongs to the release-angle line, not to this one:
                        // this line is the throw's own launchAngle.
                        break;
                }

                if (write == null || !write(i.ApiName, v)) continue;

                i.Written = v;
                WrittenToDisc = true;
                var logName = i.ApiName == "launchAngle" ? "elev" : i.ApiName == "speedMph" ? "mph"
                            : i.ApiName == "spinRpm" ? "rpm"
                            : i.ApiName == "hyzerAngle" ? "hyzer" : "nose";
                written += $" {logName}={v.ToString("0.0", CultureInfo.InvariantCulture)}";
            }

            if (written.Length == 0)
                MarkNotWritten("this throw carried no numbers");

            return written;
        }

        /// <summary>
        /// The hyzer angle a disc actually takes: the mapped angle, negated when the disc is a
        /// forehand disc **or** a left-hand one. The game tilts `Throw.initialHyzerAngle` into the
        /// disc's local Z (`transform.localEulerAngles.z += t.initialHyzerAngle` in
        /// `DiscBehaviour.Throw`) and mirrors only a throw's SPIN with the arm and the hand - so
        /// the angle that fades a right-handed backhand disc left has to be turned over to fade on
        /// the mirrored side, and the two things that make a throw the mirror of that one are the
        /// arm and the hand, each on its own. The right-handed forehand's flight below is from the
        /// arm section of `plans\techdisc-implementation.md`; the rest of it is from that file's
        /// section on the throwing hand.
        ///
        /// <paramref name="forehand"/> and <paramref name="lefty"/> are the DISC's own flags at the
        /// release - `Throw.forehand` and `Throw.lefty`, the second following
        /// `SettingsManager.LeftyMode` - not what the Tech Disc record named. A left-handed throw
        /// arriving while the game throws right-handed is built as a right-handed disc, which is
        /// what its warning says it will fly as, so its tilt follows the hand the disc was built
        /// with and the warning is what tells the player the flight is not their throw's.
        ///
        /// Measured on Canon Park 1's tee on 2026-11-30, one disc (the Explorer), the same armed
        /// numbers every time (58.3 mph, 1120 rpm, hyzer +10, nose +4, launch +7, course tilt
        /// dropped, `InvertNose` on, `InvertHyzer` and `InvertSpin` off), Lefty mode set from the
        /// harness key. What is read off these runs is the **side**, not the size: the drift a run
        /// reports moves with where the game had the aim at that lie and with what the disc hit on
        /// the way - the same armed numbers came out 62.5 ft along the line in one run and 306.7 ft
        /// along in another - and the side is what the rule is keyed on.
        ///
        /// <code>
        ///   right-handed disc                                  left-handed disc
        ///   backhand  hyzer->+10.0  drift 22.7 ft LEFT   backhand  hyzer->+10.0  drift 24.5 ft LEFT
        ///                                          backhand  hyzer->-10.0  drift 67.5 ft RIGHT (after the rule below)
        ///   forehand  hyzer->-10.0  drift 36.9 ft RIGHT  forehand  hyzer->-10.0  drift 11.5 ft LEFT
        ///   game controls, hyzer 0.0, lefty=False: 36.1 ft LEFT   game controls, hyzer 0.0, lefty=True: 20.5 ft RIGHT
        /// </code>
        ///
        /// The spin side is the game's, and it mirrors with both: the probe read
        /// `ThrowAngles.SpinDirection(false,false)=1`, `(false,true)=-1`, `(true,false)=-1`,
        /// `(true,true)=1` - the same XOR as `Throw.SpinDirection()` - and
        /// `ThrowAngles.RollerSide(PlayerStandstillDriveSettings, false)=-1` against `(..., true)=1`.
        /// The last line above is the same fact as a flight: a left-handed disc with nothing
        /// tilted fades on the mirrored side of the line from a right-handed one, all by itself.
        ///
        /// The tilt does not do that. A left-handed backhand disc given the right-handed disc's
        /// `+10` faded LEFT, not right, so the game's tilt is the same world tilt in either hand and
        /// a left-handed throw's angle needs turning over to fade on its own side - and turned over
        /// it measured 67.5 ft RIGHT, the mirror the rule aims at. A left-handed forehand disc given
        /// the forehand's `-10` faded LEFT, which is the mirror of the right-handed forehand's
        /// 36.9 ft RIGHT, so that one needs no more than the forehand negation it already had.
        /// Handing each flag its own negation - one negation, not two, for a left-handed forehand -
        /// puts all four flights on their mirrored sides.
        ///
        /// What is assumed rather than measured is that Tech Disc's `hyzerAngle` says the tilt as
        /// its thrower made it, which is what makes the mirror the thing to aim at: the schema
        /// calls the value "corrected for display" and says nothing about handedness
        /// (`plans\techdisc-api-v2.md`), and no left-hand throw has arrived from a real device to
        /// check that against - the left-hand records here are the stub's own.
        ///
        /// A 0-degree disc stays 0 rather than becoming -0, so neither the log line nor the box
        /// prints a minus sign for an angle that did not move.
        /// </summary>
        internal static float HyzerForDisc(float angle, bool forehand, bool lefty) =>
            (forehand || lefty) && angle != 0f ? -angle : angle;

        /// <summary>
        /// Why a disc took a negated hyzer, in the words the log prints next to the number: the
        /// arm, the hand, or both - and null when nothing was turned over. One negation covers
        /// `HyzerForDisc`'s two reasons, so a disc that is both says both rather than claiming two
        /// negations it did not get.
        /// </summary>
        internal static string HyzerNegatedBecause(bool forehand, bool lefty)
        {
            if (forehand && lefty) return "forehand and left-hand disc";
            if (forehand) return "forehand";
            if (lefty) return "left-hand disc";
            return null;
        }

        /// <summary>
        /// Say what the disc really took for a value this throw reported, when the release
        /// changed the number that was armed - the forehand hyzer negation is the one such
        /// change. A value this throw did not arm is left alone: the record must not point a
        /// throw's number at a disc that threw with the game's own value or the config file's.
        /// The box no longer shows these numbers - it shows what Tech Disc reported - so this
        /// is the state the log line and a later reading of the throw are read from.
        /// </summary>
        internal static void RecordReleaseValue(string apiName, float value)
        {
            if (!WrittenToDisc) return;
            var i = Find(apiName);
            if (i == null || !i.Reported.HasValue || i.Written == null) return;
            i.Written = value;
        }

        /// The reasons the panel is given for numbers that arrived and were not put on the
        /// disc, in the few words the panel has room for: they follow "not armed -" on one
        /// line. They are here rather than in the link so the panel's text and the check of
        /// it read the one string, and so a line stays short enough for the panel's width.
        internal const string NotWrittenSwitch =
            "ApplyThrowToLaunch is off";
        internal const string NotWrittenLowSpeed =
            "a below-10 mph attempt";
        /// A throw older than TechDisc.RecentWindowSec: it arrived late, it is not a throw
        /// made at this lie, and its numbers are never armed for one.
        internal const string NotWrittenStale =
            "older than the recent window";
        /// The game threw a putt and the Tech Disc's throw is a drive: a drive's numbers are
        /// not put on a putt. A Tech Disc putt keeps its own numbers, so this is only said
        /// when what was armed is a drive.
        internal const string NotWrittenPutt =
            "the game threw a putt";

        /// <summary>Say why the reported numbers did not reach the disc.</summary>
        internal static void MarkNotWritten(string why)
        {
            WrittenToDisc = false;
            WhyNotWritten = why;
            // Numbers that were armed and are then dropped - a putt took the disc, a throw
            // arrived outside the recent window - must not keep showing an arrow to a value
            // the disc did not take. The reported value stays; what went onto the disc does not.
            foreach (var i in Inputs) i.Written = null;
        }

        /// <summary>Drop it: the panel goes back to "no throw from Tech Disc yet".</summary>
        internal static void Clear()
        {
            Registered = false;
            ThrowId = null;
            ThrowTimeMs = 0;
            HasTime = false;
            LowSpeed = false;
            LowSpeedMph = null;
            WrittenToDisc = false;
            WhyNotWritten = null;
            ThrowType = null;
            Forehand = null;
            Lefty = null;
            IsPutt = false;
            Disc = null;
            WobbleDeg = null;
            Inputs.Clear();
        }

        private static Input Find(string apiName)
        {
            foreach (var i in Inputs)
                if (i.ApiName == apiName) return i;
            return null;
        }

        private static string TypeOf(ThrowRecord t)
        {
            if (string.IsNullOrEmpty(t.PrimaryType)) return null;
            return string.IsNullOrEmpty(t.SecondaryType) ? t.PrimaryType : t.PrimaryType + " / " + t.SecondaryType;
        }

        /// <summary>
        /// "forehand" or "backhand" for the throw this state holds, null when its record named
        /// no arm. It names the arm the throw was made WITH; the arm the game is lined up in is
        /// ThrowStyle.ArmWord, and the two differ exactly while a switch is owed.
        /// </summary>
        internal static string ArmWord()
        {
            return Forehand.HasValue ? ArmStyleRule.ArmWord(Forehand.Value) : null;
        }

        /// <summary>
        /// "lefty" or "righty" for the hand this names, null when it names none. One word, because
        /// the status line is already as long as the box is wide and the hand is a state of the
        /// game rather than a number to read.
        /// </summary>
        internal static string HandWord(bool? lefty) =>
            lefty == null ? null : lefty.Value ? "lefty" : "righty";

        /// <summary>
        /// What the box's status line holds: ~58 characters, which is the box's 410 px at the
        /// status font's 14 px (this build's font is about half an em wide per character, so 7 px
        /// at 14 px and ~10 px at the body font's 20 px, where the same arithmetic gives the 41
        /// characters the throw block is kept under). It is here rather than in StatusHud because
        /// the line now carries the arm AND the hand, and `tools\panel-test.cmd` checks the width
        /// of the line the box actually draws.
        /// </summary>
        internal const int StatusMaxChars = 58;

        /// <summary>
        /// The box's status line: what the link is doing, then the arm the game is lined up to
        /// throw with, then the hand the game throws with. The two words at the end are the game's
        /// own state - `InputHandler.CurrentInputStyle` and `SettingsManager.LeftyMode` - so the
        /// hand word moves when the player changes the setting on the settings screen, exactly as
        /// the arm word moves with the game's own F key.
        ///
        /// The link's words give way to the two when they together are wider than the box - `Text`
        /// clips to its rect rather than growing - because the arm and the hand are what a throw
        /// that flew wrong is looked for on the screen.
        /// </summary>
        internal static string StatusLine(string link, string armWord, string handWord)
        {
            var head = link ?? "";
            var tail = "";
            if (!string.IsNullOrEmpty(armWord)) tail += "  arm " + armWord;
            if (!string.IsNullOrEmpty(handWord)) tail += "  " + handWord;
            if (tail == "") return head;
            // The two spaces before each word belong between words, so a line with nothing in
            // front of them - no link words yet, or link words cut to nothing by the width -
            // starts at its first word rather than at a gap.
            if (head.Length == 0) return tail.TrimStart();
            if (head.Length + tail.Length > StatusMaxChars)
                head = Short(head, Math.Max(0, StatusMaxChars - tail.Length));
            return head.Length == 0 ? tail.TrimStart() : head + tail;
        }

        /// <summary>Cut a line to what fits, the way the link cuts its own error words.</summary>
        private static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return max <= 1 ? "" : s.Substring(0, max - 1) + "~";
        }

        /// <summary>
        /// The hand warning on the box, at the status font: as many characters as the key note
        /// under the numbers was measured at (48 characters, about 373 px of the rect's 410 px,
        /// read off a screenshot with the whole line drawn). The warning is the box's second line
        /// of small type and the only one of the two that is a problem rather than a reading, so
        /// it keeps the same budget rather than pushing the numbers out of their rect.
        /// </summary>
        internal const int WarnMaxChars = 48;

        /// <summary>
        /// The key note under the throw's numbers - the box's one line that offers an action
        /// rather than reporting a state. It names the keys of the three controls the box belongs
        /// to: the arrows that aim, the step to the side and back to the lie, and the one key that
        /// moves the flight selection to its next option.
        ///
        /// It is here rather than in StatusHud for the reason the status line is: `Text` clips to
        /// its rect rather than growing, and the note now carries a key that `Controls.EngineKey`
        /// can rename, so the width is a function of what the config holds. It keeps
        /// `WarnMaxChars` - the 48 characters the note was read at on screen, about 373 px of the
        /// rect's 410 px - and the two forms are the note with room for the key's name and the
        /// note with a word less, which is what a long key name costs rather than what it pushes
        /// off the box.
        ///
        /// `engineKeyWord` is the key the cycle is bound to, as the input system names it ("P",
        /// "F7", "Tab"), or null/empty when `Controls.EngineKey` names nothing. The note never
        /// names a key that does nothing: with no cycle key the engine part of the line is simply
        /// not there, and the radio in the control panel is the selection's only control.
        /// </summary>
        internal static string KeyHintLine(string engineKeyWord) => KeyHintLine(engineKeyWord, null);

        /// <summary>
        /// The same note with the repeat key on it. `replayKeyWord` is what `Controls.ReplayKey`
        /// names, or null/empty when nothing carries the press - no name, a refused name, or
        /// `Debug.EnableDebugControls` off - and then the repeat half of the line is simply not
        /// there, for the same reason the engine half is not there without a cycle key.
        ///
        /// What gives way when two key names and the three controls will not fit in the box's 48
        /// characters: the repeat half first, because it names a debug control while the engine half
        /// names the line this box prints; then the keys' own words (`backspace` to `bs`, `the lie`
        /// to `lie`); then the name, with the box's `~`. `tools\panel-test.cmd` checks that the
        /// defaults fit whole, and that nothing this returns is wider than the box.
        /// </summary>
        internal static string KeyHintLine(string engineKeyWord, string replayKeyWord)
        {
            const string keys = "arrows aim  z/x/backspace = the lie";
            const string keysShort = "arrows aim  z/x/backspace = lie";
            const string keysTiny = "arrows aim  z/x/bs = lie";
            const string suffix = " engine";
            const string replaySuffix = " repeat";
            const string sep = "  ";

            var word = (engineKeyWord ?? "").Trim();
            var rword = (replayKeyWord ?? "").Trim();
            if (word.Length == 0 && rword.Length == 0) return keys;

            // A repeat on the line is what makes the keys' own wording the thing that can be
            // tightened; without one the two forms this note has always had are kept, so an old
            // config's long engine-key name is clipped exactly where it was clipped before.
            var forms = rword.Length == 0 ? new[] { keys, keysShort } : new[] { keys, keysShort, keysTiny };
            int needE = word.Length == 0 ? 0 : sep.Length + word.Length + suffix.Length;
            int needR = rword.Length == 0 ? 0 : sep.Length + rword.Length + replaySuffix.Length;

            foreach (var k in forms)
                if (WarnMaxChars - k.Length >= needE + needR)
                    return k + (word.Length == 0 ? "" : sep + word + suffix) +
                               (rword.Length == 0 ? "" : sep + rword + replaySuffix);

            // The repeat half gives way, and the widest wording that holds what is left is the one
            // the box keeps - the keys' words are the last thing to go, and the name before them.
            foreach (var k in forms)
            {
                var room = WarnMaxChars - k.Length;
                if (room < sep.Length + 1) continue;
                if (word.Length > 0)
                {
                    if (room >= needE) return k + sep + word + suffix;
                    if (k == forms[forms.Length - 1])
                        return k + sep + Short(word, Math.Max(1, room - sep.Length - suffix.Length)) + suffix;
                }
                else
                {
                    if (room >= needR) return k + sep + rword + replaySuffix;
                    if (k == forms[forms.Length - 1])
                        return k + sep + Short(rword, Math.Max(1, room - sep.Length - replaySuffix.Length)) + replaySuffix;
                }
            }
            return keysTiny;
        }

        /// <summary>
        /// The one line that says a throw's hand and the game's hand are not the same hand, and
        /// what to press: null when both hands are known and agree, or when either is unknown.
        ///
        /// It is a warning and not a switch. The mod never moves `SettingsManager.LeftyMode` on a
        /// throw's behalf - what happens to the game when the player's own setting moves under
        /// them is not known here, and it is a setting the settings screen offers - so the line
        /// names the mismatch, says which way the disc will fly, and points at the setting. It
        /// shows while such a throw is registered, including after its disc has flown, because
        /// that is when the player is wondering why the flight looked wrong.
        /// </summary>
        internal static string HandMismatchLine(bool? throwLefty, bool? gameLefty)
        {
            if (!throwLefty.HasValue || !gameLefty.HasValue || throwLefty == gameLefty) return null;
            return throwLefty.Value
                ? "lefty throw  game right-handed  Lefty mode on"
                : "righty throw  game left-handed  Lefty mode off";
        }

        /// <summary>
        /// The same thing said once in the log, in the sentence a person reads rather than the
        /// four words the box has room for: which throw, which hand it names, which hand the game
        /// is in, what the disc will therefore do, and that nothing was changed. Null when there
        /// is nothing to say.
        /// </summary>
        internal static string HandMismatchLog(string throwId, bool? throwLefty, bool? gameLefty)
        {
            if (!throwLefty.HasValue || !gameLefty.HasValue || throwLefty == gameLefty) return null;
            return "techdisc throw " + (throwId ?? "?") + " was thrown " +
                   (throwLefty.Value ? "left-hand" : "right-hand") + " and the game is in " +
                   (gameLefty.Value ? "left-hand" : "right-hand") + " mode, so the disc will fly " +
                   (gameLefty.Value ? "left-handed" : "right-handed") + " - Lefty mode is on the game's " +
                   "settings screen; nothing here changes it, because that setting is the player's own";
        }

        /// <summary>
        /// The throw block the panel prints: every input the Tech Disc reported for this
        /// throw, one line each, as a label and a number - and under them the distance the game
        /// scored for the disc that flew with those numbers. It is here rather than in StatusHud
        /// so it can be checked without Unity - and so the strings the panel shows are the
        /// strings the check reads. Seven lines at most (the state of the throw, the five inputs
        /// and the distance), which with the engine line and the angle line above it is the nine
        /// the panel's body rect holds, and no line longer than the panel is wide: a `Text`
        /// clips to its rect rather than growing.
        ///
        /// The numbers are what Tech Disc recorded, and nothing else is printed beside them.
        /// The block used to translate each one into the value the game's physics engine was
        /// given - `spin -972.1 rpm -> 972.1`, `nose +6.6° -> -6.6°`, `(game)` on a value the
        /// disc did not take, `(the whole angle)` in Replace mode, and the launch line's
        /// `+ aim -0.1° = +9.1°`. All of that is this mod's arithmetic on the game's engine,
        /// which the person playing has nothing to do with; it is in the throw's log line, and
        /// the mapping itself is still `ApplyInputs`, still checked by tools\panel-test.cmd.
        /// What the box carries is the throw's own numbers and what the game made of them.
        ///
        /// Three things are not on the panel at all: the throw's wobble and the throw's type
        /// (`RHBH / Hyzer`), both named in the throw's log line, and the disc the throw was made
        /// with, which is not the disc this hole is throwing.
        ///
        /// The state of the throw is on the block's first line instead of on a line of its own.
        /// It used to have one: the id and age on a first line, the armed/thrown state on a
        /// second, and the five inputs under them - nine lines with the angle line and the side
        /// step line above, so the last line fell out of the rect and the line that fell out was
        /// the launch angle, which is the one number a person looks for.
        /// </summary>
        /// <param name="ageText">how old the throw is on TechDisc's clock, or null when the
        /// server's clock has not been read yet. Said only while the throw is on the disc: when
        /// it is not, the line carries the reason instead, and the id and age are in the log.</param>
        /// <param name="thrownNow">whether a disc has already been released with these numbers.</param>
        /// <param name="landedM">the distance the game scored for the disc that flew with these
        /// numbers, in metres, or null while no disc has landed with them - the disc is still in
        /// the air, or it never left with them. The distance line is drawn only when it is given,
        /// so the block says nothing about a flight that has not ended.</param>
        internal static string PanelBlock(string ageText, bool thrownNow, double? landedM)
        {
            var sb = new StringBuilder();

            if (!Registered)
            {
                sb.Append("no throw yet");
                return sb.ToString();
            }

            // One line for the state, and the reason comes first when there is one: a throw
            // that is not on the disc is the case where the reason is the whole message, and
            // the id and age are in the throw's log line.
            if (LowSpeed)
                sb.Append("not armed - a ").Append(Num(LowSpeedMph)).Append(" mph attempt");
            else if (!WrittenToDisc)
                sb.Append("not armed - ").Append(WhyNotWritten ?? "nothing to write");
            else
            {
                sb.Append(thrownNow ? "thrown" : "armed").Append("  ").Append(ThrowId ?? "?");
                if (!string.IsNullOrEmpty(ageText)) sb.Append("  ").Append(ageText).Append(" ago");
            }

            if (!LowSpeed)
                foreach (var i in Inputs)
                {
                    sb.Append('\n').Append(i.Word).Append(' ');

                    // The number this throw reported, and nothing about what the game's engine
                    // was finally given for it: a magnitude, a flipped sign, an aim added on and
                    // a value left to the game are this mod's business, and they are all in the
                    // throw's log line.
                    sb.Append(i.Reported.HasValue
                        ? WithUnit(Num(i.Reported, i.Signed), i.Unit)
                        // Never a zero for a value this throw did not carry - "0 rpm" would
                        // read like a measured throw.
                        : "--");
                }

            // What the game made of the throw, under the numbers it was thrown with. Feet as
            // well as metres, because feet is the unit the game scores a throw in and the unit
            // a person reads its distance in.
            if (landedM.HasValue)
                sb.Append('\n').Append("distance  ").Append(Num(landedM)).Append(" m (")
                  .Append((landedM.Value * FtPerM).ToString("0.0", CultureInfo.InvariantCulture))
                  .Append(" ft)");

            // No disc line: see Disc. The box is the throw's numbers, and the disc the Tech
            // Disc throw was made with is not the disc this hole is throwing.
            return sb.ToString();
        }

        /// <summary>Metres to feet, the unit the game scores a throw in. The same constant the
        /// landing log line and the side step's readings use.</summary>
        private const double FtPerM = 3.28084;

        /// <summary>A number and its unit as the panel writes it: "53.4 mph", "+13.8°". A
        /// degree sign belongs to the number rather than standing after a space, because the
        /// line is already as long as the panel is wide.</summary>
        private static string WithUnit(string number, string unit) =>
            unit == "°" ? number + unit : number + " " + unit;

        /// <summary>
        /// A number the panel prints: the API's own value, or "--" when that throw did not
        /// carry it. Never a zero for an absent value - a low-speed attempt carries no spin,
        /// and "0 rpm" would read like a measured throw.
        /// </summary>
        internal static string Num(double? v) =>
            v.HasValue ? v.Value.ToString("0.0", CultureInfo.InvariantCulture) : "--";

        /// <summary>The number the panel prints for a value the throw reported, in its own
        /// sign when the sign carries meaning.</summary>
        private static string Num(double? v, bool signed) =>
            v.HasValue ? v.Value.ToString(signed ? "+0.0;-0.0;0.0" : "0.0", CultureInfo.InvariantCulture) : "--";
    }
}
