// The throw stats the mod puts on screen, checked without the game.
//
// What is being checked is the thing the panel is for: a Tech Disc throw arrives, its
// numbers go onto the game's launch values, and the panel says so. Both halves of that are
// here - TechDiscThrowState.ApplyInputs, which is the mapping from an API value to a game
// value (the magnitude of a signed spin, the two sign switches, "added to your aim" versus
// "the whole angle"), and PanelBlock, the text the HUD prints. They are the plugin's own
// files compiled in, not a copy: TechDiscLink hands the game's config entries to the same
// ApplyInputs, and StatusHud prints the same PanelBlock.
//
// The five values are what "all the inputs from the Tech Disc that we use in game" means,
// so the check that all five lines appear - and that an absent one is said rather than
// shown as a zero - is the point of the whole file.
//
// Same shape as the reader test and the panel's selftest: "== N passed, M failed", exit 1
// on any failure.

using System;
using System.Collections.Generic;
using System.Globalization;
using TechDiscInput;

namespace TechDiscPanelCheck
{
    public static class PanelCheck
    {
        private static int _pass;
        private static int _fail;

        // The launch-override entries the link writes, replaced by this dictionary.
        private static readonly Dictionary<string, float> Written = new Dictionary<string, float>();

        private static bool Writer(string apiName, float value)
        {
            Written[apiName] = value;
            return true;
        }

        public static int Main(string[] args)
        {
            var body = "{\"id\":\"1795136250\",\"throwTime\":1763000000000,\"speedMph\":53.4," +
                       "\"spinRpm\":-972.1,\"hyzerAngle\":13.8,\"noseAngle\":6.6,\"launchAngle\":9.2," +
                       "\"wobble\":3.01,\"handedness\":\"RIGHT\",\"primaryType\":\"RHBH\"," +
                       "\"secondaryType\":\"Hyzer\",\"discPresetId\":\"preset-explorer\"," +
                       "\"flightNumbers\":{\"speed\":12.5,\"glide\":6,\"turn\":-1.5,\"weight\":175}}";

            CompleteThrowShowsEveryInput(body);
            ValuesTheDiscActuallyTakes(body);
            SignSwitches();
            ReplaceLaunchMode();
            MissingSpinIsNoneNotZero();
            ThrowWithNoNumbers();
            SpeedOnlyThrowStillThrows();
            LowSpeedAttempt();
            ApplySwitchOff();
            BeforeAnyThrow();
            HeaderLines();
            DiscAndWobble(body);
            ArmedUntilFlown();
            ReRegistered();
            Cleared();
            InvariantNumbers();

            // --print: the block a complete throw produces, for reading against a
            // screenshot of the panel without running the game.
            if (Array.IndexOf(args, "--print") >= 0)
            {
                var shown = ThrowRecord.FromJson(body);
                TechDiscThrowState.Register(shown, false, "Explorer (Innova Star) 12.5/6/-1.5/175");
                TechDiscThrowState.ApplyInputs(shown, false, false, false, Writer);
                Console.WriteLine("\n--- the panel's stats block, for a throw with all five inputs ---");
                Console.WriteLine(TechDiscThrowState.PanelBlock(true, "4 s", false));
                Console.WriteLine("-----------------------------------------------------------------");
            }

            Console.WriteLine($"== {_pass} passed, {_fail} failed ==");
            return _fail == 0 ? 0 : 1;
        }

        // ---- the five inputs -------------------------------------------------------------

        private static void CompleteThrowShowsEveryInput(string body)
        {
            var t = ThrowRecord.FromJson(body);
            TechDiscThrowState.Register(t, false, "Explorer (Innova Star) 12.5/6/-1.5/175");
            TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);

            Check("all five inputs are in the record",
                  t.SpeedMph.HasValue && t.SpinRpm.HasValue && t.HyzerDeg.HasValue &&
                  t.NoseDeg.HasValue && t.LaunchDeg.HasValue);
            Check("the panel lists speed", Has(block, "speed 53.4 mph -> the disc's release speed 53.4"));
            Check("the panel lists spin", Has(block, "spin -972.1 rpm -> the disc's release spin 972.1"));
            Check("the panel lists hyzer", Has(block, "hyzer 13.8 deg -> the disc's hyzer angle at release +13.8"));
            Check("the panel lists nose", Has(block, "nose 6.6 deg -> the disc's nose angle at release +6.6"));
            Check("the panel lists launch", Has(block, "launch 9.2 deg -> the elevation the disc leaves at +9.2"));
            Check("each line says the value went onto the disc",
                  Has(block, "on the disc's launch values now"));
            Check("an auto-throwing source says so", Has(block, "release: a Tech Disc throw releases the disc here"));
            Check("five input lines", Count(block, " -> ") == 5);
            Check("and no line is so long the panel would wrap it into clipping",
                  MaxLine(block) <= 100);
        }

        private static void ValuesTheDiscActuallyTakes(string body)
        {
            var t = ThrowRecord.FromJson(body);
            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);

            Check("the disc gets the reported speed", Written.GetValueOrDefault("speedMph") == 53.4f);
            Check("the disc gets the reported hyzer", Written.GetValueOrDefault("hyzerAngle") == 13.8f);
            Check("the disc gets the reported nose", Written.GetValueOrDefault("noseAngle") == 6.6f);
            Check("the disc gets the reported launch angle", Written.GetValueOrDefault("launchAngle") == 9.2f);
            Check("the disc gets the spin's magnitude, positive like the game's",
                  Written.GetValueOrDefault("spinRpm") == 972.1f);
            CheckLine("the log line lists what was written, in the game's order", line,
                      " mph=53.4 hyzer=13.8 nose=6.6 elev=9.2 rpm=972.1");
            Check("the spin line explains the magnitude", Has(TechDiscThrowState.PanelBlock(true, "4 s", false),
                  "the magnitude of what Tech Disc reported"));
            Check("the launch line says it is added to the aim", Has(TechDiscThrowState.PanelBlock(true, "4 s", false),
                  "added to the aim you are holding"));
        }

        private static void SignSwitches()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"2\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");

            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, true, false, false, Writer);
            var block = TechDiscThrowState.PanelBlock(false, "4 s", false);
            Check("InvertHyzer flips the disc angle", Written.GetValueOrDefault("hyzerAngle") == -12f);
            Check("InvertHyzer is said on the panel", Has(block, "sign flipped by TechDisc.InvertHyzer"));
            Check("a source that does not auto-release says you release it",
                  Has(block, "release: you release with the game's controls, with these numbers"));

            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, true, false, Writer);
            block = TechDiscThrowState.PanelBlock(true, "4 s", false);
            Check("InvertSpin keeps the API's negative spin", Written.GetValueOrDefault("spinRpm") == -1000f);
            Check("InvertSpin is said on the panel", Has(block, "sign flipped by TechDisc.InvertSpin"));
        }

        private static void ReplaceLaunchMode()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"3\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, Writer);
            Check("Replace mode says the launch angle is the whole angle",
                  Has(TechDiscThrowState.PanelBlock(true, "4 s", false),
                      "the whole launch angle, Launch.LaunchAngleMode = Replace"));
        }

        // ---- what a throw does not carry ----------------------------------------------

        private static void MissingSpinIsNoneNotZero()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"4\",\"throwTime\":1763000000000,\"speedMph\":55,\"hyzerAngle\":12," +
                "\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);

            Check("a value the throw did not report is not written", !Written.ContainsKey("spinRpm"));
            CheckLine("the four values it did report are written", line,
                      " mph=55.0 hyzer=12.0 nose=5.0 elev=8.0");
            Check("the missing spin prints none, not 0",
                  Has(block, "spin none rpm -> the game keeps its own value"));
            Check("no line claims 0 rpm", !Has(block, "0.0 rpm"));
        }

        private static void ThrowWithNoNumbers()
        {
            // The API can omit a value that was not stored or not valid; a throw that
            // carried none of the five is the case where the game's own launch state stands.
            var t = ThrowRecord.FromJson("{\"id\":\"5\",\"throwTime\":1763000000000}");
            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);

            CheckLine("a throw with none of the numbers writes nothing", line, "");
            Check("and nothing reaches the launch values", Written.Count == 0);
            Check("and the panel says the game's own values throw",
                  Has(block, "read, not written: this throw carried none of the numbers"));
            Check("every line says the game keeps its own value", Count(block, "the game keeps its own value") == 5);
        }

        private static void SpeedOnlyThrowStillThrows()
        {
            // A throw that reports speed and nothing else is still a throw: its speed goes
            // onto the disc and the other four stay the game's. This is why "none" must be
            // per input rather than a whole-throw state.
            var t = ThrowRecord.FromJson("{\"id\":\"13\",\"throwTime\":1763000000000,\"speedMph\":11.2}");
            TechDiscThrowState.Register(t, false, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);

            CheckLine("a speed-only throw writes the speed alone", line, " mph=11.2");
            Check("its speed is on the panel", Has(block, "speed 11.2 mph -> the disc's release speed 11.2"));
            Check("and the other four say the game keeps them", Count(block, "the game keeps its own value") == 4);
        }

        private static void LowSpeedAttempt()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"6\",\"throwTime\":1763000000000,\"speedMph\":6.8,\"warningStatus\":\"LOW_SPEED\"," +
                "\"primaryType\":\"putt\"}");
            TechDiscThrowState.Register(t, false, null);
            // The link's play path stops here: an attempt is acknowledged and never applied,
            // so nothing is written and the reason is what the panel gets.
            TechDiscThrowState.MarkNotWritten("below 10 mph: the API sends an attempt with its speed only, so there are no numbers to put on the disc");
            Written.Clear();
            var block = TechDiscThrowState.PanelBlock(true, "2 s", false);

            Check("under 10 mph is an attempt, not a throw", t.IsLowSpeed);
            Check("an attempt writes nothing", Written.Count == 0 && !TechDiscThrowState.WrittenToDisc);
            Check("the panel says why", Has(block, "6.8 mph is under 10, so the API sent an attempt with its speed only - nothing armed"));
            Check("an attempt lists no spin, hyzer, nose or launch line",
                  !Has(block, "spin ") && !Has(block, "hyzer ") && !Has(block, "nose ") && !Has(block, "launch "));
        }

        private static void ApplySwitchOff()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"7\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, false, null);
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenSwitch);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);

            Check("the numbers still arrive when ApplyThrowToLaunch is off",
                  Has(block, "hyzer 12.0 deg"));
            Check("the reason is said once, on the status line",
                  Has(block, "read, not written: TechDisc.ApplyThrowToLaunch is off"));
            Check("and each input line says it was not written, in its own short words",
                  Count(block, "not written, the game's own value throws") == 5);
            Check("so the reason is not repeated on every line, which would overflow the panel",
                  Count(block, "ApplyThrowToLaunch") == 1 && MaxLine(block) <= 100);
        }

        // ---- the states around a throw -------------------------------------------------

        private static void BeforeAnyThrow()
        {
            TechDiscThrowState.Clear();
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);
            Check("before any throw the panel says the game's own swing throws",
                  Has(block, "no Tech Disc throw yet: the game's own swing gives speed, spin, hyzer, nose and angle"));
            Check("and names no throw", !Has(block, "TECH DISC THROW"));
        }

        private static void HeaderLines()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"1795136250\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8,\"primaryType\":\"RHBH\"," +
                "\"secondaryType\":\"Hyzer\"}");
            TechDiscThrowState.Register(t, false, null);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);
            Check("the header names the throw and its age", Has(block, "TECH DISC THROW 1795136250, 4 s ago"));
            Check("the header names the throw type", Has(block, "(RHBH / Hyzer)"));

            TechDiscThrowState.Register(t, true, null);
            Check("a debug-loaded throw is labelled as not the play path",
                  Has(TechDiscThrowState.PanelBlock(true, "4 s", false), "[debug: your latest, not this round]"));
            Check("even with that label the block stays inside the panel's width",
                  MaxLine(TechDiscThrowState.PanelBlock(true, "4 s", false)) <= 100);
        }

        private static void DiscAndWobble(string body)
        {
            var t = ThrowRecord.FromJson(body);
            TechDiscThrowState.Register(t, false, "Explorer (Innova Star) 12.5/6/-1.5/175");
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);
            Check("the disc the throw was made with is named",
                  Has(block, "disc thrown: Explorer (Innova Star) 12.5/6/-1.5/175 - the game flies its own disc"));
            Check("and that the game flies its own disc", Has(block, " - the game flies its own disc"));
            Check("wobble is named as arriving and unused",
                  Has(block, "wobble 3.0 deg arrives, unused"));

            var noExtras = ThrowRecord.FromJson(
                "{\"id\":\"8\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(noExtras, false, null);
            var b2 = TechDiscThrowState.PanelBlock(true, "4 s", false);
            Check("no disc line when nothing is known about the disc", !Has(b2, "disc thrown:"));
            Check("no wobble line when the throw did not report one", !Has(b2, "wobble "));
        }

        private static void ArmedUntilFlown()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"9\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, false, null);
            TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);
            Check("registered numbers show before any disc has flown",
                  Has(TechDiscThrowState.PanelBlock(true, "4 s", false),
                      "on the disc's launch values now - armed for your next swing"));
            Check("and say they flew once one has",
                  Has(TechDiscThrowState.PanelBlock(true, "4 s", true),
                      "on the disc's launch values now - the last disc left with these numbers"));
        }

        private static void ReRegistered()
        {
            var full = ThrowRecord.FromJson(
                "{\"id\":\"10\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8,\"wobble\":2.5," +
                "\"discPresetId\":\"a\",\"primaryType\":\"RHBH\",\"secondaryType\":\"Hyzer\"}");
            TechDiscThrowState.Register(full, false, "Force (Discraft Star) 12/5/-1/175");
            TechDiscThrowState.ApplyInputs(full, false, false, false, Writer);

            var next = ThrowRecord.FromJson("{\"id\":\"11\",\"throwTime\":1763000000001,\"speedMph\":45}");
            TechDiscThrowState.Register(next, false, null);
            var block = TechDiscThrowState.PanelBlock(true, "1 s", false);

            Check("the newer throw replaces the older one's id", Has(block, "TECH DISC THROW 11, 1 s ago"));
            Check("nothing of the older throw is left on the panel",
                  !Has(block, "TECH DISC THROW 10") && !Has(block, "12/5/-1/175") && !Has(block, "wobble 2.5"));
            Check("a throw that has not been written yet says so",
                  !TechDiscThrowState.WrittenToDisc && Has(block, "read, not written"));
        }

        private static void Cleared()
        {
            TechDiscThrowState.Clear();
            Check("clearing empties the inputs", TechDiscThrowState.Inputs.Count == 0);
            Check("and the panel says nothing is registered",
                  Has(TechDiscThrowState.PanelBlock(true, null, false), "no Tech Disc throw yet"));
            Check("with no age read, no age is claimed",
                  !Has(TechDiscThrowState.PanelBlock(true, null, false), "ago"));
        }

        private static void InvariantNumbers()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"12\",\"throwTime\":1763000000000,\"speedMph\":53.4,\"spinRpm\":-972.1," +
                "\"hyzerAngle\":13.8,\"noseAngle\":6.6,\"launchAngle\":9.2}");
            TechDiscThrowState.Register(t, false, null);
            TechDiscThrowState.ApplyInputs(t, false, false, false, Writer);
            var block = TechDiscThrowState.PanelBlock(true, "4 s", false);
            Check("numbers keep the decimal point, whatever the machine's culture is",
                  Has(block, "53.4") && !Has(block, "53,4") && !Has(block, "972,1"));
        }

        // ---- harness --------------------------------------------------------------------

        private static bool Has(string text, string needle) =>
            text.IndexOf(needle, StringComparison.Ordinal) >= 0;
        /// <summary>The longest line. The panel's stats block is 630 px wide at font 13,
        /// which is about 100 characters: a longer line wraps, and Text clips to its rect.</summary>
        private static int MaxLine(string text)
        {
            var max = 0;
            foreach (var line in text.Split('\n'))
                if (line.Length > max) max = line.Length;
            return max;
        }

        private static int Count(string text, string needle)
        {
            var n = 0;
            for (var i = text.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = text.IndexOf(needle, i + 1, StringComparison.Ordinal)) n++;
            return n;
        }

        private static void Check(string name, bool ok)
        {
            if (ok) { _pass++; Console.WriteLine("  ok   " + name); }
            else { _fail++; Console.WriteLine("  FAIL " + name); }
        }

        /// <summary>A string comparison that says what it got, so a failure is readable
        /// without opening the panel code.</summary>
        private static void CheckLine(string name, string actual, string want)
        {
            if (actual == want) { _pass++; Console.WriteLine("  ok   " + name); }
            else
            {
                _fail++;
                Console.WriteLine($"  FAIL {name}\n       got:  \"{actual}\"\n       want: \"{want}\"");
            }
        }
    }
}
