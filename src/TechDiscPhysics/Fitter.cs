// Fitter.cs - finding the ten numbers by least squares, not by trial and error.
//
// The task asked for a clever method over trial and error, and this is the one that fits: the
// residual of every throw is the vector of its differences from the recorded flight - carry,
// sideways, apex, air time, each divided by the size of the thing it measures - and the tuning
// is the parameter vector that minimises the sum of those squares. Because the residual is a
// vector, Levenberg-Marquardt can step on all ten numbers at once from the Jacobian of the
// flights rather than moving one number at a time, which is what makes a 63-throw fit finish in
// seconds rather than an afternoon.
//
// A flight simulation is a loop over a few hundred steps and its derivative with respect to a
// parameter is not written anywhere, so the Jacobian is measured: each parameter is nudged and
// the flights re-run. That is eight extra runs of the set per iteration, and eight runs of a
// few dozen throws is nothing.
//
// LM is a local method, so the fit is started from several random points as well as from the
// tuning it is asked to start at: the residual surface of a disc's flight has more than one dip
// (a lift curve read at a shifted angle of attack can stand in for a bigger lift curve), and
// starting from identity alone finds one dip and calls it the answer. The report says which
// starts found what, so a second reading can see how much the answer depends on where it began.
//
// Bounds are the honest limits of "a fine tune of the normal game engine": nothing here lets the
// engine flip a disc's aerodynamics upside down or run it on a coefficient nobody would author.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscPhysics
{
    public sealed class Param
    {
        public string Name;
        public double Lo;
        public double Hi;
        public double Initial;

        public Param(string name, double lo, double hi, double initial)
        {
            Name = name; Lo = lo; Hi = hi; Initial = initial;
        }

        public double Clamp(double v) { return v < Lo ? Lo : (v > Hi ? Hi : v); }
        public double Span { get { return Hi - Lo; } }
    }

    public sealed class FitResult
    {
        public ParamSet Params;
        public double[] Values;
        public AeroTuning Tuning;
        public double Cost;
        public int Evaluations;
        public string Started;
        public string Method;
        public List<string> Notes = new List<string>();

        public string Describe()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Values.Length; i++)
                sb.Append(Params == null ? "p" + i : Params.Names[i]).Append('=').Append(Values[i].ToString("0.000000", CultureInfo.InvariantCulture)).Append(' ');
            return sb.ToString().Trim();
        }
    }

    /// <summary>The parameter block a fit moves. Names are the cfg keys, so a result writes
    /// itself.</summary>
    public sealed class ParamSet
    {
        public readonly Param[] Items;
        public readonly string[] Names;

        public ParamSet(params Param[] items)
        {
            Items = items;
            Names = new string[items.Length];
            for (int i = 0; i < items.Length; i++) Names[i] = items[i].Name;
        }

        public int Count { get { return Items.Length; } }

        public double[] Initial()
        {
            double[] v = new double[Items.Length];
            for (int i = 0; i < Items.Length; i++) v[i] = Items[i].Initial;
            return v;
        }

        /// The tuning a parameter vector stands for, on top of a base tuning.
        public AeroTuning TuningOf(double[] v, AeroTuning baseTuning)
        {
            AeroTuning t = baseTuning == null ? AeroTuning.Identity() : baseTuning.Clone();
            for (int i = 0; i < Items.Length; i++) Apply(t, Items[i].Name, Items[i].Clamp(v[i]));
            return t;
        }

        public double[] Clamp(double[] v)
        {
            double[] o = new double[v.Length];
            for (int i = 0; i < v.Length; i++) o[i] = Items[i].Clamp(v[i]);
            return o;
        }

        public string BoundsText()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Items.Length; i++)
                sb.Append(Items[i].Name).Append(" [").Append(Items[i].Lo.ToString("0.###", CultureInfo.InvariantCulture))
                  .Append(", ").Append(Items[i].Hi.ToString("0.###", CultureInfo.InvariantCulture)).Append("]");
            return sb.ToString();
        }

        private static void Apply(AeroTuning t, string name, double v)
        {
            switch (name)
            {
                case "liftScale": t.LiftScale = v; break;
                case "dragScale": t.DragScale = v; break;
                case "momentScale": t.MomentScale = v; break;
                case "momentOffset": t.MomentOffset = v; break;
                case "aoaOffsetDeg": t.AoaOffsetDeg = v; break;
                case "spinBleedRadPerStep": t.SpinBleedRadPerStep = v; break;
                case "transverseDragPerStep": t.TransverseDragPerStep = v; break;
                case "inertiaScale": t.InertiaScale = v; break;
                case "turnAccelPerTurnNumber": t.TurnAccelPerTurnNumber = v; break;
                case "fadeAccelPerFadeNumber": t.FadeAccelPerFadeNumber = v; break;
                default: throw new ArgumentException("no tuning parameter named " + name);
            }
        }

        /// The ten numbers, with the game's own values as the starting point.
        ///
        /// `inertiaScale` and `transverseDragPerStep` are not here. The trails the shipped disc
        /// leaves (`trail`, analysis\tuned-physics\attitude-trails.md) say its attitude drifts at
        /// `torque / ((jz - jxy) * mass * spin) * (1 - 0.05)`, so those two numbers and
        /// `momentScale` are one lever on the model and on the game alike: the torque, the tensor
        /// the game writes, and the 5 percent the step shaves off the transverse spin all divide
        /// the same drift. Fitting all three asks the fit to choose between answers that fly the
        /// same disc, which is how a stage 1 came back with inertia 4.1 and transverse drag 0.6 on
        /// a flight the model already reproduced. `momentScale` is the one kept, because it is the
        /// coefficient's own number and the one the curve patches move.
        public static ParamSet Coarse()
        {
            return new ParamSet(
                new Param("liftScale", 0.20, 4.0, 1.0),
                new Param("dragScale", 0.20, 4.0, 1.0),
                new Param("momentScale", -2.0, 2.0, 1.0),
                new Param("momentOffset", -0.05, 0.05, 0.0),
                new Param("aoaOffsetDeg", -14.0, 14.0, 0.0),
                new Param("spinBleedRadPerStep", 0.0, 0.06, 0.02),
                new Param("turnAccelPerTurnNumber", -2.0, 8.0, 0.0),
                new Param("fadeAccelPerFadeNumber", -2.0, 8.0, 0.0));
        }

        /// <summary>What stage 1 may move: the same eight without the turn and fade. The shipped
        /// `DiscFlightBehaviour.FixedUpdate` has no turn or fade force in it - the mold's flight
        /// numbers are read nowhere in that step - so a turn or fade number fitted on a game row is
        /// the fit inventing a sideways drift to soak up a carry error, and the game would then be
        /// handed its opposite. Stage 1 is the model becoming the game's step; only the numbers that
        /// step has are its.</summary>
        public static ParamSet Calibration()
        {
            return new ParamSet(
                new Param("liftScale", 0.50, 2.0, 1.0),
                new Param("dragScale", 0.50, 2.0, 1.0),
                new Param("momentScale", 0.0, 2.0, 1.0),
                new Param("momentOffset", -0.03, 0.03, 0.0),
                new Param("aoaOffsetDeg", -8.0, 8.0, 0.0),
                new Param("spinBleedRadPerStep", 0.0, 0.04, 0.02));
        }

        /// The same eight held to a fine tune: what the tuned engine is allowed to move on top of
        /// the game's own aerodynamics.
        public static ParamSet Fine()
        {
            return new ParamSet(
                new Param("liftScale", 0.40, 3.0, 1.0),
                new Param("dragScale", 0.40, 3.0, 1.0),
                new Param("momentScale", -1.5, 2.0, 1.0),
                new Param("momentOffset", -0.03, 0.03, 0.0),
                new Param("aoaOffsetDeg", -10.0, 10.0, 0.0),
                new Param("spinBleedRadPerStep", 0.0, 0.05, 0.02),
                new Param("turnAccelPerTurnNumber", -4.0, 14.0, 0.0),
                new Param("fadeAccelPerFadeNumber", -4.0, 14.0, 0.0));
        }

        /// <summary>The eight numbers a mold may move on top of the shared tune: the curve and step
        /// knobs, and its own turn and fade. Turn and fade are the one term the shipped aerodynamics
        /// do not have at all, and their two numbers say how many metres per second squared a turn
        /// or fade number is worth. Fitted once and shared they are a single property of the model's
        /// mapping from a mold's flight numbers to a sideways force; fitted per mold with a loose
        /// band they become a free sideways drift - a midrange on eight flights once came out at
        /// 11 m/s^2 per fade number, three times what a driver's fade is worth, and the disc's line
        /// was matched by that rather than by its curve. So the band is kept narrow, around the
        /// shared answer's own size: a mold's fade is allowed to be worth more or less than another
        /// mold's by about three times, which is what TechDisc's own flight numbers differ by, and
        /// it is needed - at 45 mph and 10 degrees of anhyzer the sideways line and the carry move
        /// together with lift, and one shared fade cannot pull an Explorer's line back while a
        /// Captain's stays put.</summary>
        public static ParamSet Mold()
        {
            return new ParamSet(
                new Param("liftScale", 0.40, 3.0, 1.0),
                new Param("dragScale", 0.40, 3.0, 1.0),
                new Param("momentScale", -1.5, 2.0, 1.0),
                new Param("momentOffset", -0.03, 0.03, 0.0),
                new Param("aoaOffsetDeg", -10.0, 10.0, 0.0),
                new Param("spinBleedRadPerStep", 0.0, 0.05, 0.02),
                new Param("turnAccelPerTurnNumber", -2.0, 2.5, 0.0),
                new Param("fadeAccelPerFadeNumber", -1.0, 2.5, 0.0));
        }

        /// <summary>The correction a disc's own three rows are allowed to move: its two accelerations
        /// and nothing else. plans\tuned-flight-every-disc.md's rule is that a disc's numbers come from
        /// its mold plus at most a two-number correction, because three rows that were allowed to move
        /// lift and moment would fit the tee they were thrown from rather than the disc - and three
        /// rows are twelve residuals, so two parameters is a fit rather than a memorisation.
        ///
        /// Each is a delta on its class table (a fit starts at 0, which is the class number, and
        /// reports what it added). The band is the class answer's own size either way: a disc's turn
        /// may be worth about twice what its class's is, which is the spread the three accepted discs
        /// already showed - Captain's fade worth +0.205 and Explorer's -0.358 per point - with room
        /// beyond it for a disc whose class table was fitted on a different disc entirely.
        ///
        /// The acceleration whose flight number is 0 is not passed: it multiplies to nothing and a fit
        /// would be choosing a number no flight exercises.</summary>
        public static ParamSet Correction(bool turn, bool fade)
        {
            List<Param> items = new List<Param>();
            if (turn) items.Add(new Param("turnAccelPerTurnNumber", -2.0, 2.0, 0.0));
            if (fade) items.Add(new Param("fadeAccelPerFadeNumber", -2.0, 2.0, 0.0));
            return new ParamSet(items.ToArray());
        }

        /// <summary>A disc's own section: the six curve-side numbers plus whichever of the two
        /// accelerations its rows actually exercise. A disc whose turn number is 0 on every row it
        /// threw leaves turn out - the fit would choose a number no flight of that disc multiplies to
        /// anything but zero, and the plan says such a value must not be quoted as tuned - and its
        /// section then carries its class's turn number instead.</summary>
        public static ParamSet Section(bool turn, bool fade)
        {
            List<Param> items = new List<Param>();
            items.Add(new Param("liftScale", 0.40, 3.0, 1.0));
            items.Add(new Param("dragScale", 0.40, 3.0, 1.0));
            items.Add(new Param("momentScale", -1.5, 2.0, 1.0));
            items.Add(new Param("momentOffset", -0.03, 0.03, 0.0));
            items.Add(new Param("aoaOffsetDeg", -10.0, 10.0, 0.0));
            items.Add(new Param("spinBleedRadPerStep", 0.0, 0.05, 0.02));
            if (turn) items.Add(new Param("turnAccelPerTurnNumber", -4.0, 14.0, 0.0));
            if (fade) items.Add(new Param("fadeAccelPerFadeNumber", -4.0, 14.0, 0.0));
            return new ParamSet(items.ToArray());
        }
    }

    /// <summary>One residual per throw per metric, normalised by the size of the quantity, so
    /// carry and air time are asked for equally rather than carry shouting, then weighted by
    /// whether the acceptance test reads that metric at all.</summary>
    public static class Residuals
    {
        public static double Scale(FlightMetric m)
        {
            switch (m)
            {
                // Carry and the sideways line share a scale, because the acceptance test
                // (plans\tuned-flight-within-5m.md) asks for the same number of metres of each: a
                // metre of carry and a metre sideways are equally wrong. Carry was normalised by
                // 60 and sideways by 15, so to the cost a metre of carry was a quarter of a metre
                // sideways and the fit spent carry to buy the line - the tuned Captain rows came
                // out 5 to 15 m short while every sideways row sat inside 2 m.
                case FlightMetric.Carry: return 15.0;
                case FlightMetric.Right: return 15.0;
                case FlightMetric.Apex: return 5.0;
                case FlightMetric.AirTime: return 5.0;
                case FlightMetric.EndSpin: return 300.0;
                default: return 1.0;
            }
        }

        /// <summary>How much a metric counts in the cost. plans\tuned-flight-within-5m.md judges the
        /// tuned flight on carry and on the sideways line; apex and air time are reported and not
        /// judged. They were weighted equally, and the fit bought apex with carry: every TechDisc
        /// row ended up 5 to 8 m short while the apex sat within 0.2 m, because the apex's gradient
        /// with respect to lift is far larger than carry's and a 0.2 m apex error is worth as much
        /// as a 7 m carry error at these scales. TechDisc's flights hang about 0.4 s longer than
        /// this step does at the same apex, and that is a difference between the two models' air,
        /// not something ten numbers can buy back; it is said in the report rather than paid for in
        /// the acceptance. Apex and air time are kept at a small weight so the fit cannot land a
        /// disc by flattening the whole flight.</summary>
        public static double Weight(FlightMetric m)
        {
            switch (m)
            {
                case FlightMetric.Carry: return 1.0;
                case FlightMetric.Right: return 1.0;
                case FlightMetric.Apex: return 0.12;
                case FlightMetric.AirTime: return 0.12;
                case FlightMetric.EndSpin: return 0.15;
                default: return 1.0;
            }
        }

        /// <summary>A bad flight (no ground reached, a number that is not a number) is a large
        /// residual rather than a crash: a tuning that cannot throw a disc is a wrong tuning.</summary>
        public const double BadResidual = 100.0;

        /// <summary>How many readings of a flight's attitude and height the residuals carry. The
        /// targets file writes five - a fifth, two fifths, three fifths and four fifths of the
        /// flight's own air time, and the touch itself - and a case whose row states none pays
        /// nothing for them, which is every game row: the trail of a shipped throw is a
        /// `Debug.AttitudeProbeFile` capture, not a telemetry row.</summary>
        public const int AttitudeSamples = AttitudeTarget.MaxSamples;

        /// <summary>Roll, nose and height at each of those readings.</summary>
        public const int AttitudeSlots = AttitudeSamples * 3;

        /// <summary>What one condition costs in residuals: the four end numbers of the flight,
        /// plus its attitude trail where the row states one.</summary>
        public static int SlotsPerCase(FlightMetric[] metrics)
        {
            return metrics.Length + AttitudeSlots;
        }

        /// <summary>Which of the three trail kinds a slot is: 0 roll, 1 nose, 2 height.</summary>
        public static int AttitudeKind(int slot) { return slot / AttitudeSamples; }

        public static int AttitudeIndex(int slot) { return slot % AttitudeSamples; }

        /// <summary>The name a trail kind is reported under.</summary>
        public static string AttitudeName(int kind)
        {
            switch (kind)
            {
                case 0: return "roll";
                case 1: return "nose";
                default: return "height";
            }
        }

        /// <summary>The scale a trail reading is normalised by. Ten degrees of lean and three
        /// metres of height are about the sizes at which a person reading a flight says it is the
        /// wrong flight, and they are about what this tuning can move without moving the lie.</summary>
        public static double AttitudeScale(int kind)
        {
            return kind == 2 ? 3.0 : 10.0;
        }

        /// <summary>What a trail reading is worth. The acceptance test is the lie, so the trail is
        /// weighted under carry and the sideways line and over apex and air time: it is the means
        /// the plan names for reaching that lie - the disc's lean through the flight is what turns
        /// it - but paid at the lie's rate the fit would buy lean with the landing. Height is the
        /// cheapest of the three because the apex already pays for the height the flight reaches;
        /// this only holds the shape under it.</summary>
        public static double AttitudeWeight(int kind)
        {
            switch (kind)
            {
                case 0: return 0.22;
                case 1: return 0.22;
                default: return 0.10;
            }
        }

        public static double[] Of(IReadOnlyList<FlightCase> cases, AeroTuning tuning,
                                  Func<FlightCase, AeroTuning, FlightResult> simulate,
                                  FlightMetric[] metrics)
        {
            int per = SlotsPerCase(metrics);
            double[] r = new double[cases.Count * per];
            for (int i = 0; i < cases.Count; i++)
            {
                FlightCase c = cases[i];
                FlightResult m = null;
                try { m = simulate(c, tuning); }
                catch (Exception) { m = null; }
                for (int j = 0; j < metrics.Length; j++)
                {
                    double v = m == null ? double.NaN : m.Get(metrics[j]);
                    double want = c.Target.Get(metrics[j]);
                    if (metrics[j] == FlightMetric.EndSpin && !c.Target.HasEndSpin) { r[i * per + j] = 0; continue; }
                    if (double.IsNaN(v) || double.IsInfinity(v) || double.IsNaN(want))
                        r[i * per + j] = BadResidual;
                    else
                        r[i * per + j] = (v - want) / Scale(metrics[j]) * Math.Sqrt(Weight(metrics[j]));
                }

                // The flight part way through. A row that states no trail pays nothing here; a row
                // that states one against a flight that cannot say what it was leaning - a
                // simulator that saved no path - is said as a wrong flight rather than skipped,
                // because a fit that could not read the trail would stop matching it in silence.
                AttitudeTarget trail = c.Target.AttitudeOrNone();
                for (int k = 0; k < AttitudeSlots; k++)
                {
                    int j = AttitudeIndex(k);
                    int at = metrics.Length + k;
                    if (j >= trail.Count) { r[i * per + at] = 0; continue; }
                    int kind = AttitudeKind(k);
                    double want = kind == 0 ? trail.Roll(j) : kind == 1 ? trail.Nose(j) : trail.Height(j);
                    double got = double.NaN;
                    double roll, nose, height;
                    if (m != null && m.SampleAt(trail.Time(j), out roll, out nose, out height))
                        got = kind == 0 ? roll : kind == 1 ? nose : height;
                    if (double.IsNaN(got) || double.IsNaN(want))
                        r[i * per + at] = BadResidual;
                    else
                        r[i * per + at] = (got - want) / AttitudeScale(kind) * Math.Sqrt(AttitudeWeight(kind));
                }
            }
            return r;
        }

        public static double CostOf(double[] r)
        {
            double s = 0;
            for (int i = 0; i < r.Length; i++) s += r[i] * r[i];
            return s;
        }

        public static double MeanSquaredPerThrow(double[] r, int cases, int metrics)
        {
            if (cases <= 0) return double.NaN;
            return CostOf(r) / cases;
        }
    }

    /// <summary>The flights, re-run: a parameter vector in, the residual vector out.</summary>
    public delegate double[] ResidualFunc(double[] parameters);

    public static class Fitter
    {

        /// <summary>Levenberg-Marquardt on a measured Jacobian, then a pattern-search polish.</summary>
        public static FitResult LevenbergMarquardt(ParamSet p, double[] start, ResidualFunc residual,
                                                   int maxIterations, out int evaluations)
        {
            int n = p.Count;
            double[] v = p.Clamp(start);
            int evals = 0;
            double[] r = residual(v); evals++;
            double cost = Residuals.CostOf(r);
            double lambda = 1e-3;
            int iters = 0;

            for (int it = 0; it < maxIterations; it++)
            {
                iters = it + 1;
                double[,] j = Jacobian(p, v, residual, r, ref evals);
                double[] jtjDiag = new double[n];
                double[] g = new double[n];
                double[,] a = new double[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int k = 0; k < n; k++)
                    {
                        double s = 0;
                        for (int m = 0; m < r.Length; m++) s += j[m, i] * j[m, k];
                        a[i, k] = s;
                    }
                    g[i] = 0;
                    for (int m = 0; m < r.Length; m++) g[i] += j[m, i] * r[m];
                    g[i] = -g[i];
                }

                bool moved = false;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    double[,] d = new double[n, n];
                    for (int i = 0; i < n; i++)
                        for (int k = 0; k < n; k++) d[i, k] = a[i, k] + (i == k ? lambda * (a[i, i] + 1e-9) : 0);
                    double[] step;
                    if (!Solve(d, g, out step)) { lambda *= 8; continue; }
                    double scale = 1.0;
                    for (int i = 0; i < n; i++)
                    {
                        double span = p.Items[i].Span;
                        if (span <= 0) continue;
                        double lim = 0.5 * span;
                        if (Math.Abs(step[i]) > lim) scale = Math.Min(scale, lim / Math.Abs(step[i]));
                    }
                    double[] nv = new double[n];
                    for (int i = 0; i < n; i++) nv[i] = p.Items[i].Clamp(v[i] + step[i] * scale);
                    double[] nr = residual(nv); evals++;
                    double nc = Residuals.CostOf(nr);
                    if (nc < cost - 1e-12)
                    {
                        v = nv; r = nr; cost = nc;
                        lambda = Math.Max(lambda * 0.3, 1e-9);
                        moved = true;
                        break;
                    }
                    lambda *= 8;
                    if (lambda > 1e9) break;
                }
                if (!moved) break;
                if (it >= 2 && cost < 1e-9) break;
            }
            evaluations = evals;
            FitResult res = new FitResult();
            res.Params = p;
            res.Values = v;
            res.Cost = cost;
            res.Evaluations = evals;
            res.Method = "Levenberg-Marquardt, " + iters + " iterations, Jacobian measured";
            return res;
        }

        private static double[,] Jacobian(ParamSet p, double[] v, ResidualFunc residual, double[] r, ref int evals)
        {
            int n = p.Count;
            int m = r.Length;
            double[,] j = new double[m, n];
            for (int i = 0; i < n; i++)
            {
                double h = Math.Max(p.Items[i].Span * 1e-3, 1e-5);
                double[] nv = (double[])v.Clone();
                double back = nv[i];
                nv[i] = p.Items[i].Clamp(back + h);
                double[] rr = residual(nv); evals++;
                double dv = nv[i] - back;
                if (Math.Abs(dv) < 1e-12) { for (int k = 0; k < m; k++) j[k, i] = 0; continue; }
                for (int k = 0; k < m; k++)
                {
                    double d = (rr[k] - r[k]) / dv;
                    j[k, i] = double.IsNaN(d) || double.IsInfinity(d) ? 0 : d;
                }
            }
            return j;
        }

        /// Gaussian elimination with partial pivoting on a small symmetric system.
        public static bool Solve(double[,] a, double[] b, out double[] x)
        {
            int n = b.Length;
            double[,] m = new double[n, n + 1];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < n; k++) m[i, k] = a[i, k];
                m[i, n] = b[i];
            }
            for (int col = 0; col < n; col++)
            {
                int pivot = col;
                for (int i = col + 1; i < n; i++)
                    if (Math.Abs(m[i, col]) > Math.Abs(m[pivot, col])) pivot = i;
                if (Math.Abs(m[pivot, col]) < 1e-14) { x = null; return false; }
                if (pivot != col)
                    for (int k = col; k <= n; k++) { double t = m[col, k]; m[col, k] = m[pivot, k]; m[pivot, k] = t; }
                double div = m[col, col];
                for (int k = col; k <= n; k++) m[col, k] /= div;
                for (int i = 0; i < n; i++)
                {
                    if (i == col) continue;
                    double f = m[i, col];
                    if (f == 0) continue;
                    for (int k = col; k <= n; k++) m[i, k] -= f * m[col, k];
                }
            }
            x = new double[n];
            for (int i = 0; i < n; i++) x[i] = m[i, n];
            for (int i = 0; i < n; i++)
                if (double.IsNaN(x[i]) || double.IsInfinity(x[i])) { x = null; return false; }
            return true;
        }

        /// <summary>Pattern search: move one number at a time, shrink when nothing helps. It
        /// finishes what LM started on a surface LM's linear model cannot follow, and it is the
        /// method the random starts are polished with.</summary>
        public static FitResult PatternSearch(ParamSet p, double[] start, ResidualFunc residual,
                                              int rounds, double startStepFraction, out int evaluations)
        {
            int n = p.Count;
            double[] v = p.Clamp(start);
            int evals = 0;
            double cost = Residuals.CostOf(residual(v)); evals++;
            double step = startStepFraction;
            for (int round = 0; round < rounds; round++)
            {
                bool improved = false;
                for (int i = 0; i < n; i++)
                {
                    double h = step * p.Items[i].Span;
                    if (h <= 0) continue;
                    for (int dir = -1; dir <= 1; dir += 2)
                    {
                        double[] nv = (double[])v.Clone();
                        nv[i] = p.Items[i].Clamp(v[i] + dir * h);
                        if (nv[i] == v[i]) continue;
                        double c = Residuals.CostOf(residual(nv)); evals++;
                        if (c < cost - 1e-12) { v = nv; cost = c; improved = true; }
                    }
                }
                if (!improved) step *= 0.5;
                if (step < 1e-4) break;
            }
            evaluations = evals;
            FitResult res = new FitResult();
            res.Params = p;
            res.Values = v;
            res.Cost = cost;
            res.Evaluations = evals;
            res.Method = "pattern search, step shrunk to " + step.ToString("0.0000", CultureInfo.InvariantCulture);
            return res;
        }

        /// <summary>Fit from several starts: the caller's starting point and random ones inside
        /// the bounds, each polished and then refined by LM. The best cost wins, and the notes
        /// say what the others found.</summary>
        public static FitResult MultiStart(ParamSet p, ResidualFunc residual, int restarts,
                                           int seed, int lmIterations)
        {
            int evals = 0;
            List<FitResult> found = new List<FitResult>();
            int lmEval;
            FitResult best = LevenbergMarquardt(p, p.Initial(), residual, lmIterations, out lmEval);
            best.Started = "the game's own values";
            evals += best.Evaluations + lmEval;
            found.Add(best);

            Random rnd = new Random(seed);
            for (int k = 0; k < restarts; k++)
            {
                double[] v = new double[p.Count];
                for (int i = 0; i < p.Count; i++)
                    v[i] = p.Items[i].Lo + p.Items[i].Span * rnd.NextDouble();
                int pe;
                FitResult r = PatternSearch(p, v, residual, 40, 0.25, out pe);
                int le;
                r = LevenbergMarquardt(p, r.Values, residual, Math.Max(12, lmIterations / 2), out le);
                r.Evaluations += pe;
                r.Started = "random start " + (k + 1);
                evals += r.Evaluations + le;
                found.Add(r);
            }

            found.Sort(delegate (FitResult a, FitResult b) { return a.Cost.CompareTo(b.Cost); });
            FitResult top = found[0];
            int pe2;
            FitResult polish = PatternSearch(p, top.Values, residual, 60, 0.05, out pe2);
            int le2;
            polish = LevenbergMarquardt(p, polish.Values, residual, lmIterations, out le2);
            polish.Evaluations += top.Evaluations + pe2 + le2;
            polish.Started = found.Count > 1 && top.Cost < found[1].Cost
                ? top.Started + " (best of " + found.Count + " starts)"
                : top.Started + " (" + found.Count + " starts tied)";
            polish.Notes.Add("starts tried: " + found.Count + "; costs " + Costs(found));
            polish.Notes.Add("second best cost " + (found.Count > 1 ? found[1].Cost.ToString("0.0000", CultureInfo.InvariantCulture) : "n/a")
                            + ", which is " + (found.Count > 1 ? SecondBestDistance(found) : "n/a"));
            polish.Evaluations += evals;
            return polish;
        }

        private static string Costs(List<FitResult> found)
        {
            StringBuilder sb = new StringBuilder();
            int n = Math.Min(found.Count, 8);
            for (int i = 0; i < n; i++)
                sb.Append(found[i].Cost.ToString("0.0000", CultureInfo.InvariantCulture)).Append(' ');
            return sb.ToString().Trim();
        }

        /// How far the runner-up tuning is from the winner, in parameter spans: a second dip far
        /// away says the answer is not the only one, and the report says so.
        private static string SecondBestDistance(List<FitResult> found)
        {
            if (found.Count < 2) return "n/a";
            double worst = 0;
            FitResult a = found[0], b = found[1];
            for (int i = 0; i < a.Values.Length; i++)
            {
                double span = a.Values[i] == 0 ? Math.Abs(b.Values[i]) : Math.Abs(b.Values[i] - a.Values[i]) / Math.Max(1e-9, Math.Abs(a.Values[i]));
                if (span > worst) worst = span;
            }
            return "up to " + worst.ToString("0.00", CultureInfo.InvariantCulture) + " times away on a single number";
        }
    }
}
