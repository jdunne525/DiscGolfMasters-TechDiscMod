// AeroTuning.cs - the ten numbers the tuned flight engine puts on the game's aerodynamics,
// and the file they travel in.
//
// Each has an exact counterpart in the shipped build, which is what makes this "a fine tune of
// the normal game engine" rather than a second engine: the game's DiscFlightBehaviour still
// flies the disc, still integrates it with PhysX, still collides with the hole and still scores
// the throw. Only the inputs it reads are moved.
//
//   liftScale              DiscFlightCurves.GetCl   cl * liftScale
//   dragScale              DiscFlightCurves.GetCd   cd * dragScale
//   momentScale            DiscFlightCurves.GetCm   cm * momentScale
//   momentOffset           DiscFlightCurves.GetCm   cm + momentOffset
//   aoaOffsetDeg           DiscFlightBehaviour.AngleOfAttack   angle + aoaOffsetDeg
//   spinBleedRadPerStep    DiscFlightBehaviour.AngularDragForce   MoveTowards step (the game's 0.02)
//   transverseDragPerStep  DiscFlightBehaviour.AngularDragForce   the 0.05 that scales the roll and
//                                                          pitch spin each step
//   inertiaScale           DiscFlightBehaviour.SetInertiaTensor   the tensor it just wrote
//
// The first four are the same four scalings the game uses to bend a mold's curves in its own
// editor tool (Dgm.DiscFlightModel.CurveEdit holds clScale, cdScale, cmScale, cmOffset), so the
// tuning sits in a space the developers already fit in.
//
// Identity is the game as it flies today: every coefficient read straight from the disc's curve
// asset, the angle of attack the game measures, and the game's own 0.02 rad per step of spin
// bleed, 0.05 per step of transverse drag and its mold's own inertia.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscPhysics
{
    public sealed class AeroTuning
    {
        public double LiftScale = 1.0;
        public double DragScale = 1.0;
        public double MomentScale = 1.0;
        public double MomentOffset = 0.0;
        /// <summary>Degrees added to the angle of attack the curves are read at. Positive reads
        /// them as if the disc were nose-down by that much more, which is how a disc that glides
        /// longer than its own curve says is written.</summary>
        public double AoaOffsetDeg = 0.0;
        /// <summary>Rad per physics step the disc's spin walks toward 0. The game's own value is
        /// 0.02, which at Time.fixedDeltaTime = 0.02 s is the 1 rad/s the shipped code names
        /// SpinBleedPerSecond.</summary>
        public double SpinBleedRadPerStep = 0.02;
        /// <summary>Fraction of the transverse (roll and pitch) spin taken off each step. The
        /// game's AngularDragForce uses 0.05 at the fixed step, and scales it by
        /// Time.fixedDeltaTime / 0.02 the way the shipped code does.</summary>
        public double TransverseDragPerStep = 0.05;
        public double InertiaScale = 1.0;

        /// <summary>metres per second per second of sideways acceleration per point of the
        /// disc's turn number, strongest at the release and gone by the landing. The shipped
        /// aerodynamics have no turn number in them - a disc turns because its pitching moment
        /// precesses, and the mold's numbers only reach TechDisc's model - so matching the
        /// server's drift per mold needs this term, in the shape the server's model uses: a
        /// negative turn number (a Captain at -2) drives the disc to the thrower's RIGHT while
        /// the disc is still fast, and fades back left as it slows.</summary>
        public double TurnAccelPerTurnNumber = 0.0;

        /// <summary>The same, per point of the fade number, strongest as the disc slows. Positive
        /// fade drives the disc to the thrower's LEFT.</summary>
        public double FadeAccelPerFadeNumber = 0.0;

        public static AeroTuning Identity() { return new AeroTuning(); }

        public AeroTuning Clone()
        {
            return new AeroTuning
            {
                LiftScale = LiftScale, DragScale = DragScale, MomentScale = MomentScale,
                MomentOffset = MomentOffset, AoaOffsetDeg = AoaOffsetDeg,
                SpinBleedRadPerStep = SpinBleedRadPerStep,
                TransverseDragPerStep = TransverseDragPerStep, InertiaScale = InertiaScale,
                TurnAccelPerTurnNumber = TurnAccelPerTurnNumber, FadeAccelPerFadeNumber = FadeAccelPerFadeNumber,
            };
        }

        public double LiftAt(double aoaRad, AeroCurve baseCurve) { return baseCurve.Evaluate(aoaRad) * LiftScale; }
        public double DragAt(double aoaRad, AeroCurve baseCurve) { return baseCurve.Evaluate(aoaRad) * DragScale; }
        public double MomentAt(double aoaRad, AeroCurve baseCurve) { return baseCurve.Evaluate(aoaRad) * MomentScale + MomentOffset; }

        /// Whether this tuning changes nothing, which is the state that leaves the game alone.
        public bool IsIdentity()
        {
            return LiftScale == 1.0 && DragScale == 1.0 && MomentScale == 1.0 && MomentOffset == 0.0
                && AoaOffsetDeg == 0.0 && SpinBleedRadPerStep == 0.02 && TransverseDragPerStep == 0.05
                && InertiaScale == 1.0
                && TurnAccelPerTurnNumber == 0.0 && FadeAccelPerFadeNumber == 0.0;
        }

        /// <summary>Compose: apply this tuning on top of another. The curve edits multiply and
        /// add in order (a scale then a scale is a scale; a scale then an offset is offset by the
        /// first scale), the turn and fade terms add, and the two step amounts - spin bleed and
        /// transverse drag - are replaced rather than multiplied, because they are amounts per
        /// step and not coefficients: the second tuning's amount is what the step uses.</summary>
        public AeroTuning ComposedWith(AeroTuning outer)
        {
            if (outer == null) return Clone();
            AeroTuning t = Clone();
            t.LiftScale *= outer.LiftScale;
            t.DragScale *= outer.DragScale;
            t.MomentScale *= outer.MomentScale;
            t.MomentOffset = t.MomentOffset * outer.MomentScale + outer.MomentOffset;
            t.AoaOffsetDeg += outer.AoaOffsetDeg;
            t.SpinBleedRadPerStep = outer.SpinBleedRadPerStep;
            t.TransverseDragPerStep = outer.TransverseDragPerStep;
            t.InertiaScale *= outer.InertiaScale;
            t.TurnAccelPerTurnNumber += outer.TurnAccelPerTurnNumber;
            t.FadeAccelPerFadeNumber += outer.FadeAccelPerFadeNumber;
            return t;
        }

        /// <summary>Undo: the edit that, applied on top of this one, returns to identity. Used to
        /// read a tuning found on a calibrated basis as an edit of the game's own aero.</summary>
        public AeroTuning Inverse()
        {
            AeroTuning t = new AeroTuning();
            t.LiftScale = LiftScale != 0 ? 1.0 / LiftScale : 1.0;
            t.DragScale = DragScale != 0 ? 1.0 / DragScale : 1.0;
            t.MomentScale = MomentScale != 0 ? 1.0 / MomentScale : 1.0;
            t.MomentOffset = MomentScale != 0 ? -MomentOffset / MomentScale : -MomentOffset;
            t.AoaOffsetDeg = -AoaOffsetDeg;
            t.SpinBleedRadPerStep = SpinBleedRadPerStep;
            t.TransverseDragPerStep = TransverseDragPerStep;
            t.InertiaScale = InertiaScale != 0 ? 1.0 / InertiaScale : 1.0;
            t.TurnAccelPerTurnNumber = -TurnAccelPerTurnNumber;
            t.FadeAccelPerFadeNumber = -FadeAccelPerFadeNumber;
            return t;
        }

        public string ToCfg()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# A tuning file - what the tuned flight engine puts on the game's aerodynamics.");
            sb.AppendLine("# Written by:  dotnet run --project src\\TechDiscPhysics -- fit   (see analysis\\tuned-physics\\README.md)");
            sb.AppendLine("# Read by TechDisc.TunedFlight when TechDisc.TunedFlight is on, and by the tuner.");
            sb.AppendLine("# Each value is what the flying disc's own curve asset and the game's own step are");
            sb.AppendLine("# multiplied or shifted by; 1 / 0 / the game's own amounts leave normal play alone.");
            sb.AppendLine("liftScale=" + Fmt(LiftScale));
            sb.AppendLine("dragScale=" + Fmt(DragScale));
            sb.AppendLine("momentScale=" + Fmt(MomentScale));
            sb.AppendLine("momentOffset=" + Fmt(MomentOffset));
            sb.AppendLine("aoaOffsetDeg=" + Fmt(AoaOffsetDeg));
            sb.AppendLine("spinBleedRadPerStep=" + Fmt(SpinBleedRadPerStep));
            sb.AppendLine("transverseDragPerStep=" + Fmt(TransverseDragPerStep));
            sb.AppendLine("inertiaScale=" + Fmt(InertiaScale));
            sb.AppendLine("turnAccelPerTurnNumber=" + Fmt(TurnAccelPerTurnNumber));
            sb.AppendLine("fadeAccelPerFadeNumber=" + Fmt(FadeAccelPerFadeNumber));
            return sb.ToString();
        }

        private static string Fmt(double v) { return v.ToString("0.000000", CultureInfo.InvariantCulture); }

        /// <summary>Reads a cfg written by ToCfg. A missing key keeps the game's own value, so a
        /// half-written file moves only what it names; a bad value is reported and ignored rather
        /// than flying the disc on a number nobody read.</summary>
        public static AeroTuning FromCfg(string text, out List<string> problems)
        {
            problems = new List<string>();
            AeroTuning t = Identity();
            if (string.IsNullOrEmpty(text)) { problems.Add("the file is empty"); return t; }
            string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { problems.Add("line " + (i + 1) + " is not key=value: " + line); continue; }
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                double d;
                if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d)
                    || double.IsNaN(d) || double.IsInfinity(d))
                { problems.Add(key + " is not a number: " + val); continue; }
                switch (key)
                {
                    case "liftScale": t.LiftScale = d; break;
                    case "dragScale": t.DragScale = d; break;
                    case "momentScale": t.MomentScale = d; break;
                    case "momentOffset": t.MomentOffset = d; break;
                    case "aoaOffsetDeg": t.AoaOffsetDeg = d; break;
                    case "spinBleedRadPerStep": t.SpinBleedRadPerStep = d; break;
                    case "spinBleedRadPerSec": t.SpinBleedRadPerStep = d * GameStep.FixedStepSec; break;
                    case "transverseDragPerStep": t.TransverseDragPerStep = d; break;
                    case "inertiaScale": t.InertiaScale = d; break;
                    case "turnAccelPerTurnNumber": t.TurnAccelPerTurnNumber = d; break;
                    case "fadeAccelPerFadeNumber": t.FadeAccelPerFadeNumber = d; break;
                    default: problems.Add("unknown key " + key); break;
                }
            }
            return t;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "lift x{0:F3}  drag x{1:F3}  moment x{2:F3} + {3:F4}  aoa {4:+0.0;-0.0} deg  " +
                "spin bleed {5:F3} rad/step  transverse drag {6:F3}/step  inertia x{7:F3}  " +
                "turn {8:F3}  fade {9:F3} m/s2 per number",
                LiftScale, DragScale, MomentScale, MomentOffset, AoaOffsetDeg,
                SpinBleedRadPerStep, TransverseDragPerStep, InertiaScale,
                TurnAccelPerTurnNumber, FadeAccelPerFadeNumber);
        }
    }
}
