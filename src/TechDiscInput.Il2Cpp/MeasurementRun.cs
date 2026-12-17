// MeasurementRun.cs - a measurement run that drives the game itself, so a sweep needs nobody.
//
// What the harness could do before this was throw: a file of rows (ThrowScript.cs), a hole
// restarted after each throw (HoleHarness), one mold pinned (DiscHarness), a wind named per row
// (WindHarness). What it could not do was get to a hole. Reaching a tee meant injected keys and the
// plugin's F12/F9/F10 UI driver, and injected input reaches Unity only while a person's desktop is
// in the foreground: with the workstation locked, GetForegroundWindow is 0, SetForegroundWindow
// returns false, and every key the driver sends is delivered to nothing while the game keeps
// running behind the lock screen. That made a sweep of discs, winds and flight engines depend on
// somebody being at the machine.
//
// So the run presses the game's own controls from inside, which needs no foreground at all:
// `Button.onClick.Invoke()` is the same UnityEvent a pointer click raises, and the plugin already
// presses buttons that way in its UI driver. Each step finds the buttons Unity holds, picks the one
// the route is at, presses it, and says in the log what it found and what it pressed. When a hole
// is loaded it stops pressing and starts throwing: one row of the script file per throw, asked for
// the way F9-hold asks for one, and the hole restart behind each throw puts the next row back on the
// same tee.
//
// The route it walks is the game's own solo front end, read off the button paths this build prints:
//
//   a dialog the build pops on launch        a button whose text names a dismissal (OK, Accept)
//   SOLO                                     .../SideMenu_New/PlayButton (no suffix)
//   the course card                          .../CourseConditions(Clone), by its text
//   the layout the card offers               .../LayoutTiers/LayoutTierEntry, by its text
//   PLAY on that page                        .../PlayButton_OnScreenUIKeyButton
//
// Nothing here is a gameplay feature: Debug.MeasurementAutoRun off means Tick does nothing, no
// button is looked at, no throw is asked for, and the game's menus are a person's or the UI
// driver's, exactly as before. With it on the run also refuses to press anything once it is on a
// hole, so a sweep cannot press a HUD button mid-flight.

using Dgm;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;


namespace TechDiscInput
{
    internal static class MeasurementRun
    {
        /// Debug.MeasurementAutoRun.
        internal static bool Enabled;

        /// Debug.AutoRunCourseCard: the card to play, matched case-insensitively against the text
        /// the card's own components hold. Empty takes Debug.AutoRunCardIndex instead.
        internal static string CourseNeedle = "Driving Range";

        /// Debug.AutoRunCardIndex: press this card of the list instead of matching its text. -1
        /// means match the text.
        internal static int CardIndex = -1;

        /// Debug.AutoRunLayoutCard: the layout entry to pick on the course page, matched the same
        /// way. Empty takes the first entry the page offers.
        internal static string LayoutNeedle = "";

        /// Debug.AutoRunStepSec: how long between looks at the screen.
        internal static double StepSec = 1.2;

        /// Debug.AutoRunThrowAfterSec: how long after the tee is ready the first throw of a run is
        /// asked for. The tee reads ready before the game has finished putting the player on it.
        internal static double ThrowAfterSec = 3;

        /// Debug.AutoRunLogButtons: say the buttons found whenever the list changes. The list is
        /// how a route that changed in a later build is written again without a screenshot.
        internal static bool LogButtons = true;

        /// Seconds after the plugin's own start before the run begins walking. The build pops its
        /// modification dialog on launch and the round's first scene loads after that; walking
        /// through the loading screens is how a run presses a button that is about to be destroyed.
        internal const double StartDelaySec = 12;

        /// At most this many presses before the run says it is going in circles and stops. The
        /// route is three presses; twenty is room for a dialog, a tier and a screen that needs a
        /// second look, and past that something is wrong that a person has to look at.
        internal const int MaxPresses = 20;

        /// A button is not pressed twice within this many seconds, whatever the screen says. The
        /// PLAY button of a page is still on the page while its round loads, and pressing it twice
        /// asks for two rounds.
        internal const double PressCooldownSec = 12;

        /// A heartbeat, so a run watched through the log says it is alive while nothing is pressed.
        internal const double HeartbeatSec = 15;

        /// Looks at the course list a run waits out when the card it was told to play is not built
        /// yet. The solo course list is filled in pieces: the built-in cards first, then the cards
        /// another mod appends - Course Studio's imported courses arrive that way, and its own
        /// loader says a course is added only once its scene bundle is read, which on a machine with
        /// gigabytes of imported maps is tens of seconds. A run that presses the last card of a
        /// half-built list plays some other hole, so a run asked for a card - by name or by position
        /// - waits for the list to finish. Every look that finds the list bigger than the last
        /// restarts the wait, because a growing list has something still to arrive; a wait of
        /// ListBuildWaitLooks looks with no growth is a list with nothing to wait for, and then it
        /// presses what is there and says so.
        internal const int ListBuildWaitLooks = 30;
        /// How far apart the looks of that wait are. The walk's own look is Debug.AutoRunStepSec;
        /// waiting on a bundle costs a look every four seconds rather than twelve log lines a minute.
        internal const double ListBuildWaitSec = 4.0;
        /// The whole wait, however much the list keeps growing: a run that never finds its card has
        /// to stop somewhere and play a hole rather than sit at the course list forever.
        internal const int ListBuildWaitTotalLooks = 90;

        // ---- what the run has done, and where it is ----
        private enum Stage { Waiting, Walking, Throwing, Done }
        private static Stage _stage = Stage.Waiting;
        private static double _beginAt = -1;
        private static double _nextAt;
        private static double _lastBeat;
        private static bool _onHole;
        private static int _presses;
        private static int _rowsAsked;
        private static int _pendingRow;
        private static double _askedRowAt;
        private static int _restartsAtAsk;
        private static string _dumped = "";
        private static int _listWaitLooks;
        private static int _listWaitTotalLooks;
        private static int _lastListCount;
        private static bool _waitedForList;
        private static bool _scrolledForNeedle;
        private static readonly Dictionary<string, double> _pressedAt = new Dictionary<string, double>();
        private static readonly Dictionary<string, PropertyInfo> _textProps = new Dictionary<string, PropertyInfo>();

        /// One line of the plugin's log. The run says a lot, and every line of it is the state of
        /// a run watched through the log rather than through a screenshot.
        private static void Say(string line) { TechDiscInputPlugin.Log.LogInfo(line); }
        private static void Warn(string line) { TechDiscInputPlugin.Log.LogWarning(line); }

        internal static string StartupText()
        {
            if (!Enabled) return "auto-run off: nothing presses the game's menus and no throw is asked for by itself";
            return $"auto-run ON: after {StartDelaySec:0} s this run walks the solo front end by pressing the game's own " +
                   $"buttons (no key, no pointer, so it works with the desktop locked or absent), plays the card " +
                   $"whose text matches '{CourseNeedle}'" +
                   (CardIndex >= 0 ? $" (or card {CardIndex} of the list, by position)" : "") +
                   (string.IsNullOrWhiteSpace(LayoutNeedle) ? "" : $", picks the layout matching '{LayoutNeedle}'") +
                   (string.IsNullOrWhiteSpace(ThrowScript.FilePath)
                       ? ", and with no script file it swings the game's own controls once on the tee - " +
                         "nothing armed, so the throw's numbers are the game's"
                       : $", and throws one row of {ThrowScript.FilePath} per tee") +
                   $", asking for the next throw {ThrowAfterSec:0.#} s after the tee reads ready. It presses at most " +
                   $"{MaxPresses} buttons and refuses to press anything once a hole is loaded, and it waits up to " +
                   $"{ListBuildWaitLooks} looks for a card it was told to play when the course list is still being " +
                   $"built, because another mod appends its courses after the built-in ones.";
        }

        /// Called every frame from the injected frame loop, which is on a DontDestroyOnLoad object
        /// and so runs on the menu screens as well as on a hole.
        internal static void Tick(PlayerBehaviour player)
        {
            if (!Enabled) return;

            var now = Time.unscaledTime;
            if (_beginAt < 0)
            {
                _beginAt = now + StartDelaySec;
                Say("auto-run: " + StartupText() + $"; it starts looking at the screen {StartDelaySec:0} s from now");
                return;
            }
            if (_stage == Stage.Done || now < _beginAt) return;

            // A PlayerBehaviour exists only in a loaded round. Once one has been seen, this run is
            // on a hole for the rest of the session and never presses a menu button again: the disc
            // is in the air or the game is dealing the next lie, and a button found then is a HUD
            // button, not a menu one.
            if (player != null) _onHole = true;

            if (player != null && player.playerState == PlayerState.ReadyToThrow)
            {
                if (_stage != Stage.Throwing)
                {
                    _stage = Stage.Throwing;
                    _nextAt = now + ThrowAfterSec;
                    Say($"auto-run: a hole is loaded and the tee is ready, so the run stops walking and throws. " +
                                $"Row {ThrowScript.Armed + 1} of {ThrowScript.FilePath} is next, asked " +
                                $"{ThrowAfterSec:0.#} s from now.");
                }

                // The row last asked for is over when the harness reports a throw ending after it
                // was asked for. Until then there is nothing to ask for: that row's disc is in the
                // air, or its release is still waiting on a flight path.
                if (_pendingRow > 0 && HoleHarness.LastThrowEndedAt >= _askedRowAt)
                {
                    Say($"auto-run: row {_pendingRow} is over, so row {ThrowScript.Armed + 1} is next " +
                                $"once the round is back on the tee");
                    _pendingRow = 0;
                    _nextAt = now + ThrowAfterSec;
                }
                else if (_pendingRow > 0 && HoleHarness.Restarts > _restartsAtAsk)
                {
                    // The round went back to the tee without that row's throw ever ending, which is
                    // the stall watchdog recovering a throw the game would not finish. The row is
                    // given up rather than waited on forever; the watchdog said why in the log.
                    Warn($"auto-run: row {_pendingRow}'s throw never ended and the round restarted past it, " +
                                $"so it is given up and row {ThrowScript.Armed + 1} is asked for next");
                    _pendingRow = 0;
                    _nextAt = now + ThrowAfterSec;
                }

                if (now >= _nextAt)
                {
                    var blocked = WhyTheTeeIsNotOwed();
                    if (blocked != null)
                    {
                        if (now - _lastBeat >= HeartbeatSec)
                        {
                            _lastBeat = now;
                            Say($"auto-run: row {ThrowScript.Armed + 1} is not asked for yet - {blocked}");
                        }
                        _nextAt = now + 1.0;
                        return;
                    }
                    AskForRow(now);
                }
                return;
            }

            if (_onHole)
            {
                // Between throws: the disc is flying, the game is between lies, or the round is
                // restarting and its scene has no player in it yet. Nothing to press, and a beat
                // every HeartbeatSec says the run is waiting rather than finished.
                if (now - _lastBeat >= HeartbeatSec)
                {
                    _lastBeat = now;
                    Say($"auto-run: waiting for the tee - " +
                                (player == null ? "no PlayerBehaviour in the scene, so the round is loading"
                                                : $"the player is {player.playerState}") +
                                $", {_rowsAsked} row(s) asked for so far, {ThrowScript.Armed} armed, " +
                                $"next is row {ThrowScript.Armed + 1}");
                }
                return;
            }

            if (_stage != Stage.Walking)
            {
                _stage = Stage.Walking;
                _nextAt = now;
                Say("auto-run: no round is loaded, so the front end is walked by pressing its buttons");
            }

            if (now - _lastBeat >= HeartbeatSec)
            {
                _lastBeat = now;
                Say($"auto-run: still walking, {_presses} press(es) made, next look " +
                            $"{Math.Max(0, _nextAt - now):0.#} s away");
            }

            if (now >= _nextAt)
            {
                _nextAt = now + StepSec;
                Step(now);
            }
        }

        private static bool _startedOnController;

        /// Starts the round on the game's own start call when the screen holds no UGUI button:
        /// this build's front end is a Unity UIElements screen, so there is no button to press and
        /// the walk would never reach a tee. The controller is caught by the patches on
        /// SoloModeViewController; the layout is the Driving Range card this offer adds.
        private static void TryStartOnSoloController()
        {
            var controller = TechDiscInputPlugin.SoloController;
            if (controller == null || _startedOnController) return;
            var layouts = DrivingRangeWorld.Layouts;
            if (layouts == null || layouts.Length == 0) return;
            var index = DrivingRange.DefaultLayoutIndex;
            if (index < 0 || index >= layouts.Length) index = 0;
            _startedOnController = true;
            try
            {
                controller.StartPlayingNewRound(layouts[index]);
                Say("auto-run: the screen holds no UGUI button - this build's front end is a Unity " +
                        "UIElements screen - so the round is started on SoloModeViewController." +
                        $"{nameof(SoloModeViewController.StartPlayingNewRound)} with the Driving Range layout");
            }
            catch (Exception e)
            {
                Warn($"auto-run: starting the round on the solo controller threw ({e.GetType().Name}: {e.Message})");
                _startedOnController = false;
            }
        }

        /// One look at the screen and at most one press. The order is the order of the route: a
        /// dialog first because it eats everything until it is gone, then the screen the game is on.
        private static void Step(double now)
        {
            if (_presses >= MaxPresses)
            {
                _stage = Stage.Done;
                Warn($"auto-run: stopped after {_presses} press(es) without reaching a tee, so nothing " +
                               "more is pressed and nothing is thrown. What the screen holds is in the button " +
                               "lines above; the route of this build is what has to be read from them.");
                return;
            }

            var buttons = FindButtons();
            if (buttons.Count == 0)
            {
                // This build's front end is a Unity UIElements screen - no UGUI button exists on
                // it to press - so the run starts its round on the solo controller's own start
                // call, the call the game's PLAY button makes. The walk stays the route for a
                // build whose menu is still UGUI.
                TryStartOnSoloController();
                return;
            }

            var dump = DescribeAll(buttons);
            if (LogButtons && dump != _dumped)
            {
                _dumped = dump;
                Say($"auto-run: scene '{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}' " +
                            $"holds {buttons.Count} button(s):\n{dump}");
            }

            var want = PickTarget(buttons, out var why);
            if (want == null)
            {
                // a look spent waiting for a card another mod has not appended yet is a look that
                // does not need to look again in a second: the wait sets its own cadence
                if (_waitedForList) _nextAt = Math.Max(_nextAt, now + ListBuildWaitSec);
                Say($"auto-run: {why}, so nothing is pressed this look");
                return;
            }

            var key = want.path;
            if (_pressedAt.TryGetValue(key, out var when) && now - when < PressCooldownSec)
            {
                Say($"auto-run: {key} was pressed {now - when:0.#} s ago and is not pressed again within " +
                            $"{PressCooldownSec:0} s ({why}); waiting for the screen it was pressed on");
                return;
            }

            _pressedAt[key] = now;
            _presses++;
            try
            {
                want.button.onClick.Invoke();
                Say($"auto-run: pressed [{_presses}/{MaxPresses}] {key}" +
                            (string.IsNullOrEmpty(want.text) ? "" : $" - text '{want.text}'") +
                            $" ({why})");
            }
            catch (Exception e)
            {
                Warn($"auto-run: {key}'s onClick.Invoke threw {e.GetType().Name}: {e.Message}. " +
                               "The game's own handler for that button did not run.");
            }
        }

        /// <summary>The button this route is at, and the clause saying why that one. Null with
        /// `whyNot` when nothing on the screen is the next thing to press.</summary>
        private static ButtonInfo PickTarget(List<ButtonInfo> buttons, out string whyNot)
        {
            // says whether THIS look waited on the course list, so Step spaces only a waiting look
            _waitedForList = false;
            // A dialog first: while one is up the game takes no other input, and the build pops
            // "GAME MODIFICATION DETECTED" on launch because it is a modded install.
            var dialog = Find(buttons, b => LooksLikeDismiss(b));
            if (dialog != null)
            {
                whyNot = "the build's own dialog is up, so it is dismissed before anything else is pressed";
                return dialog;
            }

            // PLAY on a course or layout page: that is the press that loads a round, and it is the
            // button a page still holds while its round loads.
            var page = Find(buttons, b => b.path.Contains("PlayButton_OnScreenUIKeyButton"));
            if (page != null)
            {
                var tier = Find(buttons, b => b.path.Contains("LayoutTierEntry"));
                if (tier != null)
                {
                    var chosen = LayoutNeedle.Length == 0
                        ? tier
                        : Find(buttons, b => b.path.Contains("LayoutTierEntry") && MatchesNeedle(b, LayoutNeedle));
                    if (chosen != null && !_pressedAt.ContainsKey(chosen.path))
                    {
                        whyNot = "the course page offers its layouts and the PLAY button is on the page, so the " +
                                 "layout is picked first" +
                                 (LayoutNeedle.Length == 0 ? " (the first one the page offers)" : $" ('{LayoutNeedle}')");
                        return chosen;
                    }
                }
                whyNot = "a course page is on screen with its PLAY button, so the round is loaded";
                return page;
            }

            // The course cards, in the order they were built - the order of the solo course list,
            // which is the only order that says which card is which. The daily challenge is a card
            // of the same shape standing under its own root, so the cards are grouped by the root
            // they share and only the longest group - the course list - is read.
            var byRoot = new Dictionary<string, List<ButtonInfo>>();
            foreach (var b in buttons)
            {
                if (!b.path.Contains("CourseConditions")) continue;
                var root = b.path.Substring(0, b.path.LastIndexOf('/') + 1);
                List<ButtonInfo> group;
                if (!byRoot.TryGetValue(root, out group)) { group = new List<ButtonInfo>(); byRoot[root] = group; }
                group.Add(b);
            }
            var cards = new List<ButtonInfo>();
            foreach (var kv in byRoot)
                if (kv.Value.Count > cards.Count) cards = kv.Value;
            cards.Sort((a, b) => a.sibling.CompareTo(b.sibling));
            if (cards.Count > 0)
            {
                var byText = CourseNeedle.Length == 0 ? null :
                             Find(cards, b => MatchesNeedle(b, CourseNeedle));
                if (byText != null)
                {
                    _listWaitLooks = 0;
                    whyNot = $"the course list holds {cards.Count} card(s) and '{CourseNeedle}' is one of them " +
                             "(matched against the card's label and the course data its components carry)";
                    return byText;
                }
                // The solo list is a scroll view and a card below the fold is not built until it is
                // scrolled into view, so a needle naming such a card can never appear on its own:
                // scroll the list once toward the bottom and look again.
                if ((CourseNeedle.Length > 0 || CardIndex >= 0) && !_scrolledForNeedle)
                {
                    if (TryScrollCourseList(cards, out string scrollNote))
                    {
                        _scrolledForNeedle = true;
                        _waitedForList = true; // spend the wait so the scrolled cards get built
                        whyNot = $"the course list holds {cards.Count} card(s) and the card this run was told to " +
                                 $"play is below the fold of a scroll view: {scrollNote}";
                        return null;
                    }
                }
                if (CardIndex >= 0 && CardIndex < cards.Count)
                {
                    _listWaitLooks = 0;
                    whyNot = $"the course list holds {cards.Count} card(s) and card {CardIndex} of them, in the " +
                             $"order they were built, is the one this run was told to play " +
                             $"(Debug.AutoRunCardIndex), because none matched '{CourseNeedle}'";
                    return cards[CardIndex];
                }
                // The card this run was told to play is not in the list yet: a course another mod
                // appends arrives after the built-in cards, so a list of twelve cards can be a list
                // still being built, and pressing its last card plays the wrong hole.
                if (cards.Count > _lastListCount)
                {
                    // the list grew since the last look: something is still arriving, so the wait
                    // this run has already spent says nothing about whether the card is coming
                    _lastListCount = cards.Count;
                    _listWaitLooks = 0;
                }
                if ((CourseNeedle.Length > 0 || CardIndex >= 0) &&
                    _listWaitLooks < ListBuildWaitLooks && _listWaitTotalLooks < ListBuildWaitTotalLooks)
                {
                    _listWaitLooks++;
                    _listWaitTotalLooks++;
                    _waitedForList = true;
                    whyNot = $"the course list holds {cards.Count} card(s) but the card this run was told to play " +
                             $"is not built yet, so this look presses nothing (wait {_listWaitLooks} of " +
                             $"{ListBuildWaitLooks} at {ListBuildWaitSec:0.#} s, {_listWaitTotalLooks} of " +
                             $"{ListBuildWaitTotalLooks} in all): a course another mod appends arrives after the " +
                             "built-in cards, and pressing the last card of a list still being built plays a hole " +
                             "this run did not ask for";
                    return null;
                }
                // A card is added at the end of the solo course list by DrivingRangeWorld, so the
                // last card built is the range's - and the cards are sorted into the order they
                // were built above, because FindObjectsByType's order is not that order and a run
                // thrown on somebody else's hole is a run whose field is not the range.
                whyNot = $"the course list holds {cards.Count} card(s), none of whose text or data matched " +
                         $"'{CourseNeedle}'" +
                         (CardIndex >= 0
                             ? $" and card {CardIndex} of them was not built within {_listWaitTotalLooks} looks at " +
                               "the list, so the last card built is played"
                             : $" and no card index was given, and the list did not grow within " +
                               $"{_listWaitTotalLooks} looks at it, so the last card built is played") +
                         " - the range card is appended to the solo course list, and if this is not the range " +
                         "then Debug.AutoRunCourseCard or Debug.AutoRunCardIndex has to name it";
                return cards[cards.Count - 1];
            }

            // The main menu's SOLO. `PlayButton` with no suffix is SOLO; the suffixed ones are
            // QUICK MATCH, LOBBY, PRACTICE and HOTSEAT, which are not offline tees.
            var solo = Find(buttons, b => b.path.Contains("SideMenu_New/PlayButton") && !b.path.Contains(" ("));
            if (solo != null)
            {
                whyNot = "the main menu is on screen, so SOLO is pressed to reach the course list";
                return solo;
            }

            whyNot = $"neither a dialog, a course list, a course page nor the main menu is on the screen " +
                     $"({buttons.Count} button(s), listed above), so this look presses nothing";
            return null;
        }

        /// Whether a button is the one the run is looking for: its label, or the course and layout
        /// data its components carry, read the same way they are printed in the log.
        private static bool MatchesNeedle(ButtonInfo b, string needle)
        {
            if (string.IsNullOrEmpty(needle)) return false;
            if (!string.IsNullOrEmpty(b.text) && b.text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(b.facts) && b.facts.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            // This build's card labels carry no readable text and the components hide their data,
            // so the needle is also matched with separators removed: "Thunder Hollow" against an
            // identifying token named "thunder-hollow", which is how a registered card's preview
            // sprite carries its course id.
            var want = Normalise(needle);
            if (want.Length == 0) return false;
            if (!string.IsNullOrEmpty(b.text) && Normalise(b.text).Contains(want)) return true;
            return !string.IsNullOrEmpty(b.facts) && Normalise(b.facts).Contains(want);
        }

        /// The needle's letters and digits only, lowercased, so "Thunder Hollow" can match a token
        /// written "thunder-hollow" or "thunder_hollow".
        private static string Normalise(string value)
        {
            var sb = new StringBuilder(value.Length);
            foreach (var ch in value)
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            return sb.ToString();
        }

        /// Whether a button reads as a dismissal. The build's modification dialog is dismissed with
        /// Enter when a desktop is available; from inside, its own button is the only way, and its
        /// label is what identifies it.
        private static bool LooksLikeDismiss(ButtonInfo b)
        {
            var t = (b.text ?? "").Trim();
            if (t.Length == 0) return false;
            var lower = t.ToLowerInvariant();
            if (lower == "ok" || lower == "okay" || lower == "accept" || lower == "continue" ||
                lower == "dismiss" || lower == "close" || lower == "i understand" || lower == "yes")
                return true;
            // A dialog whose only button names the thing it warns about, which is how the
            // modification dialog of an EA build is worded on some builds.
            return lower.Contains("modification") || lower.Contains("mod detected") ||
                   lower.Contains("understood") || lower.Contains("acknowledg");
        }

        // ---- the buttons on the screen ----

        private sealed class ButtonInfo
        {
            public Button button;
            public string path;
            public string text;
            /// Where the button stands among its siblings. FindObjectsByType hands the objects in an
            /// order that is not the order they were built, and a course list is picked out of that
            /// order, so this is what makes "the last card" mean the same card twice.
            public int sibling;
            /// What the card's own components say about it, when they say anything.
            public string facts;
        }

        private static List<ButtonInfo> FindButtons()
        {
            var list = new List<ButtonInfo>();
            try
            {
                foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                {
                    if (b == null || !b.interactable || !b.gameObject.activeInHierarchy) continue;
                    list.Add(new ButtonInfo
                    {
                        button = b,
                        path = PathOf(b.gameObject),
                        text = TextOf(b.gameObject),
                        sibling = b.transform.GetSiblingIndex(),
                        facts = CardFacts(b.gameObject),
                    });
                }
            }
            catch (Exception e)
            {
                Warn($"auto-run: the buttons on the screen could not be read ({e.GetType().Name}: {e.Message})");
            }
            return list;
        }

        /// <summary>Scroll the course list to the bottom so a card below the fold gets built. The
        /// scroll rect is found by walking up from a card, because its own path is not fixed.</summary>
        private static bool TryScrollCourseList(List<ButtonInfo> cards, out string note)
        {
            note = "no scroll view was found above the course cards, so the list cannot be scrolled";
            foreach (var card in cards)
            {
                for (var t = card.button.transform; t != null; t = t.parent)
                {
                    var scroll = t.GetComponent<UnityEngine.UI.ScrollRect>();
                    if (scroll == null) continue;
                    float from = scroll.verticalNormalizedPosition;
                    scroll.verticalNormalizedPosition = 0f;
                    note = $"scrolled '{scroll.gameObject.name}' from verticalNormalizedPosition {from:F2} to 0.00";
                    Say($"auto-run: {note}, because the card this run was told to play is below the fold.");
                    return true;
                }
            }
            return false;
        }

        private static ButtonInfo Find(List<ButtonInfo> buttons, Predicate<ButtonInfo> matches)
        {
            foreach (var b in buttons)
                if (matches(b)) return b;
            return null;
        }

        private static string DescribeAll(List<ButtonInfo> buttons)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < buttons.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append($"  [{i}] sib {buttons[i].sibling} {buttons[i].path}");
                if (!string.IsNullOrEmpty(buttons[i].text)) sb.Append($" text='{buttons[i].text}'");
                if (!string.IsNullOrEmpty(buttons[i].facts)) sb.Append($" data={buttons[i].facts}");
            }
            return sb.ToString();
        }

        /// <summary>
        /// What a card's own components say about which course it is. This build's card labels are
        /// not readable as text - no component under a card holds words - so the run reads the data
        /// the card carries instead: the components on it, and their fields and properties whose
        /// names speak of a course, a layout, a condition or a wind. It is printed beside the button
        /// so a card can be named in a config value from the log, and so a route that changed in a
        /// later build can be written again without a screenshot.
        /// </summary>
        private static string CardFacts(GameObject go)
        {
            try
            {
                var sb = new StringBuilder();
                // The preview image sits on a child of the card, and its sprite carries the course id
                // a registered course names it with, so read sprite names before the card's own
                // components, which in this build say nothing.
                foreach (var image in go.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (image == null || image.sprite == null) continue;
                    sb.Append($" sprite={image.sprite.name} ");
                    if (sb.Length > 200) break;
                }
                foreach (var c in go.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var type = c.GetType();
                    sb.Append(type.Name);
                    var facts = ValuesOf(c, type, 0);
                    if (facts.Length > 0) sb.Append(':').Append(facts);
                    if (c is UnityEngine.UI.Image image)
                    {
                        var spriteName = image.sprite != null ? image.sprite.name : "";
                        if (spriteName.Length > 0) sb.Append($" sprite={spriteName} ");
                    }
                    sb.Append(' ');
                    if (sb.Length > 300) break;
                }
                return sb.ToString().Trim();
            }
            catch (Exception) { return ""; }
        }

        /// The naming values of one component, and one level into the objects they hold: a card's
        /// component holds a course or a layout, and it is that object's own name that says which.
        private static string ValuesOf(object o, Type type, int depth)
        {
            var sb = new StringBuilder();
            try
            {
                foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!Names(f.Name)) continue;
                    object v;
                    try { v = f.GetValue(o); } catch (Exception) { continue; }
                    var s = ShortValue(v, depth);
                    if (s.Length == 0) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(f.Name).Append('=').Append(s);
                    if (sb.Length > 150) break;
                }
                foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!Names(p.Name)) continue;
                    object v;
                    try { v = p.GetValue(o, null); } catch (Exception) { continue; }
                    var s = ShortValue(v, depth);
                    if (s.Length == 0) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(p.Name).Append('=').Append(s);
                    if (sb.Length > 150) break;
                }
            }
            catch (Exception) { }
            return sb.ToString();
        }

        private static bool Names(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            var l = n.ToLowerInvariant();
            return l.Contains("course") || l.Contains("layout") || l.Contains("condition") ||
                   l.Contains("wind") || l == "name" || l == "id" || l == "key" || l == "value" ||
                   l == "conditionname" || l == "layoutname";
        }

        private static string ShortValue(object v, int depth)
        {
            if (v == null) return "";
            if (v is string s) return s.Length > 46 ? s.Substring(0, 46) : s;
            var t = v.GetType();
            if (t.Name.Contains("Int") || t.Name.Contains("Single") || t.Name.Contains("Double") ||
                t.Name.Contains("Boolean")) return v.ToString();

            var tn = t.Name.Length > 22 ? t.Name.Substring(0, 22) : t.Name;
            if (depth >= 1) return tn;
            var inner = ValuesOf(v, t, depth + 1);
            return inner.Length == 0 ? tn : tn + "(" + inner + ")";
        }

        private static string PathOf(GameObject go)
        {
            var sb = new StringBuilder(go.name);
            var t = go.transform;
            while (t.parent != null)
            {
                t = t.parent;
                sb.Insert(0, t.name + "/");
            }
            var scene = go.scene;
            return scene.IsValid() ? scene.name + ":" + sb.ToString() : sb.ToString();
        }

        /// <summary>
        /// The words a button carries, read out of whatever text component stands under it. Unity's
        /// UI `Text` and TextMeshPro's components both hold theirs in a `text` property, and neither
        /// assembly is referenced here: the property is found by reflection on the component's own
        /// type, so this file compiles against UnityEngine.UI alone and still reads a TMP label.
        /// The card names, the dialog's words and the layout names are all text of that kind, and
        /// they are what the route picks between otherwise identical button paths.
        /// </summary>
        private static string TextOf(GameObject go)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (c == null) continue;
                    var type = c.GetType();
                    var name = type.Name;
                    if (name != "Text" && name != "TextMeshProUGUI" && name != "TextMeshPro") continue;

                    PropertyInfo prop;
                    if (!_textProps.TryGetValue(name, out prop))
                    {
                        prop = type.GetProperty("text", BindingFlags.Public | BindingFlags.Instance) ??
                               type.GetProperty("Text", BindingFlags.Public | BindingFlags.Instance);
                        _textProps[name] = prop;
                    }
                    if (prop == null || prop.GetValue(c, null) == null) continue;

                    var v = prop.GetValue(c, null).ToString().Trim();
                    if (v.Length == 0) continue;
                    if (sb.Length > 0) sb.Append(" | ");
                    sb.Append(v);
                    if (sb.Length > 90) break;
                }
                return sb.Length > 100 ? sb.ToString(0, 100) : sb.ToString();
            }
            catch (Exception)
            {
                return "";
            }
        }

        // ---- throwing the file's rows ----

        /// <summary>
        /// Why a row cannot leave the disc right now, or null when one can. A row thrown at any
        /// other moment is a row that is not a data point, and the game reads ReadyToThrow through
        /// all of these: between a throw ending and the restart it is standing on the lie the disc
        /// left, 90 m down the fairway, and a disc thrown there is flown into the restart.
        /// </summary>
        private static string WhyTheTeeIsNotOwed()
        {
            if (HoleHarness.RestartPending)
                return "the round is on its way back to the tee from the restart a throw brought on, " +
                       "and the game is on its lie until it gets there";
            if (!HoleHarness.TeeReady())
                return "a disc is in the air or the game is not ready to throw";
            if (SimulatedFlight.ReleaseHeld)
                return "a row's release is still waiting on its Tech Disc flight path, and a swing " +
                       "started now is a swing that release refuses to run inside";
            return null;
        }

        /// Ask for the next row of the script file, through the same swing F9-hold asks for one.
        /// A row whose throw cannot happen now - a disc already in the air, a swing running, the
        /// game still settling after an arm switch - leaves the run waiting for the next look rather
        /// than losing the row: TryPrepareAndRelease is what arms a row and it only arms one when it
        /// is asked for one.
        private static void AskForRow(double now)
        {
            var next = ThrowScript.Armed + 1;
            if (!ThrowScript.Enabled)
            {
                // No rows to throw: the run swings the game's own controls once. Nothing is armed,
                // so the launch numbers are the game's own and the log says `source=game controls`,
                // which is the throw a person at the keyboard makes. A run that only walks to a tee
                // and warns proves nothing about the game's own throw completion, and injected keys
                // reach Unity only while this desktop owns the foreground - which is why the swing
                // is asked for from inside, the same way a row is asked for.
                _stage = Stage.Done;
                if (TechDiscInputPlugin.ScriptedThrow.AskForArmedThrow("auto-run swing (no script file)"))
                {
                    _rowsAsked = 1;
                    Say("auto-run: no script file names rows, so this run swung the game's own controls once " +
                        "and stops here: nothing was armed onto the disc, so the throw's numbers are the " +
                        "game's, and `throw landed:` is the game's own completion of that swing.");
                }
                else
                {
                    Warn("auto-run: the tee is ready but Debug.ThrowScriptFile names no file, and the swing " +
                         "was refused - the line above says why. A run needs its rows for more than one throw: " +
                         "the auto-run walks to the tee, the file says what to throw there.");
                }
                return;
            }

            if (!ThrowScript.HasRow(next))
            {
                _stage = Stage.Done;
                Say($"auto-run: done. {_rowsAsked} row(s) thrown and {ThrowScript.FilePath} holds no row {next}, " +
                            "so no further throw is asked for and no button is pressed. The telemetry rows are the " +
                            "answer; Debug.RestartHoleAfterThrowSec leaves the game on its tee afterwards.");
                return;
            }

            _nextAt = now + 1.0;
            if (!TechDiscInputPlugin.ScriptedThrow.AskForArmedThrow($"auto-run row {next}")) return;
            _rowsAsked++;
            _pendingRow = next;
            _askedRowAt = now;
            _restartsAtAsk = HoleHarness.Restarts;
        }
    }
}
