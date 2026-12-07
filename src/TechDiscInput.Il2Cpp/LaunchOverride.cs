// Whether the mod touches a throw at all, and which numbers it puts on the disc.
//
// Two rules live here, both of them the answer to "I'm playing with the mouse and the disc
// flew like a drive when I was putting":
//
//   * nothing armed means nothing written. The values live here only while something put
//     them on the override - a Tech Disc throw the link brought back, or Launch.Enabled with
//     the config file's values - and with neither armed the game's own launch state stands.
//     There is no switch for the throw source: the Tech Disc is the source, and the way to
//     play with nothing written is to have nothing armed (or to take the plugin out with
//     tools\mod.cmd uninstall);
//   * a swing the game is putting with takes only a putt's numbers. A putt's speed comes
//     from the distance to the basket, and the four numbers a Tech Disc drive reports
//     describe a drive, so they are never written onto one; a Tech Disc putt keeps its own
//     numbers, because those are the putt's;
//   * TechDisc.PuttingUsesSelectedEngine is the one exception, and it is armed-only: with it on,
//     the numbers a Tech Disc throw brought are written even while the game is putting, because
//     that option asks for the throw the person made rather than for a putt the game invented.
//     The config file's own Launch.* values are not such a throw, so a harness's Launch.Enabled
//     still refuses to write onto a putt swing with that key on - a run that wants a putt's
//     numbers names a putt.
//
// The numbers a Tech Disc throw brought are held here, in memory, for the one disc that
// flies with them. They are deliberately NOT the Launch.* config entries: BepInEx saves
// those to com.techdisc.input.cfg, so writing a throw onto them left that throw's speed in
// the file, and the next session threw every disc at it - including every putt. That is
// what this class exists to stop.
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

        /// Drop what is armed: the throw flew, a putt took the disc, or the link stopped.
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
        /// Whether a swing the game is putting with may take these numbers: the throw the Tech Disc
        /// reported is itself a putt, or <c>TechDisc.PuttingUsesSelectedEngine</c> is on and a Tech
        /// Disc throw is what is armed. The option is read together with <see cref="Armed">Armed</see>
        /// because it asks about a Tech Disc throw - a swing with nothing armed is the game's own
        /// swing whatever the box says, and the config file's Launch.* values are not an armed throw.
        /// </summary>
        /// <param name="armedIsPutt">The throw the Tech Disc reported is itself a putt.</param>
        /// <param name="puttingUsesSelected">TechDisc.PuttingUsesSelectedEngine, read live at the
        /// release by the same call that asks the engine rule, so the two halves of one throw
        /// cannot disagree about a config edited while a game runs.</param>
        internal static bool ThrowIsTakenOnAPuttSwing(bool armedIsPutt, bool puttingUsesSelected) =>
            armedIsPutt || (puttingUsesSelected && Armed);

        /// <summary>
        /// Does the mod write on this throw?
        /// </summary>
        /// <param name="overrideEnabled">Launch.Enabled, the config master switch or the F10
        /// hold. It is the only way the config file's values reach a disc.</param>
        /// <param name="putting">The swing the game is putting with.</param>
        /// <param name="armedIsPutt">The throw the Tech Disc reported is itself a putt, so
        /// those numbers are the putt's own and the swing may take them.</param>
        /// <param name="puttingUsesSelected">TechDisc.PuttingUsesSelectedEngine: a Tech Disc throw
        /// thrown in the game's putting mode keeps its own numbers. Off is normal play, which is why
        /// it is optional: every call that does not name it asks the rule as the game ships it.</param>
        internal static bool Writes(bool overrideEnabled, bool putting, bool armedIsPutt,
                                    bool puttingUsesSelected = false)
        {
            // Nothing armed - no Tech Disc throw, and Launch.Enabled off - is the game's own
            // throw, whatever the Launch.* keys hold.
            if (!(overrideEnabled || Armed)) return false;
            if (putting && !ThrowIsTakenOnAPuttSwing(armedIsPutt, puttingUsesSelected)) return false;
            return true;
        }

        /// <summary>A swing the game is putting with is the game's own throw - unless the
        /// throw the Tech Disc reported is a putt too, in which case its numbers are the
        /// putt's numbers, or unless TechDisc.PuttingUsesSelectedEngine is on and a Tech Disc
        /// throw is armed, in which case the disc takes the throw it was thrown with.</summary>
        internal static bool LeftToTheGame(bool putting, bool armedIsPutt,
                                           bool puttingUsesSelected = false) =>
            putting && !ThrowIsTakenOnAPuttSwing(armedIsPutt, puttingUsesSelected);

        /// <summary>The value that goes onto the disc: what the Tech Disc throw armed, or
        /// the config value when nothing is armed. Unset passes through as Unset, which the
        /// caller reads as "the game's own value throws".</summary>
        internal static float Effective(float armed, float configured) =>
            armed != Unset ? armed : configured;
    }
}
