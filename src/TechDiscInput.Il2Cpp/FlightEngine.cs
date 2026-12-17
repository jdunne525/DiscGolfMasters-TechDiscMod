// FlightEngine.cs - the config side of the rule in FlightRule.cs, and the contact that ends it.
//
// FlightRule.cs states the rule as bools and numbers so tools\panel-test.cmd can check every
// branch of it without the game. This file is the half that reads the real world: the engine the
// app's radio selects, the box that overrides it about the wind, the three switches a build before
// the selection wrote, the override box, the measurement-harness keys that say a session is
// testing an engine on purpose, and whether the disc about to fly left with a Tech Disc throw's
// numbers.
//
// The selection lives in one key, TechDisc.FlightEngine, and two things write it: the app's radio,
// and one key pressed in game - Controls.EngineKey, P by default, which moves the selection to the
// next option the panel lists and round again. A press writes the same key a radio writes, through
// the same writer in Plugin.cs, because a choice made on the tee that only lived in this session's
// memory would be gone on the next launch and would not match what the panel shows. Which discs
// that engine is put on is the rule below and nothing else: a press moves the selection, not the
// wind box, not the override box, not the rule. The
// three switches that selection replaced - TechDisc.SimulatedFlight, TechDisc.TunedFlight and
// TechDisc.SimulatedFlightWind - are still read, and they are still what the two engines drive: a
// config file that says one of them is on means that engine, because a harness cfg or a file an
// older build left was written to fly it, and silently reading it as the new default would change
// a flight nobody asked to have changed. The plugin writes those switches back to match the
// selection it settled on, so a config says one thing rather than two.
//
// The second key this file reads is Controls.ReplayKey, and it is the other half of the same
// question: a press throws the last throw again, on the engine selected now. That is only
// answerable here, because which engine a disc flies is decided at the release from the selection,
// and a repeated throw is the one throw whose numbers are already known - the three corrections
// were fitted against exactly such numbers, so there is nothing about a repeat that makes the
// selection wrong for it. Debug.EnableDebugControls is the switch on the keys that measure the game
// rather than play it, and it is read here because the repeat key does nothing with it off, and a
// box that named a key doing nothing would be the box saying something false about itself.
//
// It also owns the one rule that no config key can soften: a disc that comes into contact with
// anything goes back to the game's unmodified engine for the rest of that flight. The two
// engines hold their own state, so the contact is handed to both - SimulatedFlight gives the
// disc back, TunedFlight stops editing the game's aerodynamics - and each says so in its own
// words, once per flight.
//
// A contact in the first fraction of a second after the release is not treated as a contact:
// the disc starts inside the player's own collider, at the hand it was thrown from, and the
// game enables the disc's collider as it leaves. Treating that overlap as a hit would hand every
// disc back before it flew, which is a rule that silently does nothing.

using BepInEx.Configuration;
using System;
using System.Text;
using UnityEngine;

namespace TechDiscInput
{
    internal static class FlightEngine
    {
        /// TechDisc.AlwaysUseSelectedEngine: the override box. On, the engine the selection names
        /// flies every disc however it was thrown.
        internal static ConfigEntry<bool> AlwaysSelected;

        /// TechDisc.PuttingUsesSelectedEngine: the putting box. Off, the game's putting mode is the
        /// game's own throw - a Tech Disc thrown in it throws a game putt on the game's engine. On,
        /// a Tech Disc throw thrown in putting mode is thrown as the throw it was reported: its own
        /// numbers on the disc and the selected engine flying it. Putts made with the game's own
        /// controls are the game's either way, because they are not Tech Disc throws.
        internal static ConfigEntry<bool> PuttingSelected;

        /// TechDisc.FlightEngine: the app's selection, the one value the panel's radio writes.
        /// An empty or unknown value is no choice at all - see SelectedOption, which falls back on
        /// the three switches the selection replaced and then on FlightRule.DefaultOption.
        internal static ConfigEntry<string> OptionEntry;

        /// TechDisc.ForceDisableWind: the box that overrides the selection about the wind and about
        /// nothing else. On, the game's wind samples answer calm and no wind term is put on a
        /// simulated path, whichever option was chosen. It deliberately does not make a session a
        /// measurement run: a person who plays with the wind forced off still has their own swings
        /// and putts flown by the game's engine unmodified.
        internal static ConfigEntry<bool> WindOffOption;

        /// Controls.EngineKey: the key that cycles the selection in game, one press per option in
        /// the order the panel lists them. Empty names no key, and then the control panel's radio
        /// is the selection's only control. What a press writes is TechDisc.FlightEngine - the same
        /// one key the radio writes - which is why a press is kept: the choice goes into the file
        /// the next launch reads, not only into this session's memory.
        internal static ConfigEntry<string> CycleKeyEntry;

        /// Controls.ReplayKey: the key that throws the last throw again, one press per press, on the
        /// engine the selection holds at that moment. The throw it repeats is ThrowReplay's; what
        /// this file answers is which key carries the press and, when the name is empty or refused,
        /// that no key does.
        internal static ConfigEntry<string> ReplayKeyEntry;

        /// Debug.EnableDebugControls: the one switch on the controls that exist to measure the game
        /// rather than play it. On is the default and normal play, because those keys have been how
        /// a session is driven for as long as they existed; off is a play session saying so on
        /// purpose. The flight cycle key is deliberately not behind it: moving the engine is a play
        /// control, and the repeat key's own use - throw this throw on the other engine - needs it
        /// to work while the measuring keys are off.
        internal static ConfigEntry<bool> DebugControls;

        // The three switches the four radio options replaced. They are the runtime state the two
        // engines drive - the plugin keeps them equal to whatever the selection settled on - and
        // an on while the selection key names nothing is also a legacy config naming an engine.
        internal static ConfigEntry<bool> SimulatedFlightOption;
        internal static ConfigEntry<bool> TunedFlightOption;
        internal static ConfigEntry<bool> PathWindOption;

        /// Debug.TestFlightEngine: says in one key that this session is testing a flight engine,
        /// so the engine the selection names flies every throw of it - including a throw made with
        /// the game's own controls and every putt of it. The measurement-harness keys say the same
        /// thing and are read straight from the config; this key is for a session that measures
        /// flights without them, and it has no box in the panel.
        internal static ConfigEntry<bool> TestEngine;

        // The measurement harness, read only to answer "is this session measuring flights?".
        // Each of these is off or empty in normal play, and each one is a session that exists to
        // put two engines side by side, which is the case the task excepts.
        internal static ConfigEntry<bool> NoWind;
        internal static ConfigEntry<bool> RecordFlight;
        internal static ConfigEntry<bool> FixDisc;
        internal static ConfigEntry<string> WindOverride;
        internal static ConfigEntry<string> ThrowScriptFile;
        internal static ConfigEntry<string> AeroProbeFile;
        internal static ConfigEntry<string> AttitudeProbeFile;

        /// How long after the release a contact is still the disc leaving the hand rather than a
        /// hit. See the header; the overlap with the player at the release is measured to exist
        /// on this build, and a rule that fires at the release is a rule that never lets an
        /// engine fly anything.
        internal const double ReleaseContactGuardSec = 0.25;

        /// <summary>What TechDisc.FlightEngine holds, trimmed, or empty when the key is missing or
        /// its entry was never bound.</summary>
        internal static string RawOption() =>
            OptionEntry == null ? "" : (OptionEntry.Value ?? "").Trim();

        /// <summary>Whether the force-disable-wind box is on.</summary>
        internal static bool ForceDisableWind() => WindOffOption != null && WindOffOption.Value;

        /// <summary>Whether the "Selected engine for every throw" box is on.</summary>
        internal static bool AlwaysOn() => AlwaysSelected != null && AlwaysSelected.Value;

        /// The name Controls.EngineKey holds, trimmed, empty when the entry is missing or holds
        /// nothing.
        internal static string RawCycleKey() =>
            CycleKeyEntry == null ? "" : (CycleKeyEntry.Value ?? "").Trim();

        /// The name Controls.ReplayKey holds, trimmed, empty when the entry is missing or holds
        /// nothing.
        internal static string RawReplayKey() =>
            ReplayKeyEntry == null ? "" : (ReplayKeyEntry.Value ?? "").Trim();

        /// Debug.EnableDebugControls, on by default: a missing entry is the default rather than an
        /// off, because a switch nobody wrote should not take the keys away from the session.
        internal static bool DebugControlsOn() => DebugControls == null || DebugControls.Value;

        /// <summary>
        /// What a key entry's name means: the key it names and the input system's own word for it
        /// ("p", "Left-Arrow" and "left arrow" answer "P", "LeftArrow", "LeftArrow"), or the reason
        /// it names no key. The word is what the pane's note prints, so the box says the key rather
        /// than whatever spelling a config was edited with, and a name that is refused is said with
        /// the action that already owns that key.
        ///
        /// Which names are refused is FlightRule's reading - see TryKeyEntryName: a key this build
        /// already uses, a key the other entry holds, a name that is only digits (an enum parses "1"
        /// as the key whose value is 1, which is Space, so the person who wrote the digit key they
        /// wanted would press a key they did not write) and, for the repeat key, a key the shipped
        /// game binds - because that press swings a disc. What is left for this side is the one
        /// thing only the input system can answer: whether the name is one of its own.
        /// </summary>
        private static bool TryKeyName(ConfigEntry<string> entry, string entryKey, string siblingKey,
                                      string siblingName, bool refuseGameKeys, string namesHint,
                                      out UnityEngine.InputSystem.Key key, out string word,
                                      out string whyNot)
        {
            key = UnityEngine.InputSystem.Key.None;
            word = null;
            whyNot = null;
            var name = entry == null ? "" : (entry.Value ?? "").Trim();
            string normalized;
            if (!FlightRule.TryKeyEntryName(name, entryKey, siblingKey, siblingName, refuseGameKeys,
                                           out normalized, out whyNot))
                return false;
            try
            {
                var k = (UnityEngine.InputSystem.Key)Enum.Parse(typeof(UnityEngine.InputSystem.Key),
                                                               normalized, true);
                if (k == UnityEngine.InputSystem.Key.None)
                {
                    whyNot = "'" + name + "' is the name for no key";
                    return false;
                }
                if (!string.Equals(k.ToString(), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    whyNot = "'" + name + "' reads as the number " + (int)k + " rather than as a key " +
                             "name - the digit keys are Digit1 to Digit0, the numpad's Numpad0 to " +
                             "Numpad9, so name the key and not its number";
                    return false;
                }
                key = k;
                word = k.ToString();
                return true;
            }
            catch (Exception)
            {
                whyNot = "'" + name + "' is not a key name the input system knows - " + namesHint;
                return false;
            }
        }

        /// <summary>
        /// What Controls.EngineKey means: the key that moves the flight selection, or why it names
        /// none. The repeat key's name is passed as its sibling, so the two cannot both hold one
        /// key, and the game's own bindings are not refused here - see GameKeyUse for why only the
        /// repeat key refuses them.
        /// </summary>
        internal static bool TryCycleKey(out UnityEngine.InputSystem.Key key, out string word,
                                         out string whyNot) =>
            TryKeyName(CycleKeyEntry, FlightRule.EngineKeyKey, FlightRule.ReplayKeyKey, RawReplayKey(),
                       false,
                       FlightRule.DefaultEngineKey + ", G, F7, Tab or PageUp are names it reads, " +
                       "and empty asks for no cycle key at all",
                       out key, out word, out whyNot);

        /// <summary>
        /// What Controls.ReplayKey means: the key that throws the last throw again. With
        /// Debug.EnableDebugControls off there is no such key - the press is not read at all - and
        /// that is said as the reason, because it is the thing a person who cannot repeat a throw
        /// needs to be told, and because the pane's note drops the repeat half of its line rather
        /// than naming a key that does nothing.
        /// </summary>
        internal static bool TryReplayKey(out UnityEngine.InputSystem.Key key, out string word,
                                          out string whyNot)
        {
            if (!DebugControlsOn())
            {
                key = UnityEngine.InputSystem.Key.None;
                word = null;
                whyNot = FlightRule.DebugControlsKey + " is off, so no key repeats a throw - " +
                         "the harness keys are off with it, and turning it back on puts " +
                         FlightRule.ReplayKeyKey + " in charge again";
                return false;
            }
            return TryKeyName(ReplayKeyEntry, FlightRule.ReplayKeyKey, FlightRule.EngineKeyKey,
                              RawCycleKey(), true,
                              "G is the default and K, L, U, O and F7 are names it reads; a key the " +
                              "game binds is refused because this press swings a disc, and the refusal " +
                              "names what that key already does; empty asks for no repeat key at all",
                              out key, out word, out whyNot);
        }

        /// <summary>The key word the pane's note names, or null when no key cycles the selection -
        /// which is also why the note drops that part of its line.</summary>
        internal static string KeyWord()
        {
            if (!TryCycleKey(out _, out var word, out _)) return null;
            return word;
        }

        /// <summary>The key word the pane's note names for the repeat, or null when nothing carries
        /// it - no key named, a name refused, or Debug.EnableDebugControls off.</summary>
        internal static string ReplayKeyWord()
        {
            if (!TryReplayKey(out _, out var word, out _)) return null;
            return word;
        }

        // The name each of the two key entries was worked out from, the key it names, and whether
        // that name was usable. The frame loop asks for the keys every frame, so a name is read once
        // per distinct value; a config the control panel rewrote while the game ran is picked up by
        // the name changing, with no restart. Each cache is keyed on BOTH names, because each entry
        // refuses the key the other holds: a refusal caused by the other entry lifts when that entry
        // is moved, and a cache keyed on its own name alone would leave the first entry dead until
        // someone retyped it.
        private static string _cycleNameSeen;
        private static UnityEngine.InputSystem.Key _cycleKey = UnityEngine.InputSystem.Key.None;
        private static bool _cycleUsable;
        private static string _replayNameSeen;
        private static UnityEngine.InputSystem.Key _replayKey = UnityEngine.InputSystem.Key.None;
        private static bool _replayUsable;

        /// <summary>The KeyControl to watch this frame, or null when no key cycles the selection or
        /// the keyboard has none. Read once per name, for the reason above.</summary>
        internal static UnityEngine.InputSystem.Controls.KeyControl CycleKeyControl(
            UnityEngine.InputSystem.Keyboard kb)
        {
            if (kb == null) return null;
            var name = RawCycleKey() + "|" + RawReplayKey();
            if (name != _cycleNameSeen)
            {
                _cycleNameSeen = name;
                _cycleUsable = TryCycleKey(out var key, out _, out _);
                _cycleKey = _cycleUsable ? key : UnityEngine.InputSystem.Key.None;
            }
            if (!_cycleUsable) return null;
            // The keyboard's own lookup by key code. The proxies the November build generated
            // carried the indexer as the accessor `get_Item(Key)`; the interop the 2026-12-16
            // build's loader generated carries it as a C# indexer, whose accessor cannot be called
            // by name - so it is read with []. A key the layout does not carry answers null, which
            // is the same answer as a name that named no key.
            try { return kb[_cycleKey]; }
            catch (Exception) { return null; }
        }

        /// <summary>The KeyControl the repeat key is watched on this frame, or null when no key
        /// carries it. Same once-per-name reading as the cycle key, so a config edited while the
        /// game runs is picked up without a restart - including Debug.EnableDebugControls flipping,
        /// which is read as the empty name below and so reads as a name that changed.</summary>
        internal static UnityEngine.InputSystem.Controls.KeyControl ReplayKeyControl(
            UnityEngine.InputSystem.Keyboard kb)
        {
            if (kb == null) return null;
            // With the switch off the name is empty, which is a name other than any key's, so the
            // cache below recomputes when the switch flips in either direction.
            var name = (DebugControlsOn() ? RawReplayKey() : "") + "|" + RawCycleKey();
            if (name != _replayNameSeen)
            {
                _replayNameSeen = name;
                _replayUsable = TryReplayKey(out var key, out _, out _);
                _replayKey = _replayUsable ? key : UnityEngine.InputSystem.Key.None;
            }
            if (!_replayUsable) return null;
            try { return kb[_replayKey]; }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Said once at startup beside the flight lines: which key moves the selection, what one
        /// press does, and where the choice goes. A session whose engine line will not move is the
        /// wrong conclusion when the name was refused or left empty, so the refusal and its reason
        /// are logged as plainly as the key itself.
        /// </summary>
        internal static string CycleKeyText()
        {
            if (!TryCycleKey(out _, out var word, out var whyNot))
                return "ENGINE KEY OFF - " + whyNot + ". The control panel's four radios are the " +
                       "selection's only other control, and " + FlightRule.OptionKey + " holds what " +
                       "the next throw flies";
            return "ENGINE KEY: " + word + " moves the flight selection to the next option " +
                   "(" + FlightRule.EngineKeyKey + "), through the four the panel lists and round " +
                   "again - " + FlightRule.OptionKey + " is written on every press, so the choice " +
                   "is kept through a restart, the pane's engine line reads it, and the next throw " +
                   "flies it (a disc already in flight keeps the engine it left with, because the " +
                   "engine is decided at the release)";
        }

        /// <summary>
        /// Said once at startup beside the engine key's own line: which key throws the last throw
        /// again, what one press carries, and which engine a repeat flies. A session where no press
        /// repeats anything is the wrong conclusion to draw when the name was refused, left empty or
        /// sat on a key the game binds, or when Debug.EnableDebugControls is off, so the refusal and
        /// its reason are logged as plainly as the key itself.
        /// </summary>
        internal static string ReplayKeyText()
        {
            if (!TryReplayKey(out _, out var word, out var whyNot))
                return "REPEAT KEY OFF - " + whyNot + ". Nothing is remembered about a throw until one " +
                       "has flown, and the last throw that flew is what a press would repeat";
            return "REPEAT KEY: " + word + " throws the last throw again - the speed, spin, hyzer, nose, " +
                   "release angle above the aim and arm the last disc left with, however it was thrown " +
                   "(the game's own controls or your Tech Disc) - on the engine " + FlightRule.OptionKey +
                   " holds at that moment, not the engine that throw flew: the engine is decided at the " +
                   "release, so moving the selection with " + FlightRule.DefaultEngineKey + " and then " +
                   "pressing " + word + " flies the same throw on the other engine. " +
                   FlightRule.DebugControlsKey + " is the switch on this key and on the harness keys";
        }

        /// <summary>
        /// Said once at startup: whether the keys that measure or drive the game are read at all, and
        /// what stays read when they are not. A session where F9 does nothing is the wrong conclusion
        /// to draw when the switch is off, and a session where a measurement run's own file is
        /// expected to take the keys away is the wrong conclusion the other way - a run's switches are
        /// a run's setup rather than a press, so they are not this switch's to disarm.
        /// </summary>
        internal static string DebugControlsText()
        {
            var replay = ReplayKeyWord();
            return DebugControlsOn()
                   ? "DEBUG CONTROLS ON - F9, F10 and F12 are read, and " + FlightRule.ReplayKeyKey +
                     (replay == null ? " names no key, so nothing repeats a throw" : " (" + replay + ") throws " +
                     "the last throw again") + ". " + FlightRule.DebugControlsKey +
                     " = false reads none of them, and says so here"
                   : "DEBUG CONTROLS OFF - " + FlightRule.DebugControlsKey + " is off, so F9, F10, F12 and " +
                     FlightRule.ReplayKeyKey + " are not read at all: the game's own controls, the arrow " +
                     "keys, the side step and " + FlightRule.EngineKeyKey + " (" + (KeyWord() ?? "no key") +
                     ") are the whole interface, and no press swings a disc nobody swung. A measurement " +
                     "run's own switches (Debug.ThrowScriptFile, Debug.RecordFlight, Debug.NoWind) still " +
                     "do what their file asks, because those are a run's setup rather than a press";
        }

        /// <summary>
        /// The engine this session is set to fly discs on: the radio's value, or the engine the
        /// three switches of a build before the selection name when the radio names nothing, or
        /// FlightRule.DefaultOption when nothing is named at all.
        /// </summary>
        internal static FlightEngineOption SelectedOption() =>
            Effective(out _);

        /// <summary>The selection, and what decided it: null when the radio key named it, a
        /// sentence naming the old switch when one of those did. Said at startup when it was not
        /// the radio, because "I chose the base engine and the disc flew a path" is a wrong
        /// conclusion when a switch an older build left in the file is what answered.</summary>
        internal static FlightEngineOption Effective(out string saidBy) =>
            FlightRule.EffectiveOption(RawOption(),
                                       SimulatedFlightOption != null && SimulatedFlightOption.Value,
                                       TunedFlightOption != null && TunedFlightOption.Value,
                                       PathWindOption != null && PathWindOption.Value,
                                       out saidBy);

        /// <summary>The engine the selection names, whatever the wind box says.</summary>
        internal static FlightEngineKind Selected() => FlightRule.Selected(SelectedOption());

        /// <summary>Whether a disc flying this session has a wind in it: only the option that asks
        /// for one, and only while the force-disable box is off.</summary>
        internal static bool WindOnDisc() => FlightRule.WindFlies(SelectedOption(), ForceDisableWind());

        /// <summary>Whether this session is measuring flights on purpose, and the key that says
        /// so - named, because a run whose throws flew the tuned engine when the person expected
        /// the game's own is read from the log, and the log should say which key decided it. The
        /// list of keys is FlightRule's, so the panel names a session the same way the game does.</summary>
        internal static bool DebugMode(out string which) =>
            FlightRule.DebugMode((section, key) => Held(section, key), out which);

        /// <summary>What one of those keys holds, in the shape FlightRule asks it in: "true" or
        /// "false" for a switch, the text for a string, null where this side has no such key.</summary>
        private static string Held(string section, string key)
        {
            switch (section + "." + key)
            {
                case "Debug.TestFlightEngine": return TestEngine == null ? null : TestEngine.Value.ToString();
                case "Debug.ThrowScriptFile": return ThrowScriptFile == null ? null : ThrowScriptFile.Value;
                case "Debug.RecordFlight": return RecordFlight == null ? null : RecordFlight.Value.ToString();
                case "Debug.FixDisc": return FixDisc == null ? null : FixDisc.Value.ToString();
                case "Debug.NoWind": return NoWind == null ? null : NoWind.Value.ToString();
                case "Debug.WindOverride": return WindOverride == null ? null : WindOverride.Value;
                case "Debug.AeroProbeFile": return AeroProbeFile == null ? null : AeroProbeFile.Value;
                case "Debug.AttitudeProbeFile": return AttitudeProbeFile == null ? null : AttitudeProbeFile.Value;
                default: return null;
            }
        }

        /// <summary>Whether the disc about to fly left with a Tech Disc throw's numbers. Read from
        /// the launch state the release hook just wrote, so it is this disc's source and never a
        /// later one's. A harness row is a throw of the harness's own, and a measurement session is
        /// already the debug case above.</summary>
        internal static bool ThrownByTechDisc()
        {
            var s = LaunchState.Source ?? "";
            return s.StartsWith("techdisc throw", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether the disc about to fly left with a repeated throw's numbers. Read the same
        /// way ThrownByTechDisc is - from this disc's own launch state - because a press whose numbers
        /// a putt swing refused armed nothing on a disc, and the engine the selection holds is not what
        /// flies that swing. A repeat is a throw this harness made, so the rule that hands a
        /// game-controls swing back to the game's engine does not hold it: FlightRule.Decide says what
        /// a repeat flies instead.</summary>
        internal static bool ThrownByReplay() => ThrowReplay.IsRepeatSource(LaunchState.Source);

        /// <summary>
        /// Whether the game is putting with this swing. Two things say so and either one is enough:
        /// the throw the game built carries `isPutt`, and the game's own putting style is what the
        /// player is throwing with (InputHandler.IsPuttingStyleActive, which is the crosshair on
        /// screen and the style the swing's power curve comes from). The style is asked as well
        /// because a putt-shaped swing is a putt whatever the throw's own flag happened to say, and
        /// putting is the case the task names: the game's own engine flies it, unmodified.
        /// </summary>
        internal static bool Putting(bool throwIsPutt)
        {
            if (throwIsPutt) return true;
            try { return Dgm.InputHandler.IsPuttingStyleActive(); }
            catch (Exception) { return false; }
        }

        /// <summary>Whether the putting box is on.</summary>
        internal static bool PuttingUsesSelected() => PuttingSelected != null && PuttingSelected.Value;

        /// <summary>
        /// Whether this disc left with a throw the TechDisc servers can be asked about. A flight
        /// request is keyed by a throw id - `POST /v2/flights` is built from that throw's speed, spin,
        /// hyzer, nose and launch - and only an armed throw has one: a Tech Disc throw off the link, a
        /// throw `Controls.ReplayKey` restated, a harness row. A swing of the game's own controls
        /// reports its speed to this build only after the disc has left, so it has nothing to send,
        /// and that is why a path cannot be put on such a swing even when
        /// `TechDisc.AlwaysUseSelectedEngine` asks for the selection on every disc.
        /// </summary>
        internal static bool HasThrowToAskFor() => LaunchState.ThrownThrowId != null;

        /// <summary>
        /// Which engine flies this disc, and why. Called at the release by every engine, so they
        /// cannot disagree about one throw. The repeat key's throw is told here as well: the selection
        /// is read at the release, so a press made after the cycle key moved it flies the throw on the
        /// engine it moved to, which is the point of the key.
        /// </summary>
        internal static FlightDecision DecideForThrow(bool throwIsPutt)
        {
            DebugMode(out var debugKey);
            // The putting box overrides the putting half of the rule for a Tech Disc throw only: a
            // swing of the game's own controls is not made a Tech Disc throw by a switch, and the
            // rule hands that disc to the game whatever this box says.
            return FlightRule.Decide(SelectedOption(), ForceDisableWind(),
                                     ThrownByTechDisc(), Putting(throwIsPutt), debugKey,
                                     AlwaysOn(), PuttingUsesSelected(), ThrownByReplay(), HasThrowToAskFor());
        }

        /// <summary>What the disc touching something does: a borrowed engine stops holding it, and
        /// says so in its own log line. `what` is the object and layer the game named; `rb` is the
        /// rigidbody that met it, so a disc that is not the one flying - another player's disc
        /// rolling on the fairway, a throw's collisions after its flight ended - is not listened to.</summary>
        internal static void NoteContact(UnityEngine.Rigidbody rb, string what)
        {
            SimulatedFlight.NoteContact(rb, what);
            TunedFlight.NoteContact(rb, what);
        }

        /// <summary>
        /// The foliage sweep: a branch or a bush the disc banked off, which the disc's own collider
        /// reports no collision for. In normal play that is a contact and the game's unmodified
        /// engine takes the disc back. In a measurement run it is not: such a run decides what still
        /// counts as a clean flight with Debug.MaxFoliageHits, and a brush of grass that switched
        /// engines mid-flight would change the very flight the run is there to hold still.
        ///
        /// This one arrives with no rigidbody to match, so it is taken on faith: the game registers
        /// a foliage impact where a disc met foliage, and each engine still checks that it has a
        /// flight running and that the flight is past its release guard.
        /// </summary>
        internal static void NoteFoliageContact(float speed)
        {
            if (DebugMode(out _)) return;
            var what = "foliage (a brush at " +
                       speed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s)";
            SimulatedFlight.NoteContact(null, what);
            TunedFlight.NoteContact(null, what);
        }

        /// <summary>Said once at startup: the selection, what decided it, the rule, and the two
        /// switches that bend it. A disc that flies differently from the last run is the wrong
        /// conclusion if the override box was ticked, an old switch is holding an engine, or the
        /// wind box is what changed the air.</summary>
        internal static string StartupText()
        {
            var option = Effective(out var saidBy);
            var raw = RawOption();
            var sb = new StringBuilder();
            sb.Append(FlightRule.OptionText(option, ForceDisableWind()))
              .Append(" (TechDisc.FlightEngine = ").Append(FlightRule.Key(option)).Append(')');
            if (saidBy != null)
                sb.Append(" - taken from ").Append(saidBy).Append(", because ").Append(FlightRule.OptionKey)
                  .Append(" names nothing yet; the panel's radio writes that key");
            else if (raw.Length > 0 && !FlightRule.TryParseOption(raw, out _))
                // A name this build no longer offers is not read into the option nearest to it: it
                // is no choice, which is what every unknown value is, and the settle at startup
                // writes the key as whatever no choice settles on. Said here because a config that
                // stops meaning what it says is otherwise a flight that changed with no line
                // saying so.
                sb.Append(" - ").Append(FlightRule.OptionKey).Append(" holds '").Append(raw)
                  .Append("', which this build offers no engine under; the four it offers are ")
                  .Append(OptionNames()).Append(", so it is read as no choice and ").Append(FlightRule.OptionKey)
                  .Append(" is rewritten as ").Append(FlightRule.Key(option));
            sb.Append("; a disc thrown with the in-game controls flies the game's own physics engine unmodified, ")
              .Append("and so does every putt; the first thing the disc touches hands it back to that engine");

            if (AlwaysSelected != null && AlwaysSelected.Value)
                sb.Append(" - EXCEPT HERE: TechDisc.AlwaysUseSelectedEngine is on, so the selected engine flies " +
                          "every disc however it was thrown (a contact still hands it back)");
            else
                sb.Append(" (TechDisc.AlwaysUseSelectedEngine is off)");

            if (DebugMode(out var which))
                sb.Append(" - AND HERE: this session is measuring flights (" + which + "), so the selected engine " +
                          "flies every throw of it, however it was thrown (a contact still hands it back)");

            if (PuttingUsesSelected())
                sb.Append(" - AND HERE: TechDisc.PuttingUsesSelectedEngine is on, so a Tech Disc throw thrown in " +
                          "the game's putting mode is thrown as the throw it was reported - its own numbers on " +
                          "the disc and the selected engine flying it (a putt you swing with the game's own " +
                          "controls is still the game's own throw)");

            // A repeated throw is the one throw whose numbers already exist, so the selection is said
            // for it here: a press flies this engine however the throw it repeats was thrown, which is
            // what makes "throw it on the other engine" a thing the key can do at all.
            sb.Append(" - a throw repeated with ").Append(FlightRule.ReplayKeyKey)
              .Append(" flies this selection however the throw it repeats flew: a repeat carries a throw's")
              .Append(" own numbers, so the rule that hands a game-controls swing to the game's engine")
              .Append(" does not hold it");

            if (!DebugControlsOn())
                sb.Append(" - and ").Append(FlightRule.DebugControlsKey).Append(" is off, so the repeat key and the")
                  .Append(" harness keys are not read this session (the flight cycle key is not one of them:")
                  .Append(" moving the selection is a play control, and a repeat needs it)");

            if (FlightRule.KindOf(option) == FlightEngineKind.GameUnmodified)
                sb.Append(" - that option moves nothing, so every disc flies the game's own aerodynamics " +
                          "exactly as installed");
            return sb.ToString();
        }

        /// <summary>The four names this build offers for TechDisc.FlightEngine, in the order the
        /// panel lists them - the sentence that names a key value no engine answers to.</summary>
        private static string OptionNames()
        {
            var sb = new StringBuilder();
            foreach (var o in FlightRule.Options)
                sb.Append(sb.Length == 0 ? "" : ", ").Append(FlightRule.Key(o));
            return sb.ToString();
        }
    }
}
