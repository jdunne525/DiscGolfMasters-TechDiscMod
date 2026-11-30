// The throw and disc records the TechDisc API returns, read out of its JSON, and the
// rules the API documentation states about them.
//
// The four numbers the throw interface needs are speedMph, spinRpm, hyzerAngle and
// launchAngle; noseAngle and wobble come with them, and releaseState carries the
// instantaneous measured pose. The record also says which ARM it was thrown with, read
// out of primaryType - forehand or backhand - because the game lines a player up with one
// arm at a time and a throw made with the other one is not the throw the disc is about to
// leave with. It is read from the classification the API stores rather than from the spin's
// sign: see Forehand. Both this file and MiniJson.cs are compiled into the
// plugin and into the standalone reader, so what the tests parse is what the game parses.
//
// The low-speed rule is the API's, not ours: a throw under 10 mph arrives with speed and
// metadata only - no spinRpm, wobble, hyzerAngle, noseAngle, launchAngle, upsideDown or
// releaseState - because players toss the disc up and catch it to check the connection.
// It is acknowledged and the cursor still advances; it is never treated as a throw.
// Check the number, not the warning label: the docs say the rule applies whenever
// speedMph is finite and below 10, and warningStatus is only forwarded when stored.

using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TechDiscInput
{
    public sealed class ThrowRecord
    {
        public string Id;
        public long ThrowTimeMs;
        public bool HasThrowTime;

        public double? SpeedMph;
        public double? SpinRpm;
        public double? HyzerDeg;
        public double? NoseDeg;
        public double? LaunchDeg;
        public double? WobbleDeg;
        public bool? UpsideDown;

        public Dictionary<string, object> ReleaseState;
        public Dictionary<string, object> FlightNumbers;

        public string DiscPresetId;
        public string PrimaryType;
        public string SecondaryType;
        public string Handedness;
        /// <summary>
        /// Which arm the throw was thrown with: true forehand, false backhand, null when the
        /// record names no arm. Read from `primaryType` alone.
        ///
        /// The spin's sign is deliberately not used, even though the schema documents
        /// `spinRpm` as signed: the account's own throw `1795136250` - `primaryType RHBH`, a
        /// right-hand BACKHAND drive - came back with `spinRpm 972.1`, positive, while the
        /// documentation's own example shows `-1071.56` for an RHBH throw. A sign that
        /// disagrees with the record's own classification in the first record looked at is
        /// not a signal to switch a player's stance on, so the type string decides and the
        /// sign decides nothing.
        ///
        /// `secondaryType` is not read either: it carries the disc's angle ("Hyzer",
        /// "Hyzer flip"), not the arm.
        /// </summary>
        public bool? Forehand;
        /// <summary>
        /// Which HAND the throw was made with: true left-hand, false right-hand, null when the
        /// record names neither.
        ///
        /// Handedness is not part of the game's throwing style - its 17 `InputStyle` values are
        /// stance x arm - so nothing in the mod switches it. It is a player setting
        /// (`Dgm.SettingsManager.LeftyMode`), and a throw whose hand differs from that setting is
        /// reported, never corrected: see `TechDiscThrowState.HandMismatchLog`. It is read here
        /// because the flight a lefty disc takes is the game's business once the game is in the
        /// hand the throw names, and the panel has to say when it is not.
        ///
        /// The spin's sign is not read for it, for the same reason it is not read for the arm
        /// (`Forehand`): the API documents `spinRpm` as an absolute sense that mirrors between
        /// left-hand and right-hand throws, and the account's own record disagrees with the
        /// documentation's own example, so a sign decides nothing here.
        /// </summary>
        public bool? Lefty;
        public string Client;
        public string DeviceUid;
        public string DeviceSoftware;
        public string WarningStatus;
        public string Hidden;
        public List<string> Tags = new List<string>();

        public Dictionary<string, object> Raw;
        public string RawJson;

        public static ThrowRecord FromJson(string json)
        {
            var o = MiniJson.ParseObject(json);
            if (o == null) return null;
            var t = new ThrowRecord { Raw = o, RawJson = json };

            t.Id = MiniJson.Text(o, "id");
            t.HasThrowTime = MiniJson.TryLong(o, "throwTime", out var ms);
            if (t.HasThrowTime) t.ThrowTimeMs = ms;

            if (MiniJson.TryDouble(o, "speedMph", out var v)) t.SpeedMph = v;
            if (MiniJson.TryDouble(o, "spinRpm", out v)) t.SpinRpm = v;
            if (MiniJson.TryDouble(o, "hyzerAngle", out v)) t.HyzerDeg = v;
            if (MiniJson.TryDouble(o, "noseAngle", out v)) t.NoseDeg = v;
            if (MiniJson.TryDouble(o, "launchAngle", out v)) t.LaunchDeg = v;
            if (MiniJson.TryDouble(o, "wobble", out v)) t.WobbleDeg = v;
            t.UpsideDown = MiniJson.Flag(o, "upsideDown");

            t.ReleaseState = MiniJson.Child(o, "releaseState");
            t.FlightNumbers = MiniJson.Child(o, "flightNumbers");
            t.DiscPresetId = MiniJson.Text(o, "discPresetId");
            t.PrimaryType = MiniJson.Text(o, "primaryType");
            t.SecondaryType = MiniJson.Text(o, "secondaryType");
            t.Handedness = MiniJson.Text(o, "handedness");
            t.Forehand = ArmOf(t.PrimaryType);
            t.Lefty = HandOf(t.PrimaryType, t.Handedness);
            t.Client = MiniJson.Text(o, "client");
            t.DeviceUid = MiniJson.Text(o, "deviceUid");
            t.DeviceSoftware = MiniJson.Text(o, "deviceSoftware");
            t.WarningStatus = MiniJson.Text(o, "warningStatus");
            t.Hidden = MiniJson.Text(o, "hidden");
            t.Tags = MiniJson.TextList(o, "tags");
            return t;
        }

        /// <summary>
        /// The arm out of the API's primary throw classification. It is a free-form string -
        /// the schema documents it as "Primary throw classification" with no enum - so the
        /// arm is read from the words in it rather than from a fixed list:
        /// `RHBH`/`LHBH` are backhand, `RHFH`/`LHFH` and anything naming a forehand or a
        /// sidearm are forehand, and everything else - `putt`, a tomahawk, a type this
        /// reader has not seen - names no arm and answers null, which leaves the game's own
        /// stance untouched rather than guessing one.
        ///
        /// The two-letter forms are what the API's own example sends (`RHBH`) and what the
        /// local stub of it sends for a sidearm (`RHFH`). `FH` and `BH` are checked as
        /// substrings so a `RIGHT-forehand`-style string reads the same way, and a putt
        /// carries neither.
        /// </summary>
        public static bool? ArmOf(string primaryType)
        {
            if (string.IsNullOrEmpty(primaryType)) return null;
            var s = primaryType.Trim().ToUpperInvariant();
            if (s.Contains("FOREHAND") || s.Contains("SIDEARM") || s.Contains("FH")) return true;
            if (s.Contains("BACKHAND") || s.Contains("BH")) return false;
            return null;
        }

        /// <summary>
        /// The throwing hand out of the record's two places for it: the `handedness` field
        /// (`LEFT`/`RIGHT`, trimmed, case-insensitive) and the `L`/`R` prefix of `primaryType`
        /// (`LHBH`, `LHFH`). When both name a hand they are taken to say the same throw, and when
        /// they disagree `primaryType` wins: it is the record's own classification of the throw,
        /// it is what the arm is read from, and a `handedness` that contradicts it is the field
        /// nobody threw with. When neither names a hand the answer is null, which asks for
        /// nothing and warns about nothing.
        ///
        /// `primaryType` is matched on its first letter, and on a spelled-out `LEFT`/`RIGHT`
        /// inside it, so a `RIGHT-forehand`-style string reads the same way as `RHFH`; a `putt`
        /// or a tomahawk names no hand.
        /// </summary>
        public static bool? HandOf(string primaryType, string handedness)
        {
            var field = HandOfField(handedness);
            var type = HandOfType(primaryType);
            if (field.HasValue && type.HasValue) return type;
            if (field.HasValue) return field;
            return type;
        }

        private static bool? HandOfField(string handedness)
        {
            if (string.IsNullOrEmpty(handedness)) return null;
            var s = handedness.Trim().ToUpperInvariant();
            if (s == "LEFT" || s == "L") return true;
            if (s == "RIGHT" || s == "R") return false;
            return null;
        }

        private static bool? HandOfType(string primaryType)
        {
            if (string.IsNullOrEmpty(primaryType)) return null;
            var s = primaryType.Trim().ToUpperInvariant();
            if (s.Length == 0) return null;
            if (s[0] == 'L') return true;
            if (s[0] == 'R') return false;
            if (s.Contains("LEFT")) return true;
            if (s.Contains("RIGHT")) return false;
            return null;
        }

        /// <summary>The API's own low-speed rule: a finite speed below 10 mph is an attempt, not a throw.</summary>
        public bool IsLowSpeed => SpeedMph.HasValue && SpeedMph.Value < LowSpeedMph;

        public const double LowSpeedMph = 10.0;

        /// <summary>
        /// Whether every number the throw interface can take came with this throw. A
        /// low-speed attempt never has them; a throw can still be missing one if the
        /// stored value was invalid, in which case the game keeps its own value for it.
        /// </summary>
        public bool HasAllFourNumbers => SpeedMph.HasValue && SpinRpm.HasValue && HyzerDeg.HasValue && LaunchDeg.HasValue;

        public bool HasReleaseState()
        {
            if (ReleaseState == null) return false;
            return MiniJson.TryDouble(ReleaseState, "releaseHyzerAngle", out _) &&
                   MiniJson.TryDouble(ReleaseState, "releaseNoseAngle", out _) &&
                   MiniJson.TryDouble(ReleaseState, "gamma", out _) &&
                   MiniJson.TryDouble(ReleaseState, "wx", out _) &&
                   MiniJson.TryDouble(ReleaseState, "wy", out _);
        }

        /// <summary>
        /// The four flight numbers a simulation needs, only when all four are present and
        /// inside the simulator's ranges. Stored numbers are not range-checked by the API,
        /// so the docs say to check before sending them: a missing or out-of-range field
        /// returns 400 naming the field.
        /// </summary>
        public bool TrySimFlightNumbers(out Dictionary<string, object> numbers)
        {
            numbers = null;
            var f = FlightNumbers;
            if (f == null) return false;
            if (!InRange(f, "speed", 0, 14)) return false;
            if (!InRange(f, "glide", 1, 6)) return false;
            if (!InRange(f, "turn", -4, 3)) return false;
            if (!InRange(f, "weight", 135, 180)) return false;   // grams, not kilograms
            numbers = f;
            return true;
        }

        private static bool InRange(Dictionary<string, object> o, string key, double lo, double hi) =>
            MiniJson.TryDouble(o, key, out var v) && v >= lo && v <= hi;

        /// <summary>
        /// The one log line for one throw. Numbers the response did not carry are printed
        /// as "none" rather than as a zero, because a low-speed attempt carries only speed
        /// and turning an absent spin into 0 RPM would read like a measured throw.
        /// </summary>
        public string Summary()
        {
            var sb = new StringBuilder();
            sb.Append("id=").Append(Id ?? "?");
            sb.Append(" throwTime=").Append(HasThrowTime ? ServerClock.FormatUtc(ThrowTimeMs) : "none");
            sb.Append(" mph=").Append(Fmt(SpeedMph, "0.0"));
            sb.Append(" rpm=").Append(Fmt(SpinRpm, "0.0"));
            sb.Append(" hyzer=").Append(Fmt(HyzerDeg, "0.0"));
            sb.Append(" nose=").Append(Fmt(NoseDeg, "0.0"));
            sb.Append(" launch=").Append(Fmt(LaunchDeg, "0.0"));
            sb.Append(" wobble=").Append(Fmt(WobbleDeg, "0.0"));
            if (UpsideDown == true) sb.Append(" upsideDown=True");
            sb.Append(" releaseState=").Append(HasReleaseState() ? "measured" : "none");
            if (!string.IsNullOrEmpty(DiscPresetId)) sb.Append(" disc=").Append(DiscPresetId);
            sb.Append(" flightNumbers=").Append(Numbers(FlightNumbers, "/").TrimEnd('/'));
            if (!string.IsNullOrEmpty(PrimaryType)) sb.Append(" type=").Append(PrimaryType);
            if (Forehand.HasValue) sb.Append(" arm=").Append(Forehand.Value ? "forehand" : "backhand");
            if (Lefty.HasValue) sb.Append(" hand=").Append(Lefty.Value ? "left" : "right");
            if (!string.IsNullOrEmpty(WarningStatus)) sb.Append(" warning=").Append(WarningStatus);
            if (!string.IsNullOrEmpty(Hidden) && Hidden != "false") sb.Append(" hidden=").Append(Hidden);
            if (Tags.Count > 0) sb.Append(" tags=").Append(string.Join(",", Tags));
            if (IsLowSpeed) sb.Append(" [low speed attempt: below 10 mph, no complete measurements]");
            return sb.ToString();
        }

        private static string Fmt(double? v, string format) =>
            v.HasValue ? v.Value.ToString(format, CultureInfo.InvariantCulture) : "none";

        /// <summary>The four flight numbers a simulation needs, in speed/glide/turn/weight order.</summary>
        internal static string Numbers(Dictionary<string, object> f, string sep)
        {
            if (f == null) return "none";
            return Field(f, "speed", sep) + Field(f, "glide", sep) + Field(f, "turn", sep) + Field(f, "weight", sep);
        }

        private static string Field(Dictionary<string, object> f, string key, string sep) =>
            (MiniJson.TryDouble(f, key, out var v) ? v.ToString("0.##", CultureInfo.InvariantCulture) : "none") + sep;
    }

    public sealed class DiscPreset
    {
        public string Id;
        public string Name;
        public string Mold;
        public string Plastic;
        public string Manufacturer;
        public string Wear;
        public string Category;
        public Dictionary<string, object> FlightNumbers;

        public static List<DiscPreset> FromJson(string json)
        {
            var list = new List<DiscPreset>();
            var parsed = MiniJson.Parse(json);
            if (parsed is not List<object> items) return list;
            foreach (var i in items)
            {
                if (i is not Dictionary<string, object> o) continue;
                list.Add(new DiscPreset
                {
                    Id = MiniJson.Text(o, "id"),
                    Name = MiniJson.Text(o, "name"),
                    Mold = MiniJson.Text(o, "mold"),
                    Plastic = MiniJson.Text(o, "plastic"),
                    Manufacturer = MiniJson.Text(o, "manufacturer"),
                    Wear = MiniJson.Text(o, "wear"),
                    Category = MiniJson.Text(o, "class"),
                    FlightNumbers = MiniJson.Child(o, "flightNumbers"),
                });
            }
            return list;
        }

        public string Summary()
        {
            var nums = FlightNumbers == null ? "none" : ThrowRecord.Numbers(FlightNumbers, "/");
            nums = nums.TrimEnd('/');
            return $"id={Id ?? "?"} name={Name ?? "?"} class={Category ?? "?"} flightNumbers={nums}";
        }
    }
}
