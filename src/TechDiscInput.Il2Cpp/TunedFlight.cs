// TunedFlight.cs - the option that flies the disc on the game's own aerodynamics, tuned.
//
// This is the option the task asked for: not the simulated path of TechDisc.SimulatedFlight, but
// the game's own flight engine - DiscFlightBehaviour.FixedUpdate, its lift along the disc's own
// curve asset, its drag, its pitching moment, its spin bleed, its wind push and its PhysX - with
// a handful of numbers moved on top of it. The numbers come from
// analysis\tuned-physics\tuned-flight.cfg, which src\TechDiscPhysics fitted against the flights
// the measurement harness saved: the game's own recorded flights first, then the flights the
// TechDisc simulation returned for the same releases. The tuning is read as an edit of what the
// game does today, so an untouched file leaves a normal round exactly as Steam installed it.
//
// Ten numbers, five patched methods, each one the game's own seam:
//   DiscFlightCurves.GetCl/GetCd/GetCm   the coefficient the game just read, scaled, and the
//                                        angle it was read at, shifted
//   DiscFlightBehaviour.AngularDragForce the spin bled per step and the transverse spin damped
//                                        per step, in the game's own shapes
//   DiscFlightBehaviour.Throw            the mold's inertia tensor, scaled
//   DiscFlightBehaviour.FixedUpdate      the mold's turn and fade, as sideways acceleration
//
// Two of those seams moved. DiscFlightBehaviour.AngleOfAttack and SetInertiaTensor are the
// methods that compute the angle and write the tensor, and both were patched first and measured
// to fire 0 times: each is a few lines and this build's IL2CPP compiles them into their callers,
// so Harmony replaced a body nobody calls. The angle now goes on the three curve reads that use
// it and the tensor on the Throw that writes it - the same two edits, at the two places the game
// really does go through.
//
// The last one is the only term the shipped aerodynamics do not have. The game has no turn or
// fade number in its flight: a disc turns there because its pitching moment precesses, and the
// mold's turn and fade exist only in TechDisc's model - which is why a Captain (turn -2) drifts
// to the thrower's LEFT in game and to the RIGHT in the server's flight, the thing the flight
// comparison found. The term is the server's shape: turn while the disc is near its release
// speed, fade as it loses it, both needing spin to exist at all. With both coefficients 0 the
// term is nothing, which is the game as it flies today.
//
// Wind is untouched. WindPushForce and AirSpeed run as shipped, so a breeze on the hole still
// moves a tuned disc; the tuning was fitted with Debug.NoWind so that wind is not baked into it.
// A disc flown on a simulated path is the other case: its aerodynamics are skipped, and
// TechDisc.SimulatedFlightWind puts two of the game's own wind terms back by hand - see
// WindDrift.cs for which two, and for why the lift half of the airspeed term cannot be put back
// on a path.
//
// On this IL2CPP build a patch on a MonoBehaviour's own message is the one kind measured to load
// and never run, which is why every patch here counts the frames it fired and StartupText says
// the count: a tuned flight that never fired would look like a disc that simply flies badly.
//
// Which discs the tuning is put on is FlightRule's call, not this file's: the tuning goes on a
// disc thrown with a Tech Disc throw, and on nothing else while the override box is off and no
// measurement run is armed. A disc thrown with the in-game controls and a putt fly the game's own
// aerodynamics unmodified, because the ten numbers here are a correction fitted against Tech Disc
// flights and they know drive-shaped throws - putting one of those on the game's own swing, or on
// a putt, is the same mistake the launch numbers were made for. The measurement runs are the
// exception the task names: they throw with the game's own controls on purpose, and the engine
// under test is what they are throwing. And a disc that touches something stops being tuned for
// the rest of that flight - NoteContact below.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Dgm;
using HarmonyLib;
using TechDiscPhysics;
using UnityEngine;

namespace TechDiscInput
{
    internal static class TunedFlight
    {
        /// <summary>TechDisc.TunedFlight: the switch that names this engine in a config written
        /// before the radio selection existed. The plugin keeps it equal to the selection it
        /// settled on, and FlightEngine.TunedFlightOption is this same entry, read as the fallback
        /// that decides the engine when TechDisc.FlightEngine names nothing. Whether a throw is
        /// flown on the tuning is answered by TuningSelected below, not by this value.</summary>
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<string> CfgFile;

        /// <summary>Whether the tuning is the engine this session is set to fly. It is asked
        /// of the selection rather than of TechDisc.TunedFlight, which is the switch a build
        /// before the selection wrote: the radio answers the next throw it is moved on, and a
        /// switch settled at startup would go stale under it, leaving a disc the rule says is
        /// tuned flown with nothing on it. The switch still decides on its own where the
        /// selection names nothing - see FlightRule.EffectiveOption.
        /// </summary>
        private static bool TuningSelected() =>
            FlightEngine.Selected() == FlightEngineKind.TunedGameEngine;

        /// <summary>The file the game reads: a base set of numbers and, for the molds fitted on
        /// flights of their own, a section each. null means nothing was read.</summary>
        internal static TuningFile Loaded;

        /// <summary>The tuning the disc in flight is given: the section of its mold where the file
        /// has one, the base otherwise. One set of ten numbers cannot hold a distance driver, a
        /// fairway driver and a midrange inside 5 m of TechDisc's flight - the measured fit put a
        /// fast Captain drive 17 m short and a midrange 12 m long - so each disc flies its own
        /// numbers and this is which. It is set at the throw, from the mold the disc left with.</summary>
        internal static AeroTuning Tuning;

        /// The base, kept for a reader that wants to say what a disc with no section flies.
        internal static AeroTuning Base { get { return Loaded == null ? null : Loaded.Base; } }

        /// Whether the tuned option has numbers to lay on a disc. The pane's engine line and the
        /// cycle key's log line say the option as `FlightRule.PanelEngineLine` words it, and a file
        /// nobody read is the one case where the option's name and the flight it gives differ - the
        /// disc flies the game's aerodynamics as installed, which is what the option that "moves
        /// nothing" flies.
        internal static bool HasTuning { get { return Loaded != null; } }

        /// Which of a tuning file's tiers answered for this disc: its own correction, its mold type's
        /// section, its class's section, the law computed from its mold's own fields, or the base.
        /// `TuningFile.For` tries them in that order and keeps no record of which gave, so a throw's log
        /// line that has to say what the disc flew asks the same order. plans\tuned-flight-every-disc.md
        /// wants the tier named: a disc that landed on the base flies numbers nobody fitted for it.
        internal static string TierOf(TuningTier tier)
        {
            if (tier == TuningTier.Correction) return "correction";
            if (tier == TuningTier.Disc) return "disc";
            if (tier == TuningTier.Class) return "class";
            if (tier == TuningTier.Law) return "law";
            return "base";
        }

        /// Which tier answered, in the word the log line and the panel use.
        private static string WhichSection(string moldType)
        {
            if (Loaded == null) return "base";
            string t = (moldType ?? "").Trim();
            if (t.Length > 0 && Loaded.Sections.ContainsKey(t)) return "mold";
            try { if (Loaded.Sections.ContainsKey(Molds.ClassOf(t).ToString())) return "class"; }
            catch (Exception) { }
            return "base";
        }

        /// <summary>Where the tuning came from, and what was wrong with it if anything was.</summary>
        internal static string SourcePath = "";
        internal static readonly List<string> Problems = new List<string>();

        /// <summary>Frames each patch fired, so a run can tell a tuning that applied from a
        /// patch that bound and never ran.</summary>
        internal static int CoefficientEdits;
        internal static int AngleEdits;
        internal static int SpinEdits;
        internal static int InertiaEdits;
        internal static int TurnFadeForces;

        private sealed class Release
        {
            public double SpeedMps;
            public double SpinRadPerSec;
            public double Turn;
            public double Fade;
            public double ArmSign = 1.0;
        }

        private static readonly Dictionary<DiscFlightBehaviour, Release> _releases =
            new Dictionary<DiscFlightBehaviour, Release>();

        private static readonly FieldInfo _discField =
            AccessTools.Field(typeof(DiscFlightBehaviour), "disc");

        /// <summary>Whether the curve probe is sampling right now. While it is, the three
        /// coefficient patches leave the game's own answer alone, so a capture written by
        /// `Debug.AeroProbeFile` is the disc's curve asset and not the tuning on top of it.</summary>
        internal static bool ProbeSampling;

        /// <summary>Whether the mod itself is reading a coefficient and wants the asset's own
        /// number. The wind term on a simulated path reads the disc's drag coefficient every
        /// frame, and a tuning is not weather: what a wind does to a disc is the game's own
        /// aerodynamics, not the fitted numbers laid on top of them.</summary>
        internal static bool AssetRead;

        // Which disc the tuning is on, and for how long.
        //
        // This is the tuning's share of the rule FlightRule states: the tuning goes on a disc
        // thrown with a Tech Disc throw, and on no other disc while TechDisc.AlwaysUseSelectedEngine
        // is off and no measurement run is armed. A disc thrown with the game's own controls and a
        // putt fly the game's aerodynamics exactly as installed: every flight patch returns early
        // for them, which is this option being off for that throw.
        //
        // The tuning is a whole-flight edit rather than a pose the disc is handed, so it does not
        // stop a disc mid-flight the way a path does: it changes the numbers the game's own
        // integrator works with, and the game owns the disc every frame. What a contact ends is the
        // edited numbers - NoteContact turns them off, and from that frame the flight is the game's
        // own aerodynamics again.
        private static bool _onCurrentDisc;
        private static string _whyOn = "";
        // Which tier of the tuning file the last Tech Disc throw was looked up in - "correction",
        // "class", "law", "base" - said at the throw and carried into the telemetry row's flight note,
        // because a row that does not say which numbers its disc flew cannot be read against a row
        // that does.
        private static string _tier = "";

        /// The tier the last tuned throw was given, as a word. Empty before the first tuned throw.
        internal static string LastTier { get { return _tier; } }

        /// <summary>The tier in the words a telemetry row carries, or nothing when no tuned throw has
        /// been flown. The row's `flight` column is where a measurement file says what flew the disc,
        /// and "game physics" is the answer both the game's engine and the tuned one give.</summary>
        internal static string TierNote()
        {
            if (_tier.Length == 0 || !TuningSelected()) return "";
            return " (tuned numbers: " + _tier + ")";
        }
        private static string _contactEnd;
        private static float _thrownAt = -1f;
        private static Rigidbody _rbOn;

        /// The curves instance the game last read its coefficients from. A fallback for the probe:
        /// `DiscFlightBehaviour` has no field named `flightCurves`, so the flying disc's curves are
        /// found by type (see `FindCurves`) and, failing that, from the instance the game itself
        /// called a getter on.
        internal static DiscFlightCurves LastCurves;

        /// <summary>The curve asset a flying disc reads its coefficients from, found by type rather
        /// than by name: the shipped field names are not the ones the getters are named after.</summary>
        private static DiscFlightCurves FindCurves(object holder)
        {
            if (holder == null) return null;
            var t = holder.GetType();
            try
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public |
                                                    BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    object v;
                    try { v = f.GetValue(holder); } catch (Exception) { continue; }
                    if (v is DiscFlightCurves) return (DiscFlightCurves)v;
                }
                foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public |
                                                           BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    object v;
                    try { v = p.GetValue(holder, null); } catch (Exception) { continue; }
                    if (v is DiscFlightCurves) return (DiscFlightCurves)v;
                }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>Whether the tuning is on for this disc right now: on by config, not while a
        /// simulated path is driving this disc, and not before a throw is flying.</summary>
        private static bool Applies(DiscFlightBehaviour f)
        {
            if (!TuningSelected() || Loaded == null) return false;
            // FlightRule's answer for this throw: the tuning is only put on a disc thrown with a
            // Tech Disc throw, unless the override box or a measurement run says otherwise. A disc
            // thrown with the game's own controls, and every putt, return false here and fly the
            // game's own curve asset, angles, spin and turn/fade force exactly as installed.
            if (!_onCurrentDisc) return false;
            if (SimulatedFlight.Drives(f)) return false;
            return true;
        }

        /// <summary>The tuning the disc in flight is given, or null when nothing applies: every
        /// patch reads its numbers through this, so a Captain flies the Captain section and a
        /// putter flies the base rather than both flying whichever disc was thrown last.
        ///
        /// This is also the one gate the three coefficient patches have. `DiscFlightCurves`
        /// is what a GetCl/GetCd/GetCm call hands Harmony, and a curves asset carries no disc -
        /// there is no `Applies(f)` to ask for those three, so the answer of the rule in
        /// FlightRule.cs reaches them only through this property. Read the gate out of it and a
        /// disc the rule refused - a swing made with the game's own controls, a putt - would fly
        /// with its lift, drag and moment scaled and its angle of attack shifted, which is the
        /// thing the rule exists to stop: those three patches are the tuning, and the tuning is a
        /// Tech Disc correction.</summary>
        private static AeroTuning Current
        {
            get
            {
                if (!TuningSelected() || Loaded == null) return null;
                if (!_onCurrentDisc) return null;
                return Tuning ?? Loaded.Base;
            }
        }

        /// <summary>Read the tuning. Called at Awake and again whenever the game starts a throw
        /// with no tuning loaded, so a cfg written after the game launched is still found.</summary>
        internal static void Load()
        {
            Problems.Clear();
            SourcePath = "";
            Loaded = null;
            Tuning = null;

            string wanted = CfgFile == null ? "" : (CfgFile.Value ?? "");
            string path = Resolve(wanted);
            if (path == null)
            {
                Problems.Add(wanted.Length > 0
                    ? "TechDisc.TunedFlightFile names no readable file: " + wanted
                    : "no tuned-flight.cfg was found next to the mod, in the game's data folder, or in analysis\\tuned-physics");
                return;
            }
            SourcePath = path;
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception e)
            {
                Problems.Add(path + " could not be read: " + e.Message);
                return;
            }
            List<string> problems;
            TuningFile f = TuningFile.FromCfg(text, out problems);
            Problems.AddRange(problems);
            Loaded = f;
            Tuning = f.Base;
        }

        /// <summary>An absolute path is used as given. A bare name, or nothing at all, is looked
        /// for next to the mod's own files, then in the game's data folder, then in the
        /// repository's analysis folder, which is where the tuner writes it.</summary>
        private static string Resolve(string wanted)
        {
            List<string> candidates = new List<string>();
            if (wanted.Length > 0)
            {
                if (Path.IsPathRooted(wanted)) candidates.Add(wanted);
                else
                {
                    candidates.Add(Path.Combine(ModFolder(), wanted));
                    candidates.Add(Path.Combine(GameDataFolder(), wanted));
                    candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), wanted));
                }
            }
            else
            {
                string name = "tuned-flight.cfg";
                candidates.Add(Path.Combine(ModFolder(), name));
                candidates.Add(Path.Combine(GameDataFolder(), name));
                candidates.Add(Path.Combine(Directory.GetCurrentDirectory(),
                    Path.Combine("analysis", "tuned-physics", name)));
            }
            foreach (string c in candidates)
                try { if (File.Exists(c)) return c; } catch (Exception) { }
            return null;
        }

        private static string ModFolder()
        {
            try
            {
                return Path.GetDirectoryName(typeof(TunedFlight).Assembly.Location) ?? "";
            }
            catch (Exception) { return ""; }
        }

        private static string GameDataFolder()
        {
            string low = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string root = low.Length > 0 ? Path.GetDirectoryName(low) : "";
            return Path.Combine(root ?? "", Path.Combine("Low", "Spinoff Games", "Disc Golf Masters", "TechDiscInput"));
        }

        /// <summary>What the game is flying with, said once at startup: a tuned flight nobody
        /// read would be mistaken for the game's own physics.</summary>
        internal static string StartupText()
        {
            if (!TuningSelected())
                return "FLIGHT TUNING OFF - the game's own aerodynamics, exactly as installed, fly every disc " +
                       "(the selection is " + FlightRule.Key(FlightEngine.SelectedOption()) + ", which lays no " +
                       "numbers on the game's engine; TechDisc.TunedFlight is the switch that names this " +
                       "engine in a config written before the selection existed)";
            if (Loaded == null)
                return "FLIGHT TUNING ON but nothing was read, so the game's own aerodynamics fly every disc: " +
                       string.Join("; ", Problems.ToArray());
            List<string> corrections = Loaded.DiscSections();
            return "FLIGHT TUNING ON from " + SourcePath + " - the game's own DiscFlightBehaviour flies every " +
                   "disc, wind included, with base " + Loaded.Base +
                   (corrections.Count > 0 ? " and a header of its own per thrown disc ("
                                          + string.Join(", ", corrections.ToArray())
                                          + "): a correction moves that disc's two sideways accelerations"
                                            + " over its class, a section moves its curve side too and is"
                                            + " fitted on six throws of it or more"
                                          : "") +
                   (Loaded.ClassSections().Count > 0 ? " over class tables ("
                                          + string.Join(", ", Loaded.ClassSections().ToArray()) + ")"
                                          : "") +
                   (Loaded.Law != null && Loaded.Law.HasTerms()
                       ? " and a law for a disc nobody threw: " + Loaded.Law
                       : " and no law, so a disc no section covers flies the base") +
                   (Loaded.Changes("DistanceDriver") || Loaded.Changes("Midrange") || Loaded.Changes("Putter")
                       ? "" : " (identity for every mold: these numbers change nothing)") +
                   "; fitted by src\\TechDiscPhysics against the saved flights, wind off";
        }

        /// <summary>Whether each patch actually ran, said after a throw.</summary>
        internal static string FiredText()
        {
            return "tuned flight patch counts: coefficients " + CoefficientEdits + ", angle " + AngleEdits +
                   ", angular drag " + SpinEdits + ", inertia " + InertiaEdits + ", turn/fade force " + TurnFadeForces;
        }

        /// <summary>Once a throw is over, say whether the patches ran. A tuned flight whose
        /// patches never fired is a disc that simply flies like the game, and that is the
        /// mistake this line exists to make impossible. Throw.ThrowComplete is the game's own
        /// end-of-throw call - it fires once, with the lie the throw ended on - so this says
        /// once per throw and then resets the counts.</summary>
        internal static void ThrowCompletePostfix()
        {
            // The disc is done with: the tuning is off it, and so is the record of why it was on.
            var ended = _contactEnd;
            _contactEnd = null;
            _onCurrentDisc = false;
            _whyOn = "";
            _thrownAt = -1f;
            if (ended != null)
                TechDiscInputPlugin.Log.LogInfo("tuned flight: " + ended);
            if (!TuningSelected() || Loaded == null) return;
            if (CoefficientEdits + AngleEdits + SpinEdits + InertiaEdits + TurnFadeForces == 0) return;
            TechDiscInputPlugin.Log.LogInfo(FiredText());
            ResetCounts();
        }

        /// <summary>
        /// The disc came into contact with something. The tuning stops being put on the disc for
        /// the rest of that flight: from the next frame the game's own curve asset, the game's own
        /// drag and lift, the game's own spin and the game's own turn/fade force fly it, unmodified.
        ///
        /// `rb` says which body met what, and a body that is not the tuned disc's is not listened
        /// to. A contact inside the release guard is not a contact either - see FlightEngine's
        /// guard: the disc is put down at the hand it was thrown from, where the player's own
        /// collider is, and a contact read there would end every tuned flight at its first frame.
        /// </summary>
        internal static void NoteContact(Rigidbody rb, string what)
        {
            if (!_onCurrentDisc) return;
            if (_thrownAt < 0f) return;
            if (Time.unscaledTime - _thrownAt < FlightEngine.ReleaseContactGuardSec) return;
            // Null says "whatever met the foliage": the foliage sweep reports no body.
            if (rb != null && _rbOn != null && rb != _rbOn) return;
            _onCurrentDisc = false;
            _contactEnd = FlightRule.ContactRevertSentence(FlightEngineKind.TunedGameEngine, what);
        }

        internal static void ResetCounts()
        {
            CoefficientEdits = AngleEdits = SpinEdits = InertiaEdits = TurnFadeForces = 0;
        }

        /// <summary>
        /// The game's AngularDragForce, retuned. The shipped method takes 0.05 of the transverse
        /// spin off each step and moves the spin about the disc's axis toward 0 by 0.02 rad. The
        /// prefix keeps what the body-frame spin was before the original ran, and the postfix
        /// writes what the tuned amounts would have left, in the same two shapes.
        /// </summary>
        [HarmonyPatch(typeof(DiscFlightBehaviour), "AngularDragForce")]
        internal static class AngularDragPatch
        {
            private static Vector3 _before;
            private static bool _kept;

            internal static void Prefix(DiscFlightBehaviour __instance)
            {
                _kept = false;
                if (!Applies(__instance)) return;
                Transform t = __instance.transform;
                t.rotation = __instance.rb.rotation;
                _before = t.InverseTransformDirection(__instance.rb.angularVelocity);
                _kept = true;
            }

            internal static void Postfix(DiscFlightBehaviour __instance)
            {
                if (!_kept || !Applies(__instance)) return;
                _kept = false;
                AeroTuning cur = Current;
                if (cur == null) return;
                float factor = TimeStepFactor();
                double transverse = 1.0 - cur.TransverseDragPerStep * factor;
                if (transverse < 0.0) transverse = 0.0;
                float spin = MoveTowards(_before.y, 0f, (float)cur.SpinBleedRadPerStep);
                Vector3 tuned = new Vector3(_before.x * (float)transverse, spin, _before.z * (float)transverse);
                __instance.rb.angularVelocity = __instance.transform.TransformDirection(tuned);
                SpinEdits++;
            }

            /// <summary>The shipped step's own factor: 0.05 scaled by Time.fixedDeltaTime / 0.02.</summary>
            private static float TimeStepFactor()
            {
                float dt = Time.fixedDeltaTime;
                return dt > 0f ? dt / 0.02f : 1f;
            }

            private static float MoveTowards(float current, float target, float maxDelta)
            {
                if (maxDelta <= 0f) return current;
                if (Mathf.Abs(target - current) <= maxDelta) return target;
                return current + Mathf.Sign(target - current) * maxDelta;
            }
        }

        /// <summary>
        /// The angle the three curves are read at, shifted by the fitted amount. It goes on the
        /// three curve reads rather than on DiscFlightBehaviour.AngleOfAttack, which was patched
        /// first and measured to fire 0 times: that method is a few lines of arithmetic and this
        /// build's IL2CPP compiles it into the step that calls it, so nothing calls the body
        /// Harmony replaced. GetCl, GetCd and GetCm are the three places the angle is actually
        /// used, and a prefix on each shifts what they are handed - which is the same thing a
        /// curve asset drawn at a shifted angle would be.
        ///
        /// A read made while the probe or the wind term is sampling is left as the asset's own:
        /// those two ask what the disc's curve asset says, and a tuning would answer them with
        /// something else.
        /// </summary>
        private static void ShiftAngleOfAttack(ref float aoa)
        {
            if (ProbeSampling || AssetRead) return;
            AeroTuning cur = Current;
            if (cur == null || cur.AoaOffsetDeg == 0.0) return;
            aoa += (float)(cur.AoaOffsetDeg * Math.PI / 180.0);
            AngleEdits++;
        }

        /// <summary>The coefficients the disc's own curve asset returned, scaled and shifted. The
        /// asset is left as installed; these are the game's own curve-edit numbers, the four
        /// Dgm.DiscFlightModel.CurveEdit holds.</summary>
        [HarmonyPatch(typeof(DiscFlightCurves), "GetCl")]
        internal static class LiftCurvePatch
        {
            internal static void Prefix(DiscFlightCurves __instance, ref float AoA)
            {
                LastCurves = __instance;
                if (ProbeSampling || AssetRead) return;
                ShiftAngleOfAttack(ref AoA);
            }

            internal static void Postfix(ref float __result)
            {
                if (ProbeSampling || AssetRead) return;
                AeroTuning cur = Current;
                if (cur == null || cur.LiftScale == 1.0) return;
                __result *= (float)cur.LiftScale;
                CoefficientEdits++;
            }
        }

        [HarmonyPatch(typeof(DiscFlightCurves), "GetCd")]
        internal static class DragCurvePatch
        {
            internal static void Prefix(DiscFlightCurves __instance, ref float AoA)
            {
                LastCurves = __instance;
                if (ProbeSampling || AssetRead) return;
                ShiftAngleOfAttack(ref AoA);
            }

            internal static void Postfix(ref float __result)
            {
                if (ProbeSampling || AssetRead) return;
                AeroTuning cur = Current;
                if (cur == null || cur.DragScale == 1.0) return;
                __result *= (float)cur.DragScale;
                CoefficientEdits++;
            }
        }

        [HarmonyPatch(typeof(DiscFlightCurves), "GetCm")]
        internal static class MomentCurvePatch
        {
            internal static void Prefix(DiscFlightCurves __instance, ref float AoA)
            {
                LastCurves = __instance;
                if (ProbeSampling || AssetRead) return;
                ShiftAngleOfAttack(ref AoA);
            }

            internal static void Postfix(ref float __result)
            {
                if (ProbeSampling || AssetRead) return;
                AeroTuning cur = Current;
                if (cur == null) return;
                if (cur.MomentScale == 1.0 && cur.MomentOffset == 0.0) return;
                __result = __result * (float)cur.MomentScale + (float)cur.MomentOffset;
                CoefficientEdits++;
            }
        }

        /// <summary>What the disc left with, kept for the turn and fade term: the release speed
        /// and spin it is measured against, and the mold's own turn and fade numbers.</summary>
        [HarmonyPatch(typeof(DiscFlightBehaviour), "Throw")]
        internal static class ThrowPatch
        {
            internal static void Postfix(DiscFlightBehaviour __instance, Throw t)
            {
                // The disc's own curve asset, sampled, whether or not a tuning is on: the probe
                // reads the AnimationCurve fields, so the tuning's scales cannot get into it, and
                // a capture made on a session that flies tuned discs is still the asset. It is
                // first here because a throw that ends with no tuning loaded still says what the
                // disc it left with reads its curves at.
                DiscMold thrownMold = _discField == null ? null : _discField.GetValue(__instance) as DiscMold;
                if (thrownMold == null && t != null && t.disc != null) thrownMold = t.disc.Mold;
                DiscFlightCurves curves = FindCurves(__instance);
                if (curves == null && t != null) curves = FindCurves(t.disc);
                if (curves == null) curves = FindCurves(thrownMold);
                if (curves == null) curves = LastCurves;
                AeroProbe.NoteDisc(curves, thrownMold,
                                   __instance.rb == null ? float.NaN : __instance.rb.mass);
                if (!TuningSelected() || t == null) return;
                // Which engine this throw was let fly, taken at the release from the same rule the
                // simulated path is given. The tuning is the game's own engine with numbers laid on
                // it, so when the rule hands this disc to the game unmodified every flight patch
                // here returns early and the throw flies the game's aerodynamics as installed.
                var decision = FlightEngine.DecideForThrow(t.isPutt);
                _onCurrentDisc = decision.Engine == FlightEngineKind.TunedGameEngine;
                _whyOn = decision.Why;
                _contactEnd = null;
                _thrownAt = Time.unscaledTime;
                _rbOn = __instance.rb;
                if (!_onCurrentDisc)
                {
                    _releases.Remove(__instance);
                    // Said once per throw, because "the tuning is on and this disc flew like the
                    // game's own" is the question a tuned session gets asked, and the answer is the
                    // rule - which is not obvious from the selection alone, since the selection
                    // also says who flies a putt and a swing of the game's own controls.
                    TechDiscInputPlugin.Log.LogInfo("game physics: this disc flies the game's own aerodynamics " +
                                         "unmodified, with no tuning on it (" + _whyOn + ")");
                    return;
                }
                // A tuning written after the game launched is still read: a tuning run finishing
                // while a session is open is the normal way a person tunes, not an edge case.
                if (Loaded == null) Load();
                if (Loaded == null)
                {
                    _onCurrentDisc = false;
                    // The selection names the tuned game engine and there is nothing to lay on the
                    // disc, so this throw flies the aerodynamics of the option that moves nothing -
                    // the same flight `GameEngineAsInstalled` gives, which is how "I moved the engine
                    // and the disc flew the same" happens with the option genuinely selected. The pane
                    // says it too (`FlightRule.PanelEngineLine`), but a throw's log line is where a
                    // comparison is read from, and this says where the file was looked for.
                    TechDiscInputPlugin.Log.LogWarning("game physics: the selection is " +
                        FlightRule.Key(FlightEngine.SelectedOption()) + " - the game's engine with TechDisc's " +
                        "fitted tuning on it - but no tuning was read, so this disc flies the game's " +
                        "aerodynamics exactly as installed: " + string.Join("; ", Problems.ToArray()) +
                        ". tuned-flight.cfg is written by src\\TechDiscPhysics and read next to the mod, " +
                        "in the game's data folder, or in analysis\\tuned-physics; " + FlightRule.OptionKey +
                        " names the option and TechDisc.TunedFlightFile names a file to read.");
                    return;
                }
                // Which numbers this disc flies: its own correction by mold name, then its mold type's
                // section, then its class's, then the law computed from the mold's own fields, then the
                // base. Set here, at the throw, because the mold is known here and the coefficient
                // reads that follow have no disc to ask.
                string moldKey = thrownMold == null ? "DistanceDriver" : thrownMold.moldType.ToString();
                string discName = thrownMold == null || thrownMold.moldName == null
                                  ? "" : thrownMold.moldName;
                double speedRating = thrownMold == null ? 0.0 : thrownMold.speed;
                double turnRating = thrownMold == null ? 0.0 : thrownMold.turn;
                double fadeRating = thrownMold == null ? 0.0 : thrownMold.fade;
                double massKg = thrownMold == null ? 0.175 : thrownMold.mass;
                TuningTier tier;
                Tuning = Loaded.For(discName, moldKey, speedRating, turnRating, fadeRating, massKg, out tier);
                _tier = TierOf(tier);
                // Which numbers the disc left with, said once per throw. The file holds a correction for
                // the discs that were thrown and fitted, a section for each class, and a law for the rest,
                // and a disc that lands on the base - or on numbers that are identity - flies something
                // other than what was fitted, which is the difference between two throws of the same disc
                // reading as one flight and as a change.
                TechDiscInputPlugin.Log.LogInfo(FlightRule.TunedNumbersText(
                    discName.Length > 0 ? discName + " (" + moldKey + ")" : moldKey,
                    SourcePath, _tier,
                    Loaded.Changes(discName, moldKey, speedRating, turnRating, fadeRating, massKg)));
                Release r = new Release();
                // The throw's own numbers, and what the disc actually left with when the throw
                // carries none yet: UpdateThrowData back-fills launchRPM from the measured spin
                // later in the flight, and a hand-armed throw can carry a speed with no spin.
                double speedMps = t.launchSpeed * 0.44704f;
                if (speedMps <= 1e-6) speedMps = __instance.rb.linearVelocity.magnitude;
                double spinRad = Math.Abs(t.launchRPM) * 0.10472f;
                if (spinRad <= 1e-6)
                    spinRad = Math.Abs(__instance.transform.InverseTransformDirection(__instance.rb.angularVelocity).y);
                r.SpeedMps = speedMps;
                r.SpinRadPerSec = spinRad;
                DiscMold mold = _discField == null ? null : _discField.GetValue(__instance) as DiscMold;
                if (mold == null && t.disc != null) mold = t.disc.Mold;
                if (mold != null)
                {
                    r.Turn = mold.turn;
                    r.Fade = mold.fade;
                }
                r.ArmSign = (t.forehand ? -1.0 : 1.0) * (t.lefty ? -1.0 : 1.0);
                _releases[__instance] = r;
                // The mold's inertia tensor, scaled. The game writes it in SetInertiaTensor, which
                // Throw calls; that setter is three lines and this build compiles it into Throw, so
                // a patch on its body would never run (measured: 0 times) and the tensor is scaled
                // here instead, after Throw wrote it. It is the same lever the tuner fitted:
                // jxy * mass and jz * mass, multiplied, which is what a pitching moment precesses.
                if (Applies(__instance) && Tuning != null && Tuning.InertiaScale != 1.0)
                {
                    __instance.rb.inertiaTensor *= (float)Tuning.InertiaScale;
                    InertiaEdits++;
                }
            }
        }

        /// <summary>
        /// The mold's turn and fade, added as sideways acceleration at the end of the game's own
        /// aerodynamic step, in the shape TechDisc's model uses them. The fitted number is an
        /// acceleration - the tuner adds it straight to velocity, as FlightModel does - and
        /// AddForce with ForceMode.Force turns what it is handed into an acceleration by dividing
        /// by the mass, so the force sent is the acceleration times the disc's mass. Shipped
        /// WindPushForce sends a force and the tuner's WindPush divides that same shape by the
        /// mass; this term goes the other way round because it was fitted in m/s^2.
        /// </summary>
        [HarmonyPatch(typeof(DiscFlightBehaviour), "FixedUpdate")]
        internal static class TurnFadePatch
        {
            internal static void Postfix(DiscFlightBehaviour __instance)
            {
                if (!Applies(__instance)) return;
                AeroTuning cur = Current;
                if (cur == null) return;
                if (cur.TurnAccelPerTurnNumber == 0.0 && cur.FadeAccelPerFadeNumber == 0.0) return;
                Rigidbody rb = __instance.rb;
                float speed = rb.linearVelocity.magnitude;
                if (speed <= 0.1f) return;
                Release r;
                if (!_releases.TryGetValue(__instance, out r) || r.SpeedMps <= 1e-6 || r.SpinRadPerSec <= 1e-6) return;
                if (r.Turn == 0.0 && r.Fade == 0.0) return;

                double fraction = speed / r.SpeedMps;
                if (fraction > 1.0) fraction = 1.0;
                Vector3 up = __instance.transform.up;
                double spin = Math.Abs(Vector3.Dot(rb.angularVelocity, up));
                double spinRatio = spin / r.SpinRadPerSec;
                if (spinRatio > 1.0) spinRatio = 1.0;

                double accel = -(r.Turn * cur.TurnAccelPerTurnNumber) * fraction * fraction
                               - (r.Fade * cur.FadeAccelPerFadeNumber) * (1.0 - fraction);
                accel *= spinRatio * r.ArmSign;
                if (Math.Abs(accel) < 1e-6) return;

                Vector3 heading = rb.linearVelocity;
                heading.y = 0f;
                if (heading.sqrMagnitude < 1e-8f) return;
                Vector3 right = Vector3.Cross(Vector3.up, heading.normalized);
                rb.AddForce(right * (float)(accel * rb.mass), ForceMode.Force);
                TurnFadeForces++;
            }
        }
    }
}
