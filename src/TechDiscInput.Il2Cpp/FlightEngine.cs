// FlightEngine.cs - the config side of the rule in FlightRule.cs, and the contact that ends it.
//
// FlightRule.cs states the rule as bools and numbers so tools\panel-test.cmd can check every
// branch of it without the game. This file is the half that reads the real world: the two flight
// switches, the override box, the measurement-harness keys that say a session is testing an
// engine on purpose, and whether the disc about to fly left with a Tech Disc throw's numbers.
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
        /// TechDisc.AlwaysUseSelectedEngine: the override box. On, the engine the two flight
        /// switches select flies every disc however it was thrown.
        internal static ConfigEntry<bool> AlwaysSelected;

        /// Debug.TestFlightEngine: says in one key that this session is testing a flight engine,
        /// so the selected engine flies every throw of it - including a throw made with the game's
        /// own controls and every putt of it. The measurement harness keys say the same thing;
        /// this is the key for a session that measures flights without them.
        internal static ConfigEntry<bool> TestEngine;

        // The two flight switches, read for the selected engine. Same entries SimulatedFlight and
        // TunedFlight drive.
        internal static ConfigEntry<bool> SimulatedFlightOption;
        internal static ConfigEntry<bool> TunedFlightOption;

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

        /// <summary>The engine the two boxes select.</summary>
        internal static FlightEngineKind Selected() =>
            FlightRule.Selected(SimulatedFlightOption != null && SimulatedFlightOption.Value,
                                TunedFlightOption != null && TunedFlightOption.Value);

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

        /// <summary>Which engine flies this disc, and why. Called at the release by both engines,
        /// so the two cannot disagree about one throw.</summary>
        internal static FlightDecision DecideForThrow(bool throwIsPutt)
        {
            DebugMode(out var debugKey);
            return FlightRule.Decide(SimulatedFlightOption != null && SimulatedFlightOption.Value,
                                     TunedFlightOption != null && TunedFlightOption.Value,
                                     ThrownByTechDisc(), Putting(throwIsPutt), debugKey,
                                     AlwaysSelected != null && AlwaysSelected.Value);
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

        /// <summary>Said once at startup: the rule, and the two switches that bend it. A disc that
        /// flies differently from the last run is the wrong conclusion if the override box was
        /// ticked and nobody said so.</summary>
        internal static string StartupText()
        {
            var sb = new StringBuilder();
            sb.Append("a disc thrown with a Tech Disc throw flies ").Append(FlightRule.Name(Selected()))
              .Append("; a disc thrown with the in-game controls flies the game's own physics engine unmodified, ")
              .Append("and so does every putt; the first thing the disc touches hands it back to that engine");

            if (AlwaysSelected != null && AlwaysSelected.Value)
                sb.Append(" - EXCEPT HERE: TechDisc.AlwaysUseSelectedEngine is on, so the selected engine flies " +
                          "every disc however it was thrown (a contact still hands it back)");
            else
                sb.Append(" (TechDisc.AlwaysUseSelectedEngine is off)");

            if (DebugMode(out var which))
                sb.Append(" - AND HERE: this session is measuring flights (" + which + "), so the selected engine " +
                          "flies every throw of it, however it was thrown (a contact still hands it back)");

            if (Selected() == FlightEngineKind.GameUnmodified)
                sb.Append(" - with both flight switches off there is nothing selected, so every disc flies the " +
                          "game's own aerodynamics exactly as installed");
            return sb.ToString();
        }
    }
}
