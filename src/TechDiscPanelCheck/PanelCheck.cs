// The throw stats the mod puts on screen, checked without the game.
//
// What is being checked is the thing the panel is for: a Tech Disc throw arrives, its
// numbers go onto the game's launch values, and the panel says what arrived and what the
// game made of it. Both halves of that are here - TechDiscThrowState.ApplyInputs, which is
// the mapping from an API value to a game value (the magnitude of a signed spin, the two
// sign switches, "added to your aim" versus "the whole angle"), TechDiscThrowState.HyzerForDisc,
// the forehand negation the release adds to a disc angle, and PanelBlock, the text the HUD
// prints. They are the plugin's own files compiled in, not a copy: TechDiscLink hands the
// same ApplyInputs a writer over LaunchOverride, and StatusHud prints the same PanelBlock.
//
// The mapping is checked as a mapping - through the writer and the log line - and is said on
// the box no longer. The box gives the numbers Tech Disc recorded and the distance the game
// scored, and the checks below read those and say in words that nothing else is on the line:
// no `-> number` translation of a value into what the game's engine was given, no `(game)`,
// no aim added to the launch angle.
//
// LaunchOverride is here too, because that is where the two rules that decide whether the
// mod touches a throw at all live - nothing armed means nothing written, and a putt swing
// taking only a putt's numbers. They need no Unity to state, and a person playing with the
// mouse should never have to find out by throwing a disc.
//
// The five values are what "all the inputs from the Tech Disc that we use in game" means,
// so the check that all five lines appear - and that an absent one is said rather than
// shown as a zero - is the point of the whole file. The physics engine the app is loaded
// with is the box's other line that a person reads, and FlightRule is compiled in so its
// short names are checked here rather than only on screen.
//
// The panel is a narrow box on the left edge of the screen, so a line is a label and a
// number, and every line here is measured against the width the rect holds.
//
// Same shape as the reader test and the panel's selftest: "== N passed, M failed", exit 1
// on any failure.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TechDiscInput;

namespace TechDiscPanelCheck
{
    public static class PanelCheck
    {
        private static int _pass;
        private static int _fail;

        /// <summary>The longest line the panel's body rect holds: 410 px at the 20 px body
        /// font, which is ~41 characters of the build's font. Kept a character short, because
        /// a clipped line is a number nobody can read.</summary>
        private const int PanelLineChars = 40;

        // The launch-override entries the link writes, replaced by this dictionary.
        private static readonly Dictionary<string, float> Written = new Dictionary<string, float>();

        private static bool Writer(string apiName, float value)
        {
            Written[apiName] = value;
            return true;
        }

        /// <summary>The throw block as StatusHud prints it while no disc has landed with these
        /// numbers, which is what it passes until `Throw.ThrowComplete` gives it a distance.</summary>
        private static string Block(string age, bool thrown) =>
            TechDiscThrowState.PanelBlock(age, thrown, null);

        /// <summary>The same block with the game's distance for the disc that flew with these
        /// numbers, in metres - the one line StatusHud adds once that disc has landed.</summary>
        private static string Landed(string age, bool thrown, double m) =>
            TechDiscThrowState.PanelBlock(age, thrown, m);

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
            TheForehandHyzerFlip();
            TheArmOfAReportedThrow(body);
            TheHandOfAReportedThrow(body);
            TheHyzerAngleOverArmsAndHands();
            TheHandMismatchIsReportedNotFixed();
            TheStatusLineCarriesArmAndHand();
            TheStancesAndTheirArms();
            ReplaceLaunchMode();
            TheLaunchLineIsTheThrowNumberAlone();
            NothingOnTheLinesButTheRecordedNumbers();
            TheDistanceLineIsTheGamesOwn();
            TheEngineLineOnThePanel();
            MissingSpinIsNoneNotZero();
            ThrowWithNoNumbers();
            SpeedOnlyThrowStillThrows();
            LowSpeedAttempt();
            ApplySwitchOff();
            NumbersArmedAndThenDropped();
            LateThrowArmsNothing();
            PuttDropsWhatWasArmed();
            BeforeAnyThrow();
            HeaderLines();
            DiscLineAndWobbleStaysInTheLog(body);
            ArmedUntilFlown();
            ReRegistered();
            Cleared();
            InvariantNumbers();
            NothingArmedWritesNothing();
            APuttIsTheGamesOwnThrow();
            ThePuttingBoxIsArmedOnly();
            ArmedValueBeatsTheConfig();
            TheLaunchAngleVector();
            TheAimSignAddsRatherThanSubtracts();
            TheArrowKeysTurnIsSaidInAngles();
            TheFlightRequestBody();
            TheFlightPathReadsBack();
            TheFlightFrameAndTheSpin();
            TheWindTerms();
            TheWindShapeAndTheFittedCurve();
            TheWindTurnsTheDiscOver();
            TheDiscSpinOnAPath();
            TheDiscsFaceNormalOnAPath();
            TheEngineFollowsHowTheDiscWasThrown();
            ThePuttingOptionThrowsTheTechDiscThrow();
            ARepeatedThrowFliesTheEngineSelectedNow();
            APathNeedsAThrowToAskTheServersAbout();
            TheEngineLineSaysATuningThatWasNotRead();
            TheCyclePressSaysWhichDiscsItReaches();
            TheTunedNumbersSayWhichOnesTheDiscFlew();
            TheKeyThatRepeatsAThrow();
            TheRepeatCarriesWhatTheDiscLeftWith();
            TheFiveEngineOptions();
            TheKeyThatChangesTheEngine();
            TheWindOptionAndTheBoxThatOverridesIt();
            AnOldConfigStillNamesItsEngine();
            TheOverrideAndTheMeasurementRun();
            AContactEndsABorrowedEngine();
            TheDiscNumbersAskedForAreTheFlyingDiscs();
            TheDrivingRangeCourse();
            TheDrivingRangeLayoutsAndTheirWind();
            WhatTheRoundSaysItIsPlaying();
            TheMeasurementScriptRows();

            // --print: what the pane's body holds, for reading against a screenshot of the panel
            // without running the game - the engine line the app is loaded with, the block a
            // complete throw produces, and the same block once that disc has landed.
            if (Array.IndexOf(args, "--print") >= 0)
            {
                var shown = ThrowRecord.FromJson(body);
                TechDiscThrowState.Register(shown, "Explorer (Innova Star) 12.5/6/-1.5/175");
                TechDiscThrowState.ApplyInputs(shown, false, false, true, false, Writer);
                Console.WriteLine("\n--- the panel's body, for a throw with all five inputs ---");
                Console.WriteLine("engine line: " + FlightRule.PanelEngineLine(FlightRule.DefaultOption, false));
                Console.WriteLine(Block("4 s", true));
                Console.WriteLine("\n--- and the same throw once its disc has landed, 69.6 m ---");
                Console.WriteLine(Landed("4 s", true, 69.6));
                Console.WriteLine("\n--- the engine line, one per option ---");
                foreach (var o in FlightRule.Options)
                {
                    Console.WriteLine(FlightRule.Key(o) + ": " + FlightRule.PanelEngineLine(o, false));
                    Console.WriteLine("           with the wind box on: " + FlightRule.PanelEngineLine(o, true));
                }
                Console.WriteLine("-----------------------------------------------------------------");
            }

            Console.WriteLine($"== {_pass} passed, {_fail} failed ==");
            return _fail == 0 ? 0 : 1;
        }

        // ---- the five inputs -------------------------------------------------------------

        private static void CompleteThrowShowsEveryInput(string body)
        {
            var t = ThrowRecord.FromJson(body);
            TechDiscThrowState.Register(t, "Explorer (Innova Star) 12.5/6/-1.5/175");
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var block = Block("4 s", false);

            Check("all five inputs are in the record",
                  t.SpeedMph.HasValue && t.SpinRpm.HasValue && t.HyzerDeg.HasValue &&
                  t.NoseDeg.HasValue && t.LaunchDeg.HasValue);
            Check("the panel lists speed", Has(block, "speed 53.4 mph"));
            Check("the panel lists the spin Tech Disc reported", Has(block, "spin -972.1 rpm"));
            Check("the panel lists hyzer", Has(block, "hyzer +13.8\u00b0"));
            Check("the panel lists the nose Tech Disc reported", Has(block, "nose +6.6\u00b0"));
            Check("the panel lists the launch angle Tech Disc reported, and nothing added to it",
                  Has(block, "launch +9.2\u00b0"));
            Check("the block says the numbers are on the disc, and names the throw and its age",
                  Has(block, "armed  1795136250  4 s ago"));
            Check("and it does not say how the disc is released, which is a config setting and not a reading",
                  !Has(block, "auto release") && !Has(block, "you release"));
            Check("five input lines, one per value", Count(block, "\nspeed ") == 1 &&
                  Count(block, "\nspin ") == 1 && Count(block, "\nhyzer ") == 1 &&
                  Count(block, "\nnose ") == 1 && Count(block, "\nlaunch ") == 1);
            Check("and no line is so long the panel would wrap it into clipping",
                  MaxLine(block) <= PanelLineChars);
            Check("and the block is six lines - the throw's state and the five inputs - with no " +
                  "distance line while no disc has landed with them: that is the block the tee " +
                  "shows, and with the engine line and the angle line above it it is the seven " +
                  "the panel's body rect holds, which leaves room for the distance line and the " +
                  "state of the throw without pushing the launch angle past the rect",
                  Count(block, "\n") == 5);
        }

        private static void ValuesTheDiscActuallyTakes(string body)
        {
            var t = ThrowRecord.FromJson(body);
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);

            Check("the disc gets the reported speed", Written.GetValueOrDefault("speedMph") == 53.4f);
            Check("the disc gets the reported hyzer", Written.GetValueOrDefault("hyzerAngle") == 13.8f);
            Check("the disc gets the reported nose, negated: Tech Disc's positive is nose up, " +
                  "the game's positive tilts the nose down",
                  Written.GetValueOrDefault("noseAngle") == -6.6f);
            Check("the disc gets the reported launch angle", Written.GetValueOrDefault("launchAngle") == 9.2f);
            Check("the disc gets the spin's magnitude, positive like the game's",
                  Written.GetValueOrDefault("spinRpm") == 972.1f);
            CheckLine("the log line lists what was written, in the game's order", line,
                      " mph=53.4 hyzer=13.8 nose=-6.6 elev=9.2 rpm=972.1");
            Check("the spin line says only what the throw reported, although the mapping took " +
                  "the magnitude - the game's number is the log line's",
                  Has(Block("4 s", false), "spin -972.1 rpm") &&
                  !Has(Block("4 s", false), "spin 972.1") && !Has(Block("4 s", false), "->"));
            Check("and the nose line says only what the throw reported, although the mapping " +
                  "flipped its sign",
                  Has(Block("4 s", false), "nose +6.6\u00b0") &&
                  !Has(Block("4 s", false), "-6.6") && !Has(Block("4 s", false), "->"));
            Check("the launch line is the throw's own number, with no aim and no sum under it",
                  Has(Block("4 s", false), "launch +9.2\u00b0") &&
                  !Has(Block("4 s", false), "aim") && !Has(Block("4 s", false), "="));
        }

        /// <summary>
        /// The launch line on its own, in the shapes it has. It used to carry the aim its number
        /// was added to and the sum - `launch +7.1°  + aim +4.0° = +11.1°` - which is the live
        /// aim of the shot being lined up, read every frame, printed under a block that is about
        /// the throw that arrived. The pane says what the last throw did, so this line is the
        /// number Tech Disc reported and nothing else: the aim and the sum are the `angle` line
        /// above, the dashes on the view, and the launch log line.
        /// </summary>
        private static void TheLaunchLineIsTheThrowNumberAlone()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"31\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":7.1}");

            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);

            var armed = Block("4 s", false);
            Check("the launch line is the throw's launch angle", Has(armed, "launch +7.1\u00b0"));
            Check("and no aim is printed against it, live or otherwise",
                  !Has(armed, "aim") && !Has(armed, "=") && !Has(armed, "unread"));

            var thrown = Block("4 s", true);
            Check("once a disc has flown with it the line is the same number", Has(thrown, "launch +7.1\u00b0") &&
                  !Has(thrown, "aim"));

            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, true, Writer);
            var replaced = Block("4 s", false);
            Check("Replace mode puts the throw's number on the disc and says nothing extra on " +
                  "the line - the mode is the config's, and the log line names it",
                  Has(replaced, "launch +7.1\u00b0") && Written.GetValueOrDefault("launchAngle") == 7.1f &&
                  !Has(replaced, "whole angle") && !Has(replaced, "aim"));

            // A value the disc did not take: the line above says why once, and this line only
            // says what the throw reported.
            TechDiscThrowState.Register(t, null);
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenSwitch);
            var notWritten = Block("4 s", false);
            Check("a launch value that was not written still shows the throw's number, with no " +
                  "mark for whose value threw",
                  Has(notWritten, "launch +7.1\u00b0") && !Has(notWritten, "(game)") && !Has(notWritten, "aim"));
            Check("and the reason is on the state line, said once", Has(notWritten, "not armed - ApplyThrowToLaunch is off"));

            Check("and every one of those lines still fits the panel's width",
                  MaxLine(armed) <= PanelLineChars && MaxLine(thrown) <= PanelLineChars &&
                  MaxLine(replaced) <= PanelLineChars && MaxLine(notWritten) <= PanelLineChars);
        }

        /// <summary>
        /// What the block does not print any more, in every state it can be in: the `-> number`
        /// that translated a reported value into what the game's physics engine was given, the
        /// `(game)` mark on a value the disc did not take, and the aim added to the launch angle.
        /// All three are this mod's arithmetic on the game's engine; the end user reads the
        /// numbers Tech Disc recorded, and the mapping is in the throw's log line.
        /// </summary>
        private static void NothingOnTheLinesButTheRecordedNumbers()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"51\",\"throwTime\":1763000000000,\"speedMph\":58.3,\"spinRpm\":-1120," +
                "\"hyzerAngle\":10,\"noseAngle\":4,\"launchAngle\":7}");

            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            foreach (var b in new[] { Block("4 s", false), Block("4 s", true) })
            {
                Check("no arrow anywhere in the block, armed or thrown", !Has(b, "->"));
                Check("and no marker for a value left to the game", !Has(b, "(game)"));
                Check("and the five reported numbers are all on it",
                      Has(b, "speed 58.3 mph") && Has(b, "spin -1120.0 rpm") && Has(b, "hyzer +10.0\u00b0") &&
                      Has(b, "nose +4.0\u00b0") && Has(b, "launch +7.0\u00b0"));
            }

            // The release's own change of a number - the forehand negation - is still the number
            // the disc took, and it is still said where it was always said: the launch line in
            // the log. The box keeps the throw's number.
            var disc = TechDiscThrowState.HyzerForDisc(Written["hyzerAngle"], true, false);
            Written["hyzerAngle"] = disc;
            TechDiscThrowState.RecordReleaseValue("hyzerAngle", disc);
            var afterRelease = Block("4 s", true);
            Check("a disc thrown forehand took the negated angle", disc == -10f && Written["hyzerAngle"] == -10f);
            Check("and the box still says the angle the throw reported, with no arrow for the flip",
                  Has(afterRelease, "hyzer +10.0\u00b0") && !Has(afterRelease, "->") && !Has(afterRelease, "-10.0"));

            // Values that are not there at all: said as --, not as a zero and not as a comment.
            var thin = ThrowRecord.FromJson("{\"id\":\"52\",\"throwTime\":1763000000000,\"speedMph\":50}");
            TechDiscThrowState.Register(thin, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(thin, false, false, true, false, Writer);
            var only = Block("4 s", false);
            Check("a throw with one number shows that number and four --", Has(only, "speed 50.0 mph") &&
                  Count(only, "--") == 4);
            Check("and no line explains what the game kept for itself",
                  !Has(only, "(game)") && !Has(only, "->") && !Has(only, "game)") && Count(only, "game") == 0);

            // A value the throw reported and the game kept: the state line says why, once.
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenStale);
            var stale = Block("2 h", false);
            Check("a late throw's lines are its numbers and nothing else",
                  Has(stale, "speed 50.0 mph") && !Has(stale, "(game)") && !Has(stale, "->") &&
                  Has(stale, "not armed - older than the recent window") && Count(stale, "recent window") == 1);
        }

        /// <summary>
        /// The distance the game scored, on its own line under the launch line. It is the pane's
        /// answer to "what did that throw do", so it appears only for the disc that flew with the
        /// numbers on the block: StatusHud passes a distance only when `ThrownThrowId` is the
        /// throw the block is showing and the disc has finished its flight.
        /// </summary>
        private static void TheDistanceLineIsTheGamesOwn()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"53\",\"throwTime\":1763000000000,\"speedMph\":53.4,\"spinRpm\":-972.1," +
                "\"hyzerAngle\":13.8,\"noseAngle\":6.6,\"launchAngle\":9.2}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);

            var flown = Landed("4 s", true, 69.6);
            CheckLine("the distance line is the game's metres and the feet it scores in",
                      LastLine(flown), "distance  69.6 m (228.3 ft)");
            Check("and it sits under the launch line", Count(flown, "\nlaunch ") == 1 &&
                  flown.IndexOf("\nlaunch ") < flown.IndexOf("\ndistance "));
            Check("the block is seven lines with it - state, five inputs, distance",
                  Count(flown, "\n") == 6);
            Check("and the line is inside the panel's width", MaxLine(flown) <= PanelLineChars);
            Check("the throw's numbers are unchanged by it",
                  Has(flown, "speed 53.4 mph") && Has(flown, "launch +9.2\u00b0") && !Has(flown, "->"));

            var airborne = Block("4 s", true);
            Check("a disc still in the air gets no distance line rather than a made-up one",
                  !Has(airborne, "distance") && Count(airborne, "\n") == 5);
            var notThrown = Block("4 s", false);
            Check("nor does a throw that has not been released", !Has(notThrown, "distance"));

            CheckLine("a short throw is read to the tenth in both units", LastLine(Landed("4 s", true, 12.34)),
                      "distance  12.3 m (40.5 ft)");
            CheckLine("and a 0 m reading is a 0 m line, not a missing one", LastLine(Landed("4 s", true, 0.0)),
                      "distance  0.0 m (0.0 ft)");

            TechDiscThrowState.Clear();
            Check("with nothing registered there is no block for a distance to sit on",
                  TechDiscThrowState.PanelBlock("4 s", true, 69.6) == "no throw yet");
        }

        /// <summary>The block's last line, which is where the distance line is.</summary>
        private static string LastLine(string block)
        {
            var i = block.LastIndexOf('\n');
            return i < 0 ? block : block.Substring(i + 1);
        }

        private static void SignSwitches()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"2\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");

            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, true, false, true, false, Writer);
            var block = Block("4 s", false);
            Check("InvertHyzer flips the disc angle", Written.GetValueOrDefault("hyzerAngle") == -12f);
            Check("and the box prints neither number with the other beside it, because the box " +
                  "is the throw's numbers and the mapping is the log line's",
                  Has(block, "hyzer +12.0\u00b0") && !Has(block, "->") &&
                  Has(block, "nose +5.0\u00b0") && !Has(block, "-5.0") && !Has(block, "972.1"));
            Check("the nose is flipped by default, because the two conventions are mirror images",
                  Written.GetValueOrDefault("noseAngle") == -5f);

            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, false, false, Writer);
            block = Block("4 s", false);
            Check("TechDisc.InvertNose off writes the reported nose as it came, nose-down in the game's sign",
                  Written.GetValueOrDefault("noseAngle") == 5f);
            Check("and then the nose line says only the reported nose, because the mapping is " +
                  "the log line's", Has(block, "nose +5.0\u00b0") && !Has(block, "->"));

            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, true, true, false, Writer);
            block = Block("4 s", false);
            Check("InvertSpin keeps the API's negative spin", Written.GetValueOrDefault("spinRpm") == -1000f);
            Check("and the spin line shows that number with nothing beside it",
                  Has(block, "spin -1000.0 rpm") && !Has(block, "->"));
        }

        /// <summary>
        /// The forehand half of the hyzer rule. The game tilts `Throw.initialHyzerAngle` into the
        /// disc's local Z and flips only a throw's spin with the arm, so the angle that fades a
        /// backhand disc left fades a forehand disc the wrong way: a forehand hyzer falls to the
        /// right, and the angle has to be negated for a positive one to go there. The rule is
        /// decided at the release - only the disc knows its style - and the number it lands on is
        /// reported back to the throw state, so the throw's log line carries the number the disc
        /// took and the box keeps carrying the number the throw reported.
        ///
        /// The disc's own hand is the other thing the rule keys on, for the same reason and with
        /// the same one negation: see `TheHyzerAngleOverArmsAndHands`.
        /// </summary>
        private static void TheForehandHyzerFlip()
        {
            Check("a backhand disc takes the angle as mapped", TechDiscThrowState.HyzerForDisc(13.8f, false, false) == 13.8f);
            Check("a forehand disc takes it negated, so a positive hyzer tilts it right",
                  TechDiscThrowState.HyzerForDisc(13.8f, true, false) == -13.8f);
            Check("and a forehand anhyzer is negated into a hyzer", TechDiscThrowState.HyzerForDisc(-12f, true, false) == 12f);
            Check("a 0-degree disc stays 0 rather than printing a minus for an angle that moved nothing",
                  TechDiscThrowState.HyzerForDisc(0f, true, false) == 0f &&
                  !TechDiscThrowState.HyzerForDisc(0f, true, false).ToString("F1", CultureInfo.InvariantCulture).Contains("-"));

            var t = ThrowRecord.FromJson(
                "{\"id\":\"31\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            Check("the armed value is still the backhand number, because the style is the disc's " +
                  "and the disc has not left yet", Written.GetValueOrDefault("hyzerAngle") == 12f);
            Check("so the box shows one number while the throw waits on the tee",
                  Has(Block("4 s", false), "hyzer +12.0\u00b0") && !Has(Block("4 s", false), "hyzer +12.0\u00b0 ->"));

            // What LaunchTuner does with a disc the game is throwing forehand.
            var disc = TechDiscThrowState.HyzerForDisc(Written["hyzerAngle"], true, false);
            Written["hyzerAngle"] = disc;
            TechDiscThrowState.RecordReleaseValue("hyzerAngle", disc);
            var block = Block("4 s", true);
            Check("the forehand disc leaves with the negated angle", Written.GetValueOrDefault("hyzerAngle") == -12f);
            Check("and the box prints the angle the throw reported, with no arrow for the flip: " +
                  "the negation is said in the throw's log line, where the release is said",
                  Has(block, "hyzer +12.0\u00b0") && !Has(block, "->") && !Has(block, "-12.0"));
            Check("and the line still fits the panel's width", MaxLine(block) <= PanelLineChars);

            // A number this throw never armed: the disc threw the game's own value, or the
            // config file's. Nothing on the line says which - the state line says why once.
            TechDiscThrowState.Register(t, null);
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenPutt);
            Written.Clear();
            TechDiscThrowState.RecordReleaseValue("hyzerAngle", -12f);
            Check("a dropped value's line is the throw's number and nothing else",
                  Has(Block("4 s", false), "hyzer +12.0\u00b0") && !Has(Block("4 s", false), "->") &&
                  !Has(Block("4 s", false), "(game)"));

            TechDiscThrowState.Clear();
            TechDiscThrowState.RecordReleaseValue("hyzerAngle", -12f);
            Check("and with no throw registered it claims nothing at all",
                  TechDiscThrowState.PanelBlock("4 s", false, null) == "no throw yet");
        }

        /// <summary>
        /// Which arm a reported throw says it was thrown with - the read the game's forehand
        /// switch runs on. The API's throw classification is a free-form string, so the check
        /// is that the strings the API and the stub send read as arms, that an angle or a putt
        /// reads as no arm, and that "no arm" asks for nothing rather than guessing a stance.
        /// </summary>
        private static void TheArmOfAReportedThrow(string body)
        {
            Check("RHBH is a backhand throw", ThrowRecord.ArmOf("RHBH") == false);
            Check("LHBH is a backhand throw too", ThrowRecord.ArmOf("LHBH") == false);
            Check("RHFH is a forehand throw", ThrowRecord.ArmOf("RHFH") == true);
            Check("LHFH is a forehand throw too", ThrowRecord.ArmOf("LHFH") == true);
            Check("the word forehand is read however it is written", ThrowRecord.ArmOf("right-forehand") == true);
            Check("a sidearm is a forehand", ThrowRecord.ArmOf("Sidearm") == true);
            Check("case and spacing do not matter", ThrowRecord.ArmOf("  rhfh ") == true);
            Check("a putt names no arm", ThrowRecord.ArmOf("putt") == null);
            Check("a tomahawk names no arm", ThrowRecord.ArmOf("RHT") == null);
            Check("an angle is not an arm", ThrowRecord.ArmOf("Hyzer flip") == null);
            Check("no type names no arm", ThrowRecord.ArmOf("") == null && ThrowRecord.ArmOf(null) == null);

            var t = ThrowRecord.FromJson(body);
            Check("the record reads the arm out of its own classification", t.Forehand == false);
            Check("and the throw's log line says which arm it was", Has(t.Summary(), "type=RHBH arm=backhand"));
            var silent = ThrowRecord.FromJson("{\"id\":\"2\",\"speedMph\":50,\"spinRpm\":-900}");
            Check("a record that names no arm says no arm rather than a backhand",
                  silent.Forehand == null && !Has(silent.Summary(), "arm="));

            // The throw state the panel reads, and what the block does NOT say.
            TechDiscThrowState.Register(ThrowRecord.FromJson(body), "Explorer (Innova Star)");
            Check("the throw state holds the arm", TechDiscThrowState.Forehand == false);
            CheckLine("and says it in the word the panel uses", TechDiscThrowState.ArmWord(), "backhand");
            var fh = ThrowRecord.FromJson("{\"id\":\"3\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                                          "\"hyzerAngle\":12,\"primaryType\":\"RHFH\"}");
            TechDiscThrowState.Register(fh, null);
            TechDiscThrowState.ApplyInputs(fh, false, false, true, false, Writer);
            Check("a forehand throw's state says forehand",
                  TechDiscThrowState.Forehand == true && TechDiscThrowState.ArmWord() == "forehand");
            Check("the arm is not on the throw block, which is the throw's numbers and not the game's stance",
                  !Has(Block("4 s", false), "forehand"));
            Check("and the block is still the six lines the panel's rect holds",
                  Count(Block("4 s", false), "\n") == 5 && MaxLine(Block("4 s", false)) <= PanelLineChars);
            TechDiscThrowState.Clear();
            Check("a cleared state holds no arm", TechDiscThrowState.Forehand == null && TechDiscThrowState.ArmWord() == null);
        }

        /// <summary>
        /// Which HAND a reported throw says it was thrown with. The arm is read out of the same
        /// two fields and the game has its own switch for it; the hand has none - it is the
        /// player's setting (`SettingsManager.LeftyMode`, the settings-screen toggle) - so this
        /// reading exists only to be compared with the game's hand and reported when they differ
        /// (`TheHandMismatchIsReportedNotFixed`). `plans\techdisc-lefty-throws.md` holds the runs.
        /// </summary>
        private static void TheHandOfAReportedThrow(string body)
        {
            Check("LHBH names a left hand", ThrowRecord.HandOf("LHBH", null) == true);
            Check("LHFH names a left hand", ThrowRecord.HandOf("LHFH", null) == true);
            Check("RHBH names a right hand", ThrowRecord.HandOf("RHBH", null) == false);
            Check("and an L or R prefix on its own is enough", ThrowRecord.HandOf("L", null) == true);
            Check("a handedness field alone is read", ThrowRecord.HandOf(null, "LEFT") == true);
            Check("trimmed and case-insensitive, like the arm is", ThrowRecord.HandOf(null, "  Left ") == true &&
                  ThrowRecord.HandOf(null, "RIGHT") == false);
            Check("a spelled-out type is read as well as RHFH", ThrowRecord.HandOf("LEFT-forehand", null) == true);
            Check("a putt names no hand", ThrowRecord.HandOf("putt", null) == null);
            Check("an angle names no hand", ThrowRecord.HandOf("Hyzer flip", null) == null);
            Check("nothing at all names no hand",
                  ThrowRecord.HandOf(null, null) == null && ThrowRecord.HandOf("", "") == null);

            // The record's two places for a hand, disagreeing. primaryType is the record's own
            // classification of the throw and what the arm is read from, so it wins; a handedness
            // that contradicts it is the field nobody threw with.
            Check("a handedness that contradicts the type gives way to the type",
                  ThrowRecord.HandOf("LHBH", "RIGHT") == true && ThrowRecord.HandOf("RHFH", "LEFT") == false);
            Check("and when only one of the two says anything, that one is used",
                  ThrowRecord.HandOf("putt", "LEFT") == true && ThrowRecord.HandOf("LHBH", null) == true);

            var lefty = ThrowRecord.FromJson("{\"id\":\"41\",\"throwTime\":1763000000000,\"speedMph\":58.3," +
                                            "\"spinRpm\":-1120,\"hyzerAngle\":10,\"noseAngle\":4,\"launchAngle\":7," +
                                            "\"wobble\":2.2,\"handedness\":\"LEFT\",\"primaryType\":\"LHBH\"," +
                                            "\"secondaryType\":\"Hyzer\"}");
            Check("a left-handed record reads left-handed", lefty.Lefty == true);
            Check("and its log line says the hand beside the arm",
                  Has(lefty.Summary(), "type=LHBH arm=backhand hand=left"));
            var leftForehand = ThrowRecord.FromJson("{\"id\":\"42\",\"throwTime\":1763000000000,\"speedMph\":58.3," +
                                                    "\"spinRpm\":-1120,\"hyzerAngle\":10,\"primaryType\":\"LHFH\"}");
            Check("a left-handed forehand reads as a left hand on a forehand arm",
                  leftForehand.Lefty == true && leftForehand.Forehand == true);
            var righty = ThrowRecord.FromJson(body);
            Check("the account's own record reads right-handed",
                  righty.Lefty == false && Has(righty.Summary(), "arm=backhand hand=right"));
            var neither = ThrowRecord.FromJson("{\"id\":\"43\",\"speedMph\":50,\"spinRpm\":-900,\"primaryType\":\"putt\"}");
            Check("a record that names no hand says no hand rather than a right one",
                  neither.Lefty == null && !Has(neither.Summary(), "hand="));

            TechDiscThrowState.Register(lefty, "Explorer (Innova Star)");
            Check("the throw state holds the hand", TechDiscThrowState.Lefty == true);
            CheckLine("and says it in the word the box uses", TechDiscThrowState.HandWord(TechDiscThrowState.Lefty), "lefty");
            TechDiscThrowState.Register(righty, null);
            CheckLine("the right hand in its own word", TechDiscThrowState.HandWord(TechDiscThrowState.Lefty), "righty");
            TechDiscThrowState.Clear();
            Check("a cleared state holds no hand", TechDiscThrowState.Lefty == null);
            Check("no hand is no word, so the status line invents none", TechDiscThrowState.HandWord(null) == null);
        }

        /// <summary>
        /// The tilt a disc takes over the four arm x handedness combinations, measured rather than
        /// reasoned (`plans\techdisc-lefty-throws.md`). The shipped build mirrors a throw's side
        /// arithmetic with both flags - `Throw.SpinDirection() = 1 * (forehand ? -1 : 1) * (lefty ?
        /// -1 : 1)`, `ThrowAngles.RollerSide(PlayerStandstillDriveSettings, false) = -1` against
        /// `(..., true) = 1` - and a game-controls disc with Lefty mode on fades on the mirrored
        /// side of the aim line with nothing tilted (20.5 ft right against 36.1 ft left right-
        /// handed). But the tilt is not mirrored with it: the same armed numbers on the same tee
        /// with the same disc gave
        ///
        ///   RHBH hyzer->+10.0  drift 22.7 ft LEFT     RHFH hyzer->-10.0  drift 36.9 ft RIGHT
        ///   LHBH hyzer->+10.0  drift 24.5 ft LEFT     LHFH hyzer->-10.0  drift 11.5 ft LEFT
        ///   LHBH hyzer->-10.0  drift 67.5 ft RIGHT   (the same throw after the rule below)
        ///
        /// A left-handed backhand disc handed the right-handed disc's number faded the same way,
        /// so it needs the turn-over the forehand already had, and turned over it faded right; a
        /// left-handed forehand disc already faded on the mirrored side of the right-handed
        /// forehand's flight, so one negation is the whole of what it needs. Each flag therefore
        /// carries its own negation, and a disc that is both is negated once, not twice. The sides
        /// are what these runs are read for - their sizes move with the aim the game had at the lie
        /// and with what the disc hit: `plans\techdisc-implementation.md` has the table.
        /// </summary>
        private static void TheHyzerAngleOverArmsAndHands()
        {
            Check("a right-handed backhand takes the angle as mapped", TechDiscThrowState.HyzerForDisc(12f, false, false) == 12f);
            Check("a right-handed forehand takes it negated", TechDiscThrowState.HyzerForDisc(12f, true, false) == -12f);
            Check("a left-handed backhand takes it negated too, because its fade is the mirror",
                  TechDiscThrowState.HyzerForDisc(12f, false, true) == -12f);
            Check("a left-handed forehand takes one negation, not two", TechDiscThrowState.HyzerForDisc(12f, true, true) == -12f);
            Check("in both directions", TechDiscThrowState.HyzerForDisc(-7f, false, true) == 7f &&
                  TechDiscThrowState.HyzerForDisc(-7f, true, true) == 7f &&
                  TechDiscThrowState.HyzerForDisc(-7f, false, false) == -7f);
            Check("a 0-degree disc stays 0 in all four combinations",
                  TechDiscThrowState.HyzerForDisc(0f, false, false) == 0f &&
                  TechDiscThrowState.HyzerForDisc(0f, true, false) == 0f &&
                  TechDiscThrowState.HyzerForDisc(0f, false, true) == 0f &&
                  TechDiscThrowState.HyzerForDisc(0f, true, true) == 0f);
            CheckLine("the log says which flag turned the number over: the arm",
                      TechDiscThrowState.HyzerNegatedBecause(true, false), "forehand");
            CheckLine("the hand", TechDiscThrowState.HyzerNegatedBecause(false, true), "left-hand disc");
            CheckLine("and both, as one negation rather than two",
                      TechDiscThrowState.HyzerNegatedBecause(true, true), "forehand and left-hand disc");
            Check("a number that did not move is said as no reason at all",
                  TechDiscThrowState.HyzerNegatedBecause(false, false) == null);

            // What the release does with a left-handed disc, and what the box says after it: the
            // arrow is the number on the disc, whichever flag turned it over.
            var t = ThrowRecord.FromJson(
                "{\"id\":\"44\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000,\"hyzerAngle\":12}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var disc = TechDiscThrowState.HyzerForDisc(Written["hyzerAngle"], false, true);
            Written["hyzerAngle"] = disc;
            TechDiscThrowState.RecordReleaseValue("hyzerAngle", disc);
            Check("a left-handed backhand disc leaves with the angle turned over", disc == -12f);
            Check("and the box prints the throw's angle, with no marker for the turn-over the " +
                  "disc took", Has(Block("4 s", true), "hyzer +12.0\u00b0") && !Has(Block("4 s", true), "->"));
            TechDiscThrowState.Clear();
        }

        /// <summary>
        /// The hand mismatch is said and not repaired. Two rules are checked here: that the words
        /// fit the width the box's small type was measured at, and that nothing in them is a switch
        /// - the mod never calls `SettingsManager.SetLeftyMode` for a throw, and the line points at
        /// the settings screen instead. The one call in the plugin sits behind `Debug.LeftyMode` in
        /// LeftyHarness.cs, which is not compiled into this check.
        /// </summary>
        private static void TheHandMismatchIsReportedNotFixed()
        {
            var warn = TechDiscThrowState.HandMismatchLine(true, false);
            CheckLine("a left-handed throw while the game throws right-handed", warn,
                      "lefty throw  game right-handed  Lefty mode on");
            Check("inside the width the key note was measured at", warn.Length <= TechDiscThrowState.WarnMaxChars);
            Check("and it names the setting rather than promising a switch",
                  Has(warn, "Lefty mode on") && !Has(warn, "switched") && !Has(warn, "fixed"));

            var warnBack = TechDiscThrowState.HandMismatchLine(false, true);
            CheckLine("the other way round names the other setting", warnBack,
                      "righty throw  game left-handed  Lefty mode off");
            Check("and fits the same width", warnBack.Length <= TechDiscThrowState.WarnMaxChars);

            Check("hands that agree warn about nothing",
                  TechDiscThrowState.HandMismatchLine(true, true) == null &&
                  TechDiscThrowState.HandMismatchLine(false, false) == null);
            Check("a hand nobody named warns about nothing either",
                  TechDiscThrowState.HandMismatchLine(null, false) == null &&
                  TechDiscThrowState.HandMismatchLine(true, null) == null &&
                  TechDiscThrowState.HandMismatchLine(null, null) == null);

            var log = TechDiscThrowState.HandMismatchLog("1795136250", true, false);
            Check("the log line says which throw, which hand it names and which hand the game is in",
                  Has(log, "techdisc throw 1795136250 was thrown left-hand") &&
                  Has(log, "right-hand mode") && Has(log, "fly right-handed"));
            Check("and says in so many words that nothing was changed, and where the setting lives",
                  Has(log, "nothing here changes it") && Has(log, "settings screen"));
            var logBack = TechDiscThrowState.HandMismatchLog("42", false, true);
            Check("the other direction says the other two hands", Has(logBack, "was thrown right-hand") &&
                  Has(logBack, "left-hand mode") && Has(logBack, "fly left-handed"));
            Check("agreeing hands write no log line", TechDiscThrowState.HandMismatchLog("42", true, true) == null);
            Check("a game whose hand this build did not answer writes no log line", TechDiscThrowState.HandMismatchLog("42", true, null) == null);
            Check("the warning's budget is the small type's, never wider than the status line's",
                  TechDiscThrowState.WarnMaxChars <= TechDiscThrowState.StatusMaxChars);
        }

        /// <summary>
        /// The status line's three parts and the width they have to share. The arm and the hand are
        /// the two words a throw that flew wrong is looked for on the screen, so the link's words
        /// give way to them; the line is measured against the same 58 characters that the box's
        /// 410 px at the status font's 14 px gave, now carrying 5 more characters than it did
        /// before the hand was added.
        /// </summary>
        private static void TheStatusLineCarriesArmAndHand()
        {
            var link = "throw detected (127.0.0.1:8099)";
            CheckLine("the link alone when the game answers neither arm nor hand",
                      TechDiscThrowState.StatusLine(link, null, null), link);
            CheckLine("the arm, as the box used to say it", TechDiscThrowState.StatusLine(link, "backhand", null),
                      "throw detected (127.0.0.1:8099)  arm backhand");
            var both = TechDiscThrowState.StatusLine(link, "backhand", "lefty");
            CheckLine("and the hand beside it", both, "throw detected (127.0.0.1:8099)  arm backhand  lefty");
            Check("within the box's width", both.Length <= TechDiscThrowState.StatusMaxChars);
            Check("the longest of the four words the box can pair", MaxLine(
                      TechDiscThrowState.StatusLine(link, "forehand", "righty")) <= TechDiscThrowState.StatusMaxChars);

            var longish = "link error (Cannot connect to destination host) - retry 30.0 s";
            var cut = TechDiscThrowState.StatusLine(longish, "forehand", "righty");
            Check("a long link gives way before the arm and the hand are cut",
                  cut.Length <= TechDiscThrowState.StatusMaxChars && Has(cut, "arm forehand  righty") && Has(cut, "~"));
            var widest = TechDiscThrowState.StatusLine("reconnecting - retry 300.0 s", "backhand", "lefty");
            Check("and no pairing of the words the link and the game can say outgrows the box",
                  MaxLine(widest) <= TechDiscThrowState.StatusMaxChars);
            CheckLine("no link and no hand is an empty line rather than a stray space",
                      TechDiscThrowState.StatusLine("", null, null), "");
            CheckLine("a hand with no arm is said on its own", TechDiscThrowState.StatusLine("idle", null, "lefty"),
                      "idle  lefty");
            CheckLine("a null link is not a null line, and not a line that starts at a gap",
                      TechDiscThrowState.StatusLine(null, "backhand", "lefty"), "arm backhand  lefty");
        }

        /// <summary>
        /// The game's stances, the arms each one has, and the twin a switch moves to. The
        /// numbers are the shipped build's InputStyle values; the pairs are the only switches
        /// there are, and everything else has to answer "none" rather than move a player into
        /// a stance they did not choose.
        /// </summary>
        private static void TheStancesAndTheirArms()
        {
            CheckLine("the enum's own name for the backhand standstill", ArmStyleRule.Name(0), "Standstill_backhand");
            CheckLine("and for the runup forehand", ArmStyleRule.Name(3), "Runup_forehand");
            CheckLine("and for the knee forehand", ArmStyleRule.Name(14), "Knee_forehand");
            CheckLine("and for the push putt", ArmStyleRule.Name(4), "Putting_Push");
            Check("a style this build does not name is said as a number, not invented a name",
                  Has(ArmStyleRule.Name(99), "style 99") && Has(ArmStyleRule.Name(-1), "style -1"));

            Check("a standstill has both arms", ArmStyleRule.HasTwoArms(0) && ArmStyleRule.HasTwoArms(1));
            Check("so does a runup", ArmStyleRule.HasTwoArms(2) && ArmStyleRule.HasTwoArms(3));
            Check("so does a knee", ArmStyleRule.HasTwoArms(13) && ArmStyleRule.HasTwoArms(14));
            Check("a putt swing has no arm to switch", !ArmStyleRule.HasTwoArms(4) &&
                  !ArmStyleRule.HasTwoArms(5) && !ArmStyleRule.HasTwoArms(15) && !ArmStyleRule.HasTwoArms(16));
            Check("a sidestep has none either", !ArmStyleRule.HasTwoArms(7) && !ArmStyleRule.HasTwoArms(8));

            Check("standing backhand, asked forehand: the forehand standstill", ArmStyleRule.Twin(0, true) == 1);
            Check("standing forehand, asked backhand: the backhand standstill", ArmStyleRule.Twin(1, false) == 0);
            Check("a runup switches inside the runup", ArmStyleRule.Twin(2, true) == 3 && ArmStyleRule.Twin(3, false) == 2);
            Check("a knee switches inside the knee", ArmStyleRule.Twin(13, true) == 14 && ArmStyleRule.Twin(14, false) == 13);
            Check("a stance already the wanted arm is itself, which is not a switch",
                  ArmStyleRule.Twin(2, false) == 2 && ArmStyleRule.Twin(3, true) == 3 && ArmStyleRule.Twin(14, true) == 14);
            Check("a stance with no twin is answered with none", ArmStyleRule.Twin(4, true) == -1 &&
                  ArmStyleRule.Twin(8, false) == -1 && ArmStyleRule.Twin(16, true) == -1 && ArmStyleRule.Twin(-1, true) == -1);
            Check("a switch never jumps stance", ArmStyleRule.Twin(0, true) != 3 && ArmStyleRule.Twin(2, true) != 1 &&
                  ArmStyleRule.Twin(13, true) != 1);

            Check("the forehand styles read forehand", ArmStyleRule.ArmOf(1) == true &&
                  ArmStyleRule.ArmOf(3) == true && ArmStyleRule.ArmOf(14) == true);
            Check("the backhand styles read backhand", ArmStyleRule.ArmOf(0) == false &&
                  ArmStyleRule.ArmOf(2) == false && ArmStyleRule.ArmOf(13) == false);
            Check("the sidestep names the arm its own name gives it", ArmStyleRule.ArmOf(8) == true);
            Check("a putt swing names none", ArmStyleRule.ArmOf(4) == null && ArmStyleRule.ArmOf(15) == null);
            Check("an unknown style says nothing rather than backhand", ArmStyleRule.ArmOf(-1) == null);
            CheckLine("the word for a forehand", ArmStyleRule.ArmWord(true), "forehand");
            CheckLine("the word for a backhand", ArmStyleRule.ArmWord(false), "backhand");
        }

        /// <summary>
        /// LaunchAngleMode.Replace: the throw's launch angle goes onto the disc as the whole
        /// release angle rather than as an addition to the aim. What Add mode and Replace share is
        /// the line's content: `launch +8.0°` - the number Tech Disc recorded, and nothing about
        /// the aim or the mode. Both modes put the same number on the disc; only what it is added
        /// to differs, and that is the `angle` line above the block and the log line's `launch=`.
        /// </summary>
        private static void ReplaceLaunchMode()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"3\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, true, Writer);
            Check("Replace still puts the throw's launch angle on the disc",
                  Written.GetValueOrDefault("launchAngle") == 8f);
            var block = TechDiscThrowState.PanelBlock("4 s", false, null);
            Check("and the panel's launch line is the throw's number, with no aim against it and " +
                  "no marker naming the mode - a config setting is not a reading, and the log " +
                  "line says which mode threw",
                  Has(block, "launch +8.0\u00b0") && !Has(block, "aim") && !Has(block, "whole angle") &&
                  !Has(block, "->") && !Has(block, "(game)"));
        }

        // ---- what a throw does not carry ----------------------------------------------

        private static void MissingSpinIsNoneNotZero()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"4\",\"throwTime\":1763000000000,\"speedMph\":55,\"hyzerAngle\":12," +
                "\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var block = Block("4 s", false);

            Check("a value the throw did not report is not written", !Written.ContainsKey("spinRpm"));
            CheckLine("the four values it did report are written", line,
                      " mph=55.0 hyzer=12.0 nose=-5.0 elev=8.0");
            Check("the missing spin prints --, not 0",
                  Has(block, "spin --") && !Has(block, "spin 0.0 rpm"));
            Check("no line claims 0 rpm", !Has(block, "0.0 rpm"));
        }

        private static void ThrowWithNoNumbers()
        {
            // The API can omit a value that was not stored or not valid; a throw that
            // carried none of the five is the case where the game's own launch state stands.
            var t = ThrowRecord.FromJson("{\"id\":\"5\",\"throwTime\":1763000000000}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var block = Block("4 s", false);

            CheckLine("a throw with none of the numbers writes nothing", line, "");
            Check("and nothing reaches the launch values", Written.Count == 0);
            Check("and the panel says the game's own values throw",
                  Has(block, "not armed - this throw carried no numbers"));
            Check("every input line says the game keeps its own value", Count(block, "--") == 5);
        }

        private static void SpeedOnlyThrowStillThrows()
        {
            // A throw that reports speed and nothing else is still a throw: its speed goes
            // onto the disc and the other four stay the game's. This is why "none" must be
            // per input rather than a whole-throw state.
            var t = ThrowRecord.FromJson("{\"id\":\"13\",\"throwTime\":1763000000000,\"speedMph\":11.2}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            var line = TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var block = Block("4 s", false);

            CheckLine("a speed-only throw writes the speed alone", line, " mph=11.2");
            Check("its speed is on the panel", Has(block, "speed 11.2 mph"));
            Check("and the other four say the game keeps them", Count(block, "--") == 4);
        }

        private static void LowSpeedAttempt()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"6\",\"throwTime\":1763000000000,\"speedMph\":6.8,\"warningStatus\":\"LOW_SPEED\"," +
                "\"primaryType\":\"putt\"}");
            TechDiscThrowState.Register(t, null);
            // The link's play path stops here: an attempt is acknowledged and never applied,
            // so nothing is written and the reason is what the panel gets.
            TechDiscThrowState.MarkNotWritten("below 10 mph: the API sends an attempt with its speed only, so there are no numbers to put on the disc");
            Written.Clear();
            var block = Block("2 s", false);

            Check("under 10 mph is an attempt, not a throw", t.IsLowSpeed);
            Check("an attempt writes nothing", Written.Count == 0 && !TechDiscThrowState.WrittenToDisc);
            Check("the panel says why", Has(block, "not armed - a 6.8 mph attempt"));
            Check("an attempt lists no spin, hyzer, nose or launch line",
                  !Has(block, "spin ") && !Has(block, "hyzer ") && !Has(block, "nose ") && !Has(block, "launch ") &&
                  !Has(block, "--"));
        }

        private static void ApplySwitchOff()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"7\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, null);
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenSwitch);
            var block = Block("4 s", false);

            Check("the numbers still arrive when ApplyThrowToLaunch is off",
                  Has(block, "hyzer +12.0\u00b0"));
            Check("the reason is said once, on the state line",
                  Has(block, "not armed - ApplyThrowToLaunch is off"));
            Check("and no line marks a value as the game's own: the numbers shown are the " +
                  "throw's, and why the disc did not take them is the state line's",
                  Count(block, "(game)") == 0 && !Has(block, "->") &&
                  Has(block, "spin -1000.0 rpm") && Has(block, "launch +8.0\u00b0"));
            Check("so the reason is not repeated on every line, which would overflow the panel",
                  Count(block, "ApplyThrowToLaunch") == 1 && MaxLine(block) <= PanelLineChars);
        }

        /// <summary>
        /// Numbers that were armed and then dropped: the link stopped between a throw arriving
        /// and the next swing, so nothing stands behind the numbers any more. The panel cannot
        /// go on pointing at values no disc will take - that is the state that used to be
        /// reached by switching the throw source, which has no switch now.
        /// </summary>
        private static void NumbersArmedAndThenDropped()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"91\",\"throwTime\":1763000000000,\"throw_type\":\"drive\",\"speedMph\":58.3,\"spinRpm\":-1120," +
                "\"hyzerAngle\":10,\"noseAngle\":4,\"launchAngle\":7}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            Check("while the throw is on the disc, its five values are armed",
                  Written.Count == 5 && Has(Block("4 s", false), "armed  91"));

            // What the link's stop does: the override is dropped and the registered throw with it.
            LaunchOverride.Clear();
            Written.Clear();
            TechDiscThrowState.Clear();
            var block = Block("4 s", false);

            Check("the panel says there is nothing registered", block == "no throw yet");
            Check("so it claims no number for this lie", Count(block, "(game)") == 0 &&
                  !Has(block, "speed 58.3 mph"));
            Check("and the drop leaves no armed value behind",
                  LaunchOverride.SpeedMph == LaunchOverride.Unset && !LaunchOverride.Armed);
        }

        /// <summary>
        /// A throw outside TechDisc.RecentWindowSec: the link shows it and arms nothing. This
        /// is the "replaying my last throw" case - a throw from the account's history must
        /// not become the launch state of the disc you are about to throw.
        /// </summary>
        private static void LateThrowArmsNothing()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"77\",\"throwTime\":1763000000000,\"speedMph\":58.3,\"spinRpm\":-1120," +
                "\"hyzerAngle\":10,\"noseAngle\":4,\"launchAngle\":7}");
            TechDiscThrowState.Register(t, null);
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenStale);
            Written.Clear();
            var block = Block("2 h", false);

            Check("a late throw's numbers are shown, so the box says what arrived",
                  Has(block, "speed 58.3 mph") && Has(block, "launch +7.0\u00b0"));
            Check("and it says nothing is armed for this lie, which is the whole message, so the " +
                  "throw's id and age stay in the log rather than on the one line the box has",
                  Has(block, "not armed - older than the recent window") && !Has(block, "  2 h ago"));
            Check("so no line claims a number went onto the disc, and none says whose did",
                  !Has(block, "->") && Count(block, "(game)") == 0);
            Check("and the reason is said once, so the block stays inside its rect",
                  Count(block, "recent window") == 1 && MaxLine(block) <= PanelLineChars);
        }

        /// <summary>
        /// The game threw a putt after a throw was armed: the numbers are dropped, and the
        /// panel must stop pointing at values the disc did not take.
        /// </summary>
        private static void PuttDropsWhatWasArmed()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"78\",\"throwTime\":1763000000000,\"throw_type\":\"drive\",\"speedMph\":58.3,\"spinRpm\":-1120," +
                "\"hyzerAngle\":10,\"noseAngle\":4,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            Check("the throw's numbers are on the override before the disc leaves",
                  Written.Count == 5 && Has(Block("4 s", false), "armed  78"));

            // What LaunchTuner does on a putt: clear the armed values, mark why.
            LaunchOverride.Clear();
            Written.Clear();
            TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenPutt);
            var block = Block("4 s", false);

            Check("the panel says the game threw the putt",
                  Has(block, "not armed - the game threw a putt"));
            Check("the numbers the Tech Disc reported are still shown",
                  Has(block, "speed 58.3 mph") && Has(block, "hyzer +10.0\u00b0"));
            Check("but nothing any longer says they reached the disc, and nothing says whose " +
                  "value threw either",
                  !block.StartsWith("armed") && !block.StartsWith("thrown") &&
                  Count(block, "(game)") == 0 && !Has(block, "->"));
            Check("and the drop leaves no armed value behind", LaunchOverride.SpeedMph == LaunchOverride.Unset);
            Check("and the block still fits the panel's rect", MaxLine(block) <= PanelLineChars);
        }

        // ---- the states around a throw -------------------------------------------------

        private static void BeforeAnyThrow()
        {
            TechDiscThrowState.Clear();
            var block = Block("4 s", false);
            Check("before any throw the panel says there is nothing to throw with",
                  block == "no throw yet");
            Check("and says nothing else, so the box stays small before the first throw",
                  Count(block, "\n") == 0);
        }

        /// <summary>
        /// The block's first line, which carries the throw's state: whether its numbers are on
        /// the disc or already flew, which throw they came from, and how old it is. The throw's
        /// type used to be on this line as well, which is what pushed it past the panel's width;
        /// the throw's log line names the type.
        /// </summary>
        private static void HeaderLines()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"1795136250\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8,\"primaryType\":\"RHBH\"," +
                "\"secondaryType\":\"Hyzer\"}");
            TechDiscThrowState.Register(t, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var block = Block("4 s", false);
            Check("the state line names the throw and its age", Has(block, "armed  1795136250  4 s ago"));
            Check("the throw's type is not on the block: the throw's log line names it, and the " +
                  "type is the part that used to overflow this line",
                  !Has(block, "RHBH") && !Has(block, "Hyzer"));
            Check("no debug or history label is on it: the only throw the panel can show is one the link waited for",
                  !Has(block, "[debug"));
            Check("and the block stays inside the panel's width", MaxLine(block) <= PanelLineChars);
        }

        /// <summary>
        /// What the box does not print: the disc the Tech Disc throw was made with, and the
        /// throw's wobble. The disc that flies is the hole's, not the one Tech Disc had in
        /// hand, so naming one on the box invites a comparison that means nothing; wobble has no
        /// game field. Both are still in the throw's log line, which has the room the box does not.
        /// </summary>
        private static void DiscLineAndWobbleStaysInTheLog(string body)
        {
            var t = ThrowRecord.FromJson(body);
            TechDiscThrowState.Register(t, "Explorer (Innova Star) 12.5/6/-1.5/175");
            var block = Block("4 s", false);
            Check("the disc the throw was made with is not on the panel",
                  !Has(block, "disc ") && !Has(block, "Explorer"));
            Check("and it is still recorded, for whoever reads the throw rather than the box",
                  TechDiscThrowState.Disc == "Explorer (Innova Star) 12.5/6/-1.5/175");
            Check("wobble is not on the panel: the throw's log line names it, and the panel " +
                  "has no room to spend on a value the game does not take",
                  !Has(block, "wobble"));

            var noExtras = ThrowRecord.FromJson(
                "{\"id\":\"8\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(noExtras, null);
            var b2 = Block("4 s", false);
            Check("no disc line when nothing is known about the disc either", !Has(b2, "disc "));
            Check("and still no wobble line", !Has(b2, "wobble "));
        }

        private static void ArmedUntilFlown()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"9\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8}");
            TechDiscThrowState.Register(t, null);
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            Check("registered numbers show before any disc has flown",
                  Has(Block("4 s", false), "armed  9"));
            Check("and say they flew once one has",
                  Has(Block("4 s", true), "thrown  9"));
        }

        private static void ReRegistered()
        {
            var full = ThrowRecord.FromJson(
                "{\"id\":\"10\",\"throwTime\":1763000000000,\"speedMph\":55,\"spinRpm\":-1000," +
                "\"hyzerAngle\":12,\"noseAngle\":5,\"launchAngle\":8,\"wobble\":2.5," +
                "\"discPresetId\":\"a\",\"primaryType\":\"RHBH\",\"secondaryType\":\"Hyzer\"}");
            TechDiscThrowState.Register(full, "Force (Discraft Star) 12/5/-1/175");
            TechDiscThrowState.ApplyInputs(full, false, false, true, false, Writer);

            var next = ThrowRecord.FromJson("{\"id\":\"11\",\"throwTime\":1763000000001,\"speedMph\":45}");
            TechDiscThrowState.Register(next, null);
            Written.Clear();
            TechDiscThrowState.ApplyInputs(next, false, false, true, false, Writer);
            var block = Block("1 s", false);

            Check("the newer throw's state line names it", Has(block, "armed  11  1 s ago"));
            Check("nothing of the older throw is left on the panel",
                  !Has(block, " 10") && !Has(block, "12/5/-1/175") && !Has(block, "wobble 2.5"));
            Check("and the values this throw did not report say the game keeps them",
                  Has(block, "speed 45.0 mph") && Count(block, "--") == 4);
            Check("and no line is longer than the panel is wide", MaxLine(block) <= PanelLineChars);
        }

        private static void Cleared()
        {
            TechDiscThrowState.Clear();
            Check("clearing empties the inputs", TechDiscThrowState.Inputs.Count == 0);
            Check("and the panel says nothing is registered",
                  Has(Block(null, false), "no throw yet"));
            Check("with no age read, no age is claimed",
                  !Has(Block(null, false), "ago"));
        }

        private static void InvariantNumbers()
        {
            var t = ThrowRecord.FromJson(
                "{\"id\":\"12\",\"throwTime\":1763000000000,\"speedMph\":53.4,\"spinRpm\":-972.1," +
                "\"hyzerAngle\":13.8,\"noseAngle\":6.6,\"launchAngle\":9.2}");
            TechDiscThrowState.Register(t, null);
            TechDiscThrowState.ApplyInputs(t, false, false, true, false, Writer);
            var block = Block("4 s", false);
            Check("numbers keep the decimal point, whatever the machine's culture is",
                  Has(block, "53.4") && !Has(block, "53,4") && !Has(block, "972,1"));
        }

        // ---- whether the mod touches the throw at all -----------------------------------

        /// <summary>
        /// The rule that decides whether the launch override is written. It used to carry a
        /// second half - the throw source, which Ctrl+F12 switched and which put the game's own
        /// controls in charge whatever the config held - and that switch is gone. What decides is
        /// whether anything is armed: a Tech Disc throw's numbers, or Launch.Enabled with the
        /// config's values. With neither, the game's own swing throws whatever the Launch.* keys
        /// hold, which is what a stale test config used to break.
        /// </summary>
        private static void NothingArmedWritesNothing()
        {
            LaunchOverride.Clear();
            Check("with the override off and nothing armed, nothing is written",
                  !LaunchOverride.Writes(false, false, false));
            Check("the override on - Launch.Enabled, or a config file a test run left behind - writes",
                  LaunchOverride.Writes(true, false, false));
            Check("and a throw that armed its own numbers writes even with Launch.Enabled off",
                  armed(() => LaunchOverride.Writes(false, false, false)) == true);
            Check("clearing the armed throw takes it off the disc again",
                  !LaunchOverride.Writes(false, false, false));
            Check("a drive's numbers armed and a putt swing coming: nothing is written",
                  armed(() => LaunchOverride.Writes(true, true, false)) == false);
            Check("a putt's numbers armed and a putt swing coming: they are written",
                  armed(() => LaunchOverride.Writes(true, true, true)) == true);
        }

        private static void APuttIsTheGamesOwnThrow()
        {
            LaunchOverride.Clear();
            Check("a swing the game is putting with is left to the game",
                  LaunchOverride.LeftToTheGame(true, false));
            Check("a drive swing is not", !LaunchOverride.LeftToTheGame(false, false));
            Check("and a Tech Disc putt thrown on the game's putt swing keeps its own numbers",
                  !LaunchOverride.LeftToTheGame(true, true));
            Check("so a drive's numbers cannot be written on a putt",
                  !LaunchOverride.Writes(true, true, false));
            Check("even when a drive armed them",
                  armed(() => LaunchOverride.Writes(false, true, false)) == false);
            Check("and a putt's numbers go onto a putt swing",
                  armed(() => LaunchOverride.Writes(false, true, true)) == true);
        }

        /// <summary>
        /// TechDisc.PuttingUsesSelectedEngine on the write rule: the one thing that lets a throw's
        /// numbers onto a swing the game is putting with. It is armed-only, because the option asks
        /// for the throw a person made with their Tech Disc - the config's Launch.Enabled is not such
        /// a throw, so a harness that wants a putt's numbers still has to name a putt.
        /// </summary>
        private static void ThePuttingBoxIsArmedOnly()
        {
            LaunchOverride.Clear();
            Check("with the box on, a putt swing with nothing armed is still the game's own throw",
                  LaunchOverride.LeftToTheGame(true, false, true) && !LaunchOverride.Writes(false, true, false, true));
            Check("because the box asks for a Tech Disc throw, and Launch.Enabled is not one",
                  !LaunchOverride.Writes(true, true, false, true));
            Check("and an armed Tech Disc throw is taken onto the putt swing",
                  armed(() => LaunchOverride.LeftToTheGame(true, false, true)) == false &&
                  armed(() => LaunchOverride.Writes(false, true, false, true)) == true);
            Check("a drive's numbers, once armed, are the throw the option asks for",
                  armed(() => LaunchOverride.Writes(true, true, false, true)) == true);
            Check("and a putt's own numbers are taken either way",
                  armed(() => LaunchOverride.Writes(false, true, true, true)) == true);
            Check("with the box off again the armed drive is left to the game's putt swing",
                  armed(() => LaunchOverride.LeftToTheGame(true, false, false)) == true &&
                  armed(() => LaunchOverride.Writes(true, true, false, false)) == false);
            Check("and a call that names no putting option asks the rule as the game ships it",
                  armed(() => LaunchOverride.Writes(true, true, false)) == false &&
                  armed(() => LaunchOverride.Writes(false, true, true)) == true);
            LaunchOverride.Clear();
        }

        /// <summary>
        /// Which value goes onto the disc when both a Tech Disc throw and the config file hold
        /// one. The throw wins; a value neither holds stays unset, which means the game's own.
        /// </summary>
        private static void ArmedValueBeatsTheConfig()
        {
            LaunchOverride.Clear();
            Check("nothing armed: the config value is what throws",
                  LaunchOverride.Effective(LaunchOverride.Unset, 55f) == 55f);
            Check("neither holds one: the game's own value throws",
                  LaunchOverride.Effective(LaunchOverride.Unset, LaunchOverride.Unset) == LaunchOverride.Unset);

            LaunchOverride.Arm("speedMph", 53.4f);
            Check("armed: the throw's speed wins over the config's",
                  LaunchOverride.Effective(LaunchOverride.SpeedMph, 55f) == 53.4f);
            Check("a value the throw did not report is still the config's or the game's",
                  LaunchOverride.Effective(LaunchOverride.NoseAngle, 6f) == 6f);
            LaunchOverride.Clear();
            LaunchOverride.Arm("wobble", 2.2f);
            Check("wobble has no game field, so it arms nothing", !LaunchOverride.Armed);
            LaunchOverride.Clear();
            Check("and after clearing, the config value is what throws again",
                  LaunchOverride.Effective(LaunchOverride.SpeedMph, 55f) == 55f);
        }

        /// <summary>Run an action with a throw armed on the override, then clear it, so the
        /// static state does not leak into the checks around it.</summary>
        private static T armed<T>(Func<T> f)
        {
            LaunchOverride.Clear();
            LaunchOverride.Arm("speedMph", 53.4f);
            LaunchOverride.ThrowId = "1795136250";
            var r = f();
            LaunchOverride.Clear();
            return r;
        }

        // ---- the launch angle as a vector -------------------------------------------------

        /// <summary>
        /// The direction arithmetic behind the launch angle - AngleProjection, which
        /// `LaunchTuner.WithElevation` tilts the disc's vector with and `AngleLines` draws the
        /// 0-degree line from. The two claims the line on the screen makes are arithmetic, so
        /// they are checked here rather than by throwing a disc: a level direction is level and
        /// keeps the azimuth the aim was pointing at, and tilting to an angle puts exactly that
        /// angle in the vector - which is what makes the gap between the crosshairs and the
        /// drawn line the launch angle rather than a drawing of roughly the right size.
        /// </summary>
        private static void TheLaunchAngleVector()
        {
            // An aim over the +z azimuth with a little +x in it and 18.8 degrees of pitch:
            // the shape of what the game's aim holder hands over when the mouse is held above
            // level. It is deliberately not a unit vector - the game's direction is not.
            const double ax = 0.6, ay = 0.34, az = 0.8;

            AngleProjection.Level(ax, ay, az, out double lx, out double ly, out double lz);
            Check("the 0-degree direction of a pitched aim is level", Near(ly, 0.0));
            Check("and it is a direction, not a length", Near(Len(lx, ly, lz), 1.0));
            Check("flattening the aim does not turn it", Near(AngleProjection.AzimuthDeg(lx, ly, lz),
                                                             AngleProjection.AzimuthDeg(ax, ay, az)));
            Check("0 degrees read back out of it is 0", Near(AngleProjection.ElevationDeg(lx, ly, lz), 0.0));

            var up15 = Tilted(ax, ay, az, 15.0);
            Check("tilting the aim 15 degrees uphill puts 15 degrees in the vector",
                  Near(AngleProjection.ElevationDeg(up15[0], up15[1], up15[2]), 15.0));
            Check("the uphill tilt still throws along the aim's azimuth",
                  Near(AngleProjection.AzimuthDeg(up15[0], up15[1], up15[2]),
                       AngleProjection.AzimuthDeg(ax, ay, az)));
            var down20 = Tilted(ax, ay, az, -20.0);
            Check("an aim tilted downhill reads negative", Near(AngleProjection.ElevationDeg(down20[0], down20[1], down20[2]), -20.0));
            var straight = Tilted(ax, ay, az, 90.0);
            Check("and straight up is 90, with no horizontal aim left", Near(AngleProjection.ElevationDeg(straight[0], straight[1], straight[2]), 90.0));

            var atZero = Tilted(ax, ay, az, 0.0);
            Check("tilting to 0 degrees is the same line the screen draws",
                  Near(AngleProjection.ElevationDeg(atZero[0], atZero[1], atZero[2]),
                       AngleProjection.ElevationDeg(lx, ly, lz)));

            // What the game builds before the mod touches it: aim pitch plus the hole's tilt,
            // read back out of direction. Tilting a vector to the elevation it already carries
            // must give that same vector, or the elevation the log prints and the vector the
            // physics received would drift apart.
            var carries = AngleProjection.ElevationDeg(ax, ay, az);
            Check("the elevation read out of a direction is the angle its y says",
                  Near(carries, Math.Atan2(ay, Math.Sqrt(ax * ax + az * az)) * 180.0 / Math.PI, 1e-6));
            var same = Tilted(ax, ay, az, carries);
            var m = Len(ax, ay, az);
            Check("tilting a direction to the elevation it already holds leaves the direction alone",
                  Near(same[0], ax / m) && Near(same[1], ay / m) && Near(same[2], az / m));

            // The two degenerate aims, said rather than guessed: an aim holder pointing
            // straight up has no horizontal aim to flatten, and no vector at all is not an
            // angle. Both have to be answerable, because AngleLines would otherwise draw a
            // line from a direction that does not exist.
            AngleProjection.Level(0.0, 1.0, 0.0, out double ux, out double uy, out double uz);
            Check("a straight-up aim still has a level direction to draw, taken along +z",
                  Near(uy, 0.0) && Near(uz, 1.0) && Near(ux, 0.0));
            AngleProjection.WithElevation(0.0, 0.0, 0.0, 12.0, out double nx, out double ny, out double nz);
            Check("no vector at all is the +z aim tilted, not a zero-length throw",
                  Near(nx, 0.0) && Near(ny, Math.Sin(12.0 * Math.PI / 180.0)) && Near(nz, Math.Cos(12.0 * Math.PI / 180.0)));
            Check("a vector with no length has no elevation, and is said as none rather than 0",
                  double.IsNaN(AngleProjection.ElevationDeg(0.0, 0.0, 0.0)));
            Check("so a level azimuth of a straight-up aim is said as none too",
                  double.IsNaN(AngleProjection.AzimuthDeg(0.0, 1.0, 0.0)));
        }

        /// <summary>
        /// The sign the aim goes in with, which is the difference between the disc following
        /// the mouse and the disc answering it. The game's own aim angle is the aim holder's
        /// local euler x (`PlayerBehaviour.GetAimUpAngle`), and Unity tilts a transform
        /// downward for a positive X - so that number, used as the base the Tech Disc's
        /// launchAngle is added to, aimed uphill into a lower release and downhill into a
        /// higher one. The pitch is read off the direction the disc flies along instead:
        /// degrees above the horizontal, up positive, which is the same convention
        /// `LaunchTuner` tilts the vector with and the same one the panel and the dashes use.
        /// </summary>
        private static void TheAimSignAddsRatherThanSubtracts()
        {
            // The direction the game hands over for an aim held 10 degrees above level.
            var uphill = Tilted(0.0, 0.0, 1.0, 10.0);
            var aimUp = AngleProjection.ElevationDeg(uphill[0], uphill[1], uphill[2]);
            Check("an aim held above level is a positive angle", Near(aimUp, 10.0));
            var thrownUp = Tilted(uphill[0], uphill[1], uphill[2], aimUp + 9.2);
            Check("and a Tech Disc launchAngle of 9.2 on it leaves 19.2 degrees up",
                  Near(AngleProjection.ElevationDeg(thrownUp[0], thrownUp[1], thrownUp[2]), 19.2));
            Check("still along the same aim line",
                  Near(AngleProjection.AzimuthDeg(thrownUp[0], thrownUp[1], thrownUp[2]),
                       AngleProjection.AzimuthDeg(uphill[0], uphill[1], uphill[2])));

            var downhill = Tilted(0.0, 0.0, 1.0, -10.0);
            var aimDown = AngleProjection.ElevationDeg(downhill[0], downhill[1], downhill[2]);
            Check("an aim held below level is a negative angle", Near(aimDown, -10.0));
            var thrownDown = Tilted(downhill[0], downhill[1], downhill[2], aimDown + 9.2);
            Check("and the same 9.2 off that downhill aim leaves just below level",
                  Near(AngleProjection.ElevationDeg(thrownDown[0], thrownDown[1], thrownDown[2]), -0.8));

            var level = Tilted(0.0, 0.0, 1.0, 0.0);
            var thrownLevel = Tilted(level[0], level[1], level[2],
                                     AngleProjection.ElevationDeg(level[0], level[1], level[2]) + 0.0);
            Check("a level aim and a 0-degree throw leave level",
                  Near(AngleProjection.ElevationDeg(thrownLevel[0], thrownLevel[1], thrownLevel[2]), 0.0));
        }

        /// <summary>
        /// The arrow keys' turn of the aim, which is what the panel's `aim keys` line and the
        /// launch line's `aimkeys=` say. The game turns the aim about the world's up -
        /// `aimHolder.Rotate(Vector3.up, x)` for a mouse or stick delta to the right - which
        /// moves a north aim toward +x, and AzimuthDeg is atan2(x, z), so a turn right is a
        /// positive turn: the sign every angle in this mod is read with. And the turn is
        /// wrapped, so an aim pushed through north says 2 degrees and not -358.
        /// </summary>
        private static void TheArrowKeysTurnIsSaidInAngles()
        {
            var north = new[] { 0.0, 0.0, 1.0 };

            Check("an aim the arrows turned to the right is a positive turn",
                  Near(AngleProjection.TurnDeg(Azimuth(north), Azimuth(TurnedAboutUp(north, 10.0))), 10.0));
            Check("and one turned to the left is a negative turn",
                  Near(AngleProjection.TurnDeg(Azimuth(north), Azimuth(TurnedAboutUp(north, -10.0))), -10.0));
            Check("an aim nobody steered is no turn", Near(AngleProjection.TurnDeg(Azimuth(north), Azimuth(north)), 0.0));
            Check("a turn across north is said the short way round",
                  Near(AngleProjection.TurnDeg(179.0, -179.0), 2.0));
            Check("and the other way round the other way", Near(AngleProjection.TurnDeg(-179.0, 179.0), -2.0));
            Check("a full circle round is no turn", Near(AngleProjection.TurnDeg(0.0, 360.0), 0.0));
            Check("an aim the game could not read is not reported as no turn",
                  double.IsNaN(AngleProjection.TurnDeg(double.NaN, 10.0)));

            // The two numbers on the line come from one direction: turned 20 degrees right
            // from an aim held 10 degrees up. That is what the disc is released along, so a
            // line saying `+10.0° up  +20.0° right` has to carry both.
            var upRight = TurnedAboutUp(Tilted(north[0], north[1], north[2], 10.0), 20.0);
            Check("steering up and right leaves an aim 10 degrees up and 20 degrees right",
                  Near(AngleProjection.ElevationDeg(upRight[0], upRight[1], upRight[2]), 10.0) &&
                  Near(AngleProjection.TurnDeg(Azimuth(north), Azimuth(upRight)), 20.0));
            Check("and still that same elevation after the turn, so the panel's two numbers agree",
                  Near(AngleProjection.AzimuthDeg(upRight[0], upRight[1], upRight[2]), 20.0));
        }

        /// <summary>An aim turned about the world's up, which is how the game turns it: a
        /// positive turn is toward +x, the aim's right.</summary>
        private static double[] TurnedAboutUp(double[] aim, double deg)
        {
            var r = deg * Math.PI / 180.0;
            var c = Math.Cos(r);
            var s = Math.Sin(r);
            return new[] { aim[0] * c + aim[2] * s, aim[1], -aim[0] * s + aim[2] * c };
        }

        private static double Azimuth(double[] v) => AngleProjection.AzimuthDeg(v[0], v[1], v[2]);

        /// <summary>The aim tilted to an elevation, as three doubles.</summary>
        private static double[] Tilted(double x, double y, double z, double deg)
        {
            AngleProjection.WithElevation(x, y, z, deg, out double ox, out double oy, out double oz);
            return new[] { ox, oy, oz };
        }

        private static double Len(double x, double y, double z) => Math.Sqrt(x * x + y * y + z * z);

        /// <summary>Within a degree's thousandth: enough to say the trigonometry is the
        /// game's convention, not enough to pass a wrong angle.</summary>
        private static bool Near(double a, double b, double tol = 1e-3) =>
            !double.IsNaN(a) && !double.IsNaN(b) && Math.Abs(a - b) <= tol;

        // ---- the simulated flight (option C) ------------------------------------------------
        //
        // The one option that changes how a disc flies, so the three things it is made of are
        // checked here rather than in a game run: the body the mod sends to POST /v2/flights,
        // the path it gets back, and the frame the path is laid into. None of them need the
        // game, the network or a play token, and all three are places a sign or a unit can be
        // wrong quietly - a mirrored spin, a nose angle turned over twice, a drop outside the
        // simulator's range, a path interpolated across a repeated timestamp.

        /// <summary>A throw with everything a flight request takes: the measured release state,
        /// the four flight numbers, a wobble, a signed spin and a launch angle.</summary>
        private const string MeasuredThrow =
            "{\"id\":\"1795136250\",\"throwTime\":1763000000000,\"speedMph\":58.3,\"spinRpm\":-1120.5," +
            "\"hyzerAngle\":10,\"noseAngle\":4,\"launchAngle\":7,\"wobble\":2.2,\"upsideDown\":false," +
            "\"primaryType\":\"RHBH\",\"flightNumbers\":{\"speed\":9,\"glide\":5,\"turn\":-1,\"weight\":175}," +
            "\"releaseState\":{\"releaseHyzerAngle\":10.5,\"releaseNoseAngle\":4.4,\"gamma\":-0.809," +
            "\"wx\":-4.2,\"wy\":13.705}}";

        private static void TheFlightRequestBody()
        {
            var t = ThrowRecord.FromJson(MeasuredThrow);
            var body = FlightRequest.Build(t, 12.0, out var why);
            Check("a measured throw asks the simulator for a flight", body != null);
            CheckLine("and there is no reason it could not", why ?? "", "");

            var j = MiniJson.ParseObject(body);
            Check("the body is a JSON object the API can read", j != null);
            Check("the speed goes as the API reported it", HasNumber(j, "speedMph", 58.3));
            Check("the spin keeps the sign the API sent it, with none of the game's switches on it",
                  HasNumber(j, "spinRpm", -1120.5));
            Check("the launch angle goes under the API's own name", HasNumber(j, "launchAngle", 7));

            var rs = MiniJson.Child(j, "releaseState");
            Check("the measured release state is sent, all five of its parts",
                  rs != null && HasNumber(rs, "releaseHyzerAngle", 10.5) && HasNumber(rs, "releaseNoseAngle", 4.4) &&
                  HasNumber(rs, "gamma", -0.809) && HasNumber(rs, "wx", -4.2) && HasNumber(rs, "wy", 13.705));
            Check("and the top-level angles are left out beside it, because the API ignores them there",
                  !j.ContainsKey("hyzerAngle") && !j.ContainsKey("noseAngle") && !j.ContainsKey("wobble"));

            var fn = MiniJson.Child(j, "flightNumbers");
            Check("the disc the simulator flies is the throw's own four numbers",
                  fn != null && HasNumber(fn, "speed", 9) && HasNumber(fn, "glide", 5) &&
                  HasNumber(fn, "turn", -1) && HasNumber(fn, "weight", 175));
            Check("the plane to fly to is inside the simulator's range", HasNumber(j, "maxVerticalDrop", 12));
            Check("a throw that is not upside down says nothing about it", !j.ContainsKey("upsideDown"));

            // The simulator's range, because the plane is asked for from the hole's own drop and
            // a hole can hand it a number the API would refuse.
            Check("a plane shallower than the simulator allows is raised to its floor",
                  Near(FlightRequest.ClampDrop(0.1), 0.5));
            Check("a deeper one than it allows is cut to its ceiling", Near(FlightRequest.ClampDrop(5000), 1000));
            Check("a number the hole did not give is asked for as a plain 1.5 m", Near(FlightRequest.ClampDrop(double.NaN), 1.5));

            // The cases that must not send a request at all, each said in the words a person
            // reads in the log when the disc flew on the game's physics instead.
            var putt = ThrowRecord.FromJson("{\"id\":\"7\",\"throwTime\":1,\"speedMph\":7.4,\"spinRpm\":-300," +
                                            "\"flightNumbers\":{\"speed\":2,\"glide\":3,\"turn\":0,\"weight\":170}}");
            Check("a below-10 mph attempt asks for no flight", FlightRequest.Build(putt, 12, out var whyPutt) == null);
            Check("and the log says the endpoint's own reason", (whyPutt ?? "").Contains("10 mph"));

            var noNumbers = ThrowRecord.FromJson("{\"id\":\"8\",\"throwTime\":1,\"speedMph\":55,\"spinRpm\":-1000," +
                                                 "\"launchAngle\":8,\"releaseState\":{\"releaseHyzerAngle\":10,\"releaseNoseAngle\":3,\"gamma\":-0.8,\"wx\":-4,\"wy\":13}}");
            Check("a throw with no flightNumbers asks for no flight", FlightRequest.Build(noNumbers, 12, out var whyNumbers) == null);
            Check("and names them, since they are the disc the simulator would have flown",
                  (whyNumbers ?? "").Contains("flightNumbers"));

            var noSpin = ThrowRecord.FromJson("{\"id\":\"9\",\"throwTime\":1,\"speedMph\":55,\"launchAngle\":8," +
                                              "\"flightNumbers\":{\"speed\":9,\"glide\":5,\"turn\":-1,\"weight\":175}}");
            Check("a throw that reports no spin asks for no flight", FlightRequest.Build(noSpin, 12, out var w3) == null);
            Check("and names the field it is missing", (w3 ?? "").Contains("spinRpm"));

            // Without a measured release state the API takes the display metrics instead, and
            // the wobble is the throw's own or a plain zero - never a value invented from the
            // game's sign switches, which are for the game's fields and not for this model.
            var display = ThrowRecord.FromJson("{\"id\":\"10\",\"throwTime\":1,\"speedMph\":55,\"spinRpm\":-1000," +
                                               "\"hyzerAngle\":12,\"noseAngle\":3,\"launchAngle\":8," +
                                               "\"flightNumbers\":{\"speed\":9,\"glide\":5,\"turn\":-1,\"weight\":175}}");
            var displayBody = FlightRequest.Build(display, 12, out _);
            var dj = MiniJson.ParseObject(displayBody);
            Check("a throw with no measured release state sends its top-level angles instead",
                  dj != null && HasNumber(dj, "hyzerAngle", 12) && HasNumber(dj, "noseAngle", 3) && HasNumber(dj, "wobble", 0));
            Check("and no releaseState beside them", dj != null && MiniJson.Child(dj, "releaseState") == null);

            var flipped = ThrowRecord.FromJson("{\"id\":\"11\",\"throwTime\":1,\"speedMph\":55,\"spinRpm\":972.1," +
                                               "\"hyzerAngle\":13.8,\"noseAngle\":6.6,\"launchAngle\":9.2,\"wobble\":3.01,\"upsideDown\":true," +
                                               "\"flightNumbers\":{\"speed\":12.5,\"glide\":6,\"turn\":-1.5,\"weight\":175}}");
            var fj = MiniJson.ParseObject(FlightRequest.Build(flipped, 12, out _));
            Check("a positive spin, as this account's own record reports it, is sent positive",
                  HasNumber(fj, "spinRpm", 972.1));
            Check("a nose-up angle is sent as the API reported it, not as the game's euler",
                  HasNumber(fj, "noseAngle", 6.6));
            Check("and an upside-down throw says so", MiniJson.Flag(fj, "upsideDown") == true);
        }

        private static void TheFlightPathReadsBack()
        {
            var json = "{\"t\":[0,0.5,1.0]," +
                       "\"p\":[[0,0,0],[10,0,-1],[20,2,-3]]," +
                       "\"v\":[[20,0,0],[20,1,-4],[18,2,-6]]," +
                       "\"qw\":[1,0.9957,0.9877],\"qx\":[0,0.01,0.02],\"qy\":[0,0,0],\"qz\":[0,0.0923,0.1564]}";
            var path = FlightPath.Parse(json, out var why);
            Check("the documented arrays read back as a path", path != null);
            CheckLine("with no reason given", why ?? "", "");
            Check("three samples over one second", path != null && path.Count == 3 && Near(path.EndSec, 1.0, 1e-9));
            Check("the path's lowest point is its own, for the log line",
                  path != null && Near(path.LowestZ, -3, 1e-9));
            Check("and its carry is measured along the throw's line, not through the air",
                  path != null && Near(path.CarryM, 20, 1e-9));

            // The timestamps are not a uniform step, so playback reads them rather than
            // assuming one: a quarter of the way to the second sample is a quarter of the way
            // between the first two positions.
            path.SampleAt(0.25, out var x, out var y, out var z, out var vx, out var vy, out var vz,
                          out var qw, out var qx, out var qy, out var qz);
            Check("a quarter of the way through is a quarter of the way along",
                  Near(x, 5) && Near(y, 0) && Near(z, -0.5));
            Check("with the velocity between the samples too", Near(vx, 20) && Near(vy, 0.5) && Near(vz, -2));
            Check("and the attitude between the samples is unit length and between them",
                  Near(qw * qw + qx * qx + qy * qy + qz * qz, 1, 1e-6) && qx > 0 && qz > 0 &&
                  Near(qz / qx, 0.0923 / 0.01, 1e-3));

            path.SampleAt(9.0, out var lx, out var ly, out var lz, out _, out _, out _, out _, out _, out _, out _);
            Check("a clock past the end sits on the last sample rather than running on",
                  Near(lx, 20) && Near(ly, 2) && Near(lz, -3));
            path.SampleAt(-2.0, out var fx, out var fy, out var fz, out _, out _, out _, out _, out _, out _, out _);
            Check("and a clock before the start sits on the first", Near(fx, 0) && Near(fz, 0));

            // The mph the game's Throw record wants. Its own UpdateThrowData converts m/s by
            // this factor, so a disc on a simulated path reports a speed the panel can show.
            Check("the speed is said in the mph the game records", Near(path.SpeedMphAt(0.0), 20 * 2.23694, 1e-3));

            // A streamed body repeats the sample on the boundary of every chunk, and the whole
            // response can repeat its last one. Two samples at one time make the interpolation
            // stutter, so the repeat is dropped.
            var doubled = FlightPath.Parse("{\"t\":[0,0.5,0.5,1],\"p\":[[0,0,0],[10,0,-1],[10,0,-1],[20,2,-3]]}", out _);
            Check("a repeated timestamp is dropped rather than played twice", doubled != null && doubled.Count == 3);

            var nested = FlightPath.Parse("{\"flight\":{\"t\":[0,1],\"p\":[[0,0,0],[10,0,0]]}}", out _);
            Check("a path one level down in the response is found", nested != null && nested.Count == 2);

            var objects = FlightPath.Parse("{\"t\":[0,1],\"p\":[{\"x\":0,\"y\":0,\"z\":0},{\"x\":10,\"y\":0,\"z\":0}]," +
                                           "\"q\":[{\"w\":1,\"x\":0,\"y\":0,\"z\":0},{\"w\":0.9239,\"x\":0,\"y\":0,\"z\":0.3827}]}", out _);
            Check("positions and quaternions given as objects read back too", objects != null && objects.Qw != null);
            Check("and the quaternion is normalized rather than taken as sent",
                  objects != null && Near(objects.Qw[1] * objects.Qw[1] + objects.Qz[1] * objects.Qz[1], 1, 1e-6));

            var longNumbers = FlightPath.Parse("{\"t\":[0,1],\"p\":[[0,0,0],[10,0,0]],\"qw\":[2,2],\"qx\":[0,0],\"qy\":[0,0],\"qz\":[0,0]}", out _);
            Check("a quaternion that is not unit length is normalized before it is used",
                  longNumbers != null && Near(longNumbers.Qw[0], 1, 1e-9));

            var opposite = FlightPath.Parse("{\"t\":[0,1],\"p\":[[0,0,0],[0,0,0]],\"qw\":[1,-1],\"qx\":[0,0],\"qy\":[0,0],\"qz\":[0,0]}", out _);
            opposite.SampleAt(0.5, out _, out _, out _, out _, out _, out _, out var mw, out var mx, out var my, out var mz);
            Check("a quaternion and its negative are the same turn, so half way between them is still no turn",
                  Near(mw, 1, 1e-6) && Near(mx, 0) && Near(my, 0) && Near(mz, 0));

            var noQuats = FlightPath.Parse("{\"t\":[0,1],\"p\":[[0,0,0],[10,0,0]]}", out _);
            Check("a path with no quaternions says so rather than inventing an attitude",
                  noQuats != null && noQuats.Qw == null);
            noQuats.SampleAt(0.5, out _, out _, out _, out _, out _, out _, out var iw, out var ix, out var iy, out var iz);
            Check("and the attitude it hands over is the one that changes nothing",
                  Near(iw, 1) && Near(ix, 0) && Near(iy, 0) && Near(iz, 0));

            // The shapes that are not a path, each with the reason the log will print.
            Check("a response with no sample times is not a path",
                  FlightPath.Parse("{\"p\":[[0,0,0]]}", out var whyT) == null && (whyT ?? "").Contains("t"));
            Check("a response with no positions is not a path",
                  FlightPath.Parse("{\"t\":[0,1]}", out var whyP) == null && (whyP ?? "").Contains("p"));
            Check("one sample is not a path either", FlightPath.Parse("{\"t\":[0],\"p\":[[0,0,0]]}", out _) == null);
            Check("text that is not JSON is not a path", FlightPath.Parse("<html>nope</html>", out var whyBad) == null);
            Check("and the reason is the words a person reads", (whyBad ?? "").Contains("JSON"));
            // The shape tools\techdisc-stub.py answers with, so the stand-in and the reader of
            // it cannot drift apart: times that are not a uniform step, quaternion parts given
            // to 6 decimals so they are not exactly unit length, and a sign flip where the spin
            // crosses half a turn. Playback takes all three.
            var stub = "{\"t\":[0,0.05,0.112]," +
                       "\"p\":[[0,0,0],[1.207,0,0.188],[2.694,0,0.383]]," +
                       "\"v\":[[24.214,0,4.27],[24.134,0,3.765],[24.035,0,3.142]]," +
                       "\"qw\":[0.993916,-0.85877,0.903984],\"qx\":[0.104465,-0.074409,0.083972]," +
                       "\"qy\":[0.034708,-0.083031,0.075984],\"qz\":[0.003648,-0.500083,0.412296]}";
            var sp = FlightPath.Parse(stub, out var whyStub);
            Check("the stand-in's own shape reads back as a path", sp != null);
            CheckLine("with no reason given", whyStub ?? "", "");
            Check("and the speed it carries is the whole velocity, said in mph as the game records it",
                  sp != null && Near(sp.SpeedMphAt(0.0), Math.Sqrt(24.214 * 24.214 + 4.27 * 4.27) * 2.23694, 1e-3));
            sp.SampleAt(0.025, out _, out _, out _, out _, out _, out _, out var sw, out var sx, out var sy, out var sz);
            Check("half way between a quaternion and its negative is still an attitude between them",
                  Near(sw * sw + sx * sx + sy * sy + sz * sz, 1, 1e-6) && sz > 0.2 && sz < 0.32);
        }

        private static void TheFlightFrameAndTheSpin()
        {
            // The simulation flies along its own north; the mod points that north at the aim the
            // player is holding. Unity's world has its +Z along that aim, its +Y up, and - this
            // is the part that mirrors a throw if it is got wrong - its +X to the thrower's
            // RIGHT, so the simulation's west is the thrower's left and lands on -X.
            var north = new FlightAxes(0, 0, 1);
            Check("the frame is three unit axes at right angles to each other",
                  Near(north.Ax * north.Ax + north.Ay * north.Ay + north.Az * north.Az, 1, 1e-9) &&
                  Near(north.Bx * north.Bx + north.By * north.By + north.Bz * north.Bz, 1, 1e-9) &&
                  Near(north.Cx * north.Cx + north.Cy * north.Cy + north.Cz * north.Cz, 1, 1e-9) &&
                  Near(north.Ax * north.Bx + north.Ay * north.By + north.Az * north.Bz, 0, 1e-9) &&
                  Near(north.Ax * north.Cx + north.Ay * north.Cy + north.Az * north.Cz, 0, 1e-9) &&
                  Near(north.Bx * north.Cx + north.By * north.Cy + north.Bz * north.Cz, 0, 1e-9));
            north.Map(10, 0, 0, out var ax, out var ay, out var az);
            Check("the simulation's north runs along the aim the player is holding",
                  Near(ax, 0) && Near(ay, 0) && Near(az, 10));
            north.Map(0, 5, 0, out var bx, out var by, out var bz);
            Check("the simulation's west is the thrower's left, which is Unity's -X",
                  Near(bx, -5) && Near(by, 0) && Near(bz, 0));
            north.Map(0, 0, 3, out var cx, out var cy, out var cz);
            Check("and its up is Unity's up", Near(cx, 0) && Near(cy, 3) && Near(cz, 0));

            var east = new FlightAxes(1, 0, 0);
            east.Map(0, 5, 0, out var ex, out var ey, out var ez);
            Check("turned to face east, the same west component is the thrower's left again",
                  Near(ex, 0) && Near(ey, 0) && Near(ez, 5));

            // An aim held up at the crosshairs is not a tilted frame: the simulation's launch
            // angle is inside the path, so the frame's north stays horizontal and its up stays
            // the world's up.
            var tilted = new FlightAxes(0, 0.5, 0.866);
            tilted.Map(0, 0, 4, out var tx, out var ty, out var tz);
            Check("a tilted aim still leaves the path's up the world's up",
                  Near(tx, 0) && Near(ty, 4) && Near(tz, 0));
            tilted.Map(10, 0, 0, out var ux, out var uy, out var uz);
            Check("and its north the horizontal aim, not the tilted vector",
                  Near(ux, 0) && Near(uy, 0) && Near(uz, 10, 1e-6));

            // An aim the game could not read is not a frame built on nothing.
            var none = new FlightAxes(0, 1, 0);
            none.Map(10, 0, 0, out var nx, out var ny, out var nz);
            Check("an aim with no horizontal part still gives a frame", Near(nx, 0) && Near(ny, 0) && Near(nz, 10));

            // The map mirrors rather than turns - the simulation's frame is right-handed and Unity's
            // left-handed - which is the fact every attitude reading has to agree with. It is why the
            // lean is carried across as the two directions a change starts and ends at rather than as
            // an axis and an angle: an angle negates on the way across a mirror and a direction does
            // not, and a negation nobody needed is as wrong as one nobody applied.
            north.Map(1, 0, 0, out var mx1, out var my1, out var mz1);
            north.Map(0, 1, 0, out var mx2, out var my2, out var mz2);
            north.Map(0, 0, 1, out var mx3, out var my3, out var mz3);
            var mirrored = new D3(mx1, my1, mz1).Dot(new D3(mx2, my2, mz2).Cross(new D3(mx3, my3, mz3)));
            Check("the frame map mirrors, so a turn's angle would need negating across it",
                  Near(mirrored, -1, 1e-6));

            // What the flight actually does instead, checked where it matters: a lean about the
            // simulation's north is a lean about the aim, and the turn measured between the two
            // mapped directions puts the mapped release normal exactly on the mapped normal of the
            // next attitude - the law `SimulatedFlight.Step` flies, needing no sign of its own.
            var lean = 12.0;
            var nSim = TurnOf(new D3(0, 0, 1), new D3(1, 0, 0), lean);
            north.Map(0, 0, 1, out var r0x, out var r0y, out var r0z);
            north.Map(nSim.X, nSim.Y, nSim.Z, out var r1x, out var r1y, out var r1z);
            var release = new D3(r0x, r0y, r0z);
            var leaned = new D3(r1x, r1y, r1z);
            var aim = new D3(mx1, my1, mz1);
            Check("a lean about the throw's line turns about the aim",
                  DiscAttitude.NormalTurn(release, leaned, out var leanAxis, out var leanDeg) &&
                  Near(leanDeg, lean, 1e-9) &&
                  Near(Math.Abs(leanAxis.Dot(aim)), 1, 1e-9));
            Check("and turning the mapped release normal by that turn is the mapped normal itself",
                  DiscAttitude.AngleDeg(DiscAttitude.RotateAbout(release, leanAxis, leanDeg),
                                        leaned) < 1e-9);

            var spin = -30.0 * Math.PI / 180.0;
            Check("no change of attitude is no turn at all",
                  !FlightRotation.Delta(1, 0, 0, 0, 1, 0, 0, 0, out _, out _, out _, out _));
            Check("and a turn the same size the other way round is the same axis flipped",
                  FlightRotation.Delta(Math.Cos(spin / 2), 0, 0, Math.Sin(spin / 2), 1, 0, 0, 0,
                                       out var dx, out var dy, out var dz, out var ddeg) &&
                  Near(dx, 0) && Near(dy, 0) && Near(Math.Abs(dz), 1, 1e-6) && Near(ddeg, 30, 1e-6));

            // A disc spinning fast can be past half a turn between two samples, and a
            // quaternion carries a rotation rather than a count of turns: 200 degrees about
            // this axis is the same pose as -160 about it, and the short one is what a frame's
            // spin means. Without this the RPM the game reads for its audio would be the
            // complement of the turn.
            var over = 200.0 * Math.PI / 180.0;
            Check("a turn past half a circle is said the short way round",
                  FlightRotation.Delta(Math.Cos(over / 2), 0, 0, Math.Sin(over / 2), 1, 0, 0, 0,
                                       out var ox2, out var oy2, out var oz2, out var odeg) &&
                  Near(Math.Abs(ox2), 0) && Near(Math.Abs(oy2), 0) && Near(Math.Abs(oz2), 1, 1e-6) &&
                  Near(odeg, -160, 1e-6));
        }

        // ---- which engine flies the disc (FlightRule.cs) ---------------------------------
        //
        // The rule is the mod's whole answer to "did this disc fly the game's physics or the
        // Tech Disc's", and it is decided from how the disc was thrown: a Tech Disc throw flies
        // what the two switches select, a throw made with the game's own controls and every putt
        // fly the game's engine unmodified, a measurement run flies the engine it is measuring,
        // the override box flies the selected engine however it was thrown, and a contact hands
        // the disc back. All of that is doubles and bools, so it is checked here rather than by
        // throwing a disc and reading a log.

        // ---- which engine flies the disc (FlightRule.cs) ---------------------------------
        //
        // The rule is the mod's whole answer to "did this disc fly the game's physics or the
        // Tech Disc's", and it is decided from how the disc was thrown: a Tech Disc throw flies
        // what the selection is set to, a throw made with the game's own controls and every putt
        // fly the game's engine unmodified, a measurement run flies the engine it is measuring,
        // the override box flies the selected engine however it was thrown, and a contact hands
        // the disc back. The selection itself is five radio options and one wind box. All of that
        // is doubles and bools, so it is checked here rather than by throwing a disc and reading
        // a log.

        private static void TheEngineFollowsHowTheDiscWasThrown()
        {
            Check("the base game engine option names the game's engine and nothing else",
                  FlightRule.Selected(FlightEngineOption.BaseGameEngine) == FlightEngineKind.GameUnmodified);
            Check("the simple tune selects the game's engine with the speed moved on it",
                  FlightRule.Selected(FlightEngineOption.SimpleTunedBaseGame) == FlightEngineKind.SimpleTunedGameEngine);
            Check("the tuned option selects the game's engine with the fitting on it",
                  FlightRule.Selected(FlightEngineOption.TunedBaseGameEngine) == FlightEngineKind.TunedGameEngine);
            Check("both Tech disc options select a server-computed path",
                  FlightRule.Selected(FlightEngineOption.TechDiscNoWind) == FlightEngineKind.SimulatedPath &&
                  FlightRule.Selected(FlightEngineOption.TechDiscWithWind) == FlightEngineKind.SimulatedPath);

            var tech = FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, false, null, false);
            Check("a disc thrown with a Tech Disc throw flies the engine the selection is set to",
                  tech.Engine == FlightEngineKind.SimulatedPath);
            Check("and the sentence says it was a Tech Disc throw", tech.Why.Contains("Tech Disc throw"));

            var swing = FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null, false);
            Check("a disc thrown with the in-game controls flies the game's engine unmodified, whatever is selected",
                  swing.Engine == FlightEngineKind.GameUnmodified);
            Check("and it is said as the in-game controls rather than as a missing path",
                  swing.Why.Contains("in-game controls"));
            var swingTuned = FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false, null, false);
            Check("the same swing does not take the tuning either",
                  swingTuned.Engine == FlightEngineKind.GameUnmodified);
            var swingSimple = FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, false, false, null, false);
            Check("nor the speed gain: a swing of the person's own keeps the speed the game gave it",
                  swingSimple.Engine == FlightEngineKind.GameUnmodified);

            var putt = FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, true, null, false);
            Check("a putt flies the game's engine unmodified even with the tuning selected",
                  putt.Engine == FlightEngineKind.GameUnmodified);
            Check("and its sentence names the putt", putt.Why.Contains("putt"));
            var techPutt = FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, true, null, false);
            Check("a putt thrown while a Tech Disc throw is armed is still the game's own throw",
                  techPutt.Engine == FlightEngineKind.GameUnmodified);
            var simplePutt = FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, true, true, null, false);
            Check("and a putt is not given the gain either",
                  simplePutt.Engine == FlightEngineKind.GameUnmodified);
        }

        /// <summary>
        /// TechDisc.PuttingUsesSelectedEngine on the engine rule: the narrower ask. Off - the
        /// default, and normal play - is the rule above, unchanged. On, a Tech Disc throw thrown while
        /// the game is putting is thrown as the throw it was reported, because that option asks for
        /// the throw rather than for a putt the game invented. A swing of the game's own controls is
        /// not made a Tech Disc throw by a switch, so it stays the game's either way, and an armed
        /// measurement run still flies every throw of it.
        /// </summary>
        private static void ThePuttingOptionThrowsTheTechDiscThrow()
        {
            Check("the option is off unless the rule is told it is on, and its key is the panel's key",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, true, null, false).Engine
                      == FlightEngineKind.GameUnmodified &&
                  FlightRule.PuttingKey == "TechDisc.PuttingUsesSelectedEngine");

            var on = FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, true, null, false, true);
            Check("on, a Tech Disc throw made in the game's putting mode flies the selected engine",
                  on.Engine == FlightEngineKind.SimulatedPath);
            Check("and the sentence says which key is why", on.Why.Contains(FlightRule.PuttingKey) &&
                  on.Why.Contains("putting mode"));
            Check("the tuning and the gain are put on it the same way they are on any Tech Disc throw",
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, true, true, null, false, true).Engine
                      == FlightEngineKind.TunedGameEngine &&
                  FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, true, true, null, false, true).Engine
                      == FlightEngineKind.SimpleTunedGameEngine);
            Check("while a putt swung with the game's own controls is still the game's own throw",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null, false, true).Engine
                      == FlightEngineKind.GameUnmodified);
            Check("and a game engine option moves nothing even with the option on",
                  FlightRule.Decide(FlightEngineOption.BaseGameEngine, false, true, true, null, false, true).Engine
                      == FlightEngineKind.GameUnmodified);
            Check("an armed measurement run flies the selected engine on a putt with the option off, as before",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, true, "Debug.TestFlightEngine", false, false).Engine
                      == FlightEngineKind.SimulatedPath);
            Check("and the override box says every disc either way, putting included",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null, true, false).Engine
                      == FlightEngineKind.SimulatedPath);
        }

        /// <summary>
        /// The repeat key's half of the engine rule. A throw that `Controls.ReplayKey` repeats is a
        /// throw whose numbers already exist - they are the numbers a disc left with - which is what
        /// makes the engine selected now the engine to fly them on, however the throw it repeats was
        /// thrown. The rule's "a swing of the in-game controls is the game's own" half is about a swing
        /// whose numbers nobody knows; a repeat is not that. A putt keeps the game's putting mode,
        /// because nothing here was measured against a putt swing, unless the putting box is on.
        /// </summary>
        private static void ARepeatedThrowFliesTheEngineSelectedNow()
        {
            var tuned = FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false,
                                          null, false, false, true);
            Check("a throw repeated after moving the selection flies the engine selected now",
                  tuned.Engine == FlightEngineKind.TunedGameEngine && tuned.Why.Contains(FlightRule.ReplayKeyKey));
            Check("and the throw's line says a repeat is why, so a log reads the engine change",
                  tuned.Why.Contains("repeats a recorded throw"));
            Check("a game-controls throw repeated onto a Tech Disc path asks for that path",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null, false, false, true)
                      .Engine == FlightEngineKind.SimulatedPath);
            Check("and onto the speed-gain option it flies that gain, and onto the tuned option the tuning",
                  FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, false, false, null, false, false, true)
                      .Engine == FlightEngineKind.SimpleTunedGameEngine &&
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, true, false, null, false, false, true)
                      .Engine == FlightEngineKind.TunedGameEngine);

            var plain = FlightRule.Decide(FlightEngineOption.BaseGameEngine, false, false, false,
                                          null, false, false, true);
            Check("the option that moves nothing still moves nothing, repeat or no repeat",
                  plain.Engine == FlightEngineKind.GameUnmodified && plain.Why.Contains("moves nothing"));
            Check("a throw that is not a repeat is still the game's own swing, so the flag is the whole difference",
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false, null, false, false, false)
                      .Engine == FlightEngineKind.GameUnmodified);

            var putt = FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, true,
                                         null, false, false, true);
            Check("a repeated putt is still the game's own putt, and the reason says the repeat does not change that",
                  putt.Engine == FlightEngineKind.GameUnmodified && putt.Why.Contains(FlightRule.ReplayKeyKey) &&
                  putt.Why.Contains(FlightRule.PuttingKey));
            Check("and the putting box reaches a repeated throw, because its numbers are a throw's own numbers",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null, false, true, true)
                      .Engine == FlightEngineKind.SimulatedPath &&
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null, false, true, true)
                      .Why.Contains("repeated throw"));
            Check("a game-controls putt with the box on is still the game's, which is the rule the box never touched",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null, false, true, false)
                      .Engine == FlightEngineKind.GameUnmodified);

            Check("a measurement run and the override box answer before the repeat does, and say their own reason",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, "Debug.RecordFlight",
                                    false, false, true).Why.Contains("Debug.RecordFlight") &&
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null, true, false, true)
                      .Why.Contains("AlwaysUseSelectedEngine"));
            Check("and the wind is the option's business and the box's, not the repeat's",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, false, false, null, false, false, true)
                      .Why.Contains("with the game's own wind terms put on it") &&
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, true, false, false, null, false, false, true)
                      .Why.Contains(FlightRule.ForceWindOffKey));
        }

        /// <summary>
        /// The two key entries beside each other: `Controls.EngineKey` moves a setting and
        /// `Controls.ReplayKey` swings a disc, so only the second refuses the keys the shipped game
        /// binds, and neither may hold the key the other holds. This is the part of the key that can
        /// be checked without the game: the names, the refusals and what they say.
        /// </summary>
        private static void TheKeyThatRepeatsAThrow()
        {
            Check("the repeat key has its own default, and it is a key neither this build nor the game binds",
                  FlightRule.DefaultReplayKey == "G" && !FlightRule.IsReservedKey(FlightRule.DefaultReplayKey) &&
                  FlightRule.GameKeyUse(FlightRule.DefaultReplayKey) == null &&
                  FlightRule.GameKeyUse(FlightRule.DefaultEngineKey) == null);
            Check("the debug switch is one key, in the section the keys it switches are in",
                  FlightRule.DebugControlsKey == "Debug.EnableDebugControls");

            foreach (var k in new[] { "space", "shift", "e", "f", "tab", "pageUp", "Home", "end",
                                      "enter", "w", "a", "d", "c", "r" })
                Check("'" + k + "' the game binds is refused for the repeat key and read for the cycle key",
                      FlightRule.GameKeyUse(k) != null &&
                      FlightRule.TryKeyEntryName(k, FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey,
                                                 FlightRule.DefaultEngineKey, true, out _, out var whyR) == false &&
                      whyR.Contains(FlightRule.ReplayKeyKey) &&
                      whyR.Contains(FlightRule.GameKeyUse(k)) &&
                      FlightRule.TryKeyEntryName(k, FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey,
                                                 FlightRule.DefaultReplayKey, false, out var norm, out _) &&
                      norm == FlightRule.NormalizeKey(k));

            Check("a press refused for swinging a disc names what that key already does, not just that it is taken",
                  FlightRule.TryKeyEntryName("Space", FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey, "P",
                                             true, out _, out var sp) == false &&
                  sp.Contains("throw twice"));
            Check("a key this build already uses is refused for both entries and says who has it",
                  FlightRule.TryKeyEntryName("F9", FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey, "G",
                                             true, out _, out var f9) == false && f9.Contains("F9") &&
                  FlightRule.TryKeyEntryName("z", FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey, "G",
                                             false, out _, out var zz) == false && zz.Contains("Z steps"));
            Check("the two entries cannot both hold one key, in either direction, and are told the other entry",
                  FlightRule.TryKeyEntryName("G", FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey, "G",
                                             false, out _, out var a1) == false && a1.Contains(FlightRule.ReplayKeyKey) &&
                  FlightRule.TryKeyEntryName("P", FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey, "P",
                                             true, out _, out var a2) == false && a2.Contains(FlightRule.EngineKeyKey));
            Check("and either entry may take the other's default once the other names nothing",
                  FlightRule.TryKeyEntryName("G", FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey, "",
                                             false, out var g1, out _) && g1 == "g" &&
                  FlightRule.TryKeyEntryName("p", FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey, "",
                                             true, out var p1, out _) && p1 == "p");
            Check("an empty name is no key, and the refusal names the entry a name should be put in",
                  FlightRule.TryKeyEntryName("", FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey, "P",
                                             true, out _, out var e1) == false &&
                  e1.Contains(FlightRule.ReplayKeyKey) &&
                  FlightRule.TryKeyEntryName("   ", FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey, "G",
                                             false, out _, out var e2) == false &&
                  e2.Contains(FlightRule.EngineKeyKey));
            Check("a number is still not a key name for either entry",
                  FlightRule.TryKeyEntryName("1", FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey, "P",
                                             true, out _, out var n1) == false && n1.Contains("Digit1") &&
                  FlightRule.TryKeyEntryName("49", FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey, "G",
                                             false, out _, out var n2) == false && n2.Contains("Numpad0"));
            Check("and a name spelled with spaces or hyphens is the same name to both entries",
                  FlightRule.SameKeyAsSibling("Left-Arrow", "leftarrow") &&
                  FlightRule.SameKeyAsSibling("left arrow", "LEFTARROW"));

            // The box's note with the new key on it: both names at the defaults, the repeat half gone
            // when nothing carries it, and nothing ever wider than the box.
            var both = TechDiscThrowState.KeyHintLine(FlightRule.DefaultEngineKey, FlightRule.DefaultReplayKey);
            Check("the note names the repeat key beside the engine key and the keys of the other controls",
                  both.Contains("arrows aim") && both.Contains("z/x") &&
                  both.Contains(FlightRule.DefaultEngineKey + " engine") &&
                  both.Contains(FlightRule.DefaultReplayKey + " repeat"));
            Check("and stays inside the width the note was read at on the box",
                  both.Length <= TechDiscThrowState.WarnMaxChars);
            Check("a repeat key named by nothing is no key, so the note says no key",
                  !TechDiscThrowState.KeyHintLine("P", null).Contains("repeat") &&
                  !TechDiscThrowState.KeyHintLine("P", "").Contains("repeat") &&
                  !TechDiscThrowState.KeyHintLine("P", "   ").Contains("repeat"));
            Check("and the engine half is still there when only the repeat half is gone",
                  TechDiscThrowState.KeyHintLine("P", null).Contains("P engine") &&
                  TechDiscThrowState.KeyHintLine(null, "G").Contains("G repeat") &&
                  !TechDiscThrowState.KeyHintLine(null, "G").Contains("engine"));
            foreach (var pair in new[] { "PageDown|Numpad0", "NotAKeyButHandWrittenSoLong|LeftShift",
                                         "Tab|Escape" })
            {
                var parts = pair.Split('|');
                var line = TechDiscThrowState.KeyHintLine(parts[0], parts[1]);
                Check("two names as long as " + parts[0] + " and " + parts[1] + " cost the note a word, not the note",
                      line.Length <= TechDiscThrowState.WarnMaxChars && line.Contains("arrows aim"));
            }
            Check("a name long enough for both is clipped rather than pushed past the box",
                  TechDiscThrowState.KeyHintLine("NotAKeyAtAllButHandWrittenSoLong", "NeitherIsAKeyEither")
                      .Length <= TechDiscThrowState.WarnMaxChars);
        }

        /// <summary>
        /// What the repeat key carries. A throw is recorded in the game's own conventions at the
        /// release and restated into the Tech Disc's at the press, with the three sign switches as
        /// they are then, so the same mapping writes the numbers back - the forehand and left-hand
        /// negation included, which is why the angle is kept as the angle on the disc. The release
        /// angle is the one number that cannot be carried absolutely: the next lie aims elsewhere.
        /// </summary>
        private static void TheRepeatCarriesWhatTheDiscLeftWith()
        {
            ThrowReplay.Clear();
            var nothing = ThrowReplay.HasThrow(out var none);
            var refused = ThrowReplay.TryArm(false, false, true, false, Writer, out _, out _, out _,
                                             out _, out var said0, out _);
            Check("nothing is on record until a throw has flown, and a press says that rather than throwing",
                  nothing == false && none.Contains("no throw has flown") && refused == false);
            Check("and the refusal says what to do, because a key that does nothing needs a reason",
                  said0.Contains("throw one first"));

            // A swing of the game's own controls, at Canon Park 1's numbers: 53.1 mph, 1079.3 rpm,
            // no hyzer on the disc, nose +2 in the game's nose-down-positive sign, released at +5.0
            // degrees above an aim of -0.2 - the hole's own tilt over the aim, and it is the pair a
            // repeat carries rather than the +5.0 on its own.
            var drive = ThrowReplay.NoteThrow("game controls", null, 53.1, 1079.3, 0.0, 2.0, 0.0, 5.0, -0.2,
                                              false, false, false, "Explorer", 0, 0, 1, 0, 1, 0);
            Check("a swing of the game's own controls is on record as the game's own throw",
                  drive != null && ThrowReplay.HasThrow(out _) && drive.Source == "game controls" &&
                  drive.ThrowId == null && drive.Disc == "Explorer");
            Check("the release angle is carried as an angle above the aim it was released along",
                  drive.HasAngleAboveAim && Math.Abs(drive.AngleAboveAimDeg - 5.2) < 1e-9);

            Written.Clear();
            var ok = ThrowReplay.TryArm(false, false, true, false, Writer, out var id, out var source,
                                        out var discLabel, out var written, out var said, out var record);
            Check("pressing the key restates the throw as a record and arms it through the mapping the panel prints",
                  ok && record != null && record.SpeedMph == 53.1 && record.SpinRpm == 1079.3);
            Check("the game's nose-down-positive angle becomes the Tech Disc's nose-up-positive one",
                  Math.Abs(record.NoseDeg.Value + 2.0) < 1e-9);
            Check("the spin is the magnitude the disc left with, in the sign the switch says",
                  Math.Abs(record.SpinRpm.Value - 1079.3) < 1e-6 &&
                  Math.Abs(Written["spinRpm"] - 1079.3) < 1e-4);
            Check("the throw's elevation is what a path is asked for, above the horizontal",
                  Math.Abs(record.LaunchDeg.Value - 5.0) < 1e-9);
            Check("and the angle ARMED on the disc is the angle above the aim, not that elevation",
                  Math.Abs(ThrowReplay.ArmedAngleDeg - 5.2f) < 1e-4f &&
                  Math.Abs(LaunchOverride.LaunchAngle - 5.2f) < 1e-4f &&
                  ThrowReplay.Repeating && ThrowReplay.RepeatIsAbsolute == false);
            Check("it is keyed as a repeat, so the flight matches a disc to its path by that id",
                  id == ThrowReplay.ReplayIdPrefix + drive.Seq + "-1" &&
                  source == ThrowReplay.RepeatSourcePrefix + "1 of game controls" &&
                  LaunchOverride.ThrowId == id && ThrowReplay.IsRepeatSource(source) &&
                  discLabel.Contains("Explorer"));
            Check("a throw thrown with the game's controls is not restated as a putt or as a Tech Disc throw",
                  record.PrimaryType == "RHBH" && TechDiscThrowState.IsPutt == false && record.IsLowSpeed == false);
            Check("the log line says which throw is being thrown again, with its numbers",
                  said.Contains("repeat 1 of game controls") && said.Contains("53.1 mph"));
            Check("and the numbers written onto the disc are the throw's own, with no wobble invented",
                  Math.Abs(Written["speedMph"] - 53.1f) < 1e-4f &&
                  Math.Abs(Written["launchAngle"] - 5.0f) < 1e-4f &&
                  !Written.ContainsKey("wobble"));

            // The throw being repeated stays the thing on record, so a second press repeats the same
            // throw and says "repeat 2 of ..." rather than repeating a copy.
            var after = ThrowReplay.NoteThrow(source, id, 53.1, 1079.3, 0.0, 2.0, 0.0, 5.0, -0.2,
                                              false, false, false, "Explorer", 0, 0, 1, 0, 1, 0);
            Check("a disc thrown with a repeat's numbers does not become the throw on record",
                  after == drive && drive.Repeats == 1 && ThrowReplay.Last == drive);
            Written.Clear();
            ThrowReplay.TryArm(false, false, true, false, Writer, out var id2, out var source2,
                               out _, out _, out var said2, out _);
            Check("a second press repeats the same throw and says which press it is",
                  id2 == ThrowReplay.ReplayIdPrefix + drive.Seq + "-2" &&
                  source2 == ThrowReplay.RepeatSourcePrefix + "2 of game controls" &&
                  said2.Contains("repeat 2 of"));

            // The arm the throw was made with is carried through the same negation the disc's own
            // flags turn over at the release, so a forehand throw repeats its disc angle rather than
            // its mirror.
            ThrowReplay.Clear();
            var fh = ThrowReplay.NoteThrow("techdisc throw 1795136250", "1795136250", 55, 1100, 6.0, 0.0, 0.0,
                                           9.0, 1.0, true, true, false, "Firebird", 0, 0, 1, 0, 1, 0);
            Written.Clear();
            ThrowReplay.TryArm(false, false, true, false, Writer, out _, out var fhSource, out _, out _, out _, out var fhRecord);
            Check("a forehand, left-hand throw is restated as that arm and hand, so the stance switch asks for it",
                  fhRecord.PrimaryType == "LHFH" && fhRecord.Forehand == true && fhRecord.Lefty == true);
            Check("its disc angle is turned back over, because the release turns it over again",
                  Math.Abs(fhRecord.HyzerDeg.Value + 6.0) < 1e-9 &&
                  Math.Abs(TechDiscThrowState.HyzerForDisc((float)fhRecord.HyzerDeg.Value, true, true) - 6.0f) < 1e-4f);
            Check("and the throw it repeats is named in the source, techdisc throw and all",
                  fhSource == ThrowReplay.RepeatSourcePrefix + "1 of techdisc throw 1795136250" &&
                  fh.DiscHyzerDeg == 6.0);
            Check("with the hyzer switch flipped, the angle the mapping writes is the mirror of that",
                  ThrowReplay.TryArm(true, false, true, false, Writer, out _, out _, out _, out _, out _, out var flipRecord) &&
                  Math.Abs(flipRecord.HyzerDeg.Value - 6.0) < 1e-9);

            Check("a putt repeats as a putt, which is what lets its numbers onto a putt swing and only one",
                  ThrowReplay.NoteThrow("game controls", null, 22, 400, 0, 0, 0, 4, 0, false, false, true,
                                        "Guru", 0, 0, 1, 0, 1, 0).Putt &&
                  ThrowReplay.PrimaryTypeOf(ThrowReplay.Last) == "putt");
            Written.Clear();
            ThrowReplay.TryArm(false, false, true, false, Writer, out _, out _, out _, out _, out var puttSaid, out var puttRecord);
            Check("and it is restated as a putt rather than as a drive, so its numbers reach a putt swing",
                  TechDiscThrowState.IsPutt && puttRecord.PrimaryType == "putt");
            Check("the arm a putt was thrown with is still said in the log line",
                  puttSaid.Contains("putt") && puttSaid.Contains("right-hand"));
            Check("a below-10 mph throw is on record as one, which is what the flight endpoint refuses",
                  ThrowReplay.NoteThrow("game controls", null, 6, 200, 0, 0, 0, 3, 0, false, false, false,
                                        "Disc", 0, 0, 1, 0, 1, 0).Mph == 6 &&
                  ThrowReplay.TryArm(false, false, true, false, Writer, out _, out _, out _, out _, out _, out var lowRecord) &&
                  lowRecord.IsLowSpeed);

            Check("the spin's sign is said when the switch in force writes the other one",
                  ThrowReplay.SpinSignNote(ThrowReplay.NoteThrow("game controls", null, 30, 900, 0, 0, 0, 4, 2,
                                                                 false, false, false, "Disc", 0, 0, 1, 0, 1, 0), false) == null &&
                  ThrowReplay.SpinSignNote(ThrowReplay.Last, true).Contains("InvertSpin"));
            Check("and a throw that carried no spin says nothing about a sign",
                  ThrowReplay.SpinSignNote(ThrowReplay.NoteThrow("game controls", null, 30, 0, 0, 0, 0, 4, 0,
                                                                 false, false, false, "Disc", 0, 0, 1, 0, 1, 0), true) == null);

            // A throw recorded with no aim can only carry its elevation absolutely, and one whose
            // elevation was never read carries no angle at all. The override is cleared first: what
            // a press does not arm must be the game's own angle standing, not the last press's.
            ThrowReplay.Clear();
            LaunchOverride.Clear();
            Check("a throw with no aim recorded carries no angle above an aim",
                  ThrowReplay.NoteThrow("game controls", null, 40, 800, 0, 0, 0, 8.0, double.NaN,
                                        false, false, false, "Disc", 0, 0, 1, 0, 1, 0).HasAngleAboveAim == false);
            Written.Clear();
            ThrowReplay.TryArm(false, false, true, false, Writer, out _, out _, out _, out _, out _, out _);
            Check("with no aim recorded the armed angle is the elevation itself, and says it is absolute",
                  Math.Abs(LaunchOverride.LaunchAngle - 8.0f) < 1e-4f && ThrowReplay.RepeatIsAbsolute);
            ThrowReplay.Clear();
            LaunchOverride.Clear();
            ThrowReplay.NoteThrow("game controls", null, 50, 1000, 0, 0, 0, double.NaN, double.NaN,
                                  false, false, false, "Disc", 0, 0, 1, 0, 1, 0);
            Written.Clear();
            ThrowReplay.TryArm(false, false, true, false, Writer, out _, out _, out _, out _, out _, out _);
            Check("a throw whose elevation was never read arms no launch angle rather than a made-up one",
                  LaunchOverride.LaunchAngle == float.MinValue);
            ThrowReplay.Clear();
            Check("clearing forgets the throw, which is what a run that wants a clean slate asks for",
                  ThrowReplay.Last == null && !ThrowReplay.Repeating);
        }

        private static void TheFiveEngineOptions()
        {
            Check("the simple tune is the first option listed and the app's default",
                  FlightRule.Options[0] == FlightEngineOption.SimpleTunedBaseGame &&
                  FlightRule.DefaultOption == FlightEngineOption.SimpleTunedBaseGame);
            Check("five options are listed, in the order the panel lists them",
                  FlightRule.Options.Length == 5);

            foreach (var o in FlightRule.Options)
                Check("the option " + FlightRule.Key(o) + " reads back from the name it is written as",
                      FlightRule.TryParseOption(FlightRule.Key(o), out var back) && back == o);
            Check("an empty value names no option, which is what makes a config fall back",
                  !FlightRule.TryParseOption("", out _));
            Check("and a word that names nothing is refused rather than guessed at",
                  !FlightRule.TryParseOption("SomethingElse", out _));
            Check("the names the switches this selection replaced still read as engines",
                  FlightRule.TryParseOption("SimulatedFlight", out var oldSim) && oldSim == FlightEngineOption.TechDiscNoWind &&
                  FlightRule.TryParseOption("SimulatedFlightWind", out var oldWind) && oldWind == FlightEngineOption.TechDiscWithWind &&
                  FlightRule.TryParseOption("TunedFlight", out var oldTuned) && oldTuned == FlightEngineOption.TunedBaseGameEngine);
            Check("spacing and case in a hand-typed value are ignored",
                  FlightRule.TryParseOption(" tech disc with wind ", out var loose) && loose == FlightEngineOption.TechDiscWithWind);

            Check("the simple tune is a gain read off the throw's speed, which is what one constant could not be",
                  FlightRule.SpeedScale(FlightEngineKind.SimpleTunedGameEngine, 55) ==
                      FlightRule.SimpleTuneSpeedScale(55) &&
                  FlightRule.SimpleTuneSpeedScale(55) > FlightRule.SimpleTuneSpeedScale(25));
            Check("and the gain holds inside the clamp it was fitted to across its axis, and keeps " +
                  "a faster throw leaving at a faster speed",
                  SimpleTuneGainHoldsAcrossItsAxis());
            Check("it is clamped at both ends: no throw is taken under the speed the meter reported, " +
                  "and a release outside the axis is given the gain of the nearest speed inside it",
                  FlightRule.SimpleTuneGainMin >= 1.0 &&
                  FlightRule.SimpleTuneSpeedScale(0) == 1.0 &&
                  FlightRule.SimpleTuneSpeedScale(5) ==
                      FlightRule.SimpleTuneSpeedScale(FlightRule.SimpleTuneAxisLow) &&
                  FlightRule.SimpleTuneSpeedScale(400) ==
                      FlightRule.SimpleTuneSpeedScale(FlightRule.SimpleTuneAxisHigh));
            Check("the gain is said as the law it is - the two ends of the axis, which is what the " +
                  "panel and the log both read",
                  FlightRule.SpeedScaleText().Contains("at 20 mph") &&
                  FlightRule.SpeedScaleText().Contains("at 100 mph") &&
                  FlightRule.SpeedScaleShort().Length == 10);
            Check("every other engine flies at the game's own speed",
                  FlightRule.SpeedScale(FlightEngineKind.GameUnmodified, 55) == 1.0 &&
                  FlightRule.SpeedScale(FlightEngineKind.TunedGameEngine, 55) == 1.0 &&
                  FlightRule.SpeedScale(FlightEngineKind.SimulatedPath, 55) == 1.0);
            Check("the simple tune's sentence says only the speed moved",
                  FlightRule.OptionText(FlightEngineOption.SimpleTunedBaseGame, false)
                      .Contains(FlightRule.SpeedScaleText()) &&
                  FlightRule.OptionText(FlightEngineOption.SimpleTunedBaseGame, false).Contains("nothing else"));
            Check("and a Tech Disc throw on it flies the game's engine with that gain on it",
                  FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, true, false, null, false).Engine
                      == FlightEngineKind.SimpleTunedGameEngine);
            Check("the base game engine's sentence says installed, not tuned",
                  FlightRule.OptionText(FlightEngineOption.BaseGameEngine, false).Contains("exactly as installed"));
        }

        /// <summary>
        /// The key that changes the selected engine in game, and the two things a press is judged
        /// by on the pane: the `engine` line it moves, and the note under the numbers that names the
        /// key. The pane is where a press is read back, so these check the press against the box
        /// rather than against the config: a press that left the engine line saying the old engine
        /// would be a key with no visible answer, and a note naming a key that was refused, or
        /// naming nothing, would be the box lying about itself.
        /// </summary>
        private static void TheKeyThatChangesTheEngine()
        {
            // One press, the next option, and round again - the order being the panel's, so a press
            // and a click cannot walk the five in two different orders.
            var walk = new List<FlightEngineOption>();
            for (var at = FlightRule.DefaultOption; walk.Count < FlightRule.Options.Length * 2; at = FlightRule.Next(at))
                walk.Add(FlightRule.Next(at));
            Check("a press walks the five in the panel's order and comes round twice without slipping",
                  walk[0] == FlightRule.Options[1] && walk[3] == FlightRule.Options[4] &&
                  walk[4] == FlightRule.Options[0] && walk[9] == FlightRule.Options[0]);
            Check("so five presses leave the selection where the first press found it",
                  walk[4] == FlightRule.DefaultOption);

            // The pane's engine line is what a press answers on, so the five options have to say
            // five different things on it: two options the box says the same way would be a press
            // whose effect nobody can see.
            var lines = new HashSet<string>();
            foreach (var o in FlightRule.Options)
                lines.Add(FlightRule.PanelEngineLine(o, false));
            Check("and the pane says each of the five differently, so a press shows up on the box",
                  lines.Count == FlightRule.Options.Length);
            Check("each line still names an engine rather than a mode, and says no more than the box holds",
                  lines.All(l => l.StartsWith("engine  ") && l.Length <= 44));
            Check("the wind box moves the one option that asks for a wind and no other line",
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, true)
                      .Contains("wind off") &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, false)
                      .Contains("with wind") &&
                  FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, true)
                      == FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, false));

            // The note under the numbers. It offers an action rather than a reading, and the engine
            // half of it is the only half that can move: it names the key the config bound the cycle
            // to, drops that half when nothing is bound, and never runs past the box's width for a
            // name longer than any single key.
            var dflt = TechDiscThrowState.KeyHintLine(FlightRule.DefaultEngineKey);
            Check("the note names the key the cycle is bound to, beside the keys of the other controls",
                  dflt.Contains("arrows aim") && dflt.Contains("z/x/backspace") &&
                  dflt.Contains(FlightRule.DefaultEngineKey + " engine"));
            Check("and it stays inside the width the note was read at on the box",
                  dflt.Length <= TechDiscThrowState.WarnMaxChars);
            Check("a key named by nothing is no key, so the note says no key",
                  !TechDiscThrowState.KeyHintLine(null).Contains("engine") &&
                  !TechDiscThrowState.KeyHintLine("").Contains("engine") &&
                  !TechDiscThrowState.KeyHintLine("   ").Contains("engine"));
            Check("and the keys of the step and the arrows are on the line whatever the engine half does",
                  TechDiscThrowState.KeyHintLine(null).Contains("z/x/backspace") &&
                  TechDiscThrowState.KeyHintLine(null).Contains("arrows aim"));
            foreach (var word in new[] { "P", "G", "F7", "Tab", "PageUp", "Space", "Enter", "Home",
                                          "End", "Comma", "Period", "Numpad0" })
                Check("a key called " + word + " is named on the line and inside the box",
                      TechDiscThrowState.KeyHintLine(word).Contains(word + " engine") &&
                      TechDiscThrowState.KeyHintLine(word).Length <= TechDiscThrowState.WarnMaxChars);
            Check("a name longer than the box keeps the keys of the other controls and clips the name",
                  TechDiscThrowState.KeyHintLine("LeftShift").Contains("arrows aim") &&
                  TechDiscThrowState.KeyHintLine("LeftShift").Contains("z/x/backspace") &&
                  TechDiscThrowState.KeyHintLine("LeftShift").Length <= TechDiscThrowState.WarnMaxChars);
            var longName = TechDiscThrowState.KeyHintLine("NotAKeyAtAllButHandWrittenSoLong");
            Check("and a hand-written name the length of a sentence costs the note a word, not the note",
                  longName.Length <= TechDiscThrowState.WarnMaxChars &&
                  longName.Contains("arrows aim") && longName.Contains("engine"));
        }

        /// <summary>
        /// The simple tune's gain read at every speed on the axis it was fitted on. Three things
        /// hold: every reading is inside the clamp, no reading is under 1 (below 1 the tune would
        /// take a disc under the speed the meter reported), and the speed a disc leaves with rises
        /// with the speed the meter reported - which is the ordering a throw is judged by, and the
        /// one a person reads off the panel against the mph on it.
        ///
        /// The gain itself is not monotone. The fitted law rises to its highest near the middle of
        /// the axis and comes back down at the top, because the game's putter stops buying carry up
        /// there while its flight numbers keep going; forcing the law to rise across the whole axis
        /// costs a metre of carry at the top, so the shape is the measurement's and the check is on
        /// what the throw sees. The clamp is the law's own range on the axis, read at every mph and
        /// rounded outward, so a release outside the axis is held at a number the throws measured.
        /// </summary>
        private static bool SimpleTuneGainHoldsAcrossItsAxis()
        {
            var lastOut = 0.0;
            var lo = double.MaxValue;
            var hi = 0.0;
            for (var mph = FlightRule.SimpleTuneAxisLow;
                 mph <= FlightRule.SimpleTuneAxisHigh; mph += 1.0)
            {
                var raw = 0.0;
                for (var i = 0; i < FlightRule.SimpleTuneGain.Length; i++)
                    raw += FlightRule.SimpleTuneGain[i] * Math.Pow(mph, i);
                var gain = FlightRule.SimpleTuneSpeedScale(mph);
                if (raw < lo) lo = raw;
                if (raw > hi) hi = raw;
                if (gain < FlightRule.SimpleTuneGainMin || gain > FlightRule.SimpleTuneGainMax) return false;
                if (gain < 1.0 || mph * gain <= lastOut) return false;
                lastOut = mph * gain;
            }
            return lastOut > 1.0 && hi > lo &&
                   Math.Abs(Math.Floor(lo * 100.0) / 100.0 - FlightRule.SimpleTuneGainMin) < 1e-9 &&
                   Math.Abs(Math.Ceiling(hi * 100.0) / 100.0 - FlightRule.SimpleTuneGainMax) < 1e-9;
        }

        /// <summary>
        /// The pane's first line: which physics engine the app is loaded with. It is the app's
        /// selection rather than one throw's ruling - see FlightRule.PanelEngineLine - so it is
        /// checked as one line per option, in the words the settings screen lists them in, at the
        /// width the pane's rect holds. The longer sentences on FlightRule.OptionText are the
        /// config card's; this line has one job and five states.
        /// </summary>
        private static void TheEngineLineOnThePanel()
        {
            foreach (var o in FlightRule.Options)
            {
                var line = FlightRule.PanelEngineLine(o, false);
                Check("the line for " + FlightRule.Key(o) + " says it is the engine, in one line",
                      line.StartsWith("engine ") && !line.Contains("\n"));
                Check("and says which engine, in words a person can read off the screen",
                      line.Contains("game physics") || line.Contains("Tech Disc flight"));
                Check("with nothing translated on it - no arrow, no marker, no aim",
                      !line.Contains("->") && !line.Contains("(game)") && !line.Contains("aim") &&
                      !line.Contains(" TechDisc") && !line.Contains("= "));
                Check("and inside the width the pane's rect holds", line.Length <= PanelLineChars);
            }

            Check("the two Tech Disc options say the flight they run, and no other option says it",
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscNoWind, false)
                      == "engine  Tech Disc flight, no wind" &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, false)
                      == "engine  Tech Disc flight, with wind" &&
                  !FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, false).Contains("Tech Disc") &&
                  !FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, false).Contains("Tech Disc") &&
                  !FlightRule.PanelEngineLine(FlightEngineOption.SimpleTunedBaseGame, false).Contains("Tech Disc"));

            Check("the three game-physics options say the game's own physics, and each says what " +
                  "is put on it - nothing, the fitted tuning, or the gain on the speed",
                  FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, false) ==
                      "engine  game physics, as installed" &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, false) ==
                      "engine  game physics, tuned" &&
                  FlightRule.PanelEngineLine(FlightEngineOption.SimpleTunedBaseGame, false) ==
                      "engine  game physics, speed " + FlightRule.SpeedScaleShort());

            Check("the wind box shows on the line for the option that asks for a wind, in words " +
                  "that say the wind was turned off rather than never asked for",
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, true) ==
                      "engine  Tech Disc flight, wind off" &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscNoWind, false) !=
                      FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, true));
            Check("and on the option that does not ask for one the box changes nothing, because " +
                  "there is no wind to force off",
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscNoWind, true) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.TechDiscNoWind, false) &&
                  FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, true) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, false) &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, true) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, false) &&
                  FlightRule.PanelEngineLine(FlightEngineOption.SimpleTunedBaseGame, true) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.SimpleTunedBaseGame, false));

            var longest = 0;
            foreach (var o in FlightRule.Options)
            {
                longest = Math.Max(longest, FlightRule.PanelEngineLine(o, false).Length);
                longest = Math.Max(longest, FlightRule.PanelEngineLine(o, true).Length);
                longest = Math.Max(longest, FlightRule.PanelEngineLine(o, false, false).Length);
                longest = Math.Max(longest, FlightRule.PanelEngineLine(o, true, false).Length);
            }
            Check("the widest of them is under the 40 characters the body rect holds", longest <= PanelLineChars);
        }

        /// <summary>
        /// A simulated path asked for a disc that carries no throw. The servers are asked with a throw's
        /// own speed, spin, hyzer, nose and launch and the request is keyed by that throw, so a swing of
        /// the game's own controls cannot be flown on a path whatever the selection names - and neither
        /// the override box nor an armed measurement run can invent the throw. The flights are what they
        /// always were; what is new is that the ruling says so, because a box that promises a path and a
        /// throw's line that then flies the game's engine is exactly how "the always box does nothing"
        /// reaches a person.
        /// </summary>
        private static void APathNeedsAThrowToAskTheServersAbout()
        {
            var noThrow = FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null,
                                            false, false, false, false);
            Check("a swing carrying no throw flies the game's engine even with a path selected",
                  noThrow.Engine == FlightEngineKind.GameUnmodified);
            Check("and the sentence says a path is made from a throw's numbers, which a swing has none of",
                  noThrow.Why.Contains("no throw to ask the servers about") &&
                  noThrow.Why.Contains("speed, spin, hyzer, nose and launch"));
            Check("and names the box it is excepting, and the key that does give such a throw a path",
                  noThrow.Why.Contains(FlightRule.AlwaysKey) && noThrow.Why.Contains(FlightRule.ReplayKeyKey));
            Check("the override box does not change it - this is the one thing it cannot honour",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, false, false, null,
                                    true, false, false, false).Engine == FlightEngineKind.GameUnmodified);
            Check("nor does an armed measurement run: its rows carry throw ids and its plain swings do not",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false,
                                    "Debug.TestFlightEngine", false, false, false, false)
                      .Engine == FlightEngineKind.GameUnmodified);
            Check("and a swing of the game's own controls is the game's engine with the flag on as well, " +
                  "for the reason the rule has always given - the flag only answers a promise, it does " +
                  "not make a throw",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null,
                                    false, false, false, true).Engine == FlightEngineKind.GameUnmodified &&
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null,
                                    false, false, false, true).Why.Contains("in-game controls"));
            Check("a Tech Disc throw carries one by being a Tech Disc throw, with nothing else asked",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, false, null,
                                    false, false, false, true).Engine == FlightEngineKind.SimulatedPath);
            Check("and a throw repeated onto a path asks for that path, which is what the repeat key is " +
                  "for - a repeat arms a throw id, so it carries numbers",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null,
                                    false, false, true, true).Engine == FlightEngineKind.SimulatedPath);
            Check("and a repeat that somehow carries no throw id is not promised a path either, because " +
                  "there would be nothing to ask the servers with",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, false, null,
                                    false, false, true, false).Engine == FlightEngineKind.GameUnmodified);
            Check("nor is a Tech Disc throw that armed no throw id - the numbers are on the disc and " +
                  "the request is keyed by nothing, and the sentence says that rather than the swing's",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, true, false, null,
                                    false, false, false, false).Engine == FlightEngineKind.GameUnmodified &&
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, true, false, null,
                                    false, false, false, false).Why.Contains("armed without a throw id") &&
                  !FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, true, false, null,
                                     false, false, false, false).Why.Contains("in-game controls"));
            Check("a putt with no throw is the game's own, and says both what is missing and what would " +
                  "put a Tech Disc throw's numbers on a putt",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null,
                                    false, false, false, false).Engine == FlightEngineKind.GameUnmodified &&
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null,
                                    false, false, false, false).Why.Contains("putt") &&
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null,
                                    false, false, false, false).Why.Contains("no throw to ask") &&
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null,
                                    false, false, false, false).Why.Contains(FlightRule.PuttingKey));
            Check("the override box promises a path on a putt no more than it promises one on a swing - " +
                  "a putt swung with the game's own controls carries no throw either",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, false, true, null,
                                    true, false, false, false).Engine == FlightEngineKind.GameUnmodified);
            Check("and a Tech Disc throw made in the game's putting mode, with the putting box on, does " +
                  "carry one and flies the path it was asked on",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, true, null,
                                    false, true, false, true).Engine == FlightEngineKind.SimulatedPath);
            Check("and the three game-engine options ignore the flag, because none of them needs a throw " +
                  "to lay something on a disc",
                  FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, true, false, null,
                                    true, false, false, false).Engine == FlightEngineKind.SimpleTunedGameEngine &&
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, true, false, null,
                                    true, false, false, false).Engine == FlightEngineKind.TunedGameEngine &&
                  FlightRule.Decide(FlightEngineOption.BaseGameEngine, false, true, false, null,
                                    true, false, false, false).Engine == FlightEngineKind.GameUnmodified);
            Check("the wind is still the option's business here: a path with no throw to fly says the " +
                  "game's engine, and a path with one still asks for the wind its option names",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, true, false, null,
                                    false, false, false, true).Why.Contains("wind terms put on it"));
        }

        /// <summary>
        /// The engine line with no tuning read. The tuned option is the game's engine with a file's
        /// numbers on it, and with nothing read it flies what the option that moves nothing flies; a
        /// line still saying "tuned" makes two selections look like one flight, which is one way a
        /// person concludes the engine key does nothing.
        /// </summary>
        private static void TheEngineLineSaysATuningThatWasNotRead()
        {
            var missing = FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, false, false);
            Check("the tuned option says the file is missing instead of saying it is tuned",
                  missing == "engine  game physics, no tuning file" &&
                  missing != FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, false, true));
            Check("and it is still one line, of the engine, in the width the pane's rect holds",
                  missing.StartsWith("engine ") && !missing.Contains("\n") && missing.Length <= PanelLineChars);
            Check("with nothing translated on it, as the other five lines have none",
                  !missing.Contains("->") && !missing.Contains(" TechDisc") && !missing.Contains("= ") &&
                  !missing.Contains("aim") && !missing.Contains("(game)"));
            Check("and no other option's line moves when the tuning is missing, because only that " +
                  "option lays numbers out of a file",
                  FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, false, false) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.BaseGameEngine, false, true) &&
                  FlightRule.PanelEngineLine(FlightEngineOption.SimpleTunedBaseGame, false, false) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.SimpleTunedBaseGame, false, true) &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscNoWind, false, false) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.TechDiscNoWind, false, true) &&
                  FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, true, false) ==
                      FlightRule.PanelEngineLine(FlightEngineOption.TechDiscWithWind, true, true));
            Check("and the wind box still reads the line it reads, with or without a tuning",
                  FlightRule.PanelEngineLine(FlightEngineOption.TunedBaseGameEngine, true, false) == missing);
        }

        /// <summary>
        /// What one press of the engine key says it reached. The selection moved; whether that touches a
        /// swing made with the game's own controls is the rule's answer, and with the override box off a
        /// press touches only the throws the Tech Disc sent - which is the state a person is in when two
        /// presses give the same flight. The words come from the same `Decide` the release calls, so the
        /// press cannot promise what the throw then declines.
        /// </summary>
        private static void TheCyclePressSaysWhichDiscsItReaches()
        {
            var pathOff = FlightRule.PressedReachText(FlightEngineOption.TechDiscNoWind, false, false, false, true);
            Check("a press onto a path says the person's Tech Disc throw flies it and their own swing does not",
                  pathOff.Contains("your Tech Disc throw - a Tech Disc simulated flight path") &&
                  pathOff.Contains("a swing of the in-game controls - the game's own physics engine, unmodified") &&
                  pathOff.Contains("a putt - the game's own physics engine, unmodified"));
            Check("and names the box whose being off is the reason",
                  pathOff.Contains(FlightRule.AlwaysKey) && pathOff.Contains("is off"));
            Check("and for a path it says why a swing of their own cannot be put on one",
                  pathOff.Contains("A path is made from a throw's own numbers"));
            var pathOn = FlightRule.PressedReachText(FlightEngineOption.TechDiscWithWind, false, true, false, true);
            Check("with the box on it says what the box does, and still keeps a swing of their own off the path",
                  pathOn.Contains("is on") &&
                  pathOn.Contains("your Tech Disc throw - a Tech Disc simulated flight path") &&
                  pathOn.Contains("a swing of the in-game controls - the game's own physics engine, unmodified") &&
                  pathOn.Contains("A path is made from a throw's own numbers"));
            Check("and a putt is kept off it too, because a putt swung with the game's own controls carries " +
                  "no throw either - the box cannot promise a path onto one",
                  pathOn.Contains("a putt - the game's own physics engine, unmodified"));
            Check("while the putting box on adds the Tech Disc throw made in putting mode, which does " +
                  "carry numbers and flies the path",
                  FlightRule.PressedReachText(FlightEngineOption.TechDiscWithWind, false, false, true, true)
                      .Contains("a Tech Disc throw made in putting mode - a Tech Disc simulated flight path") &&
                  FlightRule.PressedReachText(FlightEngineOption.TechDiscWithWind, false, false, true, true)
                      .Contains("a putt - the game's own physics engine, unmodified"));
            Check("and a press with neither box says only the game's own putt, because no press of a " +
                  "Tech Disc is being asked about",
                  !FlightRule.PressedReachText(FlightEngineOption.TechDiscWithWind, false, false, false, true)
                      .Contains("made in putting mode"));
            var simpleOn = FlightRule.PressedReachText(FlightEngineOption.SimpleTunedBaseGame, false, true, false, true);
            Check("a press onto the speed gain with the box on says the gain reaches a swing of their own",
                  simpleOn.Contains("a swing of the in-game controls - the game's own physics engine with its " +
                                    "throw speed times a gain fitted on that speed") &&
                  !simpleOn.Contains("A path is made"));
            var tunedNoFile = FlightRule.PressedReachText(FlightEngineOption.TunedBaseGameEngine, false,
                                                          true, false, false);
            Check("a press onto the tuned option with nothing read says the flight is the unmodified one",
                  tunedNoFile.Contains("no tuning file") && tunedNoFile.Contains("tuned-flight.cfg"));
            Check("and it is one line, whatever it has to say",
                  !pathOff.Contains("\n") && !pathOn.Contains("\n") && !tunedNoFile.Contains("\n"));
        }

        /// <summary>
        /// The line that says which of a tuning file's three answers gave a disc its numbers. A file
        /// covers some molds and not others, and a disc answered by the base - or by numbers that are
        /// identity - flies something other than what was fitted, so a throw says which answered.
        /// </summary>
        private static void TheTunedNumbersSayWhichOnesTheDiscFlew()
        {
            var own = FlightRule.TunedNumbersText("Explorer", "tuned-flight.cfg", "mold", true);
            Check("a mold with a section of its own is said to fly that section",
                  own == "tuned flight: Explorer flies its own section of tuned-flight.cfg");
            Check("a mold answered by its class says so, and does not claim a section it has not got",
                  FlightRule.TunedNumbersText("Waco", "t.cfg", "class", true)
                      .Contains("Waco flies the section of its class in t.cfg"));
            Check("a mold the file does not cover is said to fly the base, and says the file has nothing for it",
                  FlightRule.TunedNumbersText("Fuse", "t.cfg", "base", true)
                      .Contains("the base of t.cfg, because t.cfg holds no section for Fuse"));
            Check("and numbers that are identity say the disc flies the game's aerodynamics as installed, " +
                  "which is the option changing nothing",
                  FlightRule.TunedNumbersText("Fuse", "t.cfg", "base", false)
                      .Contains("these numbers are identity"));
            Check("an unnamed disc and an unnamed file are still said as something",
                  FlightRule.TunedNumbersText("", "", "base", true).Contains("this disc flies the base of the tuning"));
            Check("and every form is one line", !own.Contains("\n"));
        }

        private static void TheWindOptionAndTheBoxThatOverridesIt()
        {
            Check("only the with-wind option asks for a wind on the disc",
                  FlightRule.WindAskedFor(FlightEngineOption.TechDiscWithWind) &&
                  !FlightRule.WindAskedFor(FlightEngineOption.TechDiscNoWind) &&
                  !FlightRule.WindAskedFor(FlightEngineOption.SimpleTunedBaseGame) &&
                  !FlightRule.WindAskedFor(FlightEngineOption.BaseGameEngine) &&
                  !FlightRule.WindAskedFor(FlightEngineOption.TunedBaseGameEngine));
            Check("the with-wind option gets a wind when nothing overrides it",
                  FlightRule.WindFlies(FlightEngineOption.TechDiscWithWind, false));
            Check("the force-disable box takes the wind away from it",
                  !FlightRule.WindFlies(FlightEngineOption.TechDiscWithWind, true));
            Check("and the box overrides nothing else: a path still flies the path",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, true, true, false, null, false).Engine
                      == FlightEngineKind.SimulatedPath);
            Check("the throw's sentence then says the box is why there is no wind",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, true, true, false, null, false).Why
                      .Contains("TechDisc.ForceDisableWind"));
            Check("with the box off the same option says the game's wind terms are on it",
                  FlightRule.Decide(FlightEngineOption.TechDiscWithWind, false, true, false, null, false).Why
                      .Contains("wind terms put on it"));
            Check("the no-wind option says the path is flown in still air",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, true, false, null, false).Why
                      .Contains("still air"));
            Check("the startup line for a game-engine option says the hole's wind is in the flight",
                  FlightRule.WindSentence(FlightEngineOption.BaseGameEngine, false).Contains("WIND ON"));
            Check("and for the no-wind path option that the request carries no wind field",
                  FlightRule.WindSentence(FlightEngineOption.TechDiscNoWind, false).Contains("no wind field"));
            Check("the box says the wind is off forcibly for every option, path or game",
                  FlightRule.WindSentence(FlightEngineOption.TechDiscWithWind, true).Contains("WIND OFF, FORCIBLY") &&
                  FlightRule.WindSentence(FlightEngineOption.BaseGameEngine, true).Contains("WIND OFF, FORCIBLY") &&
                  FlightRule.WindSentence(FlightEngineOption.SimpleTunedBaseGame, true).Contains("WIND OFF, FORCIBLY"));
        }

        private static void AnOldConfigStillNamesItsEngine()
        {
            Check("the selection's own key decides whenever it names an option",
                  FlightRule.EffectiveOption("BaseGameEngine", true, true, true, out var byRadio) == FlightEngineOption.BaseGameEngine &&
                  byRadio == null);
            Check("a config holding no such key falls back on its switches",
                  FlightRule.EffectiveOption("", true, false, false, out var bySim) == FlightEngineOption.TechDiscNoWind &&
                  bySim.Contains("TechDisc.SimulatedFlight"));
            Check("a path switch with its wind switch on is the with-wind engine",
                  FlightRule.EffectiveOption("", true, false, true, out var byWind) == FlightEngineOption.TechDiscWithWind &&
                  byWind.Contains("TechDisc.SimulatedFlightWind"));
            Check("a tuning switch is the tuned base game engine",
                  FlightRule.EffectiveOption("", false, true, false, out var byTuned) == FlightEngineOption.TunedBaseGameEngine &&
                  byTuned.Contains("TechDisc.TunedFlight"));
            Check("a path switch outranks a tuning switch, as the two boxes used to",
                  FlightRule.EffectiveOption("", true, true, false, out _) == FlightEngineOption.TechDiscNoWind);
            Check("a config that names nothing and switched nothing is the app's default",
                  FlightRule.EffectiveOption("", false, false, false, out var byDefault) == FlightEngineOption.SimpleTunedBaseGame &&
                  byDefault == null);
            Check("and a value that names no option is read as no choice, not as a fifth engine",
                  FlightRule.EffectiveOption("nonsense", true, false, false, out _) == FlightEngineOption.TechDiscNoWind);
        }

        private static void TheOverrideAndTheMeasurementRun()
        {
            Check("the override box puts the selected engine on a swing made with the controls",
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false, null, true).Engine
                      == FlightEngineKind.TunedGameEngine);
            Check("and on a putt",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, null, true).Engine
                      == FlightEngineKind.SimulatedPath);
            Check("and on the simple tune, which is what the override box is for",
                  FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, false, false, null, true).Engine
                      == FlightEngineKind.SimpleTunedGameEngine);
            Check("the base game engine is still the game's engine when the box forces it",
                  FlightRule.Decide(FlightEngineOption.BaseGameEngine, false, false, false, null, true).Engine
                      == FlightEngineKind.GameUnmodified);
            Check("and it says which box decided the flight",
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false, null, true).Why
                      .Contains("AlwaysUseSelectedEngine"));

            var run = FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false, "Debug.RecordFlight", false);
            Check("a measurement run flies the engine under test on a throw of the game's own controls",
                  run.Engine == FlightEngineKind.TunedGameEngine);
            Check("and names the key that made it a run", run.Why.Contains("Debug.RecordFlight"));
            Check("a run flies a putt too, because a run is measured on the throws it makes",
                  FlightRule.Decide(FlightEngineOption.TechDiscNoWind, false, false, true, "Debug.ThrowScriptFile", false).Engine
                      == FlightEngineKind.SimulatedPath);
            Check("and the override box is not needed for that",
                  FlightRule.Decide(FlightEngineOption.TunedBaseGameEngine, false, false, false, "Debug.NoWind", false).Engine
                      == FlightEngineKind.TunedGameEngine);
            Check("a run throws the simple tune's gain on every throw of it",
                  FlightRule.Decide(FlightEngineOption.SimpleTunedBaseGame, false, false, false, "Debug.NoWind", false).Engine
                      == FlightEngineKind.SimpleTunedGameEngine);

            Check("a switch key armed with true is a run",
                  FlightRule.DebugMode((s, k) => s == "Debug" && k == "FixDisc" ? "true" : null, out var which) &&
                  which == "Debug.FixDisc");
            Check("a string key armed with something is a run",
                  FlightRule.DebugMode((s, k) => s == "Debug" && k == "WindOverride" ? "-5/0/0" : null, out var w2) &&
                  w2 == "Debug.WindOverride");
            Check("an empty string key is not a run", !FlightRule.DebugMode((s, k) => "", out _));
            Check("a switch that says false, and a string that says nothing, are not a run",
                  !FlightRule.DebugMode((s, k) =>
                  {
                      foreach (var d in FlightRule.DebugKeys)
                          if (d.Key == k) return d.ArmedWhenNonEmpty ? "" : "false";
                      return null;
                  }, out _));
            Check("and a config that holds none of them is not a run", !FlightRule.DebugMode((s, k) => null, out _));
            Check("the first key that arms it is the one named",
                  FlightRule.DebugMode((s, k) => k == "TestFlightEngine" || k == "FixDisc" ? "true" : null, out var first) &&
                  first == "Debug.TestFlightEngine");
            // The wind box is deliberately not on the list: it turns the air off, not the engine
            // on, and a session that ticks it while playing is still a session whose own swings
            // and putts fly the game's engine unmodified.
            Check("forcing the wind off does not make a session a measurement run",
                  !FlightRule.DebugMode((s, k) => s == "TechDisc" && k == "ForceDisableWind" ? "true" : null, out _));
            Check("and no key of the selection is on the measurement list at all",
                  System.Array.FindIndex(FlightRule.DebugKeys, d => d.Section == "TechDisc") < 0);
        }

        private static void AContactEndsABorrowedEngine()
        {
            var s = FlightRule.ContactRevertSentence(FlightEngineKind.SimulatedPath, "TerrainTrees trunk");
            Check("a contact names what the disc met", s.Contains("TerrainTrees trunk"));
            Check("and hands the rest of the flight to the game's own engine, unmodified",
                  s.Contains("unmodified") && s.Contains("game's own physics engine"));
            Check("and says which engine stopped at it", s.Contains("simulated flight path"));
            var t = FlightRule.ContactRevertSentence(FlightEngineKind.TunedGameEngine, "");
            Check("a contact that reports nothing still reads as something touched the disc",
                  t.Contains("something") && t.Contains("fitted tuning"));
            var simple = FlightRule.ContactRevertSentence(FlightEngineKind.SimpleTunedGameEngine, "Terrain");
            Check("the speed gain has nothing to hand back: it was on the release only",
                  simple.Contains("nothing to hand back") && simple.Contains(FlightRule.SpeedScaleShort()));
        }

        /// <summary>Four numbers in the shape a flight request carries them.</summary>
        private static Dictionary<string, object> Numbers(double speed, double glide, double turn, double weightG)
        {
            return new Dictionary<string, object>
            {
                { "speed", speed }, { "glide", glide }, { "turn", turn }, { "weight", weightG },
            };
        }

        private static void TheDiscNumbersAskedForAreTheFlyingDiscs()
        {
            // A Bolt flying in game: 12.5/6/-1.5 at 145 g. The endpoint takes speed, glide, turn
            // and weight in grams and has no field for fade, so a mold's four numbers are not the
            // request's four numbers and the conversion is what this checks.
            Check("a mold becomes a request's numbers", FlightRule.TryMoldNumbers(12.5, 6, -1.5, 0.145, out var bolt, out _));
            Check("with its mass read as grams", Near(DNum(bolt, "weight"), 145));
            Check("and no fade, which the endpoint has no field for", !bolt.ContainsKey("fade"));
            Check("a mold whose speed the endpoint would refuse is said rather than sent",
                  !FlightRule.TryMoldNumbers(20, 6, -1.5, 0.145, out _, out var whySpeed) && whySpeed.Contains("speed"));
            Check("and a mold whose weight it would refuse the same way",
                  !FlightRule.TryMoldNumbers(12.5, 6, -1.5, 0.130, out _, out var whyWeight) && whyWeight.Contains("weight"));
            Check("a turn outside its range the same way",
                  !FlightRule.TryMoldNumbers(12.5, 6, 4.0, 0.145, out _, out _));
            Check("a putter's mold is a disc the simulator flies",
                  FlightRule.TryMoldNumbers(5, 6, -1, 0.175, out _, out _));

            Check("a path asked for one disc does not match another", !FlightRule.NumbersMatch(bolt, 9, 5, -1, 0.175));
            Check("and matches the disc it was asked for", FlightRule.NumbersMatch(bolt, 12.5, 6, -1.5, 0.145));
            Check("a mold read through a kg conversion and rounded decimals is still the same disc",
                  FlightRule.NumbersMatch(bolt, 12.49, 5.99, -1.49, 0.1451));
            Check("a mold whose numbers are outside the ranges is not matched as the same disc",
                  !FlightRule.NumbersMatch(bolt, 12.5, 6.5, -1.5, 0.145));
            Check("a throw's own numbers pass the same check a mold's pass",
                  FlightRule.ValidNumbers(Numbers(9, 5, -1, 175), out _));
            Check("and the same ranges refuse them when they are out", !FlightRule.ValidNumbers(Numbers(9, 0.5, -1, 175), out _));

            // The request itself: the disc the game throws is the disc the path is computed for,
            // because the path is played back onto that disc.
            var t = ThrowRecord.FromJson(MeasuredThrow);
            var body = FlightRequest.Build(t, 12.0, Numbers(12.5, 6, -1.5, 145), out _, out var used);
            Check("a throw asked for the flying disc's numbers is built", body != null);
            var j = MiniJson.ParseObject(body);
            var fn = MiniJson.Child(j, "flightNumbers");
            Check("and the body carries the flying disc, not the throw's preset",
                  fn != null && HasNumber(fn, "speed", 12.5) && HasNumber(fn, "glide", 6) &&
                  HasNumber(fn, "turn", -1.5) && HasNumber(fn, "weight", 145));
            Check("and the caller is told which set it flew with", Near(DNum(used, "speed"), 12.5));

            var fallback = FlightRequest.Build(t, 12.0, Numbers(20, 6, -1.5, 145), out _, out var used2);
            Check("a disc the endpoint would refuse falls back to the throw's own numbers",
                  fallback != null && Near(DNum(used2, "speed"), 9) && Near(DNum(used2, "weight"), 175));
            Check("and a caller with no disc reads the throw's numbers, as it always did",
                  FlightRequest.Build(t, 12.0, null, out _, out var used3) != null && Near(DNum(used3, "speed"), 9));
        }

        private static double DNum(Dictionary<string, object> o, string key)
        {
            if (o == null) return double.NaN;
            if (!o.TryGetValue(key, out var v)) return double.NaN;
            if (v is double d) return d;
            if (v is long l) return l;
            return double.NaN;
        }

        // ---- the wind on a simulated path (TechDisc.SimulatedFlightWind) ------------------
        //
        // The reference for every number here is the shipped step in
        // _sandbox\decomp2\all\Dgm\DiscFlightBehaviour.cs, and what the section is for is the
        // choice the option rests on: of the three things the game's wind does to a disc - push
        // it, change its airspeed, and turn it about the wind's right axis - the first two are
        // velocities a path can carry and the third is a torque on a pose the path overwrites
        // every frame. So the check asks that the two that are applied do what the shipped step
        // does with them, and that the ones that are not applied are absent rather than quietly
        // present.
        private static void TheWindTerms()
        {
            // The wind a run names: three numbers against the throw's own aim, because that is
            // how a headwind, a tailwind and a crosswind are written for a test level whose aim
            // the harness turns.
            Check("a named wind parses to along/across/up",
                  WindDrift.TryParse("-5/0/0", out var head) && Near(head.X, -5) && Near(head.Y, 0) && Near(head.Z, 0));
            Check("a comma is the same separator as a slash",
                  WindDrift.TryParse("-5,0,0", out var comma) && Near(comma.X, -5));
            Check("a missing up number is no up, not a parse that failed",
                  WindDrift.TryParse("0/4", out var two) && Near(two.X, 0) && Near(two.Y, 4) && Near(two.Z, 0));
            Check("a wind of nothing is not a wind the harness answers",
                  !WindDrift.TryParse("", out _) && !WindDrift.TryParse("   ", out _));
            Check("a wind that is not numbers is said rather than read as calm",
                  !WindDrift.TryParse("breeze", out _));
            Check("and four numbers is a typo, not a fourth axis",
                  !WindDrift.TryParse("1/2/3/4", out _));

            // The aim-relative wind turned into the game's world axes. +across is the thrower's
            // right, which is Cross(up, aim) - the same right FlightRecorder's lateral columns
            // and the game's own drift line read.
            var north = new D3(0, 0, 1);
            Check("a headwind is air moving at the thrower, so -along is the way it blows",
                  WindDrift.TryParse("-5/0/0", out var h2) &&
                  World(WindDrift.ToWorld(h2, north).World, 0, 0, -5));
            Check("a wind blowing to the thrower's right lands on the game's +X",
                  WindDrift.TryParse("0/5/0", out var r2) &&
                  World(WindDrift.ToWorld(r2, north).World, 5, 0, 0));
            Check("an up wind is the world's up whatever the aim is",
                  WindDrift.TryParse("0/0/2", out var u2) &&
                  World(WindDrift.ToWorld(u2, new D3(1, 0, 0)).World, 0, 2, 0));
            var east = new D3(1, 0, 0);
            Check("turned to face east, the same across component is that thrower's right again",
                  WindDrift.TryParse("0/5/0", out var r3) &&
                  World(WindDrift.ToWorld(r3, east).World, 0, 0, -5));
            var tilted = new D3(0.5, 0.5, 0.7071);
            Check("a headwind against a tilted aim is still horizontal, because the aim's up is the world's up",
                  WindDrift.TryParse("-6/0/0", out var h3) &&
                  Near(WindDrift.ToWorld(h3, tilted).World.Y, 0, 1e-6) &&
                  Near(WindDrift.ToWorld(h3, tilted).World.Length, 6.0, 1e-6));
            Check("and read back from the world it is the same wind the row named",
                  WindDrift.TryParse("-4/3/1", out var rt) &&
                  Back(WindDrift.FromWorld(WindDrift.ToWorld(rt, tilted).World, tilted), rt));

            Check("a wind is said in the thrower's words, which is what a row says",
                  WindDrift.Describe(new D3(-5, 0, 0)) == "5.0 m/s head" &&
                  WindDrift.Describe(new D3(0, 5, 0)) == "5.0 m/s right" &&
                  WindDrift.Describe(new D3(0, 0, 0)) == "calm");

            // WindPushForce, the game's own push. Its cross-wind factor is |sin| of the angle
            // between the line of flight and the wind, so a wind straight down the line of
            // flight is not crosswise at all and the shipped step pushes nothing with it - which
            // is why a headwind needs the airspeed term below to do anything at all.
            var flying = new D3(0, 0, 26);
            var flatDisc = new D3(0, 1, 0);
            Check("a wind straight down the line of flight pushes nothing, as the shipped step's does",
                  !WindDrift.PushAccel(new D3(0, 0, -5), flying, flatDisc, 5.0, 0.175, out _));
            Check("and a wind across it pushes along the wind, at 0.01 of it over a flat disc",
                  WindDrift.PushAccel(new D3(10, 0, 0), flying, flatDisc, 5.0, 0.175, out var pushed) &&
                  Near(pushed.X, 0.01 * 10 / 0.175, 1e-6) && Near(pushed.Y, 0) && Near(pushed.Z, 0));
            Check("a disc lying on its face to the wind catches more of it than one edge-on",
                  WindDrift.PushAccel(new D3(10, 0, 0), flying, new D3(1, 0, 0), 5.0, 0.175, out var face) &&
                  face.X > pushed.X * 5);
            Check("below a metre off the ground the shipped step pushes nothing, and this gates it the same",
                  !WindDrift.PushAccel(new D3(10, 0, 0), flying, flatDisc, 0.9, 0.175, out _));
            Check("a wind of zero pushes nothing",
                  !WindDrift.PushAccel(new D3(0, 0, 0), flying, flatDisc, 5.0, 0.175, out _));

            // The height the air stops meaning anything, which is one rule for both of this file's
            // terms rather than the shipped step's one rule for its push alone. Its `AirSpeed()` -
            // and so the lift, drag and moment that read it - uses the hole's wind at any height,
            // including the last metre of a flight; a disc driven along a path has no such response
            // down there, and a wind applied to a disc that is already landing is what reads as the
            // disc misbehaving at contact.
            Check("the gate is the game's own metre, stated once",
                  Near(WindDrift.PushHeightM, 1.0, 1e-12));
            Check("at exactly a metre the disc still catches nothing, as the shipped step's > does",
                  !WindDrift.FeelsWind(1.0) && !WindDrift.FeelsWind(0.999) && !WindDrift.FeelsWind(0.0));
            Check("below the ground - a disc that has met it - it catches nothing either",
                  !WindDrift.FeelsWind(-2.0));
            Check("above it the disc catches the wind, and the push agrees with the gate",
                  WindDrift.FeelsWind(1.001) && WindDrift.FeelsWind(25.0) &&
                  WindDrift.PushAccel(new D3(10, 0, 0), flying, flatDisc, 1.001, 0.175, out _));
            Check("and the push refuses exactly where the gate refuses",
                  WindDrift.FeelsWind(0.9) == WindDrift.PushAccel(new D3(10, 0, 0), flying, flatDisc, 0.9, 0.175, out _) &&
                  WindDrift.FeelsWind(1.001) == WindDrift.PushAccel(new D3(10, 0, 0), flying, flatDisc, 1.001, 0.175, out _));

            // The drag the wind's airspeed adds: the shipped DragForce at the wind's airspeed
            // minus the same force in calm air, which is all the wind accounts for in the drag.
            double area = WindDrift.DiscArea(0.21);
            Check("the area is the shipped step's own, from the mold's diameter",
                  Near(area, Math.PI * Math.Pow(0.5 * 0.21, 2.0), 1e-9));
            Check("a headwind makes the air move faster past the disc, so it takes speed off",
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175, out var slow) &&
                  slow.Dot(flying) < 0 && Near(slow.Length,
                      WindDrift.AirConstant * (31 * 31 - 26 * 26) * area * 0.053 / 0.175, 1e-6));
            Check("a tailwind moves with it, so it gives speed back",
                  WindDrift.DragDeltaAccel(new D3(0, 0, 5), flying, 0.053, area, 0.175, out var fast) &&
                  fast.Dot(flying) > 0);
            Check("a wind along the line of flight is worth a metre per second squared or so, not a g",
                  slow.Length > 0.5 && slow.Length < 4.0);
            Check("a wind straight across does not change the airspeed, so it changes no drag",
                  !WindDrift.DragDeltaAccel(new D3(5, 0, 0), flying, 0.053, area, 0.175, out _));

            // How much of the shipped step's accelerations a driven disc is given. Half, by default:
            // the two terms are the game's accelerations, and the game's response to a wind - the
            // lift the same airspeed adds, the moment that turns the disc into it, the climb and the
            // longer flight that follow - cannot be put on a pose the path overwrites every frame.
            // Whole, that measured as a 5 m/s headwind taking 40.8 m of carry off a path-driven disc
            // where the game's own throw lost 14.1 m (analysis\flight-comparison\wind-minoka\README.md).
            Check("a light wind is worth half the shipped step's acceleration by default",
                  Near(WindDrift.DefaultStrength, 0.5, 1e-12) &&
                  Near(WindDrift.DefaultStrength, 1.0 / 2.0, 1e-12));
            Check("and the default sits inside the switch's own range",
                  WindDrift.DefaultStrength > 0.0 && WindDrift.DefaultStrength <= WindDrift.MaxStrength &&
                  Near(WindDrift.MaxStrength, 2.0, 1e-12));
            Check("so a headwind's drag term at the default is half of what strength 1 applies",
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175, out var whole) &&
                  Near(whole.Length * WindDrift.DefaultStrength, whole.Length / 2.0, 1e-9) &&
                  whole.Length * WindDrift.DefaultStrength < 2.0);

            // The bias is what the terms accumulate, and it is flown: a disc 30 m/s off its path
            // is not on its path, so the cap is part of the option rather than a detail.
            var bias = new D3(0, 0, 0);
            bias = WindDrift.Integrate(bias, new D3(0, 0, -2), 1.0, 15.0);
            Check("a second of a 2 m/s^2 headwind drag takes 2 m/s off the path's velocity",
                  Near(bias.Z, -2) && Near(bias.X, 0));
            var big = new D3(0, 0, 0);
            for (int i = 0; i < 200; i++) big = WindDrift.Integrate(big, new D3(0, 0, -5), 0.05, 15.0);
            Check("and the bias is held inside its cap however long a gust blows",
                  Near(big.Length, 15.0, 1e-6));
            Check("a term of any size is clamped before it is integrated",
                  WindDrift.PushAccel(new D3(1000, 0, 0), flying, new D3(1, 0, 0), 5.0, 0.05, out var huge) &&
                  Near(huge.Length, WindDrift.MaxAccelMps2, 1e-6));
            Check("no time, no change", WindDrift.Integrate(bias, new D3(10, 0, 0), 0.0, 15.0).Length == bias.Length);

            // What the option does NOT apply, checked rather than asserted in a comment: the lift
            // and moment halves of the airspeed term live in the game's torque and attitude code,
            // which a disc whose pose is written from a path every frame has no part of.
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static |
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            Check("no lift term is offered, because a lift delta on a still-air path climbs out of it",
                  typeof(WindDrift).GetMethod("LiftDeltaAccel", flags) == null &&
                  typeof(WindDrift).GetMethod("MomentAccel", flags) == null);
            // The number that says why: FairwayDriver's captured Cl at a level angle of attack is
            // 0.112 (analysis\tuned-physics\curve-capture.csv), lift is what holds the disc up,
            // and this is what a 5 m/s headwind would add on top of a path that already balances
            // gravity - most of a g, for the whole flight.
            double liftDelta = WindDrift.AirConstant * (31 * 31 - 26 * 26) * area * 0.112 / 0.175;
            Check("and the lift that term would add is about four tenths of a g, which is the reason",
                  liftDelta > 3.0 && liftDelta < 4.5 && liftDelta / 9.81 > 0.35 && liftDelta / 9.81 < 0.45);
        }

        /// <summary>A world-space wind, read against what the shipped step's axes would put it
        /// at - the check's own tolerance, because these are doubles built from a normalized
        /// aim.</summary>
        private static bool World(D3 w, double x, double y, double z) =>
            Near(w.X, x, 1e-6) && Near(w.Y, y, 1e-6) && Near(w.Z, z, 1e-6);

        private static bool Back(D3 a, D3 b) =>
            Near(a.X, b.X, 1e-6) && Near(a.Y, b.Y, 1e-6) && Near(a.Z, b.Z, 1e-6);

        // The drag shape and the fitted curve behind it, checked without a game. The refit of
        // plans\wind-refit-on-a-path.md fits the game's *deltas* - what a wind costs a throw in carry
        // and drift - rather than the game's accelerations, and the only thing that makes a fitted
        // curve defensible is that its anchors, its interpolation, its clamp and the separation of its
        // two branches are all measurable here. A curve nobody can check is a number nobody can defend.
        //
        // The numbers each check quotes are the rows of
        // analysis\flight-comparison\wind-minoka\README.md: at strength 1 a 5 m/s headwind took 40.8 m
        // of carry off a path-driven disc where the game's throw lost 14.1 m, the same wind with the
        // drag half at 0.35 took 14.4 m, and at 10 m/s the whole term took 64.4 m, 0.35 took 35.6 m
        // and the game lost 40.5 m. A tailwind gained 27.7 m where the game's disc gained 1.7 m.
        private static void TheWindShapeAndTheFittedCurve()
        {
            var flying = new D3(0, 0, 26);
            var flatDisc = new D3(0, 1, 0);
            double area = WindDrift.DiscArea(0.21);

            // The shape switch itself.
            Check("the shape a config names nothing is the shipped acceleration, not the curve",
                  WindResponse.DefaultShape == WindDragShape.Shipped &&
                  !WindResponse.TryParse("", out var none) && none == WindDragShape.Shipped);
            Check("because the refit's gate is not met, the play default stays the reference term",
                  !WindResponse.GateMet && WindResponse.DefaultShape == WindDragShape.Shipped &&
                  Near(WindDrift.DefaultStrength, 0.5, 1e-12));
            Check("shipped and fitted are the two shapes, and each word reads back as itself",
                  WindResponse.TryParse("Shipped", out var s1) && s1 == WindDragShape.Shipped &&
                  WindResponse.TryParse("Fitted", out var f1) && f1 == WindDragShape.Fitted &&
                  WindResponse.Key(WindDragShape.Shipped) == "Shipped" &&
                  WindResponse.Key(WindDragShape.Fitted) == "Fitted" &&
                  WindResponse.TryParse(WindResponse.Key(WindDragShape.Fitted), out var f2) &&
                  f2 == WindDragShape.Fitted);
            Check("a shape word is read on its letters, and a shape that is not a word is refused",
                  WindResponse.TryParse(" fitted ", out var loose) && loose == WindDragShape.Fitted &&
                  WindResponse.TryParse("FITTED", out var upper) && upper == WindDragShape.Fitted &&
                  WindResponse.TryParse(" Shipped ", out var looseShipped) && looseShipped == WindDragShape.Shipped &&
                  !WindResponse.TryParse("0.35", out _) && !WindResponse.TryParse("measured", out _) &&
                  !WindResponse.TryParse("fitted_curve", out _));
            Check("and a refused shape leaves the default rather than guessing at one",
                  !WindResponse.TryParse("damped", out var refused) && refused == WindResponse.DefaultShape);
            Check("the key the game binds is named in the file the curve lives in",
                  WindResponse.ConfigKey == "WindDragShape" &&
                  WindResponse.Key(WindResponse.DefaultShape) == "Shipped");

            // The anchors: the shape of the curve, before its values.
            Check("the two branches are anchored at the same wind speeds, and at calm",
                  WindResponse.AlongAnchorMps.Length == WindResponse.HeadAnchorFraction.Length &&
                  WindResponse.AlongAnchorMps.Length == WindResponse.TailAnchorFraction.Length &&
                  Near(WindResponse.AlongAnchorMps[0], 0.0, 1e-12) &&
                  WindResponse.AlongAnchorMps.Length >= 3);
            bool rising = true, inRange = true, monotone = true;
            for (int i = 1; i < WindResponse.AlongAnchorMps.Length; i++)
            {
                if (WindResponse.AlongAnchorMps[i] <= WindResponse.AlongAnchorMps[i - 1]) rising = false;
                if (WindResponse.HeadAnchorFraction[i] < WindResponse.HeadAnchorFraction[i - 1]) monotone = false;
                if (WindResponse.TailAnchorFraction[i] < WindResponse.TailAnchorFraction[i - 1]) monotone = false;
            }
            for (int i = 0; i < WindResponse.HeadAnchorFraction.Length; i++)
                if (WindResponse.HeadAnchorFraction[i] < 0.0 || WindResponse.HeadAnchorFraction[i] > 1.0 ||
                    WindResponse.TailAnchorFraction[i] < 0.0 || WindResponse.TailAnchorFraction[i] > 1.0)
                    inRange = false;
            Check("the anchors ascend in wind speed, and every fraction is a fraction",
                  rising && inRange);
            Check("each branch only ever asks for more of the delta as the wind grows",
                  monotone);
            Check("the one measured anchor is stated as the number and the wind it was measured at",
                  Near(WindResponse.MeasuredHeadAnchorFraction, 0.35, 1e-12) &&
                  Near(WindResponse.MeasuredHeadAnchorMps, 5.0, 1e-12) &&
                  Near(WindResponse.HeadAnchorFraction[2], WindResponse.MeasuredHeadAnchorFraction, 1e-12));

            // Calm, the interpolation, and the clamp.
            Check("calm answers 0 on both branches, because no airspeed difference means no response",
                  Near(WindResponse.DragDirectionFraction(0.0), 0.0, 1e-12) &&
                  Near(WindResponse.DragDirectionFraction(-0.0), 0.0, 1e-12) &&
                  Near(WindResponse.DragDirectionFraction(-1e-12), 0.0, 0.02) &&
                  Near(WindResponse.DragDirectionFraction(1e-12), 0.0, 0.02));
            Check("at an anchor speed the curve answers that anchor",
                  Near(WindResponse.DragDirectionFraction(-5.0), 0.35, 1e-9) &&
                  Near(WindResponse.DragDirectionFraction(-10.0), 0.46, 1e-9) &&
                  Near(WindResponse.DragDirectionFraction(5.0), 0.06, 1e-9) &&
                  Near(WindResponse.DragDirectionFraction(10.0), 0.10, 1e-9));
            Check("between two anchors it interpolates, and the midpoint is the mean of the two",
                  Near(WindResponse.DragDirectionFraction(-3.75),
                      (WindResponse.HeadAnchorFraction[1] + WindResponse.HeadAnchorFraction[2]) / 2.0, 1e-9) &&
                  Near(WindResponse.DragDirectionFraction(8.75),
                      (WindResponse.TailAnchorFraction[3] + WindResponse.TailAnchorFraction[4]) / 2.0, 1e-9));
            Check("beyond the last anchor it holds there rather than inventing a number",
                  Near(WindResponse.DragDirectionFraction(-10.0), WindResponse.HeadAnchorFraction[4], 1e-9) &&
                  Near(WindResponse.DragDirectionFraction(-14.0), WindResponse.HeadAnchorFraction[4], 1e-9) &&
                  Near(WindResponse.DragDirectionFraction(40.0), WindResponse.TailAnchorFraction[4], 1e-9) &&
                  WindResponse.DragDirectionFraction(-100.0) <= 1.0 &&
                  WindResponse.DragDirectionFraction(100.0) <= 1.0);
            Check("a wind nobody measured is still a fraction, never a negative and never more than 1",
                  WindResponse.DragDirectionFraction(double.NaN) == 0.0 &&
                  WindResponse.DragDirectionFraction(-0.4) > 0.0 &&
                  WindResponse.DragDirectionFraction(0.4) > 0.0);

            // The two branches, which are two because the half of the game's response that is missing
            // is different on each side of the along-line air: a headwind's is the lift and climb the
            // same airspeed buys, a tailwind's is the lift loss and the early drop.
            Check("a headwind and a tailwind of the same speed are answered differently, by design",
                  WindResponse.DragDirectionFraction(-5.0) > WindResponse.DragDirectionFraction(5.0) &&
                  WindResponse.DragDirectionFraction(-2.5) > WindResponse.DragDirectionFraction(2.5) &&
                  WindResponse.DragDirectionFraction(-10.0) > WindResponse.DragDirectionFraction(10.0));
            bool neverCrossed = true;
            for (double x = 0.25; x <= 14.0; x += 0.25)
            {
                double head = WindResponse.DragDirectionFraction(-x);
                double tail = WindResponse.DragDirectionFraction(x);
                if (head <= tail || head > 1.0 || tail > 1.0 || head < 0.0 || tail < 0.0) neverCrossed = false;
            }
            Check("and over a sweep of winds the branches never cross into each other", neverCrossed);
            Check("the head branch is read on the air braking the disc, the tail on the air driving it",
                  Near(WindResponse.DragDirectionFraction(-WindResponse.MeasuredHeadAnchorMps),
                      WindResponse.MeasuredHeadAnchorFraction, 1e-9) &&
                  WindResponse.DragDirectionFraction(WindResponse.MeasuredHeadAnchorMps) <
                  WindResponse.MeasuredHeadAnchorFraction);
            Check("the head fraction grows with the wind, which is the residual a constant left",
                  WindResponse.DragDirectionFraction(-10.0) > WindResponse.DragDirectionFraction(-5.0) &&
                  WindResponse.DragDirectionFraction(-10.0) < 1.0);

            // The curve on the shipped term: Shipped is what the five-argument call meant before the
            // curve existed, and Fitted multiplies exactly that by the branch's fraction.
            Check("the shipped shape is the flat 1, identical to the call that predates the curve",
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175, out var shipped) &&
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175,
                      WindDragShape.Shipped, out var shippedAgain) &&
                  Near(shipped.Length, shippedAgain.Length, 1e-12));
            Check("the fitted shape leaves the measured 0.35 of the delta at a 5 m/s headwind",
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175,
                      WindDragShape.Fitted, out var fittedHead) &&
                  Near(fittedHead.Length, shipped.Length * 0.35, 1e-6) &&
                  fittedHead.Dot(flying) < 0);
            Check("and 0.06 of it at a 5 m/s tailwind, where the game gained 1.7 m and the term gained 27.7 m",
                  WindDrift.DragDeltaAccel(new D3(0, 0, 5), flying, 0.053, area, 0.175, out var tailWhole) &&
                  WindDrift.DragDeltaAccel(new D3(0, 0, 5), flying, 0.053, area, 0.175,
                      WindDragShape.Fitted, out var fittedTail) &&
                  Near(fittedTail.Length, tailWhole.Length * 0.06, 1e-6) &&
                  fittedTail.Dot(flying) > 0);
            Check("so the fitted shape damps a tailwind far harder than a headwind of the same speed",
                  WindDrift.DragDeltaAccel(new D3(0, 0, 5), flying, 0.053, area, 0.175, out var tailWholeAgain) &&
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175, out var headWhole) &&
                  WindDrift.DragDeltaAccel(new D3(0, 0, 5), flying, 0.053, area, 0.175,
                      WindDragShape.Fitted, out var tailFitted) &&
                  WindDrift.DragDeltaAccel(new D3(0, 0, -5), flying, 0.053, area, 0.175,
                      WindDragShape.Fitted, out var headFitted) &&
                  tailFitted.Length / tailWholeAgain.Length < headFitted.Length / headWhole.Length &&
                  headFitted.Length / headWhole.Length > 0.3 && headFitted.Length / headWhole.Length < 0.5 &&
                  tailFitted.Length / tailWholeAgain.Length < 0.1);
            Check("a wind straight across the line of flight changes no drag in either shape",
                  !WindDrift.DragDeltaAccel(new D3(5, 0, 0), flying, 0.053, area, 0.175,
                      WindDragShape.Shipped, out _) &&
                  !WindDrift.DragDeltaAccel(new D3(5, 0, 0), flying, 0.053, area, 0.175,
                      WindDragShape.Fitted, out _));

            // The composition the flight runs on: two terms, two fractions, one strength, one gate.
            // The axes are the ones the checks above use - the disc flies along +Z, its face normal
            // is +Y, so the across the wind README's rows call `right` is X. The oblique wind is the
            // refit's own cell: 3.5 m/s of head air along the line and 3.5 m/s across it, which is
            // the row that says whether the two halves are fitted apart or one knob wearing two hats.
            var obliqueWind = new D3(3.5, 0, -3.5);
            bool ranOblique = WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                                                  1.0, 1.0, 1.0, WindDragShape.Shipped, out var oblique);
            bool ranPush = WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                                               1.0, 0.0, 1.0, WindDragShape.Shipped, out var pushOnly);
            bool ranDrag = WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                                               1.0, 1.0, 0.0, WindDragShape.Shipped, out var dragOnly);
            Check("an oblique wind runs, and its two terms add component by component",
                  ranOblique && ranPush && ranDrag && !oblique.IsZero &&
                  Near(oblique.X, pushOnly.X + dragOnly.X, 1e-9) &&
                  Near(oblique.Y, pushOnly.Y + dragOnly.Y, 1e-9) &&
                  Near(oblique.Z, pushOnly.Z + dragOnly.Z, 1e-9));
            Check("the drag half lies along the line of flight alone, and head air along it brakes the disc",
                  Near(dragOnly.X, 0.0, 1e-9) && Near(dragOnly.Y, 0.0, 1e-9) && dragOnly.Z < 0.0);
            Check("the push half lies along the wind, so an oblique wind pushes across and along at once",
                  pushOnly.X > 0.0 && pushOnly.Z < 0.0 && Near(pushOnly.Y, 0.0, 1e-9));
            Check("the push fraction scales the push and leaves the drag whole",
                  WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                      1.0, 1.0, 0.5, WindDragShape.Shipped, out var halfPush) &&
                  Near(halfPush.X, pushOnly.X / 2.0, 1e-9) &&
                  Near(halfPush.Z, pushOnly.Z / 2.0 + dragOnly.Z, 1e-9));
            Check("a drag fraction of nothing leaves the crosswind push whole, which is what an oblique row is read against",
                  WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                      1.0, 0.0, 1.0, WindDragShape.Shipped, out var dragOff) &&
                  Near(dragOff.X, pushOnly.X, 1e-9) && Near(dragOff.Y, pushOnly.Y, 1e-9) &&
                  Near(dragOff.Z, pushOnly.Z, 1e-9));
            Check("the strength scales both halves together, and 0 applies nothing at all",
                  WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                      0.5, 1.0, 1.0, WindDragShape.Shipped, out var halfStrength) &&
                  Near(halfStrength.X, oblique.X / 2.0, 1e-9) &&
                  Near(halfStrength.Z, oblique.Z / 2.0, 1e-9) &&
                  !WindDrift.StepAccel(new D3(0, 0, -5), flying, flatDisc, 5.0, 0.053, area, 0.175,
                      0.0, 1.0, 1.0, WindDragShape.Fitted, out _));
            Check("the gate holds over the two terms together, so a disc near the ground catches nothing",
                  !WindDrift.StepAccel(new D3(5, 0, -5), flying, flatDisc, 0.9, 0.053, area, 0.175,
                      2.0, 1.0, 1.0, WindDragShape.Shipped, out _) &&
                  WindDrift.StepAccel(new D3(5, 0, -5), flying, flatDisc, 1.001, 0.053, area, 0.175,
                      1.0, 1.0, 1.0, WindDragShape.Shipped, out _));
            Check("a wind across the disc still pushes when there is no drag curve to read",
                  WindDrift.StepAccel(new D3(5, 0, 0), flying, flatDisc, 5.0, 0.0, area, 0.175,
                      1.0, 1.0, 1.0, WindDragShape.Shipped, out var noCurves) &&
                  Near(noCurves.X, 0.01 * 5 / 0.175, 1e-6) && Near(noCurves.Z, 0.0, 1e-9));
            Check("and a headwind with no drag curve applies nothing, because the shipped push reads no sin there",
                  !WindDrift.StepAccel(new D3(0, 0, -5), flying, flatDisc, 5.0, 0.0, area, 0.175,
                      1.0, 1.0, 1.0, WindDragShape.Shipped, out _));
            Check("the fitted shape reaches the step, reading its fraction on that frame's along-line air",
                  WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                      1.0, 1.0, 0.0, WindDragShape.Fitted, out var dragFitted) &&
                  Near(dragFitted.Z, dragOnly.Z * WindResponse.DragDirectionFraction(-3.5), 1e-6) &&
                  Near(dragFitted.X, 0.0, 1e-9) &&
                  WindDrift.StepAccel(obliqueWind, flying, flatDisc, 5.0, 0.053, area, 0.175,
                      1.0, 0.0, 1.0, WindDragShape.Fitted, out var pushFitted) &&
                  Near(pushFitted.X, pushOnly.X, 1e-9) && Near(pushFitted.Z, pushOnly.Z, 1e-9));
            Check("on the tail side of an oblique wind it reads the tail branch instead",
                  WindDrift.StepAccel(new D3(3.5, 0, 3.5), flying, flatDisc, 5.0, 0.053, area, 0.175,
                      1.0, 1.0, 0.0, WindDragShape.Shipped, out var tailDragShipped) &&
                  WindDrift.StepAccel(new D3(3.5, 0, 3.5), flying, flatDisc, 5.0, 0.053, area, 0.175,
                      1.0, 1.0, 0.0, WindDragShape.Fitted, out var tailDragFitted) &&
                  tailDragShipped.Z > 0.0 && tailDragFitted.Z > 0.0 &&
                  Near(tailDragFitted.Z, tailDragShipped.Z * WindResponse.DragDirectionFraction(3.5), 1e-6) &&
                  tailDragFitted.Z < tailDragShipped.Z &&
                  tailDragFitted.Z < -dragOnly.Z * 0.2);
            Check("the wind the run named is a wind the step reads as a head on the line of flight",
                  WindDrift.StepAccel(WindDrift.ToWorld(new D3(-5, 0, 0), flying).World, flying, flatDisc,
                      5.0, 0.053, area, 0.175, 1.0, 1.0, 1.0, WindDragShape.Shipped, out var headStep) &&
                  Near(headStep.Y, 0.0, 1e-9) && headStep.Dot(flying) < 0);

            // What the log says about the shape, so a run can see from its own lines which curve it
            // flew and whether that curve was measured yet.
            Check("the startup line says which shape ran, in words that name it",
                  WindResponse.Text(WindDragShape.Shipped).Contains("shipped shape") &&
                  WindResponse.Text(WindDragShape.Fitted).Contains("fitted shape") &&
                  WindResponse.Text(WindDragShape.Shipped) != WindResponse.Text(WindDragShape.Fitted));
            Check("and it says the anchors are provisional while the gate is unmet, naming the one that",
                  WindResponse.Text(WindDragShape.Fitted).Contains("provisional") &&
                  WindResponse.Provenance().Contains("0.35") &&
                  WindResponse.Provenance().Contains("gate"));
            Check("the anchor line lists every anchor speed, so a run sees the curve it is flying",
                  Count(WindResponse.AnchorLine(), "m/s: head") == WindResponse.AlongAnchorMps.Length &&
                  WindResponse.AnchorLine().Contains("head 0.35") && WindResponse.AnchorLine().Contains("tail 0.06"));
        }

        // ---- the wind's moment, walked onto the disc's attitude ---------------------------
        //
        // The third wind term and the one `WindDrift.cs` said it could not offer: the game scales its
        // pitching moment by the airspeed the wind changes, and a spinning disc answers that torque by
        // walking its axis. The rate is the law `analysis\tuned-physics\attitude-trails.md` measured
        // off the shipped game's own disc, and the direction is arithmetic on three signs - the moment
        // coefficient's, the torque's and the spin's - which is exactly the kind of thing a run in a
        // wind cannot tell you it got backwards except by landing a disc the wrong way.
        //
        // Everything here is the game's own frame and the game's own numbers: +Z along the aim, +X to
        // the thrower's right, +Y up, a right-hand backhand spin positive about the disc's axis, the
        // Captain of `analysis\flight-comparison\data\attitude-cap.csv` (0.21 m, 0.175 kg, jxy 0.00386,
        // jz 0.0077, 55 mph at 1118 rpm) and the moment coefficient its own curve capture recorded.

        private static void TheWindTurnsTheDiscOver()
        {
            var flat = new D3(0, 1, 0);
            double area = WindDrift.DiscArea(0.21);
            const double dia = 0.21, mass = 0.175;
            double iPrecess = WindLean.PrecessionInertiaKgM2(mass, 0.00386, 0.0077);
            double spin = DiscAttitude.ReleaseSpinRadPerSec(1118, false, false);
            double rad5 = 5 * Math.PI / 180.0;

            // The game reads the angle of attack as `Vector3.Angle(velocity, up) - 90`, so a disc
            // flying flat and descending 5 degrees reads +5 there, where the captured moment curve is
            // positive (curve-capture.csv: cm 0.0052289 at 0.0492 rad), and a disc flying flat and
            // climbing 5 degrees reads -5, where it is negative (-0.0009469 at -0.0092 rad).
            var descending = new D3(0, -Math.Sin(rad5), Math.Cos(rad5)).Times(24.6);
            var climbing = new D3(0, Math.Sin(rad5), Math.Cos(rad5)).Times(24.6);
            const double cmDown = 0.0052289106, cmUp = -0.0009468943;
            var head = new D3(0, 0, -5);
            var tail = new D3(0, 0, 5);

            Check("the denominator the law divides by is the mold's own inertia difference times its mass",
                  Near(iPrecess, (0.0077 - 0.00386) * 0.175, 1e-12) &&
                  WindLean.PrecessionInertiaKgM2(mass, 0.0077, 0.0077) == 0.0 &&
                  WindLean.PrecessionInertiaKgM2(0.0, 0.00386, 0.0077) == 0.0 &&
                  WindLean.PrecessionInertiaKgM2(mass, 0.0077, 0.00386) == 0.0);
            Check("twice that inertia walks the axis half as fast, which is what a heavier mold does",
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess, spin, 1.0, out var one) &&
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, 2.0 * iPrecess, spin, 1.0, out var twice) &&
                  Near(twice, one / 2.0, 1e-9));

            // The subtraction is the whole of the point: the path already flew the disc's own moment,
            // so the wind is asked for the difference between the moment at its airspeed and the moment
            // at the disc's speed, and calm air answers 0 rather than a turnover.
            Check("calm air accounts for no moment at all, so a simulated disc holds its path's attitude",
                  Near(WindLean.MomentDeltaNum(new D3(0, 0, 0), descending, cmDown, area, dia), 0.0, 1e-12) &&
                  !WindLean.LeanRateDegPerSec(new D3(0, 0, 0), descending, flat, cmDown, area, dia,
                                              iPrecess, spin, 1.0, out _));
            Check("a headwind's moment delta is the difference of the two squares of airspeed, read on the disc's own coefficient",
                  Near(WindLean.MomentDeltaNum(head, descending, cmDown, area, dia), 0.006056, 1e-6) &&
                  WindLean.MomentDeltaNum(tail, descending, cmDown, area, dia) < 0.0);
            Check("a wind straight across the line of flight changes no airspeed, so it walks no moment either",
                  Near(WindLean.MomentDeltaNum(new D3(5, 0, 0), descending, cmDown, area, dia), 0.0, 1e-12) &&
                  !WindLean.LeanRateDegPerSec(new D3(5, 0, 0), descending, flat, cmDown, area, dia,
                                              iPrecess, spin, 1.0, out _));
            Check("the wind's share of the calm moment is the ratio of those squares, which is what the startup line quotes",
                  Near(WindLean.MomentScale(24.6, -5.0), 0.4478, 1e-3) &&
                  Near(WindLean.MomentScale(24.6, -10.0), 0.9783, 1e-3) &&
                  Near(WindLean.MomentScale(24.6, 5.0), -0.3652, 1e-3) &&
                  WindLean.MomentScale(24.6, 0.0) == 0.0 &&
                  WindLean.MomentScale(0.0, -5.0) == 0.0);

            Check("a headwind walks a descending right-hand backhand disc toward hyzer, at the measured law's rate",
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess, spin, 1.0, out var hyzer) &&
                  Near(hyzer, 4.206, 0.02) && hyzer > 0.0);
            Check("a tailwind of the same speed takes the walk back the other way, because it lowers the airspeed",
                  WindLean.LeanRateDegPerSec(tail, descending, flat, cmDown, area, dia, iPrecess, spin, 1.0, out var back) &&
                  Near(back, -3.432, 0.02) && back < 0.0);
            Check("doubling the wind more than doubles the walk, because the moment goes with the square",
                  WindLean.LeanRateDegPerSec(new D3(0, 0, -10), descending, flat, cmDown, area, dia, iPrecess, spin, 1.0, out var strong) &&
                  strong > 2.0 * hyzer && Near(strong, 9.185, 0.02));
            Check("the coefficient's own sign decides which way the axis goes, so the turn half of a throw walks the other way",
                  WindLean.LeanRateDegPerSec(head, climbing, flat, cmUp, area, dia, iPrecess, spin, 1.0, out var turn) &&
                  turn < 0.0);
            Check("the fraction scales the walk, and 0 turns the attitude term off while the wind keeps moving the disc",
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess, spin, 0.5, out var half) &&
                  Near(half, hyzer / 2.0, 1e-9) &&
                  !WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess, spin, 0.0, out _));
            Check("a lefty and a forehand mirror the whole walk through the sign of their spin, and a lefty forehand is back where it started",
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess,
                      DiscAttitude.ReleaseSpinRadPerSec(1118, true, false), 1.0, out var lefty) &&
                  Near(lefty, -hyzer, 1e-9) &&
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess,
                      DiscAttitude.ReleaseSpinRadPerSec(1118, false, true), 1.0, out var forehand) &&
                  Near(forehand, -hyzer, 1e-9) &&
                  Near(DiscAttitude.ReleaseSpinRadPerSec(1118, true, true), spin, 1e-9));
            Check("a disc whose spin has bled away is not walked, because a gyroscopic axis answers with its spin",
                  !WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess,
                      WindLean.MinSpinRadPerSec * 0.5, 1.0, out _) &&
                  WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, iPrecess,
                      WindLean.MinSpinRadPerSec * 2.0, 1.0, out var slow) && slow > 0.0 &&
                  !WindLean.LeanRateDegPerSec(head, descending, flat, cmDown, area, dia, 0.0, spin, 1.0, out _));
            Check("a disc flying on its side has no axis across its flight line to roll, so nothing is invented for it",
                  !WindLean.LeanRateDegPerSec(new D3(0, -5, 0), new D3(0, 24.6, 0), flat, cmDown, area, dia,
                                              iPrecess, spin, 1.0, out _));
            Check("the rate ceiling holds a coefficient nobody measured from turning the disc onto its side",
                  WindLean.LeanRateDegPerSec(new D3(0, 0, -300), descending, flat, 10.0, area, dia, iPrecess, spin,
                      1.0, out var clamped) &&
                  Near(clamped, WindLean.MaxRateDegPerSec, 1e-9) &&
                  WindLean.MaxRateDegPerSec < DiscAttitude.MaxAttitudeRateRadPerSec * 180.0 / Math.PI);

            // The walk is put on the disc as a roll about the line of flight, which is the only
            // rotation that moves the axis the way a torque perpendicular to both does while leaving
            // the angle of attack - and so the coefficient the next frame reads - where it was.
            var walked = DiscAttitude.RotateAbout(flat, descending, hyzer);
            Check("put on the disc that way, the walk tips its top to the thrower's left: toward hyzer for a right-hand backhand throw",
                  walked.X < 0.0 &&
                  Near(DiscAttitude.AngleDeg(walked, descending), DiscAttitude.AngleDeg(flat, descending), 1e-6) &&
                  // The displacement of the axis is the roll angle less the small part the flight line
                  // takes off it - this disc's axis sits 5 degrees off perpendicular to its line of
                  // flight, which is the angle of attack - so it is read within a tenth of a degree
                  // rather than to the last digit.
                  Near(DiscAttitude.AngleDeg(walked, new D3(0, 1, 0)), hyzer, 0.05));
            var walkedBack = DiscAttitude.RotateAbout(flat, descending, back);
            Check("and the tailwind's walk tips it the other way, to the thrower's right",
                  walkedBack.X > 0.0);

            Check("a frame's walk adds to the lean the flight carries and the ceiling holds it there",
                  Near(WindLean.LeanAfter(0.0, 10.0, 0.5), 5.0, 1e-9) &&
                  Near(WindLean.LeanAfter(0.0, 1000.0, 1.0), WindLean.MaxLeanDeg, 1e-9) &&
                  Near(WindLean.LeanAfter(0.0, -1000.0, 1.0), -WindLean.MaxLeanDeg, 1e-9) &&
                  Near(WindLean.LeanAfter(0.0, 10.0, 0.0), 0.0, 1e-9));
            Check("a walk that reverses takes the lean back rather than piling it up in one direction",
                  Near(WindLean.LeanAfter(8.0, -4.0, 1.0), 4.0, 1e-9) &&
                  Near(WindLean.LeanAfter(-8.0, 4.0, 1.0), -4.0, 1e-9));
            Check("the lean is said in the thrower's words, which is what the handback line and the row print",
                  WindLean.LeanText(0.0).Contains("no wind lean") &&
                  WindLean.LeanText(12.0).Contains("toward hyzer") &&
                  WindLean.LeanText(-12.0).Contains("toward turn"));
            Check("a fraction of nothing is said as the attitude term being off rather than as the wind being off",
                  WindLean.FractionText(0.0).Contains("OFF") &&
                  WindLean.FractionText(1.0).Contains("whole") &&
                  WindLean.Text(0.0).Contains("OFF") &&
                  WindLean.Text(1.0).Contains("jz - jxy") &&
                  WindLean.Text(1.0).Contains(WindLean.Provenance().Substring(0, 20)));
            Check("and the startup line quotes the wind's share of the calm moment at each wind it can be thrown at",
                  WindLean.ScaleLine(24.6).Contains("-5 m/s: 0.45x of the calm moment") &&
                  WindLean.ScaleLine(24.6).Contains("5 m/s: -0.37x of the calm moment") &&
                  WindLean.ScaleLine(24.6).Contains("-10 m/s: 0.98x"));
            Check("the term says it is derived rather than thrown in a wind, so a log cannot read it as measured",
                  !WindLean.Measured && WindLean.Text(1.0).Contains("rather than measured in a wind"));
        }

        // ---- the disc's spin on a played-back path --------------------------------------
        //
        // A disc flying a Tech Disc path is held up: the game's aerodynamics are skipped for it and
        // SimulatedFlight writes its velocity and its rotation every frame. The rotation is the part
        // that says whether the disc reads as a disc in flight or as something tumbling, and it is
        // the state the game inherits the frame it takes the disc back - so it is measured here, with
        // doubles and no game, rather than by watching a drive roll over on the fairway.

        private static void TheDiscSpinOnAPath()
        {
            var up = new D3(0, 1, 0);                       // a level disc: its own axis is the world's up
            var drive = DiscAttitude.ReleaseSpinRadPerSec(1118, false, false);

            // The spin a disc flies with, in the units the game's own lines use.
            Check("a drive's release spin is the game's own conversion, launchRPM * 0.10472",
                  Near(drive, 1118 * 0.10472, 1e-9) && Near(drive, 117.1, 0.05));
            Check("and read back through the body it is the RPM that went in",
                  Near(DiscAttitude.RpmOf(DiscAttitude.SpinVector(up, drive), up), 1118, 0.5) &&
                  DiscAttitude.SpinText(drive) == "1118 rpm");
            Check("a lefty spins the other way round, and a lefty forehand spins it right again",
                  Near(DiscAttitude.ReleaseSpinRadPerSec(1118, true, false), -drive, 1e-9) &&
                  Near(DiscAttitude.ReleaseSpinRadPerSec(1118, true, true), drive, 1e-9) &&
                  DiscAttitude.SpinAlongAxis(DiscAttitude.SpinVector(up, drive), up) > 0);
            // Unity's maxAngularVelocity default is 7 rad/s, and a Rigidbody clamps what it
            // integrates at that ceiling - so a driven disc written with a drive's spin on a body
            // still on the default would carry 7 rad/s of a 117 rad/s spin and hold nothing up.
            // `DiscFlightBehaviour.Start` writes 99999; the player re-states that number.
            Check("the spin is far past the Rigidbody's own ceiling, which is why the game's is re-stated",
                  drive > 7.0 && Near(DiscAttitude.BodyMaxAngularVelocity, 99999f, 0.0));
            Check("and the ceiling on a written angular velocity sits above the fastest spin a throw asks for",
                  Near(DiscAttitude.MaxAngularVelocityRadPerSec, 220.0, 1e-12) &&
                  2000 * DiscAttitude.RadPerSecPerRpm < DiscAttitude.MaxAngularVelocityRadPerSec);

            // What the path player used to do, and why it tumbled the disc: read the turn the path's
            // quaternion samples reported since the last frame, divide it by the frame's time, write
            // that as the body's angular velocity. Those samples carry the disc's own spin, and a
            // disc spinning 18 times a second moves further than half a turn between samples tens of
            // milliseconds apart, so FlightRotation.Delta reports the aliased short way round - a
            // turn of up to 180 degrees about an axis that changes frame to frame.
            var aliased = new D3(0.7, 0.7, 0.14);
            double reported = 179.0 * Math.PI / 180.0 / 0.02;
            Check("a frame's aliased turn is a tumble at well over a hundred rad/s",
                  reported > 150.0 && reported > 50.0 * DiscAttitude.MaxAttitudeRateRadPerSec);
            Check("so the part of it along the disc's axis is dropped rather than written",
                  DiscAttitude.AttitudeRate(aliased, 179.0, 0.02, up, out var lean) &&
                  lean.Length <= DiscAttitude.MaxAttitudeRateRadPerSec + 1e-9 &&
                  Near(lean.Dot(up), 0.0, 1e-9));
            Check("a turn that is pure spin about the disc's own axis adds nothing at all",
                  !DiscAttitude.AttitudeRate(up, 120.0, 0.02, up, out _));
            Check("a lean across that axis is kept, at the rate the frame reported",
                  DiscAttitude.AttitudeRate(new D3(1, 0, 0), 3.0, 0.05, up, out var held) &&
                  Near(held.X, 3.0 * Math.PI / 180.0 / 0.05, 1e-9) && Near(held.Y, 0.0) && Near(held.Z, 0.0));
            Check("but a lean asked for faster than any disc leans is clamped rather than flown",
                  DiscAttitude.AttitudeRate(new D3(1, 0, 0), 10.0, 0.05, up, out var clamped) &&
                  Near(clamped.Length, DiscAttitude.MaxAttitudeRateRadPerSec, 1e-9));
            Check("no time, no axis and no turn are each no rate",
                  !DiscAttitude.AttitudeRate(new D3(1, 0, 0), 5.0, 0.0, up, out _) &&
                  !DiscAttitude.AttitudeRate(new D3(0, 0, 0), 5.0, 0.02, up, out _) &&
                  !DiscAttitude.AttitudeRate(new D3(1, 0, 0), 0.0, 0.02, up, out _));

            // The spin itself comes from the throw, bled at the rate the game bleeds it:
            // `AngularDragForce` does `Mathf.MoveTowards(vector.y, 0f, 0.02f)` once per 0.02 s step.
            Check("a flight starts on the release spin, whole",
                  Near(DiscAttitude.SpinRadPerSec(drive, 0.0), drive, 1e-9));
            Check("the bleed is the shipped step's own, one rad/s per second of flight",
                  Near(DiscAttitude.SpinBleedRadPerSec, 0.02 / 0.02, 1e-12) &&
                  Near(DiscAttitude.SpinRadPerSec(drive, 4.0), drive - 4.0, 1e-9) &&
                  DiscAttitude.SpinFraction(drive, DiscAttitude.SpinRadPerSec(drive, 4.0)) > 0.96);
            Check("and it never crosses zero or runs the other way",
                  DiscAttitude.SpinRadPerSec(drive, 10000.0) == 0.0 &&
                  Near(DiscAttitude.SpinRadPerSec(-drive, 4.0), -(drive - 4.0), 1e-9));

            // The state the game is handed at the ground: the angular velocity the last frame wrote.
            // What makes it a disc rather than a tumbling body is that the spin dominates what is
            // across it, because the axis a sideways torque moves is the axis of the angular
            // momentum and the tilt one impulse costs is that impulse over the spin.
            var handed = DiscAttitude.AngularVelocity(
                DiscAttitude.SpinVector(up, DiscAttitude.SpinRadPerSec(drive, 4.0)), lean);
            Check("what is handed back carries the disc's spin along its own axis",
                  Near(DiscAttitude.SpinAlongAxis(handed, up), drive - 4.0, 1e-9) &&
                  handed.Length <= DiscAttitude.MaxAngularVelocityRadPerSec + 1e-9);
            Check("so it points within a few degrees of the disc's own axis",
                  TiltDeg(handed, up) > 0.0 && TiltDeg(handed, up) < 5.0);
            Check("the same turn across the axis on a body with no spin points it straight at the torque",
                  TiltDeg(lean, up) > 89.0);
            Check("and one rad/s across the axis leans a drive's axis by a fraction of a degree",
                  Near(TiltDeg(DiscAttitude.AngularVelocity(DiscAttitude.SpinVector(up, drive), new D3(1, 0, 0)), up),
                       Math.Atan(1.0 / drive) * 180.0 / Math.PI, 1e-6) &&
                  TiltDeg(DiscAttitude.AngularVelocity(DiscAttitude.SpinVector(up, drive), new D3(1, 0, 0)), up) < 1.0);
            Check("a slow spin still holds itself up: an order of magnitude over the fastest lean",
                  DiscAttitude.ReleaseSpinRadPerSec(600, false, false) >
                      10.0 * DiscAttitude.MaxAttitudeRateRadPerSec);

            // Flown, not only sized: the game's `PitchingMoment` pushes a torque across the disc's
            // axis every physics step, and `AngularDragForce` damps whatever that produces by 5% per
            // step while bleeding the spin along the axis by 0.02 rad/s. With the spin a driven disc
            // now carries, the axis that torque can move is the axis of the angular momentum, so it
            // leans a little and is damped; with none of it - what the old path player handed back -
            // the same torque is all the body's angular velocity is made of, and the axis goes where
            // the torque points. One hundred 0.02 s steps of an impulse across the axis, the shipped
            // step's own two numbers on it.
            var axis = new D3(0, 1, 0);
            var across = new D3(1, 0, 0);
            double omegaSpin = drive, omegaAcross = 0.0, tip = 0.0;
            double omegaSpinAlone = 0.0, omegaAcrossAlone = 0.0, tipAlone = 0.0;
            for (int step = 1; step <= 100; step++)
            {
                omegaAcross = omegaAcross * 0.95 + 0.6;              // damped, as AngularDragForce damps
                omegaSpin = DiscAttitude.SpinRadPerSec(drive, step * 0.02);
                var spinning = DiscAttitude.AngularVelocity(DiscAttitude.SpinVector(axis, omegaSpin),
                                                        new D3(omegaAcross, 0, 0));
                tip = TiltDeg(spinning, axis);
                omegaAcrossAlone = omegaAcrossAlone * 0.95 + 0.6;
                omegaSpinAlone = 0.0;
                tipAlone = TiltDeg(new D3(omegaAcrossAlone, omegaSpinAlone, 0), axis);
            }
            Check("flown, the spin is still there after two seconds of the game's moment",
                  Near(omegaSpin, drive - 100 * 0.02, 1e-6) &&
                  DiscAttitude.SpinFraction(drive, omegaSpin) > 0.97);
            Check("and its axis leans only a few degrees, because the transverse part is damped",
                  omegaAcross < 12.5 && tip > 0.0 && tip < 8.0);
            Check("with no spin in the body the same torque points it at the torque",
                  tipAlone > 89.0);
            Check("so the axis a spinning disc keeps is the thing the handback is made of",
                  tip * 12.0 < tipAlone);
        }

        /// <summary>How far a body's angular velocity points away from the disc's own axis, in
        /// degrees. A small angle means the disc is spinning about its own axis, which is what lets a
        /// sideways torque lean that axis slowly instead of flipping the disc over.</summary>
        private static double TiltDeg(D3 w, D3 up)
        {
            double n = w.Length;
            if (n < 1e-9) return 0.0;
            double c = w.Dot(up.Normalized()) / n;
            if (c > 1.0) c = 1.0;
            if (c < -1.0) c = -1.0;
            return Math.Acos(c) * 180.0 / Math.PI;
        }

        private static bool HasNumber(Dictionary<string, object> o, string key, double want) =>
            MiniJson.TryDouble(o, key, out var v) && Near(v, want, 1e-6);

        // ---- the direction a path's disc faces, which is what a lean is made of ---------------
        //
        // A disc flying a path is leaned by the path, and the lean has to be read from somewhere. It
        // cannot be read from the turn between two of a path's attitude samples: on a drive those
        // samples sit 19 ms apart and the disc turns 129 degrees between them, which is past half a
        // circle, so the turn is the spin reported the short way round about an axis that moves with
        // the spin phase. What it can be read from is the direction each attitude carries as the
        // disc's face: a direction cannot be aliased, holds none of the spin, and turns only as the
        // disc leans. These checks build a trail the way a drive's comes back - a spin about the
        // disc's own axis with a lean riding on top of it - because that is the only way to tell the
        // two halves apart with numbers rather than by watching a drive roll on the fairway.

        /// <summary>An independent quaternion product, for building attitudes that the plugin's own
        /// arithmetic then reads. A check that made its inputs with the code it is checking would
        /// check nothing - which is how a wrong sign in `FlightRotation.Delta` would survive.</summary>
        private static void Qmul(double aw, double ax, double ay, double az,
                                 double bw, double bx, double by, double bz,
                                 out double w, out double x, out double y, out double z)
        {
            w = aw * bw - ax * bx - ay * by - az * bz;
            x = aw * bx + ax * bw + ay * bz - az * by;
            y = aw * by - ax * bz + ay * bw + az * bx;
            z = aw * bz + ax * by - ay * bx + az * bw;
        }

        /// <summary>A quaternion as an axis and an angle, written independently for the same
        /// reason.</summary>
        private static void QAxisAngle(double deg, double ax, double ay, double az,
                                       out double w, out double x, out double y, out double z)
        {
            var l = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (l < 1e-12) { w = 1; x = 0; y = 0; z = 0; return; }
            var half = deg * Math.PI / 180.0 / 2.0;
            var s = Math.Sin(half) / l;
            w = Math.Cos(half); x = ax * s; y = ay * s; z = az * s;
        }

        /// <summary>A vector turned about an axis, once more independently: the expectation every
        /// normal below is measured against.</summary>
        private static D3 TurnOf(D3 v, D3 axis, double deg)
        {
            var k = axis.Normalized();
            var rad = deg * Math.PI / 180.0;
            var c = Math.Cos(rad);
            var s = Math.Sin(rad);
            return v.Times(c).Plus(k.Cross(v).Times(s)).Plus(k.Times(k.Dot(v) * (1.0 - c)));
        }

        private static string Numbers(List<double> v) =>
            "[" + string.Join(",", v.Select(d => d.ToString("0.000000", CultureInfo.InvariantCulture))) + "]";

        /// <summary>A trail of attitudes: the disc spinning `spinDeg` between samples about its own
        /// local +z and leaning `leanDeg` between samples about the simulation's north, which is the
        /// shape of a drive's - a spin in the disc's frame with the throw's lean in the world's.</summary>
        private static string TrailJson(int samples, double spinDeg, double leanDeg, double stepSec)
        {
            var w = new List<double>(); var x = new List<double>();
            var y = new List<double>(); var z = new List<double>();
            var t = new List<double>();
            var p = new List<string>();
            for (var i = 0; i < samples; i++)
            {
                QAxisAngle(spinDeg * i, 0, 0, 1, out var sw, out var sx, out var sy, out var sz);
                QAxisAngle(leanDeg * i, 1, 0, 0, out var lw, out var lx, out var ly, out var lz);
                Qmul(lw, lx, ly, lz, sw, sx, sy, sz, out var qw, out var qx, out var qy, out var qz);
                t.Add(i * stepSec); w.Add(qw); x.Add(qx); y.Add(qy); z.Add(qz);
                // Somewhere along a line, so the path is a flight rather than a disc hovering: the
                // attitudes are what is under check here, and the reader wants positions with them.
                p.Add("[" + (i * 3.0).ToString("0.000", CultureInfo.InvariantCulture) + ",0,0]");
            }
            return "{\"t\":" + Numbers(t) + ",\"p\":[" + string.Join(",", p) + "]," +
                   "\"qw\":" + Numbers(w) + ",\"qx\":" + Numbers(x) +
                   ",\"qy\":" + Numbers(y) + ",\"qz\":" + Numbers(z) + "}";
        }

        private static void TheDiscsFaceNormalOnAPath()
        {
            // A drive's spacing and a drive's spin, over ten samples: 129 degrees of spin between
            // each pair, one degree of lean.
            var json = TrailJson(10, 129.0, 1.0, 0.019);
            var path = FlightPath.Parse(json, out var why);
            Check("a drive's attitude trail reads as a path", path != null);
            CheckLine("with no reason given", why ?? "", "");
            Check("and its spin is the turn past half a circle that a frame cannot be given",
                  FlightRotation.Delta(path.Qw[1], path.Qx[1], path.Qy[1], path.Qz[1],
                                       path.Qw[0], path.Qx[0], path.Qy[0], path.Qz[0],
                                       out _, out _, out _, out var oneDeg) &&
                  Near(Math.Abs(oneDeg), 129, 0.5));

            // The axis, read off the trail rather than assumed: the direction the turns agree on is
            // the disc's own, and on a trail this shape it is the simulator's local up.
            Check("the disc's face is read off the trail as its own axis",
                  path != null && Near(path.AxisX, 0, 0.02) && Near(path.AxisY, 0, 0.02) &&
                  Near(path.AxisZ, 1, 0.02));
            Check("and the trail agrees on that axis to a degree",
                  path.AxisSpreadDeg < 1.0 && path.AxisOffLocalUpDeg < 1.0 &&
                  path.AxisNote.Contains("agree"));

            // The face normal, sample by sample, against the lean and nothing else: the expectation
            // is the release normal turned by the lean the trail has reached.
            var worst = 0.0;
            for (var i = 0; i < path.Count; i++)
            {
                path.SampleNormalAt(path.T[i], out var nx, out var ny, out var nz);
                var want = TurnOf(new D3(0, 0, 1), new D3(1, 0, 0), 1.0 * i);
                worst = Math.Max(worst, DiscAttitude.AngleDeg(new D3(nx, ny, nz), want));
            }
            Check("the face normal is the lean alone, with none of the spin in it",
                  worst < 0.5);
            Check("so it turns about a degree between samples where the attitude turns 129",
                  path.SampleNormalAt(0.0, out var ax0, out var ay0, out var az0) &&
                  path.SampleNormalAt(0.019, out var bx0, out var by0, out var bz0) &&
                  DiscAttitude.AngleDeg(new D3(ax0, ay0, az0), new D3(bx0, by0, bz0)) < 2.0);
            Check("and it is a direction rather than a pose, so it is unit length",
                  Near(ax0 * ax0 + ay0 * ay0 + az0 * az0, 1, 1e-9));

            // A trail with too little spin to read an axis off, which is a putt's or a slow throw's:
            // the axis is the simulator's local up, said as a refusal rather than a guess.
            var slow = FlightPath.Parse(TrailJson(8, 20.0, 1.0, 0.019), out _);
            Check("a trail that turns 20 degrees between samples is not read for an axis",
                  slow != null && Near(slow.AxisX, 0) && Near(slow.AxisY, 0) && Near(slow.AxisZ, 1) &&
                  slow.AxisNote.Contains("too little"));

            var none = FlightPath.Parse("{\"t\":[0,1],\"p\":[[0,0,0],[10,0,0]]}", out _);
            Check("a path with no attitudes asks for no lean",
                  none != null && !none.SampleNormalAt(0.5, out _, out _, out _));

            // The change of attitude, held to what it has to be: a direction carried by the release
            // attitude and then turned by the change since it comes out the direction the later
            // attitude carries. This is the invariant that pins the four terms of Delta's product -
            // flip one sign and the change is reported about an axis up to 175 degrees off the axis
            // the two attitudes really differ by, while its size stays inside 5 degrees.
            foreach (var p in new[] { new[] { 0.0, 20.0, 40.0 }, new[] { 45.0, 90.0, 120.0 },
                                      new[] { 30.0, 150.0, 260.0 } })
            {
                QAxisAngle(p[0], 0, 0, 1, out var rw, out var rx, out var ry, out var rz);
                QAxisAngle(p[1], 1, 0, 0, out var tw, out var tx, out var ty, out var tz);
                Qmul(tw, tx, ty, tz, rw, rx, ry, rz, out var qw, out var qx, out var qy, out var qz);
                var worstPair = 0.0;
                foreach (var v in new[] { new D3(1, 0, 0), new D3(0, 1, 0), new D3(0.4, -0.2, 0.9) })
                {
                    FlightRotation.ApplyUnit(rw, rx, ry, rz, v.X, v.Y, v.Z, out var c1, out var c2, out var c3);
                    FlightRotation.ApplyUnit(qw, qx, qy, qz, v.X, v.Y, v.Z, out var d1, out var d2, out var d3);
                    double o1, o2, o3;
                    if (FlightRotation.Delta(qw, qx, qy, qz, rw, rx, ry, rz,
                                             out var ka, out var kb, out var kc, out var kdeg))
                    {
                        QAxisAngle(kdeg, ka, kb, kc, out var kw, out var kx, out var ky, out var kz);
                        FlightRotation.ApplyUnit(kw, kx, ky, kz, c1, c2, c3, out o1, out o2, out o3);
                    }
                    else { o1 = c1; o2 = c2; o3 = c3; }
                    worstPair = Math.Max(worstPair, DiscAttitude.AngleDeg(new D3(o1, o2, o3),
                                                                          new D3(d1, d2, d3)));
                }
                Check($"the change of attitude carries a direction the way the attitude itself does " +
                      $"(release {p[0]:0} deg, turn {p[1]:0} deg)", worstPair < 1e-9);
            }

            // The same invariant as one hand-worked pair, so a failure says the arithmetic rather
            // than a loop: 90 degrees about the simulator's up, then 90 about its north, is a
            // 120 degree turn about (1,1,1), and the change between the two is the 90 about north.
            Check("the change between two tilted attitudes is the turn between them",
                  FlightRotation.Delta(0.5, 0.5, 0.5, 0.5, Math.Cos(Math.PI / 4), 0,
                                       Math.Sin(Math.PI / 4), 0,
                                       out var hx, out var hy, out var hz, out var hdeg) &&
                  Near(hx, 1, 1e-6) && Near(hy, 0, 1e-6) && Near(hz, 0, 1e-6) && Near(hdeg, 90, 1e-6));

            // The lean as a turn of a direction: the shortest turn between two normals, which is
            // what a disc's hyzer and nose are, and nothing of the spin in it.
            var level = new D3(0, 0, 1);
            var hyzered = TurnOf(level, new D3(0, 0, 1), -35.0);
            var nosed = TurnOf(hyzered, new D3(1, 0, 0), 8.0);
            Check("a turn between two face normals is the shortest one, about an axis across both",
                  DiscAttitude.NormalTurn(level, nosed, out var la, out var ldeg) &&
                  Near(ldeg, DiscAttitude.AngleDeg(level, nosed), 1e-9) &&
                  Near(la.Dot(level), 0, 1e-9) && Near(la.Dot(nosed), 0, 1e-9));
            Check("and turning one normal by it lands it exactly on the other",
                  DiscAttitude.AngleDeg(DiscAttitude.RotateAbout(level, la, ldeg), nosed) < 1e-9);
            Check("a disc spun about its own axis leans nowhere, so its normal asks for no turn",
                  !DiscAttitude.NormalTurn(level, DiscAttitude.RotateAbout(level, level, 129.0),
                                           out _, out _));
            Check("and a normal turned by its own axis is that normal still",
                  DiscAttitude.AngleDeg(DiscAttitude.RotateAbout(nosed, nosed, 129.0), nosed) < 1e-9);
            Check("a normal opposite another has no shortest turn to guess",
                  !DiscAttitude.NormalTurn(level, new D3(0, 0, -1), out _, out _));

            // The wobble, in one frame's arithmetic. PhysX turns a body by the angular velocity it
            // is given, so a lean written beside a spin is turned about an axis tilted lean-over-spin
            // off the disc's own, and the 134 degrees of a 20 ms step take the disc's axis around that cone.
            // The ceiling on the lean is 3 rad/s against a drive's 117 rad/s of spin.
            var drive = DiscAttitude.ReleaseSpinRadPerSec(1118, false, false);
            var mixed = DiscAttitude.AngularVelocity(DiscAttitude.SpinVector(level, drive),
                                                     new D3(DiscAttitude.MaxAttitudeRateRadPerSec, 0, 0));
            var swept = DiscAttitude.RotateAbout(level, mixed, mixed.Length * 0.02 * 180.0 / Math.PI);
            Check("a lean written beside the spin swings the disc's own axis, which is the wobble",
                  DiscAttitude.AngleDeg(swept, level) > 1.5 && DiscAttitude.AngleDeg(swept, level) < 5.0);
            Check("so it is the axis the disc is held on that a step is turned about, not the sum",
                  DiscAttitude.AngleDeg(
                      DiscAttitude.RotateAbout(level, DiscAttitude.SpinVector(level, drive),
                                               drive * 0.02 * 180.0 / Math.PI), level) < 1e-9);
            Check("and a lean rate is still said, for what the game is handed at the ground",
                  DiscAttitude.NormalTurn(level, nosed, out var handAxis, out var handDeg) &&
                  DiscAttitude.AttitudeRate(handAxis, handDeg, 0.02, nosed, out var handRate) &&
                  handRate.Length <= DiscAttitude.MaxAttitudeRateRadPerSec + 1e-9 &&
                  Near(handRate.Dot(nosed), 0, 1e-9));

            // What the measured paths ask for, so the ceiling above is known to be generous: the
            // fastest turn between two samples of any of the sixty paths under
            // analysis\flight-comparison\data, read as a lean, is half a degree over a 19 ms sample -
            // 26 degrees a second, against the 172 degrees a second a frame is allowed to move the
            // disc's axis. A path that asked for more than the ceiling would be a broken path, and
            // the flight says so in its handback line.
            Check("a measured path's fastest lean is inside the ceiling a frame is allowed",
                  0.5 * Math.PI / 180.0 / 0.019 < DiscAttitude.MaxAttitudeRateRadPerSec);
            Check("and the ceiling is seven times what any measured path asked for",
                  3.0 / (0.5 / 0.019 * Math.PI / 180.0) > 6.0);
        }

        // ---- the driving range: one huge flat field, no wind ---------------------------
        //
        // The course the engines are tested on. What is checked here is the course as a fact: one
        // height, one surface, one calm, nothing in the way, and no boundary - the things that make
        // a flight at the range comparable with a flight the tune was fitted against.

        private static void TheDrivingRangeCourse()
        {
            Check("the course is the Driving Range, under one id",
                  DrivingRange.DisplayName == "Driving Range" &&
                  DrivingRange.LayoutId == "driving_range" &&
                  DrivingRange.CalmLayoutDisplayName == "No wind" &&
                  DrivingRange.SoloCourseId == "driving_range");
            Check("and it carries a CourseID no shipped layout holds, so it cannot shadow a real course",
                  DrivingRange.CourseIdValue == 90);

            // The field.
            Check("the field is huge: 3 km across, past the basket it throws at",
                  DrivingRange.FieldSpanM == 3000f);
            Check("a Plane primitive is 10 m at scale 1, so the field's scale is the span over 10",
                  DrivingRange.PlanePrimitiveM == 10f &&
                  Near(DrivingRange.PlaneScaleFor(3000f), 300f, 1e-4) &&
                  Near(DrivingRange.PlaneScaleFor(10f), 1f, 1e-4));
            Check("the field's own object has one name, so the clearing rule can keep the plane it made",
                  DrivingRange.FieldObjectName == "TechDisc Driving Range Field" &&
                  !DrivingRange.IsTargetName(DrivingRange.FieldObjectName));
            Check("a field with no span is no plane, and a negative span is none too",
                  DrivingRange.PlaneScaleFor(0f) == 0f && DrivingRange.PlaneScaleFor(-5f) == 0f);
            Check("the field is put on the layer the game's own ground checks ask for",
                  DrivingRange.GroundLayerName == "Terrain");
            Check("and it is painted, not a white sheet, so a field reads as a field",
                  DrivingRange.FieldR > 0f && DrivingRange.FieldG > 0f && DrivingRange.FieldB > 0f);

            // Perfectly flat: one height, chosen from what is measurable, never a NaN.
            Check("the ground under the tee is the field's height, so the pad the disc leaves sits on it",
                  DrivingRange.PickFieldHeight(3.5f, 9f, 0f) == 3.5f);
            Check("with nothing under the tee, the ground under the basket is next",
                  DrivingRange.PickFieldHeight(float.NaN, 9f, 0f) == 9f);
            Check("and with neither, the terrain's own pivot, which is a height the game can stand on",
                  DrivingRange.PickFieldHeight(float.NaN, float.NaN, 2f) == 2f);
            Check("an unusable height is refused: NaN and infinity are not heights",
                  !DrivingRange.IsUsableHeight(float.NaN) && !DrivingRange.IsUsableHeight(float.NegativeInfinity) &&
                  DrivingRange.IsUsableHeight(0f) && DrivingRange.IsUsableHeight(-12f));
            Check("when nothing is usable the field is at 0, not at NaN - a plane at NaN is no ground",
                  DrivingRange.PickFieldHeight(float.NaN, float.NaN, float.NaN) == 0f);
            Check("the heightmap's own units: 5 m above the pivot on a 10 m terrain is 0.5",
                  Near(DrivingRange.NormalizedHeightFor(5f, 0f, 10f), 0.5f, 1e-5));
            Check("a height below the terrain reads 0 and above it reads 1, which is what a heightmap holds",
                  DrivingRange.NormalizedHeightFor(-3f, 0f, 10f) == 0f &&
                  DrivingRange.NormalizedHeightFor(30f, 0f, 10f) == 1f);
            Check("a terrain of no height answers 0 rather than dividing by zero",
                  DrivingRange.NormalizedHeightFor(5f, 0f, 0f) == 0f &&
                  DrivingRange.NormalizedHeightFor(5f, 0f, -1f) == 0f);

            // No wind, by the course itself rather than by a patch.
            Check("the course's own weather is Calm at 0 m/s",
                  DrivingRange.ConditionName == "Calm" && DrivingRange.ConditionWindSpeed == 0f &&
                  DrivingRange.ConditionId == "driving_range_calm");
            Check("a condition of 0 m/s is calm whatever its id, and a windy one is not",
                  DrivingRange.IsCalmCondition("something_else", 0f) &&
                  !DrivingRange.IsCalmCondition("something_else", 3.2f));
            Check("the range's own condition id is calm even if a number were written on it",
                  DrivingRange.IsCalmCondition("driving_range_calm", 4f));
            Check("the calm sentence names the hole as the calm thing, and leaves NoWind and WindOverride alone",
                  Has(DrivingRange.WindSentence(), "the hole is calm") &&
                  Has(DrivingRange.WindSentence(), "Debug.NoWind") &&
                  Has(DrivingRange.WindSentence(), "Debug.WindOverride") &&
                  Has(DrivingRange.WindSentence(), "0.0 m/s"));

            // The target a thousand metres out, so a hole is a dozen throws and not two.
            Check("the basket goes a thousand metres out, which is thousands of feet",
                  DrivingRange.TargetDistanceM == 1000f &&
                  DrivingRange.MetresToFeet(DrivingRange.TargetDistanceM) == 3281);
            Check("it goes down the line the hole already throws at, not somewhere new",
                  Near(DrivingRange.TargetPositionFor(0f, 0f, 0f, 90f)[0], 0f, 1e-3) &&
                  Near(DrivingRange.TargetPositionFor(0f, 0f, 0f, 90f)[1], 1000f, 1e-2) &&
                  Near(DrivingRange.TargetPositionFor(10f, 20f, 110f, 20f)[0], 1010f, 1e-2) &&
                  Near(DrivingRange.TargetPositionFor(10f, 20f, 110f, 20f)[1], 20f, 1e-2));
            Check("a basket on the tee gives no direction, and straight ahead is then north",
                  Near(DrivingRange.TargetPositionFor(5f, 5f, 5f, 5f)[0], 5f, 1e-3) &&
                  Near(DrivingRange.TargetPositionFor(5f, 5f, 5f, 5f)[1], 1005f, 1e-2));
            Check("the card's own length says the distance the basket was put at",
                  DrivingRange.CourseLengthM == 1000);

            // Nothing in the way. The rule is what an object *is*, because Canon Park's swingset,
            // river and rocks are on `Default` - the layer the player and the disc are on - and a
            // layer list left them standing.
            Check("the play area is the tee-to-target line thickened by half a kilometre",
                  DrivingRange.ClearRadiusM == 500f);
            Check("a point on the line is inside it, however far down the line",
                  DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 0f, 0f) &&
                  DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 0f, 500f) &&
                  DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 0f, 1000f));
            Check("wide of the line is inside up to the radius and outside past it",
                  DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 400f, 500f) &&
                  !DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 600f, 500f));
            Check("the area ends at the ends of the line, not beyond them",
                  DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 0f, -300f) &&
                  !DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 0f, -700f) &&
                  !DrivingRange.InsidePlayArea(0f, 0f, 0f, 1000f, 0f, 1700f));
            Check("the distance to the line is the perpendicular distance beside it",
                  Near(DrivingRange.DistanceToSegmentM(300f, 500f, 0f, 0f, 0f, 1000f), 300f, 1e-3) &&
                  Near(DrivingRange.DistanceToSegmentM(300f, -400f, 0f, 0f, 0f, 1000f), 500f, 1e-3));
            Check("a line of no length is a point, which is what a basket on the tee would make",
                  Near(DrivingRange.DistanceToSegmentM(3f, 4f, 0f, 0f, 0f, 0f), 5f, 1e-3));

            Check("a basket, a chain, a tee pad or a pin is the target by its name",
                  DrivingRange.IsTargetName("Basket 1") && DrivingRange.IsTargetName("Chains") &&
                  DrivingRange.IsTargetName("TeePad_Bronze") && DrivingRange.IsTargetName("Pin 2") &&
                  DrivingRange.IsTargetName("Outer Chains") && DrivingRange.IsTargetName("tee_sign_gold"));
            Check("and the word has to be the whole word, because the scene's names are compound: a pine " +
                  "is not a pin, a spine is not a pin, and Canon Park's `BasketBall` is a basketball " +
                  "court whose backboard and fence were kept by a substring match on `basket`",
                  !DrivingRange.IsTargetName("Pine Tree") && !DrivingRange.IsTargetName("Spine Marker") &&
                  !DrivingRange.IsTargetName("BasketBall") && !DrivingRange.IsTargetName("OuterChains") &&
                  !DrivingRange.IsTargetName("BasketballHoop") && !DrivingRange.IsTargetName("") &&
                  !DrivingRange.IsTargetName("Rocks/Cliffs"));

            Check("the player, the disc, the basket and the tee pad are kept with everything hung off them",
                  Keeps(Node(drawers: 37, colliders: 6, nearest: 0f, actor: "PlayerBehaviour"),
                       DrivingRange.Clearance.KeepSubtree) &&
                  Keeps(Node(drawers: 3, colliders: 1, nearest: 0f, actor: "BasketBehaviour"),
                       DrivingRange.Clearance.KeepSubtree) &&
                  Keeps(Node(drawers: 1, colliders: 1, nearest: 0f, actor: "TeePadBehaviour"),
                       DrivingRange.Clearance.KeepSubtree));
            Check("a group that only holds an actor somewhere below it keeps itself and has its children " +
                  "judged - this is Canon Park's `Course Manager`, a thousand renderers of scenery with " +
                  "the tee pads and baskets of every hole inside it, and keeping its subtree on the " +
                  "strength of one `TeePadBehaviour` left a fence in the play area",
                  Keeps(Node(drawers: 1015, colliders: 891, nearest: 0f, below: true),
                       DrivingRange.Clearance.KeepSelf) &&
                  Keeps(Node(drawers: 26, colliders: 24, nearest: 0f, below: true),
                       DrivingRange.Clearance.KeepSelf));
            Check("the game's own interface stays: canvas pixels are not scenery",
                  Keeps(Node(canvas: 40, drawers: 0, nearest: 0f), DrivingRange.Clearance.KeepSubtree));
            Check("an object that draws nothing and blocks nothing is left alone",
                  Keeps(Node(nearest: 0f), DrivingRange.Clearance.KeepSubtree));
            Check("the logic that runs a round stays as itself while its children are judged - that node " +
                  "holds the field's plane and the borrowed hole's scenery together",
                  Keeps(Node(drawers: 1015, colliders: 891, nearest: 0f, logic: "CourseManager"),
                       DrivingRange.Clearance.KeepSelf));
            Check("scenery in the play area goes, whatever layer it is on - the swingset, the rocks, " +
                  "the river and the tree colliders are all of this shape",
                  Keeps(Node(drawers: 26, colliders: 24, nearest: 12f), DrivingRange.Clearance.Clear) &&
                  Keeps(Node(drawers: 478, colliders: 248, nearest: 0f), DrivingRange.Clearance.Clear) &&
                  Keeps(Node(drawers: 3, colliders: 6, nearest: 40f), DrivingRange.Clearance.Clear) &&
                  Keeps(Node(drawers: 0, colliders: 1584, nearest: 30f), DrivingRange.Clearance.Clear));
            Check("what is past the play area is background and stays standing",
                  Keeps(Node(drawers: 86, colliders: 86, nearest: 784f), DrivingRange.Clearance.KeepSubtree) &&
                  Keeps(Node(drawers: 50, colliders: 50, nearest: 913f), DrivingRange.Clearance.KeepSubtree));
            Check("an object that cannot be measured is treated as being in the way, not as background",
                  Keeps(Node(drawers: 4, colliders: 0, nearest: 0f), DrivingRange.Clearance.Clear));
            Check("the field's own plane keeps itself",
                  Keeps(Node(drawers: 1, colliders: 1, nearest: 0f, field: true),
                       DrivingRange.Clearance.KeepSubtree));
            Check("the reasons a thing stayed are said in words the log prints",
                  Has(DrivingRange.ReasonFor(Node(drawers: 86, nearest: 784f),
                                             DrivingRange.Clearance.KeepSubtree), "background") &&
                  Has(DrivingRange.ReasonFor(Node(canvas: 40, nearest: 0f),
                                             DrivingRange.Clearance.KeepSubtree), "interface") &&
                  Has(DrivingRange.ReasonFor(Node(drawers: 1015, colliders: 891, nearest: 0f,
                                                  logic: "CourseManager"),
                                             DrivingRange.Clearance.KeepSelf), "CourseManager") &&
                  Has(DrivingRange.ReasonFor(Node(drawers: 1015, colliders: 891, nearest: 0f, below: true),
                                             DrivingRange.Clearance.KeepSelf), "children") &&
                  DrivingRange.ReasonFor(Node(drawers: 26, nearest: 12f), DrivingRange.Clearance.Clear) == null);
            Check("the field's paint is looked for in a material that says ground, fairway first",
                  Has(string.Join(",", DrivingRange.FieldMaterialWords), "grass") &&
                  Has(string.Join(",", DrivingRange.FieldMaterialWords), "fairway") &&
                  DrivingRange.FieldMaterialWords[0] == "fairway");
            Check("and where the course has nothing to lend, the field is painted here: mown stripes " +
                  "8 m across, tiled so one repeat of the texture covers 64 m of ground",
                  DrivingRange.FieldTexturePixels == 8 &&
                  DrivingRange.FieldStripeM == 8f &&
                  Near(DrivingRange.FieldTextureTilingFor(3000f), 46.875f, 1e-3) &&
                  Near(DrivingRange.FieldTextureTilingFor(64f), 1f, 1e-4) &&
                  DrivingRange.FieldStripeR < DrivingRange.FieldR &&
                  DrivingRange.FieldStripeG < DrivingRange.FieldG);
            Check("and the field is matte, because a glossy plane mirrors the sky: measured, the cloud " +
                  "deck read as pale lines drawn across the field and the horizon had no ground in it",
                  DrivingRange.FieldSmoothness == 0f);
            Check("and a deck is not a field: the tee pad's own material says grass and is wooden " +
                  "planking, which is what striped the plane like a boardwalk",
                  Has(string.Join(",", DrivingRange.FieldMaterialRejects), "tee") &&
                  Has(string.Join(",", DrivingRange.FieldMaterialRejects), "wood") &&
                  Has(string.Join(",", DrivingRange.FieldMaterialRejects), "pad"));
            Check("the cleared sentence says what stays, in the same words the log uses",
                  Has(DrivingRange.ClearedSentence(), "nothing in the way") &&
                  Has(DrivingRange.ClearedSentence(), "the basket and its chains") &&
                  Has(DrivingRange.ClearedSentence(), "whatever layer it is on"));

            // Which layout lends the scene, and which scenes this build can load at all.
            Check("three course scenes ship with this build, Canon Park first",
                  DrivingRange.BuiltInCourseScenes.Length == 3 &&
                  DrivingRange.BuiltInCourseScenes[0] == "Canon_Park" &&
                  DrivingRange.SceneIsBuiltIn("Nothern Pine"));
            Check("a scene that is not one of them cannot be played offline",
                  !DrivingRange.SceneIsBuiltIn("Minoka_Springs") && !DrivingRange.SceneIsBuiltIn(""));
            var ids = new[] { "minoka_bronze", "canon_bronze", "maple_hill" };
            var names = new[] { "Minoka Springs", "Canon Park", "Maple Hill" };
            var scenes = new[] { "Minoka_Springs", "Canon_Park", "MapleHill_Unified" };
            Check("with no key asking for one, the base is a layout whose scene this build can load",
                  DrivingRange.ChooseBase(ids, names, scenes, "") == 1);
            Check("and a key naming a layout loosely picks that layout, not the preferred one",
                  DrivingRange.ChooseBase(ids, names, scenes, "maple") == 2 &&
                  DrivingRange.ChooseBase(ids, names, scenes, "Minoka Springs") == 0);
            Check("a base layout named after its asset file still names the layout",
                  DrivingRange.BaseMatches("Canon_Bronze_CourseLayout.asset", "canon_bronze") &&
                  DrivingRange.BaseMatches("Canon_Bronze_CourseLayout", "Canon Park") == false &&
                  DrivingRange.BaseMatches("Canon_Bronze_CourseLayout", "canon_bronze"));
            Check("a base layout named as the scene it loads names the layout too",
                  DrivingRange.ChooseBase(ids, names, scenes, "Canon_Park") == 1);
            Check("a name of one or two letters is refused, because it is inside every layout",
                  !DrivingRange.BaseMatches("c", "canon_bronze") && !DrivingRange.BaseMatches("ca", "canon_bronze") &&
                  DrivingRange.BaseMatches("can", "canon_bronze"));
            Check("a key that names nothing is refused rather than settling on a course nobody chose",
                  DrivingRange.ChooseBase(ids, names, scenes, "nowhere") == -1);
            Check("nothing loaded is no base at all, which is what makes the offer wait",
                  DrivingRange.ChooseBase(new string[0], new string[0], new string[0], "") == -1);
            Check("a build whose scenes are none of these still gets a base, and says which",
                  DrivingRange.ChooseBase(new[] { "x" }, new[] { "X" }, new[] { "Elsewhere" }, "") == 0);

            Check("the range layout is recognised by its id, loosely",
                  DrivingRange.IsRangeLayout("driving_range", "Whatever") &&
                  DrivingRange.IsRangeLayout("Driving Range", ""));
            Check("and a course that is not the range is not read as it",
                  !DrivingRange.IsRangeLayout("canon_bronze", "Canon Park") &&
                  !DrivingRange.IsRangeLayout(null, null));

            // What the log and the panel say, because a session's holes being flat fields is the
            // wrong conclusion if the key that made them that way went unsaid.
            Check("off says plainly that nothing is offered and no hole is changed",
                  Has(DrivingRange.StartupText(false, false, ""), "DRIVING RANGE OFF") &&
                  Has(DrivingRange.StartupText(false, false, ""), "no course card is added"));
            Check("offered says it is a course card and not a switch on other holes",
                  Has(DrivingRange.StartupText(true, false, ""), "DRIVING RANGE OFFERED") &&
                  Has(DrivingRange.StartupText(true, false, ""), "not a switch on your"));
            Check("and the harness switch says the loaded hole is the field, whatever course it is",
                  Has(DrivingRange.StartupText(false, true, ""), "DRIVING RANGE ON THIS HOLE") &&
                  Has(DrivingRange.StartupText(false, true, ""), "Debug.DrivingRangeOnHole"));
            Check("the startup sentence carries the flat field, the calm and the distance out together",
                  Has(DrivingRange.StartupText(true, false, ""), "3000 m across") &&
                  Has(DrivingRange.StartupText(true, false, ""), "Calm 0.0 m/s") &&
                  Has(DrivingRange.StartupText(true, false, ""), "3281 ft"));
            Check("a base layout named in the config is said as the reason the scene is that one",
                  Has(DrivingRange.StartupText(true, false, "Maple"), "TechDisc.DrivingRangeBaseLayout") &&
                  Has(DrivingRange.StartupText(true, false, "Maple"), "Maple"));
            Check("the panel's sentence says which of the two switches is on",
                  Has(DrivingRange.PanelSentence(true, false, ""), "card is added") &&
                  Has(DrivingRange.PanelSentence(false, true, ""), "Debug.DrivingRangeOnHole is on") &&
                  Has(DrivingRange.PanelSentence(false, false, ""), "No Driving Range card is added"));
            Check("and the panel names the base layout the file holds",
                  Has(DrivingRange.PanelSentence(true, false, "canon"), "TechDisc.DrivingRangeBaseLayout: canon"));
            Check("the stages read as what a session reached",
                  DrivingRange.StageText(DrivingRange.Stage.Off, "") ==
                      "no driving range: nothing offered and no hole made into a field" &&
                  Has(DrivingRange.StageText(DrivingRange.Stage.Offered, ""), "no range hole loaded yet") &&
                  Has(DrivingRange.StageText(DrivingRange.Stage.Played, "Canon_Park"), "scene Canon_Park") &&
                  Has(DrivingRange.StageText(DrivingRange.Stage.ForcedOnHole, ""), "the loaded hole is the driving range"));
            Check("the terrain sentence names all three reads the field answers",
                  Has(DrivingRange.TerrainSentence(), "Terrain.SampleHeight") &&
                  Has(DrivingRange.TerrainSentence(), "TerrainData.GetInterpolatedHeight") &&
                  Has(DrivingRange.TerrainSentence(), "SurfaceMapper.GetMainTexture"));
            Check("and it says the terrain is off as paint, which is the hillside under a plane",
                  Has(DrivingRange.TerrainSentence(), "as paint") &&
                  Has(DrivingRange.TerrainSentence(), "shows the terrain through it"));
            Check("the course's own description says flat field and no wind",
                  Has(DrivingRange.Description, "flat field") && Has(DrivingRange.Description, "no wind"));
        }

        // ---- the layouts of the range, and the air over each of them -------------------
        //
        // The course is offered in several layouts and the other options carry wind. What is held
        // here is that they are one field with different air and nothing else moving: ids that
        // cannot collide, speeds inside the range a `CourseCondition` can hold, wind named in the
        // words the game itself writes for that speed, and an answer to "which layout is this hole
        // flown at" that comes from the round first and from the config key only where the round
        // named nothing - because a flight read against a wind nobody chose is the mistake these
        // hold against.

        /// The shipped naming rule for a wind speed, copied from
        /// `_sandbox\decomp2\all\Dgm\CourseCondition.cs:26` (`UpdateWindName`). The check below
        /// holds each layout's wind name to it, so a layout cannot put a number on a hole and a
        /// different word beside it.
        private static string ShippedWindNameFor(float speed)
        {
            if (speed < 7f)
            {
                if (speed < 3f) return "Calm";
                return speed < 5f ? "Light Breeze" : "Gentle breeze ";
            }
            return speed < 10f ? "Moderate Breeze" : "Strong Breeze";
        }

        private static void TheDrivingRangeLayoutsAndTheirWind()
        {
            var o = DrivingRange.LayoutOptions;
            Check("the course is offered in several layouts, and the calm field is the first of them",
                  o.Length == 4 && DrivingRange.DefaultLayoutIndex == 0 &&
                  o[0].LayoutId == DrivingRange.LayoutId &&
                  o[0].DisplayName == DrivingRange.CalmLayoutDisplayName &&
                  o[0].ConditionId == DrivingRange.ConditionId &&
                  o[0].ConditionName == DrivingRange.ConditionName &&
                  o[0].WindSpeed == DrivingRange.ConditionWindSpeed &&
                  DrivingRange.LayoutAt(0).LayoutId == DrivingRange.LayoutId);
            Check("an index out of range answers the calm field, not nothing",
                  DrivingRange.LayoutAt(-1).WindSpeed == 0f &&
                  DrivingRange.LayoutAt(o.Length + 4).WindSpeed == 0f &&
                  DrivingRange.WindText(-1) == DrivingRange.WindText(0));

            // The ids and names a course list and a look-up read.
            var ids = new string[o.Length];
            var cids = new string[o.Length];
            var names = new string[o.Length];
            for (int i = 0; i < o.Length; i++) { ids[i] = o[i].LayoutId; cids[i] = o[i].ConditionId; names[i] = o[i].DisplayName; }
            Check("every layout is the range's own, by an id a hand-written file can carry",
                  o[1].LayoutId == "driving_range_light" && o[2].LayoutId == "driving_range_moderate" &&
                  o[3].LayoutId == "driving_range_strong" &&
                  DrivingRange.IsRangeCondition("driving_range_wind_light") &&
                  DrivingRange.IsRangeCondition("driving_range_wind_moderate") &&
                  DrivingRange.IsRangeCondition("driving_range_wind_strong") &&
                  !DrivingRange.IsRangeCondition("gentle_breeze") &&
                  DrivingRange.ConditionIndexOf("driving_range_calm") == 0 &&
                  DrivingRange.ConditionIndexOf("gentle_breeze") == -1);
            Check("no two layouts share an id, a condition id or a card name",
                  Distinct(ids) && Distinct(cids) && Distinct(names));
            Check("and each box names its wind and nothing else, in words a shipped layout box holds",
                  names[0] == "No wind" && names[1] == "Light wind" &&
                  names[2] == "Moderate wind" && names[3] == "Strong wind" &&
                  names.All(n => n.Length <= 14));

            // The air, which is the only thing between them.
            Check("the first layout is still and the rest blow, more and more of it",
                  !DrivingRange.WindFlies(0) && DrivingRange.WindFlies(1) && DrivingRange.WindFlies(2) &&
                  DrivingRange.WindFlies(3) &&
                  o[1].WindSpeed < o[2].WindSpeed && o[2].WindSpeed < o[3].WindSpeed);
            Check("the winds are the speeds the game itself names - the words on the layout are the " +
                  "words UpdateWindName writes for that number",
                  o[1].ConditionWindName == ShippedWindNameFor(o[1].WindSpeed) &&
                  o[2].ConditionWindName == ShippedWindNameFor(o[2].WindSpeed) &&
                  o[3].ConditionWindName == ShippedWindNameFor(o[3].WindSpeed) &&
                  o[1].ConditionName == "Light Breeze" && o[2].ConditionName == "Moderate Breeze" &&
                  o[3].ConditionName == "Strong Breeze" &&
                  Near(o[1].WindSpeed, 4.0f, 1e-4) && Near(o[2].WindSpeed, 8.0f, 1e-4) &&
                  Near(o[3].WindSpeed, 12.0f, 1e-4));
            Check("and each speed is inside the range a CourseCondition holds, so the slider cannot be written out",
                  o.All(x => x.WindSpeed >= 0f && x.WindSpeed <= 25f));
            Check("the mph beside it is the label's own conversion, so two numbers are not two winds",
                  Near((float)DrivingRange.WindMph(0f), 0f, 1e-4) &&
                  Near((float)DrivingRange.WindMph(4f), 8.95f, 0.02f) &&
                  Near((float)DrivingRange.WindMph(12f), 26.84f, 0.02f));
            Check("a wind is said the way the HUD and the log say it, and the calm as no wind",
                  DrivingRange.WindText(2) == "Moderate Breeze 8.0 m/s" &&
                  DrivingRange.FieldAirText(0) == "no wind" &&
                  DrivingRange.FieldAirText(3) == DrivingRange.WindText(3));
            Check("the card's slider rises with the wind, on the same field",
                  o[0].Difficulty < o[1].Difficulty && o[1].Difficulty < o[2].Difficulty &&
                  o[2].Difficulty < o[3].Difficulty && o.All(x => x.Difficulty >= 1 && x.Difficulty <= 5) &&
                  o[0].Difficulty == DrivingRange.Difficulty);
            Check("every layout's card text is its wind and nothing beside it - the box clips a " +
                  "longer line, and the speed is said where it is read from",
                  o.All(x => x.Description == x.DisplayName) &&
                  o[0].Description == "No wind" && o[3].Description == "Strong wind" &&
                  Has(DrivingRange.ConditionDescriptorFor(2), "8.0 m/s"));
            Check("and each weather record says its own speed, and a wind's says that the hole - " +
                  "not a patch in front of the sample - blows it",
                  o.All(x => Has(x.ConditionDescriptor, "windSpeed")) &&
                  DrivingRange.ConditionDescriptorFor(0) == DrivingRange.ConditionDescriptor &&
                  Has(DrivingRange.ConditionDescriptorFor(0), "windSpeed 0") &&
                  System.Linq.Enumerable.Skip(o, 1).All(x => Has(x.ConditionDescriptor, "GetWindAtPos") &&
                                                             Has(x.ConditionDescriptor, "Debug.WindOverride")) &&
                  DrivingRange.ConditionDescriptorFor(2) == o[2].ConditionDescriptor &&
                  Has(DrivingRange.ConditionDescriptorFor(3), "12.0 m/s") &&
                  Has(DrivingRange.ConditionDescriptorFor(1), "4.0 m/s"));
            Check("the course's own line names the layouts and the field they share",
                  Has(DrivingRange.CourseDescription, "flat field") &&
                  Has(DrivingRange.CourseDescription, o.Length + " layouts") &&
                  Has(DrivingRange.CourseDescription, DrivingRange.WindText(3)) &&
                  Has(DrivingRange.CourseDescription, "calm layout"));
            Check("the list of them names all four winds in order",
                  Has(DrivingRange.LayoutListText(), DrivingRange.WindText(0)) &&
                  Has(DrivingRange.LayoutListText(), DrivingRange.WindText(1)) &&
                  Has(DrivingRange.LayoutListText(), DrivingRange.WindText(2)) &&
                  Has(DrivingRange.LayoutListText(), DrivingRange.WindText(3)) &&
                  DrivingRange.LayoutListText().Split(',').Length == o.Length);

            // Which layout a record or a key is.
            Check("a layout record is read back as the layout it is, by id and by card name",
                  DrivingRange.LayoutIndexOf("driving_range", "Whatever") == 0 &&
                  DrivingRange.LayoutIndexOf("driving_range_moderate", "") == 2 &&
                  DrivingRange.LayoutIndexOf("x", "Light wind") == 1 &&
                  DrivingRange.LayoutIndexOf("x", "Driving Range Light Breeze") == 1 &&
                  DrivingRange.LayoutIndexOf("canon_bronze", "Canon Park") == -1 &&
                  DrivingRange.LayoutIndexOf(null, null) == -1);
            Check("a name that only begins Driving Range is the course, and is the calm field",
                  DrivingRange.IsRangeLayoutName("Driving Range Windy") &&
                  !DrivingRange.IsRangeLayoutName("Canon Park") &&
                  DrivingRange.IsRangeLayout("driving_range_windy", "Driving Range Windy") &&
                  DrivingRange.LayoutIndexOf("driving_range_windy", "Driving Range Windy") == -1);
            Check("a config key names a layout loosely, by id, by card name or by the wind",
                  DrivingRange.LayoutIndexFromKey("") == -1 &&
                  DrivingRange.LayoutIndexFromKey("calm") == 0 &&
                  DrivingRange.LayoutIndexFromKey("light") == 1 &&
                  DrivingRange.LayoutIndexFromKey("moderate") == 2 &&
                  DrivingRange.LayoutIndexFromKey("strong") == 3 &&
                  DrivingRange.LayoutIndexFromKey("strong breeze") == 3 &&
                  DrivingRange.LayoutIndexFromKey("DRIVING_RANGE_STRONG") == 3 &&
                  DrivingRange.LayoutIndexFromKey("Driving Range Moderate Breeze") == 2 &&
                  DrivingRange.LayoutIndexFromKey("Light wind") == 1 &&
                  DrivingRange.LayoutIndexFromKey("No wind") == 0);
            Check("and a loose word settles on the first layout it reaches, not on a coin toss",
                  DrivingRange.LayoutIndexFromKey("breeze") == 1 &&
                  DrivingRange.LayoutIndexFromKey("wind") == 1 &&
                  DrivingRange.LayoutIndexFromKey("range") == 0);
            Check("a word that names no layout is refused rather than flown in some wind",
                  DrivingRange.LayoutIndexFromKey("hurricane") == -1 &&
                  DrivingRange.LayoutIndexFromKey("canon") == -1);

            // Where the field's air comes from.
            Check("the layout being played decides the air, over any key in the file",
                  DrivingRange.WeatherLayoutIndex(3, "light") == 3 &&
                  DrivingRange.WeatherLayoutIndex(1, "strong") == 1 &&
                  DrivingRange.WeatherLayoutIndex(2, "") == 2);
            Check("a key decides only where the round named no layout",
                  DrivingRange.WeatherLayoutIndex(-1, "strong") == 3 &&
                  DrivingRange.WeatherLayoutIndex(-1, "moderate") == 2);
            Check("and with neither, the calm field every measurement here was thrown on",
                  DrivingRange.WeatherLayoutIndex(-1, "") == DrivingRange.DefaultLayoutIndex &&
                  DrivingRange.WeatherLayoutIndex(-1, "hurricane") == DrivingRange.DefaultLayoutIndex);
            Check("the reason says which of the three it was, in words a log line can be read from",
                  Has(DrivingRange.WeatherLayoutReason(2, "light"), "the layout this round is played at") &&
                  Has(DrivingRange.WeatherLayoutReason(2, "light"), o[2].DisplayName) &&
                  Has(DrivingRange.WeatherLayoutReason(-1, "strong"), "TechDisc.DrivingRangeLayout") &&
                  Has(DrivingRange.WeatherLayoutReason(-1, "strong"), "no layout of the range was named") &&
                  Has(DrivingRange.WeatherLayoutReason(-1, ""), "nothing named a layout") &&
                  Has(DrivingRange.WeatherLayoutReason(-1, "hurricane"), "the calm one"));

            // What a wind's sentence says, and what it must not say.
            Check("the calm sentence is still the calm sentence: the hole is the calm thing",
                  Has(DrivingRange.WindSentence(), "the hole is calm") &&
                  Has(DrivingRange.WindSentence(), "Debug.NoWind") &&
                  Has(DrivingRange.WindSentence(0), "0.0 m/s"));
            Check("a wind's sentence says the layout's own condition, the mph the HUD prints, and " +
                  "that the gust is what makes two throws differ",
                  Has(DrivingRange.WindSentence(3), "Strong Breeze 12.0 m/s") &&
                  Has(DrivingRange.WindSentence(3), "26.8 mph") &&
                  Has(DrivingRange.WindSentence(3), "GetWindAtPos") &&
                  Has(DrivingRange.WindSentence(3), "WeatherManager") &&
                  Has(DrivingRange.WindSentence(3), "not one flight") &&
                  Has(DrivingRange.WindSentence(3), "Debug.WindOverride") &&
                  Has(DrivingRange.WindSentence(3), "0.56"));
            Check("and it does not promise a still hole on a windy layout",
                  !DrivingRange.WindSentence(2).Contains("the hole is calm"));
            Check("the wind line over the tee is the band the shipped step prints, not the layout's average",
                  DrivingRange.HudWindBandText(0) == "0 - 0 mph" &&
                  DrivingRange.HudWindBandText(1) == "4 - 9 mph" &&
                  DrivingRange.HudWindBandText(2) == "9 - 18 mph" &&
                  DrivingRange.HudWindBandText(3) == "13 - 27 mph" &&
                  Has(DrivingRange.WindSentence(3), "13 - 27 mph") &&
                  Has(DrivingRange.WindSentence(3), "26.8 mph as its average"));
            Check("the startup line says the layouts are offered and which key names one",
                  Has(DrivingRange.StartupText(true, false, ""), o.Length + " layouts") &&
                  Has(DrivingRange.StartupText(true, false, ""), DrivingRange.WindText(1)) &&
                  Has(DrivingRange.StartupText(true, false, ""), "TechDisc.DrivingRangeLayout") &&
                  Has(DrivingRange.StartupText(true, true, ""), "TechDisc.DrivingRangeLayout") &&
                  Has(DrivingRange.StartupText(true, false, ""), "calm field every measurement"));
            Check("a layout named in the config is said as the air a hole without one flies in",
                  Has(DrivingRange.StartupText(true, false, "", "moderate"), "Moderate Breeze 8.0 m/s") &&
                  Has(DrivingRange.StartupText(true, false, "", "moderate"), o[2].DisplayName) &&
                  Has(DrivingRange.PanelSentence(true, false, "", "light"), "Light Breeze 4.0 m/s"));
            Check("and a hole made into a field by the harness key is said as flown in that layout, " +
                  "not in the calm it did not pick",
                  Has(DrivingRange.StartupText(true, true, "", "strong"), "Strong Breeze 12.0 m/s") &&
                  !Has(DrivingRange.StartupText(true, true, "", "strong"), "the hole is calm") &&
                  Has(DrivingRange.StartupText(true, true, "", ""), "the hole is calm") &&
                  Has(DrivingRange.StartupText(true, true, "", ""), "Calm 0.0 m/s"));
            Check("and a key naming none of them is said as naming none, with the calm field named",
                  Has(DrivingRange.StartupText(true, false, "", "hurricane"), "none of the layouts") &&
                  Has(DrivingRange.StartupText(true, false, "", "hurricane"), "Calm 0.0 m/s") &&
                  Has(DrivingRange.PanelSentence(true, false, "", "hurricane"),
                      "none of the " + o.Length + " layouts") &&
                  Has(DrivingRange.PanelSentence(true, false, "", "hurricane"), "flown in Calm 0.0 m/s"));
            Check("the panel's sentence says the card is offered in layouts, and still says a card " +
                  "is added only when the switch is on",
                  Has(DrivingRange.PanelSentence(true, false, ""), o.Length + " layouts") &&
                  Has(DrivingRange.PanelSentence(false, false, ""), "No Driving Range card is added") &&
                  !Has(DrivingRange.PanelSentence(false, false, ""), "layouts over one flat field"));
            Check("the stage lines say the air the field is flown in, not always the calm",
                  Has(DrivingRange.StageText(DrivingRange.Stage.Played, "Canon_Park", 3),
                      "Strong Breeze 12.0 m/s") &&
                  DrivingRange.StageText(DrivingRange.Stage.Played, "", 0).Contains("no wind") &&
                  DrivingRange.StageText(DrivingRange.Stage.Played, "", 2).Contains("Moderate Breeze 8.0 m/s") &&
                  Has(DrivingRange.StageText(DrivingRange.Stage.ForcedOnHole, "", 1),
                      "the loaded hole is the driving range") &&
                  Has(DrivingRange.StageText(DrivingRange.Stage.ForcedOnHole, "", 1), "Light Breeze 4.0 m/s") &&
                  Has(DrivingRange.StageText(DrivingRange.Stage.Offered, ""), "no range hole loaded yet") &&
                  DrivingRange.StageText(DrivingRange.Stage.Played, "") ==
                      DrivingRange.StageText(DrivingRange.Stage.Played, "", DrivingRange.DefaultLayoutIndex));

            // A round that carries one of this course's winds says which layout it plays.
            var wind = new DrivingRange.CourseReadings
            {
                Scene = "Canon_Park",
                Condition = "driving_range_wind_strong at 12.0 m/s",
                ConditionIsRangeWind = true,
                RangeLayoutIndex = 3,
                RangeLayout = "driving_range_strong (Strong wind)",
                RangeLayoutWind = DrivingRange.WindText(3),
            };
            Check("a round carrying the course's own wind is read as the range without a layout on it",
                  wind.SaysRange && !wind.ConditionIsCalm &&
                  Has(wind.NamedBy(), "the round's weather, which is this course's own") &&
                  Has(wind.NamedBy(), DrivingRange.WindText(3)) &&
                  Has(wind.Explain(), "the range's own layout driving_range_strong"));
            Check("a reading that named nothing still says so, layout included",
                  Has(DrivingRange.CourseReadings.Nothing("Canon_Park").Explain(),
                      "the range's own layout nothing") &&
                  DrivingRange.CourseReadings.Nothing("Canon_Park").RangeLayoutIndex == -1 &&
                  DrivingRange.CourseReadings.Nothing("Canon_Park").NamedBy() == "nothing");
            Check("and the calm weather is named as calmly as it always was",
                  new DrivingRange.CourseReadings { ConditionIsCalm = true }.NamedBy() ==
                      "the round's calm weather");
        }

        /// Whether every entry of a list is different from every other - the check an id list needs,
        /// because two layouts sharing an id is a course list where one card overwrites another.
        private static bool Distinct(string[] a)
        {
            for (int i = 0; i < a.Length; i++)
                for (int j = i + 1; j < a.Length; j++)
                    if (a[i] == a[j]) return false;
            return true;
        }

        // ---- what the game says the round is playing -----------------------------------
        //
        // The field is built on what the round says it is playing, and a picked card built no
        // field at all when the one place the mod asked said nothing: `RoundProperties.layout` is
        // empty on a solo round and the scene's authored layout is the borrowed course. So each
        // place the game says its course is one reading, and `Explain` is what a log line carries
        // when the field was not built - the difference between a course that does nothing and a
        // course that says why it did nothing.

        private static void WhatTheRoundSaysItIsPlaying()
        {
            var none = DrivingRange.CourseReadings.Nothing("Canon_Park");
            Check("a hole whose round answered nothing is not read as the range",
                  !none.SaysRange);
            Check("and the emptiness is said place by place, which is what a log has to carry",
                  Has(none.Explain(), "scene Canon_Park") &&
                  Has(none.Explain(), "the round's own layout nothing") &&
                  Has(none.Explain(), "the offline round's layout nothing") &&
                  Has(none.Explain(), "the solo course nothing") &&
                  Has(none.Explain(), "the layout the game is set to play nothing") &&
                  Has(none.Explain(), "the course screen nothing") &&
                  Has(none.Explain(), "the round's weather nothing"));
            Check("and the two things a field needs to exist are said too: a round and a course manager",
                  Has(none.Explain(), "the round is nothing") &&
                  Has(none.Explain(), "the course manager none"));

            var soloRound = new DrivingRange.CourseReadings { RoundKind = "SoloRoundManager", ManagerFound = true };
            Check("which round manager the game built is said, because it decides which readings can hold anything",
                  Has(soloRound.Explain(), "the round is SoloRoundManager") &&
                  Has(soloRound.Explain(), "the course manager in the scene") &&
                  !soloRound.SaysRange);
            Check("nothing naming it is nothing, not a course someone has to guess at",
                  none.NamedBy() == "nothing");

            var canon = new DrivingRange.CourseReadings
            {
                Scene = "Canon_Park",
                RoundLayout = "canon_bronze (Canon Park)",
                OfflineLayout = "canon_bronze (Canon Park)",
                SoloCourse = "canon_solo (Canon Park)",
                LayoutToPlay = "canon_bronze (Canon Park)",
                CourseIntro = "canon_bronze (Canon Park)",
                Condition = "gentle_breeze at 5.0 m/s"
            };
            Check("a round naming the borrowed course in every place is not the range",
                  !canon.SaysRange);
            Check("and what it answered is readable in full, so the reason is in the log",
                  Has(canon.Explain(), "canon_bronze (Canon Park)") &&
                  Has(canon.Explain(), "gentle_breeze at 5.0 m/s") &&
                  Has(canon.Explain(), "scene Canon_Park"));

            var viaRound = new DrivingRange.CourseReadings
            { RoundLayout = "driving_range (Driving Range)", RoundLayoutIsRange = true };
            Check("the round's own layout naming the range is enough, and says it was the one",
                  viaRound.SaysRange && viaRound.NamedBy() == "the round's own layout");

            var viaOffline = new DrivingRange.CourseReadings
            { OfflineLayout = "driving_range (Driving Range)", OfflineLayoutIsRange = true };
            Check("the layout an offline round was built from is enough, because that is the card pressed",
                  viaOffline.SaysRange && viaOffline.NamedBy() == "the offline round's layout");

            var viaSolo = new DrivingRange.CourseReadings
            { SoloCourse = "driving_range (Driving Range)", SoloCourseIsRange = true };
            Check("the solo course a solo round was built from is enough, because such a round carries no layout",
                  viaSolo.SaysRange && viaSolo.NamedBy() == "the solo course the round was built from");

            var viaIntro = new DrivingRange.CourseReadings
            { CourseIntro = "driving_range (Driving Range)", CourseIntroIsRange = true };
            Check("the course screen that loaded the hole is enough, because that screen loads the scene",
                  viaIntro.SaysRange && viaIntro.NamedBy() == "the course screen that loaded this hole");

            var viaCalm = new DrivingRange.CourseReadings
            { Condition = "driving_range_calm at 0.0 m/s", ConditionIsCalm = true };
            Check("the round carrying this course's own calm is enough",
                  viaCalm.SaysRange && viaCalm.NamedBy() == "the round's calm weather");

            var two = new DrivingRange.CourseReadings { SoloCourseIsRange = true, CourseIntroIsRange = true };
            Check("two readings naming it are said as both, so the log does not claim a single cause",
                  two.SaysRange &&
                  two.NamedBy() == "the solo course the round was built from, the course screen that loaded this hole");

            Check("a solo course is the range by its id, loosely, and by the name its card shows",
                  DrivingRange.IsRangeCourse("driving_range", "Solo") &&
                  DrivingRange.IsRangeCourse("Driving Range", "Whatever the list shows") &&
                  !DrivingRange.IsRangeCourse("canon_solo", "Canon Park") &&
                  !DrivingRange.IsRangeCourse(null, null));

            Check("the startup sentence says the course is read from every place the game says it",
                  Has(DrivingRange.StartupText(true, false, ""), "every place the game says it") &&
                  Has(DrivingRange.StartupText(true, false, ""), "left alone with what it said in the log"));
        }

        /// A `DrivingRange.WorldNode` shaped by hand: the rule reads these numbers and nothing else,
        /// so the scene's whole tree is not needed to check what it answers.
        private static DrivingRange.WorldNode Node(
            int drawers = 0, int canvas = 0, int colliders = 0, float nearest = 0f,
            string actor = null, string logic = null, bool below = false, bool field = false,
            string name = null)
        {
            var n = new DrivingRange.WorldNode();
            n.Name = name ?? "thing";
            n.Drawers = drawers;
            n.CanvasDrawers = canvas;
            n.Colliders = colliders;
            n.NearestM = nearest;
            n.CarriesActor = actor != null;
            n.ActorName = actor;
            n.CarriesLogic = logic != null;
            n.LogicName = logic;
            n.HoldsActorBelow = below && actor == null;
            n.IsFieldObject = field;
            n.IsTargetName = DrivingRange.IsTargetName(name);
            return n;
        }

        private static bool Keeps(DrivingRange.WorldNode n, DrivingRange.Clearance want)
        {
            return DrivingRange.Decide(in n) == want;
        }

        // ---- the measurement script's rows ----------------------------------------------
        //
        // One row is one throw of a sweep: the release numbers, the wind over it, the disc it is
        // thrown with and the engine that flies it. A sweep of discs, winds and engines is written as
        // rows in one file and flown in one session, so the row's format is the whole of the run's
        // setup and every mistake in it is a measurement that says something else. That is why it is
        // checked here rather than flown.

        private static void TheMeasurementScriptRows()
        {
            Check("a row carries thirteen named columns and needs nine of them",
                  MeasurementRow.Columns.Length == 13 &&
                  MeasurementRow.MinColumns == 9 && MeasurementRow.MaxColumns == 13 &&
                  MeasurementRow.Columns[0] == "seq" && MeasurementRow.Columns[2] == "mode" &&
                  MeasurementRow.Columns[6] == "noseDeg" && MeasurementRow.Columns[7] == "launchDeg" &&
                  MeasurementRow.Columns[8] == "aimOffsetDeg" &&
                  MeasurementRow.Columns[9] == "flightNumbers" && MeasurementRow.Columns[10] == "wind" &&
                  MeasurementRow.Columns[11] == "mold" && MeasurementRow.Columns[12] == "engine");

            Check("the header line of a file is not a row, nor is a comment or a blank line",
                  !MeasurementRow.IsRowLine("seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg") &&
                  !MeasurementRow.IsRowLine("# a row of the sweep") && !MeasurementRow.IsRowLine("   ") &&
                  !MeasurementRow.IsRowLine(null));
            Check("a row is a row because its first column is a sequence number",
                  MeasurementRow.IsRowLine("1,W-C-B,game,55,1117.6,0,-3,5,0"));

            MeasurementRow r;
            string why;

            // The throw this repo's sweep is thrown with: 55 mph, 0 hyzer, 5 degrees of launch, and
            // nose up 3 - which in the game's own sign, the sign of the `launch:` line, is -3.
            Check("a nine-column row parses, with the release the sweep throws",
                  MeasurementRow.TryParse("1,W-C-B,game,55,1117.6,0,-3,5,0", 1, out r, out why) && why == null &&
                  r.Seq == 1 && r.Id == "W-C-B" && r.Mode == "game" &&
                  Near(r.Mph, 55, 1e-9) && Near(r.Rpm, 1117.6, 1e-6) &&
                  r.Hyzer == 0 && r.Nose == -3 && r.Launch == 5 && r.Offset == 0);
            Check("and its four optional columns come back empty, which means leave that alone",
                  r.Numbers == "" && r.Wind == "" && r.Mold == "" && r.Engine == "" &&
                  !r.HasWind && !r.HasMold && !r.HasEngine);
            Check("a row of the wrong sequence number is simply not the row being asked for",
                  !MeasurementRow.TryParse("1,W-C-B,game,55,1117.6,0,-3,5,0", 2, out r, out why) && why == null);
            Check("a row missing a required column is said, with the count it holds",
                  !MeasurementRow.TryParse("1,W-C-B,game,55,1117.6,0,-3,5", 1, out r, out why) &&
                  why != null && why.Contains("8 columns") && why.Contains("9"));
            Check("a line whose first column is not a number is said, and is not a row at all",
                  !MeasurementRow.TryParse("seq,id,mode,game,55,0,0,0,0", 1, out r, out why) &&
                  why != null && why.Contains("sequence number") && !MeasurementRow.IsRowLine("seq,id,mode,game,55,0,0,0,0"));
            Check("a column written empty is the default named in the file, not a NaN",
                  MeasurementRow.TryParse("1,d,game,,0,0,0,,0", 1, out r, out why) &&
                  Near(r.Mph, 55) && r.Rpm == 0 &&
                  r.Hyzer == 0 && r.Nose == 0 && Near(r.Launch, 8) && r.Offset == 0);
            Check("and the spin a row names none of is the speed welded to the game's own rpm per mph",
                  Near(MeasurementRow.RpmPerMph, 20.32, 1e-9) &&
                  MeasurementRow.TryParse("1,d,game,60,,0,0,5,0", 1, out r, out why) &&
                  Near(r.Rpm, 60 * 20.32, 1e-6));
            Check("mode is sim only when the row says sim, in any case; anything else is the game's flight",
                  MeasurementRow.TryParse("1,d,SIM,55,0,0,0,5,0", 1, out r, out why) && r.Mode == "sim" &&
                  MeasurementRow.TryParse("1,d,game,55,0,0,0,5,0", 1, out r, out why) && r.Mode == "game" &&
                  MeasurementRow.TryParse("1,d,,55,0,0,0,5,0", 1, out r, out why) && r.Mode == "game" &&
                  MeasurementRow.TryParse("1,d,putt,55,0,0,0,5,0", 1, out r, out why) && r.Mode == "game");

            // The four optional columns, which are what turn a file of release numbers into a table
            // of discs, winds and engines.
            Check("a full row names its numbers, its wind, its disc and its engine",
                  MeasurementRow.TryParse("1,W-T-D,game,55,1117.6,0,-3,5,0,13/5/-2/175,0/3.1296/0,Captain,TunedBaseGameEngine",
                                          1, out r, out why) && why == null &&
                  r.Numbers == "13/5/-2/175" && r.Wind == "0/3.1296/0" && r.Mold == "Captain" &&
                  r.Engine == "TunedBaseGameEngine" && r.HasWind && r.HasMold && r.HasEngine);
            Check("a wind column of zeros is a named still air, which is not the same as no column",
                  MeasurementRow.TryParse("1,W-C-B,game,55,1117.6,0,-3,5,0,,0/0/0", 1, out r, out why) &&
                  r.HasWind && r.Wind == "0/0/0" &&
                  MeasurementRow.TryParse("1,W-C-B,game,55,1117.6,0,-3,5,0,,", 1, out r, out why) && !r.HasWind);
            Check("a column written as spaces is an empty column, not a name of spaces",
                  MeasurementRow.TryParse("1,W-C-B,game,55,1117.6,0,-3,5,0, ,  ,  ,  ", 1, out r, out why) &&
                  r.Numbers == "" && !r.HasWind && !r.HasMold && !r.HasEngine);
            Check("what a row carries past its last column is said rather than read",
                  r.WhyNotUsable(13) == null &&
                  MeasurementRow.TryParse("1,X,game,55,1117.6,0,-3,5,0,13/5/-2/175,0/0/0,Captain,base,extra", 1, out r, out why) &&
                  r.Engine == "base" && r.WhyNotUsable(14) != null &&
                  r.WhyNotUsable(14).Contains("14 columns") && r.WhyNotUsable(14).Contains("at most 13"));

            // The engine column is read by the same reading as the config key it moves, so a row can
            // only name an engine the panel lists.
            Check("the three engines a sweep puts side by side are read from a row's engine column",
                  FlightRule.TryParseOption("TechDiscWithWind", out var td) && td == FlightEngineOption.TechDiscWithWind &&
                  FlightRule.TryParseOption("BaseGameEngine", out var b) && b == FlightEngineOption.BaseGameEngine &&
                  FlightRule.TryParseOption("TunedBaseGameEngine", out var t) && t == FlightEngineOption.TunedBaseGameEngine);
            Check("and loosely, the way the panel writes them: tech disc with wind, base, tuned",
                  FlightRule.TryParseOption("Tech disc with wind", out td) && FlightRule.Key(td) == "TechDiscWithWind" &&
                  FlightRule.TryParseOption("base", out b) && FlightRule.Key(b) == "BaseGameEngine" &&
                  FlightRule.TryParseOption("Tuned", out t) && FlightRule.Key(t) == "TunedBaseGameEngine");
            Check("an engine column that names none of the five is refused, and a bare 'tech disc' means the no-wind option",
                  !FlightRule.TryParseOption("windy", out b) && !FlightRule.TryParseOption("", out b) &&
                  !FlightRule.TryParseOption("simulated", out b) &&
                  FlightRule.TryParseOption("Tech disc", out t) && t == FlightEngineOption.TechDiscNoWind);
            Check("and the option the column moves is what the telemetry row writes back",
                  FlightRule.TryParseOption("TunedBaseGameEngine", out t) &&
                  FlightRule.Key(t) == "TunedBaseGameEngine" &&
                  FlightRule.KindOf(t) == FlightEngineKind.TunedGameEngine &&
                  FlightRule.TryParseOption("base", out b) &&
                  FlightRule.KindOf(b) == FlightEngineKind.GameUnmodified &&
                  FlightRule.TryParseOption("with wind", out td) &&
                  FlightRule.KindOf(td) == FlightEngineKind.SimulatedPath);
            Check("a sim row and the with-wind option are the two halves of one throw",
                  MeasurementRow.TryParse("1,W-T-C,sim,55,1117.6,0,-3,5,0,,0/0/0,Captain,with wind", 1, out r, out why) &&
                  r.Mode == "sim" && FlightRule.TryParseOption(r.Engine, out td) &&
                  FlightRule.KindOf(td) == FlightEngineKind.SimulatedPath &&
                  FlightRule.WindFlies(td, false));
            Check("while a game row on the same wind asks no wind term of its own - the game's own " +
                  "aerodynamics are handed the wind the harness answers",
                  MeasurementRow.TryParse("1,W-T-B,game,55,1117.6,0,-3,5,0,,0/0/0,Captain,base", 1, out r, out why) &&
                  r.Mode == "game" && FlightRule.TryParseOption(r.Engine, out b) &&
                  FlightRule.KindOf(b) == FlightEngineKind.GameUnmodified && !FlightRule.WindAskedFor(b) &&
                  FlightRule.WindAskedFor(td));

            // Describe() is the log line a run is read back from, so it has to name the disc and the
            // engine a row moved and say which sign the nose is in.
            Check("a row says its own disc and engine, and the sign its nose is written in",
                  MeasurementRow.TryParse("1,W-T-D,sim,55,1117.6,0,-3,5,0,,0/3.1296/0,Captain,with wind", 1, out r, out why) &&
                  Has(r.Describe(), "disc Captain") && Has(r.Describe(), "engine with wind") &&
                  Has(r.Describe(), "nose as the game signs it") && Has(r.Describe(), "55.0 mph") &&
                  Has(r.Describe(), "wind 0/3.1296/0 along/across/up"));
            Check("and says what it left alone rather than naming nothing",
                  MeasurementRow.TryParse("1,d,game,55,0,0,0,5,0", 1, out r, out why) &&
                  Has(r.Describe(), "disc as the run pins it") && Has(r.Describe(), "engine as the session holds it") &&
                  Has(r.Describe(), "wind as the session names it") && Has(r.Describe(), "the run's default"));
        }

        // ---- harness --------------------------------------------------------------------

        private static bool Has(string text, string needle) =>
            text.IndexOf(needle, StringComparison.Ordinal) >= 0;
        /// <summary>The longest line. The panel's body rect is 410 px wide at the 20 px body
        /// font - the build's font sets a digit at 0.556 em, so about 41 characters - and a
        /// longer line wraps, because Text clips to its rect rather than growing.</summary>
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
