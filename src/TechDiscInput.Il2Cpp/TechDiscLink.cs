// The TechDisc link inside the game: it reads the person's throws off
// https://api.techdisc.com and puts the release numbers on the throw interface.
//
// It is an injected MonoBehaviour (the same trick ScriptedThrow uses) and it runs its
// requests through UnityWebRequest, polled from Update. await has no place in a frame
// loop, and a background thread has no place in Unity's main-thread API: the request is
// started once, then every frame asks whether it is done. A long poll therefore costs one
// HTTP request per minute, well inside the API's 60 requests/minute per account.
//
// Everything about the way it talks to the API is the API documentation's procedure, and
// the same code path src\TechDiscReader runs - ServerClock for the clock, MiniJson for the
// bodies, TechDiscTokenStore for the credential, ThrowRecord for the throw - so what the
// offline test in tools\techdisc-reader-test.sh proves is what runs here.
//
// The clock rule, because this machine's clock is not in step with the server's: the
// cursor that arms GET /v2/throws/latest/wait is taken from GET /v2/time and from a
// consumed throw's own throwTime, never from this PC. ServerClock advances between reads
// with a monotonic Stopwatch, so a wrong local clock cannot make a throw look new or old.
// DateTime.UtcNow appears in exactly one log line, to say how far off the local clock is.
//
// This link is what throws: it runs from the moment the plugin loads, and there is no
// switch that turns the throw source off. The play token is what stops it doing anything -
// with no token no request is made - and tools\mod.cmd uninstall takes the plugin out.

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace TechDiscInput
{
    /// <summary>
    /// An injected MonoBehaviour that keeps the TechDisc connection alive.
    /// </summary>
    public class TechDiscLink : MonoBehaviour
    {
        // Set by TechDiscInputPlugin.Load before this component is added.
        internal static ConfigEntry<string> BaseUrl;
        internal static ConfigEntry<string> TokenFile;
        internal static ConfigEntry<bool> ApplyThrowToLaunch;
        internal static ConfigEntry<float> RecentWindowSec;
        internal static ConfigEntry<float> RequestTimeoutSec;
        internal static ConfigEntry<bool> InvertHyzer;
        internal static ConfigEntry<bool> InvertSpin;
        internal static ConfigEntry<bool> InvertNose;
        internal static ConfigEntry<bool> PullDiscNumbers;
        internal static ConfigEntry<bool> LogThrows;
        internal static ConfigEntry<string> ThrowLogFile;
        internal static ConfigEntry<bool> AutoThrow;
        /// Launch.LaunchAngleMode, so the panel can say whether the throw's launch angle is
        /// added to the player's aim or replaces it.
        internal static ConfigEntry<string> LaunchMode;

        /// <summary>The link in the game, so a flight request can use the token it read. Set in
        /// this component's constructor, which is the one message Il2CppInterop is certain to
        /// run for an injected type.</summary>
        internal static TechDiscLink Instance;

        /// <summary>The token the link is reading, or empty. Never logged: the token is not a
        /// config key and never appears in a line (TechDiscTokenStore is the only reader).</summary>
        internal static string TokenValue => Instance == null || string.IsNullOrEmpty(Instance._token) ? "" : Instance._token;

        /// <summary>The throw this link last armed, by id. It is what the simulated flight on
        /// hand is matched against: a path belongs to the throw it was asked for, and a disc
        /// thrown while a different throw is armed must not fly it.</summary>
        internal static string ArmedThrowId;

        /// <summary>
        /// What the HUD says about the link, in one short line: what it is doing and where.
        /// The detail behind each of these states - the code, the cursor, the clock skew - is
        /// in the log; the panel is a narrow box and says the state and the host.
        /// </summary>
        internal static string HudStatus()
        {
            if (string.IsNullOrEmpty(_status)) return "connecting";
            return _status;
        }

        private enum Phase { Idle, Time, Discs, Wait }

        private Phase _phase = Phase.Idle;
        private UnityWebRequest _req;
        private UnityWebRequestAsyncOperation _op;
        private double _resumeAt = -1;      // Time.unscaledTime at which the next request may go out
        private double _backoff = 1;
        private string _cursor = "";
        private string _path = "/v2/time";   // the request this phase is waiting for
        private readonly HashSet<string> _seen = new HashSet<string>();
        // The account's disc presets by id, so the panel can name the disc a throw was made
        // with instead of printing a preset id. Read once per connection (PullDiscNumbers).
        private readonly Dictionary<string, DiscPreset> _presets = new Dictionary<string, DiscPreset>();
        private int _repeats;
        private string _token = "";
        private string _tokenSource = "none";
        private DateTime _tokenStamp = DateTime.MinValue;
        private double _nextTokenCheck;
        private static string _status = "";
        private const int MaxRepeats = 8;
        private const double SkewRecoveryCapSec = 300;
        private const double TokenCheckEverySec = 1.0;

        private static ManualLogSource Log => TechDiscInputPlugin.Log;

        public TechDiscLink(IntPtr ptr) : base(ptr) { Instance = this; }

        private void Update()
        {
            WatchToken();
            if (_resumeAt >= 0)
            {
                if (Time.unscaledTime < _resumeAt) return;
                _resumeAt = -1;
            }

            if (_phase == Phase.Idle)
            {
                StartConnect();
                return;
            }

            if (_op != null)
            {
                if (_op.isDone) Finish();
                return;
            }

            // Nothing is in flight: either this is the first attempt at the phase's request,
            // or a failure backed off and the same request - with the same cursor - is due.
            Send(_phase, _path);
        }

        // ---- the request state machine ---------------------------------------------------

        private void StartConnect()
        {
            _cursor = "";
            Send(Phase.Time, "/v2/time");
        }

        private void Send(Phase phase, string path)
        {
            _phase = phase;
            _path = path;
            _op = null;
            _req = null;
            if (string.IsNullOrEmpty(_token))
            {
                _status = "no play token: run tools\\techdisc-token.cmd";
                Log.LogWarning($"techdisc: still no play token, so no request is made. " +
                               $"Put one in {PathOf()} with tools\\techdisc-token.ps1 and this link picks it up.");
                Pause(60);
                return;
            }

            var url = BaseUrlSafe() + path;
            try
            {
                _req = UnityWebRequest.Get(url);
                _req.SetRequestHeader("Authorization", "Bearer " + _token);
                if (RequestTimeoutSec != null && RequestTimeoutSec.Value > 0)
                    _req.timeout = (int)Math.Round(RequestTimeoutSec.Value);
                _op = _req.SendWebRequest();
            }
            catch (Exception e)
            {
                Log.LogError($"could not start GET {url}: {e.Message}");
                Pause(10);
            }
        }

        private void Finish()
        {
            var phase = _phase;
            var code = _req != null ? _req.responseCode : 0L;
            var failed = _req != null && _req.result != UnityWebRequest.Result.Success;
            var body = _req != null && _req.downloadHandler != null ? _req.downloadHandler.text : "";
            var error = _req != null ? _req.error : "no request";
            _op = null;
            _req = null;

            if (code == 204)
            {
                // Nothing newer arrived within the API's ~60 s hold. The documentation says
                // to repeat with the same cursor, which is what happens by not changing it.
                Log.LogInfo("techdisc: wait expired with nothing new (204); repeating the same cursor");
                _status = $"listening {Host()} - nothing new";
                _backoff = 1;
                Send(Phase.Wait, "/v2/throws/latest/wait?" + _cursor);
                return;
            }

            if (failed)
            {
                HandleFailure(phase, code, body, error);
                return;
            }

            switch (phase)
            {
                case Phase.Time:
                {
                    var j = MiniJson.ParseObject(body);
                    if (!MiniJson.TryLong(j, "time", out var ms))
                    {
                        Log.LogWarning($"techdisc: GET /v2/time returned no time ({Brief(body)})");
                        Pause(5);
                        return;
                    }
                    ServerClock.Anchor(ms);
                    _cursor = "after_time=" + ms.ToString(CultureInfo.InvariantCulture);
                    _status = $"listening {Host()}";
                    Log.LogInfo($"techdisc: connected, server time {ServerClock.FormatUtc(ms)}; " +
                                $"this PC's clock is {ServerClock.LocalDriftSec(ms):+0.0;-0.0} s off it, and nothing here uses that clock " +
                                $"(token: {TechDiscTokenStore.Describe(_token)}, source {_tokenSource}, {TokenExpiry(_token)})");
                    _backoff = 1;
                    if (PullDiscNumbers != null && PullDiscNumbers.Value) Send(Phase.Discs, "/v2/discs");
                    else Send(Phase.Wait, "/v2/throws/latest/wait?" + _cursor);
                    return;
                }

                case Phase.Discs:
                {
                    var discs = DiscPreset.FromJson(body);
                    _presets.Clear();
                    foreach (var d in discs)
                        if (!string.IsNullOrEmpty(d.Id)) _presets[d.Id] = d;
                    Log.LogInfo($"techdisc: {discs.Count} disc preset(s); " +
                                (discs.Count > 0 ? "first: " + discs[0].Summary() : "none"));
                    // The shipping path and the only path: the wait for throws made while you play.
                    Send(Phase.Wait, "/v2/throws/latest/wait?" + _cursor);
                    return;
                }

                case Phase.Wait: OnThrowArrived(body); return;
            }
        }

        private void HandleFailure(Phase phase, long code, string body, string error)
        {
            var why = MiniJson.Text(MiniJson.ParseObject(body), "error") ?? error;
            if (code == 401 || code == 403)
            {
                _status = "token refused (" + code + ") - needs a new one";
                Log.LogWarning($"techdisc: the play token was refused ({code}: {why}). The API does not refresh tokens: " +
                               $"put a new one in {PathOf()} - tools\\techdisc-token.ps1 -Token \"<token>\" or -FromClipboard - " +
                               $"and this link picks it up without a restart. Retrying in 60 s.");
                Pause(60);
                return;
            }
            if (code == 400 || code == 404)
            {
                // The cursor is outside the API's 30-day horizon or unknown: re-arm on server
                // time, exactly as the documentation prescribes.
                Log.LogInfo($"techdisc: cursor refused ({code}: {why}); re-arming from GET /v2/time");
                StartConnect();
                return;
            }

            var wait = RetryAfterSec();
            if (wait <= 0) wait = _backoff;
            var why2 = code == 0 ? error : code + ": " + why;
            _status = $"link error ({Short(why2, 18)}) - retry {wait:0.#} s";
            Log.LogWarning($"techdisc: GET failed ({(code == 0 ? error : code + ": " + why)}); " +
                           $"keeping the same cursor and retrying in {wait:0.#} s");
            _backoff = Math.Min(_backoff * 2, 30);
            _resumeAt = Time.unscaledTime + wait;
        }

        private void OnThrowArrived(string body)
        {
            var t = ThrowRecord.FromJson(body);
            if (t == null)
            {
                Log.LogWarning($"techdisc: the wait returned a body that is not a throw ({Brief(body)}); keeping the cursor");
                Pause(3);
                return;
            }

            // The cursor is the throw's own timestamp, so it never comes back. A throw
            // stamped far ahead of server time is the device-clock-skew case the docs name:
            // that timestamp would be a future cursor and every wait on it answers 400, so
            // the cursor is re-armed from server time and the seen set keeps it handled once.
            // A stamp a fraction ahead is just the round trip, and is used as the cursor.
            var skew = t.HasThrowTime && ServerClock.IsAhead(t.ThrowTimeMs);
            if (skew)
                Log.LogInfo($"techdisc: throw {t.Id} is stamped {-ServerClock.AgeSec(t.ThrowTimeMs):0.0} s ahead of server " +
                            "time (device clock skew); re-arming the cursor from GET /v2/time rather than building it from the throw");
            if (skew || !t.HasThrowTime) StartConnect();
            else _cursor = "after_time=" + t.ThrowTimeMs.ToString(CultureInfo.InvariantCulture);

            if (t.Id != null && !_seen.Add(t.Id))
            {
                _repeats++;
                Log.LogInfo($"techdisc: throw {t.Id} was already handled; skipped (deduplicated by id)");
                if (_repeats >= MaxRepeats)
                {
                    Log.LogWarning($"techdisc: {_repeats} throws in a row were already handled; pausing the link for 60 s " +
                                   "rather than asking for the same throw again");
                    Pause(60);
                    return;
                }
                // A duplicate means the boundary did not move past what was already handled:
                // the skew case, where the throw's stamp is ahead of server time and every
                // cursor the API will accept (never a future one) sits below it, so it stays
                // the newest throw after the cursor and hides the throws after it. Holding
                // until the server's clock passes that stamp moves the boundary past it
                // without inventing a future cursor, at the cost of one idle stretch instead
                // of two requests every few seconds.
                var aheadSec = skew && t.HasThrowTime ? (t.ThrowTimeMs - ServerClock.NowMs) / 1000.0 : 0;
                if (aheadSec > 0)
                {
                    var hold = Math.Min(aheadSec + 1.0, SkewRecoveryCapSec);
                    Log.LogInfo($"techdisc: that throw is {aheadSec:0.#} s ahead of server time, so every cursor the API " +
                                $"accepts sits below it and it keeps coming back; holding {hold:0.#} s for the server's " +
                                "clock to pass its timestamp, then re-arming from GET /v2/time");
                    Pause(hold);
                    return;
                }
                // A duplicate that is not the skew case should not happen with an exclusive
                // cursor; hold a moment so recovery is not a request storm.
                StartConnect();
                _resumeAt = Time.unscaledTime + 1;
                return;
            }
            _repeats = 0;

            var age = t.HasThrowTime ? ServerClock.AgeSec(t.ThrowTimeMs) : double.NaN;
            var recent = t.HasThrowTime && ServerClock.IsRecent(t.ThrowTimeMs,
                RecentWindowSec == null ? 120 : RecentWindowSec.Value);
            Log.LogInfo($"techdisc throw: {t.Summary()} | age {AgeText(age)} | recent={recent}");
            if (LogThrows != null && LogThrows.Value) Record(t, age, recent);

            // The panel shows what this throw registers: what the Tech Disc reported, what
            // goes onto the disc, and what the game keeps for itself.
            TechDiscThrowState.Register(t, DiscLabelOf(t));

            if (t.IsLowSpeed)
            {
                // Under 10 mph the API sends an attempt, not a throw measurement: say so and
                // keep listening. The cursor already advanced, so it is not repeated.
                Log.LogInfo("techdisc: below 10 mph - acknowledged as an attempt, no launch values, waiting for another throw");
                _status = $"{t.SpeedMph:0.0} mph - an attempt, not a throw";
                TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenLowSpeed);
                Send(Phase.Wait, "/v2/throws/latest/wait?" + _cursor);
                return;
            }

            // Outside the recent window it is a throw that arrived late, not one made at this
            // lie. Its numbers are shown and never armed: a throw from the account's history
            // must not become the next disc's launch state - that is the difference between
            // playing with your Tech Disc and replaying your last throw.
            if (!recent)
            {
                Log.LogInfo($"techdisc throw {t.Id ?? "?"}: {AgeText(age)} old, outside the " +
                            $"{RecentWindowSecOrDefault():0.#} s window, so nothing is armed - waiting for a throw you make now");
                TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenStale);
                _status = $"a throw {AgeText(age)} old - too old, not armed";
                Send(Phase.Wait, "/v2/throws/latest/wait?" + _cursor);
                return;
            }

            // The throw this link arms, remembered for the one thing that needs the id rather
            // than the numbers: the simulated flight asked for below is matched to a disc by it.
            ArmedThrowId = t.Id;
            // Option C, when it is on: ask the simulator for this throw's path now, while the
            // numbers are all in hand. With the option off this returns before it touches the
            // network, and the throw goes on being flown by the game exactly as it is today.
            SimulatedFlight.RequestFlight(t, t.Id);

            if (ApplyThrowToLaunch != null && ApplyThrowToLaunch.Value) ApplyToLaunch(t);
            else TechDiscThrowState.MarkNotWritten(TechDiscThrowState.NotWrittenSwitch);
            _status = $"throw detected ({Host()})";
            // Which arm this throw was made with, asked before the disc is released. The game
            // lines a player up with one arm at a time, so a throw made with the other one
            // asks the game to move to it - its own switch, the F key's. Only a throw whose
            // numbers went onto the disc asks: numbers the game is not going to take must not
            // move where the player stands.
            if (TechDiscThrowState.WrittenToDisc)
            {
                // The throwing hand is the one thing a throw asks about that the mod will not
                // move. The arm is the game's own stance and the game has its own switch for it
                // (the F key's), so WantArm below still runs; handedness is a player setting on the
                // settings screen, and what happens to the game when it moves under the player is
                // not known here. So a throw made with the other hand says so in the log and on the
                // box and is otherwise thrown as the game throws - which is why the arm switch still
                // runs in this case: the arm is still the throw's arm, and the warning says the hand
                // is what is left wrong.
                var handWarn = TechDiscThrowState.HandMismatchLog(t.Id, TechDiscThrowState.Lefty,
                    LeftyHarness.ReadGameLefty());
                if (handWarn != null) Log.LogWarning(handWarn);
                ThrowStyle.WantArm(TechDiscThrowState.Forehand, t.Id ?? "?", TechDiscThrowState.ThrowType);
            }
            // The shipping path: a throw you made with your Tech Disc while playing releases
            // the disc in the game. With the simulated flight on, that release waits for the
            // path the throw asked for (up to TechDisc.FlightWaitSec) so the disc flies the
            // path rather than leaving a frame before it arrives; with the option off, nothing
            // here is different from any other session.
            if (AutoThrow != null && AutoThrow.Value && !SimulatedFlight.HoldsRelease(t.Id ?? "?"))
                TechDiscInputPlugin.ScriptedThrow.ReleaseForTechDiscThrow(t.Id ?? "?");
            Send(Phase.Wait, "/v2/throws/latest/wait?" + _cursor);
        }

        /// <summary>
        /// The recent window as a number, so a log line can say it: the config key, or the
        /// 120 s the link defaults to when the entry is not there.
        /// </summary>
        private double RecentWindowSecOrDefault() => RecentWindowSec == null ? 120 : RecentWindowSec.Value;

        /// <summary>
        /// The disc a throw was made with, named from the account's presets when they were
        /// read: "Explorer (Innova Star) 12.5/6/-1.5/175". The throw's own flightNumbers win
        /// over the preset's, because they are the numbers recorded with that throw. When no
        /// preset matches - or none were pulled - the preset id is printed rather than a guess.
        /// </summary>
        private string DiscLabelOf(ThrowRecord t)
        {
            var id = t.DiscPresetId;
            DiscPreset p = null;
            if (!string.IsNullOrEmpty(id) && _presets.TryGetValue(id, out var found)) p = found;

            var name = p == null
                ? (string.IsNullOrEmpty(id) ? "unknown" : id)
                : (string.IsNullOrEmpty(p.Name) ? p.Id : p.Name);

            var bits = new List<string>();
            if (p != null && !string.IsNullOrEmpty(p.Manufacturer)) bits.Add(p.Manufacturer);
            if (p != null && !string.IsNullOrEmpty(p.Plastic)) bits.Add(p.Plastic);
            var made = bits.Count == 0 ? "" : " (" + string.Join(" ", bits) + ")";

            var numbers = ThrowRecord.Numbers(t.FlightNumbers ?? p?.FlightNumbers, "/").TrimEnd('/');
            return name + made + (numbers == "none" ? "" : " " + numbers);
        }

        /// <summary>
        /// Put the throw's numbers on the launch override, on the same seam LaunchTuner
        /// writes (DiscBehaviour.Throw). Only the values the throw actually carries are set;
        /// a missing one keeps the game's value rather than inventing one.
        ///
        /// They go onto LaunchOverride - memory, for the one disc that flies with them - not
        /// onto the Launch.* config entries. BepInEx saves those entries, so writing a throw
        /// there left its speed, spin, hyzer, nose and angle in com.techdisc.input.cfg: a
        /// later session, with the throw source back on IN GAME CONTROLS, threw every disc -
        /// every putt included - with that past throw's numbers.
        ///
        /// The mapping from an API value to a game value is TechDiscThrowState's, not this
        /// file's: the link hands it the writer, and nothing else decides the mapping. That is
        /// why the numbers the panel prints are the numbers on the disc - one mapping.
        /// </summary>
        private void ApplyToLaunch(ThrowRecord t)
        {
            var replace = LaunchMode != null &&
                          LaunchMode.Value.Trim().StartsWith("Replace", StringComparison.OrdinalIgnoreCase);

            var what = TechDiscThrowState.ApplyInputs(
                t,
                InvertHyzer != null && InvertHyzer.Value,
                InvertSpin != null && InvertSpin.Value,
                InvertNose == null || InvertNose.Value,
                replace,
                (name, v) =>
                {
                    LaunchOverride.Arm(name, v);
                    return true;
                });

            if (what == "")
            {
                Log.LogInfo("techdisc: this throw carried none of the four numbers, so the game's own launch values stand");
                return;
            }
            LaunchOverride.ThrowId = t.Id;
            Log.LogInfo("launch values armed for this throw, in memory only - nothing written to the config file:" + what +
                        (t.Id != null ? $" (throw {t.Id})" : "") +
                        "; they belong to this disc, and are dropped when it flies");
        }

        /// <summary>
        /// One JSON line per throw in the game's own data folder, next to the token and the
        /// game's PlayerStats files: the API's own body plus what the server clock said about
        /// it. That is the record the manual calibration compares against, and its timestamps
        /// are the server's, not this PC's.
        /// </summary>
        private void Record(ThrowRecord t, double ageSec, bool recent)
        {
            var logPath = TechDiscTokenStore.ResolvePath(ThrowLogFile == null ? "" : ThrowLogFile.Value,
                TechDiscTokenStore.ThrowLogFileName);
            try
            {
                var dir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var line = "{\"receivedAtServerMs\":" + ServerClock.NowMs +
                           ",\"ageSec\":" + (double.IsNaN(ageSec) ? "null" : ageSec.ToString("0.###", CultureInfo.InvariantCulture)) +
                           ",\"recent\":" + (recent ? "true" : "false") +
                           ",\"throw\":" + (string.IsNullOrEmpty(t.RawJson) ? "null" : t.RawJson) + "}\n";
                File.AppendAllText(logPath, line, new System.Text.UTF8Encoding(false));
                Log.LogInfo($"techdisc: throw recorded in {logPath}");
            }
            catch (Exception e)
            {
                Log.LogWarning($"techdisc: the throw could not be recorded ({e.Message}); the throw itself was read");
            }
        }

        private void Pause(double seconds)
        {
            // Back off, then re-read the server's time and arm a fresh cursor from it.
            _path = "/v2/time";
            _phase = Phase.Time;
            _resumeAt = Time.unscaledTime + seconds;
        }

        /// <summary>The API address the config names, with its trailing slash cut. Static and
        /// internal because the simulated flight posts to it too, and a request that went to a
        /// different address than the link's own would be a second server nobody configured.</summary>
        internal static string BaseUrlSafe()
        {
            return BaseUrl == null || string.IsNullOrWhiteSpace(BaseUrl.Value)
                ? "https://api.techdisc.com" : BaseUrl.Value.TrimEnd('/');
        }

        /// <summary>The address the link is talking to, without its scheme: "api.techdisc.com",
        /// or "127.0.0.1:8099" for a stand-in. The panel's status line has room for the host,
        /// not for a URL, and the full address is in the log.</summary>
        private string Host()
        {
            var u = BaseUrlSafe();
            var i = u.IndexOf("://", StringComparison.Ordinal);
            if (i >= 0) u = u.Substring(i + 3);
            i = u.IndexOf('/');
            if (i >= 0) u = u.Substring(0, i);
            return Short(u, 34);
        }

        /// <summary>Cut a string to the length the panel's status line holds, so a long error
        /// message cannot push the text out of its rect.</summary>
        private static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, Math.Max(0, max - 1)) + "~";
        }

        private void Stop(string why)
        {
            if (_req != null)
            {
                try { _req.Abort(); } catch (Exception) { }
            }
            _req = null;
            _op = null;
            _phase = Phase.Idle;
            _resumeAt = -1;
            _path = "/v2/time";
            _status = "";
            LaunchOverride.Clear();
            TechDiscThrowState.Clear();
            // A stance the mod was still owed belongs to a throw that is no longer armed.
            ThrowStyle.Forget();
            _presets.Clear();
            Log.LogInfo($"techdisc link stopped: {why}");
        }

        private double RetryAfterSec()
        {
            try
            {
                var h = _req != null ? _req.GetResponseHeader("Retry-After") : null;
                if (string.IsNullOrEmpty(h)) return 0;
                return double.TryParse(h, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? s : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // ---- the play token --------------------------------------------------------------

        /// <summary>
        /// Re-read the token file about once a second, and only act when its timestamp
        /// moved. Rotating the monthly token is then "overwrite the file": no rebuild, no
        /// restart, and the link re-authenticates against the server's time on the next
        /// request. The token itself is never logged, only its length and a fingerprint.
        /// </summary>
        private void WatchToken()
        {
            if (Time.unscaledTime < _nextTokenCheck) return;
            _nextTokenCheck = Time.unscaledTime + TokenCheckEverySec;

            var path = PathOf();
            var stamp = TechDiscTokenStore.LastWriteUtc(path);
            var text = TechDiscTokenStore.ReadToken(path, out var source);
            if (text == _token && stamp == _tokenStamp) return;

            var hadToken = !string.IsNullOrEmpty(_token);
            _token = text;
            _tokenSource = string.IsNullOrEmpty(text) ? "none" : source;
            _tokenStamp = stamp;

            if (string.IsNullOrEmpty(text))
            {
                Log.LogWarning($"no TechDisc play token in {path}. Get one from the TechDisc app " +
                               $"(it needs the loadLastThrow permission) and store it with " +
                               $"tools\\techdisc-token.ps1 -Token \"<token>\" (or -FromClipboard); " +
                               $"{TechDiscTokenStore.EnvVar} also works. No request is made until it is there.");
            }
            else
            {
                Log.LogInfo($"techdisc: play token {TechDiscTokenStore.Describe(text)} from {path} " +
                            $"(source {source}, {TokenExpiry(text)})" +
                            (hadToken ? "; the token changed, so the link re-authenticates from GET /v2/time" : ""));
            }

            // A new token is a new session: the request in flight is dropped, the cursor is
            // re-armed from the server rather than carried over, and the seen set is empty.
            if (_req != null) { try { _req.Abort(); } catch (Exception) { } }
            _req = null;
            _op = null;
            _cursor = "";
            _seen.Clear();
            _repeats = 0;
            _backoff = 1;
            _phase = Phase.Idle;
            _resumeAt = -1;
        }

        private static string TokenExpiry(string token)
        {
            if (!TechDiscTokenStore.TryReadExpiryMs(token, out var expMs)) return "no expiry readable from it";
            if (!ServerClock.HasAnchor) return "expires " + ServerClock.FormatUtc(expMs);
            var days = (expMs - ServerClock.NowMs) / 86400000.0;
            var left = $" ({days:+0.0;-0.0} days from the server's time";
            var rotate = days < 7 ? @" - rotate it with tools\techdisc-token.ps1" : "";
            return "expires " + ServerClock.FormatUtc(expMs) + left + rotate + ")";
        }

        private string PathOf() => TechDiscTokenStore.TokenPath(TokenFile == null ? "" : TokenFile.Value);

        /// <summary>
        /// How old a throw is, said for a log line and for the panel: "3.2 s", "4.1 min",
        /// and the two ways a stamp can sit ahead of the server's clock told apart.
        /// </summary>
        internal static string AgeText(double ageSec)
        {
            if (double.IsNaN(ageSec)) return "unknown (no server time read yet)";
            if (ageSec < 0)
                // A stamp a little ahead of server time is the round trip and the device's
                // rounding (measured ~0.1 s in play), not the minutes-wide skew the API
                // documentation warns about; calling it skew would read like a fault.
                return -ageSec * 1000.0 <= ServerClock.SkewToleranceMs
                    ? $"{-ageSec:0.00} s ahead of server time (round trip, within the {ServerClock.SkewToleranceMs / 1000.0:0.#} s tolerance)"
                    : $"{-ageSec:0.#} s ahead of server time (device clock skew, past the {ServerClock.SkewToleranceMs / 1000.0:0.#} s tolerance)";
            if (ageSec < 120) return $"{ageSec:0.#} s";
            if (ageSec < 7200) return $"{ageSec / 60:0.#} min";
            if (ageSec < 172800) return $"{ageSec / 3600:0.#} h";
            return $"{ageSec / 86400:0.#} d";
        }

        private static string Brief(string s) =>
            string.IsNullOrEmpty(s) ? "empty" : (s.Length <= 160 ? s : s.Substring(0, 160) + "...");
    }
}
