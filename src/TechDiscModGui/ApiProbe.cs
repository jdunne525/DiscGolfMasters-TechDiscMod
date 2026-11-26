// "Does this key work?" without leaving the panel.
//
// Three calls, in the order the plugin makes them: GET /v2/time (no key needed, proves the
// server is reachable and anchors the server clock), GET /v2/discs (needs a key with the
// account behind it - the cheapest way to see a 401), GET /v2/throws/latest (what the game
// will be polling; 204 is a healthy "nothing thrown yet").
//
// It uses TechDiscClient - the reader's and the plugin's own client, compiled in here - and
// the base URL from the plugin's config, so what the panel reports is the endpoint the game
// will actually call. Nothing here prints the key: the report says where the key came from
// and its fingerprint, the same words TechDiscTokenStore.Describe uses in the plugin's log.

using System;
using System.Threading;
using System.Threading.Tasks;
using TechDiscInput;
using TechDiscReader;

namespace TechDiscModGui
{
    public static class ApiProbe
    {
        public sealed class Report
        {
            public string Text;
            public bool KeyAccepted;
            public int HttpStatusOfKeyCheck;
        }

        public static async Task<Report> CheckAsync(string baseUrl, string token, string tokenSource,
                                                   IProgress<string> onLine, CancellationToken ct)
        {
            var r = new Report();
            var sb = new System.Text.StringBuilder();
            void Say(string line) { sb.Append(line).Append('\n'); onLine?.Report(line); }

            Say($"base url: {baseUrl}");
            Say($"key: {TechDiscTokenStore.Describe(token)}" +
                (string.IsNullOrEmpty(tokenSource) ? "" : $" from {tokenSource}") +
                " (the key itself is never shown)");

            if (string.IsNullOrWhiteSpace(token))
            {
                Say("no key to check - paste one into the panel and save it, or get a Play token from the TechDisc app.");
                r.Text = sb.ToString();
                return r;
            }

            using (var client = new TechDiscClient(baseUrl, token))
            {
                var t = await client.GetTimeAsync(ct);
                Say($"GET /v2/time -> HTTP {t.Status}");
                if (!t.Ok)
                {
                    Say("  " + t.ErrorMessage());
                    r.Text = sb.ToString();
                    return r;
                }
                var tj = t.Json();
                if (MiniJson.TryLong(tj, "time", out var ms))
                {
                    ServerClock.Anchor(ms);
                    Say($"  server time {ServerClock.FormatUtc(ms)}, this PC is {ServerClock.LocalDriftSec(ms):+0.0;-0.0} s off it");
                    Say("  (the mod decides whether a throw is new from the server clock, never from this PC's)");
                }

                var d = await client.GetDiscsAsync(ct);
                Say($"GET /v2/discs -> HTTP {d.Status}");
                r.HttpStatusOfKeyCheck = d.Status;
                if (!d.Ok)
                {
                    Say("  " + d.ErrorMessage());
                    if (d.Status == 401 || d.Status == 403)
                        Say("  the key was refused: it is expired, from another account, or missing the loadLastThrow permission.");
                    r.Text = sb.ToString();
                    return r;
                }
                var discs = DiscPreset.FromJson(d.Body);
                Say($"  {discs.Count} disc preset(s) on the account - the key is accepted");
                r.KeyAccepted = true;

                var l = await client.GetLatestAsync(ct);
                Say($"GET /v2/throws/latest -> HTTP {l.Status}");
                if (l.NoContent)
                {
                    Say("  no eligible throw yet - the game waits for the next one you throw.");
                }
                else if (l.Ok)
                {
                    var rec = ThrowRecord.FromJson(l.Body);
                    if (rec == null) Say("  the body was not a throw object");
                    else
                    {
                        Say("  " + rec.Summary());
                        if (rec.HasThrowTime)
                            Say($"  thrown {ServerClock.AgeSec(rec.ThrowTimeMs):0.#} s ago by the server clock; " +
                                $"the game throws a throw only if it is within its RecentWindowSec of that clock");
                        if (!rec.HasAllFourNumbers && !rec.IsLowSpeed)
                            Say("  note: this throw is missing one of speed / spin / hyzer / launch, so the game keeps " +
                                "its own value for whichever is missing");
                    }
                }
                else
                {
                    Say("  " + l.ErrorMessage());
                }
            }

            r.Text = sb.ToString();
            return r;
        }
    }
}
