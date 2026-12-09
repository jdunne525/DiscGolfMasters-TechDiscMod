// FlightLaw.cs - the transform: the two sideways accelerations of a disc nobody threw, from the
// fields of its own DiscMold, and the leave-one-out test that decides whether a term is in it.
//
// plans\tuned-flight-every-disc.md's tier 3. A disc that was thrown gets a class table plus, at most,
// a two-number correction fitted on its own three rows; a disc nobody threw gets these. Only the two
// accelerations are transformed, because only those two are reachable from a mold's numbers: the
// curve-side quantities belong to the disc's curve asset, which the plugin reads off the disc itself
// and cannot write, so a law over lift or moment would be a number the game cannot be given.
//
// The inputs are the mold's own speed / turn / fade ratings, its class and its mass, and the plan says
// the law starts small and earns its terms. Earning a term here means leave-one-out: hold each disc's
// own acceleration out, predict it from a law fitted on the other discs, and keep the term only when
// dropping it makes that held-out error worse. A law whose terms in-sample predict and held-out do not
// is the memorising the brief rules out, so what the report quotes is the held-out number.
//
// The class terms are fitted as effect codes - they sum to zero, so the base is the grand mean and a
// class term says how far that class sits from it. Fitting a base and three class offsets as free
// numbers would be one equation short: adding a constant to all three offsets and taking it from the
// base changes nothing, which is how a fit hands out an answer nobody can read.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscPhysics
{
    /// <summary>The law's shape: an acceleration per flight-number point, plus a class offset, plus a
    /// mass term, for each of the two accelerations. Every term defaults to 0, so a law with nothing in
    /// it says nothing about a disc and the caller falls back to the base.</summary>
    public sealed class FlightLaw
    {
        public double TurnBase, TurnPerSpeed, TurnPerTurn, TurnClassDriver, TurnClassMidrange, TurnClassPutter, TurnPer100g;
        public double FadeBase, FadePerSpeed, FadePerFade, FadeClassDriver, FadeClassMidrange, FadeClassPutter, FadePer100g;

        /// Whether either side of the law says anything. A law with all-zero terms is not a tier, and
        /// a file with no [Law] block leaves the base as the last resort.
        public bool HasTerms()
        {
            return TurnBase != 0 || TurnPerSpeed != 0 || TurnPerTurn != 0 || TurnPer100g != 0
                   || TurnClassDriver != 0 || TurnClassMidrange != 0 || TurnClassPutter != 0
                   || FadeBase != 0 || FadePerSpeed != 0 || FadePerFade != 0 || FadePer100g != 0
                   || FadeClassDriver != 0 || FadeClassMidrange != 0 || FadeClassPutter != 0;
        }

        /// m/s^2 per point of the disc's turn number, for a mold of these fields.
        public double TurnAccel(double speedRating, double turnRating, MoldClass cls, double massKg)
        {
            return TurnBase + TurnPerSpeed * speedRating + TurnPerTurn * turnRating
                   + ClassOffset(cls, TurnClassDriver, TurnClassMidrange, TurnClassPutter)
                   + TurnPer100g * (massKg * 10.0);
        }

        /// m/s^2 per point of the disc's fade number.
        public double FadeAccel(double speedRating, double fadeRating, MoldClass cls, double massKg)
        {
            return FadeBase + FadePerSpeed * speedRating + FadePerFade * fadeRating
                   + ClassOffset(cls, FadeClassDriver, FadeClassMidrange, FadeClassPutter)
                   + FadePer100g * (massKg * 10.0);
        }

        /// The simulator knows three classes - the shipped curves and inertia constants group
        /// DistanceDriver, FairwayDriver and ControlDriver as one - and the putter is the last of them.
        private static double ClassOffset(MoldClass cls, double driver, double midrange, double putter)
        {
            if (cls == MoldClass.Driver) return driver;
            if (cls == MoldClass.Midrange) return midrange;
            return putter;
        }

        /// <summary>The tuning the law gives a disc: identity with the two accelerations under it. Not
        /// the file's base - a disc nobody threw flies its own curve asset, and the base is another
        /// class's coefficient scales, which is what put an untuned disc 29 m short
        /// (plans\tuned-flight-every-disc.md, "A disc with no section of its own today gets the base").</summary>
        public AeroTuning TuningFor(double speedRating, double turnRating, double fadeRating,
                                    MoldClass cls, double massKg)
        {
            AeroTuning t = AeroTuning.Identity();
            t.TurnAccelPerTurnNumber = TurnAccel(speedRating, turnRating, cls, massKg);
            t.FadeAccelPerFadeNumber = FadeAccel(speedRating, fadeRating, cls, massKg);
            return t;
        }

        /// The law's keys, so a reader can name which terms it holds. `turnAccelBase` is the grand
        /// mean of the classes and each class key is that class's distance from it; the two sum to
        /// zero across the classes by construction, which is what makes them one equation each.
        public static bool SetKey(FlightLaw l, string key, double value)
        {
            switch (key)
            {
                case "turnAccelBase": l.TurnBase = value; return true;
                case "turnAccelPerSpeed": l.TurnPerSpeed = value; return true;
                case "turnAccelPerTurn": l.TurnPerTurn = value; return true;
                case "turnAccelClassDriver": l.TurnClassDriver = value; return true;
                case "turnAccelClassMidrange": l.TurnClassMidrange = value; return true;
                case "turnAccelClassPutter": l.TurnClassPutter = value; return true;
                case "turnAccelPer100g": l.TurnPer100g = value; return true;
                case "fadeAccelBase": l.FadeBase = value; return true;
                case "fadeAccelPerSpeed": l.FadePerSpeed = value; return true;
                case "fadeAccelPerFade": l.FadePerFade = value; return true;
                case "fadeAccelClassDriver": l.FadeClassDriver = value; return true;
                case "fadeAccelClassMidrange": l.FadeClassMidrange = value; return true;
                case "fadeAccelClassPutter": l.FadeClassPutter = value; return true;
                case "fadeAccelPer100g": l.FadePer100g = value; return true;
                default: return false;
            }
        }

        public string ToCfg()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# [Law] - the transform for a disc nobody threw: the two sideways accelerations");
            sb.AppendLine("# from the mold's own fields (speed, turn, fade ratings, class, mass). Nothing");
            sb.AppendLine("# else is transformed: the curve-side numbers belong to the disc's curve asset,");
            sb.AppendLine("# which the plugin reads off the disc and cannot write.");
            sb.AppendLine("# The bases are tuned-flight.cfg's base values, so a disc the law covers starts");
            sb.AppendLine("# where a disc with no section of its own starts today. Each class key is that");
            sb.AppendLine("# class's distance from the base, and the three sum to zero, so the base is the");
            sb.AppendLine("# grand mean rather than one class's number wearing a hat. DistanceDriver,");
            sb.AppendLine("# FairwayDriver and ControlDriver are one class here - the shipped curves and");
            sb.AppendLine("# inertia constants group them - so a mold type is what a section is keyed by");
            sb.AppendLine("# and a class is what the law is keyed by.");
            sb.AppendLine("# Only the terms a leave-one-out test wanted are written; a term dropped is 0.");
            sb.AppendLine("turnAccelBase=" + Fmt(TurnBase));
            sb.AppendLine("turnAccelPerSpeed=" + Fmt(TurnPerSpeed));
            sb.AppendLine("turnAccelPerTurn=" + Fmt(TurnPerTurn));
            sb.AppendLine("turnAccelClassDriver=" + Fmt(TurnClassDriver));
            sb.AppendLine("turnAccelClassMidrange=" + Fmt(TurnClassMidrange));
            sb.AppendLine("turnAccelClassPutter=" + Fmt(TurnClassPutter));
            sb.AppendLine("turnAccelPer100g=" + Fmt(TurnPer100g));
            sb.AppendLine("fadeAccelBase=" + Fmt(FadeBase));
            sb.AppendLine("fadeAccelPerSpeed=" + Fmt(FadePerSpeed));
            sb.AppendLine("fadeAccelPerFade=" + Fmt(FadePerFade));
            sb.AppendLine("fadeAccelClassDriver=" + Fmt(FadeClassDriver));
            sb.AppendLine("fadeAccelClassMidrange=" + Fmt(FadeClassMidrange));
            sb.AppendLine("fadeAccelClassPutter=" + Fmt(FadeClassPutter));
            sb.AppendLine("fadeAccelPer100g=" + Fmt(FadePer100g));
            return sb.ToString();
        }

        private static string Fmt(double v) { return v.ToString("0.000000", CultureInfo.InvariantCulture); }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "turn {0:F3} + {1:F3}/speed + {2:F3}/turn (driver {3:+0.000;-0.000} mid {4:+0.000;-0.000} putt {5:+0.000;-0.000})" +
                "  fade {6:F3} + {7:F3}/speed + {8:F3}/fade (driver {9:+0.000;-0.000} mid {10:+0.000;-0.000} putt {11:+0.000;-0.000})",
                TurnBase, TurnPerSpeed, TurnPerTurn, TurnClassDriver, TurnClassMidrange, TurnClassPutter,
                FadeBase, FadePerSpeed, FadePerFade, FadeClassDriver, FadeClassMidrange, FadeClassPutter);
        }
    }

    /// <summary>One disc's fitted acceleration, as the law's regression reads it: the mold's fields and
    /// the acceleration that disc's own rows said it needed - the class number with that disc's
    /// correction on top, which is what the disc actually flew.</summary>
    public sealed class LawPoint
    {
        public string Disc;
        public double SpeedRating;
        public double TurnRating;
        public double FadeRating;
        public double MassKg;
        public MoldClass Class;
        public double TurnAccel;
        public double FadeAccel;
        /// <summary>Whether the disc's rows could see this acceleration at all: a turn number of 0
        /// multiplies the turn acceleration to zero, so the fitted number never moved the disc and is
        /// not evidence about what a turn is worth.</summary>
        public bool TurnVisible;
        public bool FadeVisible;
    }

    public sealed class LawRegression
    {
        public FlightLaw Law = new FlightLaw();
        public List<string> TermsTurn = new List<string>();
        public List<string> TermsFade = new List<string>();
        /// <summary>Held-out error, m/s^2 per number: each disc predicted by a law fitted on the others.</summary>
        public double LooRmseTurn, LooRmseFade;
        public double FitRmseTurn, FitRmseFade;
        public Dictionary<string, double> LooTurnByDisc = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> LooFadeByDisc = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public List<string> Notes = new List<string>();
    }

    /// <summary>Fit the law over the discs that were thrown and corrected.</summary>
    public static class LawFitter
    {
        /// The terms a law may hold, in the order the search tries dropping them. `class` is the pair
        /// of effect codes (driver and midrange against the putter, which is their -1), `mass` the
        /// per-100 g term. A term whose columns take one value across the discs is not fitted at all,
        /// which is what a bag of discs that all weigh the same says about mass.
        public static readonly string[] CandidateTerms = { "speed", "turn", "class", "mass" };

        /// <summary>Fit both accelerations, choosing each one's terms by leave-one-out.</summary>
        public static LawRegression Fit(List<LawPoint> points)
        {
            LawRegression r = new LawRegression();
            FitOne(points, r, true);
            FitOne(points, r, false);
            return r;
        }

        private static void FitOne(List<LawPoint> points, LawRegression r, bool turn)
        {
            List<LawPoint> seen = new List<LawPoint>();
            List<LawPoint> unseen = new List<LawPoint>();
            foreach (LawPoint p in points)
                if (turn ? p.TurnVisible : p.FadeVisible) seen.Add(p); else unseen.Add(p);

            string which = turn ? "turn" : "fade";
            if (unseen.Count > 0)
                r.Notes.Add(which + " accel is fitted on " + seen.Count + " discs; " + unseen.Count
                            + " leave that term at the class or law number, because their " + which
                            + " number is 0 and multiplies it away: " + string.Join(", ", Names(unseen)));
            if (seen.Count < 3)
            {
                r.Notes.Add(which + " law not fitted: " + seen.Count + " discs exercise that acceleration,"
                            + " and three is the fewest that says anything about a term");
                return;
            }

            // Start from the candidates that say anything at all: a column every disc fills with the
            // same number is not a term, it is the intercept wearing a hat, and leaving it in makes the
            // normal equations singular - which is how a bag of discs that all weigh 175 g would get a
            // fitted mass coefficient it cannot have.
            List<string> keep = new List<string>();
            foreach (string t in CandidateTerms)
            {
                if (HasSpread(seen, t)) keep.Add(t);
                else r.Notes.Add(which + " law: " + t + " is not fitted, because every disc thrown has "
                                  + "the same value for it - there is nothing for a coefficient to say");
            }
            double best = LooRmse(seen, keep, turn);
            double bestFit = Rmse(seen, keep, turn);
            while (keep.Count > 0)
            {
                int drop = -1;
                double dropBest = double.NaN, dropFit = double.NaN;
                foreach (string t in keep)
                {
                    if (!HasSpread(seen, t)) continue;
                    List<string> trial = new List<string>(keep);
                    trial.Remove(t);
                    double v = LooRmse(seen, trial, turn);
                    if (v <= best + 1e-9 && (double.IsNaN(dropBest) || v < dropBest - 1e-12))
                    { drop = keep.IndexOf(t); dropBest = v; dropFit = Rmse(seen, trial, turn); }
                }
                if (drop < 0) break;
                r.Notes.Add(which + " law: dropped " + keep[drop] + " - held-out error "
                            + dropBest.ToString("0.000", CultureInfo.InvariantCulture)
                            + " m/s^2 per number against " + best.ToString("0.000", CultureInfo.InvariantCulture)
                            + " with it");
                keep.RemoveAt(drop);
                best = dropBest;
                bestFit = dropFit;
            }
            if (keep.Count == 0)
                r.Notes.Add(which + " law keeps its base alone: no term survived leave-one-out, so the"
                            + " transform says this acceleration is one number for every disc");

            double[] coef = Solve(seen, keep, turn);
            Put(r.Law, turn, coef, keep);
            if (turn) { r.TermsTurn = keep; r.LooRmseTurn = best; r.FitRmseTurn = bestFit; }
            else { r.TermsFade = keep; r.LooRmseFade = best; r.FitRmseFade = bestFit; }

            foreach (LawPoint p in seen)
            {
                double[] c = Solve(Without(seen, p), keep, turn);
                double got = Predict(c, keep, p, turn);
                double want = turn ? p.TurnAccel : p.FadeAccel;
                if (turn) r.LooTurnByDisc[p.Disc] = got - want;
                else r.LooFadeByDisc[p.Disc] = got - want;
            }
            r.Notes.Add(which + " law terms: " + (keep.Count == 0 ? "base only" : string.Join(" + ", keep.ToArray()))
                        + ", fitted on " + seen.Count + " discs, held-out "
                        + best.ToString("0.000", CultureInfo.InvariantCulture)
                        + " m/s^2 per number, in-sample "
                        + bestFit.ToString("0.000", CultureInfo.InvariantCulture));
        }

        private static List<string> Names(List<LawPoint> ps)
        {
            List<string> n = new List<string>();
            foreach (LawPoint p in ps) n.Add(p.Disc);
            n.Sort(StringComparer.OrdinalIgnoreCase);
            return n;
        }

        private static List<LawPoint> Without(List<LawPoint> ps, LawPoint drop)
        {
            List<LawPoint> o = new List<LawPoint>();
            foreach (LawPoint p in ps) if (!ReferenceEquals(p, drop)) o.Add(p);
            return o;
        }

        /// How many columns a term puts in the design matrix. The class term is two: a driver's code and
        /// a midrange's, each 1 for its own class and 0 otherwise, with the putter as the class of no
        /// code. `Put` then moves the three offsets onto a zero sum, so the base is their grand mean -
        /// a free base and three free offsets are one equation short, since adding a constant to the
        /// offsets and taking it from the base changes nothing a disc flies.
        private static int Columns(string term) { return term == "class" ? 2 : 1; }

        private static int Width(List<string> terms)
        {
            int n = 1;
            foreach (string t in terms) n += Columns(t);
            return n;
        }

        /// `k` counts columns within a term. The putter codes 0 in both, which is what makes its offset
        /// whatever the other two leave over once they are centred.
        private static double Column(LawPoint p, string term, bool turn, int k)
        {
            switch (term)
            {
                case "speed": return p.SpeedRating;
                case "turn": return turn ? p.TurnRating : p.FadeRating;
                case "class":
                    if (p.Class == MoldClass.Driver) return k == 0 ? 1 : 0;
                    if (p.Class == MoldClass.Midrange) return k == 1 ? 1 : 0;
                    return 0;
                case "mass": return p.MassKg * 10.0;
                default: return 0;
            }
        }

        /// Whether a term's columns take more than one value across the discs. A bag whose discs all
        /// weigh the same has no mass term to fit, and writing a fitted coefficient for it would be a
        /// made-up number.
        private static bool HasSpread(List<LawPoint> ps, string term)
        {
            for (int k = 0; k < Columns(term); k++)
            {
                double first = double.NaN;
                foreach (LawPoint p in ps)
                {
                    double v = Column(p, term, true, k);
                    if (double.IsNaN(first)) first = v;
                    else if (Math.Abs(v - first) > 1e-9) return true;
                }
            }
            return false;
        }

        private static double[] Solve(List<LawPoint> ps, List<string> terms, bool turn)
        {
            int n = Width(terms);
            double[,] a = new double[n, n];
            double[] b = new double[n];
            foreach (LawPoint p in ps)
            {
                double[] x = new double[n];
                x[0] = 1;
                int at = 1;
                foreach (string t in terms)
                    for (int k = 0; k < Columns(t); k++) x[at++] = Column(p, t, turn, k);
                double y = turn ? p.TurnAccel : p.FadeAccel;
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++) a[i, j] += x[i] * x[j];
                    b[i] += x[i] * y;
                }
            }
            // A ridge of a millionth keeps two columns that are nearly multiples of each other - two
            // discs of one class at two speeds - from turning the solve into nonsense.
            for (int i = 0; i < n; i++) a[i, i] += 1e-6;
            return SolveLinear(a, b);
        }

        private static double Predict(double[] coef, List<string> terms, LawPoint p, bool turn)
        {
            double v = coef[0];
            int at = 1;
            foreach (string t in terms)
                for (int k = 0; k < Columns(t); k++) v += coef[at++] * Column(p, t, turn, k);
            return v;
        }

        private static double LooRmse(List<LawPoint> ps, List<string> terms, bool turn)
        {
            double sum = 0;
            int n = 0;
            foreach (LawPoint p in ps)
            {
                double[] c = Solve(Without(ps, p), terms, turn);
                double d = Predict(c, terms, p, turn) - (turn ? p.TurnAccel : p.FadeAccel);
                sum += d * d;
                n++;
            }
            return n == 0 ? double.NaN : Math.Sqrt(sum / n);
        }

        private static double Rmse(List<LawPoint> ps, List<string> terms, bool turn)
        {
            double[] c = Solve(ps, terms, turn);
            double sum = 0;
            int n = 0;
            foreach (LawPoint p in ps)
            {
                double d = Predict(c, terms, p, turn) - (turn ? p.TurnAccel : p.FadeAccel);
                sum += d * d;
                n++;
            }
            return n == 0 ? double.NaN : Math.Sqrt(sum / n);
        }

        /// <summary>Where a solved coefficient goes in the law. The two class codes say how far a driver
        /// and a midrange sit above the putter, the class of no code; their mean is moved into the base,
        /// which leaves three offsets that add to zero and a base that is the grand mean of them. That
        /// centring is the whole trick: a free base and three free offsets are one equation short, since
        /// adding a constant to all three offsets and taking it from the base changes nothing a disc
        /// flies, and an uncentred fit answers with an answer nobody can read.</summary>
        private static void Put(FlightLaw law, bool turn, double[] coef, List<string> terms)
        {
            double perSpeed = 0, perNum = 0, perMass = 0, cDriver = 0, cMid = 0;
            int at = 1;
            foreach (string t in terms)
            {
                if (t == "class") { cDriver = coef[at]; cMid = coef[at + 1]; at += 2; }
                else if (t == "speed") perSpeed = coef[at++];
                else if (t == "turn") perNum = coef[at++];
                else if (t == "mass") perMass = coef[at++];
                else at += Columns(t);
            }
            double mean = (cDriver + cMid) / 3.0;
            double baseAt = coef[0] + mean;
            double oDriver = cDriver - mean, oMid = cMid - mean, oPutter = -mean;
            if (turn)
            {
                law.TurnBase = baseAt; law.TurnPerSpeed = perSpeed; law.TurnPerTurn = perNum;
                law.TurnPer100g = perMass;
                law.TurnClassDriver = oDriver; law.TurnClassMidrange = oMid;
                law.TurnClassPutter = oPutter;
            }
            else
            {
                law.FadeBase = baseAt; law.FadePerSpeed = perSpeed; law.FadePerFade = perNum;
                law.FadePer100g = perMass;
                law.FadeClassDriver = oDriver; law.FadeClassMidrange = oMid;
                law.FadeClassPutter = oPutter;
            }
        }

        /// Gaussian elimination with partial pivoting on the small normal-equation matrix.
        private static double[] SolveLinear(double[,] a, double[] b)
        {
            int n = b.Length;
            for (int col = 0; col < n; col++)
            {
                int piv = col;
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(a[r, col]) > Math.Abs(a[piv, col])) piv = r;
                if (Math.Abs(a[piv, col]) < 1e-12) continue;
                if (piv != col)
                {
                    for (int j = 0; j < n; j++) { double t = a[col, j]; a[col, j] = a[piv, j]; a[piv, j] = t; }
                    double tb = b[col]; b[col] = b[piv]; b[piv] = tb;
                }
                for (int r = col + 1; r < n; r++)
                {
                    double f = a[r, col] / a[col, col];
                    for (int j = col; j < n; j++) a[r, j] -= f * a[col, j];
                    b[r] -= f * b[col];
                }
            }
            double[] x = new double[n];
            for (int i = n - 1; i >= 0; i--)
            {
                if (Math.Abs(a[i, i]) < 1e-12) { x[i] = 0; continue; }
                double s = b[i];
                for (int j = i + 1; j < n; j++) s -= a[i, j] * x[j];
                x[i] = s / a[i, i];
            }
            return x;
        }
    }
}
