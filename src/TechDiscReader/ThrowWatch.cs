// Following the API's own procedure for noticing a new throw.
//
// The documentation says, in "Wait for the next throw":
//   1. call GET /v2/time and store its `time` - never build the boundary from the
//      client's clock;
//   2. GET /v2/throws/latest/wait?after_time=&lt;that time&gt;; a newer eligible throw returns
//      immediately, otherwise the request holds ~60 s and returns 204;
//   3. after a 204, repeat with the same cursor;
//   4. after a throw, advance the cursor to that throw's `throwTime` - exclusive, so the
//      same throw never comes back;
//   5. retry 429 (after Retry-After), 5xx and network failures with the same cursor and a
//      bounded backoff; a 400 or 404 means the cursor is outside the 30-day horizon or
//      unknown, so re-arm from GET /v2/time; a 401 needs a new token;
//   6. deduplicate by id and never compare ids for order - the wait returns the newest
//      throw after the cursor, so two throws during one long poll collapse to the newer.
//
// The one thing the docs add that is easy to miss: a throw whose throwTime sits ahead of
// server time (the device's clock ran ahead when it recorded the throw) would be rejected
// as a future cursor, so the cursor is not advanced onto it. The id goes into the seen set
// and the cursor is re-armed from server time, which is what the docs prescribe. The docs'
// loop then hands that same throw back on every re-arm - while its stamp is ahead of the
// server's clock it is the newest throw after any cursor the server accepts, and it hides
// the throws that come after it - so this client holds until the server's clock passes that
// stamp before re-arming. One pause instead of two requests a second, and the mask lifts.
//
// The plugin's in-game poller runs this same procedure through UnityWebRequest from the
// frame loop, because await does not belong in Update; this is the reference version.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using TechDiscInput;

namespace TechDiscReader
{
    public interface IWatchSink
    {
        void OnServerTime(long serverTimeMs, double localDriftSec);
        void OnThrow(ThrowRecord t, double ageSec, bool recent);
        void OnInfo(string message);
        void OnProblem(string message);
    }

    public sealed class ThrowWatch
    {
        private readonly TechDiscClient _client;
        private readonly IWatchSink _sink;
        private readonly HashSet<string> _seen = new HashSet<string>();
        private const int SeenCap = 512;

        /// How wide "recent" is, in seconds, measured on the server clock.
        public double RecentWindowSec = 120;
        /// Stop after this many throws (0 = run until cancelled).
        public int MaxThrows = 0;
        /// Stop after this many 204 timeouts, so a run in test mode cannot spin forever.
        public int MaxEmptyWaits = 0;

        /// <summary>
        /// Stop after this many throws in a row that were already handled. The API hands
        /// back a throw whose throwTime sits ahead of server time after every re-arm, so
        /// without a bound a session would ask for the same throw over and over.
        /// </summary>
        public int MaxRepeatSkips = 8;

        /// <summary>
        /// Ceiling on the wait that gets the cursor past a throw stamped ahead of server
        /// time (see the duplicate branch). A device whose clock is hours ahead would
        /// otherwise park the session for hours.
        /// </summary>
        public double MaxSkewWaitSec = 300;

        /// Where the play token is kept, quoted in the message that tells the person to rotate it.
        public string TokenFileHint = TechDiscTokenStore.DefaultTokenPath();

        public ThrowWatch(TechDiscClient client, IWatchSink sink)
        {
            _client = client;
            _sink = sink;
        }

        public async Task RunAsync(CancellationToken ct)
        {
            var cursor = await ArmAsync(ct);
            if (cursor == null) return;

            var empties = 0;
            var throwsSeen = 0;
            var repeats = 0;
            var backoffSec = 1.0;

            while (!ct.IsCancellationRequested)
            {
                var resp = await _client.WaitForThrowAsync(cursor, ct);

                if (resp.NoContent)
                {
                    empties++;
                    _sink.OnInfo($"wait expired with nothing new (204); repeating the same cursor");
                    backoffSec = 1.0;
                    if (MaxEmptyWaits > 0 && empties >= MaxEmptyWaits)
                    {
                        _sink.OnInfo($"stopping after {empties} empty waits");
                        return;
                    }
                    continue;
                }

                if (resp.Status == 401 || resp.Status == 403)
                {
                    _sink.OnProblem($"token rejected ({resp.Status}: {resp.ErrorMessage()}). The API does not refresh " +
                                    $"tokens: put a new play token in {TokenFileHint} and this reader picks it up.");
                    return;
                }

                if (resp.Status == 400 || resp.Status == 404)
                {
                    // The cursor is older than the 30-day horizon, in the future, or unknown.
                    _sink.OnInfo($"cursor refused ({resp.Status}: {resp.ErrorMessage()}); re-arming from GET /v2/time");
                    cursor = await ArmAsync(ct);
                    if (cursor == null) return;
                    backoffSec = 1.0;
                    continue;
                }

                if (resp.Status == 429 || resp.Status >= 500 || resp.Status == 0)
                {
                    var wait = resp.Status == 429 && resp.RetryAfterSec > 0 ? resp.RetryAfterSec : backoffSec;
                    _sink.OnProblem($"wait failed ({(resp.Status == 0 ? resp.Error : resp.ErrorMessage())}); " +
                                    $"keeping the same cursor and retrying in {wait:0.#} s");
                    await DelayAsync(wait, ct);
                    backoffSec = Math.Min(backoffSec * 2, 30);
                    continue;
                }

                if (!resp.Ok)
                {
                    _sink.OnProblem($"wait returned unexpected HTTP {resp.Status}: {resp.ErrorMessage()}; stopping");
                    return;
                }

                var t = ThrowRecord.FromJson(resp.Body);
                if (t == null)
                {
                    _sink.OnProblem($"wait returned a body that is not a throw object; keeping the cursor and retrying");
                    await DelayAsync(2, ct);
                    continue;
                }

                // Advance the cursor to the throw's own timestamp - exclusive, so it is
                // never handed back again. A throw stamped ahead of server time is the
                // device-clock-skew case the docs name: that timestamp would be a future
                // cursor and every wait on it returns 400, so the cursor is re-armed from
                // server time instead and the seen set is what keeps this throw from being
                // handled twice.
                var skew = t.HasThrowTime && ServerClock.IsAhead(t.ThrowTimeMs);
                if (skew)
                    _sink.OnInfo("this throw's throwTime is ahead of server time (device clock skew); " +
                                 "the cursor is re-armed from GET /v2/time rather than built from it");
                if (t.HasThrowTime && !skew)
                    cursor = $"after_time={t.ThrowTimeMs.ToString(CultureInfo.InvariantCulture)}";
                else
                    cursor = await ArmAsync(ct);
                if (cursor == null) return;

                if (t.Id != null && !_seen.Add(t.Id))
                {
                    repeats++;
                    _sink.OnInfo($"throw {t.Id} was already handled this session; skipped (deduplicated by id)");
                    if (repeats >= MaxRepeatSkips)
                    {
                        _sink.OnProblem($"{repeats} throws in a row were already handled; stopping the watch " +
                                        "rather than asking for the same throw again");
                        return;
                    }
                    // A duplicate means the boundary did not move past what was already
                    // handled: the skew case, where the throw's stamp is ahead of server
                    // time and every cursor the server will accept (never a future one) sits
                    // below it, so it stays the newest throw after the cursor. Holding until
                    // the server's clock passes that stamp moves the boundary past it without
                    // inventing a future cursor, at the cost of one pause instead of two
                    // requests a second, and the skewed throw stops hiding the new ones.
                    var aheadSec = skew && t.HasThrowTime
                        ? (t.ThrowTimeMs - ServerClock.NowMs) / 1000.0
                        : 0;
                    if (aheadSec > 0)
                    {
                        var hold = Math.Min(aheadSec + 1.0, MaxSkewWaitSec);
                        _sink.OnInfo($"that throw is {-ServerClock.AgeSec(t.ThrowTimeMs):0.#} s ahead of server time, so every " +
                                     $"cursor the API accepts sits below it and it keeps coming back; holding {hold:0.#} s " +
                                     $"for the server's clock to pass its timestamp, then re-arming");
                        await DelayAsync(hold, ct);
                    }
                    else
                    {
                        // A duplicate that is not the skew case should not happen with an
                        // exclusive cursor; hold a moment so recovery is not a request storm
                        // against the 60/minute account budget.
                        await DelayAsync(1, ct);
                    }
                    cursor = await ArmAsync(ct);
                    if (cursor == null) return;
                    continue;
                }
                Remember(t.Id);
                repeats = 0;

                var age = t.HasThrowTime ? ServerClock.AgeSec(t.ThrowTimeMs) : double.NaN;
                var recent = t.HasThrowTime && ServerClock.IsRecent(t.ThrowTimeMs, RecentWindowSec);

                throwsSeen++;
                _sink.OnThrow(t, age, recent);

                if (t.IsLowSpeed)
                {
                    // The API's own rule: below 10 mph it is an acknowledgement of an
                    // attempt, not a throw measurement. The cursor already advanced.
                    _sink.OnInfo("low speed attempt: acknowledged, cursor advanced, listening for another throw");
                }

                if (MaxThrows > 0 && throwsSeen >= MaxThrows)
                {
                    _sink.OnInfo($"stopping after {throwsSeen} throw(s)");
                    return;
                }
            }
        }

        /// <summary>
        /// Arm the cursor from the server's clock: GET /v2/time, anchor the server clock on
        /// its reading, and hand back "after_time=&lt;that time&gt;". Null on a failure the
        /// caller cannot recover from (a rejected token).
        /// </summary>
        public async Task<string> ArmAsync(CancellationToken ct)
        {
            var backoffSec = 1.0;
            while (!ct.IsCancellationRequested)
            {
                var r = await _client.GetTimeAsync(ct);
                if (r.Ok)
                {
                    var j = r.Json();
                    if (MiniJson.TryLong(j, "time", out var ms) && MiniJson.Text(j, "status") == "ok")
                    {
                        ServerClock.Anchor(ms);
                        var drift = ServerClock.LocalDriftSec(ms);
                        _sink.OnServerTime(ms, drift);
                        return $"after_time={ms.ToString(CultureInfo.InvariantCulture)}";
                    }
                    _sink.OnProblem($"/v2/time returned no usable time ({r.Body})");
                    return null;
                }
                if (r.Status == 401 || r.Status == 403)
                {
                    _sink.OnProblem($"token rejected by GET /v2/time ({r.Status}: {r.ErrorMessage()}); " +
                                    "put a new play token in the token file and retry");
                    return null;
                }
                var wait = r.Status == 429 && r.RetryAfterSec > 0 ? r.RetryAfterSec : backoffSec;
                _sink.OnProblem($"GET /v2/time failed ({(r.Status == 0 ? r.Error : r.ErrorMessage())}); retrying in {wait:0.#} s");
                await DelayAsync(wait, ct);
                backoffSec = Math.Min(backoffSec * 2, 30);
            }
            return null;
        }

        private void Remember(string id)
        {
            if (id == null) return;
            if (_seen.Count < SeenCap) return;
            // A session that outgrows the set would otherwise grow without bound; a
            // discarded entry only risks re-reporting a throw far in the past, which the
            // exclusive cursor already prevents in practice.
            _seen.Clear();
            _seen.Add(id);
        }

        private static async Task DelayAsync(double seconds, CancellationToken ct)
        {
            if (seconds <= 0) return;
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), ct);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
