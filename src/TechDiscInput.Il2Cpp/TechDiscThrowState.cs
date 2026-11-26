// The Tech Disc throw that is registered right now - the one whose numbers are on the
// game's launch interface - in the shape the on-screen panel reads it.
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
// link, because the panel and the disc have to agree about it. That also makes it the one
// piece of this mod that can be checked without Unity: tools\panel-test.cmd runs the
// mapping and the panel's text over a stub throw, including the low-speed attempt, a throw
// missing one number, and ApplyThrowToLaunch off.
//
// Nothing here writes to the game or decides anything. TechDiscLink registers a throw as
// it handles one and hands it to ApplyInputs; LaunchTuner marks which throw actually flew
// through LaunchState.ThrownThrowId; StatusHud prints PanelBlock. It is display state,
// cleared when the link stops, so the panel cannot keep claiming Tech Disc numbers after
// the throw source has been switched back to the game's own controls.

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
            /// "mph", "rpm", "deg".
            internal string Unit;
            /// What it drives in the game, in the reader's own words.
            internal string InGame;
            /// The value in the API's own sign.
            internal double? Reported;
            /// The value written onto the game's Throw, in the game's sign. Null = the game kept its own.
            internal float? Written;
            /// How the value was mapped, when it was not written verbatim (magnitude, sign flip).
            internal string Note;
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
        /// Whether the throw the Tech Disc reported is a putt. A putt swing takes a putt's
        /// numbers and refuses a drive's, and this is what tells the two apart at the release.
        internal static bool IsPutt;
        /// The disc the throw was made with, named from the account's presets when they were read.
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
            IsPutt = string.Equals(t.PrimaryType, "putt", StringComparison.OrdinalIgnoreCase);

            Inputs.Add(new Input
            {
                ApiName = "speedMph", Word = "speed", Unit = "mph",
                InGame = "the disc's release speed",
                Reported = t.SpeedMph,
            });
            Inputs.Add(new Input
            {
                ApiName = "spinRpm", Word = "spin", Unit = "rpm",
                InGame = "the disc's release spin",
                Reported = t.SpinRpm,
            });
            Inputs.Add(new Input
            {
                ApiName = "hyzerAngle", Word = "hyzer", Unit = "deg", Signed = true,
                InGame = "the disc's hyzer angle at release",
                Reported = t.HyzerDeg,
            });
            Inputs.Add(new Input
            {
                ApiName = "noseAngle", Word = "nose", Unit = "deg", Signed = true,
                InGame = "the disc's nose angle at release",
                Reported = t.NoseDeg,
            });
            Inputs.Add(new Input
            {
                ApiName = "launchAngle", Word = "launch", Unit = "deg", Signed = true,
                InGame = "the elevation the disc leaves at",
                Reported = t.LaunchDeg,
            });
        }

        /// <summary>
        /// The throw's numbers onto the game's launch values: for every value the throw
        /// reported, work out the value the game takes - the magnitude of a signed spin, the
        /// sign switches, the launch angle added to or replacing the aim - hand it to
        /// <paramref name="write"/> and record what went in. The link supplies the writer
        /// (the launch-override config entries); nothing else decides the mapping, so the
        /// panel's numbers are the numbers on the disc by construction.
        /// </summary>
        /// <returns>The log line's list of what was written (" mph=58.3 hyzer=10.0 ..."),
        /// empty when the throw carried nothing the game can take.</returns>
        internal static string ApplyInputs(ThrowRecord t, bool invertHyzer, bool invertSpin,
                                          bool replaceLaunchMode, Func<string, float, bool> write)
        {
            if (t == null || !Registered) return "";

            var written = "";
            foreach (var name in WriteOrder)
            {
                var i = Find(name);
                if (i == null || !i.Reported.HasValue) continue;

                float v = (float)i.Reported.Value;
                string note = null;
                switch (i.ApiName)
                {
                    case "spinRpm":
                        // Tech Disc reports backspin as negative; the game's launchRPM is
                        // positive unless TechDisc.InvertSpin says otherwise.
                        v = Math.Abs(v) * (invertSpin ? -1f : 1f);
                        note = invertSpin ? "sign flipped by TechDisc.InvertSpin"
                             : i.Reported.Value < 0 ? "the magnitude of what Tech Disc reported"
                             : null;
                        break;
                    case "hyzerAngle":
                        v = invertHyzer ? -v : v;
                        note = invertHyzer ? "sign flipped by TechDisc.InvertHyzer" : null;
                        break;
                    case "launchAngle":
                        note = replaceLaunchMode ? "the whole launch angle, Launch.LaunchAngleMode = Replace"
                                                 : "added to the aim you are holding";
                        break;
                }

                if (write == null || !write(i.ApiName, v)) continue;

                i.Written = v;
                i.Note = note;
                WrittenToDisc = true;
                var logName = i.ApiName == "launchAngle" ? "elev" : i.ApiName == "speedMph" ? "mph"
                            : i.ApiName == "spinRpm" ? "rpm"
                            : i.ApiName == "hyzerAngle" ? "hyzer" : "nose";
                written += $" {logName}={v.ToString("0.0", CultureInfo.InvariantCulture)}";
            }

            if (written.Length == 0)
                MarkNotWritten("this throw carried none of the numbers, so the game's own values throw");

            return written;
        }

        /// The reasons the panel is given for numbers that arrived and were not put on the
        /// disc. They are here rather than in the link so the panel's text and the check of
        /// it read the one string, and so a line stays short enough for the panel's width.
        internal const string NotWrittenSwitch =
            "TechDisc.ApplyThrowToLaunch is off: the game's own values throw";
        /// The throw source is IN GAME CONTROLS: the mod writes nothing on a throw made with
        /// the game's own controls, so a throw the link brought back is read, not thrown.
        internal const string NotWrittenSource =
            "the throw source is the game's controls: the mod writes nothing";
        internal const string NotWrittenLowSpeed =
            "below 10 mph: an attempt with its speed only, nothing to put on the disc";
        /// A throw older than TechDisc.RecentWindowSec: it arrived late, it is not a throw
        /// made at this lie, and its numbers are never armed for one.
        internal const string NotWrittenStale =
            "outside the recent window: a throw that arrived late, nothing armed";
        /// The game threw a putt and the Tech Disc's throw is a drive: a drive's numbers are
        /// not put on a putt. A Tech Disc putt keeps its own numbers, so this is only said
        /// when what was armed is a drive.
        internal const string NotWrittenPutt =
            "the game threw a putt: a drive's numbers were dropped";

        /// <summary>Say why the reported numbers did not reach the disc.</summary>
        internal static void MarkNotWritten(string why)
        {
            WrittenToDisc = false;
            WhyNotWritten = why;
            // Numbers that were armed and are then dropped - a putt took the disc, a throw
            // arrived outside the recent window - must not keep showing an arrow to a value
            // the disc did not take. The reported value stays; what went onto the disc does not.
            foreach (var i in Inputs)
            {
                i.Written = null;
                i.Note = null;
            }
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
        /// The throw-stats block the panel prints: every input the game takes from a Tech
        /// Disc throw, as the Tech Disc reported it and as it went onto the disc. It is here
        /// rather than in StatusHud so it can be checked without Unity - and so the strings
        /// the panel shows are the strings the check reads. Nine lines at most, which is what
        /// the panel's stats block is sized for.
        /// </summary>
        /// <param name="autoRelease">TechDisc.AutoThrow: whether an arriving throw releases the disc.</param>
        /// <param name="ageText">how old the throw is on TechDisc's clock, or null when the
        /// server's clock has not been read yet.</param>
        /// <param name="thrownNow">whether a disc has already been released with these numbers.</param>
        internal static string PanelBlock(bool autoRelease, string ageText, bool thrownNow)
        {
            var sb = new StringBuilder();

            sb.Append("release: ");
            sb.Append(autoRelease ? "a Tech Disc throw releases the disc here"
                                  : "you release with the game's controls, with these numbers");
            if (WobbleDeg.HasValue)
                sb.Append("; wobble ").Append(Num(WobbleDeg)).Append(" deg arrives, unused");

            if (!Registered)
            {
                sb.Append("\nno Tech Disc throw yet: the game's own swing gives speed, spin, hyzer, nose and angle");
                return sb.ToString();
            }

            sb.Append("\nTECH DISC THROW ").Append(ThrowId ?? "?");
            if (!string.IsNullOrEmpty(ageText)) sb.Append(", ").Append(ageText).Append(" ago");
            if (!string.IsNullOrEmpty(ThrowType)) sb.Append("  (").Append(ThrowType).Append(")");

            sb.Append('\n');
            if (LowSpeed)
                sb.Append(Num(LowSpeedMph))
                  .Append(" mph is under 10, so the API sent an attempt with its speed only - nothing armed");
            else if (WrittenToDisc)
                sb.Append("on the disc's launch values now - ")
                  .Append(thrownNow ? "the last disc left with these numbers"
                                    : "armed for your next swing");
            else
                sb.Append("read, not written: ").Append(WhyNotWritten ?? "the game's own values stand");

            if (!LowSpeed)
                foreach (var i in Inputs)
                {
                    sb.Append('\n').Append(i.Word).Append(' ').Append(Num(i.Reported))
                      .Append(' ').Append(i.Unit).Append(" -> ");
                    if (i.Written.HasValue)
                    {
                        sb.Append(i.InGame).Append(' ').Append(Num(i.Written, i.Signed));
                        if (!string.IsNullOrEmpty(i.Note)) sb.Append(", ").Append(i.Note);
                    }
                    else if (i.Reported.HasValue)
                        // The number arrived and was deliberately not put on the disc. The
                        // reason why is said once, on the status line above; repeating a long
                        // reason on all five lines would push the block out of its rect.
                        sb.Append("not written, the game's own value throws");
                    else
                        sb.Append("the game keeps its own value");
                }

            if (!string.IsNullOrEmpty(Disc))
                sb.Append("\ndisc thrown: ").Append(Disc).Append(" - the game flies its own disc");

            return sb.ToString();
        }

        /// <summary>
        /// A number the panel prints: the API's own value, or "none" when that throw did not
        /// carry it. Never a zero for an absent value - a low-speed attempt carries no spin,
        /// and "0 rpm" would read like a measured throw.
        /// </summary>
        internal static string Num(double? v) =>
            v.HasValue ? v.Value.ToString("0.0", CultureInfo.InvariantCulture) : "none";

        /// <summary>The value written onto the disc, keeping its sign when the sign means
        /// something (an angle) and dropping it when it does not (a speed, a spin rate).</summary>
        internal static string Num(float? v, bool signed) =>
            v.HasValue ? v.Value.ToString(signed ? "+0.0;-0.0;0.0" : "0.0", CultureInfo.InvariantCulture) : "none";
    }
}
