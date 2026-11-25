// The throw and disc records the TechDisc API returns, read out of its JSON, and the
// rules the API documentation states about them.
//
// The four numbers the throw interface needs are speedMph, spinRpm, hyzerAngle and
// launchAngle; noseAngle and wobble come with them, and releaseState carries the
// instantaneous measured pose. Both this file and MiniJson.cs are compiled into the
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
            t.Client = MiniJson.Text(o, "client");
            t.DeviceUid = MiniJson.Text(o, "deviceUid");
            t.DeviceSoftware = MiniJson.Text(o, "deviceSoftware");
            t.WarningStatus = MiniJson.Text(o, "warningStatus");
            t.Hidden = MiniJson.Text(o, "hidden");
            t.Tags = MiniJson.TextList(o, "tags");
            return t;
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
