// Whether the mod touches a throw at all, and which numbers it puts on the disc.
//
// Two rules live here, both of them the answer to "I'm playing with the mouse and the disc
// flew like a drive when I was putting":
//
//   * the throw source decides. With TechDisc.Enabled off - the box on the left says GAME
//     CONTROLS - the person is throwing with the mouse or gamepad and the game's own launch
//     state stands, whatever the config file holds. A stale config from a test run cannot
//     change a throw someone is making by hand;
//   * a swing the game is putting with takes only a putt's numbers. A putt's speed comes
//     from the distance to the basket, and the four numbers a Tech Disc drive reports
//     describe a drive, so they are never written onto one; a Tech Disc putt keeps its own
//     numbers, because those are the putt's.
//
// The numbers a Tech Disc throw brought are held here, in memory, for the one disc that
// flies with them. They are deliberately NOT the Launch.* config entries: BepInEx saves
// those to com.techdisc.input.cfg, so writing a throw onto them left that throw's speed in
// the file - the next session, with the source back on IN GAME CONTROLS, threw every disc
// at the last Tech Disc throw's speed. That is what this class exists to stop.
//
// No Unity or BepInEx type appears in this file on purpose: src\TechDiscPanelCheck compiles
// it and checks both rules without the game (tools\panel-test.cmd).

namespace TechDiscInput
{
    internal static class LaunchOverride
    {
        /// "Leave the game's value alone", the same sentinel the Launch.* config keys use.
        internal const float Unset = float.MinValue;

        // What the last Tech Disc throw armed. Unset in a field means that throw did not
        // report that value, so the game's own (or, for a harness run, the config's) stands.
        internal static bool Armed;
        internal static string ThrowId;
        internal static float SpeedMph = Unset;
        internal static float HyzerAngle = Unset;
        internal static float NoseAngle = Unset;
        internal static float LaunchAngle = Unset;
        internal static float SpinRpm = Unset;

        /// Put one of a throw's values on the override. Called by TechDiscLink through the
        /// writer TechDiscThrowState.ApplyInputs hands it, so the mapping the panel prints
        /// and the value on the disc are the one mapping.
        internal static void Arm(string apiName, float value)
        {
            switch (apiName)
            {
                case "speedMph": SpeedMph = value; break;
                case "hyzerAngle": HyzerAngle = value; break;
                case "noseAngle": NoseAngle = value; break;
                case "launchAngle": LaunchAngle = value; break;
                case "spinRpm": SpinRpm = value; break;
                default: return;      // a value the game has no field for (wobble) is not armed
            }
            Armed = true;
        }

        /// Drop what is armed: the throw flew, the source was switched back to the game's
        /// controls, a putt took the disc, or the link stopped.
        internal static void Clear()
        {
            Armed = false;
            ThrowId = null;
            SpeedMph = Unset;
            HyzerAngle = Unset;
            NoseAngle = Unset;
            LaunchAngle = Unset;
            SpinRpm = Unset;
        }

        /// <summary>
        /// Does the mod write on this throw?
        /// </summary>
        /// <param name="techSourceOn">TechDisc.Enabled - the throw source is TECH DISC.</param>
        /// <param name="harnessAllowed">Debug.LaunchOverrideInGameControls - the calibration
        /// runs that measure the four values with the link off. Off by default, so a person
        /// playing with the game's own controls never has the mod writing on their throw.</param>
        /// <param name="overrideEnabled">Launch.Enabled, the config master switch or the F10 hold.</param>
        /// <param name="putting">The swing the game is putting with.</param>
        /// <param name="armedIsPutt">The throw the Tech Disc reported is itself a putt, so
        /// those numbers are the putt's own and the swing may take them.</param>
        internal static bool Writes(bool techSourceOn, bool harnessAllowed, bool overrideEnabled,
                                    bool putting, bool armedIsPutt)
        {
            if (!(techSourceOn || harnessAllowed)) return false;
            if (!(overrideEnabled || Armed)) return false;
            // A Launch.Enabled a test run left switched on must not reach a throw made with
            // the game's own controls: only the harness key lets the config through then.
            if (!techSourceOn && overrideEnabled && !harnessAllowed) return false;
            if (putting && !armedIsPutt) return false;
            return true;
        }

        /// <summary>A swing the game is putting with is the game's own throw - unless the
        /// throw the Tech Disc reported is a putt too, in which case its numbers are the
        /// putt's numbers and the disc may take them.</summary>
        internal static bool LeftToTheGame(bool putting, bool armedIsPutt) => putting && !armedIsPutt;

        /// <summary>The value that goes onto the disc: what the Tech Disc throw armed, or
        /// the config value when nothing is armed. Unset passes through as Unset, which the
        /// caller reads as "the game's own value throws".</summary>
        internal static float Effective(float armed, float configured) =>
            armed != Unset ? armed : configured;
    }
}
