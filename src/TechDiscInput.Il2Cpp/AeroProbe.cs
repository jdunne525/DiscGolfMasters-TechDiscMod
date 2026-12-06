// AeroProbe.cs - the flying disc's own coefficient curves, written out where the tuner can read
// them.
//
// The tuned engine's model (src\TechDiscPhysics) flies a disc on three coefficient curves read at
// the disc's angle of attack. Until now those curves were `AeroMath.GameCurvePresets`, the three
// coefficient sets copied out of the editor methods in Dgm.DiscFlightCurves - a guess at the
// curve asset the flying disc actually holds. plans\tuned-flight-within-5m.md names that guess as
// the floor under every error above it: stage 1 of the fit is a stand-in for the asset, and its
// residual is the accuracy the tuning cannot beat.
//
// This writes the asset. `Debug.AeroProbeFile` names a CSV; the first throw of each mold samples
// that disc's lift, drag and moment over the whole angle range they are read at, and appends
// `curve,angleRadians,value,moldType,moldName` rows. `TelemetryTargets.CurveCapture` reads exactly
// that shape, and `fit --curves <file>` puts the sampled curves on the disc it simulates, so the
// model and the game read the same asset and there is nothing left to stand in for it.
//
// The values come from the game's own getters, `DiscFlightCurves.GetCl/GetCd/GetCm`, with the
// tuning's scales switched off for the length of the sample (`TunedFlight.ProbeSampling`). The
// alternative was reading the `AnimationCurve` fields behind those getters, and it does not work:
// the shipped fields are not named `cl`, `cd`, `cm` - `AccessTools.Field` finds nothing for those
// names on this build, which is what the HarmonyX warnings in the log say - so a probe written
// against those names silently captured nothing. The getters are the names the patch already
// proves exist, and the bypass flag is what keeps the tuning's scales out of the capture, so a
// capture taken while the tuned base game engine is selected - `TechDisc.FlightEngine =
// TunedBaseGameEngine`, which switches `TechDisc.TunedFlight` on with it - is still the asset's
// own numbers.
//
// Angles are in radians, because `DiscFlightCurves.GetCl(AoA)` evaluates the asset at radians
// (DiscFlightBehaviour's angle of attack is an Atan2 of a velocity ratio). The step is finer than
// the assets' own key spacing, so the tuner's piecewise-linear reading of the capture is the
// curve and not a coarse sketch of it.
//
// Nothing here is a gameplay feature: `Debug.AeroProbeFile` empty writes nothing, samples nothing,
// and the first throw of a run is the game's own throw exactly as it would be.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Dgm;
using HarmonyLib;
using UnityEngine;

namespace TechDiscInput
{
    internal static class AeroProbe
    {
        /// Debug.AeroProbeFile: where the sampled curves go. Empty = the probe is off.
        internal static string FilePath = "";

        /// How many molds have been written, which is how many classes a refit has real curves for.
        internal static int MoldsWritten;

        /// The molds already written: one throw per mold is enough, and the rows of a sweep would
        /// only be the same asset repeated.
        private static readonly HashSet<string> Written = new HashSet<string>();

        /// The coefficient getters, called for the capture. See the header: they are the names the
        /// flight patches already prove exist, where the curve field names do not.
        private static readonly MethodInfo LiftMethod = AccessTools.Method(typeof(DiscFlightCurves), "GetCl");
        private static readonly MethodInfo DragMethod = AccessTools.Method(typeof(DiscFlightCurves), "GetCd");
        private static readonly MethodInfo MomentMethod = AccessTools.Method(typeof(DiscFlightCurves), "GetCm");

        /// The angles sampled. The shipped step reads the curves at the disc's own angle of attack,
        /// which is a few tenths of a radian on a drive and near the ends of the range on a disc
        /// falling nose-first; sample the whole range and the ends are what the asset holds outside
        /// its keys.
        private const double FromRad = -1.5707963;
        private const double ToRad = 1.5707963;
        private const double StepRad = 0.01;

        /// <summary>Write this disc's curves, once per mold. Called from the throw the disc left
        /// with, where the game has just put the disc's own curve asset on the flight behaviour.</summary>
        internal static void NoteDisc(DiscFlightCurves curves, DiscMold mold, float rigidbodyMassKg)
        {
            if (string.IsNullOrEmpty(FilePath)) return;
            if (curves == null)
            {
                TechDiscInputPlugin.Log.LogWarning("AERO PROBE: a throw reached no DiscFlightCurves to sample" +
                                                   " (Debug.FixDiscMold pins the mold, so this is a probe that" +
                                                   " could not find the flying disc's curves)");
                return;
            }
            if (LiftMethod == null && DragMethod == null && MomentMethod == null)
            {
                TechDiscInputPlugin.Log.LogWarning("AERO PROBE: no GetCl/GetCd/GetCm to sample, so nothing was written");
                return;
            }

            string moldType = mold == null ? "?" : mold.moldType.ToString();
            string moldName = mold == null ? "?" : (mold.moldName ?? "");
            string key = moldType + "|" + moldName;
            if (Written.Contains(key)) return;

            var sb = new StringBuilder();
            sb.AppendLine("# The flying disc's own coefficient curves, sampled over angle in radians.");
            sb.AppendLine("# Written by Debug.AeroProbeFile from Dgm.DiscFlightCurves, through the game's own");
            sb.AppendLine("# GetCl/GetCd/GetCm with TechDisc.TunedFlight's scales bypassed for the sample -");
            sb.AppendLine("# these are the asset's own values, not the tuned ones.");
            sb.AppendLine("# curve,angleRadians,value,moldType,moldName");
            sb.AppendLine("# mold " + moldName + " type " + moldType +
                          " mass " + Fmt(mold == null ? double.NaN : mold.mass) +
                          " dia " + Fmt(mold == null ? double.NaN : mold.diameter) +
                          " jxy " + Fmt(mold == null ? double.NaN : mold.jxy) +
                          " jz " + Fmt(mold == null ? double.NaN : mold.jz) +
                          " speed " + Fmt(mold == null ? double.NaN : mold.speed) +
                          " glide " + Fmt(mold == null ? double.NaN : mold.glide) +
                          " turn " + Fmt(mold == null ? double.NaN : mold.turn) +
                          " fade " + Fmt(mold == null ? double.NaN : mold.fade) +
                          " rigidbodyMass " + Fmt(rigidbodyMassKg) +
                          " curveFields " + CurveFieldNames());

            int rows = 0;
            TunedFlight.ProbeSampling = true;
            try
            {
                AppendCurve(sb, "cl", LiftMethod, curves, moldType, moldName, ref rows);
                AppendCurve(sb, "cd", DragMethod, curves, moldType, moldName, ref rows);
                AppendCurve(sb, "cm", MomentMethod, curves, moldType, moldName, ref rows);
            }
            finally
            {
                TunedFlight.ProbeSampling = false;
            }

            if (rows == 0)
            {
                TechDiscInputPlugin.Log.LogWarning("AERO PROBE: " + moldName + " (" + moldType +
                                                   ") gave no curve values, so nothing was written");
                return;
            }

            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                TechDiscInputPlugin.Log.LogWarning("AERO PROBE: " + FilePath + " could not be written: " + e.Message);
                return;
            }

            Written.Add(key);
            MoldsWritten++;
            TechDiscInputPlugin.Log.LogInfo("AERO PROBE: " + moldName + " (" + moldType + ") curves written to " +
                                            FilePath + " - " + rows + " rows, sampled " +
                                            FromRad.ToString("0.000", CultureInfo.InvariantCulture) +
                                            " to " + ToRad.ToString("0.000", CultureInfo.InvariantCulture) +
                                            " rad every " + StepRad.ToString("0.00", CultureInfo.InvariantCulture) +
                                            "; curve fields " + CurveFieldNames() +
                                            "; rigidbody mass " + rigidbodyMassKg.ToString("0.0000", CultureInfo.InvariantCulture) +
                                            " kg");
        }

        /// The `AnimationCurve` fields the assembly actually holds, for the capture's header line:
        /// whatever the shipped names are, a capture says where its numbers came from.
        private static string CurveFieldNames()
        {
            try
            {
                var names = new List<string>();
                foreach (FieldInfo f in typeof(DiscFlightCurves).GetFields(BindingFlags.Public |
                                                  BindingFlags.NonPublic | BindingFlags.Instance))
                    if (f.FieldType == typeof(AnimationCurve)) names.Add(f.Name);
                return names.Count == 0 ? "none" : string.Join(" ", names.ToArray());
            }
            catch (Exception) { return "unreadable"; }
        }

        private static void AppendCurve(StringBuilder sb, string name, MethodInfo getter,
                                        DiscFlightCurves curves, string moldType, string moldName, ref int rows)
        {
            if (getter == null || curves == null) return;
            for (double a = FromRad; a <= ToRad + 1e-9; a += StepRad)
            {
                object v;
                try { v = getter.Invoke(curves, new object[] { (float)a }); }
                catch (Exception e)
                {
                    TechDiscInputPlugin.Log.LogWarning("AERO PROBE: " + name + " stopped at " +
                                                       a.ToString("0.000", CultureInfo.InvariantCulture) +
                                                       " rad: " + e.Message);
                    return;
                }
                if (v == null) return;
                sb.AppendLine(name + "," + a.ToString("0.000000", CultureInfo.InvariantCulture) + "," +
                              Convert.ToString(v, CultureInfo.InvariantCulture) + "," +
                              moldType + "," + moldName);
                rows++;
            }
        }

        private static string Fmt(double v)
        {
            return double.IsNaN(v) ? "?" : v.ToString("0.000000", CultureInfo.InvariantCulture);
        }
    }
}
