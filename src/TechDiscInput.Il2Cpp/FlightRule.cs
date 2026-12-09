// FlightRule.cs - which engine flies a disc, decided from how it was thrown.
//
// There are four engines in this mod, and the app selects one of them with the panel's radio
// (TechDisc.FlightEngine). One key in game moves that selection to the next option in the same
// order the radio lists them - Controls.EngineKey, cycling through Next() below - so the choice
// can be made where the disc is thrown rather than only in the app, and the press writes the same
// one key the radio writes, which is what keeps it after the session.
//
//   * the game's own physics engine exactly as installed - DiscFlightBehaviour, the disc's own
//     curve asset, this hole's wind and terrain (this is what every throw has always flown);
//   * that same engine with one number moved: the throw's speed times the gain SimpleTuneSpeedScale
//     reads off that speed, and nothing else about the flight changed;
//   * that same engine with the fitted numbers of the tuning put on it;
//   * a path the Tech Disc servers computed for the throw, played back over the disc, either in
//     still air or with the game's own wind terms put on it.
//
// Three of them are corrections rather than the game as shipped, and this file is the rule about
// when they may be used. The reason is that all three are Tech Disc corrections: the tuning is a
// set of numbers fitted against Tech Disc flights, a simulated path is a Tech Disc flight, and
// the speed scalar is put on the speed a Tech Disc throw reported. None of them describes a swing
// made with the mouse, and none describes a putt:
//
//   * a disc thrown with the in-game controls is flown by the game's engine, UNMODIFIED - the
//     person's swing is their own throw, and a fitted correction owed to a Tech Disc flight has
//     nothing to do with it;
//   * a disc thrown while the game is putting is flown by the game's engine, UNMODIFIED, for the
//     same reason and because the tuning knows drive-shaped throws (40 to 65 mph) and a putt is
//     not one of them - and the game's putt swing throws it at a speed it takes from the distance
//     to the basket, so none of the throw's own numbers reach the disc either;
//   * a disc thrown with the Tech Disc follows whichever engine the radio selects;
//   * a measurement session is armed to test an engine, so there the selected engine flies every
//     throw however it was thrown - that is what a comparison between two engines is made of,
//     and the runs that fitted the tuning were thrown with the game's own swing;
//   * TechDisc.AlwaysUseSelectedEngine says the same thing on purpose: fly the selected engine
//     however the disc was thrown - a simulated path excepted, because a path is the one engine
//     that cannot be given to a disc this build holds no numbers for. The servers are asked with a
//     throw's own speed, spin, hyzer, nose and launch and the request is keyed by that throw, so a
//     swing of the game's own controls - which reports nothing until the disc has left - flies the
//     game's engine with the box's tuning on it, and `Controls.ReplayKey` is the way to get such a
//     throw onto a path;
//   * TechDisc.PuttingUsesSelectedEngine is the narrower ask: throw a Tech Disc thrown in the
//     game's putting mode as the throw it was reported - the selected engine, its own numbers -
//     and leave the putts made with the game's own controls to the game;
//   * TechDisc.ForceDisableWind is the one switch that overrides the selection about the wind and
//     nothing else: on, the hole's wind answers calm to the game's aerodynamics and no wind term
//     is put on a simulated path, whichever option was chosen;
//   * a throw repeated with `Controls.ReplayKey` is flown by the engine selected NOW, not by the
//     engine the original throw flew. That is what the repeat key exists for: throw with one
//     engine, move the selection, press the key, and the same throw flies the other engine. The
//     putt half of the rule is not overridden by it - see `Decide`, where a repeat is asked about.
//   * and the moment the disc touches something, the borrowed engine is done with it: from the
//     contact on, the game's unmodified engine flies the disc. A simulated path already handed
//     back at the real ground; this widens that to anything the disc met, and gives the tuned
//     engine the same rule.
//
// The rule is stated here as plain numbers and bools - no Unity, no BepInEx, no game type - for
// the same reason LaunchOverride.cs and TechDiscFlight.cs are: src\TechDiscPanelCheck compiles
// this file and checks every branch of it without the game (tools\panel-test.cmd). FlightEngine.cs
// is the other half: it reads the config entries and the game's state, and hands this file the
// bools.
//
// The disc the simulator is asked to fly is decided here too. The throw record carries the
// flight numbers of the disc the Tech Disc was thrown with; the disc that flies in game is the
// mold the game is holding, and the path is played back onto that disc. Asking for a Bolt's path
// and playing it onto an Explorer is a flight computed for a disc that is not there, so the
// numbers asked for are the flying disc's own, and the throw's numbers are the fallback for a
// throw whose disc cannot be read.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TechDiscInput
{
    /// <summary>Who flies a disc.</summary>
    internal enum FlightEngineKind
    {
        /// The game's own aerodynamics exactly as installed. What every throw flew before this
        /// mod changed anything, and what the rule hands a disc back to.
        GameUnmodified,
        /// The game's own aerodynamics with the throw's speed multiplied by the gain
        /// FlightRule.SimpleTuneSpeedScale reads off that speed at the release. Nothing else is
        /// moved: no coefficient, no angle, no spin, no terrain, and the game's aerodynamics run
        /// untouched.
        SimpleTunedGameEngine,
        /// The game's own aerodynamics with tuned-flight.cfg's numbers on them.
        TunedGameEngine,
        /// A path the Tech Disc servers computed.
        SimulatedPath,
    }

    /// <summary>
    /// What the app is set to fly discs on: the panel's radio, one value in one config key
    /// (TechDisc.FlightEngine). The five are the five ways a disc can be flown. Wind is asked for
    /// by one of them, and TechDisc.ForceDisableWind overrides that ask.
    ///
    /// The config holds the name the panel writes (FlightRule.Key); FlightRule.TryParseOption
    /// also takes the names the switches this selection replaced, so a hand-written cfg and the
    /// files the scratch drivers stage still name an engine.
    /// </summary>
    internal enum FlightEngineOption
    {
        /// First in the list and the app's default: the game's engine with the throw speed times
        /// the gain FlightRule.SimpleTuneSpeedScale reads off it, and nothing else changed.
        SimpleTunedBaseGame,
        /// The game's engine exactly as installed - wind, terrain and all.
        BaseGameEngine,
        /// The game's engine with the fitted tuning on it.
        TunedBaseGameEngine,
        /// A Tech Disc simulated flight path, flown in still air.
        TechDiscNoWind,
        /// The same path, with the game's own wind terms put on the disc.
        TechDiscWithWind,
    }

    /// <summary>What flies this disc, and the sentence that says why. The sentence goes into the
    /// throw's log line, so a flight read back afterwards says who flew it.</summary>
    internal readonly struct FlightDecision
    {
        internal readonly FlightEngineKind Engine;
        internal readonly string Why;

        internal FlightDecision(FlightEngineKind engine, string why)
        {
            Engine = engine;
            Why = why;
        }

        /// Whether something other than the game's own unmodified aerodynamics is flying it.
        internal bool Borrowed => Engine != FlightEngineKind.GameUnmodified;
    }

    /// <summary>A config key that says this session is measuring flights rather than playing it.
    /// Named by section and key so the plugin - which holds ConfigEntry objects - and the panel -
    /// which reads the config file - ask the same question of the same list and name one session
    /// the same way.</summary>
    internal readonly struct DebugKey
    {
        internal readonly string Section;
        internal readonly string Key;
        /// A string key is armed when it holds something; a bool key is armed when it says true.
        internal readonly bool ArmedWhenNonEmpty;

        internal DebugKey(string section, string key, bool armedWhenNonEmpty)
        {
            Section = section;
            Key = key;
            ArmedWhenNonEmpty = armedWhenNonEmpty;
        }

        internal string Name => Section + "." + Key;
    }

    internal static class FlightRule
    {
        /// The simulator's own ranges for the four numbers a flight request carries. Weight is in
        /// grams. One source for both the throw record's numbers and a mold's, so a request cannot
        /// be built from a check written twice.
        internal static readonly double SpeedMin = 0, SpeedMax = 14;
        internal static readonly double GlideMin = 1, GlideMax = 6;
        internal static readonly double TurnMin = -4, TurnMax = 3;
        internal static readonly double WeightMinG = 135, WeightMaxG = 180;

        /// How far a mold's numbers and the numbers a path was asked for may differ and still be
        /// the same disc. The request writes numbers to six decimals, a mold holds them to about
        /// two, and the weight crosses a kg-to-grams conversion on the way.
        internal static readonly double NumberTol = 0.05;
        internal static readonly double WeightTolG = 1.0;

        /// The keys that say a session exists to measure flights. Each of them is off or empty in
        /// normal play, and each one is a session that puts two engines side by side - which is
        /// the case the rule excepts, because such a run throws with the game's own controls on
        /// purpose and the engine under test is what it is throwing. In the order they are named:
        /// the plain "I am testing an engine" key first, then the harness, so a session that names
        /// a wind and records flights is still named by the first thing that makes it a run.
        internal static readonly DebugKey[] DebugKeys = new[]
        {
            new DebugKey("Debug", "TestFlightEngine", false),
            new DebugKey("Debug", "MeasurementAutoRun", false),
            new DebugKey("Debug", "ThrowScriptFile", true),
            new DebugKey("Debug", "RecordFlight", false),
            new DebugKey("Debug", "FixDisc", false),
            new DebugKey("Debug", "DiscListFile", true),
            new DebugKey("Debug", "NoWind", false),
            new DebugKey("Debug", "WindOverride", true),
            new DebugKey("Debug", "AeroProbeFile", true),
            new DebugKey("Debug", "AttitudeProbeFile", true),
        };

        /// <summary>Whether a session is measuring flights, and the first key that says so. `read`
        /// answers a section and key with what the config holds, or null where it holds nothing.</summary>
        internal static bool DebugMode(Func<string, string, string> read, out string which)
        {
            which = null;
            if (read == null) return false;
            foreach (var k in DebugKeys)
            {
                var v = read(k.Section, k.Key);
                if (v == null) continue;
                bool armed = k.ArmedWhenNonEmpty
                    ? !string.IsNullOrWhiteSpace(v)
                    : v.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
                if (armed) { which = k.Name; return true; }
            }
            return false;
        }

        /// The gain the simple tune puts on a throw's speed: a cubic in the mph the disc was about
        /// to leave with, c0 + c1*mph + c2*mph^2 + c3*mph^3. It is one law in one place so the patch
        /// that applies it, the panel that lists the option and the log that says what a throw flew
        /// cannot disagree about it, and there is no config key for it - this option is these numbers.
        ///
        /// It replaced one constant (x1.1), which could not hold the disc it was fitted for. That
        /// disc is the game's own `Pure` putter mold - speed 3, glide 3, turn -1, 175 g, read back
        /// from the throws' own `mold_*` columns - and the TechDisc flights it is fitted against are
        /// asked with those same numbers, so a game throw is scored against the flight of the disc
        /// that throw's mold carries rather than against another disc's flight. Measured against
        /// them, the game's Pure lands 0.6 m short of its own flight at 20 mph and 17 m short at
        /// 100 mph: one number was wrong at one end by several metres.
        ///
        /// The gain rises with the speed, is highest near 76 mph and comes back down to x1.174 at
        /// the top of the axis. That is what the throws say: the gain each speed needs runs 1.038 at
        /// 20 mph, up to 1.283 at 80 mph and back to 1.178 at 100 mph (the axis table in
        /// analysis\simple-tune\fit-report.md) - above roughly 80 mph the game's putter stops buying
        /// carry per mph, so the speed its throw needs in order to land where its own flight lands
        /// stops rising there too. The shape is the measurement's, not a taste: a law that kept rising
        /// past 80 mph would overshoot the 100 mph row, whose own needed gain is 1.178, and no law of
        /// fewer numbers follows these fourteen as closely - the quadratic and the linear leave 1.09 m
        /// and 2.21 m RMS against this law's 0.73 m - while what a throw is judged by is kept: a
        /// faster swing leaves at a faster speed. That report, the laws that were tried and the metres
        /// each left over, is read back from throws on the Driving Range's flat field with
        /// `tools\simple-tune\fit.py`.
        ///
        /// Nothing but the release speed is moved. The spin comes along because the game welds it to the
        /// speed, which is the launch state a disc leaving at the gained speed would have had anyway.
        internal static readonly double[] SimpleTuneGain =
        {
            1.026820824, -0.000568624, 0.000143797, -0.000001234,
        };

        /// The release speeds the gain was fitted between, said so the log and the panel can name the
        /// ends of the axis rather than a bare number.
        internal const double SimpleTuneAxisLow = 20.0;
        internal const double SimpleTuneAxisHigh = 100.0;

        /// Where the gain is held: the law's own range across the axis, read at every mph and
        /// rounded outward. Below 1 the tune would take a disc under the speed the meter reported,
        /// which the fit never asked for at any speed it measured, and outside the axis the law is
        /// not read at all - see SimpleTuneSpeedScale - because past the throws that fitted it the
        /// polynomial is a curve nobody measured.
        internal const double SimpleTuneGainMin = 1.06;
        internal const double SimpleTuneGainMax = 1.28;

        /// Where the gain lives, said in the log. It is not a config key: this option is those
        /// numbers, and a file that could move them would be a selection nobody chose.
        internal const string SimpleTuneKey = "FlightRule.SimpleTuneGain";

        /// What a session flies when TechDisc.FlightEngine names nothing - the first radio option,
        /// which is the app's default.
        internal const FlightEngineOption DefaultOption = FlightEngineOption.SimpleTunedBaseGame;

        /// The five options in the order the panel lists them, the first being DefaultOption.
        internal static readonly FlightEngineOption[] Options =
        {
            FlightEngineOption.SimpleTunedBaseGame,
            FlightEngineOption.BaseGameEngine,
            FlightEngineOption.TunedBaseGameEngine,
            FlightEngineOption.TechDiscNoWind,
            FlightEngineOption.TechDiscWithWind,
        };

        /// The keys the selection replaces, read only when TechDisc.FlightEngine names nothing -
        /// see EffectiveOption. They are named here so the plugin, the panel and the tools call a
        /// legacy config the same thing.
        internal const string LegacySimulatedKey = "TechDisc.SimulatedFlight";
        internal const string LegacyTunedKey = "TechDisc.TunedFlight";
        internal const string LegacyPathWindKey = "TechDisc.SimulatedFlightWind";

        /// The config key the selection lives in, and the key that overrides it about the wind.
        internal const string OptionKey = "TechDisc.FlightEngine";
        internal const string ForceWindOffKey = "TechDisc.ForceDisableWind";

        /// The putting box. Off - the default, and normal play - is the game's own putting mode:
        /// a Tech Disc thrown while the game is putting throws a game putt, at the speed the game
        /// takes from the distance to the basket, on the game's own engine, with none of the
        /// Tech Disc's numbers on the disc. On, a Tech Disc throw thrown in putting mode is thrown
        /// as the throw it was reported: its own speed, spin and angles go on the disc and it
        /// flies the selected engine. A putt swung with the game's own controls stays the game's
        /// either way, because it is not a Tech Disc throw.
        internal const string PuttingKey = "TechDisc.PuttingUsesSelectedEngine";

        /// The box that says the selected engine flies every disc. It is named here rather than
        /// written out in the sentences below because the rule has one case it cannot honour - a
        /// simulated path asked for a swing that carries no throw to simulate - and that sentence has
        /// to name the box it is excepting, which `tools\panel-test.cmd` then checks by key.
        internal const string AlwaysKey = "TechDisc.AlwaysUseSelectedEngine";

        /// The key the selection is cycled with in game, and what `Controls.EngineKey` holds when
        /// nothing names one. `P` is the default because the shipped game binds nothing to it: its
        /// own bindings, read out of the input asset it ships (`<Keyboard>/w`, `/a`, `/s`, `/d`,
        /// `/e`, `/c`, `/q`, `/1`, `/2`, `/space`, `/shift`, `/ctrl`, `/alt`, `/enter`, `/escape`,
        /// `/tab`, `/pageUp`, `/pageDown`, `/home`, `/end`, `/comma`, `/period`, and the four
        /// arrows), do not include it, and neither do the mod's own keys. `F` is the game's arm
        /// switch, measured rather than read off that asset, so it is stayed off too.
        internal const string EngineKeyKey = "Controls.EngineKey";
        internal const string DefaultEngineKey = "P";

        /// The key a throw is repeated with, and what `Controls.ReplayKey` holds when nothing names
        /// one. `G` is the default for the same reason `P` is: the shipped game binds nothing to it
        /// (GameKeyUse says what it does bind), and it is none of this mod's own keys either.
        internal const string ReplayKeyKey = "Controls.ReplayKey";
        internal const string DefaultReplayKey = "G";

        /// Debug.EnableDebugControls: the one switch on the controls that exist to measure the game
        /// rather than to play it - the three function keys and the repeat key. Its default is on,
        /// because every one of those keys has been the way a session is driven for as long as it
        /// has had them, and a switch whose default turned them off would take controls away from a
        /// person who never asked for that. Off is a play session saying so on purpose: nothing but
        /// the game's own controls then reaches the game, with one exception that is not a key -
        /// the measurement harness's config switches (Debug.ThrowScriptFile, Debug.RecordFlight and
        /// the rest) stay what the file names them, because they are a run's setup rather than a
        /// control somebody presses, and a run that armed them and lost its throw key would read as
        /// a flight nobody threw.
        internal const string DebugControlsKey = "Debug.EnableDebugControls";

        /// The keys this build already gives an action: the harness's three, the side step's three
        /// and the four arrows the aim is steered with. A key that names one of them would put two
        /// actions on one press, so the name is refused and the reason said, rather than a swing or
        /// a step happening every time someone reaches for the engine or for the repeat.
        ///
        /// `P` and `G` are deliberately NOT in this list: they are this file's own two key entries'
        /// defaults, and an entry that refused its own default would refuse the plugin's own
        /// settings. The two entries are kept off each other by SameKeyAsSibling below, which is
        /// the case that can actually arise - and which lets `Controls.EngineKey = G` when
        /// `Controls.ReplayKey` names nothing, because then G does nothing to keep.
        internal static readonly string[] ReservedKeys = new[]
        {
            "f9", "f10", "f12", "z", "x", "backspace",
            "uparrow", "downarrow", "leftarrow", "rightarrow",
        };

        /// What a refused name already does, in the words the refusal is said in.
        internal static string ReservedKeyUse(string name)
        {
            switch (NormalizeKey(name))
            {
                case "f9": return "F9 is the swing when held and the pointer step when tapped";
                case "f10": return "F10 is the UI driver's press, and the launch-override line when held";
                case "f12": return "F12 is the UI driver's mode, and the game's debug UI when held";
                case "z": return "Z steps one metre left of the aim";
                case "x": return "X steps one metre right of the aim";
                case "backspace": return "Backspace walks back to the lie";
                case "uparrow":
                case "downarrow":
                case "leftarrow":
                case "rightarrow": return "the arrow keys steer the aim";
                default: return null;
            }
        }

        /// A key name as the config holds it, in the shape names are compared in: letters and
        /// digits only, lowercase. "Left-Arrow", "left arrow" and "leftarrow" are the one key, the
        /// way TryParseOption reads an option name.
        internal static string NormalizeKey(string text)
        {
            var s = "";
            foreach (var c in text ?? "")
                if (char.IsLetterOrDigit(c)) s += char.ToLowerInvariant(c);
            return s;
        }

        /// Whether this name names a key this build already uses, spelled however it was spelled.
        internal static bool IsReservedKey(string name)
        {
            var n = NormalizeKey(name);
            if (n.Length == 0) return false;
            foreach (var k in ReservedKeys)
                if (k == n) return true;
            return false;
        }

        /// <summary>
        /// Whether this name is a number rather than a key name. An enum parses "1" as the key whose
        /// value is 1, which is Space, so a person who wrote the digit key they wanted would get a
        /// key they did not write and would press the wrong one. The digit keys are named `Digit1`
        /// to `Digit0` and the numpad's `Numpad0` to `Numpad9`, and a name that is only digits is
        /// refused with that said rather than guessed at.
        /// </summary>
        internal static bool IsNumericKeyName(string name)
        {
            var n = NormalizeKey(name);
            if (n.Length == 0) return false;
            foreach (var c in n)
                if (!char.IsDigit(c)) return false;
            return true;
        }

        /// <summary>
        /// Whether two key entries were pointed at the one key. Each of the two -
        /// `Controls.EngineKey` and `Controls.ReplayKey` - holds a name, and a press can carry only
        /// one action, so a name the other entry already holds is refused. Spelling is ignored, so
        /// `Left-Arrow` and `leftarrow` are the same refusal.
        ///
        /// It is a rule about what is configured rather than about the two defaults, which is what
        /// lets either entry take the other's default once the other names nothing: `EngineKey = G`
        /// with no repeat key is a key doing one thing, and the refusal is only owed to a press that
        /// would have to do two.
        /// </summary>
        internal static bool SameKeyAsSibling(string name, string siblingName) =>
            NormalizeKey(name).Length > 0 &&
            string.Equals(NormalizeKey(name), NormalizeKey(siblingName), StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// What the shipped game binds a key to, from the gameplay map read out of the input asset
        /// it ships (`plans\techdisc-input-feasibility.md`'s table), or null for a name the game
        /// leaves free. `F` and `R` are in here although they are not in that asset's keyboard
        /// column of the actions this mod reads: `F` is the arm switch, measured in game, and `R`
        /// is the game's own hold-to-replay, which is on screen beside this mod's box.
        ///
        /// The repeat key refuses these names and the engine key does not, and the difference is
        /// what a press costs: a press of the engine key changes a setting, so a key the game also
        /// binds moves the selection and does the game's thing at the same time - untidy, nobody's
        /// throw lost. A press of the repeat key SWINGS a disc, so the same press would throw twice
        /// on `Space` (the game's rethrow), move the player's aim onto another disc on `A`/`D`, or
        /// start a run-up on `Shift`. That is a throw the person did not make, so it is refused.
        /// </summary>
        internal static string GameKeyUse(string name)
        {
            switch (NormalizeKey(name))
            {
                case "w":
                case "s": return "W and S change the disc the round dealt";
                case "a":
                case "d": return "A and D change the disc category";
                case "e": return "E switches the game's input style, which is putt and drive";
                case "f": return "F is the game's throwing-arm switch";
                case "c": return "C is the overview camera";
                case "r": return "R is the game's own hold-to-replay";
                case "space": return "Space is the game's rethrow, so one press would throw twice";
                case "shift": return "Shift starts the run-up";
                case "ctrl":
                case "leftctrl":
                case "rightctrl": return "the Ctrl keys are the game's triggers";
                case "escape": return "Escape is the pause menu";
                case "n":
                case "h": return "N and H are the game's debug jump to the next hole";
                case "tab":
                case "pageup":
                case "pagedown":
                case "home":
                case "end":
                case "comma":
                case "period":
                case "enter":
                case "q":
                case "1":
                case "2":
                case "digit1":
                case "digit2":
                case "numpad1":
                case "numpad2": return "the shipped input asset binds it to navigating the menus";
                default: return null;
            }
        }

        /// <summary>
        /// The one reading of a key entry's name, for both of this file's key entries: empty is no
        /// key, a name this build already uses is refused with the action that owns it, a name the
        /// other entry holds is refused, and a name that is only digits is refused because
        /// `Enum.Parse` reads `1` as the key whose *value* is 1, which is Space - the digit keys are
        /// `Digit1` to `Digit0` and the numpad's are `Numpad0` to `Numpad9`.
        ///
        /// What it answers is the normalized name, not a `Key`: this file is compiled into
        /// `src\TechDiscPanelCheck`, which has no Unity in it, so the enum is looked up by
        /// FlightEngine.cs on the other side of that line. A name this function lets through is
        /// still not guaranteed to be a key the input system knows; that is said where the enum is
        /// read.
        /// </summary>
        /// <param name="name">what the entry holds.</param>
        /// <param name="entryKey">the entry's own config key, named in the refusal that tells a
        /// person where to put a different name.</param>
        /// <param name="siblingKey">the other key entry's config key, and <paramref name="siblingName">
        /// what it holds: the two entries may not both hold one key.</param>
        /// <param name="refuseGameKeys">whether a name the shipped game binds is refused too - the
        /// repeat key says yes, for the reason in GameKeyUse.</param>
        internal static bool TryKeyEntryName(string name, string entryKey, string siblingKey,
                                            string siblingName, bool refuseGameKeys,
                                            out string normalized, out string whyNot)
        {
            normalized = "";
            whyNot = null;
            var raw = (name ?? "").Trim();
            if (raw.Length == 0)
            {
                whyNot = entryKey + " names nothing, so no key carries it in game";
                return false;
            }
            if (IsReservedKey(raw))
            {
                whyNot = "'" + raw + "' is refused because " + (ReservedKeyUse(raw) ?? "this build already uses that key") +
                         " - name another key in " + entryKey + " to put it on one";
                return false;
            }
            if (SameKeyAsSibling(raw, siblingName))
            {
                whyNot = "'" + raw + "' is refused because " + siblingKey + " names that key too, and one press " +
                         "cannot carry two actions - name another key in " + entryKey + ", or leave " +
                         siblingKey + " empty";
                return false;
            }
            var n = NormalizeKey(raw);
            if (n.Length == 0)
            {
                whyNot = "'" + raw + "' holds no key name in it";
                return false;
            }
            if (IsNumericKeyName(raw))
            {
                whyNot = "'" + raw + "' is a number, not a key name - the digit keys are Digit1 to " +
                         "Digit0 and the numpad's Numpad0 to Numpad9, so the key is named as one of " +
                         "those rather than as its number";
                return false;
            }
            if (refuseGameKeys)
            {
                var use = GameKeyUse(raw);
                if (use != null)
                {
                    whyNot = "'" + raw + "' is refused because " + use + ", and this key swings a disc - name a key " +
                             "the game leaves free (G is the default; K, L, U, O and F7 are names it reads) " +
                             "in " + entryKey;
                    return false;
                }
            }
            normalized = n;
            return true;
        }

        /// <summary>The value written for an option: ASCII, no spaces, so a hand-edited cfg holds
        /// the same word the panel writes.</summary>
        internal static string Key(FlightEngineOption o)
        {
            switch (o)
            {
                case FlightEngineOption.BaseGameEngine: return "BaseGameEngine";
                case FlightEngineOption.TunedBaseGameEngine: return "TunedBaseGameEngine";
                case FlightEngineOption.TechDiscNoWind: return "TechDiscNoWind";
                case FlightEngineOption.TechDiscWithWind: return "TechDiscWithWind";
                default: return "SimpleTunedBaseGame";
            }
        }

        /// <summary>Read a config value back into an option. Case, spaces, underscores and hyphens
        /// are ignored, and the names of the three switches this selection replaced are taken as
        /// aliases so a cfg written by hand - or staged by a scratch driver for a build before this
        /// one - still names an engine. An empty or unknown value answers false, which is what
        /// makes EffectiveOption fall back rather than guess.</summary>
        internal static bool TryParseOption(string text, out FlightEngineOption option)
        {
            option = DefaultOption;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var s = "";
            foreach (var c in text)
                if (char.IsLetterOrDigit(c)) s += char.ToLowerInvariant(c);
            if (s.Length == 0) return false;

            switch (s)
            {
                case "simpletunedbasegame":
                case "simpletunedbasegameengine":
                case "simpletune":
                case "simpletuned":
                case "simpletunebasegame":
                    option = FlightEngineOption.SimpleTunedBaseGame; return true;
                case "basegameengine":
                case "basegame":
                case "base":
                case "gameengine":
                case "gameunmodified":
                case "unmodified":
                    option = FlightEngineOption.BaseGameEngine; return true;
                case "tunedbasegameengine":
                case "tunedbasegame":
                case "tunedgameengine":
                case "tunedflight":
                case "tuned":
                    option = FlightEngineOption.TunedBaseGameEngine; return true;
                case "techdiscnowind":
                case "techdisc":
                case "nowind":
                case "simulatedpath":
                case "simulatedflight":
                case "sim":
                    option = FlightEngineOption.TechDiscNoWind; return true;
                case "techdiscwithwind":
                case "techdiscwind":
                case "withwind":
                case "simulatedpathwind":
                case "simulatedflightwind":
                    option = FlightEngineOption.TechDiscWithWind; return true;
                default: return false;
            }
        }

        /// <summary>Who flies a disc when the selection says this option. The wind does not change
        /// who flies it - only which air the disc flies through.</summary>
        internal static FlightEngineKind KindOf(FlightEngineOption o)
        {
            switch (o)
            {
                case FlightEngineOption.SimpleTunedBaseGame: return FlightEngineKind.SimpleTunedGameEngine;
                case FlightEngineOption.TunedBaseGameEngine: return FlightEngineKind.TunedGameEngine;
                case FlightEngineOption.TechDiscNoWind:
                case FlightEngineOption.TechDiscWithWind: return FlightEngineKind.SimulatedPath;
                default: return FlightEngineKind.GameUnmodified;
            }
        }

        /// <summary>Whether the option asks for a wind on the disc, and whether it gets one. The
        /// force-disable box is the override the task asks for: it answers WindFlies false whatever
        /// the option was, and the same box answers the game's own wind samples calm.</summary>
        internal static bool WindAskedFor(FlightEngineOption o) => o == FlightEngineOption.TechDiscWithWind;

        internal static bool WindFlies(FlightEngineOption o, bool forceDisableWind) =>
            WindAskedFor(o) && !forceDisableWind;

        /// <summary>What a throw's speed is multiplied by on a disc this engine flies: the simple
        /// tune's gain at that throw's speed, and 1 everywhere else - including the game's engine
        /// unmodified, where a swing keeps the speed the game's own power meter gave it.</summary>
        internal static double SpeedScale(FlightEngineKind kind, double mph) =>
            kind == FlightEngineKind.SimpleTunedGameEngine ? SimpleTuneSpeedScale(mph) : 1.0;

        /// <summary>The gain at a release speed: the polynomial, inside the clamp above. A speed of
        /// zero is the game's own speed, which is what a throw with no speed on it should be given.
        ///
        /// The speed is brought into the axis before the law is read, not the law's answer after.
        /// With a law that rises across the axis the two do the same thing; this one is highest in
        /// the middle and comes back down at the top, so reading it at 400 mph would answer with
        /// its own far end - a number no throw ever asked for - where the nearest measured speed
        /// answers with x1.174.</summary>
        internal static double SimpleTuneSpeedScale(double mph)
        {
            if (mph <= 0.0) return 1.0;
            var read = mph < SimpleTuneAxisLow ? SimpleTuneAxisLow
                       : (mph > SimpleTuneAxisHigh ? SimpleTuneAxisHigh : mph);
            double g = 0.0;
            for (var i = 0; i < SimpleTuneGain.Length; i++)
                g += SimpleTuneGain[i] * Math.Pow(read, i);
            return g < SimpleTuneGainMin ? SimpleTuneGainMin
                                         : (g > SimpleTuneGainMax ? SimpleTuneGainMax : g);
        }

        /// <summary>
        /// The option after `o` in `Options`, wrapping back to the first - what one press of the
        /// cycle key moves the selection to. One key and a wrap rather than five switches, because
        /// the selection is one value: a press that runs past the last option has to land
        /// somewhere, and the first option is where someone who pressed too many times wants to
        /// come back to. The order is the order the panel lists the five, so a press and a click
        /// cannot put the options in two different orders.
        /// </summary>
        internal static FlightEngineOption Next(FlightEngineOption o) =>
            Options[Position(o) % Options.Length];

        /// <summary>Where an option sits in `Options`, counted from one, so a press can say
        /// "3 of 5" and a person pressing again knows how far round the cycle they have gone. An
        /// option the list does not hold - which cannot happen while the five are the five - is
        /// answered as the first rather than as a position outside the list.</summary>
        internal static int Position(FlightEngineOption o)
        {
            for (var i = 0; i < Options.Length; i++)
                if (Options[i] == o) return i + 1;
            return 1;
        }

        /// <summary>The position as it is printed in a press's log line.</summary>
        internal static string PositionText(FlightEngineOption o) =>
            Position(o) + " of " + Options.Length;

        /// <summary>The gain as it is said in a sentence: the two ends of the axis and the top in
        /// between, which are the three readings this law is known by. Read from the law rather
        /// than typed out, so the log, the panel and the config card cannot disagree about a number
        /// that moved.</summary>
        internal static string SpeedScaleText()
        {
            var peak = SimpleTuneAxisLow;
            var best = SimpleTuneSpeedScale(SimpleTuneAxisLow);
            for (var mph = SimpleTuneAxisLow; mph <= SimpleTuneAxisHigh; mph += 1.0)
            {
                var g = SimpleTuneSpeedScale(mph);
                if (g > best) { best = g; peak = mph; }
            }
            return "x" + SimpleTuneSpeedScale(SimpleTuneAxisLow).ToString("0.000", CultureInfo.InvariantCulture) +
                   " at " + SimpleTuneAxisLow.ToString("0", CultureInfo.InvariantCulture) + " mph, rising to x" +
                   best.ToString("0.000", CultureInfo.InvariantCulture) + " at " +
                   peak.ToString("0", CultureInfo.InvariantCulture) + " mph and back to x" +
                   SimpleTuneSpeedScale(SimpleTuneAxisHigh).ToString("0.000", CultureInfo.InvariantCulture) +
                   " at " + SimpleTuneAxisHigh.ToString("0", CultureInfo.InvariantCulture) + " mph";
        }

        /// <summary>The same law in the few characters the panel's engine line has: the clamp it
        /// works inside. 38 characters with the two ends at two decimals, inside the ~41 the box's
        /// rect holds.</summary>
        internal static string SpeedScaleShort() =>
            "x" + SimpleTuneGainMin.ToString("0.00", CultureInfo.InvariantCulture) + "-" +
            SimpleTuneGainMax.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>
        /// Which option this session flies, from the radio key and from the three switches a build
        /// before this one wrote. The radio decides when it names an option. A legacy switch that
        /// is ON decides when it does not, because a config file - a harness cfg, or the file a
        /// person's own game left behind - that says TechDisc.SimulatedFlight = true means that
        /// engine, and reading it as the new default would change the flight that file was written
        /// for without saying so. `saidBy` names what decided, or null when the radio did.
        /// </summary>
        internal static FlightEngineOption EffectiveOption(string selected, bool legacySimulated,
                                                           bool legacyTuned, bool legacyPathWind,
                                                           out string saidBy)
        {
            saidBy = null;
            if (TryParseOption(selected, out var o)) return o;
            if (legacySimulated)
            {
                saidBy = legacyPathWind
                    ? LegacySimulatedKey + " and " + LegacyPathWindKey + " - the switches a build before " +
                      "this selection wrote, which together are " + Key(FlightEngineOption.TechDiscWithWind)
                    : LegacySimulatedKey + " - the switch a build before this selection wrote";
                return legacyPathWind ? FlightEngineOption.TechDiscWithWind : FlightEngineOption.TechDiscNoWind;
            }
            if (legacyTuned)
            {
                saidBy = LegacyTunedKey + " - the switch a build before this selection wrote";
                return FlightEngineOption.TunedBaseGameEngine;
            }
            return DefaultOption;
        }

        /// <summary>The engine the selection names, whatever the wind setting is.</summary>
        internal static FlightEngineKind Selected(FlightEngineOption o) => KindOf(o);

        /// <summary>
        /// Which engine flies this disc.
        /// </summary>
        /// <param name="option">TechDisc.FlightEngine - the radio's choice.</param>
        /// <param name="forceDisableWind">TechDisc.ForceDisableWind: the wind off, whatever the
        /// option asks for. It changes the air a disc flies through, not who flies it.</param>
        /// <param name="thrownByTechDisc">The disc left with a Tech Disc throw's numbers - the
        /// throw the link brought back, which is the only throw these engines were fitted for.</param>
        /// <param name="putting">The game is putting with this swing (Throw.isPutt).</param>
        /// <param name="debugModeName">the harness key that says this session is measuring
        /// flights, or null when it is an ordinary session.</param>
        /// <param name="forceAlways">TechDisc.AlwaysUseSelectedEngine.</param>
        /// <param name="puttingUsesSelected">TechDisc.PuttingUsesSelectedEngine: a Tech Disc throw
        /// thrown in the game's putting mode is thrown as the throw it was reported rather than as
        /// a game putt. Off is normal play, which is why it is optional: every call that does not
        /// name it asks the rule as the game ships it.</param>
        /// <param name="replayed">This throw repeats a recorded throw - the press of
        /// `Controls.ReplayKey` armed it - so its numbers are the numbers a disc already left with,
        /// restated. The engine asked for is the one selected NOW and not the one that flew the
        /// original, because moving a throw between two engines is what the key exists for. Putts
        /// are not covered by that: they keep the rule below, which is the game's own putting mode
        /// unless `TechDisc.PuttingUsesSelectedEngine` is on.</param>
        /// <param name="canAskForPath">Whether this disc carries a throw the servers can be asked
        /// about - the throw id armed at the release, which is what a flight request is keyed by.
        /// True is the ordinary case: a Tech Disc throw, a throw the repeat key swung again, a
        /// harness row. A swing of the game's own controls arms none, and only a path option reads
        /// this - see the branch below, which is the one place `TechDisc.AlwaysUseSelectedEngine`
        /// cannot be honoured.</param>
        internal static FlightDecision Decide(FlightEngineOption option, bool forceDisableWind,
                                              bool thrownByTechDisc, bool putting,
                                              string debugModeName, bool forceAlways,
                                              bool puttingUsesSelected = false,
                                              bool replayed = false,
                                              bool canAskForPath = true)
        {
            var selected = KindOf(option);
            var what = OptionText(option, forceDisableWind);

            if (selected == FlightEngineKind.GameUnmodified)
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "the game's own physics engine exactly as installed, because " + OptionKey + " is set to " +
                    Key(option) + " and that option moves nothing");

            // A path is the one engine that cannot be handed to a disc holding no numbers of its own,
            // and it is answered before the two boxes and the measurement run because neither of them,
            // and no `Debug.TestFlightEngine`, can make the throw the servers are asked about: the
            // request is keyed by a throw id. A swing of the game's own controls arms none - it reports
            // its speed to this build only after the disc has left - and a putt is the same case, since
            // the game's putt swing takes its speed from the distance to the basket and a Tech Disc
            // throw made in putting mode keeps its numbers only when `TechDisc.PuttingUsesSelectedEngine`
            // is on. A launch armed from the config with no throw behind it is the third. Such a disc
            // flies the game's aerodynamics either way; what changes is that the ruling says so, in the
            // throw's own log line and in the panel's `disc flight` line, instead of naming an engine
            // the release then declines to fly on.
            if (selected == FlightEngineKind.SimulatedPath && !canAskForPath)
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "the game's own physics engine, unmodified, because the selection is a simulated path and " +
                    "this disc carries no throw to ask the servers about: a path is made from a throw's own " +
                    "speed, spin, hyzer, nose and launch and the request is keyed by that throw" +
                    (putting ? ", and a putt swung with the game's own controls takes its speed from the " +
                              "distance to the basket - a Tech Disc throw made in putting mode carries " +
                              "numbers only when " + PuttingKey + " is on"
                     : thrownByTechDisc ? ", and the numbers on this disc were armed without a throw id " +
                              "behind them, so nothing was asked of the servers"
                     : ", which a swing of the in-game controls does not report until the disc has left") +
                    ". " + AlwaysKey + " still puts the game's engine and its tuning on such a disc; " +
                    ReplayKeyKey + " throws the last throw again on the engine selected now, and a " +
                    "repeated throw does carry numbers, so that one asks for a path");

            if (forceAlways)
                return new FlightDecision(selected,
                    what + " because TechDisc.AlwaysUseSelectedEngine is on, which flies the selected " +
                    "engine however the disc was thrown");

            if (!string.IsNullOrEmpty(debugModeName))
                return new FlightDecision(selected,
                    what + " because a measurement run is armed (" + debugModeName + "), and such a run " +
                    "exists to test this engine on every throw of it, however it was thrown");

            if (putting)
            {
                // TechDisc.PuttingUsesSelectedEngine asks about one kind of throw: the Tech Disc's.
                // A swing made with the game's own controls is not made a Tech Disc throw by a
                // switch, so it stays the game's either way, and with the box off the game's own
                // putting mode keeps every putt - the putt swing throws the disc at a speed it takes
                // from the distance to the basket, and nothing here was measured against one.
                if (puttingUsesSelected && (thrownByTechDisc || replayed))
                    return new FlightDecision(selected,
                        what + " because " + PuttingKey + " is on, so " +
                        (replayed ? "a repeated throw made in the game's putting mode is thrown as the throw it " +
                                    "repeats - its own numbers on the disc and the engine selected now flying it"
                                  : "a Tech Disc throw made in the game's " +
                                    "putting mode is thrown as the throw it was reported - its own numbers on the " +
                                    "disc and the selected engine flying it"));
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "the game's own physics engine, unmodified, because this is a putt: the game's putt swing throws " +
                    "it, and neither the fitted tuning, a simulated flight nor a speed scalar was measured against a putt" +
                    (replayed ? " - and " + ReplayKeyKey + " throws this putt again with the numbers the throw it " +
                               "repeats left with, which does not make it a Tech Disc throw, so putting stays " +
                               "the game's own unless " + PuttingKey + " is on"
                              : thrownByTechDisc ? "" : " - and this swing was made with the in-game controls, which " +
                                     PuttingKey + " does not reach"));
            }

            // The repeat key's own half of the rule, and the reason it is a half rather than a new
            // engine: a repeated throw is a throw whose numbers are already known, which is exactly
            // what the three corrections were fitted against, and the whole point of the key is to
            // fly those numbers on the engine selected now. It sits after the putt branch and after
            // the two switches above it, so a measurement run or the override box still decides
            // first - both already fly the selection on every throw - and a putt still answers the
            // game's own putting mode.
            if (replayed)
                return new FlightDecision(selected,
                    what + " because this throw repeats a recorded throw (" + ReplayKeyKey + "), and a repeated " +
                    "throw is flown by the engine selected now rather than by the engine the original " +
                    "throw flew - which is what moving one throw between two engines is asked for");

            if (!thrownByTechDisc)
                return new FlightDecision(FlightEngineKind.GameUnmodified,
                    "the game's own physics engine, unmodified, because the disc was thrown with the in-game " +
                    "controls: the tuning, the simulated path and the speed scalar are Tech Disc corrections, and " +
                    "this swing is not a Tech Disc throw");

            return new FlightDecision(selected,
                what + " because the disc was thrown with a Tech Disc throw, which is what " + OptionKey + " is put on");
        }

        /// <summary>What the selection is, in one phrase, with the wind in it. Every decision's
        /// sentence is built from this, so a throw's log line says the air the disc flew too.</summary>
        internal static string OptionText(FlightEngineOption o, bool forceDisableWind)
        {
            switch (o)
            {
                case FlightEngineOption.SimpleTunedBaseGame:
                    return "the game's own physics engine with the throw speed times a gain fitted on " +
                           "that speed (" + SpeedScaleText() + ") and nothing else about the flight changed";
                case FlightEngineOption.BaseGameEngine:
                    return "the game's own physics engine exactly as installed";
                case FlightEngineOption.TunedBaseGameEngine:
                    return "the game's own physics engine with the fitted tuning on it";
                case FlightEngineOption.TechDiscNoWind:
                    return "a Tech Disc simulated flight path, in still air";
                case FlightEngineOption.TechDiscWithWind:
                    return forceDisableWind
                        ? "a Tech Disc simulated flight path, and the wind its option asks for is OFF because " +
                          ForceWindOffKey + " is on"
                        : "a Tech Disc simulated flight path with the game's own wind terms put on it";
                default:
                    return "the game's own physics engine, unmodified";
            }
        }

        /// <summary>What the wind in a flight is, said once at startup: which options ask for one,
        /// what the box takes away, and that a simulated path has no wind in the path itself
        /// because the flight request carries no wind field.</summary>
        internal static string WindSentence(FlightEngineOption o, bool forceDisableWind)
        {
            if (forceDisableWind)
                return "WIND OFF, FORCIBLY - " + ForceWindOffKey + " is on, so WeatherManager.GetWindAtPos answers " +
                       "calm to the game's aerodynamics and no wind term is put on a simulated path, whatever " +
                       OptionKey + " is set to (" + Key(o) + "). The hole's own wind stays on its HUD and its " +
                       "particles, as it does with Debug.NoWind";
            if (WindAskedFor(o))
                return "WIND ON FOR THE DISC THE SELECTION ASKS FOR - " + Key(o) + " puts the game's own two wind " +
                       "terms on a disc flying a simulated path, and the hole's own wind stays in every flight the " +
                       "game's engine flies";
            if (KindOf(o) == FlightEngineKind.SimulatedPath)
                return "NO WIND IN THE FLIGHT THIS SELECTION FLYS - " + Key(o) + " flies a path the servers " +
                       "computed from a request that carries no wind field, so the disc flies still air whatever the " +
                       "hole's CourseCondition says. The hole's own wind is untouched for every disc the game's " +
                       "engine flies";
            return "WIND ON - the hole's own breeze and gusts are in every flight, as they always were";
        }

        /// <summary>
        /// The status HUD's engine line: which physics engine the app is loaded with, and the wind
        /// its option asks for as `TechDisc.ForceDisableWind` overrides it.
        ///
        /// One line, because the box is narrow - 410 px of body text at a 20 px font, about 41
        /// characters - and it sits above the throw's numbers: the label, the engine, and the air.
        /// The words are the short form of OptionText's phrases, which are the sentences the
        /// config card and every throw's log line carry; "the game's own physics engine exactly as
        /// installed" is a sentence for a screen you configure, and the scalar is a number the log
        /// line prints in full.
        ///
        /// The two Tech Disc options are told apart by the wind the way the disc feels it: "no
        /// wind" is the option that never asks for one, "wind off" is the option that asks and has
        /// it forced off by the box. Saying "no wind" for both would hide a switch that changes
        /// the flight.
        ///
        /// It is the engine the app is loaded with, not the engine one particular disc flew: the
        /// rule in Decide hands a game-controls swing and every putt back to the game's own
        /// engine, and the first thing a disc touches hands a borrowed engine back. Both are said
        /// in the throw's own log line, which is where a single throw's engine belongs.
        ///
        /// The tuned option is the one line that says more than the selection. With no tuning read,
        /// `TunedBaseGameEngine` has no numbers to put on a disc and flies the game's aerodynamics
        /// exactly as `GameEngineAsInstalled` does, so "tuned" on the line is the wrong half of a
        /// comparison: a person who moves the selection between two options and gets the same flight
        /// twice is told an option did something when what is missing is a file. `tuningRead` is
        /// whether TunedFlight holds tuning; every other option's line is what it has always been.
        ///
        /// The panel prints this line verbatim and tools\panel-test.cmd measures it against the
        /// box's width and states it option by option, which is why it is written here rather than
        /// in StatusHud.
        /// </summary>
        internal static string PanelEngineLine(FlightEngineOption o, bool forceDisableWind,
                                               bool tuningRead = true, string tier = null)
        {
            switch (o)
            {
                case FlightEngineOption.SimpleTunedBaseGame:
                    return "engine  game physics, speed " + SpeedScaleShort();
                case FlightEngineOption.TunedBaseGameEngine:
                    // 39 characters with the tier named, inside the box's ~41. The tier is the one the
                    // last disc on this option was looked up in, which is the disc the panel's other
                    // lines are about; before any throw there is no tier to name.
                    if (!tuningRead) return "engine  game physics, no tuning file";
                    return string.IsNullOrEmpty(tier) ? "engine  game physics, tuned"
                                                      : "engine  game physics, tuned " + tier;
                case FlightEngineOption.TechDiscNoWind:
                    return "engine  Tech Disc flight, no wind";
                case FlightEngineOption.TechDiscWithWind:
                    return forceDisableWind ? "engine  Tech Disc flight, wind off"
                                            : "engine  Tech Disc flight, with wind";
                default:
                    return "engine  game physics, as installed";
            }
        }

        /// <summary>
        /// What the tuned option lays on a disc, in the words a throw's log line carries: which set of
        /// numbers this mold was given, out of the file that was read, and whether they move anything.
        ///
        /// A tuned file holds a section for the molds fitted against flights of their own, a section
        /// for the three classes, and a base for everything else. A disc that lands on the base flies
        /// numbers fitted on other discs, and a disc that lands on numbers that are identity flies the
        /// game's aerodynamics as installed while the pane says "tuned". Both are reasons two throws of
        /// the same disc read as one flight, so the throw says which of the three answered.
        /// </summary>
        /// <param name="moldType">The mold the disc left with, as the file keys its sections.</param>
        /// <param name="source">The file the numbers came from.</param>
        /// <param name="which">`mold`, `class` or `base` - which of the file's three ways of answering
        /// this mold did.</param>
        /// <param name="moves">Whether those numbers differ from identity.</param>
        internal static string TunedNumbersText(string moldType, string source, string which, bool moves)
        {
            var m = string.IsNullOrEmpty(moldType) ? "this disc" : moldType;
            var f = string.IsNullOrEmpty(source) ? "the tuning" : source;
            // Which tier of plans\tuned-flight-every-disc.md's transform answered, said out because a
            // disc that landed on the base flies something nobody fitted, and a disc that landed on
            // the law flies numbers computed from its own mold rather than numbers fitted on it.
            var from = which == "correction" ? "its own correction in " + f + ", on top of the numbers of its class"
                       : which == "disc" ? "its own section in " + f + ", fitted on six throws of it or more,"
                                          + " so its curve side moved with its sideways accelerations"
                       : which == "mold" ? "its own section of " + f
                       : which == "class" ? "the section of its class in " + f
                       : which == "law" ? "the law of " + f + " - the two sideways accelerations computed from"
                                         + " its own mold numbers, on its own curve asset"
                       : "the base of " + f + ", because " + f + " holds no section for " + m;
            return "tuned flight: " + m + " flies " + from +
                   (moves ? ""
                          : " - these numbers are identity, so this disc flies the game's aerodynamics " +
                            "exactly as installed");
        }

        /// <summary>
        /// What a disc flies after the selection was moved to `o`, said at the press of the cycle key.
        ///
        /// The selection and the rule about which discs the selection is put on are two things, and a
        /// press with `TechDisc.AlwaysUseSelectedEngine` off leaves a swing of the game's own controls -
        /// and every putt - on the game's engine whatever it moves to. That is the state a person is in
        /// when pressing the engine key twice gives the same flight twice, so the press says it out of
        /// the same `Decide` the release calls, rather than naming the new option and leaving the rule
        /// to a throw that then does not fly it.
        /// </summary>
        /// <param name="tuningRead">Whether the tuned option has a tuning to lay on a disc; only that
        /// option reads it, and with nothing read the option flies as `GameEngineAsInstalled` does.</param>
        internal static string PressedReachText(FlightEngineOption o, bool forceDisableWind,
                                                bool forceAlways, bool puttingUsesSelected, bool tuningRead)
        {
            var tech = Decide(o, forceDisableWind, true, false, null, forceAlways, puttingUsesSelected, false, true);
            var swing = Decide(o, forceDisableWind, false, false, null, forceAlways, puttingUsesSelected, false, false);
            var putt = Decide(o, forceDisableWind, false, true, null, forceAlways, puttingUsesSelected, false, false);
            // A putt is two things: the game's own putt swing, which carries no throw whatever the
            // boxes say, and a Tech Disc throw made while the game is putting, which the putting box
            // keeps its own numbers on. The line names the first, because it is the one a person
            // swings, and adds the second only when the box makes it a Tech Disc throw.
            var techPutt = Decide(o, forceDisableWind, true, true, null, forceAlways,
                                  puttingUsesSelected, false, puttingUsesSelected);
            var sb = new System.Text.StringBuilder();
            sb.Append("what flies what from the next throw on: your Tech Disc throw - ").Append(Name(tech.Engine))
              .Append("; a swing of the in-game controls - ").Append(Name(swing.Engine))
              .Append("; a putt - ").Append(Name(putt.Engine))
              .Append(forceAlways || puttingUsesSelected ? "; a Tech Disc throw made in putting mode - "
                      + Name(techPutt.Engine) : "")
              .Append(" (").Append(AlwaysKey).Append(forceAlways ? " is on, so the selection is put on " +
                      "every disc it can be" : " is off, so the selection is put on your Tech Disc throws " +
                      "and putts thrown with them, not on a swing made with the game's own controls")
              .Append(')');
            if (KindOf(o) == FlightEngineKind.SimulatedPath && swing.Engine == FlightEngineKind.GameUnmodified)
                sb.Append(". A path is made from a throw's own numbers, so a swing of your own stays the " +
                          "game's throw and only the repeat key puts such a throw on a path");
            if (KindOf(o) == FlightEngineKind.TunedGameEngine && !tuningRead)
                sb.Append(". ").Append(PanelEngineLine(o, forceDisableWind, false))
                  .Append(" - no tuning was read, so this option flies the game's aerodynamics exactly as " +
                          "the option that moves nothing does, until tuned-flight.cfg is where it is looked for");
            return sb.ToString();
        }

        /// <summary>What an engine is, in the words the log and the panel use.</summary>
        internal static string Name(FlightEngineKind e)
        {
            switch (e)
            {
                case FlightEngineKind.SimpleTunedGameEngine:
                    return "the game's own physics engine with its throw speed times a gain fitted on " +
                           "that speed (" + SpeedScaleText() + ")";
                case FlightEngineKind.TunedGameEngine:
                    return "the game's own physics engine with the fitted tuning on it";
                case FlightEngineKind.SimulatedPath:
                    return "a Tech Disc simulated flight path";
                default:
                    return "the game's own physics engine, unmodified";
            }
        }

        /// <summary>The sentence said when a contact ends a borrowed engine. `what` is what the
        /// disc met, as the game named it.</summary>
        internal static string ContactRevertSentence(FlightEngineKind was, string what)
        {
            var met = string.IsNullOrEmpty(what) ? "something" : what;
            if (was == FlightEngineKind.SimpleTunedGameEngine)
                // Nothing is handed back: the scalar is on the release alone, and the game's own
                // aerodynamics have been flying this disc since the first frame of its flight.
                return "the disc came into contact with " + met + ", and there is nothing to hand back - " +
                       "the simple tune moved only the speed at the release (" + SpeedScaleShort() +
                       " over its fitted axis), so the game's own aerodynamics have flown this flight " +
                       "all along";
            return "the disc came into contact with " + met +
                   ", so from here the game's own physics engine, unmodified, flies it " +
                   "(" + Name(was) + " stopped at that contact)";
        }

        /// <summary>
        /// Whether these four numbers are inside the ranges the flight endpoint accepts. The API
        /// answers 400 naming a field that is out of range, so a request is built only from
        /// numbers that pass.
        /// </summary>
        internal static bool ValidNumbers(Dictionary<string, object> numbers, out string whyNot)
        {
            whyNot = null;
            if (numbers == null) { whyNot = "no flight numbers"; return false; }
            if (!Number(numbers, "speed", out var speed)) { whyNot = "no speed"; return false; }
            if (!Number(numbers, "glide", out var glide)) { whyNot = "no glide"; return false; }
            if (!Number(numbers, "turn", out var turn)) { whyNot = "no turn"; return false; }
            if (!Number(numbers, "weight", out var weight)) { whyNot = "no weight"; return false; }
            if (speed < SpeedMin || speed > SpeedMax) { whyNot = $"speed {speed:0.##} is outside {SpeedMin:0}..{SpeedMax:0}"; return false; }
            if (glide < GlideMin || glide > GlideMax) { whyNot = $"glide {glide:0.##} is outside {GlideMin:0}..{GlideMax:0}"; return false; }
            if (turn < TurnMin || turn > TurnMax) { whyNot = $"turn {turn:0.##} is outside {TurnMin:0}..{TurnMax:0}"; return false; }
            if (weight < WeightMinG || weight > WeightMaxG) { whyNot = $"weight {weight:0.##} g is outside {WeightMinG:0}..{WeightMaxG:0} g"; return false; }
            return true;
        }

        private static bool Number(Dictionary<string, object> o, string key, out double v)
        {
            v = double.NaN;
            if (o == null || !o.TryGetValue(key, out var raw)) return false;
            if (raw is double d) { v = d; return true; }
            if (raw is long l) { v = l; return true; }
            if (raw is int i) { v = i; return true; }
            if (raw is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p))
            { v = p; return true; }
            return false;
        }

        /// <summary>
        /// The four numbers a flight request needs, taken from the mold the game is throwing.
        /// The mold holds speed/glide/turn/fade and its mass in kilograms; the endpoint takes
        /// speed/glide/turn/weight with the weight in grams and has no fade field. A mold whose
        /// numbers fall outside the endpoint's ranges is said, not sent.
        /// </summary>
        internal static bool TryMoldNumbers(double speed, double glide, double turn, double massKg,
                                            out Dictionary<string, object> numbers, out string whyNot)
        {
            numbers = null;
            if (double.IsNaN(speed) || double.IsNaN(glide) || double.IsNaN(turn) || double.IsNaN(massKg))
            {
                whyNot = "the mold reports no speed, glide, turn or mass";
                return false;
            }
            var weightG = massKg * 1000.0;
            numbers = new Dictionary<string, object>
            {
                { "speed", speed },
                { "glide", glide },
                { "turn", turn },
                { "weight", weightG },
            };
            if (!ValidNumbers(numbers, out whyNot))
            {
                numbers = null;
                return false;
            }
            whyNot = null;
            return true;
        }

        /// <summary>Whether the numbers a path was asked for describe this mold - the check that
        /// says a path on hand belongs to the disc about to fly it.</summary>
        internal static bool NumbersMatch(Dictionary<string, object> asked,
                                          double speed, double glide, double turn, double massKg)
        {
            if (!TryMoldNumbers(speed, glide, turn, massKg, out var moldNumbers, out _)) return false;
            return Matches(asked, moldNumbers);
        }

        /// <summary>Whether two sets of flight numbers name the same disc.</summary>
        internal static bool Matches(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (a == null || b == null) return false;
            return Close(a, b, "speed", NumberTol) && Close(a, b, "glide", NumberTol) &&
                   Close(a, b, "turn", NumberTol) && Close(a, b, "weight", WeightTolG);
        }

        private static bool Close(Dictionary<string, object> a, Dictionary<string, object> b, string key, double tol)
        {
            if (!Number(a, key, out var x) || !Number(b, key, out var y)) return false;
            return Math.Abs(x - y) <= tol;
        }

        /// <summary>Four numbers as the log prints them: speed/glide/turn/weight.</summary>
        internal static string NumbersAsText(Dictionary<string, object> numbers)
        {
            if (numbers == null) return "none";
            var sb = new System.Text.StringBuilder();
            foreach (var k in new[] { "speed", "glide", "turn", "weight" })
            {
                if (Number(numbers, k, out var v))
                    sb.Append(v.ToString("0.##", CultureInfo.InvariantCulture));
                else sb.Append("none");
                sb.Append('/');
            }
            return sb.ToString().TrimEnd('/');
        }
    }
}
