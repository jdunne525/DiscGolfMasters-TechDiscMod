// A clock in server time, and nothing else.
//
// The TechDisc API says it plainly: the cursor that arms GET /v2/throws/latest/wait
// must come from GET /v2/time ("never substitute the client's clock"), and a cursor in
// the future - which is what a machine whose clock runs ahead of the server's produces -
// is rejected with 400. This machine's clock is not in step with the server's, so
// DateTime.Now is not used for anything that decides whether a throw is new or recent.
//
// What the API returns is an epoch-millisecond reading of the server's clock. Between
// two /v2/time calls the server clock still has to advance, so it is advanced by a
// monotonic elapsed measurement: Stopwatch counts from the performance counter, not
// from the wall clock, so it survives a wrong local clock, a DST change and a clock
// re-sync mid-session. The anchor plus monotonic elapsed is the server clock.
//
// The local wall clock appears exactly once, in LocalDriftSec, and only to tell the person how
// far their clock is off. Nothing branches on it.

using System;
using System.Diagnostics;
using System.Globalization;

namespace TechDiscInput
{
    public static class ServerClock
    {
        private static long _anchorMs;      // server time at the anchor, epoch ms
        private static long _anchorTicks;   // Stopwatch timestamp at the anchor
        private static long _lastServerMs;  // the last reading the server actually gave

        public static bool HasAnchor => _anchorTicks != 0;

        /// <summary>
        /// Pin the clock to a reading from GET /v2/time. Called on connect, on every
        /// re-arm, and whenever a wait or a token rotation forces a fresh handshake.
        /// </summary>
        public static void Anchor(long serverTimeMs)
        {
            _anchorMs = serverTimeMs;
            _anchorTicks = Stopwatch.GetTimestamp();
            _lastServerMs = serverTimeMs;
        }

        private static long ElapsedMs()
        {
            if (!HasAnchor) return 0;
            var delta = Stopwatch.GetTimestamp() - _anchorTicks;
            return (long)(delta * 1000.0 / Stopwatch.Frequency);
        }

        /// <summary>Server time now, in epoch ms: the anchored reading plus monotonic elapsed.</summary>
        public static long NowMs => HasAnchor ? _anchorMs + ElapsedMs() : 0;

        /// <summary>The last reading the server itself reported (never extrapolated).</summary>
        public static long LastKnownServerMs => _lastServerMs;

        /// <summary>Seconds since the anchor's reading - the monotonic span, in server seconds.</summary>
        public static double SinceAnchorSec => ElapsedMs() / 1000.0;

        /// <summary>
        /// How old a throw is, in seconds, measured on the server clock: server-now minus
        /// the throw's own throwTime. Negative means the device's clock ran ahead of the
        /// server when it recorded the throw - the API calls that skew and rejects such a
        /// value as a cursor, so the caller should re-arm rather than trust it.
        /// NaN when the clock has never been anchored.
        /// </summary>
        public static double AgeSec(long throwTimeMs)
        {
            if (!HasAnchor) return double.NaN;
            return (NowMs - throwTimeMs) / 1000.0;
        }

        /// <summary>
        /// Whether a throw is "recent": its timestamp is inside the window, measured in
        /// server time. A stamp a little ahead of the server counts as recent - it is a throw
        /// that just happened - but one far ahead does not, because nothing about its
        /// ordering can be trusted.
        /// </summary>
        public static bool IsRecent(long throwTimeMs, double windowSec)
        {
            var age = AgeSec(throwTimeMs);
            if (double.IsNaN(age)) return false;
            if (age < 0) return !IsAhead(throwTimeMs);
            return age <= windowSec;
        }

        /// <summary>
        /// How far ahead of the server's own clock a throwTime may sit and still be a throw
        /// that just happened. A throw taken between two server reads is stamped ahead by the
        /// round trip and the device's own rounding - the in-game check measured about 0.1 s -
        /// and that is not the device-clock skew the API documentation warns about, which is
        /// minutes wide. Past this, a timestamp's place in the order is not trustworthy.
        /// </summary>
        public const long SkewToleranceMs = 2000;

        /// <summary>
        /// Whether a throwTime sits far enough ahead of server time to be the device-clock
        /// skew the API names: such a timestamp must never become a cursor (the API rejects a
        /// cursor in the future), and its ordering cannot be trusted.
        /// </summary>
        public static bool IsAhead(long throwTimeMs) => HasAnchor && throwTimeMs - NowMs > SkewToleranceMs;

        /// <summary>
        /// Formatting an epoch-ms value as a UTC wall-clock string, for log lines only.
        /// Derived from server time, so it is the server's calendar, not this PC's.
        /// </summary>
        public static string FormatUtc(long epochMs)
        {
            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(epochMs).UtcDateTime
                    .ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            }
            catch (ArgumentOutOfRangeException)
            {
                return epochMs.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// How far this PC's wall clock sits from the server's, in seconds - positive means
        /// the PC is ahead. A diagnostic for the person, printed once per connect; no
        /// decision in the mod reads it, and it is never used to build a cursor. The local
        /// wall clock appears here and nowhere else in this file.
        /// </summary>
        public static double LocalDriftSec(long serverTimeMs)
        {
            var localMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return (localMs - serverTimeMs) / 1000.0;
        }
    }
}
