// The game's throwing styles, which arm each one throws with, and the twin a switch moves to.
//
// The shipped game lines a player up for a throw with one static field: `Dgm.InputHandler.
// CurrentInputStyle`, an `InputStyle` value. It is the game's own answer to "which arm is
// this throw thrown with", because the style decides the `PlayerThrow` asset the disc is
// built from - `PlayerBehaviour` holds `standstillThrow`, `standstillForehandThrow`,
// `runupThrow`, `runupForehandThrow`, `kneeBackhandThrow` and `kneeForehandThrow` and picks
// one of them in `GetActiveThrowType` - and it is what the game's own `F` key (the
// `ForhandToggle` action) moves: measured on the shipped build, one injected `f` flipped the
// released disc from `Throw.forehand=False` to `Throw.forehand=True`. `SetInputStyle` is that
// switch's entry point, so a mod that wants the game's forehand asks the game for it.
//
// The enum is the game's, so this file states its values as plain integers and the rule as
// plain functions: `src\TechDiscPanelCheck` compiles it and `tools\panel-test.cmd` checks the
// twins without Unity, which is the only way the table can be checked at all. The numbers are
// the enum's own, read from this build's metadata dump (`tools\gen-proxies.ps1 -DiffableCs`,
// `Dgm/InputHandler.cs`), and `Name` says them the way the enum names them so a log line can
// be read against that dump.
//
// Only three stances have a backhand and a forehand style to move between: standstill, runup
// and knee. The putting styles are a swing of their own, and the sidestep styles belong to the
// game's lean-out (there is `Sidestep_forehandRight` and no backhand twin named for it), so
// `Twin` answers -1 for them and the switch leaves them alone rather than guessing a stance.

using System.Collections.Generic;

namespace TechDiscInput
{
    internal static class ArmStyleRule
    {
        // The InputStyle values of this build, by name. A style the build does not name
        // (someone's mod, a later build) is -1 territory: unknown, and left alone.
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            { 0, "Standstill_backhand" },
            { 1, "Standstill_forehand" },
            { 2, "Runup_backhand" },
            { 3, "Runup_forehand" },
            { 4, "Putting_Push" },
            { 5, "Putting_Spin" },
            { 6, "Putting_Jump" },
            { 7, "Sidestep_patentPending" },
            { 8, "Sidestep_forehandRight" },
            { 9, "Sidestep_straddlePuttLeft" },
            { 10, "Sidestep_straddlePuttRight" },
            { 11, "Sidestep_straddleSpinputtLeft" },
            { 12, "Sidestep_straddleSpinputtRight" },
            { 13, "Knee_backhand" },
            { 14, "Knee_forehand" },
            { 15, "Knee_putt_Push" },
            { 16, "Knee_putt_Spin" },
        };

        // The stances with two arms, as (backhand, forehand). A stance with one style only is
        // not in it, because there is nothing to switch to.
        private static readonly int[][] ArmPairs =
        {
            new[] { 0, 1 },     // standstill
            new[] { 2, 3 },     // runup
            new[] { 13, 14 },   // knee
        };

        /// <summary>The style's own name, or "style &lt;code&gt;" for a code this build does
        /// not name - a log line says what it saw rather than inventing a name.</summary>
        internal static string Name(int style)
        {
            string n;
            return Names.TryGetValue(style, out n) ? n : "style " + style;
        }

        /// <summary>Which arm a style throws with: true forehand, false backhand, null when
        /// the style names no arm - a putt swing or a sidestep is not an arm choice.
        /// `Sidestep_forehandRight` is said as forehand because its name says the arm it
        /// throws with, even though it has no twin to switch to.</summary>
        internal static bool? ArmOf(int style)
        {
            foreach (var p in ArmPairs)
            {
                if (style == p[1]) return true;
                if (style == p[0]) return false;
            }
            // The one style outside the pairs that names an arm in its own name.
            return style == 8 ? true : (bool?)null;
        }

        /// <summary>
        /// The style to line the player up in for the arm they should throw with: the twin of
        /// `style` in the same stance. It returns the style unchanged when it already is the
        /// wanted arm - standing in it is not a switch - and -1 when this style has no twin,
        /// which is the game's own answer for "this stance has no other arm".
        /// </summary>
        internal static int Twin(int style, bool wantForehand)
        {
            foreach (var p in ArmPairs)
            {
                if (style != p[0] && style != p[1]) continue;
                return style == (wantForehand ? p[1] : p[0]) ? style : (wantForehand ? p[1] : p[0]);
            }
            return -1;
        }

        /// <summary>The one-word name of an arm, for the panel and the log.</summary>
        internal static string ArmWord(bool forehand) => forehand ? "forehand" : "backhand";

        /// <summary>Whether a style is one the game can be lined up in while a shot is being
        /// thrown - a stance with both arms. The switch asks this before it asks for a twin,
        /// so a putt or sidestep style is left to the game rather than answered with -1.</summary>
        internal static bool HasTwoArms(int style)
        {
            foreach (var p in ArmPairs)
                if (style == p[0] || style == p[1]) return true;
            return false;
        }
    }
}
