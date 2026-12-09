// SimpleTune.cs - the selection that moves one number: the speed a disc leaves with.
//
// TechDisc.FlightEngine = SimpleTunedBaseGame is the app's first option and the one it starts on.
// It asks for the game's own physics engine with the throw's speed multiplied by the gain
// FlightRule.SimpleTuneSpeedScale reads off that speed, and nothing else moved: the game's own
// DiscFlightBehaviour flies the disc, this hole's wind is in that flight, the disc rolls on this
// hole's terrain, the game grounds it, scores it and takes the lie. There is no fitted coefficient
// in it and no request to the TechDisc servers, so the whole of the difference is the mph on the
// release - which is why the gain is four numbers in FlightRule.cs rather than a table of
// coefficients in a cfg file: a law a person can read off a throw.
//
// The gain is read at the speed the disc was about to leave with, not at a constant. It replaced a
// single x1.1, which could not hold the disc it was fitted for: the game's own `Pure` putter mold,
// scored against TechDisc flights asked with that mold's own numbers (3/3/-1/175 - one disc on both
// sides of the comparison), lands 0.6 m short of its own flight at 20 mph and 17 m short at 100 mph,
// so one number was wrong at one end by several metres. analysis\simple-tune\fit-report.md is that
// fit, with the spot check of the law against faster discs beside it - a gain fitted on a putter
// overshoots the game's speed-7 and speed-13 molds, which is the limitation of one law on every
// disc.
//
// One prefix on DiscBehaviour.Throw, at normal priority, which is after LaunchTuner's own prefix
// on the same method (Priority.High): a Tech Disc throw's numbers, or the Launch.* keys', are on
// the Throw by the time this runs, so the gain multiplies the speed this disc was actually
// given rather than the speed the game guessed at before the mod touched it.
//
// The game welds spin to speed - PlayerDrive takes launchRPM from Huckit.MPHtoRPM of the throw's
// own mph, measured at 53.1 mph -> 1079.3 RPM, the 20.3 RPM per mph the shipped formula gives -
// so a disc left faster gets the spin the game would have given a disc leaving at that speed.
// Leaving the old RPM on a faster disc would be a launch state that describes two different
// throws, which is exactly what LaunchTuner's own speed scalar says about itself.
//
// The gain is on the release alone, so the rule that hands every other borrowed engine back to
// the game at the first touch has nothing to take back here. FlightRule.ContactRevertSentence
// says that rather than claiming a handback that does not exist.

using Dgm;
using HarmonyLib;
using System;
using UnityEngine;

namespace TechDiscInput
{
    /// <summary>The simple tune's scalar, put on the Throw at the release. Nothing else in the
    /// mod reads this class: the selection is decided in FlightRule.cs, which is what the two
    /// other engines and the log sentences ask as well.</summary>
    [HarmonyPatch]
    internal static class SimpleTune
    {
        /// How many releases this session took the gain. Said at startup and at each throw: a
        /// patch that binds and never runs is this build's known hazard, and a selection that
        /// moved nothing would read as a throw that simply went further than expected.
        private static int _applied;

        /// <summary>Whether this disc's release takes the gain: the same FlightRule answer the
        /// log prints, so a disc cannot be tuned by one engine and gain-tuned by another.</summary>
        internal static bool AppliesTo(Throw t) =>
            t != null && FlightEngine.DecideForThrow(t.isPutt).Engine == FlightEngineKind.SimpleTunedGameEngine;

        /// <summary>What this session throws on, said once at startup: the gain, what it is put
        /// on, and what is left alone. A throw that carries further than the last run's is read as
        /// the game having changed unless the record says a gain was on the release.</summary>
        internal static string StartupText()
        {
            if (FlightEngine.Selected() != FlightEngineKind.SimpleTunedGameEngine)
                return "not selected - the selection " + FlightRule.Key(FlightEngine.SelectedOption()) +
                       " moves no speed on the release, so this prefix touches no disc";
            return "the game's own physics engine, with the speed at the release times a gain fitted on " +
                   "that speed (" + FlightRule.SpeedScaleText() + ") on it and nothing else moved " +
                   "(TechDisc.FlightEngine = " + FlightRule.Key(FlightEngine.SelectedOption()) +
                   ", the numbers are " + FlightRule.SimpleTuneKey + " in FlightRule.cs and there is no " +
                   "key for them, because this option is that law): " +
                   "the game's aerodynamics, this hole's wind, this hole's terrain, the spin the " +
                   "game welds to that speed and the game's own scoring all fly the disc as they do with no " +
                   "selection at all. It is put on a disc thrown with your Tech Disc; a disc thrown with the " +
                   "game's own controls, and a putt, leave at the speed the game gave them, unless " +
                   "TechDisc.AlwaysUseSelectedEngine or an armed measurement run says otherwise. The gain is " +
                   "on the release only, so a disc that touches something has nothing to hand back - the " +
                   "game's own aerodynamics have flown it from the first frame of its flight";
        }

        /// <summary>The one number this selection moves, put on the Throw after every launch value
        /// the mod writes has been written.</summary>
        [HarmonyPatch(typeof(DiscBehaviour), nameof(DiscBehaviour.Throw))]
        internal static void Prefix(Throw t)
        {
            try
            {
                if (!AppliesTo(t)) return;
                var was = t.launchSpeed;
                // The gain is read at the speed this disc was about to leave with, which is the
                // speed the launch override left on the Throw - not the swing's raw mph.
                var scale = (float)FlightRule.SimpleTuneSpeedScale(was);
                if (Math.Abs(scale - 1f) < 1e-4f) return;    // 1.0 is the game's own speed

                var now = was * scale;
                t.launchSpeed = now;

                // The spin the game would have welded to this speed, from the same helper the
                // launch override uses for its own scalar. Unset means the game's formula is not
                // reachable in this build, and then the throw keeps the RPM the game computed.
                var welded = TechDiscInputPlugin.LaunchTuner.SpeedToRpm(now);
                if (welded != LaunchOverride.Unset) t.launchRPM = welded;

                _applied++;
                TechDiscInputPlugin.Log.LogInfo(
                    $"simple tune: mph {was:0.0} -> {now:0.0} (x{scale:0.000} at {was:0.0} mph), the speed at " +
                    "the release and nothing else" +
                    (welded != LaunchOverride.Unset ? $", rpm welded to it at {welded:0.0}" : ", rpm left as the " +
                     "game computed it because its speed-to-spin formula is not reachable here") +
                    $" ({FlightRule.Key(FlightEngine.SelectedOption())})");
            }
            catch (Exception e)
            {
                // A release that could not be read is a release thrown as the game threw it, said
                // rather than swallowed: a gain that failed silently would be a flight nobody
                // knows the speed of.
                TechDiscInputPlugin.Log.LogWarning($"simple tune: this throw was left to the game's own speed - {e.Message}");
            }
        }
    }
}
