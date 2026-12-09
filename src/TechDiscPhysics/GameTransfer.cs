// GameTransfer.cs - the metres the shipped game's first touch sits from the landing the model
// says the same numbers fly.
//
// The tuner's model is a reimplementation of DiscFlightBehaviour.FixedUpdate flown over the
// shipped curve asset, and it is checked against the game two ways: frame by frame against
// `Debug.AttitudeProbeFile` (`trail`) and at the landing against the acceptance round's throws
// (`_sandbox\acceptance.py`). Both say the model and the game agree to a few metres on a throw,
// with the game's disc meeting this hole's fairway a little short of where the model's flat plane
// is crossed. That residue is not a mistake in either of them - a flat plane at the depth a throw
// touched at is not the sloped ground the disc actually found - but it is a few metres, and the
// plan's test is 5 m (plans/tuned-flight-within-5m.md), so it is measured and carried rather than
// argued away.
//
// The file says, per mold class, `game = model + carryM/rightM`: a negative carry is the game's
// disc touching short of the model's landing.
//
//   fit --game-bias <file>   asks the model for the landing the GAME has to reach: the TechDisc
//                            flight with these metres added back, so a tuning fitted against it
//                            lands the shipped disc on TechDisc's flight rather than short of it.
//   eval --game-bias <file>  reads the acceptance metric the way the game answers it: the model's
//                            landing with these metres added, against TechDisc's flight.
//   transfer                 writes the file from a round's measurements, so the numbers are a
//                            measurement a reader can re-run and not a figure typed by hand.
//
// It is a measurement taken at the tuning that was in force, so a refit that moves the tuning a
// long way should be followed by a re-measure. The numbers in
// analysis/tuned-physics/game-transfer.csv come from acceptance round 5 of 2026-12-05: Captain,
// Explorer and Fuse thrown on Minoka Springs YELLOW 1 at aim +136, `TechDisc.TunedFlight` on, wind
// off, six clean rows per mold, each row's TechDisc path read at that throw's own touch height.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TechDiscPhysics
{
    public sealed class GameTransfer
    {
        /// <summary>Metres the game's first touch is from the model's landing, along the aim.
        /// Negative is the game touching short of the model. On a file that lists molds this is the
        /// row of the mold being asked for; a file's own copy is unused.</summary>
        public double CarryM;

        /// <summary>The same across the aim line. Negative is the game touching left of the model.</summary>
        public double RightM;

        private readonly Dictionary<string, GameTransfer> _by =
            new Dictionary<string, GameTransfer>(StringComparer.OrdinalIgnoreCase);

        public GameTransfer() { }

        private GameTransfer(double carry, double right)
        {
            CarryM = carry;
            RightM = right;
        }

        private GameTransfer(Dictionary<string, GameTransfer> by)
        {
            _by = by;
        }

        /// <summary>No correction: the model's landing is the game's landing.</summary>
        public static GameTransfer Zero() { return new GameTransfer(0.0, 0.0); }

        public static GameTransfer Of(double carryM, double rightM) { return new GameTransfer(carryM, rightM); }

        /// <summary>Whether this file carries no mold rows at all, which is the state that leaves
        /// the fit and the reading alone.</summary>
        public bool IsEmpty() { return _by.Count == 0; }

        public int Count { get { return _by.Count; } }

        public IEnumerable<string> MoldTypes() { return _by.Keys; }

        /// <summary>Record one mold's measurement. `transfer` writes a file this builds, so the
        /// numbers in the file come from a measurement a reader can re-run.</summary>
        public void Set(string moldType, double carryM, double rightM)
        {
            if (moldType == null || moldType.Length == 0) moldType = "DistanceDriver";
            _by[moldType] = GameTransfer.Of(carryM, rightM);
        }

        /// <summary>A mold nobody measured is a mold the model stands for as it stands.</summary>
        public GameTransfer For(string moldType)
        {
            GameTransfer t;
            if (moldType != null && _by.TryGetValue(moldType, out t)) return t;
            return Zero();
        }

        /// <summary>The transfer a disc flies: its own row when the file measured that disc, the row of
        /// its mold type when it did not, nothing when the file holds neither. A roster throws several
        /// discs of one mold type, and their touches differ from the model by different amounts - one
        /// number for the class would move every disc of it by the same metres, which is what a class
        /// mean says about a disc it was not measured on. Files written before discs were named hold
        /// only mold rows, and those still answer.</summary>
        public GameTransfer For(string discName, string moldType)
        {
            GameTransfer t;
            if (discName != null && discName.Length > 0 && _by.TryGetValue(discName, out t)) return t;
            return For(moldType);
        }

        /// <summary>`moldType,carryM,rightM` rows, `#` comments and the header ignored. A repeated
        /// mold keeps the last row and says so, because two rows for one mold is two measurements
        /// and the fit cannot be asked twice.</summary>
        public static GameTransfer FromCsv(string text, out List<string> problems)
        {
            problems = new List<string>();
            Dictionary<string, GameTransfer> by =
                new Dictionary<string, GameTransfer>(StringComparer.OrdinalIgnoreCase);
            if (text == null) return new GameTransfer(by);
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool header = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] p = line.Split(',');
                if (p.Length < 3)
                {
                    problems.Add("line " + (i + 1) + " of the game-transfer file is not "
                                 + "moldType,carryM,rightM: " + line);
                    continue;
                }
                if (!header)
                {
                    header = true;
                    if (p[0].Trim().Equals("moldType", StringComparison.OrdinalIgnoreCase)) continue;
                }
                double carry, right;
                if (!double.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out carry)
                    || !double.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out right))
                {
                    problems.Add("line " + (i + 1) + " of the game-transfer file carries a number "
                                 + "that is not a number: " + line);
                    continue;
                }
                if (by.ContainsKey(p[0].Trim()))
                    problems.Add("line " + (i + 1) + " gives " + p[0].Trim() + " a second time; "
                                 + "the later row is the one used");
                by[p[0].Trim()] = GameTransfer.Of(carry, right);
            }
            return new GameTransfer(by);
        }

        public static GameTransfer ReadFile(string path, out List<string> problems)
        {
            if (path == null || !File.Exists(path))
            {
                problems = new List<string>();
                return new GameTransfer();
            }
            return FromCsv(File.ReadAllText(path), out problems);
        }

        public override string ToString()
        {
            if (_by.Count == 0) return "carry +0.00 m, sideways +0.00 m";
            List<string> parts = new List<string>();
            List<string> molds = new List<string>(_by.Keys);
            molds.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string mold in molds)
                parts.Add(mold + " " + _by[mold].CarryM.ToString("+0.00;-0.00", CultureInfo.InvariantCulture)
                          + "/" + _by[mold].RightM.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) + " m");
            return string.Join(", ", parts.ToArray());
        }

        public string ToCsv()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# The metres between what the tuner's model flies and where the shipped game's disc touches");
            sb.AppendLine("# the ground with the same numbers: game = model + carryM/rightM. A negative carry is the");
            sb.AppendLine("# game touching short of the model. Measured in game, not fitted; see src\\TechDiscPhysics\\GameTransfer.cs.");
            sb.AppendLine("# Read by `fit --game-bias` (which asks the model for the landing the game has to reach)");
            sb.AppendLine("# and by `eval --game-bias` (which reads the 5 m question the way the game answers it).");
            sb.AppendLine("moldType,carryM,rightM");
            List<string> molds = new List<string>(_by.Keys);
            molds.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string mold in molds)
                sb.AppendLine(mold + "," + _by[mold].CarryM.ToString("0.000", CultureInfo.InvariantCulture)
                              + "," + _by[mold].RightM.ToString("0.000", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static void WriteCsv(GameTransfer t, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
            File.WriteAllText(path, t.ToCsv(), new UTF8Encoding(true));
        }
    }
}
