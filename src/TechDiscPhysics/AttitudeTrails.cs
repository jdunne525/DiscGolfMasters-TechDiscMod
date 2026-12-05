// AttitudeTrails.cs - the shipped disc's own motion, read back and compared with the model.
//
// The plugin's Debug.AttitudeProbeFile writes what the disc's Rigidbody does every frame of a
// throw - position, velocity, angular velocity, spin, roll, nose - and this reads those rows back,
// flies the same release in the model, and says how far apart the two are. See
// analysis\tuned-physics\attitude-trails.md for what the capture found and why the model's
// rotational law is written the way FlightModel.cs writes it.
//
// Why this exists: plans\tuned-flight-within-5m.md asks the tuned game to land within 5 m, and the
// tuner reaches a landing through the disc's rotation - moment, inertia, spin bleed, transverse
// damping - so a landing alone can be matched by a wrong law. A trail separates the two kinds of
// error: a carry error that begins as a roll error at two seconds is a different fault from one
// that begins as a glide error at half a second.
//
// The frame is the recorder's, not the model's ground frame: carry along the aim, right positive to
// the thrower's RIGHT, height above the release. Roll positive is the top of the disc tilted to the
// thrower's left - hyzer for a right-handed backhand throw - and nose positive is nose up. The
// three omega columns are radians per second about those same axes. AeroMath's ground frame is
// right handed with y to the thrower's left, so a reader that wants the model's axes must mirror the
// sideways axis and the two omega components that carry it.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TechDiscPhysics
{
    /// <summary>One throw out of an attitude capture: the release and the mold the game said it
    /// threw, the frames it flew, and where it first met the ground.</summary>
    public sealed class CapturedThrow
    {
        public string Row = "";
        public string MoldType = "DistanceDriver";
        public double SpeedMph, SpinRpm, HyzerDeg, NoseDeg, ElevDeg;
        public double MassKg = 0.175, DiameterM = 0.210;
        public double Jxy = 0.00386, Jz = 0.0077;
        public List<double[]> Samples = new List<double[]>();

        /// <summary>The frame the disc stopped flying; the comparison is made at it.</summary>
        public int TouchIndex;

        /// <summary>How far below the release the ground was where the disc touched - the plane the
        /// model has to be flown to for the two landings to be the same question.</summary>
        public double GroundBelowReleaseM;

        public ThrowSetup Setup()
        {
            return new ThrowSetup
            {
                SpeedMph = SpeedMph,
                SpinRpm = SpinRpm,
                HyzerDeg = HyzerDeg,
                NoseAngleDeg = NoseDeg,
                LaunchElevationDeg = ElevDeg,
                MoldType = MoldType,
                MassKg = MassKg,
                DiameterM = DiameterM,
                Label = Row,
            };
        }

        /// <summary>The mold as the game's own capture described it - the inertia numbers it wrote
        /// into the Rigidbody, with the captured coefficient curves over the mold's preset table
        /// when the capture has this mold's class.</summary>
        public DiscSpec Spec(string curveText, List<string> problems)
        {
            DiscSpec spec = DiscSpec.ForMold(MoldType, MassKg, DiameterM);
            spec.Jxy = Jxy;
            spec.Jz = Jz;
            if (!string.IsNullOrEmpty(curveText) && CurveCapture.Covers(curveText, spec.MoldType))
                spec = CurveCapture.Apply(spec, curveText, problems);
            return spec;
        }
    }

    /// <summary>How far the model's flight of a captured throw is from the capture.</summary>
    public sealed class TrailFidelity
    {
        public double CarryErrorM, RightErrorM, AirSecError;
        public double WorstRollDeg, WorstNoseDeg;
        public int Frames;

        /// <summary>The test the plan sets for the model against the game: the landing within 5 m
        /// on carry and 5 m sideways, and the attitude within 5 degrees through the glide.</summary>
        public bool Within(double metres, double degrees)
        {
            return Math.Abs(CarryErrorM) <= metres && Math.Abs(RightErrorM) <= metres
                   && WorstRollDeg <= degrees && WorstNoseDeg <= degrees;
        }
    }

    public static class AttitudeTrails
    {
        /// <summary>The columns Debug.AttitudeProbeFile writes, in its frame: time, carry, right to
        /// the thrower's right, height above the release, speed, the three velocity components, the
        /// three angular-velocity components, the spin about the disc's axis, roll, nose.</summary>
        public const int Columns = 14;

        public static List<CapturedThrow> Read(string text)
        {
            List<CapturedThrow> list = new List<CapturedThrow>();
            CapturedThrow current = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("# throw "))
                {
                    current = new CapturedThrow();
                    foreach (string kv in line.Substring(8).Split(' '))
                    {
                        int eq = kv.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = kv.Substring(0, eq), val = kv.Substring(eq + 1);
                        switch (key)
                        {
                            case "row": current.Row = val; break;
                            case "moldType": current.MoldType = val; break;
                            case "disc": break;
                            case "mph": current.SpeedMph = Parse(val, 0); break;
                            case "rpm": current.SpinRpm = Parse(val, 0); break;
                            case "hyzerDeg": current.HyzerDeg = Parse(val, 0); break;
                            case "noseDeg": current.NoseDeg = Parse(val, 0); break;
                            case "elevDeg": current.ElevDeg = Parse(val, 0); break;
                            case "massKg": current.MassKg = Parse(val, 0.175); break;
                            case "diaM": current.DiameterM = Parse(val, 0.210); break;
                            case "jxy": current.Jxy = Parse(val, 0.00386); break;
                            case "jz": current.Jz = Parse(val, 0.0077); break;
                        }
                    }
                    list.Add(current);
                    continue;
                }
                if (line.StartsWith("#") || line.Length == 0 || line.StartsWith("t_sec")) continue;
                if (current == null) continue;
                string[] parts = line.Split(',');
                if (parts.Length < Columns) continue;
                double[] s = new double[Columns];
                bool ok = true;
                for (int i = 0; i < Columns; i++)
                {
                    double v;
                    if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    { ok = false; break; }
                    s[i] = v;
                }
                if (ok) current.Samples.Add(s);
            }

            foreach (CapturedThrow tr in list)
            {
                tr.TouchIndex = FindTouch(tr.Samples);
                if (tr.TouchIndex < 0) tr.TouchIndex = Math.Max(0, tr.Samples.Count - 1);
                tr.GroundBelowReleaseM = -tr.Samples[tr.TouchIndex][3];
            }
            return list;
        }

        /// <summary>The frame the disc first stopped flying. The glide loses speed smoothly, so a
        /// drop of a third in one frame is a collision, and the frame before it is the touch the
        /// comparison is made at. Negative when the capture never got that far.</summary>
        public static int FindTouch(List<double[]> samples)
        {
            for (int i = 6; i < samples.Count; i++)
                if (samples[i][4] < 0.65 * samples[i - 1][4]) return i - 1;
            return -1;
        }

        public static FlightResult Fly(CapturedThrow captured, string curveText, AeroTuning tuning,
                                       Vec3 wind, double maxSec)
        {
            List<string> problems = new List<string>();
            DiscSpec spec = captured.Spec(curveText, problems);
            return FlightEngine.Simulate(captured.Setup(), spec, tuning, wind,
                                         captured.GroundBelowReleaseM, maxSec,
                                         FlightEngine.FixedStepSec, true);
        }

        /// <summary>The capture against the model's flight of it. The attitude is compared at every
        /// model sample the capture's frames reach - `everyFrame` false samples every 30th frame,
        /// which is what a person reads off a screen and does not miss a worst case by more than a
        /// frame of roll.</summary>
        public static TrailFidelity Compare(CapturedThrow captured, FlightResult flown, bool everyFrame)
        {
            TrailFidelity f = new TrailFidelity();
            if (captured.Samples.Count == 0) return f;
            double[] touch = captured.Samples[captured.TouchIndex];
            f.CarryErrorM = flown.CarryM - touch[1];
            f.RightErrorM = flown.RightM - touch[2];
            f.AirSecError = flown.EndSec - touch[0];
            int step = everyFrame ? 1 : 30;
            for (int i = 0; i <= captured.TouchIndex && i < captured.Samples.Count; i += step)
            {
                double[] s = captured.Samples[i];
                FlightSample m = NearestSample(flown.Path, s[0]);
                f.WorstRollDeg = Math.Max(f.WorstRollDeg, Math.Abs(m.RollDeg - s[12]));
                f.WorstNoseDeg = Math.Max(f.WorstNoseDeg, Math.Abs(m.NoseDeg - s[13]));
                f.Frames++;
            }
            return f;
        }

        /// <summary>The model's sample nearest a capture's frame, for reading the two side by side.</summary>
        public static FlightSample NearestSample(List<FlightSample> path, double tSec)
        {
            if (path.Count == 0) return new FlightSample();
            int best = 0;
            double bestD = Math.Abs(path[0].TimeSec - tSec);
            for (int i = 1; i < path.Count; i++)
            {
                double d = Math.Abs(path[i].TimeSec - tSec);
                if (d < bestD) { bestD = d; best = i; }
            }
            return path[best];
        }

        private static double Parse(string s, double fallback)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }
    }
}
